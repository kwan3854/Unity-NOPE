using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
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
            var partial = union.Partial(_sources);
            Assert.That(partial.Keys, Is.EqualTo(new[] { key }));
            Assert.That(partial[key], Is.EqualTo(new[]
            {
                "Sub/A.cs:5 in G [NOPE_UNITASK]: the branch IL_000a to IL_000b (path 0, ordinal 0), taken in 1 of 2 runs",
                "Sub/A.cs:5 in G [NOPE_UNITASK]: the branch IL_000c to IL_000d (path 1, ordinal 1), taken in 1 of 2 runs",
                "Sub/A.cs:6 in G [NOPE_UNITASK]: the line, hit in 1 of 2 runs",
            }));
        }

        [Test]
        public void AddCoverageRuns_CountsTheBestSingleRun_AndReportsTheUnionOnlyAsInformation()
        {
            // The probe of the review of #177: each of five runs misses one of two branches of a line with four, so every run
            // covers 3 of 4 and only the runs together cover 4. What Measure baseline writes (and the gate reads) is 3, the
            // best single run, so gate 4 fails against a baseline of 4 of 4. The union is only in the differences.
            var runs = Enumerable.Range(1, 5).Select(run => CoverageHits.Read(
                Json(Method("A", "G", Line(5, 1), Branch(5, 10, run % 2), Branch(5, 12, 1 - (run % 2)), Branch(5, 14, 1), Branch(5, 16, 1))), _sources)).ToList();
            var baseline = new Baseline { CoverageRuns = 5, MutationRuns = 1, CoverageConfiguration = "Debug" };
            var differences = new CoverageDifferences { Runs = 5 };
            var log = new StringWriter();

            NOPE.Tools.Measure.Program.AddCoverageRuns(baseline, differences, Target.UniTask, runs, _sources, log);

            Assert.That(baseline.ToJson(), Does.Contain(
                "{\"file\": \"Sub/A.cs\", \"region\": \"NOPE_UNITASK\", \"mutants\": 0, \"killed\": 0, \"lines\": 1, \"linesCovered\": 1, \"branches\": 4, \"branchesCovered\": 3,"));
            Assert.That(log.ToString(), Does.Contain("Sub/A.cs [NOPE_UNITASK]: lines covered 1, 1, 1, 1, 1 (united 1 of 1), branches covered 3, 3, 3, 3, 3 (united 4 of 4)"));
            using var document = JsonDocument.Parse(differences.ToJson());
            Assert.That(document.RootElement.GetProperty("runs").GetInt32(), Is.EqualTo(5));
            var entry = document.RootElement.GetProperty("entries").EnumerateArray().Single();
            Assert.That(entry.GetProperty("file").GetString() + " " + entry.GetProperty("region").GetString(), Is.EqualTo("Sub/A.cs NOPE_UNITASK"));
            Assert.That(entry.GetProperty("branchesCovered").EnumerateArray().Select(run => run.GetInt32()), Is.EqualTo(new[] { 3, 3, 3, 3, 3 }));
            Assert.That(entry.GetProperty("branchesUnited").GetInt32(), Is.EqualTo(4));
            Assert.That(entry.GetProperty("branches").GetInt32(), Is.EqualTo(4));
            Assert.That(entry.GetProperty("linesCovered").EnumerateArray().Select(run => run.GetInt32()), Is.EqualTo(new[] { 1, 1, 1, 1, 1 }));
            Assert.That(entry.GetProperty("linesUnited").GetInt32(), Is.EqualTo(1));
            Assert.That(entry.GetProperty("partial").EnumerateArray().Select(line => line.GetString()), Is.EqualTo(new[]
            {
                "Sub/A.cs:5 in G [NOPE_UNITASK]: the branch IL_000a to IL_000b (path 0, ordinal 0), taken in 3 of 5 runs",
                "Sub/A.cs:5 in G [NOPE_UNITASK]: the branch IL_000c to IL_000d (path 1, ordinal 1), taken in 2 of 5 runs",
            }));
        }

        [Test]
        public void AddCoverageRuns_RangesOverSingleRuns_AndListsNothingWhenTheRunsAgree()
        {
            // A run that covers more raises the highest of the range: [3, 4] means that one run covered 4 on its own.
            var three = Json(Method("A", "G", Line(5, 1), Branch(5, 10, 0), Branch(5, 12, 1), Branch(5, 14, 1), Branch(5, 16, 1)));
            var four = Json(Method("A", "G", Line(5, 1), Branch(5, 10, 1), Branch(5, 12, 1), Branch(5, 14, 1), Branch(5, 16, 1)));
            var baseline = new Baseline { CoverageRuns = 2, MutationRuns = 1, CoverageConfiguration = "Debug" };
            var differences = new CoverageDifferences { Runs = 2 };
            NOPE.Tools.Measure.Program.AddCoverageRuns(baseline, differences, Target.UniTask, new[] { CoverageHits.Read(three, _sources), CoverageHits.Read(four, _sources) }, _sources, TextWriter.Null);
            Assert.That(baseline.ToJson(), Does.Contain("\"branches\": 4, \"branchesCovered\": [3, 4],"));
            Assert.That(differences.Keys, Is.EqualTo(new[] { new SourceKey("Sub/A.cs", BuildRegions.UniTask) }));

            var same = new Baseline { CoverageRuns = 2, MutationRuns = 1, CoverageConfiguration = "Debug" };
            var none = new CoverageDifferences { Runs = 2 };
            var log = new StringWriter();
            NOPE.Tools.Measure.Program.AddCoverageRuns(same, none, Target.UniTask, new[] { CoverageHits.Read(four, _sources), CoverageHits.Read(four, _sources) }, _sources, log);
            Assert.That(same.ToJson(), Does.Contain("\"branches\": 4, \"branchesCovered\": 4,"));
            Assert.That(none.Keys, Is.Empty);
            Assert.That(log.ToString().Trim(), Is.EqualTo("Every run reached the same lines and branches."));
            using var document = JsonDocument.Parse(none.ToJson());
            Assert.That(document.RootElement.GetProperty("entries").GetArrayLength(), Is.Zero);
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

            Assert.That(Describe(Coverage.ReadRun(json, _sources, 2).Counts(_sources)[new SourceKey("Sub/A.cs", BuildRegions.UniTask)]), Is.EqualTo("lines 1/1, branches 1/2"));

            File.WriteAllText(Coverage.CoberturaOf(json), File.ReadAllText(Coverage.CoberturaOf(json)).Replace("50% (1/2)", "100% (2/2)", StringComparison.Ordinal));
            Assert.That(
                () => Coverage.ReadRun(json, _sources, 2),
                Throws.InstanceOf<InvalidDataException>().With.Message.StartsWith("Coverage run 2: ").And.Message.Contains("Sub/A.cs:5 [NOPE_UNITASK]: hit, branches 1 of 2 against hit, branches 2 of 2"));
        }

        [Test]
        public void Coverage_ReadRun_ComparesLineByLine_SoDifferencesThatCancelOutInTheTotalsFail()
        {
            // Both reports give Sub/A.cs [NOPE_UNITASK] lines 2 of 3 and branches 3 of 4, but they swap which line is hit
            // (5 and 6) and which line has a branch more taken (5 and 7).
            var json = Json(Method("A", "G", Line(5, 1), Line(6, 0), Line(7, 1), Branch(5, 10, 1), Branch(5, 12, 0), Branch(7, 20, 1), Branch(7, 22, 1)));
            Cobertura(json, CoberturaLine(5, 0, 2, 2), CoberturaLine(6, 1), CoberturaLine(7, 1, 1, 2));
            var key = new SourceKey("Sub/A.cs", BuildRegions.UniTask);
            Assert.That(Describe(CoverageHits.Read(json, _sources).Counts(_sources)[key]), Is.EqualTo("lines 2/3, branches 3/4"));
            Assert.That(Describe(Coverage.Read(Coverage.CoberturaOf(json), _sources)[key]), Is.EqualTo("lines 2/3, branches 3/4"));

            Assert.That(
                () => Coverage.ReadRun(json, _sources, 4),
                Throws.InstanceOf<InvalidDataException>().With.Message.Contains("Coverage run 4: the JSON and Cobertura reports disagree on Sub/A.cs:5 [NOPE_UNITASK]: hit, branches 1 of 2 against not hit, branches 2 of 2"));

            // A line that only one report lists, against another that only the other lists: 1 of 1 in both totals.
            var moved = Json(Method("A", "G", Line(5, 1)));
            Cobertura(moved, CoberturaLine(6, 1));
            Assert.That(
                () => Coverage.ReadRun(moved, _sources, 1),
                Throws.InstanceOf<InvalidDataException>().With.Message.Contains("Sub/A.cs:5 [NOPE_UNITASK]: hit, branches 0 of 0 against not listed"));

            // The same lines, hits and branches: the run reads.
            Cobertura(json, CoberturaLine(5, 1, 1, 2), CoberturaLine(6, 0), CoberturaLine(7, 1, 2, 2));
            Assert.That(Describe(Coverage.ReadRun(json, _sources, 4).Counts(_sources)[key]), Is.EqualTo("lines 2/3, branches 3/4"));
        }

        [Test]
        public void Coverage_ReadRun_NamesTheRunAndTheFile_WhenAReportCannotBeRead()
        {
            var good = Method("A", "G", Line(5, 1), Branch(5, 10, 1), Branch(5, 12, 0));
            var malformed = new Dictionary<string, string>
            {
                ["truncated"] = "{\"NOPE.Runtime.dll\": {",
                ["no Branches"] = WrapMethods("A|\"G\": {\"Lines\": {\"5\": 1}}"),
                ["Hits a string"] = WrapMethods(Method("A", "G", Line(5, 1), "{\"Line\": 5, \"Offset\": 10, \"EndOffset\": 11, \"Path\": 0, \"Ordinal\": 0, \"Hits\": \"1\"}")),
                ["a line key that is not a number"] = WrapMethods(Method("A", "G", "\"five\": 1")),
                ["a branch without Hits on a line not in Lines"] = WrapMethods(Method("A", "G", Line(5, 1), "{\"Line\": 6, \"Offset\": 10, \"EndOffset\": 11, \"Path\": 0, \"Ordinal\": 0}")),
            };
            foreach (var report in malformed)
            {
                var path = Report(report.Value);
                Cobertura(path, CoberturaLine(5, 1, 1, 2));
                Assert.That(
                    () => Coverage.ReadRun(path, _sources, 3),
                    Throws.InstanceOf<InvalidDataException>().With.Message.StartsWith("Coverage run 3: coverlet's JSON report " + path + " cannot be read: "),
                    report.Key);
            }

            var json = Json(good);
            Assert.That(
                () => Coverage.ReadRun(json, _sources, 5),
                Throws.InstanceOf<InvalidDataException>().With.Message.StartsWith("Coverage run 5: the Cobertura report " + Coverage.CoberturaOf(json) + " cannot be read: "),
                "no Cobertura report");
            File.WriteAllText(Coverage.CoberturaOf(json), "<coverage><packages>");
            Assert.That(
                () => Coverage.ReadRun(json, _sources, 5),
                Throws.InstanceOf<InvalidDataException>().With.Message.StartsWith("Coverage run 5: the Cobertura report " + Coverage.CoberturaOf(json) + " cannot be read: "),
                "a truncated Cobertura report");
        }

        [Test]
        public void Coverage_ReadRun_FailsWithInvalidDataExceptionWhenCoberturaAttributesAreMissing()
        {
            var json = Json(Method("A", "G", Line(5, 1), Branch(5, 10, 1), Branch(5, 12, 0)));
            var cobertura = Coverage.CoberturaOf(json);
            var source = Path.Combine(_directory, "src", "Sub", "A.cs");
            var malformed = new Dictionary<string, (string Xml, string Expected)>
            {
                ["class without filename"] = (
                    "<coverage><packages><package><classes><class name=\"A\"><lines><line number=\"5\" hits=\"1\" /></lines></class></classes></package></packages></coverage>",
                    "no 'filename' attribute"),
                ["class with empty filename"] = (
                    "<coverage><packages><package><classes><class name=\"A\" filename=\"\"><lines><line number=\"5\" hits=\"1\" /></lines></class></classes></package></packages></coverage>",
                    "no 'filename' attribute"),
                ["line without number"] = (
                    "<coverage><packages><package><classes><class name=\"A\" filename=\"" + source + "\"><lines><line hits=\"1\" /></lines></class></classes></package></packages></coverage>",
                    "no 'number' attribute"),
                ["line without hits"] = (
                    "<coverage><packages><package><classes><class name=\"A\" filename=\"" + source + "\"><lines><line number=\"5\" /></lines></class></classes></package></packages></coverage>",
                    "no 'hits' attribute"),
            };
            foreach (var entry in malformed)
            {
                File.WriteAllText(cobertura, entry.Value.Xml);
                Assert.That(
                    () => Coverage.ReadRun(json, _sources, 5),
                    Throws.InstanceOf<InvalidDataException>()
                        .With.Message.StartsWith("Coverage run 5: the Cobertura report " + cobertura + " cannot be read: ")
                        .And.Message.Contains(entry.Value.Expected),
                    entry.Key);
            }
        }

        [Test]
        public void Coverage_ReadRun_FailsWithInvalidDataExceptionWhenCoberturaNumbersAreMalformed()
        {
            var json = Json(Method("A", "G", Line(5, 1), Branch(5, 10, 1), Branch(5, 12, 0)));
            var cobertura = Coverage.CoberturaOf(json);
            var source = Path.Combine(_directory, "src", "Sub", "A.cs");
            var malformed = new Dictionary<string, (string Xml, string Expected)>
            {
                ["non-integer number"] = (
                    "<coverage><packages><package><classes><class name=\"A\" filename=\"" + source + "\"><lines><line number=\"five\" hits=\"1\" /></lines></class></classes></package></packages></coverage>",
                    "non-integer 'number' attribute 'five'"),
                ["non-integer hits"] = (
                    "<coverage><packages><package><classes><class name=\"A\" filename=\"" + source + "\"><lines><line number=\"5\" hits=\"many\" /></lines></class></classes></package></packages></coverage>",
                    "non-integer 'hits' attribute 'many'"),
                ["overflow condition-coverage"] = (
                    "<coverage><packages><package><classes><class name=\"A\" filename=\"" + source + "\"><lines><line number=\"5\" hits=\"1\" branch=\"True\" condition-coverage=\"50% (1/9999999999999)\" /></lines></class></classes></package></packages></coverage>",
                    "out-of-range 'condition-coverage' attribute"),
            };
            foreach (var entry in malformed)
            {
                File.WriteAllText(cobertura, entry.Value.Xml);
                Assert.That(
                    () => Coverage.ReadRun(json, _sources, 5),
                    Throws.InstanceOf<InvalidDataException>()
                        .With.Message.StartsWith("Coverage run 5: the Cobertura report " + cobertura + " cannot be read: ")
                        .And.Message.Contains(entry.Value.Expected),
                    entry.Key);
            }
        }

        [Test]
        public void Main_ExitsWith2AndNamesTheFile_WhenAReportIsMissingOrMalformed()
        {
            var reports = new Dictionary<string, string>
            {
                ["missing"] = null,
                ["truncated"] = "{\"files\": {",
                ["no files"] = "{}",
            };
            var previousDirectory = Directory.GetCurrentDirectory();
            var previousError = Console.Error;
            try
            {
                Directory.SetCurrentDirectory(Repository.Root);
                foreach (var report in reports)
                {
                    var path = Path.Combine(_directory, "mutation-report-" + Path.GetRandomFileName() + ".json");
                    if (report.Value != null) File.WriteAllText(path, report.Value);
                    var error = new StringWriter();
                    Console.SetError(error);

                    var exitCode = NOPE.Tools.Measure.Program.Main(new[] { "mutation", "--target", "unitask", "--report", path });

                    Assert.That(exitCode, Is.EqualTo(2), report.Key);
                    Assert.That(error.ToString(), Does.StartWith("Stryker's report " + path + " cannot be read: "), report.Key);
                }

                Console.SetError(new StringWriter());
                Assert.That(NOPE.Tools.Measure.Program.Main(new[] { "coverage", "--runs", "five" }), Is.EqualTo(2), "a number that is not one");
                Assert.That(NOPE.Tools.Measure.Program.Main(new[] { "mutation", "--concurrency", "0" }), Is.EqualTo(2), "no test session");
                Assert.That(NOPE.Tools.Measure.Program.Main(new[] { "mutation", "--concurrency" }), Is.EqualTo(2), "no value");
            }
            finally
            {
                Console.SetError(previousError);
                Directory.SetCurrentDirectory(previousDirectory);
            }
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
            Assert.That(config, Does.Not.Contain("concurrency"), "without --concurrency, Stryker's default");
            Assert.That(Mutation.Config(Target.Analyzers, null, 4), Does.Contain("\"concurrency\": 4"));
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
        public void Baseline_Load_KeepsADeclaredMove_AndAnEntryMeasuredAgainStartsWithoutIt()
        {
            var baseline = new Baseline { CoverageRuns = 1, MutationRuns = 1, CoverageConfiguration = "Debug" };
            var moved = new SourceKey("Unity/B.cs", BuildRegions.UniTask);
            var other = new SourceKey("Unity/C.cs", BuildRegions.UniTask);
            baseline.Entry(moved).Lines.Add(3);
            baseline.Entry(moved).MovedFrom = "Unity/A.cs";
            baseline.Entry(other).Lines.Add(4);

            var json = baseline.ToJson();
            var loaded = Baseline.Load(json);

            Assert.That(json, Does.Contain("{\"file\": \"Unity/B.cs\", \"region\": \"NOPE_UNITASK\", \"mutants\": 0, \"killed\": 0, \"lines\": 3, \"linesCovered\": 0, \"branches\": 0, \"branchesCovered\": 0, \"members\": 0, \"unreferenced\": 0, \"movedFrom\": \"Unity/A.cs\"},"));
            Assert.That(loaded.ToJson(), Is.EqualTo(json));
            Assert.That(loaded.Entries[moved].MovedFrom, Is.EqualTo("Unity/A.cs"));
            Assert.That(loaded.Entries[other].MovedFrom, Is.Null);

            loaded.Remove(Target.UniTask);
            Assert.That(loaded.Entry(moved).MovedFrom, Is.Null, "an entry measured again starts without the field, so a regeneration drops it");
        }

        [TestCase("1")]
        [TestCase("null")]
        [TestCase("\"\"")]
        [TestCase("\"A\\\"B.cs\"")]
        [TestCase("\"A\\\\B.cs\"")]
        [TestCase("\"A\\nB.cs\"")]
        public void Baseline_Load_RejectsAMovedFromThatIsNotAFileName(string value)
        {
            var baseline = new Baseline { CoverageRuns = 1, MutationRuns = 1, CoverageConfiguration = "Debug" };
            baseline.Entry(new SourceKey("Unity/B.cs", BuildRegions.UniTask)).Lines.Add(3);
            var json = baseline.ToJson().Replace("\"unreferenced\": 0}", "\"unreferenced\": 0, \"movedFrom\": " + value + "}", System.StringComparison.Ordinal);

            var error = Assert.Throws<InvalidDataException>(() => Baseline.Load(json));
            Assert.That(error.Message, Does.Contain("the movedFrom of"));
        }

        [TestCase("\"killed\": 0", "\"killed\": -1")]
        [TestCase("\"killed\": 0", "\"killed\": [8]")]
        [TestCase("\"killed\": 0", "\"killed\": [1, 2, 3]")]
        [TestCase("\"killed\": 0", "\"killed\": [3, 2]")]
        [TestCase("\"killed\": 0", "\"killed\": [-1, 2]")]
        [TestCase("\"killed\": 0", "\"killed\": 1.5")]
        [TestCase("\"members\": 0", "\"members\": -2")]
        [TestCase("\"unreferenced\": 0", "\"unreferenced\": \"0\"")]
        public void Baseline_Load_RejectsANumberThatIsNotACountOrARangeOfTwo(string written, string edited)
        {
            var baseline = new Baseline { CoverageRuns = 1, MutationRuns = 1, CoverageConfiguration = "Debug" };
            baseline.Entry(new SourceKey("Unity/B.cs", BuildRegions.UniTask)).Lines.Add(3);
            var json = baseline.ToJson().Replace(written, edited, System.StringComparison.Ordinal);

            var error = Assert.Throws<InvalidDataException>(() => Baseline.Load(json));
            Assert.That(error.Message, Does.Contain("Unity/B.cs"));
        }

        [Test]
        public void Baseline_Remove_DropsOnlyTheEntriesMeasuredOnTheTarget()
        {
            var keys = new[]
            {
                new SourceKey("Maybe/Maybe.cs", BuildRegions.None),
                new SourceKey("Maybe/Maybe.cs", BuildRegions.UniTask),
                new SourceKey("Maybe/Maybe.cs", BuildRegions.Awaitable),
                // In the order of the file: '.' sorts before '/'.
                new SourceKey("NOPE.Analyzers.CodeFixes/NopeCodeFix.cs", BuildRegions.None),
                new SourceKey("NOPE.Analyzers/Rules.cs", BuildRegions.None),
            };

            Assert.That(Kept(keys, Target.Analyzers), Is.EqualTo(new[] { keys[0], keys[1], keys[2], keys[3] }));
            Assert.That(Kept(keys, Target.CodeFixes), Is.EqualTo(new[] { keys[0], keys[1], keys[2], keys[4] }));
            Assert.That(Kept(keys, Target.UniTask), Is.EqualTo(new[] { keys[2], keys[3], keys[4] }));
            Assert.That(Kept(keys, Target.Awaitable), Is.EqualTo(new[] { keys[0], keys[1], keys[3], keys[4] }));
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

        [TestCase("analyzers", Target.AnalyzerFilePrefix)]
        [TestCase("codefixes", Target.CodeFixFilePrefix)]
        public void Baseline_File_HasAnEntryForEverySourceOfTheAnalyzersAndOfTheCodeFixes(string name, string prefix)
        {
            var target = Target.Named(name);
            var baseline = Baseline.Load(File.ReadAllText(Path.Combine(Repository.Root, Baseline.RelativePath)));
            var sources = Directory.GetFiles(Path.Combine(Repository.Root, target.SourceRoot, prefix.TrimEnd('/')), "*.cs")
                .Select(Path.GetFileName)
                .Where(file => file != "AssemblyInfo.cs")
                .Select(file => prefix + file)
                .OrderBy(file => file, System.StringComparer.Ordinal)
                .ToList();

            Assert.That(sources, Is.Not.Empty);
            Assert.That(baseline.Entries.Keys.Where(target.Owns).Select(key => key.File), Is.EqualTo(sources), "AssemblyInfo.cs has only attributes: nothing to cover or mutate");
            Assert.That(baseline.Entries.Where(pair => target.Owns(pair.Key)).Select(pair => pair.Value.Lines.Max()), Is.All.GreaterThan(0));
        }

        [Test]
        public void Targets_Analyzers_AreTheAnalyzerSourcesWithAllOfTheirTests()
        {
            var sources = SourceMap.Of(Repository.Root, Target.Analyzers);

            Assert.That(Target.Named("analyzers"), Is.SameAs(Target.Analyzers));
            Assert.That(Baseline.Targets, Is.EqualTo(new[] { Target.UniTask, Target.Awaitable, Target.Analyzers, Target.CodeFixes }));
            Assert.That(sources.KeyOf(Path.Combine(Repository.Root, "dotnet", "src", "NOPE.Analyzers", "Rules.cs"), 1), Is.EqualTo(new SourceKey("NOPE.Analyzers/Rules.cs", BuildRegions.None)));
            Assert.That(sources.KeyOf("/_/NOPE.Analyzers/Rules.cs", 1), Is.EqualTo(new SourceKey("NOPE.Analyzers/Rules.cs", BuildRegions.None)), "the mapped path of the Release build");
            Assert.That(File.Exists(Path.Combine(Repository.Root, Target.Analyzers.TestProject, "NOPE.Analyzers.Tests.csproj")), Is.True);
            Assert.That(File.Exists(Path.Combine(Repository.Root, "dotnet", "src", "NOPE.Analyzers", Target.Analyzers.Project)), Is.True);
        }

        [Test]
        public void Targets_CodeFixes_AreTheFixSourcesWithTheTestsOfTheAnalyzers()
        {
            var sources = SourceMap.Of(Repository.Root, Target.CodeFixes);

            Assert.That(Target.Named("codefixes"), Is.SameAs(Target.CodeFixes));
            Assert.That(sources.KeyOf(Path.Combine(Repository.Root, "dotnet", "src", "NOPE.Analyzers.CodeFixes", "NopeCodeFix.cs"), 1), Is.EqualTo(new SourceKey("NOPE.Analyzers.CodeFixes/NopeCodeFix.cs", BuildRegions.None)));
            Assert.That(sources.KeyOf("/_/NOPE.Analyzers.CodeFixes/NopeCodeFix.cs", 1), Is.EqualTo(new SourceKey("NOPE.Analyzers.CodeFixes/NopeCodeFix.cs", BuildRegions.None)), "the mapped path of the Release build");
            Assert.That(Target.CodeFixes.TestProject, Is.EqualTo(Target.Analyzers.TestProject), "the fixes are tested where the diagnostics they fix are reported");
            Assert.That(File.Exists(Path.Combine(Repository.Root, "dotnet", "src", "NOPE.Analyzers.CodeFixes", Target.CodeFixes.Project)), Is.True);

            // One prefix starts with the other's name, and still no file is on both sides.
            var fix = new SourceKey("NOPE.Analyzers.CodeFixes/NopeCodeFix.cs", BuildRegions.None);
            var rule = new SourceKey("NOPE.Analyzers/Rules.cs", BuildRegions.None);
            Assert.That(new[] { Target.CodeFixes.Owns(fix), Target.CodeFixes.Owns(rule), Target.Analyzers.Owns(fix), Target.Analyzers.Owns(rule) }, Is.EqualTo(new[] { true, false, false, true }));
            Assert.That(new[] { Target.UniTask.Owns(fix), Target.Awaitable.Owns(fix), Target.Kit.Owns(fix) }, Is.All.False);
        }

        [Test]
        public void FilterOf_OnlyTheRuntimeLeavesTestsOut()
        {
            Assert.That(NOPE.Tools.Measure.Program.FilterOf(Target.UniTask), Is.EqualTo(NOPE.Tools.Measure.Program.SuiteFilter));
            Assert.That(NOPE.Tools.Measure.Program.FilterOf(Target.Awaitable), Is.EqualTo(NOPE.Tools.Measure.Program.SuiteFilter));
            Assert.That(NOPE.Tools.Measure.Program.FilterOf(Target.Kit), Is.Null);
            Assert.That(NOPE.Tools.Measure.Program.FilterOf(Target.Analyzers), Is.Null);
            Assert.That(NOPE.Tools.Measure.Program.FilterOf(Target.CodeFixes), Is.Null);
        }

        [Test]
        public void Main_RejectsRemovedTestsOption()
        {
            var previousError = Console.Error;
            try
            {
                foreach (var args in new[]
                {
                    new[] { "coverage", "--tests", "legacy" },
                    new[] { "mutation", "--tests", "legacy" },
                    new[] { "coverage", "--tests", "suite" },
                })
                {
                    using var error = new StringWriter();
                    Console.SetError(error);

                    var exitCode = NOPE.Tools.Measure.Program.Main(args);

                    Assert.That(exitCode, Is.EqualTo(2), string.Join(" ", args));
                    Assert.That(error.ToString(), Does.StartWith("unknown option: --tests"), string.Join(" ", args));
                }
            }
            finally
            {
                Console.SetError(previousError);
            }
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
            return Report(WrapMethods(methods));
        }

        /// <summary>The text of a coverlet JSON report of Sub/A.cs (module NOPE.Runtime.dll) with the given methods.</summary>
        private string WrapMethods(params string[] methods)
        {
            var a = Path.Combine(_directory, "src", "Sub", "A.cs").Replace("\\", "\\\\", StringComparison.Ordinal);
            var types = methods.Select(method => method.Split('|', 2)).GroupBy(parts => parts[0]);
            return "{\"NOPE.Runtime.dll\": {\"" + a + "\": {"
                + string.Join(", ", types.Select(type => "\"" + type.Key + "\": {" + string.Join(", ", type.Select(parts => parts[1])) + "}"))
                + "}}}";
        }

        /// <summary>Writes the text of a JSON report as run-*/coverage.json, and returns its path.</summary>
        private string Report(string text)
        {
            var directory = Path.Combine(_directory, "run-" + Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "coverage.json");
            File.WriteAllText(path, text);
            return path;
        }

        /// <summary>Writes the Cobertura report of Sub/A.cs (class A) next to a JSON report.</summary>
        private void Cobertura(string jsonReport, params string[] lines)
        {
            var a = Path.Combine(_directory, "src", "Sub", "A.cs");
            File.WriteAllText(
                Coverage.CoberturaOf(jsonReport),
                "<coverage><packages><package><classes><class name=\"A\" filename=\"" + a + "\"><methods /><lines>" + string.Join(string.Empty, lines)
                + "</lines></class></classes></package></packages></coverage>");
        }

        private static string CoberturaLine(int number, int hits, int covered = 0, int valid = 0)
        {
            return "<line number=\"" + number + "\" hits=\"" + hits + "\""
                + (valid == 0 ? " branch=\"False\"" : " branch=\"True\" condition-coverage=\"" + (100 * covered / valid) + "% (" + covered + "/" + valid + ")\"") + " />";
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
