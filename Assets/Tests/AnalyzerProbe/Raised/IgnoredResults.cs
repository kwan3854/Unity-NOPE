// Analyzer probe (#146). Unity compiles this assembly with Raised.ruleset, which raises the NOPE rules to
// warnings. A line that ends in "expect NOPE00x" must be printed by the compiler of every Unity version
// in CI as a warning of that rule, at that line; no other line of this folder may be. The .NET analyzer
// tests read the same markers (dotnet/tests/NOPE.Analyzers.Tests/ProbeSourceTests.cs), and
// .github/scripts/check_analyzer_probe.py compares them with the Unity logs. The code is never run.
using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.Raised
{
    public interface IStore
    {
        Result<int, string> Save();

        UniTask<Result<int, string>> SaveAsync();
    }

    /// <summary>What NOPE.AnalyzerProbe.Indirect uses, so that its reference to this assembly is a real one.</summary>
    public static class ProbeInfo
    {
        public static string Name => "Raised";
    }

    public sealed class IgnoredResults
    {
        private readonly IStore _store;
        private readonly Func<Result<int, string>> _save;

        public IgnoredResults(IStore store, Func<Result<int, string>> save)
        {
            _store = store;
            _save = save;
        }

        private static Result<int, string> Save() => Result<int, string>.Success(1);

        private static Task<Result<int, string>> SaveTask() => Task.FromResult(Save());

        private static ValueTask<Result<int, string>> SaveValueTask() => new ValueTask<Result<int, string>>(Save());

        private static UniTask<Result<int, string>> SaveUniTask() => UniTask.FromResult(Save());

        private static void Use(Result<int, string> result)
        {
        }

        public void Reported()
        {
            Save(); // expect NOPE001
            _store.Save(); // expect NOPE001
            _save(); // expect NOPE001
            _store?.Save(); // expect NOPE001
            Save().Map(x => x + 1); // expect NOPE001
            SaveTask(); // expect NOPE001
            SaveUniTask(); // expect NOPE001
            Action later = () => Save(); // expect NOPE001
            later();
        }

        public void ReportedExpressionBody() => Save(); // expect NOPE001

        public async UniTask ReportedAwaits()
        {
            await SaveTask(); // expect NOPE001
            await SaveValueTask(); // expect NOPE001
            await SaveUniTask(); // expect NOPE001
            await _store.SaveAsync(); // expect NOPE001
        }

        /// <summary>A lambda that becomes an expression tree is never run, so its statement drops nothing.</summary>
        public System.Linq.Expressions.Expression<Action> NotReportedInAnExpressionTree()
        {
            System.Linq.Expressions.Expression<Action> tree = () => Save();
            return tree;
        }

        public async UniTask<Result<int, string>> NotReported()
        {
            _ = Save();
            _ = await SaveUniTask();
            Use(Save());
            var kept = Save();
            Use(kept);
            Save().Match(value => value, error => 0);
            if (Save().IsSuccess) Use(kept);
            SaveUniTask().Forget();
            return await SaveUniTask();
        }
    }
}
