#!/usr/bin/env python3
"""Gates 10 and 11 of docs/testing/test-architecture.md, section 10: what a Unity run contains; and the part of
gate 9 that the Unity runner misses.

  check_unity_test_set.py run --flavor unitask|awaitable --results-dir TestResults/<job> \
      --dotnet <NUnit XML of the .NET build of that flavor> --smoke dotnet/tests/unity-smoke-tests.json \
      [--legacy <NUnit XML of tests/NOPE.Tests>]
      In a Unity job, after its tests (unity-tests.yml).
      Gate 10, test-set equality: the tests in the job's NUnit XML (every <platform>-results.xml) are the
      tests of the .NET build of the same flavor (tests/NOPE.Tests for UniTask, tests/NOPE.Tests.Awaitable),
      except the category UnityOnly on the Unity side and DotnetOnly on the .NET side. A test that only
      one side compiles without that category fails: that is how 215 legacy tests went unnoticed (#52).
      --legacy (the Awaitable jobs): the legacy tests (outside NOPE.Tests.Suite) are compiled on .NET only in
      the UniTask build, tests/NOPE.Tests; tests/NOPE.Tests.Awaitable has the suite alone (#63). A legacy test
      that ran in an Awaitable Unity job passes when that build has it; the area PRs delete the legacy tests
      (test-architecture.md section 12), and with them this exception. A suite test gets no such exception.
      Every test in a results file counts, passed, failed or skipped; the executed-test floor
      (check_test_counts.py) counts what ran, gate 8 governs skips.
      Gate 11, smoke set: the run contains every smoke test of its flavor (the list in
      unity-smoke-tests.json), each passed, and no smoke test of the other flavor (that run compiled
      the wrong define).
      Fixture failures (gate 9): a suite that failed in its SetUp or TearDown fails the job. The Unity
      editor exits 0 when no test case failed, so a run whose UnobservedExceptionFixture fails its
      teardown (test-run result="Failed(Child)", failed="0") passed the test step of the Mono jobs: the
      seeded-leak run of #73 showed it. The IL2CPP player runner already failed such a run.

  check_unity_test_set.py sources --smoke dotnet/tests/unity-smoke-tests.json [--root DIR]
      In the .NET CI: the list names exactly the [UnityTest] methods of Assets/Tests/Suite/UnitySmoke, each
      under the flavor its name carries, so the list cannot drift from the sources and a removed smoke test
      fails here as well as in every Unity job.

Exit code 0 when the gate passes, 1 when it fails. Standard library only.
"""
import argparse
import json
import os
import re
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_suite_sources  # noqa: E402
import result_names  # noqa: E402

FLAVORS = {"unitask": "UniTask", "awaitable": "Awaitable"}
SMOKE_DIR = "Assets/Tests/Suite/UnitySmoke/"
SUITE = "NOPE.Tests.Suite."
UNITY_ONLY, DOTNET_ONLY = "UnityOnly", "DotnetOnly"


def read_smoke(path):
    with open(path, encoding="utf-8") as fh:
        data = json.load(fh, object_pairs_hook=unique_keys)
    problems = []
    for flavor in FLAVORS:
        names = data.get(flavor)
        if not isinstance(names, list) or not all(isinstance(n, str) and n for n in names):
            problems.append("{}: '{}' must be a list of full test names".format(path, flavor))
    return data, problems


def unique_keys(pairs):
    keys = [k for k, _ in pairs]
    dupes = {k for k in keys if keys.count(k) > 1}
    if dupes:
        raise ValueError("duplicate key(s) {}".format(sorted(dupes)))
    return dict(pairs)


def smoke_from_sources(root):
    """{flavor: set of full names} of the [UnityTest] methods in Suite/UnitySmoke, and problems."""
    found = {f: set() for f in FLAVORS}
    problems = []
    for rel in check_suite_sources.git_files(root, [SMOKE_DIR]):
        if not rel.endswith(".cs"):
            continue
        code = check_suite_sources.strip_code(check_suite_sources.read(root, rel))
        namespace = re.search(r"\bnamespace\s+([\w.]+)", code)
        for m in check_suite_sources.METHOD.finditer(code):
            if "UnityTest" not in check_suite_sources.attribute_names(m.group("attrs")):
                continue
            classes = re.findall(r"\bclass\s+(\w+)", code[:m.start()])
            name = "{}.{}.{}".format(namespace.group(1) if namespace else "", classes[-1] if classes else "", m.group("name"))
            flavors = [f for f, token in FLAVORS.items() if token in m.group("name").split("_")]
            if len(flavors) != 1:
                problems.append("{}: smoke test {} must name exactly one flavor (_UniTask_ or _Awaitable_)".format(rel, name))
                continue
            found[flavors[0]].add(name)
    return found, problems


def check_sources(root, smoke):
    found, problems = smoke_from_sources(root)
    for flavor in FLAVORS:
        listed = set(smoke[flavor])
        for name in sorted(found[flavor] - listed):
            problems.append("{} is a {} smoke test in Suite/UnitySmoke but unity-smoke-tests.json does not list it "
                            "under '{}'; add it, so that every Unity job checks it ran".format(name, FLAVORS[flavor], flavor))
        for name in sorted(listed - found[flavor]):
            problems.append("unity-smoke-tests.json lists {} under '{}', but Suite/UnitySmoke has no such [UnityTest]. "
                            "A smoke test is removed only on purpose: remove it from the list in the same PR "
                            "(the job summary flags it)".format(name, flavor))
    report = ["smoke set: {} UniTask, {} Awaitable".format(len(found["unitask"]), len(found["awaitable"]))]
    return problems, report


def unity_results(results_dir):
    """({name: TestCase} over every <platform>-results.xml of a job, problems, fixture failures)."""
    if not os.path.isdir(results_dir):
        return {}, ["{}: no results folder (the tests did not run)".format(results_dir)], []
    cases, problems, fixtures = {}, [], []
    files = sorted(f for f in os.listdir(results_dir) if f.endswith("-results.xml"))
    if not files:
        problems.append("{}: no <platform>-results.xml".format(results_dir))
    for f in files:
        path = os.path.join(results_dir, f)
        try:
            for name, case in result_names.read_nunit(path).items():
                cases[result_names.normalize(name)] = case
            fixtures += fixture_failures(path)
        except Exception as e:  # noqa: BLE001 - a truncated file (ET.ParseError) must give a message, not a traceback
            problems.append("{}: {}".format(path, e))
    return cases, problems, fixtures


def fixture_failures(path):
    """Suites that failed in their own SetUp or TearDown (site), not through a child test."""
    failures = []
    for suite in ET.parse(path).getroot().iter("test-suite"):
        if suite.get("result") == "Failed" and suite.get("site") not in (None, "Child"):
            lines = [line.strip() for line in (suite.findtext("failure/message") or "").splitlines() if line.strip()]
            # NUnit puts "One or more child tests were ignored" first when a child was skipped; the line that
            # names the failure starts with the site ("TearDown : ...").
            first = next((line for line in lines if line.startswith(suite.get("site") + " :")), lines[0] if lines else "(no message)")
            first = first.rstrip(":")
            failures.append("{}: {} {} failed in its {}: {}".format(
                os.path.basename(path), suite.get("type"), suite.get("fullname"), suite.get("site"), first))
    return failures


def read_list(path):
    return {result_names.normalize(n): c for n, c in result_names.read_nunit(path).items()}


def check_run(flavor, results_dir, dotnet_path, smoke, legacy_path=None):
    unity, problems, fixtures = unity_results(results_dir)
    try:
        dotnet = read_list(dotnet_path)
        legacy = read_list(legacy_path) if legacy_path else {}
    except Exception as e:  # noqa: BLE001
        return problems + ["cannot read the .NET test lists: {}".format(e)], []
    if problems:
        return problems, []

    # Gate 9: the editor exits 0 when only a fixture's teardown failed.
    for failure in fixtures:
        problems.append("gate 9: {}. The Unity runner passes a run in which no test case failed; this step "
                        "fails it".format(failure))

    # Gate 10.
    unity_set = {n for n, c in unity.items() if UNITY_ONLY not in c.categories}
    dotnet_set = {n for n, c in dotnet.items() if DOTNET_ONLY not in c.categories}
    legacy_matched = {n for n in unity_set - dotnet_set
                      if not n.startswith(SUITE) and n in legacy and DOTNET_ONLY not in legacy[n].categories}
    for name in sorted(unity_set - dotnet_set - legacy_matched):
        problems.append("gate 10: {} ran in Unity but the .NET {} build has no such test. A test that only Unity "
                        "compiles needs [Category(\"UnityOnly\")]".format(name, FLAVORS[flavor]))
    for name in sorted(dotnet_set - unity_set):
        problems.append("gate 10: {} is in the .NET {} build but not in this Unity run. A test that only .NET "
                        "compiles needs [Category(\"DotnetOnly\")]; otherwise Unity does not compile or run it"
                        .format(name, FLAVORS[flavor]))
    for name in sorted(n for n, c in unity.items() if DOTNET_ONLY in c.categories):
        problems.append("gate 10: {} has the category DotnetOnly but ran in Unity".format(name))
    for name in sorted(n for n, c in dotnet.items() if UNITY_ONLY in c.categories):
        problems.append("gate 10: {} has the category UnityOnly but ran on .NET".format(name))

    # Gate 11.
    other = [f for f in FLAVORS if f != flavor][0]
    for name in smoke[flavor]:
        case = unity.get(name)
        if case is None:
            problems.append("gate 11: the {} smoke test {} is not in this run".format(FLAVORS[flavor], name))
        elif case.result != "Passed":
            problems.append("gate 11: the {} smoke test {} did not pass ({})".format(FLAVORS[flavor], name, case.result))
    for name in smoke[other]:
        if name in unity:
            problems.append("gate 11: {} is a smoke test of the {} flavor; this {} run compiled the wrong define"
                            .format(name, FLAVORS[other], FLAVORS[flavor]))

    report = ["gate 10: {} tests in Unity ({} UnityOnly), {} in the .NET {} build ({} DotnetOnly)".format(
        len(unity), len(unity) - len(unity_set), len(dotnet), FLAVORS[flavor], len(dotnet) - len(dotnet_set)),
        "gate 11: {} {} smoke test(s) expected".format(len(smoke[flavor]), FLAVORS[flavor])]
    if legacy_path:
        report.insert(1, "gate 10: {} legacy test(s) outside the suite ran in Unity and are in the .NET UniTask build, "
                         "which alone compiles the legacy tests (--legacy)".format(len(legacy_matched)))
    return problems, report


def finish(title, problems, report):
    for line in report:
        print(line)
    for problem in problems:
        print("::error title={}::{}".format(title, problem))
    print("{}: {}".format(title, "FAILED ({} problem(s))".format(len(problems)) if problems else "OK"))
    return 1 if problems else 0


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="command", required=True)
    run = sub.add_parser("run")
    run.add_argument("--flavor", required=True, choices=sorted(FLAVORS))
    run.add_argument("--results-dir", required=True)
    run.add_argument("--dotnet", required=True)
    run.add_argument("--smoke", required=True)
    run.add_argument("--legacy", help="NUnit XML of tests/NOPE.Tests: the legacy tests the Awaitable .NET build lacks")
    src = sub.add_parser("sources")
    src.add_argument("--smoke", required=True)
    src.add_argument("--root", default=".")
    args = p.parse_args(argv)
    try:
        smoke, problems = read_smoke(args.smoke)
    except (OSError, ValueError) as e:
        smoke, problems = None, ["{}: {}".format(args.smoke, e)]
    if args.command == "sources":
        title = "Gate 11 (smoke set sources)"
        if problems:
            return finish(title, problems, [])
        return finish(title, *check_sources(os.path.abspath(args.root), smoke))
    # No comma: a workflow command ends the title at the first comma.
    title = "Gates 9 to 11 ({} run)".format(FLAVORS[args.flavor])
    if problems:
        return finish(title, problems, [])
    return finish(title, *check_run(args.flavor, args.results_dir, args.dotnet, smoke, args.legacy))


if __name__ == "__main__":
    sys.exit(main())
