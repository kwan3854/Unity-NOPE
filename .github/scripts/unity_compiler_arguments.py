#!/usr/bin/env python3
"""Adds an additional compiler argument to a Unity project, for one run.

    python3 .github/scripts/unity_compiler_arguments.py --project-settings ProjectSettings/ProjectSettings.asset \
        --target Standalone --add=-optimize+

Why it exists (#72): game-ci/unity-test-runner always starts the editor with -enableCodeCoverage
-debugCodeOptimization, so a -releaseCodeOptimization in customParameters has no effect, and the editor compiles
C# without optimizations. Every async method then allocates its state machine and the allocation suite fails.
The Mono jobs of unity-tests.yml therefore add -optimize+ to the additional compiler arguments of the checkout
before the editor starts: the C# compiler takes the last -optimize option, the one Unity appends from this
setting. Locally scripts/test-mono passes -releaseCodeOptimization instead and needs no change of the project.

The change is made in the working copy of the job only; nothing is committed, and the setting belongs to the
test project, not to the package.

Exit code: 0 when the argument is present afterwards (added, or already there), 1 when the file does not have
the shape this script knows; it does not guess.
"""
import argparse
import re
import sys

KEY = "additionalCompilerArguments"


class ShapeError(Exception):
    """The settings file does not look as expected."""


def add_argument(text, target, argument):
    """Returns (new_text, changed). Raises ShapeError for a file this script does not understand."""
    newline = "\r\n" if "\r\n" in text else "\n"
    lines = text.split(newline)
    found = [i for i, line in enumerate(lines) if re.match(r"^\s*" + KEY + r":", line)]
    if len(found) != 1:
        raise ShapeError("expected exactly one '%s:' line, found %d" % (KEY, len(found)))
    start = found[0]
    indent, rest = re.match(r"^(\s*)" + KEY + r":(.*)$", lines[start]).groups()
    entry, item = indent + "  ", indent + "  - "

    if rest.strip() == "{}":
        lines[start:start + 1] = [indent + KEY + ":", entry + target + ":", item + argument]
        return newline.join(lines), True
    if rest.strip():
        raise ShapeError("unexpected value after '%s:': %r" % (KEY, rest.strip()))

    # The block: every following line that is indented deeper than the key.
    end = start + 1
    while end < len(lines) and lines[end].startswith(entry):
        end += 1

    for i in range(start + 1, end):
        if lines[i] == entry + target + ":":
            last = i
            while last + 1 < end and lines[last + 1].startswith(item):
                last += 1
                if lines[last][len(item):].strip() == argument:
                    return text, False
            lines.insert(last + 1, item + argument)
            return newline.join(lines), True
        if lines[i].startswith(entry + target + ":"):
            raise ShapeError("unexpected value for the target %s: %r" % (target, lines[i].strip()))

    lines[end:end] = [entry + target + ":", item + argument]
    return newline.join(lines), True


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--project-settings", required=True, help="path of ProjectSettings/ProjectSettings.asset")
    parser.add_argument("--target", required=True, help="named build target, for example Standalone")
    parser.add_argument("--add", required=True, help="the compiler argument; write --add=-optimize+")
    args = parser.parse_args(argv)

    with open(args.project_settings, "r", encoding="utf-8", newline="") as handle:
        text = handle.read()
    try:
        updated, changed = add_argument(text, args.target, args.add)
    except ShapeError as error:
        print("::error title=Additional compiler arguments::%s: %s" % (args.project_settings, error))
        return 1
    if changed:
        with open(args.project_settings, "w", encoding="utf-8", newline="") as handle:
            handle.write(updated)
    print("%s: %s %s for %s" % (args.project_settings, "added" if changed else "already has", args.add, args.target))
    return 0


if __name__ == "__main__":
    sys.exit(main())
