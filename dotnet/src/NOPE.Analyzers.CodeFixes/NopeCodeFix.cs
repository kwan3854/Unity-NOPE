using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace NOPE.Analyzers.CodeFixes
{
    /// <summary>A file as a fix works on it: the document, its tree, and what the compiler says about it.</summary>
    internal sealed class Code
    {
        public Code(Document document, SemanticModel model, CancellationToken cancellation)
        {
            Document = document;
            Model = model;
            Root = model.SyntaxTree.GetRoot(cancellation);
        }

        public Document Document { get; }

        public SemanticModel Model { get; }

        /// <summary>The root of the tree that <see cref="Model"/> describes.</summary>
        public SyntaxNode Root { get; }

        /// <summary>
        /// The file with another root. The compilation gets the new tree here, not through the workspace, so nothing
        /// is awaited: a fix that is being worked out never waits for the thread that asked for it.
        /// </summary>
        public Code With(SyntaxNode root, CancellationToken cancellation)
        {
            var tree = Model.SyntaxTree;
            var changed = tree.WithRootAndOptions(root, tree.Options);
            return new Code(Document.WithSyntaxRoot(root), Model.Compilation.ReplaceSyntaxTree(tree, changed).GetSemanticModel(changed), cancellation);
        }
    }

    /// <summary>One way to fix a diagnostic: the title an IDE shows, the key that says which fixes are of one kind, and the file after it.</summary>
    internal sealed class Offer
    {
        public Offer(string title, string key, Code changed)
        {
            Title = title;
            Key = key;
            Changed = changed;
        }

        public string Title { get; }

        public string Key { get; }

        public Code Changed { get; }
    }

    /// <summary>
    /// What the code fixes of NOPE share (#305).
    ///
    /// A fix is worked out when the IDE asks what it can offer, not when the user picks it: only the rewritten code
    /// says whether it compiles, and a rewrite that does not is not offered (<see cref="Checked"/>). So a fix never
    /// leaves code that the compiler refuses, and the rules about what C# allows (a name that is taken, a type that
    /// cannot be written, a path that no longer returns a value) are the compiler's, not a second copy here.
    /// </summary>
    public abstract class NopeCodeFix : CodeFixProvider
    {
        internal static readonly IReadOnlyList<Offer> Nothing = new Offer[0];

        public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var cancellation = context.CancellationToken;
            var code = new Code(context.Document, await context.Document.GetSemanticModelAsync(cancellation).ConfigureAwait(false), cancellation);
            foreach (var diagnostic in context.Diagnostics)
            {
                foreach (var offer in Offers(code, diagnostic.Location.SourceSpan, diagnostic.Properties, cancellation))
                {
                    var changed = offer.Changed.Document;
                    context.RegisterCodeFix(CodeAction.Create(offer.Title, _ => Task.FromResult(changed), offer.Key), diagnostic);
                }
            }
        }

        /// <summary>What Fix All of this provider is called.</summary>
        internal virtual string FixAllTitle => null;

        /// <summary>The fixes of the diagnostic that the analyzer reported at <paramref name="span"/> with <paramref name="properties"/>; none when no rewrite is safe.</summary>
        internal abstract IReadOnlyList<Offer> Offers(Code code, TextSpan span, ImmutableDictionary<string, string> properties, CancellationToken cancellation);

        /// <summary>The offers of one rewrite: the one fix, or none when <see cref="Checked"/> refused the rewritten code.</summary>
        internal static IReadOnlyList<Offer> Offered(string title, string key, Code changed)
        {
            return changed == null ? Nothing : new[] { new Offer(title, key, changed) };
        }

        /// <summary>
        /// The file with <paramref name="rewritten"/> as its root, or null when the code is then not what the fix
        /// meant. <paramref name="touched"/> is a node of the old root inside the member that changes; the fix
        /// leaves the code before that member as it is.
        ///
        /// What is checked is the text, because the text is what the file gets: read again by the parser it has to be
        /// the code that was built (no two words that became one, no type that has no name to write), and the member
        /// must not have more compiler errors than it had.
        /// </summary>
        internal static Code Checked(Code code, SyntaxNode touched, SyntaxNode rewritten, CancellationToken cancellation)
        {
            var tree = code.Model.SyntaxTree;
            var written = CSharpSyntaxTree.ParseText(rewritten.GetText(), (CSharpParseOptions)tree.Options, tree.FilePath, cancellation);
            var read = written.GetRoot(cancellation);
            if (!Shape(read).SequenceEqual(Shape(rewritten))) return null;

            var member = Member(touched);
            var model = code.Model.Compilation.ReplaceSyntaxTree(tree, written).GetSemanticModel(written);
            var errors = Errors(model, Member(read.FindToken(member.SpanStart).Parent), cancellation);
            return errors > Errors(code.Model, member, cancellation) ? null : code.With(rewritten, cancellation);
        }

        /// <summary>
        /// The nodes and tokens of a tree and where they are. Two trees of one text with the same shape are the same
        /// code. Where a comment hangs is not part of it, and neither is how the parser packs a list
        /// (SyntaxFactory.AreEquivalent compares that, and the parser of Roslyn 3.8 does not always pack one statement
        /// the same way).
        /// </summary>
        private static IEnumerable<(int Kind, TextSpan Span)> Shape(SyntaxNode root)
        {
            return root.DescendantNodesAndTokensAndSelf().Select(part => (part.RawKind, part.Span));
        }

        private static int Errors(SemanticModel model, SyntaxNode member, CancellationToken cancellation)
        {
            return model.GetDiagnostics(member.Span, cancellation).Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        }

        /// <summary>The method, property, field or other member around a node; the whole file for a top-level statement.</summary>
        internal static SyntaxNode Member(SyntaxNode node)
        {
            for (var current = node; current != null; current = current.Parent)
            {
                if (current is MemberDeclarationSyntax && !(current is GlobalStatementSyntax)) return current;
            }

            return node.SyntaxTree.GetRoot();
        }

        /// <summary>A name that is not in <paramref name="taken"/>: <paramref name="wanted"/>, or with the first number from 2 that is free.</summary>
        internal static string Free(string wanted, ICollection<string> taken)
        {
            var name = wanted;
            for (var number = 2; taken.Contains(name); number++) name = wanted + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return name;
        }
    }
}
