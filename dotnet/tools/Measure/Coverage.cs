using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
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

            // json names every branch (its IL offsets, path and ordinal), so the runs can be united branch by branch (#139);
            // Cobertura is the report people read, and each run's numbers from the two must agree (ReadRun).
            arguments.Add("DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=json,cobertura");
            return arguments;
        }

        private static string Rooted(string fileName, IReadOnlyList<string> bases)
        {
            if (bases.Count == 0 || Path.IsPathRooted(fileName)) return fileName;
            var candidates = bases.Select(root => Path.Combine(root, fileName)).ToList();
            return candidates.FirstOrDefault(File.Exists) ?? candidates[0];
        }

        /// <summary>
        /// Runs the tests once and returns the path of the JSON report; the Cobertura report of the same run is next to
        /// it (<see cref="CoberturaOf"/>).
        /// </summary>
        public static string Run(string repository, Target target, string configuration, string filter, string resultsDirectory)
        {
            if (Directory.Exists(resultsDirectory)) Directory.Delete(resultsDirectory, true);
            var output = Shell.Execute(
                "dotnet", Command(target, configuration, filter, resultsDirectory), Path.Combine(repository, "dotnet"),
                TimeSpan.FromMinutes(20), out var timedOut, out var exitCode);
            var reports = Directory.Exists(resultsDirectory)
                ? Directory.GetFiles(resultsDirectory, "coverage.json", SearchOption.AllDirectories)
                : Array.Empty<string>();
            if (timedOut || exitCode != 0 || reports.Length != 1 || !File.Exists(CoberturaOf(reports[0])))
            {
                throw new InvalidOperationException(
                    "The coverage run failed (exit code " + exitCode + ", " + reports.Length + " JSON report(s)). The tests must pass. Output:" + Environment.NewLine
                    + (output.Length > 3000 ? output.Substring(output.Length - 3000) : output));
            }

            return reports[0];
        }

        /// <summary>The Cobertura report that coverlet wrote next to a JSON report.</summary>
        public static string CoberturaOf(string jsonReport) => Path.Combine(Path.GetDirectoryName(jsonReport), "coverage.cobertura.xml");

        /// <summary>
        /// Reads one run: its JSON report, which names each branch, checked against the Cobertura report of the same
        /// run. The numbers of the two must be equal for every file and region, so uniting the runs changes what is
        /// counted only where the runs differ.
        /// </summary>
        public static CoverageHits ReadRun(string jsonReport, SourceMap sources)
        {
            var hits = CoverageHits.Read(jsonReport, sources);
            var fromJson = hits.Counts(sources);
            var fromCobertura = Read(CoberturaOf(jsonReport), sources);
            foreach (var key in fromJson.Keys.Union(fromCobertura.Keys).OrderBy(key => key))
            {
                var json = fromJson.TryGetValue(key, out var a) ? a : new CoverageCount();
                var cobertura = fromCobertura.TryGetValue(key, out var b) ? b : new CoverageCount();
                if (json.Lines != cobertura.Lines || json.LinesCovered != cobertura.LinesCovered || json.Branches != cobertura.Branches || json.BranchesCovered != cobertura.BranchesCovered)
                {
                    throw new InvalidDataException(
                        "The JSON and Cobertura reports of one coverage run disagree on " + key + ": " + Describe(json) + " against " + Describe(cobertura)
                        + " (" + jsonReport + ").");
                }
            }

            return hits;
        }

        private static string Describe(CoverageCount count)
        {
            return "lines " + count.LinesCovered + " of " + count.Lines + ", branches " + count.BranchesCovered + " of " + count.Branches;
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

    /// <summary>
    /// What one or more coverage runs of one build reached (#139): a line is covered when any run hit it, a branch when
    /// any run took it. coverlet's JSON report names each line by its file, class, method and number, and each branch
    /// also by its IL offsets, path and ordinal, which are the same in every run of one build. So a branch that only
    /// some runs take (an await that finds its task completed or not, depending on timing) counts once, whichever runs
    /// took it, and the union of the runs does not depend on which run was best.
    /// </summary>
    internal sealed class CoverageHits
    {
        // A line as compiled into one method (file relative to the source root, class, method, line number), and how
        // many of the united runs hit it and took each of its branches; a branch is named as coverlet names it.
        private readonly Dictionary<(string File, string Type, string Method, int Line), SiteHits> _sites =
            new Dictionary<(string File, string Type, string Method, int Line), SiteHits>();

        /// <summary>How many runs were united.</summary>
        public int Runs { get; private set; }

        /// <summary>Reads the JSON report of one run (coverlet's format: module, file, class, method; Lines and Branches).</summary>
        public static CoverageHits Read(string reportPath, SourceMap sources)
        {
            var hits = new CoverageHits { Runs = 1 };
            using var document = JsonDocument.Parse(File.ReadAllText(reportPath));
            foreach (var module in document.RootElement.EnumerateObject())
            {
                foreach (var source in module.Value.EnumerateObject())
                {
                    var file = sources.RelativeFile(source.Name);
                    foreach (var type in source.Value.EnumerateObject())
                    {
                        foreach (var method in type.Value.EnumerateObject())
                        {
                            var branches = method.Value.GetProperty("Branches").EnumerateArray().ToList();
                            foreach (var line in method.Value.GetProperty("Lines").EnumerateObject())
                            {
                                var number = int.Parse(line.Name, CultureInfo.InvariantCulture);
                                var key = (file, type.Name, method.Name, number);
                                if (hits._sites.ContainsKey(key)) throw new InvalidDataException(reportPath + ": " + Name(key) + " appears twice.");
                                var site = new SiteHits { LineRuns = line.Value.GetInt32() > 0 ? 1 : 0 };
                                foreach (var branch in branches.Where(branch => branch.GetProperty("Line").GetInt32() == number))
                                {
                                    var id = (branch.GetProperty("Offset").GetInt32(), branch.GetProperty("EndOffset").GetInt32(),
                                        branch.GetProperty("Path").GetInt32(), branch.GetProperty("Ordinal").GetInt32());
                                    if (site.BranchRuns.ContainsKey(id)) throw new InvalidDataException(reportPath + ": two branches " + Name(id) + " at " + Name(key) + ".");
                                    site.BranchRuns[id] = branch.GetProperty("Hits").GetInt32() > 0 ? 1 : 0;
                                }

                                hits._sites[key] = site;
                            }
                        }
                    }
                }
            }

            return hits;
        }

        /// <summary>Adds the runs of <paramref name="other"/>, which must have measured the same build: the same lines and branches.</summary>
        public void UnionWith(CoverageHits other)
        {
            if (Runs > 0)
            {
                var same = _sites.Count == other._sites.Count && other._sites.All(pair =>
                    _sites.TryGetValue(pair.Key, out var site) && site.BranchRuns.Count == pair.Value.BranchRuns.Count
                    && pair.Value.BranchRuns.Keys.All(site.BranchRuns.ContainsKey));
                if (!same) throw new InvalidDataException("Two coverage runs name different lines or branches: they did not measure the same build.");
            }

            foreach (var pair in other._sites)
            {
                if (!_sites.TryGetValue(pair.Key, out var site)) _sites[pair.Key] = site = new SiteHits();
                site.LineRuns += pair.Value.LineRuns;
                foreach (var branch in pair.Value.BranchRuns)
                {
                    site.BranchRuns.TryGetValue(branch.Key, out var runs);
                    site.BranchRuns[branch.Key] = runs + branch.Value;
                }
            }

            Runs += other.Runs;
        }

        /// <summary>
        /// Lines and branches per file and region, counted as coverlet's Cobertura report counts one run: a line that
        /// several methods share (a method and the state machine the compiler made of it, the accessors of a property)
        /// counts once, with the most branches any of them has there and the most that any of them took.
        /// </summary>
        public SortedDictionary<SourceKey, CoverageCount> Counts(SourceMap sources)
        {
            var counts = new SortedDictionary<SourceKey, CoverageCount>();
            foreach (var line in _sites.GroupBy(pair => (pair.Key.File, pair.Key.Line)))
            {
                var key = sources.KeyOf(line.Key.File, line.Key.Line);
                if (!counts.TryGetValue(key, out var count)) counts[key] = count = new CoverageCount();
                count.Lines++;
                if (line.Any(pair => pair.Value.LineRuns > 0)) count.LinesCovered++;
                count.Branches += line.Max(pair => pair.Value.BranchRuns.Count);
                count.BranchesCovered += line.Max(pair => pair.Value.BranchRuns.Count(branch => branch.Value > 0));
            }

            return counts;
        }

        /// <summary>The lines and branches that some of the runs reached and others did not, with the number of runs that did.</summary>
        public IReadOnlyList<string> Partial(SourceMap sources)
        {
            var partial = new List<string>();
            var sites = _sites
                .OrderBy(pair => pair.Key.File, StringComparer.Ordinal).ThenBy(pair => pair.Key.Line)
                .ThenBy(pair => pair.Key.Type, StringComparer.Ordinal).ThenBy(pair => pair.Key.Method, StringComparer.Ordinal);
            foreach (var pair in sites)
            {
                var where = Name(pair.Key) + " [" + sources.KeyOf(pair.Key.File, pair.Key.Line).Region + "]";
                if (pair.Value.LineRuns > 0 && pair.Value.LineRuns < Runs) partial.Add(where + ": the line, hit in " + pair.Value.LineRuns + " of " + Runs + " runs");
                foreach (var branch in pair.Value.BranchRuns.Where(branch => branch.Value > 0 && branch.Value < Runs).OrderBy(branch => branch.Key))
                {
                    partial.Add(where + ": the branch " + Name(branch.Key) + ", taken in " + branch.Value + " of " + Runs + " runs");
                }
            }

            return partial;
        }

        private static string Name((string File, string Type, string Method, int Line) site)
        {
            return site.File + ":" + site.Line.ToString(CultureInfo.InvariantCulture) + " in " + site.Method;
        }

        private static string Name((int Offset, int EndOffset, int Path, int Ordinal) branch)
        {
            return "IL_" + branch.Offset.ToString("x4", CultureInfo.InvariantCulture) + " to IL_" + branch.EndOffset.ToString("x4", CultureInfo.InvariantCulture)
                + " (path " + branch.Path.ToString(CultureInfo.InvariantCulture) + ", ordinal " + branch.Ordinal.ToString(CultureInfo.InvariantCulture) + ")";
        }

        private sealed class SiteHits
        {
            public int LineRuns { get; set; }

            public Dictionary<(int Offset, int EndOffset, int Path, int Ordinal), int> BranchRuns { get; } =
                new Dictionary<(int Offset, int EndOffset, int Path, int Ordinal), int>();
        }
    }
}
