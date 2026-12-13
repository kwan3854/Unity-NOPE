using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace NOPE.Tools.Measure
{
    /// <summary>The mutants of one source file and build region, by result.</summary>
    internal sealed class MutationCount
    {
        public int Killed { get; set; }

        public int Timeout { get; set; }

        public int Survived { get; set; }

        public int NoCoverage { get; set; }

        /// <summary>Mutants that were not tested: ignored by Stryker (for example the body of a static constructor) or not compilable.</summary>
        public int NotTested { get; set; }

        /// <summary>Killed or timed out: a test noticed the mutant.</summary>
        public int Detected => Killed + Timeout;

        /// <summary>Every mutant that was tested or should have been.</summary>
        public int Tested => Killed + Timeout + Survived + NoCoverage;
    }

    /// <summary>A mutant that no test noticed.</summary>
    internal sealed class Survivor
    {
        public SourceKey Key { get; set; }

        public int Line { get; set; }

        public string Status { get; set; }

        public string Mutator { get; set; }

        public string Replacement { get; set; }
    }

    internal sealed class MutationReport
    {
        public SortedDictionary<SourceKey, MutationCount> Counts { get; } = new SortedDictionary<SourceKey, MutationCount>();

        public List<Survivor> Survivors { get; } = new List<Survivor>();
    }

    internal static class Mutation
    {
        public const string StrykerVersion = "4.16.0";

        /// <summary>
        /// The stryker-config.json of a run. Stryker runs in the directory of the test project. A concurrency of null leaves
        /// Stryker's default, half the logical processors (Stryker.NET 4.16.0's ConcurrencyInput, although its help says all of them).
        /// </summary>
        public static string Config(Target target, string filter, int? concurrency = null)
        {
            var settings = new Dictionary<string, object>
            {
                ["project"] = target.Project,
                ["target-framework"] = "net9.0",
                ["configuration"] = "Release",
                ["mutation-level"] = "Complete",
                ["reporters"] = new[] { "json", "progress" },
            };
            if (filter != null) settings["test-case-filter"] = filter;
            if (concurrency != null) settings["concurrency"] = concurrency.Value;
            return JsonSerializer.Serialize(
                new Dictionary<string, object> { ["stryker-config"] = settings },
                new JsonSerializerOptions { WriteIndented = true });
        }

        /// <summary>Runs Stryker and returns the path of the JSON report.</summary>
        public static string Run(string repository, Target target, string filter, string outputDirectory, int? concurrency)
        {
            if (Directory.Exists(outputDirectory)) Directory.Delete(outputDirectory, true);
            Directory.CreateDirectory(outputDirectory);
            var config = Path.Combine(outputDirectory, "stryker-config.json");
            File.WriteAllText(config, Config(target, filter, concurrency));

            var dotnet = Path.Combine(repository, "dotnet");
            Shell.Execute("dotnet", new[] { "tool", "restore" }, dotnet, TimeSpan.FromMinutes(10), out _, out var restored);
            if (restored != 0) throw new InvalidOperationException("dotnet tool restore failed in " + dotnet + " (Stryker.NET is pinned in .config/dotnet-tools.json).");

            var arguments = new[] { "tool", "run", "dotnet-stryker", "--config-file", config, "--output", outputDirectory, "--skip-version-check" };
            Console.WriteLine("in " + target.TestProject + ": dotnet " + string.Join(" ", arguments));
            Shell.Execute("dotnet", arguments, Path.Combine(repository, target.TestProject), TimeSpan.FromHours(3), out var timedOut, out var exitCode, true);
            var report = Path.Combine(outputDirectory, "reports", "mutation-report.json");
            if (timedOut || !File.Exists(report))
            {
                throw new InvalidOperationException("Stryker wrote no report (exit code " + exitCode + "). See its output above.");
            }

            return report;
        }

        /// <summary>
        /// Reads Stryker's mutation-report.json. A report that is missing or not in that format fails with
        /// <see cref="InvalidDataException"/> naming the file.
        /// </summary>
        public static MutationReport Read(string reportPath, SourceMap sources)
        {
            try
            {
                return ReadReport(reportPath, sources);
            }
            catch (Exception error) when (
                error is JsonException || error is KeyNotFoundException || error is FormatException || error is OverflowException || error is InvalidOperationException
                || error is IOException)
            {
                throw new InvalidDataException("Stryker's report " + reportPath + " cannot be read: " + error.Message, error);
            }
        }

        private static MutationReport ReadReport(string reportPath, SourceMap sources)
        {
            var report = new MutationReport();
            using var document = JsonDocument.Parse(File.ReadAllText(reportPath));
            foreach (var file in document.RootElement.GetProperty("files").EnumerateObject())
            {
                foreach (var mutant in file.Value.GetProperty("mutants").EnumerateArray())
                {
                    var line = mutant.GetProperty("location").GetProperty("start").GetProperty("line").GetInt32();
                    var key = sources.KeyOf(file.Name, line);
                    if (!report.Counts.TryGetValue(key, out var count)) report.Counts[key] = count = new MutationCount();
                    var status = mutant.GetProperty("status").GetString();
                    switch (status)
                    {
                        case "Killed":
                            count.Killed++;
                            break;
                        case "Timeout":
                            count.Timeout++;
                            break;
                        case "Survived":
                            count.Survived++;
                            break;
                        case "NoCoverage":
                            count.NoCoverage++;
                            break;
                        case "Ignored":
                        case "CompileError":
                            count.NotTested++;
                            break;
                        default:
                            throw new InvalidDataException(reportPath + ": unknown mutant status '" + status + "'.");
                    }

                    if (status == "Survived" || status == "NoCoverage")
                    {
                        report.Survivors.Add(new Survivor
                        {
                            Key = key,
                            Line = line,
                            Status = status,
                            Mutator = mutant.GetProperty("mutatorName").GetString(),
                            Replacement = mutant.TryGetProperty("replacement", out var replacement) ? replacement.GetString() : string.Empty,
                        });
                    }
                }
            }

            return report;
        }

        public static void Print(MutationReport report, bool survivors, TextWriter writer)
        {
            var keys = report.Counts.Keys.ToList();
            var width = Math.Max(4, keys.Count == 0 ? 0 : keys.Max(key => key.File.Length));
            writer.WriteLine("file".PadRight(width) + "  region          killed  timeout  survived  no coverage  score");
            foreach (var pair in report.Counts)
            {
                if (pair.Value.Tested == 0) continue;
                writer.WriteLine(pair.Key.File.PadRight(width) + "  " + pair.Key.Region.PadRight(14) + Row(pair.Value));
            }

            foreach (var region in keys.Select(key => key.Region).Distinct().ToList())
            {
                writer.WriteLine(("total " + region).PadRight(width + 16) + Row(Sum(report.Counts.Where(pair => pair.Key.Region == region).Select(pair => pair.Value))));
            }

            var total = Sum(report.Counts.Values);
            writer.WriteLine("total".PadRight(width + 16) + Row(total));
            writer.WriteLine();
            writer.WriteLine(
                "mutation score: " + Score(total) + " (" + total.Detected + " of " + total.Tested + " mutants; "
                + total.NotTested + " more were ignored or did not compile)");

            if (!survivors) return;
            writer.WriteLine();
            writer.WriteLine("mutants that no test noticed:");
            foreach (var survivor in report.Survivors.OrderBy(survivor => survivor.Key).ThenBy(survivor => survivor.Line))
            {
                writer.WriteLine(
                    "  " + survivor.Key.File + ":" + survivor.Line + "  " + survivor.Status + "  " + survivor.Mutator + "  -> "
                    + survivor.Replacement.Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal));
            }
        }

        public static MutationCount Sum(IEnumerable<MutationCount> counts)
        {
            var sum = new MutationCount();
            foreach (var count in counts)
            {
                sum.Killed += count.Killed;
                sum.Timeout += count.Timeout;
                sum.Survived += count.Survived;
                sum.NoCoverage += count.NoCoverage;
                sum.NotTested += count.NotTested;
            }

            return sum;
        }

        public static string Score(MutationCount count)
        {
            return count.Tested == 0 ? "-" : (100.0 * count.Detected / count.Tested).ToString("F1", CultureInfo.InvariantCulture) + "%";
        }

        private static string Row(MutationCount count)
        {
            return count.Killed.ToString(CultureInfo.InvariantCulture).PadLeft(8)
                + count.Timeout.ToString(CultureInfo.InvariantCulture).PadLeft(9)
                + count.Survived.ToString(CultureInfo.InvariantCulture).PadLeft(10)
                + count.NoCoverage.ToString(CultureInfo.InvariantCulture).PadLeft(13)
                + "  " + Score(count);
        }
    }
}
