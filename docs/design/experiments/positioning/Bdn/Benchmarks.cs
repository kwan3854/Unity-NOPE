// BenchmarkDotNet versions of the key rows, to cross-check the custom harness on CoreCLR.
// Each benchmark runs a fixed batch of operations; OperationsPerInvoke makes the report per operation.
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;

namespace PositioningBench
{
    [MemoryDiagnoser]
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
    [CategoriesColumn]
    public class PipelineBenchmarks
    {
        private const int Batch = 4096;
        private int[] _mixedIds;
        private int[] _okIds;

        [GlobalSetup]
        public void Setup()
        {
            Session.World = new World();
            _okIds = Session.World.BuildAlwaysOkIds();
            _mixedIds = new int[Batch];
            for (int i = 0; i < Batch; i++) _mixedIds[i] = World.MixedId(i);
        }

        // ---- sync, enum error, mixed ----
        [BenchmarkCategory("1 sync enum"), Benchmark(Baseline = true, OperationsPerInvoke = Batch)]
        public long Sync_Baseline()
        {
            long s = 0; var w = Session.World; var ids = _mixedIds;
            for (int i = 0; i < ids.Length; i++) s += BaselineScenarios.Purchase(w, ids[i]);
            return s;
        }

        [BenchmarkCategory("1 sync enum"), Benchmark(OperationsPerInvoke = Batch)]
        public long Sync_Nope_Static()
        {
            long s = 0; var ids = _mixedIds;
            for (int i = 0; i < ids.Length; i++) s += NopeScenarios.Purchase_Static(ids[i]);
            return s;
        }

        [BenchmarkCategory("1 sync enum"), Benchmark(OperationsPerInvoke = Batch)]
        public long Sync_Cfe_Static()
        {
            long s = 0; var ids = _mixedIds;
            for (int i = 0; i < ids.Length; i++) s += CfeScenarios.Purchase_Static(ids[i]);
            return s;
        }

        [BenchmarkCategory("1 sync enum"), Benchmark(OperationsPerInvoke = Batch)]
        public long Sync_Nope_Closure()
        {
            long s = 0; var w = Session.World; var ids = _mixedIds;
            for (int i = 0; i < ids.Length; i++) s += NopeScenarios.Purchase_Closure(w, ids[i]);
            return s;
        }

        [BenchmarkCategory("1 sync enum"), Benchmark(OperationsPerInvoke = Batch)]
        public long Sync_Cfe_Closure()
        {
            long s = 0; var w = Session.World; var ids = _mixedIds;
            for (int i = 0; i < ids.Length; i++) s += CfeScenarios.Purchase_Closure(w, ids[i]);
            return s;
        }

        [BenchmarkCategory("1 sync enum"), Benchmark(OperationsPerInvoke = Batch)]
        public long Sync_NopePrototype_State()
        {
            long s = 0; var w = Session.World; var ids = _mixedIds;
            for (int i = 0; i < ids.Length; i++) s += NopePrototypeScenarios.Purchase_State(w, ids[i]);
            return s;
        }

        [BenchmarkCategory("1 sync enum"), Benchmark(OperationsPerInvoke = Batch)]
        public long Sync_NopePrototype_StateTuple()
        {
            long s = 0; var w = Session.World; var ids = _mixedIds;
            for (int i = 0; i < ids.Length; i++) s += NopePrototypeScenarios.Purchase_StateTuple(w, ids[i]);
            return s;
        }

        [BenchmarkCategory("1 sync enum"), Benchmark(OperationsPerInvoke = Batch)]
        public long Sync_NopePrototype_StructFunctor()
        {
            long s = 0; var w = Session.World; var ids = _mixedIds;
            for (int i = 0; i < ids.Length; i++) s += NopePrototypeScenarios.Purchase_StructFunctor(w, ids[i]);
            return s;
        }

        // ---- sync, struct error without IEquatable ----
        [BenchmarkCategory("2 sync struct error"), Benchmark(Baseline = true, OperationsPerInvoke = Batch)]
        public long Struct_Nope()
        {
            long s = 0; var ids = _mixedIds;
            for (int i = 0; i < ids.Length; i++) s += NopeScenarios.PurchaseStruct_Static(ids[i]);
            return s;
        }

        [BenchmarkCategory("2 sync struct error"), Benchmark(OperationsPerInvoke = Batch)]
        public long Struct_Cfe()
        {
            long s = 0; var ids = _mixedIds;
            for (int i = 0; i < ids.Length; i++) s += CfeScenarios.PurchaseStruct_Static(ids[i]);
            return s;
        }

        // ---- async, completes synchronously ----
        [BenchmarkCategory("4 async sync-completed"), Benchmark(Baseline = true, OperationsPerInvoke = Batch)]
        public long AsyncSync_Nope_UniTask()
        {
            AsyncNope.Pending = false;
            return AsyncNope.Drive(AsyncNope.Flow_Nope, _mixedIds, Batch);
        }

        [BenchmarkCategory("4 async sync-completed"), Benchmark(OperationsPerInvoke = Batch)]
        public long AsyncSync_NopePrototype_FastPath()
        {
            AsyncNope.Pending = false;
            return AsyncNope.Drive(AsyncNope.Flow_NopeFastPath, _mixedIds, Batch);
        }

        [BenchmarkCategory("4 async sync-completed"), Benchmark(OperationsPerInvoke = Batch)]
        public long AsyncSync_NopePrototype_FastPathUnguarded()
        {
            AsyncNope.Pending = false;
            return AsyncNope.Drive(AsyncNope.Flow_NopeFastPathUnguarded, _mixedIds, Batch);
        }

        [BenchmarkCategory("4 async sync-completed"), Benchmark(OperationsPerInvoke = Batch)]
        public long AsyncSync_Cfe_Task()
        {
            AsyncCfeTask.Pending = false;
            return AsyncCfeTask.Drive(AsyncCfeTask.Flow_Cfe, _mixedIds, Batch);
        }

        [BenchmarkCategory("4 async sync-completed"), Benchmark(OperationsPerInvoke = Batch)]
        public long AsyncSync_Cfe_ValueTask()
        {
            AsyncCfeValueTask.Pending = false;
            return AsyncCfeValueTask.Drive(AsyncCfeValueTask.Flow_Cfe, _mixedIds, Batch);
        }

        // ---- async, two real suspensions ----
        [BenchmarkCategory("5 async suspended"), Benchmark(Baseline = true, OperationsPerInvoke = Batch)]
        public long AsyncPending_Nope_UniTask()
        {
            AsyncNope.Pending = true;
            return AsyncNope.Drive(AsyncNope.Flow_Nope, _okIds, Batch);
        }

        [BenchmarkCategory("5 async suspended"), Benchmark(OperationsPerInvoke = Batch)]
        public long AsyncPending_Cfe_Task()
        {
            AsyncCfeTask.Pending = true;
            return AsyncCfeTask.Drive(AsyncCfeTask.Flow_Cfe, _okIds, Batch);
        }

        [BenchmarkCategory("5 async suspended"), Benchmark(OperationsPerInvoke = Batch)]
        public long AsyncPending_Cfe_ValueTask()
        {
            AsyncCfeValueTask.Pending = true;
            return AsyncCfeValueTask.Drive(AsyncCfeValueTask.Flow_Cfe, _okIds, Batch);
        }
    }

    public static class Program
    {
        public static void Main(string[] args)
        {
            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
        }
    }
}
