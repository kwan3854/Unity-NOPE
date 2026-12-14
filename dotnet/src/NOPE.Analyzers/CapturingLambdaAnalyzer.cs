using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace NOPE.Analyzers
{
    /// <summary>
    /// NOPE004: a lambda that captures a variable is passed to a method of NOPE that has an overload with a state
    /// for the same call. A capturing lambda costs a closure and a new delegate each time it is created; with the
    /// state overload the lambda captures nothing, and the compiler caches it.
    ///
    /// Reported: a lambda or an anonymous method, written as an argument of the call, that uses a local, a
    /// parameter or <c>this</c> of the code around it, where <see cref="StateOverloads"/> finds the overload with a
    /// state and that overload passes the state to this argument's callback.
    ///
    /// Not reported, because the state would not do what the capture does: a lambda that captures a variable
    /// that is written after its declaration (anywhere in the method, the lambda included), or a variable of a
    /// struct that is not read-only (the state is a copy); a lambda that calls <c>base</c> or a local function
    /// from outside it (what that function captures is not seen here); a lambda of a query expression. Test
    /// classes are not analyzed either (<see cref="TestCode"/>), whatever the assembly references: what a test
    /// allocates never reaches a player.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class CapturingLambdaAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rules.CapturingLambda);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var result = NopeRuntime.FindResult(start.Compilation);
                if (result == null) return;
                var overloads = new StateOverloads(result.ContainingAssembly);
                var tests = new TestCode();
                start.RegisterOperationAction(operation => Analyze(operation, overloads, tests), OperationKind.Invocation);
            });
        }

        private static void Analyze(OperationAnalysisContext context, StateOverloads overloads, TestCode tests)
        {
            var invocation = (IInvocationOperation)context.Operation;
            var method = invocation.TargetMethod;
            if (!overloads.IsNope(method)) return;
            var stated = overloads.Stated(method.OriginalDefinition);
            if (stated == null || InExpressionTree(invocation)) return;
            foreach (var argument in invocation.Arguments)
            {
                var lambda = (argument.Value as IDelegateCreationOperation)?.Target as IAnonymousFunctionOperation;
                if (lambda == null || !(lambda.Syntax is AnonymousFunctionExpressionSyntax)) continue;
                if (!stated[argument.Parameter.Ordinal]) continue;
                var captured = Captures.Of(lambda, invocation).Names;
                if (captured.Count == 0) continue;
                if (tests.Contains(context.ContainingSymbol)) return;
                context.ReportDiagnostic(Diagnostic.Create(Rules.CapturingLambda, Head(lambda.Syntax), Names(captured), method.Name, State(captured)));
            }
        }

        /// <summary>True when <paramref name="operation"/> is inside a lambda that becomes an expression tree.</summary>
        private static bool InExpressionTree(IOperation operation)
        {
            for (var current = operation.Parent; current != null; current = current.Parent)
            {
                if (current is IAnonymousFunctionOperation && NopeRuntime.IsInNamespace(current.Parent?.Type, "System", "Linq", "Expressions")) return true;
            }

            return false;
        }

        /// <summary>The lambda up to its arrow (<c>x =&gt;</c>), or an anonymous method up to its parameters (<c>delegate (int x)</c>).</summary>
        private static Location Head(SyntaxNode syntax)
        {
            int end;
            switch (syntax)
            {
                case LambdaExpressionSyntax lambda:
                    end = lambda.ArrowToken.Span.End;
                    break;
                case AnonymousMethodExpressionSyntax method:
                    end = method.ParameterList?.Span.End ?? method.DelegateKeyword.Span.End;
                    break;
                default:
                    end = syntax.Span.End;
                    break;
            }

            return Location.Create(syntax.SyntaxTree, Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(syntax.SpanStart, end));
        }

        /// <summary>What to pass as the state: the one variable, or a tuple of them.</summary>
        private static string State(IReadOnlyList<string> captured) => captured.Count == 1 ? captured[0] : "(" + string.Join(", ", captured) + ")";

        private static string Names(IReadOnlyList<string> captured)
        {
            if (captured.Count == 1) return "'" + captured[0] + "'";
            return string.Join(", ", captured.Take(captured.Count - 1).Select(name => "'" + name + "'")) + " and '" + captured[captured.Count - 1] + "'";
        }

        /// <summary>
        /// What a lambda captures, in the order of first use; nothing when it is not sure that a state could replace the
        /// captures. The code fix (#305) reads the same answer, so it rewrites exactly what the rule reports.
        /// </summary>
        internal sealed class Captures
        {
            private static readonly IReadOnlyList<string> Nothing = new string[0];
            private static readonly IReadOnlyList<IOperation> NoUse = new IOperation[0];

            private readonly IMethodSymbol _lambda;
            private readonly List<string> _names = new List<string>();
            private readonly List<IOperation> _uses = new List<IOperation>();
            private readonly HashSet<ISymbol> _variables = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            private bool _unsure;

            private Captures(IMethodSymbol lambda)
            {
                _lambda = lambda;
            }

            /// <summary>The names of the captured variables, <c>this</c> for the instance; empty when a state cannot replace them.</summary>
            public IReadOnlyList<string> Names { get; private set; } = Nothing;

            /// <summary>
            /// Each use of a captured variable in the lambda: a reference to a local or a parameter, or the instance
            /// (written as <c>this</c>, or implied by the name of a member). Empty when <see cref="Names"/> is.
            /// </summary>
            public IReadOnlyList<IOperation> Uses { get; private set; } = NoUse;

            /// <summary>True when the lambda captures something that a state cannot replace: the rule and the fix leave the call alone.</summary>
            public bool Unsure { get; private set; }

            public static Captures Of(IAnonymousFunctionOperation lambda, IOperation call)
            {
                var captures = new Captures(lambda.Symbol);
                captures.Walk(lambda.Body);
                if (captures._names.Count == 0 && !captures._unsure) return captures;
                if (captures._unsure || captures.WrittenIn(Root(call)))
                {
                    captures.Unsure = true;
                    return captures;
                }

                captures.Names = captures._names;
                captures.Uses = captures._uses;
                return captures;
            }

            /// <summary>Walks the lambda body, skipping <c>nameof</c> expressions which never capture.</summary>
            private void Walk(IOperation operation)
            {
                if (operation is INameOfOperation) return;
                Use(operation);
                foreach (var child in operation.Children) Walk(child);
            }

            private void Use(IOperation operation)
            {
                switch (operation)
                {
                    case ILocalReferenceOperation local when !local.Local.IsConst && !Inside(local.Local):
                        Capture(local, local.Local, local.Local.Type);
                        break;
                    case IParameterReferenceOperation parameter when !Inside(parameter.Parameter):
                        Capture(parameter, parameter.Parameter, parameter.Parameter.Type);
                        break;
                    case IInstanceReferenceOperation instance when instance.ReferenceKind == InstanceReferenceKind.ContainingTypeInstance:
                        if (instance.Syntax is BaseExpressionSyntax) _unsure = true;
                        else if (_variables.Add(_lambda.ContainingType)) _names.Add("this");
                        _uses.Add(instance);
                        break;
                    case IInvocationOperation invocation when IsOuterLocalFunction(invocation.TargetMethod):
                    case IMethodReferenceOperation reference when IsOuterLocalFunction(reference.Method):
                        _unsure = true;
                        break;
                }
            }

            private void Capture(IOperation use, ISymbol variable, ITypeSymbol type)
            {
                if (IsMutableStruct(type)) _unsure = true;
                if (_variables.Add(variable)) _names.Add(variable.Name);
                _uses.Add(use);
            }

            /// <summary>True for a symbol declared in the lambda, or in a lambda or local function inside it.</summary>
            private bool Inside(ISymbol symbol)
            {
                for (var container = symbol.ContainingSymbol; container is IMethodSymbol method; container = method.ContainingSymbol)
                {
                    if (SymbolEqualityComparer.Default.Equals(method, _lambda)) return true;
                    if (method.MethodKind != MethodKind.AnonymousFunction && method.MethodKind != MethodKind.LocalFunction) return false;
                }

                return false;
            }

            private bool IsOuterLocalFunction(IMethodSymbol method) => method.MethodKind == MethodKind.LocalFunction && !method.IsStatic && !Inside(method);

            /// <summary>A copy of a struct is another variable: a state would not see what is done to the captured one.</summary>
            internal static bool IsMutableStruct(ITypeSymbol type)
            {
                if (type.IsReferenceType || type.TypeKind == TypeKind.Enum || type.SpecialType != SpecialType.None) return false;
                if (type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T) return IsMutableStruct(named.TypeArguments[0]);
                return !type.IsReadOnly;
            }

            /// <summary>
            /// True when the method writes a captured variable after its declaration: an assignment, ++, a ref or
            /// out argument, an address, a ref local or ref assignment that names it. A write through it (a field of
            /// an object, an element of an array) changes what the variable points to, which a state sees as well.
            /// </summary>
            private bool WrittenIn(IOperation root)
            {
                foreach (var operation in root.DescendantsAndSelf())
                {
                    switch (operation)
                    {
                        case IAssignmentOperation assignment when Writes(assignment.Target):
                        case ISimpleAssignmentOperation alias when alias.IsRef && Writes(alias.Value):
                        case IIncrementOrDecrementOperation increment when Writes(increment.Target):
                        case IArgumentOperation argument when argument.Parameter != null && argument.Parameter.RefKind != RefKind.None && argument.Parameter.RefKind != RefKind.In && Writes(argument.Value):
                        case IAddressOfOperation address when Writes(address.Reference):
                        case IVariableDeclaratorOperation declarator when declarator.Symbol.RefKind != RefKind.None && declarator.Initializer != null && Writes(declarator.Initializer.Value):
                            return true;
                    }
                }

                return false;
            }

            private bool Writes(IOperation target)
            {
                switch (target)
                {
                    case ILocalReferenceOperation local:
                        return !local.IsDeclaration && _variables.Contains(local.Local);
                    case IParameterReferenceOperation parameter:
                        return _variables.Contains(parameter.Parameter);
                    case ITupleOperation tuple:
                        return tuple.Elements.Any(Writes);
                    case IConditionalOperation conditional:
                        return Writes(conditional.WhenTrue) || Writes(conditional.WhenFalse);
                    default:
                        return false;
                }
            }

            private static IOperation Root(IOperation operation)
            {
                while (operation.Parent != null) operation = operation.Parent;
                return operation;
            }
        }
    }
}
