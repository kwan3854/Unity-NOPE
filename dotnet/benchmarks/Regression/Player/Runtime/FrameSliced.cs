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
// - mixed: MixedRunner's plan (Harness/MixedRunner.cs): a first warm-up sweep in the run's order, a pause, a second
//   sweep that sizes the rounds, a pause, then the rounds, every row once per round in the run's order, and the same
//   calibration loop last. A round of a row is as many slices as make its RoundTargetMs; only the slices are timed,
//   not the frames between them. The pauses let frames run instead of sleeping the main thread.
//
// The files are those of the tight loop, with "frame_slice_ops" added; tools/players.py run --frames passes the option
// and records it. Without -regressionFrames nothing here runs, and the players behave as before.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using NOPE.Regression.Harness;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace NOPE.Regression.Player
{
    internal static class FrameSliced
    {
        /// <summary>Frames of slices before each allocation measurement, as the tight loop's 16 calls.</summary>
        private const int AllocWarmupFrames = 16;

        private static int s_sink;
        private static uint s_calibration = 2463534242u;

        /// <summary>Calls of <paramref name="c"/> per slice: the operations per frame, in whole calls, at least one.</summary>
        internal static int CallsPerSlice(ScenarioCase c, int opsPerFrame)
        {
            return Math.Max(1, opsPerFrame / c.OpsPerInvoke);
        }

        /// <summary>Starts <paramref name="work"/> on a host object; when it ends, writes its text to the output file and
        /// quits the player (exit 0), or logs the exception and quits with 1.</summary>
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

                Application.Quit(0);
            }

            private static void Fail(Exception e)
            {
                Debug.LogError("NOPE.Regression.Player: " + e);
                Console.Error.WriteLine("NOPE.Regression.Player: " + e.Message);
                Application.Quit(1);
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
            variant.RequireAlone();
            result.Text = RawResult.End(w);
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
