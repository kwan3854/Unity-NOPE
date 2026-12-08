#!/usr/bin/env python3
"""Unit tests for nightly_laws_report.py. Run: python3 .github/scripts/test_nightly_laws_report.py"""
import contextlib
import io
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import nightly_laws_report as r  # noqa: E402

TRX = """<?xml version="1.0" encoding="utf-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>{results}</Results>
  <ResultSummary outcome="Completed">
    <Counters total="{total}" executed="{executed}" passed="{passed}" failed="{failed}" error="0" timeout="0" aborted="0" />
  </ResultSummary>
</TestRun>
"""
PASSED = '<UnitTestResult testName="NOPE.Tests.Suite.Laws.FunctorLawTests.{name}" outcome="Passed" />'
FAILED = """<UnitTestResult testName="NOPE.Tests.Suite.Laws.FunctorLawTests.{name}" outcome="Failed">
  <Output><ErrorInfo><Message>{message}</Message><StackTrace>at X</StackTrace></ErrorInfo></Output>
</UnitTestResult>"""
LAW = """    public sealed class SomeLaws
    {{
{tests}
    }}
"""
COUNTEREXAMPLE = ("Property failed at case #4021 (seed 0xCB7CA3F654ADAA41) for inputs: Failure(\"e1\"), x =&gt; x * 3 + 1\n"
                  "  Expected: Failure(\"e1\")")


class Run:
    """A temporary Suite/Laws folder with `laws` [Test] methods and a TestResults folder with the given TRX texts."""

    def __init__(self, laws, trx_texts):
        self.dir = tempfile.TemporaryDirectory()
        self.laws_dir = os.path.join(self.dir.name, "Laws")
        self.trx_dir = os.path.join(self.dir.name, "TestResults")
        os.makedirs(self.laws_dir)
        os.makedirs(self.trx_dir)
        tests = "\n".join("        [Test]\n        public void Law{}() {{ }}".format(i) for i in range(laws))
        with open(os.path.join(self.laws_dir, "SomeLawTests.cs"), "w", encoding="utf-8") as source:
            source.write(LAW.format(tests=tests))
        with open(os.path.join(self.laws_dir, "LawInputs.cs"), "w", encoding="utf-8") as source:
            source.write("// [Test] in a comment is not a law\n    internal static class LawInputs { }\n")
        for i, text in enumerate(trx_texts):
            with open(os.path.join(self.trx_dir, "run{}.trx".format(i)), "w", encoding="utf-8") as trx:
                trx.write(text)
        self.out = os.path.join(self.dir.name, "report.md")

    def main(self):
        stdout = io.StringIO()
        with contextlib.redirect_stdout(stdout):
            code = r.main(["--trx-dir", self.trx_dir, "--laws-dir", self.laws_dir, "--seed", "0xCB7CA3F654ADAA41",
                           "--cases", "5000", "--run-url", "https://example.invalid/run/1", "--out", self.out])
        with open(self.out, encoding="utf-8") as report:
            return code, stdout.getvalue(), report.read()

    def close(self):
        self.dir.cleanup()


def trx(passed=0, failed=(), message=COUNTEREXAMPLE):
    results = [PASSED.format(name="Law{}".format(i)) for i in range(passed)]
    results += [FAILED.format(name=name, message=message) for name in failed]
    executed = passed + len(failed)
    return TRX.format(results="\n".join(results), total=executed, executed=executed, passed=passed, failed=len(failed))


class ReportTests(unittest.TestCase):
    def run_with(self, laws, trx_texts):
        run = Run(laws, trx_texts)
        self.addCleanup(run.close)
        return run.main()

    def test_every_law_passed(self):
        code, stdout, report = self.run_with(3, [trx(passed=3)])
        self.assertEqual(code, 0, stdout)
        self.assertIn("passed", report.splitlines()[0])
        self.assertIn("- Seed: `NOPE_TEST_SEED=0xCB7CA3F654ADAA41`", report)
        self.assertIn("- Cases per law: `NOPE_TEST_CASES=5000`", report)
        self.assertIn("executed: 3; passed: 3; failed: 0", report)
        self.assertNotIn("::error", stdout)

    def test_a_failing_law_is_named_with_the_first_line_of_its_message(self):
        code, stdout, report = self.run_with(3, [trx(passed=2, failed=["Functor_ResultMap_Identity"])])
        self.assertEqual(code, 1)
        self.assertIn("FAILED", report.splitlines()[0])
        self.assertIn("- `Functor_ResultMap_Identity` (Failed)", report)
        self.assertIn('Property failed at case #4021 (seed 0xCB7CA3F654ADAA41) for inputs: Failure("e1"), x => x * 3 + 1', report)
        self.assertNotIn("Expected:", report, "only the first line of the message")
        self.assertIn("::error title=Nightly laws::1 law(s) did not pass", stdout)

    def test_a_filter_that_matches_nothing_fails(self):
        code, stdout, report = self.run_with(3, [trx(passed=0)])
        self.assertEqual(code, 1)
        self.assertIn("0 test(s) ran, but Suite/Laws has 3 law(s)", stdout)
        self.assertIn("FAILED", report.splitlines()[0])

    def test_a_filter_that_matches_too_little_or_too_much_fails(self):
        self.assertEqual(self.run_with(3, [trx(passed=2)])[0], 1)
        self.assertEqual(self.run_with(3, [trx(passed=4)])[0], 1)

    def test_no_trx_fails(self):
        code, stdout, _ = self.run_with(3, [])
        self.assertEqual(code, 1)
        self.assertIn("no TRX file", stdout)

    def test_an_unreadable_trx_fails(self):
        code, stdout, _ = self.run_with(3, ["<TestRun"])
        self.assertEqual(code, 1)
        self.assertIn("unreadable TRX file", stdout)

    def test_a_folder_without_laws_fails(self):
        code, stdout, _ = self.run_with(0, [trx(passed=0)])
        self.assertEqual(code, 1)
        self.assertIn("no law found", stdout)

    def test_the_report_says_how_to_reproduce_and_how_to_add_the_regression_case(self):
        _, _, report = self.run_with(1, [trx(failed=["Choice_ResultOr_Associativity"])])
        self.assertIn(
            'NOPE_TEST_SEED=0xCB7CA3F654ADAA41 NOPE_TEST_CASES=5000 dotnet test tests/NOPE.Tests.Plain -c Release -f net9.0 '
            '--filter "FullyQualifiedName~NOPE.Tests.Suite.Laws."', report)
        self.assertIn("Regression case (docs/testing/test-architecture.md, section 7)", report)
        self.assertIn("a `[Test]` next to the law, named after it with the issue number", report)
        self.assertIn("- Run: https://example.invalid/run/1", report)

    def test_count_laws_counts_test_attributes_only(self):
        run = Run(5, [])
        self.addCleanup(run.close)
        self.assertEqual(r.count_laws(run.laws_dir), 5)

    def test_the_laws_of_the_repository_are_counted(self):
        laws_dir = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Tests", "Suite", "Laws")
        self.assertGreaterEqual(r.count_laws(laws_dir), 62)


if __name__ == "__main__":
    unittest.main()
