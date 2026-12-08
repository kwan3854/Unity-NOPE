using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// LINQ query comprehension syntax on <see cref="Maybe{T}"/> (from ... select, from ... where ... select,
    /// two and three from clauses), replacing legacy Maybe_LINQ_Tests.
    /// </summary>
    public sealed class QuerySyntaxTests
    {
        [Test]
        public void QuerySyntax_FromSelect_MatchesMethodSelect()
        {
            var value = Maybe<int>.From(5);
            var trace = new Trace();

            var queryValue =
                from x in value
                select Record(trace, "select", x, x * 2);

            var methodValue = value.Select(x => x * 2);

            Expect.Equal(queryValue, Maybe<int>.From(10));
            Expect.Equal(queryValue, methodValue);
            Assert.That(trace.ToString(), Is.EqualTo("[select(5)]"));

            var noneTrace = new Trace();
            var queryNone =
                from x in Maybe<int>.None
                select Record(noneTrace, "select", x, x * 2);

            Expect.Equal(queryNone, Maybe<int>.None);
            Expect.Equal(queryNone, Maybe<int>.None.Select(x => x * 2));
            Assert.That(noneTrace.Count, Is.EqualTo(0));

            var queryNull =
                from x in value
                select (string)null;

            Expect.Equal(queryNull, Maybe<string>.None, "X4 (#62): null projection becomes None");
        }

        [Test]
        public void QuerySyntax_FromWhereSelect_MatchesMethodWhereThenSelect()
        {
            var passing = Maybe<int>.From(5);
            var passTrace = new Trace();

            var queryPass =
                from x in passing
                where Record(passTrace, "where", x, x > 0)
                select Record(passTrace, "select", x, x * 2);

            Expect.Equal(queryPass, Maybe<int>.From(10));
            Expect.Equal(queryPass, passing.Where(x => x > 0).Select(x => x * 2));
            Assert.That(passTrace.ToString(), Is.EqualTo("[where(5), select(5)]"));

            var failing = Maybe<int>.From(-5);
            var failTrace = new Trace();

            var queryFail =
                from x in failing
                where Record(failTrace, "where", x, x > 0)
                select Record(failTrace, "select", x, x * 2);

            Expect.Equal(queryFail, Maybe<int>.None);
            Expect.Equal(queryFail, failing.Where(x => x > 0).Select(x => x * 2));
            Assert.That(failTrace.ToString(), Is.EqualTo("[where(-5)]"), "select must not run when where rejects");

            var noneTrace = new Trace();
            var queryNone =
                from x in Maybe<int>.None
                where Record(noneTrace, "where", x, x > 0)
                select Record(noneTrace, "select", x, x * 2);

            Expect.Equal(queryNone, Maybe<int>.None);
            Assert.That(noneTrace.Count, Is.EqualTo(0));
        }

        [Test]
        public void QuerySyntax_TwoFromClauses_MatchesMethodSelectMany()
        {
            var first = Maybe<int>.From(3);
            var second = Maybe<int>.From(4);
            var trace = new Trace();

            var queryBoth =
                from x in first
                from y in Record(trace, "second", x, second)
                select Record(trace, "select", (x, y), x * 10 + y);

            var methodBoth = first.SelectMany(_ => second, (x, y) => x * 10 + y);

            Expect.Equal(queryBoth, Maybe<int>.From(34));
            Expect.Equal(queryBoth, methodBoth);
            Assert.That(trace.ToString(), Is.EqualTo("[second(3), select((3, 4))]"));

            // Second clause depends on first value
            var queryDependent =
                from x in first
                from y in Maybe<string>.From("n" + x)
                select x + ":" + y;
            Expect.Equal(queryDependent, first.SelectMany(x => Maybe<string>.From("n" + x), (x, y) => x + ":" + y));

            // Second clause None
            var secondNoneTrace = new Trace();
            var querySecondNone =
                from x in first
                from y in Record(secondNoneTrace, "second", x, Maybe<int>.None)
                select Record(secondNoneTrace, "select", (x, y), x + y);

            Expect.Equal(querySecondNone, Maybe<int>.None);
            Assert.That(secondNoneTrace.ToString(), Is.EqualTo("[second(3)]"));

            // First clause None
            var firstNoneTrace = new Trace();
            var queryFirstNone =
                from x in Maybe<int>.None
                from y in Record(firstNoneTrace, "second", x, second)
                select Record(firstNoneTrace, "select", (x, y), x + y);

            Expect.Equal(queryFirstNone, Maybe<int>.None);
            Assert.That(firstNoneTrace.Count, Is.EqualTo(0));
        }

        [Test]
        public void QuerySyntax_ThreeFromClauses_MatchesNestedSelectMany()
        {
            var a = Maybe<int>.From(2);
            var b = Maybe<int>.From(3);
            var c = Maybe<int>.From(5);
            var trace = new Trace();

            var queryAll =
                from x in a
                from y in Record(trace, "b", x, b)
                from z in Record(trace, "c", (x, y), c)
                select Record(trace, "select", (x, y, z), x * 100 + y * 10 + z);

            var methodAll = a
                .SelectMany(_ => b, (x, y) => (x, y))
                .SelectMany(_ => c, (xy, z) => xy.x * 100 + xy.y * 10 + z);

            Expect.Equal(queryAll, Maybe<int>.From(235));
            Expect.Equal(queryAll, methodAll);
            Assert.That(trace.ToString(), Is.EqualTo("[b(2), c((2, 3)), select((2, 3, 5))]"));

            // Third clause is None
            var thirdNoneTrace = new Trace();
            var queryThirdNone =
                from x in a
                from y in Record(thirdNoneTrace, "b", x, b)
                from z in Record(thirdNoneTrace, "c", (x, y), Maybe<int>.None)
                select Record(thirdNoneTrace, "select", (x, y, z), x + y + z);

            Expect.Equal(queryThirdNone, Maybe<int>.None);
            Assert.That(thirdNoneTrace.ToString(), Is.EqualTo("[b(2), c((2, 3))]"));

            // Second clause is None: third clause must not run
            var secondNoneTrace = new Trace();
            var querySecondNone =
                from x in a
                from y in Record(secondNoneTrace, "b", x, Maybe<int>.None)
                from z in Record(secondNoneTrace, "c", (x, y), c)
                select Record(secondNoneTrace, "select", (x, y, z), x + y + z);

            Expect.Equal(querySecondNone, Maybe<int>.None);
            Assert.That(secondNoneTrace.ToString(), Is.EqualTo("[b(2)]"));

            // First clause is None: neither second nor third runs
            var firstNoneTrace = new Trace();
            var queryFirstNone =
                from x in Maybe<int>.None
                from y in Record(firstNoneTrace, "b", x, b)
                from z in Record(firstNoneTrace, "c", (x, y), c)
                select Record(firstNoneTrace, "select", (x, y, z), x + y + z);

            Expect.Equal(queryFirstNone, Maybe<int>.None);
            Assert.That(firstNoneTrace.Count, Is.EqualTo(0));
        }

        [Test]
        public void QuerySyntax_CombinedFromAndWhereClauses_MatchesMethodChain()
        {
            var first = Maybe<int>.From(4);
            var second = Maybe<int>.From(6);

            var queryMatched =
                from x in first
                where x % 2 == 0
                from y in second
                where x + y == 10
                select x + "+" + y;

            var methodMatched = first
                .Where(x => x % 2 == 0)
                .SelectMany(_ => second, (x, y) => (x, y))
                .Where(pair => pair.x + pair.y == 10)
                .Select(pair => pair.x + "+" + pair.y);

            Expect.Equal(queryMatched, Maybe<string>.From("4+6"));
            Expect.Equal(queryMatched, methodMatched);

            var queryFilteredOut =
                from x in first
                where x % 2 == 0
                from y in second
                where x + y == 99
                select x + "+" + y;

            Expect.Equal(queryFilteredOut, Maybe<string>.None);
        }

        private static TResult Record<TArg, TResult>(Trace trace, string name, TArg argument, TResult result)
        {
            trace.Add(name, argument);
            return result;
        }
    }
}
