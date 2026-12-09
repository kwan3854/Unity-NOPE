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

        /// <summary>An earlier clause that takes every OperationCanceledException: none reaches the catch of everything.</summary>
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
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (SystemException) { throw; }
        catch (Exception) { }
    }");
        }

        /// <summary>The one filter that takes every OperationCanceledException: a test of the caught exception for exactly that type.</summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterForEveryCancellation_IsNotReported()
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
        catch (Exception e) when ((e is System.OperationCanceledException)) { }
        catch { }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException canceled) { Log(canceled); }
        catch { }
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (SystemException e) when (e is OperationCanceledException) { }
        catch (Exception) { }
    }

    async Task E()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException || e is TimeoutException) { }
        catch (Exception) { }
    }

    async Task F()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is TimeoutException || (e is OperationCanceledException)) { }
        catch (Exception) { }
    }");
        }

        /// <summary>
        /// The usual way to tell the caller's own cancellation from a timeout or from another source's: a
        /// clause for OperationCanceledException itself whose filter consults a token (review of PR #154).
        /// It takes only some cancellations, and the author decided what the catch of everything gets.
        /// </summary>
        [Test]
        public void SwallowedCancellation_EarlierCancellationClauseWithATokenFilter_IsNotReported()
        {
            Check.Members(@"
    async Task A(CancellationToken ct)
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) { Log(e); }
    }

    async Task B(CancellationToken ct)
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.CancellationToken == ct) { throw; }
        catch (Exception e) { Log(e); }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { Log(""timeout""); }
        catch { }
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (System.OperationCanceledException) when (tokenSource.IsCancellationRequested) { }
        catch (Exception) { }
    }

    async Task E()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (Count() > 0 && tokenSource.Token.IsCancellationRequested) { throw; }
        catch (Exception e) { Log(e); }
    }

    async Task F()
    {
        try { await WorkTask(); }
        catch (InvalidOperationException) { }
        catch (OperationCanceledException e) when (e.CancellationToken.Equals(token)) { throw; }
        catch (Exception) { }
    }");
        }

        /// <summary>UniTask's own test of the caught exception takes every OperationCanceledException, as <c>e is OperationCanceledException</c> does.</summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterWithUniTasksTest_IsNotReported()
        {
            Check.Members(@"
    async UniTask A()
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (e.IsOperationCanceledException()) { throw; }
        catch (Exception e) { Log(e); }
    }

    async UniTask B()
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (Cysharp.Threading.Tasks.ExceptionExtensions.IsOperationCanceledException(e)) { }
        catch { }
    }

    async UniTask C()
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (e is TimeoutException || (e).IsOperationCanceledException()) { }
        catch (Exception) { }
    }

    async UniTask D()
    {
        try { await WorkUniTask(); }
        catch (SystemException e) when (e.IsOperationCanceledException()) { throw; }
        catch (Exception) { }
    }");
        }

        /// <summary>A parenthesized pattern is read through its parentheses.</summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterWithAParenthesizedPatternForEveryCancellation_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is (OperationCanceledException or TimeoutException)) { throw; }
        catch (Exception) { }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is TimeoutException or (OperationCanceledException { })) { throw; }
        catch { }
    }");
        }

        /// <summary>The same test written as a pattern: with braces, in parentheses, as one side of an <c>or</c>.</summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterWithAPatternForEveryCancellation_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException { }) { throw; }
        catch (Exception) { }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException or TimeoutException) { }
        catch (Exception) { }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is TimeoutException or (System.OperationCanceledException)) { }
        catch { }
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException { } canceled) { Log(canceled); }
        catch { }
    }

    async Task E()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is InvalidOperationException or TimeoutException or OperationCanceledException) { }
        catch (Exception) { }
    }");
        }

        /// <summary>A try statement without a catch clause catches nothing: a rethrow inside it leaves the catch block (review of PR #154).</summary>
        [Test]
        public void SwallowedCancellation_RethrowInsideATryFinallyOfTheCatchBlock_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            try { Log(e); throw; }
            finally { Work(); }
        }
    }

    async Task B(bool condition)
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            try
            {
                try { if (condition) throw e; }
                finally { Work(); }
            }
            finally { Log(e); }
        }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            try { Log(e); }
            finally { throw e; }
        }
    }");
        }

        /// <summary>
        /// UniTask's <c>SuppressCancellationThrow()</c> hands a cancellation back as a value, so awaiting it
        /// throws none: a try block whose only awaits are of that kind has nothing to swallow (review of PR #154).
        /// </summary>
        [Test]
        public void SwallowedCancellation_AwaitOfSuppressCancellationThrow_IsNotAnAwaitThatCanBeCancelled()
        {
            Check.Members(@"
    async UniTask A()
    {
        try
        {
            var (canceled, result) = await SaveUniTask().SuppressCancellationThrow();
            if (canceled) return;
            Use(result);
        }
        catch (Exception e) { Log(e); }
    }

    async UniTask B()
    {
        try
        {
            var canceled = await WorkUniTask().SuppressCancellationThrow();
            Log(canceled);
        }
        catch { }
    }

    async UniTask C()
    {
        try
        {
            await (WorkUniTask().SuppressCancellationThrow());
            var again = await CountUniTask().SuppressCancellationThrow();
            Log(again.IsCanceled);
        }
        catch (Exception) { }
    }");
        }

        [Test]
        public void SwallowedCancellation_CatchThatRethrows_IsNotReported()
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
        catch (Exception e) { Log(e); throw e; }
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
            return e is InvalidOperationException ? 0 : throw (e);
        }
    }

    async Task E()
    {
        try { await WorkTask(); }
        catch { throw; }
    }

    async Task F()
    {
        try { await WorkTask(); }
        catch (Exception e) { Log(e); throw (Exception)e; }
    }

    async Task G()
    {
        try { await WorkTask(); }
        catch (Exception e) { throw ((SystemException)(e)); }
    }");
        }

        [Test]
        public void SwallowedCancellation_CatchThatThrowsACancellation_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) { throw new OperationCanceledException(""stopped"", e); }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception) { throw new LevelCanceledException(); }
    }

    async Task<int> C()
    {
        try { return await CountTask(); }
        catch (Exception e)
        {
            return e is InvalidOperationException ? 0 : throw new TaskCanceledException();
        }
    }");
        }

        /// <summary>ExceptionDispatchInfo rethrows the caught exception with its stack trace: cancellation passes.</summary>
        [Test]
        public void SwallowedCancellation_CatchThatRethrowsThroughDispatchInfo_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e).Throw();
        }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            var info = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e);
            Log(e);
            info.Throw();
        }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(e);
        }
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
                case OperationCanceledException _: return;
                default: Log(e); break;
            }
        }
    }

    async Task G()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            Log(e as System.OperationCanceledException);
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
        catch (WrappedException e) { Log(e); }
    }");
        }

        /// <summary>
        /// A known gap: SystemException is a base type of OperationCanceledException, so this catch swallows
        /// cancellation too. The rule looks at the catch of everything only.
        /// </summary>
        [Test]
        public void SwallowedCancellation_CatchOfSystemException_IsNotLookedFor()
        {
            Check.Members(@"
    async Task M()
    {
        try { await WorkTask(); }
        catch (SystemException) { }
    }");
        }

        /// <summary>
        /// A known gap: a rethrow under a condition counts as a rethrow. The rule cannot tell which
        /// exceptions the condition lets through.
        /// </summary>
        [Test]
        public void SwallowedCancellation_RethrowUnderACondition_IsNotLookedInto()
        {
            Check.Members(@"
    async Task M()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            if (e is InvalidOperationException) throw;
            Log(e);
        }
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

    [System.Diagnostics.CodeAnalysis.SuppressMessage(""NOPE"", ""NOPE002"")]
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
