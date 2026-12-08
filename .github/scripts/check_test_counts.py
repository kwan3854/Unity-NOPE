#!/usr/bin/env python3
"""Executed-test gate for the CoreCLR test projects (#76 item 9).

`dotnet test` passes as long as nothing fails, even when almost nothing ran (every test compiled out by an
#if, a filter that matches nothing, a test folder that lost its files). This reads the TRX files that
`dotnet test --logger trx` wrote and checks them against dotnet/tests/test-floors.json:

  - every listed project has exactly one result per listed target framework;
  - each of those results has at least `minPassed` passed tests and no failed ones;
  - every TRX belongs to a listed project (a new test project needs a floor).

Usage: check_test_counts.py --floors dotnet/tests/test-floors.json dotnet/TestResults/*.trx
Standard library only.
"""
import argparse
import json
import os
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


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


def check(floors, trx_files):
    """Return (problems, report lines)."""
    projects = {name.lower(): (name, spec) for name, spec in floors["projects"].items()}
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
    return problems, report


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--floors", required=True)
    p.add_argument("trx", nargs="*")
    args = p.parse_args(argv)
    with open(args.floors, encoding="utf-8") as fh:
        floors = json.load(fh)
    trx = [f for f in args.trx if os.path.isfile(f)]
    problems, report = check(floors, trx)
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
