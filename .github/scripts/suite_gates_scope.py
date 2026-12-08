#!/usr/bin/env python3
"""Whether the suite gates of a pull request measure mutation score and coverage (gates 2 to 4).

  suite_gates_scope.py --base HEAD^1 [--event pull_request] [--github-output FILE]

Stryker and coverlet run when the change touches what they measure or how: the runtime
(Packages/Unity-NOPE/Runtime), the tests (Assets/Tests), the .NET projects and tools (dotnet/), the
baseline (docs/testing/baseline.json), the comparison (check_baseline.py, this file) or the workflow.
Anything else (documentation, the Unity project settings, other workflows) cannot change a measured
number, so the job summary shows the baseline instead. A push or a manual run always measures.

The changed files are both sides of a rename (--no-renames: a test file moved out of Assets/Tests is a
deleted test), with paths as they are (core.quotePath=false, -z: a non-ASCII name is not quoted).

Prints the changed files and the decision, and writes measure=true|false to --github-output.
Standard library only.
"""
import argparse
import re
import subprocess
import sys

MEASURED = re.compile(r"^(Packages/Unity-NOPE/Runtime/|Assets/Tests/|dotnet/|docs/testing/baseline\.json$"
                      r"|\.github/scripts/(check_baseline|suite_gates_scope)\.py$|\.github/workflows/dotnet-ci\.yml$)")


def needs_measurement(paths):
    return any(MEASURED.match(p) for p in paths)


def changed_files(base, root="."):
    out = subprocess.run(["git", "-C", root, "-c", "core.quotePath=false", "diff", "--name-only", "--no-renames", "-z",
                          base, "HEAD", "--"], capture_output=True, check=True).stdout.decode("utf-8")
    return [path for path in out.split("\0") if path]


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--base", required=True)
    p.add_argument("--event", default="pull_request")
    p.add_argument("--github-output")
    p.add_argument("--root", default=".")
    args = p.parse_args(argv)
    if args.event != "pull_request":
        measure, why = True, "a {} run always measures".format(args.event)
    else:
        files = changed_files(args.base, args.root)
        print("\n".join(files))
        measure = needs_measurement(files)
        why = ("the change touches the runtime, the tests, the tools or the baseline" if measure
               else "this change touches no runtime, test or tool file")
    print("measure={} ({})".format(str(measure).lower(), why))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("measure={}\nwhy={}\n".format(str(measure).lower(), why))
    return 0


if __name__ == "__main__":
    sys.exit(main())
