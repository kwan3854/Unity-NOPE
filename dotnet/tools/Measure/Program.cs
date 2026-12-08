using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NOPE.Tools.ApiCoverage;

namespace NOPE.Tools.Measure
{
    /// <summary>
    /// The measurements of docs/testing, each summarized per source file and build region.
    ///
    ///   Measure coverage [--target unitask|awaitable] [--tests suite|legacy] [--configuration Debug|Release] [--runs N]
    ///   Measure mutation [--target unitask|awaitable|kit] [--tests suite|legacy] [--survivors] [--report FILE]
    ///   Measure baseline [--runs N] [--mutation-runs N] [--configuration Debug|Release] [--reuse-mutation] [--output FILE]
    ///
    /// coverage   Runs the tests of the target with coverlet and prints lines and branches, covered and
    ///            total. With --runs, the covered counts are printed as a range over the runs.
    /// mutation   Runs Stryker.NET (pinned in dotnet/.config/dotnet-tools.json) and prints killed,
    ///            survived and uncovered mutants and the score. --survivors also lists every mutant that
    ///            no test noticed. --report summarizes an existing mutation-report.json instead of running.
    /// baseline   Runs everything for the targets unitask and awaitable and writes docs/testing/baseline.json.
    ///            Coverage runs 20 times and mutation 3 times by default (--runs, --mutation-runs); a number
    ///            that differs between the runs is written as a range. The CI gate compares the highest of
    ///            its 5 coverage runs with the lowest of these 20, so the branches of the legacy tests that
    ///            only some runs reach (#139) do not fail it.
    ///            --reuse-mutation takes the Stryker reports of earlier runs from dotnet/artifacts/measure.
    ///            --output writes the file elsewhere (the CI gates write their measurement next to the
    ///            committed baseline and compare the two, .github/scripts/check_baseline.py).
    ///
    /// --tests legacy runs only the legacy tests (Assets/Tests/ResultTests, Assets/Tests/MaybeTests), as
    /// the audit did; the default is every test of the test project except the kit's self-tests and the
    /// allocation suite (SuiteFilter). The kit target runs all of its self-tests.
    /// Raw reports are kept under dotnet/artifacts/measure (not committed).
    /// </summary>
    internal static class Program
    {
        private const string LegacyFilter = "FullyQualifiedName!~NOPE.Tests.Suite";

        /// <summary>
        /// The tests of the runtime: every test of the test project except the kit's self-tests and the allocation
        /// suite (<see cref="ApiScanner.NotTests"/>). They do not count toward the runtime's score (test-architecture.md §9).
        /// </summary>
        internal static readonly string SuiteFilter = string.Join("&", ApiScanner.NotTests.Select(name => "FullyQualifiedName!~" + name + "."));

        /// <summary>The dotnet test filter of a target and a test selection; null runs every test.</summary>
        internal static string FilterOf(Target target, string tests)
        {
            if (tests == "legacy") return LegacyFilter;
            return target == Target.Kit ? null : SuiteFilter;
        }

        private static int Main(string[] args)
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
                    case "--tests":
                    case "--configuration":
                    case "--runs":
                    case "--mutation-runs":
                    case "--report":
                    case "--output":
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
                var tests = Option(options, "--tests", "suite");
                if (tests != "suite" && tests != "legacy") return Usage("unknown test selection: " + tests);
                var filter = FilterOf(target, tests);
                var configuration = Option(options, "--configuration", "Debug");
                var runs = int.Parse(Option(options, "--runs", args[0] == "baseline" ? "20" : "1"), CultureInfo.InvariantCulture);

                switch (args[0])
                {
                    case "coverage":
                        return CoverageCommand(repository, target, tests, filter, configuration, runs);
                    case "mutation":
                        return MutationCommand(repository, target, tests, filter, options.ContainsKey("--survivors"), Option(options, "--report", null));
                    case "baseline":
                        var mutationRuns = int.Parse(Option(options, "--mutation-runs", "3"), CultureInfo.InvariantCulture);
                        return BaselineCommand(repository, configuration, runs, mutationRuns, options.ContainsKey("--reuse-mutation"), Option(options, "--output", null));
                    default:
                        return Usage("unknown command: " + args[0]);
                }
            }
            catch (Exception error) when (error is InvalidOperationException || error is InvalidDataException || error is ArgumentException || error is NotSupportedException)
            {
                Console.Error.WriteLine(error.Message);
                return 2;
            }
        }

        private static int CoverageCommand(string repository, Target target, string tests, string filter, string configuration, int runs)
        {
            if (target == Target.Kit) return Usage("coverage is measured for the targets unitask and awaitable");
            var sources = SourceMap.Of(repository, target);
            var results = new List<SortedDictionary<SourceKey, CoverageCount>>();
            for (var run = 1; run <= runs; run++)
            {
                var directory = Path.Combine(Artifacts(repository), "coverage-" + target.Name + "-" + tests + "-" + configuration + "-" + run.ToString(CultureInfo.InvariantCulture));
                if (run == 1) Console.WriteLine("in dotnet: dotnet " + string.Join(" ", Coverage.Command(target, configuration, filter, directory).Select(Quote)));
                results.Add(Coverage.Read(Coverage.Run(repository, target, configuration, filter, directory), sources));
                var total = Coverage.Sum(results[results.Count - 1].Values);
                Console.WriteLine(
                    "run " + run.ToString(CultureInfo.InvariantCulture) + ": " + total.LinesCovered + " of " + total.Lines + " lines, "
                    + total.BranchesCovered + " of " + total.Branches + " branches");
            }

            Console.WriteLine();
            Console.WriteLine(target.Name + " build, " + tests + " tests, " + configuration + ", " + runs.ToString(CultureInfo.InvariantCulture) + " run(s); files in " + target.SourceRoot);
            Coverage.Print(results, Console.Out);
            return 0;
        }

        private static int MutationCommand(string repository, Target target, string tests, string filter, bool survivors, string reportPath)
        {
            var sources = SourceMap.Of(repository, target);
            if (reportPath == null)
            {
                reportPath = Mutation.Run(repository, target, filter, MutationDirectory(repository, target, tests, 1));
                RestoreUnmutatedBuild(repository, target);
            }

            Console.WriteLine();
            Console.WriteLine(target.Name + " build, " + tests + " tests, Stryker.NET " + Mutation.StrykerVersion + ", Release, mutation level Complete; files in " + target.SourceRoot);
            Mutation.Print(Mutation.Read(reportPath, sources), survivors, Console.Out);
            return 0;
        }

        private static int BaselineCommand(string repository, string configuration, int runs, int mutationRuns, bool reuseMutation, string output)
        {
            var baseline = new Baseline { CoverageRuns = runs, MutationRuns = mutationRuns, CoverageConfiguration = configuration };
            foreach (var target in new[] { Target.UniTask, Target.Awaitable })
            {
                var sources = SourceMap.Of(repository, target);

                Console.WriteLine("== " + target.Name + ": public members ==");
                Build(repository, target);
                var bin = Path.Combine(repository, target.TestProject, "bin", "Release", "net9.0");
                var members = ApiScanner.Scan(
                    Path.Combine(bin, target.Assembly + ".dll"), new[] { Path.Combine(bin, target.TestAssembly) },
                    ApiScanner.NotTests.ToList(), null, true);
                baseline.AddMembers(target, members, sources);

                Console.WriteLine("== " + target.Name + ": coverage, " + runs.ToString(CultureInfo.InvariantCulture) + " run(s) ==");
                for (var run = 1; run <= runs; run++)
                {
                    var directory = Path.Combine(Artifacts(repository), "coverage-" + target.Name + "-suite-" + configuration + "-" + run.ToString(CultureInfo.InvariantCulture));
                    baseline.AddCoverage(target, Coverage.Read(Coverage.Run(repository, target, configuration, SuiteFilter, directory), sources));
                }

                Console.WriteLine("== " + target.Name + ": mutation, " + mutationRuns.ToString(CultureInfo.InvariantCulture) + " run(s) ==");
                for (var run = 1; run <= mutationRuns; run++)
                {
                    var directory = MutationDirectory(repository, target, "suite", run);
                    var report = Path.Combine(directory, "reports", "mutation-report.json");
                    if (reuseMutation && File.Exists(report)) Console.WriteLine("REUSING " + report + " (written " + File.GetLastWriteTime(report).ToString("u", CultureInfo.InvariantCulture) + ")");
                    else report = Mutation.Run(repository, target, SuiteFilter, directory);
                    baseline.AddMutation(target, Mutation.Read(report, sources));
                }

                RestoreUnmutatedBuild(repository, target);
            }

            var path = output == null ? Path.Combine(repository, Baseline.RelativePath) : Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, baseline.ToJson());
            Console.WriteLine("written: " + path + " (" + baseline.Entries.Count.ToString(CultureInfo.InvariantCulture) + " entries)");
            return 0;
        }

        private static string MutationDirectory(string repository, Target target, string tests, int run)
        {
            return Path.Combine(Artifacts(repository), "mutation-" + target.Name + "-" + tests + (run == 1 ? string.Empty : "-" + run.ToString(CultureInfo.InvariantCulture)));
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
            Console.Error.WriteLine("usage: Measure coverage [--target unitask|awaitable] [--tests suite|legacy] [--configuration Debug|Release] [--runs N]");
            Console.Error.WriteLine("       Measure mutation [--target unitask|awaitable|kit] [--tests suite|legacy] [--survivors] [--report FILE]");
            Console.Error.WriteLine("       Measure baseline [--runs N] [--mutation-runs N] [--configuration Debug|Release] [--reuse-mutation] [--output FILE]");
            return 2;
        }
    }
}
