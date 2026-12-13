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


    def test_preloaded_or_validated_references_fail(self):
        for setting in ("isPreloaded", "validateReferences"):
            text = self.meta.replace("  {}: 0\n".format(setting), "  {}: 1\n".format(setting))
            self.assertNotEqual(text, self.meta, setting)
            problems = c.meta_problems(text)
            self.assertEqual(1, len(problems), problems)
            self.assertIn("'{}: 0' is missing".format(setting), problems[0])
            self.assertEqual(1, len(c.meta_problems(self.meta.replace("  {}: 0\n".format(setting), ""))), setting)


class BinaryKindTests(unittest.TestCase):
    def test_extensions_of_code_are_binaries_whatever_their_case(self):
        for name in ("Runtime/Extra.dll", "Runtime/EXTRA.DLL", "Plugins/libx.so", "Plugins/x.dylib", "Plugins/x.a",
                     "Plugins/x.aar", "Plugins/x.jar", "Tools/x.exe", "Plugins/x.wasm"):
            self.assertIsNotNone(c.binary_kind(name, b""), name)

    def test_first_bytes_of_code_are_binaries_whatever_their_name(self):
        for head in (b"MZ\x90\x00", b"\x7fELF", b"\xcf\xfa\xed\xfe", b"\xfe\xed\xfa\xcf", b"\xca\xfe\xba\xbe", b"\x00asm"):
            self.assertIsNotNone(c.binary_kind("Runtime/data.bytes", head), head)
            self.assertIsNotNone(c.binary_kind("Runtime/Notes.cs", head), head)

    def test_a_universal_mach_o_with_the_64_bit_header_is_a_binary_whatever_its_name(self):
        # FAT_MAGIC_64 in both byte orders (review of PR #154): one byte away from FAT_MAGIC, and as loadable.
        for head in (b"\xca\xfe\xba\xbf", b"\xbf\xba\xfe\xca"):
            for name in ("Runtime/data.bytes", "Runtime/Notes.txt", "Plugins/tool"):
                kind = c.binary_kind(name, head)
                self.assertIsNotNone(kind, (name, head))
                self.assertIn("FAT_MAGIC_64", kind)

    def test_text_is_not_a_binary(self):
        for name, head in (("Runtime/Result.cs", b"usin"), ("README.md", b"# NO"), ("package.json", b"{\n  "),
                           ("Runtime/Result.cs.meta", b"file"), ("Runtime/Empty.cs", b""), ("Runtime/M.cs", b"M")):
            self.assertIsNone(c.binary_kind(name, head), name)


class StrayTests(unittest.TestCase):
    """A second binary, plugin or analyzer in the package. The byte comparison of the one DLL cannot see it."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.package = Path(self.tmp.name) / c.PACKAGE
        self.write(c.ALLOWED, b"MZ\x00built")
        self.write(c.ALLOWED + ".meta", META.read_bytes())
        self.write("Runtime/Result.cs", b"class Result {}\n")
        self.write("Runtime/Result.cs.meta", b"fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\n")
        self.write("package.json", b"{}\n")

    def tearDown(self):
        self.tmp.cleanup()

    def write(self, rel, data):
        path = self.package / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)

    def problems(self):
        return c.stray_problems(str(self.package), c.package_files(str(self.package)))

    def test_the_package_with_its_one_analyzer_has_no_problem(self):
        self.assertEqual([], self.problems())

    def test_a_second_analyzer_dll_fails_twice(self):
        # The seeded case of the review: a DLL nobody builds from source, labelled so that Unity runs it in the compiler.
        self.write("Runtime/Analyzers/Extra.dll", b"MZ\x00anything")
        self.write("Runtime/Analyzers/Extra.dll.meta", META.read_bytes())
        problems = self.problems()
        self.assertEqual(3, len(problems), problems)
        self.assertIn("Packages/Unity-NOPE/Runtime/Analyzers/Extra.dll is a binary (the extension .dll)", problems[0])
        self.assertIn("Extra.dll.meta is a PluginImporter .meta", problems[1])
        self.assertIn("Extra.dll.meta carries the label RoslynAnalyzer", problems[2])

    def test_a_dll_without_a_meta_fails(self):
        self.write("Editor/Tool.dll", b"MZ\x00")
        self.assertEqual(1, len(self.problems()))

    def test_a_dll_under_another_name_fails_by_its_first_bytes(self):
        self.write("Runtime/Data.bytes", b"MZ\x90\x00rest")
        problems = self.problems()
        self.assertEqual(1, len(problems), problems)
        self.assertIn("Runtime/Data.bytes is a binary (its first bytes are those of a Windows or .NET executable (MZ))", problems[0])

    def test_the_analyzer_at_another_path_fails(self):
        self.write("Runtime/NOPE.Analyzers.dll", b"MZ\x00built")
        self.write("runtime/analyzers/nope.analyzers.dll", b"MZ\x00built")
        self.assertTrue(all("is a binary" in p for p in self.problems()))
        self.assertGreaterEqual(len(self.problems()), 1)

    def test_a_label_on_another_meta_fails_whatever_its_case(self):
        for label in ("RoslynAnalyzer", "roslynanalyzer"):
            self.write("Runtime/Result.cs.meta", "fileFormatVersion: 2\nguid: {}\nlabels:\n- {}\n".format("a" * 32, label).encode())
            problems = self.problems()
            self.assertEqual(1, len(problems), problems)
            self.assertIn("carries the label RoslynAnalyzer", problems[0])

    def test_a_label_in_another_yaml_spelling_fails(self):
        # The spellings of the review of PR #154: quoted, indented and flow style all mean the same label to a YAML reader.
        for labels in ("labels:\n- 'RoslynAnalyzer'\n",
                       'labels:\n- "RoslynAnalyzer"\n',
                       "labels:\n  - RoslynAnalyzer\n",
                       "labels:\n\t- RoslynAnalyzer\n",
                       "labels: [RoslynAnalyzer]\n",
                       "labels: [Texture, 'roslynanalyzer']\n",
                       'labels: [ Texture,\n  "RoslynAnalyzer" ]\n',
                       "labels:\n- Texture\n- RoslynAnalyzer # the compiler loads the file\n",
                       "  labels:\n    - ROSLYNANALYZER\n",
                       "labels: RoslynAnalyzer\n"):
            self.write("Runtime/Result.cs.meta", "fileFormatVersion: 2\nguid: {}\n{}".format("a" * 32, labels).encode())
            problems = self.problems()
            self.assertEqual(1, len(problems), (labels, problems))
            self.assertIn("Result.cs.meta carries the label RoslynAnalyzer", problems[0])

    def test_a_label_written_with_an_escape_fails(self):
        for labels in ('labels:\n- "Roslyn\\x41nalyzer"\n', 'labels: ["\\u0052oslynAnalyzer"]\n', 'labels:\n  - "R\\x6fslynAnalyzer"\n'):
            self.write("Runtime/Result.cs.meta", "fileFormatVersion: 2\nguid: {}\n{}".format("a" * 32, labels).encode())
            problems = self.problems()
            self.assertEqual(1, len(problems), (labels, problems))
            self.assertIn("written with an escape, which may spell RoslynAnalyzer", problems[0])

    def test_other_labels_and_longer_words_are_fine(self):
        for labels in ("labels:\n- Texture\n- UI\n", "labels: [Texture, UI]\n", "labels:\n- NotRoslynAnalyzerLabel\n",
                       "labels:\n  - 'RoslynAnalyzers'\n", "userData: C:\\textures\n"):
            self.write("Runtime/Result.cs.meta", "fileFormatVersion: 2\nguid: {}\n{}".format("a" * 32, labels).encode())
            self.assertEqual([], self.problems(), labels)

    def test_declared_labels_reads_block_and_flow_style(self):
        self.assertEqual(["A", "'B'"], c.declared_labels("guid: 1\nlabels:\n- A\n  - 'B'\nnext: 1\n- C\n"))
        self.assertEqual(["A", '"B"', "C"], c.declared_labels('labels: [A, "B",\n   C]\nnext: 1\n'))
        self.assertEqual([], c.declared_labels("guid: 1\nPluginImporter:\n  platformData:\n  - first:\n"))

    def test_a_label_escaped_in_another_layout_fails(self):
        # The layouts of the review of PR #154 (#165): a comment on the line of the key, a flow sequence on the
        # next line, a nested one, a bracket inside a quoted label, a quoted key, and an alias.
        for labels, written in (('labels: # the analyzer\n  - "Roslyn\\x41nalyzer"\n', 'escape'),
                                ('labels:\n  ["Roslyn\\x41nalyzer"]\n', 'escape'),
                                ('labels:\n  [Texture,\n   ["Roslyn\\x41nalyzer"]]\n', 'escape'),
                                ('labels: ["]",\n  "Roslyn\\x41nalyzer"]\n', 'escape'),
                                ('labels:\n- - "Roslyn\\x41nalyzer"\n', 'escape'),
                                ('"labels": ["Roslyn\\x41nalyzer"]\n', 'escape'),
                                ("'labels':\n- \"R\\x6fslynAnalyzer\"\n", 'escape'),
                                ('name: &n "Roslyn\\x41nalyzer"\nlabels: [*n]\n', 'alias'),
                                # The review of #271: a doubled quote in a single-quoted label, an anchor before a
                                # quoted label, a tag before one, and a flow sequence the file ends in.
                                ("labels: ['a'' #', \"Roslyn\\x41nalyzer\"]\n", 'escape'),
                                ("labels: ['a'']',\n  \"Roslyn\\x41nalyzer\"]\n", 'escape'),
                                ('labels: [&a "foo #", "Roslyn\\x41nalyzer"]\n', 'escape'),
                                ('labels: [!!str "foo #", "Roslyn\\x41nalyzer"]\n', 'escape'),
                                ('labels: [A,\n  "Roslyn\\x41nalyzer"', 'escape')):
            self.write("Runtime/Result.cs.meta", "fileFormatVersion: 2\nguid: {}\n{}".format("a" * 32, labels).encode())
            problems = self.problems()
            self.assertEqual(1, len(problems), (labels, problems))
            self.assertIn("Result.cs.meta carries the label", problems[0])
            self.assertIn("an escape" if written == "escape" else "an alias", problems[0])

    def test_a_plugin_importer_in_another_yaml_spelling_fails(self):
        # A flow mapping on the line of the key, and a quoted key (#165): Unity writes neither, a YAML reader reads both.
        for importer in ("PluginImporter: {externalObjects: {}, isPreloaded: 0}\n", '"PluginImporter":\n  isPreloaded: 0\n',
                         "PluginImporter :\n  isPreloaded: 0\n"):
            self.write("Runtime/Native.cpp.meta", "fileFormatVersion: 2\nguid: {}\n{}".format("b" * 32, importer).encode())
            problems = self.problems()
            self.assertEqual(1, len(problems), (importer, problems))
            self.assertIn("Native.cpp.meta is a PluginImporter .meta", problems[0])

    def test_declared_labels_reads_nested_commented_and_next_line_values(self):
        self.assertEqual(["A"], c.declared_labels("labels: # the label\n- A # its comment\n"))
        self.assertEqual(["A", "'B'"], c.declared_labels("labels:\n  [A, 'B']\nnext: 1\n"))
        self.assertEqual(["A", "B", '"C"'], c.declared_labels('labels: [A, [B, "C"]]\n'))
        self.assertEqual(['"a, b # c"', "d"], c.declared_labels('labels: ["a, b # c", d] # e\n'))
        self.assertEqual(["A", "B"], c.declared_labels("labels:\n- - A\n  - B\n"))
        self.assertEqual(["don't", "x"], c.declared_labels("labels: [don't, x]\n"))
        self.assertEqual(["A"], c.declared_labels("  labels:\n  - A\n\n  # a comment\n  next: 1\n  - B\n"))
        self.assertEqual(["A#B"], c.declared_labels("labels: A#B\nother: C\n"))
        self.assertEqual(['"say \\"hi\\", x"'], c.declared_labels('labels: ["say \\"hi\\", x"]\n'))
        self.assertEqual(["'a'' #'", "b"], c.declared_labels("labels: ['a'' #', b] # c\n"))
        self.assertEqual(['&x "y #"', "!t 'z'"], c.declared_labels('labels: [&x "y #", !t \'z\']\n'))
        self.assertEqual(["A", '"B'], c.declared_labels('labels: [A, "B'))

    def test_other_keys_and_spellings_are_fine(self):
        # Not a label: another key that ends in "labels", a value of another key that mentions labels, an importer
        # named in a value or in a longer key.
        for meta in ("mylabels: [\"a\\x41\"]\n", "userData: 'labels: [\"a\\\\x41\"]'\n", "importer: PluginImporter\n",
                     "NotAPluginImporter:\n  x: 1\n"):
            self.write("Runtime/Result.cs.meta", "fileFormatVersion: 2\nguid: {}\n{}".format("a" * 32, meta).encode())
            self.assertEqual([], self.problems(), meta)

    def test_a_native_source_plugin_fails_by_its_meta(self):
        self.write("Runtime/Native.cpp", b"int f() { return 1; }\n")
        self.write("Runtime/Native.cpp.meta", b"fileFormatVersion: 2\nguid: " + b"b" * 32 + b"\nPluginImporter:\n  externalObjects: {}\n")
        problems = self.problems()
        self.assertEqual(1, len(problems), problems)
        self.assertIn("Native.cpp.meta is a PluginImporter .meta", problems[0])

    def test_the_package_of_this_repository_has_no_problem(self):
        package = REPO / c.PACKAGE
        self.assertEqual([], c.stray_problems(str(package), c.package_files(str(package))))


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

    def test_a_second_dll_in_the_package_fails(self):
        extra = self.committed.with_name("Extra.dll")
        extra.write_bytes(b"MZ\x00anything")
        Path(str(extra) + ".meta").write_text(META.read_text(encoding="utf-8"), encoding="utf-8")
        code, _out, err = self.run_main("--no-build")
        self.assertEqual(1, code)
        self.assertIn("Extra.dll is a binary", err)
        self.assertIn("Extra.dll.meta carries the label RoslynAnalyzer", err)
        self.assertNotIn("is not the build output", err)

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
