using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>What a user sees of the rules: ids, texts, the place of the squiggle. README "Analyzers" documents the same table.</summary>
    [TestFixture]
    public class RuleTableTests
    {
        private static Dictionary<string, DiagnosticDescriptor> Table()
        {
            return Shipped.Analyzers().SelectMany(analyzer => analyzer.SupportedDiagnostics).ToDictionary(rule => rule.Id);
        }

        [Test]
        public void Rules_Ids_AreTheShippedOnes()
        {
            CollectionAssert.AreEquivalent(new[] { "NOPE001", "NOPE002", "NOPE003", "NOPE004", "NOPE005", "NOPE006", "NOPE007", "NOPE008" }, Table().Keys);
        }

        [Test]
        public void Rules_EachAnalyzer_HasOneRule()
        {
            var byAnalyzer = Shipped.Analyzers().ToDictionary(analyzer => analyzer.GetType().Name, analyzer => string.Join(",", analyzer.SupportedDiagnostics.Select(rule => rule.Id)));

            Assert.AreEqual("NOPE001", byAnalyzer["IgnoredResultAnalyzer"]);
            Assert.AreEqual("NOPE002", byAnalyzer["SwallowedCancellationAnalyzer"]);
            Assert.AreEqual("NOPE003", byAnalyzer["UncheckedValueAnalyzer"]);
            Assert.AreEqual("NOPE004", byAnalyzer["CapturingLambdaAnalyzer"]);
            Assert.AreEqual("NOPE005", byAnalyzer["MaybeOfUnityObjectAnalyzer"]);
            Assert.AreEqual("NOPE006", byAnalyzer["AsyncCallbackAnalyzer"]);
            Assert.AreEqual("NOPE007", byAnalyzer["DefaultResultAnalyzer"]);
            Assert.AreEqual("NOPE008", byAnalyzer["NullArgumentAnalyzer"]);
            Assert.AreEqual(8, byAnalyzer.Count);
        }

        [Test]
        public void Rules_Metadata_IsTheDocumentedOne()
        {
            foreach (var rule in Table().Values)
            {
                Assert.AreEqual("NOPE", rule.Category, rule.Id);
                Assert.AreEqual("https://github.com/kwan3854/Unity-NOPE#analyzers", rule.HelpLinkUri, rule.Id);
                Assert.IsNotEmpty(rule.Description.ToString(CultureInfo.InvariantCulture), rule.Id);
                CollectionAssert.IsEmpty(rule.CustomTags.ToList(), rule.Id);
            }

            Assert.AreEqual(DiagnosticSeverity.Warning, Table()["NOPE001"].DefaultSeverity);
            Assert.IsTrue(Table()["NOPE001"].IsEnabledByDefault, "NOPE001 is on without configuration");
            Assert.AreEqual(DiagnosticSeverity.Info, Table()["NOPE002"].DefaultSeverity);
            Assert.IsFalse(Table()["NOPE002"].IsEnabledByDefault, "NOPE002 is off until a project names it");
            Assert.AreEqual(DiagnosticSeverity.Info, Table()["NOPE003"].DefaultSeverity);
            Assert.IsFalse(Table()["NOPE003"].IsEnabledByDefault, "NOPE003 is off until a project names it");
            Assert.AreEqual(DiagnosticSeverity.Info, Table()["NOPE004"].DefaultSeverity);
            Assert.IsFalse(Table()["NOPE004"].IsEnabledByDefault, "NOPE004 is off until a project names it");
            Assert.AreEqual(DiagnosticSeverity.Info, Table()["NOPE005"].DefaultSeverity);
            Assert.IsFalse(Table()["NOPE005"].IsEnabledByDefault, "NOPE005 is off until a project names it");
            Assert.AreEqual("A result is ignored", Table()["NOPE001"].Title.ToString(CultureInfo.InvariantCulture));
            Assert.AreEqual("A catch swallows cancellation", Table()["NOPE002"].Title.ToString(CultureInfo.InvariantCulture));
            Assert.AreEqual("Value or Error is read without a check", Table()["NOPE003"].Title.ToString(CultureInfo.InvariantCulture));
            Assert.AreEqual("A capturing lambda where a state can be passed", Table()["NOPE004"].Title.ToString(CultureInfo.InvariantCulture));
            Assert.AreEqual("Maybe.From of a UnityEngine.Object", Table()["NOPE005"].Title.ToString(CultureInfo.InvariantCulture));
        }

        [Test]
        public void Rules_Issue306Rules_AreOffUntilAProjectNamesThem()
        {
            // #306: on by default, or a warning by default, is the maintainer's decision (CONTRIBUTING.md).
            foreach (var id in new[] { "NOPE006", "NOPE007", "NOPE008" })
            {
                Assert.AreEqual(DiagnosticSeverity.Info, Table()[id].DefaultSeverity, id);
                Assert.IsFalse(Table()[id].IsEnabledByDefault, id + " is off until a project names it");
            }

            Assert.AreEqual("An async lambda is passed as a synchronous callback", Table()["NOPE006"].Title.ToString(CultureInfo.InvariantCulture));
            Assert.AreEqual("A Result is created as default", Table()["NOPE007"].Title.ToString(CultureInfo.InvariantCulture));
            Assert.AreEqual("A Result is created with a constant null", Table()["NOPE008"].Title.ToString(CultureInfo.InvariantCulture));
        }

        [Test]
        public void IgnoredResult_Message_NamesTheTypeAndTheSource()
        {
            var finding = Check.Members(@"
    void M()
    {
        Save(); // expect NOPE001
    }").Single();

            Assert.AreEqual(
                "The Result<int, string> from 'Save' is ignored: a failure would vanish here. Handle it, return it, or discard it explicitly with '_ ='.",
                finding.Message);
        }

        [Test]
        public void IgnoredResult_Message_NamesWhatWasCalled()
        {
            var findings = Check.Members(@"
    async Task M(Func<Task<Result<int, string>>>[] many)
    {
        other.Save(); // expect NOPE001
        saveDelegate(); // expect NOPE001
        saveDelegate.Invoke(); // expect NOPE001
        other?.Save(); // expect NOPE001
        await SaveTask(); // expect NOPE001
        await SaveTask().ConfigureAwait(false); // expect NOPE001
        await (SaveUniTask()); // expect NOPE001
        var task = SaveTask();
        await task; // expect NOPE001
        await task.ConfigureAwait(false); // expect NOPE001
        SaveTask().ConfigureAwait(false); // expect NOPE001
        Save().Map(x => x + 1); // expect NOPE001
        many[0](); // expect NOPE001
        SaveUnit(); // expect NOPE001
        Make<Result<int, string>>(); // expect NOPE001
    }").Findings.Select(finding => finding.Message.Substring(0, finding.Message.IndexOf(" is ignored", System.StringComparison.Ordinal))).ToList();

            CollectionAssert.AreEqual(
                new[]
                {
                    "The Result<int, string> from 'Save'",
                    "The Result<int, string> from 'saveDelegate'",
                    "The Result<int, string> from 'Invoke'",
                    "The Result<int, string> from 'Save'",
                    "The Result<int, string> from 'SaveTask'",
                    "The Result<int, string> from 'SaveTask'",
                    "The Result<int, string> from 'SaveUniTask'",
                    "The Result<int, string> from 'task'",
                    "The Result<int, string> from 'task'",
                    "The Result<int, string> from 'SaveTask'",
                    "The Result<int, string> from 'Map'",
                    "The Result<int, string> from 'many[0]'",
                    "The Result<Unit, Exception> from 'SaveUnit'",
                    "The Result<int, string> from 'Make'",
                },
                findings);
        }

        [Test]
        public void IgnoredResult_Location_IsTheDroppedExpression()
        {
            var findings = Check.Members(@"
    async Task M()
    {
        other.Save(); // expect NOPE001
        await SaveTask(); // expect NOPE001
        other?.Save(); // expect NOPE001
        Action a = () => Save(); // expect NOPE001
    }").Findings;

            CollectionAssert.AreEqual(new[] { "other.Save()", "await SaveTask()", "other?.Save()", "Save()" }, findings.Select(finding => finding.Text).ToList());
        }

        [Test]
        public void SwallowedCancellation_Message_IsTheDocumentedOne()
        {
            var finding = Check.Members(@"
    async Task M()
    {
        try { await WorkTask(); }
        catch (Exception) { } // expect NOPE002
    }").Single();

            Assert.AreEqual(
                "This catch also catches the OperationCanceledException of the awaits in its try block, so a cancelled operation goes on as if it had failed. Catch OperationCanceledException first, or add 'when (!(e is OperationCanceledException))'.",
                finding.Message);
        }

        [Test]
        public void SwallowedCancellation_Location_IsTheCatchKeyword()
        {
            var finding = Check.Members(@"
    async Task M()
    {
        try { await WorkTask(); }
        catch (Exception e) { Log(e); } // expect NOPE002
    }").Single();

            Assert.AreEqual("catch", finding.Text);
            Assert.AreEqual(finding.Line, finding.EndLine);
            Assert.AreEqual(9, finding.Column);
            Assert.AreEqual(14, finding.EndColumn);
        }
    }
}
