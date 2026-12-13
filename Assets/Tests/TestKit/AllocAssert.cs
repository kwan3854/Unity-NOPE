using System;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using NUnit.Framework;
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
using System.Collections.Generic;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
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
    /// Asserts what a delegate allocates on the managed heap, with the measurement each runtime offers.
    ///
    /// One measurement on every runtime: <see cref="WarmupCalls"/> calls that are not measured (JIT, static
    /// lambda caches, pools), then <see cref="MeasuredCalls"/> calls in a row that are, with a counter of the
    /// calling thread only. Every measured call counts: no measurement is repeated, discarded or averaged, so
    /// one allocation anywhere in the measured calls is "allocated". What that covers: an allocation that
    /// happens at least once in any 64 calls in a row is always seen; a rarer one (every 75th call, a list that
    /// doubles) is seen when one of its allocations falls into the 17th to 80th call of the delegate, and a
    /// test that needs more must make more calls inside its delegate.
    ///
    /// .NET, and Unity 7 on CoreCLR: GC.GetAllocatedBytesForCurrentThread, exact to the byte.
    /// Unity on Mono and IL2CPP: a ProfilerRecorder on the marker GC.Alloc with CollectOnlyOnCurrentThread,
    /// which records one sample per allocation of the thread that created it and nothing of other threads.
    /// The size comes from the profiler counter "GC Allocated In Frame", which counts every thread: where the
    /// calling thread recorded an allocation, the bytes are the smallest of <c>ByteWindows</c> (3)
    /// measurements and can still contain what another thread allocated meanwhile. Both need the profiler:
    /// the editor or a development player; elsewhere the canary fails.
    ///
    /// Not used: Recorder.Get("GC.Alloc") with FilterToCurrentThread, the measurement behind
    /// Is.AllocatingGCMemory() of the Unity Test Framework. While another thread allocates, it sometimes counts
    /// samples of that thread: measured in 6000.0.85f2 next to a thread that allocates without a pause, in up
    /// to 20% of the measurements of 64 calls, up to three samples on Mono and up to five in an IL2CPP player;
    /// none while no other thread allocates. An assertion built on it has to tolerate or repeat, and then
    /// lets allocations pass that do not happen in every call. The recorder used here counted no foreign
    /// sample in the same runs (docs/testing/test-architecture.md, section 8), and AllocAssertTests compares
    /// the two in every Unity run on Mono and IL2CPP.
    /// </summary>
    public static class AllocAssert
    {
        /// <summary>Calls before the measurement; not measured.</summary>
        public const int WarmupCalls = 16;

        /// <summary>The measured calls: one window, made once, right after the warm-up.</summary>
        public const int MeasuredCalls = 64;
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR

        /// <summary>
        /// Unity's Mono and IL2CPP, for the bytes that <see cref="Measured"/> reports and <see cref="Bytes"/>
        /// compares: the byte counter counts every thread, so calls that allocate are measured this many times
        /// in a row and the smallest total is reported. Whether the calls allocate is decided by the first of
        /// them alone, and <see cref="Zero"/> and <see cref="Allocates"/> make no other.
        /// </summary>
        public const int ByteWindows = 3;

        // One sample per allocation. More allocations than this in the measured calls are still "allocated".
        private const int SampleCapacity = 4096;
#endif

        private static object _canarySink;
        private static int _intSink;
        private static bool _canaryPassed;
        private static bool? _optimizedCode;
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
        private static bool? _countsBytes;
        private static ProfilerRecorderHandle _gcAlloc;
        private static bool _gcAllocSearched;
#endif

        /// <summary>
        /// False when the C# compiler ran without optimizations (a Debug build, or the Unity editor and
        /// test players by default). Every <c>async</c> method then allocates its state machine, also
        /// when it completes synchronously, so a zero-allocation assertion on asynchronous code says
        /// nothing about the library.
        ///
        /// Two probes that do not depend on each other must agree, and the canary runs first; otherwise this
        /// throws, so a run can never take "not checked" for "optimized":
        /// the measurement (an <c>async</c> method that completes synchronously allocates nothing), and the
        /// metadata (the compiler made its state machine a struct; without optimizations it is a class).
        /// A runtime that records no allocation fails at the canary instead of looking optimized.
        /// </summary>
        public static bool OptimizedCode
        {
            get
            {
                if (_optimizedCode != null) return _optimizedCode.Value;

                EnsureMeasurementWorks();
                Func<ValueTask<int>> probe = CompletesSynchronously;
                _optimizedCode = OptimizedWhenTheProbesAgree(
                    !Measure(() => _intSink = CompletesSynchronously().Result),
                    StateMachineIsAStruct(probe));
                return _optimizedCode.Value;
            }
        }

        /// <summary>
        /// The answer of <see cref="OptimizedCode"/> from its two probes: what both say, or an exception when
        /// they disagree, because then it is not known whether the code is optimized. Public for the kit's
        /// self-tests: a healthy runtime never produces the disagreement.
        /// </summary>
        public static bool OptimizedWhenTheProbesAgree(bool allocatesNothing, bool stateMachineIsAStruct)
        {
            if (allocatesNothing == stateMachineIsAStruct) return allocatesNothing;

            throw new AssertionException(
                "AllocAssert.OptimizedCode: the two probes disagree. The async probe "
                + (allocatesNothing ? "allocates nothing" : "allocates") + ", and its state machine is a "
                + (stateMachineIsAStruct ? "struct (optimized C#)" : "class (C# without optimizations)")
                + ". Whether the code is optimized is not known, so nothing that depends on it may pass.");
        }

        /// <summary>
        /// What the compiler did with an <c>async</c> method: with optimizations its state machine is a struct,
        /// without them a class. Throws for a method whose metadata names no state machine, where it is not
        /// known. Public for the kit's self-tests.
        /// </summary>
        public static bool StateMachineIsAStruct(Delegate asyncMethod)
        {
            var attribute = asyncMethod.Method.GetCustomAttribute<AsyncStateMachineAttribute>();
            if (attribute == null || attribute.StateMachineType == null)
            {
                throw new AssertionException(
                    "AllocAssert.OptimizedCode: " + asyncMethod.Method.Name
                    + " has no AsyncStateMachineAttribute, so how it was compiled is not known.");
            }

            return attribute.StateMachineType.IsValueType;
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
                if (_countsBytes == null) _countsBytes = MeasureOnce(AllocateCanary).TotalBytes > 0;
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
        /// that cannot be checked must not pass. On Unity's Mono and IL2CPP only zero is exact: the bytes of
        /// calls that allocate can contain what another thread allocated meanwhile.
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
        /// and otherwise the smallest of <c>ByteWindows</c> measurements.
        /// </summary>
        public static AllocMeasurement Measured(Action action)
        {
            EnsureMeasurementWorks();
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
            var measured = MeasureOnce(action, out var samples);
            if (samples == 0 || !measured.HasBytes) return measured;

            // The calls allocate: the same calls again, for a byte count with less of the other threads in it.
            // Only a window with the same number of samples (the same allocations) can replace the number.
            var bytes = measured.TotalBytes;
            for (var i = 1; i < ByteWindows; i++)
            {
                var samplesAgain = MeasureWindow(action, out var bytesAgain);
                if (samplesAgain == samples && bytesAgain >= 0 && bytesAgain < bytes) bytes = bytesAgain;
            }

            return new AllocMeasurement(true, bytes, MeasuredCalls);
#else
            return MeasureOnce(action);
#endif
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
            var measured = MeasureOnce(action);
            return measured.TotalBytes / measured.Calls;
        }
#endif

        /// <summary>True when the measured calls allocated.</summary>
        private static bool Measure(Action action)
        {
            return MeasureOnce(action).Allocated;
        }

#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
        /// <summary>
        /// Unity's Mono and IL2CPP. The warm-up, then the measured calls: whether they allocated is what the
        /// recorder of the calling thread counted in them, and nothing else.
        /// </summary>
        private static AllocMeasurement MeasureOnce(Action action)
        {
            return MeasureOnce(action, out _);
        }

        /// <summary><paramref name="samples"/>: the allocations of the calling thread in the measured calls.</summary>
        private static AllocMeasurement MeasureOnce(Action action, out int samples)
        {
            for (var i = 0; i < WarmupCalls; i++) action();

            samples = MeasureWindow(action, out var bytes);

            // What the byte counter saw while the calling thread allocated nothing came from another thread:
            // "GC Allocated In Frame" counts every thread, but Allocated and zero-allocation assertions rely
            // solely on the current-thread GC.Alloc sample recorder (`samples == 0` forces Allocated=false and
            // TotalBytes=0), so cross-thread bytes cannot flake zero-allocation cases (verified 10/10 clean on
            // Unity 6000.0 Awaitable Mono CI runs, #163).
            return samples == 0
                ? new AllocMeasurement(false, bytes < 0 ? -1 : 0, MeasuredCalls)
                : new AllocMeasurement(true, bytes, MeasuredCalls);
        }

        /// <summary>
        /// The measured calls, without a warm-up. Returns the allocations of the calling thread in them (one
        /// sample each, at most <see cref="SampleCapacity"/>); 0 also where the recorder is not available (a
        /// non-development player), which the canary turns into a failure.
        /// <paramref name="bytes"/>: what every thread allocated meanwhile; -1 where the counter is not valid.
        /// </summary>
        private static int MeasureWindow(Action action, out long bytes)
        {
            bytes = -1;
            var marker = GcAllocMarker();
            if (!marker.Valid)
            {
                for (var i = 0; i < MeasuredCalls; i++) action();
                return 0;
            }

            // Created here, on the calling thread: CollectOnlyOnCurrentThread means the thread that creates the
            // recorder. Without SumAllSamplesInFrame every sample is kept on its own, so Count is their number.
            using (var counter = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
            using (var allocations = new ProfilerRecorder(marker, SampleCapacity, ProfilerRecorderOptions.CollectOnlyOnCurrentThread))
            {
                if (!allocations.Valid)
                {
                    for (var i = 0; i < MeasuredCalls; i++) action();
                    return 0;
                }

                var counted = counter.Valid;
                var before = counted ? counter.CurrentValue : 0;
                allocations.Start();
                try
                {
                    for (var i = 0; i < MeasuredCalls; i++) action();
                }
                finally
                {
                    allocations.Stop();
                }

                if (counted) bytes = counter.CurrentValue - before;
                return allocations.Count;
            }
        }

        /// <summary>The marker of managed allocations; not valid where the profiler has none (then nothing is recorded).</summary>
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
        /// <summary>
        /// .NET, and Unity 7 on CoreCLR: the warm-up, then the measured calls, counted by the counter of the
        /// calling thread (in Unity with or without the profiler). Never under IL2CPP, where the call aborts
        /// the player; on Unity's Mono it always returns 0.
        /// </summary>
        private static AllocMeasurement MeasureOnce(Action action)
        {
            for (var i = 0; i < WarmupCalls; i++) action();

            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < MeasuredCalls; i++) action();
            var total = GC.GetAllocatedBytesForCurrentThread() - before;
            return new AllocMeasurement(total > 0, total, MeasuredCalls);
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
