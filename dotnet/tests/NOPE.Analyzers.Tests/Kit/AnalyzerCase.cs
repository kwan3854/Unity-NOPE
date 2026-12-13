using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// One compilation under analysis. The sources say what they expect in the line itself:
    /// <c>// expect NOPE001</c> at the end of a line means "this line gets exactly one NOPE001"; a line
    /// without a marker must get nothing. The Unity probe (Assets/Tests/AnalyzerProbe) uses the same
    /// markers, and CI compares them with the compiler output of every Unity version. There, a marker
    /// may say <c>silent</c> instead of <c>expect</c>: the analyzer reports the line (so it counts here),
    /// but at a severity that the compiler does not print.
    ///
    /// <see cref="Run"/> never lets a broken case pass for a clean one: it fails when the analyzed code
    /// does not compile, when the compiler cannot load the analyzers, when an analyzer throws, and when a
    /// diagnostic that is not a NOPE rule comes back. A case that is about code with errors says so with
    /// <see cref="NotCompiling"/>, and then it fails when the code does compile.
    ///
    /// A case starts with every rule on. NOPE002 to NOPE008 are off until a project asks for them, so the
    /// case asks for them as a project does, by name (<see cref="RulesOn"/>). A case about what a project gets without
    /// asking replaces the options (<see cref="Options"/>) with the ones of a build.
    /// </summary>
    internal sealed class AnalyzerCase
    {
        private static readonly Regex Marker = new Regex(@"^//\s*(?:expect|silent)((?:\s+NOPE\d{3})+)\s*$", RegexOptions.CultureInvariant);

        /// <summary>
        /// The options of a library in which a project turned NOPE002 to NOPE008 on at their own severity,
        /// as <c>&lt;Rule Id="NOPE002" Action="Info" /&gt;</c> in a ruleset does.
        /// </summary>
        public static readonly CSharpCompilationOptions RulesOn = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            .WithSpecificDiagnosticOptions(new Dictionary<string, ReportDiagnostic>
            {
                ["NOPE002"] = ReportDiagnostic.Info,
                ["NOPE003"] = ReportDiagnostic.Info,
                ["NOPE004"] = ReportDiagnostic.Info,
                ["NOPE005"] = ReportDiagnostic.Info,
                ["NOPE006"] = ReportDiagnostic.Info,
                ["NOPE007"] = ReportDiagnostic.Info,
                ["NOPE008"] = ReportDiagnostic.Info,
            });

        private readonly List<KeyValuePair<string, string>> _sources = new List<KeyValuePair<string, string>>();
        private readonly List<KeyValuePair<string, string>> _configs = new List<KeyValuePair<string, string>>();
        private string _assemblyName = "Game";
        private ImmutableArray<MetadataReference> _references = References.All;
        private CSharpCompilationOptions _options = RulesOn;
        private LanguageVersion _language = LanguageVersion.CSharp9;
        private ImmutableArray<string> _defines = ImmutableArray<string>.Empty;
        private ImmutableArray<DiagnosticAnalyzer> _analyzers;
        private bool _notCompiling;

        private AnalyzerCase()
        {
        }

        /// <summary>A compilation of one file, <c>Game.cs</c>, that references NOPE.Runtime, UniTask and UnityEngine and is compiled as C# 9.</summary>
        public static AnalyzerCase Of(string source)
        {
            return new AnalyzerCase().File("Game.cs", source);
        }

        public static AnalyzerCase Empty()
        {
            return new AnalyzerCase();
        }

        public AnalyzerCase File(string path, string source)
        {
            _sources.Add(new KeyValuePair<string, string>(path, source));
            return this;
        }

        /// <summary>An analyzer config file, as the compiler gets it with <c>/analyzerconfig</c> (Kit/ConfigFiles.cs).</summary>
        public AnalyzerCase Config(string path, string text)
        {
            _configs.Add(new KeyValuePair<string, string>(path, text));
            return this;
        }

        public AnalyzerCase Named(string assemblyName)
        {
            _assemblyName = assemblyName;
            return this;
        }

        public AnalyzerCase Referencing(IEnumerable<MetadataReference> references)
        {
            _references = references.ToImmutableArray();
            return this;
        }

        public AnalyzerCase Options(Func<CSharpCompilationOptions, CSharpCompilationOptions> change)
        {
            _options = change(_options);
            return this;
        }

        public AnalyzerCase Language(LanguageVersion version)
        {
            _language = version;
            return this;
        }

        public AnalyzerCase Defining(params string[] symbols)
        {
            _defines = symbols.ToImmutableArray();
            return this;
        }

        /// <summary>
        /// Compiles against NOPE.Runtime as the build <paramref name="flavor"/> compiles it, and defines that
        /// build's symbols in the analyzed code too, so a line can say in an <c>#if</c> branch what it expects
        /// in that build (<see cref="Flavors"/>).
        /// </summary>
        public AnalyzerCase Built(Flavor flavor)
        {
            _references = Flavors.References(flavor);
            _defines = Flavors.Defines(flavor).ToImmutableArray();
            return this;
        }

        /// <summary>The code has compiler errors, as code has while somebody types it. The analyzers run on it all the same.</summary>
        public AnalyzerCase NotCompiling()
        {
            _notCompiling = true;
            return this;
        }

        /// <summary>Other analyzers than the shipped ones: only for the tests of this class.</summary>
        public AnalyzerCase AnalyzedBy(params DiagnosticAnalyzer[] analyzers)
        {
            _analyzers = analyzers.ToImmutableArray();
            return this;
        }

        public CSharpCompilation Compile()
        {
            return Compile(out _);
        }

        private CSharpCompilation Compile(out AnalyzerOptions analyzerOptions)
        {
            var parse = new CSharpParseOptions(_language, DocumentationMode.Parse, SourceCodeKind.Regular, _defines);
            var trees = _sources.Select(source => CSharpSyntaxTree.ParseText(source.Value, parse, source.Key, Encoding.UTF8)).ToList();
            if (_configs.Count == 0)
            {
                analyzerOptions = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty);
                return CSharpCompilation.Create(_assemblyName, trees, _references, _options);
            }

            var configs = ConfigFiles.Read(_configs, trees);
            analyzerOptions = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty, configs.Keys);
            return CSharpCompilation.Create(_assemblyName, trees, _references, _options.WithSyntaxTreeOptionsProvider(configs.PerRule));
        }

        /// <summary>
        /// Compiles, runs the analyzers as the command-line compiler does, and returns what its analyzer
        /// driver hands back. The driver has applied the severity options by then: first the ones of the
        /// compilation (a ruleset, the command line, the lines of a config file that name a rule), then
        /// the lines of a config file for many rules at once. Nothing is filtered a second time here. The
        /// compiler does not do that either, and a second pass through the options of the compilation would
        /// let a line that names a rule in a .globalconfig win over a line for many rules on every
        /// compiler, which Roslyn 3.8 and 3.9 do not do (review of PR #154; RealCompilerTests runs the
        /// compilers themselves).
        /// </summary>
        public Outcome Run()
        {
            var compilation = Compile(out var analyzerOptions);
            var compilerDiagnostics = compilation.GetDiagnostics();
            var errors = compilerDiagnostics.Where(diagnostic => diagnostic.DefaultSeverity == DiagnosticSeverity.Error).ToList();
            if (_notCompiling && errors.Count == 0) Assert.Fail("The analyzed code compiles, and the case says it does not:\n\n" + Numbered());
            if (!_notCompiling && errors.Count != 0) Assert.Fail("The analyzed code does not compile:\n" + string.Join("\n", errors.Select(Invariant)) + "\n\n" + Numbered());

            var analyzers = _analyzers.IsDefault ? Shipped.Analyzers() : _analyzers;
            var exceptions = new ConcurrentQueue<string>();
            var options = new CompilationWithAnalyzersOptions(
                analyzerOptions,
                (exception, analyzer, diagnostic) => exceptions.Enqueue(analyzer.GetType().Name + " threw " + exception),
                concurrentAnalysis: true,
                logAnalyzerExecutionTime: false);
            var reported = compilation.WithAnalyzers(analyzers, options).GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
            if (!exceptions.IsEmpty) Assert.Fail("An analyzer threw:\n" + string.Join("\n", exceptions));

            var foreign = reported.Where(diagnostic => !diagnostic.Id.StartsWith("NOPE", StringComparison.Ordinal)).ToList();
            if (foreign.Count != 0) Assert.Fail("A diagnostic that is not a NOPE rule:\n" + string.Join("\n", foreign.Select(Invariant)));

            var findings = reported
                .Select(diagnostic => new Finding(diagnostic))
                .OrderBy(finding => finding.Path, StringComparer.Ordinal)
                .ThenBy(finding => finding.Line)
                .ThenBy(finding => finding.Column)
                .ThenBy(finding => finding.Id, StringComparer.Ordinal)
                .ToList();
            return new Outcome(findings, compilerDiagnostics, Expected(compilation), Numbered());
        }

        /// <summary>
        /// What each analyzer registered for this compilation, from the compiler's own telemetry:
        /// "Name: N operation, M syntax node; ...", ordered by name.
        /// </summary>
        public string Actions()
        {
            var analyzers = _analyzers.IsDefault ? Shipped.Analyzers() : _analyzers;
            var run = Compile().WithAnalyzers(analyzers);
            run.GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
            return string.Join("; ", analyzers
                .OrderBy(analyzer => analyzer.GetType().Name, StringComparer.Ordinal)
                .Select(analyzer =>
                {
                    var telemetry = run.GetAnalyzerTelemetryInfoAsync(analyzer, CancellationToken.None).GetAwaiter().GetResult();
                    return analyzer.GetType().Name + ": " + telemetry.OperationActionsCount + " operation, " + telemetry.OperationBlockActionsCount + " operation block, " + telemetry.SyntaxNodeActionsCount + " syntax node";
                }));
        }

        /// <summary>Runs the case and compares the reported lines with the markers.</summary>
        public Outcome Verify()
        {
            var outcome = Run();
            var actual = outcome.Findings.Select(finding => Line(finding.Path, finding.Line, finding.Id)).ToList();
            Assert.AreEqual(
                string.Join("\n", outcome.Expected),
                string.Join("\n", actual),
                "The reported lines differ from the '// expect' markers.\nReported:\n" + string.Join("\n", outcome.Findings) + "\n\n" + outcome.Source);
            return outcome;
        }

        /// <summary>The markers of the comments that the compiler sees: a marker in a disabled <c>#if</c> branch does not count.</summary>
        private static List<string> Expected(CSharpCompilation compilation)
        {
            var expected = new List<string>();
            foreach (var tree in compilation.SyntaxTrees.OrderBy(tree => tree.FilePath, StringComparer.Ordinal))
            {
                foreach (var trivia in tree.GetRoot().DescendantTrivia())
                {
                    if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)) continue;
                    var match = Marker.Match(trivia.ToString());
                    if (!match.Success) continue;
                    var line = tree.GetLineSpan(trivia.Span).StartLinePosition.Line + 1;
                    var ids = match.Groups[1].Value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    expected.AddRange(ids.OrderBy(id => id, StringComparer.Ordinal).Select(id => Line(tree.FilePath, line, id)));
                }
            }

            return expected;
        }

        /// <summary>The compiler's line for a diagnostic, in English whatever the language of the machine is.</summary>
        public static string Invariant(Diagnostic diagnostic)
        {
            return CSharpDiagnosticFormatter.Instance.Format(diagnostic, CultureInfo.InvariantCulture);
        }

        private static string Line(string path, int line, string id)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}({1}): {2}", path, line, id);
        }

        private string Numbered()
        {
            var text = new StringBuilder();
            foreach (var source in _sources)
            {
                text.Append("--- ").Append(source.Key).Append('\n');
                var lines = source.Value.Replace("\r\n", "\n").Split('\n');
                for (var i = 0; i < lines.Length; i++)
                {
                    text.Append((i + 1).ToString(CultureInfo.InvariantCulture).PadLeft(4)).Append("  ").Append(lines[i]).Append('\n');
                }
            }

            return text.ToString();
        }
    }

    /// <summary>What one run reported.</summary>
    internal sealed class Outcome
    {
        public Outcome(IReadOnlyList<Finding> findings, ImmutableArray<Diagnostic> compilerDiagnostics, IReadOnlyList<string> expected, string source)
        {
            Findings = findings;
            CompilerDiagnostics = compilerDiagnostics;
            Expected = expected;
            Source = source;
        }

        /// <summary>The diagnostics of the analyzers, in source order.</summary>
        public IReadOnlyList<Finding> Findings { get; }

        /// <summary>The compiler's own diagnostics (no errors: a case that does not compile fails before this).</summary>
        public ImmutableArray<Diagnostic> CompilerDiagnostics { get; }

        /// <summary>The markers, as <c>path(line): id</c>.</summary>
        public IReadOnlyList<string> Expected { get; }

        /// <summary>The sources with line numbers, for failure messages.</summary>
        public string Source { get; }

        /// <summary>The only finding; fails when there is none or more than one.</summary>
        public Finding Single()
        {
            Assert.AreEqual(1, Findings.Count, "Expected exactly one finding.\n" + string.Join("\n", Findings) + "\n\n" + Source);
            return Findings[0];
        }
    }
}
