using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Xml;
using NOPE.Tools.ApiCoverage;

namespace NOPE.Tools.Measure
{
    /// <summary>
    /// The measurements of docs/testing, each summarized per source file and build region.
    ///
    ///   Measure coverage [--target unitask|awaitable|analyzers|codefixes] [--configuration Debug|Release] [--runs N]
    ///   Measure mutation [--target unitask|awaitable|kit|analyzers|codefixes] [--survivors] [--report FILE] [--concurrency N]
    ///   Measure baseline [--runs N] [--mutation-runs N] [--configuration Debug|Release] [--reuse-mutation] [--only TARGET] [--output FILE]
    ///                    [--coverage-differences FILE] [--concurrency N]
    ///
    /// coverage   Runs the tests of the target with coverlet and prints lines and branches, covered and
    ///            total. With --runs, each run's totals, then per file the covered counts from the lowest
    ///            to the highest single run, and the lines and branches that only some runs reached, with
    ///            the union of the runs (a line or branch any run covered) as information (#139).
    /// mutation   Runs Stryker.NET (pinned in dotnet/.config/dotnet-tools.json) and prints killed,
    ///            survived and uncovered mutants and the score. --survivors also lists every mutant that
    ///            no test noticed. --report summarizes an existing mutation-report.json instead of running.
    /// baseline   Runs everything for the targets unitask, awaitable, analyzers and codefixes and writes
    ///            docs/testing/baseline.json. Coverage runs 20 times and mutation 3 times by default (--runs,
    ///            --mutation-runs); a number that differs between the runs is written as a range [lowest,
    ///            highest] of single runs. The CI gate compares the best single run of its 5 with the lowest
    ///            of these 20. The union of the runs is never written there (#139).
    ///            --reuse-mutation takes the Stryker reports of earlier runs from dotnet/artifacts/measure.
    ///            --only measures one of the four targets again and keeps the entries of the others as
    ///            they are in the file, with the runs and the configuration the file was written with.
    ///            --output writes the file elsewhere (the CI gates write their measurement next to the
    ///            committed baseline and compare the two, .github/scripts/check_baseline.py).
    ///            --coverage-differences writes the entries on which the coverage runs differed: each run's
    ///            covered counts, the union's and what only some runs reached (CoverageDifferences). The CI
    ///            gates show them as warnings; they are information and change no comparison.
    /// --concurrency  (mutation, baseline) The test sessions Stryker runs at once. Without it, Stryker takes half the
    ///            logical processors; the CI gates give every core of the runner. It changes how long a run takes,
    ///            not which mutants it tests.
    ///
    /// Runtime targets run every test of the test project except the kit's self-tests and the allocation
    /// suite (SuiteFilter). The kit, the analyzers and the codefixes targets run all of their tests.
    /// Raw reports are kept under dotnet/artifacts/measure (not committed).
    /// </summary>
    internal static class Program
    {
        /// <summary>
        /// The tests of the runtime: every test of the test project except the kit's self-tests and the allocation
        /// suite (<see cref="ApiScanner.NotTests"/>). They do not count toward the runtime's score (test-architecture.md §9).
        /// </summary>
        internal static readonly string SuiteFilter = string.Join("&", ApiScanner.NotTests.Select(name => "FullyQualifiedName!~" + name + "."));

        /// <summary>The dotnet test filter of a target; null runs every test.</summary>
        internal static string FilterOf(Target target)
        {
            return target.IsRuntime ? SuiteFilter : null;
        }

        /// <summary>
        /// Runs a command. Exit code 0 on success, 2 on a usage error or an input that cannot be read (a missing or malformed
        /// report, two reports of one run that disagree), with a one-line message on standard error.
        /// </summary>
        internal static int Main(string[] args)
        {
            if (args.Length == 0) return Usage("no command");
            var options = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 1; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--survivors":
                    case "--reuse-mutation":
                        options[args[i]] = "true";
                        break;
                    case "--target":
                    case "--configuration":
                    case "--runs":
                    case "--mutation-runs":
                    case "--report":
                    case "--only":
                    case "--output":
                    case "--coverage-differences":
                    case "--concurrency":
                        if (i + 1 >= args.Length) return Usage("missing value for " + args[i]);
                        options[args[i]] = args[i + 1];
                        i++;
                        break;
                    default:
                        return Usage("unknown option: " + args[i]);
                }
            }

            try
            {
                var repository = Shell.FindRepositoryRoot(Path.Combine("dotnet", "NOPE.sln"));
                var target = Target.Named(Option(options, "--target", "unitask"));
                var filter = FilterOf(target);
                var configuration = Option(options, "--configuration", "Debug");
                var runs = int.Parse(Option(options, "--runs", args[0] == "baseline" ? "20" : "1"), CultureInfo.InvariantCulture);
                int? concurrency = null;
                if (options.TryGetValue("--concurrency", out var given))
                {
                    concurrency = int.Parse(given, CultureInfo.InvariantCulture);
                    if (concurrency < 1) return Usage("--concurrency must be at least 1");
                }

                switch (args[0])
                {
                    case "coverage":
                        return CoverageCommand(repository, target, filter, configuration, runs);
                    case "mutation":
                        return MutationCommand(repository, target, filter, options.ContainsKey("--survivors"), Option(options, "--report", null), concurrency);
                    case "baseline":
                        if (options.ContainsKey("--only") && (options.ContainsKey("--runs") || options.ContainsKey("--mutation-runs") || options.ContainsKey("--configuration")))
                        {
                            return Usage("--only measures with the runs and the configuration of the existing file");
                        }

                        var mutationRuns = int.Parse(Option(options, "--mutation-runs", "3"), CultureInfo.InvariantCulture);
                        return BaselineCommand(
                            repository, configuration, runs, mutationRuns, options.ContainsKey("--reuse-mutation"), Option(options, "--only", null),
                            Option(options, "--output", null), Option(options, "--coverage-differences", null), concurrency);
                    default:
                        return Usage("unknown command: " + args[0]);
                }
            }
            catch (Exception error) when (
                error is InvalidOperationException || error is InvalidDataException || error is ArgumentException || error is NotSupportedException
                || error is IOException || error is JsonException || error is KeyNotFoundException || error is FormatException || error is OverflowException
                || error is XmlException)
            {
                Console.Error.WriteLine(error.Message);
                return 2;
            }
        }

        private static int CoverageCommand(string repository, Target target, string filter, string configuration, int runs)
        {
            if (target == Target.Kit) return Usage("coverage is measured for the targets unitask, awaitable, analyzers and codefixes");
            var sources = SourceMap.Of(repository, target);
            var results = new List<SortedDictionary<SourceKey, CoverageCount>>();
            var union = new CoverageHits();
            for (var run = 1; run <= runs; run++)
            {
                var directory = Path.Combine(Artifacts(repository), "coverage-" + target.Name + "-suite-" + configuration + "-" + run.ToString(CultureInfo.InvariantCulture));
                if (run == 1) Console.WriteLine("in dotnet: dotnet " + string.Join(" ", Coverage.Command(target, configuration, filter, directory).Select(Quote)));
                var hits = Coverage.ReadRun(Coverage.Run(repository, target, configuration, filter, directory), sources, run);
                results.Add(hits.Counts(sources));
                var total = Coverage.Sum(results[results.Count - 1].Values);
                Console.WriteLine(
                    "run " + run.ToString(CultureInfo.InvariantCulture) + ": " + total.LinesCovered + " of " + total.Lines + " lines, "
                    + total.BranchesCovered + " of " + total.Branches + " branches");
                union.UnionWith(hits);
            }

            Console.WriteLine();
            Console.WriteLine(
                target.Name + " build, suite tests, " + configuration + ", " + runs.ToString(CultureInfo.InvariantCulture)
                + " run(s), covered from the lowest to the highest single run; files in " + target.SourceRoot);
            Coverage.Print(results, Console.Out);
            PrintPartial(results, union, sources, Console.Out);
            return 0;
        }

        /// <summary>
        /// Adds the coverage runs of one target to the baseline, each run alone: an entry becomes [lowest, highest] of single
        /// runs, and the gate counts the best single run. The entries on which the runs differed go to
        /// <paramref name="differences"/> with the union of the runs, and to <paramref name="log"/>: information only, the
        /// union is never added to the baseline (#139).
        /// </summary>
        internal static void AddCoverageRuns(
            Baseline baseline, CoverageDifferences differences, Target target, IReadOnlyList<CoverageHits> runs, SourceMap sources, TextWriter log)
        {
            var results = new List<SortedDictionary<SourceKey, CoverageCount>>();
            var union = new CoverageHits();
            foreach (var run in runs)
            {
                results.Add(run.Counts(sources));
                baseline.AddCoverage(target, results[results.Count - 1]);
                union.UnionWith(run);
            }

            differences.Add(target, results, union, sources);
            PrintPartial(results, union, sources, log);
        }

        /// <summary>
        /// Lists what only some of the runs reached, per file and region, with each run's covered counts and the union's:
        /// what makes a single run's numbers vary (#139). Information only; no gate counts the union.
        /// </summary>
        private static void PrintPartial(IReadOnlyList<SortedDictionary<SourceKey, CoverageCount>> runs, CoverageHits union, SourceMap sources, TextWriter log)
        {
            if (union.Runs < 2) return;
            var partial = union.Partial(sources);
            var united = union.Counts(sources);
            log.WriteLine();
            log.WriteLine(
                partial.Count == 0
                    ? "Every run reached the same lines and branches."
                    : "Reached by only some of the " + union.Runs.ToString(CultureInfo.InvariantCulture) + " runs (information: the gates count the best single run, not the union):");
            foreach (var pair in partial)
            {
                var each = runs.Select(run => run.TryGetValue(pair.Key, out var count) ? count : new CoverageCount()).ToList();
                log.WriteLine(
                    "  " + pair.Key + ": lines covered " + string.Join(", ", each.Select(count => count.LinesCovered)) + " (united " + united[pair.Key].LinesCovered
                    + " of " + united[pair.Key].Lines + "), branches covered " + string.Join(", ", each.Select(count => count.BranchesCovered)) + " (united "
                    + united[pair.Key].BranchesCovered + " of " + united[pair.Key].Branches + ")");
                foreach (var line in pair.Value)
                {
                    log.WriteLine("    " + line);
                }
            }
        }

        private static int MutationCommand(string repository, Target target, string filter, bool survivors, string reportPath, int? concurrency)
        {
            var sources = SourceMap.Of(repository, target);
            if (reportPath == null)
            {
                reportPath = Mutation.Run(repository, target, filter, MutationDirectory(repository, target, 1), concurrency);
                RestoreUnmutatedBuild(repository, target);
            }

            Console.WriteLine();
            Console.WriteLine(target.Name + " build, suite tests, Stryker.NET " + Mutation.StrykerVersion + ", Release, mutation level Complete; files in " + target.SourceRoot);
            Mutation.Print(Mutation.Read(reportPath, sources), survivors, Console.Out);
            return 0;
        }

        private static int BaselineCommand(
            string repository, string configuration, int runs, int mutationRuns, bool reuseMutation, string only, string output, string differencesOutput,
            int? concurrency)
        {
            var path = Path.Combine(repository, Baseline.RelativePath);
            Baseline baseline;
            IReadOnlyList<Target> targets;
            if (only == null)
            {
                baseline = new Baseline { CoverageRuns = runs, MutationRuns = mutationRuns, CoverageConfiguration = configuration };
                targets = Baseline.Targets;
            }
            else
            {
                var one = Target.Named(only);
                if (!Baseline.Targets.Contains(one)) return Usage("the baseline has no entries of the target " + only);
                baseline = Baseline.Load(File.ReadAllText(path));
                baseline.Remove(one);
                targets = new[] { one };
                runs = baseline.CoverageRuns;
                mutationRuns = baseline.MutationRuns;
                configuration = baseline.CoverageConfiguration;
            }

            var differences = new CoverageDifferences { Runs = runs };

            foreach (var target in targets)
            {
                var sources = SourceMap.Of(repository, target);
                var filter = FilterOf(target);

                Build(repository, target);
                if (target.IsRuntime)
                {
                    Console.WriteLine("== " + target.Name + ": public members ==");
                    var bin = Path.Combine(repository, target.TestProject, "bin", "Release", "net9.0");
                    var members = ApiScanner.Scan(
                        Path.Combine(bin, target.Assembly + ".dll"), new[] { Path.Combine(bin, target.TestAssembly) },
                        ApiScanner.NotTests.ToList(), null, true);
                    baseline.AddMembers(target, members, sources);
                }

                Console.WriteLine("== " + target.Name + ": coverage, " + runs.ToString(CultureInfo.InvariantCulture) + " run(s) ==");
                var hits = new List<CoverageHits>();
                for (var run = 1; run <= runs; run++)
                {
                    var directory = Path.Combine(Artifacts(repository), "coverage-" + target.Name + "-suite-" + configuration + "-" + run.ToString(CultureInfo.InvariantCulture));
                    hits.Add(Coverage.ReadRun(Coverage.Run(repository, target, configuration, filter, directory), sources, run));
                }

                AddCoverageRuns(baseline, differences, target, hits, sources, Console.Out);

                Console.WriteLine("== " + target.Name + ": mutation, " + mutationRuns.ToString(CultureInfo.InvariantCulture) + " run(s) ==");
                for (var run = 1; run <= mutationRuns; run++)
                {
                    var directory = MutationDirectory(repository, target, run);
                    var report = Path.Combine(directory, "reports", "mutation-report.json");
                    if (reuseMutation && File.Exists(report)) Console.WriteLine("REUSING " + report + " (written " + File.GetLastWriteTime(report).ToString("u", CultureInfo.InvariantCulture) + ")");
                    else report = Mutation.Run(repository, target, filter, directory, concurrency);
                    baseline.AddMutation(target, Mutation.Read(report, sources));
                }

                RestoreUnmutatedBuild(repository, target);
            }

            if (output != null) path = Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, baseline.ToJson());
            Console.WriteLine("written: " + path + " (" + baseline.Entries.Count.ToString(CultureInfo.InvariantCulture) + " entries)");
            if (differencesOutput != null)
            {
                var differencesPath = Path.GetFullPath(differencesOutput);
                Directory.CreateDirectory(Path.GetDirectoryName(differencesPath));
                File.WriteAllText(differencesPath, differences.ToJson());
                Console.WriteLine(
                    "written: " + differencesPath + " (" + differences.Keys.Count.ToString(CultureInfo.InvariantCulture) + " entries on which the coverage runs differed)");
            }

            return 0;
        }

        private static string MutationDirectory(string repository, Target target, int run)
        {
            return Path.Combine(Artifacts(repository), "mutation-" + target.Name + "-suite" + (run == 1 ? string.Empty : "-" + run.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>Stryker leaves its mutated assembly in the output directory of the test project; a build puts the real one back.</summary>
        private static void RestoreUnmutatedBuild(string repository, Target target)
        {
            var bin = Path.Combine(repository, target.TestProject, "bin", "Release", "net9.0");
            foreach (var extension in new[] { ".dll", ".pdb" })
            {
                File.Delete(Path.Combine(bin, target.Assembly + extension));
            }

            Build(repository, target);
        }

        private static void Build(string repository, Target target)
        {
            var output = Shell.Execute(
                "dotnet", new[] { "build", target.TestProject.Substring("dotnet/".Length), "-c", "Release", "-f", "net9.0", "--nologo", "-v", "q" },
                Path.Combine(repository, "dotnet"), TimeSpan.FromMinutes(20), out _, out var exitCode);
            if (exitCode != 0) throw new InvalidOperationException("The build of " + target.TestProject + " failed:" + Environment.NewLine + output);
        }

        private static string Artifacts(string repository) => Path.Combine(repository, "dotnet", "artifacts", "measure");

        private static string Option(Dictionary<string, string> options, string name, string fallback)
        {
            return options.TryGetValue(name, out var value) ? value : fallback;
        }

        private static string Quote(string argument)
        {
            return argument.Contains(' ', StringComparison.Ordinal) || argument.Contains('*', StringComparison.Ordinal) || argument.Contains('!', StringComparison.Ordinal)
                ? "'" + argument + "'"
                : argument;
        }

        private static int Usage(string problem)
        {
            Console.Error.WriteLine(problem);
            Console.Error.WriteLine("usage: Measure coverage [--target unitask|awaitable|analyzers|codefixes] [--configuration Debug|Release] [--runs N]");
            Console.Error.WriteLine("       Measure mutation [--target unitask|awaitable|kit|analyzers|codefixes] [--survivors] [--report FILE] [--concurrency N]");
            Console.Error.WriteLine("       Measure baseline [--runs N] [--mutation-runs N] [--configuration Debug|Release] [--reuse-mutation] [--only unitask|awaitable|analyzers|codefixes] [--output FILE]");
            Console.Error.WriteLine("                        [--coverage-differences FILE] [--concurrency N]");
            return 2;
        }
    }
}
