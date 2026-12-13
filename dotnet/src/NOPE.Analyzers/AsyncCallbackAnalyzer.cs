using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace NOPE.Analyzers
{
    /// <summary>
    /// NOPE006: an <c>async</c> lambda or anonymous method that a NOPE method takes as a synchronous
    /// callback (finding A-8 of the audit on #84). The rule is off until a project asks for it (<see cref="Rules"/>).
    ///
    /// Reported, where the compiler bound the lambda to a parameter of a method of NOPE.Runtime:
    /// <list type="bullet">
    /// <item>a delegate that returns <c>void</c> (<c>Action&lt;T&gt;</c> of Tap, TapError, Match, Execute,
    /// ...): the lambda runs as <c>async void</c>. The chain goes on before it ends, and an exception in it
    /// goes to the synchronization context instead of into the Result;</item>
    /// <item>a delegate whose declared return type is a type parameter that the method's declared return
    /// type holds inside a Result or a Maybe (<c>Func&lt;T, TNew&gt;</c> of Map, Select, MapError), when the
    /// lambda made that a Task, ValueTask, UniTask, UniTaskVoid or Awaitable: <c>Map</c> then returns
    /// <c>Result&lt;Task&lt;X&gt;, E&gt;</c>, a task that nothing awaits. UniTaskVoid counts: it is
    /// fire-and-forget as async void is.</item>
    /// </list>
    ///
    /// Not reported: a lambda that an async overload of NOPE took (<c>Func&lt;T, UniTask&gt;</c>,
    /// <c>Func&lt;T, Awaitable&lt;TNew&gt;&gt;</c>: their declared return types are task types, not type
    /// parameters); a <c>Func</c> whose type parameter is the method's own return type or is not inside a
    /// Result or Maybe (<c>await result.Match(async x =&gt; ..., async e =&gt; ...)</c> returns the task to
    /// the caller); a lambda passed to a parameter that is not a delegate in NOPE's declaration
    /// (<c>Result&lt;Func&lt;Task&gt;, E&gt;.Success(async () =&gt; ...)</c> stores the function); a lambda
    /// that becomes a delegate before the NOPE call (a local of type <c>Action</c>: its type is the code's
    /// own choice); a method group; a call of any method outside NOPE.Runtime.
    ///
    /// Which overload a line binds to depends on the build: the same <c>Tap(async x =&gt; ...)</c> takes
    /// NOPE's <c>Func&lt;T, UniTask&gt;</c> overload with NOPE_UNITASK and the <c>Action&lt;T&gt;</c> one
    /// without it. The rule reads what the compiler chose, so it reports the line in one build and not in
    /// the other.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class AsyncCallbackAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rules.AsyncCallback);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var result = NopeRuntime.FindResult(start.Compilation);
                if (result == null) return;
                var maybe = NopeRuntime.FindMaybe(result);
                start.RegisterOperationAction(operation => Analyze(operation, result, maybe), OperationKind.AnonymousFunction);
            });
        }

        private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol result, INamedTypeSymbol maybe)
        {
            var lambda = (IAnonymousFunctionOperation)context.Operation;
            if (!lambda.Symbol.IsAsync) return;
            if (!(lambda.Parent is IDelegateCreationOperation creation) || !(creation.Parent is IArgumentOperation argument)) return;
            var parameter = argument.Parameter;
            if (!(parameter?.ContainingSymbol is IMethodSymbol method)) return;
            if (!SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, result.ContainingAssembly)) return;
            var invoke = (creation.Type as INamedTypeSymbol)?.DelegateInvokeMethod;
            if (invoke == null) return;

            string reason;
            if (invoke.ReturnsVoid)
            {
                reason = "it runs as async void, so the chain goes on before it ends and an exception in it goes to the synchronization context";
            }
            else
            {
                if (!IsTaskType(invoke.ReturnType)) return;
                if (!(DeclaredReturnType(method, parameter) is ITypeParameterSymbol declared)) return;
                var definition = (method.ReducedFrom ?? method).OriginalDefinition;
                if (!HoldsInResult(definition.ReturnType, declared, result, maybe)) return;
                reason = "its " + Display(invoke.ReturnType) + " ends up inside the returned " + Display(method.ReturnType) + ", and nothing awaits it";
            }

            context.ReportDiagnostic(Diagnostic.Create(Rules.AsyncCallback, AsyncKeyword(lambda.Syntax), method.Name, reason));
        }

        /// <summary>
        /// The return type of the delegate that NOPE's declaration of <paramref name="method"/> gives the
        /// parameter, in terms of the declaration's type parameters (TNew of Func&lt;T, TNew&gt;), or null when
        /// the declared parameter is not a delegate.
        /// </summary>
        private static ITypeSymbol DeclaredReturnType(IMethodSymbol method, IParameterSymbol parameter)
        {
            var definition = (method.ReducedFrom ?? method).OriginalDefinition;
            foreach (var declared in definition.Parameters)
            {
                if (declared.Name == parameter.Name) return (declared.Type as INamedTypeSymbol)?.DelegateInvokeMethod?.ReturnType;
            }

            return null;
        }

        /// <summary>
        /// True when <paramref name="type"/> holds <paramref name="typeParameter"/> in a type argument of a
        /// Result or a Maybe, at any depth: Result&lt;TNew, E&gt;, Maybe&lt;TNew&gt;, UniTask&lt;Result&lt;T, TNew&gt;&gt;.
        /// False for the type parameter itself (Match returns what its callbacks return).
        /// </summary>
        private static bool HoldsInResult(ITypeSymbol type, ITypeParameterSymbol typeParameter, INamedTypeSymbol result, INamedTypeSymbol maybe)
        {
            if (!(type is INamedTypeSymbol named)) return false;
            var holder = SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, result) || SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, maybe);
            foreach (var argument in named.TypeArguments)
            {
                if (holder && Mentions(argument, typeParameter)) return true;
                if (HoldsInResult(argument, typeParameter, result, maybe)) return true;
            }

            return false;
        }

        private static bool Mentions(ITypeSymbol type, ITypeParameterSymbol typeParameter)
        {
            if (SymbolEqualityComparer.Default.Equals(type, typeParameter)) return true;
            if (type is IArrayTypeSymbol array) return Mentions(array.ElementType, typeParameter);
            if (!(type is INamedTypeSymbol named)) return false;
            foreach (var argument in named.TypeArguments)
            {
                if (Mentions(argument, typeParameter)) return true;
            }

            return false;
        }

        /// <summary>The types an async lambda can return that NOPE knows: the task types of .NET, UniTask and Unity.</summary>
        private static bool IsTaskType(ITypeSymbol type)
        {
            switch (type.MetadataName)
            {
                case "Task":
                case "Task`1":
                case "ValueTask":
                case "ValueTask`1":
                    return NopeRuntime.IsInNamespace(type, "System", "Threading", "Tasks");
                case "UniTask":
                case "UniTask`1":
                case "UniTaskVoid":
                    return NopeRuntime.IsInNamespace(type, "Cysharp", "Threading", "Tasks");
                case "Awaitable":
                case "Awaitable`1":
                    return NopeRuntime.IsInNamespace(type, "UnityEngine");
                default:
                    return false;
            }
        }

        private static string Display(ITypeSymbol type)
        {
            return type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        }

        /// <summary>The squiggle goes under the <c>async</c> keyword: that is the word to remove or the overload to change.</summary>
        private static Location AsyncKeyword(SyntaxNode lambda)
        {
            foreach (var token in lambda.ChildTokens())
            {
                if (token.IsKind(SyntaxKind.AsyncKeyword)) return token.GetLocation();
            }

            return lambda.GetLocation();
        }
    }
}
