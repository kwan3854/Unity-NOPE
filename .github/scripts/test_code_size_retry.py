#!/usr/bin/env python3
"""Tests for .github/scripts/code_size_retry.py and how .github/workflows/code-size.yml wires it (#328).

Pins:
  - il2cpp --convert-to-cpp and UnityLinker segfaults (exit 139 or "Segmentation fault" from that tool) retry once
    when no size table exists — verified against excerpts of the real failing logs (Bee stdout) of run 49125523800
    (both jobs), run 49170361674, and run 49058665189, and against the -regressionBuildLog form rebuilt from the
    Debug.LogError messages in those logs (no crash has yet been captured by -regressionBuildLog itself);
  - every other failure stays red at once (C# compile error, real UnityLinker/il2cpp error, Unity build error, clang
    segfault, missing log with non-139 exit, crash after a size table exists, second segfault on retry);
  - a build that passed must have left the log `check` reads, recording the build: every real crash ended Unity with
    exit code 1, so a capture that stopped writing it would switch the retry off unseen (#330 review);
  - the workflow wires every code-size build with one matching retry and a fail-closed verdict step, creates the build
    folders as the runner user, has no unity-builder step outside those pairs, and only permits continue-on-error on
    unity-builder steps (plus the existing advisory gate-develop and tracking-issue download steps).

Run: python3 -B .github/scripts/test_code_size_retry.py"""
import contextlib
import io
import os
import re
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import code_size_retry  # noqa: E402
import test_workflow_names as TWN  # noqa: E402

WORKFLOWS = Path(__file__).resolve().parents[1] / "workflows"
CODE_SIZE_YML = WORKFLOWS / "code-size.yml"
UNITY_BUILDER = "game-ci/unity-builder@4423ee75828dff56037d1d1cfdac6b68e3a6ba00 # v4.8.2"

# Real failing log excerpts from run 49125523800 (develop 7cbed01, #321/#328):
# 1) Job 151116430129 ("Code size, IL2CPP players (nope)", Build at Managed Stripping Level High): UnityLinker 139.
REAL_49125523800_UNITYLINKER_BEE = """\
2026-12-13T15:16:46.9404599Z [ 27/559    9s] UnityLinker /github/workspace/dotnet/benchmarks/HeadToHead/obj/Sizes/nope/Library/Bee/artifacts/unitylinker_1ofc.traceevents
2026-12-13T15:16:46.9406176Z ##### CommandLine
2026-12-13T15:16:46.9639394Z "/opt/unity/Editor/Data/il2cpp/build/deploy/UnityLinker" --allowed-assembly="/opt/unity/Editor/Data/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed/UnityEngine.CoreModule.dll" --out="Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped" --print-command-line --enable-analytics
2026-12-13T15:16:46.9842022Z ##### ExitCode
2026-12-13T15:16:46.9842651Z 139 (Segmentation fault)
2026-12-13T15:16:46.9843191Z ##### Output
2026-12-13T15:16:47.0069911Z /opt/unity/Editor/Data/il2cpp/build/deploy/UnityLinker --allowed-assembly=/opt/unity/Editor/Data/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed/UnityEngine.CoreModule.dll --out=Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped --print-command-line --enable-analytics
2026-12-13T15:16:47.0200375Z Segmentation fault (core dumped)
2026-12-13T15:16:47.0200915Z *** Tundra build failed (9.17 seconds), 23 items updated, 27 evaluated
2026-12-13T15:16:47.0201599Z Building Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped failed with output:
2026-12-13T15:16:47.0330501Z /opt/unity/Editor/Data/il2cpp/build/deploy/UnityLinker --allowed-assembly=/opt/unity/Editor/Data/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed/UnityEngine.CoreModule.dll --out=Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped --print-command-line --enable-analytics
2026-12-13T15:16:47.0443216Z Segmentation fault (core dumped)
2026-12-13T15:16:47.0469023Z Build Finished, Result: Failure.
2026-12-13T15:16:47.0840383Z RegressionPlayerBuild: System.InvalidOperationException: the H2HNope player of il2cpp-size-high did not build: Failed
"""

# What RegressionPlayerBuild -regressionBuildLog captures from BeeBuildPostprocessor's Debug.LogError for the same crash:
REAL_49125523800_UNITYLINKER_BUILDLOG = """\
[Error] Building Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped failed with output:
/opt/unity/Editor/Data/il2cpp/build/deploy/UnityLinker --allowed-assembly=/opt/unity/Editor/Data/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed/UnityEngine.CoreModule.dll --out=Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped --print-command-line --enable-analytics
Segmentation fault (core dumped)
UnityEngine.Debug:LogError (object)
UnityEditor.Modules.BeeBuildPostprocessor:UnityLinkerResultProcessor (Bee.BinLog.NodeFinishedMessage)
[Log] RegressionPlayerBuild: il2cpp-size-high H2HNope: Failed in 10 s -> /github/workspace/dotnet/benchmarks/HeadToHead/obj/Sizes/Builds/high/StandaloneLinux64/H2HNope
[Error] RegressionPlayerBuild: System.InvalidOperationException: the H2HNope player of il2cpp-size-high did not build: Failed
"""

# 2) Job 151116430138 ("Code size, stripped players", Build an IL2CPP player at High): il2cpp --convert-to-cpp 139.
REAL_49125523800_IL2CPP_BEE = """\
2026-12-13T15:12:07.1193658Z [119/130    3s] IL2CPP_CodeGen /github/workspace/dotnet/benchmarks/HeadToHead/obj/Sizes/full/Library/Bee/artifacts/il2cpp_conv_ez2l.traceevents
2026-12-13T15:12:07.1194710Z ##### CommandLine
2026-12-13T15:12:07.1225857Z "/opt/unity/Editor/Data/il2cpp/build/deploy/il2cpp" --convert-to-cpp --assembly="Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped/NOPE.HeadToHead.Player.dll" --data-folder="/github/workspace/dotnet/benchmarks/HeadToHead/obj/Sizes/full/Library/Bee/artifacts/LinuxPlayerBuildProgram/il2cppOutput/data"
2026-12-13T15:12:07.1254681Z ##### ExitCode
2026-12-13T15:12:07.1255167Z 139 (Segmentation fault)
2026-12-13T15:12:07.1255635Z ##### Output
2026-12-13T15:12:07.1286632Z /opt/unity/Editor/Data/il2cpp/build/deploy/il2cpp --convert-to-cpp --assembly=Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped/NOPE.HeadToHead.Player.dll --data-folder=/github/workspace/dotnet/benchmarks/HeadToHead/obj/Sizes/full/Library/Bee/artifacts/LinuxPlayerBuildProgram/il2cppOutput/data
2026-12-13T15:12:07.1314745Z Segmentation fault (core dumped)
2026-12-13T15:12:07.1315447Z *** Tundra build failed (3.34 seconds), 92 items updated, 119 evaluated
2026-12-13T15:12:07.1349333Z /opt/unity/Editor/Data/il2cpp/build/deploy/il2cpp --convert-to-cpp --assembly=Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped/NOPE.HeadToHead.Player.dll --data-folder=/github/workspace/dotnet/benchmarks/HeadToHead/obj/Sizes/full/Library/Bee/artifacts/LinuxPlayerBuildProgram/il2cppOutput/data
2026-12-13T15:12:07.1377182Z Segmentation fault (core dumped)
2026-12-13T15:12:07.1515137Z Build Finished, Result: Failure.
2026-12-13T15:12:07.1848360Z RegressionPlayerBuild: System.InvalidOperationException: the H2HNope player of il2cpp-size-high did not build: Failed
"""

REAL_49125523800_IL2CPP_BUILDLOG = """\
[Error] /opt/unity/Editor/Data/il2cpp/build/deploy/il2cpp --convert-to-cpp --assembly=Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped/NOPE.HeadToHead.Player.dll --data-folder=/github/workspace/dotnet/benchmarks/HeadToHead/obj/Sizes/full/Library/Bee/artifacts/LinuxPlayerBuildProgram/il2cppOutput/data
Segmentation fault (core dumped)
W
UnityEngine.Debug:LogError (object)
UnityEditor.Modules.BeeBuildPostprocessor:PrintStdoutOnErrorProcessor (Bee.BinLog.NodeFinishedMessage)
[Log] RegressionPlayerBuild: il2cpp-size-high H2HNope: Failed in 61 s -> /github/workspace/dotnet/benchmarks/HeadToHead/obj/Sizes/Builds/il2cpp-high/StandaloneLinux64/H2HNope
[Error] RegressionPlayerBuild: System.InvalidOperationException: the H2HNope player of il2cpp-size-high did not build: Failed
"""

# 3) Job 150905949091 (run 49058665189, #262): Tundra truncated ##### Output, but ##### ExitCode 139 and Debug.LogError remain.
REAL_49058665189_TRUNCATED_TUNDRA = """\
2026-12-13T03:06:53.0234491Z ##### CommandLine
2026-12-13T03:06:53.0409710Z "/opt/unity/Editor/Data/il2cpp/build/deploy/UnityLinker" --allowed-assembly="/opt/unity/Editor/Data/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed/UnityEngine.CoreModule.dll"
2026-12-13T03:06:53.0555646Z ##### ExitCode
2026-12-13T03:06:53.0556134Z 139 (Segmentation fault)
2026-12-13T03:06:53.0556529Z ##### Output
2026-12-13T03:06:53.0634470Z /opt/unity/Editor/Data/il2cpp/build/deploy/UnityLinker --allowed-assembly=/opt/unity/Editor/Data/MonoBleedingEdge/lib/mono/uni*** Tundra build failed (9.41 seconds), 23 items updated, 27 evaluated
"""

# 4) Job 151259619330 (run 49170361674, #324): il2cpp --convert-to-cpp segfault with trailing garbage bytes on next line.
REAL_49170361674_IL2CPP_BUILDLOG = """\
[Error] /opt/unity/Editor/Data/il2cpp/build/deploy/il2cpp --convert-to-cpp --assembly=Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped/NOPE.HeadToHead.Player.dll
Segmentation fault (core dumped)
\ufffd\ufffd(\ufffdb
UnityEngine.Debug:LogError (object)
UnityEditor.Modules.BeeBuildPostprocessor:PrintStdoutOnErrorProcessor (Bee.BinLog.NodeFinishedMessage)
"""

# What BuildLogCapture writes for RegressionPlayerBuild's Debug.Log after a variant that built (a passing build's log).
SUCCEEDED_BUILDLOG = """\
[Log] RegressionPlayerBuild: il2cpp-size-high H2HNope: Succeeded in 61 s -> /github/workspace/dotnet/benchmarks/HeadToHead/obj/Sizes/Builds/high/StandaloneLinux64/H2HNope
"""

CS_COMPILE_ERROR_LOG = """\
Assets/Regression/Scenarios/Foo.cs(42,17): error CS0103: The name 'DoesNotExist' does not exist in the current context
Aborting batchmode due to failure:
Scripts have compiler errors.
"""

REAL_UNITYLINKER_ERROR_LOG = """\
##### CommandLine
"/opt/unity/Editor/Data/il2cpp/build/deploy/UnityLinker" --out="Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped"
##### ExitCode
1
##### Output
Fatal error in Unity CIL Linker
Mono.Cecil.AssemblyResolutionException: Failed to resolve assembly: 'Missing.Assembly'
*** Tundra build failed (4.12 seconds)
Build Finished, Result: Failure.
"""

REAL_IL2CPP_ERROR_LOG = """\
##### CommandLine
"/opt/unity/Editor/Data/il2cpp/build/deploy/il2cpp" --convert-to-cpp --assembly="Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped/NOPE.HeadToHead.Player.dll"
##### ExitCode
4
##### Output
Error: IL2CPP error for method 'System.Void Foo::Bar()'
*** Tundra build failed (2.01 seconds)
Build Finished, Result: Failure.
"""

REAL_UNITY_BUILD_ERROR_LOG = """\
[Error] BuildFailedException: Failed to locate required scene Assets/Scenes/Regression.unity
UnityEngine.Debug:LogError (object)
[Log] RegressionPlayerBuild: il2cpp-size-high H2HNope: Failed in 3 s -> /out/H2HNope
[Error] RegressionPlayerBuild: System.InvalidOperationException: the H2HNope player of il2cpp-size-high did not build: Failed
"""

CLANG_SEGFAULT_LOG = """\
##### CommandLine
"/opt/unity/Editor/Data/Tools/clang" -c foo.cpp -o foo.o
##### ExitCode
139 (Segmentation fault)
##### Output
Segmentation fault (core dumped)
*** Tundra build failed (5.00 seconds)
Build Finished, Result: Failure.
"""

PASSING_LOG_THEN_OTHER_ERROR = """\
[ 95/227    6s] UnityLinker /github/workspace/Library/Bee/artifacts/unitylinker_1ofc.traceevents
/opt/unity/Editor/Data/il2cpp/build/deploy/UnityLinker --allowed-assembly=UnityEngine.CoreModule.dll
[ 96/227    3s] C_Linux_x64_Clang Library/Bee/artifacts/LinuxPlayerBuildProgram/fregp/myr57hcbggxo.o
[122/133    6s] IL2CPP_CodeGen /github/workspace/Library/Bee/artifacts/il2cpp_conv_7q3g.traceevents
/opt/unity/Editor/Data/il2cpp/build/deploy/il2cpp --convert-to-cpp --assembly=NOPE.HeadToHead.Player.dll
*** Tundra requires additional run (7.03 seconds), 95 items updated, 133 evaluated
[Error] RegressionPlayerBuild: System.InvalidOperationException: the H2HNope player of il2cpp-size-high did not build: Failed
"""


def step_with_mapping(text, job, step_id, key):
    """{name: value} of a step's `with:` or `env:` mapping, folding `>-` multi-line scalars."""
    lines = text.split("\n")
    start = lines.index("  {}:".format(job))
    at = lines.index("        id: {}".format(step_id), start)
    begin = max(i for i in range(start, at + 1) if lines[i].startswith("      - "))
    end = next((i for i in range(at + 1, len(lines))
                if lines[i].startswith("      - ") or re.match(r"^  \S", lines[i])), len(lines))
    try:
        k = lines.index("        {}:".format(key), begin, end)
    except ValueError:
        return None
    out, i = {}, k + 1
    while i < end:
        line = lines[i]
        if not line.strip() or line.lstrip().startswith("#"):
            i += 1
            continue
        if not line.startswith("          ") or line.startswith("           "):
            break
        name, value = line.strip().split(": ", 1)
        if value.strip() == ">-":
            body = []
            while i + 1 < end and (not lines[i + 1].strip() or lines[i + 1].startswith("            ")):
                i += 1
                if lines[i].strip():
                    body.append(lines[i].strip())
            value = " ".join(body)
        out[name] = value
        i += 1
    return out


def code_size_continue_on_error_problems(text):
    """Fail closed if code-size.yml adds job-level continue-on-error, puts continue-on-error on an unexpected step,
    or omits a code_size_retry.py verdict step right after a build/retry unity-builder pair."""
    problems = []
    body = text.split("\njobs:\n", 1)[1]
    allowed_non_builder_coe = {
        ("verdict", "Where develop stands (a failed pull request)"),
        ("tracking-issue", "The verdict's tables, from the newest attempt that has them"),
        ("tracking-issue-dry-run", "The verdict's tables, from the newest attempt that has them"),
    }
    for job_text in re.split(r"^  (?=[A-Za-z0-9_-]+:\s*$)", body, flags=re.M)[1:]:
        job_id = job_text.split(":", 1)[0]
        header = job_text.split("\n    steps:\n", 1)[0]
        if re.search(r"^    continue-on-error:", header, re.M):
            problems.append("code-size.yml:{}: job-level continue-on-error is not allowed".format(job_id))
        steps = TWN.job_steps(text, job_id)
        builders = [i for i, s in enumerate(steps) if s.get("uses", "").startswith("game-ci/unity-builder@")]
        for idx, s in enumerate(steps):
            if not s.get("continue-on-error"):
                continue
            if idx in builders:
                continue
            if (job_id, s.get("name")) not in allowed_non_builder_coe:
                problems.append("code-size.yml:{}: unexpected continue-on-error on {!r}".format(
                    job_id, s.get("name") or s.get("id")))
        coe_builders = [i for i in builders if steps[i].get("continue-on-error")]
        if coe_builders:
            # Every build-<slug> / retry-<slug> pair must be followed by a non-coe verdict step.
            for idx in coe_builders:
                sid = steps[idx].get("id") or ""
                if not sid.startswith(("build-", "retry-")):
                    problems.append("code-size.yml:{}: continue-on-error builder step {!r} needs a build-/retry- id"
                                    .format(job_id, sid))
                    continue
                slug = sid.split("-", 1)[1]
                verdicts = [j for j in range(idx + 1, len(steps))
                            if "code_size_retry.py verdict" in (steps[j].get("run") or "")
                            and (steps[j].get("env") or {}).get("FIRST") == "${{ steps.build-%s.outcome }}" % slug
                            and not steps[j].get("continue-on-error")]
                if len(verdicts) != 1:
                    problems.append("code-size.yml:{}: continue-on-error builder {} needs one verdict step after it"
                                    .format(job_id, sid))
    return problems


def unity_builder_problems(text, job_builds):
    """Every game-ci/unity-builder step of code-size.yml is build-<slug> or retry-<slug> of a job's builds, each slug
    built once and retried once, and no other job builds (#330 review)."""
    problems = []
    for job in TWN.workflow_jobs(text):
        ids = [s.get("id") for s in TWN.job_steps(text, job) if s.get("uses", "").startswith("game-ci/unity-builder@")]
        if job not in job_builds:
            if ids:
                problems.append("code-size.yml:{}: unity-builder steps outside the build jobs: {}".format(job, ids))
            continue
        expected = sorted(prefix + slug for slug in job_builds[job] for prefix in ("build-", "retry-"))
        if sorted(i or "" for i in ids) != expected:
            problems.append("code-size.yml:{}: unity-builder steps {} (want each build and its one retry: {})".format(
                job, ids, expected))
    return problems


class CodeSizeRetryScriptTests(unittest.TestCase):
    """.github/scripts/code_size_retry.py signature matching, table check, log keeping, and verdict."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.dir = Path(self.tmp.name)

    def test_real_failing_logs_from_49125523800_and_siblings_match(self):
        cases = (
            ("49125523800 UnityLinker Bee", REAL_49125523800_UNITYLINKER_BEE, 1, "UnityLinker"),
            ("49125523800 UnityLinker build.log", REAL_49125523800_UNITYLINKER_BUILDLOG, 1, "UnityLinker"),
            ("49125523800 il2cpp Bee", REAL_49125523800_IL2CPP_BEE, 1, "il2cpp --convert-to-cpp"),
            ("49125523800 il2cpp build.log", REAL_49125523800_IL2CPP_BUILDLOG, 1, "il2cpp --convert-to-cpp"),
            ("49058665189 truncated Tundra", REAL_49058665189_TRUNCATED_TUNDRA, 1, "UnityLinker"),
            ("49170361674 il2cpp build.log", REAL_49170361674_IL2CPP_BUILDLOG, 1, "il2cpp --convert-to-cpp"),
            ("ManagedStripped without echoed cmd",
             "[Error] Building Library/Bee/artifacts/LinuxPlayerBuildProgram/ManagedStripped failed with output:\n"
             "Segmentation fault (core dumped)\n", 1, "UnityLinker"),
            ("BuildReport error entry",
             "[BuildReport:Error] /opt/unity/Editor/Data/il2cpp/build/deploy/il2cpp --convert-to-cpp --assembly=a.dll\n"
             "Segmentation fault\n", 1, "il2cpp --convert-to-cpp"),
            ("Unity process itself exited 139", "", 139, "Unity process exited with 139"),
        )
        for name, log_text, code, expected_prefix in cases:
            with self.subTest(case=name):
                reason = code_size_retry.classify_failure(log_text, exit_code=code)
                self.assertIsNotNone(reason, name)
                self.assertIn(expected_prefix, reason)

    def test_non_segfault_and_other_tool_failures_do_not_match(self):
        cases = (
            ("C# compile error, exit 1", CS_COMPILE_ERROR_LOG, 1),
            ("C# compile error, even with exit 139", CS_COMPILE_ERROR_LOG, 139),
            ("C# compile error mentioning il2cpp and segfault",
             'Assets/Test.cs(3,1): error CS1002: ; expected\n'
             '/opt/unity/il2cpp --convert-to-cpp\nSegmentation fault (core dumped)\n', 1),
            ("Real UnityLinker error (exit 1)", REAL_UNITYLINKER_ERROR_LOG, 1),
            ("Real il2cpp error (exit 4)", REAL_IL2CPP_ERROR_LOG, 1),
            ("Real Unity build error", REAL_UNITY_BUILD_ERROR_LOG, 1),
            ("Real Unity build error, even with exit 139", REAL_UNITY_BUILD_ERROR_LOG, 139),
            ("clang segfault (exit 139 in Bee, Unity exit 1)", CLANG_SEGFAULT_LOG, 1),
            ("clang segfault (even if exit 139)", CLANG_SEGFAULT_LOG, 139),
            ("il2cpp without --convert-to-cpp",
             '##### CommandLine\n"/opt/unity/Editor/Data/il2cpp/build/deploy/il2cpp" --compile-cpp\n'
             '##### ExitCode\n139 (Segmentation fault)\n', 1),
            ("Passing UnityLinker/il2cpp then other build failure", PASSING_LOG_THEN_OTHER_ERROR, 1),
            ("License error / empty log, exit 1", "", 1),
            ("Empty log, empty exit code", "", ""),
            ("Non-integer exit code", "", "abc"),
            ("Prose mentioning UnityLinker and Segmentation fault",
             "[Log] Retrying UnityLinker after Segmentation fault is documented in README\n", 1),
        )
        for name, log_text, code in cases:
            with self.subTest(case=name):
                self.assertIsNone(code_size_retry.classify_failure(log_text, exit_code=code), name)

    def test_check_retries_when_signature_matches_and_no_table_exists_and_keeps_log(self):
        log = self.dir / "build.log"
        log.write_text(REAL_49125523800_UNITYLINKER_BUILDLOG, encoding="utf-8")
        tables = self.dir / "tables"
        tables.mkdir()
        keep = self.dir / "builds"
        out = self.dir / "out"
        with contextlib.redirect_stdout(io.StringIO()) as printed:
            rc = code_size_retry.main([
                "check", "--build", "nope-high", "--log", str(log), "--exit-code", "1",
                "--tables-dir", str(tables), "--keep-dir", str(keep), "--github-output", str(out),
            ])
        self.assertEqual(rc, 0)
        outputs = dict(line.split("=", 1) for line in out.read_text().splitlines())
        self.assertEqual(outputs["retry"], "true")
        self.assertIn("UnityLinker", outputs["reason"])
        self.assertIn("::warning::build nope-high failed", printed.getvalue())
        self.assertFalse(log.exists(), "original build.log should be renamed aside before retry")
        self.assertTrue((self.dir / "build.segfault-1.log").is_file())
        self.assertTrue((keep / "nope-high.segfault-1.log").is_file())
        self.assertEqual((keep / "nope-high.segfault-1.log").read_text(encoding="utf-8"),
                         REAL_49125523800_UNITYLINKER_BUILDLOG)

    def test_check_does_not_retry_when_size_table_already_exists(self):
        for table_name in ("sizes-nope.json", "stripped-full.json"):
            with self.subTest(table=table_name):
                sub = self.dir / table_name.replace(".", "_")
                sub.mkdir()
                log = sub / "build.log"
                log.write_text(REAL_49125523800_IL2CPP_BUILDLOG, encoding="utf-8")
                tables = sub / "tables"
                tables.mkdir()
                (tables / table_name).write_text("{}", encoding="utf-8")
                out = sub / "out"
                with contextlib.redirect_stdout(io.StringIO()) as printed:
                    rc = code_size_retry.main([
                        "check", "--build", "nope-high", "--log", str(log), "--exit-code", "1",
                        "--tables-dir", str(tables), "--github-output", str(out),
                    ])
                self.assertEqual(rc, 0)
                outputs = dict(line.split("=", 1) for line in out.read_text().splitlines())
                self.assertEqual(outputs, {"retry": "false", "reason": ""})
                self.assertIn("size table already exists", printed.getvalue())
                self.assertTrue(log.exists(), "log must stay untouched when no retry runs")

    def test_check_fails_closed_if_kept_log_already_exists(self):
        log = self.dir / "build.log"
        log.write_text(REAL_49125523800_IL2CPP_BUILDLOG, encoding="utf-8")
        keep = self.dir / "builds"
        keep.mkdir()
        (keep / "nope-high.segfault-1.log").write_text("already here", encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()) as printed:
            rc = code_size_retry.main([
                "check", "--build", "nope-high", "--log", str(log), "--exit-code", "1",
                "--keep-dir", str(keep),
            ])
        self.assertEqual(rc, 1)
        self.assertIn("::error::cannot keep the log", printed.getvalue())

    def test_verdict_cases_and_summary(self):
        cases = (
            # (kwargs, passes, note_count)
            (dict(first="success"), True, 0),
            (dict(first="success", retry="skipped"), True, 0),
            (dict(first="failure", retry_requested="false", retry="skipped"), False, 0),
            (dict(first="failure", retry_requested="", retry="skipped"), False, 0),
            (dict(first="failure", retry_requested="true", reason="UnityLinker ended with Segmentation fault",
                  retry="success"), True, 1),
            (dict(first="failure", retry_requested="true", reason="il2cpp --convert-to-cpp ended with Segmentation fault",
                  retry="failure"), False, 1),
            # Fail closed on missing reason, skipped/cancelled retry, unexpected outcomes or flags:
            (dict(first="failure", retry_requested="true", reason="", retry="success"), False, 1),
            (dict(first="failure", retry_requested="true", reason="UnityLinker ended with Segmentation fault",
                  retry="skipped"), False, 1),
            (dict(first="failure", retry_requested="true", reason="UnityLinker ended with Segmentation fault",
                  retry="cancelled"), False, 1),
            (dict(first="failure", retry_requested="true", reason="UnityLinker ended with Segmentation fault",
                  retry=""), False, 1),
            (dict(first="skipped"), False, 0),
            (dict(first="cancelled"), False, 0),
            (dict(first=""), False, 0),
            (dict(first="success", retry_requested="true", retry="success"), False, 0),
            (dict(first="success", retry_requested="false", retry="skipped"), False, 0),
            (dict(first="success", retry="cancelled"), False, 0),
            (dict(first="failure", retry_requested="bogus", retry="skipped"), False, 0),
            (dict(first="failure", retry_requested="false", retry="success"), False, 0),
        )
        for kwargs, passes, note_count in cases:
            with self.subTest(kwargs=kwargs):
                problems, notes = code_size_retry.verdict("nope-high", **kwargs)
                self.assertEqual(not problems, passes, problems)
                self.assertEqual(len(notes), note_count, notes)

        summary = self.dir / "summary.md"
        with contextlib.redirect_stdout(io.StringIO()) as printed:
            rc = code_size_retry.main([
                "verdict", "--build", "nope-high", "--first", "failure", "--retry-requested", "true",
                "--reason", "il2cpp --convert-to-cpp ended with Segmentation fault", "--retry", "success",
                "--summary", str(summary),
            ])
        self.assertEqual(rc, 0)
        self.assertIn("::warning::build nope-high failed on the first try", printed.getvalue())
        text = summary.read_text(encoding="utf-8")
        self.assertIn("### Code-size build (nope-high)", text)
        self.assertIn("il2cpp --convert-to-cpp ended with Segmentation fault", text)
        self.assertIn("retry: success", text)

        # #330 review: with --log, a build that passed must have left the log `check` reads, recording the build.
        good, other, empty = self.dir / "good.log", self.dir / "other.log", self.dir / "empty.log"
        good.write_text(REAL_49125523800_UNITYLINKER_BUILDLOG + SUCCEEDED_BUILDLOG, encoding="utf-8")
        other.write_text("[Log] RegressionPlayerBuild: il2cpp-size-high H2HNope: Failed in 3 s -> /out/H2HNope\n"
                         "RegressionPlayerBuild: il2cpp-size-high H2HNope: Succeeded in 61 s -> /out/H2HNope\n",
                         encoding="utf-8")
        empty.write_text("", encoding="utf-8")
        missing = self.dir / "missing.log"
        crashed_then_passed = dict(first="failure", retry_requested="true",
                                   reason="UnityLinker ended with Segmentation fault", retry="success")
        log_cases = (
            (dict(first="success"), good, True),
            (dict(first="success"), missing, False),
            (dict(first="success"), empty, False),
            # A Failed entry, and a Succeeded line without BuildLogCapture's "[Log] " prefix, do not count.
            (dict(first="success"), other, False),
            (crashed_then_passed, good, True),
            (crashed_then_passed, missing, False),
            # A build that failed is judged by its outcome alone; its log may be missing (a compile error).
            (dict(first="failure", retry_requested="false", retry="skipped"), missing, False),
            (dict(first="failure", retry_requested="true", reason="UnityLinker ended with Segmentation fault",
                  retry="failure"), missing, False),
        )
        for kwargs, log, passes in log_cases:
            with self.subTest(kwargs=kwargs, log=log.name):
                problems, _ = code_size_retry.verdict("nope-high", log=str(log), **kwargs)
                self.assertEqual(not problems, passes, problems)
                if log is missing and kwargs.get("first") == "success":
                    self.assertTrue(any("left no build log" in p for p in problems), problems)
        problems, _ = code_size_retry.verdict("nope-high", log=str(missing), first="failure", retry_requested="false",
                                              retry="skipped")
        self.assertFalse(any("build log" in p for p in problems), problems)
        with contextlib.redirect_stdout(io.StringIO()) as printed:
            rc = code_size_retry.main(["verdict", "--build", "nope-high", "--first", "success", "--retry", "skipped",
                                       "--log", str(missing)])
        self.assertEqual(rc, 1)
        self.assertIn("::error::build nope-high passed but left no build log", printed.getvalue())

        # A normal green build writes nothing to the summary.
        quiet_summary = self.dir / "quiet.md"
        with contextlib.redirect_stdout(io.StringIO()):
            rc = code_size_retry.main([
                "verdict", "--build", "nope-minimal", "--first", "success", "--retry", "skipped",
                "--summary", str(quiet_summary),
            ])
        self.assertEqual(rc, 0)
        self.assertFalse(quiet_summary.exists())

    def test_check_missing_log_retries_only_on_exit_139(self):
        missing_log = self.dir / "does-not-exist.log"
        for code, expected in (("1", "false"), ("", "false"), ("139", "true")):
            with self.subTest(exit_code=code):
                out = self.dir / "out-{}.txt".format(code or "empty")
                with contextlib.redirect_stdout(io.StringIO()):
                    rc = code_size_retry.main([
                        "check", "--build", "nope-high", "--log", str(missing_log),
                        "--exit-code", code, "--github-output", str(out),
                    ])
                self.assertEqual(rc, 0)
                outputs = dict(line.split("=", 1) for line in out.read_text(encoding="utf-8").splitlines())
                self.assertEqual(outputs["retry"], expected)

    def test_regression_player_build_supports_regression_build_log_and_flushes_before_exit(self):
        build_cs = Path(__file__).resolve().parents[2] / (
            "dotnet/benchmarks/Regression/Player/Editor/RegressionPlayerBuild.cs"
        )
        src = build_cs.read_text(encoding="utf-8")
        self.assertIn('Arg("-regressionBuildLog")', src)
        self.assertIn("Application.logMessageReceivedThreaded += OnLog", src)
        self.assertIn("AutoFlush = true", src)
        self.assertIn("log?.WriteReportErrors(report)", src)
        # Dispose must run before EditorApplication.Exit, which terminates batchmode without running outer finally blocks.
        build_body = src.split("public static void Build()", 1)[1].split("private static string ResolveOutputDir", 1)[0]
        self.assertLess(build_body.index("log?.Dispose();"), build_body.index("EditorApplication.Exit(exitCode);"))


@unittest.skipUnless(shutil.which("bash"), "needs bash")
class CodeSizeRetryWorkflowTests(unittest.TestCase):
    """#328: how code-size.yml wires code_size_retry.py, and what both build jobs conclude for crashes and errors."""

    JOB_BUILDS = {
        "sizes": ("minimal", "high"),
        "mono-players": ("mono-disabled", "mono-minimal", "mono-high", "il2cpp-high"),
    }

    def setUp(self):
        self.text = CODE_SIZE_YML.read_text(encoding="utf-8")
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)

    def test_continue_on_error_pin_and_mutations(self):
        self.assertEqual(code_size_continue_on_error_problems(self.text), [])
        start_v = self.text.index("      - name: Minimal build verdict (#328)")
        end_v = self.text.index("      - name: Build at Managed Stripping Level High", start_v)
        mutants = {
            "deleted verdict": self.text[:start_v] + self.text[end_v:],
            "job-level continue-on-error": self.text.replace(
                "    runs-on: ubuntu-latest\n    timeout-minutes: 90",
                "    runs-on: ubuntu-latest\n    continue-on-error: true\n    timeout-minutes: 90", 1),
            "continue-on-error on verdict": self.text.replace(
                "      - name: Minimal build verdict (#328)",
                "      - name: Minimal build verdict (#328)\n        continue-on-error: true", 1),
            "continue-on-error on measure": self.text.replace(
                "      - name: Measure (sections, generated C++, managed DLLs) and run each build once",
                "      - name: Measure (sections, generated C++, managed DLLs) and run each build once\n"
                "        continue-on-error: true", 1),
        }
        for name, text in mutants.items():
            with self.subTest(name=name):
                self.assertTrue(code_size_continue_on_error_problems(text), name)

    def test_every_build_and_its_single_retry_match_and_are_wired_in_order(self):
        for job, slugs in self.JOB_BUILDS.items():
            with self.subTest(job=job):
                steps = TWN.job_steps(self.text, job)
                ids = [s.get("id") or s.get("name") or s.get("uses") for s in steps]
                clean_idx = next(i for i, s in enumerate(steps) if s.get("name") == "Clean the build folders and logs")
                for slug in slugs:
                    build_id, check_id, retry_id = "build-" + slug, "check-" + slug, "retry-" + slug
                    b_idx, c_idx, r_idx = ids.index(build_id), ids.index(check_id), ids.index(retry_id)
                    v_idx = r_idx + 1
                    self.assertLess(clean_idx, b_idx)
                    self.assertEqual([b_idx, c_idx, r_idx, v_idx], list(range(b_idx, b_idx + 4)))
                    self.assertIn("Builds/{}/StandaloneLinux64".format(slug), steps[clean_idx]["run"])
                    # First build and retry must have identical uses, env, and with (including -regressionBuildLog).
                    self.assertEqual(steps[b_idx]["uses"], UNITY_BUILDER)
                    self.assertEqual(steps[r_idx]["uses"], UNITY_BUILDER)
                    self.assertEqual(steps[b_idx].get("continue-on-error"), "true")
                    self.assertEqual(steps[r_idx].get("continue-on-error"), "true")
                    first_with = step_with_mapping(self.text, job, build_id, "with")
                    retry_with = step_with_mapping(self.text, job, retry_id, "with")
                    self.assertEqual(first_with, retry_with, slug)
                    self.assertIn("-regressionBuildLog build.log", first_with["customParameters"])
                    self.assertEqual(step_with_mapping(self.text, job, build_id, "env"),
                                     step_with_mapping(self.text, job, retry_id, "env"))
                    # Check & retry & verdict conditions and wiring.
                    self.assertEqual(steps[c_idx]["if"],
                                     "${{ !cancelled() && steps.%s.outcome == 'failure' }}" % build_id)
                    self.assertEqual(steps[c_idx]["env"],
                                     {"EXIT_CODE": "${{ steps.%s.outputs.engineExitCode }}" % build_id})
                    self.assertEqual(steps[r_idx]["if"],
                                     "${{ !cancelled() && steps.%s.outputs.retry == 'true' }}" % check_id)
                    self.assertNotIn("continue-on-error", steps[v_idx])
                    self.assertEqual(steps[v_idx]["if"],
                                     "${{ !cancelled() && (steps.%s.outcome == 'success' || steps.%s.outcome == 'failure') }}"
                                     % (build_id, build_id))
                    self.assertEqual(steps[v_idx]["env"], {
                        "FIRST": "${{ steps.%s.outcome }}" % build_id,
                        "RETRY_REQUESTED": "${{ steps.%s.outputs.retry }}" % check_id,
                        "REASON": "${{ steps.%s.outputs.reason }}" % check_id,
                        "RETRY": "${{ steps.%s.outcome }}" % retry_id,
                    })
                    self.assertIn("code_size_retry.py verdict", steps[v_idx]["run"])
                    self.assertIn('--summary "$GITHUB_STEP_SUMMARY"', steps[v_idx]["run"])
                    # The verdict proves the log the check reads (#330 review): one path, where
                    # RegressionPlayerBuild puts -regressionBuildLog build.log (next to <out>/<variant>/), and
                    # Keep the build facts uploads it.
                    log = "benchmarks/HeadToHead/obj/Sizes/Builds/{}/StandaloneLinux64/build.log".format(slug)
                    self.assertEqual(re.findall(r"--log (\S+)", steps[c_idx]["run"]), [log])
                    self.assertEqual(re.findall(r"--log (\S+)", steps[v_idx]["run"]), [log])
                facts = next(s for s in steps if s.get("name") == "Keep the build facts")
                self.assertEqual(facts.get("if"), "always()")
                level = "level" if job == "sizes" else "build"
                self.assertIn("f=benchmarks/HeadToHead/obj/Sizes/Builds/${}/StandaloneLinux64/build.log\n".format(level),
                              facts["run"])

    def test_every_unity_builder_step_is_a_build_or_its_retry(self):
        # #330 review: a seventh build without a retry (or a builder in another job) fails here, not only the counts.
        self.assertEqual(unity_builder_problems(self.text, self.JOB_BUILDS), [])
        lines = self.text.split("\n")
        at = lines.index("        id: build-il2cpp-high")
        begin = max(i for i in range(at + 1) if lines[i].startswith("      - "))
        end = next(i for i in range(at + 1, len(lines)) if lines[i].startswith("      - "))
        build = "\n".join(lines[begin:end]) + "\n"
        anchor = "      - name: A virtual X display for the smoke runs\n"
        smoke = self.text.rindex(anchor)
        plain = build.replace("id: build-il2cpp-high", "id: build-seventh").replace("        continue-on-error: true\n", "")
        mutants = {
            "a seventh build without a retry": self.text[:smoke] + plain + self.text[smoke:],
            "a builder without an id": self.text[:smoke] + plain.replace("        id: build-seventh\n", "")
            + self.text[smoke:],
            "a second retry of one build": self.text[:smoke]
            + build.replace("id: build-il2cpp-high", "id: retry-il2cpp-high") + self.text[smoke:],
        }
        for name, text in mutants.items():
            with self.subTest(name=name):
                self.assertNotEqual(text, self.text)
                self.assertTrue(unity_builder_problems(text, self.JOB_BUILDS), name)

    def simulate(self, job, plans, pre_existing_table=None):
        """Run a job's real clean + build/check/retry/verdict steps under bash, replacing unity-builder with plans.
        plans: {slug: [(outcome, exit_code, build_log_text_or_None), ...]}."""
        steps = TWN.job_steps(self.text, job)
        root = Path(self.tmp.name) / job
        scripts = root / ".github" / "scripts"
        scripts.mkdir(parents=True)
        shutil.copy(Path(__file__).resolve().parent / "code_size_retry.py", scripts)
        dotnet = root / "dotnet"
        dotnet.mkdir()
        clean_idx = next(i for i, s in enumerate(steps) if s.get("name") == "Clean the build folders and logs")
        last_verdict = max(i for i, s in enumerate(steps) if "code_size_retry.py verdict" in (s.get("run") or ""))
        ctx, passed, ran = {"steps": {}}, True, []
        remaining = {slug: list(seq) for slug, seq in plans.items()}
        summary = dotnet / "summary.md"
        summary.write_text("", encoding="utf-8")

        for s in steps[clean_idx:last_verdict + 1]:
            sid = s.get("id") or s["name"]
            if not (TWN.gate_eval(s["if"], ctx) if s.get("if") else passed):
                ctx["steps"][sid] = {"outcome": "skipped", "conclusion": "skipped", "outputs": TWN.StepOutputs()}
                continue
            outputs = TWN.StepOutputs()
            if s.get("uses") == UNITY_BUILDER:
                slug = sid.split("-", 1)[1]
                ran.append(sid)
                self.assertTrue(remaining.get(slug), "unexpected build invocation {} (ran {})".format(sid, ran))
                outcome, exit_code, log_text = remaining[slug].pop(0)
                if log_text is not None:
                    log_file = dotnet / "benchmarks/HeadToHead/obj/Sizes/Builds" / slug / "StandaloneLinux64/build.log"
                    log_file.parent.mkdir(parents=True, exist_ok=True)
                    log_file.write_text(log_text, encoding="utf-8")
                outputs["engineExitCode"] = str(exit_code)
            else:
                out = dotnet / "out"
                out.write_text("", encoding="utf-8")
                env = {k: TWN.gh_render(v, ctx) for k, v in s["env"].items()}
                env.update(CONFIG="nope", GITHUB_OUTPUT=str(out), GITHUB_STEP_SUMMARY=str(summary))
                r = TWN.run_bash(s["run"], env, dotnet)
                outcome = "success" if r.returncode == 0 else "failure"
                outputs.update(line.split("=", 1) for line in out.read_text(encoding="utf-8").splitlines() if "=" in line)
                if s.get("name") == "Clean the build folders and logs" and pre_existing_table:
                    (dotnet / "artifacts/code-size" / pre_existing_table).write_text("{}", encoding="utf-8")
            conclusion = "success" if s.get("continue-on-error") == "true" else outcome
            passed = passed and conclusion == "success"
            ctx["steps"][sid] = {"outcome": outcome, "conclusion": conclusion, "outputs": outputs}
        leftover = {k: v for k, v in remaining.items() if v}
        self.assertFalse(leftover, "planned runs never executed: {}".format(leftover))
        return passed, ran, summary.read_text(encoding="utf-8"), dotnet

    def _fresh_tmp(self):
        self.tmp.cleanup()
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)

    def test_sizes_job_simulation_retry_and_fail_closed_scenarios(self):
        ok = ("success", 0, SUCCEEDED_BUILDLOG)
        ul_crash = ("failure", 1, REAL_49125523800_UNITYLINKER_BUILDLOG)
        il_crash = ("failure", 1, REAL_49125523800_IL2CPP_BUILDLOG)
        exit139 = ("failure", 139, None)
        cs_err = ("failure", 1, None)  # Unity exits before RegressionPlayerBuild runs on a C# compile error
        build_err = ("failure", 1, REAL_UNITY_BUILD_ERROR_LOG)
        clang_139 = ("failure", 1, CLANG_SEGFAULT_LOG)

        scenarios = (
            ("all green", {"minimal": [ok], "high": [ok]}, None, True,
             ["build-minimal", "build-high"], None),
            ("high UnityLinker segfault retries once and passes",
             {"minimal": [ok], "high": [ul_crash, ok]}, None, True,
             ["build-minimal", "build-high", "retry-high"], "UnityLinker ended with Segmentation fault"),
            ("minimal il2cpp segfault retries once and passes",
             {"minimal": [il_crash, ok], "high": [ok]}, None, True,
             ["build-minimal", "retry-minimal", "build-high"], "il2cpp --convert-to-cpp ended with Segmentation fault"),
            ("Unity exit 139 without build.log retries once and passes",
             {"minimal": [ok], "high": [exit139, ok]}, None, True,
             ["build-minimal", "build-high", "retry-high"], "Unity process exited with 139"),
            ("second segfault on retry fails job and does not run a third time",
             {"minimal": [ul_crash, il_crash]}, None, False,
             ["build-minimal", "retry-minimal"], "retry: failure"),
            ("C# compile error fails at once without retry or later build",
             {"minimal": [cs_err]}, None, False,
             ["build-minimal"], "without a retryable"),
            ("real Unity build error fails at once without retry",
             {"minimal": [ok], "high": [build_err]}, None, False,
             ["build-minimal", "build-high"], "without a retryable"),
            ("clang segfault fails at once without retry",
             {"minimal": [clang_139]}, None, False,
             ["build-minimal"], "without a retryable"),
            ("segfault after size table exists does not retry",
             {"minimal": [ul_crash]}, "sizes-nope.json", False,
             ["build-minimal"], "without a retryable"),
            # #330 review: a build that passed without leaving the log the check reads fails, so a capture that
            # stopped writing it cannot switch the retry off unseen.
            ("build that passed without build.log fails",
             {"minimal": [("success", 0, None)]}, None, False,
             ["build-minimal"], "left no build log"),
            ("build that passed with a log that does not record it fails",
             {"minimal": [("success", 0, "[Log] something else\n")]}, None, False,
             ["build-minimal"], "Succeeded in"),
            ("retry that passed without build.log fails (the crashed log was set aside)",
             {"minimal": [ul_crash, ("success", 0, None)]}, None, False,
             ["build-minimal", "retry-minimal"], "left no build log"),
        )
        for name, plans, table, expected_pass, expected_ran, summary_fragment in scenarios:
            with self.subTest(scenario=name):
                self._fresh_tmp()
                passed, ran, summary, dotnet = self.simulate("sizes", plans, pre_existing_table=table)
                self.assertEqual((passed, ran), (expected_pass, expected_ran), summary)
                if summary_fragment is None:
                    self.assertEqual(summary, "")
                else:
                    self.assertIn(summary_fragment, summary)
                if name == "high UnityLinker segfault retries once and passes":
                    kept = dotnet / "artifacts/code-size/builds/nope-high.segfault-1.log"
                    self.assertTrue(kept.is_file())
                    self.assertIn("UnityLinker", kept.read_text(encoding="utf-8"))

    def test_mono_players_job_simulation_retries_il2cpp_high_and_stops_on_real_error(self):
        ok = ("success", 0, SUCCEEDED_BUILDLOG)
        il_crash = ("failure", 1, REAL_49125523800_IL2CPP_BUILDLOG)
        cs_err = ("failure", 1, CS_COMPILE_ERROR_LOG)

        self._fresh_tmp()
        passed, ran, summary, dotnet = self.simulate("mono-players", {
            "mono-disabled": [ok], "mono-minimal": [ok], "mono-high": [ok], "il2cpp-high": [il_crash, ok],
        })
        self.assertTrue(passed, summary)
        self.assertEqual(ran, ["build-mono-disabled", "build-mono-minimal", "build-mono-high",
                               "build-il2cpp-high", "retry-il2cpp-high"])
        self.assertIn("### Code-size build (full-il2cpp-high)", summary)
        self.assertIn("il2cpp --convert-to-cpp ended with Segmentation fault", summary)
        self.assertTrue((dotnet / "artifacts/code-size/builds/full-il2cpp-high.segfault-1.log").is_file())

        # A real compile error on mono-disabled stops before mono-minimal/mono-high/il2cpp-high run.
        self._fresh_tmp()
        passed, ran, summary, _ = self.simulate("mono-players", {"mono-disabled": [cs_err]})
        self.assertFalse(passed)
        self.assertEqual(ran, ["build-mono-disabled"])

        # Segfault after stripped-full.json already exists stays red without retry.
        self._fresh_tmp()
        passed, ran, _, _ = self.simulate("mono-players", {
            "mono-disabled": [ok], "mono-minimal": [ok], "mono-high": [ok], "il2cpp-high": [il_crash],
        }, pre_existing_table="stripped-full.json")
        self.assertFalse(passed)
        self.assertEqual(ran, ["build-mono-disabled", "build-mono-minimal", "build-mono-high", "build-il2cpp-high"])


if __name__ == "__main__":
    unittest.main()
