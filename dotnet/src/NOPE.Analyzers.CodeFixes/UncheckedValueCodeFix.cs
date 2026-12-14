using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace NOPE.Analyzers.CodeFixes
{
    /// <summary>
    /// The fixes of NOPE003, for a read that a path reaches without a check. Two are offered:
    ///
    /// <list type="bullet">
    /// <item>A guard around the statement: <c>if (result.IsSuccess) { Log(result.Value); }</c>, with <c>IsFailure</c> for
    /// a read of <c>Error</c> and <c>HasValue</c> for a Maybe.</item>
    /// <item>A read through <c>TryGetValue</c> or <c>TryGetError</c>: <c>if (result.TryGetValue(out var value)) { Log(value); }</c>.
    /// A declaration that is only the read, <c>var item = result.Value;</c>, becomes the <c>out</c> variable itself.</item>
    /// </list>
    ///
    /// The guard holds the statement of the read. When that statement declares a variable, it holds the rest of the
    /// block too, where the variable lives. Either way the code no longer throws on a failure: it skips what the
    /// guard holds. That is a decision about the failure path, so each read is fixed on its own, and there is no Fix All.
    ///
    /// No fix is offered where a guard would do more than that:
    /// <list type="bullet">
    /// <item>a read that every path reaches in the wrong state (the analyzer's other message): no check makes it right;</item>
    /// <item>a read that the statement does not always evaluate (after <c>&amp;&amp;</c>, <c>||</c> or <c>??</c>, in a branch
    /// of <c>?:</c> or of a switch expression, after <c>?.</c>, in a <c>when</c>, in the condition of <c>do</c> or the
    /// last part of <c>for</c>), or one inside a lambda: the guard would skip code that ran before;</item>
    /// <item>a statement that assigns the variable it reads from;</item>
    /// <item>a value that is read at once (<c>Parse(text).Value</c>) unless the call is the first thing the statement
    /// evaluates, and then only through <c>TryGetValue</c>, which calls it once, as before;</item>
    /// <item>code that does not compile afterwards (a method that then returns no value, a variable that is then
    /// not assigned, a name that is taken).</item>
    /// </list>
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UncheckedValueCodeFix)), Shared]
    public sealed class UncheckedValueCodeFix : NopeCodeFix
    {
        internal const string GuardKey = "NOPE003.Guard";
        internal const string TryGetKey = "NOPE003.TryGet";

        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("NOPE003");

        /// <summary>None: what to do on a failure is decided read by read.</summary>
        public override FixAllProvider GetFixAllProvider() => null;

        internal override IReadOnlyList<Offer> Offers(Code code, TextSpan span, ImmutableDictionary<string, string> properties, CancellationToken cancellation)
        {
            if (!properties.ContainsKey(UncheckedValueAnalyzer.UncheckedProperty)) return Nothing;
            var name = code.Root.FindNode(span);
            if (!(name.Parent is MemberAccessExpressionSyntax access) || access.Name != name) return Nothing;
            var read = Read.Of(code.Model, access, cancellation);
            if (read == null) return Nothing;

            var offers = new List<Offer>();
            foreach (var rewrite in new[] { read.Guard(code.Root), read.TryGet(code.Root) })
            {
                if (rewrite != null) offers.AddRange(Offered(rewrite.Title, rewrite.Key, Checked(code, access, rewrite.Root, cancellation)));
            }

            return offers;
        }

        private sealed class Rewritten
        {
            public Rewritten(string title, string key, SyntaxNode root)
            {
                Title = title;
                Key = key;
                Root = root;
            }

            public string Title { get; }

            public string Key { get; }

            public SyntaxNode Root { get; }
        }

        /// <summary>One read of Value or Error, and the statement a guard would hold.</summary>
        private sealed class Read
        {
            private readonly SemanticModel _model;
            private readonly MemberAccessExpressionSyntax _access;
            private readonly StatementSyntax _statement;
            private readonly ILocalSymbol _local;
            private readonly IPropertySymbol _property;
            private readonly string _check;
            private readonly string _tryGet;
            private readonly string _variable;

            private Read(SemanticModel model, MemberAccessExpressionSyntax access, StatementSyntax statement, ILocalSymbol local, IPropertySymbol property, StateAccess kind)
            {
                _model = model;
                _access = access;
                _statement = statement;
                _local = local;
                _property = property;
                _check = kind == StateAccess.MaybeValue ? "HasValue" : kind == StateAccess.ResultError ? "IsFailure" : "IsSuccess";
                _tryGet = kind == StateAccess.ResultError ? "TryGetError" : "TryGetValue";
                _variable = kind == StateAccess.ResultError ? "error" : "value";
            }

            public static Read Of(SemanticModel model, MemberAccessExpressionSyntax access, CancellationToken cancellation)
            {
                var result = NopeRuntime.FindResult(model.Compilation);
                if (result == null || !(model.GetSymbolInfo(access, cancellation).Symbol is IPropertySymbol property)) return null;
                var kind = new StateTypes(result, NopeRuntime.FindMaybe(result)).Access(property);
                var statement = Statement(access);
                if (kind == StateAccess.None || statement == null) return null;

                var local = model.GetSymbolInfo(access.Expression, cancellation).Symbol as ILocalSymbol;
                if (local == null) return EvaluatedFirst(statement, access.Expression) ? new Read(model, access, statement, null, property, kind) : null;
                var flow = model.AnalyzeDataFlow(statement);
                return flow.Succeeded && !flow.WrittenInside.Contains(local) ? new Read(model, access, statement, local, property, kind) : null;
            }

            /// <summary>The statement that always evaluates the read, once and before anything it repeats; null when there is none.</summary>
            private static StatementSyntax Statement(SyntaxNode read)
            {
                for (SyntaxNode child = read, parent = read.Parent; parent != null; child = parent, parent = parent.Parent)
                {
                    switch (parent)
                    {
                        case ExpressionStatementSyntax _:
                        case LocalDeclarationStatementSyntax _:
                        case ReturnStatementSyntax _:
                        case ThrowStatementSyntax _:
                        case YieldStatementSyntax _:
                        case IfStatementSyntax _:
                        case SwitchStatementSyntax _:
                        case WhileStatementSyntax _:
                        case CommonForEachStatementSyntax _:
                        case UsingStatementSyntax _:
                        case LockStatementSyntax _:
                            return (StatementSyntax)parent;
                        case ForStatementSyntax loop:
                            return loop.Incrementors.Contains(child) ? null : loop;
                        case StatementSyntax _:
                        case AnonymousFunctionExpressionSyntax _:
                        case ArrowExpressionClauseSyntax _:
                        case QueryExpressionSyntax _:
                        case MemberDeclarationSyntax _:
                        case SwitchExpressionArmSyntax _:
                        case SwitchLabelSyntax _:
                        case WhenClauseSyntax _:
                        case CatchFilterClauseSyntax _:
                        case ConditionalExpressionSyntax conditional when conditional.Condition != child:
                        case ConditionalAccessExpressionSyntax access when access.WhenNotNull == child:
                        case BinaryExpressionSyntax binary when binary.Right == child && (binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression) || binary.IsKind(SyntaxKind.CoalesceExpression)):
                        case AssignmentExpressionSyntax assignment when assignment.Right == child && assignment.IsKind(SyntaxKind.CoalesceAssignmentExpression):
                            return null;
                    }
                }

                return null;
            }

            /// <summary>
            /// True when <paramref name="value"/>, a call whose result is read at once, is the first thing the statement
            /// evaluates: the statement starts with it, and does not repeat it. Then the call can move into the guard.
            /// </summary>
            private static bool EvaluatedFirst(StatementSyntax statement, ExpressionSyntax value)
            {
                ExpressionSyntax first;
                switch (statement)
                {
                    case ExpressionStatementSyntax expression:
                        first = expression.Expression;
                        break;
                    case LocalDeclarationStatementSyntax declaration when declaration.Declaration.Variables.Count == 1:
                        first = declaration.Declaration.Variables[0].Initializer?.Value;
                        break;
                    case IfStatementSyntax branch:
                        first = branch.Condition;
                        break;
                    default:
                        return false;
                }

                return first != null && first.GetFirstToken() == value.GetFirstToken();
            }

            public Rewritten Guard(SyntaxNode root)
            {
                // A value that is read at once has no name to check, and a second call would not be the same value.
                if (_local == null) return null;
                var condition = _access.Expression.WithoutTrivia() + "." + _check;
                var held = Held();
                if (held == null) return null;
                held[0] = held[0].WithLeadingTrivia(SyntaxFactory.ElasticMarker);
                return Wrapped(root, "Guard with 'if (" + condition + ")'", GuardKey, SyntaxFactory.IfStatement(SyntaxFactory.ParseExpression(condition), SyntaxFactory.Block(held)));
            }

            public Rewritten TryGet(SyntaxNode root)
            {
                var held = Held();
                if (held == null) return null;
                string variable;
                SyntaxToken closeParen = SyntaxFactory.Token(SyntaxKind.CloseParenToken);
                if (Declared(out var declared))
                {
                    // The declaration is the read: its variable becomes the out variable, and its comment stays on the line.
                    variable = declared;
                    closeParen = closeParen.WithTrailingTrivia(_statement.GetTrailingTrivia());
                    held.RemoveAt(0);
                }
                else
                {
                    // A mutable struct read more than once, or in a loop's head, gave a fresh copy each time: one out variable would share one copy.
                    if (CapturingLambdaAnalyzer.Captures.IsMutableStruct(_property.Type)
                        && (_statement is WhileStatementSyntax || _statement is ForStatementSyntax || Reads().Skip(1).Any())) return null;
                    var taken = new HashSet<string>(Member(_statement).DescendantTokens().Where(token => token.IsKind(SyntaxKind.IdentifierToken)).Select(token => token.ValueText));
                    taken.UnionWith(_model.LookupSymbols(_statement.SpanStart).Select(symbol => symbol.Name));
                    var name = Free(_variable, taken);
                    variable = "var " + name;
                    held[0] = held[0].ReplaceNodes(Reads(), (original, rewritten) => SyntaxFactory.IdentifierName(name).WithTriviaFrom(rewritten)).WithLeadingTrivia(SyntaxFactory.ElasticMarker);
                }

                var condition = SyntaxFactory.ParseExpression(_access.Expression.WithoutTrivia() + "." + _tryGet + "(out " + variable + ")");
                var guard = SyntaxFactory.IfStatement(condition, SyntaxFactory.Block(held)).WithCloseParenToken(closeParen);
                return Wrapped(root, "Use '" + _tryGet + "'", TryGetKey, guard);
            }

            /// <summary>
            /// The statements a guard holds: the statement of the read, and the rest of its block when the statement
            /// declares a variable. Null when such a declaration is not in a block (in a switch section the guard would
            /// take the break with it, and the section would fall through).
            /// </summary>
            private List<StatementSyntax> Held()
            {
                if (!(_statement is LocalDeclarationStatementSyntax)) return new List<StatementSyntax> { _statement };
                if (!(_statement.Parent is BlockSyntax block)) return null;
                return block.Statements.Skip(block.Statements.IndexOf(_statement)).ToList();
            }

            /// <summary>
            /// True when the statement is a declaration of one variable whose value is the read and whose type is the
            /// read's (or <c>var</c>): <paramref name="declared"/> is then what an <c>out</c> argument declares, <c>var item</c>.
            /// </summary>
            private bool Declared(out string declared)
            {
                declared = null;
                if (!(_statement is LocalDeclarationStatementSyntax local) || local.Modifiers.Count != 0 || !local.UsingKeyword.IsKind(SyntaxKind.None)) return false;
                var declaration = local.Declaration;
                if (declaration.Variables.Count != 1 || declaration.Variables[0].Initializer?.Value != _access) return false;
                if (!declaration.Type.IsVar && !SymbolEqualityComparer.Default.Equals(_model.GetTypeInfo(declaration.Type).Type, _property.Type)) return false;
                declared = declaration.Type.WithoutTrivia() + " " + declaration.Variables[0].Identifier.Text;
                return true;
            }

            /// <summary>The reads of the same value in the statement: this one, and for a variable every other runtime read of the same property (not <c>nameof</c>).</summary>
            private IEnumerable<SyntaxNode> Reads()
            {
                if (_local == null) return new[] { _access };
                return _statement.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Where(access =>
                    access.Name.Identifier.ValueText == _property.Name
                    && access.Expression is IdentifierNameSyntax
                    && SymbolEqualityComparer.Default.Equals(_model.GetSymbolInfo(access.Expression).Symbol, _local)
                    && !access.Ancestors().OfType<InvocationExpressionSyntax>().Any(call => _model.GetOperation(call) is INameOfOperation));
            }

            /// <summary>The root with <paramref name="guard"/> in the place of what it holds. The comment above the statement stays above the guard.</summary>
            private Rewritten Wrapped(SyntaxNode root, string title, string key, IfStatementSyntax guard)
            {
                StatementSyntax placed = guard;
                var parent = _statement.Parent;
                var inList = parent is BlockSyntax || parent is SwitchSectionSyntax;

                // A statement that is the body of an if or a loop gets braces: without them an else after it would become the guard's.
                if (!inList && !(parent is GlobalStatementSyntax) && !(parent is LabeledStatementSyntax)) placed = SyntaxFactory.Block(placed);

                // The line end after the guard is the one after the code it holds: the file's own. Without one (the
                // line goes on after the statement) there is none to give, and the formatter starts a line after the brace.
                var lineEnd = guard.Statement.DescendantTrivia().LastOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia));
                placed = placed
                    .WithLeadingTrivia(_statement.GetLeadingTrivia())
                    .WithTrailingTrivia(lineEnd)
                    .WithAdditionalAnnotations(Formatter.Annotation);
                if (!(_statement is LocalDeclarationStatementSyntax)) return new Rewritten(title, key, root.ReplaceNode(_statement, placed));

                var block = (BlockSyntax)parent;
                var kept = block.Statements.Take(block.Statements.IndexOf(_statement)).Concat(new[] { placed });
                return new Rewritten(title, key, root.ReplaceNode(block, block.WithStatements(SyntaxFactory.List(kept))));
            }
        }
    }
}
