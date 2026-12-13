using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The nullable annotations of #107 do not change which method a call binds to. Nullable annotations take no part in
    /// overload resolution or type inference, so a call of 1.x binds where it did, and the binding rules the other tests
    /// of this project pin (#91's parity operators, #81's and #105's state overloads, #90's Deconstruct) hold as they
    /// were. The probe here checks that on the compiler of this project: Roslyn 3.8 (older than every supported editor's),
    /// 4.3 (Unity 2022.3 and 6000.0) and 5.6 (Unity 7).
    /// <para>
    /// The calling code is the suite (Assets/Tests/TestKit and Assets/Tests/Suite, about 40,000 lines), which calls
    /// every public member of the runtime (tools/ApiCoverage, gate 5). It is compiled against two builds of the runtime,
    /// made here from its sources with the defines of src/NOPE.Runtime: as shipped, and without the annotations
    /// (<c>#nullable disable</c> and without the attributes of System.Diagnostics.CodeAnalysis), as 1.7.0 was. The
    /// runtime is passed as an emitted image, so the annotations reach the calls as Unity's compiler reads them, from
    /// metadata. The suite is compiled with nullable disabled, as 1.x projects are, and enabled, as a project that opts
    /// in is. For each expression and each clause the probe records the symbol, the type, the converted type and the
    /// conversion, written without nullable annotations; the four records must be the same.
    /// </para>
    /// </summary>
    [TestFixture]
    public class NullableBindingTests
    {
        private static readonly string[] Defines = { "NOPE_UNITASK", "NOPE_SYNC_FAST_PATH", "NOPE_WEBREQUEST_SUPPORT", "NOPE_JSONSERIALIZE_SUPPORT" };

        // The suite reads struct sizes on .NET through System.Runtime.CompilerServices.Unsafe, which netstandard2.1 lacks.
        private const string UnsafeShim = "namespace System.Runtime.CompilerServices { internal static class Unsafe { public static int SizeOf<T>() => 0; } }";

        private static readonly Regex AnalysisAttribute = new Regex(@"\[(?:return: )?(?:MaybeNullWhen|NotNullIfNotNull)\([^)]*\)\]\s*", RegexOptions.CultureInvariant);

        // A symbol as overload resolution sees it: no nullable annotations, so only a different method or type differs.
        private static readonly SymbolDisplayFormat Unannotated = new SymbolDisplayFormat(
            globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
            typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
            genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
            memberOptions: SymbolDisplayMemberOptions.IncludeContainingType | SymbolDisplayMemberOptions.IncludeParameters
                | SymbolDisplayMemberOptions.IncludeType | SymbolDisplayMemberOptions.IncludeRef,
            parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeParamsRefOut
                | SymbolDisplayParameterOptions.IncludeExtensionThis | SymbolDisplayParameterOptions.IncludeOptionalBrackets,
            miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

        // 43,420 in December 2026: a floor that a suite which stopped compiling, or a filter that stopped matching, falls under.
        private const int MinimumRecords = 30000;

        private static readonly Lazy<Bindings> Baseline = new Lazy<Bindings>(() => Bind(annotated: false, NullableContextOptions.Disable));

        [Test]
        public void Runtime_WithoutAnnotations_IsTheBaseline()
        {
            var baseline = Baseline.Value;

            Assert.That(baseline.Errors, Is.Empty, "The suite against the runtime without annotations");
            TestContext.Out.WriteLine(baseline.Records.Count + " bound expressions and clauses that involve NOPE");
            Assert.That(baseline.Records.Count, Is.GreaterThan(MinimumRecords), "Bound uses of NOPE's types and members; the probe must see the suite's calls");
        }

        [TestCase(true, NullableContextOptions.Disable, TestName = "Calls_BindAsWithoutAnnotations(annotated runtime, caller without nullable)")]
        [TestCase(true, NullableContextOptions.Enable, TestName = "Calls_BindAsWithoutAnnotations(annotated runtime, caller enables nullable)")]
        public void Calls_BindAsWithoutAnnotations(bool annotated, NullableContextOptions caller)
        {
            var baseline = Baseline.Value;
            var bindings = Bind(annotated, caller);

            Assert.That(bindings.Errors, Is.Empty, "The suite against the " + (annotated ? "annotated" : "unannotated") + " runtime, nullable " + caller);
            var differences = baseline.Records.Except(bindings.Records).Take(10).Select(record => "- " + record)
                .Concat(bindings.Records.Except(baseline.Records).Take(10).Select(record => "+ " + record))
                .ToList();
            Assert.That(differences, Is.Empty, "Expressions that bind differently with the annotations");
            Assert.That(bindings.Records, Is.EqualTo(baseline.Records), "The bound expressions, in order");
        }

        private static Bindings Bind(bool annotated, NullableContextOptions caller)
        {
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: Defines);
            var runtime = Runtime(annotated, parse);

            var trees = Directory.GetFiles(References.OutputPath("Suite"), "*.cs", SearchOption.AllDirectories)
                .OrderBy(file => file, StringComparer.Ordinal)
                .Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), parse, Path.GetRelativePath(References.OutputPath("Suite"), file)))
                .ToList();
            trees.Add(CSharpSyntaxTree.ParseText(UnsafeShim, parse, "Shims/Unsafe.cs"));
            var suite = CSharpCompilation.Create("NOPE.Tests", trees,
                new[] { References.NetStandard, References.UniTask, References.ModuleDoubles, References.NUnit, runtime },
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: caller));

            var bindings = new Bindings(suite.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .Select(AnalyzerCase.Invariant).Take(20).ToList());
            foreach (var tree in suite.SyntaxTrees)
            {
                var model = suite.GetSemanticModel(tree);
                foreach (var node in tree.GetRoot().DescendantNodes())
                {
                    bindings.Record(tree, node, model);
                }
            }

            return bindings;
        }

        // The runtime as src/NOPE.Runtime builds it, or as it was before #107.
        private static MetadataReference Runtime(bool annotated, CSharpParseOptions parse)
        {
            var trees = Directory.GetFiles(References.OutputPath("Runtime"), "*.cs", SearchOption.AllDirectories)
                .OrderBy(file => file, StringComparer.Ordinal)
                .Select(file =>
                {
                    var text = File.ReadAllText(file);
                    if (!annotated)
                    {
                        // The first line, whatever the line ending: a Windows checkout has CRLF.
                        Assert.That(RuntimeNullableTests.FirstLine(text), Is.EqualTo("#nullable enable"), file);
                        text = "#nullable disable" + AnalysisAttribute.Replace(text.Substring("#nullable enable".Length), string.Empty);
                    }

                    return CSharpSyntaxTree.ParseText(text, parse, file);
                })
                .ToList();
            var compilation = CSharpCompilation.Create("NOPE.Runtime", trees,
                new[] { References.NetStandard, References.UniTask, References.ModuleDoubles },
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            using (var image = new MemoryStream())
            {
                var emitted = compilation.Emit(image);
                Assert.That(emitted.Success, Is.True, "The " + (annotated ? "annotated" : "unannotated") + " runtime does not compile:\n"
                    + string.Join("\n", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Take(20)));
                return MetadataReference.CreateFromImage(image.ToArray());
            }
        }

        private sealed class Bindings
        {
            public Bindings(IReadOnlyList<string> errors)
            {
                Errors = errors;
            }

            public IReadOnlyList<string> Errors { get; }

            public List<string> Records { get; } = new List<string>();

            public void Record(SyntaxTree tree, SyntaxNode node, SemanticModel model)
            {
                string line;
                switch (node)
                {
                    case ExpressionSyntax expression:
                        var symbol = model.GetSymbolInfo(expression);
                        var type = model.GetTypeInfo(expression);
                        var conversion = model.GetConversion(expression);
                        line = string.Join(" | ", Show(symbol.Symbol), string.Join(",", symbol.CandidateSymbols.Select(Show)), symbol.CandidateReason,
                            Show(type.Type), Show(type.ConvertedType), Kind(conversion), Show(conversion.MethodSymbol));
                        break;
                    case SelectOrGroupClauseSyntax _:
                    case OrderingSyntax _:
                        var clause = model.GetSymbolInfo(node);
                        line = Show(clause.Symbol) + " | " + clause.CandidateReason;
                        break;
                    case QueryClauseSyntax query:
                        var info = model.GetQueryClauseInfo(query);
                        line = Show(info.CastInfo.Symbol) + " | " + Show(info.OperationInfo.Symbol) + " | " + info.OperationInfo.CandidateReason;
                        break;
                    case CommonForEachStatementSyntax loop:
                        var each = model.GetForEachStatementInfo(loop);
                        line = Show(each.GetEnumeratorMethod) + " | " + Show(each.ElementType) + " | " + Kind(each.ElementConversion);
                        break;
                    default:
                        return;
                }

                // Only what involves NOPE: a call that bound elsewhere changes the record of the call itself.
                if (line.IndexOf("NOPE.Runtime.", StringComparison.Ordinal) < 0) return;
                var position = tree.GetLineSpan(node.Span);
                Records.Add(tree.FilePath + "(" + (position.StartLinePosition.Line + 1) + "," + (position.StartLinePosition.Character + 1) + ") "
                    + node.Kind() + ": " + line);
            }

            private static string Show(ISymbol symbol)
            {
                if (symbol == null) return "-";
                if (symbol is IMethodSymbol method && method.IsGenericMethod)
                {
                    return method.ToDisplayString(Unannotated) + " <" + string.Join(",", method.TypeArguments.Select(argument => argument.ToDisplayString(Unannotated))) + ">";
                }

                return symbol.ToDisplayString(Unannotated);
            }

            private static string Kind(Conversion conversion)
            {
                return conversion.Exists
                    ? (conversion.IsIdentity ? "identity" : conversion.IsImplicit ? "implicit" : "explicit")
                        + (conversion.IsUserDefined ? " user" : string.Empty) + (conversion.IsReference ? " reference" : string.Empty)
                        + (conversion.IsBoxing ? " boxing" : string.Empty) + (conversion.IsNullable ? " nullable" : string.Empty)
                        + (conversion.IsAnonymousFunction ? " lambda" : string.Empty) + (conversion.IsMethodGroup ? " group" : string.Empty)
                    : "none";
            }
        }
    }
}
