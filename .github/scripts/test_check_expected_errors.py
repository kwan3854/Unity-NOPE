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

    def at(self, line, rest=CS0121, path=None):
        return "{}({},17): {} [/x/NOPE.BothDefines.csproj]\n".format(path or self.source, line, rest)

    def run_check(self, lines):
        return cee.check(lines, [self.source])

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
        self.assertIn("(8)", problems[0])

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

    def test_a_build_that_succeeded_fails(self):
        problems, _ = self.run_check(["Build succeeded.\n", "    0 Error(s)\n"])
        self.assertTrue(any("succeeded" in p for p in problems))
        self.assertTrue(any("missing" in p for p in problems))

    def test_warnings_are_not_errors(self):
        log = [self.at(7), self.at(9), self.at(8, "warning CS1998: This async method lacks 'await' operators")]
        problems, _ = self.run_check(log)
        self.assertEqual(problems, [])

    def test_sources_without_a_marker_fail(self):
        empty = os.path.join(self.dir.name, "Empty.cs")
        with open(empty, "w", encoding="utf-8") as f:
            f.write("class C { }\n")
        problems, count = cee.check(["Build FAILED.\n"], [empty])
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
            self.assertEqual(cee.main(["--log", log, self.source]), 0)
        self.assertIn("2 expected error(s)", out.getvalue())
        with open(log, "w", encoding="utf-8") as f:
            f.write(self.at(7))
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(cee.main(["--log", log, self.source]), 1)
        self.assertIn("::error title=Expected errors::missing", out.getvalue())


if __name__ == "__main__":
    unittest.main()
