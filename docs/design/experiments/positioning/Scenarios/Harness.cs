// Minimal cross-runtime measurement harness (CoreCLR, Mono, IL2CPP).
// BenchmarkDotNet cannot run inside a Unity player or on Unity's Mono binary, so this harness
// is used for the cross-runtime numbers; BenchmarkDotNet cross-checks the CoreCLR numbers (see README).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;

namespace PositioningBench
{
    public sealed class Bench
    {
        public readonly string Group;
        public readonly string Name;
        public readonly string Lib;
        /// <summary>Runs <c>n</c> operations and returns a checksum (compared across libraries).</summary>
        public readonly Func<int, long> Run;

        public Bench(string group, string name, string lib, Func<int, long> run)
        {
            Group = group;
            Name = name;
            Lib = lib;
            Run = run;
        }
    }

    public struct Measurement
    {
        public string Group, Name, Lib;
        public int OpsPerIteration;
        public double MedianNsPerOp, MinNsPerOp;
        public double BytesPerOp;
        public long Checksum;
        /// <summary>Every timed sample in ns/op, sorted (merged across passes by <see cref="Harness.Merge"/>).</summary>
        public double[] Samples;
    }

    public static class Harness
    {
        /// <summary>
        /// Returns a counter that grows by the number of managed bytes allocated. Replaceable per runtime:
        /// CoreCLR and Mono use GC.GetAllocatedBytesForCurrentThread; IL2CPP does not implement it
        /// (the call traps), so the IL2CPP runner measures heap growth with the collector disabled.
        /// </summary>
        public static Func<long> AllocatedBytes = DefaultAllocatedBytes;

        /// <summary>Run around every allocation pass (the IL2CPP runner disables the GC here).</summary>
        public static Action AllocPassBegin, AllocPassEnd;

        /// <summary>Operations per allocation pass.</summary>
        public const int AllocSampleOps = 16384;

        /// <summary>Checksum sample size; identical for every library so results are comparable.</summary>
        public const int ChecksumOps = 4096;

        /// <summary>Runs before every benchmark (resets shared state so checksums are comparable).</summary>
        public static Action BeforeEach;

        private static long DefaultAllocatedBytes() => GC.GetAllocatedBytesForCurrentThread();

        public static Measurement Measure(Bench bench, int targetMs, int iterations)
        {
            BeforeEach?.Invoke();

            // Checksum on a fixed op count, before anything else (also the first warm-up).
            long checksum = bench.Run(ChecksumOps);

            // Calibrate the op count so one iteration takes about targetMs.
            int n = 1024;
            var sw = new Stopwatch();
            while (true)
            {
                sw.Restart();
                bench.Run(n);
                sw.Stop();
                if (sw.Elapsed.TotalMilliseconds >= targetMs / 4.0 || n >= (1 << 28)) break;
                n *= 2;
            }
            n = (int)Math.Max(1024, n * (targetMs / Math.Max(0.01, sw.Elapsed.TotalMilliseconds)));

            // Warm-up: lets tiered JIT (CoreCLR) promote the hot methods; a no-op for Mono / IL2CPP.
            for (int i = 0; i < 6; i++)
            {
                bench.Run(n);
                if (i == 1) Thread.Sleep(120); // tier-1 background compilation
            }

            // Allocation: three dedicated passes of a fixed size, minimum taken (excludes one-off lazy init).
            double minBytes = double.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                AllocPassBegin?.Invoke();
                long before = AllocatedBytes();
                bench.Run(AllocSampleOps);
                long after = AllocatedBytes();
                AllocPassEnd?.Invoke();
                double bytes = (after - before) / (double)AllocSampleOps;
                if (bytes < minBytes) minBytes = bytes;
            }

            // Time.
            var times = new double[iterations];
            for (int i = 0; i < iterations; i++)
            {
                sw.Restart();
                bench.Run(n);
                sw.Stop();
                times[i] = sw.Elapsed.TotalMilliseconds * 1e6 / n;
            }

            Array.Sort(times);
            return new Measurement
            {
                Group = bench.Group,
                Name = bench.Name,
                Lib = bench.Lib,
                OpsPerIteration = n,
                MedianNsPerOp = times[iterations / 2],
                MinNsPerOp = times[0],
                // Round away measurement noise (a stray allocation in thousands of ops).
                BytesPerOp = minBytes < 0.5 ? 0 : minBytes,
                Checksum = checksum,
                Samples = times,
            };
        }

        /// <summary>Combines the measurements of one row from several passes: all samples together.</summary>
        public static Measurement Merge(Measurement a, Measurement b)
        {
            var samples = new double[a.Samples.Length + b.Samples.Length];
            a.Samples.CopyTo(samples, 0);
            b.Samples.CopyTo(samples, a.Samples.Length);
            Array.Sort(samples);
            a.Samples = samples;
            a.MedianNsPerOp = samples[samples.Length / 2];
            a.MinNsPerOp = samples[0];
            a.BytesPerOp = Math.Min(a.BytesPerOp, b.BytesPerOp);
            if (a.Checksum != b.Checksum) a.Checksum = long.MinValue; // reported as a mismatch
            return a;
        }

        /// <summary>
        /// Measures every row <paramref name="passes"/> times, going through the whole list each time, and
        /// merges the samples per row. On a machine that is shared with other jobs a burst of interference
        /// then costs a few samples of several rows instead of every sample of one row.
        /// </summary>
        public static string RunAll(IList<Bench> benches, string runtimeLabel, int targetMs, int iterations, string filter, int passes = 1)
        {
            var selected = new List<Bench>();
            foreach (var b in benches)
                if (Matches(b, filter)) selected.Add(b);

            var merged = new Measurement[selected.Count];
            var errors = new Exception[selected.Count];
            for (int pass = 0; pass < passes; pass++)
            {
                for (int i = 0; i < selected.Count; i++)
                {
                    if (errors[i] != null) continue;
                    try
                    {
                        Measurement m = Measure(selected[i], targetMs, iterations);
                        merged[i] = pass == 0 ? m : Merge(merged[i], m);
                    }
                    catch (Exception ex)
                    {
                        errors[i] = ex;
                    }
                }
            }

            var report = new Report(runtimeLabel);
            for (int i = 0; i < selected.Count; i++)
            {
                if (errors[i] != null) report.AddError(selected[i], errors[i]);
                else report.Add(merged[i]);
            }
            return report.ToString();
        }

        public static bool Matches(Bench b, string filter)
        {
            return string.IsNullOrEmpty(filter)
                   || b.Group.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                   || b.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                   // "group / scenario / library" selects a single row, to run it alone in a process
                   // (the trailing " /" lets a filter end a library name that is a prefix of another one)
                   || (b.Group + " / " + b.Name + " / " + b.Lib + " /").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>Formats measurements as Markdown tables plus a CSV block, and cross-checks checksums.</summary>
    public sealed class Report
    {
        private readonly string _runtimeLabel;
        private readonly StringBuilder _sb = new StringBuilder();
        private readonly StringBuilder _csv = new StringBuilder();
        private readonly Dictionary<string, long> _checksums = new Dictionary<string, long>();
        private string _lastGroup;

        public Report(string runtimeLabel)
        {
            _runtimeLabel = runtimeLabel;
            _csv.AppendLine("runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum");
        }

        private void Header(string group)
        {
            if (group == _lastGroup) return;
            _sb.AppendLine();
            _sb.AppendLine("### " + group + " (" + _runtimeLabel + ")");
            _sb.AppendLine();
            _sb.AppendLine("| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |");
            _sb.AppendLine("|---|---|---:|---:|---:|---|");
            _lastGroup = group;
        }

        public void Add(Measurement m)
        {
            Header(m.Group);
            string key = m.Group + "/" + m.Name;
            string check = "ok";
            if (_checksums.TryGetValue(key, out long expected))
            {
                if (expected != m.Checksum) check = "MISMATCH " + m.Checksum + " != " + expected;
            }
            else
            {
                _checksums[key] = m.Checksum;
            }

            _sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2:F1} | {3:F1} | {4:F0} | {5} |",
                m.Name, m.Lib, m.MedianNsPerOp, m.MinNsPerOp, m.BytesPerOp, check));
            _csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},\"{1}\",\"{2}\",\"{3}\",{4:F2},{5:F2},{6:F1},{7}",
                _runtimeLabel, m.Group, m.Name, m.Lib, m.MedianNsPerOp, m.MinNsPerOp, m.BytesPerOp, m.Checksum));
        }

        public void AddError(Bench b, Exception ex)
        {
            Header(b.Group);
            _sb.AppendLine("| " + b.Name + " | " + b.Lib + " | ERROR " + ex.GetType().Name + ": " + ex.Message + " | | | |");
        }

        public override string ToString()
        {
            return _sb + Environment.NewLine + "```csv" + Environment.NewLine + _csv + "```" + Environment.NewLine;
        }
    }
}
