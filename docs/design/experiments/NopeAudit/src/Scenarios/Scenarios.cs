// One scenario source, compiled once per API variant, so every variant runs *textually identical* user code:
//   VARIANT_CURRENT  -> the shipping package (NOPE.Runtime.Core.*)
//   VARIANT_NEXT     -> prototype (docs/design/experiments/NopeAudit/src/Prototype) without AggressiveInlining on extensions
//   VARIANT_NEXTINL  -> prototype with AggressiveInlining on extensions
// Each scenario models a slice of a gameplay frame over World.Count entities and returns a checksum, which
// must be identical across variants (the harness prints it) - a cheap equivalence test for the prototype.
// AUDIT_NO_ASYNC leaves the async scenarios out; unity/code-size.sh uses it to measure their share of the native code.
using System;
using System.Collections.Generic;
using NopeAudit;
#if NOPE_UNITASK && !AUDIT_NO_ASYNC
using Cysharp.Threading.Tasks;
#endif

#if VARIANT_CURRENT
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.Core.Maybe;
namespace NopeAudit.Current
#elif VARIANT_NEXT
using NopeNext;
namespace NopeAudit.Next
#else
using NopeNextInl;
namespace NopeAudit.NextInl
#endif
{
    public sealed class Scenarios
    {
#if VARIANT_CURRENT
        public const string Variant = "current";
#elif VARIANT_NEXT
        public const string Variant = "next";
#else
        public const string Variant = "next+inline";
#endif
        const int N = World.Count;
        readonly World _world = new World();
        static int s_sink;

        public static void Register(List<BenchCase> list)
        {
            var s = new Scenarios();
            void Add(string scenario, Func<int> run) => list.Add(new BenchCase { Scenario = scenario, Variant = Variant, Run = run, OpsPerInvoke = N });

            Add("S1 small-struct pipeline, 100% ok", () => s.SmallStruct(0));
            Add("S1 small-struct pipeline, 90% ok", () => s.SmallStruct(10));
            Add("S1 small-struct pipeline, 50% ok", () => s.SmallStruct(2));
            Add("S2 reference payload + string error", s.RefPayload);
            Add("S3 48-byte struct payload", s.LargeStruct);
            Add("S4 captured state (closures)", s.CapturedClosures);
#if !VARIANT_CURRENT
            Add("S4 captured state (TState)", s.CapturedTState);
#endif
            Add("S5 MapSafe, no exception thrown", s.MapSafeNoThrow);
            Add("S6 CombineValues (3-tuple)", s.CombineTuple);
            Add("S6 CombineValues (params)", s.CombineParams);
            Add("S7 Maybe: dictionary lookup pipeline", s.MaybeLookup);
#if NOPE_UNITASK && !AUDIT_NO_ASYNC
            Add("A1 async pipeline, source already completed", s.AsyncCompleted);
            Add("A2 async pipeline, source pending", s.AsyncPendingSource);
            Add("A3 async pipeline, one real await mid-chain", s.AsyncPendingMid);
            Add("A4 async MapSafe, completed", s.AsyncMapSafe);
#endif
        }

        /// <summary>Managed size of the instantiations that show up in the scenarios (layout differs per runtime).</summary>
        public static void ReportSizes(Action<string, string, int> report)
        {
            report(Variant, "Result<int, ErrorCode>", SizeOf<Result<int, ErrorCode>>());
            report(Variant, "Result<int, string>", SizeOf<Result<int, string>>());
            report(Variant, "Result<bool, string>", SizeOf<Result<bool, string>>());
            report(Variant, "Result<Unit, string>", SizeOf<Result<Unit, string>>());
            report(Variant, "Result<Entity, ErrorCode>", SizeOf<Result<Entity, ErrorCode>>());
            report(Variant, "Result<Entity, string>", SizeOf<Result<Entity, string>>());
            report(Variant, "Result<HitInfo, ErrorCode>", SizeOf<Result<HitInfo, ErrorCode>>());
            report(Variant, "Maybe<int>", SizeOf<Maybe<int>>());
            report(Variant, "Maybe<Entity>", SizeOf<Maybe<Entity>>());
        }

        static int SizeOf<T>() where T : struct
        {
#if UNITY_5_3_OR_NEWER
            return Unity.Collections.LowLevel.Unsafe.UnsafeUtility.SizeOf<T>();
#else
            return System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
#endif
        }

        // ---- helpers shared by scenarios (kept out of line so the pipeline, not the source, is what is measured)

        static Result<int, ErrorCode> Validate(int i, int failEvery)
        {
            if (failEvery != 0 && i % failEvery == 0) return ErrorCode.NotFound;
            return i;
        }

        Result<Entity, string> Find(int id)
        {
            if (!_world.ById.TryGetValue(id, out var e)) return "not found";
            return e;
        }

        static Result<HitInfo, ErrorCode> Raycast(int i)
        {
            if (i % 8 == 0) return ErrorCode.NotFound;
            return new HitInfo { X = i, Y = 1, Z = 2, EntityId = i, Layer = i & 7, Tick = i, Distance = (i % 128), Flags = 0 };
        }

        // ---- S1: Result<int, enum>, non-capturing lambdas, parametrised success ratio

        public int SmallStruct(int failEvery)
        {
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                sum += Validate(i, failEvery)
                    .Map(x => x * 3 + 1)
                    .Bind(x => (x & 7) != 0 ? Result<int, ErrorCode>.Success(x >> 1) : ErrorCode.OutOfRange)
                    .Ensure(x => x >= 0, ErrorCode.Blocked)
                    .Tap(x => s_sink += x)
                    .Match(x => x, e => -(int)e);
            }
            return sum;
        }

        // ---- S2: Result<class, string>

        public int RefPayload()
        {
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                sum += Find(i)
                    .Ensure(e => e.Alive, "dead")
                    .Map(e => e.Hp)
                    .Bind(hp => hp > 60 ? Result<int, string>.Success(hp - 1) : "low hp")
                    .Match(hp => hp, err => err.Length);
            }
            return sum;
        }

        // ---- S3: Result<48-byte struct, enum>

        public int LargeStruct()
        {
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                sum += Raycast(i)
                    .Ensure(h => h.Distance < 100f, ErrorCode.OutOfRange)
                    .Map(h => { h.Flags |= 1; return h; })
                    .Bind(h => h.Layer != 3 ? Result<HitInfo, ErrorCode>.Success(h) : ErrorCode.Blocked)
                    .Match(h => h.EntityId + h.Flags, e => -(int)e);
            }
            return sum;
        }

        // ---- S4: lambdas that need per-call state (the normal case in gameplay code)

        public int CapturedClosures()
        {
            var world = _world;
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                int attackerTeam = i & 3;
                int baseDamage = 5 + (i & 15);
                sum += Find(N - 1 - i)
                    .Ensure(e => e.Team != attackerTeam, "friendly fire")
                    .Map(e => e.Hp - (baseDamage + world.DamageBonus))
                    .Tap(hp => world.Applied += hp)
                    .Match(hp => hp, err => 0);
            }
            return sum;
        }

#if !VARIANT_CURRENT
        public int CapturedTState()
        {
            var world = _world;
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                int attackerTeam = i & 3;
                int baseDamage = 5 + (i & 15);
                sum += Find(N - 1 - i)
                    .Ensure(attackerTeam, static (e, team) => e.Team != team, "friendly fire")
                    .Map((world, baseDamage), static (e, s) => e.Hp - (s.baseDamage + s.world.DamageBonus))
                    .Tap(world, static (hp, w) => w.Applied += hp)
                    .Match(hp => hp, err => 0);
            }
            return sum;
        }
#endif

        // ---- S5: MapSafe on the path where nothing throws (the path users pay for on every call)

        public int MapSafeNoThrow()
        {
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                sum += Validate(i, 10)
                    .MapSafe(x => 1000 / (x + 1), ex => ErrorCode.Blocked)
                    .Match(x => x, e => -(int)e);
            }
            return sum;
        }

        // ---- S6: Combine

        public int CombineTuple()
        {
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                var c = Result.CombineValues(Validate(i, 31), Validate(i + 1, 31), Validate(i + 2, 31));
                sum += c.Match(t => t.Item1 + t.Item2 + t.Item3, e => -(int)e);
            }
            return sum;
        }

        public int CombineParams()
        {
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                // six arguments: the shipping package has tuple overloads up to five, so this binds to params
                var c = Result.CombineValues(Validate(i, 61), Validate(i + 1, 61), Validate(i + 2, 61),
                    Validate(i + 3, 61), Validate(i + 4, 61), Validate(i + 5, 61));
                sum += c.Match(a => a[0] + a[5], e => -(int)e);
            }
            return sum;
        }

        // ---- S7: Maybe

        public int MaybeLookup()
        {
            var dict = _world.ById;
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                sum += dict.TryFind(i)
                    .Where(e => e.Alive)
                    .Map(e => e.Hp)
                    .GetValueOrDefault(-1);
            }
            return sum;
        }

#if NOPE_UNITASK && !AUDIT_NO_ASYNC
        // ---- async: all scenarios are driven to completion synchronously and deterministically (no scheduler,
        // no thread hops) so that what is measured is the library's own overhead, not PlayerLoop latency.

        static UniTask<Result<int, ErrorCode>> LoadCached(int i) => UniTask.FromResult(Validate(i, 10));
        static UniTask<Result<int, ErrorCode>> SaveCached(int x) => UniTask.FromResult((Result<int, ErrorCode>)(x + 1));

        public int AsyncCompleted()
        {
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                var task = LoadCached(i)
                    .Map(x => x * 3 + 1)
                    .Bind(x => SaveCached(x))
                    .Ensure(x => x >= 0, ErrorCode.Blocked)
                    .Tap(x => s_sink += x);
                sum += task.GetAwaiter().GetResult().Match(x => x, e => -(int)e);
            }
            return sum;
        }

        public int AsyncPendingSource()
        {
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                var source = AutoResetUniTaskCompletionSource<Result<int, ErrorCode>>.Create();
                var task = source.Task
                    .Map(x => x * 3 + 1)
                    .Bind(x => SaveCached(x))
                    .Ensure(x => x >= 0, ErrorCode.Blocked)
                    .Tap(x => s_sink += x);
                source.TrySetResult(Validate(i, 10)); // the "network response" arrives
                sum += task.GetAwaiter().GetResult().Match(x => x, e => -(int)e);
            }
            return sum;
        }

        AutoResetUniTaskCompletionSource<Result<int, ErrorCode>> _pendingIo;
        Func<int, UniTask<Result<int, ErrorCode>>> _startIo; // cached so the scenario itself allocates no delegate

        UniTask<Result<int, ErrorCode>> StartIo(int x)
        {
            _pendingIo = AutoResetUniTaskCompletionSource<Result<int, ErrorCode>>.Create();
            return _pendingIo.Task;
        }

        public int AsyncPendingMid()
        {
            if (_startIo == null) _startIo = StartIo;
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                _pendingIo = null;
                var task = LoadCached(i)              // validated synchronously (cache hit)
                    .Map(x => x * 3 + 1)
                    .Bind(_startIo)                   // one real asynchronous operation
                    .Ensure(x => x >= 0, ErrorCode.Blocked)
                    .Tap(x => s_sink += x);
                if (_pendingIo != null) _pendingIo.TrySetResult(i);
                sum += task.GetAwaiter().GetResult().Match(x => x, e => -(int)e);
            }
            return sum;
        }

        static UniTask<int> DivideAsync(int x) => UniTask.FromResult(1000 / (x + 1));

        public int AsyncMapSafe()
        {
            int sum = 0;
            for (int i = 0; i < N; i++)
            {
                var task = LoadCached(i).MapSafe(x => DivideAsync(x), ex => ErrorCode.Blocked);
                sum += task.GetAwaiter().GetResult().Match(x => x, e => -(int)e);
            }
            return sum;
        }
#endif
    }
}
