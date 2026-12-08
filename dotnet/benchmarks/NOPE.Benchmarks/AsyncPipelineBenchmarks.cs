using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.Benchmarks
{
    /// <summary>
    /// The same railway as <see cref="SyncPipelineBenchmarks"/> over UniTask.
    /// <list type="bullet">
    /// <item><c>Completed</c>: every awaited UniTask is already completed (cache hit, validation).
    /// Shows the async state-machine overhead NOPE adds when nothing actually waits.</item>
    /// <item><c>Pending</c>: the source genuinely suspends (thread-pool hop via UniTask.Yield),
    /// like I/O or a frame wait. Shows the cost when continuations are really scheduled.</item>
    /// </list>
    /// Results are returned as ValueTask (UniTask.AsValueTask, allocation-free) so BenchmarkDotNet can await them.
    /// </summary>
    [MemoryDiagnoser]
    public class AsyncPipelineBenchmarks
    {
        private const int Input = 42;

        [Benchmark(Baseline = true)]
        public ValueTask<int> Completed() => Pipeline(Result<int, string>.Success(Input)).AsValueTask();

        [Benchmark]
        public ValueTask<int> Pending() => Pipeline(PendingSource()).AsValueTask();

        private static UniTask<int> Pipeline(Result<int, string> source) => Pipeline(UniTask.FromResult(source));

        private static UniTask<int> Pipeline(UniTask<Result<int, string>> source)
        {
            return source
                .Ensure(x => UniTask.FromResult(x >= 0), "negative")
                .Map(x => UniTask.FromResult(x * 2))
                .Bind(x => UniTask.FromResult(x < 1000 ? Result<int, string>.Success(x + 1) : Result<int, string>.Failure("too large")))
                .Match(onSuccess: x => x, onFailure: e => e.Length);
        }

        private static async UniTask<Result<int, string>> PendingSource()
        {
            await UniTask.Yield();
            return Result<int, string>.Success(Input);
        }
    }
}
