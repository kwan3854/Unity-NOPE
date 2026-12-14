#!/usr/bin/env python3
"""Retry a code-size player build once only when il2cpp or UnityLinker segfaults before a size table exists (#328).

The code-size jobs of .github/workflows/code-size.yml (Code size, IL2CPP players; Code size, stripped players)
sometimes fail because `il2cpp --convert-to-cpp` or `UnityLinker` dies with SIGSEGV (exit code 139, "Segmentation
fault (core dumped)") inside Bee during BuildPipeline.BuildPlayer. Every other failure stays red at once: a C# compile
error, a real Unity/Bee build error, a size over budget, a crash after the size table exists, or a second segfault on
the retry.

  code_size_retry.py check --build NAME --log PATH [--exit-code CODE]
                           [--tables-dir DIR] [--keep-dir DIR] [--github-output FILE]
      After a failed game-ci/unity-builder step. Writes retry=true and reason=<why> to FILE only when:
        - no size table (sizes-*.json or stripped-*.json) exists in --tables-dir;
        - the log does not show a C# compile error; and
        - the log shows `il2cpp --convert-to-cpp` or `UnityLinker` failing with exit 139 or "Segmentation fault", OR
          the Unity process itself exited with 139 without reaching a clean build failure or another tool's Bee error.
      Otherwise writes retry=false and reason= (empty), so nothing runs again. When retrying, copies --log into
      --keep-dir as <NAME>.segfault-1.log (if --keep-dir is given) and renames --log to <stem>.segfault-1<ext> so the
      retry starts with no stale log and the crashed build's log stays in the uploaded artifact.

  code_size_retry.py verdict --build NAME --first OUTCOME [--retry-requested FLAG] [--reason TEXT]
                             [--retry OUTCOME] [--log PATH] [--summary FILE]
      After the build step and its single retry step. Fails closed when:
        - --first is neither 'success' nor 'failure';
        - --first is 'failure' and no retry was requested (a compile error, real build error, or crash after a table);
        - a retry was requested without a recorded crash reason, or did not finish with 'success' (including a second
          segfault, a real error on retry, or a skipped/cancelled retry);
        - any step outcome or flag is unexpected (e.g. a retry ran when the first build passed);
        - the build passed, --log is given, and that file (the log `check` reads) is missing or does not record the
          build: no "[Log] RegressionPlayerBuild: <config> <variant>: Succeeded in ..." entry, as BuildLogCapture
          writes it. Every crash seen so far ended Unity with exit code 1, so the log is the only thing `check` can
          tell a segfault by; a passing build proves on every run that -regressionBuildLog writes it where `check`
          looks, and in the form `check` parses.
      When a retry happened, prints a ::warning:: annotation and appends the build name, crash reason, and outcome to
      --summary ($GITHUB_STEP_SUMMARY).

Standard library only.
"""
import argparse
import os
import re
import shutil
import sys

TIMESTAMP_RE = re.compile(r"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?Z\s?")
LOG_PREFIX_RE = re.compile(r"^\[(?:BuildReport:)?(?:Error|Warning|Log|Assert|Exception)\]\s+")
COMPILE_ERROR_RE = re.compile(r"(?:\berror CS\d{4}:|^Scripts have compiler errors\.?$)")
IL2CPP_CMD_RE = re.compile(
    r'^(?:"[^"]*[\\/]|[^"\s]*[\\/]|")?il2cpp(?:\.exe)?"?\s+(?:.*\s)?--convert-to-cpp(?:\s|$)'
)
UNITY_LINKER_CMD_RE = re.compile(r'^(?:"[^"]*[\\/]|[^"\s]*[\\/]|")?UnityLinker(?:\.exe)?"?(?:\s+|$)')
MANAGED_STRIPPED_FAIL_RE = re.compile(r"^Building Library/Bee/artifacts/.+/ManagedStripped failed with output:\s*$")
EXIT_139_RE = re.compile(r"^139(?:\s*\(Segmentation fault\)|\s*$)")
EXIT_INT_RE = re.compile(r"^(-?\d+)(?:\s|\(|$)")
SEGFAULT_RE = re.compile(r"^Segmentation fault\b")
BEE_NODE_RE = re.compile(r"^\[\s*(?:\d+/\d+|BUSY)\b")
SIZE_TABLE_RE = re.compile(r"^(?:sizes|stripped)-.+\.json$")
# RegressionPlayerBuild's Debug.Log after each variant's build, as BuildLogCapture writes it ("[Log] " + condition).
BUILD_LOG_SUCCESS_RE = re.compile(r"^\[Log\] RegressionPlayerBuild: \S+ \S+: Succeeded in \d+ s -> \S")


def _normalize_lines(text):
    """Return [(is_new_log_entry, clean_line)] with GitHub timestamps and RegressionPlayerBuild log prefixes stripped."""
    out = []
    for raw in (text or "").splitlines():
        line = TIMESTAMP_RE.sub("", raw.rstrip("\r"))
        m = LOG_PREFIX_RE.match(line)
        if m:
            out.append((True, line[m.end():].strip()))
        else:
            out.append((False, line.strip()))
    return out


def match_tool(line, include_managed_stripped=False):
    """Return 'il2cpp --convert-to-cpp' or 'UnityLinker' if line invokes that tool, else None."""
    if IL2CPP_CMD_RE.match(line):
        return "il2cpp --convert-to-cpp"
    if UNITY_LINKER_CMD_RE.match(line):
        return "UnityLinker"
    if include_managed_stripped and MANAGED_STRIPPED_FAIL_RE.match(line):
        return "UnityLinker"
    return None


def parse_exit_code(value):
    """Parse an integer exit code (None when empty or not an integer)."""
    if value is None:
        return None
    if isinstance(value, bool):
        return None
    if isinstance(value, int):
        return value
    s = str(value).strip()
    if not s:
        return None
    try:
        return int(s)
    except ValueError:
        return None


def classify_failure(log_text, exit_code=None):
    """Return a short single-line crash reason when the build failed from an il2cpp/UnityLinker segfault (or a Unity
    process exit 139 without a compile/build failure), else None."""
    lines = _normalize_lines(log_text)
    for _, clean in lines:
        if COMPILE_ERROR_RE.search(clean):
            return None

    saw_other_bee_failure = False
    saw_clean_build_failure = False
    n = len(lines)

    # Pass 1: Bee/Tundra node failure blocks (##### CommandLine / ##### ExitCode / ##### Output).
    for i, (_, clean) in enumerate(lines):
        if clean == "Build Finished, Result: Failure." or clean.startswith("RegressionPlayerBuild: System."):
            saw_clean_build_failure = True
        if clean.startswith("Building Library/Bee/artifacts/") and clean.endswith(" failed with output:") \
                and not MANAGED_STRIPPED_FAIL_RE.match(clean):
            saw_other_bee_failure = True
        if clean != "##### CommandLine":
            continue
        cmd = ""
        for k in range(i + 1, min(n, i + 4)):
            if lines[k][1]:
                cmd = lines[k][1]
                break
        tool = match_tool(cmd)
        j = i + 1
        in_output = False
        while j < min(n, i + 40):
            is_new, cur = lines[j]
            if j > i + 1 and (cur == "##### CommandLine" or cur.startswith("*** Tundra")
                              or cur == "Build Finished, Result: Failure."):
                break
            if cur == "##### ExitCode":
                in_output = False
                code_line = ""
                for k in range(j + 1, min(n, j + 3)):
                    if lines[k][1]:
                        code_line = lines[k][1]
                        break
                if tool:
                    if EXIT_139_RE.match(code_line):
                        return "{} exited with 139 (Segmentation fault)".format(tool)
                    # An explicit non-139 exit code for this node is a real error, not a segfault.
                    if EXIT_INT_RE.match(code_line):
                        break
                else:
                    m = EXIT_INT_RE.match(code_line)
                    if m and int(m.group(1)) != 0:
                        saw_other_bee_failure = True
                        break
            elif cur == "##### Output":
                in_output = True
            elif in_output and tool:
                if is_new or cur.startswith(("##### ", "UnityEngine.Debug:")):
                    in_output = False
                elif SEGFAULT_RE.match(cur):
                    return "{} ended with Segmentation fault".format(tool)
            j += 1

    # Pass 2: BeeBuildPostprocessor Debug.LogError / BuildReport output (captured by -regressionBuildLog and stdout).
    for i, (_, clean) in enumerate(lines):
        tool = match_tool(clean, include_managed_stripped=True)
        if not tool:
            continue
        for j in range(i + 1, min(n, i + 30)):
            is_new, nxt = lines[j]
            if is_new or nxt.startswith(("UnityEngine.Debug:", "##### ", "*** Tundra", "Build Finished",
                                         "Starting:", "ExitCode:", "RegressionPlayerBuild:")):
                break
            if BEE_NODE_RE.match(nxt):
                break
            if SEGFAULT_RE.match(nxt):
                return "{} ended with Segmentation fault".format(tool)

    # Pass 3: Unity process itself died with SIGSEGV (exit code 139) before reaching a clean build failure.
    if parse_exit_code(exit_code) == 139 and not saw_other_bee_failure and not saw_clean_build_failure:
        return "Unity process exited with 139 (Segmentation fault)"

    return None


def existing_size_tables(tables_dir):
    """Sorted filenames of any size table (sizes-*.json, stripped-*.json) already present in tables_dir."""
    if not tables_dir or not os.path.isdir(tables_dir):
        return []
    return sorted(
        name for name in os.listdir(tables_dir)
        if SIZE_TABLE_RE.match(name) and os.path.isfile(os.path.join(tables_dir, name))
    )


def keep_crashed_log(log_path, build, keep_dir=None):
    """Copy a crashed build log into keep_dir (if given) and rename log_path aside so the retry starts clean."""
    if not log_path or not os.path.isfile(log_path):
        return None
    kept_name = None
    if keep_dir:
        os.makedirs(keep_dir, exist_ok=True)
        dest = os.path.join(keep_dir, "{}.segfault-1.log".format(build))
        if os.path.exists(dest):
            raise ValueError("{} exists already".format(dest))
        shutil.copyfile(log_path, dest)
        kept_name = os.path.basename(dest)
    stem, ext = os.path.splitext(log_path)
    aside = "{}.segfault-1{}".format(stem, ext or ".log")
    if os.path.exists(aside):
        raise ValueError("{} exists already".format(aside))
    os.rename(log_path, aside)
    return kept_name or os.path.basename(aside)


def build_log_problems(build, log_path):
    """Why the log of a build that passed cannot be the one `check` reads (empty when it records the build)."""
    if not os.path.isfile(log_path):
        return ["build {} passed but left no build log at {}: `check` tells an il2cpp/UnityLinker segfault only by "
                "that log (-regressionBuildLog), so a segfault would not be retried".format(build, log_path)]
    with open(log_path, encoding="utf-8", errors="replace") as fh:
        lines = [TIMESTAMP_RE.sub("", raw.rstrip("\r")) for raw in fh.read().splitlines()]
    if not any(BUILD_LOG_SUCCESS_RE.match(line) for line in lines):
        return ["build {} passed but its build log {} has no \"[Log] RegressionPlayerBuild: ... Succeeded in\" entry: "
                "-regressionBuildLog no longer writes what `check` parses".format(build, log_path)]
    return []


def verdict(build, first, retry_requested="", reason="", retry="", log=None):
    """(problems, notes): problems fail the job; notes record a retry for warnings and the job summary. With log, a
    build that passed must have left that log, recording the build (build_log_problems)."""
    problems, notes = [], []
    passed = first == "success" or (first == "failure" and retry_requested == "true" and retry == "success")
    if log and passed:
        problems.extend(build_log_problems(build, log))
    if first not in ("success", "failure"):
        problems.append("unexpected outcome {!r} for build {} (expected 'success' or 'failure')".format(first, build))
    if retry_requested not in ("", "true", "false"):
        problems.append("unexpected retry flag {!r} for build {}".format(retry_requested, build))

    if first == "failure":
        if retry_requested == "true":
            notes.append("build {} failed on the first try ({}); retry: {}".format(
                build, reason or "missing crash reason", retry or "not run"))
            if not reason.strip():
                problems.append("retry was requested for build {} without a recorded crash reason".format(build))
            if retry == "failure":
                problems.append("the retry of build {} failed as well (see the retry step's log)".format(build))
            elif retry != "success":
                problems.append("the retry of build {} did not finish with success or failure (outcome: {!r})".format(
                    build, retry))
        else:
            if retry_requested == "false":
                problems.append("build {} failed without a retryable il2cpp/UnityLinker segfault (see the build "
                                "step's log)".format(build))
            elif retry_requested == "":
                problems.append("build {} failed and the segfault check did not produce a retry decision".format(build))
            if retry not in ("", "skipped"):
                problems.append("unexpected outcome {!r} for the retry of build {} when no retry was requested".format(
                    retry, build))
    else:
        if retry_requested:
            problems.append("retry flag {!r} was set although build {} did not fail (outcome: {!r})".format(
                retry_requested, build, first))
        if retry not in ("", "skipped"):
            problems.append("unexpected outcome {!r} for the retry of build {} when the first build did not trigger "
                            "one".format(retry, build))
    return problems, notes


def write_output(path, name, value):
    if "\n" in value or "\r" in value:
        raise ValueError("multiline output value for {}".format(name))
    if path:
        with open(path, "a", encoding="utf-8") as fh:
            fh.write("{}={}\n".format(name, value))


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="command", required=True)

    c = sub.add_parser("check")
    c.add_argument("--build", required=True)
    c.add_argument("--log")
    c.add_argument("--exit-code", default="")
    c.add_argument("--tables-dir")
    c.add_argument("--keep-dir")
    c.add_argument("--github-output")

    v = sub.add_parser("verdict")
    v.add_argument("--build", required=True)
    v.add_argument("--first", required=True)
    v.add_argument("--retry-requested", default="")
    v.add_argument("--reason", default="")
    v.add_argument("--retry", default="")
    v.add_argument("--log")
    v.add_argument("--summary")

    args = p.parse_args(argv)

    if args.command == "check":
        tables = existing_size_tables(args.tables_dir)
        if tables:
            print("build {}: size table already exists ({}); not running again".format(
                args.build, ", ".join(tables)))
            write_output(args.github_output, "retry", "false")
            write_output(args.github_output, "reason", "")
            return 0
        log_text = ""
        if args.log and os.path.isfile(args.log):
            with open(args.log, encoding="utf-8", errors="replace") as fh:
                log_text = fh.read()
        reason = classify_failure(log_text, args.exit_code)
        if reason:
            try:
                kept = keep_crashed_log(args.log, args.build, args.keep_dir)
            except (OSError, ValueError) as e:
                print("::error::cannot keep the log of the crashed build {}: {}".format(args.build, e))
                return 1
            print("::warning::build {} failed ({}, #328); running it once more{}".format(
                args.build, reason, " (log kept as {})".format(kept) if kept else ""))
            write_output(args.github_output, "retry", "true")
            write_output(args.github_output, "reason", reason)
        else:
            print("build {}: failure is not an il2cpp/UnityLinker segfault (exit_code={!r}); nothing runs again"
                  .format(args.build, args.exit_code))
            write_output(args.github_output, "retry", "false")
            write_output(args.github_output, "reason", "")
        return 0

    problems, notes = verdict(args.build, args.first, args.retry_requested, args.reason, args.retry, args.log)
    for note in notes:
        print("::warning::" + note)
    for problem in problems:
        print("::error::" + problem)
    if args.summary and (notes or problems):
        with open(args.summary, "a", encoding="utf-8") as fh:
            fh.write("### Code-size build ({})\n\n".format(args.build))
            for line in notes + problems:
                fh.write("- {}\n".format(line))
            fh.write("\n")
    if not problems:
        print("build {} passed{}".format(args.build, " (after one retry)" if notes else ""))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
