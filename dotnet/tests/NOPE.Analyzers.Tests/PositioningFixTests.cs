using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The criterion of #84 for NOPE004, on the code it was written about: the purchase pipeline of the positioning
    /// benchmark (docs/design/experiments/positioning/Scenarios/NopeScenarios.cs), "as most people write it". Its
    /// lambdas capture two locals; Fix All has to leave the state-passing form, in which nothing is captured.
    ///
    /// That the fixed form allocates nothing is measured, not tested here: the benchmark's Console harness ran on the
    /// file this test produces (set NOPE_FIXED_SCENARIOS to a path to get it), and the pull request of #305 has the numbers.
    /// </summary>
    [TestFixture]
    public class PositioningFixTests
    {
        private const string Id = "NOPE004";
        private const string Key = "NOPE004.State";

        private const string Fixed = @"        public static int Purchase_Closure(World w, int id)
        {
            var player = w.Player;
            return FindItem(w, id)
                .Ensure(player, static (item, player) => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
                .Ensure(player, static (item, player) => item.Price <= player.Gold, GameError.InsufficientGold)
                .Bind(w, static (item, w) => Reserve(w, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }
";

        [Test]
        public void PurchaseClosure_FixAll_IsTheStatePassingForm()
        {
            var before = Scenario("NopeScenarios.cs");
            StringAssert.Contains(".Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)", Method(before), "the scenario is no longer the one with closures");
            CollectionAssert.AreEqual(new[] { Id, Id, Id }, Reported(before, "Purchase_Closure"), "what the analyzer reports in Purchase_Closure before the fix");

            var after = FixCase.Of(before, References.All, LanguageVersion.CSharp9, "BENCH_NOPE")
                .File("Domain.cs", Scenario("Domain.cs"))
                .File("Session.cs", Scenario("Session.cs"))
                .FixedAll(Id, Key)[FixCase.MainFile];

            Fixes.SameText(Fixed, Method(after));
            CollectionAssert.IsEmpty(Reported(after, "Purchase_Closure"), "what the analyzer reports in Purchase_Closure after the fix");

            var kept = Environment.GetEnvironmentVariable("NOPE_FIXED_SCENARIOS");
            if (!string.IsNullOrEmpty(kept)) File.WriteAllText(kept, after);
        }

        private static string Scenario(string file) => FixCase.Lines(File.ReadAllText(References.OutputPath("Positioning", file)));

        /// <summary>Purchase_Closure, from its first line to the line that closes it.</summary>
        private static string Method(string source)
        {
            var start = source.IndexOf("        public static int Purchase_Closure(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "NopeScenarios.cs has no Purchase_Closure");
            const string end = "\n        }\n";
            return source.Substring(start, source.IndexOf(end, start, StringComparison.Ordinal) + end.Length - start);
        }

        /// <summary>The rules reported inside one method of the scenario file, which has to compile.</summary>
        private static string[] Reported(string source, string method)
        {
            var outcome = AnalyzerCase.Of(source)
                .File("Domain.cs", Scenario("Domain.cs"))
                .File("Session.cs", Scenario("Session.cs"))
                .Defining("BENCH_NOPE")
                .Language(LanguageVersion.CSharp9)
                .Run();
            var lines = source.Split('\n');
            var first = Array.FindIndex(lines, line => line.Contains(" " + method + "(")) + 1;
            var last = Array.FindIndex(lines, first, line => line == "        }") + 1;
            return outcome.Findings.Where(finding => finding.Path == FixCase.MainFile && finding.Line >= first && finding.Line <= last).Select(finding => finding.Id).ToArray();
        }
    }
}
