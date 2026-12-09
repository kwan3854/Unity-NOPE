using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// The analyzer config files of a compilation (a <c>.globalconfig</c>, an <c>.editorconfig</c>), wired
    /// the way the command-line compiler wires what it gets with <c>/analyzerconfig</c>: the files are read
    /// by the compiler's own parser, the lines for one rule (<c>dotnet_diagnostic.NOPE001.severity</c>) go
    /// to the compilation, and every key goes to the analyzer driver, which applies the lines for many
    /// rules at once (<c>dotnet_analyzer_diagnostic.severity</c>,
    /// <c>dotnet_analyzer_diagnostic.category-X.severity</c>).
    /// </summary>
    internal sealed class ConfigFiles
    {
        private ConfigFiles(SyntaxTreeOptionsProvider perRule, AnalyzerConfigOptionsProvider keys)
        {
            PerRule = perRule;
            Keys = keys;
        }

        /// <summary>For <c>CompilationOptions.SyntaxTreeOptionsProvider</c>.</summary>
        public SyntaxTreeOptionsProvider PerRule { get; }

        /// <summary>For <c>AnalyzerOptions</c>.</summary>
        public AnalyzerConfigOptionsProvider Keys { get; }

        public static ConfigFiles Read(IEnumerable<KeyValuePair<string, string>> files, IReadOnlyList<SyntaxTree> trees)
        {
            var set = AnalyzerConfigSet.Create(files.Select(file => AnalyzerConfig.Parse(file.Value, Rooted(file.Key))).ToList());
            var global = set.GlobalConfigOptions;
            var perTree = trees.ToDictionary(tree => tree, tree => set.GetOptionsForSourcePath(Rooted(tree.FilePath)));

            var problems = Problems(global).Concat(perTree.Values.SelectMany(Problems)).Select(AnalyzerCase.Invariant).Distinct().ToList();
            if (problems.Count != 0) Assert.Fail("The compiler rejects an analyzer config file:\n" + string.Join("\n", problems));

            return new ConfigFiles(new Severities(global, perTree), new AllKeys(global, perTree));
        }

        /// <summary>The compiler wants absolute paths; the cases name their files relative to the project.</summary>
        private static string Rooted(string path)
        {
            return Path.GetFullPath(Path.Combine(References.OutputPath("Project"), path));
        }

        private static IEnumerable<Diagnostic> Problems(AnalyzerConfigOptionsResult result)
        {
            return result.Diagnostics.IsDefault ? Enumerable.Empty<Diagnostic>() : result.Diagnostics;
        }

        private sealed class Severities : SyntaxTreeOptionsProvider
        {
            private readonly AnalyzerConfigOptionsResult _global;
            private readonly Dictionary<SyntaxTree, AnalyzerConfigOptionsResult> _perTree;

            public Severities(AnalyzerConfigOptionsResult global, Dictionary<SyntaxTree, AnalyzerConfigOptionsResult> perTree)
            {
                _global = global;
                _perTree = perTree;
            }

            public override GeneratedKind IsGenerated(SyntaxTree tree, CancellationToken cancellationToken)
            {
                return GeneratedKind.Unknown;
            }

            public override bool TryGetDiagnosticValue(SyntaxTree tree, string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity)
            {
                severity = ReportDiagnostic.Default;
                return _perTree.TryGetValue(tree, out var result) && result.TreeOptions != null && result.TreeOptions.TryGetValue(diagnosticId, out severity);
            }

            public override bool TryGetGlobalDiagnosticValue(string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity)
            {
                severity = ReportDiagnostic.Default;
                return _global.TreeOptions != null && _global.TreeOptions.TryGetValue(diagnosticId, out severity);
            }
        }

        private sealed class AllKeys : AnalyzerConfigOptionsProvider
        {
            private static readonly Values None = new Values(null);
            private readonly Dictionary<SyntaxTree, AnalyzerConfigOptionsResult> _perTree;

            public AllKeys(AnalyzerConfigOptionsResult global, Dictionary<SyntaxTree, AnalyzerConfigOptionsResult> perTree)
            {
                GlobalOptions = new Values(global.AnalyzerOptions);
                _perTree = perTree;
            }

            public override AnalyzerConfigOptions GlobalOptions { get; }

            public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
            {
                return _perTree.TryGetValue(tree, out var result) ? new Values(result.AnalyzerOptions) : None;
            }

            public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
            {
                return None;
            }
        }

        private sealed class Values : AnalyzerConfigOptions
        {
            private readonly ImmutableDictionary<string, string> _values;

            public Values(ImmutableDictionary<string, string> values)
            {
                _values = values ?? ImmutableDictionary<string, string>.Empty;
            }

            public override bool TryGetValue(string key, out string value)
            {
                return _values.TryGetValue(key, out value);
            }
        }
    }
}
