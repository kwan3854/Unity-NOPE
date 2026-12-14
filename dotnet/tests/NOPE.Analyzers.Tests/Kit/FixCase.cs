using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using NOPE.Analyzers.CodeFixes;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// Files in a workspace, as an IDE holds them, and the code fixes of NOPE on them (#305).
    ///
    /// The code is compiled as <see cref="AnalyzerCase"/> compiles it (the same references, options and language),
    /// the shipped analyzers report on it, and each diagnostic goes to the shipped fix as an IDE hands it over: a
    /// <see cref="CodeFixContext"/> for one diagnostic, a <see cref="FixAllContext"/> for all of them. A fix is applied
    /// through the operations of its code action, so the IDE's clean-up (formatting of what the fix marked) runs too.
    ///
    /// <see cref="Fixes"/> has the assertions: the code before and after, both with the <c>// expect</c> markers of
    /// the analyzer tests. A fix therefore cannot leave code that does not compile, or a diagnostic nobody expected.
    /// </summary>
    internal sealed class FixCase
    {
        public const string MainFile = "Game.cs";

        private readonly AdhocWorkspace _workspace = new AdhocWorkspace();
        private readonly ProjectId _project = ProjectId.CreateNewId();

        private FixCase(ImmutableArray<MetadataReference> references, LanguageVersion language, IEnumerable<string> defines)
        {
            var solution = _workspace.CurrentSolution.AddProject(ProjectInfo.Create(
                _project, VersionStamp.Default, "Game", "Game", LanguageNames.CSharp,
                compilationOptions: AnalyzerCase.RulesOn,
                parseOptions: new CSharpParseOptions(language, DocumentationMode.Parse, SourceCodeKind.Regular, defines),
                metadataReferences: references));
            Assert.IsTrue(_workspace.TryApplyChanges(solution), "the workspace took the project");
        }

        /// <summary>One file, <see cref="MainFile"/>, compiled as <see cref="AnalyzerCase.Of"/> compiles it.</summary>
        public static FixCase Of(string source, ImmutableArray<MetadataReference> references = default, LanguageVersion language = LanguageVersion.CSharp9, params string[] defines)
        {
            return new FixCase(references.IsDefault ? References.All : references, language, defines).File(MainFile, source);
        }

        public FixCase File(string path, string source)
        {
            var document = DocumentId.CreateNewId(_project);
            Assert.IsTrue(_workspace.TryApplyChanges(_workspace.CurrentSolution.AddDocument(document, path, SourceText.From(Lines(source)))), "the workspace took " + path);
            return this;
        }

        /// <summary>A file of a second project of the solution, compiled as the first one.</summary>
        public FixCase FileOfAnotherProject(string path, string source)
        {
            var first = Project;
            var other = ProjectId.CreateNewId();
            var solution = _workspace.CurrentSolution
                .AddProject(ProjectInfo.Create(other, VersionStamp.Default, "Other", "Other", LanguageNames.CSharp, compilationOptions: first.CompilationOptions, parseOptions: first.ParseOptions, metadataReferences: first.MetadataReferences))
                .AddDocument(DocumentId.CreateNewId(other), path, SourceText.From(Lines(source)));
            Assert.IsTrue(_workspace.TryApplyChanges(solution), "the workspace took the project of " + path);
            return this;
        }

        /// <summary>Text with the line ends of the repository: a checkout on Windows may have changed the ones of a test's source.</summary>
        public static string Lines(string text) => text.Replace("\r\n", "\n");

        private Project Project => _workspace.CurrentSolution.GetProject(_project);

        private Document Document(string path) => Project.Documents.Single(document => document.Name == path);

        /// <summary>The diagnostics of one rule in the first project, by file and position.</summary>
        public IReadOnlyList<Diagnostic> Diagnostics(string id)
        {
            return Reported(Project)
                .Where(diagnostic => diagnostic.Id == id)
                .OrderBy(diagnostic => diagnostic.Location.SourceTree.FilePath, StringComparer.Ordinal)
                .ThenBy(diagnostic => diagnostic.Location.SourceSpan.Start)
                .ToList();
        }

        /// <summary>
        /// A diagnostic that the analyzers did not report: the rule's id on the first <paramref name="text"/> of
        /// <see cref="MainFile"/>. An IDE can hold one for code that has changed since, and a fix must not take it
        /// for what its rule reports.
        /// </summary>
        public Diagnostic Stale(string id, string text, string after = "", ImmutableDictionary<string, string> properties = null)
        {
            var tree = Document(MainFile).GetSyntaxTreeAsync().GetAwaiter().GetResult();
            var start = tree.ToString().IndexOf(after + text, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "The code has no '" + after + text + "'");
            var rule = new DiagnosticDescriptor(id, "stale", "stale", "NOPE", DiagnosticSeverity.Warning, true);
            return Diagnostic.Create(rule, Location.Create(tree, new TextSpan(start + after.Length, text.Length)), properties);
        }

        private static ImmutableArray<Diagnostic> Reported(Project project)
        {
            var compilation = project.GetCompilationAsync().GetAwaiter().GetResult();
            return compilation.WithAnalyzers(Shipped.Analyzers()).GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
        }

        /// <summary>What the fix of <paramref name="diagnostic"/>'s rule offers for it, in the order an IDE lists it.</summary>
        public IReadOnlyList<CodeAction> Offers(Diagnostic diagnostic)
        {
            var actions = new List<CodeAction>();
            var document = Project.GetDocument(diagnostic.Location.SourceTree);
            var context = new CodeFixContext(document, diagnostic, (action, fixedDiagnostics) => actions.Add(action), CancellationToken.None);
            ShippedFixes.For(diagnostic.Id).RegisterCodeFixesAsync(context).GetAwaiter().GetResult();
            return actions;
        }

        /// <summary>The file of <paramref name="diagnostic"/> after its fix with <paramref name="key"/>; fails when the fix is not offered.</summary>
        public string Fixed(Diagnostic diagnostic, string key)
        {
            var offers = Offers(diagnostic);
            var action = offers.SingleOrDefault(offer => offer.EquivalenceKey == key);
            if (action == null) Assert.Fail("No fix '" + key + "' for " + AnalyzerCase.Invariant(diagnostic) + "; offered: [" + string.Join(", ", offers.Select(offer => offer.EquivalenceKey)) + "]");
            return Applied(action)[diagnostic.Location.SourceTree.FilePath];
        }

        /// <summary>
        /// Whether the check that every fix goes through before it is offered (NopeCodeFix.Checked) lets
        /// <see cref="MainFile"/> through with the node that <paramref name="find"/> picks replaced by
        /// <paramref name="replacement"/>. The check is not public and the shipped fixes build no tree that it
        /// refuses for its text alone, so a test that wants to see it refuse one reaches it by its name.
        /// </summary>
        public bool PassesTheCheck(Func<SyntaxNode, SyntaxNode> find, SyntaxNode replacement)
        {
            var document = Document(MainFile);
            var model = document.GetSemanticModelAsync().GetAwaiter().GetResult();
            var touched = find(model.SyntaxTree.GetRoot());
            var rewritten = model.SyntaxTree.GetRoot().ReplaceNode(touched, replacement);
            var code = Activator.CreateInstance(ShippedFixes.Assembly.GetType("NOPE.Analyzers.CodeFixes.Code", true), document, model, CancellationToken.None);
            var check = typeof(NopeCodeFix).GetMethod("Checked", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(check, "NopeCodeFix.Checked is the check of the fixes");
            return check.Invoke(null, new[] { code, touched, rewritten, CancellationToken.None }) != null;
        }

        /// <summary>
        /// Every file after Fix All for the rule <paramref name="id"/> and the fixes with <paramref name="key"/>, asked
        /// from <see cref="MainFile"/> for the document, the project or the solution.
        /// </summary>
        public IReadOnlyDictionary<string, string> FixedAll(string id, string key, FixAllScope scope = FixAllScope.Document)
        {
            var provider = ShippedFixes.For(id);
            var fixAll = provider.GetFixAllProvider();
            Assert.IsNotNull(fixAll, provider.GetType().Name + " has no Fix All");
            CollectionAssert.Contains(fixAll.GetSupportedFixAllScopes().ToList(), scope);
            var context = new FixAllContext(Document(MainFile), provider, scope, key, new[] { id }, new AnalyzerDiagnostics(id), CancellationToken.None);
            var action = fixAll.GetFixAsync(context).GetAwaiter().GetResult();
            Assert.IsNotNull(action, "Fix All offered nothing");
            Assert.AreEqual(key, action.EquivalenceKey);
            return Applied(action);
        }

        /// <summary>The title of Fix All for a rule, as the IDE shows it.</summary>
        public string FixAllTitle(string id, string key)
        {
            var provider = ShippedFixes.For(id);
            var context = new FixAllContext(Document(MainFile), provider, FixAllScope.Document, key, new[] { id }, new AnalyzerDiagnostics(id), CancellationToken.None);
            return provider.GetFixAllProvider().GetFixAsync(context).GetAwaiter().GetResult().Title;
        }

        private Dictionary<string, string> Applied(CodeAction action)
        {
            return Texts(action.GetOperationsAsync(CancellationToken.None).GetAwaiter().GetResult());
        }

        private static Dictionary<string, string> Texts(ImmutableArray<CodeActionOperation> operations)
        {
            var changed = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
            return changed.Projects.SelectMany(project => project.Documents).ToDictionary(document => document.Name, document => Lines(document.GetTextAsync().GetAwaiter().GetResult().ToString()));
        }

        /// <summary>
        /// The files that Fix All in the solution parsed, by name. The diagnostics are those of <paramref name="twin"/>,
        /// a case with the same files, so nothing but the fix reads the files of this one.
        /// </summary>
        public IReadOnlyList<string> ParsedByFixAll(string id, string key, FixCase twin)
        {
            var provider = ShippedFixes.For(id);
            var reported = twin._workspace.CurrentSolution.Projects.SelectMany(project => Reported(project)).Where(diagnostic => diagnostic.Id == id).ToList();
            var context = new FixAllContext(Document(MainFile), provider, FixAllScope.Solution, key, new[] { id }, new GivenDiagnostics(reported, null), CancellationToken.None);
            var texts = Applied(provider.GetFixAllProvider().GetFixAsync(context).GetAwaiter().GetResult());
            Assert.AreNotEqual(Lines(Document(MainFile).GetTextAsync().GetAwaiter().GetResult().ToString()), texts[MainFile], "Fix All changed nothing: the test would pass for the wrong reason");
            return _workspace.CurrentSolution.Projects.SelectMany(project => project.Documents)
                .Where(document => document.TryGetSyntaxTree(out _))
                .Select(document => document.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// Asks for the fixes of <paramref name="diagnostic"/> as an IDE may: from a thread that has a synchronization
        /// context (its main thread), for a file whose text is still being read. Returns how often the work was sent
        /// back to that thread, and the fixes in <paramref name="offers"/>. A fix that comes back to the thread that
        /// asked makes the IDE wait for itself when that thread is the one waiting.
        /// </summary>
        public int PostsWhileOffering(Diagnostic diagnostic, out IReadOnlyList<CodeAction> offers)
        {
            var actions = new List<CodeAction>();
            var document = Unread(out var text);
            var context = new CodeFixContext(document, diagnostic, (action, fixedDiagnostics) => actions.Add(action), CancellationToken.None);
            var posts = Posts(() => ShippedFixes.For(diagnostic.Id).RegisterCodeFixesAsync(context), text);
            offers = actions;
            return posts;
        }

        /// <summary>
        /// Runs Fix All in <see cref="MainFile"/> from a thread that has a synchronization context, with either the
        /// diagnostics (<paramref name="waitForDiagnostics"/>) or the file's text not ready yet. Returns how often
        /// the work was sent back to that thread, and the file after the fixes in <paramref name="after"/>.
        /// </summary>
        public int PostsWhileFixingAll(string id, string key, bool waitForDiagnostics, out string after)
        {
            var provider = ShippedFixes.For(id);
            var reported = Diagnostics(id);
            var diagnostics = new TaskCompletionSource<IEnumerable<Diagnostic>>(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource<TextAndVersion> text = null;
            var document = waitForDiagnostics ? Document(MainFile) : Unread(out text);
            var context = new FixAllContext(document, provider, FixAllScope.Document, key, new[] { id }, new GivenDiagnostics(reported, waitForDiagnostics ? diagnostics.Task : null), CancellationToken.None);
            var action = provider.GetFixAllProvider().GetFixAsync(context).GetAwaiter().GetResult();
            Task<ImmutableArray<CodeActionOperation>> operations = null;
            var posts = Posts(
                () => operations = action.GetOperationsAsync(CancellationToken.None),
                () =>
                {
                    diagnostics.SetResult(reported);
                    text?.SetResult(TextAndVersion.Create(Document(MainFile).GetTextAsync().GetAwaiter().GetResult(), VersionStamp.Create()));
                });
            after = Texts(operations.GetAwaiter().GetResult())[MainFile];
            return posts;
        }

        /// <summary><see cref="MainFile"/> in a copy of the solution where its text is not read until <paramref name="text"/> has it.</summary>
        private Document Unread(out TaskCompletionSource<TextAndVersion> text)
        {
            text = new TaskCompletionSource<TextAndVersion>(TaskCreationOptions.RunContinuationsAsynchronously);
            var main = Document(MainFile);
            var unread = DocumentId.CreateNewId(_project);
            return main.Project.Solution.RemoveDocument(main.Id).AddDocument(DocumentInfo.Create(unread, MainFile, loader: new Waiting(text.Task))).GetDocument(unread);
        }

        private int Posts(Func<Task> start, TaskCompletionSource<TextAndVersion> text)
        {
            return Posts(start, () => text.SetResult(TextAndVersion.Create(Document(MainFile).GetTextAsync().GetAwaiter().GetResult(), VersionStamp.Create())));
        }

        /// <summary>Starts work on a thread with a context, checks that it waits, lets it go on, and counts what came back to the context.</summary>
        private static int Posts(Func<Task> start, Action release)
        {
            var context = new CountingContext();
            var before = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                var work = start();
                Assert.IsFalse(work.IsCompleted, "The work did not wait: the test would pass for the wrong reason");
                release();
                Assert.IsTrue(work.Wait(TimeSpan.FromMinutes(1)), "The work did not end");
                return context.Posts;
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(before);
            }
        }

        /// <summary>A context that counts what is sent to it and runs it elsewhere, so that work which does come back still ends.</summary>
        private sealed class CountingContext : SynchronizationContext
        {
            private int _posts;

            public int Posts => Volatile.Read(ref _posts);

            public override void Post(SendOrPostCallback callback, object state)
            {
                Interlocked.Increment(ref _posts);
                ThreadPool.QueueUserWorkItem(_ => callback(state));
            }

            public override void Send(SendOrPostCallback callback, object state)
            {
                Interlocked.Increment(ref _posts);
                callback(state);
            }
        }

        /// <summary>A file on a slow disk: its text is there when the task has it.</summary>
        private sealed class Waiting : TextLoader
        {
            private readonly Task<TextAndVersion> _text;

            public Waiting(Task<TextAndVersion> text)
            {
                _text = text;
            }

            // The three hosts declare the method differently: abstract on 3.8, obsolete next to a newer overload later.
#pragma warning disable CS0672, CS0618
            public override Task<TextAndVersion> LoadTextAndVersionAsync(Workspace workspace, DocumentId documentId, CancellationToken cancellationToken) => _text;
#pragma warning restore CS0672, CS0618
        }

        /// <summary>The diagnostics Fix All asks for, given: those of a file by its name, at once or when <c>ready</c> has them.</summary>
        private sealed class GivenDiagnostics : FixAllContext.DiagnosticProvider
        {
            private readonly IReadOnlyList<Diagnostic> _reported;
            private readonly Task<IEnumerable<Diagnostic>> _ready;

            public GivenDiagnostics(IReadOnlyList<Diagnostic> reported, Task<IEnumerable<Diagnostic>> ready)
            {
                _reported = reported;
                _ready = ready;
            }

            public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken)
            {
                return Task.FromResult(Enumerable.Empty<Diagnostic>());
            }

            public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
            {
                return _ready ?? Task.FromResult(_reported.Where(diagnostic => diagnostic.Location.SourceTree.FilePath == document.Name));
            }

            public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken)
            {
                return Task.FromResult(Enumerable.Empty<Diagnostic>());
            }
        }

        /// <summary>The diagnostics Fix All asks for: what the shipped analyzers report, as in the IDE.</summary>
        private sealed class AnalyzerDiagnostics : FixAllContext.DiagnosticProvider
        {
            private readonly string _id;

            public AnalyzerDiagnostics(string id)
            {
                _id = id;
            }

            public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken)
            {
                return Task.FromResult(Reported(project).Where(diagnostic => diagnostic.Id == _id));
            }

            public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
            {
                var tree = document.GetSyntaxTreeAsync(cancellationToken).GetAwaiter().GetResult();
                return Task.FromResult(Reported(document.Project).Where(diagnostic => diagnostic.Id == _id && diagnostic.Location.SourceTree == tree));
            }

            public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken)
            {
                return Task.FromResult(Enumerable.Empty<Diagnostic>());
            }
        }
    }

    /// <summary>
    /// The short form of the fix tests: the code before and after. <c>One</c>, <c>All</c>, <c>None</c>, <c>Keys</c> and
    /// <c>Titles</c> take members of <c>Game</c> (<see cref="World"/>); the ones that end in <c>Source</c> take a file.
    /// </summary>
    internal static class Fixes
    {
        private static readonly Regex Marker = new Regex(@"[ \t]*//\s*(?:expect|silent)(?:\s+NOPE\d{3})+[ \t]*$", RegexOptions.CultureInvariant | RegexOptions.Multiline);

        /// <summary>
        /// The fix with <paramref name="key"/> of the diagnostic number <paramref name="at"/> of the rule (0 is the
        /// first in the file) turns <paramref name="before"/> into <paramref name="after"/>. Both are checked against
        /// their <c>// expect</c> markers, so the code after the fix compiles and reports what it says.
        /// </summary>
        public static void One(string id, string key, string before, string after, int at = 0, ImmutableArray<MetadataReference> references = default, LanguageVersion language = LanguageVersion.CSharp9)
        {
            OneSource(id, key, World.With(before), World.With(after), at, references, language);
        }

        public static void OneSource(string id, string key, string before, string after, int at = 0, ImmutableArray<MetadataReference> references = default, LanguageVersion language = LanguageVersion.CSharp9)
        {
            var fix = Case(before, references, language);
            var diagnostics = fix.Diagnostics(id);
            Assert.Less(at, diagnostics.Count, "The code has no " + id + " number " + at);
            Same(after, fix.Fixed(diagnostics[at], key), references, language);
        }

        /// <summary>Fix All in the document turns <paramref name="before"/> into <paramref name="after"/>.</summary>
        public static void All(string id, string key, string before, string after, ImmutableArray<MetadataReference> references = default, LanguageVersion language = LanguageVersion.CSharp9)
        {
            Same(World.With(after), Case(World.With(before), references, language).FixedAll(id, key)[FixCase.MainFile], references, language);
        }

        /// <summary>No diagnostic of the rule in <paramref name="members"/> gets a fix.</summary>
        public static void None(string id, string members, ImmutableArray<MetadataReference> references = default, LanguageVersion language = LanguageVersion.CSharp9)
        {
            NoneSource(id, World.With(members), references, language);
        }

        public static void NoneSource(string id, string source, ImmutableArray<MetadataReference> references = default, LanguageVersion language = LanguageVersion.CSharp9)
        {
            var fix = Case(source, references, language);
            var diagnostics = fix.Diagnostics(id);
            CollectionAssert.IsNotEmpty(diagnostics, "The code has no " + id + ": the test would pass for the wrong reason");
            CollectionAssert.IsEmpty(diagnostics.SelectMany(diagnostic => fix.Offers(diagnostic)).Select(offer => offer.Title).ToList());
        }

        /// <summary>The keys of the fixes offered for the diagnostic number <paramref name="at"/> of the rule, in the order an IDE lists them.</summary>
        public static IReadOnlyList<string> Keys(string id, string members, int at = 0, ImmutableArray<MetadataReference> references = default, LanguageVersion language = LanguageVersion.CSharp9)
        {
            return KeysSource(id, World.With(members), at, references, language);
        }

        public static IReadOnlyList<string> KeysSource(string id, string source, int at = 0, ImmutableArray<MetadataReference> references = default, LanguageVersion language = LanguageVersion.CSharp9)
        {
            var fix = Case(source, references, language);
            return fix.Offers(fix.Diagnostics(id)[at]).Select(offer => offer.EquivalenceKey).ToList();
        }

        /// <summary>The titles of the fixes offered for the diagnostic number <paramref name="at"/> of the rule.</summary>
        public static IReadOnlyList<string> Titles(string id, string members, int at = 0, ImmutableArray<MetadataReference> references = default, LanguageVersion language = LanguageVersion.CSharp9)
        {
            var fix = Case(World.With(members), references, language);
            return fix.Offers(fix.Diagnostics(id)[at]).Select(offer => offer.Title).ToList();
        }

        private static FixCase Case(string source, ImmutableArray<MetadataReference> references, LanguageVersion language)
        {
            Analyzed(source, references, language);
            return FixCase.Of(source, references, language);
        }

        /// <summary>
        /// Compares the code without the markers: a fix leaves the comment of the line it repairs where it is, and
        /// the code after the fix says in its own markers what is still reported.
        /// </summary>
        public static void Same(string after, string actual, ImmutableArray<MetadataReference> references = default, LanguageVersion language = LanguageVersion.CSharp9)
        {
            var expected = FixCase.Lines(after);
            SameText(Marker.Replace(expected, ""), Marker.Replace(actual, ""));
            Analyzed(expected, references, language);
        }

        /// <summary>Compares two texts and shows the lines that differ.</summary>
        public static void SameText(string expected, string actual)
        {
            var wanted = FixCase.Lines(expected).Split('\n');
            var got = actual.Split('\n');
            var differences = new List<string>();
            for (var line = 0; line < Math.Max(wanted.Length, got.Length); line++)
            {
                var left = line < wanted.Length ? wanted[line] : "<no line>";
                var right = line < got.Length ? got[line] : "<no line>";
                if (left != right) differences.Add("line " + (line + 1) + "\n  expected: " + left + "\n  actual:   " + right);
            }

            if (differences.Count != 0) Assert.Fail("The fixed code differs.\n" + string.Join("\n", differences.Take(12)) + "\n--- actual, its last 40 lines\n" + string.Join("\n", got.Skip(Math.Max(0, got.Length - 40))));
        }

        private static void Analyzed(string source, ImmutableArray<MetadataReference> references, LanguageVersion language)
        {
            AnalyzerCase.Of(source).Referencing(references.IsDefault ? References.All : references).Language(language).Verify();
        }
    }
}
