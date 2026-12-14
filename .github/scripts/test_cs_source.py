#!/usr/bin/env python3
"""Unit tests for cs_source.py, the C# reader of gates 7 and 8. Run: python3 .github/scripts/test_cs_source.py"""
import json
import os
import subprocess
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cs_source as cs  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))


def members(text):
    declarations, _ = cs.parse(text)
    return {d.name: d for d in cs.walk(declarations) if d.kind == "member"}


class LexerTests(unittest.TestCase):
    def strings(self, text):
        return [t.value for t in cs.all_tokens(cs.lex(text)[0]) if t.kind == "string"]

    def test_string_literals(self):
        # The value is the source text between the delimiters, without the holes (escapes are not decoded).
        self.assertEqual(self.strings(r'a("x\"y"); b(@"p""q"); c($"r{d("s")}t"); e($@"{{u}}{f}""v");'),
                         ['x\\"y', 'p""q', "rt", "s", '{{u}}""v'])

    def test_linker_roots_are_code_tokens_only(self):
        # #83, #224: the names release.py package-check and the code-size gate refuse. A comment or a string is not a
        # root; the code of an interpolation hole is, and so is a name with its Attribute suffix.
        text = ('// [Preserve]\n[Preserve] class A {\n  string s = "DynamicDependency";\n'
                '  string t = $"{nameof(RequireDerivedAttribute)}";\n'
                '  [UnityEngine.Scripting.AlwaysLinkAssembly] void M() { }\n}\nclass B : IUnityLinkerProcessor { }\n')
        self.assertEqual(cs.linker_roots(text), [(2, "Preserve"), (4, "RequireDerivedAttribute"),
                                                 (5, "AlwaysLinkAssembly"), (7, "IUnityLinkerProcessor")])
        self.assertIn("RuntimeInitializeOnLoadMethodAttribute", cs.LINKER_ROOT_NAMES)
        self.assertNotIn("Attribute", cs.LINKER_ROOT_NAMES)
        with self.assertRaises(cs.CsSyntaxError):
            cs.linker_roots("class A { [Preserve void M() { } }")

    def test_interpolation_holes_are_code(self):
        tokens = cs.lex('var s = $"{a,5:F2} and {b ? "y" : "n"} and {(c ? 1 : 2)}";')[0]
        hole_idents = [t.text for t in cs.all_tokens(tokens) if t.kind == "ident"]
        self.assertEqual(hole_idents, ["var", "s", "a", "b", "c"])

    def test_raw_strings(self):
        text = 'var a = """\n  x " "" y\n  """; var b = $$"""{{n}} {x} """; var c = """one " line"""; var d = 1;'
        tokens = cs.all_tokens(cs.lex(text)[0])
        self.assertEqual([t.text for t in tokens if t.kind == "ident"], ["var", "a", "var", "b", "n", "var", "c", "var", "d"])

    def test_char_literals_and_comments(self):
        code = cs.code_view("x('\"'); y('\\''); // z(\n/* w( */ v();")
        self.assertEqual(code.split(), ["x('", "');", "y('", "');", "v();"])

    def test_directives_are_trivia(self):
        tokens, lexer = cs.lex("#if A\nint x;\n#else\nlong x;\n#endif\n  #pragma warning disable X\nint y;")
        self.assertEqual([t.text for t in tokens], ["int", "x", ";", "long", "x", ";", "int", "y", ";"])
        self.assertEqual(lexer.line(tokens[-1].start), 7)

    def test_what_it_cannot_read_raises_with_the_line(self):
        for text, line in (('a();\nvar s = "x;\nb();', 2), ("a(\n]", 2), ("{\n{\n}", 1), ("a ` b", 1),
                           ('var s = $"{a";', 1), ('var s = """x"";', 1), ("char c = 'ab';", 1)):
            with self.subTest(text=text), self.assertRaises(cs.CsSyntaxError) as e:
                cs.lex(text)
            self.assertEqual(e.exception.line, line, text)

    def test_a_line_terminator_other_than_a_line_feed_raises(self):
        # Neon on PR #180 (finding 4): Roslyn ends a // comment at U+2028, so the pragma after it is a pragma; here it was a
        # comment. A lone "\r" reaches the reader only from a caller that did not read the file in text mode.
        for terminator in ("\u2028", "\u2029", "\x85", "\r"):
            for text in ("a();\n// note" + terminator + "#pragma warning disable RS0030\nb();",
                         'a();\nvar s = @"x' + terminator + 'y";', "a();\n/* x" + terminator + " */ b();"):
                with self.subTest(terminator=hex(ord(terminator)), text=text):
                    for read in (cs.lex, cs.code_view, cs.parse):
                        with self.assertRaises(cs.CsSyntaxError) as e:
                            read(text)
                        self.assertEqual(e.exception.line, 2)
                        self.assertIn("a line terminator U+{:04X}".format(ord(terminator)), e.exception.reason)
        self.assertEqual([t.text for t in cs.lex("a();\r\nb();\n")[0]], ["a", "(", ")", ";", "b", "(", ")", ";"])

    def test_format_characters_fail_closed_outside_strings_and_comments(self):
        # #181 (PR #190 review finding 2): C# section 6.4.3 ignores Unicode category Cf characters inside identifiers
        # (so `using System.L<U+200C>inq;` binds System.Linq), which would hide names from every gate built on cs_source.
        for ch in ("\u200c", "\u200d", "\u00ad", "\u200b", "\ufeff"):
            cases = (
                ("a();\nusing System.L" + ch + "inq;\n", 2),
                ("a();\nTask.R" + ch + "un(() => { });\n", 2),
                ('a();\nvar s = $"{Task.R' + ch + 'un()}";\n', 2),
                ("a();\nvoid @M" + ch + "() { }\n", 2),
                ("a();\n#pragma warning disable RS" + ch + "0030\nb();\n", 2),
            )
            for text, line in cases:
                with self.subTest(ch=hex(ord(ch)), text=text):
                    for read in (cs.lex, cs.code_view, cs.parse, cs.linker_roots, cs.member_spans):
                        with self.assertRaises(cs.CsSyntaxError) as e:
                            read(text)
                        self.assertEqual(e.exception.line, line)
                        self.assertIn("a format character U+{:04X}".format(ord(ch)), e.exception.reason)
        # A leading UTF-8 BOM and Cf characters inside string/char literals or comments are accepted
        # (AdapterAllocationTests.cs tests JSON with a leading U+FEFF inside a string literal).
        ok = '\ufeff// note \u200c\nclass C { const string S = "\ufeff{\\"a\\":1}"; string T = "\u200c\u200d"; char U = \'\u200c\'; }\n'
        self.assertEqual([t.text for t in cs.lex(ok)[0][:2]], ["class", "C"])
        cs.parse(ok)
        cs.code_view(ok)
        cs.member_spans(ok)


class ParserTests(unittest.TestCase):
    def test_declarations_and_their_shapes(self):
        found = members("""
using System;
using static NUnit.Framework.Assert;
namespace N;
[assembly: System.Reflection.AssemblyMetadata("a", "b")]
public sealed partial class T<TValue> : Base, IFace where TValue : class
{
    public T(int a) : base(a) { }
    public int P { get; set; } = 3;
    public int Q => 1;
    private readonly int[] f = { 1, 2 };
    public event Action E;
    public static T<TValue> operator +(T<TValue> a, T<TValue> b) => a;
    [Test, Category("x")]
    public async global::System.Threading.Tasks.Task<(int, string)> M<TOther>(TOther o) where TOther : struct
    {
        void Local() { }
        Local();
        await Task.Yield();
    }
    public System.Collections.Generic.IEnumerable<int> Iter() { yield break; }
    enum Kind { A = 1, B }
    public record R(int X);
    public struct S { public void Inner() { } }
}
""")
        self.assertIn("M", found)
        m = found["M"]
        self.assertTrue(m.is_method)
        self.assertEqual(m.modifiers, ["public", "async"])
        self.assertEqual("".join(t.text for t in m.return_type), "global::System.Threading.Tasks.Task<(int,string)>")
        self.assertEqual([a.name for a in m.attributes], ["Test", "Category"])
        self.assertTrue(found["Iter"].is_method)
        self.assertTrue(found["Inner"].is_method)
        self.assertNotIn("Local", found)  # bodies are delimited, not parsed
        self.assertFalse(found.get("P") is not None and found["P"].is_method)

    def test_attribute_targets_names_and_arguments(self):
        declarations, _ = cs.parse("""
class C
{
    [method: NUnit.Framework.TestAttribute]
    [global::NUnit.Framework.TestCase(new[] { 1, 2 }, "a]", Ignore = "x #1", Explicit = false)]
    [return: NotNull]
    public int M(int[] a, string b) => 0;
}
""")
        m = [d for d in cs.walk(declarations) if d.name == "M"][0]
        self.assertEqual([(a.target, a.name) for a in m.attributes],
                         [("method", "Test"), (None, "TestCase"), ("return", "NotNull")])
        args = m.attributes[1].args
        self.assertEqual([name for name, _ in args], [None, None, "Ignore", "Explicit"])
        self.assertEqual(cs.string_text(args[2][1]), "x #1")
        self.assertEqual([t.text for t in args[3][1]], ["false"])

    def test_a_directive_between_an_attribute_and_its_method(self):
        found = members("class C {\n[Test]\n#if A\n#pragma warning disable CS1998\npublic async Task M() { }\n#endif\n}")
        self.assertEqual([a.name for a in found["M"].attributes], ["Test"])

    def test_full_names_of_members(self):
        text = """
namespace A.B
{
    public sealed class Outer
    {
        [UnityTest] public IEnumerator M() { yield break; }
        private sealed class Inner { public void N() { } }
    }
    public record class R(int X) { public void P() { } }
}
namespace C { namespace D { struct S { void Q() { } } } }
"""
        declarations, _ = cs.parse(text)
        names = sorted("{}.{}".format(holder, d.name) for d, holder in cs.qualified(declarations) if d.is_method)
        self.assertEqual(names, ["A.B.Outer+Inner.N", "A.B.Outer.M", "A.B.R.P", "C.D.S.Q"])
        declarations, _ = cs.parse("namespace E.F;\nclass G { void H() { } }")
        self.assertEqual([(h, d.name) for d, h in cs.qualified(declarations)], [("E.F.G", "H")])

    def test_what_it_cannot_read_raises(self):
        for text in ("class C { void M() { } } }", "class C { [Test public void M() { } }",
                     "class C { void M() { }", "namespace N { class C { } "):
            with self.subTest(text=text), self.assertRaises(cs.CsSyntaxError):
                cs.parse(text)

    def test_every_source_the_gates_read_parses(self):
        # The gates fail on a source they cannot read; this names the file here first.
        out = subprocess.run(["git", "-C", ROOT, "ls-files", "-z", "--", "Assets/Tests/", "dotnet/tests/", "dotnet/tools/"],
                             check=True, capture_output=True).stdout.decode("utf-8")
        files = [p for p in out.split("\0") if p.endswith(".cs")]
        self.assertGreater(len(files), 100)
        for rel in files:
            with open(os.path.join(ROOT, rel), encoding="utf-8-sig") as fh:
                text = fh.read()
            with self.subTest(file=rel):
                cs.parse(text)
                cs.code_view(text)

    def test_parse_types_accepts_split_member_headers_and_still_rejects_invalid_syntax(self):
        # #299: gate 7 scans type declarations across every tracked source using parse_types(), which accepts
        # #if/#else split method signatures (as in Runtime fast-path files) while failing closed on syntax errors.
        split = """
namespace N
{
    public sealed class Outer : BaseType
    {
#if FAST
        public static int Op(int x)
#else
        public static async Task<int> Op(int x)
#endif
        {
            return x;
        }

        public sealed class Nested : InnerBase { }
    }
}
"""
        with self.assertRaises(cs.CsSyntaxError):
            cs.parse(split)
        declarations, _ = cs.parse_types(split)
        types = [d.name for d in cs.walk(declarations) if d.kind == "type"]
        self.assertEqual(types, ["Outer", "Nested"])
        for bad in ("class C { void M() { } } }", "class C { void M() { }", "class C\r{ }"):
            with self.subTest(bad=bad), self.assertRaises(cs.CsSyntaxError):
                cs.parse_types(bad)


class MemberSpansTests(unittest.TestCase):
    def snippets(self, text):
        spans, _ = cs.member_spans(text)
        return [text[a:b] for a, b in spans]

    def test_delimits_methods_properties_expression_bodies_and_nested_types(self):
        text = """
namespace N
{
    public class Outer<T> where T : class
    {
        public int First(int x) where T : struct
        {
            return x + 1;
        }

        public int Expr(int x) => x switch
        {
            1 => 10,
            _ => 20,
        };

        public int Prop { get; } = 42;

        private sealed class Inner
        {
            public void InnerMethod() { }
        }
    }
}
"""
        parts = self.snippets(text)
        self.assertEqual(len(parts), 4)
        self.assertTrue(parts[0].startswith("public int First") and parts[0].endswith("}"))
        self.assertTrue(parts[1].startswith("public int Expr") and parts[1].endswith("};"))
        self.assertEqual(parts[2], "public int Prop { get; } = 42;")
        self.assertEqual(parts[3], "public void InnerMethod() { }")

    def test_ignores_braces_in_strings_chars_and_comments(self):
        text = '''
class C
{
    string First()
    {
        var a = "}";
        var b = @"}""}";
        var c = $"{1} }}";
        var d = """
            } } }
            """;
        var e = '}';
        // }
        /* } */
        return a;
    }

    string Second()
    {
        return "other";
    }
}
'''
        parts = self.snippets(text)
        self.assertEqual(len(parts), 2)
        self.assertIn("return a;", parts[0])
        self.assertNotIn("Second", parts[0])
        self.assertIn('return "other";', parts[1])

    def test_keeps_fastpath_split_signature_as_one_member(self):
        text = """
class Ext
{
#if FAST
    public static int Op(int x)
    {
        if (x > 0) return x;
        return OpCore(x);
    }

    private static int OpCore(int x)
#else
    public static int Op(int x)
#endif
    {
        return x + 1;
    }
}
"""
        parts = self.snippets(text)
        self.assertEqual(len(parts), 2)
        self.assertIn("return OpCore(x);", parts[0])
        self.assertNotIn("return x + 1;", parts[0])
        self.assertIn("OpCore", parts[1])
        self.assertIn("return x + 1;", parts[1])

    def test_cli_member_spans_converts_utf16_offsets_and_reports_errors(self):
        # A non-BMP character (U+1F600, 2 UTF-16 code units) before a method shifts UTF-16 offsets by +1.
        src_utf16 = "// \U0001f600\nclass C { int M() { return 1; } }\n"
        src_bad = "class C { int M() { "
        script = os.path.join(os.path.dirname(os.path.abspath(__file__)), "cs_source.py")
        proc = subprocess.run(
            [sys.executable, "-B", script, "--member-spans"],
            input=json.dumps([src_utf16, src_bad]).encode("utf-8"),
            capture_output=True,
            check=True,
        )
        result = json.loads(proc.stdout.decode("utf-8"))
        self.assertEqual(len(result), 2)
        self.assertNotIn("error", result[0])
        # Encode as UTF-16LE (2 bytes per code unit) to verify exact UTF-16 slicing.
        raw_u16 = src_utf16.encode("utf-16-le")
        a, b = result[0]["spans"][0]
        self.assertEqual(raw_u16[2 * a:2 * b].decode("utf-16-le"), "int M() { return 1; }")
        ta, tb = result[0]["trivia"][0]
        self.assertEqual(raw_u16[2 * ta:2 * tb].decode("utf-16-le"), "// \U0001f600")
        self.assertIn("error", result[1])
        self.assertIn("line 1:", result[1]["error"])

    def test_every_runtime_and_analyzer_source_has_member_spans(self):
        out = subprocess.run(
            ["git", "-C", ROOT, "ls-files", "-z", "--", "Packages/Unity-NOPE/Runtime/", "dotnet/src/NOPE.Analyzers/"],
            check=True,
            capture_output=True,
        ).stdout.decode("utf-8")
        files = [p for p in out.split("\0") if p.endswith(".cs")]
        self.assertGreater(len(files), 40)
        for rel in files:
            with open(os.path.join(ROOT, rel), encoding="utf-8-sig") as fh:
                text = fh.read()
            with self.subTest(file=rel):
                cs.member_spans(text)

    def test_member_spans_agrees_with_parse_on_every_source_parse_accepts(self):
        # N4 (#234 review): member_spans() and parse() share the same declaration-delimiting rules except
        # that member_spans() allows #82 split headers and includes property initializers (`{ get; } = ...;`).
        out = subprocess.run(
            ["git", "-C", ROOT, "ls-files", "-z", "--",
             "Packages/Unity-NOPE/Runtime/", "dotnet/src/NOPE.Analyzers/", "Assets/Tests/"],
            check=True,
            capture_output=True,
        ).stdout.decode("utf-8")
        files = [p for p in out.split("\0") if p.endswith(".cs")]
        compared = 0
        for rel in files:
            with open(os.path.join(ROOT, rel), encoding="utf-8-sig") as fh:
                text = fh.read()
            try:
                declarations, parser = cs.parse(text)
            except cs.CsSyntaxError:
                continue
            compared += 1
            tokens = parser.tokens
            expected = []
            for decl in cs.walk(declarations):
                if decl.kind == "assembly":
                    continue
                is_enum = decl.kind == "type" and any(tokens[x].is_("enum") for x in range(*decl.header))
                if decl.kind == "type" and not is_enum and decl.body is not None:
                    continue
                # Include leading attribute brackets just as member_spans() does.
                start_tok = decl.header[0]
                if decl.attributes:
                    k = start_tok
                    while k > 0 and tokens[k - 1].is_("]"):
                        # Find the matching '[' of this attribute section.
                        open_bracket = next(o for o, c in parser.match.items() if c == k - 1)
                        k = open_bracket
                    start_tok = k
                if decl.body is not None:
                    end_idx = decl.body[1]
                    if not is_enum and tokens[end_idx].is_("}") and end_idx + 1 < len(tokens) and tokens[end_idx + 1].is_("="):
                        end_idx = parser.skip_to_semicolon(end_idx + 1, len(tokens))
                    end_pos = tokens[end_idx].end
                else:
                    end_pos = tokens[decl.header[1]].end
                expected.append((tokens[start_tok].start, end_pos))
            actual, _ = cs.member_spans(text)
            with self.subTest(file=rel):
                self.assertEqual(actual, expected)
        self.assertGreater(compared, 180)


if __name__ == "__main__":
    unittest.main()
