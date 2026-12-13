// Analyzer probe (#84): NOPE003. Raised.ruleset turns it on as a warning. The markers are explained in
// IgnoredResults.cs. In Unity 6 it sees NUnit and UnityEngine.TestRunner, like every Editor assembly; it is analyzed.
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.Raised
{
    public sealed class UncheckedValue
    {
        private static Result<int, string> Load(int id) => id > 0 ? Result<int, string>.Success(id) : Result<int, string>.Failure("no level");

        private static UniTask<Result<int, string>> LoadAsync(int id) => UniTask.FromResult(Load(id));

        private static Maybe<int> Find(int id) => id > 0 ? Maybe<int>.From(id) : Maybe<int>.None;

        public int Reported(int id)
        {
            var level = Load(id);
            var total = level.Value; // expect NOPE003
            total += Load(id).Value; // expect NOPE003
            total += Find(id).Value; // expect NOPE003
            var failed = Load(id);
            if (failed.IsFailure) total += failed.Value; // expect NOPE003
            return total;
        }

        public string ReportedError(int id) => Load(id).Error; // expect NOPE003

        public async UniTask<int> ReportedAfterAnAwait(int id)
        {
            var level = await LoadAsync(id);
            return level.Value; // expect NOPE003
        }

        public async UniTask<int> NotReported(int id)
        {
            var level = await LoadAsync(id);
            if (level.IsFailure) return 0;
            var total = level.Value;
            var found = Find(id);
            total += found.HasValue ? found.Value : 0;
            if (Load(id).TryGetValue(out var value)) total += value;
            return total;
        }
    }
}
