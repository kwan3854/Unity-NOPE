#!/usr/bin/env python3
"""Unit tests for unity_compiler_arguments.py. Run: python3 .github/scripts/test_unity_compiler_arguments.py"""
import contextlib
import io
import os
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import unity_compiler_arguments as u  # noqa: E402

BEFORE = "  scriptingDefineSymbols:\n    Standalone: NOPE_UNITASK\n"
AFTER = "  platformArchitecture: {}\n  scriptingBackend:\n    Android: 1\n"


def settings(block):
    return "PlayerSettings:\n" + BEFORE + block + AFTER


class AddArgumentTests(unittest.TestCase):
    def test_empty_map_becomes_a_block_with_the_target(self):
        text, changed = u.add_argument(settings("  additionalCompilerArguments: {}\n"), "Standalone", "-optimize+")
        self.assertTrue(changed)
        self.assertEqual(settings("  additionalCompilerArguments:\n    Standalone:\n    - -optimize+\n"), text)

    def test_argument_is_appended_to_the_arguments_of_the_target(self):
        block = "  additionalCompilerArguments:\n    Standalone:\n    - -nullable\n    Android:\n    - -warnaserror\n"
        text, changed = u.add_argument(settings(block), "Standalone", "-optimize+")
        self.assertTrue(changed)
        self.assertEqual(
            settings("  additionalCompilerArguments:\n    Standalone:\n    - -nullable\n    - -optimize+\n    Android:\n    - -warnaserror\n"),
            text)

    def test_target_is_added_after_the_other_targets(self):
        block = "  additionalCompilerArguments:\n    Android:\n    - -warnaserror\n"
        text, changed = u.add_argument(settings(block), "Standalone", "-optimize+")
        self.assertTrue(changed)
        self.assertEqual(
            settings("  additionalCompilerArguments:\n    Android:\n    - -warnaserror\n    Standalone:\n    - -optimize+\n"),
            text)

    def test_argument_that_is_present_changes_nothing(self):
        original = settings("  additionalCompilerArguments:\n    Standalone:\n    - -nullable\n    - -optimize+\n")
        text, changed = u.add_argument(original, "Standalone", "-optimize+")
        self.assertFalse(changed)
        self.assertEqual(original, text)

    def test_the_same_argument_of_another_target_does_not_count(self):
        block = "  additionalCompilerArguments:\n    Android:\n    - -optimize+\n"
        text, changed = u.add_argument(settings(block), "Standalone", "-optimize+")
        self.assertTrue(changed)
        self.assertIn("    Standalone:\n    - -optimize+\n", text)

    def test_block_at_the_end_of_the_file(self):
        original = "PlayerSettings:\n  additionalCompilerArguments:\n    Android:\n    - -warnaserror"
        text, changed = u.add_argument(original, "Standalone", "-optimize+")
        self.assertTrue(changed)
        self.assertEqual(original + "\n    Standalone:\n    - -optimize+", text)

    def test_missing_key_is_an_error(self):
        with self.assertRaises(u.ShapeError):
            u.add_argument("PlayerSettings:\n" + BEFORE + AFTER, "Standalone", "-optimize+")

    def test_two_keys_are_an_error(self):
        with self.assertRaises(u.ShapeError):
            u.add_argument(settings("  additionalCompilerArguments: {}\n  additionalCompilerArguments: {}\n"), "Standalone", "-optimize+")

    def test_inline_values_are_an_error(self):
        with self.assertRaises(u.ShapeError):
            u.add_argument(settings("  additionalCompilerArguments: {Standalone: [-nullable]}\n"), "Standalone", "-optimize+")
        with self.assertRaises(u.ShapeError):
            u.add_argument(settings("  additionalCompilerArguments:\n    Standalone: [-nullable]\n"), "Standalone", "-optimize+")


class MainTests(unittest.TestCase):
    def run_main(self, content):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "ProjectSettings.asset"
            path.write_bytes(content.encode("utf-8"))
            output = io.StringIO()
            with contextlib.redirect_stdout(output):
                code = u.main(["--project-settings", str(path), "--target", "Standalone", "--add=-optimize+"])
            return code, path.read_bytes().decode("utf-8"), output.getvalue()

    def test_writes_the_file_and_says_what_it_did(self):
        code, written, output = self.run_main(settings("  additionalCompilerArguments: {}\n"))
        self.assertEqual(0, code)
        self.assertEqual(settings("  additionalCompilerArguments:\n    Standalone:\n    - -optimize+\n"), written)
        self.assertIn("added -optimize+ for Standalone", output)

    def test_second_run_changes_nothing(self):
        once = settings("  additionalCompilerArguments:\n    Standalone:\n    - -optimize+\n")
        code, written, output = self.run_main(once)
        self.assertEqual(0, code)
        self.assertEqual(once, written)
        self.assertIn("already has -optimize+ for Standalone", output)

    def test_line_endings_are_kept(self):
        code, written, _ = self.run_main(settings("  additionalCompilerArguments: {}\n").replace("\n", "\r\n"))
        self.assertEqual(0, code)
        self.assertNotIn("\r\r", written)
        self.assertIn("  additionalCompilerArguments:\r\n", written)

    def test_unknown_shape_fails_and_leaves_the_file(self):
        original = "PlayerSettings:\n" + BEFORE + AFTER
        code, written, output = self.run_main(original)
        self.assertEqual(1, code)
        self.assertEqual(original, written)
        self.assertIn("::error", output)

    def test_the_project_of_this_repository_has_a_known_shape(self):
        path = Path(__file__).resolve().parents[2] / "ProjectSettings" / "ProjectSettings.asset"
        text, changed = u.add_argument(path.read_text(encoding="utf-8"), "Standalone", "-optimize+")
        self.assertTrue(changed, "the committed project must not carry -optimize+: the job adds it for its run only")
        self.assertIn("  additionalCompilerArguments:\n    Standalone:\n    - -optimize+\n", text)


if __name__ == "__main__":
    unittest.main()
