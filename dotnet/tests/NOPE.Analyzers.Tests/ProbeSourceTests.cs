using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The probe assemblies that Unity compiles in CI (Assets/Tests/AnalyzerProbe), analyzed here with the
    /// options Unity gives each of them. What these tests accept is what
    /// .github/scripts/check_analyzer_probe.py then demands from the compiler output of every Unity version.
    /// </summary>
    [TestFixture]
    public class ProbeSourceTests
    {
        [Test]
        public void Probe_Folders_AreTheOnesTestedHere()
        {
            var folders = Directory.GetDirectories(Probe.Folder()).Select(Path.GetFileName).OrderBy(name => name, System.StringComparer.Ordinal).ToList();

            CollectionAssert.AreEqual(
                new[] { "BulkAll", "BulkCategory", "Default", "Editor", "GlobalConfig", "Indirect", "Raised", "RaisedAwaitable", "Unrelated", "WarningsAsErrors" },
                folders);
        }

        [Test]
        public void Probe_Raised_ReportsTheMarkedLinesAsWarnings()
        {
            var outcome = Probe.Assembly("Raised").Defining(UniTaskFlavor).Options(_ => Probe.Ruleset("Raised")).Verify();

            Assert.AreEqual(13, outcome.Findings.Count(finding => finding.Id == "NOPE001"));
            Assert.AreEqual(4, outcome.Findings.Count(finding => finding.Id == "NOPE002"));
            Assert.AreEqual(6, outcome.Findings.Count(finding => finding.Id == "NOPE003"));
            Assert.AreEqual(5, outcome.Findings.Count(finding => finding.Id == "NOPE004"));
            Assert.AreEqual(3, outcome.Findings.Count(finding => finding.Id == "NOPE005"));
            Assert.AreEqual(4, outcome.Findings.Count(finding => finding.Id == "NOPE006"));
            Assert.AreEqual(2, outcome.Findings.Count(finding => finding.Id == "NOPE007"));
            Assert.AreEqual(2, outcome.Findings.Count(finding => finding.Id == "NOPE008"));
            CollectionAssert.IsEmpty(outcome.Findings.Where(finding => finding.Severity != DiagnosticSeverity.Warning).ToList());
        }

        [Test]
        public void Probe_Raised_NewestLanguageVersion_ReportsTheSameLines()
        {
            Probe.Assembly("Raised").Defining(UniTaskFlavor).Options(_ => Probe.Ruleset("Raised")).Language(LanguageVersion.Latest).Verify();
        }

        /// <summary>Unity compiles this assembly from 2023.1 on, where NOPE.Runtime has its Awaitable overloads (NOPE_AWAITABLE).</summary>
        [Test]
        public void Probe_RaisedAwaitable_ReportsTheMarkedLinesAsWarnings()
        {
            var outcome = Probe.Assembly("RaisedAwaitable").Referencing(UnityObjects.AllWithAwaitable).Defining(BothFlavors).Options(_ => Probe.Ruleset("RaisedAwaitable")).Verify();

            Assert.AreEqual(2, outcome.Findings.Count(finding => finding.Id == "NOPE001"));
            Assert.AreEqual(1, outcome.Findings.Count(finding => finding.Id == "NOPE002"));
            Assert.AreEqual(1, outcome.Findings.Count(finding => finding.Id == "NOPE003"));
            Assert.AreEqual(1, outcome.Findings.Count(finding => finding.Id == "NOPE004"));
            Assert.AreEqual(1, outcome.Findings.Count(finding => finding.Id == "NOPE005"));
            Assert.AreEqual(0, outcome.Findings.Count(finding => finding.Id == "NOPE006"), "the NOPE006 line is left out with NOPE_UNITASK");
            Assert.AreEqual(1, outcome.Findings.Count(finding => finding.Id == "NOPE007"));
            CollectionAssert.IsEmpty(outcome.Findings.Where(finding => finding.Severity != DiagnosticSeverity.Warning).ToList());
        }

        /// <summary>No ruleset, no .globalconfig, no csc.rsp: the ignored result is a warning, the rules that are off report nothing, the two silenced places are silent.</summary>
        [Test]
        public void Probe_Default_IgnoredResultIsAWarning_SwallowedCancellationIsOff()
        {
            var outcome = Probe.Assembly("Default").Verify();

            var finding = outcome.Single();
            Assert.AreEqual("NOPE001", finding.Id);
            Assert.AreEqual(DiagnosticSeverity.Warning, finding.Severity);
            Assert.IsFalse(File.Exists(Probe.Folder("Default", "Default.ruleset")), "the probe of the defaults must not have a ruleset");
            Assert.IsFalse(File.Exists(Probe.Folder("Default", "csc.rsp")), "the probe of the defaults must not have a csc.rsp");
        }

        /// <summary>What Unity compiles: -warnaserror+ and the ruleset line that lowers NOPE001 to Info. Nothing is an error, and NOPE002 is not reported.</summary>
        [Test]
        public void Probe_WarningsAsErrors_WithTheLoweringLine_Compiles()
        {
            var options = WarningsAsErrors(Probe.Ruleset("WarningsAsErrors", "@" + Path.Combine("WarningsAsErrors", "csc.rsp")));

            var outcome = Probe.Assembly("WarningsAsErrors").Options(_ => options).Verify();

            var finding = outcome.Single();
            Assert.AreEqual("NOPE001", finding.Id);
            Assert.AreEqual(DiagnosticSeverity.Info, finding.Severity);
            Assert.IsFalse(finding.IsWarningAsError);
            CollectionAssert.IsEmpty(
                outcome.CompilerDiagnostics.Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning).Select(AnalyzerCase.Invariant).ToList(),
                "The probe must be free of compiler warnings: with -warnaserror+ each of them fails the Unity job");
        }

        /// <summary>
        /// What Unity cannot show without failing its job: the same assembly without the lowering line does
        /// not compile. The ignored result is an error, and it is the only one: NOPE002 does not fail the build.
        /// </summary>
        [Test]
        public void Probe_WarningsAsErrors_WithoutTheLoweringLine_FailsOnTheIgnoredResultOnly()
        {
            var options = WarningsAsErrors(Probe.Options("@" + Path.Combine("WarningsAsErrors", "csc.rsp")));

            var outcome = Probe.Assembly("WarningsAsErrors").Options(_ => options).Verify();

            var finding = outcome.Single();
            Assert.AreEqual("NOPE001", finding.Id);
            Assert.AreEqual(DiagnosticSeverity.Error, finding.Severity);
            Assert.IsTrue(finding.IsWarningAsError);
        }

        /// <summary>A .globalconfig that names the rules: NOPE001 lowered to Info, NOPE002, NOPE006 and NOPE007 turned on as warnings, NOPE008 at Info.</summary>
        [Test]
        public void Probe_GlobalConfig_LowersTheIgnoredResult_TurnsTheOtherRulesOn()
        {
            var outcome = Probe.Assembly("GlobalConfig").WithGlobalConfig("GlobalConfig").Verify();

            Assert.AreEqual(DiagnosticSeverity.Info, outcome.Findings.Single(finding => finding.Id == "NOPE001").Severity);
            Assert.AreEqual(DiagnosticSeverity.Warning, outcome.Findings.Single(finding => finding.Id == "NOPE002").Severity);
            Assert.AreEqual(DiagnosticSeverity.Warning, outcome.Findings.Single(finding => finding.Id == "NOPE006").Severity);
            Assert.AreEqual(DiagnosticSeverity.Warning, outcome.Findings.Single(finding => finding.Id == "NOPE007").Severity);
            Assert.AreEqual(DiagnosticSeverity.Info, outcome.Findings.Single(finding => finding.Id == "NOPE008").Severity);
            Assert.AreEqual(5, outcome.Findings.Count);
        }

        /// <summary>Every analyzer diagnostic of the category Reliability is an error: the rules are not in it, so the assembly compiles.</summary>
        [Test]
        public void Probe_BulkCategory_ReachesNeitherRule()
        {
            var outcome = Probe.Assembly("BulkCategory").WithGlobalConfig("BulkCategory").Verify();

            var finding = outcome.Single();
            Assert.AreEqual("NOPE001", finding.Id);
            Assert.AreEqual(DiagnosticSeverity.Warning, finding.Severity);
        }

        /// <summary>Every analyzer diagnostic is an error: NOPE002 and NOPE006 to NOPE008 stay off, and the ignored result is silenced in place, so the assembly compiles.</summary>
        [Test]
        public void Probe_BulkAll_LeavesSwallowedCancellationOff()
        {
            var outcome = Probe.Assembly("BulkAll").WithGlobalConfig("BulkAll").Verify();

            CollectionAssert.IsEmpty(outcome.Findings);
        }

        /// <summary>The control of the test above, and what Unity cannot show without failing its job: without the pragma the ignored result is an error, alone.</summary>
        [Test]
        public void Probe_BulkAll_WithoutThePragma_FailsOnTheIgnoredResultOnly()
        {
            var name = Probe.UnityFolder + "BulkAll/EveryAnalyzer.cs";
            var source = File.ReadAllText(Probe.Folder("BulkAll", "EveryAnalyzer.cs"));
            StringAssert.Contains("#pragma warning disable NOPE001", source);

            var outcome = AnalyzerCase.Empty()
                .File(name, source.Replace("#pragma warning disable NOPE001", "").Replace("#pragma warning restore NOPE001", ""))
                .Referencing(UnityObjects.All)
                .Options(_ => Probe.Options())
                .WithGlobalConfig("BulkAll")
                .Run();

            var finding = outcome.Single();
            Assert.AreEqual("NOPE001", finding.Id);
            Assert.AreEqual(DiagnosticSeverity.Error, finding.Severity);
        }

        [Test]
        public void Probe_Unrelated_ReportsNothing()
        {
            var outcome = Probe.Assembly("Unrelated").Referencing(References.WithoutNope.Add(UnityObjects.Reference)).Options(_ => Probe.Ruleset("Unrelated")).Verify();

            CollectionAssert.IsEmpty(outcome.Findings);
        }

        [Test]
        public void Probe_Indirect_ReportsNothing()
        {
            var raised = Probe.Image(Probe.Assembly("Raised"));

            var outcome = Probe.Assembly("Indirect").Referencing(new[] { References.NetStandard, UnityObjects.Reference, raised }).Options(_ => Probe.Ruleset("Indirect")).Verify();

            CollectionAssert.IsEmpty(outcome.Findings);
        }

        /// <summary>The control of the two tests above: the same sources are reported as soon as NOPE.Runtime is referenced.</summary>
        [Test]
        public void Probe_Indirect_WithAReferenceToNope_WouldBeReported()
        {
            var raised = Probe.Image(Probe.Assembly("Raised"));

            var outcome = Probe.Assembly("Indirect").Referencing(new[] { References.NetStandard, UnityObjects.Reference, raised, References.Nope }).Options(_ => Probe.Ruleset("Indirect")).Run();

            Assert.AreEqual("NOPE002", outcome.Single().Id);
        }

        /// <summary>
        /// The probe compiles in every flavor of NOPE.Runtime, as Unity compiles it with the project's defines: neither,
        /// NOPE_UNITASK (the project's own), NOPE_AWAITABLE (the Awaitable jobs), both. NOPE's UniTask overloads exist only
        /// with NOPE_UNITASK and its Awaitable overloads only with NOPE_AWAITABLE, so a probe line that calls one is inside
        /// an #if of its flavor (#84: unguarded, they broke the compile of every Unity job). NOPE.Runtime is compiled here
        /// from its sources with the same defines. The two raised assemblies report exactly their marked lines that the
        /// defines leave in; check_analyzer_probe.py leaves the others out in the same way.
        /// </summary>
        [TestCase("")]
        [TestCase("NOPE_UNITASK")]
        [TestCase("NOPE_AWAITABLE")]
        [TestCase("NOPE_UNITASK;NOPE_AWAITABLE")]
        public void Probe_EveryFlavor_Compiles_RaisedReportItsLines(string defines)
        {
            var symbols = defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            var references = new[] { References.NetStandard, Runtime(symbols), References.UniTask, References.Unity, UnityObjects.Reference };

            foreach (var folder in new[] { "Default", "GlobalConfig", "BulkAll", "BulkCategory", "WarningsAsErrors" })
            {
                var errors = Probe.Assembly(folder).Referencing(references).Defining(symbols).Compile().GetDiagnostics()
                    .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(AnalyzerCase.Invariant).ToList();
                CollectionAssert.IsEmpty(errors, folder + " with " + (defines.Length == 0 ? "no define" : defines));
            }

            var raised = Probe.Assembly("Raised").Referencing(references).Defining(symbols).Options(_ => Probe.Ruleset("Raised")).Verify();
            var awaitable = Probe.Assembly("RaisedAwaitable").Referencing(references).Defining(symbols).Options(_ => Probe.Ruleset("RaisedAwaitable")).Verify();

            Assert.AreEqual(symbols.Contains("NOPE_UNITASK") ? 5 : 4, raised.Findings.Count(finding => finding.Id == "NOPE004"));
            Assert.AreEqual(symbols.Contains("NOPE_AWAITABLE") ? 1 : 0, awaitable.Findings.Count(finding => finding.Id == "NOPE004"));
            Assert.AreEqual(symbols.Contains("NOPE_UNITASK") ? 0 : 1, awaitable.Findings.Count(finding => finding.Id == "NOPE006"));
        }

        /// <summary>The defines of the project (ProjectSettings.asset, Standalone): the flavor of the runtime of <see cref="References.All"/>.</summary>
        private static readonly string[] UniTaskFlavor = { "NOPE_UNITASK" };

        /// <summary>The flavor of the runtime of <see cref="References.AllWithAwaitable"/>.</summary>
        private static readonly string[] BothFlavors = { "NOPE_UNITASK", "NOPE_AWAITABLE" };

        /// <summary>NOPE.Runtime compiled from its sources with <paramref name="symbols"/>, against what Unity gives it.</summary>
        private static MetadataReference Runtime(string[] symbols)
        {
            var runtime = AnalyzerCase.Empty().Named("NOPE.Runtime").Defining(symbols).Referencing(new[] { References.NetStandard, References.UniTask, References.Unity });
            foreach (var file in Directory.GetFiles(References.OutputPath("Runtime"), "*.cs", SearchOption.AllDirectories).OrderBy(file => file, StringComparer.Ordinal))
            {
                runtime.File(file, File.ReadAllText(file));
            }

            return Probe.Image(runtime);
        }

        private static CSharpCompilationOptions WarningsAsErrors(CSharpCompilationOptions options)
        {
            Assert.AreEqual(ReportDiagnostic.Error, options.GeneralDiagnosticOption, "csc.rsp must turn warnings into errors");
            return options;
        }
    }
}
