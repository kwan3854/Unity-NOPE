using System;
using System.Collections.Generic;
using System.Threading;
using NOPE.TestKit;
using NUnit.Framework;
#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
using UnityEngine.Profiling;
#endif

namespace NOPE.Tests.Suite.Kit
{
    /// <summary>
    /// The allocation assertion must fail where it should. It runs on every runtime: where the
    /// runtime cannot record allocations, these tests fail instead of every allocation test passing.
    /// </summary>
    public sealed class AllocAssertTests
    {
        private static object _sink;
        private static int _counter;
        private static List<int> _leak;

        [Test]
        public void Allocates_SeesAnAllocation()
        {
            AllocAssert.Allocates(() => _sink = new object(), "new object()");
            AllocAssert.Allocates(() => _sink = new byte[64], "new byte[64]");
            AllocAssert.EnsureMeasurementWorks();
        }

        [Test]
        public void Allocates_Fails_WhenNothingIsAllocated()
        {
            var e = Assert.Throws<AssertionException>(() => AllocAssert.Allocates(() => _counter++, "the counter"));

            Assert.AreEqual("the counter was expected to allocate, but no allocation was recorded", e.Message);
        }

        [Test]
        public void Zero_Passes_WhenNothingIsAllocated()
        {
            AllocAssert.Zero(() => _counter++, "the counter");
        }

        [Test]
        public void Zero_Fails_WhenSomethingIsAllocated()
        {
            var e = Assert.Throws<AssertionException>(() => AllocAssert.Zero(() => _sink = new object(), "new object()"));

            Assert.AreEqual("new object() allocated managed memory", e.Message);
        }

        [Test]
        public void TheDelegateIsWarmedUp_SoOneTimeCostsDoNotCount()
        {
            object cache = null;

            AllocAssert.Zero(() => cache = cache ?? new object(), "a value that is created once");

            Assert.IsNotNull(cache);
        }

        /// <summary>
        /// An allocation assertion is about the calling thread: .NET counts per thread, and Unity's recorder
        /// is created for the calling thread only. Nothing is repeated, so one sample of the other thread in
        /// any of these measurements fails the test. The other thread allocates while the assertions call their
        /// delegates (<see cref="Neighbour"/>). The test thread never waits for it: it measures until 100 measurements
        /// have each seen the other thread allocate (<see cref="ZeroAlongside"/>). A fixed 100 measurements could be
        /// over before the other thread ran (#185: 890 and 2,225 arrays in 2 of 42 CI jobs, against 17,000 to 104,000
        /// in the others; 3,145 once after its first array). Gate 7 bans threads in the suite
        /// (#179): the statement that creates this thread is on its allowlist, docs/testing/thread-hops.txt, with the
        /// one of the Unity-only test below.
        /// </summary>
        [Test]
        public void Zero_IsNotDisturbedByAnotherThreadThatAllocates()
        {
            var neighbour = new Neighbour();
            ThreadStart allocate = neighbour.Allocate;
            // The banned-API analyzer is off for this one statement only (docs/testing/thread-hops.txt, #179).
#pragma warning disable RS0030
            var other = new Thread(allocate);
#pragma warning restore RS0030
            other.IsBackground = true;
            other.Start();
            int measurements;
            try
            {
                measurements = ZeroAlongside(neighbour, () => other.IsAlive, MostInARow);
                Assert.IsFalse(AllocAssert.Measured(Count).Allocated);
                AllocAssert.Allocates(AllocateOne, "new object()");
                Assert.IsTrue(AllocAssert.Measured(AllocateOne).Allocated);
            }
            finally
            {
                neighbour.Stop();
                other.Join();
            }

            TestContext.Out.WriteLine("[alloc-assert] next to a thread that allocates: " + measurements
                + " measurements, 100 of them while the other thread allocated; " + neighbour);
        }

        /// <summary>A neighbour whose thread has ended fails <see cref="ZeroAlongside"/> at once (review of #227).</summary>
        [Test]
        public void ZeroAlongside_Fails_WhenTheOtherThreadHasEnded()
        {
            var e = Assert.Throws<AssertionException>(() => ZeroAlongside(new Neighbour(), () => false, MostInARow));

            Assert.AreEqual("the other thread has ended, after 0 measurements, 0 of them while it allocated; "
                + "the other thread allocated 0 arrays of 48 B, at most 1024 after each call of the test thread, and waited 0 times for the next call", e.Message);
        }

        /// <summary>A neighbour that never allocates fails <see cref="ZeroAlongside"/> after its most measurements in a row (review of #227).</summary>
        [Test]
        public void ZeroAlongside_Fails_WhenTheOtherThreadNeverAllocates()
        {
            var e = Assert.Throws<AssertionException>(() => ZeroAlongside(new Neighbour(), () => true, 200));

            Assert.AreEqual("the other thread allocated nothing in 200 measurements in a row, after 200 measurements, 0 of them while it allocated; "
                + "the other thread allocated 0 arrays of 48 B, at most 1024 after each call of the test thread, and waited 0 times for the next call", e.Message);
        }

        /// <summary>
        /// A neighbour that allocates only between two measurements, never during one, fails <see cref="ZeroAlongside"/>
        /// after ten times its most measurements in a row: the cap on all of them (review of #227).
        /// </summary>
        [Test]
        public void ZeroAlongside_Fails_WhenTheOtherThreadAllocatesOnlyBetweenTheMeasurements()
        {
            var neighbour = new Neighbour();
            var e = Assert.Throws<AssertionException>(() => ZeroAlongside(neighbour, () => neighbour.AllocateOneArray(), 200));

            Assert.AreEqual("the other thread allocated during only 0 of 2000 measurements; "
                + "the other thread allocated 2000 arrays of 48 B, at most 1024 after each call of the test thread, and waited 0 times for the next call", e.Message);
        }

#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
        /// <summary>
        /// The most measurements in a row of <see cref="ZeroAlongside"/> in the test while the other thread allocates
        /// nothing. With the recorder of Unity a measurement takes about 0.1 ms, and the test needed 100 to 369 in all in
        /// CI (#185); 100,000 in a row take 10 to 12 s (mutant run of the review of #227), far from NUnit's timeout.
        /// </summary>
        private const int MostInARow = 100000;
#else
        /// <summary>
        /// The most measurements in a row of <see cref="ZeroAlongside"/> in the test while the other thread allocates
        /// nothing. With <c>GC.GetAllocatedBytesForCurrentThread()</c> a measurement takes under 1 µs: 100,000 measurements
        /// in all were over in 70 ms in CI, next to test projects that ran at the same time, before the other thread had
        /// allocated during 100 of them (review of #227). Ten million in a row take seconds.
        /// </summary>
        private const int MostInARow = 10000000;
#endif

        /// <summary>
        /// Asserts <see cref="AllocAssert.Zero"/> on the counter until 100 measurements have each seen the other thread
        /// allocate, from before the assertion to after it, and returns how many it made. It fails, with what it saw and
        /// what the other thread did, instead of hanging the test until its timeout (review of #227): as soon as the
        /// other thread has ended (<paramref name="otherIsAlive"/>); when that thread allocated nothing during
        /// <paramref name="mostInARow"/> measurements in a row; and after ten times as many in all, when it allocates,
        /// but hardly ever during a measurement. It never waits; it only measures.
        /// </summary>
        private static int ZeroAlongside(Neighbour neighbour, Func<bool> otherIsAlive, int mostInARow)
        {
            var most = 10 * mostInARow;
            var measurements = 0;
            var alongside = 0;
            var inARow = 0;
            var last = neighbour.Arrays;
            while (alongside < 100)
            {
                if (measurements == most)
                {
                    throw new AssertionException("the other thread allocated during only " + alongside + " of " + most
                        + " measurements; " + neighbour);
                }

                if (inARow == mostInARow)
                {
                    throw new AssertionException("the other thread allocated nothing in " + mostInARow + " measurements in a row, after "
                        + measurements + " measurements, " + alongside + " of them while it allocated; " + neighbour);
                }

                if (!otherIsAlive())
                {
                    throw new AssertionException("the other thread has ended, after " + measurements + " measurements, "
                        + alongside + " of them while it allocated; " + neighbour);
                }

                var arrays = neighbour.Arrays;
                AllocAssert.Zero(Count, "the counter, next to a thread that allocates");
                measurements++;
                var after = neighbour.Arrays;
                if (after != arrays) alongside++;
                inARow = after == last ? inARow + 1 : 0;
                last = after;
            }

            return measurements;
        }

        /// <summary>
        /// The calls that the test thread has made of the delegates it measures: the pace of <see cref="Neighbour"/>.
        /// Only the test thread writes it, one more in every call (<see cref="Count"/>, <see cref="AllocateOne"/>).
        /// </summary>
        private static int _calls;

        /// <summary>The counter: allocates nothing. One more call for <see cref="Neighbour"/>.</summary>
        private static void Count()
        {
            _counter++;
            Volatile.Write(ref _calls, _calls + 1);
        }

        /// <summary>new object(). One more call for <see cref="Neighbour"/>.</summary>
        private static void AllocateOne()
        {
            _sink = new object();
            Volatile.Write(ref _calls, _calls + 1);
        }

        /// <summary>
        /// The other thread of the two tests that measure next to one (#185). After each call of the test thread that it
        /// sees (<see cref="_calls"/>), it allocates byte[48] after byte[48], at most <see cref="PerCall"/> of them, and
        /// then only yields its core until the next call. While the test thread calls the delegates of its measurements,
        /// the other thread therefore allocates all the time, also across the short steps between two measurements, where
        /// the filtered recorder of the census is switched on and off; when the test thread is held up (in a collection,
        /// waiting for the allocation lock, or not scheduled), the other thread stops within PerCall arrays. What it
        /// allocates is bounded by the calls of the test, never by how long the test thread is held up. Before #185 it
        /// allocated without a pause, and a test thread that was held up found ever more garbage and collections ahead of
        /// it: on the small heaps of the Mono editors of 2022.3 (20 MB) and 6000.6 (50 MB) the census took a median of
        /// 11 s and 15 s, up to 280 s, and failed at NUnit's timeout of 180 s. With 64 arrays instead of 1024 it was as
        /// fast, but the other thread stopped between two measurements, and in the Mono editors the filtered recorder
        /// then counted a foreign sample in hardly any of the 400 windows. The test thread never waits for this thread:
        /// it counts its calls, and reads how many arrays the other thread has allocated; nothing waits on time.
        /// </summary>
        private sealed class Neighbour
        {
            /// <summary>The most arrays that the other thread allocates per call of the test thread.</summary>
            public const int PerCall = 1024;

            /// <summary>The calls that the test thread had made when it created this neighbour.</summary>
            private readonly int _start;

            private int _stop;
            private long _arrays;
            private long _pauses;

            /// <summary>Created on the test thread, before the other thread starts: a call made meanwhile already counts.</summary>
            public Neighbour()
            {
                _start = Volatile.Read(ref _calls);
            }

            /// <summary>The body of the other thread, until <see cref="Stop"/>.</summary>
            public void Allocate()
            {
                object keep = null;
                var seen = _start;
                var left = 0;
                while (Volatile.Read(ref _stop) == 0)
                {
                    var calls = Volatile.Read(ref _calls);
                    if (calls != seen)
                    {
                        seen = calls;
                        left = PerCall;
                    }

                    if (left == 0)
                    {
                        Thread.Yield();
                        continue;
                    }

                    keep = new byte[48];
                    Volatile.Write(ref _arrays, _arrays + 1);
                    if (--left == 0) _pauses++;
                }

                GC.KeepAlive(keep);
            }

            /// <summary>The arrays that the other thread has allocated so far.</summary>
            public long Arrays => Volatile.Read(ref _arrays);

            /// <summary>
            /// One array of <see cref="Allocate"/>, on the calling thread, and true: the test of <see cref="ZeroAlongside"/>
            /// with a neighbour that allocates only between two measurements, without a second thread.
            /// </summary>
            public bool AllocateOneArray()
            {
                _sink = new byte[48];
                Volatile.Write(ref _arrays, _arrays + 1);
                return true;
            }

            public void Stop()
            {
                Volatile.Write(ref _stop, 1);
            }

            /// <summary>What the other thread did; read after it has ended, or by a test with no other thread.</summary>
            public override string ToString()
            {
                return "the other thread allocated " + _arrays + " arrays of 48 B, at most " + PerCall
                    + " after each call of the test thread, and waited " + _pauses + " times for the next call";
            }
        }

        // Allocations that do not happen in every call. A measurement that is repeated until one comes out
        // empty lets all of them pass (the review of PR #156 on #72); here each must fail on every runtime.

        /// <summary>
        /// A leak: every call adds to a static list, which allocates when it doubles (calls 1, 5, 9, 17, 33, 65,
        /// 129, ...). Three of those are among the measured calls, the 17th to the 80th.
        /// </summary>
        [Test]
        public void Zero_Fails_OnAStaticListThatGrows()
        {
            _leak = new List<int>();
            var e = Assert.Throws<AssertionException>(() => AllocAssert.Zero(() => _leak.Add(1), "a static list that grows"));
            Assert.AreEqual("a static list that grows allocated managed memory", e.Message);
            Assert.AreEqual(80, _leak.Count, "16 warm-up calls and 64 measured calls, once");

            _leak = new List<int>();
            var measured = AllocAssert.Measured(() => _leak.Add(1));
            Assert.IsTrue(measured.Allocated, measured.ToString());
            Report("a static list that grows", measured);

            _leak = new List<int>();
            Assert.Throws<AssertionException>(() => AllocAssert.Bytes(0, () => _leak.Add(1), "a static list that grows"));
            _leak = null;
        }

        /// <summary><c>List&lt;byte&gt;.Add(1)</c>: one byte per call, allocated in ever larger arrays at ever longer intervals.</summary>
        [Test]
        public void Zero_Fails_OnAnAmortisedAllocation()
        {
            var bytes = new List<byte>();
            var e = Assert.Throws<AssertionException>(() => AllocAssert.Zero(() => bytes.Add(1), "List<byte>.Add(1)"));
            Assert.AreEqual("List<byte>.Add(1) allocated managed memory", e.Message);
            Assert.AreEqual(80, bytes.Count, "16 warm-up calls and 64 measured calls, once");

            var again = new List<byte>();
            var measured = AllocAssert.Measured(() => again.Add(1));
            Assert.IsTrue(measured.Allocated, measured.ToString());
            Report("List<byte>.Add(1)", measured);

            var third = new List<byte>();
            Assert.Throws<AssertionException>(() => AllocAssert.Bytes(0, () => third.Add(1), "List<byte>.Add(1)"));
        }

        /// <summary>One allocation in every 75th call: the 75th call is one of the 64 measured ones.</summary>
        [Test]
        public void Zero_Fails_OnAnAllocationInEvery75thCall()
        {
            var calls = 0;
            Action every75th = () =>
            {
                if (++calls % 75 == 0) _sink = new object();
            };

            var e = Assert.Throws<AssertionException>(() => AllocAssert.Zero(every75th, "an allocation in every 75th call"));
            Assert.AreEqual("an allocation in every 75th call allocated managed memory", e.Message);
            Assert.AreEqual(80, calls, "16 warm-up calls and 64 measured calls, once");

            calls = 0;
            var measured = AllocAssert.Measured(every75th);
            Assert.IsTrue(measured.Allocated, measured.ToString());
            Report("an allocation in every 75th call", measured);

            calls = 0;
            Assert.Throws<AssertionException>(() => AllocAssert.Bytes(0, every75th, "an allocation in every 75th call"));
        }

        /// <summary>
        /// Every measured call counts: a single allocation fails the assertion wherever it falls among the 64
        /// measured calls, and only there (the 16th call is the last of the warm-up, an 81st is never made).
        /// </summary>
        [Test]
        public void Zero_Fails_ForOneAllocationInAnyOfTheMeasuredCalls()
        {
            Assert.AreEqual(16, AllocAssert.WarmupCalls);
            Assert.AreEqual(64, AllocAssert.MeasuredCalls);
            for (var number = 1; number <= 82; number++)
            {
                var measuredCall = number > AllocAssert.WarmupCalls && number <= AllocAssert.WarmupCalls + AllocAssert.MeasuredCalls;
                Assert.AreEqual(measuredCall, AllocatesInCall(number), "an allocation in call " + number);
            }
        }

        /// <summary>An allocation that happens at least once in any 64 calls in a row is seen, whatever its phase.</summary>
        [Test]
        public void Zero_Fails_ForAPeriodicAllocation_UpToThePeriodOfTheMeasuredCalls()
        {
            foreach (var period in new[] { 1, 2, 3, 7, 16, 33, 63, 64 })
            {
                for (var phase = 0; phase < period; phase += period < 8 ? 1 : period / 4)
                {
                    var calls = 0;
                    var allocated = AllocAssert.Measured(() =>
                    {
                        if (++calls % period == phase) _sink = new object();
                    }).Allocated;

                    Assert.IsTrue(allocated, "every " + period + " calls, phase " + phase);
                }
            }
        }

        private static bool AllocatesInCall(int number)
        {
            var calls = 0;
            return AllocAssert.Measured(() =>
            {
                if (++calls == number) _sink = new object();
            }).Allocated;
        }

        /// <summary>Into the output of the test, so that the result file of every run says what was measured there.</summary>
        private static void Report(string what, AllocMeasurement measured)
        {
            TestContext.Out.WriteLine("[alloc-assert] " + what + ": " + measured + " -> Zero fails");
        }

#if UNITY_5_3_OR_NEWER && !ENABLE_CORECLR
        /// <summary>
        /// Why AllocAssert does not measure with <c>Recorder.Get("GC.Alloc")</c> filtered to the thread, as
        /// Is.AllocatingGCMemory() of the Unity Test Framework does: while another thread allocates, that
        /// recorder sometimes counts one sample of the other thread. This test measures calls that allocate
        /// nothing both ways, alone and next to a thread that allocates while they are made (<see cref="Neighbour"/>),
        /// in alternating windows of the same <see cref="Busy"/> delegate (#163): nesting both recorders on the
        /// exact same calls would toggle Unity's process-wide <c>Recorder.Get("GC.Alloc")</c> thread filter around
        /// <see cref="AllocAssert"/>'s <c>ProfilerRecorder</c>, whereas alternating 800 windows against the same
        /// continuous <see cref="Neighbour"/> keeps both recorders independent while exposing both to the same
        /// background allocation pressure and GC cadence (and <see cref="Census"/> reports both overlap counts).
        /// It writes what each way counted into the output of the test, with the collections of each census and
        /// what the other thread allocated. It asserts what AllocAssert relies on (its recorder counts nothing in
        /// any window, and every allocation of the calling thread), and that the other thread allocated while
        /// AllocAssert measured, in at least one window: a neighbour that never ran, or ran only after the census,
        /// fails the test (review of #227). It only reports the filtered recorder: how often that one is wrong
        /// depends on the machine and on the moment. 800 windows since that review: with 400, the filtered
        /// recorder counted no foreign sample in 3 of 10 runs on 2022.3.
        /// </summary>
        [Test]
        [Category("UnityOnly")]
        public void NextToAThreadThatAllocates_TheRecorderOfAllocAssertCountsOnlyTheCallingThread()
        {
            const int windows = 800;
            var quiet = Census(windows, null, out _);

            var neighbour = new Neighbour();
            ThreadStart allocate = neighbour.Allocate;
            var other = new Thread(allocate); // on gate 7's allowlist, docs/testing/thread-hops.txt (#179); .NET does not compile this test
            other.IsBackground = true;
            other.Start();
            string disturbed;
            int alongside;
            try
            {
                disturbed = Census(windows, neighbour, out alongside);
            }
            finally
            {
                neighbour.Stop();
                other.Join();
            }

            if (alongside == 0)
            {
                Assert.Fail("the other thread allocated in none of the " + windows + " windows of AllocAssert; " + neighbour);
            }

            TestContext.Out.WriteLine("[alloc-census] Unity " + UnityEngine.Application.unityVersion + " "
#if ENABLE_IL2CPP
                + "IL2CPP"
#else
                + "Mono"
#endif
                + (UnityEngine.Application.isEditor ? " editor " : " player ") + UnityEngine.Application.platform
                + ", " + windows + " windows of " + AllocAssert.MeasuredCalls + " calls that allocate nothing");
            TestContext.Out.WriteLine("[alloc-census] no other thread of the test: " + quiet);
            TestContext.Out.WriteLine("[alloc-census] next to a thread that allocates: " + disturbed);
            TestContext.Out.WriteLine("[alloc-census] " + neighbour);
        }

        /// <summary>
        /// Asserts the recorder of AllocAssert; returns what the filtered recorder counted in alternating windows of
        /// the same <see cref="Busy"/> delegate (alternating rather than simultaneous so toggling
        /// <c>Recorder.FilterToCurrentThread()</c> / <c>CollectFromAllThreads()</c> does not interfere with
        /// <see cref="AllocAssert"/>'s <c>ProfilerRecorder</c>, #163).
        /// Next to a <paramref name="neighbour"/>, it also counts the windows of each recorder in which the other thread
        /// allocated, from before the measurement to after it (<paramref name="alongside"/> for AllocAssert's).
        /// </summary>
        private static string Census(int windows, Neighbour neighbour, out int alongside)
        {
            var foreign = 0;
            var most = 0;
            alongside = 0;
            var filteredAlongside = 0;
            var collections = GC.CollectionCount(0);
            for (var i = 0; i < windows; i++)
            {
                // Long enough for the other thread to allocate meanwhile, and nothing on the heap.
                var arrays = neighbour == null ? 0 : neighbour.Arrays;
                var measured = AllocAssert.Measured(Busy);
                if (measured.Allocated) Assert.Fail("window " + i + ": AllocAssert recorded " + measured + " for calls that allocate nothing");
                if (neighbour != null && neighbour.Arrays != arrays) alongside++;

                arrays = neighbour == null ? 0 : neighbour.Arrays;
                var samples = FilteredRecorderSamples(Busy);
                if (samples > 0) foreign++;
                if (samples > most) most = samples;
                if (neighbour != null && neighbour.Arrays != arrays) filteredAlongside++;

                if (!AllocAssert.Measured(AllocateOne).Allocated) Assert.Fail("window " + i + ": AllocAssert recorded nothing for new object()");
            }

            return "Recorder.Get(\"GC.Alloc\") filtered to the thread counted a sample in " + foreign + " of " + windows
                + " windows (at most " + most + " in one); AllocAssert in 0 of " + windows + "; "
                + (GC.CollectionCount(0) - collections) + " collections"
                + (neighbour == null ? "" : "; the other thread allocated in " + filteredAlongside + " of the filtered windows and "
                    + alongside + " of AllocAssert's");
        }

        /// <summary>A loop that allocates nothing. One more call for <see cref="Neighbour"/>.</summary>
        private static void Busy()
        {
            var sum = _counter;
            for (var i = 0; i < 400; i++) sum += i * sum;
            _counter = sum;
            Volatile.Write(ref _calls, _calls + 1);
        }

        /// <summary>The measurement of AllocatingGCMemoryConstraint (Unity Test Framework), over the same number of calls.</summary>
        private static int FilteredRecorderSamples(Action action)
        {
            var recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            try
            {
                for (var i = 0; i < AllocAssert.MeasuredCalls; i++) action();
            }
            finally
            {
                recorder.enabled = false;
                recorder.CollectFromAllThreads();
            }

            return recorder.sampleBlockCount;
        }
#endif

        [Test]
        public void Bytes_PassesOnZero_WhenNothingIsAllocated()
        {
            AllocAssert.Bytes(0, () => _counter++, "the counter");
        }

        [Test]
        public void Bytes_Fails_WhenLessIsAllocatedThanExpected()
        {
            var e = Assert.Throws<AssertionException>(() => AllocAssert.Bytes(24, () => _counter++, "the counter"));

            Assert.AreEqual("the counter allocated 0 B per call, expected 24 B per call", e.Message);
        }

        [Test]
        public void Bytes_Fails_WhenMoreIsAllocatedThanExpected()
        {
            var e = Assert.Throws<AssertionException>(() => AllocAssert.Bytes(0, () => _sink = new object(), "new object()"));

            StringAssert.StartsWith("new object() allocated ", e.Message);
            StringAssert.EndsWith(", expected 0 B per call", e.Message);
            StringAssert.DoesNotContain("allocated 0 B", e.Message);
        }

        [Test]
        public void Bytes_WarmsTheDelegateUp()
        {
            byte[] cache = null;

            AllocAssert.Bytes(0, () => cache = cache ?? new byte[4096], "a value that is created once");

            Assert.IsNotNull(cache);
        }

        [Test]
        public void Measured_ReportsNoAllocation_WhenNothingIsAllocated()
        {
            var measured = AllocAssert.Measured(() => _counter++);

            Assert.IsFalse(measured.Allocated);
            Assert.AreEqual(64, measured.Calls);
            Assert.AreEqual(AllocAssert.CountsBytes ? 0 : -1, measured.TotalBytes);
        }

        [Test]
        public void Measured_ReportsAnAllocation_WithItsBytesWhereTheRuntimeCountsThem()
        {
            var measured = AllocAssert.Measured(() => _sink = new object());

            Assert.IsTrue(measured.Allocated);
            Assert.AreEqual(64, measured.Calls);
            Assert.AreEqual(AllocAssert.CountsBytes, measured.TotalBytes > 0, measured.ToString());
            Assert.AreEqual(AllocAssert.CountsBytes, measured.HasBytes);
        }

        [Test]
        public void Measurement_WithBytes_PrintsThemPerCall()
        {
            var nothing = new AllocMeasurement(false, 0, 64);
            var even = new AllocMeasurement(true, 64 * 104, 64);
            var large = new AllocMeasurement(true, 64 * 1234567, 64);

            Assert.IsTrue(nothing.HasBytes);
            Assert.AreEqual(0, nothing.BytesPerCall);
            Assert.AreEqual("0 B per call", nothing.ToString());
            Assert.IsTrue(even.HasBytes);
            Assert.AreEqual(64 * 104, even.TotalBytes);
            Assert.AreEqual(104, even.BytesPerCall);
            Assert.AreEqual("104 B per call", even.ToString());
            Assert.AreEqual("1234567 B per call", large.ToString());
        }

        [Test]
        public void Measurement_WithBytesThatAreNotTheSameInEveryCall_PrintsTheTotal()
        {
            var uneven = new AllocMeasurement(true, 100, 64);
            var oneByteShort = new AllocMeasurement(true, 64 * 104 - 1, 64);

            Assert.IsTrue(uneven.HasBytes);
            Assert.AreEqual(-1, uneven.BytesPerCall);
            Assert.AreEqual("100 B in 64 calls", uneven.ToString());
            Assert.AreEqual(-1, oneByteShort.BytesPerCall);
            Assert.AreEqual("6655 B in 64 calls", oneByteShort.ToString());
        }

        [Test]
        public void Measurement_WithoutBytes_SaysWhetherSomethingWasAllocated()
        {
            var allocated = new AllocMeasurement(true, -1, 64);
            var nothing = new AllocMeasurement(false, -1, 64);

            Assert.IsFalse(allocated.HasBytes);
            Assert.IsTrue(allocated.Allocated);
            Assert.AreEqual(-1, allocated.BytesPerCall);
            Assert.AreEqual("allocations (bytes not counted)", allocated.ToString());
            Assert.IsFalse(nothing.HasBytes);
            Assert.IsFalse(nothing.Allocated);
            Assert.AreEqual(-1, nothing.BytesPerCall);
            Assert.AreEqual("no allocation", nothing.ToString());
        }

        /// <summary>
        /// Without compiler optimizations every async method allocates, so a zero-allocation test of
        /// asynchronous code is skipped there and names the issue that tracks the missing runner option.
        /// </summary>
        [Test]
        public void RequireOptimizedCode_SkipsExactlyWhenTheCodeIsNotOptimized()
        {
            IgnoreException skipped = null;
            try
            {
                AllocAssert.RequireOptimizedCode(75);
            }
            catch (IgnoreException e)
            {
                skipped = e;
            }

            Assert.AreEqual(AllocAssert.OptimizedCode, skipped == null);
            if (skipped != null)
            {
                Assert.AreEqual(
                    "C# was compiled without optimizations, so every async method allocates its state machine "
                    + "and this assertion cannot be checked here (#75).",
                    skipped.Message);
            }
        }

        /// <summary>OptimizedCode answers only what both of its probes say.</summary>
        [Test]
        public void OptimizedCode_IsWhatBothProbesSay()
        {
            Assert.IsTrue(AllocAssert.OptimizedWhenTheProbesAgree(true, true));
            Assert.IsFalse(AllocAssert.OptimizedWhenTheProbesAgree(false, false));
        }

        /// <summary>
        /// A probe that is wrong must not decide: when the measurement and the metadata disagree, the answer is
        /// an exception that fails the test, never "optimized" and never a skip.
        /// </summary>
        [Test]
        public void OptimizedCode_Throws_WhenItsProbesDisagree()
        {
            var nothingRecorded = Assert.Throws<AssertionException>(() => AllocAssert.OptimizedWhenTheProbesAgree(true, false));
            var optimizedButAllocates = Assert.Throws<AssertionException>(() => AllocAssert.OptimizedWhenTheProbesAgree(false, true));

            Assert.AreEqual(
                "AllocAssert.OptimizedCode: the two probes disagree. The async probe allocates nothing, and its state "
                + "machine is a class (C# without optimizations). Whether the code is optimized is not known, so nothing "
                + "that depends on it may pass.",
                nothingRecorded.Message);
            Assert.AreEqual(
                "AllocAssert.OptimizedCode: the two probes disagree. The async probe allocates, and its state machine "
                + "is a struct (optimized C#). Whether the code is optimized is not known, so nothing that depends on it "
                + "may pass.",
                optimizedButAllocates.Message);
        }

        [Test]
        public void StateMachineIsAStruct_Throws_ForAMethodWithoutAStateMachine()
        {
            Action notAsync = NotAsync;

            var e = Assert.Throws<AssertionException>(() => AllocAssert.StateMachineIsAStruct(notAsync));

            Assert.AreEqual(
                "AllocAssert.OptimizedCode: NotAsync has no AsyncStateMachineAttribute, so how it was compiled is not known.",
                e.Message);
        }

        private static void NotAsync()
        {
            _counter++;
        }

#if !UNITY_5_3_OR_NEWER
        [Test]
        [Category("DotnetOnly")]
        public void BytesPerCall_IsExactOnDotNet()
        {
            Assert.AreEqual(0, AllocAssert.BytesPerCall(() => _counter++));
            Assert.AreEqual(IntPtr.Size * 3, AllocAssert.BytesPerCall(() => _sink = new object()), "an object without fields: header, method table, padding");
            Assert.AreEqual(2 * IntPtr.Size * 3, AllocAssert.BytesPerCall(() =>
            {
                _sink = new object();
                _sink = new object();
            }));
        }

        [Test]
        [Category("DotnetOnly")]
        public void BytesPerCall_WarmsTheDelegateUp()
        {
            byte[] cache = null;

            Assert.AreEqual(0, AllocAssert.BytesPerCall(() => cache = cache ?? new byte[4096]), "a value that is created once");
        }

        [Test]
        [Category("DotnetOnly")]
        public void CountsBytes_IsTrueOnDotNet()
        {
            Assert.IsTrue(AllocAssert.CountsBytes);
        }

        [Test]
        [Category("DotnetOnly")]
        public void Bytes_IsExactToTheByteOnDotNet()
        {
            var size = IntPtr.Size * 3;

            AllocAssert.Bytes(size, () => _sink = new object(), "new object()");
            var oneMore = Assert.Throws<AssertionException>(() => AllocAssert.Bytes(size + 1, () => _sink = new object(), "new object()"));
            var oneLess = Assert.Throws<AssertionException>(() => AllocAssert.Bytes(size - 1, () => _sink = new object(), "new object()"));

            Assert.AreEqual("new object() allocated 24 B per call, expected 25 B per call", oneMore.Message);
            Assert.AreEqual("new object() allocated 24 B per call, expected 23 B per call", oneLess.Message);
        }

        /// <summary>One allocation in the 64 measured calls (the 16 warm-up calls come first): no whole number per call fits.</summary>
        [Test]
        [Category("DotnetOnly")]
        public void Bytes_Fails_WhenOnlySomeCallsAllocate()
        {
            var calls = 0;
            Action sometimes = () =>
            {
                if (++calls == 40) _sink = new object();
            };

            var e = Assert.Throws<AssertionException>(() => AllocAssert.Bytes(0, sometimes, "one call in 64"));

            Assert.AreEqual("one call in 64 allocated 24 B in 64 calls, expected 0 B per call", e.Message);
        }

        [Test]
        [Category("DotnetOnly")]
        public void Measured_IsExactOnDotNet()
        {
            var nothing = AllocAssert.Measured(() => _counter++);
            var anObject = AllocAssert.Measured(() => _sink = new object());

            Assert.AreEqual(0, nothing.TotalBytes);
            Assert.AreEqual("0 B per call", nothing.ToString());
            Assert.AreEqual(64 * 24, anObject.TotalBytes);
            Assert.AreEqual(24, anObject.BytesPerCall);
            Assert.AreEqual("24 B per call", anObject.ToString());
        }

        /// <summary>
        /// OptimizedCode measures what the compiler did; the assembly says what it was told. On .NET
        /// the two must agree (Release: optimized, Debug: not).
        /// </summary>
        [Test]
        [Category("DotnetOnly")]
        public void OptimizedCode_AgreesWithTheCompilerOptionsOfTheKit()
        {
            var debuggable = (System.Diagnostics.DebuggableAttribute)Attribute.GetCustomAttribute(
                typeof(AllocAssert).Assembly, typeof(System.Diagnostics.DebuggableAttribute));
            var optimized = debuggable == null || !debuggable.IsJITOptimizerDisabled;

            Assert.AreEqual(optimized, AllocAssert.OptimizedCode);
        }
#endif
    }
}
