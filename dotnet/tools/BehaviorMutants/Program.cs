using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace NOPE.Tools.BehaviorMutants
{
    /// <summary>
    /// Runs the hand-written behavior mutants of docs/testing/behavior-mutants.json.
    ///
    /// Each mutant is one defect that Stryker's operators do not produce: a callback task that is not
    /// awaited, a callback that runs twice, a lost error instance, and so on. The runner applies one
    /// mutant at a time to a snapshot of the runtime sources, runs dotnet/tests/NOPE.Tests (for regions
    /// none and NOPE_UNITASK) or dotnet/tests/NOPE.Tests.Awaitable (for region NOPE_AWAITABLE) on net9.0
    /// Release against it, and reports whether a test failed (killed) or not (survived). A mutant with
    /// "target": "analyzers" is a defect of the analyzers of the package instead (dotnet/src/NOPE.Analyzers);
    /// it is run against dotnet/tests/NOPE.Analyzers.Tests.
    ///
    ///   BehaviorMutants [--tests suite|legacy|alloc | --filter EXPRESSION] [--only A01,B07] [--rev COMMIT] [--keep]
    ///   BehaviorMutants --check
    ///
    ///   --tests suite    every test of NOPE.Tests (default); recorded in the field "suite"
    ///   --tests legacy   only the legacy tests, as the audit ran them; recorded in the field "legacy"
    ///   --tests alloc    only the allocation suite, against the mutants of the class "alloc" (the seeded
    ///                    allocation regressions of #72); recorded in the field "alloc". The other two
    ///                    selections run every mutant except those: they behave like the original.
    ///   --filter         only the tests that match this dotnet test filter, for example one folder of the suite on
    ///                    its own (FullyQualifiedName~NOPE.Tests.Suite.Laws.), without the kit's self-tests and the
    ///                    allocation suite (as --tests suite); the results are printed, not compared with the
    ///                    catalogue. Cannot be combined with --tests.
    ///   --only           run only these mutants
    ///   --rev            the commit whose sources and tests are used (default HEAD). The snapshot is
    ///                    made with git archive, so uncommitted changes are never part of a run.
    ///   --keep           keep the snapshot directory
    ///   --check          run no test: only check that every mutant still applies to the working tree
    ///
    /// Exit code: 0 when every result is the one recorded in the catalogue (a mutant recorded as
    /// "racy" may be killed or survive), 1 when a result differs or is not recorded, 2 when a mutant
    /// no longer applies or the unmutated sources do not pass, or no test of the selection ran (a filter
    /// that matches no test), or the arguments are wrong. With --filter nothing is compared: 0 unless a
    /// mutant no longer applies, the unmutated sources do not pass or no test matches the filter.
    /// </summary>
    internal static class Program
    {
        internal const string UniTaskTestProject = "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj";
        internal const string AwaitableTestProject = "dotnet/tests/NOPE.Tests.Awaitable/NOPE.Tests.Awaitable.csproj";
        internal const string AnalyzerTestProject = "dotnet/tests/NOPE.Analyzers.Tests/NOPE.Analyzers.Tests.csproj";
        private static readonly TimeSpan TestTimeout = TimeSpan.FromMinutes(15);

        /// <summary>The test project that compiles and tests a mutant in <paramref name="region"/>.</summary>
        internal static string TestProjectFor(string region)
        {
            return region switch
            {
                "none" => UniTaskTestProject,
                "NOPE_UNITASK" => UniTaskTestProject,
                "NOPE_AWAITABLE" => AwaitableTestProject,
                _ => throw new InvalidDataException("unknown build region: " + region),
            };
        }

        /// <summary>The test project that compiles and tests <paramref name="mutant"/>.</summary>
        internal static string TestProjectFor(Mutant mutant)
        {
            return mutant.Target == Catalogue.Analyzers ? AnalyzerTestProject : TestProjectFor(mutant.Region);
        }

        /// <summary>
        /// Null when the legacy tests can run against <paramref name="mutant"/>; otherwise why they cannot.
        /// Such a mutant is recorded as survived for the legacy selection, without a run.
        /// </summary>
        internal static string NoLegacyTests(Mutant mutant)
        {
            if (mutant.Target == Catalogue.Analyzers) return "there are no legacy tests of the analyzers";
            return mutant.Region == "NOPE_AWAITABLE" ? "legacy tests do not compile NOPE_AWAITABLE" : null;
        }

        private static int Main(string[] args)
        {
            var options = Options.Parse(args, out var problem);
            if (options == null) return Usage(problem);
            var selection = options.Selection;
            var revision = options.Revision;
            var only = options.Only;
            var keep = options.Keep;
            var check = options.Check;

            var repository = Shell.FindRepositoryRoot(Catalogue.RelativePath);
            var catalogue = Catalogue.Load(Path.Combine(repository, Catalogue.RelativePath));
            var mutants = catalogue.Mutants.Where(mutant => only == null || only.Contains(mutant.Id)).ToList();
            if (only != null && mutants.Count != only.Count)
            {
                return Usage("no such mutant: " + string.Join(", ", only.Except(mutants.Select(mutant => mutant.Id))));
            }

            if (check) return Check(repository, catalogue, mutants);

            var notRun = mutants.Where(mutant => !selection.Runs(mutant)).Select(mutant => mutant.Id).ToList();
            if (only != null && notRun.Count > 0)
            {
                return Usage((selection.IsRecorded ? "--tests " + selection.Field : "--filter") + " does not run " + string.Join(", ", notRun) + ": mutants of the class \"" + Catalogue.AllocClass + "\" run with --tests alloc, the others with suite, legacy or --filter");
            }

            mutants = mutants.Where(selection.Runs).ToList();

            var snapshot = Path.Combine(Path.GetTempPath(), "nope-behavior-mutants-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Snapshot(repository, revision, snapshot);
                return Run(snapshot, catalogue, mutants, selection, revision);
            }
            finally
            {
                if (keep) Console.WriteLine("snapshot kept at " + snapshot);
                else if (Directory.Exists(snapshot)) Directory.Delete(snapshot, true);
            }
        }

        private static int Check(string repository, Catalogue catalogue, IReadOnlyList<Mutant> mutants)
        {
            var broken = 0;
            foreach (var mutant in mutants)
            {
                try
                {
                    Patch.Apply(File.ReadAllText(Path.Combine(repository, catalogue.RootOf(mutant), mutant.File)), mutant.Anchor, mutant.Old, mutant.New);
                }
                catch (Exception error) when (error is PatchException || error is IOException)
                {
                    Console.WriteLine(mutant.Id + " DOES NOT APPLY: " + error.Message);
                    broken++;
                }
            }

            Console.WriteLine(mutants.Count + " mutant(s), " + broken + " that no longer apply");
            return broken == 0 ? 0 : 2;
        }

        private static int Run(string snapshot, Catalogue catalogue, IReadOnlyList<Mutant> mutants, TestSelection selection, string revision)
        {
            var projectsNeeded = new HashSet<string>(StringComparer.Ordinal);
            foreach (var mutant in mutants)
            {
                if (selection == TestSelection.Legacy && NoLegacyTests(mutant) != null) continue;
                projectsNeeded.Add(TestProjectFor(mutant));
            }

            foreach (var testProject in projectsNeeded.OrderBy(project => project, StringComparer.Ordinal))
            {
                if (!File.Exists(Path.Combine(snapshot, testProject)))
                {
                    Console.WriteLine("The snapshot of " + revision + " has no " + testProject + ".");
                    return 2;
                }

                // Restore once before testing (relative to dotnet/, avoiding symlink path mismatches on macOS
                // and transitive project-reference misses under `dotnet test -f net9.0`).
                var relativeProject = testProject.Substring("dotnet/".Length);
                var restoreOutput = Shell.Execute(
                    "dotnet", new[] { "restore", relativeProject, "--nologo", "-v", "q" },
                    Path.Combine(snapshot, "dotnet"), TestTimeout, out var restoreTimedOut, out var restoreExit);
                if (restoreTimedOut || restoreExit != 0)
                {
                    Console.WriteLine("restore failed for " + testProject + ": " + restoreOutput);
                    return 2;
                }

                var baseline = RunTests(snapshot, testProject, selection);
                Console.WriteLine("unmutated sources at " + revision + " (" + Path.GetFileNameWithoutExtension(testProject) + "): " + baseline.Status + " (" + baseline.Detail + ")");
                var problem = BaselineProblem(baseline, selection);
                if (problem != null)
                {
                    Console.WriteLine(problem);
                    return 2;
                }
            }

            var killed = new List<string>();
            var racy = new List<string>();
            var differing = new List<string>();
            var unrecorded = new List<string>();
            var broken = new List<string>();
            foreach (var mutant in mutants)
            {
                var path = Path.Combine(snapshot, catalogue.RootOf(mutant), mutant.File);
                string original;
                string mutated;
                try
                {
                    original = File.ReadAllText(path);
                    mutated = Patch.Apply(original, mutant.Anchor, mutant.Old, mutant.New);
                }
                catch (Exception error) when (error is PatchException || error is IOException)
                {
                    Console.WriteLine(mutant.Id + " DOES NOT APPLY: " + error.Message);
                    broken.Add(mutant.Id);
                    continue;
                }

                var watch = Stopwatch.StartNew();
                TestRun run;
                if (selection == TestSelection.Legacy && NoLegacyTests(mutant) != null)
                {
                    run = new TestRun(Catalogue.Survived, NoLegacyTests(mutant));
                }
                else
                {
                    var testProject = TestProjectFor(mutant);
                    try
                    {
                        File.WriteAllText(path, mutated);
                        run = RunTests(snapshot, testProject, selection);
                    }
                    finally
                    {
                        File.WriteAllText(path, original);
                    }
                }

                // A mutant that does not compile, or whose run cannot be read, is a broken catalogue entry, not a kill.
                if (run.Status != Catalogue.Killed && run.Status != Catalogue.Survived)
                {
                    Console.WriteLine(mutant.Id + " " + run.Status.ToUpperInvariant() + ": " + run.Detail);
                    broken.Add(mutant.Id);
                    continue;
                }

                if (run.Status == Catalogue.Killed) killed.Add(mutant.Id);
                var note = string.Empty;
                if (!selection.IsRecorded)
                {
                    // --filter: nothing to compare with.
                }
                else if (!mutant.Recorded.TryGetValue(selection.Field, out var recorded))
                {
                    unrecorded.Add(mutant.Id);
                    note = "   <-- not recorded in the catalogue";
                }
                else if (recorded == Catalogue.Racy)
                {
                    racy.Add(mutant.Id + " " + run.Status);
                    note = "   (racy: either result is accepted)";
                }
                else if (recorded != run.Status)
                {
                    differing.Add(mutant.Id);
                    note = "   <-- catalogue says " + recorded;
                }

                Console.WriteLine(
                    mutant.Id + " " + run.Status.ToUpperInvariant().PadRight(9) + " " + mutant.Class.PadRight(22) + " " + mutant.Description
                    + " (" + run.Detail + ", " + watch.Elapsed.TotalSeconds.ToString("F0", CultureInfo.InvariantCulture) + "s)" + note);
            }

            Console.WriteLine();
            Console.WriteLine(selection.Name + (selection.IsRecorded ? " tests" : string.Empty) + " at " + revision + ": " + killed.Count + " of " + mutants.Count + " mutants killed");
            if (!selection.IsRecorded) Console.WriteLine("(--filter: not compared with the catalogue, which records only the selections suite, legacy and alloc)");
            if (racy.Count > 0) Console.WriteLine("racy mutants (either result is accepted): " + string.Join(", ", racy));
            if (broken.Count > 0)
            {
                Console.WriteLine("mutants that no longer apply or do not compile: " + string.Join(", ", broken));
                return 2;
            }

            if (differing.Count > 0) Console.WriteLine("results that differ from the catalogue: " + string.Join(", ", differing));
            if (unrecorded.Count > 0) Console.WriteLine("results that the catalogue does not record: " + string.Join(", ", unrecorded));
            return differing.Count > 0 || unrecorded.Count > 0 ? 1 : 0;
        }

        private static TestRun RunTests(string snapshot, string testProject, TestSelection selection)
        {
            var arguments = new List<string>
            {
                "test", testProject.Substring("dotnet/".Length), "-c", "Release", "-f", "net9.0", "--no-restore", "--nologo", "-v", "q",
                "-p:TreatWarningsAsErrors=false", "-p:RunAnalyzers=false", "-p:EnforceCodeStyleInBuild=false",
            };
            if (selection.Filter != null)
            {
                arguments.Add("--filter");
                arguments.Add(selection.Filter);
            }

            // The snapshot has dotnet/global.json: run from there, so that the pinned SDK is used.
            var output = Shell.Execute("dotnet", arguments, Path.Combine(snapshot, "dotnet"), TestTimeout, out var timedOut, out var exitCode);
            return Classify(output, exitCode, timedOut);
        }

        /// <summary>
        /// The verdict on one run of dotnet test. A failed test kills the mutant, and so does a run that
        /// fails with no failed test: the summary line then says "Failed: 0" while the exit code is not 0,
        /// because a [OneTimeTearDown] failed, such as the unobserved-exception fixture (gate 9). The
        /// fixture is part of the suite, so a mutant that only it notices is killed. A run in which no
        /// test passed or failed (a filter that matches nothing, every test skipped or compiled out) tested
        /// nothing: it is "unknown", which fails the tool like a mutant that does not compile, and fails
        /// the unmutated run before any mutant is applied. A filter that matches no test makes dotnet test
        /// exit with 0 and print no summary line at all.
        /// </summary>
        internal static TestRun Classify(string output, int exitCode, bool timedOut)
        {
            if (timedOut) return new TestRun(Catalogue.Killed, "no result after " + TestTimeout.TotalMinutes + " minutes");

            var errors = Regex.Matches(output, @"error CS\d+[^\r\n]*");
            if (errors.Count > 0) return new TestRun("compile-error", string.Join("; ", errors.Take(2).Select(match => match.Value)));

            var summary = Regex.Match(output, @"Failed:\s+(\d+), Passed:\s+(\d+)");
            if (!summary.Success && exitCode == 0
                && (output.Contains(NoTestMatches, StringComparison.Ordinal) || output.Contains(TestFilesMatched, StringComparison.Ordinal)))
            {
                return new TestRun("unknown", "no test ran: no test matches the filter, exit code " + exitCode);
            }

            if (!summary.Success)
            {
                return new TestRun("unknown", "exit code " + exitCode + ", no test summary: " + (output.Length > 600 ? output.Substring(output.Length - 600) : output));
            }

            var failed = int.Parse(summary.Groups[1].Value, CultureInfo.InvariantCulture);
            var passed = int.Parse(summary.Groups[2].Value, CultureInfo.InvariantCulture);
            var counts = failed + " failed, " + passed + " passed";
            if (failed == 0 && passed == 0) return new TestRun("unknown", "no test ran (" + counts + "), exit code " + exitCode);
            if (failed > 0) return new TestRun(Catalogue.Killed, counts);
            if (exitCode != 0) return new TestRun(Catalogue.Killed, counts + ", exit code " + exitCode + ": a teardown failed (gate 9)");
            return new TestRun(Catalogue.Survived, counts);
        }

        private static void Snapshot(string repository, string revision, string snapshot)
        {
            Directory.CreateDirectory(snapshot);
            var archive = snapshot + ".tar";
            try
            {
                Shell.Execute("git", new[] { "-C", repository, "archive", "--format=tar", "--output=" + archive, revision }, repository, TimeSpan.FromMinutes(5), out _, out _);
                if (!File.Exists(archive)) throw new InvalidOperationException("git archive " + revision + " failed.");
                Shell.Execute("tar", new[] { "-xf", archive, "-C", snapshot }, repository, TimeSpan.FromMinutes(5), out _, out _);
                if (!File.Exists(Path.Combine(snapshot, UniTaskTestProject))) throw new InvalidOperationException("The snapshot of " + revision + " has no " + UniTaskTestProject + ".");
            }
            finally
            {
                File.Delete(archive);
            }
        }

        /// <summary>What dotnet test prints, with exit code 0 and no summary line, when its filter matches no test.</summary>
        internal const string NoTestMatches = "No test matches the given testcase filter";

        /// <summary>
        /// What dotnet test prints when it starts the tests of an assembly. With -v q, a run whose filter matches no test
        /// prints this, no <see cref="NoTestMatches"/> and no summary line, and exits with 0.
        /// </summary>
        internal const string TestFilesMatched = "test files matched the specified pattern";

        /// <summary>
        /// Why mutants cannot be run after this run of the unmutated sources, or null when they can: every selected
        /// test passed and at least one ran.
        /// </summary>
        internal static string BaselineProblem(TestRun baseline, TestSelection selection)
        {
            if (baseline.Status == Catalogue.Survived) return null;
            if (baseline.Detail.StartsWith("no test ran", StringComparison.Ordinal))
            {
                return "No test of the selection ran on the unmutated sources (" + selection.Name + "): every mutant would survive untested. Check the filter.";
            }

            return "The unmutated sources must pass before mutants are run.";
        }

        private static int Usage(string problem)
        {
            Console.Error.WriteLine(problem);
            Console.Error.WriteLine("usage: BehaviorMutants [--tests suite|legacy|alloc | --filter EXPRESSION] [--only ID,ID] [--rev COMMIT] [--keep] | --check");
            return 2;
        }

        /// <summary>The command line.</summary>
        internal sealed class Options
        {
            public TestSelection Selection { get; private set; } = TestSelection.Suite;

            public string Revision { get; private set; } = "HEAD";

            public HashSet<string> Only { get; private set; }

            public bool Keep { get; private set; }

            public bool Check { get; private set; }

            /// <summary>The options of <paramref name="args"/>, or null with the <paramref name="problem"/> that Main prints with the usage (exit code 2).</summary>
            public static Options Parse(IReadOnlyList<string> args, out string problem)
            {
                var options = new Options();
                var tests = false;
                var filter = false;
                problem = null;
                for (var i = 0; i < args.Count; i++)
                {
                    switch (args[i])
                    {
                        case "--tests" when i + 1 < args.Count:
                            var name = args[++i];
                            options.Selection = TestSelection.All.FirstOrDefault(candidate => candidate.Field == name);
                            if (options.Selection == null)
                            {
                                problem = "unknown test selection: " + name;
                                return null;
                            }

                            tests = true;
                            break;
                        case "--filter" when i + 1 < args.Count:
                            var expression = args[++i];
                            if (string.IsNullOrWhiteSpace(expression))
                            {
                                problem = "--filter needs a dotnet test filter, for example FullyQualifiedName~NOPE.Tests.Suite.Laws.";
                                return null;
                            }

                            options.Selection = TestSelection.Matching(expression);
                            filter = true;
                            break;
                        case "--only" when i + 1 < args.Count:
                            options.Only = new HashSet<string>(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
                            break;
                        case "--rev" when i + 1 < args.Count:
                            options.Revision = args[++i];
                            break;
                        case "--keep":
                            options.Keep = true;
                            break;
                        case "--check":
                            options.Check = true;
                            break;
                        default:
                            problem = "unknown or incomplete option: " + args[i];
                            return null;
                    }
                }

                if (tests && filter)
                {
                    problem = "--tests and --filter cannot be combined: --filter selects the tests on its own";
                    return null;
                }

                return options;
            }
        }

        internal sealed class TestRun
        {
            public TestRun(string status, string detail)
            {
                Status = status;
                Detail = detail;
            }

            public string Status { get; }

            public string Detail { get; }
        }
    }
}
