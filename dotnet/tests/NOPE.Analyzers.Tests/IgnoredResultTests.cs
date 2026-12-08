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
        Save().Tap(x => Log(x)); // expect NOPE001
        Save().Bind(x => SaveStatic()); // expect NOPE001
        Save().Ensure(x => x > 0, ""negative""); // expect NOPE001
        Result<int, string>.Success(1); // expect NOPE001
        Result<int, string>.Failure(""no""); // expect NOPE001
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
    }
}
