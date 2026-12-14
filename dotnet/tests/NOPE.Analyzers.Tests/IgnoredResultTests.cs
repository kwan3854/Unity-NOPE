using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE001, the cases that are reported: a statement drops a Result, whatever returned it and
    /// whatever task type carried it. The members of <c>Game</c> are in Kit/World.cs.
    /// </summary>
    [TestFixture]
    public class IgnoredResultTests
    {
        [Test]
        public void IgnoredResult_MethodCall_IsReported()
        {
            Check.Members(@"
    void M()
    {
        Save(); // expect NOPE001
        this.Save(); // expect NOPE001
        other.Save(); // expect NOPE001
        SaveStatic(); // expect NOPE001
        Game.SaveStatic(); // expect NOPE001
        SaveUnit(); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_InterfaceCall_IsReported()
        {
            Check.Members(@"
    void M(IStore injected)
    {
        store.Save(); // expect NOPE001
        injected.Save(); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_DelegateCall_IsReported()
        {
            Check.Members(@"
    void M(Func<int, Result<int, string>> parse)
    {
        saveDelegate(); // expect NOPE001
        saveDelegate.Invoke(); // expect NOPE001
        parse(1); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_LocalFunctionCall_IsReported()
        {
            Check.Members(@"
    void M()
    {
        Result<int, string> Local() => 1;
        Local(); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_GenericMethodThatReturnsAResult_IsReported()
        {
            Check.Members(@"
    void M()
    {
        Make<Result<int, string>>(); // expect NOPE001
        Make<int>();
    }");
        }

        [Test]
        public void IgnoredResult_ConditionalCall_IsReported()
        {
            Check.Members(@"
    void M()
    {
        other?.Save(); // expect NOPE001
        other?.other?.Save(); // expect NOPE001
        store?.Save(); // expect NOPE001
        saveDelegate?.Invoke(); // expect NOPE001
        other?.Work();
    }");
        }

        [Test]
        public void IgnoredResult_ChainThatEndsInAResult_IsReported()
        {
            Check.Members(@"
    void M()
    {
        Save().Map(x => x + 1); // expect NOPE001
        Save().Tap(x => Log(x)); // expect NOPE001 NOPE004
        Save().Bind(x => SaveStatic()); // expect NOPE001
        Save().Ensure(x => x > 0, ""negative""); // expect NOPE001
        Result<int, string>.Success(1); // expect NOPE001
        Result<int, string>.Failure(""no""); // expect NOPE001
    }");
        }

        /// <summary>
        /// The parity operators of #91 return the Result they were given (or its failure), so a statement that drops
        /// it is reported like any other chain: synchronous, and awaited when the receiver or the callback is a UniTask.
        /// Pins today's behaviour; NOPE001 has no rule of its own for them.
        /// </summary>
        [Test]
        public void IgnoredResult_ParityOperatorsOfIssue91_AreReported()
        {
            Check.Members(@"
    async UniTask M()
    {
        Save().TapError(e => Log(e)); // expect NOPE001 NOPE004
        Save().Check(x => SaveStatic()); // expect NOPE001
        Save().EnsureWith(x => x > 0, x => ""negative "" + x); // expect NOPE001
        await Save().TapError(e => WorkUniTask()); // expect NOPE001 NOPE004
        await SaveUniTask().TapError(e => Log(e)); // expect NOPE001
        await SaveUniTask().Check(x => SaveStatic()); // expect NOPE001
        await SaveUniTask().EnsureWith(x => x > 0, x => ""negative "" + x); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_AwaitOfATask_IsReported()
        {
            Check.Members(@"
    async Task M()
    {
        await SaveTask(); // expect NOPE001
        await store.SaveTask(); // expect NOPE001
        await saveTaskDelegate(); // expect NOPE001
        await SaveTask().ConfigureAwait(false); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_AwaitOfAValueTask_IsReported()
        {
            Check.Members(@"
    async Task M()
    {
        await SaveValueTask(); // expect NOPE001
        await SaveValueTask().ConfigureAwait(false); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_AwaitOfAUniTask_IsReported()
        {
            Check.Members(@"
    async UniTask M()
    {
        await SaveUniTask(); // expect NOPE001
        await store.SaveUniTask(); // expect NOPE001
        await Save().Map(x => UniTask.FromResult(x + 1)); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_AwaitOfAnAwaitable_IsReported()
        {
            Check.Members(@"
    async Awaitable M()
    {
        await SaveAwaitable(); // expect NOPE001
    }");
        }

        /// <summary>What counts is the value the await produces, whatever is awaited: here a type of the project with its own awaiter.</summary>
        [Test]
        public void IgnoredResult_AwaitOfACustomAwaitable_IsReported()
        {
            Check.Source(World.With(@"
    Loading Load() => default;
    async Task M()
    {
        await Load(); // expect NOPE001
        await new Loading(); // expect NOPE001
        Load();
    }") + @"
public struct Loading
{
    public LoadingAwaiter GetAwaiter() => default;
}

public struct LoadingAwaiter : System.Runtime.CompilerServices.INotifyCompletion
{
    public bool IsCompleted => true;
    public Result<int, string> GetResult() => throw null;
    public void OnCompleted(Action continuation) { }
}
");
        }

        [Test]
        public void IgnoredResult_AwaitOfAVariable_IsReported()
        {
            Check.Members(@"
    async Task M()
    {
        var task = SaveTask();
        await task; // expect NOPE001
        var uniTask = SaveUniTask();
        await uniTask; // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_TaskThatIsNotAwaited_IsReported()
        {
            Check.Members(@"
    void M()
    {
        SaveTask(); // expect NOPE001
        SaveValueTask(); // expect NOPE001
        SaveUniTask(); // expect NOPE001
        SaveAwaitable(); // expect NOPE001
        store.SaveTask(); // expect NOPE001
        saveTaskDelegate(); // expect NOPE001
        SaveTask().ConfigureAwait(false); // expect NOPE001
        SaveValueTask().ConfigureAwait(true); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_NullableResult_IsReported()
        {
            Check.Members(@"
    Result<int, string>? Perhaps() => throw null;
    Task<Result<int, string>?> PerhapsTask() => throw null;
    async Task M()
    {
        Perhaps(); // expect NOPE001
        await PerhapsTask(); // expect NOPE001
    }");
        }

        /// <summary>
        /// The first task that finishes is a task of a Result, and the statement drops it unread. A caller
        /// that reads the tasks afterwards says so with '_ ='.
        /// </summary>
        [Test]
        public void IgnoredResult_WhenAnyOfResultTasks_IsReported()
        {
            Check.Members(@"
    async Task M()
    {
        await Task.WhenAny(SaveTask(), SaveTask()); // expect NOPE001
        _ = await Task.WhenAny(SaveTask(), SaveTask());
    }");
        }

        [Test]
        public void IgnoredResult_TaskOfATask_IsReported()
        {
            Check.Members(@"
    async Task M()
    {
        SaveTaskOfTask(); // expect NOPE001
        await SaveTaskOfTask(); // expect NOPE001
        await await SaveTaskOfTask(); // expect NOPE001
        SaveTaskOfTaskOfTask(); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_ExpressionBodiedVoidMember_IsReported()
        {
            Check.Members(@"
    void M() => Save(); // expect NOPE001
    async Task N() => await SaveTask(); // expect NOPE001
    async UniTaskVoid O() => await SaveUniTask(); // expect NOPE001
    int Stored
    {
        set => Save(); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_LambdaWithoutAReturnValue_IsReported()
        {
            Check.Members(@"
    void M()
    {
        Action a = () => Save(); // expect NOPE001
        Action<int> b = x => { Save(); }; // expect NOPE001
        Func<Task> c = async () => await SaveTask(); // expect NOPE001
        Func<UniTask> d = async () => { await SaveUniTask(); }; // expect NOPE001
        Action e = delegate { Save(); }; // expect NOPE001
    }");
        }

        /// <summary>The bug the rule exists for: a handler that starts a save and never looks at how it ended.</summary>
        [Test]
        public void IgnoredResult_LambdaForAnOrdinaryDelegate_IsReported()
        {
            Check.Members(@"
    public delegate void Listener();
    void AddListener(Listener listener) { }
    void Later(Action action) { }
    void M()
    {
        AddListener(() => Save()); // expect NOPE001
        AddListener(delegate { Save(); }); // expect NOPE001
        Later(() => Save()); // expect NOPE001
        Later(async () => await SaveTask()); // expect NOPE001
        var cast = (Action)(() => Save()); // expect NOPE001
        Log(cast);
    }");
        }

        /// <summary>NUnit's delegates are found by name and namespace: a project's own delegate of the same name is an ordinary one.</summary>
        [Test]
        public void IgnoredResult_DelegateNamedLikeNUnitsElsewhere_IsReported()
        {
            Check.Source(World.With(@"
    void Run(Mine.TestDelegate code) { }
    void RunAsync(Mine.AsyncTestDelegate code) { }
    void Value(Mine.ActualValueDelegate<int> code) { }
    void M()
    {
        Run(() => Save()); // expect NOPE001
        RunAsync(async () => await SaveTask()); // expect NOPE001
        Value(() => { Save(); return 1; }); // expect NOPE001
    }") + @"
namespace Mine
{
    public delegate void TestDelegate();
    public delegate System.Threading.Tasks.Task AsyncTestDelegate();
    public delegate T ActualValueDelegate<T>();
}
");
        }

        /// <summary>Only the test delegate itself is exempt: a handler written inside one is a handler like any other.</summary>
        [Test]
        public void IgnoredResult_OrdinaryLambdaInsideATestDelegate_IsReported()
        {
            AnalyzerCase.Of(World.With(@"
    void M()
    {
        NUnit.Framework.Assert.DoesNotThrow(() =>
        {
            Action handler = () => Save(); // expect NOPE001
            void Local() { Save(); } // expect NOPE001
            handler();
            Local();
            Save();
        });
    }")).Referencing(References.All.Add(References.NUnit)).Verify();
        }

        /// <summary>A delegate inside an expression tree is part of the tree; a tree inside a delegate does not exempt the delegate.</summary>
        [Test]
        public void IgnoredResult_StatementNextToAnExpressionTree_IsReported()
        {
            Check.Members(@"
    void M()
    {
        Action a = () =>
        {
            System.Linq.Expressions.Expression<Action> tree = () => Save();
            Log(tree);
            Save(); // expect NOPE001
        };
        Log(a);
    }");
        }

        [Test]
        public void IgnoredResult_InsideOtherStatements_IsReported()
        {
            Check.Members(@"
    void M(bool condition)
    {
        if (condition) Save(); // expect NOPE001
        else Save(); // expect NOPE001
        for (var i = 0; i < 2; i++) Save(); // expect NOPE001
        foreach (var item in new[] { 1 }) { Save(); } // expect NOPE001
        while (condition) Save(); // expect NOPE001
        try { Save(); } finally { Save(); } // expect NOPE001 NOPE001
        lock (this) Save(); // expect NOPE001
    }");
        }

        [Test]
        public void IgnoredResult_TopLevelStatement_IsReported()
        {
            AnalyzerCase.Of(World.Usings + @"
Game.SaveStatic(); // expect NOPE001
_ = Game.SaveStatic();
" + World.Declarations).Options(options => options.WithOutputKind(Microsoft.CodeAnalysis.OutputKind.ConsoleApplication)).Verify();
        }

        [Test]
        public void IgnoredResult_Constructor_Accessor_Operator_AreReported()
        {
            Check.Source(World.Usings + World.Declarations + @"
public class Level
{
    private readonly Game game = new Game();

    public Level()
    {
        game.Save(); // expect NOPE001
    }

    public int Score
    {
        get
        {
            game.Save(); // expect NOPE001
            return 0;
        }
    }

    public static Level operator +(Level left, Level right)
    {
        left.game.Save(); // expect NOPE001
        return left;
    }
}");
        }

        [Test]
        public void IgnoredResult_UserMethodNamedLikeADiscard_IsStillReported()
        {
            Check.Members(@"
    Result<int, string> Forget() => 1;
    Result<int, string> Match() => 1;
    void M()
    {
        Forget(); // expect NOPE001
        Match(); // expect NOPE001
    }");
        }

        /// <summary>
        /// A call through a function pointer drops the pointer's return value as a method call does.
        /// Roslyn 3.8 has no operation for that call, and later versions have one that an analyzer built
        /// against 3.8 cannot name (#165).
        /// </summary>
        [Test]
        public void IgnoredResult_CallThroughAFunctionPointer_IsReported()
        {
            AnalyzerCase.Of(World.With(@"
    unsafe void M(delegate*<Result<int, string>> save, delegate*<int, Task<Result<int, string>>> saveTask, delegate*<int> count)
    {
        save(); // expect NOPE001
        saveTask(1); // expect NOPE001
        count();
        _ = save();
        Use(save());
    }

    unsafe void N()
    {
        delegate*<Result<int, string>> pointer = &SaveStatic;
        pointer(); // expect NOPE001
    }")).Options(options => options.WithAllowUnsafe(true)).Verify();
        }
    }
}
