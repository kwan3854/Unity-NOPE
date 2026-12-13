using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace NOPE.Analyzers
{
    /// <summary>
    /// NOPE007: <c>default(Result&lt;T, E&gt;)</c> or <c>new Result&lt;T, E&gt;()</c> (finding U-2 of the
    /// audit on #84). The value is a failure whose error is <c>default(E)</c>, <c>null</c> for a reference
    /// type, and no code chose it: <c>Match(onFailure: e =&gt; e.Message)</c> then throws far from where the
    /// value was made. The rule is off until a project asks for it (<see cref="Rules"/>).
    ///
    /// Reported: the expression <c>default(Result&lt;T, E&gt;)</c>, and <c>new Result&lt;T, E&gt;()</c> or a
    /// target-typed <c>new()</c> of a Result, with or without an empty initializer.
    ///
    /// Not reported: the <c>default</c> literal (<c>Result&lt;T, E&gt; r = default;</c> before the branches
    /// that assign it is a common way to declare a local, and <c>default</c> is the only default value an
    /// optional parameter of a struct type can have besides these two); a <c>Result&lt;T, E&gt;?</c>
    /// (<c>default</c> is <c>null</c> there); a field that is never assigned. Test classes are not analyzed
    /// (<see cref="TestCode"/>), whatever the assembly references: a test makes a default Result on purpose,
    /// to pin down what it does (NOPE's own DisplayTests and CombineSyncTests).
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class DefaultResultAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rules.DefaultResult);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var result = NopeRuntime.FindResult(start.Compilation);
                if (result == null) return;
                var tests = new TestCode();
                start.RegisterOperationAction(operation => Analyze(operation, result, tests), OperationKind.DefaultValue, OperationKind.ObjectCreation);
            });
        }

        private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol resultDefinition, TestCode tests)
        {
            var operation = context.Operation;
            if (!(operation.Type is INamedTypeSymbol type) || !SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, resultDefinition)) return;
            if (operation is IDefaultValueOperation && !(operation.Syntax is DefaultExpressionSyntax)) return;
            if (operation is IObjectCreationOperation creation && !creation.Arguments.IsEmpty) return;
            if (tests.Contains(context.ContainingSymbol)) return;

            context.ReportDiagnostic(Diagnostic.Create(Rules.DefaultResult, operation.Syntax.GetLocation(), operation.Syntax.ToString(), DefaultError(type.TypeArguments[1])));
        }

        /// <summary>What the error of a default Result is, as the message says it: null, or default(E) for a value type.</summary>
        private static string DefaultError(ITypeSymbol error)
        {
            if (error.IsReferenceType || error.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T) return "null";
            return "default(" + error.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + ")";
        }
    }
}
