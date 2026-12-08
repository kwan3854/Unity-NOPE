using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.Finally (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class FinallyTests
    {
        [Test]
        public void Finally_WithValue_InvokesActionOnceWithReceiverAndReturnsReceiver()
        {
            var maybe = Maybe<int>.From(42);
            var trace = new Trace();

            var result = maybe.Finally(m => trace.Add("final", m));

            Expect.Equal(result, maybe);
            Assert.That(trace.ToString(), Is.EqualTo("[final(Some(42))]"));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).Finally(_ => { });
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void Finally_WithNone_InvokesActionOnceWithNoneAndReturnsNone()
        {
            var maybe = Maybe<int>.None;
            var trace = new Trace();

            var result = maybe.Finally(m => trace.Add("final", m));

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[final(None)]"));
        }

        [Test]
        public void Finally_NullAction_ThrowsNullReferenceForBothValueAndNone()
        {
            Action<Maybe<int>> nullAction = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(42).Finally(nullAction));
            Assert.Throws<NullReferenceException>(() => Maybe<int>.None.Finally(nullAction));
        }

        [Test]
        public void Finally_ActionThrows_PropagatesSameExceptionInstance()
        {
            var valueBoom = new InvalidOperationException("finally value boom");
            var valueTrace = new Trace();
            Action<Maybe<int>> valueAction = m =>
            {
                valueTrace.Add("final", m);
                throw valueBoom;
            };

            var thrownFromValue = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(42).Finally(valueAction));
            Assert.That(thrownFromValue, Is.SameAs(valueBoom));
            Assert.That(valueTrace.ToString(), Is.EqualTo("[final(Some(42))]"));

            var noneBoom = new InvalidOperationException("finally none boom");
            var noneTrace = new Trace();
            Action<Maybe<int>> noneAction = m =>
            {
                noneTrace.Add("final", m);
                throw noneBoom;
            };

            var thrownFromNone = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.Finally(noneAction));
            Assert.That(thrownFromNone, Is.SameAs(noneBoom));
            Assert.That(noneTrace.ToString(), Is.EqualTo("[final(None)]"));
        }
    }
}
