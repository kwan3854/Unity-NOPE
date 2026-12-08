using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;

namespace NopeAudit
{
    /// <summary>
    /// BenchmarkDotNet front-end for the same scenarios the portable harness runs.
    /// One invocation = one "frame" over World.Count (1000) entities, so Mean / 1000 = ns per pipeline.
    /// </summary>
    [MemoryDiagnoser]
    public class AuditBenchmarks
    {
        static readonly List<BenchCase> s_cases = AllCases.Create();

        public static IEnumerable<string> CaseNames() => s_cases.Select(c => c.Scenario + " | " + c.Variant);

        [ParamsSource(nameof(CaseNames))]
        public string Case;

        /// <summary>
        /// false: the benchmark process only ever runs this one case (the classic micro-benchmark set-up).
        /// true : every other case runs first, so each generic instantiation has already been called from several
        ///        call sites with different delegates before the measured code is compiled at tier 1. That is the
        ///        state a real game is in, and it changes what the JIT can do with delegate calls (see
        ///        docs/design/07-benchmark-methodology.md).
        /// </summary>
        [Params(false, true)]
        public bool MixedCallSites;

        BenchCase _case;

        [GlobalSetup]
        public void Setup()
        {
            _case = s_cases.First(c => c.Scenario + " | " + c.Variant == Case);
            if (!MixedCallSites) return;
            foreach (var other in s_cases)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < 120) other.Run();
            }
        }

        [Benchmark]
        public int Frame() => _case.Run();
    }

    public static class BdnProgram
    {
        public static void Main(string[] args)
        {
            var job = Job.Default.WithWarmupCount(8).WithIterationCount(15);
            BenchmarkSwitcher.FromAssembly(typeof(BdnProgram).Assembly).Run(args, DefaultConfig.Instance.AddJob(job));
        }
    }
}
