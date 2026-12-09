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
    /// cancellation pass. The rule is off until a project asks for it (<see cref="Rules"/>).
    ///
    /// Reported: <c>catch</c>, <c>catch (Exception)</c> and <c>catch (Exception e)</c> without a filter, when
    /// the try block contains an <c>await</c> of its own (also <c>await foreach</c> and <c>await using</c>).
    ///
    /// Not reported, because somebody decided what happens to cancellation or the exception goes on:
    /// <list type="bullet">
    /// <item>a catch with a <c>when</c> filter, of any shape: the rule cannot tell what a filter lets through;</item>
    /// <item>an earlier clause of the same try that takes every <c>OperationCanceledException</c>: it
    /// catches that type or a base type of it without a filter, or its filter is the test
    /// <c>e is OperationCanceledException</c> (alone, or as one side of an <c>||</c>). A clause that
    /// takes only some of them does not count: a derived type (<c>TaskCanceledException</c>), any other
    /// filter, a narrower type;</item>
    /// <item>a catch block that rethrows: <c>throw;</c>, <c>throw e;</c>, a throw of an
    /// <c>OperationCanceledException</c>, or <c>ExceptionDispatchInfo.Capture(e).Throw()</c>. Throwing
    /// another exception does not count: it turns the cancellation into a failure;</item>
    /// <item>a catch block that looks at cancellation: it names <c>OperationCanceledException</c> itself,
    /// reads <c>IsCancellationRequested</c> or calls <c>ThrowIfCancellationRequested</c> on a
    /// <c>CancellationToken</c> or its source, or calls UniTask's <c>IsOperationCanceledException()</c>.</item>
    /// </list>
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

            if (Rethrows(clause, model, cancellation) || LooksAtCancellation(clause.Block, model, cancellation)) return;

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

        /// <summary>
        /// True for an earlier clause that takes every OperationCanceledException, so that none reaches the
        /// clauses after it. A clause that takes only some of them (a derived type, a narrower type, any
        /// other filter) leaves the rest to the catch-all.
        /// </summary>
        private static bool TakesCancellation(CatchClauseSyntax earlier, SemanticModel model, CancellationToken cancellation)
        {
            if (earlier.Declaration == null) return false;
            if (!IsCancellationOrItsBase(model.GetTypeInfo(earlier.Declaration.Type, cancellation).Type)) return false;
            return earlier.Filter == null || IsTestForCancellation(earlier.Filter.FilterExpression, earlier.Declaration.Identifier.ValueText, model, cancellation);
        }

        /// <summary>
        /// True for <c>e is OperationCanceledException</c> (also with a name after it), where <c>e</c> is the
        /// caught exception, and for an <c>||</c> with such a test on one side: that filter lets in more
        /// than the cancellations, and every one of them.
        /// </summary>
        private static bool IsTestForCancellation(ExpressionSyntax filter, string caught, SemanticModel model, CancellationToken cancellation)
        {
            while (filter is ParenthesizedExpressionSyntax parenthesized) filter = parenthesized.Expression;
            if (filter is BinaryExpressionSyntax either && either.IsKind(SyntaxKind.LogicalOrExpression))
            {
                return IsTestForCancellation(either.Left, caught, model, cancellation) || IsTestForCancellation(either.Right, caught, model, cancellation);
            }

            ExpressionSyntax tested;
            ExpressionSyntax type;
            switch (filter)
            {
                case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.IsExpression):
                    tested = binary.Left;
                    type = binary.Right;
                    break;
                case IsPatternExpressionSyntax pattern when pattern.Pattern is DeclarationPatternSyntax declaration:
                    tested = pattern.Expression;
                    type = declaration.Type;
                    break;
                default:
                    return false;
            }

            return tested is IdentifierNameSyntax name
                && name.Identifier.ValueText == caught
                && IsNamed(model.GetTypeInfo(type, cancellation).Type, "OperationCanceledException", "System");
        }

        /// <summary>
        /// True when the catch block passes the caught exception on: <c>throw;</c>, <c>throw e;</c>, a throw
        /// of an OperationCanceledException, or ExceptionDispatchInfo's <c>Throw</c>. A throw inside a nested
        /// try statement, a lambda or a local function is not the block's own, and a throw of another
        /// exception turns the cancellation into a failure.
        /// </summary>
        private static bool Rethrows(CatchClauseSyntax clause, SemanticModel model, CancellationToken cancellation)
        {
            var caught = clause.Declaration?.Identifier.ValueText;
            foreach (var node in clause.Block.DescendantNodes(IsSameFunctionAndTry))
            {
                switch (node)
                {
                    case ThrowStatementSyntax statement when statement.Expression == null || PassesCancellationOn(statement.Expression, caught, model, cancellation):
                    case ThrowExpressionSyntax expression when PassesCancellationOn(expression.Expression, caught, model, cancellation):
                    case InvocationExpressionSyntax invocation when IsDispatchInfoThrow(invocation, model, cancellation):
                        return true;
                }
            }

            return false;
        }

        private static bool PassesCancellationOn(ExpressionSyntax thrown, string caught, SemanticModel model, CancellationToken cancellation)
        {
            while (thrown is ParenthesizedExpressionSyntax parenthesized) thrown = parenthesized.Expression;
            if (caught != null && thrown is IdentifierNameSyntax name && name.Identifier.ValueText == caught) return true;
            return IsCancellationException(model.GetTypeInfo(thrown, cancellation).Type);
        }

        private static bool IsDispatchInfoThrow(InvocationExpressionSyntax invocation, SemanticModel model, CancellationToken cancellation)
        {
            return model.GetSymbolInfo(invocation, cancellation).Symbol is IMethodSymbol method
                && method.Name == "Throw"
                && IsNamed(method.ContainingType, "ExceptionDispatchInfo", "System", "Runtime", "ExceptionServices");
        }

        private static bool LooksAtCancellation(SyntaxNode scope, SemanticModel model, CancellationToken cancellation)
        {
            foreach (var node in scope.DescendantNodes(IsSameFunctionAndNotAName))
            {
                if (!(node is IdentifierNameSyntax name)) continue;
                switch (model.GetSymbolInfo(name, cancellation).Symbol)
                {
                    case INamedTypeSymbol type when IsNamed(type, "OperationCanceledException", "System"):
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

        /// <summary>A throw in a nested try statement may be caught there, and a <c>throw;</c> in its catch clause rethrows another exception.</summary>
        private static bool IsSameFunctionAndTry(SyntaxNode node)
        {
            return IsSameFunction(node) && !(node is TryStatementSyntax);
        }

        /// <summary><c>nameof(OperationCanceledException)</c> is a string, not a look at the exception.</summary>
        private static bool IsSameFunctionAndNotAName(SyntaxNode node)
        {
            return IsSameFunction(node)
                && !(node is InvocationExpressionSyntax invocation && invocation.Expression is IdentifierNameSyntax callee && callee.Identifier.ValueText == "nameof");
        }

        private static bool IsSystemException(ITypeSymbol type) => IsNamed(type, "Exception", "System");

        /// <summary>OperationCanceledException or a type derived from it.</summary>
        private static bool IsCancellationException(ITypeSymbol type)
        {
            for (var current = type; current != null; current = current.BaseType)
            {
                if (IsNamed(current, "OperationCanceledException", "System")) return true;
            }

            return false;
        }

        /// <summary>The types whose catch clause takes every OperationCanceledException: itself, SystemException and Exception.</summary>
        private static bool IsCancellationOrItsBase(ITypeSymbol type)
        {
            return IsNamed(type, "OperationCanceledException", "System") || IsNamed(type, "SystemException", "System") || IsSystemException(type);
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
