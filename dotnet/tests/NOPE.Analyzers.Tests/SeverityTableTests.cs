using System;
using System.IO;
using System.Linq;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The rows of <see cref="SeverityRow"/> in the kit, on the compiler library of this test project.
    /// RealCompilerTests starts the command-line compiler of the same version on the same rows, so a row
    /// that passes in both places shows that the kit reports what the compiler prints (review of PR #154:
    /// the kit used to let a .globalconfig line that names a rule win on every compiler).
    /// </summary>
    [TestFixture]
    public class SeverityTableTests
    {
        [TestCaseSource(typeof(SeverityRow), nameof(SeverityRow.Names))]
        public void SeverityTable_Kit_ReportsWhatTheCompilerOfItsVersionDoes(string name)
        {
            var row = SeverityRow.Named(name);
            var ruleset = Probe.Folder("WarningsAsErrors", "WarningsAsErrors.ruleset");
            var arguments = row.Arguments.Select(argument => argument.Replace(SeverityRow.LoweringRuleset, ruleset)).ToArray();

            var analyzed = AnalyzerCase.Of(World.With(SeverityRow.Source)).Options(_ => Probe.Options(arguments));
            foreach (var file in row.Files) analyzed.Config(file.Key, file.Value);
            var findings = analyzed.Run().Findings;

            Assert.AreEqual(
                row.Expected(Version.Parse(HostTests.Declared())),
                string.Join(", ", findings.Select(finding => finding.Id + " " + finding.Severity)));
        }

        [Test]
        public void SeverityTable_Rows_DifferOnlyWhereAGlobalConfigNamesTheRuleNextToALineForManyRules()
        {
            var differing = SeverityRow.All.Where(row => row.Expected(new Version(3, 9)) != row.Expected(new Version(3, 11))).ToList();

            CollectionAssert.AreEqual(
                new[]
                {
                    "every analyzer = error, .globalconfig line",
                    "every analyzer = error, .globalconfig line in a second file",
                    "category-NOPE = error, .globalconfig line",
                },
                differing.Select(row => row.Name).ToList());
            foreach (var row in differing)
            {
                Assert.AreEqual("NOPE001 Error", row.Expected(new Version(3, 8)), row.Name);
                Assert.AreEqual("NOPE001 Info", row.Expected(new Version(4, 3)), row.Name);
            }
        }

        [Test]
        public void SeverityTable_LoweringRuleset_IsTheOneOfTheUnityProbe()
        {
            StringAssert.Contains("<Rule Id=\"NOPE001\" Action=\"Info\" />", File.ReadAllText(Probe.Folder("WarningsAsErrors", "WarningsAsErrors.ruleset")));
        }
    }
}
