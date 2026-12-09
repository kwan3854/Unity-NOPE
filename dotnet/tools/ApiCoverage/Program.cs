using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NOPE.Tools.ApiCoverage
{
    /// <summary>
    /// API -> test reference scan.
    ///
    ///   ApiCoverage RUNTIME.dll TESTS.dll... [--ignore-namespace PREFIX]... [--only-namespace PREFIX]... [--by-file]
    ///               [--regions REGION,...] [--not-yet-referenced FILE]
    ///
    /// Prints every public member of the runtime assembly that no method of the test assemblies
    /// references, grouped by declaring type. Exit code: 0 when every member is referenced, 1 when
    /// some are not, 2 for a wrong command line.
    ///
    ///   --ignore-namespace  References from types in this namespace (and below) do not count.
    ///                       NOPE.TestKit, NOPE.Tests.Suite.Kit and NOPE.Tests.Suite.Allocation are
    ///                       always ignored.
    ///   --only-namespace    Only references from types in this namespace (and below) count.
    ///   --by-file           Also prints members and unreferenced members per source file and build
    ///                       region (needs the .pdb of the runtime assembly and the sources).
    ///   --regions           Only members in these build regions (none, NOPE_UNITASK, NOPE_AWAITABLE) count:
    ///                       a flavor's scan (none,NOPE_UNITASK for UniTask; NOPE_AWAITABLE for Awaitable).
    ///   --not-yet-referenced  Gate 5 (test-architecture.md, section 10): the exit code is 0 when every
    ///                       unreferenced member is listed in FILE and every line of FILE names an unreferenced
    ///                       member (<see cref="NotYetReferenced"/>), 1 otherwise.
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            var assemblies = new List<string>();
            var ignored = new List<string>(ApiScanner.NotTests);
            var only = new List<string>();
            var byFile = false;
            string[] regions = null;
            string listPath = null;
            for (var i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--ignore-namespace" when i + 1 < args.Length:
                        ignored.Add(args[++i]);
                        break;
                    case "--only-namespace" when i + 1 < args.Length:
                        only.Add(args[++i]);
                        break;
                    case "--by-file":
                        byFile = true;
                        break;
                    case "--regions" when i + 1 < args.Length:
                        regions = args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        if (regions.Length == 0 || regions.Any(region => !BuildRegions.All.Contains(region)))
                        {
                            return Usage("--regions takes " + string.Join(", ", BuildRegions.All));
                        }

                        break;
                    case "--not-yet-referenced" when i + 1 < args.Length:
                        listPath = args[++i];
                        break;
                    default:
                        if (args[i].StartsWith("--", StringComparison.Ordinal)) return Usage("unknown or incomplete option: " + args[i]);
                        assemblies.Add(args[i]);
                        break;
                }
            }

            if (assemblies.Count < 2) return Usage("expected the runtime assembly and at least one test assembly");
            foreach (var assembly in assemblies)
            {
                if (!File.Exists(assembly)) return Usage("no such file: " + assembly + " (build the test project first)");
            }

            if (listPath != null && !File.Exists(listPath)) return Usage("no such file: " + listPath);
            IReadOnlyList<ApiMember> members = ApiScanner.Scan(assemblies[0], assemblies.Skip(1).ToList(), ignored, only, byFile || regions != null || listPath != null);
            if (regions != null)
            {
                var unlocated = members.Where(member => member.Region == null).Select(member => member.Name).ToList();
                if (unlocated.Count > 0) return Usage("no source location (and so no build region) for: " + string.Join(", ", unlocated));
                members = members.Where(member => regions.Contains(member.Region)).ToList();
                Console.WriteLine("build regions: " + string.Join(", ", regions));
            }

            var missing = members.Where(member => !member.Referenced).ToList();
            Console.WriteLine(
                "public members: " + members.Count + ", referenced by tests: " + (members.Count - missing.Count)
                + ", never referenced: " + missing.Count);
            foreach (var group in missing.GroupBy(member => member.DeclaringType).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                Console.WriteLine("  " + group.Key + ": " + group.Count());
                foreach (var member in group) Console.WriteLine("    " + member.Name);
            }

            if (byFile) PrintByFile(members);
            if (listPath == null) return missing.Count == 0 ? 0 : 1;

            var list = NotYetReferenced.Read(listPath);
            var problems = list.Check(members);
            Console.WriteLine();
            Console.WriteLine(
                "gate 5: " + missing.Count + " member(s) not referenced, " + list.Entries.Count + " listed in " + listPath
                + (problems.Count == 0 ? ": OK" : ": FAILED (" + problems.Count + " problem(s))"));
            var annotate = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";
            foreach (var problem in problems) Console.WriteLine((annotate ? "::error title=Gate 5 (API scan)::" : "error: ") + problem);
            return problems.Count == 0 ? 0 : 1;
        }

        private static void PrintByFile(IReadOnlyList<ApiMember> members)
        {
            // Paths are printed relative to the directory that contains all the files.
            var files = members.Where(member => member.File != null).Select(member => member.File).Distinct().ToList();
            var root = files.Count == 0 ? string.Empty : Path.GetDirectoryName(files[0]);
            while (!files.All(file => file.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))) root = Path.GetDirectoryName(root);

            Console.WriteLine();
            Console.WriteLine("members  unreferenced  region          file (in " + root + ")");
            var rows = members
                .GroupBy(member => (
                    File: member.File == null ? "(not located)" : Path.GetRelativePath(root, member.File).Replace('\\', '/'),
                    Region: member.Region ?? "?"))
                .OrderBy(group => group.Key.File, StringComparer.Ordinal)
                .ThenBy(group => group.Key.Region, StringComparer.Ordinal);
            foreach (var row in rows)
            {
                Console.WriteLine(
                    row.Count().ToString().PadLeft(7) + "  " + row.Count(member => !member.Referenced).ToString().PadLeft(12)
                    + "  " + row.Key.Region.PadRight(14) + "  " + row.Key.File);
            }
        }

        private static int Usage(string problem)
        {
            Console.Error.WriteLine(problem);
            Console.Error.WriteLine(
                "usage: ApiCoverage RUNTIME.dll TESTS.dll... [--ignore-namespace PREFIX]... [--only-namespace PREFIX]... [--by-file]"
                + " [--regions REGION,...] [--not-yet-referenced FILE]");
            return 2;
        }
    }
}
