#!/usr/bin/env python3
"""Executed-test gate for the CoreCLR test projects (#76 item 9, #115 items 3-5).

`dotnet test` passes as long as nothing fails, even when almost nothing ran (every test compiled out by an
#if, a filter that matches nothing, a test folder that lost its files, a test project nobody runs). This
reads the TRX files that `dotnet test --logger trx` wrote and checks them against
dotnet/tests/test-floors.json:

  - every listed project has exactly one result per listed target framework, and no result for a
    framework that is not listed;
  - each of those results has at least `minPassed` passed and at least `minPassed` executed tests (so
    tests that were skipped or not run cannot hide behind the passed count), no failed ones, and not more than
    `maxAboveFloor` passed tests above `minPassed` (so the floor is raised when tests are added).
    `minPassed` is one number for every framework, or {"net8.0": n, ...} per framework;
  - every TRX belongs to a listed project (a new test project needs a floor);
  - with --solution: every project file (*.csproj, *.fsproj, *.vbproj) under the solution's folder is in the solution (dotnet test on the
    solution then runs every test project, and its TRX needs a floor), every floor names a project of
    the solution, and each floor lists exactly that project's TargetFrameworks.

Unity mode (#122 item 2): a Unity job also passes when almost nothing ran (a filter that leaves no tests,
test assemblies that do not compile into the player, a run that wrote no results). With --unity-job, this
reads the NUnit XML files `game-ci/unity-test-runner` wrote for one job (<platform>-results.xml in its
artifacts folder) and checks them against the "unity" section of the same floors file:

  - every platform listed for the job has its results file, and it is a complete NUnit <test-run>
    (missing, empty or truncated fails) whose counters agree: passed + failed + inconclusive + skipped,
    testcasecount and the number of <test-case> elements all equal total;
  - each has at least its floor of *executed* tests (total minus skipped) and not more than
    `maxAboveFloor` above it; a floor of 0 means no tests at all, so any executed test asks for a real
    floor. Passes are not judged here: a failed test already fails the job;
  - a *-results.xml for a platform that is not listed, or a job without an entry, fails.

Usage: check_test_counts.py --floors dotnet/tests/test-floors.json --solution dotnet/NOPE.sln dotnet/TestResults/*.trx
       check_test_counts.py --floors dotnet/tests/test-floors.json --unity-job ci-mono-6000.0.85f2 \
           --results-dir TestResults/ci-mono-6000.0.85f2
Standard library only.
"""
import argparse
import json
import os
import re
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
DEFAULT_MAX_ABOVE_FLOOR = 10
PROJECT_EXTENSIONS = (".csproj", ".fsproj", ".vbproj")  # every MSBuild language project dotnet test can run
SLN_PROJECT_RE = re.compile(r'^Project\("\{[^}]+\}"\)\s*=\s*"[^"]*",\s*"([^"]+\.(?:cs|fs|vb)proj)"', re.M)


def read_trx(path):
    """Return (project, framework, counters) for one TRX file; raise ValueError if it cannot be mapped."""
    root = ET.parse(path).getroot()
    storages = {u.get("storage") for u in root.iterfind("t:TestDefinitions/t:UnitTest", NS) if u.get("storage")}
    if not storages:
        raise ValueError("{}: no test definitions (no test was discovered)".format(path))
    if len(storages) != 1:
        raise ValueError("{}: tests from more than one assembly: {}".format(path, sorted(storages)))
    storage = storages.pop().replace("\\", "/")
    project = os.path.splitext(os.path.basename(storage))[0]
    framework = os.path.basename(os.path.dirname(storage))
    counters = root.find("t:ResultSummary/t:Counters", NS)
    if counters is None:
        raise ValueError("{}: no ResultSummary/Counters".format(path))
    counts = {k: int(counters.get(k, "0")) for k in ("total", "executed", "passed", "failed", "error", "timeout", "aborted")}
    return project, framework, counts


def csproj_info(path):
    """(looks_like_a_test_project, [target frameworks]) of a project file (.csproj/.fsproj/.vbproj).

    Only used to name a missing floor early; the TRX check is the authority (a test project that this
    misses still writes a TRX under dotnet test <solution>, and a TRX without a floor fails).
    """
    with open(path, encoding="utf-8-sig") as fh:
        text = fh.read()
    is_test = bool(re.search(r"<IsTestProject\b[^>]*>\s*true\s*</IsTestProject>", text, re.I)
                   or re.search(r"<PackageReference\b[^>]*\bInclude\s*=\s*[\"']Microsoft\.NET\.Test\.Sdk[\"']", text, re.I)
                   or re.search(r"\bSdk\s*=\s*[\"'][^\"']*\b(MSTest\.Sdk|Microsoft\.NET\.Test\.Sdk)\b", text, re.I))
    m = re.search(r"<TargetFrameworks?\b[^>]*>\s*([^<]+?)\s*</TargetFrameworks?>", text)
    frameworks = [f.strip() for f in m.group(1).split(";") if f.strip()] if m else []
    return is_test, frameworks


def solution_projects(solution):
    """{name: (path, is_test, frameworks)} for every project file listed in the solution."""
    root = os.path.dirname(os.path.abspath(solution))
    with open(solution, encoding="utf-8-sig") as fh:
        rels = SLN_PROJECT_RE.findall(fh.read())
    out = {}
    for rel in rels:
        path = os.path.normpath(os.path.join(root, rel.replace("\\", "/")))
        is_test, frameworks = csproj_info(path)
        out[os.path.splitext(os.path.basename(path))[0]] = (path, is_test, frameworks)
    return out


def disk_projects(root):
    """Paths of every project file (PROJECT_EXTENSIONS) under root (bin/obj and hidden folders skipped)."""
    found = []
    for d, dirs, files in os.walk(root):
        dirs[:] = [x for x in dirs if x.lower() not in ("bin", "obj") and not x.startswith(".")]
        for f in files:
            if f.lower().endswith(PROJECT_EXTENSIONS):
                found.append(os.path.normpath(os.path.join(d, f)))
    return sorted(found)


def check_solution(floors, solution):
    """Problems where the solution, the disk and test-floors.json disagree about (test) projects."""
    problems = []
    sln = os.path.basename(solution)
    listed = {name.lower(): (name, spec) for name, spec in floors["projects"].items()}
    in_sln = {n.lower(): (n,) + v for n, v in solution_projects(solution).items()}
    for lower, (name, path, is_test, _frameworks) in sorted(in_sln.items()):
        if is_test and lower not in listed:
            problems.append("{}: test project {} is in {} but test-floors.json has no entry for it".format(
                path, name, sln))
    for lower, (name, spec) in sorted(listed.items()):
        if lower not in in_sln:
            problems.append("test-floors.json lists {} but {} has no such project".format(name, sln))
            continue
        path, frameworks = in_sln[lower][1], in_sln[lower][3]
        if not frameworks:
            problems.append("{}: cannot read TargetFramework(s) from the project file".format(path))
        elif sorted(f.lower() for f in frameworks) != sorted(f.lower() for f in spec["frameworks"]):
            problems.append("{}: targets {} but test-floors.json lists {}; every framework that runs needs a "
                            "floor".format(name, ";".join(frameworks), ";".join(spec["frameworks"])))
    # No classification here (#117 review finding 3): any project outside the solution is not built or
    # tested by CI, whatever its file says.
    sln_paths = {v[1] for v in in_sln.values()}
    for path in disk_projects(os.path.dirname(os.path.abspath(solution))):
        if path not in sln_paths:
            problems.append("{}: project on disk but not in {}; dotnet test {} would not run it. Add it to "
                            "the solution (dotnet sln add) or delete it".format(path, sln, sln))
    return problems


def floor_problems(floors):
    """Structural problems of test-floors.json, as messages (not tracebacks)."""
    problems = []
    projects = floors.get("projects") if isinstance(floors, dict) else None
    if not isinstance(projects, dict) or not projects:
        return ["test-floors.json: 'projects' must be an object with at least one project"]
    above = floors.get("maxAboveFloor", DEFAULT_MAX_ABOVE_FLOOR)
    if not isinstance(above, int) or isinstance(above, bool) or above < 0:
        problems.append("test-floors.json: maxAboveFloor must be a whole number >= 0 (got {!r})".format(above))
    for name, spec in projects.items():
        fws = spec.get("frameworks") if isinstance(spec, dict) else None
        if not isinstance(fws, list) or not fws or not all(isinstance(f, str) and f for f in fws):
            problems.append("test-floors.json: {}: frameworks must be a non-empty list of names".format(name))
            continue
        floor = spec.get("minPassed")
        values = floor.values() if isinstance(floor, dict) else [floor]
        if isinstance(floor, dict) and sorted(f.lower() for f in floor) != sorted(f.lower() for f in fws):
            problems.append("test-floors.json: {}: minPassed per framework must name exactly {}".format(
                name, ", ".join(fws)))
        if not all(isinstance(v, int) and not isinstance(v, bool) and v >= 0 for v in values):
            problems.append("test-floors.json: {}: minPassed must be a whole number >= 0, or one per "
                            "framework (got {!r})".format(name, floor))
    return problems


def unity_floor_problems(floors):
    """Structural problems of the optional "unity" and "unitySkipped" sections."""
    unity = floors.get("unity", {})
    if not isinstance(unity, dict):
        return ["test-floors.json: 'unity' must be an object of jobs"]
    problems = []
    for job, platforms in unity.items():
        if not isinstance(platforms, dict) or not platforms:
            problems.append("test-floors.json: unity.{}: must map each test platform to a floor".format(job))
            continue
        for platform, floor in platforms.items():
            if not re.match(r"^[a-z]+$", platform) or not isinstance(floor, int) or isinstance(floor, bool) or floor < 0:
                problems.append("test-floors.json: unity.{}.{}: a platform name (editmode, playmode, standalone) "
                                "with a whole number >= 0 (got {!r})".format(job, platform, floor))
    skipped = floors.get("unitySkipped")
    if skipped is not None:
        if not isinstance(skipped, dict):
            problems.append("test-floors.json: 'unitySkipped' must be an object of jobs")
        else:
            for job, platforms in skipped.items():
                if job not in unity or not isinstance(unity.get(job), dict):
                    problems.append("test-floors.json: unitySkipped.{}: unknown Unity job (not listed under 'unity')".format(job))
                    continue
                if not isinstance(platforms, dict) or not platforms:
                    problems.append("test-floors.json: unitySkipped.{}: must map each pinned platform to an exact skipped count".format(job))
                    continue
                for platform, count in platforms.items():
                    if platform not in unity[job]:
                        problems.append("test-floors.json: unitySkipped.{}.{}: platform not listed under unity.{}".format(
                            job, platform, job))
                    elif not isinstance(count, int) or isinstance(count, bool) or count < 0:
                        problems.append("test-floors.json: unitySkipped.{}.{}: must be a whole number >= 0 (got {!r})".format(
                            job, platform, count))
    return problems


def read_nunit(path):
    """Counters of one NUnit 3 result file; raise ValueError if it is missing, empty, truncated or not NUnit."""
    if not os.path.isfile(path):
        raise ValueError("{}: missing (the tests did not run, or wrote no results)".format(path))
    if os.path.getsize(path) == 0:
        raise ValueError("{}: empty file".format(path))
    try:
        root = ET.parse(path).getroot()
    except ET.ParseError as e:
        raise ValueError("{}: not a complete XML file ({})".format(path, e))
    if root.tag != "test-run":
        raise ValueError("{}: no NUnit <test-run> element (root is <{}>)".format(path, root.tag))
    try:
        c = {k: int(root.get(k)) for k in ("testcasecount", "total", "passed", "failed", "inconclusive", "skipped")}
    except (TypeError, ValueError):
        raise ValueError("{}: <test-run> lacks the testcasecount/total/passed/failed/inconclusive/skipped "
                         "counters".format(path))
    cases = sum(1 for _ in root.iter("test-case"))
    if (c["passed"] + c["failed"] + c["inconclusive"] + c["skipped"] != c["total"] or min(c.values()) < 0
            or c["testcasecount"] != c["total"] or cases != c["total"]):
        raise ValueError("{}: inconsistent counters {} with {} <test-case> elements; the result file is not "
                         "trustworthy".format(path, c, cases))
    del c["testcasecount"]
    c["executed"] = c["total"] - c["skipped"]
    return c


def check_unity(floors, job, results_dir):
    """Return (problems, report lines) for one Unity job's results folder."""
    max_above = int(floors.get("maxAboveFloor", DEFAULT_MAX_ABOVE_FLOOR))
    platforms = floors.get("unity", {}).get(job)
    if platforms is None:
        return ["test-floors.json has no unity.{} entry; every Unity job needs a floor per test platform".format(job)], []
    problems, report = [], []
    listed = {"{}-results.xml".format(p) for p in platforms}
    if os.path.isdir(results_dir):
        for f in sorted(os.listdir(results_dir)):
            if f.endswith("-results.xml") and f not in listed:
                problems.append("{}: results for a platform test-floors.json does not list for unity.{} ({}); "
                                "add a floor for it".format(os.path.join(results_dir, f), job, ", ".join(sorted(platforms))))
    pinned_skipped_map = (floors.get("unitySkipped") or {}).get(job) or {}
    for platform, floor in sorted(platforms.items()):
        try:
            c = read_nunit(os.path.join(results_dir, "{}-results.xml".format(platform)))
        except ValueError as e:
            problems.append("{} {}: {}".format(job, platform, e))
            continue
        pinned_skipped = pinned_skipped_map.get(platform)
        suffix = ", expected skipped {}".format(pinned_skipped) if pinned_skipped is not None else ""
        report.append("{} {}: {} executed ({} passed, {} failed, {} inconclusive, {} skipped) (floor {}{})".format(
            job, platform, c["executed"], c["passed"], c["failed"], c["inconclusive"], c["skipped"], floor, suffix))
        if c["executed"] < floor:
            problems.append("{} {}: only {} tests executed, below the floor of {} in test-floors.json (skipped "
                            "or filtered tests do not count)".format(job, platform, c["executed"], floor))
        elif c["executed"] > floor + max_above or (floor == 0 and c["executed"] > 0):
            # A floor of 0 only stands for a platform that runs nothing (EditMode today); once it runs tests,
            # they need a real floor, or they could all disappear again unnoticed.
            why = ("more than {} above the floor of {}".format(max_above, floor) if floor
                   else "but the floor is 0, which only fits a platform that runs no tests")
            problems.append("{} {}: {} tests executed, {}. Raise unity.{}.{} in test-floors.json to {} in this PR, "
                            "so that losing these tests later is noticed (the new tests may come from PRs merged "
                            "earlier; any PR can raise it)".format(
                                job, platform, c["executed"], why, job, platform, c["executed"]))
        if pinned_skipped is not None and c["skipped"] != pinned_skipped:
            problems.append("{} {}: {} tests skipped, expected exactly {} in test-floors.json (unitySkipped.{}.{}; "
                            "a partial skip or unexpected skip change cannot pass)".format(
                                job, platform, c["skipped"], pinned_skipped, job, platform))
    return problems, report


def floor_for(spec, framework):
    floor = spec["minPassed"]
    if isinstance(floor, dict):
        return int({k.lower(): v for k, v in floor.items()}[framework.lower()])
    return int(floor)


def check(floors, trx_files):
    """Return (problems, report lines)."""
    projects = {name.lower(): (name, spec) for name, spec in floors["projects"].items()}
    max_above = int(floors.get("maxAboveFloor", DEFAULT_MAX_ABOVE_FLOOR))
    problems, seen, report = [], {}, []
    if not trx_files:
        problems.append("no TRX files found; did dotnet test run with --logger trx?")
    for path in trx_files:
        try:
            project, framework, counts = read_trx(path)
        except (ValueError, ET.ParseError) as e:
            problems.append(str(e))
            continue
        key = (project.lower(), framework.lower())
        if project.lower() not in projects:
            problems.append("{}: results for {} ({}) but test-floors.json has no entry for it".format(
                path, project, framework))
            continue
        name, spec = projects[project.lower()]
        if framework.lower() not in {f.lower() for f in spec["frameworks"]}:
            problems.append("{}: results for {} {}, a framework test-floors.json does not list for it ({})".format(
                path, name, framework, ", ".join(spec["frameworks"])))
            continue
        if key in seen:
            problems.append("{}: second result for {} {} (first: {})".format(path, project, framework, seen[key][0]))
            continue
        seen[key] = (path, counts)
    for lower, (name, spec) in sorted(projects.items()):
        for framework in spec["frameworks"]:
            floor = floor_for(spec, framework)
            hit = seen.get((lower, framework.lower()))
            if hit is None:
                problems.append("{} {}: no TRX result (the tests did not run for this framework)".format(name, framework))
                continue
            path, c = hit
            report.append("{} {}: {} passed, {} failed, {} executed (floor {})".format(
                name, framework, c["passed"], c["failed"], c["executed"], floor))
            if c["failed"] or c["error"] or c["timeout"] or c["aborted"]:
                problems.append("{} {}: {} failed / {} error / {} timeout / {} aborted".format(
                    name, framework, c["failed"], c["error"], c["timeout"], c["aborted"]))
            if c["passed"] > c["executed"]:
                problems.append("{} {}: the TRX counts {} passed but only {} executed; the result file is not "
                                "trustworthy".format(name, framework, c["passed"], c["executed"]))
            if c["passed"] < floor:
                problems.append("{} {}: only {} tests passed, below the floor of {} in test-floors.json".format(
                    name, framework, c["passed"], floor))
            elif c["executed"] < floor:
                problems.append("{} {}: only {} tests executed, below the floor of {} in test-floors.json (skipped "
                                "or not-run tests do not count)".format(name, framework, c["executed"], floor))
            elif c["passed"] > floor + max_above:
                problems.append("{} {}: {} tests passed, more than {} above the floor of {}. Raise minPassed for "
                                "{} {} in test-floors.json to {} in this PR, so that losing these tests later is "
                                "noticed (the new tests may come from PRs merged earlier; any PR can raise it)".format(
                                    name, framework, c["passed"], max_above, floor, name, framework, c["passed"]))
    return problems, report


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--floors", required=True)
    p.add_argument("--solution", help="also check that the solution's test projects match the floors")
    p.add_argument("--unity-job", help="Unity mode: the job's entry under 'unity' in the floors file")
    p.add_argument("--results-dir", help="Unity mode: the folder with the job's <platform>-results.xml files")
    p.add_argument("trx", nargs="*")
    args = p.parse_args(argv)
    try:
        with open(args.floors, encoding="utf-8") as fh:
            floors = json.load(fh, object_pairs_hook=unique_keys)
    except (OSError, ValueError) as e:
        print("::error title=Executed-test gate::cannot read {}: {}".format(args.floors, e))
        return 1
    structural = floor_problems(floors) + (unity_floor_problems(floors) if isinstance(floors, dict) else [])
    if structural:
        for problem in structural:
            print("::error title=Executed-test gate::{}".format(problem))
        print("check_test_counts: FAILED ({} problem(s))".format(len(structural)))
        return 1
    if args.unity_job or args.results_dir:
        if not (args.unity_job and args.results_dir) or args.trx or args.solution:
            p.error("--unity-job and --results-dir go together, without TRX files or --solution")
        problems, report = check_unity(floors, args.unity_job, args.results_dir)
        return finish(problems, report)
    trx = [f for f in args.trx if os.path.isfile(f)]
    problems, report = check(floors, trx)
    if args.solution:
        problems = check_solution(floors, args.solution) + problems
    return finish(problems, report)


def unique_keys(pairs):
    """json object_pairs_hook: a key given twice fails, instead of the last one silently winning."""
    seen = set()
    for key, _ in pairs:
        if key in seen:
            raise ValueError("duplicate key {!r}".format(key))
        seen.add(key)
    return dict(pairs)


def finish(problems, report):
    for line in report:
        print(line)
    for problem in problems:
        print("::error title=Executed-test gate::{}".format(problem))
    if problems:
        print("check_test_counts: FAILED ({} problem(s))".format(len(problems)))
        return 1
    print("check_test_counts: OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
