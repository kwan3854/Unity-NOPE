using System.Linq;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE004, the cases that are reported: a lambda that captures a variable, passed to a method of NOPE that has
    /// an overload with a state for the same call (#84).
    /// </summary>
    [TestFixture]
    public class CapturingLambdaTests
    {
        [Test]
        public void CapturingLambda_EachKindOfCapture_IsReported()
        {
            Check.Members(@"
    int level;

    Result<int, string> Parameter(int bonus)
    {
        return Save().Map(x => x + bonus); // expect NOPE004
    }

    Result<int, string> Local()
    {
        var bonus = Count();
        return Save().Map(x => x + bonus); // expect NOPE004
    }

    Result<int, string> Field()
    {
        return Save().Map(x => x + level); // expect NOPE004
    }

    Result<int, string> InstanceMethod()
    {
        return Save().Map(x => x + Count()); // expect NOPE004
    }

    Result<int, string> ExplicitThis()
    {
        return Save().Map(x => this.Count() + x); // expect NOPE004
    }");
        }

        [Test]
        public void CapturingLambda_EveryOperatorOfResultWithAState_IsReported()
        {
            Check.Members(@"
    void Operators(int bonus, string suffix)
    {
        Use(Save().Bind(x => Result<int, string>.Success(x + bonus))); // expect NOPE004
        Use(Save().Tap(x => Log(x))); // expect NOPE004
        Use(Save().Ensure(x => x > bonus, ""small"")); // expect NOPE004
        Use(Save().EnsureWith(x => x > bonus, x => suffix)); // expect NOPE004 NOPE004
        Use(Save().MapError(e => e + suffix)); // expect NOPE004
        Use(Save().TapError(e => Log(e))); // expect NOPE004
        Use(Save().Check(x => Result<int, string>.Success(bonus))); // expect NOPE004
        Use(Save().OrElse(() => Result<int, string>.Success(bonus))); // expect NOPE004
        Log(Save().Finally(r => bonus)); // expect NOPE004
        Log(Save().Match(x => x + bonus, e => bonus)); // expect NOPE004 NOPE004
    }");
        }

        [Test]
        public void CapturingLambda_EveryOperatorOfMaybeWithAState_IsReported()
        {
            Check.Members(@"
    void Maybes(int bonus)
    {
        Log(Find().Map(x => x + bonus)); // expect NOPE004
        Log(Find().Bind(x => Maybe<int>.From(x + bonus))); // expect NOPE004
        Log(Find().Tap(x => Log(x))); // expect NOPE004
        Log(Find().Where(x => x > bonus)); // expect NOPE004
        Log(Find().Match(x => x + bonus, () => bonus)); // expect NOPE004 NOPE004
    }");
        }

        [Test]
        public void CapturingLambda_UniTaskShapes_AreReported()
        {
            Check.Members(@"
    async UniTask UniTasks(int bonus)
    {
        Use(await SaveUniTask().Map(x => x + bonus)); // expect NOPE004
        Use(await SaveUniTask().Bind(x => Result<int, string>.Success(x + bonus))); // expect NOPE004
        Use(await SaveUniTask().Tap(x => Log(x))); // expect NOPE004
        Use(await SaveUniTask().Ensure(x => x > bonus, ""small"")); // expect NOPE004
        Log(await SaveUniTask().Match(x => x + bonus, e => bonus)); // expect NOPE004 NOPE004
        Use(await Save().Bind(async x => { await WorkUniTask(); return Result<int, string>.Success(x + bonus); })); // expect NOPE004
    }");
        }

        /// <summary>
        /// The state overloads of #238: OrElse, TapError and Check of Result and Map, Bind, Tap and Match of Maybe, with
        /// a callback that returns a task, on a plain receiver and on a task receiver. Four of them were reserved until
        /// then (TapError; Maybe's Map, Tap and Match on a plain receiver) and were not reported.
        /// </summary>
        [Test]
        public void CapturingLambda_AsyncStateOverloadsOfIssue238_AreReported()
        {
            Check.Members(@"
    UniTask<Maybe<int>> FindUniTask() => throw null;
    UniTask<int> AddAsync(int x, int bonus) => throw null;
    UniTask<Maybe<int>> LookAsync(int x, int bonus) => throw null;
    UniTask<Result<int, string>> LoadAsync(int bonus) => throw null;
    UniTask TrackAsync(object value, int bonus) => throw null;

    async UniTask M(int bonus)
    {
        Use(await Save().OrElse(() => LoadAsync(bonus))); // expect NOPE004
        Use(await Save().TapError(e => TrackAsync(e, bonus))); // expect NOPE004
        Use(await Save().Check(x => LoadAsync(x + bonus))); // expect NOPE004
        Log(await Find().Map(x => AddAsync(x, bonus))); // expect NOPE004
        Log(await Find().Bind(x => LookAsync(x, bonus))); // expect NOPE004
        Log(await Find().Tap(x => TrackAsync(x, bonus))); // expect NOPE004
        Log(await Find().Match(x => AddAsync(x, bonus), () => AddAsync(0, bonus))); // expect NOPE004 NOPE004
        Use(await SaveUniTask().OrElse(() => LoadAsync(bonus))); // expect NOPE004
        Use(await SaveUniTask().TapError(e => TrackAsync(e, bonus))); // expect NOPE004
        Use(await SaveUniTask().Check(x => LoadAsync(x + bonus))); // expect NOPE004
        Log(await FindUniTask().Map(x => AddAsync(x, bonus))); // expect NOPE004
        Log(await FindUniTask().Bind(x => LookAsync(x, bonus))); // expect NOPE004
        Log(await FindUniTask().Tap(x => TrackAsync(x, bonus))); // expect NOPE004
        Log(await FindUniTask().Match(x => AddAsync(x, bonus), () => AddAsync(0, bonus))); // expect NOPE004 NOPE004
    }");

            Check.MembersWithAwaitable(@"
    Awaitable<Maybe<int>> FindAwaitable() => throw null;
    Awaitable<int> AddAsync(int x, int bonus) => throw null;
    Awaitable<Maybe<int>> LookAsync(int x, int bonus) => throw null;
    Awaitable<Result<int, string>> LoadAsync(int bonus) => throw null;
    Awaitable TrackAsync(object value, int bonus) => throw null;

    async Awaitable M(int bonus)
    {
        Use(await Save().OrElse(() => LoadAsync(bonus))); // expect NOPE004
        Use(await Save().TapError(e => TrackAsync(e, bonus))); // expect NOPE004
        Use(await Save().Check(x => LoadAsync(x + bonus))); // expect NOPE004
        Log(await Find().Map(x => AddAsync(x, bonus))); // expect NOPE004
        Log(await Find().Bind(x => LookAsync(x, bonus))); // expect NOPE004
        Log(await Find().Tap(x => TrackAsync(x, bonus))); // expect NOPE004
        Log(await Find().Match(x => AddAsync(x, bonus), () => AddAsync(0, bonus))); // expect NOPE004 NOPE004
        Use(await SaveAwaitable().OrElse(() => LoadAsync(bonus))); // expect NOPE004
        Use(await SaveAwaitable().TapError(e => TrackAsync(e, bonus))); // expect NOPE004
        Use(await SaveAwaitable().Check(x => LoadAsync(x + bonus))); // expect NOPE004
        Log(await FindAwaitable().Map(x => AddAsync(x, bonus))); // expect NOPE004
        Log(await FindAwaitable().Bind(x => LookAsync(x, bonus))); // expect NOPE004
        Log(await FindAwaitable().Tap(x => TrackAsync(x, bonus))); // expect NOPE004
        Log(await FindAwaitable().Match(x => AddAsync(x, bonus), () => AddAsync(0, bonus))); // expect NOPE004 NOPE004
    }");
        }

        [Test]
        public void CapturingLambda_AwaitableShapes_AreReported()
        {
            Check.MembersWithAwaitable(@"
    async Awaitable Awaitables(int bonus)
    {
        Use(await SaveAwaitable().Map(x => x + bonus)); // expect NOPE004
        Use(await SaveAwaitable().Bind(x => Result<int, string>.Success(x + bonus))); // expect NOPE004
        Use(await SaveAwaitable().Tap(x => Log(x))); // expect NOPE004
        Use(await SaveAwaitable().Ensure(x => x > bonus, ""small"")); // expect NOPE004
        Log(await SaveAwaitable().Match(x => x + bonus, e => bonus)); // expect NOPE004 NOPE004
    }");
        }

        [Test]
        public void CapturingLambda_OtherFormsOfLambda_AreReported()
        {
            Check.Members(@"
    int Shapes(int bonus)
    {
        Use(Save().Map(delegate (int x) { return x + bonus; })); // expect NOPE004
        Action later = () => Use(Save().Map(x => x + bonus)); // expect NOPE004
        Use(Save().Map(x => Find().Map(y => y + bonus).HasValue ? x : 0)); // expect NOPE004 NOPE004
        int Inner(int penalty) => Save().Map(x => x + penalty).IsSuccess ? 1 : 0; // expect NOPE004
        Func<int, Result<int, string>> outer = penalty => Save().Map(x => x + penalty); // expect NOPE004
        Log(System.Linq.Expressions.Expression.Constant(Save().Map(x => x + bonus))); // expect NOPE004
        return Inner(1);
    }");
        }

        [Test]
        public void CapturingLambda_VariablesThatAStateCanCarry_AreReported()
        {
            Check.Members(@"
    public readonly struct Point
    {
        public readonly int X;
    }

    public enum Mode { A, B }

    void Types(Point point, int? maybe, Mode mode, string name, Game game)
    {
        Use(Save().Map(x => x + point.X)); // expect NOPE004
        Use(Save().Map(x => x + (maybe ?? 0))); // expect NOPE004
        Use(Save().Map(x => mode == Mode.A ? x : 0)); // expect NOPE004
        Use(Save().Map(x => x + name.Length)); // expect NOPE004
        Use(Save().Map(x => x + game.Count())); // expect NOPE004
    }

    void WrittenThroughIt(int[] totals, Game game)
    {
        Use(Save().Tap(x => totals[0] += x)); // expect NOPE004
        Use(Save().Tap(x => game.level = x)); // expect NOPE004
    }

    int level;");
        }

        /// <summary>
        /// Reads of a captured variable elsewhere in the method are not writes, and a parameter of an outer lambda in
        /// a field initializer is a capture as well.
        /// </summary>
        [Test]
        public void CapturingLambda_VariableReadElsewhereOrFromAnOuterLambda_IsReported()
        {
            Check.Members(@"
    readonly Func<int, Result<int, string>> Add = bonus => Result<int, string>.Success(1).Map(x => x + bonus); // expect NOPE004

    void M(int bonus)
    {
        int other;
        other = bonus;
        var copy = bonus;
        int left = 1, right = 2;
        (bonus > 0 ? ref left : ref right) = 3;
        Log(other + copy + left + right);
        Use(Save().Map(x => x + bonus)); // expect NOPE004
    }");
        }

        [Test]
        public void CapturingLambda_Message_NamesTheCapturesTheMethodAndTheState()
        {
            var messages = Messages(@"
    int level;

    void M(int bonus, int penalty)
    {
        Use(Save().Map(x => x + bonus));
        Use(Save().Map(x => x + bonus - penalty));
        Use(Save().Tap(x => Log(x + level + bonus)));
        Use(Save().Ensure(x => x > penalty + bonus + level, ""small""));
    }");

            CollectionAssert.AreEqual(
                new[]
                {
                    "The lambda captures 'bonus', so each call allocates a closure and a delegate. 'Map' has an overload that passes a state to the lambda: pass 'bonus' as the state, and the lambda captures nothing.",
                    "The lambda captures 'bonus' and 'penalty', so each call allocates a closure and a delegate. 'Map' has an overload that passes a state to the lambda: pass '(bonus, penalty)' as the state, and the lambda captures nothing.",
                    "The lambda captures 'this' and 'bonus', so each call allocates a closure and a delegate. 'Tap' has an overload that passes a state to the lambda: pass '(this, bonus)' as the state, and the lambda captures nothing.",
                    "The lambda captures 'penalty', 'bonus' and 'this', so each call allocates a closure and a delegate. 'Ensure' has an overload that passes a state to the lambda: pass '(penalty, bonus, this)' as the state, and the lambda captures nothing.",
                },
                messages);
        }

        [Test]
        public void CapturingLambda_Location_IsTheLambdaUpToItsArrow()
        {
            var outcome = Check.Members(@"
    void M(int bonus)
    {
        Use(Save().Map(x => x + bonus)); // expect NOPE004
        Use(Save().Map((int x) => x + bonus)); // expect NOPE004
        Log(Save().Map(async x => { await WorkUniTask(); return x + bonus; })); // expect NOPE004
        Use(Save().Map(delegate (int x) { return x + bonus; })); // expect NOPE004
        Use(Save().OrElse(delegate { return Result<int, string>.Success(bonus); })); // expect NOPE004
    }");

            CollectionAssert.AreEqual(
                new[] { "x =>", "(int x) =>", "async x =>", "delegate (int x)", "delegate" },
                outcome.Findings.Select(finding => finding.Text).ToArray());
        }

        private static string[] Messages(string members)
        {
            return AnalyzerCase.Of(World.With(members)).Run().Findings.Where(finding => finding.Id == "NOPE004").Select(finding => finding.Message).ToArray();
        }
    }
}
