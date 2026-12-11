using System;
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
    /// One test per filled row of the guide's block "Passing state without a closure": CFE's call of the row, with the
    /// context after the function, and NOPE's call of the row, with the state first and a static lambda, on a value and
    /// on a failure or None, give the same outcome. Both namespaces are imported for their extension methods; every
    /// type is named through an alias.
    /// </summary>
    public class StatePassingRowTests
    {
        private sealed class Context
        {
            public int Offset = 100;
            public string Prefix = "ctx:";
            public int Calls;
        }

        private static int Add(int x, Context c) => x + c.Offset;

        // An error of another type than string: CFE maps a string error to its Result<T>.
        private static int Code(string e, Context c) => e.Length + c.Offset;

        private static string MakeError(Context c)
        {
            c.Calls++;
            return c.Prefix + "none";
        }

        [Test]
        public void EveryFilledRow_NamesItsTestHere()
        {
            var rows = Guide.Rows(Guide.Section("state-overloads")).Where(r => r.Cell(1) is "same name" or "renamed to").ToList();
            Assert.That(rows, Is.Not.Empty);
            foreach (var row in rows)
            {
                var names = Regex.Matches(row.Cell(3), @"`StatePassingRowTests\.([A-Za-z_][A-Za-z0-9_]*)`").Select(m => m.Groups[1].Value).ToList();
                Assert.That(names, Has.Count.EqualTo(1), row.Id + ": the notes name no test of StatePassingRowTests");
                var method = typeof(StatePassingRowTests).GetMethod(names[0]);
                Assert.That(method != null && method.IsDefined(typeof(TestAttribute), false), Is.True, row.Id + ": no test " + names[0]);
            }
        }

        [Test]
        public void ResultMap()
        {
            var context = new Context();
            foreach (var (cfe, nope) in Results())
                Same(cfe.Map(Add, context), nope.Map(context, static (x, c) => Add(x, c)));
        }

        [Test]
        public void ResultMapError()
        {
            var context = new Context();
            foreach (var (cfe, nope) in Results())
                Same(cfe.MapError(Code, context), nope.MapError(context, static (e, c) => Code(e, c)));
        }

        [Test]
        public void MaybeBind()
        {
            var context = new Context();
            static Cfe.Maybe<int> CfeBinder(int x, Context c) => x > 0 ? Cfe.Maybe<int>.From(x + c.Offset) : Cfe.Maybe<int>.None;
            static Nope.Maybe.Maybe<int> NopeBinder(int x, Context c) => x > 0 ? Nope.Maybe.Maybe<int>.From(x + c.Offset) : Nope.Maybe.Maybe<int>.None;
            foreach (var (cfe, nope) in Maybes())
                Same(cfe.Bind(CfeBinder, context), nope.Bind(context, static (x, c) => NopeBinder(x, c)));
        }

        [Test]
        public void MaybeMap()
        {
            var context = new Context();
            foreach (var (cfe, nope) in Maybes())
                Same(cfe.Map(Add, context), nope.Map(context, static (x, c) => Add(x, c)));
        }

        [Test]
        public void MaybeMatch()
        {
            var context = new Context();
            static string OnValue(int x, Context c) => c.Prefix + x;
            static string OnNone(Context c) => c.Prefix + "none";
            foreach (var (cfe, nope) in Maybes())
            {
                Assert.That(
                    nope.Match(context, static (x, c) => OnValue(x, c), static c => OnNone(c)),
                    Is.EqualTo(cfe.Match(OnValue, OnNone, context)));
            }
        }

        [Test]
        public void MaybeToResultFactory()
        {
            foreach (var (cfe, nope) in Maybes())
            {
                var cfeContext = new Context();
                var nopeContext = new Context();
                Same(cfe.ToResult(() => MakeError(cfeContext)), nope.ToResultWith(nopeContext, static c => MakeError(c)));
                Assert.That(nopeContext.Calls, Is.EqualTo(cfeContext.Calls), "the factory runs only for None, in both");
                Assert.That(nopeContext.Calls, Is.EqualTo(cfe.HasNoValue ? 1 : 0));

                // The form for a factory already held.
                Func<string> factory = () => "held";
                Same(cfe.ToResult(factory), nope.ToResultWith(factory, static f => f()));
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
