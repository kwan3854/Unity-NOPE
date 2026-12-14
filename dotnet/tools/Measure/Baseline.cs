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
    /// <summary>The numbers of one source file and build region. A number that differs between runs is kept as lowest and highest.</summary>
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

        /// <summary>
        /// The file this entry's code moved from, as the pull request that moved it declares by hand (#206,
        /// docs/testing/README.md, "Moving code to another file"), or null. <see cref="Baseline.Load"/> keeps it and
        /// <see cref="Baseline.ToJson"/> writes it back; an entry measured again starts without it.
        /// </summary>
        public string MovedFrom { get; set; }
    }

    /// <summary>
    /// docs/testing/baseline.json: today's mutation score, line and branch coverage and unreferenced
    /// public members per runtime file and build region, and the first two for the analyzers of the
    /// package and their code fixes. One entry per line, so that two pull requests that improve different files do not conflict.
    /// </summary>
    internal sealed class Baseline
    {
        public const string RelativePath = "docs/testing/baseline.json";

        /// <summary>The targets whose numbers the file holds, in the order they are measured.</summary>
        public static readonly IReadOnlyList<Target> Targets = new[] { Target.UniTask, Target.Awaitable, Target.Analyzers, Target.CodeFixes };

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

        /// <summary>Adds the results of one target, restricted to the regions the target is the measurement for.</summary>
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
                entry.Mutants.AddRange(Numbers(element, key, "mutants"));
                entry.Killed.AddRange(Numbers(element, key, "killed"));
                entry.Lines.AddRange(Numbers(element, key, "lines"));
                entry.LinesCovered.AddRange(Numbers(element, key, "linesCovered"));
                entry.Branches.AddRange(Numbers(element, key, "branches"));
                entry.BranchesCovered.AddRange(Numbers(element, key, "branchesCovered"));
                entry.Members = Count(element, key, "members");
                entry.Unreferenced = Count(element, key, "unreferenced");
                if (element.TryGetProperty("movedFrom", out var movedFrom))
                {
                    var file = movedFrom.ValueKind == JsonValueKind.String ? movedFrom.GetString() : null;
                    if (string.IsNullOrEmpty(file) || file.IndexOfAny(new[] { '"', '\\' }) >= 0 || file.Any(char.IsControl))
                    {
                        throw new InvalidDataException(RelativePath + ": the movedFrom of " + key + " is not a file name: " + movedFrom.GetRawText());
                    }

                    entry.MovedFrom = file;
                }
            }

            return baseline;
        }

        private static string Text(JsonElement root, string name)
        {
            return root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : string.Empty;
        }

        /// <summary>A number, or the lowest and highest of a range: whole numbers of at least 0, as check_baseline.py reads them.</summary>
        private static IEnumerable<int> Numbers(JsonElement entry, SourceKey key, string name)
        {
            var value = entry.GetProperty(name);
            if (value.ValueKind != JsonValueKind.Array) return new List<int> { Count(entry, key, name) };
            var ends = value.EnumerateArray().Select(number => number.ValueKind == JsonValueKind.Number && number.TryGetInt32(out var n) ? n : -1).ToList();
            if (ends.Count != 2 || ends.Any(n => n < 0) || ends[0] > ends[1])
            {
                throw new InvalidDataException(RelativePath + ": the " + name + " of " + key + " is not a [lowest, highest] range of whole numbers of at least 0: " + value.GetRawText());
            }

            return ends;
        }

        private static int Count(JsonElement entry, SourceKey key, string name)
        {
            var value = entry.GetProperty(name);
            if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number) || number < 0)
            {
                throw new InvalidDataException(RelativePath + ": the " + name + " of " + key + " is not a whole number of at least 0: " + value.GetRawText());
            }

            return number;
        }

        public string ToJson()
        {
            var text = new StringBuilder();
            text.Append("{\n");
            text.Append("  \"about\": \"Today's numbers per runtime file and build region (none = always compiled, NOPE_UNITASK, NOPE_AWAITABLE), and per source file of the analyzers and of their code fixes. One entry per line. Written by `dotnet run -c Release --project tools/Measure -- baseline` in dotnet/ (docs/testing/README.md); do not edit by hand.\",\n");
            text.Append("  \"root\": \"" + Target.UniTask.SourceRoot + "\",\n");
            text.Append("  \"builds\": \"Regions none and NOPE_UNITASK are measured on " + Target.UniTask.Project + " with the tests of " + Target.UniTask.TestProject + "; region NOPE_AWAITABLE on " + Target.Awaitable.Project + " (the Awaitable double) with the tests of " + Target.Awaitable.TestProject + ". net9.0. Coverage and mutation leave out the tests in " + string.Join(", ", ApiScanner.NotTests) + " (test filter " + Program.SuiteFilter + "): they are not tests of the runtime.\",\n");
            text.Append("  \"analyzers\": \"A file that starts with " + Target.AnalyzerFilePrefix + " is a source of the analyzers of the package (#146) and is relative to " + Target.Analyzers.SourceRoot + ", not to root. Region none: the analyzers have no build regions. Measured on " + Target.Analyzers.Project + " with every test of " + Target.Analyzers.TestProject + " (the Roslyn 3.8.0 host). members and unreferenced are 0: their public surface is the analyzer classes, which the compiler finds by attribute. Only these entries: dotnet run -c Release --project tools/Measure -- baseline --only analyzers\",\n");
            text.Append("  \"codefixes\": \"A file that starts with " + Target.CodeFixFilePrefix + " is a source of the code fixes of the package (#305), relative to " + Target.CodeFixes.SourceRoot + " as the analyzers are. Region none. Measured on " + Target.CodeFixes.Project + " with every test of " + Target.CodeFixes.TestProject + ". members and unreferenced are 0: an IDE finds the fixes by attribute. Only these entries: dotnet run -c Release --project tools/Measure -- baseline --only codefixes\",\n");
            text.Append("  \"mutation\": \"mutants, killed. Stryker.NET " + Mutation.StrykerVersion + ", Release, mutation level Complete, " + MutationRuns.ToString(CultureInfo.InvariantCulture) + " run(s). killed counts killed and timed-out mutants; mutants counts those and the surviving and uncovered ones (ignored and non-compiling mutants are left out). Command: dotnet run -c Release --project tools/Measure -- mutation --target unitask|awaitable|analyzers|codefixes\",\n");
            text.Append("  \"coverage\": \"lines, linesCovered, branches, branchesCovered. coverlet.collector, " + CoverageConfiguration + ", " + CoverageRuns.ToString(CultureInfo.InvariantCulture) + " runs. Command: dotnet run -c Release --project tools/Measure -- coverage --target unitask|awaitable|analyzers|codefixes --configuration " + CoverageConfiguration + " --runs " + CoverageRuns.ToString(CultureInfo.InvariantCulture) + "\",\n");
            text.Append("  \"members\": \"members, unreferenced. Public members and those that no test references in IL (references from " + string.Join(", ", ApiScanner.NotTests) + " do not count). Release. Command: dotnet run -c Release --project tools/ApiCoverage -- RUNTIME.dll TESTS.dll --by-file\",\n");
            text.Append("  \"ranges\": \"A number that differed between the runs is written as [lowest, highest].\",\n");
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
                if (entry.MovedFrom != null) text.Append(", \"movedFrom\": \"" + entry.MovedFrom + "\"");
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
