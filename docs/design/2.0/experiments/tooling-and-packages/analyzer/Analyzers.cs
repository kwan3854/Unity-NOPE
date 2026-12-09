// Probe analyzers. Every ID carries the build's tag (see Probe.Analyzers.csproj), e.g. tag "C" gives PCW1, PCW2, PCE1, PCM1..PCM5.
//   P<tag>W1  warning  a call to a method marked [MustUseResult] whose value is discarded      ("result must be used")
//   P<tag>W2  warning  `?.` whose receiver is a UnityEngine.Object                            ("no ?. on a Unity object")
//   P<tag>E1  error    an identifier named ProbeErrorTrigger_<tag>                             (error severity test)
//   P<tag>M1..M5 warning  a class named SeverityMarker1..5                                     (one per severity mechanism)
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ProbeAnalyzers
{
    internal static class Ids
    {
        public static string Make(string suffix) => "P" + Tag.Value + suffix;
    }

    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class MustUseResultAnalyzer : DiagnosticAnalyzer
    {
        static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            Ids.Make("W1"), "Result must be used",
            "[" + Tag.Value + "] the result of '{0}' is discarded", "Probe", DiagnosticSeverity.Warning, isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterOperationAction(ctx =>
            {
                var statement = (IExpressionStatementOperation)ctx.Operation;
                if (!(statement.Operation is IInvocationOperation invocation)) return;
                var method = invocation.TargetMethod;
                if (method.ReturnsVoid) return;
                foreach (var attribute in method.GetAttributes())
                {
                    if (attribute.AttributeClass?.Name == "MustUseResultAttribute")
                    {
                        ctx.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation(), method.Name));
                        return;
                    }
                }
            }, OperationKind.ExpressionStatement);
        }
    }

    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class UnityObjectNullPropagationAnalyzer : DiagnosticAnalyzer
    {
        static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            Ids.Make("W2"), "Do not use ?. on a UnityEngine.Object",
            "[" + Tag.Value + "] '?.' on '{0}' bypasses UnityEngine.Object's == null check", "Probe", DiagnosticSeverity.Warning, isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterOperationAction(ctx =>
            {
                var access = (IConditionalAccessOperation)ctx.Operation;
                for (var type = access.Operation.Type; type != null; type = type.BaseType)
                {
                    if (type.Name == "Object" && type.ContainingNamespace?.ToDisplayString() == "UnityEngine")
                    {
                        ctx.ReportDiagnostic(Diagnostic.Create(Rule, access.Syntax.GetLocation(), access.Operation.Type.ToDisplayString()));
                        return;
                    }
                }
            }, OperationKind.ConditionalAccess);
        }
    }

    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class ErrorTriggerAnalyzer : DiagnosticAnalyzer
    {
        static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            Ids.Make("E1"), "Probe error",
            "[" + Tag.Value + "] error-severity probe diagnostic", "Probe", DiagnosticSeverity.Error, isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            string trigger = "ProbeErrorTrigger_" + Tag.Value;
            context.RegisterSyntaxNodeAction(ctx =>
            {
                var name = (IdentifierNameSyntax)ctx.Node;
                if (name.Identifier.ValueText == trigger)
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, name.GetLocation()));
            }, SyntaxKind.IdentifierName);
        }
    }

    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class SeverityMarkerAnalyzer : DiagnosticAnalyzer
    {
        static readonly DiagnosticDescriptor[] Rules = Create();

        static DiagnosticDescriptor[] Create()
        {
            var rules = new DiagnosticDescriptor[5];
            for (int i = 0; i < rules.Length; i++)
                rules[i] = new DiagnosticDescriptor(Ids.Make("M" + (i + 1)), "Severity marker " + (i + 1),
                    "[" + Tag.Value + "] severity marker " + (i + 1) + " in '{0}'", "Probe", DiagnosticSeverity.Warning, isEnabledByDefault: true);
            return rules;
        }

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rules);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(ctx =>
            {
                var type = (INamedTypeSymbol)ctx.Symbol;
                for (int i = 0; i < Rules.Length; i++)
                    if (type.Name == "SeverityMarker" + (i + 1))
                        ctx.ReportDiagnostic(Diagnostic.Create(Rules[i], type.Locations[0], ctx.Compilation.AssemblyName));
            }, SymbolKind.NamedType);
        }
    }
}
