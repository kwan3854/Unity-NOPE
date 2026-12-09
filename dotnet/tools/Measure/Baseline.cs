using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NOPE.Tools.ApiCoverage;

namespace NOPE.Tools.Measure
{
    /// <summary>
    /// The numbers of one source file and build region. A number that differs between runs is kept as lowest and highest.
    /// A covered count is added for each run and once more for the union of the runs (<see cref="CoverageHits"/>), which
    /// is at least every run: its range goes from the lowest single run to the union (#139).
    /// </summary>
    internal sealed class BaselineEntry
    {
        public List<int> Mutants { get; } = new List<int>();

        public List<int> Killed { get; } = new List<int>();

        public List<int> Lines { get; } = new List<int>();

        public List<int> LinesCovered { get; } = new List<int>();

        public List<int> Branches { get; } = new List<int>();

        public List<int> BranchesCovered { get; } = new List<int>();

        public int Members { get; set; }

        public int Unreferenced { get; set; }
    }

    /// <summary>
    /// docs/testing/baseline.json: today's mutation score, line and branch coverage and unreferenced
    /// public members per runtime file and build region, and the first two for the analyzers of the
    /// package. One entry per line, so that two pull requests that improve different files do not conflict.
    /// </summary>
    internal sealed class Baseline
    {
        public const string RelativePath = "docs/testing/baseline.json";

        /// <summary>The targets whose numbers the file holds, in the order they are measured.</summary>
        public static readonly IReadOnlyList<Target> Targets = new[] { Target.UniTask, Target.Awaitable, Target.Analyzers };

        private static readonly Regex MutationRunsText = new Regex(@"mutation level Complete, (\d+) run\(s\)\.", RegexOptions.CultureInvariant);
        private static readonly Regex CoverageRunsText = new Regex(@"coverlet\.collector, (\w+), (\d+) runs\.", RegexOptions.CultureInvariant);

        public SortedDictionary<SourceKey, BaselineEntry> Entries { get; } = new SortedDictionary<SourceKey, BaselineEntry>();

        public int CoverageRuns { get; set; }

        public int MutationRuns { get; set; }

        public string CoverageConfiguration { get; set; }

        public BaselineEntry Entry(SourceKey key)
        {
            if (!Entries.TryGetValue(key, out var entry)) Entries[key] = entry = new BaselineEntry();
            return entry;
        }

        /// <summary>
        /// Adds the coverage of one run of a target, or the union of its runs, restricted to the regions the target is
        /// the measurement for.
        /// </summary>
        public void AddCoverage(Target target, SortedDictionary<SourceKey, CoverageCount> run)
        {
            foreach (var pair in run.Where(pair => target.Regions.Contains(pair.Key.Region)))
            {
                var entry = Entry(pair.Key);
                entry.Lines.Add(pair.Value.Lines);
                entry.LinesCovered.Add(pair.Value.LinesCovered);
                entry.Branches.Add(pair.Value.Branches);
                entry.BranchesCovered.Add(pair.Value.BranchesCovered);
            }
        }

        public void AddMutation(Target target, MutationReport report)
        {
            foreach (var pair in report.Counts.Where(pair => target.Regions.Contains(pair.Key.Region)))
            {
                var entry = Entry(pair.Key);
                entry.Mutants.Add(pair.Value.Tested);
                entry.Killed.Add(pair.Value.Detected);
            }
        }

        public void AddMembers(Target target, IEnumerable<ApiMember> members, SourceMap sources)
        {
            foreach (var member in members)
            {
                if (member.File == null || member.Region == null)
                {
                    throw new InvalidDataException("No source location for " + member.Name + ": the baseline cannot name its file and region.");
                }

                if (!target.Regions.Contains(member.Region)) continue;
                var entry = Entry(new SourceKey(sources.RelativeFile(member.File), member.Region));
                entry.Members++;
                if (!member.Referenced) entry.Unreferenced++;
            }
        }

        /// <summary>Drops the entries that are measured on <paramref name="target"/>, before it is measured again.</summary>
        public void Remove(Target target)
        {
            foreach (var key in Entries.Keys.Where(target.Owns).ToList())
            {
                Entries.Remove(key);
            }
        }

        /// <summary>
        /// Reads a file written by <see cref="ToJson"/>: the entries, and the runs and the configuration its
        /// header names. `baseline --only TARGET` measures one target again and keeps the other entries.
        /// </summary>
        public static Baseline Load(string json)
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var mutation = MutationRunsText.Match(Text(root, "mutation"));
            var coverage = CoverageRunsText.Match(Text(root, "coverage"));
            if (!mutation.Success || !coverage.Success)
            {
                throw new InvalidDataException(RelativePath + " does not say how many runs it was measured with (mutation, coverage): it was not written by this tool.");
            }

            var baseline = new Baseline
            {
                MutationRuns = int.Parse(mutation.Groups[1].Value, CultureInfo.InvariantCulture),
                CoverageConfiguration = coverage.Groups[1].Value,
                CoverageRuns = int.Parse(coverage.Groups[2].Value, CultureInfo.InvariantCulture),
            };
            foreach (var element in root.GetProperty("entries").EnumerateArray())
            {
                var key = new SourceKey(element.GetProperty("file").GetString(), element.GetProperty("region").GetString());
                if (baseline.Entries.ContainsKey(key)) throw new InvalidDataException(RelativePath + ": " + key + " appears twice.");
                var entry = baseline.Entry(key);
                entry.Mutants.AddRange(Numbers(element, "mutants"));
                entry.Killed.AddRange(Numbers(element, "killed"));
                entry.Lines.AddRange(Numbers(element, "lines"));
                entry.LinesCovered.AddRange(Numbers(element, "linesCovered"));
                entry.Branches.AddRange(Numbers(element, "branches"));
                entry.BranchesCovered.AddRange(Numbers(element, "branchesCovered"));
                entry.Members = element.GetProperty("members").GetInt32();
                entry.Unreferenced = element.GetProperty("unreferenced").GetInt32();
            }

            return baseline;
        }

        private static string Text(JsonElement root, string name)
        {
            return root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : string.Empty;
        }

        /// <summary>A number, or the lowest and highest of a range.</summary>
        private static IEnumerable<int> Numbers(JsonElement entry, string name)
        {
            var value = entry.GetProperty(name);
            return value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Select(number => number.GetInt32()).ToList() : new List<int> { value.GetInt32() };
        }

        public string ToJson()
        {
            var text = new StringBuilder();
            text.Append("{\n");
            text.Append("  \"about\": \"Today's numbers per runtime file and build region (none = always compiled, NOPE_UNITASK, NOPE_AWAITABLE), and per source file of the analyzers. One entry per line. Written by `dotnet run -c Release --project tools/Measure -- baseline` in dotnet/ (docs/testing/README.md); do not edit by hand.\",\n");
            text.Append("  \"root\": \"" + Target.UniTask.SourceRoot + "\",\n");
            text.Append("  \"builds\": \"Regions none and NOPE_UNITASK are measured on " + Target.UniTask.Project + " with the tests of " + Target.UniTask.TestProject + "; region NOPE_AWAITABLE on " + Target.Awaitable.Project + " (the Awaitable double) with the tests of " + Target.Awaitable.TestProject + ". net9.0. Coverage and mutation leave out the tests in " + string.Join(", ", ApiScanner.NotTests) + " (test filter " + Program.SuiteFilter + "): they are not tests of the runtime.\",\n");
            text.Append("  \"analyzers\": \"A file that starts with " + Target.AnalyzerFilePrefix + " is a source of the analyzers of the package (#146) and is relative to " + Target.Analyzers.SourceRoot + ", not to root. Region none: the analyzers have no build regions. Measured on " + Target.Analyzers.Project + " with every test of " + Target.Analyzers.TestProject + " (the Roslyn 3.8.0 host). members and unreferenced are 0: their public surface is the two analyzer classes, which the compiler finds by attribute. Only these entries: dotnet run -c Release --project tools/Measure -- baseline --only analyzers\",\n");
            text.Append("  \"mutation\": \"mutants, killed. Stryker.NET " + Mutation.StrykerVersion + ", Release, mutation level Complete, " + MutationRuns.ToString(CultureInfo.InvariantCulture) + " run(s). killed counts killed and timed-out mutants; mutants counts those and the surviving and uncovered ones (ignored and non-compiling mutants are left out). Command: dotnet run -c Release --project tools/Measure -- mutation --target unitask|awaitable|analyzers\",\n");
            text.Append("  \"coverage\": \"lines, linesCovered, branches, branchesCovered. coverlet.collector, " + CoverageConfiguration + ", " + CoverageRuns.ToString(CultureInfo.InvariantCulture) + " runs. A covered count that differed is the range from the lowest single run to the union of the runs, where a line or branch counts as covered when any run covered it (#139). Command: dotnet run -c Release --project tools/Measure -- coverage --target unitask|awaitable|analyzers --configuration " + CoverageConfiguration + " --runs " + CoverageRuns.ToString(CultureInfo.InvariantCulture) + "\",\n");
            text.Append("  \"members\": \"members, unreferenced. Public members and those that no test references in IL (references from " + string.Join(", ", ApiScanner.NotTests) + " do not count). Release. Command: dotnet run -c Release --project tools/ApiCoverage -- RUNTIME.dll TESTS.dll --by-file\",\n");
            text.Append("  \"ranges\": \"A number that differed between the runs is written as [lowest, highest]; for linesCovered and branchesCovered, highest is the union of the runs.\",\n");
            text.Append("  \"entries\": [\n");
            var index = 0;
            foreach (var pair in Entries)
            {
                var entry = pair.Value;
                text.Append("    {\"file\": \"" + pair.Key.File + "\", \"region\": \"" + pair.Key.Region + "\"");
                text.Append(", \"mutants\": " + Number(entry.Mutants) + ", \"killed\": " + Number(entry.Killed));
                text.Append(", \"lines\": " + Number(entry.Lines) + ", \"linesCovered\": " + Number(entry.LinesCovered));
                text.Append(", \"branches\": " + Number(entry.Branches) + ", \"branchesCovered\": " + Number(entry.BranchesCovered));
                text.Append(", \"members\": " + entry.Members.ToString(CultureInfo.InvariantCulture) + ", \"unreferenced\": " + entry.Unreferenced.ToString(CultureInfo.InvariantCulture));
                text.Append(++index == Entries.Count ? "}\n" : "},\n");
            }

            text.Append("  ]\n");
            text.Append("}\n");
            return text.ToString();
        }

        /// <summary>0 when nothing was measured (no mutant, no coverable line), a number, or [lowest, highest].</summary>
        internal static string Number(IReadOnlyCollection<int> values)
        {
            if (values.Count == 0) return "0";
            var lowest = values.Min().ToString(CultureInfo.InvariantCulture);
            var highest = values.Max().ToString(CultureInfo.InvariantCulture);
            return lowest == highest ? lowest : "[" + lowest + ", " + highest + "]";
        }
    }
}
