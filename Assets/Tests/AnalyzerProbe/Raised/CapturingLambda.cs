// Analyzer probe (#84): NOPE004. Raised.ruleset turns it on as a warning. The markers are explained in
// IgnoredResults.cs. In Unity 6 it sees NUnit and UnityEngine.TestRunner, like every Editor assembly; it is analyzed.
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.Raised
{
    public sealed class CapturingLambda
    {
        private readonly int _floor = 1;

        private static Result<int, string> Load(int id) => id > 0 ? Result<int, string>.Success(id) : Result<int, string>.Failure("no level");

        private static UniTask<Result<int, string>> LoadAsync(int id) => UniTask.FromResult(Load(id));

        private static Maybe<int> Find(int id) => id > 0 ? Maybe<int>.From(id) : Maybe<int>.None;

        public Result<int, string> Reported(int id, int bonus)
        {
            var level = Load(id).Map(x => x + bonus); // expect NOPE004
            level = level.Ensure(x => x > _floor, "too low"); // expect NOPE004
            var found = Find(id).Map(x => x * bonus); // expect NOPE004
            return found.HasValue ? level : level.Map(x => x - bonus); // expect NOPE004
        }

#if NOPE_UNITASK // NOPE's UniTask overloads exist only in the UniTask flavor (the Awaitable jobs define NOPE_AWAITABLE instead)
        public async UniTask<Result<int, string>> ReportedAsync(int id, int bonus)
        {
            return await LoadAsync(id).Map(x => x + bonus); // expect NOPE004
        }
#endif

        public Result<int, string> NotReported(int id, int bonus)
        {
            var level = Load(id).Map(x => x + 1);
            level = level.Map(bonus, (x, b) => x + b);
            var total = 0;
            level = level.Tap(x => total += x);
            return total > 0 ? level : Load(id);
        }
    }
}
