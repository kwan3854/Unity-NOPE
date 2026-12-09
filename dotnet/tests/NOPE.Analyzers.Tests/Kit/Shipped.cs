using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// The analyzers of NOPE.Analyzers.dll, found the way the compiler finds them: an analyzer reference on
    /// the file, which reads the [DiagnosticAnalyzer] attributes from metadata and reports a load failure
    /// instead of throwing. A rule that lost its attribute is missing here, as it would be in Unity.
    /// </summary>
    internal static class Shipped
    {
        public static readonly Assembly Assembly = typeof(IgnoredResultAnalyzer).Assembly;

        /// <summary>The analyzers and what the compiler's loader complained about (empty when it loaded).</summary>
        public static ImmutableArray<DiagnosticAnalyzer> Load(out IReadOnlyList<string> failures)
        {
            var failed = new List<string>();
            var reference = new AnalyzerFileReference(Assembly.Location, new Loader());
            reference.AnalyzerLoadFailed += (sender, e) => failed.Add(e.ErrorCode + ": " + e.Message);
            var analyzers = reference.GetAnalyzers(LanguageNames.CSharp);
            failures = failed;
            return analyzers;
        }

        public static ImmutableArray<DiagnosticAnalyzer> Analyzers()
        {
            var analyzers = Load(out var failures);
            if (failures.Count != 0) throw new InvalidOperationException("The compiler could not load NOPE.Analyzers: " + string.Join("; ", failures));
            return analyzers;
        }

        /// <summary>The analyzer assembly is already in the test process (a project reference), so every path is that assembly.</summary>
        private sealed class Loader : IAnalyzerAssemblyLoader
        {
            public void AddDependencyLocation(string fullPath)
            {
            }

            public Assembly LoadFromPath(string fullPath)
            {
                return Shipped.Assembly;
            }
        }
    }
}
