using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The severity of the rules (#146, "Severity"): the default, and what the compiler's options make of
    /// it. The options are the ones a build sets: -warnaserror, a ruleset or .globalconfig line per rule,
    /// -nowarn.
    /// </summary>
    [TestFixture]
    public class SeverityTests
    {
        private const string BothRules = @"
    async Task M()
    {
        Save(); // expect NOPE001
        try { await WorkTask(); }
        catch (Exception) { } // expect NOPE002
    }";

        /// <summary>The findings under the options the compiler derives from <paramref name="arguments"/> (Kit/Probe.cs).</summary>
        private static IReadOnlyList<Finding> Run(params string[] arguments)
        {
            return AnalyzerCase.Of(World.With(BothRules)).Options(_ => Probe.Options(arguments)).Run().Findings;
        }

        /// <summary>The findings when a ruleset or a .globalconfig sets both rules to <paramref name="perRule"/>.</summary>
        private static IReadOnlyList<Finding> RunWith(ReportDiagnostic perRule)
        {
            var specific = new Dictionary<string, ReportDiagnostic> { ["NOPE001"] = perRule, ["NOPE002"] = perRule };
            return AnalyzerCase.Of(World.With(BothRules)).Options(options => options.WithSpecificDiagnosticOptions(specific)).Run().Findings;
        }

        private static string RaisedRuleset()
        {
            return "/ruleset:" + System.IO.Path.Combine("Raised", "Raised.ruleset");
        }

        private static void AssertAll(IReadOnlyList<Finding> findings, DiagnosticSeverity severity)
        {
            CollectionAssert.AreEqual(new[] { "NOPE001", "NOPE002" }, findings.Select(finding => finding.Id).ToList());
            foreach (var finding in findings)
            {
                Assert.AreEqual(severity, finding.Severity, finding.ToString());
                Assert.AreEqual(DiagnosticSeverity.Info, finding.DefaultSeverity, finding.ToString());
            }
        }

        [Test]
        public void Severity_Default_IsInfo()
        {
            AssertAll(Run(), DiagnosticSeverity.Info);
        }

        /// <summary>The case of a project that compiled with NOPE 1.5.0 and treats warnings as errors: nothing is raised.</summary>
        [Test]
        public void Severity_Default_WithWarningsAsErrors_StaysInfo()
        {
            var findings = Run("/warnaserror+");

            AssertAll(findings, DiagnosticSeverity.Info);
            CollectionAssert.IsEmpty(findings.Where(finding => finding.IsWarningAsError).ToList());
        }

        [Test]
        public void Severity_RulesetWarning_IsAWarning()
        {
            AssertAll(Run(RaisedRuleset()), DiagnosticSeverity.Warning);
        }

        /// <summary>What a default of Warning would mean for that project: its findings stop the build.</summary>
        [Test]
        public void Severity_RulesetWarning_WithWarningsAsErrors_IsAnError()
        {
            AssertAll(Run(RaisedRuleset(), "/warnaserror+"), DiagnosticSeverity.Error);
        }

        [Test]
        public void Severity_WarningsAsErrorsForTheRulesByName_IsAnError()
        {
            AssertAll(Run("/warnaserror+:NOPE001,NOPE002"), DiagnosticSeverity.Error);
        }

        [Test]
        public void Severity_SetPerRule_IsWhatWasSet()
        {
            AssertAll(RunWith(ReportDiagnostic.Warn), DiagnosticSeverity.Warning);
            AssertAll(RunWith(ReportDiagnostic.Error), DiagnosticSeverity.Error);
            AssertAll(RunWith(ReportDiagnostic.Info), DiagnosticSeverity.Info);
            AssertAll(RunWith(ReportDiagnostic.Hidden), DiagnosticSeverity.Hidden);
        }

        [Test]
        public void Severity_Suppressed_ReportsNothing()
        {
            CollectionAssert.IsEmpty(RunWith(ReportDiagnostic.Suppress));
        }

        [Test]
        public void Severity_OneRuleRaised_LeavesTheOtherAlone()
        {
            var findings = AnalyzerCase.Of(World.With(BothRules))
                .Options(options => options.WithSpecificDiagnosticOptions(new Dictionary<string, ReportDiagnostic> { ["NOPE002"] = ReportDiagnostic.Warn }))
                .Run()
                .Findings;

            Assert.AreEqual(DiagnosticSeverity.Info, findings.Single(finding => finding.Id == "NOPE001").Severity);
            Assert.AreEqual(DiagnosticSeverity.Warning, findings.Single(finding => finding.Id == "NOPE002").Severity);
        }

        [Test]
        public void Severity_NoWarnOnTheCommandLine_ReportsNothing()
        {
            var outcome = AnalyzerCase.Of(World.With(BothRules.Replace("// expect NOPE001", "").Replace("// expect NOPE002", "")))
                .Options(_ => Probe.Options("/nowarn:NOPE001,NOPE002"))
                .Verify();

            CollectionAssert.IsEmpty(outcome.Findings);
        }
    }
}
