#!/usr/bin/env python3
"""A build that must fail, and fail with exactly the errors its sources expect (#159).

Assets/Tests/BothDefines/BothDefinesCallSites.cs holds, under NOPE_AMBIGUITY_PROBE, the calls that C# cannot resolve
with NOPE_UNITASK and NOPE_AWAITABLE both defined. Each ends with a marker:
    // expect CS0121      the compiler must print this error for this line
.NET CI builds dotnet/tests/NOPE.BothDefines with -p:NopeAmbiguityProbe=true and gives this script the log. It fails when
  - an expected error is missing (a call that was ambiguous now binds: the README's table is out of date);
  - any other error is printed: another line, another code on a marked line, an error without a place (MSBuild,
    NuGet), or an error in another file (a call that compiled before is now ambiguous too);
  - the sources carry no marker at all, or the log says the build succeeded.
MSBuild prints every error twice (in the build and in its summary); the same place and code count once.

Usage: check_expected_errors.py --log build.log SOURCE [SOURCE ...]
Tests: python3 .github/scripts/test_check_expected_errors.py. Standard library only.
"""
import argparse
import os
import re
import sys

MARKER = re.compile(r"//\s*expect\s+(CS\d{4})\s*$")
PLACED = re.compile(r"^\s*(?P<path>.+?)\((?P<line>\d+),(?P<col>\d+)(?:,\d+,\d+)?\):\s*error\s+(?P<code>[A-Z]+\d+)\s*:\s*(?P<msg>.*?)(?:\s+\[[^\]]*\])?\s*$")
ANY_ERROR = re.compile(r"(?:^|[\s:])error\s+[A-Z]+\d+\s*:")


def norm(path):
    return os.path.normcase(os.path.realpath(path))


def expected_errors(sources):
    """{(path, line, code)} of every marker in the sources."""
    out = set()
    for source in sources:
        with open(source, encoding="utf-8") as f:
            for number, text in enumerate(f, 1):
                m = MARKER.search(text.rstrip("\n"))
                if m:
                    out.add((norm(source), number, m.group(1)))
    return out


def printed_errors(log_lines):
    """({(path, line, code): message}, [error lines without a place])."""
    placed, unplaced = {}, []
    for raw in log_lines:
        text = raw.rstrip("\n")
        m = PLACED.match(text)
        if m:
            placed.setdefault((norm(m.group("path")), int(m.group("line")), m.group("code")), m.group("msg"))
        elif ANY_ERROR.search(text):
            unplaced.append(text.strip())
    return placed, unplaced


def check(log_lines, sources):
    """The list of problems; empty when the build failed with exactly the expected errors."""
    expected = expected_errors(sources)
    placed, unplaced = printed_errors(log_lines)
    problems = []
    if not expected:
        problems.append("no '// expect CS....' marker in " + ", ".join(sources))
    if any(re.search(r"\bBuild succeeded\b", line) for line in log_lines):
        problems.append("the log says the build succeeded: it must fail with the expected errors")
    for path, line, code in sorted(expected - set(placed)):
        problems.append("missing: {}({}) expects {}, the compiler did not print it".format(path, line, code))
    for key in sorted(set(placed) - expected):
        path, line, code = key
        problems.append("unexpected: {}({}): error {}: {}".format(path, line, code, placed[key]))
    for text in unplaced:
        problems.append("unexpected error without a place: " + text)
    return problems, len(expected)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--log", required=True, help="output of the dotnet build that must fail")
    parser.add_argument("sources", nargs="+", help="the sources that carry the '// expect CS....' markers")
    args = parser.parse_args(argv)
    with open(args.log, encoding="utf-8", errors="replace") as f:
        log_lines = f.readlines()
    problems, count = check(log_lines, args.sources)
    if problems:
        for problem in problems:
            print("::error title=Expected errors::" + problem)
        return 1
    print("{} expected error(s), each printed, and no other error.".format(count))
    return 0


if __name__ == "__main__":
    sys.exit(main())
