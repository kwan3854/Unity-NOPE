using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE002, the patterns that are deliberately not reported: cancellation passes, somebody decided
    /// what happens to it, or nothing in the try block can be cancelled by an await.
    /// </summary>
    [TestFixture]
    public class SwallowedCancellationNotReportedTests
    {
        [Test]
        public void SwallowedCancellation_FilterThatExcludesCancellation_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) when (!(e is OperationCanceledException)) { Log(e); }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is not OperationCanceledException) { Log(e); }
    }

    async UniTask C()
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (!e.IsOperationCanceledException()) { Log(e); }
    }");
        }

        [Test]
        public void SwallowedCancellation_AnyFilter_IsNotReported()
        {
            Check.Members(@"
    bool ShouldHandle(Exception e) => true;

    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) when (ShouldHandle(e)) { }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch when (Count() > 0) { }
    }");
        }

        [Test]
        public void SwallowedCancellation_EarlierClauseForCancellation_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) { }
        catch { }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (InvalidOperationException) { }
        catch (System.OperationCanceledException e) { Log(e); }
        catch (Exception) { }
    }");
        }

        [Test]
        public void SwallowedCancellation_EarlierFilterThatLooksAtCancellation_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException) { throw; }
        catch (Exception) { }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch when (token.IsCancellationRequested) { }
        catch { }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is LevelCanceledException) { }
        catch { }
    }");
        }

        [Test]
        public void SwallowedCancellation_CatchThatThrows_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception) { throw; }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) { throw new WrappedException(e); }
    }

    async Task C(bool condition)
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            Log(e);
            if (condition) throw;
        }
    }

    async Task<int> D()
    {
        try { return await CountTask(); }
        catch (Exception e)
        {
            return e is InvalidOperationException ? 0 : throw new WrappedException(e);
        }
    }

    async Task E()
    {
        try { await WorkTask(); }
        catch { throw; }
    }");
        }

        [Test]
        public void SwallowedCancellation_CatchThatLooksAtCancellation_IsNotReported()
        {
            Check.Members(@"
    async Task<Result<int, string>> A()
    {
        try { return await CountTask(); }
        catch (Exception e)
        {
            if (e is OperationCanceledException) return ""canceled"";
            return e.Message;
        }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            if (token.IsCancellationRequested) return;
            Log(e);
        }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception)
        {
            token.ThrowIfCancellationRequested();
        }
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (Exception)
        {
            if (tokenSource.IsCancellationRequested) return;
        }
    }

    async UniTask E()
    {
        try { await WorkUniTask(); }
        catch (Exception e)
        {
            if (e.IsOperationCanceledException()) return;
            Log(e);
        }
    }

    async Task F()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            switch (e)
            {
                case TaskCanceledException _: return;
                default: Log(e); break;
            }
        }
    }

    async Task G()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            Log(e is LevelCanceledException);
        }
    }");
        }

        [Test]
        public void SwallowedCancellation_NarrowerCatch_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (InvalidOperationException) { }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) { }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (SystemException) { }
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (WrappedException e) { Log(e); }
    }");
        }

        [Test]
        public void SwallowedCancellation_TypeNamedExceptionElsewhere_IsNotReported()
        {
            Check.Source(World.Usings.Replace("using System; ", "") + @"
namespace Mine
{
    public class Exception : System.Exception { }

    public class Service
    {
        async Task M()
        {
            try { await Task.Yield(); }
            catch (Exception) { }
        }
    }
}
");
        }

        [Test]
        public void SwallowedCancellation_TryBlockWithoutAnAwait_IsNotReported()
        {
            Check.Members(@"
    void A()
    {
        try { Work(); }
        catch (Exception) { }
    }

    async Task B()
    {
        await WorkTask();
        try { Work(); }
        catch (Exception) { }
        await WorkTask();
    }

    void C()
    {
        try { WorkTask().Wait(); }
        catch (Exception) { }
    }

    Task D()
    {
        try { return WorkTask(); }
        catch (Exception) { return Task.CompletedTask; }
    }");
        }

        [Test]
        public void SwallowedCancellation_AwaitOnlyInCatchOrFinally_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { Work(); }
        catch (Exception) { await WorkTask(); }
    }

    async Task B()
    {
        try { Work(); }
        catch (Exception) { }
        finally { await WorkTask(); }
    }");
        }

        [Test]
        public void SwallowedCancellation_AwaitInsideALambdaOrLocalFunction_IsNotTheTryBlocksOwn()
        {
            Check.Members(@"
    void A()
    {
        try
        {
            Func<Task> later = async () => await WorkTask();
            Log(later);
        }
        catch (Exception) { }
    }

    async Task B()
    {
        await WorkTask();
        try
        {
            async Task Local() { await WorkTask(); }
            Log((Func<Task>)Local);
        }
        catch (Exception) { }
    }");
        }

        [Test]
        public void SwallowedCancellation_ForEachAndUsingWithoutAwait_AreNotAwaits()
        {
            Check.Members(@"
    void M()
    {
        try
        {
            foreach (var item in new[] { 1 }) Log(item);
            using (tokenSource) { Work(); }
            using var source = new CancellationTokenSource();
            var number = Count();
            Log(number);
        }
        catch (Exception) { }
    }");
        }

        [Test]
        public void SwallowedCancellation_PragmaAndSuppressMessage_Suppress()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
#pragma warning disable NOPE002
        catch (Exception) { }
#pragma warning restore NOPE002
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(""Reliability"", ""NOPE002"")]
    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception) { }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception) { } // expect NOPE002
    }");
        }

        [Test]
        public void SwallowedCancellation_GeneratedCode_IsNotAnalyzed()
        {
            const string members = @"
    async Task M()
    {
        try { await WorkTask(); }
        catch (Exception) { }
    }";

            AnalyzerCase.Empty().File("Game.Designer.cs", World.With(members)).Verify();
            AnalyzerCase.Empty().File("Game.cs", "// <auto-generated/>\n" + World.With(members)).Verify();
        }
    }
}
