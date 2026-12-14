using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NOPE.Tools.BehaviorMutants
{
    /// <summary>One entry of docs/testing/behavior-mutants.json: a single defect, as a text replacement.</summary>
    internal sealed class Mutant
    {
        public string Id { get; set; }

        public string Class { get; set; }

        /// <summary>The source file, relative to <see cref="Catalogue.RootOf"/>.</summary>
        public string File { get; set; }

        /// <summary>The #if region of the mutated code: none, NOPE_UNITASK or NOPE_AWAITABLE.</summary>
        public string Region { get; set; }

        /// <summary>What the mutated code belongs to: <see cref="Catalogue.Runtime"/> (the field is absent), <see cref="Catalogue.Analyzers"/> or <see cref="Catalogue.CodeFixes"/>.</summary>
        public string Target { get; set; } = Catalogue.Runtime;

        /// <summary>Text that selects the anchored member; empty searches the whole file.</summary>
        public string Anchor { get; set; }

        public string Old { get; set; }

        public string New { get; set; }

        /// <summary>
        /// Optional 1-based occurrence index of <see cref="Old"/> inside the anchored member (or the whole file when
        /// <see cref="Anchor"/> is empty). When null, <see cref="Old"/> must match exactly once in scope.
        /// </summary>
        public int? Occurrence { get; set; }

        public string Description { get; set; }

        /// <summary>Where a mutant that is not one of the 72 of the audit comes from; null for those 72.</summary>
        public string Added { get; set; }

        /// <summary>
        /// The recorded result per test selection that runs the mutant ("suite", or "alloc" for a mutant of the class
        /// <see cref="Catalogue.AllocClass"/>): killed, survived or racy.
        /// </summary>
        public Dictionary<string, string> Recorded { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    internal sealed class Catalogue
    {
        public const string RelativePath = "docs/testing/behavior-mutants.json";

        /// <summary>The runtime in the package: the target of a mutant that names none.</summary>
        public const string Runtime = "runtime";

        /// <summary>The analyzers of the package (#146): sources in <see cref="AnalyzersRoot"/>, tests in dotnet/tests/NOPE.Analyzers.Tests.</summary>
        public const string Analyzers = "analyzers";

        public const string AnalyzersRoot = "dotnet/src/NOPE.Analyzers/";

        /// <summary>The code fixes of the package (#305): sources in <see cref="CodeFixesRoot"/>, tests in dotnet/tests/NOPE.Analyzers.Tests, where the analyzers' are.</summary>
        public const string CodeFixes = "codefixes";

        public const string CodeFixesRoot = "dotnet/src/NOPE.Analyzers.CodeFixes/";

        private static readonly string[] KnownTargets = { Runtime, Analyzers, CodeFixes };

        public const string Killed = "killed";
        public const string Survived = "survived";

        /// <summary>The result depends on thread-pool timing; either one is accepted.</summary>
        public const string Racy = "racy";

        /// <summary>
        /// The class of a seeded allocation regression (#72): the mutant behaves like the original and allocates
        /// more. Only the allocation suite can notice it, so only <see cref="TestSelection.Alloc"/> runs it.
        /// </summary>
        public const string AllocClass = "alloc";

        private static readonly string[] Results = { Killed, Survived, Racy };

        private static readonly HashSet<string> KnownFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "class", "file", "target", "region", "anchor", "old", "new", "occurrence", "description", "added",
            TestSelection.Suite.Field, TestSelection.Alloc.Field,
        };

        private Catalogue(string root, IReadOnlyList<Mutant> mutants)
        {
            Root = root;
            Mutants = mutants;
        }

        /// <summary>The directory the file names of the runtime mutants are relative to, itself relative to the repository root.</summary>
        public string Root { get; }

        /// <summary>The directory the file name of <paramref name="mutant"/> is relative to, itself relative to the repository root.</summary>
        public string RootOf(Mutant mutant)
        {
            return mutant.Target == Analyzers ? AnalyzersRoot : mutant.Target == CodeFixes ? CodeFixesRoot : Root;
        }

        public IReadOnlyList<Mutant> Mutants { get; }

        public static Catalogue Load(string path)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement.GetProperty("root").GetString();
            var mutants = new List<Mutant>();
            foreach (var element in document.RootElement.GetProperty("mutants").EnumerateArray())
            {
                var mutant = new Mutant
                {
                    Id = Required(element, "id", "?"),
                };
                foreach (var property in element.EnumerateObject())
                {
                    if (!KnownFields.Contains(property.Name))
                    {
                        throw new InvalidDataException(mutant.Id + ": unknown field \"" + property.Name + "\".");
                    }
                }

                mutant.Class = Required(element, "class", mutant.Id);
                mutant.File = Required(element, "file", mutant.Id);
                mutant.Region = Required(element, "region", mutant.Id);
                mutant.Anchor = Required(element, "anchor", mutant.Id);
                mutant.Old = Required(element, "old", mutant.Id);
                mutant.New = Required(element, "new", mutant.Id);
                mutant.Description = Required(element, "description", mutant.Id);
                if (element.TryGetProperty("occurrence", out var occurrence))
                {
                    if (occurrence.ValueKind != JsonValueKind.Number || !occurrence.TryGetInt32(out var index) || index < 1)
                    {
                        throw new InvalidDataException(mutant.Id + ": \"occurrence\" must be a positive integer (1 or greater).");
                    }

                    mutant.Occurrence = index;
                }

                if (element.TryGetProperty("added", out var added)) mutant.Added = added.GetString();
                if (element.TryGetProperty("target", out var target))
                {
                    mutant.Target = target.GetString();
                    if (!KnownTargets.Contains(mutant.Target)) throw new InvalidDataException(mutant.Id + ": \"target\" is \"" + mutant.Target + "\"; expected " + string.Join(" or ", KnownTargets) + ".");
                    if (mutant.Target != Runtime && mutant.Region != "none") throw new InvalidDataException(mutant.Id + ": the analyzers and their code fixes have no build regions; \"region\" must be none.");
                }
                foreach (var selection in TestSelection.All)
                {
                    if (!element.TryGetProperty(selection.Field, out var recorded)) continue;
                    var value = recorded.GetString();
                    if (!Results.Contains(value))
                    {
                        throw new InvalidDataException(mutant.Id + ": \"" + selection.Field + "\" is \"" + value + "\"; expected killed, survived or racy.");
                    }

                    mutant.Recorded[selection.Field] = value;
                }

                if (mutants.Any(other => other.Id == mutant.Id)) throw new InvalidDataException("The id " + mutant.Id + " occurs twice.");
                mutants.Add(mutant);
            }

            return new Catalogue(root, mutants);
        }

        private static string Required(JsonElement element, string name, string id)
        {
            if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
            {
                throw new InvalidDataException("Mutant " + id + " has no text field \"" + name + "\".");
            }

            return value.GetString();
        }
    }

    /// <summary>Which tests run against the mutants, and the catalogue field that holds their recorded results.</summary>
    internal sealed class TestSelection
    {
        /// <summary>
        /// Namespaces whose tests are not tests of the runtime: the kit, its self-tests and the allocation suite
        /// (the list of ApiScanner.NotTests). A mutant that only they notice is not a kill: the allocation suite,
        /// for example, fails for any mutant that allocates, whatever its behavior.
        /// </summary>
        public static readonly IReadOnlyList<string> NotRuntimeTests = new[] { "NOPE.TestKit", "NOPE.Tests.Suite.Kit", "NOPE.Tests.Suite.Allocation" };

        /// <summary>Every test in dotnet/tests/NOPE.Tests except <see cref="NotRuntimeTests"/>.</summary>
        public static readonly TestSelection Suite = new TestSelection("suite", "suite", ExcludingNamespaces(NotRuntimeTests));

        /// <summary>
        /// Only the allocation suite, against the mutants of the class <see cref="Catalogue.AllocClass"/>: the
        /// seeded allocation regressions of #72, which no test of behavior can notice.
        /// </summary>
        public static readonly TestSelection Alloc = new TestSelection("alloc", "alloc", "FullyQualifiedName~NOPE.Tests.Suite.Allocation.");

        /// <summary>The selections whose results the catalogue records.</summary>
        public static readonly IReadOnlyList<TestSelection> All = new[] { Suite, Alloc };

        private TestSelection(string field, string name, string filter)
        {
            Field = field;
            Name = name;
            Filter = filter;
        }

        /// <summary>The catalogue field that records the results of this selection; null when nothing is recorded (<see cref="Matching"/>).</summary>
        public string Field { get; }

        /// <summary>Whether the catalogue records the results of this selection, so that a run is compared with them.</summary>
        public bool IsRecorded => Field != null;

        /// <summary>How a run of this selection is named in the output.</summary>
        public string Name { get; }

        /// <summary>The dotnet test filter, or null for every test.</summary>
        public string Filter { get; }

        /// <summary>
        /// Whether this selection runs the mutant: the allocation suite runs the allocation regressions, the
        /// tests of behavior run every other mutant.
        /// </summary>
        public bool Runs(Mutant mutant)
        {
            return (mutant.Class == Catalogue.AllocClass) == (this == Alloc);
        }

        /// <summary>
        /// The tests that match a dotnet test filter, for example one folder of the suite on its own
        /// (FullyQualifiedName~NOPE.Tests.Suite.Laws.), without <see cref="NotRuntimeTests"/>, as <see cref="Suite"/>:
        /// the kit's self-tests and the allocation suite are not tests of the runtime's behavior, so a broad filter must
        /// not count them as kills. The catalogue records no result for it: a run prints the results and compares
        /// nothing. A filter that matches no test fails the run (the unmutated sources must pass at least one test).
        /// </summary>
        public static TestSelection Matching(string filter)
        {
            if (string.IsNullOrWhiteSpace(filter)) throw new ArgumentException("a test filter is needed", nameof(filter));
            var expression = filter.Trim();
            return new TestSelection(null, "tests matching " + expression, "(" + expression + ")&" + ExcludingNamespaces(NotRuntimeTests));
        }

        /// <summary>A dotnet test filter that leaves out the tests in these namespaces and below them.</summary>
        public static string ExcludingNamespaces(IEnumerable<string> namespaces)
        {
            return string.Join("&", namespaces.Select(name => "FullyQualifiedName!~" + name + "."));
        }
    }

    /// <summary>Applies a mutant to a source text.</summary>
    internal static class Patch
    {
        /// <summary>Pre-tokenizes <paramref name="sources"/> through <see cref="CsSource"/> in one batch.</summary>
        public static void Preload(IEnumerable<string> sources)
        {
            CsSource.Preload(sources);
        }

        /// <summary>
        /// Replaces <paramref name="old"/> inside the member anchored by <paramref name="anchor"/> (from the end of
        /// <paramref name="anchor"/> to the end of that member's body, using <c>.github/scripts/cs_source.py</c> for
        /// brace matching), or across the whole file when <paramref name="anchor"/> is empty. Both are matched token
        /// by token outside comments and preprocessor directives, and a match that straddles a comment or directive is
        /// rejected so replacement never deletes trivia. Throws <see cref="PatchException"/> when <paramref name="anchor"/>
        /// is missing or matches more than once, when <paramref name="old"/> is not found inside the anchored member,
        /// when <paramref name="old"/> matches more than once without <paramref name="occurrence"/>, when
        /// <paramref name="occurrence"/> is set on a unique match, or when <paramref name="occurrence"/> is out of range.
        /// </summary>
        public static string Apply(string source, string anchor, string old, string replacement, int? occurrence = null)
        {
            return Apply(source, anchor, old, replacement, out _, occurrence);
        }

        /// <summary>As above; <paramref name="position"/> is the index in <paramref name="source"/> where the replaced text starts.</summary>
        public static string Apply(string source, string anchor, string old, string replacement, out int position, int? occurrence = null)
        {
            if (occurrence.HasValue && occurrence.Value < 1)
            {
                throw new PatchException("occurrence must be 1 or greater, got " + occurrence.Value);
            }

            var analysis = CsSource.Analyze(source);
            if (analysis.Error != null)
            {
                throw new PatchException("cannot tokenize source: " + analysis.Error);
            }

            var codeView = analysis.CodeView;
            var scopeStart = 0;
            var scopeEnd = source.Length;
            var scopedToMember = false;
            if (!string.IsNullOrEmpty(anchor))
            {
                var anchorMatches = FindMatches(TokenRegex(anchor), source, codeView, 0, codeView.Length, out var hadTriviaAnchor);
                if (anchorMatches.Count == 0)
                {
                    throw new PatchException(
                        hadTriviaAnchor
                            ? "anchor spans a comment or preprocessor directive: " + anchor
                            : "anchor not found: " + anchor);
                }

                if (anchorMatches.Count > 1)
                {
                    throw new PatchException("anchor occurs " + anchorMatches.Count + " times in the file (narrow it to one member): " + anchor);
                }

                var anchorMatch = anchorMatches[0];
                var member = FindEnclosingMember(analysis.MemberSpans, anchorMatch.Index, anchorMatch.Index + anchorMatch.Length);
                if (!member.HasValue) throw new PatchException("anchor is not inside a member: " + anchor);
                scopeStart = anchorMatch.Index + anchorMatch.Length;
                scopeEnd = member.Value.End;
                scopedToMember = true;
            }

            var oldRegex = TokenRegex(old);
            var matches = FindMatches(oldRegex, source, codeView, scopeStart, scopeEnd - scopeStart, out var hadTriviaMatch);
            if (matches.Count == 0)
            {
                if (hadTriviaMatch)
                {
                    throw new PatchException("text to replace spans a comment or preprocessor directive: " + old);
                }

                if (scopedToMember)
                {
                    var outside = FindMatches(oldRegex, source, codeView, scopeEnd, codeView.Length - scopeEnd, out _).Count > 0;
                    throw new PatchException(
                        outside
                            ? "text to replace not found inside the anchored member (only outside it): " + old
                            : "text to replace not found inside the anchored member: " + old);
                }

                throw new PatchException("text to replace not found: " + old);
            }

            var where = scopedToMember ? "inside the anchored member" : "in the file";
            Match selected;
            if (!occurrence.HasValue)
            {
                if (matches.Count > 1)
                {
                    throw new PatchException("text to replace occurs " + matches.Count + " times " + where + " (set \"occurrence\" to pick one): " + old);
                }

                selected = matches[0];
            }
            else
            {
                if (occurrence.Value > matches.Count)
                {
                    throw new PatchException("occurrence " + occurrence.Value + " is out of range: text to replace occurs " + matches.Count + " time(s) " + where + ": " + old);
                }

                if (matches.Count == 1)
                {
                    throw new PatchException("occurrence " + occurrence.Value + " is not needed: text to replace occurs only once " + where + " (omit \"occurrence\" so future duplicates are caught): " + old);
                }

                selected = matches[occurrence.Value - 1];
            }

            position = scopeStart + selected.Index;
            var mutated = source.Substring(0, position) + replacement + source.Substring(position + selected.Length);
            if (mutated == source) throw new PatchException("the replacement changes nothing: " + old);
            return mutated;
        }

        private static List<Match> FindMatches(Regex regex, string source, string codeView, int start, int length, out bool hadTriviaMatch)
        {
            var matches = new List<Match>();
            hadTriviaMatch = false;
            var segment = codeView.Substring(start, length);
            var cursor = 0;
            while (cursor <= segment.Length)
            {
                var match = regex.Match(segment, cursor);
                if (!match.Success) break;
                if (MatchesOriginal(source, codeView, start + match.Index, match.Length))
                {
                    matches.Add(match);
                }
                else
                {
                    hadTriviaMatch = true;
                }

                // Resume from match.Index + 1 so neither a discarded trivia-straddling match nor an accepted
                // match can hide an overlapping match (#234 delta review D1, #245 review item 2).
                cursor = match.Index + 1;
            }

            return matches;
        }

        private static bool MatchesOriginal(string source, string codeView, int start, int length)
        {
            return string.CompareOrdinal(source, start, codeView, start, length) == 0;
        }

        private static CsSource.TextSpan? FindEnclosingMember(IReadOnlyList<CsSource.TextSpan> spans, int start, int end)
        {
            CsSource.TextSpan? best = null;
            foreach (var span in spans)
            {
                if (span.Start > start || span.End < end) continue;
                if (!best.HasValue || (span.End - span.Start) < (best.Value.End - best.Value.Start))
                {
                    best = span;
                }
            }

            return best;
        }

        private static Regex TokenRegex(string text)
        {
            var tokens = Regex.Matches(text, @"\w+|[^\w\s]").Select(token => token.Value).ToList();
            if (tokens.Count == 0) throw new PatchException("empty pattern");
            var pattern = string.Join(@"\s*", tokens.Select(Regex.Escape));
            if (Regex.IsMatch(tokens[0], @"^\w", RegexOptions.CultureInvariant)) pattern = @"\b" + pattern;
            var last = tokens[tokens.Count - 1];
            if (Regex.IsMatch(last, @"\w$", RegexOptions.CultureInvariant)) pattern += @"\b";
            return new Regex(pattern, RegexOptions.CultureInvariant);
        }
    }

    internal sealed class PatchException : Exception
    {
        public PatchException(string message)
            : base(message)
        {
        }

        public PatchException()
        {
        }

        public PatchException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
