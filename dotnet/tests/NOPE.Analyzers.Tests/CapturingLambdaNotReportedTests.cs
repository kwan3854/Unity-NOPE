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
        var left = 1;
        var right = 1;
        var passed = 1;
        var other = 1;
        var flag = bonus > 0;
        Use(Save().Map(x => x + left));
        (flag ? ref left : ref other) = 2;
        Use(Save().Map(x => x + right));
        (flag ? ref other : ref right) = 2;
        Use(Save().Map(x => x + passed));
        Bump(ref (flag ? ref passed : ref other));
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

        /// <summary>
        /// Test code is not analyzed (TestCode): a test class, its helpers and the local functions in it. Code that only
        /// sees NUnit is analyzed: in Unity every assembly does (com.unity.ext.nunit is auto-referenced).
        /// </summary>
        [Test]
        public void CapturingLambda_TestClass_IsNotAnalyzed_CodeThatOnlySeesNUnit_Is()
        {
            AnalyzerCase.Of(World.With(@"
    void M(int bonus)
    {
        Use(Save().Map(x => x + bonus)); // expect NOPE004
    }") + @"
public class Levels : Game
{
    [NUnit.Framework.TestCase(1)]
    public void Loads(int bonus)
    {
        Use(Save().Map(x => x + bonus));
        void Local() => Use(Save().Map(x => x * bonus));
    }

    private void Helper(int bonus) => Use(Save().Map(x => x - bonus));
}
").Referencing(References.All.Add(References.NUnit)).Verify();
        }

        /// <summary>
        /// A reference to Unity's Test Framework says nothing either: Unity 6 compiles every Editor assembly against
        /// UnityEngine.TestRunner and UnityEditor.TestRunner (#84). Only test classes are left alone there.
        /// </summary>
        [Test]
        public void CapturingLambda_AssemblyThatSeesUnitysTestFramework_IsAnalyzedOutsideTestClasses()
        {
            var engine = Probe.Image(AnalyzerCase.Empty().Named("UnityEngine.TestRunner").File("Runner.cs", "public static class EngineRunner { }").Referencing(new[] { References.NetStandard }));
            var editor = Probe.Image(AnalyzerCase.Empty().Named("UnityEditor.TestRunner").File("Runner.cs", "public static class EditorRunner { }").Referencing(new[] { References.NetStandard }));

            AnalyzerCase.Of(World.With(@"
    void M(int bonus)
    {
        Use(Save().Map(x => x + bonus)); // expect NOPE004
    }") + @"
public class Levels : Game
{
    [NUnit.Framework.Test]
    public void Loads() => Use(Save().Map(x => x + Count()));
}
").Referencing(References.All.Add(References.NUnit).Add(engine).Add(editor)).Verify();
        }

        /// <summary>
        /// Reserved #105 overloads are marked [Obsolete(..., true)] (CS0619), so no usable state overload exists. Since
        /// #238 these are MapError and Finally (and Maybe's ToResultWith, which has no asynchronous form without a
        /// state that a lambda could be passed to); the four that became real are reported
        /// (CapturingLambda_AsyncStateOverloadsOfIssue238_AreReported).
        /// </summary>
        [Test]
        public void CapturingLambda_ReservedObsoleteStateOverloads_AreNotReported()
        {
            Check.Members(@"
    UniTask<string> FormatAsync(string error, string prefix) => throw null;
    UniTask<int> FinishAsync(Result<int, string> result, int bonus) => throw null;

    async UniTask M(int bonus, string prefix)
    {
        Use(await Save().MapError(async e => await FormatAsync(e, prefix)));
        Log(await Save().Finally(async r => await FinishAsync(r, bonus)));
    }");

            Check.MembersWithAwaitable(@"
    Awaitable<string> FormatAsync(string error, string prefix) => throw null;
    Awaitable<int> FinishAsync(Result<int, string> result, int bonus) => throw null;

    async Awaitable M(int bonus, string prefix)
    {
        Use(await Save().MapError(e => FormatAsync(e, prefix)));
        Log(await Save().Finally(r => FinishAsync(r, bonus)));
    }");
        }

        /// <summary>
        /// The verbs of #238 have a state overload only for a callback that returns a task. A synchronous callback on a
        /// task receiver has none yet, so its capture is not reported.
        /// </summary>
        [Test]
        public void CapturingLambda_SynchronousCallbackOnATaskReceiver_OfTheVerbsOfIssue238_IsNotReported()
        {
            Check.Members(@"
    UniTask<Maybe<int>> FindUniTask() => throw null;

    async UniTask M(int bonus)
    {
        Use(await SaveUniTask().OrElse(() => Result<int, string>.Success(bonus)));
        Use(await SaveUniTask().TapError(e => Log(e + bonus)));
        Use(await SaveUniTask().Check(x => Result<int, string>.Success(x + bonus)));
        Log(await FindUniTask().Map(x => x + bonus));
        Log(await FindUniTask().Bind(x => Maybe<int>.From(x + bonus)));
        Log(await FindUniTask().Tap(x => Log(x + bonus)));
        Log(await FindUniTask().Match(x => x + bonus, () => bonus));
    }");

            Check.MembersWithAwaitable(@"
    Awaitable<Maybe<int>> FindAwaitable() => throw null;

    async Awaitable M(int bonus)
    {
        Use(await SaveAwaitable().OrElse(() => Result<int, string>.Success(bonus)));
        Use(await SaveAwaitable().TapError(e => Log(e + bonus)));
        Use(await SaveAwaitable().Check(x => Result<int, string>.Success(x + bonus)));
        Log(await FindAwaitable().Map(x => x + bonus));
        Log(await FindAwaitable().Bind(x => Maybe<int>.From(x + bonus)));
        Log(await FindAwaitable().Tap(x => Log(x + bonus)));
        Log(await FindAwaitable().Match(x => x + bonus, () => bonus));
    }");
        }

        /// <summary><c>nameof</c> is a compile-time constant string and never captures a local, parameter or <c>this</c>.</summary>
        [Test]
        public void CapturingLambda_NameOfLocalParameterOrField_IsNotReported()
        {
            Check.Members(@"
    int level;

    void M(int bonus)
    {
        var local = Count();
        Log(Save().Map(static x => nameof(local)));
        Log(Save().Map(static x => nameof(bonus)));
        Log(Save().Map(static x => nameof(level)));
        Log(Save().Map(x => nameof(local).Length + x));
        Log(Save().Map(x => nameof(bonus).Length + x));
        Log(Save().Map(x => nameof(this.level).Length + x));
    }");
        }

        /// <summary>An expression tree is not compiled into a delegate closure and cannot hold tuple literals (CS8143).</summary>
        [Test]
        public void CapturingLambda_InsideExpressionTree_IsNotReported()
        {
            Check.Members(@"
    void M(int bonus, int penalty)
    {
        System.Linq.Expressions.Expression<Func<Result<int, string>>> one = () => Save().Map(x => x + bonus);
        System.Linq.Expressions.Expression<Func<Result<int, string>>> two = () => Save().Map(x => x + bonus + penalty);
        Log(one);
        Log(two);
    }");
        }
    }
}
