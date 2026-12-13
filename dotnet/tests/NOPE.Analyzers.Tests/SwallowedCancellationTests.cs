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

        /// <summary>SystemException is a base type of OperationCanceledException: a catch of it swallows cancellation as a catch of Exception does (#165).</summary>
        [Test]
        public void SwallowedCancellation_CatchSystemException_IsReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (SystemException) { } // expect NOPE002
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (System.SystemException e) { Log(e.Message); } // expect NOPE002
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

        /// <summary>
        /// An earlier clause for OperationCanceledException with a filter takes only the cancellations its
        /// filter lets in. The others reach the catch of everything. Only a filter that consults a token
        /// says that the author decided about them (SwallowedCancellationNotReportedTests).
        /// </summary>
        [Test]
        public void SwallowedCancellation_EarlierCancellationClauseWithAFilterThatConsultsNoToken_DoesNotHelp()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.Message.Length > 0) { throw; }
        catch (Exception e) { Log(e); } // expect NOPE002
    }

    async Task B(int retries)
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (retries < 3) { }
        catch { } // expect NOPE002
    }

    async Task C(Func<bool> mine)
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (mine()) { throw; }
        catch (Exception) { } // expect NOPE002
    }

    async Task D(Func<CancellationToken, bool> ask)
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (ask(default)) { throw; }
        catch (Exception) { } // expect NOPE002
    }");
        }

        /// <summary>
        /// A filter on a token counts only on a clause for OperationCanceledException itself. A clause for a
        /// derived type takes one kind of cancellation whatever its filter asks, and what the token says
        /// about the others was never asked.
        /// </summary>
        [Test]
        public void SwallowedCancellation_EarlierDerivedCancellationClauseWithATokenFilter_DoesNotHelp()
        {
            Check.Members(@"
    async Task A(CancellationToken ct)
    {
        try { await WorkTask(); }
        catch (TaskCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) { Log(e); } // expect NOPE002
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (LevelCanceledException e) when (e.CancellationToken == token) { throw; }
        catch { } // expect NOPE002
    }");
        }

        /// <summary>A token inside a lambda of the filter is not consulted by the filter.</summary>
        [Test]
        public void SwallowedCancellation_EarlierCancellationClauseWithATokenOnlyInALambda_DoesNotHelp()
        {
            Check.Members(@"
    bool Ask(Func<bool> question) => question();

    async Task M()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (Ask(() => token.IsCancellationRequested)) { throw; }
        catch (Exception e) { Log(e); } // expect NOPE002
    }");
        }

        /// <summary>UniTask's test counts when it is asked of the caught exception, alone or as one side of an <c>||</c>.</summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterWithUniTasksTestOfSomethingElse_DoesNotHelp()
        {
            Check.Members(@"
    static class Checks
    {
        public static bool IsOperationCanceledException(Exception e) => true;
    }

    async UniTask A(Exception last)
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (last.IsOperationCanceledException()) { Log(e); }
        catch (Exception) { } // expect NOPE002
    }

    async UniTask B()
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (!e.IsOperationCanceledException()) { Log(e); }
        catch { } // expect NOPE002
    }

    async UniTask C()
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (e.IsOperationCanceledException() && e.Message.Length > 0) { }
        catch (Exception) { } // expect NOPE002
    }

    async UniTask D()
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (Checks.IsOperationCanceledException(e)) { throw; }
        catch (Exception) { } // expect NOPE002
    }

    async UniTask E(Exception last)
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (Cysharp.Threading.Tasks.ExceptionExtensions.IsOperationCanceledException(last)) { Log(e); }
        catch (Exception) { } // expect NOPE002
    }

    async UniTask F()
    {
        try { await WorkUniTask(); }
        catch (InvalidOperationException e) when (e.IsOperationCanceledException()) { throw; }
        catch (Exception) { } // expect NOPE002
    }");
        }

        /// <summary>
        /// A positional pattern looks into the exception (through a Deconstruct the project declares), so it
        /// takes only the cancellations whose parts match.
        /// </summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterWithAPositionalPatternOfACancellation_DoesNotHelp()
        {
            Check.Source(World.With(@"
    async Task M()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException(""stop"", _)) { throw; }
        catch (Exception) { } // expect NOPE002
    }") + @"
public static class CancellationParts
{
    public static void Deconstruct(this OperationCanceledException e, out string message, out CancellationToken token)
    {
        message = e.Message;
        token = e.CancellationToken;
    }
}
");
        }

        /// <summary>
        /// A method of UniTask's name in UniTask's namespace that is not asked of the caught exception (no
        /// argument and no receiver, or two arguments) is not UniTask's test of it.
        /// </summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterWithAMethodOfThatNameThatDoesNotTakeTheException_DoesNotHelp()
        {
            Check.Source("using static Cysharp.Threading.Tasks.Elsewhere;\n" + World.With(@"
    async UniTask A()
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (IsOperationCanceledException()) { Log(e); }
        catch (Exception) { } // expect NOPE002
    }

    async UniTask B()
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (Elsewhere.IsOperationCanceledException(e, e)) { throw; }
        catch (Exception) { } // expect NOPE002
    }") + @"
namespace Cysharp.Threading.Tasks
{
    public static class Elsewhere
    {
        public static bool IsOperationCanceledException() => true;
        public static bool IsOperationCanceledException(Exception first, Exception second) => true;
    }
}
");
        }

        /// <summary>A pattern that only some cancellations match leaves the others to the catch of everything.</summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterWithAPatternForSomeCancellations_DoesNotHelp()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException { Message: ""stop"" }) { throw; }
        catch (Exception) { } // expect NOPE002
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException and not TaskCanceledException) { throw; }
        catch (Exception) { } // expect NOPE002
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is TaskCanceledException or TimeoutException) { }
        catch { } // expect NOPE002
    }

    async Task D(Exception last)
    {
        try { await WorkTask(); }
        catch (Exception e) when (last is OperationCanceledException or TimeoutException) { Log(e); }
        catch { } // expect NOPE002
    }

    async Task E()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is not (OperationCanceledException or TimeoutException)) { Log(e); }
        catch { } // expect NOPE002
    }");
        }

        /// <summary>
        /// An await of <c>SuppressCancellationThrow()</c> throws no cancellation; any other await in the same
        /// try block still can, and so can an await inside the expression it is called on. A method of
        /// that name on another type is an ordinary await.
        /// </summary>
        [Test]
        public void SwallowedCancellation_AwaitNextToASuppressedOne_IsReported()
        {
            Check.Members(@"
    sealed class Job
    {
        public Task SuppressCancellationThrow() => throw null;
    }

    Job job;

    Task<UniTask> Fetch() => throw null;

    async UniTask A()
    {
        try
        {
            await WorkUniTask().SuppressCancellationThrow();
            await WorkUniTask();
        }
        catch (Exception e) { Log(e); } // expect NOPE002
    }

    async UniTask B()
    {
        try { await (await Fetch()).SuppressCancellationThrow(); }
        catch (Exception) { } // expect NOPE002
    }

    async UniTask C()
    {
        try { await job.SuppressCancellationThrow(); }
        catch { } // expect NOPE002
    }

    async UniTask D()
    {
        try
        {
            var pending = WorkUniTask().SuppressCancellationThrow();
            await WorkTask();
            await pending;
        }
        catch (Exception) { } // expect NOPE002
    }");
        }

        [Test]
        public void SwallowedCancellation_EarlierCancellationClauseWithAFilterThatIsFalse_DoesNotHelp()
        {
            Check.Members(@"
    async Task M()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (false) { throw; }
        catch (Exception e) { Log(e); } // expect NOPE002
    }");
        }

        /// <summary>A filter that names OperationCanceledException to keep it out takes no cancellation at all.</summary>
        [Test]
        public void SwallowedCancellation_EarlierClauseWithANegatedFilter_DoesNotHelp()
        {
            Check.Members(@"
    bool IsTransient(Exception e) => true;

    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) when (!(e is OperationCanceledException) && IsTransient(e)) { Log(e); }
        catch (Exception e) { Log(e); } // expect NOPE002
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is not OperationCanceledException) { Log(e); }
        catch { } // expect NOPE002
    }");
        }

        /// <summary>
        /// A filter that may be false for the caller's own cancellation leaves it to the catch of
        /// everything: a negated read of the token, an <c>&amp;&amp;</c> with another condition, a comparison
        /// that excludes the token, a filter the rule cannot read, other members of the token, members of
        /// the same name on other types, and comparisons of tokens that are not the exception's (#165).
        /// </summary>
        [Test]
        public void SwallowedCancellation_EarlierClauseWithAFilterThatMayBeFalseForTheCallersCancellation_DoesNotHelp()
        {
            Check.Members(@"
    class Job
    {
        public CancellationToken CancellationToken => default;
        public bool IsCancellationRequested => false;
    }

    bool IsMine(CancellationToken ct) => true;

    async Task A()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { Log(""timeout""); }
        catch { } // expect NOPE002
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (Count() > 0 && tokenSource.Token.IsCancellationRequested) { throw; }
        catch (Exception e) { Log(e); } // expect NOPE002
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.CancellationToken != token) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (IsMine(token)) { throw; }
        catch (Exception e) { Log(e); } // expect NOPE002
    }

    async Task E()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (token.CanBeCanceled) { }
        catch { } // expect NOPE002
    }

    async Task F(Job job)
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (job.IsCancellationRequested || job.CancellationToken == token) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task G()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException) when (token == other.token || token.Equals(other.token)) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task H()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.Message.Equals(""stop"")) { }
        catch (Exception) { } // expect NOPE002
    }");
        }

        /// <summary>
        /// An earlier filter that compares the exception's token with no token of the caller does not let
        /// cancellation pass: <c>Equals(object)</c> with a null or a string is false for every token, and
        /// <c>CancellationToken.None</c> or <c>default</c> is the token of no source, so the caller's own
        /// cancellation never carries it (review of #271). Both the direct form and the pattern-variable form.
        /// </summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterComparingTheTokenWithNoTokenOfTheCaller_DoesNotHelp()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException c && c.CancellationToken.Equals(null)) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException c && c.CancellationToken.Equals(""wrong"")) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.CancellationToken.Equals(null)) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.CancellationToken.Equals(""wrong"")) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task E()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.CancellationToken.Equals((object)token)) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task F()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.CancellationToken == CancellationToken.None) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task G()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (default == e.CancellationToken) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task H()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.CancellationToken == (default(CancellationToken))) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task I()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (CancellationToken.None.Equals(e.CancellationToken)) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task J()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException c && c.CancellationToken.Equals((CancellationToken.None))) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task K()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e.CancellationToken.Equals(default)) { }
        catch (Exception) { } // expect NOPE002
    }");
        }

        /// <summary>A clause for another exception type never sees a cancellation, whatever its filter asks.</summary>
        [Test]
        public void SwallowedCancellation_EarlierNarrowClauseWithACancellationFilter_DoesNotHelp()
        {
            Check.Members(@"
    async Task M(CancellationToken ct)
    {
        try { await WorkTask(); }
        catch (InvalidOperationException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) { Log(e); } // expect NOPE002
    }");
        }

        /// <summary>TaskCanceledException is one kind of cancellation. An OperationCanceledException that is not one reaches the catch of everything.</summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterForADerivedCancellation_DoesNotHelp()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is TaskCanceledException) { throw; }
        catch (Exception e) { Log(e); } // expect NOPE002
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is LevelCanceledException) { }
        catch { } // expect NOPE002
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (OperationCanceledException e) when (e is TaskCanceledException) { throw; }
        catch (Exception) { } // expect NOPE002
    }");
        }

        /// <summary>A filter on another variable is not a test of the caught exception, and an <c>&amp;&amp;</c> or an <c>||</c> with something else takes only some cancellations.</summary>
        [Test]
        public void SwallowedCancellation_EarlierFilterOnSomethingElse_DoesNotHelp()
        {
            Check.Members(@"
    async Task C(Exception last)
    {
        try { await WorkTask(); }
        catch (Exception e) when (last is OperationCanceledException) { Log(e); }
        catch (Exception) { } // expect NOPE002
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is TimeoutException || e.Message.Length > 0) { }
        catch (Exception) { } // expect NOPE002
    }

    async Task E()
    {
        try { await WorkTask(); }
        catch (Exception e) when (e is OperationCanceledException && e.Message.Length > 0) { }
        catch (Exception) { } // expect NOPE002
    }");
        }

        /// <summary>A throw of another exception turns the cancellation into a failure: the caller sees a fault where it asked for a stop.</summary>
        [Test]
        public void SwallowedCancellation_CatchThatThrowsAnotherException_IsReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) { throw new WrappedException(e); } // expect NOPE002
    }

    async Task<int> B()
    {
        try { return await CountTask(); }
        catch (Exception e) // expect NOPE002
        {
            return e is InvalidOperationException ? 0 : throw new WrappedException(e);
        }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception e) // expect NOPE002
        {
            Log(e.Message ?? throw new ArgumentNullException());
        }
    }

    async Task D(Exception other)
    {
        try { await WorkTask(); }
        catch (Exception) { throw other; } // expect NOPE002
    }

    async Task E(Exception other)
    {
        try { await WorkTask(); }
        catch (Exception e) // expect NOPE002
        {
            Log(e);
            throw (Exception)other;
        }
    }");
        }

        /// <summary>A throw inside a try statement of the catch block may be caught there: it is not the catch block's own.</summary>
        [Test]
        public void SwallowedCancellation_ThrowInsideATryOfTheCatchBlock_IsReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) // expect NOPE002
        {
            try { throw; }
            catch (Exception) { Log(e); }
        }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) // expect NOPE002
        {
            try { Log(e); }
            catch (InvalidOperationException) { throw; }
        }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception e) // expect NOPE002
        {
            try { throw; }
            catch (InvalidOperationException) { Log(e); }
            finally { Work(); }
        }
    }

    async Task D()
    {
        try { await WorkTask(); }
        catch (Exception e) // expect NOPE002
        {
            try
            {
                try { throw e; }
                finally { Work(); }
            }
            catch (Exception) { }
        }
    }");
        }

        /// <summary>Only a look at OperationCanceledException itself is a look at cancellation: a derived type is one kind of it, and a name in nameof is a string.</summary>
        [Test]
        public void SwallowedCancellation_CatchThatLooksAtADerivedCancellationOrAName_IsReported()
        {
            Check.Members(@"
    async Task A()
    {
        try { await WorkTask(); }
        catch (Exception e) // expect NOPE002
        {
            switch (e)
            {
                case TaskCanceledException _: return;
                default: Log(e); break;
            }
        }
    }

    async Task B()
    {
        try { await WorkTask(); }
        catch (Exception e) // expect NOPE002
        {
            Log(e is LevelCanceledException);
        }
    }

    async Task C()
    {
        try { await WorkTask(); }
        catch (Exception e) // expect NOPE002
        {
            Log(nameof(OperationCanceledException) + e.Message);
        }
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
        public bool IsCanceled => false;
    }

    public enum Phase { Running, Canceled }

    public static class Extensions
    {
        public static bool IsOperationCanceledException(this Exception e) => false;
        public static bool IsCanceled(this Phase phase) => false;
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

        async Task D(Job job, Phase phase)
        {
            try { await Work(); }
            catch (Exception) // expect NOPE002
            {
                if (job.IsCanceled || phase == Phase.Canceled || phase.IsCanceled()) return;
            }
        }

        async Task E(Task task)
        {
            try { await task; }
            catch (Exception) // expect NOPE002
            {
                if (task.IsCompleted || task.Status == TaskStatus.Faulted) return;
            }
        }

        async UniTask F(UniTask task)
        {
            try { await task; }
            catch (Exception) // expect NOPE002
            {
                if (task.Status == UniTaskStatus.Faulted || task.Status.IsFaulted()) return;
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

        /// <summary>
        /// The nested catch of everything swallows the cancellation and is reported. The outer one never
        /// sees it: the nested try statement keeps it (#165).
        /// </summary>
        [Test]
        public void SwallowedCancellation_NestedTry_TheNestedCatchOfEverythingIsReported()
        {
            Check.Members(@"
    async Task M()
    {
        try
        {
            try { await WorkTask(); }
            catch (Exception) { } // expect NOPE002
        }
        catch (Exception) { }
    }

    async Task N()
    {
        try
        {
            try { await WorkTask(); }
            catch (InvalidOperationException) { throw; }
            catch { } // expect NOPE002
        }
        catch (Exception e) { Log(e); }
    }");
        }

        /// <summary>
        /// An await in a nested try statement that lets the cancellation out is an await of the outer try
        /// block (#165): a nested clause that takes it and rethrows it or looks at it, a clause before it
        /// that takes some cancellations and passes them on, a nested statement that takes only some of
        /// them or none, an await in a nested catch block or finally block, and another await next to it.
        /// </summary>
        [Test]
        public void SwallowedCancellation_AwaitInANestedTryThatLetsTheCancellationOut_IsAnAwait()
        {
            Check.Members(@"
    async Task A()
    {
        try
        {
            try { await WorkTask(); }
            catch (OperationCanceledException) { Log(""stopped""); throw; }
        }
        catch (Exception e) { Log(e); } // expect NOPE002
    }

    async Task B()
    {
        try
        {
            try { await WorkTask(); }
            catch (TaskCanceledException) { throw; }
            catch (OperationCanceledException) { }
        }
        catch { } // expect NOPE002
    }

    async Task C()
    {
        try
        {
            try { await WorkTask(); }
            catch (OperationCanceledException) { token.ThrowIfCancellationRequested(); }
        }
        catch (Exception) { } // expect NOPE002
    }

    async Task D()
    {
        try
        {
            try { await WorkTask(); }
            catch (InvalidOperationException) { }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        }
        catch (Exception) { } // expect NOPE002
    }

    async Task E()
    {
        try
        {
            try { await WorkTask(); }
            finally { Work(); }
        }
        catch (Exception) { } // expect NOPE002
    }

    async Task F()
    {
        try
        {
            try { Work(); }
            catch (InvalidOperationException) { }
            catch (OperationCanceledException) { await WorkTask(); }
        }
        catch (Exception) { } // expect NOPE002
    }

    async Task G()
    {
        try
        {
            try { await WorkTask(); }
            catch (OperationCanceledException) { }
            finally { await WorkTask(); }
        }
        catch (Exception) { } // expect NOPE002
    }

    async Task H()
    {
        try
        {
            try { await WorkTask(); }
            catch (OperationCanceledException) { }
            await WorkTask();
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
