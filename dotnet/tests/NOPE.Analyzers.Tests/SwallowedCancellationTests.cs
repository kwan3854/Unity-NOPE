using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE002, the cases that are reported: a catch of everything after a try block that awaits, with
    /// nothing that lets cancellation pass. The diagnostic is on the <c>catch</c> keyword.
    /// </summary>
    [TestFixture]
    public class SwallowedCancellationTests
    {
        [Test]
        public void SwallowedCancellation_CatchException_IsReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception) { } // expect NOPE002
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) { Log(e); } // expect NOPE002
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (System.Exception e) { Log(e.Message); } // expect NOPE002
    }");
        }

        [Test]
        public void SwallowedCancellation_CatchWithoutAType_IsReported()
        {
            Check.Members(@"
    async Task M()
    {
        try { await WorkTask(); }
        catch { } // expect NOPE002
    }");
        }

        [Test]
        public void SwallowedCancellation_ExceptionThroughAnAlias_IsReported()
        {
            Check.Source("using Failure = System.Exception;\n" + World.Usings + World.Declarations + @"
public class Level
{
    async Task M(Game game)
    {
        try { await game.WorkTask(); }
        catch (Failure) { } // expect NOPE002
    }
}");
        }

        [Test]
        public void SwallowedCancellation_ConvertedToAFailure_IsReported()
        {
            Check.Members(@"
    async UniTask<Result<int, string>> M()
    {
        try
        {
            var count = await CountUniTask();
            return count;
        }
        catch (Exception e) // expect NOPE002
        {
            return e.Message;
        }
    }");
        }

        [Test]
        public void SwallowedCancellation_EveryTaskType_IsReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkValueTask(); }
        catch (Exception) { } // expect NOPE002
    }

    async UniTask B()
    {
        try { await WorkUniTask(); }
        catch (Exception) { } // expect NOPE002
    }

    async Awaitable C()
    {
        try { await WorkAwaitable(); }
        catch (Exception) { } // expect NOPE002
    }

    async UniTaskVoid D()
    {
        try { await UniTask.Yield(); }
        catch (Exception) { } // expect NOPE002
    }

    async void E()
    {
        try { await Task.Yield(); }
        catch (Exception) { } // expect NOPE002
    }");
        }

        [Test]
        public void SwallowedCancellation_AwaitForEachAndAwaitUsing_AreAwaits()
        {
            Check.Members(@"
    async Task A()
    {
        try
        {
            await foreach (var item in Stream()) Log(item);
        }
        catch (Exception) { } // expect NOPE002
    }

    async Task B()
    {
        try
        {
            await using (Open()) { Work(); }
        }
        catch (Exception) { } // expect NOPE002
    }

    async Task C()
    {
        try
        {
            await using var opened = Open();
            Work();
        }
        catch (Exception) { } // expect NOPE002
    }");
        }

        [Test]
        public void SwallowedCancellation_AwaitDeepInTheTryBlock_IsAnAwait()
        {
            Check.Members(@"
    async Task M(bool condition)
    {
        try
        {
            if (condition)
            {
                foreach (var item in new[] { 1 })
                {
                    Log(await CountTask() + item);
                }
            }
        }
        catch (Exception) { } // expect NOPE002
    }");
        }

        [Test]
        public void SwallowedCancellation_AsyncLambdaAndLocalFunction_AreReported()
        {
            Check.Members(@"
    void M()
    {
        Func<Task> a = async () =>
        {
            try { await WorkTask(); }
            catch (Exception) { } // expect NOPE002
        };

        async Task Local()
        {
            try { await WorkTask(); }
            catch (Exception) { } // expect NOPE002
        }

        Log(a); Log((Func<Task>)Local);
    }");
        }

        [Test]
        public void SwallowedCancellation_EarlierClauseForAnotherException_DoesNotHelp()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (InvalidOperationException) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (TaskCanceledException) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (InvalidOperationException e) when (e.Message.Length > 0) { }
        catch { } // expect NOPE002
    }");
        }

        [Test]
        public void SwallowedCancellation_LaterClauseThatLooksAtCancellation_DoesNotHelp()
        {
            // The first clause has already taken the exception: the filter below it never sees a cancellation.
            Check.Members(@"
    async Task A(CancellationToken token)
    {
        try { await WorkTask(); }
        catch (Exception) { } // expect NOPE002
        catch when (token.IsCancellationRequested) { throw; }
    }");
        }

        [Test]
        public void SwallowedCancellation_MembersOfTheSameNameOnOtherTypes_AreNotALookAtCancellation()
        {
            Check.Source(World.Usings + @"
namespace Mine
{
    public class Job
    {
        public bool IsCancellationRequested => false;
        public void ThrowIfCancellationRequested() { }
    }

    public static class Extensions
    {
        public static bool IsOperationCanceledException(this Exception e) => false;
    }

    public class Service
    {
        Task Work() => Task.CompletedTask;

        async Task A(Job job)
        {
            try { await Work(); }
            catch (Exception) // expect NOPE002
            {
                if (job.IsCancellationRequested) return;
            }
        }

        async Task B(Job job)
        {
            try { await Work(); }
            catch (Exception) // expect NOPE002
            {
                job.ThrowIfCancellationRequested();
            }
        }

        async Task C()
        {
            try { await Work(); }
            catch (Exception e) // expect NOPE002
            {
                if (e.IsOperationCanceledException()) return;
            }
        }
    }
}
");
        }

        [Test]
        public void SwallowedCancellation_CatchBlockThatOnlyLogs_IsReported()
        {
            Check.Members(@"
    async Task M()
    {
        try { await WorkTask(); }
        catch (Exception e) // expect NOPE002
        {
            Log(e);
            Log(token);
            Func<Exception> later = () => throw new InvalidOperationException();
            void Rethrow() { throw e; }
            Func<bool> cancelled = () => token.IsCancellationRequested;
            Log(later); Log((Action)Rethrow); Log(cancelled);
        }
    }");
        }

        [Test]
        public void SwallowedCancellation_NestedTry_EachCatchIsJudgedForItsOwnTryBlock()
        {
            Check.Members(@"
    async Task M()
    {
        try
        {
            try { await WorkTask(); }
            catch (Exception) { } // expect NOPE002
        }
        catch (Exception) { } // expect NOPE002
    }");
        }

        [Test]
        public void SwallowedCancellation_TryInsideACatchOrFinally_IsJudgedOnItsOwn()
        {
            Check.Members(@"
    async Task M()
    {
        try { Work(); }
        catch (Exception)
        {
            try { await WorkTask(); }
            catch (Exception) { } // expect NOPE002
        }
        finally
        {
            try { await WorkTask(); }
            catch { } // expect NOPE002
        }
    }");
        }

        [Test]
        public void SwallowedCancellation_TopLevelStatements_AreReported()
        {
            AnalyzerCase.Of(World.Usings + @"
try { await new Game().WorkTask(); }
catch (Exception) { } // expect NOPE002
" + World.Declarations).Options(options => options.WithOutputKind(Microsoft.CodeAnalysis.OutputKind.ConsoleApplication)).Verify();
        }
    }
}
