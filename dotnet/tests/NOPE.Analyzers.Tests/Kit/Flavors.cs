using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>The builds of the package: which async overloads NOPE.Runtime has.</summary>
    public enum Flavor
    {
        /// <summary>No define: only the synchronous operators.</summary>
        Plain,

        /// <summary>NOPE_UNITASK: the build every other test of this project uses.</summary>
        UniTask,

        /// <summary>NOPE_AWAITABLE.</summary>
        Awaitable,

        /// <summary>NOPE_UNITASK and NOPE_AWAITABLE.</summary>
        Both,
    }

    /// <summary>
    /// NOPE.Runtime as each build of the package compiles it (#306). A call that takes a lambda binds to an
    /// async overload where the build has one, and to the synchronous overload where it has none, so the same
    /// line can be fine in one build and reported in another. The UniTask build is the NOPE.Runtime.dll of the
    /// solution (<see cref="References.Nope"/>); the others are compiled here from the package sources that the
    /// build copies next to the tests (build/NOPE.AnalyzerTests.targets), once per test process, with the
    /// defines that Unity sets through NOPE.Runtime.asmdef and without the module adapters.
    /// </summary>
    internal static class Flavors
    {
        public static readonly Flavor[] All = { Flavor.Plain, Flavor.UniTask, Flavor.Awaitable, Flavor.Both };

        private static readonly ConcurrentDictionary<Flavor, Lazy<MetadataReference>> Runtimes = new ConcurrentDictionary<Flavor, Lazy<MetadataReference>>();

        /// <summary>What a Unity assembly of that build references: <see cref="References.All"/> with the build's NOPE.Runtime.</summary>
        public static ImmutableArray<MetadataReference> References(Flavor flavor)
        {
            return ImmutableArray.Create(Kit.References.NetStandard, Runtime(flavor), Kit.References.UniTask, Kit.References.Unity);
        }

        /// <summary>The defines of the build. The analyzed code gets them too, so a test can mark a line that is reported in some builds only.</summary>
        public static string[] Defines(Flavor flavor)
        {
            switch (flavor)
            {
                case Flavor.Plain:
                    return new string[0];
                case Flavor.UniTask:
                    return new[] { "NOPE_UNITASK" };
                case Flavor.Awaitable:
                    return new[] { "NOPE_AWAITABLE" };
                default:
                    return new[] { "NOPE_UNITASK", "NOPE_AWAITABLE" };
            }
        }

        public static MetadataReference Runtime(Flavor flavor)
        {
            if (flavor == Flavor.UniTask) return Kit.References.Nope;
            return Runtimes.GetOrAdd(flavor, key => new Lazy<MetadataReference>(() => Compile(key))).Value;
        }

        private static MetadataReference Compile(Flavor flavor)
        {
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9, DocumentationMode.None, SourceCodeKind.Regular, Defines(flavor));
            var directory = Kit.References.OutputPath("Runtime");
            var trees = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), parse, path, Encoding.UTF8))
                .ToList();
            if (trees.Count == 0) throw new InvalidOperationException("The build did not copy the package sources: " + directory);

            var references = new List<MetadataReference> { Kit.References.NetStandard, Kit.References.UniTask, Kit.References.Unity };
            var compilation = CSharpCompilation.Create(NopeRuntimeName, trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            using (var image = new MemoryStream())
            {
                var emitted = compilation.Emit(image);
                if (!emitted.Success)
                {
                    var errors = emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(AnalyzerCase.Invariant);
                    throw new InvalidOperationException("NOPE.Runtime does not compile as the " + flavor + " build:\n" + string.Join("\n", errors));
                }

                return MetadataReference.CreateFromImage(image.ToArray());
            }
        }

        private const string NopeRuntimeName = "NOPE.Runtime";
    }
}
