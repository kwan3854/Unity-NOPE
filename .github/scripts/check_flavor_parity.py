#!/usr/bin/env python3
"""Gate 6 of docs/testing/test-architecture.md, section 10: flavor parity.

Every test of the new suite (namespace NOPE.Tests.Suite) that names a flavor has a twin in the other build:
X_UniTask_Y in the UniTask build (tests/NOPE.Tests) needs X_Awaitable_Y in the Awaitable build
(tests/NOPE.Tests.Awaitable), and the other way round. A test names a flavor when its class name contains
UniTask or Awaitable (UniTaskDriverTests, ManualUniTaskTests), or when its method name has the flavor as one of
its parts (Map_UniTask_PendingSource). The twin has the same name with every UniTask replaced by Awaitable
(and arguments compared as written).

A test that exists in one flavor on purpose is listed in the exceptions file, one full test name per line,
followed by #<issue> and the reason. A listed test that now has a twin, or that no longer exists, fails too:
the list only holds what is true today. Adding a line is lowering the gate; the job summary shows it.

Usage: check_flavor_parity.py --unitask NOPE.Tests.trx --awaitable NOPE.Tests.Awaitable.trx \
           --exceptions dotnet/tests/flavor-parity-exceptions.txt
Input files are TRX or NUnit 3 XML of each build (one target framework). Standard library only.
"""
import argparse
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import result_names  # noqa: E402

SUITE = "NOPE.Tests.Suite."
FLAVORS = ("UniTask", "Awaitable")
LINE = re.compile(r"^(?P<name>\S+)\s+#(?P<issue>\d+)\b(?P<reason>.*)$")


def has_flavor(name):
    base = name.split("(", 1)[0]
    cls, _, method = base.rpartition(".")
    short = cls.rpartition(".")[2]
    return any(f in short for f in FLAVORS) or any(f in method.split("_") for f in FLAVORS)


def twin_key(name):
    return re.sub("|".join(FLAVORS), "{flavor}", name)


def read_exceptions(path):
    entries, problems = {}, []
    with open(path, encoding="utf-8") as fh:
        for number, raw in enumerate(fh, 1):
            line = raw.strip()
            if not line or line.startswith("//"):
                continue
            m = LINE.match(line)
            if not m or not m.group("reason").strip():
                problems.append("{}:{}: expected '<full test name> #<issue> <reason>'".format(path, number))
                continue
            if m.group("name") in entries:
                problems.append("{}:{}: {} is listed twice".format(path, number, m.group("name")))
            entries[m.group("name")] = (number, int(m.group("issue")))
    return entries, problems


def check(unitask, awaitable, exceptions):
    """(problems, report) for the suite tests of both builds."""
    builds = {}
    for flavor, cases in (("UniTask", unitask), ("Awaitable", awaitable)):
        builds[flavor] = {twin_key(n): n for n in cases if n.startswith(SUITE) and has_flavor(n)}
    problems, unmatched = [], []
    for flavor, other in (("UniTask", "Awaitable"), ("Awaitable", "UniTask")):
        for key, name in sorted(builds[flavor].items()):
            if key not in builds[other]:
                unmatched.append(name)
                if name not in exceptions:
                    problems.append("{} (in the {} build) has no {} twin {}. Add the twin, or list the test in the "
                                    "exceptions file with the issue that explains why".format(
                                        name, flavor, other, key.replace("{flavor}", other)))
    for name, (line, issue) in sorted(exceptions.items(), key=lambda kv: kv[1][0]):
        if name not in unmatched:
            why = "now has a twin" if any(name in b.values() for b in builds.values()) else "no longer exists"
            problems.append("exceptions file line {}: {} {}; remove the line".format(line, name, why))
    matched = sum(1 for key in builds["UniTask"] if key in builds["Awaitable"])
    report = ["flavor parity: {} twins, {} tests in one flavor ({} listed as exceptions)".format(
        matched, len(unmatched), len(exceptions))]
    return problems, report


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--unitask", required=True)
    p.add_argument("--awaitable", required=True)
    p.add_argument("--exceptions", required=True)
    args = p.parse_args(argv)
    try:
        unitask = result_names.read(args.unitask)
        awaitable = result_names.read(args.awaitable)
        exceptions, problems = read_exceptions(args.exceptions)
    except (OSError, ValueError) as e:
        print("::error title=Gate 6 (flavor parity)::{}".format(e))
        return 1
    if not problems:
        problems, report = check(unitask, awaitable, exceptions)
    else:
        report = []
    for line in report:
        print(line)
    for problem in problems:
        print("::error title=Gate 6 (flavor parity)::{}".format(problem))
    print("Gate 6 (flavor parity): {}".format("FAILED ({} problem(s))".format(len(problems)) if problems else "OK"))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
