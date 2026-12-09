using System.Collections.Generic;
using System.IO;
using System.Linq;
using NOPE.Tools.ApiCoverage;
using NOPE.Tools.Measure;
using NUnit.Framework;

namespace NOPE.Tools.Tests
{
    public sealed class MeasureTests
    {
        private string _directory;
        private SourceMap _sources;

        [SetUp]
        public void WriteSources()
        {
            _directory = Path.Combine(Path.GetTempPath(), "nope-measure-tests-" + Path.GetRandomFileName());
            Directory.CreateDirectory(Path.Combine(_directory, "src", "Sub"));

            // Lines 1-3 none, 4-8 NOPE_UNITASK, 9-11 NOPE_AWAITABLE, 12 none.
            File.WriteAllText(
                Path.Combine(_directory, "src", "Sub", "A.cs"),
                "class A\n{\n    int F() => 1;\n#if NOPE_UNITASK\n    int G() => 2;\n    int H() => 3;\n    int I() => 4;\n#endif\n#if NOPE_AWAITABLE\n    int J() => 5;\n#endif\n}\n");
            File.WriteAllText(Path.Combine(_directory, "src", "B.cs"), "class B\n{\n    int F() => 1;\n}\n");
            _sources = new SourceMap(Path.Combine(_directory, "src"));
        }

        [TearDown]
        public void DeleteSources()
        {
            Directory.Delete(_directory, true);
        }

        [Test]
        public void SourceMap_NamesFileAndRegion_AlsoForAPathFromAnotherCheckout()
        {
            Assert.That(_sources.KeyOf(Path.Combine(_directory, "src", "Sub", "A.cs"), 3), Is.EqualTo(new SourceKey("Sub/A.cs", BuildRegions.None)));
            Assert.That(_sources.KeyOf(Path.Combine(_directory, "src", "Sub", "A.cs"), 5), Is.EqualTo(new SourceKey("Sub/A.cs", BuildRegions.UniTask)));
            Assert.That(_sources.KeyOf("/somewhere/else/checkout/src/Sub/A.cs", 10), Is.EqualTo(new SourceKey("Sub/A.cs", BuildRegions.Awaitable)));
            Assert.That(_sources.KeyOf(@"C:\other\src\B.cs", 3), Is.EqualTo(new SourceKey("B.cs", BuildRegions.None)));

            Assert.Throws<InvalidDataException>(() => _sources.KeyOf("/somewhere/else/C.cs", 1));
            Assert.Throws<InvalidDataException>(() => _sources.KeyOf(Path.Combine(_directory, "src", "B.cs"), 99));
        }

        [Test]
        public void SourceMap_WithoutRegions_PutsEveryLineInNone()
        {
            var kit = new SourceMap(Path.Combine(_directory, "src"), false);

            Assert.That(kit.KeyOf(Path.Combine(_directory, "src", "Sub", "A.cs"), 5), Is.EqualTo(new SourceKey("Sub/A.cs", BuildRegions.None)));
        }

        [Test]
        public void SourceKeys_AreOrderedByFile_ThenNoneUniTaskAwaitable()
        {
            var keys = new SortedSet<SourceKey>
            {
                new SourceKey("B.cs", BuildRegions.None),
                new SourceKey("A.cs", BuildRegions.Awaitable),
                new SourceKey("A.cs", BuildRegions.UniTask),
                new SourceKey("A.cs", BuildRegions.None),
            };

            Assert.That(keys.Select(key => key.ToString()), Is.EqualTo(new[] { "A.cs [none]", "A.cs [NOPE_UNITASK]", "A.cs [NOPE_AWAITABLE]", "B.cs [none]" }));
        }

        [Test]
        public void Coverage_Read_CountsEachLineOnce_PerFileAndRegion()
        {
            var a = Path.Combine(_directory, "src", "Sub", "A.cs");
            var report = Path.Combine(_directory, "coverage.cobertura.xml");
            File.WriteAllText(
                report,
                "<coverage><packages><package><classes>"
                + "<class name=\"A\" filename=\"" + a + "\"><methods><method name=\"F\"><lines><line number=\"3\" hits=\"7\" branch=\"False\" /></lines></method></methods><lines>"
                + "<line number=\"3\" hits=\"7\" branch=\"False\" />"
                + "<line number=\"5\" hits=\"0\" branch=\"True\" condition-coverage=\"0% (0/2)\" />"
                + "<line number=\"6\" hits=\"1\" branch=\"True\" condition-coverage=\"50% (1/2)\" />"
                + "<line number=\"10\" hits=\"0\" branch=\"False\" />"
                + "</lines></class>"
                // The state machine of an async method: the same file, partly the same lines.
                + "<class name=\"A/&lt;G&gt;d__1\" filename=\"" + a + "\"><methods /><lines>"
                + "<line number=\"5\" hits=\"2\" branch=\"True\" condition-coverage=\"100% (2/2)\" />"
                + "<line number=\"7\" hits=\"0\" branch=\"True\" condition-coverage=\"0% (0/4)\" />"
                + "</lines></class>"
                + "</classes></package></packages></coverage>");

            var counts = Coverage.Read(report, _sources);

            Assert.That(counts.Keys.Select(key => key.ToString()), Is.EqualTo(new[] { "Sub/A.cs [none]", "Sub/A.cs [NOPE_UNITASK]", "Sub/A.cs [NOPE_AWAITABLE]" }));
            Assert.That(Describe(counts[new SourceKey("Sub/A.cs", BuildRegions.None)]), Is.EqualTo("lines 1/1, branches 0/0"));
            Assert.That(Describe(counts[new SourceKey("Sub/A.cs", BuildRegions.UniTask)]), Is.EqualTo("lines 2/3, branches 3/8"));
            Assert.That(Describe(counts[new SourceKey("Sub/A.cs", BuildRegions.Awaitable)]), Is.EqualTo("lines 0/1, branches 0/0"));
            Assert.That(Describe(Coverage.Sum(counts.Values)), Is.EqualTo("lines 3/5, branches 3/8"));
        }

        [Test]
        public void Coverage_Read_TakesAFileNameRelativeToTheSourcesOfTheReport()
        {
            // coverlet names the files of an assembly relative to their common directory, which it lists as a source.
            var report = Path.Combine(_directory, "coverage.cobertura.xml");
            File.WriteAllText(
                report,
                "<coverage><sources><source>/nowhere/</source><source>" + Path.Combine(_directory, "src", "Sub") + Path.DirectorySeparatorChar + "</source></sources>"
                + "<packages><package><classes><class name=\"A\" filename=\"A.cs\"><methods /><lines>"
                + "<line number=\"3\" hits=\"1\" branch=\"False\" />"
                + "</lines></class></classes></package></packages></coverage>");

            var counts = Coverage.Read(report, _sources);

            Assert.That(counts.Keys.Select(key => key.ToString()), Is.EqualTo(new[] { "Sub/A.cs [none]" }));
        }

        [Test]
        public void Coverage_Read_FindsARelativeFileNameOfAnotherCheckoutByItsTail()
        {
            var report = Path.Combine(_directory, "coverage.cobertura.xml");
            File.WriteAllText(
                report,
                "<coverage><sources><source>/another/checkout/src/Sub/</source></sources>"
                + "<packages><package><classes><class name=\"A\" filename=\"A.cs\"><methods /><lines>"
                + "<line number=\"3\" hits=\"0\" branch=\"False\" />"
                + "</lines></class></classes></package></packages></coverage>");

            var counts = Coverage.Read(report, _sources);

            Assert.That(counts.Keys.Select(key => key.ToString()), Is.EqualTo(new[] { "Sub/A.cs [none]" }));
        }

        [Test]
        public void CoverageHits_Read_CountsAsTheCoberturaReportOfTheSameRunDoes()
        {
            // The JSON twin of Coverage_Read_CountsEachLineOnce_PerFileAndRegion: line 5 is in a method and in its state
            // machine (the most branches and the most taken of the two count), line 6 has one of two branches taken.
            var report = Json(
                Method("A", "F", Line(3, 7)),
                Method("A", "G", Line(5, 0), Line(6, 1), Branch(5, 10, 0), Branch(5, 12, 0), Branch(6, 20, 1), Branch(6, 22, 0)),
                Method("A", "J", Line(10, 0)),
                Method("A/<G>d__1", "MoveNext", Line(5, 2), Line(7, 0), Branch(5, 30, 1), Branch(5, 32, 1), Branch(7, 40, 0), Branch(7, 41, 0), Branch(7, 42, 0), Branch(7, 43, 0)));

            var counts = CoverageHits.Read(report, _sources).Counts(_sources);

            Assert.That(counts.Keys.Select(key => key.ToString()), Is.EqualTo(new[] { "Sub/A.cs [none]", "Sub/A.cs [NOPE_UNITASK]", "Sub/A.cs [NOPE_AWAITABLE]" }));
            Assert.That(Describe(counts[new SourceKey("Sub/A.cs", BuildRegions.None)]), Is.EqualTo("lines 1/1, branches 0/0"));
            Assert.That(Describe(counts[new SourceKey("Sub/A.cs", BuildRegions.UniTask)]), Is.EqualTo("lines 2/3, branches 3/8"));
            Assert.That(Describe(counts[new SourceKey("Sub/A.cs", BuildRegions.Awaitable)]), Is.EqualTo("lines 0/1, branches 0/0"));
        }

        [Test]
        public void CoverageHits_UnionWith_CountsWhatAnyRunReached_AndListsWhatOnlySomeDid()
        {
            // #139: an await that finds its task completed in one run and pending in the next takes a different branch
            // each time. Either run alone covers 1 of 2 branches of line 5 (and one of them misses line 6); the union, 2 of 2.
            var first = CoverageHits.Read(Json(Method("A", "G", Line(5, 1), Line(6, 1), Branch(5, 10, 1), Branch(5, 12, 0))), _sources);
            var second = CoverageHits.Read(Json(Method("A", "G", Line(5, 1), Line(6, 0), Branch(5, 10, 0), Branch(5, 12, 1))), _sources);
            var key = new SourceKey("Sub/A.cs", BuildRegions.UniTask);
            Assert.That(Describe(first.Counts(_sources)[key]), Is.EqualTo("lines 2/2, branches 1/2"));
            Assert.That(Describe(second.Counts(_sources)[key]), Is.EqualTo("lines 1/2, branches 1/2"));

            var union = new CoverageHits();
            union.UnionWith(first);
            union.UnionWith(second);
            var again = new CoverageHits();
            again.UnionWith(second);
            again.UnionWith(first);

            Assert.That(union.Runs, Is.EqualTo(2));
            Assert.That(Describe(union.Counts(_sources)[key]), Is.EqualTo("lines 2/2, branches 2/2"));
            Assert.That(Describe(again.Counts(_sources)[key]), Is.EqualTo("lines 2/2, branches 2/2"), "the order of the runs does not matter");
            Assert.That(union.Partial(_sources), Is.EqualTo(new[]
            {
                "Sub/A.cs:5 in G [NOPE_UNITASK]: the branch IL_000a to IL_000b (path 0, ordinal 0), taken in 1 of 2 runs",
                "Sub/A.cs:5 in G [NOPE_UNITASK]: the branch IL_000c to IL_000d (path 1, ordinal 1), taken in 1 of 2 runs",
                "Sub/A.cs:6 in G [NOPE_UNITASK]: the line, hit in 1 of 2 runs",
            }));
        }

        [Test]
        public void Baseline_WithEachRunAndTheUnion_RangesFromTheLowestSingleRunToTheUnion()
        {
            // What Measure baseline adds: every run, then their union. The gate compares a measurement's highest (the union
            // of its runs) with the baseline's lowest (its lowest single run), so a branch only some runs take cannot fail it.
            var first = CoverageHits.Read(Json(Method("A", "G", Line(5, 1), Line(6, 1), Branch(5, 10, 1), Branch(5, 12, 0))), _sources);
            var second = CoverageHits.Read(Json(Method("A", "G", Line(5, 1), Line(6, 0), Branch(5, 10, 0), Branch(5, 12, 1))), _sources);
            var union = new CoverageHits();
            var baseline = new Baseline { CoverageRuns = 2, MutationRuns = 1, CoverageConfiguration = "Debug" };
            foreach (var run in new[] { first, second })
            {
                baseline.AddCoverage(Target.UniTask, run.Counts(_sources));
                union.UnionWith(run);
            }

            baseline.AddCoverage(Target.UniTask, union.Counts(_sources));

            Assert.That(baseline.ToJson(), Does.Contain(
                "{\"file\": \"Sub/A.cs\", \"region\": \"NOPE_UNITASK\", \"mutants\": 0, \"killed\": 0, \"lines\": 2, \"linesCovered\": [1, 2], \"branches\": 2, \"branchesCovered\": [1, 2],"));
        }

        [Test]
        public void CoverageHits_UnionWith_RejectsARunOfAnotherBuild()
        {
            var union = new CoverageHits();
            union.UnionWith(CoverageHits.Read(Json(Method("A", "G", Line(5, 1), Branch(5, 10, 1), Branch(5, 12, 0))), _sources));

            Assert.Throws<InvalidDataException>(() => union.UnionWith(CoverageHits.Read(Json(Method("A", "G", Line(5, 1), Line(6, 1), Branch(5, 10, 1), Branch(5, 12, 0))), _sources)), "a line more");
            Assert.Throws<InvalidDataException>(() => union.UnionWith(CoverageHits.Read(Json(Method("A", "G", Line(5, 1), Branch(5, 10, 1), Branch(5, 14, 0))), _sources)), "another branch");
            Assert.Throws<InvalidDataException>(() => union.UnionWith(CoverageHits.Read(Json(Method("A", "G", Line(5, 1), Branch(5, 10, 1))), _sources)), "a branch less");
            Assert.That(union.Runs, Is.EqualTo(1));
        }

        [Test]
        public void Coverage_ReadRun_FailsWhenTheJsonAndCoberturaReportsOfARunDisagree()
        {
            var a = Path.Combine(_directory, "src", "Sub", "A.cs");
            var json = Json(Method("A", "G", Line(5, 1), Branch(5, 10, 1), Branch(5, 12, 0)));
            File.WriteAllText(
                Coverage.CoberturaOf(json),
                "<coverage><packages><package><classes><class name=\"A\" filename=\"" + a + "\"><methods /><lines>"
                + "<line number=\"5\" hits=\"1\" branch=\"True\" condition-coverage=\"50% (1/2)\" />"
                + "</lines></class></classes></package></packages></coverage>");

            Assert.That(Describe(Coverage.ReadRun(json, _sources).Counts(_sources)[new SourceKey("Sub/A.cs", BuildRegions.UniTask)]), Is.EqualTo("lines 1/1, branches 1/2"));

            File.WriteAllText(Coverage.CoberturaOf(json), File.ReadAllText(Coverage.CoberturaOf(json)).Replace("50% (1/2)", "100% (2/2)", System.StringComparison.Ordinal));
            Assert.That(() => Coverage.ReadRun(json, _sources), Throws.InstanceOf<InvalidDataException>().With.Message.Contains("Sub/A.cs [NOPE_UNITASK]"));
        }

        [Test]
        public void Coverage_Command_AsksCoverletForTheJsonAndTheCoberturaReport()
        {
            var command = Coverage.Command(Target.UniTask, "Debug", null, "results");

            Assert.That(command, Does.Contain("DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=json,cobertura"));
            Assert.That(command, Does.Contain("DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include=[NOPE.Runtime]*"));
        }

        [Test]
        public void Coverage_Print_ShowsARangeWhenRunsDiffer()
        {
            var key = new SourceKey("A.cs", BuildRegions.UniTask);
            var first = new SortedDictionary<SourceKey, CoverageCount> { [key] = new CoverageCount { Lines = 10, LinesCovered = 8, Branches = 4, BranchesCovered = 2 } };
            var second = new SortedDictionary<SourceKey, CoverageCount> { [key] = new CoverageCount { Lines = 10, LinesCovered = 8, Branches = 4, BranchesCovered = 3 } };
            var writer = new StringWriter();

            Coverage.Print(new[] { first, second }, writer);

            var lines = writer.ToString().Replace("\r\n", "\n", System.StringComparison.Ordinal).Split('\n');
            Assert.That(lines[1], Is.EqualTo("A.cs  NOPE_UNITASK       10  8 (80.0%)           4  2-3 (50.0%)"));
            Assert.That(lines[2], Is.EqualTo("total NOPE_UNITASK       10  8 (80.0%)           4  2-3 (50.0%)"));
            Assert.That(lines[3], Is.EqualTo("total                    10  8 (80.0%)           4  2-3 (50.0%)"));
        }

        [Test]
        public void Mutation_Read_CountsByStatus_AndListsWhatNoTestNoticed()
        {
            var report = Path.Combine(_directory, "mutation-report.json");
            File.WriteAllText(
                report,
                "{\"files\": {\"" + Path.Combine(_directory, "src", "Sub", "A.cs").Replace("\\", "\\\\", System.StringComparison.Ordinal) + "\": {\"mutants\": ["
                + Mutant(3, "Killed") + "," + Mutant(3, "Timeout") + "," + Mutant(3, "Ignored") + ","
                + Mutant(5, "Killed") + "," + Mutant(6, "Survived") + "," + Mutant(7, "NoCoverage") + "," + Mutant(7, "CompileError") + ","
                + Mutant(10, "NoCoverage") + "]}}}");

            var result = Mutation.Read(report, _sources);

            var none = result.Counts[new SourceKey("Sub/A.cs", BuildRegions.None)];
            Assert.That((none.Detected, none.Tested, none.NotTested), Is.EqualTo((2, 2, 1)));
            var uniTask = result.Counts[new SourceKey("Sub/A.cs", BuildRegions.UniTask)];
            Assert.That((uniTask.Detected, uniTask.Tested, uniTask.NotTested), Is.EqualTo((1, 3, 1)));
            var total = Mutation.Sum(result.Counts.Values);
            Assert.That((total.Detected, total.Tested), Is.EqualTo((3, 6)));
            Assert.That(Mutation.Score(total), Is.EqualTo("50.0%"));
            Assert.That(Mutation.Score(new MutationCount()), Is.EqualTo("-"));
            Assert.That(
                result.Survivors.Select(survivor => survivor.Key.Region + ":" + survivor.Line + " " + survivor.Status + " " + survivor.Mutator + " " + survivor.Replacement),
                Is.EqualTo(new[] { "NOPE_UNITASK:6 Survived Arithmetic x - 1", "NOPE_UNITASK:7 NoCoverage Arithmetic x - 1", "NOPE_AWAITABLE:10 NoCoverage Arithmetic x - 1" }));
        }

        [Test]
        public void Mutation_Read_RejectsAnUnknownStatus()
        {
            var report = Path.Combine(_directory, "mutation-report.json");
            File.WriteAllText(report, "{\"files\": {\"src/B.cs\": {\"mutants\": [" + Mutant(3, "Pending") + "]}}}");

            Assert.Throws<InvalidDataException>(() => Mutation.Read(report, _sources));
        }

        [Test]
        public void Mutation_Config_NamesProjectConfigurationLevelAndFilter()
        {
            var config = Mutation.Config(Target.UniTask, "FullyQualifiedName!~NOPE.Tests.Suite");

            Assert.That(config, Does.Contain("\"project\": \"NOPE.Runtime.csproj\""));
            Assert.That(config, Does.Contain("\"configuration\": \"Release\""));
            Assert.That(config, Does.Contain("\"mutation-level\": \"Complete\""));
            Assert.That(config, Does.Contain("\"target-framework\": \"net9.0\""));
            Assert.That(config, Does.Contain("\"test-case-filter\": \"FullyQualifiedName!~NOPE.Tests.Suite\""));
            Assert.That(Mutation.Config(Target.Kit, null), Does.Contain("\"project\": \"NOPE.TestKit.csproj\"").And.Not.Contain("test-case-filter"));
        }

        [Test]
        public void Mutation_StrykerVersion_IsTheOnePinnedInTheToolManifest()
        {
            var manifest = File.ReadAllText(Path.Combine(Repository.Root, "dotnet", ".config", "dotnet-tools.json"));

            Assert.That(manifest.Replace(" ", string.Empty, System.StringComparison.Ordinal).Replace("\n", string.Empty, System.StringComparison.Ordinal).Replace("\r", string.Empty, System.StringComparison.Ordinal),
                Does.Contain("\"dotnet-stryker\":{\"version\":\"" + Mutation.StrykerVersion + "\""));
        }

        [Test]
        public void Baseline_WritesOneEntryPerLine_AndRangesForNumbersThatDiffer()
        {
            var baseline = new Baseline { CoverageRuns = 2, MutationRuns = 1, CoverageConfiguration = "Debug" };
            var key = new SourceKey("Sub/A.cs", BuildRegions.UniTask);
            baseline.AddCoverage(Target.UniTask, new SortedDictionary<SourceKey, CoverageCount>
            {
                [key] = new CoverageCount { Lines = 10, LinesCovered = 8, Branches = 4, BranchesCovered = 2 },
                [new SourceKey("Sub/A.cs", BuildRegions.Awaitable)] = new CoverageCount { Lines = 5 },
            });
            baseline.AddCoverage(Target.UniTask, new SortedDictionary<SourceKey, CoverageCount>
            {
                [key] = new CoverageCount { Lines = 10, LinesCovered = 8, Branches = 4, BranchesCovered = 3 },
            });
            var mutation = new MutationReport();
            mutation.Counts[key] = new MutationCount { Killed = 5, Timeout = 1, Survived = 2, NoCoverage = 1, NotTested = 7 };
            baseline.AddMutation(Target.UniTask, mutation);
            baseline.Entry(new SourceKey("B.cs", BuildRegions.None)).Members = 3;

            var lines = baseline.ToJson().Split('\n');

            Assert.That(lines.Where(line => line.StartsWith("    {\"file\"", System.StringComparison.Ordinal)), Is.EqualTo(new[]
            {
                "    {\"file\": \"B.cs\", \"region\": \"none\", \"mutants\": 0, \"killed\": 0, \"lines\": 0, \"linesCovered\": 0, \"branches\": 0, \"branchesCovered\": 0, \"members\": 3, \"unreferenced\": 0},",
                "    {\"file\": \"Sub/A.cs\", \"region\": \"NOPE_UNITASK\", \"mutants\": 9, \"killed\": 6, \"lines\": 10, \"linesCovered\": 8, \"branches\": 4, \"branchesCovered\": [2, 3], \"members\": 0, \"unreferenced\": 0}",
            }), "the Awaitable region is not taken from the UniTask target");
            Assert.That(() => System.Text.Json.JsonDocument.Parse(baseline.ToJson()).Dispose(), Throws.Nothing);
        }

        [Test]
        public void Baseline_Load_ReadsBackWhatToJsonWrote()
        {
            var baseline = new Baseline { CoverageRuns = 4, MutationRuns = 3, CoverageConfiguration = "Debug" };
            var entry = baseline.Entry(new SourceKey("Sub/A.cs", BuildRegions.UniTask));
            entry.Mutants.AddRange(new[] { 9, 9, 9 });
            entry.Killed.AddRange(new[] { 6, 7, 6 });
            entry.Lines.AddRange(new[] { 10, 10, 10, 10 });
            entry.LinesCovered.AddRange(new[] { 8, 8, 8, 8 });
            entry.Branches.AddRange(new[] { 4, 4, 4, 4 });
            entry.BranchesCovered.AddRange(new[] { 2, 3, 3, 2 });
            entry.Members = 5;
            entry.Unreferenced = 1;
            baseline.Entry(new SourceKey("NOPE.Analyzers/Rules.cs", BuildRegions.None)).Lines.Add(12);

            var loaded = Baseline.Load(baseline.ToJson());

            Assert.That(loaded.ToJson(), Is.EqualTo(baseline.ToJson()));
            Assert.That(loaded.CoverageRuns, Is.EqualTo(4));
            Assert.That(loaded.MutationRuns, Is.EqualTo(3));
            Assert.That(loaded.CoverageConfiguration, Is.EqualTo("Debug"));
            Assert.That(loaded.Entry(new SourceKey("Sub/A.cs", BuildRegions.UniTask)).Killed, Is.EqualTo(new[] { 6, 7 }), "a range is kept as its lowest and highest");
        }

        [Test]
        public void Baseline_Load_RejectsAFileThatDoesNotSayItsRuns()
        {
            Assert.Throws<InvalidDataException>(() => Baseline.Load("{\"entries\": []}"));
            Assert.Throws<InvalidDataException>(() => Baseline.Load(
                new Baseline { CoverageRuns = 1, MutationRuns = 1, CoverageConfiguration = "Debug" }.ToJson().Replace("\"entries\": [", "\"entries\": [{\"file\": \"A.cs\", \"region\": \"none\", \"mutants\": 0, \"killed\": 0, \"lines\": 0, \"linesCovered\": 0, \"branches\": 0, \"branchesCovered\": 0, \"members\": 0, \"unreferenced\": 0}, {\"file\": \"A.cs\", \"region\": \"none\", \"mutants\": 0, \"killed\": 0, \"lines\": 0, \"linesCovered\": 0, \"branches\": 0, \"branchesCovered\": 0, \"members\": 0, \"unreferenced\": 0}", System.StringComparison.Ordinal)),
                "an entry that appears twice");
        }

        [Test]
        public void Baseline_Remove_DropsOnlyTheEntriesMeasuredOnTheTarget()
        {
            var keys = new[]
            {
                new SourceKey("Maybe/Maybe.cs", BuildRegions.None),
                new SourceKey("Maybe/Maybe.cs", BuildRegions.UniTask),
                new SourceKey("Maybe/Maybe.cs", BuildRegions.Awaitable),
                new SourceKey("NOPE.Analyzers/Rules.cs", BuildRegions.None),
            };

            Assert.That(Kept(keys, Target.Analyzers), Is.EqualTo(new[] { keys[0], keys[1], keys[2] }));
            Assert.That(Kept(keys, Target.UniTask), Is.EqualTo(new[] { keys[2], keys[3] }));
            Assert.That(Kept(keys, Target.Awaitable), Is.EqualTo(new[] { keys[0], keys[1], keys[3] }));
            Assert.That(Kept(keys, Target.Kit), Is.EqualTo(keys), "the kit has no baseline entries");
        }

        [Test]
        public void Baseline_File_IsWhatTheToolWrites()
        {
            // The file says "do not edit by hand": reading it and writing it again must change nothing.
            // The tool writes LF; a checkout on Windows may hand the file over with CRLF.
            var text = File.ReadAllText(Path.Combine(Repository.Root, Baseline.RelativePath)).Replace("\r\n", "\n", System.StringComparison.Ordinal);

            Assert.That(Baseline.Load(text).ToJson(), Is.EqualTo(text));
        }

        [Test]
        public void Baseline_File_HasAnEntryForEverySourceOfTheAnalyzers()
        {
            var baseline = Baseline.Load(File.ReadAllText(Path.Combine(Repository.Root, Baseline.RelativePath)));
            var sources = Directory.GetFiles(Path.Combine(Repository.Root, Target.Analyzers.SourceRoot, "NOPE.Analyzers"), "*.cs")
                .Select(Path.GetFileName)
                .Where(name => name != "AssemblyInfo.cs")
                .Select(name => Target.AnalyzerFilePrefix + name)
                .OrderBy(name => name, System.StringComparer.Ordinal)
                .ToList();

            Assert.That(baseline.Entries.Keys.Where(Target.Analyzers.Owns).Select(key => key.File), Is.EqualTo(sources), "AssemblyInfo.cs has only attributes: nothing to cover or mutate");
            Assert.That(baseline.Entries.Where(pair => Target.Analyzers.Owns(pair.Key)).Select(pair => pair.Value.Lines.Max()), Is.All.GreaterThan(0));
        }

        [Test]
        public void Targets_Analyzers_AreTheAnalyzerSourcesWithAllOfTheirTests()
        {
            var sources = SourceMap.Of(Repository.Root, Target.Analyzers);

            Assert.That(Target.Named("analyzers"), Is.SameAs(Target.Analyzers));
            Assert.That(Baseline.Targets, Is.EqualTo(new[] { Target.UniTask, Target.Awaitable, Target.Analyzers }));
            Assert.That(sources.KeyOf(Path.Combine(Repository.Root, "dotnet", "src", "NOPE.Analyzers", "Rules.cs"), 1), Is.EqualTo(new SourceKey("NOPE.Analyzers/Rules.cs", BuildRegions.None)));
            Assert.That(sources.KeyOf("/_/NOPE.Analyzers/Rules.cs", 1), Is.EqualTo(new SourceKey("NOPE.Analyzers/Rules.cs", BuildRegions.None)), "the mapped path of the Release build");
            Assert.That(File.Exists(Path.Combine(Repository.Root, Target.Analyzers.TestProject, "NOPE.Analyzers.Tests.csproj")), Is.True);
            Assert.That(File.Exists(Path.Combine(Repository.Root, "dotnet", "src", "NOPE.Analyzers", Target.Analyzers.Project)), Is.True);
        }

        [Test]
        public void FilterOf_OnlyTheRuntimeLeavesTestsOut()
        {
            Assert.That(NOPE.Tools.Measure.Program.FilterOf(Target.UniTask, "suite"), Is.EqualTo(NOPE.Tools.Measure.Program.SuiteFilter));
            Assert.That(NOPE.Tools.Measure.Program.FilterOf(Target.Awaitable, "suite"), Is.EqualTo(NOPE.Tools.Measure.Program.SuiteFilter));
            Assert.That(NOPE.Tools.Measure.Program.FilterOf(Target.Kit, "suite"), Is.Null);
            Assert.That(NOPE.Tools.Measure.Program.FilterOf(Target.Analyzers, "suite"), Is.Null);
        }

        private static List<SourceKey> Kept(IEnumerable<SourceKey> keys, Target removed)
        {
            var baseline = new Baseline { CoverageRuns = 1, MutationRuns = 1, CoverageConfiguration = "Debug" };
            foreach (var key in keys)
            {
                baseline.Entry(key);
            }

            baseline.Remove(removed);
            return baseline.Entries.Keys.ToList();
        }

        private static string Mutant(int line, string status)
        {
            return "{\"id\": \"1\", \"mutatorName\": \"Arithmetic\", \"replacement\": \"x - 1\", \"status\": \"" + status
                + "\", \"location\": {\"start\": {\"line\": " + line + ", \"column\": 1}, \"end\": {\"line\": " + line + ", \"column\": 9}}}";
        }

        /// <summary>Writes a coverlet JSON report of Sub/A.cs (module NOPE.Runtime.dll) with the given methods, and returns its path.</summary>
        private string Json(params string[] methods)
        {
            var a = Path.Combine(_directory, "src", "Sub", "A.cs").Replace("\\", "\\\\", System.StringComparison.Ordinal);
            var types = methods.Select(method => method.Split('|', 2)).GroupBy(parts => parts[0]);
            var json = "{\"NOPE.Runtime.dll\": {\"" + a + "\": {"
                + string.Join(", ", types.Select(type => "\"" + type.Key + "\": {" + string.Join(", ", type.Select(parts => parts[1])) + "}"))
                + "}}}";
            var directory = Path.Combine(_directory, "run-" + Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "coverage.json");
            File.WriteAllText(path, json);
            return path;
        }

        /// <summary>One method of a class, as "class|JSON"; a part that starts with "{" is a branch, any other a line.</summary>
        private static string Method(string type, string name, params string[] parts)
        {
            var lines = parts.Where(part => !part.StartsWith("{", System.StringComparison.Ordinal));
            var branches = parts.Where(part => part.StartsWith("{", System.StringComparison.Ordinal));
            return type + "|\"" + name + "\": {\"Lines\": {" + string.Join(", ", lines) + "}, \"Branches\": [" + string.Join(", ", branches) + "]}";
        }

        private static string Line(int number, int hits) => "\"" + number + "\": " + hits;

        /// <summary>A branch at an IL offset that ends at the next offset; path and ordinal are 1 when the offset is a multiple of 4, else 0.</summary>
        private static string Branch(int line, int offset, int hits)
        {
            var path = offset % 4 == 0 ? 1 : 0;
            return "{\"Line\": " + line + ", \"Offset\": " + offset + ", \"EndOffset\": " + (offset + 1) + ", \"Path\": " + path + ", \"Ordinal\": " + path + ", \"Hits\": " + hits + "}";
        }

        private static string Describe(CoverageCount count)
        {
            return "lines " + count.LinesCovered + "/" + count.Lines + ", branches " + count.BranchesCovered + "/" + count.Branches;
        }
    }
}
