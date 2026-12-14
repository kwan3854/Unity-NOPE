using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NOPE.Tools.ApiCoverage;

namespace NOPE.Tools.Measure
{
    /// <summary>Something that is measured: a set of sources, the project that compiles them, and the test project that runs against it.</summary>
    internal sealed class Target
    {
        /// <summary>The runtime with NOPE_UNITASK: the measurement for the regions none and NOPE_UNITASK.</summary>
        public static readonly Target UniTask = new Target(
            "unitask", "Packages/Unity-NOPE/Runtime/Core/", "NOPE.Runtime.csproj", "NOPE.Runtime",
            "dotnet/tests/NOPE.Tests", "NOPE.Tests.dll", new[] { BuildRegions.None, BuildRegions.UniTask });

        /// <summary>The runtime with NOPE_AWAITABLE, against the Awaitable double: the measurement for the region NOPE_AWAITABLE.</summary>
        public static readonly Target Awaitable = new Target(
            "awaitable", "Packages/Unity-NOPE/Runtime/Core/", "NOPE.Runtime.AwaitableDouble.csproj", "NOPE.Runtime",
            "dotnet/tests/NOPE.Tests.Awaitable", "NOPE.Tests.Awaitable.dll", new[] { BuildRegions.Awaitable });

        /// <summary>The test kit as an assembly of its own, with its self-tests (mutation only).</summary>
        public static readonly Target Kit = new Target(
            "kit", "Assets/Tests/TestKit/", "NOPE.TestKit.csproj", "NOPE.TestKit",
            "dotnet/tests/NOPE.TestKit.Tests", "NOPE.TestKit.Tests.dll", new[] { BuildRegions.None, BuildRegions.UniTask }, false);

        /// <summary>
        /// The analyzers that ship in the package (#146), with their tests on the compiler API they are built
        /// against (Roslyn 3.8.0). The source root is dotnet/src/, so a file is named NOPE.Analyzers/Rules.cs:
        /// that prefix keeps its baseline entries apart from the runtime's. The sources have no build regions.
        /// </summary>
        public static readonly Target Analyzers = new Target(
            "analyzers", "dotnet/src/", "NOPE.Analyzers.csproj", "NOPE.Analyzers",
            "dotnet/tests/NOPE.Analyzers.Tests", "NOPE.Analyzers.Tests.dll", new[] { BuildRegions.None }, false);

        /// <summary>
        /// The code fixes that ship next to the analyzers (#305): an assembly of their own, because a fix needs
        /// Microsoft.CodeAnalysis.Workspaces and the analyzers must not reference it. The same source root and the
        /// same tests as <see cref="Analyzers"/>; a file is named NOPE.Analyzers.CodeFixes/NopeCodeFix.cs.
        /// </summary>
        public static readonly Target CodeFixes = new Target(
            "codefixes", "dotnet/src/", "NOPE.Analyzers.CodeFixes.csproj", "NOPE.Analyzers.CodeFixes",
            "dotnet/tests/NOPE.Analyzers.Tests", "NOPE.Analyzers.Tests.dll", new[] { BuildRegions.None }, false);

        public static readonly IReadOnlyList<Target> All = new[] { UniTask, Awaitable, Kit, Analyzers, CodeFixes };

        /// <summary>The prefix of every file of <see cref="Analyzers"/>, and of no runtime file.</summary>
        public const string AnalyzerFilePrefix = "NOPE.Analyzers/";

        /// <summary>The prefix of every file of <see cref="CodeFixes"/>, and of no runtime or analyzer file.</summary>
        public const string CodeFixFilePrefix = "NOPE.Analyzers.CodeFixes/";

        private Target(string name, string sourceRoot, string project, string assembly, string testProject, string testAssembly, IReadOnlyList<string> regions, bool hasRegions = true)
        {
            Name = name;
            SourceRoot = sourceRoot;
            Project = project;
            Assembly = assembly;
            TestProject = testProject;
            TestAssembly = testAssembly;
            Regions = regions;
            HasRegions = hasRegions;
        }

        public string Name { get; }

        /// <summary>The directory of the measured sources, relative to the repository root. File names in the summaries are relative to it.</summary>
        public string SourceRoot { get; }

        /// <summary>The project under test, as Stryker finds it among the references of the test project.</summary>
        public string Project { get; }

        /// <summary>The name of the assembly under test.</summary>
        public string Assembly { get; }

        /// <summary>The directory of the test project, relative to the repository root.</summary>
        public string TestProject { get; }

        public string TestAssembly { get; }

        /// <summary>The build regions this target is the measurement for.</summary>
        public IReadOnlyList<string> Regions { get; }

        /// <summary>False for sources that are not split into build regions (the kit, the analyzers, the code fixes): every line is in the region none.</summary>
        public bool HasRegions { get; }

        /// <summary>True for the runtime builds, whose public members are counted against the tests that reference them.</summary>
        public bool IsRuntime => this == UniTask || this == Awaitable;

        /// <summary>True when the baseline entry of <paramref name="key"/> is measured on this target.</summary>
        public bool Owns(SourceKey key)
        {
            var analyzerFile = key.File.StartsWith(AnalyzerFilePrefix, StringComparison.Ordinal);
            var codeFixFile = key.File.StartsWith(CodeFixFilePrefix, StringComparison.Ordinal);
            if (this == Analyzers) return analyzerFile;
            if (this == CodeFixes) return codeFixFile;
            return IsRuntime && !analyzerFile && !codeFixFile && Regions.Contains(key.Region);
        }

        public static Target Named(string name)
        {
            return All.FirstOrDefault(target => target.Name == name)
                ?? throw new ArgumentException("unknown target '" + name + "'; known: " + string.Join(", ", All.Select(target => target.Name)));
        }
    }

    /// <summary>A source file and one of its build regions: the unit of every summary and of the baseline file.</summary>
    internal readonly struct SourceKey : IEquatable<SourceKey>, IComparable<SourceKey>
    {
        public SourceKey(string file, string region)
        {
            File = file;
            Region = region;
        }

        /// <summary>Relative to the source root of the target, with forward slashes.</summary>
        public string File { get; }

        public string Region { get; }

        public bool Equals(SourceKey other) => File == other.File && Region == other.Region;

        public override bool Equals(object obj) => obj is SourceKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(File, Region);

        public int CompareTo(SourceKey other)
        {
            var byFile = string.CompareOrdinal(File, other.File);
            return byFile != 0 ? byFile : RegionOrder(Region).CompareTo(RegionOrder(other.Region));
        }

        public override string ToString() => File + " [" + Region + "]";

        private static int RegionOrder(string region)
        {
            for (var i = 0; i < BuildRegions.All.Count; i++)
            {
                if (BuildRegions.All[i] == region) return i;
            }

            return BuildRegions.All.Count;
        }
    }

    /// <summary>Maps a line of a source file to its <see cref="SourceKey"/>.</summary>
    internal sealed class SourceMap
    {
        private readonly string _root;
        private readonly Dictionary<string, string[]> _regions = new Dictionary<string, string[]>(StringComparer.Ordinal);

        private readonly bool _hasRegions;

        /// <param name="root">The absolute path of the source root.</param>
        /// <param name="hasRegions">False for sources that are not split into build regions (the kit, the analyzers, the code fixes): every line is in the region none.</param>
        public SourceMap(string root, bool hasRegions = true)
        {
            _root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            _hasRegions = hasRegions;
        }

        public static SourceMap Of(string repository, Target target)
        {
            return new SourceMap(Path.Combine(repository, target.SourceRoot), target.HasRegions);
        }

        /// <summary>
        /// The key of a line. <paramref name="path"/> may be absolute or may only end with the path below
        /// the source root (a report made in another checkout or in a snapshot).
        /// </summary>
        public SourceKey KeyOf(string path, int line)
        {
            var file = RelativeFile(path);
            if (!_hasRegions) return new SourceKey(file, BuildRegions.None);
            if (!_regions.TryGetValue(file, out var regions))
            {
                var full = Path.Combine(_root, file);
                regions = BuildRegions.OfLines(System.IO.File.ReadAllText(full), full);
                _regions[file] = regions;
            }

            if (line < 1 || line > regions.Length) throw new InvalidDataException(file + " has no line " + line + ": the report is not from these sources.");
            return new SourceKey(file, regions[line - 1]);
        }

        public string RelativeFile(string path)
        {
            var normalized = path.Replace('\\', '/');
            var root = _root.Replace('\\', '/');
            if (normalized.StartsWith(root, StringComparison.Ordinal)) return normalized.Substring(root.Length);

            // Another checkout: find the longest tail of the path that is a file below the source root.
            var parts = normalized.Split('/');
            for (var i = 0; i < parts.Length; i++)
            {
                var tail = string.Join("/", parts.Skip(i));
                if (tail.Length > 0 && !Path.IsPathRooted(tail) && System.IO.File.Exists(Path.Combine(_root, tail))) return tail;
            }

            throw new InvalidDataException(path + " is not a file below " + _root);
        }
    }
}
