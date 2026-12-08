using System;
using System.Threading.Tasks;
using NUnit.Framework;
#if UNITY_5_3_OR_NEWER
using UnityEngine.TestTools.Constraints;
#endif

namespace NOPE.TestKit
{
    /// <summary>
    /// Asserts that a delegate does or does not allocate managed memory, with the measurement each
    /// runtime offers:
    /// Unity (Mono, IL2CPP, CoreCLR): the GC.Alloc recorder of the Unity Test Framework;
    /// .NET: GC.GetAllocatedBytesForCurrentThread, exact to the byte.
    /// The delegate is warmed up first, so one-time costs (JIT, static lambda caches, pools) do not count.
    /// </summary>
    public static class AllocAssert
    {
        private const int WarmupIterations = 16;
        private const int MeasuredIterations = 64;

        private static object _canarySink;
        private static int _intSink;
        private static bool _canaryPassed;
        private static bool? _optimizedCode;

        /// <summary>
        /// False when the C# compiler ran without optimizations (a Debug build, or the Unity editor and
        /// test players by default). Every <c>async</c> method then allocates its state machine, also
        /// when it completes synchronously, so a zero-allocation assertion on asynchronous code says
        /// nothing about the library.
        /// </summary>
        public static bool OptimizedCode
        {
            get
            {
                if (_optimizedCode == null) _optimizedCode = !Measure(() => _intSink = CompletesSynchronously().Result);
                return _optimizedCode.Value;
            }
        }

        public static void Zero(Action action, string what)
        {
            EnsureMeasurementWorks();
            if (Measure(action)) throw new AssertionException(what + " allocated managed memory");
        }

        /// <summary>The positive control: the measurement of this runtime must see the allocation.</summary>
        public static void Allocates(Action action, string what)
        {
            if (!Measure(action)) throw new AssertionException(what + " was expected to allocate, but no allocation was recorded");
        }

        /// <summary>
        /// A zero-allocation assertion is worthless where the runtime cannot record allocations (a
        /// player without the GC.Alloc recorder): it would always pass. So before the first one, a
        /// known allocation must be detected; otherwise the test fails.
        /// </summary>
        public static void EnsureMeasurementWorks()
        {
            if (_canaryPassed) return;
            Allocates(() => _canarySink = new object(), "the canary (new object())");
            _canaryPassed = true;
        }

        /// <summary>
        /// For assertions on asynchronous code: skips the test (Assert.Ignore), naming the issue, when
        /// the code was compiled without optimizations (see <see cref="OptimizedCode"/>). Not
        /// Inconclusive: the Unity Test Framework counts an inconclusive test as failed in its exit code.
        /// </summary>
        public static void RequireOptimizedCode(int issue)
        {
            if (OptimizedCode) return;
            Assert.Ignore(
                "C# was compiled without optimizations, so every async method allocates its state machine " +
                "and this assertion cannot be checked here (#" + issue + ").");
        }

#if !UNITY_5_3_OR_NEWER
        /// <summary>.NET only: exact bytes per call, for pinning a known allocation as a budget.</summary>
        public static long BytesPerCall(Action action)
        {
            for (var i = 0; i < WarmupIterations; i++) action();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < MeasuredIterations; i++) action();
            return (GC.GetAllocatedBytesForCurrentThread() - before) / MeasuredIterations;
        }
#endif

        /// <summary>True when the measured calls allocated.</summary>
        private static bool Measure(Action action)
        {
            for (var i = 0; i < WarmupIterations; i++) action();
#if UNITY_5_3_OR_NEWER
            TestDelegate measured = () =>
            {
                for (var i = 0; i < MeasuredIterations; i++) action();
            };
            return new AllocatingGCMemoryConstraint().ApplyTo(measured).IsSuccess;
#else
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < MeasuredIterations; i++) action();
            return GC.GetAllocatedBytesForCurrentThread() - before > 0;
#endif
        }

        private static async ValueTask<int> CompletesSynchronously()
        {
            await default(ValueTask);
            return 1;
        }
    }
}
