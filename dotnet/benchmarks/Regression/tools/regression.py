#!/usr/bin/env python3
"""The regression benchmark suite of #97 on CoreCLR: the baseline's sources, the runs in their documented orders, the gates.

  regression.py fetch-baseline
      Extracts the package sources of the release that baseline.json names (git archive of the tag; the tag is fetched
      first when the checkout lacks it, as a shallow CI checkout does) into Variants/Baseline/obj/source.
  regression.py scope --base HEAD^1 [--event pull_request] [--github-output FILE]
      Whether a pull request touches what the suite measures. Other runs always measure.
  regression.py run --framework net8.0 --out DIR [--passes 2] [--aa] [--quick] [--no-build] [--skip-mixed] [--skip-isolated]
      Builds the host and runs every process (verify, mixed, isolated) in the fixed, documented order. --aa gives the
      candidate's role to the baseline as well (an A/A run, for the noise floor).
  regression.py report DIR [--summary FILE] [--tables DIR]
      Applies the gates to a run. Exit 1 when a blocking gate fails: a checksum mismatch, any byte in a zero-allocation
      scenario, an allocation increase without a recorded reason, or a malformed baseline.json. Timing is advisory.
  regression.py check-baseline
      Validates baseline.json alone.
  regression.py noise TABLE.json... [--identical] [--write results/noise-floor.json]
      The noise floor from the tables of A/A runs (or, with --identical, of runs whose variants compiled the same
      sources): how far the time statistics stray from 1.00 when nothing changed.

The documented orders (docs/design/07-benchmark-methodology.md, B-4). Mixed mode, per pass:
    for scenario order in (catalogue, reversed):
        for variant order in (baseline-first, candidate-first):
            the first variant's process, then the second's
Every process runs one variant only. A cell's time is the median over the passes of the process's median. For each
scenario and scenario order, the candidate/baseline ratio is the geometric mean over the two variant orders; the gate
statistic is the worse (larger) of the two scenario orders. Isolated mode is BenchmarkDotNet, one process per scenario
and variant (three processes each, the median of their medians), the variants alternating which goes first from one
scenario to the next.

Standard library only.
"""
import argparse
import glob
import json
import math
import os
import platform
import re
import shutil
import statistics
import subprocess
import sys
import tarfile
import time

TOOLS = os.path.dirname(os.path.abspath(__file__))
SUITE = os.path.dirname(TOOLS)
DOTNET = os.path.dirname(os.path.dirname(SUITE))
REPO = os.path.dirname(DOTNET)
HOST_PROJECT = os.path.join(SUITE, "Host", "NOPE.Regression.csproj")
BASELINE_JSON = os.path.join(SUITE, "baseline.json")
NOISE_JSON = os.path.join(SUITE, "results", "noise-floor.json")
SOURCE_DIR = os.path.join(SUITE, "Variants", "Baseline", "obj", "source")
RUNTIME_PATH = "Packages/Unity-NOPE/Runtime"

SCENARIO_ORDERS = ("catalogue", "reversed")
VARIANT_ORDERS = ("baseline-first", "candidate-first")
ROLES = ("baseline", "candidate")

# The CoreCLR time gate (07-benchmark-methodology.md, 7.3): slower by more than 5% and by more than 0.5 ns per pipeline.
# Advisory until the runner's measured noise floor is below it.
TIME_RATIO = 1.05
TIME_DELTA_NS = 0.5
WORST_CASE_CEILING = 0.15
PLAYER_CEILING = 0.10
PLAYERS = ("mono", "il2cpp-release", "il2cpp-master", "unity7-coreclr")

MEASURED = re.compile(
    r"^(Packages/Unity-NOPE/Runtime/"
    r"|dotnet/benchmarks/Regression/"
    r"|Assets/Tests/TestKit/AllocAssert\.cs$"
    r"|dotnet/(Directory\.Build\.props|Directory\.Packages\.props|global\.json|NuGet\.config)$"
    r"|\.github/workflows/benchmark-regression\.yml$)")


class GateError(Exception):
    pass


# ---------------------------------------------------------------------------------------------------- git and the baseline

def git(*args, cwd=REPO, binary=False):
    out = subprocess.run(["git", "-C", cwd] + list(args), capture_output=True, check=True).stdout
    return out if binary else out.decode("utf-8").strip()


def load_baseline(path=BASELINE_JSON):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def fetch_baseline(args):
    tag = load_baseline()["release"]
    ref = "refs/tags/" + tag
    try:
        git("rev-parse", "-q", "--verify", ref + "^{commit}")
    except subprocess.CalledProcessError:
        print("fetching " + tag)
        subprocess.run(["git", "-C", REPO, "fetch", "--no-tags", "--depth=1", "origin", "+{0}:{0}".format(ref)], check=True)
    commit = git("rev-parse", ref + "^{commit}")
    if os.path.isdir(SOURCE_DIR):
        shutil.rmtree(SOURCE_DIR)
    os.makedirs(SOURCE_DIR)
    archive = subprocess.Popen(["git", "-C", REPO, "archive", "--format=tar", ref, "--", RUNTIME_PATH], stdout=subprocess.PIPE)
    with tarfile.open(fileobj=archive.stdout, mode="r|") as tar:
        if hasattr(tarfile, "data_filter"):
            tar.extractall(SOURCE_DIR, filter="data")
        else:  # Python < 3.12: git archive of our own tag
            tar.extractall(SOURCE_DIR)  # noqa: S202
    if archive.wait() != 0:
        raise GateError("git archive {} failed".format(tag))
    count = len(glob.glob(os.path.join(SOURCE_DIR, RUNTIME_PATH, "**", "*.cs"), recursive=True))
    if count == 0:
        raise GateError("{} has no C# file under {}".format(tag, RUNTIME_PATH))
    with open(os.path.join(SOURCE_DIR, "SOURCE"), "w", encoding="utf-8") as fh:
        fh.write("{} ({})\n".format(tag, commit[:12]))
    # dotnet format skips generated code: the released sources are not reformatted by today's rules.
    with open(os.path.join(SOURCE_DIR, ".editorconfig"), "w", encoding="utf-8") as fh:
        fh.write("root = true\n\n[*.cs]\ngenerated_code = true\n")
    print("baseline: {} ({}), {} C# files in {}".format(tag, commit[:12], count, os.path.relpath(SOURCE_DIR, REPO)))
    newer = newer_releases(tag)
    if newer:
        print("::warning title=Benchmark baseline::baseline.json names {} but {} exists; the baseline is the last release"
              .format(tag, newer[-1]))
    return 0


def version_key(tag):
    m = re.match(r"^v(\d+)\.(\d+)\.(\d+)$", tag)
    return tuple(int(x) for x in m.groups()) if m else None


def newer_releases(tag):
    """Release tags on origin above `tag` (git ls-remote: no history needed). Empty when origin cannot be asked."""
    try:
        out = git("ls-remote", "--tags", "origin", "v*")
    except subprocess.CalledProcessError:
        return []
    mine = version_key(tag)
    tags = {line.split("refs/tags/")[1].replace("^{}", "") for line in out.splitlines() if "refs/tags/" in line}
    return sorted((t for t in tags if version_key(t) and version_key(t) > mine), key=version_key)


# ---------------------------------------------------------------------------------------------------- scope

def needs_run(paths):
    return any(MEASURED.match(p) for p in paths)


def scope(args):
    if args.event != "pull_request":
        run, why = True, "a {} run always measures".format(args.event)
    else:
        out = subprocess.run(["git", "-C", REPO, "-c", "core.quotePath=false", "diff", "--name-only", "--no-renames", "-z",
                              args.base, "HEAD", "--"], capture_output=True, check=True).stdout.decode("utf-8")
        files = [p for p in out.split("\0") if p]
        print("\n".join(files))
        run = needs_run(files)
        why = ("the change touches the runtime, the benchmark sources or this workflow" if run
               else "the change touches no runtime, benchmark or workflow file of this suite")
    print("run={} ({})".format(str(run).lower(), why))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("run={}\nwhy={}\n".format(str(run).lower(), why))
    return 0


# ---------------------------------------------------------------------------------------------------- run

def machine():
    cpu = platform.processor() or platform.machine()
    try:
        with open("/proc/cpuinfo", encoding="utf-8") as fh:
            for line in fh:
                if line.startswith("model name"):
                    cpu = line.split(":", 1)[1].strip()
                    break
    except OSError:
        if sys.platform == "darwin":
            try:
                cpu = subprocess.run(["sysctl", "-n", "machdep.cpu.brand_string"], capture_output=True, text=True,
                                     check=True).stdout.strip()
            except (OSError, subprocess.CalledProcessError):
                pass
    runner = os.environ.get("RUNNER_NAME")
    image = os.environ.get("ImageOS")
    return {
        "cpu": cpu,
        "cores": os.cpu_count(),
        "os": platform.platform(),
        "host": ("GitHub-hosted {} {}".format(image, os.environ.get("ImageVersion", "")).strip() if image
                 else "local" if not runner else runner),
        "ci": os.environ.get("CI") == "true",
    }


def run_process(cmd, log):
    start = time.time()
    print("$ " + " ".join(cmd), flush=True)
    with open(log, "a", encoding="utf-8") as fh:
        fh.write("$ " + " ".join(cmd) + "\n")
        fh.flush()
        result = subprocess.run(cmd, stdout=fh, stderr=subprocess.STDOUT, cwd=DOTNET)
    if result.returncode != 0:
        with open(log, encoding="utf-8") as fh:
            tail = fh.read()[-4000:]
        raise GateError("{} exited with {}:\n{}".format(" ".join(cmd[:4]), result.returncode, tail))
    return time.time() - start


def mixed_plan(passes):
    """The mixed-mode processes in the documented order: (pass, scenario order, variant order, role)."""
    for p in range(1, passes + 1):
        for order in SCENARIO_ORDERS:
            for vorder in VARIANT_ORDERS:
                for role in (ROLES if vorder == "baseline-first" else tuple(reversed(ROLES))):
                    yield p, order, vorder, role


def run(args):
    if args.passes < 1:
        raise GateError("--passes must be at least 1")
    out = os.path.abspath(args.out)
    os.makedirs(out, exist_ok=True)
    for old in glob.glob(os.path.join(out, "*.json")):
        os.remove(old)
    log = os.path.join(out, "run.log")
    open(log, "w", encoding="utf-8").close()
    env = {
        "schema": 1,
        "framework": args.framework,
        "aa": args.aa,
        "passes": 0 if args.skip_mixed else args.passes,
        "quick": args.quick,
        "machine": machine(),
        "candidate_commit": git("rev-parse", "HEAD"),
        "candidate_describe": git("log", "-1", "--format=%h %s"),
        # A pull request's run measures the merge commit; its head is the commit the PR shows.
        "candidate_head": os.environ.get("REGRESSION_HEAD_SHA") or None,
        "candidate_changes": git("status", "--porcelain", "--", RUNTIME_PATH, os.path.relpath(SUITE, REPO)) != "",
        "release": load_baseline()["release"],
        "durations_s": {},
        "github": {k: os.environ.get(v) for k, v in (("repository", "GITHUB_REPOSITORY"), ("run_id", "GITHUB_RUN_ID"),
                                                       ("run_attempt", "GITHUB_RUN_ATTEMPT"), ("sha", "GITHUB_SHA"),
                                                       ("ref", "GITHUB_REF"))},
    }

    def save_environment():
        with open(os.path.join(out, "environment.json"), "w", encoding="utf-8") as fh:
            json.dump(env, fh, indent=2)
            fh.write("\n")

    save_environment()
    durations = env["durations_s"]
    if not args.no_build:
        durations["build"] = round(run_process(["dotnet", "build", HOST_PROJECT, "-c", "Release", "-f", args.framework,
                                                "--nologo", "-v", "q"], log), 1)
    dll = os.path.join(SUITE, "Host", "bin", "Release", args.framework, "NOPE.Regression.dll")
    host = ["dotnet", dll]
    variants = {"baseline": "Baseline", "candidate": "Baseline" if args.aa else "Candidate"}
    quick = ["--quick"] if args.quick else []

    t = 0.0
    for role in ROLES:
        t += run_process(host + ["verify", "--variant", variants[role], "--role", role,
                                 "--out", os.path.join(out, "verify-{}.json".format(role))], log)
    durations["verify"] = round(t, 1)
    save_environment()

    if not args.skip_mixed:
        t = 0.0
        for p, order, vorder, role in mixed_plan(args.passes):
            name = "mixed-{}-{}-p{}-{}.json".format(order, vorder, p, role)
            t += run_process(host + ["mixed", "--variant", variants[role], "--role", role, "--order", order,
                                     "--variant-order", vorder, "--pass", str(p),
                                     "--out", os.path.join(out, name)] + quick, log)
        durations["mixed"] = round(t, 1)
        save_environment()

    if not args.skip_isolated:
        durations["isolated"] = round(run_process(
            host + ["isolated", "--case", "baseline=" + variants["baseline"], "--case", "candidate=" + variants["candidate"],
                    "--out", os.path.join(out, "isolated.json"), "--artifacts", os.path.join(out, "bdn")]
            + (["--scenarios", args.scenarios] if args.scenarios else []) + quick, log), 1)
        save_environment()

    print("durations (s): " + ", ".join("{} {:.0f}".format(k, v) for k, v in durations.items()))
    return 0


# ---------------------------------------------------------------------------------------------------- baseline.json

def validate_baseline(cfg, catalogue):
    """Problems of baseline.json; any problem blocks. catalogue: {id: row of a verify file}."""
    problems = []

    def need(entry, where, key, test, what):
        if key not in entry:
            problems.append("{}: '{}' is missing".format(where, key))
            return False
        if not test(entry[key]):
            problems.append("{}: '{}' must be {}".format(where, key, what))
            return False
        return True

    def text(v):
        return isinstance(v, str) and v.strip() != ""

    def number(v):
        return isinstance(v, (int, float)) and not isinstance(v, bool)

    unknown = set(cfg) - {"release", "allocation_increases", "declared"}
    if unknown:
        problems.append("baseline.json: unknown keys " + ", ".join(sorted(unknown)))
    release = cfg.get("release")
    if not (isinstance(release, str) and version_key(release)):
        problems.append("baseline.json: 'release' must be a release tag such as v1.6.0")

    for i, e in enumerate(cfg.get("allocation_increases", [])):
        where = "allocation_increases[{}]".format(i)
        allowed = {"scenario", "against", "bytes_per_op", "reason", "issue", "framework"}
        if set(e) - allowed:
            problems.append("{}: unknown keys {}".format(where, ", ".join(sorted(set(e) - allowed))))
        if need(e, where, "scenario", lambda v: v in catalogue, "a scenario of the catalogue"):
            if catalogue[e["scenario"]].get("zero_allocation"):
                problems.append("{}: {} is a zero-allocation scenario; nothing lets it allocate".format(where, e["scenario"]))
        need(e, where, "against", lambda v: v == release, "the release of baseline.json ({}): a record is against the "
             "last release and goes when the release changes".format(release))
        need(e, where, "bytes_per_op", lambda v: number(v) and v >= 0, "a number of bytes per operation")
        need(e, where, "reason", text, "the reason, in words")
        need(e, where, "issue", lambda v: isinstance(v, int) and v > 0, "the issue number")
        if "framework" in e and e["framework"] not in ("net8.0", "net9.0"):
            problems.append("{}: 'framework' must be net8.0 or net9.0".format(where))

    for i, e in enumerate(cfg.get("declared", [])):
        where = "declared[{}]".format(i)
        kind = e.get("kind")
        common = {"kind", "scenario", "against", "issue", "players"}
        if kind == "worst-case":
            allowed = common | {"bound", "player_bound", "work", "targets"}
        elif kind == "cross-runtime-trade":
            allowed = common | {"statement"}
        else:
            problems.append("{}: 'kind' must be worst-case or cross-runtime-trade".format(where))
            continue
        if set(e) - allowed:
            problems.append("{}: unknown keys {}".format(where, ", ".join(sorted(set(e) - allowed))))
        need(e, where, "scenario", lambda v: v in catalogue and catalogue[v].get("kind") != "exceptional",
             "a timed scenario of the catalogue")
        need(e, where, "against", lambda v: v == release, "the release of baseline.json ({})".format(release))
        need(e, where, "issue", lambda v: isinstance(v, int) and v > 0, "the issue number")
        players = e.get("players", {})
        if not isinstance(players, dict) or set(players) - set(PLAYERS):
            problems.append("{}: 'players' maps {} to {{\"ratio\", \"table\"}}".format(where, ", ".join(PLAYERS)))
            players = {}
        for name, p in players.items():
            if not (isinstance(p, dict) and number(p.get("ratio")) and p["ratio"] > 0 and text(p.get("table"))):
                problems.append("{}: players.{} needs 'ratio' (candidate/baseline time) and 'table' (the raw table)"
                                .format(where, name))
        if kind == "worst-case":
            need(e, where, "bound", lambda v: number(v) and 0 < v <= WORST_CASE_CEILING,
                 "the slowdown it may have on CoreCLR, at most {:.2f}".format(WORST_CASE_CEILING))
            if "player_bound" in e and not (number(e["player_bound"]) and 0 < e["player_bound"] <= PLAYER_CEILING):
                problems.append("{}: 'player_bound' must be at most {:.2f}".format(where, PLAYER_CEILING))
            need(e, where, "work", text, "what the extra work is, in words")
            need(e, where, "targets", lambda v: isinstance(v, list) and v and all(t in catalogue and t != e.get("scenario")
                                                                                 for t in v),
                 "the scenarios the change is for (other scenarios of the catalogue)")
        else:
            need(e, where, "statement", text, "the trade, in words")
            for name in ("mono", "il2cpp-release"):
                p = players.get(name)
                if not p:
                    problems.append("{}: a cross-runtime trade needs players.{}".format(where, name))
                elif number(p.get("ratio")) and p["ratio"] >= 1.0:
                    problems.append("{}: players.{}.ratio is {}: the scenario must be faster there (below 1.00)"
                                    .format(where, name, p["ratio"]))
    return problems


def check_baseline(args):
    cfg = load_baseline()
    catalogue = None
    for path in glob.glob(os.path.join(args.run, "verify-candidate.json")) if args.run else []:
        catalogue = {r["id"]: r for r in load(path)["rows"]}
    if catalogue is None:
        # Without a run, check everything but the scenario names: pass a catalogue that accepts any id.
        catalogue = AnyScenario()
    problems = validate_baseline(cfg, catalogue)
    for p in problems:
        print("::error title=baseline.json::" + p)
    print("baseline.json: {} ({} problem(s))".format(cfg.get("release"), len(problems)))
    return 1 if problems else 0


class AnyScenario(dict):
    def __contains__(self, key):
        return isinstance(key, str)

    def __getitem__(self, key):
        return {"zero_allocation": False, "kind": "sync"}


# ---------------------------------------------------------------------------------------------------- statistics

def gmean(values):
    values = [v for v in values if v is not None]
    if not values or any(v <= 0 for v in values):
        return None
    return math.exp(sum(math.log(v) for v in values) / len(values))


def b4(cells):
    """The B-4 statistic of one scenario.

    cells: {(scenario_order, variant_order, role): time_ns}, each the median over the passes of a process's median.
    Returns per scenario order: the geometric means over the variant orders of the candidate/baseline ratio and of each
    role's time; and the gate statistic, the worse (larger) of the two scenario orders' ratios.
    """
    per_order = {}
    for order in SCENARIO_ORDERS:
        ratios, base, cand = [], [], []
        for vorder in VARIANT_ORDERS:
            b = cells.get((order, vorder, "baseline"))
            c = cells.get((order, vorder, "candidate"))
            if b and c:
                ratios.append(c / b)
                base.append(b)
                cand.append(c)
        if len(ratios) == len(VARIANT_ORDERS):
            per_order[order] = {"ratio": gmean(ratios), "baseline_ns": gmean(base), "candidate_ns": gmean(cand)}
    if len(per_order) != len(SCENARIO_ORDERS):
        return None
    worse = max(SCENARIO_ORDERS, key=lambda o: per_order[o]["ratio"])
    w = per_order[worse]
    return {
        "orders": per_order,
        "statistic": w["ratio"],
        "worse_order": worse,
        "baseline_ns": w["baseline_ns"],
        "candidate_ns": w["candidate_ns"],
        "delta_ns": w["candidate_ns"] - w["baseline_ns"],
    }


def many_call_sites(sid):
    """M1.int, M2.class: the many-call-site scenarios of B-4 rule 2, which the mixed statistic gates. In isolated mode
    one process runs their 16 pipelines with no documented warm-up order, so the JIT profile they share is whichever
    pipeline BenchmarkDotNet's pilot reached first: on the hosted runners single M2.class processes of the same code
    took 20 to 89 ns. Their isolated ratio is reported, never marked."""
    return sid.startswith("M")


def slower(ratio, delta_ns):
    return ratio is not None and ratio > TIME_RATIO and delta_ns > TIME_DELTA_NS


# ---------------------------------------------------------------------------------------------------- report

def load(path):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def analyse(run_dir, cfg):
    """Everything the report shows, as one JSON-able dict (also the table that #86 and the README reuse)."""
    env = load(os.path.join(run_dir, "environment.json"))
    verify = {role: load(os.path.join(run_dir, "verify-{}.json".format(role))) for role in ROLES}
    mixed = [load(p) for p in sorted(glob.glob(os.path.join(run_dir, "mixed-*.json")))]
    isolated_path = os.path.join(run_dir, "isolated.json")
    isolated = load(isolated_path) if os.path.exists(isolated_path) else None

    rows = {role: {r["id"]: r for r in verify[role]["rows"]} for role in ROLES}
    catalogue = rows["candidate"]
    blocking, notes = [], []
    if list(rows["baseline"]) != list(rows["candidate"]):
        blocking.append("the variants have different catalogues: {} vs {}".format(list(rows["baseline"]), list(catalogue)))

    problems = validate_baseline(cfg, catalogue)
    blocking += ["baseline.json: " + p for p in problems]
    if verify["baseline"]["source"].split(" ")[0] != cfg.get("release"):
        blocking.append("the baseline was built from '{}', but baseline.json names {}: run fetch-baseline again"
                        .format(verify["baseline"]["source"], cfg.get("release")))
    if env["aa"] and verify["candidate"]["variant"] != verify["baseline"]["variant"]:
        blocking.append("an A/A run must give both roles the same variant")

    framework = env["framework"]
    records = [r for r in cfg.get("allocation_increases", []) if r.get("framework", framework) == framework]

    # Mixed: per (scenario order, variant order, role, scenario), the median over the passes of each process's median.
    # Not the minimum: a process now and then lands in a rarer JIT state (dynamic PGO profiled another call site
    # first) that runs up to 2x faster, and the minimum would compare one role's rare process with the other's usual
    # one (README, "Modes"). Load on the machine only adds time; the median of an odd number of passes drops one
    # disturbed or rare process per cell.
    samples = {}
    mixed_checksums = {}
    for m in mixed:
        for r in m["rows"]:
            key = (m["order"], m["variant_order"], m["role"])
            samples.setdefault(r["id"], {}).setdefault(key, []).append(r["median_ns"])
            mixed_checksums.setdefault(r["id"], set()).add(r["checksum"])
    cells = {sid: {key: statistics.median(v) for key, v in per.items()} for sid, per in samples.items()}

    iso = {}
    if isolated:
        for r in isolated["rows"]:
            iso.setdefault(r["id"], {})[r["role"]] = r

    scenarios = []
    for sid, cand in catalogue.items():
        base = rows["baseline"].get(sid)
        if base is None:
            continue
        s = {"id": sid, "name": cand["name"], "kind": cand["kind"], "ops": cand["ops"],
             "zero_allocation": cand["zero_allocation"]}

        # Checksums: every process of every mode must agree with the baseline's verify run.
        sums = {base["checksum"], cand["checksum"]} | mixed_checksums.get(sid, set())
        ok = len(sums) == 1 and base["checksum_stable"] and cand["checksum_stable"]
        s["checksum"] = {"baseline": base["checksum"], "candidate": cand["checksum"], "ok": ok}
        if not ok:
            blocking.append("{}: checksum mismatch (baseline {}, candidate {}, all values seen {}{})".format(
                sid, base["checksum"], cand["checksum"], sorted(sums),
                "" if base["checksum_stable"] and cand["checksum_stable"] else "; a variant returned two values"))

        # Allocation: exact bytes of 64 calls, measured twice per variant.
        b_bytes = max(base["alloc_bytes"], base["alloc_bytes_again"])
        c_bytes = max(cand["alloc_bytes"], cand["alloc_bytes_again"])
        calls = cand["alloc_calls"] * cand["ops"]
        b_op, c_op = b_bytes / calls, c_bytes / calls
        alloc = {"baseline_b_op": round(b_op, 3), "candidate_b_op": round(c_op, 3),
                 "stable": base["alloc_bytes"] == base["alloc_bytes_again"] and cand["alloc_bytes"] == cand["alloc_bytes_again"]}
        if cand["zero_allocation"]:
            if c_bytes > 0:
                alloc["verdict"] = "fail"
                blocking.append("{}: zero-allocation scenario allocates {:.3f} B/op ({} B in {} calls)".format(
                    sid, c_op, c_bytes, cand["alloc_calls"]))
            elif b_bytes > 0:
                alloc["verdict"] = "fail"
                blocking.append("{}: marked zero-allocation, but the baseline allocates {:.3f} B/op: the catalogue is "
                                "wrong on {}".format(sid, b_op, framework))
            else:
                alloc["verdict"] = "ok"
        elif c_bytes > b_bytes:
            record = next((r for r in records if r["scenario"] == sid), None)
            if record and c_op <= record["bytes_per_op"] + 1e-9:
                alloc["verdict"] = "recorded"
                alloc["reason"] = "{} (#{})".format(record["reason"], record["issue"])
            else:
                alloc["verdict"] = "fail"
                blocking.append("{}: allocates {:.3f} B/op, {:.3f} more than {} ({:.3f}){}".format(
                    sid, c_op, c_op - b_op, cfg.get("release"), b_op,
                    "; the record allows {}".format(record["bytes_per_op"]) if record
                    else "; record the reason in baseline.json (allocation_increases)"))
        else:
            alloc["verdict"] = "less" if c_bytes < b_bytes else "ok"
        if not alloc["stable"]:
            notes.append("{}: the two allocation measurements of a variant differ; the larger counts".format(sid))
        s["allocation"] = alloc

        if sid in cells:
            stat = b4(cells[sid])
            if stat:
                stat["slower"] = slower(stat["statistic"], stat["delta_ns"])
                s["mixed"] = stat
        if sid in iso and set(iso[sid]) == set(ROLES):
            b, c = iso[sid]["baseline"], iso[sid]["candidate"]
            if "median_ns" in b and "median_ns" in c:
                ratio = c["median_ns"] / b["median_ns"]
                delta = c["median_ns"] - b["median_ns"]
                disjoint = c["ci_lower_ns"] > b["ci_upper_ns"]
                s["isolated"] = {"baseline_ns": b["median_ns"], "candidate_ns": c["median_ns"], "ratio": ratio,
                                 "delta_ns": delta, "ci_disjoint": disjoint,
                                 "slower": slower(ratio, delta) and disjoint and not many_call_sites(sid),
                                 "gated_by": "mixed" if many_call_sites(sid) else "isolated",
                                 "baseline_launches_ns": b.get("launch_medians_ns"),
                                 "candidate_launches_ns": c.get("launch_medians_ns"),
                                 "baseline_alloc_b_op": b.get("alloc_b_op"), "candidate_alloc_b_op": c.get("alloc_b_op")}
        scenarios.append(s)

    calibration = b4(cells[MIXED_CALIBRATION]) if MIXED_CALIBRATION in cells else None
    if calibration and any(abs(math.log(o["ratio"])) > math.log(TIME_RATIO) for o in calibration["orders"].values()):
        # B-5: the loop runs no library code, so the roles' processes differ only by what else ran on the machine.
        notes.append("the calibration loop differs by more than {:.0%} between the roles' processes ({}): the machine "
                     "was disturbed and the time table is not to be trusted".format(
                         TIME_RATIO - 1, ", ".join("{} {:.3f}".format(k, o["ratio"])
                                                    for k, o in calibration["orders"].items())))
    # A malformed baseline.json already blocks; its declarations are not evaluated.
    declared = ([] if problems else
                [evaluate_declared(e, {s["id"]: s for s in scenarios}) for e in cfg.get("declared", [])])
    return {
        "schema": 1,
        "suite": "NOPE regression benchmarks (#97), CoreCLR",
        "environment": environment(env, verify, isolated),
        "aa": env["aa"],
        "release": cfg.get("release"),
        "thresholds": {"ratio": TIME_RATIO, "delta_ns": TIME_DELTA_NS, "timing": "advisory"},
        "scenarios": scenarios,
        "calibration": calibration,
        "declared": declared,
        "blocking": blocking,
        "notes": notes,
    }


MIXED_CALIBRATION = "calibration"


def environment(env, verify, isolated):
    rt = verify["candidate"]["runtime"]
    m = env["machine"]
    commit = env["candidate_commit"][:12]
    if env.get("candidate_head"):
        commit += " (merge of head {})".format(env["candidate_head"][:12])
    if env.get("candidate_changes"):
        commit += " with uncommitted changes"
    line = "{} ({}), {} {}, {} ({} cores), {}; candidate {}, {}; baseline {}; {} passes{}{}".format(
        rt["description"], env["framework"], rt["os"].split(":")[0], rt["arch"], m["cpu"], m["cores"], m["host"],
        verify["candidate"]["source"], commit, verify["baseline"]["source"], env["passes"],
        ", A/A (the baseline in both roles)" if env["aa"] else "", ", quick settings (not for numbers)" if env["quick"] else "")
    return {"line": line, "framework": env["framework"], "runtime": rt, "machine": m,
            "candidate_commit": env["candidate_commit"], "candidate_head": env.get("candidate_head"),
            "candidate_changes": env.get("candidate_changes"), "candidate_source": verify["candidate"]["source"],
            "baseline_source": verify["baseline"]["source"], "passes": env["passes"], "quick": env["quick"],
            "bdn_job": isolated.get("bdn_job") if isolated else None, "durations_s": env.get("durations_s"),
            "github": env.get("github")}


def evaluate_declared(e, scenarios):
    """How a declared trade or worst case stands in this run. Advisory, as the timing it is about."""
    s = scenarios.get(e["scenario"], {})
    out = {"kind": e["kind"], "scenario": e["scenario"], "issue": e.get("issue"), "checks": []}
    players = e.get("players", {})
    if e["kind"] == "worst-case":
        bound = e["bound"]
        for mode, key in (("mixed", "statistic"), ("isolated", "ratio")):
            r = s.get(mode, {}).get(key)
            if r is None:
                out["checks"].append((mode, "not measured", None))
                continue
            out["checks"].append((mode, "{:.3f} <= {:.3f}".format(r, 1 + bound), r <= 1 + bound))
            for t in e["targets"]:
                rt = scenarios.get(t, {}).get(mode, {}).get(key)
                if rt is not None:
                    out["checks"].append(("{} target {}".format(mode, t), "faster by {:.1%}, worst case loses {:.1%}"
                                          .format(1 - rt, r - 1), (1 - rt) > (r - 1)))
        limit = 1 + min(e.get("player_bound", PLAYER_CEILING), PLAYER_CEILING)
        for name in PLAYERS:
            p = players.get(name)
            if p:
                out["checks"].append((name, "{:.3f} <= {:.3f} ({})".format(p["ratio"], limit, p["table"]), p["ratio"] <= limit))
            else:
                out["checks"].append((name, "pending: player runs are phase 2 of #97", None))
    else:
        for name in ("mono", "il2cpp-release"):
            p = players.get(name, {})
            out["checks"].append((name, "{} ({})".format(p.get("ratio"), p.get("table")),
                                  p.get("ratio") is not None and p["ratio"] < 1.0))
        out["checks"].append(("statement", e.get("statement", ""), None))
    return out


def fmt(v, spec="{:.2f}"):
    return "—" if v is None else spec.format(v)


def markdown(a, noise=None):
    lines = []
    w = lines.append
    title = "Benchmark regression, CoreCLR {}".format(a["environment"]["framework"]) + (" — A/A run" if a["aa"] else "")
    w("## " + title)
    w("")
    w("`" + a["environment"]["line"] + "`")
    w("")
    if a["blocking"]:
        w("### Blocking gates: **failed**")
        w("")
        for b in a["blocking"]:
            w("- " + b)
    else:
        w("### Blocking gates: passed")
        w("")
        w("Checksums agree in every scenario and every process; no zero-allocation scenario allocates; no other scenario "
          "allocates more than {} without a recorded reason.".format(a["release"]))
    w("")
    for n in a["notes"]:
        w("- note: " + n)

    w("### Checksums and allocation (exact, B/op)")
    w("")
    w("| Scenario | | Checksum | Zero-alloc | {} B/op | Candidate B/op | Verdict |".format(a["release"]))
    w("|---|---|---|:---:|---:|---:|---|")
    for s in a["scenarios"]:
        al = s["allocation"]
        w("| {} | {} | {} | {} | {} | {} | {} |".format(
            s["id"], s["name"], ("ok " + str(s["checksum"]["candidate"])) if s["checksum"]["ok"] else "**mismatch**",
            "yes" if s["zero_allocation"] else "", fmt(al["baseline_b_op"], "{:g}"), fmt(al["candidate_b_op"], "{:g}"),
            {"ok": "ok", "less": "less", "recorded": "recorded: " + al.get("reason", ""), "fail": "**fail**"}[al["verdict"]]))
    w("")

    w("### Time (advisory)")
    w("")
    floor = ""
    if noise:
        floor = " The noise floor (results/noise-floor.json, {}): mixed statistic {}; isolated ratio {}.".format(
            noise.get("measured", "?"), noise.get("mixed", "?"), noise.get("isolated", "?"))
    w("Candidate/baseline time per pipeline; above 1.00 the candidate is slower. A row is marked when it is slower by more "
      "than {:.0%} and more than {} ns (isolated: also outside both 99.9% confidence intervals). Timing does not block: "
      "shared runners are noisier than the threshold.{}".format(TIME_RATIO - 1, TIME_DELTA_NS, floor))
    w("")
    w("Mixed call sites (B-4): each ratio is the geometric mean over the two variant orders; the statistic is the worse "
      "of the two scenario orders.")
    w("")
    w("| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Δ ns | Isolated: baseline ns | candidate ns | ratio | Δ ns |")
    w("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    exceptional = []
    for s in a["scenarios"]:
        if s["kind"] == "exceptional":
            exceptional.append(s)
            continue
        m, i = s.get("mixed"), s.get("isolated")
        w("| {} | {} | {} | {} | {} | {} | {} | {} | {} | {} | {} |".format(
            s["id"],
            fmt(m and m["baseline_ns"]), fmt(m and m["candidate_ns"]),
            fmt(m and m["orders"]["catalogue"]["ratio"], "{:.3f}"), fmt(m and m["orders"]["reversed"]["ratio"], "{:.3f}"),
            (("**{:.3f}**" if m["slower"] else "{:.3f}").format(m["statistic"])) if m else "—",
            fmt(m and m["delta_ns"], "{:+.2f}"),
            fmt(i and i["baseline_ns"]), fmt(i and i["candidate_ns"]),
            (("**{:.3f}**" if i["slower"] else "{:.3f}").format(i["ratio"])) if i else "—",
            fmt(i and i["delta_ns"], "{:+.2f}")))
    c = a.get("calibration")
    if c:
        w("| calibration (no library code) | {} | {} | {} | {} | {} | {} | | | | |".format(
            fmt(c["baseline_ns"]), fmt(c["candidate_ns"]), fmt(c["orders"]["catalogue"]["ratio"], "{:.3f}"),
            fmt(c["orders"]["reversed"]["ratio"], "{:.3f}"), fmt(c["statistic"], "{:.3f}"), fmt(c["delta_ns"], "{:+.2f}")))
    w("")
    if exceptional:
        w("Reported separately (the exception's cost swamps the library's; isolated mode only, not in the mixed runs):")
        w("")
        w("| Scenario | | Baseline ns | Candidate ns | Ratio |")
        w("|---|---|---:|---:|---:|")
        for s in exceptional:
            i = s.get("isolated")
            w("| {} | {} | {} | {} | {} |".format(s["id"], s["name"], fmt(i and i["baseline_ns"], "{:.0f}"),
                                                 fmt(i and i["candidate_ns"], "{:.0f}"), fmt(i and i["ratio"], "{:.3f}")))
        w("")
    marked = [s["id"] for s in a["scenarios"] if s.get("mixed", {}).get("slower") or s.get("isolated", {}).get("slower")]
    w("Marked slower: " + (", ".join(marked) if marked else "none") + ". The many-call-site scenarios (M1.int, "
      "M2.class) are judged by the mixed statistic only (B-4 rule 2); their isolated ratio is shown, never marked.")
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


def report(args):
    cfg = load_baseline()
    missing = [n for n in ("environment.json", "verify-baseline.json", "verify-candidate.json")
               if not os.path.exists(os.path.join(args.run, n))]
    if missing:
        raise GateError("the run in {} did not get far enough to be judged: no {} (see its run.log)".format(
            args.run, ", ".join(missing)))
    a = analyse(args.run, cfg)
    noise = load(NOISE_JSON).get(a["environment"]["framework"]) if os.path.exists(NOISE_JSON) else None
    text = markdown(a, noise)
    print(text)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as fh:
            fh.write(text)
    if args.tables:
        os.makedirs(args.tables, exist_ok=True)
        stem = "regression-{}{}".format(a["environment"]["framework"], "-aa" if a["aa"] else "")
        with open(os.path.join(args.tables, stem + ".json"), "w", encoding="utf-8") as fh:
            json.dump(a, fh, indent=1)
            fh.write("\n")
        with open(os.path.join(args.tables, stem + ".md"), "w", encoding="utf-8") as fh:
            fh.write(text)
    for b in a["blocking"]:
        print("::error title=Benchmark regression gate::" + b)
    return 1 if a["blocking"] else 0


# ---------------------------------------------------------------------------------------------------- noise floor

def noise_floor(tables):
    """The noise floor of a runner from the tables (report --tables) of runs whose two roles ran the same code.

    Per framework: how far the time statistics stray from 1.00 when nothing changed, over every timed scenario of
    every run. The mixed figure is the B-4 statistic itself (the worse scenario order), so it is what the gate
    would compare with 1.05.
    """
    out = {}
    for t in tables:
        fw = t["environment"]["framework"]
        f = out.setdefault(fw, {"runs": [], "mixed": [], "isolated": [], "isolated_m": [], "marked": set()})
        f["runs"].append({"commit": t["environment"]["candidate_commit"][:12], "aa": t["aa"],
                          "runner": t["environment"]["machine"]["host"], "cpu": t["environment"]["machine"]["cpu"],
                          "github_run": (t["environment"].get("github") or {}).get("run_id"),
                          "github_attempt": (t["environment"].get("github") or {}).get("run_attempt")})
        for s in t["scenarios"]:
            if s["kind"] == "exceptional":
                continue
            if s.get("mixed"):
                f["mixed"].append((s["mixed"]["statistic"], s["id"]))
                if s["mixed"]["slower"]:
                    f["marked"].add(s["id"])
            if s.get("isolated"):
                # The many-call-site scenarios' isolated ratio is not judged (many_call_sites); kept apart here.
                f["isolated_m" if many_call_sites(s["id"]) else "isolated"].append((s["isolated"]["ratio"], s["id"]))
                if s["isolated"]["slower"]:
                    f["marked"].add(s["id"])
    result = {}
    for fw, f in sorted(out.items()):
        entry = {"runs": f["runs"], "marked_slower": sorted(f["marked"])}
        if f["isolated_m"]:
            values = sorted(v for v, _ in f["isolated_m"])
            entry["isolated_many_call_sites_range"] = [round(values[0], 4), round(values[-1], 4)]
        for mode in ("mixed", "isolated"):
            values = sorted(f[mode])
            if not values:
                continue
            devs = sorted(abs(v - 1) for v, _ in values)
            p90 = devs[min(len(devs) - 1, int(math.ceil(0.9 * len(devs))) - 1)]
            entry[mode + "_range"] = [round(values[0][0], 4), round(values[-1][0], 4)]
            entry[mode + "_p90_deviation"] = round(p90, 4)
            entry[mode] = "{:.3f} to {:.3f} (largest {}), 90% of rows within ±{:.1%}".format(
                values[0][0], values[-1][0], values[-1][1], p90)
        entry["measured"] = "{} run(s) of the same code in both roles on {} ({})".format(
            len(f["runs"]), ", ".join(sorted({r["runner"] for r in f["runs"]})),
            ", ".join(sorted({r["cpu"] for r in f["runs"]})))
        result[fw] = entry
    return result


def noise(args):
    tables = [load(p) for p in args.tables]
    for p, t in zip(args.tables, tables):
        if not (t["aa"] or args.identical):
            raise GateError("{} is not an A/A run; pass --identical if its two variants compiled the same sources".format(p))
    result = noise_floor(tables)
    for fw, e in result.items():
        print("{}: {}; mixed {}; isolated {}; marked slower: {}".format(fw, e["measured"], e.get("mixed"), e.get("isolated"),
                                                                      ", ".join(e["marked_slower"]) or "none"))
    if args.write:
        with open(args.write, "w", encoding="utf-8") as fh:
            json.dump(result, fh, indent=1)
            fh.write("\n")
    return 0


# ---------------------------------------------------------------------------------------------------- main

def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="command", required=True)
    sub.add_parser("fetch-baseline")
    s = sub.add_parser("scope")
    s.add_argument("--base", required=True)
    s.add_argument("--event", default="pull_request")
    s.add_argument("--github-output")
    r = sub.add_parser("run")
    r.add_argument("--framework", required=True, choices=("net8.0", "net9.0"))
    r.add_argument("--out", required=True)
    r.add_argument("--passes", type=int, default=3)
    r.add_argument("--aa", action="store_true", help="the baseline in both roles (A/A, the noise floor)")
    r.add_argument("--quick", action="store_true", help="short settings for trying the pipeline; not for numbers")
    r.add_argument("--no-build", action="store_true")
    r.add_argument("--skip-mixed", action="store_true")
    r.add_argument("--skip-isolated", action="store_true")
    r.add_argument("--scenarios", help="isolated mode only: comma-separated scenario ids")
    g = sub.add_parser("report")
    g.add_argument("run")
    g.add_argument("--summary")
    g.add_argument("--tables")
    c = sub.add_parser("check-baseline")
    c.add_argument("--run")
    n = sub.add_parser("noise")
    n.add_argument("tables", nargs="+", help="regression-<framework>[-aa].json of report --tables")
    n.add_argument("--identical", action="store_true", help="also accept runs whose two variants compiled the same sources")
    n.add_argument("--write", help="results/noise-floor.json")
    args = p.parse_args(argv)
    try:
        return {"fetch-baseline": fetch_baseline, "scope": scope, "run": run, "report": report,
                "check-baseline": check_baseline, "noise": noise}[args.command](args)
    except GateError as e:
        print("::error title=Benchmark regression::" + str(e).splitlines()[0])
        print(str(e), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
