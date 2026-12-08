using BenchmarkDotNet.Attributes;
using NOPE.Runtime.Core.Result;

namespace NOPE.Benchmarks
{
    /// <summary>
    /// A typical synchronous railway: validate, transform, branch, observe, fold.
    /// Measures per-call overhead of the Result struct and extension methods (no async).
    /// </summary>
    [MemoryDiagnoser]
    public class SyncPipelineBenchmarks
    {
        [Params(42, -1)]
        public int Input { get; set; }

        // Static so the lambdas below do not capture `this`: the benchmark measures NOPE's overhead,
        // not a closure allocation made by the benchmark itself.
        private static int s_sink;

        [Benchmark]
        public int ResultPipeline()
        {
            return Result<int, string>.Success(Input)
                .Ensure(x => x >= 0, "negative")
                .Map(x => x * 2)
                .Bind(x => x < 1000 ? Result<int, string>.Success(x + 1) : Result<int, string>.Failure("too large"))
                .Tap(x => s_sink = x)
                .Match(onSuccess: x => x, onFailure: e => e.Length);
        }
    }
}
