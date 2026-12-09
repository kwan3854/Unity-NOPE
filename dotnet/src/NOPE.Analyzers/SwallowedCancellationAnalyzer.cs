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
    /// An <c>await</c> of UniTask's <c>SuppressCancellationThrow()</c> is not one: it hands a cancellation
    /// back as a value.
    ///
    /// Not reported, because somebody decided what happens to cancellation or the exception goes on:
    /// <list type="bullet">
    /// <item>a catch with a <c>when</c> filter, of any shape: the rule cannot tell what a filter lets through;</item>
    /// <item>an earlier clause of the same try that takes every <c>OperationCanceledException</c>: it
    /// catches that type or a base type of it without a filter, or its filter is a test of the caught
    /// exception for that type: <c>e is OperationCanceledException</c> (also as a pattern, and as one
    /// side of an <c>||</c> or of an <c>or</c> pattern) or UniTask's <c>e.IsOperationCanceledException()</c>;</item>
    /// <item>an earlier clause for <c>OperationCanceledException</c> itself whose filter consults a
    /// <c>CancellationToken</c> or its source (<c>when (token.IsCancellationRequested)</c>,
    /// <c>when (e.CancellationToken == token)</c>): that is how code tells its own cancellation from a
    /// timeout or from somebody else's, so what reaches the catch of everything was left to it on purpose;</item>
    /// <item>a catch block that rethrows: <c>throw;</c>, <c>throw e;</c>, a throw of an
    /// <c>OperationCanceledException</c>, or <c>ExceptionDispatchInfo.Capture(e).Throw()</c>, also inside
    /// a <c>try</c>/<c>finally</c> of the block. Throwing another exception does not count: it turns the
    /// cancellation into a failure;</item>
    /// <item>a catch block that looks at cancellation: it names <c>OperationCanceledException</c> itself,
    /// reads <c>IsCancellationRequested</c> or calls <c>ThrowIfCancellationRequested</c> on a
    /// <c>CancellationToken</c> or its source, or calls UniTask's <c>IsOperationCanceledException()</c>.</item>
    /// </list>
    /// Any other earlier clause leaves the cancellations to the catch of everything: a derived type
    /// (<c>TaskCanceledException</c>), a narrower type, a clause for <c>Exception</c> with a filter on a
    /// token, any other filter.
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
            if (!Awaits(statement.Block, model, cancellation)) return;

            foreach (var earlier in statement.Catches)
            {
                if (earlier == clause) break;
                if (TakesCancellation(earlier, model, cancellation) || DecidesByAToken(earlier, model, cancellation)) return;
            }

            if (Rethrows(clause, model, cancellation) || LooksAtCancellation(clause.Block, model, cancellation)) return;

            context.ReportDiagnostic(Diagnostic.Create(Rules.SwallowedCancellation, clause.CatchKeyword.GetLocation()));
        }

        /// <summary>
        /// True when the block awaits in the function it belongs to: an await in a lambda or a local
        /// function is not the block's own, and an await of UniTask's <c>SuppressCancellationThrow()</c>
        /// throws no cancellation.
        /// </summary>
        private static bool Awaits(BlockSyntax block, SemanticModel model, CancellationToken cancellation)
        {
            foreach (var node in block.DescendantNodes(IsSameFunction))
            {
                switch (node)
                {
                    case AwaitExpressionSyntax awaited when !SuppressesCancellation(awaited.Expression, model, cancellation):
                    case CommonForEachStatementSyntax loop when loop.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword):
                    case UsingStatementSyntax usingStatement when usingStatement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword):
                    case LocalDeclarationStatementSyntax declaration when declaration.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword):
                        return true;
                }
            }

            return false;
        }

        /// <summary>UniTask's <c>SuppressCancellationThrow()</c>: awaited, it returns whether the task was cancelled.</summary>
        private static bool SuppressesCancellation(ExpressionSyntax awaited, SemanticModel model, CancellationToken cancellation)
        {
            while (awaited is ParenthesizedExpressionSyntax parenthesized) awaited = parenthesized.Expression;
            return awaited is InvocationExpressionSyntax invocation
                && model.GetSymbolInfo(invocation, cancellation).Symbol is IMethodSymbol method
                && method.Name == "SuppressCancellationThrow"
                && NopeRuntime.IsInNamespace(method.ContainingType, "Cysharp", "Threading", "Tasks");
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
        /// True for an earlier clause that names OperationCanceledException itself and whose filter consults
        /// a CancellationToken or its source. Such a clause takes only some cancellations, and it is the
        /// usual way to tell the caller's own cancellation from a timeout or from another source's: the
        /// author decided what the catch of everything gets. A clause for another type does not count,
        /// whatever its filter consults: a narrower type never sees a cancellation, and a clause for
        /// Exception with a filter on a token is not about cancellations.
        /// </summary>
        private static bool DecidesByAToken(CatchClauseSyntax earlier, SemanticModel model, CancellationToken cancellation)
        {
            if (earlier.Declaration == null || earlier.Filter == null) return false;
            if (!IsCancellationItself(model.GetTypeInfo(earlier.Declaration.Type, cancellation).Type)) return false;
            foreach (var node in earlier.Filter.FilterExpression.DescendantNodesAndSelf(IsSameFunction))
            {
                if (node is IdentifierNameSyntax name && IsTokenOrSource(model.GetTypeInfo(name, cancellation).Type as INamedTypeSymbol)) return true;
            }

            return false;
        }

        /// <summary>
        /// True for a test of the caught exception <c>e</c> that every OperationCanceledException passes:
        /// <c>e is OperationCanceledException</c> (also as a pattern), UniTask's
        /// <c>e.IsOperationCanceledException()</c>, and an <c>||</c> with such a test on one side, which
        /// lets in more than the cancellations, and every one of them.
        /// </summary>
        private static bool IsTestForCancellation(ExpressionSyntax filter, string caught, SemanticModel model, CancellationToken cancellation)
        {
            while (filter is ParenthesizedExpressionSyntax parenthesized) filter = parenthesized.Expression;
            switch (filter)
            {
                case BinaryExpressionSyntax either when either.IsKind(SyntaxKind.LogicalOrExpression):
                    return IsTestForCancellation(either.Left, caught, model, cancellation) || IsTestForCancellation(either.Right, caught, model, cancellation);
                case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.IsExpression):
                    return IsCaught(binary.Left, caught) && IsCancellationItself(TypeNamedBy(binary.Right, model, cancellation));
                case IsPatternExpressionSyntax pattern:
                    return IsCaught(pattern.Expression, caught) && MatchesEveryCancellation(pattern.Pattern, model, cancellation);
                case InvocationExpressionSyntax invocation:
                    return IsUniTaskTestForCancellation(invocation, caught, model, cancellation);
                default:
                    return false;
            }
        }

        /// <summary>
        /// True for a pattern that every OperationCanceledException matches: the type alone
        /// (<c>OperationCanceledException</c>, <c>OperationCanceledException c</c>,
        /// <c>OperationCanceledException { }</c>) or an <c>or</c> with such a pattern on one side. A
        /// <c>not</c>, an <c>and</c> and a pattern that looks into the exception take only some of them.
        /// The parser makes a type pattern only of a type that cannot be read as an expression, a
        /// predefined type such as <c>int</c> (Roslyn 3.8.0, 4.3.1 and 5.6.0 alike), so a type pattern is
        /// never OperationCanceledException and falls to the default.
        /// </summary>
        private static bool MatchesEveryCancellation(PatternSyntax pattern, SemanticModel model, CancellationToken cancellation)
        {
            switch (pattern)
            {
                case ParenthesizedPatternSyntax parenthesized:
                    return MatchesEveryCancellation(parenthesized.Pattern, model, cancellation);
                case BinaryPatternSyntax either when either.IsKind(SyntaxKind.OrPattern):
                    return MatchesEveryCancellation(either.Left, model, cancellation) || MatchesEveryCancellation(either.Right, model, cancellation);
                case DeclarationPatternSyntax declaration:
                    return IsCancellationItself(TypeNamedBy(declaration.Type, model, cancellation));
                case ConstantPatternSyntax constant:
                    // In "e is A or B" the compiler reads a type name as a constant pattern.
                    return IsCancellationItself(TypeNamedBy(constant.Expression, model, cancellation));
                case RecursivePatternSyntax recursive:
                    return recursive.Type != null
                        && recursive.PositionalPatternClause == null
                        && (recursive.PropertyPatternClause == null || recursive.PropertyPatternClause.Subpatterns.Count == 0)
                        && IsCancellationItself(TypeNamedBy(recursive.Type, model, cancellation));
                default:
                    return false;
            }
        }

        /// <summary>UniTask's test, as <c>e.IsOperationCanceledException()</c> or as a static call with <c>e</c> as its argument.</summary>
        private static bool IsUniTaskTestForCancellation(InvocationExpressionSyntax invocation, string caught, SemanticModel model, CancellationToken cancellation)
        {
            if (!(model.GetSymbolInfo(invocation, cancellation).Symbol is IMethodSymbol method)) return false;
            if (method.Name != "IsOperationCanceledException" || !NopeRuntime.IsInNamespace(method.ContainingType, "Cysharp", "Threading", "Tasks")) return false;
            var arguments = invocation.ArgumentList.Arguments;
            if (arguments.Count == 1) return IsCaught(arguments[0].Expression, caught);
            return arguments.Count == 0 && invocation.Expression is MemberAccessExpressionSyntax access && IsCaught(access.Expression, caught);
        }

        /// <summary>True when the expression is the caught exception's own name. A clause without a name has none.</summary>
        private static bool IsCaught(ExpressionSyntax expression, string caught)
        {
            while (expression is ParenthesizedExpressionSyntax parenthesized) expression = parenthesized.Expression;
            return caught.Length != 0 && expression is IdentifierNameSyntax name && name.Identifier.ValueText == caught;
        }

        /// <summary>The type an expression names, where the compiler reads the expression as a type.</summary>
        private static ITypeSymbol TypeNamedBy(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellation)
        {
            return model.GetSymbolInfo(expression, cancellation).Symbol as ITypeSymbol;
        }

        /// <summary>
        /// True when the catch block passes the caught exception on: <c>throw;</c>, <c>throw e;</c>, a throw
        /// of an OperationCanceledException, or ExceptionDispatchInfo's <c>Throw</c>. A throw inside a nested
        /// try statement that has a catch clause, a lambda or a local function is not the block's own, and
        /// a throw of another exception turns the cancellation into a failure.
        /// </summary>
        private static bool Rethrows(CatchClauseSyntax clause, SemanticModel model, CancellationToken cancellation)
        {
            var caught = clause.Declaration?.Identifier.ValueText;
            foreach (var node in clause.Block.DescendantNodes(IsSameFunctionAndNothingCatches))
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
            // "throw (Exception)e;" throws the caught exception as much as "throw e;" does.
            while (true)
            {
                if (thrown is ParenthesizedExpressionSyntax parenthesized) thrown = parenthesized.Expression;
                else if (thrown is CastExpressionSyntax cast) thrown = cast.Expression;
                else break;
            }

            if (!string.IsNullOrEmpty(caught) && thrown is IdentifierNameSyntax name && name.Identifier.ValueText == caught) return true;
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

        /// <summary>
        /// A throw in a nested try statement may be caught there, and a <c>throw;</c> in its catch clause
        /// rethrows another exception. A try statement without a catch clause (<c>try</c>/<c>finally</c>)
        /// catches nothing: a throw in it leaves the catch block.
        /// </summary>
        private static bool IsSameFunctionAndNothingCatches(SyntaxNode node)
        {
            return IsSameFunction(node) && !(node is TryStatementSyntax nested && nested.Catches.Count != 0);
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

        private static bool IsCancellationItself(ITypeSymbol type) => IsNamed(type, "OperationCanceledException", "System");

        /// <summary>The types whose catch clause takes every OperationCanceledException: itself, SystemException and Exception.</summary>
        private static bool IsCancellationOrItsBase(ITypeSymbol type)
        {
            return IsCancellationItself(type) || IsNamed(type, "SystemException", "System") || IsSystemException(type);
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
