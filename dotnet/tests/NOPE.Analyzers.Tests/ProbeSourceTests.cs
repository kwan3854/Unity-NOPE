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
            var outcome = Probe.Assembly("Raised").Options(_ => Probe.Ruleset("Raised")).Verify();

            Assert.AreEqual(13, outcome.Findings.Count(finding => finding.Id == "NOPE001"));
            Assert.AreEqual(4, outcome.Findings.Count(finding => finding.Id == "NOPE002"));
            Assert.AreEqual(4, outcome.Findings.Count(finding => finding.Id == "NOPE006"));
            Assert.AreEqual(2, outcome.Findings.Count(finding => finding.Id == "NOPE007"));
            Assert.AreEqual(2, outcome.Findings.Count(finding => finding.Id == "NOPE008"));
            CollectionAssert.IsEmpty(outcome.Findings.Where(finding => finding.Severity != DiagnosticSeverity.Warning).ToList());
        }

        [Test]
        public void Probe_Raised_NewestLanguageVersion_ReportsTheSameLines()
        {
            Probe.Assembly("Raised").Options(_ => Probe.Ruleset("Raised")).Language(LanguageVersion.Latest).Verify();
        }

        [Test]
        public void Probe_RaisedAwaitable_ReportsTheMarkedLinesAsWarnings()
        {
            var outcome = Probe.Assembly("RaisedAwaitable").Options(_ => Probe.Ruleset("RaisedAwaitable")).Verify();

            Assert.AreEqual(2, outcome.Findings.Count(finding => finding.Id == "NOPE001"));
            Assert.AreEqual(1, outcome.Findings.Count(finding => finding.Id == "NOPE002"));
            Assert.AreEqual(1, outcome.Findings.Count(finding => finding.Id == "NOPE006"));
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
            var outcome = Probe.Assembly("Unrelated").Referencing(References.WithoutNope).Options(_ => Probe.Ruleset("Unrelated")).Verify();

            CollectionAssert.IsEmpty(outcome.Findings);
        }

        [Test]
        public void Probe_Indirect_ReportsNothing()
        {
            var raised = Probe.Image(Probe.Assembly("Raised"));

            var outcome = Probe.Assembly("Indirect").Referencing(new[] { References.NetStandard, raised }).Options(_ => Probe.Ruleset("Indirect")).Verify();

            CollectionAssert.IsEmpty(outcome.Findings);
        }

        /// <summary>The control of the two tests above: the same sources are reported as soon as NOPE.Runtime is referenced.</summary>
        [Test]
        public void Probe_Indirect_WithAReferenceToNope_WouldBeReported()
        {
            var raised = Probe.Image(Probe.Assembly("Raised"));

            var outcome = Probe.Assembly("Indirect").Referencing(new[] { References.NetStandard, raised, References.Nope }).Options(_ => Probe.Ruleset("Indirect")).Run();

            Assert.AreEqual("NOPE002", outcome.Single().Id);
        }

        private static CSharpCompilationOptions WarningsAsErrors(CSharpCompilationOptions options)
        {
            Assert.AreEqual(ReportDiagnostic.Error, options.GeneralDiagnosticOption, "csc.rsp must turn warnings into errors");
            return options;
        }
    }
}
