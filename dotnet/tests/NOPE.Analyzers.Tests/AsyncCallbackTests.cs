using System.Linq;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE006 (#306, finding A-8 of the audit on #84): an async lambda that a NOPE method takes as a
    /// synchronous callback. Where it is reported depends on the build, because the compiler picks NOPE's
    /// async overload where the build has one: every case runs in the four builds (<see cref="Flavors"/>), and
    /// each line says in which builds it is reported and compiles (<see cref="PerBuild"/>).
    /// </summary>
    [TestFixture]
    public class AsyncCallbackTests
    {
        private const string Rule = "NOPE006";

        private static readonly Flavor[] Builds = Flavors.All;

        [TestCaseSource(nameof(Builds))]
        public void AsyncCallback_VoidCallbackWithoutAnAsyncOverload_IsReported(Flavor flavor)
        {
            PerBuild.Verify(
                flavor,
                Rule,
                ("_ = Save().Tap(async x => await WorkTask());", "P", "PUA"),
                ("_ = Save().Tap(async () => await WorkTask());", "P", "PUA"),
                ("_ = Save().TapError(async e => await WorkTask());", "P", "PUA"),
                ("_ = Save().TapSafe(async x => await WorkTask(), ex => ex.Message);", "P", "PUA"),
                ("_ = Save().TapSafe(async () => await WorkTask(), ex => ex.Message);", "P", "PUA"),
                ("Find().Execute(async x => await WorkTask());", "P", "PUA"),
                ("Find().ExecuteNoValue(async () => await WorkTask());", "P", "PUA"),
                ("_ = Find().Tap(async x => await WorkTask());", "P", "PUA"),
                ("_ = Find().Finally(async m => await WorkTask());", "P", "PUA"),
                ("_ = Save().Tap(async delegate (int x) { await WorkTask(); });", "P", "PUA"),
                ("_ = Save().Tap(static async x => await Task.Yield());", "P", "PUA"),
                ("_ = Save().Tap(async x => await WorkUniTask());", "P", "PUA"),
                ("_ = Save().Tap(async x => await WorkAwaitable());", "P", "PUA"),
                ("_ = Save().Tap(async x => await WorkValueTask());", "P", "PUA"),
                ("_ = Save().Tap(async x => { await WorkTask(); throw new Exception(); });", "P", "PUA"),
                // Most state overloads have no async form yet: with a define, NOPE reserves it (#105, CS0619).
                ("_ = Save().Tap(1, async (x, s) => await WorkTask());", "P", "PUA"),
                ("_ = Find().Tap(1, async (x, s) => await WorkTask());", "P", "P"),
                ("_ = Save().TapError(1, async (e, s) => await WorkTask());", "P", "P"));
        }

        [TestCaseSource(nameof(Builds))]
        public void AsyncCallback_FuncWhoseTaskEndsUpInTheResult_IsReported(Flavor flavor)
        {
            PerBuild.Verify(
                flavor,
                Rule,
                ("_ = Save().Map(async x => { await WorkTask(); return x + 1; });", "P", "PUA"),
                ("_ = Save().Map(async x => await CountTask());", "P", "PUA"),
                ("_ = Save().Map(async x => await CountUniTask());", "P", "PUA"),
                ("_ = Save().Map(async x => await CountAwaitable());", "P", "PUA"),
                ("_ = Save().Map(async x => { await WorkTask(); return Find(); });", "P", "PUA"),
                ("_ = Save().MapError(async e => { await WorkTask(); return e.Length; });", "P", "PUA"),
                ("_ = Save().MapSafe(async x => await CountTask(), ex => ex.Message);", "P", "PUA"),
                ("_ = Find().Map(async x => await CountTask());", "P", "PUA"),
                ("_ = Find().Select(async x => await CountTask());", "P", "PUA"),
                ("_ = Find().SelectMany(x => Find(), async (x, y) => await CountTask());", "P", "PUA"),
                ("_ = Result.Of(async () => await CountTask(), ex => ex.Message);", "P", "PUA"),
                ("_ = Save().Map(1, async (x, s) => await CountTask());", "P", "PUA"),
                ("_ = Find().Map(1, async (x, s) => await CountTask());", "P", "P"),
                ("_ = Save().MapError(1, async (e, s) => await CountTask());", "P", "P"));
        }

        [TestCaseSource(nameof(Builds))]
        public void AsyncCallback_WhereNoAsyncOverloadCanTakeIt_IsReportedInEveryBuild(Flavor flavor)
        {
            PerBuild.Verify(
                flavor,
                Rule,
                // Type arguments that no async overload matches.
                ("_ = Save().Map<int, UniTaskVoid, string>(async x => { await WorkTask(); });", PerBuild.Everywhere, PerBuild.Everywhere),
                ("_ = Save().Map<int, Task<int>, string>(async x => await CountTask());", PerBuild.Everywhere, PerBuild.Everywhere),
                ("_ = Find().Map<int, Task<int>>(async x => await CountTask());", PerBuild.Everywhere, PerBuild.Everywhere),
                // A delegate of the synchronous type, made at the call.
                ("_ = Save().Tap(new Action<int>(async x => await WorkTask()));", PerBuild.Everywhere, PerBuild.Everywhere),
                ("_ = Save().TapError(new Action<string>(async e => await WorkTask()));", PerBuild.Everywhere, PerBuild.Everywhere),
                ("_ = Save().Tap((Action<int>)(async x => await WorkTask()));", PerBuild.Everywhere, PerBuild.Everywhere),
                ("_ = Find().Map((Func<int, Task<int>>)(async x => await CountTask()));", PerBuild.Everywhere, PerBuild.Everywhere),
                // On an async receiver: the task ends up in the Result that the UniTask or Awaitable completes with.
                ("_ = await SaveUniTask().Map<int, Task<int>, string>(async x => await CountTask());", "UB", "UB"),
                ("_ = await SaveAwaitable().Map<int, Task<int>, string>(async x => await CountTask());", "AB", "AB"));
        }

        [TestCaseSource(nameof(Builds))]
        public void AsyncCallback_InsideAnotherCallback_IsReported(Flavor flavor)
        {
            PerBuild.Verify(
                flavor,
                Rule,
                ("_ = Save().Map(x => Find().Tap(async y => await WorkTask()));", "P", "PUA"),
                ("_ = Save().Map(x => { Find().Execute(async y => await WorkTask()); return x; });", "P", "PUA"));
        }

        [TestCaseSource(nameof(Builds))]
        public void AsyncCallback_TakenByAnAsyncOverload_IsNotReported(Flavor flavor)
        {
            // With a define, the same lines as above bind to NOPE's async overloads; these bind there in the
            // builds that compile them (Check, Bind, Ensure and Where take no async lambda without a define).
            PerBuild.Verify(
                flavor,
                Rule,
                ("_ = Save().Check(async x => await SaveTask());", "", "UA"),
                ("_ = Save().Bind(async x => await SaveTask());", "", "UA"),
                ("_ = Save().Ensure(async x => (await CountTask()) > 0, \"e\");", "", "UA"),
                ("_ = Find().Where(async x => await CountTask() > 0);", "", "UA"),
                ("_ = Save().Tap((Func<int, UniTask>)(async x => await WorkTask()));", "", "UB"),
                ("_ = Save().Tap((Func<int, Awaitable>)(async x => await WorkTask()));", "", "AB"),
                ("_ = await SaveUniTask().Tap(async x => await WorkTask());", "", "UB"),
                ("_ = await SaveUniTask().Map(async x => await CountTask());", "", "UB"));
        }

        [TestCaseSource(nameof(Builds))]
        public void AsyncCallback_FuncThatReturnsItsTask_IsNotReported(Flavor flavor)
        {
            // Match and Finally return what the callback returns: the caller gets the task and can await it.
            PerBuild.Verify(
                flavor,
                Rule,
                ("await Save().Match(async x => await WorkTask(), async e => await WorkTask());", "", PerBuild.Everywhere),
                ("await Save().Match(async x => { await WorkTask(); return 1; }, async e => { await WorkTask(); return 0; });", "", "PUA"),
                ("await Find().Match(async x => await WorkTask(), async () => await WorkTask());", "", PerBuild.Everywhere),
                ("await Save().Finally(async r => await WorkTask());", "", PerBuild.Everywhere),
                ("await Save().Match(1, async (x, s) => await WorkTask(), async (e, s) => await WorkTask());", "", "PUA"));
        }

        [TestCaseSource(nameof(Builds))]
        public void AsyncCallback_NotALambdaThatNopeTakesAsACallback_IsNotReported(Flavor flavor)
        {
            PerBuild.Verify(
                flavor,
                Rule,
                // Synchronous lambdas, also one that returns a task (the rule is about async lambdas).
                ("_ = Save().Tap(x => Work());", "", PerBuild.Everywhere),
                ("_ = Save().Map(x => x + 1);", "", PerBuild.Everywhere),
                ("_ = Save().Map(x => CountTask());", "", PerBuild.Everywhere),
                // The delegate is made before the call: its type is the code's own choice.
                ("Action<int> a = async x => await WorkTask(); _ = Save().Tap(a);", "", PerBuild.Everywhere),
                ("Func<int, Task> f = async x => await WorkTask(); _ = Save().Map(f);", "", PerBuild.Everywhere),
                // A parameter that is not a delegate in NOPE's declaration: the Result or Maybe stores the delegate,
                // or passes it as state, whether its return type is a task or void (Action).
                ("_ = Result<Func<Task>, string>.Success(async () => await WorkTask());", "", PerBuild.Everywhere),
                ("_ = Maybe<Func<Task>>.From(async () => await WorkTask());", "", PerBuild.Everywhere),
                ("_ = Result<Action, string>.Success(async () => await WorkTask());", "", PerBuild.Everywhere),
                ("_ = Maybe<Action>.From(async () => await WorkTask());", "", PerBuild.Everywhere),
                ("_ = Result<int, Action>.Failure(async () => await WorkTask());", "", PerBuild.Everywhere),
                ("_ = Result<Action, string>.Failure(\"e\").GetValueOrDefault(async () => await WorkTask());", "", PerBuild.Everywhere),
                ("_ = Result.SuccessIf<Action, string>(true, async () => await WorkTask(), \"e\");", "", PerBuild.Everywhere),
                ("_ = Save().Tap<int, string, Action>(async () => await WorkTask(), (x, s) => s());", "", PerBuild.Everywhere),
                // A method outside NOPE.Runtime.
                ("new List<int>().ForEach(async x => await WorkTask());", "", PerBuild.Everywhere),
                ("Task.Run(async () => await WorkTask()).Wait();", "", PerBuild.Everywhere),
                // A method group.
                ("_ = Save().Tap(Work);", "", PerBuild.Everywhere),
                // A Func whose task ends up in a sequence, not in a Result or a Maybe: Choose returns IEnumerable<Task<int>>.
                ("_ = new[] { Find() }.Choose<int, Task<int>>(async x => await CountTask());", "", PerBuild.Everywhere));
        }

        [TestCaseSource(nameof(Builds))]
        public void AsyncCallback_AsyncMethodGroupAndLocalFunction_AreNotReported(Flavor flavor)
        {
            AnalyzerCase.Of(World.With(@"
    async void AsyncVoidMethod(int x)
    {
        await WorkTask();
    }

    async Task<int> AsyncTaskMethod(int x)
    {
        await WorkTask();
        return x;
    }

    void M()
    {
        async void LocalAsyncVoid(int x)
        {
            await WorkTask();
        }

        async Task<int> LocalAsyncTask(int x)
        {
            await WorkTask();
            return x;
        }

        _ = Save().Tap(AsyncVoidMethod);
        _ = Save().Map(AsyncTaskMethod);
        _ = Save().Tap(LocalAsyncVoid);
        _ = Save().Map(LocalAsyncTask);
    }
")).Built(flavor).Verify();
        }

        [TestCaseSource(nameof(Builds))]
        public void AsyncCallback_ATaskTypeNopeDoesNotKnow_IsNotReported(Flavor flavor)
        {
            // The rule names the task types it reports: those of .NET, UniTask and Unity. An async lambda can
            // also make a task-like type of the code's own, which the rule leaves alone (precision first).
            AnalyzerCase.Of(World.Usings + @"
[System.Runtime.CompilerServices.AsyncMethodBuilder(typeof(OwnTaskBuilder))]
public struct OwnTask
{
    public System.Runtime.CompilerServices.TaskAwaiter GetAwaiter() => throw null;
}

public struct OwnTaskBuilder
{
    public static OwnTaskBuilder Create() => throw null;
    public OwnTask Task => throw null;
    public void Start<TMachine>(ref TMachine machine) where TMachine : System.Runtime.CompilerServices.IAsyncStateMachine { }
    public void SetStateMachine(System.Runtime.CompilerServices.IAsyncStateMachine machine) { }
    public void SetResult() { }
    public void SetException(Exception exception) { }
    public void AwaitOnCompleted<TAwaiter, TMachine>(ref TAwaiter awaiter, ref TMachine machine)
        where TAwaiter : System.Runtime.CompilerServices.INotifyCompletion
        where TMachine : System.Runtime.CompilerServices.IAsyncStateMachine { }
    public void AwaitUnsafeOnCompleted<TAwaiter, TMachine>(ref TAwaiter awaiter, ref TMachine machine)
        where TAwaiter : System.Runtime.CompilerServices.ICriticalNotifyCompletion
        where TMachine : System.Runtime.CompilerServices.IAsyncStateMachine { }
}

public static class Uses
{
    public static async Task M(Result<int, string> result)
    {
        _ = result.Map<int, OwnTask, string>(async x => await Task.Delay(x));
        await Task.Yield();
    }
}
").Built(flavor).Verify();
        }

        [TestCaseSource(nameof(Builds))]
        public void AsyncCallback_AUsersOwnOperator_IsNotReported(Flavor flavor)
        {
            AnalyzerCase.Of(World.Usings + @"
public static class UserOperators
{
    public static Result<T, E> Each<T, E>(this Result<T, E> result, Action<T> action) => result;

    public static Result<TNew, E> Change<T, TNew, E>(this Result<T, E> result, Func<T, TNew> selector) => default(Result<TNew, E>); // expect NOPE007
}

public static class Uses
{
    public static async Task M(Result<int, string> result)
    {
        _ = result.Each(async x => await Task.Delay(x));
        _ = result.Change(async x => { await Task.Delay(x); return x; });
        await Task.Yield();
    }
}
").Built(flavor).Verify();
        }

        [Test]
        public void AsyncCallback_Message_SaysWhatTheCallbackBecomes()
        {
            var findings = PerBuild.Verify(
                Flavor.Plain,
                Rule,
                ("_ = Save().Tap(async x => await WorkTask());", "P", "P"),
                ("_ = Save().Map(async x => await CountTask());", "P", "P"),
                ("_ = Find().Map(async x => await CountUniTask());", "P", "P"),
                ("_ = Save().MapError(async e => await CountAwaitable());", "P", "P"),
                ("_ = Save().Map<int, UniTaskVoid, string>(async x => { await WorkTask(); });", "P", "P")).Findings;

            const string Advice = ". Use an async overload (NOPE_UNITASK or NOPE_AWAITABLE), or do the asynchronous work before or after the call.";
            CollectionAssert.AreEqual(
                new[]
                {
                    "'Tap' takes this async lambda as a synchronous callback: it runs as async void, so the chain goes on before it ends and an exception in it goes to the synchronization context" + Advice,
                    "'Map' takes this async lambda as a synchronous callback: its Task<int> ends up inside the returned Result<Task<int>, string>, and nothing awaits it" + Advice,
                    "'Map' takes this async lambda as a synchronous callback: its Task<int> ends up inside the returned Maybe<Task<int>>, and nothing awaits it" + Advice,
                    "'MapError' takes this async lambda as a synchronous callback: its Task<int> ends up inside the returned Result<int, Task<int>>, and nothing awaits it" + Advice,
                    "'Map' takes this async lambda as a synchronous callback: its UniTaskVoid ends up inside the returned Result<UniTaskVoid, string>, and nothing awaits it" + Advice,
                },
                findings.Select(finding => finding.Message).ToList());
        }

        [Test]
        public void AsyncCallback_Location_IsTheAsyncKeyword()
        {
            var findings = PerBuild.Verify(
                Flavor.Plain,
                Rule,
                ("_ = Save().Tap(async x => await WorkTask());", "P", "P"),
                ("_ = Save().Tap(static async x => await Task.Yield());", "P", "P"),
                ("_ = Save().Tap(async delegate (int x) { await WorkTask(); });", "P", "P")).Findings;

            CollectionAssert.AreEqual(new[] { "async", "async", "async" }, findings.Select(finding => finding.Text).ToList());
            CollectionAssert.AreEqual(new[] { 24, 31, 24 }, findings.Select(finding => finding.Column).ToList());
        }
    }
}
