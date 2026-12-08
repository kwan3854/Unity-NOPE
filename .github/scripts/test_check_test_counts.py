#!/usr/bin/env python3
"""Unit tests for check_test_counts.py. Run: python3 .github/scripts/test_check_test_counts.py"""
import contextlib
import io
import os
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_test_counts as c  # noqa: E402

FLOORS = {"projects": {"NOPE.Tests": {"frameworks": ["net8.0", "net9.0"], "minPassed": 430}}}

TRX = """<?xml version="1.0" encoding="utf-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <TestDefinitions>{defs}</TestDefinitions>
  <ResultSummary outcome="Completed">
    <Counters total="{total}" executed="{executed}" passed="{passed}" failed="{failed}" error="0" timeout="0" aborted="0" />
  </ResultSummary>
</TestRun>
"""
DEF = '<UnitTest name="T{i}" storage="{storage}" id="{i}"><TestMethod name="T{i}" /></UnitTest>'


class TrxTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = Path(self.tmp.name)

    def tearDown(self):
        self.tmp.cleanup()

    def trx(self, name, project="NOPE.Tests", tfm="net9.0", passed=430, failed=0, windows=False, executed=None):
        storage = ("d:\\a\\nope\\dotnet\\tests\\{p}\\bin\\release\\{t}\\{p}.dll" if windows
                   else "/home/runner/dotnet/tests/{p}/bin/Release/{t}/{p}.dll").format(p=project.lower() if windows else project, t=tfm)
        defs = "".join(DEF.format(i=i, storage=storage) for i in range(min(passed + failed, 3)))
        path = self.dir / name
        executed = passed + failed if executed is None else executed
        path.write_text(TRX.format(defs=defs, total=passed + failed, executed=executed, passed=passed, failed=failed),
                        encoding="utf-8")
        return str(path)

    def run_check(self, files, floors=FLOORS):
        with contextlib.redirect_stdout(io.StringIO()):
            problems, _ = c.check(floors, files)
        return problems

    def test_full_run_passes(self):
        files = [self.trx("a.trx", tfm="net8.0"), self.trx("b.trx", tfm="net9.0", windows=True)]
        self.assertEqual(self.run_check(files), [])

    def test_below_floor_fails(self):
        # e.g. every Unity test compiled out by #if UNITY_5_3_OR_NEWER: only the shim self-test runs
        problems = self.run_check([self.trx("a.trx", tfm="net8.0", passed=1), self.trx("b.trx", tfm="net9.0")])
        self.assertTrue(any("only 1 tests passed, below the floor of 430" in p for p in problems), problems)

    def test_executed_count_must_reach_the_floor_too(self):
        # #117 re-review (Antigravity 2b): skipped or not-run tests cannot hide behind the passed count.
        problems = self.run_check([self.trx("a.trx", tfm="net8.0", executed=0), self.trx("b.trx", tfm="net9.0", executed=429)])
        self.assertTrue(any("net8.0: only 0 tests executed, below the floor of 430" in p for p in problems), problems)
        self.assertTrue(any("net9.0: only 429 tests executed, below the floor of 430" in p for p in problems), problems)
        self.assertTrue(any("counts 430 passed but only 0 executed" in p for p in problems), problems)
        self.assertEqual(self.run_check([self.trx("a.trx", tfm="net8.0", executed=430),
                                         self.trx("b.trx", tfm="net9.0", executed=430)]), [])

    def test_missing_framework_fails(self):
        problems = self.run_check([self.trx("b.trx", tfm="net9.0")])
        self.assertTrue(any("net8.0: no TRX result" in p for p in problems), problems)

    def test_no_tests_discovered_fails(self):
        problems = self.run_check([self.trx("a.trx", passed=0)])
        self.assertTrue(any("no test definitions" in p for p in problems), problems)

    def test_unknown_project_needs_a_floor(self):
        files = [self.trx("a.trx", tfm="net8.0"), self.trx("b.trx"), self.trx("c.trx", project="NOPE.Tests.Plain")]
        problems = self.run_check(files)
        self.assertTrue(any("NOPE.Tests.Plain" in p and "no entry" in p for p in problems), problems)

    def test_failures_and_duplicates_fail(self):
        problems = self.run_check([self.trx("a.trx", tfm="net8.0", failed=2), self.trx("b.trx"), self.trx("c.trx")])
        self.assertTrue(any("2 failed" in p for p in problems), problems)
        self.assertTrue(any("second result" in p for p in problems), problems)

    def test_no_files_fails(self):
        self.assertTrue(self.run_check([]))

    def test_per_project_floors(self):
        floors = {"projects": {"NOPE.Tests": {"frameworks": ["net9.0"], "minPassed": 430},
                               "NOPE.Tests.Plain": {"frameworks": ["net9.0"], "minPassed": 100}}}
        files = [self.trx("a.trx"), self.trx("b.trx", project="NOPE.Tests.Plain", passed=99)]
        problems = self.run_check(files, floors)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("NOPE.Tests.Plain net9.0: only 99", problems[0])

    def test_unlisted_framework_of_a_listed_project_fails(self):
        # #115 item 4: a net10.0 result with 3 tests used to be ignored.
        files = [self.trx("a.trx", tfm="net8.0"), self.trx("b.trx"), self.trx("c.trx", tfm="net10.0", passed=3)]
        problems = self.run_check(files)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("NOPE.Tests net10.0, a framework test-floors.json does not list", problems[0])

    def test_floor_must_be_raised_when_far_below_the_passed_count(self):
        # Fable nit 5: 50 tests added without raising the floor could later disappear unnoticed.
        ok = [self.trx("a.trx", tfm="net8.0", passed=440), self.trx("b.trx", passed=440)]
        self.assertEqual(self.run_check(ok), [])  # maxAboveFloor defaults to 10
        far = [self.trx("c.trx", tfm="net8.0", passed=480), self.trx("d.trx", passed=430)]
        problems = self.run_check(far)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("net8.0: 480 tests passed, more than 10 above the floor of 430. Raise minPassed for "
                      "NOPE.Tests net8.0 in test-floors.json to 480 in this PR", problems[0])
        self.assertIn("may come from PRs merged earlier", problems[0])
        floors = dict(FLOORS, maxAboveFloor=100)
        self.assertEqual(self.run_check(far, floors), [])

    def test_floor_per_framework(self):
        # #117 review nit 5: with 445 on net8.0 and 432 on net9.0 no single minPassed passes.
        files = [self.trx("a.trx", tfm="net8.0", passed=445), self.trx("b.trx", passed=432)]
        single = {"projects": {"NOPE.Tests": {"frameworks": ["net8.0", "net9.0"], "minPassed": 445}}}
        self.assertTrue(self.run_check(files, single))
        per = {"projects": {"NOPE.Tests": {"frameworks": ["net8.0", "net9.0"],
                                           "minPassed": {"net8.0": 445, "net9.0": 432}}}}
        self.assertEqual(self.run_check(files, per), [])

    def test_malformed_floors_give_messages_not_tracebacks(self):
        bad = [
            ({"projects": {}}, "'projects' must be an object with at least one project"),
            (dict(FLOORS, maxAboveFloor="ten"), "maxAboveFloor must be a whole number >= 0 (got 'ten')"),
            ({"projects": {"NOPE.Tests": {"frameworks": ["net9.0"], "minPassed": "430"}}}, "minPassed must be a whole number"),
            ({"projects": {"NOPE.Tests": {"frameworks": ["net8.0", "net9.0"], "minPassed": {"net9.0": 430}}}},
             "minPassed per framework must name exactly net8.0, net9.0"),
            ({"projects": {"NOPE.Tests": {"minPassed": 430}}}, "frameworks must be a non-empty list"),
        ]
        for floors, message in bad:
            with self.subTest(message=message):
                problems = c.floor_problems(floors)
                self.assertTrue(any(message in p for p in problems), problems)
        path = self.dir / "floors.json"
        path.write_text('{"maxAboveFloor": "ten", "projects": {"NOPE.Tests": {"frameworks": ["net9.0"], "minPassed": 1}}}')
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            self.assertEqual(c.main(["--floors", str(path), self.trx("a.trx")]), 1)
        self.assertIn("maxAboveFloor must be a whole number", out.getvalue())
        self.assertEqual(c.floor_problems(FLOORS), [])

    def test_repository_floors_file_is_valid(self):
        root = Path(__file__).resolve().parents[2]
        import json
        floors = json.loads((root / "dotnet/tests/test-floors.json").read_text(encoding="utf-8"))
        self.assertIn("NOPE.Tests", floors["projects"])
        self.assertGreaterEqual(floors["projects"]["NOPE.Tests"]["minPassed"], 430)


CSPROJ = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>{tfms}</TargetFrameworks>
    {test}
  </PropertyGroup>
</Project>
"""


class SolutionTests(unittest.TestCase):
    """#115 item 3: test projects that dotnet test would not run, or that have no floor."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = Path(self.tmp.name)

    def tearDown(self):
        self.tmp.cleanup()

    def project(self, name, tfms="net8.0;net9.0", test=True, folder="tests"):
        path = self.dir / folder / name / (name + ".csproj")
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(CSPROJ.format(tfms=tfms, test="<IsTestProject>true</IsTestProject>" if test else ""),
                        encoding="utf-8")
        return "{}\\{}\\{}.csproj".format(folder, name, name)

    def sln(self, rels):
        lines = ['Project("{{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}}") = "{}", "{}", "{{0}}"\nEndProject'.format(
            Path(rel.replace("\\", "/")).stem, rel) for rel in rels]
        path = self.dir / "NOPE.sln"
        path.write_text("Microsoft Visual Studio Solution File\n" + "\n".join(lines) + "\n", encoding="utf-8")
        return str(path)

    def test_matching_solution_passes(self):
        sln = self.sln([self.project("NOPE.Tests"), self.project("NOPE.Benchmarks", "net9.0", test=False, folder="benchmarks")])
        self.assertEqual(c.check_solution(FLOORS, sln), [])

    def test_test_project_without_a_floor_fails(self):
        sln = self.sln([self.project("NOPE.Tests"), self.project("NOPE.Tests.Plain", "net9.0")])
        problems = c.check_solution(FLOORS, sln)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("test project NOPE.Tests.Plain is in NOPE.sln but test-floors.json has no entry", problems[0])

    def test_test_project_on_disk_but_not_in_the_solution_fails(self):
        sln = self.sln([self.project("NOPE.Tests")])
        self.project("NOPE.Tests.Awaitable")
        problems = c.check_solution(FLOORS, sln)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("NOPE.Tests.Awaitable.csproj: project on disk but not in NOPE.sln", problems[0])

    def test_any_project_outside_the_solution_fails(self):
        # #117 review finding 3: no classification; every variant below used to pass.
        variants = {
            "AttributeOrder": '<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Version="17.0.0" Include="Microsoft.NET.Test.Sdk" /></ItemGroup></Project>',
            "SingleQuotes": "<Project Sdk='Microsoft.NET.Sdk'><ItemGroup><PackageReference Include='Microsoft.NET.Test.Sdk' /></ItemGroup></Project>",
            "Conditional": '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><IsTestProject Condition="true">true</IsTestProject></PropertyGroup></Project>',
            "MsTestSdk": '<Project Sdk="MSTest.Sdk/3.6.0"><PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup></Project>',
            "FromDirectoryBuildProps": '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup></Project>',
        }
        sln = self.sln([self.project("NOPE.Tests")])
        for name, text in variants.items():
            path = self.dir / "tests" / name / (name + ".csproj")
            path.parent.mkdir(parents=True)
            path.write_text(text, encoding="utf-8")
        problems = c.check_solution(FLOORS, sln)
        self.assertEqual(len(problems), len(variants), problems)
        for name in variants:
            self.assertTrue(any(name + ".csproj: project on disk but not in NOPE.sln" in p for p in problems), name)

    def test_fsharp_and_vb_projects_outside_the_solution_fail(self):
        # #117 re-review: dotnet test runs F# and VB test projects too, so they get the same rule.
        sln = self.sln([self.project("NOPE.Tests")])
        for name, ext in (("FsTests", ".fsproj"), ("VbTests", ".vbproj")):
            path = self.dir / "tests" / name / (name + ext)
            path.parent.mkdir(parents=True)
            path.write_text(CSPROJ.format(tfms="net9.0", test="<IsTestProject>true</IsTestProject>"), encoding="utf-8")
        problems = c.check_solution(FLOORS, sln)
        self.assertEqual(len(problems), 2, problems)
        self.assertTrue(any("FsTests.fsproj: project on disk but not in NOPE.sln" in p for p in problems), problems)
        self.assertTrue(any("VbTests.vbproj: project on disk but not in NOPE.sln" in p for p in problems), problems)

    def test_fsharp_test_project_in_the_solution_needs_a_floor(self):
        rel = "tests\\NOPE.Tests.Fs\\NOPE.Tests.Fs.fsproj"
        path = self.dir / "tests" / "NOPE.Tests.Fs" / "NOPE.Tests.Fs.fsproj"
        path.parent.mkdir(parents=True)
        path.write_text(CSPROJ.format(tfms="net9.0", test="<IsTestProject>true</IsTestProject>"), encoding="utf-8")
        problems = c.check_solution(FLOORS, self.sln([self.project("NOPE.Tests"), rel]))
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("test project NOPE.Tests.Fs is in NOPE.sln but test-floors.json has no entry", problems[0])

    def test_test_projects_in_the_solution_are_recognised_in_any_spelling(self):
        # The early "no entry" message; the TRX check stays the authority for anything this misses.
        for name, text in {
            "AttributeOrder": '<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Version="1" Include="Microsoft.NET.Test.Sdk" /></ItemGroup></Project>',
            "SingleQuotes": "<Project Sdk='Microsoft.NET.Sdk'><ItemGroup><PackageReference Include='Microsoft.NET.Test.Sdk' /></ItemGroup></Project>",
            "Conditional": '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><IsTestProject Condition="x">true</IsTestProject></PropertyGroup></Project>',
            "MsTestSdk": '<Project Sdk="MSTest.Sdk/3.6.0"></Project>',
        }.items():
            path = self.dir / (name + ".csproj")
            path.write_text(text, encoding="utf-8")
            self.assertTrue(c.csproj_info(str(path))[0], name)

    def test_floor_without_a_project_and_framework_mismatch_fail(self):
        floors = {"projects": {"NOPE.Tests": {"frameworks": ["net9.0"], "minPassed": 430},
                               "NOPE.Tests.Gone": {"frameworks": ["net9.0"], "minPassed": 1}}}
        problems = c.check_solution(floors, self.sln([self.project("NOPE.Tests")]))
        self.assertEqual(len(problems), 2, problems)
        self.assertTrue(any("targets net8.0;net9.0 but test-floors.json lists net9.0" in p for p in problems), problems)
        self.assertTrue(any("lists NOPE.Tests.Gone but NOPE.sln has no such project" in p for p in problems), problems)

    def test_repository_solution_matches_the_floors(self):
        root = Path(__file__).resolve().parents[2] / "dotnet"
        import json
        floors = json.loads((root / "tests/test-floors.json").read_text(encoding="utf-8"))
        self.assertEqual(c.check_solution(floors, str(root / "NOPE.sln")), [])


NUNIT = """<?xml version="1.0" encoding="utf-8"?>
<test-run id="2" testcasecount="{total}" result="Passed" total="{total}" passed="{passed}" failed="{failed}" inconclusive="0" skipped="{skipped}" asserts="0" engine-version="3.5.0.0">
  <test-suite type="TestSuite" name="UnityNope" total="{total}" />
</test-run>
"""
UNITY = {"projects": FLOORS["projects"], "unity": {"ci-mono-6000.0.85f2": {"editmode": 0, "playmode": 455},
                                                 "ci-il2cpp-6000.0.85f2": {"standalone": 455}}}


class UnityTests(unittest.TestCase):
    """#122 item 2: a Unity job that executed too few tests (or wrote no results) fails."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = Path(self.tmp.name)

    def tearDown(self):
        self.tmp.cleanup()

    def results(self, platform, total, passed=None, failed=0, skipped=0, text=None):
        passed = total - failed - skipped if passed is None else passed
        path = self.dir / "{}-results.xml".format(platform)
        path.write_text(NUNIT.format(total=total, passed=passed, failed=failed, skipped=skipped) if text is None else text,
                        encoding="utf-8")
        return path

    def gate(self, job="ci-mono-6000.0.85f2", floors=UNITY):
        return c.check_unity(floors, job, str(self.dir))[0]

    def test_current_counts_pass(self):
        self.results("editmode", 0)
        self.results("playmode", 455)
        self.assertEqual(self.gate(), [])

    def test_failed_tests_still_count_as_executed(self):
        # A failed test already fails the job; this gate is about how many ran.
        self.results("editmode", 0)
        self.results("playmode", 455, failed=3)
        self.assertEqual(self.gate(), [])

    def test_zero_or_fewer_executed_tests_fail(self):
        self.results("editmode", 0)
        for total, skipped in ((0, 0), (454, 0), (455, 1), (455, 455)):
            self.results("playmode", total, skipped=skipped)
            problems = self.gate()
            self.assertEqual(len(problems), 1, problems)
            self.assertIn("playmode: only {} tests executed, below the floor of 455".format(total - skipped), problems[0])

    def test_missing_empty_truncated_or_foreign_files_fail(self):
        self.results("editmode", 0)
        cases = {"missing": None, "empty": "", "truncated": NUNIT.format(total=455, passed=455, failed=0, skipped=0)[:120],
                 "not NUnit": '<?xml version="1.0"?><TestRun><Counters total="455"/></TestRun>',
                 "no counters": '<?xml version="1.0"?><test-run id="2"></test-run>',
                 "inconsistent": NUNIT.format(total=455, passed=900, failed=0, skipped=0)}
        expected = {"missing": "missing", "empty": "empty file", "truncated": "not a complete XML file",
                    "not NUnit": "no NUnit <test-run>", "no counters": "lacks the total",
                    "inconsistent": "inconsistent counters"}
        for name, text in cases.items():
            with self.subTest(name):
                (self.dir / "playmode-results.xml").unlink(missing_ok=True)
                if text is not None:
                    (self.dir / "playmode-results.xml").write_text(text, encoding="utf-8")
                problems = self.gate()
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(expected[name], problems[0])

    def test_editmode_floor_zero_still_needs_its_file(self):
        self.results("playmode", 455)
        problems = self.gate()
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("editmode: ", problems[0])
        self.assertIn("missing", problems[0])

    def test_floor_must_be_raised_when_far_below(self):
        self.results("editmode", 11)
        self.results("playmode", 466)
        problems = self.gate()
        self.assertEqual(len(problems), 2, problems)
        self.assertTrue(any("Raise unity.ci-mono-6000.0.85f2.editmode in test-floors.json to 11" in p for p in problems))
        self.assertTrue(any("Raise unity.ci-mono-6000.0.85f2.playmode in test-floors.json to 466" in p for p in problems))
        self.results("playmode", 465)
        self.results("editmode", 10)
        self.assertEqual(self.gate(), [])

    def test_unlisted_platform_and_unknown_job_fail(self):
        self.results("editmode", 0)
        self.results("playmode", 455)
        self.results("standalone", 455)
        problems = self.gate()
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("standalone-results.xml: results for a platform test-floors.json does not list", problems[0])
        problems = self.gate(job="ci-mono-6000.9.0f1")
        self.assertIn("has no unity.ci-mono-6000.9.0f1 entry", problems[0])

    def test_malformed_unity_section_gives_messages(self):
        for unity, text in (([], "'unity' must be an object"), ({"job": {}}, "must map each test platform"),
                            ({"job": {"playmode": "455"}}, "unity.job.playmode"),
                            ({"job": {"PlayMode": 1}}, "unity.job.PlayMode"), ({"job": {"playmode": -1}}, "unity.job.playmode")):
            with self.subTest(unity=unity):
                problems = c.unity_floor_problems({"projects": FLOORS["projects"], "unity": unity})
                self.assertTrue(problems and text in problems[0], problems)

    def test_command_line_exit_codes(self):
        floors = self.dir / "floors.json"
        floors.write_text(__import__("json").dumps(UNITY), encoding="utf-8")
        args = ["--floors", str(floors), "--unity-job", "ci-il2cpp-6000.0.85f2", "--results-dir", str(self.dir)]
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(c.main(args), 1)  # no standalone-results.xml yet
        self.assertIn("standalone: ", out.getvalue())
        self.results("standalone", 455, failed=3)
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(c.main(args), 0, out.getvalue())
        self.assertIn("standalone: 455 executed (452 passed, 3 failed", out.getvalue())

    def test_repository_floors_cover_every_unity_job(self):
        # Every artifactsPath folder in unity-tests.yml has a floor for each platform its job writes.
        import json
        import re
        root = Path(__file__).resolve().parents[2]
        floors = json.loads((root / "dotnet/tests/test-floors.json").read_text(encoding="utf-8"))
        self.assertEqual(c.unity_floor_problems(floors), [])
        workflow = (root / ".github/workflows/unity-tests.yml").read_text(encoding="utf-8")
        versions = re.findall(r"^\s+- ([0-9]{4}\.[0-9]+\.[0-9]+f[0-9]+)\b", workflow, re.M)
        self.assertTrue(versions)
        expected = {"ci-mono-" + v: {"editmode", "playmode"} for v in versions}
        expected["ci-il2cpp-6000.0.85f2"] = {"standalone"}
        self.assertEqual({k: set(v) for k, v in floors["unity"].items()}, expected)
        self.assertEqual(workflow.count("--unity-job ci-mono-${{ matrix.unityVersion }}"), 1)
        self.assertEqual(workflow.count("--unity-job ci-il2cpp-6000.0.85f2"), 1)


if __name__ == "__main__":
    unittest.main(verbosity=1)
