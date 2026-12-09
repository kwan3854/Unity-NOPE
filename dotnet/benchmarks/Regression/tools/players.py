#!/usr/bin/env python3
"""The Unity players of the regression benchmark suite (#97, phase 2): Mono, IL2CPP and the Unity 7 CoreCLR player.

  players.py setup [--project DIR] [--variants Baseline,Candidate]
      Generates (or refreshes) the Unity project of the players. Each variant becomes one assembly compiled from
      exactly the files, defines and assembly metadata that MSBuild evaluates for its CoreCLR project
      (Variants/<Name>/NOPE.Regression.<Name>.csproj), so a variant is still one project file; the harness, the
      player's entry point (../Player/Runtime) and its Editor build script (../Player/Editor) join them. The baseline's
      sources must be on disk first (regression.py fetch-baseline).
  players.py build --unity EDITOR --config CONFIG [--project DIR] [--builds DIR] [--variants ...] [--target macos]
      Builds one release player per variant on this machine (CI builds them with game-ci/unity-builder and the same
      Editor method). Logs go next to the players.
  players.py run --config CONFIG --builds DIR --out DIR [--passes 3] [--aa] [--quick] [--variants Baseline,Candidate]
      Starts the players in the documented orders: verify for each role, then B-4's mixed plan (the processes and
      file names of regression.py run). A player that refuses to report (P-13) stops the run.
  players.py noise TABLE.json... [--identical] [--write results/players/noise-floor.json]
      The players' noise floor from the tables of A/A runs (or, with --identical, of runs whose variants compiled the
      same sources), per player configuration.
  players.py tracking-issue --tables DIR --status failed|passed --run-url URL [--repo OWNER/NAME]
      The nightly's one tracking issue: opened when the nightly fails, commented on when it fails again or passes.
  players.py release-check [--repo OWNER/NAME] [--branch develop] [--max-age-hours 48]
      Whether the players allow a release (CONTRIBUTING.md, release steps): the latest full nightly and pre-release
      runs on the branch passed and started after the last change to the runtime or the suite, the nightly is recent,
      and no tracking issue is open. Release preparation (release-prepare.yml) runs it.
  players.py plan --suite nightly|pre-release [--configs a,b]
      The configurations of a workflow run (a job matrix).

The report is regression.py's: `regression.py report CORECLR_RUN --player PLAYER_RUN [--player ...]` calls report()
below. Checksums must equal the CoreCLR run's (blocking); the time gate is the 10% of 07-benchmark-methodology.md 7.3,
with the bounds of baseline.json's declarations, and blocks only where the measured noise floor allows it;
allocation is advisory (B-6). Standard library only.
"""
import argparse
import datetime
import glob
import json
import math
import os
import re
import shlex
import shutil
import statistics
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import regression as rg  # noqa: E402
from regression import GateError  # noqa: E402

PLAYER_SRC = os.path.join(rg.SUITE, "Player")
DEFAULT_PROJECT = os.path.join(PLAYER_SRC, "obj", "Unity")
DEFAULT_BUILDS = os.path.join(PLAYER_SRC, "obj", "Builds")
HARNESS_PROJECT = os.path.join(rg.SUITE, "Harness", "NOPE.Regression.Harness.csproj")
PLAYER_NOISE_JSON = os.path.join(rg.SUITE, "results", "players", "noise-floor.json")
REPO_MANIFEST = os.path.join(rg.REPO, "Packages", "manifest.json")
UNITY_VERSION = "6000.0.85f2"  # the LTS of CI (unity-tests.yml)
BUILD_METHOD = "NOPE.Regression.Player.Editor.RegressionPlayerBuild.Build"
VARIANT_DEFINE_PREFIX = "NOPE_REGRESSION_VARIANT_"
PRODUCT = "regression"
EXIT_REFUSED = 3
WORKFLOW = "benchmark-players.yml"
TRACKING_TITLE = "Nightly player benchmarks fail on develop (#97)"

# The player configurations (07-benchmark-methodology.md, B-5). `player` is the name baseline.json's declarations use
# (regression.PLAYERS); `gated` says whether the 10% time gate applies (IL2CPP Faster (smaller) builds is informational).
CONFIGS = {
    "mono": {"backend": "Mono", "configuration": "Release", "il2cpp": None, "codegen": None,
             "player": "mono", "gated": True, "label": "Mono"},
    "il2cpp-release": {"backend": "IL2CPP", "configuration": "Release", "il2cpp": "Release", "codegen": "OptimizeSpeed",
                       "player": "il2cpp-release", "gated": True, "label": "IL2CPP Faster runtime, Release"},
    "il2cpp-master": {"backend": "IL2CPP", "configuration": "Master", "il2cpp": "Master", "codegen": "OptimizeSpeed",
                      "player": "il2cpp-master", "gated": True, "label": "IL2CPP Faster runtime, Master"},
    "il2cpp-smaller": {"backend": "IL2CPP", "configuration": "Release", "il2cpp": "Release", "codegen": "OptimizeSize",
                       "player": None, "gated": False, "label": "IL2CPP Faster (smaller) builds, Release"},
    "unity7-coreclr": {"backend": "CoreCLR", "configuration": "Release", "il2cpp": None, "codegen": None,
                       "player": "unity7-coreclr", "gated": True, "label": "Unity 7 CoreCLR"},
}
SUITES = {"nightly": ["mono", "il2cpp-release"], "pre-release": ["il2cpp-master", "il2cpp-smaller"]}

# The Mono / IL2CPP time gate (7.3): slower by more than 10% in any scenario. A worst case declared in baseline.json may
# set a tighter player_bound for its scenario (regression.PLAYER_CEILING is the ceiling of any bound).
PLAYER_TIME_RATIO = 1.0 + rg.PLAYER_CEILING
# Heap growth comes in blocks: 4 KB of the Boehm heap (Mono, IL2CPP), an 8 KB allocation context on CoreCLR (Unity 7).
# Up to one of them over 256,000 operations (0.03 B/op) is the runtime, not the scenario.
HEAP_BLOCK = 8192
PLAYER_MODES = ("verify", "mixed")
PLAYER_MODE_STATES = ("pending", "done", "failed", "refused", "skipped")
PROCESS_TIMEOUT_S = 900

# NuGet packages of a variant's CoreCLR project and their Unity counterparts: (UPM package, the asmdef to reference).
# A variant that needs another package (#86: CSharpFunctionalExtensions) adds it here; an unknown one fails the setup.
UNITY_PACKAGES = {"UniTask": ("com.cysharp.unitask", "UniTask")}
NOT_CODE_PACKAGES = {"Microsoft.CodeAnalysis.NetAnalyzers"}
SDK_DEFINE = re.compile(r"^(TRACE|DEBUG|RELEASE|NET|NETSTANDARD|NETCOREAPP|NETFRAMEWORK)(\d[\d_]*)?$|_OR_GREATER$")


# ---------------------------------------------------------------------------------------------------- setup

def evaluate(project):
    """What MSBuild compiles for project (Release): its Compile items, the defines it adds, its assembly metadata."""
    cmd = ["dotnet", "msbuild", project, "-nologo", "-p:Configuration=Release",
           "-getProperty:AssemblyName", "-getProperty:DefineConstants", "-getProperty:LangVersion",
           "-getItem:Compile", "-getItem:AssemblyMetadata", "-getItem:PackageReference", "-getItem:ProjectReference"]
    r = subprocess.run(cmd, capture_output=True, text=True, cwd=rg.DOTNET,
                       env=dict(os.environ, DOTNET_CLI_UI_LANGUAGE="en"))
    if r.returncode != 0:
        raise GateError("MSBuild could not evaluate {}: {}".format(os.path.relpath(project, rg.REPO),
                                                                    (r.stdout + r.stderr).strip()[-2000:]))
    try:
        data = json.loads(r.stdout)
    except ValueError as e:
        raise GateError("MSBuild's evaluation of {} is not JSON ({}); the .NET SDK must be 8.0.100 or newer "
                        "(-getItem)".format(os.path.relpath(project, rg.REPO), e))
    return describe_project(project, data)


def describe_project(project, data):
    """The Unity assembly of an evaluated project: {name, files: [(source, path in the assembly)], defines, metadata,
    packages, references}. GateError for what a player cannot compile the same way."""
    props, items = data.get("Properties", {}), data.get("Items", {})
    name = props.get("AssemblyName")
    if not rg.is_text(name):
        raise GateError("{}: no AssemblyName".format(project))
    project_dir = os.path.dirname(os.path.abspath(project))
    files = []
    for item in items.get("Compile", []):
        source = item.get("FullPath") or os.path.join(project_dir, item["Identity"])
        link = item.get("Link") or os.path.relpath(source, project_dir)
        if link.startswith(".."):
            link = os.path.basename(source)
        files.append((source, link.replace("\\", "/")))
    if not files:
        raise GateError("{}: compiles no file".format(name))
    if any(os.path.basename(s) == "Missing.cs" for s, _ in files):
        raise GateError("{} compiles the stub Variants/Missing.cs: its NOPE sources are not on disk; run "
                        "`regression.py fetch-baseline` first".format(name))
    defines = [d for d in (props.get("DefineConstants") or "").split(";") if d and not SDK_DEFINE.search(d)]
    packages, references = [], []
    for p in items.get("PackageReference", []):
        if p["Identity"] in NOT_CODE_PACKAGES:
            continue
        if p["Identity"] not in UNITY_PACKAGES:
            raise GateError("{} references the NuGet package {}, which players.py's UNITY_PACKAGES does not map to a "
                            "Unity package".format(name, p["Identity"]))
        packages.append(p["Identity"])
        references.append(UNITY_PACKAGES[p["Identity"]][1])
    for p in items.get("ProjectReference", []):
        references.append(os.path.splitext(os.path.basename(p["Identity"].replace("\\", "/")))[0])
    metadata = [(m["Identity"], m.get("Value", "")) for m in items.get("AssemblyMetadata", [])]
    return {"name": name, "files": files, "defines": defines, "lang_version": props.get("LangVersion") or None,
            "metadata": metadata, "packages": packages, "references": references}


def variant_project(variant):
    return os.path.join(rg.SUITE, "Variants", variant, "NOPE.Regression.{}.csproj".format(variant))


def asmdef(name, references, define_constraints=(), editor=False, no_engine=False):
    return {"name": name, "rootNamespace": "", "references": list(references),
            "includePlatforms": ["Editor"] if editor else [], "excludePlatforms": [], "allowUnsafeCode": False,
            "overrideReferences": False, "precompiledReferences": [], "autoReferenced": False,
            "defineConstraints": list(define_constraints), "versionDefines": [], "noEngineReferences": no_engine}


def csharp_string(text):
    return '"' + text.replace("\\", "\\\\").replace('"', '\\"') + '"'


def write_assembly(folder, unit, define_constraints=(), no_engine=False):
    """Writes one evaluated project as a Unity assembly: its files, an asmdef, its defines and metadata (csc.rsp,
    AssemblyInfo.cs), so that it compiles in Unity as MSBuild compiles it."""
    os.makedirs(folder)
    for source, link in unit["files"]:
        target = os.path.join(folder, link)
        os.makedirs(os.path.dirname(target), exist_ok=True)
        shutil.copyfile(source, target)
    write_json(os.path.join(folder, unit["name"] + ".asmdef"),
               asmdef(unit["name"], unit["references"], define_constraints, no_engine=no_engine))
    rsp = ["-define:" + d for d in unit["defines"]]
    if unit.get("lang_version"):
        rsp.append("-langversion:" + unit["lang_version"])
    if rsp:
        with open(os.path.join(folder, "csc.rsp"), "w", encoding="utf-8") as fh:
            fh.write("\n".join(rsp) + "\n")
    if unit["metadata"]:
        with open(os.path.join(folder, "AssemblyInfo.Regression.cs"), "w", encoding="utf-8") as fh:
            fh.write("// Generated by tools/players.py from MSBuild's AssemblyMetadata items.\n")
            for key, value in unit["metadata"]:
                fh.write("[assembly: System.Reflection.AssemblyMetadata({}, {})]\n".format(csharp_string(key),
                                                                                           csharp_string(value)))


def write_json(path, data):
    with open(path, "w", encoding="utf-8") as fh:
        json.dump(data, fh, indent=2)
        fh.write("\n")


def unity_manifest(packages):
    """Packages/manifest.json of the players' project: the Unity packages the variants need, at the versions and from
    the registries of the repository's own Unity project (Packages/manifest.json)."""
    repo = rg.load(REPO_MANIFEST, "Packages/manifest.json")
    deps, scopes = {}, set()
    for p in packages:
        upm = UNITY_PACKAGES[p][0]
        if upm not in repo.get("dependencies", {}):
            raise GateError("Packages/manifest.json does not list {}, which the players need for {}".format(upm, p))
        deps[upm] = repo["dependencies"][upm]
        scopes.add(upm)
    registries = []
    for r in repo.get("scopedRegistries", []):
        mine = sorted(s for s in r.get("scopes", []) if s in scopes)
        if mine:
            registries.append({"name": r["name"], "url": r["url"], "scopes": mine})
    return {"dependencies": deps, "scopedRegistries": registries}


def link_xml(variants):
    lines = ["<!-- Generated by tools/players.py. Managed code stripping (IL2CPP, Minimal) keeps what the players reach",
             "     by reflection: the variant (Variant.Load, its [assembly: ScenarioCatalogue] type), the harness, the entry",
             "     point, and the attributes read before measuring. Without DebuggableAttribute every IL2CPP player would",
             "     refuse to report (RawResult.Unoptimized fails closed). -->",
             "<linker>",
             '  <assembly fullname="NOPE.Regression.Harness" preserve="all" />',
             '  <assembly fullname="NOPE.Regression.Player" preserve="all" />']
    lines += ['  <assembly fullname="NOPE.Regression.{}" preserve="all" ignoreIfMissing="1" />'.format(v) for v in variants]
    lines += ['  <assembly fullname="mscorlib">',
              '    <type fullname="System.Diagnostics.DebuggableAttribute" preserve="all" />',
              '    <type fullname="System.Reflection.AssemblyMetadataAttribute" preserve="all" />',
              "  </assembly>", "</linker>", ""]
    return "\n".join(lines)


def setup(args):
    project = os.path.abspath(args.project)
    variants = [v for v in args.variants.split(",") if v]
    harness = evaluate(HARNESS_PROJECT)
    units = [evaluate(variant_project(v)) for v in variants]
    for v, unit in zip(variants, units):
        if unit["name"] != "NOPE.Regression." + v:
            raise GateError("the project of {} builds {}, not NOPE.Regression.{}".format(v, unit["name"], v))
    assets = os.path.join(project, "Assets")
    root = os.path.join(assets, "Regression")
    if os.path.exists(root):
        shutil.rmtree(root)
    for stale in (root + ".meta", os.path.join(assets, "link.xml"), os.path.join(assets, "link.xml.meta")):
        if os.path.exists(stale):
            os.remove(stale)
    os.makedirs(os.path.join(project, "Packages"), exist_ok=True)
    # Unity's defaults every time: the build script sets what a configuration needs and records the rest, so a
    # setting left by an earlier build (a seed's -optimize-, say) must not survive into the next one.
    settings = os.path.join(project, "ProjectSettings")
    if os.path.exists(settings):
        shutil.rmtree(settings)
    os.makedirs(settings)
    with open(os.path.join(settings, "ProjectVersion.txt"), "w", encoding="utf-8") as fh:
        fh.write("m_EditorVersion: {}\n".format(args.unity_version))
    write_assembly(os.path.join(root, "Harness"), harness, no_engine=True)
    for v, unit in zip(variants, units):
        write_assembly(os.path.join(root, "Variants", v), unit, define_constraints=[VARIANT_DEFINE_PREFIX + v.upper()])
    for part in ("Runtime", "Editor"):
        shutil.copytree(os.path.join(PLAYER_SRC, part), os.path.join(root, "Player", part))
    with open(os.path.join(assets, "link.xml"), "w", encoding="utf-8") as fh:
        fh.write(link_xml(variants))
    write_json(os.path.join(project, "Packages", "manifest.json"),
               unity_manifest(sorted({p for u in units + [harness] for p in u["packages"]})))
    for v, unit in zip(variants, units):
        print("{}: {} files, defines {}, {}".format(unit["name"], len(unit["files"]), ",".join(unit["defines"]) or "none",
                                                    dict(unit["metadata"]).get("NopeVariantSource", "")))
    print("Unity project of the players: {}".format(os.path.relpath(project, rg.REPO)))
    return 0


# ---------------------------------------------------------------------------------------------------- build (local)

def build(args):
    if args.config not in CONFIGS:
        raise GateError("unknown configuration {}".format(args.config))
    out = os.path.abspath(os.path.join(args.builds, args.config))
    os.makedirs(out, exist_ok=True)
    log = os.path.join(out, "unity-build.log")
    cmd = [args.unity, "-batchmode", "-nographics", "-quit", "-projectPath", os.path.abspath(args.project),
           # P-13: a Unity 7 Editor compiles a player's C# the way it compiles its own, Debug in batch mode by default.
           "-releaseCodeOptimization", "-logFile", log, "-executeMethod", BUILD_METHOD,
           "-regressionConfig", args.config, "-regressionVariants", args.variants, "-regressionOut", out]
    if args.target:
        cmd += ["-regressionTarget", args.target]
    print("$ " + " ".join(shlex.quote(c) for c in cmd), flush=True)
    start = time.time()
    r = subprocess.run(cmd)
    print("build of {} took {:.0f} s, exit {} (log: {})".format(args.config, time.time() - start, r.returncode,
                                                                 os.path.relpath(log, rg.REPO)))
    return r.returncode


# ---------------------------------------------------------------------------------------------------- run

def read_build(variant_dir):
    path = os.path.join(variant_dir, "build.txt")
    if not os.path.exists(path):
        raise GateError("{} is missing: the player was not built by RegressionPlayerBuild".format(path))
    facts = {}
    with open(path, encoding="utf-8") as fh:
        for line in fh:
            key, eq, value = line.rstrip("\n").partition("=")
            if eq:
                facts[key] = value
    return facts


def executable(variant_dir, facts):
    if facts.get("target") == "StandaloneOSX":
        return os.path.join(variant_dir, facts["executable"], "Contents", "MacOS", PRODUCT)
    return os.path.join(variant_dir, facts["executable"])


class Refused(Exception):
    pass


def player_process(cmd, log, out_file, timeout=PROCESS_TIMEOUT_S):
    start = time.time()
    print("$ " + " ".join(cmd), flush=True)
    with open(log, "a", encoding="utf-8") as fh:
        fh.write("$ " + " ".join(cmd) + "\n")
        fh.flush()
        try:
            r = subprocess.run(cmd, stdout=fh, stderr=subprocess.STDOUT, timeout=timeout)
        except subprocess.TimeoutExpired:
            raise GateError("{} did not finish within {} s".format(os.path.basename(out_file), timeout))
    if r.returncode == EXIT_REFUSED and os.path.exists(out_file):
        data = rg.load(out_file)
        reasons = data.get("reasons") if isinstance(data, dict) else None
        raise Refused("; ".join(reasons) if isinstance(reasons, list) and reasons else "no reason given")
    if r.returncode != 0:
        with open(log, encoding="utf-8") as fh:
            tail = fh.read()[-3000:]
        raise GateError("the player exited with {} writing {}:\n{}".format(r.returncode, os.path.basename(out_file), tail))
    if not os.path.exists(out_file):
        raise GateError("the player exited with 0 but wrote no {} (see its log)".format(os.path.basename(out_file)))
    return time.time() - start


def run(args):
    if args.config not in CONFIGS:
        raise GateError("unknown configuration {}".format(args.config))
    if args.passes < 1:
        raise GateError("--passes must be at least 1")
    cfg = rg.load_baseline()
    builds = os.path.abspath(args.builds)
    names = [v for v in args.variants.split(",") if v]
    if len(names) != 2:
        raise GateError("--variants names two variants: the baseline role's and the candidate role's")
    variants = {"baseline": names[0], "candidate": names[0] if args.aa else names[1]}
    facts, exes = {}, {}
    for role, variant in variants.items():
        d = os.path.join(builds, variant)
        facts[role] = read_build(d)
        if facts[role].get("result") != "Succeeded":
            raise GateError("{}: the build of the {} player did not succeed ({})".format(d, variant, facts[role].get("result")))
        if facts[role].get("config") != args.config:
            raise GateError("{} holds a {} player, not {}".format(d, facts[role].get("config"), args.config))
        exes[role] = executable(d, facts[role])
        if not os.path.exists(exes[role]):
            raise GateError("{} is missing".format(exes[role]))
    out = os.path.abspath(args.out)
    logs = os.path.join(out, "logs")
    os.makedirs(logs, exist_ok=True)
    for old in glob.glob(os.path.join(out, "*.json")):
        os.remove(old)
    log = os.path.join(out, "run.log")
    open(log, "w", encoding="utf-8").close()
    launcher = shlex.split(args.launcher) if args.launcher else []
    env = {
        "schema": 1,
        "kind": "player",
        "config": args.config,
        "aa": args.aa,
        "passes": args.passes,
        "quick": args.quick,
        "event": os.environ.get("GITHUB_EVENT_NAME") or "local",
        "modes": {"verify": "pending", "mixed": "pending"},
        "machine": rg.machine(),
        "launcher": " ".join(launcher) or None,
        "candidate_commit": rg.git("rev-parse", "HEAD"),
        "candidate_describe": rg.git("log", "-1", "--format=%h %s"),
        "candidate_head": os.environ.get("REGRESSION_HEAD_SHA") or None,
        "candidate_changes": rg.git("status", "--porcelain", "--", rg.RUNTIME_PATH, os.path.relpath(rg.SUITE, rg.REPO)) != "",
        "release": cfg["release"],
        "release_commit": cfg.get("commit"),
        "builds": facts,
        "refused": None,
        "durations_s": {},
        "github": {k: os.environ.get(v) for k, v in (("repository", "GITHUB_REPOSITORY"), ("run_id", "GITHUB_RUN_ID"),
                                                       ("run_attempt", "GITHUB_RUN_ATTEMPT"), ("sha", "GITHUB_SHA"),
                                                       ("ref", "GITHUB_REF"))},
    }

    def save_environment():
        with open(os.path.join(out, "environment.json"), "w", encoding="utf-8") as fh:
            rg.dump(env, fh)

    def launch(role, name, extra):
        out_file = os.path.join(out, name)
        cmd = launcher + [exes[role], "-batchmode", "-nographics", "-logFile", os.path.join(logs, name[:-5] + ".log"),
                          "-regressionRole", role, "-regressionOut", out_file] + extra
        return player_process(cmd, log, out_file)

    def phase(mode, work):
        try:
            env["durations_s"][mode] = round(work(), 1)
        except Refused as e:
            env["modes"][mode] = "refused"
            env["refused"] = str(e)
            save_environment()
            raise GateError("the {} player refused to report (P-13 and the build checks): {}".format(args.config, e))
        except GateError:
            env["modes"][mode] = "failed"
            save_environment()
            raise
        env["modes"][mode] = "done"
        save_environment()

    quick = ["-regressionQuick"] if args.quick else []
    save_environment()
    phase("verify", lambda: sum(launch(role, "verify-{}.json".format(role), ["-regressionMode", "verify"])
                                for role in rg.ROLES))
    phase("mixed", lambda: sum(
        launch(role, rg.mixed_name(p, order, vorder, role),
               ["-regressionMode", "mixed", "-regressionOrder", order, "-regressionVariantOrder", vorder,
                "-regressionPass", str(p)] + quick)
        for p, order, vorder, role in rg.mixed_plan(args.passes)))
    print("durations (s): " + ", ".join("{} {:.0f}".format(k, v) for k, v in env["durations_s"].items()))
    return 0


# ---------------------------------------------------------------------------------------------------- the run's files

PLAYER_VERIFY_ROW = (
    ("id", rg.is_text, "a scenario id"),
    ("name", lambda v: isinstance(v, str), "text"),
    ("kind", lambda v: v in rg.KINDS, "sync, async or exceptional"),
    ("ops", lambda v: rg.is_int(v) and v > 0, "a positive integer"),
    ("zero_allocation", lambda v: isinstance(v, bool), "true or false"),
    ("checksum", rg.is_int, "an integer"),
    ("checksum_stable", lambda v: isinstance(v, bool), "true or false"),
    ("alloc_calls", lambda v: rg.is_int(v) and v > 0, "a positive number of calls"),
    ("alloc_collections", lambda v: rg.is_int(v) and v >= 0, "a number of collections (0 or more)"),
    ("alloc_collections_again", lambda v: rg.is_int(v) and v >= 0, "a number of collections (0 or more)"),
    ("alloc_heap_growth_bytes", rg.is_int, "a number of bytes"),
    ("alloc_heap_growth_bytes_again", rg.is_int, "a number of bytes"),
)
RUNTIME_KEYS = ("name", "description", "os", "arch", "cpu", "configuration", "unity_version", "scripting_backend",
                "player_config")


def read_player_environment(run_dir):
    path = os.path.join(run_dir, "environment.json")
    if not os.path.exists(path):
        raise GateError("the player run in {} did not get far enough to be judged: no environment.json (see its "
                        "run.log)".format(run_dir))
    env = rg.load(path)
    if not isinstance(env, dict) or env.get("kind") != "player":
        raise GateError("{}: not the environment of a player run (players.py run)".format(path))
    checks = (
        ("config", lambda v: v in CONFIGS, "one of " + ", ".join(CONFIGS)),
        ("aa", lambda v: isinstance(v, bool), "true or false"),
        ("quick", lambda v: isinstance(v, bool), "true or false"),
        ("passes", lambda v: rg.is_int(v) and v >= 1, "a number of passes (1 or more)"),
        ("modes", lambda v: isinstance(v, dict) and set(v) == set(PLAYER_MODES)
         and all(s in PLAYER_MODE_STATES for s in v.values()), "verify and mixed, each " + ", ".join(PLAYER_MODE_STATES)),
        ("machine", lambda v: isinstance(v, dict) and rg.is_text(v.get("cpu")) and rg.is_text(v.get("host")),
         "the machine (cpu, host)"),
        ("candidate_commit", rg.is_text, "a commit"),
        ("builds", lambda v: isinstance(v, dict) and set(v) == set(rg.ROLES) and all(isinstance(b, dict) for b in v.values()),
         "the build facts of both roles"),
    )
    for key, test, what in checks:
        if key not in env or not test(env[key]):
            raise GateError("{}: '{}' must be {}, not {!r}".format(path, key, what, env.get(key)))
    if env.get("refused"):
        raise GateError("the {} player refused to report: {}".format(env["config"], env["refused"]))
    for mode in PLAYER_MODES:
        if env["modes"][mode] != "done":
            raise GateError("{} mode of the {} player run did not finish ({}): see its run.log".format(
                mode, env["config"], env["modes"][mode]))
    return env


def read_player_verify(run_dir, role):
    name = "verify-{}.json".format(role)
    if not os.path.exists(os.path.join(run_dir, name)):
        raise GateError("the player run lacks {} (see run.log)".format(name))
    data = rg.read_result(run_dir, name, "verify")
    for key in ("variant", "source", "role"):
        if not rg.is_text(data.get(key)):
            raise GateError("{}: '{}' is missing".format(name, key))
    if data["role"] != role:
        raise GateError("{}: the role is {}".format(name, data["role"]))
    check_runtime(data.get("runtime"), name)
    for k, row in enumerate(data["rows"]):
        rg.check_row(row, PLAYER_VERIFY_ROW, rg.where_row(name, k, row))
    return data


def check_runtime(rt, where):
    if not (isinstance(rt, dict) and all(rg.is_text(rt.get(k)) for k in RUNTIME_KEYS)
            and isinstance(rt.get("development_build"), bool) and isinstance(rt.get("assemblies"), dict)):
        raise GateError("{}: 'runtime' must describe the player ({}, development_build, assemblies)".format(
            where, ", ".join(RUNTIME_KEYS)))


def runtime_problems(env, files):
    """What makes the players unfit to compare: a file whose runtime is not the configuration's, two Unity versions, a
    development player, an assembly whose optimization the player could not confirm (P-13, checked again here)."""
    config = CONFIGS[env["config"]]
    out, versions = [], set()
    for name, data in files:
        rt = data.get("runtime") or {}
        versions.add(rt.get("unity_version"))
        want = {"player_config": env["config"], "scripting_backend": config["backend"],
                "configuration": config["configuration"]}
        if config["il2cpp"]:
            want["il2cpp_compiler_configuration"] = config["il2cpp"]
            want["il2cpp_code_generation"] = config["codegen"]
        for key, value in want.items():
            if rt.get(key) != value:
                out.append("{}: {} is {!r}, but the {} configuration is {!r}".format(name, key, rt.get(key), env["config"],
                                                                                  value))
        if rt.get("development_build") is not False:
            out.append("{}: a development player; the measured configuration is a release player".format(name))
        for assembly, modes in sorted(rt.get("assemblies", {}).items()):
            if not isinstance(modes, str) or "DisableOptimizations" in modes or "no DebuggableAttribute" in modes:
                out.append("{}: {} is not known to be optimized ({}): P-13".format(name, assembly, modes))
    if len(versions) > 1:
        out.append("the players ran {} Unity versions: {}".format(len(versions), ", ".join(sorted(map(str, versions)))))
    return sorted(set(out))


# ---------------------------------------------------------------------------------------------------- the CoreCLR reference

def read_reference(run_dir):
    """The CoreCLR run the players' checksums are compared with: its verify files (regression.py run, any mode)."""
    env = rg.read_environment(run_dir)
    verify = {role: rg.read_verify(run_dir, role) for role in rg.ROLES}
    sums = {}
    for role in rg.ROLES:
        for r in verify[role]["rows"]:
            sums.setdefault(r["id"], set()).add(r["checksum"])
    split = sorted(sid for sid, s in sums.items() if len(s) > 1)
    if split:
        raise GateError("the CoreCLR reference run {} disagrees with itself on {}: its own checksums are not a "
                        "reference".format(run_dir, ", ".join(split)))
    return {"checksums": {sid: next(iter(s)) for sid, s in sums.items()}, "commit": env["candidate_commit"],
            "framework": env["framework"], "runtime": verify["baseline"]["runtime"].get("description"),
            "ids": [r["id"] for r in verify["baseline"]["rows"]]}


# ---------------------------------------------------------------------------------------------------- analysis

def allocation(row):
    """B-6, advisory: what the player saw while the scenario ran (collections, heap growth), in both measurements."""
    collections = max(row["alloc_collections"], row["alloc_collections_again"])
    growth = max(row["alloc_heap_growth_bytes"], row["alloc_heap_growth_bytes_again"])
    ops = row["alloc_calls"] * row["ops"]
    if collections == 0 and growth <= HEAP_BLOCK:
        return {"verdict": "0 B", "collections": 0, "heap_growth_bytes": growth, "ops": ops, "b_op": 0.0}
    return {"verdict": "allocates", "collections": collections, "heap_growth_bytes": growth, "ops": ops,
            "b_op": round(growth / ops, 3) if collections == 0 else None}


def more_collections(baseline, candidate):
    """More collections over the same calls: more allocated bytes. A collection's timing is the heap's, so a few more
    than the baseline's (10%, and at least 3) are not a signal."""
    return candidate > baseline * 1.1 and candidate - baseline >= 3


def alloc_text(a):
    if a["verdict"] == "0 B":
        return "0 B"
    if a["b_op"] is not None:
        return "~{:g} B/op".format(a["b_op"])
    return "{} collection(s)".format(a["collections"])


def time_gate(config, floor):
    """('blocking' | 'advisory' | 'informational', why) for a configuration's 10% time gate (7.3: a gate blocks only on
    a runner whose measured noise floor is below it; the threshold wants about three times the floor)."""
    if not CONFIGS[config]["gated"]:
        return "informational", "{} is informational (B-5)".format(CONFIGS[config]["label"])
    f = (floor or {}).get(config)
    if not f or not f.get("mixed_range"):
        return "advisory", "no noise floor is measured for {} (results/players/noise-floor.json)".format(config)
    low, high = f["mixed_range"]
    worst = max(high - 1, 1 - low)
    runs = len(f.get("runs", []))
    if runs < 3:
        return "advisory", "the noise floor of {} rests on {} run(s), fewer than three".format(config, runs)
    if worst >= rg.PLAYER_CEILING:
        return "advisory", ("the noise floor of {} reaches {:.1%} in runs of the same code, at or above the {:.0%} "
                            "gate".format(config, worst, rg.PLAYER_CEILING))
    if 3 * f["mixed_p90_deviation"] > rg.PLAYER_CEILING:
        return "advisory", ("three times the noise floor of {} (90% of rows within ±{:.1%}) is above the {:.0%} gate "
                            "(7.3)".format(config, f["mixed_p90_deviation"], rg.PLAYER_CEILING))
    return "blocking", ("the noise floor of {} (largest deviation in runs of the same code {:.1%}, 90% of rows within "
                        "±{:.1%}) allows it: three times the 90% figure is within the gate".format(
                            config, worst, f["mixed_p90_deviation"]))


def bounds(cfg, config):
    """Per scenario, the time bound on this player: 10%, or a declared worst case's tighter player_bound."""
    out = {}
    for e in cfg.get("declared", []):
        if e.get("kind") == "worst-case" and isinstance(e.get("player_bound"), (int, float)):
            out[e["scenario"]] = min(e["player_bound"], rg.PLAYER_CEILING)
    return out


def analyse(run_dir, cfg, reference, event=None, floor=None):
    """Everything the players' report shows, as one JSON-able dict (also the table #86 and the README reuse).
    GateError when the run cannot be judged; every other failure is a line of `blocking`."""
    problems = rg.validate_baseline(cfg)
    expected = cfg["catalogue"]
    env = read_player_environment(run_dir)
    config = env["config"]
    verify = {role: read_player_verify(run_dir, role) for role in rg.ROLES}
    mixed = rg.read_mixed(run_dir, env, verify)
    for m in mixed:
        check_runtime(m.get("runtime"), "a mixed file")

    blocking, notes, warnings = ["baseline.json: " + p for p in problems], [], []
    for role in rg.ROLES:
        blocking += rg.catalogue_problems(expected, verify[role]["rows"], role)
    blocking += ["{} player: {}".format(config, p) for p in
                 runtime_problems(env, [("verify-" + r + ".json", verify[r]) for r in rg.ROLES]
                                  + [("mixed file", m) for m in mixed])]
    blocking += rg.run_problems(env, verify, cfg, event)
    if reference["commit"] != env["candidate_commit"]:
        blocking.append("the CoreCLR reference ran {}, the players {}: the checksums must come from one commit".format(
            reference["commit"][:12], env["candidate_commit"][:12]))
    if env["quick"]:
        notes.append("quick settings: the times are not numbers")

    gate, gate_why = time_gate(config, floor)
    bound = bounds(cfg, config)
    rows = {role: {r["id"]: r for r in verify[role]["rows"]} for role in rg.ROLES}
    samples, mixed_sums = {}, {}
    for m in mixed:
        for r in m["rows"]:
            samples.setdefault(r["id"], {}).setdefault((m["order"], m["variant_order"], m["role"]), []).append(r["median_ns"])
            mixed_sums.setdefault(r["id"], set()).add(r["checksum"])
    cells = {sid: {k: statistics.median(v) for k, v in per.items()} for sid, per in samples.items()}

    scenarios = []
    for sid in expected:
        base, cand = rows["baseline"].get(sid), rows["candidate"].get(sid)
        if base is None or cand is None:
            continue
        s = {"id": sid, "name": cand["name"], "kind": cand["kind"], "ops": cand["ops"], "zero_allocation": cand["zero_allocation"]}
        want = reference["checksums"].get(sid)
        seen = {base["checksum"], cand["checksum"]} | mixed_sums.get(sid, set())
        ok = want is not None and seen == {want} and base["checksum_stable"] and cand["checksum_stable"]
        s["checksum"] = {"coreclr": want, "baseline": base["checksum"], "candidate": cand["checksum"], "ok": ok}
        if want is None:
            blocking.append("{}: the CoreCLR reference run has no checksum for it".format(sid))
        elif not ok:
            blocking.append("{}: checksum mismatch in the {} player (CoreCLR {}, the player's values {}{})".format(
                sid, config, want, sorted(seen),
                "" if base["checksum_stable"] and cand["checksum_stable"] else "; a variant returned two values"))

        alloc = {"baseline": allocation(base), "candidate": allocation(cand)}
        s["allocation"] = alloc
        if cand["zero_allocation"]:
            for role in rg.ROLES:
                if alloc[role]["verdict"] != "0 B":
                    notes.append("{}: zero-allocation on CoreCLR, but the {} player saw {} in the {} role (B-6, advisory)"
                                 .format(sid, config, alloc_text(alloc[role]), role))
        elif alloc["candidate"]["verdict"] != "0 B" and alloc["baseline"]["verdict"] == "0 B":
            notes.append("{}: the candidate allocates in the {} player ({}), {} did not (B-6, advisory)".format(
                sid, config, alloc_text(alloc["candidate"]), cfg.get("release")))
        elif more_collections(alloc["baseline"]["collections"], alloc["candidate"]["collections"]):
            notes.append("{}: {} collections in the candidate against {} in {} over the same calls in the {} player "
                         "(B-6, advisory)".format(sid, alloc["candidate"]["collections"], alloc["baseline"]["collections"],
                                                  cfg.get("release"), config))

        if sid in cells:
            stat = rg.b4(cells[sid])
            if stat:
                limit = 1 + bound.get(sid, rg.PLAYER_CEILING)
                stat["bound"] = round(limit, 4)
                stat["slower"] = stat["statistic"] > limit
                s["mixed"] = stat
        scenarios.append(s)

    by_id = {s["id"]: s for s in scenarios}
    slow = [s for s in scenarios if s.get("mixed", {}).get("slower")]
    declared = [] if problems else [evaluate_declared(e, by_id, config) for e in cfg.get("declared", [])]
    failed_declared = ["{} {} on {}: {}".format(d["kind"], d["scenario"], config, what)
                       for d in declared for name, what, ok in d["checks"] if ok is False]
    time_failures = ["{}: {:.3f} in the {} player, above its bound {:.2f} (worse scenario order: {}, {:+.2f} ns)".format(
        s["id"], s["mixed"]["statistic"], config, s["mixed"]["bound"], s["mixed"]["worse_order"], s["mixed"]["delta_ns"])
        for s in slow] + failed_declared
    if gate == "blocking":
        blocking += time_failures
    elif time_failures:
        warnings += ["time ({} on {}: {}): {}".format(gate, config, gate_why, t) for t in time_failures]
    calibration = rg.b4(cells[rg.MIXED_CALIBRATION]) if rg.MIXED_CALIBRATION in cells else None
    if calibration and any(abs(math.log(o["ratio"])) > math.log(rg.TIME_RATIO) for o in calibration["orders"].values()):
        notes.append("the calibration loop differs by more than {:.0%} between the roles' processes ({}): the machine was "
                     "disturbed and the time table is not to be trusted".format(
                         rg.TIME_RATIO - 1, ", ".join("{} {:.3f}".format(k, o["ratio"])
                                                      for k, o in calibration["orders"].items())))
    return {
        "schema": 1,
        "suite": "NOPE regression benchmarks (#97), Unity players",
        "config": config,
        "player": CONFIGS[config]["player"],
        "environment": player_environment(env, verify, cfg, reference),
        "aa": env["aa"],
        "release": cfg.get("release"),
        "thresholds": {"ratio": PLAYER_TIME_RATIO, "bounds": bound, "timing": gate, "timing_why": gate_why},
        "scenarios": scenarios,
        "calibration": calibration,
        "declared": declared,
        "blocking": blocking,
        "warnings": warnings,
        "notes": notes,
    }


def player_environment(env, verify, cfg, reference):
    rt = verify["candidate"]["runtime"]
    m = env["machine"]
    build = env["builds"]["candidate"]
    commit = env["candidate_commit"][:12]
    if env.get("candidate_head"):
        commit += " (merge of head {})".format(env["candidate_head"][:12])
    if env.get("candidate_changes"):
        commit += " with uncommitted changes"
    il2cpp = ""
    if rt.get("il2cpp_compiler_configuration"):
        il2cpp = ", IL2CPP compiler configuration {}, code generation {}".format(rt["il2cpp_compiler_configuration"],
                                                                                rt.get("il2cpp_code_generation"))
    line = ("Unity {} {} player ({}{}), stripping {}, {} GC; {} {}; {} ({} cores), {}; candidate {}, {}; baseline {}; "
            "{} passes; checksums against CoreCLR {} ({}){}{}").format(
        rt["unity_version"], rt["scripting_backend"], CONFIGS[env["config"]]["label"], il2cpp, rt.get("managed_stripping"),
        rt.get("gc"), rt["os"], rt["arch"], rt["cpu"], rt.get("processors"), m["host"], verify["candidate"]["source"],
        commit, verify["baseline"]["source"], env["passes"], reference["runtime"], reference["framework"],
        ", A/A (the baseline in both roles)" if env["aa"] else "", ", quick settings (not for numbers)" if env["quick"] else "")
    return {"line": line, "config": env["config"], "runtime": rt, "machine": m, "event": env.get("event"),
            "candidate_commit": env["candidate_commit"], "candidate_head": env.get("candidate_head"),
            "candidate_changes": env.get("candidate_changes"), "candidate_source": verify["candidate"]["source"],
            "baseline_source": verify["baseline"]["source"], "baseline_commit": cfg.get("commit"),
            "builds": env["builds"], "passes": env["passes"], "quick": env["quick"], "modes": env["modes"],
            "launcher": env.get("launcher"), "durations_s": env.get("durations_s"), "github": env.get("github"),
            "build_seconds": build.get("build_seconds")}


def evaluate_declared(e, scenarios, config):
    """A declared worst case or trade on this player (7.3): the worst case within its player bound and every target
    faster by more than it loses; a trade faster on Mono and IL2CPP Release. The recorded ratio is shown next to the
    measured one."""
    out = {"kind": e["kind"], "scenario": e["scenario"], "issue": e.get("issue"), "checks": []}
    player = CONFIGS[config]["player"]
    recorded = (e.get("players") or {}).get(player) or {}
    r = scenarios.get(e["scenario"], {}).get("mixed", {}).get("statistic")
    note = " (recorded {})".format(recorded["ratio"]) if "ratio" in recorded else ""
    if r is None:
        out["checks"].append((config, "not measured", None))
        return out
    if e["kind"] == "worst-case":
        limit = 1 + min(e.get("player_bound", rg.PLAYER_CEILING), rg.PLAYER_CEILING)
        out["checks"].append((config, "{:.3f} <= {:.3f}{}".format(r, limit, note), r <= limit))
        loss = max(0.0, r - 1)
        for t in e.get("targets", []):
            rt = scenarios.get(t, {}).get("mixed", {}).get("statistic")
            if rt is not None:
                out["checks"].append(("target " + t, "faster by {:.1%}, the worst case loses {:.1%}".format(1 - rt, loss),
                                      rt < 1.0 and (1 - rt) > loss))
    elif player in ("mono", "il2cpp-release"):
        out["checks"].append((config, "{:.3f} < 1.00{}".format(r, note), r < 1.0))
    else:
        out["checks"].append((config, "{:.3f}{} (a trade is judged on Mono and IL2CPP Release)".format(r, note), None))
    return out


# ---------------------------------------------------------------------------------------------------- report

def markdown(a, floor_entry=None):
    lines = []
    w = lines.append
    env = a["environment"]
    w("## Benchmark regression, Unity {} {} player ({}){}".format(env["runtime"]["unity_version"],
                                                                 env["runtime"]["scripting_backend"], a["config"],
                                                                 " — A/A run" if a["aa"] else ""))
    w("")
    w("`" + env["line"] + "`")
    w("")
    if a["blocking"]:
        w("### Blocking gates: **failed**")
        w("")
        for b in a["blocking"]:
            w("- " + b)
    else:
        w("### Blocking gates: passed")
        w("")
        w("Both players ran baseline.json's catalogue, built as the {} configuration with optimized code; every checksum "
          "of every process equals CoreCLR's.{}".format(
              a["config"], " The time gate passed too." if a["thresholds"]["timing"] == "blocking" else ""))
    w("")
    for n in a["warnings"]:
        w("- **warning:** " + n)
    for n in a["notes"]:
        w("- note: " + n)
    if a["warnings"] or a["notes"]:
        w("")
    w("### Checksums and allocation")
    w("")
    w("Checksums must equal the CoreCLR run's (blocking). Allocation is advisory (B-6): collections and heap growth over "
      "256,000 operations after a full collection; heap growth comes in blocks, so up to {} B counts as 0.".format(HEAP_BLOCK))
    w("")
    w("| Scenario | | Checksum | Zero-alloc (CoreCLR) | {} | Candidate |".format(a["release"]))
    w("|---|---|---|:---:|---:|---:|")
    for s in a["scenarios"]:
        c = s["checksum"]
        w("| {} | {} | {} | {} | {} | {} |".format(
            s["id"], s["name"], ("= CoreCLR " + str(c["coreclr"])) if c["ok"] else "**mismatch**",
            "yes" if s["zero_allocation"] else "", alloc_text(s["allocation"]["baseline"]),
            alloc_text(s["allocation"]["candidate"])))
    w("")
    gate = a["thresholds"]
    w("### Time ({})".format(gate["timing"]))
    w("")
    floor = ""
    if floor_entry:
        floor = " The noise floor (results/players/noise-floor.json, {}): {}.".format(
            floor_entry.get("measured", "?"), floor_entry.get("mixed", "?"))
    w("Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; "
      "the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound ({:.0%}, "
      "or a declared worst case's player_bound). The gate is {}: {}.{}".format(
          rg.PLAYER_CEILING, gate["timing"], gate["timing_why"], floor))
    w("")
    w("| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |")
    w("|---|---:|---:|---:|---:|---:|---:|---:|")
    for s in a["scenarios"]:
        m = s.get("mixed")
        if s["kind"] == "exceptional":
            continue
        w("| {} | {} | {} | {} | {} | {} | {} | {} |".format(
            s["id"], rg.fmt(m and m["baseline_ns"]), rg.fmt(m and m["candidate_ns"]),
            rg.fmt(m and m["orders"]["catalogue"]["ratio"], "{:.3f}"), rg.fmt(m and m["orders"]["reversed"]["ratio"], "{:.3f}"),
            (("**{:.3f}**" if m["slower"] else "{:.3f}").format(m["statistic"])) if m else "—",
            rg.fmt(m and m["bound"], "{:.2f}"), rg.fmt(m and m["delta_ns"], "{:+.2f}")))
    c = a.get("calibration")
    if c:
        w("| calibration (no library code) | {} | {} | {} | {} | {} | | {} |".format(
            rg.fmt(c["baseline_ns"]), rg.fmt(c["candidate_ns"]), rg.fmt(c["orders"]["catalogue"]["ratio"], "{:.3f}"),
            rg.fmt(c["orders"]["reversed"]["ratio"], "{:.3f}"), rg.fmt(c["statistic"], "{:.3f}"), rg.fmt(c["delta_ns"], "{:+.2f}")))
    w("")
    marked = [s["id"] for s in a["scenarios"] if s.get("mixed", {}).get("slower")]
    w("Marked slower: " + (", ".join(marked) if marked else "none") + ". X1 (exceptional) has a checksum and no time in "
      "the players: its cost is the exception's (B-1).")
    w("")
    if a["declared"]:
        w("### Declared trades and worst cases (baseline.json)")
        w("")
        for d in a["declared"]:
            w("- **{}** {} (#{}):".format(d["kind"], d["scenario"], d["issue"]))
            for name, what, ok in d["checks"]:
                w("  - {}: {} {}".format(name, what, "" if ok is None else ("✓" if ok else "✗")))
        w("")
    return "\n".join(lines) + "\n"


def read_floor():
    if not os.path.exists(PLAYER_NOISE_JSON):
        return None
    what = os.path.relpath(PLAYER_NOISE_JSON, rg.SUITE)
    floor = rg.load(PLAYER_NOISE_JSON, what)
    if not (isinstance(floor, dict) and all(isinstance(v, dict) for v in floor.values())):
        raise GateError("{}: must be an object with an object per player configuration".format(what))
    return floor


def report(args):
    """regression.py report RUN --player DIR...: one report per player run, RUN being the CoreCLR checksum reference."""
    cfg = rg.load_baseline()
    event = os.environ.get("GITHUB_EVENT_NAME") or None
    code = 0
    try:
        reference = read_reference(args.run)
        floor = read_floor()
    except GateError as e:
        write_summary(args.summary, "## Benchmark regression, players\n\n### Blocking gates: **failed**\n\nThe run cannot "
                                    "be judged: {}\n\n".format(e))
        raise
    for d in args.player:
        try:
            a = analyse(d, cfg, reference, event=event, floor=floor)
        except GateError as e:
            write_summary(args.summary, "## Benchmark regression, players ({})\n\n### Blocking gates: **failed**\n\nThe run "
                                        "cannot be judged: {}\n\n".format(os.path.basename(os.path.normpath(d)), e))
            print("::error title=Benchmark players::" + str(e).splitlines()[0])
            print(str(e), file=sys.stderr)
            code = 1
            continue
        text = markdown(a, (floor or {}).get(a["config"]))
        print(text)
        write_summary(args.summary, text)
        if args.tables:
            os.makedirs(args.tables, exist_ok=True)
            stem = "players-{}{}".format(a["config"], "-aa" if a["aa"] else "")
            with open(os.path.join(args.tables, stem + ".json"), "w", encoding="utf-8") as fh:
                rg.dump(a, fh)
            with open(os.path.join(args.tables, stem + ".md"), "w", encoding="utf-8") as fh:
                fh.write(text)
        for n in a["warnings"]:
            print("::warning title=Benchmark players ({})::{}".format(a["config"], n))
        for b in a["blocking"]:
            print("::error title=Benchmark players gate ({})::{}".format(a["config"], b))
        if a["blocking"]:
            code = 1
    return code


def write_summary(path, text):
    if path:
        with open(path, "a", encoding="utf-8") as fh:
            fh.write(text)


# ---------------------------------------------------------------------------------------------------- noise floor

def noise_floor(tables):
    """The players' noise floor, per configuration, from the tables of runs whose roles ran the same code."""
    out = {}
    for t in tables:
        f = out.setdefault(t["config"], {"runs": [], "mixed": [], "marked": set()})
        env = t["environment"]
        f["runs"].append({"commit": env["candidate_commit"][:12], "aa": t["aa"], "runner": env["machine"]["host"],
                          "cpu": env["machine"]["cpu"], "unity": env["runtime"]["unity_version"],
                          "github_run": (env.get("github") or {}).get("run_id"),
                          "github_attempt": (env.get("github") or {}).get("run_attempt")})
        for s in t["scenarios"]:
            if s.get("mixed"):
                f["mixed"].append((s["mixed"]["statistic"], s["id"]))
                if s["mixed"]["statistic"] > PLAYER_TIME_RATIO:
                    f["marked"].add(s["id"])
    result = {}
    for config, f in sorted(out.items()):
        values = sorted(f["mixed"])
        if not values:
            continue
        devs = sorted(abs(v - 1) for v, _ in values)
        p90 = devs[min(len(devs) - 1, int(math.ceil(0.9 * len(devs))) - 1)]
        result[config] = {
            "runs": f["runs"],
            "marked_slower": sorted(f["marked"]),
            "mixed_range": [round(values[0][0], 4), round(values[-1][0], 4)],
            "mixed_p90_deviation": round(p90, 4),
            "mixed": "{:.3f} to {:.3f} (largest {}), 90% of rows within ±{:.1%}".format(values[0][0], values[-1][0],
                                                                                       values[-1][1], p90),
            "measured": "{} run(s) of the same code in both roles on {} ({})".format(
                len(f["runs"]), ", ".join(sorted({r["runner"] for r in f["runs"]})),
                ", ".join(sorted({r["cpu"] for r in f["runs"]}))),
        }
        result[config]["time_gate"] = list(time_gate(config, result))
    return result


def noise(args):
    tables = [rg.load(p) for p in args.tables]
    for p, t in zip(args.tables, tables):
        if not isinstance(t, dict) or t.get("config") not in CONFIGS:
            raise GateError("{} is not a player table (report --player --tables)".format(p))
        if not (t["aa"] or args.identical):
            raise GateError("{} is not an A/A run; pass --identical if its two variants compiled the same sources".format(p))
    result = noise_floor(tables)
    for config, e in result.items():
        print("{}: {}; mixed {}; marked slower: {}; time gate {}".format(
            config, e["measured"], e["mixed"], ", ".join(e["marked_slower"]) or "none", e["time_gate"][0]))
    if args.write:
        os.makedirs(os.path.dirname(os.path.abspath(args.write)), exist_ok=True)
        with open(args.write, "w", encoding="utf-8") as fh:
            rg.dump(result, fh)
    return 0


# ---------------------------------------------------------------------------------------------------- the nightly's issue

def gh(*args, stdin=None):
    r = subprocess.run(["gh"] + list(args), input=stdin, capture_output=True, text=True)
    if r.returncode != 0:
        raise GateError("gh {} failed: {}".format(" ".join(args[:3]), (r.stderr or r.stdout).strip()))
    return r.stdout


def open_tracking_issue(repo):
    out = gh("issue", "list", "--repo", repo, "--state", "open", "--search", 'in:title "{}"'.format(TRACKING_TITLE),
             "--json", "number,title", "--limit", "20")
    found = [i for i in json.loads(out or "[]") if i.get("title") == TRACKING_TITLE]
    return min(i["number"] for i in found) if found else None


def tracking_body(status, tables_dir, run_url, sha):
    lines = []
    if status == "failed":
        lines.append("The nightly player benchmarks failed on `develop` at {} ([run]({})).".format(sha[:12], run_url))
        lines.append("")
        found = False
        for path in sorted(glob.glob(os.path.join(tables_dir or "", "players-*.json"))):
            t = rg.load(path)
            if t.get("blocking"):
                found = True
                lines.append("**{}**:".format(t.get("config")))
                lines += ["- " + b for b in t["blocking"][:20]]
                lines.append("")
        if not found:
            lines.append("No table names a failed gate: a build or a player run failed before the gates (see the run's log).")
            lines.append("")
        lines.append("A release waits until this issue is closed (CONTRIBUTING.md, release steps; "
                     "`players.py release-check`). Close it once the cause is fixed and a nightly has passed again.")
    else:
        lines.append("The nightly player benchmarks passed again on `develop` at {} ([run]({})). Close this issue when the "
                     "cause of the failure above is understood.".format(sha[:12], run_url))
    return "\n".join(lines) + "\n"


def tracking_issue(args):
    repo = args.repo or os.environ.get("GITHUB_REPOSITORY")
    if not repo:
        raise GateError("--repo is required outside GitHub Actions")
    sha = args.sha or rg.git("rev-parse", "HEAD")
    number = open_tracking_issue(repo)
    body = tracking_body(args.status, args.tables, args.run_url, sha)
    if args.status == "failed":
        action = "comment on #{}".format(number) if number else "open the issue '{}'".format(TRACKING_TITLE)
    else:
        action = "comment on #{} (passed again)".format(number) if number else None
    if action is None:
        print("the nightly passed; no tracking issue is open")
        return 0
    if args.dry_run:
        print("dry run (not the nightly): the nightly would {}, with this text:\n\n{}".format(action, body))
        return 0
    if number:
        gh("issue", "comment", str(number), "--repo", repo, "--body-file", "-", stdin=body)
    else:
        print(gh("issue", "create", "--repo", repo, "--title", TRACKING_TITLE, "--label", "performance",
                 "--label", "area:ci", "--body-file", "-", stdin=body).strip())
    print("did: " + action)
    return 0


# ---------------------------------------------------------------------------------------------------- release check

def run_title(suite, branch):
    """The run-name of a full run of a suite on a branch (benchmark-players.yml): A/A runs, runs of other
    configurations or other pass counts carry more words and are no evidence for a release."""
    return "Benchmark players ({}) on {}".format(suite, branch)


def latest_run(repo, title):
    """The latest completed run whose name is title: a scheduled nightly runs on the default branch and names the branch
    it measures in its run-name, so the name is what identifies it, not the branch of the run."""
    out = gh("run", "list", "--repo", repo, "--workflow", WORKFLOW, "--status", "completed", "--limit", "200",
             "--json", "conclusion,createdAt,headSha,url,displayTitle,event")
    runs = [r for r in json.loads(out or "[]") if r.get("displayTitle") == title
            and r.get("event") in ("schedule", "workflow_dispatch")]
    return max(runs, key=lambda r: r["createdAt"]) if runs else None


def release_problems(nightly, pre_release, issue, last_change, now, max_age_hours):
    """Why the players do not allow a release; [] when they do (pure, for the tests). last_change: when the last commit
    that touched the runtime or this suite landed on the branch; a run that started before it measured older code."""
    out = []
    if issue:
        out.append("the tracking issue #{} of the nightly player benchmarks is open".format(issue))
    for what, r, suite in (("nightly", nightly, "nightly"), ("pre-release", pre_release, "pre-release")):
        if not r:
            out.append("no {} run of {} has finished: dispatch it on the branch with suite {}".format(what, WORKFLOW, suite))
            continue
        started = parse_time(r["createdAt"])
        if r["conclusion"] != "success":
            out.append("the latest {} run ({}) ended {}".format(what, r["url"], r["conclusion"]))
        if last_change and started < last_change:
            out.append("the latest {} run ({}) started {}, before the last change to the runtime or the suite ({}): run it "
                       "again".format(what, r["url"], r["createdAt"], last_change.strftime("%Y-%m-%dT%H:%M:%SZ")))
        if what == "nightly" and (now - started).total_seconds() / 3600 > max_age_hours:
            out.append("the latest nightly run ({}) is {:.0f} hours old, more than {:g}: the schedule may have stopped".format(
                r["url"], (now - started).total_seconds() / 3600, max_age_hours))
    return out


def parse_time(text):
    return datetime.datetime.strptime(text, "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=datetime.timezone.utc)


def measured_paths():
    """What a player run measures: the runtime and the suite, without its committed tables and its documentation."""
    suite = os.path.relpath(rg.SUITE, rg.REPO).replace(os.sep, "/")
    return [rg.RUNTIME_PATH, suite, ":(exclude){}/results".format(suite), ":(exclude,glob){}/**/*.md".format(suite)]


def last_change_time():
    """When the last commit that changed what the players measure was committed (on GitHub: merged) on HEAD's history."""
    text = rg.git("log", "-1", "--format=%cI", "HEAD", "--", *measured_paths())
    if not text:
        raise GateError("no commit on HEAD's history touches {}: the checkout is too shallow (fetch-depth: 0)".format(
            rg.RUNTIME_PATH))
    return datetime.datetime.fromisoformat(text).astimezone(datetime.timezone.utc)


def release_check(args):
    repo = args.repo or os.environ.get("GITHUB_REPOSITORY")
    if not repo:
        raise GateError("--repo is required outside GitHub Actions")
    nightly = latest_run(repo, run_title("nightly", args.branch))
    pre = latest_run(repo, run_title("pre-release", args.branch))
    problems = release_problems(nightly, pre, open_tracking_issue(repo), last_change_time(),
                                datetime.datetime.now(datetime.timezone.utc), args.max_age_hours)
    for r, what in ((nightly, "nightly"), (pre, "pre-release")):
        if r:
            print("latest {} run: {} ({}, {})".format(what, r["url"], r["conclusion"], r["createdAt"]))
    for p in problems:
        print("::error title=Player benchmarks::" + p)
    print("player benchmarks: {}".format("a release may go ahead" if not problems else
                                         "{} problem(s); CONTRIBUTING.md, release steps".format(len(problems))))
    return 1 if problems else 0


# ---------------------------------------------------------------------------------------------------- plan (CI)

def plan(args):
    """The configurations a workflow run measures, as JSON for a job matrix (benchmark-players.yml)."""
    configs = [c.strip() for c in (args.configs or "").split(",") if c.strip()] or SUITES[args.suite]
    unknown = [c for c in configs if c not in CONFIGS]
    if unknown:
        raise GateError("unknown configuration(s) {}: {}".format(", ".join(unknown), ", ".join(CONFIGS)))
    local = [c for c in configs if CONFIGS[c]["backend"] == "CoreCLR"]
    if local:
        raise GateError("{} runs on a workstation only (README, 'Unity 7 CoreCLR player')".format(", ".join(local)))
    text = json.dumps(configs)
    print("configs=" + text)
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("configs={}\n".format(text))
    return 0


# ---------------------------------------------------------------------------------------------------- main

def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="command", required=True)
    s = sub.add_parser("setup")
    s.add_argument("--project", default=DEFAULT_PROJECT)
    s.add_argument("--variants", default="Baseline,Candidate")
    s.add_argument("--unity-version", default=UNITY_VERSION, help="ProjectSettings/ProjectVersion.txt of a new project")
    b = sub.add_parser("build")
    b.add_argument("--unity", required=True, help="the Unity Editor executable")
    b.add_argument("--config", required=True, choices=sorted(CONFIGS))
    b.add_argument("--project", default=DEFAULT_PROJECT)
    b.add_argument("--builds", default=DEFAULT_BUILDS)
    b.add_argument("--variants", default="Baseline,Candidate")
    b.add_argument("--target", choices=("linux64", "macos", "windows64"))
    r = sub.add_parser("run")
    r.add_argument("--config", required=True, choices=sorted(CONFIGS))
    r.add_argument("--builds", required=True, help="the folder that holds <Variant>/build.txt and the player")
    r.add_argument("--out", required=True)
    r.add_argument("--passes", type=int, default=3)
    r.add_argument("--aa", action="store_true", help="the baseline player in both roles (A/A, the noise floor)")
    r.add_argument("--quick", action="store_true", help="short settings for trying the pipeline; not for numbers")
    r.add_argument("--variants", default="Baseline,Candidate",
                   help="the variants of the baseline and candidate roles (a third variant, #86, takes one of them)")
    r.add_argument("--launcher", help="a command prefix that runs each player, e.g. 'docker run --rm -v ... IMAGE'")
    n = sub.add_parser("noise")
    n.add_argument("tables", nargs="+", help="players-<config>[-aa].json of report --player --tables")
    n.add_argument("--identical", action="store_true", help="also accept runs whose two variants compiled the same sources")
    n.add_argument("--write", help="results/players/noise-floor.json")
    t = sub.add_parser("tracking-issue")
    t.add_argument("--status", required=True, choices=("failed", "passed"))
    t.add_argument("--tables")
    t.add_argument("--run-url", required=True)
    t.add_argument("--repo")
    t.add_argument("--sha")
    t.add_argument("--dry-run", action="store_true", help="say what the nightly would do, write nothing")
    pl = sub.add_parser("plan")
    pl.add_argument("--suite", required=True, choices=sorted(SUITES))
    pl.add_argument("--configs", help="comma-separated configurations instead of the suite's")
    pl.add_argument("--github-output")
    c = sub.add_parser("release-check")
    c.add_argument("--repo")
    c.add_argument("--branch", default="develop")
    c.add_argument("--max-age-hours", type=float, default=48)
    args = p.parse_args(argv)
    try:
        return {"setup": setup, "build": build, "run": run, "noise": noise, "tracking-issue": tracking_issue,
                "release-check": release_check, "plan": plan}[args.command](args)
    except GateError as e:
        print("::error title=Benchmark players::" + str(e).splitlines()[0])
        print(str(e), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
