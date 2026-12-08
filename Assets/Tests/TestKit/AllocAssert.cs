using System;
using System.Globalization;
using System.Threading.Tasks;
using NUnit.Framework;
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
using Unity.Profiling;
using UnityEngine.Profiling;
#endif

namespace NOPE.TestKit
{
    /// <summary>
    /// What a delegate allocated during the measured calls of <see cref="AllocAssert"/> (64 calls after
    /// 16 warm-up calls).
    /// </summary>
    public readonly struct AllocMeasurement
    {
        public AllocMeasurement(bool allocated, long totalBytes, int calls)
        {
            Allocated = allocated;
            TotalBytes = totalBytes;
            Calls = calls;
        }

        /// <summary>True when at least one allocation was recorded in the measured calls.</summary>
        public bool Allocated { get; }

        /// <summary>The bytes of all measured calls together; -1 where the runtime records allocations but not their size.</summary>
        public long TotalBytes { get; }

        /// <summary>The number of measured calls.</summary>
        public int Calls { get; }

        public bool HasBytes => TotalBytes >= 0;

        /// <summary>
        /// The bytes of one call; -1 when the runtime does not count bytes, or when the total is not a
        /// whole number of bytes per call (an allocation that does not happen in every call).
        /// </summary>
        public long BytesPerCall => HasBytes && TotalBytes % Calls == 0 ? TotalBytes / Calls : -1;

        /// <summary>"0 B per call", "104 B per call", "100 B in 64 calls", or without a byte count "no allocation" / "allocations (bytes not counted)".</summary>
        public override string ToString()
        {
            if (!HasBytes) return Allocated ? "allocations (bytes not counted)" : "no allocation";
            var perCall = BytesPerCall;
            return perCall >= 0
                ? perCall.ToString(CultureInfo.InvariantCulture) + " B per call"
                : TotalBytes.ToString(CultureInfo.InvariantCulture) + " B in " + Calls.ToString(CultureInfo.InvariantCulture) + " calls";
        }
    }

    /// <summary>
    /// Asserts what a delegate allocates on the managed heap, with the measurement each runtime offers:
    /// .NET, and Unity 7 on CoreCLR: GC.GetAllocatedBytesForCurrentThread, exact to the byte;
    /// Unity on Mono and IL2CPP: the GC.Alloc recorder of the profiler, filtered to the calling thread as
    /// Is.AllocatingGCMemory() of the Unity Test Framework does, and for the size the profiler counter
    /// "GC Allocated In Frame", which counts the allocations of every thread. Both need the profiler: the
    /// editor or a development player.
    /// The delegate is warmed up first, so one-time costs (JIT, static lambda caches, pools) do not count.
    /// </summary>
    public static class AllocAssert
    {
        private const int WarmupIterations = 16;
        private const int MeasuredIterations = 64;
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR

        // The recorder is filtered to the calling thread, but while another thread allocates, one of its samples is
        // sometimes counted here: measured in the 6000.0 editor next to a thread that allocates all the time, one
        // sample in up to 11% of the measurements, sometimes in most measurements of a millisecond. A measurement
        // with fewer samples than calls is therefore repeated, up to this many times, until one has no sample (the
        // calls allocate nothing) or at least one per call (they allocate).
        private const int SettlingMeasurements = 24;

        // The byte counter counts every thread: the bytes of calls that allocate are the smallest of this many.
        private const int ByteMeasurements = 3;
#endif

        private static object _canarySink;
        private static int _intSink;
        private static bool _canaryPassed;
        private static bool? _optimizedCode;
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
        private static bool? _countsBytes;
#endif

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

        /// <summary>
        /// True when this runtime counts the bytes of an allocation, so that <see cref="Bytes"/> can be
        /// checked: always on .NET and on Unity's CoreCLR; on Unity's Mono and IL2CPP where the byte counter
        /// is valid and sees the canary.
        /// </summary>
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
        public static bool CountsBytes
        {
            get
            {
                if (_countsBytes == null) _countsBytes = MeasureCore(AllocateCanary).TotalBytes > 0;
                return _countsBytes.Value;
            }
        }
#else
        public static bool CountsBytes => true;
#endif

        public static void Zero(Action action, string what)
        {
            EnsureMeasurementWorks();
            if (Measure(action)) throw new AssertionException(what + " allocated managed memory");
        }

        /// <summary>
        /// The measured calls together allocate exactly <paramref name="expected"/> bytes times their
        /// number: one byte more or less in a call fails, and so does an allocation that only some of the
        /// calls make. Fails on a runtime that does not count bytes (<see cref="CountsBytes"/>): a budget
        /// that cannot be checked must not pass.
        /// </summary>
        public static void Bytes(long expected, Action action, string what)
        {
            EnsureMeasurementWorks();
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
            if (!CountsBytes)
            {
                throw new AssertionException(
                    what + ": this runtime does not count allocated bytes, so " + Number(expected) + " B per call cannot be checked");
            }
#endif

            var measured = Measured(action);
            if (measured.TotalBytes != expected * measured.Calls)
            {
                throw new AssertionException(what + " allocated " + measured + ", expected " + Number(expected) + " B per call");
            }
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
            Allocates(AllocateCanary, "the canary (new object())");
            _canaryPassed = true;
        }

        /// <summary>
        /// What the delegate allocates, for recording a baseline. The canary runs first, so that a runtime
        /// that records nothing fails here instead of reporting zero. On Unity's Mono and IL2CPP the byte
        /// counter counts every thread: zero is reported when the calling thread recorded no allocation,
        /// and otherwise the smallest of several measurements.
        /// </summary>
        public static AllocMeasurement Measured(Action action)
        {
            EnsureMeasurementWorks();
            return MeasureSettled(action);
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
            var measured = MeasureCore(action);
            return measured.TotalBytes / measured.Calls;
        }
#endif

        /// <summary>True when the measured calls allocated.</summary>
        private static bool Measure(Action action)
        {
            return MeasureSettled(action).Allocated;
        }

#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
        /// <summary>
        /// Unity's Mono and IL2CPP: the profiler also sees the other threads (see <see cref="SettlingMeasurements"/>
        /// and <see cref="ByteMeasurements"/>). Calls that allocate only now and then leave fewer samples than calls
        /// in every measurement: that is "allocated".
        /// </summary>
        private static AllocMeasurement MeasureSettled(Action action)
        {
            var measured = MeasureCore(action, out var samples);
            for (var i = 1; i < SettlingMeasurements && samples > 0 && samples < MeasuredIterations; i++)
            {
                measured = MeasureCore(action, out samples);
            }

            // What the byte counter saw while the calling thread allocated nothing came from another thread.
            if (samples == 0) return new AllocMeasurement(false, measured.HasBytes ? 0 : -1, measured.Calls);

            for (var i = 1; i < ByteMeasurements && measured.HasBytes; i++)
            {
                var again = MeasureCore(action, out var samplesAgain);
                if (samplesAgain > 0 && again.HasBytes && again.TotalBytes < measured.TotalBytes) measured = again;
            }

            return measured;
        }

        private static AllocMeasurement MeasureCore(Action action)
        {
            return MeasureCore(action, out _);
        }

        /// <summary><paramref name="samples"/>: the allocations the recorder counted for the calling thread.</summary>
        private static AllocMeasurement MeasureCore(Action action, out int samples)
        {
            for (var i = 0; i < WarmupIterations; i++) action();

            // The bytes are read inside the same calls from a profiler counter, which is not valid in a
            // non-development player. The recorder is used the way AllocatingGCMemoryConstraint uses it.
            long bytes = -1;
            using (var counter = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                var counted = counter.Valid;
                var recorder = Recorder.Get("GC.Alloc");
                recorder.enabled = false;
#if !UNITY_WEBGL
                recorder.FilterToCurrentThread();
#endif
                recorder.enabled = true;
                try
                {
                    var before = counted ? counter.CurrentValue : 0;
                    for (var i = 0; i < MeasuredIterations; i++) action();
                    if (counted) bytes = counter.CurrentValue - before;
                }
                finally
                {
                    recorder.enabled = false;
#if !UNITY_WEBGL
                    recorder.CollectFromAllThreads();
#endif
                }

                samples = recorder.sampleBlockCount;
                return new AllocMeasurement(samples > 0, bytes, MeasuredIterations);
            }
        }
#else
        /// <summary>.NET, and Unity 7 on CoreCLR: one measurement, exact.</summary>
        private static AllocMeasurement MeasureSettled(Action action)
        {
            return MeasureCore(action);
        }

        private static AllocMeasurement MeasureCore(Action action)
        {
            for (var i = 0; i < WarmupIterations; i++) action();

            // The counter of the calling thread (in Unity with or without the profiler). Never under IL2CPP, where
            // the call aborts the player; on Unity's Mono it always returns 0.
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < MeasuredIterations; i++) action();
            var total = GC.GetAllocatedBytesForCurrentThread() - before;
            return new AllocMeasurement(total > 0, total, MeasuredIterations);
        }
#endif

        private static void AllocateCanary()
        {
            _canarySink = new object();
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static async ValueTask<int> CompletesSynchronously()
        {
            await default(ValueTask);
            return 1;
        }
    }
}
