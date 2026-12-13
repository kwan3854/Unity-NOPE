#!/usr/bin/env python3
"""Unit tests for check_test_counts.py. Run: python3 .github/scripts/test_check_test_counts.py"""
import contextlib
import io
import json
import os
import re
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
        floors = json.loads((root / "tests/test-floors.json").read_text(encoding="utf-8"))
        self.assertEqual(c.check_solution(floors, str(root / "NOPE.sln")), [])


NUNIT = """<?xml version="1.0" encoding="utf-8"?>
<test-run id="2" testcasecount="{testcasecount}" result="Passed" total="{total}" passed="{passed}" failed="{failed}" inconclusive="0" skipped="{skipped}" asserts="0" engine-version="3.5.0.0">
  <test-suite type="TestSuite" name="UnityNope" testcasecount="{testcasecount}" total="{total}">{cases}</test-suite>
</test-run>
"""


def nunit(total, passed=None, failed=0, skipped=0, testcasecount=None, cases=None):
    """An NUnit 3 result file as game-ci writes it: testcasecount and the <test-case> elements match total."""
    passed = total - failed - skipped if passed is None else passed
    cases = total if cases is None else cases
    return NUNIT.format(total=total, passed=passed, failed=failed, skipped=skipped,
                        testcasecount=total if testcasecount is None else testcasecount,
                        cases="".join('<test-case id="{0}" name="T{0}" />'.format(i) for i in range(cases)))


TEST_MODES = {"all": {"editmode", "playmode"}, "editmode": {"editmode"}, "playmode": {"playmode"},
              "standalone": {"standalone"}}
VERSION_RE = r"[0-9]+\.[0-9]+\.[0-9]+[abf][0-9]+"  # 6000.0.85f2, and alpha/beta such as 7000.0.0a23


def matrix_values(job_text, key):
    """The values of one matrix key of a job, an inline list (`flavor: [unitask, awaitable]`) or a block list."""
    inline = re.search(r"^\s+" + re.escape(key) + r":\s*\[([^\]]*)\]", job_text, re.M)
    if inline:
        return [v.strip().strip("'\"") for v in inline.group(1).split(",") if v.strip()]
    block = re.search(r"^( +)" + re.escape(key) + r":\s*\n((?:\1 +- .*\n)+)", job_text, re.M)
    return [re.match(r"\s+- (\S+)", line).group(1).strip("'\"") for line in block.group(2).splitlines()] if block else []


def unity_jobs_from_workflow(workflow):
    """Read a workflow (unity-tests.yml, unity-samples.yml) without a YAML library: return ({job: platforms}, problems).

    Every step that uses game-ci/unity-test-runner gives one job per matrix version (and per value of any other
    matrix key its artifactsPath names, such as the flavor of the coexistence job, #109), named by its
    artifactsPath (TestResults/<job>), with the platforms its testMode writes. It needs a step before it that
    empties that folder (so old results cannot stand in; `rm -rf <folder>`, optionally `&& mkdir -p <folder>`)
    and a gate step after it that runs check_test_counts.py with the same --unity-job and --results-dir.
    A later unity-test-runner step of the same job with the same artifactsPath runs modes again into that
    folder (#320, a crash before results): the first step's clean step and gate cover it, so the gate must
    come after the last such step.
    """
    jobs, problems = {}, []
    body = workflow.split("\njobs:\n", 1)[1]
    for job_text in re.split(r"^  (?=[A-Za-z0-9_-]+:\s*$)", body, flags=re.M)[1:]:
        job_id = job_text.split(":", 1)[0]
        header = job_text.split("\n    steps:\n", 1)[0]
        versions = re.findall(r"^\s+- (" + VERSION_RE + r")\b", job_text, re.M)
        steps = re.split(r"^      - ", job_text, flags=re.M)[1:]
        runners = [(i, re.search(r"^\s+artifactsPath: (.+?)\s*$", s, re.M)) for i, s in enumerate(steps)
                   if re.search(r"^\s*uses: game-ci/unity-test-runner@", s, re.M)]
        runners = [(i, m.group(1) if m else None) for i, m in runners]
        if runners:
            if re.search(r"^    continue-on-error:", header, re.M):
                problems.append("{}: job-level continue-on-error is not allowed on a Unity test job".format(job_id))
            runner_indices = {idx for idx, _ in runners}
            for idx, st in enumerate(steps):
                if idx not in runner_indices and re.search(r"^\s+continue-on-error:", st, re.M):
                    problems.append("{}: step {} must not use continue-on-error in a Unity test job".format(
                        job_id, idx + 1))
        for i, step in enumerate(steps):
            if not re.search(r"^\s*uses: game-ci/unity-test-runner@", step, re.M):
                continue
            path = re.search(r"^\s+artifactsPath: (.+?)\s*$", step, re.M)
            if path and any(j < i and p == path.group(1) for j, p in runners):
                continue  # runs modes again into an earlier step's folder (#320); that step's checks cover it
            group = [j for j, p in runners if path and p == path.group(1)] or [i]
            last = max(group)
            mode = re.search(r"^\s+testMode: (\S+)\s*$", step, re.M)
            step_id = re.search(r"^\s+id: (\S+)\s*$", step, re.M)
            mode = mode.group(1).strip("'\"") if mode else "all"  # game-ci's default
            if not path or not path.group(1).startswith("TestResults/") or mode not in TEST_MODES or not step_id:
                problems.append("{}: a unity-test-runner step needs an id, artifactsPath: TestResults/<job> and a "
                                "testMode of {}".format(job_id, ", ".join(sorted(TEST_MODES))))
                continue
            path = path.group(1)
            if any(re.search(r"^\s+continue-on-error:", steps[j], re.M) for j in group):
                verdicts = [j for j in range(last + 1, len(steps)) if "unity_retry.py verdict" in steps[j]]
                verdict_step = steps[verdicts[0]] if len(verdicts) == 1 else ""
                verdict_flat = " ".join(verdict_step.split())
                expected_verdict = "unity_retry.py verdict --results-dir {}".format(path)
                if expected_verdict not in verdict_flat or "--first" not in verdict_flat:
                    problems.append("{}: continue-on-error test steps writing {} need one unity_retry.py verdict "
                                    "step after them with {}".format(job_id, path, expected_verdict))
                elif re.search(r"^\s+continue-on-error:", verdict_step, re.M):
                    problems.append("{}: the verdict step for {} must not use continue-on-error".format(job_id, path))
                elif ("steps.{}.outcome".format(step_id.group(1)) not in verdict_flat
                      or "!cancelled()" not in verdict_flat or (mode == "all" and "--modes" in verdict_flat)):
                    problems.append("{}: the verdict step for {} must run on steps.{}.outcome under !cancelled() "
                                    "without narrowing --modes".format(job_id, path, step_id.group(1)))
                else:
                    for retry_idx in group[1:]:
                        retry_id = re.search(r"^\s+id: (\S+)\s*$", steps[retry_idx], re.M)
                        if not retry_id or "steps.{}.outcome".format(retry_id.group(1)) not in verdict_flat:
                            problems.append("{}: the verdict step for {} must inspect every retry step's outcome"
                                            .format(job_id, path))
                            break
            expanded_paths = [path]
            for key in dict.fromkeys(re.findall(r"\$\{\{ matrix\.([A-Za-z0-9_]+) \}\}", path)):
                values = versions if key == "unityVersion" else matrix_values(job_text, key)
                if not values:
                    problems.append("{}: {} uses matrix.{}, but no values were found".format(job_id, path, key))
                expanded_paths = [p.replace("${{ matrix." + key + " }}", v) for p in expanded_paths for v in values]
            clean = [s for s in steps[:i] if re.search(r"^\s+run: rm -rf " + re.escape(path) + r"(?: && mkdir -p "
                                                       + re.escape(path) + r")?\s*$", s, re.M)]
            if not clean:
                problems.append("{}: no step before the tests empties {}".format(job_id, path))
            gates = [j for j in range(i + 1, len(steps)) if "check_test_counts.py" in steps[j]]
            gate = " ".join(steps[gates[0]].split()) if len(gates) == 1 and gates[0] > last else ""
            expected_args = "--unity-job {} --results-dir {}".format(path[len("TestResults/"):], path)
            if expected_args not in gate:
                problems.append("{}: the tests writing {} need one executed-test gate step after them with {}".format(
                    job_id, path, expected_args))
            elif "steps.{}.outcome".format(step_id.group(1)) not in gate or "!cancelled()" not in gate:
                problems.append("{}: the gate for {} must run when steps.{}.outcome is success or failure".format(
                    job_id, path, step_id.group(1)))
            for expanded in expanded_paths:
                jobs[expanded[len("TestResults/"):]] = set(TEST_MODES[mode])
    return jobs, problems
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
        path = self.dir / "{}-results.xml".format(platform)
        path.write_text(nunit(total, passed, failed, skipped) if text is None else text, encoding="utf-8")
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
        no_tcc = nunit(455).replace('<test-run id="2" testcasecount="455" ', '<test-run id="2" ')
        cases = {"missing": None, "empty": "", "truncated": nunit(455)[:120],
                 "not NUnit": '<?xml version="1.0"?><TestRun><Counters total="455"/></TestRun>',
                 "no counters": '<?xml version="1.0"?><test-run id="2"></test-run>',
                 "inconsistent": nunit(455, passed=900),
                 "no testcasecount": no_tcc,
                 "testcasecount not a number": nunit(455).replace('testcasecount="455" result', 'testcasecount="many" result'),
                 "testcasecount above total": nunit(455, testcasecount=669),
                 "testcasecount below total": nunit(455, testcasecount=454),
                 "fewer test-case elements": nunit(455, cases=454),
                 "more test-case elements": nunit(455, cases=456)}
        expected = {"missing": "missing", "empty": "empty file", "truncated": "not a complete XML file",
                    "not NUnit": "no NUnit <test-run>", "no counters": "lacks the testcasecount/total",
                    "inconsistent": "inconsistent counters", "no testcasecount": "lacks the testcasecount/total",
                    "testcasecount not a number": "lacks the testcasecount/total",
                    "testcasecount above total": "inconsistent counters",
                    "testcasecount below total": "inconsistent counters",
                    "fewer test-case elements": "with 454 <test-case> elements",
                    "more test-case elements": "with 456 <test-case> elements"}
        self.assertIn('testcasecount="455"', no_tcc.split("<test-suite")[1])  # only the <test-run> one is gone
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
        self.results("editmode", 0)
        self.results("playmode", 466)
        problems = self.gate()
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("466 tests executed, more than 10 above the floor of 455. Raise unity.ci-mono-6000.0.85f2."
                      "playmode in test-floors.json to 466", problems[0])
        self.results("playmode", 465)
        self.assertEqual(self.gate(), [])

    def test_floor_zero_fails_as_soon_as_a_test_executes(self):
        # Floor 0 stands for "this platform runs nothing" (EditMode today). A future EditMode suite needs a real
        # floor, even when it starts with fewer than maxAboveFloor tests; skipped tests do not count.
        self.results("playmode", 455)
        for executed in (1, 10, 11):
            with self.subTest(executed=executed):
                self.results("editmode", executed)
                problems = self.gate()
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("editmode: {} tests executed, but the floor is 0".format(executed), problems[0])
                self.assertIn("Raise unity.ci-mono-6000.0.85f2.editmode in test-floors.json to {}".format(executed),
                              problems[0])
        self.results("editmode", 3, skipped=3)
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

    def test_unity_skipped_pins_exact_skip_count_and_rejects_partial_skips(self):
        # #163: with maxAboveFloor=10, a partial skip (e.g. 95 skipped instead of 100, so 1007 executed <= 1002+10)
        # used to pass silently. Pinning unitySkipped fails on any deviation in either direction.
        floors = {
            "projects": FLOORS["projects"],
            "unity": {"ci-mono-debug-6000.0.85f2": {"editmode": 23, "playmode": 1002}},
            "unitySkipped": {"ci-mono-debug-6000.0.85f2": {"editmode": 0, "playmode": 100}},
        }
        self.assertEqual(c.unity_floor_problems(floors), [])
        self.results("editmode", 23, skipped=0)
        self.results("playmode", 1102, skipped=100)
        problems, report = c.check_unity(floors, "ci-mono-debug-6000.0.85f2", str(self.dir))
        self.assertEqual(problems, [])
        self.assertTrue(any("expected skipped 100" in line for line in report), report)

        # Partial skip (95 skipped, 1007 executed is still within floor+10) must fail.
        self.results("playmode", 1102, skipped=95)
        problems = self.gate(job="ci-mono-debug-6000.0.85f2", floors=floors)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("95 tests skipped, expected exactly 100", problems[0])

        # Extra skip while executed stays at floor (e.g. 1002 executed, 101 skipped) must also fail.
        self.results("playmode", 1103, skipped=101)
        problems = self.gate(job="ci-mono-debug-6000.0.85f2", floors=floors)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("101 tests skipped, expected exactly 100", problems[0])

        # EditMode unexpected skip (1 skipped, 23 executed) fails.
        self.results("playmode", 1102, skipped=100)
        self.results("editmode", 24, skipped=1)
        problems = self.gate(job="ci-mono-debug-6000.0.85f2", floors=floors)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("1 tests skipped, expected exactly 0", problems[0])

    def test_malformed_unity_skipped_section_gives_messages(self):
        base = {"projects": FLOORS["projects"], "unity": {"ci-debug": {"editmode": 23, "playmode": 1002}}}
        for skipped, needle in (
            ([], "'unitySkipped' must be an object"),
            ({"unknown-job": {"playmode": 10}}, "unknown Unity job"),
            ({"ci-debug": {}}, "must map each pinned platform"),
            ({"ci-debug": {"standalone": 10}}, "platform not listed under unity.ci-debug"),
            ({"ci-debug": {"playmode": -1}}, "must be a whole number >= 0"),
            ({"ci-debug": {"playmode": True}}, "must be a whole number >= 0"),
            ({"ci-debug": {"playmode": "100"}}, "must be a whole number >= 0"),
        ):
            with self.subTest(skipped=skipped):
                problems = c.unity_floor_problems(dict(base, unitySkipped=skipped))
                self.assertTrue(problems and needle in problems[0], problems)

    def test_command_line_exit_codes(self):
        floors = self.dir / "floors.json"
        floors.write_text(json.dumps(UNITY), encoding="utf-8")
        args = ["--floors", str(floors), "--unity-job", "ci-il2cpp-6000.0.85f2", "--results-dir", str(self.dir)]
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(c.main(args), 1)  # no standalone-results.xml yet
        self.assertIn("standalone: ", out.getvalue())
        self.results("standalone", 455, failed=3)
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(c.main(args), 0, out.getvalue())
        self.assertIn("standalone: 455 executed (452 passed, 3 failed", out.getvalue())

    def test_duplicate_keys_in_the_floors_file_fail(self):
        # json.load keeps the last of two equal keys; a floor written twice must not silently lose one.
        self.results("standalone", 455)
        floors = self.dir / "floors.json"
        args = ["--floors", str(floors), "--unity-job", "ci-il2cpp-6000.0.85f2", "--results-dir", str(self.dir)]
        text = json.dumps(UNITY)
        for name, dup in (("platform", text.replace('{"standalone": 455}', '{"standalone": 900, "standalone": 455}')),
                          ("job", text.replace('"ci-il2cpp-6000.0.85f2": ', '"ci-il2cpp-6000.0.85f2": {"standalone": 1}, '
                                                                            '"ci-il2cpp-6000.0.85f2": ')),
                          ("top level", text[:-1] + ', "maxAboveFloor": 10, "maxAboveFloor": 10}')):
            with self.subTest(name):
                self.assertNotEqual(dup, text)
                floors.write_text(dup, encoding="utf-8")
                with contextlib.redirect_stdout(io.StringIO()) as out:
                    self.assertEqual(c.main(args), 1, out.getvalue())
                self.assertIn("cannot read", out.getvalue())
                self.assertIn("duplicate key", out.getvalue())
        floors.write_text(text, encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(c.main(args), 0, out.getvalue())

    def test_repository_floors_cover_every_unity_job(self):
        # The jobs come from every workflow with a unity-test-runner step (unity-tests.yml, and unity-samples.yml
        # since #216): each such step, per matrix value, has a floor for each platform its testMode writes, an
        # emptied results folder and a gate step.
        root = Path(__file__).resolve().parents[2]
        floors = json.loads((root / "dotnet/tests/test-floors.json").read_text(encoding="utf-8"),
                            object_pairs_hook=c.unique_keys)
        self.assertEqual(c.unity_floor_problems(floors), [])
        jobs, readers = {}, []
        for path in sorted((root / ".github/workflows").glob("*.yml")):
            workflow = path.read_text(encoding="utf-8")
            if "game-ci/unity-test-runner@" not in workflow:
                continue
            readers.append(path.name)
            found, problems = unity_jobs_from_workflow(workflow)
            self.assertEqual(problems, [], path.name)
            self.assertFalse(set(found) & set(jobs), "{}: a results folder of another workflow".format(path.name))
            jobs.update(found)
        self.assertEqual(readers, ["unity-samples.yml", "unity-tests.yml"])
        self.assertGreaterEqual(len(jobs), 4)  # 3 Mono versions + IL2CPP today
        self.assertEqual({k: set(v) for k, v in floors["unity"].items()}, jobs)

    def test_workflow_reader_catches_a_runner_job_without_a_gate(self):
        root = Path(__file__).resolve().parents[2]
        workflow = (root / ".github/workflows/unity-tests.yml").read_text(encoding="utf-8")
        third = """
  webgl-tests:
    name: WebGL
    runs-on: ubuntu-latest
    strategy:
      matrix:
        unityVersion:
          - 7000.0.0a23
          - 7000.1.0b4
    steps:
      - name: Clean
        run: rm -rf TestResults/ci-webgl-${{ matrix.unityVersion }}
      - name: Run WebGL tests
        id: webgl
        uses: game-ci/unity-test-runner@fa6ced25861c16ef56187828c43f76d00df43a23 # v4.3.2
        with:
          testMode: playmode
          artifactsPath: TestResults/ci-webgl-${{ matrix.unityVersion }}
"""
        jobs, problems = unity_jobs_from_workflow(workflow + third)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("webgl-tests: the tests writing TestResults/ci-webgl-${{ matrix.unityVersion }} need one "
                      "executed-test gate step", problems[0])
        self.assertEqual(jobs["ci-webgl-7000.0.0a23"], {"playmode"})  # alpha and beta versions are read too
        self.assertEqual(jobs["ci-webgl-7000.1.0b4"], {"playmode"})
        gate = """      - name: Gate
        if: ${{ !cancelled() && (steps.webgl.outcome == 'success' || steps.webgl.outcome == 'failure') }}
        run: >-
          python3 -B .github/scripts/check_test_counts.py --floors dotnet/tests/test-floors.json
          --unity-job ci-webgl-${{ matrix.unityVersion }} --results-dir TestResults/ci-webgl-${{ matrix.unityVersion }}
"""
        self.assertEqual(unity_jobs_from_workflow(workflow + third + gate)[1], [])
        # #320: a later runner step into the same folder runs modes again; the first step's clean step and
        # gate cover it, and the clean step may create the folder as the runner user.
        rerun = """      - name: Run the modes without results again
        id: retry1
        if: ${{ !cancelled() && steps.missing1.outputs.modes != '' }}
        uses: game-ci/unity-test-runner@fa6ced25861c16ef56187828c43f76d00df43a23 # v4.3.2
        with:
          testMode: ${{ steps.missing1.outputs.modes }}
          artifactsPath: TestResults/ci-webgl-${{ matrix.unityVersion }}
"""
        mkdir = "rm -rf TestResults/ci-webgl-${{ matrix.unityVersion }} && mkdir -p TestResults/ci-webgl-${{ matrix.unityVersion }}"
        self.assertEqual(unity_jobs_from_workflow(workflow + third + rerun + gate)[1], [])
        self.assertEqual(unity_jobs_from_workflow(
            workflow + third.replace("rm -rf TestResults/ci-webgl-${{ matrix.unityVersion }}", mkdir) + rerun + gate)[1], [])
        mutants = {
            "no clean step": (third.replace("rm -rf TestResults/ci-webgl", "rm -rf TestResults/other") + gate,
                              "no step before the tests empties"),
            "clean step creates another folder": (
                third.replace("rm -rf TestResults/ci-webgl-${{ matrix.unityVersion }}", mkdir + "/x") + gate,
                "no step before the tests empties"),
            "gate before a run again": (third + gate + rerun, "need one executed-test gate step"),
            "gate for another folder": (third + gate.replace("--results-dir TestResults/ci-webgl", "--results-dir x"),
                                        "need one executed-test gate step"),
            "gate before the tests": (third.replace("      - name: Run WebGL", gate + "      - name: Run WebGL"),
                                      "need one executed-test gate step"),
            "gate also after skipped tests": (third + gate.replace(" && (steps.webgl.outcome == 'success' || "
                                                                   "steps.webgl.outcome == 'failure')", ""),
                                              "must run when steps.webgl.outcome"),
            "no testMode": (third.replace("testMode: playmode", "testMode: everything") + gate, "a testMode of"),
        }
        for name, (text, message) in mutants.items():
            with self.subTest(name):
                problems = unity_jobs_from_workflow(workflow + text)[1]
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(message, problems[0])
        # A runner step into another folder is not a run again: it needs its own clean step and gate.
        problems = unity_jobs_from_workflow(workflow + third + rerun.replace("ci-webgl", "ci-other") + gate)[1]
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("webgl-tests: no step before the tests empties TestResults/ci-other", problems[0])
        self.assertIn("webgl-tests: the tests writing TestResults/ci-other", problems[1])
        # #322 review: continue-on-error on a Unity runner step requires a verdict step after the last runner,
        # and job-level or non-runner continue-on-error is rejected in any Unity test job.
        third_coe = third.replace("        id: webgl\n", "        id: webgl\n        continue-on-error: true\n")
        rerun_coe = rerun.replace("        id: retry1\n", "        id: retry1\n        continue-on-error: true\n")
        verdict = """      - name: Test verdict
        if: ${{ !cancelled() && (steps.webgl.outcome == 'success' || steps.webgl.outcome == 'failure') }}
        env:
          FIRST: ${{ steps.webgl.outcome }}
          RETRY1: ${{ steps.retry1.outcome }}
        run: >-
          python3 -B .github/scripts/unity_retry.py verdict --results-dir TestResults/ci-webgl-${{ matrix.unityVersion }}
          --first "$FIRST" --retry1 "$RETRY1"
"""
        self.assertEqual(unity_jobs_from_workflow(workflow + third_coe + rerun_coe + verdict + gate)[1], [])
        coe_mutants = {
            "continue-on-error runner without verdict": (
                third_coe + gate, "need one unity_retry.py verdict step after them"),
            "verdict before retry": (
                third_coe + verdict + rerun_coe + gate, "need one unity_retry.py verdict step after them"),
            "verdict missing retry outcome": (
                third_coe + rerun_coe + verdict.replace("RETRY1: ${{ steps.retry1.outcome }}\n", "") + gate,
                "must inspect every retry step's outcome"),
            "verdict without !cancelled()": (
                third_coe + rerun_coe + verdict.replace("!cancelled() && ", "") + gate,
                "must run on steps.webgl.outcome under !cancelled()"),
            "job-level continue-on-error": (
                third.replace("    runs-on: ubuntu-latest\n", "    runs-on: ubuntu-latest\n    continue-on-error: true\n") + gate,
                "job-level continue-on-error is not allowed"),
            "non-runner step continue-on-error": (
                third + gate.replace("      - name: Gate\n", "      - name: Gate\n        continue-on-error: true\n"),
                "must not use continue-on-error"),
        }
        for name, (text, message) in coe_mutants.items():
            with self.subTest(name):
                problems = unity_jobs_from_workflow(workflow + text)[1]
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(message, problems[0])
        # Putting continue-on-error on the verdict step itself is caught (as a non-runner continue-on-error too).
        problems = unity_jobs_from_workflow(
            workflow + third_coe + rerun_coe
            + verdict.replace("      - name: Test verdict\n", "      - name: Test verdict\n        continue-on-error: true\n")
            + gate)[1]
        self.assertTrue(any("must not use continue-on-error" in p for p in problems), problems)
        # And the real floors file no longer covers the workflow with a third (gated) job.
        floors = json.loads((root / "dotnet/tests/test-floors.json").read_text(encoding="utf-8"))
        jobs = unity_jobs_from_workflow(workflow + third + gate)[0]
        self.assertNotEqual({k: set(v) for k, v in floors["unity"].items()}, jobs)

    def test_workflow_reader_expands_every_matrix_key_of_the_results_folder(self):
        # #109: the coexistence job runs one Unity version per flavor; its folder names matrix.flavor.
        job = """
  flavors:
    name: Flavors
    strategy:
      matrix:
        flavor: [unitask, 'awaitable']
        unityVersion:
          - 6000.0.85f2
          - 6000.6.12f1
    steps:
      - name: Clean
        run: rm -rf TestResults/ci-x-${{ matrix.flavor }}-${{ matrix.unityVersion }}
      - name: Run
        id: x
        uses: game-ci/unity-test-runner@fa6ced25861c16ef56187828c43f76d00df43a23 # v4.3.2
        with:
          testMode: editmode
          artifactsPath: TestResults/ci-x-${{ matrix.flavor }}-${{ matrix.unityVersion }}
      - name: Gate
        if: ${{ !cancelled() && (steps.x.outcome == 'success' || steps.x.outcome == 'failure') }}
        run: >-
          python3 -B .github/scripts/check_test_counts.py --floors dotnet/tests/test-floors.json
          --unity-job ci-x-${{ matrix.flavor }}-${{ matrix.unityVersion }}
          --results-dir TestResults/ci-x-${{ matrix.flavor }}-${{ matrix.unityVersion }}
"""
        jobs, problems = unity_jobs_from_workflow("on: push\njobs:\n" + job)
        self.assertEqual(problems, [])
        self.assertEqual(sorted(jobs), ["ci-x-awaitable-6000.0.85f2", "ci-x-awaitable-6000.6.12f1",
                                        "ci-x-unitask-6000.0.85f2", "ci-x-unitask-6000.6.12f1"])
        block = job.replace("flavor: [unitask, 'awaitable']", "flavor:\n          - unitask\n          - awaitable")
        self.assertEqual(unity_jobs_from_workflow("on: push\njobs:\n" + block)[0], jobs)
        problems = unity_jobs_from_workflow("on: push\njobs:\n" + job.replace("flavor: [unitask, 'awaitable']", "os: [linux]"))[1]
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("uses matrix.flavor, but no values were found", problems[0])

if __name__ == "__main__":
    unittest.main(verbosity=1)
