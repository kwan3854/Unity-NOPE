#!/usr/bin/env python3
"""Tests of check_doc_links.py (#232). Run: python3 -B .github/scripts/test_check_doc_links.py"""
import contextlib
import io
import json
import os
import re
import sys
import tempfile
import unittest
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_doc_links as L  # noqa: E402


def quiet(fn, *args, **kwargs):
    out = io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(io.StringIO()):
        return fn(*args, **kwargs), out.getvalue()


class SlugTests(unittest.TestCase):
    """GitHub's anchors of headings the READMEs and guides have had."""

    def test_headings_of_the_readmes(self):
        cases = {
            "Result\\<T,E\\> Usage": "resultte-usage",
            "Quick “Before & After”": "quick-before--after",
            "Motivation & Identity": "motivation--identity",
            "NOPE_UNITASK or NOPE_AWAITABLE": "nope_unitask-or-nope_awaitable",
            "Sync ↔ Async bridging": "sync--async-bridging",
            "5) Unity Object Liveness (Destroyed Objects)": "5-unity-object-liveness-destroyed-objects",
            "E-1. `Unit` and `Result` collide with R3": "e-1-unit-and-result-collide-with-r3",
            "Code size on Unity 6000.0.85f2, Linux (ELF64): what each library adds to an IL2CPP player":
                "code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player",
            "You strip with *High*": "you-strip-with-high",
            "Your async code is on `Task` or `ValueTask`": "your-async-code-is-on-task-or-valuetask",
            "6) 컨텍스트가 필요한 파이프라인": "6-컨텍스트가-필요한-파이프라인",
            "5) Unityオブジェクトの生存確認（破棄されたオブジェクト）": "5-unityオブジェクトの生存確認破棄されたオブジェクト",
            "簡単な「ビフォー＆アフター」": "簡単なビフォーアフター",
            "你用 *High* 剥离": "你用-high-剥离",
            "**Bold** and _em_ and [a link](x.md)": "bold-and-em-and-a-link",
            "snake_case_name stays": "snake_case_name-stays",
            "A <code>tag</code> goes": "a-tag-goes",
        }
        for heading, want in cases.items():
            self.assertEqual(L.slug(heading), want, heading)


class FileTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.root = os.path.realpath(self.dir.name)
        self.patch = mock.patch.object(L, "REPO", self.root)
        self.patch.start()
        L.ANCHORS.clear()

    def tearDown(self):
        self.patch.stop()
        L.ANCHORS.clear()
        self.dir.cleanup()

    def write(self, name, text):
        path = os.path.join(self.root, name)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as fh:
            fh.write(text)
        return path

    def problems(self, name, text):
        return L.check_file(self.write(name, text))

    def test_good_links_pass(self):
        self.write("guide/page.md", "# Page\n\n## Two words\n\n## Two words\n\n<a id=\"old-name\"></a>\n")
        self.write("img/chart.svg", "<svg/>")
        text = "\n".join([
            "# Readme", "## Local", "[here](#local) [there](guide/page.md#two-words) [dup](guide/page.md#two-words-1)",
            "[old](guide/page.md#old-name) [folder](guide) [web](https://example.com/x#y) [mail](mailto:a@b.c)",
            '<a href="guide/page.md"><img src="img/chart.svg" alt=""></a>',
            '<source srcset="img/chart.svg 1x, img/chart.svg 2x">',
            "![chart](img/chart.svg \"title\")", "[ref]: guide/page.md#page", "[source](tool.py#L10-L12)", ""])
        self.write("tool.py", "")
        self.assertEqual(self.problems("README.md", text), [])

    def test_a_missing_file_and_a_missing_anchor_fail(self):
        self.write("guide/page.md", "# Page\n")
        got = self.problems("README.md", "[a](guide/gone.md) [b](guide/page.md#gone) [c](#nowhere)\n")
        self.assertEqual(len(got), 3, got)
        self.assertIn("README.md:1: guide/gone.md names no file", got[0])
        self.assertIn("guide/page.md#gone names no heading or id of guide/page.md", got[1])
        self.assertIn("#nowhere names no heading or id of README.md", got[2])

    def test_html_and_images_are_checked(self):
        got = self.problems("README.md", '<img src="gone.svg">\n<source srcset="gone-dark.svg">\n![x](gone.png)\n')
        self.assertEqual(len(got), 3, got)

    def test_code_is_not_a_link(self):
        text = "```md\n[a](gone.md)\n```\n\n   ~~~\n   <img src=\"gone.svg\">\n   ~~~\n\nText `[b](gone.md)` here.\n" \
               "> ```csharp\n> [c](gone.md)\n> ```\n"
        self.assertEqual(self.problems("README.md", text), [])

    def test_a_heading_in_code_is_not_an_anchor(self):
        got = self.problems("README.md", "```\n# Not a heading\n```\n[x](#not-a-heading)\n")
        self.assertEqual(len(got), 1, got)

    def test_an_anchor_into_a_file_that_is_not_markdown(self):
        self.write("tool.py", "")
        got = self.problems("README.md", "[x](tool.py#L3) [y](tool.py#section)\n")
        self.assertEqual(len(got), 1, got)
        self.assertIn("is not a Markdown file", got[0])

    def test_an_anchor_defined_twice_fails(self):
        got = self.problems("README.md", "## Install\n\n<a id=\"install\"></a>\n")
        self.assertEqual(got, ["README.md: the anchor #install is defined 2 times"])

    def test_a_link_out_of_the_repository_fails(self):
        got = self.problems("docs/page.md", "[x](../../outside.md)\n")
        self.assertEqual(len(got), 1, got)

    def test_encoded_paths_and_anchors(self):
        self.write("my guide/page.md", "## 비동기 파이프라인\n")
        got = self.problems("README.md", "[x](my%20guide/page.md#%EB%B9%84%EB%8F%99%EA%B8%B0-%ED%8C%8C%EC%9D%B4%ED%94"
                                         "%84%EB%9D%BC%EC%9D%B8)\n")
        self.assertEqual(got, [])

    def test_required_anchors(self):
        path = self.write("README.md", "## Analyzers\n\n<a id=\"old-section\"></a>\n")
        spec = {"anchors": ["analyzers", "old-section", "gone-section"], "why": "keep it"}
        self.assertEqual(L.required(path, spec), ["README.md: the anchor #gone-section is gone; keep it"])

    def test_main_fails_on_a_problem_and_passes_without(self):
        bad = self.write("README.md", "[x](gone.md)\n")
        spec = self.write("anchors.json", json.dumps({"_comment": "x", "README.md": {"anchors": ["top"]}}))
        with mock.patch.object(L, "ANCHORS_FILE", spec):
            code, out = quiet(L.main, [bad])
            self.assertEqual(code, 1)
            self.assertIn("::error title=Documentation links::README.md:1: gone.md names no file", out)
            self.assertIn("the anchor #top is gone", out)
            self.write("README.md", "# Top\n")
            L.ANCHORS.clear()
            code, out = quiet(L.main, [bad])
            self.assertEqual(code, 0, out)


class RepositoryTests(unittest.TestCase):
    def setUp(self):
        L.ANCHORS.clear()

    def test_the_documentation_passes(self):
        code, out = quiet(L.main, [])
        self.assertEqual(code, 0, out)

    def test_every_doc_pattern_matches_a_file(self):
        for pattern in L.DOCS:
            self.assertTrue(L.glob.glob(os.path.join(L.REPO, pattern), recursive=True), pattern)

    def test_the_analyzers_help_link_is_required(self):
        """Rules.cs sends a reader from the IDE to README.md#<anchor>: the anchor must stay."""
        with open(os.path.join(L.REPO, "dotnet", "src", "NOPE.Analyzers", "Rules.cs"), encoding="utf-8") as fh:
            links = re.findall(r"github\.com/kwan3854/Unity-NOPE#([\w-]+)", fh.read())
        self.assertTrue(links)
        with open(L.ANCHORS_FILE, encoding="utf-8") as fh:
            spec = json.load(fh)
        for a in links:
            self.assertIn(a, spec["README.md"]["anchors"])

    def test_every_readme_has_its_required_anchors_listed(self):
        with open(L.ANCHORS_FILE, encoding="utf-8") as fh:
            spec = json.load(fh)
        for name in ("README.md", "README-KR.md", "README-JP.md", "README-CN.md"):
            self.assertIn(name, spec)
            self.assertGreater(len(spec[name]["anchors"]), 30, name)


if __name__ == "__main__":
    unittest.main()
