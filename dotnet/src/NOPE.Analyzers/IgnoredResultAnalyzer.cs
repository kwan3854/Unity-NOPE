using System.Collections.Immutable;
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
    /// a Result, or a Task, ValueTask, UniTask or Awaitable of one. The callee does not matter (a method,
    /// an interface member, a delegate), and neither does the form of the statement: an expression-bodied
    /// void method and a lambda converted to a void delegate drop their value in the same way.
    ///
    /// Not reported: everything that uses the value. <c>_ = call</c>, an assignment, a <c>return</c>, an
    /// argument, a call on the result (<c>Match</c>, <c>TryGetValue</c>, ...).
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
            var type = ValueTypeOf(dropped);
            if (type == null) return;
            var result = ResultIn(type, resultDefinition);
            if (result == null) return;

            context.ReportDiagnostic(Diagnostic.Create(
                Rules.IgnoredResult,
                dropped.Syntax.GetLocation(),
                result.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                SourceName(dropped.Syntax)));
        }

        /// <summary>The type of the value a statement drops, or null when the statement is not a call, an await or a <c>?.</c> call.</summary>
        private static ITypeSymbol ValueTypeOf(IOperation dropped)
        {
            switch (dropped)
            {
                case IInvocationOperation invocation:
                    return invocation.Type;
                case IAwaitOperation awaited:
                    return awaited.Type;
                case IConditionalAccessOperation access:
                    // The type of 'a?.Save()' is Nullable<Result>; the call itself has the Result.
                    return ValueTypeOf(access.WhenNotNull);
                default:
                    return null;
            }
        }

        /// <summary>The constructed Result in <paramref name="type"/>: the type itself, or the result of the task types around it.</summary>
        private static INamedTypeSymbol ResultIn(ITypeSymbol type, INamedTypeSymbol resultDefinition)
        {
            while (type is INamedTypeSymbol named)
            {
                if (SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, resultDefinition)) return named;
                if (!IsTaskOfOneValue(named)) return null;
                type = named.TypeArguments[0];
            }

            return null;
        }

        private static bool IsTaskOfOneValue(INamedTypeSymbol type)
        {
            switch (type.MetadataName)
            {
                case "Task`1":
                case "ValueTask`1":
                    return NopeRuntime.IsInNamespace(type, "System", "Threading", "Tasks");
                case "UniTask`1":
                    return NopeRuntime.IsInNamespace(type, "Cysharp", "Threading", "Tasks");
                case "Awaitable`1":
                    return NopeRuntime.IsInNamespace(type, "UnityEngine");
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
                            case MemberAccessExpressionSyntax member when member.Name.Identifier.ValueText == "ConfigureAwait" && member.Expression is InvocationExpressionSyntax configured:
                                syntax = configured;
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
