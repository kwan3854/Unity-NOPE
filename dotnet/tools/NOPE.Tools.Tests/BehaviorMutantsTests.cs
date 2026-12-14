using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NOPE.Tools.ApiCoverage;
using NOPE.Tools.BehaviorMutants;
using NUnit.Framework;

namespace NOPE.Tools.Tests
{
    public sealed class BehaviorMutantsTests
    {
        private const string Source =
            "class C\n"
            + "{\n"
            + "    int First(int x)\n"
            + "    {\n"
            + "        return x + 1;\n"
            + "    }\n"
            + "\n"
            + "    int Second(int x,\n"
            + "               int y)\n"
            + "    {\n"
            + "        return x + 1;\n"
            + "    }\n"
            + "}\n";

        [Test]
        public void Apply_WithoutAnAnchor_RequiresUniqueMatchOrOccurrence()
        {
            var ambiguous = Assert.Throws<PatchException>(() => Patch.Apply(Source, string.Empty, "return x + 1;", "return x;"));
            Assert.That(ambiguous.Message, Does.Contain("occurs 2 times in the file"));

            var mutated = Patch.Apply(Source, string.Empty, "return x + 1;", "return x;", out var position, occurrence: 1);

            Assert.That(mutated, Is.EqualTo(Source.Remove(Source.IndexOf("return x + 1;", StringComparison.Ordinal), 13).Insert(Source.IndexOf("return x + 1;", StringComparison.Ordinal), "return x;")));
            Assert.That(position, Is.EqualTo(Source.IndexOf("return x + 1;", StringComparison.Ordinal)));
        }

        [Test]
        public void Apply_WithAnAnchor_ReplacesInsideTheAnchoredMember()
        {
            var mutated = Patch.Apply(Source, "int Second(int x, int y)", "return x + 1;", "return y;", out var position);

            Assert.That(position, Is.EqualTo(Source.LastIndexOf("return x + 1;", StringComparison.Ordinal)));
            Assert.That(mutated, Does.Contain("int y)\n    {\n        return y;\n"));
            Assert.That(mutated, Does.Contain("int First(int x)\n    {\n        return x + 1;\n"), "the first overload is untouched");
        }

        [Test]
        public void Apply_WhenTextOccursOnlyAfterTheAnchoredMember_Fails()
        {
            const string source =
                "class C\n"
                + "{\n"
                + "    int First(int x)\n"
                + "    {\n"
                + "        return x + 2;\n"
                + "    }\n"
                + "\n"
                + "    int Second(int x)\n"
                + "    {\n"
                + "        return x + 1;\n"
                + "    }\n"
                + "}\n";

            var error = Assert.Throws<PatchException>(() => Patch.Apply(source, "int First(int x)", "return x + 1;", "return 0;"));

            Assert.That(error.Message, Is.EqualTo("text to replace not found inside the anchored member (only outside it): return x + 1;"));
        }

        [Test]
        public void Apply_WhenTextOccursTwiceInsideTheMember_FailsWithoutOccurrence_AndPassesWithOccurrence()
        {
            const string source =
                "class C\n"
                + "{\n"
                + "    int First(int x)\n"
                + "    {\n"
                + "        if (x > 0) return x + 1;\n"
                + "        return x + 1;\n"
                + "    }\n"
                + "}\n";

            var ambiguous = Assert.Throws<PatchException>(() => Patch.Apply(source, "int First(int x)", "return x + 1;", "return 0;"));
            Assert.That(ambiguous.Message, Does.Contain("occurs 2 times inside the anchored member"));

            var first = Patch.Apply(source, "int First(int x)", "return x + 1;", "return 0;", out var firstPos, occurrence: 1);
            Assert.That(firstPos, Is.EqualTo(source.IndexOf("return x + 1;", StringComparison.Ordinal)));
            Assert.That(first, Does.Contain("if (x > 0) return 0;\n        return x + 1;"));

            var second = Patch.Apply(source, "int First(int x)", "return x + 1;", "return 0;", out var secondPos, occurrence: 2);
            Assert.That(secondPos, Is.EqualTo(source.LastIndexOf("return x + 1;", StringComparison.Ordinal)));
            Assert.That(second, Does.Contain("if (x > 0) return x + 1;\n        return 0;"));

            var outOfRange = Assert.Throws<PatchException>(() => Patch.Apply(source, "int First(int x)", "return x + 1;", "return 0;", occurrence: 3));
            Assert.That(outOfRange.Message, Does.Contain("occurrence 3 is out of range"));

            var zero = Assert.Throws<PatchException>(() => Patch.Apply(source, "int First(int x)", "return x + 1;", "return 0;", occurrence: 0));
            Assert.That(zero.Message, Does.Contain("occurrence must be 1 or greater"));
        }

        [Test]
        public void Apply_WithOccurrenceOnAUniqueMatch_Fails()
        {
            // B1 (#234 review): setting occurrence on a unique match would silence future duplicate-match errors.
            var anchored = Assert.Throws<PatchException>(() => Patch.Apply(Source, "int First(int x)", "return x + 1;", "return 0;", occurrence: 1));
            Assert.That(anchored.Message, Does.Contain("occurrence 1 is not needed"));

            const string single = "class C { int First(int x) { return x + 1; } }\n";
            var fileWide = Assert.Throws<PatchException>(() => Patch.Apply(single, string.Empty, "return x + 1;", "return 0;", occurrence: 1));
            Assert.That(fileWide.Message, Does.Contain("occurrence 1 is not needed"));
        }

        [Test]
        public void Apply_WhenMatchSpansDirectiveOrComment_Fails()
        {
            // B2 (#234 review): matching on blanked trivia must not let old or anchor straddle directives or comments.
            const string withDirective =
                "class C\n"
                + "{\n"
                + "    int M(int x)\n"
                + "    {\n"
                + "#if A\n"
                + "        x = 1;\n"
                + "#else\n"
                + "        x = 2;\n"
                + "#endif\n"
                + "        return x;\n"
                + "    }\n"
                + "}\n";

            var directiveError = Assert.Throws<PatchException>(() => Patch.Apply(withDirective, "int M(int x)", "x = 1; x = 2;", "x = 3;"));
            Assert.That(directiveError.Message, Is.EqualTo("text to replace spans a comment or preprocessor directive: x = 1; x = 2;"));

            const string withComment =
                "class C\n"
                + "{\n"
                + "    int M(int x)\n"
                + "    {\n"
                + "        x = 1; // keep\n"
                + "        x = 2;\n"
                + "        return x;\n"
                + "    }\n"
                + "}\n";

            var commentError = Assert.Throws<PatchException>(() => Patch.Apply(withComment, "int M(int x)", "x = 1; x = 2;", "x = 3;"));
            Assert.That(commentError.Message, Is.EqualTo("text to replace spans a comment or preprocessor directive: x = 1; x = 2;"));

            const string commentedHeader =
                "class C\n"
                + "{\n"
                + "    int /* keep */ M(int x)\n"
                + "    {\n"
                + "        return x + 1;\n"
                + "    }\n"
                + "}\n";

            var anchorError = Assert.Throws<PatchException>(() => Patch.Apply(commentedHeader, "int M(int x)", "return x + 1;", "return 0;"));
            Assert.That(anchorError.Message, Is.EqualTo("anchor spans a comment or preprocessor directive: int M(int x)"));
        }

        [Test]
        public void Apply_WhenStraddlingMatchOverlapsRealMatch_DoesNotHideRealMatch()
        {
            // D1 (#234 delta review): discarding a trivia-straddling match must resume from match.Index + 1 so
            // a self-repeating old or anchor cannot hide a real match that starts inside the discarded match.
            const string repeatedOld =
                "class C\n"
                + "{\n"
                + "    void M()\n"
                + "    {\n"
                + "        a();\n"
                + "        // c\n"
                + "        a(); a();\n"
                + "        b();\n"
                + "        a(); a();\n"
                + "    }\n"
                + "}\n";

            var ambiguousOld = Assert.Throws<PatchException>(() => Patch.Apply(repeatedOld, "void M()", "a(); a();", "c();"));
            Assert.That(ambiguousOld.Message, Does.Contain("occurs 2 times inside the anchored member"));

            var firstOld = Patch.Apply(repeatedOld, "void M()", "a(); a();", "c();", out var firstPos, occurrence: 1);
            Assert.That(firstPos, Is.EqualTo(repeatedOld.IndexOf("a(); a();", StringComparison.Ordinal)));
            Assert.That(firstOld, Does.Contain("// c\n        c();\n        b();\n        a(); a();"));

            var secondOld = Patch.Apply(repeatedOld, "void M()", "a(); a();", "c();", out var secondPos, occurrence: 2);
            Assert.That(secondPos, Is.EqualTo(repeatedOld.LastIndexOf("a(); a();", StringComparison.Ordinal)));
            Assert.That(secondOld, Does.Contain("// c\n        a(); a();\n        b();\n        c();"));

            const string repeatedAnchor =
                "class C\n"
                + "{\n"
                + "    void M()\n"
                + "    {\n"
                + "        a();\n"
                + "        // c\n"
                + "        a(); a();\n"
                + "        x();\n"
                + "    }\n"
                + "\n"
                + "    void N()\n"
                + "    {\n"
                + "        a(); a();\n"
                + "        y();\n"
                + "    }\n"
                + "}\n";

            var ambiguousAnchor = Assert.Throws<PatchException>(() => Patch.Apply(repeatedAnchor, "a(); a();", "y();", "z();"));
            Assert.That(ambiguousAnchor.Message, Is.EqualTo("anchor occurs 2 times in the file (narrow it to one member): a(); a();"));

            const string singleRealAnchor =
                "class C\n"
                + "{\n"
                + "    void M()\n"
                + "    {\n"
                + "        a();\n"
                + "        // c\n"
                + "        a(); a();\n"
                + "        x();\n"
                + "    }\n"
                + "}\n";

            var mutated = Patch.Apply(singleRealAnchor, "a(); a();", "x();", "z();");
            Assert.That(mutated, Does.Contain("a(); a();\n        z();"));
        }

        [Test]
        public void Apply_WhenValidMatchOverlapsValidMatch_FailsWithoutOccurrence()
        {
            // #245 review item 2: resuming at match.Index + 1 after valid matches catches overlapping ambiguity
            // for both old and anchor.
            const string overlapping =
                "class C\n"
                + "{\n"
                + "    void M()\n"
                + "    {\n"
                + "        a(); a(); a();\n"
                + "        x();\n"
                + "    }\n"
                + "}\n";

            var ambiguousOld = Assert.Throws<PatchException>(() => Patch.Apply(overlapping, "void M()", "a(); a();", "c();"));
            Assert.That(ambiguousOld.Message, Does.Contain("occurs 2 times inside the anchored member"));

            var first = Patch.Apply(overlapping, "void M()", "a(); a();", "c();", out var firstPos, occurrence: 1);
            Assert.That(firstPos, Is.EqualTo(overlapping.IndexOf("a(); a();", StringComparison.Ordinal)));
            Assert.That(first, Does.Contain("        c(); a();\n"));

            var second = Patch.Apply(overlapping, "void M()", "a(); a();", "c();", out var secondPos, occurrence: 2);
            Assert.That(secondPos, Is.EqualTo(overlapping.IndexOf("a(); a();", firstPos + 1, StringComparison.Ordinal)));
            Assert.That(second, Does.Contain("        a(); c();\n"));

            var ambiguousAnchor = Assert.Throws<PatchException>(() => Patch.Apply(overlapping, "a(); a();", "x();", "z();"));
            Assert.That(ambiguousAnchor.Message, Is.EqualTo("anchor occurs 2 times in the file (narrow it to one member): a(); a();"));
        }

        [Test]
        public void Apply_WhenAnchorMatchesMoreThanOnce_Fails()
        {
            // N1 (#234 review): an ambiguous anchor (such as a parameter list repeated in a fast-path #else) must fail.
            const string source =
                "class Ext\n"
                + "{\n"
                + "#if NOPE_SYNC_FAST_PATH\n"
                + "    public static int Op(int x)\n"
                + "    {\n"
                + "        return x;\n"
                + "    }\n"
                + "\n"
                + "    private static async int OpCore(int x)\n"
                + "#else\n"
                + "    public static async int Op(int x)\n"
                + "#endif\n"
                + "    {\n"
                + "        return x;\n"
                + "    }\n"
                + "}\n";

            var ambiguous = Assert.Throws<PatchException>(() => Patch.Apply(source, "Op(int x)", "return x;", "return 0;"));
            Assert.That(ambiguous.Message, Is.EqualTo("anchor occurs 2 times in the file (narrow it to one member): Op(int x)"));

            var narrowed = Patch.Apply(source, "public static int Op(int x)", "return x;", "return 0;");
            Assert.That(narrowed, Does.Contain("public static int Op(int x)\n    {\n        return 0;\n"));
        }

        [Test]
        public void Apply_WithNonBmpCharactersBeforeAndInsideMember_UsesExactUtf16Offsets()
        {
            // N-a (#234 delta review): pin exact UTF-16 spans and trivia blanking, and place old right against Target's
            // closing brace after 8 astral characters so code-point offsets fall short of old and fail both checks.
            const string before = "string Before() { return \"\U0001F600\U0001F600}\"; }";
            const string targetComment = "/* \U0001F600 */";
            const string target = "string Target() { var emoji = \"\U0001F600\U0001F600}\"; " + targetComment + " return emoji;}";
            const string after = "string After() { return \"after\"; }";
            const string source =
                "// \U0001F600\U0001F600\U0001F600 comment\n"
                + "class C\n"
                + "{\n"
                + "    " + before + "\n"
                + "    " + target + "\n"
                + "    " + after + "\n"
                + "}\n";

            var analysis = CsSource.Analyze(source);
            Assert.That(analysis.Error, Is.Null);
            Assert.That(analysis.MemberSpans.Count, Is.EqualTo(3));

            var expectedMembers = new[] { before, target, after };
            for (var i = 0; i < expectedMembers.Length; i++)
            {
                var expectedStart = source.IndexOf(expectedMembers[i], StringComparison.Ordinal);
                var expectedEnd = expectedStart + expectedMembers[i].Length;
                var span = analysis.MemberSpans[i];
                Assert.That(span.Start, Is.EqualTo(expectedStart), expectedMembers[i]);
                Assert.That(span.End, Is.EqualTo(expectedEnd), expectedMembers[i]);
                Assert.That(source.Substring(span.Start, span.End - span.Start), Is.EqualTo(expectedMembers[i]));
            }

            var headerCommentLength = source.IndexOf('\n');
            Assert.That(analysis.CodeView.Substring(0, headerCommentLength), Is.EqualTo(new string(' ', headerCommentLength)));
            var targetCommentStart = source.IndexOf(targetComment, StringComparison.Ordinal);
            Assert.That(analysis.CodeView.Substring(targetCommentStart, targetComment.Length), Is.EqualTo(new string(' ', targetComment.Length)));
            var targetTailStart = source.IndexOf("return emoji;}", StringComparison.Ordinal);
            Assert.That(analysis.CodeView.Substring(targetTailStart, "return emoji;}".Length), Is.EqualTo("return emoji;}"));

            var mutated = Patch.Apply(source, "string Target()", "return emoji;", "return string.Empty;", out var position);
            Assert.That(position, Is.EqualTo(source.IndexOf("return emoji;", StringComparison.Ordinal)));
            Assert.That(mutated, Does.Contain("return string.Empty;}"));

            var outside = Assert.Throws<PatchException>(() => Patch.Apply(source, "string Target()", "return \"after\";", "return \"x\";"));
            Assert.That(outside.Message, Is.EqualTo("text to replace not found inside the anchored member (only outside it): return \"after\";"));
        }

        [Test]
        public void Apply_MemberWithBracesInStringsCharsAndComments_MatchesInsideAndRejectsOutside()
        {
            const string source =
                "class C\n"
                + "{\n"
                + "    string First(int x)\n"
                + "    {\n"
                + "        var a = \"}\";\n"
                + "        var b = @\"}\"\"}\";\n"
                + "        var c = $\"{x} }}\";\n"
                + "        var d = \"\"\"\n"
                + "            } } }\n"
                + "            \"\"\";\n"
                + "        var e = '}';\n"
                + "        // }\n"
                + "        /* } */\n"
                + "        return a + b + c + d + e;\n"
                + "    }\n"
                + "\n"
                + "    string Second()\n"
                + "    {\n"
                + "        return \"second\";\n"
                + "    }\n"
                + "}\n";

            var mutated = Patch.Apply(source, "string First(int x)", "return a + b + c + d + e;", "return string.Empty;");
            Assert.That(mutated, Does.Contain("return string.Empty;"));
            Assert.That(mutated, Does.Contain("return \"second\";"));

            var outside = Assert.Throws<PatchException>(() => Patch.Apply(source, "string First(int x)", "return \"second\";", "return \"x\";"));
            Assert.That(outside.Message, Is.EqualTo("text to replace not found inside the anchored member (only outside it): return \"second\";"));
        }

        [Test]
        public void Apply_ExpressionBodiedMember_StopsAtItsSemicolon()
        {
            const string source =
                "class C\n"
                + "{\n"
                + "    int First(int x) => x switch\n"
                + "    {\n"
                + "        1 => 10,\n"
                + "        _ => 20,\n"
                + "    };\n"
                + "\n"
                + "    int Second(int x) => 30;\n"
                + "}\n";

            var mutated = Patch.Apply(source, "int First(int x)", "_ => 20,", "_ => 99,");
            Assert.That(mutated, Does.Contain("_ => 99,"));

            var outside = Assert.Throws<PatchException>(() => Patch.Apply(source, "int First(int x)", "=> 30;", "=> 0;"));
            Assert.That(outside.Message, Is.EqualTo("text to replace not found inside the anchored member (only outside it): => 30;"));
        }

        [Test]
        public void Apply_AnchorInsideMemberBody_StopsAtEnclosingMemberEnd()
        {
            const string source =
                "class C\n"
                + "{\n"
                + "    int First(int x)\n"
                + "    {\n"
                + "        switch (x)\n"
                + "        {\n"
                + "            case 1:\n"
                + "                return 10;\n"
                + "            default:\n"
                + "                return 20;\n"
                + "        }\n"
                + "    }\n"
                + "\n"
                + "    int Second()\n"
                + "    {\n"
                + "        return 30;\n"
                + "    }\n"
                + "}\n";

            var mutated = Patch.Apply(source, "case 1:", "return 10;", "return 99;");
            Assert.That(mutated, Does.Contain("return 99;"));

            var outside = Assert.Throws<PatchException>(() => Patch.Apply(source, "case 1:", "return 30;", "return 0;"));
            Assert.That(outside.Message, Is.EqualTo("text to replace not found inside the anchored member (only outside it): return 30;"));
        }

        [Test]
        public void Apply_FastPathSplitSignature_SeparatesFastPathEntryFromCore()
        {
            const string source =
                "class Ext\n"
                + "{\n"
                + "#if NOPE_SYNC_FAST_PATH\n"
                + "    public static int Op(int x)\n"
                + "    {\n"
                + "        if (x > 0) return x;\n"
                + "        return OpCore(x);\n"
                + "    }\n"
                + "\n"
                + "    private static async int OpCore(int x)\n"
                + "#else\n"
                + "    public static async int Op(int x)\n"
                + "#endif\n"
                + "    {\n"
                + "        return x + 1;\n"
                + "    }\n"
                + "}\n";

            var entryError = Assert.Throws<PatchException>(() => Patch.Apply(source, "public static int Op(int x)", "return x + 1;", "return 0;"));
            Assert.That(entryError.Message, Is.EqualTo("text to replace not found inside the anchored member (only outside it): return x + 1;"));

            var coreMutated = Patch.Apply(source, "OpCore(int x)", "return x + 1;", "return 0;");
            Assert.That(coreMutated, Does.Contain("return 0;"));
        }

        [Test]
        public void Apply_IgnoresMatchesInsideComments_AndFailsOnSyntaxErrors()
        {
            const string commented =
                "class C\n"
                + "{\n"
                + "    int First(int x)\n"
                + "    {\n"
                + "        // return x + 1;\n"
                + "        return x + 1;\n"
                + "    }\n"
                + "}\n";

            var mutated = Patch.Apply(commented, "int First(int x)", "return x + 1;", "return 0;");
            Assert.That(mutated, Does.Contain("// return x + 1;\n        return 0;"));

            var broken = Assert.Throws<PatchException>(() => Patch.Apply("class C { int First() { ", "int First()", "1", "2"));
            Assert.That(broken.Message, Does.StartWith("cannot tokenize source:"));
        }

        [Test]
        public void Catalogue_Load_ReadsOccurrence_AndRejectsInvalidOrUnknownFields()
        {
            var temp = Path.Combine(Path.GetTempPath(), "nope-catalogue-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                var validPath = Path.Combine(temp, "valid.json");
                File.WriteAllText(
                    validPath,
                    "{\"root\":\"Packages/Unity-NOPE/Runtime/Core/\",\"mutants\":["
                    + "{\"id\":\"T01\",\"class\":\"test\",\"file\":\"A.cs\",\"region\":\"none\",\"anchor\":\"int M()\",\"old\":\"x\",\"new\":\"y\",\"occurrence\":2,\"description\":\"d\",\"suite\":\"killed\"}"
                    + "]}");
                var loaded = Catalogue.Load(validPath);
                Assert.That(loaded.Mutants[0].Occurrence, Is.EqualTo(2));

                foreach (var bad in new[] { "\"occurrence\":0", "\"occurrence\":-1", "\"occurrence\":\"2\"", "\"legacy\":\"killed\"", "\"occurence\":2" })
                {
                    var badPath = Path.Combine(temp, "bad.json");
                    File.WriteAllText(
                        badPath,
                        "{\"root\":\"Packages/Unity-NOPE/Runtime/Core/\",\"mutants\":["
                        + "{\"id\":\"T01\",\"class\":\"test\",\"file\":\"A.cs\",\"region\":\"none\",\"anchor\":\"int M()\",\"old\":\"x\",\"new\":\"y\"," + bad + ",\"description\":\"d\",\"suite\":\"killed\"}"
                        + "]}");
                    Assert.Throws<InvalidDataException>(() => Catalogue.Load(badPath), bad);
                }
            }
            finally
            {
                Directory.Delete(temp, true);
            }
        }

        [Test]
        public void Apply_IgnoresWhitespaceAndLineBreaks_ButNotTokens()
        {
            Assert.That(Patch.Apply(Source, "int Second ( int x ,int y )", "return x+1 ;", "return 0;"), Does.Contain("return 0;"));
            Assert.Throws<PatchException>(() => Patch.Apply(Source, string.Empty, "return x + 11;", "return 0;"));
            Assert.Throws<PatchException>(() => Patch.Apply(Source, string.Empty, "returnx + 1;", "return 0;"));
        }

        [Test]
        public void Apply_TreatsTheTextLiterally()
        {
            const string source = "var a = b ? c[0] : (d ?? e); // $1 .*";

            Assert.That(Patch.Apply(source, "b ?", "(d ?? e)", "(e)"), Is.EqualTo("var a = b ? c[0] : (e); // $1 .*"));
            Assert.That(Patch.Apply(source, string.Empty, "c[0]", "$1"), Is.EqualTo("var a = b ? $1 : (d ?? e); // $1 .*"));
        }

        [Test]
        public void Apply_FailsWhenTheAnchorIsMissing()
        {
            var error = Assert.Throws<PatchException>(() => Patch.Apply(Source, "int Third(int x)", "return x + 1;", "return 0;"));

            Assert.That(error.Message, Is.EqualTo("anchor not found: int Third(int x)"));
        }

        [Test]
        public void Apply_FailsWhenTheTextIsMissingInsideTheAnchoredMember()
        {
            var error = Assert.Throws<PatchException>(() => Patch.Apply(Source, "int Second(int x, int y)", "int First", "int Zeroth"));

            Assert.That(error.Message, Is.EqualTo("text to replace not found inside the anchored member: int First"));
        }

        [Test]
        public void Apply_FailsWhenNothingChanges()
        {
            var error = Assert.Throws<PatchException>(() => Patch.Apply(Source, "int First(int x)", "return x + 1;", "return x + 1;"));

            Assert.That(error.Message, Is.EqualTo("the replacement changes nothing: return x + 1;"));
        }

        [Test]
        public void Catalogue_HoldsThe72MutantsOfTheAudit()
        {
            var catalogue = LoadCatalogue();
            var audit = catalogue.Mutants.Where(mutant => mutant.Added == null).ToList();

            Assert.That(catalogue.Root, Is.EqualTo("Packages/Unity-NOPE/Runtime/Core/"));
            Assert.That(catalogue.Mutants.Select(mutant => mutant.Id), Is.Unique);
            Assert.That(audit.Count, Is.EqualTo(72));
            Assert.That(audit.Count(mutant => mutant.Region == BuildRegions.None), Is.EqualTo(36));
            Assert.That(audit.Count(mutant => mutant.Region == BuildRegions.UniTask), Is.EqualTo(36));
        }

        [Test]
        public void Catalogue_MutantsAddedAfterTheAudit()
        {
            var added = LoadCatalogue().Mutants.Where(mutant => mutant.Added != null).ToList();

            // D15: review of PR #124 (mutant M11). B11, B12, D16, E09-E12, F11, G09, G10: issue #67.
            // B13-B15, D17-D20, F12, F13, G11, G12: issue #64. F02A, CF01-CF28: issue #69.
            // A30, A31, B30, B31, C30, C31, D30, D31, E30-E32, F30-F32: issue #65.
            // A50-A55, B50, C50, E50, F50, F51: issue #68. B70, C70, E70, E71, G70-G80: issue #70.
            // CF90, CF91: issue #71 (review of PR #143).
            // KA01-KA43: issue #146 (the analyzers of the package; KA19-KA26: the two reviews of PR #154;
            // KA27-KA43: their delta reviews; #165 redefined KA28-KA31). KA44-KA50 and KA52-KA54: issue #165
            // (NOPE002 precision; KA52-KA54: review of PR #271). KA51: issue #165 (NOPE001 and function pointers).
            // KA55-KA66 and KA93-KA95: issue #84 (NOPE003; KA94, KA95: test code per class).
            // KA67-KA78 and KA96: issue #84 (NOPE004; KA96: test code per class).
            // KA79-KA92, KA97 and KA98: issue #84 (NOPE005; KA97, KA98: test code per class).
            // KA99-KA118: issue #306 (NOPE006 to NOPE008; KA80-KA99 in PR #313, renumbered after #84's in batch 8b).
            // KF01-KF20: issue #305 (the code fixes of NOPE003, NOPE004 and NOPE005; the target codefixes).
            // RA01-RA38: issue #66 (RA38: review of PR #155, H19).
            // KM01-KM10: issue #148.
            // AL01-AL09: issue #72 (the class alloc).
            // KW01-KW28: issue #147 (Unity adapters). KW29-KW34: review of PR #151.
            // SF01-SF06, AL10, AL11: issue #99 (the inline try/catch of MapSafe and BindSafe).
            // SF07, SF08: issue #286 (the rethrows of FailedBeforeSuspension that grew one exception's stack trace).
            // PO01-PO19: issue #91 (the parity operators TapError, Check, EnsureWith and GetValueOrDefault; PO15-PO19
            // are the survivors the reviews of PR #208 found).
            // SP01-SP10: issues #105 and #212 (the state-passing overloads of the async shapes).
            // SC01-SC06: issue #238 (the shared asynchronous core of the state-passing overloads). SV01-SV18: issue
            // #238 (the asynchronous state overloads of OrElse, TapError, Check and of Maybe's Map, Bind, Tap and Match).
            // FP01-FP20: issue #244 (the 18 fast-path entries and 2 fast-path helpers AwaitSelected/AwaitBound of #82
            // that had no catalogued mutant).
            // G81-G84: issue #103 (the array and List<T> paths of TryFirst(predicate) and TryLast(predicate), twins of
            // G03 and G04).
            // CP01-CP77: issue #106 (the overloads with a CatchPolicy: the test of the policy, CP01-CP05; every catch
            // that asks it, CP06-CP25 and CP30-CP42; the four UniTask overloads that pass it on, CP26-CP29; the 26
            // overloads without a policy, which pass IncludeCancellation, CP43-CP68; the token, the instance and the
            // handler of a cancellation that leaves, CP69-CP75; ToMaybe, CP76 and CP77).
            Assert.That(
                added.Select(mutant => mutant.Id),
                Is.EqualTo(new[]
                {
                    "A30", "A31", "A50", "A51", "A52", "A53", "A54", "A55", "B11", "B12", "B13", "B14",
                    "B15", "B30", "B31", "B50", "B70", "C30", "C31", "C50", "C70", "D15", "D16", "D17", "D18", "D19",
                    "D20", "D30", "D31", "E09", "E10", "E11", "E12", "E30", "E31", "E32", "E50", "E70", "E71", "F02A",
                    "F11", "F12", "F13", "F30", "F31", "F32", "F50", "F51", "G09", "G10", "G11", "G12",
                    "G70", "G71", "G72", "G73", "G74", "G75", "G76", "G77", "G78", "G79", "G80", "G81", "G82", "G83", "G84",
                    "CF01", "CF02", "CF03", "CF04", "CF05", "CF06", "CF07", "CF08", "CF09", "CF10",
                    "CF11", "CF12", "CF13", "CF14", "CF15", "CF16", "CF17", "CF18", "CF19", "CF20",
                    "CF21", "CF22", "CF23", "CF24", "CF25", "CF26", "CF27", "CF28", "CF90", "CF91",
                    "KA01", "KA02", "KA03", "KA04", "KA05", "KA06", "KA07", "KA08", "KA09", "KA10",
                    "KA11", "KA12", "KA13", "KA14", "KA15", "KA16", "KA17", "KA18", "KA19", "KA20",
                    "KA21", "KA22", "KA23", "KA24", "KA25", "KA26", "KA27", "KA28", "KA29", "KA30",
                    "KA31", "KA32", "KA33", "KA34", "KA35", "KA36", "KA37", "KA38", "KA39", "KA40",
                    "KA41", "KA42", "KA43", "KA44", "KA45", "KA46", "KA47", "KA48", "KA49", "KA50",
                    "KA51", "KA52", "KA53", "KA54", "KA55", "KA56", "KA57", "KA58", "KA59", "KA60",
                    "KA61", "KA62", "KA63", "KA64", "KA65", "KA66", "KA67", "KA68", "KA69", "KA70",
                    "KA71", "KA72", "KA73", "KA74", "KA75", "KA76", "KA77", "KA78", "KA79", "KA80",
                    "KA81", "KA82", "KA83", "KA84", "KA85", "KA86", "KA87", "KA88", "KA89", "KA90",
                    "KA91", "KA92", "KA93", "KA94", "KA95", "KA96", "KA97", "KA98", "KA99", "KA100",
                    "KA101", "KA102", "KA103", "KA104", "KA105", "KA106", "KA107", "KA108", "KA109", "KA110",
                    "KA111", "KA112", "KA113", "KA114", "KA115", "KA116", "KA117", "KA118",
                    "KF01", "KF02", "KF03", "KF04", "KF05", "KF06", "KF07", "KF08", "KF09", "KF10",
                    "KF11", "KF12", "KF13", "KF14", "KF15", "KF16", "KF17", "KF18", "KF19", "KF20",
                    "RA01", "RA02", "RA03", "RA04", "RA05", "RA06", "RA07", "RA08", "RA09", "RA10",
                    "RA11", "RA12", "RA13", "RA14", "RA15", "RA16", "RA17", "RA18", "RA19", "RA20",
                    "RA21", "RA22", "RA23", "RA24", "RA25", "RA26", "RA27", "RA28", "RA29", "RA30",
                    "RA31", "RA32", "RA33", "RA34", "RA35", "RA36", "RA37", "RA38",
                    "KM01", "KM02", "KM03", "KM04", "KM05", "KM06", "KM07", "KM08", "KM09", "KM10",
                    "AL01", "AL02", "AL03", "AL04", "AL05", "AL06", "AL07", "AL08", "AL09",
                    "KW01", "KW02", "KW03", "KW04", "KW05", "KW06", "KW07", "KW08", "KW09", "KW10",
                    "KW11", "KW12", "KW13", "KW14", "KW15", "KW16", "KW17", "KW18", "KW19", "KW20",
                    "KW21", "KW22", "KW23", "KW24", "KW25", "KW26", "KW27", "KW28", "KW29", "KW30",
                    "KW31", "KW32", "KW33", "KW34",
                    "SF01", "SF02", "SF03", "SF04", "SF05", "SF06", "SF07", "SF08", "AL10", "AL11",
                    "PO01", "PO02", "PO03", "PO04", "PO05", "PO06", "PO07", "PO08", "PO09", "PO10",
                    "PO11", "PO12", "PO13", "PO14", "PO15", "PO16", "PO17", "PO18", "PO19",
                    "SP01", "SP02", "SP03", "SP04", "SP05", "SP06", "SP07", "SP08", "SP09", "SP10",
                    "SC01", "SC02", "SC03", "SC04", "SC05", "SC06",
                    "SV01", "SV02", "SV03", "SV04", "SV05", "SV06", "SV07", "SV08", "SV09", "SV10",
                    "SV11", "SV12", "SV13", "SV14", "SV15", "SV16", "SV17", "SV18",
                    "FP01", "FP02", "FP03", "FP04", "FP05", "FP06", "FP07", "FP08", "FP09", "FP10",
                    "FP11", "FP12", "FP13", "FP14", "FP15", "FP16", "FP17", "FP18", "FP19", "FP20",
                    "CP01", "CP02", "CP03", "CP04", "CP05", "CP06", "CP07", "CP08", "CP09", "CP10",
                    "CP11", "CP12", "CP13", "CP14", "CP15", "CP16", "CP17", "CP18", "CP19", "CP20",
                    "CP21", "CP22", "CP23", "CP24", "CP25", "CP26", "CP27", "CP28", "CP29", "CP30",
                    "CP31", "CP32", "CP33", "CP34", "CP35", "CP36", "CP37", "CP38", "CP39", "CP40",
                    "CP41", "CP42", "CP43", "CP44", "CP45", "CP46", "CP47", "CP48", "CP49", "CP50",
                    "CP51", "CP52", "CP53", "CP54", "CP55", "CP56", "CP57", "CP58", "CP59", "CP60",
                    "CP61", "CP62", "CP63", "CP64", "CP65", "CP66", "CP67", "CP68", "CP69", "CP70",
                    "CP71", "CP72", "CP73", "CP74", "CP75", "CP76", "CP77",
                }));
            Assert.That(added.Where(mutant => string.IsNullOrWhiteSpace(mutant.Added)).Select(mutant => mutant.Id), Is.Empty);
        }

        [TestCase(BuildRegions.None, NOPE.Tools.BehaviorMutants.Program.UniTaskTestProject)]
        [TestCase(BuildRegions.UniTask, NOPE.Tools.BehaviorMutants.Program.UniTaskTestProject)]
        [TestCase(BuildRegions.Awaitable, NOPE.Tools.BehaviorMutants.Program.AwaitableTestProject)]
        public void TestProjectFor_SelectsTheProjectThatCompilesTheRegion(string region, string expectedProject)
        {
            Assert.That(NOPE.Tools.BehaviorMutants.Program.TestProjectFor(region), Is.EqualTo(expectedProject));
        }

        [Test]
        public void AnalyzerMutants_ArePatchedInTheAnalyzerSources_AndRunAgainstTheAnalyzerTests()
        {
            var catalogue = LoadCatalogue();
            var analyzers = catalogue.Mutants.Where(mutant => mutant.Target == Catalogue.Analyzers).ToList();
            var runtime = catalogue.Mutants.First(mutant => mutant.Target == Catalogue.Runtime);

            Assert.That(analyzers.Select(mutant => mutant.Id), Is.All.StartsWith("KA"), "the prefix #145 gives to #146");
            Assert.That(analyzers, Is.Not.Empty);
            foreach (var mutant in analyzers)
            {
                Assert.That(catalogue.RootOf(mutant), Is.EqualTo("dotnet/src/NOPE.Analyzers/"), mutant.Id);
                Assert.That(NOPE.Tools.BehaviorMutants.Program.TestProjectFor(mutant), Is.EqualTo(NOPE.Tools.BehaviorMutants.Program.AnalyzerTestProject), mutant.Id);
            }

            Assert.That(catalogue.RootOf(runtime), Is.EqualTo(catalogue.Root));
            Assert.That(NOPE.Tools.BehaviorMutants.Program.TestProjectFor(runtime), Is.EqualTo(NOPE.Tools.BehaviorMutants.Program.TestProjectFor(runtime.Region)));
            Assert.That(File.Exists(Path.Combine(Repository.Root, NOPE.Tools.BehaviorMutants.Program.AnalyzerTestProject)), Is.True);
        }

        [Test]
        public void CodeFixMutants_ArePatchedInTheFixSources_AndRunAgainstTheAnalyzerTests()
        {
            var catalogue = LoadCatalogue();
            var fixes = catalogue.Mutants.Where(mutant => mutant.Target == Catalogue.CodeFixes).ToList();

            Assert.That(fixes.Select(mutant => mutant.Id), Is.All.StartsWith("KF"), "the prefix of #305");
            Assert.That(fixes, Is.Not.Empty);
            foreach (var mutant in fixes)
            {
                Assert.That(catalogue.RootOf(mutant), Is.EqualTo("dotnet/src/NOPE.Analyzers.CodeFixes/"), mutant.Id);
                Assert.That(mutant.Region, Is.EqualTo(BuildRegions.None), mutant.Id);
                Assert.That(NOPE.Tools.BehaviorMutants.Program.TestProjectFor(mutant), Is.EqualTo(NOPE.Tools.BehaviorMutants.Program.AnalyzerTestProject), mutant.Id);
            }

            // Every fix source has a mutant: the three fixes, what they share, and Fix All.
            var sources = Directory.GetFiles(Path.Combine(Repository.Root, Catalogue.CodeFixesRoot), "*.cs")
                .Select(Path.GetFileName)
                .Where(name => name != "AssemblyInfo.cs")
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
            Assert.That(fixes.Select(mutant => mutant.File).Distinct().OrderBy(name => name, StringComparer.Ordinal), Is.EqualTo(sources));
        }

        [Test]
        public void Catalogue_ATargetWithoutBuildRegions_MustNameTheRegionNone()
        {
            foreach (var target in new[] { Catalogue.Analyzers, Catalogue.CodeFixes })
            {
                var json = "{\"root\": \"r/\", \"mutants\": [{\"id\": \"K1\", \"class\": \"c\", \"target\": \"" + target + "\", \"file\": \"F.cs\", \"region\": \"NOPE_UNITASK\", \"anchor\": \"\", \"old\": \"a\", \"new\": \"b\", \"description\": \"d\"}]}";
                var path = Path.Combine(Path.GetTempPath(), "nope-catalogue-test-" + Guid.NewGuid().ToString("N") + ".json");
                File.WriteAllText(path, json);
                try
                {
                    var error = Assert.Throws<InvalidDataException>(() => Catalogue.Load(path));
                    Assert.That(error.Message, Does.Contain("no build regions"), target);
                }
                finally
                {
                    File.Delete(path);
                }
            }
        }

        [Test]
        public void TestProjectFor_RejectsAnUnknownRegion()
        {
            Assert.Throws<InvalidDataException>(() => NOPE.Tools.BehaviorMutants.Program.TestProjectFor("UNITY_EDITOR"));
        }

        [Test]
        public void Catalogue_NoDoubleInvocationMutantAllocates()
        {
            // The allocation suite is not in the suite selection, but a mutant that allocates would still be
            // killed by any allocation assertion that a test of the runtime makes: invoke twice without new.
            var allocating = LoadCatalogue().Mutants
                .Where(mutant => mutant.Class == "double-invocation" && Regex.IsMatch(mutant.New, @"\bnew\b"))
                .Select(mutant => mutant.Id);

            Assert.That(allocating, Is.Empty);
        }

        [Test]
        public void SuiteSelection_LeavesOutTheTestsThatAreNotTestsOfTheRuntime()
        {
            // The allocation suite fails for any mutant that allocates, whatever it does: B02 and B06 were killed only by it.
            Assert.That(TestSelection.NotRuntimeTests, Is.EqualTo(ApiScanner.NotTests));
            Assert.That(
                TestSelection.Suite.Filter,
                Is.EqualTo("FullyQualifiedName!~NOPE.TestKit.&FullyQualifiedName!~NOPE.Tests.Suite.Kit.&FullyQualifiedName!~NOPE.Tests.Suite.Allocation."));
            Assert.That(NOPE.Tools.Measure.Program.SuiteFilter, Is.EqualTo(TestSelection.Suite.Filter), "Measure measures the same tests");
        }

        [Test]
        public void FilterSelection_RunsTheMatchingTests_AndHasNoRecordedResults()
        {
            // --filter runs one folder of the suite on its own, e.g. the law tests (#71); the catalogue records only suite and alloc.
            var laws = TestSelection.Matching("FullyQualifiedName~NOPE.Tests.Suite.Laws.");

            Assert.That(laws.Filter, Is.EqualTo("(FullyQualifiedName~NOPE.Tests.Suite.Laws.)&" + TestSelection.Suite.Filter));
            Assert.That(laws.IsRecorded, Is.False);
            Assert.That(laws.Field, Is.Null);
            Assert.That(laws.Name, Is.EqualTo("tests matching FullyQualifiedName~NOPE.Tests.Suite.Laws."));
            Assert.That(TestSelection.All, Does.Not.Contain(laws));
            Assert.That(TestSelection.All.Select(selection => selection.IsRecorded), Is.All.True);
            Assert.That(TestSelection.Suite.Name, Is.EqualTo("suite"));
            Assert.That(TestSelection.Alloc.Name, Is.EqualTo("alloc"));
            Assert.Throws<ArgumentException>(() => TestSelection.Matching(" "));
        }

        [Test]
        public void FilterSelection_KeepsTheExclusionOfTheTestsThatAreNotTestsOfTheRuntime()
        {
            // A broad filter must not count a failure of the kit's self-tests or of the allocation suite as a kill, as --tests suite.
            var wholeSuite = TestSelection.Matching("  FullyQualifiedName~NOPE.Tests.Suite.  ");

            Assert.That(
                wholeSuite.Filter,
                Is.EqualTo(
                    "(FullyQualifiedName~NOPE.Tests.Suite.)&FullyQualifiedName!~NOPE.TestKit."
                    + "&FullyQualifiedName!~NOPE.Tests.Suite.Kit.&FullyQualifiedName!~NOPE.Tests.Suite.Allocation."));
            Assert.That(wholeSuite.Name, Is.EqualTo("tests matching FullyQualifiedName~NOPE.Tests.Suite."));
            foreach (var name in TestSelection.NotRuntimeTests)
            {
                Assert.That(wholeSuite.Filter, Does.Contain("&FullyQualifiedName!~" + name + "."), name);
            }
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\t ")]
        public void Options_ABlankFilter_IsAUsageError_NotACrash(string filter)
        {
            var options = NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { "--filter", filter }, out var problem);

            Assert.That(options, Is.Null);
            Assert.That(problem, Does.StartWith("--filter needs a dotnet test filter"));
        }

        [TestCase("--tests", "suite", "--filter", "FullyQualifiedName~NOPE.Tests.Suite.Laws.")]
        [TestCase("--filter", "FullyQualifiedName~NOPE.Tests.Suite.Laws.", "--tests", "alloc")]
        public void Options_TestsAndFilterTogether_AreAUsageError(string first, string firstValue, string second, string secondValue)
        {
            var options = NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { first, firstValue, second, secondValue }, out var problem);

            Assert.That(options, Is.Null);
            Assert.That(problem, Is.EqualTo("--tests and --filter cannot be combined: --filter selects the tests on its own"));
        }

        [Test]
        public void Options_ReadEveryOption()
        {
            var options = NOPE.Tools.BehaviorMutants.Program.Options.Parse(
                new[] { "--filter", "FullyQualifiedName~NOPE.Tests.Suite.Laws.", "--only", "C01,D02", "--rev", "origin/develop", "--keep" }, out var problem);

            Assert.That(problem, Is.Null);
            Assert.That(options.Selection.Name, Is.EqualTo("tests matching FullyQualifiedName~NOPE.Tests.Suite.Laws."));
            Assert.That(options.Only, Is.EquivalentTo(new[] { "C01", "D02" }));
            Assert.That(options.Revision, Is.EqualTo("origin/develop"));
            Assert.That(options.Keep, Is.True);
            Assert.That(options.Check, Is.False);

            var defaults = NOPE.Tools.BehaviorMutants.Program.Options.Parse(new string[0], out problem);
            Assert.That(problem, Is.Null);
            Assert.That(defaults.Selection, Is.SameAs(TestSelection.Suite));
            Assert.That(defaults.Revision, Is.EqualTo("HEAD"));
            Assert.That(defaults.Only, Is.Null);
            Assert.That(NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { "--tests", "alloc" }, out _).Selection, Is.SameAs(TestSelection.Alloc));
            Assert.That(NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { "--tests", "legacy" }, out problem), Is.Null);
            Assert.That(problem, Is.EqualTo("unknown test selection: legacy"));
            Assert.That(NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { "--tests", "laws" }, out problem), Is.Null);
            Assert.That(problem, Is.EqualTo("unknown test selection: laws"));
            Assert.That(NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { "--filter" }, out problem), Is.Null);
            Assert.That(problem, Is.EqualTo("unknown or incomplete option: --filter"));
        }

        [Test]
        public void AFilterThatMatchesNoTest_FailsTheRunBeforeAnyMutant()
        {
            // dotnet test exits 0 and prints no summary line when its filter matches nothing; with -v q (as the tool runs it)
            // it does not even say so, only that it started the test assembly.
            var quiet = NOPE.Tools.BehaviorMutants.Program.Classify(
                "Test run for /tmp/snapshot/dotnet/tests/NOPE.Tests/bin/Release/net9.0/NOPE.Tests.dll (.NETCoreApp,Version=v9.0)\n"
                + "A total of 1 test files matched the specified pattern.\n",
                0, false);
            var run = NOPE.Tools.BehaviorMutants.Program.Classify(
                "No test matches the given testcase filter `(FullyQualifiedName~NOPE.Tests.Suite.Lwas.)&FullyQualifiedName!~NOPE.TestKit.` in /tmp/NOPE.Tests.dll",
                0, false);
            var laws = TestSelection.Matching("FullyQualifiedName~NOPE.Tests.Suite.Lwas.");

            Assert.That(quiet.Status, Is.EqualTo("unknown"));
            Assert.That(quiet.Detail, Is.EqualTo("no test ran: no test matches the filter, exit code 0"));
            Assert.That(run.Status, Is.EqualTo("unknown"));
            Assert.That(run.Detail, Is.EqualTo("no test ran: no test matches the filter, exit code 0"));
            Assert.That(
                NOPE.Tools.BehaviorMutants.Program.Classify("A total of 1 test files matched the specified pattern.\nBuild FAILED.", 1, false).Detail,
                Does.StartWith("exit code 1, no test summary"),
                "a failed build is not a filter that matched nothing");
            Assert.That(
                NOPE.Tools.BehaviorMutants.Program.BaselineProblem(run, laws),
                Is.EqualTo("No test of the selection ran on the unmutated sources (tests matching FullyQualifiedName~NOPE.Tests.Suite.Lwas.): every mutant would survive untested. Check the filter."));
            Assert.That(
                NOPE.Tools.BehaviorMutants.Program.BaselineProblem(
                    NOPE.Tools.BehaviorMutants.Program.Classify("Passed!  - Failed:     0, Passed:     0, Skipped:     0, Total:     0", 0, false), laws),
                Does.StartWith("No test of the selection ran"));
            Assert.That(
                NOPE.Tools.BehaviorMutants.Program.BaselineProblem(
                    NOPE.Tools.BehaviorMutants.Program.Classify("Failed!  - Failed:     2, Passed:    60, Skipped:     0, Total:    62", 1, false), laws),
                Is.EqualTo("The unmutated sources must pass before mutants are run."));
            Assert.That(
                NOPE.Tools.BehaviorMutants.Program.BaselineProblem(
                    NOPE.Tools.BehaviorMutants.Program.Classify("Passed!  - Failed:     0, Passed:    62, Skipped:     0, Total:    62", 0, false), laws),
                Is.Null);
        }

        [TestCase("Passed!  - Failed:     0, Passed:   670, Skipped:     0, Total:   670", 0, "survived", "0 failed, 670 passed")]
        [TestCase("Failed!  - Failed:     2, Passed:   668, Skipped:     0, Total:   670", 1, "killed", "2 failed, 668 passed")]
        [TestCase(
            "Passed!  - Failed:     0, Passed:   670, Skipped:     0, Total:   670", 1, "killed", "0 failed, 670 passed, exit code 1: a teardown failed (gate 9)",
            Description = "the unobserved-exception fixture fails in [OneTimeTearDown]: no test failed, the run did")]
        [TestCase("C.cs(1,1): error CS0103: The name 'x' does not exist", 1, "compile-error", "error CS0103: The name 'x' does not exist")]
        [TestCase("Build FAILED.", 1, "unknown", "exit code 1, no test summary: Build FAILED.")]
        [TestCase(
            "Passed!  - Failed:     0, Passed:     0, Skipped:     0, Total:     0", 0, "unknown", "no test ran (0 failed, 0 passed), exit code 0",
            Description = "a filter that matches nothing, or tests compiled out: the mutant was not tested, so it did not survive")]
        [TestCase("Passed!  - Failed:     0, Passed:     0, Skipped:   670, Total:   670", 0, "unknown", "no test ran (0 failed, 0 passed), exit code 0")]
        [TestCase("Failed!  - Failed:     0, Passed:     0, Skipped:     0, Total:     0", 1, "unknown", "no test ran (0 failed, 0 passed), exit code 1")]
        public void Classify_ADotnetTestRun(string output, int exitCode, string status, string detail)
        {
            var run = NOPE.Tools.BehaviorMutants.Program.Classify(output, exitCode, false);

            Assert.That(run.Status, Is.EqualTo(status));
            Assert.That(run.Detail, Is.EqualTo(detail));
        }

        [Test]
        public void Classify_ARunWithoutAResultInTime_IsAKill()
        {
            Assert.That(NOPE.Tools.BehaviorMutants.Program.Classify("", -1, true).Status, Is.EqualTo(Catalogue.Killed));
        }

        [Test]
        public void Catalogue_RecordsEveryTestSelectionThatRunsAMutant_AndNoOther()
        {
            var catalogue = LoadCatalogue();

            foreach (var selection in TestSelection.All)
            {
                Assert.That(
                    catalogue.Mutants.Where(mutant => selection.Runs(mutant) && !mutant.Recorded.ContainsKey(selection.Field)).Select(mutant => mutant.Id),
                    Is.Empty, "mutants without a recorded result for the " + selection.Field + " tests");
                Assert.That(
                    catalogue.Mutants.Where(mutant => !selection.Runs(mutant) && mutant.Recorded.ContainsKey(selection.Field)).Select(mutant => mutant.Id),
                    Is.Empty, "mutants with a result for the " + selection.Field + " tests, which do not run them");
            }
        }

        [Test]
        public void AllocSelection_RunsOnlyTheAllocationSuite_AgainstTheMutantsOfTheClassAlloc()
        {
            var catalogue = LoadCatalogue();
            var alloc = catalogue.Mutants.Where(mutant => mutant.Class == Catalogue.AllocClass).ToList();
            var others = catalogue.Mutants.Except(alloc).ToList();

            Assert.That(Catalogue.AllocClass, Is.EqualTo("alloc"));
            Assert.That(TestSelection.Alloc.Field, Is.EqualTo("alloc"));
            Assert.That(TestSelection.Alloc.Filter, Is.EqualTo("FullyQualifiedName~NOPE.Tests.Suite.Allocation."));
            Assert.That(TestSelection.All, Is.EqualTo(new[] { TestSelection.Suite, TestSelection.Alloc }));
            Assert.That(alloc.Where(mutant => !TestSelection.Alloc.Runs(mutant)), Is.Empty);
            Assert.That(alloc.Where(mutant => TestSelection.Suite.Runs(mutant)), Is.Empty);
            Assert.That(others.Where(mutant => TestSelection.Alloc.Runs(mutant)), Is.Empty);
            Assert.That(others.Where(mutant => !TestSelection.Suite.Runs(mutant)), Is.Empty);

            // --filter (#71) selects tests of behavior, as the suite: it leaves the class alloc out as well.
            var laws = TestSelection.Matching("FullyQualifiedName~NOPE.Tests.Suite.Laws.");
            Assert.That(alloc.Where(mutant => laws.Runs(mutant)), Is.Empty);
            Assert.That(others.Where(mutant => !laws.Runs(mutant)), Is.Empty);
        }

        [Test]
        public void Catalogue_SeededAllocationRegressions_AreAllDetected()
        {
            var alloc = LoadCatalogue().Mutants.Where(mutant => mutant.Class == Catalogue.AllocClass).ToList();

            // Issue #72 asks for at least eight, with these eight kinds among them; AL09 is the Awaitable twin of AL08.
            // AL10 and AL11 (#99) put the closure of MapSafe and the async lambda of BindSafe back.
            Assert.That(alloc.Select(mutant => mutant.Id), Is.EqualTo(new[] { "AL01", "AL02", "AL03", "AL04", "AL05", "AL06", "AL07", "AL08", "AL09", "AL10", "AL11" }));
            Assert.That(alloc.Select(mutant => mutant.Recorded[TestSelection.Alloc.Field]), Is.All.EqualTo(Catalogue.Killed));
            Assert.That(alloc.Take(9).Select(mutant => mutant.Added), Is.All.EqualTo("#72"));
            Assert.That(alloc.Skip(9).Select(mutant => mutant.Added), Is.All.EqualTo("#99"));
            Assert.That(
                alloc.Select(mutant => mutant.Region),
                Is.EqualTo(new[]
                {
                    BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None,
                    BuildRegions.UniTask, BuildRegions.Awaitable, BuildRegions.None, BuildRegions.UniTask,
                }));
        }

        [Test]
        public void Catalogue_EveryMutantAppliesToTheSources_InItsRecordedRegion()
        {
            var catalogue = LoadCatalogue();
            var files = catalogue.Mutants
                .Select(mutant => Path.Combine(Repository.Root, catalogue.RootOf(mutant), mutant.File))
                .Distinct(StringComparer.Ordinal)
                .Where(File.Exists)
                .Select(File.ReadAllText)
                .ToList();
            Patch.Preload(files);

            var problems = catalogue.Mutants.Select(mutant => Problem(catalogue, mutant)).Where(problem => problem != null).ToList();

            Assert.That(problems, Is.Empty);
        }

        [Test]
        public void Catalogue_EveryFastPathMember_HasAMutant()
        {
            // #244: every member inside a #if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH block (the 22
            // public fast-path entries of 1.7.0, plus the 2 fast-path-only helpers AwaitSelected and AwaitBound;
            // excluding the split-header ...Core bodies whose spans extend past #endif) must be mutated directly by a
            // catalogued mutant. Since #238 the 6 state overloads of #105 and #212 are entries of the shared core and
            // hold their fast path in their own body: for those the mutant must be inside the block.
            var catalogue = LoadCatalogue();
            var runtimeRoot = Path.GetFullPath(Path.Combine(Repository.Root, catalogue.Root));
            var sources = Directory.GetFiles(runtimeRoot, "*.cs", SearchOption.AllDirectories)
                .Select(path => new { Relative = Path.GetRelativePath(runtimeRoot, path).Replace('\\', '/'), Path = path })
                .OrderBy(entry => entry.Relative, StringComparer.Ordinal)
                .ToDictionary(entry => entry.Relative, entry => File.ReadAllText(entry.Path), StringComparer.Ordinal);
            Patch.Preload(sources.Values);

            var mutantPositionsByFile = catalogue.Mutants
                .Where(mutant => mutant.Target == Catalogue.Runtime)
                .GroupBy(mutant => mutant.File.Replace('\\', '/'), StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(mutant =>
                    {
                        var source = sources[group.Key];
                        Patch.Apply(source, mutant.Anchor, mutant.Old, mutant.New, out var position, mutant.Occurrence);
                        return position;
                    }).ToList(),
                    StringComparer.Ordinal);

            var fastPathMembers = 0;
            var inlineFastPaths = 0;
            var uncovered = new List<string>();
            var ifDirective = new Regex(@"^[ \t]*#if ENABLE_MONO \|\| ENABLE_IL2CPP \|\| NOPE_SYNC_FAST_PATH\b", RegexOptions.Multiline | RegexOptions.CultureInvariant);
            var endDirective = new Regex(@"^[ \t]*#(?:else|endif)\b", RegexOptions.Multiline | RegexOptions.CultureInvariant);
            foreach (var pair in sources)
            {
                var relative = pair.Key;
                var source = pair.Value;
                if (!source.Contains("NOPE_SYNC_FAST_PATH", StringComparison.Ordinal)) continue;
                var analysis = CsSource.Analyze(source);
                Assert.That(analysis.Error, Is.Null, relative);

                foreach (Match directive in ifDirective.Matches(source))
                {
                    var blockEndMatch = endDirective.Match(source, directive.Index + directive.Length);
                    Assert.That(blockEndMatch.Success, Is.True, relative);
                    var blockEnd = blockEndMatch.Index;

                    foreach (var span in analysis.MemberSpans)
                    {
                        if (span.Start < directive.Index && span.End > blockEnd)
                        {
                            // An entry of the shared core (#238): the block is its fast path.
                            inlineFastPaths++;
                            var inBlock = mutantPositionsByFile.TryGetValue(relative, out var inlinePositions)
                                && inlinePositions.Any(position => position >= directive.Index && position < blockEnd);
                            if (!inBlock)
                            {
                                var blockLine = source.Substring(0, directive.Index).Count(character => character == '\n') + 1;
                                uncovered.Add(relative + ":" + blockLine);
                            }

                            continue;
                        }

                        if (span.Start <= directive.Index || span.End > blockEnd) continue;

                        fastPathMembers++;
                        var covered = mutantPositionsByFile.TryGetValue(relative, out var positions)
                            && positions.Any(position => position >= span.Start && position < span.End);
                        if (!covered)
                        {
                            var line = source.Substring(0, span.Start).Count(character => character == '\n') + 1;
                            uncovered.Add(relative + ":" + line);
                        }
                    }
                }
            }

            Assert.That(fastPathMembers, Is.EqualTo(24));
            Assert.That(inlineFastPaths, Is.EqualTo(6));
            Assert.That(uncovered, Is.Empty, "fast-path members without a catalogued mutant");
        }

        private static string Problem(Catalogue catalogue, Mutant mutant)
        {
            var path = Path.Combine(Repository.Root, catalogue.RootOf(mutant), mutant.File);
            if (!File.Exists(path)) return mutant.Id + ": no such file: " + mutant.File;

            var source = File.ReadAllText(path);
            int position;
            try
            {
                Patch.Apply(source, mutant.Anchor, mutant.Old, mutant.New, out position, mutant.Occurrence);
            }
            catch (PatchException error)
            {
                return mutant.Id + ": " + error.Message;
            }

            var line = source.Substring(0, position).Count(character => character == '\n');
            var region = BuildRegions.OfLines(source, mutant.File)[line];
            return region == mutant.Region ? null : mutant.Id + ": the text is in the region " + region + ", the catalogue says " + mutant.Region;
        }

        private static Catalogue LoadCatalogue()
        {
            return Catalogue.Load(Path.Combine(Repository.Root, Catalogue.RelativePath));
        }
    }
}
