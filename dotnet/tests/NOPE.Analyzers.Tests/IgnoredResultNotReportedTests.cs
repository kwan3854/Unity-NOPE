using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE001, the patterns that are deliberately not reported (#146, "False positives"): the value is
    /// used, or dropped on purpose, or it is not a NOPE Result.
    /// </summary>
    [TestFixture]
    public class IgnoredResultNotReportedTests
    {
        [Test]
        public void IgnoredResult_Discard_IsNotReported()
        {
            Check.Members(@"
    async Task M()
    {
        _ = Save();
        _ = SaveTask();
        _ = await SaveTask();
        _ = await SaveUniTask();
        _ = other?.Save();
    }");
        }

        [Test]
        public void IgnoredResult_Returned_IsNotReported()
        {
            Check.Members(@"
    Result<int, string> A() { return Save(); }
    Result<int, string> B() => Save();
    Task<Result<int, string>> C() => SaveTask();
    async Task<Result<int, string>> D() => await SaveTask();
    async UniTask<Result<int, string>> E() { return await SaveUniTask(); }
    Result<int, string> Stored => Save();
    IEnumerable<Result<int, string>> F() { yield return Save(); }");
        }

        [Test]
        public void IgnoredResult_PassedAsAnArgument_IsNotReported()
        {
            Check.Members(@"
    async Task M()
    {
        Use(Save());
        Use(await SaveTask());
        Log(Save());
        Log(SaveTask());
        var list = new List<Result<int, string>> { Save() };
        list.Add(Save());
    }");
        }

        [Test]
        public void IgnoredResult_ChainThatEndsInMatch_IsNotReported()
        {
            Check.Members(@"
    async UniTask M()
    {
        Save().Match(value => value, error => 0);
        Save().Map(x => x + 1).Match(value => value, error => 0);
        await SaveUniTask().Match(value => value, error => 0);
        Log(Save().Match(value => ""ok"", error => error));
    }");
        }

        [Test]
        public void IgnoredResult_AssignedOrInspected_IsNotReported()
        {
            Check.Members(@"
    Result<int, string> field;
    void M()
    {
        var local = Save();
        Result<int, string> typed = Save();
        field = Save();
        field = local;
        if (Save().IsSuccess) Work();
        if (Save().TryGetValue(out var value)) Log(value);
        Save().TryGetValue(out var ignored);
        var number = Save().IsFailure ? 0 : 1;
        Log(typed.IsSuccess ? number : 0);
    }");
        }

        [Test]
        public void IgnoredResult_LambdaThatReturnsTheResult_IsNotReported()
        {
            Check.Members(@"
    void M()
    {
        Func<Result<int, string>> a = () => Save();
        Func<Task<Result<int, string>>> b = () => SaveTask();
        Func<Task<Result<int, string>>> c = async () => await SaveTask();
        Func<int, Result<int, string>> d = x => { return Save(); };
        Log(a); Log(b); Log(c); Log(d);
    }");
        }

        [Test]
        public void IgnoredResult_ValuesThatAreNotAResult_AreNotReported()
        {
            Check.Members(@"
    async Task M()
    {
        Find();
        Count();
        CountTask();
        await CountTask();
        await CountUniTask();
        await CountAwaitable();
        await WorkTask();
        await WorkValueTask();
        await WorkUniTask();
        await WorkAwaitable();
        Work();
        Find().Map(x => x + 1);
    }");
        }

        /// <summary>
        /// The parity operators of #91 when the Result is used, dropped on purpose, or read by GetValueOrDefault,
        /// which returns the value instead of a Result.
        /// </summary>
        [Test]
        public void IgnoredResult_ParityOperatorsOfIssue91_UsedOrEndedByGetValueOrDefault_AreNotReported()
        {
            Check.Members(@"
    async UniTask M()
    {
        _ = Save().TapError(e => Log(e)); // expect NOPE004
        Use(Save().Check(x => SaveStatic()));
        _ = await SaveUniTask().EnsureWith(x => x > 0, x => ""negative "" + x);
        Save().GetValueOrDefault();
        Save().TapError(e => Log(e)).GetValueOrDefault(-1); // expect NOPE004
        var value = Save().GetValueOrDefault();
        Log(value);
    }");
        }

        [Test]
        public void IgnoredResult_ForgetOfAUniTask_IsNotReported()
        {
            Check.Members(@"
    void M()
    {
        SaveUniTask().Forget();
        WorkUniTask().Forget();
    }");
        }

        [Test]
        public void IgnoredResult_ResultInsideAnotherValue_IsNotLookedFor()
        {
            Check.Members(@"
    (Result<int, string>, Result<int, string>) Pair() => throw null;
    Result<int, string>[] Many() => throw null;
    Task<Result<int, string>[]> ManyTask() => throw null;
    Maybe<Result<int, string>> Perhaps() => throw null;
    async Task M()
    {
        Pair();
        Many();
        await ManyTask();
        Perhaps();
        await Task.WhenAll(SaveTask(), SaveTask());
        await UniTask.WhenAll(SaveUniTask(), SaveUniTask());
        await SaveUniTask().SuppressCancellationThrow();
    }");
        }

        /// <summary>
        /// Known gaps: once a task of a Result is seen as a task without a value, nothing in the statement
        /// that drops it says that a Result was there. README "Analyzers" lists them.
        /// </summary>
        [Test]
        public void IgnoredResult_TaskSeenAsATaskWithoutAValue_IsNotLookedFor()
        {
            Check.Members(@"
    Task Upcast() => SaveTask();
    async Task M()
    {
        Task task = SaveTask();
        await task;
        await Upcast();
        Func<Task> later = () => SaveTask();
        await later();
        await (Task)SaveTask();
        await SaveUniTask().AsUniTask();
        UniTask plain = SaveUniTask();
        await plain;
    }");
        }

        [Test]
        public void IgnoredResult_AwaiterOfATask_IsNotLookedFor()
        {
            Check.Members(@"
    void M()
    {
        SaveTask().GetAwaiter();
        SaveTask().ConfigureAwait(false).GetAwaiter();
    }");
        }

        /// <summary>
        /// An expression tree is data: nothing runs where it is written, and the fix the message suggests
        /// ('_ =') does not compile in one (CS0832). Mocking libraries take such lambdas.
        /// </summary>
        [Test]
        public void IgnoredResult_InsideAnExpressionTree_IsNotReported()
        {
            Check.Members(@"
    void Verify(System.Linq.Expressions.Expression<Action<IStore>> call) { }
    void M()
    {
        System.Linq.Expressions.Expression<Action> a = () => Save();
        System.Linq.Expressions.Expression<Action<IStore>> b = s => s.Save();
        System.Linq.Expressions.Expression<Action<IStore>> c = s => s.SaveTask();
        Verify(s => s.Save());
        Verify(s => s.Save().Map(x => x + 1));
        var d = (System.Linq.Expressions.Expression<Action>)(() => Save());
        System.Linq.Expressions.Expression<Func<Action>> e = () => () => Save();
        Log(a); Log(b); Log(c); Log(d); Log(e);
    }");
        }

        /// <summary>
        /// Since C# 10 a lambda also converts to the base types of <c>Expression&lt;TDelegate&gt;</c>. The
        /// compiler under test decides whether there is such a conversion: C# 9 (Roslyn 3.8) has none.
        /// The lambdas say <c>void</c>: without it they would return the result, and there would be
        /// nothing for the rule to skip (review of PR #154). The third one is the same lambda as a
        /// delegate, where the result is dropped in running code.
        /// </summary>
        [Test]
        public void IgnoredResult_InsideAnExpressionTreeOfABaseType_IsNotReported()
        {
            const string members = @"
    void M()
    {
        System.Linq.Expressions.LambdaExpression a = void () => Save();
        System.Linq.Expressions.Expression b = void () => Save();
        System.Delegate c = void () => Save(); // expect NOPE001
        Log(a); Log(b); Log(c);
    }";
            var newest = Microsoft.CodeAnalysis.CSharp.LanguageVersionFacts.MapSpecifiedToEffectiveVersion(Microsoft.CodeAnalysis.CSharp.LanguageVersion.Latest);
            var hasTheConversion = (int)newest >= 1000;

            var probe = AnalyzerCase.Of(World.With(members)).Language(newest);

            if (hasTheConversion) probe.Verify();
            else probe.NotCompiling().Run();
        }

        /// <summary>
        /// A lambda handed to NUnit as a test delegate is run for what it throws, not for what it returns:
        /// <c>Assert.Throws(() => result.Value)</c>, <c>Assert.DoesNotThrow(() => Save())</c>.
        /// </summary>
        [Test]
        public void IgnoredResult_LambdaForAnNUnitTestDelegate_IsNotReported()
        {
            AnalyzerCase.Of(World.With(@"
    void M()
    {
        NUnit.Framework.Assert.Throws<InvalidOperationException>(() => Save());
        NUnit.Framework.Assert.Throws(typeof(InvalidOperationException), () => { Save(); });
        NUnit.Framework.Assert.DoesNotThrow(() => Save());
        NUnit.Framework.Assert.That(() => Save(), NUnit.Framework.Throws.Nothing);
        NUnit.Framework.Assert.That(() => { Save(); }, NUnit.Framework.Throws.Nothing);
        NUnit.Framework.Assert.ThrowsAsync<InvalidOperationException>(async () => await SaveTask());
        NUnit.Framework.Assert.DoesNotThrowAsync(async () => { await SaveTask(); });
        NUnit.Framework.TestDelegate named = () => Save();
        NUnit.Framework.AsyncTestDelegate namedAsync = async () => await SaveUniTask();
        NUnit.Framework.Constraints.ActualValueDelegate<int> value = () => { Save(); return 1; };
        var cast = (NUnit.Framework.TestDelegate)(() => Save());
        NUnit.Framework.TestDelegate old = delegate { Save(); };
        Log(named); Log(namedAsync); Log(value); Log(cast); Log(old);
    }")).Referencing(References.All.Add(References.NUnit)).Verify();
        }

        /// <summary>NUnit is found by the names of its delegate types, so the Unity Test Framework's own build of NUnit counts too.</summary>
        [Test]
        public void IgnoredResult_TestDelegateOfAnotherNUnitBuild_IsNotReported()
        {
            Check.Source(World.With(@"
    void Run(NUnit.Framework.TestDelegate code) { }
    void RunAsync(NUnit.Framework.AsyncTestDelegate code) { }
    void Value<T>(NUnit.Framework.Constraints.ActualValueDelegate<T> code) { }
    void M()
    {
        Run(() => Save());
        RunAsync(async () => await SaveTask());
        Value(() => { Save(); return 1; });
    }") + @"
namespace NUnit.Framework
{
    public delegate void TestDelegate();
    public delegate System.Threading.Tasks.Task AsyncTestDelegate();
}

namespace NUnit.Framework.Constraints
{
    public delegate TActual ActualValueDelegate<TActual>();
}
");
        }

        [Test]
        public void IgnoredResult_ObjectCreation_IsNotLookedFor()
        {
            Check.Members(@"
    void M()
    {
        new Result<int, string>(); // expect NOPE007
        new Game();
    }");
        }

        /// <summary>
        /// A call through a function pointer that keeps its value, or whose pointer returns no result, is not
        /// reported; one that drops a result is (IgnoredResult_CallThroughAFunctionPointer_IsReported, #165).
        /// </summary>
        [Test]
        public void IgnoredResult_CallThroughAFunctionPointerThatKeepsItsValue_IsNotReported()
        {
            AnalyzerCase.Of(World.With(@"
    unsafe Result<int, string> M(delegate*<Result<int, string>> save, delegate*<int, Task<Result<int, string>>> saveTask, delegate*<void> run)
    {
        var level = save();
        Log(level.IsSuccess);
        _ = saveTask(1);
        run();
        return save();
    }")).Options(options => options.WithAllowUnsafe(true)).Verify();
        }

        [Test]
        public void IgnoredResult_TypeOfTheSameNameElsewhere_IsNotReported()
        {
            Check.Source(@"
using System.Threading.Tasks;

namespace Mine
{
    public readonly struct Result<T, E> { }

    public class Service
    {
        Result<int, string> Save() => default;
        Task<Result<int, string>> SaveTask() => throw null;
        Game.Result<int> SaveOther() => default;

        async Task M()
        {
            Save();
            await SaveTask();
            SaveOther();
        }
    }
}

namespace Game
{
    public readonly struct Result<T> { }
}
");
        }

        [Test]
        public void IgnoredResult_TaskTypeOfTheSameNameElsewhere_IsNotUnwrapped()
        {
            Check.Source(World.Usings + @"
namespace Mine
{
    public class Task<T> { }
    public struct UniTask<T> { }
    public class Awaitable<T> { }

    public class Service
    {
        Mine.Task<Result<int, string>> A() => null;
        Mine.UniTask<Result<int, string>> B() => default;
        Mine.Awaitable<Result<int, string>> C() => null;
        Outer.Task<Result<int, string>> D() => null;

        void M()
        {
            A();
            B();
            C();
            D();
        }
    }

    public class Outer
    {
        public class Task<T> { }
    }
}
");
        }

        [Test]
        public void IgnoredResult_TaskTypeInAShorterOrLongerNamespace_IsNotUnwrapped()
        {
            Check.Source(World.Usings + @"
public class Task<T> { }

namespace Tasks
{
    public class Task<T> { }
}

namespace Threading.Tasks
{
    public struct ValueTask<T> { }
}

namespace Vendor.Cysharp.Threading.Tasks
{
    public struct UniTask<T> { }
}

namespace Mine
{
    public class Service
    {
        global::Task<Result<int, string>> A() => null;
        global::Tasks.Task<Result<int, string>> B() => null;
        global::Threading.Tasks.ValueTask<Result<int, string>> C() => default;
        global::Vendor.Cysharp.Threading.Tasks.UniTask<Result<int, string>> D() => default;

        void M()
        {
            A();
            B();
            C();
            D();
        }
    }
}
");
        }

        [Test]
        public void IgnoredResult_PragmaAndSuppressMessage_Suppress()
        {
            Check.Members(@"
    void M()
    {
#pragma warning disable NOPE001
        Save();
#pragma warning restore NOPE001
        Save(); // expect NOPE001
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(""NOPE"", ""NOPE001"")]
    void N()
    {
        Save();
    }");
        }

        [Test]
        public void IgnoredResult_GeneratedCode_IsNotAnalyzed()
        {
            const string members = @"
    void M()
    {
        Save();
    }";

            AnalyzerCase.Empty().File("Game.g.cs", World.With(members)).Verify();
            AnalyzerCase.Empty().File("Game.cs", "// <auto-generated/>\n" + World.With(members)).Verify();
        }
    }
}
