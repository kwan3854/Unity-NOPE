using System;
using NUnit.Framework;
#if UNITY_5_3_OR_NEWER
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
#endif

namespace NOPE.TestKit
{
    /// <summary>
    /// Asserts that a delegate does not allocate managed memory, with the measurement each runtime offers:
    /// Unity (Mono / IL2CPP): Unity Test Framework's GC.Alloc recorder constraint.
    /// .NET (CoreCLR): GC.GetAllocatedBytesForCurrentThread, exact to the byte.
    /// The delegate is warmed up first, so one-time costs (JIT, static lambda caches, pooled state
    /// machines) are not counted.
    /// </summary>
    public static class AllocAssert
    {
        private const int WarmupIterations = 16;
        private const int MeasuredIterations = 64;

        private static object _canarySink;
        private static bool _canaryPassed;

        public static void Zero(Action action, string what)
        {
            EnsureMeasurementWorks();
            for (var i = 0; i < WarmupIterations; i++) action();

#if UNITY_5_3_OR_NEWER
            Assert.That(() =>
            {
                for (var i = 0; i < MeasuredIterations; i++) action();
            }, Is.Not.AllocatingGCMemory(), what + " allocated GC memory");
#else
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < MeasuredIterations; i++) action();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, NUnit.Framework.Is.EqualTo(0L), what + " allocated " + allocated + " bytes over " + MeasuredIterations + " calls");
#endif
        }

        /// <summary>Positive control: asserts that the measurement of this runtime sees the allocation.</summary>
        public static void Allocates(Action action, string what)
        {
            for (var i = 0; i < WarmupIterations; i++) action();
#if UNITY_5_3_OR_NEWER
            Assert.That(() =>
            {
                for (var i = 0; i < MeasuredIterations; i++) action();
            }, Is.AllocatingGCMemory(), what + " was expected to allocate, but no allocation was recorded");
#else
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < MeasuredIterations; i++) action();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, NUnit.Framework.Is.GreaterThan(0L), what + " was expected to allocate, but no allocation was recorded");
#endif
        }

        /// <summary>
        /// A zero-allocation assertion is worthless where the runtime cannot record allocations (for
        /// example a player build without the GC.Alloc recorder): it would always pass. So before the
        /// first assertion, a known allocation must be detected; otherwise the test fails loudly.
        /// </summary>
        public static void EnsureMeasurementWorks()
        {
            if (_canaryPassed) return;
            Allocates(() => _canarySink = new object(), "the canary (new object())");
            _canaryPassed = true;
        }

#if !UNITY_5_3_OR_NEWER
        /// <summary>CoreCLR only: exact bytes per call, for pinning a known allocation as a budget.</summary>
        public static long BytesPerCall(Action action)
        {
            for (var i = 0; i < WarmupIterations; i++) action();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < MeasuredIterations; i++) action();
            return (GC.GetAllocatedBytesForCurrentThread() - before) / MeasuredIterations;
        }
#endif
    }
}
