// Measurement types and report formatting (copied from ../../experiments/exception-cost/src/Bench/Harness.cs).
// Adapted from docs/design/experiments/positioning/Scenarios/Harness.cs (branch kwan3854/nope-positioning);
// this directory keeps its own copy so that nothing outside it is referenced at build time.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ProtoBench
{
    public sealed class Bench
    {
        /// <summary>Row id from the assignment: S1..S9, A1..A7, plus the extra rows documented in the README.</summary>
        public readonly string Id;
        /// <summary>"sync", "UniTask", "Task" or "Awaitable".</summary>
        public readonly string Family;
        /// <summary>Call depth d (sync rows) or async chain depth n (async rows).</summary>
        public readonly int Depth;
        public readonly string Label;
        /// <summary>Rows with the same key must return the same checksum for the same number of operations.</summary>
        public readonly string CheckKey;
        /// <summary>Runs <c>n</c> operations and returns a checksum.</summary>
        public readonly Func<int, long> Run;
        /// <summary>Optional global setup and teardown around the whole measurement of the row.</summary>
        public Action Setup, Teardown;

        public Bench(string id, string family, int depth, string label, string checkKey, Func<int, long> run)
        {
            Id = id;
            Family = family;
            Depth = depth;
            Label = label;
            CheckKey = checkKey;
            Run = run;
        }

        public string Key => Family + "/" + Id + "/" + Depth;
    }

    public struct Measurement
    {
        public Bench Bench;
        /// <summary>Operations per frame (calibrated per row so that every frame does about the same amount of work).</summary>
        public int Slice;
        /// <summary>Duration of the very first operation of the row in the process (JIT, lazy initialisation).</summary>
        public double FirstOpNs;
        public double BytesPerOp;
        public long Checksum;
        /// <summary>Every timed sample in ns/op, sorted (merged across in-process passes).</summary>
        public double[] Samples;

        public double Median => Samples[Samples.Length / 2];
        public double Min => Samples[0];
    }

    public static class Harness
    {
        /// <summary>Counter of allocated managed bytes; replaced per runtime by the player runner.</summary>
        public static Func<long> AllocatedBytes = () => GC.GetAllocatedBytesForCurrentThread();
        public static Action AllocPassBegin, AllocPassEnd;

        /// <summary>Operations of the checksum run (identical for every row, so checksums are comparable).</summary>
        public const int ChecksumOps = 512;

        public static Measurement Merge(Measurement a, Measurement b)
        {
            var samples = new double[a.Samples.Length + b.Samples.Length];
            a.Samples.CopyTo(samples, 0);
            b.Samples.CopyTo(samples, a.Samples.Length);
            Array.Sort(samples);
            a.Samples = samples;
            a.BytesPerOp = Math.Min(a.BytesPerOp, b.BytesPerOp);
            if (a.Checksum != b.Checksum) a.Checksum = long.MinValue; // reported as a mismatch
            return a;
        }

        public static bool Matches(Bench b, string filter)
        {
            if (string.IsNullOrEmpty(filter)) return true;
            foreach (string f in filter.Split(','))
                if (b.Key.IndexOf(f.Trim(), StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }

    /// <summary>Formats measurements as Markdown tables plus a CSV block (parsed by summarize.py).</summary>
    public sealed class Report
    {
        private readonly StringBuilder _sb = new StringBuilder();
        private readonly StringBuilder _csv = new StringBuilder();
        private readonly Dictionary<string, long> _checksums = new Dictionary<string, long>();
        private string _lastFamily;

        public Report()
        {
            _csv.AppendLine("family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples");
        }

        public void Add(Measurement m)
        {
            Bench b = m.Bench;
            if (b.Family != _lastFamily)
            {
                _sb.AppendLine();
                _sb.AppendLine("### " + b.Family);
                _sb.AppendLine();
                _sb.AppendLine("| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |");
                _sb.AppendLine("|---|---:|---|---:|---:|---:|---:|---:|---|");
                _lastFamily = b.Family;
            }

            string check;
            if (m.Checksum == long.MinValue) check = "MISMATCH between passes";
            else if (_checksums.TryGetValue(b.CheckKey, out long expected))
                check = expected == m.Checksum ? "ok (" + b.CheckKey + ")" : "MISMATCH " + m.Checksum + " != " + expected + " (" + b.CheckKey + ")";
            else
            {
                _checksums[b.CheckKey] = m.Checksum;
                check = "first of " + b.CheckKey;
            }

            _sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2} | {3} | {4:F1} | {5:F1} | {6:F0} | {7:F0} | {8} |",
                b.Id, b.Depth, b.Label, m.Slice, m.Median, m.Min, m.BytesPerOp, m.FirstOpNs, check));

            var samples = new StringBuilder();
            foreach (double s in m.Samples)
            {
                if (samples.Length > 0) samples.Append(';');
                samples.Append(s.ToString("F2", CultureInfo.InvariantCulture));
            }
            _csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},\"{3}\",{4},{5:F2},{6:F2},{7:F1},{8:F0},{9},\"{10}\",{11}",
                b.Family, b.Id, b.Depth, b.Label, m.Slice, m.Median, m.Min, m.BytesPerOp, m.FirstOpNs, m.Checksum, check, samples));
        }

        public override string ToString()
        {
            return _sb + Environment.NewLine + "```csv" + Environment.NewLine + _csv + "```" + Environment.NewLine;
        }
    }
}
