extern alias cfe;
extern alias nope;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NOPE.Regression.Harness;
using NUnit.Framework;

namespace NOPE.HeadToHead.Tests
{
    /// <summary>
    /// The catalogue of each variant against ../catalogue.json, which tools/headtohead.py reads: the same rows, in the
    /// same order, with the same labels and kinds; and every row against its family's hand-written twin. The rows of
    /// catalogue.json that only the Unity players build are not here (PlayersOnly).
    /// </summary>
    public class CatalogueTests
    {
        /// <summary>
        /// The defines of catalogue.json's rows that the CoreCLR builds never have: H2H_AWAITABLE, Unity's Awaitable,
        /// which only the players compile (headtohead.py ROW_DEFINES; Variants/HeadToHead.targets, H2HPlayer).
        /// </summary>
        private static readonly string[] PlayersOnly = { "H2H_AWAITABLE" };

        internal static IReadOnlyList<ScenarioCase> Nope()
        {
            return new nope::NOPE.HeadToHead.NopeCatalogue().Create();
        }

        internal static IReadOnlyList<ScenarioCase> Cfe()
        {
            return new cfe::NOPE.HeadToHead.CfeCatalogue().Create();
        }

        /// <summary>The suite's folder, found upwards from the test's output folder.</summary>
        internal static string Suite()
        {
            for (var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "catalogue.json")) && File.Exists(Path.Combine(dir.FullName, "tools", "headtohead.py")))
                {
                    return dir.FullName;
                }
            }

            throw new InvalidOperationException("catalogue.json not found above " + TestContext.CurrentContext.TestDirectory);
        }

        private sealed class Row
        {
            public string Id;
            public string Family;
            public string FamilyKind;
            public string Library;
            public string Label;
            public string[] Variants;
            public string Define;
        }

        /// <summary>catalogue.json's rows as the CoreCLR builds compile them: not those only the players build.</summary>
        private static List<Row> CatalogueJson()
        {
            return AllOfCatalogueJson().Where(r => !PlayersOnly.Contains(r.Define)).ToList();
        }

        private static List<Row> AllOfCatalogueJson()
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Suite(), "catalogue.json")));
            var rows = new List<Row>();
            foreach (var family in doc.RootElement.GetProperty("families").EnumerateArray())
            {
                foreach (var row in family.GetProperty("rows").EnumerateArray())
                {
                    rows.Add(new Row
                    {
                        Id = row.GetProperty("id").GetString(),
                        Family = family.GetProperty("id").GetString(),
                        FamilyKind = family.GetProperty("kind").GetString(),
                        Library = row.GetProperty("library").GetString(),
                        Label = row.GetProperty("label").GetString(),
                        Variants = row.GetProperty("variants").EnumerateArray().Select(v => v.GetString()).ToArray(),
                        Define = row.TryGetProperty("define", out var define) ? define.GetString() : null,
                    });
                }
            }

            return rows;
        }

        private static int OpsOfCatalogueJson()
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Suite(), "catalogue.json")));
            return doc.RootElement.GetProperty("ops").GetInt32();
        }

        [TestCase("nope")]
        [TestCase("cfe")]
        public void The_variant_registers_catalogue_json_rows_in_order(string role)
        {
            var cases = role == "nope" ? Nope() : Cfe();
            var expected = CatalogueJson().Where(r => r.Variants.Contains(role)).ToList();
            Assert.That(cases.Select(c => c.Id), Is.EqualTo(expected.Select(r => r.Id)), "ids, in order");
            Assert.That(cases.Select(c => c.Name), Is.EqualTo(expected.Select(r => r.Label)), "the C# name is catalogue.json's label");
            Assert.That(cases.Select(c => c.Kind == ScenarioKind.Async ? "async" : "sync"),
                Is.EqualTo(expected.Select(r => r.FamilyKind)), "a sync family's rows are Sync, an async family's Async");
            Assert.That(cases.Select(c => c.OpsPerInvoke).Distinct(), Is.EqualTo(new[] { OpsOfCatalogueJson() }));
            Assert.That(cases.Select(c => c.ZeroAllocation), Has.All.EqualTo(ZeroAllocation.None),
                "the head-to-head reports allocation, it does not gate it");
            Assert.That(cases.Select(c => c.Id), Has.None.Contains("/"), "the hosts split case keys at '/'");
        }

        [TestCase("nope")]
        [TestCase("cfe")]
        public void Every_row_computes_its_family_s_hand_written_checksum(string role)
        {
            var cases = role == "nope" ? Nope() : Cfe();
            var family = CatalogueJson().ToDictionary(r => r.Id, r => r.Family);
            var hand = new Dictionary<string, int>();
            foreach (var c in cases.Where(c => c.Id.EndsWith(".hand", StringComparison.Ordinal)))
            {
                var sum = c.Run();
                if (hand.TryGetValue(family[c.Id], out var first)) Assert.That(sum, Is.EqualTo(first), c.Id + " against the family's other twins");
                hand[family[c.Id]] = sum;
            }

            foreach (var c in cases)
            {
                Assert.That(c.Run(), Is.EqualTo(hand[family[c.Id]]), c.Id);
                Assert.That(c.Run(), Is.EqualTo(hand[family[c.Id]]), c.Id + ", second call");
            }
        }

        [Test]
        public void The_hand_written_twins_are_the_same_in_both_variants()
        {
            var n = Nope().Where(c => c.Id.EndsWith(".hand", StringComparison.Ordinal)).ToList();
            var c = Cfe().Where(c => c.Id.EndsWith(".hand", StringComparison.Ordinal)).ToList();
            Assert.That(n.Select(x => x.Id), Is.EqualTo(c.Select(x => x.Id)));
            Assert.That(n.Select(x => x.Name), Is.EqualTo(c.Select(x => x.Name)));
            Assert.That(n.Select(x => x.Run()), Is.EqualTo(c.Select(x => x.Run())));

            // The same source files: Scenarios/Common is compiled into both variants (Variants/HeadToHead.targets).
            var common = new[] { "HandSync", "HandAsync", "Drive", "Shop", "World", "Gates", "Affinity" };
            foreach (var name in common)
            {
                var a = typeof(nope::NOPE.HeadToHead.Shop).Assembly.GetType("NOPE.HeadToHead." + name);
                var b = typeof(cfe::NOPE.HeadToHead.Shop).Assembly.GetType("NOPE.HeadToHead." + name);
                Assert.That(a, Is.Not.Null, name + " in H2HNope");
                Assert.That(b, Is.Not.Null, name + " in H2HCfe");
                Assert.That(Signatures(a), Is.EqualTo(Signatures(b)), name);
            }
        }

        private static IEnumerable<string> Signatures(Type t)
        {
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly;
            return t.GetMembers(all).Select(m => m.MemberType + " " + m).OrderBy(s => s, StringComparer.Ordinal).ToList();
        }

        [Test]
        public void No_library_row_runs_in_the_other_library_s_process()
        {
            Assert.That(Nope().Select(c => c.Id), Has.None.Contains(".cfe."));
            Assert.That(Cfe().Select(c => c.Id), Has.None.Contains(".nope."));
            Assert.That(typeof(nope::NOPE.HeadToHead.Shop).Assembly.GetReferencedAssemblies().Select(a => a.Name),
                Has.None.EqualTo("CSharpFunctionalExtensions"));
        }

        [Test]
        public void The_rows_only_the_players_build_are_not_in_a_CoreCLR_build()
        {
            var playersOnly = AllOfCatalogueJson().Where(r => PlayersOnly.Contains(r.Define)).Select(r => r.Id).ToList();
            Assert.That(playersOnly, Is.Not.Empty, "catalogue.json lists the players' rows on Awaitable");
            Assert.That(Nope().Select(c => c.Id).Concat(Cfe().Select(c => c.Id)).Intersect(playersOnly), Is.Empty);
            Assert.That(typeof(nope::NOPE.HeadToHead.Shop).Assembly.GetReferencedAssemblies().Select(a => a.Name),
                Has.None.StartsWith("UnityEngine"), "a CoreCLR build never compiles the rows on Awaitable");
        }
    }
}
