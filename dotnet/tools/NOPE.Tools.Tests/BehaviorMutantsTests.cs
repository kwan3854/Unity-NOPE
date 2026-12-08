using System;
using System.IO;
using System.Linq;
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

            Assert.That(catalogue.Root, Is.EqualTo("Packages/Unity-NOPE/Runtime/Core/"));
            Assert.That(catalogue.Mutants.Count, Is.EqualTo(72));
            Assert.That(catalogue.Mutants.Select(mutant => mutant.Id), Is.Unique);
            Assert.That(catalogue.Mutants.Count(mutant => mutant.Region == BuildRegions.None), Is.EqualTo(36));
            Assert.That(catalogue.Mutants.Count(mutant => mutant.Region == BuildRegions.UniTask), Is.EqualTo(36));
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
            var legacy = LoadCatalogue().Mutants.ToLookup(mutant => mutant.Recorded[TestSelection.Legacy.Field], mutant => mutant.Id);

            // 38 of 72 killed (docs/testing/audit.md, section 4). Four of the 34 others are killed only when the
            // thread pool is slow, because a legacy test then observes an action that was not awaited.
            Assert.That(legacy[Catalogue.Killed].Count(), Is.EqualTo(38));
            Assert.That(legacy[Catalogue.Racy], Is.EquivalentTo(new[] { "A06", "A07", "A09", "A12" }));
            Assert.That(legacy[Catalogue.Survived].Count(), Is.EqualTo(30));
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
            var path = Path.Combine(Repository.Root, catalogue.Root, mutant.File);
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
