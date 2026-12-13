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
        /// The usual way to tell the caller's own cancellation from a timeout or from another source's: an
        /// earlier clause whose filter is true for the caller's own cancellation, because it reads the
        /// token or compares the exception's token with it (review of PR #154, #165). The author decided
        /// what the catch of everything gets.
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

    async Task C(CancellationToken ct)
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (ct == e.CancellationToken) { throw; }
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
        catch (OperationCanceledException e) when (tokenSource.Token.IsCancellationRequested && e.CancellationToken == tokenSource.Token) { throw; }
        catch (Exception e) { Log(e); }
    }

    async Task F()
    {
        try { await WorkTask(); }
        catch (InvalidOperationException) { }
        catch (OperationCanceledException e) when (e.CancellationToken.Equals(token)) { throw; }
        catch (Exception) { }
    }

    async Task G()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (token.Equals(e.CancellationToken)) { }
        catch (Exception) { }
    }

    async Task H()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException c && c.CancellationToken.Equals(token)) { }
        catch (Exception) { }
    }

    async Task I()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException c && c.CancellationToken == tokenSource.Token) { }
        catch (Exception) { }
    }");
        }

        /// <summary>A token is read wherever it comes from: a method's result, another object, a source (review of PR #154, #165).</summary>
        [Test]
        public void SwallowedCancellation_EarlierClauseWithAFilterOnATokenFromAnExpression_IsNotReported()
        {
            Check.Members(@"
    CancellationToken GetToken() => token;

    async Task A()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (GetToken().IsCancellationRequested) { throw; }
        catch (Exception e) { Log(e); }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (other.token.IsCancellationRequested) { }
        catch { }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.CancellationToken == GetToken()) { }
        catch (Exception) { }
    }");
        }

        /// <summary>
        /// A clause for Exception or SystemException, or one without a type, takes the caller's own
        /// cancellation as much as a clause for OperationCanceledException does when its filter is true for
        /// it: the usual bail-out of a component with its destroyCancellationToken (review of PR #154, #165).
        /// </summary>
        [Test]
        public void SwallowedCancellation_EarlierClauseOfABaseTypeWithAFilterForTheCallersCancellation_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception) when (token.IsCancellationRequested) { return; }
        catch (Exception e) { Log(e); }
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
        catch (SystemException) when (tokenSource.IsCancellationRequested) { throw; }
        catch (Exception) { }
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException && token.IsCancellationRequested) { }
        catch (Exception e) { Log(e); }
    }

    async Task E()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is TimeoutException || token.IsCancellationRequested) { }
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
    }

    async Task H()
    {
        try { await WorkTask(); }
        catch (Exception e)
        {
            if (e is TimeoutException or OperationCanceledException) return;
            Log(e);
        }
    }");
        }

        /// <summary>A catch block that asks the awaited task whether it was cancelled looks at cancellation (#165).</summary>
        [Test]
        public void SwallowedCancellation_CatchThatAsksATaskWhetherItWasCancelled_IsNotReported()
        {
            Check.Members(@"
    async Task A()
    {
        var task = WorkTask();
        try { await task; }
        catch (Exception e)
        {
            if (task.IsCanceled) return;
            Log(e);
        }
    }

    async Task B()
    {
        var task = CountTask();
        try { Log(await task); }
        catch (Exception e)
        {
            if (task.Status == TaskStatus.Canceled) return;
            Log(e);
        }
    }

    async ValueTask C()
    {
        var task = WorkValueTask();
        try { await task; }
        catch (Exception e)
        {
            if (task.IsCanceled) return;
            Log(e);
        }
    }

    async UniTask D()
    {
        var task = WorkUniTask();
        try { await task; }
        catch (Exception e)
        {
            if (task.Status == UniTaskStatus.Canceled) return;
            Log(e);
        }
    }

    async UniTask E()
    {
        var task = CountUniTask();
        try { Log(await task); }
        catch
        {
            if (task.Status.IsCanceled()) return;
        }
    }");
        }

        /// <summary>
        /// An await in a nested try statement that keeps the cancellation is not an await of the outer try
        /// block: no cancellation of it leaves the nested statement (#165). Its clauses are judged on their
        /// own (SwallowedCancellationTests.NestedTry_TheNestedCatchOfEverythingIsReported). An earlier clause
        /// for a type that no cancellation is never sees one, whatever it does (D, E: review of #271).
        /// </summary>
        [Test]
        public void SwallowedCancellation_AwaitInANestedTryThatKeepsTheCancellation_IsNotAnAwaitOfTheOuterTry()
        {
            Check.Members(@"
    async Task A()
    {
        try
        {
            try { await WorkTask(); }
            catch (OperationCanceledException) { Log(""stopped""); }
        }
        catch (Exception e) { Log(e); }
    }

    async Task B(bool condition)
    {
        try
        {
            if (condition)
            {
                try { await WorkTask(); }
                catch (InvalidOperationException) { }
                catch (Exception) when (token.IsCancellationRequested) { return; }
            }
        }
        catch { }
    }

    async Task C()
    {
        try
        {
            try { await WorkTask(); }
            catch (OperationCanceledException) { }
            finally { Work(); }
            Work();
        }
        catch (Exception) { }
    }

    async Task D()
    {
        try
        {
            try { await WorkTask(); }
            catch (System.IO.IOException) { throw; }
            catch (OperationCanceledException) { return; }
        }
        catch (Exception e) { Log(e); }
    }

    async Task E()
    {
        try
        {
            try { await WorkTask(); }
            catch (TimeoutException) { if (token.IsCancellationRequested) return; Log(""timeout""); }
            catch (OperationCanceledException) { }
        }
        catch { }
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
        /// A known gap (#165): a rethrow under a condition counts as a rethrow. The rule cannot tell which
        /// exceptions the condition lets through: here it keeps the cancellation, while
        /// <c>return e is InvalidOperationException ? 0 : throw e;</c> (CatchThatRethrows) passes it on.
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
    public class SystemException : System.Exception { }

    public class Service
    {
        async Task M()
        {
            try { await Task.Yield(); }
            catch (Exception) { }
        }

        async Task N()
        {
            try { await Task.Yield(); }
            catch (SystemException) { }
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
