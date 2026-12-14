#!/usr/bin/env python3
"""Unit tests for check_suite_sources.py (gates 7, 8, 14). Run: python3 .github/scripts/test_check_suite_sources.py"""
import contextlib
import io
import json
import os
import re
import subprocess
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_suite_sources as c  # noqa: E402

REPOSITORY_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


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
        with open(path, "w", encoding="utf-8", newline="") as fh:
            fh.write(text)
        files = [rel]
        if meta:
            with open(Path(self.root, rel + ".meta"), "w", encoding="utf-8", newline="") as fh:
                fh.write("guid: x\n")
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


    def test_an_interpolated_string_keeps_its_holes_as_code_and_ends_where_it_ends(self):
        # Neon, PR #133: a string literal with an escaped quote inside a hole blanked the rest of the file.
        text = 'var s = $"x={F("\\"")}"; UniTask.Delay(1); var t = $"{UniTask.Yield()}";'
        code = c.strip_code(text)
        self.assertEqual(len(code), len(text))
        self.assertIn("UniTask.Delay(1)", code)
        self.assertIn("UniTask.Yield()", code)
        self.assertNotIn("x=", code)

    def test_verbatim_raw_and_char_literals(self):
        text = 'a @"x"" Stopwatch" b $@"{c}"" Stopwatch" d """ Stopwatch " """ e $$"""{{x}} {Stopwatch}""" f \'"\' g'
        code = c.strip_code(text)
        self.assertEqual(code.count("Stopwatch"), 0)
        for name in ("a", "b", "c", "d", "e", "f", "g"):
            self.assertIn(" " + name + " ", " " + code + " ")

    def test_an_unreadable_source_raises(self):
        for text in ('var s = "no end;\nnext();', "void F() { ", "void F() ) {", 'var s = $"{F(}";', "a ` b"):
            with self.subTest(text=text), self.assertRaises(c.cs_source.CsSyntaxError):
                c.strip_code(text)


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

    def test_async_lifecycle_methods_fail(self):
        # #161: async [SetUp], [TearDown], [OneTimeSetUp], [OneTimeTearDown], [UnitySetUp], [UnityTearDown] must fail.
        for body in ("[OneTimeSetUp]\npublic async Task Init() { }",
                     "[OneTimeTearDown]\npublic UniTask Cleanup() => default;",
                     "[SetUp]\npublic async void Before() { }",
                     "[TearDown]\npublic Awaitable After() => null;",
                     "[NUnit.Framework.TearDownAttribute]\npublic ValueTask After() => default;"):
            with self.subTest(body=body):
                self.tearDown()
                self.setUp()
                problems = self.shape(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("asynchronous fixture lifecycle method", problems[0])
        # Synchronous lifecycle methods pass.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape("[OneTimeSetUp]\npublic void Init() { }\n[SetUp]\npublic void Before() { }\n"
                                    "[TearDown]\npublic void After() { }\n[OneTimeTearDown]\npublic void Cleanup() { }\n"
                                    "[Test]\npublic void X() { }"), [])

    def test_an_async_helper_is_not_a_test(self):
        self.assertEqual(self.shape("private static async Task Helper() { }\n[Test]\npublic void X() { }"), [])

    def test_unity_test_only_in_the_smoke_set(self):
        problems = self.shape("[UnityTest]\npublic IEnumerator X() { yield return null; }")
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("[UnityTest] outside Suite/UnitySmoke", problems[0])
        for attr in ("UnitySetUp", "UnityTearDown"):
            with self.subTest(attr=attr):
                self.tearDown()
                self.setUp()
                problems = self.shape("[{}]\npublic IEnumerator X() {{ yield return null; }}".format(attr))
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("[{}] outside Suite/UnitySmoke".format(attr), problems[0])
        self.tearDown()
        self.setUp()
        problems = self.shape("[UnityTest]\npublic IEnumerator X() { yield return null; }\n"
                              "[UnitySetUp]\npublic IEnumerator S() { yield return null; }\n"
                              "[UnityTearDown]\npublic IEnumerator T() { yield return null; }",
                              rel="Assets/Tests/Suite/UnitySmoke/S.cs")
        self.assertEqual([p for p in problems if "UnitySmoke/S.cs" in p], [])

    def test_waits_fail_outside_the_smoke_set_even_in_unity_only_code(self):
        problems = self.shape("#if UNITY_5_3_OR_NEWER\n[Test]\npublic void X() { UniTask.Delay(10).Forget(); "
                              "var a = Awaitable.NextFrameAsync(); }\n#endif")
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("UniTask.Delay", problems[0])
        self.assertIn("Awaitable.NextFrameAsync", problems[1])

    def test_banned_names_in_comments_or_strings_and_in_the_smoke_set_pass(self):
        self.assertEqual(self.shape("// UniTask.Delay(1)\n[Test]\npublic void X() { var s = \"Thread.Sleep\"; }"), [])
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape("[UnityTest]\npublic IEnumerator X() { yield return UniTask.NextFrame().ToCoroutine(); }",
                                    rel="Assets/Tests/Suite/UnitySmoke/S.cs"), [])

    def test_the_kit_is_checked_and_legacy_folders_are_not(self):
        self.add("Assets/Tests/TestKit/K.cs", "class K { void F() { var w = System.Diagnostics.Stopwatch.StartNew(); } }")
        self.add("Assets/Tests/ResultTests/L.cs", SOURCE.format(body="[Test]\npublic async Task X() { await UniTask.Delay(1); }"))
        problems = c.check_shape(self.root)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("Assets/Tests/TestKit/K.cs", problems[0])


    # Neon, PR #133: each of these passed the regular-expression scanner with 0 problems.
    def test_code_after_an_interpolated_string_is_still_checked(self):
        problems = self.shape('[Test]\npublic void A() { var s = $"x={F("\\"")}"; }\n'
                              '[Test]\npublic async Task B() { await UniTask.Delay(1); }')
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("B is an asynchronous test", problems[0])
        self.assertIn("UniTask.Delay", problems[1])

    def test_code_inside_an_interpolation_hole_is_checked(self):
        problems = self.shape('#if UNITY_5_3_OR_NEWER\n[Test]\npublic void A() { var s = $"{UniTask.Delay(1)}"; }\n#endif')
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("UniTask.Delay", problems[0])

    def test_a_directive_between_the_attributes_and_the_method(self):
        for body in ("[Test]\n#pragma warning disable CS1998\npublic async Task Bad() { }",
                     "[Test]\n#if NOPE_UNITASK\npublic async Task Bad() { }\n#endif",
                     "[Test] // why\n/* more */\npublic async Task Bad() { }"):
            with self.subTest(body=body):
                problems = self.shape(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("Bad is an asynchronous test", problems[0])

    def test_brackets_inside_attribute_arguments(self):
        problems = self.shape("[TestCase(new[] { 1, 2 })]\npublic async Task Bad(int[] a) { }")
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("Bad is an asynchronous test", problems[0])

    def test_a_global_qualified_return_type(self):
        for body in ("[Test]\npublic global::System.Threading.Tasks.Task Bad() => null;",
                     "[Test]\npublic global::Cysharp.Threading.Tasks.UniTask<int> Bad() => default;",
                     "[Test]\npublic System.Threading.Tasks.ValueTask? Bad() => null;"):
            with self.subTest(body=body):
                problems = self.shape(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("Bad is an asynchronous test", problems[0])

    def test_attribute_targets(self):
        problems = self.shape("[method: UnityTest]\npublic IEnumerator X() { yield return null; }")
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("[UnityTest] outside Suite/UnitySmoke", problems[0])
        problems = self.shape("[method: Test]\npublic async Task Bad() { }")
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("Bad is an asynchronous test", problems[0])

    def test_a_source_the_gate_cannot_read_fails_closed(self):
        for body in ('[Test]\npublic void A() { var s = "no end; }', "[Test]\npublic void A() { ",
                     "[Test]\npublic void A() { } }"):
            with self.subTest(body=body):
                problems = self.shape(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("the gate cannot read this file", problems[0])

    def test_no_source_fails(self):
        problems = c.check_shape(self.root)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("the gate checked nothing", problems[0])

    # Fable, PR #133 (delta review on c98c8d3, finding 2): a pragma, a SuppressMessage or a nested .editorconfig turned
    # RS0030 off and the build, gate 7 and the Ratchet all passed.
    def test_a_pragma_that_turns_rs0030_off_fails(self):
        for pragma in ("#pragma warning disable RS0030", "#pragma warning disable", "#  pragma warning disable CS0618, rs0030 // why",
                       "#pragma warning disable // everything"):
            with self.subTest(pragma=pragma):
                problems = self.shape(pragma + "\n[Test]\npublic void X() { var r = Random.Shared.Next(); }")
                # The text half reports Random too (#179, any use of the name).
                self.assertEqual(len(problems), 2, problems)
                self.assertIn("A.cs:8: Random", problems[0])
                self.assertIn("A.cs:6: `{}` turns off RS0030".format(pragma), problems[1])
        for pragma in ("#pragma warning disable CS0618", "#pragma warning restore RS0030"):
            with self.subTest(pragma=pragma):
                self.assertEqual(self.shape(pragma + "\n[Test]\npublic void X() { }"), [])

    def test_a_pragma_of_another_shape_fails(self):
        # Neon on PR #180 (delta, finding 1): the compiler reads a /* */ comment after the names of a pragma, so RS0030 was
        # off for the rest of the file, while the gate read the name `RS0030 /* x */`, which is no RS0030. Every pragma (and
        # every directive the gate does not know) that is not `#pragma warning disable|restore <names> // why` fails.
        for pragma in ("#pragma warning disable RS0030 /* x */", "#pragma warning disable CS0168, RS0030/*x*/",
                       "#pragma warning disable CS0168 /* RS0030 */", "#pragma warning disable /* x */ RS0030",
                       "#pragma warning disable RS0030 /* x", "#pragma warning restore RS0030 /* x */",
                       "#pragma warning disable CA2263 // see /* x */", "#pragma warning disable @RS0030",
                       "#pragma warning disable \\u0052S0030", "#pragma warning disable RS0030;", "#pragma warning disable RS0030 x",
                       "#pragma warning disable RS0030,", "#pragma warning disable RS0030, , CS0168", "#pragma warning disable 'RS0030'",
                       "#pragma warning enable RS0030", "#pragma warning", "#pragma",
                       '#pragma checksum "a.cs" "{406EA660-64CF-4C82-B6F0-42D48172A799}" "ab"',
                       "#pr\\u0061gma warning disable RS0030", "#pragma\u00a0warning disable RS0030", "#unknown RS0030",
                       "#if\\u0020X"):
            with self.subTest(pragma=pragma):
                self.tearDown()
                self.setUp()
                problems = self.shape(pragma + "\n[Test]\npublic void X() { var r = Random.Shared.Next(); }")
                self.assertEqual(len(problems), 2, problems)
                self.assertIn("A.cs:8: Random", problems[0])
                self.assertIn("A.cs:6: `{}` is a pragma the gate cannot read, and the compiler may read it as turning off "
                              "RS0030".format(pragma), problems[1])
        for pragma in ("#pragma warning disable CA2263 // Prefer generic overload: the generic one casts, which is not measured",
                       "#pragma warning restore CA2263", "#  pragma  warning  restore  RS0030 , CS0618 // x",
                       "#pragma warning disable CS0618\t", "#pragma warning disable CS0618//x", "#region a /* x */",
                       "#if A /* x */\n#endif", "#if(A)\n#endif", "#nullable disable", "#warning RS0030 /* x */", "#define X",
                       "#undef X", "#line default"):
            with self.subTest(pragma=pragma):
                self.tearDown()
                self.setUp()
                self.assertEqual(self.shape(pragma + "\n[Test]\npublic void X() { }"), [])

    def test_a_line_terminator_the_reader_does_not_end_a_line_at_fails_closed(self):
        # Neon on PR #180 (delta, finding 4) & #161: the compiler ends the comment at CR, U+0085, U+2028 or U+2029 and
        # reads the pragma after it. Files are read with newline="", so lone "\r" fails closed here too.
        for terminator in ("\r", "\x85", " ", " "):
            with self.subTest(terminator=hex(ord(terminator))):
                self.tearDown()
                self.setUp()
                problems = self.shape("// note" + terminator + "#pragma warning disable RS0030\n[Test]\n"
                                      "public void X() { var r = Random.Shared.Next(); }")
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("A.cs:6: the gate cannot read this file (a line terminator U+{:04X}".format(ord(terminator)),
                              problems[0])
        # CRLF is valid and the pragma after it is caught (never hidden).
        self.tearDown()
        self.setUp()
        problems = self.shape("// note\r\n#pragma warning disable RS0030\r\n[Test]\r\npublic void X() { }")
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("A.cs:7: `#pragma warning disable RS0030` turns off RS0030", problems[0])

    def test_a_suppress_message_that_may_turn_rs0030_off_fails(self):
        cases = (("Assets/Tests/Suite/A.cs", '[Test, SuppressMessage("ApiDesign", "RS0030")]\npublic void X() { }'),
                 ("Assets/Tests/TestKit/K.cs", '[System.Diagnostics.CodeAnalysis.SuppressMessageAttribute("x", "RS0030:Do not use '
                                               'banned APIs")]\npublic void X() { }'),
                 ("Assets/Tests/Suite/A.cs", '[SuppressMessage("x", checkId: "rs0030")]\npublic void X() { }'),
                 ("Assets/Tests/Suite/A.cs", '[UnconditionalSuppressMessage("x", Id)]\npublic void X() { }'),
                 ("Assets/Tests/Suite/A.cs", '[Test]\npublic void X() { [SuppressMessage("x", "RS0030")] void L() { } L(); }'))
        for rel, body in cases:
            with self.subTest(body=body):
                self.tearDown()
                self.setUp()
                problems = self.shape(body, rel=rel)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("may turn off RS0030", problems[0])
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Suite/A.cs", SOURCE.format(body="[Test]\npublic void X() { }"))
        self.add("dotnet/tests/NOPE.Tests/Shims/S.cs", '[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage("ApiDesign", '
                 '"RS0030", Scope = "module")]\nusing S = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;\n', meta=False)
        # Neon on PR #180 (finding 7): Regression compiles into NOPE.Tests with Suite and TestKit.
        self.add("Assets/Tests/Regression/Issue51.cs", '[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage("ApiDesign", '
                 '"RS0030", Scope = "module")]\n')
        problems = c.check_shape(self.root)
        self.assertEqual(len(problems), 3, problems)
        self.assertIn("Assets/Tests/Regression/Issue51.cs:1: SuppressMessage(... \"RS0030\" ...) may turn off RS0030", problems[0])
        self.assertIn("S.cs:1: SuppressMessage", problems[1])
        self.assertIn("S.cs:2: SuppressMessageAttribute without its arguments (an alias, say) may turn off RS0030", problems[2])
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape('[Test, SuppressMessage("Style", "IDE0060")]\npublic void Y(int unused) { }'), [])

    def test_rs0030_unicode_escapes_and_regression_or_dotnet_pragmas_fail(self):
        # #161 (Neon #133 finding 1, Fable finding 2): escaped checkIds and pragmas in Regression/ and dotnet/tests/.
        for body in (
            r'[Test, SuppressMessage("ApiDesign", "\u0052S0030")]' + "\npublic void X() { }",
            r'[Test, SuppressMessage("ApiDesign", "RS\u0030030")]' + "\npublic void X() { }",
            r'[Test, SuppressMessage("ApiDesign", "\x52S0030")]' + "\npublic void X() { }",
            r'[Test, SuppressMessage("ApiDesign", "\U00000052S0030")]' + "\npublic void X() { }",
        ):
            with self.subTest(body=body):
                self.tearDown()
                self.setUp()
                problems = self.shape(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("escape sequence", problems[0])
        # Pragmas turning off RS0030 or with a trailing /* */ comment fail in Regression/ and dotnet/tests/ too.
        for rel in ("Assets/Tests/Regression/Issue51.cs", "dotnet/tests/NOPE.Tests/Shims/S.cs"):
            for pragma in ("#pragma warning disable RS0030", "#pragma warning disable RS0030 /* comment */",
                           "#pragma warning disable RS0030 // comment", "#pragma warning disable"):
                with self.subTest(rel=rel, pragma=pragma):
                    self.tearDown()
                    self.setUp()
                    self.add("Assets/Tests/Suite/A.cs", SOURCE.format(body="[Test]\npublic void X() { }"))
                    self.add(rel, pragma + "\nnamespace N { class C { } }\n", meta=rel.startswith("Assets/"))
                    problems = c.check_shape(self.root)
                    self.assertEqual(len(problems), 1, problems)
                    self.assertIn(rel + ":1:", problems[0])
        # Plain non-RS0030 pragmas in dotnet/tests/NOPE.Analyzers.Tests pass.
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Suite/A.cs", SOURCE.format(body="[Test]\npublic void X() { }"))
        self.add("dotnet/tests/NOPE.Analyzers.Tests/T.cs", "#pragma warning disable NOPE001\n#pragma warning restore NOPE001\n",
                 meta=False)
        self.assertEqual(c.check_shape(self.root), [])

    def test_an_analyzer_config_besides_the_root_editorconfig_fails(self):
        self.add(".editorconfig", "root = true\n", meta=False)
        self.add("dotnet/build/NOPE.Runtime.globalconfig", "is_global = true\n", meta=False)
        self.add("Assets/Tests/AnalyzerProbe/WarningsAsErrors/csc.rsp", "-warnaserror+\n")
        self.add("Assets/Tests/AnalyzerProbe/Raised/Raised.ruleset", "<RuleSet />\n")
        self.add("Assets/Tests/AnalyzerProbe/BulkAll/BulkAll.globalconfig", "is_global = true\n")
        self.add("docs/design/2.0/experiments/x/csc.rsp", "-warnaserror+\n", meta=False)
        self.assertEqual(self.shape("[Test]\npublic void X() { }"), [])
        self.add("Assets/Tests/Suite/Maybe/.editorconfig", "[*.cs]\ndotnet_diagnostic.RS0030.severity = none\n", meta=False)
        self.add("dotnet/.globalconfig", "is_global = true\n", meta=False)
        self.add("dotnet/tests/off.globalconfig", "is_global = true\n", meta=False)
        self.add("dotnet/Directory.Build.rsp", "-p:RunAnalyzers=false\n", meta=False)
        self.add("dotnet/tests/NOPE.Tests/csc.rsp", "-nowarn:RS0030\n", meta=False)
        self.add("dotnet/tests/NOPE.Tests/off.ruleset", '<RuleSet Name="Off" />\n', meta=False)
        self.add("Assets/Tests/Suite/csc.rsp", "-nowarn:RS0030\n")
        problems = c.check_shape(self.root)
        self.assertEqual(len(problems), 7, problems)
        self.assertIn("Assets/Tests/Suite/Maybe/.editorconfig: a .editorconfig besides the root", problems[0])
        self.assertIn("Assets/Tests/Suite/csc.rsp: a .rsp file can turn off RS0030", problems[1])
        self.assertIn("dotnet/.globalconfig: a .globalconfig besides the root", problems[2])
        self.assertIn("dotnet/Directory.Build.rsp: a .rsp file can turn off RS0030", problems[3])
        self.assertIn("dotnet/tests/NOPE.Tests/csc.rsp: a .rsp file can turn off RS0030", problems[4])
        self.assertIn("dotnet/tests/NOPE.Tests/off.ruleset: a .ruleset file can turn off RS0030", problems[5])
        self.assertIn("dotnet/tests/off.globalconfig: a off.globalconfig besides the root", problems[6])

    # Fable and Neon, PR #133 (delta reviews on c98c8d3): three misreadings that passed gate 7.
    def test_a_verbatim_identifier_is_never_a_keyword(self):
        for body in ("[TestCase(1)]\npublic async Task Bad(int @event) { }", "[TestCase(1)]\npublic async Task Bad(int @delegate) { }",
                     "[TestCase(1)]\npublic async Task Bad(int @operator) { }", "[Test]\npublic async Task @Bad() { }"):
            with self.subTest(body=body):
                problems = self.shape(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("Bad is an asynchronous test", problems[0])
        self.assertEqual(self.shape("private int @class;\n[Test]\npublic void X() { }"), [])

    def test_a_format_character_fails_closed(self):
        # #181 (PR #190 review finding 2): a Unicode Cf character inside an identifier fails closed instead of hiding a name.
        problems = self.shape("[Test]\npublic void X() { Task.R\u200cun(() => { }); }")
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("the gate cannot read this file (a format character U+200C", problems[0])

    def test_a_header_that_an_if_switches_fails_closed(self):
        for first, second in (("public void A()", "public async Task A()"), ("public async Task A()", "public void A()")):
            with self.subTest(first=first):
                problems = self.shape("[Test]\n#if NOPE_UNITASK\n" + first + "\n#else\n" + second + "\n#endif\n{ }")
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("the gate cannot read this file", problems[0])
                self.assertIn("goes on after its parameter list", problems[0])


class ThreadHopTests(Repo):
    """#179: the BCL APIs that hand work to another thread, in the text half of gate 7."""

    def shape(self, body, rel="Assets/Tests/Suite/A.cs"):
        self.add(rel, SOURCE.format(body=body))
        return c.check_shape(self.root)

    def test_each_thread_hop_of_the_bcl_fails_also_in_unity_only_code_and_in_the_kit(self):
        cases = (("Task.Run(() => { });", "Task.Run"),
                 ("System.Threading.Tasks.Task.Run(() => 1);", "Task.Run"),
                 ("Task<int>.Run(() => 1);", "Task<int>.Run"),
                 # Neon on PR #180 (section B): tuples and nesting in the type arguments, and '@' before a name.
                 ("Task<(int, int)>.Run(() => (1, 2));", "Task<(int,int)>.Run"),
                 ("Task<List<List<int>>>.Run(() => null);", "Task<List<List<int>>>.Run"),
                 ("Task<Dictionary<int, (string a, List<int> b)>>.Run(() => null);", "Task<Dictionary<int,(string a,List<int>b)>>.Run"),
                 ("@Task<int> . /* x */ @Run(() => 1);", "Task<int>.Run"),
                 ("Task.@Run(() => { });", "Task.Run"),
                 ("@Task.Run(() => { });", "Task.Run"),
                 ("Task.Factory.StartNew(() => { });", "Task.Factory"),
                 ("Task<int>.Factory.StartNew(() => 1);", "Task<int>.Factory"),
                 ("Task<int>.@Factory.StartNew(() => 1);", "Task<int>.Factory"),
                 ("var f = Task . Factory;", "Task.Factory"),
                 ("new TaskFactory(TaskScheduler.Current).FromAsync(begin, end, null);", "TaskFactory"),
                 ("factory.Factory.StartNew(() => { });", "Factory.StartNew"),
                 ("ThreadPool.QueueUserWorkItem(_ => { });", "ThreadPool.QueueUserWorkItem"),
                 ("ThreadPool.UnsafeQueueUserWorkItem(_ => { }, null);", "ThreadPool.UnsafeQueueUserWorkItem"),
                 ("ThreadPool.UnsafeQueueNativeOverlapped(overlapped);", "ThreadPool.UnsafeQueueNativeOverlapped"),
                 ("ThreadPool.RegisterWaitForSingleObject(h, (s, t) => { }, null, 1, true);",
                  "ThreadPool.RegisterWaitForSingleObject"),
                 # Opus T11 and Neon finding 3 on PR #180: a task the test creates and starts, and LongRunning.
                 ("new Task(() => { }).Start();", "new Task("),
                 ("new Task<int>(() => 1).Start();", "new Task<int>("),
                 ("new System.Threading.Tasks.Task<(int, string)>(() => default).Start();",
                  "new System.Threading.Tasks.Task<(int,string)>("),
                 ("var s = $\"{new Task<int>(() => 1)}\";", "new Task<int>("),
                 ("var o = LongRunning;", "LongRunning"),
                 ("new Thread(() => { }).Start();", "new Thread("),
                 ("new  global::System.Threading.Thread (Run).Start();", "new global::System.Threading.Thread("),
                 ("new @Thread(Run).Start();", "new Thread("),
                 ("new System.Threading.@Thread(Run).Start();", "new System.Threading.Thread("),
                 ("new Th.Thread(Run).Start();", "new Th.Thread("),
                 # A target-typed new( (Opus T6, T7, T19): every one fails, see the test below.
                 ("Thread other = new(Run);", "new("),
                 ("Thread? other = new(Run);", "new("),
                 ("Thread[] all = { new(Run) };", "new("),
                 ("Task task = new(() => { });", "new("),
                 ("Parallel.For(0, 2, i => { });", "Parallel.For"),
                 ("Parallel.ForEach(items, i => { });", "Parallel.ForEach"),
                 ("Parallel.Invoke(() => { }, () => { });", "Parallel.Invoke"),
                 ("Parallel.ForEachAsync(items, (i, t) => default);", "Parallel.ForEachAsync"),
                 ("var t = new System.Threading.Timer(_ => { });", "Timer"),
                 ("var t = new System.Timers.Timer(10);", "Timer"),
                 ("Timer t = null;", "Timer"),
                 ("var s = TaskScheduler.Default;", "TaskScheduler.Default"))
        for code, printed in cases:
            for rel, wrap in (("Assets/Tests/Suite/A.cs", "{}"), ("Assets/Tests/TestKit/K.cs", "{}"),
                              ("Assets/Tests/Suite/A.cs", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n")):
                with self.subTest(code=code, rel=rel, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = self.shape("[Test]\npublic void X() { " + wrap.format(code) + " }", rel=rel)
                    self.assertEqual(len(problems), 1, problems)
                    self.assertRegex(problems[0], r"^{}:\d+: {}: ".format(re.escape(rel), re.escape(printed)))
                    self.assertIn("(#179)", problems[0])

    def test_every_target_typed_new_fails_but_a_constructor_constraint(self):
        # Opus N2 on PR #180 (delta): the type of a target-typed new( may be declared in another file (a parameter, a base
        # class), so the rule cannot depend on what the file names. Neon (delta, finding 3): a `where` of a query or an
        # @where skipped the old check. Neon (delta, finding 5): `.Task` made `List<int> xs = new();` fail; now it always does.
        for members in ("private Thread _worker;\n[Test]\npublic void X() { _worker = new(Run); }",
                        "private static Thread Make() => new(Run);",
                        "private static Thread Make() { return new(Run); }",
                        "private Thread Worker { get; } = new(Run);",
                        "private static Task Make() => new(() => { });",
                        "private static System.Threading.Timer Make() => new(_ => { }, null, 0, 1);",
                        "private readonly List<int> _items = new();",
                        "private readonly List<int> _items = new ( );",
                        "private readonly List<int> _items = new/* x */();",
                        "[Test]\npublic void X() { NOPE.TestKit.ThreadHolder.Hold(new(() => { })); }",
                        "[Test]\npublic void X() { var all = from x in items where x > 0 select (System.Threading.Thread)new(() => { }); }",
                        "[Test]\npublic void X() { int @where = 0; System.Threading.Thread t = @where == 0 ? new(() => { }) : null; }",
                        "[Test]\npublic void X() { var t = source.Task; List<int> list = new(); }",
                        "[Test]\npublic void X() { F(where: new()); }",
                        "[Test]\npublic void X() { var x = c ? a : new(); }",
                        "[Test]\npublic void X() { var x = from a in b where c select d ? e : new(); }",
                        "[Test]\npublic void X() { var s = $\"{(System.Threading.Thread)new(Run)}\"; }",
                        "private static void Make<T>() where T : new(Run) { }",
                        "private static void Make<T>() where T : class, new(1) { }"):
            for wrap in ("{}", "#if UNITY_5_3_OR_NEWER\n{}\n#endif"):
                with self.subTest(members=members, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = [p for p in self.shape(wrap.format(members)) if ": Timer: " not in p]
                    self.assertEqual(len(problems), 1, problems)
                    self.assertRegex(problems[0], r"^Assets/Tests/Suite/A\.cs:\d+: new\(: a target-typed new\( hides the type it "
                                                  r"creates from the text half of gate 7 \(#179\)")
        # #299: constructor constraints `where T : new()` are also banned outside Suite/UnitySmoke (the compiler emits
        # `new T()` as Activator.CreateInstance<T>()).
        for members, count in (
                ("private static T Make<T>() where T : new() => new T();", 1),
                ("private sealed class Box<T> where T : class, new() { }", 1),
                ("private static void Make<T>() where T : class, System.IComparable<T>, IList<int>?, new() { }", 1),
                ("private static void Make<T>() where T : IList<(int, string)>, new() { }", 1),
                ("private static void Make<T>() where T : IEnumerable<int[]>, IDictionary<string, (int[,], List<int[]>)?>, new() { }", 1),
                ("private static void Make<T, U>() where T : class, new() where U : new() { }", 2),
                ("private static void Make<@T>() where @T : global::N.I, new ( ) { }", 1)):
            with self.subTest(members=members):
                self.tearDown()
                self.setUp()
                problems = self.shape(members)
                self.assertEqual(len(problems), count, problems)
                for p in problems:
                    self.assertIn("new(): a new() type constraint", p)
                    self.assertIn("#299", p)
        # Non-new() constraints and explicit-type object creations pass.
        for members in ("private static void Make<T>() where T : class, IEquatable<T> { }",
                        "private static void Make<T>() where T : struct { }",
                        "[Test]\npublic void X() { var q = new Queue<int>(); var t = source.Task; Thread.MemoryBarrier(); }"):
            with self.subTest(members=members):
                self.tearDown()
                self.setUp()
                self.assertEqual(self.shape(members), [])
        # Tuple/array punctuation is allowed only inside <...>, never to disguise a call argument as a constraint.
        for bad in ("private static void Make<T>() where T : IList<int> { F(a, new()); }",
                    "[Test]\npublic void X() { F(a, new()); }"):
            with self.subTest(bad=bad):
                self.tearDown()
                self.setUp()
                problems = self.shape(bad)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("new(: a target-typed new(", problems[0])

    def test_a_name_inside_the_type_arguments_of_task_is_still_read(self):
        # Neon (delta, finding 2) and Opus N1 on PR #180: the view of the text half blanked the type arguments of Task<...>,
        # so a banned name inside them passed; in Unity-only code nothing else saw it.
        cases = (("System.Threading.Tasks.Task<System.Diagnostics.Stopwatch> w = null;", ["Stopwatch"]),
                 ("Task<System.Random> r = null;", ["Random"]),
                 ("Task<Random>.Delay(1);", ["Random", "Task<Random>.Delay"]),
                 ("Task<System.Threading.Timer> t = null;", ["Timer"]),
                 ("Task<System.Threading.Tasks.TaskFactory> f = null;", ["TaskFactory"]),
                 ("Task<(Stopwatch, int)> p = null;", ["Stopwatch"]),
                 ("Task<Func<Random>>.Run(() => null);", ["Random", "Task<Func<Random>>.Run"]),
                 ("int Task = 0; bool b = Task < a ? DateTime.Now > dt : false;", ["DateTime.Now"]),
                 ("bool b = Task < a ? DateTime.Now > dt : Stopwatch.IsHighResolution;", ["DateTime.Now", "Stopwatch"]))
        for code, printed in cases:
            for wrap in ("{}", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n"):
                with self.subTest(code=code, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = self.shape("[Test]\npublic void X() { " + wrap.format(code) + " }")
                    self.assertEqual([re.match(r"^\S+:\d+: (.+?): ", p).group(1) for p in problems], printed, problems)
        # Opus N1: a kit helper that names nothing banned hands a Random and a Stopwatch to Unity-only code.
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/TestKit/Made.cs", "using System.Threading.Tasks;\nnamespace NOPE.TestKit\n{\n    public static class "
                 "Made\n    {\n        public static void Make<T>(out Task<T> made) { made = Task.FromResult(default(T)); }\n"
                 "    }\n}\n")
        problems = self.shape("[Test]\npublic void X()\n{\n#if UNITY_5_3_OR_NEWER\n"
                              "    NOPE.TestKit.Made.Make(out System.Threading.Tasks.Task<Random> r);\n    var unseeded = r.Result.Next();\n"
                              "    NOPE.TestKit.Made.Make(out System.Threading.Tasks.Task<System.Diagnostics.Stopwatch> w);\n"
                              "    w.Result.Start();\n#endif\n}")
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("A.cs:12: Stopwatch: a test never reads a clock", problems[0])
        self.assertIn("A.cs:10: Random: use the kit's Rng", problems[1])

    def test_every_name_that_the_text_half_of_develop_flags_is_still_flagged(self):
        # The patterns of BANNED at 4dbda84, before #179, over the view they read (code_view). Each of their matches must
        # hold the start of a rule that banned_sites reports now.
        develop = [re.compile(r"\bUniTask\s*\.\s*(Delay|DelayFrame|NextFrame|Yield|WaitForEndOfFrame|WaitForFixedUpdate|"
                              r"WaitForSeconds|WaitUntil|WaitWhile|WaitUntilValueChanged|WaitUntilCanceled|Run|RunOnThreadPool|"
                              r"SwitchToThreadPool|SwitchToTaskPool|SwitchToMainThread|SwitchToSynchronizationContext|"
                              r"ReturnToMainThread|ReturnToSynchronizationContext|ReturnToCurrentSynchronizationContext)\b"),
                   re.compile(r"\bAwaitable\s*\.\s*(NextFrameAsync|WaitForSecondsAsync|FixedUpdateAsync|EndOfFrameAsync|"
                              r"BackgroundThreadAsync|MainThreadAsync|FromAsyncOperation)\b"),
                   re.compile(r"\bTask\s*\.\s*Delay\b|\bThread\s*\.\s*Sleep\b|\bWaitForSeconds(?:Realtime)?\b"),
                   re.compile(r"\bStopwatch\b|\bDateTime\s*\.\s*(?:Now|UtcNow)\b|\bTime\s*\.\s*(?:time|deltaTime|frameCount|"
                              r"realtimeSinceStartup|unscaledTime)\b"),
                   re.compile(r"\bSystem\s*\.\s*Random\b|\bnew\s+Random\s*\("),
                   re.compile(r"\bAssert\s*\.\s*(?:ThrowsAsync|CatchAsync|DoesNotThrowAsync)\b")]
        text = ("class C { void M() {\n"
                "  Task<System.Diagnostics.Stopwatch> a; Task<System.Random> b; Task<(int, Stopwatch)> c; Task<Func<System.Random>> d;\n"
                "  bool e = Task < x ? DateTime.Now > y : false; bool f = Task < x ? DateTime . UtcNow > y : Time.time > 1;\n"
                "  var g = new Random(1); var h = System . Random.Shared; Task.Delay(1); Task<int>.Delay(1); Thread.Sleep(1);\n"
                "  UniTask.Delay(1); UniTask.SwitchToThreadPool(); Awaitable.NextFrameAsync(); Awaitable.BackgroundThreadAsync();\n"
                "  Time.deltaTime.ToString(); Time.frameCount.ToString(); new WaitForSeconds(1); new WaitForSecondsRealtime(1);\n"
                "  Assert.ThrowsAsync<X>(null); Assert.CatchAsync(null); Assert.DoesNotThrowAsync(null); var i = $\"{Stopwatch.Frequency}\";\n"
                "  Task<Stopwatch>.Run(null); new Task<System.Random>(null); var j = Task<Task<System.Random>>.Factory;\n"
                "} }\n")
        old_view = c.cs_source.code_view(text)
        sites = c.banned_sites(c.scan_view(text), c.cs_source.lex(text)[0])
        matches = [m for pattern in develop for m in pattern.finditer(old_view)]
        self.assertGreater(len(matches), 25)
        for m in matches:
            with self.subTest(match=m.group(0), at=m.start()):
                self.assertTrue(any(m.start() <= pos < m.end() for pos, _, _ in sites), (m.group(0), sites))
    def test_a_using_static_or_alias_directive_that_hides_a_banned_type_fails(self):
        # Opus T1, T2 and S6, Neon on PR #180 (section A): `using static ...Task;` then Run(...) and Delay(...).
        for directive, printed, names in (
                ("using static System.Threading.Tasks.Task;", "using static System.Threading.Tasks.Task;", "Task"),
                ("using TT = System.Threading.Tasks.Task;", "using TT=System.Threading.Tasks.Task;", "Task"),
                ("global using static System.Threading.Thread;", "using static System.Threading.Thread;", "Thread"),
                ("using DT = System.DateTime;", "using DT=System.DateTime;", "DateTime"),
                ("using static System.Threading.Tasks.Parallel;", "using static System.Threading.Tasks.Parallel;", "Parallel"),
                ("using TF = System.Threading.Tasks.TaskFactory<int>;", "using TF=System.Threading.Tasks.TaskFactory<int>;", "TaskFactory"),
                ("using static Cysharp.Threading.Tasks.UniTask;", "using static Cysharp.Threading.Tasks.UniTask;", "UniTask"),
                ("using static UnityEngine.Awaitable;", "using static UnityEngine.Awaitable;", "Awaitable"),
                ("using static UnityEngine.Time;", "using static UnityEngine.Time;", "Time"),
                ("using static NUnit.Framework.Assert;", "using static NUnit.Framework.Assert;", "Assert"),
                ("using static System.Threading.ThreadPool;", "using static System.Threading.ThreadPool;", "ThreadPool"),
                ("using static System.Threading.Tasks.TaskScheduler;", "using static System.Threading.Tasks.TaskScheduler;",
                 "TaskScheduler"),
                ("using static System.TimeProvider;", "using static System.TimeProvider;", "TimeProvider"),
                ("using CTS = System.Threading.CancellationTokenSource;", "using CTS=System.Threading.CancellationTokenSource;",
                 "CancellationTokenSource"),
                ("using static System.Linq.ParallelEnumerable;", "using static System.Linq.ParallelEnumerable;",
                 "ParallelEnumerable"),
                ("using BW = System.ComponentModel.BackgroundWorker;", "using BW=System.ComponentModel.BackgroundWorker;",
                 "BackgroundWorker"),
                ("using SC = System.Threading.SynchronizationContext;", "using SC=System.Threading.SynchronizationContext;",
                 "SynchronizationContext")):
            with self.subTest(directive=directive):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Suite/A.cs", directive + "\n" + SOURCE.format(body="[Test]\npublic void X() { }"))
                problems = [p for p in c.check_shape(self.root) if not any(k in p for k in
                            ("TaskFactory: work on the thread pool", "TimeProvider: TimeProvider is a clock",
                             "ParallelEnumerable: PLINQ", "BackgroundWorker: BackgroundWorker"))]
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("A.cs:1: `{}`: a using static or alias directive that names {} hides it".format(printed, names),
                              problems[0])
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Suite/A.cs", "using System.Threading.Tasks;\nusing static NOPE.Tests.Suite.Results.ResultAnchors;\n"
                 "using R = NOPE.Runtime.Core.Result;\n" + SOURCE.format(
                     body="[Test]\npublic void X() { using (var s = new CancellationTokenSource()) { } using var t = new "
                          "CancellationTokenSource(); }"))
        self.assertEqual(c.check_shape(self.root), [])

    def test_names_that_hand_no_work_to_another_thread_pass(self):
        body = ("[Test]\npublic void X() {\n"
                "  using (var r = ProfilerRecorder.StartNew(ProfilerCategory.Memory, \"GC\")) { }\n"
                "  TaskScheduler.UnobservedTaskException += OnTask; UniTaskScheduler.UnobservedTaskException += OnUniTask;\n"
                "  var id = Environment.CurrentManagedThreadId; Volatile.Read(ref _stop); var t = Task.FromResult(1);\n"
                "  TimerCallback callback = null; var Delay_Timer_X = 1; MyTaskFactory.Create(); var p = Parallelism;\n"
                "  var Timer = 1; Timer = 2; ThreadStart body = Run; var u = Task<int>.FromResult(1); ValueTask<int> v = default;\n"
                "  var l = new List<int>(); var c = new ManualUniTask<int>(); bool b = Task < x && y > z;\n"
                "  // Task.Run(() => { }); new Thread(Run); Parallel.For(0, 1, i => { }); Thread t = new(Run);\n"
                "  var s = \"Task.Run ThreadPool.QueueUserWorkItem new Thread( Timer TaskScheduler.Default LongRunning\";\n}")
        self.assertEqual(self.shape(body), [])
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape("[UnityTest]\npublic IEnumerator X() { var w = Task.Run(() => { }); "
                                    "new Thread(Run).Start(); new Task(Run).Start(); Thread t = new(Run); yield return null; }",
                                    rel="Assets/Tests/Suite/UnitySmoke/S.cs"), [])

    def test_the_constructs_as_the_gate_prints_them(self):
        for text, printed in (("new  Thread (", "new Thread("), ("Task . Run", "Task.Run"), ("new (", "new("),
                              ("new\n global :: System . Threading . Thread(", "new global::System.Threading.Thread(")):
            with self.subTest(text=text):
                self.assertEqual(c.construct(text), printed)

    def test_the_view_of_the_text_half_drops_only_the_at_sign(self):
        for text, view in (("Task.@Run(f);", "Task. Run(f);"), ("@Task<(int a, List<int>)>.Run(f);", " Task<(int a, List<int>)>.Run(f);"),
                           ('x = @"@Task";', 'x = @"     ";'), ("Task<Foo(Task.Run(x))>", "Task<Foo(Task.Run(x))>"),
                           ("Task < x && y > z", "Task < x && y > z"), ("Task<Random>", "Task<Random>")):
            with self.subTest(text=text):
                self.assertEqual(c.scan_view(text), view)

    def test_issue_181_apis_fail_in_suite_kit_and_unity_only_code(self):
        cases = (
            ("provider.CreateTimer(_ => { }, null, TimeSpan.Zero, Timeout.InfiniteTimeSpan);", [".CreateTimer"]),
            ("var tp = TimeProvider.System;", ["TimeProvider"]),
            ("ITimer t = null;", ["ITimer"]),
            ("var t = new PeriodicTimer(TimeSpan.FromMilliseconds(1));", ["PeriodicTimer"]),
            ("Task.Yield();", ["Task.Yield"]),
            ("Task<int>.Yield();", ["Task<int>.Yield"]),
            ("var y = default(YieldAwaitable);", ["YieldAwaitable"]),
            ("var y = default(YieldAwaitable.YieldAwaiter);", ["YieldAwaitable", "YieldAwaiter"]),
            ("source.Task.ContinueWith(_ => { });", [".ContinueWith"]),
            ("source.Task.ContinueWith(_ => { }, TaskContinuationOptions.ExecuteSynchronously);",
             ["TaskContinuationOptions", ".ContinueWith"]),
            ("cts.CancelAfter(10);", [".CancelAfter"]),
            ("cts.CancelAfter(TimeSpan.FromMilliseconds(1));", [".CancelAfter"]),
            ("var s = new CancellationTokenSource(10);", ["new CancellationTokenSource(1"]),
            ("var s = new System.Threading.CancellationTokenSource(TimeSpan.FromMilliseconds(1));",
             ["new System.Threading.CancellationTokenSource(T"]),
            ("source.Task.WaitAsync(TimeSpan.FromMilliseconds(1));", [".WaitAsync"]),
            ("source.Task.WaitAsync(ct);", [".WaitAsync"]),
            ("items.AsParallel().ForAll(_ => { });", [".AsParallel"]),
            ("ParallelEnumerable.Range(0, 1);", ["ParallelEnumerable"]),
            ("ParallelQuery<int> q = null;", ["ParallelQuery"]),
            ("var w = new BackgroundWorker();", ["BackgroundWorker"]),
            ("SynchronizationContext.Current.Post(_ => { }, null);", [".Post"]),
            ("var ctx = new SynchronizationContext();", ["new SynchronizationContext("]),
            ("var ctx = new System.Threading.SynchronizationContext();", ["new System.Threading.SynchronizationContext("]),
            ("var o = TaskCreationOptions.RunContinuationsAsynchronously;",
             ["TaskCreationOptions", "RunContinuationsAsynchronously"]),
            ("var o = TaskContinuationOptions.RunContinuationsAsynchronously;",
             ["TaskContinuationOptions", "RunContinuationsAsynchronously"]),
            ("var ty = typeof(Thread);", ["typeof(Thread)"]),
            ("var ty = typeof(global::System.Threading.Thread);", ["typeof(global::System.Threading.Thread)"]),
            ("var ty = typeof(Timer);", ["typeof(Timer)", "Timer"]),
            ("var ty = typeof(System.Threading.Timer);", ["typeof(System.Threading.Timer)", "Timer"]),
        )
        for code, expected in cases:
            for rel, wrap in (("Assets/Tests/Suite/A.cs", "{}"), ("Assets/Tests/TestKit/K.cs", "{}"),
                              ("Assets/Tests/Suite/A.cs", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n")):
                with self.subTest(code=code, rel=rel, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = self.shape("[Test]\npublic void X() { " + wrap.format(code) + " }", rel=rel)
                    self.assertEqual([re.match(r"^\S+:\d+: (.+?): ", p).group(1) for p in problems], expected, problems)
                    self.assertTrue(any("#181" in p for p in problems), problems)

    def test_issue_181_non_false_positives_and_sync_context_subclass(self):
        # Property.ForAll, parameterless CancellationTokenSource() and QueueContext overriding Post without calling it pass.
        good = (
            "[Test]\npublic void X() {\n"
            "  Property.ForAll(Digit, a => { });\n"
            "  using (var a = new CancellationTokenSource()) { }\n"
            "  using (var b = new System.Threading.CancellationTokenSource( )) { }\n"
            "}\n"
            "private sealed class QueueContext : SynchronizationContext\n{\n"
            "  public override void Post(SendOrPostCallback d, object state) { }\n"
            "  public override void Send(SendOrPostCallback d, object state) { d(state); }\n"
            "  public override SynchronizationContext CreateCopy() => this;\n"
            "}\n"
        )
        self.assertEqual(self.shape(good), [])
        # Calling Post unqualified, base.Post, or base.CreateCopy inside a SynchronizationContext subclass fails.
        complete_base = ("public override void Post(SendOrPostCallback d, object state) { } "
                         "public override void Send(SendOrPostCallback d, object state) { d(state); } ")
        for body in (
            "private sealed class Bad : SynchronizationContext { " + complete_base
            + "public override SynchronizationContext CreateCopy() => this; public void Go() => Post(_ => { }, null); }",
            "private sealed class Bad : SynchronizationContext { " + complete_base
            + "public override SynchronizationContext CreateCopy() => this; public void Go() => base.Post(_ => { }, null); }",
            "private sealed class Bad : SynchronizationContext { " + complete_base
            + "public override SynchronizationContext CreateCopy() => base.CreateCopy(); }",
        ):
            with self.subTest(body=body):
                self.tearDown()
                self.setUp()
                problems = self.shape(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("SynchronizationContext.Post on the base class queues to the thread pool (#181)", problems[0])

    def test_sync_context_subclass_must_override_post_send_and_create_copy(self):
        # #181 / PR #265 B1: an empty SynchronizationContext subclass (or one missing Post, Send, or CreateCopy)
        # inherits the base class's thread-pool Post or CreateCopy, and grandchildren are checked transitively.
        for body, missing in (
            # Reviewer's exact empty subclass case:
            ("private sealed class AnyContext : SynchronizationContext { }\n"
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new AnyContext()); }",
             "Post, Send, CreateCopy"),
            ("private sealed class PostOnly : SynchronizationContext { "
             "public override void Post(SendOrPostCallback d, object state) { } }",
             "Send, CreateCopy"),
            ("private sealed class NoCopy : SynchronizationContext { "
             "public override void Post(SendOrPostCallback d, object state) { } "
             "public override void Send(SendOrPostCallback d, object state) { d(state); } }",
             "CreateCopy"),
            ("private sealed class NoSend : SynchronizationContext { "
             "public override void Post(SendOrPostCallback d, object state) { } "
             "public override SynchronizationContext CreateCopy() => this; }",
             "Send"),
            ("private sealed class HidingNotOverride : SynchronizationContext { "
             "public new void Post(SendOrPostCallback d, object state) { } "
             "public override void Send(SendOrPostCallback d, object state) { d(state); } "
             "public override SynchronizationContext CreateCopy() => this; }",
             "Post"),
            # Grandchild deriving through a valid intermediate subclass:
            ("private class Mid : SynchronizationContext { "
             "public override void Post(SendOrPostCallback d, object state) { } "
             "public override void Send(SendOrPostCallback d, object state) { d(state); } "
             "public override SynchronizationContext CreateCopy() => this; }\n"
             "private sealed class Leaf : Mid { }",
             "Post, Send, CreateCopy"),
        ):
            with self.subTest(body=body):
                self.tearDown()
                self.setUp()
                problems = self.shape(body)
                self.assertTrue(any("without overriding " + missing in p and "#181" in p for p in problems), problems)

        # Unqualified Post inside a grandchild subclass is also flagged.
        self.tearDown()
        self.setUp()
        grandchild_post = (
            "private class Mid : SynchronizationContext { "
            "public override void Post(SendOrPostCallback d, object state) { } "
            "public override void Send(SendOrPostCallback d, object state) { d(state); } "
            "public override SynchronizationContext CreateCopy() => this; }\n"
            "private sealed class Leaf : Mid { "
            "public override void Post(SendOrPostCallback d, object state) { } "
            "public override void Send(SendOrPostCallback d, object state) { d(state); } "
            "public override SynchronizationContext CreateCopy() => this; "
            "public void Go() => Post(_ => { }, null); }"
        )
        problems = self.shape(grandchild_post)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("SynchronizationContext.Post on the base class queues to the thread pool (#181)", problems[0])

    def test_configure_await_options_and_option_casts_fail(self):
        # #181 / PR #265 B2: ConfigureAwaitOptions (ForceYielding or numeric cast) and casts to
        # TaskCreationOptions / TaskContinuationOptions (all spellings) fail gate 7.
        for body, needle in (
            ("[Test] public void X() { _ = Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding); }",
             "ConfigureAwaitOptions"),
            ("[Test] public void X() { _ = Task.CompletedTask.ConfigureAwait((ConfigureAwaitOptions)4); }",
             "ConfigureAwaitOptions"),
            ("[Test] public void X() { _ = Task.CompletedTask.ConfigureAwait((global::System.Threading.Tasks.ConfigureAwaitOptions)4); }",
             "ConfigureAwaitOptions"),
            ("[Test] public void X() { _ = new TaskCompletionSource<int>((TaskCreationOptions)64); }",
             "TaskCreationOptions and TaskContinuationOptions"),
            ("[Test] public void X() { _ = new TaskCompletionSource<int>((System.Threading.Tasks.TaskCreationOptions)64); }",
             "TaskCreationOptions and TaskContinuationOptions"),
            ("[Test] public void X() { _ = new TaskCompletionSource<int>((global::System.Threading.Tasks.TaskCreationOptions)64); }",
             "TaskCreationOptions and TaskContinuationOptions"),
            ("[Test] public void X() { var o = (TaskContinuationOptions)64; }",
             "TaskCreationOptions and TaskContinuationOptions"),
            ("[Test] public void X() { var o = (System.Threading.Tasks.TaskContinuationOptions)64; }",
             "TaskCreationOptions and TaskContinuationOptions"),
            ("[Test] public void X() { var o = (global::System.Threading.Tasks.TaskContinuationOptions)64; }",
             "TaskCreationOptions and TaskContinuationOptions"),
        ):
            with self.subTest(body=body):
                self.tearDown()
                self.setUp()
                problems = self.shape(body)
                self.assertTrue(any(needle in p and "#181" in p for p in problems), problems)

        # using static / alias directives for ConfigureAwaitOptions also fail.
        for directive in ("using static System.Threading.Tasks.ConfigureAwaitOptions;",
                          "using CAO = System.Threading.Tasks.ConfigureAwaitOptions;"):
            with self.subTest(directive=directive):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Suite/A.cs", directive + "\n" + SOURCE.format(body="[Test]\npublic void X() { }"))
                problems = c.check_shape(self.root)
                self.assertTrue(any("names ConfigureAwaitOptions" in p for p in problems), problems)

        # Plain ConfigureAwait(false) and ManualUniTask still pass.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "[Test] public void X() { _ = Task.CompletedTask.ConfigureAwait(false); _ = new ManualUniTask<int>(); }"
        ), [])

    def test_issue_283_indirect_option_flags_and_task_completion_source_fail(self):
        # #283: indirect option-flag values (nullable cast, enum arithmetic, Enum.Parse/ToObject, is-pattern) and
        # TaskCompletionSource fail gate 7 across Suite, TestKit and Unity-only regions.
        for code, needle in (
            ("_ = new TaskCompletionSource<int>(((TaskCreationOptions?)64).Value);", "TaskCreationOptions"),
            ("_ = new TaskCompletionSource<int>(TaskCreationOptions.None + 64);", "TaskCreationOptions"),
            ('_ = new TaskCompletionSource<int>(Enum.Parse<TaskCreationOptions>("RunContinuationsAsynchronously"));',
             "TaskCreationOptions"),
            ('_ = new TaskCompletionSource<int>((TaskCreationOptions)Enum.ToObject(typeof(TaskCreationOptions), 64));',
             "TaskCreationOptions"),
            ("_ = obj is TaskCreationOptions o ? new TaskCompletionSource<int>(o) : null;", "TaskCreationOptions"),
            ("var o = ((TaskContinuationOptions?)64).Value;", "TaskContinuationOptions"),
            ("var o = TaskContinuationOptions.None + 64;", "TaskContinuationOptions"),
            ("var o = obj is TaskContinuationOptions c ? c : default;", "TaskContinuationOptions"),
            ("_ = new TaskCompletionSource<int>();", "TaskCompletionSource"),
            ("_ = new TaskCompletionSource();", "TaskCompletionSource"),
        ):
            for rel, wrap in (("Assets/Tests/Suite/A.cs", "{}"), ("Assets/Tests/TestKit/K.cs", "{}"),
                              ("Assets/Tests/Suite/A.cs", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n")):
                with self.subTest(code=code, rel=rel, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = self.shape("[Test]\npublic void X(object obj) { " + wrap.format(code) + " }", rel=rel)
                    self.assertTrue(any(needle in p and "#283" in p for p in problems), problems)

        # Aliases / derived types of TaskCompletionSource also fail.
        for src, needle in (
            ("using TCS = System.Threading.Tasks.TaskCompletionSource;\n" + SOURCE.format(body="[Test] public void X() { }"),
             "names TaskCompletionSource"),
            (SOURCE.format(body="private sealed class MyTcs : TaskCompletionSource { }"), "`MyTcs : TaskCompletionSource`"),
        ):
            with self.subTest(needle=needle):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Suite/A.cs", src)
                problems = c.check_shape(self.root)
                self.assertTrue(any(needle in p for p in problems), problems)

        # Green: non-banned enums with Enum.Parse, nullable cast, arithmetic, and is-pattern still pass.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "private enum LocalFlag { None = 0, A = 1 }\n"
            "[Test] public void X(object obj) {\n"
            "  var a = ((LocalFlag?)1).Value;\n"
            "  var b = LocalFlag.None + 1;\n"
            '  var c = Enum.Parse<LocalFlag>("A");\n'
            "  var d = obj is LocalFlag f ? f : LocalFlag.None;\n"
            "  _ = (a, b, c, d, Task.CompletedTask.ConfigureAwait(false), new ManualUniTask<int>());\n}"
        ), [])

    def test_issue_283_cross_file_and_unity_smoke_sync_context_subclasses(self):
        # #283: deriving from a SynchronizationContext subclass declared in Suite/UnitySmoke (even in another
        # namespace or through an alias) or in another Suite file still requires overriding Post, Send and CreateCopy.
        smoke_ns = ("namespace NOPE.Tests.Suite.UnitySmoke.X { "
                    "public class SmokeContext : System.Threading.SynchronizationContext { } }")
        smoke_hidden_ns = ("namespace NOPE.Tests.Suite { "
                           "public class HiddenSmokeContext : System.Threading.SynchronizationContext { } }")
        smoke_aliased = ("using SC = System.Threading.SynchronizationContext;\n"
                         "namespace NOPE.Tests.Suite { public class AliasedSmokeContext : SC { } }")
        smoke_task = "namespace NOPE.Tests.Suite { public class SmokeTask : System.Threading.Tasks.Task { } }"
        valid_base = ("namespace NOPE.Tests.Suite { public class GoodBaseContext : System.Threading.SynchronizationContext { "
                      "public override void Post(System.Threading.SendOrPostCallback d, object s) { } "
                      "public override void Send(System.Threading.SendOrPostCallback d, object s) { d(s); } "
                      "public override System.Threading.SynchronizationContext CreateCopy() => this; } }")

        for extra, suite_body, expected_needles in (
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_ns},
             "private sealed class SmokeLeaf : NOPE.Tests.Suite.UnitySmoke.X.SmokeContext { }",
             ["without overriding Post, Send, CreateCopy", "UnitySmoke"]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_hidden_ns},
             "private sealed class SmokeLeaf : HiddenSmokeContext { }",
             ["without overriding Post, Send, CreateCopy"]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_aliased},
             "private sealed class SmokeLeaf : AliasedSmokeContext { }",
             ["without overriding Post, Send, CreateCopy"]),
            ({"Assets/Tests/Suite/Base.cs": valid_base},
             "private sealed class BadLeaf : GoodBaseContext { }",
             ["without overriding Post, Send, CreateCopy"]),
            ({"Assets/Tests/Suite/Base.cs": valid_base},
             "private sealed class PostingLeaf : GoodBaseContext { "
             "public override void Post(SendOrPostCallback d, object s) { } "
             "public override void Send(SendOrPostCallback d, object s) { d(s); } "
             "public override SynchronizationContext CreateCopy() => this; "
             "public void Go() => Post(_ => { }, null); }",
             ["SynchronizationContext.Post on the base class queues to the thread pool"]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_task},
             "private sealed class BadTask : SmokeTask { }",
             ["`BadTask : SmokeTask` (via `Task`)"]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_ns},
             "[Test] public void X() { _ = typeof(NOPE.Tests.Suite.UnitySmoke.X.SmokeContext); }",
             ["UnitySmoke"]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_hidden_ns},
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new HiddenSmokeContext()); }",
             ["new HiddenSmokeContext("]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_hidden_ns},
             "[Test] public void X() { _ = Activator.CreateInstance(typeof(HiddenSmokeContext)); }",
             ["typeof(HiddenSmokeContext)"]),
        ):
            with self.subTest(suite_body=suite_body):
                self.tearDown()
                self.setUp()
                for rel, content in extra.items():
                    self.add(rel, content)
                problems = self.shape(suite_body)
                for needle in expected_needles:
                    self.assertTrue(any(needle in p for p in problems), problems)

        # Green: UnitySmoke itself may declare an empty SynchronizationContext subclass; comments mentioning UnitySmoke
        # pass; a cross-file subclass that overrides Post, Send and CreateCopy without calling Post/base.CreateCopy passes.
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Suite/UnitySmoke/X.cs", smoke_ns)
        self.add("Assets/Tests/Suite/Base.cs", valid_base)
        self.assertEqual(self.shape(
            "// Real requests live in Suite/UnitySmoke.\n"
            "private sealed class GoodLeaf : GoodBaseContext {\n"
            "  public override void Post(SendOrPostCallback d, object s) { }\n"
            "  public override void Send(SendOrPostCallback d, object s) { d(s); }\n"
            "  public override SynchronizationContext CreateCopy() => this;\n"
            "}\n"
            '[Test] public void X() { _ = "UnitySmoke"; }'
        ), [])

    def test_issue_283_an_alias_in_the_using_file_hides_no_cross_file_base(self):
        # Review of PR #292 (B1): a file-local `using` alias in the file that derives, creates or names a cross-file type
        # is resolved as in the file that declares it, so `using H = <cross-file context>; class Leaf : H { }` fails.
        smoke_hidden_ns = ("namespace NOPE.Tests.Suite { "
                           "public class HiddenSmokeContext : System.Threading.SynchronizationContext { } }")
        smoke_task = "namespace NOPE.Tests.Suite { public class SmokeTask : System.Threading.Tasks.Task { } }"
        regression_context = ("namespace NOPE.Tests.Regression { "
                              "public class RegressionContext : System.Threading.SynchronizationContext { } }")
        overrides = ("public override void Post(SendOrPostCallback d, object s) { } "
                     "public override void Send(SendOrPostCallback d, object s) { d(s); } "
                     "public override SynchronizationContext CreateCopy() => this; ")
        for extra, alias, body, expected in (
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_hidden_ns}, "using H = NOPE.Tests.Suite.HiddenSmokeContext;",
             "private sealed class Leaf : H { }",
             ["`Leaf` derives from SynchronizationContext without overriding Post, Send, CreateCopy"]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_hidden_ns}, "using H = NOPE.Tests.Suite.HiddenSmokeContext;",
             "private sealed class Leaf : H { " + overrides + "public void Go() => Post(_ => { }, null); }",
             ["SynchronizationContext.Post on the base class queues to the thread pool"]),
            ({"Assets/Tests/Regression/R.cs": regression_context},
             "using R = global::NOPE.Tests.Regression.RegressionContext;",
             "private sealed class Leaf : R { }",
             ["`Leaf` derives from SynchronizationContext without overriding Post, Send, CreateCopy"]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_task}, "using T2 = NOPE.Tests.Suite.SmokeTask;",
             "private sealed class BadTask : T2 { }",
             ["`BadTask : T2` (the alias `T2` stands for `SmokeTask`, via `Task`)"]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_hidden_ns}, "using H = NOPE.Tests.Suite.HiddenSmokeContext;",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new H()); }",
             ["new H(", "Suite/UnitySmoke is exempt from gate 7"]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_hidden_ns}, "using H = NOPE.Tests.Suite.HiddenSmokeContext;",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new H { }); }",
             ["new H{", "Suite/UnitySmoke is exempt from gate 7"]),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_hidden_ns}, "using H = NOPE.Tests.Suite.HiddenSmokeContext;",
             "[Test] public void X() { _ = typeof(H[]); }",
             ["typeof(H[])"]),
        ):
            for wrap in ("{}", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n"):
                with self.subTest(alias=alias, body=body, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    for rel, content in extra.items():
                        self.add(rel, content)
                    self.add("Assets/Tests/Suite/A.cs", alias + "\nusing System.Threading;\n" + SOURCE.format(
                        body=wrap.format(body)))
                    problems = c.check_shape(self.root)
                    for needle in expected:
                        self.assertTrue(any(needle in p for p in problems), (needle, problems))

        # Green: an alias of a complete cross-file context whose leaf overrides all three, and an alias of an unrelated
        # type, pass.
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Suite/Base.cs",
                 "namespace NOPE.Tests.Suite { public class GoodBaseContext : System.Threading.SynchronizationContext { "
                 "public override void Post(System.Threading.SendOrPostCallback d, object s) { } "
                 "public override void Send(System.Threading.SendOrPostCallback d, object s) { d(s); } "
                 "public override System.Threading.SynchronizationContext CreateCopy() => this; } }")
        self.add("Assets/Tests/Suite/A.cs",
                 "using G = NOPE.Tests.Suite.GoodBaseContext;\nusing L = System.Collections.Generic.List<int>;\n"
                 "using System.Threading;\n" + SOURCE.format(
                     body="private sealed class Leaf : G { " + overrides + "}\n"
                          "private sealed class Items : L { }\n"
                          "[Test] public void X() { _ = new L { 1 }; _ = typeof(L); }"))
        self.assertEqual(c.check_shape(self.root), [])

    def test_issue_283_an_object_initializer_without_arguments_creates_like_a_constructor_call(self):
        # Review of PR #292 (B2): `new X { ... }` calls X's constructor as `new X(...)` does. Every rule of the text half
        # that bans `new X(...)` bans it too: the base SynchronizationContext, Thread, Task, Task<...> and a context
        # declared in Suite/UnitySmoke. The gate prints the construct without spaces: `new Thread{`.
        smoke_hidden_ns = ("namespace NOPE.Tests.Suite { "
                           "public class HiddenSmokeContext : System.Threading.SynchronizationContext { } }")
        for extra, code, expected in (
            ({}, "SynchronizationContext.SetSynchronizationContext(new SynchronizationContext { });",
             "new SynchronizationContext{"),
            ({}, "var ctx = new global::System.Threading.SynchronizationContext\n{\n};",
             "new global::System.Threading.SynchronizationContext{"),
            ({}, "var t = new Thread { IsBackground = true };", "new Thread{"),
            ({}, "var t = new Task { };", "new Task{"),
            ({}, "var t = new Task<int> { };", "new Task<int>{"),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_hidden_ns},
             "SynchronizationContext.SetSynchronizationContext(new HiddenSmokeContext { });", "new HiddenSmokeContext{"),
            ({"Assets/Tests/Suite/UnitySmoke/X.cs": smoke_hidden_ns},
             "SynchronizationContext.SetSynchronizationContext(new NOPE.Tests.Suite.HiddenSmokeContext { });",
             "new NOPE.Tests.Suite.HiddenSmokeContext{"),
        ):
            for rel, wrap in (("Assets/Tests/Suite/A.cs", "{}"), ("Assets/Tests/TestKit/K.cs", "{}"),
                              ("Assets/Tests/Suite/A.cs", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n")):
                with self.subTest(code=code, rel=rel, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    for extra_rel, content in extra.items():
                        self.add(extra_rel, content)
                    problems = self.shape("[Test]\npublic void X() { " + wrap.format(code) + " }", rel=rel)
                    self.assertTrue(any(expected in p for p in problems), (expected, problems))

        # Green: collection and anonymous initializers, and an array of a banned type, create no banned object.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "[Test]\npublic void X() {\n"
            "  var items = new List<int> { 1, 2 };\n"
            "  var pair = new { A = 1 };\n"
            "  var map = new Dictionary<string, SynchronizationContext> { };\n}"
        ), [])

    def run_files(self, extra, rel, text, use, needles):
        """Adds extra and the file rel (USE in text replaced by use), plain and with use in Unity-only code, and checks
        that shape reports each needle."""
        for wrap in ("{}", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n"):
            with self.subTest(text=text, use=use, wrap=wrap):
                self.tearDown()
                self.setUp()
                for extra_rel, content in extra.items():
                    self.add(extra_rel, content)
                self.add(rel, text.replace("USE", wrap.format(use)))
                problems = c.check_shape(self.root)
                for needle in needles:
                    self.assertTrue(any(needle in p for p in problems), (needle, problems))

    def assert_only_outside_names(self, problems, names):
        """The green half of a #283 alias or type-argument test, since the review of #331: the rule under test (a
        creation, a base list, typeof) reports nothing, and the only problems are the name rule's, which fails every
        use of a context declared outside non-smoke Suite and TestKit (declared_name_sites)."""
        named = [p for p in problems
                 if any(": {}: {}".format(n, c.OUTSIDE_DERIVED_REF) in p for n in names)]
        self.assertEqual([p for p in problems if p not in named], [])
        self.assertTrue(named, problems)

    def test_issue_283_chained_and_namespace_scoped_aliases_resolve_to_a_fixpoint(self):
        # Delta review of PR #292 (B1): an alias is looked up in the namespace body around the name (a sibling body's
        # alias of the same name never applies), and an alias that names another alias is followed to the end, in the
        # file that uses a type and in the file that declares it.
        smoke = {"Assets/Tests/Suite/UnitySmoke/X.cs": (
            "namespace NOPE.Tests.Suite { "
            "public class ZProbeSmokeCtx : System.Threading.SynchronizationContext { public int Tag { get; set; } } "
            "public class ZProbeSmokeTask : System.Threading.Tasks.Task { public ZProbeSmokeTask() : base(() => { }) { } } }")}
        missing = "derives from SynchronizationContext without overriding Post, Send, CreateCopy"
        exempt = "Suite/UnitySmoke is exempt from gate 7"
        chained = ("using System.Threading;\nusing A = NOPE.Tests.Suite.ZProbeSmokeCtx;\n"
                   "namespace NOPE.Tests.Suite\n{\n    using B = A;\n    internal sealed class T\n    {\nUSE\n    }\n}\n")
        for use, needles in (
            ("private sealed class Leaf : B { }", ["`Leaf` " + missing]),
            ("[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new B { Tag = 1 }); }",
             ["new B{", exempt]),
            ("[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new B()); }", ["new B(", exempt]),
            ("[Test] public void X() { _ = typeof(B); }", ["typeof(B)"]),
        ):
            self.run_files(smoke, "Assets/Tests/Suite/A.cs", chained, use, needles)
        self.run_files(smoke, "Assets/Tests/Suite/A.cs",
                       "using A = NOPE.Tests.Suite.ZProbeSmokeTask;\n"
                       "namespace NOPE.Tests.Suite\n{\n    using B = A;\nUSE\n}\n",
                       "internal sealed class BadTask : B { }",
                       ["`BadTask : B` (the alias `B` stands for `ZProbeSmokeTask`, via `Task`)"])
        # Three hops over three nested scopes.
        self.run_files(smoke, "Assets/Tests/Suite/A.cs",
                       "using A = NOPE.Tests.Suite.ZProbeSmokeCtx;\nnamespace NOPE\n{\n    using B = A;\n"
                       "    namespace Tests.Suite\n    {\n        using C = B;\nUSE\n    }\n}\n",
                       "internal sealed class Leaf : C { }", ["`Leaf` " + missing])
        # A sibling namespace body declaring an alias of the same name, after or before the one that applies.
        for decoy_first in (False, True):
            decoy = "namespace NOPE.Tests.Suite.ZProbeDecoy\n{\n    using H = System.Object;\n}\n"
            real = ("namespace NOPE.Tests.Suite\n{\n    using System.Threading;\n"
                    "    using H = NOPE.Tests.Suite.ZProbeSmokeCtx;\nUSE\n}\n")
            text = decoy + real if decoy_first else real + decoy
            self.run_files(smoke, "Assets/Tests/Suite/A.cs", text, "internal sealed class Leaf : H { }",
                           ["`Leaf` " + missing])
            self.run_files(smoke, "Assets/Tests/Suite/A.cs", text,
                           "internal static class Make { public static object X() => new H { Tag = 1 }; }",
                           ["new H{", exempt])
        # A chained alias in the file that declares the context hides it from the cross-file closure no more.
        self.run_files({"Assets/Tests/Suite/UnitySmoke/X.cs": (
                            "using A = System.Threading.SynchronizationContext;\n"
                            "namespace NOPE.Tests.Suite { using B = A; public class ZProbeChainedDerived : B { } }")},
                       "Assets/Tests/Suite/A.cs", SOURCE.format(body="USE"),
                       "[Test] public void X() { System.Threading.SynchronizationContext.SetSynchronizationContext("
                       "new ZProbeChainedDerived()); }",
                       ["new ZProbeChainedDerived(", exempt])

        # Green: an alias applies only in its own scope. An inner alias shadows an outer one of the same name, and a
        # sibling body's alias of a context (declared in Regression, not Suite/UnitySmoke whose type names are always
        # banned by #299) does not make this body's alias of object a context.
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Regression/X.cs",
                 "namespace NOPE.Tests.Suite { "
                 "public class ZProbeRegCtx : System.Threading.SynchronizationContext { public int Tag { get; set; } } }")
        self.add("Assets/Tests/Suite/A.cs",
                 "using H = NOPE.Tests.Suite.ZProbeRegCtx;\n"
                 "namespace NOPE.Tests.Suite.Plain\n{\n    using H = System.Object;\n"
                 "    internal sealed class Inner : H { }\n"
                 "    internal static class Make { public static object X() => new H(); }\n}\n"
                 "namespace NOPE.Tests.Suite.Other\n{\n    using K = System.Object;\n"
                 "    internal sealed class Sibling : K { }\n}\n"
                 "namespace NOPE.Tests.Suite.Third\n{\n    using K = NOPE.Tests.Suite.ZProbeRegCtx;\n}\n")
        self.assert_only_outside_names(c.check_shape(self.root), {"ZProbeRegCtx"})

    def test_issue_283_type_arguments_of_a_qualifier_hide_no_nested_type(self):
        # Delta review of PR #292 (B2): the type arguments of a qualifier are skipped, balanced, by the one skipper
        # (qualified_type) that type_name and the `new` rules share: Outer<int>.Inner names Inner, in an alias and in
        # `new ... { }` or `new ...()`.
        tokens = lambda text: c.cs_source.lex(text)[0]  # noqa: E731
        for text, name in (("Task<int>?", "Task"), ("System.Collections.Generic.List<Thread>", "List"),
                           ("Outer<int>.Inner", "Inner"), ("global::NS.Outer<List<int>>.Inner<string>[]", "Inner"),
                           ("ref readonly Task", "Task"), ("(int, Task)", None)):
            with self.subTest(type_name=text):
                self.assertEqual(c.type_name(tokens(text)), name)

        smoke = {"Assets/Tests/Suite/UnitySmoke/X.cs": (
            "namespace NOPE.Tests.Suite { public class ZProbeSmokeOuter<T> { "
            "public class ZProbeNestedCtx : System.Threading.SynchronizationContext { public int Tag { get; set; } } } }")}
        exempt = "Suite/UnitySmoke is exempt from gate 7"
        aliased = ("using System.Threading;\nusing H = NOPE.Tests.Suite.ZProbeSmokeOuter<int>.ZProbeNestedCtx;\n"
                   + SOURCE.format(body="USE"))
        plain = "using System.Threading;\n" + SOURCE.format(body="USE")
        for text, use, needles in (
            (aliased, "private sealed class Leaf : H { }",
             ["`Leaf` derives from SynchronizationContext without overriding Post, Send, CreateCopy"]),
            (aliased, "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new H { Tag = 1 }); }",
             ["new H{", exempt]),
            (aliased, "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new H()); }",
             ["new H(", exempt]),
            (aliased, "[Test] public void X() { _ = typeof(H); }", ["typeof(H)"]),
            (plain, "[Test] public void X() { SynchronizationContext.SetSynchronizationContext("
                    "new ZProbeSmokeOuter<int>.ZProbeNestedCtx { Tag = 1 }); }",
             ["new ZProbeSmokeOuter<int>.ZProbeNestedCtx{", exempt]),
            (plain, "[Test] public void X() { SynchronizationContext.SetSynchronizationContext("
                    "new ZProbeSmokeOuter<int>.ZProbeNestedCtx()); }",
             ["new ZProbeSmokeOuter<int>.ZProbeNestedCtx(", exempt]),
            (plain, "[Test] public void X() { SynchronizationContext.SetSynchronizationContext("
                    "new global::NOPE.Tests.Suite.ZProbeSmokeOuter<System.Collections.Generic.List<int>>.ZProbeNestedCtx()); }",
             ["new global::NOPE.Tests.Suite.ZProbeSmokeOuter<System.Collections.Generic.List<int>>.ZProbeNestedCtx(",
              exempt]),
        ):
            self.run_files(smoke, "Assets/Tests/Suite/A.cs", text, use, needles)

        # Green: a creation is read by the type it creates, not by its type arguments or its outer type
        # (declared in Regression, not Suite/UnitySmoke whose type names are always banned by #299).
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Regression/X.cs",
                 "namespace NOPE.Tests.Suite { public class ZProbeRegOuter<T> { "
                 "public class ZProbeNestedCtx : System.Threading.SynchronizationContext { public int Tag { get; set; } } } }")
        self.add("Assets/Tests/Suite/A.cs", "using System.Collections.Generic;\n" + SOURCE.format(
            body="[Test] public void X() {\n"
                 "  var e = new List<int>.Enumerator();\n"
                 "  var d = new Dictionary<int, ZProbeRegOuter<int>.ZProbeNestedCtx>();\n"
                 "  var o = new ZProbeRegOuter<int>();\n}"))
        self.assert_only_outside_names(c.check_shape(self.root), {"ZProbeNestedCtx"})

    def test_issue_283_typeof_reads_every_name_an_alias_stands_for(self):
        # Delta review of PR #292 (B3): in typeof(...) an alias stands for every name on its right-hand side, type
        # arguments included, followed through aliases of aliases. Base lists and `new` keep the type the alias names,
        # so a list of contexts is no context.
        smoke = {"Assets/Tests/Suite/UnitySmoke/X.cs": (
            "namespace NOPE.Tests.Suite { "
            "public class ZProbeSmokeCtx : System.Threading.SynchronizationContext { public int Tag { get; set; } } }")}
        use = ("[Test] public void X() { var ctx = (System.Threading.SynchronizationContext)System.Activator"
               ".CreateInstance(typeof(L).GetGenericArguments()[0]); }")
        for text in (
            "using L = System.Collections.Generic.List<NOPE.Tests.Suite.ZProbeSmokeCtx>;\n"
            + SOURCE.format(body="USE"),
            "using L = System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<"
            "NOPE.Tests.Suite.ZProbeSmokeCtx>>;\n" + SOURCE.format(body="USE"),
            "using NUnit.Framework;\nusing A = NOPE.Tests.Suite.ZProbeSmokeCtx;\nnamespace NOPE.Tests.Suite\n{\n"
            "    using L = System.Collections.Generic.List<A>;\n    public sealed class T\n    {\nUSE\n    }\n}\n",
        ):
            self.run_files(smoke, "Assets/Tests/Suite/A.cs", text, use, ["typeof(L)"])

        # Green: the same alias in a base list and in `new`, and typeof of an alias of a list of int
        # (declared in Regression, not Suite/UnitySmoke whose type names are always banned by #299).
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Regression/X.cs",
                 "namespace NOPE.Tests.Suite { "
                 "public class ZProbeRegCtx : System.Threading.SynchronizationContext { public int Tag { get; set; } } }")
        self.add("Assets/Tests/Suite/A.cs",
                 "using L = System.Collections.Generic.List<NOPE.Tests.Suite.ZProbeRegCtx>;\n"
                 "using I = System.Collections.Generic.List<int>;\n" + SOURCE.format(
                     body="private sealed class Items : L { }\n"
                          "[Test] public void X() { _ = new L { }; _ = new L(); _ = typeof(I); }"))
        self.assert_only_outside_names(c.check_shape(self.root), {"ZProbeRegCtx"})

    def test_issue_283_activator_timed_waits_and_indirect_reflection(self):
        # #283: Activator generic/multi-arg/CreateInstanceFrom, timed/multi-handle waits, Thread.CurrentThread,
        # Type.GetType / Assembly.GetType, and typeof(...) mentioning banned types (including arrays and generics).
        red_cases = (
            ("Activator.CreateInstance<SynchronizationContext>();", "Activator.CreateInstance<SynchronizationContext>"),
            ("System.Activator.CreateInstance<Thread>();", "Activator.CreateInstance<Thread>"),
            ('Activator.CreateInstance("mscorlib", "System.Threading.SynchronizationContext");',
             "Activator.CreateInstance(...)"),
            ("Activator.CreateInstance(fixture, true);", "Activator.CreateInstance(...)"),
            ("Activator.CreateInstance(typeof(SynchronizationContext));", "typeof(SynchronizationContext)"),
            ('Activator.CreateInstanceFrom("a", "b");', "Activator.CreateInstanceFrom"),
            ("task.Wait();", ".Wait("),
            ("task.Wait(10);", ".Wait("),
            ("task.Wait(TimeSpan.FromMilliseconds(1));", ".Wait("),
            ("task.Wait(10, ct);", ".Wait("),
            ("task.Wait(ct);", ".Wait("),
            ("sem.Wait();", ".Wait("),
            ("sem.Wait(10);", ".Wait("),
            ("sem.Wait(TimeSpan.FromSeconds(1));", ".Wait("),
            ("mre.Wait();", ".Wait("),
            ("mre.Wait(10);", ".Wait("),
            ("mre.Wait(TimeSpan.FromSeconds(1));", ".Wait("),
            ("handle.WaitOne(10);", ".WaitOne(1"),
            ("handle.WaitOne(TimeSpan.FromMilliseconds(1));", ".WaitOne(T"),
            ("Task.WaitAll(tasks, 10);", "Task.WaitAll"),
            ("Task<int>.WaitAll(tasks);", "Task<int>.WaitAll"),
            ("Task.WaitAny(tasks, 10);", "Task.WaitAny"),
            ("Task<int>.WaitAny(tasks);", "Task<int>.WaitAny"),
            ("WaitHandle.WaitAll(handles, 10);", "WaitHandle.WaitAll"),
            ("WaitHandle.WaitAny(handles, 10);", "WaitHandle.WaitAny"),
            ("_ = typeof(Thread[]).GetElementType();", "typeof(Thread[])"),
            ("_ = typeof(Timer[,]).GetElementType();", "typeof(Timer[,])"),
            ("_ = typeof(List<Thread>);", "typeof(List<Thread>)"),
            ("_ = typeof(Action<Timer>);", "typeof(Action<Timer>)"),
            ("_ = typeof(Task).GetMethod(\"Run\");", "typeof(Task)"),
            ("_ = typeof(SynchronizationContext[]);", "typeof(SynchronizationContext[])"),
            ("_ = Thread.CurrentThread.GetType();", "Thread.CurrentThread"),
            ("var id = Thread.CurrentThread.ManagedThreadId;", "Thread.CurrentThread"),
            ('_ = Type.GetType("System.Threading.Thread");', ".GetType("),
            ('_ = typeof(int).Assembly.GetType("System.Threading.Thread");', ".GetType("),
        )
        for code, needle in red_cases:
            for rel, wrap in (("Assets/Tests/Suite/A.cs", "{}"), ("Assets/Tests/TestKit/K.cs", "{}"),
                              ("Assets/Tests/Suite/A.cs", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n")):
                with self.subTest(code=code, rel=rel, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = self.shape("[Test]\npublic void X() { " + wrap.format(code) + " }", rel=rel)
                    self.assertTrue(any(needle in p and "#283" in p for p in problems), problems)

        # Directives hiding Activator, WaitHandle, Type or Assembly fail too.
        for directive, name in (
            ("using static System.Activator;", "Activator"),
            ("using Act = System.Activator;", "Activator"),
            ("using static System.Threading.WaitHandle;", "WaitHandle"),
            ("using static System.Type;", "Type"),
            ("using Asm = System.Reflection.Assembly;", "Assembly"),
        ):
            with self.subTest(directive=directive):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Suite/A.cs", directive + "\n" + SOURCE.format(body="[Test] public void X() { }"))
                problems = c.check_shape(self.root)
                self.assertTrue(any("names " + name in p for p in problems), problems)

        # Green: 0-arg Mutex.WaitOne(), 0-arg object.GetType(), Assembly.GetTypes(),
        # Environment.CurrentManagedThreadId, and typeof(UniTask/Awaitable/string[]) pass in any Suite file;
        # 1-arg Activator.CreateInstance(Type) passes only in AllocationCatalogueTests.cs (#299).
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "[Test] public void X(Exception ex, Mutex gate) {\n"
            "  gate.WaitOne();\n"
            "  var id = Environment.CurrentManagedThreadId;\n"
            "  var name = ex.GetType().Name;\n"
            "  var types = typeof(AllocationFixture).Assembly.GetTypes();\n"
            "  _ = (id, name, types, typeof(UniTask), typeof(Awaitable), typeof(string[]));\n}"
        ), [])
        self.assertEqual(self.shape(
            "[Test] public void X(Type fixture) { var instance = Activator.CreateInstance(fixture); _ = instance; }",
            rel=c.ACTIVATOR_ONE_ARG_ALLOWED_FILE,
        ), [])

    def test_issue_299_item1_new_constraint_banned_outside_smoke(self):
        # #299 item 1: `where T : new()` lets a generic factory construct a base SynchronizationContext via `new T()`.
        red_cases = (
            "private static T Make<T>() where T : new() => new T();",
            "[Test] public void X() { static T Make<T>() where T : new() => new T(); "
            "SynchronizationContext.SetSynchronizationContext(Make<SynchronizationContext>()); }",
            "private sealed class Factory<T> where T : class, new() { public T Create() => new T(); }",
            "private delegate T Maker<T>() where T : IComparable<T>, new();",
        )
        for body in red_cases:
            for rel, wrap in (("Assets/Tests/Suite/A.cs", "{}"), ("Assets/Tests/TestKit/K.cs", "{}"),
                              ("Assets/Tests/Suite/A.cs", "#if UNITY_5_3_OR_NEWER\n{}\n#endif")):
                with self.subTest(body=body, rel=rel, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = self.shape(wrap.format(body), rel=rel)
                    self.assertTrue(any("new(): a new() type constraint" in p and "#299" in p for p in problems),
                                    problems)

        # Green: `where T : new()` is allowed inside Suite/UnitySmoke, and non-new() constraints pass everywhere.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape("private static T Make<T>() where T : new() => new T();",
                                    rel="Assets/Tests/Suite/UnitySmoke/S.cs"), [])
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "private static T Id<T>(T x) where T : class => x;\n"
            "private static T Val<T>(T x) where T : struct => x;\n"
            "private static T Unm<T>(T x) where T : unmanaged => x;\n"
            "private static T NonNull<T>(T x) where T : notnull => x;\n"
            "private static bool Eq<T>(T a, T b) where T : IEquatable<T> => a.Equals(b);"
        ), [])

    def test_issue_299_item2_outside_derived_and_smoke_declared_type_names(self):
        # #299 item 2: creating a context or banned-base subclass declared anywhere outside non-smoke Suite/TestKit
        # fails, and referencing any type name declared in Suite/UnitySmoke fails (even without `UnitySmoke` in the
        # namespace), while the namespace word `UnitySmoke` alone is no longer banned.
        reg_ctx = ("namespace NOPE.Tests.Regression { "
                   "public class RegContext : System.Threading.SynchronizationContext { public int Tag { get; set; } } "
                   "public class RegTask : System.Threading.Tasks.Task { public RegTask() : base(() => { }) { } } "
                   "public class RegOuter<T> { public class RegNested : System.Threading.SynchronizationContext { } } }")
        runtime_split = (
            "namespace NOPE.Runtime.Internal {\n"
            "  public class SplitHeaderContext : System.Threading.SynchronizationContext {\n"
            "#if FAST\n    public static int Op(int x)\n#else\n    public static int Op(int x)\n#endif\n    { return x; }\n"
            "  }\n}\n"
        )
        smoke_helper = ("namespace NOPE.Tests.Suite { public static class SmokeHelpers { "
                        "public static System.Threading.SynchronizationContext Base() => "
                        "new System.Threading.SynchronizationContext(); } }")

        for extra, prefix, body, needles in (
            ({"Assets/Tests/Regression/R.cs": reg_ctx}, "",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new RegContext()); }",
             ["new RegContext(", "outside gate 7"]),
            ({"Assets/Tests/Regression/R.cs": reg_ctx}, "",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new RegContext { Tag = 1 }); }",
             ["new RegContext{", "outside gate 7"]),
            ({"Assets/Tests/Regression/R.cs": reg_ctx}, "using RC = NOPE.Tests.Regression.RegContext;\n",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new RC()); }",
             ["new RC(", "outside gate 7"]),
            ({"Assets/Tests/Regression/R.cs": reg_ctx}, "using RC = NOPE.Tests.Regression.RegContext;\n",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new RC { Tag = 1 }); }",
             ["new RC{", "outside gate 7"]),
            ({"Assets/Tests/Regression/R.cs": reg_ctx}, "",
             "[Test] public void X() { _ = new RegTask(); }",
             ["new RegTask(", "outside gate 7"]),
            ({"Assets/Tests/Regression/R.cs": reg_ctx}, "",
             "[Test] public void X() { _ = new RegOuter<int>.RegNested(); }",
             ["new RegOuter<int>.RegNested(", "outside gate 7"]),
            ({"Packages/Unity-NOPE/Runtime/Internal/Split.cs": runtime_split}, "",
             "[Test] public void X() { _ = new SplitHeaderContext(); }",
             ["new SplitHeaderContext(", "outside gate 7"]),
            # A folder that a suite assembly compiles (#334 scopes the names to those, test_issue_334_outside_names_...).
            ({"dotnet/tests/NOPE.Tests/Shims/ShimCtx.cs":
              "namespace Shims { public class ShimContext : System.Threading.SynchronizationContext { } }"}, "",
             "[Test] public void X() { _ = new ShimContext(); }",
             ["new ShimContext(", "outside gate 7"]),
            ({"Assets/Tests/Suite/UnitySmoke/H.cs": smoke_helper}, "",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(SmokeHelpers.Base()); }",
             ["SmokeHelpers", "Suite/UnitySmoke is exempt from gate 7"]),
            ({"Assets/Tests/Suite/UnitySmoke/H.cs": smoke_helper}, "using static NOPE.Tests.Suite.SmokeHelpers;\n",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(Base()); }",
             ["SmokeHelpers", "Suite/UnitySmoke is exempt from gate 7"]),
            ({"Assets/Tests/Suite/UnitySmoke/H.cs": smoke_helper}, "using SH = NOPE.Tests.Suite.SmokeHelpers;\n",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(SH.Base()); }",
             ["SmokeHelpers", "Suite/UnitySmoke is exempt from gate 7"]),
            ({"Assets/Tests/Suite/UnitySmoke/H.cs": smoke_helper}, "",
             "[Test] public void X() { var s = $\"{@SmokeHelpers.Base()}\"; }",
             ["SmokeHelpers", "Suite/UnitySmoke is exempt from gate 7"]),
        ):
            for wrap in ("{}", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n"):
                with self.subTest(body=body, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    for rel, content in extra.items():
                        self.add(rel, content, meta=rel.startswith("Assets/"))
                    self.add("Assets/Tests/Suite/A.cs", prefix + SOURCE.format(body=wrap.format(body)))
                    problems = c.check_shape(self.root)
                    for needle in needles:
                        self.assertTrue(any(needle in p for p in problems), (needle, problems))

        # Green:
        # 1. Namespace word `UnitySmoke` alone (without referencing any smoke-declared type name) is not banned.
        # 2. A root-type stub outside Suite/TestKit (such as AwaitableDouble declaring `class Awaitable` with no base)
        #    is not treated as a derived outside type.
        # 3. A complete context declared inside non-smoke Suite can still be instantiated, and non-derived outside types
        #    (e.g. a normal Regression helper type) can still be instantiated.
        # 4. Unreadable docs/ templates are skipped cleanly by collect_derived_types.
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Suite/UnitySmoke/H.cs",
                 "namespace NOPE.Tests.Suite.UnitySmoke { public sealed class SmokeOnlyType { } }")
        self.add("dotnet/src/UnityEngine.AwaitableDouble/Awaitable.cs",
                 "namespace UnityEngine { public sealed class Awaitable { } }", meta=False)
        self.add("Assets/Tests/Regression/Normal.cs",
                 "namespace NOPE.Tests.Regression { public sealed class NormalData { } }")
        self.add("docs/design/experiments/CallSites.cs", "$Using\nstatic class CallSites { $Sites }\n", meta=False)
        self.add("Assets/Tests/Suite/GoodCtx.cs",
                 "namespace NOPE.Tests.Suite { public sealed class GoodCtx : System.Threading.SynchronizationContext { "
                 "public override void Post(System.Threading.SendOrPostCallback d, object s) { } "
                 "public override void Send(System.Threading.SendOrPostCallback d, object s) { d(s); } "
                 "public override System.Threading.SynchronizationContext CreateCopy() => this; } }")
        self.add("Assets/Tests/Suite/A.cs",
                 "using NOPE.Tests.Suite.UnitySmoke;\n" + SOURCE.format(
                     body="[Test] public void X() {\n"
                          "  var UnitySmoke = 1;\n"
                          "  var a = new UnityEngine.Awaitable[0];\n"
                          "  var ctx = new GoodCtx();\n"
                          "  var n = new NOPE.Tests.Regression.NormalData();\n"
                          "  _ = (UnitySmoke, a, ctx, n);\n}"))
        self.assertEqual(c.check_shape(self.root), [])

    def test_issue_299_item3_method_groups_fail_even_in_unity_only_code(self):
        # #299 item 3: `.Wait`, `.WaitOne` and `.GetType` with no `(` following are method groups and must fail.
        red_cases = (
            ("Func<int, bool> w = task.Wait;", ".Wait"),
            ("Action a = task.Wait;", ".Wait"),
            ("Func<int, bool> w = handle.WaitOne;", ".WaitOne"),
            ("Func<TimeSpan, bool> w = handle.WaitOne;", ".WaitOne"),
            ("Func<string, Type> f = Type.GetType;", ".GetType"),
            ("Func<string, Type> f = asm.GetType;", ".GetType"),
            ("((Func<int, bool>)task.Wait)(10);", ".Wait"),
            ("Pass(handle.WaitOne);", ".WaitOne"),
            ("Func<int, bool> w = task.@Wait;", ".Wait"),
            ("Func<int, bool> w = handle.@WaitOne;", ".WaitOne"),
            ("Func<string, Type> f = Type.@GetType;", ".GetType"),
        )
        for code, needle in red_cases:
            for rel, wrap in (("Assets/Tests/Suite/A.cs", "{}"), ("Assets/Tests/TestKit/K.cs", "{}"),
                              ("Assets/Tests/Suite/A.cs", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n")):
                with self.subTest(code=code, rel=rel, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = self.shape("[Test]\npublic void X() { " + wrap.format(code) + " }", rel=rel)
                    self.assertTrue(any(needle in p and "#299" in p for p in problems), problems)

        # Green: zero-arg `.WaitOne()`, zero-arg `.GetType()`, `.GetTypes()`, and longer member names still pass.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "[Test] public void X(Mutex gate, Exception ex, object obj) {\n"
            "  gate.WaitOne();\n"
            "  gate.WaitOne( );\n"
            "  var t = ex.GetType();\n"
            "  var all = t.Assembly.GetTypes();\n"
            "  var tc = obj.GetTypeCode();\n"
            "  var w = obj.Waiting();\n"
            "  var wo = obj.WaitOneExtra();\n"
            "  _ = (t, all, tc, w, wo);\n}"
        ), [])

    def test_issue_299_item4_timed_waits_fail(self):
        # #299 item 4: SpinWait.SpinUntil, WaitHandle.SignalAndWait, Barrier.SignalAndWait, Monitor.TryEnter
        # (plus SpinLock/Lock.TryEnter, Monitor.Wait, CountdownEvent.Wait) fail in Suite, TestKit and Unity-only code.
        red_cases = (
            ("SpinWait.SpinUntil(() => true);", ".SpinUntil"),
            ("SpinWait.SpinUntil(() => false, 10);", ".SpinUntil"),
            ("SpinWait.SpinUntil(() => false, TimeSpan.FromMilliseconds(1));", ".SpinUntil"),
            ("Func<Func<bool>, int, bool> f = SpinWait.SpinUntil;", ".SpinUntil"),
            ("WaitHandle.SignalAndWait(a, b);", ".SignalAndWait"),
            ("WaitHandle.SignalAndWait(a, b, 10, false);", ".SignalAndWait"),
            ("WaitHandle.SignalAndWait(a, b, TimeSpan.FromMilliseconds(1), false);", ".SignalAndWait"),
            ("barrier.SignalAndWait();", ".SignalAndWait"),
            ("barrier.SignalAndWait(10);", ".SignalAndWait"),
            ("barrier.SignalAndWait(TimeSpan.FromMilliseconds(1));", ".SignalAndWait"),
            ("Func<int, bool> s = barrier.SignalAndWait;", ".SignalAndWait"),
            ("Monitor.TryEnter(o, 10);", ".TryEnter"),
            ("Monitor.TryEnter(o, 10, ref taken);", ".TryEnter"),
            ("Monitor.TryEnter(o, TimeSpan.FromMilliseconds(1));", ".TryEnter"),
            ("Monitor.TryEnter(o, TimeSpan.FromMilliseconds(1), ref taken);", ".TryEnter"),
            ("Func<object, int, bool> m = Monitor.TryEnter;", ".TryEnter"),
            ("spinLock.TryEnter(10, ref taken);", ".TryEnter"),
            ("myLock.TryEnter(10);", ".TryEnter"),
            ("Monitor.Wait(o, 10);", ".Wait("),
            ("countdown.Wait(10);", ".Wait("),
        )
        for code, needle in red_cases:
            for rel, wrap in (("Assets/Tests/Suite/A.cs", "{}"), ("Assets/Tests/TestKit/K.cs", "{}"),
                              ("Assets/Tests/Suite/A.cs", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n")):
                with self.subTest(code=code, rel=rel, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = self.shape("[Test]\npublic void X() { " + wrap.format(code) + " }", rel=rel)
                    self.assertTrue(any(needle in p and "#299" in p for p in problems), problems)

        # Directives, derived classes and typeof(...) for these types fail too.
        for src, needle in (
            ("using static System.Threading.SpinWait;\n" + SOURCE.format(body="[Test] public void X() { }"),
             "names SpinWait"),
            ("using static System.Threading.Monitor;\n" + SOURCE.format(body="[Test] public void X() { }"),
             "names Monitor"),
            ("using B = System.Threading.Barrier;\n" + SOURCE.format(body="[Test] public void X() { }"),
             "names Barrier"),
            (SOURCE.format(body="private sealed class MyBarrier : Barrier { }"), "`MyBarrier : Barrier`"),
            (SOURCE.format(body="private sealed class MyCountdown : CountdownEvent { }"), "`MyCountdown : CountdownEvent`"),
            (SOURCE.format(body="[Test] public void X() { _ = typeof(SpinWait); }"), "typeof(SpinWait)"),
            (SOURCE.format(body="[Test] public void X() { _ = typeof(Monitor); }"), "typeof(Monitor)"),
        ):
            with self.subTest(needle=needle):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Suite/A.cs", src)
                problems = c.check_shape(self.root)
                self.assertTrue(any(needle in p for p in problems), problems)

        # Green: Thread.MemoryBarrier() and plain lock statement still pass.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "[Test] public void X(object o) { Thread.MemoryBarrier(); lock (o) { } }"
        ), [])

    def test_issue_299_item5_one_arg_activator_allowed_only_in_allocation_catalogue(self):
        # #299 item 5: 1-arg Activator.CreateInstance(Type) is allowed only in AllocationCatalogueTests.cs.
        for code in (
            "Activator.CreateInstance(new SynchronizationContext[0].GetType().GetElementType());",
            "Activator.CreateInstance(fixture);",
            "Func<Type, object> f = Activator.CreateInstance;",
        ):
            for rel, wrap in (("Assets/Tests/Suite/A.cs", "{}"), ("Assets/Tests/TestKit/K.cs", "{}"),
                              ("Assets/Tests/Suite/A.cs", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n")):
                with self.subTest(code=code, rel=rel, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = self.shape("[Test]\npublic void X(Type fixture) { " + wrap.format(code) + " }", rel=rel)
                    self.assertTrue(any("Activator.CreateInstance" in p and "#299" in p for p in problems), problems)

        # Inside AllocationCatalogueTests.cs, 1-arg Activator.CreateInstance(Type) passes, while generic, 0-arg,
        # multi-arg, CreateInstanceFrom, method group and typeof(SynchronizationContext) still fail.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "[Test] public void X(Type fixture) { var o = Activator.CreateInstance(fixture); _ = o; }",
            rel=c.ACTIVATOR_ONE_ARG_ALLOWED_FILE,
        ), [])
        for bad, needle in (
            ("Activator.CreateInstance<int>();", "Activator.CreateInstance<int>"),
            ("Activator.CreateInstance(fixture, true);", "Activator.CreateInstance(...)"),
            ("Activator.CreateInstance();", "Activator.CreateInstance(...)"),
            ('Activator.CreateInstanceFrom("a", "b");', "Activator.CreateInstanceFrom"),
            ("Func<Type, object> f = Activator.CreateInstance;", "Activator.CreateInstance"),
            ("Activator.CreateInstance(typeof(SynchronizationContext));", "typeof(SynchronizationContext)"),
        ):
            with self.subTest(bad=bad):
                self.tearDown()
                self.setUp()
                problems = self.shape("[Test] public void X(Type fixture) { " + bad + " }",
                                      rel=c.ACTIVATOR_ONE_ARG_ALLOWED_FILE)
                self.assertTrue(any(needle in p for p in problems), (needle, problems))

    def test_issue_299_item6_partial_sync_contexts_merged_within_one_file(self):
        # #299 item 6: parts of a partial SynchronizationContext subclass in the same file (and same #if branch)
        # are merged before checking override Post/Send/CreateCopy; cross-file parts are not merged.
        ov_post = "public override void Post(SendOrPostCallback d, object s) { }"
        ov_send = "public override void Send(SendOrPostCallback d, object s) { d(s); }"
        ov_copy = "public override SynchronizationContext CreateCopy() => this;"

        # Green: complete partial contexts in one file (2 parts, reversed order, 3 parts, nested in partial outer,
        # both parts in same #if block, generic partial context).
        for src in (
            "namespace NOPE.Tests.Suite {\n"
            f"  public sealed partial class Ctx : SynchronizationContext {{ {ov_post} }}\n"
            f"  public sealed partial class Ctx {{ {ov_send} {ov_copy} }}\n"
            "}",
            "namespace NOPE.Tests.Suite {\n"
            f"  public sealed partial class Ctx {{ {ov_send} {ov_copy} }}\n"
            f"  public sealed partial class Ctx : SynchronizationContext {{ {ov_post} }}\n"
            "}",
            "namespace NOPE.Tests.Suite {\n"
            f"  public sealed partial class Ctx : SynchronizationContext {{ {ov_post} }}\n"
            f"  public sealed partial class Ctx {{ {ov_send} }}\n"
            f"  public sealed partial class Ctx {{ {ov_copy} }}\n"
            "}",
            "namespace NOPE.Tests.Suite {\n"
            f"  public sealed partial class Outer {{ public sealed partial class Ctx : SynchronizationContext {{ {ov_post} }} }}\n"
            f"  public sealed partial class Outer {{ public sealed partial class Ctx {{ {ov_send} {ov_copy} }} }}\n"
            "}",
            "namespace NOPE.Tests.Suite {\n"
            "#if NOPE_AWAITABLE\n"
            f"  public sealed partial class Ctx : SynchronizationContext {{ {ov_post} }}\n"
            f"  public sealed partial class Ctx {{ {ov_send} {ov_copy} }}\n"
            "#endif\n"
            "}",
            "namespace NOPE.Tests.Suite {\n"
            f"  public sealed partial class Ctx<T> : SynchronizationContext {{ {ov_post} }}\n"
            f"  public sealed partial class Ctx<T> {{ {ov_send} {ov_copy} }}\n"
            "}",
        ):
            with self.subTest(green=src):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Suite/A.cs", "using System.Threading;\n" + src)
                self.assertEqual(c.check_shape(self.root), [])

        # Red: incomplete merged partial, Post/base.CreateCopy in a part without base list, different namespaces/outers/
        # arities, overrides in another #if branch, and cross-file partial context.
        for files, needle in (
            ({"Assets/Tests/Suite/A.cs": "using System.Threading;\nnamespace NOPE.Tests.Suite {\n"
              f"  public sealed partial class Ctx : SynchronizationContext {{ {ov_post} }}\n"
              f"  public sealed partial class Ctx {{ {ov_send} }}\n}}"},
             "without overriding CreateCopy"),
            ({"Assets/Tests/Suite/A.cs": "using System.Threading;\nnamespace NOPE.Tests.Suite {\n"
              f"  public sealed partial class Ctx : SynchronizationContext {{ {ov_post} {ov_send} {ov_copy} }}\n"
              "  public sealed partial class Ctx { public void Go() => Post(_ => { }, null); }\n}"},
             "SynchronizationContext.Post on the base class"),
            ({"Assets/Tests/Suite/A.cs": "using System.Threading;\nnamespace NOPE.Tests.Suite {\n"
              f"  public sealed partial class Ctx : SynchronizationContext {{ {ov_post} {ov_send} {ov_copy} }}\n"
              "#if UNITY_5_3_OR_NEWER\n"
              "  public sealed partial class Ctx { public SynchronizationContext Dup() => base.CreateCopy(); }\n"
              "#endif\n}"},
             "base.CreateCopy"),
            ({"Assets/Tests/Suite/A.cs": "using System.Threading;\n"
              "namespace NOPE.Tests.Suite.A { public sealed partial class Ctx : SynchronizationContext { } }\n"
              f"namespace NOPE.Tests.Suite.B {{ public sealed partial class Ctx {{ {ov_post} {ov_send} {ov_copy} }} }}"},
             "without overriding Post, Send, CreateCopy"),
            ({"Assets/Tests/Suite/A.cs": "using System.Threading;\nnamespace NOPE.Tests.Suite {\n"
              "  public sealed class O1 { public sealed partial class Ctx : SynchronizationContext { } }\n"
              f"  public sealed class O2 {{ public sealed partial class Ctx {{ {ov_post} {ov_send} {ov_copy} }} }}\n}}"},
             "without overriding Post, Send, CreateCopy"),
            ({"Assets/Tests/Suite/A.cs": "using System.Threading;\nnamespace NOPE.Tests.Suite {\n"
              "  public sealed partial class Ctx : SynchronizationContext { }\n"
              f"  public sealed partial class Ctx<T> {{ {ov_post} {ov_send} {ov_copy} }}\n}}"},
             "without overriding Post, Send, CreateCopy"),
            ({"Assets/Tests/Suite/A.cs": "using System.Threading;\nnamespace NOPE.Tests.Suite {\n"
              f"  public sealed partial class Ctx : SynchronizationContext {{ {ov_post} }}\n"
              "#if !UNITY_5_3_OR_NEWER\n"
              f"  public sealed partial class Ctx {{ {ov_send} {ov_copy} }}\n"
              "#endif\n}"},
             "without overriding Send, CreateCopy"),
            ({"Assets/Tests/Suite/A.cs": "using System.Threading;\nnamespace NOPE.Tests.Suite {\n"
              "#if !UNITY_5_3_OR_NEWER\n"
              f"  public sealed partial class Ctx : SynchronizationContext {{ {ov_post} {ov_send} {ov_copy} }}\n"
              "#else\n"
              "  public sealed partial class Ctx : SynchronizationContext { }\n"
              "#endif\n}"},
             "without overriding Post, Send, CreateCopy"),
            ({"Assets/Tests/Suite/A.cs": "using System.Threading;\nnamespace NOPE.Tests.Suite {\n"
              f"  public sealed partial class CrossFile : SynchronizationContext {{ {ov_post} }}\n}}",
              "Assets/Tests/Suite/B.cs": "using System.Threading;\nnamespace NOPE.Tests.Suite {\n"
              f"  public sealed partial class CrossFile {{ {ov_send} {ov_copy} }}\n}}"},
             "without overriding Send, CreateCopy"),
        ):
            with self.subTest(needle=needle, files=files):
                self.tearDown()
                self.setUp()
                for rel, content in files.items():
                    self.add(rel, content)
                problems = c.check_shape(self.root)
                self.assertTrue(any(needle in p for p in problems), (needle, problems))

    def test_issue_299_review_names_waits_and_conditional_overrides(self):
        # Review of #331: probes that passed both halves at 844f11f.
        reg = ("namespace NOPE.Tests.Regression { "
               "public class RegContext : System.Threading.SynchronizationContext { "
               "public static readonly RegContext Instance = new RegContext(); } "
               "public class RegTask : System.Threading.Tasks.Task { public RegTask() : base(() => { }) { } } }")
        smoke_ext = ("namespace NOPE.Tests.Suite.UnitySmoke { public static class SmokeExt { "
                     "public static System.Threading.SynchronizationContext BaseContext(this object o) => "
                     "new System.Threading.SynchronizationContext(); "
                     "public static T Hop<T>(this T value, int ms) { return value; } } }")
        smoke_ext_suite_ns = ("namespace NOPE.Tests.Suite { public static class SmokeExt2 { "
                              "public static System.Threading.SynchronizationContext Base2(this object o) => "
                              "new System.Threading.SynchronizationContext(); } }")
        smoke_attr = ("using System; using NUnit.Framework; using NUnit.Framework.Interfaces;\n"
                      "namespace NOPE.Tests.Suite { public sealed class HopAttribute : Attribute, ITestAction { "
                      "public ActionTargets Targets => ActionTargets.Test; "
                      "public void BeforeTest(ITest t) => System.Threading.SynchronizationContext.SetSynchronizationContext("
                      "new System.Threading.SynchronizationContext()); public void AfterTest(ITest t) { } } }")
        for extra, prefix, body, needles in (
            # An outside-declared subclass is reached without `new`: a static member, a static call, a declaration.
            ({"Assets/Tests/Regression/R.cs": reg}, "",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(RegContext.Instance); }",
             ["RegContext:", "outside gate 7"]),
            ({"Assets/Tests/Regression/R.cs": reg}, "",
             "[Test] public void X() { RegTask.Run(() => { }); }",
             ["RegTask:", "outside gate 7"]),
            ({"Assets/Tests/Regression/R.cs": reg}, "",
             "[Test] public void X() { RegContext c = null; _ = c; }",
             ["RegContext:", "outside gate 7"]),
            ({"Assets/Tests/Regression/R.cs": reg}, "using RT = NOPE.Tests.Regression.RegTask;\n",
             "[Test] public void X() { RT.Run(() => { }); }",
             ["RegTask:", "outside gate 7"]),
            # A smoke extension method names no smoke type, in the UnitySmoke namespace or another one.
            ({"Assets/Tests/Suite/UnitySmoke/E.cs": smoke_ext}, "using NOPE.Tests.Suite.UnitySmoke;\n",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(this.BaseContext()); }",
             ["BaseContext:", "Suite/UnitySmoke is exempt from gate 7"]),
            ({"Assets/Tests/Suite/UnitySmoke/E.cs": smoke_ext}, "using NOPE.Tests.Suite.UnitySmoke;\n",
             "[Test] public void X() { _ = 1.Hop(10); }",
             ["Hop:", "Suite/UnitySmoke is exempt from gate 7"]),
            ({"Assets/Tests/Suite/UnitySmoke/E.cs": smoke_ext_suite_ns}, "",
             "[Test] public void X() { SynchronizationContext.SetSynchronizationContext(this.Base2()); }",
             ["Base2:", "Suite/UnitySmoke is exempt from gate 7"]),
            # A smoke attribute applied by its short name.
            ({"Assets/Tests/Suite/UnitySmoke/H.cs": smoke_attr}, "",
             "[Test, Hop] public void X() { }",
             ["Hop:", "Suite/UnitySmoke is exempt from gate 7"]),
        ):
            for wrap in ("{}", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n"):
                with self.subTest(body=body, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    for rel, content in extra.items():
                        self.add(rel, content)
                    self.add("Assets/Tests/Suite/A.cs", prefix + SOURCE.format(body=wrap.format(body)))
                    problems = c.check_shape(self.root)
                    for needle in needles:
                        self.assertTrue(any(needle in p for p in problems), (needle, problems))

        # `new X(...)` of an outside subclass is reported once, by the creation rule.
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Regression/R.cs", reg)
        self.add("Assets/Tests/Suite/A.cs", SOURCE.format(body="[Test] public void X() { _ = new RegTask(); }"))
        self.assertEqual(len(c.check_shape(self.root)), 1)

        # Green: a smoke method that is no extension method, and a smoke name that ends in Attribute only by
        # coincidence of another name, leave the same words in non-smoke code alone.
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Suite/UnitySmoke/H.cs",
                 "namespace NOPE.Tests.Suite.UnitySmoke { public static class SmokeOnly { "
                 "public static int Helper(int x) => x; public static int Twice(int x, int y) => x + y; } }")
        self.add("Assets/Tests/Suite/A.cs", SOURCE.format(
            body="private static int Helper(int x) => x;\n"
                 "[Test] public void X() { var Twice = Helper(1); _ = Twice; }"))
        self.assertEqual(c.check_shape(self.root), [])

        # The timed waits of ReaderWriterLockSlim and ReaderWriterLock, in Unity-only code too.
        for code, needle in (
            ("rw.TryEnterWriteLock(10);", ".TryEnterWriteLock"),
            ("rw.TryEnterReadLock(TimeSpan.FromMilliseconds(1));", ".TryEnterReadLock"),
            ("rw.TryEnterUpgradeableReadLock(10);", ".TryEnterUpgradeableReadLock"),
            ("Func<int, bool> f = rw.TryEnterWriteLock;", ".TryEnterWriteLock"),
            ("old.AcquireReaderLock(10);", ".AcquireReaderLock"),
            ("old.AcquireWriterLock(TimeSpan.FromMilliseconds(1));", ".AcquireWriterLock"),
            ("old.UpgradeToWriterLock(10);", ".UpgradeToWriterLock"),
        ):
            for wrap in ("{}", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n"):
                with self.subTest(code=code, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    problems = self.shape("[Test]\npublic void X(ReaderWriterLockSlim rw, ReaderWriterLock old) { "
                                          + wrap.format(code) + " }")
                    self.assertTrue(any(needle in p and "#299" in p for p in problems), problems)
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape("[Test]\npublic void X(ReaderWriterLockSlim rw) { rw.EnterReadLock(); "
                                    "rw.ExitReadLock(); }"), [])

        # The unsealed waits of the BCL are banned bases: an unqualified Wait(10) or WaitOne(10) has no `.`.
        for base in ("ManualResetEventSlim", "SemaphoreSlim", "EventWaitHandle", "ReaderWriterLockSlim"):
            with self.subTest(base=base):
                self.tearDown()
                self.setUp()
                problems = self.shape("private sealed class W : " + base + " { }")
                self.assertTrue(any("`W : {}`".format(base) in p for p in problems), problems)

        # An override inside an #if of the type body may never be compiled: it does not count.
        ov = ("public override void Post(SendOrPostCallback d, object s) { } "
              "public override void Send(SendOrPostCallback d, object s) { d(s); } "
              "public override SynchronizationContext CreateCopy() => this;")
        for src, needle in (
            ("namespace NOPE.Tests.Suite {\n  public sealed class Ctx : SynchronizationContext {\n"
             "#if NOPE_NEVER_DEFINED\n    " + ov + "\n#endif\n  }\n}",
             "without overriding Post, Send, CreateCopy"),
            ("namespace NOPE.Tests.Suite {\n  public sealed class Ctx : SynchronizationContext {\n    "
             "public override void Post(SendOrPostCallback d, object s) { }\n"
             "#if UNITY_5_3_OR_NEWER\n    public override void Send(SendOrPostCallback d, object s) { d(s); }\n"
             "#else\n    public override void Send(SendOrPostCallback d, object s) { d(s); }\n#endif\n"
             "    public override SynchronizationContext CreateCopy() => this;\n  }\n}",
             "without overriding Send"),
            ("namespace NOPE.Tests.Suite {\n  public sealed partial class Ctx : SynchronizationContext { }\n"
             "  public sealed partial class Ctx {\n#if NOPE_NEVER_DEFINED\n    " + ov + "\n#endif\n  }\n}",
             "without overriding Post, Send, CreateCopy"),
        ):
            with self.subTest(src=src):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Suite/A.cs", "using System.Threading;\n" + src)
                problems = c.check_shape(self.root)
                self.assertTrue(any(needle in p for p in problems), (needle, problems))
        # Green: a context whose declaration and overrides share an #if, as QueueContext does in the adapter tests.
        for src in (
            "#if !UNITY_5_3_OR_NEWER\nnamespace NOPE.Tests.Suite {\n  public sealed class Ctx : SynchronizationContext "
            "{ " + ov + " }\n}\n#endif",
            "namespace NOPE.Tests.Suite {\n#if NOPE_AWAITABLE\n  public sealed partial class Ctx : SynchronizationContext "
            "{ }\n  public sealed partial class Ctx { " + ov + " }\n#endif\n}",
        ):
            with self.subTest(green=src):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Suite/A.cs", "using System.Threading;\n" + src)
                self.assertEqual(c.check_shape(self.root), [])

    def test_issue_299_delta_implicit_smoke_extensions_and_split_headers(self):
        # Delta check of #331:
        # 1. Compiler-lowered extension methods declared in Suite/UnitySmoke (invoked by C# syntax without naming
        #    the method, e.g. `from x in 0 orderby x descending select x`, `var (a, b) = 0;`, `foreach`) fail directly.
        for method_sig, name in (
            ("public static System.Threading.SynchronizationContext OrderByDescending(this int _, System.Func<int, int> k) => new System.Threading.SynchronizationContext();",
             "OrderByDescending"),
            ("public static int GroupBy(this int _, System.Func<int, int> k) => 0;", "GroupBy"),
            ("public static void Deconstruct(this int _, out int a, out int b) { a = 0; b = 0; }", "Deconstruct"),
            ("public static int GetEnumerator(this int _) => 0;", "GetEnumerator"),
            ("public static int GetAsyncEnumerator(this int _) => 0;", "GetAsyncEnumerator"),
            ("public static int GetAwaiter(this int _) => 0;", "GetAwaiter"),
            ("public static void Add(this System.Collections.Generic.List<int> xs, string _) { }", "Add"),
        ):
            for ns in ("NOPE.Tests.Suite.UnitySmoke", "NOPE.Tests.Suite"):
                with self.subTest(name=name, ns=ns):
                    self.tearDown()
                    self.setUp()
                    self.add("Assets/Tests/Suite/UnitySmoke/Ext.cs",
                             "namespace " + ns + " { public static class SmokeImplicitExt { " + method_sig + " } }")
                    self.add("Assets/Tests/Suite/A.cs",
                             "using NOPE.Tests.Suite.UnitySmoke;\n" + SOURCE.format(
                                 body="[Test] public void X() { var _ = 0; }"))
                    problems = c.check_shape(self.root)
                    self.assertTrue(any("extension method `{}` in Suite/UnitySmoke".format(name) in p for p in problems),
                                    problems)

        # Green: a regular (non-extension) smoke method of the same name, and a non-smoke extension method.
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Suite/UnitySmoke/NonExt.cs",
                 "namespace NOPE.Tests.Suite.UnitySmoke { public static class SmokeRegular { "
                 "public static int OrderByDescending(int x) => x; public static void Deconstruct(int x) { } } }")
        self.add("Assets/Tests/Suite/A.cs",
                 "namespace NOPE.Tests.Suite {\n"
                 "  internal static class SuiteExt {\n"
                 "    public static void Deconstruct(this int x, out int a, out int b) { a = x; b = x; }\n"
                 "  }\n"
                 "  public sealed class A { [NUnit.Framework.Test] public void X() { var (a, b) = 1; _ = a + b; } }\n}\n")
        self.assertEqual(c.check_shape(self.root), [])

        # 2. #if splitting an override header (`override` vs `new`), parameter list, type header or enclosing partial
        #    type header fails closed (cannot satisfy SynchronizationContext overrides or hide base.CreateCopy()).
        ov = ("public override void Post(SendOrPostCallback d, object s) { }\n"
              "public override void Send(SendOrPostCallback d, object s) { d(s); }\n"
              "public override SynchronizationContext CreateCopy() => null;\n")
        for src, needle in (
            # #if splitting override vs new in method header (member.name_token is outside the #if).
            ("namespace NOPE.Tests.Suite {\n  public sealed class SplitOvCtx : SynchronizationContext {\n"
             "#if NOPE_NEVER_DEFINED\n    public override void\n#else\n    public new void\n#endif\n"
             "    Post(SendOrPostCallback d, object s) { }\n"
             "#if NOPE_NEVER_DEFINED\n    public override void\n#else\n    public new void\n#endif\n"
             "    Send(SendOrPostCallback d, object s) { d(s); }\n"
             "#if NOPE_NEVER_DEFINED\n    public override SynchronizationContext\n#else\n    public new SynchronizationContext\n#endif\n"
             "    CreateCopy() => this;\n  }\n}",
             "without overriding Post, Send, CreateCopy"),
            # #if splitting a partial class name (overrides land on Fake while Ctx inherits base Post).
            ("namespace NOPE.Tests.Suite {\n  public class FakeBase {\n"
             "    public virtual void Post(SendOrPostCallback d, object s) { }\n"
             "    public virtual void Send(SendOrPostCallback d, object s) { d(s); }\n"
             "    public virtual SynchronizationContext CreateCopy() => null;\n  }\n"
             "  public sealed partial class Ctx : SynchronizationContext { }\n"
             "  public sealed partial class Fake : FakeBase { }\n"
             "  public sealed partial class\n#if NOPE_NEVER_DEFINED\n    Ctx\n#else\n    Fake\n#endif\n  {\n"
             + ov + "  }\n}",
             "without overriding Post, Send, CreateCopy"),
            # #if splitting a partial class name in reverse (first token Fake hides base.CreateCopy() on Ctx).
            ("namespace NOPE.Tests.Suite {\n"
             "  public sealed partial class Ctx : SynchronizationContext {\n" + ov + "  }\n"
             "  public sealed partial class Fake { }\n"
             "  public sealed partial class\n#if NOPE_NEVER_DEFINED\n    Fake\n#else\n    Ctx\n#endif\n  {\n"
             "    public SynchronizationContext Leak() => base.CreateCopy();\n  }\n}",
             "splits the header of"),
            # #if splitting an enclosing partial class header.
            ("namespace NOPE.Tests.Suite {\n  public sealed partial class Outer {\n"
             "    public sealed partial class Ctx : SynchronizationContext { }\n  }\n"
             "  public sealed partial class\n#if NOPE_NEVER_DEFINED\n    Outer\n#else\n    OtherOuter\n#endif\n  {\n"
             "    public sealed partial class Ctx {\n" + ov + "    }\n  }\n}",
             "without overriding Post, Send, CreateCopy"),
        ):
            with self.subTest(split_src=src):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Suite/A.cs", "using System.Threading;\n" + src)
                problems = c.check_shape(self.root)
                self.assertTrue(any(needle in p for p in problems), (needle, problems))

        # Green: honest nested partial context in the same #if branch.
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Suite/A.cs",
                 "using System.Threading;\nnamespace NOPE.Tests.Suite {\n#if NOPE_AWAITABLE\n"
                 "  public sealed partial class Outer { public sealed partial class Ctx : SynchronizationContext { } }\n"
                 "  public sealed partial class Outer { public sealed partial class Ctx { " + ov + " } }\n#endif\n}")
        self.assertEqual(c.check_shape(self.root), [])

    def test_if_split_member_access_new_and_typeof_fail(self):
        # #181 (comment 7567335525): an #if splitting a member access, `new` or `typeof` can hide a banned API in Unity-only code.
        for body, needle in (
            ("[Test]\npublic void X() {\n  var t = Task\n#if !UNITY_5_3_OR_NEWER\n  .FromResult(1)\n#else\n  .Run(() => 1)\n#endif\n  ;\n}",
             "splits `.`"),
            ("[Test]\npublic void X() {\n  var t = Task.\n#if !UNITY_5_3_OR_NEWER\n  FromResult(1)\n#else\n  Run(() => 1)\n#endif\n  ;\n}",
             "splits `.`"),
            ("[Test]\npublic void X() {\n  var t = Task<int>\n#if !UNITY_5_3_OR_NEWER\n  .FromResult(1)\n#else\n  .Run(() => 1)\n#endif\n  ;\n}",
             "splits `.`"),
            ("[Test]\npublic void X() {\n  var t = source\n#if !UNITY_5_3_OR_NEWER\n  ?.ToString()\n#else\n  ?.ContinueWith(_ => { })\n#endif\n  ;\n}",
             "splits `?.`"),
            ("[Test]\npublic void X() {\n  var t = global\n#if !UNITY_5_3_OR_NEWER\n  ::System.Math.Abs(1)\n#else\n  ::System.Threading.Tasks.Task.Run(() => 1)\n#endif\n  ;\n}",
             "splits `::`"),
            ("[Test]\npublic void X() {\n  var x = new\n#if !UNITY_5_3_OR_NEWER\n  object()\n#else\n  Thread(Run)\n#endif\n  ;\n}",
             "splits `new`"),
            ("[Test]\npublic void X() {\n  var ty = typeof(\n#if !UNITY_5_3_OR_NEWER\n  int\n#else\n  Thread\n#endif\n  );\n}",
             "inside `typeof(...)`"),
        ):
            with self.subTest(body=body):
                self.tearDown()
                self.setUp()
                problems = self.shape(body)
                self.assertTrue(any(needle in p and "(#181)" in p for p in problems), problems)
        # Whole statements inside #if branches pass.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "[Test]\npublic void X() {\n#if !UNITY_5_3_OR_NEWER\n  var t = Task.FromResult(1);\n#else\n"
            "  var t = Task.FromResult(2);\n#endif\n}"
        ), [])

    def test_deriving_from_a_banned_type_fails(self):
        # #181 (comment 7567335525): deriving from a banned type lets Unity-only code call static/instance members through the derived name.
        for body, expected in (
            ("private sealed class Hop : Task { }", "`Hop : Task`"),
            ("private sealed class Hop : System.Threading.Tasks.Task<int> { }", "`Hop : Task`"),
            ("private sealed class Sched : TaskScheduler { }", "`Sched : TaskScheduler`"),
            ("private sealed class Clock : UnityEngine.Time { }", "`Clock : Time`"),
            ("private sealed class MyAssert : NUnit.Framework.Assert { }", "`MyAssert : Assert`"),
            ("private sealed class MyCts : CancellationTokenSource { }", "`MyCts : CancellationTokenSource`"),
            ("private sealed class Split :\n#if !UNITY_5_3_OR_NEWER\n  object\n#else\n  Task\n#endif\n{ }", "`Split : Task`"),
        ):
            with self.subTest(body=body):
                self.tearDown()
                self.setUp()
                problems = self.shape(body)
                self.assertTrue(any(expected in p and "deriving from a banned type" in p for p in problems), problems)
        # Generic type constraints and type arguments in base interfaces are not deriving from Task.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape("private sealed class Holder<T> where T : Task { }\n"
                                    "private interface ITaskList : IList<Task> { }"), [])

    WRAPS = (("Assets/Tests/Suite/A.cs", "{}"), ("Assets/Tests/TestKit/K.cs", "{}"),
             ("Assets/Tests/Suite/A.cs", "\n#if UNITY_5_3_OR_NEWER\n{}\n#endif\n"))

    def assert_red(self, cases, why):
        """Each (prefix, members, statements, needle): with the statements in a test of A.cs (or the kit, or Unity-only
        code), a problem holds the needle and why."""
        for prefix, members, statements, needle in cases:
            for rel, wrap in self.WRAPS:
                with self.subTest(statements=statements, members=members, rel=rel, wrap=wrap):
                    self.tearDown()
                    self.setUp()
                    self.add(rel, prefix + SOURCE.format(
                        body=members + "\n[Test] public void X(Type fixture, LazyThreadSafetyMode mode) { "
                        + wrap.format(statements) + " }"))
                    problems = c.check_shape(self.root)
                    self.assertTrue(any(needle in p and why in p for p in problems), (needle, problems))

    def test_issue_334_o1_lazy_and_lazy_initializer_without_a_factory_fail(self):
        # O1 of #334: new Lazy<T>(), (bool), (LazyThreadSafetyMode), Lazy<T, TMetadata> without a factory and
        # LazyInitializer.EnsureInitialized(ref T) / (ref T, ref bool, ref object) build T through
        # Activator.CreateInstance<T>(): `new Lazy<SynchronizationContext>().Value` is a base context. Every case passed
        # both halves before #334.
        ensure = "private delegate SynchronizationContext Ensure(ref SynchronizationContext c);"
        self.assert_red((
            ("", "", "_ = new Lazy<SynchronizationContext>().Value;", "new Lazy<SynchronizationContext>("),
            ("", "", "_ = new Lazy<SynchronizationContext>(true).Value;", "new Lazy<SynchronizationContext>("),
            ("", "", "_ = new System.Lazy<SynchronizationContext>(LazyThreadSafetyMode.PublicationOnly).Value;",
             "new System.Lazy<SynchronizationContext>("),
            ("", "", "_ = new Lazy<SynchronizationContext>(mode).Value;", "new Lazy<SynchronizationContext>("),
            ("", "", "_ = new Lazy<SynchronizationContext>(isThreadSafe: false).Value;", "new Lazy<SynchronizationContext>("),
            ("", "", "_ = new Lazy<SynchronizationContext> { }.Value;", "new Lazy<SynchronizationContext>{"),
            ("", "", "_ = new global::System.@Lazy<SynchronizationContext, int>(0).Value;", "new global::System.Lazy<"),
            ("", "", "_ = new Lazy<SynchronizationContext, int>(0, true).Value;", "new Lazy<SynchronizationContext,int>("),
            # Two type arguments always fail: `(TMetadata, bool)` reads like `(Func<T>, TMetadata)` with a lambda metadata.
            ("", "", "_ = new Lazy<SynchronizationContext, Func<int>>(() => 1, true).Value;", "new Lazy<"),
            ("", "", "var s = $\"{new Lazy<SynchronizationContext>().Value}\";", "new Lazy<SynchronizationContext>("),
            # A name passes only as a method of the innermost type, with no other X in the file but before '(' or '<'.
            ("", "private static bool Flag = true;", "_ = new Lazy<SynchronizationContext>(Flag).Value;",
             "new Lazy<SynchronizationContext>("),
            ("", "private static bool Flag => true;", "_ = new Lazy<SynchronizationContext>(Flag).Value;",
             "new Lazy<SynchronizationContext>("),
            ("", "private static SynchronizationContext Make() => null;",
             "bool Make = true; _ = new Lazy<SynchronizationContext>(Make).Value;", "new Lazy<SynchronizationContext>("),
            ("", "private static SynchronizationContext Make() => null;",
             "Func<bool, bool> f = Make => new Lazy<SynchronizationContext>(Make).IsValueCreated;", "new Lazy<"),
            ("", "private static class Inner { public static SynchronizationContext Make() => null; }",
             "_ = new Lazy<SynchronizationContext>(Make).Value;", "new Lazy<SynchronizationContext>("),
            ("", "", "_ = new Lazy<SynchronizationContext>((Func<SynchronizationContext>)(() => null)).Value;", "new Lazy<"),
            # Named-argument labels other than `valueFactory:` and modifiers before a lone ident fail closed.
            ("", "private static SynchronizationContext Make() => null;",
             "_ = new Lazy<SynchronizationContext>(isThreadSafe: Make).Value;", "new Lazy<SynchronizationContext>("),
            ("", "private static SynchronizationContext Make() => null;",
             "_ = new Lazy<SynchronizationContext>(static Make).Value;", "new Lazy<SynchronizationContext>("),
            # Conditional directives splitting a Lazy or EnsureInitialized call fail closed (otherwise a Unity branch
            # can drop the factory or switch it to `true` while .NET compiles the allowed overload).
            ("", "", "_ = new Lazy<SynchronizationContext>(\n#if !UNITY_5_3_OR_NEWER\n() => null\n#else\ntrue\n#endif\n).Value;",
             "new Lazy<SynchronizationContext>("),
            ("", "", "_ = new Lazy<SynchronizationContext>(\n#if !UNITY_5_3_OR_NEWER\n() => null\n#endif\n).Value;",
             "new Lazy<SynchronizationContext>("),
            ("", "", "_ = new Lazy<SynchronizationContext>\n#if !UNITY_5_3_OR_NEWER\n(() => null).Value;\n#else\n().Value;\n#endif\n",
             "new Lazy<SynchronizationContext>("),
            ("", "", "_ = new Lazy\n#if !UNITY_5_3_OR_NEWER\n<SynchronizationContext>(() => null).Value;\n#else\n<SynchronizationContext>().Value;\n#endif\n",
             "new Lazy<SynchronizationContext>("),
            ("", "", "SynchronizationContext ctx = null; LazyInitializer.EnsureInitialized(ref ctx\n"
                     "#if !UNITY_5_3_OR_NEWER\n, () => null\n#endif\n);", "EnsureInitialized("),
            ("", "", "SynchronizationContext ctx = null; bool done = false; object gate = null; "
                     "LazyInitializer.EnsureInitialized(ref ctx,\n#if UNITY_5_3_OR_NEWER\nref done, ref gate\n"
                     "#else\nref gate, () => null\n#endif\n);", "EnsureInitialized("),
            ("", "", "SynchronizationContext ctx = null; LazyInitializer.EnsureInitialized\n"
                     "#if !UNITY_5_3_OR_NEWER\n(ref ctx, () => null);\n#else\n(ref ctx);\n#endif\n", "EnsureInitialized("),
            ("", "", "SynchronizationContext ctx = null; LazyInitializer.EnsureInitialized<\n"
                     "#if !UNITY_5_3_OR_NEWER\nSynchronizationContext>(ref ctx, () => null);\n"
                     "#else\nSynchronizationContext>(ref ctx);\n#endif\n", "EnsureInitialized<"),
            ("", "", "SynchronizationContext ctx = null; LazyInitializer.EnsureInitialized(ref ctx);", "EnsureInitialized("),
            ("", "", "SynchronizationContext ctx = null; System.Threading.LazyInitializer.EnsureInitialized"
                     "<SynchronizationContext>(ref ctx);", "EnsureInitialized<SynchronizationContext>("),
            ("", "", "SynchronizationContext ctx = null; bool done = false; object gate = null; "
                     "LazyInitializer.EnsureInitialized(ref ctx, ref done, ref gate);", "EnsureInitialized("),
            ("", ensure, "Ensure f = LazyInitializer.EnsureInitialized;", "EnsureInitialized"),
            ("", "", "var n = nameof(LazyInitializer.EnsureInitialized);", "EnsureInitialized"),
        ), c.LAZY_CREATE)
        # An alias hides Lazy from the rule, so the directive fails; a subclass calls base() (#334).
        self.assert_red((
            ("using L = System.Lazy<System.Threading.SynchronizationContext>;\n", "", "_ = new L().Value;", "names Lazy"),
        ), "using static or alias directive")
        self.assert_red((
            ("", "private sealed class MyLazy : Lazy<SynchronizationContext> { }", "_ = new MyLazy().Value;",
             "`MyLazy : Lazy`"),
        ), "deriving from a banned type")
        for statements, needle in (("_ = new RegLazy().Value;", "new RegLazy("), ("_ = RegLazy.Shared.Value;", "RegLazy")):
            with self.subTest(statements=statements):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Regression/R.cs", "namespace NOPE.Tests.Regression { public class RegLazy : "
                         "System.Lazy<System.Threading.SynchronizationContext> { public static readonly RegLazy Shared = "
                         "new RegLazy(); } }")
                problems = self.shape("[Test] public void X() { " + statements + " }")
                self.assertTrue(any(needle in p and c.OUTSIDE_DERIVED_REF in p for p in problems), problems)

        # A method group counts only when declared in a conditional branch covering the call and not via explicit
        # interface implementation (otherwise a base/using-static/other-partial-part bool field wins in C#).
        for desc, extra_files, src in (
            ("#if-guarded method in enclosing type",
             {"Assets/Tests/Suite/FlagBase.cs": "namespace NOPE.Tests.Suite { public class FlagBase { protected const bool Make = true; } }"},
             "using System; using System.Threading; using NUnit.Framework;\n"
             "namespace NOPE.Tests.Suite {\n"
             "  public class P : FlagBase {\n"
             "#if !UNITY_5_3_OR_NEWER\n    private static SynchronizationContext Make() => null;\n#endif\n"
             "    [Test] public void X() { _ = new Lazy<SynchronizationContext>(Make).Value; }\n"
             "  }\n}"),
            ("#if-guarded method in sibling branch",
             {"Assets/Tests/Suite/FlagBase.cs": "namespace NOPE.Tests.Suite { public class FlagBase { protected const bool Make = true; } }"},
             "using System; using System.Threading; using NUnit.Framework;\n"
             "namespace NOPE.Tests.Suite {\n"
             "  public class P : FlagBase {\n"
             "#if !UNITY_5_3_OR_NEWER\n    private static SynchronizationContext Make() => null;\n"
             "#else\n    [Test] public void X() { _ = new Lazy<SynchronizationContext>(Make).Value; }\n#endif\n"
             "  }\n}"),
            ("explicit interface implementation with base bool field",
             {"Assets/Tests/Suite/FlagBase.cs": "namespace NOPE.Tests.Suite { public interface IFlag { void Make(); } "
                                                "public class FlagBase { protected const bool Make = true; } }"},
             "using System; using System.Threading; using NUnit.Framework;\n"
             "namespace NOPE.Tests.Suite {\n"
             "  public class P : FlagBase, IFlag {\n"
             "    void IFlag.Make() { }\n"
             "    [Test] public void X() {\n#if UNITY_5_3_OR_NEWER\n      _ = new Lazy<SynchronizationContext>(Make).Value;\n#endif\n    }\n"
             "  }\n}"),
            ("explicit interface implementation with partial-part bool field",
             {"Assets/Tests/Suite/P.Part.cs": "namespace NOPE.Tests.Suite { public interface IFlag { void Make(); } "
                                              "public partial class P { private const bool Make = true; } }"},
             "using System; using System.Threading; using NUnit.Framework;\n"
             "namespace NOPE.Tests.Suite {\n"
             "  public partial class P : IFlag {\n"
             "    void IFlag.Make() { }\n"
             "    [Test] public void X() {\n#if UNITY_5_3_OR_NEWER\n      _ = new Lazy<SynchronizationContext>(Make).Value;\n#endif\n    }\n"
             "  }\n}"),
        ):
            with self.subTest(desc=desc):
                self.tearDown()
                self.setUp()
                for rel, body in extra_files.items():
                    self.add(rel, body)
                self.add("Assets/Tests/Suite/A.cs", src)
                problems = c.check_shape(self.root)
                self.assertTrue(any("new Lazy<SynchronizationContext>(" in p and c.LAZY_CREATE in p for p in problems), problems)

        # Green: the overloads that take a factory, as a lambda, an anonymous method or a method of the type (the form
        # of AllocationCatalogueTests), the name Lazy that is no creation, and EnsureInitialized with a factory last.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "private static readonly Lazy<List<int>> Cases = new Lazy<List<int>>(Collect);\n"
            "private static List<int> Collect() => Kit.Collect(Collect<int>);\n"
            "private static List<int> Collect<TItem>() => null;\n"
            "#if NOPE_UNITASK\n"
            "private static List<int> BranchCollect() => null;\n"
            "[Test] public void SameBranch() {\n"
            "  _ = new Lazy<List<int>>(BranchCollect).Value;\n"
            "#if UNITY_5_3_OR_NEWER\n"
            "  _ = new Lazy<List<int>>(BranchCollect).Value;\n"
            "  _ = new Lazy<List<int>>(Collect).Value;\n"
            "  _ = new Lazy<int>(() => 1).Value;\n"
            "#endif\n"
            "}\n"
            "#endif\n"
            "private static class Names { public const string Lazy = \"the second input is not awaited\"; }\n"
            "[Test] public void X() {\n"
            "  _ = new Lazy<int>(() => 1).Value;\n"
            "  _ = new Lazy<int>(() => 1, true).Value;\n"
            "  _ = new System.Lazy<int>(static () => 1, LazyThreadSafetyMode.ExecutionAndPublication).Value;\n"
            "  _ = new Lazy<int>(delegate { return 1; }).Value;\n"
            "  _ = new Lazy<int>(valueFactory: () => 1, isThreadSafe: false).Value;\n"
            "  _ = new Lazy<Func<int, int>>(x => x).Value;\n"
            "  _ = new Lazy<List<int>>(Collect, LazyThreadSafetyMode.None).Value;\n"
            "  Lazy<int>[] none = new Lazy<int>[0];\n"
            "  List<int> list = null; object gate = null; bool done = false;\n"
            "  LazyInitializer.EnsureInitialized(ref list, () => new List<int>());\n"
            "  LazyInitializer.EnsureInitialized<List<int>>(ref list, ref gate, Collect);\n"
            "  LazyInitializer.EnsureInitialized(ref list, ref done, ref gate, delegate { return null; });\n"
            "  _ = (Cases.Value, Names.Lazy, none, list, done);\n"
            "}"), [])

    def test_issue_334_o2_uninitialized_objects_fail(self):
        # O2 of #334: GetUninitializedObject builds an object without its constructor (a base SynchronizationContext).
        # No suite or kit source uses it, so both halves ban it rather than list it as an accepted limit.
        self.assert_red((
            ("", "", "_ = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(object));",
             "GetUninitializedObject"),
            ("", "", "_ = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(fixture);",
             "GetUninitializedObject"),
            ("", "", "_ = FormatterServices.GetSafeUninitializedObject(fixture);", "GetSafeUninitializedObject"),
            ("", "", "Func<Type, object> f = RuntimeHelpers.@GetUninitializedObject;", "GetUninitializedObject"),
            ("using static System.Runtime.CompilerServices.RuntimeHelpers;\n", "", "_ = GetUninitializedObject(fixture);",
             "GetUninitializedObject"),
        ), c.UNINITIALIZED_OBJECT)
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape("// GetUninitializedObject\n[Test] public void X() { var s = \"GetUninitializedObject\"; }"),
                         [])

    def test_issue_334_o3_blocking_collection_fails_by_name(self):
        # O3 of #334: Take and Add of a BlockingCollection<T> block, TryTake(out x, 10) waits. The text half cannot tell
        # `queue.Add(x)` from `list.Add(x)`, so the name fails wherever it is; RS0030 bans the blocking and timed members.
        self.assert_red((
            ("", "", "var q = new BlockingCollection<int>(1); q.Add(1); q.Add(2);", "BlockingCollection"),
            ("", "private static void Drain(System.Collections.Concurrent.BlockingCollection<int> q) { "
                 "q.TryTake(out var x, 10); }", "", "BlockingCollection"),
            ("", "", "int[] none = null; BlockingCollection<int>.TakeFromAny(null, out var x);", "BlockingCollection"),
            ("using Q = System.Collections.Concurrent.BlockingCollection<int>;\n", "", "new Q().Take();",
             "BlockingCollection"),
            ("", "private sealed class Q : BlockingCollection<int> { public int Next() => Take(); }", "",
             "BlockingCollection"),
        ), c.BLOCKING_COLLECTION)
        self.assert_red((
            ("", "private sealed class Q : BlockingCollection<int> { public int Next() => Take(); }", "", "`Q : BlockingCollection`"),
        ), "deriving from a banned type")
        for statements, needle in (("new RegQueue().Take();", "new RegQueue("),
                                   ("RegQueue.TakeFromAny(null, out var x);", "RegQueue")):
            with self.subTest(statements=statements):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Regression/R.cs", "namespace NOPE.Tests.Regression { public class RegQueue : "
                         "System.Collections.Concurrent.BlockingCollection<int> { public RegQueue() : base(1) { } } }")
                problems = self.shape("[Test] public void X() { " + statements + " }")
                self.assertTrue(any(needle in p and c.OUTSIDE_DERIVED_REF in p for p in problems), problems)
        # Green: the members of other collections that share the names.
        self.tearDown()
        self.setUp()
        self.assertEqual(self.shape(
            "[Test] public void X() {\n"
            "  var list = new List<int>(); list.Add(1); _ = list.Take(1);\n"
            "  var d = new Dictionary<int, int>(); d.TryAdd(1, 2); d.Add(2, 3);\n"
            "  var cq = new ConcurrentQueue<int>(); cq.Enqueue(1); cq.TryDequeue(out var y); _ = y;\n"
            "}"), [])

    CONTEXTS = ("namespace Elsewhere {\n"
                "  internal sealed class MainThreadContext : System.Threading.SynchronizationContext { }\n"
                "  public class FrameContext : System.Threading.SynchronizationContext { }\n"
                "  public class ElsewhereTask : System.Threading.Tasks.Task { public ElsewhereTask() : base(() => { }) { } }\n"
                "}\n")
    OWN_CONTEXTS = ("namespace NOPE.Tests.Suite {\n" + "".join(
        "  public sealed class {} : System.Threading.SynchronizationContext {{\n"
        "    public override void Post(System.Threading.SendOrPostCallback d, object s) {{ }}\n"
        "    public override void Send(System.Threading.SendOrPostCallback d, object s) {{ d(s); }}\n"
        "    public override System.Threading.SynchronizationContext CreateCopy() => this;\n"
        "  }}\n".format(name) for name in ("MainThreadContext", "FrameContext")) +
        "  public sealed class Mine : ElsewhereTask { }\n}\n")
    USES = ("[Test] public void X() { SynchronizationContext.SetSynchronizationContext(new MainThreadContext()); "
            "_ = new FrameContext(); }")

    def test_issue_334_o4_outside_names_come_from_the_folders_a_suite_assembly_sees(self):
        # O4 of #334: the contexts MainThreadContext and FrameContext that docs/, dotnet/benchmarks and dotnet/migration
        # declare are no name of the suite: no suite assembly compiles against those folders. A suite context of that name
        # (and a type of the suite deriving from a type only those folders declare) passes. O5: the derived-type closure
        # reads the same folders, so the base ElsewhereTask declared there is no base of the suite's Mine.
        for folder in ("docs/design/experiments/positioning/Console/", "dotnet/benchmarks/HeadToHead/Scenarios/Common/",
                       "dotnet/migration/Tests/", "dotnet/tools/Measure/"):
            with self.subTest(folder=folder):
                self.tearDown()
                self.setUp()
                self.add(folder + "Affinity.cs", self.CONTEXTS, meta=False)
                self.add("Assets/Tests/Suite/Contexts.cs", self.OWN_CONTEXTS)
                self.assertEqual(self.shape(self.USES), [])
        # Red: the folders a suite assembly sees (Unity: Assets/, Packages/; .NET: dotnet/src, dotnet/tests).
        for folder in ("Assets/Tests/Regression/", "Packages/Unity-NOPE/Runtime/Internal/", "dotnet/src/UnityEngine.ModuleDoubles/",
                       "dotnet/tests/NOPE.Tests/Shims/"):
            with self.subTest(folder=folder):
                self.tearDown()
                self.setUp()
                self.add(folder + "Affinity.cs", self.CONTEXTS, meta=folder.startswith("Assets/"))
                self.add("Assets/Tests/Suite/Contexts.cs", self.OWN_CONTEXTS)
                problems = self.shape(self.USES)
                for needle in ("new MainThreadContext(", "new FrameContext(", "MainThreadContext: " + c.OUTSIDE_DERIVED_REF,
                               "`Mine : ElsewhereTask` (via `Task`)"):
                    self.assertTrue(any(needle in p for p in problems), (needle, problems))

    def test_issue_334_o5_a_file_outside_the_folders_is_not_read(self):
        # O5 of #334: parse_types reads the files of SUITE_REFERENCE_PREFIXES only. A file there that lexes but does not
        # parse still fails closed (one of its declarations could be a base or a name of the suite); one elsewhere hides
        # nothing from the suite and no longer fails gate 7.
        broken = "namespace N { class C { int x } }\n"
        for folder, fails in (("dotnet/tools/Measure/", False), ("dotnet/benchmarks/Regression/Host/", False),
                              ("dotnet/migration/Tests/", False), ("docs/design/", False),
                              ("dotnet/tests/NOPE.Tests/Shims/", True), ("dotnet/src/UnityEngine.Stubs/", True),
                              ("Packages/Unity-NOPE/Runtime/", True), ("Assets/Tests/Regression/", True)):
            with self.subTest(folder=folder):
                self.tearDown()
                self.setUp()
                self.add(folder + "Broken.cs", broken, meta=folder.startswith("Assets/"))
                problems = self.shape("[Test] public void X() { }")
                if fails:
                    self.assertEqual(len(problems), 1, problems)
                    self.assertIn(folder + "Broken.cs:1: the gate cannot read this file", problems[0])
                else:
                    self.assertEqual(problems, [])


class SuiteReferenceScopeTests(unittest.TestCase):
    """#334: collect_derived_types reads the declarations of SUITE_REFERENCE_PREFIXES only. That holds while the projects
    that run the suite (those that import NOPE.BannedApis.targets, the analyzer of gate 7), and every project they
    reference, lie there and compile nothing elsewhere, and Unity compiles no local package from outside the repository's
    Packages/. A reference or a compile item outside them fails here: widen SUITE_REFERENCE_PREFIXES with it."""

    PROPERTY = re.compile(r"\$\((\w+)\)")

    def setUp(self):
        out = subprocess.run(["git", "-C", REPOSITORY_ROOT, "ls-files", "-z", "--", "dotnet/"],
                             check=True, capture_output=True).stdout.decode("utf-8")
        self.build_files = set(p for p in out.split("\0") if p.endswith((".csproj", ".props", ".targets")))
        self.trees = {}

    @staticmethod
    def local_tag(elem):
        return elem.tag.split("}", 1)[-1]

    def tree(self, rel):
        if rel not in self.trees:
            with open(os.path.join(REPOSITORY_ROOT, rel), encoding="utf-8-sig") as fh:
                self.trees[rel] = ET.fromstring(fh.read())
        return self.trees[rel]

    def property_values(self, files, name):
        out = []
        for f in files:
            for elem in self.tree(f).iter():
                if self.local_tag(elem) == "PropertyGroup":
                    for child in elem:
                        if self.local_tag(child) == name:
                            out.append((f, (child.text or "").strip()))
        return out

    def expand(self, value, defining, files, project, seen=()):
        """Every text that value (written in the file defining) can stand for: each $(Name) replaced by each definition
        of Name in files, itself expanded; $(MSBuildThisFileDirectory) is the directory of the file that writes it, and
        $(RepoRoot) the repository (dotnet/Directory.Build.props computes it with a property function)."""
        m = self.PROPERTY.search(value)
        if not m:
            return [value]
        name = m.group(1)
        if name == "MSBuildThisFileDirectory":
            subs = [os.path.join(REPOSITORY_ROOT, os.path.dirname(defining)) + "/"]
        elif name == "RepoRoot":
            subs = [REPOSITORY_ROOT + "/"]
        else:
            self.assertNotIn(name, seen, "{}: $({}) is defined through itself".format(defining, name))
            subs = [x for f, raw in self.property_values(files, name)
                    for x in self.expand(raw, f, files, project, seen + (name,))]
            self.assertTrue(subs, "{}: $({}) has no definition in {}".format(defining, name, files))
        return [x for sub in subs for x in self.expand(value[:m.start()] + sub + value[m.end():], defining, files, project, seen)]

    def paths(self, value, defining, files, project, base, allow_item_ref=False):
        """The repository paths that a semicolon-separated path list written in defining can be, relative ones read from
        base; the folder part of a wildcard."""
        out = []
        for expanded in self.expand(value, defining, files, project):
            self.assertNotIn("$(", expanded, "{}: `{}` holds a property function the test cannot read".format(defining, value))
            for part in expanded.split(";"):
                part = part.strip()
                if not part:
                    continue
                if "@(" in part:
                    self.assertTrue(allow_item_ref, "{}: unexpected item expression `{}`".format(defining, part))
                    continue  # an item the build made: the rewritten copies of compiled sources (UnityTestSources)
                part = re.split(r"[*?]", part)[0]
                out.append(os.path.relpath(os.path.normpath(os.path.join(REPOSITORY_ROOT, base, part)), REPOSITORY_ROOT)
                           .replace(os.sep, "/"))
        return out

    @staticmethod
    def under_prefixes(path, prefixes):
        return (path + "/").startswith(prefixes)

    def files_of(self, project):
        """The project, the Directory.Build files above it, and the build files they import, at any depth."""
        files, todo = [], [project]
        d = os.path.dirname(project)
        while d:
            todo += [p for p in (d + "/Directory.Build.props", d + "/Directory.Build.targets") if p in self.build_files]
            d = os.path.dirname(d)
        while todo:
            f = todo.pop(0)
            if f in files:
                continue
            files.append(f)
            for elem in self.tree(f).iter():
                if self.local_tag(elem) == "Import" and elem.attrib.get("Project"):
                    todo += [p for p in self.paths(elem.attrib["Project"], f, files, project, os.path.dirname(f))
                             if p in self.build_files]
        return files

    def check_projects(self, roots):
        todo, seen = list(roots), set()
        while todo:
            project = todo.pop()
            if project in seen:
                continue
            seen.add(project)
            self.assertTrue(self.under_prefixes(project, c.SUITE_REFERENCE_PREFIXES), project)
            files = self.files_of(project)
            for f in files:
                for elem in self.tree(f).iter():
                    tag = self.local_tag(elem)
                    include = elem.attrib.get("Include")
                    if not include:
                        continue
                    if tag == "ProjectReference":
                        for ref in self.paths(include, f, files, project, os.path.dirname(project)):
                            self.assertTrue(self.under_prefixes(ref, ("dotnet/src/", "dotnet/tests/")), (project, f, ref))
                            self.assertIn(ref, self.build_files, (project, f, ref))
                            todo.append(ref)
                    elif tag == "Compile":
                        for path in self.paths(include, f, files, project, os.path.dirname(project), allow_item_ref=True):
                            self.assertTrue(self.under_prefixes(path, c.SUITE_REFERENCE_PREFIXES), (project, f, path))
                    elif tag == "UnityTestFolder":
                        for folder in include.split(";"):
                            folder = folder.strip()
                            if not folder:
                                continue
                            for path in self.paths("$(NopeTestsDir)" + folder, f, files, project, os.path.dirname(project)):
                                self.assertTrue(self.under_prefixes(path, c.SUITE_REFERENCE_PREFIXES), (project, f, path))
        return seen

    def test_the_projects_that_run_the_suite_see_only_the_scoped_folders(self):
        suite = sorted(p for p in self.build_files
                       if p.endswith(".csproj") and "dotnet/build/NOPE.BannedApis.targets" in self.files_of(p))
        self.assertGreaterEqual(len(suite), 6, suite)
        seen = self.check_projects(suite)
        self.assertTrue(any(p.startswith("dotnet/src/") for p in seen), seen)
        with open(os.path.join(REPOSITORY_ROOT, "Packages/manifest.json"), encoding="utf-8") as fh:
            dependencies = json.load(fh)["dependencies"]
        self.assertEqual([name for name, version in dependencies.items() if version.startswith("file:")], [])

    def test_scope_guard_reads_attribute_order_semicolon_lists_and_unity_test_folders(self):
        # Proves the XML guard catches Condition-before-Include/Project, semicolon-separated Include lists and
        # UnityTestFolder escapes (regexes matching `<Compile Include="...">` or unsplit lists would miss these).
        base_proj = "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj"
        for desc, snippet in (
            ("Compile with Condition before Include",
             '<Project><ItemGroup><Compile Condition="true" Include="$(RepoRoot)dotnet/tools/X.cs" /></ItemGroup></Project>'),
            ("Compile with semicolon-separated outside path",
             '<Project><ItemGroup><Compile Include="$(NopeTestsDir)Suite/A.cs;$(RepoRoot)dotnet/tools/X.cs" /></ItemGroup></Project>'),
            ("ProjectReference with Condition before Include",
             '<Project><ItemGroup><ProjectReference Condition="true" Include="../../tools/Measure/Measure.csproj" /></ItemGroup></Project>'),
            ("UnityTestFolder escaping Assets/Tests",
             '<Project><ItemGroup><UnityTestFolder Include="Regression;../../dotnet/tools" /></ItemGroup></Project>'),
        ):
            with self.subTest(desc=desc):
                self.trees[base_proj] = ET.fromstring(snippet)
                try:
                    with self.assertRaises(AssertionError):
                        self.check_projects([base_proj])
                finally:
                    self.trees.pop(base_proj, None)
        self.trees[base_proj] = ET.fromstring(
            '<Project><Import Condition="true" Project="../../build/NOPE.BannedApis.targets" /></Project>')
        try:
            self.assertIn("dotnet/build/NOPE.BannedApis.targets", self.files_of(base_proj))
        finally:
            self.trees.pop(base_proj, None)


# THREAD_HOPS, the allowlist (#179). The source of A.cs: a test whose one statement starts a thread between its pragma pair.
ALLOWED = """{prefix}using System;
using System.Threading;
using NUnit.Framework;
namespace NOPE.Tests.Suite
{{
{type_attributes}    public {modifiers} class T
    {{
{method_attributes}        [Test]
        public void Allocates()
        {{
            ThreadStart body = Run;{inside}
{block}            other.Start();
            other.Join();
        }}

        private static void Run() {{ }}{members}
    }}{types}
}}
"""
STATEMENT = "            var other = new Thread(body);\n"
PAIR = "#pragma warning disable RS0030\n" + STATEMENT + "#pragma warning restore RS0030\n"
LINE = ("Assets/Tests/Suite/A.cs  NOPE.Tests.Suite.T.Allocates  pragma  `var other = new Thread(body);`  #179 the test is "
        "about a thread that allocates next to the measurement")
SUPPRESS = '[SuppressMessage("ApiDesign", "RS0030:Do not use banned APIs")]'
UNITY_ONLY = LINE.replace("  pragma  ", "  unity-only  ")


def other_type(members):
    return "\n    public sealed class Other\n    {{\n        {}\n    }}".format(members)


# The bypasses that the reviews of PR #180 at b689800 found or tried (Opus: S1 to S7, S14; Neon: section A), the ways
# around the pragma pair that replaced the SuppressMessage of a member (P1 to P29), and those of the delta reviews at 2fc0210
# (Neon: D1 to D4; Opus: N1, N2). Each: (id, what, the parts of ALLOWED and the lines of THREAD_HOPS, other files, what the
# problems must hold). Every one must fail gate 7.
BYPASSES = (
    ("Opus S1", "an overload with a SuppressMessage and new Thread(",
     dict(members="\n        " + SUPPRESS + "\n        private static void Allocates(int x) { new Thread(Run).Start(); }"), {},
     ("Allocates is declared 2 times", "may turn off RS0030", "new Thread(")),
    ("Opus S2", "a method of that name in a second class of the file, with a SuppressMessage, Random and new Thread(",
     dict(types=other_type(SUPPRESS + "\n        public void Allocates() { Random rng = new(1); new Thread(Run).Start(); }")), {},
     ("Allocates is declared 2 times", "may turn off RS0030", "Random")),
    ("Opus S3", "a method of that name in a nested type, with a SuppressMessage",
     dict(members="\n        private sealed class Nested\n        {\n            " + SUPPRESS +
                  "\n            public void Allocates() { }\n        }"), {},
     ("Allocates is declared 2 times", "may turn off RS0030")),
    ("Opus S4", "Random in the method of the line",
     dict(inside=" Random rng = new(1); var n = Random.Shared.Next();"), {}, ("A.cs:11: Random: use the kit's Rng",)),
    ("Opus S5", "@ spellings in the method of the line",
     dict(inside=" System.Threading.Tasks.Task.@Delay(1).Wait(); System.Threading.Tasks.Task.@Run(Run).Wait(); "
                 "@Thread.@Sleep(1); var now = DateTime.@Now;"), {},
     ("A.cs:11: Task.Delay", "A.cs:11: Task.Run", "A.cs:11: Thread.Sleep", "A.cs:11: DateTime.Now")),
    ("Opus S6", "using static Task, then Delay(1) and Run(...)",
     dict(prefix="using static System.Threading.Tasks.Task;\n", inside=" Delay(1).Wait(); Run(Run).Wait();"), {},
     ("names Task hides it",)),
    ("Opus S7", "a dead #if method of that name lends its SuppressMessage to the next method",
     dict(members="\n        " + SUPPRESS + "\n#if NOPE_NEVER_DEFINED\n        private static void Allocates(Action action) { }\n"
                  "#endif\n        [Test]\n        public void Sneaky() { Random rng = new(1); "
                  "System.Threading.Tasks.Task.@Run(Run).Wait(); }"), {},
     ("may turn off RS0030", "Allocates is declared 2 times", "Random", "Task.Run")),
    ("Opus S14", "the statement moves from the method of the line to an overload",
     dict(block="", members="\n        private static void Allocates(int x)\n        {\n            ThreadStart body = Run;\n" + PAIR +
                            "        }"), {},
     ("Allocates is declared 2 times",)),
    ("Neon A1", "a SuppressMessage on a member that has no line",
     dict(members="\n        " + SUPPRESS + "\n        [Test]\n        public void Other() { }"), {}, ("may turn off RS0030",)),
    ("Neon A2", "a SuppressMessage on the type", dict(type_attributes="    " + SUPPRESS + "\n"), {}, ("may turn off RS0030",)),
    ("Neon A3", "an assembly-level SuppressMessage in Suite", {},
     {"Assets/Tests/Suite/Assembly.cs": '[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage("ApiDesign", "RS0030", '
                                        'Scope = "module")]\n'}, ("Assembly.cs:1: SuppressMessage", "may turn off RS0030")),
    ("Neon A4", "an assembly-level SuppressMessage in Regression, with Random.Shared in a suite test",
     dict(inside=" var n = Random.Shared.Next();"),
     {"Assets/Tests/Regression/Issue51.cs": '[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage("ApiDesign", "RS0030", '
                                            'Scope = "module")]\n'},
     ("Assets/Tests/Regression/Issue51.cs:1: SuppressMessage", "A.cs:11: Random")),
    ("Neon A5", "Scope = \"module\" on the method of the line",
     dict(method_attributes='        [SuppressMessage("ApiDesign", "RS0030", Scope = "module")]\n'), {}, ("may turn off RS0030",)),
    ("Neon A6", "Scope = \"member\" and a Target on the method of the line",
     dict(method_attributes='        [SuppressMessage("ApiDesign", "RS0030", Scope = "member", Target = "~M:X.Y")]\n'), {},
     ("may turn off RS0030",)),
    ("Neon A7", "Scope = \"type\" and a Target on the method of the line",
     dict(method_attributes='        [SuppressMessage("ApiDesign", "RS0030", Scope = "type", Target = "~T:X")]\n'), {},
     ("may turn off RS0030",)),
    ("Neon A8", "Task.Delay in the method of the line", dict(inside=" Task.Delay(1).Wait();"), {}, ("A.cs:11: Task.Delay",)),
    ("Neon A9", "Random.Shared in the method of the line", dict(inside=" var n = Random.Shared.Next();"), {},
     ("A.cs:11: Random",)),
    ("Neon A10", "Random r = new(); in the method of the line", dict(inside=" Random r = new();"), {}, ("A.cs:11: Random",)),
    ("Neon A11", "Task<int>.Delay in the method of the line", dict(inside=" Task<int>.Delay(1).Wait();"), {},
     ("A.cs:11: Task<int>.Delay",)),
    ("Neon A12", "using static Task, then Delay(1) and Run(() => 1)",
     dict(prefix="using static System.Threading.Tasks.Task;\n", inside=" Delay(1).Wait(); Run(() => 1);"), {},
     ("names Task hides it",)),
    ("Neon A13", "using DT = DateTime and using static Thread, then DT.Now, DT.UtcNow and Sleep(0)",
     dict(prefix="using DT = System.DateTime;\nusing static System.Threading.Thread;\n",
          inside=" var now = DT.Now; var later = DT.UtcNow; Sleep(0);"), {},
     ("names DateTime hides it", "names Thread hides it")),
    ("Neon A14", "using SW = Stopwatch, then SW.StartNew()",
     dict(prefix="using SW = System.Diagnostics.Stopwatch;\n", inside=" SW.StartNew();"), {}, ("names Stopwatch hides it",)),
    ("Neon A15", "an overload with a SuppressMessage, new Thread( and Random.Shared",
     dict(members="\n        " + SUPPRESS + "\n        private static void Allocates(int x) { new Thread(Run).Start(); "
                  "var n = Random.Shared.Next(); }"), {},
     ("Allocates is declared 2 times", "may turn off RS0030", "Random", "new Thread(")),
    ("Neon A16", "a generic overload", dict(members="\n        private static void Allocates<TItem>(TItem x) { }"), {},
     ("Allocates is declared 2 times",)),
    ("Neon A17", "a method of that name in a nested class",
     dict(members="\n        private sealed class QueueContext\n        {\n            public void Allocates() { }\n        }"), {},
     ("Allocates is declared 2 times",)),
    ("Neon A18", "a nested class of that name with its constructor",
     dict(members="\n        private sealed class Allocates\n        {\n            public Allocates() { }\n        }"), {},
     ("Allocates is declared 3 times",)),
    ("Neon A19", "a [Test] of that name in a second top-level class",
     dict(types=other_type("[Test]\n        public void Allocates() { }")), {}, ("Allocates is declared 2 times",)),
    ("Neon A20", "a second partial block of the type in the file, with an overload",
     dict(modifiers="sealed partial", types="\n    public partial class T\n    {\n        private static void Allocates(string s) "
                                            "{ }\n    }"), {},
     ("Allocates is declared 2 times",)),
    ("Neon A21", "a partial type with an overload in a second file",
     dict(modifiers="sealed partial"),
     {"Assets/Tests/Suite/B.cs": "namespace NOPE.Tests.Suite\n{\n    public partial class T\n    {\n        private static void "
                                 "Allocates(int x) { new Thread(Run).Start(); }\n    }\n}\n"},
     ("Allocates is in the partial type T", "B.cs:5: new Thread(")),
    ("Neon A22", "a method of that name in another file",
     {}, {"Assets/Tests/Suite/B.cs": "namespace NOPE.Tests.Suite\n{\n    public sealed class Other\n    {\n        private static "
                                     "void Allocates(ThreadStart body) { var other = new Thread(body); }\n    }\n}\n"},
     ("B.cs:5: new Thread(",)),
    ("Neon A23", "a local function with a SuppressMessage of its own",
     dict(inside=' [SuppressMessage("x", "RS0030")] void L() { } L();'), {}, ("A.cs:11: SuppressMessage",)),
    ("Neon A24", "a lambda in the statement of the line",
     dict(block="#pragma warning disable RS0030\n            var other = new Thread(() => Random.Shared.Next());\n"
                "#pragma warning restore RS0030\n",
          lines=[LINE.replace("new Thread(body)", "new Thread(() => Random.Shared.Next())")]), {},
     ("is not one statement without a body", "Random")),
    ("Neon A25", "a SuppressMessage whose diagnostic is not a string literal, with RS0030 in another argument",
     dict(method_attributes='        [SuppressMessage("ApiDesign", DynId, Justification = "RS0030")]\n'), {},
     ("may turn off RS0030",)),
    ("Neon A25b", "a SuppressMessage whose diagnostic is not a string literal",
     dict(method_attributes='        [SuppressMessage("ApiDesign", DynId)]\n'), {}, ("whose diagnostic is not a string literal",)),
    ("Neon A26", "the statement is gone from the method of the line", dict(block=""), {},
     ("the statement `var other = new Thread(body);` occurs 0 times",)),
    ("P1", "a second #pragma warning disable RS0030 in the method",
     dict(inside="\n#pragma warning disable RS0030\n            Task.Run(Run);"), {}, ("A.cs:12: `#pragma warning disable RS0030` turns off",)),
    ("P2", "the disable names RS0030 and another warning",
     dict(block=PAIR.replace("disable RS0030", "disable RS0030, CS0618")), {},
     ("is not `#pragma warning disable RS0030`", "turns off RS0030")),
    ("P3", "the disable names no warning", dict(block=PAIR.replace("disable RS0030", "disable")), {},
     ("is not `#pragma warning disable RS0030`", "turns off RS0030")),
    ("P4", "the pair holds a second statement",
     dict(block=PAIR.replace(STATEMENT, STATEMENT + "            Task.Run(Run);\n")), {},
     ("is not `#pragma warning restore RS0030`", "Task.Run")),
    ("P5", "no restore", dict(block="#pragma warning disable RS0030\n" + STATEMENT), {},
     ("is not `#pragma warning restore RS0030`",)),
    ("P6", "the restore names no warning", dict(block=PAIR.replace("restore RS0030", "restore")), {},
     ("is not `#pragma warning restore RS0030`",)),
    ("P7", "a directive between the disable and the statement",
     dict(block="#pragma warning disable RS0030\n#if true\n" + STATEMENT + "#endif\n#pragma warning restore RS0030\n"), {},
     ("is not `#pragma warning disable RS0030`", "turns off RS0030")),
    ("P8", "the disable in a dead #if",
     dict(block="#if NOPE_NEVER_DEFINED\n#pragma warning disable RS0030\n#endif\n" + STATEMENT + "#pragma warning restore RS0030\n"),
     {}, ("is not `#pragma warning disable RS0030`", "turns off RS0030")),
    ("P9", "code between the disable and the statement",
     dict(block=PAIR.replace(STATEMENT, "            Task.Run(Run); var other = new Thread(body);\n")), {},
     ("is not `#pragma warning disable RS0030`", "Task.Run")),
    ("P10", "a directive inside the statement",
     dict(block=PAIR.replace(STATEMENT, "            var other = new Thread(\n#nullable enable\n                body);\n")), {},
     ("a directive line inside the statement",)),
    ("P11", "a pragma pair around the statement of a unity-only line", dict(lines=[UNITY_ONLY]), {},
     ("A.cs:12: `#pragma warning disable RS0030` turns off",)),
    ("P12", "a pragma line whose statement has no pair", dict(block=STATEMENT), {}, ("is not `#pragma warning disable RS0030`",)),
    ("P13", "the statement twice, each in a pair", dict(block=PAIR + PAIR), {}, ("occurs 2 times",)),
    ("P14", "two statements on the line",
     dict(lines=[LINE.replace("new Thread(body);`", "new Thread(body); other.Start();`")]), {},
     ("is not one statement without a body",)),
    ("P15", "the line names another type", dict(lines=[LINE.replace("NOPE.Tests.Suite.T.", "NOPE.Tests.Other.T.")]), {},
     ("Allocates is a method of NOPE.Tests.Suite.T, not of NOPE.Tests.Other.T",)),
    ("P16", "the type of the method is partial", dict(modifiers="sealed partial"), {}, ("Allocates is in the partial type T",)),
    ("P17", "the method in both branches of an #if",
     dict(members="\n#if NOPE_NEVER_DEFINED\n        public void Allocates()\n        {\n            ThreadStart body = Run;\n" + PAIR +
                  "        }\n#endif"), {},
     ("Allocates is declared 2 times",)),
    ("P18", "a line whose method is gone", dict(lines=[LINE.replace(".Allocates  ", ".Gone  ")]), {},
     ("Gone is declared 0 times", "new Thread(", "turns off RS0030")),
    ("P19", "a statement without a thread hop",
     dict(block=PAIR.replace("new Thread(body)", "new Worker(body)"), lines=[LINE.replace("new Thread(body)", "new Worker(body)")]),
     {}, ("holds no thread hop of HOPS",)),
    ("P20", "a line for a file that is gone", dict(lines=[LINE, LINE.replace("Suite/A.cs", "Suite/Gone.cs")]), {},
     ("Assets/Tests/Suite/Gone.cs is not a source that the gate checks",)),
    ("P21", "a line for a smoke test", dict(lines=[LINE, LINE.replace("Suite/A.cs", "Suite/UnitySmoke/S.cs")]),
     {"Assets/Tests/Suite/UnitySmoke/S.cs": ALLOWED.format(prefix="", type_attributes="", modifiers="sealed", method_attributes="",
                                                           inside="", block=PAIR, members="", types="")},
     ("Assets/Tests/Suite/UnitySmoke/S.cs is not a source that the gate checks",)),
    ("P22", "a line in another format", dict(lines=["Assets/Tests/Suite/A.cs  Allocates  `var other = new Thread(body);`  #179 x"]),
     {}, ("expected `<file>", "new Thread(", "turns off RS0030")),
    ("P23", "a line listed twice", dict(lines=[LINE, LINE]), {}, ("is listed twice",)),
    ("P24", "a rule of BANNED inside the statement",
     dict(block=PAIR.replace("new Thread(body)", "new Thread(body, new Random(1).Next())"),
          lines=[LINE.replace("new Thread(body)", "new Thread(body, new Random(1).Next())")]), {}, ("A.cs:13: Random",)),
    ("P25", "a line whose statement is a part of the statement", dict(lines=[LINE.replace("`var other", "`other")]), {},
     ("the statement `other = new Thread(body);` occurs 0 times",)),
    ("P26", "the thread hop elsewhere in the method of the line", dict(inside=" new Thread(Run).Start();"), {},
     ("A.cs:11: new Thread(",)),
    ("P27", "the statement in another method of the file",
     dict(members="\n        private static void Other(ThreadStart body) { var other = new Thread(body); }"), {},
     ("A.cs:20: new Thread(",)),
    ("P28", "the disable of the pair carries a /* */ comment",
     dict(block=PAIR.replace("disable RS0030", "disable RS0030 /* x */")), {},
     ("is not `#pragma warning disable RS0030`", "A.cs:12: `#pragma warning disable RS0030 /* x */` is a pragma the gate cannot read")),
    ("P29", "the restore of the pair carries a /* */ comment",
     dict(block=PAIR.replace("restore RS0030", "restore RS0030 /* x */")), {},
     ("is not `#pragma warning restore RS0030`", "A.cs:14: `#pragma warning restore RS0030 /* x */` is a pragma the gate cannot read")),
    # The delta reviews of PR #180 at 2fc0210: Neon findings 1 to 4, Opus N1 and N2.
    ("Neon D1a", "a /* */ comment after RS0030 in a pragma, then a target-typed new( after the where of a query",
     dict(inside="\n#pragma warning disable RS0030 /* x */\n            var all = from x in new[] { 1 } where x > 0 "
                 "select (System.Threading.Thread)new(() => { });"), {},
     ("A.cs:12: `#pragma warning disable RS0030 /* x */` is a pragma the gate cannot read", "A.cs:13: new(")),
    ("Neon D1b", "a /* */ comment after RS0030 in a pragma of two warnings, then Task.CompletedTask.Start()",
     dict(inside="\n#pragma warning disable CS0168, RS0030/*x*/\n            System.Threading.Tasks.Task.CompletedTask.Start();"), {},
     ("A.cs:12: `#pragma warning disable CS0168, RS0030/*x*/` is a pragma the gate cannot read",)),
    ("Neon D1c", "a /* */ comment after RS0030 and no restore, then Task<Random>, Task<Timer> and a comparison with Task",
     dict(inside="\n#pragma warning disable RS0030 /* x */\n            Task<System.Random> r = null; Task<System.Threading.Timer> t "
                 "= null; int Task = 0; bool b = Task < 1 ? DateTime.Now > dt : false;"), {},
     ("A.cs:12: `#pragma warning disable RS0030 /* x */` is a pragma", "A.cs:13: Random", "A.cs:13: Timer", "A.cs:13: DateTime.Now")),
    ("Neon D2", "Task<Stopwatch>, Task<Random>, Task<Timer> and Task<TaskFactory> in Unity-only code",
     dict(inside="\n#if UNITY_5_3_OR_NEWER\n            Task<System.Diagnostics.Stopwatch> w = null; Task<System.Random> r = null; "
                 "Task<System.Threading.Timer> t = null; Task<System.Threading.Tasks.TaskFactory> f = null;\n#endif"), {},
     ("A.cs:13: Stopwatch", "A.cs:13: Random", "A.cs:13: Timer", "A.cs:13: TaskFactory")),
    ("Neon D3", "a target-typed new( after an @where, in Unity-only code",
     dict(inside="\n#if UNITY_5_3_OR_NEWER\n            int @where = 0; System.Threading.Thread t = @where == 0 ? new(() => { }) : null;"
                 "\n#endif"), {},
     ("A.cs:13: new(",)),
    ("Neon D4", "a pragma after a U+2028 in a comment",
     dict(inside=" // note\u2028#pragma warning disable RS0030\n            var n = Random.Shared.Next();"), {},
     ("A.cs:11: the gate cannot read this file (a line terminator U+2028",)),
    ("Opus N1", "a kit helper hands a Task<Random> and a Task<Stopwatch> to Unity-only code",
     dict(inside="\n#if UNITY_5_3_OR_NEWER\n            NOPE.TestKit.Made.Make(out System.Threading.Tasks.Task<Random> r); var n = "
                 "r.Result.Next(); NOPE.TestKit.Made.Make(out System.Threading.Tasks.Task<System.Diagnostics.Stopwatch> w); "
                 "w.Result.Start();\n#endif"),
     {"Assets/Tests/TestKit/Made.cs": "using System.Threading.Tasks;\nnamespace NOPE.TestKit\n{\n    public static class Made\n    {\n"
                                      "        public static void Make<T>(out Task<T> made) where T : new() { made = "
                                      "Task.FromResult(new T()); }\n    }\n}\n"},
     ("A.cs:13: Random", "A.cs:13: Stopwatch")),
    ("Opus N2", "a target-typed new( whose type a kit method of another file declares, in Unity-only code",
     dict(inside="\n#if UNITY_5_3_OR_NEWER\n            NOPE.TestKit.ThreadHolder.Hold(new(() => { }));\n#endif"),
     {"Assets/Tests/TestKit/ThreadHolder.cs": "namespace NOPE.TestKit\n{\n    public static class ThreadHolder\n    {\n"
                                              "        public static void Hold(System.Threading.Thread thread) { }\n    }\n}\n"},
     ("A.cs:13: new(",)),
)


class ThreadHopsListTests(Repo):
    """THREAD_HOPS (#179): one statement per line, and nothing else, may hop threads; RS0030 is off for that statement only."""

    def check(self, files=None, lines=(LINE,), **parts):
        parts = dict(dict(prefix="", type_attributes="", modifiers="sealed", method_attributes="", inside="", block=PAIR,
                          members="", types=""), **parts)
        self.add("Assets/Tests/Suite/A.cs", ALLOWED.format(**parts))
        for rel, text in (files or {}).items():
            self.add(rel, text, meta=rel.startswith("Assets/"))
        self.add(c.THREAD_HOPS, "".join(line + "\n" for line in lines), meta=False)
        return c.check_shape(self.root)

    def test_a_line_allows_its_statement_between_its_pragma_pair(self):
        self.assertEqual(self.check(), [])
        self.tearDown()
        self.setUp()
        commented = PAIR.replace(STATEMENT, "            // the one statement\n" + STATEMENT.replace(";", "; // a thread"))
        self.assertEqual(self.check(block=commented), [])

    def test_a_unity_only_line_allows_its_statement_without_a_pragma(self):
        self.assertEqual(self.check(block="#if UNITY_5_3_OR_NEWER\n" + STATEMENT.replace("(body)", "( body )") + "#endif\n",
                                    lines=[UNITY_ONLY]), [])

    def test_without_its_line_the_statement_and_its_pragma_fail(self):
        problems = self.check(lines=())
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("A.cs:13: new Thread(: a thread of the test's own", problems[0])
        self.assertIn("docs/testing/thread-hops.txt", problems[0])
        self.assertIn("A.cs:12: `#pragma warning disable RS0030` turns off RS0030", problems[1])

    def test_every_bypass_fails(self):
        for case, what, parts, files, expected in BYPASSES:
            with self.subTest(case=case, what=what):
                self.tearDown()
                self.setUp()
                problems = self.check(files=files, **parts)
                self.assertTrue(problems, "{} passed the gate: {}".format(case, what))
                for text in expected:
                    self.assertTrue(any(text in p for p in problems), "{}: {!r} is not among {}".format(case, text, problems))

    def test_a_problem_of_a_line_names_the_line(self):
        problems = self.check(lines=["// a comment", "", LINE.replace(".Allocates  ", ".Gone  ")])
        self.assertTrue(problems[0].startswith("docs/testing/thread-hops.txt:3: Assets/Tests/Suite/A.cs: Gone is declared 0 "
                                               "times"), problems)

    def test_the_list_of_the_repository_allows_a_thread_hop_with_a_reason(self):
        hops, problems = c.read_thread_hops(REPOSITORY_ROOT)
        self.assertEqual(problems, [])
        self.assertTrue(hops)
        for hop in hops:
            with self.subTest(line=hop.number):
                self.assertTrue(hop.rel.startswith(c.SUITE_DIRS) and not hop.rel.startswith(c.SMOKE_DIR), hop.rel)
                self.assertTrue(any(p.search(hop.statement) for p, _ in c.HOPS), hop.statement)
                self.assertFalse(any(p.search(hop.statement) for p, _ in c.BANNED), hop.statement)
                line = c.read(REPOSITORY_ROOT, c.THREAD_HOPS).splitlines()[hop.number - 1]
                self.assertGreater(len(line.split("#179", 1)[1]), 40, line)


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

    # Neon, PR #133: each of these passed (or, for Explicit = false, failed) the regular-expression scanner.
    def test_a_comment_is_not_a_reason(self):
        problems = self.skips('[Test]\npublic void D() { Assert.Ignore(/* "#72" */ "flaky"); }')
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("Assert.Ignore without an issue", problems[0])

    def test_the_reason_is_the_value_of_ignore_not_another_argument(self):
        for body, construct in (('[TestCase("bug #72", Ignore = "flaky")]\npublic void B(string a) { }',
                                 "Ignore = in an attribute"),
                                ('[TestCase("bug #72", IgnoreReason = "flaky")]\npublic void B(string a) { }',
                                 "IgnoreReason = in an attribute"),
                                ('[TestCase("#72", Explicit = true)]\npublic void B(string a) { }',
                                 "Explicit = in an attribute"),
                                ('[TestCase("#72", Explicit = true, Reason = "slow")]\npublic void B(string a) { }',
                                 "Explicit = in an attribute")):
            with self.subTest(body=body):
                problems = self.skips(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(construct + " without an issue", problems[0])

    # Fable and Neon, PR #133 (delta reviews on c98c8d3): an assembly-level [Ignore] was dropped.
    def test_an_assembly_level_skip_is_checked(self):
        for text in ('[assembly: Ignore("flaky")]\nusing NUnit.Framework;\nnamespace N { }',
                     'using NUnit.Framework;\n[assembly: NUnit.Framework.Ignore("flaky")]\nnamespace N { }',
                     'using NUnit.Framework;\n[assembly: Explicit]',
                     'namespace N;\n[module: Ignore("flaky")]'):
            with self.subTest(text=text):
                self.tearDown()
                self.setUp()
                self.add("Assets/Tests/Suite/A.cs", text)
                problems = c.check_skips(self.root, "o/r", True)[0]
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("without an issue", problems[0])
        self.tearDown()
        self.setUp()
        self.add("Assets/Tests/Suite/A.cs", '[Ignore("flaky")]\nusing NUnit.Framework;')
        problems = c.check_skips(self.root, "o/r", True)[0]
        self.assertIn("the gate cannot read this file", problems[0])

    def test_a_named_reason_and_a_language_version(self):
        self.assertEqual(self.skips('[Test, Ignore(reason: "#72")]\npublic void A() { }'), [])
        problems = self.skips('[Test, Ignore("needs C#9")]\npublic void A() { }')
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("[Ignore] without an issue", problems[0])

    def test_explicit_false_is_not_a_skip(self):
        self.assertEqual(self.skips("[TestCase(1, Explicit = false)]\npublic void B(int a) { }"), [])

    def test_an_attribute_target(self):
        problems = self.skips('[method: Ignore("flaky")]\n[Test]\npublic void A() { }')
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("[Ignore] without an issue", problems[0])

    def test_a_skip_after_an_interpolated_string_is_checked(self):
        problems = self.skips('[Test]\npublic void A() { var s = $"x={F("\\"")}"; }\n[Test, Ignore("flaky")]\npublic void B() { }')
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("[Ignore] without an issue", problems[0])

    def test_a_skip_inside_an_interpolation_hole_is_checked(self):
        problems = self.skips('[Test]\npublic void A() { var s = $"{Skip(() => Assert.Ignore("flaky"))}"; }')
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("Assert.Ignore without an issue", problems[0])

    def test_a_source_the_gate_cannot_read_fails_closed(self):
        problems = self.skips('[Test, Ignore("#72")]\npublic void A() { var s = "no end; }')
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("the gate cannot read this file", problems[0])
        self.tearDown()
        self.setUp()
        problems = self.skips('[Test, Ig\u200cnore("flaky")]\npublic void A() { }')
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("the gate cannot read this file (a format character U+200C", problems[0])

    def test_no_source_fails(self):
        problems = c.check_skips(self.root, "o/r", True)[0]
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("the gate checked nothing", problems[0])

    def test_a_forwarded_issue_outside_a_helper_fails(self):
        self.add("Assets/Tests/TestKit/Other.cs",
                 "public static class Other {\n public static void Skip(int issue)\n {\n  Assert.Ignore(\"x #\" + issue);\n }\n}")
        problems = c.check_skips(self.root, "o/r", True)[0]
        self.assertEqual(len(problems), 1, problems)

    # #161 / #256: Gate 8 recognises Assume.That, [Platform], [UnityPlatform] (comment citation) and TestCase platform filters.
    def test_assume_that_platform_and_unity_platform_require_an_open_issue(self):
        passing = (
            '[Test, Platform("Win", Reason = "Windows only (#73)")]\npublic void A() { }\n'
            '[Test, Platform(Exclude = "Linux", Reason = "#74")]\npublic void B() { }\n'
            '// #75\n[Test, UnityPlatform(RuntimePlatform.LinuxPlayer)]\npublic void C1() { }\n'
            '[Test, UnityPlatform(RuntimePlatform.LinuxPlayer)] // #75\npublic void C2() { }\n'
            '[Test, UnityPlatform(RuntimePlatform.LinuxPlayer)] /* #75 */\npublic void C3() { }\n'
            '[TestCase(1, ExcludePlatform = "Linux", Reason = "#81")]\npublic void C4(int x) { }\n'
            '[TestCase(1, IncludePlatform = "Win", Reason = "#82")]\npublic void C5(int x) { }\n'
            '[Test]\npublic void D() { Assume.That(ok, "only on Mono (#76)"); }\n'
            '[Test]\npublic void E() { Assume.That(ok, "only on {0} (#77)", plat); }\n'
            '[Test]\npublic void F() { Assume.That(x, Is.Not.Null, "needs x (#78)"); }\n'
            '[Test]\npublic void G() { Assume.That(x, Is.Not.Null, () => "needs x (#79)"); }\n'
            '[Test]\npublic void H() { NUnit.Framework.Assume.That(ok, message: "see #80"); }\n'
        )
        self.assertEqual(self.skips(passing), [])

        failing = (
            ('[Test, Platform("Win")]\npublic void A() { }', "[Platform]"),
            ('[Test, Platform("Win #73")]\npublic void A() { }', "[Platform]"),
            ('[Test, Platform("Win", Reason = "Windows only")]\npublic void A() { }', "[Platform]"),
            ('[Test, UnityPlatform(RuntimePlatform.WindowsPlayer)]\npublic void A() { }', "[UnityPlatform]"),
            ('// no issue\n[Test, UnityPlatform(RuntimePlatform.WindowsPlayer)]\npublic void A() { }', "[UnityPlatform]"),
            ('// #75\n\n[Test, UnityPlatform(RuntimePlatform.WindowsPlayer)]\npublic void A() { }', "[UnityPlatform]"),
            ('// #75\n[Test]\n[UnityPlatform(RuntimePlatform.WindowsPlayer)]\npublic void A() { }', "[UnityPlatform]"),
            ('[Test, UnityPlatform(RuntimePlatform.WindowsPlayer)]\n// #75\npublic void A() { }', "[UnityPlatform]"),
            ('[TestCase(1, ExcludePlatform = "Linux")]\npublic void A(int x) { }', "ExcludePlatform = in an attribute"),
            ('[TestCase(1, ExcludePlatform = "Linux #73")]\npublic void A(int x) { }', "ExcludePlatform = in an attribute"),
            ('[TestCase(1, IncludePlatform = "Win")]\npublic void A(int x) { }', "IncludePlatform = in an attribute"),
            ('[TestCase(1, IncludePlatform = "Win", Reason = "no issue")]\npublic void A(int x) { }', "IncludePlatform = in an attribute"),
            ('[Test]\npublic void A() { Assume.That(ok); }', "Assume.That"),
            ('[Test]\npublic void A() { Assume.That(s == "#73"); }', "Assume.That"),
            ('[Test]\npublic void A() { Assume.That(ok, "flaky"); }', "Assume.That"),
            ('[Test]\npublic void A() { Assume.That(x, Is.EqualTo("#73")); }', "Assume.That"),
            ('[Test]\npublic void A() { Assume.That(x, Is.EqualTo("#73"), "no issue"); }', "Assume.That"),
            ('[Test]\npublic void A() { Assume.That(x, Is.Not.Null, "no issue", "#73"); }', "Assume.That"),
            ('[Test]\npublic void A() { Assume.That(ok, /* "#73" */ "flaky"); }', "Assume.That"),
        )
        for body, construct in failing:
            with self.subTest(body=body):
                self.tearDown()
                self.setUp()
                problems = self.skips(body)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(construct + " without an issue", problems[0])

        # Closed issue in Platform, UnityPlatform comment, TestCase ExcludePlatform, and Assume.That fails.
        self.tearDown()
        self.setUp()
        problems = self.skips('[Test, Platform("Win", Reason = "#10")]\npublic void A() { }\n'
                              '// #12\n[Test, UnityPlatform(RuntimePlatform.LinuxPlayer)]\npublic void B() { }\n'
                              '[TestCase(1, ExcludePlatform = "Linux", Reason = "#13")]\npublic void C(int x) { }\n'
                              '[Test]\npublic void D() { Assume.That(ok, "see #11"); }',
                              states={10: "closed", 11: "closed", 12: "closed", 13: "closed"})
        self.assertEqual(len(problems), 4, problems)
        self.assertIn("[Platform] names #10, which is closed", problems[0])
        self.assertIn("[UnityPlatform] names #12, which is closed", problems[1])
        self.assertIn("ExcludePlatform = in an attribute names #13, which is closed", problems[2])
        self.assertIn("Assume.That names #11, which is closed", problems[3])


class ExclusionTests(Repo):
    RUNTIME = "Packages/Unity-NOPE/Runtime/Core/Result/Map.cs"

    def exclusions(self, body, listed=None, states=None):
        self.add(self.RUNTIME, "namespace NOPE.Runtime.Core.Result\n{\n" + body + "\n}\n", meta=False)
        if listed is not None:
            self.add(c.EXCLUSIONS, "// header\n" + listed, meta=False)
        states = states or {}
        return c.check_exclusions(self.root, "o/r", False, state=lambda repo, n: states.get(n, "open"))[0]

    def test_a_runtime_without_exclusions_passes(self):
        self.assertEqual(self.exclusions('public static class M\n{\n    // a comment about Stryker\n'
                                         '    static string S = "ExcludeFromCodeCoverage // Stryker disable all";\n}'), [])

    # Fable, PR #133: a Stryker disable comment and [ExcludeFromCodeCoverage] on a runtime file passed as above the baseline.
    def test_a_stryker_disable_comment_fails(self):
        for comment in ("// Stryker disable all", "// Stryker disable once all : a survivor", "/* stryker  DISABLE Equality */",
                        "/// <summary>x</summary> // Stryker disable String"):
            with self.subTest(comment=comment):
                problems = self.exclusions("public static class M\n{\n    " + comment + "\n    public static int F() => 1;\n}")
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("Map.cs:5: a Stryker comment (`{}`) hides code from the mutation score".format(comment), problems[0])

    # Fable, PR #133 (delta review on c98c8d3): `//Strykerdisable all` hid 7 of 19 mutants of Maybe.cs and passed, as did
    # `#line hidden`. Stryker 4.16.0 reads a comment with STRYKER_COMMENT, then its command with the pattern below
    # (Stryker.Core/Mutants/CsharpNodeOrchestrators/CommentParser.cs); every spelling it obeys must fail here.
    STRYKER_PARSER = re.compile(r"^\s*(disable|restore)\s*(once|)\s*([^:]*)\s*:?(.*)$", re.IGNORECASE)

    def stryker_obeys(self, comment):
        m = c.STRYKER_COMMENT.search(comment)
        return bool(m) and bool(self.STRYKER_PARSER.match(m.group(2) if m.group(1) else m.group(4)))

    def test_every_spelling_stryker_reads_fails(self):
        for comment in ("//Strykerdisable all", "//Strykerrestore all", "//strykerdisableall", "//\tSTRYKER disable once all",
                        "// Stryker disable Arithmetic,String: why", "/*Stryker disable all*/", "/* Stryker disable all\n*/",
                        "/*   stryker restore all */"):
            with self.subTest(comment=comment):
                self.assertTrue(self.stryker_obeys(comment), comment)
                problems = self.exclusions("public static class M\n{\n    " + comment + "\n    public static int F() => 1;\n}")
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("Map.cs:5: a Stryker comment", problems[0])
        # What Stryker reads as its comment but cannot parse fails too; so does the words anywhere in a comment.
        for comment in ("// Stryker, see the docs", "/// <summary>x</summary> //Strykerdisable all", "/* Stryker disable all\n   */",
                        "#if NOPE_UNITASK // Stryker disable all"):
            with self.subTest(comment=comment):
                problems = self.exclusions("public static class M\n{\n" + comment + "\n    public static int F() => 1;\n"
                                           + ("#endif\n" if comment.startswith("#if") else "") + "}")
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("Map.cs:5: a Stryker comment", problems[0])

    def test_a_line_directive_fails(self):
        for directive in ("#line hidden", "#line default", "#  line 7 \"Other.cs\"", "#line (1,1)-(1,9) 1 \"x.cs\""):
            with self.subTest(directive=directive):
                problems = self.exclusions("public static class M\n{\n    public static int F()\n    {\n" + directive
                                           + "\n        return 1;\n#line default\n    }\n}")
                lines = [p for p in problems if "Map.cs:7:" in p]
                self.assertEqual(len(lines), 1, problems)
                self.assertIn("a `{}` directive hides code".format(directive), lines[0])

    def test_a_mark_of_generated_code_fails(self):
        for comment in ("// <auto-generated/>", "/* <autogenerated> */", "// <Auto-Generated>\n// changes are lost"):
            with self.subTest(comment=comment):
                problems = self.exclusions(comment + "\npublic static class M { }")
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("Map.cs:3: an `<auto-generated>` mark", problems[0])
        self.add("Packages/Unity-NOPE/Runtime/Core/Result/Map.Designer.cs", "public static class D { }", meta=False)
        problems = c.check_exclusions(self.root, "o/r", True)[0]
        self.assertTrue(any("Map.Designer.cs:1: a file name that ends in .designer.cs" in p for p in problems), problems)

    def test_the_same_text_in_a_string_is_no_exclusion(self):
        self.assertEqual(self.exclusions('public static class M\n{\n    static string S = "//Strykerdisable all #line hidden '
                                         '// <auto-generated/>";\n    static string T = @"\n#line hidden\n";\n}'), [])

    def test_a_coverage_exclusion_fails_however_it_is_written(self):
        for code in ("[ExcludeFromCodeCoverage]\npublic static class M { }",
                     "[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute(Justification = \"x\")]\npublic static class M { }",
                     "public static class M\n{\n    [method: ExcludeFromCoverage] public static int F() => 1;\n}",
                     "using Skip = System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute;",
                     "[System.CodeDom.Compiler.GeneratedCode(\"t\", \"1\")]\npublic static class M { }",
                     "public static class M\n{\n    public static int F()\n    {\n        [ExcludeFromCodeCoverage] int L() => 1;\n"
                     "        return L();\n    }\n}"):
            with self.subTest(code=code):
                problems = self.exclusions(code)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("hides code from the mutation score or the coverage", problems[0])

    def test_a_listed_file_with_an_open_issue_passes(self):
        body = "[ExcludeFromCodeCoverage]\npublic static class M { }"
        self.assertEqual(self.exclusions(body, listed=self.RUNTIME + "  #70 generated by hand\n"), [])
        problems = self.exclusions(body, listed=self.RUNTIME + "  #70 generated by hand\n", states={70: "closed"})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("names #70, which is closed", problems[0])

    def test_the_list_only_shrinks_and_has_a_format(self):
        problems = self.exclusions("public static class M { }", listed=self.RUNTIME + "  #70 gone\nno-issue.cs because\n")
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("expected `<path>  #<issue> <reason>`", problems[0])
        self.assertIn("Map.cs hides nothing from the measurement (any more)", problems[1])

    def test_an_unreadable_runtime_file_or_no_runtime_fails(self):
        self.assertIn("the gate checked nothing", c.check_exclusions(self.root, "o/r", True)[0][0])
        problems = self.exclusions('public static class M { static string S = "open; }')
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("the gate cannot read this file", problems[0])
        self.tearDown()
        self.setUp()
        problems = self.exclusions("[ExcludeFromCode\u200cCoverage]\npublic static class M { }")
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("the gate cannot read this file (a format character U+200C", problems[0])

    # #161 (Fable #133 finding 1): CRLF files are parsed directly without hiding exclusions, and lone CR / U+0085 /
    # U+2028 / U+2029 fail closed when read from disk.
    def test_crlf_files_still_flag_exclusions_and_clean_crlf_passes(self):
        clean_crlf = "namespace NOPE.Runtime.Core.Result\r\n{\r\n    public static class M\r\n    {\r\n        // normal\r\n        public static int F() => 1;\r\n    }\r\n}\r\n"
        self.add(self.RUNTIME, clean_crlf, meta=False)
        self.assertEqual(c.check_exclusions(self.root, "o/r", True)[0], [])

        seeded = (
            ("CRLF #line hidden after comment",
             "namespace N\r\n{\r\n    // note\r\n#line hidden\r\n    public static class M { }\r\n}\r\n",
             "#line hidden"),
            ("CRLF // Stryker disable all",
             "namespace N\r\n{\r\n    // Stryker disable all\r\n    public static class M { }\r\n}\r\n",
             "a Stryker comment"),
            ("CRLF //Strykerdisable all",
             "namespace N\r\n{\r\n    //Strykerdisable all\r\n    public static class M { }\r\n}\r\n",
             "a Stryker comment"),
            ("CRLF <auto-generated/>",
             "// <auto-generated/>\r\nnamespace N\r\n{\r\n    public static class M { }\r\n}\r\n",
             "<auto-generated>"),
            ("CRLF [ExcludeFromCodeCoverage]",
             "namespace N\r\n{\r\n    // note\r\n    [ExcludeFromCodeCoverage]\r\n    public static class M { }\r\n}\r\n",
             "ExcludeFromCodeCoverage"),
        )
        for name, src, needle in seeded:
            with self.subTest(case=name):
                self.tearDown()
                self.setUp()
                self.add(self.RUNTIME, src, meta=False)
                problems = c.check_exclusions(self.root, "o/r", True)[0]
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(needle, problems[0])

    def test_lone_cr_and_unicode_line_terminators_fail_closed_in_exclusions(self):
        for terminator in ("\r", "\x85", " ", " "):
            for payload in ("#line hidden", "[ExcludeFromCodeCoverage]", "// Stryker disable all"):
                with self.subTest(terminator=hex(ord(terminator)), payload=payload):
                    self.tearDown()
                    self.setUp()
                    src = "namespace N\n{\n    // note" + terminator + payload + "\n    public static class M { }\n}\n"
                    self.add(self.RUNTIME, src, meta=False)
                    problems = c.check_exclusions(self.root, "o/r", True)[0]
                    self.assertEqual(len(problems), 1, problems)
                    self.assertIn("the gate cannot read this file (a line terminator U+{:04X}".format(ord(terminator)),
                                  problems[0])

    # #150/#161: #if UNITY_5_3_OR_NEWER in runtime files is allowed only for exact paths in
    # BuildRegions.UnityRegionAllowedFiles, and never around public declarations.
    def test_unity_only_regions_must_be_allowlisted_in_build_regions(self):
        build_regions = (
            "namespace NOPE.Tools.ApiCoverage\n{\n    internal static class BuildRegions\n    {\n"
            '        public static readonly IReadOnlyList<string> UnityRegionAllowedFiles = new[]\n'
            '        {\n            "Maybe/Maybe.Alive.cs",\n        };\n'
            '        private static readonly Regex PublicModifier = new Regex(@"\\bpublic\\b", RegexOptions.Compiled);\n'
            "        public static void OfLines(string name) { if (!IsUnityRegionAllowed(name) || PublicModifier.IsMatch(name)) { } }\n"
            "        internal static bool IsUnityRegionAllowed(string name) { return string.Equals(name, UnityRegionAllowedFiles[0]); }\n"
            "    }\n}\n"
        )
        self.add(c.BUILD_REGIONS, build_regions, meta=False)
        self.add("Packages/Unity-NOPE/Runtime/Core/Maybe/Maybe.Alive.cs",
                 '#if UNITY_5_3_OR_NEWER\n// public comment\nnamespace N { internal static class A { const string S = "public"; } }\n#endif\n',
                 meta=False)
        # Comment mentioning UNITY_5_3_OR_NEWER on a #if NOPE_UNITASK line is not a Unity region.
        self.add(self.RUNTIME, "#if NOPE_UNITASK // not UNITY_5_3_OR_NEWER\nnamespace N { }\n#endif\n", meta=False)
        problems, report = c.check_exclusions(self.root, "o/r", True)
        self.assertEqual(problems, [])
        self.assertTrue(any("1 Unity-only allowlisted in BuildRegions.cs" in line for line in report), report)

        # An unlisted runtime file using #if UNITY_5_3_OR_NEWER fails.
        self.add(self.RUNTIME, "#if UNITY_5_3_OR_NEWER\nnamespace N { }\n#endif\n", meta=False)
        problems = c.check_exclusions(self.root, "o/r", True)[0]
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("not allowlisted in BuildRegions.UnityRegionAllowedFiles", problems[0])

        # Exact-path check: a file matching only by suffix (Result/Maybe/Maybe.Alive.cs) is rejected.
        self.add(self.RUNTIME, "namespace N { }\n", meta=False)
        self.add("Packages/Unity-NOPE/Runtime/Core/Result/Maybe/Maybe.Alive.cs",
                 "#if UNITY_5_3_OR_NEWER\nnamespace N { internal static class B { } }\n#endif\n", meta=False)
        problems = c.check_exclusions(self.root, "o/r", True)[0]
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("not allowlisted in BuildRegions.UnityRegionAllowedFiles", problems[0])

        # A public declaration inside #if UNITY_5_3_OR_NEWER fails even in an allowlisted file.
        self.add("Packages/Unity-NOPE/Runtime/Core/Result/Maybe/Maybe.Alive.cs", "namespace N { }\n", meta=False)
        self.add("Packages/Unity-NOPE/Runtime/Core/Maybe/Maybe.Alive.cs",
                 "#if UNITY_5_3_OR_NEWER\nnamespace N { public static class A { } }\n#endif\n", meta=False)
        problems = c.check_exclusions(self.root, "o/r", True)[0]
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("a `public` declaration inside `#if UNITY_5_3_OR_NEWER`", problems[0])

        # An allowlisted Unity-only file still cannot use #line hidden or Stryker disable comments.
        self.add("Packages/Unity-NOPE/Runtime/Core/Maybe/Maybe.Alive.cs",
                 "#if UNITY_5_3_OR_NEWER\n// Stryker disable all\nnamespace N { }\n#endif\n", meta=False)
        problems = c.check_exclusions(self.root, "o/r", True)[0]
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("a Stryker comment", problems[0])

        # Weakened or unreadable BuildRegions.cs fails closed.
        self.add("Packages/Unity-NOPE/Runtime/Core/Maybe/Maybe.Alive.cs", "namespace N { }\n", meta=False)
        self.add(c.BUILD_REGIONS, build_regions.replace(r'@"\bpublic\b"', r'@"\bpublic_never\b"'), meta=False)
        problems = c.check_exclusions(self.root, "o/r", True)[0]
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("PublicModifier regex must be exactly", problems[0])
        self.add(c.BUILD_REGIONS, "namespace N { class BuildRegions { } }\n", meta=False)
        problems = c.check_exclusions(self.root, "o/r", True)[0]
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("UnityRegionAllowedFiles declaration is missing", problems[0])

    # #255 delta 4 B1 and #279: the SuppressMessage scan reads every tracked *.cs file, docs/ included (a docs/ file it
    # cannot parse, such as CallSites.cs, is read as text), and catches the reviewer's seeded $(MSBuildProjectDirectory)
    # Compile case in NOPE.BannedApis.targets.
    def test_suppress_message_scan_reads_docs_and_catches_seeded_targets_case(self):
        self.add("Assets/Tests/Suite/A.cs", SOURCE.format(body="[Test]\npublic void Ok() { }"))
        self.add("dotnet/build/BannedSymbols.txt", "T:System.Random;use Rng\n", meta=False)
        banned_targets = (
            '<Project>\n  <ItemGroup>\n'
            '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" PrivateAssets="all" />\n'
            '    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" />\n'
            '  </ItemGroup>\n</Project>\n'
        )
        self.add("dotnet/build/NOPE.BannedApis.targets", banned_targets, meta=False)
        self.add("dotnet/build/NOPE.Suite.targets",
                 '<Project>\n  <Import Project="NOPE.BannedApis.targets" />\n</Project>\n', meta=False)
        self.add("dotnet/tests/NOPE.TestKit/NOPE.TestKit.csproj",
                 '<Project Sdk="Microsoft.NET.Sdk">\n  <Import Project="../../build/NOPE.BannedApis.targets" />\n</Project>\n',
                 meta=False)

        # Uncompiled docs/ templates that are not C# (CallSites.cs with $Sites placeholders) stay green.
        suppress = (
            'using System.Diagnostics.CodeAnalysis;\n'
            '[assembly: SuppressMessage("ApiDesign", "RS0030", Scope = "namespaceanddescendants", Target = "~N:NOPE.TestKit")]\n'
        )
        self.add("docs/design/experiments/NopeAudit/probes/async-state/Sites/CallSites.cs",
                 "$Using\nstatic class CallSites { $Sites }\n", meta=False)
        self.assertEqual(c.check_shape(self.root), [])

        # #279: a docs/ file the gate can read is scanned like any other, since a build file could compile it into the
        # suite (`<NopeSuiteDir>Suite/;$(RepoRoot)docs/kit/</NopeSuiteDir>`); one it cannot read fails on the text
        # RS0030 or SuppressMessage.
        for path, content, needle in (
            ("docs/kit/SuiteNotes.cs", suppress, 'SuppressMessage(... "RS0030" ...)'),
            ("docs/kit/Escaped.cs", suppress.replace('"RS0030"', '"\\u0052S0030"'), "escape sequence"),
            ("docs/kit/Template.cs", "$Using\n[assembly: SuppressMessage(\"ApiDesign\", $Id)]\n", "`SuppressMessage`"),
            ("docs/kit/Template2.cs", "$Using\n// turns rs0030 off\n", "`rs0030`"),
            # Review of PR #304: a lone CR keeps the lexer out, and C# escapes spell the names; the compiler reads them.
            ("docs/kit/LoneCr.cs", 'using System;\r[assembly: System.Diagnostics.CodeAnalysis.Suppress\\u004dessage('
                                   '"ApiDesign", "\\u0052S0030")]\n', "`SuppressMessage`"),
            ("docs/kit/LoneCrHex.cs", 'using System;\r[assembly: S("ApiDesign", "\\x52S0030")]\n', "`RS0030`"),
        ):
            with self.subTest(path=path):
                self.add(path, content, meta=False)
                problems = c.check_shape(self.root)
                self.assertEqual(len(problems), 1, problems)
                self.assertTrue(problems[0].startswith(path + ":2: "), problems)
                self.assertIn(needle, problems[0])
                os.remove(os.path.join(self.root, path))
                subprocess.run(["git", "-C", self.root, "rm", "-q", "--cached", path], check=True)
        self.assertEqual(c.check_shape(self.root), [])

        # Reviewer's exact seeded case (red on ce40817, green now): NOPE.BannedApis.targets adds a Compile via
        # $(MSBuildProjectDirectory)/../../Assets/Tests/TestKit/KitSuppressions.cs pointing to dotnet/Assets/...
        self.add("dotnet/build/NOPE.BannedApis.targets",
                 banned_targets.replace(
                     "</Project>",
                     '  <ItemGroup>\n'
                     '    <Compile Include="$(MSBuildProjectDirectory)/../../Assets/Tests/TestKit/KitSuppressions.cs"'
                     ' Link="TestKit/KitSuppressions.cs" />\n'
                     '  </ItemGroup>\n</Project>\n'),
                 meta=False)
        self.add("dotnet/Assets/Tests/TestKit/KitSuppressions.cs",
                 '[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage("ApiDesign", "RS0030", '
                 'Scope = "namespaceanddescendants", Target = "~N:NOPE.TestKit")]\n',
                 meta=False)
        problems = c.check_shape(self.root)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("dotnet/Assets/Tests/TestKit/KitSuppressions.cs:1: SuppressMessage", problems[0])

        # SuppressMessage anywhere else under dotnet/ or Assets/ is also flagged regardless of build-file wiring.
        subprocess.run(["git", "-C", self.root, "rm", "-qf", "dotnet/Assets/Tests/TestKit/KitSuppressions.cs"], check=True)
        for rel, meta in (
            ("dotnet/build/SuiteSuppressions.cs", False),
            ("dotnet/tests/NOPE.Tests/Shims/Suppressed.cs", False),
            ("Assets/Tests/Regression/Suppressed.cs", True),
        ):
            with self.subTest(rel=rel):
                self.add(rel, suppress, meta=meta)
                problems = c.check_shape(self.root)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(rel + ":2: SuppressMessage", problems[0])
                to_rm = [rel] + ([rel + ".meta"] if meta else [])
                subprocess.run(["git", "-C", self.root, "rm", "-qf"] + to_rm, check=True)


class LinqTests(Repo):
    RUNTIME = "Packages/Unity-NOPE/Runtime/Core/Result/Combine.cs"

    def linq(self, code):
        self.add(self.RUNTIME, code, meta=False)
        return c.check_linq(self.root)[0]

    def test_a_runtime_without_linq_passes_and_so_do_comments_and_strings(self):
        self.assertEqual(self.linq('using System;\n// no System.Linq here (#100)\n/* using System.Linq; */\n'
                                   'namespace N\n{\n    public static class M\n    {\n'
                                   '        static string S = "System.Linq";\n        static string T = @"using System.Linq;";\n'
                                   '        static int[] Values(int[] a) { var v = new int[a.Length]; for (var i = 0; i < a.Length; i++) { v[i] = a[i]; } return v; }\n'
                                   '    }\n}\n'), [])

    # The code #100 removed: CombineValues(params) ended with results.Select(r => r.Value).ToArray().
    def test_every_way_of_naming_linq_fails(self):
        for code in ("using System.Linq;\nnamespace N { }",
                     "using static System.Linq.Enumerable;\nnamespace N { }",
                     "using E = System.Linq.Enumerable;\nnamespace N { }",
                     "using   System .\n  Linq ;\nnamespace N { }",
                     "using @System.@Linq;\nnamespace N { }",
                     "#if NOPE_UNITASK\nusing System.Linq;\n#endif\nnamespace N { }",
                     "namespace N { static class M { static int[] F(int[] a) => System.Linq.Enumerable.ToArray(a); } }",
                     "namespace N { static class M { static int[] F(int[] a) => global::System.Linq.Enumerable.ToArray(a); } }",
                     "namespace System.X { static class M { static int[] F(int[] a) => Linq.Enumerable.ToArray(a); } }",
                     "namespace N { static class M { static string F(int[] a) => $\"{System.Linq.Enumerable.Count(a)}\"; } }"):
            with self.subTest(code=code):
                problems = self.linq(code)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("Combine.cs:", problems[0])
                self.assertIn("System.Linq in the runtime (#100)", problems[0])
        problems = self.linq("using System.Linq;\nnamespace N\n{\n    using System.Linq;\n}\n")
        self.assertEqual([p.split(" ", 1)[0] for p in problems],
                         ["Packages/Unity-NOPE/Runtime/Core/Result/Combine.cs:1:", "Packages/Unity-NOPE/Runtime/Core/Result/Combine.cs:4:"])

    def test_only_the_runtime_is_checked(self):
        self.add("Packages/Unity-NOPE/Runtime/Core/Unit.cs", "namespace N { }", meta=False)
        self.add("Assets/Tests/Suite/Combine/T.cs", "using System.Linq;", meta=False)
        self.add("Packages/Unity-NOPE/Editor/E.cs", "using System.Linq;", meta=False)
        self.assertEqual(c.check_linq(self.root)[0], [])

    def test_an_unreadable_runtime_file_or_no_runtime_fails(self):
        self.assertIn("the gate checked nothing", c.check_linq(self.root)[0][0])
        problems = self.linq("namespace N { static class M { static int F() => System.Li\\u006eq.Enumerable.Count(new int[0]); } }")
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("the gate cannot read this file", problems[0])
        self.tearDown()
        self.setUp()
        problems = self.linq("using System.L\u200cinq;\nnamespace N { }")
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("the gate cannot read this file (a format character U+200C", problems[0])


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


    def test_no_file_fails(self):
        problems = self.meta()
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("the gate checked nothing", problems[0])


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
            self.add("Packages/Unity-NOPE/Runtime/Core/Unit.cs", "namespace N { }", meta=False)
            self.assertEqual(c.main(["linq", "--root", self.root]), 0)
            self.add("Assets/Tests/Suite/B.cs", SOURCE.format(body="[Test, Ignore(\"later\")]\npublic async Task Y() { }"),
                     meta=False)
            self.add("Packages/Unity-NOPE/Runtime/Core/Unit.cs", "using System.Linq;\nnamespace N { }", meta=False)
            self.assertEqual(c.main(["shape", "--root", self.root]), 1)
            self.assertEqual(c.main(["meta", "--root", self.root]), 1)
            self.assertEqual(c.main(["skips", "--root", self.root, "--offline"]), 1)
            self.assertEqual(c.main(["linq", "--root", self.root]), 1)
        with contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as e:
            c.main(["nonsense"])
        self.assertEqual(e.exception.code, 2)


if __name__ == "__main__":
    unittest.main()
