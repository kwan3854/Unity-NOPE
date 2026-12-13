using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// What a project with nullable enabled sees of the annotations of #107: the warnings it gets, and the ones it does not.
    /// The code below is compiled against NOPE.Runtime (UniTask flavor, as built) at C# 9 with nullable enabled, on the
    /// compiler of this project: Roslyn 3.8, 4.3 (Unity 2022.3 and 6000.0) and 5.6 (Unity 7). A line ending in
    /// <c>// expect CSxxxx</c> must have exactly those nullable warnings, and every other line none. The cases follow the
    /// acceptance list of #107 and the table in Documentation~/getting-started.md ("Nullable reference types"):
    /// <list type="bullet">
    /// <item><c>Maybe&lt;T&gt;.From</c>, the implicit conversion and <c>Or</c> take a <c>T?</c>; <c>Value</c> is a
    /// <c>T</c>, so it flows as non-null.</item>
    /// <item><c>TryGetValue</c>, <c>TryGetError</c> and <c>TryGetAlive</c> say <c>[MaybeNullWhen(false)]</c>: the out
    /// value is non-null where the call returned true.</item>
    /// <item><c>GetValueOrDefault()</c> returns <c>T?</c>; with a non-null default it returns a non-null value. The async
    /// <c>GetValueOrDefault</c> of a <c>UniTask&lt;Maybe&lt;T&gt;&gt;</c> (or <c>Awaitable</c>) returns a task of <c>T?</c>
    /// even with a non-null default: <c>[NotNullIfNotNull]</c> cannot reach a task's type argument, and one overload serves
    /// both forms. Awaiting the <c>Maybe</c> first and calling the synchronous one gives a non-null value.</item>
    /// <item><c>Deconstruct</c> gives <c>T?</c> and <c>E?</c>: the absent side is default.</item>
    /// <item><c>Success</c>, <c>Failure</c> and <c>Ensure</c> take <c>T</c> and <c>E</c>: null is a warning for a
    /// non-null type argument, and accepted for <c>string?</c>. Where <c>E</c> is inferred, Roslyn 4 and later infer
    /// <c>string?</c> from the null and report the receiver instead (CS8620 for CS8625).</item>
    /// <item>The implicit conversions to <c>Result&lt;T, E&gt;</c> take <c>T</c> and <c>E</c>: a null converted through
    /// them warns CS8604 on all three compilers, for a maybe-null value and for the null literal alike (the null reaches the
    /// operator's parameter as an argument). The cases use fresh parameters: a value that has already been reported is not
    /// null to the compiler from then on.</item>
    /// <item><c>Value</c> and <c>Error</c> stay <c>T</c> and <c>E</c>: no check after <c>IsSuccess</c> is needed, and
    /// <c>default(Result&lt;T, E&gt;)</c> is not caught (U-2 of docs/design/05-unity-semantics.md).</item>
    /// </list>
    /// </summary>
    [TestFixture]
    public class NullableConsumerTests
    {
        // "CS8620>=4": only on Roslyn 4 and later; "CS8625<4": only before Roslyn 4.
        private static readonly Regex Marker = new Regex(@"//\s*expect((?:\s+CS\d{4}(?:<\d|>=\d)?)+)\s*$", RegexOptions.CultureInvariant);

        private static readonly Regex Id = new Regex(@"^(CS\d{4})(?:(<|>=)(\d))?$", RegexOptions.CultureInvariant);

        private const string Source = @"using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;

public sealed class Save
{
    public int Level;
}

public static class Consumer
{
    public static int FromAnything(string? name)
    {
        var maybe = Maybe<string>.From(name);
        Maybe<string> converted = name;
        if (maybe.HasValue && converted.HasValue) return maybe.Value.Length + converted.Value.Length;
        return maybe.Or((string?)null).HasValue ? 1 : 0;
    }

    public static int TryGetValue(Maybe<string> maybe)
    {
        if (maybe.TryGetValue(out var value)) return value.Length;
        return value.Length; // expect CS8602
    }

    public static int TryGetValueAndError(Result<string, string> result)
    {
        if (result.TryGetValue(out var value)) return value.Length;
        if (result.TryGetError(out var error)) return error.Length;
        return value.Length + error.Length; // expect CS8602 CS8602
    }

    public static int TryGetAlive(Maybe<string> maybe)
    {
        if (maybe.TryGetAlive(out var value)) return value.Length;
        return value.Length; // expect CS8602
    }

    public static int GetValueOrDefault(Maybe<string> maybe, Result<string, int> result)
    {
        var none = maybe.GetValueOrDefault();
        var some = maybe.GetValueOrDefault(""none"");
        var value = result.GetValueOrDefault();
        var fallback = result.GetValueOrDefault(""none"");
        var count = some.Length + fallback.Length;
        count += none.Length; // expect CS8602
        return count + value.Length; // expect CS8602
    }

    public static async UniTask<int> GetValueOrDefaultAsync(UniTask<Maybe<string>> first, UniTask<Maybe<string>> second)
    {
        var fromTask = await first.GetValueOrDefault(""none"");
        var awaited = (await second).GetValueOrDefault(""none"");
        return awaited.Length + fromTask.Length; // expect CS8602
    }

    public static int Deconstruct(Result<string, string> result, Maybe<string> maybe)
    {
        var (isSuccess, value, error) = result;
        var (hasValue, item) = maybe;
        if (isSuccess) return value.Length; // expect CS8602
        if (hasValue) return item.Length; // expect CS8602
        return error.Length; // expect CS8602
    }

    public static int ValueAndError(Result<string, string> result)
    {
        return result.IsSuccess ? result.Value.Length : result.Error.Length;
    }

    public static void Factories(string? name)
    {
        var success = Result<string, string>.Success(null); // expect CS8625
        var failure = Result<string, string>.Failure(null); // expect CS8625
        var fromVariable = Result<string, string>.Success(name); // expect CS8604
        var nullable = Result<string?, string>.Success(null);
        var ensured = success.Ensure<string, string>(text => text.Length > 0, null); // expect CS8625
        var inferred = success.Ensure(text => text.Length > 0, null); // expect CS8625<4 CS8620>=4
    }

    public static void Conversions(string? value, string? error, string? either)
    {
        Result<string, int> success = value; // expect CS8604
        Result<int, string> failure = error; // expect CS8604
        Result<string, int> nullSuccess = null; // expect CS8604
        Result<int, string> nullFailure = null; // expect CS8604
        Result<string?, int> nullable = either;
    }

    public static Maybe<string> Map(Maybe<string> maybe)
    {
        var lengths = maybe.Map(text => text.Length);
        var nullable = maybe.Map(text => (string?)null);
        return maybe.Map<string, string>(text => null); // expect CS8603
    }

    public static int Match(Result<string, string> result)
    {
        return result.Match(value => value.Length, error => error.Length);
    }

    public static Result<Save, NopeError> Json(string? json)
    {
        var error = new NopeError(NopeErrorKind.EmptyJson, null);
        var message = error.Message.Length;
        return NopeJson.FromJson<Save>(json);
    }

    public static Maybe<string> Find(IDictionary<string, string> names, IEnumerable<string?> maybeNull)
    {
        var first = maybeNull.TryFirst();
        if (first.HasValue) return first.Value.Length > 0 ? Maybe<string>.None : default; // expect CS8602
        return names.TryFind(""key"");
    }
}
";

        [Test]
        public void Consumer_WithNullableEnabled_GetsTheIntendedWarnings()
        {
            var tree = CSharpSyntaxTree.ParseText(Source, new CSharpParseOptions(LanguageVersion.CSharp9), "Consumer.cs");
            var compilation = CSharpCompilation.Create("Game", new[] { tree },
                References.All.Add(References.ModuleDoubles),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

            var diagnostics = compilation.GetDiagnostics();
            var errors = diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(AnalyzerCase.Invariant).ToList();
            Assert.That(errors, Is.Empty, "The consumer does not compile");

            var actual = diagnostics.Where(IsNullable)
                .Select(diagnostic => Line(diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.Id))
                .OrderBy(line => line, StringComparer.Ordinal)
                .ToList();
            TestContext.Out.WriteLine(string.Join("\n", diagnostics.Where(IsNullable).Select(AnalyzerCase.Invariant)));

            Assert.That(actual, Is.EqualTo(Expected()), "Nullable warnings (line: id)");
        }

        [Test]
        public void Consumer_WithoutNullable_GetsNoWarning()
        {
            // A 1.x project that has not enabled nullable sees nothing of the annotations. CS8632 is the code's own string?
            // outside a nullable context, which such a project does not write.
            var tree = CSharpSyntaxTree.ParseText(Source, new CSharpParseOptions(LanguageVersion.CSharp9), "Consumer.cs");
            var compilation = CSharpCompilation.Create("Game", new[] { tree },
                References.All.Add(References.ModuleDoubles), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var problems = compilation.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error || (IsNullable(diagnostic) && diagnostic.Id != "CS8632"))
                .Select(AnalyzerCase.Invariant)
                .ToList();

            Assert.That(problems, Is.Empty);
        }

        private static bool IsNullable(Diagnostic diagnostic)
        {
            return diagnostic.Severity == DiagnosticSeverity.Warning
                && (diagnostic.Id.StartsWith("CS86", StringComparison.Ordinal) || diagnostic.Id.StartsWith("CS87", StringComparison.Ordinal));
        }

        private static List<string> Expected()
        {
            var lines = Source.Split('\n');
            var expected = new List<string>();
            for (var index = 0; index < lines.Length; index++)
            {
                var match = Marker.Match(lines[index].TrimEnd('\r'));
                if (!match.Success) continue;
                foreach (var marker in match.Groups[1].Value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var id = Id.Match(marker);
                    if (id.Groups[2].Success)
                    {
                        var version = int.Parse(id.Groups[3].Value, CultureInfo.InvariantCulture);
                        var below = id.Groups[2].Value == "<";
                        if (below != (Roslyn < version)) continue;
                    }

                    expected.Add(Line(index + 1, id.Groups[1].Value));
                }
            }

            return expected.OrderBy(line => line, StringComparer.Ordinal).ToList();
        }

        // The major version of the compiler under test: 3, 4 or 5.
        private static int Roslyn => typeof(CSharpCompilation).Assembly.GetName().Version.Major;

        private static string Line(int line, string id)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:D3}: {1}", line, id);
        }
    }
}
