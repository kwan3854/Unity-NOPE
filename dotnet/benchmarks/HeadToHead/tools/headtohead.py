#!/usr/bin/env python3
"""The head-to-head suite of #86: NOPE and CSharpFunctionalExtensions (CFE) on the same flows, with the hand-written code
of each flow as the floor, measured by the regression suite's harness and host (../../Regression, #97).

  headtohead.py run --framework net8.0 --out DIR [--passes 3] [--quick] [--no-build] [--skip-isolated]
      Builds the host and runs every process in a fixed order: inspect and probe (each variant), verify (each variant,
      dynamic PGO off as in the regression suite), mixed (passes x scenario orders x variant orders, a process per
      variant), isolated (BenchmarkDotNet, an invocation per family and variant, the variants alternating which goes
      first: ABBA; a process per case). A failure stops the run, except in isolated mode, which is recorded and
      reported.
  headtohead.py report DIR [--tables FILE] [--markdown FILE] [--summary FILE]
      Checks the run and computes its tables. Exit 1 when the run cannot be published: a measured assembly compiled
      without optimization or without a DebuggableAttribute, a manifest that differs from the pins (CFE's version, its
      DLL's hash, its package's content hash, the processes' shared binaries), a catalogue that differs from
      catalogue.json, a checksum that differs within a family or between modes, an allocation count that differs
      between its two counts, a mixed or isolated process missing from the plan.
  headtohead.py compare A B [--out FILE]
      Whether run B reproduces the ratios run A publishes: published again, on the same side of 1 and within 10%;
      else not reproduced, saying whether run B withheld it, put it on the other side of 1 or moved it further.
  headtohead.py publish RUN1 RUN2 [--also TABLES ...]
      Copies the tables of two full CI runs of one series (a CoreCLR framework, or a Unity player series: #86 phase 3)
      into docs/benchmarks/head-to-head/ (RUN1 is published, RUN2 is the reproduction) and regenerates the page. --also
      takes the tables of every other run dispatched on the commit: the pair must be the first two runs of the first
      CPU model to reach two, in dispatch order, and the page lists every run with its CPU model and what the others
      say where they put a published comparison on the other side of 1. A run that cannot be published is listed with
      the reason.
  headtohead.py sizes-publish RUN1 RUN2 [--also TABLES ...]
      Puts the code sizes of two size runs (sizes-report --tables) on the page (#86 phase 3): run 1 and run 2 are the
      first two size runs without problems dispatched on the commit, and every size run without problems must have
      built the same bytes. The players' and the sizes' other commands are in the README ("Players", "Code size").
  headtohead.py reproduce [--frameworks [FW ...]] [--unity EDITOR [--unity-version V]] [--passes 3] [--out DIR]
                          [--quick]
      The whole table on this machine in one command: validates prerequisites up front (passes, dotnet SDK and
      requested runtimes, and with --unity the OS, X display on Linux, native size tool, executable Editor and
      Unity >= 6), then runs run and report for each CoreCLR framework, and with --unity a locked CFE restore,
      local for each player configuration that Editor builds and sizes-local, into DIR/reproduce/<UTC start>/.
      reproduce.md states Status: complete, partial or refused, lists skipped series, unmeasured or not-built rows
      and refused problems, flags uncommitted changes, and compares each clean timed series with run 1 of the page.
      Exits 1 when any report finds problems or any series leaves rows unmeasured (such as a failed isolated mode);
      an intentional subset (--frameworks or no --unity) prints Status: partial and exits 0 when requested steps pass.
  headtohead.py page [--check]
      Regenerates docs/benchmarks/head-to-head.md and head-to-head/samples.csv from the committed tables; --check
      fails when the committed files differ from what the tables give.
  headtohead.py cfe-latest
      The newest CFE version on NuGet against the pin (catalogue.json and Directory.Packages.props). Exit 0: the pin
      is NuGet's newest stable version; 1: it is not; 2: NuGet could not be read (unknown, never a pass). The release
      tooling runs it on every release PR (release.py cfe-check, #213).
  headtohead.py cfe-pin
      Writes the pinned package's hashes into catalogue.json from the NuGet cache, after a locked restore (README).

Publication rules (README, "What the page publishes"). A row's time in a mode is the median of its processes' medians
(mixed: each process's median over its rounds; isolated: each BenchmarkDotNet launch's median), its minimum the
smallest time any process saw, and its spread the larger of the distance from the median to the minimum and half the
range of the processes' medians, both relative to the median (positioning.md 8.3, rule 4, and the processes). A row
is marked, and no ratio of it is published, when its median is more than 1.25 times its minimum or half the range of
its processes' medians is more than 25% of its median ("wide"), or, in mixed mode, when the medians of the two
scenario orders differ by more than 25% ("orders"); a row that is both says both ("marks"). How far a ratio is from 1
is the same for a ratio and its inverse (0.8 and 1.25 are both 25% away). A ratio is published only when it is further
from 1 than the larger spread of its two rows; else it reads "within spread". NOPE's time over CFE's, which compares two
processes, is published only when the hand-written twins that both processes run (the twins of the two task types
compared, NOPE's process over CFE's) agree within their spread, and when it is further from 1 than that spread plus the
twins' own distance from 1; else it reads "not comparable (processes disagree)", "marked (twin)" or "within spread and
twins", with the raw ratio and the twins. A ratio of the page is published only when the reproduction publishes it too,
on the same side of 1 and within 10%. Standard library only; reuses regression.py's helpers unchanged.
"""
import argparse
import calendar
import collections
import contextlib
import csv
import functools
import glob
import hashlib
import http.server
import io
import json
import os
import plistlib
import re
import shlex
import shutil
import statistics
import struct
import subprocess
import sys
import threading
import time
import http.client
import urllib.parse
import urllib.request

TOOLS = os.path.dirname(os.path.abspath(__file__))
SUITE = os.path.dirname(TOOLS)
sys.path.insert(0, os.path.join(os.path.dirname(SUITE), "Regression", "tools"))
import regression as R  # noqa: E402
import players as P  # noqa: E402
sys.path.insert(0, os.path.join(R.REPO, ".github", "scripts"))
import cs_source  # noqa: E402  (the C# lexer of the source gates: the size projects' linker roots, #224)

DOTNET = R.DOTNET
REPO = R.REPO
HOST_PROJECT = os.path.join(SUITE, "Host", "NOPE.HeadToHead.csproj")
CATALOGUE_JSON = os.path.join(SUITE, "catalogue.json")
PACKAGES_PROPS = os.path.join(SUITE, "Directory.Packages.props")
CFE_LOCK = os.path.join(SUITE, "Variants", "H2HCfe", "packages.lock.json")
NOT_MEASURED = os.path.join(SUITE, "not-measured.md")
PACKAGE_JSON = os.path.join(REPO, "Packages", "Unity-NOPE", "package.json")
PAGE = os.path.join(REPO, "docs", "benchmarks", "head-to-head.md")
DATA = os.path.join(REPO, "docs", "benchmarks", "head-to-head")
SAMPLES_CSV = "samples.csv"

ROLES = ("nope", "cfe")
SCENARIO_ORDERS = R.SCENARIO_ORDERS
VARIANT_ORDERS = ("nope-first", "cfe-first")
FRAMEWORKS = R.FRAMEWORKS
MODES = ("inspect", "probe", "verify", "mixed", "isolated")
TIMED = ("mixed", "isolated")
CALIBRATION = R.MIXED_CALIBRATION
LIBRARIES = ("hand", "nope", "cfe")
BACKENDS = ("sync", "unitask", "task", "valuetask", "awaitable")
# The defines a row of catalogue.json may need ("define"), and whether the CoreCLR host builds them. H2H_CFE_VALUETASK:
# CFE's ValueTask API, which its net8.0 asset (the CoreCLR host's) has and its netstandard2.0 asset (the players') has
# not. H2H_AWAITABLE: Unity's Awaitable, in the players only (players-setup evaluates the variants with H2HPlayer=true,
# Variants/HeadToHead.targets; #86 phase 2b).
ROW_DEFINES = {"H2H_CFE_VALUETASK": True, "H2H_AWAITABLE": False}
CORECLR_DEFINES = frozenset(d for d, built in ROW_DEFINES.items() if built)
LAMBDAS = ("capturing", "static")
# The CFE asset the CoreCLR host loads: the variants are built for net8.0 (Variants/HeadToHead.targets).
CFE_ASSET = {"net8.0": "net8.0", "net9.0": "net8.0"}
# The assemblies whose code every process measures, besides the variant itself (inspect, HeadToHeadProgram.cs).
SHARED_ASSEMBLIES = ("NOPE.Regression.Harness", "NOPE.HeadToHead", "UniTask")
CFE_ASSEMBLY = "CSharpFunctionalExtensions"
EXIT_REFUSED = 3

WIDE = 1.25
SPREAD_LIMIT = 0.25
ORDER_SPLIT = 0.25
REPRODUCE = 0.10
UNITY7 = "7000.0.0a23"
# The timed players and the code sizes on a macOS arm64 workstation come after 1.7.0, in their own issue; until
# they are published, the page says they are pending.
WORKSTATION_ISSUE = 221
# The timed players #221 publishes from the workstation: (Unity 7 or not, configuration, its name on the page).
WORKSTATION_PLAYERS = ((True, "unity7-coreclr", "CoreCLR"), (True, "il2cpp-release", "IL2CPP"),
                       (False, "mono", "Mono"), (False, "il2cpp-release", "IL2CPP"))
WITHIN = "within spread"
WITHIN_TWINS = "within spread and twins"
DISAGREE = "not comparable (processes disagree)"
MARKED = "marked"
PUBLISHED = "published"
# A published ratio's reproduction (run 2 against run 1).
REPRODUCED = "reproduced"
MOVED = "moved"
SIDE = "side"
WITHHELD = "withheld"
# A player ratio withheld whatever its statistics say, until a later run explains the rows (players' HELD_FAMILIES).
HELD = "withheld until explained"
NOT_REPRODUCED = {MOVED: "moved more than 10%", SIDE: "on the other side of 1", WITHHELD: "withheld in run 2"}
TASK_TYPES = {"sync": "", "unitask": "UniTask", "task": "Task", "valuetask": "ValueTask", "awaitable": "Awaitable"}
RUN1, RUN2, UNUSED = "run1", "run2", "not used"  # the roles of the runs dispatched on a published commit

GateError = R.GateError
load = R.load
dump = R.dump
is_text = R.is_text
is_number = R.is_number
is_int = R.is_int


# ---------------------------------------------------------------------------------------------------- catalogue.json

def load_catalogue(path=CATALOGUE_JSON):
    cfg = load(path, "catalogue.json")
    problems = catalogue_shape(cfg)
    if problems:
        raise GateError("catalogue.json: " + "; ".join(problems))
    return cfg


def catalogue_shape(cfg):
    """What is wrong with catalogue.json's shape ([] when nothing)."""
    out = []
    if not isinstance(cfg, dict) or cfg.get("schema") != 1:
        return ["must be an object with schema 1"]
    if not (is_int(cfg.get("ops")) and cfg["ops"] > 0):
        out.append("'ops' must be a positive integer")
    variants = cfg.get("variants")
    if not (isinstance(variants, dict) and sorted(variants) == sorted(ROLES)
            and all(isinstance(v, str) and re.fullmatch(r"[A-Za-z0-9_]+", v) for v in variants.values())):
        out.append("'variants' must name the nope and cfe variants (letters, digits, _)")
    cfe = cfg.get("cfe")
    if not (isinstance(cfe, dict) and all(is_text(cfe.get(k)) for k in
                                          ("package", "version", "author", "license", "url", "content_hash"))
            and isinstance(cfe.get("dll_sha256"), dict)
            and all(re.fullmatch(r"[0-9a-f]{64}", str(v)) for v in cfe["dll_sha256"].values())):
        out.append("'cfe' must pin the package (package, version, author, license, url, content_hash, dll_sha256)")
    families = cfg.get("families")
    if not (isinstance(families, list) and families):
        return out + ["'families' must list the families"]
    seen = set()
    for f in families:
        if not (isinstance(f, dict) and is_text(f.get("id")) and f.get("kind") in ("sync", "async")
                and is_text(f.get("title")) and is_text(f.get("flow")) and isinstance(f.get("rows"), list) and f["rows"]):
            out.append("a family must have id, kind (sync or async), title, flow and rows: {!r}".format(
                f.get("id") if isinstance(f, dict) else f))
            continue
        outcomes = f.get("outcomes")
        if not (isinstance(outcomes, dict) and outcomes
                and all(is_text(k) and is_int(v) and v > 0 for k, v in outcomes.items())
                and (not is_int(cfg.get("ops")) or sum(outcomes.values()) == cfg["ops"])):
            out.append("{}: 'outcomes' must count the family's results by name, {} in all".format(f["id"], cfg.get("ops")))
        if "note" in f and not is_text(f["note"]):
            out.append("{}: a 'note' is text".format(f["id"]))
        hands, hand_defines = {}, {}
        for r in f["rows"]:
            where = "{} {}".format(f["id"], r.get("id") if isinstance(r, dict) else r)
            if not (isinstance(r, dict) and is_text(r.get("id")) and r.get("library") in LIBRARIES
                    and r.get("backend") in BACKENDS and is_text(r.get("label"))
                    and isinstance(r.get("variants"), list) and r["variants"]
                    and all(v in ROLES for v in r["variants"])):
                out.append(where + ": a row has id, library, backend, label and variants")
                continue
            if not r["id"].startswith(f["id"] + "."):
                out.append(where + ": a row's id starts with its family's")
            if r["id"] in seen:
                out.append(where + ": the id appears twice")
            seen.add(r["id"])
            if "define" in r and r["define"] not in ROW_DEFINES:
                out.append(where + ": a row's define is one of " + ", ".join(sorted(ROW_DEFINES)))
            if (f["kind"] == "sync") != (r["backend"] == "sync"):
                out.append(where + ": a sync family's rows are sync, an async family's are not")
            if r["library"] == "hand":
                if r.get("lambdas") is not None or sorted(r["variants"]) != sorted(ROLES):
                    out.append(where + ": a hand-written twin has no lambdas and runs in both variants")
                if r["backend"] in hands:
                    out.append(where + ": two hand-written twins of one task type")
                hands[r["backend"]] = r["id"]
                hand_defines[r["backend"]] = r.get("define")
            elif r.get("lambdas") not in LAMBDAS or r["variants"] != [r["library"]]:
                out.append(where + ": a library row has capturing or static lambdas and runs in its library's variant")
        for r in f["rows"]:
            if isinstance(r, dict) and r.get("library") in ("nope", "cfe") and r.get("backend") not in hands:
                out.append("{} {}: no hand-written twin of its task type".format(f["id"], r.get("id")))
            elif (isinstance(r, dict) and r.get("library") in ("nope", "cfe")
                  and hand_defines[r["backend"]] not in (None, r.get("define"))):
                out.append("{} {}: its hand-written twin needs {}, so the row needs it too".format(
                    f["id"], r.get("id"), hand_defines[r["backend"]]))
    return out


def built_catalogue(cfg, defines):
    """catalogue.json as one build compiles it: a row that needs a define (ROW_DEFINES) is left out unless the build's
    variants were compiled with it."""
    out = dict(cfg)
    out["families"] = [dict(f, rows=[r for r in f["rows"] if r.get("define") is None or r["define"] in defines])
                       for f in cfg["families"]]
    return out


def coreclr_catalogue(cfg):
    """catalogue.json as the CoreCLR host builds it: CFE's ValueTask rows (its net8.0 asset), not the players' rows on
    Awaitable."""
    return built_catalogue(cfg, CORECLR_DEFINES)


def expected_ids(cfg, role):
    """The ids the role's variant registers, in catalogue order, of a built catalogue (built_catalogue)."""
    return [r["id"] for f in cfg["families"] for r in f["rows"] if role in r["variants"]]


def family_of(cfg):
    return {r["id"]: f for f in cfg["families"] for r in f["rows"]}


def row_of(cfg):
    return {r["id"]: r for f in cfg["families"] for r in f["rows"]}


def hand_of(family, row):
    """The hand-written twin of a library row: its family's twin of the same task type."""
    return next(r["id"] for r in family["rows"] if r["library"] == "hand" and r["backend"] == row["backend"])


def comparisons(family):
    """NOPE's rows against CFE's of the same lambda style, with the hand-written twins that control the two processes:
    the twins of both task types compared (sync: the one twin; async: NOPE's UniTask and CFE's Task or ValueTask)."""
    out = []
    for n in (r for r in family["rows"] if r["library"] == "nope"):
        for c in (r for r in family["rows"] if r["library"] == "cfe" and r["lambdas"] == n["lambdas"]):
            controls = list(dict.fromkeys([hand_of(family, n), hand_of(family, c)]))
            out.append({"nope": n["id"], "cfe": c["id"], "controls": controls})
    return out


def props_cfe_version(path=PACKAGES_PROPS):
    with open(path, encoding="utf-8") as fh:
        m = re.search(r"<CfeVersion>([^<]+)</CfeVersion>", fh.read())
    if not m:
        raise GateError("{}: no <CfeVersion>".format(os.path.relpath(path, REPO)))
    return m.group(1).strip()


def lock_package(name, path=CFE_LOCK):
    """{resolved, contentHash} of a direct dependency in a lock file; the same in every framework or GateError."""
    data = load(path, os.path.relpath(path, REPO))
    found = {}
    for fw, deps in (data.get("dependencies") or {}).items():
        if name in deps:
            found[fw] = (deps[name].get("resolved"), deps[name].get("contentHash"))
    if not found or len(set(found.values())) != 1:
        raise GateError("{}: {} must be resolved once, the same in every framework: {}".format(
            os.path.relpath(path, REPO), name, found or "missing"))
    resolved, content = next(iter(found.values()))
    return {"version": resolved, "content_hash": content}


# ---------------------------------------------------------------------------------------------------- run

def mixed_plan(passes):
    """The mixed processes in the documented order: (pass, scenario order, variant order, role)."""
    for p in range(1, passes + 1):
        for order in SCENARIO_ORDERS:
            for vorder in VARIANT_ORDERS:
                for role in (ROLES if vorder == "nope-first" else tuple(reversed(ROLES))):
                    yield p, order, vorder, role


def mixed_name(p, order, vorder, role):
    return "mixed-{}-{}-p{}-{}.json".format(order, vorder, p, role)


def isolated_plan(cfg):
    """The isolated invocations in the documented order: (family, role). One BenchmarkDotNet invocation per family and
    variant, the variants alternating which goes first (nope then cfe for the 1st family, cfe then nope for the 2nd:
    ABBA), so that a family's two processes run a minute apart at most and a drift of the machine during the run does
    not always favour one library."""
    for k, f in enumerate(cfg["families"]):
        for role in (ROLES if k % 2 == 0 else tuple(reversed(ROLES))):
            yield f["id"], role


def isolated_name(family, role):
    return "isolated-{}-{}.json".format(family, role)


def isolated_ids(cfg, family, role):
    f = next(f for f in cfg["families"] if f["id"] == family)
    return [r["id"] for r in f["rows"] if role in r["variants"]]


def load_average():
    """The machine's 1-, 5- and 15-minute load averages, as a CoreCLR run records them; None where the system has
    none."""
    try:
        return [round(x, 2) for x in os.getloadavg()]
    except (AttributeError, OSError):
        return None


def run(args):
    if args.passes < 1:
        raise GateError("--passes must be at least 1")
    cfg = coreclr_catalogue(load_catalogue())
    out = os.path.abspath(args.out)
    os.makedirs(out, exist_ok=True)
    for old in glob.glob(os.path.join(out, "*.json")):
        os.remove(old)
    log = os.path.join(out, "run.log")
    open(log, "w", encoding="utf-8").close()
    with open(PACKAGE_JSON, encoding="utf-8") as fh:
        nope_version = json.load(fh)["version"]
    env = {
        "schema": 1,
        "suite": "head-to-head",
        "framework": args.framework,
        "passes": args.passes,
        "quick": args.quick,
        "event": os.environ.get("GITHUB_EVENT_NAME") or "local",
        "date": time.strftime("%Y-%m-%d", time.gmtime()),
        "modes": {m: "pending" for m in MODES},
        "machine": R.machine(),
        "load_average": {"start": load_average()},
        "commit": R.git("rev-parse", "HEAD"),
        "describe": R.git("log", "-1", "--format=%h %s"),
        "head": os.environ.get("H2H_HEAD_SHA") or None,
        "changes": R.git("status", "--porcelain", "--", R.RUNTIME_PATH, os.path.relpath(SUITE, REPO)) != "",
        "nope_version": nope_version,
        "cfe": dict(lock_package(cfg["cfe"]["package"]), pinned=props_cfe_version()),
        "unitask": lock_package("UniTask"),
        "durations_s": {},
        "github": {k: os.environ.get(v) for k, v in (("server_url", "GITHUB_SERVER_URL"), ("repository", "GITHUB_REPOSITORY"),
                                                       ("run_id", "GITHUB_RUN_ID"), ("run_attempt", "GITHUB_RUN_ATTEMPT"),
                                                       ("sha", "GITHUB_SHA"), ("ref", "GITHUB_REF"))},
    }
    if args.skip_isolated:
        env["modes"]["isolated"] = "skipped"
    durations = env["durations_s"]

    def save():
        with open(os.path.join(out, "environment.json"), "w", encoding="utf-8") as fh:
            dump(env, fh)

    def phase(mode, work):
        try:
            seconds = work()
        except GateError:
            env["modes"][mode] = "failed"
            save()
            raise
        env["modes"][mode] = "done"
        durations[mode] = round(seconds, 1)
        save()

    save()
    if not args.no_build:
        durations["build"] = round(R.run_process(["dotnet", "build", HOST_PROJECT, "-c", "Release", "-f", args.framework,
                                                  "--nologo", "-v", "q"], log), 1)
    host = ["dotnet", os.path.join(SUITE, "Host", "bin", "Release", args.framework, "NOPE.HeadToHead.dll")]
    variants = cfg["variants"]
    quick = ["--quick"] if args.quick else []
    verify_env, timing_env = R.process_env(R.VERIFY_PGO), R.process_env()

    def each(command, environment=None):
        return lambda: sum(R.run_process(host + [command, "--variant", variants[role], "--role", role,
                                                 "--out", os.path.join(out, "{}-{}.json".format(command, role))], log,
                                         env=environment)
                           for role in ROLES)

    def mixed():
        return sum(R.run_process(host + ["mixed", "--variant", variants[role], "--role", role, "--order", order,
                                         "--variant-order", vorder, "--pass", str(p),
                                         "--out", os.path.join(out, mixed_name(p, order, vorder, role))] + quick,
                                 log, env=timing_env)
                   for p, order, vorder, role in mixed_plan(args.passes))

    phase("inspect", each("inspect", timing_env))
    phase("probe", each("probe", timing_env))
    phase("verify", each("verify", verify_env))
    phase("mixed", mixed)
    if not args.skip_isolated:
        # One invocation per family and variant, in ABBA order (isolated_plan): the host takes its catalogue from the
        # first --case (IsolatedCommand.cs), and the two variants' ids differ. Each case runs in processes of its own.
        try:
            durations["isolated"] = round(sum(R.run_process(
                host + ["isolated", "--case", "{}={}".format(role, variants[role]),
                        "--scenarios", ",".join(isolated_ids(cfg, family, role)),
                        "--out", os.path.join(out, isolated_name(family, role)),
                        "--artifacts", os.path.join(out, "bdn-{}-{}".format(family, role))] + quick,
                log, timeout=R.ISOLATED_TIMEOUT_S, env=timing_env) for family, role in isolated_plan(cfg)), 1)
            env["modes"]["isolated"] = "done"
        except GateError as e:
            env["modes"]["isolated"] = "failed"
            env["isolated_error"] = R.isolated_failure(e)
            print("::warning title=Head-to-head::isolated mode failed ({}); the report publishes mixed mode and says "
                  "so".format(env["isolated_error"]))
    env["load_average"]["end"] = load_average()
    save()
    print("durations (s): " + ", ".join("{} {:.0f}".format(k, v) for k, v in durations.items()))
    return 0


# ---------------------------------------------------------------------------------------------------- reading a run

def read_environment(run_dir):
    path = os.path.join(run_dir, "environment.json")
    if not os.path.exists(path):
        raise GateError("the run in {} did not get far enough to be judged: no environment.json (see its run.log)"
                        .format(run_dir))
    env = load(path)
    checks = (
        ("schema", lambda v: v == 1, "1"),
        ("suite", lambda v: v == "head-to-head", "head-to-head"),
        ("framework", lambda v: v in FRAMEWORKS, "net8.0 or net9.0"),
        ("passes", lambda v: is_int(v) and v >= 1, "a number of passes"),
        ("quick", lambda v: isinstance(v, bool), "true or false"),
        ("modes", lambda v: isinstance(v, dict) and set(v) == set(MODES)
         and all(s in R.MODE_STATES for s in v.values()), "each mode pending, done, failed or skipped"),
        ("machine", lambda v: isinstance(v, dict) and is_text(v.get("cpu")) and is_text(v.get("host")),
         "the machine (cpu, host)"),
        ("commit", is_text, "a commit"),
        ("date", is_text, "a date"),
        ("nope_version", is_text, "NOPE's package version"),
        ("cfe", lambda v: isinstance(v, dict) and all(is_text(v.get(k)) for k in ("version", "content_hash", "pinned")),
         "CFE's version and content hash in the lock file, and the pin"),
        ("unitask", lambda v: isinstance(v, dict) and is_text(v.get("version")), "UniTask's version in the lock file"),
    )
    if not isinstance(env, dict):
        raise GateError("environment.json must be an object")
    for key, test, what in checks:
        if key not in env or not test(env[key]):
            raise GateError("environment.json: '{}' must be {}, not {!r}: the run was not written by this script's run "
                            "command".format(key, what, env.get(key)))
    for mode in ("inspect", "probe", "verify", "mixed"):
        if env["modes"][mode] != "done":
            raise GateError("{} mode did not finish ({}): the run cannot be published (see run.log)".format(
                mode, env["modes"][mode]))
    return env


def read_file(run_dir, name, mode):
    if not os.path.exists(os.path.join(run_dir, name)):
        raise GateError("{} is missing, although environment.json says {} mode finished".format(name, mode))
    data = load(os.path.join(run_dir, name))
    if not isinstance(data, dict) or data.get("mode") != mode:
        raise GateError("{}: not a result file of {} mode".format(name, mode))
    return data


def read_inspect(run_dir, role):
    name = "inspect-{}.json".format(role)
    data = read_file(run_dir, name, "inspect")
    rows = data.get("assemblies")
    if not (isinstance(rows, list) and rows and all(
            isinstance(a, dict) and is_text(a.get("name")) and isinstance(a.get("sha256"), str)
            and isinstance(a.get("debuggable"), str) and isinstance(a.get("optimized"), bool)
            and isinstance(a.get("informational_version"), str) for a in rows)):
        raise GateError("{}: 'assemblies' must describe each measured assembly (name, versions, sha256, debuggable, "
                        "optimized)".format(name))
    if not isinstance(data.get("refusals"), list):
        raise GateError("{}: 'refusals' must be a list".format(name))
    return data


def read_probe(run_dir, role):
    name = "probe-{}.json".format(role)
    data = read_file(run_dir, name, "probe")
    for k, row in enumerate(data.get("rows") or []):
        R.check_row(row, (("id", is_text, "a probe id"), ("source", is_text, "text"), ("code", is_text, "text"),
                          ("off_main", lambda v: is_int(v) and v >= 0, "a count"),
                          ("trials", lambda v: is_int(v) and v > 0, "a positive count")), R.where_row(name, k, row))
        if row["off_main"] > row["trials"]:
            raise GateError("{}: more continuations off the main thread than trials".format(R.where_row(name, k, row)))
    if not data.get("rows"):
        raise GateError("{}: no probe rows".format(name))
    return data


def read_mixed(run_dir, env, verify):
    files, names = [], set()
    for p, order, vorder, role in mixed_plan(env["passes"]):
        name = mixed_name(p, order, vorder, role)
        names.add(name)
        if not os.path.exists(os.path.join(run_dir, name)):
            raise GateError("{} is missing: environment.json says {} pass(es), so mixed mode ran {} processes".format(
                name, env["passes"], 8 * env["passes"]))
        m = R.read_result(run_dir, name, "mixed")
        for key, want in (("role", role), ("order", order), ("variant_order", vorder), ("pass", p),
                          ("variant", verify[role]["variant"]), ("source", verify[role]["source"])):
            if m.get(key) != want:
                raise GateError("{}: '{}' is {!r}, but this process of the plan is {!r}".format(name, key, m.get(key), want))
        for k, row in enumerate(m["rows"]):
            R.check_row(row, R.MIXED_ROW + (("min_ns", lambda v: is_number(v) and v > 0, R.TIME),),
                        R.where_row(name, k, row))
        files.append(m)
    stray = sorted({os.path.basename(p) for p in glob.glob(os.path.join(run_dir, "mixed-*.json"))} - names)
    if stray:
        raise GateError("{}: not a process of the documented plan for {} pass(es)".format(", ".join(stray), env["passes"]))
    return files


ISOLATED_ROW = (
    ("id", is_text, "a scenario id"),
    ("role", lambda v: v in ROLES, "nope or cfe"),
    ("variant", is_text, "a variant name"),
    ("median_ns", lambda v: is_number(v) and v > 0, R.TIME),
    ("min_ns", lambda v: is_number(v) and v > 0, R.TIME),
    ("launch_medians_ns", lambda v: isinstance(v, list) and v and all(is_number(x) and x > 0 for x in v),
     "a list of the launches' times in ns (finite numbers above 0)"),
)


def read_isolated(run_dir, env, verify, cfg):
    """{role: rows by id}, warnings, {file name: its data}. Isolated mode is published when it finished; when it failed
    the page says so."""
    state = env["modes"]["isolated"]
    if state == "skipped":
        return None, ["isolated mode was skipped: the tables have mixed mode only"], None
    if state == "failed":
        return None, ["isolated mode failed ({}): the tables have mixed mode only".format(
            env.get("isolated_error") or "see run.log")], None
    if state != "done":
        raise GateError("isolated mode did not finish ({})".format(state))
    out, files = {role: {} for role in ROLES}, {}
    for family, role in isolated_plan(cfg):
        name = isolated_name(family, role)
        if not os.path.exists(os.path.join(run_dir, name)):
            raise GateError("{} is missing: isolated mode runs one invocation per family and variant".format(name))
        data = R.read_result(run_dir, name, "isolated")
        files[name] = data
        rows = out[role]
        for k, row in enumerate(data["rows"]):
            where = R.where_row(name, k, row)
            R.check_row(row, ISOLATED_ROW, where)
            if row["role"] != role or row["variant"] != verify[role]["variant"]:
                raise GateError("{}: ran {} as {}, but this file is the {} variant's ({})".format(
                    where, row["variant"], row["role"], role, verify[role]["variant"]))
            if row["id"] in rows:
                raise GateError("{}: {} appears twice".format(where, row["id"]))
            rows[row["id"]] = row
        # run() asks for catalogue.json's rows of the family; the variant runs those it registers. A variant whose
        # catalogue differs from catalogue.json is catalogue_problems' to report, not this file's.
        registered = {r["id"] for r in verify[role]["rows"]}
        wanted = sorted(i for i in isolated_ids(cfg, family, role) if i in registered)
        ran = sorted(r["id"] for r in data["rows"])
        if ran != wanted:
            raise GateError("{}: ran {}, but the {} variant's rows of {} are {}".format(name, ran, role, family, wanted))
    stray = sorted({os.path.basename(p) for p in glob.glob(os.path.join(run_dir, "isolated-*.json"))} - set(files))
    if stray:
        raise GateError("{}: not an invocation of the documented isolated plan".format(", ".join(stray)))
    return out, [], files


# ---------------------------------------------------------------------------------------------------- checks

def inspect_problems(cfg, env, inspect):
    """The manifest: what each process measured, against the pins. [] when it holds."""
    out = []
    expected = {"nope": [cfg["variants"]["nope"]], "cfe": [cfg["variants"]["cfe"]]}
    pin = cfg["cfe"]
    asset = CFE_ASSET[env["framework"]]
    shared = {}
    for role in ROLES:
        data = inspect[role]
        name = "inspect-{}.json".format(role)
        for r in data["refusals"]:
            out.append("{}: the process refused to report: {}".format(name, r))
        if data.get("variant") != cfg["variants"][role]:
            out.append("{}: ran the variant {!r}, but catalogue.json's {} variant is {!r}".format(
                name, data.get("variant"), role, cfg["variants"][role]))
        by_name = {a["name"]: a for a in data["assemblies"]}
        want = ["NOPE.Regression." + v for v in expected[role]] + list(SHARED_ASSEMBLIES) + (
            [CFE_ASSEMBLY] if role == "cfe" else [])
        if sorted(by_name) != sorted(want):
            out.append("{}: measured {}, but the {} process measures {}".format(
                name, ", ".join(sorted(by_name)), role, ", ".join(sorted(want))))
        for a in data["assemblies"]:
            if not a["debuggable"]:
                out.append("{}: {} carries no DebuggableAttribute, so whether it was optimized cannot be seen".format(
                    name, a["name"]))
            elif not a["optimized"]:
                out.append("{}: {} was compiled without optimization (DebuggableAttribute: {})".format(
                    name, a["name"], a["debuggable"]))
            if not re.fullmatch(r"[0-9a-f]{64}", a["sha256"]):
                out.append("{}: {} has no SHA-256 of its file".format(name, a["name"]))
        for n in SHARED_ASSEMBLIES:
            if n in by_name:
                shared.setdefault(n, {})[role] = by_name[n]["sha256"]
        if data.get("expected_cfe_version") != pin["version"]:
            out.append("{}: the host was built for CFE {!r}, but catalogue.json pins {}".format(
                name, data.get("expected_cfe_version"), pin["version"]))
        if "UniTask" in by_name and by_name["UniTask"]["informational_version"].split("+")[0] != env["unitask"]["version"]:
            out.append("{}: UniTask {} was loaded, but the lock file resolves {}".format(
                name, by_name["UniTask"]["informational_version"], env["unitask"]["version"]))
        cfe = by_name.get(CFE_ASSEMBLY)
        if cfe is not None:
            version = cfe["informational_version"].split("+")[0]
            if version != pin["version"]:
                out.append("{}: CFE {} was loaded, but catalogue.json pins {}".format(name, version, pin["version"]))
            if cfe["sha256"] != pin["dll_sha256"].get(asset):
                out.append("{}: the loaded {} ({} asset) has SHA-256 {}, but catalogue.json pins {}".format(
                    name, cfe["file"] if "file" in cfe else CFE_ASSEMBLY, asset, cfe["sha256"],
                    pin["dll_sha256"].get(asset)))
    for n, hashes in shared.items():
        if len(set(hashes.values())) != 1:
            out.append("{} differs between the two processes ({}): both must run the same build".format(
                n, ", ".join("{} {}".format(r, h[:12]) for r, h in sorted(hashes.items()))))
    if env["cfe"]["version"] != pin["version"] or env["cfe"]["pinned"] != pin["version"]:
        out.append("the lock file resolves CFE {} and Directory.Packages.props pins {}, but catalogue.json pins {}".format(
            env["cfe"]["version"], env["cfe"]["pinned"], pin["version"]))
    if env["cfe"]["content_hash"] != pin["content_hash"]:
        out.append("the lock file's content hash of CFE {} is {}, but catalogue.json pins {}".format(
            env["cfe"]["version"], env["cfe"]["content_hash"], pin["content_hash"]))
    return out


def catalogue_problems(cfg, verify):
    out = []
    for role in ROLES:
        want = expected_ids(cfg, role)
        got = verify[role].get("catalogue")
        if got != want:
            missing = [i for i in want if i not in got]
            extra = [i for i in got if i not in want]
            out.append("the {} variant registers {}, but catalogue.json lists {} for it{}{}".format(
                role, len(got), len(want), "; missing " + ", ".join(missing) if missing else "",
                "; not in catalogue.json " + ", ".join(extra) if extra else "") if missing or extra else
                "the {} variant registers catalogue.json's rows in another order".format(role))
        ran = [r["id"] for r in verify[role]["rows"]]
        if ran != got:
            out.append("verify-{}.json ran {}, not the variant's whole catalogue".format(role, ", ".join(ran)))
    return out


def runtime_problems(verify, mixed, isolated_files):
    out = []
    for role in ROLES:
        setting = verify[role]["runtime"].get("tiered_pgo")
        if setting != R.VERIFY_PGO:
            out.append("verify-{}.json ran with tiered_pgo {}: verify measures with DOTNET_TieredPGO={}".format(
                role, json.dumps(setting), R.VERIFY_PGO))
    for m in mixed:
        if not (isinstance(m.get("runtime"), dict) and m["runtime"].get("tiered_pgo") == "default"):
            out.append("a mixed process of the {} variant ran with tiered_pgo {}: the timing modes run the default".format(
                m["role"], json.dumps((m.get("runtime") or {}).get("tiered_pgo"))))
            break
    for name, data in sorted((isolated_files or {}).items()):
        if not (isinstance(data.get("runtime"), dict) and data["runtime"].get("tiered_pgo") == "default"):
            out.append("{} ran with tiered_pgo {}: the timing modes run the default".format(
                name, json.dumps((data.get("runtime") or {}).get("tiered_pgo"))))
    for name, data in sorted((isolated_files or {}).items()):
        if (data.get("runtime") or {}).get("description") != verify["nope"]["runtime"].get("description"):
            out.append("{} ran on {}, the verify processes on {}".format(
                name, (data.get("runtime") or {}).get("description"), verify["nope"]["runtime"].get("description")))
            break
    descriptions = {v["runtime"].get("description") for v in verify.values()}
    if len(descriptions) != 1:
        out.append("the two variants ran on different runtimes: {}".format(", ".join(sorted(map(str, descriptions)))))
    return out


def checksum_problems(cfg, verify, mixed):
    """Every row of a family computes its family's checksum, in both processes and every mode."""
    out = []
    fam = family_of(cfg)
    first = {}
    for role in ROLES:
        for row in verify[role]["rows"]:
            if not row["checksum_stable"]:
                out.append("verify-{}.json: {} returned another checksum on its second call".format(role, row["id"]))
            if row["id"] not in fam:
                continue  # catalogue_problems reports it
            f = fam[row["id"]]["id"]
            if f not in first:
                first[f] = (row["checksum"], role, row["id"])
            elif row["checksum"] != first[f][0]:
                out.append("{} ({}) computes {}, but {} ({}) computes {}: every row of {} must compute the same".format(
                    row["id"], role, row["checksum"], first[f][2], first[f][1], first[f][0], f))
    by = {role: {r["id"]: r["checksum"] for r in verify[role]["rows"]} for role in ROLES}
    for m in mixed:
        for row in m["rows"]:
            if row["id"] == CALIBRATION:
                continue
            if row["id"] not in by[m["role"]]:
                out.append("a mixed process of the {} variant ran {}, which its verify process did not".format(
                    m["role"], row["id"]))
            elif row["checksum"] != by[m["role"]][row["id"]]:
                out.append("{} ({}) computed {} in mixed mode (pass {}, {}, {}) and {} in verify mode".format(
                    row["id"], m["role"], row["checksum"], m["pass"], m["order"], m["variant_order"],
                    by[m["role"]][row["id"]]))
    for m in mixed:
        ids = sorted(r["id"] for r in m["rows"])
        want = sorted(list(by[m["role"]]) + [CALIBRATION])
        if ids != want:
            out.append("a mixed process of the {} variant (pass {}, {}, {}) ran {} rows, not its catalogue and the "
                       "calibration loop ({})".format(m["role"], m["pass"], m["order"], m["variant_order"], len(ids),
                                                      len(want)))
    return out


def alloc_problems(verify):
    """B/op is published only when both counts of a row agree (as regression.py requires)."""
    out = []
    for role in ROLES:
        for row in verify[role]["rows"]:
            if row["alloc_bytes"] != row["alloc_bytes_again"]:
                out.append("verify-{}.json: {} allocated {} bytes in {} calls, then {}: its B/op is not stable".format(
                    role, row["id"], row["alloc_bytes"], row["alloc_calls"], row["alloc_bytes_again"]))
    return out


# ---------------------------------------------------------------------------------------------------- statistics

def row_stats(samples, minimum, orders=None):
    """The published statistics of one row in one mode (see the module's docstring)."""
    median = statistics.median(samples)
    stats = {
        "median_ns": median,
        "min_ns": minimum,
        "spread": max(1 - minimum / median, (max(samples) - min(samples)) / (2 * median)),
        "samples_ns": list(samples),
        "mark": None,
    }
    marks = []
    if median > WIDE * minimum or (max(samples) - min(samples)) / (2 * median) > SPREAD_LIMIT:
        marks.append("wide")
    if orders:
        stats["orders_ns"] = orders
        lo, hi = min(orders.values()), max(orders.values())
        if hi > lo * (1 + ORDER_SPLIT):
            marks.append("orders")
    if marks:
        stats["mark"] = marks[0]
    if len(marks) > 1:
        # A row both wide and split by the scenario order says both (#205 review, n5); "mark" stays the first, as before.
        stats["marks"] = marks
    return stats


def mixed_stats(mixed, role, sid):
    samples, mins, by_order = [], [], {o: [] for o in SCENARIO_ORDERS}
    for m in mixed:
        if m["role"] != role:
            continue
        row = next(r for r in m["rows"] if r["id"] == sid)
        samples.append(row["median_ns"])
        mins.append(row["min_ns"])
        by_order[m["order"]].append(row["median_ns"])
    return row_stats(samples, min(mins), {o: statistics.median(v) for o, v in by_order.items() if v})


def isolated_stats(rows):
    return row_stats(rows["launch_medians_ns"], rows["min_ns"])


def deviation(r):
    """How far a ratio is from 1, the same for a ratio and its inverse: 0.8 and 1.25 are both 0.25 away."""
    return max(r, 1 / r) - 1


def ratio(a, b):
    """a's time over b's, with its status: marked, within spread or published, and the larger spread of the two."""
    if a is None or b is None:
        return None
    r = a["median_ns"] / b["median_ns"]
    spread = max(a["spread"], b["spread"])
    if a["mark"] or b["mark"]:
        status = MARKED
    elif deviation(r) <= spread:
        status = WITHIN
    else:
        status = PUBLISHED
    return {"ratio": r, "status": status, "spread": spread}


def versus(nope, cfe, twins):
    """NOPE's time over CFE's (two processes), controlled by the twins both processes ran: {control: (nope, cfe)}. A
    twin's ratio is NOPE's process over CFE's, as the comparison's. The comparison is published only when every twin
    agrees within its spread and the ratio is further from 1 than its rows' spread plus the twins' distance from 1:
    a bias of the processes that the twins show cannot make a ratio."""
    out = ratio(nope, cfe)
    if out is None:
        return None
    out["twins"] = {}
    for h, (tn, tc) in twins.items():
        t = ratio(tn, tc)
        out["twins"][h] = {"ratio": t["ratio"], "status": t["status"]}
    statuses = [t["status"] for t in out["twins"].values()]
    out["margin"] = out["spread"] + max(deviation(t["ratio"]) for t in out["twins"].values())
    if out["status"] == MARKED:
        return out
    if MARKED in statuses:
        # A marked twin is too unsteady to say whether the processes agree: the comparison is marked with it.
        out["status"], out["marked_by"] = MARKED, "twin"
    elif PUBLISHED in statuses:
        out["status"] = DISAGREE
    elif out["status"] == PUBLISHED and deviation(out["ratio"]) <= out["margin"]:
        out["status"] = WITHIN_TWINS
    return out


def analyse(run_dir, cfg):
    env = read_environment(run_dir)
    inspect = {role: read_inspect(run_dir, role) for role in ROLES}
    probes = {role: read_probe(run_dir, role) for role in ROLES}
    verify = {role: R.read_verify_file(run_dir, "verify-{}.json".format(role)) for role in ROLES}
    for role in ROLES:
        if verify[role].get("role") != role or verify[role]["variant"] != cfg["variants"][role]:
            raise GateError("verify-{}.json: ran {} as {}, but catalogue.json's {} variant is {}".format(
                role, verify[role]["variant"], verify[role].get("role"), role, cfg["variants"][role]))
    mixed = read_mixed(run_dir, env, verify)
    isolated, warnings, isolated_files = read_isolated(run_dir, env, verify, cfg)

    problems = (inspect_problems(cfg, env, inspect) + catalogue_problems(cfg, verify)
                + runtime_problems(verify, mixed, isolated_files) + checksum_problems(cfg, verify, mixed)
                + alloc_problems(verify))
    if env["quick"]:
        problems.append("the run used --quick settings, which are for trying the pipeline, not for numbers")
    if problems:
        return {"problems": problems, "warnings": warnings, "environment": env}

    verify_rows = {role: {r["id"]: r for r in verify[role]["rows"]} for role in ROLES}
    families = []
    for f in cfg["families"]:
        rows = []
        stats = {}
        for r in f["rows"]:
            row = {k: r[k] for k in ("id", "library", "backend", "lambdas", "label", "variants")}
            row["alloc_b_op"] = {role: verify_rows[role][r["id"]]["alloc_b_op"] for role in r["variants"]}
            row["alloc_stable"] = {role: verify_rows[role][r["id"]]["alloc_bytes"]
                                   == verify_rows[role][r["id"]]["alloc_bytes_again"] for role in r["variants"]}
            row["mixed"] = {role: mixed_stats(mixed, role, r["id"]) for role in r["variants"]}
            row["isolated"] = ({role: isolated_stats(isolated[role][r["id"]]) for role in r["variants"]}
                               if isolated else None)
            for mode in TIMED:
                for role in r["variants"]:
                    stats[(mode, role, r["id"])] = row[mode][role] if row[mode] else None
            rows.append(row)
        for row, r in zip(rows, f["rows"]):
            if r["library"] == "hand":
                continue
            role = r["library"]
            h = hand_of(f, r)
            row["hand"] = h
            row["vs_hand"] = {mode: ratio(stats[(mode, role, r["id"])], stats[(mode, role, h)]) for mode in TIMED}
        comps = []
        for c in comparisons(f):
            entry = dict(c)
            for mode in TIMED:
                entry[mode] = versus(stats[(mode, "nope", c["nope"])], stats[(mode, "cfe", c["cfe"])],
                                     {h: (stats[(mode, "nope", h)], stats[(mode, "cfe", h)]) for h in c["controls"]})
            comps.append(entry)
        families.append({"id": f["id"], "kind": f["kind"], "title": f["title"], "flow": f["flow"],
                         "outcomes": f["outcomes"], "note": f.get("note"), "rows": rows, "comparisons": comps})

    calibration = {role: mixed_stats(mixed, role, CALIBRATION) for role in ROLES}
    rt = verify["nope"]["runtime"]
    return {
        "schema": 1,
        "suite": "head-to-head",
        "runtime": "coreclr",
        "framework": env["framework"],
        "problems": [],
        "warnings": warnings,
        "environment": {
            "date": env["date"],
            "event": env.get("event"),
            "machine": env["machine"],
            "load_average": env.get("load_average"),
            "runtime": {k: rt.get(k) for k in ("description", "os", "arch", "processors", "gc", "tiered_compilation")},
            "tiered_pgo": {"verify": rt.get("tiered_pgo"), "timing": "default"},
            "commit": env["commit"],
            "head": env.get("head"),
            "describe": env.get("describe"),
            "changes": env.get("changes"),
            "nope_version": env["nope_version"],
            "nope_source": verify["nope"]["source"],
            "cfe": {"version": env["cfe"]["version"], "content_hash": env["cfe"]["content_hash"],
                    "asset": CFE_ASSET[env["framework"]],
                    "dll_sha256": next(a["sha256"] for a in inspect["cfe"]["assemblies"] if a["name"] == CFE_ASSEMBLY)},
            "unitask": env["unitask"]["version"],
            "passes": env["passes"],
            "mixed_settings": {k: mixed[0].get(k) for k in ("warmup_ms", "pause_ms", "rounds", "round_ms")},
            "isolated_order": [list(x) for x in isolated_plan(cfg)] if isolated else None,
            "github": env.get("github") or {},
            "durations_s": env.get("durations_s"),
        },
        "inspect": {role: inspect[role]["assemblies"] for role in ROLES},
        "families": families,
        "calibration": calibration,
        "probes": [dict(p, role=role) for role in ROLES for p in probes[role]["rows"]],
    }


# ---------------------------------------------------------------------------------------------------- formatting

def fmt_ns(v):
    if v is None:
        return "–"
    return "{:.0f}".format(v) if v >= 100 else "{:.1f}".format(v) if v >= 10 else "{:.2f}".format(v)


def fmt_bytes(v):
    text = "{:.3f}".format(v).rstrip("0").rstrip(".")
    return text if text else "0"


def fmt_x(r):
    return "{:.2f}×".format(r)


def fmt_twins(entry):
    """The twins of a comparison, NOPE's process over CFE's: "twins 1.01×", or per task type for an async family."""
    twins = entry.get("twins") or {}
    if len(twins) == 1:
        return "twins " + fmt_x(next(iter(twins.values()))["ratio"])
    return "twins " + ", ".join("{} {}".format(TASK_TYPES[h.split(".")[-2]], fmt_x(t["ratio"]))
                                for h, t in sorted(twins.items()))


def withheld_reason(entry):
    """Why a comparison or ratio is not published, in a few words."""
    if entry["status"] == MARKED:
        return MARKED + (" (twin)" if entry.get("marked_by") == "twin" else "")
    if entry["status"] == DISAGREE:
        return "processes disagree"
    return entry["status"]


def fmt_ratio(entry, rep=None, extra=""):
    """A ratio as the page shows it. Published: the number (with the twins for a comparison), and with run 2 whether it
    reproduced; a ratio that did not reproduce shows both runs' values and no single number. Not published: the status,
    and for a comparison of two processes the raw ratio and the twins."""
    if entry is None:
        return "–"
    twins = fmt_twins(entry) if "twins" in entry else None
    if entry["status"] == PUBLISHED:
        if rep is None:
            return fmt_x(entry["ratio"]) + (" ({})".format(twins) if twins else "")
        if rep["status"] == REPRODUCED:
            return "{} ({}{}{})".format(fmt_x(entry["ratio"]), twins + "; " if twins else "", REPRODUCED, extra)
        second = fmt_x(rep["ratio2"]) if rep.get("ratio2") is not None else "none"
        detail = NOT_REPRODUCED[rep["status"]]
        if rep["status"] == WITHHELD:
            detail += ": " + rep["status2"]
        return "not reproduced ({}): {} / {}".format(detail, fmt_x(entry["ratio"]), second)
    if entry["status"] == WITHIN:
        return "{} ({})".format(WITHIN, fmt_x(entry["ratio"]))
    if entry["status"] == WITHIN_TWINS:
        return "{} ({}; {})".format(WITHIN_TWINS, fmt_x(entry["ratio"]), twins)
    if entry["status"] == DISAGREE:
        return "{}: raw {}; {}".format(DISAGREE, fmt_x(entry["ratio"]), twins)
    if entry["status"] == HELD:
        return "{}: raw {}{}".format(HELD, fmt_x(entry["ratio"]), "; " + twins if twins else "")
    if twins:
        return "{}: raw {}; {}".format(withheld_reason(entry), fmt_x(entry["ratio"]), twins)
    return MARKED


def fmt_stats(s):
    if s is None:
        return "–"
    text = "{} (min {}, ±{:.0%})".format(fmt_ns(s["median_ns"]), fmt_ns(s["min_ns"]), s["spread"])
    if not s["mark"]:
        return text
    orders = s.get("orders_ns") or {}
    detail = "; catalogue order {}, reversed {}".format(fmt_ns(orders["catalogue"]), fmt_ns(orders["reversed"])) \
        if len(orders) == 2 else ""
    return text + " {}{}".format(", ".join("**{}**".format(m) for m in s.get("marks") or [s["mark"]]), detail)


def measured_commit(tables):
    """The commit a run measured: the pull request's head when the CI checkout was its merge commit."""
    e = tables["environment"]
    return e.get("head") or e["commit"]


def run_link(tables):
    g = tables["environment"].get("github") or {}
    if g.get("server_url") and g.get("repository") and g.get("run_id"):
        url = "{}/{}/actions/runs/{}".format(g["server_url"], g["repository"], g["run_id"])
        attempt = g.get("run_attempt")
        if attempt and attempt != "1":
            url += "/attempts/" + attempt
        return "[run {}]({})".format(g["run_id"], url)
    if workstation(tables) and run_id(tables):
        return "workstation run {}".format(run_id(tables))
    return "local run"


def markdown(tables, reproduction=None, heading="##", record=None):
    """One run's tables: the comparisons first, then every family's rows, allocations and probes."""
    if tables.get("problems"):
        return "{} Head-to-head, CoreCLR {}\n\nNot publishable:\n\n{}\n".format(
            heading, tables["environment"].get("framework", ""), "\n".join("- " + p for p in tables["problems"]))
    fw = tables["framework"]
    e = tables["environment"]
    lines = ["{} CoreCLR {} ({})".format(heading, fw, e["runtime"]["description"]), ""]
    lines.append("{}; {} {}, {} cores, {}; {}. Load average at the start {}, at the end {}.".format(
        run_link(tables), e["machine"]["cpu"], e["runtime"]["arch"], e["machine"]["cores"], e["machine"]["host"],
        e["runtime"]["os"], (e.get("load_average") or {}).get("start"), (e.get("load_average") or {}).get("end")))
    lines.append("")
    for w in tables.get("warnings") or []:
        lines += ["> " + w, ""]
    rep = reproduction  # None: one run, nothing to say about reproduction

    def cell(entry, key):
        if rep is None or entry is None or entry["status"] != PUBLISHED:
            return fmt_ratio(entry)
        return fmt_ratio(entry, rep[key], other_cpus(record, key, entry))

    lines += ["{}# NOPE's time over CFE's".format(heading), "",
              "| Family | NOPE row | CFE row | Shared-process mixed | Isolated (BenchmarkDotNet) |",
              "|---|---|---|---|---|"]
    labels = {r["id"]: r["label"] for f in tables["families"] for r in f["rows"]}
    for f in tables["families"]:
        for c in f["comparisons"]:
            cells = [cell(c.get(mode), "{}|{}|{}".format(mode, c["nope"], c["cfe"])) for mode in TIMED]
            lines.append("| {} | {} | {} | {} | {} |".format(f["id"], labels[c["nope"]], labels[c["cfe"]], *cells))
    lines.append("")
    for f in tables["families"]:
        lines += ["{}# {}: {}".format(heading, f["id"], f["title"]), "", f["flow"][0].upper() + f["flow"][1:] + "."]
        if f.get("note"):
            lines += ["", f["note"]]
        lines += ["", "| Row | Process | B/op | Mixed ns/op | × hand | Isolated ns/op | × hand |",
                  "|---|---|---|---|---|---|---|"]
        for r in f["rows"]:
            for role in r["variants"]:
                vh = r.get("vs_hand") or {}
                cells = [r["label"], role,
                         fmt_bytes(r["alloc_b_op"][role]) + ("" if r["alloc_stable"][role] else " (unstable)"),
                         fmt_stats(r["mixed"][role]),
                         cell(vh.get("mixed"), "mixed|{}".format(r["id"])) if vh else "the floor",
                         fmt_stats(r["isolated"][role]) if r["isolated"] else "–",
                         cell(vh.get("isolated"), "isolated|{}".format(r["id"])) if vh else "the floor"]
                lines.append("| " + " | ".join(cells) + " |")
        lines.append("")
    cal = tables["calibration"]
    lines += ["Calibration (the harness's xorshift loop, no library code, in every mixed process): {} ns per step in "
              "the nope processes, {} ns in the cfe processes.".format(
        fmt_ns(cal["nope"]["median_ns"]), fmt_ns(cal["cfe"]["median_ns"])), ""]
    return "\n".join(lines)


# ---------------------------------------------------------------------------------------------------- compare

def all_ratios(tables):
    """{key: entry} of every ratio of a run, published or not: each row over its twin, NOPE over CFE."""
    out = {}
    for f in tables["families"]:
        for r in f["rows"]:
            for mode, entry in (r.get("vs_hand") or {}).items():
                if entry:
                    out["{}|{}".format(mode, r["id"])] = entry
        for c in f["comparisons"]:
            for mode in TIMED:
                entry = c.get(mode)
                if entry:
                    out["{}|{}|{}".format(mode, c["nope"], c["cfe"])] = entry
    return out


def published_ratios(tables):
    """{key: ratio} of every ratio the run publishes."""
    return {k: e["ratio"] for k, e in all_ratios(tables).items() if e["status"] == PUBLISHED}


def run_kind(tables):
    """What a tables file holds: "coreclr" (report --tables), "player" (players-report --tables) or "sizes"
    (sizes-report --tables); None for anything else. A CoreCLR run with problems keeps its framework under environment
    (as runs_record reads it), so that compare and publish name its problems."""
    if not isinstance(tables, dict):
        return None
    if tables.get("kind") == SIZE_TABLES_KIND:
        return "sizes"
    if tables.get("runtime") == "player":
        return "player" if tables.get("config") in PLAYER_CONFIGS else None
    framework = tables.get("framework") or (tables.get("environment") or {}).get("framework")
    return "coreclr" if framework in FRAMEWORKS else None


def series(tables):
    """The series a run belongs to on the page, which also names its files there: the CoreCLR framework, or for a
    player run "player-<Unity version>-<configuration>-<build target>" in lower case (#86 phase 3). Runs of two series
    are never paired, compared or put in one table: a series is one runtime on one kind of platform. A player run with
    problems keeps players-run's environment (analyse_player), whose builds' facts name the Unity version and target.
    A workstation's player runs (#86 phase 3b) are a series of their own, "...-workstation": never paired with CI's."""
    if run_kind(tables) == "player":
        e = tables["environment"]
        if isinstance(e.get("runtime"), dict):
            version, target = e["runtime"].get("unity_version"), e.get("target")
        else:
            facts = (e.get("builds") or {}).get("nope") or {}
            version, target = facts.get("unity_version"), facts.get("target")
        if not version or not target:
            # #215 review (Neon N3): "player-none-<config>-none" would pass for a series.
            raise GateError("a player run that names no Unity version or build target (in its environment or its nope "
                            "build's facts) is a run of no series")
        return "player-{}-{}-{}{}".format(version, tables["config"], target,
                                          WORKSTATION_SUFFIX if workstation(tables) else "").lower()
    return tables.get("framework") or tables["environment"].get("framework")


# A player run made on a workstation (headtohead.py local, #86 phase 3b) rather than by the CI workflow: players-run
# records the event "local" where GitHub sets none. Its series ends in WORKSTATION_SUFFIX; its run 2 measures run 1's
# build and starts at least WORKSTATION_GAP_S after run 1 ended, so that the reproduction is another hour of the
# machine.
WORKSTATION_EVENT = "local"
WORKSTATION_SUFFIX = "-workstation"
WORKSTATION_GAP_S = 3600


def workstation(tables):
    """Whether tables are a workstation's player run (headtohead.py local) or size run (sizes-local), not a CI run."""
    return run_kind(tables) in ("player", "sizes") and tables["environment"].get("event") == WORKSTATION_EVENT


def run_id(tables):
    """A run's id on the page: GitHub's run id for a CI run; for a workstation run, the UTC time players-run (a size
    run: sizes-local) started it ("20261212T013000Z"), which orders a workstation's runs as GitHub's ids order CI's.
    None when there is neither."""
    e = tables["environment"]
    if workstation(tables):
        return re.sub(r"[-:]", "", e["started"]) if is_text(e.get("started")) else None
    return (e.get("github") or {}).get("run_id")


def run_order(rid):
    """The sort key of a run id: GitHub's ids by number, a workstation's by time (one series has one kind)."""
    rid = str(rid or "")
    return (0, int(rid), "") if rid.isdigit() else (1, 0, rid)


def utc_seconds(stamp):
    """Seconds since the epoch of a UTC time as players-run records it ("2026-12-12T01:00:00Z")."""
    return calendar.timegm(time.strptime(stamp, "%Y-%m-%dT%H:%M:%SZ"))


def utc_stamp(stamp):
    """utc_seconds of a time players-run recorded, or None when stamp is not one: not text of that form, or a date or
    time that does not exist ("2026-99-99T99:99:99Z"), which reads as no record rather than a crash (#219 review, B2)."""
    if not (is_text(stamp) and re.match(r"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$", stamp)):
        return None
    try:
        return utc_seconds(stamp)
    except ValueError:
        return None


def data_name(name):
    """The prefix of a series' files in docs/benchmarks/head-to-head: coreclr-<framework>, or the player series."""
    return name if name.startswith("player-") else "coreclr-" + name


# What two runs of a player series must share to repeat one experiment, besides the commit, the passes and the mixed-mode
# settings: the runtime as the build made it (not its description, which names the day IL2CPP was built), the frame
# size, CFE as the players held it, the Unity packages and the rows the build left out.
PLAYER_SAME = (("Unity runtime", lambda t: {k: v for k, v in t["environment"]["runtime"].items()
                                            if k in ("unity_version", "scripting_backend", "configuration", "arch",
                                                     "il2cpp_compiler_configuration", "il2cpp_code_generation",
                                                     "managed_stripping")}),
               ("operations per frame", lambda t: t["environment"]["frame_slice_ops"]),
               ("CFE", lambda t: {k: t["environment"]["cfe"].get(k) for k in ("version", "asset", "dll_sha256")}),
               ("Unity packages", lambda t: t["environment"]["unity_packages"]),
               ("rows left out", lambda t: [t["environment"].get("left_out"), t["environment"].get("not_built")]),
               # #219 review (N5): the series' name holds both, but a name is text: compare them as such.
               ("build target", lambda t: t["environment"].get("target")),
               ("kind of run", lambda t: "workstation" if workstation(t) else "CI"),
               # #214: a WebGL series' two runs ran in one browser, with the same flags.
               ("browser", lambda t: {k: (t["environment"].get("browser") or {}).get(k)
                                      for k in ("name", "version", "headless", "puppeteer", "flags")}))


def experiment_differences(a, b):
    """[(what, a's, b's)] for each thing two runs of one series and commit must share to repeat one experiment, and do
    not: the passes and mixed-mode settings, and the runtime (CoreCLR) or PLAYER_SAME (players)."""
    same = (("number of passes", lambda t: t["environment"]["passes"]),
            ("mixed-mode settings", lambda t: t["environment"].get("mixed_settings")))
    if run_kind(a) == "player":
        same += PLAYER_SAME
    else:
        same = (("runtime", lambda t: t["environment"]["runtime"].get("description")),) + same

    def show(v):
        return json.dumps(v, sort_keys=True) if isinstance(v, (dict, list)) else v
    return [(what, show(get(a)), show(get(b))) for what, get in same if get(a) != get(b)]


def same_experiment(a, b):
    """GateError unless the two runs repeat one experiment: the same framework, runtime, commit (NOPE, the scenarios,
    the pins), passes and mixed-mode settings; for players, the same series and PLAYER_SAME."""
    if series(a) != series(b):
        raise GateError("the two runs measured {} and {}".format(series(a), series(b)))
    commits = [measured_commit(t) for t in (a, b)]
    if commits[0] != commits[1]:
        raise GateError("the two runs measured different commits ({} and {}): a reproduction repeats one experiment; "
                        "dispatch both on one commit".format(commits[0][:12], commits[1][:12]))
    for what, x, y in experiment_differences(a, b)[:1]:
        raise GateError("the two runs differ in their {} ({} and {}): a reproduction repeats one experiment".format(
            what, x, y))


def reproduction(a, b):
    """{key: {status, ratio2, status2}} for every ratio run a publishes, judged by run b: reproduced when run b publishes
    it too, on the same side of 1 and within 10%; else moved (more than 10%), side (the other side of 1) or withheld
    (run b does not publish it; status2 says why)."""
    if a.get("problems") or b.get("problems"):
        raise GateError("a run with problems cannot be compared")
    same_experiment(a, b)
    ea, eb = all_ratios(a), all_ratios(b)
    out = {}
    for key, x in ea.items():
        if x["status"] != PUBLISHED:
            continue
        y = eb.get(key)
        if y is None or y["status"] != PUBLISHED:
            out[key] = {"status": WITHHELD, "ratio2": y["ratio"] if y else None,
                        "status2": withheld_reason(y) if y else "not measured"}
        elif (x["ratio"] - 1) * (y["ratio"] - 1) <= 0:
            out[key] = {"status": SIDE, "ratio2": y["ratio"]}
        elif deviation(y["ratio"] / x["ratio"]) > REPRODUCE:
            out[key] = {"status": MOVED, "ratio2": y["ratio"]}
        else:
            out[key] = {"status": REPRODUCED, "ratio2": y["ratio"]}
    return out


def confirmed(entry, rep):
    """Published in run 1 and reproduced by run 2: the only ratios a summary may quote."""
    return entry is not None and entry["status"] == PUBLISHED and (rep or {}).get("status") == REPRODUCED


def require_timed(tables, where):
    """compare and publish read the timed runs' tables: a CoreCLR run's (report --tables) or a player run's
    (players-report --tables, #86 phase 3). A size run's tables (sizes-report) have no ratio to reproduce: they are
    published by sizes-publish, which requires two runs to agree to the byte."""
    kind = run_kind(tables)
    if kind == "sizes":
        raise GateError("{} is a size run's tables (sizes-report): sizes-publish publishes them, not compare or publish"
                        .format(where))
    if kind not in ("coreclr", "player"):
        raise GateError("{} is not a CoreCLR or player run's tables (report --tables, players-report --tables)".format(
            where))
    return tables


def timed_pair(path_a, path_b):
    """The two runs compare and publish read: each a CoreCLR or player run's tables, both of one series (one framework,
    or one Unity version, configuration and build target)."""
    a, b = require_timed(load(path_a), path_a), require_timed(load(path_b), path_b)
    if series(a) != series(b):
        raise GateError("the two runs measured {} and {}: a reproduction repeats one experiment, in one series".format(
            series(a), series(b)))
    return a, b


def compare(args):
    a, b = timed_pair(args.a, args.b)
    rep = reproduction(a, b)
    counts = {k: sum(1 for v in rep.values() if v["status"] == k) for k in (REPRODUCED, MOVED, SIDE, WITHHELD)}
    lines = ["{} of {} published ratios reproduce (published again, on the same side of 1, within {:.0%}); not "
             "reproduced: {} moved more than 10%, {} on the other side of 1, {} withheld in run 2".format(
                 counts[REPRODUCED], len(rep), REPRODUCE, counts[MOVED], counts[SIDE], counts[WITHHELD])]
    cpus = [t["environment"]["machine"]["cpu"] for t in (a, b)]
    if cpus[0] != cpus[1]:
        lines.append("  (the runs ran on different CPUs, {} and {}: publish refuses the pair)".format(*cpus))
    ea = all_ratios(a)
    for k, v in sorted(rep.items()):
        if v["status"] != REPRODUCED:
            lines.append("  {}: {} ({} / {})".format(
                k, NOT_REPRODUCED[v["status"]] + (": " + v["status2"] if v["status"] == WITHHELD else ""),
                fmt_x(ea[k]["ratio"]), fmt_x(v["ratio2"]) if v.get("ratio2") is not None else "none"))
    print("\n".join(lines))
    if args.out:
        with open(args.out, "w", encoding="utf-8") as fh:
            dump(rep, fh)
    return 0


# ---------------------------------------------------------------------------------------------------- report

def report(args):
    cfg = coreclr_catalogue(load_catalogue())
    tables = analyse(args.run, cfg)
    if args.tables:
        os.makedirs(os.path.dirname(os.path.abspath(args.tables)), exist_ok=True)
        with open(args.tables, "w", encoding="utf-8") as fh:
            dump(tables, fh)
    text = markdown(tables)
    for path in (args.markdown, args.summary):
        if path:
            with open(path, "a" if path == args.summary else "w", encoding="utf-8") as fh:
                fh.write(text + "\n")
    if tables.get("problems"):
        for p in tables["problems"]:
            print("::error title=Head-to-head::" + p.splitlines()[0])
        print("\n".join(tables["problems"]), file=sys.stderr)
        return 1
    for w in tables.get("warnings") or []:
        print("::warning title=Head-to-head::" + w)
    print(text)
    return 0


# ---------------------------------------------------------------------------------------------------- the page

PLAYER_DATA = re.compile(r"^(player-[a-z0-9.]+-[a-z0-9-]+-[a-z0-9]+)-(?:run1|run2|runs)\.json$")


def player_order(names):
    """Player series in the page's order: by name, the desktop players before the WebGL players (#214), so that a WebGL
    section follows every desktop section and leaves their anchors, which the READMEs link, where they were."""
    return sorted(names, key=lambda n: (WEB_TARGET.lower() in n.split("-")[2:], n))


def data_runs(data_dir=DATA):
    """{series: (run1, run2)} of the committed tables: each CoreCLR framework's, and each player series' (#86 phase 3),
    the players after the frameworks. Each file must hold a run of the series its name gives. A player series is named
    by any of its three files, so that one left without its runs is refused, not dropped (#215 review, Neon N1)."""
    names = list(FRAMEWORKS) + player_order({m.group(1) for m in (PLAYER_DATA.match(n) for n in (
        os.listdir(data_dir) if os.path.isdir(data_dir) else [])) if m})
    out = {}
    for name in names:
        paths = [os.path.join(data_dir, "{}-run{}.json".format(data_name(name), k)) for k in (1, 2)]
        present = [os.path.exists(p) for p in paths]
        if (any(present) or name.startswith("player-")) and not all(present):
            raise GateError("docs/benchmarks/head-to-head: {} needs both runs (run1 and run2)".format(
                name if name.startswith("player-") else "CoreCLR " + name))
        if all(present):
            pair = tuple(load(p) for p in paths)
            for path, t in zip(paths, pair):
                if run_kind(t) not in ("coreclr", "player") or series(t) != name:
                    raise GateError("{}: not a run of {}".format(os.path.relpath(path, REPO), name))
            out[name] = pair
    return out


def data_records(runs, data_dir=DATA):
    """{series: the list of runs dispatched on its commit} (publish writes it next to the tables)."""
    out = {}
    for name in runs:
        path = os.path.join(data_dir, "{}-runs.json".format(data_name(name)))
        if not os.path.exists(path):
            raise GateError("docs/benchmarks/head-to-head: {} needs its list of runs ({}), which publish writes".format(
                name if name.startswith("player-") else "CoreCLR " + name, os.path.basename(path)))
        out[name] = load(path)
    return out


def check_publishable(a, b, cfg):
    for t in (a, b):
        if t.get("problems"):
            raise GateError("a run with problems is not published: " + "; ".join(t["problems"]))
        if workstation(t):
            if not run_id(t):
                raise GateError("a workstation run without the time it started is not published (players-run records "
                                "it from #86 phase 3b)")
        elif (t["environment"].get("event") != "workflow_dispatch"
              or not (t["environment"].get("github") or {}).get("run_id")):
            raise GateError("the page publishes runs of the CI workflow (benchmark-head-to-head.yml) dispatched on a "
                            "branch, which measure the branch's commit, and a workstation's player runs (headtohead.py "
                            "local): not other local runs, not a pull request's merge commit")
        if t["environment"]["cfe"]["version"] != cfg["cfe"]["version"]:
            raise GateError("a run measured CFE {}, but catalogue.json pins {}".format(
                t["environment"]["cfe"]["version"], cfg["cfe"]["version"]))
        for p in player_unpublishable(t):
            raise GateError(p)
    if run_id(a) == run_id(b):
        # Two attempts of one run are a re-run, not an independent sample (README, "Publishing").
        raise GateError("the reproduction must be another run than the publication, not another attempt of it")
    if run_order(run_id(a)) > run_order(run_id(b)):
        # The page shows run 1's numbers: the earlier run, so that nobody picks the one that looks better.
        raise GateError("run 1 must be the earlier run, {} before run 2 (run {} came after run {})".format(
            "started" if workstation(a) else "dispatched", run_id(a), run_id(b)))
    same_experiment(a, b)
    cpus = [t["environment"]["machine"]["cpu"] for t in (a, b)]
    if cpus[0] != cpus[1]:
        # The hosted runners differ (EPYC 7763, 9V45 and 9V74 were seen on one day): a ratio that moves between two
        # CPU models measures the hardware, not the noise the reproduction is there to catch.
        raise GateError("the two runs ran on different CPUs ({} and {}): publish two runs of one CPU model, dispatching "
                        "again until a framework has them".format(*cpus))
    if workstation(a):
        why = workstation_pair_problem(run_record(a, RUN1), run_record(b, RUN2))
        if why:
            raise GateError(why)


def workstation_pair_problem(r1, r2):
    """Why two workstation runs (run_record's) are not a reproduction, or None (#86 phase 3b). CI's two runs are two
    builds on two runners; a workstation's are one machine, so they must measure one build, an hour or more apart."""
    if not (r1.get("build_sha256") and r1.get("build_sha256") == r2.get("build_sha256")):
        return ("workstation runs {} and {} measured two builds (players' DLLs {} and {}): run 2 runs run 1's build "
                "again (headtohead.py local reuses it for the commit)".format(
                    r1["run_id"], r2["run_id"], (r1.get("build_sha256") or "?")[:12],
                    (r2.get("build_sha256") or "?")[:12]))
    end1, start2 = utc_stamp(r1.get("finished")), utc_stamp(r2.get("started"))
    if end1 is None or start2 is None:
        return "workstation runs {} and {} do not both say when they ran (run 1's end, run 2's start)".format(
            r1["run_id"], r2["run_id"])
    gap = start2 - end1
    if gap < WORKSTATION_GAP_S:
        return ("workstation run {} started {} min after run {} ended: a workstation's reproduction starts at least "
                "{} min after run 1 ended".format(r2["run_id"], gap // 60, r1["run_id"], WORKSTATION_GAP_S // 60))
    return None


def player_unpublishable(t):
    """Why a player run without problems still cannot be run 1 or run 2 (#86 phase 2b, 3); [] for any other run. The
    page shows the players' heap B/op with collection off and their thread affinity, so a run without them, or whose
    probes did not finish (players-report fails it but still writes its tables), is not one it can show whole; and it
    publishes the runs at PLAYER_FRAMES operations per frame, not players-frames' second run of a build. publish refuses
    such a run as run 1 or run 2, and lists it in --also with the reason, out of the tie-breaker (#215 review, Neon B1,
    B2, N2)."""
    if run_kind(t) != "player":
        return []
    out = []
    probes = (t.get("probes") or {}).get("state")
    if probes != "done" and not (probes == "skipped" and web_target(t)):
        # A WebGL player has no threads to probe (#214): its run skips them, and the page says so.
        out.append("a player run whose thread-affinity probes {} is not published (#86 phase 2b)".format(
            "did not run" if probes is None else "ended " + probes))
    gc_off = t.get("gc_off")
    if not isinstance(gc_off, dict) or not all(isinstance(gc_off.get(role), dict) for role in ROLES):
        out.append("a player run without its heap B/op with automatic collection off is not published (#86 phase 2b)")
    frames = t["environment"].get("frame_slice_ops")
    if frames != PLAYER_FRAMES:
        out.append("a player run at {} operations per frame is not published: the page publishes the runs at {} "
                   "(players-frames compares the others)".format(frames, PLAYER_FRAMES))
    if workstation(t):
        # analyse_player lists these as the run's problems; tables edited since, or written before it did, are checked
        # here again, by publish and by page --check (#219 review, B1).
        out += workstation_problems(t["environment"])
    return out



def short_cpu(cpu):
    """A CPU model as the page names it: without (R), (TM), the core count and "Processor"."""
    s = re.sub(r"\((R|TM)\)", "", cpu or "?", flags=re.I)
    s = re.sub(r"\b\d+-Core\b|\bProcessor\b|\bCPU\b", "", s, flags=re.I)
    for word in ("Intel", "Xeon", "Platinum", "Gold", "Silver"):
        s = re.sub(r"\b{}\b".format(word), word, s, flags=re.I)
    return " ".join(s.split())


def comparison_entries(tables):
    """{key: entry} of the NOPE/CFE comparisons of a run (no × hand ratio)."""
    return {"{}|{}|{}".format(mode, c["nope"], c["cfe"]): c[mode]
            for f in tables["families"] for c in f["comparisons"] for mode in TIMED if c.get(mode)}


def run_record(tables, role, run1=None):
    """What the page keeps of a run dispatched on the published commit: where and when it ran, its role, and for a run
    not used, its comparisons (ratio and status), so that the page can say where another CPU model disagrees. Its
    problems are the run's own, else why it cannot be published all the same (player_unpublishable), else, for a run
    not used of run 1's commit, what makes it another experiment than run 1: such a run is listed with the reason,
    out of the tie-breaker and without comparisons (#215 review, Neon B1, B3)."""
    e = tables["environment"]
    g = e.get("github") or {}
    rec = {"run_id": run_id(tables), "attempt": g.get("run_attempt"), "date": e.get("date"),
           "cpu": (e.get("machine") or {}).get("cpu"), "commit": measured_commit(tables), "event": e.get("event"),
           "role": role, "problems": list(tables.get("problems") or [])}
    if workstation(tables):
        # What the workstation's rules read (#86 phase 3b): when it ran, the highest load it saw, and its build.
        samples = load_samples(e)
        # A run with problems keeps players-run's environment: its build is digested from the DLLs it recorded.
        rec.update(started=e.get("started"), finished=e.get("finished"),
                   load_peak=max(x[1] for x in samples) if samples else None,
                   build_sha256=e.get("build_sha256") or (build_digest(e["managed"]) if e.get("managed") else None))
    if not rec["problems"]:
        rec["problems"] = player_unpublishable(tables)
    if not rec["problems"] and run1 is not None and rec["commit"] == measured_commit(run1):
        differ = experiment_differences(run1, tables)
        if differ:
            rec["problems"] = ["another experiment than run 1: it differs in its {}".format(", ".join(
                "{} ({} and {})".format(what, x, y) if len(str(x)) + len(str(y)) <= 40 else what
                for what, x, y in differ))]
    if role == UNUSED and not rec["problems"]:
        rec["comparisons"] = {k: {"ratio": v["ratio"], "status": v["status"], "marked_by": v.get("marked_by")}
                              for k, v in sorted(comparison_entries(tables).items())}
    return rec


def record_series(record):
    """The series a list of runs is of: a CoreCLR list names its framework, a player list its series."""
    return record.get("series") or record.get("framework")


def runs_record(a, b, others):
    """The list of every run dispatched on the commit, for one framework or player series, in dispatch order."""
    for t in others:
        if run_kind(t) != run_kind(a) or series(t) != series(a):
            raise GateError("--also: a run of {} is not a run of {}".format(series(t), series(a)))
        frames = t["environment"].get("frame_slice_ops")
        if run_kind(t) == "player" and not t.get("problems") and frames != PLAYER_FRAMES:
            # A players-frames run is the second run of a dispatch's build (frames_compare), with the dispatch's run id:
            # the run itself is listed by its PLAYER_FRAMES tables (#215 review, Neon B3).
            raise GateError("--also: run {} at {} operations per frame is players-frames' second run of a build: give "
                            "the run's tables at {}".format(run_id(t), frames,
                                                            PLAYER_FRAMES))
    runs = [run_record(a, RUN1), run_record(b, RUN2)] + [run_record(t, UNUSED, a) for t in others]
    key = "series" if run_kind(a) == "player" else "framework"
    return {"schema": 1, key: series(a), "runs": sorted(runs, key=lambda r: run_order(r["run_id"]))}


def pick_pair(runs, on_workstation=False):
    """The two runs the page publishes: the first CPU model to reach two runs without problems, in dispatch order, and
    its first two runs (README, "Publishing"). On a workstation (#86 phase 3b): the first run without problems, and the
    first later one that reproduces it there (workstation_pair_problem: its build, an hour or more after it ended)."""
    ordered = [r for r in sorted(runs, key=lambda r: run_order(r["run_id"])) if not r["problems"]]
    if on_workstation:
        return next(([ordered[0], r] for r in ordered[1:] if r["cpu"] == ordered[0]["cpu"]
                     and workstation_pair_problem(ordered[0], r) is None), None) if ordered else None
    seen = {}
    for r in ordered:
        seen.setdefault(r["cpu"], []).append(r)
        if len(seen[r["cpu"]]) == 2:
            return seen[r["cpu"]]
    return None


def check_selection(a, b, record):
    """GateError unless the list of runs is the commit's dispatched runs and the published pair is the one the rule
    picks among them. The list is what publish was given; GitHub's run list of the commit is there to audit it."""
    runs = record["runs"]
    ids = [r["run_id"] for r in runs]
    name = series(a)
    if record_series(record) != name or len(set(ids)) != len(ids) or not all(ids):
        raise GateError("the list of runs of {} names a run twice, a run without an id, or is the list of another "
                        "series".format(name))
    roles = [r["role"] for r in runs]
    if roles.count(RUN1) != 1 or roles.count(RUN2) != 1:
        raise GateError("the list of runs of {} must name one run 1 and one run 2".format(name))
    named = {r["role"]: r["run_id"] for r in runs if r["role"] in (RUN1, RUN2)}
    if (named[RUN1], named[RUN2]) != (run_id(a), run_id(b)):
        raise GateError("the list of runs of {} names runs {} and {}, the tables {} and {}".format(
            name, named[RUN1], named[RUN2], run_id(a), run_id(b)))
    for t, role in ((a, RUN1), (b, RUN2)):
        # What the list says of the two runs is what their tables say: the header quotes it (#219 review, N1).
        listed, want = next(r for r in runs if r["role"] == role), run_record(t, role)
        differ = sorted(k for k in set(listed) | set(want) if listed.get(k) != want.get(k))
        if differ:
            raise GateError("the list of runs of {} says of run {} other than its tables: {}".format(
                name, run_id(t), ", ".join("{} {} (tables: {})".format(k, json.dumps(listed.get(k)),
                                                                        json.dumps(want.get(k))) for k in differ)))
    on_workstation = workstation(a)
    event = WORKSTATION_EVENT if on_workstation else "workflow_dispatch"
    for r in runs:
        if r["event"] != event or r["commit"] != measured_commit(a):
            raise GateError("run {} ({}, commit {}) is not a run {} the published commit {}".format(
                r["run_id"], r["event"], (r["commit"] or "?")[:12],
                "the workstation made of" if on_workstation else "dispatched on", measured_commit(a)[:12]))
    pair = pick_pair(runs, on_workstation)
    if pair is None or [p["run_id"] for p in pair] != [named[RUN1], named[RUN2]]:
        raise GateError("of the runs {} the commit, the rule picks {} ({}), not runs {} and {}".format(
            "the workstation made of" if on_workstation else "dispatched on",
            "runs {} and {}".format(pair[0]["run_id"], pair[1]["run_id"]) if pair else "no pair",
            "the first run without problems, and the first later one of its build that started an hour or more after "
            "it ended" if on_workstation else "the first CPU model to reach two runs, in dispatch order",
            named[RUN1], named[RUN2]))


def other_cpus(record, key, entry):
    """For a published comparison that a run not used puts on the other side of 1: what every run not used says, with
    its CPU model, as "; runs 1 and 2 on <CPU>; in the runs not used: ...". Empty when they all agree on the side, or when there is none."""
    if record is None or entry is None or entry["status"] != PUBLISHED:
        return ""
    others = [(r, r["comparisons"][key]) for r in record["runs"]
              if r["role"] == UNUSED and key in (r.get("comparisons") or {})]
    if not any((o["ratio"] - 1) * (entry["ratio"] - 1) <= 0 for _, o in others):
        return ""
    pair_cpu = next(short_cpu(r["cpu"]) for r in record["runs"] if r["role"] == RUN1)
    return "; runs 1 and 2 on {}; in the runs not used: ".format(pair_cpu) + ", ".join(
        "{} {} ({})".format(short_cpu(r["cpu"]), fmt_x(o["ratio"]),
                            "published in that run" if o["status"] == PUBLISHED else withheld_reason(o))
        for r, o in others)


def leans_to_cfe(entry):
    """Whether a time cell's raw ratio says CFE is as good or better: 1 or more, or no further from 1 than the spread."""
    return entry is not None and (entry["ratio"] >= 1 or deviation(entry["ratio"]) <= entry["spread"])


def cfe_cell(entry, rep, extra=""):
    """A time cell of "Where CFE is as good or better": (text, leans to CFE). A cell the rules withhold leans to CFE when
    its raw ratio is 1 or more, when it is within its own spread (no lead either way: the cell says so), or, for a ratio
    run 2 did not reproduce, when run 2 put it at 1 or more."""
    if entry is None:
        return "–", False
    if confirmed(entry, rep):
        if entry["ratio"] > 1:
            return "**CFE faster**: NOPE takes {} CFE's time ({}{})".format(
                fmt_x(entry["ratio"]), fmt_twins(entry), extra), True
        return "NOPE faster ({}{})".format(fmt_x(entry["ratio"]), extra), False
    if entry["status"] in (WITHIN, WITHIN_TWINS):
        return "no difference beyond the {} ({})".format(
            "spread" if entry["status"] == WITHIN else "spread and twins", fmt_x(entry["ratio"])), True
    leans = leans_to_cfe(entry)
    if entry["status"] == PUBLISHED:
        second = rep.get("ratio2")
        reason = "not reproduced, {}: {} / {}".format(
            NOT_REPRODUCED[rep["status"]] + (": " + rep["status2"] if rep["status"] == WITHHELD else ""),
            fmt_x(entry["ratio"]), fmt_x(second) if second is not None else "none")
        leans = leans or rep["status"] == SIDE or (second is not None and second >= 1)
    elif entry.get("marked_by") == "twin":
        reason = "a twin is marked"
    else:
        reason = withheld_reason(entry) + ("; " + fmt_twins(entry) if entry["status"] == DISAGREE else "")
    text = "withheld ({}), raw {}".format(reason, fmt_x(entry["ratio"]))
    if entry["ratio"] < 1 and deviation(entry["ratio"]) <= entry["spread"]:
        text += ", within its ±{:.0%} spread: no lead either way".format(entry["spread"])
    return text, leans


def bytes_cell(n, cb, unit=""):
    """A B/op cell of "Where CFE is as good or better", NOPE's n against CFE's cb: (text, leans to CFE)."""
    if cb == n:
        return "the same: {}{} each".format(fmt_bytes(n), unit), True
    if cb < n:
        return "**CFE less**: CFE {}{}, NOPE {}{}".format(fmt_bytes(cb), unit, fmt_bytes(n), unit), True
    return "NOPE less: NOPE {}{}, CFE {}{}".format(fmt_bytes(n), unit, fmt_bytes(cb), unit), False


def player_alloc_cell(t, n_row, k_row):
    """A player's B/op cell (#86 phase 3): the heap B/op with automatic collection off when both processes are
    calibrated and both readings are valid, rounded to whole bytes as the player's tables show them; else the heap
    growth, which tells only 0 B from allocating."""
    gc = t.get("gc_off") or {}
    n, k = (n_row.get("gc_off") or {}).get("nope"), (k_row.get("gc_off") or {}).get("cfe")
    if all((gc.get(role) or {}).get("calibrated") for role in ROLES) and n and k and None not in (n["b_op"], k["b_op"]):
        text, leans = bytes_cell(int(round(n["b_op"])), int(round(k["b_op"])), " B")
        return "heap B/op, GC off: " + text, leans
    n, k = n_row["alloc"]["nope"]["verdict"], k_row["alloc"]["cfe"]["verdict"]
    if n == k == "0 B":
        return "heap growth: 0 B each", True
    if k == "0 B":
        return "heap growth: **CFE less**: CFE 0 B, NOPE allocates", True
    if n == "0 B":
        return "heap growth: NOPE less: NOPE 0 B, CFE allocates", False
    return "heap growth: both allocate (no B/op: GC-off reading withheld)", False


def runtime_label(t):
    """How a table row names a run's runtime: the CoreCLR framework, or the Unity player and its platform."""
    if run_kind(t) != "player":
        return series(t)
    rt = t["environment"]["runtime"]
    return "{} {}, {}".format(unity_label(rt["unity_version"]), rt["scripting_backend"], series_place(t))


# The platform of a player's build target, as the page names it with the player's architecture.
PLATFORMS = {"StandaloneLinux64": "Linux", "StandaloneOSX": "macOS", "StandaloneWindows64": "Windows"}


def unity_label(version):
    """A Unity version as the page names it: an alpha or beta says so (Unity 7 is 7000.0.0a23 here, #86 phase 3b)."""
    m = re.match(r"^\d+\.\d+\.\d+([ab])\d+$", version or "")
    return "Unity {}{}".format(version, {"a": " (alpha)", "b": " (beta)"}[m.group(1)] if m else "")


def series_place(t):
    """Where a player series ran, as the page names it: its platform, and "workstation" for a workstation's runs."""
    return platform_label(t) + (", workstation" if workstation(t) else "")


def platform_label(t):
    e = t["environment"]
    if web_target(t):
        # #214: WebGL's platform is the browser; the CPU is the runner's (the header's "Machines").
        return "WebGL in {}".format(browser_label(t))
    return "{} {}".format(PLATFORMS.get(e.get("target"), e.get("target")), (e["runtime"].get("arch") or "?").lower())


def sizes_platform(e):
    """The platform of a size run, as the page names it: the system of its build target and its binary's format."""
    return "{} ({})".format(PLATFORMS.get(e.get("target"), e.get("target")), e.get("format"))


def size_place(t):
    """Where a size series built, as the page names it: its Unity version, its platform, and "workstation" for a
    workstation's size runs (#86 phase 3b)."""
    e = t["environment"]
    return "{}, {}{}".format(unity_label(e["unity_version"]), sizes_platform(e),
                             ", workstation" if workstation(t) else "")


def better_for_cfe(runs, records=None):
    """Where CFE is as good as NOPE or better, as measured: one table row per comparison with at least one cell that
    leans to CFE. Time: a published, reproduced ratio in CFE's favour, a difference within the spread, or a ratio the
    rules withhold whose raw value is 1 or more or within its spread; B/op: CFE allocates no more than NOPE. A player
    series (#86 phase 3) has no isolated mode, and its B/op is player_alloc_cell's. A family a player withholds whatever
    its statistics say (HELD_FAMILIES) is not listed: it claims nothing either way."""
    lines = []
    for name, (a, b) in runs.items():
        rep = reproduction(a, b)
        record = (records or {}).get(name)
        player = run_kind(a) == "player"
        rows = {r["id"]: r for f in a["families"] for r in f["rows"]}
        for f in a["families"]:
            if f.get("withheld"):
                continue
            for c in f["comparisons"]:
                cells, lean = [], False
                for mode in TIMED:
                    if player and mode == "isolated":
                        cells.append("–")
                        continue
                    key = "{}|{}|{}".format(mode, c["nope"], c["cfe"])
                    text, leans = cfe_cell(c.get(mode), rep.get(key), other_cpus(record, key, c.get(mode)))
                    cells.append(text)
                    lean = lean or leans
                if player:
                    text, leans = player_alloc_cell(a, rows[c["nope"]], rows[c["cfe"]])
                else:
                    text, leans = bytes_cell(rows[c["nope"]]["alloc_b_op"]["nope"], rows[c["cfe"]]["alloc_b_op"]["cfe"])
                cells.append(text)
                lean = lean or leans
                if lean:
                    lines.append("| {} | {} | {} against {} | {} |".format(
                        runtime_label(a), f["id"], rows[c["cfe"]]["label"], rows[c["nope"]]["label"], " | ".join(cells)))
    if not lines:
        return []
    return ["| Runtime | Family | Rows | Mixed time | Isolated time | B/op |", "|---|---|---|---|---|---|"] + lines


def held_lines(runs):
    """The families a player series withholds whatever their statistics say, which "Where CFE is as good or better"
    leaves out: they claim nothing either way."""
    out = []
    for name, (a, _) in runs.items():
        for f in a["families"]:
            if f.get("withheld"):
                out.append("- Not listed: {} on {}. {}".format(f["id"], runtime_label(a), f["withheld"]))
    return out


def affinity_lines(runs):
    """The thread-affinity results that favour CFE in a Unity game (positioning.md 4.8, item 7), from the probes: the
    CoreCLR run's, simulated (the first framework), then each player series' run 1, on the player's own main thread
    (#86 phase 3)."""
    out = []
    for name, (a, _) in runs.items():
        if run_kind(a) == "player":
            out += probe_affinity_lines(a["probes"]["rows"], "{}, on the player's main thread, run 1; in its section, "
                                        "\"Thread affinity on the player's main thread\"".format(runtime_label(a)))
        elif name == min(n for n in runs if run_kind(runs[n][0]) == "coreclr"):
            out += probe_affinity_lines(a["probes"], "{}, measured once; section \"Thread affinity\"".format(name))
    return out


def probe_affinity_lines(rows, where):
    """The affinity lines of one set of probes; where says which runtime and run they come from."""
    probes = {}
    for p in rows:  # the nope process's rows come first: its hand-written row is the one quoted
        probes.setdefault(p["id"], p)

    def on_main(pid):
        p = probes[pid]
        return "{} of {}".format(p["trials"] - p["off_main"], p["trials"])

    def off_main(pid):
        p = probes[pid]
        return "{} of {}".format(p["off_main"], p["trials"])

    out = []
    if "cfe.task.source.context" in probes and "nope.unitask.source" in probes:
        out.append("- Thread affinity ({}): with `DefaultConfigureAwait = "
                   "true`, CFE on Task resumed on the main thread in {} trials after a `TaskCompletionSource` completed "
                   "on a pool thread (`cfe.task.source.context`). NOPE on UniTask resumed off the main thread in {} "
                   "trials after a `UniTaskCompletionSource` completed on a pool thread (`nope.unitask.source`), as "
                   "hand-written UniTask code did ({}, `hand.unitask.source`).".format(
                       where, on_main("cfe.task.source.context"), off_main("nope.unitask.source"),
                       off_main("hand.unitask.source") if "hand.unitask.source" in probes else "not probed"))
    if "cfe.valuetask.source" in probes:
        out.append("- CFE on ValueTask resumed on the main thread in {} trials after the same completion "
                   "(`cfe.valuetask.source`). The probe ran with `DefaultConfigureAwait = false`, but CFE 3.7.0's "
                   "ValueTask extensions await without `ConfigureAwait`: they ignore the setting and return to the "
                   "captured context.".format(on_main("cfe.valuetask.source")))
    return out


def added_range(diffs):
    """What NOPE's combinators add over their floor compared with CFE's, over some rows, in words: diffs are NOPE's
    added ns minus CFE's."""
    less, more = [-d for d in diffs if d < 0], [d for d in diffs if d >= 0]

    def span(xs):
        lo, hi = fmt_ns(min(xs)), fmt_ns(max(xs))
        return lo if lo == hi else "{} to {}".format(lo, hi)
    if not more:
        return span(less) + " ns less"
    if not less:
        return span(more) + " ns more"
    return "from {} ns less to {} ns more".format(fmt_ns(max(less)), fmt_ns(max(more)))


def task_floor_splits(tables, modes=TIMED):
    """Every async comparison of one run's tables against CFE on Task, split into its floors (the hand-written twin of
    NOPE's task type in NOPE's process, over the hand-written Task twin of CFE's) and its combinators (NOPE's row over
    that twin, over CFE's row over its Task twin), which multiply back to the comparison; in ns, u and t are the twins,
    nt and kt the two rows, and floor_type names NOPE's task type (UniTask on CoreCLR; phase 2b adds Awaitable in the
    players). async_floor_lines and the players' tables (player_markdown) print them."""
    rows = {r["id"]: r for f in tables["families"] for r in f["rows"]}
    for f in tables["families"]:
        if f.get("kind") != "async":
            continue
        hand = {r["backend"]: r for r in f["rows"] if r["library"] == "hand"}
        for c in f["comparisons"]:
            n, k = rows[c["nope"]], rows[c["cfe"]]
            if k["backend"] != "task":
                continue
            for mode in modes:
                e = c.get(mode)
                if e is None:
                    continue
                u, t = hand[n["backend"]][mode]["nope"]["median_ns"], hand["task"][mode]["cfe"]["median_ns"]
                nt, kt = n[mode]["nope"]["median_ns"], k[mode]["cfe"]["median_ns"]
                yield {"family": f, "comparison": c, "mode": mode, "entry": e, "nope": n, "cfe": k,
                       "floor_type": TASK_TYPES[n["backend"]], "u": u, "t": t, "nt": nt, "kt": kt, "floors": u / t,
                       "combinators": (nt / u) / (kt / t)}


def async_floor_lines(runs):
    """For each async comparison against CFE on Task, two ways to split it. By ratio: the floors (the hand-written
    UniTask twin of NOPE's process over the hand-written Task twin of CFE's) times the combinators (NOPE's row over its
    UniTask twin, over CFE's row over its Task twin), which multiply back to the comparison. In ns: CFE's time minus
    NOPE's is the floors' difference (Task twin minus UniTask twin) plus the combinators' (what CFE adds over its twin
    minus what NOPE adds over its own). The two can disagree: the same added time is a larger multiple of a lower
    floor. The summary gives both, the reproduced leads first."""
    lines = ["| Runtime | Family | Mode | Lambdas | NOPE / CFE on Task | Floors: UniTask twin / Task twin | Combinators: "
             "NOPE × its twin / CFE × its twin | Twins, ns: UniTask; Task | Added over its own twin, ns: NOPE; CFE |",
             "|---|---|---|---|---|---|---|---|---|"]
    leads, families, larger_multiple, adds_less, disagree, total_rows = [], {}, 0, 0, 0, 0
    for fw, (a, b) in sorted(runs.items()):
        rep = reproduction(a, b)
        for x in task_floor_splits(a):
            f, c, mode, e, n = x["family"], x["comparison"], x["mode"], x["entry"], x["nope"]
            u, t, nt, kt, floors, combinators = x["u"], x["t"], x["nt"], x["kt"], x["floors"], x["combinators"]
            key = "{}|{}|{}".format(mode, c["nope"], c["cfe"])
            lines.append("| {} | {} | {} | {} | {} | {} | {} | {}; {} | {}; {} |".format(
                fw, f["id"], mode, n["lambdas"], fmt_ratio(e, rep.get(key)) if e["status"] == PUBLISHED
                else fmt_ratio(e), fmt_x(floors), fmt_x(combinators), fmt_ns(u), fmt_ns(t),
                fmt_ns(nt - u), fmt_ns(kt - t)))
            total_rows += 1
            fam = families.setdefault(f["id"], [0, 0, []])
            fam[1] += 1
            fam[2].append((nt - u) - (kt - t))
            larger_multiple += combinators >= 1
            if nt - u < kt - t:
                adds_less += 1
                fam[0] += 1
            disagree += (nt - u < kt - t) == (combinators >= 1)
            if confirmed(e, rep.get(key)) and e["ratio"] < 1:
                lead, floor_ns = kt - nt, t - u
                leads.append({"where": "{} {} {}, {} lambdas".format(fw, f["id"], mode, n["lambdas"]),
                              "lead": lead, "floor": floor_ns, "combinators": lead - floor_ns,
                              "ns_floor": floor_ns > lead - floor_ns,
                              "ratio_floor": floors < 1 and (combinators >= 1
                                                             or deviation(floors) > deviation(combinators))})
    if leads:
        parts = ["{}: a {} ns lead, {} ns ({:.0%}) from the floors and {} ns ({:.0%}) from the combinators".format(
            x["where"], fmt_ns(x["lead"]), fmt_ns(x["floor"]), x["floor"] / x["lead"], fmt_ns(x["combinators"]),
            x["combinators"] / x["lead"]) for x in leads]
        summary = ("Of the {} published, reproduced comparisons in which NOPE on UniTask is faster than CFE on Task, the "
                   "lead comes mostly from UniTask's lower floor in {} when it is split in ns, and in {} when it is "
                   "split by ratio ({}). In ns: {}.".format(
                       len(leads), sum(x["ns_floor"] for x in leads), sum(x["ratio_floor"] for x in leads),
                       "the floors' factor further below 1 than the combinators', or the combinators' factor 1 or more",
                       "; ".join(parts)))
    else:
        summary = "No comparison with CFE on Task is published and reproduced in NOPE's favour in these runs."
    summary += (" Over all {} rows of the table, published or not: in ns, NOPE's combinators add less time over "
                "UniTask's floor than CFE's add over Task's in {} rows ({}); by ratio, NOPE takes a larger multiple of "
                "its own floor than CFE takes of its own in {} rows. The two views disagree in {} rows, because the "
                "same added time is a larger multiple of a lower floor.".format(
                    total_rows, adds_less, "; ".join("{} of {} {} rows, where NOPE's add {}".format(
                        v[0], v[1], k, added_range(v[2])) for k, v in sorted(families.items())),
                    larger_multiple, disagree))
    return lines, summary


def probe_table(runs):
    fw = sorted(runs)[0]
    a = runs[fw][0]
    lines = ["| Probe | Continuation resumes after | Code | Off the main thread | Process |", "|---|---|---|---|---|"]
    for p in a["probes"]:
        lines.append("| {} | {} | {} | {} of {} | {} |".format(p["id"], p["source"], p["code"], p["off_main"], p["trials"],
                                                               p["role"]))
    return lines


def by_kind(runs, kind):
    """The series of one kind ("coreclr" or "player"), in the page's order."""
    return {k: v for k, v in runs.items() if run_kind(v[0]) == kind}


def commit_package_version(commit, repo=REPO):
    """NOPE's package version from Packages/Unity-NOPE/package.json at commit, or None when git does not have it."""
    if not is_text(commit):
        return None
    rel = os.path.relpath(PACKAGE_JSON, REPO).replace(os.sep, "/")
    r = subprocess.run(["git", "-C", repo, "show", "{}:{}".format(commit, rel)], capture_output=True, text=True)
    if r.returncode != 0:
        return None
    try:
        version = json.loads(r.stdout).get("version")
    except ValueError:
        return None
    return version if is_text(version) else None


def nope_commits_text(runs, sizes):
    """Each measured commit with its package version (read from that commit's Packages/Unity-NOPE/package.json when git
    has it, else from the run's recorded nope_version, which came from the same file) and, when more than one commit is
    published, which series measured each."""
    groups = collections.OrderedDict()
    for name in runs:
        t = runs[name][0]
        full = measured_commit(t)
        entry = groups.setdefault(full[:12], {"full": full, "recorded": None, "labels": []})
        if entry["recorded"] is None and is_text(t["environment"].get("nope_version")):
            entry["recorded"] = t["environment"]["nope_version"]
        entry["labels"].append(runtime_label(t))
    for s in sizes:
        full = sizes_commit(s[0])
        entry = groups.setdefault(full[:12], {"full": full, "recorded": None, "labels": []})
        if entry["recorded"] is None and is_text(s[0]["environment"].get("nope_version")):
            entry["recorded"] = s[0]["environment"]["nope_version"]
        entry["labels"].append("code size" if len(sizes) == 1 else "code size ({})".format(size_place(s[0])))
    parts = []
    for short, entry in groups.items():
        version = commit_package_version(entry["full"]) or entry["recorded"]
        if len(groups) == 1:
            parts.append("commit {} (package version {})".format(short, version) if version else "commit " + short)
        else:
            who = "; ".join(entry["labels"])
            parts.append("commit {} (package version {}: {})".format(short, version, who) if version
                         else "commit {} ({})".format(short, who))
    if len(parts) <= 1:
        return parts[0] if parts else ""
    return ", ".join(parts[:-1]) + " and " + parts[-1]


def header(runs, cfg, records=None, sizes=None):
    """The page's header. With no player series and no sizes it is the CoreCLR edition's header, unchanged; the players
    and the sizes (#86 phase 3) add what they measured, where, and their runs."""
    coreclr, players = by_kind(runs, "coreclr"), by_kind(runs, "player")
    cfe = cfg["cfe"]
    first = runs[sorted(coreclr)[0]][0]["environment"]
    sizes = sizes or []
    dates = sorted({t["environment"]["date"] for pair in runs.values() for t in pair}
                   | {t["environment"]["date"] for s in sizes for t in s[:2]})
    lines = [
        "# NOPE and CSharpFunctionalExtensions, head to head",
        "",
        "<!-- Generated by dotnet/benchmarks/HeadToHead/tools/headtohead.py page from the tables in head-to-head/. "
        "Do not edit by hand. -->",
        "",
        "Measured by the head-to-head suite of #86 "
        "([dotnet/benchmarks/HeadToHead](../../dotnet/benchmarks/HeadToHead/README.md)) in runs of {}.".format(
            " and ".join(dates)),
        "",
        "- NOPE: the sources ({}) of {}, which also holds the suite.".format(
            first["nope_source"], nope_commits_text(runs, sizes)),
        "- CSharpFunctionalExtensions (CFE) {} by {}, {} license, <{}>; the {} asset of the NuGet package (content hash "
        "`{}`; `CSharpFunctionalExtensions.dll` SHA-256 `{}`){}.".format(
            cfe["version"], cfe["author"], cfe["license"], cfe["url"], first["cfe"]["asset"], cfe["content_hash"],
            first["cfe"]["dll_sha256"], "".join(sorted({
                "; in the Unity players its {} asset (SHA-256 `{}`)".format(t["environment"]["cfe"]["asset"],
                                                                         t["environment"]["cfe"]["dll_sha256"])
                for t, _ in players.values()})) + "".join(sorted({
                    "; in the code size builds{} its {} asset (SHA-256 `{}`)".format(
                        size_builds_of(s, sizes), s[0]["environment"]["cfe"]["asset"],
                        s[0]["environment"]["cfe"]["dll_sha256"]) for s in sizes}))),
        "- UniTask {} (NOPE's async rows and the hand-written UniTask twins){}{}.".format(
            first["unitask"], "".join(sorted({
                "; in the Unity players {}, the version their project resolved".format(
                    t["environment"]["unity_packages"].get("com.cysharp.unitask")) for t, _ in players.values()})),
            "".join(sorted({"; in the code size builds{} {}, the version their projects resolved".format(
                size_builds_of(s, sizes), s[0]["environment"]["unity_packages"]["base"].get("com.cysharp.unitask"))
                for s in sizes}))),
    ]
    if not players and not sizes:
        lines.append(
            "- Runtimes in this edition: CoreCLR {}. The Unity 6 players (Mono, IL2CPP Release) run the suite by "
            "dispatch (#86 phase 2) and are not published here yet. {} {}".format(
                ", ".join("{} ({})".format(fw, runs[fw][0]["environment"]["runtime"]["description"])
                          for fw in sorted(coreclr)), PHASE_2B, workstation_pending()))
    else:
        lines.append(
            "- Runtimes in this edition: CoreCLR {}{}{}. {}".format(
                ", ".join("{} ({})".format(fw, runs[fw][0]["environment"]["runtime"]["description"])
                          for fw in sorted(coreclr)),
                "; Unity players: " + "; ".join("{} {} player, {}".format(
                    unity_label(t["environment"]["runtime"]["unity_version"]),
                    player_backend(t["environment"]["runtime"]), series_place(t))
                    for t, _ in players.values()) if players else "",
                "; code size: IL2CPP players at Managed Stripping Level Minimal and High of {} (section \"Code "
                "size\")".format(" and of ".join(size_place(s[0]) for s in sizes)) if sizes else "",
                page_scope(players, sizes)))
    lines.append("- Machines: {}.".format("; ".join(
        "{}: {}".format(runtime_label(runs[name][0]), web_machine(runs[name][0])) if web_target(runs[name][0]) else
        "{}: {} {}, {} cores, {}, {}".format(runtime_label(runs[name][0]), runs[name][0]["environment"]["machine"]["cpu"],
                                             runs[name][0]["environment"]["runtime"]["arch"],
                                             runs[name][0]["environment"]["machine"]["cores"],
                                             runs[name][0]["environment"]["runtime"]["os"],
                                             runs[name][0]["environment"]["machine"]["host"]) for name in runs)
        # A workstation's size series names its machine as well; CI's size builds do not depend on the runner's CPU
        # (#220 review, N3).
        + "".join("; code size ({}): {}".format(size_place(s[0]), s[0]["environment"]["machine"]["cpu"])
                  for s in sizes if workstation(s[0]))))
    lines.append(
        "- Runs: every run dispatched on the commit, in dispatch order, with its CPU model. Each {} publishes the first "
        "CPU model to reach two runs: the first as run 1, the second as the reproduction.{} {}.".format(
            "framework" if not players else "framework and player series",
            " A workstation series lists the runs its operator reported, in the order they started, and picks its "
            "two runs by its own rule (\"Workstation runs\", below)." if any(
                workstation(t) for t, _ in players.values()) else "",
            "; ".join("{}: {}".format(runtime_label(runs[name][0]), run_list(runs[name], (records or {}).get(name)))
                      for name in runs)))
    if any(workstation(t) for t, _ in players.values()):
        lines.append(WORKSTATION_RUNS.format(limit=LOCAL_LOAD_LIMIT, gap=WORKSTATION_GAP_S // 60))
    for s in sizes:
        lines.append(
            "- Code size runs ({}): {}; the first two without problems are run 1 and run 2, and every run without "
            "problems built the same bytes{}: {}.".format(
                size_place(s[0]),
                "every size run its operator reported making of the commit (`headtohead.py sizes-local`), in the order "
                "they started, each building every configuration from an empty Library" if workstation(s[0]) else
                "every size run dispatched on the commit, in dispatch order",
                " (a size is not a timing, so the machine's load is no part of this rule)" if workstation(s[0]) else "",
                size_run_list(s)))
    # #215 review (Neon N5): the size builds are desktop builds too. #214: a WebGL series says what it measured.
    web = {name: pair for name, pair in players.items() if web_target(pair[0])}
    desktop = {name: pair for name, pair in players.items() if name not in web}
    built = [x for x in ("Unity players on " + ", ".join(sorted({platform_label(t) for t, _ in desktop.values()}))
                         if desktop else None,
                         "IL2CPP code size builds for " + ", ".join(sorted({
                             PLATFORMS.get(s[0]["environment"]["target"], s[0]["environment"]["target"])
                             for s in sizes})) if sizes else None) if x]
    lines += [
        "- Desktop CoreCLR only: nothing here is a claim about Android, iOS or WebGL." if not players and not sizes else
        "- Desktop only (CoreCLR{}): nothing here is a claim about Android, iOS or WebGL (#214).".format(
            "".join(", " + x for x in built[:-1]) + (", and " + built[-1] if built else "")) if not web else
        "- Desktop (CoreCLR{}) and WebGL: {}. Nothing here is a claim about Android, iOS, another browser or a "
        "browser on another machine (#214).".format(
            "".join(", " + x for x in built[:-1]) + (", and " + built[-1] if built else ""),
            "; ".join(web_scope(t) for t, _ in web.values())),
        "",
    ]
    return lines


def web_scope(t):
    """What a WebGL series measured, as the header's limit says it (#214)."""
    rt = t["environment"]["runtime"]
    return ("the {} {} player's WebAssembly in {} on a CI runner's {} (Linux x64), software WebGL, one thread"
            .format(unity_label(rt["unity_version"]), rt["scripting_backend"], browser_label(t),
                    short_cpu(t["environment"]["machine"]["cpu"])))


WORKSTATION_RUNS = (
    "- Workstation runs (#86 phase 3b): a player series marked \"workstation\" ran on one machine by hand "
    "(`headtohead.py local`), not in CI. Its list of runs is the one its operator reported making of the commit: no CI "
    "records it. Run 1 is the first run without problems; run 2 is the first later run of the same build (the same "
    "players' DLLs) that started {gap} min or more after run 1 ended. A run is not publishable when the tree had "
    "uncommitted changes, or when the machine's 1-minute load average went above {limit} while it lasted; such a run "
    "is listed with that problem and not averaged with the others.")


def page_scope(players, sizes):
    """What the page does not publish yet, once it publishes players or sizes (#86 phase 3)."""
    parts = []
    if not players:
        parts.append("The Unity players run the suite by dispatch (#86 phase 2) and are not published here yet.")
    if not sizes:
        parts.append("The code size of each library per IL2CPP stripping level (Minimal, High) is measured by "
                     "dispatch and not published here yet.")
    systems = sorted({platform_label(t) for t, _ in players.values()})
    assets = {t["environment"]["cfe"]["asset"] for t, _ in players.values()}
    parts.append("Not published here: each player build run at 1,024 operations per frame as well (players-frames); "
                 "{}IL2CPP's Master configuration and code generation for size; players on any system but {}.".format(
                     "CFE's ValueTask rows in the players that load its netstandard2.0 asset (it has none); "
                     if PLAYER_CFE_ASSET in assets or not players else "",
                     " and ".join(systems) or "Linux x64"))
    pending = workstation_pending(players, sizes)
    if pending:
        parts.append(pending)
    return " ".join(parts)


def workstation_pending(players=None, sizes=None):
    """What #221 publishes after 1.7.0 that the page does not have yet: the page says it is pending (#225 review N4).
    Until a workstation's series is published, that is all of it; then the workstation's players it has not, and
    Unity 7's code sizes unless it has them (#220 review, N2). None once it has all of it."""
    have = {(unity_major(t["environment"]["runtime"]["unity_version"]) >= UNITY7_MAJOR, t["config"])
            for t, _ in (players or {}).values() if workstation(t)}
    sizes = sizes or []
    timed = " and ".join(label.format(" and ".join(names)) for label, names in (
        (label, [name for u7, config, name in WORKSTATION_PLAYERS if u7 == major and (u7, config) not in have])
        for major, label in ((True, "Unity 7 (" + UNITY7 + ", an alpha; {})"),
                             (False, "Unity 6 (" + P.UNITY_VERSION + "; {})"))) if names)
    pending = ["the timed players on {}, {}".format(
        "the workstation" if have or any(workstation(s[0]) for s in sizes) else "a macOS arm64 workstation", timed)
               ] if timed else []
    if not any(unity_major(s[0]["environment"]["unity_version"]) >= UNITY7_MAJOR for s in sizes):
        pending.append("Unity 7's code sizes")
    return "Pending (#{}): {}.".format(WORKSTATION_ISSUE, ", and ".join(pending)) if pending else None


def size_run_list(sizes):
    """The runs of one size series for the header: a CI run links to its page; a workstation's run (#86 phase 3b) has
    none, so when it started stands in."""
    a, _, record = sizes
    g = a["environment"].get("github") or {}
    role = {RUN1: "run 1, published on {}", RUN2: "run 2", UNUSED: "not used"}
    out = []
    for r in record["runs"]:
        start = ("{} UTC".format(r["started"].replace("T", " ").rstrip("Z")) if utc_stamp(r.get("started")) else
                 "at a time not recorded")
        link = ("workstation run {} (started {})".format(r["run_id"], start) if r["event"] == WORKSTATION_EVENT else
                "[run {}]({}/{}/actions/runs/{})".format(r["run_id"], g.get("server_url"), g.get("repository"),
                                                        r["run_id"]))
        text = "{}, {}".format(link, role[r["role"]].format(r["date"]))
        if r["problems"]:
            text += " (not publishable: {})".format(r["problems"][0].splitlines()[0])
        out.append(text)
    return ", ".join(out)


def run_list(pair, record):
    """The runs of one framework for the header: each with its CPU model and its role."""
    def link(r):
        if r["event"] == WORKSTATION_EVENT:
            # #86 phase 3b: a workstation's run has no page to link; when it ran and the load it saw stand in.
            # A run with problems may lack any of them (#219 review, B4); one that ran over midnight (UTC) names both
            # dates (N4).
            if not (utc_stamp(r.get("started")) is not None and utc_stamp(r.get("finished")) is not None
                    and is_number(r.get("load_peak"))):
                return "workstation run {}".format(r["run_id"])
            start, end = (r[k].replace("T", " ")[:-1] for k in ("started", "finished"))
            return "workstation run {} ({} to {} UTC, load average at most {:.2f})".format(
                r["run_id"], start, end[11:] if end[:10] == start[:10] else end, r["load_peak"])
        g = pair[0]["environment"].get("github") or {}
        return "[run {}]({}/{}/actions/runs/{})".format(r["run_id"], g.get("server_url"), g.get("repository"),
                                                       r["run_id"])
    role = {RUN1: "run 1, published on {}", RUN2: "the reproduction", UNUSED: "not used"}
    out = []
    for r in record["runs"] if record else [run_record(pair[0], RUN1), run_record(pair[1], RUN2)]:
        text = "{} ({}), {}".format(link(r), short_cpu(r["cpu"]), role[r["role"]].format(r["date"]))
        if r["problems"]:
            text += " (not publishable: {})".format(r["problems"][0].splitlines()[0])
        out.append(text)
    return ", ".join(out)


RULES = """## How to read the tables

- Every number is a time per operation (one purchase or one lookup; a call runs 1024) or bytes per operation.
- **Shared-process mixed** mode runs every row of one library in one process: two scenario orders, the two libraries
  alternating which goes first, {passes} pass(es), so {procs} processes per library. A row's time is the median of its
  processes' medians; "min" is the smallest time any process saw; "±" is the spread, the larger of the distance from
  the median to the minimum and half the range of the processes' medians, relative to the median. Every call site
  runs next to the others, as in a game.
- **Isolated** mode is BenchmarkDotNet, one process per row (three launches, the median of their medians; "min" is
  BenchmarkDotNet's smallest iteration): each combinator sees one call site, the JIT's best case. One invocation per
  family and library, the libraries alternating which goes first from one family to the next (NOPE first for the
  first family, CFE first for the second, and so on), so a family's two libraries run a minute apart at most. Both
  modes are shown; neither is the summary of the other.
- **B/op** is exact: allocated bytes over 64 calls, counted twice (a run whose two counts differ is not published),
  dynamic PGO off (as in the regression suite). The checksums of the timing processes are checked in mixed mode;
  BenchmarkDotNet reports none.
- A row is **marked** (no ratio) when its median is more than 1.25 times its minimum or half the range of its
  processes' medians is more than 25% of its median ("wide"), or, in mixed mode, when its two scenario orders' medians
  differ by more than 25% ("orders"). A marked mixed row also shows the median of each scenario order: a row that a
  process runs late can take longer than the same row run early.
- How far a ratio is from 1 counts the same both ways: 0.80× and 1.25× are both 25% away.
- **× hand** is a row's time over the hand-written twin of the same task type in the same process. A ratio is shown
  only when it is further from 1 than the larger spread of its two rows; else it reads "within spread".
- **NOPE's time over CFE's** compares two processes. Both run the same hand-written twins, and the twins' ratio
  (NOPE's process over CFE's) is shown next to every comparison. The ratio is shown only when the twins agree within
  their spread and the ratio is further from 1 than the rows' spread plus the twins' own distance from 1, so that a
  bias of one process cannot make a ratio. Else the cell reads "not comparable (processes disagree)", "marked (twin)"
  (a twin is marked itself), "marked" or "within spread and twins", with the raw ratio. Below 1 NOPE is faster, above
  1 CFE is faster.
- **Async rows** compare whole stacks: each library on the task type it is built for, NOPE on UniTask, CFE on Task and
  on ValueTask (CFE cannot run on UniTask). The Task and ValueTask drivers remove the `SynchronizationContext` while
  they run (positioning.md 8.2, trap 3), so continuations run inline: the best case for Task. A leaf step that
  suspends awaits a pooled `AutoResetUniTaskCompletionSource` (UniTask), a new `TaskCompletionSource<bool>` (Task; it
  allocates) or one of four reusable `IValueTaskSource` objects (ValueTask; no allocation), and the driver completes
  it on the same thread. The hand-written twins of each task type use the same leaves, so part of a gap between NOPE
  on UniTask and CFE on Task is the task types' own floors; section "Async: the task types' floors" separates the two.
- Each published ratio was measured in two CI runs on the same CPU model. It is published only when the second run
  publishes it too, on the same side of 1 and within 10%: "(reproduced)". Otherwise the cell reads "not reproduced"
  with both runs' values and why (moved more than 10%, on the other side of 1, or withheld in run 2), and no summary
  on this page quotes it. The tables show the first run.
- The header lists every run dispatched on the commit. Where a run not used puts a published comparison on the other
  side of 1, the cell names the CPU model of runs 1 and 2 and lists what each run not used measured, with its CPU
  model ("in the runs not used"): there the side of 1 depends on the run and the machine it drew.
"""


PLAYER_RULES = """- **Unity players** (#86 phase 3) run every row of one library in one player process, frame-sliced (at most
  {frames:,} operations per frame, the player loop running between slices): shared-process mixed mode only, as a player
  has no isolated mode. A player series is one Unity version, backend and platform; its two runs are dispatched on
  the commit and drew one CPU model, as the CoreCLR runs do, and a ratio is published only when run 2 reproduces it.
  No time or ratio of a player is compared with another series'.{workstation} The players cannot count allocated
  bytes: "Heap B/op, GC off" is the heap's growth per operation with automatic collection off, shown only for a
  process whose four calibration allocations of known size read within 1 B/op of their sizes; "heap growth" tells 0 B
  from allocating.
"""


# #214: what a WebGL series is, in the rules of the players.
WEB_RULE = (" A WebGL series ran its players' WebAssembly in headless Chrome on a CI runner, served from the runner, one "
            "browser per launch, the frames uncapped (setImmediate, not the screen's refresh): its own series, whose "
            "ratios are never set against a desktop series'. A browser gives a player no threads, so a WebGL series has "
            "no thread-affinity probes.")
WEB_GC_RULE = (" Nor can a WebGL player turn automatic collection off (setting `GarbageCollector.GCMode` throws), so a WebGL "
               "series' \"Heap B/op, GC off\" column is withheld.")


def gc_off_never_applied(tables):
    """Whether a player run's processes could not turn automatic collection off in any measurement (#214: WebGL)."""
    gc = tables.get("gc_off") or {}
    return bool(gc) and not all((gc.get(role) or {}).get("mode_applied", True) for role in ROLES)


def page_text(runs, cfg, not_measured, records=None, sizes=None):
    coreclr, players = by_kind(runs, "coreclr"), by_kind(runs, "player")
    if not coreclr:
        raise GateError("docs/benchmarks/head-to-head has no tables yet (publish RUN1 RUN2)")
    first = coreclr[sorted(coreclr)[0]][0]["environment"]
    lines = header(runs, cfg, records, sizes)
    lines.append(RULES.format(passes=first["passes"], procs=4 * first["passes"]))
    if players:
        # Every published player run is at PLAYER_FRAMES (player_unpublishable; #215 review, Neon B2).
        lines.append(PLAYER_RULES.format(
            frames=PLAYER_FRAMES,
            workstation=(" A workstation's series ran on one machine by hand, and its two runs measured one build an "
                         "hour or more apart (header, \"Workstation runs\")." if any(
                             workstation(t) for t, _ in players.values()) else "") + (WEB_RULE if any(
                                 web_target(t) for t, _ in players.values()) else "") + (WEB_GC_RULE if any(
                                     web_target(t) and gc_off_never_applied(t) for t, _ in players.values()) else "") + (
                " Unity 7's CoreCLR player cannot turn automatic collection off (setting `GarbageCollector.GCMode` "
                "throws), so its \"Heap B/op, GC off\" column is withheld." if any(
                    t["config"] == "unity7-coreclr" for t, _ in players.values()) else "")))
    lines += ["## Where CFE is as good or better", "",
              "As measured: every comparison with at least one cell where CFE is as good or better. A time cell leans to "
              "CFE when CFE is faster in a published, reproduced ratio (**CFE faster**); when the difference is within "
              "the spread (\"no difference beyond the spread\"); when the rules withhold the ratio (\"withheld\", with "
              "the reason and the raw value) and its raw value is 1 or more, or below 1 but within its own spread "
              "(\"within its spread: no lead either way\"); or when run 2 measured 1 or more where run 1's ratio did "
              "not reproduce. A B/op cell leans to CFE when CFE allocates no more than NOPE. The other cells of a "
              "listed comparison say what they are: \"NOPE faster\" is a published, reproduced ratio below 1, and "
              "\"withheld\" with a raw value below 1 and no spread note is NOPE ahead beyond the spread but not "
              "published. \"In the runs not used\" follows a published comparison that one of the other runs dispatched "
              "on the commit puts on the other side of 1." + (
                  " A player's row has no isolated time, and its B/op cell is the heap B/op with collection off where "
                  "both processes are calibrated, else whether each heap grew." if players else ""), ""]
    lines += better_for_cfe(runs, records) or ["Nowhere in these runs."]
    held = held_lines(players)
    if held:
        lines += [""] + held
    sizes = sizes or []
    size_lines = [x for s in sizes for x in size_cfe_lines(s[0])]
    if size_lines:
        lines += [""] + size_lines
    lines += [""] + affinity_lines(runs)
    lines += ["", "Not measured by this suite:", "", not_measured.strip(), ""]
    floors, summary = async_floor_lines(coreclr)
    lines += ["## Async: the task types' floors", "",
              "Each async comparison with CFE on Task, split two ways. By ratio, into two factors that multiply back "
              "to it: the floors of the two task types (the hand-written UniTask twin of NOPE's process over the "
              "hand-written Task twin of CFE's process) and the combinators (what NOPE takes over its UniTask twin, "
              "over what CFE takes over its Task twin). In ns, into two differences that add up to CFE's time minus "
              "NOPE's: the twins' times, and what each library adds over its own twin. The two views can disagree, "
              "because the same added time is a larger multiple of a lower floor. All of these are raw medians, for "
              "reading the comparison; the comparison itself follows the rules above." + (
                  " CoreCLR here; each player's section splits its own comparisons the same way." if players else ""),
              ""]
    lines += floors + ["", summary, ""]
    lines += ["## Thread affinity", "",
              "Where the code after an awaited step resumes, when the step completes on a thread-pool thread and the "
              "caller ran on a single-threaded main-thread context (as in Unity). {} trials each; measured once, on "
              "CoreCLR {}. The hand-written rows show what the task type does by itself; where a library's row differs "
              "from the hand-written row of its task type, the library made the difference. {}".format(
                  " or ".join(str(n) for n in sorted({p["trials"] for p in coreclr[sorted(coreclr)[0]][0]["probes"]})),
                  sorted(coreclr)[0],
                  "The Unity players run the same probes on their own main thread: each player's section ends with "
                  "its run 1's." if players else
                  "The Unity players run the same probes on their own main thread (phase 2b, by dispatch); they are "
                  "not published here yet."), ""]
    lines += probe_table(coreclr) + [""]
    for fw in sorted(coreclr):
        a, b = runs[fw]
        lines.append(markdown(a, reproduction(a, b), record=(records or {}).get(fw)))
    for name, (a, b) in players.items():
        lines.append(player_markdown(a, "##", reproduction(a, b), (records or {}).get(name), run2=b))
    for s in sizes:
        lines.append(size_markdown(s[0], "##", s))
    lines += ["## Data", "",
              "The tables of each run (`head-to-head/coreclr-<framework>-run1.json`, the reproduction `run2`) and every "
              "process's time (`head-to-head/samples.csv`)." + (
                  " Each player series has its own (`head-to-head/<series>-run1.json`, `run2`; its series in the "
                  "framework column of `samples.csv`)." if players else "") + (
                  " The sizes: {}.".format("; ".join(
                      "`head-to-head/{0}-run1.json`, `{0}-run2.json` and the list of size runs, `{0}-runs.json`".format(
                          size_series(s[0])) for s in sizes)) if sizes else ""), ""]
    return "\n".join(lines).rstrip() + "\n"


def size_builds_of(s, sizes):
    """The words that name size series s in the header's CFE and UniTask lines: its place when the page has several."""
    return " of {}".format(size_place(s[0])) if len(sizes) > 1 else ""


def size_cfe_lines(t):
    """The code-size results where CFE adds no more than NOPE (#86 phase 3): per stripping level, what each adds over
    base, the hand-written configuration without a library."""
    out = []
    for level in SIZE_LEVELS:
        d = {x["config"]: x for x in t["levels"][level]["deltas"] if x["against"] == "base"}
        n, k = d["nope"], d["cfe"]
        if k["sections"] <= n["sections"] or k["code"] <= n["code"]:
            out.append("- Code size (IL2CPP, {}, Managed Stripping Level {}; section \"Code size\"): over the same "
                       "player without a library, CFE adds {} of sections ({} of code), NOPE {} ({} of code)."
                       .format(size_place(t), level.capitalize(), fmt_size(k["sections"]), fmt_size(k["code"]),
                               fmt_size(n["sections"]), fmt_size(n["code"])))
    return out


def samples_csv(runs):
    buf = io.StringIO()
    w = csv.writer(buf, lineterminator="\n")
    w.writerow(["framework", "run", "github_run", "mode", "process", "row", "sample", "time_ns"])
    for name in runs:
        for k, t in enumerate(runs[name], 1):
            run_id = (t["environment"].get("github") or {}).get("run_id") or ""
            for f in t["families"]:
                for r in f["rows"]:
                    for mode in TIMED:
                        for role, s in (r.get(mode) or {}).items():
                            for j, v in enumerate(s["samples_ns"], 1):
                                w.writerow([name, k, run_id, mode, role, r["id"], j, repr(v)])
    return buf.getvalue()


def read_not_measured(path=NOT_MEASURED):
    with open(path, encoding="utf-8") as fh:
        return fh.read()


def page_files(cfg, runs, records, data_dir=DATA, page_path=PAGE, sizes=None):
    """{path: text} of the page and samples.csv for the given runs and lists and size series (the committed ones when
    sizes is None), each checked as publish and sizes-publish check it."""
    for name, (a, b) in runs.items():
        check_publishable(a, b, cfg)
        check_selection(a, b, records[name])
    sizes = data_sizes(data_dir) if sizes is None else sizes
    for s in sizes:
        check_sizes_publishable(s[0], s[1], cfg)
        check_sizes_selection(*s)
    return {page_path: page_text(runs, cfg, read_not_measured(), records, sizes),
            os.path.join(data_dir, SAMPLES_CSV): samples_csv(runs)}


def write_files(want):
    for path, text in want.items():
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8", newline="\n") as fh:
            fh.write(text)
        print("wrote " + os.path.relpath(path, REPO))


def page(args, data_dir=DATA, page_path=PAGE):
    cfg = load_catalogue()
    runs = data_runs(data_dir)
    want = page_files(cfg, runs, data_records(runs, data_dir), data_dir, page_path)
    if args.check:
        stale = []
        for path, text in want.items():
            try:
                with open(path, encoding="utf-8", newline="") as fh:
                    have = fh.read().replace("\r\n", "\n")
            except OSError:
                have = None
            if have != text:
                stale.append(os.path.relpath(path, REPO))
        if stale:
            raise GateError("{} differ from what the committed tables give: run headtohead.py page".format(
                ", ".join(stale)))
        print("the page and samples.csv match the committed tables")
        return 0
    write_files(want)
    return 0


def publish(args, data_dir=DATA, page_path=PAGE):
    """Writes the two runs, their list, the page and samples.csv: only once all of them are made, so that a run the
    page refuses leaves no file behind (#219 review, B4)."""
    cfg = load_catalogue()
    a, b = timed_pair(args.run1, args.run2)
    check_publishable(a, b, cfg)
    record = runs_record(a, b, [require_timed(load(path), path) for path in getattr(args, "also", None) or []])
    check_selection(a, b, record)
    name = series(a)
    runs = data_runs(data_dir)
    records = data_records(runs, data_dir)
    runs[name], records[name] = (a, b), record
    order = [n for n in FRAMEWORKS if n in runs] + player_order(n for n in runs if n.startswith("player-"))
    runs = {n: runs[n] for n in order}
    want = {}
    for part, data in (("run1", a), ("run2", b), ("runs", record)):
        buf = io.StringIO()
        dump(data, buf)
        want[os.path.join(data_dir, "{}-{}.json".format(data_name(name), part))] = buf.getvalue()
    want.update(page_files(cfg, runs, records, data_dir, page_path))
    write_files(want)
    return 0


# ---------------------------------------------------------------------------------------------------- CFE's pin

def nuget_cache():
    root = os.environ.get("NUGET_PACKAGES")
    if root:
        return root
    r = subprocess.run(["dotnet", "nuget", "locals", "global-packages", "--list"], capture_output=True, text=True,
                       env=dict(os.environ, DOTNET_CLI_UI_LANGUAGE="en"))
    m = re.search(r"global-packages:\s*(\S.*)$", r.stdout.strip())
    if r.returncode != 0 or not m:
        raise GateError("cannot find the NuGet cache (dotnet nuget locals global-packages --list)")
    return m.group(1).strip()


def cfe_pin(args):
    """Writes the pinned package's content hash (the lock file's, which the cache must agree with) and the SHA-256 of
    its DLLs into catalogue.json."""
    import hashlib
    cfg = load_catalogue()
    pin = props_cfe_version()
    lock = lock_package(cfg["cfe"]["package"])
    if lock["version"] != pin:
        raise GateError("the lock file resolves CFE {}, Directory.Packages.props pins {}: restore first".format(
            lock["version"], pin))
    folder = os.path.join(nuget_cache(), cfg["cfe"]["package"].lower(), pin)
    meta = load(os.path.join(folder, ".nupkg.metadata"), "the cache's .nupkg.metadata")
    if meta.get("contentHash") != lock["content_hash"]:
        raise GateError("the NuGet cache holds CFE {} with content hash {}, the lock file {}".format(
            pin, meta.get("contentHash"), lock["content_hash"]))
    hashes = {}
    for asset in sorted(set(CFE_ASSET.values()) | {"netstandard2.0"}):
        with open(os.path.join(folder, "lib", asset, cfg["cfe"]["package"] + ".dll"), "rb") as fh:
            hashes[asset] = hashlib.sha256(fh.read()).hexdigest()
    cfg["cfe"].update(version=pin, content_hash=lock["content_hash"], dll_sha256=hashes)
    with open(CATALOGUE_JSON, "w", encoding="utf-8", newline="\n") as fh:
        dump(cfg, fh)
    print("catalogue.json pins CFE {}: {}".format(pin, ", ".join("{} {}".format(a, h[:12]) for a, h in hashes.items())))
    return 0


CFE_NUGET_INDEX = "https://api.nuget.org/v3-flatcontainer/{}/index.json"


def cfe_latest(args):
    """The newest stable CFE on NuGet against the pin: exit 0 when they are the same, 1 when not, 2 when NuGet cannot
    be read or its answer has no stable version (#213: the release tooling then says "unknown", never "current")."""
    cfg = load_catalogue()
    pinned = cfg["cfe"]["version"]
    url = CFE_NUGET_INDEX.format(cfg["cfe"]["package"].lower())
    try:
        with urllib.request.urlopen(url, timeout=30) as r:
            versions = json.load(r)["versions"]
        # The review of #246: a dict or a string iterates too, and int() takes "+3", "3_8", " 3\n" and non-ASCII digits.
        if not isinstance(versions, list) or not all(isinstance(v, str) for v in versions):
            raise TypeError("versions is not a list of strings")
        stable = [v for v in versions if "-" not in v]
        odd = [v for v in stable if not re.fullmatch(r"[0-9]+(?:\.[0-9]+)+", v)]  # [0-9]: ASCII digits only
        if odd:
            raise ValueError("not a version: {!r}".format(odd[0]))
        newest = max(stable, key=lambda v: tuple(int(x) for x in v.split(".")))  # ValueError: no stable version
    except (OSError, ValueError, KeyError, TypeError, RecursionError, http.client.HTTPException) as e:
        # URLError and timeouts are OSError; RecursionError: JSON nested too deeply.
        print("CFE on NuGet: unknown ({} could not be read: {}: {}); pinned: {}".format(
            url, type(e).__name__, str(e).splitlines()[0][:200] if str(e) else "", pinned))
        return 2
    print("CFE on NuGet: {}; pinned: {}{}".format(
        newest, pinned, "" if newest == pinned else " (update Directory.Packages.props, restore, then cfe-pin)"))
    return 0 if newest == pinned else 1


# ---------------------------------------------------------------------------------------------------- the players

# The Unity players of the head-to-head (#86 phase 2): the regression suite's players (../Regression/Player, #97) with
# this suite's two variants. players.py generates the project, builds and launches them; this script gives them the
# variants, CFE and the plan, and reads what they measured.
PLAYER_CONFIGS = ("mono", "il2cpp-release", "unity7-coreclr")
# The variants as Unity compiles them: netstandard2.1, Unity's profile (Variants/HeadToHead.targets), which resolves
# CFE's netstandard2.0 asset: it has no ValueTask API, so the rows that need H2H_CFE_VALUETASK are not built.
PLAYER_FRAMEWORK = "netstandard2.1"
# The global properties of that evaluation. H2HPlayer=true adds H2H_AWAITABLE (and NOPE_AWAITABLE to NOPE's variant):
# the rows on Unity's Awaitable, which compile only against UnityEngine (ROW_DEFINES).
PLAYER_PROPERTIES = ("TargetFramework=" + PLAYER_FRAMEWORK, "H2HPlayer=true")
PLAYER_CFE_ASSET = "netstandard2.0"
# Unity 7 (7000.x, an alpha) compiles a player's C# against .NET, not .NET Standard 2.1, and loads CFE's net8.0 asset,
# which has the ValueTask API: its players build CFE's ValueTask rows, as round 1 did
# (docs/design/experiments/positioning/unity/_common.sh). The variants are evaluated for net8.0 there, which also sets
# H2H_CFE_VALUETASK (Variants/H2HCfe).
UNITY6_MAJOR = 6000
UNITY7_MAJOR = 7000
UNITY7_FRAMEWORK = "net8.0"
# The backends whose players are built without stripping (RegressionPlayerBuild.cs: Disabled but for IL2CPP), so they
# hold CFE's DLL byte for byte.
UNSTRIPPED = ("Mono", "CoreCLR")
# Operations per frame of the frame-sliced mode (Regression/Player/Runtime/FrameSliced.cs). UniTask returns its pooled
# runners at the end of a frame (#202), so a player that runs a pass in one frame measures a pool that never refills;
# the players of this suite always run frame-sliced. 4096 rather than positioning's 1024 (its PlayerRunner): the first
# work after a frame boundary runs slower (the player loop between slices evicts what the row had warmed), and a slice
# of one 1024-operation call felt it (README, "Players"); four calls per slice make that cost a quarter as large, and
# the pools still refill every frame.
PLAYER_FRAMES = 4096
PLAYER_PROJECT = os.path.join(SUITE, "obj", "Unity")
PLAYER_KIND = "head-to-head player"
# This suite's own player mode (Player/HeadToHeadPlayer.cs, #86 phase 2b): the thread-affinity probes on the player's real
# main thread. players-setup copies the folder into the players' project beside the regression suite's player.
PLAYER_H2H_SRC = os.path.join(SUITE, "Player")
PLAYER_H2H_FOLDER = "HeadToHeadPlayer"
PROBE_STATES = ("pending", "done", "failed", "refused", "skipped")
# The SynchronizationContext Unity installs on a player's main thread, and on no other thread: the probes' continuations
# must have had it to resume on (HeadToHeadPlayer.cs records SynchronizationContext.Current where the probes start).
PROBE_CONTEXT = "UnityEngine.UnitySynchronizationContext"
# Heap bytes per operation with automatic collection off (Regression/Player/Runtime/FrameSliced.cs, GcOff): a process's
# column is published in a run's tables only when each of these allocations of known size (FrameSliced.cs,
# GcOffCalibration) read within GC_OFF_TOLERANCE bytes per operation of it in that process. The sizes are this report's,
# not the player's: a verify file whose calibration is not these four is refused.
GC_OFF_CALIBRATION = {"gc_off.none": 0, "gc_off.longs3": 48, "gc_off.refs3": 48, "gc_off.longs7x2": 160}
GC_OFF_TOLERANCE = 1.0
# What the players do not measure yet (#86 phase 2b, and beyond it), as the page says so: it never implies they were
# measured.
PHASE_2B = ("Phase 2b: the players also run rows on Unity's Awaitable with a hand-written Awaitable twin (players only: "
            "the API does not compile on CoreCLR); a dispatch with frames_compare runs each build at 1,024 and at 4,096 "
            "operations per frame (players-frames); the players measure heap bytes per operation with automatic "
            "collection off, behind a calibration check, and thread affinity on their own main thread; and a dispatch "
            "with sizes measures the code size of each library per IL2CPP stripping level (Minimal, High). None of these "
            "is published here yet. Nor do the players measure yet: desktop arm64 or any system but Linux x64, IL2CPP's "
            "Master configuration or code generation for size, and CFE's ValueTask rows (its netstandard2.0 asset has "
            "none).")


def phase_2b_note(tables):
    """PHASE_2B for one run's players: what they do not measure yet depends on the system and the CFE asset they load
    (#218 review, Neon N2)."""
    nor = ["IL2CPP's Master configuration or code generation for size"]
    if platform_label(tables) == "Linux x64":
        nor.insert(0, "desktop arm64 or any system but Linux x64")
    if tables["environment"]["cfe"].get("asset") == PLAYER_CFE_ASSET:
        nor.append("CFE's ValueTask rows (its netstandard2.0 asset has none)")
    head = PHASE_2B.split(" Nor do the players measure yet: ")[0]
    return "{} Nor do the players measure yet: {}.{}".format(head, ", ".join(nor[:-1]) + ", and " + nor[-1]
                                                              if len(nor) > 2 else " or ".join(nor) if len(nor) == 2
                                                              else nor[0],
                                                              " These WebGL players do not probe: {}.".format(
                                                                  WEB_NO_PROBES) if web_target(tables) else "")


# Every player ratio comes from one run: players-report applies the rules of a run (spread, orders, twins), not
# reproduction, the pairing of CPU models or the run list, so none is published (README, "Players").
PLAYER_ONE_RUN = "One run; not reproduced: no ratio here is published."
# A player series on the page (#86 phase 3): run 1's tables, every published ratio judged by run 2.
PLAYER_TWO_RUNS = ("Run 1 of the series' two runs on one CPU model (the header lists every run). A ratio is published "
                   "only when run 2 publishes it too, on the same side of 1 and within 10%: \"(reproduced)\"; else the "
                   "cell says why not, with both runs' values.")
# Families a backend's tables withhold whatever their statistics say, until a run explains them. IL2CPP's A.suspended:
# its UniTask rows are out of line with Mono's on the same suite (PR #205 review), and IL2CPP returns UniTask's pooled
# runners in the player loop, untimed; a run at 1,024 and at 4,096 operations per frame from one IL2CPP build comes
# first (phase 2b).
HELD_FAMILIES = {("IL2CPP", "A.suspended"): (
    "Withheld on IL2CPP whatever the statistics say: IL2CPP returns UniTask's pooled runners in the player loop, "
    "between the timed slices, and these UniTask rows are out of line with Mono's. A run at 1,024 and at 4,096 "
    "operations per frame from one IL2CPP build must explain them first (phase 2b).")}
HEAP_GROWTH = ("Heap growth is 0 B, or B/op when no collection ran while it was measured, or else the number of "
               "collections. Collection counts follow each process's heap policy (the collector also runs between "
               "slices) and are not comparable across processes, not even for the same twin: only 0 B against "
               "allocating means something.")
# The NuGet packages of the variants that have a Unity package (players.py UNITY_PACKAGES): the players' manifest.json.
PLAYER_PACKAGES = ("UniTask",)
# What a builder may add to that manifest.json: game-ci adds Unity's Linux build toolchain (no code of the players).
BUILD_TOOLCHAIN = re.compile(r"^com\.unity\.toolchain\.")


def unity_major(version):
    """The major version of a Unity version ("6000.0.85f2": 6000); GateError for anything else."""
    # #218 review (Neon N5): the whole text, which names a folder under obj/Local.
    m = re.fullmatch(r"(\d+)\.\d+\.\d+(?:[abfp]\d+)?", version) if is_text(version) else None
    if not m:
        raise GateError("{!r} is not a Unity version".format(version))
    return int(m.group(1))


def player_cfe_asset(unity_version):
    """The CFE asset the players of a Unity version load: net8.0 on Unity 7, netstandard2.0 before."""
    return UNITY7_FRAMEWORK if unity_major(unity_version) >= UNITY7_MAJOR else PLAYER_CFE_ASSET


def player_properties(unity_version):
    """The global properties of the variants' evaluation for the players of a Unity version (PLAYER_PROPERTIES)."""
    if unity_major(unity_version) < UNITY7_MAJOR:
        return list(PLAYER_PROPERTIES)
    return ["TargetFramework=" + UNITY7_FRAMEWORK] + [p for p in PLAYER_PROPERTIES if not p.startswith("TargetFramework=")]


def variant_project(variant):
    return os.path.join(SUITE, "Variants", variant, "NOPE.Regression.{}.csproj".format(variant))


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as fh:
        for chunk in iter(lambda: fh.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def player_cfe_dll(cfg, asset=PLAYER_CFE_ASSET):
    """The DLL CFE's players load: the asset of the locked package in the NuGet cache (player_cfe_asset: netstandard2.0,
    net8.0 on Unity 7), checked against catalogue.json (the version, the package's content hash, the DLL's SHA-256). No CFE binary is committed: a locked
    restore of the variants puts the package in the cache (README, "Players")."""
    pin = cfg["cfe"]
    lock = lock_package(pin["package"])
    if lock["version"] != pin["version"] or props_cfe_version() != pin["version"]:
        raise GateError("the lock file resolves CFE {} and Directory.Packages.props pins {}, but catalogue.json pins {}"
                        .format(lock["version"], props_cfe_version(), pin["version"]))
    if lock["content_hash"] != pin["content_hash"]:
        raise GateError("the lock file's content hash of CFE {} is {}, but catalogue.json pins {}".format(
            pin["version"], lock["content_hash"], pin["content_hash"]))
    folder = os.path.join(nuget_cache(), pin["package"].lower(), pin["version"])
    metadata = os.path.join(folder, ".nupkg.metadata")
    if not os.path.exists(metadata):
        raise GateError("CFE {} is not in the NuGet cache ({}): restore the CFE variant with --locked-mode first "
                        "(README, \"Players\")".format(pin["version"], folder))
    if load(metadata, "the cache's .nupkg.metadata").get("contentHash") != pin["content_hash"]:
        raise GateError("the NuGet cache holds CFE {} with another content hash than catalogue.json pins ({})".format(
            pin["version"], pin["content_hash"]))
    dll = os.path.join(folder, "lib", asset, pin["package"] + ".dll")
    want = pin["dll_sha256"].get(asset)
    got = sha256_file(dll) if os.path.exists(dll) else None
    if not want or got != want:
        raise GateError("{}: SHA-256 {}, but catalogue.json pins {} for the {} asset".format(dll, got, want, asset))
    return dll


def players_setup(args):
    cfg = load_catalogue()
    package = cfg["cfe"]["package"]
    asset = player_cfe_asset(args.unity_version)
    dll = player_cfe_dll(cfg, asset)
    harness = P.evaluate(P.HARNESS_PROJECT)
    variants = []
    for role in ROLES:
        name = cfg["variants"][role]
        unit = P.evaluate(variant_project(name), player_properties(args.unity_version), plugins=(package,))
        if unit["name"] != "NOPE.Regression." + name:
            raise GateError("the project of {} builds {}, not NOPE.Regression.{}".format(name, unit["name"], name))
        if unit["plugins"] != ([package] if role == "cfe" else []):
            raise GateError("{} references {} as plugins: only CFE's variant references CFE".format(
                unit["name"], unit["plugins"] or "nothing"))
        variants.append((name, unit))
    packages = sorted({p for u in [harness] + [u for _, u in variants] for p in u["packages"]})
    if packages != sorted(PLAYER_PACKAGES):
        raise GateError("the variants reference the Unity packages {}, but headtohead.py PLAYER_PACKAGES lists {}: the "
                        "post-build check reads those".format(", ".join(packages), ", ".join(PLAYER_PACKAGES)))
    P.generate(args.project, args.unity_version, harness, variants, plugins={package: dll},
               extras=[(PLAYER_H2H_SRC, PLAYER_H2H_FOLDER)])
    for name, unit in variants:
        print("{}: {} files, defines {}, {}".format(unit["name"], len(unit["files"]), ",".join(unit["defines"]) or "none",
                                                    dict(unit["metadata"]).get("NopeVariantSource", "")))
    print("{} {}: the {} asset from the NuGet cache (SHA-256 {}), a plugin of the {} player only".format(
        package, cfg["cfe"]["version"], asset, sha256_file(dll)[:12], cfg["variants"]["cfe"]))
    print("Unity project of the head-to-head players: {}".format(os.path.relpath(os.path.abspath(args.project), REPO)))
    return 0


def project_unity_version(project):
    """The Unity version of a generated project (ProjectSettings/ProjectVersion.txt, which players.py generate writes)."""
    path = os.path.join(project, "ProjectSettings", "ProjectVersion.txt")
    if not os.path.exists(path):
        raise GateError("{} is missing: generate the project first (players-setup)".format(path))
    with open(path, encoding="utf-8") as fh:
        m = re.search(r"^m_EditorVersion:\s*(\S+)", fh.read(), re.M)
    if not m:
        raise GateError("{} names no m_EditorVersion".format(path))
    unity_major(m.group(1))
    return m.group(1)


def editor_version(unity):
    """The version of a Unity Editor executable, from its macOS bundle (Unity.app/Contents/Info.plist); None elsewhere."""
    # #218 review (Neon B2): a link to the executable or the bundle is read where it points.
    parts = os.path.realpath(unity).split(os.sep)
    apps = [k for k, part in enumerate(parts) if part.endswith(".app")]
    if not apps:
        return None
    plist = os.sep.join(parts[:apps[-1] + 1] + ["Contents", "Info.plist"])
    if not os.path.exists(plist):
        return None
    with open(plist, "rb") as fh:
        return plistlib.load(fh).get("CFBundleVersion")


@contextlib.contextmanager
def plugin_unconstrained(project, package):
    """CFE's plugin without its define constraint, for one Editor session, then as generate wrote it. Unity 7
    (7000.0.0a23) checks a plugin's define constraint against the project's defines when the Editor starts, not
    against the build's extraScriptingDefines (as Unity 6 does) nor defines set during the session: the cfe player
    would be compiled without CFE (CS0246). A session that builds the cfe player alone needs no constraint; the nope
    player's session keeps it, which keeps CFE out (#86 phase 3b)."""
    meta, original = lift_plugin_constraint(project, package)
    try:
        yield
    finally:
        with open(meta, "w", encoding="utf-8", newline="\n") as fh:
            fh.write(original)


def lift_plugin_constraint(project, package):
    """Removes the define constraint of a plugin's .meta in the project (players.py plugin_meta); returns the .meta's
    path and its text before. GateError for a .meta that is missing or has no constraint."""
    meta = plugin_meta(project, package)
    with open(meta, encoding="utf-8") as fh:
        original = fh.read()
    opened, n = re.subn(r"^  defineConstraints:\n(?:  - .*\n)+", "  defineConstraints: []\n", original, flags=re.M)
    if n != 1:
        raise GateError("{}: no define constraint to lift (not a meta players-setup wrote)".format(meta))
    with open(meta, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(opened)
    return meta, original


def check_build_config(config, version):
    """GateError unless the configuration is one a Unity version builds: unity7-coreclr is Unity 7's, Mono is not."""
    if config == "unity7-coreclr" and unity_major(version) < UNITY7_MAJOR:
        raise GateError("unity7-coreclr is a Unity 7 configuration; the project is Unity {}'s".format(version))
    if P.CONFIGS[config]["backend"] == "Mono" and unity_major(version) >= UNITY7_MAJOR:
        raise GateError("Unity 7 has no Mono backend")


def plugin_meta(project, package):
    meta = os.path.join(project, "Assets", "Regression", "Plugins", package, package + ".dll.meta")
    if not os.path.exists(meta):
        raise GateError("{} is missing: run players-setup first".format(meta))
    return meta


def players_build(args):
    """The two players of one configuration, built on this machine (#86 phase 3b) as players.py build builds them: one
    Editor session for both on Unity 6; on Unity 7 one session per player, the cfe player's with CFE's plugin
    unconstrained (plugin_unconstrained). Each session's log is kept as unity-build-<variants>.log."""
    cfg = load_catalogue()
    project, builds = os.path.abspath(args.project), os.path.abspath(args.builds)
    version = project_unity_version(project)
    editor = editor_version(args.unity)
    if editor is not None and editor != version:
        raise GateError("{} is Unity {}, but the project is {}'s (players-setup --unity-version)".format(
            args.unity, editor, version))
    check_build_config(args.config, version)
    nope, cfe = cfg["variants"]["nope"], cfg["variants"]["cfe"]
    sessions = [([nope, cfe], False)] if unity_major(version) < UNITY7_MAJOR else [([nope], False), ([cfe], True)]
    if len(sessions) > 1:
        # #218 review (Neon N3): a plugin left unconstrained (a session killed before it restored the meta) would let
        # the nope player compile CFE in; refuse it before the first session, not after it.
        with open(plugin_meta(project, cfg["cfe"]["package"]), encoding="utf-8") as fh:
            if not re.search(r"^  defineConstraints:\n  - ", fh.read(), flags=re.M):
                raise GateError("CFE's plugin in {} has no define constraint: run players-setup again".format(project))
    out = os.path.join(builds, args.config)
    # #218 delta review (Neon N3): as local does, the players of an earlier build go first, so that a session that fails
    # (Unity 7's second) leaves no pair of players from two builds; nor does local's stamp vouch for them any more.
    for v in (nope, cfe):
        shutil.rmtree(os.path.join(out, v), True)
    with contextlib.suppress(FileNotFoundError):
        os.remove(os.path.join(out, LOCAL_STAMP))
    for variants, unconstrained in sessions:
        with plugin_unconstrained(project, cfg["cfe"]["package"]) if unconstrained else contextlib.nullcontext():
            code = P.build(argparse.Namespace(unity=args.unity, config=args.config, project=project,
                                              variants=",".join(variants), builds=builds, target=None))
        log, kept = os.path.join(out, "unity-build.log"), os.path.join(out, "unity-build-{}.log".format("-".join(variants)))
        if os.path.exists(log):
            os.replace(log, kept)
            print("the log of that session is kept as {}".format(os.path.relpath(kept, REPO)))
        if code != 0:
            raise GateError("the build of {} ({}) failed: see {}".format(args.config, ", ".join(variants), kept))
        # #218 review (Neon B2): an Editor whose version the bundle does not give (Linux, a wrapper) must still be
        # the project's: each player's build.txt names the Editor that built it.
        for v in variants:
            built = P.read_build(os.path.join(out, v)).get("unity_version")
            if built != version:
                raise GateError("{} built the {} player with Unity {}, but the project is {}'s".format(
                    args.unity, v, built, version))
    return 0


def managed_files(variant_dir):
    """{path under the build directory: SHA-256} of the DLLs in a player's Managed folders (players.py
    player_assemblies: <product>_Data/Managed, IL2CPP's <product>_BackUpThisFolder_ButDontShipItWithYourGame/Managed)."""
    out = {}
    for path in glob.glob(os.path.join(glob.escape(variant_dir), "**", "Managed", "*.dll"), recursive=True):
        out[os.path.relpath(path, variant_dir).replace(os.sep, "/")] = sha256_file(path)
    return dict(sorted(out.items()))


def by_assembly(files):
    """{assembly name: set of SHA-256} of managed_files()."""
    out = {}
    for path, sha in files.items():
        out.setdefault(os.path.basename(path)[:-4], set()).add(sha)
    return out


def player_manifest(cfg, config, project, dirs, asset=PLAYER_CFE_ASSET):
    """The post-build check of what the two players hold (#86 phase 2), as inspect mode checks the CoreCLR processes:
    CFE's DLL in the project is the pinned asset of the players' Unity version (player_cfe_asset), the cfe player holds
    it and the nope player does not, a Mono or Unity 7 CoreCLR player (no stripping) holds it unchanged, both players hold the harness, the player and UniTask, and the
    project's manifest.json is setup's, but for the build toolchain a builder adds (game-ci on Linux:
    com.unity.toolchain.linux-x86_64), and resolved the versions it asks for. GateError when one does not hold; else
    the record environment.json keeps, with the SHA-256 of every DLL of both players. Unlike the CoreCLR processes,
    which load one build, the two players cannot be required to hold the same harness file: each build compiles every
    assembly with its own variant's define (players.py setup), so the files differ although their sources do not, and
    an IL2CPP player holds the linker's copies (CFE's too)."""
    pin = cfg["cfe"]
    package = pin["package"]
    plugin = os.path.join(project, "Assets", "Regression", "Plugins", package, package + ".dll")
    if not os.path.exists(plugin):
        raise GateError("{} is missing: the project was not generated by players-setup".format(plugin))
    plugin_sha = sha256_file(plugin)
    if plugin_sha != pin["dll_sha256"].get(asset):
        raise GateError("the project's {}.dll has SHA-256 {}, but catalogue.json pins {} for CFE {}'s {} asset".format(
            package, plugin_sha, pin["dll_sha256"].get(asset), pin["version"], asset))
    files = {role: managed_files(d) for role, d in dirs.items()}
    held = {role: by_assembly(f) for role, f in files.items()}
    if CFE_ASSEMBLY in held["nope"]:
        raise GateError("the nope player holds {}: the plugin's define constraint must keep it out".format(CFE_ASSEMBLY))
    if CFE_ASSEMBLY not in held["cfe"]:
        raise GateError("the cfe player does not hold {}".format(CFE_ASSEMBLY))
    in_player = held["cfe"][CFE_ASSEMBLY]
    backend = P.CONFIGS[config]["backend"]
    if backend in UNSTRIPPED and in_player != {plugin_sha}:
        raise GateError("the {} player's {}.dll differs from the project's (SHA-256 {}): a {} player is built without "
                        "stripping and holds the DLL as it is".format(backend, package, ", ".join(sorted(in_player)),
                                                                      backend))
    for name in P.MEASURED_ASSEMBLIES:
        missing = [role for role in ROLES if name not in held[role]]
        if missing:
            raise GateError("{} is missing from the {} player".format(name, " and ".join(missing)))
    manifest = load(os.path.join(project, "Packages", "manifest.json"), "the players' Packages/manifest.json")
    deps = manifest.get("dependencies") if isinstance(manifest.get("dependencies"), dict) else {}
    toolchain = {k: v for k, v in deps.items() if BUILD_TOOLCHAIN.match(k)}
    if dict(manifest, dependencies={k: v for k, v in deps.items() if k not in toolchain}) != \
            P.unity_manifest(list(PLAYER_PACKAGES)):
        raise GateError("the players' Packages/manifest.json is not the one players-setup writes (but for a build "
                        "toolchain, com.unity.toolchain.*): the build changed it, or another script generated the "
                        "project")
    lock_path = os.path.join(project, "Packages", "packages-lock.json")
    resolved = (load(lock_path, "the players' Packages/packages-lock.json").get("dependencies") or {}) \
        if os.path.exists(lock_path) else {}
    unity_packages = {}
    for name, version in sorted(manifest["dependencies"].items()):
        got = (resolved.get(name) or {}).get("version")
        if got != version:
            raise GateError("the players' project resolved {} {}, but its manifest.json asks for {}".format(
                name, got, version))
        unity_packages[name] = got
    return {
        "cfe": {"version": pin["version"], "content_hash": pin["content_hash"], "asset": asset,
                "dll_sha256": plugin_sha, "player_dll_sha256": sorted(in_player)},
        "unity_packages": unity_packages,
        "build_toolchain": sorted(toolchain),
        "managed": files,
    }


# The machine's 1-minute load average, sampled every LOAD_INTERVAL_S seconds while a player run lasts (#86 phase 3b).
LOAD_INTERVAL_S = 10


def utc_now():
    return time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())


def load_average_1m():
    """The machine's 1-minute load average, or None where the system has none (Windows: #218 review, Neon N1). Not
    load_average, which a CoreCLR run records with its 5- and 15-minute averages (#218 delta review, Neon B1)."""
    try:
        return round(os.getloadavg()[0], 2)
    except (AttributeError, OSError):
        return None


class LoadSampler:
    """The machine's 1-minute load average every interval seconds while a run lasts, and once at its start and end:
    [[seconds since the start, load], ...] (#86 phase 3b). A workstation shares its cores with whatever else runs on it;
    the record says how busy it was, and the page publishes a workstation's run only when it stayed quiet."""

    def __init__(self, interval=LOAD_INTERVAL_S):
        self.interval, self.t0, self.samples = interval, time.monotonic(), []
        self._stop, self._lock = threading.Event(), threading.Lock()
        self._thread = threading.Thread(target=self._run, name="load-sampler", daemon=True)

    def _sample(self):
        with self._lock:
            self.samples.append([round(time.monotonic() - self.t0), load_average_1m()])

    def _run(self):
        while not self._stop.wait(self.interval):
            self._sample()

    def __enter__(self):
        self.t0 = time.monotonic()
        self._sample()
        self._thread.start()
        return self

    def __exit__(self, *exc):
        self._stop.set()
        self._thread.join()
        self._sample()
        return False

    def record(self):
        with self._lock:
            return {"interval_s": self.interval, "samples": [list(x) for x in self.samples]}


# The WebGL players (#214): the il2cpp-release players built for WebGL (RegressionPlayerBuild.cs, -regressionTarget
# webgl), which players-run serves on this machine and runs in headless Chrome, one browser per launch
# (tools/web/run-page.mjs, with Puppeteer and the Chrome for Testing it pins: tools/web/package-lock.json). A browser
# gives a player no threads, so their run leaves the thread-affinity probes out (WEB_NO_PROBES).
WEB_TARGET = "WebGL"
WEB_DIR = os.path.join(TOOLS, "web")
WEB_RUNNER = os.path.join(WEB_DIR, "run-page.mjs")
WEB_PAGE = "nope-run.html"
WEB_PAGE_FILE = os.path.join(WEB_DIR, "run.html")
WEB_NO_PROBES = ("a WebGL player has no threads: the thread-affinity probes (Task.Run, a completion on a pool thread, "
                 "SwitchToThreadPool) are left out (#214)")
# Emscripten's main-loop timings (emscripten_set_main_loop_timing): the player asks for setImmediate, the counterpart of a
# desktop player's uncapped frames (Regression/Player/Runtime/WebGLHost.cs).
WEB_TIMINGS = {0: "setTimeout", 1: "requestAnimationFrame", 2: "setImmediate"}


class WebServer:
    """The WebGL players' folder and the page of one launch (WEB_PAGE), on 127.0.0.1 at a free port, while the run lasts.
    Every answer is cross-origin isolated (Cross-Origin-Opener-Policy and -Embedder-Policy), so that Chrome gives the
    page's clock (performance.now(), which the player's Stopwatch reads) its finer resolution, and none is cached."""

    class Handler(http.server.SimpleHTTPRequestHandler):
        extensions_map = dict(http.server.SimpleHTTPRequestHandler.extensions_map, **{
            ".wasm": "application/wasm", ".js": "application/javascript", ".data": "application/octet-stream",
            ".html": "text/html; charset=utf-8", ".txt": "text/plain; charset=utf-8", ".json": "application/json"})

        def translate_path(self, path):
            if urllib.parse.urlsplit(path).path == "/" + WEB_PAGE:
                return WEB_PAGE_FILE
            return super().translate_path(path)

        def end_headers(self):
            self.send_header("Cross-Origin-Opener-Policy", "same-origin")
            self.send_header("Cross-Origin-Embedder-Policy", "require-corp")
            self.send_header("Cache-Control", "no-store")
            super().end_headers()

        def log_message(self, *args):
            pass

    def __init__(self, root):
        self.root = root
        self.server = None

    def __enter__(self):
        handler = functools.partial(WebServer.Handler, directory=self.root)
        self.server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), handler)
        threading.Thread(target=self.server.serve_forever, name="web-players", daemon=True).start()
        return self

    def __exit__(self, *exc):
        self.server.shutdown()
        self.server.server_close()
        return False

    def url(self, player, options):
        """The page of one launch: the player's folder (relative to the root) and its options."""
        return "http://127.0.0.1:{}/{}?{}".format(self.server.server_address[1], WEB_PAGE, urllib.parse.urlencode(
            {"player": player, "args": json.dumps(options)}))


class WebPlayers:
    """Launches of WebGL players in headless Chrome, with players.py player_process's contract: the seconds a launch
    took; P.Refused when the player refused to report (exit 3, with its reasons); GateError when it exited otherwise,
    wrote no file, or did not exit within the timeout. Each launch's console goes to logs/<name>.log; what the browser
    says of itself goes to browser(), which players-run records in environment.json."""

    def __init__(self, server, logs, chrome=None, timeout=P.PROCESS_TIMEOUT_S):
        self.server, self.logs, self.chrome, self.timeout = server, logs, chrome, timeout
        self.facts, self.launches = {}, []

    def launch(self, player, name, options, log, out_file):
        start = time.time()
        result_file = os.path.join(self.logs, name[:-5] + ".browser.json")
        cmd = ["node", WEB_RUNNER, "--url", self.server.url(player, options), "--out", result_file,
               "--timeout", str(self.timeout)] + (["--chrome", self.chrome] if self.chrome else [])
        shown = "node {} {} {}".format(os.path.basename(WEB_RUNNER), player, " ".join(options))
        print("$ " + shown, flush=True)
        if os.path.exists(result_file):
            os.remove(result_file)
        with open(log, "a", encoding="utf-8") as fh:
            fh.write("$ " + shown + "\n")
            fh.flush()
            try:
                r = subprocess.run(cmd, stdout=fh, stderr=subprocess.STDOUT, timeout=self.timeout + 120)
            except subprocess.TimeoutExpired:
                raise GateError("{}: the browser did not end within {} s".format(name, self.timeout + 120))
        if r.returncode != 0 or not os.path.exists(result_file):
            with open(log, encoding="utf-8") as fh:
                tail = fh.read()[-3000:]
            raise GateError("{}: the browser could not run the player (exit {}):\n{}".format(name, r.returncode, tail))
        got = load(result_file)
        with open(os.path.join(self.logs, name[:-5] + ".log"), "w", encoding="utf-8") as fh:
            fh.write("\n".join(got.get("console") or []) + "\n")
            for e in (got.get("pageErrors") or []) + (got.get("errors") or []):
                fh.write("[page error] {}\n".format(e))
        self.record(name, got)
        files = got.get("files") if isinstance(got.get("files"), dict) else {}
        expected = options[options.index("-regressionOut") + 1]
        if set(files) - {expected}:
            raise GateError("{}: the player saved {}, not only {}".format(name, sorted(files), expected))
        if expected in files:
            with open(out_file, "w", encoding="utf-8") as fh:
                fh.write(files[expected])
        if got.get("timedOut"):
            raise GateError("{} did not finish within {} s (see logs/{}.log)".format(name, self.timeout, name[:-5]))
        code = got.get("code")
        if code == P.EXIT_REFUSED and os.path.exists(out_file):
            data = load(out_file)
            reasons = data.get("reasons") if isinstance(data, dict) else None
            raise P.Refused("; ".join(reasons) if isinstance(reasons, list) and reasons else "no reason given")
        if code != 0:
            errors = (got.get("errors") or []) + (got.get("pageErrors") or [])
            raise GateError("the player exited with {} writing {}: {}".format(
                code, name, "; ".join(map(str, errors))[-2000:] or "see logs/{}.log".format(name[:-5])))
        if not os.path.exists(out_file):
            raise GateError("the player exited with 0 but saved no {} (see logs/{}.log)".format(name, name[:-5]))
        return time.time() - start

    def record(self, name, got):
        """The browser's facts, which every launch of a run must share, and each launch's own: its main loop's timing,
        the page's clock resolution and its seconds."""
        loop = got.get("mainLoop") or {}
        facts = {"browser": got.get("browser"), "user_agent": got.get("userAgent"), "puppeteer": got.get("puppeteer"),
                 "chrome": got.get("chrome"), "flags": got.get("flags"), "headless": True,
                 "cross_origin_isolated": got.get("crossOriginIsolated"),
                 "hardware_concurrency": got.get("hardwareConcurrency"), "webgl_renderer": got.get("webglRenderer")}
        if not self.facts:
            self.facts = facts
        elif facts != self.facts:
            raise GateError("{}: the browser differs from the run's first launch: {} against {}".format(
                name, json.dumps(facts, sort_keys=True), json.dumps(self.facts, sort_keys=True)))
        self.launches.append({"name": name, "main_loop": WEB_TIMINGS.get(loop.get("timingMode"), loop.get("timingMode")),
                              "main_loop_value": loop.get("timingValue"),
                              "timer_resolution_us": got.get("timerResolutionUs"), "seconds": got.get("seconds")})

    def browser(self):
        return dict(self.facts, launches=list(self.launches)) if self.facts else None


def web_target(tables):
    """Whether a player run's tables (analyse_player's) are of WebGL players (#214)."""
    return run_kind(tables) == "player" and tables["environment"].get("target") == WEB_TARGET


def browser_problems(env):
    """Why the browser record of a WebGL run (players-run's environment.json) does not show the run the page describes:
    every launch in the Chrome for Testing that tools/web pins, cross-origin isolated (the clock at its fine
    resolution), its frames uncapped (setImmediate). [] when it does."""
    b = env.get("browser")
    if not (isinstance(b, dict) and is_text(b.get("browser")) and isinstance(b.get("launches"), list)
            and all(isinstance(x, dict) for x in b["launches"])):
        return ["a WebGL run without the record of the browser that ran it (players-run writes it, #214)"]
    out = []
    want = len(ROLES) + len(list(mixed_plan(env["passes"])))
    if len(b["launches"]) != want:
        out.append("the browser record lists {} launches, but verify and {} pass(es) of mixed mode are {}".format(
            len(b["launches"]), env["passes"], want))
    if b.get("chrome") != "pinned":
        out.append("the players ran in a Chrome given with --chrome, not the Chrome for Testing that tools/web pins: "
                   "a run for trying the pipeline, not for numbers")
    if b.get("cross_origin_isolated") is not True:
        out.append("the page was not cross-origin isolated, so the players' clock (performance.now()) ran at its "
                   "coarse resolution")
    sizes = env.get("web_sizes")
    if not (isinstance(sizes, dict) and set(sizes) == set(ROLES) and all(
            isinstance(x, dict) and isinstance(x.get("sections"), list) and is_int(x.get("code")) and x["code"] > 0
            for x in sizes.values())):
        out.append("a WebGL run without its players' WebAssembly sections (players-run reads them, #214)")
    loops = sorted({str(x.get("main_loop")) for x in b["launches"] if x.get("main_loop") != WEB_TIMINGS[2]})
    if loops:
        out.append("launches ran their frames by {}, not uncapped ({}): a player that waits for the screen's refresh "
                   "measures the refresh".format(", ".join(loops), WEB_TIMINGS[2]))
    return out


def browser_summary(env):
    """What the tables keep of a WebGL run's browser (#214): its name and version, headless, Puppeteer's version, the
    flags, what the page saw (user agent, logical processors, WebGL renderer, cross-origin isolation) and, over every
    launch, the main loop's timing and the coarsest clock resolution."""
    b = env["browser"]
    version = re.search(r"\d+(?:\.\d+){3}", b["browser"])
    loops = sorted({str(x.get("main_loop")) for x in b["launches"]})
    res = [x["timer_resolution_us"] for x in b["launches"] if is_number(x.get("timer_resolution_us"))]
    return {"name": "Chrome for Testing" if b.get("chrome") == "pinned" else "Chrome", "product": b["browser"],
            "version": version.group(0) if version else None, "headless": b.get("headless") is True,
            "puppeteer": b.get("puppeteer"), "flags": b.get("flags"), "user_agent": b.get("user_agent"),
            "hardware_concurrency": b.get("hardware_concurrency"), "webgl_renderer": b.get("webgl_renderer"),
            "cross_origin_isolated": b.get("cross_origin_isolated"), "main_loop": ", ".join(loops),
            "timer_resolution_us": max(res) if res else None}


def browser_label(tables):
    """A WebGL run's browser as the page names it: "headless Chrome for Testing 159.0.8154.59"."""
    b = tables["environment"].get("browser") or {}
    return "{}{} {}".format("headless " if b.get("headless") else "", b.get("name") or "a browser",
                            b.get("version") or "?").strip()


def web_machine(tables):
    """Where a WebGL run's players ran, as the page names it: the runner's CPU and system, and what the page saw."""
    e = tables["environment"]
    b = e.get("browser") or {}
    renderer = b.get("webgl_renderer") or "?"
    return "{}, {} cores, {}, {}; the page saw {} logical processors and {} WebGL, clock resolution {} µs".format(
        e["machine"]["cpu"], e["machine"]["cores"], e["machine"].get("os"), e["machine"]["host"],
        b.get("hardware_concurrency"), "software (SwiftShader)" if "SwiftShader" in renderer else renderer,
        "{:g}".format(b["timer_resolution_us"]) if is_number(b.get("timer_resolution_us")) else "?")


# The sections of a WebAssembly module (the WebAssembly core specification, "Binary format", 5.5.2) by id.
WASM_SECTIONS = {0: "custom", 1: "type", 2: "import", 3: "function", 4: "table", 5: "memory", 6: "global", 7: "export",
                 8: "start", 9: "element", 10: "code", 11: "data", 12: "data count", 13: "tag"}
# A WebGL player's files (RegressionPlayerBuild.cs: uncompressed, its build named "web"): the module, its JavaScript and
# the player's data.
WEB_FILES = ("web.wasm", "web.framework.js", "web.loader.js", "web.data")


def leb128(data, pos):
    """An unsigned LEB128 number at pos: (value, the position after it). GateError when it runs past the data."""
    value = shift = 0
    while True:
        if pos >= len(data) or shift > 63:
            raise GateError("a LEB128 number runs past the end of the module")
        byte = data[pos]
        pos += 1
        value |= (byte & 0x7F) << shift
        shift += 7
        if not byte & 0x80:
            return value, pos


def wasm_sections(path):
    """A WebAssembly module's sections, exact to the byte (#214): [[name, payload bytes, header bytes]], in file order;
    a custom section is named by its own name. The header is the section's id and its LEB128 size. The module's 8 bytes
    of magic and version plus every section's header and payload are the whole file, or GateError."""
    with open(path, "rb") as fh:
        data = fh.read()
    if data[:4] != b"\0asm" or len(data) < 8:
        raise GateError("{}: not a WebAssembly module".format(path))
    version = int.from_bytes(data[4:8], "little")
    if version != 1:
        raise GateError("{}: WebAssembly binary version {}, not 1".format(path, version))
    out, pos = [], 8
    while pos < len(data):
        start, sid = pos, data[pos]
        size, pos = leb128(data, pos + 1)
        if pos + size > len(data):
            raise GateError("{}: section {} at byte {} runs past the end of the file".format(path, sid, start))
        name = WASM_SECTIONS.get(sid)
        if name is None:
            raise GateError("{}: unknown section id {} at byte {}".format(path, sid, start))
        if sid == 0:
            length, at = leb128(data, pos)
            name = "custom: " + data[at:at + length].decode("utf-8", "replace")
        out.append([name, size, pos - start])
        pos += size
    if 8 + sum(size + head for _, size, head in out) != len(data):
        raise GateError("{}: its sections do not add up to the file".format(path))
    return out


def web_build_sizes(variant_dir, executable):
    """A WebGL player's sizes, exact to the byte (#214): every file of its build (WEB_FILES) and its module's sections."""
    build = os.path.join(variant_dir, executable, "Build")
    files = {}
    for name in WEB_FILES:
        path = os.path.join(build, name)
        if not os.path.exists(path):
            raise GateError("{} is missing: a WebGL player's build holds {}".format(path, ", ".join(WEB_FILES)))
        files[name] = os.path.getsize(path)
    sections = wasm_sections(os.path.join(build, "web.wasm"))
    return {"files": files, "sections": sections,
            "code": sum(size for name, size, _ in sections if name == "code"),
            "data": sum(size for name, size, _ in sections if name == "data")}


def players_run(args):
    cfg = load_catalogue()
    if args.config not in PLAYER_CONFIGS:
        raise GateError("--config is one of {}".format(", ".join(PLAYER_CONFIGS)))
    if args.passes < 1:
        raise GateError("--passes must be at least 1")
    if args.frames < 1:
        raise GateError("--frames takes a number of operations per frame, 1 or more")
    project, builds = os.path.abspath(args.project), os.path.abspath(args.builds)
    facts, exes, dirs = {}, {}, {}
    for role in ROLES:
        variant = cfg["variants"][role]
        d = os.path.join(builds, variant)
        f = P.read_build(d)
        if f.get("result") != "Succeeded":
            raise GateError("{}: the build of the {} player did not succeed ({})".format(d, variant, f.get("result")))
        if f.get("config") != args.config:
            raise GateError("{} holds a {} player, not {}".format(d, f.get("config"), args.config))
        if f.get("variant") != variant:
            raise GateError("{} holds a player of the variant {}, not {}".format(d, f.get("variant"), variant))
        exes[role] = P.executable(d, f)
        if not os.path.exists(exes[role]):
            raise GateError("{} is missing".format(exes[role]))
        f["regression_assemblies"] = P.check_variant(d, role, variant)
        facts[role], dirs[role] = f, d
    versions = {f.get("unity_version") for f in facts.values()}
    if len(versions) != 1:
        raise GateError("the two players were built by Unity {}: one Editor builds both".format(
            " and ".join(sorted(map(str, versions)))))
    targets = {f.get("target") for f in facts.values()}
    if len(targets) != 1:
        raise GateError("the two players were built for {}: one build target holds both".format(
            " and ".join(sorted(map(str, targets)))))
    web = targets.pop() == WEB_TARGET
    if web and args.launcher:
        raise GateError("--launcher prefixes a desktop player's command; a WebGL player runs in headless Chrome")
    if args.chrome and not web:
        raise GateError("--chrome runs WebGL players; these players were built for a desktop")
    manifest = player_manifest(cfg, args.config, project, dirs, player_cfe_asset(versions.pop()))
    out = os.path.abspath(args.out)
    logs = os.path.join(out, "logs")
    os.makedirs(logs, exist_ok=True)
    for old in glob.glob(os.path.join(out, "*.json")):
        os.remove(old)
    log = os.path.join(out, "run.log")
    open(log, "w", encoding="utf-8").close()
    launcher = shlex.split(args.launcher) if args.launcher else []
    with open(PACKAGE_JSON, encoding="utf-8") as fh:
        nope_version = json.load(fh)["version"]
    env = {
        "schema": 1,
        "suite": "head-to-head",
        "kind": PLAYER_KIND,
        "config": args.config,
        "passes": args.passes,
        "quick": args.quick,
        "frame_slice_ops": args.frames,
        "event": os.environ.get("GITHUB_EVENT_NAME") or "local",
        "date": time.strftime("%Y-%m-%d", time.gmtime()),
        "modes": {m: "pending" for m in P.PLAYER_MODES},
        "machine": R.machine(),
        "launcher": " ".join(launcher) or None,
        "commit": R.git("rev-parse", "HEAD"),
        "describe": R.git("log", "-1", "--format=%h %s"),
        "head": os.environ.get("H2H_HEAD_SHA") or None,
        "changes": tree_changes(),
        "nope_version": nope_version,
        "cfe": manifest["cfe"],
        "unity_packages": {k: v for k, v in manifest["unity_packages"].items() if k not in manifest["build_toolchain"]},
        "build_toolchain": {k: manifest["unity_packages"][k] for k in manifest["build_toolchain"]},
        "managed": manifest["managed"],
        "builds": facts,
        "refused": None,
        "probe": "pending",
        # #214: the browser that ran a WebGL player's launches, and each launch's main-loop timing; None for a desktop.
        "browser": None,
        # #214: each WebGL player's files and its module's sections, exact to the byte; None for a desktop.
        "web_sizes": {role: web_build_sizes(dirs[role], facts[role]["executable"]) for role in ROLES} if web else None,
        "durations_s": {},
        "github": {k: os.environ.get(v) for k, v in (("server_url", "GITHUB_SERVER_URL"), ("repository", "GITHUB_REPOSITORY"),
                                                       ("run_id", "GITHUB_RUN_ID"), ("run_attempt", "GITHUB_RUN_ATTEMPT"),
                                                       ("sha", "GITHUB_SHA"), ("ref", "GITHUB_REF"))},
        # #86 phase 3b: when the run started and ended (UTC), and the machine's load average meanwhile.
        "started": utc_now(),
        "finished": None,
        "load": None,
    }
    sampler = LoadSampler()
    server = WebServer(builds) if web else contextlib.nullcontext()
    browser = None

    def save():
        env["load"] = sampler.record()
        if browser is not None:
            env["browser"] = browser.browser()
        with open(os.path.join(out, "environment.json"), "w", encoding="utf-8") as fh:
            dump(env, fh)

    def launch(role, name, extra):
        out_file = os.path.join(out, name)
        if web:
            options = ["-regressionRole", role, "-regressionOut", name, "-regressionFrames", str(args.frames)] + extra
            player = "{}/{}".format(cfg["variants"][role], facts[role]["executable"])
            return browser.launch(player, name, options, log, out_file)
        cmd = launcher + [exes[role], "-batchmode", "-nographics", "-logFile", os.path.join(logs, name[:-5] + ".log"),
                          "-regressionRole", role, "-regressionOut", out_file,
                          "-regressionFrames", str(args.frames)] + extra
        return P.player_process(cmd, log, out_file)

    def phase(mode, work):
        try:
            env["durations_s"][mode] = round(work(), 1)
        except P.Refused as e:
            env["modes"][mode] = "refused"
            env["refused"] = str(e)
            save()
            raise GateError("the {} player refused to report (P-13): {}".format(args.config, e))
        except GateError:
            env["modes"][mode] = "failed"
            save()
            raise
        env["modes"][mode] = "done"
        save()

    def probe(role):
        name = "probe-{}.json".format(role)
        out_file = os.path.join(out, name)
        cmd = launcher + [exes[role], "-batchmode", "-nographics", "-logFile", os.path.join(logs, name[:-5] + ".log"),
                          "-headToHeadMode", "probe", "-headToHeadRole", role, "-headToHeadOut", out_file]
        return P.player_process(cmd, log, out_file)

    quick = ["-regressionQuick"] if args.quick else []
    try:
        with sampler, server:
            if web:
                browser = WebPlayers(server, logs, chrome=args.chrome)
            save()
            phase("verify", lambda: sum(launch(role, "verify-{}.json".format(role), ["-regressionMode", "verify"])
                                        for role in ROLES))
            phase("mixed", lambda: sum(
                launch(role, mixed_name(p, order, vorder, role),
                       ["-regressionMode", "mixed", "-regressionOrder", order, "-regressionVariantOrder", vorder,
                        "-regressionPass", str(p)] + quick)
                for p, order, vorder, role in mixed_plan(args.passes)))
            # The thread-affinity probes on the players' main thread (#86 phase 2b), last: a probe that fails leaves
            # the timings of verify and mixed mode whole, and the report says the probe failed. A WebGL player has no
            # threads to probe (#214).
            if web:
                env["probe"] = "skipped"
                env["probe_error"] = WEB_NO_PROBES
            else:
                try:
                    env["durations_s"]["probe"] = round(sum(probe(role) for role in ROLES), 1)
                    env["probe"] = "done"
                except P.Refused as e:
                    env["probe"] = "refused"
                    env["probe_error"] = str(e)
                except GateError as e:
                    env["probe"] = "failed"
                    env["probe_error"] = str(e)
    finally:
        env["finished"] = utc_now()
        save()
    print("durations (s): " + ", ".join("{} {:.0f}".format(k, v) for k, v in env["durations_s"].items()))
    if env["probe"] not in ("done", "skipped"):
        raise GateError("the probe of the {} players {}: {}".format(args.config, env["probe"], env["probe_error"]))
    return 0


def read_player_run(run_dir, cfg):
    path = os.path.join(run_dir, "environment.json")
    if not os.path.exists(path):
        raise GateError("the player run in {} did not get far enough to be judged: no environment.json (see its run.log)"
                        .format(run_dir))
    env = load(path)
    if not isinstance(env, dict) or env.get("kind") != PLAYER_KIND:
        raise GateError("{}: not the environment of a head-to-head player run (players-run)".format(path))
    checks = (
        ("schema", lambda v: v == 1, "1"),
        ("suite", lambda v: v == "head-to-head", "head-to-head"),
        ("config", lambda v: v in PLAYER_CONFIGS, "one of " + ", ".join(PLAYER_CONFIGS)),
        ("passes", lambda v: is_int(v) and v >= 1, "a number of passes"),
        ("quick", lambda v: isinstance(v, bool), "true or false"),
        ("frame_slice_ops", lambda v: is_int(v) and v >= 1, "a number of operations per frame"),
        ("modes", lambda v: isinstance(v, dict) and set(v) == set(P.PLAYER_MODES)
         and all(s in P.PLAYER_MODE_STATES for s in v.values()), "verify and mixed, each with its state"),
        ("machine", lambda v: isinstance(v, dict) and is_text(v.get("cpu")) and is_text(v.get("host")),
         "the machine (cpu, host)"),
        ("commit", is_text, "a commit"),
        ("date", is_text, "a date"),
        ("nope_version", is_text, "NOPE's package version"),
        ("cfe", lambda v: isinstance(v, dict) and all(is_text(v.get(k)) for k in ("version", "content_hash", "asset"))
         and is_sha256(v.get("dll_sha256")) and isinstance(v.get("player_dll_sha256"), list)
         and v["player_dll_sha256"] and all(is_sha256(x) for x in v["player_dll_sha256"]),
         "CFE's pin and the DLL the players hold (SHA-256, in hex)"),
        ("unity_packages", lambda v: isinstance(v, dict) and all(is_text(x) for x in v.values()),
         "the Unity packages the project resolved"),
        ("builds", lambda v: isinstance(v, dict) and set(v) == set(ROLES) and all(isinstance(b, dict) for b in v.values()),
         "the build facts of both roles"),
        # players-frames rests on it (one build: the same SHA-256 for every DLL), so a record without it is refused
        # rather than compared as equal (#209 review).
        ("managed", lambda v: isinstance(v, dict) and set(v) == set(ROLES) and all(
            isinstance(m, dict) and m and all(is_text(p) and p.endswith(".dll") and is_sha256(s) for p, s in m.items())
            for m in v.values()),
         "the SHA-256 of every DLL each player holds, by role (players-run's post-build check)"),
    )
    for key, test, what in checks:
        if key not in env or not test(env[key]):
            got = env.get(key)
            if key == "managed" and isinstance(got, dict):
                got = {role: "{} file(s)".format(len(m)) if isinstance(m, dict) else m for role, m in got.items()}
            raise GateError("{}: '{}' must be {}, not {!r}".format(path, key, what, got))
    # #86 phase 3b's started, finished and load, when the run has them (#218 review, Neon N5).
    stamp = re.compile(r"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z")
    for key in ("started", "finished"):
        if env.get(key) is not None and not (is_text(env[key]) and stamp.fullmatch(env[key])):
            raise GateError("{}: '{}' must be a UTC time (YYYY-MM-DDTHH:MM:SSZ), not {!r}".format(path, key, env[key]))
    load_rec = env.get("load")
    # Finite numbers, not true or NaN; a load the system did not give is None (#218 delta review, Neon N1).
    if load_rec is not None and not (
            isinstance(load_rec, dict) and is_number(load_rec.get("interval_s")) and load_rec["interval_s"] > 0
            and isinstance(load_rec.get("samples"), list) and all(
                isinstance(s, list) and len(s) == 2 and is_number(s[0]) and s[0] >= 0
                and (s[1] is None or is_number(s[1]) and s[1] >= 0) for s in load_rec["samples"])):
        raise GateError("{}: 'load' must be {{interval_s, samples: [[seconds, load], ...]}}, not {!r}".format(
            path, load_rec))
    # Runs from before #86 phase 2b's probes have no "probe".
    if "probe" in env and env["probe"] not in PROBE_STATES:
        raise GateError("{}: 'probe' must be one of {}, not {!r}".format(path, ", ".join(PROBE_STATES), env["probe"]))
    for role in ROLES:
        b = env["builds"][role]
        if b.get("variant") != cfg["variants"][role] or b.get("regression_assemblies") != [cfg["variants"][role]]:
            raise GateError("{}: the {} player must hold exactly catalogue.json's {} variant ({}); recorded: {!r}".format(
                path, role, role, cfg["variants"][role], b.get("regression_assemblies")))
    if env.get("refused"):
        raise GateError("the {} player refused to report: {}".format(env["config"], env["refused"]))
    for mode in P.PLAYER_MODES:
        if env["modes"][mode] != "done":
            raise GateError("{} mode of the {} player run did not finish ({}): see its run.log".format(
                mode, env["config"], env["modes"][mode]))
    return env


def is_sha256(v):
    return isinstance(v, str) and re.fullmatch(r"[0-9a-f]{64}", v) is not None


def player_pin_problems(cfg, env, unity_version):
    """CFE in the players against catalogue.json: the version and the SHA-256 of the asset of the players' Unity version
    (player_cfe_asset; the nope player's runtime names it, and player_runtime_problems that both name one), which a Mono or CoreCLR player holds as it is (players-run checked it after the build; the
    report checks the record again), and the Unity packages against the manifest players-setup writes."""
    pin, got = cfg["cfe"], env["cfe"]
    out = []
    try:
        # unity_major's reading of a version, so that the two never disagree (#218 delta review, Neon B2).
        asset = player_cfe_asset(unity_version)
    except GateError:
        return ["the nope player's runtime names no Unity version ({!r}): which CFE asset it loads is not known".format(
            unity_version)]
    backend = P.CONFIGS[env["config"]]["backend"]
    if backend in UNSTRIPPED and got["player_dll_sha256"] != [pin["dll_sha256"].get(asset)]:
        out.append("the {} player held CFE's DLL with SHA-256 {}, but catalogue.json pins {}: a {} player holds it as it "
                   "is".format(backend, ", ".join(got["player_dll_sha256"]), pin["dll_sha256"].get(asset), backend))
    want = P.unity_manifest(list(PLAYER_PACKAGES))["dependencies"]
    if env["unity_packages"] != want:
        out.append("the players resolved the Unity packages {}, but players-setup asks for {}".format(
            json.dumps(env["unity_packages"], sort_keys=True), json.dumps(want, sort_keys=True)))
    if got["version"] != pin["version"] or got["content_hash"] != pin["content_hash"]:
        out.append("the players were set up with CFE {} (content hash {}), but catalogue.json pins {} ({})".format(
            got["version"], got["content_hash"], pin["version"], pin["content_hash"]))
    if got["asset"] != asset or got["dll_sha256"] != pin["dll_sha256"].get(asset):
        out.append("the players' CFE DLL is the {} asset with SHA-256 {}, but catalogue.json pins {} for {}".format(
            got["asset"], got["dll_sha256"], pin["dll_sha256"].get(asset), asset))
    return out


def player_runtime_problems(env, verify, mixed):
    """What makes the two players unfit to compare, as players.py runtime_problems checks the regression players: a file
    whose runtime is not the configuration's, two Unity versions, a development player, an assembly whose optimization
    the player could not confirm (P-13: every file lists exactly its variant's assembly, the players' measured
    assemblies, and CFE in CFE's processes, each optimized), a process that did not run frame-sliced as the run did."""
    config = P.CONFIGS[env["config"]]
    out, versions = [], set()
    files = [("verify-{}.json".format(role), verify[role]) for role in ROLES] + [
        (mixed_name(m["pass"], m["order"], m["variant_order"], m["role"]), m) for m in mixed]
    for name, data in files:
        rt = data.get("runtime")
        P.check_runtime(rt, name)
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
        measured = set(P.MEASURED_ASSEMBLIES) | {"NOPE.Regression." + data["variant"]} | (
            {CFE_ASSEMBLY} if data["role"] == "cfe" else set())
        for assembly in sorted(measured - set(rt["assemblies"])):
            out.append("{}: {} is not listed, so its optimization is not confirmed (P-13)".format(name, assembly))
        for assembly in sorted(set(rt["assemblies"]) - measured):
            out.append("{}: {} is listed but the {} process does not measure it".format(name, assembly, data["role"]))
        for assembly, modes in sorted(rt["assemblies"].items()):
            if not is_text(modes) or "DisableOptimizations" in modes or "no DebuggableAttribute" in modes:
                out.append("{}: {} is not known to be optimized ({!r}): P-13".format(name, assembly, modes))
        if data.get("frame_slice_ops") != env["frame_slice_ops"]:
            out.append("{}: ran with frame_slice_ops {!r}, the run with {}".format(name, data.get("frame_slice_ops"),
                                                                              env["frame_slice_ops"]))
    if len(versions) > 1:
        out.append("the players ran {} Unity versions: {}".format(len(versions), ", ".join(sorted(map(str, versions)))))
    return sorted(set(out))


def player_probes(run_dir, env, unity_version):
    """The thread-affinity probes of a player run, on the players' main thread (#86 phase 2b): {state, rows (each with
    its role), context: {role: the main thread's SynchronizationContext}, problems}. A run from before the probes has
    none (state "not run"); a probe that did not finish says so, with players-run's error (players-report then exits 1,
    and players-frames refuses the run). Each probe file must be the run's player of its role (the configuration, the
    Unity version of the verify files, a release player), and must have started its probes on the player's main
    thread: the thread whose SynchronizationContext is Unity's (PROBE_CONTEXT), which Unity installs on no other."""
    state = env.get("probe")
    if state is None:
        return {"state": "not run", "rows": [], "context": {}, "problems": []}
    if state != "done":
        web = (env["builds"].get("nope") or {}).get("target") == WEB_TARGET
        problems = ["the probes were skipped, but only a WebGL player, which has no threads, skips them (#214)"] if (
            state == "skipped" and not web) else []
        return {"state": state, "error": env.get("probe_error"), "rows": [], "context": {}, "problems": problems}
    config = P.CONFIGS[env["config"]]
    rows, context, problems = [], {}, []
    for role in ROLES:
        name = "probe-{}.json".format(role)
        data = read_probe(run_dir, role)
        P.check_runtime(data.get("runtime"), name)
        rt = data["runtime"]
        if data.get("role") != role or data.get("variant") != env["builds"][role]["variant"]:
            problems.append("{}: ran {} as {}, but the run's {} player is {}".format(
                name, data.get("variant"), data.get("role"), role, env["builds"][role]["variant"]))
        for key, value in (("player_config", env["config"]), ("scripting_backend", config["backend"]),
                           ("unity_version", unity_version),
                           ("framework", "Unity {} {} player".format(unity_version, config["backend"]))):
            if rt.get(key) != value:
                problems.append("{}: {} is {!r}, but the {} players' is {!r}".format(name, key, rt.get(key),
                                                                                 env["config"], value))
        if rt.get("development_build") is not False:
            problems.append("{}: a development player; the measured configuration is a release player".format(name))
        if data.get("main_thread_context") != PROBE_CONTEXT:
            problems.append("{}: the probes started under the SynchronizationContext {!r}, not {}: not on the player's "
                            "main thread as a game's code runs there".format(name, data.get("main_thread_context"),
                                                                             PROBE_CONTEXT))
        if not is_int(data.get("main_thread_id")) or data["main_thread_id"] <= 0:
            problems.append("{}: main_thread_id {!r}: the probe did not say on which thread it ran".format(
                name, data.get("main_thread_id")))
        context[role] = data.get("main_thread_context")
        rows += [dict(p, role=role) for p in data["rows"]]
    return {"state": "done", "rows": rows, "context": context, "problems": problems}


def probe_unfinished(tables):
    """Why players-report fails a run whose probes did not finish (players-run failed the job already), or None."""
    probes = tables.get("probes") or {}
    if probes.get("state") in (None, "not run", "done", "skipped"):
        return None
    return "the probes of the {} players {}: {}".format(tables["config"], probes["state"],
                                                        (probes.get("error") or "no reason given").splitlines()[0])


GC_OFF_ROW = (("gc_off_drain_ops", lambda v: is_int(v) and v >= 0, "a count"),
              ("gc_off_drain_heap_growth_bytes", is_int, "a number of bytes"),
              ("gc_off_ops", lambda v: is_int(v) and v >= 0, "a count"),
              ("gc_off_heap_growth_bytes", is_int, "a number of bytes"),
              ("gc_off_collections", lambda v: is_int(v) and v >= 0, "a count"),
              ("gc_off_mode", lambda v: isinstance(v, bool), "true or false"))


def gc_off_bpo(r):
    """Heap bytes per operation of one GcOff measurement, or None when it is not valid: the mode did not apply, a
    collection ran, no operation was measured, or the heap shrank (with nothing collecting, it cannot)."""
    if not r["gc_off_mode"] or r["gc_off_collections"] or not r["gc_off_ops"] or r["gc_off_heap_growth_bytes"] < 0:
        return None
    return round(r["gc_off_heap_growth_bytes"] / r["gc_off_ops"], 2)


def player_gc_off(verify):
    """Heap bytes per operation with automatic collection off (#86 phase 2b; Regression/Player/Runtime/FrameSliced.cs,
    GcOff), per role: {calibration: [{id, name, expected, b_op, ops}], calibrated, rows: {id: {b_op, ops, ...}}}.
    calibrated: each allocation of GC_OFF_CALIBRATION read within GC_OFF_TOLERANCE B/op of its size; when it did not,
    every row's b_op is None (withheld). mode_applied: whether GarbageCollector.GCMode = Manual applied in any of the
    process's measurements (#214: setting it throws in a WebGL player, so nothing is measured there). None for a run
    from before the measurement. GateError for a run in which one
    process measured and the other did not, or a calibration that is not GC_OFF_CALIBRATION's."""
    measured = [role for role in ROLES if "gc_off_rows" in verify[role] or "gc_off_calibration" in verify[role]]
    if not measured:
        return None
    if measured != list(ROLES):
        raise GateError("verify-{}.json has GC-off measurements and verify-{}.json has none: one player build "
                        "measures both or neither".format(measured[0], (set(ROLES) - set(measured)).pop()))
    out = {}
    for role in ROLES:
        name = "verify-{}.json".format(role)
        v = verify[role]
        for key in ("gc_off_rows", "gc_off_calibration"):
            if not isinstance(v.get(key), list):
                raise GateError("{}: '{}' must be a list, not {!r}".format(name, key, v.get(key)))
        rows = {}
        for k, r in enumerate(v["gc_off_rows"]):
            R.check_row(r, (("id", is_text, "a row id"),) + GC_OFF_ROW, R.where_row(name, k, r))
            rows[r["id"]] = {"b_op": gc_off_bpo(r), "ops": r["gc_off_ops"], "growth": r["gc_off_heap_growth_bytes"],
                             "collections": r["gc_off_collections"], "mode": r["gc_off_mode"]}
        missing = [r["id"] for r in v["rows"] if r["id"] not in rows]
        if missing:
            raise GateError("{}: no GC-off measurement for {}".format(name, ", ".join(missing)))
        cal = []
        for k, c in enumerate(v["gc_off_calibration"]):
            R.check_row(c, (("id", is_text, "an id"), ("name", is_text, "text"),
                            ("expected_bytes_per_op", lambda x: is_int(x) and x >= 0, "a number of bytes")) + GC_OFF_ROW,
                        R.where_row(name, k, c))
            cal.append({"id": c["id"], "name": c["name"], "expected": GC_OFF_CALIBRATION.get(c["id"]),
                        "b_op": gc_off_bpo(c), "ops": c["gc_off_ops"]})
        held = {c["id"]: c["expected_bytes_per_op"] for c in v["gc_off_calibration"]}
        if [c["id"] for c in cal] != list(GC_OFF_CALIBRATION) or held != GC_OFF_CALIBRATION:
            raise GateError("{}: the GC-off calibration is {}, not the allocations of known size this report checks: "
                            "{}".format(name, json.dumps(held) if cal else "empty", json.dumps(GC_OFF_CALIBRATION)))
        calibrated = all(c["b_op"] is not None and abs(c["b_op"] - c["expected"]) < GC_OFF_TOLERANCE for c in cal)
        if not calibrated:
            rows = {i: dict(m, b_op=None) for i, m in rows.items()}
        applied = any(r["gc_off_mode"] for r in v["gc_off_rows"] + v["gc_off_calibration"])
        out[role] = {"calibration": cal, "calibrated": calibrated, "mode_applied": applied, "rows": rows}
    return out


def build_digest(managed):
    """One SHA-256 for a run's build: of players-run's {role: {DLL path: SHA-256}} of both players, as sorted JSON."""
    return hashlib.sha256(json.dumps(managed, sort_keys=True, separators=(",", ":")).encode()).hexdigest()


def load_samples(env):
    """The machine's load as players-run recorded it ([[seconds into the run, 1-minute load average], ...]), or None
    when there is none or a sample is not a pair of finite numbers (#219 review, B4, N3)."""
    samples = env["load"].get("samples") if isinstance(env.get("load"), dict) else None
    if not (isinstance(samples, list) and samples
            and all(isinstance(x, list) and len(x) == 2 and all(is_number(v) for v in x) for x in samples)):
        return None
    return samples


def workstation_problems(env):
    """Why a workstation's player run (#86 phase 3b) is not publishable on its own: it measured a tree with changes,
    has no record of when it ran and of the machine's load, or the 1-minute load average went above LOCAL_LOAD_LIMIT
    while it ran. A disturbed run is listed with its problem, never averaged with the others."""
    out = []
    if env.get("changes") is not False:
        out.append("the tree had uncommitted changes (or did not say): a workstation run measures a commit")
    samples = load_samples(env)
    started, finished = (utc_stamp(env.get(k)) for k in ("started", "finished"))
    if started is None or finished is None or samples is None:
        out.append("no record of when the run started and ended and of the machine's load average meanwhile "
                   "(players-run records them from #86 phase 3b): a workstation run is published only with it")
        return out
    if finished < started:
        # A clock that stepped back, or an edited time: the hour between two runs would be measured from it (#219
        # review, B2).
        out.append("the run ended ({}) before it started ({}): a workstation run is published only with the times it "
                   "ran".format(env["finished"], env["started"]))
    peak = max(x[1] for x in samples)
    if peak > LOCAL_LOAD_LIMIT:
        out.append("the machine's 1-minute load average reached {:.2f} while the run lasted, above {}: a disturbed "
                   "workstation run is not published".format(peak, LOCAL_LOAD_LIMIT))
    return out


def gc_off_warnings(gc):
    """A process whose calibration missed: its column is withheld, and the job summary says so."""
    out = []
    for role in ROLES if gc else ():
        if not gc[role].get("mode_applied", True):
            out.append("the {} process could not turn automatic collection off (setting GarbageCollector.GCMode failed "
                       "in every measurement): its Heap B/op column is not measured".format(role))
        elif not gc[role]["calibrated"]:
            out.append("the {} process's GC-off calibration missed ({}): its Heap B/op column is withheld".format(
                role, "; ".join("{} read {}, known {}".format(c["id"], "not valid" if c["b_op"] is None else
                                                              "{:g} B/op".format(c["b_op"]), c["expected"])
                                for c in gc[role]["calibration"]
                                if c["b_op"] is None or abs(c["b_op"] - c["expected"]) >= GC_OFF_TOLERANCE)))
    return out


def analyse_player(run_dir, cfg):
    env = read_player_run(run_dir, cfg)
    defined = {d for b in env["builds"].values() for d in (b.get("variant_defines") or "").split(";") if d}
    pcfg = built_catalogue(cfg, defined)
    # The rows these players did not build: CFE's ValueTask rows ("left_out", which no player builds) and, in players
    # built before players-setup set H2HPlayer, the rows on Awaitable ("not_built", #86 phase 2b).
    missing = [r for f in cfg["families"] for r in f["rows"] if r.get("define") and r["define"] not in defined]
    verify = {role: P.read_player_verify_file(run_dir, "verify-{}.json".format(role), role) for role in ROLES}
    for role in ROLES:
        if verify[role]["variant"] != cfg["variants"][role]:
            raise GateError("verify-{}.json: ran {}, but catalogue.json's {} variant is {}".format(
                role, verify[role]["variant"], role, cfg["variants"][role]))
    mixed = read_mixed(run_dir, env, verify)
    probes = player_probes(run_dir, env, verify["nope"]["runtime"].get("unity_version"))
    gc_off = player_gc_off(verify)
    problems = (player_pin_problems(cfg, env, verify["nope"]["runtime"].get("unity_version"))
                + catalogue_problems(pcfg, verify)
                + player_runtime_problems(env, verify, mixed) + checksum_problems(pcfg, verify, mixed)
                + probes["problems"])
    if env["quick"]:
        problems.append("the run used --quick settings, which are for trying the pipeline, not for numbers")
    if env.get("event") == WORKSTATION_EVENT:
        problems += workstation_problems(env)
    web = env["builds"]["nope"].get("target") == WEB_TARGET
    if web:
        problems += browser_problems(env)
    head = {"schema": 1, "suite": "head-to-head", "runtime": "player", "config": env["config"]}
    if problems:
        return dict(head, problems=problems, warnings=[], environment=env)
    verify_rows = {role: {r["id"]: r for r in verify[role]["rows"]} for role in ROLES}
    families = []
    for f in pcfg["families"]:
        rows, stats = [], {}
        for r in f["rows"]:
            row = {k: r[k] for k in ("id", "library", "backend", "lambdas", "label", "variants")}
            row["alloc"] = {role: P.allocation(verify_rows[role][r["id"]]) for role in r["variants"]}
            if gc_off:
                row["gc_off"] = {role: gc_off[role]["rows"][r["id"]] for role in r["variants"]}
            row["mixed"] = {role: mixed_stats(mixed, role, r["id"]) for role in r["variants"]}
            for role in r["variants"]:
                stats[(role, r["id"])] = row["mixed"][role]
            rows.append(row)
        for row, r in zip(rows, f["rows"]):
            if r["library"] != "hand":
                row["hand"] = hand_of(f, r)
                row["vs_hand"] = {"mixed": ratio(stats[(r["library"], r["id"])], stats[(r["library"], row["hand"])])}
        comps = []
        for c in comparisons(f):
            comps.append(dict(c, mixed=versus(stats[("nope", c["nope"])], stats[("cfe", c["cfe"])],
                                              {h: (stats[("nope", h)], stats[("cfe", h)]) for h in c["controls"]})))
        held = HELD_FAMILIES.get((verify["nope"]["runtime"]["scripting_backend"], f["id"]))
        if held:
            for entry in [c["mixed"] for c in comps] + [r["vs_hand"]["mixed"] for r in rows if r.get("vs_hand")]:
                # Every status but marked: "within spread" claims parity, and the family claims nothing yet.
                if entry is not None and entry["status"] != MARKED:
                    entry["status"] = HELD
        families.append({"id": f["id"], "kind": f["kind"], "title": f["title"], "flow": f["flow"],
                         "outcomes": f["outcomes"], "note": f.get("note"), "withheld": held, "rows": rows,
                         "comparisons": comps})
    rt = verify["nope"]["runtime"]
    b = env["builds"]["nope"]
    return dict(head, problems=[], warnings=gc_off_warnings(gc_off), environment={
        "date": env["date"],
        "event": env.get("event"),
        "machine": env["machine"],
        "runtime": {k: rt.get(k) for k in ("description", "framework", "os", "arch", "cpu", "processors", "gc",
                                           "unity_version", "scripting_backend", "configuration",
                                           "il2cpp_compiler_configuration", "il2cpp_code_generation",
                                           "managed_stripping")},
        "target": b.get("target"),
        # #214: the browser that ran a WebGL run's players; a desktop run has none.
        **({"browser": browser_summary(env), "web_sizes": env.get("web_sizes")} if web else {}),
        "frame_slice_ops": env["frame_slice_ops"],
        "commit": env["commit"],
        "head": env.get("head"),
        "describe": env.get("describe"),
        "changes": env.get("changes"),
        "nope_version": env["nope_version"],
        "nope_source": verify["nope"]["source"],
        "cfe": env["cfe"],
        "unity_packages": env["unity_packages"],
        "left_out": [r["id"] for r in missing if r["define"] == "H2H_CFE_VALUETASK"],
        **({"not_built": [r["id"] for r in missing if r["define"] != "H2H_CFE_VALUETASK"]}
           if any(r["define"] != "H2H_CFE_VALUETASK" for r in missing) else {}),
        "passes": env["passes"],
        "mixed_settings": {k: mixed[0].get(k) for k in ("warmup_ms", "pause_ms", "rounds", "round_ms")},
        "github": env.get("github") or {},
        "durations_s": env.get("durations_s"),
        # #86 phase 3b: when the run started and ended, and the machine's load average meanwhile; and which build it
        # ran (the SHA-256 of both players' DLLs, as players-run recorded them), which a workstation's two runs share.
        **{k: env[k] for k in ("started", "finished", "load") if env.get(k) is not None},
        **({"build_sha256": build_digest(env["managed"])} if env.get("managed") else {}),
    }, families=families, calibration={role: mixed_stats(mixed, role, CALIBRATION) for role in ROLES},
        # #86 phase 2b; a run from before it has neither key.
        **({"probes": {k: v for k, v in probes.items() if k != "problems"}} if probes["state"] != "not run" else {}),
        **({"gc_off": {role: {k: gc_off[role][k] for k in ("calibration", "calibrated", "mode_applied")} for role in ROLES}}
           if gc_off else {}))


def player_backend(rt):
    """A player's backend as its tables name it: IL2CPP with its compiler configuration, code generation and stripping."""
    backend = rt["scripting_backend"]
    if backend == "IL2CPP":
        backend += " ({}, {}, stripping {})".format(rt["il2cpp_compiler_configuration"], rt["il2cpp_code_generation"],
                                                    rt["managed_stripping"])
    return backend


def player_markdown(tables, heading="##", rep=None, record=None, run2=None):
    """One player run's tables: NOPE's time over CFE's, then every family's rows with their heap growth. With rep (the
    page, #86 phase 3), the run is run 1 of its series, and every published ratio says whether run 2 reproduced it, as
    the CoreCLR tables do; the heading names the platform, and the scope of phase 2b is the page header's."""
    e = tables["environment"]
    if tables.get("problems"):
        return "{} Head-to-head, Unity player ({})\n\nNot publishable:\n\n{}\n".format(
            heading, tables["config"], "\n".join("- " + p for p in tables["problems"]))
    rt = e["runtime"]
    if rep is None:
        lines = ["{} {} {} player ({})".format(heading, unity_label(rt["unity_version"]), player_backend(rt),
                                               tables["config"]),
                 "", PLAYER_ONE_RUN, ""]
    else:
        lines = ["{} {} {} player ({}), {}".format(heading, unity_label(rt["unity_version"]), player_backend(rt),
                                                  tables["config"], series_place(tables)), "",
                 PLAYER_TWO_RUNS, ""]

    def cell(entry, key):
        if rep is None or entry is None or entry["status"] != PUBLISHED:
            return fmt_ratio(entry)
        return fmt_ratio(entry, rep[key], other_cpus(record, key, entry))
    for w in tables.get("warnings") or []:
        lines += ["> " + w, ""]
    where = ("{} {}, {}; {}".format(rt["cpu"], rt["arch"], e["machine"]["host"], rt["os"]) if not web_target(tables)
             else "{}; one {} per launch, the frames uncapped ({})".format(
                 web_machine(tables), browser_label(tables), e["browser"].get("main_loop")))
    lines.append("{}; {}. Frame-sliced: at most {} operations per frame, the player loop running between "
                 "slices. CFE {}, its {} asset (SHA-256 {}, as catalogue.json pins); {}. {} pass(es), {} mixed processes."
                 .format(run_link(tables), where, e["frame_slice_ops"],
                         e["cfe"]["version"], e["cfe"]["asset"], e["cfe"]["dll_sha256"][:12],
                         ", ".join("{} {}".format(k, v) for k, v in e["unity_packages"].items()), e["passes"],
                         8 * e["passes"]))
    if e["left_out"]:
        lines += ["", "Not in the players: {} (CFE's ValueTask API is in its net8.0 asset only).".format(
            ", ".join(e["left_out"]))]
    if e.get("not_built"):
        lines += ["", "Not built by these players: {} (they were built without H2H_AWAITABLE, before players-setup set "
                  "it: #86 phase 2b).".format(", ".join(e["not_built"]))]
    if rep is None:
        lines += ["", phase_2b_note(tables)]
    if "probes" not in tables and "gc_off" not in tables:
        lines += ["", "This run predates the players' probes and their heap B/op with automatic collection off (#86 "
                  "phase 2b): it has neither."]
    lines += ["", "{}# NOPE's time over CFE's".format(heading), "",
              "| Family | NOPE row | CFE row | Shared-process mixed |", "|---|---|---|---|"]
    labels = {r["id"]: r["label"] for f in tables["families"] for r in f["rows"]}
    for f in tables["families"]:
        for c in f["comparisons"]:
            lines.append("| {} | {} | {} | {} |".format(f["id"], labels[c["nope"]], labels[c["cfe"]],
                                                        cell(c["mixed"], "mixed|{}|{}".format(c["nope"], c["cfe"]))))
    lines.append("")
    splits = list(task_floor_splits(tables, ("mixed",)))
    if splits:
        lines += ["{}# Async: the task types' floors".format(heading), "",
                  "Each comparison with CFE on Task above, split as the page splits it: the floors (the hand-written "
                  "twin of NOPE's task type in NOPE's process over the hand-written Task twin in CFE's) times the "
                  "combinators (NOPE over its twin, over CFE over its twin).", ""]
        # A family with NOPE on more than one task type (phase 2b: UniTask and Awaitable) names it in each bullet.
        types = {}
        for x in splits:
            types.setdefault(x["family"]["id"], set()).add(x["floor_type"])

        def head(x):
            return "{}{}, {} lambdas".format(x["family"]["id"], ", NOPE on " + x["floor_type"]
                                             if len(types[x["family"]["id"]]) > 1 else "", x["nope"]["lambdas"])

        for x in splits:
            if x["family"].get("withheld"):
                lines.append("- {}: {}; not split, as {} is withheld here (below).".format(
                    head(x), fmt_ratio(x["entry"]), x["family"]["id"]))
                continue
            lines.append("- {}: {} = floors {} ({} ns {} twin / {} ns Task twin) × combinators {} "
                         "(NOPE {} its twin / CFE {} its twin); added over its own twin: NOPE {} ns, CFE {} ns.".format(
                             head(x), cell(x["entry"], "mixed|{}|{}".format(x["comparison"]["nope"],
                                                                             x["comparison"]["cfe"])), fmt_x(x["floors"]),
                             fmt_ns(x["u"]), x["floor_type"], fmt_ns(x["t"]), fmt_x(x["combinators"]), fmt_x(x["nt"] / x["u"]),
                             fmt_x(x["kt"] / x["t"]), fmt_ns(x["nt"] - x["u"]), fmt_ns(x["kt"] - x["t"])))
        lines.append("")
    lines += [HEAP_GROWTH, ""]
    gc = tables.get("gc_off")
    if gc:
        lines += gc_off_lines(gc) + [""]
    for f in tables["families"]:
        lines += ["{}# {}: {}".format(heading, f["id"], f["title"]), "", f["flow"][0].upper() + f["flow"][1:] + "."]
        if f.get("note"):
            lines += ["", f["note"]]
        if f.get("withheld"):
            lines += ["", f["withheld"]]
        if gc:
            lines += ["", "| Row | Process | Heap growth | Heap B/op, GC off | Mixed ns/op | × hand |",
                      "|---|---|---|---|---|---|"]
        else:
            lines += ["", "| Row | Process | Heap growth | Mixed ns/op | × hand |", "|---|---|---|---|---|"]
        for r in f["rows"]:
            for role in r["variants"]:
                cells = [r["label"], role, P.alloc_text(r["alloc"][role])]
                if gc:
                    cells.append(gc_off_text(r["gc_off"][role], gc[role]["calibrated"]))
                cells += [fmt_stats(r["mixed"][role]),
                          cell(r["vs_hand"]["mixed"], "mixed|" + r["id"]) if r.get("vs_hand") else "the floor"]
                lines.append("| " + " | ".join(cells) + " |")
        lines.append("")
    cal = tables["calibration"]
    lines += ["Calibration (the harness's xorshift loop, no library code, in every mixed process): {} ns per step in "
              "the nope processes, {} ns in the cfe processes.".format(
                  fmt_ns(cal["nope"]["median_ns"]), fmt_ns(cal["cfe"]["median_ns"])), ""]
    if tables["environment"].get("web_sizes"):
        lines += web_size_lines(tables, heading, run2) + [""]
    if "probes" in tables:
        lines += player_probe_lines(tables["probes"], heading) + [""]
    return "\n".join(lines)


def web_size_lines(tables, heading="##", run2=None):
    """The WebGL players' sizes (#214), exact to the byte: each module's sections and each build's files; on the page,
    whether run 2's builds hold the same bytes."""
    sizes = tables["environment"]["web_sizes"]
    names = []
    for role in ROLES:
        names += [n for n, _, _ in sizes[role]["sections"] if n not in names]

    def section(role, name, of=None):
        return sum(size for n, size, _ in (of or sizes)[role]["sections"] if n == name)

    def row(label, n, k):
        return "| {} | {} | {} | {} |".format(label, fmt_size(n), fmt_size(k), fmt_size(k - n, sign=True))

    lines = ["{}# WebAssembly sections of the two players".format(heading), "",
             "Each WebGL player's module (`Build/web.wasm`, uncompressed) read section by section: a section's payload, "
             "without its id and size; the module's 8-byte preamble, every header and every payload add up to the "
             "file, exact to the byte. Each player holds its library with its own rows, the harness and the player, "
             "so cfe − nope is the two libraries with their rows, not what either adds to a game: that is the page's "
             "code size, measured on desktop IL2CPP over a build without a library, which no WebGL build has here.",
             "", "| Section | nope player | cfe player | cfe − nope |", "|---|---|---|---|"]
    lines += [row(n, section("nope", n), section("cfe", n)) for n in names]
    lines += [row("`{}` (file)".format(f), sizes["nope"]["files"][f], sizes["cfe"]["files"][f]) for f in WEB_FILES]
    if run2 is not None:
        other = run2["environment"].get("web_sizes")
        if other == sizes:
            lines += ["", "Run 2's builds hold the same bytes in every section and file."]
        elif not isinstance(other, dict) or set(other) != set(ROLES):
            lines += ["", "Run 2 has no sizes of its builds."]
        else:
            # The sections in run 2's order, the files, and what differs: listed, both runs' values.
            diffs = ["{} player's {}: {} in run 2".format(role, n, fmt_size(section(role, n, other)))
                     for role in ROLES for n in names + [x for x, _, _ in other[role]["sections"] if x not in names]
                     if section(role, n) != section(role, n, other)]
            diffs += ["{} player's `{}`: {} in run 2".format(role, f, fmt_size(other[role]["files"].get(f, 0)))
                      for role in ROLES for f in WEB_FILES if other[role]["files"].get(f) != sizes[role]["files"][f]]
            lines += ["", "Run 2's builds differ from these: {}.".format("; ".join(diffs) or "in the order of their "
                                                                                          "sections")]
    return lines


def gc_off_text(m, calibrated):
    """A row's heap B/op with automatic collection off, or why there is none."""
    if not m["mode"]:
        return "not measured (the GC mode did not apply)"
    if not calibrated:
        return "withheld (calibration)"
    if m["collections"]:
        return "not valid ({} collection(s) ran)".format(m["collections"])
    if m.get("growth", 0) < 0:
        return "not valid (the heap shrank)"
    if m["b_op"] is None:
        return "not measured"
    return "{} B".format(int(round(m["b_op"])))


def gc_off_lines(gc):
    """How the GC-off column is measured, and each process's calibration."""
    lines = ["Heap B/op, GC off (#86 phase 2b): heap growth per operation with automatic collection off "
             "(`GarbageCollector.GCMode = Manual`), frame-sliced, in each verify process after its other measurements: "
             "a full collection, a drain phase that refills the slots the collection freed, then the measured phase "
             "(Regression/Player/Runtime/FrameSliced.cs, GcOff). The used heap grows by whole 4 KB blocks, so a reading "
             "of the calibration sizes is good to about 1 B/op; the collector rounds a larger object up to its size "
             "class, and one over 2 KB takes whole blocks, so a row's reading can exceed what it allocates by more. "
             "These are the collector's bytes (Mono's and IL2CPP's 16-byte object headers, 16-byte granules), not "
             "comparable with CoreCLR's B/op. A process's column is published only when all of its calibration "
             "allocations, of known size, read within {:g} B/op of it:".format(GC_OFF_TOLERANCE), ""]
    for role in ROLES:
        if not gc[role].get("mode_applied", True):
            lines.append("- {}: **not measured** (setting `GarbageCollector.GCMode` failed in every measurement).".format(
                role))
            continue
        cells = []
        for c in gc[role]["calibration"]:
            got = "not valid" if c["b_op"] is None else "{:g}".format(c["b_op"])
            cells.append("{} {} B/op (known: {})".format(c["id"], got, c["expected"]))
        lines.append("- {}: {}; {}.".format(role, "; ".join(cells) or "no calibration",
                                            "calibrated" if gc[role]["calibrated"] else "**not calibrated: withheld**"))
    return lines


def player_probe_lines(probes, heading="##"):
    """The thread-affinity probes on the players' main thread (#86 phase 2b)."""
    lines = ["{}# Thread affinity on the player's main thread".format(heading), ""]
    if probes["state"] == "skipped":
        return lines + ["Not measured: {}.".format((probes.get("error") or "no reason given").splitlines()[0])]
    if probes["state"] != "done":
        return lines + ["The probes {}: {}".format(probes["state"], (probes.get("error") or "no reason given")
                                                    .splitlines()[0])]
    trials = sorted({p["trials"] for p in probes["rows"]})
    contexts = sorted(set(probes["context"].values()))
    lines += ["Where the code after an awaited step resumes, when the step completes on a thread-pool thread and the "
              "caller started on the player's main thread (its SynchronizationContext: {}). Frames run while a trial "
              "waits, as in a game; nothing blocks the main thread (Scenarios/Common/Affinity.cs, OnMainThread). {} "
              "trials each, one run. The CoreCLR page's probes simulate this thread.".format(
                  ", ".join("`{}`".format(c) for c in contexts), " or ".join(str(t) for t in trials)), "",
              "| Probe | Continuation resumes after | Code | Off the main thread | Process |", "|---|---|---|---|---|"]
    for p in probes["rows"]:
        lines.append("| {} | {} | {} | {} of {} | {} |".format(p["id"], p["source"], p["code"], p["off_main"],
                                                               p["trials"], p["role"]))
    return lines


def players_report(args):
    cfg = load_catalogue()
    tables = analyse_player(args.run, cfg)
    if args.tables:
        os.makedirs(os.path.dirname(os.path.abspath(args.tables)), exist_ok=True)
        with open(args.tables, "w", encoding="utf-8") as fh:
            dump(tables, fh)
    text = player_markdown(tables)
    for path in (args.markdown, args.summary):
        if path:
            with open(path, "a" if path == args.summary else "w", encoding="utf-8") as fh:
                fh.write(text + "\n")
    if tables.get("problems"):
        for p in tables["problems"]:
            print("::error title=Head-to-head players::" + p.splitlines()[0])
        print("\n".join(tables["problems"]), file=sys.stderr)
        return 1
    for w in tables.get("warnings") or []:
        print("::warning title=Head-to-head players::" + w)
    print(text)
    # The timings are reported, but a run whose probes did not finish fails, as players-run failed it.
    unfinished = probe_unfinished(tables)
    if unfinished:
        print("::error title=Head-to-head players::" + unfinished)
        return 1
    return 0


# ---------------------------------------------------------------------------------------------------- local

# The players on a workstation (#86 phase 3b): Unity 7, which CI does not have, and Unity 6 on the same machine. Each
# Unity version has its own project and builds under obj/Local/<version>, so no Unity 6 Library is upgraded. The
# second run of a configuration reuses the first one's build (LOCAL_STAMP), so that both measure one build.
LOCAL_ROOT = os.path.join(SUITE, "obj", "Local")
LOCAL_OUT = os.path.join(REPO, "dotnet", "artifacts", "head-to-head", "local")
LOCAL_STAMP = "local-build.json"
# A workstation shares its cores with whatever else runs on it. A timed run starts only when the machine's 1-minute
# load average is at or below this, and the page publishes it only when every sample stayed there (LoadSampler): a
# player keeps about one core busy, and a second benchmark, build or test run on the machine pushes the load past it.
LOCAL_LOAD_LIMIT = 4.0


# What the players are built from (#218 review, Neon B3): NOPE's runtime, this suite, the players' sources and the
# harness they compile, players.py, which generates their project, the manifest it reads, and the props the variants'
# evaluation imports.
PLAYER_INPUTS = (R.RUNTIME_PATH, SUITE, P.PLAYER_SRC, os.path.dirname(P.HARNESS_PROJECT),
                 os.path.join(os.path.dirname(P.PLAYER_SRC), "tools", "players.py"), P.REPO_MANIFEST,
                 os.path.join(DOTNET, "Directory.Build.props"), os.path.join(DOTNET, "Directory.Packages.props"))


def tree_changes():
    """Whether anything the players are built from (PLAYER_INPUTS) differs from the commit (players-run's "changes")."""
    return R.git("status", "--porcelain", "--", *(os.path.relpath(p, REPO) if os.path.isabs(p) else p
                                                   for p in PLAYER_INPUTS)) != ""


def check_unity_executable(unity):
    """GateError unless unity names an existing, executable Unity Editor file (not missing, not a directory)."""
    if not os.path.exists(unity):
        raise GateError("Unity Editor not found: {}".format(unity))
    if os.path.isdir(unity):
        hint = " (pass .../Contents/MacOS/Unity inside a .app bundle)" if unity.rstrip(os.sep).endswith(".app") else ""
        raise GateError("Unity Editor path is a directory, not an executable: {}{}".format(unity, hint))
    if not os.path.isfile(unity) or not os.access(unity, os.X_OK):
        raise GateError("Unity Editor is not an executable file: {}".format(unity))


def local_unity_version(unity, unity_version):
    """The Unity version of the Editor local, sizes-local and reproduce build with: verifies unity is an executable
    file, reads its Unity.app bundle's version (which --unity-version must then agree with: #218 review, Neon B2;
    #220 review, N4), else --unity-version, and requires Unity 6 or later."""
    check_unity_executable(unity)
    editor = editor_version(unity)
    if editor and unity_version and editor != unity_version:
        raise GateError("{} is Unity {}, not --unity-version {}".format(unity, editor, unity_version))
    version = editor or unity_version
    if not version:
        raise GateError("{} is not inside a Unity.app bundle, so its version is not known: pass --unity-version".format(
            unity))
    if unity_major(version) < UNITY6_MAJOR:
        raise GateError("Unity {} is older than Unity 6 ({}): the head-to-head players require Unity 6 or later"
                        .format(version, P.UNITY_VERSION))
    return version


def local(args):
    """One configuration's players on this machine (#86 phase 3b): players-setup and players-build when the
    configuration has no build of this commit yet, then players-run and players-report, into
    <out>/<Unity version>-<config>/<UTC start>/."""
    if args.clean:
        shutil.rmtree(LOCAL_ROOT, True)
        print("removed {}".format(os.path.relpath(LOCAL_ROOT, REPO)))
        return 0
    if not args.unity or not args.config:
        raise GateError("local takes --unity and --config (or --clean)")
    if args.passes < 1:
        raise GateError("--passes must be at least 1")
    version = local_unity_version(args.unity, args.unity_version)
    if args.config not in PLAYER_CONFIGS:
        raise GateError("--config is one of {}".format(", ".join(PLAYER_CONFIGS)))
    check_build_config(args.config, version)  # before players-setup writes anything (#218 review, Neon N3)
    root = os.path.join(LOCAL_ROOT, version)
    project, builds = os.path.join(root, "Unity"), os.path.join(root, "Builds")
    commit, changes = R.git("rev-parse", "HEAD"), tree_changes()
    stamp_path = os.path.join(builds, args.config, LOCAL_STAMP)
    stamp = load(stamp_path) if os.path.exists(stamp_path) else None
    stamp = stamp if isinstance(stamp, dict) else {}
    if args.rebuild or changes or stamp != {"commit": commit, "unity_version": version, "config": args.config,
                                            "changes": False, "built": stamp.get("built")}:
        # #218 review (Neon B1): the stamp and the players it vouches for go first, so that a build that fails
        # halfway leaves nothing a later run would take for a build of the commit.
        shutil.rmtree(os.path.join(builds, args.config), True)
        players_setup(argparse.Namespace(project=project, unity_version=version))
        players_build(argparse.Namespace(unity=args.unity, config=args.config, project=project, builds=builds))
        with open(stamp_path, "w", encoding="utf-8") as fh:
            dump({"commit": commit, "unity_version": version, "config": args.config, "changes": changes,
                  "built": utc_now()}, fh)
    else:
        print("the {} players of Unity {} built on {} for this commit are run again".format(args.config, version,
                                                                                            stamp["built"]))
    if not args.quick:
        load1 = load_average_1m()
        if load1 is None:
            raise GateError("this system gives no load average, so a timed run cannot show it started on a quiet "
                            "machine: run with --quick, untimed")
        if load1 > LOCAL_LOAD_LIMIT:
            raise GateError("the machine's 1-minute load average is {:.2f}, above {}: a timed run starts only on a quiet "
                            "machine (README, \"Players on a workstation\")".format(load1, LOCAL_LOAD_LIMIT))
    out = os.path.join(os.path.abspath(args.out), "{}-{}".format(version, args.config),
                       time.strftime("%Y%m%dT%H%M%SZ", time.gmtime()))
    run_dir = os.path.join(out, "run")
    report = argparse.Namespace(run=run_dir, tables=os.path.join(out, "tables-player-{}.json".format(args.config)),
                                markdown=os.path.join(out, "tables-player-{}.md".format(args.config)), summary=None)
    try:
        players_run(argparse.Namespace(config=args.config, project=project, builds=os.path.join(builds, args.config),
                                       out=run_dir, passes=args.passes, frames=PLAYER_FRAMES, quick=args.quick,
                                       launcher=None))
    except Exception:
        # #218 review (Neon B4): a run that failed still gets its tables when it got far enough (a probe that failed
        # after the timings), but the run's own error is the one raised: the report's would hide it.
        if os.path.exists(os.path.join(run_dir, "environment.json")):
            try:
                players_report(report)
            except GateError as e:
                print("players-report: {}".format(e), file=sys.stderr)
        print("the run: {}".format(out))
        raise
    code = players_report(report)
    print("the run and its tables: {}".format(out))
    return code


# ---------------------------------------------------------------------------------------------------- players-frames

# The family whose IL2CPP rows wait for this comparison (HELD_FAMILIES), shown first.
FRAMES_FIRST = "A.suspended"


def frames_runs(cfg, run_dirs):
    """The two runs of players-frames, fewer operations per frame first: (environment, tables) each. GateError unless
    they are two runs of one build (the same configuration and the same SHA-256 for every DLL of both players, as
    players-run records them; read_player_run refuses a record without them) at two frame sizes, on one machine with
    the same passes and mixed-mode settings, and both pass players-report (judged, and their probes finished if they
    ran)."""
    if len(run_dirs) != 2:
        raise GateError("players-frames compares two runs of one build")
    runs = sorted(((read_player_run(d, cfg), d) for d in run_dirs), key=lambda x: x[0]["frame_slice_ops"])
    (a, _), (b, _) = runs
    if a["config"] != b["config"]:
        raise GateError("the runs are of {} and {}: players-frames compares one build".format(a["config"], b["config"]))
    if a["frame_slice_ops"] == b["frame_slice_ops"]:
        raise GateError("both runs ran {} operations per frame: players-frames compares two frame sizes".format(
            a["frame_slice_ops"]))
    if a["managed"] != b["managed"] or a["builds"] != b["builds"]:
        raise GateError("the runs are not of one build: their players hold other DLLs (SHA-256) or other build facts. "
                        "players-frames compares one build run at two frame sizes, so that nothing else differs")

    def same(what, x, y):
        if x != y:
            raise GateError("the runs differ in {}: {!r} against {!r}. players-frames compares one build run at two "
                            "frame sizes on one machine, with the same settings, so that nothing else differs".format(
                                what, x, y))

    same("the machine's CPU", a["machine"]["cpu"], b["machine"]["cpu"])
    same("passes", a["passes"], b["passes"])
    out = []
    for env, d in runs:
        tables = analyse_player(d, cfg)
        if tables.get("problems"):
            raise GateError("the run in {} is not judged ({} problem(s)): {}".format(
                d, len(tables["problems"]), tables["problems"][0]))
        if probe_unfinished(tables):
            raise GateError("the run in {} failed players-report: {}".format(d, probe_unfinished(tables)))
        out.append((env, tables))
    same("mixed-mode settings", out[0][1]["environment"]["mixed_settings"], out[1][1]["environment"]["mixed_settings"])
    return out


def frames_tables(runs):
    """Every row's mixed time and heap growth in both runs, by family (FRAMES_FIRST first), with each row's time over
    its hand-written twin's in the same process: raw medians, as each run is one run."""
    (ea, ta), (eb, tb) = runs
    sizes = [ea["frame_slice_ops"], eb["frame_slice_ops"]]
    rows_b = {r["id"]: r for f in tb["families"] for r in f["rows"]}
    order = sorted(ta["families"], key=lambda f: f["id"] != FRAMES_FIRST)
    families = []
    for f in order:
        hands = {r["backend"]: r["id"] for r in f["rows"] if r["library"] == "hand"}
        rows_a = {r["id"]: r for r in f["rows"]}
        rows = []
        for r in f["rows"]:
            for role in r["variants"]:
                by = []
                for row, twin in ((r, rows_a[hands[r["backend"]]]), (rows_b[r["id"]], rows_b[hands[r["backend"]]])):
                    st = row["mixed"][role]
                    by.append({"median_ns": st["median_ns"], "spread": st["spread"], "mark": st["mark"],
                               "marks": st.get("marks"), "alloc": row["alloc"][role],
                               "over_hand": None if row["library"] == "hand"
                               else st["median_ns"] / twin["mixed"][role]["median_ns"]})
                rows.append({"id": r["id"], "label": r["label"], "role": role, "frames": dict(zip(map(str, sizes), by)),
                             "small_over_large": by[0]["median_ns"] / by[1]["median_ns"]})
        families.append({"id": f["id"], "title": f["title"], "withheld": f.get("withheld"), "rows": rows})
    return {
        "schema": 1, "suite": "head-to-head", "kind": "frames", "config": ea["config"],
        "frame_slice_ops": sizes, "cpu": ea["machine"]["cpu"], "passes": ea["passes"],
        "runs": [{"frame_slice_ops": e["frame_slice_ops"], "github": e.get("github") or {}, "commit": e["commit"],
                  "head": e.get("head"), "durations_s": e.get("durations_s")} for e in (ea, eb)],
        "runtime": ta["environment"]["runtime"],
        "families": families,
        "calibration": {str(n): {role: t["calibration"][role]["median_ns"] for role in ROLES}
                        for n, t in zip(sizes, (ta, tb))},
    }


def frames_markdown(t, heading="##"):
    rt = t["runtime"]
    small, large = t["frame_slice_ops"]
    backend = rt["scripting_backend"]
    if backend == "IL2CPP":
        backend += " ({}, {}, stripping {})".format(rt["il2cpp_compiler_configuration"], rt["il2cpp_code_generation"],
                                                    rt["managed_stripping"])
    links = list(dict.fromkeys(run_link({"environment": r}) for r in t["runs"]))

    def cell(x):
        # Both marks of a row both wide and split by order, as fmt_stats prints them (n5).
        marks = x.get("marks") or ([x["mark"]] if x["mark"] else [])
        return "{} ±{:.0%}{}".format(fmt_ns(x["median_ns"]), x["spread"],
                                     (" " + ", ".join("**{}**".format(m) for m in marks)) if marks else "")

    def hand(x):
        return "the floor" if x["over_hand"] is None else fmt_x(x["over_hand"])

    lines = ["{} Unity {} {} player ({}): {:,} against {:,} operations per frame".format(
        heading, rt["unity_version"], backend, t["config"], small, large), "",
             "One build, run at both sizes on one machine ({}), {} pass{} of mixed mode each: the same SHA-256 for every "
             "DLL of both players. {}. Each size is one run, not reproduced: no ratio here is published, and a family "
             "withheld in the players' tables stays withheld (this table does not lift it). Times are mixed mode's "
             "medians over every pass with their spread; \"× hand\" is the row's median over its hand-written twin's in "
             "the same process and run.".format(t["cpu"], t["passes"], "" if t["passes"] == 1 else "es",
                                                 "; ".join(links)), "",
             "{}# Calibration".format(heading), "",
             "The harness's xorshift loop, no library code: {} ns per step at {:,} and {} ns at {:,} in the nope "
             "processes; {} and {} ns in the cfe processes.".format(
                 fmt_ns(t["calibration"][str(small)]["nope"]), small, fmt_ns(t["calibration"][str(large)]["nope"]),
                 large, fmt_ns(t["calibration"][str(small)]["cfe"]), fmt_ns(t["calibration"][str(large)]["cfe"])), ""]
    for f in t["families"]:
        lines += ["{}# {}: {}".format(heading, f["id"], f["title"]), ""]
        if f.get("withheld"):
            lines += [f["withheld"], ""]
        lines += ["| Row | Process | {0:,}: ns/op | {1:,}: ns/op | {0:,} over {1:,} | × hand at {0:,} | × hand at {1:,} "
                  "| Heap growth at {0:,} / {1:,} |".format(small, large), "|---|---|---|---|---|---|---|---|"]
        for r in f["rows"]:
            a, b = r["frames"][str(small)], r["frames"][str(large)]
            lines.append("| {} | {} | {} | {} | {} | {} | {} | {} / {} |".format(
                r["label"], r["role"], cell(a), cell(b), fmt_x(r["small_over_large"]), hand(a), hand(b),
                P.alloc_text(a["alloc"]), P.alloc_text(b["alloc"])))
        lines.append("")
    return "\n".join(lines)


def players_frames(args):
    """Two runs of one player build at two frame sizes, side by side (#86 phase 2b): what IL2CPP's A.suspended does at
    1,024 and at 4,096 operations per frame (HELD_FAMILIES), with every other family and the calibration loop."""
    cfg = load_catalogue()
    t = frames_tables(frames_runs(cfg, args.runs))
    if args.tables:
        os.makedirs(os.path.dirname(os.path.abspath(args.tables)), exist_ok=True)
        with open(args.tables, "w", encoding="utf-8") as fh:
            dump(t, fh)
    text = frames_markdown(t)
    for path in (args.markdown, args.summary):
        if path:
            with open(path, "a" if path == args.summary else "w", encoding="utf-8") as fh:
                fh.write(text + "\n")
    print(text)
    return 0


# ---------------------------------------------------------------------------------------------------- main

# ---------------------------------------------------------------------------------------------------- sizes

# The code size of each library (#86 phase 2b; README, "Code size"): IL2CPP Release players of four configurations, each
# at Managed Stripping Level Minimal (IL2CPP's default) and High, measured by the sections of GameAssembly, which are
# exact to the byte (the file grows in pages). The configurations and their names are those of round 1
# (docs/design/experiments/positioning/unity/build.sh and sizes.sh): base, nope and cfe compile NOPE with the UniTask
# backend only (NOPE_UNITASK), as round 1's size comparison does; both is nope with NOPE_AWAITABLE, the package's second
# backend, and the same call sites (round 1's "both" also held CFE and its prototypes: its speed build, never sized).
# Every configuration holds the harness, the players' entry points, UniTask and Common's hand-written twins; link.xml
# keeps the variant assembly whole (its rows are the call sites) and never names NOPE.Runtime or CFE, so the linker
# treats them as a game's.
SIZE_CONFIGS = {
    "base": {"variant": "H2HHand", "nope": False, "cfe": False, "defines": ("NOPE_UNITASK",),
             "what": "the hand-written twins, the harness, the player and UniTask; no library"},
    "nope": {"variant": "H2HNope", "nope": True, "cfe": False, "defines": ("NOPE_UNITASK",),
             "what": "base and NOPE's rows, with NOPE as a game installs it (its package, assembly NOPE.Runtime), "
                     "UniTask backend only"},
    "cfe": {"variant": "H2HCfe", "nope": False, "cfe": True, "defines": ("NOPE_UNITASK",),
            "what": "base and CFE's rows, with CFE's {asset} DLL as a plugin"},
    "both": {"variant": "H2HNope", "nope": True, "cfe": False, "defines": ("NOPE_UNITASK", "NOPE_AWAITABLE"),
             "what": "nope with NOPE_AWAITABLE: both of NOPE's backends compiled, the same call sites"},
}
# The project of the stripped players (#224; Opus N8 of #222), which is no size configuration: nothing measures it
# against base, so the published sizes (SIZE_CONFIGS) and the budget (GATE_CONFIGS) stay as they are, and its players
# only have to run. both's project with what the size builds leave out: the rows on Awaitable (rows: the row defines its
# variant keeps, as H2HPlayer gives the Unity players) and a run of NOPE's Unity adapters (adapters: H2HAdapters,
# Scenarios/Nope/NopeAdapters.cs, which no row of the catalogue calls; ADAPTER_CHECKS).
FULL_CONFIG = {"variant": "H2HNope", "nope": True, "cfe": False, "defines": ("NOPE_UNITASK", "NOPE_AWAITABLE"),
               "rows": ("H2H_AWAITABLE",), "adapters": True,
               "what": "both with its rows on Awaitable, and a run of NOPE's Unity adapters (NopeJson, NopeWebRequest "
                       "on UniTask and on Awaitable)"}
# Every project sizes-setup writes: the size configurations and the stripped players' full.
PROJECT_CONFIGS = dict(SIZE_CONFIGS, full=FULL_CONFIG)
SIZE_LEVELS = ("minimal", "high")
SIZE_DELTAS = (("nope", "base"), ("cfe", "base"), ("both", "base"), ("both", "nope"))
SIZE_PROJECTS = os.path.join(SUITE, "obj", "Sizes")
SIZE_KIND = "head-to-head sizes"
SIZE_TABLES_KIND = "head-to-head size tables"
NOPE_PACKAGE = "com.kwanjoong.nope"
NOPE_PACKAGE_DIR = os.path.join(REPO, "Packages", "Unity-NOPE")
NOPE_RUNTIME_ASSEMBLY = "NOPE.Runtime"
HAND_LIBRARY = os.path.join(SUITE, "Scenarios", "Hand")
# The assemblies whose generated C++ the size files list one by one; the rest are grouped.
SIZE_ASSEMBLIES = (NOPE_RUNTIME_ASSEMBLY, CFE_ASSEMBLY, "UniTask", "NOPE.Regression.H2HHand", "NOPE.Regression.H2HNope",
                   "NOPE.Regression.H2HCfe", "NOPE.Regression.Harness", "NOPE.Regression.Player", "NOPE.HeadToHead.Player")


def size_build_config(level):
    """The configuration of Regression/Player/Editor/RegressionPlayerBuild.cs that builds a size level."""
    return "il2cpp-size-" + level


def size_framework(unity_version):
    """The framework a size project's variants are evaluated for: the players' (netstandard2.1; net8.0 on Unity 7)."""
    return UNITY7_FRAMEWORK if unity_major(unity_version) >= UNITY7_MAJOR else PLAYER_FRAMEWORK


def size_what(config, unity_version):
    """What a project of PROJECT_CONFIGS holds, with the CFE asset of the Unity version (player_cfe_asset)."""
    return PROJECT_CONFIGS[config]["what"].format(asset=player_cfe_asset(unity_version))


def size_unit(cfg, config, unity_version=P.UNITY_VERSION):
    """The variant assembly of a project of PROJECT_CONFIGS and its plugins ({package: DLL}). The variants are evaluated
    as players-setup evaluates them for the Unity version (size_framework), but a size configuration without H2HPlayer
    (no rows on Awaitable: round 1's call sites have none) and without any row define (ROW_DEFINES): on Unity 7 the
    net8.0 evaluation sets H2H_CFE_VALUETASK, and its rows are left out so that each configuration holds the rows it
    holds on Unity 6 (#86 phase 3b). full (#224) keeps the row defines of its "rows", with H2HPlayer as the Unity
    players have them, and H2HAdapters. Each library is held as a game holds it: NOPE's rows reference the package's
    own assembly, NOPE.Runtime, instead of compiling its sources in (Variants/H2HNope does that), CFE's reference its DLL
    (the Unity version's asset), and base is Common's files with Scenarios/Hand."""
    c = PROJECT_CONFIGS[config]
    props = ["TargetFramework=" + size_framework(unity_version)]
    if c.get("rows"):
        props.append("H2HPlayer=true")
    if c.get("adapters"):
        props.append("H2HAdapters=true")

    def plain(unit):
        return dict(unit, defines=[d for d in unit["defines"] if d not in ROW_DEFINES or d in c.get("rows", ())])

    if c["cfe"]:
        package = cfg["cfe"]["package"]
        unit = plain(P.evaluate(variant_project(cfg["variants"]["cfe"]), props, plugins=(package,)))
        return unit, {package: player_cfe_dll(cfg, player_cfe_asset(unity_version))}
    unit = plain(P.evaluate(variant_project(cfg["variants"]["nope"]), props))
    runtime = os.path.join(NOPE_PACKAGE_DIR, "Runtime") + os.sep
    files = [(src, link) for src, link in unit["files"] if not os.path.abspath(src).startswith(runtime)]
    if len(files) == len(unit["files"]):
        raise GateError("{} compiles no file of {}: a size build would hold NOPE twice".format(
            unit["name"], os.path.relpath(runtime, REPO)))
    if c["nope"]:
        return dict(unit, files=files, references=unit["references"] + [NOPE_RUNTIME_ASSEMBLY],
                    metadata=unit["metadata"] + [(P.MEASURED_ASSEMBLY_KEY, NOPE_RUNTIME_ASSEMBLY)]), {}
    hand = sorted(glob.glob(os.path.join(glob.escape(HAND_LIBRARY), "*.cs")))
    if not hand:
        raise GateError("{} holds no file: base has no catalogue".format(os.path.relpath(HAND_LIBRARY, REPO)))
    common = [(src, link) for src, link in files if link.startswith("Common/")]
    return dict(unit, name="NOPE.Regression." + c["variant"], metadata=[("NopeVariantSource", "hand-written twins only")],
                files=common + [(h, "Hand/" + os.path.basename(h)) for h in hand]), {}


# The built-in modules whose presence compiles NOPE's module-gated code (NOPE.Runtime.asmdef's versionDefines:
# NOPE_WEBREQUEST_SUPPORT, NOPE_JSONSERIALIZE_SUPPORT; the Unity adapters, #147). Every configuration holds them, as a
# game holds Unity's default modules: nope and both then carry NOPE's adapter code, and base pays what the modules
# themselves add, so a delta over base stays NOPE's own (#83; #210, "For #83"). Their versions are the repository's.
SIZE_MODULES = ("com.unity.modules.jsonserialize", "com.unity.modules.unitywebrequest")


def size_manifest(config, project):
    """Packages/manifest.json of a size project: the players' (UniTask, from the repository's manifest), the modules of
    NOPE's adapters (SIZE_MODULES, every configuration), and for NOPE's configurations the package by a path relative
    to the project's Packages folder (as round 1's file: dependency)."""
    manifest = P.unity_manifest(list(PLAYER_PACKAGES))
    repo = load(P.REPO_MANIFEST, "Packages/manifest.json").get("dependencies", {})
    missing = [m for m in SIZE_MODULES if m not in repo]
    if missing:
        raise GateError("Packages/manifest.json does not list {}, which every size configuration holds".format(
            ", ".join(missing)))
    manifest["dependencies"] = dict(sorted(dict(manifest["dependencies"], **{m: repo[m] for m in SIZE_MODULES}).items()))
    if PROJECT_CONFIGS[config]["nope"]:
        rel = os.path.relpath(NOPE_PACKAGE_DIR, os.path.join(project, "Packages")).replace(os.sep, "/")
        manifest["dependencies"] = dict(sorted(dict(manifest["dependencies"], **{NOPE_PACKAGE: "file:" + rel}).items()))
    return manifest


def sizes_setup(args):
    cfg = load_catalogue()
    c = PROJECT_CONFIGS[args.config]
    project = os.path.abspath(args.project or os.path.join(SIZE_PROJECTS, args.config))
    harness = P.evaluate(P.HARNESS_PROJECT)
    unit, plugins = size_unit(cfg, args.config, args.unity_version)
    P.generate(project, args.unity_version, harness, [(c["variant"], unit)], plugins=plugins,
               extras=[(PLAYER_H2H_SRC, PLAYER_H2H_FOLDER)])
    if plugins and unity_major(args.unity_version) >= UNITY7_MAJOR:
        # The project holds one variant, so the plugin reaches no other player (plugin_unconstrained).
        for package in plugins:
            lift_plugin_constraint(project, package)
    P.write_json(os.path.join(project, "Packages", "manifest.json"), size_manifest(args.config, project))
    lock = os.path.join(project, "Packages", "packages-lock.json")
    if os.path.exists(lock):
        os.remove(lock)
    defines = ",".join(c["defines"])
    print("{} ({}): {} with {} files, project defines {}".format(
        args.config, size_what(args.config, args.unity_version), unit["name"], len(unit["files"]), defines))
    print("Unity project of the size configuration {}: {}".format(args.config, os.path.relpath(project, REPO)))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("defines={}\nvariant={}\nproject={}\n".format(defines, c["variant"], os.path.relpath(project, DOTNET)))
    return 0


# ---- the binary: byte-exact section sizes

SHF_ALLOC, SHF_EXECINSTR, SHT_NOBITS = 0x2, 0x4, 8
MACHO_ZEROFILL = (0x1, 0xC, 0x12)  # S_ZEROFILL, S_GB_ZEROFILL, S_THREAD_LOCAL_ZEROFILL
MACHO_CODE = 0x80000000 | 0x400  # S_ATTR_PURE_INSTRUCTIONS | S_ATTR_SOME_INSTRUCTIONS
# Code, as round 1's sizes.sh counts it: the compiler's text section and the section IL2CPP puts every converted method
# in (IL2CPP_BINARY_SECTION_NAME "il2cpp", libil2cpp/os/c-api/il2cpp-config-platforms.h). The other sections of
# instructions are the linker's stubs and the init/fini code: a few kilobytes, listed in section_list.
SIZE_CODE_SECTIONS = (".text", "il2cpp", "__TEXT,__text", "__TEXT,il2cpp")
SIZE_STUB_LIMIT = 64 * 1024  # an instruction section beyond these that is larger is a section this count would miss
# The dynamic linker's tables of an ELF shared object: relocations, the dynamic symbols and their names and hashes,
# symbol versions, the dynamic section. They are loaded sections, so "sections" counts them; a Mach-O dylib keeps the
# same tables in __LINKEDIT, which has no section, so round 1's `size -m` never counted them (#210 review). Their bytes
# move with the pointers in data and the exported symbols, not with code.
SIZE_DYNAMIC_SECTIONS = (".rela.dyn", ".rela.plt", ".dynsym", ".dynstr", ".hash", ".gnu.hash", ".gnu.version",
                         ".gnu.version_r", ".gnu.version_d", ".dynamic")


def elf_sections(fh):
    """[(name, size, kind)] of a 64-bit little-endian ELF file's sections that are loaded (SHF_ALLOC): kind "code"
    (SHF_EXECINSTR), "data" or "zero" (SHT_NOBITS, no bytes in the file)."""
    ident = fh.read(16)
    if ident[4] != 2 or ident[5] != 1:
        raise GateError("not a 64-bit little-endian ELF file")
    (_, _, _, _, _, shoff, _, _, _, _, shentsize, shnum, shstrndx) = struct.unpack("<HHIQQQIHHHHHH", fh.read(48))
    if shnum == 0 or shentsize < 64:
        raise GateError("an ELF file without a plain section header table")
    fh.seek(shoff)
    raw = fh.read(shentsize * shnum)
    headers = [struct.unpack_from("<IIQQQQIIQQ", raw, i * shentsize) for i in range(shnum)]
    fh.seek(headers[shstrndx][4])
    names = fh.read(headers[shstrndx][5])
    out = []
    for name, kind, flags, _, _, size, _, _, _, _ in headers:
        if flags & SHF_ALLOC:
            text = names[name:names.index(b"\0", name)].decode("ascii", "replace")
            out.append((text, size, "zero" if kind == SHT_NOBITS else "code" if flags & SHF_EXECINSTR else "data"))
    return out


def macho_sections(fh, arch):
    """[(name, size, kind)] of a 64-bit Mach-O file's sections (the slice of arch in a universal file): kind "code"
    (instruction attributes), "data" or "zero" (zerofill, not in the file), as `size -m` reads them (round 1)."""
    magic = struct.unpack(">I", fh.read(4))[0]
    base = 0
    if magic == 0xCAFEBABE:  # universal: big-endian fat header
        cputype = {"arm64": 0x0100000C, "x86_64": 0x01000007}[arch]
        count = struct.unpack(">I", fh.read(4))[0]
        for _ in range(count):
            ctype, _, offset, _, _ = struct.unpack(">iiIII", fh.read(20))
            if ctype == cputype:
                base = offset
                break
        else:
            raise GateError("the universal file has no {} slice".format(arch))
        fh.seek(base)
        magic = struct.unpack(">I", fh.read(4))[0]
    if magic != 0xCFFAEDFE:
        raise GateError("not a 64-bit Mach-O file")
    _, _, _, ncmds, _, _, _ = struct.unpack("<iiIIIII", fh.read(28))
    out, at = [], base + 32
    for _ in range(ncmds):
        fh.seek(at)
        cmd, size = struct.unpack("<II", fh.read(8))
        if cmd == 0x19:  # LC_SEGMENT_64
            nsects = struct.unpack("<16sQQQQiiII", fh.read(64))[7]
            for _ in range(nsects):
                sect = struct.unpack("<16s16sQQIIIIIIII", fh.read(80))
                name = "{},{}".format(sect[1].rstrip(b"\0").decode(), sect[0].rstrip(b"\0").decode())
                flags = sect[8]
                out.append((name, sect[3], "zero" if (flags & 0xFF) in MACHO_ZEROFILL else
                            "code" if flags & MACHO_CODE else "data"))
        at += size
    return out


def binary_sizes(path, arch=None):
    """GameAssembly's byte-exact sizes: sections, every loaded section with bytes in the file (`size -m`'s sum in
    round 1's sizes.sh); code, the compiler's text section and IL2CPP's own (sizes.sh's __text and il2cpp); the file's
    own size, which moves in pages. A Mach-O file is read in the slice of arch (the host's by default)."""
    with open(path, "rb") as fh:
        head = fh.read(4)
        fh.seek(0)
        if head == b"\x7fELF":
            fmt, sections = "ELF64", elf_sections(fh)
        else:
            arch = arch or ("arm64" if os.uname().machine == "arm64" else "x86_64")
            fmt, sections = "Mach-O 64 ({})".format(arch), macho_sections(fh, arch)
    unnamed = ["{} ({:,} B)".format(name, size) for name, size, kind in sections
               if kind == "code" and name not in SIZE_CODE_SECTIONS and size > SIZE_STUB_LIMIT]
    return {"file": os.path.basename(path), "format": fmt, "arch": arch, "file_bytes": os.path.getsize(path),
            "sections": sum(size for _, size, kind in sections if kind != "zero"),
            "dynamic": dynamic_bytes([[name, size, kind] for name, size, kind in sections]),
            "code": sum(size for name, size, kind in sections if kind == "code" and name in SIZE_CODE_SECTIONS),
            "other_code": sum(size for name, size, kind in sections if kind == "code" and name not in SIZE_CODE_SECTIONS),
            "unnamed_code": unnamed,
            "section_list": [[name, size, kind] for name, size, kind in sections]}


def dynamic_bytes(section_list):
    """The bytes of the dynamic linker's tables among a binary's sections (SIZE_DYNAMIC_SECTIONS; none in a Mach-O
    file's sections)."""
    return sum(size for name, size, kind in section_list if name in SIZE_DYNAMIC_SECTIONS and kind != "zero")


def size_cross_check(path, measured):
    """The size tool's view of the same sections: each section counted here must have the same size there. ELF: GNU
    `size -A -d`; Mach-O: `size -m -arch <arch>`, round 1's reading. None when the host has no size tool for the file
    (GNU size reads no Mach-O; macOS's reads no ELF)."""
    elf = measured["format"].startswith("ELF")
    if not shutil.which("size") or elf == (sys.platform == "darwin"):
        return None
    cmd = ["size", "-A", "-d", path] if elf else ["size", "-m", "-arch", measured["arch"], path]
    tool = " ".join(cmd[:-1])
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        return "{} failed: {}".format(tool, (r.stderr or r.stdout).strip()[:200])
    theirs, segment = {}, None
    for line in r.stdout.splitlines():
        f = line.split()
        if elf:
            if len(f) >= 2 and f[1].isdigit():
                theirs.setdefault(f[0], int(f[1]))
        elif line.startswith("Segment "):
            segment = line.split()[1].rstrip(":")
        elif line.startswith("\tSection ") and len(f) >= 3 and f[2].isdigit():
            theirs.setdefault("{},{}".format(segment, f[1].rstrip(":")), int(f[2]))
    differ = ["{} ({} here, {} by {})".format(n, s, theirs.get(n), tool) for n, s, _ in measured["section_list"]
              if theirs.get(n) != s]
    return "{} agrees on {} sections".format(tool, len(measured["section_list"])) if not differ else (
        "{} disagrees: {}".format(tool, "; ".join(differ)))


def cpp_groups(variant_dir):
    """The C++ IL2CPP generated, in bytes per assembly (SIZE_ASSEMBLIES one by one; the class libraries, UnityEngine,
    the generic code of all assemblies and the rest as groups), or None when the build kept no il2cppOutput."""
    found = glob.glob(os.path.join(glob.escape(variant_dir), "**", "il2cppOutput"), recursive=True)
    if not found:
        return None
    groups = collections.Counter()
    for name in os.listdir(found[0]):
        if not name.endswith((".cpp", ".c")):
            continue
        stem = re.sub(r"(__\d+)?(_CodeGen)?\.(cpp|c)$", "", name)
        if stem in SIZE_ASSEMBLIES:
            group = stem
        elif stem in ("Generics", "GenericMethods") or stem.startswith("Il2CppGeneric"):
            group = "generic code (all assemblies)"
        elif stem in ("mscorlib", "netstandard") or stem.startswith(("System", "Mono.")):
            group = "class libraries"
        elif stem.startswith("UnityEngine"):
            group = "UnityEngine"
        else:
            group = "other"
        groups[group] += os.path.getsize(os.path.join(found[0], name))
    return dict(sorted(groups.items()))


def managed_sizes(variant_dir):
    """{assembly: bytes} of the stripped assemblies the build converted (IL2CPP's BackUpThisFolder Managed folder)."""
    out = {}
    for path in glob.glob(os.path.join(glob.escape(variant_dir), "**", "Managed", "*.dll"), recursive=True):
        out[os.path.basename(path)[:-4]] = os.path.getsize(path)
    return dict(sorted(out.items()))


def size_build_dir(builds, level, variant, build_config=None):
    """The folder of the level's player of variant under builds: the one build.txt of that configuration (by default
    the size configuration of the level) and variant."""
    build_config = build_config or size_build_config(level)
    found = []
    for path in glob.glob(os.path.join(glob.escape(os.path.abspath(builds)), "**", "build.txt"), recursive=True):
        facts = P.read_build(os.path.dirname(path))
        if facts.get("config") == build_config and facts.get("variant") == variant:
            found.append(os.path.dirname(path))
    if len(found) != 1:
        raise GateError("{}: {} builds of {} for {} (one wanted): {}".format(builds, len(found), variant,
                                                                            build_config, found))
    return found[0]


SIZE_UNSHIPPED = re.compile(r"_BackUpThisFolder_ButDontShipItWithYourGame|\.dSYM$")


def size_file(variant_dir, pattern):
    """The one shipped file of the player that matches pattern: IL2CPP's backup folder (and macOS's symbol bundle in
    it, which holds another GameAssembly.dylib) is not part of the player."""
    found = [path for path in glob.glob(os.path.join(glob.escape(variant_dir), "**", pattern), recursive=True)
             if not any(SIZE_UNSHIPPED.search(part) for part in os.path.relpath(path, variant_dir).split(os.sep))]
    if len(found) != 1:
        raise GateError("{}: {} files match {} (one wanted)".format(variant_dir, len(found), pattern))
    return found[0]


def size_expected_ids(cfg, config):
    """The rows the configuration's player must run: built without a row define (no Awaitable, no CFE ValueTask) but
    those of its "rows" (full: Awaitable, #224), and for base the hand-written twins only."""
    c = PROJECT_CONFIGS[config]
    role = "cfe" if c["cfe"] else "nope"
    return [r["id"] for f in built_catalogue(cfg, set(c.get("rows", ())))["families"] for r in f["rows"]
            if role in r["variants"] and (config != "base" or r["library"] == "hand")]


# What a player prints when it crashes, exit code 0 or not (#192, #298): players.py's pattern, IL2CPP's signal handler,
# Mono's, and the line of a Mono player that crashed without an X display.
PLAYER_CRASH = P.SHUTDOWN_CRASH


def size_runtime_problems(data, facts, build_config, backend, level):
    """The runtime facts a size or stripped player wrote (PlayerEnvironment) must be its build's: the build
    configuration, the Editor, the backend, the stripping level, a Release player."""
    rt = data.get("runtime") if isinstance(data.get("runtime"), dict) else {}
    return ["the player's {} is {!r}, not {!r}".format(key, rt.get(key), value)
            for key, value in (("player_config", build_config), ("unity_version", facts.get("unity_version")),
                               ("scripting_backend", backend), ("managed_stripping", level.capitalize()),
                               ("development_build", False)) if rt.get(key) != value]


def player_log_problems(player_log):
    """A player's log must exist and hold no crash (#192: a player can crash at quit and still exit 0)."""
    if not os.path.exists(player_log):
        return ["no player log ({})".format(os.path.basename(player_log))]
    with open(player_log, encoding="utf-8", errors="replace") as fh:
        crash = next((line.strip() for line in fh if PLAYER_CRASH.search(line)), None)
    return ["the player crashed, though it reported (#192): {}".format(crash[:200])] if crash else []


def size_smoke_assemblies(config):
    """The assemblies a size player of config lists as optimized (PlayerEnvironment, P-13): the variant, the harness,
    the player, UniTask, and the configuration's library."""
    c = PROJECT_CONFIGS[config]
    return sorted(set(P.MEASURED_ASSEMBLIES) | {"NOPE.Regression." + c["variant"], "UniTask"}
                  | ({NOPE_RUNTIME_ASSEMBLY} if c["nope"] else set()) | ({CFE_ASSEMBLY} if c["cfe"] else set()))


def size_smoke(cfg, config, variant_dir, facts, out, level, launcher, backend="IL2CPP", build_config=None):
    """Runs the player once in verify mode (every row: its checksum twice, its allocation): the player must be the
    build of the configuration and level (its runtime facts, its optimized assemblies), run every row the configuration
    builds, and return one checksum per family (checksums: {family: checksum}, which sizes-report compares across the
    configurations); its log must hold no crash (#192: a player can crash at quit and still exit 0). Frame-sliced, as
    every head-to-head player runs (README, "Players"). In the tight loop, 4 of the 8 smoke runs of run 48770156266 hit
    #192's crash at quit (SIGSEGV at 0x20, after their output was complete), one with a non-zero exit; no frame-sliced
    player process has logged it. Frame-slicing avoids that crash here; it does not fix it. backend and build_config:
    the stripped players' (#83: Mono, mono-stripping-<level>) instead of a size build's."""
    build_config = build_config or size_build_config(level)
    name = "smoke-{}-{}{}.json".format(config, "" if backend == "IL2CPP" else backend.lower() + "-", level)
    out_file = os.path.join(out, name)
    log = os.path.join(out, "run.log")
    player_log = os.path.join(out, "logs", name[:-5] + ".log")
    cmd = launcher + [P.executable(variant_dir, facts), "-batchmode", "-nographics", "-logFile", player_log,
                      "-regressionMode", "verify", "-regressionRole", config, "-regressionOut", out_file,
                      P.FRAMES_OPTION, str(PLAYER_FRAMES)]
    for stale in (out_file, player_log):  # an earlier run's, in the same --out
        if os.path.exists(stale):
            os.remove(stale)
    try:
        seconds = P.player_process(cmd, log, out_file)
    except P.Refused as e:
        return {"ok": False, "file": name, "problems": ["the player refused to report: {}".format(e)]}
    except GateError as e:
        return {"ok": False, "file": name, "problems": [str(e).splitlines()[0]]}
    data = load(out_file)
    rows = data.get("rows") or []
    problems = []
    c = PROJECT_CONFIGS[config]
    if data.get("mode") != "verify" or data.get("role") != config or data.get("variant") != c["variant"]:
        problems.append("{} is {} mode of {} as {}, not verify of {} as {}".format(
            name, data.get("mode"), data.get("variant"), data.get("role"), c["variant"], config))
    problems += size_runtime_problems(data, facts, build_config, backend, level)
    rt = data.get("runtime") if isinstance(data.get("runtime"), dict) else {}
    assemblies = rt.get("assemblies") if isinstance(rt.get("assemblies"), dict) else {}
    if sorted(assemblies) != size_smoke_assemblies(config):
        problems.append("the player lists the assemblies {}, not {} (P-13)".format(sorted(assemblies),
                                                                                  size_smoke_assemblies(config)))
    for assembly, modes in sorted(assemblies.items()):
        if not is_text(modes) or "DisableOptimizations" in modes or "no DebuggableAttribute" in modes:
            problems.append("{} is not known to be optimized ({!r}): P-13".format(assembly, modes))
    want = size_expected_ids(cfg, config)
    if [r.get("id") for r in rows] != want:
        problems.append("ran {} rows, not the {} it builds".format(len(rows), len(want)))
    if data.get("frame_slice_ops") != PLAYER_FRAMES:
        problems.append("ran with frame_slice_ops {!r}, not {}".format(data.get("frame_slice_ops"), PLAYER_FRAMES))
    by_family = {}
    fam = family_of(cfg)
    for r in rows:
        if r.get("checksum_stable") is not True:
            problems.append("{}: the checksum changed between calls".format(r.get("id")))
        by_family.setdefault((fam.get(r.get("id")) or {}).get("id"), set()).add(r.get("checksum"))
    for f, sums in sorted(by_family.items(), key=lambda x: str(x[0])):
        if len(sums) != 1:
            problems.append("{}: its rows return {} checksums".format(f, len(sums)))
    problems += player_log_problems(player_log)
    return {"ok": not problems, "file": name, "rows": len(rows), "frame_slice_ops": data.get("frame_slice_ops"),
            "seconds": round(seconds, 1), "problems": problems,
            "checksums": {f: sorted(sums)[0] for f, sums in sorted(by_family.items(), key=lambda x: str(x[0]))
                          if len(sums) == 1 and f is not None}}


def size_lock_problems(project, manifest, toolchain, record):
    """Packages/packages-lock.json of a size project after its builds: each package of manifest.json resolved to the
    version it asks for, none but the build toolchain brought in another package (a dependency NOPE's package
    gained would be built into nope's player and counted as NOPE's), and the lock holds nothing that neither of them
    reaches. Records unity_packages (the manifest's packages, resolved) and unity_lock (every package the lock holds,
    with its version)."""
    path = os.path.join(project, "Packages", "packages-lock.json")
    if not os.path.exists(path):
        record["unity_packages"], record["unity_lock"] = {}, {}
        return ["{} is missing: the builds did not resolve the project's packages, or --project is not the project "
                "they built".format(os.path.relpath(path, project))]
    lock = load(path).get("dependencies")
    lock = lock if isinstance(lock, dict) else {}
    record["unity_packages"] = {k: (lock.get(k) or {}).get("version") for k in sorted(manifest)}
    record["unity_lock"] = {k: (v or {}).get("version") for k, v in sorted(lock.items())}
    out = ["Packages/packages-lock.json resolves {} {}, but manifest.json asks for {}".format(
        k, record["unity_packages"][k], v) for k, v in sorted(manifest.items()) if record["unity_packages"][k] != v]
    def reach(starts):
        reached, todo = set(), list(starts)
        while todo:
            k = todo.pop()
            if k not in reached:
                reached.add(k)
                todo += list(((lock.get(k) or {}).get("dependencies") or {}))
        return reached

    reached = reach(k for k in manifest if k not in toolchain)
    brought = sorted(reached - set(manifest))
    if brought:
        out.append("the project's packages bring in {}: a size build would count them as a library's".format(
            ", ".join(brought)))
    # A package the lock holds that nothing reaches (#83; Neon's note on #210's delta): Unity built it into the player
    # all the same, and the size of a configuration would hold it unnoticed.
    orphans = sorted(set(lock) - reached - reach(toolchain))
    if orphans:
        out.append("Packages/packages-lock.json holds {}, which neither manifest.json nor the build toolchain reaches: "
                   "a size build would count them as a library's".format(", ".join(orphans)))
    return out


def link_xml_problems(project, variant):
    """#83: the linker files of a size project. The one players.py's generate() writes (Assets/link.xml: the harness,
    the player and the variant, whose rows are the call sites, whole; two mscorlib attributes P-13 reads), which names
    neither NOPE.Runtime nor UniTask, so the linker treats both as a game's; no other in the project's Assets or Packages,
    or in NOPE's package (release.py package-check refuses one there too)."""
    out = []
    found = sorted(os.path.relpath(path, project) for folder in ("Assets", "Packages")
                   for path in glob.glob(os.path.join(glob.escape(project), folder, "**", "*"), recursive=True)
                   if os.path.basename(path).lower() == "link.xml")
    found += sorted(os.path.relpath(path, REPO) for path in glob.glob(
        os.path.join(glob.escape(NOPE_PACKAGE_DIR), "**", "*"), recursive=True) if os.path.basename(path).lower() == "link.xml")
    if found != [os.path.join("Assets", "link.xml")]:
        out.append("the linker files are {}, not Assets/link.xml alone".format(", ".join(found) or "none"))
    path = os.path.join(project, "Assets", "link.xml")
    if os.path.exists(path):
        with open(path, encoding="utf-8") as fh:
            text = fh.read()
        if text != P.link_xml([variant]):
            out.append("Assets/link.xml is not the one players.py writes for {}: a linker file that keeps more would "
                       "hide what stripping does to NOPE".format(variant))
    return out


# The linker roots a size project's own sources hold (#224; Opus N2 of #222): the players' two entry points, which Unity
# calls at start-up. Each roots its own method, in an assembly that never references NOPE.Runtime. Any other root in
# the sources the project compiles (the harness, the variant's rows, the players, their build script), such as a
# [DynamicDependency(..., "NOPE.Runtime")] or an IUnityLinkerProcessor that hands the linker a link.xml during the
# build, could keep NOPE code that no row calls; High's check (stripped_build_problems) only sees a whole assembly kept.
SIZE_LINKER_ROOTS = {
    ("Assets/Regression/Player/Runtime/PlayerMain.cs", "RuntimeInitializeOnLoadMethod"): 1,
    ("Assets/Regression/{}/HeadToHeadPlayer.cs".format(PLAYER_H2H_FOLDER), "RuntimeInitializeOnLoadMethod"): 1,
}
# What players.py writes in a size project's response files (write_assembly): a csc.rsp beside an assembly definition
# with its defines and language version. A response file can also hand the compiler references (-r:) or resources
# (-resource:, a linker descriptor among them), and Unity reads one at the root of Assets, or an mcs.rsp, for every
# assembly; NOPE's package holds none (release.py package-check).
SIZE_RSP_LINE = re.compile(r"-define:[A-Za-z_][A-Za-z0-9_]*|-langversion:[A-Za-z0-9.]+")


def unity_compiles(rel):
    """Whether Unity imports a path of a project or a package: it skips a file or folder whose name starts with "." or
    ends with "~"."""
    return not any(part.startswith(".") or part.endswith("~") for part in rel.replace(os.sep, "/").split("/"))


def size_source_problems(project):
    """#224: the C# sources and response files a size project compiles, its own (Assets) and NOPE's package's: no
    linker root but SIZE_LINKER_ROOTS (cs_source.linker_roots, so a comment or a string does not count), and no response
    file but players.py's csc.rsp beside an assembly definition, of defines and a language version."""
    out = []
    roots = {}
    places = [(os.path.join(project, "Assets"), lambda rel: "Assets/" + rel),
              (os.path.join(project, "Packages"), lambda rel: "Packages/" + rel),
              (NOPE_PACKAGE_DIR, lambda rel: repo_path(os.path.join(NOPE_PACKAGE_DIR, rel)))]
    for top, name in places:
        for path in sorted(glob.glob(os.path.join(glob.escape(top), "**", "*"), recursive=True)):
            rel = os.path.relpath(path, top).replace(os.sep, "/")
            if not os.path.isfile(path) or not unity_compiles(rel):
                continue
            where = name(rel)
            lower = rel.lower()
            if lower.endswith(".cs"):
                try:
                    with open(path, encoding="utf-8-sig") as fh:
                        found = cs_source.linker_roots(fh.read())
                except (OSError, UnicodeDecodeError, cs_source.CsSyntaxError) as e:
                    out.append("{}: cannot be read for linker roots: {}".format(where, e))
                    continue
                for line, root in found:
                    key = (where, root[:-len("Attribute")] if root.endswith("Attribute") and root != "Attribute"
                           else root)
                    roots.setdefault(key, []).append(line)
            elif lower.endswith(".rsp"):
                folder = os.path.dirname(path)
                with open(path, encoding="utf-8", errors="replace") as fh:
                    lines = [x.strip() for x in fh.read().splitlines() if x.strip()]
                bad = [x for x in lines if not SIZE_RSP_LINE.fullmatch(x)]
                if (not where.startswith("Assets/Regression/") or os.path.basename(path) != "csc.rsp"
                        or len(glob.glob(os.path.join(glob.escape(folder), "*.asmdef"))) != 1 or bad):
                    out.append("{}: a response file gives the compiler more than players.py's defines and language "
                               "version beside an assembly definition{}: it could add a reference or a linker "
                               "descriptor".format(where, " ({})".format(", ".join(repr(x) for x in bad[:3]))
                                                   if bad else ""))
    for (where, root), lines in sorted(roots.items()):
        allowed = SIZE_LINKER_ROOTS.get((where, root), 0)
        if len(lines) > allowed:
            out.append("{} line {} names {}: the linker would keep what it roots, which no row calls{}".format(
                where, ", ".join(str(n) for n in lines), root,
                "" if not allowed else " (the entry point holds {}, this file {})".format(allowed, len(lines))))
    return out


def size_project_problems(config, project, record):
    """The size project after its builds: manifest.json as sizes-setup wrote it (besides Unity's build toolchain), the
    lock (size_lock_problems), its linker files (link_xml_problems), and its sources' linker roots and response files
    (size_source_problems, #224). Records build_toolchain and the lock."""
    out = []
    want = size_manifest(config, project)["dependencies"]
    got = load(os.path.join(project, "Packages", "manifest.json")).get("dependencies", {})
    extra = sorted(k for k in set(got) - set(want) if BUILD_TOOLCHAIN.match(k))
    if {k: v for k, v in got.items() if k not in extra} != want:
        # A builder that merged Unity's default packages into the manifest (round 1: 18 MB became 47 MB).
        out.append("Packages/manifest.json is not the one sizes-setup writes (besides Unity's build toolchain): {}".format(
            json.dumps(got, sort_keys=True)))
    out += size_lock_problems(project, got, extra, record)
    record["build_toolchain"] = extra
    out += link_xml_problems(project, PROJECT_CONFIGS[config]["variant"])
    out += size_source_problems(project)
    return out


def stripped_build_problems(what, managed, smaller, larger, assembly=NOPE_RUNTIME_ASSEMBLY):
    """#83: the assembly (NOPE.Runtime.dll) of the `smaller` level's player must be smaller than the `larger` level's,
    or the linker did not strip it there (a linker file or attribute kept it whole)."""
    a, b = (managed.get(level, {}).get(assembly) for level in (smaller, larger))
    if not (isinstance(a, int) and isinstance(b, int)):
        return []  # the player lacks its library: a problem of its own
    if a >= b:
        return ["{}: {}.dll is {:,} B at {} and {:,} B at {}: the linker did not strip it, so something keeps "
                "it whole".format(what, assembly, a, smaller.capitalize(), b, larger.capitalize())]
    return []


# The Mono players' evidence that the linker ran where it should (#222 review): NOPE.Runtime.dll smaller at High than
# at Disabled and at Minimal, and at Minimal, which keeps a package's assemblies but still rewrites them, UniTask.dll
# smaller than at Disabled (run 48882065072: 476,672 B at Disabled, 472,064 B at Minimal).
MONO_STRIPPING_WITNESSES = (("high", "disabled", NOPE_RUNTIME_ASSEMBLY), ("high", "minimal", NOPE_RUNTIME_ASSEMBLY),
                            ("minimal", "disabled", "UniTask"))


def mono_stripping_problems(managed):
    return [p for smaller, larger, assembly in MONO_STRIPPING_WITNESSES
            for p in stripped_build_problems("Mono", managed, smaller, larger, assembly)]


def sizes_measure(args):
    cfg = load_catalogue()
    c = SIZE_CONFIGS[args.config]
    out = os.path.abspath(args.out)
    os.makedirs(os.path.join(out, "logs"), exist_ok=True)
    if not getattr(args, "keep_log", False):
        # sizes-local measures its four configurations into one folder: it empties run.log once (#220 review, N1).
        open(os.path.join(out, "run.log"), "w", encoding="utf-8").close()
    launcher = shlex.split(args.launcher) if args.launcher else []
    project = os.path.abspath(args.project or os.path.join(SIZE_PROJECTS, args.config))
    version = project_unity_version(project)
    asset = player_cfe_asset(version)
    record = {"schema": 1, "suite": "head-to-head", "kind": SIZE_KIND, "config": args.config,
              "what": size_what(args.config, version), "variant": c["variant"], "defines": list(c["defines"]),
              "machine": R.machine(),
              "event": os.environ.get("GITHUB_EVENT_NAME") or "local", "date": time.strftime("%Y-%m-%d", time.gmtime()),
              "commit": R.git("rev-parse", "HEAD"), "head": os.environ.get("H2H_HEAD_SHA") or None,
              "describe": R.git("log", "-1", "--format=%h %s"),
              "changes": R.git("status", "--porcelain", "--", R.RUNTIME_PATH, os.path.relpath(SUITE, REPO),
                               os.path.relpath(P.PLAYER_SRC, REPO)) != "",
              "github": {k: os.environ.get(v) for k, v in (("server_url", "GITHUB_SERVER_URL"),
                                                           ("repository", "GITHUB_REPOSITORY"),
                                                           ("run_id", "GITHUB_RUN_ID"), ("run_attempt", "GITHUB_RUN_ATTEMPT"),
                                                           ("sha", "GITHUB_SHA"))},
              "problems": [], "levels": {}}
    if getattr(args, "started", None):
        record["started"] = args.started  # sizes-local: when the run of the four configurations started
    record["problems"] += size_project_problems(args.config, project, record)
    if c["cfe"]:
        pin = cfg["cfe"]
        plugin = os.path.join(project, "Assets", "Regression", "Plugins", pin["package"], pin["package"] + ".dll")
        got_sha = sha256_file(plugin) if os.path.exists(plugin) else None
        if got_sha != pin["dll_sha256"].get(asset):
            record["problems"].append("the project's {}.dll has SHA-256 {}, but catalogue.json pins {} for CFE {}'s {} "
                                      "asset".format(pin["package"], got_sha, pin["dll_sha256"].get(asset),
                                                     pin["version"], asset))
        record["cfe"] = {"version": pin["version"], "asset": asset, "dll_sha256": got_sha}
    for level in SIZE_LEVELS:
        d = size_build_dir(args.builds, level, c["variant"])
        facts = P.read_build(d)
        for key, value in (("result", "Succeeded"), ("scripting_backend", "IL2CPP"), ("configuration", "Release"),
                           ("il2cpp_code_generation", "OptimizeSpeed"), ("managed_stripping", level.capitalize()),
                           ("extra_defines", ";".join(c["defines"])), ("editor_code_optimization", "Release"),
                           ("unity_version", version)):
            if facts.get(key) != value:
                record["problems"].append("{}: build.txt's {} is {!r}, not {!r}".format(level, key, facts.get(key), value))
        P.check_variant(d, args.config, c["variant"])
        binary_path = size_file(d, "GameAssembly.so" if facts.get("target") == "StandaloneLinux64" else "GameAssembly.dylib")
        binary = binary_sizes(binary_path)
        if not binary["section_list"] or binary["sections"] <= 0 or binary["code"] <= 0:
            record["problems"].append("{}: {} has {} loaded sections and {} B of code: not a player's code".format(
                level, binary["file"], len(binary["section_list"]), binary["code"]))
        binary["cross_check"] = size_cross_check(binary_path, binary)
        if binary["cross_check"] is None:
            record["problems"].append("{}: no size tool on this host reads {} ({}), so its sections are not "
                                      "cross-checked".format(level, binary["file"], binary["format"]))
        elif not binary["cross_check"].endswith(" agrees on {} sections".format(len(binary["section_list"]))):
            record["problems"].append("{}: {}".format(level, binary["cross_check"]))
        if binary["unnamed_code"]:
            record["problems"].append("{}: instruction sections that the code column does not count: {}".format(
                level, ", ".join(binary["unnamed_code"])))
        managed = managed_sizes(d)
        if NOPE_RUNTIME_ASSEMBLY in managed and not c["nope"] or CFE_ASSEMBLY in managed and not c["cfe"]:
            record["problems"].append("{}: the player holds another library: {}".format(level, sorted(managed)))
        if c["nope"] and NOPE_RUNTIME_ASSEMBLY not in managed or c["cfe"] and CFE_ASSEMBLY not in managed:
            record["problems"].append("{}: the player lacks its library: {}".format(level, sorted(managed)))
        smoke = size_smoke(cfg, args.config, d, facts, out, level, launcher)
        record["problems"] += ["{}: smoke run: {}".format(level, p) for p in smoke["problems"]]
        record["levels"][level] = {
            "build": {k: facts.get(k) for k in ("config", "variant", "unity_version", "scripting_backend",
                                                "il2cpp_compiler_configuration", "il2cpp_code_generation",
                                                "managed_stripping", "extra_defines", "variant_defines", "target",
                                                "build_seconds", "total_size")},
            "binary": binary,
            "metadata_bytes": os.path.getsize(size_file(d, "global-metadata.dat")),
            "cpp_bytes": cpp_groups(d),
            "managed_bytes": managed,
            "smoke": smoke,
        }
        print("{} {}: sections {:,} B, code {:,} B, {} {:,} B; smoke {}".format(
            args.config, level, binary["sections"], binary["code"], binary["file"], binary["file_bytes"],
            "ok" if smoke["ok"] else "FAILED"))
    if c["nope"]:
        record["problems"] += stripped_build_problems("IL2CPP", {lv: v["managed_bytes"] for lv, v in
                                                                 record["levels"].items()}, "high", "minimal")
    with open(os.path.join(out, "sizes-{}.json".format(args.config)), "w", encoding="utf-8") as fh:
        dump(record, fh)
    for p in record["problems"]:
        print("::error title=Head-to-head sizes::" + p.splitlines()[0])
    return 1 if record["problems"] else 0


# ---- stripped players (#83, #224): NOPE in Mono players at every managed stripping level, and in IL2CPP at High

# The stripped players of the gate (#83; .github/workflows/code-size.yml, job mono-players): the project of full (NOPE as
# its package, both backends, a link.xml that never names it; #224), built by RegressionPlayerBuild.cs's
# mono-stripping-<level> configurations and its il2cpp-size-high one, and run once each as sizes-measure runs a size
# build, then once in the head-to-head players' adapters mode (size_adapters). CSharpFunctionalExtensions 3.7.0 fails in
# a Unity 6 Mono player at Minimal and High (docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt).
# The size builds of nope and both are IL2CPP players at Minimal and High too, without Awaitable's rows or the adapters.
STRIPPED_CONFIG = "full"
STRIPPED_LEVELS = ("disabled", "minimal", "high")
STRIPPED_IL2CPP_LEVELS = ("high",)
STRIPPED_KIND = "stripped players"
# The size project whose Unity packages the stripped players' must equal (read_stripped): it differs from full's in
# its defines and rows only.
STRIPPED_PACKAGES_OF = "both"


def stripped_build_config(level):
    """The configuration of Regression/Player/Editor/RegressionPlayerBuild.cs that builds a stripped Mono player."""
    return "mono-stripping-" + level


# What each of NOPE's Unity adapters must return in a stripped player of full (Scenarios/Nope/NopeAdapters.cs, #224):
# "ok " and the value, or the error's kind (its message is Unity's). The requests read a file of 44 bytes over file://
# (NopeAdapters.Json) and a loopback port that nothing listens on: no network.
ADAPTER_LOADOUT = "ok level 7, weapon sword, slots 3,1,4"
ADAPTER_CHECKS = {
    "json.from": ADAPTER_LOADOUT,
    "json.overwrite": "ok level 2, weapon bow, slots -",
    "json.empty": "EmptyJson",
    "json.invalid": "InvalidJson",
    "web.text.unitask": ADAPTER_LOADOUT,
    "web.bytes.unitask": "ok 44 bytes",
    "web.refused.unitask": "ConnectionError",
    "web.text.awaitable": ADAPTER_LOADOUT,
    "web.bytes.awaitable": "ok 44 bytes",
    "web.refused.awaitable": "ConnectionError",
}


# What NOPE's Unity adapters allocate in a release player (Scenarios/Nope/NopeAdapters.cs, Allocation, #164), in the
# order the player measures them: (id, what one unit is, the row by hand it compares with or None, what it does). The
# allocation suite cannot measure a request in Unity, which completes over frames; this table is where Unity's numbers
# are. Advisory (B-6): reported in the gate's job summary and never gated. A row the player could not measure says why.
ADAPTER_ALLOCATION = (
    ("frames", "frame", None, "a frame of the player loop, no request"),
    ("hand.text", "request", None, "by hand: UnityWebRequest.Get, SendWebRequest, downloadHandler.text, Dispose"),
    ("hand.bytes", "request", None, "by hand: the same with downloadHandler.data"),
    ("hand.sent", "request", None, "by hand: UnityWebRequest.Get, SendWebRequest, Dispose"),
    ("hand.refused", "request", None, "by hand: a request to a refused port, its error and responseCode read"),
    ("unitask.text", "request", "hand.text", "NopeWebRequest.GetTextUniTask"),
    ("unitask.bytes", "request", "hand.bytes", "NopeWebRequest.GetBytesUniTask"),
    ("unitask.send", "request", "hand.sent", "NopeWebRequest.SendUniTask, the request the caller's"),
    ("unitask.refused", "request", "hand.refused", "NopeWebRequest.GetTextUniTask to a refused port"),
    ("awaitable.text", "request", "hand.text", "NopeWebRequest.GetTextAwaitable"),
    ("awaitable.bytes", "request", "hand.bytes", "NopeWebRequest.GetBytesAwaitable"),
    ("awaitable.send", "request", "hand.sent", "NopeWebRequest.SendAwaitable, the request the caller's"),
    ("awaitable.refused", "request", "hand.refused", "NopeWebRequest.GetTextAwaitable to a refused port"),
    ("hand.error", "read", None, "by hand: error and responseCode of a refused request that has finished"),
    ("toresult.succeeded", "read", None, "ToResult() of a request that succeeded"),
    ("toresult.failed", "read", "hand.error", "ToResult() of a refused request"),
)


def adapter_allocation(data):
    """The rows of ADAPTER_ALLOCATION in an adapters file: ({id: {growth, count, frames, collections} or {failed}},
    problems). Every row, in order, each "growth count frames collections" (whole numbers, count above 0) or "failed: "
    and why; anything else is a problem of the player, not a number to report."""
    want = [a[0] for a in ADAPTER_ALLOCATION]
    rows = data.get("allocation")
    rows = [r for r in rows if isinstance(r, dict)] if isinstance(rows, list) else []
    if [r.get("id") for r in rows] != want:
        return {}, ["measured the allocation rows {}, not {}".format([r.get("id") for r in rows], want)]
    out, problems = {}, []
    for r in rows:
        v = r.get("value")
        if isinstance(v, str) and v.startswith("failed: "):
            out[r["id"]] = {"failed": v[len("failed: "):]}
            continue
        parts = v.split(" ") if isinstance(v, str) else []
        if len(parts) != 4 or not all(re.fullmatch(r"-?[0-9]+", x) for x in parts) or int(parts[1]) <= 0:
            problems.append("the allocation row {} is {!r}, not growth, count, frames and collections".format(r["id"], v))
            continue
        out[r["id"]] = dict(zip(("growth", "count", "frames", "collections"), map(int, parts)))
    return out, problems


def size_adapters(variant_dir, facts, out, level, launcher, backend, build_config):
    """Runs a stripped player of full once in the head-to-head players' adapters mode (Player/HeadToHeadPlayer.cs,
    #224): it must be the build of its level and backend (its runtime facts), return what ADAPTER_CHECKS holds for each
    check, in that order, over frames of the player loop, and log no crash."""
    name = "adapters-{}-{}{}.json".format(STRIPPED_CONFIG, "" if backend == "IL2CPP" else backend.lower() + "-", level)
    out_file = os.path.join(out, name)
    player_log = os.path.join(out, "logs", name[:-5] + ".log")
    cmd = launcher + [P.executable(variant_dir, facts), "-batchmode", "-nographics", "-logFile", player_log,
                      "-headToHeadMode", "adapters", "-headToHeadRole", STRIPPED_CONFIG, "-headToHeadOut", out_file]
    for stale in (out_file, player_log):
        if os.path.exists(stale):
            os.remove(stale)
    try:
        seconds = P.player_process(cmd, os.path.join(out, "run.log"), out_file)
    except P.Refused as e:
        return {"ok": False, "file": name, "problems": ["the player refused to report: {}".format(e)]}
    except GateError as e:
        return {"ok": False, "file": name, "problems": [str(e).splitlines()[0]]}
    data = load(out_file)
    problems = []
    variant = PROJECT_CONFIGS[STRIPPED_CONFIG]["variant"]
    if data.get("mode") != "adapters" or data.get("role") != STRIPPED_CONFIG or data.get("variant") != variant:
        problems.append("{} is {} mode of {} as {}, not adapters of {} as {}".format(
            name, data.get("mode"), data.get("variant"), data.get("role"), variant, STRIPPED_CONFIG))
    problems += size_runtime_problems(data, facts, build_config, backend, level)
    rows = [r for r in data.get("rows") or [] if isinstance(r, dict)]
    got = {r.get("id"): r.get("value") for r in rows}
    if [r.get("id") for r in rows] != list(ADAPTER_CHECKS):
        problems.append("ran the checks {}, not {}".format([r.get("id") for r in rows], list(ADAPTER_CHECKS)))
    problems += ["{} returned {!r}, not {!r}".format(i, got[i], want) for i, want in ADAPTER_CHECKS.items()
                 if i in got and got[i] != want]
    frames = data.get("frames")
    if not (R.is_int(frames) and frames > 0):
        problems.append("ran in {!r} frames: the requests did not wait for the player loop".format(frames))
    allocation, wrong = adapter_allocation(data)
    problems += wrong + player_log_problems(player_log)
    return {"ok": not problems, "file": name, "checks": len(rows), "frames": frames, "seconds": round(seconds, 1),
            "allocation": allocation, "problems": problems}


def stripped_player(cfg, args, record, out, launcher, label, level, backend, build_config, checks):
    """One stripped player of full: its build facts (checks: {fact: value}, besides the result, configuration and
    defines every player has), its variant and library, a smoke run and the adapters' run. Returns its entry of the
    record; its problems go to the record's, each prefixed with label."""
    c = PROJECT_CONFIGS[STRIPPED_CONFIG]
    d = size_build_dir(args.builds, level, c["variant"], build_config)
    facts = P.read_build(d)
    for key, value in (("result", "Succeeded"), ("config", build_config), ("scripting_backend", backend),
                       ("configuration", "Release"), ("managed_stripping", level.capitalize()),
                       ("extra_defines", ";".join(c["defines"])), ("editor_code_optimization", "Release")) + checks:
        if facts.get(key) != value:
            record["problems"].append("{}: build.txt's {} is {!r}, not {!r}".format(label, key, facts.get(key), value))
    P.check_variant(d, STRIPPED_CONFIG, c["variant"])
    managed = managed_sizes(d)
    if NOPE_RUNTIME_ASSEMBLY not in managed:
        record["problems"].append("{}: the player lacks its library: {}".format(label, sorted(managed)))
    smoke = size_smoke(cfg, STRIPPED_CONFIG, d, facts, out, level, launcher, backend=backend, build_config=build_config)
    record["problems"] += ["{}: smoke run: {}".format(label, p) for p in smoke["problems"]]
    adapters = size_adapters(d, facts, out, level, launcher, backend, build_config)
    record["problems"] += ["{}: NOPE's Unity adapters: {}".format(label, p) for p in adapters["problems"]]
    print("{} {} {}: NOPE.Runtime.dll {}; smoke {}; adapters {}".format(
        STRIPPED_CONFIG, backend, level,
        fmt_size(managed[NOPE_RUNTIME_ASSEMBLY]) if NOPE_RUNTIME_ASSEMBLY in managed else "missing",
        "ok" if smoke["ok"] else "FAILED", "ok" if adapters["ok"] else "FAILED"))
    return {"build": {k: facts.get(k) for k in ("config", "variant", "unity_version", "scripting_backend",
                                                "managed_stripping", "extra_defines", "variant_defines", "target",
                                                "build_seconds", "total_size")},
            "managed_bytes": {k: n for k, n in managed.items() if k in (NOPE_RUNTIME_ASSEMBLY, "UniTask")},
            "smoke": smoke, "adapters": adapters}


def stripped_measure(args):
    cfg = load_catalogue()
    config = STRIPPED_CONFIG
    c = PROJECT_CONFIGS[config]
    out = os.path.abspath(args.out)
    os.makedirs(os.path.join(out, "logs"), exist_ok=True)
    open(os.path.join(out, "run.log"), "w", encoding="utf-8").close()
    launcher = shlex.split(args.launcher) if args.launcher else []
    project = os.path.abspath(args.project or os.path.join(SIZE_PROJECTS, config))
    record = {"schema": 1, "suite": "head-to-head", "kind": STRIPPED_KIND, "config": config, "what": c["what"],
              "variant": c["variant"], "defines": list(c["defines"]), "rows": list(c["rows"]), "backend": "Mono",
              "machine": R.machine(),
              "event": os.environ.get("GITHUB_EVENT_NAME") or "local", "date": time.strftime("%Y-%m-%d", time.gmtime()),
              "commit": R.git("rev-parse", "HEAD"), "head": os.environ.get("H2H_HEAD_SHA") or None,
              "describe": R.git("log", "-1", "--format=%h %s"),
              "changes": R.git("status", "--porcelain", "--", R.RUNTIME_PATH, os.path.relpath(SUITE, REPO),
                               os.path.relpath(P.PLAYER_SRC, REPO)) != "",
              "github": {k: os.environ.get(v) for k, v in (("server_url", "GITHUB_SERVER_URL"),
                                                           ("repository", "GITHUB_REPOSITORY"),
                                                           ("run_id", "GITHUB_RUN_ID"), ("run_attempt", "GITHUB_RUN_ATTEMPT"),
                                                           ("sha", "GITHUB_SHA"))},
              "problems": [], "levels": {}, "il2cpp_levels": {}}
    record["problems"] += size_project_problems(config, project, record)
    for level in STRIPPED_LEVELS:
        record["levels"][level] = stripped_player(cfg, args, record, out, launcher, level, level, "Mono",
                                                  stripped_build_config(level), ())
    for level in STRIPPED_IL2CPP_LEVELS:
        # The size builds' IL2CPP settings (il2cpp-size-<level>), with full's rows and the adapters.
        record["il2cpp_levels"][level] = stripped_player(
            cfg, args, record, out, launcher, "IL2CPP " + level, level, "IL2CPP", size_build_config(level),
            (("il2cpp_code_generation", "OptimizeSpeed"),))
    record["problems"] += mono_stripping_problems({lv: v["managed_bytes"] for lv, v in record["levels"].items()})
    # At IL2CPP High too, the linker ran: NOPE.Runtime.dll is smaller than in the Mono player at Disabled.
    record["problems"] += stripped_build_problems(
        "IL2CPP High against Mono", {"high": record["il2cpp_levels"]["high"]["managed_bytes"],
                   "disabled": record["levels"]["disabled"]["managed_bytes"]}, "high", "disabled")
    with open(os.path.join(out, "stripped-{}.json".format(config)), "w", encoding="utf-8") as fh:
        dump(record, fh)
    for p in record["problems"]:
        print("::error title=Stripped players::" + p.splitlines()[0])
    return 1 if record["problems"] else 0


# ---- the report: what each library adds to base

def read_sizes(paths, configs=tuple(SIZE_CONFIGS)):
    """The size files of one commit, one per configuration of `configs`, in that order: {config: record}. GateError for
    a file that is not one or lacks a level or the packages its project resolved, a configuration twice, missing or
    not in `configs`, or files of other commits, Unity versions, targets, binary formats or architectures, or of
    projects that resolved other Unity packages (but NOPE's own)."""
    records = {}
    for path in paths:
        r = load(path)
        if not isinstance(r, dict) or r.get("kind") != SIZE_KIND or r.get("config") not in configs:
            raise GateError("{}: not a size file of sizes-measure{}".format(
                path, "" if configs == tuple(SIZE_CONFIGS) else " of " + ", ".join(configs)))
        if r["config"] in records:
            raise GateError("{}: a second file of {}".format(path, r["config"]))
        if sorted(r.get("levels") or {}) != sorted(SIZE_LEVELS):
            raise GateError("{}: levels {}, not {}".format(path, sorted(r.get("levels") or {}), list(SIZE_LEVELS)))
        if not isinstance(r.get("unity_packages"), dict):
            raise GateError("{}: no record of the Unity packages its project resolved".format(path))
        records[r["config"]] = r
    missing = [c for c in configs if c not in records]
    if missing:
        raise GateError("no size file of {}".format(", ".join(missing)))
    records = {c: records[c] for c in configs}

    def one(what, values):
        if len(set(json.dumps(v, sort_keys=True) for v in values.values())) != 1:
            raise GateError("the size files differ in {}: {}".format(what, "; ".join(
                "{} {}".format(c, json.dumps(v, sort_keys=True)) for c, v in values.items())))

    one("commit", {c: r.get("commit") for c, r in records.items()})
    # A CI run's four jobs, or one sizes-local run: not a CI job's file with a local one (#220 review, B3).
    one("event", {c: r.get("event") for c, r in records.items()})
    if records["base"].get("event") != WORKSTATION_EVENT:
        one("GitHub run", {c: (r.get("github") or {}).get("run_id") for c, r in records.items()})
    one("the start of the run (sizes-local)", {c: r.get("started") for c, r in records.items()})
    if records["base"].get("started"):
        one("the machine's CPU", {c: (r.get("machine") or {}).get("cpu") for c, r in records.items()})
    one("Unity packages", {c: {k: v for k, v in r["unity_packages"].items() if k != NOPE_PACKAGE}
                           for c, r in records.items()})
    one("NOPE's package", {c: r["unity_packages"].get(NOPE_PACKAGE) for c, r in records.items()
                           if SIZE_CONFIGS[c]["nope"]})
    one("build toolchain", {c: r.get("build_toolchain") for c, r in records.items()})
    # One Editor, target and binary for every build of every file, at every level (#222 review: a file whose High
    # builds were of another Unity or target than its Minimal ones would otherwise pass).
    for key in ("unity_version", "target") + GATE_IL2CPP_SETTINGS:
        one("{} of the builds".format(key), {"{} {}".format(c, level): r["levels"][level]["build"].get(key)
                                             for c, r in records.items() for level in SIZE_LEVELS})
    for key in ("format", "arch"):
        one("{} of the builds' binary".format(key), {"{} {}".format(c, level): r["levels"][level]["binary"].get(key)
                                                     for c, r in records.items() for level in SIZE_LEVELS})
    return records


def smoke_checksum_problems(records):
    """Every family's checksum must be the same in every smoke run that ran it, of every configuration and level: a
    configuration whose families have one row each (base) cannot disagree with itself."""
    seen, out = collections.defaultdict(dict), []
    for c, r in records.items():
        for level in r["levels"]:
            smoke = r["levels"][level]["smoke"]
            if smoke.get("ok") and not smoke.get("checksums"):
                out.append("{} {}: the smoke run recorded no family checksums".format(c, level))
            for f, checksum in (smoke.get("checksums") or {}).items():
                seen[f]["{} {}".format(c, level)] = checksum
    return out + ["{}: the smoke runs return {} checksums: {}".format(f, len(set(v.values())), ", ".join(
        "{} {}".format(k, x) for k, x in v.items())) for f, v in sorted(seen.items()) if len(set(v.values())) != 1]


def size_tables(records):
    problems = ["{}: {}".format(c, p) for c, r in records.items() for p in r["problems"]]
    problems += smoke_checksum_problems(records)
    # True when a record had changes, False when every record says it had none, None when one does not say.
    said = [r.get("changes") for r in records.values()]
    changes = True if True in said else False if all(v is False for v in said) else None
    if records["base"].get("event") == WORKSTATION_EVENT and changes is not False:
        # As a workstation's player run (workstation_problems): sizes-local fails, and the run is listed with it (#220
        # review, B2).
        problems.append("the tree had uncommitted changes (or did not say): a workstation run measures a commit")
    levels = {}
    for level in SIZE_LEVELS:
        per = {c: records[c]["levels"][level] for c in SIZE_CONFIGS}
        rows = {c: {"sections": v["binary"]["sections"], "dynamic": dynamic_bytes(v["binary"]["section_list"]),
                    "code": v["binary"]["code"], "file": v["binary"]["file_bytes"], "metadata": v["metadata_bytes"]}
                for c, v in per.items()}
        deltas = [{"config": a, "against": b, **{k: rows[a][k] - rows[b][k] for k in rows[a]}} for a, b in SIZE_DELTAS]
        levels[level] = {"rows": rows, "deltas": deltas,
                         "cpp": {c: v["cpp_bytes"] for c, v in per.items()},
                         "managed": {c: {k: n for k, n in v["managed_bytes"].items()
                                         if k in (NOPE_RUNTIME_ASSEMBLY, CFE_ASSEMBLY, "UniTask")} for c, v in per.items()},
                         "smoke": {c: v["smoke"] for c, v in per.items()}}
    r0 = records["base"]
    b0 = r0["levels"][SIZE_LEVELS[0]]["build"]
    return {"schema": 1, "suite": "head-to-head", "kind": SIZE_TABLES_KIND, "problems": problems,
            "environment": {"commit": r0["commit"], "head": r0.get("head"), "describe": r0.get("describe"),
                            "changes": changes,
                            "date": r0["date"], "event": r0.get("event"), "github": r0.get("github") or {},
                            "unity_version": b0["unity_version"], "target": b0["target"],
                            "format": r0["levels"][SIZE_LEVELS[0]]["binary"]["format"],
                            "unity_packages": {c: r["unity_packages"] for c, r in records.items()},
                            "build_toolchain": r0.get("build_toolchain"),
                            "configs": {c: {"what": records[c]["what"], "variant": records[c]["variant"],
                                            "defines": records[c]["defines"]} for c in SIZE_CONFIGS},
                            # CFE as the cfe configuration's project held it (sizes-measure), which the page names
                            # and catalogue.json must pin (#215 review, Neon B5).
                            "cfe": records["cfe"].get("cfe"),
                            **({"started": r0["started"], "machine": r0.get("machine")} if r0.get("started") else {})},
            "levels": levels}


def fmt_size(n, sign=False):
    return ("{:+,}" if sign else "{:,}").format(n) + " B"


def size_markdown(t, heading="##", published=None):
    """One size run's tables; with published (run 1, run 2 and their list, #86 phase 3), the page's: run 1's tables,
    which every size run without problems built to the same bytes."""
    e = t["environment"]
    ws = workstation(t)
    lines = ["{} Code size on {}: what each library adds to an IL2CPP player".format(heading, size_place(t)), ""]
    if t["problems"]:
        lines += ["Not publishable:", ""] + ["- " + p for p in t["problems"]] + [""]
    if e.get("changes"):
        lines += ["> Built from a working tree with uncommitted changes to NOPE's runtime or these suites: not the "
                  "sizes of commit {}.".format((e.get("commit") or "")[:12]), ""]
    lines += ["{}; {}, IL2CPP Release (OptimizeSpeed), {}; GameAssembly read as {}. {}".format(
                  run_link(t), unity_label(e["unity_version"]), e["target"], e["format"],
                  "One build per configuration and level, not reproduced." if published is None else
                  "Built again by {} to the same bytes, as was every size run without problems {} (the header lists "
                  "them).".format(run_link(published[1]), "its operator reported making of the commit" if ws else
                                  "dispatched on the commit")), "",
              "| Configuration | What it holds | Project defines |", "|---|---|---|"]
    for c, v in e["configs"].items():
        lines.append("| {} | {} | {} |".format(c, v["what"], ", ".join(v["defines"])))
    if e["format"].startswith("Mach-O"):
        sections = ("Sections: every loaded section with bytes in the file, exact to the byte, as round 1's `size -m` "
                    "counted them on macOS. A Mach-O file keeps the dynamic linker's tables in `__LINKEDIT`, outside "
                    "its sections, so they count in File only, and the Dynamic column (ELF's tables) is 0 here: these "
                    "sections are not comparable with an ELF series'.")
    else:
        sections = ("Sections: every loaded section with bytes in the file, exact to the byte. On ELF they include the "
                    "dynamic linker's tables (`{}`: the Dynamic column), which a Mach-O file keeps in `__LINKEDIT`, "
                    "outside its sections, so round 1's `size -m` sum on macOS did not count them: ELF's sections are "
                    "not round 1's measure.".format("`, `".join(SIZE_DYNAMIC_SECTIONS)))
    lines += ["", sections + " Code: the compiler's text section and the `il2cpp` section that holds every converted "
              "method (round 1's `__text` and `il2cpp`). The file grows in pages. Metadata: global-metadata.dat.", ""]
    for level in SIZE_LEVELS:
        lv = t["levels"][level]
        lines += ["{}# Managed Stripping Level {}".format(heading, level.capitalize()), "",
                  "| Configuration | Sections | Dynamic | Code | File | Metadata | Smoke run |",
                  "|---|---|---|---|---|---|---|"]
        for c, r in lv["rows"].items():
            sm = lv["smoke"][c]
            lines.append("| {} | {} | {} | {} | {} | {} | {} |".format(
                c, fmt_size(r["sections"]), fmt_size(r["dynamic"]), fmt_size(r["code"]), fmt_size(r["file"]),
                fmt_size(r["metadata"]), "{} rows, every checksum its family's".format(sm["rows"]) if sm["ok"] else
                "**failed**: " + "; ".join(sm["problems"])))
        lines += ["", "| Added | Sections | Dynamic | Code | File | Metadata |", "|---|---|---|---|---|---|"]
        for d in lv["deltas"]:
            lines.append("| {} over {} | {} | {} | {} | {} | {} |".format(
                d["config"], d["against"], fmt_size(d["sections"], True), fmt_size(d["dynamic"], True),
                fmt_size(d["code"], True), fmt_size(d["file"], True), fmt_size(d["metadata"], True)))
        cpp = lv["cpp"]
        if all(cpp.values()):
            groups = sorted({g for v in cpp.values() for g in v})
            lines += ["", "Generated C++ (bytes of il2cppOutput, per assembly):", "",
                      "| Assembly | " + " | ".join(SIZE_CONFIGS) + " |", "|---|" + "---|" * len(SIZE_CONFIGS)]
            for g in groups:
                lines.append("| {} | {} |".format(g, " | ".join(fmt_size(cpp[c].get(g, 0)) for c in SIZE_CONFIGS)))
        lines += ["", "IL of the libraries as IL2CPP converted it, after stripping: " + "; ".join(
            "{}: {}".format(c, ", ".join("{} {}".format(k, fmt_size(n)) for k, n in m.items()) or "none")
            for c, m in lv["managed"].items()) + ".", ""]
    return "\n".join(lines)


# ---------------------------------------------------------------------------------------------------- sizes-publish
# The sizes on the page (#86 phase 3). A size has no spread: two builds of one commit with one toolchain give the same
# bytes, or the build is not reproducible and no size of it is published. So the rule is not the timings' (a pair of
# one CPU model, within 10%): the first two runs without problems, in dispatch order, are run 1 and run 2, and every run
# without problems dispatched on the commit must agree with them to the byte.

SIZES_DATA = "sizes"
# The files of a size series in docs/benchmarks/head-to-head: CI's "sizes", and a workstation's per Unity version and
# build target (size_series).
SIZES_FILES = re.compile(r"^(sizes(?:-[a-z0-9.]+-[a-z0-9]+-workstation)?)-(?:run1|run2|runs)\.json$")


def size_series(t):
    """The series of a size run on the page, which also names its files there (#86 phase 3): "sizes", CI's (Linux,
    ELF), or for a workstation's size runs (sizes-local, #86 phase 3b)
    "sizes-<Unity version>-<build target>-workstation" in lower case, one per Unity version and platform. Two series
    are never paired or put in one table: another Unity version, platform or binary format builds other bytes, and a
    workstation is not CI."""
    e = t["environment"]
    if workstation(t):
        return "{}-{}-{}{}".format(SIZES_DATA, e.get("unity_version"), e.get("target"), WORKSTATION_SUFFIX).lower()
    return SIZES_DATA


def size_numbers(t):
    """Every number of a size run's tables that the page shows or derives: per level, each configuration's row (sections,
    dynamic, code, file, metadata), the differences, the generated C++ and the IL of the libraries."""
    return {level: {k: lv[k] for k in ("rows", "deltas", "cpp", "managed")} for level, lv in t["levels"].items()}


def size_digest(t):
    return hashlib.sha256(json.dumps(size_numbers(t), sort_keys=True).encode("utf-8")).hexdigest()


def size_differences(a, b, limit=5):
    """Where two size runs' numbers differ, as "level config field: a / b", at most limit of them: every number
    size_numbers holds, the differences included, and a part one run has not (None) apart from an empty one; when they
    differ nowhere this names, their digests (#215 review, Neon B4)."""
    out = []
    na, nb = size_numbers(a), size_numbers(b)
    for level in SIZE_LEVELS:
        for part in ("rows", "cpp", "managed"):
            for c in SIZE_CONFIGS:
                x, y = na[level][part].get(c), nb[level][part].get(c)
                if not isinstance(x, dict) or not isinstance(y, dict):
                    if x != y:
                        out.append("{} {} {}: {} / {}".format(level, c, part, json.dumps(x, sort_keys=True),
                                                             json.dumps(y, sort_keys=True)))
                    continue
                for k in sorted(set(x) | set(y)):
                    if x.get(k) != y.get(k):
                        out.append("{} {} {} {}: {} / {}".format(level, c, part, k, x.get(k), y.get(k)))
        dx, dy = ({(d["config"], d["against"]): d for d in n[level]["deltas"]} for n in (na, nb))
        for key in sorted(set(dx) | set(dy)):
            x, y = dx.get(key) or {}, dy.get(key) or {}
            for k in sorted((set(x) | set(y)) - {"config", "against"}):
                if x.get(k) != y.get(k):
                    out.append("{} {} over {} {}: {} / {}".format(level, key[0], key[1], k, x.get(k), y.get(k)))
    if not out and na != nb:
        out.append("their numbers differ (digests {} and {})".format(size_digest(a)[:12], size_digest(b)[:12]))
    return out[:limit] + (["and {} more".format(len(out) - limit)] if len(out) > limit else [])


def require_sizes(t, where):
    if run_kind(t) != "sizes":
        raise GateError("{} is not a size run's tables (sizes-report --tables)".format(where))
    return t


def sizes_commit(t):
    e = t["environment"]
    return e.get("head") or e["commit"]


SIZE_SERIES_KEYS = ("unity_version", "target", "format")
SIZE_BUILD_KEYS = ("unity_packages", "build_toolchain", "configs", "cfe")


def check_sizes_publishable(a, b, cfg):
    """GateError unless runs a and b may be run 1 and run 2 of a size series: runs of the workflow dispatched on a
    branch, or a workstation's size runs (sizes-local, #86 phase 3b), without problems, built from a clean tree, two
    runs (not two attempts of one), run 1 the earlier, one series, commit, Unity version, target, binary format, Unity
    packages, toolchain, configurations and CFE, CFE as catalogue.json pins it for that Unity version, and the same
    bytes everywhere."""
    for t in (a, b):
        if t.get("problems"):
            raise GateError("a size run with problems is not published: " + "; ".join(t["problems"]))
        e = t["environment"]
        if workstation(t):
            # The time as sizes-local records it: "999" or "+09:00" would order the runs by text (#220 review, B1).
            if utc_stamp(e.get("started")) is None:
                raise GateError("a workstation size run without the time it started is not published: sizes-local "
                                "records it, and it orders the workstation's runs")
            if not is_text((e.get("machine") or {}).get("cpu")):
                raise GateError("a workstation size run without its machine's CPU model is not published: a "
                                "workstation's series is one machine's")
        elif e.get("event") != "workflow_dispatch" or not (e.get("github") or {}).get("run_id"):
            raise GateError("the page publishes the sizes of runs of the CI workflow (benchmark-head-to-head.yml with "
                            "sizes) dispatched on a branch, and a workstation's size runs (headtohead.py sizes-local): "
                            "not other local builds, not a pull request's merge commit")
        if e.get("changes") is not False:
            raise GateError("a size run built from a working tree with uncommitted changes (or that does not say) is "
                            "not published")
        try:
            unity_major(e.get("unity_version"))
        except GateError:
            raise GateError("a size run whose builds name no Unity version ({!r}) is not published".format(
                e.get("unity_version")))
        if not is_text(e.get("target")):
            raise GateError("a size run whose builds name no build target is not published")
        if not is_text(e.get("format")):
            # The page names the format, and reads Mach-O's sections apart (#220 round-2 review, N1).
            raise GateError("a size run whose builds name no binary format is not published")
    if size_series(a) != size_series(b):
        raise GateError("the two size runs built {} and {}: run 1 and run 2 are runs of one series".format(
            size_series(a), size_series(b)))
    if not SIZES_FILES.match(size_series(a) + "-run1.json"):
        # data_sizes would not find the series' files again (#220 review, B1).
        raise GateError("the size series {} has no name the page's files can carry ({})".format(
            size_series(a), SIZES_FILES.pattern))
    if workstation(a) and a["environment"]["machine"]["cpu"] != b["environment"]["machine"]["cpu"]:
        raise GateError("the two workstation size runs ran on different CPUs ({} and {}): a workstation's series is "
                        "one machine's".format(a["environment"]["machine"]["cpu"], b["environment"]["machine"]["cpu"]))
    ga, gb = run_id(a), run_id(b)
    if ga == gb:
        raise GateError("the second size run must be another run than the first, not another attempt of it")
    if run_order(ga) > run_order(gb):
        raise GateError("run 1 must be the earlier run, {} before run 2 (run {} came after run {})".format(
            "started" if workstation(a) else "dispatched", ga, gb))
    if sizes_commit(a) != sizes_commit(b):
        raise GateError("the two size runs built different commits ({} and {})".format(sizes_commit(a)[:12],
                                                                                    sizes_commit(b)[:12]))
    for key in SIZE_SERIES_KEYS + SIZE_BUILD_KEYS:
        if a["environment"].get(key) != b["environment"].get(key):
            raise GateError("the two size runs differ in their {}: {} and {}".format(
                key, json.dumps(a["environment"].get(key), sort_keys=True),
                json.dumps(b["environment"].get(key), sort_keys=True)))
    # The header names catalogue.json's CFE for the whole page: sizes of another pin are not its sizes (#215 review,
    # Neon B5).
    # A size series of Unity 7 builds CFE's net8.0 asset, as its players load it (size_unit, #86 phase 3b).
    cfe, pin, asset = a["environment"].get("cfe") or {}, cfg["cfe"], player_cfe_asset(a["environment"].get("unity_version"))
    want = {"version": pin["version"], "asset": asset, "dll_sha256": pin["dll_sha256"].get(asset)}
    if cfe != want:
        raise GateError("the size runs built CFE {}, but catalogue.json pins {}".format(
            json.dumps(cfe or None, sort_keys=True), json.dumps(want, sort_keys=True)))
    diff = size_differences(a, b)
    if diff:
        raise GateError("the two size runs did not build the same bytes, so no size of the commit is published: "
                        + "; ".join(diff))


def size_run_record(t, role):
    """A size run as its list keeps it. A run built from a tree with uncommitted changes is not a build of the commit:
    it is listed with that problem and no digest, so that it neither takes run 1's place nor has to agree with it
    (#215 review, Neon B3)."""
    e = t["environment"]
    g = e.get("github") or {}
    problems = list(t.get("problems") or []) or (
        [] if e.get("changes") is False else ["built from a working tree with uncommitted changes"] if e.get("changes")
        else ["built from a working tree that does not say whether it had uncommitted changes"])
    return {"run_id": run_id(t), "attempt": g.get("run_attempt"), "date": e.get("date"),
            "commit": sizes_commit(t), "event": e.get("event"), "role": role, "problems": problems,
            "digest": None if problems else size_digest(t),
            **({"started": e.get("started"), "cpu": (e.get("machine") or {}).get("cpu")} if workstation(t) else {})}


def sizes_runs_record(a, b, others):
    """The list of every size run of the series on the commit (dispatched on it, or for a workstation the ones its
    operator reported), in order (run_order), with the digest of each one's numbers. Every run given in --also must be
    of run 1's Unity version, target and binary format, and one without problems built with its packages, toolchain,
    configurations and CFE (#215 review, Neon B3)."""
    for t in others:
        if workstation(a):
            # A workstation's series is one machine's runs, ordered and named by when each started, as run 1 and run
            # 2 are (check_sizes_publishable); a run with problems too (#220 round-2 review, Neon B1).
            started, cpu = t["environment"].get("started"), (t["environment"].get("machine") or {}).get("cpu")
            if utc_stamp(started) is None:
                raise GateError("--also: workstation size run {} has no time it started as sizes-local records it "
                                "({!r}): it orders and names the workstation's runs".format(run_id(t), started))
            if cpu != a["environment"]["machine"]["cpu"]:
                raise GateError("--also: workstation size run {} ran on {}, run 1 on {}: a workstation's series is one "
                                "machine's".format(run_id(t), json.dumps(cpu), json.dumps(
                                    a["environment"]["machine"]["cpu"])))
        clean = not t.get("problems") and t["environment"].get("changes") is False
        for key in SIZE_SERIES_KEYS + (SIZE_BUILD_KEYS if clean else ()):
            if t["environment"].get(key) != a["environment"].get(key):
                raise GateError("--also: size run {} differs from run 1 in its {}: {} and {}".format(
                    run_id(t), key, json.dumps(a["environment"].get(key), sort_keys=True),
                    json.dumps(t["environment"].get(key), sort_keys=True)))
    runs = [size_run_record(a, RUN1), size_run_record(b, RUN2)] + [size_run_record(t, UNUSED) for t in others]
    return {"schema": 1, "series": size_series(a), "runs": sorted(runs, key=lambda r: run_order(r["run_id"]))}


def check_sizes_selection(a, b, record):
    """GateError unless the list is the commit's dispatched size runs, run 1 and run 2 are its first two runs without
    problems, and every other run without problems built the same bytes (the same digest)."""
    runs = record["runs"]
    ids = [r["run_id"] for r in runs]
    if record.get("series") != size_series(a) or len(set(ids)) != len(ids) or not all(ids):
        raise GateError("the list of size runs names a run twice, a run without an id, or is not the list of series "
                        "{}".format(size_series(a)))
    roles = [r["role"] for r in runs]
    if roles.count(RUN1) != 1 or roles.count(RUN2) != 1:
        raise GateError("the list of size runs must name one run 1 and one run 2")
    named = {r["role"]: r["run_id"] for r in runs if r["role"] in (RUN1, RUN2)}
    if (named[RUN1], named[RUN2]) != (run_id(a), run_id(b)):
        raise GateError("the list of size runs names runs {} and {}, the tables {} and {}".format(
            named[RUN1], named[RUN2], run_id(a), run_id(b)))
    for t, role in ((a, RUN1), (b, RUN2)):
        # What the list says of the two runs is what their tables say: the header quotes it, as check_selection
        # checks the players' lists (#220 round-2 review, Neon B2).
        listed, want = next(r for r in runs if r["role"] == role), size_run_record(t, role)
        differ = sorted(k for k in set(listed) | set(want) if listed.get(k) != want.get(k))
        if differ:
            raise GateError("the list of size runs of {} says of run {} other than its tables: {}".format(
                size_series(a), run_id(t), ", ".join("{} {} (tables: {})".format(
                    k, json.dumps(listed.get(k)), json.dumps(want.get(k))) for k in differ)))
    ws = workstation(a)
    made = "the workstation made of" if ws else "dispatched on"
    for r in runs:
        if r["event"] != (WORKSTATION_EVENT if ws else "workflow_dispatch") or r["commit"] != sizes_commit(a):
            raise GateError("size run {} ({}, commit {}) is not a run {} the published commit {}".format(
                r["run_id"], r["event"], (r["commit"] or "?")[:12], made, sizes_commit(a)[:12]))
        # One machine's runs, each with the time it started (#220 round-2 review, Neon B1).
        if ws and (utc_stamp(r.get("started")) is None or r.get("cpu") != a["environment"]["machine"]["cpu"]):
            raise GateError("workstation size run {} (started {}, on {}) is not a run of run 1's machine ({}) with "
                            "the time it started".format(r["run_id"], json.dumps(r.get("started")),
                                                         json.dumps(r.get("cpu")),
                                                         a["environment"]["machine"]["cpu"]))
    clean = [r for r in sorted(runs, key=lambda r: run_order(r["run_id"])) if not r["problems"]]
    if [r["run_id"] for r in clean[:2]] != [named[RUN1], named[RUN2]]:
        raise GateError("run 1 and run 2 of the sizes must be the first two size runs without problems {} the commit "
                        "({}), not runs {} and {}".format(made, ", ".join(r["run_id"] for r in clean[:2]) or "none",
                                                          named[RUN1], named[RUN2]))
    digest = size_digest(a)
    if size_digest(b) != digest:
        raise GateError("run 2 of the sizes did not build the same bytes as run 1 (digests {} and {})".format(
            digest[:12], size_digest(b)[:12]))
    for r in clean:
        if r["digest"] != digest:
            raise GateError("size run {} did not build the same bytes as runs {} and {}: the builds of the commit are "
                            "not reproducible, so none of its sizes is published".format(r["run_id"], named[RUN1],
                                                                                         named[RUN2]))


def data_sizes(data_dir=DATA):
    """[(run1, run2, record)] of the committed size series, CI's first, then the workstations' (#86 phase 3b); empty
    when the page publishes none. Each file must hold a run of the series its name gives."""
    names = sorted({m.group(1) for m in map(SIZES_FILES.match, os.listdir(data_dir) if os.path.isdir(data_dir) else [])
                    if m}, key=lambda n: (n != SIZES_DATA, n))
    out = []
    for name in names:
        paths = [os.path.join(data_dir, "{}-{}.json".format(name, k)) for k in ("run1", "run2", "runs")]
        if not all(os.path.exists(p) for p in paths):
            raise GateError("docs/benchmarks/head-to-head: the size series {0} needs run 1, run 2 and their list of "
                            "runs ({0}-run1.json, {0}-run2.json, {0}-runs.json), which sizes-publish writes".format(
                                name))
        a, b, record = (load(p) for p in paths)
        for path, t in ((paths[0], a), (paths[1], b)):
            if size_series(require_sizes(t, path)) != name:
                raise GateError("{}: not a run of {}".format(os.path.relpath(path, REPO), name))
        out.append((a, b, record))
    return out


def sizes_publish(args, data_dir=DATA, page_path=PAGE):
    a, b = require_sizes(load(args.run1), args.run1), require_sizes(load(args.run2), args.run2)
    others = [require_sizes(load(path), path) for path in args.also or []]
    check_sizes_publishable(a, b, load_catalogue())
    for path, t in zip(args.also or [], others):
        if size_series(t) != size_series(a):
            raise GateError("{} is a size run of {}, not of {}: --also lists the other runs of run 1's series".format(
                path, size_series(t), size_series(a)))
    record = sizes_runs_record(a, b, others)
    check_sizes_selection(a, b, record)
    # As publish: nothing is written until the page is made (#220 review, B1: a run the header could not name left
    # its three files behind).
    cfg = load_catalogue()
    runs = data_runs(data_dir)
    name = size_series(a)
    sizes = sorted([s for s in data_sizes(data_dir) if size_series(s[0]) != name] + [(a, b, record)],
                   key=lambda s: (size_series(s[0]) != SIZES_DATA, size_series(s[0])))
    want = {}
    for part, data in (("run1", a), ("run2", b), ("runs", record)):
        buf = io.StringIO()
        dump(data, buf)
        want[os.path.join(data_dir, "{}-{}.json".format(name, part))] = buf.getvalue()
    want.update(page_files(cfg, runs, data_records(runs, data_dir), data_dir, page_path, sizes))
    write_files(want)
    return 0


def sizes_report(args):
    t = size_tables(read_sizes(args.files))
    if args.tables:
        os.makedirs(os.path.dirname(os.path.abspath(args.tables)), exist_ok=True)
        with open(args.tables, "w", encoding="utf-8") as fh:
            dump(t, fh)
    text = size_markdown(t)
    for path in (args.markdown, args.summary):
        if path:
            with open(path, "a" if path == args.summary else "w", encoding="utf-8") as fh:
                fh.write(text + "\n")
    print(text)
    for p in t["problems"]:
        print("::error title=Head-to-head sizes::" + p.splitlines()[0])
    return 1 if t["problems"] else 0


# ---------------------------------------------------------------------------------------------------- sizes-local

# The code sizes on a workstation (#86 phase 3b): IL2CPP players for macOS, Unity 7's among them, which CI does not
# build. A size is not a timing, so the machine's load does not matter; but an Editor's Library and a configuration's
# two builds take gigabytes, so each configuration's are removed once it is measured, and a build starts only with
# LOCAL_DISK_FLOOR free.
LOCAL_DISK_FLOOR = 25 * 1024 ** 3


def size_build(unity, project, out, config, level):
    """One size build, as the size jobs build it (benchmark-head-to-head.yml, sizes): RegressionPlayerBuild with the
    configuration's level, variant and defines, into <out>/<variant>, in an Editor session of its own; its log is
    <out>/unity-build.log."""
    c = SIZE_CONFIGS[config]
    os.makedirs(out, exist_ok=True)
    free = shutil.disk_usage(out).free
    if free < LOCAL_DISK_FLOOR:
        raise GateError("{:.1f} GB free, under {:.0f} GB: the {} build of {} is not started".format(
            free / 1024 ** 3, LOCAL_DISK_FLOOR / 1024 ** 3, level, config))
    log = os.path.join(out, "unity-build.log")
    cmd = [unity, "-batchmode", "-nographics", "-quit", "-projectPath", os.path.abspath(project),
           "-releaseCodeOptimization", "-logFile", log, "-executeMethod", P.BUILD_METHOD,
           "-regressionConfig", size_build_config(level), "-regressionVariants", c["variant"],
           "-regressionDefines", ",".join(c["defines"]), "-regressionOut", out]
    print("$ " + " ".join(shlex.quote(x) for x in cmd), flush=True)
    start = time.time()
    try:
        code = subprocess.run(cmd).returncode
    except OSError as e:
        raise GateError("cannot start Unity Editor {}: {}".format(unity, e))
    print("the {} build of {} took {:.0f} s, exit {}".format(level, config, time.time() - start, code), flush=True)
    if code != 0:
        raise GateError("the {} build of {} failed (exit {}): see {}".format(level, config, code, log))


def clean_size_project(project, builds):
    """Removes a size project and its builds: the Editor's Library (gigabytes) and whatever else it wrote there (Unity 7
    writes a solution, global.json and NuGet.config). sizes-setup writes the project again, so every run starts from
    what it writes."""
    shutil.rmtree(project, True)
    shutil.rmtree(builds, True)


def sizes_local(args):
    """The four size configurations on this machine (#86 phase 3b), as one size run: each one's project under
    obj/Local/<version>/Sizes/<config> (sizes-setup), built at both levels (size_build), measured (sizes-measure),
    then the project and its builds removed (clean_size_project); then sizes-report, into
    <out>/sizes-<version>/<UTC start>/. Each run starts from a project sizes-setup has just written, with an empty
    Library, so a second run reproduces the first from scratch."""
    version = local_unity_version(args.unity, args.unity_version)
    started = utc_now()
    out = os.path.join(os.path.abspath(args.out), "sizes-{}".format(version), re.sub(r"[-:]", "", started))
    os.makedirs(out, exist_ok=True)
    open(os.path.join(out, "run.log"), "w", encoding="utf-8").close()
    root = os.path.join(LOCAL_ROOT, version, "Sizes")
    files = []
    for config in SIZE_CONFIGS:
        project, builds = os.path.join(root, config), os.path.join(root, "Builds", config)
        clean_size_project(project, builds)
        sizes_setup(argparse.Namespace(config=config, project=project, unity_version=version, github_output=None))
        try:
            for level in SIZE_LEVELS:
                size_build(args.unity, project, os.path.join(builds, level), config, level)
            sizes_measure(argparse.Namespace(config=config, project=project, builds=builds, out=out, launcher=None,
                                             started=started, keep_log=True))
        finally:
            for level in SIZE_LEVELS:
                for name, kept in (("unity-build.log", os.path.join("logs", "build-{}-{}.log")),
                                   (os.path.join("*", "build.txt"), os.path.join("builds", "{}-{}.txt"))):
                    for path in glob.glob(os.path.join(glob.escape(os.path.join(builds, level)), name)):
                        target = os.path.join(out, kept.format(config, level))
                        os.makedirs(os.path.dirname(target), exist_ok=True)
                        shutil.copyfile(path, target)
            clean_size_project(project, builds)
        files.append(os.path.join(out, "sizes-{}.json".format(config)))
    code = sizes_report(argparse.Namespace(files=files, tables=os.path.join(out, "tables-sizes.json"),
                                           markdown=os.path.join(out, "tables-sizes.md"), summary=None))
    print("the size run and its tables: {}".format(out))
    return code


# ---------------------------------------------------------------------------------------------------- reproduce

REPRODUCE_INDEX = "reproduce.md"


def check_dotnet(frameworks):
    """GateError unless dotnet is on PATH, a matching SDK for dotnet/global.json is available, and every requested
    CoreCLR framework has a matching Microsoft.NETCore.App runtime installed."""
    dotnet = shutil.which("dotnet")
    if not dotnet:
        raise GateError("dotnet is not on PATH: install the .NET SDK(s) listed in README.md")
    try:
        sdk = subprocess.run([dotnet, "--version"], capture_output=True, text=True, cwd=DOTNET, timeout=30)
    except (OSError, subprocess.TimeoutExpired) as e:
        raise GateError("dotnet --version failed: {}".format(e))
    if sdk.returncode != 0:
        msg = [line.strip() for line in (sdk.stderr or sdk.stdout).splitlines() if line.strip()]
        raise GateError("dotnet SDK required by dotnet/global.json is not available: {}".format(
            msg[0] if msg else "exit {}".format(sdk.returncode)))
    if not frameworks:
        return
    try:
        r = subprocess.run([dotnet, "--list-runtimes"], capture_output=True, text=True, cwd=DOTNET, timeout=30)
    except (OSError, subprocess.TimeoutExpired) as e:
        raise GateError("dotnet --list-runtimes failed: {}".format(e))
    if r.returncode != 0:
        msg = (r.stderr or r.stdout).strip()
        raise GateError("dotnet --list-runtimes failed (exit {}): {}".format(r.returncode, msg or "no output"))
    found = set()
    for line in r.stdout.splitlines():
        m = re.match(r"^Microsoft\.NETCore\.App\s+(\d+)\.(\d+)\.", line.strip())
        if m:
            found.add("net{}.{}".format(m.group(1), m.group(2)))
    missing = [fw for fw in frameworks if fw not in found]
    if missing:
        have = ", ".join(sorted(found)) if found else "none"
        raise GateError("missing .NET runtime(s) for {}: found Microsoft.NETCore.App ({}); install the missing "
                        "runtime(s) or pass --frameworks with only the installed one(s)".format(
                            ", ".join(missing), have))


def check_reproduce_unity(unity, unity_version):
    """Upfront OS, display, size-tool and Editor checks for reproduce --unity. Returns the resolved Unity version."""
    if sys.platform == "win32":
        raise GateError("reproduce --unity is not supported on Windows (local timed runs need a load average and "
                        "sizes-local reads ELF64 or Mach-O 64 binaries; run CoreCLR without --unity)")
    if sys.platform.startswith("linux") and not os.environ.get("DISPLAY"):
        raise GateError("reproduce --unity on Linux needs an X display (DISPLAY is not set; run under xvfb-run)")
    if not shutil.which("size"):
        raise GateError("reproduce --unity needs the 'size' tool on PATH (Xcode Command Line Tools on macOS, "
                        "binutils on Linux) for sizes-local")
    return local_unity_version(unity, unity_version)


def local_player_configs(version):
    """The player configurations a Unity version builds (check_build_config), in PLAYER_CONFIGS's order."""
    out = []
    for config in PLAYER_CONFIGS:
        try:
            check_build_config(config, version)
        except GateError:
            continue
        out.append(config)
    return out


def refused_text(problems):
    """One-line summary of a refused run's problems for against_page and reproduce.md."""
    first = "; ".join(p.splitlines()[0] for p in problems)
    return "refused ({} problem{}): {}; not compared".format(
        len(problems), "" if len(problems) == 1 else "s", first)


def skipped_rows_note(mine, include_isolated=True):
    """Notes on rows or modes skipped in a series (missing isolated mode, left_out, not_built, warnings)."""
    env = mine.get("environment") or {}
    parts = []
    if include_isolated and run_kind(mine) == "coreclr" and not mine.get("problems") and env.get("isolated_order") is None:
        parts.append("isolated mode skipped/failed (mixed mode only)")
    # The players report's own words (player_markdown): left_out are CFE's ValueTask rows, which no player builds;
    # not_built are rows these players were built without (#86 phase 2b).
    left_out = env.get("left_out") or []
    if left_out:
        parts.append("not in the players: " + ", ".join(left_out))
    not_built = env.get("not_built") or []
    if not_built:
        parts.append("not built by these players: " + ", ".join(not_built))
    for w in mine.get("warnings") or []:
        if w.startswith("isolated mode ") and (not include_isolated or (parts and parts[0].startswith("isolated mode "))):
            continue
        parts.append("warning: " + w.splitlines()[0])
    return "; ".join(parts)


def sizes_summary(tables):
    """One-line status of a sizes-report tables file for reproduce.md: surfaces refusals and uncommitted changes."""
    problems = tables.get("problems") or []
    if problems:
        return refused_text(problems)
    if (tables.get("environment") or {}).get("changes"):
        return "not compared: the working tree had uncommitted changes"
    return "not compared: the page publishes two size runs that built the same bytes (sizes-publish)"


def against_page(mine, data_dir=DATA):
    """How a timed run's ratios compare with run 1 of its series on the page, by compare's test (the same experiment;
    published again, on the same side of 1, within 10%), or why they are not compared: the run was refused (problems),
    the working tree had uncommitted changes, the page measured another commit, .NET patch or settings, or has no run
    of the series (a workstation's players are a series of their own). When any of run 1's published ratios was not
    measured (e.g. isolated mode failed), reports partial status and lists the skipped/unmeasured rows."""
    problems = mine.get("problems") or []
    if problems:
        return refused_text(problems)
    if (mine.get("environment") or {}).get("changes"):
        return "not compared: the working tree had uncommitted changes (does not repeat the page's commit)"
    name = series(mine)
    runs = data_runs(data_dir)
    if name not in runs:
        return "not compared: the page has no run of {}".format(name)
    page_run = runs[name][0]
    try:
        rep = reproduction(page_run, mine)
    except GateError as e:
        return "not compared: {}".format(e)
    reproduced = sum(1 for v in rep.values() if v["status"] == REPRODUCED)
    moved = sum(1 for v in rep.values() if v["status"] == MOVED)
    side = sum(1 for v in rep.values() if v["status"] == SIDE)
    not_measured = sorted(k for k, v in rep.items() if v["status"] == WITHHELD and v.get("status2") == "not measured")
    withheld = sum(1 for v in rep.values() if v["status"] == WITHHELD and v.get("status2") != "not measured")
    if not_measured:
        modes = sorted({k.split("|", 1)[0] for k in not_measured})
        rows = sorted({part for k in not_measured for part in k.split("|")[1:]})
        measured_total = len(rep) - len(not_measured)
        text = ("partial: {} of {} measured ratios reproduce (of run 1's {} published ratios, on the same side of 1, "
                "within {:.0%}); {} not measured ({} skipped: {})".format(
                    reproduced, measured_total, len(rep), REPRODUCE, len(not_measured),
                    ", ".join(modes), ", ".join(rows)))
    else:
        text = ("{} of run 1's {} published ratios reproduce (published again, on the same side of 1, within {:.0%})"
                .format(reproduced, len(rep), REPRODUCE))
    extra = []
    if moved:
        extra.append("{} moved more than {:.0%}".format(moved, REPRODUCE))
    if side:
        extra.append("{} on the other side of 1".format(side))
    if withheld:
        extra.append("{} withheld".format(withheld))
    if extra:
        text += "; not reproduced: " + ", ".join(extra)
    cpus = [t["environment"]["machine"]["cpu"] for t in (page_run, mine)]
    if cpus[0] != cpus[1]:
        text += "; the page's run ran on {}, this one on {}".format(*cpus)
    return text


def reproduce(args):
    """The whole table on this machine in one command (#86): validates prerequisites up front, then runs run and report
    for each CoreCLR framework, and with --unity, a locked restore of the CFE variant, local for each player
    configuration that Editor builds and sizes-local, into <out>/reproduce/<UTC start>/; then REPRODUCE_INDEX there,
    which states Status: complete, partial or refused, lists skipped series, unmeasured or not-built rows and refused
    problems, flags uncommitted changes, and compares each clean timed series with run 1 of the page (against_page).
    A step that raises stops the command, and the steps before it keep their files; a report that finds problems or a
    series that leaves rows unmeasured does not stop it, but the exit code is then 1. An intentional subset
    (--frameworks or no --unity) prints Status: partial and exits 0 when every requested step passes cleanly."""
    if args.passes < 1:
        raise GateError("--passes must be at least 1")
    if args.unity_version and not args.unity:
        raise GateError("--unity-version names the version of --unity's Editor: give --unity too")
    if not args.frameworks and not args.unity:
        raise GateError("reproduce has nothing to run: give --unity, or leave out --frameworks (every framework)")
    if len(set(args.frameworks)) != len(args.frameworks):
        raise GateError("--frameworks lists a framework more than once: {}".format(", ".join(args.frameworks)))
    version = check_reproduce_unity(args.unity, args.unity_version) if args.unity else None
    check_dotnet(args.frameworks)
    root = os.path.join(os.path.abspath(args.out), "reproduce", time.strftime("%Y%m%dT%H%M%SZ", time.gmtime()))
    os.makedirs(root, exist_ok=True)
    code, timed, sizes = 0, [], []
    for framework in args.frameworks:
        d = os.path.join(root, "coreclr-" + framework)
        run(argparse.Namespace(framework=framework, out=os.path.join(d, "run"), passes=args.passes, quick=args.quick,
                               no_build=False, skip_isolated=False))
        tables = os.path.join(d, "tables-{}.json".format(framework))
        code = max(code, report(argparse.Namespace(run=os.path.join(d, "run"), tables=tables,
                                                   markdown=tables[:-len(".json")] + ".md", summary=None)))
        timed.append(tables)
    if version:
        # players-setup copies CFE's DLL from the NuGet cache, which a locked restore of the CFE variant fills (README,
        # "Players"): run's build does it too, but not with --frameworks alone.
        R.run_process(["dotnet", "restore", variant_project("H2HCfe"), "--locked-mode", "--nologo", "-v", "q"],
                      os.path.join(root, "restore.log"))
        for config in local_player_configs(version):
            code = max(code, local(argparse.Namespace(unity=args.unity, unity_version=args.unity_version, config=config,
                                                      passes=args.passes, out=root, rebuild=False, quick=args.quick,
                                                      clean=False)))
            timed += sorted(glob.glob(os.path.join(glob.escape(os.path.join(root, "{}-{}".format(version, config))),
                                                   "*", "tables-player-{}.json".format(config))))[-1:]
        code = max(code, sizes_local(argparse.Namespace(unity=args.unity, unity_version=args.unity_version, out=root)))
        sizes = sorted(glob.glob(os.path.join(glob.escape(os.path.join(root, "sizes-" + version)), "*",
                                              "tables-sizes.json")))[-1:]
    commit = R.git("rev-parse", "HEAD")
    timed_runs = [(path, load(path)) for path in timed]
    size_runs = [(path, load(path)) for path in sizes]
    dirty = bool(R.git("status", "--porcelain")) or any(
        (t.get("environment") or {}).get("changes") for _, t in timed_runs + size_runs)
    skipped_parts = []
    missing_fws = [fw for fw in FRAMEWORKS if fw not in args.frameworks]
    if missing_fws:
        skipped_parts.append("CoreCLR " + ", ".join(missing_fws))
    if not version:
        skipped_parts.append("Unity players and code size (--unity not given)")
    bullets, unmeasured_series, refused_series = [], [], []
    for path, mine in timed_runs:
        name = series(mine)
        comparison = against_page(mine)
        partial_row = comparison.startswith("partial:") or (
            run_kind(mine) == "coreclr" and not mine.get("problems")
            and (mine.get("environment") or {}).get("isolated_order") is None)
        if partial_row:
            unmeasured_series.append(name)
            code = max(code, 1)
        if mine.get("problems"):
            refused_series.append(name)
        note = skipped_rows_note(mine, include_isolated=not comparison.startswith("partial:"))
        line = "- {}: {}; {}".format(name, os.path.relpath(path[:-len(".json")] + ".md", root), comparison)
        if note:
            line += "; " + note
        bullets.append(line)
    for path, s in size_runs:
        if s.get("problems"):
            refused_series.append("code size")
        bullets.append("- code size: {}; {}".format(os.path.relpath(path[:-len(".json")] + ".md", root),
                                                    sizes_summary(s)))
    if skipped_parts or unmeasured_series:
        reasons = []
        if skipped_parts:
            reasons.append("skipped: " + "; ".join(skipped_parts))
        if unmeasured_series:
            reasons.append("unmeasured rows in " + ", ".join(unmeasured_series))
        if refused_series:
            reasons.append("refused: " + ", ".join(refused_series))
        status_line = "Status: partial ({}).".format("; ".join(reasons))
    elif refused_series or code != 0:
        status_line = "Status: refused ({}).".format(", ".join(refused_series) if refused_series else "report failed")
    else:
        status_line = "Status: complete."
    lines = ["# Head-to-head on this machine", "",
             "Commit {}{}{}. {}".format(
                 commit[:12], ", with uncommitted changes" if dirty else "",
                 "; --quick, for trying the pipeline, not for numbers" if args.quick else "", status_line), ""]
    if skipped_parts:
        lines += ["Skipped (not requested): {}.".format("; ".join(skipped_parts)), ""]
    lines += ["Each series' tables, and its ratios against run 1 of the page (docs/benchmarks/head-to-head.md):", ""]
    lines += bullets
    text = "\n".join(lines)
    with open(os.path.join(root, REPRODUCE_INDEX), "w", encoding="utf-8") as fh:
        fh.write(text + "\n")
    print(text)
    print("the runs, their tables and {}: {}".format(REPRODUCE_INDEX, root))
    return code


# ---- the code-size and stripped-player gate (#83; .github/workflows/code-size.yml; README, "The code-size gate")

# What NOPE adds to base, in sections and code at Minimal and High, for nope (the UniTask backend) and both (with the
# Awaitable backend), against the references of the budget: a delta more than threshold_percent above its reference
# fails, and so does a reference more than stale_percent above its delta (the budget records the smaller number, so it
# follows develop down). Raising a reference or a percentage, or removing a reference, is a loosening that
# .github/scripts/check_ratchet.py fails without the label ratchet-loosening: the explicit decision a growth needs.
SIZE_BUDGET = os.path.join(REPO, "docs", "testing", "code-size-budget.json")
SIZE_BUDGET_KIND = "code-size budget"
GATE_CONFIGS = ("base", "nope", "both")
GATE_DELTAS = (("nope", "base"), ("both", "base"))
GATE_MEASURES = ("sections", "code")
GATE_THRESHOLD_PERCENT = 10
GATE_STALE_PERCENT = 2
GATE_TITLE = "Code size and stripped players"
# How the gate names stripped-measure's file in its problems, and its players in the checksum comparisons.
GATE_STRIPPED = "full (stripped players)"
GATE_MONO = "full (Mono)"
GATE_STRIPPED_IL2CPP = "full (IL2CPP)"
COMMIT_SHA = re.compile(r"[0-9a-f]{40}")
GATE_WRITE = ("python3 dotnet/benchmarks/HeadToHead/tools/headtohead.py sizes-gate --write "
              "<the run's sizes-base.json, sizes-nope.json, sizes-both.json and stripped-full.json>")
# The IL2CPP settings of the size builds that the size depends on (RegressionPlayerBuild.cs, il2cpp-size-*): recorded in
# the budget with the platform, the same in every build of a run (#222 review round 2).
GATE_IL2CPP_SETTINGS = ("il2cpp_compiler_configuration", "il2cpp_code_generation")
GATE_ABOUT = ("What NOPE adds to an IL2CPP player over base (the same player without a library), in bytes of "
              "GameAssembly's loaded sections and of its code, at Managed Stripping Level Minimal and High: nope holds "
              "NOPE as a game installs it with the UniTask backend, both adds NOPE_AWAITABLE. The gate "
              "(dotnet/benchmarks/HeadToHead/tools/headtohead.py sizes-gate, run by .github/workflows/code-size.yml) "
              "fails when a delta is more than threshold_percent above its reference, or its reference more than "
              "stale_percent above it. Written by sizes-gate --write from one run's files; raising a reference or a "
              "percentage, removing one, narrowing what `measured` names (a configuration, a define or row of one, "
              "a Unity package, a level), or changing the target, the binary format or an IL2CPP setting it records "
              "needs the label ratchet-loosening (check_ratchet.py).")


def repo_path(path):
    """path as the repository names it, or as given when it is outside."""
    rel = os.path.relpath(os.path.abspath(path), REPO)
    return path if rel.startswith(os.pardir) else rel.replace(os.sep, "/")


def delta_name(a, b):
    return "{} over {}".format(a, b)


def read_budget(path=SIZE_BUDGET):
    """The budget, read strictly (GateError): its percentages, the platform it was measured on, and a positive
    reference for every delta, level and measure the gate compares, and no other."""
    where = repo_path(path)
    if not os.path.exists(path):
        raise GateError("{} does not exist: record the references from a clean run's files with {}".format(
            where, GATE_WRITE))
    b = load(path, where)
    if not isinstance(b, dict) or b.get("schema") != 1 or b.get("kind") != SIZE_BUDGET_KIND:
        raise GateError("{}: not a budget of sizes-gate (schema 1, kind {!r})".format(where, SIZE_BUDGET_KIND))
    for key in ("threshold_percent", "stale_percent"):
        if not (R.is_int(b.get(key)) and 0 <= b[key] <= 100):
            raise GateError("{}: {} is not a whole number from 0 to 100: {!r}".format(where, key, b.get(key)))
    m = b.get("measured")
    if not (isinstance(m, dict) and R.is_text(m.get("run")) and isinstance(m.get("commit"), str)
            and COMMIT_SHA.fullmatch(m["commit"])
            and all(R.is_text(m.get(k)) for k in ("unity_version", "target", "format") + GATE_IL2CPP_SETTINGS)
            and isinstance(m.get("unity_packages"), dict) and isinstance(m.get("defines"), dict)
            and isinstance(m.get("rows"), dict) and all(isinstance(v, list) and all(R.is_text(x) for x in v)
                                                        for field in ("defines", "rows") for v in m[field].values())):
        raise GateError("{}: `measured` does not name the run, its commit, Unity version, target, binary format, "
                        "IL2CPP settings, Unity packages, and each configuration's defines and rows".format(where))
    d = b.get("deltas")
    want = {delta_name(a, c): {level: sorted(GATE_MEASURES) for level in SIZE_LEVELS} for a, c in GATE_DELTAS}
    got = ({k: ({lv: sorted(x) if isinstance(x, dict) else x for lv, x in v.items()} if isinstance(v, dict) else v)
            for k, v in d.items()} if isinstance(d, dict) else d)
    if got != want:
        raise GateError("{}: `deltas` holds {}, not a reference for each of {} at {}, in {}".format(
            where, json.dumps(got, sort_keys=True), ", ".join(want), " and ".join(SIZE_LEVELS),
            " and ".join(GATE_MEASURES)))
    for name, levels in d.items():
        for level, measures in levels.items():
            for measure, n in measures.items():
                if not (R.is_int(n) and n > 0):
                    raise GateError("{}: the reference of {} at {} ({}) is not a whole number above 0: {!r}".format(
                        where, name, level, measure, n))
    return b


def read_stripped(path, records):
    """stripped-measure's file (full's players, #224) of the same commit, Unity version and target as the size files,
    and of the same Unity packages as both's size project (GateError)."""
    r = load(path)
    if not isinstance(r, dict) or r.get("kind") != STRIPPED_KIND or r.get("config") != STRIPPED_CONFIG:
        raise GateError("{}: not a file of stripped-measure of {}".format(path, STRIPPED_CONFIG))
    if sorted(r.get("levels") or {}) != sorted(STRIPPED_LEVELS) or not isinstance(r.get("problems"), list):
        raise GateError("{}: levels {}, not {}".format(path, sorted(r.get("levels") or {}), list(STRIPPED_LEVELS)))
    if sorted(r.get("il2cpp_levels") or {}) != sorted(STRIPPED_IL2CPP_LEVELS):
        raise GateError("{}: IL2CPP levels {}, not {}".format(path, sorted(r.get("il2cpp_levels") or {}),
                                                              list(STRIPPED_IL2CPP_LEVELS)))
    base = records[GATE_CONFIGS[0]]
    if r.get("commit") != base.get("commit"):
        raise GateError("{}: commit {}, but the size files are of {}".format(path, r.get("commit"), base.get("commit")))
    built = base["levels"][SIZE_LEVELS[0]]["build"]
    for backend, levels in (("", r["levels"]), ("IL2CPP ", r["il2cpp_levels"])):
        for level, v in levels.items():
            for key, what in (("unity_version", "by Unity"), ("target", "for")):
                got = (v.get("build") or {}).get(key)
                if got != built.get(key):
                    raise GateError("{}: the {}{} player was built {} {}, the size builds {} {}".format(
                        path, backend, level, what, got, what, built.get(key)))
    if r.get("unity_packages") != records[STRIPPED_PACKAGES_OF].get("unity_packages"):
        raise GateError("{}: its project resolved {}, but {}'s size project {}".format(
            path, json.dumps(r.get("unity_packages"), sort_keys=True), STRIPPED_PACKAGES_OF,
            json.dumps(records[STRIPPED_PACKAGES_OF].get("unity_packages"), sort_keys=True)))
    return r


def gate_rows(cfg=None):
    """The rows each configuration of the gate builds and runs (size_expected_ids of this commit's catalogue)."""
    cfg = cfg or load_catalogue()
    return {c: sorted(size_expected_ids(cfg, c)) for c in GATE_CONFIGS}


def gate_platform(records):
    """What a reference is only comparable under: the Editor, the target, the binary format, the IL2CPP settings the
    size depends on, the Unity packages the projects resolved (but NOPE's own), and each configuration's defines and
    the rows it runs (#222 review: fewer rows or defines measure less)."""
    r = records[GATE_CONFIGS[0]]
    lv = r["levels"][SIZE_LEVELS[0]]
    return {"unity_version": lv["build"].get("unity_version"), "target": lv["build"].get("target"),
            "format": lv["binary"].get("format"),
            **{key: lv["build"].get(key) for key in GATE_IL2CPP_SETTINGS},
            "unity_packages": {k: v for k, v in sorted(r["unity_packages"].items()) if k != NOPE_PACKAGE},
            "defines": {c: list(records[c]["defines"]) for c in GATE_CONFIGS},
            "rows": gate_rows()}


def gate_deltas(records):
    return {delta_name(a, b): {level: {m: records[a]["levels"][level]["binary"][m] - records[b]["levels"][level]["binary"][m]
                                       for m in GATE_MEASURES} for level in SIZE_LEVELS} for a, b in GATE_DELTAS}


def gate_run(records):
    """The link of the run the size files came from, or None for files a run of CI did not write."""
    link = run_link({"environment": {"github": records[GATE_CONFIGS[0]].get("github") or {}}})
    m = re.fullmatch(r"\[run \d+\]\((.+)\)", link)
    return m.group(1) if m else None


def gate_players(records, stripped):
    """The players of #83 and #224: full's stripped players (Mono at every stripping level, IL2CPP at High; each also ran
    NOPE's Unity adapters), and the size builds' smoke runs (IL2CPP at Minimal and High): [{player, level, config, smoke,
    adapters (None for a size build), nope_bytes}]."""
    out = []
    for backend, levels in (("Mono", stripped["levels"]), ("IL2CPP", stripped["il2cpp_levels"])):
        for level, v in levels.items():
            out.append({"player": backend, "level": level, "config": STRIPPED_CONFIG, "smoke": v["smoke"],
                        "adapters": v.get("adapters") or {"ok": False, "problems": ["the adapters did not run"]},
                        "nope_bytes": v["managed_bytes"].get(NOPE_RUNTIME_ASSEMBLY)})
    for c in GATE_CONFIGS[1:] + GATE_CONFIGS[:1]:
        for level in SIZE_LEVELS:
            v = records[c]["levels"][level]
            out.append({"player": "IL2CPP", "level": level, "config": c, "smoke": v["smoke"], "adapters": None,
                        "nope_bytes": v["managed_bytes"].get(NOPE_RUNTIME_ASSEMBLY)})
    return out


def gate_run_problems(records, stripped):
    """What makes a run's files unfit for the gate: the size files' problems, stripped-measure's, a smoke run that
    failed, and family checksums that differ between any two players."""
    problems = ["{}: {}".format(c, p) for c, r in records.items() for p in r["problems"]]
    problems += ["{}: {}".format(GATE_STRIPPED, p) for p in stripped["problems"]]
    players = gate_players(records, stripped)
    problems += ["{} {} {}: the smoke run failed".format(p["config"], p["player"], p["level"])
                 for p in players if not p["smoke"].get("ok")]
    problems += ["{} {} {}: NOPE's Unity adapters failed".format(p["config"], p["player"], p["level"])
                 for p in players if p["adapters"] is not None and not p["adapters"].get("ok")]
    # The rows of this commit's catalogue (the budget records the size configurations'): every smoke run must have run
    # that many.
    cfg = load_catalogue()
    rows = {c: size_expected_ids(cfg, c) for c in sorted(set(p["config"] for p in players))}
    problems += ["{} {} {}: the smoke run ran {} rows, but this commit's catalogue builds {}".format(
        p["config"], p["player"], p["level"], p["smoke"].get("rows"), len(rows[p["config"]]))
        for p in players if p["smoke"].get("ok") and p["smoke"].get("rows") != len(rows[p["config"]])]
    return problems + smoke_checksum_problems(dict(records, **{GATE_MONO: stripped,
                                                               GATE_STRIPPED_IL2CPP: {"levels": stripped["il2cpp_levels"]}}))


def gate_tables(records, stripped, budget):
    """The verdict of one run: its problems (gate_run_problems, and a platform that is not the budget's) and each
    delta against its reference (rows: ok, over or stale)."""
    problems = gate_run_problems(records, stripped)
    players = gate_players(records, stripped)
    platform = gate_platform(records)
    for key, value in platform.items():
        if budget["measured"].get(key) != value:
            problems.append("the budget was measured with {} {}, this run with {}: its references do not compare; "
                            "re-measure them with {}".format(key, json.dumps(budget["measured"].get(key), sort_keys=True),
                                                             json.dumps(value, sort_keys=True), GATE_WRITE))
    t, s = budget["threshold_percent"], budget["stale_percent"]
    rows, measured = [], gate_deltas(records)
    for name in measured:
        for level in SIZE_LEVELS:
            for m in GATE_MEASURES:
                ref, got = budget["deltas"][name][level][m], measured[name][level][m]
                verdict = "over" if got * 100 > ref * (100 + t) else "stale" if ref * 100 > got * (100 + s) else "ok"
                rows.append({"delta": name, "level": level, "measure": m, "reference": ref, "measured": got,
                             "limit": ref * (100 + t) // 100, "verdict": verdict})
    files = {delta_name(a, b): {level: records[a]["levels"][level]["binary"]["file_bytes"]
                                - records[b]["levels"][level]["binary"]["file_bytes"] for level in SIZE_LEVELS}
             for a, b in GATE_DELTAS}
    r0 = records[GATE_CONFIGS[0]]
    return {"schema": 1, "suite": "head-to-head", "kind": "code-size gate", "problems": problems,
            "threshold_percent": t, "stale_percent": s, "budget_run": budget["measured"]["run"],
            "budget_commit": budget["measured"]["commit"], "platform": platform,
            "environment": {"commit": r0["commit"], "head": r0.get("head"), "describe": r0.get("describe"),
                            "github": r0.get("github") or {}},
            "rows": rows, "file_bytes": files,
            "players": [dict({k: (p["smoke"].get(k) if k in ("ok", "rows", "problems") else p[k])
                              for k in ("player", "level", "config", "rows", "nope_bytes", "ok", "problems")},
                             adapters=None if p["adapters"] is None else {
                                 k: p["adapters"].get(k) for k in ("ok", "checks", "allocation", "problems")})
                        for p in players],
            "breakdown": {delta_name(a, b): {level: gate_breakdown(records, a, b, level) for level in SIZE_LEVELS}
                          for a, b in GATE_DELTAS}}


def gate_breakdown(records, a, b, level):
    """Where a delta is: the loaded sections and the generated C++ per assembly whose size differs, the largest first."""
    x, y = records[a]["levels"][level], records[b]["levels"][level]
    sx = {n: size for n, size, _ in x["binary"]["section_list"]}
    sy = {n: size for n, size, _ in y["binary"]["section_list"]}
    sections = {n: sx.get(n, 0) - sy.get(n, 0) for n in set(sx) | set(sy)}
    cx, cy = x.get("cpp_bytes") or {}, y.get("cpp_bytes") or {}  # None: the build kept no il2cppOutput
    cpp = {n: cx.get(n, 0) - cy.get(n, 0) for n in set(cx) | set(cy)}
    order = lambda d: [[n, v] for n, v in sorted(d.items(), key=lambda kv: (-abs(kv[1]), kv[0])) if v]  # noqa: E731
    return {"sections": order(sections), "cpp": order(cpp)}


def fmt_percent(got, ref):
    return "{:+.2f}%".format((got - ref) * 100.0 / ref)


def gate_failures(t):
    """One line per delta that fails, with what to do about it."""
    out = []
    for r in t["rows"]:
        where = "{} at {}, {}".format(r["delta"], r["level"].capitalize(), r["measure"])
        if r["verdict"] == "over":
            out.append("{}: {} is {:.2f}% above the reference {} (the limit is +{}%, {}). If the growth is intended, record it "
                       "in the pull request: {} raises the reference in docs/testing/code-size-budget.json, which the "
                       "Ratchet check passes only with the label ratchet-loosening, a maintainer's decision".format(
                           where, fmt_size(r["measured"]), (r["measured"] - r["reference"]) * 100.0 / r["reference"],
                           fmt_size(r["reference"]), t["threshold_percent"], fmt_size(r["limit"]), GATE_WRITE))
        elif r["verdict"] == "stale":
            out.append("{}: {} is {:.2f}% under the reference {} (the reference may be {}% above it): record the smaller "
                       "number with {} "
                       "(a lower reference needs no label)".format(
                           where, fmt_size(r["measured"]), (r["reference"] - r["measured"]) * 100.0 / r["reference"],
                           fmt_size(r["reference"]), t["stale_percent"], GATE_WRITE))
    return out


def gate_markdown(t, heading="##"):
    e, pf = t["environment"], t["platform"]
    failures = gate_failures(t)
    lines = ["{} {}".format(heading, GATE_TITLE), ""]
    if t["problems"]:
        lines += ["Problems:", ""] + ["- " + p for p in t["problems"]] + [""]
    if failures:
        lines += ["Over the budget:", ""] + ["- " + f for f in failures] + [""]
    lines += ["{} of {}; Unity {}, IL2CPP Release (OptimizeSpeed), {}; GameAssembly read as {}. The references are "
              "docs/testing/code-size-budget.json, measured by [this run]({}) on {}.".format(
                  run_link({"environment": e}), (e.get("head") or e.get("commit") or "")[:12], pf["unity_version"],
                  pf["target"], pf["format"], t["budget_run"], t["budget_commit"][:12]), "",
              "Resolution: 1 byte. Sections are every loaded section of GameAssembly with bytes in the file (on ELF, "
              "the dynamic linker's tables too), code is its text section and the `il2cpp` section, both summed from "
              "the section headers and cross-checked by `size -A -d`; one build per configuration and level. A delta "
              "fails when it is more than {}% above its reference, or its reference more than {}% above it. The file "
              "is reported, not gated: it grows in pages.".format(t["threshold_percent"], t["stale_percent"]), "",
              "| Added | Level | Measured | Reference | Change | Limit | Verdict |", "|---|---|---|---|---|---|---|"]
    for r in t["rows"]:
        lines.append("| {} ({}) | {} | {} | {} | {} | {} | {} |".format(
            r["delta"], r["measure"], r["level"].capitalize(), fmt_size(r["measured"]), fmt_size(r["reference"]),
            fmt_percent(r["measured"], r["reference"]), fmt_size(r["limit"]),
            {"ok": "ok", "over": "**over the limit**", "stale": "**reference stale**"}[r["verdict"]]))
    lines += ["", "File (not gated): " + "; ".join("{} {} {}".format(name, level.capitalize(), fmt_size(n, True))
                                                   for name, v in t["file_bytes"].items() for level, n in v.items()) + ".",
              "", "{}# Stripped players".format(heading), "",
              "Every NOPE row each player builds, once each in verify mode, frame-sliced, with NOPE as a game installs "
              "it and a link.xml that never names it; each family's checksum must be the same in every player and "
              "equal to base's hand-written twin. {} is both with its rows on Awaitable, and its players also run "
              "NOPE's Unity adapters once (NopeJson; NopeWebRequest on UniTask and on Awaitable, over file:// and a "
              "refused loopback port), each of which must return what it should. NOPE.Runtime.dll is its IL after "
              "stripping: smaller at High than at Minimal, and in the Mono players than at Disabled too (and at "
              "IL2CPP High of {} than at Mono Disabled), where UniTask.dll must also be smaller at Minimal than at "
              "Disabled; or the gate fails.".format(STRIPPED_CONFIG, STRIPPED_CONFIG), "",
              "| Player | Managed stripping | Configuration | Rows | NOPE.Runtime.dll | Smoke run | Unity adapters |",
              "|---|---|---|---|---|---|---|"]
    for p in t["players"]:
        a = p.get("adapters")
        lines.append("| {} | {} | {} | {} | {} | {} | {} |".format(
            p["player"], p["level"].capitalize(), p["config"], p["rows"],
            fmt_size(p["nope_bytes"]) if isinstance(p["nope_bytes"], int) else "none",
            "exit 0, every checksum its family's" if p["ok"] else "**failed**: " + "; ".join(p["problems"] or []),
            "not run" if a is None else "{} checks, each as it should".format(a.get("checks")) if a.get("ok")
            else "**failed**: " + "; ".join(a.get("problems") or [])))
    lines.append("")
    lines += adapter_allocation_markdown(t["players"], heading)
    for name, levels in t["breakdown"].items():
        for level, b in levels.items():
            if not any(r["verdict"] != "ok" for r in t["rows"] if r["delta"] == name and r["level"] == level):
                continue
            lines += ["{}# What {} at {} is made of in this run".format(heading, name, level.capitalize()), "",
                      "Sections: " + (", ".join("`{}` {}".format(n, fmt_size(v, True)) for n, v in b["sections"])
                                      or "no section differs") + ".",
                      "", "Generated C++: " + (", ".join("{} {}".format(n, fmt_size(v, True)) for n, v in b["cpp"])
                                               or "no assembly differs") + ".", ""]
    return "\n".join(lines)


def adapter_allocation_cell(rows, row_id, unit, by_hand):
    """One player's number of one row: bytes per unit, and how much more than its row by hand (None: none)."""
    r = rows.get(row_id)
    if r is None:
        return "not measured"
    if "failed" in r:
        return "failed: " + r["failed"]
    text = "{:,.1f} B/{}".format(r["growth"] / r["count"], unit)
    if r["collections"]:
        text += " ({} collections: not reliable)".format(r["collections"])
    hand = rows.get(by_hand) if by_hand else None
    if hand is not None and "failed" not in hand:
        text += " ({:+,.1f} B over {})".format(r["growth"] / r["count"] - hand["growth"] / hand["count"], by_hand)
    return text


def adapter_allocation_markdown(players, heading):
    """The table of what NOPE's Unity adapters allocate in each player that ran them (ADAPTER_ALLOCATION, #164)."""
    measured = [p for p in players if p.get("adapters") and p["adapters"].get("allocation")]
    if not measured:
        return []
    lines = ["{}# What NOPE's Unity adapters allocate (advisory)".format(heading), "",
             "Measured in the players above after their checks (#164), not gated. The managed heap's growth with the "
             "collector off (GarbageCollector.GCMode Manual, as the head-to-head players measure B/op), over a second "
             "phase of 4,096 requests (or 16 MB of growth, or 1,048,576 reads; the first phase refills what the last "
             "collection freed), 32 requests at a time, the player loop running until each has completed. A warm-up "
             "that is not recorded (hand.error, hand.text) grows the heap and the collector's tables first, so that no "
             "row pays for it. A request is file:// of 44 bytes, or a loopback port nothing listens on. The heap grows "
             "in 4 KB blocks, a byte per request over 4,096 requests. Each adapter's row is compared with the same "
             "request by hand: what it allocates "
             "above that is its own. A row counts the frames its requests took; the row frames is a frame alone.", "",
             "| Row | What | " + " | ".join("{} {}".format(p["player"], p["level"].capitalize()) for p in measured) + " |",
             "|---|---|" + "---|" * len(measured)]
    for row_id, unit, by_hand, what in ADAPTER_ALLOCATION:
        lines.append("| {} | {} | {} |".format(row_id, what, " | ".join(
            adapter_allocation_cell(p["adapters"]["allocation"], row_id, unit, by_hand) for p in measured)))
    return lines + [""]


def gate_inputs(paths):
    """The size files of GATE_CONFIGS and stripped-measure's file, told apart by their kind."""
    sizes, stripped = [], []
    for path in paths:
        r = load(path)
        (stripped if isinstance(r, dict) and r.get("kind") == STRIPPED_KIND else sizes).append(path)
    if len(stripped) != 1:
        raise GateError("{} files of stripped-measure, not one: {}".format(len(stripped), ", ".join(stripped) or "none"))
    records = read_sizes(sizes, GATE_CONFIGS)
    return records, read_stripped(stripped[0], records)


def gate_write(records, stripped, path):
    """The budget of one clean run of CI: its deltas become the references, its platform the budget's; the
    percentages are kept (the defaults for a new file). Prints what changed."""
    where = repo_path(path)
    old = read_budget(path) if os.path.exists(path) else None
    problems = gate_run_problems(records, stripped)
    if problems:
        raise GateError("a budget is recorded from a clean run only:\n" + "\n".join("- " + p for p in problems))
    files = list(records.items()) + [(GATE_STRIPPED, stripped)]
    runs = {name: gate_run({GATE_CONFIGS[0]: r}) for name, r in files}
    if not all(runs.values()):
        raise GateError("the size files do not name the run of CI that wrote them ({}): a budget is measured on "
                        "CI".format(", ".join(name for name, run in runs.items() if not run)))
    # One run, whatever attempt wrote each file: a re-run of the failed jobs keeps the files of the jobs that passed,
    # of the same commit, as the verdict reads them (#224, #193). The budget names the newest of those attempts.
    whole = {name: re.sub(r"/attempts/\d+$", "", run) for name, run in runs.items()}
    if len(set(whole.values())) != 1:
        raise GateError("the size files come from different runs: {}".format(
            "; ".join("{} {}".format(name, run) for name, run in runs.items())))
    attempt = lambda r: int((r.get("github") or {}).get("run_attempt") or 1)  # noqa: E731
    run = runs[max(files, key=lambda f: attempt(f[1]))[0]]
    if any(r.get("changes") for r in list(records.values()) + [stripped]):
        raise GateError("the size files were built from a working tree with uncommitted changes")
    budget = {"schema": 1, "kind": SIZE_BUDGET_KIND, "about": GATE_ABOUT,
              "threshold_percent": old["threshold_percent"] if old else GATE_THRESHOLD_PERCENT,
              "stale_percent": old["stale_percent"] if old else GATE_STALE_PERCENT,
              "measured": dict({"run": run, "commit": records[GATE_CONFIGS[0]]["commit"]}, **gate_platform(records)),
              "deltas": gate_deltas(records)}
    for name, levels in budget["deltas"].items():
        for level, measures in levels.items():
            for m, n in measures.items():
                before = old["deltas"][name][level][m] if old else None
                print("{} at {}, {}: {}{}".format(name, level.capitalize(), m, fmt_size(n), "" if before is None else
                                                  " (was {}, {}{})".format(fmt_size(before), fmt_percent(n, before),
                                                                           ": a raise needs the label ratchet-loosening"
                                                                           if n > before else "")))
    with open(path, "w", encoding="utf-8") as fh:
        json.dump(budget, fh, indent=2, allow_nan=False)
        fh.write("\n")
    print("wrote " + where)
    return 0


# What the gate's builds read (.github/workflows/code-size.yml, job changes): NOPE's package and the repository's Unity
# manifest (the modules' versions), the budget, this suite's sources and tools for the players, the regression suite's
# harness, player, catalogue, variants and the tools these import, the MSBuild files and SDK pin the variants are
# evaluated with, and the workflow. A folder ends in "/"; Markdown files never change a build.
GATE_INPUTS = (
    "Packages/",
    "docs/testing/code-size-budget.json",
    "dotnet/benchmarks/HeadToHead/tools/", "dotnet/benchmarks/HeadToHead/Scenarios/",
    "dotnet/benchmarks/HeadToHead/Variants/", "dotnet/benchmarks/HeadToHead/Player/",
    "dotnet/benchmarks/HeadToHead/catalogue.json",
    "dotnet/benchmarks/Regression/Harness/", "dotnet/benchmarks/Regression/Player/",
    "dotnet/benchmarks/Regression/Catalogue/", "dotnet/benchmarks/Regression/Variants/",
    "dotnet/benchmarks/Regression/tools/players.py", "dotnet/benchmarks/Regression/tools/regression.py",
    "dotnet/global.json", "dotnet/NuGet.config",
    "dotnet/build/",
    ".github/workflows/code-size.yml",
    # The lexer size_source_problems reads the size projects' sources with (#224).
    ".github/scripts/cs_source.py",
    # What the verdict and the tracking issue read the build jobs' files with (#224, #193; #249).
    ".github/scripts/attempt_artifacts.py",
    # What the build jobs use to retry an il2cpp/UnityLinker segfault once (#328).
    ".github/scripts/code_size_retry.py",
)
# MSBuild reads these from every folder above a project it evaluates (#222 review): the three imports, and
# Directory.Build.rsp, the response file whose switches (-p:DefineConstants=..., say) `dotnet msbuild` takes as its own.
# sizes-setup evaluates the harness (Regression/Harness) and NOPE's variant (HeadToHead/Variants/H2HNope), so each of
# their ancestor folders up to the repository's root that no folder of GATE_INPUTS holds is listed here, whether the
# file exists today or not.
GATE_MSBUILD_IMPORTS = ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props",
                        "Directory.Build.rsp")
GATE_MSBUILD_FOLDERS = ("", "dotnet/", "dotnet/benchmarks/", "dotnet/benchmarks/HeadToHead/",
                        "dotnet/benchmarks/Regression/")
GATE_MSBUILD_INPUTS = tuple(d + f for d in GATE_MSBUILD_FOLDERS for f in GATE_MSBUILD_IMPORTS)


def gate_input(path):
    return not path.endswith(".md") and (path in GATE_MSBUILD_INPUTS or any(
        path == p or p.endswith("/") and path.startswith(p) for p in GATE_INPUTS))


def gate_changed_files(commits):
    """The files git diff lists between commits, as they are named (core.quotePath=false, NUL-separated: a quoted,
    octal-escaped name of a non-ASCII file would match no input, #222 review). None, with git's message, when git
    cannot compare them."""
    r = subprocess.run(["git", "-C", REPO, "-c", "core.quotePath=false", "diff", "--name-only", "--no-renames", "-z"]
                       + commits + ["--"], capture_output=True)
    if r.returncode != 0:
        err = r.stderr.decode("utf-8", "replace").strip()
        return None, err.splitlines()[-1] if err else str(r.returncode)
    return [f for f in r.stdout.decode("utf-8", "surrogateescape").split("\0") if f], None


def gate_changes(args):
    """Whether the gate builds: a file of GATE_INPUTS that differs between --base and --head (with --merge-base, between
    their merge base and --head, a pull request's own changes). What it cannot tell (no base, a base git cannot
    compare) builds. A pull request's event without --merge-base is refused: compared with its base's tip, the files
    develop changed since would decide. Writes run=true|false to --github-output."""
    if args.event == "pull_request" and not args.merge_base:
        raise GateError("gate-changes for a pull request compares its own changes: --merge-base is missing")
    zero = not args.base or set(args.base) == {"0"}
    if zero:
        run, why = True, "no commit to compare with: the gate builds"
    else:
        commits = ["{}...{}".format(args.base, args.head)] if args.merge_base else [args.base, args.head]
        files, err = gate_changed_files(commits)
        if files is None:
            run, why = True, "git cannot compare {} with {} ({}): the gate builds".format(args.base[:12], args.head[:12],
                                                                                         err)
        else:
            changed = [f for f in files if gate_input(f)]
            run = bool(changed)
            why = ("{} of the gate's inputs changed: {}".format(len(changed), ", ".join(changed[:20]) +
                                                                (", ..." if len(changed) > 20 else ""))
                   if changed else "no input of the gate changed: nothing to build")
    print(why)
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("run={}\n".format("true" if run else "false"))
    return 0


# ---- develop (#224; Opus N5 of #222)
#
# Strict up-to-date checks are off on develop, so two pull requests that each pass can together put develop over the
# budget. The push run that judges the second merge then fails. gate-tracking-issue keeps one issue open for that
# streak, as the nightly player benchmarks do (players.py tracking-issue), and gate-develop names develop's last push
# run that built the players in the failure of a pull request, whose deltas then hold growth that is not its own.
GATE_WORKFLOW = "code-size.yml"
GATE_TRACKING_TITLE = "The code-size gate fails on develop (#224)"
GATE_TRACKING_MARK = "<!-- code-size: tracking issue (#224) -->"
# The jobs that build players (code-size.yml: "Code size, IL2CPP players (...)", "Code size, stripped players ..."). A run
# that skipped them judged nothing: no input of the gate changed in its push.
GATE_BUILD_JOB = re.compile(r"^Code size, ")
GATE_DEVELOP_RUNS = 30


def gate_tracking_body(status, tables, run_url, sha):
    """The text of the tracking issue's opening post or comment: for a failure, what the gate named (gate.json, when
    the gate got as far as writing it)."""
    lines = []
    if status != "failed":
        return ("The code-size gate passed again on `develop` at {} ([run]({})). Close this issue when the cause of the "
                "failure above is understood.\n".format(sha[:12], run_url))
    lines.append("The code-size gate failed on `develop` at {} ([run]({})).".format(sha[:12], run_url))
    lines.append("")
    t = None
    if tables and os.path.exists(tables):
        try:
            t = load(tables)
        except GateError:
            t = None
    found = (t.get("problems") or []) + gate_failures(t) if isinstance(t, dict) and isinstance(t.get("rows"), list) else []
    if found:
        lines += ["- " + str(x).splitlines()[0] for x in found[:20]]
    else:
        lines.append("The gate wrote no table that names a failure: a build or a smoke run failed before it, or the job "
                     "that decides what to build did (see the run's log).")
    lines += ["", "Strict up-to-date checks are off on `develop`, so two pull requests that each passed can together put "
              "it over the budget. Until a push run passes again, a pull request that changes an input of the gate is "
              "judged on top of this growth, and its failure names this run. Fix the growth, or raise the reference in "
              "a pull request of its own (`headtohead.py sizes-gate --write`; the label `ratchet-loosening` is the "
              "maintainer's call). Close this issue once a push run has passed again."]
    return "\n".join(lines) + "\n"


def gate_tracking_issue(args):
    repo = args.repo or os.environ.get("GITHUB_REPOSITORY")
    if not repo:
        raise GateError("--repo is required outside GitHub Actions")
    body = gate_tracking_body(args.status, args.tables, args.run_url, args.sha)
    return P.post_tracking_issue(repo, args.status, body, args.dry_run, GATE_TRACKING_TITLE, GATE_TRACKING_MARK,
                                 "develop's push run")


def develop_runs(repo, limit=GATE_DEVELOP_RUNS):
    """The newest completed push runs of the gate's workflow on develop: [{id, head_sha, conclusion, html_url}]."""
    what = "the push runs of {} on develop".format(GATE_WORKFLOW)
    data = P.gh_json(what, "api", "repos/{}/actions/workflows/{}/runs?branch=develop&event=push&status=completed"
                     "&per_page={}".format(repo, GATE_WORKFLOW, limit))
    runs = data[0].get("workflow_runs") if len(data) == 1 and isinstance(data[0], dict) else None
    if not isinstance(runs, list):
        raise GateError("{}: gh answered without a list of runs: {!r}".format(what, data)[:300])
    for r in runs:
        P.require(r, {"id": int, "head_sha": str, "conclusion": str, "html_url": str}, "a run of " + what)
    return runs


def run_built(repo, run):
    """Whether a run's final attempt ran a job that builds players (GATE_BUILD_JOB)."""
    what = "the jobs of run {}".format(run["id"])
    data = P.gh_json(what, "api", "repos/{}/actions/runs/{}/jobs?per_page=100".format(repo, run["id"]))
    jobs = data[0].get("jobs") if len(data) == 1 and isinstance(data[0], dict) else None
    if not isinstance(jobs, list):
        raise GateError("{}: gh answered without a list of jobs: {!r}".format(what, data)[:300])
    return any(isinstance(j, dict) and GATE_BUILD_JOB.match(str(j.get("name"))) and j.get("conclusion") not in
               (None, "skipped") for j in jobs)


def gate_develop_text(repo):
    """Where develop stands, for the failure of a pull request: its last push run that built the players (none among
    the last GATE_DEVELOP_RUNS: said so), and the open tracking issue."""
    runs = develop_runs(repo)
    last = next((r for r in runs if run_built(repo, r)), None)
    issue = P.open_tracking_issue(repo, GATE_TRACKING_TITLE, GATE_TRACKING_MARK)
    tracked = " The tracking issue #{} is open.".format(issue) if issue else ""
    if last is None:
        return ("No push run of {} on develop among the last {} built the players: develop's own sizes are not "
                "known here.{}".format(GATE_WORKFLOW, len(runs), tracked))
    where = "develop's last push run that built the players, {} at {},".format(last["html_url"], last["head_sha"][:12])
    if last["conclusion"] == "success":
        return "{} passed: compare this run's tables with its.{}".format(where, tracked)
    return ("{} ended with {}: develop itself may be over the gate, so a delta here may hold growth that is not this "
            "pull request's. Compare this run's tables with its.{}".format(where, last["conclusion"], tracked))


def gate_develop(args):
    """Never fails: the pointer is for the reader of a failed verdict, which fails on its own."""
    repo = args.repo or os.environ.get("GITHUB_REPOSITORY")
    try:
        if not repo:
            raise GateError("--repo is required outside GitHub Actions")
        text = gate_develop_text(repo)
    except GateError as e:
        print("::warning title={}::develop's push runs cannot be read: {}".format(GATE_TITLE, str(e).splitlines()[0]))
        return 0
    print("::error title={}::{}".format(GATE_TITLE, text))
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as fh:
            fh.write("### Develop\n\n{}\n\n".format(text))
    return 0


def sizes_gate(args):
    records, stripped = gate_inputs(args.files)
    if args.write:
        return gate_write(records, stripped, args.budget)
    t = gate_tables(records, stripped, read_budget(args.budget))
    if args.tables:
        os.makedirs(os.path.dirname(os.path.abspath(args.tables)), exist_ok=True)
        with open(args.tables, "w", encoding="utf-8") as fh:
            dump(t, fh)
    text = gate_markdown(t)
    if args.markdown:
        os.makedirs(os.path.dirname(os.path.abspath(args.markdown)), exist_ok=True)
    for path in (args.markdown, args.summary):
        if path:
            with open(path, "a" if path == args.summary else "w", encoding="utf-8") as fh:
                fh.write(text + "\n")
    print(text)
    errors = t["problems"] + gate_failures(t)
    for p in errors:
        print("::error title={}::{}".format(GATE_TITLE, p.splitlines()[0]))
    return 1 if errors else 0


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="command", required=True)
    r = sub.add_parser("run")
    r.add_argument("--framework", required=True, choices=FRAMEWORKS)
    r.add_argument("--out", required=True)
    r.add_argument("--passes", type=int, default=3)
    r.add_argument("--quick", action="store_true", help="short settings for trying the pipeline; not for numbers")
    r.add_argument("--no-build", action="store_true")
    r.add_argument("--skip-isolated", action="store_true")
    g = sub.add_parser("report")
    g.add_argument("run")
    g.add_argument("--tables")
    g.add_argument("--markdown")
    g.add_argument("--summary")
    c = sub.add_parser("compare")
    c.add_argument("a")
    c.add_argument("b")
    c.add_argument("--out")
    u = sub.add_parser("publish")
    u.add_argument("run1")
    u.add_argument("run2")
    u.add_argument("--also", nargs="*", default=[], metavar="TABLES",
                   help="the tables of every other run dispatched on the commit, for this framework or player series")
    pg = sub.add_parser("page")
    pg.add_argument("--check", action="store_true")
    sub.add_parser("cfe-latest")
    sub.add_parser("cfe-pin")
    ps = sub.add_parser("players-setup")
    ps.add_argument("--project", default=PLAYER_PROJECT)
    ps.add_argument("--unity-version", default=P.UNITY_VERSION, help="ProjectSettings/ProjectVersion.txt")
    pb = sub.add_parser("players-build", help="build one configuration's two players on this machine (#86 phase 3b)")
    pb.add_argument("--unity", required=True, help="the Unity Editor executable (Unity.app/Contents/MacOS/Unity)")
    pb.add_argument("--config", required=True, choices=PLAYER_CONFIGS)
    pb.add_argument("--project", default=PLAYER_PROJECT)
    pb.add_argument("--builds", required=True, help="players.py build's --builds: <builds>/<config>/<variant>")
    lc = sub.add_parser("local", help="one configuration's players on this machine: setup, build, run, report")
    lc.add_argument("--unity", help="the Unity Editor executable (Unity.app/Contents/MacOS/Unity)")
    lc.add_argument("--unity-version", help="the Editor's version, when it is not in a Unity.app bundle")
    lc.add_argument("--config", choices=PLAYER_CONFIGS)
    lc.add_argument("--passes", type=int, default=3)
    lc.add_argument("--out", default=LOCAL_OUT)
    lc.add_argument("--rebuild", action="store_true", help="build again even when this commit's build exists")
    lc.add_argument("--quick", action="store_true", help="short settings for trying the pipeline; not for numbers")
    lc.add_argument("--clean", action="store_true", help="remove obj/Local (every local project and build) and stop")
    pr = sub.add_parser("players-run")
    pr.add_argument("--config", required=True, choices=PLAYER_CONFIGS)
    pr.add_argument("--project", default=PLAYER_PROJECT)
    pr.add_argument("--builds", required=True, help="the folder that holds one folder per variant (players.py build)")
    pr.add_argument("--out", required=True)
    pr.add_argument("--passes", type=int, default=3)
    pr.add_argument("--frames", type=int, default=PLAYER_FRAMES, help="operations per frame (frame-sliced mode)")
    pr.add_argument("--quick", action="store_true", help="short settings for trying the pipeline; not for numbers")
    pr.add_argument("--launcher", help="a command prefix that runs each player")
    pr.add_argument("--chrome", help="WebGL players: this Chrome instead of the one tools/web pins (not for the page)")
    pp = sub.add_parser("players-report")
    pp.add_argument("run")
    pp.add_argument("--tables")
    pp.add_argument("--markdown")
    pp.add_argument("--summary")
    pf = sub.add_parser("players-frames", help="two runs of one player build at two frame sizes, side by side")
    pf.add_argument("runs", nargs=2, metavar="RUN")
    pf.add_argument("--tables")
    pf.add_argument("--markdown")
    pf.add_argument("--summary")
    ss = sub.add_parser("sizes-setup", help="the Unity project of one code-size configuration, or of the stripped "
                                            "players (full)")
    ss.add_argument("--config", required=True, choices=list(PROJECT_CONFIGS))
    ss.add_argument("--project", help="default: obj/Sizes/<config>")
    ss.add_argument("--unity-version", default=P.UNITY_VERSION)
    ss.add_argument("--github-output", help="append defines=, variant= and project= to this file (a workflow step's)")
    sm = sub.add_parser("sizes-measure", help="the sizes of one configuration's two builds, and their smoke runs")
    sm.add_argument("--config", required=True, choices=list(SIZE_CONFIGS))
    sm.add_argument("--project", help="default: obj/Sizes/<config>")
    sm.add_argument("--builds", required=True, help="a folder that holds the configuration's two builds")
    sm.add_argument("--out", required=True)
    sm.add_argument("--launcher", help="a command prefix that runs each player")
    st = sub.add_parser("stripped-measure", help="#83, #224: full's project as Mono players at every stripping level and "
                                                 "an IL2CPP player at High, each run once and in the adapters mode")
    st.add_argument("--builds", required=True)
    st.add_argument("--out", required=True)
    st.add_argument("--project", help="the project the builds were made from (default: obj/Sizes/full)")
    st.add_argument("--launcher", help="a command to start each player with (xvfb-run --auto-servernum on CI)")
    sp = sub.add_parser("sizes-publish", help="the sizes on the page: two size runs that built the same bytes")
    sp.add_argument("run1")
    sp.add_argument("run2")
    sp.add_argument("--also", nargs="*", default=[], metavar="TABLES",
                    help="the size tables of every other size run dispatched on the commit")
    sl = sub.add_parser("sizes-local", help="the four size configurations on this machine: build, measure, report")
    sl.add_argument("--unity", required=True, help="the Unity Editor executable (Unity.app/Contents/MacOS/Unity)")
    sl.add_argument("--unity-version", help="the Editor's version, when it is not in a Unity.app bundle")
    sl.add_argument("--out", default=LOCAL_OUT)
    rp = sub.add_parser("reproduce", help="the whole table on this machine in one command: every CoreCLR framework, "
                                          "and with --unity every player configuration of that Editor and its sizes")
    rp.add_argument("--frameworks", nargs="*", choices=FRAMEWORKS, default=list(FRAMEWORKS),
                    help="the CoreCLR frameworks (default: all; none: no CoreCLR run)")
    rp.add_argument("--unity", help="the Unity Editor executable (Unity.app/Contents/MacOS/Unity): its players and "
                                    "sizes")
    rp.add_argument("--unity-version", help="the Editor's version, when it is not in a Unity.app bundle")
    rp.add_argument("--passes", type=int, default=3)
    rp.add_argument("--out", default=LOCAL_OUT)
    rp.add_argument("--quick", action="store_true", help="short settings for trying the pipeline; not for numbers")
    sr = sub.add_parser("sizes-report", help="what each library adds, from the size files of the four configurations")
    sr.add_argument("files", nargs="+", metavar="SIZES_JSON")
    sr.add_argument("--tables")
    sr.add_argument("--markdown")
    sr.add_argument("--summary")
    sg = sub.add_parser("sizes-gate", help="#83: what NOPE adds against docs/testing/code-size-budget.json, and the "
                                           "stripped players")
    # Any number: with files missing (none downloaded, say), the gate names what it lacks.
    sg.add_argument("files", nargs="*", metavar="JSON", help="sizes-base.json, sizes-nope.json, sizes-both.json and "
                                                             "stripped-nope.json of one run")
    sg.add_argument("--budget", default=SIZE_BUDGET)
    sg.add_argument("--write", action="store_true", help="record the run's deltas as the references")
    sg.add_argument("--tables")
    sg.add_argument("--markdown")
    sg.add_argument("--summary")
    gt = sub.add_parser("gate-tracking-issue", help="#224: open or update the issue of a failing push run on develop")
    gt.add_argument("--status", required=True, choices=("passed", "failed"))
    gt.add_argument("--tables", help="the verdict's gate.json (missing: the issue names no delta)")
    gt.add_argument("--run-url", required=True)
    gt.add_argument("--sha", required=True)
    gt.add_argument("--repo")
    gt.add_argument("--dry-run", action="store_true", help="say what a push run would do; write nothing")
    gd = sub.add_parser("gate-develop", help="#224: develop's last push run that built the players, for a failed PR")
    gd.add_argument("--repo")
    gd.add_argument("--summary")
    gc = sub.add_parser("gate-changes", help="#83: whether the code-size gate builds (a file it reads changed)")
    gc.add_argument("--base", default="", help="the commit to compare with (empty or zeros: build)")
    gc.add_argument("--head", default="HEAD")
    gc.add_argument("--merge-base", action="store_true", help="compare the merge base of --base and --head")
    gc.add_argument("--event", default="", help="the workflow's event: pull_request requires --merge-base")
    gc.add_argument("--github-output")
    args = p.parse_args(argv)
    try:
        return {"run": run, "report": report, "compare": compare, "publish": publish, "page": page,
                "cfe-latest": cfe_latest, "cfe-pin": cfe_pin, "players-setup": players_setup,
                "players-build": players_build, "local": local,
                "players-run": players_run, "players-report": players_report,
                "players-frames": players_frames, "sizes-setup": sizes_setup, "sizes-measure": sizes_measure,
                "stripped-measure": stripped_measure, "sizes-report": sizes_report,
                "sizes-publish": sizes_publish, "sizes-local": sizes_local, "sizes-gate": sizes_gate,
                "reproduce": reproduce,
                "gate-changes": gate_changes, "gate-tracking-issue": gate_tracking_issue,
                "gate-develop": gate_develop}[args.command](args)
    except GateError as e:
        print("::error title=Head-to-head::" + str(e).splitlines()[0])
        print(str(e), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
