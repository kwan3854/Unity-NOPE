using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Order;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using NOPE.Regression.Harness;
using Perfolizer.Horology;

namespace NOPE.Regression
{
    /// <summary>
    /// Isolated mode (B-4): BenchmarkDotNet runs every case, one scenario of one variant, in a process of its own, so
    /// each NOPE combinator sees the one call site of that scenario (the JIT's best case) and no other variant or
    /// scenario has warmed anything.
    ///
    /// Cases run scenario by scenario in catalogue order, with the variants alternating which goes first (baseline
    /// first for the 1st, 3rd, ... scenario, candidate first for the others), so that a drift of the machine during the
    /// run does not always favour the same variant.
    /// </summary>
    internal static class IsolatedCommand
    {
        public static int Run(Options options)
        {
            var roles = new List<(string Role, Variant Variant)>();
            foreach (var spec in options.All("case"))
            {
                var parts = spec.Split('=');
                if (parts.Length != 2) throw new InvalidOperationException("--case is role=Variant, not " + spec);
                roles.Add((parts[0], Variant.Load(parts[1])));
            }

            if (roles.Count == 0) throw new InvalidOperationException("--case role=Variant is required");

            var only = options.Find("scenarios");
            var catalogue = roles[0].Variant.Cases.Where(c => only == null || only.Split(',').Contains(c.Id)).ToList();
            var cases = new List<string>();
            for (var k = 0; k < catalogue.Count; k++)
            {
                var order = k % 2 == 0 ? roles : Enumerable.Reverse(roles).ToList();
                foreach (var (role, variant) in order) cases.Add(IsolatedBenchmarks.Key(role, variant.Name, catalogue[k].Id));
            }

            IsolatedBenchmarks.CaseKeys = cases;
            var quick = options.Flag("quick");
            // Three processes per case: on the hosted runners, two processes of the same code settled at levels up to 1.5x
            // apart with tight intervals each (A/A runs, README "Noise floor"); the median of the three processes' medians
            // drops one such process.
            var job = Job.Default
                .WithLaunchCount(quick ? 1 : Launches)
                .WithWarmupCount(quick ? 1 : 3)
                .WithIterationCount(quick ? 3 : 10)
                .WithIterationTime(TimeInterval.FromMilliseconds(quick ? 25 : 100))
                .WithEvaluateOverhead(false);
            var config = ManualConfig.CreateEmpty()
                .AddJob(job)
                .AddDiagnoser(MemoryDiagnoser.Default)
                .AddColumnProvider(DefaultColumnProviders.Instance)
                .AddLogger(ConsoleLogger.Default)
                // BenchmarkDotNet's validator also judges nunit.framework (referenced for AllocAssert); the code that is
                // measured is checked instead: Variant.Load refuses an unoptimized variant or harness, and the host
                // checks itself below.
                .WithOptions(ConfigOptions.DisableOptimizationsValidator)
                .WithOrderer(new ListedOrder(cases))
                .WithArtifactsPath(options.Get("artifacts"));

            var summary = BenchmarkRunner.Run<IsolatedBenchmarks>(config);
            var problems = Problems(summary).ToList();
            foreach (var p in problems) Console.Error.WriteLine("NOPE.Regression isolated: " + p);

            var byKey = catalogue.ToDictionary(c => c.Id);
            var w = ResultFile.Begin("isolated");
            w.Value("bdn_job", quick ? "quick" : "ci").BeginArray("sources");
            foreach (var (role, variant) in roles)
            {
                w.BeginObject();
                ResultFile.Describe(w, role, variant);
                w.EndObject();
            }

            w.EndArray().BeginArray("rows");
            foreach (var report in summary.Reports)
            {
                var key = (string)report.BenchmarkCase.Parameters["Case"];
                var (role, variantName, id) = IsolatedBenchmarks.Split(key);
                var c = byKey[id];
                var stats = report.ResultStatistics;
                double ops = c.OpsPerInvoke;
                w.BeginObject().Value("role", role).Value("variant", variantName);
                ResultFile.Case(w, c);
                if (stats != null)
                {
                    var ci = stats.GetConfidenceInterval(Perfolizer.Mathematics.Common.ConfidenceLevel.L999);
                    var launches = LaunchMedians(report).Select(m => m / ops).ToList();
                    w.Value("median_ns", Median(launches))
                        .BeginArray("launch_medians_ns");
                    foreach (var m in launches) w.Value(null, m);
                    w.EndArray()
                        .Value("median_all_ns", stats.Median / ops)
                        .Value("min_ns", stats.Min / ops)
                        .Value("mean_ns", stats.Mean / ops)
                        .Value("ci_lower_ns", ci.Lower / ops)
                        .Value("ci_upper_ns", ci.Upper / ops)
                        .Value("iterations", stats.N);
                }

                var bytes = report.GcStats.GetBytesAllocatedPerOperation(report.BenchmarkCase);
                if (bytes.HasValue) w.Value("alloc_b_op", bytes.Value / ops);
                w.EndObject();
            }

            w.EndArray();
            ResultFile.Save(w, options.Get("out"));
            return problems.Count == 0 ? 0 : 1;
        }

        private const int Launches = 3;

        /// <summary>The median time per invocation of each process (launch) of a case, from its measured iterations.</summary>
        private static List<double> LaunchMedians(BenchmarkReport report)
        {
            return report.AllMeasurements
                .Where(m => m.IterationMode == IterationMode.Workload && m.IterationStage == IterationStage.Actual)
                .GroupBy(m => m.LaunchIndex)
                .OrderBy(g => g.Key)
                .Select(g => Median(g.Select(m => m.Nanoseconds / m.Operations).ToList()))
                .ToList();
        }

        private static double Median(List<double> values)
        {
            values.Sort();
            var n = values.Count;
            return n == 0 ? double.NaN : n % 2 == 1 ? values[n / 2] : (values[n / 2 - 1] + values[n / 2]) / 2;
        }

        private static IEnumerable<string> Problems(Summary summary)
        {
            foreach (var error in summary.ValidationErrors.Where(e => e.IsCritical)) yield return "validation: " + error.Message;
            if (summary.Reports.Length == 0) yield return "no benchmark was run";
            foreach (var report in summary.Reports)
            {
                if (!report.BuildResult.IsBuildSuccess) yield return report.BenchmarkCase.DisplayInfo + ": build failed";
                else if (!report.Success || report.ResultStatistics == null) yield return report.BenchmarkCase.DisplayInfo + ": run failed";
            }
        }

        /// <summary>Executes the cases in the order they are listed (BenchmarkDotNet would sort the parameter values).</summary>
        private sealed class ListedOrder : IOrderer
        {
            private readonly List<string> _keys;

            public ListedOrder(List<string> keys)
            {
                _keys = keys;
            }

            public bool SeparateLogicalGroups => false;

            public IEnumerable<BenchmarkCase> GetExecutionOrder(ImmutableArray<BenchmarkCase> benchmarksCase, IEnumerable<BenchmarkLogicalGroupRule> order = null)
            {
                return benchmarksCase.OrderBy(Index);
            }

            public IEnumerable<BenchmarkCase> GetSummaryOrder(ImmutableArray<BenchmarkCase> benchmarksCases, Summary summary)
            {
                return benchmarksCases.OrderBy(Index);
            }

            public string GetHighlightGroupKey(BenchmarkCase benchmarkCase)
            {
                return null;
            }

            public string GetLogicalGroupKey(ImmutableArray<BenchmarkCase> allBenchmarksCases, BenchmarkCase benchmarkCase)
            {
                return "all";
            }

            public IEnumerable<IGrouping<string, BenchmarkCase>> GetLogicalGroupOrder(
                IEnumerable<IGrouping<string, BenchmarkCase>> logicalGroups, IEnumerable<BenchmarkLogicalGroupRule> order = null)
            {
                return logicalGroups;
            }

            private int Index(BenchmarkCase benchmarkCase)
            {
                return _keys.IndexOf((string)benchmarkCase.Parameters["Case"]);
            }
        }
    }

    /// <summary>One case per BenchmarkDotNet process: the variant is loaded in the benchmark process, by name.</summary>
    public class IsolatedBenchmarks
    {
        private Func<int> _run;
        private Variant _variant;

        internal static List<string> CaseKeys { get; set; } = new List<string>();

        [ParamsSource(nameof(Cases))]
        public string Case { get; set; }

        public static IEnumerable<string> Cases()
        {
            return CaseKeys;
        }

        [GlobalSetup]
        public void Setup()
        {
            var (_, variant, id) = Split(Case);
            _variant = Variant.Load(variant);
            _run = _variant.Cases.First(c => c.Id == id).Run;
        }

        [GlobalCleanup]
        public void Cleanup()
        {
            _variant.RequireAlone();
        }

        [Benchmark]
        public int Invoke()
        {
            return _run();
        }

        internal static string Key(string role, string variant, string id)
        {
            return role + "/" + variant + "/" + id;
        }

        internal static (string Role, string Variant, string Id) Split(string key)
        {
            var parts = key.Split('/');
            return (parts[0], parts[1], parts[2]);
        }
    }
}
