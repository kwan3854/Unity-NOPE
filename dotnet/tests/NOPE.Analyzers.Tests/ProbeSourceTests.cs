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

            CollectionAssert.AreEqual(new[] { "Editor", "Indirect", "Raised", "RaisedAwaitable", "Unrelated", "WarningsAsErrors" }, folders);
        }

        [Test]
        public void Probe_Raised_ReportsTheMarkedLinesAsWarnings()
        {
            var outcome = Probe.Assembly("Raised").Options(_ => Probe.Ruleset("Raised")).Verify();

            Assert.AreEqual(13, outcome.Findings.Count(finding => finding.Id == "NOPE001"));
            Assert.AreEqual(2, outcome.Findings.Count(finding => finding.Id == "NOPE002"));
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
            CollectionAssert.IsEmpty(outcome.Findings.Where(finding => finding.Severity != DiagnosticSeverity.Warning).ToList());
        }

        [Test]
        public void Probe_WarningsAsErrors_DefaultSeverity_CompilesAndStaysInfo()
        {
            var options = Probe.Options("@" + Path.Combine("WarningsAsErrors", "csc.rsp"));
            Assert.AreEqual(ReportDiagnostic.Error, options.GeneralDiagnosticOption, "csc.rsp must turn warnings into errors");

            var outcome = Probe.Assembly("WarningsAsErrors").Options(_ => options).Verify();

            Assert.AreEqual(1, outcome.Findings.Count(finding => finding.Id == "NOPE001"));
            Assert.AreEqual(1, outcome.Findings.Count(finding => finding.Id == "NOPE002"));
            CollectionAssert.IsEmpty(outcome.Findings.Where(finding => finding.Severity != DiagnosticSeverity.Info || finding.IsWarningAsError).ToList());
            CollectionAssert.IsEmpty(
                outcome.CompilerDiagnostics.Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning).Select(AnalyzerCase.Invariant).ToList(),
                "The probe must be free of compiler warnings: with -warnaserror+ each of them fails the Unity job");
        }

        /// <summary>The measurement behind the default severity: the same project with the rules at Warning does not compile.</summary>
        [Test]
        public void Probe_WarningsAsErrors_RulesAtWarning_AreErrors()
        {
            var options = Probe.Ruleset("Raised", "@" + Path.Combine("WarningsAsErrors", "csc.rsp"));

            var outcome = Probe.Assembly("WarningsAsErrors").Options(_ => options).Verify();

            Assert.AreEqual(2, outcome.Findings.Count);
            CollectionAssert.IsEmpty(outcome.Findings.Where(finding => finding.Severity != DiagnosticSeverity.Error).ToList());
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
    }
}
