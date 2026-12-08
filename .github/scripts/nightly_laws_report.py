#!/usr/bin/env python3
"""Report of one run of the law tests with a random seed (.github/workflows/nightly-laws.yml, #71).

`dotnet test` passes when its filter matches no test, so the nightly run cannot trust its exit code alone. This reads
the TRX files that `dotnet test --logger trx` wrote for Assets/Tests/Suite/Laws and counts the laws in that folder
(its [Test] attributes). It fails when:

  - there is no TRX file, or a TRX file has no counters;
  - fewer or more tests ran than the folder has laws (a filter that matches nothing or too little, a renamed
    namespace, a law that was compiled out);
  - a test did not pass.

It always writes a Markdown report: the seed and the number of cases, every failing law with the first line of its
message (which names the seed, the case index and the inputs, functions as source text), how to reproduce the run,
and the procedure that turns a counterexample into a fixed regression case (docs/testing/test-architecture.md,
section 7). The workflow puts it in the job summary and, for a scheduled run that failed, in the failure issue.

Usage: nightly_laws_report.py --trx-dir dotnet/TestResults --laws-dir Assets/Tests/Suite/Laws \\
           --seed 0x1234 --cases 5000 --run-url URL --out report.md
Standard library only.
"""
import argparse
import os
import re
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
TEST_ATTRIBUTE = re.compile(r"^\s*\[Test\]\s*$", re.MULTILINE)
FILTER = "FullyQualifiedName~NOPE.Tests.Suite.Laws."
MESSAGE_LIMIT = 2000


def count_laws(laws_dir):
    """The number of [Test] attributes in the .cs files under laws_dir: one per law."""
    count = 0
    for folder, _, files in os.walk(laws_dir):
        for name in sorted(files):
            if name.endswith(".cs"):
                with open(os.path.join(folder, name), encoding="utf-8") as source:
                    count += len(TEST_ATTRIBUTE.findall(source.read()))
    return count


def read_trx(path):
    """(counters, failures) of one TRX file; failures are (test name, outcome, first line of the message)."""
    root = ET.parse(path).getroot()
    counters = root.find("t:ResultSummary/t:Counters", NS)
    if counters is None:
        raise ValueError("{}: no ResultSummary/Counters".format(path))
    numbers = {key: int(counters.get(key, "0")) for key in ("total", "executed", "passed", "failed")}
    failures = []
    for result in root.iter("{%s}UnitTestResult" % NS["t"]):
        outcome = result.get("outcome")
        if outcome == "Passed":
            continue
        message = result.find("t:Output/t:ErrorInfo/t:Message", NS)
        text = (message.text or "").strip() if message is not None else ""
        first = text.splitlines()[0] if text else "(no message)"
        if len(first) > MESSAGE_LIMIT:
            first = first[:MESSAGE_LIMIT] + " …"
        failures.append((result.get("testName", "?").split(".")[-1], outcome, first))
    return numbers, failures


def reproduce_command(seed, cases):
    return 'NOPE_TEST_SEED={} NOPE_TEST_CASES={} dotnet test tests/NOPE.Tests.Plain -c Release -f net9.0 --filter "{}"'.format(
        seed, cases, FILTER)


def report(trx_paths, laws, seed, cases, run_url):
    """(problems, markdown) for the TRX files of one run and the number of laws in the folder."""
    problems = []
    totals = {"total": 0, "executed": 0, "passed": 0, "failed": 0}
    failures = []
    if laws == 0:
        problems.append("no law found in Assets/Tests/Suite/Laws")
    if not trx_paths:
        problems.append("no TRX file: the law tests did not run")
    for path in trx_paths:
        try:
            numbers, failed = read_trx(path)
        except (ET.ParseError, ValueError, OSError) as error:
            problems.append("unreadable TRX file {}: {}".format(os.path.basename(path), error))
            continue
        for key in totals:
            totals[key] += numbers[key]
        failures.extend(failed)
    if trx_paths and totals["executed"] != laws:
        problems.append("{} test(s) ran, but Suite/Laws has {} law(s): the filter `{}` must select every law".format(
            totals["executed"], laws, FILTER))
    if failures:
        problems.append("{} law(s) did not pass".format(len(failures)))
    elif totals["passed"] != totals["executed"]:
        problems.append("{} of {} executed test(s) passed".format(totals["passed"], totals["executed"]))

    lines = [
        "### Law tests with a random seed: {}".format("FAILED" if problems else "passed"),
        "",
        "- Seed: `NOPE_TEST_SEED={}`".format(seed),
        "- Cases per law: `NOPE_TEST_CASES={}`".format(cases),
        "- Laws in `Assets/Tests/Suite/Laws`: {}; executed: {}; passed: {}; failed: {}".format(
            laws, totals["executed"], totals["passed"], totals["failed"]),
        "- Run: {}".format(run_url),
    ]
    if problems:
        lines += ["", "#### Problems", ""] + ["- " + problem for problem in problems]
    if failures:
        lines += ["", "#### Failing laws", ""]
        for name, outcome, message in failures:
            lines += ["- `{}` ({})".format(name, outcome), "", "  ```text", "  " + message, "  ```"]
    lines += [
        "",
        "#### Reproduce",
        "",
        "In `dotnet/`:",
        "",
        "```sh",
        reproduce_command(seed, cases),
        "```",
        "",
        "#### Regression case (docs/testing/test-architecture.md, section 7)",
        "",
        "1. Reproduce the failure and decide what is wrong. A defect of the runtime gets its own issue (`bug`, or "
        "`breaking-change` and `needs-approval`); a wrong law or generator is fixed in the test.",
        "2. Add a fixed regression case: a `[Test]` next to the law, named after it with the issue number, that runs the "
        "property's body on the printed inputs as literals (a generated function as "
        "`new NamedFunc<int, int>(\"x => x * 3 + 1\", x => x * 3 + 1)`). The law keeps its default seed and checksum.",
        "3. Close this issue from the pull request that adds the case.",
    ]
    return problems, "\n".join(lines) + "\n"


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--trx-dir", required=True)
    parser.add_argument("--laws-dir", required=True)
    parser.add_argument("--seed", required=True)
    parser.add_argument("--cases", required=True)
    parser.add_argument("--run-url", required=True)
    parser.add_argument("--out", required=True)
    args = parser.parse_args(argv)

    trx_paths = []
    if os.path.isdir(args.trx_dir):
        trx_paths = sorted(os.path.join(args.trx_dir, name) for name in os.listdir(args.trx_dir) if name.endswith(".trx"))
    laws = count_laws(args.laws_dir)
    problems, markdown = report(trx_paths, laws, args.seed, args.cases, args.run_url)
    with open(args.out, "w", encoding="utf-8") as out:
        out.write(markdown)
    for problem in problems:
        print("::error title=Nightly laws::" + problem)
    print("nightly laws: {} law(s), {}".format(laws, "FAILED" if problems else "OK"))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
