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
    Result<int, string>? Nullable() => throw null;
    async Task M()
    {
        Pair();
        Many();
        await ManyTask();
        Perhaps();
        Nullable();
        await Task.WhenAll(SaveTask(), SaveTask());
        await UniTask.WhenAll(SaveUniTask(), SaveUniTask());
    }");
        }

        [Test]
        public void IgnoredResult_ConfiguredTaskThatIsNotAwaited_IsNotLookedFor()
        {
            Check.Members(@"
    void M()
    {
        SaveTask().ConfigureAwait(false);
        SaveTask().GetAwaiter();
    }");
        }

        [Test]
        public void IgnoredResult_ObjectCreation_IsNotLookedFor()
        {
            Check.Members(@"
    void M()
    {
        new Result<int, string>();
        new Game();
    }");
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

    [System.Diagnostics.CodeAnalysis.SuppressMessage(""Reliability"", ""NOPE001"")]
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
