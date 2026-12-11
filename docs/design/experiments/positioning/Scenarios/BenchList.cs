// The benchmark list, shared by the console harness (CoreCLR, Mono) and the IL2CPP player.
using System;
using System.Collections.Generic;

namespace PositioningBench
{
    public static class BenchList
    {
        // Every sync scenario is invoked through one delegate per operation. That adds the same
        // small constant to every row, including the hand-written baseline, so differences between
        // rows are unaffected and ratios are slightly understated.
        private static Func<int, long> Mixed(Func<World, int, int> op)
        {
            return n =>
            {
                long s = 0;
                var w = Session.World;
                for (int i = 0; i < n; i++) s += op(w, World.MixedId(i));
                return s;
            };
        }

        private static Func<int, long> Over(int[] ids, Func<World, int, int> op)
        {
            return n =>
            {
                long s = 0;
                var w = Session.World;
                int k = 0;
                for (int i = 0; i < n; i++)
                {
                    s += op(w, ids[k]);
                    if (++k == ids.Length) k = 0;
                }
                return s;
            };
        }

        public static List<Bench> Create()
        {
            Harness.BeforeEach = () => Session.World = new World();

            var list = new List<Bench>();
            int[] okIds = new World().BuildAlwaysOkIds();
            var missingIds = new int[256];
            for (int i = 0; i < missingIds.Length; i++) missingIds[i] = 1000 + i;
            var mixedIds = new int[4096];
            for (int i = 0; i < mixedIds.Length; i++) mixedIds[i] = World.MixedId(i);

            // ---------------------------------------------------------------------------------
            const string g1 = "1. Sync purchase pipeline, enum error";
            list.Add(new Bench(g1, "mixed 70/30", "baseline (hand-written)", Mixed((w, id) => BaselineScenarios.Purchase(w, id))));
#if BENCH_NOPE
            list.Add(new Bench(g1, "mixed 70/30", "NOPE 1.4.1, capturing lambdas", Mixed((w, id) => NopeScenarios.Purchase_Closure(w, id))));
#endif
#if BENCH_CFE
            list.Add(new Bench(g1, "mixed 70/30", "CFE 3.7.0, capturing lambdas", Mixed((w, id) => CfeScenarios.Purchase_Closure(w, id))));
#endif
#if BENCH_NOPE && BENCH_PROTO
            list.Add(new Bench(g1, "mixed 70/30", "NOPE prototype, state overloads", Mixed((w, id) => NopePrototypeScenarios.Purchase_State(w, id))));
            list.Add(new Bench(g1, "mixed 70/30", "NOPE prototype, state overloads, value-tuple state", Mixed((w, id) => NopePrototypeScenarios.Purchase_StateTuple(w, id))));
            list.Add(new Bench(g1, "mixed 70/30", "NOPE prototype, struct functors", Mixed((w, id) => NopePrototypeScenarios.Purchase_StructFunctor(w, id))));
#endif
#if BENCH_NOPE && BENCH_STATE
            list.Add(new Bench(g1, "mixed 70/30", "NOPE 1.7.0, state overloads", Mixed((w, id) => NopeStateScenarios.Purchase_State(w, id))));
            list.Add(new Bench(g1, "mixed 70/30", "NOPE 1.7.0, state overloads, value-tuple state", Mixed((w, id) => NopeStateScenarios.Purchase_StateTuple(w, id))));
#endif
#if BENCH_NOPE
            list.Add(new Bench(g1, "mixed 70/30", "NOPE 1.4.1, static lambdas", Mixed((w, id) => NopeScenarios.Purchase_Static(id))));
#endif
#if BENCH_CFE
            list.Add(new Bench(g1, "mixed 70/30", "CFE 3.7.0, static lambdas", Mixed((w, id) => CfeScenarios.Purchase_Static(id))));
#endif

            list.Add(new Bench(g1, "all succeed", "baseline (hand-written)", Over(okIds, (w, id) => BaselineScenarios.Purchase(w, id))));
#if BENCH_NOPE
            list.Add(new Bench(g1, "all succeed", "NOPE 1.4.1, static lambdas", Over(okIds, (w, id) => NopeScenarios.Purchase_Static(id))));
#endif
#if BENCH_CFE
            list.Add(new Bench(g1, "all succeed", "CFE 3.7.0, static lambdas", Over(okIds, (w, id) => CfeScenarios.Purchase_Static(id))));
#endif

            list.Add(new Bench(g1, "all fail at step 1", "baseline (hand-written)", Over(missingIds, (w, id) => BaselineScenarios.Purchase(w, id))));
#if BENCH_NOPE
            list.Add(new Bench(g1, "all fail at step 1", "NOPE 1.4.1, static lambdas", Over(missingIds, (w, id) => NopeScenarios.Purchase_Static(id))));
#endif
#if BENCH_CFE
            list.Add(new Bench(g1, "all fail at step 1", "CFE 3.7.0, static lambdas", Over(missingIds, (w, id) => CfeScenarios.Purchase_Static(id))));
#endif

            // ---------------------------------------------------------------------------------
            const string g2 = "2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)";
#if BENCH_NOPE
            list.Add(new Bench(g2, "string error", "NOPE 1.4.1 Result<T,string>", Mixed((w, id) => NopeScenarios.PurchaseString_Static(id))));
#endif
#if BENCH_CFE
            list.Add(new Bench(g2, "string error", "CFE 3.7.0 Result<T>", Mixed((w, id) => CfeScenarios.PurchaseString_Static(id))));
#endif
#if BENCH_NOPE
            list.Add(new Bench(g2, "struct error (no IEquatable)", "NOPE 1.4.1", Mixed((w, id) => NopeScenarios.PurchaseStruct_Static(id))));
#endif
#if BENCH_CFE
            list.Add(new Bench(g2, "struct error (no IEquatable)", "CFE 3.7.0", Mixed((w, id) => CfeScenarios.PurchaseStruct_Static(id))));
#endif
#if BENCH_NOPE
            list.Add(new Bench(g2, "struct error (IEquatable)", "NOPE 1.4.1", Mixed((w, id) => NopeScenarios.PurchaseStructEq_Static(id))));
#endif
#if BENCH_CFE
            list.Add(new Bench(g2, "struct error (IEquatable)", "CFE 3.7.0", Mixed((w, id) => CfeScenarios.PurchaseStructEq_Static(id))));
#endif

            // ---------------------------------------------------------------------------------
            const string g3 = "3. Maybe: dictionary lookup, filter, map, default";
            list.Add(new Bench(g3, "mixed ids", "baseline (hand-written)", Mixed((w, id) => BaselineScenarios.Lookup(w, id))));
#if BENCH_NOPE
            list.Add(new Bench(g3, "mixed ids", "NOPE 1.4.1", Mixed((w, id) => NopeScenarios.Lookup(w, id))));
#endif
#if BENCH_CFE
            list.Add(new Bench(g3, "mixed ids", "CFE 3.7.0", Mixed((w, id) => CfeScenarios.Lookup(w, id))));
#endif

            // ---------------------------------------------------------------------------------
            const string g4 = "4. Async pipeline, every step completes synchronously (cache hit)";
#if BENCH_NOPE
            list.Add(new Bench(g4, "mixed 70/30", "baseline: hand-written async UniTask", n => { AsyncNope.Pending = false; return AsyncNope.Drive(AsyncNope.Flow_Baseline, mixedIds, n); }));
            list.Add(new Bench(g4, "mixed 70/30", "NOPE 1.4.1 on UniTask", n => { AsyncNope.Pending = false; return AsyncNope.Drive(AsyncNope.Flow_Nope, mixedIds, n); }));
#endif
#if BENCH_NOPE && BENCH_PROTO
            list.Add(new Bench(g4, "mixed 70/30", "NOPE prototype, sync fast path on UniTask", n => { AsyncNope.Pending = false; return AsyncNope.Drive(AsyncNope.Flow_NopeFastPath, mixedIds, n); }));
            list.Add(new Bench(g4, "mixed 70/30", "NOPE prototype, fast path without the exception guard", n => { AsyncNope.Pending = false; return AsyncNope.Drive(AsyncNope.Flow_NopeFastPathUnguarded, mixedIds, n); }));
#endif
#if BENCH_NOPE && BENCH_AWAITABLE
            list.Add(new Bench(g4, "mixed 70/30", "baseline: hand-written async Awaitable", n => { AsyncNopeAwaitable.Pending = false; return AsyncNopeAwaitable.Drive(AsyncNopeAwaitable.Flow_Baseline, mixedIds, n); }));
            list.Add(new Bench(g4, "mixed 70/30", "NOPE 1.4.1 on Awaitable", n => { AsyncNopeAwaitable.Pending = false; return AsyncNopeAwaitable.Drive(AsyncNopeAwaitable.Flow_Nope, mixedIds, n); }));
#endif
#if BENCH_CFE
            list.Add(new Bench(g4, "mixed 70/30", "baseline: hand-written async Task", n => { AsyncCfeTask.Pending = false; return AsyncCfeTask.Drive(AsyncCfeTask.Flow_Baseline, mixedIds, n); }));
            list.Add(new Bench(g4, "mixed 70/30", "CFE 3.7.0 on Task", n => { AsyncCfeTask.Pending = false; return AsyncCfeTask.Drive(AsyncCfeTask.Flow_Cfe, mixedIds, n); }));
#endif
#if BENCH_VALUETASK
#if BENCH_CFE
            list.Add(new Bench(g4, "mixed 70/30", "baseline: hand-written async ValueTask", n => { AsyncCfeValueTask.Pending = false; return AsyncCfeValueTask.Drive(AsyncCfeValueTask.Flow_Baseline, mixedIds, n); }));
            list.Add(new Bench(g4, "mixed 70/30", "CFE 3.7.0 on ValueTask (net8.0 asset only)", n => { AsyncCfeValueTask.Pending = false; return AsyncCfeValueTask.Drive(AsyncCfeValueTask.Flow_Cfe, mixedIds, n); }));
#endif
#endif

            // ---------------------------------------------------------------------------------
            const string g5 = "5. Async pipeline, two real suspensions per operation";
#if BENCH_NOPE
            list.Add(new Bench(g5, "all succeed", "baseline: hand-written async UniTask", n => { AsyncNope.Pending = true; return AsyncNope.Drive(AsyncNope.Flow_Baseline, okIds, n); }));
            list.Add(new Bench(g5, "all succeed", "NOPE 1.4.1 on UniTask", n => { AsyncNope.Pending = true; return AsyncNope.Drive(AsyncNope.Flow_Nope, okIds, n); }));
#endif
#if BENCH_NOPE && BENCH_PROTO
            list.Add(new Bench(g5, "all succeed", "NOPE prototype, sync fast path on UniTask", n => { AsyncNope.Pending = true; return AsyncNope.Drive(AsyncNope.Flow_NopeFastPath, okIds, n); }));
            list.Add(new Bench(g5, "all succeed", "NOPE prototype, fast path without the exception guard", n => { AsyncNope.Pending = true; return AsyncNope.Drive(AsyncNope.Flow_NopeFastPathUnguarded, okIds, n); }));
#endif
#if BENCH_NOPE && BENCH_AWAITABLE
            list.Add(new Bench(g5, "all succeed", "baseline: hand-written async Awaitable", n => { AsyncNopeAwaitable.Pending = true; return AsyncNopeAwaitable.Drive(AsyncNopeAwaitable.Flow_Baseline, okIds, n); }));
            list.Add(new Bench(g5, "all succeed", "NOPE 1.4.1 on Awaitable", n => { AsyncNopeAwaitable.Pending = true; return AsyncNopeAwaitable.Drive(AsyncNopeAwaitable.Flow_Nope, okIds, n); }));
#endif
#if BENCH_CFE
            list.Add(new Bench(g5, "all succeed", "baseline: hand-written async Task", n => { AsyncCfeTask.Pending = true; return AsyncCfeTask.Drive(AsyncCfeTask.Flow_Baseline, okIds, n); }));
            list.Add(new Bench(g5, "all succeed", "CFE 3.7.0 on Task", n => { AsyncCfeTask.Pending = true; return AsyncCfeTask.Drive(AsyncCfeTask.Flow_Cfe, okIds, n); }));
#endif
#if BENCH_VALUETASK
#if BENCH_CFE
            list.Add(new Bench(g5, "all succeed", "baseline: hand-written async ValueTask", n => { AsyncCfeValueTask.Pending = true; return AsyncCfeValueTask.Drive(AsyncCfeValueTask.Flow_Baseline, okIds, n); }));
            list.Add(new Bench(g5, "all succeed", "CFE 3.7.0 on ValueTask (net8.0 asset only)", n => { AsyncCfeValueTask.Pending = true; return AsyncCfeValueTask.Drive(AsyncCfeValueTask.Flow_Cfe, okIds, n); }));
#endif
#endif

            return list;
        }
    }
}
