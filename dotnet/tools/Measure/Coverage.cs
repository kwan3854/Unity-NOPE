using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace NOPE.Tools.Measure
{
    /// <summary>Covered and coverable lines and branches of one source file and build region.</summary>
    internal sealed class CoverageCount
    {
        public int Lines { get; set; }

        public int LinesCovered { get; set; }

        public int Branches { get; set; }

        public int BranchesCovered { get; set; }
    }

    internal static class Coverage
    {
        /// <summary>The arguments of the dotnet test run that collects coverage of the assembly under test (coverlet.collector, Cobertura).</summary>
        public static List<string> Command(Target target, string configuration, string filter, string resultsDirectory)
        {
            var arguments = new List<string>
            {
                "test", target.TestProject.Substring("dotnet/".Length), "-c", configuration, "-f", "net9.0", "--nologo",
                "--collect:XPlat Code Coverage", "--results-directory", resultsDirectory,
            };
            if (filter != null)
            {
                arguments.Add("--filter");
                arguments.Add(filter);
            }

            arguments.Add("--");
            arguments.Add("DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include=[" + target.Assembly + "]*");
            return arguments;
        }

        private static string Rooted(string fileName, IReadOnlyList<string> bases)
        {
            if (bases.Count == 0 || Path.IsPathRooted(fileName)) return fileName;
            var candidates = bases.Select(root => Path.Combine(root, fileName)).ToList();
            return candidates.FirstOrDefault(File.Exists) ?? candidates[0];
        }

        /// <summary>Runs the tests once and returns the path of the Cobertura report.</summary>
        public static string Run(string repository, Target target, string configuration, string filter, string resultsDirectory)
        {
            if (Directory.Exists(resultsDirectory)) Directory.Delete(resultsDirectory, true);
            var output = Shell.Execute(
                "dotnet", Command(target, configuration, filter, resultsDirectory), Path.Combine(repository, "dotnet"),
                TimeSpan.FromMinutes(20), out var timedOut, out var exitCode);
            var reports = Directory.Exists(resultsDirectory)
                ? Directory.GetFiles(resultsDirectory, "coverage.cobertura.xml", SearchOption.AllDirectories)
                : Array.Empty<string>();
            if (timedOut || exitCode != 0 || reports.Length != 1)
            {
                throw new InvalidOperationException(
                    "The coverage run failed (exit code " + exitCode + ", " + reports.Length + " report(s)). The tests must pass. Output:" + Environment.NewLine
                    + (output.Length > 3000 ? output.Substring(output.Length - 3000) : output));
            }

            return reports[0];
        }

        /// <summary>
        /// Reads a Cobertura report. A line that occurs in several classes (a method and the state machine
        /// the compiler made of it) counts once, with the best count of each. A file name that is not
        /// rooted is relative to one of the report's sources (coverlet writes the common directory of the
        /// assembly's files there), which need not be the source root of the target.
        /// </summary>
        public static SortedDictionary<SourceKey, CoverageCount> Read(string reportPath, SourceMap sources)
        {
            var lines = new Dictionary<(string File, int Line), (int Hits, int Covered, int Valid)>();
            var report = XDocument.Load(reportPath);
            var bases = report.Descendants("sources").Elements("source").Select(source => source.Value).ToList();
            foreach (var type in report.Descendants("class"))
            {
                var file = sources.RelativeFile(Rooted(type.Attribute("filename").Value, bases));
                foreach (var line in type.Elements("lines").Elements("line"))
                {
                    var number = int.Parse(line.Attribute("number").Value, CultureInfo.InvariantCulture);
                    var hits = int.Parse(line.Attribute("hits").Value, CultureInfo.InvariantCulture);
                    var covered = 0;
                    var valid = 0;
                    if (string.Equals(line.Attribute("branch")?.Value, "true", StringComparison.OrdinalIgnoreCase))
                    {
                        var condition = Regex.Match(line.Attribute("condition-coverage")?.Value ?? string.Empty, @"\((\d+)/(\d+)\)");
                        if (!condition.Success) throw new InvalidDataException(reportPath + ": a branch line without condition-coverage in " + file);
                        covered = int.Parse(condition.Groups[1].Value, CultureInfo.InvariantCulture);
                        valid = int.Parse(condition.Groups[2].Value, CultureInfo.InvariantCulture);
                    }

                    lines.TryGetValue((file, number), out var previous);
                    lines[(file, number)] = (Math.Max(previous.Hits, hits), Math.Max(previous.Covered, covered), Math.Max(previous.Valid, valid));
                }
            }

            var counts = new SortedDictionary<SourceKey, CoverageCount>();
            foreach (var line in lines)
            {
                var key = sources.KeyOf(line.Key.File, line.Key.Line);
                if (!counts.TryGetValue(key, out var count)) counts[key] = count = new CoverageCount();
                count.Lines++;
                if (line.Value.Hits > 0) count.LinesCovered++;
                count.Branches += line.Value.Valid;
                count.BranchesCovered += line.Value.Covered;
            }

            return counts;
        }

        /// <summary>The table of one or more runs of the same tests: totals, and covered counts as a range over the runs.</summary>
        public static void Print(IReadOnlyList<SortedDictionary<SourceKey, CoverageCount>> runs, TextWriter writer)
        {
            var keys = new SortedSet<SourceKey>(runs.SelectMany(run => run.Keys));
            var width = Math.Max(4, keys.Count == 0 ? 0 : keys.Max(key => key.File.Length));
            writer.WriteLine("file".PadRight(width) + "  region          lines  covered      branches  covered");
            foreach (var key in keys)
            {
                writer.WriteLine(key.File.PadRight(width) + "  " + key.Region.PadRight(14) + Row(runs.Select(run => run.TryGetValue(key, out var count) ? count : new CoverageCount()).ToList()));
            }

            foreach (var region in keys.Select(key => key.Region).Distinct().ToList())
            {
                writer.WriteLine(("total " + region).PadRight(width + 16) + Row(runs.Select(run => Sum(run.Where(pair => pair.Key.Region == region).Select(pair => pair.Value))).ToList()));
            }

            writer.WriteLine("total".PadRight(width + 16) + Row(runs.Select(run => Sum(run.Values)).ToList()));
        }

        public static CoverageCount Sum(IEnumerable<CoverageCount> counts)
        {
            var sum = new CoverageCount();
            foreach (var count in counts)
            {
                sum.Lines += count.Lines;
                sum.LinesCovered += count.LinesCovered;
                sum.Branches += count.Branches;
                sum.BranchesCovered += count.BranchesCovered;
            }

            return sum;
        }

        private static string Row(IReadOnlyList<CoverageCount> runs)
        {
            return runs[0].Lines.ToString(CultureInfo.InvariantCulture).PadLeft(7) + "  "
                + Range(runs.Select(run => run.LinesCovered), runs[0].Lines).PadRight(11) + "  "
                + runs[0].Branches.ToString(CultureInfo.InvariantCulture).PadLeft(8) + "  "
                + Range(runs.Select(run => run.BranchesCovered), runs[0].Branches);
        }

        /// <summary>"12" or "12-14", followed by the percentage (of the lowest value).</summary>
        private static string Range(IEnumerable<int> values, int total)
        {
            var list = values.ToList();
            var text = list.Min() == list.Max()
                ? list.Min().ToString(CultureInfo.InvariantCulture)
                : list.Min().ToString(CultureInfo.InvariantCulture) + "-" + list.Max().ToString(CultureInfo.InvariantCulture);
            return total == 0 ? text : text + " (" + (100.0 * list.Min() / total).ToString("F1", CultureInfo.InvariantCulture) + "%)";
        }
    }
}
