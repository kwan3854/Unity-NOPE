using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// Code that does not compile. An editor runs the analyzers while somebody types, and a build runs
    /// them next to the compiler errors, so they meet names that do not resolve and statements that are
    /// not finished. An analyzer that throws there is reported by the compiler as AD0001 and switched
    /// off; <see cref="AnalyzerCase.Run"/> fails on that. What can still be seen is still reported.
    /// </summary>
    [TestFixture]
    public class BrokenCodeTests
    {
        [Test]
        public void BrokenCode_NamesThatDoNotResolve_AreNotReported()
        {
            // No using for System or System.Threading.Tasks: Task and Exception are error types here,
            // with the same names as the types that the rules look for.
            AnalyzerCase.Of(@"
using NOPE.Runtime.Core.Result;

public class Game
{
    Result<int, string> Save() => throw null;
    Task<Result<int, string>> SaveAsync() => throw null;
    UniTask<Result<int, string>> SaveUniTask() => throw null;

    void M()
    {
        Missing();
        this.Missing();
        Missing<Result<int, string>>();
        Save().Missing();
        SaveAsync();
        SaveUniTask();
        Unknown.Save();
    }

    async void N()
    {
        try { await SaveAsync(); }
        catch (Exception) { }

        try { await SaveAsync(); }
        catch (Missing) { }

        try { await SaveAsync(); }
        catch (Missing.Exception) { }
    }
}
").NotCompiling().Verify();
        }

        [Test]
        public void BrokenCode_StatementsAroundAnError_AreStillReported()
        {
            AnalyzerCase.Of(World.With(@"
    void M()
    {
        Missing();
        Save(); // expect NOPE001
        Save() // expect NOPE001
    }

    async Task N()
    {
        try { await Missing(); }
        catch (Exception) { } // expect NOPE002

        try { await SaveAsync(); }
        catch (Exception) { Missing(); } // expect NOPE002
    }")).NotCompiling().Verify();
        }

        /// <summary>A lambda that the code around it gives no type: there is no delegate to judge, and the statement in it is reported like any other.</summary>
        [Test]
        public void BrokenCode_LambdaWithoutATargetType_IsStillReported()
        {
            AnalyzerCase.Of(World.With(@"
    void M()
    {
        Missing(() => { Save(); }); // expect NOPE001
        Missing.Call(x => { Save(); }); // expect NOPE001
        Unknown later = () => { Save(); }; // expect NOPE001
        var untyped = () => { Save(); }; // expect NOPE001
        () => { Save(); }; // expect NOPE001
    }

    void N()
    {
        return () => { Save(); }; // expect NOPE001
    }")).NotCompiling().Verify();
        }

        /// <summary>
        /// A filter that is not finished tests nothing. The name it lacks is empty, and so is the name of a
        /// clause that declares none: the two are not the same name (review of PR #154).
        /// </summary>
        [Test]
        public void BrokenCode_FilterThatTestsNothing_IsNotATestOfTheCaughtException()
        {
            AnalyzerCase.Of(World.With(@"
    async Task M()
    {
        try { await WorkTask(); }
        catch (Exception) when ( is OperationCanceledException) { throw; }
        catch (Exception) { } // expect NOPE002
    }")).NotCompiling().Verify();
        }

        /// <summary>A call in a filter that does not resolve is not taken for UniTask's test, whatever its name.</summary>
        [Test]
        public void BrokenCode_EarlierFilterWithACallThatDoesNotResolve_IsNotATestForCancellation()
        {
            AnalyzerCase.Of(World.With(@"
    async UniTask M()
    {
        try { await WorkUniTask(); }
        catch (Exception e) when (e.IsOperationCanceledExceptionTypo()) { throw; }
        catch (Exception) { } // expect NOPE002
    }")).NotCompiling().Verify();
        }

        [Test]
        public void BrokenCode_Issue306ShapesWithErrors_DoNotThrowAndStillReportValidLines()
        {
            AnalyzerCase.Of(World.With(@"
    void Callbacks()
    {
        _ = Save().Tap((Missing)(async x => await WorkTask()));
        _ = Save().Tap(new Missing(async x => await WorkTask()));
        _ = Result<Missing, string>.Success(async () => await WorkTask());
        _ = Save().Map(async x => await Missing());
        _ = ResultExtensions.Map(async (int x) => await CountTask());
        _ = Save().Tap(async => );
        _ = Save().Tap(new Action<int>(async x => await Task.Yield())) // expect NOPE006
    }

    void DefaultsAndNulls()
    {
        _ = default(Result<>);
        _ = new Result<int, string>(1, 2);
        _ = Result<int, string>.Failure();
        _ = Result<int, string>.Failure(null, null);
        _ = Result<int, string>.Failure(MissingVar);
        Result<string, string> ambiguous = null;
        _ = ambiguous;
        Use(default(Result<int, string>)) // expect NOPE007
        Use(Result<int, string>.Failure(null)) // expect NOPE008
    }")).NotCompiling().Verify();
        }

        [Test]
        public void BrokenCode_CaseThatCompiles_Fails()
        {
            var failure = Assert.Throws<AssertionException>(() => AnalyzerCase.Of("class C { }").NotCompiling().Run());

            StringAssert.Contains("compiles, and the case says it does not", failure.Message);
        }
    }
}
