#!/usr/bin/env python3
"""The head-to-head suite of #86: NOPE and CSharpFunctionalExtensions (CFE) on the same flows, with the hand-written code
of each flow as the floor, measured by the regression suite's harness and host (../../Regression, #97).

  headtohead.py run --framework net8.0 --out DIR [--passes 3] [--quick] [--no-build] [--skip-isolated]
      Builds the host and runs every process in a fixed order: inspect and probe (each variant), verify (each variant,
      dynamic PGO off as in the regression suite), mixed (passes x scenario orders x variant orders, a process per
      variant), isolated (BenchmarkDotNet, an invocation per variant, a process per case). A failure stops the run,
      except in isolated mode, which is recorded and reported.
  headtohead.py report DIR [--tables FILE] [--markdown FILE] [--summary FILE]
      Checks the run and computes its tables. Exit 1 when the run cannot be published: a measured assembly compiled
      without optimization or without a DebuggableAttribute, a manifest that differs from the pins (CFE's version, its
      DLL's hash, its package's content hash, the processes' shared binaries), a catalogue that differs from
      catalogue.json, a checksum that differs within a family or between modes, a mixed process missing from the plan.
  headtohead.py compare A B [--out FILE]
      Whether run B reproduces the ratios run A publishes: within 10%, else "not reproduced".
  headtohead.py publish RUN1 RUN2
      Copies the tables of two full CI runs of one framework into docs/benchmarks/head-to-head/ (RUN1 is published,
      RUN2 is the reproduction) and regenerates the page.
  headtohead.py page [--check]
      Regenerates docs/benchmarks/head-to-head.md and head-to-head/samples.csv from the committed tables; --check
      fails when the committed files differ from what the tables give.
  headtohead.py cfe-latest
      The newest CFE version on NuGet against the pin (catalogue.json and Directory.Packages.props).
  headtohead.py cfe-pin
      Writes the pinned package's hashes into catalogue.json from the NuGet cache, after a locked restore (README).

Publication rules (README, "What the page publishes"). A row's time in a mode is the median of its processes' medians
(mixed: each process's median over its rounds; isolated: each BenchmarkDotNet launch's median), its minimum the
smallest time any process saw, and its spread the larger of the distance from the median to the minimum and half the
range of the processes' medians, both relative to the median (positioning.md 8.3, rule 4, and the processes). A row
is marked, and no ratio of it is published, when its median is more than 1.25 times its minimum ("wide"), or, in mixed
mode, when the medians of the two scenario orders differ by more than 25% ("orders"). A ratio is published only when it
differs from 1 by more than the larger spread of its two rows; else it reads "within spread". NOPE's time over CFE's,
which compares two processes, is published only when the hand-written twins that both processes run (the twins of the
two task types compared) agree within their spread; else it reads "not comparable (processes disagree)" and the page
shows the twins' ratio ("marked (twin)" when a twin is marked itself). Standard library only; reuses regression.py's helpers unchanged.
"""
import argparse
import csv
import glob
import io
import json
import os
import re
import statistics
import subprocess
import sys
import time
import urllib.request

TOOLS = os.path.dirname(os.path.abspath(__file__))
SUITE = os.path.dirname(TOOLS)
sys.path.insert(0, os.path.join(os.path.dirname(SUITE), "Regression", "tools"))
import regression as R  # noqa: E402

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
BACKENDS = ("sync", "unitask", "task", "valuetask")
LAMBDAS = ("capturing", "static")
# The CFE asset the CoreCLR host loads: the variants are built for net8.0 (Variants/HeadToHead.targets).
CFE_ASSET = {"net8.0": "net8.0", "net9.0": "net8.0"}
# The assemblies whose code every process measures, besides the variant itself (inspect, HeadToHeadProgram.cs).
SHARED_ASSEMBLIES = ("NOPE.Regression.Harness", "NOPE.HeadToHead", "UniTask")
CFE_ASSEMBLY = "CSharpFunctionalExtensions"
EXIT_REFUSED = 3

WIDE = 1.25
ORDER_SPLIT = 0.25
REPRODUCE = 0.10
UNITY7 = "7000.0.0a23"
WITHIN = "within spread"
DISAGREE = "not comparable (processes disagree)"
MARKED = "marked"
PUBLISHED = "published"
NOT_REPRODUCED = "not reproduced"
REPRODUCED = "reproduced"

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
        hands = {}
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
            if (f["kind"] == "sync") != (r["backend"] == "sync"):
                out.append(where + ": a sync family's rows are sync, an async family's are not")
            if r["library"] == "hand":
                if r.get("lambdas") is not None or sorted(r["variants"]) != sorted(ROLES):
                    out.append(where + ": a hand-written twin has no lambdas and runs in both variants")
                if r["backend"] in hands:
                    out.append(where + ": two hand-written twins of one task type")
                hands[r["backend"]] = r["id"]
            elif r.get("lambdas") not in LAMBDAS or r["variants"] != [r["library"]]:
                out.append(where + ": a library row has capturing or static lambdas and runs in its library's variant")
        for r in f["rows"]:
            if isinstance(r, dict) and r.get("library") in ("nope", "cfe") and r.get("backend") not in hands:
                out.append("{} {}: no hand-written twin of its task type".format(f["id"], r.get("id")))
    return out


def expected_ids(cfg, role):
    """The ids the role's variant registers, in catalogue order. On CoreCLR every row is built (the CFE ValueTask rows'
    define, H2H_CFE_VALUETASK, holds for the net8.0 asset the host loads)."""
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


def load_average():
    try:
        return [round(x, 2) for x in os.getloadavg()]
    except OSError:
        return None


def run(args):
    if args.passes < 1:
        raise GateError("--passes must be at least 1")
    cfg = load_catalogue()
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
        # One invocation per variant: the host takes its catalogue from the first --case (IsolatedCommand.cs), and the
        # two variants' ids differ. Each case still runs in processes of its own.
        try:
            durations["isolated"] = round(sum(R.run_process(
                host + ["isolated", "--case", "{}={}".format(role, variants[role]),
                        "--out", os.path.join(out, "isolated-{}.json".format(role)),
                        "--artifacts", os.path.join(out, "bdn-" + role)] + quick,
                log, timeout=R.ISOLATED_TIMEOUT_S * 2, env=timing_env) for role in ROLES), 1)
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


def read_isolated(run_dir, env, verify):
    """{role: rows by id}, warnings. Isolated mode is published when it finished; when it failed the page says so."""
    state = env["modes"]["isolated"]
    if state == "skipped":
        return None, ["isolated mode was skipped: the tables have mixed mode only"]
    if state == "failed":
        return None, ["isolated mode failed ({}): the tables have mixed mode only".format(
            env.get("isolated_error") or "see run.log")]
    if state != "done":
        raise GateError("isolated mode did not finish ({})".format(state))
    out = {}
    for role in ROLES:
        name = "isolated-{}.json".format(role)
        data = R.read_result(run_dir, name, "isolated")
        rows = {}
        for k, row in enumerate(data["rows"]):
            where = R.where_row(name, k, row)
            R.check_row(row, ISOLATED_ROW, where)
            if row["role"] != role or row["variant"] != verify[role]["variant"]:
                raise GateError("{}: ran {} as {}, but this file is the {} variant's ({})".format(
                    where, row["variant"], row["role"], role, verify[role]["variant"]))
            if row["id"] in rows:
                raise GateError("{}: {} appears twice".format(where, row["id"]))
            rows[row["id"]] = row
        wanted = [r["id"] for r in verify[role]["rows"]]
        if sorted(rows) != sorted(wanted):
            raise GateError("{}: ran {}, but the {} variant's catalogue is {}".format(name, sorted(rows), role, sorted(wanted)))
        out[role] = rows
    return out, []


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
        if "UniTask" in by_name and not by_name["UniTask"]["informational_version"].startswith(env["unitask"]["version"]):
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
    for role, data in (isolated_files or {}).items():
        if not (isinstance(data.get("runtime"), dict) and data["runtime"].get("tiered_pgo") == "default"):
            out.append("isolated-{}.json ran with tiered_pgo {}: the timing modes run the default".format(
                role, json.dumps((data.get("runtime") or {}).get("tiered_pgo"))))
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
    if orders:
        stats["orders_ns"] = orders
        lo, hi = min(orders.values()), max(orders.values())
        if hi > lo * (1 + ORDER_SPLIT):
            stats["mark"] = "orders"
    if median > WIDE * minimum:
        stats["mark"] = "wide"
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


def ratio(a, b):
    """a's time over b's, with its status: marked, within spread or published."""
    if a is None or b is None:
        return None
    r = a["median_ns"] / b["median_ns"]
    if a["mark"] or b["mark"]:
        status = MARKED
    elif abs(r - 1) <= max(a["spread"], b["spread"]):
        status = WITHIN
    else:
        status = PUBLISHED
    return {"ratio": r, "status": status}


def versus(nope, cfe, twins):
    """NOPE's time over CFE's (two processes), controlled by the twins both processes ran: {control: (nope, cfe)}."""
    out = ratio(nope, cfe)
    if out is None:
        return None
    out["twins"] = {}
    for h, (tn, tc) in twins.items():
        t = ratio(tc, tn)
        out["twins"][h] = {"ratio": t["ratio"], "status": t["status"]}
    statuses = [t["status"] for t in out["twins"].values()]
    if out["status"] == MARKED:
        return out
    if MARKED in statuses:
        # A marked twin is too unsteady to say whether the processes agree: the comparison is marked with it.
        out["status"], out["marked_by"] = MARKED, "twin"
    elif PUBLISHED in statuses:
        out["status"] = DISAGREE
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
    isolated, warnings = read_isolated(run_dir, env, verify)
    isolated_files = ({role: R.read_result(run_dir, "isolated-{}.json".format(role), "isolated") for role in ROLES}
                      if isolated else None)

    problems = (inspect_problems(cfg, env, inspect) + catalogue_problems(cfg, verify)
                + runtime_problems(verify, mixed, isolated_files) + checksum_problems(cfg, verify, mixed))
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
            row["alloc_stable"] = all(verify_rows[role][r["id"]]["alloc_bytes"] == verify_rows[role][r["id"]]["alloc_bytes_again"]
                                      for role in r["variants"])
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
        families.append({"id": f["id"], "title": f["title"], "flow": f["flow"], "rows": rows, "comparisons": comps})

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
                    "asset": CFE_ASSET[env["framework"]]},
            "unitask": env["unitask"]["version"],
            "passes": env["passes"],
            "mixed_settings": {k: mixed[0].get(k) for k in ("warmup_ms", "pause_ms", "rounds", "round_ms")},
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


def fmt_ratio(entry, published_only=True):
    """A ratio as the page shows it: the number when published, else its status (marked rows say why)."""
    if entry is None:
        return "–"
    if entry["status"] == PUBLISHED or not published_only:
        return "{:.2f}×".format(entry["ratio"])
    if entry["status"] == WITHIN:
        return "{} ({:.2f}×)".format(WITHIN, entry["ratio"])
    if entry["status"] == DISAGREE:
        twins = ", ".join("{:.2f}×".format(t["ratio"]) for t in entry["twins"].values())
        return "{}: twins {}".format(DISAGREE, twins)
    return MARKED + (" (twin)" if entry.get("marked_by") == "twin" else "")


def fmt_stats(s):
    if s is None:
        return "–"
    text = "{} (min {}, ±{:.0%})".format(fmt_ns(s["median_ns"]), fmt_ns(s["min_ns"]), s["spread"])
    if not s["mark"]:
        return text
    orders = s.get("orders_ns") or {}
    detail = "; catalogue order {}, reversed {}".format(fmt_ns(orders["catalogue"]), fmt_ns(orders["reversed"])) \
        if len(orders) == 2 else ""
    return text + " **{}**{}".format(s["mark"], detail)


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
    return "local run"


def markdown(tables, reproduction=None, heading="##"):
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
    rep = reproduction or {}

    def repro(key):
        status = rep.get(key)
        return "" if status is None else " ({})".format(status)

    lines += ["{}# NOPE's time over CFE's".format(heading), "",
              "| Family | NOPE row | CFE row | Shared-process mixed | Isolated (BenchmarkDotNet) |",
              "|---|---|---|---|---|"]
    labels = {r["id"]: r["label"] for f in tables["families"] for r in f["rows"]}
    for f in tables["families"]:
        for c in f["comparisons"]:
            cells = []
            for mode in TIMED:
                cells.append(fmt_ratio(c.get(mode)) + repro("{}|{}|{}".format(mode, c["nope"], c["cfe"])))
            lines.append("| {} | {} | {} | {} | {} |".format(f["id"], labels[c["nope"]], labels[c["cfe"]], *cells))
    lines.append("")
    for f in tables["families"]:
        lines += ["{}# {}: {}".format(heading, f["id"], f["title"]), "", f["flow"][0].upper() + f["flow"][1:] + ".", "",
                  "| Row | Process | B/op | Mixed ns/op | × hand | Isolated ns/op | × hand |",
                  "|---|---|---|---|---|---|---|"]
        for r in f["rows"]:
            for role in r["variants"]:
                vh = r.get("vs_hand") or {}
                cells = [r["label"], role, fmt_bytes(r["alloc_b_op"][role]) + ("" if r["alloc_stable"] else " (unstable)"),
                         fmt_stats(r["mixed"][role]),
                         fmt_ratio(vh.get("mixed")) + repro("mixed|{}".format(r["id"])) if vh else "the floor",
                         fmt_stats(r["isolated"][role]) if r["isolated"] else "–",
                         fmt_ratio(vh.get("isolated")) + repro("isolated|{}".format(r["id"])) if vh else "the floor"]
                lines.append("| " + " | ".join(cells) + " |")
        lines.append("")
    cal = tables["calibration"]
    lines += ["Calibration (the harness's xorshift loop, no library code, in every mixed process): {} ns per step in "
              "the nope processes, {} ns in the cfe processes.".format(
        fmt_ns(cal["nope"]["median_ns"]), fmt_ns(cal["cfe"]["median_ns"])), ""]
    return "\n".join(lines)


# ---------------------------------------------------------------------------------------------------- compare

def published_ratios(tables):
    """{key: ratio} of every ratio the run publishes."""
    out = {}
    for f in tables["families"]:
        for r in f["rows"]:
            for mode, entry in (r.get("vs_hand") or {}).items():
                if entry and entry["status"] == PUBLISHED:
                    out["{}|{}".format(mode, r["id"])] = entry["ratio"]
        for c in f["comparisons"]:
            for mode in TIMED:
                entry = c.get(mode)
                if entry and entry["status"] == PUBLISHED:
                    out["{}|{}|{}".format(mode, c["nope"], c["cfe"])] = entry["ratio"]
    return out


def same_experiment(a, b):
    """GateError unless the two runs measured the same framework and the same commit (NOPE, the scenarios, the pins)."""
    if a["framework"] != b["framework"]:
        raise GateError("the two runs measured {} and {}".format(a["framework"], b["framework"]))
    commits = [measured_commit(t) for t in (a, b)]
    if commits[0] != commits[1]:
        raise GateError("the two runs measured different commits ({} and {}): a reproduction repeats one experiment; "
                        "dispatch both on one commit".format(commits[0][:12], commits[1][:12]))


def reproduction(a, b):
    """{key: reproduced | not reproduced} for every ratio run a publishes, judged by run b."""
    if a.get("problems") or b.get("problems"):
        raise GateError("a run with problems cannot be compared")
    same_experiment(a, b)
    pa, pb = published_ratios(a), published_ratios(b)
    out = {}
    for key, ra in pa.items():
        rb = pb.get(key)
        out[key] = REPRODUCED if rb is not None and abs(rb / ra - 1) <= REPRODUCE else NOT_REPRODUCED
    return out


def compare(args):
    a, b = load(args.a), load(args.b)
    rep = reproduction(a, b)
    lines = ["{} of {} published ratios reproduce within {:.0%}".format(
        sum(1 for v in rep.values() if v == REPRODUCED), len(rep), REPRODUCE)]
    cpus = [t["environment"]["machine"]["cpu"] for t in (a, b)]
    if cpus[0] != cpus[1]:
        lines.append("  (the runs ran on different CPUs, {} and {}: publish refuses the pair)".format(*cpus))
    lines += ["  {}: {}".format(k, v) for k, v in sorted(rep.items()) if v != REPRODUCED]
    print("\n".join(lines))
    if args.out:
        with open(args.out, "w", encoding="utf-8") as fh:
            dump(rep, fh)
    return 0


# ---------------------------------------------------------------------------------------------------- report

def report(args):
    cfg = load_catalogue()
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

def data_runs(data_dir=DATA):
    """{framework: (run1, run2)} of the committed tables."""
    out = {}
    for fw in FRAMEWORKS:
        paths = [os.path.join(data_dir, "coreclr-{}-run{}.json".format(fw, k)) for k in (1, 2)]
        present = [os.path.exists(p) for p in paths]
        if any(present) and not all(present):
            raise GateError("docs/benchmarks/head-to-head: CoreCLR {} needs both runs (run1 and run2)".format(fw))
        if all(present):
            out[fw] = tuple(load(p) for p in paths)
    return out


def check_publishable(a, b, cfg):
    for t in (a, b):
        if t.get("problems"):
            raise GateError("a run with problems is not published: " + "; ".join(t["problems"]))
        if t["environment"].get("event") != "workflow_dispatch" or not (t["environment"].get("github") or {}).get("run_id"):
            raise GateError("the page publishes runs of the CI workflow (benchmark-head-to-head.yml) dispatched on a "
                            "branch, which measure the branch's commit: not local runs, not a pull request's merge commit")
        if t["environment"]["cfe"]["version"] != cfg["cfe"]["version"]:
            raise GateError("a run measured CFE {}, but catalogue.json pins {}".format(
                t["environment"]["cfe"]["version"], cfg["cfe"]["version"]))
    if (a["environment"]["github"]["run_id"], a["environment"]["github"].get("run_attempt")) == \
            (b["environment"]["github"]["run_id"], b["environment"]["github"].get("run_attempt")):
        raise GateError("the reproduction must be another run than the publication")
    same_experiment(a, b)
    cpus = [t["environment"]["machine"]["cpu"] for t in (a, b)]
    if cpus[0] != cpus[1]:
        # The hosted runners differ (EPYC 7763, 9V45 and 9V74 were seen on one day): a ratio that moves between two
        # CPU models measures the hardware, not the noise the reproduction is there to catch.
        raise GateError("the two runs ran on different CPUs ({} and {}): publish two runs of one CPU model, dispatching "
                        "again until a framework has them".format(*cpus))


def better_for_cfe(runs):
    """Where CFE is as good as NOPE or better, as measured: one table row per comparison that has such a cell. Time:
    a ratio published in CFE's favour, or within the spread; B/op: CFE allocates no more than NOPE."""
    lines = []
    for fw, (a, b) in sorted(runs.items()):
        rep = reproduction(a, b)
        labels = {r["id"]: r["label"] for f in a["families"] for r in f["rows"]}
        alloc = {r["id"]: r["alloc_b_op"] for f in a["families"] for r in f["rows"]}
        for f in a["families"]:
            for c in f["comparisons"]:
                cells = []
                for mode in TIMED:
                    e = c.get(mode)
                    key = "{}|{}|{}".format(mode, c["nope"], c["cfe"])
                    if e and e["status"] == PUBLISHED and e["ratio"] > 1:
                        cells.append("CFE faster: NOPE takes {:.2f}× CFE's time ({})".format(
                            e["ratio"], rep.get(key, NOT_REPRODUCED)))
                    elif e and e["status"] == WITHIN:
                        cells.append("as fast ({:.2f}×, within the spread)".format(e["ratio"]))
                    else:
                        cells.append("–")
                n, cb = alloc[c["nope"]]["nope"], alloc[c["cfe"]]["cfe"]
                cells.append(("as little: {} each" if cb == n else "less: CFE {}, NOPE {}").format(
                    *((fmt_bytes(cb),) if cb == n else (fmt_bytes(cb), fmt_bytes(n)))) if cb <= n else "–")
                if any(cell != "–" for cell in cells):
                    lines.append("| {} | {} | {} against {} | {} |".format(
                        fw, f["id"], labels[c["cfe"]], labels[c["nope"]], " | ".join(cells)))
    if not lines:
        return []
    return ["| Runtime | Family | Rows | Mixed time | Isolated time | B/op |", "|---|---|---|---|---|---|"] + lines


def probe_table(runs):
    fw = sorted(runs)[0]
    a = runs[fw][0]
    lines = ["| Probe | Continuation resumes after | Code | Off the main thread | Process |", "|---|---|---|---|---|"]
    for p in a["probes"]:
        lines.append("| {} | {} | {} | {} of {} | {} |".format(p["id"], p["source"], p["code"], p["off_main"], p["trials"],
                                                               p["role"]))
    return lines


def header(runs, cfg):
    cfe = cfg["cfe"]
    first = runs[sorted(runs)[0]][0]["environment"]
    lines = [
        "# NOPE and CSharpFunctionalExtensions, head to head",
        "",
        "<!-- Generated by dotnet/benchmarks/HeadToHead/tools/headtohead.py page from the tables in head-to-head/. "
        "Do not edit by hand. -->",
        "",
        "First publication with 1.7.0. Measured by the head-to-head suite of #86 "
        "([dotnet/benchmarks/HeadToHead](../../dotnet/benchmarks/HeadToHead/README.md)).",
        "",
        "- NOPE: the sources ({}) of commit {} (package version {}), which also holds the suite.".format(
            first["nope_source"], ", ".join(sorted({measured_commit(runs[fw][0])[:12] for fw in runs})),
            first["nope_version"]),
        "- CSharpFunctionalExtensions (CFE) {} by {}, {} license, <{}>; the {} asset of the NuGet package "
        "(content hash `{}`).".format(cfe["version"], cfe["author"], cfe["license"], cfe["url"],
                                      first["cfe"]["asset"], cfe["content_hash"]),
        "- UniTask {} (NOPE's async rows and the hand-written UniTask twins).".format(first["unitask"]),
        "- Runtimes in this edition: CoreCLR {}. The Unity 6 players (Mono, IL2CPP) and Unity 7 (7000.0.0a23, an alpha; "
        "CoreCLR and IL2CPP) are later phases of #86 and are not measured here.".format(
            ", ".join("{} ({})".format(fw, runs[fw][0]["environment"]["runtime"]["description"]) for fw in sorted(runs))),
        "- Machines: {}.".format("; ".join(
            "{}: {} {}, {} cores, {}, {}".format(fw, runs[fw][0]["environment"]["machine"]["cpu"],
                                                 runs[fw][0]["environment"]["runtime"]["arch"],
                                                 runs[fw][0]["environment"]["machine"]["cores"],
                                                 runs[fw][0]["environment"]["runtime"]["os"],
                                                 runs[fw][0]["environment"]["machine"]["host"]) for fw in sorted(runs))),
        "- Runs: {}.".format("; ".join("{}: {} published on {}, {} as the reproduction".format(
            fw, run_link(runs[fw][0]), runs[fw][0]["environment"]["date"], run_link(runs[fw][1])) for fw in sorted(runs))),
        "- Desktop CoreCLR only: nothing here is a claim about Android, iOS or WebGL.",
        "",
    ]
    return lines


RULES = """## How to read the tables

- Every number is a time per operation (one purchase or one lookup; a call runs 1024) or bytes per operation.
- **Shared-process mixed** mode runs every row of one library in one process: two scenario orders, the two libraries
  alternating which goes first, {passes} pass(es), so {procs} processes per library. A row's time is the median of its
  processes' medians; "min" is the smallest time any process saw; "±" is the spread, the larger of the distance from
  the median to the minimum and half the range of the processes' medians, relative to the median. The NOPE/CFE
  comparisons use this mode.
- **Isolated** mode is BenchmarkDotNet, one process per row (three launches, the median of their medians; "min" is
  BenchmarkDotNet's smallest iteration): each combinator sees one call site, the JIT's best case.
- **B/op** is exact: allocated bytes over 64 calls, counted twice, dynamic PGO off (as in the regression suite).
- A row is **marked** (no ratio) when its median is more than 1.25 times its minimum ("wide") or, in mixed mode, when
  its two scenario orders' medians differ by more than 25% ("orders"). A marked mixed row also shows the median of
  each scenario order: a row that a process runs late can take longer than the same row run early.
- **× hand** is a row's time over the hand-written twin of the same task type in the same process. A ratio is shown
  only when it differs from 1 by more than the larger spread of its two rows; else it reads "within spread".
- **NOPE's time over CFE's** compares two processes. Both run the same hand-written twins, and the ratio is shown only
  when those twins (of the two task types compared) agree within their spread. Else it reads "not comparable
  (processes disagree)" with the twins' ratio, or "marked (twin)" when a twin is marked itself. Below 1 NOPE is
  faster, above 1 CFE is faster. Async rows compare each library on the task type it is built for: NOPE on UniTask,
  CFE on Task and on ValueTask.
- Each published ratio was measured in two CI runs on the same CPU model: "(reproduced)" when the second run's ratio
  is within 10% of the first's, "(not reproduced)" otherwise. The tables show the first run.
"""


def page_text(runs, cfg, not_measured):
    if not runs:
        raise GateError("docs/benchmarks/head-to-head has no tables yet (publish RUN1 RUN2)")
    first = runs[sorted(runs)[0]][0]["environment"]
    lines = header(runs, cfg)
    lines.append(RULES.format(passes=first["passes"], procs=4 * first["passes"]))
    lines += ["## Where CFE is as good or better", "",
              "As measured, every comparison with at least one such cell; a dash means NOPE did better there, or the "
              "ratio is not published (the tables below say why).", ""]
    lines += better_for_cfe(runs) or ["Nowhere in these runs."]
    lines += ["", "Not measured by this suite:", "", not_measured.strip(), ""]
    lines += ["## Thread affinity", "",
              "Where the code after an awaited step resumes, when the step completes on a thread-pool thread and the "
              "caller ran on a single-threaded main-thread context (as in Unity). 20 trials each; measured once, on "
              "CoreCLR {}. The hand-written rows show what the task type does by itself; where a library's row differs "
              "from the hand-written row of its task type, the library made the difference.".format(sorted(runs)[0]), ""]
    lines += probe_table(runs) + [""]
    for fw in sorted(runs):
        a, b = runs[fw]
        lines.append(markdown(a, reproduction(a, b)))
    lines += ["## Data", "",
              "The tables of each run (`head-to-head/coreclr-<framework>-run1.json`, the reproduction `run2`) and every "
              "process's time (`head-to-head/samples.csv`).", ""]
    return "\n".join(lines).rstrip() + "\n"


def samples_csv(runs):
    buf = io.StringIO()
    w = csv.writer(buf, lineterminator="\n")
    w.writerow(["framework", "run", "github_run", "mode", "process", "row", "sample", "time_ns"])
    for fw in sorted(runs):
        for k, t in enumerate(runs[fw], 1):
            run_id = (t["environment"].get("github") or {}).get("run_id") or ""
            for f in t["families"]:
                for r in f["rows"]:
                    for mode in TIMED:
                        for role, s in (r[mode] or {}).items():
                            for j, v in enumerate(s["samples_ns"], 1):
                                w.writerow([fw, k, run_id, mode, role, r["id"], j, repr(v)])
    return buf.getvalue()


def read_not_measured(path=NOT_MEASURED):
    with open(path, encoding="utf-8") as fh:
        return fh.read()


def page(args, data_dir=DATA, page_path=PAGE):
    cfg = load_catalogue()
    runs = data_runs(data_dir)
    for fw, (a, b) in runs.items():
        check_publishable(a, b, cfg)
    want = {page_path: page_text(runs, cfg, read_not_measured()),
            os.path.join(data_dir, SAMPLES_CSV): samples_csv(runs)}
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
    for path, text in want.items():
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8", newline="\n") as fh:
            fh.write(text)
        print("wrote " + os.path.relpath(path, REPO))
    return 0


def publish(args, data_dir=DATA, page_path=PAGE):
    cfg = load_catalogue()
    a, b = load(args.run1), load(args.run2)
    check_publishable(a, b, cfg)
    os.makedirs(data_dir, exist_ok=True)
    for k, t in ((1, a), (2, b)):
        with open(os.path.join(data_dir, "coreclr-{}-run{}.json".format(a["framework"], k)), "w", encoding="utf-8",
                  newline="\n") as fh:
            dump(t, fh)
    return page(argparse.Namespace(check=False), data_dir, page_path)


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


def cfe_latest(args):
    cfg = load_catalogue()
    url = "https://api.nuget.org/v3-flatcontainer/{}/index.json".format(cfg["cfe"]["package"].lower())
    with urllib.request.urlopen(url, timeout=30) as r:
        versions = json.load(r)["versions"]
    stable = [v for v in versions if "-" not in v]
    newest = max(stable, key=lambda v: tuple(int(x) for x in v.split(".")))
    pinned = cfg["cfe"]["version"]
    print("CFE on NuGet: {}; pinned: {}{}".format(
        newest, pinned, "" if newest == pinned else " (update Directory.Packages.props, restore, then cfe-pin)"))
    return 0 if newest == pinned else 1


# ---------------------------------------------------------------------------------------------------- main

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
    pg = sub.add_parser("page")
    pg.add_argument("--check", action="store_true")
    sub.add_parser("cfe-latest")
    sub.add_parser("cfe-pin")
    args = p.parse_args(argv)
    try:
        return {"run": run, "report": report, "compare": compare, "publish": publish, "page": page,
                "cfe-latest": cfe_latest, "cfe-pin": cfe_pin}[args.command](args)
    except GateError as e:
        print("::error title=Head-to-head::" + str(e).splitlines()[0])
        print(str(e), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
