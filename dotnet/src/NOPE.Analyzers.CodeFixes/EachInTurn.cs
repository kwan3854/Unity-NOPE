using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace NOPE.Analyzers.CodeFixes
{
    /// <summary>
    /// Fix All for the fixes of NOPE: one diagnostic after the other, each on the file that the fixes before it left.
    ///
    /// The batch fixer that Roslyn offers computes every fix on the original document and merges the text changes;
    /// where two changes overlap it drops one. The fixes of NOPE004 overlap by nature: a lambda inside a lambda, both
    /// reported, and two lambdas of one call, which share a state. Here every fix sees what the earlier ones did, so
    /// the second lambda of a call that is already rewritten has nothing left to do, and neither has a lambda that the
    /// fix of the lambda around it rewrote.
    ///
    /// A document without a diagnostic of the rule is not read at all.
    /// </summary>
    internal sealed class EachInTurn : FixAllProvider
    {
        public static readonly FixAllProvider Instance = new EachInTurn();

        private EachInTurn()
        {
        }

        public override Task<CodeAction> GetFixAsync(FixAllContext fixAllContext)
        {
            var title = ((NopeCodeFix)fixAllContext.CodeFixProvider).FixAllTitle;
            return Task.FromResult(CodeAction.Create(title, cancellation => FixAsync(fixAllContext, cancellation), fixAllContext.CodeActionEquivalenceKey));
        }

        private static async Task<Solution> FixAsync(FixAllContext context, CancellationToken cancellation)
        {
            var fix = (NopeCodeFix)context.CodeFixProvider;
            var solution = context.Solution;
            foreach (var document in Documents(context))
            {
                var diagnostics = await context.GetDocumentDiagnosticsAsync(document).ConfigureAwait(false);
                if (diagnostics.IsEmpty) continue;
                var code = new Code(document, await document.GetSemanticModelAsync(cancellation).ConfigureAwait(false), cancellation);
                var changed = Fixed(fix, code, diagnostics, context.CodeActionEquivalenceKey, cancellation);
                if (changed != null) solution = solution.WithDocumentSyntaxRoot(document.Id, changed.Root);
            }

            return solution;
        }

        private static IEnumerable<Document> Documents(FixAllContext context)
        {
            switch (context.Scope)
            {
                case FixAllScope.Document:
                    return new[] { context.Document };
                case FixAllScope.Project:
                    return context.Project.Documents;
                default:
                    return context.Solution.Projects.SelectMany(project => project.Documents);
            }
        }

        /// <summary>The file after the fixes with <paramref name="key"/> of its diagnostics, or null when none of them has one.</summary>
        private static Code Fixed(NopeCodeFix fix, Code code, ImmutableArray<Diagnostic> diagnostics, string key, CancellationToken cancellation)
        {
            // A mark on the node of each diagnostic: the node moves when the code before or around it changes.
            var marks = new Dictionary<SyntaxNode, SyntaxAnnotation>();
            var reported = new List<KeyValuePair<SyntaxAnnotation, ImmutableDictionary<string, string>>>();
            foreach (var diagnostic in diagnostics)
            {
                var mark = new SyntaxAnnotation();
                marks[code.Root.FindNode(diagnostic.Location.SourceSpan)] = mark;
                reported.Add(new KeyValuePair<SyntaxAnnotation, ImmutableDictionary<string, string>>(mark, diagnostic.Properties));
            }

            code = code.With(code.Root.ReplaceNodes(marks.Keys, (original, rewritten) => rewritten.WithAdditionalAnnotations(marks[original])), cancellation);
            Code changed = null;
            foreach (var diagnostic in reported)
            {
                // No node has the mark when an earlier fix replaced the code together with its diagnostic.
                foreach (var node in code.Root.GetAnnotatedNodes(diagnostic.Key))
                {
                    var offer = fix.Offers(code, node.Span, diagnostic.Value, cancellation).FirstOrDefault(candidate => candidate.Key == key);
                    if (offer != null) changed = code = offer.Changed;
                }
            }

            return changed;
        }
    }
}
