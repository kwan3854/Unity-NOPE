#!/usr/bin/env python3
"""The Unity players of the regression benchmark suite (#97, phase 2): Mono, IL2CPP and the Unity 7 CoreCLR player.

  players.py setup [--project DIR] [--variants Baseline,Candidate]
      Generates (or refreshes) the Unity project of the players. Each variant becomes one assembly compiled from
      exactly the files, defines and assembly metadata that MSBuild evaluates for its CoreCLR project
      (Variants/<Name>/NOPE.Regression.<Name>.csproj), so a variant is still one project file; the harness, the
      player's entry point (../Player/Runtime) and its Editor build script (../Player/Editor) join them. The baseline's
      sources must be on disk first (regression.py fetch-baseline). MSBuild evaluates every variant with
      NopeSinceDefines from baseline.json's `since` scenarios, as regression.py run builds them: the Candidate defines
      the NOPE_SINCE_* symbols, the Baseline (the release) does not (Variants/Variant.targets, #189).
  players.py build --unity EDITOR --config CONFIG [--project DIR] [--builds DIR] [--variants ...] [--target macos]
      Builds one release player per variant on this machine (CI builds them with game-ci/unity-builder and the same
      Editor method). Logs go next to the players.
  players.py run --config CONFIG --builds DIR --out DIR [--passes 3] [--aa] [--quick] [--variants Baseline,Candidate]
                 [--frames OPS | --tight]
      Starts the players in the documented orders: verify for each role, then B-4's mixed plan (the processes and
      file names of regression.py run). The candidate runs baseline.json's `since` scenarios apart, as on CoreCLR: in
      a verify process of their own (verify-candidate-since.json) and in no other process (#189). A player that refuses
      to report (P-13) stops the run. --frames runs every process frame-sliced, at most OPS operations per frame with
      the player loop between slices (Player/Runtime/FrameSliced.cs, #202); without it, at FRAMES (65536), the mode
      the noise floor describes and CI runs. --tight runs every pass in one frame (the tight loop), whose time gate is
      advisory: no floor describes it.
  players.py noise [TABLE.json...] [--samples results/players/samples.json] [--write results/players/noise-floor.json]
      The players' noise floor, per player configuration, from results/players/samples.json and the given tables of A/A
      runs or runs whose two variants have the same runtime (git diff of the commits; anything else is refused). With
      --write, the tables join the samples and the floor is written.
  players.py tracking-issue --tables DIR --status failed|passed --run-url URL [--repo OWNER/NAME]
      The nightly's one tracking issue: opened when the nightly fails, commented on when it fails again or passes.
  players.py release-check [--against HEAD] [--repo OWNER/NAME] [--max-age-hours 48]
      Whether the players allow a release whose head is --against (CONTRIBUTING.md, release step 0): for the nightly
      and the pre-release suite, the newest full run whose measured commit has the release's files (MEASURED_PATHS,
      and the workflow file) passed, and no tracking issue is open. An old run only warns. The Release rules check of
      a release PR into main runs it (release.py gate), and so does release.py prepare.
  players.py plan --suite nightly|pre-release [--configs a,b] [--aa true|false] [--passes 3]
      The configurations of a workflow run (a job matrix), those whose time failures a second run confirms, and the
      mode its job names carry.
  players.py confirm-needed --tables DIR --configs JSON [--aa true|false] [--summary FILE] [--github-output FILE]
      The configurations whose players the confirmation job builds and runs again (#188): those whose first run's
      table, under DIR, lists time failures to confirm.

The report is regression.py's: `regression.py report CORECLR_RUN --player PLAYER_RUN [--player ...] [--confirm-of
FIRST.json]` calls report() below. Checksums must equal the CoreCLR run's (blocking); the time gate is the 10% of
07-benchmark-methodology.md 7.3 on the fastest processes (GATE_STATISTIC, #188), with the bounds of baseline.json's
declarations, and blocks only where the measured noise floor allows it; on IL2CPP Release only what an independent
build on another runner confirms (--confirm-of) blocks. Allocation is advisory (B-6). Standard library only.
"""
import argparse
import datetime
import glob
import hashlib
import itertools
import json
import math
import os
import re
import shlex
import shutil
import signal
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
PLAYER_SAMPLES_JSON = os.path.join(rg.SUITE, "results", "players", "samples.json")
REPO_MANIFEST = os.path.join(rg.REPO, "Packages", "manifest.json")
UNITY_VERSION = "6000.0.85f2"  # the LTS of CI (unity-tests.yml)
BUILD_METHOD = "NOPE.Regression.Player.Editor.RegressionPlayerBuild.Build"
VARIANT_DEFINE_PREFIX = "NOPE_REGRESSION_VARIANT_"
PRODUCT = "regression"
EXIT_REFUSED = 3
WORKFLOW = "benchmark-players.yml"
TRACKING_TITLE = "Nightly player benchmarks fail on develop (#97)"
# The tracking issue is the bot's issue with this title or this mark in its body (a renamed issue keeps the mark); an
# issue somebody else opens with the same title is not it, and does not hold a release.
TRACKING_MARK = "<!-- benchmark-players: tracking issue (#97) -->"
TRACKING_AUTHOR = "github-actions[bot]"

# The player configurations (07-benchmark-methodology.md, B-5). `player` is the name baseline.json's declarations use
# (regression.PLAYERS); `gated` says whether the 10% time gate applies (IL2CPP Faster (smaller) builds is informational);
# `ci` says whether CI measures it, and so whether results/players/noise-floor.json must hold its floor (the Unity 7
# CoreCLR player runs on a workstation, where its gate is advisory: no committed floor describes that machine).
# `confirm` says whether a time failure of a CI run is confirmed by an independent build on another runner before it
# blocks (#188, README "The time gate"): the confirmation job of benchmark-players.yml runs for these configurations.
CONFIGS = {
    "mono": {"backend": "Mono", "configuration": "Release", "il2cpp": None, "codegen": None,
             "player": "mono", "gated": True, "ci": True, "confirm": False, "label": "Mono"},
    "il2cpp-release": {"backend": "IL2CPP", "configuration": "Release", "il2cpp": "Release", "codegen": "OptimizeSpeed",
                       "player": "il2cpp-release", "gated": True, "ci": True, "confirm": True,
                       "label": "IL2CPP Faster runtime, Release"},
    "il2cpp-master": {"backend": "IL2CPP", "configuration": "Master", "il2cpp": "Master", "codegen": "OptimizeSpeed",
                      "player": "il2cpp-master", "gated": True, "ci": True, "confirm": False,
                      "label": "IL2CPP Faster runtime, Master"},
    "il2cpp-smaller": {"backend": "IL2CPP", "configuration": "Release", "il2cpp": "Release", "codegen": "OptimizeSize",
                       "player": None, "gated": False, "ci": True, "confirm": False,
                       "label": "IL2CPP Faster (smaller) builds, Release"},
    "unity7-coreclr": {"backend": "CoreCLR", "configuration": "Release", "il2cpp": None, "codegen": None,
                       "player": "unity7-coreclr", "gated": True, "ci": False, "confirm": False,
                       "label": "Unity 7 CoreCLR"},
}
SUITES = {"nightly": ["mono", "il2cpp-release"], "pre-release": ["il2cpp-master", "il2cpp-smaller"]}

# The Mono / IL2CPP time gate (7.3): slower by more than 10% in any scenario. A worst case declared in baseline.json may
# set a tighter player_bound for its scenario (regression.PLAYER_CEILING is the ceiling of any bound).
PLAYER_TIME_RATIO = 1.0 + rg.PLAYER_CEILING
# What the time gate compares (#188, README "The time gate"): per scenario order, the fastest process of each role
# (every pass, both variant orders), candidate over baseline; the worse order decides. B-4's statistic is reported
# next to it. On the hosted runners whole processes run 20% to 100% slower now and then (two of three passes of one
# cell were enough to move B-4's median); nothing makes a process faster than its code, so the fastest process of a
# role is the figure such noise leaves alone.
GATE_STATISTIC = ("the fastest process of each role per scenario order (every pass, both variant orders), "
                  "candidate over baseline; the worse order")
# A blocking gate wants its floor well inside it (#188): the largest deviation of the gate's statistic in runs of the
# same code below half the gate, measured on two CPU models at least.
GATE_SHARE = 0.5
GATE_CPUS = 2
# Heap growth comes in blocks: 4 KB of the Boehm heap (Mono, IL2CPP), an 8 KB allocation context on CoreCLR (Unity 7).
# Up to one of them over 256,000 operations (0.03 B/op) is the runtime, not the scenario.
HEAP_BLOCK = 8192
PLAYER_MODES = ("verify", "mixed")
PLAYER_MODE_STATES = ("pending", "done", "failed", "refused", "skipped")
PROCESS_TIMEOUT_S = 900
# After a player times out on POSIX, SIGTERM the whole process group (so xvfb-run's Xvfb can remove its lock file) and
# wait this long before SIGKILLing anything left (#298).
TIMEOUT_GRACE_S = 5
# A player that crashed while it shut down (#192): the crash handler's line on IL2CPP ("Received signal SIGSEGV (11)
# ...") and on Mono. When the players quit in the frame that measured, about one process in twelve crashed so after its
# file was complete, mostly with exit 0; they now quit a few frames later (Player/Runtime/PlayerExit.cs). players.py run
# counts every crash in environment.json, whatever the exit code, and the report shows the count. The Mono players of
# the nightly of #298, which ran their frames without an X display, printed a third line ("Caught fatal signal -
# signo:11 ...", PlayerMain at the top of the stack). headtohead.py's PLAYER_CRASH is this pattern.
SHUTDOWN_CRASH = re.compile(r"Received signal SIG[A-Z]+|Got a SIG[A-Z]+ while executing native code"
                            r"|Caught fatal signal - signo:\d+")
# A Linux player that runs frames needs an X display, even with -nographics: without one it crashes in its first frame
# (README, "Frame-sliced mode"), and since #192 every player runs a few frames before it quits. players.py run therefore
# starts each player under xvfb-run on Linux when there is no DISPLAY and --launcher gives no other prefix (#298): the
# scheduled nightly runs develop's players.py with the workflow of the default branch (main), so the display cannot
# depend on the workflow passing --launcher.
XVFB_LAUNCHER = ("xvfb-run", "--auto-servernum")
# The selection of a player process (Player/Runtime/PlayerMain.cs, Harness/CaseSelection.cs): only these scenarios, or
# all but these (regression.py run passes the CoreCLR host's --scenarios and --except the same way).
SCENARIOS_OPTION = "-regressionScenarios"
EXCEPT_OPTION = "-regressionExcept"
# The frame-sliced mode (PlayerMain.FramesOption, #202), and the metadata key with which a variant names a library
# it measures (PlayerMain.MeasuredAssemblyKey, P-13; #86).
FRAMES_OPTION = "-regressionFrames"
MEASURED_ASSEMBLY_KEY = "NopeMeasuredAssembly"
# The operations per frame of every player run (#202): players.py run's default, so that every workflow that runs it,
# the scheduled nightly's (the default branch's file, against develop) among them, runs the mode the floor describes.
# In one frame, UniTask's async runners never go back to their pool on IL2CPP (positioning.md 8.2, trap 2): A2 and A3
# then measured a new runner per suspended method and per operation (about 2 and 0.9 kB/op) and 27 to 31% more time,
# a cost of UniTask's that makes a slowdown of NOPE in them a smaller ratio (run 49089834997: 15% of A2's frame-sliced
# time is 11.4% of its tight-loop time). Frame-sliced, the player loop runs between slices and the runners
# return as in a game. At 65,536 operations per slice the other rows moved by a median of 0.999 (IL2CPP) and 1.001
# (Mono) against the tight loop; smaller slices moved them more (README, "Frame-sliced mode"). The noise floor
# describes this mode (each entry's frame_slice_ops): a floor of another mode never makes the time gate blocking.
FRAMES = 65536

# NuGet packages of a variant's CoreCLR project and their Unity counterparts: (UPM package, the asmdef to reference).
# A package with no Unity counterpart reaches a player as a DLL plugin, which the caller of generate() names
# (#86: CSharpFunctionalExtensions, from the locked NuGet package); any other package fails the setup.
UNITY_PACKAGES = {"UniTask": ("com.cysharp.unitask", "UniTask")}
# The assemblies a player measures besides its variant's (P-13; Player/Runtime/PlayerMain.cs). A variant's assembly,
# NOPE.Regression.<Variant>, holds both the NOPE runtime and the catalogue: setup compiles them into one asmdef, as
# MSBuild compiles them into one CoreCLR project. Every verify and mixed file must list exactly these, all optimized.
MEASURED_ASSEMBLIES = ("NOPE.Regression.Harness", "NOPE.Regression.Player") + tuple(
    asmdef for _, asmdef in UNITY_PACKAGES.values())
VARIANT_ASSEMBLY = re.compile(r"^NOPE\.Regression\.(?!Harness$|Player$|Player\.Editor$)([A-Za-z0-9_]+)$")
NOT_CODE_PACKAGES = {"Microsoft.CodeAnalysis.NetAnalyzers"}
SDK_DEFINE = re.compile(r"^(TRACE|DEBUG|RELEASE|NET|NETSTANDARD|NETCOREAPP|NETFRAMEWORK)(\d[\d_]*)?$|_OR_GREATER$")


# ---------------------------------------------------------------------------------------------------- setup

def evaluate(project, properties=(), plugins=()):
    """What MSBuild compiles for project (Release, with the global properties given as "Name=Value"): its Compile items,
    the defines it adds, its assembly metadata. plugins: the NuGet packages that reach the players as DLL plugins
    (generate()), which the project may reference besides UNITY_PACKAGES."""
    cmd = ["dotnet", "msbuild", project, "-nologo", "-p:Configuration=Release"] + ["-p:" + p for p in properties] + [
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
    return describe_project(project, data, plugins)


def describe_project(project, data, plugins=()):
    """The Unity assembly of an evaluated project: {name, files: [(source, path in the assembly)], defines, metadata,
    packages, references, plugins}. GateError for what a player cannot compile the same way."""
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
    packages, references, plugin_packages = [], [], []
    for p in items.get("PackageReference", []):
        if p["Identity"] in NOT_CODE_PACKAGES:
            continue
        if p["Identity"] in plugins:
            plugin_packages.append(p["Identity"])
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
            "metadata": metadata, "packages": packages, "references": references, "plugins": plugin_packages}


def variant_project(variant):
    return os.path.join(rg.SUITE, "Variants", variant, "NOPE.Regression.{}.csproj".format(variant))


def variant_properties(cfg):
    """The global properties of the variants' evaluation: NopeSinceDefines, the NOPE_SINCE_* symbols of baseline.json's
    `since` scenarios, as regression.py run passes them to the CoreCLR build. Only a variant with every unreleased API
    (the Candidate) defines them (Variants/Variant.targets); the Baseline, the release, leaves those scenarios out."""
    symbols = rg.since_symbols(cfg)
    return ["NopeSinceDefines=" + " ".join(symbols)] if symbols else []


def asmdef(name, references, define_constraints=(), editor=False, no_engine=False, precompiled=()):
    """An assembly definition. precompiled: the DLL plugins it references, by file name (an assembly with none takes
    Unity's default, every auto-referenced plugin, of which the players' project has none)."""
    return {"name": name, "rootNamespace": "", "references": list(references),
            "includePlatforms": ["Editor"] if editor else [], "excludePlatforms": [], "allowUnsafeCode": False,
            "overrideReferences": bool(precompiled), "precompiledReferences": list(precompiled), "autoReferenced": False,
            "defineConstraints": list(define_constraints), "versionDefines": [], "noEngineReferences": no_engine}


def csharp_string(text):
    return '"' + text.replace("\\", "\\\\").replace('"', '\\"') + '"'


def write_assembly(folder, unit, define_constraints=(), no_engine=False, plugin_files=None):
    """Writes one evaluated project as a Unity assembly: its files, an asmdef, its defines and metadata (csc.rsp,
    AssemblyInfo.cs), so that it compiles in Unity as MSBuild compiles it. plugin_files: {package: DLL file name} of
    the plugins generate() wrote, for the packages the unit references that way."""
    os.makedirs(folder)
    for source, link in unit["files"]:
        target = os.path.join(folder, link)
        os.makedirs(os.path.dirname(target), exist_ok=True)
        shutil.copyfile(source, target)
    precompiled = [plugin_files[p] for p in unit.get("plugins", [])]
    write_json(os.path.join(folder, unit["name"] + ".asmdef"),
               asmdef(unit["name"], unit["references"], define_constraints, no_engine=no_engine, precompiled=precompiled))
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


def plugin_meta(package, define_constraints):
    """The .meta of a DLL plugin: referenced only by the assemblies that name it (precompiledReferences), and part of a
    player only when the build defines one of define_constraints (the variants that use it), so that no other
    variant's player holds it. A fixed guid per package keeps the generated project the same from run to run."""
    guid = hashlib.md5(("NOPE.Regression plugin " + package).encode("utf-8")).hexdigest()
    return "\n".join([
        "fileFormatVersion: 2",
        "guid: " + guid,
        "PluginImporter:",
        "  externalObjects: {}",
        "  serializedVersion: 2",
        "  iconMap: {}",
        "  executionOrder: {}",
        "  defineConstraints:",
        "  - " + " || ".join(define_constraints),
        "  isPreloaded: 0",
        "  isOverridable: 0",
        "  isExplicitlyReferenced: 1",
        "  validateReferences: 1",
        "  platformData:",
        "  - first:",
        "      Any: ",
        "    second:",
        "      enabled: 1",
        "      settings: {}",
        "  userData: ",
        "  assetBundleName: ",
        "  assetBundleVariant: ",
        ""])


def setup(args):
    variants = [v for v in args.variants.split(",") if v]
    harness = evaluate(HARNESS_PROJECT)
    properties = variant_properties(rg.load_baseline())
    units = [evaluate(variant_project(v), properties) for v in variants]
    for v, unit in zip(variants, units):
        if unit["name"] != "NOPE.Regression." + v:
            raise GateError("the project of {} builds {}, not NOPE.Regression.{}".format(v, unit["name"], v))
    generate(args.project, args.unity_version, harness, list(zip(variants, units)))
    for v, unit in zip(variants, units):
        print("{}: {} files, defines {}, {}".format(unit["name"], len(unit["files"]), ",".join(unit["defines"]) or "none",
                                                    dict(unit["metadata"]).get("NopeVariantSource", "")))
    print("Unity project of the players: {}".format(os.path.relpath(os.path.abspath(args.project), rg.REPO)))
    return 0


def generate(project, unity_version, harness, variants, plugins=None, extras=()):
    """Writes (or refreshes) the Unity project of the players: the harness, each variant ((name, evaluated unit), the
    variant's assembly being NOPE.Regression.<name> with the define constraint that only its own build sets), the
    player's entry point and build script, link.xml and Packages/manifest.json. The regression suite's setup calls it
    with its two variants; another suite (#86) with its own.

    plugins: {NuGet package: DLL path}, the packages the variants reference that have no Unity package (evaluate()'s
    plugins); each is copied under Assets/Regression/Plugins/<package>/ and reaches only the players of the variants
    that reference it (plugin_meta). extras: (source folder, folder under Assets/Regression) pairs copied as they are,
    such as another suite's own assemblies."""
    project = os.path.abspath(project)
    plugins = plugins or {}
    users = {}
    for v, unit in variants:
        for package in unit.get("plugins", []):
            if package not in plugins:
                raise GateError("{} references the NuGet package {} as a plugin, but no DLL was given for it".format(
                    unit["name"], package))
            users.setdefault(package, []).append(v)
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
        fh.write("m_EditorVersion: {}\n".format(unity_version))
    write_assembly(os.path.join(root, "Harness"), harness, no_engine=True)
    plugin_files = {}
    for package, path in sorted(plugins.items()):
        if package not in users:
            continue
        folder = os.path.join(root, "Plugins", package)
        os.makedirs(folder)
        plugin_files[package] = os.path.basename(path)
        shutil.copyfile(path, os.path.join(folder, plugin_files[package]))
        with open(os.path.join(folder, plugin_files[package] + ".meta"), "w", encoding="utf-8") as fh:
            fh.write(plugin_meta(package, [VARIANT_DEFINE_PREFIX + v.upper() for v in users[package]]))
    for v, unit in variants:
        write_assembly(os.path.join(root, "Variants", v), unit, define_constraints=[VARIANT_DEFINE_PREFIX + v.upper()],
                       plugin_files=plugin_files)
    for part in ("Runtime", "Editor"):
        shutil.copytree(os.path.join(PLAYER_SRC, part), os.path.join(root, "Player", part))
    for source, target in extras:
        shutil.copytree(source, os.path.join(root, target))
    with open(os.path.join(assets, "link.xml"), "w", encoding="utf-8") as fh:
        fh.write(link_xml([v for v, _ in variants]))
    write_json(os.path.join(project, "Packages", "manifest.json"),
               unity_manifest(sorted({p for u in [unit for _, unit in variants] + [harness] for p in u["packages"]})))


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


def player_assemblies(variant_dir):
    """The names of the assemblies a built player holds: the DLLs of every Managed folder in its build directory.
    Mono and CoreCLR load them from <product>_Data/Managed (on macOS inside the .app); IL2CPP converted the ones in
    <product>_BackUpThisFolder_ButDontShipItWithYourGame/Managed. Not ScriptingAssemblies.json: when one Editor
    session builds two players with different extraScriptingDefines, the second player's list still names the
    first one's variant (run 48433162746 of benchmark-players.yml), while its Managed folder holds its own.
    GateError when there is no assembly at all."""
    names = {os.path.basename(d)[:-4] for d in glob.glob(os.path.join(glob.escape(variant_dir), "**", "Managed", "*.dll"),
                                                         recursive=True)}
    if not names:
        raise GateError("{} has no Managed folder with assemblies (<product>_Data/Managed, or IL2CPP's "
                        "<product>_BackUpThisFolder_ButDontShipItWithYourGame/Managed): which variant the player holds "
                        "cannot be checked".format(variant_dir))
    return names


def check_variant(variant_dir, role, variant):
    """Exactly one variant per player (the define constraints of setup, and Variant.RequireAlone at run time): a player
    that also holds another variant, or holds the wrong one, is not run. Returns the variants found ([variant])."""
    found = variant_assemblies(player_assemblies(variant_dir))
    if found != [variant]:
        raise GateError("{}: the {} player must hold the assembly of its variant only (NOPE.Regression.{}), but holds "
                        "{}".format(variant_dir, role, variant, ", ".join("NOPE.Regression." + v for v in found) or "none"))
    return found


def variant_assemblies(names):
    """The variants among a player's assemblies: NOPE.Regression.<Variant> (the harness and the player are not ones)."""
    return sorted(m.group(1) for m in map(VARIANT_ASSEMBLY.match, names) if m)


def executable(variant_dir, facts):
    if facts.get("target") == "StandaloneOSX":
        return os.path.join(variant_dir, facts["executable"], "Contents", "MacOS", PRODUCT)
    return os.path.join(variant_dir, facts["executable"])


class Refused(Exception):
    pass


class PlayerExited(GateError):
    """player_process: the player exited with `code`, neither 0 nor a refusal that wrote its file."""

    def __init__(self, message, code):
        super().__init__(message)
        self.code = code


def player_log(cmd):
    """The player's own log in a command line (-logFile), or None."""
    return cmd[cmd.index("-logFile") + 1] if "-logFile" in cmd[:-1] else None


def crash_words(after_output):
    """What a crash of a player was, from shutdown_crash's after_output (#250 review): only one after the process's
    complete output is a crash while it shut down."""
    return {True: "crashed while it shut down, after its output", False: "crashed before its output was complete",
            None: "crashed"}[after_output]


def shutdown_crash(path, role=None, wrote=True):
    """The first crash line (SHUTDOWN_CRASH) of a player's log: {"line", "after_output"}, or None when the log is missing
    or has none. after_output: whether the crash comes after the role's last line of output (a verify row, which starts
    with the role and a tab, or mixed's "<role> <order>: N cases measured") and the process wrote its file (`wrote`:
    a verify process that crashed after its first row is not after its output); None without a role."""
    if not path or not os.path.exists(path):
        return None
    with open(path, encoding="utf-8", errors="replace") as fh:
        lines = fh.read().splitlines()
    crash = next((i for i, line in enumerate(lines) if SHUTDOWN_CRASH.search(line)), None)
    if crash is None:
        return None
    after = None
    if role is not None:
        measured = re.compile(r"^{} \S+: \d+ cases measured".format(re.escape(role)))
        output = [i for i, line in enumerate(lines) if line.startswith(role + "\t") or measured.match(line)]
        after = bool(wrote) and bool(output) and crash > output[-1]
    return {"line": lines[crash].strip(), "after_output": after}


def player_launcher(text, platform=None, environ=None, which=None):
    """The command prefix of every player process (#298): --launcher's words when it gives some; otherwise, on Linux
    without an X display (no DISPLAY), xvfb-run --auto-servernum (XVFB_LAUNCHER); otherwise none. A Linux run with no
    display and no xvfb-run is refused before any player starts: its players would crash in their first frame."""
    if text:
        try:
            words = shlex.split(text)
        except ValueError as e:
            raise GateError("--launcher cannot be parsed: {}".format(e))
        if words:
            return words
    platform = sys.platform if platform is None else platform
    environ = os.environ if environ is None else environ
    if not platform.startswith("linux") or environ.get("DISPLAY"):
        return []
    if (which or shutil.which)(XVFB_LAUNCHER[0]) is None:
        raise GateError("a Linux player runs frames before it quits (#192) and needs an X display for them, but there "
                        "is no DISPLAY and no {}: install it (apt-get install xvfb), or give --launcher a command that "
                        "provides a display (#298)".format(XVFB_LAUNCHER[0]))
    return list(XVFB_LAUNCHER)


def _kill_process_group(proc, grace=None):
    """Terminates a POSIX child's process group (start_new_session=True, pgid == proc.pid) so a wrapper like xvfb-run
    cannot leave its player or Xvfb orphaned on timeout (#298): SIGTERM, a short grace window, then SIGKILL and reap."""
    grace = TIMEOUT_GRACE_S if grace is None else grace
    pgid = proc.pid
    try:
        os.killpg(pgid, signal.SIGTERM)
    except ProcessLookupError:
        pass
    except PermissionError:
        proc.terminate()
    deadline = time.monotonic() + grace
    remaining = deadline - time.monotonic()
    if remaining > 0:
        try:
            proc.wait(timeout=remaining)
        except subprocess.TimeoutExpired:
            pass
    # Even if the wrapper (proc) exited on SIGTERM and was reaped above, a descendant (e.g. a hung player ignoring
    # SIGTERM, or Xvfb still removing its lock file) can stay in the group; wait out the grace window while any member
    # is still alive, then SIGKILL the whole group.
    while proc.poll() is not None and time.monotonic() < deadline:
        try:
            os.killpg(pgid, 0)
        except ProcessLookupError:
            return
        except PermissionError:
            break
        time.sleep(min(0.05, max(0.0, deadline - time.monotonic())))
    try:
        os.killpg(pgid, signal.SIGKILL)
    except ProcessLookupError:
        pass
    except PermissionError:
        proc.kill()
    proc.wait()
    # Reaping proc does not wait for grandchildren reparented after SIGKILL; wait briefly for the group to vanish so
    # callers never race with a dying child.
    kill_deadline = time.monotonic() + 1.0
    while time.monotonic() < kill_deadline:
        try:
            os.killpg(pgid, 0)
        except (ProcessLookupError, PermissionError):
            break
        time.sleep(0.02)


def player_process(cmd, log, out_file, timeout=PROCESS_TIMEOUT_S):
    start = time.time()
    shown = " ".join(shlex.quote(c) for c in cmd)
    print("$ " + shown, flush=True)
    with open(log, "a", encoding="utf-8") as fh:
        fh.write("$ " + shown + "\n")
        fh.flush()
        if os.name == "posix":
            proc = subprocess.Popen(cmd, stdout=fh, stderr=subprocess.STDOUT, start_new_session=True)
            try:
                returncode = proc.wait(timeout=timeout)
            except subprocess.TimeoutExpired:
                _kill_process_group(proc)
                raise GateError("{} did not finish within {} s".format(os.path.basename(out_file), timeout))
            except BaseException:
                _kill_process_group(proc)
                raise
        else:
            try:
                r = subprocess.run(cmd, stdout=fh, stderr=subprocess.STDOUT, timeout=timeout)
            except subprocess.TimeoutExpired:
                raise GateError("{} did not finish within {} s".format(os.path.basename(out_file), timeout))
            returncode = r.returncode
    if returncode == EXIT_REFUSED and os.path.exists(out_file):
        data = rg.load(out_file)
        reasons = data.get("reasons") if isinstance(data, dict) else None
        raise Refused("; ".join(reasons) if isinstance(reasons, list) and reasons else "no reason given")
    if returncode != 0:
        with open(log, encoding="utf-8") as fh:
            tail = fh.read()[-3000:]
        crash = shutdown_crash(player_log(cmd))
        raise PlayerExited("the player exited with {} writing {}{}:\n{}".format(
            returncode, os.path.basename(out_file),
            " (it crashed: {}; #192)".format(crash["line"]) if crash else "", tail), returncode)
    if not os.path.exists(out_file):
        # A crash that still exits 0 before the file is written fails the run too, and run() records it (#250 review).
        crash = shutdown_crash(player_log(cmd))
        raise PlayerExited("the player exited with 0 but wrote no {}{} (see its log)".format(
            os.path.basename(out_file), " (it crashed: {}; #192)".format(crash["line"]) if crash else ""), 0)
    return time.time() - start


def run_command(args):
    """players.py run: frame-sliced at FRAMES unless --frames or --tight says otherwise (#202). The mode lives here, not
    in the workflow: the scheduled nightly runs the default branch's workflow file against develop's players.py."""
    if args.tight and args.frames is not None:
        raise GateError("--tight runs every pass in one frame; --frames runs frame-sliced: give one of them")
    return run(args, frames=None if args.tight else (FRAMES if args.frames is None else args.frames))


def run(args, frames=FRAMES):
    if args.config not in CONFIGS:
        raise GateError("unknown configuration {}".format(args.config))
    if args.passes < 1:
        raise GateError("--passes must be at least 1")
    if frames is not None and frames < 1:
        raise GateError("--frames takes a number of operations per frame, 1 or more")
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
        if facts[role].get("variant") != variant:
            raise GateError("{} holds a player of the variant {}, not {}".format(d, facts[role].get("variant"), variant))
        exes[role] = executable(d, facts[role])
        if not os.path.exists(exes[role]):
            raise GateError("{} is missing".format(exes[role]))
        facts[role]["regression_assemblies"] = check_variant(d, role, variant)
    launcher = player_launcher(args.launcher)
    out = os.path.abspath(args.out)
    logs = os.path.join(out, "logs")
    os.makedirs(logs, exist_ok=True)
    for old in glob.glob(os.path.join(out, "*.json")):
        os.remove(old)
    log = os.path.join(out, "run.log")
    open(log, "w", encoding="utf-8").close()
    # The scenarios the candidate runs apart, as regression.py run does (#182, #189); an A/A run has none, since the
    # release lacks them.
    apart = [] if args.aa else rg.since_scenarios(cfg)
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
        "launcher": " ".join(shlex.quote(c) for c in launcher) or None,
        "candidate_commit": rg.git("rev-parse", "HEAD"),
        "candidate_describe": rg.git("log", "-1", "--format=%h %s"),
        "candidate_head": os.environ.get("REGRESSION_HEAD_SHA") or None,
        "candidate_changes": rg.git("status", "--porcelain", "--", rg.RUNTIME_PATH, os.path.relpath(rg.SUITE, rg.REPO)) != "",
        "release": cfg["release"],
        "release_commit": cfg.get("commit"),
        # The NOPE_SINCE_* symbols that players.py setup passes to the variants' evaluation (the Candidate defines them),
        # and the `since` scenarios the candidate runs apart: in verify-candidate-since.json, and in no other process.
        "since_defines": rg.since_symbols(cfg),
        "since_scenarios": apart,
        # The frame-sliced mode (--frames, #202): the operations per frame, or None for the tight loop.
        "frame_slice_ops": frames,
        # The player processes started, and those that crashed while they shut down (#192, SHUTDOWN_CRASH): {file, exit,
        # line, after_output}, whatever their exit code.
        "player_processes": 0,
        "shutdown_crashes": [],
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

    sliced = [FRAMES_OPTION, str(frames)] if frames is not None else []

    def crashed(name, path, role, code, out_file):
        crash = shutdown_crash(path, role, wrote=os.path.exists(out_file))
        if crash is None:
            return
        env["shutdown_crashes"].append(dict(file=name, exit=code, **crash))
        text = "{}: the player {} (exit {}): {} (#192)".format(name, crash_words(crash["after_output"]), code,
                                                              crash["line"])
        print(text, flush=True)
        with open(log, "a", encoding="utf-8") as fh:
            fh.write(text + "\n")

    def launch(role, name, extra):
        out_file = os.path.join(out, name)
        path = os.path.join(logs, name[:-5] + ".log")
        cmd = launcher + [exes[role], "-batchmode", "-nographics", "-logFile", path,
                          "-regressionRole", role, "-regressionOut", out_file] + extra + sliced
        env["player_processes"] += 1
        try:
            seconds = player_process(cmd, log, out_file)
        except PlayerExited as e:
            crashed(name, path, role, e.code, out_file)
            raise
        crashed(name, path, role, 0, out_file)
        return seconds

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

    def shared(role):
        """The candidate leaves out the scenarios it runs apart; the baseline does not have them."""
        return [EXCEPT_OPTION, ",".join(apart)] if role == "candidate" and apart else []

    def verify():
        seconds = sum(launch(role, "verify-{}.json".format(role), ["-regressionMode", "verify"] + shared(role))
                      for role in rg.ROLES)
        if apart:
            seconds += launch("candidate", rg.VERIFY_SINCE,
                              ["-regressionMode", "verify", SCENARIOS_OPTION, ",".join(apart)])
        return seconds

    quick = ["-regressionQuick"] if args.quick else []
    save_environment()
    phase("verify", verify)
    phase("mixed", lambda: sum(
        launch(role, rg.mixed_name(p, order, vorder, role),
               ["-regressionMode", "mixed", "-regressionOrder", order, "-regressionVariantOrder", vorder,
                "-regressionPass", str(p)] + shared(role) + quick)
        for p, order, vorder, role in rg.mixed_plan(args.passes)))
    print("durations (s): " + ", ".join("{} {:.0f}".format(k, v) for k, v in env["durations_s"].items()))
    return 0


# ---------------------------------------------------------------------------------------------------- the run's files

PLAYER_VERIFY_ROW = (
    ("id", rg.is_text, "a scenario id"),
    ("name", lambda v: isinstance(v, str), "text"),
    ("kind", lambda v: v in rg.KINDS, "sync, async or exceptional"),
    ("ops", lambda v: rg.is_int(v) and v > 0, "a positive integer"),
    ("zero_allocation", rg.is_mark, "true, false or the CoreCLR frameworks where it holds (#182)"),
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
    optional = (
        ("event", lambda v: isinstance(v, str), "text"),
        ("candidate_head", rg.is_text, "a commit"),
        ("candidate_changes", lambda v: isinstance(v, bool), "true or false"),
        ("launcher", lambda v: isinstance(v, str), "text"),
        ("refused", lambda v: isinstance(v, str), "text"),
        ("durations_s", lambda v: isinstance(v, dict), "an object"),
        ("github", lambda v: isinstance(v, dict), "an object"),
        # As in regression.py read_environment (#189).
        ("since_defines", lambda v: isinstance(v, list) and all(rg.is_text(s) for s in v), "a list of compile symbols"),
        ("since_scenarios", lambda v: isinstance(v, list) and all(rg.is_text(s) for s in v) and len(set(v)) == len(v),
         "a list of scenario ids, each once"),
        ("frame_slice_ops", lambda v: rg.is_int(v) and v >= 1, "a number of operations per frame (1 or more)"),
        # #192: absent from the runs before it.
        ("player_processes", lambda v: rg.is_int(v) and v >= 0, "a number of processes (0 or more)"),
        ("shutdown_crashes", lambda v: isinstance(v, list) and all(
            isinstance(c, dict) and rg.is_text(c.get("file")) and rg.is_int(c.get("exit")) and rg.is_text(c.get("line"))
            and c.get("after_output") in (True, False, None) for c in v),
         "a list of {file, exit, line, after_output}"),
    )
    for key, test, what in optional:
        if env.get(key) is not None and not test(env[key]):
            raise GateError("{}: '{}' must be null or {}, not {!r}".format(path, key, what, env[key]))
    if env.get("shutdown_crashes") and env.get("player_processes") is None:
        raise GateError("{}: shutdown_crashes without player_processes; players.py run records both (#192)".format(path))
    for role in rg.ROLES:
        b = env["builds"][role]
        if not rg.is_text(b.get("variant")) or b.get("regression_assemblies") != [b["variant"]]:
            raise GateError("{}: the {} player must hold exactly the assembly of its variant ({}), as players.py run "
                            "checks; recorded: {!r}".format(path, role, b.get("variant"), b.get("regression_assemblies")))
    # What each variant was compiled with: RegressionPlayerBuild records the -define: lines of the csc.rsp that setup
    # wrote (variant_defines, #189). The Candidate's NOPE_SINCE_* symbols are since_defines, from the baseline.json that
    # run read; the Baseline, the release, has none. Otherwise setup read another baseline.json than run did.
    since = sorted(env.get("since_defines") or [])
    for role in rg.ROLES:
        b = env["builds"][role]
        if b.get("variant_defines") is None:
            if since:
                raise GateError("{}: the build facts of the {} player do not say what its variant was compiled with "
                                "(variant_defines), so {} cannot be checked: build the players again".format(
                                    path, role, " ".join(since)))
            continue
        if not isinstance(b["variant_defines"], str):
            raise GateError("{}: the {} player's variant_defines must be text, not {!r}".format(
                path, role, b["variant_defines"]))
        compiled = sorted(d for d in b["variant_defines"].split(";") if d.startswith("NOPE_SINCE_"))
        want = [] if b["variant"] == "Baseline" else since
        if compiled != want:
            raise GateError("{}: the {} player's variant, {}, was compiled with {}, but baseline.json's `since` gives it "
                            "{} (since_defines): run players.py setup, build and run again".format(
                                path, role, b["variant"], " ".join(compiled) or "no NOPE_SINCE_ symbol",
                                " ".join(want) or "none"))
    if env.get("refused"):
        raise GateError("the {} player refused to report: {}".format(env["config"], env["refused"]))
    for mode in PLAYER_MODES:
        if env["modes"][mode] != "done":
            # The process that stopped the run is the last one started; a crash with an exit other than 0 is it.
            last = (env.get("shutdown_crashes") or [None])[-1]
            crash = (" ({} {}, exit {}: {}; #192)".format(last["file"], crash_words(last["after_output"]), last["exit"],
                                                          last["line"]) if last and last["exit"] != 0 else "")
            raise GateError("{} mode of the {} player run did not finish ({}){}: see its run.log".format(
                mode, env["config"], env["modes"][mode], crash))
    return env


def read_player_verify(run_dir, role, env=None):
    """A role's verify rows, read as regression.read_verify reads the CoreCLR host's: the candidate's `since` scenarios
    come from their own process, verify-candidate-since.json, held to the same checks (its role, variant, source, runtime
    and catalogue are verify-candidate.json's; it ran exactly the since_scenarios of environment.json), #189."""
    return rg.read_verify(run_dir, role, env, read_file=lambda d, name: read_player_verify_file(d, name, role))


def read_player_verify_file(run_dir, name, role):
    if not os.path.exists(os.path.join(run_dir, name)):
        raise GateError("the player run lacks {} (see run.log)".format(name))
    data = rg.read_result(run_dir, name, "verify")
    for key in ("variant", "source", "role"):
        if not rg.is_text(data.get(key)):
            raise GateError("{}: '{}' is missing".format(name, key))
    if data["role"] != role:
        raise GateError("{}: the role is {}".format(name, data["role"]))
    check_runtime(data.get("runtime"), name)
    rg.read_catalogue(data, name, PLAYER_VERIFY_ROW)  # the variant's whole catalogue, as on CoreCLR (#186)
    return data


def check_runtime(rt, where):
    if not (isinstance(rt, dict) and all(rg.is_text(rt.get(k)) for k in RUNTIME_KEYS)
            and isinstance(rt.get("development_build"), bool) and isinstance(rt.get("assemblies"), dict)):
        raise GateError("{}: 'runtime' must describe the player ({}, development_build, assemblies)".format(
            where, ", ".join(RUNTIME_KEYS)))


def runtime_problems(env, files):
    """What makes the players unfit to compare: a file whose runtime is not the configuration's, two Unity versions, a
    development player, an assembly whose optimization the player could not confirm (P-13, checked again here: every
    file lists exactly its variant's assembly and MEASURED_ASSEMBLIES, each optimized)."""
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
        assemblies = rt.get("assemblies") if isinstance(rt.get("assemblies"), dict) else {}
        variant = data.get("variant")
        want = set(MEASURED_ASSEMBLIES) | ({"NOPE.Regression." + variant} if rg.is_text(variant) else set())
        if not rg.is_text(variant):
            out.append("{}: no variant is named, so its measured assemblies cannot be checked (P-13)".format(name))
        for assembly in sorted(want - set(assemblies)):
            out.append("{}: {} is not listed, so its optimization is not confirmed (P-13)".format(name, assembly))
        for assembly in sorted(set(assemblies) - want):
            out.append("{}: {} is listed but is not one of the measured assemblies ({}): another variant, or a player "
                       "this script does not know (P-13)".format(name, assembly, ", ".join(sorted(want))))
        for assembly, modes in sorted(assemblies.items()):
            if (not rg.is_text(modes) or "DisableOptimizations" in modes or "no DebuggableAttribute" in modes):
                out.append("{}: {} is not known to be optimized ({!r}): P-13".format(name, assembly, modes))
    if len(versions) > 1:
        out.append("the players ran {} Unity versions: {}".format(len(versions), ", ".join(sorted(map(str, versions)))))
    return sorted(set(out))


# ---------------------------------------------------------------------------------------------------- the CoreCLR reference

def read_reference(run_dir):
    """The CoreCLR run the players' checksums are compared with: its verify files (regression.py run, any mode)."""
    env = rg.read_environment(run_dir)
    if env["aa"]:
        raise GateError("the CoreCLR reference run {} is an A/A run: the candidate's checksums must come from the "
                        "candidate".format(run_dir))
    verify = {role: rg.read_verify(run_dir, role, env) for role in rg.ROLES}
    ids = {role: [r["id"] for r in verify[role]["rows"]] for role in rg.ROLES}
    # The candidate's `since` scenarios, which it ran apart (#182), have the candidate's checksum only (#189).
    apart = env.get("since_scenarios") or []
    shared = [i for i in ids["candidate"] if i not in apart]
    if not ids["baseline"] or sorted(ids["baseline"]) != sorted(shared):
        raise GateError("the CoreCLR reference run {} does not hold the same scenarios in both roles (baseline {}, "
                        "candidate {}{})".format(run_dir, len(ids["baseline"]), len(shared),
                                                 " and {} apart".format(", ".join(apart)) if apart else ""))
    unstable = sorted({r["id"] for role in rg.ROLES for r in verify[role]["rows"] if r["checksum_stable"] is not True})
    if unstable:
        raise GateError("the CoreCLR reference run {} returned two checksums for {}: its own checksums are not a "
                        "reference".format(run_dir, ", ".join(unstable)))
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

def zero_where(mark):
    """'' for a mark that holds on every CoreCLR framework, ' (net9.0)' for one that holds on some (#182)."""
    return " ({})".format(", ".join(mark)) if isinstance(mark, list) else ""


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
    a runner whose measured noise floor is below it; the threshold wants about three times the floor). floor is
    read_floor()'s: a configuration CI measures must have an entry (GateError otherwise: a missing floor never turns a
    blocking gate advisory); the Unity 7 CoreCLR player, measured on a workstation, is advisory without one.

    The gate compares GATE_STATISTIC (#188), so its floor is the entry's `gate`: of single runs, or for a configuration
    whose failures are confirmed by an independent build (CONFIGS confirm), of pairs of runs, what both runs show. It
    blocks only with a confirmation run, three runs or more on GATE_CPUS CPU models, a largest deviation within
    GATE_SHARE of the gate and three times the 90% deviation within it. Without a confirmation run one build decides,
    and a build can differ from another build of the same code by more than the gate (B-4's floor shows how much). So a
    blocking gate always has a confirmation run, and analyse() blocks only on what it confirms."""
    if not CONFIGS[config]["gated"]:
        return "informational", "{} is informational (B-5)".format(CONFIGS[config]["label"])
    if not isinstance(floor, dict):
        raise GateError("no noise floor was read ({}): the time gates cannot be set".format(
            os.path.relpath(PLAYER_NOISE_JSON, rg.REPO)))
    f = floor.get(config)
    if f is None and not CONFIGS[config]["ci"]:
        return "advisory", ("{} is measured on a workstation, and no committed noise floor describes that machine"
                            .format(CONFIGS[config]["label"]))
    if not isinstance(f, dict):
        raise GateError("{} has no floor for {}: its time gate cannot be set, and a missing floor never makes it "
                        "advisory (measure it: README, 'The players' noise floor')".format(
                            os.path.relpath(PLAYER_NOISE_JSON, rg.REPO), config))
    if f.get("frame_slice_ops") != FRAMES:
        return "advisory", ("the noise floor of {} describes {}, but CI runs the players {} (#202): it must be "
                            "measured in that mode".format(config, frame_mode(f.get("frame_slice_ops")),
                                                           frame_mode(FRAMES)))
    runs = len(f.get("runs", []))
    if runs < 3:
        return "advisory", "the noise floor of {} rests on {} run(s), fewer than three".format(config, runs)
    g = f["gate"]
    if g["range"] is None:
        return "advisory", "the noise floor of {} has no figure of the gate's statistic yet ({})".format(config, g["text"])
    if not CONFIGS[config]["confirm"]:
        low, high = f["mixed_range"]
        glow, ghigh = g["range"]
        return "advisory", ("{} has no confirmation run, so one run would decide, and single runs of the same code "
                            "deviate by up to {:.1%} in the gate's statistic and {:.1%} in B-4's: one build can be "
                            "slower than another build of the same code (#188)".format(
                                config, max(ghigh - 1, 1 - glow), max(high - 1, 1 - low)))
    cpus = len(g["cpus"])
    if cpus < GATE_CPUS:
        return "advisory", "the noise floor of {} was measured on {} CPU model(s), fewer than {}".format(
            config, cpus, GATE_CPUS)
    low, high = g["range"]
    worst = max(high - 1, 1 - low)
    if worst >= GATE_SHARE * rg.PLAYER_CEILING:
        return "advisory", ("the gate's statistic reaches {:.1%} in pairs of runs of the same code on {}, not well "
                            "inside the {:.0%} gate (below {:.0%}; #188)".format(
                                worst, config, rg.PLAYER_CEILING, GATE_SHARE * rg.PLAYER_CEILING))
    if 3 * g["p90_deviation"] > rg.PLAYER_CEILING:
        return "advisory", ("three times the noise floor of {} (90% of rows within ±{:.1%}) is above the {:.0%} gate "
                            "(7.3)".format(config, g["p90_deviation"], rg.PLAYER_CEILING))
    return "blocking", ("the noise floor of {} allows it: what two independent runs of the same code both show deviates "
                        "by {:.1%} at most ({} pairs of {} runs on {} CPU models), within half the gate, and 90% of rows "
                        "by ±{:.1%}".format(config, worst, g["samples"], runs, cpus, g["p90_deviation"]))


def gate_statistic(samples):
    """GATE_STATISTIC of one scenario, in the shape of regression.b4's: per scenario order the fastest process of each
    role and their ratio; the statistic is the worse (larger) order's ratio. samples: {(scenario_order, variant_order,
    role): [each process's median_ns]}; None unless every cell has a process."""
    per_order = {}
    for order in rg.SCENARIO_ORDERS:
        if any(not samples.get((order, v, role)) for v in rg.VARIANT_ORDERS for role in rg.ROLES):
            return None
        fastest = {role: min(t for v in rg.VARIANT_ORDERS for t in samples[(order, v, role)]) for role in rg.ROLES}
        per_order[order] = {"ratio": fastest["candidate"] / fastest["baseline"], "baseline_ns": fastest["baseline"],
                            "candidate_ns": fastest["candidate"]}
    worse = max(rg.SCENARIO_ORDERS, key=lambda o: per_order[o]["ratio"])
    w = per_order[worse]
    return {"orders": per_order, "statistic": w["ratio"], "worse_order": worse, "baseline_ns": w["baseline_ns"],
            "candidate_ns": w["candidate_ns"], "delta_ns": w["candidate_ns"] - w["baseline_ns"]}


def confirmed_value(a, b):
    """What two runs' statistics of one scenario both show (#188): the smaller when both are slower than 1, the larger
    when both are faster, 1 when they disagree. A confirmed failure is one whose both runs exceed the bound, that is
    whose confirmed value does."""
    if a > 1 and b > 1:
        return min(a, b)
    if a < 1 and b < 1:
        return max(a, b)
    return 1.0


def bounds(cfg, config):
    """Per scenario, the time bound on this player: 10%, or a declared worst case's tighter player_bound."""
    out = {}
    for e in cfg.get("declared", []):
        if e.get("kind") == "worst-case" and isinstance(e.get("player_bound"), (int, float)):
            out[e["scenario"]] = min(e["player_bound"], rg.PLAYER_CEILING)
    return out


def analyse(run_dir, cfg, reference, event=None, floor=None, first=None):
    """Everything the players' report shows, as one JSON-able dict (also the table #86 and the README reuse).
    GateError when the run cannot be judged; every other failure is a line of `blocking`.

    first: the table of the run this one confirms (report --confirm-of, #188), for a configuration whose time failures
    an independent build confirms (CONFIGS confirm). Without it such a configuration's time failures are `to_confirm`
    (warnings); with it, a failure blocks when both runs show it."""
    problems = rg.validate_baseline(cfg)
    expected = cfg["catalogue"]
    env = read_player_environment(run_dir)
    config = env["config"]
    verify = {role: read_player_verify(run_dir, role, env) for role in rg.ROLES}
    mixed = rg.read_mixed(run_dir, env, verify)  # the candidate's mixed processes leave out its `since` scenarios
    for m in mixed:
        check_runtime(m.get("runtime"), "a mixed file")

    blocking, notes, warnings = ["baseline.json: " + p for p in problems], [], []
    # As on CoreCLR (#182, #189): the role that runs the release (the Baseline variant) leaves out the scenarios of API
    # newer than the release (`since`); the candidate runs them apart, in verify-candidate-since.json, after the others.
    runs_release = {role: verify[role]["variant"] == "Baseline" for role in rg.ROLES}
    apart = env.get("since_scenarios") or []
    for role in rg.ROLES:
        blocking += rg.catalogue_problems(expected, verify[role]["rows"], role, release=runs_release[role],
                                          apart=apart if role == "candidate" else (),
                                          registered=verify[role]["catalogue"])
    blocking += rg.apart_problems(env, verify, cfg)
    # read_player_environment holds each build's NOPE_SINCE_* symbols to since_defines; these hold since_defines to the
    # baseline.json this report reads (PR #198 review), so neither can come from another baseline.json.
    run_since = sorted(env.get("since_defines") or [])
    if not problems and run_since != sorted(rg.since_symbols(cfg)):
        blocking.append("environment.json's since_defines are {}, but baseline.json's `since` gives {}: players.py setup "
                        "and run read another baseline.json than this report; run them again".format(
                            " ".join(run_since) or "none", " ".join(sorted(rg.since_symbols(cfg))) or "none"))
    blocking += ["{} player: {}".format(config, p) for p in
                 runtime_problems(env, [("verify-" + r + ".json", verify[r]) for r in rg.ROLES]
                                  + [("mixed file", m) for m in mixed])]
    # Not the dynamic-PGO setting: verify on CoreCLR runs with DOTNET_TieredPGO=0; Mono and IL2CPP have no dynamic PGO,
    # and the Unity 7 CoreCLR player runs on its runtime's default (README, 'Players (phase 2)').
    blocking += rg.run_problems(env, verify, cfg, event, pgo=False)
    for role in rg.ROLES:
        if verify[role]["variant"] != env["builds"][role]["variant"]:
            blocking.append("verify-{}.json names the variant {}, but its player was built for {}".format(
                role, verify[role]["variant"], env["builds"][role]["variant"]))
    if reference["commit"] != env["candidate_commit"]:
        blocking.append("the CoreCLR reference ran {}, the players {}: the checksums must come from one commit".format(
            reference["commit"][:12], env["candidate_commit"][:12]))
    if env["quick"]:
        notes.append("quick settings: the times are not numbers")
    # The frame-sliced mode (#202): every process of the run ran it, at the operations per frame the run recorded. That
    # includes the candidate's `since` process, whose rows read_player_verify merged into verify-candidate.json.
    frames = env.get("frame_slice_ops")
    processes = [("verify-" + r + ".json", verify[r]) for r in rg.ROLES]
    if apart:
        processes.append((rg.VERIFY_SINCE, rg.load(os.path.join(run_dir, rg.VERIFY_SINCE))))
    processes += [(rg.mixed_name(m["pass"], m["order"], m["variant_order"], m["role"]), m) for m in mixed]
    for name, data in processes:
        if data.get("frame_slice_ops") != frames:
            blocking.append("{} ran {}, but environment.json records {}: every process of a run runs the same mode".format(
                name, frame_mode(data.get("frame_slice_ops")), frame_mode(frames)))
    if frames is not None:
        notes.append("frame-sliced: every process ran at most {} operations per frame, the player loop running between "
                     "slices (Player/Runtime/FrameSliced.cs, #202)".format(frames))
    if frames != FRAMES:
        notes.append("{}: CI runs the players {} (#202)".format(frame_mode(frames), frame_mode(FRAMES)))

    gate, gate_why = time_gate(config, floor)
    entry = (floor or {}).get(config) if isinstance(floor, dict) else None
    if gate != "informational" and isinstance(entry, dict) and entry.get("frame_slice_ops") != frames:
        # The floor that sets the gate describes one mode (#202): a run of another mode measures something else.
        gate, gate_why = "advisory", ("this run ran {}, but the noise floor of {} describes {} (#202)".format(
            frame_mode(frames), config, frame_mode(entry.get("frame_slice_ops"))))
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
        since = expected[sid].get("since")
        # Candidate only: a scenario of API newer than the release, which the baseline role leaves out (#182, #189).
        candidate_only = base is None and cand is not None and since is not None and runs_release["baseline"]
        if since is not None and runs_release["candidate"]:
            notes.append("{}: not run; it needs API that arrives with {} (`since`), and both roles ran {}".format(
                sid, since, cfg.get("release")))
        if cand is None or (base is None and not candidate_only):
            continue
        judged = [("candidate", cand)] if candidate_only else [("baseline", base), ("candidate", cand)]
        s = {"id": sid, "name": cand["name"], "kind": cand["kind"], "ops": cand["ops"], "zero_allocation": cand["zero_allocation"],
             "ran_in": [role for role, _ in judged]}
        if since is not None:
            s["since"] = since
        want = reference["checksums"].get(sid)
        seen = {r["checksum"] for _, r in judged} | mixed_sums.get(sid, set())
        stable = all(r["checksum_stable"] for _, r in judged)
        ok = want is not None and seen == {want} and stable
        s["checksum"] = {"coreclr": want, "baseline": base["checksum"] if base else None, "candidate": cand["checksum"],
                         "ok": ok}
        if want is None:
            blocking.append("{}: the CoreCLR reference run has no checksum for it".format(sid))
        elif not ok:
            blocking.append("{}: checksum mismatch in the {} player (CoreCLR {}, the player's values {}{}{})".format(
                sid, config, want, sorted(seen), "" if stable else "; a variant returned two values",
                "; it runs in the candidate only (`since`)" if candidate_only else ""))

        # A scenario that runs in the candidate only has no release figure to compare with (advisory anyway, B-6).
        alloc = {"baseline": allocation(base) if base else None, "candidate": allocation(cand)}
        s["allocation"] = alloc
        if cand["zero_allocation"] is not False:
            for role, _ in judged:
                if alloc[role]["verdict"] != "0 B":
                    notes.append("{}: zero-allocation on CoreCLR{}, but the {} player saw {} in the {} role (B-6, advisory)"
                                 .format(sid, zero_where(cand["zero_allocation"]), config, alloc_text(alloc[role]), role))
        elif not candidate_only:
            if alloc["candidate"]["verdict"] != "0 B" and alloc["baseline"]["verdict"] == "0 B":
                notes.append("{}: the candidate allocates in the {} player ({}), {} did not (B-6, advisory)".format(
                    sid, config, alloc_text(alloc["candidate"]), cfg.get("release")))
            elif more_collections(alloc["baseline"]["collections"], alloc["candidate"]["collections"]):
                notes.append("{}: {} collections in the candidate against {} in {} over the same calls in the {} player "
                             "(B-6, advisory)".format(sid, alloc["candidate"]["collections"],
                                                      alloc["baseline"]["collections"], cfg.get("release"), config))

        if sid in cells:
            stat, fastest = rg.b4(cells[sid]), gate_statistic(samples[sid])
            if stat and fastest:
                limit = 1 + bound.get(sid, rg.PLAYER_CEILING)
                stat["bound"] = round(limit, 4)
                # The gate compares the fastest processes (GATE_STATISTIC, #188); B-4's statistic is reported with it.
                stat["gate"] = fastest
                stat["slower"] = fastest["statistic"] > limit
                s["mixed"] = stat
        scenarios.append(s)

    by_id = {s["id"]: s for s in scenarios}
    slow = [s for s in scenarios if s.get("mixed", {}).get("slower")]
    declared = [] if problems else [evaluate_declared(e, by_id, config) for e in cfg.get("declared", [])]
    # Each failure has a key, so that a confirmation run can tell the same failure in the first run (#188).
    time_failures = [(s["id"], "{}: {:.3f} in the {} player, above its bound {:.2f} (the fastest processes, worse scenario "
                               "order: {}, {:+.2f} ns; B-4's statistic {:.3f})".format(
        s["id"], s["mixed"]["gate"]["statistic"], config, s["mixed"]["bound"], s["mixed"]["gate"]["worse_order"],
        s["mixed"]["gate"]["delta_ns"], s["mixed"]["statistic"])) for s in slow]
    time_failures += [("{} {}: {}".format(d["kind"], d["scenario"], name),
                       "{} {} on {}: {}".format(d["kind"], d["scenario"], config, what))
                      for d in declared for name, what, ok in d["checks"] if ok is False]
    confirmation = confirmation_of(first, config, env, cfg) if first is not None else None
    to_confirm = []
    if gate != "blocking":
        warnings += ["time ({} on {}: {}): {}".format(gate, config, gate_why, t) for _, t in time_failures]
    elif confirmation is None:
        # A gate blocks only where a second run confirms (time_gate). The first run: the confirmation job builds both
        # players again and runs them on another runner (benchmark-players.yml), and only what both runs show blocks.
        to_confirm = [{"key": k, "text": t} for k, t in time_failures]
        warnings += ["time, to be confirmed by an independent build on another runner (#188): " + t
                     for _, t in time_failures]
    else:
        earlier, now = confirmation["first"]["to_confirm"], dict(time_failures)
        confirmation["confirmed"] = [k for k in now if k in earlier]
        confirmation["cleared"] = [k for k in earlier if k not in now]
        confirmation["this_run_only"] = [k for k in now if k not in earlier]
        blocking += ["{}; confirmed: the first run showed it too ({})".format(now[k], earlier[k])
                     for k in confirmation["confirmed"]]
        notes += ["not confirmed: {} (the first run) is not what this independent build shows on another runner: "
                  "runner or build noise (#188)".format(earlier[k]) for k in confirmation["cleared"]]
        warnings += ["time, this run only (the first run did not show it, so it is not confirmed; #188): " + now[k]
                     for k in confirmation["this_run_only"]]
    crashes = shutdown_crashes(env)
    if crashes and crashes["crashes"]:
        warnings.append("{} of {} player processes crashed (#192; the run finished, so their files were complete and are "
                        "used): {}".format(len(crashes["crashes"]), crashes["processes"], "; ".join(
                            "{} (exit {}, {})".format(c["file"], c["exit"], crash_words(c["after_output"]))
                            for c in crashes["crashes"])))
    elif crashes:
        notes.append("no player process crashed while it shut down ({} processes; #192)".format(crashes["processes"]))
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
        "thresholds": {"ratio": PLAYER_TIME_RATIO, "bounds": bound, "timing": gate, "timing_why": gate_why,
                       "statistic": GATE_STATISTIC, "confirm": CONFIGS[config]["confirm"]},
        "scenarios": scenarios,
        "calibration": calibration,
        "declared": declared,
        "to_confirm": to_confirm,
        "confirmation": confirmation,
        "shutdown_crashes": crashes,
        "blocking": blocking,
        "warnings": warnings,
        "notes": notes,
    }


def confirmation_of(first, config, env, cfg):
    """What a confirmation run keeps of the first run's table (#188): {first: {run, runner, cpu, to_confirm: {key:
    text}}}. GateError unless the table is a first run of this configuration, of the same commit, mode and release, and
    of the same workflow run when both say which."""
    what = "the first run's table (--confirm-of)"
    if not isinstance(first, dict) or not isinstance(first.get("environment"), dict):
        raise GateError("{} is not a player table".format(what))
    if not CONFIGS[config]["confirm"]:
        raise GateError("{}: {} has no confirmation run (CONFIGS confirm)".format(what, config))
    fenv = first["environment"]
    for key, mine, theirs in (("config", config, first.get("config")), ("A/A", env["aa"], first.get("aa")),
                              ("candidate commit", env["candidate_commit"], fenv.get("candidate_commit")),
                              ("release", cfg.get("release"), first.get("release")),
                              ("mode", frame_mode(env.get("frame_slice_ops")), frame_mode(fenv.get("frame_slice_ops")))):
        if mine != theirs:
            raise GateError("{} is of another {}: {} there, {} here".format(what, key, theirs, mine))
    run, frun = (env.get("github") or {}).get("run_id"), (fenv.get("github") or {}).get("run_id")
    if run and frun and str(run) != str(frun):
        raise GateError("{} is of workflow run {}, this run is {}".format(what, frun, run))
    if first.get("confirmation") is not None:
        raise GateError("{} is a confirmation run itself".format(what))
    items = first.get("to_confirm")
    if not (isinstance(items, list) and all(isinstance(i, dict) and rg.is_text(i.get("key")) and rg.is_text(i.get("text"))
                                            for i in items)):
        raise GateError("{}: to_confirm must be a list of {{key, text}}, not {!r}".format(what, items))
    return {"first": {"run": frun, "attempt": (fenv.get("github") or {}).get("run_attempt"),
                      "runner": (fenv.get("machine") or {}).get("host"), "cpu": (fenv.get("machine") or {}).get("cpu"),
                      "to_confirm": {i["key"]: i["text"] for i in items}}}


def shutdown_crashes(env):
    """{processes, crashes} of a player run's environment (#192), or None for a run from before #192 that has no count."""
    if env.get("player_processes") is None:
        return None
    return {"processes": env["player_processes"], "crashes": list(env.get("shutdown_crashes") or [])}


def frame_mode(ops):
    return "frame-sliced ({} operations per frame)".format(ops) if ops is not None else "the tight loop (one frame)"


def player_environment(env, verify, cfg, reference):
    rt = verify["candidate"]["runtime"]
    m = env["machine"]
    build = env["builds"]["candidate"]
    commit = env["candidate_commit"][:12]
    if env.get("candidate_head"):
        commit += " (merge of head {})".format(env["candidate_head"][:12])
    if env.get("candidate_changes"):
        commit += " with uncommitted changes"
    if env.get("since_defines"):  # as regression.py environment says it (#189)
        commit += ", with {}".format(" ".join(env["since_defines"]))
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
    if env.get("frame_slice_ops") is not None:
        line += ", " + frame_mode(env["frame_slice_ops"])
    out = {"line": line, "config": env["config"], "runtime": rt, "machine": m, "event": env.get("event"),
            "candidate_commit": env["candidate_commit"], "candidate_head": env.get("candidate_head"),
            "candidate_changes": env.get("candidate_changes"), "candidate_source": verify["candidate"]["source"],
            "since_defines": env.get("since_defines"),
            "baseline_source": verify["baseline"]["source"], "baseline_commit": cfg.get("commit"),
            "builds": env["builds"], "passes": env["passes"], "quick": env["quick"], "modes": env["modes"],
            "launcher": env.get("launcher"), "durations_s": env.get("durations_s"), "github": env.get("github"),
            "build_seconds": build.get("build_seconds")}
    # Only when set: a table of the tight loop has no such key (#202).
    if env.get("frame_slice_ops") is not None:
        out["frame_slice_ops"] = env["frame_slice_ops"]
    return out


def gate_value(scenario):
    """The gate's statistic of a scenario (GATE_STATISTIC), or None when it has none."""
    return (((scenario or {}).get("mixed") or {}).get("gate") or {}).get("statistic")


def evaluate_declared(e, scenarios, config):
    """A declared worst case or trade on this player (7.3): the worst case within its player bound and every target
    faster by more than it loses; a trade faster on Mono and IL2CPP Release. The recorded ratio is shown next to the
    measured one, the gate's statistic (#188)."""
    out = {"kind": e["kind"], "scenario": e["scenario"], "issue": e.get("issue"), "checks": []}
    player = CONFIGS[config]["player"]
    recorded = (e.get("players") or {}).get(player) or {}
    r = gate_value(scenarios.get(e["scenario"]))
    note = " (recorded {})".format(recorded["ratio"]) if "ratio" in recorded else ""
    if r is None:
        out["checks"].append((config, "not measured", None))
        return out
    if e["kind"] == "worst-case":
        limit = 1 + min(e.get("player_bound", rg.PLAYER_CEILING), rg.PLAYER_CEILING)
        out["checks"].append((config, "{:.3f} <= {:.3f}{}".format(r, limit, note), r <= limit))
        loss = max(0.0, r - 1)
        for t in e.get("targets", []):
            rt = gate_value(scenarios.get(t))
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
    w("## Benchmark regression, Unity {} {} player ({}){}{}".format(
        env["runtime"]["unity_version"], env["runtime"]["scripting_backend"], a["config"], " — A/A run" if a["aa"] else "",
        " — confirmation run" if a.get("confirmation") else ""))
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
    only = [s for s in a["scenarios"] if s.get("ran_in") == ["candidate"]]
    if only:
        w("Ran in the candidate only, since {} lacks their API (baseline.json `since`; judged on their checksum against "
          "the CoreCLR candidate's, in a verify process of their own and timed in no process, so that every other "
          "scenario follows the same scenarios in both roles): {}.".format(a["release"], ", ".join(
              "{} (API of {})".format(s["id"], s["since"]) for s in only)))
        w("")
    w("| Scenario | | Checksum | Zero-alloc (CoreCLR) | {} | Candidate |".format(a["release"]))
    w("|---|---|---|:---:|---:|---:|")
    for s in a["scenarios"]:
        c = s["checksum"]
        base = s["allocation"]["baseline"]
        w("| {} | {} | {} | {} | {} | {} |".format(
            s["id"], s["name"], ("= CoreCLR " + str(c["coreclr"])) if c["ok"] else "**mismatch**",
            "yes" + zero_where(s["zero_allocation"]) if s["zero_allocation"] is not False else "",
            alloc_text(base) if base else "— (not in it)",
            alloc_text(s["allocation"]["candidate"])))
    w("")
    gate = a["thresholds"]
    w("### Time ({})".format(gate["timing"]))
    w("")
    floor = ""
    if floor_entry:
        floor = " The noise floor (results/players/noise-floor.json, {}): {}.".format(
            floor_entry.get("measured", "?"), floor_entry.get("mixed", "?"))
    w("Candidate/baseline time per pipeline. B-4's statistic: each ratio is the geometric mean over the two variant orders "
      "of the medians over the passes; the statistic is the worse of the two scenario orders. The gate compares {} "
      "(#188): whole processes run slower now and then on the hosted runners, and none runs faster than its code. A row "
      "is marked when the gate's statistic is above its bound ({:.0%}, or a declared worst case's player_bound). The gate "
      "is {}: {}.{}".format(gate.get("statistic", GATE_STATISTIC), rg.PLAYER_CEILING, gate["timing"], gate["timing_why"],
                            floor))
    w("")
    w("| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Fastest processes | Bound "
      "| Δ ns |")
    w("|---|---:|---:|---:|---:|---:|---:|---:|---:|")
    for s in a["scenarios"]:
        m = s.get("mixed")
        if s["kind"] == "exceptional":
            continue
        g = m and m.get("gate")
        w("| {} | {} | {} | {} | {} | {} | {} | {} | {} |".format(
            s["id"], rg.fmt(m and m["baseline_ns"]), rg.fmt(m and m["candidate_ns"]),
            rg.fmt(m and m["orders"]["catalogue"]["ratio"], "{:.3f}"), rg.fmt(m and m["orders"]["reversed"]["ratio"], "{:.3f}"),
            rg.fmt(m and m["statistic"], "{:.3f}"),
            (("**{:.3f}**" if m["slower"] else "{:.3f}").format(g["statistic"])) if g else "—",
            rg.fmt(m and m["bound"], "{:.2f}"), rg.fmt(m and m["delta_ns"], "{:+.2f}")))
    c = a.get("calibration")
    if c:
        w("| calibration (no library code) | {} | {} | {} | {} | {} | | | {} |".format(
            rg.fmt(c["baseline_ns"]), rg.fmt(c["candidate_ns"]), rg.fmt(c["orders"]["catalogue"]["ratio"], "{:.3f}"),
            rg.fmt(c["orders"]["reversed"]["ratio"], "{:.3f}"), rg.fmt(c["statistic"], "{:.3f}"), rg.fmt(c["delta_ns"], "{:+.2f}")))
    w("")
    if a.get("to_confirm"):
        w("To be confirmed (#188): {}. The confirmation job builds both players again and runs them on another runner; "
          "only a failure both runs show blocks.".format(", ".join(t["key"] for t in a["to_confirm"])))
        w("")
    k = a.get("confirmation")
    if k:
        f = k["first"]
        w("Confirmation of run {} attempt {} ({}, {}) (#188): confirmed {}; not confirmed {}; this run only {}.".format(
            f.get("run") or "?", f.get("attempt") or "?", f.get("runner") or "?", f.get("cpu") or "?",
            ", ".join(k.get("confirmed") or []) or "none", ", ".join(k.get("cleared") or []) or "none",
            ", ".join(k.get("this_run_only") or []) or "none"))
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


FLOOR_ENTRY = (
    ("runs", lambda v: isinstance(v, list) and len(v) > 0 and all(isinstance(r, dict) for r in v),
     "the list of its runs (one or more)"),
    ("mixed_range", lambda v: isinstance(v, list) and len(v) == 2 and all(rg.is_number(x) and x > 0 for x in v)
     and v[0] <= v[1], "[lowest, highest] statistic: two positive numbers, the lowest first"),
    ("mixed_p90_deviation", lambda v: rg.is_number(v) and v >= 0, "a number, 0 or more"),
    ("time_gate", lambda v: isinstance(v, list) and len(v) == 2 and v[0] in ("blocking", "advisory", "informational")
     and isinstance(v[1], str), "[blocking | advisory | informational, why]"),
    ("gate", lambda v: gate_floor_problem(v) is None, "the floor of the gate's statistic, as players.py noise writes it "
     "(#188)"),
    ("frame_slice_ops", lambda v: v is None or (rg.is_int(v) and v >= 1),
     "the operations per frame of its runs, or null for the tight loop (#202)"),
)


def gate_floor_problem(g):
    """Why `gate` of a floor entry is not what gate_floor() writes, or None."""
    if not isinstance(g, dict):
        return "not an object"
    if not rg.is_text(g.get("statistic")) or not rg.is_text(g.get("text")):
        return "statistic and text are words"
    if not isinstance(g.get("confirmed"), bool) or not rg.is_int(g.get("samples")) or g["samples"] < 0:
        return "confirmed is true or false, samples a whole number"
    if not (isinstance(g.get("cpus"), list) and g["cpus"] and all(rg.is_text(c) for c in g["cpus"])):
        return "cpus is the list of CPU models"
    if not (isinstance(g.get("marked_slower"), list) and all(rg.is_text(c) for c in g["marked_slower"])):
        return "marked_slower is a list of scenarios"
    rng, p90 = g.get("range"), g.get("p90_deviation")
    if g["samples"] == 0:
        return None if rng is None and p90 is None else "range and p90_deviation are null without samples"
    if not (isinstance(rng, list) and len(rng) == 2 and all(rg.is_number(x) and x > 0 for x in rng) and rng[0] <= rng[1]):
        return "range is [lowest, highest]: two positive numbers, the lowest first"
    if not (rg.is_number(p90) and p90 >= 0):
        return "p90_deviation is a number, 0 or more"
    return None


def read_floor(path=None):
    """results/players/noise-floor.json, checked: GateError when it is missing, empty or malformed, when a configuration
    CI measures has no entry, or when an entry's recorded time gate is not what its figures give (the ratchet compares
    the recorded gates, check_ratchet.py)."""
    path = path or PLAYER_NOISE_JSON
    what = os.path.relpath(path, rg.REPO)
    if not os.path.exists(path):
        raise GateError("{} is missing: the time gates cannot be set, and a missing floor never makes a gate advisory "
                        "(players.py noise writes it)".format(what))
    floor = rg.load(path, what)
    if not isinstance(floor, dict) or not floor:
        raise GateError("{}: must be an object with an entry per player configuration".format(what))
    for config, entry in floor.items():
        if config not in CONFIGS:
            raise GateError("{}: {} is not a player configuration ({})".format(what, config, ", ".join(CONFIGS)))
        if not isinstance(entry, dict):
            raise GateError("{}: the entry of {} must be an object".format(what, config))
        for key, test, desc in FLOOR_ENTRY:
            if key not in entry or not test(entry[key]):
                raise GateError("{}: {}.{} must be {}, not {!r}".format(what, config, key, desc, entry.get(key)))
    missing = [c for c, v in CONFIGS.items() if v["ci"] and v["gated"] and c not in floor]
    if missing:
        raise GateError("{}: no floor for {}: the time gate of a configuration CI measures cannot be set without one"
                        .format(what, ", ".join(missing)))
    for config, entry in floor.items():
        if entry["gate"]["confirmed"] != CONFIGS[config]["confirm"]:
            raise GateError("{}: the gate floor of {} is of {}, but the failures of {} are {} (CONFIGS confirm): "
                            "players.py noise --write computes it again".format(
                                what, config, "pairs of runs" if entry["gate"]["confirmed"] else "single runs", config,
                                "confirmed by a second run" if CONFIGS[config]["confirm"] else "not confirmed"))
        gate = time_gate(config, floor)[0]
        if gate != entry["time_gate"][0]:
            raise GateError("{}: the time gate of {} is recorded as {}, but its figures make it {}".format(
                what, config, entry["time_gate"][0], gate))
    return floor


def report(args):
    """regression.py report RUN --player DIR...: one report per player run, RUN being the CoreCLR checksum reference.
    --confirm-of TABLE: the runs confirm the first run whose table this is (#188; one --player)."""
    cfg = rg.load_baseline()
    event = os.environ.get("GITHUB_EVENT_NAME") or None
    code = 0
    first = None
    try:
        reference = read_reference(args.run)
        floor = read_floor()
        if getattr(args, "confirm_of", None):
            if len(args.player) != 1:
                raise GateError("--confirm-of confirms one player run, not {}".format(len(args.player)))
            first = rg.load(args.confirm_of, "the first run's table (--confirm-of)")
    except GateError as e:
        write_summary(args.summary, "## Benchmark regression, players\n\n### Blocking gates: **failed**\n\nThe run cannot "
                                    "be judged: {}\n\n".format(e))
        raise
    for d in args.player:
        try:
            a = analyse(d, cfg, reference, event=event, floor=floor, first=first)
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
            stem = "players-{}{}{}".format(a["config"], "-aa" if a["aa"] else "", "-confirmation" if first else "")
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

SAMPLE = (
    ("config", lambda v: v in CONFIGS, "a player configuration"),
    ("aa", lambda v: isinstance(v, bool), "true or false"),
    ("same_code", rg.is_text, "why both roles ran the same code"),
    ("github_run", rg.is_text, "the run id"),
    ("github_attempt", rg.is_text, "the run attempt"),
    ("candidate_commit", lambda v: isinstance(v, str) and re.match(r"^[0-9a-f]{40}$", v), "a commit"),
    ("baseline_commit", lambda v: isinstance(v, str) and re.match(r"^[0-9a-f]{40}$", v), "a commit"),
    ("runner", rg.is_text, "the runner"),
    ("cpu", rg.is_text, "the CPU"),
    ("unity", rg.is_text, "the Unity version"),
    ("checksums", lambda v: isinstance(v, dict) and rg.is_int(v.get("ok")) and rg.is_int(v.get("scenarios")),
     "{ok, scenarios}"),
    ("blocking", lambda v: isinstance(v, list) and all(isinstance(b, str) for b in v), "the report's blocking lines"),
    ("statistics", lambda v: isinstance(v, dict) and len(v) > 0 and all(rg.is_number(x) and x > 0 for x in v.values()),
     "the mixed statistic of each scenario"),
    ("gate_statistics", lambda v: isinstance(v, dict) and len(v) > 0
     and all(rg.is_number(x) and x > 0 for x in v.values()), "the gate's statistic of each scenario (#188)"),
    ("confirmation", lambda v: isinstance(v, bool), "whether the table is a confirmation run's (#188)"),
    ("frame_slice_ops", lambda v: v is None or (rg.is_int(v) and v >= 1),
     "the run's operations per frame, or null for the tight loop (#202)"),
)


def runtime_identical(baseline_commit, candidate_commit):
    """Whether the two commits have the same NOPE runtime: then a run's two variants compiled the same code (both take
    the catalogue and the harness from the measured commit; README, 'How a player is made')."""
    r = subprocess.run(["git", "-C", rg.REPO, "diff", "--quiet", baseline_commit, candidate_commit, "--", rg.RUNTIME_PATH],
                       capture_output=True, text=True)
    if r.returncode not in (0, 1):
        raise GateError("git diff {} {} failed: {}".format(baseline_commit[:12], candidate_commit[:12], r.stderr.strip()))
    return r.returncode == 0


def sample(table, where):
    """What the noise floor keeps of a run's table (players-<config>[-aa].json): its mixed statistics and where they
    come from. The tables stay in the run's artifact and job summary; results/players/samples.json keeps these."""
    if not isinstance(table, dict) or table.get("config") not in CONFIGS or not isinstance(table.get("scenarios"), list):
        raise GateError("{} is not a player table (report --player --tables)".format(where))
    env = table["environment"]
    gh_ = env.get("github") or {}
    base, cand = env.get("baseline_commit"), env.get("candidate_commit")
    if table["aa"]:
        same = "A/A: the baseline in both roles"
    elif rg.is_text(base) and rg.is_text(cand) and runtime_identical(base, cand):
        same = "{} and {} have the same {}".format(base[:12], cand[:12], rg.RUNTIME_PATH)
    else:
        raise GateError("{} is neither an A/A run nor a run whose two variants have the same runtime ({} and {}): it "
                        "measured a change, not the noise".format(where, (base or "?")[:12], (cand or "?")[:12]))
    out = {"config": table["config"], "aa": table["aa"], "same_code": same,
           "github_run": str(gh_.get("run_id") or ""), "github_attempt": str(gh_.get("run_attempt") or ""),
           "candidate_commit": cand, "baseline_commit": base, "runner": env["machine"]["host"],
           "cpu": env["machine"]["cpu"], "unity": env["runtime"]["unity_version"],
           "checksums": {"ok": sum(1 for s in table["scenarios"] if s["checksum"]["ok"]),
                         "scenarios": len(table["scenarios"])},
           "blocking": list(table.get("blocking") or []),
           "statistics": {s["id"]: s["mixed"]["statistic"] for s in table["scenarios"] if s.get("mixed")},
           "gate_statistics": {s["id"]: gate_value(s) for s in table["scenarios"] if s.get("mixed")},
           "confirmation": table.get("confirmation") is not None,
           # The mode of the run (#202): the floor of a configuration takes the samples of one mode.
           "frame_slice_ops": env.get("frame_slice_ops")}
    if any(v is None for v in out["gate_statistics"].values()):
        raise GateError("{} was reported before the gate's statistic (#188): report the run again with this players.py"
                        .format(where))
    check_sample(out, where)
    return out


def check_sample(s, where):
    if not isinstance(s, dict):
        raise GateError("{}: a sample must be an object".format(where))
    for key, test, what in SAMPLE:
        if key not in s or not test(s[key]):
            raise GateError("{}: '{}' must be {}, not {!r}".format(where, key, what, s.get(key)))
    return s


def read_samples(path=None):
    path = path or PLAYER_SAMPLES_JSON
    what = os.path.relpath(path, rg.REPO)
    data = rg.load(path, what)
    if not (isinstance(data, dict) and data.get("schema") == 1 and isinstance(data.get("runs"), list)):
        raise GateError("{}: must be {{\"schema\": 1, \"runs\": [...]}}".format(what))
    return [check_sample(s, "{} run {}".format(what, k)) for k, s in enumerate(data["runs"])]


def p90_deviation(values):
    devs = sorted(abs(v - 1) for v in values)
    return devs[min(len(devs) - 1, int(math.ceil(0.9 * len(devs))) - 1)]


def gate_floor(config, runs):
    """The floor of the gate's statistic (#188) of one configuration's samples: of single runs, or, for a configuration
    whose failures a second run confirms (CONFIGS confirm), of every pair of runs, what both show (confirmed_value)."""
    confirmed = CONFIGS[config]["confirm"]
    if confirmed:
        values = [(confirmed_value(a["gate_statistics"][sid], b["gate_statistics"][sid]), sid)
                  for a, b in itertools.combinations(runs, 2)
                  for sid in sorted(set(a["gate_statistics"]) & set(b["gate_statistics"]))]
        samples, what = len(runs) * (len(runs) - 1) // 2, "pair(s) of runs, what both show"
    else:
        values = [(v, sid) for t in runs for sid, v in sorted(t["gate_statistics"].items())]
        samples, what = len(runs), "single run(s)"
    out = {"statistic": GATE_STATISTIC, "confirmed": confirmed, "samples": samples if values else 0,
           "cpus": sorted({t["cpu"] for t in runs}), "range": None, "p90_deviation": None, "marked_slower": [],
           "text": "no pair of runs yet"}
    if values:
        values.sort()
        p90 = p90_deviation(v for v, _ in values)
        out.update(range=[round(values[0][0], 4), round(values[-1][0], 4)], p90_deviation=round(p90, 4),
                   marked_slower=sorted({sid for v, sid in values if v > PLAYER_TIME_RATIO}),
                   text="{:.3f} to {:.3f} (largest {}), 90% of rows within ±{:.1%}; {} {}".format(
                       values[0][0], values[-1][0], values[-1][1], p90, samples, what))
    return out


def floor_mode(samples, config):
    """The mode whose samples make the floor of a configuration (#202): FRAMES, the mode CI runs, once there is a sample
    of it; until then the tight loop's (None), whose floor never makes the time gate blocking (time_gate). Samples of
    other modes stay in samples.json and out of the floor."""
    modes = {t["frame_slice_ops"] for t in samples if t["config"] == config}
    return FRAMES if FRAMES in modes else None


def noise_floor(samples):
    """The players' noise floor, per configuration, from the samples of runs whose roles ran the same code, in one mode
    (floor_mode, #202): B-4's statistic of single runs (mixed_*), and the gate's (gate, #188)."""
    modes = {c: floor_mode(samples, c) for c in {t["config"] for t in samples}}
    samples = [t for t in samples if t["frame_slice_ops"] == modes[t["config"]]]
    out = {}
    for t in samples:
        f = out.setdefault(t["config"], {"runs": [], "mixed": [], "marked": set()})
        f["runs"].append({"commit": t["candidate_commit"][:12], "aa": t["aa"], "runner": t["runner"], "cpu": t["cpu"],
                          "unity": t["unity"], "github_run": t["github_run"], "github_attempt": t["github_attempt"]})
        for sid, statistic in sorted(t["statistics"].items()):
            f["mixed"].append((statistic, sid))
            if statistic > PLAYER_TIME_RATIO:
                f["marked"].add(sid)
    result = {}
    for config, f in sorted(out.items()):
        values = sorted(f["mixed"])
        if not values:
            continue
        p90 = p90_deviation(v for v, _ in values)
        result[config] = {
            "runs": f["runs"],
            "marked_slower": sorted(f["marked"]),
            "mixed_range": [round(values[0][0], 4), round(values[-1][0], 4)],
            "mixed_p90_deviation": round(p90, 4),
            "mixed": "{:.3f} to {:.3f} (largest {}), 90% of rows within ±{:.1%}".format(values[0][0], values[-1][0],
                                                                                       values[-1][1], p90),
            "measured": "{} run(s) of the same code in both roles on {} ({}), {}".format(
                len(f["runs"]), ", ".join(sorted({r["runner"] for r in f["runs"]})),
                ", ".join(sorted({r["cpu"] for r in f["runs"]})), frame_mode(modes[config])),
            "frame_slice_ops": modes[config],
        }
        result[config]["gate"] = gate_floor(config, [t for t in samples if t["config"] == config])
        result[config]["time_gate"] = list(time_gate(config, result))
    return result


def noise(args):
    """Adds the tables of runs of the same code to the samples, and writes the floor computed from all of them."""
    samples = read_samples(args.samples) if os.path.exists(args.samples) else []
    seen = {(s["github_run"], s["github_attempt"], s["config"], s["confirmation"], s["frame_slice_ops"])
            for s in samples}
    for path in args.tables:
        s = sample(rg.load(path), path)
        key = (s["github_run"], s["github_attempt"], s["config"], s["confirmation"], s["frame_slice_ops"])
        if key in seen:
            print("{}: run {} attempt {} of {}{}, {}, is already a sample".format(
                path, *key[:3], " (confirmation)" if key[3] else "", frame_mode(key[4])))
            continue
        seen.add(key)
        samples.append(s)
    result = noise_floor(samples)
    for config, e in result.items():
        print("{}: {}; mixed {}; marked slower: {}; the gate's statistic {}; time gate {}".format(
            config, e["measured"], e["mixed"], ", ".join(e["marked_slower"]) or "none", e["gate"]["text"],
            e["time_gate"][0]))
    if args.write:
        for path, data in ((args.samples, {"schema": 1, "runs": samples}), (args.write, result)):
            os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
            with open(path, "w", encoding="utf-8") as fh:
                rg.dump(data, fh)
    return 0


# ---------------------------------------------------------------------------------------------------- GitHub

def gh(*args, stdin=None):
    try:
        r = subprocess.run(["gh"] + list(args), input=stdin, capture_output=True, text=True)
    except OSError as e:
        raise GateError("gh (the GitHub CLI) cannot be started: {}".format(e))
    if r.returncode != 0:
        raise GateError("gh {} failed: {}".format(" ".join(args[:3]), (r.stderr or r.stdout).strip()))
    return r.stdout


def gh_json(what, *args):
    """gh's JSON output; GateError (fails closed) for an empty or malformed answer."""
    out = gh(*args)
    values = []
    try:
        dec, pos = json.JSONDecoder(), 0
        while pos < len(out):
            while pos < len(out) and out[pos].isspace():
                pos += 1
            if pos == len(out):
                break
            value, pos = dec.raw_decode(out, pos)
            values.append(value)
    except ValueError as e:
        raise GateError("{}: gh answered with something that is not JSON ({}): {!r}".format(what, e, out[:200]))
    if not values:
        raise GateError("{}: gh answered with nothing".format(what))
    return values


def require(item, fields, what):
    """item's fields, each of the given type; GateError for a missing or malformed one (fails closed)."""
    if not isinstance(item, dict):
        raise GateError("{}: not an object: {!r}".format(what, item))
    for key, kind in fields.items():
        if key not in item or not isinstance(item[key], kind) or isinstance(item[key], bool) and kind is not bool:
            raise GateError("{}: the field '{}' is missing or not {}: {!r}".format(what, key, kind.__name__,
                                                                                 item.get(key)))
    return item


# ---------------------------------------------------------------------------------------------------- the nightly's issue

def tracking_issues(repo, title=TRACKING_TITLE, mark=TRACKING_MARK):
    """The open tracking issues: the bot's open issues with TRACKING_TITLE, or with TRACKING_MARK in their body (renamed).
    An issue anybody else opens with that title is not one (it neither holds a release nor gets the nightly's comments).
    Returns ([numbers], [numbers of look-alikes by others]). title and mark: another workflow's issue (the code-size
    gate's on develop, headtohead.py gate-tracking-issue, #224)."""
    pages = gh_json("the open issues of " + repo, "api", "--paginate", "repos/{}/issues?state=open&per_page=100".format(repo))
    mine, others = [], []
    for page in pages:
        if not isinstance(page, list):
            raise GateError("the open issues of {}: expected a list, got {!r}".format(repo, page)[:300])
        for item in page:
            require(item, {"number": int, "title": str, "user": dict}, "an open issue of " + repo)
            if "pull_request" in item:
                continue
            ours = item["title"] == title or mark in (item.get("body") or "")
            if not ours:
                continue
            login = require(item["user"], {"login": str}, "the author of issue #{}".format(item["number"]))["login"]
            (mine if login == TRACKING_AUTHOR else others).append(item["number"])
    return sorted(mine), sorted(others)


def open_tracking_issue(repo, title=TRACKING_TITLE, mark=TRACKING_MARK):
    mine, _ = tracking_issues(repo, title, mark)
    return mine[0] if mine else None


def post_tracking_issue(repo, status, body, dry_run, title=TRACKING_TITLE, mark=TRACKING_MARK, who="the nightly"):
    """One issue per failing streak: a failure opens it (labels performance and area:ci, the mark first in its body)
    or comments on the open one; a pass comments on the open one and leaves it to a person to close. dry_run: says what
    `who` would do, and writes nothing."""
    number = open_tracking_issue(repo, title, mark)
    if status == "failed":
        action = "comment on #{}".format(number) if number else "open the issue '{}'".format(title)
    else:
        action = "comment on #{} (passed again)".format(number) if number else None
    if action is None:
        print("{} passed; no tracking issue is open".format(who))
        return 0
    if dry_run:
        print("dry run: {} would {}, with this text:\n\n{}".format(who, action, body))
        return 0
    if number:
        gh("issue", "comment", str(number), "--repo", repo, "--body-file", "-", stdin=body)
    else:
        print(gh("issue", "create", "--repo", repo, "--title", title, "--label", "performance",
                 "--label", "area:ci", "--body-file", "-", stdin=mark + "\n" + body).strip())
    print("did: " + action)
    return 0


def tracking_body(status, tables_dir, run_url, sha):
    lines = []
    if status == "failed":
        lines.append("The nightly player benchmarks failed on `develop` at {} ([run]({})).".format(sha[:12], run_url))
        lines.append("")
        found, other = False, []
        # The tables of every player job (the artifacts, downloaded together); a missing folder has none.
        for path in sorted(glob.glob(os.path.join(tables_dir, "**", "players-*.json"), recursive=True)
                           if tables_dir else []):
            t = rg.load(path)
            env = t.get("environment") if isinstance(t.get("environment"), dict) else {}
            # Only this commit's (#249): after "Re-run all jobs" on a develop that moved, a player job that failed
            # before uploading leaves the attempt before's table, of the commit before, as the newest of its slot.
            if env.get("candidate_commit") != sha:
                other.append("{} ({})".format(t.get("config"), str(env.get("candidate_commit") or "no commit")[:12]))
                continue
            if t.get("blocking"):
                found = True
                lines.append("**{}**{}:".format(t.get("config"), " (confirmation, #188)" if t.get("confirmation") else ""))
                lines += ["- " + b for b in t["blocking"][:20]]
                lines.append("")
        if not found:
            lines.append("No table names a failed gate: the plan, the CoreCLR reference, a build or a player run failed "
                         "before the gates (see the run's log).")
            lines.append("")
        if other:
            lines.append("Not read, as tables of another commit than {} (an earlier attempt's): {}.".format(
                sha[:12], ", ".join(other)))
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
    body = tracking_body(args.status, args.tables, args.run_url, sha)
    return post_tracking_issue(repo, args.status, body, args.dry_run)


# ---------------------------------------------------------------------------------------------------- release check

# What a player run's result depends on. A run is evidence for a release only when the release has the same files here
# as the commit the run measured (tree equality: a change committed before a run and merged after it is not measured by
# it, whatever the dates say). Compared at the measured commit:
MEASURED_PATHS = (
    rg.RUNTIME_PATH,                        # the code measured
    "dotnet/benchmarks/Regression",         # catalogue, harness, variants, player, baseline.json, tools, noise floor
    "Packages/manifest.json",               # the players' UniTask (players.py unity_manifest)
    "dotnet/Directory.Build.props",         # what MSBuild evaluates for the variants (players.py evaluate) and for
    "dotnet/Directory.Packages.props",      # the CoreCLR reference ...
    "dotnet/global.json",
    "dotnet/NuGet.config",
    "dotnet/build",
    "Assets/Tests/TestKit/AllocAssert.cs",  # ... whose host links the test kit's allocation measurement
)
# Compared at the commit the run took its workflow from (a scheduled run takes main's, and measures develop):
WORKFLOW_PATHS = (".github/workflows/" + WORKFLOW,)
# Inside those paths, what no run depends on: documentation, the committed results (except the noise floor, which
# decides whether a time gate blocks) and the self-tests.
NOT_MEASURED = re.compile(r"\.md$|^dotnet/benchmarks/Regression/results/(?!players/noise-floor\.json$)|"
                          r"^dotnet/benchmarks/Regression/tools/test_[^/]*\.py$")
FULL = "full"
# The job names of benchmark-players.yml, which say what a run measured (a scheduled run's headSha is main's, so the
# measured commit is read from here): the CoreCLR job names the mode, the configurations and the commit; each player
# job its configuration, the mode and the commit. players.py plan writes the mode.
CORECLR_JOB = re.compile(r"^CoreCLR checksums \(net9\.0\), (?P<mode>full|A/A|\d+ passes) run of "
                         r"(?P<configs>[a-z0-9-]+(?:,[a-z0-9-]+)*) at (?P<sha>[0-9a-f]{40})$")
PLAYER_JOB = re.compile(r"^Player \((?P<config>[a-z0-9-]+)\), (?P<mode>full|A/A|\d+ passes) run at "
                        r"(?P<sha>[0-9a-f]{40})$")
# The confirmation of a player job's time failures (#188): its failure fails the run, which is what the release check
# reads; the name only lets the check say so.
CONFIRMATION_JOB = re.compile(r"^Confirmation \((?P<config>[a-z0-9-]+)\), (?P<mode>full|A/A|\d+ passes) run at "
                              r"(?P<sha>[0-9a-f]{40})$")
# attempt: the run's final attempt, whose conclusion `conclusion` is and whose jobs list_jobs reads (#193): a re-run of
# the failed jobs makes a new attempt that holds the jobs it did not run as they ended, so the final attempt is the
# whole run as it stands, and an earlier attempt that passed never decides.
RUN_FIELDS = {"databaseId": int, "url": str, "event": str, "status": str, "conclusion": str, "createdAt": str,
              "headSha": str, "headBranch": str, "attempt": int}
# Schedules run only on the default branch, with its workflow file; a scheduled run elsewhere is not one GitHub made.
DEFAULT_BRANCH = "main"
REPO_NAME = re.compile(r"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$")
# A GitHub remote: https://github.com/OWNER/NAME[.git] (credentials before the host allowed), git@github.com:OWNER/NAME
# or ssh://git@github.com[:port]/OWNER/NAME.
GITHUB_REMOTE = re.compile(r"^(?:https://(?:[^@/]+@)?github\.com/|git@github\.com:|ssh://git@github\.com(?::\d+)?/)"
                           r"(?P<repo>[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+?)(?:\.git)?/?$")


def repository(given):
    """OWNER/NAME of the repository whose runs release-check reads: --repo, else GITHUB_REPOSITORY (GitHub Actions),
    else the GitHub URL of this clone's remote `origin` (a workstation, release.py prepare; the review of #184).
    GateError when none names a GitHub repository: a missing remote or another host never guesses one."""
    repo = given or os.environ.get("GITHUB_REPOSITORY")
    if repo:
        if not REPO_NAME.match(repo):
            raise GateError("the repository must be OWNER/NAME, not {!r}".format(repo))
        return repo
    r = subprocess.run(["git", "-C", rg.REPO, "remote", "get-url", "origin"], capture_output=True, text=True)
    url = r.stdout.strip()
    if r.returncode != 0 or not url:
        raise GateError("no repository to read: pass --repo OWNER/NAME (GITHUB_REPOSITORY is not set, and this clone "
                        "has no remote 'origin')")
    m = GITHUB_REMOTE.match(url)
    if not m:
        raise GateError("no repository to read: pass --repo OWNER/NAME (GITHUB_REPOSITORY is not set, and the remote "
                        "'origin', {}, is not a GitHub repository)".format(re.sub(r"//[^@/]+@", "//", url)))
    return m.group("repo")


def run_mode(aa, passes):
    """How a run is named by what it measured: only a full run (no A/A, the default 3 passes) is evidence for a release."""
    if aa:
        return "A/A"
    return FULL if passes == 3 else "{} passes".format(passes)


def changed_paths(a, b, paths, repo=None):
    """The files under paths that differ between commits a and b, without NOT_MEASURED; None when a commit is not here."""
    repo = repo or rg.REPO
    for sha in (a, b):
        if not has_commit(sha, repo):
            return None
    r = subprocess.run(["git", "-C", repo, "diff", "--name-only", "--no-renames", a, b, "--"] + list(paths),
                       capture_output=True, text=True)
    if r.returncode != 0:
        raise GateError("git diff {} {} failed: {}".format(a[:12], b[:12], r.stderr.strip()))
    return [f for f in r.stdout.splitlines() if f and not NOT_MEASURED.search(f)]


def has_commit(sha, repo=None):
    """Whether the commit is here, fetching it from origin when it is not (a run on a branch this checkout lacks)."""
    repo = repo or rg.REPO

    def present():
        return subprocess.run(["git", "-C", repo, "cat-file", "-e", sha + "^{commit}"], capture_output=True).returncode == 0
    if present():
        return True
    subprocess.run(["git", "-C", repo, "fetch", "-q", "--no-tags", "origin", sha], capture_output=True)
    return present()


def measured(jobs):
    """What a run measured, from its job names: {sha, mode, configs, players: {config: conclusion}}; None when it
    measured nothing (its plan failed before the CoreCLR job had a name) or when its jobs contradict one another."""
    core = [m for m in (CORECLR_JOB.match(j["name"]) for j in jobs) if m]
    if len(core) != 1:
        return None
    m = core[0]
    out = {"sha": m["sha"], "mode": m["mode"], "configs": m["configs"].split(","), "players": {}, "confirmations": {}}
    for j in jobs:
        for regex, key in ((PLAYER_JOB, "players"), (CONFIRMATION_JOB, "confirmations")):
            p = regex.match(j["name"])
            if p:
                if p["sha"] != out["sha"] or p["mode"] != out["mode"] or p["config"] in out[key]:
                    return None
                out[key][p["config"]] = j["conclusion"]
    return out


def release_problems(runs, jobs_of, against, differs, now, max_age_hours):
    """Whether the player benchmarks allow a release whose head is `against` (pure, for the tests): (problems, warnings,
    notes). runs: benchmark-players.yml's runs, newest first; jobs_of(run): its jobs; differs(measured_sha, workflow_sha):
    the measured files that differ from the release's (None: a commit is not available).

    Per suite, the newest full run (no A/A, every configuration of the suite, the default passes) started by schedule or
    workflow_dispatch whose measured commit has the release's files (MEASURED_PATHS; its workflow file at the commit
    the run took it from) decides: it must have passed. No such run holds the release; so does a failed one, even when
    an older run of the same files passed. A run is its final attempt (list_jobs, #193): its conclusion and its jobs,
    those a re-run of the failed jobs ran and those it kept; an earlier attempt neither passes nor fails it. A run on another branch or another commit counts when its files match, and
    only then (a scheduled run only on the default branch); how old it is only warns."""
    problems, warnings, notes, used = [], [], [], {}
    for suite, configs in SUITES.items():
        decided = None
        for r in runs:
            if r["event"] not in ("schedule", "workflow_dispatch") or r["status"] != "completed":
                continue
            if r["event"] == "schedule" and r["headBranch"] != DEFAULT_BRANCH:
                notes.append("{}: a scheduled run on {}, but schedules run only on {}; not counted".format(
                    r["url"], r["headBranch"], DEFAULT_BRANCH))
                continue
            m = measured(jobs_of(r))
            if m is None:
                notes.append("{}: measured nothing that can be read (its plan failed, or its job names are not this "
                             "script's)".format(r["url"]))
                continue
            if m["mode"] != FULL or not set(configs) <= set(m["configs"]):
                continue
            if r["event"] == "workflow_dispatch" and m["sha"] != r["headSha"]:
                notes.append("{}: dispatched on {} but names {} as measured; not counted".format(
                    r["url"], r["headSha"][:12], m["sha"][:12]))
                continue
            diff = differs(m["sha"], r["headSha"])
            if diff is None:
                notes.append("{}: its commits ({} measured, workflow {}) are not available here; not counted".format(
                    r["url"], m["sha"][:12], r["headSha"][:12]))
                continue
            if diff:
                notes.append("{} ({} on {}) measured {}, which differs from the release in {}{}".format(
                    r["url"], suite, r["headBranch"], m["sha"][:12], ", ".join(diff[:5]),
                    " and {} more".format(len(diff) - 5) if len(diff) > 5 else ""))
                continue
            if r["conclusion"] == "cancelled":
                notes.append("{}: cancelled; not counted".format(r["url"]))
                continue
            missing = [c for c in configs if m["players"].get(c) != "success"]
            if r["conclusion"] == "success" and not missing:
                decided = r
                used[suite] = r
                age = (now - parse_time(r["createdAt"])).total_seconds() / 3600
                if age > max_age_hours:
                    warnings.append("the {} run that measured this release ({}) is {:.0f} hours old: its files are the "
                                    "release's, so it counts, but is the schedule still running?".format(suite, r["url"], age))
                break
            unconfirmed = ["confirmation of {} {}".format(c, m["confirmations"][c]) for c in configs
                           if m["confirmations"].get(c) not in (None, "success", "skipped")]
            problems.append("the newest full {} run that measured this release's files failed: {} ({}{}); fix it and run "
                            "it again".format(suite, r["url"], r["conclusion"], "; not passed: " + ", ".join(
                                ["{} {}".format(c, m["players"].get(c) or "missing") for c in missing] + unconfirmed)
                                if missing or unconfirmed else ""))
            decided = r
            break
        if decided is None:
            problems.append("no full {} run of {} measured the files this release has ({}): dispatch one on the release's "
                            "commit, or on develop when it has the same files: gh workflow run {} --ref <branch> -f "
                            "suite={}".format(suite, WORKFLOW, against[:12], WORKFLOW, suite))
    return problems, warnings, list(dict.fromkeys(notes)), used


def parse_time(text):
    try:
        return datetime.datetime.strptime(text, "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=datetime.timezone.utc)
    except (TypeError, ValueError):
        raise GateError("a run's createdAt is not a time: {!r}".format(text))


def list_runs(repo, limit):
    pages = gh_json("the runs of " + WORKFLOW, "run", "list", "--repo", repo, "--workflow", WORKFLOW, "--limit",
                    str(limit), "--json", ",".join(RUN_FIELDS))
    if len(pages) != 1 or not isinstance(pages[0], list):
        raise GateError("the runs of {}: expected one list, got {!r}".format(WORKFLOW, pages)[:300])
    runs = [require(r, RUN_FIELDS, "a run of " + WORKFLOW) for r in pages[0]]
    for r in runs:
        if not re.fullmatch(r"[0-9a-f]{40}", r["headSha"]) or not r["headBranch"]:
            raise GateError("{}: the head commit {!r} or the branch {!r} is not one".format(
                r["url"], r["headSha"], r["headBranch"]))
        if r["attempt"] < 1:
            raise GateError("{}: the attempt {!r} is not one".format(r["url"], r["attempt"]))
    return sorted(runs, key=lambda r: (r["createdAt"], r["databaseId"]), reverse=True)


def list_jobs(repo, run):
    """The jobs of the run's final attempt (list_runs' `attempt`), the one its conclusion is of (#193). Asked by attempt,
    not as the newest: an attempt started after list_runs read the run would otherwise lend its jobs to the conclusion
    of the one before. A job of another attempt in the answer fails closed."""
    what = "the jobs of {} (attempt {})".format(run["url"], run["attempt"])
    pages = gh_json(what, "api", "repos/{}/actions/runs/{}/attempts/{}/jobs?per_page=100".format(
        repo, run["databaseId"], run["attempt"]))
    data = require(pages[0], {"total_count": int, "jobs": list}, what)
    if data["total_count"] > len(data["jobs"]):
        raise GateError("{}: {} of {} listed".format(what, len(data["jobs"]), data["total_count"]))
    for j in data["jobs"]:
        require(j, {"name": str, "run_attempt": int}, "a job of " + run["url"])
        if not isinstance(j.get("conclusion"), (str, type(None))):
            raise GateError("a job of {}: the conclusion is {!r}".format(run["url"], j.get("conclusion")))
        if j["run_attempt"] != run["attempt"]:
            raise GateError("{}: the job {!r} is of attempt {}".format(what, j["name"], j["run_attempt"]))
    return data["jobs"]


def release_check(args):
    repo = repository(args.repo)
    try:
        against = rg.git("rev-parse", "--verify", "--quiet", args.against + "^{commit}")
    except GateError:
        against = ""
    if not against:
        raise GateError("--against {} is not a commit here".format(args.against))
    runs = list_runs(repo, args.limit)
    cache = {}

    def jobs_of(r):
        if r["databaseId"] not in cache:
            cache[r["databaseId"]] = list_jobs(repo, r)
        return cache[r["databaseId"]]

    def differs(measured_sha, workflow_sha):
        code = changed_paths(measured_sha, against, MEASURED_PATHS)
        flow = changed_paths(workflow_sha, against, WORKFLOW_PATHS)
        return None if code is None or flow is None else code + flow

    problems, warnings, notes, used = release_problems(runs, jobs_of, against, differs,
                                                       datetime.datetime.now(datetime.timezone.utc), args.max_age_hours)
    mine, others = tracking_issues(repo)
    if mine:
        problems.append("the tracking issue of the nightly player benchmarks is open: {} (close it once the cause is "
                        "fixed and a nightly has passed again)".format(", ".join("#{}".format(n) for n in mine)))
    for n in others:
        notes.append("#{} has the tracking issue's title or mark but was not opened by {}; it does not hold a release"
                     .format(n, TRACKING_AUTHOR))
    print("player benchmarks for a release at {} (the files of {} and {}):".format(
        against[:12], ", ".join(MEASURED_PATHS), ", ".join(WORKFLOW_PATHS)))
    for suite, r in sorted(used.items()):
        print("  {}: {} ({}, attempt {}, {}, on {})".format(suite, r["url"], r["conclusion"], r.get("attempt"),
                                                            r["createdAt"], r["headBranch"]))
    for n in notes[:20]:
        print("  note: " + n)
    for w in warnings:
        print("::warning title=Player benchmarks::" + w)
    for p in problems:
        print("::error title=Player benchmarks::" + p)
    print("player benchmarks: {}".format("a release may go ahead" if not problems else
                                         "{} problem(s); CONTRIBUTING.md, release step 0".format(len(problems))))
    return 1 if problems else 0


# ---------------------------------------------------------------------------------------------------- plan (CI)

def plan(args):
    """The configurations a workflow run measures, as JSON for a job matrix (benchmark-players.yml)."""
    configs = [c.strip() for c in (args.configs or "").split(",") if c.strip()] or SUITES[args.suite]
    unknown = [c for c in configs if c not in CONFIGS]
    if unknown:
        raise GateError("unknown configuration(s) {}: {}".format(", ".join(unknown), ", ".join(CONFIGS)))
    local = [c for c in configs if not CONFIGS[c]["ci"]]
    if local:
        raise GateError("{} runs on a workstation only (README, 'Unity 7 CoreCLR player')".format(", ".join(local)))
    if len(set(configs)) != len(configs):
        raise GateError("a configuration is named twice: {}".format(",".join(configs)))
    if args.aa not in ("true", "false") or args.passes < 1:
        raise GateError("--aa is true or false and --passes at least 1 (got {!r}, {})".format(args.aa, args.passes))
    # The job names carry these (release_check reads what a run measured from them).
    outputs = {"configs": json.dumps(configs), "configs_text": ",".join(configs),
               "mode": run_mode(args.aa == "true", args.passes),
               # The configurations whose time failures the confirmation job confirms (#188).
               "confirm": json.dumps([c for c in configs if CONFIGS[c]["confirm"]])}
    for key, value in outputs.items():
        print("{}={}".format(key, value))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("".join("{}={}\n".format(k, v) for k, v in outputs.items()))
    return 0


def first_needs_confirmation(t, config, aa, what):
    """(needed, why) of one configuration's first run (#188): needed when its table lists time failures to confirm and
    no blocking line (a run that failed already stays failed). GateError when it is not that table."""
    if not isinstance(t, dict) or t.get("config") != config or t.get("aa") is not aa:
        raise GateError("{} is not the table of {}{}".format(what, config, " (A/A)" if aa else ""))
    if t.get("confirmation") is not None:
        raise GateError("{} is a confirmation run's".format(what))
    items, blocking = t.get("to_confirm"), t.get("blocking")
    if not (isinstance(items, list) and all(isinstance(i, dict) and rg.is_text(i.get("key")) for i in items)
            and isinstance(blocking, list)):
        raise GateError("{} has no to_confirm list (made before #188?)".format(what))
    keys = [i["key"] for i in items]
    if not keys:
        return False, "the first run of {} has no time failure to confirm".format(config)
    if blocking:
        return False, "the first run of {} failed its blocking gates already; a confirmation would not change it".format(
            config)
    return True, "the first run of {} shows {}: an independent build on another runner confirms or clears them".format(
        config, ", ".join(keys))


def confirm_needed(args):
    """The configurations whose players the confirmation job of benchmark-players.yml builds and runs again (#188):
    configs=[...] of --configs (the plan's `confirm`), each whose first run's table, found once under --tables, lists
    time failures to confirm. GateError when a table is missing or is not a first run's: the job then fails, and a time
    failure never passes unconfirmed."""
    try:
        configs = json.loads(args.configs)
    except ValueError:
        configs = None
    if not (isinstance(configs, list) and all(c in CONFIGS and CONFIGS[c]["confirm"] for c in configs)):
        raise GateError("--configs must be a JSON list of configurations whose failures are confirmed, not {!r}".format(
            args.configs))
    if args.aa not in ("true", "false"):
        raise GateError("--aa is true or false, not {!r}".format(args.aa))
    aa, needed, lines = args.aa == "true", [], []
    for config in configs:
        name = "players-{}{}.json".format(config, "-aa" if aa else "")
        found = sorted(glob.glob(os.path.join(args.tables, "**", name), recursive=True))
        if len(found) != 1:
            raise GateError("{} {} under {}: the first run's table of {} must be there once (did its player job "
                            "fail before its report?)".format(len(found), name, args.tables, config))
        yes, why = first_needs_confirmation(rg.load(found[0], found[0]), config, aa, found[0])
        if yes:
            needed.append(config)
        lines.append(why)
    text = "; ".join(lines) or "no configuration of this run has its time failures confirmed"
    print(text)
    write_summary(args.summary, "## Confirmation of the players' time gate (#188)\n\n{}.\n\n".format(text))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("configs={}\n".format(json.dumps(needed)))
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
    r.add_argument("--launcher", help="a command prefix that runs each player, e.g. 'docker run --rm -v ... IMAGE'. "
                   "Without it a Linux run with no DISPLAY uses 'xvfb-run --auto-servernum' (#298): a player that runs "
                   "frames needs an X display, and every player runs a few before it quits (#192)")
    r.add_argument("--frames", type=int, help="at most this many operations per frame (default: FRAMES, {}, the mode "
                   "the noise floor describes; #202)".format(FRAMES))
    r.add_argument("--tight", action="store_true", help="every pass in one frame (the tight loop, before #202): its time "
                   "gate is advisory, as no noise floor describes it")
    n = sub.add_parser("noise")
    n.add_argument("tables", nargs="*", help="players-<config>[-aa].json of report --player --tables (A/A runs, or "
                                             "runs whose two variants have the same runtime)")
    n.add_argument("--samples", default=PLAYER_SAMPLES_JSON, help="the samples so far (results/players/samples.json)")
    n.add_argument("--write", help="results/players/noise-floor.json; the samples go back to --samples")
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
    pl.add_argument("--aa", default="false", help="true for an A/A run")
    pl.add_argument("--passes", type=int, default=3)
    pl.add_argument("--github-output")
    cn = sub.add_parser("confirm-needed", help="the configurations the confirmation job runs again (#188)")
    cn.add_argument("--tables", required=True, help="the first runs' artifacts (each players-<config>[-aa].json once)")
    cn.add_argument("--configs", required=True, help="the plan's `confirm`: a JSON list of configurations")
    cn.add_argument("--aa", default="false", help="true for an A/A run")
    cn.add_argument("--summary")
    cn.add_argument("--github-output")
    c = sub.add_parser("release-check")
    c.add_argument("--repo")
    c.add_argument("--against", default="HEAD", help="the release's head: its files must be the ones the runs measured")
    c.add_argument("--max-age-hours", type=float, default=48, help="a run older than this is a warning, not a block")
    c.add_argument("--limit", type=int, default=100, help="how many of the workflow's newest runs to look at")
    args = p.parse_args(argv)
    try:
        return {"setup": setup, "build": build, "run": run_command, "noise": noise,
                "tracking-issue": tracking_issue,
                "release-check": release_check, "plan": plan, "confirm-needed": confirm_needed}[args.command](args)
    except GateError as e:
        print("::error title=Benchmark players::" + str(e).splitlines()[0])
        print(str(e), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
