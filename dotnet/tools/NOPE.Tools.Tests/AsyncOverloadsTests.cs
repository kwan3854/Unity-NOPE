using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NOPE.Tools.ApiCoverage;
using NOPE.Tools.AsyncOverloads;
using NUnit.Framework;

namespace NOPE.Tools.Tests
{
    /// <summary>The generator of the async overloads (#101): what a template expands to, and what <c>check</c> refuses.</summary>
    public sealed class AsyncOverloadsTests
    {
        private const string TemplatePath = "Result/Sample.template";

        private static readonly string Marker = RuntimeFile.Marker(TemplatePath);

        private static readonly string[] Plain =
        {
            "        /// <summary>Maps.</summary>",
            "        public static async $Task<Result<TNew, E>> Map<T, TNew, E>(",
            "            this Result<T, E> result,",
            "            Func<T, $Task<TNew>> selector$Async)",
            "        {",
            "            return default;",
            "        }",
        };

        private static readonly string[] WithFastPath =
        {
            "        /// <summary>Maps.</summary>",
            "@fastpath",
            "        public static async $Task<Result<TNew, E>> Map<T, TNew, E>(",
            "            this $Task<Result<T, E>> asyncResult,",
            "            Func<T, TNew> selector)",
            "        {",
            "            var result = await asyncResult;",
            "            return result.Map(selector);",
            "        }",
        };

        // ---------------------------------------------------------------- expansion

        [Test]
        public void Expand_ReplacesTheTokensForEachBackend()
        {
            var template = Parse(Plain);

            Assert.That(template.Expand(0, Backend.UniTask), Is.EqualTo(new[]
            {
                "        /// <summary>Maps.</summary>",
                "        public static async UniTask<Result<TNew, E>> Map<T, TNew, E>(",
                "            this Result<T, E> result,",
                "            Func<T, UniTask<TNew>> selectorAsync)",
                "        {",
                "            return default;",
                "        }",
            }));
            Assert.That(template.Expand(0, Backend.Awaitable)[3], Is.EqualTo("            Func<T, Awaitable<TNew>> selectorAwaitable)"));
        }

        [Test]
        public void Expand_FastPath_EmitsTheShapeOfTheHookOfIssue101_InTheUniTaskBlockOnly()
        {
            var template = Parse(WithFastPath);

            Assert.That(template.Expand(0, Backend.UniTask), Is.EqualTo(new[]
            {
                "        /// <summary>Maps.</summary>",
                "#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH",
                "        public static UniTask<Result<TNew, E>> Map<T, TNew, E>(",
                "            this UniTask<Result<T, E>> asyncResult,",
                "            Func<T, TNew> selector)",
                "        {",
                "            " + FastPath.DefaultComment,
                "            var completed = false;",
                "            Result<TNew, E> outcome = default;",
                "            try",
                "            {",
                "                if (asyncResult.Status == UniTaskStatus.Succeeded)",
                "                {",
                "                    outcome = asyncResult.GetAwaiter().GetResult().Map(selector);",
                "                    completed = true;",
                "                }",
                "            }",
                "            catch (Exception ex)",
                "            {",
                "                return UniTask.FromException<Result<TNew, E>>(ex);",
                "            }",
                string.Empty,
                "            if (!completed) return MapCore<T, TNew, E>(asyncResult, selector);",
                "            return new UniTask<Result<TNew, E>>(outcome);",
                "        }",
                string.Empty,
                "        private static async UniTask<Result<TNew, E>> MapCore<T, TNew, E>(",
                "            UniTask<Result<T, E>> asyncResult,",
                "            Func<T, TNew> selector)",
                "#else",
                "        public static async UniTask<Result<TNew, E>> Map<T, TNew, E>(",
                "            this UniTask<Result<T, E>> asyncResult,",
                "            Func<T, TNew> selector)",
                "#endif",
                "        {",
                "            var result = await asyncResult;",
                "            return result.Map(selector);",
                "        }",
            }));
            Assert.That(template.Expand(0, Backend.Awaitable), Is.EqualTo(new[]
            {
                "        /// <summary>Maps.</summary>",
                "        public static async Awaitable<Result<TNew, E>> Map<T, TNew, E>(",
                "            this Awaitable<Result<T, E>> asyncResult,",
                "            Func<T, TNew> selector)",
                "        {",
                "            var result = await asyncResult;",
                "            return result.Map(selector);",
                "        }",
            }));
        }

        [Test]
        public void Expand_FastPath_CallsItsCoreWithItsTypeArguments_EvenOneThatOnlyTheReturnTypeUses_Issue272()
        {
            // TNew appears in the return type only: inference cannot find it (CS0411), and next to a TapError<T, E> core with the
            // same parameters the call would bind to that one. The entry names every type argument, as the method declares them.
            var template = Parse(
                "@fastpath",
                "        public static async $Task<Result<TNew, E>> TapError<T, TNew, E>(",
                "            this $Task<Result<T, E>> asyncResult,",
                "            Action<E> action)",
                "        {",
                "            return default;",
                "        }");

            var expanded = template.Expand(0, Backend.UniTask);

            Assert.That(expanded, Does.Contain("            if (!completed) return TapErrorCore<T, TNew, E>(asyncResult, action);"));
            Assert.That(expanded, Does.Contain("        private static async UniTask<Result<TNew, E>> TapErrorCore<T, TNew, E>("));
        }

        [Test]
        public void Expand_FastPath_TakesTheCommentAndTheEntryOfTheTemplate()
        {
            var lines = new List<string>(WithFastPath);
            lines.InsertRange(2, new[]
            {
                "@comment",
                "            // #82: a comment of its own.",
                "@end",
                "@entry",
                "                    outcome = default;",
                string.Empty,
                "@end",
            });

            var expanded = Parse(lines.ToArray()).Expand(0, Backend.UniTask);

            Assert.That(expanded[6], Is.EqualTo("            // #82: a comment of its own."));
            Assert.That(expanded.GetRange(13, 3), Is.EqualTo(new[] { "                    outcome = default;", string.Empty, "                    completed = true;" }));
        }

        [Test]
        public void Expand_BackendSectionsAndFastPathOnly()
        {
            var template = Parse(
                "@uniTask",
                "        // UniTask",
                "@end",
                "@awaitable",
                "        // Awaitable",
                "@end",
                "@fastpathOnly",
                "        private static void Helper() { }",
                "@end",
                "        // both");

            Assert.That(template.Expand(0, Backend.UniTask), Is.EqualTo(new[]
            {
                "        // UniTask",
                "#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH",
                "        private static void Helper() { }",
                "#endif",
                "        // both",
            }));
            Assert.That(template.Expand(0, Backend.Awaitable), Is.EqualTo(new[] { "        // Awaitable", "        // both" }));
        }

        // ---------------------------------------------------------------- refusals of a template

        [TestCase("@blok", "unknown directive")]
        [TestCase("        $Tasks<int> x;", "unknown token '$Tasks'")]
        [TestCase("        $TaskStatus s;", "unknown token '$TaskStatus'")]
        [TestCase("@uniTask\n        x\n@uniTask\n        y\n@end", "sections do not nest")]
        [TestCase("@uniTask\n        x", "not closed with @end")]
        [TestCase("@end", "@end without")]
        [TestCase("@comment\n        // x\n@end", "@comment must follow @fastpath")]
        [TestCase("@awaitable\n@fastpath\n        x\n@end", "@fastpath inside @awaitable")]
        [TestCase("@fastpathOnly\n@fastpath\n        x\n@end", "@fastpath inside @fastpathOnly")]
        [TestCase("@fastpath", "@fastpath without a method")]
        [TestCase("        public static async UniTask<int> F(", "'UniTask' on a line both backends share")]
        [TestCase("        /// <summary>Awaits the Awaitable.</summary>", "'Awaitable' on a line both backends share")]
        [TestCase("        Func<T, Cysharp.Threading.Tasks.UniTask> f;", "'UniTask' on a line both backends share")]
        [TestCase("        if (task.Status == UniTaskStatus.Succeeded) { }", "'UniTaskStatus' on a line both backends share")]
        [TestCase("        var source = new UniTaskCompletionSource<int>();", "'UniTaskCompletionSource' on a line both backends share")]
        [TestCase("        var source = new AwaitableCompletionSource<int>();", "'AwaitableCompletionSource' on a line both backends share")]
        [TestCase("", "@block without lines")]
        public void Parse_RefusesWithTheLine(string body, string expected)
        {
            var e = Assert.Throws<TemplateException>(() => Template.Parse("@block\n" + body + "\n", "T.template"));
            Assert.That(e.Message, Does.StartWith("T.template(").And.Contain(expected));
        }

        [Test]
        public void Parse_AcceptsABackendNameWhereOnlyThatBackendReadsIt()
        {
            var template = Template.Parse("@block\n@uniTask\n        UniTask<int> a;\n@end\n@awaitable\n        Awaitable<int> b;\n@end\n        $Task<int> c;\n", "T.template");

            Assert.That(template.Expand(0, Backend.UniTask), Is.EqualTo(new[] { "        UniTask<int> a;", "        UniTask<int> c;" }));
            Assert.That(template.Expand(0, Backend.Awaitable), Is.EqualTo(new[] { "        Awaitable<int> b;", "        Awaitable<int> c;" }));
        }

        [TestCase("@comment\n@end", "T.template(5): @comment (line 4) is empty")]
        [TestCase("@entry\n   \n@end", "T.template(6): @entry (line 4) is empty")]
        [TestCase("@comment\n        // x\n@end\n@entry\n@end", "T.template(8): @entry (line 7) is empty")]
        public void Parse_RefusesAnEmptyCommentOrEntry(string sections, string expected)
        {
            var lines = new List<string>(WithFastPath);
            lines.InsertRange(2, sections.Split('\n'));

            var e = Assert.Throws<TemplateException>(() => Parse(lines.ToArray()));
            Assert.That(e.Message, Does.Contain(expected));
        }

        [Test]
        public void Parse_ClosesACommentOrEntryWithAnEndThatHasTrailingWhiteSpace()
        {
            var lines = new List<string>(WithFastPath);
            lines.InsertRange(2, new[] { "@entry", "                    outcome = default;", "@end  " });

            Assert.That(Parse(lines.ToArray()).Expand(0, Backend.UniTask), Does.Contain("                    outcome = default;"));
        }

        [Test]
        public void Parse_RefusesAnEmptyBlockBetweenOthers()
        {
            var e = Assert.Throws<TemplateException>(() => Template.Parse("@block\n        a\n@block\n\n@block\n        b\n", "T.template"));
            Assert.That(e.Message, Does.Contain("T.template(3): @block without lines"));
        }

        [Test]
        public void Parse_RefusesTextBeforeTheFirstBlock()
        {
            var e = Assert.Throws<TemplateException>(() => Template.Parse("        x\n@block\n", "T.template"));
            Assert.That(e.Message, Does.Contain("T.template(1): text before the first @block"));
        }

        [TestCase("            this Result<T, E> result,", "only to an async-source extension method")]
        [TestCase("            $Task<Result<T, E>> asyncResult,", "only to an async-source extension method")]
        [TestCase("            this $Task<Result<T, E>> asyncResult, Func<T, TNew> other,", "one parameter per line")]
        [TestCase("            this $Task<Result<T, E>> asyncResult = default,", "one parameter per line")]
        [TestCase("            this $Task<Result<T, E>>[] asyncResults,", "only to an async-source extension method")]
        [TestCase("            this $Task<Result<T, E>>? asyncResult,", "only to an async-source extension method")]
        [TestCase("            this $Task<Result<T, E>>.Awaiter awaiter,", "only to an async-source extension method")]
        public void FastPath_IsRefusedOnAnythingButAnAsyncSourceExtension(string receiver, string expected)
        {
            var lines = (string[])WithFastPath.Clone();
            lines[3] = receiver;

            var e = Assert.Throws<TemplateException>(() => Parse(lines).Expand(0, Backend.UniTask));
            Assert.That(e.Message, Does.Contain("T.template(3): @fastpath: ").And.Contain(expected));
        }

        [Test]
        public void FastPath_RefusesATypeConstraint_AndSaysSo()
        {
            var lines = new List<string>(WithFastPath);
            lines.Insert(5, "            where T : class");

            var e = Assert.Throws<TemplateException>(() => Parse(lines.ToArray()).Expand(0, Backend.UniTask));
            Assert.That(e.Message, Does.Contain("a type constraint is not supported with @fastpath").And.Contain("found 'where T : class'"));
        }

        [Test]
        public void FastPath_IsRefusedOnAMethodThatIsNotAsyncOrDoesNotReturnTheTask()
        {
            var lines = (string[])WithFastPath.Clone();
            lines[2] = "        public static $Task<Result<TNew, E>> Map<T, TNew, E>(";
            Assert.That(Assert.Throws<TemplateException>(() => Parse(lines).Expand(0, Backend.UniTask)).Message, Does.Contain("must start with 'public static async"));

            lines = (string[])WithFastPath.Clone();
            lines[2] = "        public static async Result<TNew, E> Map<T, TNew, E>(";
            Assert.That(Assert.Throws<TemplateException>(() => Parse(lines).Expand(0, Backend.UniTask)).Message, Does.Contain("must return $Task<T>"));

            lines = (string[])WithFastPath.Clone();
            lines[2] = "        public static async $Task<Result<TNew, E>>[] Map<T, TNew, E>(";
            Assert.That(Assert.Throws<TemplateException>(() => Parse(lines).Expand(0, Backend.UniTask)).Message, Does.Contain("must return $Task<T>"));
        }

        // ---------------------------------------------------------------- refusals of check, on a repository of one file

        [Test]
        public void Generate_FillsTheMarkedBlocks_ThenCheckPasses_AndKeepsCrlf()
        {
            using var repository = new SampleRepository();
            repository.WriteRuntime(repository.EmptyRuntime().Replace("\n", "\r\n", StringComparison.Ordinal));

            Assert.That(repository.Run(write: true), Is.EqualTo(0), repository.Errors);
            var generated = repository.ReadRuntime();
            Assert.That(generated, Does.Contain("\r\n#if NOPE_AWAITABLE " + Marker + "\r\n        /// <summary>Maps.</summary>\r\n        public static async Awaitable<"));
            Assert.That(generated.Replace("\r\n", string.Empty, StringComparison.Ordinal), Does.Not.Contain("\n"), "every line ends as the file's lines did");
            Assert.That(repository.Run(write: false), Is.EqualTo(0), repository.Errors);
        }

        [Test]
        public void Check_RefusesAHandEditInsideAGeneratedBlock()
        {
            using var repository = SampleRepository.Generated();
            repository.WriteRuntime(repository.ReadRuntime().Replace("return default;", "return default; // edited", StringComparison.Ordinal));

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Sample.cs(23): differs from what Templates/" + TemplatePath + " generates: the template changed without `generate`,"
                + " the block was edited by hand, or a pair of blocks was moved (pairs are matched by position: move the @block in the template instead)."));
            Assert.That(repository.Errors, Does.Contain("file:      return default; // edited\n    generated: return default;"));
        }

        [Test]
        public void Check_RefusesATemplateChangedWithoutGenerate()
        {
            using var repository = SampleRepository.Generated();
            repository.WriteTemplate(SampleRepository.TemplateText + "\n        public static int Added() => 0;\n");

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("generates: the template changed without `generate`"));
            Assert.That(repository.Errors, Does.Contain("file:      #endif\n    generated: (blank line)"));
            Assert.That(repository.Run(write: true), Is.EqualTo(0), repository.Errors);
            Assert.That(repository.Run(write: false), Is.EqualTo(0), repository.Errors);
        }

        [Test]
        public void Check_NamesADifferenceInWhitespaceOnly()
        {
            using var repository = SampleRepository.Generated();
            repository.WriteRuntime(repository.ReadRuntime().Replace("            return default;", "          return default;", StringComparison.Ordinal));

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("(the lines differ in whitespace only)\n    file:      return default;\n    generated: return default;"));
        }

        [Test]
        public void Check_IgnoresTheHandWrittenCodeOutsideTheGeneratedBlocks()
        {
            using var repository = SampleRepository.Generated();
            repository.WriteRuntime(repository.ReadRuntime().Replace("public static int Sync() => 0;", "public static int Sync() => 1;", StringComparison.Ordinal));

            Assert.That(repository.Run(write: false), Is.EqualTo(0), repository.Errors);
        }

        [Test]
        public void Check_RefusesAMissingMarker()
        {
            using var repository = SampleRepository.Generated();
            var text = repository.ReadRuntime();
            var second = text.LastIndexOf("#if NOPE_UNITASK " + Marker, StringComparison.Ordinal);
            repository.WriteRuntime(text.Remove(second + "#if NOPE_UNITASK".Length, Marker.Length + 1));

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("not a pair").Or.Contain("without its pair"));
            Assert.That(repository.Errors, Does.Contain("a hand-written '#if NOPE_UNITASK'"));
        }

        [Test]
        public void Check_RefusesADuplicatedMarker()
        {
            using var repository = SampleRepository.Generated();
            var text = repository.ReadRuntime();
            var at = text.IndexOf("        public static int Sync()", StringComparison.Ordinal);
            repository.WriteRuntime(text.Insert(at, "#if NOPE_UNITASK " + Marker + "\n#endif\n"));

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("are not a pair").Or.Contain("without its pair"));
        }

        [Test]
        public void Check_RefusesAMarkerThatNamesAnotherTemplate_OrIsDamaged_OrIsNested()
        {
            using var repository = SampleRepository.Generated();
            var text = repository.ReadRuntime();

            repository.WriteRuntime(text.Replace(Marker, RuntimeFile.Marker("Result/Other.template"), StringComparison.Ordinal));
            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("the marker names Templates/Result/Other.template; this file's template is Templates/" + TemplatePath));

            repository.WriteRuntime(text.Replace(Marker, "// generated by dotnet/tools/AsyncOverloads", StringComparison.Ordinal));
            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("a damaged marker"));

            repository.WriteRuntime(text.Replace("namespace N", "#if UNITY_5_3_OR_NEWER\n#if NOPE_UNITASK " + Marker + "\n#endif\n#endif\nnamespace N", StringComparison.Ordinal));
            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("a marker inside another #if"));
        }

        [Test]
        public void Check_RefusesATemplateThatNoLongerMatchesTheLayoutOfItsFile()
        {
            using var repository = SampleRepository.Generated();
            repository.WriteTemplate(SampleRepository.TemplateText + "@block\n        // one more\n");

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("2 pair(s) of generated blocks, but").And.Contain("has 2 @block(s) plus the using pair"));
        }

        [Test]
        public void Check_RefusesATemplateWithoutItsFile_AndAMarkerWithoutItsTemplate()
        {
            using var repository = SampleRepository.Generated();
            File.Move(repository.TemplateFile, Path.Combine(Path.GetDirectoryName(repository.TemplateFile), "Gone.template"));

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Templates/Result/Gone.template: no runtime file"));
            Assert.That(repository.Errors, Does.Contain("a generated block in a file without a template"));
        }

        [Test]
        public void Check_RefusesAHandWrittenBackendIf_UnlessItIsListedWithItsCount()
        {
            using var repository = SampleRepository.Generated();
            repository.WriteFile(
                "Packages/Unity-NOPE/Runtime/Core/Result/Hand.cs",
                "#if NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE\nclass H { }\n#endif\n#if UNITY_5_3_OR_NEWER\n#elif NOPE_UNITASK\n#endif\n");

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Hand.cs(1): a hand-written '#if NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE'"));
            Assert.That(repository.Errors, Does.Contain("Hand.cs(5): a hand-written '#elif NOPE_UNITASK'"));

            var listed = new[]
            {
                new HandWritten.Entry("Core/Result/Hand.cs", "NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE", 1, "test"),
                new HandWritten.Entry("Core/Result/Hand.cs", "NOPE_UNITASK", 1, "test"),
            };
            Assert.That(repository.Run(write: false, listed), Is.EqualTo(0), repository.Errors);

            listed[1] = new HandWritten.Entry("Core/Result/Hand.cs", "NOPE_UNITASK", 2, "test");
            Assert.That(repository.Run(write: false, listed), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("has 1 hand-written '#if NOPE_UNITASK', the list says 2"));
        }

        [TestCase("# if NOPE_UNITASK\nclass H { }\n# endif\n", "Hand.cs(1): a hand-written '#if NOPE_UNITASK'")]
        [TestCase("#if(NOPE_UNITASK)\nclass H { }\n#endif//x\n", "Hand.cs(1): a hand-written '#if (NOPE_UNITASK)'")]
        [TestCase("#if!NOPE_AWAITABLE\nclass H { }\n#endif\n", "Hand.cs(1): a hand-written '#if !NOPE_AWAITABLE'")]
        [TestCase("#if UNITY_5_3_OR_NEWER\n#elif(NOPE_UNITASK)\nclass H { }\n#endif\n", "Hand.cs(2): a hand-written '#elif (NOPE_UNITASK)'")]
        [TestCase("  #  if   NOPE_AWAITABLE // a comment\nclass H { }\n#endif\n", "Hand.cs(1): a hand-written '#if NOPE_AWAITABLE'")]
        public void Check_RefusesAHandWrittenBackendIf_InEveryFormCSharpReads(string source, string expected)
        {
            using var repository = SampleRepository.Generated();
            repository.WriteFile("Packages/Unity-NOPE/Runtime/Core/Result/Hand.cs", source);

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain(expected));
        }

        [Test]
        public void Check_RefusesEverySymbolOfTheBackendConditions_InAHandWrittenIf_ADefine_OrAnUndef()
        {
            // The refused symbols are read from Backend.cs, so a symbol #104 adds there (NOPE_UNITASK_INSTALLED) is refused too.
            using var repository = SampleRepository.Generated();
            Assert.That(Backend.AllSymbols, Is.SupersetOf(new[] { "NOPE_UNITASK", "NOPE_AWAITABLE" }));
            foreach (var backend in Backend.All)
            {
                foreach (var symbol in Backend.SymbolsOf(backend.Condition))
                {
                    foreach (var source in new[] { "#if X || " + symbol + "\n#endif\n", "#define " + symbol + "\n", "#undef " + symbol + "\n" })
                    {
                        repository.WriteFile("Packages/Unity-NOPE/Runtime/Core/Result/Hand.cs", source);

                        Assert.That(repository.Run(write: false), Is.EqualTo(1), source);
                        Assert.That(repository.Errors, Does.Contain("Hand.cs(1): a ").And.Contain(symbol), source);
                    }
                }
            }

            Assert.That(repository.Errors, Does.Contain("Hand.cs(1): a '#undef NOPE_AWAITABLE': the backends are selected by the asmdef and the project's defines, never by a runtime file"));
            repository.WriteFile("Packages/Unity-NOPE/Runtime/Core/Result/Hand.cs", "#define NOPE_UNITASK_X\n#if NOPE_UNITASK_X\n#endif\n");
            Assert.That(repository.Run(write: false), Is.EqualTo(0), repository.Errors);
        }

        [Test]
        public void Backend_ReadsTheSymbolsOfItsCondition_AndPutsACompoundOneInParenthesesAfterAModule()
        {
            var guarded = new Backend("UniTask", "!NOPE_DISABLE_UNITASK && (NOPE_UNITASK || (NOPE_UNITASK_INSTALLED && !NOPE_AWAITABLE))", "Cysharp.Threading.Tasks", "UniTask", "Async");

            Assert.That(guarded.Symbols, Is.EqualTo(new[] { "NOPE_DISABLE_UNITASK", "NOPE_UNITASK", "NOPE_UNITASK_INSTALLED", "NOPE_AWAITABLE" }));
            Assert.That(guarded.Within("NOPE_WEBREQUEST_SUPPORT"), Is.EqualTo("NOPE_WEBREQUEST_SUPPORT && (" + guarded.Condition + ")"));
            Assert.That(Backend.UniTask.Within("NOPE_WEBREQUEST_SUPPORT"), Is.EqualTo("NOPE_WEBREQUEST_SUPPORT && " + Backend.UniTask.Condition));
            Assert.That(Backend.AllSymbols, Is.EquivalentTo(new HashSet<string>(Backend.SymbolsOf(Backend.UniTask.Condition + " " + Backend.Awaitable.Condition))));
        }

        [Test]
        public void Check_FailsOnAHandWrittenFile_WhoseBackendConditionWasNotChangedWithBackendCs()
        {
            // #104 changes Backend.UniTask's condition. An entry of HandWritten.cs is built from it, so a hand-written file
            // that still opens with the old condition fails check until it is changed too.
            using var repository = SampleRepository.Generated();
            repository.WriteFile("Packages/Unity-NOPE/Runtime/Core/Result/Adapter.UniTask.cs", "#if NOPE_UNITASK\nclass A { }\n#endif\n");
            var guarded = new Backend("UniTask", "!NOPE_DISABLE_UNITASK && NOPE_UNITASK", "Cysharp.Threading.Tasks", "UniTask", "Async");

            Assert.That(repository.Run(write: false, new[] { HandWritten.Entry.For("Core/Result/Adapter.UniTask.cs", Backend.UniTask, 1, "test") }), Is.EqualTo(0), repository.Errors);
            Assert.That(repository.Run(write: false, new[] { HandWritten.Entry.For("Core/Result/Adapter.UniTask.cs", guarded, 1, "test") }), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Adapter.UniTask.cs(1): a hand-written '#if NOPE_UNITASK'"));
            Assert.That(repository.Errors, Does.Contain("has 0 hand-written '#if !NOPE_DISABLE_UNITASK && NOPE_UNITASK', the list says 1"));
        }

        [Test]
        public void TheRuntimeHasNoHandWrittenBackendIf()
        {
            // #206 generated the web-request adapter, the last hand-written backend code; a new entry needs its reason.
            Assert.That(HandWritten.Entries, Is.Empty);
        }

        // ---------------------------------------------------------------- @condition (#206)

        [Test]
        public void Condition_GoesBeforeTheBackendsCondition_InParenthesesWhenThatIsNotOneSymbol()
        {
            var template = Template.Parse("@// A module's file.\n@condition M\n@block\n        x\n", "T.template");
            var guarded = new Backend("UniTask", "!NOPE_DISABLE_UNITASK && (NOPE_UNITASK || (NOPE_UNITASK_INSTALLED && !NOPE_AWAITABLE))", "Cysharp.Threading.Tasks", "UniTask", "Async");

            Assert.That(template.Condition, Is.EqualTo("M"));
            Assert.That(template.ConditionOf(Backend.UniTask), Is.EqualTo("M && NOPE_UNITASK"));
            Assert.That(template.ConditionOf(Backend.Awaitable), Is.EqualTo("M && NOPE_AWAITABLE"));
            Assert.That(template.ConditionOf(guarded), Is.EqualTo("M && (" + guarded.Condition + ")"));
            Assert.That(Template.Parse("@block\n        x\n", "T.template").ConditionOf(guarded), Is.EqualTo(guarded.Condition), "without @condition, the backend's alone");
        }

        [Test]
        public void Generate_OpensEveryBlockOfAConditionedTemplate_WithBothConditions_OneSymbolOrCompound()
        {
            // One-symbol backend conditions, through generate and check.
            using var repository = new SampleRepository();
            repository.WriteTemplate("@condition M\n" + SampleRepository.TemplateText);
            repository.WriteRuntime(repository.EmptyRuntime());

            Assert.That(repository.Run(write: true), Is.EqualTo(0), repository.Errors);
            var generated = repository.ReadRuntime();
            Assert.That(Regex.Matches(generated, "^#if M && NOPE_UNITASK " + Regex.Escape(Marker) + "$", RegexOptions.Multiline), Has.Count.EqualTo(2), generated);
            Assert.That(Regex.Matches(generated, "^#if M && NOPE_AWAITABLE " + Regex.Escape(Marker) + "$", RegexOptions.Multiline), Has.Count.EqualTo(2), generated);
            Assert.That(Regex.Matches(generated, "^#if NOPE_", RegexOptions.Multiline), Has.Count.EqualTo(0), "no block keeps the backend's condition alone");
            Assert.That(repository.Run(write: false), Is.EqualTo(0), repository.Errors);

            // A block whose #if lost the template's condition differs from what the template generates.
            repository.WriteRuntime(generated.Replace("#if M && NOPE_AWAITABLE " + Marker, "#if NOPE_AWAITABLE " + Marker, StringComparison.Ordinal));
            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("differs from what Templates/" + TemplatePath + " generates"));
            Assert.That(repository.Errors, Does.Contain("file:      #if NOPE_AWAITABLE " + Marker + "\n    generated: #if M && NOPE_AWAITABLE " + Marker));

            // A compound backend condition (#104) goes in parentheses.
            var guarded = new Backend("UniTask", "!NOPE_DISABLE_UNITASK && NOPE_UNITASK", "Cysharp.Threading.Tasks", "UniTask", "Async");
            var template = Template.Parse("@condition M\n" + SampleRepository.TemplateText, "T.template");
            var problems = new List<string>();
            var text = RuntimeFile.Generate(RuntimeFile.Read(repository.EmptyRuntime(), "Sample.cs", TemplatePath), template, TemplatePath, "Sample.cs", problems, new[] { guarded, Backend.Awaitable });
            Assert.That(problems, Is.Empty);
            Assert.That(Regex.Matches(text, "^#if M && \\(!NOPE_DISABLE_UNITASK && NOPE_UNITASK\\) " + Regex.Escape(Marker) + "$", RegexOptions.Multiline), Has.Count.EqualTo(2), text);
            Assert.That(Regex.Matches(text, "^#if M && NOPE_AWAITABLE " + Regex.Escape(Marker) + "$", RegexOptions.Multiline), Has.Count.EqualTo(2), text);
        }

        [Test]
        public void Condition_RefusesEverySymbolOfTheBackendConditions()
        {
            // Read from Backend.cs, like the symbols of a hand-written #if: a symbol #104 adds is refused with no other edit.
            foreach (var symbol in Backend.AllSymbols)
            {
                var e = Assert.Throws<TemplateException>(() => Template.Parse("@condition " + symbol + "\n@block\n        x\n", "T.template"), symbol);
                Assert.That(e.Message, Does.StartWith("T.template(1): @condition names the backend symbol " + symbol + ":"));
            }
        }

        [TestCase("@condition A && B\n@block\n        x\n", "T.template(1): @condition takes one symbol", "found 'A && B'")]
        [TestCase("@condition !A\n@block\n        x\n", "T.template(1): @condition takes one symbol", "found '!A'")]
        [TestCase("@condition (A)\n@block\n        x\n", "T.template(1): @condition takes one symbol", "found '(A)'")]
        [TestCase("@condition\n@block\n        x\n", "T.template(1): @condition takes one symbol", "found ''")]
        [TestCase("@condition true\n@block\n        x\n", "T.template(1): @condition takes one symbol", "found 'true'")]
        [TestCase("@condition A\n@condition B\n@block\n        x\n", "T.template(2): @condition twice (the first on line 1)", "")]
        [TestCase("@block\n        x\n@condition A\n", "T.template(3): @condition after the first @block", "")]
        [TestCase("@conditions A\n@block\n        x\n", "T.template(1): unknown directive '@conditions A'", "")]
        public void Condition_IsOneSymbol_OnceBeforeTheFirstBlock(string text, string expected, string detail)
        {
            var e = Assert.Throws<TemplateException>(() => Template.Parse(text, "T.template"));
            Assert.That(e.Message, Does.StartWith(expected).And.Contain(detail));
        }

        [Test]
        public void Check_RefusesAConditionedPair_InsideAHandWrittenIfOfTheSameCondition()
        {
            // The template's condition is in every generated #if, so a pair is never nested, not even in an #if of that symbol.
            using var repository = new SampleRepository();
            repository.WriteTemplate("@condition M\n" + SampleRepository.TemplateText);
            repository.WriteRuntime(repository.EmptyRuntime().Replace("namespace N", "#if M\nnamespace N", StringComparison.Ordinal).Replace("    }\n}\n", "    }\n}\n#endif\n", StringComparison.Ordinal));

            Assert.That(repository.Run(write: true), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("a marker inside another #if"));
        }

        [Test]
        public void Check_PointsAConflictInAGeneratedBlockToTheTemplate_AndGenerateResolvesIt()
        {
            using var repository = SampleRepository.Generated();
            var generated = repository.ReadRuntime();
            var first = generated.IndexOf("        /// <summary>Maps.</summary>\n", StringComparison.Ordinal);
            var conflicted = generated.Substring(0, first)
                + "<<<<<<< HEAD\n        /// <summary>Maps.</summary>\n=======\n        /// <summary>Maps, theirs.</summary>\n>>>>>>> other\n"
                + generated.Substring(first + "        /// <summary>Maps.</summary>\n".Length);
            repository.WriteRuntime(conflicted);

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Sample.cs(18): a merge conflict marker in a generated block. Resolve the conflict in Templates/" + TemplatePath
                + " only, then run `generate`: it rewrites the block. Never merge a generated block by hand"));
            Assert.That(repository.Errors, Does.Not.Contain("differs from"));

            Assert.That(repository.Run(write: true), Is.EqualTo(0), repository.Errors);
            Assert.That(repository.ReadRuntime(), Is.EqualTo(generated));
            Assert.That(repository.Run(write: false), Is.EqualTo(0), repository.Errors);
        }

        [Test]
        public void Check_ReportsAConflictInHandWrittenLines_WhichGenerateKeeps()
        {
            using var repository = SampleRepository.Generated();
            var conflicted = repository.ReadRuntime().Replace(
                "        public static int Sync() => 0;\n",
                "<<<<<<< HEAD\n        public static int Sync() => 0;\n||||||| base\n=======\n        public static int Sync() => 1;\n>>>>>>> other\n",
                StringComparison.Ordinal);
            repository.WriteRuntime(conflicted);

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Sample.cs(15): a merge conflict marker in hand-written lines: resolve it in this file"));
            Assert.That(repository.Run(write: true), Is.EqualTo(1));
            Assert.That(repository.ReadRuntime(), Is.EqualTo(conflicted));

            // A conflict in a block before it does not hide it: generate resolves the block and still reports the other.
            var both = conflicted.Replace("        /// <summary>Maps.</summary>\n", "<<<<<<< HEAD\n=======\n        /// <summary>Maps.</summary>\n>>>>>>> other\n", StringComparison.Ordinal);
            repository.WriteRuntime(both);
            Assert.That(repository.Run(write: true), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Sample.cs(15): a merge conflict marker in hand-written lines"));
            Assert.That(repository.ReadRuntime(), Is.EqualTo(conflicted));
        }

        [Test]
        public void Check_NamesTheTemplateAMarkedFileNeeds_AndRefusesAMarkerOutsideCore()
        {
            using var repository = SampleRepository.Generated();
            var marked = "#if NOPE_UNITASK " + RuntimeFile.Marker("Result/Other.template") + "\n#endif\n";
            repository.WriteFile("Packages/Unity-NOPE/Runtime/Core/Result/Other.cs", marked);
            Directory.CreateDirectory(Path.Combine(repository.Root, "Packages", "Unity-NOPE", "Runtime", "Editor"));
            repository.WriteFile("Packages/Unity-NOPE/Runtime/Editor/Outside.cs", marked);

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Other.cs(1): a generated block in a file without a template: add Templates/Result/Other.template, or remove the marker"));
            Assert.That(repository.Errors, Does.Contain("Outside.cs(1): a generated block outside Runtime/Core/, where no file has a template: remove the marker"));
        }

        [Test]
        public void Check_ReportsAnUnreadableTemplateOnce_NotAgainOnTheBlocksOfItsFile()
        {
            using var repository = SampleRepository.Generated();
            repository.WriteTemplate("@block\n@blok\n");

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Sample.template(2): unknown directive '@blok'"));
            Assert.That(repository.Errors, Does.Not.Contain("without a template"));
            Assert.That(repository.Errors, Does.Not.Contain("no runtime file"));
        }

        [TestCase("        #endif", "an #endif without #if")]
        [TestCase("#if X\n        int a;", "a marker inside another #if")]
        [TestCase("#if NOPE_AWAITABLE\n        int a;\n#endif", "an #if that names a backend inside a generated block")]
        public void Generate_WritesNothing_WhenTheTemplateBreaksTheLayout(string text, string expected)
        {
            using var repository = SampleRepository.Generated();
            var before = repository.ReadRuntime();
            repository.WriteTemplate(SampleRepository.TemplateText + text + "\n");

            Assert.That(repository.Run(write: true), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Templates/" + TemplatePath + ": what it generates for Packages/Unity-NOPE/Runtime/Core/Result/Sample.cs is not a valid layout"));
            Assert.That(repository.Errors, Does.Contain(expected));
            Assert.That(repository.ReadRuntime(), Is.EqualTo(before));
            Assert.That(repository.Run(write: false), Is.EqualTo(1));
        }

        [Test]
        public void Check_RefusesAFileWithATemplateButNoGeneratedBlocks()
        {
            using var repository = new SampleRepository();
            repository.WriteRuntime("namespace N { }\n");

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("no generated blocks, but Templates/" + TemplatePath + " exists"));
        }

        [Test]
        public void Check_ReportsATemplateThatCannotBeRead()
        {
            using var repository = SampleRepository.Generated();
            repository.WriteTemplate("@block\n@fastpath\n");

            Assert.That(repository.Run(write: false), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Sample.template(2): @fastpath without a method after it"));
        }

        // ---------------------------------------------------------------- the repository itself

        [Test]
        public void Check_EveryGeneratedBlockOfTheRuntimeIsUpToDate()
        {
            var output = new StringWriter();
            var error = new StringWriter();

            Assert.That(AsyncOverloads.Program.Run(Repository.Root, false, output, error), Is.EqualTo(0), error + "\nrun in dotnet/: dotnet run -c Release --project tools/AsyncOverloads -- generate");
        }

        [Test]
        public void TheFastPathCount_IsTheOneTheIssue82ContractTestExpects()
        {
            var problems = new List<string>();
            var count = 0;
            foreach (var template in AsyncOverloads.Program.ReadTemplates(Repository.Root, problems).Values) count += template.FastPathCount;
            var source = File.ReadAllText(Path.Combine(Repository.Root, "Assets", "Tests", "Suite", "Contract", "ReceiverStateTests.cs"));
            var constant = Regex.Match(source, @"private const int FastPathOverloads = (\d+);");

            Assert.That(problems, Is.Empty);
            Assert.That(constant.Success, Is.True, "FastPathOverloads in ReceiverStateTests.cs");
            Assert.That(source, Does.Contain("foreach (var type in typeof(ResultExtensions).Assembly.GetTypes())"),
                "the contract test counts the cores of every class of NOPE.Runtime, as this count takes the @fastpath lines of every template");
            Assert.That(count, Is.EqualTo(int.Parse(constant.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)), "@fastpath lines in the templates");
        }

        [Test]
        public void List_CountsEveryOverloadOfBothBackends()
        {
            var output = new StringWriter();
            var error = new StringWriter();

            Assert.That(AsyncOverloads.Program.List(Repository.Root, output, error), Is.EqualTo(0), error.ToString());
            var text = output.ToString();
            var uniTask = Regex.Match(text, @"UniTask: (\d+) public overloads").Groups[1].Value;
            Assert.That(uniTask, Is.Not.Empty);
            Assert.That(text, Does.Contain("Awaitable: " + uniTask + " public overloads"), "the two backends have the same overloads");
            Assert.That(text, Does.Contain("Result/ResultExtensions.Map.cs\tUniTask\tMap(this UniTask<Result<TOriginal, E>> asyncResult, Func<TOriginal, TNew> selector)\tasync source, sync arguments\tyes"));
        }

        [Test]
        public void TheConditions_AreTheOnesBuildRegionsKnows()
        {
            Assert.That(BuildRegions.Conditions[Backend.UniTask.Condition], Is.EqualTo(BuildRegions.UniTask));
            Assert.That(BuildRegions.Conditions[Backend.Awaitable.Condition], Is.EqualTo(BuildRegions.Awaitable));
            Assert.That(Backend.FastPathCondition, Is.EqualTo(BuildRegions.SyncFastPath));

            // The conditions of the generated blocks of a template with @condition (#206) and of the hand-written entries are
            // built from Backend.cs, as generate builds them, and are BuildRegions keys of their backend's region; and every
            // BuildRegions key that names a backend symbol is one of those conditions, so none is left behind (#104).
            var region = new Dictionary<Backend, string> { [Backend.UniTask] = BuildRegions.UniTask, [Backend.Awaitable] = BuildRegions.Awaitable };
            var known = new HashSet<string> { Backend.UniTask.Condition, Backend.Awaitable.Condition };
            var problems = new List<string>();
            var conditioned = 0;
            foreach (var template in AsyncOverloads.Program.ReadTemplates(Repository.Root, problems).Values)
            {
                if (template.Condition == null) continue;
                conditioned++;
                foreach (var backend in Backend.All)
                {
                    var condition = template.ConditionOf(backend);
                    Assert.That(BuildRegions.Conditions.TryGetValue(condition, out var actual), Is.True, template.Name + ": BuildRegions.Conditions has no '" + condition + "'");
                    Assert.That(actual, Is.EqualTo(region[backend]), template.Name);
                    known.Add(condition);
                }
            }

            Assert.That(problems, Is.Empty);
            Assert.That(conditioned, Is.GreaterThan(0), "the web-request adapter's template has @condition NOPE_WEBREQUEST_SUPPORT");
            foreach (var entry in HandWritten.Entries)
            {
                Assert.That(entry.Backend, Is.Not.Null, entry.Path + ": build the condition with HandWritten.Entry.For");
                Assert.That(BuildRegions.Conditions.TryGetValue(entry.Condition, out var actual), Is.True, entry.Path + ": BuildRegions.Conditions has no '" + entry.Condition + "'");
                Assert.That(actual, Is.EqualTo(region[entry.Backend]), entry.Path);
                known.Add(entry.Condition);
            }

            foreach (var key in BuildRegions.Conditions.Keys)
            {
                if (!Backend.SymbolsOf(key).Any(Backend.AllSymbols.Contains)) continue;
                Assert.That(known, Does.Contain(key), "BuildRegions.Conditions names a backend in '" + key + "', which is neither the condition of a generated block nor a HandWritten one");
            }
        }

        [Test]
        public void BuildRegions_ReadsTheMarkedLinesOfEveryRuntimeFile()
        {
            // The marker is a comment after the condition, which BuildRegions leaves out: the generated blocks are in the
            // region of their backend, also after a template's @condition, and the fast path's #else holds only the
            // signature (no rule of BuildRegions changed).
            var problems = new List<string>();
            var templates = AsyncOverloads.Program.ReadTemplates(Repository.Root, problems);
            Assert.That(problems, Is.Empty);
            var marked = 0;
            foreach (var file in Directory.EnumerateFiles(Path.Combine(Repository.RuntimeSources, "Core"), "*.cs", SearchOption.AllDirectories))
            {
                var lines = File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
                var regions = BuildRegions.OfLines(string.Join("\n", lines), file);
                for (var i = 0; i < lines.Length; i++)
                {
                    var marker = lines[i].IndexOf(RuntimeFile.MarkerPrefix, StringComparison.Ordinal);
                    if (marker < 0) continue;
                    marked++;
                    var template = templates[lines[i].Substring(marker + RuntimeFile.MarkerPrefix.Length)];
                    var backend = Backend.All.Single(b => lines[i] == "#if " + template.ConditionOf(b) + " " + lines[i].Substring(marker));
                    var expected = backend == Backend.UniTask ? BuildRegions.UniTask : BuildRegions.Awaitable;
                    Assert.That(regions[i], Is.EqualTo(expected), file + "(" + (i + 1) + ")");
                }
            }

            Assert.That(marked, Is.GreaterThan(100));
        }

        private static Template Parse(params string[] lines)
        {
            return Template.Parse("@block\n" + string.Join("\n", lines) + "\n", "T.template");
        }

        /// <summary>A repository with one runtime file and its template, in a temporary directory.</summary>
        private sealed class SampleRepository : IDisposable
        {
            public const string TemplateText =
                "@// A sample.\n"
                + "@block\n"
                + "        /// <summary>Maps.</summary>\n"
                + "        public static async $Task<Result<TNew, E>> Map<T, TNew, E>(\n"
                + "            this Result<T, E> result,\n"
                + "            Func<T, $Task<TNew>> selector$Async)\n"
                + "        {\n"
                + "            return default;\n"
                + "        }\n";

            private readonly string _root;
            private readonly StringWriter _errors = new StringWriter();

            public SampleRepository()
            {
                _root = Path.Combine(Path.GetTempPath(), "nope-asyncoverloads-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path.Combine(_root, "dotnet", "tools", "AsyncOverloads", "Templates", "Result"));
                Directory.CreateDirectory(Path.Combine(_root, "Packages", "Unity-NOPE", "Runtime", "Core", "Result"));
                WriteTemplate(TemplateText);
            }

            public string Errors => _errors.ToString();

            public string Root => _root;

            public string TemplateFile => Path.Combine(_root, "dotnet", "tools", "AsyncOverloads", "Templates", "Result", "Sample.template");

            private string RuntimeFile => Path.Combine(_root, "Packages", "Unity-NOPE", "Runtime", "Core", "Result", "Sample.cs");

            public static SampleRepository Generated()
            {
                var repository = new SampleRepository();
                repository.WriteRuntime(repository.EmptyRuntime());
                Assert.That(repository.Run(write: true), Is.EqualTo(0), repository.Errors);
                return repository;
            }

            public string EmptyRuntime()
            {
                return "using System;\n"
                    + "\n"
                    + "#if NOPE_UNITASK " + Marker + "\n"
                    + "#endif\n"
                    + "\n"
                    + "#if NOPE_AWAITABLE " + Marker + "\n"
                    + "#endif\n"
                    + "\n"
                    + "namespace N\n"
                    + "{\n"
                    + "    public static partial class S\n"
                    + "    {\n"
                    + "        public static int Sync() => 0;\n"
                    + "\n"
                    + "#if NOPE_UNITASK " + Marker + "\n"
                    + "#endif\n"
                    + "\n"
                    + "#if NOPE_AWAITABLE " + Marker + "\n"
                    + "#endif\n"
                    + "    }\n"
                    + "}\n";
            }

            public int Run(bool write, IReadOnlyList<HandWritten.Entry> handWritten = null)
            {
                _errors.GetStringBuilder().Clear();
                return AsyncOverloads.Program.Run(_root, write, new StringWriter(), _errors, handWritten ?? Array.Empty<HandWritten.Entry>());
            }

            public void WriteTemplate(string text) => File.WriteAllText(TemplateFile, text);

            public void WriteRuntime(string text) => File.WriteAllText(RuntimeFile, text);

            public string ReadRuntime() => File.ReadAllText(RuntimeFile);

            public void WriteFile(string path, string text) => File.WriteAllText(Path.Combine(_root, path), text);

            public void Dispose()
            {
                Directory.Delete(_root, recursive: true);
            }
        }
    }
}
