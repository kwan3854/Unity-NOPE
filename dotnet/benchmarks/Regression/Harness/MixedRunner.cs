using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace NOPE.Regression.Harness
{
    /// <summary>The settings of a mixed call-site run. The defaults are what CI runs.</summary>
    public sealed class MixedSettings
    {
        /// <summary>
        /// Time each case runs in the first warm-up sweep (the second runs half as long). The order of this sweep decides
        /// what dynamic PGO profiles first. 300 ms, as the portable harness of B-5: with 150 ms, about one process in six
        /// on .NET 9 took another profile for S1.x, A1 and A4 (up to 2x apart from the other processes of the same order),
        /// because the call-counting delay and the background tier-1 compiles did not always finish within the case's
        /// slot. With 300 ms the processes of one order agree to within the machine's load (README, "Modes").
        /// </summary>
        public double WarmupMs { get; set; } = 300;

        /// <summary>
        /// Pause after each warm-up sweep, longer than CoreCLR's call-counting delay (100 ms), so that tier-1 code is
        /// installed before anything is measured (positioning.md, section 8.2, trap 5).
        /// </summary>
        public int PauseMs { get; set; } = 250;

        /// <summary>Measured rounds. Every round runs every case once, in the run's order.</summary>
        public int Rounds { get; set; } = 15;

        /// <summary>Length of one case in one round.</summary>
        public double RoundTargetMs { get; set; } = 10;
    }

    /// <summary>The time of one case in one process.</summary>
    public sealed class Timing
    {
        public Timing(ScenarioCase scenario, double medianNs, double minNs, double p90Ns, int checksum, int invocationsPerRound, int rounds)
        {
            Case = scenario;
            MedianNs = medianNs;
            MinNs = minNs;
            P90Ns = p90Ns;
            Checksum = checksum;
            InvocationsPerRound = invocationsPerRound;
            Rounds = rounds;
        }

        public ScenarioCase Case { get; }

        /// <summary>Median of the rounds, nanoseconds per pipeline execution.</summary>
        public double MedianNs { get; }

        public double MinNs { get; }

        public double P90Ns { get; }

        public int Checksum { get; }

        public int InvocationsPerRound { get; }

        public int Rounds { get; }
    }

    /// <summary>
    /// Mixed call-site mode (B-4): every case of one variant in one process, in a given order, so that NOPE's generic
    /// code is shared by many call sites as in a game, and the JIT's profile of it is a blend of them.
    ///
    /// Portable: the same code runs on CoreCLR here and in the Mono and IL2CPP players of phase 2. It descends from
    /// docs/design/experiments/NopeAudit/src/Common/MiniHarness.cs: warm-up in the run's order, a pause, rounds in
    /// which the cases are interleaved so that drift (thermal, GC state, other load) affects every case alike, and the
    /// median, minimum and 90th percentile of the rounds. A calibration loop that does not touch the library is measured
    /// as the last case of every run: other load on the machine shows in it.
    /// </summary>
    public static class MixedRunner
    {
        public const string CalibrationId = "calibration";

        private static uint s_calibration = 2463534242u;

        /// <summary>Runs <paramref name="ordered"/> in the given order, then the calibration case.</summary>
        public static List<Timing> Run(IReadOnlyList<ScenarioCase> ordered, MixedSettings settings)
        {
            var cases = new List<ScenarioCase>(ordered)
            {
                new ScenarioCase(CalibrationId, "calibration: xorshift loop (no library code)", ScenarioKind.Sync, 1000, true, Calibration),
            };

            var checksums = new int[cases.Count];
            var perRound = new int[cases.Count];

            // 1) First sweep, in the run's order: tier 0, instrumentation and the first profiles happen here.
            for (var i = 0; i < cases.Count; i++)
            {
                checksums[i] = cases[i].Run();
                Spin(cases[i], checksums[i], settings.WarmupMs);
            }

            Thread.Sleep(settings.PauseMs);

            // 2) Second sweep: optimized code is in place; how long one call takes decides the calls per round.
            for (var i = 0; i < cases.Count; i++)
            {
                var calls = Spin(cases[i], checksums[i], settings.WarmupMs / 2, out var elapsedMs);
                perRound[i] = Math.Max(1, (int)(settings.RoundTargetMs / (elapsedMs / calls)));
            }

            Thread.Sleep(settings.PauseMs);

            // 3) Rounds: every case once per round, in the same order.
            var samples = new double[cases.Count][];
            for (var i = 0; i < cases.Count; i++) samples[i] = new double[settings.Rounds];
            for (var round = 0; round < settings.Rounds; round++)
            {
                for (var i = 0; i < cases.Count; i++)
                {
                    var run = cases[i].Run;
                    var n = perRound[i];
                    var t0 = Stopwatch.GetTimestamp();
                    for (var k = 0; k < n; k++) run();
                    var t1 = Stopwatch.GetTimestamp();
                    samples[i][round] = (t1 - t0) * (1e9 / Stopwatch.Frequency) / ((double)n * cases[i].OpsPerInvoke);
                }
            }

            var timings = new List<Timing>(cases.Count);
            for (var i = 0; i < cases.Count; i++)
            {
                var s = samples[i];
                Array.Sort(s);
                timings.Add(new Timing(cases[i], s[s.Length / 2], s[0], s[Math.Min(s.Length - 1, (int)(s.Length * 0.9))],
                    checksums[i], perRound[i], s.Length));
            }

            return timings;
        }

        private static int Spin(ScenarioCase scenario, int checksum, double milliseconds)
        {
            return Spin(scenario, checksum, milliseconds, out _);
        }

        /// <summary>Calls the case for at least <paramref name="milliseconds"/>; every call must return the same checksum.</summary>
        private static int Spin(ScenarioCase scenario, int checksum, double milliseconds, out double elapsedMs)
        {
            var sw = Stopwatch.StartNew();
            var calls = 0;
            do
            {
                var value = scenario.Run();
                calls++;
                if (value != checksum)
                {
                    throw new InvalidOperationException(
                        scenario.Id + " returned checksum " + value + " after " + checksum + ": a scenario must be deterministic.");
                }
            }
            while (sw.Elapsed.TotalMilliseconds < milliseconds);

            elapsedMs = sw.Elapsed.TotalMilliseconds;
            return calls;
        }

        private static int Calibration()
        {
            var x = s_calibration;
            for (var i = 0; i < 1000; i++)
            {
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
            }

            s_calibration = 2463534242u; // the same work and the same checksum on every call
            return (int)x;
        }
    }
}
