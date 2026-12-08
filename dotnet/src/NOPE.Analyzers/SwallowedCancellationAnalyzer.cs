using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace NOPE.Analyzers
{
    /// <summary>
    /// NOPE002: a <c>catch</c> of everything follows a <c>try</c> block that awaits, and nothing lets
    /// cancellation pass.
    ///
    /// Reported: <c>catch</c>, <c>catch (Exception)</c> and <c>catch (Exception e)</c> without a filter, when
    /// the try block contains an <c>await</c> of its own (also <c>await foreach</c> and <c>await using</c>).
    ///
    /// Not reported, because somebody decided what happens to cancellation or the exception goes on:
    /// a catch with a <c>when</c> filter (of any shape: the rule cannot tell what a filter lets through);
    /// an earlier clause of the same try that catches <c>OperationCanceledException</c>, or whose filter
    /// looks at cancellation; a catch block that throws, or that looks at cancellation. "Looks at
    /// cancellation" means: it names <c>OperationCanceledException</c> or a type derived from it, reads
    /// <c>IsCancellationRequested</c> or calls <c>ThrowIfCancellationRequested</c> on a
    /// <c>CancellationToken</c> or its source, or calls UniTask's <c>IsOperationCanceledException()</c>.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class SwallowedCancellationAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rules.SwallowedCancellation);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                if (NopeRuntime.FindResult(start.Compilation) == null) return;
                start.RegisterSyntaxNodeAction(Analyze, SyntaxKind.CatchClause);
            });
        }

        private static void Analyze(SyntaxNodeAnalysisContext context)
        {
            var clause = (CatchClauseSyntax)context.Node;
            if (clause.Filter != null) return;
            if (!(clause.Parent is TryStatementSyntax statement)) return;

            var model = context.SemanticModel;
            var cancellation = context.CancellationToken;
            if (clause.Declaration != null && !IsSystemException(model.GetTypeInfo(clause.Declaration.Type, cancellation).Type)) return;
            if (!Awaits(statement.Block)) return;

            foreach (var earlier in statement.Catches)
            {
                if (earlier == clause) break;
                if (TakesCancellation(earlier, model, cancellation)) return;
            }

            if (ThrowsOrLooksAtCancellation(clause.Block, model, cancellation)) return;

            context.ReportDiagnostic(Diagnostic.Create(Rules.SwallowedCancellation, clause.CatchKeyword.GetLocation()));
        }

        /// <summary>True when the block awaits in the function it belongs to: an await in a lambda or a local function is not the block's own.</summary>
        private static bool Awaits(BlockSyntax block)
        {
            foreach (var node in block.DescendantNodes(IsSameFunction))
            {
                switch (node)
                {
                    case AwaitExpressionSyntax _:
                    case CommonForEachStatementSyntax loop when loop.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword):
                    case UsingStatementSyntax usingStatement when usingStatement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword):
                    case LocalDeclarationStatementSyntax declaration when declaration.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword):
                        return true;
                }
            }

            return false;
        }

        /// <summary>True for an earlier clause that handles cancellation itself: it catches OperationCanceledException, or its filter looks at cancellation.</summary>
        private static bool TakesCancellation(CatchClauseSyntax earlier, SemanticModel model, CancellationToken cancellation)
        {
            if (earlier.Declaration != null && IsNamed(model.GetTypeInfo(earlier.Declaration.Type, cancellation).Type, "OperationCanceledException", "System")) return true;
            return earlier.Filter != null && LooksAtCancellation(earlier.Filter, model, cancellation);
        }

        private static bool ThrowsOrLooksAtCancellation(BlockSyntax block, SemanticModel model, CancellationToken cancellation)
        {
            foreach (var node in block.DescendantNodes(IsSameFunction))
            {
                if (node is ThrowStatementSyntax || node is ThrowExpressionSyntax) return true;
            }

            return LooksAtCancellation(block, model, cancellation);
        }

        private static bool LooksAtCancellation(SyntaxNode scope, SemanticModel model, CancellationToken cancellation)
        {
            foreach (var node in scope.DescendantNodes(IsSameFunction))
            {
                if (!(node is IdentifierNameSyntax name)) continue;
                switch (model.GetSymbolInfo(name, cancellation).Symbol)
                {
                    case INamedTypeSymbol type when IsCancellationException(type):
                    case IPropertySymbol property when property.Name == "IsCancellationRequested" && IsTokenOrSource(property.ContainingType):
                    case IMethodSymbol method when method.Name == "ThrowIfCancellationRequested" && IsTokenOrSource(method.ContainingType):
                    case IMethodSymbol extension when extension.Name == "IsOperationCanceledException" && NopeRuntime.IsInNamespace(extension.ContainingType, "Cysharp", "Threading", "Tasks"):
                        return true;
                }
            }

            return false;
        }

        private static bool IsSameFunction(SyntaxNode node)
        {
            return !(node is AnonymousFunctionExpressionSyntax) && !(node is LocalFunctionStatementSyntax);
        }

        private static bool IsSystemException(ITypeSymbol type) => IsNamed(type, "Exception", "System");

        private static bool IsCancellationException(INamedTypeSymbol type)
        {
            for (var current = type; current != null; current = current.BaseType)
            {
                if (IsNamed(current, "OperationCanceledException", "System")) return true;
            }

            return false;
        }

        private static bool IsTokenOrSource(INamedTypeSymbol type)
        {
            return IsNamed(type, "CancellationToken", "System", "Threading") || IsNamed(type, "CancellationTokenSource", "System", "Threading");
        }

        private static bool IsNamed(ITypeSymbol type, string name, params string[] containingNamespace)
        {
            return type != null && type.Name == name && NopeRuntime.IsInNamespace(type, containingNamespace);
        }
    }
}
