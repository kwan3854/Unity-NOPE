using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.Bind (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class BindTests
    {
        [Test]
        public void Bind_WithValue_BinderReturnsValue_ReturnsBinderResultAndInvokesOnce()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Bind(x =>
            {
                trace.Add("binder", x);
                return Maybe<string>.From("Number " + x);
            });

            Expect.Equal(result, Maybe<string>.From("Number 10"));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(10)]"));
        }

        [Test]
        public void Bind_WithValue_BinderReturnsNone_ReturnsNoneAndInvokesOnce()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Bind(x =>
            {
                trace.Add("binder", x);
                return Maybe<string>.None;
            });

            Expect.Equal(result, Maybe<string>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[binder(10)]"));
        }

        [Test]
        public void Bind_WithNone_ReturnsNoneAndDoesNotInvokeBinder()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Bind(x =>
            {
                trace.Add("binder", x);
                return Maybe<string>.From("Number " + x);
            });

            Expect.Equal(result, Maybe<string>.None);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Bind_NullBinder_ThrowsNullReferenceOnlyWhenValuePresent()
        {
            Func<int, Maybe<string>> nullBinder = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(10).Bind(nullBinder));
            Expect.Equal(Maybe<int>.None.Bind(nullBinder), Maybe<string>.None);
        }

        [Test]
        public void Bind_BinderThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("bind boom");
            var trace = new Trace();
            Func<int, Maybe<string>> binder = x =>
            {
                trace.Add("binder", x);
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(10).Bind(binder));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(10)]"));
        }
    }
}
