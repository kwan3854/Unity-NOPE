using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The severity of the rules (#146, "Severity"): what a project gets without asking, and what the
    /// options of a build make of it. NOPE001 is a warning. NOPE002 is off until a project names it.
    /// The options are the ones a build sets: -warnaserror, a ruleset line, a .globalconfig line, -nowarn.
    /// Every case here starts from the options the compiler derives from a command line: nothing turns
    /// a rule on behind the case's back (Kit/AnalyzerCase.cs does that for the other fixtures).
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

        private static readonly string LoweringRuleset = "/ruleset:" + Path.Combine("WarningsAsErrors", "WarningsAsErrors.ruleset");
        private static readonly string RaisingRuleset = "/ruleset:" + Path.Combine("Raised", "Raised.ruleset");

        /// <summary>What is reported under the options the compiler derives from <paramref name="arguments"/> (Kit/Probe.cs): "NOPE001 Warning, NOPE002 Info".</summary>
        private static string Run(params string[] arguments)
        {
            return Text(AnalyzerCase.Of(World.With(BothRules)).Options(_ => Probe.Options(arguments)).Run().Findings);
        }

        /// <summary>The same with a .globalconfig that holds <paramref name="lines"/>, as <c>Assets/Default.globalconfig</c> in Unity.</summary>
        private static string RunWithConfig(string lines, params string[] arguments)
        {
            return Text(AnalyzerCase.Of(World.With(BothRules))
                .Options(_ => Probe.Options(arguments))
                .Config("Assets/Default.globalconfig", "is_global = true\n" + lines + "\n")
                .Run()
                .Findings);
        }

        /// <summary>What is reported when a ruleset sets these rules: the compiler turns each ruleset line into one of these options.</summary>
        private static string RunWith(ReportDiagnostic severity, params string[] rules)
        {
            var specific = rules.ToDictionary(rule => rule, _ => severity);
            return Text(AnalyzerCase.Of(World.With(BothRules)).Options(_ => Probe.Options().WithSpecificDiagnosticOptions(specific)).Run().Findings);
        }

        private static string Text(IReadOnlyList<Finding> findings)
        {
            return string.Join(", ", findings.Select(finding => finding.Id + " " + finding.Severity));
        }

        [Test]
        public void Severity_Default_IgnoredResultIsAWarning_SwallowedCancellationIsOff()
        {
            Assert.AreEqual("NOPE001 Warning", Run());
        }

        /// <summary>
        /// The project of the CHANGELOG note: it compiled with NOPE 1.5.0, treats warnings as errors and
        /// ignores a result. It no longer compiles. Its catch is not part of that: NOPE002 stays off.
        /// </summary>
        [Test]
        public void Severity_Default_WithWarningsAsErrors_IgnoredResultIsAnError_SwallowedCancellationStaysOff()
        {
            Assert.AreEqual("NOPE001 Error", Run("/warnaserror+"));

            var finding = AnalyzerCase.Of(World.With(BothRules)).Options(_ => Probe.Options("/warnaserror+")).Run().Single();
            Assert.IsTrue(finding.IsWarningAsError, "the compiler prints it as 'error NOPE001' and names it a warning treated as an error");
        }

        /// <summary>The line the CHANGELOG gives that project, in its ruleset form.</summary>
        [Test]
        public void Severity_IgnoredResultLoweredInARuleset_WithWarningsAsErrors_IsInfo()
        {
            Assert.AreEqual("NOPE001 Info", Run(LoweringRuleset, "/warnaserror+"));
            Assert.AreEqual("NOPE001 Info", Run(LoweringRuleset));
        }

        /// <summary>The same line in its .globalconfig form.</summary>
        [Test]
        public void Severity_IgnoredResultLoweredInAGlobalConfig_WithWarningsAsErrors_IsInfo()
        {
            Assert.AreEqual("NOPE001 Info", RunWithConfig("dotnet_diagnostic.NOPE001.severity = suggestion", "/warnaserror+"));
            Assert.AreEqual("NOPE001 Info", RunWithConfig("dotnet_diagnostic.NOPE001.severity = suggestion"));
        }

        [Test]
        public void Severity_IgnoredResultExemptedByName_WithWarningsAsErrors_StaysAWarning()
        {
            Assert.AreEqual("NOPE001 Warning", Run("/warnaserror+", "/warnaserror-:NOPE001"));
        }

        /// <summary>
        /// A project that turns every analyzer diagnostic into an error is in the same class as one that
        /// treats warnings as errors: its ignored results are errors. A line for many rules at once never
        /// turns on a rule that is off, so NOPE002 cannot break that project.
        /// </summary>
        [Test]
        public void Severity_EveryAnalyzerDiagnosticRaised_RaisesIgnoredResult_LeavesSwallowedCancellationOff()
        {
            Assert.AreEqual("NOPE001 Error", RunWithConfig("dotnet_analyzer_diagnostic.severity = error"));
            Assert.AreEqual("NOPE001 Error", RunWithConfig("dotnet_analyzer_diagnostic.severity = error", "/warnaserror+"));
            Assert.AreEqual("NOPE001 Info", RunWithConfig("dotnet_analyzer_diagnostic.severity = suggestion"));
        }

        /// <summary>The rules have a category of their own, so a line for another category does not reach them.</summary>
        [Test]
        public void Severity_CategoryReliabilityRaised_ReachesNeitherRule()
        {
            Assert.AreEqual("NOPE001 Warning", RunWithConfig("dotnet_analyzer_diagnostic.category-Reliability.severity = error"));
        }

        [Test]
        public void Severity_CategoryNopeRaised_RaisesIgnoredResult_LeavesSwallowedCancellationOff()
        {
            Assert.AreEqual("NOPE001 Error", RunWithConfig("dotnet_analyzer_diagnostic.category-NOPE.severity = error"));
        }

        /// <summary>A line that names a rule wins over a line for many rules.</summary>
        [Test]
        public void Severity_IgnoredResultNamed_WinsOverTheLineForEveryAnalyzer()
        {
            Assert.AreEqual(
                "NOPE001 Info",
                RunWithConfig("dotnet_analyzer_diagnostic.severity = error\ndotnet_diagnostic.NOPE001.severity = suggestion"));
        }

        [Test]
        public void Severity_SwallowedCancellationNamedInAGlobalConfig_IsOnAtThatSeverity()
        {
            Assert.AreEqual("NOPE001 Warning, NOPE002 Info", RunWithConfig("dotnet_diagnostic.NOPE002.severity = suggestion"));
            Assert.AreEqual("NOPE001 Warning, NOPE002 Warning", RunWithConfig("dotnet_diagnostic.NOPE002.severity = warning"));
            Assert.AreEqual("NOPE001 Warning, NOPE002 Error", RunWithConfig("dotnet_diagnostic.NOPE002.severity = error"));
            Assert.AreEqual(
                "NOPE001 Error, NOPE002 Warning",
                RunWithConfig("dotnet_analyzer_diagnostic.severity = error\ndotnet_diagnostic.NOPE002.severity = warning"));
        }

        [Test]
        public void Severity_SwallowedCancellationNamedInARuleset_IsOnAtThatSeverity()
        {
            Assert.AreEqual("NOPE001 Warning, NOPE002 Warning", Run(RaisingRuleset));
            Assert.AreEqual("NOPE001 Warning, NOPE002 Info", RunWith(ReportDiagnostic.Info, "NOPE002"));
            Assert.AreEqual("NOPE001 Warning, NOPE002 Hidden", RunWith(ReportDiagnostic.Hidden, "NOPE002"));
            Assert.AreEqual("NOPE001 Warning", RunWith(ReportDiagnostic.Suppress, "NOPE002"));
        }

        /// <summary>Turned on at Info, NOPE002 is not a warning, so -warnaserror does not make it an error; turned on as a warning, it is one.</summary>
        [Test]
        public void Severity_SwallowedCancellationTurnedOn_WithWarningsAsErrors_IsAnErrorOnlyAsAWarning()
        {
            Assert.AreEqual(
                "NOPE001 Error, NOPE002 Info",
                RunWithConfig("dotnet_diagnostic.NOPE002.severity = suggestion", "/warnaserror+"));
            Assert.AreEqual("NOPE001 Error, NOPE002 Error", Run(RaisingRuleset, "/warnaserror+"));
        }

        /// <summary>-warnaserror+:NOPE002 names the rule, so it turns it on, as an error.</summary>
        [Test]
        public void Severity_WarningsAsErrorsForTheRulesByName_IsAnError()
        {
            Assert.AreEqual("NOPE001 Error, NOPE002 Error", Run("/warnaserror+:NOPE001,NOPE002"));
        }

        [Test]
        public void Severity_SetPerRule_IsWhatWasSet()
        {
            Assert.AreEqual("NOPE001 Warning, NOPE002 Warning", RunWith(ReportDiagnostic.Warn, "NOPE001", "NOPE002"));
            Assert.AreEqual("NOPE001 Error, NOPE002 Error", RunWith(ReportDiagnostic.Error, "NOPE001", "NOPE002"));
            Assert.AreEqual("NOPE001 Info, NOPE002 Info", RunWith(ReportDiagnostic.Info, "NOPE001", "NOPE002"));
            Assert.AreEqual("NOPE001 Hidden, NOPE002 Hidden", RunWith(ReportDiagnostic.Hidden, "NOPE001", "NOPE002"));
        }

        [Test]
        public void Severity_Suppressed_ReportsNothing()
        {
            Assert.AreEqual("", RunWith(ReportDiagnostic.Suppress, "NOPE001", "NOPE002"));
            Assert.AreEqual("", RunWith(ReportDiagnostic.Suppress, "NOPE001"));
            Assert.AreEqual("", RunWithConfig("dotnet_diagnostic.NOPE001.severity = none"));
        }

        [Test]
        public void Severity_NoWarnOnTheCommandLine_ReportsNothing()
        {
            Assert.AreEqual("", Run("/nowarn:NOPE001"));
            Assert.AreEqual("", Run("/nowarn:NOPE001,NOPE002"));
            Assert.AreEqual("", Run("/nowarn:NOPE001", "/warnaserror+"));
        }

        /// <summary>The default severities as the descriptors carry them, whatever the options make of a finding.</summary>
        [Test]
        public void Severity_DefaultSeverityOfAFinding_IsTheOneOfItsRule()
        {
            var findings = AnalyzerCase.Of(World.With(BothRules)).Options(_ => Probe.Options(RaisingRuleset, "/warnaserror+")).Run().Findings;

            Assert.AreEqual(DiagnosticSeverity.Warning, findings.Single(finding => finding.Id == "NOPE001").DefaultSeverity);
            Assert.AreEqual(DiagnosticSeverity.Info, findings.Single(finding => finding.Id == "NOPE002").DefaultSeverity);
        }

        /// <summary>One place is silenced with a pragma or with SuppressMessage. Both work when the finding is an error.</summary>
        [TestCase("")]
        [TestCase("/warnaserror+")]
        public void Severity_OnePlaceSilenced_ReportsTheOthers(string argument)
        {
            var arguments = argument.Length == 0 ? new string[0] : new[] { argument };

            var outcome = AnalyzerCase.Of(World.With(@"
    void Pragma()
    {
#pragma warning disable NOPE001
        Save();
#pragma warning restore NOPE001
        Save(); // expect NOPE001
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(""NOPE"", ""NOPE001"", Justification = ""the caller checks the store"")]
    void Attribute()
    {
        Save();
    }

    void Neither()
    {
        Save(); // expect NOPE001
    }")).Options(_ => Probe.Options(arguments)).Verify();

            Assert.AreEqual(2, outcome.Findings.Count);
        }
    }
}
