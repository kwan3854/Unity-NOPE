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
    /// The fix of NOPE004: the call becomes the overload with a state, and its lambdas take what they captured as
    /// their last parameter. <c>Map(x =&gt; x + bonus)</c> becomes <c>Map(bonus, static (x, bonus) =&gt; x + bonus)</c>.
    ///
    /// <list type="bullet">
    /// <item>One captured variable is the state, and the parameter has its name: the body stays as it is, and the
    /// name now means the parameter (C# 8 lets a lambda's parameter hide a local).</item>
    /// <item><c>this</c> is the state when only the instance is captured. The parameter is <c>self</c>, and each use
    /// of the instance, written or implied, names it: <c>Count()</c> becomes <c>self.Count()</c>.</item>
    /// <item>Several captures are a tuple, <c>(bonus, scale)</c> or <c>(self: this, bonus)</c>. The parameter is
    /// <c>state</c>, and each use becomes <c>state.bonus</c>.</item>
    /// <item>Every lambda of the call that the overload passes the state to gets the parameter, and all of them share
    /// one state: <c>Match(x =&gt; x + bonus, e =&gt; 0)</c> becomes <c>Match(bonus, static (x, bonus) =&gt; x + bonus, static (e, bonus) =&gt; 0)</c>.</item>
    /// <item>The lambdas become <c>static</c> from C# 9 on, so the compiler refuses a capture that comes back later.</item>
    /// <item>A call inside the lambda that is given what the lambda captures takes it as its own state first, so no
    /// closure stays inside the rewritten lambda.</item>
    /// </list>
    ///
    /// What a lambda captures and where the overload takes the state come from the analyzer
    /// (<see cref="CapturingLambdaAnalyzer.Captures"/>, <see cref="StateOverloads"/>), so the fix rewrites what the
    /// rule reported. No fix is offered when a state would not do what the captures do or the rewrite is not this
    /// simple: another callback of the call captures something a state cannot replace (a variable that is written, a
    /// mutable struct) or is not a lambda; the call names an argument, leaves one out or passes several
    /// for one parameter; an anonymous method has no parameter list; a captured name cannot be a tuple element
    /// (<c>Item1</c>, <c>Rest</c>); the code is older than C# 8; or the rewritten code does not compile (a call that
    /// names its type arguments, a captured value whose type has no name).
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CapturingLambdaCodeFix)), Shared]
    public sealed class CapturingLambdaCodeFix : NopeCodeFix
    {
        internal const string Key = "NOPE004.State";
        private const string This = "this";

        /// <summary>The names C# does not infer for a tuple element, besides Item1, Item2 and so on.</summary>
        private static readonly string[] NotElementNames = { "CompareTo", "Deconstruct", "Equals", "GetHashCode", "Rest", "ToString" };

        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("NOPE004");

        public override FixAllProvider GetFixAllProvider() => EachInTurn.Instance;

        internal override string FixAllTitle => "Pass what the lambdas capture as a state";

        internal override IReadOnlyList<Offer> Offers(Code code, TextSpan span, ImmutableDictionary<string, string> properties, CancellationToken cancellation)
        {
            var reported = code.Root.FindNode(span, getInnermostNodeForTie: true).FirstAncestorOrSelf<AnonymousFunctionExpressionSyntax>();
            if (!(reported?.Parent?.Parent?.Parent is InvocationExpressionSyntax call)) return Nothing;
            var language = ((CSharpParseOptions)code.Root.SyntaxTree.Options).LanguageVersion;
            if (language < LanguageVersion.CSharp8) return Nothing;
            var @static = language >= LanguageVersion.CSharp9;
            var rewrite = Rewrite.Of(code.Model, call, @static, cancellation);
            if (rewrite == null) return Nothing;

            // The calls inside the lambdas that are given what this call captures come first, the innermost first:
            // each takes it as its state, and this call then passes it on. The other way round, the lambda inside
            // would capture the new parameter of the lambda around it, and its closure would stay. A mark on each
            // call finds it again in the code that the fixes before it left.
            var calls = rewrite.Inside().Concat(new[] { call }).ToList();
            var marks = calls.ToDictionary(marked => (SyntaxNode)marked, marked => new SyntaxAnnotation());
            code = code.With(code.Root.ReplaceNodes(marks.Keys, (original, rewritten) => rewritten.WithAdditionalAnnotations(marks[original])), cancellation);
            var offers = Nothing;
            foreach (var marked in calls)
            {
                foreach (var current in code.Root.GetAnnotatedNodes(marks[marked]))
                {
                    // The last one is this call: its fix is the offer, with the calls inside it already rewritten.
                    offers = Offered(code, (InvocationExpressionSyntax)current, @static, cancellation);
                    foreach (var offer in offers) code = offer.Changed;
                }
            }

            return offers;
        }

        /// <summary>The fix of one call, or nothing when it takes no state or the code does not compile with it.</summary>
        private static IReadOnlyList<Offer> Offered(Code code, InvocationExpressionSyntax call, bool @static, CancellationToken cancellation)
        {
            var rewrite = Rewrite.Of(code.Model, call, @static, cancellation);
            return rewrite == null ? Nothing : Offered("Pass '" + rewrite.State + "' as the state", Key, Checked(code, call, rewrite.Applied(), cancellation));
        }

        /// <summary>One call and what becomes of it.</summary>
        private sealed class Rewrite
        {
            private readonly InvocationExpressionSyntax _call;
            private readonly int _position;
            private readonly bool _static;
            private readonly List<AnonymousFunctionExpressionSyntax> _lambdas = new List<AnonymousFunctionExpressionSyntax>();
            private readonly List<IOperation> _uses = new List<IOperation>();
            private readonly HashSet<SyntaxNode> _instance = new HashSet<SyntaxNode>();
            private readonly List<Capture> _captures = new List<Capture>();
            private readonly HashSet<ISymbol> _seen = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            private string _parameter;
            private string _self;
            private string _stateType;

            private Rewrite(InvocationExpressionSyntax call, int position, bool @static)
            {
                _call = call;
                _position = position;
                _static = @static;
            }

            /// <summary>The state as the call passes it: <c>bonus</c>, <c>this</c>, <c>(bonus, scale)</c>.</summary>
            public string State { get; private set; }

            public static Rewrite Of(SemanticModel model, InvocationExpressionSyntax call, bool @static, CancellationToken cancellation)
            {
                var result = NopeRuntime.FindResult(model.Compilation);
                if (result == null || !(model.GetOperation(call, cancellation) is IInvocationOperation invocation)) return null;
                var overloads = new StateOverloads(result.ContainingAssembly);
                var method = invocation.TargetMethod;
                if (!overloads.IsNope(method)) return null;
                var stated = overloads.Stated(method.OriginalDefinition);
                if (stated == null) return null;

                // Written as an extension method, the call has no argument for the receiver. Any other difference
                // (an optional parameter that is left out, several arguments for a params parameter) and the place
                // of the state among the written arguments is not known.
                var written = call.ArgumentList.Arguments;
                var receiver = ((IMethodSymbol)model.GetSymbolInfo(call, cancellation).Symbol).ReducedFrom != null ? 1 : 0;
                if (written.Count != method.Parameters.Length - receiver || written.Any(argument => argument.NameColon != null)) return null;

                var rewrite = new Rewrite(call, overloads.StateIndex(method.OriginalDefinition) - receiver, @static);
                foreach (var argument in invocation.Arguments)
                {
                    if (!stated[argument.Parameter.Ordinal]) continue;
                    var lambda = (argument.Value as IDelegateCreationOperation)?.Target as IAnonymousFunctionOperation;
                    if (!(lambda?.Syntax is AnonymousFunctionExpressionSyntax syntax) || !(syntax.Parent is ArgumentSyntax)) return null;
                    if (syntax is AnonymousMethodExpressionSyntax anonymous && anonymous.ParameterList == null) return null;
                    var captures = CapturingLambdaAnalyzer.Captures.Of(lambda, invocation);
                    if (captures.Unsure) return null;
                    rewrite._lambdas.Add(syntax);
                    rewrite._uses.AddRange(captures.Uses);
                }

                return rewrite.Named(model) ? rewrite : null;
            }

            /// <summary>
            /// The calls in the lambdas of this call that are given something this call captures, the innermost first.
            /// Not every one of them takes a state; the ones that do are rewritten before this call.
            /// </summary>
            public IEnumerable<InvocationExpressionSyntax> Inside()
            {
                return _call.ArgumentList.DescendantNodes().OfType<InvocationExpressionSyntax>()
                    .Where(inside => _uses.Any(use => inside.ArgumentList.Span.Contains(use.Syntax.Span)))
                    .Reverse();
            }

            /// <summary>Chooses the state and the names; false when the captured names cannot be the elements of a tuple.</summary>
            private bool Named(SemanticModel model)
            {
                foreach (var use in _uses)
                {
                    switch (use)
                    {
                        case ILocalReferenceOperation local:
                            Add(local.Local, local.Local.Name, use.Syntax.GetFirstToken().Text, use.Type);
                            break;
                        case IParameterReferenceOperation parameter:
                            Add(parameter.Parameter, parameter.Parameter.Name, use.Syntax.GetFirstToken().Text, use.Type);
                            break;
                        default:
                            // The instance: written, or implied by a member that is named without it (Count for this.Count).
                            Add(use.Type, null, This, use.Type);
                            _instance.Add(use.Syntax);
                            break;
                    }
                }

                // Nothing captured (a call that is only given a captured value) is the state (), which no compiler takes.
                var taken = new HashSet<string>(_lambdas.SelectMany(lambda => lambda.DescendantTokens()).Where(token => token.IsKind(SyntaxKind.IdentifierToken)).Select(token => token.ValueText));
                if (_captures.Count == 1)
                {
                    var only = _captures[0];
                    _parameter = only.IsThis ? Free("self", taken) : only.Written;
                    State = only.Written;
                    _stateType = Type(only.Type, model);
                    return true;
                }

                if (_captures.Any(capture => !capture.IsThis && !IsElementName(capture.Name))) return false;
                _parameter = Free("state", taken);
                _self = Free("self", _captures.Select(capture => capture.Name).ToList());
                State = "(" + string.Join(", ", _captures.Select(capture => capture.IsThis ? _self + ": " + This : capture.Written)) + ")";
                _stateType = "(" + string.Join(", ", _captures.Select(capture => Type(capture.Type, model) + " " + (capture.IsThis ? _self : capture.Written))) + ")";
                return true;
            }

            private void Add(ISymbol symbol, string name, string written, ITypeSymbol type)
            {
                if (_seen.Add(symbol)) _captures.Add(new Capture(name, written, type));
            }

            /// <summary>The type of a captured variable as the code at the call can write it, for a lambda that declares the types of its parameters.</summary>
            private string Type(ITypeSymbol type, SemanticModel model) => type.ToMinimalDisplayString(model, _call.SpanStart);

            private sealed class Capture
            {
                public Capture(string name, string written, ITypeSymbol type)
                {
                    Name = name;
                    Written = written;
                    Type = type;
                }

                public bool IsThis => Name == null;

                public string Name { get; }

                public string Written { get; }

                public ITypeSymbol Type { get; }
            }

            private static bool IsElementName(string name)
            {
                if (NotElementNames.Contains(name)) return false;
                return !(name.StartsWith("Item", System.StringComparison.Ordinal) && name.Length > 4 && name.Skip(4).All(char.IsDigit));
            }

            /// <summary>The file with the call rewritten.</summary>
            public SyntaxNode Applied()
            {
                var replaced = new List<SyntaxNode>(_lambdas) { _call.ArgumentList };
                if (!(_captures.Count == 1 && !_captures[0].IsThis)) replaced.AddRange(_uses.Select(use => use.Syntax));
                return _call.SyntaxTree.GetRoot().ReplaceNodes(replaced, (original, rewritten) =>
                {
                    switch (rewritten)
                    {
                        case ArgumentListSyntax arguments:
                            return WithState(arguments);
                        case AnonymousFunctionExpressionSyntax lambda:
                            return WithParameter(lambda);
                        case ThisExpressionSyntax instance:
                            return Instance().WithTriviaFrom(instance);
                        default:
                            return Use((SimpleNameSyntax)rewritten, original);
                    }
                });
            }

            /// <summary>The instance inside a lambda: the parameter, or its element of the tuple.</summary>
            private ExpressionSyntax Instance()
            {
                return _self == null ? (ExpressionSyntax)SyntaxFactory.IdentifierName(_parameter) : Member(SyntaxFactory.IdentifierName(_parameter), SyntaxFactory.IdentifierName(_self));
            }

            private ExpressionSyntax Use(SimpleNameSyntax name, SyntaxNode original)
            {
                var owner = _instance.Contains(original) ? Instance() : SyntaxFactory.IdentifierName(_parameter);
                return Member(owner, name.WithoutTrivia()).WithTriviaFrom(name);
            }

            private static ExpressionSyntax Member(ExpressionSyntax owner, SimpleNameSyntax name)
            {
                return SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, owner, name);
            }

            /// <summary>The argument list with the state where the overload takes it: on a line of its own when the argument after it is.</summary>
            private ArgumentListSyntax WithState(ArgumentListSyntax list)
            {
                var state = SyntaxFactory.Argument(SyntaxFactory.ParseExpression(State));
                var comma = SyntaxFactory.Token(SyntaxKind.CommaToken);
                var parts = list.Arguments.GetWithSeparators().ToList();
                if (_position >= list.Arguments.Count)
                {
                    // An overload that takes the state after everything else. NOPE has none; the place is the overload's to say.
                    parts.Add(comma.WithTrailingTrivia(SyntaxFactory.Space));
                    parts.Add(state);
                    return list.WithArguments(SyntaxFactory.SeparatedList<ArgumentSyntax>(parts));
                }

                var next = list.Arguments[_position];
                var before = next.GetFirstToken().GetPreviousToken();
                var lineEnd = before.TrailingTrivia.LastOrDefault();
                if (lineEnd.IsKind(SyntaxKind.EndOfLineTrivia))
                {
                    var indentation = next.GetLeadingTrivia().LastOrDefault();
                    if (indentation.IsKind(SyntaxKind.WhitespaceTrivia)) state = state.WithLeadingTrivia(indentation);
                    comma = comma.WithTrailingTrivia(lineEnd);
                    parts.InsertRange(_position * 2, new SyntaxNodeOrToken[] { state, comma });

                    // The lines above the next argument (a comment) stay with it, below the state.
                    return list.WithArguments(SyntaxFactory.SeparatedList<ArgumentSyntax>(parts));
                }

                parts.InsertRange(_position * 2, new SyntaxNodeOrToken[] { state, comma.WithTrailingTrivia(SyntaxFactory.Space) });
                return list.WithArguments(SyntaxFactory.SeparatedList<ArgumentSyntax>(parts));
            }

            /// <summary>The lambda with the state as its last parameter, and static when the language has it.</summary>
            private AnonymousFunctionExpressionSyntax WithParameter(AnonymousFunctionExpressionSyntax lambda)
            {
                var leading = lambda.GetLeadingTrivia();
                lambda = lambda.WithoutLeadingTrivia();
                switch (lambda)
                {
                    case SimpleLambdaExpressionSyntax simple:
                        var parameters = SyntaxFactory.ParameterList(SyntaxFactory.SingletonSeparatedList(simple.Parameter.WithoutTrivia()))
                            .WithCloseParenToken(SyntaxFactory.Token(SyntaxKind.CloseParenToken).WithTrailingTrivia(simple.Parameter.GetTrailingTrivia()));
                        lambda = simple.CopyAnnotationsTo(SyntaxFactory.ParenthesizedLambdaExpression(Added(parameters, false), simple.Body)
                            .WithModifiers(simple.Modifiers)
                            .WithArrowToken(simple.ArrowToken));
                        break;
                    case ParenthesizedLambdaExpressionSyntax parenthesized:
                        lambda = parenthesized.WithParameterList(Added(parenthesized.ParameterList, parenthesized.ParameterList.Parameters.Any(parameter => parameter.Type != null)));
                        break;
                    case AnonymousMethodExpressionSyntax anonymous:
                        lambda = anonymous.WithParameterList(Added(anonymous.ParameterList, true));
                        break;
                }

                if (_static && !lambda.Modifiers.Any(SyntaxKind.StaticKeyword))
                {
                    lambda = lambda.WithModifiers(lambda.Modifiers.Insert(0, SyntaxFactory.Token(SyntaxKind.StaticKeyword).WithTrailingTrivia(SyntaxFactory.Space)));
                }

                return lambda.WithLeadingTrivia(leading);
            }

            /// <summary>The parameter list with the state at its end; with its type when the other parameters have theirs.</summary>
            private ParameterListSyntax Added(ParameterListSyntax list, bool typed)
            {
                // Parsed, not made from the text: @class is the name class.
                var parameter = SyntaxFactory.Parameter(SyntaxFactory.ParseToken(_parameter));
                if (typed) parameter = parameter.WithType(SyntaxFactory.ParseTypeName(_stateType).WithTrailingTrivia(SyntaxFactory.Space));
                var parts = list.Parameters.GetWithSeparators().ToList();
                if (parts.Count != 0) parts.Add(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space));
                parts.Add(parameter);
                return list.WithParameters(SyntaxFactory.SeparatedList<ParameterSyntax>(parts));
            }
        }
    }
}
