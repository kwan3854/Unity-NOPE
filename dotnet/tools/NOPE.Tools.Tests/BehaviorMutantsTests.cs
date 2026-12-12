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
            // CF90, CF91: issue #71 (review of PR #143).
            // KA01-KA43: issue #146 (the analyzers of the package; KA19-KA26: the two reviews of PR #154;
            // KA27-KA43: their delta reviews).
            // RA01-RA38: issue #66 (RA38: review of PR #155, H19).
            // KM01-KM10: issue #148.
            // AL01-AL09: issue #72 (the class alloc).
            // KW01-KW28: issue #147 (Unity adapters). KW29-KW34: review of PR #151.
            // SF01-SF06, AL10, AL11: issue #99 (the inline try/catch of MapSafe and BindSafe).
            // PO01-PO19: issue #91 (the parity operators TapError, Check, EnsureWith and GetValueOrDefault; PO15-PO19
            // are the survivors the reviews of PR #208 found).
            // SP01-SP06: issues #105 and #212 (the state-passing overloads of the async shapes).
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
                    "CF21", "CF22", "CF23", "CF24", "CF25", "CF26", "CF27", "CF28", "CF90", "CF91",
                    "KA01", "KA02", "KA03", "KA04", "KA05", "KA06", "KA07", "KA08", "KA09", "KA10",
                    "KA11", "KA12", "KA13", "KA14", "KA15", "KA16", "KA17", "KA18", "KA19", "KA20",
                    "KA21", "KA22", "KA23", "KA24", "KA25", "KA26", "KA27", "KA28", "KA29", "KA30",
                    "KA31", "KA32", "KA33", "KA34", "KA35", "KA36", "KA37", "KA38", "KA39", "KA40",
                    "KA41", "KA42", "KA43",
                    "RA01", "RA02", "RA03", "RA04", "RA05", "RA06", "RA07", "RA08", "RA09", "RA10",
                    "RA11", "RA12", "RA13", "RA14", "RA15", "RA16", "RA17", "RA18", "RA19", "RA20",
                    "RA21", "RA22", "RA23", "RA24", "RA25", "RA26", "RA27", "RA28", "RA29", "RA30",
                    "RA31", "RA32", "RA33", "RA34", "RA35", "RA36", "RA37", "RA38",
                    "KM01", "KM02", "KM03", "KM04", "KM05", "KM06", "KM07", "KM08", "KM09", "KM10",
                    "AL01", "AL02", "AL03", "AL04", "AL05", "AL06", "AL07", "AL08", "AL09",
                    "KW01", "KW02", "KW03", "KW04", "KW05", "KW06", "KW07", "KW08", "KW09", "KW10",
                    "KW11", "KW12", "KW13", "KW14", "KW15", "KW16", "KW17", "KW18", "KW19", "KW20",
                    "KW21", "KW22", "KW23", "KW24", "KW25", "KW26", "KW27", "KW28", "KW29", "KW30",
                    "KW31", "KW32", "KW33", "KW34",
                    "SF01", "SF02", "SF03", "SF04", "SF05", "SF06", "AL10", "AL11",
                    "PO01", "PO02", "PO03", "PO04", "PO05", "PO06", "PO07", "PO08", "PO09", "PO10",
                    "PO11", "PO12", "PO13", "PO14", "PO15", "PO16", "PO17", "PO18", "PO19",
                    "SP01", "SP02", "SP03", "SP04", "SP05", "SP06",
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

        [Test]
        public void FilterSelection_RunsTheMatchingTests_AndHasNoRecordedResults()
        {
            // --filter runs one folder of the suite on its own, e.g. the law tests (#71); the catalogue records only suite, legacy and alloc.
            var laws = TestSelection.Matching("FullyQualifiedName~NOPE.Tests.Suite.Laws.");

            Assert.That(laws.Filter, Is.EqualTo("(FullyQualifiedName~NOPE.Tests.Suite.Laws.)&" + TestSelection.Suite.Filter));
            Assert.That(laws.IsRecorded, Is.False);
            Assert.That(laws.Field, Is.Null);
            Assert.That(laws.Name, Is.EqualTo("tests matching FullyQualifiedName~NOPE.Tests.Suite.Laws."));
            Assert.That(TestSelection.All, Does.Not.Contain(laws));
            Assert.That(TestSelection.All.Select(selection => selection.IsRecorded), Is.All.True);
            Assert.That(TestSelection.Suite.Name, Is.EqualTo("suite"));
            Assert.That(TestSelection.Legacy.Name, Is.EqualTo("legacy"));
            Assert.Throws<ArgumentException>(() => TestSelection.Matching(" "));
        }

        [Test]
        public void FilterSelection_KeepsTheExclusionOfTheTestsThatAreNotTestsOfTheRuntime()
        {
            // A broad filter must not count a failure of the kit's self-tests or of the allocation suite as a kill, as --tests suite.
            var wholeSuite = TestSelection.Matching("  FullyQualifiedName~NOPE.Tests.Suite.  ");

            Assert.That(
                wholeSuite.Filter,
                Is.EqualTo(
                    "(FullyQualifiedName~NOPE.Tests.Suite.)&FullyQualifiedName!~NOPE.TestKit."
                    + "&FullyQualifiedName!~NOPE.Tests.Suite.Kit.&FullyQualifiedName!~NOPE.Tests.Suite.Allocation."));
            Assert.That(wholeSuite.Name, Is.EqualTo("tests matching FullyQualifiedName~NOPE.Tests.Suite."));
            foreach (var name in TestSelection.NotRuntimeTests)
            {
                Assert.That(wholeSuite.Filter, Does.Contain("&FullyQualifiedName!~" + name + "."), name);
            }
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\t ")]
        public void Options_ABlankFilter_IsAUsageError_NotACrash(string filter)
        {
            var options = NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { "--filter", filter }, out var problem);

            Assert.That(options, Is.Null);
            Assert.That(problem, Does.StartWith("--filter needs a dotnet test filter"));
        }

        [TestCase("--tests", "suite", "--filter", "FullyQualifiedName~NOPE.Tests.Suite.Laws.")]
        [TestCase("--filter", "FullyQualifiedName~NOPE.Tests.Suite.Laws.", "--tests", "legacy")]
        public void Options_TestsAndFilterTogether_AreAUsageError(string first, string firstValue, string second, string secondValue)
        {
            var options = NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { first, firstValue, second, secondValue }, out var problem);

            Assert.That(options, Is.Null);
            Assert.That(problem, Is.EqualTo("--tests and --filter cannot be combined: --filter selects the tests on its own"));
        }

        [Test]
        public void Options_ReadEveryOption()
        {
            var options = NOPE.Tools.BehaviorMutants.Program.Options.Parse(
                new[] { "--filter", "FullyQualifiedName~NOPE.Tests.Suite.Laws.", "--only", "C01,D02", "--rev", "origin/develop", "--keep" }, out var problem);

            Assert.That(problem, Is.Null);
            Assert.That(options.Selection.Name, Is.EqualTo("tests matching FullyQualifiedName~NOPE.Tests.Suite.Laws."));
            Assert.That(options.Only, Is.EquivalentTo(new[] { "C01", "D02" }));
            Assert.That(options.Revision, Is.EqualTo("origin/develop"));
            Assert.That(options.Keep, Is.True);
            Assert.That(options.Check, Is.False);

            var defaults = NOPE.Tools.BehaviorMutants.Program.Options.Parse(new string[0], out problem);
            Assert.That(problem, Is.Null);
            Assert.That(defaults.Selection, Is.SameAs(TestSelection.Suite));
            Assert.That(defaults.Revision, Is.EqualTo("HEAD"));
            Assert.That(defaults.Only, Is.Null);
            Assert.That(NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { "--tests", "legacy" }, out _).Selection, Is.SameAs(TestSelection.Legacy));
            Assert.That(NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { "--tests", "laws" }, out problem), Is.Null);
            Assert.That(problem, Is.EqualTo("unknown test selection: laws"));
            Assert.That(NOPE.Tools.BehaviorMutants.Program.Options.Parse(new[] { "--filter" }, out problem), Is.Null);
            Assert.That(problem, Is.EqualTo("unknown or incomplete option: --filter"));
        }

        [Test]
        public void AFilterThatMatchesNoTest_FailsTheRunBeforeAnyMutant()
        {
            // dotnet test exits 0 and prints no summary line when its filter matches nothing; with -v q (as the tool runs it)
            // it does not even say so, only that it started the test assembly.
            var quiet = NOPE.Tools.BehaviorMutants.Program.Classify(
                "Test run for /tmp/snapshot/dotnet/tests/NOPE.Tests/bin/Release/net9.0/NOPE.Tests.dll (.NETCoreApp,Version=v9.0)\n"
                + "A total of 1 test files matched the specified pattern.\n",
                0, false);
            var run = NOPE.Tools.BehaviorMutants.Program.Classify(
                "No test matches the given testcase filter `(FullyQualifiedName~NOPE.Tests.Suite.Lwas.)&FullyQualifiedName!~NOPE.TestKit.` in /tmp/NOPE.Tests.dll",
                0, false);
            var laws = TestSelection.Matching("FullyQualifiedName~NOPE.Tests.Suite.Lwas.");

            Assert.That(quiet.Status, Is.EqualTo("unknown"));
            Assert.That(quiet.Detail, Is.EqualTo("no test ran: no test matches the filter, exit code 0"));
            Assert.That(run.Status, Is.EqualTo("unknown"));
            Assert.That(run.Detail, Is.EqualTo("no test ran: no test matches the filter, exit code 0"));
            Assert.That(
                NOPE.Tools.BehaviorMutants.Program.Classify("A total of 1 test files matched the specified pattern.\nBuild FAILED.", 1, false).Detail,
                Does.StartWith("exit code 1, no test summary"),
                "a failed build is not a filter that matched nothing");
            Assert.That(
                NOPE.Tools.BehaviorMutants.Program.BaselineProblem(run, laws),
                Is.EqualTo("No test of the selection ran on the unmutated sources (tests matching FullyQualifiedName~NOPE.Tests.Suite.Lwas.): every mutant would survive untested. Check the filter."));
            Assert.That(
                NOPE.Tools.BehaviorMutants.Program.BaselineProblem(
                    NOPE.Tools.BehaviorMutants.Program.Classify("Passed!  - Failed:     0, Passed:     0, Skipped:     0, Total:     0", 0, false), laws),
                Does.StartWith("No test of the selection ran"));
            Assert.That(
                NOPE.Tools.BehaviorMutants.Program.BaselineProblem(
                    NOPE.Tools.BehaviorMutants.Program.Classify("Failed!  - Failed:     2, Passed:    60, Skipped:     0, Total:    62", 1, false), laws),
                Is.EqualTo("The unmutated sources must pass before mutants are run."));
            Assert.That(
                NOPE.Tools.BehaviorMutants.Program.BaselineProblem(
                    NOPE.Tools.BehaviorMutants.Program.Classify("Passed!  - Failed:     0, Passed:    62, Skipped:     0, Total:    62", 0, false), laws),
                Is.Null);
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
        public void Catalogue_RecordsEveryTestSelectionThatRunsAMutant_AndNoOther()
        {
            var catalogue = LoadCatalogue();

            foreach (var selection in TestSelection.All)
            {
                Assert.That(
                    catalogue.Mutants.Where(mutant => selection.Runs(mutant) && !mutant.Recorded.ContainsKey(selection.Field)).Select(mutant => mutant.Id),
                    Is.Empty, "mutants without a recorded result for the " + selection.Field + " tests");
                Assert.That(
                    catalogue.Mutants.Where(mutant => !selection.Runs(mutant) && mutant.Recorded.ContainsKey(selection.Field)).Select(mutant => mutant.Id),
                    Is.Empty, "mutants with a result for the " + selection.Field + " tests, which do not run them");
            }
        }

        [Test]
        public void AllocSelection_RunsOnlyTheAllocationSuite_AgainstTheMutantsOfTheClassAlloc()
        {
            var catalogue = LoadCatalogue();
            var alloc = catalogue.Mutants.Where(mutant => mutant.Class == Catalogue.AllocClass).ToList();
            var others = catalogue.Mutants.Except(alloc).ToList();

            Assert.That(Catalogue.AllocClass, Is.EqualTo("alloc"));
            Assert.That(TestSelection.Alloc.Field, Is.EqualTo("alloc"));
            Assert.That(TestSelection.Alloc.Filter, Is.EqualTo("FullyQualifiedName~NOPE.Tests.Suite.Allocation."));
            Assert.That(TestSelection.All, Is.EqualTo(new[] { TestSelection.Suite, TestSelection.Legacy, TestSelection.Alloc }));
            Assert.That(alloc.Where(mutant => !TestSelection.Alloc.Runs(mutant)), Is.Empty);
            Assert.That(alloc.Where(mutant => TestSelection.Suite.Runs(mutant) || TestSelection.Legacy.Runs(mutant)), Is.Empty);
            Assert.That(others.Where(mutant => TestSelection.Alloc.Runs(mutant)), Is.Empty);
            Assert.That(others.Where(mutant => !TestSelection.Suite.Runs(mutant) || !TestSelection.Legacy.Runs(mutant)), Is.Empty);

            // --filter (#71) selects tests of behavior, as the suite: it leaves the class alloc out as well.
            var laws = TestSelection.Matching("FullyQualifiedName~NOPE.Tests.Suite.Laws.");
            Assert.That(alloc.Where(mutant => laws.Runs(mutant)), Is.Empty);
            Assert.That(others.Where(mutant => !laws.Runs(mutant)), Is.Empty);
        }

        [Test]
        public void Catalogue_SeededAllocationRegressions_AreAllDetected()
        {
            var alloc = LoadCatalogue().Mutants.Where(mutant => mutant.Class == Catalogue.AllocClass).ToList();

            // Issue #72 asks for at least eight, with these eight kinds among them; AL09 is the Awaitable twin of AL08.
            // AL10 and AL11 (#99) put the closure of MapSafe and the async lambda of BindSafe back.
            Assert.That(alloc.Select(mutant => mutant.Id), Is.EqualTo(new[] { "AL01", "AL02", "AL03", "AL04", "AL05", "AL06", "AL07", "AL08", "AL09", "AL10", "AL11" }));
            Assert.That(alloc.Select(mutant => mutant.Recorded[TestSelection.Alloc.Field]), Is.All.EqualTo(Catalogue.Killed));
            Assert.That(alloc.Take(9).Select(mutant => mutant.Added), Is.All.EqualTo("#72"));
            Assert.That(alloc.Skip(9).Select(mutant => mutant.Added), Is.All.EqualTo("#99"));
            Assert.That(
                alloc.Select(mutant => mutant.Region),
                Is.EqualTo(new[]
                {
                    BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None,
                    BuildRegions.UniTask, BuildRegions.Awaitable, BuildRegions.None, BuildRegions.UniTask,
                }));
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
