using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CSharpFunctionalExtensions;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using Cfe = CSharpFunctionalExtensions;
using Nope = NOPE.Runtime.Core;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// One test per filled row of the guide's block "Passing state without a closure", named after the row. Its
    /// local functions InCfe and InNope hold the row's code as the guide prints it: CFE's call of the first column, with
    /// the context after the function, and NOPE's call of the third, with the state first and a static lambda (and
    /// NOPE's calls in the notes, in InNope and InNopeHeld). So the guide's code compiles, in the argument order it shows,
    /// and runs: on a value and on a failure or None, both give the same outcome.
    /// <see cref="EveryFilledRow_IsTheCodeOfItsOwnTest"/> checks that CFE's call is the body of InCfe, NOPE's call the
    /// body of InNope, and each call of the notes the body of an InNope… function, in the test of that row. The names
    /// func, onValue, onNone and makeError are the guide's placeholders, hence lower case. Both namespaces are imported
    /// for their extension methods; every type is named through an alias.
    /// </summary>
    public class StatePassingRowTests
    {
        private const string SourcePath = "dotnet/migration/Tests/StatePassingRowTests.cs";

        private static readonly Regex CodeSpan = new Regex("`([^`]+)`", RegexOptions.CultureInvariant);

        private sealed class Context
        {
            public int Offset = 100;
            public string Prefix = "ctx:";
            public int Calls;
        }

        [Test]
        public void EveryFilledRow_IsTheCodeOfItsOwnTest()
        {
            var source = Repo.ReadText(SourcePath);
            var rows = Guide.Rows(Guide.Section("state-overloads")).Where(r => r.Cell(1) is "same name" or "renamed to").ToList();
            Assert.That(rows, Is.Not.Empty);
            foreach (var row in rows)
            {
                var names = Regex.Matches(row.Cell(3), @"`StatePassingRowTests\.([A-Za-z_][A-Za-z0-9_]*)`").Select(m => m.Groups[1].Value).ToList();
                Assert.That(names, Has.Count.EqualTo(1), row.Id + ": the notes name no test of StatePassingRowTests, or more than one");
                var name = names[0];

                // The test of this row, not of another one: "s-maybe-toresult-factory" is MaybeToResultFactory.
                Assert.That(name.ToLowerInvariant(), Is.EqualTo(row.Id.Substring("s-".Length).Replace("-", "")), row.Id + ": names the test of another row");
                var method = typeof(StatePassingRowTests).GetMethod(name);
                Assert.That(method != null && method.IsDefined(typeof(TestAttribute), false), Is.True, row.Id + ": no test " + name);

                var bodies = LocalFunctionBodies(TestSource(source, name));
                Assert.That(bodies.TryGetValue("InCfe", out var cfe), Is.True, name + " has no InCfe");
                Assert.That(cfe, Is.EqualTo(row.Name), row.Id + ": CFE's call is not the body of InCfe in " + name);

                var nope = CodeSpan.Matches(row.Cell(2)).Select(m => m.Groups[1].Value).ToList();
                Assert.That(nope, Has.Count.EqualTo(1), row.Id + ": the NOPE column has one call");
                Assert.That(bodies.TryGetValue("InNope", out var nopeBody), Is.True, name + " has no InNope");
                Assert.That(nopeBody, Is.EqualTo(nope[0]), row.Id + ": NOPE's call is not the body of InNope in " + name);

                var nopeBodies = bodies.Where(b => b.Key.StartsWith("InNope", StringComparison.Ordinal)).Select(b => b.Value).ToList();
                foreach (var code in NotesCode(row))
                    Assert.That(nopeBodies, Does.Contain(code), row.Id + ": a call of the notes is not the body of an InNope function in " + name);
            }
        }

        /// <summary>The calls of NOPE in the notes of a row.</summary>
        private static IEnumerable<string> NotesCode(GuideRow row)
        {
            foreach (Match match in CodeSpan.Matches(row.Cell(3)))
            {
                var code = match.Groups[1].Value;
                if (code.StartsWith("result.", StringComparison.Ordinal) || code.StartsWith("maybe.", StringComparison.Ordinal)) yield return code;
            }
        }

        /// <summary>The text of a test of this file, from its declaration to the next test.</summary>
        private static string TestSource(string source, string name)
        {
            var start = source.IndexOf("public void " + name + "()", StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), name + " is not declared in " + SourcePath);
            var end = source.IndexOf("[Test]", start, StringComparison.Ordinal);
            return end < 0 ? source.Substring(start) : source.Substring(start, end - start);
        }

        /// <summary>
        /// The InCfe and InNope… local functions of a test, each with the expression it returns (after "=>" or "return",
        /// up to the ";"), on one line: <c>static T InNope(A a, B b) =&gt; result.Map(context, …);</c> gives
        /// "result.Map(context, …)".
        /// </summary>
        private static Dictionary<string, string> LocalFunctionBodies(string test)
        {
            var bodies = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match match in LocalFunction.Matches(test))
            {
                var name = match.Groups[1].Value;
                Assert.That(bodies.ContainsKey(name), Is.False, "two local functions " + name);
                bodies[name] = Regex.Replace(match.Groups[2].Value, @"\s+", " ").Trim();
            }

            return bodies;
        }

        // static <type> InCfe|InNope…(<parameters without parentheses>) then "=>" or "{ return", the expression, ";".
        private static readonly Regex LocalFunction = new Regex(
            @"static [^\n(]*?\b(InCfe|InNope[A-Za-z]*)\([^)]*\)\s*(?:=>|\{\s*return)\s*(.+?);",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);

        [Test]
        public void ResultMap()
        {
            foreach (var (cfe, nope) in Results())
                Same(InCfe(cfe, new Context()), InNope(nope, new Context()));

            static Cfe.Result<int, string> InCfe(Cfe.Result<int, string> result, Context context) =>
                result.Map(func, context);

            static Nope.Result.Result<int, string> InNope(Nope.Result.Result<int, string> result, Context context) =>
                result.Map(context, static (x, c) => func(x, c));

            static int func(int x, Context c) => x + c.Offset;
        }

        [Test]
        public void ResultMapError()
        {
            foreach (var (cfe, nope) in Results())
                Same(InCfe(cfe, new Context()), InNope(nope, new Context()));

            static Cfe.Result<int, int> InCfe(Cfe.Result<int, string> result, Context context) =>
                result.MapError(func, context);

            static Nope.Result.Result<int, int> InNope(Nope.Result.Result<int, string> result, Context context) =>
                result.MapError(context, static (e, c) => func(e, c));

            // An error of another type than string: CFE maps a string error to its Result<T>.
            static int func(string e, Context c) => e.Length + c.Offset;
        }

        [Test]
        public void MaybeBind()
        {
            foreach (var (cfe, nope) in Maybes())
                Same(InCfe(cfe, new Context()), InNope(nope, new Context()));

            static Cfe.Maybe<int> InCfe(Cfe.Maybe<int> maybe, Context context)
            {
                return maybe.Bind(func, context);

                static Cfe.Maybe<int> func(int x, Context c) => x > 0 ? Cfe.Maybe<int>.From(x + c.Offset) : Cfe.Maybe<int>.None;
            }

            static Nope.Maybe.Maybe<int> InNope(Nope.Maybe.Maybe<int> maybe, Context context)
            {
                return maybe.Bind(context, static (x, c) => func(x, c));

                static Nope.Maybe.Maybe<int> func(int x, Context c) => x > 0 ? Nope.Maybe.Maybe<int>.From(x + c.Offset) : Nope.Maybe.Maybe<int>.None;
            }
        }

        [Test]
        public void MaybeMap()
        {
            foreach (var (cfe, nope) in Maybes())
                Same(InCfe(cfe, new Context()), InNope(nope, new Context()));

            static Cfe.Maybe<int> InCfe(Cfe.Maybe<int> maybe, Context context) =>
                maybe.Map(func, context);

            static Nope.Maybe.Maybe<int> InNope(Nope.Maybe.Maybe<int> maybe, Context context) =>
                maybe.Map(context, static (x, c) => func(x, c));

            static int func(int x, Context c) => x + c.Offset;
        }

        [Test]
        public void MaybeMatch()
        {
            foreach (var (cfe, nope) in Maybes())
                Assert.That(InNope(nope, new Context()), Is.EqualTo(InCfe(cfe, new Context())));

            static string InCfe(Cfe.Maybe<int> maybe, Context context) =>
                maybe.Match(onValue, onNone, context);

            static string InNope(Nope.Maybe.Maybe<int> maybe, Context context) =>
                maybe.Match(context, static (x, c) => onValue(x, c), static c => onNone(c));

            static string onValue(int x, Context c) => c.Prefix + x;

            static string onNone(Context c) => c.Prefix + "none";
        }

        [Test]
        public void MaybeToResultFactory()
        {
            foreach (var (cfe, nope) in Maybes())
            {
                var context = new Context();
                Same(InCfe(cfe, "ctx:none"), InNope(nope, context));
                Assert.That(context.Calls, Is.EqualTo(nope.HasValue ? 0 : 1), "the factory runs only for None");

                // The form of the notes, for a factory already held.
                Same(InCfe(cfe, "held"), InNopeHeld(nope, () => "held"));
            }

            static Cfe.Result<int, string> InCfe(Cfe.Maybe<int> maybe, string error) =>
                maybe.ToResult(() => error);

            static Nope.Result.Result<int, string> InNope(Nope.Maybe.Maybe<int> maybe, Context context) =>
                maybe.ToResultWith(context, static c => makeError(c));

            static Nope.Result.Result<int, string> InNopeHeld(Nope.Maybe.Maybe<int> maybe, Func<string> factory) =>
                maybe.ToResultWith(factory, static f => f());

            static string makeError(Context c)
            {
                c.Calls++;
                return c.Prefix + "none";
            }
        }

        private static (Cfe.Result<int, string> Cfe, Nope.Result.Result<int, string> Nope)[] Results() => new[]
        {
            (Cfe.Result.Success<int, string>(5), Nope.Result.Result<int, string>.Success(5)),
            (Cfe.Result.Failure<int, string>("bad"), Nope.Result.Result<int, string>.Failure("bad")),
        };

        private static (Cfe.Maybe<int> Cfe, Nope.Maybe.Maybe<int> Nope)[] Maybes() => new[]
        {
            (Cfe.Maybe<int>.From(5), Nope.Maybe.Maybe<int>.From(5)),
            (Cfe.Maybe<int>.From(-5), Nope.Maybe.Maybe<int>.From(-5)),
            (Cfe.Maybe<int>.None, Nope.Maybe.Maybe<int>.None),
        };

        private static void Same<T, E>(Cfe.Result<T, E> cfe, Nope.Result.Result<T, E> nope)
        {
            Assert.That(nope.IsSuccess, Is.EqualTo(cfe.IsSuccess));
            if (cfe.IsSuccess)
                Assert.That(nope.Value, Is.EqualTo(cfe.Value));
            else
                Assert.That(nope.Error, Is.EqualTo(cfe.Error));
        }

        private static void Same<T>(Cfe.Maybe<T> cfe, Nope.Maybe.Maybe<T> nope)
        {
            Assert.That(nope.HasValue, Is.EqualTo(cfe.HasValue));
            if (cfe.HasValue)
                Assert.That(nope.Value, Is.EqualTo(cfe.Value));
        }
    }
}
