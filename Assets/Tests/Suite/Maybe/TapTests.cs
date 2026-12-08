using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.Tap (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class TapTests
    {
        [Test]
        public void Tap_WithValue_InvokesActionOnceWithValueAndReturnsReceiver()
        {
            var maybe = Maybe<int>.From(42);
            var trace = new Trace();

            var result = maybe.Tap(x => trace.Add("action", x));

            Expect.Equal(result, maybe);
            Assert.That(trace.ToString(), Is.EqualTo("[action(42)]"));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).Tap(_ => { });
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void Tap_WithNone_DoesNotInvokeActionAndReturnsNone()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Tap(x => trace.Add("action", x));

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Tap_NullAction_ThrowsNullReferenceOnlyWhenValuePresent()
        {
            Action<int> nullAction = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(42).Tap(nullAction));
            Expect.Equal(Maybe<int>.None.Tap(nullAction), Maybe<int>.None);
        }

        [Test]
        public void Tap_ActionThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("tap boom");
            var trace = new Trace();
            Action<int> action = x =>
            {
                trace.Add("action", x);
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(42).Tap(action));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[action(42)]"));
        }
    }
}
