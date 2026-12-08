#!/usr/bin/env python3
"""Unit tests for check_analyzer_binary.py. Run: python3 .github/scripts/test_check_analyzer_binary.py"""
import contextlib
import io
import os
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_analyzer_binary as c  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
META = (REPO / c.COMMITTED).with_name("NOPE.Analyzers.dll.meta")


class CompareTests(unittest.TestCase):
    def test_equal_bytes_have_no_problem(self):
        self.assertEqual([], c.compare(b"MZ\x00abc", b"MZ\x00abc"))

    def test_one_changed_byte_is_named(self):
        problems = c.compare(b"MZ\x00abc", b"MZ\x00abd")
        self.assertEqual(1, len(problems))
        self.assertIn("first difference at byte 5", problems[0])
        self.assertIn(c.sha256(b"MZ\x00abc"), problems[0])
        self.assertIn(c.sha256(b"MZ\x00abd"), problems[0])
        self.assertIn("--write", problems[0])

    def test_longer_or_shorter_file_differs_at_the_end_of_the_shorter(self):
        self.assertIn("first difference at byte 3", c.compare(b"MZ\x00", b"MZ\x00abc")[0])
        self.assertIn("first difference at byte 3", c.compare(b"MZ\x00abc", b"MZ\x00")[0])
        self.assertIn("first difference at byte 0", c.compare(b"", b"MZ")[0])


class MetaTests(unittest.TestCase):
    def setUp(self):
        self.meta = META.read_text(encoding="utf-8")

    def test_committed_meta_is_accepted(self):
        self.assertEqual([], c.meta_problems(self.meta))

    def test_missing_label_fails(self):
        problems = c.meta_problems(self.meta.replace("labels:\n- RoslynAnalyzer\n", ""))
        self.assertEqual(1, len(problems))
        self.assertIn("label RoslynAnalyzer is missing", problems[0])

    def test_label_is_case_sensitive(self):
        self.assertIn("label RoslynAnalyzer is missing", c.meta_problems(self.meta.replace("- RoslynAnalyzer", "- roslynanalyzer"))[0])

    def test_other_labels_next_to_it_are_fine(self):
        self.assertEqual([], c.meta_problems(self.meta.replace("- RoslynAnalyzer\n", "- Other\n- RoslynAnalyzer\n")))

    def test_any_platform_enabled_fails(self):
        text = self.meta.replace("      Any: \n    second:\n      enabled: 0", "      Any: \n    second:\n      enabled: 1")
        self.assertNotEqual(text, self.meta)
        problems = c.meta_problems(text)
        self.assertTrue(any("'Any:' entry with 'enabled: 0'" in p for p in problems), problems)
        self.assertTrue(any("has enabled: 1" in p for p in problems), problems)

    def test_editor_enabled_fails(self):
        text = self.meta.replace("      Editor: Editor\n    second:\n      enabled: 0", "      Editor: Editor\n    second:\n      enabled: 1")
        self.assertNotEqual(text, self.meta)
        self.assertTrue(any("'Editor: Editor' entry" in p for p in c.meta_problems(text)))

    def test_one_standalone_platform_enabled_fails(self):
        text = self.meta.replace("      Standalone: Win64\n    second:\n      enabled: 0", "      Standalone: Win64\n    second:\n      enabled: 1")
        self.assertNotEqual(text, self.meta)
        problems = c.meta_problems(text)
        self.assertEqual(1, len(problems))
        self.assertIn("'Standalone: Win64' has enabled: 1", problems[0])

    def test_meta_without_platform_data_fails(self):
        text = self.meta[:self.meta.index("  platformData:")] + "  userData: \n"
        problems = c.meta_problems(text)
        self.assertTrue(any("'Any:' entry" in p for p in problems), problems)
        self.assertTrue(any("'Editor: Editor' entry" in p for p in problems), problems)

    def test_default_importer_meta_fails(self):
        problems = c.meta_problems("fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\nDefaultImporter:\n  userData: \n")
        self.assertTrue(any("not a PluginImporter" in p for p in problems), problems)


class MainTests(unittest.TestCase):
    """main() against a copy of the layout: no dotnet build here (--no-build), the bytes are stand-ins."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.repo = Path(self.tmp.name)
        self.built = self.repo / c.BUILT
        self.committed = self.repo / c.COMMITTED
        self.built.parent.mkdir(parents=True)
        self.committed.parent.mkdir(parents=True)
        self.built.write_bytes(b"MZ\x00built")
        self.committed.write_bytes(b"MZ\x00built")
        Path(str(self.committed) + ".meta").write_text(META.read_text(encoding="utf-8"), encoding="utf-8")

    def tearDown(self):
        self.tmp.cleanup()

    def run_main(self, *argv):
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = c.main(list(argv), repo=str(self.repo))
        return code, out.getvalue(), err.getvalue()

    def test_equal_passes(self):
        code, out, err = self.run_main("--no-build")
        self.assertEqual(0, code, err)
        self.assertIn("ok: ", out)

    def test_different_fails(self):
        self.committed.write_bytes(b"MZ\x00stale")
        code, _out, err = self.run_main("--no-build")
        self.assertEqual(1, code)
        self.assertIn("is not the build output of its sources", err)

    def test_missing_build_output_fails(self):
        self.built.unlink()
        code, _out, err = self.run_main("--no-build")
        self.assertEqual(1, code)
        self.assertIn("no build output", err)

    def test_missing_committed_dll_or_meta_fails(self):
        self.committed.unlink()
        code, _out, err = self.run_main("--no-build")
        self.assertEqual(1, code)
        self.assertIn("does not exist; run with --write", err)
        self.committed.write_bytes(b"MZ\x00built")
        Path(str(self.committed) + ".meta").unlink()
        code, _out, err = self.run_main("--no-build")
        self.assertEqual(1, code)
        self.assertIn(".meta does not exist", err)

    def test_bad_meta_fails(self):
        Path(str(self.committed) + ".meta").write_text("fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\n", encoding="utf-8")
        code, _out, err = self.run_main("--no-build")
        self.assertEqual(1, code)
        self.assertIn("label RoslynAnalyzer is missing", err)

    def test_write_copies_the_build_output(self):
        self.committed.write_bytes(b"MZ\x00stale")
        code, out, err = self.run_main("--no-build", "--write")
        self.assertEqual(0, code, err)
        self.assertEqual(b"MZ\x00built", self.committed.read_bytes())
        self.assertIn("wrote ", out)


class RepositoryTests(unittest.TestCase):
    def test_dll_is_binary_for_git(self):
        attributes = (REPO / ".gitattributes").read_text(encoding="utf-8")
        self.assertIn("*.dll binary", attributes.splitlines())

    def test_committed_dll_is_a_pe_file(self):
        self.assertEqual(b"MZ", (REPO / c.COMMITTED).read_bytes()[:2])


if __name__ == "__main__":
    unittest.main(verbosity=1)
