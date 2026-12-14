#!/usr/bin/env python3
"""Unit tests for check_flavor_parity.py (gate 6) and check_unity_test_set.py (gates 10, 11).
Run: python3 .github/scripts/test_check_test_sets.py"""
import contextlib
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_flavor_parity as parity  # noqa: E402
import check_unity_test_set as unity  # noqa: E402
import result_names  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]


def nunit(tests):
    """An NUnit 3 file. tests: [(fullname, categories, result)]; a category on 'Fixture:<name>' goes on the fixture."""
    cases = []
    for name, categories, result in tests:
        props = "".join('<property name="Category" value="{}" />'.format(c) for c in categories if not c.startswith("Fixture:"))
        fixture_props = "".join('<property name="Category" value="{}" />'.format(c[8:]) for c in categories if c.startswith("Fixture:"))
        cases.append('<test-suite type="TestFixture" fullname="{f}"><properties>{fp}</properties>'
                     '<test-case fullname="{n}" result="{r}"><properties>{p}</properties></test-case></test-suite>'.format(
                         f=name.rsplit(".", 1)[0], fp=fixture_props, n=name, r=result, p=props))
    return '<?xml version="1.0"?><test-run total="{}">{}</test-run>'.format(len(tests), "".join(cases))


TRX = """<?xml version="1.0" encoding="utf-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><TestDefinitions>{}</TestDefinitions></TestRun>"""


def trx(names):
    defs = "".join('<UnitTest name="{m}" id="{i}"><TestMethod className="{c}" name="{m}" /></UnitTest>'.format(
        i=i, c=n.rsplit(".", 1)[0], m=n.rsplit(".", 1)[1]) for i, n in enumerate(names))
    return TRX.format(defs)


class Files(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = Path(self.tmp.name)

    def tearDown(self):
        self.tmp.cleanup()

    def write(self, name, text):
        path = self.dir / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")
        return str(path)


S = "NOPE.Tests.Suite."
UNITASK = [S + "Results.MapTests.Map_UniTask_Pending", S + "Results.MapTests.Map_Sync", S + "Kit.UniTaskDriverTests.Unary_Checks(1)",
           S + "Kit.ManualUniTaskTests.APendingTask_Completes", "NOPE.Tests.ResultTests.Result_Tap_Tests.Tap_UniTask_Legacy"]
AWAITABLE = [S + "Results.MapTests.Map_Awaitable_Pending", S + "Results.MapTests.Map_Sync", S + "Kit.AwaitableDriverTests.Unary_Checks(1)",
             S + "Kit.ManualAwaitableTests.APendingTask_Completes"]


class ParityTests(Files):
    def run_parity(self, unitask, awaitable, exceptions=""):
        u = result_names.read(self.write("u.trx", trx(unitask)))
        a = result_names.read(self.write("a.xml", nunit([(n, (), "Passed") for n in awaitable])))
        entries, problems = parity.read_exceptions(self.write("x.txt", exceptions))
        self.assertEqual(problems, [])
        return parity.check(u, a, entries)[0]

    def test_twins_pass_and_legacy_tests_do_not_count(self):
        self.assertEqual(self.run_parity(UNITASK, AWAITABLE), [])

    def test_a_renamed_or_missing_twin_fails(self):
        renamed = [n.replace("Map_UniTask_Pending", "Map_UniTask_Pending2") for n in UNITASK]
        problems = self.run_parity(renamed, AWAITABLE)
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("Map_UniTask_Pending2 (in the UniTask build) has no Awaitable twin", problems[0])
        self.assertIn("Map_Awaitable_Pending (in the Awaitable build) has no UniTask twin", problems[1])

    def test_listed_exceptions_pass_and_stale_ones_fail(self):
        only = UNITASK + [S + "Kit.UniTaskSingleAwaitTests.CountsAwaits"]
        self.assertEqual(self.run_parity(only, AWAITABLE, "// c\n" + S + "Kit.UniTaskSingleAwaitTests.CountsAwaits  #63 why\n"), [])
        problems = self.run_parity(UNITASK, AWAITABLE, S + "Kit.UniTaskSingleAwaitTests.CountsAwaits  #63 why\n"
                                   + S + "Results.MapTests.Map_UniTask_Pending  #1 why\n")
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("CountsAwaits no longer exists", problems[0])
        self.assertIn("Map_UniTask_Pending now has a twin", problems[1])

    def test_malformed_exception_lines_fail(self):
        entries, problems = parity.read_exceptions(self.write("x.txt", "Name.Only\nA.B  #12\nA.C #3 ok\nA.C #3 ok\n"))
        self.assertEqual(len(problems), 3, problems)

    def test_the_repository_exceptions_file_is_well_formed(self):
        entries, problems = parity.read_exceptions(str(ROOT / "dotnet/tests/flavor-parity-exceptions.txt"))
        self.assertEqual(problems, [])
        self.assertTrue(entries)


SMOKE = {"unitask": [S + "UnitySmoke.UniTaskSmokeTests.Chain_UniTask_Later"],
         "awaitable": [S + "UnitySmoke.AwaitableSmokeTests.Chain_Awaitable_Later"]}


class UnityRunTests(Files):
    def run_unity(self, unity_tests, dotnet_tests, flavor="unitask"):
        self.write("job/playmode-results.xml", nunit(unity_tests))
        self.write("job/editmode-results.xml", nunit([]))
        dotnet = self.write("dotnet.xml", nunit(dotnet_tests))
        return unity.check_run(flavor, str(self.dir / "job"), dotnet, SMOKE)[0]

    def base(self):
        shared = [(S + "Results.MapTests.Map_UniTask_Pending", (), "Passed"),
                  ("NOPE.Tests.MaybeTests.Maybe_Bind_Tests.BindAsync_X", (), "Passed")]
        unity_tests = shared + [(SMOKE["unitask"][0], ("Fixture:UnityOnly",), "Passed"),
                                (S + "Allocation.T.Skipped", (), "Skipped")]
        dotnet_tests = [(n + "()" if "Bind" in n else n, c, r) for n, c, r in shared] + [
            (S + "Kit.AllocAssertTests.Bytes", ("DotnetOnly",), "Passed"), (S + "Allocation.T.Skipped", (), "Passed")]
        return unity_tests, dotnet_tests

    def test_equal_sets_pass(self):
        self.assertEqual(self.run_unity(*self.base()), [])

    def test_a_test_on_one_side_without_its_category_fails(self):
        u, d = self.base()
        problems = self.run_unity(u + [(S + "SuiteConventionTests.UnityOnlyCheck", (), "Passed")],
                                  d + [(S + "Kit.ShimTests.DotnetOnlyCheck", (), "Passed")])
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("UnityOnlyCheck ran in Unity but the .NET UniTask build has no such test", problems[0])
        self.assertIn("DotnetOnlyCheck is in the .NET UniTask build but not in this Unity run", problems[1])

    def test_a_removed_or_failed_smoke_test_or_the_wrong_flavor_fails(self):
        u, d = self.base()
        problems = self.run_unity([t for t in u if "Smoke" not in t[0]], d)
        self.assertEqual(problems, ["gate 11: the UniTask smoke test {} is not in this run".format(SMOKE["unitask"][0])])
        failed = [(n, c, "Failed" if "Smoke" in n else r) for n, c, r in u]
        self.assertIn("did not pass (Failed)", self.run_unity(failed, d)[0])
        wrong = u + [(SMOKE["awaitable"][0], ("UnityOnly",), "Passed")]
        self.assertIn("compiled the wrong define", self.run_unity(wrong, d)[0])

    def test_the_legacy_tests_of_an_awaitable_run_match_the_unitask_build_but_suite_tests_do_not(self):
        legacy = "NOPE.Tests.ResultTests.Result_Map_Tests.Map_Sync"
        unity_tests = [(S + "Results.MapTests.Map_Awaitable_Pending", (), "Passed"), (legacy, (), "Passed"),
                       (SMOKE["awaitable"][0], ("UnityOnly",), "Passed"), (S + "Results.MapTests.Map_Sync", (), "Passed")]
        self.write("job/playmode-results.xml", nunit(unity_tests))
        awaitable = self.write("a.xml", nunit([(S + "Results.MapTests.Map_Awaitable_Pending", (), "Passed")]))
        unitask = self.write("u.xml", nunit([(legacy, (), "Passed"), (S + "Results.MapTests.Map_Sync", (), "Passed")]))
        problems, report = unity.check_run("awaitable", str(self.dir / "job"), awaitable, SMOKE, unitask)
        self.assertEqual(problems, ["gate 10: {}Results.MapTests.Map_Sync ran in Unity but the .NET Awaitable build has no "
                                    "such test. A test that only Unity compiles needs [Category(\"UnityOnly\")]".format(S)])
        self.assertIn("gate 10: 1 legacy test(s) outside the suite ran in Unity", report[1])
        problems, _ = unity.check_run("awaitable", str(self.dir / "job"), awaitable, SMOKE)
        self.assertEqual(len(problems), 2, problems)

    def test_a_fixture_that_failed_in_its_teardown_fails_the_run(self):
        u, d = self.base()
        xml = nunit(u).replace("<test-run total", '<test-run result="Failed(Child)" total').replace(
            '<test-run result="Failed(Child)" total="{}">'.format(len(u)),
            '<test-run result="Failed(Child)" total="{}"><test-suite type="SetUpFixture" fullname="UnobservedExceptionFixture" '
            'result="Failed" label="Error" site="TearDown"><failure><message><![CDATA[TearDown : NUnit.Framework.'
            'AssertionException : 3 unobserved exception(s) reported during the run (gate 9, #54):\n  [UniTask] x]]>'
            '</message></failure>'.format(len(u))).replace("</test-run>", "</test-suite></test-run>")
        self.write("job/playmode-results.xml", xml)
        self.write("job/editmode-results.xml", nunit([]))
        problems = unity.check_run("unitask", str(self.dir / "job"), self.write("dotnet.xml", nunit(d)), SMOKE)[0]
        self.assertEqual(problems, ["gate 9: playmode-results.xml: SetUpFixture UnobservedExceptionFixture failed in its "
                                    "TearDown: TearDown : NUnit.Framework.AssertionException : 3 unobserved exception(s) "
                                    "reported during the run (gate 9, #54). The Unity runner passes a run in which no "
                                    "test case failed; this step fails it"])

    def test_missing_results_fail(self):
        dotnet = self.write("dotnet.xml", nunit([]))
        self.assertIn("no results folder", unity.check_run("unitask", str(self.dir / "nothing"), dotnet, SMOKE)[0][0])
        self.write("job/playmode-results.xml", "<test-run><test-case")
        self.assertIn("playmode-results.xml", unity.check_run("unitask", str(self.dir / "job"), dotnet, SMOKE)[0][0])


class SmokeSourcesTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = self.tmp.name
        subprocess.run(["git", "init", "-q", self.root], check=True)
        path = Path(self.root, "Assets/Tests/Suite/UnitySmoke/UniTaskSmokeTests.cs")
        path.parent.mkdir(parents=True)
        path.write_text("namespace NOPE.Tests.Suite.UnitySmoke\n{\n public sealed class UniTaskSmokeTests\n {\n"
                        "  [UnityTest]\n  [Timeout(30000)]\n  public IEnumerator Chain_UniTask_Later() { yield return null; }\n"
                        "  private static IEnumerator Run() { yield break; }\n }\n}\n", encoding="utf-8")
        subprocess.run(["git", "-C", self.root, "add", "."], check=True)

    def tearDown(self):
        self.tmp.cleanup()

    def test_list_and_sources_agree(self):
        self.assertEqual(unity.check_sources(self.root, {"unitask": SMOKE["unitask"], "awaitable": []})[0], [])

    def test_a_removed_or_unlisted_smoke_test_fails(self):
        problems = unity.check_sources(self.root, {"unitask": [], "awaitable": SMOKE["awaitable"]})[0]
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("does not list it", problems[0])
        self.assertIn("has no such [UnityTest]", problems[1])

    def test_a_format_character_in_a_smoke_source_fails_closed(self):
        path = Path(self.root, "Assets/Tests/Suite/UnitySmoke/UniTaskSmokeTests.cs")
        path.write_text("namespace NOPE.Tests.Suite.UnitySmoke\n{\n public sealed class UniTaskSmokeTests\n {\n"
                        "  [Unity\u200cTest]\n  public IEnumerator Chain_UniTask_Later() { yield return null; }\n }\n}\n",
                        encoding="utf-8")
        problems = unity.check_sources(self.root, {"unitask": SMOKE["unitask"], "awaitable": []})[0]
        self.assertTrue(any("a format character U+200C" in p for p in problems), problems)

    def test_the_repository_list_is_well_formed(self):
        # Whether it matches the sources is the gate step of .NET CI, not a self-test.
        smoke, problems = unity.read_smoke(str(ROOT / "dotnet/tests/unity-smoke-tests.json"))
        self.assertEqual(problems, [])

    def test_command_line(self):
        good = Path(self.root, "good.json")
        good.write_text(json.dumps({"unitask": SMOKE["unitask"], "awaitable": []}), encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(unity.main(["sources", "--smoke", str(good), "--root", self.root]), 0)
        bad = Path(self.root, "smoke.json")
        bad.write_text(json.dumps({"unitask": "x"}), encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(unity.main(["sources", "--smoke", str(bad), "--root", self.root]), 1)


if __name__ == "__main__":
    unittest.main()
