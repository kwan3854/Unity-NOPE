using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace NOPE.Analyzers.CodeFixes
{
    /// <summary>
    /// The fix of NOPE005: <c>Maybe&lt;T&gt;.From(x)</c> becomes <c>Maybe&lt;T&gt;.FromAlive(x)</c>, and a value that is
    /// converted to a <c>Maybe&lt;T&gt;</c> becomes the argument of a <c>FromAlive</c> that is written out:
    /// <c>Maybe&lt;Texture2D&gt; icon = texture;</c> becomes <c>Maybe&lt;Texture2D&gt; icon = Maybe&lt;Texture2D&gt;.FromAlive(texture);</c>.
    /// A cast, <c>(Maybe&lt;Texture2D&gt;)texture</c>, is replaced as a whole.
    ///
    /// The type is written as the code around it can name it (with the usings and aliases of the file). The fix
    /// changes what the code does with a destroyed object, which is its purpose: the Maybe is then None.
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MaybeOfUnityObjectCodeFix)), Shared]
    public sealed class MaybeOfUnityObjectCodeFix : NopeCodeFix
    {
        internal const string Key = "NOPE005.FromAlive";
        private const string Title = "Use 'FromAlive'";

        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("NOPE005");

        public override FixAllProvider GetFixAllProvider() => EachInTurn.Instance;

        internal override string FixAllTitle => Title;

        internal override IReadOnlyList<Offer> Offers(Code code, TextSpan span, ImmutableDictionary<string, string> properties, CancellationToken cancellation)
        {
            var node = code.Root.FindNode(span, getInnermostNodeForTie: true);
            var rewritten = Converted(code, node, cancellation) ?? Renamed(code, node, cancellation);
            return rewritten == null ? Nothing : Offered(Title, Key, Checked(code, node, rewritten, cancellation));
        }

        /// <summary>The root with the converted value passed to FromAlive, or null when <paramref name="node"/> is not a value that is converted to a Maybe.</summary>
        private static SyntaxNode Converted(Code code, SyntaxNode node, CancellationToken cancellation)
        {
            if (!(node is ExpressionSyntax value)) return null;
            var conversion = Conversion(code.Model.GetOperation(value, cancellation));
            if (conversion == null) return null;

            // The analyzer reports the value; a cast around it is the conversion itself, and goes with it.
            var replaced = conversion.Syntax is CastExpressionSyntax cast ? cast : value;
            var maybe = conversion.OperatorMethod.ContainingType.ToMinimalDisplayString(code.Model, replaced.SpanStart);
            var call = SyntaxFactory.InvocationExpression(
                    SyntaxFactory.ParseExpression(maybe + ".FromAlive"),
                    SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(value.WithoutTrivia()))))
                .WithTriviaFrom(replaced);
            return code.Root.ReplaceNode(replaced, call);
        }

        /// <summary>
        /// The conversion operator that <paramref name="value"/> goes through, past the conversions the compiler adds
        /// (to a base type, to an interface), as the analyzer skips them on its way down. The analyzer reported the
        /// value, so the operator is the one of Maybe.
        /// </summary>
        private static IConversionOperation Conversion(IOperation value)
        {
            for (var current = value?.Parent as IConversionOperation; current != null; current = current.Parent as IConversionOperation)
            {
                if (current.OperatorMethod != null) return current;
                if (!current.IsImplicit) return null;
            }

            return null;
        }

        /// <summary>The root with <c>From</c> renamed, or null when <paramref name="node"/> is not a call to NOPE's <c>Maybe&lt;T&gt;.From</c>.</summary>
        private static SyntaxNode Renamed(Code code, SyntaxNode node, CancellationToken cancellation)
        {
            var name = node is InvocationExpressionSyntax direct ? direct.Expression as IdentifierNameSyntax : node as IdentifierNameSyntax;
            if (name == null || name.Identifier.ValueText != "From") return null;
            if (!(node is InvocationExpressionSyntax call)) call = name.Parent?.Parent as InvocationExpressionSyntax;
            if (call == null || !(code.Model.GetOperation(call, cancellation) is IInvocationOperation invocation)) return null;
            var result = NopeRuntime.FindResult(code.Model.Compilation);
            if (result == null || !SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType.OriginalDefinition, NopeRuntime.FindMaybe(result))) return null;

            if (node is InvocationExpressionSyntax && Shadowed(code.Model, name.SpanStart, invocation.TargetMethod.ContainingType))
            {
                var type = invocation.TargetMethod.ContainingType.ToMinimalDisplayString(code.Model, name.SpanStart);
                return code.Root.ReplaceNode(name, SyntaxFactory.ParseExpression(type + ".FromAlive").WithTriviaFrom(name));
            }

            var alive = SyntaxFactory.Identifier(name.Identifier.LeadingTrivia, "FromAlive", name.Identifier.TrailingTrivia);
            return code.Root.ReplaceNode(name, name.WithIdentifier(alive));
        }

        private static bool Shadowed(SemanticModel model, int position, INamedTypeSymbol maybe)
        {
            return model.LookupSymbols(position, name: "FromAlive")
                .Any(symbol => !SymbolEqualityComparer.Default.Equals(symbol.ContainingType, maybe));
        }
    }
}
