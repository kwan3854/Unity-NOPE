// The frame-sliced mode of the regression players (-regressionFrames <operations per frame>, #202 and #86 phase 2): the
// verify and mixed passes of PlayerMain, with the player loop running between slices of work instead of one tight loop
// inside one frame.
//
// Why (positioning.md 8.2, trap 2): on IL2CPP, UniTask returns its pooled async-method runners from the player loop
// (PlayerLoopHelper.AddContinuation at LastPostLateUpdate, under #if ENABLE_IL2CPP in its StateMachineRunner.cs), not
// at once. In one frame the pool is never refilled, so every async method that really suspends rents a new runner and
// the continuation queue grows with every operation: a cost no game pays, since a game spreads its work over frames.
// Here every slice of a row runs in a frame of its own: at most <operations per frame> operations (at least one call),
// then the frame ends, the player loop runs, and the runners rented in the slice go back to the pool.
//
// The passes are those of the tight loop, slice by slice:
// - verify: the checksum call, the same warm-up (100 ms of slices per row, then 50 ms), and the two allocation
//   measurements over the same number of operations, each after 16 frames of slices (so that the pools hold what one
//   slice needs) and a full collection. Heap growth is read across the frames of the measurement, so the player loop's
//   own work between the slices counts too: rows that rent nothing (A1, A4) are the control.
//   Then heap growth per operation with automatic collection off (#86 phase 2b): see GcOff below. The tight loop has no
//   such measurement.
// - mixed: MixedRunner's plan (Harness/MixedRunner.cs): a first warm-up sweep in the run's order, a pause, a second
//   sweep that sizes the rounds, a pause, then the rounds, every row once per round in the run's order, and the same
//   calibration loop last. A round of a row is as many slices as make its RoundTargetMs; only the slices are timed,
//   not the frames between them. The pauses let frames run instead of sleeping the main thread.
//
// The files are those of the tight loop, with "frame_slice_ops" added, and in verify files the GcOff fields
// ("gc_off_*" on every row, "gc_off" and "gc_off_calibration" beside the rows); tools/players.py run --frames passes the
// option and records it. Without -regressionFrames nothing here runs, and the players behave as before.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using NOPE.Regression.Harness;
using UnityEngine;
using UnityEngine.Scripting;
using Debug = UnityEngine.Debug;

namespace NOPE.Regression.Player
{
    internal static class FrameSliced
    {
        /// <summary>Frames of slices before each allocation measurement, as the tight loop's 16 calls.</summary>
        private const int AllocWarmupFrames = 16;

        /// <summary>GcOff: the most operations of each of its two phases (fewer for an exceptional row, whose allocation
        /// measurement runs fewer).</summary>
        internal const int GcOffOps = 65536;

        /// <summary>GcOff: a phase also ends once the heap has grown this much, so that a row that allocates a lot does
        /// not grow the heap without bound while nothing collects.</summary>
        internal const long GcOffBytes = 16L << 20;

        private static int s_sink;
        private static uint s_calibration = 2463534242u;

        /// <summary>Calls of <paramref name="c"/> per slice: the operations per frame, in whole calls, at least one.</summary>
        internal static int CallsPerSlice(ScenarioCase c, int opsPerFrame)
        {
            return Math.Max(1, opsPerFrame / c.OpsPerInvoke);
        }

        /// <summary>Starts <paramref name="work"/> on a host object; when it ends, writes its text to the output file and
        /// quits the player (exit 0), or logs the exception and quits with 1, a few frames later (PlayerExit.cs).</summary>
        internal static void Start(IEnumerator work, Func<string> text, Action<string> save)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var host = new GameObject("NOPE.Regression.Player (frame-sliced)").AddComponent<Host>();
            UnityEngine.Object.DontDestroyOnLoad(host.gameObject);
            host.StartCoroutine(host.Drive(work, text, save));
        }

        private sealed class Host : MonoBehaviour
        {
            internal IEnumerator Drive(IEnumerator work, Func<string> text, Action<string> save)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                // The browser's counterpart of vSync off and no target frame rate (WebGLHost.cs), from the first frame:
                // Unity starts the page's main loop at the display's rate after OnLoad, which called Start, and would
                // undo a call made before.
                yield return null;
                WebGLHost.UncappedFrames();
#endif
                while (true)
                {
                    bool more;
                    try
                    {
                        more = work.MoveNext();
                    }
                    catch (Exception e)
                    {
                        Fail(e);
                        yield break;
                    }

                    if (!more) break;
                    yield return work.Current;
                }

                try
                {
                    save(text());
                }
                catch (Exception e)
                {
                    Fail(e);
                    yield break;
                }

                PlayerExit.Later(0);
            }

            private static void Fail(Exception e)
            {
                Debug.LogError("NOPE.Regression.Player: " + e);
                Console.Error.WriteLine("NOPE.Regression.Player: " + e.Message);
                PlayerExit.Later(1);
            }
        }

        // ---- verify

        internal sealed class VerifyResult
        {
            public string Text;
        }

        internal static IEnumerator Verify(Variant variant, string role, List<ScenarioCase> cases, Action<JsonWriter> runtime,
            int opsPerFrame, int allocOps, int allocOpsExceptional, VerifyResult result)
        {
            var checksums = new int[cases.Count];
            for (var i = 0; i < cases.Count; i++)
            {
                checksums[i] = cases[i].Run();
                yield return null;
                var spin = Spin(cases[i], opsPerFrame, 100);
                while (spin.MoveNext()) yield return spin.Current;
            }

            for (var i = 0; i < cases.Count; i++)
            {
                var spin = Spin(cases[i], opsPerFrame, 50);
                while (spin.MoveNext()) yield return spin.Current;
            }

            var w = RawResult.Begin("verify", runtime);
            RawResult.Describe(w, role, variant);
            RawResult.Catalogue(w, variant);
            w.Value("allocation", "collection count and heap growth (GC.GetTotalMemory) over a fixed number of operations (B-6)");
            w.BeginArray("rows");
            var first = new long[2];
            var again = new long[2];
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                var calls = Math.Max(1, (c.Kind == ScenarioKind.Exceptional ? allocOpsExceptional : allocOps) / c.OpsPerInvoke);
                var measure = Allocation(c, calls, opsPerFrame, first);
                while (measure.MoveNext()) yield return measure.Current;
                measure = Allocation(c, calls, opsPerFrame, again);
                while (measure.MoveNext()) yield return measure.Current;
                var after = c.Run();

                w.BeginObject();
                RawResult.Case(w, c);
                w.Value("checksum", checksums[i])
                    .Value("checksum_stable", after == checksums[i])
                    .Value("alloc_calls", calls)
                    .Value("alloc_collections", (int)first[0])
                    .Value("alloc_heap_growth_bytes", first[1])
                    .Value("alloc_collections_again", (int)again[0])
                    .Value("alloc_heap_growth_bytes_again", again[1])
                    .EndObject();
                Console.WriteLine(role + "\t" + c.Id + "\tchecksum " + checksums[i] + "\tcollections " + first[0]
                                  + "\theap growth " + first[1].ToString(CultureInfo.InvariantCulture) + " B (frame-sliced)");
                yield return null;
            }

            w.EndArray();
            w.Value("frame_slice_ops", opsPerFrame);

            // Heap growth per operation with automatic collection off: every row, then the calibration allocations.
            var gcOff = new List<long[]>(cases.Count);
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                var measured = new long[GcOffFields.Length];
                var measure = GcOff(c, Math.Min(GcOffOps, c.Kind == ScenarioKind.Exceptional ? allocOpsExceptional : allocOps),
                    opsPerFrame, measured);
                while (measure.MoveNext()) yield return measure.Current;
                gcOff.Add(measured);
            }

            var calibration = GcOffCalibration.Cases();
            var calibrated = new List<long[]>(calibration.Count);
            foreach (var c in calibration)
            {
                var measured = new long[GcOffFields.Length];
                var measure = GcOff(c, GcOffOps, opsPerFrame, measured);
                while (measure.MoveNext()) yield return measure.Current;
                calibrated.Add(measured);
            }

            w.Value("gc_off", "heap growth (GC.GetTotalMemory) per operation with GarbageCollector.GCMode = Manual (no "
                              + "automatic collection), frame-sliced: a drain phase, then the measured phase; valid only "
                              + "when no collection ran (gc_off_collections) and the mode applied (gc_off_mode)");
            w.BeginArray("gc_off_rows");
            for (var i = 0; i < cases.Count; i++)
            {
                w.BeginObject().Value("id", cases[i].Id);
                GcOffValues(w, gcOff[i]);
                w.EndObject();
            }

            w.EndArray();
            w.BeginArray("gc_off_calibration");
            for (var i = 0; i < calibration.Count; i++)
            {
                w.BeginObject().Value("id", calibration[i].Id).Value("name", calibration[i].Name)
                    .Value("expected_bytes_per_op", GcOffCalibration.Expected(calibration[i].Id));
                GcOffValues(w, calibrated[i]);
                w.EndObject();
                Console.WriteLine(role + "\t" + calibration[i].Id + "\tGC off: " + calibrated[i][3] + " B over "
                                  + calibrated[i][2] + " operations, expected " + GcOffCalibration.Expected(calibration[i].Id)
                                  + " B/op");
            }

            w.EndArray();
            variant.RequireAlone();
            result.Text = RawResult.End(w);
        }

        /// <summary>The values of <see cref="GcOff"/>, in this order, under these names.</summary>
        private static readonly string[] GcOffFields =
        {
            "gc_off_drain_ops", "gc_off_drain_heap_growth_bytes", "gc_off_ops", "gc_off_heap_growth_bytes",
            "gc_off_collections", "gc_off_mode",
        };

        private static void GcOffValues(JsonWriter w, long[] values)
        {
            for (var k = 0; k < GcOffFields.Length - 1; k++) w.Value(GcOffFields[k], values[k]);
            w.Value(GcOffFields[GcOffFields.Length - 1], values[GcOffFields.Length - 1] == 1);
        }

        /// <summary>
        /// Heap growth per operation with automatic collection off (#86 phase 2b). Unity's players have no allocation
        /// counter (GC.GetTotalAllocatedBytes is not in their class libraries, and IL2CPP does not implement
        /// GC.GetAllocatedBytesForCurrentThread), and heap growth with the collector running measures what the
        /// collector left, not what the row allocated. Here, after a full collection, GarbageCollector.GCMode is Manual:
        /// nothing collects unless asked, so every allocation stays on the heap. The used heap (Boehm: the heap less its
        /// free blocks) grows by whole 4 KB blocks, and the first allocations after a collection refill the free slots
        /// the collection left in partly used blocks without growing it; so a drain phase runs first, and only the
        /// second phase is measured: [drain operations, drain growth, operations, growth, collections, mode applied].
        /// Each phase ends after <paramref name="maxOps"/> operations or <see cref="GcOffBytes"/> of growth. The
        /// calibration allocations (GcOffCalibration) say whether the method reads true sizes on this player.
        /// </summary>
        private static IEnumerator GcOff(ScenarioCase c, int maxOps, int opsPerFrame, long[] result)
        {
            var perSlice = CallsPerSlice(c, opsPerFrame);
            var calls = Math.Max(1, maxOps / c.OpsPerInvoke);
            for (var f = 0; f < AllocWarmupFrames; f++)
            {
                for (var k = 0; k < perSlice; k++) s_sink = c.Run();
                yield return null;
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var mode = GarbageCollector.GCMode;
            if (!TrySetGcMode(GarbageCollector.Mode.Manual))
            {
                // Nothing measured, the mode not applied (result[5] stays 0): the report reads the row as not valid.
                yield break;
            }

            try
            {
                result[5] = GarbageCollector.GCMode == GarbageCollector.Mode.Manual ? 1 : 0;
                var collections0 = GC.CollectionCount(0);
                var heap0 = GC.GetTotalMemory(false);
                long drained = 0;
                while (drained < calls && GC.GetTotalMemory(false) - heap0 < GcOffBytes)
                {
                    var n = (int)Math.Min(perSlice, calls - drained);
                    for (var k = 0; k < n; k++) s_sink = c.Run();
                    drained += n;
                    yield return null;
                }

                var heap1 = GC.GetTotalMemory(false);
                long done = 0;
                while (done < calls && GC.GetTotalMemory(false) - heap1 < GcOffBytes)
                {
                    var n = (int)Math.Min(perSlice, calls - done);
                    for (var k = 0; k < n; k++) s_sink = c.Run();
                    done += n;
                    yield return null;
                }

                var heap2 = GC.GetTotalMemory(false);
                result[0] = drained * c.OpsPerInvoke;
                result[1] = heap1 - heap0;
                result[2] = done * c.OpsPerInvoke;
                result[3] = heap2 - heap1;
                result[4] = GC.CollectionCount(0) - collections0;
            }
            finally
            {
                GarbageCollector.GCMode = mode;
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        /// <summary>Sets GarbageCollector.GCMode; false when the player cannot. Unity 7's CoreCLR player (7000.0.0a23)
        /// throws "Setting garbage collector mode is not supported on this platform" (#86 phase 3b); Mono and IL2CPP
        /// players set it.</summary>
        private static bool TrySetGcMode(GarbageCollector.Mode mode)
        {
            try
            {
                GarbageCollector.GCMode = mode;
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        /// <summary>Slices of <paramref name="c"/>, one per frame, for at least <paramref name="milliseconds"/>.</summary>
        private static IEnumerator Spin(ScenarioCase c, int opsPerFrame, int milliseconds)
        {
            var calls = CallsPerSlice(c, opsPerFrame);
            var sw = Stopwatch.StartNew();
            do
            {
                for (var k = 0; k < calls; k++) s_sink = c.Run();
                yield return null;
            }
            while (sw.ElapsedMilliseconds < milliseconds);
        }

        /// <summary>Collections and heap growth over <paramref name="calls"/> calls in slices: [collections, bytes].</summary>
        private static IEnumerator Allocation(ScenarioCase c, int calls, int opsPerFrame, long[] result)
        {
            var perSlice = CallsPerSlice(c, opsPerFrame);
            for (var f = 0; f < AllocWarmupFrames; f++)
            {
                for (var k = 0; k < perSlice; k++) s_sink = c.Run();
                yield return null;
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var collections0 = GC.CollectionCount(0);
            var heap0 = GC.GetTotalMemory(false);
            for (var left = calls; left > 0;)
            {
                var n = Math.Min(left, perSlice);
                for (var k = 0; k < n; k++) s_sink = c.Run();
                left -= n;
                yield return null;
            }

            var heap1 = GC.GetTotalMemory(false);
            result[0] = GC.CollectionCount(0) - collections0;
            result[1] = heap1 - heap0;
        }

        // ---- mixed

        internal sealed class MixedResult
        {
            public List<Timing> Timings;
        }

        /// <summary>MixedRunner.Run, slice by slice (see the top of this file).</summary>
        internal static IEnumerator Mixed(IReadOnlyList<ScenarioCase> ordered, MixedSettings settings, int opsPerFrame, MixedResult result)
        {
            var cases = new List<ScenarioCase>(ordered)
            {
                new ScenarioCase(MixedRunner.CalibrationId, "calibration: xorshift loop (no library code)", ScenarioKind.Sync, 1000, true, Calibration),
            };

            var checksums = new int[cases.Count];
            var perSlice = new int[cases.Count];
            var slicesPerRound = new int[cases.Count];
            for (var i = 0; i < cases.Count; i++) perSlice[i] = CallsPerSlice(cases[i], opsPerFrame);

            // 1) First sweep, in the run's order.
            var timed = new double[2];
            for (var i = 0; i < cases.Count; i++)
            {
                checksums[i] = cases[i].Run();
                yield return null;
                var spin = Checked(cases[i], checksums[i], perSlice[i], settings.WarmupMs, timed);
                while (spin.MoveNext()) yield return spin.Current;
            }

            var pause = Pause(settings.PauseMs);
            while (pause.MoveNext()) yield return pause.Current;

            // 2) Second sweep: how long one slice takes decides the slices per round.
            for (var i = 0; i < cases.Count; i++)
            {
                var spin = Checked(cases[i], checksums[i], perSlice[i], settings.WarmupMs / 2, timed);
                while (spin.MoveNext()) yield return spin.Current;
                // timed[1] can be 0 on a coarse clock: one slice per round then. RoundTargetMs / 0 would be +∞, whose
                // cast to int is unspecified in C# and undefined in IL2CPP's C++.
                var sliceMs = timed[1] / timed[0];
                slicesPerRound[i] = sliceMs > 0 ? Math.Max(1, (int)Math.Min(int.MaxValue, settings.RoundTargetMs / sliceMs)) : 1;
            }

            pause = Pause(settings.PauseMs);
            while (pause.MoveNext()) yield return pause.Current;

            // 3) Rounds: every case once per round, in the same order; only the slices are timed.
            var samples = new double[cases.Count][];
            for (var i = 0; i < cases.Count; i++) samples[i] = new double[settings.Rounds];
            for (var round = 0; round < settings.Rounds; round++)
            {
                for (var i = 0; i < cases.Count; i++)
                {
                    var run = cases[i].Run;
                    var n = perSlice[i];
                    long ticks = 0;
                    for (var s = 0; s < slicesPerRound[i]; s++)
                    {
                        var t0 = Stopwatch.GetTimestamp();
                        for (var k = 0; k < n; k++) run();
                        ticks += Stopwatch.GetTimestamp() - t0;
                        yield return null;
                    }

                    samples[i][round] = ticks * (1e9 / Stopwatch.Frequency) / ((double)slicesPerRound[i] * n * cases[i].OpsPerInvoke);
                }
            }

            var timings = new List<Timing>(cases.Count);
            for (var i = 0; i < cases.Count; i++)
            {
                var s = samples[i];
                Array.Sort(s);
                timings.Add(new Timing(cases[i], s[s.Length / 2], s[0], s[Math.Min(s.Length - 1, (int)(s.Length * 0.9))],
                    checksums[i], slicesPerRound[i] * perSlice[i], s.Length));
            }

            result.Timings = timings;
        }

        /// <summary>Slices for at least <paramref name="milliseconds"/> of wall time; every call must return the checksum.
        /// timed: [slices, milliseconds inside the slices].</summary>
        private static IEnumerator Checked(ScenarioCase c, int checksum, int perSlice, double milliseconds, double[] timed)
        {
            var sw = Stopwatch.StartNew();
            long ticks = 0;
            var slices = 0;
            do
            {
                var t0 = Stopwatch.GetTimestamp();
                for (var k = 0; k < perSlice; k++)
                {
                    var value = c.Run();
                    if (value != checksum)
                    {
                        throw new InvalidOperationException(
                            c.Id + " returned checksum " + value + " after " + checksum + ": a scenario must be deterministic.");
                    }
                }

                ticks += Stopwatch.GetTimestamp() - t0;
                slices++;
                yield return null;
            }
            while (sw.Elapsed.TotalMilliseconds < milliseconds);

            timed[0] = slices;
            timed[1] = ticks * 1000.0 / Stopwatch.Frequency;
        }

        /// <summary>Frames for <paramref name="milliseconds"/> of wall time, doing nothing.</summary>
        private static IEnumerator Pause(int milliseconds)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < milliseconds) yield return null;
        }

        /// <summary>MixedRunner's calibration loop: the same work and the same checksum on every call.</summary>
        private static int Calibration()
        {
            var x = s_calibration;
            for (var i = 0; i < 1000; i++)
            {
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
            }

            s_calibration = 2463534242u;
            return (int)x;
        }
    }
}

namespace NOPE.Regression.Player
{
    /// <summary>
    /// What FrameSliced.GcOff must read on a player whose objects have the 64-bit layout of Mono and IL2CPP (a 16-byte
    /// header) and whose collector hands out 16-byte granules (Boehm): allocations of known size, and one that allocates
    /// nothing. Each size is chosen so that a byte the collector may add at the end of an object, or a word of type
    /// descriptor after one with references, still rounds to the same granule: 40 B of object is 48 B, 72 B is 80 B.
    /// A reading more than 1 B/op off one of these says the method does not read true sizes on this player.
    /// </summary>
    internal static class GcOffCalibration
    {
        private static readonly object s_any = new object();
        private static int s_sink;
        private static object s_keep;

        internal static List<ScenarioCase> Cases()
        {
            return new List<ScenarioCase>
            {
                new ScenarioCase("gc_off.none", "allocates nothing (xorshift loop)", ScenarioKind.Sync, 1, true, None),
                new ScenarioCase("gc_off.longs3", "one object of three long fields (40 B: 48 B)", ScenarioKind.Sync, 1, false, Longs3),
                new ScenarioCase("gc_off.refs3", "one object of three reference fields (40 B: 48 B)", ScenarioKind.Sync, 1, false, Refs3),
                new ScenarioCase("gc_off.longs7x2", "two objects of seven long fields (72 B each: 160 B)", ScenarioKind.Sync, 1, false, Longs7x2),
            };
        }

        internal static long Expected(string id)
        {
            switch (id)
            {
                case "gc_off.none": return 0;
                case "gc_off.longs3": return 48;
                case "gc_off.refs3": return 48;
                case "gc_off.longs7x2": return 160;
                default: throw new ArgumentException(id);
            }
        }

        private static int None()
        {
            var x = (uint)s_sink | 1u;
            for (var i = 0; i < 16; i++)
            {
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
            }

            s_sink = (int)(x & 0xFF);
            return 1;
        }

        private static int Longs3()
        {
            s_keep = new Longs3Object { A = s_sink };
            return 1;
        }

        private static int Refs3()
        {
            s_keep = new Refs3Object { A = s_any };
            return 1;
        }

        private static int Longs7x2()
        {
            s_keep = new Longs7Object { A = s_sink };
            s_keep = new Longs7Object { A = s_sink + 1 };
            return 1;
        }

        private sealed class Longs3Object
        {
            public long A;
            public long B;
            public long C;
        }

        private sealed class Refs3Object
        {
            public object A;
            public object B;
            public object C;
        }

        private sealed class Longs7Object
        {
            public long A;
            public long B;
            public long C;
            public long D;
            public long E;
            public long F;
            public long G;
        }
    }
}
