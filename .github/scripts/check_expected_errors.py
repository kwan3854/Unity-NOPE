#!/usr/bin/env python3
"""A build that must fail, and fail with exactly the errors its sources expect (#159).

Assets/Tests/BothDefines/BothDefinesCallSites.cs holds, under NOPE_AMBIGUITY_PROBE, the calls that C# cannot resolve
with NOPE_UNITASK and NOPE_AWAITABLE both defined, and since #81 the calls that bind an overload reserved for #105
(obsolete as an error). Each ends with a marker:
    // expect CS0121      the compiler must print this error, once, for this line (CS0619 likewise)
.NET CI builds dotnet/tests/NOPE.BothDefines with -p:NopeAmbiguityProbe=true and gives this script the log and the
build's exit code. It fails when
  - the build exited with 0 (it must fail; the exit code decides, not the log's wording, which depends on the locale);
  - an expected error is missing (a call that was ambiguous now binds: the table of Documentation~/async.md is out
    of date; or a call no longer binds a reserved overload);
  - any other error is printed: on another line, with another code on a marked line, a second error on a marked line
    (another column), an error without a code (MSBuild's `x.csproj(97,5): error : ...`, `MSBUILD : error : ...`),
    an error without a place (MSBuild, NuGet, `CSC : fatal error ...`), or an error in another file (a call that
    compiled before is now ambiguous too). Codes may mix case (NUnit1001);
  - the sources carry no marker at all.
MSBuild prints every error twice (in the build and in its summary): the same file, line, column and code count once.
A node prefix ("1>", printed from -v:normal up) is ignored, so the verbosity does not matter.
Two errors at different columns of one marked line are two errors, and the second one fails the check: each marked
line holds one call, so it must print exactly one error.

Usage: check_expected_errors.py --log build.log --build-exit-code N SOURCE [SOURCE ...]
Tests: python3 .github/scripts/test_check_expected_errors.py. Standard library only.
"""
import argparse
import os
import re
import sys

MARKER = re.compile(r"//\s*expect\s+(CS\d{4})\s*$")
CODE = r"[A-Za-z]+\d+"
# path(line[,col[,endLine,endCol]]): [fatal ]error [CODE]: message [project]
PLACED = re.compile(r"^\s*(?P<path>.+?)\((?P<line>\d+)(?:,(?P<col>\d+))?(?:,\d+,\d+)?\):\s*(?:fatal\s+)?error"
                    r"(?:\s+(?P<code>" + CODE + r"))?\s*:\s*(?P<msg>.*?)(?:\s+\[[^\]]*\])?\s*$")
# any other error line, with or without a code: "MSBUILD : error : ...", "CSC : fatal error CS2001: ...", "x : error NU1101: ..."
ANY_ERROR = re.compile(r"(?:^|[\s:>])error(?:\s+" + CODE + r")?\s*:")
NO_CODE = "(no code)"
NODE_PREFIX = re.compile(r"^\s*\d+>")


def norm(path):
    return os.path.normcase(os.path.realpath(path))


def expected_errors(sources):
    """{(path, line): code} of every marker in the sources."""
    out = {}
    for source in sources:
        with open(source, encoding="utf-8") as f:
            for number, text in enumerate(f, 1):
                m = MARKER.search(text.rstrip("\n"))
                if m:
                    out[(norm(source), number)] = m.group(1)
    return out


def printed_errors(log_lines):
    """({(path, line, col, code): message} in the order printed, [error lines without a place])."""
    placed, unplaced = {}, []
    for raw in log_lines:
        text = NODE_PREFIX.sub("", raw.rstrip("\r\n"))
        m = PLACED.match(text)
        if m:
            key = (norm(m.group("path")), int(m.group("line")), int(m.group("col") or 0), m.group("code") or NO_CODE)
            placed.setdefault(key, m.group("msg"))
        elif ANY_ERROR.search(text):
            unplaced.append(text.strip())
    return placed, unplaced


def check(log_lines, sources, build_exit_code):
    """The list of problems; empty when the build failed with exactly the expected errors."""
    expected = expected_errors(sources)
    placed, unplaced = printed_errors(log_lines)
    problems = []
    if not expected:
        problems.append("no '// expect CS....' marker in " + ", ".join(sources))
    if build_exit_code == 0:
        problems.append("the build exited with 0: it must fail with the expected errors")
    matched = set()
    for key in placed:
        path, line, _, code = key
        if expected.get((path, line)) == code and (path, line) not in matched:
            matched.add((path, line))
        else:
            problems.append("unexpected: {}({},{}): error {}: {}".format(path, line, key[2], code, placed[key]))
    for path, line in sorted(set(expected) - matched):
        problems.append("missing: {}({}) expects {}, the compiler did not print it".format(path, line, expected[(path, line)]))
    for text in unplaced:
        problems.append("unexpected error without a place: " + text)
    return problems, len(expected)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--log", required=True, help="output of the dotnet build that must fail")
    parser.add_argument("--build-exit-code", required=True, type=int, help="that build's exit code; 0 fails the check")
    parser.add_argument("sources", nargs="+", help="the sources that carry the '// expect CS....' markers")
    args = parser.parse_args(argv)
    with open(args.log, encoding="utf-8", errors="replace") as f:
        log_lines = f.readlines()
    problems, count = check(log_lines, args.sources, args.build_exit_code)
    if problems:
        for problem in problems:
            print("::error title=Expected errors::" + problem)
        return 1
    print("{} expected error(s), each printed, and no other error.".format(count))
    return 0


if __name__ == "__main__":
    sys.exit(main())
