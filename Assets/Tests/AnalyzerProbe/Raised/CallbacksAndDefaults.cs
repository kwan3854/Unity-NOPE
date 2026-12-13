// Analyzer probe (#306): NOPE006, NOPE007 and NOPE008. Raised.ruleset turns them on as warnings. The
// markers are explained in IgnoredResults.cs. Each async lambda below goes to a synchronous overload
// whatever the defines of NOPE.Runtime are: a delegate of the synchronous type is made at the call, or the
// type arguments fit no async overload. In Unity 6 it sees NUnit and UnityEngine.TestRunner, like every
// Editor assembly; it has no test class, so NOPE007 and NOPE008 report here.
using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.Raised
{
    public sealed class CallbacksAndDefaults
    {
        private static Result<int, string> Load(int id) => id > 0 ? Result<int, string>.Success(id) : Result<int, string>.Failure("no level");

        public Result<Task<int>, string> ReportedCallbacks(int id)
        {
            _ = Load(id).Tap(new Action<int>(async x => await Task.Delay(x))); // expect NOPE006
            _ = Load(id).TapError((Action<string>)(async e => await Task.Yield())); // expect NOPE006
            _ = Load(id).Map<int, UniTaskVoid, string>(async x => { await UniTask.Yield(); }); // expect NOPE006
            return Load(id).Map<int, Task<int>, string>(async x => { await Task.Yield(); return x; }); // expect NOPE006
        }

        public Result<int, string> ReportedDefault() => default(Result<int, string>); // expect NOPE007

        public Result<int, string> ReportedNew() => new Result<int, string>(); // expect NOPE007

        public Result<int, string> ReportedNullError() => Result<int, string>.Failure(null); // expect NOPE008

        public Result<string, int> ReportedNullValue() => null; // expect NOPE008

        public async UniTask<int> NotReported(int id)
        {
            Action<int> handler = async x => await Task.Delay(x);
            _ = Load(id).Tap(handler);
            var total = await Load(id).Match<int, string, Task<int>>(async x => { await Task.Yield(); return x; }, async e => { await Task.Yield(); return 0; });
            Result<int, string> pending = default;
            if (total > 0) pending = Load(total);
            _ = pending;
            _ = Result<int?, string>.Success(null);
            _ = Result<int, string>.Failure("no level");
            return total;
        }
    }
}
