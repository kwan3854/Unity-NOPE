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

        /// <summary>What the mutated code belongs to: <see cref="Catalogue.Runtime"/> (the field is absent) or <see cref="Catalogue.Analyzers"/>.</summary>
        public string Target { get; set; } = Catalogue.Runtime;

        /// <summary>Text that selects the overload; empty means the start of the file.</summary>
        public string Anchor { get; set; }

        public string Old { get; set; }

        public string New { get; set; }

        public string Description { get; set; }

        /// <summary>Where a mutant that is not one of the 72 of the audit comes from; null for those 72.</summary>
        public string Added { get; set; }

        /// <summary>
        /// The recorded result per test selection that runs the mutant ("suite" and "legacy", or "alloc" for a
        /// mutant of the class <see cref="Catalogue.AllocClass"/>): killed, survived or racy.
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

        private static readonly string[] KnownTargets = { Runtime, Analyzers };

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
            return mutant.Target == Analyzers ? AnalyzersRoot : Root;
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
                mutant.Class = Required(element, "class", mutant.Id);
                mutant.File = Required(element, "file", mutant.Id);
                mutant.Region = Required(element, "region", mutant.Id);
                mutant.Anchor = Required(element, "anchor", mutant.Id);
                mutant.Old = Required(element, "old", mutant.Id);
                mutant.New = Required(element, "new", mutant.Id);
                mutant.Description = Required(element, "description", mutant.Id);
                if (element.TryGetProperty("added", out var added)) mutant.Added = added.GetString();
                if (element.TryGetProperty("target", out var target))
                {
                    mutant.Target = target.GetString();
                    if (!KnownTargets.Contains(mutant.Target)) throw new InvalidDataException(mutant.Id + ": \"target\" is \"" + mutant.Target + "\"; expected " + string.Join(" or ", KnownTargets) + ".");
                    if (mutant.Target == Analyzers && mutant.Region != "none") throw new InvalidDataException(mutant.Id + ": the analyzers have no build regions; \"region\" must be none.");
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

        /// <summary>Every test in dotnet/tests/NOPE.Tests (the suite and the legacy tests) except <see cref="NotRuntimeTests"/>.</summary>
        public static readonly TestSelection Suite = new TestSelection("suite", "suite", ExcludingNamespaces(NotRuntimeTests));

        /// <summary>Only the legacy tests (Assets/Tests/MaybeTests, and Assets/Tests/ResultTests in revisions before #65), as the audit ran them.</summary>
        public static readonly TestSelection Legacy = new TestSelection("legacy", "legacy", "FullyQualifiedName!~NOPE.Tests.Suite");

        /// <summary>
        /// Only the allocation suite, against the mutants of the class <see cref="Catalogue.AllocClass"/>: the
        /// seeded allocation regressions of #72, which no test of behavior can notice.
        /// </summary>
        public static readonly TestSelection Alloc = new TestSelection("alloc", "alloc", "FullyQualifiedName~NOPE.Tests.Suite.Allocation.");

        /// <summary>The selections whose results the catalogue records.</summary>
        public static readonly IReadOnlyList<TestSelection> All = new[] { Suite, Legacy, Alloc };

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
        /// <summary>
        /// Replaces the first occurrence of <paramref name="old"/> after the first occurrence of
        /// <paramref name="anchor"/>. Both are matched token by token, so whitespace and line breaks do
        /// not matter. Throws <see cref="PatchException"/> when either is not found: a mutant that no
        /// longer applies must not be counted as a survivor.
        /// </summary>
        public static string Apply(string source, string anchor, string old, string replacement)
        {
            return Apply(source, anchor, old, replacement, out _);
        }

        /// <summary>As above; <paramref name="position"/> is the index in <paramref name="source"/> where the replaced text starts.</summary>
        public static string Apply(string source, string anchor, string old, string replacement, out int position)
        {
            var start = 0;
            if (!string.IsNullOrEmpty(anchor))
            {
                var anchorMatch = TokenRegex(anchor).Match(source);
                if (!anchorMatch.Success) throw new PatchException("anchor not found: " + anchor);
                start = anchorMatch.Index + anchorMatch.Length;
            }

            var match = TokenRegex(old).Match(source, start);
            if (!match.Success) throw new PatchException("text to replace not found after the anchor: " + old);
            position = match.Index;
            var mutated = source.Substring(0, match.Index) + replacement + source.Substring(match.Index + match.Length);
            if (mutated == source) throw new PatchException("the replacement changes nothing: " + old);
            return mutated;
        }

        private static Regex TokenRegex(string text)
        {
            var tokens = Regex.Matches(text, @"\w+|[^\w\s]").Select(token => Regex.Escape(token.Value));
            return new Regex(string.Join(@"\s*", tokens), RegexOptions.CultureInvariant);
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
