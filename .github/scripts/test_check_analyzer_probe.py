#!/usr/bin/env python3
"""Unit tests for check_analyzer_probe.py. Run: python3 .github/scripts/test_check_analyzer_probe.py"""
import contextlib
import io
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_analyzer_probe as c  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
REAL_PROBE = REPO / "Assets" / "Tests" / "AnalyzerProbe"
ROOT = "Assets/Tests/AnalyzerProbe/"

RAISED = """using System;
class A
{
    void M()
    {
        Save(); // expect NOPE001
        _ = Save();
        try { } catch (Exception) { } // expect NOPE002
    }
}
"""
QUIET = """class B
{
    void M()
    {
        Save(); // silent NOPE001
    }
}
"""
UNMARKED = """class C
{
    void M()
    {
        Save();
    }
}
"""


def warning(path, line, rule, severity="warning", prefix="", sep="/"):
    return "{}{}({},9): {} {}: message\n".format(prefix, (ROOT + path).replace("/", sep), line, severity, rule)


class ProbeCase(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = Path(self.tmp.name)
        self.probe = self.dir / "probe"
        self.logs = self.dir / "logs"
        self.logs.mkdir()
        self.assembly("Raised", {"Raised.cs": RAISED})
        self.assembly("Quiet", {"Quiet.cs": QUIET})
        self.assembly("Unrelated", {"Unrelated.cs": UNMARKED})

    def tearDown(self):
        self.tmp.cleanup()

    def assembly(self, folder, sources, constraints=()):
        d = self.probe / folder
        d.mkdir(parents=True)
        (d / (folder + ".asmdef")).write_text(json.dumps({"name": "Probe." + folder, "defineConstraints": list(constraints)}), encoding="utf-8")
        for name, text in sources.items():
            (d / name).write_text(text, encoding="utf-8")

    def log(self, text, name="editmode.log"):
        (self.logs / name).write_text(text, encoding="utf-8")

    def good(self):
        return warning("Raised/Raised.cs", 6, "NOPE001") + warning("Raised/Raised.cs", 8, "NOPE002")

    def run_check(self, version="6000.0.85f2", logs=None, summary=None, compiler_probe=None, project_settings=None):
        argv = ["check", "--probe", str(self.probe), "--unity-version", version, "--logs"] + (logs or [str(self.logs)])
        if project_settings:
            argv += ["--project-settings", project_settings]
        if summary:
            argv += ["--summary", summary]
        if compiler_probe:
            argv += ["--compiler-probe", compiler_probe]
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = c.main(argv)
        return code, out.getvalue(), err.getvalue()


class CheckTests(ProbeCase):
    def test_every_expected_warning_printed_passes(self):
        self.log("noise\n" + self.good() + "more noise\n")
        code, out, err = self.run_check()
        self.assertEqual(0, code, err)
        self.assertIn("**Result: passed**", out)
        self.assertIn("| `Probe.Raised` | yes | 2 | 2 | 0 | 0 |", out)

    def test_missing_warning_fails(self):
        self.log(warning("Raised/Raised.cs", 6, "NOPE001"))
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("Raised/Raised.cs(8): warning NOPE002 was expected and is not in the logs", err)

    def test_warning_on_the_wrong_line_fails_twice(self):
        self.log(warning("Raised/Raised.cs", 7, "NOPE001") + warning("Raised/Raised.cs", 8, "NOPE002"))
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("Raised.cs(6): warning NOPE001 was expected", err)
        self.assertIn("Raised.cs(7): warning NOPE001 is in the logs and was not expected", err)

    def test_wrong_rule_on_the_line_fails(self):
        self.log(warning("Raised/Raised.cs", 6, "NOPE002") + warning("Raised/Raised.cs", 8, "NOPE002"))
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("Raised.cs(6): warning NOPE001 was expected", err)

    def test_silent_line_printed_as_warning_fails(self):
        self.log(self.good() + warning("Quiet/Quiet.cs", 5, "NOPE001"))
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("marked silent", err)

    def test_silent_line_printed_as_info_is_an_observation(self):
        self.log(self.good() + warning("Quiet/Quiet.cs", 5, "NOPE001", severity="info"))
        code, out, err = self.run_check()
        self.assertEqual(0, code, err)
        self.assertIn("this compiler prints info diagnostics: 1 NOPE line(s)", out)

    def test_warning_in_an_assembly_without_markers_fails(self):
        self.log(self.good() + warning("Unrelated/Unrelated.cs", 5, "NOPE001"))
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("Probe.Unrelated has no marker: the analyzer must not report anything there", err)

    def test_error_in_a_probe_source_fails(self):
        self.log(self.good() + warning("Quiet/Quiet.cs", 5, "NOPE001", severity="error"))
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("Quiet.cs(5): error NOPE001: the probe must compile", err)
        self.log(self.good() + warning("Unrelated/Unrelated.cs", 2, "CS0246", severity="error"))
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("error CS0246", err)

    def test_other_warnings_are_only_observed(self):
        self.log(self.good() + warning("Raised/Raised.cs", 3, "CS0168"))
        code, out, err = self.run_check()
        self.assertEqual(0, code, err)
        self.assertIn("other warnings in the probe sources: CS0168", out)

    def test_the_same_warning_twice_and_in_two_logs_counts_once(self):
        self.log(self.good() + self.good())
        self.log(self.good(), name="playmode.log")
        code, out, err = self.run_check()
        self.assertEqual(0, code, err)
        self.assertIn("Logs: editmode.log, playmode.log", out)

    def test_expected_warning_may_be_in_any_log(self):
        self.log("nothing compiled here\n")
        self.log(self.good(), name="playmode.log")
        self.assertEqual(0, self.run_check()[0])

    def test_windows_and_absolute_paths_are_read(self):
        self.log(warning("Raised/Raised.cs", 6, "NOPE001", prefix="D:\\a\\repo\\", sep="\\")
                 + warning("Raised/Raised.cs", 8, "NOPE002", prefix="/github/workspace/") .replace("message", "message [/github/workspace/X.csproj]"))
        code, _out, err = self.run_check()
        self.assertEqual(0, code, err)

    def test_no_log_fails(self):
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("no log file", err)
        code, _out, err = self.run_check(logs=[str(self.dir / "missing")])
        self.assertEqual(1, code)
        self.assertIn("no log file", err)

    def test_log_without_any_diagnostic_fails(self):
        self.log("Unity started\nUnity stopped\n")
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("was expected and is not in the logs", err)

    def test_probe_without_expectations_fails(self):
        for folder in ("Raised",):
            for f in (self.probe / folder).iterdir():
                f.unlink()
            (self.probe / folder).rmdir()
        self.log("anything\n")
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("proves nothing", err)

    def test_load_failure_fails(self):
        for line in (
            "warning CS9057: The analyzer assembly '/x/NOPE.Analyzers.dll' references version '4.4.0.0' of the compiler, which is newer than the currently running version '4.3.0.0'.",
            "warning CS8032: An instance of analyzer NOPE.Analyzers.IgnoredResultAnalyzer cannot be created from /x/NOPE.Analyzers.dll",
            "warning AD0001: Analyzer 'NOPE.Analyzers.SwallowedCancellationAnalyzer' threw an exception of type 'System.NullReferenceException'",
            "warning CS8034: Unable to load Analyzer assembly /x/NOPE.Analyzers.dll : Could not load file or assembly",
        ):
            self.log(self.good() + line + "\n")
            code, _out, err = self.run_check()
            self.assertEqual(1, code, line)
            self.assertIn("could not load or run the analyzer", err)

    def test_load_failure_of_the_code_fixes_fails(self):
        # NOPE.Analyzers.CodeFixes.dll (#305) has the analyzer label, so Unity hands it to the compiler. A compiler
        # finds no analyzer in it and never loads it; one that tried would print these, and the job would fail.
        for line in (
            "warning CS8034: Unable to load Analyzer assembly /x/NOPE.Analyzers.CodeFixes.dll : Could not load file or assembly 'Microsoft.CodeAnalysis.Workspaces'",
            "warning CS9057: The analyzer assembly '/x/NOPE.Analyzers.CodeFixes.dll' references version '4.4.0.0' of the compiler, which is newer than the currently running version '4.3.0.0'.",
            "warning CS8033: The assembly /x/NOPE.Analyzers.CodeFixes.dll does not contain any analyzers.",
        ):
            self.log(self.good() + line + "\n")
            code, _out, err = self.run_check()
            self.assertEqual(1, code, line)
            self.assertIn("could not load or run the analyzer", err)

    def test_load_failure_of_another_analyzer_is_not_ours(self):
        self.log(self.good() + "warning CS9057: The analyzer assembly '/x/Other.dll' references version '9.0.0.0' of the compiler\n")
        self.assertEqual(0, self.run_check()[0])

    def test_summary_file_is_appended(self):
        self.log(self.good())
        path = self.dir / "summary.md"
        path.write_text("before\n", encoding="utf-8")
        self.assertEqual(0, self.run_check(summary=str(path))[0])
        text = path.read_text(encoding="utf-8")
        self.assertTrue(text.startswith("before\n### Analyzer probe: Unity 6000.0.85f2"))
        self.assertIn("Raised.cs(6): warning NOPE001` is in the log", text)


COMPILER = "[NOPE compiler probe] compiler | 4.3.1-3.22526.13 (41a5af9d) | DotNetSdkRoslyn/csc.dll | NetCoreRuntime/dotnet\n"
LOWERED = "every analyzer = error; NOPE001 = suggestion in the .globalconfig"


def setup(name, outcome, code):
    return "[NOPE compiler probe] setup | {} | {} | exit {}\n".format(name, outcome, code)


class CompilerProbeTests(ProbeCase):
    """The lines of Assets/Tests/AnalyzerProbe/Editor/CompilerSeverityTests.cs in a Unity log."""

    def test_compiler_and_setups_are_in_the_summary(self):
        self.log(self.good() + COMPILER + setup("every analyzer = error", "error", 1) + setup(LOWERED, "nothing", 0))
        code, out, err = self.run_check(compiler_probe="required")
        self.assertEqual(0, code, err)
        self.assertIn("Roslyn `4.3.1-3.22526.13 (41a5af9d)` (`DotNetSdkRoslyn/csc.dll`, run by `NetCoreRuntime/dotnet`)", out)
        self.assertIn("| every analyzer = error | **error** | 1 |", out)
        self.assertIn("| {} | nothing | 0 |".format(LOWERED), out)

    def test_an_error_outcome_is_recorded_and_does_not_fail_the_check(self):
        # Roslyn 3.8 and 3.9: the line for many rules wins. The probe records that; it is not a failure of the job.
        old = "[NOPE compiler probe] compiler | 3.9.0-6.21160.10 (59eedc33) | DotNetSdkRoslyn/csc.dll | NetCoreRuntime/dotnet\n"
        self.log(self.good() + old + setup(LOWERED, "error", 1))
        code, out, err = self.run_check(compiler_probe="required")
        self.assertEqual(0, code, err)
        self.assertIn("| {} | **error** | 1 |".format(LOWERED), out)

    def test_lines_with_a_prefix_and_crlf_are_read_and_a_repeated_line_counts_once(self):
        line = setup(LOWERED, "nothing", 0)
        self.log(self.good() + ("2026-12-09T01:38:13.48Z " + COMPILER).replace("\n", "\r\n") + line + line)
        code, out, _err = self.run_check(compiler_probe="required")
        self.assertEqual(0, code)
        self.assertEqual(1, out.count("| {} | nothing | 0 |".format(LOWERED)))
        self.assertIn("run by `NetCoreRuntime/dotnet`)", out)

    def test_required_and_no_compiler_line_fails(self):
        self.log(self.good())
        code, out, err = self.run_check(compiler_probe="required")
        self.assertEqual(1, code)
        self.assertIn("CompilerSeverityTests did not run", err)
        self.assertIn("**Result: failed**", out)

    def test_required_and_compiler_not_found_fails(self):
        self.log(self.good() + "[NOPE compiler probe] compiler | not found | Expected exactly one compiler in /opt/unity/Editor/Data, found 0\n")
        code, _out, err = self.run_check(compiler_probe="required")
        self.assertEqual(1, code)
        self.assertIn("the compiler probe found no compiler: not found | Expected exactly one compiler", err)

    def test_required_and_no_setup_line_fails(self):
        self.log(self.good() + COMPILER)
        code, _out, err = self.run_check(compiler_probe="required")
        self.assertEqual(1, code)
        self.assertIn("the compiler was not run under any severity setup", err)

    def test_a_job_without_editmode_tests_passes_without_the_lines(self):
        self.log(self.good())
        code, out, err = self.run_check()
        self.assertEqual(0, code, err)
        self.assertIn("No compiler probe in these logs", out)

    def test_the_compilation_line_is_shown(self):
        self.log(self.good() + COMPILER + setup(LOWERED, "nothing", 0)
                 + "[NOPE compiler probe] compilation | /opt/unity/Editor/Data/DotNetSdkRoslyn/csc.dll\n")
        _code, out, _err = self.run_check(compiler_probe="required")
        self.assertIn("Unity's own script compilation names: `/opt/unity/Editor/Data/DotNetSdkRoslyn/csc.dll`", out)

    def test_a_recorded_error_is_not_read_as_a_diagnostic_of_a_probe_source(self):
        # The probe compiles a copy under Temp/, so its output never names a probe source.
        self.log(self.good() + COMPILER + setup(LOWERED, "error", 1) + "Temp/NopeCompilerProbe/2/Probe.cs(20,13): error NOPE001: message\n")
        self.assertEqual(0, self.run_check(compiler_probe="required")[0])

    def test_crashed_attempt_logs_supply_compiler_warnings_but_not_the_compiler_probe(self):
        # #320/#322: a PlayMode retry keeps the first Editor's compilation warnings in playmode.no-results-1.log,
        # while the EditMode compiler probe must come from the final editmode.log (not an alphabetically later
        # editmode.no-results-1.log from a crashed attempt).
        self.log(self.good(), name="playmode.no-results-1.log")
        self.log("nothing compiled on retry\n", name="playmode.log")
        self.log(COMPILER + setup(LOWERED, "nothing", 0), name="editmode.log")
        self.assertEqual(0, self.run_check(compiler_probe="required")[0])

        # A load failure in the crashed attempt's log still fails the analyzer probe.
        self.log(self.good() + "warning CS8032: An instance of analyzer NOPE.Analyzers.IgnoredResultAnalyzer cannot be created\n",
                 name="playmode.no-results-1.log")
        code, _out, err = self.run_check(compiler_probe="required")
        self.assertEqual(1, code)
        self.assertIn("could not load or run the analyzer", err)

        # A crashed EditMode log must not overwrite a broken or missing compiler probe in the final editmode.log.
        self.log(self.good(), name="playmode.no-results-1.log")
        self.log(COMPILER + setup(LOWERED, "nothing", 0), name="editmode.no-results-1.log")
        self.log("[NOPE compiler probe] compiler | not found | broken\n", name="editmode.log")
        code, _out, err = self.run_check(compiler_probe="required")
        self.assertEqual(1, code)
        self.assertIn("found no compiler: not found | broken", err)
        self.assertIn("the compiler was not run under any severity setup", err)

        self.log("no compiler probe lines on retry\n", name="editmode.log")
        code, _out, err = self.run_check(compiler_probe="required")
        self.assertEqual(1, code)
        self.assertIn("CompilerSeverityTests did not run", err)


class ConstraintTests(ProbeCase):
    def setUp(self):
        super().setUp()
        self.assembly("Newer", {"Newer.cs": RAISED}, constraints=["UNITY_2023_1_OR_NEWER"])
        self.newer = warning("Newer/Newer.cs", 6, "NOPE001") + warning("Newer/Newer.cs", 8, "NOPE002")

    def test_assembly_is_expected_on_a_version_that_meets_the_constraint(self):
        self.log(self.good())
        code, _out, err = self.run_check("6000.0.85f2")
        self.assertEqual(1, code)
        self.assertIn("Newer.cs(6): warning NOPE001 was expected", err)
        self.log(self.good() + self.newer)
        for version in ("2023.1.0f1", "6000.0.85f2", "6000.6.12f1", "7000.0.0a23"):
            self.assertEqual(0, self.run_check(version)[0], version)

    def test_assembly_is_not_expected_on_an_older_version(self):
        self.log(self.good())
        code, out, err = self.run_check("2022.3.62f2")
        self.assertEqual(0, code, err)
        self.assertIn("| `Probe.Newer` | no | 0 | 0 | 0 | 0 |", out)

    def test_assembly_that_must_not_exist_but_reports_fails(self):
        self.log(self.good() + self.newer)
        code, _out, err = self.run_check("2022.3.62f2")
        self.assertEqual(1, code)
        self.assertIn("Probe.Newer must not be compiled by this Unity version", err)

    def test_constraints(self):
        v = c.unity_version
        self.assertEqual((2022, 3), v("2022.3.62f2"))
        self.assertEqual((6000, 0), v("6000.0.85f2"))
        self.assertEqual((7000, 0), v("7000.0.0a23"))
        self.assertTrue(c.constraint_met("UNITY_2023_1_OR_NEWER", (2023, 1)))
        self.assertFalse(c.constraint_met("UNITY_2023_1_OR_NEWER", (2022, 3)))
        self.assertTrue(c.constraint_met("UNITY_2023_1_OR_NEWER", (6000, 0)))
        self.assertTrue(c.constraint_met("!UNITY_2023_1_OR_NEWER", (2022, 3)))
        self.assertFalse(c.constraint_met("!UNITY_2023_1_OR_NEWER", (6000, 0)))
        self.assertTrue(c.constraint_met("UNITY_INCLUDE_TESTS", (2022, 3)))
        with self.assertRaises(ValueError):
            c.constraint_met("MY_DEFINE", (6000, 0))
        with self.assertRaises(ValueError):
            v("latest")

    def test_unknown_constraint_and_bad_version_fail_with_a_message(self):
        self.assembly("Odd", {"Odd.cs": RAISED}, constraints=["MY_DEFINE"])
        self.log(self.good())
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("cannot be evaluated here", err)
        code, _out, err = self.run_check("latest")
        self.assertEqual(1, code)
        self.assertIn("not a Unity version", err)

    def test_folder_without_asmdef_fails(self):
        (self.probe / "Loose").mkdir()
        (self.probe / "Loose" / "Loose.cs").write_text(RAISED, encoding="utf-8")
        self.log(self.good())
        code, _out, err = self.run_check()
        self.assertEqual(1, code)
        self.assertIn("expected exactly one .asmdef", err)


class MarkerTests(ProbeCase):
    def markers(self, text):
        path = self.dir / "M.cs"
        path.write_text(text, encoding="utf-8")
        return c.read_markers(str(path))

    def test_marker_forms(self):
        self.assertEqual([(1, "expect", "NOPE001")], self.markers("Save(); // expect NOPE001\n"))
        self.assertEqual([(1, "expect", "NOPE001"), (1, "expect", "NOPE002")], self.markers("X(); //expect  NOPE001 NOPE002  \n"))
        self.assertEqual([(2, "silent", "NOPE002")], self.markers("\ncatch (Exception e) // silent NOPE002\n"))

    def test_prose_about_markers_is_not_a_marker(self):
        self.assertEqual([], self.markers('// A line that ends in "expect NOPE00x" must be printed.\n'))
        self.assertEqual([], self.markers("// we expect NOPE001 here\n"))
        self.assertEqual([], self.markers("Save(); // expect NOPE001 because of X\n"))
        self.assertEqual([], self.markers("Save(); // expect CS0168\n"))

    def test_crlf_and_bom(self):
        path = self.dir / "W.cs"
        path.write_bytes(b"\xef\xbb\xbfclass W { }\r\nSave(); // expect NOPE001\r\n")
        self.assertEqual([(2, "expect", "NOPE001")], c.read_markers(str(path)))

    def test_a_marker_in_a_part_an_if_leaves_out_is_not_read(self):
        path = self.dir / "Flavors.cs"
        path.write_text(
            "#if NOPE_AWAITABLE // only in the Awaitable flavor\n"
            "A(); // expect NOPE001\n"
            "#else\n"
            "B(); // expect NOPE002\n"
            "#endif\n"
            "#if !NOPE_UNITASK\n"
            "C(); // expect NOPE003\n"
            "#endif\n"
            "#if UNITY_6000_0_OR_NEWER\n"
            "  #  if NOPE_UNITASK\n"
            "D(); // expect NOPE004\n"
            "#endif\n"
            "#endif\n"
            "E(); // silent NOPE005\n", encoding="utf-8")

        def read(version, *defines):
            return [(number, rule) for number, _kind, rule in c.read_markers(str(path), version, frozenset(defines))]

        self.assertEqual([(4, "NOPE002"), (11, "NOPE004"), (14, "NOPE005")], read((6000, 0), "NOPE_UNITASK"))
        self.assertEqual([(2, "NOPE001"), (7, "NOPE003"), (14, "NOPE005")], read((6000, 0), "NOPE_AWAITABLE"))
        self.assertEqual([(2, "NOPE001"), (11, "NOPE004"), (14, "NOPE005")], read((6000, 0), "NOPE_UNITASK", "NOPE_AWAITABLE", "OTHER"))
        self.assertEqual([(4, "NOPE002"), (7, "NOPE003"), (14, "NOPE005")], read((2022, 3)))

    def test_a_directive_that_cannot_be_evaluated_fails_with_its_place(self):
        cases = {
            "#if DEBUG\n#endif\n": "#if DEBUG cannot be evaluated",
            "#if NOPE_UNITASK || NOPE_AWAITABLE\n#endif\n": "is not one symbol",
            "#if NOPE_UNITASK\n#elif NOPE_AWAITABLE\n#endif\n": "#elif cannot be evaluated",
            "X();\n#endif\n": "M.cs(2): #endif without #if",
            "#else\n": "#else without #if",
            "#if NOPE_UNITASK\nX(); // expect NOPE001\n": "#if without #endif",
        }
        for text, message in cases.items():
            with self.assertRaises(ValueError, msg=text) as raised:
                self.markers(text)
            self.assertIn(message, str(raised.exception), text)
        path = self.dir / "V.cs"
        path.write_text("#if UNITY_6000_0_OR_NEWER\n#endif\n", encoding="utf-8")
        with self.assertRaises(ValueError):
            c.read_markers(str(path))

    def test_other_directives_are_left_alone(self):
        self.assertEqual([(2, "expect", "NOPE001")], self.markers("#pragma warning disable CS4014\nSave(); // expect NOPE001\n#region X\n#endregion\n"))


class ProjectDefinesTests(unittest.TestCase):
    def defines(self, text):
        with tempfile.TemporaryDirectory() as tmp:
            path = os.path.join(tmp, "ProjectSettings.asset")
            Path(path).write_text(text, encoding="utf-8")
            return c.project_defines(path)

    def test_the_standalone_line_of_the_define_block(self):
        text = ("PlayerSettings:\n  applicationIdentifier:\n    Standalone: com.example.game\n  scriptingDefineSymbols:\n"
                "    Android: OTHER\n    Standalone: NOPE_AWAITABLE;FOO;\n  additionalCompilerArguments: {}\n  next:\n    Standalone: BAR\n")
        self.assertEqual(frozenset({"NOPE_AWAITABLE", "FOO"}), self.defines(text))

    def test_an_empty_block_or_one_without_standalone_defines_nothing(self):
        self.assertEqual(frozenset(), self.defines("  scriptingDefineSymbols: {}\n  next:\n    Standalone: BAR\n"))
        self.assertEqual(frozenset(), self.defines("  scriptingDefineSymbols:\n    Android: A\n  next:\n    Standalone: B\n"))
        self.assertEqual(frozenset(), self.defines("  scriptingDefineSymbols:\n    Standalone:\n"))

    def test_a_file_without_the_block_fails(self):
        with self.assertRaises(ValueError):
            self.defines("PlayerSettings:\n  productName: x\n")


class FlavorCheckTests(ProbeCase):
    """check reads the defines of --project-settings: a marker in the other flavor's #if is not expected."""

    def setUp(self):
        super().setUp()
        self.assembly("Flavors", {"Flavors.cs": "#if NOPE_AWAITABLE\nA(); // expect NOPE004\n#else\nB(); // expect NOPE003\n#endif\n"})
        self.settings = self.dir / "ProjectSettings.asset"

    def flavor(self, symbols):
        self.settings.write_text("PlayerSettings:\n  scriptingDefineSymbols:\n    Standalone: {}\n".format(symbols), encoding="utf-8")

    def test_the_unitask_flavor_expects_the_lines_of_its_part(self):
        self.flavor("NOPE_UNITASK")
        self.log(self.good() + warning("Flavors/Flavors.cs", 4, "NOPE003"))
        code, out, err = self.run_check(project_settings=str(self.settings))
        self.assertEqual(0, code, err)
        self.assertIn("Flavor defines: NOPE_UNITASK", out)
        self.assertIn("| `Probe.Flavors` | yes | 1 | 1 | 0 | 0 |", out)

    def test_the_awaitable_flavor_expects_the_other_part_and_a_warning_of_the_left_out_part_fails(self):
        self.flavor("NOPE_AWAITABLE;OTHER")
        self.log(self.good() + warning("Flavors/Flavors.cs", 4, "NOPE003"))
        code, out, err = self.run_check(project_settings=str(self.settings))
        self.assertEqual(1, code)
        self.assertIn("Flavor defines: NOPE_AWAITABLE", out)
        self.assertIn("Flavors.cs(2): warning NOPE004 was expected", err)
        self.assertIn("Flavors.cs(4)", err)

    def test_settings_without_the_define_block_fail_with_a_message(self):
        self.settings.write_text("PlayerSettings:\n", encoding="utf-8")
        self.log(self.good())
        code, _out, err = self.run_check(project_settings=str(self.settings))
        self.assertEqual(1, code)
        self.assertIn("no scriptingDefineSymbols", err)


class StampTests(ProbeCase):
    def stamp(self, run_id):
        out = io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(io.StringIO()):
            return c.main(["stamp", "--probe", str(self.probe), "--id", run_id]), out.getvalue()

    def test_stamp_appends_one_last_line_and_moves_no_marker(self):
        before = c.read_markers(str(self.probe / "Raised" / "Raised.cs"))
        code, out = self.stamp("123-1")
        self.assertEqual(0, code)
        self.assertIn("stamped 3 probe source(s) with 123-1", out)
        text = (self.probe / "Raised" / "Raised.cs").read_text(encoding="utf-8")
        self.assertEqual(RAISED + "// probe-stamp 123-1\n", text)
        self.assertEqual(before, c.read_markers(str(self.probe / "Raised" / "Raised.cs")))

    def test_stamp_replaces_an_older_stamp(self):
        self.stamp("123-1")
        self.stamp("124-1")
        text = (self.probe / "Raised" / "Raised.cs").read_text(encoding="utf-8")
        self.assertEqual(RAISED + "// probe-stamp 124-1\n", text)

    def test_stamp_changes_the_file_between_runs(self):
        self.stamp("1-1")
        first = (self.probe / "Quiet" / "Quiet.cs").read_bytes()
        self.stamp("1-2")
        self.assertNotEqual(first, (self.probe / "Quiet" / "Quiet.cs").read_bytes())

    def test_stamp_keeps_crlf_lines(self):
        path = self.probe / "Raised" / "Raised.cs"
        path.write_bytes(RAISED.replace("\n", "\r\n").encode("utf-8"))
        self.stamp("7-1")
        data = path.read_bytes()
        self.assertTrue(data.startswith(b"using System;\r\nclass A\r\n"))
        self.assertTrue(data.endswith(b"// probe-stamp 7-1\n"))
        self.assertEqual([(6, "expect", "NOPE001"), (8, "expect", "NOPE002")], c.read_markers(str(path)))

    def test_stamp_rejects_an_id_that_is_not_plain(self):
        code, _out = self.stamp("1; rm -rf")
        self.assertEqual(1, code)


class RealProbeTests(unittest.TestCase):
    """The probe of this repository: the numbers here are the ones ProbeSourceTests.cs asserts on the .NET side."""

    UNITASK = frozenset({"NOPE_UNITASK"})

    def counts(self, version, defines=UNITASK):
        assemblies = c.read_probe(str(REAL_PROBE), c.unity_version(version), defines)
        return {a.folder: (a.active, len(a.expect), len(a.silent)) for a in assemblies}

    def test_the_project_compiles_the_probe_in_the_unitask_flavor(self):
        self.assertEqual(self.UNITASK, c.project_defines(str(REPO / "ProjectSettings" / "ProjectSettings.asset")))

    def test_expectations_per_unity_version(self):
        expected = {
            "BulkAll": (True, 0, 0),
            "BulkCategory": (True, 1, 0),
            "Default": (True, 1, 0),
            "Editor": (True, 0, 0),
            "GlobalConfig": (True, 3, 2),
            "Indirect": (True, 0, 0),
            "Raised": (True, 39, 0),
            "RaisedAwaitable": (True, 6, 0),
            "Unrelated": (True, 0, 0),
            "WarningsAsErrors": (True, 0, 1),
        }
        for version in ("6000.0.85f2", "6000.6.12f1", "7000.0.0a23"):
            self.assertEqual(expected, self.counts(version), version)
        expected["RaisedAwaitable"] = (False, 6, 0)
        self.assertEqual(expected, self.counts("2022.3.62f2"))

    def test_each_flavor_expects_the_lines_of_its_overloads(self):
        # NOPE004 of a UniTask overload (Raised) and of an Awaitable one (RaisedAwaitable), each in an #if of its flavor;
        # NOPE006 of RaisedAwaitable only without NOPE_UNITASK (the assembly does not reference UniTask).
        lines = lambda defines: {f: n for f, (_a, n, _s) in self.counts("6000.0.85f2", frozenset(defines)).items() if f.startswith("Raised")}  # noqa: E731
        self.assertEqual({"Raised": 38, "RaisedAwaitable": 7}, lines(()))
        self.assertEqual({"Raised": 39, "RaisedAwaitable": 6}, lines({"NOPE_UNITASK"}))
        self.assertEqual({"Raised": 38, "RaisedAwaitable": 8}, lines({"NOPE_AWAITABLE"}))
        self.assertEqual({"Raised": 39, "RaisedAwaitable": 7}, lines({"NOPE_UNITASK", "NOPE_AWAITABLE"}))

    def test_rules_of_the_expected_lines(self):
        assemblies = {a.folder: a for a in c.read_probe(str(REAL_PROBE), (6000, 0), self.UNITASK)}
        rules = lambda folder: sorted(rule for _p, _l, rule in assemblies[folder].expect)  # noqa: E731
        self.assertEqual(["NOPE001"] * 13 + ["NOPE002"] * 4 + ["NOPE003"] * 6 + ["NOPE004"] * 5 + ["NOPE005"] * 3 + ["NOPE006"] * 4 + ["NOPE007"] * 2 + ["NOPE008"] * 2, rules("Raised"))
        self.assertEqual(["NOPE001"] * 2 + ["NOPE002", "NOPE003", "NOPE005", "NOPE007"], rules("RaisedAwaitable"))
        self.assertEqual(["NOPE001"], rules("Default"))
        self.assertEqual(["NOPE001"], rules("BulkCategory"))
        self.assertEqual([], rules("BulkAll"))
        self.assertEqual(["NOPE002", "NOPE006", "NOPE007"], rules("GlobalConfig"))
        silent = lambda folder: sorted(rule for _p, _l, rule in assemblies[folder].silent)  # noqa: E731
        self.assertEqual(["NOPE001", "NOPE008"], silent("GlobalConfig"))
        self.assertEqual(["NOPE001"], silent("WarningsAsErrors"))

    def test_a_log_with_every_expected_line_passes_and_the_awaitable_lines_fail_on_2022(self):
        assemblies = c.read_probe(str(REAL_PROBE), (6000, 0), self.UNITASK)
        log = "".join("{}({},13): warning {}: text\n".format(p, l, r) for a in assemblies for p, l, r in sorted(a.expect))
        with tempfile.TemporaryDirectory() as tmp:
            path = os.path.join(tmp, "editmode.log")
            Path(path).write_text(log, encoding="utf-8")
            for version, code in (("6000.0.85f2", 0), ("7000.0.0a23", 0), ("2022.3.62f2", 1)):
                with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
                    self.assertEqual(code, c.main(["check", "--unity-version", version, "--logs", path]), version)

    def test_sources_in_the_repository_carry_no_stamp(self):
        for path in REAL_PROBE.rglob("*.cs"):
            self.assertNotIn("probe-stamp", path.read_text(encoding="utf-8"), str(path))


if __name__ == "__main__":
    unittest.main(verbosity=1)
