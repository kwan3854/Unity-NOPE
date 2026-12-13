using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace NOPE.Analyzers
{
    /// <summary>
    /// NOPE001: a statement drops a <c>Result&lt;T, E&gt;</c>.
    ///
    /// Reported: a call, an <c>await</c> or a <c>?.</c> call that is used as a statement and whose value is
    /// a Result, or a Task, ValueTask, UniTask or Awaitable of one (also a nullable one, and a task that
    /// went through <c>ConfigureAwait</c>). The callee does not matter (a method, an interface member, a
    /// delegate, a function pointer), and neither does the form of the statement: an expression-bodied void method and a
    /// lambda converted to a void delegate drop their value in the same way.
    ///
    /// Not reported: everything that uses the value. <c>_ = call</c>, an assignment, a <c>return</c>, an
    /// argument, a call on the result (<c>Match</c>, <c>TryGetValue</c>, ...).
    ///
    /// Not reported either, because the statement is not what it looks like:
    /// a lambda that becomes an expression tree is never run, and <c>_ =</c> does not compile there
    /// (CS0832); a lambda handed to NUnit as a test delegate (<c>Assert.Throws(() => Save())</c>) is run
    /// for what it throws, not for what it returns.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class IgnoredResultAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rules.IgnoredResult);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var result = NopeRuntime.FindResult(start.Compilation);
                if (result == null) return;
                start.RegisterOperationAction(operation => Analyze(operation, result), OperationKind.ExpressionStatement);
            });
        }

        private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol resultDefinition)
        {
            var dropped = ((IExpressionStatementOperation)context.Operation).Operation;
            var result = ResultIn(ValueTypeOf(dropped, context.CancellationToken), resultDefinition);
            if (result == null) return;
            if (IsInExpressionTreeOrTestDelegate(context.Operation)) return;

            context.ReportDiagnostic(Diagnostic.Create(
                Rules.IgnoredResult,
                dropped.Syntax.GetLocation(),
                result.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                SourceName(dropped.Syntax)));
        }

        /// <summary>
        /// True when the statement is the body of a lambda that NUnit takes as a test delegate, or sits
        /// anywhere inside a lambda that the compiler turns into an expression tree.
        /// </summary>
        private static bool IsInExpressionTreeOrTestDelegate(IOperation statement)
        {
            var nearest = true;
            for (var current = statement.Parent; current != null; current = current.Parent)
            {
                if (current is ILocalFunctionOperation) nearest = false;
                if (!(current is IAnonymousFunctionOperation)) continue;

                // The lambda's parent says what it becomes: a delegate creation, or a conversion to an
                // expression tree. The types a lambda converts to in System.Linq.Expressions are
                // Expression<TDelegate> and, since C# 10, its base types LambdaExpression and Expression.
                // There is no target type when the code around the lambda does not compile.
                var target = current.Parent?.Type;
                if (NopeRuntime.IsInNamespace(target, "System", "Linq", "Expressions")) return true;
                if (nearest && IsTestDelegate(target)) return true;
                nearest = false;
            }

            return false;
        }

        /// <summary>NUnit's delegates, by name: the analyzer has no reference to NUnit, and a project need not have one.</summary>
        private static bool IsTestDelegate(ITypeSymbol type)
        {
            switch (type?.MetadataName)
            {
                case "TestDelegate":
                case "AsyncTestDelegate":
                    return NopeRuntime.IsInNamespace(type, "NUnit", "Framework");
                case "ActualValueDelegate`1":
                    return NopeRuntime.IsInNamespace(type, "NUnit", "Framework", "Constraints");
                default:
                    return false;
            }
        }

        /// <summary>
        /// The type of the value a statement drops, or null when the statement is not a call, an await or a
        /// <c>?.</c> call. A call through a function pointer (<c>delegate*&lt;Result&lt;T, E&gt;&gt;</c>) is
        /// no IInvocationOperation: Roslyn 3.8 has no operation for it, and later versions have one that an
        /// analyzer built against 3.8 cannot name. Its value is the return type of the pointer.
        /// </summary>
        private static ITypeSymbol ValueTypeOf(IOperation dropped, CancellationToken cancellation)
        {
            switch (dropped)
            {
                case IInvocationOperation invocation:
                    return invocation.Type;
                case IAwaitOperation awaited:
                    return awaited.Type;
                case IConditionalAccessOperation access:
                    // The type of 'a?.Save()' is Nullable<Result>; the call itself has the Result.
                    return ValueTypeOf(access.WhenNotNull, cancellation);
                default:
                    return dropped.Syntax is InvocationExpressionSyntax call
                        && dropped.SemanticModel.GetTypeInfo(call.Expression, cancellation).Type is IFunctionPointerTypeSymbol pointer
                        ? pointer.Signature.ReturnType
                        : null;
            }
        }

        /// <summary>The constructed Result in <paramref name="type"/>: the type itself, or the one value of the types around it.</summary>
        private static INamedTypeSymbol ResultIn(ITypeSymbol type, INamedTypeSymbol resultDefinition)
        {
            while (type is INamedTypeSymbol named)
            {
                if (SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, resultDefinition)) return named;
                if (!HoldsOneValue(named)) return null;
                type = named.TypeArguments[0];
            }

            return null;
        }

        /// <summary>The types whose one type argument is the value they carry: the task types, what ConfigureAwait makes of them, and Nullable.</summary>
        private static bool HoldsOneValue(INamedTypeSymbol type)
        {
            switch (type.MetadataName)
            {
                case "Task`1":
                case "ValueTask`1":
                    return NopeRuntime.IsInNamespace(type, "System", "Threading", "Tasks");
                case "ConfiguredTaskAwaitable`1":
                case "ConfiguredValueTaskAwaitable`1":
                    return NopeRuntime.IsInNamespace(type, "System", "Runtime", "CompilerServices");
                case "UniTask`1":
                    return NopeRuntime.IsInNamespace(type, "Cysharp", "Threading", "Tasks");
                case "Awaitable`1":
                    return NopeRuntime.IsInNamespace(type, "UnityEngine");
                case "Nullable`1":
                    return NopeRuntime.IsInNamespace(type, "System");
                default:
                    return false;
            }
        }

        /// <summary>What the message calls the source of the dropped value: the name of the called member, or the awaited expression.</summary>
        private static string SourceName(SyntaxNode syntax)
        {
            while (true)
            {
                switch (syntax)
                {
                    case AwaitExpressionSyntax awaited:
                        syntax = awaited.Expression;
                        continue;
                    case ParenthesizedExpressionSyntax parenthesized:
                        syntax = parenthesized.Expression;
                        continue;
                    case ConditionalAccessExpressionSyntax access:
                        syntax = access.WhenNotNull;
                        continue;
                    case InvocationExpressionSyntax invocation:
                        switch (invocation.Expression)
                        {
                            // 'await SaveAsync().ConfigureAwait(false)': the result comes from SaveAsync.
                            case MemberAccessExpressionSyntax member when member.Name.Identifier.ValueText == "ConfigureAwait":
                                syntax = member.Expression;
                                continue;
                            case MemberAccessExpressionSyntax member:
                                return member.Name.Identifier.ValueText;
                            case MemberBindingExpressionSyntax binding:
                                return binding.Name.Identifier.ValueText;
                            case SimpleNameSyntax name:
                                return name.Identifier.ValueText;
                            default:
                                return invocation.Expression.ToString();
                        }

                    default:
                        return syntax.ToString();
                }
            }
        }
    }
}
