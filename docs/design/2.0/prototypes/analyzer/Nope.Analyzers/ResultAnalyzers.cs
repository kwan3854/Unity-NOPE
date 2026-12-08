// NOPE 2.0 synthesis prototype (#121): two of the rules that would ship inside the package.
// The rules know the result types by metadata name, so the same analyzer covers NOPE's own types and
// CSharpFunctionalExtensions' types: this feature does not depend on who owns Result.
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace NOPE.Analyzers
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class ResultAnalyzers : DiagnosticAnalyzer
    {
        public static readonly DiagnosticDescriptor UnusedResult = new DiagnosticDescriptor(
            "NOPE001", "A result is ignored",
            "The {0} returned by '{1}' is ignored: a failure would vanish here. Handle it, return it, or discard it explicitly with '_ ='.",
            "Reliability", DiagnosticSeverity.Warning, isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor CatchSwallowsCancellation = new DiagnosticDescriptor(
            "NOPE002", "A catch block swallows cancellation",
            "This catch also catches OperationCanceledException from the awaits above, so a cancelled operation continues as if it had failed. Add 'when (e is not OperationCanceledException)' or catch OperationCanceledException first.",
            "Reliability", DiagnosticSeverity.Warning, isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(UnusedResult, CatchSwallowsCancellation);

        // Namespace + metadata name of every type whose value must not be dropped.
        private static readonly ImmutableHashSet<string> MustUse = ImmutableHashSet.Create(
            "NOPE.Result`2", "NOPE.Maybe`1",
            "CSharpFunctionalExtensions.Result", "CSharpFunctionalExtensions.Result`1", "CSharpFunctionalExtensions.Result`2",
            "CSharpFunctionalExtensions.UnitResult`1", "CSharpFunctionalExtensions.Maybe`1");

        // Awaitable wrappers: an un-awaited or awaited-and-dropped task of a result is the same bug.
        private static readonly ImmutableHashSet<string> Wrappers = ImmutableHashSet.Create(
            "System.Threading.Tasks.Task`1", "System.Threading.Tasks.ValueTask`1",
            "Cysharp.Threading.Tasks.UniTask`1", "UnityEngine.Awaitable`1");

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeStatement, SyntaxKind.ExpressionStatement);
            context.RegisterSyntaxNodeAction(AnalyzeCatch, SyntaxKind.CatchClause);
        }

        private static string Name(INamedTypeSymbol type)
            => type.ContainingNamespace == null || type.ContainingNamespace.IsGlobalNamespace
                ? type.MetadataName
                : type.ContainingNamespace.ToDisplayString() + "." + type.MetadataName;

        private static INamedTypeSymbol? ResultTypeOf(ITypeSymbol? type)
        {
            if (!(type is INamedTypeSymbol named)) return null;
            INamedTypeSymbol definition = named.OriginalDefinition;
            if (MustUse.Contains(Name(definition))) return named;
            if (Wrappers.Contains(Name(definition)) && named.TypeArguments.Length == 1)
                return ResultTypeOf(named.TypeArguments[0]);
            return null;
        }

        private static void AnalyzeStatement(SyntaxNodeAnalysisContext context)
        {
            var statement = (ExpressionStatementSyntax)context.Node;
            ExpressionSyntax expression = statement.Expression;
            // `await Foo();` as a statement: look at what the await produces.
            if (!(expression is InvocationExpressionSyntax) && !(expression is AwaitExpressionSyntax)) return;
            ITypeSymbol? type = context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type;
            INamedTypeSymbol? result = ResultTypeOf(type);
            if (result == null) return;

            ExpressionSyntax call = expression is AwaitExpressionSyntax awaited ? awaited.Expression : expression;
            string callee = call is InvocationExpressionSyntax invocation
                ? (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol?.Name ?? invocation.Expression.ToString())
                : call.ToString();
            context.ReportDiagnostic(Diagnostic.Create(UnusedResult, expression.GetLocation(),
                result.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat), callee));
        }

        private static void AnalyzeCatch(SyntaxNodeAnalysisContext context)
        {
            var clause = (CatchClauseSyntax)context.Node;
            if (clause.Filter != null) return; // a filter is a decision somebody made
            if (!(clause.Parent is TryStatementSyntax tryStatement)) return;

            // Only `catch`, `catch (Exception)` and `catch (Exception e)`.
            if (clause.Declaration != null)
            {
                ITypeSymbol? caught = context.SemanticModel.GetTypeInfo(clause.Declaration.Type, context.CancellationToken).Type;
                if (caught == null || caught.SpecialType != SpecialType.None || caught.ToDisplayString() != "System.Exception") return;
            }

            // An earlier clause that already takes cancellation.
            foreach (CatchClauseSyntax earlier in tryStatement.Catches)
            {
                if (earlier == clause) break;
                if (earlier.Declaration == null) continue;
                ITypeSymbol? t = context.SemanticModel.GetTypeInfo(earlier.Declaration.Type, context.CancellationToken).Type;
                for (; t != null; t = t.BaseType)
                    if (t.ToDisplayString() == "System.OperationCanceledException") return;
            }

            // The try block awaits something (not inside a nested lambda or local function).
            bool awaits = tryStatement.Block.DescendantNodes(n => !(n is AnonymousFunctionExpressionSyntax) && !(n is LocalFunctionStatementSyntax))
                .Any(n => n is AwaitExpressionSyntax);
            if (!awaits) return;

            // The catch block rethrows unconditionally at its top level.
            if (clause.Block.Statements.Any(s => s is ThrowStatementSyntax)) return;

            context.ReportDiagnostic(Diagnostic.Create(CatchSwallowsCancellation, clause.CatchKeyword.GetLocation()));
        }
    }
}
