using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NOPE.Tools.ApiCoverage;
using NOPE.Tools.BehaviorMutants;
using NUnit.Framework;

namespace NOPE.Tools.Tests
{
    public sealed class BehaviorMutantsTests
    {
        private const string Source =
            "class C\n"
            + "{\n"
            + "    int First(int x)\n"
            + "    {\n"
            + "        return x + 1;\n"
            + "    }\n"
            + "\n"
            + "    int Second(int x,\n"
            + "               int y)\n"
            + "    {\n"
            + "        return x + 1;\n"
            + "    }\n"
            + "}\n";

        [Test]
        public void Apply_WithoutAnAnchor_ReplacesTheFirstOccurrence()
        {
            var mutated = Patch.Apply(Source, string.Empty, "return x + 1;", "return x;", out var position);

            Assert.That(mutated, Is.EqualTo(Source.Remove(Source.IndexOf("return x + 1;", StringComparison.Ordinal), 13).Insert(Source.IndexOf("return x + 1;", StringComparison.Ordinal), "return x;")));
            Assert.That(position, Is.EqualTo(Source.IndexOf("return x + 1;", StringComparison.Ordinal)));
        }

        [Test]
        public void Apply_WithAnAnchor_ReplacesTheFirstOccurrenceAfterIt()
        {
            var mutated = Patch.Apply(Source, "int Second(int x, int y)", "return x + 1;", "return y;", out var position);

            Assert.That(position, Is.EqualTo(Source.LastIndexOf("return x + 1;", StringComparison.Ordinal)));
            Assert.That(mutated, Does.Contain("int y)\n    {\n        return y;\n"));
            Assert.That(mutated, Does.Contain("int First(int x)\n    {\n        return x + 1;\n"), "the first overload is untouched");
        }

        [Test]
        public void Apply_IgnoresWhitespaceAndLineBreaks_ButNotTokens()
        {
            Assert.That(Patch.Apply(Source, "int Second ( int x ,int y )", "return x+1 ;", "return 0;"), Does.Contain("return 0;"));
            Assert.Throws<PatchException>(() => Patch.Apply(Source, string.Empty, "return x + 11;", "return 0;"));
            Assert.Throws<PatchException>(() => Patch.Apply(Source, string.Empty, "returnx + 1;", "return 0;"));
        }

        [Test]
        public void Apply_TreatsTheTextLiterally()
        {
            const string source = "var a = b ? c[0] : (d ?? e); // $1 .*";

            Assert.That(Patch.Apply(source, "b ?", "(d ?? e)", "(e)"), Is.EqualTo("var a = b ? c[0] : (e); // $1 .*"));
            Assert.That(Patch.Apply(source, string.Empty, "c[0]", "$1"), Is.EqualTo("var a = b ? $1 : (d ?? e); // $1 .*"));
        }

        [Test]
        public void Apply_FailsWhenTheAnchorIsMissing()
        {
            var error = Assert.Throws<PatchException>(() => Patch.Apply(Source, "int Third(int x)", "return x + 1;", "return 0;"));

            Assert.That(error.Message, Is.EqualTo("anchor not found: int Third(int x)"));
        }

        [Test]
        public void Apply_FailsWhenTheTextIsMissingAfterTheAnchor()
        {
            var error = Assert.Throws<PatchException>(() => Patch.Apply(Source, "int Second(int x, int y)", "int First", "int Zeroth"));

            Assert.That(error.Message, Is.EqualTo("text to replace not found after the anchor: int First"));
        }

        [Test]
        public void Apply_FailsWhenNothingChanges()
        {
            var error = Assert.Throws<PatchException>(() => Patch.Apply(Source, string.Empty, "return x + 1;", "return x + 1;"));

            Assert.That(error.Message, Is.EqualTo("the replacement changes nothing: return x + 1;"));
        }

        [Test]
        public void Catalogue_HoldsThe72MutantsOfTheAudit()
        {
            var catalogue = LoadCatalogue();
            var audit = catalogue.Mutants.Where(mutant => mutant.Added == null).ToList();

            Assert.That(catalogue.Root, Is.EqualTo("Packages/Unity-NOPE/Runtime/Core/"));
            Assert.That(catalogue.Mutants.Select(mutant => mutant.Id), Is.Unique);
            Assert.That(audit.Count, Is.EqualTo(72));
            Assert.That(audit.Count(mutant => mutant.Region == BuildRegions.None), Is.EqualTo(36));
            Assert.That(audit.Count(mutant => mutant.Region == BuildRegions.UniTask), Is.EqualTo(36));
        }

        [Test]
        public void Catalogue_MutantsAddedAfterTheAudit()
        {
            var added = LoadCatalogue().Mutants.Where(mutant => mutant.Added != null).ToList();

            // D15: review of PR #124 (mutant M11). B11, B12, D16, E09-E12, F11, G09, G10: issue #67.
            // B13-B15, D17-D20, F12, F13, G11, G12: issue #64. F02A, CF01-CF28: issue #69.
            // A30, A31, B30, B31, C30, C31, D30, D31, E30-E32, F30-F32: issue #65.
            // A50-A55, B50, C50, E50, F50, F51: issue #68. B70, C70, E70, E71, G70-G80: issue #70.
            // KA01-KA18: issue #146 (the analyzers of the package).
            Assert.That(
                added.Select(mutant => mutant.Id),
                Is.EqualTo(new[]
                {
                    "A30", "A31", "A50", "A51", "A52", "A53", "A54", "A55", "B11", "B12", "B13", "B14",
                    "B15", "B30", "B31", "B50", "B70", "C30", "C31", "C50", "C70", "D15", "D16", "D17", "D18", "D19",
                    "D20", "D30", "D31", "E09", "E10", "E11", "E12", "E30", "E31", "E32", "E50", "E70", "E71", "F02A",
                    "F11", "F12", "F13", "F30", "F31", "F32", "F50", "F51", "G09", "G10", "G11", "G12",
                    "G70", "G71", "G72", "G73", "G74", "G75", "G76", "G77", "G78", "G79", "G80",
                    "CF01", "CF02", "CF03", "CF04", "CF05", "CF06", "CF07", "CF08", "CF09", "CF10",
                    "CF11", "CF12", "CF13", "CF14", "CF15", "CF16", "CF17", "CF18", "CF19", "CF20",
                    "CF21", "CF22", "CF23", "CF24", "CF25", "CF26", "CF27", "CF28",
                    "KA01", "KA02", "KA03", "KA04", "KA05", "KA06", "KA07", "KA08", "KA09", "KA10",
                    "KA11", "KA12", "KA13", "KA14", "KA15", "KA16", "KA17", "KA18",
                }));
            Assert.That(added.Where(mutant => string.IsNullOrWhiteSpace(mutant.Added)).Select(mutant => mutant.Id), Is.Empty);
        }

        [TestCase(BuildRegions.None, NOPE.Tools.BehaviorMutants.Program.UniTaskTestProject)]
        [TestCase(BuildRegions.UniTask, NOPE.Tools.BehaviorMutants.Program.UniTaskTestProject)]
        [TestCase(BuildRegions.Awaitable, NOPE.Tools.BehaviorMutants.Program.AwaitableTestProject)]
        public void TestProjectFor_SelectsTheProjectThatCompilesTheRegion(string region, string expectedProject)
        {
            Assert.That(NOPE.Tools.BehaviorMutants.Program.TestProjectFor(region), Is.EqualTo(expectedProject));
        }

        [Test]
        public void AnalyzerMutants_ArePatchedInTheAnalyzerSources_AndRunAgainstTheAnalyzerTests()
        {
            var catalogue = LoadCatalogue();
            var analyzers = catalogue.Mutants.Where(mutant => mutant.Target == Catalogue.Analyzers).ToList();
            var runtime = catalogue.Mutants.First(mutant => mutant.Target == Catalogue.Runtime);

            Assert.That(analyzers.Select(mutant => mutant.Id), Is.All.StartsWith("KA"), "the prefix #145 gives to #146");
            Assert.That(analyzers, Is.Not.Empty);
            foreach (var mutant in analyzers)
            {
                Assert.That(catalogue.RootOf(mutant), Is.EqualTo("dotnet/src/NOPE.Analyzers/"), mutant.Id);
                Assert.That(NOPE.Tools.BehaviorMutants.Program.TestProjectFor(mutant), Is.EqualTo(NOPE.Tools.BehaviorMutants.Program.AnalyzerTestProject), mutant.Id);
                Assert.That(NOPE.Tools.BehaviorMutants.Program.NoLegacyTests(mutant), Is.EqualTo("there are no legacy tests of the analyzers"), mutant.Id);
                Assert.That(mutant.Recorded[TestSelection.Legacy.Field], Is.EqualTo(Catalogue.Survived), mutant.Id + ": recorded without a run");
            }

            Assert.That(catalogue.RootOf(runtime), Is.EqualTo(catalogue.Root));
            Assert.That(NOPE.Tools.BehaviorMutants.Program.TestProjectFor(runtime), Is.EqualTo(NOPE.Tools.BehaviorMutants.Program.TestProjectFor(runtime.Region)));
            Assert.That(File.Exists(Path.Combine(Repository.Root, NOPE.Tools.BehaviorMutants.Program.AnalyzerTestProject)), Is.True);
        }

        [Test]
        public void NoLegacyTests_OnlyForAwaitableAndAnalyzerMutants()
        {
            Assert.That(NOPE.Tools.BehaviorMutants.Program.NoLegacyTests(new Mutant { Region = BuildRegions.None }), Is.Null);
            Assert.That(NOPE.Tools.BehaviorMutants.Program.NoLegacyTests(new Mutant { Region = BuildRegions.UniTask }), Is.Null);
            Assert.That(NOPE.Tools.BehaviorMutants.Program.NoLegacyTests(new Mutant { Region = BuildRegions.Awaitable }), Is.EqualTo("legacy tests do not compile NOPE_AWAITABLE"));
        }

        [Test]
        public void TestProjectFor_RejectsAnUnknownRegion()
        {
            Assert.Throws<InvalidDataException>(() => NOPE.Tools.BehaviorMutants.Program.TestProjectFor("UNITY_EDITOR"));
        }

        [Test]
        public void Catalogue_NoDoubleInvocationMutantAllocates()
        {
            // The allocation suite is not in the suite selection, but a mutant that allocates would still be
            // killed by any allocation assertion that a test of the runtime makes: invoke twice without new.
            var allocating = LoadCatalogue().Mutants
                .Where(mutant => mutant.Class == "double-invocation" && Regex.IsMatch(mutant.New, @"\bnew\b"))
                .Select(mutant => mutant.Id);

            Assert.That(allocating, Is.Empty);
        }

        [Test]
        public void SuiteSelection_LeavesOutTheTestsThatAreNotTestsOfTheRuntime()
        {
            // The allocation suite fails for any mutant that allocates, whatever it does: B02 and B06 were killed only by it.
            Assert.That(TestSelection.NotRuntimeTests, Is.EqualTo(ApiScanner.NotTests));
            Assert.That(
                TestSelection.Suite.Filter,
                Is.EqualTo("FullyQualifiedName!~NOPE.TestKit.&FullyQualifiedName!~NOPE.Tests.Suite.Kit.&FullyQualifiedName!~NOPE.Tests.Suite.Allocation."));
            Assert.That(NOPE.Tools.Measure.Program.SuiteFilter, Is.EqualTo(TestSelection.Suite.Filter), "Measure measures the same tests");
            Assert.That(TestSelection.Legacy.Filter, Is.EqualTo("FullyQualifiedName!~NOPE.Tests.Suite"));
        }

        [TestCase("Passed!  - Failed:     0, Passed:   670, Skipped:     0, Total:   670", 0, "survived", "0 failed, 670 passed")]
        [TestCase("Failed!  - Failed:     2, Passed:   668, Skipped:     0, Total:   670", 1, "killed", "2 failed, 668 passed")]
        [TestCase(
            "Passed!  - Failed:     0, Passed:   670, Skipped:     0, Total:   670", 1, "killed", "0 failed, 670 passed, exit code 1: a teardown failed (gate 9)",
            Description = "the unobserved-exception fixture fails in [OneTimeTearDown]: no test failed, the run did")]
        [TestCase("C.cs(1,1): error CS0103: The name 'x' does not exist", 1, "compile-error", "error CS0103: The name 'x' does not exist")]
        [TestCase("Build FAILED.", 1, "unknown", "exit code 1, no test summary: Build FAILED.")]
        [TestCase(
            "Passed!  - Failed:     0, Passed:     0, Skipped:     0, Total:     0", 0, "unknown", "no test ran (0 failed, 0 passed), exit code 0",
            Description = "a filter that matches nothing, or tests compiled out: the mutant was not tested, so it did not survive")]
        [TestCase("Passed!  - Failed:     0, Passed:     0, Skipped:   670, Total:   670", 0, "unknown", "no test ran (0 failed, 0 passed), exit code 0")]
        [TestCase("Failed!  - Failed:     0, Passed:     0, Skipped:     0, Total:     0", 1, "unknown", "no test ran (0 failed, 0 passed), exit code 1")]
        public void Classify_ADotnetTestRun(string output, int exitCode, string status, string detail)
        {
            var run = NOPE.Tools.BehaviorMutants.Program.Classify(output, exitCode, false);

            Assert.That(run.Status, Is.EqualTo(status));
            Assert.That(run.Detail, Is.EqualTo(detail));
        }

        [Test]
        public void Classify_ARunWithoutAResultInTime_IsAKill()
        {
            Assert.That(NOPE.Tools.BehaviorMutants.Program.Classify("", -1, true).Status, Is.EqualTo(Catalogue.Killed));
        }

        [Test]
        public void Catalogue_RecordsBothTestSelectionsForEveryMutant()
        {
            var catalogue = LoadCatalogue();

            foreach (var selection in TestSelection.All)
            {
                Assert.That(
                    catalogue.Mutants.Where(mutant => !mutant.Recorded.ContainsKey(selection.Field)).Select(mutant => mutant.Id),
                    Is.Empty, "mutants without a recorded result for the " + selection.Field + " tests");
            }
        }

        [Test]
        public void Catalogue_RecordsTheLegacyResultOfTheAudit()
        {
            var legacy = LoadCatalogue().Mutants.Where(mutant => mutant.Added == null)
                .ToLookup(mutant => mutant.Recorded[TestSelection.Legacy.Field], mutant => mutant.Id);

            // 38 of 72 killed (docs/testing/audit.md, section 4). Five of the 34 others are killed only when the
            // thread pool is slow, because a legacy test then observes an action that was not awaited.
            Assert.That(legacy[Catalogue.Killed].Count(), Is.EqualTo(38));
            Assert.That(legacy[Catalogue.Racy], Is.EquivalentTo(new[] { "A05", "A06", "A07", "A09", "A12" }));
            Assert.That(legacy[Catalogue.Survived].Count(), Is.EqualTo(29));
        }

        [Test]
        public void Catalogue_EveryMutantAppliesToTheSources_InItsRecordedRegion()
        {
            var catalogue = LoadCatalogue();
            var problems = catalogue.Mutants.Select(mutant => Problem(catalogue, mutant)).Where(problem => problem != null).ToList();

            Assert.That(problems, Is.Empty);
        }

        private static string Problem(Catalogue catalogue, Mutant mutant)
        {
            var path = Path.Combine(Repository.Root, catalogue.RootOf(mutant), mutant.File);
            if (!File.Exists(path)) return mutant.Id + ": no such file: " + mutant.File;

            var source = File.ReadAllText(path);
            int position;
            try
            {
                Patch.Apply(source, mutant.Anchor, mutant.Old, mutant.New, out position);
            }
            catch (PatchException error)
            {
                return mutant.Id + ": " + error.Message;
            }

            var line = source.Substring(0, position).Count(character => character == '\n');
            var region = BuildRegions.OfLines(source, mutant.File)[line];
            return region == mutant.Region ? null : mutant.Id + ": the text is in the region " + region + ", the catalogue says " + mutant.Region;
        }

        private static Catalogue LoadCatalogue()
        {
            return Catalogue.Load(Path.Combine(Repository.Root, Catalogue.RelativePath));
        }
    }
}
