using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE004, the cases that are not reported: a lambda that captures nothing, a call without an overload with a
    /// state for its shape, and a capture that a state would not replace (#84: a false report is worse than a
    /// missed one).
    /// </summary>
    [TestFixture]
    public class CapturingLambdaNotReportedTests
    {
        [Test]
        public void CapturingLambda_LambdaThatCapturesNothing_IsNotReported()
        {
            Check.Members(@"
    static int Limit;

    void M()
    {
        const int bonus = 2;
        Use(Save().Map(x => x + 1));
        Use(Save().Map(static x => x + 1));
        Use(Save().Map(x => x + bonus));
        Use(Save().Map(x => x + Limit));
        Use(Save().Map(x => { var y = x + 1; return y * 2; }));
        Use(Save().Map(x => nameof(Limit).Length + x));
        Use(Save().Map(x => Maybe<int>.From(x).Map(y => y * 2).HasValue ? x : 0));
        static int Half(int value) => value / 2;
        Use(Save().Map(x => Half(x)));
        Use(Save().Map(x => { int Twice(int y) { var z = y; return z * 2; } return Twice(x); }));
    }");
        }

        [Test]
        public void CapturingLambda_CallThatAlreadyPassesAState_IsNotReported()
        {
            Check.Members(@"
    void M(int bonus, int penalty)
    {
        Use(Save().Map(bonus, (x, b) => x + b));
        Use(Save().Map(bonus, (x, b) => x + b + penalty));
        Log(Save().Match((bonus, penalty), (x, s) => x + s.bonus, (e, s) => s.penalty));
    }");
        }

        [Test]
        public void CapturingLambda_ShapeWithoutAStateOverload_IsNotReported()
        {
            Check.Members(@"
    UniTask<Maybe<int>> FindLater() => throw null;

    async UniTask M(int bonus)
    {
        Use(Save().Tap(() => Log(bonus)));
        Log(Find().OrElse(() => Maybe<int>.From(bonus)));
        Log(Find().Select(x => x + bonus));
        Use(Save().MapSafe(x => x + bonus, e => e.Message));
        Log(await FindLater().Map(x => x + bonus));
    }");
        }

        [Test]
        public void CapturingLambda_AwaitableShapeWithoutAStateOverload_IsNotReported()
        {
            Check.MembersWithAwaitable(@"
    Awaitable<Maybe<int>> FindLater() => throw null;

    async Awaitable M(int bonus)
    {
        Log(await FindLater().Map(x => x + bonus));
        Log(await FindLater().Match(x => x + bonus, () => bonus));
    }");
        }

        [Test]
        public void CapturingLambda_VariableWrittenAfterItsDeclaration_IsNotReported()
        {
            Check.Members(@"
    void Bump(ref int value) { }

    void Set(out int value) { value = 0; }

    void M(int bonus)
    {
        var total = 0;
        Use(Save().Tap(x => total += x));
        var later = Count();
        Use(Save().Map(x => x + later));
        later = 2;
        var step = 1;
        Use(Save().Map(x => x + step));
        Bump(ref step);
        var pair = 1;
        Use(Save().Map(x => x + pair));
        (pair, _) = (2, 3);
        Use(Save().Map(x => x + bonus));
        bonus++;
        var counted = 0;
        Use(Save().Map(x => x + counted));
        Set(out counted);
        var aliased = 0;
        Use(Save().Map(x => x + aliased));
        ref var alias = ref aliased;
        var nulled = """";
        Use(Save().Map(x => x + nulled.Length));
        nulled ??= ""none"";
    }");
        }

        [Test]
        public void CapturingLambda_CaptureOfAMutableStruct_IsNotReported()
        {
            Check.Members(@"
    public struct Counter
    {
        public int N;
        public int Next() => ++N;
    }

    void M(Counter counter, (int A, int B) pair)
    {
        Use(Save().Map(x => x + counter.Next()));
        var copy = new Counter();
        Use(Save().Map(x => x + copy.N));
        Use(Save().Map(x => x + pair.A));
    }");
        }

        [Test]
        public void CapturingLambda_LambdaThatUsesBaseOrAnOuterLocalFunction_IsNotReported()
        {
            Check.Members(@"
    void M(int bonus)
    {
        Use(Save().Map(x => x + bonus + base.GetHashCode()));
        int Twice(int value) => value * 2 + bonus;
        Use(Save().Map(x => Twice(x)));
        Use(Save().Map(x => Find().Map(Twice).HasValue ? x : 0));
    }");
        }

        [Test]
        public void CapturingLambda_ArgumentThatIsNotALambda_IsNotReported()
        {
            Check.Members(@"
    int Twice(int value) => value * 2;

    void M(int bonus)
    {
        Func<int, int> stored = x => x + bonus;
        Use(Save().Map(stored));
        Use(Save().Map(Twice));
        Log(from x in Find() select x + bonus);
    }");
        }

        [Test]
        public void CapturingLambda_MethodThatIsNotNopes_IsNotReported()
        {
            Check.Members(@"
    static class Mine
    {
        public static int Map(int value, Func<int, int> selector) => selector(value);

        public static int Map<TState>(int value, TState state, Func<int, TState, int> selector) => selector(value, state);
    }

    void M(int bonus)
    {
        Log(Mine.Map(1, x => x + bonus));
        Log(new List<int>().ConvertAll(x => x + bonus));
    }");
        }

        [Test]
        public void CapturingLambda_TestCode_IsNotAnalyzed()
        {
            AnalyzerCase.Of(World.With(@"
    void M(int bonus)
    {
        Use(Save().Map(x => x + bonus));
    }")).Referencing(References.All.Add(References.NUnit)).Verify();
        }
    }
}
