extern alias nope;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using NUnit.Framework;
using Affinity = nope::NOPE.HeadToHead.Affinity;
using Drive = nope::NOPE.HeadToHead.Drive;
using ErrorInfo = nope::NOPE.HeadToHead.ErrorInfo;
using ErrorInfoEq = nope::NOPE.HeadToHead.ErrorInfoEq;
using Families = nope::NOPE.HeadToHead.Families;
using Fold = nope::NOPE.HeadToHead.Fold;
using GameError = nope::NOPE.HeadToHead.GameError;
using HandAsync = nope::NOPE.HeadToHead.HandAsync;
using HandSync = nope::NOPE.HeadToHead.HandSync;
using Messages = nope::NOPE.HeadToHead.Messages;
using Shop = nope::NOPE.HeadToHead.Shop;
using World = nope::NOPE.HeadToHead.World;

namespace NOPE.HeadToHead.Tests
{
    /// <summary>
    /// The data and the checksum can see every step: each family's outcomes are the counts catalogue.json gives (every
    /// failure step fails somewhere in the mix), and two different errors never fold to the same value.
    /// </summary>
    public class DataTests
    {
        private static Dictionary<string, Dictionary<string, int>> Outcomes()
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(CatalogueTests.Suite(), "catalogue.json")));
            var out_ = new Dictionary<string, Dictionary<string, int>>();
            foreach (var family in doc.RootElement.GetProperty("families").EnumerateArray())
            {
                out_[family.GetProperty("id").GetString()] = family.GetProperty("outcomes").EnumerateObject()
                    .ToDictionary(p => p.Name, p => p.Value.GetInt32());
            }

            return out_;
        }

        private static string Name(int result)
        {
            if (result >= 0) return "ok";
            switch ((GameError)(-result))
            {
                case GameError.ItemNotFound: return "missing";
                case GameError.LevelTooLow: return "level";
                case GameError.InsufficientGold: return "gold";
                case GameError.InventoryFull: return "inventory";
                default: throw new InvalidOperationException("unexpected result " + result);
            }
        }

        private static Dictionary<string, int> Count(IEnumerable<string> outcomes)
        {
            return outcomes.GroupBy(o => o).ToDictionary(g => g.Key, g => g.Count());
        }

        /// <summary>One purchase per id, through the hand-written twin, each result named by its error.</summary>
        private static Dictionary<string, int> Purchases(string family)
        {
            var ids = Families.Ids(family);
            if (family.StartsWith("A.", StringComparison.Ordinal))
            {
                return Count(ids.Select(id => Name(Drive.UniTask(HandAsync.UniTaskFlow, new[] { id }, false))));
            }

            return Count(ids.Select(id => Name(HandSync.Enum(new[] { id }))));
        }

        [TestCase("P.enum.mixed")]
        [TestCase("P.enum.ok")]
        [TestCase("P.enum.fail")]
        [TestCase("P.string.mixed")]
        [TestCase("P.struct.mixed")]
        [TestCase("P.structeq.mixed")]
        [TestCase("A.completed")]
        [TestCase("A.suspended")]
        public void The_purchases_of_a_family_end_as_catalogue_json_says(string family)
        {
            Assert.That(Purchases(family), Is.EquivalentTo(Outcomes()[family]));
        }

        [Test]
        public void The_lookups_of_the_Maybe_family_end_as_catalogue_json_says()
        {
            var w = Shop.World;
            var counted = Count(Families.Ids(Families.Maybe).Select(id =>
                !w.Items.TryGetValue(id, out var item) ? "missing" : item.Price < World.CheapLimit ? "keep" : "drop"));
            Assert.That(counted, Is.EquivalentTo(Outcomes()[Families.Maybe]));
        }

        [Test]
        public void Every_failure_step_fails_somewhere_in_the_mix()
        {
            var sync = Purchases(Families.EnumMixed);
            Assert.That(sync.Keys, Is.EquivalentTo(new[] { "ok", "missing", "level", "gold", "inventory" }));
            var async = Purchases(Families.AsyncSuspended);
            Assert.That(async.Keys, Is.EquivalentTo(new[] { "ok", "missing", "level", "inventory" }), "no gold step in the async flow");
        }

        [Test]
        public void Two_different_errors_never_fold_to_the_same_value()
        {
            // Two messages of one length (the checksum once folded the length).
            Assert.That(Messages.ItemNotFound.Length, Is.EqualTo(Messages.InventoryFull.Length));
            var messages = new[] { Messages.ItemNotFound, Messages.LevelTooLow, Messages.InsufficientGold, Messages.InventoryFull };
            Assert.That(messages.Select(m => Fold.Error(m)), Is.Unique);
            Assert.That(messages.Select(m => Fold.Error(m)), Is.EqualTo(messages.Select(m => Fold.Error(Messages.Code(m)))),
                "a message folds as its code");

            // A struct error folds its context too.
            Assert.That(Fold.Error(new ErrorInfo(GameError.LevelTooLow, 7)), Is.Not.EqualTo(Fold.Error(new ErrorInfo(GameError.LevelTooLow, 8))));
            Assert.That(Fold.Error(new ErrorInfo(GameError.LevelTooLow, 1255)), Is.Not.EqualTo(Fold.Error(new ErrorInfo(GameError.InsufficientGold, 0))));
            Assert.That(Fold.Error(new ErrorInfoEq(GameError.InventoryFull, 3)), Is.EqualTo(Fold.Error(new ErrorInfo(GameError.InventoryFull, 3))));
        }

        [Test]
        public void A_probe_whose_pipeline_never_resumes_fails_at_its_deadline()
        {
            var never = new TaskCompletionSource<int>();
            var e = Assert.Throws<TimeoutException>(() => Affinity.Probe("test.never", "nothing", "a Task that never completes",
                _ => never.Task, 200));
            Assert.That(e.Message, Does.Contain("test.never").And.Contain("did not complete within 200 ms"));
        }
    }
}
