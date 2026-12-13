using System;
using NUnit.Framework;
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
using System.Collections.Generic;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
#endif

namespace Coexistence.Tests.R3
{
    /// <summary>
    /// Self-contained zero-allocation assertion helper for the R3 adapter tests, mirroring
    /// <c>NOPE.TestKit.AllocAssert</c>: <see cref="GC.GetAllocatedBytesForCurrentThread"/> on .NET / CoreCLR
    /// and a current-thread <c>GC.Alloc</c> <c>ProfilerRecorder</c> with a positive canary on Unity Mono / IL2CPP.
    /// </summary>
    internal static class R3AllocAssert
    {
        private const int WarmupCalls = 16;
        private const int MeasuredCalls = 64;

        private static object _canarySink;
        private static bool _canaryPassed;
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
        private const int SampleCapacity = 4096;
        private static ProfilerRecorderHandle _gcAlloc;
        private static bool _gcAllocSearched;
#endif

        public static void Zero(Action action, string what)
        {
            EnsureMeasurementWorks();
            var bytes = Measure(action, out var allocated);
            if (allocated)
            {
                var detail = bytes >= 0 ? $" ({bytes} B across {MeasuredCalls} calls)" : string.Empty;
                throw new AssertionException(what + " allocated managed memory" + detail);
            }
        }

        public static void Allocates(Action action, string what)
        {
            Measure(action, out var allocated);
            if (!allocated)
            {
                throw new AssertionException(what + " was expected to allocate, but no allocation was recorded");
            }
        }

        private static void EnsureMeasurementWorks()
        {
            if (_canaryPassed) return;
            Allocates(AllocateCanary, "the canary (new object())");
            _canaryPassed = true;
        }

        private static void AllocateCanary()
        {
            _canarySink = new object();
        }

#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
        private static long Measure(Action action, out bool allocated)
        {
            for (var i = 0; i < WarmupCalls; i++) action();

            var marker = GcAllocMarker();
            if (!marker.Valid)
            {
                for (var i = 0; i < MeasuredCalls; i++) action();
                allocated = false;
                return -1;
            }

            using (var allocations = new ProfilerRecorder(marker, SampleCapacity, ProfilerRecorderOptions.CollectOnlyOnCurrentThread))
            {
                if (!allocations.Valid)
                {
                    for (var i = 0; i < MeasuredCalls; i++) action();
                    allocated = false;
                    return -1;
                }

                allocations.Start();
                try
                {
                    for (var i = 0; i < MeasuredCalls; i++) action();
                }
                finally
                {
                    allocations.Stop();
                }

                allocated = allocations.Count > 0;
                return -1;
            }
        }

        private static ProfilerRecorderHandle GcAllocMarker()
        {
            if (_gcAllocSearched) return _gcAlloc;

            var available = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(available);
            foreach (var handle in available)
            {
                if (ProfilerRecorderHandle.GetDescription(handle).Name != "GC.Alloc") continue;
                _gcAlloc = handle;
                break;
            }

            _gcAllocSearched = true;
            return _gcAlloc;
        }
#else
        private static long Measure(Action action, out bool allocated)
        {
            for (var i = 0; i < WarmupCalls; i++) action();

            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < MeasuredCalls; i++) action();
            var total = GC.GetAllocatedBytesForCurrentThread() - before;
            allocated = total > 0;
            return total;
        }
#endif
    }
}
