using System;
using System.Linq;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;

namespace NOPE.Benchmarks
{
    public static class Program
    {
        /// <summary>
        /// Runs the selected benchmarks. Exit code 1 when anything went wrong, because BenchmarkDotNet
        /// itself exits 0 even when a benchmark throws: no benchmark selected, a validation error, a
        /// failed build, or a benchmark whose run failed or produced no result.
        /// </summary>
        public static int Main(string[] args)
        {
            var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args).ToArray();
            if (args.Any(a => a == "--list" || a == "--help" || a == "-h" || a == "--info" || a == "--version"))
            {
                return 0;
            }

            var problems = summaries.SelectMany(Problems).ToList();
            if (summaries.Sum(s => s.Reports.Length) == 0)
            {
                problems.Add("no benchmark was run (check --filter)");
            }

            foreach (var problem in problems)
            {
                Console.Error.WriteLine("NOPE.Benchmarks error: " + problem);
            }

            return problems.Count == 0 ? 0 : 1;
        }

        private static System.Collections.Generic.IEnumerable<string> Problems(Summary summary)
        {
            foreach (var error in summary.ValidationErrors.Where(e => e.IsCritical))
            {
                yield return "validation: " + error.Message;
            }

            foreach (var report in summary.Reports)
            {
                var name = report.BenchmarkCase.DisplayInfo;
                if (!report.BuildResult.IsBuildSuccess)
                {
                    yield return name + ": build failed";
                }
                else if (!report.Success || report.ExecuteResults.Any(r => !r.IsSuccess) || report.ResultStatistics == null)
                {
                    yield return name + ": run failed or produced no result";
                }
            }
        }
    }
}
