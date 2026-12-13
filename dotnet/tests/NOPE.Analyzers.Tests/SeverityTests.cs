using System;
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
    /// options of a build make of it. NOPE001 is a warning. NOPE002 to NOPE008 are off until a project names them.
    /// The options are the ones a build sets: -warnaserror, a ruleset line, a .globalconfig line, -nowarn.
    /// Every case here starts from the options the compiler derives from a command line: nothing turns
    /// a rule on behind the case's back (Kit/AnalyzerCase.cs does that for the other fixtures).
    /// </summary>
    [TestFixture]
    public class SeverityTests
    {
        private const string EveryRule = @"
    async Task M(int bonus)
    {
        Save(); // expect NOPE001
        try { await WorkTask(); }
        catch (Exception) { } // expect NOPE002
        Log(Save().Value); // expect NOPE003
        Use(Save().Map(x => x + bonus)); // expect NOPE004
        _ = Save().Tap(new Action<int>(async x => await Task.Yield())); // expect NOPE006
        Use(default(Result<int, string>)); // expect NOPE007
        Use(Result<int, string>.Failure(null)); // expect NOPE008
    }";

        private const string EveryAnalyzerAnError = "dotnet_analyzer_diagnostic.severity = error";

        private static readonly string LoweringRuleset = "/ruleset:" + Path.Combine("WarningsAsErrors", "WarningsAsErrors.ruleset");
        private static readonly string RaisingRuleset = "/ruleset:" + Path.Combine("Raised", "Raised.ruleset");

        /// <summary>What is reported under the options the compiler derives from <paramref name="arguments"/> (Kit/Probe.cs): "NOPE001 Warning, NOPE002 Info".</summary>
        private static string Run(params string[] arguments)
        {
            return Text(AnalyzerCase.Of(World.With(EveryRule)).Options(_ => Probe.Options(arguments)).Run().Findings);
        }

        /// <summary>The same with a .globalconfig that holds <paramref name="lines"/>, as <c>Assets/Default.globalconfig</c> in Unity.</summary>
        private static string RunWithConfig(string lines, params string[] arguments)
        {
            return Text(AnalyzerCase.Of(World.With(EveryRule))
                .Options(_ => Probe.Options(arguments))
                .Config("Assets/Default.globalconfig", "is_global = true\n" + lines + "\n")
                .Run()
                .Findings);
        }

        /// <summary>What is reported when a ruleset sets these rules: the compiler turns each ruleset line into one of these options.</summary>
        private static string RunWith(ReportDiagnostic severity, params string[] rules)
        {
            var specific = rules.ToDictionary(rule => rule, _ => severity);
            return Text(AnalyzerCase.Of(World.With(EveryRule)).Options(_ => Probe.Options().WithSpecificDiagnosticOptions(specific)).Run().Findings);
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

            var finding = AnalyzerCase.Of(World.With(EveryRule)).Options(_ => Probe.Options("/warnaserror+")).Run().Single();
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

        /// <summary>
        /// A .globalconfig line that names a rule, next to a line for many rules. From Roslyn 3.11 on the
        /// named line wins. Roslyn 3.8 and 3.9 take a rule for configured only when the options of the
        /// compilation name it (a ruleset, the command line) or a section of an .editorconfig does, so
        /// there the line for many rules has the last word and the ignored result stays an error
        /// (review of PR #154). Each host says here what it does; a new host has to be added by hand.
        /// </summary>
        private static string NamedInAGlobalConfigNextToALineForManyRules()
        {
            switch (HostTests.Declared())
            {
                case "3.8.0": return "NOPE001 Error";
                case "4.3.1": return "NOPE001 Info";
                case "5.6.0": return "NOPE001 Info";
                default: throw new InvalidOperationException("No expectation for the compiler " + HostTests.Declared());
            }
        }

        [Test]
        public void Severity_IgnoredResultNamedInAGlobalConfig_NextToTheLineForEveryAnalyzer_WinsOnlyFromRoslyn311On()
        {
            var expected = NamedInAGlobalConfigNextToALineForManyRules();

            Assert.AreEqual(expected, RunWithConfig(EveryAnalyzerAnError + "\ndotnet_diagnostic.NOPE001.severity = suggestion"));
            Assert.AreEqual(expected, RunWithConfig("dotnet_diagnostic.NOPE001.severity = suggestion\n" + EveryAnalyzerAnError));
            Assert.AreEqual(expected, RunWithConfig(EveryAnalyzerAnError + "\ndotnet_diagnostic.NOPE001.severity = suggestion", "/warnaserror+"));
        }

        [Test]
        public void Severity_IgnoredResultNamedInASecondGlobalConfig_NextToTheLineForEveryAnalyzer_WinsOnlyFromRoslyn311On()
        {
            var findings = AnalyzerCase.Of(World.With(EveryRule))
                .Options(_ => Probe.Options())
                .Config("Assets/Default.globalconfig", "is_global = true\n" + EveryAnalyzerAnError + "\n")
                .Config("Assets/Game/Game.globalconfig", "is_global = true\ndotnet_diagnostic.NOPE001.severity = suggestion\n")
                .Run()
                .Findings;

            Assert.AreEqual(NamedInAGlobalConfigNextToALineForManyRules(), Text(findings));
        }

        [Test]
        public void Severity_IgnoredResultNamedInAGlobalConfig_NextToTheLineForCategoryNope_WinsOnlyFromRoslyn311On()
        {
            Assert.AreEqual(
                NamedInAGlobalConfigNextToALineForManyRules(),
                RunWithConfig("dotnet_analyzer_diagnostic.category-NOPE.severity = error\ndotnet_diagnostic.NOPE001.severity = suggestion"));
        }

        /// <summary>The ruleset line of the CHANGELOG lowers the rule next to a line for many rules on every compiler: the compiler turns it into an option of the compilation.</summary>
        [Test]
        public void Severity_IgnoredResultLoweredInARuleset_NextToTheLineForEveryAnalyzer_IsInfoOnEveryCompiler()
        {
            Assert.AreEqual("NOPE001 Info", RunWithConfig(EveryAnalyzerAnError, LoweringRuleset));
            Assert.AreEqual("NOPE001 Info", RunWithConfig(EveryAnalyzerAnError, LoweringRuleset, "/warnaserror+"));
            Assert.AreEqual("NOPE001 Info", RunWithConfig("dotnet_analyzer_diagnostic.category-NOPE.severity = error", LoweringRuleset));
        }

        /// <summary>So does a line for the category of the rules: the narrower of two lines for many rules wins, on every compiler.</summary>
        [Test]
        public void Severity_CategoryNopeLowered_NextToTheLineForEveryAnalyzer_IsInfoOnEveryCompiler()
        {
            Assert.AreEqual("NOPE001 Info", RunWithConfig(EveryAnalyzerAnError + "\ndotnet_analyzer_diagnostic.category-NOPE.severity = suggestion"));
            Assert.AreEqual("NOPE001 Info", RunWithConfig("dotnet_analyzer_diagnostic.category-NOPE.severity = suggestion\n" + EveryAnalyzerAnError));
        }

        /// <summary>The command line names the rule, so the line for many rules does not reach it: -nowarn silences it, -warnaserror- leaves it a warning.</summary>
        [Test]
        public void Severity_IgnoredResultNamedOnTheCommandLine_NextToTheLineForEveryAnalyzer_IsWhatTheCommandLineSays()
        {
            Assert.AreEqual("", RunWithConfig(EveryAnalyzerAnError, "/nowarn:NOPE001"));
            Assert.AreEqual("NOPE001 Warning", RunWithConfig(EveryAnalyzerAnError, "/warnaserror-:NOPE001"));
        }

        /// <summary>A rule that a .globalconfig turns off is gone before the line for many rules is looked at, on every compiler.</summary>
        [Test]
        public void Severity_IgnoredResultTurnedOffInAGlobalConfig_NextToTheLineForEveryAnalyzer_ReportsNothing()
        {
            Assert.AreEqual("", RunWithConfig(EveryAnalyzerAnError + "\ndotnet_diagnostic.NOPE001.severity = none"));
        }

        /// <summary>A section of an .editorconfig that names the rule counts as configured on every compiler.</summary>
        [Test]
        public void Severity_IgnoredResultNamedInAnEditorConfigSection_NextToTheLineForEveryAnalyzer_IsInfoOnEveryCompiler()
        {
            var findings = AnalyzerCase.Of(World.With(EveryRule))
                .Options(_ => Probe.Options())
                .Config("Assets/Default.globalconfig", "is_global = true\n" + EveryAnalyzerAnError + "\n")
                .Config(".editorconfig", "root = true\n[*.cs]\ndotnet_diagnostic.NOPE001.severity = suggestion\n")
                .Run()
                .Findings;

            Assert.AreEqual("NOPE001 Info", Text(findings));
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
            Assert.AreEqual("NOPE001 Warning, NOPE002 Warning, NOPE003 Warning, NOPE004 Warning, NOPE006 Warning, NOPE007 Warning, NOPE008 Warning", Run(RaisingRuleset));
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
            Assert.AreEqual("NOPE001 Error, NOPE002 Error, NOPE003 Error, NOPE004 Error, NOPE006 Error, NOPE007 Error, NOPE008 Error", Run(RaisingRuleset, "/warnaserror+"));
        }

        /// <summary>-warnaserror+:NOPE002 names the rule, so it turns it on, as an error.</summary>
        [Test]
        public void Severity_WarningsAsErrorsForTheRulesByName_IsAnError()
        {
            Assert.AreEqual("NOPE001 Error, NOPE002 Error", Run("/warnaserror+:NOPE001,NOPE002"));
            Assert.AreEqual("NOPE001 Warning, NOPE003 Error", Run("/warnaserror+:NOPE003"));
            Assert.AreEqual("NOPE001 Warning, NOPE006 Error, NOPE007 Error, NOPE008 Error", Run("/warnaserror+:NOPE006,NOPE007,NOPE008"));
            Assert.AreEqual("NOPE001 Warning, NOPE007 Error", Run("/warnaserror+:NOPE007"));
        }

        /// <summary>NOPE003 is off as NOPE002 is, and only a line that names it turns it on.</summary>
        [Test]
        public void Severity_UncheckedValueNamed_IsOnAtThatSeverity()
        {
            Assert.AreEqual("NOPE001 Warning, NOPE003 Info", RunWithConfig("dotnet_diagnostic.NOPE003.severity = suggestion"));
            Assert.AreEqual("NOPE001 Warning, NOPE003 Warning", RunWithConfig("dotnet_diagnostic.NOPE003.severity = warning"));
            Assert.AreEqual("NOPE001 Warning, NOPE003 Warning", RunWith(ReportDiagnostic.Warn, "NOPE003"));
            Assert.AreEqual("NOPE001 Warning, NOPE002 Info, NOPE003 Info", RunWith(ReportDiagnostic.Info, "NOPE002", "NOPE003"));
            Assert.AreEqual("NOPE001 Warning", RunWith(ReportDiagnostic.Suppress, "NOPE003"));
            Assert.AreEqual("NOPE001 Error, NOPE003 Error", RunWithConfig("dotnet_diagnostic.NOPE003.severity = warning", "/warnaserror+"));
            Assert.AreEqual("NOPE001 Error, NOPE003 Info", RunWithConfig("dotnet_diagnostic.NOPE003.severity = suggestion", "/warnaserror+"));
            Assert.AreEqual("NOPE001 Error", RunWithConfig("dotnet_analyzer_diagnostic.category-NOPE.severity = error"));
            Assert.AreEqual(
                "NOPE001 Error, NOPE003 Warning",
                RunWithConfig("dotnet_analyzer_diagnostic.severity = error\ndotnet_diagnostic.NOPE003.severity = warning"));
        }

        /// <summary>NOPE004 is off as NOPE002 and NOPE003 are, and only a line that names it turns it on.</summary>
        [Test]
        public void Severity_CapturingLambdaNamed_IsOnAtThatSeverity()
        {
            Assert.AreEqual("NOPE001 Warning, NOPE004 Info", RunWithConfig("dotnet_diagnostic.NOPE004.severity = suggestion"));
            Assert.AreEqual("NOPE001 Warning, NOPE004 Warning", RunWithConfig("dotnet_diagnostic.NOPE004.severity = warning"));
            Assert.AreEqual("NOPE001 Warning, NOPE004 Warning", RunWith(ReportDiagnostic.Warn, "NOPE004"));
            Assert.AreEqual("NOPE001 Warning, NOPE003 Info, NOPE004 Info", RunWith(ReportDiagnostic.Info, "NOPE003", "NOPE004"));
            Assert.AreEqual("NOPE001 Warning", RunWith(ReportDiagnostic.Suppress, "NOPE004"));
            Assert.AreEqual("NOPE001 Error, NOPE004 Error", RunWithConfig("dotnet_diagnostic.NOPE004.severity = warning", "/warnaserror+"));
            Assert.AreEqual("NOPE001 Error, NOPE004 Info", RunWithConfig("dotnet_diagnostic.NOPE004.severity = suggestion", "/warnaserror+"));
            Assert.AreEqual("NOPE001 Warning, NOPE004 Error", Run("/warnaserror+:NOPE004"));
            Assert.AreEqual(
                "NOPE001 Error, NOPE004 Warning",
                RunWithConfig("dotnet_analyzer_diagnostic.severity = error\ndotnet_diagnostic.NOPE004.severity = warning"));
        }

        /// <summary>
        /// NOPE005 is off as NOPE002 to NOPE004 are, and only a line that names it turns it on. It needs
        /// UnityEngine.Object, so it has its own source, which every other rule leaves alone.
        /// </summary>
        [Test]
        public void Severity_MaybeOfUnityObjectNamed_IsOnAtThatSeverity()
        {
            string RunUnity(string config, params string[] arguments)
            {
                var source = World.With(@"
    public Texture2D icon;

    void M()
    {
        Log(Maybe<Texture2D>.From(icon)); // expect NOPE005
    }");
                var unity = AnalyzerCase.Of(source).Referencing(UnityObjects.All).Options(_ => Probe.Options(arguments));
                if (config != null) unity = unity.Config("Assets/Default.globalconfig", "is_global = true\n" + config + "\n");
                return Text(unity.Run().Findings);
            }

            Assert.AreEqual("", RunUnity(null));
            Assert.AreEqual("", RunUnity(null, "/warnaserror+"));
            Assert.AreEqual("", RunUnity(EveryAnalyzerAnError));
            Assert.AreEqual("", RunUnity("dotnet_analyzer_diagnostic.category-NOPE.severity = error"));
            Assert.AreEqual("NOPE005 Info", RunUnity("dotnet_diagnostic.NOPE005.severity = suggestion"));
            Assert.AreEqual("NOPE005 Warning", RunUnity("dotnet_diagnostic.NOPE005.severity = warning"));
            Assert.AreEqual("NOPE005 Error", RunUnity("dotnet_diagnostic.NOPE005.severity = warning", "/warnaserror+"));
            Assert.AreEqual("NOPE005 Info", RunUnity("dotnet_diagnostic.NOPE005.severity = suggestion", "/warnaserror+"));
            Assert.AreEqual("NOPE005 Warning", RunUnity(null, RaisingRuleset));
            Assert.AreEqual("NOPE005 Error", RunUnity(null, "/warnaserror+:NOPE005"));
            Assert.AreEqual("", RunUnity(null, RaisingRuleset, "/nowarn:NOPE005"));
        }

        /// <summary>NOPE006 to NOPE008 (#306) are off as NOPE002 is, and only a line that names one turns it on.</summary>
        [TestCase("NOPE006")]
        [TestCase("NOPE007")]
        [TestCase("NOPE008")]
        public void Severity_Issue306RuleNamed_IsOnAtThatSeverity(string id)
        {
            Assert.AreEqual("NOPE001 Warning, " + id + " Info", RunWithConfig("dotnet_diagnostic." + id + ".severity = suggestion"));
            Assert.AreEqual("NOPE001 Warning, " + id + " Warning", RunWithConfig("dotnet_diagnostic." + id + ".severity = warning"));
            Assert.AreEqual("NOPE001 Warning, " + id + " Error", RunWithConfig("dotnet_diagnostic." + id + ".severity = error"));
            Assert.AreEqual("NOPE001 Warning, " + id + " Warning", RunWith(ReportDiagnostic.Warn, id));
            Assert.AreEqual("NOPE001 Warning, " + id + " Info", RunWith(ReportDiagnostic.Info, id));
            Assert.AreEqual("NOPE001 Warning, " + id + " Hidden", RunWith(ReportDiagnostic.Hidden, id));
            Assert.AreEqual("NOPE001 Warning", RunWith(ReportDiagnostic.Suppress, id));
            Assert.AreEqual("NOPE001 Error, " + id + " Error", RunWithConfig("dotnet_diagnostic." + id + ".severity = warning", "/warnaserror+"));
            Assert.AreEqual("NOPE001 Error, " + id + " Info", RunWithConfig("dotnet_diagnostic." + id + ".severity = suggestion", "/warnaserror+"));
            Assert.AreEqual(
                "NOPE001 Error, " + id + " Warning",
                RunWithConfig("dotnet_analyzer_diagnostic.severity = error\ndotnet_diagnostic." + id + ".severity = warning"));
            Assert.AreEqual(id + " Error", Run("/warnaserror+:" + id, "/nowarn:NOPE001"));
            Assert.AreEqual("NOPE001 Warning", Run("/warnaserror+:" + id, "/nowarn:" + id));
        }

        /// <summary>A line for many rules, a category line or -warnaserror never turns NOPE006 to NOPE008 on.</summary>
        [Test]
        public void Severity_Issue306Rules_StayOffUnderEveryLineForManyRules()
        {
            Assert.AreEqual("NOPE001 Warning", Run());
            Assert.AreEqual("NOPE001 Error", Run("/warnaserror+"));
            Assert.AreEqual("NOPE001 Error", RunWithConfig("dotnet_analyzer_diagnostic.severity = error"));
            Assert.AreEqual("NOPE001 Error", RunWithConfig("dotnet_analyzer_diagnostic.category-NOPE.severity = error"));
            Assert.AreEqual("NOPE001 Info", RunWithConfig("dotnet_analyzer_diagnostic.category-NOPE.severity = suggestion"));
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
            var findings = AnalyzerCase.Of(World.With(EveryRule)).Options(_ => Probe.Options(RaisingRuleset, "/warnaserror+")).Run().Findings;

            Assert.AreEqual(DiagnosticSeverity.Warning, findings.Single(finding => finding.Id == "NOPE001").DefaultSeverity);
            Assert.AreEqual(DiagnosticSeverity.Info, findings.Single(finding => finding.Id == "NOPE002").DefaultSeverity);
            Assert.AreEqual(DiagnosticSeverity.Info, findings.Single(finding => finding.Id == "NOPE006").DefaultSeverity);
            Assert.AreEqual(DiagnosticSeverity.Info, findings.Single(finding => finding.Id == "NOPE007").DefaultSeverity);
            Assert.AreEqual(DiagnosticSeverity.Info, findings.Single(finding => finding.Id == "NOPE008").DefaultSeverity);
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

        /// <summary>NOPE006 to NOPE008 turned on: one place is silenced with a pragma or with SuppressMessage, the others are reported.</summary>
        [TestCase("")]
        [TestCase("/warnaserror+")]
        public void Severity_Issue306RulesOnePlaceSilenced_ReportsTheOthers(string argument)
        {
            // The plain -warnaserror+ goes first: the compiler drops the -warnaserror+:id options before it.
            var arguments = new List<string>();
            if (argument.Length > 0) arguments.Add(argument);
            arguments.Add("/warnaserror+:NOPE006,NOPE007,NOPE008");

            var outcome = AnalyzerCase.Of(World.With(@"
    void Pragma()
    {
#pragma warning disable NOPE006, NOPE007, NOPE008
        _ = Save().Tap(new Action<int>(async x => await WorkTask()));
        Use(default(Result<int, string>));
        Use(Result<int, string>.Failure(null));
#pragma warning restore NOPE006, NOPE007, NOPE008
        _ = Save().Tap(new Action<int>(async x => await WorkTask())); // expect NOPE006
        Use(default(Result<int, string>)); // expect NOPE007
        Use(Result<int, string>.Failure(null)); // expect NOPE008
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(""NOPE"", ""NOPE006"", Justification = ""fire and forget on purpose"")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage(""NOPE"", ""NOPE007"", Justification = ""a placeholder"")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage(""NOPE"", ""NOPE008"", Justification = ""the caller reads no error"")]
    void Attribute()
    {
        _ = Save().Tap(new Action<int>(async x => await WorkTask()));
        Use(default(Result<int, string>));
        Use(Result<int, string>.Failure(null));
    }")).Options(_ => Probe.Options(arguments.ToArray())).Verify();

            Assert.AreEqual(3, outcome.Findings.Count);
            Assert.IsTrue(outcome.Findings.All(finding => finding.Severity == DiagnosticSeverity.Error), "-warnaserror+:id makes each of them an error");
        }
    }
}
