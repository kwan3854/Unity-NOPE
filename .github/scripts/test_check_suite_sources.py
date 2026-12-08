#!/usr/bin/env python3
"""Unit tests for check_suite_sources.py (gates 7, 8, 14). Run: python3 .github/scripts/test_check_suite_sources.py"""
import contextlib
import io
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_suite_sources as c  # noqa: E402


class Repo(unittest.TestCase):
    """A throwaway git repository; files are added to the index (git ls-files is what the gates read)."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = self.tmp.name
        subprocess.run(["git", "init", "-q", self.root], check=True)

    def tearDown(self):
        self.tmp.cleanup()

    def add(self, rel, text="", meta=True):
        path = Path(self.root, rel)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")
        files = [rel]
        if meta:
            Path(self.root, rel + ".meta").write_text("guid: x\n", encoding="utf-8")
            files.append(rel + ".meta")
        subprocess.run(["git", "-C", self.root, "add", "--"] + files, check=True)


SOURCE = """using NUnit.Framework;
namespace NOPE.Tests.Suite
{{
    public sealed class T
    {{
{body}
    }}
}}
"""


class StripTests(unittest.TestCase):
    def test_comments_and_strings_are_blanked_with_offsets_kept(self):
        text = 'a // UniTask.Delay\nb /* Stopwatch */ "Thread.Sleep" @"x""y" \'"\' c'
        code = c.strip_code(text)
        self.assertEqual(len(code), len(text))
        self.assertNotIn("Delay", code)
        self.assertNotIn("Stopwatch", code)
        self.assertNotIn("Sleep", code)
        self.assertTrue(code.rstrip().endswith("c"))
        self.assertIn('"Thread.Sleep"', c.strip_code(text, keep_strings=True))


class ShapeTests(Repo):
    def shape(self, body, rel="Assets/Tests/Suite/A.cs"):
        self.add(rel, SOURCE.format(body=body))
        return c.check_shape(self.root)

    def test_a_synchronous_test_passes(self):
        self.assertEqual(self.shape("[Test]\npublic void Map_UniTask_X() { }\n[TestCase(1, \"a]\")]\npublic void Y(int a, string b) { }"), [])

    def test_async_tests_fail(self):
        for body in ("[Test]\npublic async Task Map_UniTask_X() { }",
                     "[Test]\npublic async void X() { }",
                     "[TestCase(1)]\npublic UniTask X(int a) => default;",
                     "[Test, Category(\"A\")]\npublic System.Threading.Tasks.Task<int> X() => null;",
                     "[NUnit.Framework.TestAttribute]\npublic Awaitable X() => null;"):
            with self.subTest(body=body):
                problems = self.shape(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("asynchronous test", problems[0])
                self.assertIn("Assets/Tests/Suite/A.cs:", problems[0])

    def test_an_async_helper_is_not_a_test(self):
        self.assertEqual(self.shape("private static async Task Helper() { }\n[Test]\npublic void X() { }"), [])

    def test_unity_test_only_in_the_smoke_set(self):
        problems = self.shape("[UnityTest]\npublic IEnumerator X() { yield return null; }")
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("[UnityTest] outside Suite/UnitySmoke", problems[0])
        problems = self.shape("[UnityTest]\npublic IEnumerator X() { yield return null; }", rel="Assets/Tests/Suite/UnitySmoke/S.cs")
        self.assertEqual([p for p in problems if "UnitySmoke/S.cs" in p], [])

    def test_waits_fail_outside_the_smoke_set_even_in_unity_only_code(self):
        problems = self.shape("#if UNITY_5_3_OR_NEWER\n[Test]\npublic void X() { UniTask.Delay(10).Forget(); "
                              "var a = Awaitable.NextFrameAsync(); }\n#endif")
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("UniTask.Delay", problems[0])
        self.assertIn("Awaitable.NextFrameAsync", problems[1])

    def test_banned_names_in_comments_or_strings_and_in_the_smoke_set_pass(self):
        self.assertEqual(self.shape("// UniTask.Delay(1)\n[Test]\npublic void X() { var s = \"Thread.Sleep\"; }"), [])
        self.assertEqual(self.shape("[UnityTest]\npublic IEnumerator X() { yield return UniTask.NextFrame().ToCoroutine(); }",
                                    rel="Assets/Tests/Suite/UnitySmoke/S.cs"), [])

    def test_the_kit_is_checked_and_legacy_folders_are_not(self):
        self.add("Assets/Tests/TestKit/K.cs", "class K { void F() { var w = System.Diagnostics.Stopwatch.StartNew(); } }")
        self.add("Assets/Tests/ResultTests/L.cs", SOURCE.format(body="[Test]\npublic async Task X() { await UniTask.Delay(1); }"))
        problems = c.check_shape(self.root)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("Assets/Tests/TestKit/K.cs", problems[0])


class SkipTests(Repo):
    def skips(self, body, rel="Assets/Tests/Suite/A.cs", states=None):
        self.add(rel, SOURCE.format(body=body))
        states = states or {}
        return c.check_skips(self.root, "o/r", False, state=lambda repo, n: states.get(n, "open"))[0]

    def test_reasons_with_an_open_issue_pass(self):
        body = ("[Test, Ignore(\"waits for #73\")]\npublic void A() { }\n"
                "[TestCase(1, Ignore = \"#64 later\")]\npublic void B(int a) { }\n"
                "[TestCase(2, Explicit = true, Reason = \"slow, #65\")]\npublic void C(int a) { }\n"
                "[Test]\npublic void D() { Assert.Ignore(\"not on this runtime (#66)\"); }\n"
                "[Test]\npublic void E() { Assert.Inconclusive($\"see #67\"); }\n"
                "static object F = new TestCaseData(1).Explicit(\"#68\");")
        self.assertEqual(self.skips(body), [])

    def test_reasons_without_an_issue_fail(self):
        for body, construct in (("[Test]\n[Ignore(\"flaky\")]\npublic void A() { }", "[Ignore]"),
                                ("[Explicit]\n[Test]\npublic void A() { }", "[Explicit]"),
                                ("[TestCase(1, Ignore = \"later\")]\npublic void B(int a) { }", "Ignore = in an attribute"),
                                ("[TestCase(1, Explicit = true)]\npublic void B(int a) { }", "Explicit = in an attribute"),
                                ("[Test]\npublic void D() { Assert.Ignore(\"no\"); }", "Assert.Ignore"),
                                ("[Test]\npublic void D() { Assert.Inconclusive(); }", "Assert.Inconclusive"),
                                ("static object F = new TestCaseData(1).Ignore(\"no\");", ".Ignore(...)"),
                                ("[Test]\npublic void D() { var n = 5; Assert.Ignore(\"see #\" + n); }", "Assert.Ignore")):
            with self.subTest(body=body):
                problems = self.skips(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(construct + " without an issue", problems[0])

    def test_a_closed_issue_or_a_pull_request_fails(self):
        problems = self.skips("[Test, Ignore(\"#10\")]\npublic void A() { }\n[Test, Ignore(\"#11\")]\npublic void B() { }",
                              states={10: "closed", 11: "pull request"})
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("names #10, which is closed", problems[0])
        self.assertIn("names #11, which is pull request", problems[1])

    def test_offline_checks_the_reasons_only(self):
        self.add("Assets/Tests/Suite/A.cs", SOURCE.format(body="[Test, Ignore(\"#10\")]\npublic void A() { }"))
        problems, report = c.check_skips(self.root, "o/r", True, state=lambda repo, n: self.fail("asked GitHub"))
        self.assertEqual(problems, [])
        self.assertEqual(len(report), 1)

    def test_kit_helpers_are_checked_at_their_call_sites(self):
        self.add("Assets/Tests/TestKit/AllocAssert.cs",
                 "public static class AllocAssert {\n public static void RequireOptimizedCode(int issue)\n {\n"
                 "  if (OptimizedCode) return;\n  Assert.Ignore(\"not optimized (#\" + issue + \").\");\n }\n}")
        self.add("Assets/Tests/Suite/Kit/AllocAssertTests.cs", "class K { void F() { AllocAssert.RequireOptimizedCode(1); } }")
        problems = self.skips("[Test]\npublic void A() { AllocAssert.RequireOptimizedCode(72); }\n"
                              "[Test]\npublic void B() { AllocAssert.RequireOptimizedCode(Issue); }",
                              states={1: "closed", 72: "open"})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("RequireOptimizedCode(Issue): pass the issue as a number", problems[0])

    def test_a_forwarded_issue_outside_a_helper_fails(self):
        self.add("Assets/Tests/TestKit/Other.cs",
                 "public static class Other {\n public static void Skip(int issue)\n {\n  Assert.Ignore(\"x #\" + issue);\n }\n}")
        problems = c.check_skips(self.root, "o/r", True)[0]
        self.assertEqual(len(problems), 1, problems)


class MetaTests(Repo):
    def meta(self):
        return c.check_meta(self.root)[0]

    def base(self):
        Path(self.root, "Assets/Tests.meta").parent.mkdir(parents=True, exist_ok=True)
        self.add("Assets/Tests/Suite/A.cs")
        for folder in ("Assets/Tests", "Assets/Tests/Suite"):
            Path(self.root, folder + ".meta").write_text("guid: f\n", encoding="utf-8")
            subprocess.run(["git", "-C", self.root, "add", folder + ".meta"], check=True)

    def test_complete_tree_passes_and_hidden_names_need_no_meta(self):
        self.base()
        self.add("Assets/Tests/.editorconfig", meta=False)
        self.add("Assets/Tests/Docs~/x.md", meta=False)
        self.assertEqual(self.meta(), [])

    def test_missing_meta_of_a_file_or_a_folder_fails(self):
        self.base()
        self.add("Assets/Tests/Suite/New/B.cs", meta=False)
        problems = self.meta()
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("Assets/Tests/Suite/New: no New.meta", problems[0])
        self.assertIn("Assets/Tests/Suite/New/B.cs: no B.cs.meta", problems[1])

    def test_orphan_meta_fails(self):
        self.base()
        Path(self.root, "Assets/Tests/Suite/Gone.cs.meta").write_text("guid: g\n", encoding="utf-8")
        subprocess.run(["git", "-C", self.root, "add", "Assets/Tests/Suite/Gone.cs.meta"], check=True)
        problems = self.meta()
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("orphan .meta", problems[0])


class CommandLineTests(Repo):
    # The gate steps of .NET CI check the repository itself; these tests use a throwaway one, so that a
    # violation in the repository fails its gate step and not the self-tests as well.
    def test_exit_codes(self):
        for folder in ("Assets/Tests", "Assets/Tests/Suite"):
            Path(self.root, folder).mkdir(parents=True, exist_ok=True)
            Path(self.root, folder + ".meta").write_text("guid: f\n", encoding="utf-8")
            subprocess.run(["git", "-C", self.root, "add", folder + ".meta"], check=True)
        self.add("Assets/Tests/Suite/A.cs", SOURCE.format(body="[Test]\npublic void X() { }"))
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(c.main(["shape", "--root", self.root]), 0)
            self.assertEqual(c.main(["meta", "--root", self.root]), 0)
            self.assertEqual(c.main(["skips", "--root", self.root, "--offline"]), 0)
            self.add("Assets/Tests/Suite/B.cs", SOURCE.format(body="[Test, Ignore(\"later\")]\npublic async Task Y() { }"),
                     meta=False)
            self.assertEqual(c.main(["shape", "--root", self.root]), 1)
            self.assertEqual(c.main(["meta", "--root", self.root]), 1)
            self.assertEqual(c.main(["skips", "--root", self.root, "--offline"]), 1)
        with contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as e:
            c.main(["nonsense"])
        self.assertEqual(e.exception.code, 2)


if __name__ == "__main__":
    unittest.main()
