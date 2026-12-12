using System;
using System.Collections.Generic;
using NUnit.Framework;
using PositioningBench;
using Migrated = PositioningBench.Migrated;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// The experiment's CFE scenarios and their migration to NOPE (Migrated/*.Migrated.cs) give the same checksum on the
    /// experiment's inputs: the mixed ids (1 in 16 does not exist, about 30% of purchases fail), ids that always
    /// succeed, and ids that do not exist. Each run starts from a fresh World and sums 4096 operations, as the
    /// experiment's harness does (Harness.ChecksumOps); where the experiment recorded the checksum
    /// (docs/design/experiments/positioning/results/coreclr-net9.md), it must be that number too.
    /// </summary>
    [NonParallelizable] // Session.World and AsyncCfeTask.Pending are statics
    public class MigratedScenarioChecksumTests
    {
        private const int Ops = 4096;

        private static readonly int[] OkIds = new World().BuildAlwaysOkIds();
        private static readonly int[] MissingIds = Range(1000, 256);
        private static readonly int[] MixedIds = Mixed(Ops);

        public static IEnumerable<TestCaseData> SyncCases()
        {
            yield return Case("Purchase_Closure, mixed", Each(MixedIds, CfeScenarios.Purchase_Closure), Each(MixedIds, Migrated.CfeScenarios.Purchase_Closure), 7083272);
            yield return Case("Purchase_Static, mixed", Each(MixedIds, (w, id) => CfeScenarios.Purchase_Static(id)), Each(MixedIds, (w, id) => Migrated.CfeScenarios.Purchase_Static(id)), 7083272);
            yield return Case("Purchase_Static, all succeed", Each(OkIds, (w, id) => CfeScenarios.Purchase_Static(id)), Each(OkIds, (w, id) => Migrated.CfeScenarios.Purchase_Static(id)), 10193964);
            yield return Case("Purchase_Static, all fail at step 1", Each(MissingIds, (w, id) => CfeScenarios.Purchase_Static(id)), Each(MissingIds, (w, id) => Migrated.CfeScenarios.Purchase_Static(id)), -4096);
            yield return Case("PurchaseString_Static, mixed", Each(MixedIds, (w, id) => CfeScenarios.PurchaseString_Static(id)), Each(MixedIds, (w, id) => Migrated.CfeScenarios.PurchaseString_Static(id)), 7068120);
            yield return Case("PurchaseStruct_Static, mixed", Each(MixedIds, (w, id) => CfeScenarios.PurchaseStruct_Static(id)), Each(MixedIds, (w, id) => Migrated.CfeScenarios.PurchaseStruct_Static(id)), 7083272);
            yield return Case("PurchaseStructEq_Static, mixed", Each(MixedIds, (w, id) => CfeScenarios.PurchaseStructEq_Static(id)), Each(MixedIds, (w, id) => Migrated.CfeScenarios.PurchaseStructEq_Static(id)), 7083272);
            yield return Case("Lookup, mixed", Each(MixedIds, CfeScenarios.Lookup), Each(MixedIds, Migrated.CfeScenarios.Lookup), 2955872);
        }

        public static IEnumerable<TestCaseData> AsyncCases()
        {
            yield return Case("Flow_Cfe, completes synchronously, mixed", CfeAsync(false, MixedIds, AsyncCfeTask.Flow_Cfe), NopeAsync(false, MixedIds, Migrated.AsyncCfeTask.Flow_Cfe), 9769752);
            yield return Case("Flow_Cfe, suspends, all succeed", CfeAsync(true, OkIds, AsyncCfeTask.Flow_Cfe), NopeAsync(true, OkIds, Migrated.AsyncCfeTask.Flow_Cfe), 10193964);
            yield return Case("Flow_Cfe, suspends, mixed", CfeAsync(true, MixedIds, AsyncCfeTask.Flow_Cfe), NopeAsync(true, MixedIds, Migrated.AsyncCfeTask.Flow_Cfe), null);
            yield return Case("Flow_Baseline, completes synchronously, mixed", CfeAsync(false, MixedIds, AsyncCfeTask.Flow_Baseline), NopeAsync(false, MixedIds, Migrated.AsyncCfeTask.Flow_Baseline), 9769752);
            yield return Case("Flow_Baseline, suspends, all succeed", CfeAsync(true, OkIds, AsyncCfeTask.Flow_Baseline), NopeAsync(true, OkIds, Migrated.AsyncCfeTask.Flow_Baseline), 10193964);
        }

        [TestCaseSource(nameof(SyncCases))]
        [TestCaseSource(nameof(AsyncCases))]
        public void Migrated_GivesTheChecksumOfTheOriginal(Func<long> original, Func<long> migrated, long? recorded)
        {
            long cfe = original();
            long nope = migrated();
            Assert.That(nope, Is.EqualTo(cfe), "the migrated NOPE code and the CFE original differ");
            if (recorded.HasValue)
                Assert.That(cfe, Is.EqualTo(recorded.Value), "the experiment recorded another checksum");
        }

        private static TestCaseData Case(string name, Func<long> original, Func<long> migrated, long? recorded) =>
            new TestCaseData(original, migrated, recorded).SetArgDisplayNames(name);

        // A fresh World, then the operation over the ids, cycling, Ops times.
        private static Func<long> Each(int[] ids, Func<World, int, int> op) => () =>
        {
            Session.World = new World();
            var w = Session.World;
            long sum = 0;
            for (int i = 0; i < Ops; i++) sum += op(w, ids[i % ids.Length]);
            return sum;
        };

        private static Func<long> CfeAsync(bool pending, int[] ids, Func<int, System.Threading.Tasks.Task<int>> flow) => () =>
        {
            Session.World = new World();
            AsyncCfeTask.Pending = pending;
            try
            {
                return AsyncCfeTask.Drive(flow, ids, Ops);
            }
            finally
            {
                AsyncCfeTask.Pending = false;
            }
        };

        private static Func<long> NopeAsync(bool pending, int[] ids, Func<int, Cysharp.Threading.Tasks.UniTask<int>> flow) => () =>
        {
            Session.World = new World();
            Migrated.AsyncCfeTask.Pending = pending;
            try
            {
                return Migrated.AsyncCfeTask.Drive(flow, ids, Ops);
            }
            finally
            {
                Migrated.AsyncCfeTask.Pending = false;
            }
        };

        private static int[] Range(int start, int count)
        {
            var ids = new int[count];
            for (int i = 0; i < count; i++) ids[i] = start + i;
            return ids;
        }

        private static int[] Mixed(int count)
        {
            var ids = new int[count];
            for (int i = 0; i < count; i++) ids[i] = World.MixedId(i);
            return ids;
        }
    }
}
