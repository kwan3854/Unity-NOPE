using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace NOPE.Analyzers
{
    /// <summary>
    /// NOPE008: a Result is created with a constant <c>null</c> as its error or its value (from the audit on
    /// #84). The runtime leaves the argument check out on purpose, because every call would pay for it; this
    /// rule is the cheap stand-in where the null is written in the code. The rule is off until a project
    /// asks for it (<see cref="Rules"/>).
    ///
    /// Reported: <c>Result&lt;T, E&gt;.Failure(x)</c> and <c>Result&lt;T, E&gt;.Success(x)</c>, and the
    /// implicit conversion of x to a Result (<c>return null;</c> in a method that returns
    /// <c>Result&lt;int, string&gt;</c>), when x is a constant <c>null</c>: <c>null</c>, <c>default</c> of a
    /// reference type, <c>(string)null</c>.
    ///
    /// Not reported: a type argument that says <c>null</c> is meant: a nullable value type (<c>int?</c>) or
    /// a reference type annotated as nullable (<c>string?</c> in a nullable context); a null that is not a
    /// constant (a variable, a call); <c>SuccessIf</c>, <c>FailureIf</c> and the other factories. Test
    /// classes are not analyzed (<see cref="TestCode"/>), whatever the assembly references: a test passes null
    /// on purpose, to pin down what a Result does with it (NOPE's own ContractProbeTests).
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class NullArgumentAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rules.NullArgument);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var result = NopeRuntime.FindResult(start.Compilation);
                if (result == null) return;
                var tests = new TestCode();
                start.RegisterOperationAction(operation => AnalyzeCall(operation, result, tests), OperationKind.Invocation);
                start.RegisterOperationAction(operation => AnalyzeConversion(operation, result, tests), OperationKind.Conversion);
            });
        }

        private static void AnalyzeCall(OperationAnalysisContext context, INamedTypeSymbol resultDefinition, TestCode tests)
        {
            var call = (IInvocationOperation)context.Operation;
            var method = call.TargetMethod;
            if (method.Name != "Success" && method.Name != "Failure") return;
            if (!IsResult(method.ContainingType, resultDefinition) || call.Arguments.Length != 1) return;
            Report(context, call.Arguments[0].Value, method.ContainingType, method.Name == "Failure", method.Name + " call", tests);
        }

        private static void AnalyzeConversion(OperationAnalysisContext context, INamedTypeSymbol resultDefinition, TestCode tests)
        {
            var conversion = (IConversionOperation)context.Operation;
            var conversionOperator = conversion.OperatorMethod;
            if (conversionOperator == null || !IsResult(conversionOperator.ContainingType, resultDefinition)) return;

            // The operator from E makes a failure, the one from T a success: E is the second type parameter.
            var isError = conversionOperator.OriginalDefinition.Parameters[0].Type is ITypeParameterSymbol parameter && parameter.Ordinal == 1;
            var target = conversionOperator.ContainingType;
            Report(context, conversion.Operand, target, isError, "conversion to " + target.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat), tests);
        }

        private static void Report(OperationAnalysisContext context, IOperation argument, INamedTypeSymbol result, bool isError, string what, TestCode tests)
        {
            if (!argument.ConstantValue.HasValue || argument.ConstantValue.Value != null) return;
            if (NullIsMeant(result.TypeArguments[isError ? 1 : 0])) return;
            if (tests.Contains(context.ContainingSymbol)) return;

            var consequence = isError
                ? "code that reads Error gets null. Pass an error that says what failed."
                : "code that reads Value gets null. Use a Maybe for a value that can be missing, or pass a value.";
            context.ReportDiagnostic(Diagnostic.Create(Rules.NullArgument, argument.Syntax.GetLocation(), isError ? "error" : "value", what, consequence));
        }

        private static bool IsResult(INamedTypeSymbol type, INamedTypeSymbol resultDefinition)
        {
            return SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, resultDefinition);
        }

        /// <summary>A type argument that is declared to hold null: int? or, in a nullable context, string?.</summary>
        private static bool NullIsMeant(ITypeSymbol type)
        {
            return type.NullableAnnotation == NullableAnnotation.Annotated || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        }
    }
}
