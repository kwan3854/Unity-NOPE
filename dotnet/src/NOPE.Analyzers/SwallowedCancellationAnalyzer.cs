using System.Collections.Immutable;
using System.Linq;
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
    /// Reported: <c>catch</c>, <c>catch (Exception)</c>, <c>catch (SystemException)</c> and the same with a
    /// name, without a filter, when the try block contains an <c>await</c> of its own (also
    /// <c>await foreach</c> and <c>await using</c>). An <c>await</c> of UniTask's
    /// <c>SuppressCancellationThrow()</c> is not one: it hands a cancellation back as a value. Neither is an
    /// <c>await</c> in the try block of a nested try statement that keeps the cancellation: one of its
    /// clauses takes it and neither that clause nor one before it rethrows or looks at cancellation.
    ///
    /// Not reported, because somebody decided what happens to cancellation or the exception goes on:
    /// <list type="bullet">
    /// <item>a catch with a <c>when</c> filter, of any shape: the rule cannot tell what a filter lets through;</item>
    /// <item>an earlier clause of the same try that takes the caller's own cancellations: its type takes
    /// every <c>OperationCanceledException</c> (no type, that type, <c>SystemException</c> or
    /// <c>Exception</c>), and it has no filter or a filter that is true for them. Such a filter tests the
    /// caught exception for that type (<c>e is OperationCanceledException</c>, also as a pattern, or
    /// UniTask's <c>e.IsOperationCanceledException()</c>), reads <c>IsCancellationRequested</c> of a
    /// token or its source (<c>when (token.IsCancellationRequested)</c>, also of <c>GetToken()</c>), or
    /// compares the exception's token with a token (<c>when (e.CancellationToken == token)</c>); an
    /// <c>||</c> needs one such side, an <c>&amp;&amp;</c> two. That is how code tells its own
    /// cancellation from a timeout or from somebody else's, so what reaches the catch of everything was
    /// left to it on purpose;</item>
    /// <item>a catch block that rethrows: <c>throw;</c>, <c>throw e;</c>, a throw of an
    /// <c>OperationCanceledException</c>, or <c>ExceptionDispatchInfo.Capture(e).Throw()</c>, also inside
    /// a <c>try</c>/<c>finally</c> of the block. Throwing another exception does not count: it turns the
    /// cancellation into a failure;</item>
    /// <item>a catch block that looks at cancellation: it names <c>OperationCanceledException</c> itself,
    /// reads <c>IsCancellationRequested</c> or calls <c>ThrowIfCancellationRequested</c> on a
    /// <c>CancellationToken</c> or its source, calls UniTask's <c>IsOperationCanceledException()</c>, or
    /// asks a task whether it was cancelled (<c>task.IsCanceled</c>, <c>TaskStatus.Canceled</c>,
    /// <c>UniTaskStatus.Canceled</c>, UniTask's <c>status.IsCanceled()</c>).</item>
    /// </list>
    /// Any other earlier clause leaves the cancellations to the catch of everything: a derived type
    /// (<c>TaskCanceledException</c>), a narrower type, a filter that may be false for the caller's own
    /// cancellation (<c>when (!token.IsCancellationRequested)</c>) or that the rule cannot read
    /// (<c>when (IsMine(e))</c>).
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
            if (clause.Declaration != null && !IsBaseOfCancellation(model.GetTypeInfo(clause.Declaration.Type, cancellation).Type)) return;
            if (!Awaits(statement.Block, model, cancellation)) return;

            foreach (var earlier in statement.Catches)
            {
                if (earlier == clause) break;
                if (TakesCancellation(earlier, model, cancellation)) return;
            }

            if (Rethrows(clause, model, cancellation) || LooksAtCancellation(clause.Block, model, cancellation)) return;

            context.ReportDiagnostic(Diagnostic.Create(Rules.SwallowedCancellation, clause.CatchKeyword.GetLocation()));
        }

        /// <summary>
        /// True when the block awaits in the function it belongs to, and a cancellation of that await can
        /// leave the block: an await in a lambda or a local function is not the block's own, an await of
        /// UniTask's <c>SuppressCancellationThrow()</c> throws no cancellation, and the cancellations of the
        /// try block of a nested try statement that keeps them (<see cref="KeepsCancellation"/>) stay
        /// there. The catch blocks and the finally block of a nested try statement are looked at as any
        /// other block.
        /// </summary>
        private static bool Awaits(BlockSyntax block, SemanticModel model, CancellationToken cancellation)
        {
            foreach (var node in block.DescendantNodes(IsSameFunctionAndNotATry))
            {
                switch (node)
                {
                    case AwaitExpressionSyntax awaited when !SuppressesCancellation(awaited.Expression, model, cancellation):
                    case CommonForEachStatementSyntax loop when loop.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword):
                    case UsingStatementSyntax usingStatement when usingStatement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword):
                    case LocalDeclarationStatementSyntax declaration when declaration.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword):
                    case TryStatementSyntax nested when AwaitsPastIt(nested, model, cancellation):
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// True when a cancellation of an await inside the nested try statement can leave it: from its try
        /// block unless the statement keeps it, from its catch blocks and its finally block always.
        /// </summary>
        private static bool AwaitsPastIt(TryStatementSyntax nested, SemanticModel model, CancellationToken cancellation)
        {
            if (Awaits(nested.Block, model, cancellation) && !KeepsCancellation(nested, model, cancellation)) return true;
            foreach (var clause in nested.Catches)
            {
                if (Awaits(clause.Block, model, cancellation)) return true;
            }

            return nested.Finally != null && Awaits(nested.Finally.Block, model, cancellation);
        }

        /// <summary>
        /// True when the try statement keeps the caller's own cancellations of its try block: one of its
        /// clauses takes them (<see cref="TakesCancellation"/>), and neither that clause nor one before it
        /// that may catch a cancellation rethrows or looks at cancellation. A clause before it may take some
        /// cancellations (a <c>catch (TaskCanceledException) { throw; }</c>) and pass them on; a clause for a
        /// type that no cancellation is (<c>catch (IOException) { throw; }</c>) passes none on (#271).
        /// </summary>
        private static bool KeepsCancellation(TryStatementSyntax nested, SemanticModel model, CancellationToken cancellation)
        {
            foreach (var clause in nested.Catches)
            {
                if (!MayCatchCancellation(clause, model, cancellation)) continue;
                if (Rethrows(clause, model, cancellation) || LooksAtCancellation(clause.Block, model, cancellation)) return false;
                if (TakesCancellation(clause, model, cancellation)) return true;
            }

            return false;
        }

        /// <summary>
        /// True for a clause that can catch an OperationCanceledException: one without a type, or for the
        /// exception, a type derived from it or a base of it.
        /// </summary>
        private static bool MayCatchCancellation(CatchClauseSyntax clause, SemanticModel model, CancellationToken cancellation)
        {
            if (clause.Declaration == null) return true;
            var type = model.GetTypeInfo(clause.Declaration.Type, cancellation).Type;
            return IsCancellationException(type) || IsBaseOfCancellation(type);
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
        /// True for a clause that takes the caller's own cancellations, so that none reaches the clauses
        /// after it: its type takes every OperationCanceledException (no type, the exception itself,
        /// SystemException or Exception), and it has no filter or one that is true for those cancellations
        /// (<see cref="HoldsForOwnCancellation"/>). A clause for a derived type (TaskCanceledException) or a
        /// narrower type takes only some of them, whatever its filter asks.
        /// </summary>
        private static bool TakesCancellation(CatchClauseSyntax earlier, SemanticModel model, CancellationToken cancellation)
        {
            if (earlier.Declaration != null && !IsCancellationOrItsBase(model.GetTypeInfo(earlier.Declaration.Type, cancellation).Type)) return false;
            return earlier.Filter == null || HoldsForOwnCancellation(earlier.Filter.FilterExpression, earlier.Declaration?.Identifier.ValueText, model, cancellation);
        }

        /// <summary>
        /// True for a filter that is true for the caller's own cancellation:
        /// <list type="bullet">
        /// <item>a test of the caught exception <c>e</c> that every OperationCanceledException passes:
        /// <c>e is OperationCanceledException</c> (also as a pattern) or UniTask's
        /// <c>e.IsOperationCanceledException()</c>;</item>
        /// <item>a read of <c>IsCancellationRequested</c> on a CancellationToken or its source, wherever the
        /// token comes from (<c>token</c>, <c>source.Token</c>, <c>GetToken()</c>): the caller's own
        /// cancellation comes with its token cancelled;</item>
        /// <item>a comparison of the exception's token with a token, with <c>==</c> or
        /// <c>Equals(CancellationToken)</c> (<c>e.CancellationToken == token</c>): the caller's own
        /// cancellation carries its token. Not with <c>CancellationToken.None</c> or <c>default</c>, which
        /// no source cancels;</item>
        /// <item>an <c>||</c> with such a test on one side, and an <c>&amp;&amp;</c> with one on both sides.</item>
        /// </list>
        /// Any other filter, a negation among them (<c>!token.IsCancellationRequested</c>), may be false for
        /// that cancellation, and the rule cannot tell: the catch of everything after it is reported. Which
        /// token is the caller's is not known either: a filter on any token counts.
        /// </summary>
        private static bool HoldsForOwnCancellation(ExpressionSyntax filter, string caught, SemanticModel model, CancellationToken cancellation)
        {
            while (filter is ParenthesizedExpressionSyntax parenthesized) filter = parenthesized.Expression;
            switch (filter)
            {
                case BinaryExpressionSyntax either when either.IsKind(SyntaxKind.LogicalOrExpression):
                    return HoldsForOwnCancellation(either.Left, caught, model, cancellation) || HoldsForOwnCancellation(either.Right, caught, model, cancellation);
                case BinaryExpressionSyntax both when both.IsKind(SyntaxKind.LogicalAndExpression):
                    return HoldsForOwnCancellation(both.Left, caught, model, cancellation) && HoldsForOwnCancellation(both.Right, caught, model, cancellation);
                case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.IsExpression):
                    return IsCaught(binary.Left, caught) && IsCancellationItself(TypeNamedBy(binary.Right, model, cancellation));
                case BinaryExpressionSyntax equal when equal.IsKind(SyntaxKind.EqualsExpression):
                    return ComparesTheTokenOfACancellation(equal.Left, equal.Right, model, cancellation);
                case IsPatternExpressionSyntax pattern:
                    return IsCaught(pattern.Expression, caught) && MatchesEveryCancellation(pattern.Pattern, model, cancellation);
                case InvocationExpressionSyntax invocation:
                    return IsUniTaskTestForCancellation(invocation, caught, model, cancellation) || IsEqualsOfATokenOfACancellation(invocation, model, cancellation);
                default:
                    return model.GetSymbolInfo(filter, cancellation).Symbol is IPropertySymbol property
                        && property.Name == "IsCancellationRequested"
                        && IsTokenOrSource(property.ContainingType);
            }
        }

        /// <summary>The token an OperationCanceledException carries (<c>e.CancellationToken</c>): the token of the source that cancelled.</summary>
        private static bool IsTokenOfACancellation(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellation)
        {
            return model.GetSymbolInfo(expression, cancellation).Symbol is IPropertySymbol property
                && property.Name == "CancellationToken"
                && IsCancellationItself(property.ContainingType);
        }

        /// <summary>
        /// <c>a.Equals(b)</c> of a CancellationToken with a CancellationToken, where <c>a</c> or <c>b</c> is
        /// the token of an OperationCanceledException and the other is not a token that no source cancels.
        /// Only <c>Equals(CancellationToken)</c>: <c>Equals(object)</c> is false for a null or a string, and
        /// the rule does not judge what an object argument holds (#271).
        /// </summary>
        private static bool IsEqualsOfATokenOfACancellation(InvocationExpressionSyntax invocation, SemanticModel model, CancellationToken cancellation)
        {
            return invocation.Expression is MemberAccessExpressionSyntax access
                && invocation.ArgumentList.Arguments.Count == 1
                && model.GetSymbolInfo(invocation, cancellation).Symbol is IMethodSymbol method
                && method.Name == "Equals"
                && method.Parameters.Length == 1
                && IsToken(method.Parameters[0].Type)
                && IsToken(method.ContainingType)
                && ComparesTheTokenOfACancellation(access.Expression, invocation.ArgumentList.Arguments[0].Expression, model, cancellation);
        }

        /// <summary>
        /// Two tokens compared, one of them the token of an OperationCanceledException and the other not
        /// <c>CancellationToken.None</c> or <c>default</c>: no source cancels those, so the caller's
        /// cancellation never carries one (#271).
        /// </summary>
        private static bool ComparesTheTokenOfACancellation(ExpressionSyntax left, ExpressionSyntax right, SemanticModel model, CancellationToken cancellation)
        {
            return IsTokenOfACancellation(left, model, cancellation) && !IsNoToken(right, model, cancellation)
                || IsTokenOfACancellation(right, model, cancellation) && !IsNoToken(left, model, cancellation);
        }

        /// <summary><c>CancellationToken.None</c>, <c>default</c> or <c>default(CancellationToken)</c>.</summary>
        private static bool IsNoToken(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellation)
        {
            while (expression is ParenthesizedExpressionSyntax parenthesized) expression = parenthesized.Expression;
            return expression.IsKind(SyntaxKind.DefaultLiteralExpression)
                || expression is DefaultExpressionSyntax
                || model.GetSymbolInfo(expression, cancellation).Symbol is IPropertySymbol property
                && property.Name == "None"
                && IsToken(property.ContainingType);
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

        /// <summary>True when the expression is the caught exception's own name. A clause without a name has none (null or empty).</summary>
        private static bool IsCaught(ExpressionSyntax expression, string caught)
        {
            while (expression is ParenthesizedExpressionSyntax parenthesized) expression = parenthesized.Expression;
            return !string.IsNullOrEmpty(caught) && expression is IdentifierNameSyntax name && name.Identifier.ValueText == caught;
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

        /// <summary>True when the block looks at cancellation: it names a symbol of <see cref="IsAboutCancellation"/>.</summary>
        private static bool LooksAtCancellation(SyntaxNode scope, SemanticModel model, CancellationToken cancellation)
        {
            foreach (var name in scope.DescendantNodes(IsSameFunctionAndNotAName).OfType<IdentifierNameSyntax>())
            {
                if (IsAboutCancellation(model.GetSymbolInfo(name, cancellation).Symbol)) return true;
            }

            return false;
        }

        /// <summary>
        /// True for OperationCanceledException itself; for what a token or its source says
        /// (<c>IsCancellationRequested</c>, <c>ThrowIfCancellationRequested</c>); for UniTask's test
        /// (<c>IsOperationCanceledException()</c>); and for what a task says about its cancellation: Task's
        /// and ValueTask's <c>IsCanceled</c>, <c>TaskStatus.Canceled</c>, <c>UniTaskStatus.Canceled</c> and
        /// UniTask's <c>IsCanceled()</c> of a status. One case per kind of symbol: a case with a
        /// <c>when</c> clause makes the compiler test the other kinds too, in branches no symbol takes.
        /// </summary>
        private static bool IsAboutCancellation(ISymbol symbol)
        {
            switch (symbol)
            {
                case INamedTypeSymbol type:
                    return IsNamed(type, "OperationCanceledException", "System");
                case IPropertySymbol property:
                    return property.Name == "IsCancellationRequested" && IsTokenOrSource(property.ContainingType)
                        || property.Name == "IsCanceled" && (IsNamed(property.ContainingType, "Task", "System", "Threading", "Tasks") || IsNamed(property.ContainingType, "ValueTask", "System", "Threading", "Tasks"));
                case IMethodSymbol method:
                    return method.Name == "ThrowIfCancellationRequested" && IsTokenOrSource(method.ContainingType)
                        || (method.Name == "IsOperationCanceledException" || method.Name == "IsCanceled") && NopeRuntime.IsInNamespace(method.ContainingType, "Cysharp", "Threading", "Tasks");
                case IFieldSymbol field:
                    return field.Name == "Canceled" && (IsNamed(field.ContainingType, "TaskStatus", "System", "Threading", "Tasks") || IsNamed(field.ContainingType, "UniTaskStatus", "Cysharp", "Threading", "Tasks"));
                default:
                    return false;
            }
        }

        private static bool IsSameFunction(SyntaxNode node)
        {
            return !(node is AnonymousFunctionExpressionSyntax) && !(node is LocalFunctionStatementSyntax);
        }

        /// <summary>A nested try statement is looked at on its own (<see cref="AwaitsPastIt"/>).</summary>
        private static bool IsSameFunctionAndNotATry(SyntaxNode node)
        {
            return IsSameFunction(node) && !(node is TryStatementSyntax);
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

        /// <summary>Exception and SystemException: a catch of either takes every OperationCanceledException, and other exceptions.</summary>
        private static bool IsBaseOfCancellation(ITypeSymbol type)
        {
            return IsNamed(type, "Exception", "System") || IsNamed(type, "SystemException", "System");
        }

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
            return IsCancellationItself(type) || IsBaseOfCancellation(type);
        }

        private static bool IsTokenOrSource(INamedTypeSymbol type)
        {
            return IsToken(type) || IsNamed(type, "CancellationTokenSource", "System", "Threading");
        }

        private static bool IsToken(ITypeSymbol type) => IsNamed(type, "CancellationToken", "System", "Threading");

        private static bool IsNamed(ITypeSymbol type, string name, params string[] containingNamespace)
        {
            return type != null && type.Name == name && NopeRuntime.IsInNamespace(type, containingNamespace);
        }
    }
}
