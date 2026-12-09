#!/usr/bin/env python3
"""Tests of check_expected_errors.py (#159). Run: python3 .github/scripts/test_check_expected_errors.py"""
import contextlib
import io
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_expected_errors as cee  # noqa: E402

SOURCE = """namespace Probe
{
    static class C
    {
        static void M()
        {
            _ = r.Map(async x => await NextU(x)); // expect CS0121
            _ = r.Map(NextU);
            _ = m.Tap(async x => await LogU(x)); // expect CS0121
        }
    }
}
"""
CS0121 = "error CS0121: The call is ambiguous between the following methods or properties: 'A' and 'B'"


class CheckExpectedErrorsTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.source = os.path.join(self.dir.name, "Probe.cs")
        with open(self.source, "w", encoding="utf-8") as f:
            f.write(SOURCE)

    def tearDown(self):
        self.dir.cleanup()

    def at(self, line, rest=CS0121, path=None, col=17):
        return "{}({},{}): {} [/x/NOPE.BothDefines.csproj]\n".format(path or self.source, line, col, rest)

    def run_check(self, lines, build_exit_code=1):
        return cee.check(lines, [self.source], build_exit_code)

    def test_exactly_the_expected_errors_pass_and_duplicates_count_once(self):
        log = [self.at(7), self.at(9), "\n", "Build FAILED.\n", self.at(7), self.at(9), "    2 Error(s)\n"]
        problems, count = self.run_check(log)
        self.assertEqual(problems, [])
        self.assertEqual(count, 2)

    def test_a_missing_error_fails(self):
        problems, _ = self.run_check([self.at(7), "Build FAILED.\n"])
        self.assertEqual(len(problems), 1)
        self.assertIn("missing", problems[0])
        self.assertIn("(9) expects CS0121", problems[0])

    def test_an_error_on_an_unmarked_line_fails(self):
        problems, _ = self.run_check([self.at(7), self.at(8), self.at(9)])
        self.assertEqual(len(problems), 1)
        self.assertIn("unexpected", problems[0])
        self.assertIn("(8,17)", problems[0])

    def test_another_code_on_a_marked_line_fails(self):
        problems, _ = self.run_check([self.at(7), self.at(9), self.at(9, "error CS1503: Argument 1: cannot convert")])
        self.assertEqual(len(problems), 1)
        self.assertIn("CS1503", problems[0])

    def test_an_error_in_another_file_fails(self):
        other = os.path.join(self.dir.name, "Other.cs")
        problems, _ = self.run_check([self.at(7), self.at(9), self.at(7, path=other)])
        self.assertEqual(len(problems), 1)
        self.assertIn("Other.cs", problems[0])

    def test_an_error_without_a_place_fails(self):
        log = [self.at(7), self.at(9), "/x/NOPE.BothDefines.csproj : error NU1101: Unable to find package UniTask.\n"]
        problems, _ = self.run_check(log)
        self.assertEqual(len(problems), 1)
        self.assertIn("NU1101", problems[0])

    def test_a_build_that_exited_with_zero_fails(self):
        problems, _ = self.run_check(["    0 Error(s)\n"], build_exit_code=0)
        self.assertTrue(any("exited with 0" in p for p in problems))
        self.assertTrue(any("missing" in p for p in problems))

    def test_exit_code_zero_fails_even_with_every_expected_error_printed(self):
        problems, _ = self.run_check([self.at(7), self.at(9)], build_exit_code=0)
        self.assertEqual(len(problems), 1)
        self.assertIn("exited with 0", problems[0])

    def test_the_log_wording_does_not_decide(self):
        # No "Build FAILED." (another locale, a truncated log): the exit code and the errors decide.
        self.assertEqual(self.run_check([self.at(7), self.at(9)])[0], [])
        # "Build succeeded" in the log is not trusted either: the exit code says the build failed.
        self.assertEqual(self.run_check([self.at(7), self.at(9), "Build succeeded.\n"])[0], [])

    def test_an_error_without_a_code_fails(self):
        log = [self.at(7), self.at(9), "/x/NOPE.BothDefines.csproj(97,5): error : No UnitySmoke sources were found.\n"]
        problems, _ = self.run_check(log)
        self.assertEqual(len(problems), 1)
        self.assertIn("unexpected", problems[0])
        self.assertIn("(no code)", problems[0])
        self.assertIn("NOPE.BothDefines.csproj(97,5)", problems[0])

    def test_an_msbuild_error_without_a_code_or_place_fails(self):
        problems, _ = self.run_check([self.at(7), self.at(9), "MSBUILD : error : Project file does not exist.\n"])
        self.assertEqual(len(problems), 1)
        self.assertIn("without a place: MSBUILD : error : Project file does not exist.", problems[0])

    def test_a_fatal_compiler_error_fails(self):
        problems, _ = self.run_check([self.at(7), self.at(9), "CSC : fatal error CS2001: Source file 'x.cs' could not be found.\n"])
        self.assertEqual(len(problems), 1)
        self.assertIn("CS2001", problems[0])

    def test_a_mixed_case_code_fails(self):
        log = [self.at(7), self.at(9), self.at(8, "error NUnit1001: The argument type does not match")]
        problems, _ = self.run_check(log)
        self.assertEqual(len(problems), 1)
        self.assertIn("error NUnit1001", problems[0])
        unplaced = "/x/NOPE.BothDefines.csproj : error NUnit1001: The argument type does not match\n"
        problems, _ = self.run_check([self.at(7), self.at(9), unplaced])
        self.assertEqual(len(problems), 1)
        self.assertIn("NUnit1001", problems[0])

    def test_a_second_error_on_a_marked_line_is_not_merged(self):
        log = [self.at(7), self.at(7, col=40), self.at(9), self.at(7), self.at(7, col=40), self.at(9)]
        problems, _ = self.run_check(log)
        self.assertEqual(len(problems), 1)
        self.assertIn("unexpected", problems[0])
        self.assertIn("(7,40): error CS0121", problems[0])

    def test_an_error_with_a_line_but_no_column_is_placed(self):
        problems, _ = self.run_check([self.at(7), self.at(9), "{}(8): {}\n".format(self.source, CS0121)])
        self.assertEqual(len(problems), 1)
        self.assertIn("(8,0): error CS0121", problems[0])

    def test_a_node_prefix_is_ignored(self):
        self.assertEqual(self.run_check(["1>" + self.at(7), "  12>" + self.at(9)])[0], [])
        problems, _ = self.run_check(["1>" + self.at(7), "1>" + self.at(9), "1>MSBUILD : error : boom\n"])
        self.assertEqual(len(problems), 1)

    def test_crlf_lines_pass(self):
        self.assertEqual(self.run_check([self.at(7).replace("\n", "\r\n"), self.at(9).replace("\n", "\r\n")])[0], [])

    def test_warnings_are_not_errors(self):
        log = [self.at(7), self.at(9), self.at(8, "warning CS1998: This async method lacks 'await' operators")]
        problems, _ = self.run_check(log)
        self.assertEqual(problems, [])

    def test_sources_without_a_marker_fail(self):
        empty = os.path.join(self.dir.name, "Empty.cs")
        with open(empty, "w", encoding="utf-8") as f:
            f.write("class C { }\n")
        problems, count = cee.check(["Build FAILED.\n"], [empty], 1)
        self.assertEqual(count, 0)
        self.assertTrue(any("no '// expect" in p for p in problems))

    def test_a_marker_must_end_the_line(self):
        self.assertIsNone(cee.MARKER.search("_ = x; // expect CS0121 but not really"))
        self.assertIsNotNone(cee.MARKER.search("_ = x; //expect CS0121"))

    def test_main_returns_one_on_problems_and_zero_otherwise(self):
        log = os.path.join(self.dir.name, "build.log")
        with open(log, "w", encoding="utf-8") as f:
            f.write(self.at(7) + self.at(9))
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(cee.main(["--log", log, "--build-exit-code", "1", self.source]), 0)
        self.assertIn("2 expected error(s)", out.getvalue())
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(cee.main(["--log", log, "--build-exit-code", "0", self.source]), 1)
        self.assertIn("::error title=Expected errors::the build exited with 0", out.getvalue())
        with open(log, "w", encoding="utf-8") as f:
            f.write(self.at(7))
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(cee.main(["--log", log, "--build-exit-code", "1", self.source]), 1)
        self.assertIn("::error title=Expected errors::missing", out.getvalue())


if __name__ == "__main__":
    unittest.main()
