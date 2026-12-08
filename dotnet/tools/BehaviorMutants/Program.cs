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
    ///   BehaviorMutants [--tests suite|legacy] [--only A01,B07] [--rev COMMIT] [--keep]
    ///   BehaviorMutants --check
    ///
    ///   --tests suite    every test of NOPE.Tests (default); recorded in the field "suite"
    ///   --tests legacy   only the legacy tests, as the audit ran them; recorded in the field "legacy"
    ///   --only           run only these mutants
    ///   --rev            the commit whose sources and tests are used (default HEAD). The snapshot is
    ///                    made with git archive, so uncommitted changes are never part of a run.
    ///   --keep           keep the snapshot directory
    ///   --check          run no test: only check that every mutant still applies to the working tree
    ///
    /// Exit code: 0 when every result is the one recorded in the catalogue (a mutant recorded as
    /// "racy" may be killed or survive), 1 when a result differs or is not recorded, 2 when a mutant
    /// no longer applies or the unmutated sources do not pass.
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
            var selection = TestSelection.Suite;
            var revision = "HEAD";
            HashSet<string> only = null;
            var keep = false;
            var check = false;
            for (var i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--tests" when i + 1 < args.Length:
                        var name = args[++i];
                        selection = TestSelection.All.FirstOrDefault(candidate => candidate.Field == name);
                        if (selection == null) return Usage("unknown test selection: " + name);
                        break;
                    case "--only" when i + 1 < args.Length:
                        only = new HashSet<string>(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
                        break;
                    case "--rev" when i + 1 < args.Length:
                        revision = args[++i];
                        break;
                    case "--keep":
                        keep = true;
                        break;
                    case "--check":
                        check = true;
                        break;
                    default:
                        return Usage("unknown or incomplete option: " + args[i]);
                }
            }

            var repository = Shell.FindRepositoryRoot(Catalogue.RelativePath);
            var catalogue = Catalogue.Load(Path.Combine(repository, Catalogue.RelativePath));
            var mutants = catalogue.Mutants.Where(mutant => only == null || only.Contains(mutant.Id)).ToList();
            if (only != null && mutants.Count != only.Count)
            {
                return Usage("no such mutant: " + string.Join(", ", only.Except(mutants.Select(mutant => mutant.Id))));
            }

            if (check) return Check(repository, catalogue, mutants);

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
                if (baseline.Status != Catalogue.Survived)
                {
                    Console.WriteLine("The unmutated sources must pass before mutants are run.");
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
                if (!mutant.Recorded.TryGetValue(selection.Field, out var recorded))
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
            Console.WriteLine(selection.Field + " tests at " + revision + ": " + killed.Count + " of " + mutants.Count + " mutants killed");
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
        /// the unmutated run before any mutant is applied.
        /// </summary>
        internal static TestRun Classify(string output, int exitCode, bool timedOut)
        {
            if (timedOut) return new TestRun(Catalogue.Killed, "no result after " + TestTimeout.TotalMinutes + " minutes");

            var errors = Regex.Matches(output, @"error CS\d+[^\r\n]*");
            if (errors.Count > 0) return new TestRun("compile-error", string.Join("; ", errors.Take(2).Select(match => match.Value)));

            var summary = Regex.Match(output, @"Failed:\s+(\d+), Passed:\s+(\d+)");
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

        private static int Usage(string problem)
        {
            Console.Error.WriteLine(problem);
            Console.Error.WriteLine("usage: BehaviorMutants [--tests suite|legacy] [--only ID,ID] [--rev COMMIT] [--keep] | --check");
            return 2;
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
