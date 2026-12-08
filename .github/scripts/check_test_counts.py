#!/usr/bin/env python3
"""Executed-test gate for the CoreCLR test projects (#76 item 9, #115 items 3-5).

`dotnet test` passes as long as nothing fails, even when almost nothing ran (every test compiled out by an
#if, a filter that matches nothing, a test folder that lost its files, a test project nobody runs). This
reads the TRX files that `dotnet test --logger trx` wrote and checks them against
dotnet/tests/test-floors.json:

  - every listed project has exactly one result per listed target framework, and no result for a
    framework that is not listed;
  - each of those results has at least `minPassed` passed tests, no failed ones, and not more than
    `maxAboveFloor` passed tests above `minPassed` (so the floor is raised when tests are added);
  - every TRX belongs to a listed project (a new test project needs a floor);
  - with --solution: the test projects in the solution, the test projects on disk and the floors list
    the same projects, and each floor lists exactly the project's TargetFrameworks.

Usage: check_test_counts.py --floors dotnet/tests/test-floors.json --solution dotnet/NOPE.sln dotnet/TestResults/*.trx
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
SLN_PROJECT_RE = re.compile(r'^Project\("\{[^}]+\}"\)\s*=\s*"[^"]*",\s*"([^"]+\.csproj)"', re.M)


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
    """(is_test_project, [target frameworks]) of a .csproj, from the file itself."""
    with open(path, encoding="utf-8-sig") as fh:
        text = fh.read()
    is_test = bool(re.search(r"<IsTestProject>\s*true\s*</IsTestProject>", text, re.I)
                   or re.search(r'<PackageReference\s+Include="Microsoft\.NET\.Test\.Sdk"', text, re.I))
    m = re.search(r"<TargetFrameworks?>\s*([^<]+?)\s*</TargetFrameworks?>", text)
    frameworks = [f.strip() for f in m.group(1).split(";") if f.strip()] if m else []
    return is_test, frameworks


def solution_test_projects(solution):
    """{name: (path, frameworks)} for the test projects listed in the solution."""
    root = os.path.dirname(os.path.abspath(solution))
    with open(solution, encoding="utf-8-sig") as fh:
        rels = SLN_PROJECT_RE.findall(fh.read())
    out = {}
    for rel in rels:
        path = os.path.normpath(os.path.join(root, rel.replace("\\", "/")))
        is_test, frameworks = csproj_info(path)
        if is_test:
            out[os.path.splitext(os.path.basename(path))[0]] = (path, frameworks)
    return out


def disk_test_projects(root):
    """Paths of test .csproj files under root (bin/obj skipped)."""
    found = []
    for d, dirs, files in os.walk(root):
        dirs[:] = [x for x in dirs if x.lower() not in ("bin", "obj") and not x.startswith(".")]
        for f in files:
            if f.endswith(".csproj") and csproj_info(os.path.join(d, f))[0]:
                found.append(os.path.normpath(os.path.join(d, f)))
    return sorted(found)


def check_solution(floors, solution):
    """Problems where the solution, the disk and test-floors.json disagree about test projects."""
    problems = []
    listed = {name.lower(): (name, spec) for name, spec in floors["projects"].items()}
    in_sln = solution_test_projects(solution)
    by_lower = {n.lower(): (n, v) for n, v in in_sln.items()}
    for lower, (name, (path, frameworks)) in sorted(by_lower.items()):
        if lower not in listed:
            problems.append("{}: test project {} is in {} but test-floors.json has no entry for it".format(
                path, name, os.path.basename(solution)))
            continue
        declared = sorted(f.lower() for f in listed[lower][1]["frameworks"])
        if not frameworks:
            problems.append("{}: cannot read TargetFramework(s) from the project file".format(path))
        elif sorted(f.lower() for f in frameworks) != declared:
            problems.append("{}: targets {} but test-floors.json lists {}; every framework that runs needs a "
                            "floor".format(name, ";".join(frameworks), ";".join(listed[lower][1]["frameworks"])))
    for lower, (name, _spec) in sorted(listed.items()):
        if lower not in by_lower:
            problems.append("test-floors.json lists {} but {} has no such test project".format(
                name, os.path.basename(solution)))
    sln_paths = {v[0] for v in in_sln.values()}
    for path in disk_test_projects(os.path.dirname(os.path.abspath(solution))):
        if path not in sln_paths:
            problems.append("{}: test project on disk but not in {}; dotnet test {} would not run it".format(
                path, os.path.basename(solution), os.path.basename(solution)))
    return problems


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
        floor = int(spec["minPassed"])
        for framework in spec["frameworks"]:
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
            if c["passed"] < floor:
                problems.append("{} {}: only {} tests passed, below the floor of {} in test-floors.json".format(
                    name, framework, c["passed"], floor))
            elif c["passed"] > floor + max_above:
                problems.append("{} {}: {} tests passed, more than {} above the floor of {}; raise minPassed in "
                                "test-floors.json to {} so that losing these tests later is noticed".format(
                                    name, framework, c["passed"], max_above, floor, c["passed"]))
    return problems, report


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--floors", required=True)
    p.add_argument("--solution", help="also check that the solution's test projects match the floors")
    p.add_argument("trx", nargs="*")
    args = p.parse_args(argv)
    with open(args.floors, encoding="utf-8") as fh:
        floors = json.load(fh)
    trx = [f for f in args.trx if os.path.isfile(f)]
    problems, report = check(floors, trx)
    if args.solution:
        problems = check_solution(floors, args.solution) + problems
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
