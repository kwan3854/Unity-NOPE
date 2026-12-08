// Portable measurement harness: the same code runs on CoreCLR (dotnet), Unity's Mono (console or player)
// and IL2CPP (player). BenchmarkDotNet is the authority on CoreCLR; this harness exists so that the *same
// scenarios* can be timed on the runtimes BenchmarkDotNet cannot reach, and it is cross-checked against
// BenchmarkDotNet on CoreCLR (see README).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace NopeAudit
{
    public sealed class BenchCase
    {
        public string Scenario;
        public string Variant;
        public Func<int> Run;      // one "frame": performs OpsPerInvoke pipeline executions, returns a checksum
        public int OpsPerInvoke;
        internal int InvocationsPerRound;
        internal double[] Samples;
        internal double AllocPerOp;
        internal int Checksum;
    }

    public static class MiniHarness
    {
        public const int Rounds = 21;
        const double RoundTargetMs = 20.0;
        const double WarmupMs = 300.0;

        // A fixed integer loop that is measured like any other case. It does not touch the library, so its time
        // says how fast the machine was while the run took place: tools/clean_run.py uses it to reject runs that
        // other load on the machine slowed down.
        public const string CalibrationScenario = "calibration: xorshift loop";
        static uint s_calibration = 2463534242u;

        static int Calibration()
        {
            uint x = s_calibration;
            for (int i = 0; i < 1000; i++) { x ^= x << 13; x ^= x >> 17; x ^= x << 5; }
            s_calibration = x | 1;
            return (int)x;
        }

        public static string RunAll(List<BenchCase> cases, string runtimeLabel, Action<string> log, string filter = null)
        {
            var selected = new List<BenchCase>();
            foreach (var c in cases)
                if (filter == null || (c.Scenario + "/" + c.Variant).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    selected.Add(c);
            selected.Add(new BenchCase { Scenario = CalibrationScenario, Variant = "-", Run = Calibration, OpsPerInvoke = 1000 });

            // 1) warm up (JIT, tiering, pools) and calibrate
            foreach (var c in selected)
            {
                var sw = Stopwatch.StartNew();
                int n = 0;
                while (sw.Elapsed.TotalMilliseconds < WarmupMs) { c.Checksum = c.Run(); n++; }
                double perInvokeMs = sw.Elapsed.TotalMilliseconds / n;
                c.InvocationsPerRound = Math.Max(1, (int)(RoundTargetMs / perInvokeMs));
                c.Samples = new double[Rounds];
            }

            // 2) measure, interleaving cases round by round so drift (thermal, GC state) hits every case alike
            for (int round = 0; round < Rounds; round++)
            {
                foreach (var c in selected)
                {
                    long t0 = Stopwatch.GetTimestamp();
                    for (int i = 0; i < c.InvocationsPerRound; i++) c.Run();
                    long t1 = Stopwatch.GetTimestamp();
                    double ns = (t1 - t0) * (1e9 / Stopwatch.Frequency);
                    c.Samples[round] = ns / ((double)c.InvocationsPerRound * c.OpsPerInvoke);
                }
            }

            // 3) allocations (bytes per op). 0 on runtimes that do not implement the counter.
            foreach (var c in selected)
            {
                c.Run();
                long a0 = AllocatedBytes();
                const int k = 8;
                for (int i = 0; i < k; i++) c.Run();
                long a1 = AllocatedBytes();
                c.AllocPerOp = (a1 - a0) / ((double)k * c.OpsPerInvoke);
            }

            var sb = new StringBuilder();
            sb.AppendLine("runtime\tscenario\tvariant\tmedian_ns_op\tmin_ns_op\tp90_ns_op\talloc_B_op\tchecksum");
            foreach (var c in selected)
            {
                Array.Sort(c.Samples);
                string line = string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3:F2}\t{4:F2}\t{5:F2}\t{6:F1}\t{7}",
                    runtimeLabel, c.Scenario, c.Variant,
                    c.Samples[Rounds / 2], c.Samples[0], c.Samples[(int)(Rounds * 0.9)], c.AllocPerOp, c.Checksum);
                sb.AppendLine(line);
                log(line);
            }
            return sb.ToString();
        }

        static long AllocatedBytes()
        {
            try { return GC.GetAllocatedBytesForCurrentThread(); }
            catch (Exception) { return 0; }
        }
    }
}
