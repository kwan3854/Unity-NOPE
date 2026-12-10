using System;
using System.Diagnostics;
using System.Threading;
using NOPE.Regression.Harness;
using NOPE.TestKit;

namespace NOPE.Regression
{
    /// <summary>
    /// The blocking half of the suite: every scenario's checksum, and what it allocates, exactly, per pipeline
    /// execution. Timing does not matter here, so nothing but this variant runs and nothing is timed.
    ///
    /// Allocation is measured with AllocAssert, the helper of the allocation suite (#72): 16 warm-up calls, then the
    /// bytes of 64 calls counted by GC.GetAllocatedBytesForCurrentThread, after a canary has shown that the counter
    /// sees an allocation. Before that, every scenario runs in two sweeps with a pause between them, so that the
    /// optimized (tier-1) code is in place: tier-0 code can allocate where optimized code does not, and the gate
    /// must compare steady states. The measurement is made twice; both must agree.
    /// </summary>
    internal static class VerifyCommand
    {
        private static int s_sink;

        public static int Run(Options options)
        {
            var variant = Variant.Load(options.Get("variant"));
            var role = options.Find("role", variant.Name.ToLowerInvariant());
            if (!AllocAssert.OptimizedCode)
            {
                throw new InvalidOperationException("the host was compiled without optimization; build it in Release");
            }

            var cases = CaseSelection.Of(variant, options);
            var checksums = new int[cases.Count];
            for (var i = 0; i < cases.Count; i++)
            {
                checksums[i] = cases[i].Run();
                Spin(cases[i], 100);
            }

            Thread.Sleep(250);
            for (var i = 0; i < cases.Count; i++) Spin(cases[i], 50);
            Thread.Sleep(250);

            var w = ResultFile.Begin("verify");
            ResultFile.Describe(w, role, variant);

            // The variant's whole catalogue, in its order, whatever --scenarios or --except chose: tools/regression.py
            // compares it with baseline.json's, which also places the scenarios that run apart (`since`, #186).
            w.BeginArray("catalogue");
            foreach (var c in variant.Cases) w.Value(null, c.Id);
            w.EndArray();

            w.BeginArray("rows");
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                Action call = () => s_sink = c.Run();
                var first = AllocAssert.Measured(call);
                var second = AllocAssert.Measured(call);
                var after = c.Run();
                var bytesPerOp = (double)first.TotalBytes / ((double)first.Calls * c.OpsPerInvoke);

                w.BeginObject();
                ResultFile.Case(w, c);
                w.Value("checksum", checksums[i])
                    .Value("checksum_stable", after == checksums[i])
                    .Value("alloc_bytes", first.TotalBytes)
                    .Value("alloc_bytes_again", second.TotalBytes)
                    .Value("alloc_calls", first.Calls)
                    .Value("alloc_b_op", bytesPerOp)
                    .EndObject();
                Console.WriteLine(role + "\t" + c.Id + "\tchecksum " + checksums[i] + "\t" + bytesPerOp.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " B/op");
            }

            w.EndArray();
            variant.RequireAlone();
            ResultFile.Save(w, options.Get("out"));
            return 0;
        }

        private static void Spin(ScenarioCase c, int milliseconds)
        {
            var sw = Stopwatch.StartNew();
            do
            {
                s_sink = c.Run();
            }
            while (sw.ElapsedMilliseconds < milliseconds);
        }
    }
}
