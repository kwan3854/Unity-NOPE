// The scenario catalogue of the regression suite (#97; docs/design/07-benchmark-methodology.md, B-1).
//
// This source is compiled once per variant, against that variant's NOPE sources (Variants/Variant.targets), and
// nothing else differs between the variants (B-2). Every scenario is a pipeline a game would write, run over
// World.Count entities, and returns a checksum that must be the same for every variant (B-3).
//
// Rules for this file:
// - Adding or changing a scenario is a reviewed change with a stated reason, never in the same pull request as the
//   optimization it measures (B-1).
// - It compiles against the last release: it may only use API that release has. A scenario for new API arrives
//   with a define that only the variants that have the API set, and the report says which variants ran it: its
//   entry in baseline.json has "since": "v1.7.0" (the release that brings the API, newer than baseline.json's
//   release), and its registration sits inside `#if NOPE_SINCE_1_7_0`. tools/regression.py run defines that symbol
//   for the Candidate variant only, so the Baseline variant (the release) leaves the scenario out and the report
//   judges it in the candidate alone. When the release that has the API becomes the baseline, the `since` and the
//   `#if` go (CONTRIBUTING.md, release step 5) and the scenario counts for both variants.
// - Its zero-allocation mark is baseline.json's: true, false, or ZeroAllocation.On("net9.0") for a scenario that
//   is 0 B on the frameworks listed only.
// - C# 9 and netstandard2.1, so that a Unity player can compile it unchanged (phase 2).
// - A lambda that is meant to capture nothing is `static`, so that the compiler keeps it that way.
// - What a side-effect-only operator (Tap) does goes into the checksum (B-3): its action writes s_sink (S4:
//   World.Applied), which the scenario resets when it starts and folds into the value it returns (WithSink). A Tap
//   that skipped its action, or ran it twice, changes the checksum.
using System;
using System.Collections.Generic;
using NOPE.Regression.Harness;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

[assembly: ScenarioCatalogue(typeof(NOPE.Regression.Catalogue.Scenarios))]

namespace NOPE.Regression.Catalogue
{
    public sealed partial class Scenarios : IScenarioCatalogue
    {
        private const int N = World.Count;

        /// <summary>Pipeline executions per call in the exceptional scenario: one throw costs microseconds.</summary>
        private const int ThrowingOps = 100;

        /// <summary>What the Tap actions write; reset when a scenario starts, part of its checksum (WithSink).</summary>
        private static int s_sink;
        private static int s_secondaryCursor;
        private static int s_cacheCursor;

        /// <summary>The data set. Static, so that a lambda can reach it without capturing anything.</summary>
        private static readonly World s_world = new World();

        /// <summary>The catalogue, in catalogue order. Mixed mode runs it in this order and reversed (B-4).</summary>
        public IReadOnlyList<ScenarioCase> Create()
        {
            var list = new List<ScenarioCase>();

            void Add(string id, string name, ScenarioKind kind, ZeroAllocation zeroAllocation, Func<int> run, int ops = N)
            {
                list.Add(new ScenarioCase(id, name, kind, ops, zeroAllocation, run));
            }

            const ScenarioKind Sync = ScenarioKind.Sync;
            Add("S1.100", "Result<int, enum>: Map, Bind, Ensure, Tap, Match; 100% success", Sync, true, () => SmallStruct(0));
            Add("S1.90", "Result<int, enum>: Map, Bind, Ensure, Tap, Match; 90% success", Sync, true, () => SmallStruct(10));
            Add("S1.50", "Result<int, enum>: Map, Bind, Ensure, Tap, Match; 50% success", Sync, true, () => SmallStruct(2));
            Add("S2", "Result<class, string>: lookup, Ensure, Map, Bind, Match", Sync, true, ReferencePayload);
            Add("S3", "Result<48-byte struct, enum>: Ensure, Map, Bind, Match", Sync, true, LargeStruct);
            Add("S4", "Lambdas that capture per-call state (closures)", Sync, false, CapturedClosures);
#if NOPE_SINCE_1_7_0
            Add("S4.state", "S4 with state-passing overloads: one ValueTuple state, nothing captured", Sync, true, StatePassing);
#endif
            Add("S5", "MapSafe, nothing thrown", Sync, false, MapSafeNoThrow);
            Add("S6.tuple", "CombineValues of 3 results (tuple)", Sync, true, CombineTuple);
            Add("S6.params", "CombineValues of 6 results (params array)", Sync, false, CombineParams);
            Add("S7", "Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses", Sync, true, MaybeLookup);
            Add("M1.int", "Many call sites: 16 Result<int, enum> pipelines, distinct lambdas", Sync, true, ManyCallSitesInt);
            Add("M2.class", "Many call sites: 16 Result<class, string> pipelines, distinct lambdas", Sync, true, ManyCallSitesClass);
            Add("F1", "Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse", Sync, true, FailureRecovery);
            Add("L1", "Long chain: 13 steps on Result<int, enum>", Sync, true, LongChain);
            Add("C1", "Conversions: Maybe to Result to Maybe to Result", Sync, true, Conversions);
            Add("P1.closure", "Purchase: Ensure, Ensure, Bind, Map, Match; lambdas capture the player and the shop", Sync, false, PurchaseClosure);
            Add("P1.static", "Purchase: the same, lambdas read a static shop and capture nothing", Sync, true, PurchaseStatic);
#if NOPE_SINCE_1_7_0
            Add("P1.state", "Purchase: the same, state-passing overloads, reference-type state", Sync, true, PurchaseState);
            Add("P1.tuple", "Purchase: the same, state-passing overloads, ValueTuple state", Sync, true, PurchaseTuple);
#endif
#if NOPE_UNITASK
            AddAsync(list);
#endif
            Add("X1", "MapSafe, every call throws (reported separately)", ScenarioKind.Exceptional, false, MapSafeThrows, ThrowingOps);
            return list;
        }

        // ---- helpers shared by scenarios: the data sources, kept out of the pipelines

        /// <summary>The checksum of a scenario whose Tap actions write s_sink: the pipelines' sum, and Tap's work.</summary>
        private static int WithSink(int sum)
        {
            return unchecked(sum * 31 + s_sink);
        }

        private static Result<int, ErrorCode> Validate(int i, int failEvery)
        {
            if (failEvery != 0 && i % failEvery == 0) return ErrorCode.NotFound;
            return i;
        }

        private static Result<Entity, string> Find(int id)
        {
            if (!s_world.ById.TryGetValue(id, out var e)) return "not found";
            return e;
        }

        private static Result<HitInfo, ErrorCode> Raycast(int i)
        {
            if (i % 8 == 0) return ErrorCode.NotFound;
            return new HitInfo { X = i, Y = 1, Z = 2, EntityId = i, Layer = i & 7, Tick = i, Distance = i % 128, Flags = 0 };
        }

        // ---- S1: Result<int, enum>, lambdas that capture nothing, three success ratios

        private static int SmallStruct(int failEvery)
        {
            s_sink = 0;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                sum += Validate(i, failEvery)
                    .Map(static x => x * 3 + 1)
                    .Bind(static x => (x & 7) != 0 ? Result<int, ErrorCode>.Success(x >> 1) : ErrorCode.OutOfRange)
                    .Ensure(static x => x >= 0, ErrorCode.Blocked)
                    .Tap(static x => s_sink += x)
                    .Match(static x => x, static e => -(int)e);
            }

            return WithSink(sum);
        }

        // ---- S2: Result<class, string>

        private static int ReferencePayload()
        {
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                sum += Find(i)
                    .Ensure(static e => e.Alive, "dead")
                    .Map(static e => e.Hp)
                    .Bind(static hp => hp > 60 ? Result<int, string>.Success(hp - 1) : "low hp")
                    .Match(static hp => hp, static err => err.Length);
            }

            return sum;
        }

        // ---- S3: Result<48-byte struct, enum>

        private int LargeStruct()
        {
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                sum += Raycast(i)
                    .Ensure(static h => h.Distance < 100f, ErrorCode.OutOfRange)
                    .Map(static h =>
                    {
                        h.Flags |= 1;
                        return h;
                    })
                    .Bind(static h => h.Layer != 3 ? Result<HitInfo, ErrorCode>.Success(h) : ErrorCode.Blocked)
                    .Match(static h => h.EntityId + h.Flags, static e => -(int)e);
            }

            return sum;
        }

        // ---- S4: lambdas that need per-call state, the normal case in gameplay code

        private static int CapturedClosures()
        {
            var world = s_world;
            world.Applied = 0;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                var attackerTeam = i & 3;
                var baseDamage = 5 + (i & 15);
                sum += Find(N - 1 - i)
                    .Ensure(e => e.Team != attackerTeam, "friendly fire")
                    .Map(e => e.Hp - (baseDamage + world.DamageBonus))
                    .Tap(hp => world.Applied += hp)
                    .Match(static hp => hp, static err => 0);
            }

            return unchecked(sum * 31 + world.Applied);
        }

        // ---- S5: MapSafe on the path where nothing throws, the path users pay for on every call

        private static int MapSafeNoThrow()
        {
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                sum += Validate(i, 10)
                    .MapSafe(static x => 1000 / (x + 1), static ex => ErrorCode.Blocked)
                    .Match(static x => x, static e => -(int)e);
            }

            return sum;
        }

        // ---- S6: CombineValues

        private static int CombineTuple()
        {
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                var c = Result.CombineValues(Validate(i, 31), Validate(i + 1, 31), Validate(i + 2, 31));
                sum += c.Match(static t => t.Item1 + t.Item2 + t.Item3, static e => -(int)e);
            }

            return sum;
        }

        private static int CombineParams()
        {
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                // Six results: 1.6.0 has tuple overloads up to five, so this binds to params. A release that adds a
                // six-result overload changes what this line compiles to, which is what its users get on recompiling.
                var c = Result.CombineValues(Validate(i, 61), Validate(i + 1, 61), Validate(i + 2, 61),
                    Validate(i + 3, 61), Validate(i + 4, 61), Validate(i + 5, 61));
                sum += c.Match(static a => a[0] + a[5], static e => -(int)e);
            }

            return sum;
        }

        // ---- S7: Maybe

        private static int MaybeLookup()
        {
            var dict = s_world.ById;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                sum += dict.TryFind(i)
                    .Where(static e => e.Alive)
                    .Map(static e => e.Hp)
                    .GetValueOrDefault(-1);
            }

            return sum;
        }

        // ---- F1: failure-heavy recovery. 75% of the primary lookups fail; the errors are translated twice and two
        // fallbacks that capture nothing (a secondary store, then a cache) recover part of them.

        private static Result<int, ErrorCode> Primary(int i)
        {
            switch (i & 3)
            {
                case 0: return i;
                case 1: return ErrorCode.Blocked;
                default: return ErrorCode.NotFound;
            }
        }

        private static Result<int, Fault> Secondary()
        {
            var k = s_secondaryCursor++;
            if (k % 3 == 2) return Fault.Unavailable;
            return k & 255;
        }

        private static Result<int, ErrorCode> Cache()
        {
            var k = s_cacheCursor++;
            if ((k & 1) == 1) return ErrorCode.NotFound;
            return k & 127;
        }

        private static int FailureRecovery()
        {
            s_secondaryCursor = 0;
            s_cacheCursor = 0;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                sum += Primary(i)
                    .MapError(static e => e == ErrorCode.NotFound ? Fault.Missing : Fault.Denied)
                    .OrElse(static () => Secondary())
                    .Ensure(static x => x < 200, Fault.Denied)
                    .MapError(static f => f == Fault.Unavailable ? ErrorCode.Blocked : ErrorCode.OutOfRange)
                    .OrElse(static () => Cache())
                    .Match(static x => x, static e => -(int)e);
            }

            return sum;
        }

        // ---- L1: a long chain (13 steps), as a feature's whole validation would be

        private static int LongChain()
        {
            s_sink = 0;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                sum += Validate(i, 16)
                    .Map(static x => x + 1)
                    .Ensure(static x => x > 0, ErrorCode.OutOfRange)
                    .Bind(static x => (x & 15) != 0 ? Result<int, ErrorCode>.Success(x * 2) : ErrorCode.Blocked)
                    .Tap(static x => s_sink += x)
                    .Map(static x => x - 3)
                    .Ensure(static x => x % 5 != 0, ErrorCode.Dead)
                    .Map(static x => x ^ 0x55)
                    .Bind(static x => x < 1900 ? Result<int, ErrorCode>.Success(x + 7) : ErrorCode.OutOfRange)
                    .MapError(static e => e == ErrorCode.Dead ? ErrorCode.Blocked : e)
                    .Ensure(static x => x != 100, ErrorCode.NotFound)
                    .Map(static x => x >> 1)
                    .Tap(static x => s_sink ^= x)
                    .Match(static x => x, static e => -(int)e);
            }

            return WithSink(sum);
        }

        // ---- C1: Maybe and Result conversions. 1.6.0 has no Result-to-Maybe operator, so that step is the shortest
        // hand-written equivalent (Match); a later operator does not change this scenario (B-1).

        private static int Conversions()
        {
            var dict = s_world.ById;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                sum += dict.TryFind(i)
                    .ToResult(ErrorCode.NotFound)
                    .Ensure(static e => e.Alive, ErrorCode.Dead)
                    .Map(static e => e.Hp)
                    .Match(static hp => Maybe<int>.From(hp), static e => Maybe<int>.None)
                    .Where(static hp => hp > 60)
                    .OrElse(static () => Result<int, ErrorCode>.Failure(ErrorCode.OutOfRange))
                    .Match(static hp => hp, static e => -(int)e);
            }

            return sum;
        }

        // ---- X1: MapSafe whose selector throws every time. The exception swamps everything else, so it is reported
        // in a table of its own and not run in mixed mode (B-1).

        private static int Explode(int x)
        {
            throw new InvalidOperationException("the selector failed");
        }

        private static int MapSafeThrows()
        {
            var sum = 0;
            for (var i = 0; i < ThrowingOps; i++)
            {
                sum += Result<int, ErrorCode>.Success(i)
                    .MapSafe(static x => Explode(x), static ex => ex is InvalidOperationException ? ErrorCode.Blocked : ErrorCode.NotFound)
                    .Match(static x => x, static e => -(int)e);
            }

            return sum;
        }
    }
}
