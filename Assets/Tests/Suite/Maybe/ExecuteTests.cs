using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.Execute and Maybe.ExecuteNoValue (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class ExecuteTests
    {
        [Test]
        public void Execute_WithValue_InvokesActionOnceWithValueAndReturnsReceiver()
        {
            var maybe = Maybe<int>.From(42);
            var trace = new Trace();

            var result = maybe.Execute(x => trace.Add("action", x));

            Expect.Equal(result, maybe);
            Assert.That(trace.ToString(), Is.EqualTo("[action(42)]"));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).Execute(_ => { });
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void Execute_WithNone_DoesNotInvokeActionAndReturnsNone()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Execute(x => trace.Add("action", x));

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Execute_NullAction_ThrowsNullReferenceOnlyWhenValuePresent()
        {
            Action<int> nullAction = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(42).Execute(nullAction));
            Expect.Equal(Maybe<int>.None.Execute(nullAction), Maybe<int>.None);
        }

        [Test]
        public void Execute_ActionThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("execute boom");
            var trace = new Trace();
            Action<int> action = x =>
            {
                trace.Add("action", x);
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(42).Execute(action));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[action(42)]"));
        }

        [Test]
        public void ExecuteNoValue_WithNone_InvokesActionOnceAndReturnsNone()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.ExecuteNoValue(() => trace.Add("action"));

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[action()]"));
        }

        [Test]
        public void ExecuteNoValue_WithValue_DoesNotInvokeActionAndReturnsReceiver()
        {
            var maybe = Maybe<int>.From(42);
            var trace = new Trace();

            var result = maybe.ExecuteNoValue(() => trace.Add("action"));

            Expect.Equal(result, maybe);
            Assert.That(trace.Count, Is.EqualTo(0));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).ExecuteNoValue(() => { });
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void ExecuteNoValue_NullAction_ThrowsNullReferenceOnlyWhenNone()
        {
            Action nullAction = null;

            Expect.Equal(Maybe<int>.From(42).ExecuteNoValue(nullAction), Maybe<int>.From(42));
            Assert.Throws<NullReferenceException>(() => Maybe<int>.None.ExecuteNoValue(nullAction));
        }

        [Test]
        public void ExecuteNoValue_ActionThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("executeNoValue boom");
            var trace = new Trace();
            Action action = () =>
            {
                trace.Add("action");
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.ExecuteNoValue(action));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[action()]"));
        }
    }
}
