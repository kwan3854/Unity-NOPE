using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace NOPE.Tools.FlavorTwins
{
    /// <summary>
    /// The UniTask and the Awaitable half of NOPE have the same API, so most flavor-specific test code
    /// exists twice with only the task type changed. C# cannot abstract over <c>UniTask&lt;T&gt;</c> and
    /// <c>Awaitable&lt;T&gt;</c>, and Unity compiles the files as they are, so both files are in the
    /// repository. This tool writes the Awaitable file from the UniTask file and checks that the two
    /// have not drifted apart.
    ///
    /// A twin starts with the line <c>// Generated from NAME by dotnet/tools/FlavorTwins.</c>; NAME is
    /// the UniTask file in the same folder.
    ///
    ///   check                 exit code 1 when a twin differs from what its source generates
    ///   write                 regenerates every existing twin
    ///   write FILE...         also creates the twin of each given UniTask file
    /// </summary>
    internal static class Program
    {
        private const string HeaderStart = "// Generated from ";
        private const string HeaderEnd = " by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.";

        internal static int Main(string[] args)
        {
            if (args.Length == 0 || (args[0] != "check" && args[0] != "write"))
            {
                Console.Error.WriteLine("usage: FlavorTwins check | write [<UniTask file> ...]");
                return 2;
            }

            var root = FindRepositoryRoot();
            var write = args[0] == "write";

            // source path -> twin path
            var pairs = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var twin in Directory.EnumerateFiles(Path.Combine(root, "Assets", "Tests"), "*.cs", SearchOption.AllDirectories))
            {
                var source = SourceOf(twin);
                if (source != null) pairs[source] = twin;
            }

            foreach (var argument in args.Skip(1))
            {
                var source = Path.GetFullPath(argument);
                pairs[source] = TwinPath(source);
            }

            var differing = 0;
            foreach (var pair in pairs)
            {
                if (!File.Exists(pair.Key))
                {
                    Console.Error.WriteLine("missing source: " + Path.GetRelativePath(root, pair.Key));
                    differing++;
                    continue;
                }

                var expected = Generate(File.ReadAllText(pair.Key), Path.GetFileName(pair.Key));
                var actual = File.Exists(pair.Value) ? File.ReadAllText(pair.Value) : null;
                var name = Path.GetRelativePath(root, pair.Value);
                if (SameText(actual, expected))
                {
                    Console.WriteLine("same      " + name);
                }
                else if (write)
                {
                    File.WriteAllText(pair.Value, expected, new UTF8Encoding(false));
                    Console.WriteLine("written   " + name);
                }
                else
                {
                    Console.WriteLine("DIFFERENT " + name);
                    differing++;
                }
            }

            Console.WriteLine(pairs.Count + " twin(s), " + differing + " out of date");
            if (differing > 0) Console.Error.WriteLine("Run: dotnet run -c Release --project dotnet/tools/FlavorTwins -- write");
            return differing > 0 ? 1 : 0;
        }

        /// <summary>
        /// True when a twin on disk has the generated text. Line endings do not count: git on Windows
        /// checks the twins out with CRLF (core.autocrlf), and the tool writes LF.
        /// </summary>
        internal static bool SameText(string actual, string expected)
        {
            return actual != null && actual.Replace("\r\n", "\n", StringComparison.Ordinal) == expected;
        }

        /// <summary>The Awaitable text for a UniTask source text.</summary>
        internal static string Generate(string source, string sourceName)
        {
            var text = source.Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace("NOPE_UNITASK", "NOPE_AWAITABLE", StringComparison.Ordinal)
                .Replace("using Cysharp.Threading.Tasks;", "using UnityEngine;", StringComparison.Ordinal)
                .Replace("UniTask", "Awaitable", StringComparison.Ordinal);
            return HeaderStart + sourceName + HeaderEnd + "\n" + SortUsings(text);
        }

        /// <summary>Keeps every block of using directives in the order the formatter wants: System first, then by name.</summary>
        private static string SortUsings(string text)
        {
            var lines = text.Split('\n');
            var start = 0;
            while (start < lines.Length)
            {
                if (!IsUsing(lines[start]))
                {
                    start++;
                    continue;
                }

                var end = start;
                while (end < lines.Length && IsUsing(lines[end])) end++;
                Array.Sort(lines, start, end - start, UsingOrder.Instance);
                start = end;
            }

            return string.Join("\n", lines);
        }

        private static bool IsUsing(string line)
        {
            return line.StartsWith("using ", StringComparison.Ordinal) && line.EndsWith(';') && !line.Contains('=', StringComparison.Ordinal);
        }

        private static string SourceOf(string twin)
        {
            using var reader = new StreamReader(twin);
            var first = reader.ReadLine();
            if (first == null || !first.StartsWith(HeaderStart, StringComparison.Ordinal)) return null;
            var end = first.IndexOf(" by dotnet/tools/FlavorTwins", StringComparison.Ordinal);
            if (end < 0) return null;
            return Path.Combine(Path.GetDirectoryName(twin), first.Substring(HeaderStart.Length, end - HeaderStart.Length));
        }

        private static string TwinPath(string source)
        {
            var name = Path.GetFileName(source);
            if (!name.Contains("UniTask", StringComparison.Ordinal))
            {
                throw new ArgumentException("The name of a UniTask source file must contain 'UniTask': " + source);
            }

            return Path.Combine(Path.GetDirectoryName(source), name.Replace("UniTask", "Awaitable", StringComparison.Ordinal));
        }

        private static string FindRepositoryRoot()
        {
            for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory != null; directory = directory.Parent)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "Assets", "Tests"))) return directory.FullName;
            }

            throw new InvalidOperationException("Run this tool inside the repository (no Assets/Tests above the current directory).");
        }

        private sealed class UsingOrder : IComparer<string>
        {
            public static readonly UsingOrder Instance = new UsingOrder();

            public int Compare(string x, string y)
            {
                var xSystem = IsSystem(x);
                var ySystem = IsSystem(y);
                if (xSystem != ySystem) return xSystem ? -1 : 1;
                return string.CompareOrdinal(x.TrimEnd(';'), y.TrimEnd(';'));
            }

            private static bool IsSystem(string line)
            {
                return line == "using System;" || line.StartsWith("using System.", StringComparison.Ordinal);
            }
        }
    }
}
