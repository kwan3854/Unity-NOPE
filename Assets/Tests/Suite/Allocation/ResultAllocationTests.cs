using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// "Zero allocation" as an assertion instead of a README claim. Each case is one call of the API
    /// with a non-capturing callback; AllocAssert picks the measurement the runtime offers. The API scan
    /// ignores the namespace NOPE.Tests.Suite.Allocation: a call made here does not count as "tested". The
    /// allocation suite itself is #72.
    /// </summary>
    public sealed class ResultAllocationTests
    {
        private static readonly Result<int, string> Ok = Result<int, string>.Success(1);
        private static readonly Result<int, string> Err = Result<int, string>.Failure("e1");

        private Result<int, string> _sink;
        private int _intSink;

        [Test]
        public void Measurement_DetectsAKnownAllocation()
        {
            // Positive controls: if these do not fail on a runtime, the zero assertions below mean something there.
            AllocAssert.EnsureMeasurementWorks();
            AllocAssert.Allocates(() => _sink = Ok.MapSafe(x => x + 1, e => e.Message), "Result.MapSafe (closure + delegate)");
        }

        [Test]
        public void Map_Sync_DoesNotAllocate()
        {
            AllocAssert.Zero(() => _sink = Ok.Map(x => x + 1), "Result.Map (success)");
            AllocAssert.Zero(() => _sink = Err.Map(x => x + 1), "Result.Map (failure)");
        }

        [Test]
        public void Bind_Sync_DoesNotAllocate()
        {
            AllocAssert.Zero(() => _sink = Ok.Bind(x => Result<int, string>.Success(x + 1)), "Result.Bind (success)");
            AllocAssert.Zero(() => _sink = Err.Bind(x => Result<int, string>.Success(x + 1)), "Result.Bind (failure)");
        }

        [Test]
        public void Match_Sync_DoesNotAllocate()
        {
            AllocAssert.Zero(() => _intSink = Ok.Match(x => x, e => -1), "Result.Match (success)");
            AllocAssert.Zero(() => _intSink = Err.Match(x => x, e => -1), "Result.Match (failure)");
        }

        [Test]
        public void Ensure_Sync_DoesNotAllocate()
        {
            AllocAssert.Zero(() => _sink = Ok.Ensure(x => x > 0, "not positive"), "Result.Ensure");
        }

#if NOPE_UNITASK
        [Test]
        public void Map_UniTask_CompletedSource_SyncSelector_DoesNotAllocate()
        {
            // Without optimized C# every async method allocates its state machine (test-architecture.md, section 8).
            AllocAssert.RequireOptimizedCode(72);
            AllocAssert.Zero(
                () => _sink = UniTask.FromResult(Ok).Map(x => x + 1).GetAwaiter().GetResult(),
                "Result.Map (completed UniTask source)");
        }
#endif

#if !UNITY_5_3_OR_NEWER
        [Test]
        [Category("dotnet-only")]
        public void MapSafe_Sync_AllocationBudget_CoreClr()
        {
            // Not zero today: MapSafe captures (selector, result) in a closure. The exact number is the
            // budget a later optimization has to beat; raising it is a regression.
            var bytes = AllocAssert.BytesPerCall(() => _sink = Ok.MapSafe(x => x + 1, e => e.Message));
            TestContext.Progress.WriteLine("Result.MapSafe (sync, success) allocates " + bytes + " B per call on CoreCLR");
            Assert.That(bytes, Is.GreaterThan(0L).And.LessThanOrEqualTo(128L));
        }
#endif
    }
}
