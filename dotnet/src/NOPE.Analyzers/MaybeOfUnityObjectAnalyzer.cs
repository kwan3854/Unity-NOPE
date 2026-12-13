using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace NOPE.Analyzers
{
    /// <summary>
    /// NOPE005: <c>Maybe&lt;T&gt;.From</c>, or the implicit conversion to <c>Maybe&lt;T&gt;</c>, of a value whose type is a
    /// <c>UnityEngine.Object</c>. Unity's <c>==</c> says that a destroyed object is null, but From compares with null as
    /// C# does, so a destroyed object becomes a Maybe with a value. <c>Maybe&lt;T&gt;.FromAlive</c> (#148) asks Unity.
    ///
    /// Reported: the argument of From, or the operand of the conversion, as written (before the compiler's own
    /// conversions to a base type or an interface), whose type is <c>UnityEngine.Object</c> or derives from it, or is a
    /// type parameter constrained to such a type. The rule looks for <c>UnityEngine.Object</c> in the referenced
    /// assemblies (UnityEngine.CoreModule in Unity) and does nothing in a compilation without it.
    ///
    /// Not reported: a value whose type does not derive from <c>UnityEngine.Object</c> (<c>object</c>, an interface),
    /// although it may hold one; a constant (<c>null</c>, <c>default</c>) and a new object, which cannot be destroyed;
    /// a From or conversion whose Maybe goes straight to NOPE's <c>WhereAlive</c> or <c>TryGetAlive</c>, which ask Unity
    /// themselves. Test code is not analyzed (<see cref="TestCode"/>: a test class, or a test assembly of Unity's Test
    /// Framework; a reference to NUnit alone is not test code): a test makes a Maybe of a destroyed object to show what
    /// From does with it.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class MaybeOfUnityObjectAnalyzer : DiagnosticAnalyzer
    {
        private const string UnityObjectMetadataName = "UnityEngine.Object";
        private const string AliveExtensionsMetadataName = "NOPE.Runtime.UnityKit.MaybeAliveExtensions";

        /// <summary>Type names as written without their namespace: <c>Maybe&lt;Texture2D&gt;</c>.</summary>
        private static readonly SymbolDisplayFormat Short = new SymbolDisplayFormat(
            typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameOnly,
            genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
            miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rules.MaybeOfUnityObject);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var result = NopeRuntime.FindResult(start.Compilation);
                if (result == null || TestCode.IsTestAssembly(start.Compilation)) return;
                var maybe = NopeRuntime.FindMaybe(result);
                var unityObject = start.Compilation.GetTypeByMetadataName(UnityObjectMetadataName);
                if (maybe == null || unityObject == null || SymbolEqualityComparer.Default.Equals(unityObject.ContainingAssembly, start.Compilation.Assembly)) return;
                var types = new Types(maybe, unityObject, maybe.ContainingAssembly.GetTypeByMetadataName(AliveExtensionsMetadataName), new TestCode());
                start.RegisterOperationAction(operation => AnalyzeFrom(operation, types), OperationKind.Invocation);
                start.RegisterOperationAction(operation => AnalyzeConversion(operation, types), OperationKind.Conversion);
            });
        }

        private static void AnalyzeFrom(OperationAnalysisContext context, Types types)
        {
            var invocation = (IInvocationOperation)context.Operation;
            var method = invocation.TargetMethod;
            if (method.Name != "From" || !method.IsStatic || invocation.Arguments.Length != 1 || !types.IsMaybe(method.ContainingType)) return;
            var value = Written(invocation.Arguments[0].Value);
            if (!types.MayBeDestroyed(value) || types.ChecksAlive(invocation) || types.Tests.Contains(context.ContainingSymbol)) return;
            var location = invocation.Syntax is InvocationExpressionSyntax call && call.Expression is MemberAccessExpressionSyntax member ? member.Name.GetLocation() : invocation.Syntax.GetLocation();
            var maybe = method.ContainingType.ToDisplayString(Short);
            context.ReportDiagnostic(Diagnostic.Create(Rules.MaybeOfUnityObject, location, "'" + maybe + ".From'", value.Type.ToDisplayString(Short), maybe));
        }

        private static void AnalyzeConversion(OperationAnalysisContext context, Types types)
        {
            var conversion = (IConversionOperation)context.Operation;
            var method = conversion.OperatorMethod;
            if (method == null || method.MethodKind != MethodKind.Conversion || !types.IsMaybe(method.ContainingType)) return;
            var value = Written(conversion.Operand);
            if (!types.MayBeDestroyed(value) || types.ChecksAlive(conversion) || types.Tests.Contains(context.ContainingSymbol)) return;
            var maybe = method.ContainingType.ToDisplayString(Short);
            context.ReportDiagnostic(Diagnostic.Create(Rules.MaybeOfUnityObject, value.Syntax.GetLocation(), "The conversion to '" + maybe + "'", value.Type.ToDisplayString(Short), maybe));
        }

        /// <summary>The value as written: without the conversions the compiler adds, to a base type, an interface or object.</summary>
        private static IOperation Written(IOperation value)
        {
            while (value is IConversionOperation conversion && conversion.IsImplicit && conversion.OperatorMethod == null) value = conversion.Operand;
            return value;
        }

        private sealed class Types
        {
            private readonly INamedTypeSymbol _maybe;
            private readonly INamedTypeSymbol _unityObject;
            private readonly INamedTypeSymbol _aliveExtensions;

            public Types(INamedTypeSymbol maybe, INamedTypeSymbol unityObject, INamedTypeSymbol aliveExtensions, TestCode tests)
            {
                _maybe = maybe;
                _unityObject = unityObject;
                _aliveExtensions = aliveExtensions;
                Tests = tests;
            }

            /// <summary>The test classes of the compilation, which the rule leaves alone.</summary>
            public TestCode Tests { get; }

            public bool IsMaybe(INamedTypeSymbol type) => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _maybe);

            /// <summary>
            /// True for a value of a UnityEngine.Object type that may be a destroyed object: not a constant (null,
            /// default) and not an object the expression has just created.
            /// </summary>
            public bool MayBeDestroyed(IOperation value)
            {
                if (value.ConstantValue.HasValue || value is IObjectCreationOperation) return false;
                return IsUnityObject(value.Type);
            }

            /// <summary>
            /// True when the Maybe that <paramref name="maybe"/> makes goes straight, as the Maybe it works on, to a method
            /// of NOPE's MaybeAliveExtensions (WhereAlive, TryGetAlive): each of them asks Unity whether the object is
            /// alive. A class of that name elsewhere is not NOPE's.
            /// </summary>
            public bool ChecksAlive(IOperation maybe)
            {
                var argument = maybe.Parent as IArgumentOperation;
                return argument?.Parameter?.Ordinal == 0 && argument.Parent is IInvocationOperation consumer
                    && SymbolEqualityComparer.Default.Equals(consumer.TargetMethod.ContainingType, _aliveExtensions);
            }

            /// <summary>
            /// UnityEngine.Object, a class derived from it, or a type parameter constrained to one; not null, the type
            /// of a value that has none. A constraint that closes a cycle is an error (CS0454) that the compiler leaves
            /// out of ConstraintTypes, so the recursion ends.
            /// </summary>
            private bool IsUnityObject(ITypeSymbol type)
            {
                if (type is ITypeParameterSymbol parameter) return parameter.ConstraintTypes.Any(IsUnityObject);
                for (var current = type as INamedTypeSymbol; current != null; current = current.BaseType)
                {
                    if (SymbolEqualityComparer.Default.Equals(current, _unityObject)) return true;
                }

                return false;
            }
        }
    }
}
