using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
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
        /// <summary>
        /// The arguments of the dotnet test run that collects coverage of the assembly under test with coverlet.collector,
        /// which writes a JSON and a Cobertura report of the run.
        /// </summary>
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

            // json names every branch (its IL offsets, path and ordinal), so the runs can be compared branch by branch and
            // what only some of them reached can be named (#139); Cobertura is the report people read, and each run's
            // numbers from the two must agree (ReadRun).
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
            if (timedOut || exitCode != 0 || reports.Length != 1)
            {
                throw new InvalidOperationException(
                    "The coverage run failed (" + (timedOut ? "timed out" : "exit code " + exitCode) + ", " + reports.Length + " JSON report(s) in " + resultsDirectory
                    + "). The tests must pass. Output:" + Environment.NewLine + (output.Length > 3000 ? output.Substring(output.Length - 3000) : output));
            }

            if (!File.Exists(CoberturaOf(reports[0])))
            {
                throw new InvalidOperationException("The coverage run wrote " + reports[0] + " but not its Cobertura report " + CoberturaOf(reports[0]) + ".");
            }

            return reports[0];
        }

        /// <summary>The Cobertura report that coverlet wrote next to a JSON report.</summary>
        public static string CoberturaOf(string jsonReport) => Path.Combine(Path.GetDirectoryName(jsonReport), "coverage.cobertura.xml");

        /// <summary>
        /// Reads run <paramref name="run"/>: its JSON report, which names each branch, checked against the Cobertura report
        /// of the same run line by line (hit or not, branches and branches taken, and the same lines in both), so two
        /// differences that cancel out in the totals of a file still fail. The counts of a run are then the same whichever
        /// report they come from. A report that is missing or cannot be read, and two reports that disagree, fail with the
        /// number of the run and the file (<see cref="InvalidDataException"/>).
        /// </summary>
        public static CoverageHits ReadRun(string jsonReport, SourceMap sources, int run)
        {
            var cobertura = CoberturaOf(jsonReport);
            try
            {
                var hits = CoverageHits.Read(jsonReport, sources);
                var fromJson = hits.Lines();
                var fromCobertura = ReadLines(cobertura, sources);
                var lines = fromJson.Keys.Union(fromCobertura.Keys).OrderBy(line => line.File, StringComparer.Ordinal).ThenBy(line => line.Line);
                foreach (var line in lines)
                {
                    var a = fromJson.TryGetValue(line, out var json) ? Describe(json.Hits > 0, json.Covered, json.Valid) : "not listed";
                    var b = fromCobertura.TryGetValue(line, out var other) ? Describe(other.Hits > 0, other.Covered, other.Valid) : "not listed";
                    if (a != b)
                    {
                        throw new InvalidDataException(
                            "the JSON and Cobertura reports disagree on " + line.File + ":" + line.Line.ToString(CultureInfo.InvariantCulture) + " ["
                            + sources.KeyOf(line.File, line.Line).Region + "]: " + a + " against " + b + " (" + jsonReport + ").");
                    }
                }

                return hits;
            }
            catch (InvalidDataException error)
            {
                throw new InvalidDataException("Coverage run " + run.ToString(CultureInfo.InvariantCulture) + ": " + error.Message, error);
            }
            catch (Exception error) when (error is XmlException || error is FormatException || error is OverflowException || error is IOException)
            {
                throw new InvalidDataException(
                    "Coverage run " + run.ToString(CultureInfo.InvariantCulture) + ": the Cobertura report " + cobertura + " cannot be read: " + error.Message, error);
            }
        }

        private static string Describe(bool hit, int covered, int valid)
        {
            return (hit ? "hit" : "not hit") + ", branches " + covered.ToString(CultureInfo.InvariantCulture) + " of " + valid.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Reads a Cobertura report. A line that occurs in several classes (a method and the state machine
        /// the compiler made of it) counts once, with the best count of each. A file name that is not
        /// rooted is relative to one of the report's sources (coverlet writes the common directory of the
        /// assembly's files there), which need not be the source root of the target.
        /// </summary>
        public static SortedDictionary<SourceKey, CoverageCount> Read(string reportPath, SourceMap sources)
        {
            return RollUp(ReadLines(reportPath, sources), sources);
        }

        /// <summary>
        /// The lines of a Cobertura report by file (relative to the source root) and number: the best hit count, and the
        /// most branches taken and the most branches of the classes that list the line.
        /// </summary>
        public static Dictionary<(string File, int Line), (int Hits, int Covered, int Valid)> ReadLines(string reportPath, SourceMap sources)
        {
            var lines = new Dictionary<(string File, int Line), (int Hits, int Covered, int Valid)>();
            var report = XDocument.Load(reportPath);
            var bases = report.Descendants("sources").Elements("source").Select(source => source.Value).ToList();
            foreach (var type in report.Descendants("class"))
            {
                var filename = type.Attribute("filename")?.Value;
                if (string.IsNullOrEmpty(filename))
                {
                    throw new InvalidDataException("the Cobertura report " + reportPath + " cannot be read: a <class> element has no 'filename' attribute");
                }

                var file = sources.RelativeFile(Rooted(filename, bases));
                foreach (var line in type.Elements("lines").Elements("line"))
                {
                    var numberValue = line.Attribute("number")?.Value;
                    if (string.IsNullOrEmpty(numberValue))
                    {
                        throw new InvalidDataException("the Cobertura report " + reportPath + " cannot be read: a <line> element in " + file + " has no 'number' attribute");
                    }

                    if (!int.TryParse(numberValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                    {
                        throw new InvalidDataException("the Cobertura report " + reportPath + " cannot be read: a <line> element in " + file + " has a non-integer 'number' attribute '" + numberValue + "'");
                    }

                    var hitsValue = line.Attribute("hits")?.Value;
                    if (string.IsNullOrEmpty(hitsValue))
                    {
                        throw new InvalidDataException("the Cobertura report " + reportPath + " cannot be read: a <line> element in " + file + " (line " + numberValue + ") has no 'hits' attribute");
                    }

                    if (!int.TryParse(hitsValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hits))
                    {
                        throw new InvalidDataException("the Cobertura report " + reportPath + " cannot be read: a <line> element in " + file + " (line " + numberValue + ") has a non-integer 'hits' attribute '" + hitsValue + "'");
                    }

                    var covered = 0;
                    var valid = 0;
                    if (string.Equals(line.Attribute("branch")?.Value, "true", StringComparison.OrdinalIgnoreCase))
                    {
                        var conditionValue = line.Attribute("condition-coverage")?.Value ?? string.Empty;
                        var condition = Regex.Match(conditionValue, @"\((\d+)/(\d+)\)");
                        if (!condition.Success) throw new InvalidDataException(reportPath + ": a branch line without condition-coverage in " + file);
                        if (!int.TryParse(condition.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out covered)
                            || !int.TryParse(condition.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out valid))
                        {
                            throw new InvalidDataException("the Cobertura report " + reportPath + " cannot be read: a branch line in " + file + " (line " + numberValue + ") has an out-of-range 'condition-coverage' attribute '" + conditionValue + "'");
                        }
                    }

                    lines.TryGetValue((file, number), out var previous);
                    lines[(file, number)] = (Math.Max(previous.Hits, hits), Math.Max(previous.Covered, covered), Math.Max(previous.Valid, valid));
                }
            }

            return lines;
        }

        /// <summary>Lines and branches per file and region, from the lines of one report.</summary>
        public static SortedDictionary<SourceKey, CoverageCount> RollUp(
            IEnumerable<KeyValuePair<(string File, int Line), (int Hits, int Covered, int Valid)>> lines, SourceMap sources)
        {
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
    /// What one or more coverage runs of one build reached, line by line and branch by branch (#139). coverlet's JSON
    /// report names each line by its file, class, method and number, and each branch also by its IL offsets, path and
    /// ordinal, which are the same in every run of one build; so the runs can be compared branch by branch. The counts
    /// of one run (<see cref="Counts"/> of what <see cref="Read"/> returns) are what the baseline and the gates use.
    /// United (<see cref="UnionWith"/>: a line covered when any run hit it, a branch when any run took it), the runs
    /// name what only some of them reached (<see cref="Partial"/>), such as an await that finds its task completed or
    /// not depending on timing. That is information: the gates never count the union (docs/testing/README.md).
    /// </summary>
    internal sealed class CoverageHits
    {
        // A line as compiled into one method (file relative to the source root, class, method, line number), and how
        // many of the united runs hit it and took each of its branches; a branch is named as coverlet names it.
        private readonly Dictionary<(string File, string Type, string Method, int Line), SiteHits> _sites =
            new Dictionary<(string File, string Type, string Method, int Line), SiteHits>();

        /// <summary>How many runs were united.</summary>
        public int Runs { get; private set; }

        /// <summary>
        /// Reads the JSON report of one run (coverlet's format: module, file, class, method; Lines and Branches). A report
        /// that is not in that format fails with <see cref="InvalidDataException"/> naming the file.
        /// </summary>
        public static CoverageHits Read(string reportPath, SourceMap sources)
        {
            try
            {
                return ReadReport(reportPath, sources);
            }
            catch (Exception error) when (
                error is JsonException || error is KeyNotFoundException || error is FormatException || error is OverflowException || error is InvalidOperationException
                || error is IOException)
            {
                throw new InvalidDataException("coverlet's JSON report " + reportPath + " cannot be read: " + error.Message, error);
            }
        }

        private static CoverageHits ReadReport(string reportPath, SourceMap sources)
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
                            // Every branch object is read, so a malformed one fails even where it does not count. A branch
                            // counts on its line only when the method lists that line in Lines, as in coverlet's Cobertura
                            // report: its CoberturaReporter skips a method whose Lines is empty and reports, for each line in
                            // Lines, the branches on that line. Coverlet 6.0.4 writes such branches for the lambda state
                            // machines of ResultExtensions.BindSafe.cs (<<BindSafe>b__0>d::MoveNext: no line, two branches),
                            // whose lines Cobertura lists without a branch under the lambda. ReadRun compares the two reports
                            // line by line, so a branch that one counts and the other does not fails the run.
                            var branches = method.Value.GetProperty("Branches").EnumerateArray().Select(branch => (
                                Line: branch.GetProperty("Line").GetInt32(),
                                Id: (branch.GetProperty("Offset").GetInt32(), branch.GetProperty("EndOffset").GetInt32(), branch.GetProperty("Path").GetInt32(), branch.GetProperty("Ordinal").GetInt32()),
                                Taken: branch.GetProperty("Hits").GetInt32() > 0)).ToList();
                            foreach (var line in method.Value.GetProperty("Lines").EnumerateObject())
                            {
                                var number = int.Parse(line.Name, CultureInfo.InvariantCulture);
                                var key = (file, type.Name, method.Name, number);
                                if (hits._sites.ContainsKey(key)) throw new InvalidDataException(reportPath + ": " + Name(key) + " appears twice.");
                                var site = new SiteHits { LineRuns = line.Value.GetInt32() > 0 ? 1 : 0 };
                                foreach (var branch in branches.Where(branch => branch.Line == number))
                                {
                                    if (site.BranchRuns.ContainsKey(branch.Id)) throw new InvalidDataException(reportPath + ": two branches " + Name(branch.Id) + " at " + Name(key) + ".");
                                    site.BranchRuns[branch.Id] = branch.Taken ? 1 : 0;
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
            return Coverage.RollUp(Lines(), sources);
        }

        /// <summary>
        /// The lines by file and number, as <see cref="Coverage.ReadLines"/> reads them from a Cobertura report: hit (1) or
        /// not (0), and the most branches taken and the most branches of the methods that share the line.
        /// </summary>
        public Dictionary<(string File, int Line), (int Hits, int Covered, int Valid)> Lines()
        {
            return _sites.GroupBy(pair => (pair.Key.File, pair.Key.Line)).ToDictionary(
                line => line.Key,
                line => (line.Any(pair => pair.Value.LineRuns > 0) ? 1 : 0, line.Max(pair => pair.Value.BranchRuns.Count(branch => branch.Value > 0)),
                    line.Max(pair => pair.Value.BranchRuns.Count)));
        }

        /// <summary>
        /// Per file and region, the lines and branches that some of the runs reached and others did not, with the number
        /// of runs that did; a file and region every run reached alike is not listed.
        /// </summary>
        public SortedDictionary<SourceKey, List<string>> Partial(SourceMap sources)
        {
            var partial = new SortedDictionary<SourceKey, List<string>>();
            var sites = _sites
                .OrderBy(pair => pair.Key.File, StringComparer.Ordinal).ThenBy(pair => pair.Key.Line)
                .ThenBy(pair => pair.Key.Type, StringComparer.Ordinal).ThenBy(pair => pair.Key.Method, StringComparer.Ordinal);
            foreach (var pair in sites)
            {
                var key = sources.KeyOf(pair.Key.File, pair.Key.Line);
                var where = Name(pair.Key) + " [" + key.Region + "]";
                var found = new List<string>();
                if (pair.Value.LineRuns > 0 && pair.Value.LineRuns < Runs) found.Add(where + ": the line, hit in " + pair.Value.LineRuns + " of " + Runs + " runs");
                foreach (var branch in pair.Value.BranchRuns.Where(branch => branch.Value > 0 && branch.Value < Runs).OrderBy(branch => branch.Key))
                {
                    found.Add(where + ": the branch " + Name(branch.Key) + ", taken in " + branch.Value + " of " + Runs + " runs");
                }

                if (found.Count == 0) continue;
                if (!partial.TryGetValue(key, out var list)) partial[key] = list = new List<string>();
                list.AddRange(found);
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

    /// <summary>
    /// The entries (file and region) on which the coverage runs of one measurement differed, for the job summary of the
    /// suite gates (#139): each run's covered counts, the union's (a line covered when any run hit it, a branch when any
    /// run took it), and the lines and branches that only some runs reached. Information only: the gates compare each
    /// measurement's best single run (Measure baseline --coverage-differences, .github/scripts/check_baseline.py).
    /// </summary>
    internal sealed class CoverageDifferences
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        private readonly SortedDictionary<SourceKey, Difference> _entries = new SortedDictionary<SourceKey, Difference>();

        /// <summary>The runs of each target; every target of one measurement has the same number.</summary>
        public int Runs { get; set; }

        /// <summary>The entries listed so far.</summary>
        public IReadOnlyCollection<SourceKey> Keys => _entries.Keys;

        /// <summary>
        /// Adds the entries of <paramref name="target"/> on which its runs differed: <paramref name="runs"/> holds the counts
        /// of each run alone, <paramref name="union"/> the same runs united.
        /// </summary>
        public void Add(Target target, IReadOnlyList<SortedDictionary<SourceKey, CoverageCount>> runs, CoverageHits union, SourceMap sources)
        {
            if (runs.Count != union.Runs) throw new ArgumentException("the union is not of these " + runs.Count + " runs", nameof(union));
            var united = union.Counts(sources);
            foreach (var pair in union.Partial(sources).Where(pair => target.Regions.Contains(pair.Key.Region)))
            {
                _entries[pair.Key] = new Difference
                {
                    Runs = runs.Select(run => run.TryGetValue(pair.Key, out var count) ? count : new CoverageCount()).ToList(),
                    Union = united[pair.Key],
                    Partial = pair.Value,
                };
            }
        }

        public string ToJson()
        {
            var document = new
            {
                about = "The entries on which the coverage runs of this measurement differed (#139): linesCovered and branchesCovered of each run, "
                    + "the union of the runs (a line covered when any run hit it, a branch when any run took it), and what only some runs reached. "
                    + "Information only: the gates compare the best single run. Written by Measure baseline --coverage-differences.",
                runs = Runs,
                entries = _entries.Select(pair => new
                {
                    file = pair.Key.File,
                    region = pair.Key.Region,
                    lines = pair.Value.Union.Lines,
                    linesCovered = pair.Value.Runs.Select(run => run.LinesCovered).ToList(),
                    linesUnited = pair.Value.Union.LinesCovered,
                    branches = pair.Value.Union.Branches,
                    branchesCovered = pair.Value.Runs.Select(run => run.BranchesCovered).ToList(),
                    branchesUnited = pair.Value.Union.BranchesCovered,
                    partial = pair.Value.Partial,
                }).ToList(),
            };
            return JsonSerializer.Serialize(document, Options) + "\n";
        }

        private sealed class Difference
        {
            public List<CoverageCount> Runs { get; set; }

            public CoverageCount Union { get; set; }

            public List<string> Partial { get; set; }
        }
    }
}
