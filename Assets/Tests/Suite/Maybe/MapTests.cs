using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.Map (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class MapTests
    {
        [Test]
        public void Map_WithValue_TransformsValueAndInvokesSelectorOnce()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Map(x =>
            {
                trace.Add("selector", x);
                return x * 2;
            });

            Expect.Equal(result, Maybe<int>.From(20));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(10)]"));

            var toZero = Maybe<int>.From(5).Map(x => x - 5);
            Expect.Equal(toZero, Maybe<int>.From(0));
        }

        [Test]
        public void Map_WithNone_ReturnsNoneAndDoesNotInvokeSelector()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Map(x =>
            {
                trace.Add("selector", x);
                return x * 2;
            });

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Map_SelectorReturnsNull_ProducesNone_X4_Issue62()
        {
            var trace = new Trace();

            var fromRef = Maybe<int>.From(10).Map(x =>
            {
                trace.Add("selector", x);
                return (string)null;
            });

            Expect.Equal(fromRef, Maybe<string>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[selector(10)]"));

            var fromNullable = Maybe<int>.From(10).Map(_ => (int?)null);
            Expect.Equal(fromNullable, Maybe<int?>.None);
        }

        [Test]
        public void Map_NullSelector_ThrowsNullReferenceOnlyWhenValuePresent()
        {
            Func<int, string> nullSelector = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(10).Map(nullSelector));
            Expect.Equal(Maybe<int>.None.Map(nullSelector), Maybe<string>.None);
        }

        [Test]
        public void Map_SelectorThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("map boom");
            var trace = new Trace();
            Func<int, string> selector = x =>
            {
                trace.Add("selector", x);
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(10).Map(selector));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(10)]"));
        }
    }
}
