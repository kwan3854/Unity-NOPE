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
                "            if (!completed) return MapCore(asyncResult, selector);",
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

        private static readonly string[] WithForward =
        {
            "        /// <summary>Maps with a state.</summary>",
            "@fastpath",
            "@forward",
            "        public static async $Task<Result<TNew, E>> Map<T, TNew, E, TState>(",
            "            this $Task<Result<T, E>> asyncResult,",
            "            TState state,",
            "            Func<T, TState, $Task<TNew>> selector$Async)",
            "        {",
            "            var result = await asyncResult;",
            "            return await result.Map(state, selector$Async);",
            "        }",
        };

        [Test]
        public void Expand_FastPath_Forward_HandsTheValueOfASucceededReceiver_ToTheOverloadWithAPlainReceiver_Issue105()
        {
            var template = Parse(WithForward);

            Assert.That(template.Expand(0, Backend.UniTask), Is.EqualTo(new[]
            {
                "        /// <summary>Maps with a state.</summary>",
                "#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH",
                "        public static UniTask<Result<TNew, E>> Map<T, TNew, E, TState>(",
                "            this UniTask<Result<T, E>> asyncResult,",
                "            TState state,",
                "            Func<T, TState, UniTask<TNew>> selectorAsync)",
                "        {",
                "            " + FastPath.ForwardComment,
                "            var completed = false;",
                "            Result<T, E> received = default;",
                "            try",
                "            {",
                "                if (asyncResult.Status == UniTaskStatus.Succeeded)",
                "                {",
                "                    received = asyncResult.GetAwaiter().GetResult();",
                "                    completed = true;",
                "                }",
                "            }",
                "            catch (Exception ex)",
                "            {",
                "                return UniTask.FromException<Result<TNew, E>>(ex);",
                "            }",
                string.Empty,
                "            if (!completed) return MapCore(asyncResult, state, selectorAsync);",
                "            return received.Map(state, selectorAsync);",
                "        }",
                string.Empty,
                "        private static async UniTask<Result<TNew, E>> MapCore<T, TNew, E, TState>(",
                "            UniTask<Result<T, E>> asyncResult,",
                "            TState state,",
                "            Func<T, TState, UniTask<TNew>> selectorAsync)",
                "#else",
                "        public static async UniTask<Result<TNew, E>> Map<T, TNew, E, TState>(",
                "            this UniTask<Result<T, E>> asyncResult,",
                "            TState state,",
                "            Func<T, TState, UniTask<TNew>> selectorAsync)",
                "#endif",
                "        {",
                "            var result = await asyncResult;",
                "            return await result.Map(state, selectorAsync);",
                "        }",
            }));
            Assert.That(template.Expand(0, Backend.Awaitable), Is.EqualTo(new[]
            {
                "        /// <summary>Maps with a state.</summary>",
                "        public static async Awaitable<Result<TNew, E>> Map<T, TNew, E, TState>(",
                "            this Awaitable<Result<T, E>> asyncResult,",
                "            TState state,",
                "            Func<T, TState, Awaitable<TNew>> selectorAwaitable)",
                "        {",
                "            var result = await asyncResult;",
                "            return await result.Map(state, selectorAwaitable);",
                "        }",
            }));
        }

        [Test]
        public void Expand_FastPath_Forward_TakesTheCommentOfTheTemplate()
        {
            var lines = new List<string>(WithForward);
            lines.InsertRange(2, new[] { "@comment", "            // #105: a comment of its own.", "@end" });

            var expanded = Parse(lines.ToArray()).Expand(0, Backend.UniTask);

            Assert.That(expanded[7], Is.EqualTo("            // #105: a comment of its own."));
            Assert.That(expanded[9], Is.EqualTo("            Result<T, E> received = default;"));
        }

        [TestCase("@forward", 2, "@forward must follow @fastpath")]
        [TestCase("@fastpath\n@forward\n@forward", 4, "@forward twice")]
        [TestCase("@fastpath\n@forward\n@entry\n        x\n@end", 4, "@entry after @forward")]
        [TestCase("@fastpath\n@entry\n        x\n@end\n@forward", 6, "@forward after @entry")]
        [TestCase("@fastpath\n@forward\n@comment\n        // x\n@end", 4, "@comment twice, or after @entry or @forward")]
        public void Parse_RefusesAForwardOutOfPlace_Issue105(string directives, int line, string expected)
        {
            var lines = new List<string>(directives.Split('\n'));
            lines.AddRange(WithForward.Skip(3));

            var e = Assert.Throws<TemplateException>(() => Parse(lines.ToArray()));
            Assert.That(e.Message, Does.Contain("T.template(" + line + "): " + expected));
        }

        [TestCase("completed")]
        [TestCase("received")]
        [TestCase("ex")]
        public void FastPath_Forward_RefusesAParameterNamedAsALocalOfTheEntry_Issue105(string parameter)
        {
            var lines = (string[])WithForward.Clone();
            lines[5] = "            TState " + parameter + ",";

            var e = Assert.Throws<TemplateException>(() => Parse(lines).Expand(0, Backend.UniTask));
            Assert.That(e.Message, Does.Contain("T.template(3): @fastpath: @forward declares a local '" + parameter + "'"));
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
            // #104 changes Backend.UniTask's condition. The entries of HandWritten.cs are built from it, so the web-request
            // adapter, which still opens with the old condition, fails check until it is changed too.
            using var repository = SampleRepository.Generated();
            repository.WriteFile("Packages/Unity-NOPE/Runtime/Core/Result/Adapter.UniTask.cs", "#if NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK\nclass A { }\n#endif\n");
            var guarded = new Backend("UniTask", "!NOPE_DISABLE_UNITASK && NOPE_UNITASK", "Cysharp.Threading.Tasks", "UniTask", "Async");

            Assert.That(repository.Run(write: false, new[] { HandWritten.Entry.For("Core/Result/Adapter.UniTask.cs", Backend.UniTask, "NOPE_WEBREQUEST_SUPPORT", 1, "test") }), Is.EqualTo(0), repository.Errors);
            Assert.That(repository.Run(write: false, new[] { HandWritten.Entry.For("Core/Result/Adapter.UniTask.cs", guarded, "NOPE_WEBREQUEST_SUPPORT", 1, "test") }), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("Adapter.UniTask.cs(1): a hand-written '#if NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK'"));
            Assert.That(repository.Errors, Does.Contain("has 0 hand-written '#if NOPE_WEBREQUEST_SUPPORT && (!NOPE_DISABLE_UNITASK && NOPE_UNITASK)', the list says 1"));
        }

        [Test]
        public void Check_ComparesAHandWrittenTwin_WithItsUniTaskFile_TheBackendNamesSwapped()
        {
            using var repository = SampleRepository.Generated();
            const string uniTask = "#if M && NOPE_UNITASK\nusing System;\nusing Cysharp.Threading.Tasks;\nusing NOPE.Runtime;\n\nclass A\n{\n    public static async UniTask<int> GetUniTask() => await F();\n}\n#endif\n";
            const string awaitable = "#if M && NOPE_AWAITABLE\nusing System;\nusing NOPE.Runtime;\nusing UnityEngine;\n\nclass A\n{\n    public static async Awaitable<int> GetAwaitable() => await F();\n}\n#endif\n";
            repository.WriteFile("Packages/Unity-NOPE/Runtime/Core/Result/A.UniTask.cs", uniTask);
            repository.WriteFile("Packages/Unity-NOPE/Runtime/Core/Result/A.Awaitable.cs", awaitable.Replace("\n", "\r\n", StringComparison.Ordinal));
            var entries = new[]
            {
                new HandWritten.Entry("Core/Result/A.UniTask.cs", "M && NOPE_UNITASK", 1, "test"),
                new HandWritten.Entry("Core/Result/A.Awaitable.cs", "M && NOPE_AWAITABLE", 1, "test", twinOf: "Core/Result/A.UniTask.cs"),
            };

            // The using of the task type's namespace sorts to another line in each file; that does not count.
            Assert.That(repository.Run(write: false, entries), Is.EqualTo(0), repository.Errors);

            repository.WriteFile("Packages/Unity-NOPE/Runtime/Core/Result/A.Awaitable.cs", awaitable.Replace("await F()", "await G()", StringComparison.Ordinal));
            Assert.That(repository.Run(write: false, entries), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain(
                "Packages/Unity-NOPE/Runtime/Core/Result/A.Awaitable.cs(8): differs from Packages/Unity-NOPE/Runtime/Core/Result/A.UniTask.cs with the backend names swapped."));
            Assert.That(repository.Errors, Does.Contain(
                "file:      public static async Awaitable<int> GetAwaitable() => await G();\n    expected:  public static async Awaitable<int> GetAwaitable() => await F();"));

            Assert.That(repository.Run(write: true, entries), Is.EqualTo(1), "generate reports it too");

            repository.WriteFile("Packages/Unity-NOPE/Runtime/Core/Result/A.Awaitable.cs", awaitable);
            entries[1] = new HandWritten.Entry("Core/Result/A.Awaitable.cs", "M && NOPE_AWAITABLE", 1, "test", twinOf: "Core/Result/Gone.cs");
            Assert.That(repository.Run(write: false, entries), Is.EqualTo(1));
            Assert.That(repository.Errors, Does.Contain("HandWritten.cs: Core/Result/A.Awaitable.cs is the twin of Core/Result/Gone.cs, which has no entry."));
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

            // The hand-written conditions are built from Backend.cs and are BuildRegions keys of their backend's region; and
            // every BuildRegions key that names a backend symbol is one of those conditions, so none is left behind (#104).
            var region = new Dictionary<Backend, string> { [Backend.UniTask] = BuildRegions.UniTask, [Backend.Awaitable] = BuildRegions.Awaitable };
            var known = new HashSet<string> { Backend.UniTask.Condition, Backend.Awaitable.Condition };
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
                Assert.That(known, Does.Contain(key), "BuildRegions.Conditions names a backend in '" + key + "', which is neither a Backend condition nor a HandWritten one");
            }
        }

        [Test]
        public void BuildRegions_ReadsTheMarkedLinesOfEveryRuntimeFile()
        {
            // The marker is a comment after the condition, which BuildRegions leaves out: the generated blocks are in the
            // region of their backend, and the fast path's #else holds only the signature (no rule of BuildRegions changed).
            var marked = 0;
            foreach (var file in Directory.EnumerateFiles(Path.Combine(Repository.RuntimeSources, "Core"), "*.cs", SearchOption.AllDirectories))
            {
                var lines = File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
                var regions = BuildRegions.OfLines(string.Join("\n", lines), file);
                for (var i = 0; i < lines.Length; i++)
                {
                    if (!lines[i].Contains(RuntimeFile.MarkerPrefix, StringComparison.Ordinal)) continue;
                    marked++;
                    var expected = lines[i].StartsWith("#if " + Backend.UniTask.Condition + " ", StringComparison.Ordinal) ? BuildRegions.UniTask : BuildRegions.Awaitable;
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
