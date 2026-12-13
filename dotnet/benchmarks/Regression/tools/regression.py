#!/usr/bin/env python3
"""The regression benchmark suite of #97 on CoreCLR: the baseline's sources, the runs in their documented orders, the gates.

  regression.py fetch-baseline
      Extracts the package sources of the release that baseline.json names into Variants/Baseline/obj/source (git
      archive of the tag's commit). The tag must resolve to the commit baseline.json pins; it is fetched first when
      the checkout lacks it, as a shallow CI checkout does.
  regression.py scope --base HEAD^1 [--event pull_request] [--github-output FILE]
      Whether a pull request touches what the suite measures or how it builds. Other runs always measure.
  regression.py run --framework net8.0 --out DIR [--passes 3] [--aa] [--quick] [--no-build] [--skip-mixed] [--skip-isolated]
      Builds the host and runs every process (verify, mixed, isolated) in the fixed, documented order. --aa gives the
      candidate's role to the baseline as well (an A/A run, for the noise floor). A failure in verify or mixed mode
      fails the run; a failure in isolated mode, which feeds no blocking gate, is recorded and reported as a warning.
  regression.py report DIR [--summary FILE] [--tables DIR]
      Applies the gates to a run. Exit 1 when a blocking gate fails: a checksum mismatch, any byte in a zero-allocation
      scenario, an allocation above a recorded ceiling, or above the release without a recorded reason, a catalogue
      that differs from baseline.json's, a malformed baseline.json, or a run that cannot be judged (a result file
      missing or malformed, a mode that did not finish, a pull request's run that is not a real measurement).
      Timing is advisory.
  regression.py check-baseline
      Validates baseline.json alone. The job runs it when it measures; whether the committed file is valid depends on
      the release it names, so the self-tests, which every pull request runs, do not judge it (#182).

A zero-allocation mark (baseline.json's zero_allocation) is true, false or the frameworks where it holds; the gates
judge it on the run's framework. A scenario of API newer than the release has "since": "vX.Y.Z": run defines
NOPE_SINCE_X_Y_Z for the Candidate variant only, runs the scenario apart (a verify process of its own, no mixed
process: since_scenarios), and the report judges it in the candidate alone (#182).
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

Every input of the gates is checked before it is used: a file that is missing, is not JSON, holds NaN or Infinity,
repeats a key, or has a value of the wrong kind (a byte count below 0, a time that is not a positive number) stops
the report with a GateError, never a traceback or a pass. Standard library only.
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
FRAMEWORKS = ("net8.0", "net9.0")
KINDS = ("sync", "async", "exceptional")
MODES = ("verify", "mixed", "isolated")
MODE_STATES = ("pending", "done", "failed", "skipped")
MIXED_CALIBRATION = "calibration"
# The verify process of the scenarios that only the candidate runs (`since`, #182; since_scenarios).
VERIFY_SINCE = "verify-candidate-since.json"
# Verify mode measures with dynamic PGO off (#182; README, "Modes"). With it on, a scenario's exact bytes depend on
# which scenarios ran before it in the process: X1 (MapSafe, every call throws) read 568 B/op after S5 (MapSafe, no
# throw) and 400 without it on net9.0, 640 and 424 on net8.0; with DOTNET_TieredPGO=0 it reads 568 either way, and
# every other scenario reads the bytes it reads with PGO on. The timing modes run the default configuration.
PGO_VARIABLES = ("DOTNET_TieredPGO", "COMPlus_TieredPGO")
VERIFY_PGO = "0"
BASELINE_LISTS = ("allocation_ceilings", "allocation_increases", "declared")

# The CoreCLR time gate (07-benchmark-methodology.md, 7.3): slower by more than 5% and by more than 0.5 ns per pipeline.
# Advisory until the runner's measured noise floor is below it.
TIME_RATIO = 1.05
TIME_DELTA_NS = 0.5
WORST_CASE_CEILING = 0.15
PLAYER_CEILING = 0.10
PLAYERS = ("mono", "il2cpp-release", "il2cpp-master", "unity7-coreclr")

# Seconds one process of the suite may take before the run gives up on it (verify ~5 s, mixed ~13 s, isolated ~4 min).
PROCESS_TIMEOUT_S = 600
ISOLATED_TIMEOUT_S = 900

# What a pull request must touch for the job to measure: what is measured (the runtime, this folder with its lock
# files and Variant.targets, AllocAssert.cs, the workflow) and what MSBuild, NuGet and the SDK read on the way up from
# the suite's projects and from dotnet/, where the build runs (the root, dotnet/ and dotnet/benchmarks/).
MEASURED = re.compile(
    r"^(Packages/Unity-NOPE/Runtime/"
    r"|dotnet/benchmarks/Regression/"
    r"|Assets/Tests/TestKit/AllocAssert\.cs$"
    r"|(dotnet/(benchmarks/)?)?(Directory\.(Build|Packages)\.(props|targets|rsp)|(?i:nuget\.config)|global\.json"
    r"|\.editorconfig|[^/]*\.globalconfig)$"
    r"|\.github/workflows/benchmark-regression\.yml$)")


class GateError(Exception):
    pass


# ---------------------------------------------------------------------------------------------------- values and files

def is_int(v):
    return isinstance(v, int) and not isinstance(v, bool)


def is_number(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)


def is_text(v):
    return isinstance(v, str) and v.strip() != ""


def _no_constant(name):
    raise ValueError("{} is not a number (JSON has no NaN or Infinity)".format(name))


def _no_repeated_key(pairs):
    out = {}
    for key, value in pairs:
        if key in out:
            raise ValueError("the key {!r} appears twice in one object".format(key))
        out[key] = value
    return out


def load(path, what=None):
    """A JSON file of the suite. NaN, Infinity and a key that appears twice are errors, not values (GateError)."""
    what = what or os.path.basename(path)
    try:
        with open(path, encoding="utf-8") as fh:
            return json.load(fh, parse_constant=_no_constant, object_pairs_hook=_no_repeated_key)
    except OSError as e:
        raise GateError("{}: cannot be read ({})".format(what, e.strerror or e))
    except ValueError as e:  # not JSON, a constant, a repeated key, not UTF-8
        raise GateError("{}: not valid JSON for the suite ({})".format(what, e))


def dump(data, fh):
    json.dump(data, fh, indent=1, allow_nan=False)
    fh.write("\n")


# ---------------------------------------------------------------------------------------------------- git and the baseline

def git(*args, cwd=REPO, binary=False):
    r = subprocess.run(["git", "-C", cwd] + list(args), capture_output=True)
    if r.returncode != 0:
        raise GateError("git {} failed: {}".format(" ".join(args), r.stderr.decode("utf-8", "replace").strip()))
    return r.stdout if binary else r.stdout.decode("utf-8").strip()


def load_baseline(path=BASELINE_JSON):
    cfg = load(path, "baseline.json")
    require_shape(cfg)
    return cfg


def tag_commit(tag, repo):
    """The commit the tag resolves to in repo, or None when repo does not have the tag."""
    r = subprocess.run(["git", "-C", repo, "rev-parse", "-q", "--verify", "refs/tags/{}^{{commit}}".format(tag)],
                       capture_output=True, text=True)
    return r.stdout.strip() if r.returncode == 0 and r.stdout.strip() else None


def fetch_baseline(args=None, repo=REPO, source_dir=SOURCE_DIR, cfg=None):
    cfg = load_baseline() if cfg is None else cfg
    tag, pinned = cfg.get("release"), cfg.get("commit")
    if not (isinstance(tag, str) and version_key(tag)):
        raise GateError("baseline.json: 'release' must be a release tag such as v1.6.0, not {!r}".format(tag))
    if not (isinstance(pinned, str) and re.fullmatch(r"[0-9a-f]{40}", pinned)):
        raise GateError("baseline.json: 'commit' must be the full commit of {} (40 hex digits), not {!r}".format(tag, pinned))
    commit = tag_commit(tag, repo)
    if commit is None:
        ref = "refs/tags/" + tag
        error = ""
        for attempt in (1, 2):  # once more after a pause: the network of a hosted runner fails now and then
            print("fetching {} (attempt {})".format(tag, attempt), flush=True)
            r = subprocess.run(["git", "-C", repo, "fetch", "--no-tags", "--depth=1", "origin", "+{0}:{0}".format(ref)],
                               capture_output=True, text=True)
            if r.returncode == 0:
                break
            error = (r.stderr or r.stdout).strip()
            if attempt == 1:
                time.sleep(5)
        else:
            raise GateError("cannot fetch the tag {} from origin: {}".format(tag, error))
        commit = tag_commit(tag, repo)
        if commit is None:
            raise GateError("the tag {} does not resolve to a commit, even after fetching it".format(tag))
    if commit != pinned:
        raise GateError("the tag {} resolves to {}, but baseline.json pins {}: a release tag never moves "
                        "(CONTRIBUTING.md), so nothing is measured until that is explained".format(tag, commit, pinned))
    if os.path.isdir(source_dir):
        shutil.rmtree(source_dir)
    os.makedirs(source_dir)
    archive = subprocess.Popen(["git", "-C", repo, "archive", "--format=tar", commit, "--", RUNTIME_PATH],
                               stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    try:
        with tarfile.open(fileobj=archive.stdout, mode="r|") as tar:
            if hasattr(tarfile, "data_filter"):
                tar.extractall(source_dir, filter="data")
            else:  # Python < 3.12: git archive of our own tag
                tar.extractall(source_dir)  # noqa: S202
    except tarfile.TarError as e:
        archive.kill()
        raise GateError("git archive {} ({}) gave no readable archive: {}".format(tag, commit[:12], e))
    if archive.wait() != 0:
        raise GateError("git archive {} failed: {}".format(tag, archive.stderr.read().decode("utf-8", "replace").strip()))
    count = len(glob.glob(os.path.join(source_dir, RUNTIME_PATH, "**", "*.cs"), recursive=True))
    if count == 0:
        raise GateError("{} has no C# file under {}".format(tag, RUNTIME_PATH))
    with open(os.path.join(source_dir, "SOURCE"), "w", encoding="utf-8") as fh:
        fh.write("{} ({})\n".format(tag, commit[:12]))
    # dotnet format skips generated code: the released sources are not reformatted by today's rules.
    with open(os.path.join(source_dir, ".editorconfig"), "w", encoding="utf-8") as fh:
        fh.write("root = true\n\n[*.cs]\ngenerated_code = true\n")
    print("baseline: {} ({}), {} C# files in {}".format(tag, commit[:12], count, os.path.relpath(source_dir, repo)))
    newer = newer_releases(tag, repo)
    if newer:
        print("::warning title=Benchmark baseline::baseline.json names {} but {} exists; move the baseline to the last "
              "release (README, \"When a release ships\")".format(tag, newer[-1]))
    return 0


def version_key(tag):
    m = re.fullmatch(r"v(\d+)\.(\d+)\.(\d+)", tag) if isinstance(tag, str) else None
    return tuple(int(x) for x in m.groups()) if m else None


def since_symbol(tag):
    """The compile symbol of a scenario whose API arrives with the release `tag` (v1.7.0: NOPE_SINCE_1_7_0)."""
    return "NOPE_SINCE_{}_{}_{}".format(*version_key(tag))


def since_symbols(cfg):
    """The NOPE_SINCE_* symbols that the Candidate variant defines: one per `since` of baseline.json's catalogue.
    GateError for a `since` that is not a release tag: run reads the file before anything validates it."""
    tags = set()
    for sid, e in cfg["catalogue"].items():
        if isinstance(e, dict) and "since" in e:
            if not version_key(e["since"]):
                raise GateError("baseline.json: catalogue.{}: 'since' must be the release tag that brings the scenario's "
                                "API, such as v1.7.0, not {}".format(sid, json.dumps(e["since"])))
            tags.add(e["since"])
    return sorted((since_symbol(t) for t in tags), key=lambda s: tuple(int(x) for x in s.split("_")[2:]))


def since_scenarios(cfg):
    """The scenarios that only the candidate runs (baseline.json `since`), in catalogue order. The candidate runs them
    apart (#182): in a verify process of their own, and in no mixed process. In the processes that measure the shared
    scenarios they would run before those are measured (the warm-up sweeps, the rounds) and change what they measure in
    one role only: a seeded CI run with `since` on S5 moved X1's bytes from 640 to 424 B/op in the baseline, which no
    longer ran S5 (it shares MapSafe), and reported an increase that no change had made."""
    return [sid for sid, e in cfg["catalogue"].items() if isinstance(e, dict) and "since" in e]


def is_mark(v):
    """A zero-allocation mark as baseline.json writes it: true (every framework), false (none), or the frameworks where
    it holds, a list of some but not all of FRAMEWORKS, each once, in that order (every one of them is written true)."""
    if isinstance(v, bool):
        return True
    return (isinstance(v, list) and 0 < len(v) < len(FRAMEWORKS) and all(isinstance(f, str) for f in v)
            and v == [f for f in FRAMEWORKS if f in v])


def zero_on(mark, framework):
    """Whether the mark holds on framework: the zero-allocation gate and H are judged per framework (#182)."""
    return mark is True or (isinstance(mark, list) and framework in mark)


def mark_text(mark):
    return json.dumps(mark) if isinstance(mark, list) else str(bool(mark)).lower()


def newer_releases(tag, repo=REPO):
    """Release tags on origin above `tag` (git ls-remote: no history needed). Empty when origin cannot be asked."""
    try:
        out = git("ls-remote", "--tags", "origin", "v*", cwd=repo)
    except GateError:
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
        out = git("-c", "core.quotePath=false", "diff", "--name-only", "--no-renames", "-z", args.base, "HEAD", "--",
                  binary=True).decode("utf-8")
        files = [p for p in out.split("\0") if p]
        print("\n".join(files))
        run = needs_run(files)
        why = ("the change touches the runtime, the benchmark sources, a file that changes how they build, or this "
               "workflow" if run else "the change touches no runtime, benchmark, build or workflow file of this suite")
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


def process_env(pgo=None):
    """The environment of a host process: this one's without the dynamic-PGO switches, then DOTNET_TieredPGO=pgo when
    given (verify mode, VERIFY_PGO); the timing modes run the default."""
    env = {k: v for k, v in os.environ.items() if k not in PGO_VARIABLES}
    if pgo is not None:
        env["DOTNET_TieredPGO"] = pgo
    return env


def run_process(cmd, log, timeout=PROCESS_TIMEOUT_S, env=None):
    start = time.time()
    shown = ("DOTNET_TieredPGO={} ".format(env["DOTNET_TieredPGO"]) if env and "DOTNET_TieredPGO" in env else "") + \
        " ".join(cmd)
    print("$ " + shown, flush=True)
    with open(log, "a", encoding="utf-8") as fh:
        fh.write("$ " + shown + "\n")
        fh.flush()
        try:
            result = subprocess.run(cmd, stdout=fh, stderr=subprocess.STDOUT, cwd=DOTNET, timeout=timeout, env=env)
        except subprocess.TimeoutExpired:
            raise GateError("{} did not finish within {} s (see run.log)".format(" ".join(cmd[:4]), timeout))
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


def mixed_name(p, order, vorder, role):
    return "mixed-{}-{}-p{}-{}.json".format(order, vorder, p, role)


def isolated_failure(error):
    """The line of a failed isolated run that says why (the host's own lines first)."""
    text = str(error)
    own = [line.strip() for line in text.splitlines()
           if line.strip().startswith(("NOPE.Regression isolated:", "NOPE.Regression:"))]
    return (own[-1] if own else text.splitlines()[0])[:300]


def run(args):
    if args.passes < 1:
        raise GateError("--passes must be at least 1")
    cfg = load_baseline()
    out = os.path.abspath(args.out)
    os.makedirs(out, exist_ok=True)
    for old in glob.glob(os.path.join(out, "*.json")):
        os.remove(old)
    log = os.path.join(out, "run.log")
    open(log, "w", encoding="utf-8").close()
    env = {
        "schema": 2,
        "framework": args.framework,
        "aa": args.aa,
        "passes": 0 if args.skip_mixed else args.passes,
        "quick": args.quick,
        # What started the run: the report holds a pull request's run to the full measurement (never A/A, mixed on).
        "event": os.environ.get("GITHUB_EVENT_NAME") or "local",
        "modes": {"verify": "pending", "mixed": "skipped" if args.skip_mixed else "pending",
                  "isolated": "skipped" if args.skip_isolated else "pending"},
        "isolated_scenarios": args.scenarios.split(",") if args.scenarios else None,
        "machine": machine(),
        "candidate_commit": git("rev-parse", "HEAD"),
        "candidate_describe": git("log", "-1", "--format=%h %s"),
        # A pull request's run measures the merge commit; its head is the commit the PR shows.
        "candidate_head": os.environ.get("REGRESSION_HEAD_SHA") or None,
        "candidate_changes": git("status", "--porcelain", "--", RUNTIME_PATH, os.path.relpath(SUITE, REPO)) != "",
        "release": cfg["release"],
        "release_commit": cfg.get("commit"),
        # The scenarios of API newer than the release (baseline.json `since`): the Candidate variant defines their
        # NOPE_SINCE_* symbols, the Baseline variant does not (Variants/Variant.targets).
        "since_defines": since_symbols(cfg),
        # The scenarios the candidate runs apart (since_scenarios); an A/A run has none, since the release lacks them.
        "since_scenarios": [] if args.aa else since_scenarios(cfg),
        "durations_s": {},
        "github": {k: os.environ.get(v) for k, v in (("repository", "GITHUB_REPOSITORY"), ("run_id", "GITHUB_RUN_ID"),
                                                       ("run_attempt", "GITHUB_RUN_ATTEMPT"), ("sha", "GITHUB_SHA"),
                                                       ("ref", "GITHUB_REF"))},
    }

    def save_environment():
        with open(os.path.join(out, "environment.json"), "w", encoding="utf-8") as fh:
            dump(env, fh)

    def phase(mode, work):
        """Runs a mode whose failure fails the run (verify, mixed); environment.json says how far it got."""
        try:
            seconds = work()
        except GateError:
            env["modes"][mode] = "failed"
            save_environment()
            raise
        env["modes"][mode] = "done"
        durations[mode] = round(seconds, 1)
        save_environment()

    save_environment()
    durations = env["durations_s"]
    if not args.no_build:
        since = ["-p:NopeSinceDefines=" + " ".join(env["since_defines"])] if env["since_defines"] else []
        durations["build"] = round(run_process(["dotnet", "build", HOST_PROJECT, "-c", "Release", "-f", args.framework,
                                                "--nologo", "-v", "q"] + since, log), 1)
    dll = os.path.join(SUITE, "Host", "bin", "Release", args.framework, "NOPE.Regression.dll")
    host = ["dotnet", dll]
    variants = {"baseline": "Baseline", "candidate": "Baseline" if args.aa else "Candidate"}
    quick = ["--quick"] if args.quick else []

    apart = env["since_scenarios"]

    def shared(role):
        """The candidate leaves out the scenarios it runs apart; the baseline does not have them."""
        return ["--except", ",".join(apart)] if role == "candidate" and apart else []

    verify_env, timing_env = process_env(VERIFY_PGO), process_env()

    def verify():
        seconds = sum(run_process(host + ["verify", "--variant", variants[role], "--role", role,
                                          "--out", os.path.join(out, "verify-{}.json".format(role))] + shared(role), log,
                                  env=verify_env)
                      for role in ROLES)
        if apart:
            seconds += run_process(host + ["verify", "--variant", variants["candidate"], "--role", "candidate",
                                           "--scenarios", ",".join(apart), "--out", os.path.join(out, VERIFY_SINCE)], log,
                                   env=verify_env)
        return seconds

    def mixed():
        return sum(run_process(host + ["mixed", "--variant", variants[role], "--role", role, "--order", order,
                                       "--variant-order", vorder, "--pass", str(p),
                                       "--out", os.path.join(out, mixed_name(p, order, vorder, role))]
                               + shared(role) + quick, log, env=timing_env)
                   for p, order, vorder, role in mixed_plan(args.passes))

    phase("verify", verify)
    if not args.skip_mixed:
        phase("mixed", mixed)
    if not args.skip_isolated:
        # Isolated mode feeds no blocking gate (timing is advisory), and its 120 BenchmarkDotNet processes are the
        # largest surface for a flake: its failure is recorded and reported as a warning, and the run goes on.
        try:
            durations["isolated"] = round(run_process(
                host + ["isolated", "--case", "baseline=" + variants["baseline"],
                        "--case", "candidate=" + variants["candidate"],
                        "--out", os.path.join(out, "isolated.json"), "--artifacts", os.path.join(out, "bdn")]
                + (["--scenarios", args.scenarios] if args.scenarios else []) + quick, log,
                timeout=ISOLATED_TIMEOUT_S, env=timing_env), 1)
            env["modes"]["isolated"] = "done"
        except GateError as e:
            env["modes"]["isolated"] = "failed"
            env["isolated_error"] = isolated_failure(e)
            print("::warning title=Benchmark regression::isolated mode failed ({}); it feeds no blocking gate, so the "
                  "run goes on and the report says so".format(env["isolated_error"]))
        save_environment()

    print("durations (s): " + ", ".join("{} {:.0f}".format(k, v) for k, v in durations.items()))
    return 0


# ---------------------------------------------------------------------------------------------------- baseline.json

def require_shape(cfg):
    """The structure baseline.json needs before its entries can be read; GateError otherwise."""
    if not isinstance(cfg, dict):
        raise GateError("baseline.json must be a JSON object, not {}".format(type(cfg).__name__))
    if not isinstance(cfg.get("catalogue"), dict):
        raise GateError("baseline.json: 'catalogue' must be an object, the expected scenarios in catalogue order "
                        "(id: kind, ops, zero_allocation, defines)")
    for sid, entry in cfg["catalogue"].items():
        if not isinstance(entry, dict):
            raise GateError("baseline.json: catalogue.{} must be an object".format(sid))
    for key in BASELINE_LISTS:
        value = cfg.get(key, [])
        if not isinstance(value, list) or not all(isinstance(e, dict) for e in value):
            raise GateError("baseline.json: '{}' must be a list of objects".format(key))


def validate_baseline(cfg):
    """Problems of baseline.json's entries; any problem blocks. GateError when its structure is wrong."""
    require_shape(cfg)
    problems = []

    def need(entry, where, key, test, what):
        if key not in entry:
            problems.append("{}: '{}' is missing".format(where, key))
            return False
        if not test(entry[key]):
            problems.append("{}: '{}' must be {}".format(where, key, what))
            return False
        return True

    unknown = set(cfg) - {"release", "commit", "catalogue"} - set(BASELINE_LISTS)
    if unknown:
        problems.append("baseline.json: unknown keys " + ", ".join(sorted(unknown)))
    release = cfg.get("release")
    if not version_key(release):
        problems.append("baseline.json: 'release' must be a release tag such as v1.6.0")
    need(cfg, "baseline.json", "commit", lambda v: isinstance(v, str) and re.fullmatch(r"[0-9a-f]{40}", v) is not None,
         "the full commit of the release tag (40 hex digits); fetch-baseline refuses a tag that resolves elsewhere")

    catalogue = cfg["catalogue"]
    if not catalogue:
        problems.append("baseline.json: 'catalogue' is empty: the suite would measure nothing")
    entry_keys = {"kind", "ops", "zero_allocation", "defines", "since"}
    for sid, e in catalogue.items():
        where = "catalogue.{}".format(sid)
        if not re.fullmatch(r"[A-Z][A-Za-z0-9.]*", sid):
            problems.append("{}: an id is a capital letter followed by letters, digits and dots".format(where))
        if set(e) - entry_keys:
            problems.append("{}: unknown keys {}".format(where, ", ".join(sorted(set(e) - entry_keys))))
        need(e, where, "kind", lambda v: v in KINDS, "sync, async or exceptional")
        need(e, where, "ops", lambda v: is_int(v) and v > 0, "the pipeline executions per call (a positive integer)")
        need(e, where, "zero_allocation", is_mark,
             "true, false, or the frameworks where the scenario is 0 B when it is not 0 B on both (a list of some of {}, "
             "in that order; all of them is true)".format(", ".join(FRAMEWORKS)))
        if "defines" in e and not (isinstance(e["defines"], list) and e["defines"]
                                   and all(isinstance(d, str) and re.fullmatch(r"[A-Z][A-Z0-9_]*", d) for d in e["defines"])):
            problems.append("{}: 'defines' must list the compile symbols the scenario needs, e.g. [\"NOPE_UNITASK\"]"
                            .format(where))
        elif any(d.startswith("NOPE_SINCE_") for d in e.get("defines", [])):
            problems.append("{}: 'defines' lists a NOPE_SINCE_ symbol, which comes from 'since' (and only the Candidate "
                            "variant defines it)".format(where))
        if "since" in e:
            since = e["since"]
            if not version_key(since):
                problems.append("{}: 'since' must be the release tag that brings the scenario's API, such as v1.7.0"
                                .format(where))
            elif version_key(release) and version_key(since) <= version_key(release):
                # The tooling refuses a stale `since` instead of reading it as absent: the release may not have the API
                # (a pull request merged after the cut went into the next release), so the maintainer decides
                # (CONTRIBUTING.md, release step 5).
                problems.append("{}: 'since' is {}, but the baseline is {} already: remove 'since' and the scenario's "
                                "#if {} when {} has its API (the scenario then counts for both variants), or raise 'since' "
                                "to the release that will have it (README, \"When a release ships\")".format(
                                    where, since, release, since_symbol(since), release))

    def frameworks_of(e):
        return [e["framework"]] if e.get("framework") in FRAMEWORKS else list(FRAMEWORKS)

    # Allocation ceilings (gains locked in) and increases (records): one entry per scenario and framework.
    covered = {}
    for key in ("allocation_ceilings", "allocation_increases"):
        increase = key == "allocation_increases"
        for i, e in enumerate(cfg.get(key, [])):
            where = "{}[{}]".format(key, i)
            allowed = {"scenario", "against", "bytes_per_op", "reason", "issue", "framework"}
            if set(e) - allowed:
                problems.append("{}: unknown keys {}".format(where, ", ".join(sorted(set(e) - allowed))))
            if need(e, where, "scenario", lambda v: isinstance(v, str) and v in catalogue,
                    "a scenario of baseline.json's catalogue"):
                scenario = catalogue[e["scenario"]]
                marked = [fw for fw in frameworks_of(e) if zero_on(scenario.get("zero_allocation"), fw)]
                if marked:
                    problems.append("{}: {} is a zero-allocation scenario{}; {}".format(
                        where, e["scenario"],
                        " on {}".format(", ".join(marked)) if isinstance(scenario.get("zero_allocation"), list) else "",
                        "nothing lets it allocate" if increase else "it may allocate nothing already"))
                if increase and "since" in scenario:
                    problems.append("{}: {} runs in the candidate only until {} (since): an increase compares with the "
                                    "release, which lacks it; an allocation ceiling locks its bytes in".format(
                                        where, e["scenario"], scenario["since"]))
            need(e, where, "against", lambda v: v == release, "the release of baseline.json ({}): an entry is against "
                 "the last release and goes when the release changes".format(release))
            need(e, where, "bytes_per_op", lambda v: is_number(v) and v >= 0,
                 "a number of bytes per operation (finite, 0 or more)")
            if increase or "reason" in e:
                need(e, where, "reason", is_text, "the reason, in words")
            need(e, where, "issue", lambda v: is_int(v) and v > 0, "the issue or pull request number")
            if "framework" in e and e["framework"] not in FRAMEWORKS:
                problems.append("{}: 'framework' must be net8.0 or net9.0".format(where))
                continue
            sid = e.get("scenario")
            if not isinstance(sid, str):
                continue
            clash = []
            for fw in ([e["framework"]] if "framework" in e else FRAMEWORKS):
                if (sid, fw) in covered:
                    clash.append("{} ({})".format(covered[(sid, fw)], fw))
                else:
                    covered[(sid, fw)] = where
            if clash:
                problems.append("{}: {} is already covered by {}: one entry per scenario and framework, a ceiling or an "
                                "increase, never both".format(where, sid, ", ".join(clash)))

    declared_keys = set()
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
        if need(e, where, "scenario", lambda v: isinstance(v, str) and v in catalogue
                and catalogue[v].get("kind") != "exceptional", "a timed scenario of the catalogue"):
            if (kind, e["scenario"]) in declared_keys:
                problems.append("{}: a second {} entry for {}: one per kind and scenario".format(where, kind, e["scenario"]))
            declared_keys.add((kind, e["scenario"]))
        # A declaration compares times with the release: a scenario the release cannot run has none.
        for sid in [e.get("scenario")] + (e.get("targets") if isinstance(e.get("targets"), list) else []):
            if isinstance(sid, str) and "since" in catalogue.get(sid, {}):
                problems.append("{}: {} runs in the candidate only until {} (since): nothing to compare its time "
                                "with".format(where, sid, catalogue[sid]["since"]))
        need(e, where, "against", lambda v: v == release, "the release of baseline.json ({})".format(release))
        need(e, where, "issue", lambda v: is_int(v) and v > 0, "the issue number")
        players = e.get("players", {})
        if not isinstance(players, dict) or set(players) - set(PLAYERS):
            problems.append("{}: 'players' maps {} to {{\"ratio\", \"table\"}}".format(where, ", ".join(PLAYERS)))
            players = {}
        for name, p in players.items():
            if not (isinstance(p, dict) and is_number(p.get("ratio")) and p["ratio"] > 0 and is_text(p.get("table"))):
                problems.append("{}: players.{} needs 'ratio' (candidate/baseline time) and 'table' (the raw table)"
                                .format(where, name))
        if kind == "worst-case":
            need(e, where, "bound", lambda v: is_number(v) and 0 < v <= WORST_CASE_CEILING,
                 "the slowdown it may have on CoreCLR, at most {:.2f}".format(WORST_CASE_CEILING))
            if "player_bound" in e and not (is_number(e["player_bound"]) and 0 < e["player_bound"] <= PLAYER_CEILING):
                problems.append("{}: 'player_bound' must be at most {:.2f}".format(where, PLAYER_CEILING))
            need(e, where, "work", is_text, "what the extra work is, in words")
            need(e, where, "targets", lambda v: isinstance(v, list) and v and all(
                isinstance(t, str) and t in catalogue and t != e.get("scenario") for t in v),
                "the scenarios the change is for (other scenarios of the catalogue)")
        else:
            need(e, where, "statement", is_text, "the trade, in words")
            for name in ("mono", "il2cpp-release"):
                p = players.get(name)
                if not p:
                    problems.append("{}: a cross-runtime trade needs players.{}".format(where, name))
                elif is_number(p.get("ratio")) and p["ratio"] >= 1.0:
                    problems.append("{}: players.{}.ratio is {}: the scenario must be faster there (below 1.00)"
                                    .format(where, name, p["ratio"]))
    return problems


def check_baseline(args):
    cfg = load_baseline()
    problems = validate_baseline(cfg)
    for p in problems:
        print("::error title=baseline.json::" + p)
    print("baseline.json: {} ({}), {} scenarios ({} problem(s))".format(
        cfg.get("release"), str(cfg.get("commit"))[:12], len(cfg["catalogue"]), len(problems)))
    return 1 if problems else 0


# ---------------------------------------------------------------------------------------------------- statistics

def gmean(values):
    values = [v for v in values if v is not None]
    if not values or any(not v > 0 for v in values):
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


# ---------------------------------------------------------------------------------------------------- the run's files

def check_row(row, spec, where):
    if not isinstance(row, dict):
        raise GateError("{}: a row must be an object".format(where))
    for key, test, what in spec:
        if key not in row:
            raise GateError("{}: '{}' is missing".format(where, key))
        if not test(row[key]):
            raise GateError("{}: '{}' is {!r}, which is not {}".format(where, key, row[key], what))


def byte_count(v):
    return is_int(v) and v >= 0


BYTES = "a byte count (an integer, 0 or more; -1 is AllocMeasurement's 'not counted')"
VERIFY_ROW = (
    ("id", is_text, "a scenario id"),
    ("name", lambda v: isinstance(v, str), "text"),
    ("kind", lambda v: v in KINDS, "sync, async or exceptional"),
    ("ops", lambda v: is_int(v) and v > 0, "a positive integer"),
    ("zero_allocation", lambda v: isinstance(v, bool) or (isinstance(v, list) and v and all(is_text(f) for f in v)),
     "true, false or a list of frameworks"),
    ("checksum", is_int, "an integer"),
    ("checksum_stable", lambda v: isinstance(v, bool), "true or false"),
    ("alloc_bytes", byte_count, BYTES),
    ("alloc_bytes_again", byte_count, BYTES),
    ("alloc_calls", lambda v: is_int(v) and v > 0, "a positive number of calls"),
)
TIME = "a time in ns (a finite number above 0)"
MIXED_ROW = (
    ("id", is_text, "a scenario id"),
    ("checksum", is_int, "an integer"),
    ("median_ns", lambda v: is_number(v) and v > 0, TIME),
)
ISOLATED_ROW = (
    ("id", is_text, "a scenario id"),
    ("role", lambda v: v in ROLES, "baseline or candidate"),
    ("variant", is_text, "a variant name"),
    ("median_ns", lambda v: is_number(v) and v > 0, TIME),
    ("ci_lower_ns", is_number, "a finite number"),
    ("ci_upper_ns", is_number, "a finite number"),
    ("launch_medians_ns", lambda v: isinstance(v, list) and v and all(is_number(x) and x > 0 for x in v),
     "a list of the launches' times in ns (finite numbers above 0)"),
)


def where_row(name, k, row):
    return "{}, row {}{}".format(name, k + 1, " ({})".format(row["id"]) if isinstance(row, dict) and is_text(row.get("id"))
                                 else "")


def read_environment(run_dir):
    path = os.path.join(run_dir, "environment.json")
    if not os.path.exists(path):
        raise GateError("the run in {} did not get far enough to be judged: no environment.json (see its run.log)"
                        .format(run_dir))
    env = load(path)
    checks = (
        ("framework", lambda v: v in FRAMEWORKS, "net8.0 or net9.0"),
        ("aa", lambda v: isinstance(v, bool), "true or false"),
        ("quick", lambda v: isinstance(v, bool), "true or false"),
        ("passes", lambda v: is_int(v) and v >= 0, "a number of passes"),
        ("modes", lambda v: isinstance(v, dict) and set(v) == set(MODES) and all(s in MODE_STATES for s in v.values()),
         "verify, mixed and isolated, each pending, done, failed or skipped"),
        ("machine", lambda v: isinstance(v, dict) and is_text(v.get("cpu")) and is_text(v.get("host")),
         "the machine (cpu, host)"),
        ("candidate_commit", is_text, "a commit"),
    )
    if not isinstance(env, dict):
        raise GateError("environment.json must be an object")
    for key, test, what in checks:
        if key not in env or not test(env[key]):
            raise GateError("environment.json: '{}' must be {}, not {!r}: the run was not written by this script's run "
                            "command".format(key, what, env.get(key)))
    optional = (
        ("event", lambda v: isinstance(v, str), "text"),
        ("candidate_head", is_text, "a commit"),
        ("isolated_error", lambda v: isinstance(v, str), "text"),
        ("isolated_scenarios", lambda v: isinstance(v, list) and all(is_text(s) for s in v), "a list of scenario ids"),
        ("candidate_changes", lambda v: isinstance(v, bool), "true or false"),
        ("since_defines", lambda v: isinstance(v, list) and all(is_text(s) for s in v), "a list of compile symbols"),
        ("since_scenarios", lambda v: isinstance(v, list) and all(is_text(s) for s in v) and len(set(v)) == len(v),
         "a list of scenario ids, each once"),
        ("durations_s", lambda v: isinstance(v, dict), "an object"),
        ("github", lambda v: isinstance(v, dict), "an object"),
    )
    for key, test, what in optional:
        if env.get(key) is not None and not test(env[key]):
            raise GateError("environment.json: '{}' must be null or {}, not {!r}: the run was not written by this "
                            "script's run command".format(key, what, env[key]))
    if env["modes"]["verify"] != "done":
        raise GateError("verify mode did not finish ({}): the run failed before its exact gates could be measured (see "
                        "run.log)".format(env["modes"]["verify"]))
    if env["modes"]["mixed"] in ("done", "failed", "pending") and env["passes"] < 1:
        raise GateError("environment.json: mixed mode ran with {} passes".format(env["passes"]))
    if env["modes"]["mixed"] == "skipped" and env["passes"] != 0:
        raise GateError("environment.json: mixed mode was skipped, but passes is {}".format(env["passes"]))
    return env


def read_result(run_dir, name, mode):
    data = load(os.path.join(run_dir, name))
    if not isinstance(data, dict) or not isinstance(data.get("rows"), list):
        raise GateError("{}: not a result file of {} mode (no list of rows)".format(name, mode))
    return data


def read_verify_file(run_dir, name):
    if not os.path.exists(os.path.join(run_dir, name)):
        raise GateError("the run did not get far enough to be judged: no {} (see run.log)".format(name))
    data = read_result(run_dir, name, "verify")
    for key in ("variant", "source"):
        if not is_text(data.get(key)):
            raise GateError("{}: '{}' must name the variant and its source".format(name, key))
    rt = data.get("runtime")
    if not (isinstance(rt, dict) and all(is_text(rt.get(k)) for k in ("description", "os", "arch"))):
        raise GateError("{}: 'runtime' must describe the runtime (description, os, arch)".format(name))
    read_catalogue(data, name, VERIFY_ROW)
    return data


def read_catalogue(data, name, row_keys):
    """A verify file's 'catalogue', the variant's whole catalogue in its order whatever the process ran (#186, D2;
    Harness/RawResult.Catalogue, which the CoreCLR host and the players write), with its rows checked against row_keys:
    GateError when it is missing, repeats an id, or lacks a scenario the process ran. The players read it too."""
    registered = data.get("catalogue")
    if not (isinstance(registered, list) and all(is_text(s) for s in registered)
            and len(set(registered)) == len(registered)):
        raise GateError("{}: 'catalogue' must list the variant's scenarios in its order, each once: the file was not "
                        "written by this suite's host".format(name))
    for k, row in enumerate(data["rows"]):
        check_row(row, row_keys, where_row(name, k, row))
        if row["id"] not in registered:
            raise GateError("{}: the process ran {}, which its variant's catalogue does not have".format(
                where_row(name, k, row), row["id"]))
    return registered


def read_verify(run_dir, role, env=None, read_file=None):
    """A role's verify rows. The candidate's scenarios that it runs apart (since_scenarios) come from their own
    process, VERIFY_SINCE, and follow the shared ones. read_file(run_dir, name) reads and checks one verify file
    (read_verify_file; the players' report passes its own, #189), so both reports hold that process to the same rules."""
    read_file = read_file or read_verify_file
    data = read_file(run_dir, "verify-{}.json".format(role))
    apart = (env or {}).get("since_scenarios") or []
    if role != "candidate":
        return data
    if not apart:
        if os.path.exists(os.path.join(run_dir, VERIFY_SINCE)):
            raise GateError("{}: environment.json says the candidate ran no scenario apart".format(VERIFY_SINCE))
        return data
    since = read_file(run_dir, VERIFY_SINCE)
    for key in ("role", "variant", "source", "runtime", "catalogue"):
        if since.get(key) != data.get(key):
            raise GateError("{}: '{}' is {}, but verify-candidate.json's is {}: both are the candidate's".format(
                VERIFY_SINCE, key, json.dumps(since.get(key)), json.dumps(data.get(key))))
    # The order is the catalogue's, which catalogue_problems judges.
    ran = [r["id"] for r in since["rows"]]
    if sorted(ran) != sorted(apart):
        raise GateError("{}: the process ran {}, but environment.json says the candidate runs {} apart".format(
            VERIFY_SINCE, ", ".join(ran) or "nothing", ", ".join(apart)))
    return dict(data, rows=data["rows"] + since["rows"])


def read_mixed(run_dir, env, verify):
    """The mixed files of every process of the documented plan, checked; [] when mixed mode was skipped."""
    state = env["modes"]["mixed"]
    if state == "skipped":
        return []
    if state != "done":
        raise GateError("mixed mode did not finish ({}): its processes carry checksums, so the run cannot be judged (see "
                        "run.log)".format(state))
    apart = env.get("since_scenarios") or []
    timed = {role: sorted([r["id"] for r in verify[role]["rows"] if r["kind"] != "exceptional" and r["id"] not in apart]
                          + [MIXED_CALIBRATION]) for role in ROLES}
    files, names = [], set()
    for p, order, vorder, role in mixed_plan(env["passes"]):
        name = mixed_name(p, order, vorder, role)
        names.add(name)
        if not os.path.exists(os.path.join(run_dir, name)):
            raise GateError("{} is missing: environment.json says {} pass(es), so mixed mode ran {} processes".format(
                name, env["passes"], 8 * env["passes"]))
        m = read_result(run_dir, name, "mixed")
        for key, want in (("role", role), ("order", order), ("variant_order", vorder), ("pass", p),
                          ("variant", verify[role]["variant"]), ("source", verify[role]["source"])):
            if m.get(key) != want:
                raise GateError("{}: '{}' is {!r}, but this process of the plan is {!r}".format(name, key, m.get(key), want))
        for k, row in enumerate(m["rows"]):
            check_row(row, MIXED_ROW, where_row(name, k, row))
        ids = sorted(r["id"] for r in m["rows"])
        if ids != timed[role]:
            raise GateError("{}: the process ran {}, but the {} variant's timed scenarios and the calibration loop are "
                            "{}".format(name, ids, role, timed[role]))
        files.append(m)
    stray = sorted({os.path.basename(p) for p in glob.glob(os.path.join(run_dir, "mixed-*.json"))} - names)
    if stray:
        raise GateError("{}: not a process of the documented plan for {} pass(es)".format(", ".join(stray), env["passes"]))
    return files


def read_isolated(run_dir, env, verify):
    """(isolated.json with its rows checked, warning); (None, ...) when the mode was skipped or failed. Isolated mode
    feeds no blocking gate: when the run recorded its failure, the report warns."""
    state = env["modes"]["isolated"]
    if state == "skipped":
        return None, None
    if state == "failed":
        return None, ("isolated mode failed ({}): its times are missing from this report. It feeds no blocking gate, so "
                      "the job does not fail on it; see run.log and bdn/ in the artifact".format(
                          env.get("isolated_error") or "see run.log"))
    if state != "done":
        raise GateError("isolated mode did not finish ({}): the run stopped before it could record the result (see "
                        "run.log)".format(state))
    name = "isolated.json"
    if not os.path.exists(os.path.join(run_dir, name)):
        raise GateError("isolated.json is missing, although environment.json says isolated mode finished")
    data = read_result(run_dir, name, "isolated")
    # The host runs the baseline variant's catalogue (IsolatedCommand), or the scenarios the run asked for.
    wanted = env.get("isolated_scenarios") or list(dict.fromkeys(r["id"] for r in verify["baseline"]["rows"]))
    seen = {}
    for k, row in enumerate(data["rows"]):
        where = where_row(name, k, row)
        check_row(row, ISOLATED_ROW, where)
        if "alloc_b_op" in row and not (is_number(row["alloc_b_op"]) and row["alloc_b_op"] >= 0):
            raise GateError("{}: 'alloc_b_op' is {!r}, which is not a number of bytes (0 or more)".format(
                where, row["alloc_b_op"]))
        if row["variant"] != verify[row["role"]]["variant"]:
            raise GateError("{}: the {} role ran {}, but verify ran {}".format(where, row["role"], row["variant"],
                                                                             verify[row["role"]]["variant"]))
        if row["ci_lower_ns"] > row["ci_upper_ns"]:
            raise GateError("{}: the confidence interval is reversed".format(where))
        if row["id"] not in wanted:
            raise GateError("{}: {} was not asked for".format(where, row["id"]))
        if (row["id"], row["role"]) in seen:
            raise GateError("{}: {} ({}) appears twice".format(where, row["id"], row["role"]))
        seen[(row["id"], row["role"])] = row
    missing = ["{} ({})".format(sid, role) for sid in wanted for role in ROLES if (sid, role) not in seen]
    if missing:
        raise GateError("isolated.json lacks {}".format(", ".join(missing)))
    return data, None


def catalogue_problems(expected, rows, role, release=False, apart=(), registered=None):
    """How a variant's measured catalogue differs from baseline.json's (ids in order, kinds, ops, zero-allocation).

    release: the variant is the release that baseline.json names (the Baseline), which leaves out every scenario whose
    API arrives later (`since`, #182); another variant runs the whole catalogue. apart: the scenarios that variant ran
    in a process of their own (since_scenarios), whose rows follow the others. registered: the variant's whole catalogue
    in its order, as its verify file records it; the rows alone do not show where a scenario that ran apart sits, so a
    `since` scenario listed in the wrong place would pass until release step 5 (#186, D2)."""
    problems = []
    ids = [r["id"] for r in rows]
    later = {sid for sid, e in expected.items() if release and "since" in e}
    in_order = [sid for sid in expected if sid not in later]
    wanted = [sid for sid in in_order if sid not in apart] + [sid for sid in in_order if sid in apart]
    if not ids:
        problems.append("the {} variant's catalogue is empty".format(role))
    repeated = sorted({i for i in ids if ids.count(i) > 1})
    if repeated:
        problems.append("the {} variant's catalogue has {} more than once".format(role, ", ".join(repeated)))
    missing = [i for i in wanted if i not in ids]
    if missing:
        needs = sorted({d for i in missing for d in expected[i].get("defines") or []})
        since = sorted({since_symbol(expected[i]["since"]) for i in missing if version_key(expected[i].get("since"))})
        problems.append("the {} variant lacks {} of baseline.json's catalogue{}{}: a scenario leaves the catalogue only "
                        "with a change to baseline.json, which the ratchet judges".format(
                            role, ", ".join(missing),
                            " (they need {}, which Variants/Variant.targets defines)".format(", ".join(needs)) if needs
                            else "",
                            " (API newer than the release: they need {}, which `regression.py run` defines for the "
                            "Candidate variant from baseline.json's `since`, and `players.py setup` for the Candidate "
                            "player)".format(", ".join(since)) if since else ""))
    early = [i for i in dict.fromkeys(ids) if i in later]
    if early:
        problems.append("the {} variant ran {}, which baseline.json says {} with a later release (`since`): a scenario "
                        "that compiles against the release has no `since`, and one for new API sits inside its "
                        "#if NOPE_SINCE_X_Y_Z".format(role, ", ".join(early), "arrives" if len(early) == 1 else "arrive"))
    extra = [i for i in dict.fromkeys(ids) if i not in expected]
    if extra:
        problems.append("the {} variant has {}, which baseline.json's catalogue does not list: a new scenario comes with "
                        "its entry in `catalogue`, in the same pull request".format(role, ", ".join(extra)))
    if not (missing or extra or repeated or early) and ids != wanted:
        problems.append("the {} variant's catalogue order differs from baseline.json's (mixed mode runs it in this "
                        "order): {}".format(role, ", ".join(ids)))
    elif not (missing or extra or repeated or early) and registered is not None and list(registered) != in_order:
        problems.append("the {} variant registers its scenarios as {}, but baseline.json lists them as {}: the catalogue "
                        "lists them in the order of the registrations, the `since` scenarios too (they run apart until "
                        "the release has their API, then in their place)".format(
                            role, ", ".join(registered), ", ".join(in_order)))
    first = {}
    for r in rows:
        first.setdefault(r["id"], r)
    for sid, r in first.items():
        e = expected.get(sid)
        if e is None:
            continue
        for key in ("kind", "ops", "zero_allocation"):
            if key in e and r[key] != e[key]:
                problems.append("{}: '{}' is {} in the {} variant, but baseline.json's catalogue says {}".format(
                    sid, key, json.dumps(r[key]), role, json.dumps(e[key])))
    return problems


def apart_problems(env, verify, cfg):
    """A run whose candidate did not run baseline.json's `since` scenarios apart (since_scenarios): each in a verify
    process of its own and in no mixed process, or the shared scenarios' history differs between the roles (#182). A
    candidate that runs the release (an A/A run) runs none of them. The CoreCLR report and the players' (#189) apply it."""
    apart = env.get("since_scenarios") or []
    want = [] if verify["candidate"]["variant"] == "Baseline" else since_scenarios(cfg)
    if apart == want:
        return []
    return ["the candidate ran {} apart from the shared scenarios, but baseline.json's scenarios that only the candidate "
            "runs are {}: each runs in a verify process of its own and in no mixed process, so that every other scenario "
            "follows the same scenarios in both roles (run the suite again with this script's run command)".format(
                ", ".join(apart) or "nothing", ", ".join(want) or "none")]


def run_problems(env, verify, cfg, event, mixed=(), pgo=True):
    """What makes the run itself unfit: the wrong baseline, the wrong variants, a mode on the wrong configuration, or a
    pull request not fully measured. pgo: check the processes' dynamic-PGO setting, which is CoreCLR's (the Unity
    players of tools/players.py have none)."""
    out = []
    base, cand = verify["baseline"], verify["candidate"]
    for role in ROLES if pgo else ():
        setting = verify[role]["runtime"].get("tiered_pgo")
        if setting != VERIFY_PGO:
            out.append("the {} role's verify process ran with tiered_pgo {}: verify measures with DOTNET_TieredPGO={}, "
                       "so that a scenario's bytes do not depend on which scenarios ran before it in the process "
                       "(README, \"Modes\"); run the suite with this script's run command".format(
                           role, json.dumps(setting), VERIFY_PGO))
    off = [mixed_name(m["pass"], m["order"], m["variant_order"], m["role"]) for m in mixed
           if not (isinstance(m.get("runtime"), dict) and m["runtime"].get("tiered_pgo") == "default")]
    if off:
        out.append("{} ran with a dynamic-PGO setting: the timing modes run the default configuration (README, "
                   "\"Modes\")".format(", ".join(off)))
    pinned = cfg.get("commit") if isinstance(cfg.get("commit"), str) else ""
    if base["source"] != "{} ({})".format(cfg.get("release"), pinned[:12]):
        out.append("the baseline was built from '{}', but baseline.json names {} ({}): run fetch-baseline again".format(
            base["source"], cfg.get("release"), pinned[:12]))
    if base["variant"] != "Baseline":
        out.append("the baseline role ran the variant {}, not Baseline".format(base["variant"]))
    if env["aa"]:
        if cand["variant"] != "Baseline":
            out.append("an A/A run must give both roles the same variant (Baseline); the candidate role ran {}".format(
                cand["variant"]))
    elif cand["variant"] != "Candidate" or cand["source"] != "working tree":
        out.append("the candidate role must run the Candidate variant, built from the working tree, not {} ({})".format(
            cand["variant"], cand["source"]))
    if "pull_request" in (event, env.get("event")):
        if env["aa"]:
            out.append("a pull request's run is never an A/A run: the change was not measured (environment.json says aa)")
        if env["modes"]["mixed"] == "skipped":
            out.append("a pull request's run must run mixed mode: its processes carry checksums")
        if env["quick"]:
            out.append("a pull request's run uses the full settings, not --quick")
    return out


# ---------------------------------------------------------------------------------------------------- report

def analyse(run_dir, cfg, event=None):
    """Everything the report shows, as one JSON-able dict (also the table that #86 and the README reuse).

    GateError when an input cannot be judged; every other failure is a line of `blocking`. event: what started the
    report (GITHUB_EVENT_NAME); a pull request's run must be a full measurement of the working tree."""
    problems = validate_baseline(cfg)
    expected = cfg["catalogue"]
    env = read_environment(run_dir)
    verify = {role: read_verify(run_dir, role, env) for role in ROLES}
    mixed = read_mixed(run_dir, env, verify)
    isolated, isolated_warning = read_isolated(run_dir, env, verify)

    rows = {}
    for role in ROLES:
        rows[role] = {}
        for r in verify[role]["rows"]:
            rows[role].setdefault(r["id"], r)
    blocking, notes, warnings = [], [], []
    blocking += ["baseline.json: " + p for p in problems]
    # A role that runs the release (the Baseline variant; both roles in an A/A run) leaves out the scenarios of API
    # that arrives later (`since`); the candidate's working tree runs them, and only the candidate is judged on them.
    runs_release = {role: verify[role]["variant"] == "Baseline" for role in ROLES}
    apart = env.get("since_scenarios") or []
    for role in ROLES:
        blocking += catalogue_problems(expected, verify[role]["rows"], role, release=runs_release[role],
                                       apart=apart if role == "candidate" else (),
                                       registered=verify[role]["catalogue"])
    # Run apart, or the shared scenarios' history differs between the roles (since_scenarios).
    blocking += apart_problems(env, verify, cfg)
    blocking += run_problems(env, verify, cfg, event, mixed)
    if isolated_warning:
        warnings.append(isolated_warning)
    elif env["modes"]["isolated"] == "skipped":
        notes.append("isolated mode was not run")

    framework = env["framework"]
    release = cfg.get("release")

    def strictest(key):
        """Per scenario, the entry of `key` for this framework with the lowest bytes; none when baseline.json has
        problems (they block already). validate_baseline refuses two entries for one scenario and framework."""
        out = {}
        for r in ([] if problems else cfg.get(key, [])):
            if r.get("framework", framework) == framework and (
                    r["scenario"] not in out or r["bytes_per_op"] < out[r["scenario"]]["bytes_per_op"]):
                out[r["scenario"]] = r
        return out

    increases, ceilings = strictest("allocation_increases"), strictest("allocation_ceilings")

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
    for r in (isolated or {}).get("rows", []):
        iso.setdefault(r["id"], {})[r["role"]] = r

    scenarios = []
    for sid in expected:
        base, cand = rows["baseline"].get(sid), rows["candidate"].get(sid)
        since = expected[sid].get("since")
        # Candidate only: a scenario of API newer than the release, which the baseline role leaves out (#182).
        candidate_only = base is None and cand is not None and since is not None and runs_release["baseline"]
        if since is not None and runs_release["candidate"]:
            notes.append("{}: not run; it needs API that arrives with {} (`since`), and both roles ran {}".format(
                sid, since, release))
        if cand is None or (base is None and not candidate_only):
            continue
        mark = cand["zero_allocation"]
        zero = zero_on(mark, framework)
        s = {"id": sid, "name": cand["name"], "kind": cand["kind"], "ops": cand["ops"], "zero_allocation": zero,
             "zero_allocation_mark": mark, "ran_in": ["candidate"] if candidate_only else list(ROLES)}
        if since is not None:
            s["since"] = since
        judged = [("candidate", cand)] if candidate_only else [("baseline", base), ("candidate", cand)]

        # Checksums: every process of every mode must agree with the baseline's verify run (a scenario that only the
        # candidate runs: with the candidate's).
        sums = {r["checksum"] for _, r in judged} | mixed_checksums.get(sid, set())
        stable = all(r["checksum_stable"] for _, r in judged)
        ok = len(sums) == 1 and stable
        s["checksum"] = {"baseline": base["checksum"] if base else None, "candidate": cand["checksum"], "ok": ok}
        if not ok:
            blocking.append("{}: checksum mismatch ({}, all values seen {}{})".format(
                sid, "candidate only {}".format(cand["checksum"]) if candidate_only
                else "baseline {}, candidate {}".format(base["checksum"], cand["checksum"]), sorted(sums),
                "" if stable else "; a variant returned two values"))

        # Allocation: exact bytes of 64 calls, measured twice per variant; the two must agree.
        unstable = [(role, r) for role, r in judged if r["alloc_bytes"] != r["alloc_bytes_again"]]
        b_op = None if candidate_only else (
            min(base["alloc_bytes"], base["alloc_bytes_again"]) / (base["alloc_calls"] * base["ops"]))
        c_bytes = max(cand["alloc_bytes"], cand["alloc_bytes_again"])
        c_op = c_bytes / (cand["alloc_calls"] * cand["ops"])
        alloc = {"baseline_b_op": None if b_op is None else round(b_op, 3), "candidate_b_op": round(c_op, 3),
                 "stable": not unstable}
        ceiling = ceilings.get(sid)
        if ceiling:
            alloc["ceiling_b_op"] = ceiling["bytes_per_op"]
            alloc["ceiling_issue"] = ceiling["issue"]
        where = " on {} (zero_allocation: {})".format(framework, mark_text(mark)) if isinstance(mark, list) else ""
        if unstable:
            alloc["verdict"] = "fail"
            for role, r in unstable:
                blocking.append("{}: the {}'s two allocation measurements differ ({} and {} B in {} calls): a scenario "
                                "allocates the same bytes every time, so this one cannot be judged".format(
                                    sid, role, r["alloc_bytes"], r["alloc_bytes_again"], r["alloc_calls"]))
        elif zero:
            if c_bytes > 0:
                alloc["verdict"] = "fail"
                blocking.append("{}: zero-allocation scenario allocates {:.3f} B/op ({} B in {} calls){}".format(
                    sid, c_op, c_bytes, cand["alloc_calls"], where))
            elif b_op is not None and b_op > 0:
                alloc["verdict"] = "fail"
                blocking.append("{}: marked zero-allocation{}, but the baseline allocates {:.3f} B/op: the catalogue is "
                                "wrong on {}".format(sid, where, b_op, framework))
            else:
                alloc["verdict"] = "ok"
        elif candidate_only:
            # Nothing to compare with until the release has the API: the mark and a ceiling are the only gates, so an
            # allocating scenario needs a ceiling, or a later pull request could raise its bytes unnoticed. An exception
            # path gets none (its bytes move with the runtime's servicing updates, README "baseline.json").
            if ceiling and c_op > ceiling["bytes_per_op"] + 1e-9:
                alloc["verdict"] = "fail"
                blocking.append("{}: allocates {:.3f} B/op, above the {:g} B/op that #{} recorded (allocation_ceilings; "
                                "the scenario runs in the candidate only until {})".format(
                                    sid, c_op, ceiling["bytes_per_op"], ceiling["issue"], since))
            elif c_bytes > 0 and not ceiling and cand["kind"] != "exceptional":
                alloc["verdict"] = "fail"
                blocking.append("{}: runs in the candidate only (its API arrives with {}; {} lacks it) and allocates "
                                "{:.3f} B/op on {} with no ceiling: nothing compares it with a release until then, so "
                                "record its bytes as an allocation ceiling (allocation_ceilings; with \"framework\": "
                                "\"{}\" when the other framework differs)".format(sid, since, release, c_op, framework,
                                                                                 framework))
            else:
                alloc["verdict"] = "ok"
                if c_bytes > 0 and not ceiling:
                    notes.append("{}: an exception path that runs in the candidate only (until {}): its {:.3f} B/op on "
                                 "{} are reported, not gated".format(sid, since, c_op, framework))
        elif base["alloc_bytes"] == 0:
            # The release's bytes never change, so this cannot flake: either the catalogue lacks a mark the release
            # earned, or the measurement (built from the PR's tree) reads 0 and every allocation gate would pass.
            alloc["verdict"] = "fail"
            blocking.append("{}: not marked zero-allocation on {}, but {} allocates 0 B in {} calls there: the "
                            "measurement or the catalogue is wrong (a scenario the release holds at 0 B gets the mark, in "
                            "baseline.json and Catalogue/*.cs; on one framework only, a list of it)".format(
                                sid, framework, release, base["alloc_calls"]))
        elif ceiling and c_op > ceiling["bytes_per_op"] + 1e-9:
            alloc["verdict"] = "fail"
            blocking.append("{}: allocates {:.3f} B/op, above the {:g} B/op that #{} reached (allocation_ceilings): a gain "
                            "made since {} is lost. Raising or removing a ceiling needs the label ratchet-loosening".format(
                                sid, c_op, ceiling["bytes_per_op"], ceiling["issue"], release))
        elif c_op > b_op + 1e-9:
            record = increases.get(sid)
            if record and c_op <= record["bytes_per_op"] + 1e-9:
                alloc["verdict"] = "recorded"
                alloc["reason"] = "{} (#{})".format(record["reason"], record["issue"])
            else:
                alloc["verdict"] = "fail"
                blocking.append("{}: allocates {:.3f} B/op, {:.3f} more than {} ({:.3f}){}".format(
                    sid, c_op, c_op - b_op, release, b_op,
                    "; the record allows {}".format(record["bytes_per_op"]) if record
                    else "; record the reason in baseline.json (allocation_increases)"))
        else:
            alloc["verdict"] = "less" if c_op < b_op - 1e-9 else "ok"
        if ceiling and b_op is not None and ceiling["bytes_per_op"] >= b_op - 1e-9:
            notes.append("{}: the ceiling of {:g} B/op is not below {}'s {:.3f} B/op on {}: it locks nothing in".format(
                sid, ceiling["bytes_per_op"], release, b_op, framework))
        s["allocation"] = alloc

        if sid in cells:
            stat = b4(cells[sid])
            if stat:
                stat["slower"] = slower(stat["statistic"], stat["delta_ns"])
                s["mixed"] = stat
        if sid in iso and set(iso[sid]) == set(ROLES):
            b, c = iso[sid]["baseline"], iso[sid]["candidate"]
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
        "schema": 2,
        "suite": "NOPE regression benchmarks (#97), CoreCLR",
        "environment": environment(env, verify, mixed, isolated, cfg),
        "aa": env["aa"],
        "release": release,
        "thresholds": {"ratio": TIME_RATIO, "delta_ns": TIME_DELTA_NS, "timing": "advisory"},
        "scenarios": scenarios,
        "calibration": calibration,
        "declared": declared,
        "blocking": blocking,
        "warnings": warnings,
        "notes": notes,
    }


def environment(env, verify, mixed, isolated, cfg):
    # The candidate's runtime. Its dynamic-PGO setting is the timing modes' (the default), which the table's times ran
    # with, or null when no timing mode ran; verify's (off, VERIFY_PGO), which the bytes ran with, is verify_tiered_pgo
    # (#186: the table said "0" for times measured with the default).
    timed = [f.get("runtime") for f in list(mixed) + ([isolated] if isolated else [])]
    timed = [t for t in timed if isinstance(t, dict)]
    rt = dict(verify["candidate"]["runtime"], tiered_pgo=timed[0].get("tiered_pgo") if timed else None)
    m = env["machine"]
    commit = env["candidate_commit"][:12]
    if env.get("candidate_head"):
        commit += " (merge of head {})".format(env["candidate_head"][:12])
    if env.get("candidate_changes"):
        commit += " with uncommitted changes"
    if env.get("since_defines"):
        commit += ", with {}".format(" ".join(env["since_defines"]))
    line = "{} ({}), {} {}, {} ({} cores), {}; candidate {}, {}; baseline {}; {} passes{}{}".format(
        rt["description"], env["framework"], rt["os"].split(":")[0], rt["arch"], m["cpu"], m.get("cores"), m["host"],
        verify["candidate"]["source"], commit, verify["baseline"]["source"], env["passes"],
        ", A/A (the baseline in both roles)" if env["aa"] else "", ", quick settings (not for numbers)" if env["quick"] else "")
    return {"line": line, "framework": env["framework"], "runtime": rt,
            "verify_tiered_pgo": verify["candidate"]["runtime"].get("tiered_pgo"), "machine": m, "event": env.get("event"),
            "candidate_commit": env["candidate_commit"], "candidate_head": env.get("candidate_head"),
            "candidate_changes": env.get("candidate_changes"), "candidate_source": verify["candidate"]["source"],
            "since_defines": env.get("since_defines"),
            "baseline_source": verify["baseline"]["source"], "baseline_commit": cfg.get("commit"),
            "passes": env["passes"], "quick": env["quick"], "modes": env["modes"],
            "bdn_job": isolated.get("bdn_job") if isolated else None, "durations_s": env.get("durations_s"), "github": env.get("github")}


def evaluate_declared(e, scenarios):
    """How a declared trade or worst case stands in this run. Advisory, as the timing it is about.

    7.3: the worst case loses at most its bound, and each target is faster, by more than the worst case loses. A
    target that is slower fails even when the worst case is faster too. The many-call-site scenarios are judged by the
    mixed statistic only (B-4 rule 2), so their isolated ratio is not a check here either."""
    s = scenarios.get(e["scenario"], {})
    out = {"kind": e["kind"], "scenario": e["scenario"], "issue": e.get("issue"), "checks": []}
    players = e.get("players", {})
    if e["kind"] == "worst-case":
        bound = e["bound"]
        for mode, key in (("mixed", "statistic"), ("isolated", "ratio")):
            if mode == "isolated" and many_call_sites(e["scenario"]):
                out["checks"].append((mode, "not judged: a many-call-site scenario, gated by the mixed statistic", None))
                continue
            r = s.get(mode, {}).get(key)
            if r is None:
                out["checks"].append((mode, "not measured", None))
                continue
            out["checks"].append((mode, "{:.3f} <= {:.3f}".format(r, 1 + bound), r <= 1 + bound))
            loss = max(0.0, r - 1)
            for t in e["targets"]:
                name = "{} target {}".format(mode, t)
                if mode == "isolated" and many_call_sites(t):
                    out["checks"].append((name, "not judged: a many-call-site scenario, gated by the mixed statistic", None))
                    continue
                rt = scenarios.get(t, {}).get(mode, {}).get(key)
                if rt is not None:
                    out["checks"].append((name, "faster by {:.1%}, the worst case loses {:.1%}".format(1 - rt, loss),
                                          rt < 1.0 and (1 - rt) > loss))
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


def verdict_text(al):
    text = {"ok": "ok", "less": "less", "recorded": "recorded: " + al.get("reason", ""), "fail": "**fail**"}[al["verdict"]]
    if "ceiling_b_op" in al:
        text += " (ceiling {:g}, #{})".format(al["ceiling_b_op"], al["ceiling_issue"])
    return text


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
        w("Both variants ran baseline.json's catalogue; checksums agree in every scenario and every process; no "
          "zero-allocation scenario allocates; no other scenario allocates above its ceiling, or more than {} without a "
          "recorded reason.".format(a["release"]))
    w("")
    for n in a.get("warnings", []):
        w("- **warning:** " + n)
    for n in a["notes"]:
        w("- note: " + n)
    if a.get("warnings") or a["notes"]:
        w("")

    w("### Checksums and allocation (exact, B/op)")
    w("")
    only = [s for s in a["scenarios"] if s.get("ran_in") == ["candidate"]]
    if only:
        w("Ran in the candidate only, since {} lacks their API (baseline.json `since`; judged on their own checksum, "
          "zero-allocation mark and ceiling, in a verify process of their own and timed in no mode, so that every other "
          "scenario follows the same scenarios in both roles): {}.".format(a["release"], ", ".join(
              "{} (API of {})".format(s["id"], s["since"]) for s in only)))
        w("")
    w("| Scenario | | Checksum | Zero-alloc | {} B/op | Candidate B/op | Verdict |".format(a["release"]))
    w("|---|---|---|:---:|---:|---:|---|")
    for s in a["scenarios"]:
        al = s["allocation"]
        mark = s.get("zero_allocation_mark", s["zero_allocation"])
        zero = "yes" if s["zero_allocation"] else ""
        if isinstance(mark, list):
            zero = "{} ({} only)".format(zero or "—", ", ".join(mark))
        w("| {} | {} | {} | {} | {} | {} | {} |".format(
            s["id"], s["name"], ("ok " + str(s["checksum"]["candidate"])) if s["checksum"]["ok"] else "**mismatch**",
            zero, "— (not in it)" if s.get("ran_in") == ["candidate"] else fmt(al["baseline_b_op"], "{:g}"),
            fmt(al["candidate_b_op"], "{:g}"), verdict_text(al)))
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


def read_noise(framework):
    """The committed noise floor of framework (results/noise-floor.json), or None when there is none."""
    if not os.path.exists(NOISE_JSON):
        return None
    what = os.path.relpath(NOISE_JSON, SUITE)
    floor = load(NOISE_JSON, what)
    if not (isinstance(floor, dict) and all(isinstance(v, dict) for v in floor.values())):
        raise GateError("{}: must be an object with an object per framework, as `regression.py noise --write` writes "
                        "it".format(what))
    return floor.get(framework)


def report(args):
    if getattr(args, "confirm_of", None) and not args.player:
        raise GateError("--confirm-of confirms a player run (#188): give it with --player")
    if args.player:
        # The Unity players (#97, phase 2): RUN is the CoreCLR run their checksums are compared with (players.py).
        import players
        return players.report(args)
    try:
        cfg = load_baseline()
        a = analyse(args.run, cfg, event=os.environ.get("GITHUB_EVENT_NAME") or None)
        noise = read_noise(a["environment"]["framework"])
    except GateError as e:
        if args.summary:
            with open(args.summary, "a", encoding="utf-8") as fh:
                fh.write("## Benchmark regression\n\n### Blocking gates: **failed**\n\nThe run cannot be judged: {}\n\n"
                         .format(e))
        raise
    text = markdown(a, noise)
    print(text)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as fh:
            fh.write(text)
    if args.tables:
        os.makedirs(args.tables, exist_ok=True)
        stem = "regression-{}{}".format(a["environment"]["framework"], "-aa" if a["aa"] else "")
        with open(os.path.join(args.tables, stem + ".json"), "w", encoding="utf-8") as fh:
            dump(a, fh)
        with open(os.path.join(args.tables, stem + ".md"), "w", encoding="utf-8") as fh:
            fh.write(text)
    for n in a["warnings"]:
        print("::warning title=Benchmark regression::" + n)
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
            dump(result, fh)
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
    r.add_argument("--framework", required=True, choices=FRAMEWORKS)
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
    g.add_argument("--player", action="append", default=[],
                   help="a player run (players.py run) to report, RUN being the CoreCLR run of its checksums")
    g.add_argument("--confirm-of", help="with one --player: the table (players-<config>[-aa].json) of the first run, "
                                        "whose time failures this independent run confirms (#188)")
    sub.add_parser("check-baseline")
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
