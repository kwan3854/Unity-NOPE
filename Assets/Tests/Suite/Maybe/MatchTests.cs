using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.Match (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class MatchTests
    {
        [Test]
        public void Match_WithValue_InvokesOnlyOnValueOnceAndReturnsResult()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Match(
                x =>
                {
                    trace.Add("onValue", x);
                    return "Has " + x;
                },
                () =>
                {
                    trace.Add("onNone");
                    return "None";
                });

            Expect.Equal(result, "Has 10");
            Assert.That(trace.ToString(), Is.EqualTo("[onValue(10)]"));
        }

        [Test]
        public void Match_WithNone_InvokesOnlyOnNoneOnceAndReturnsResult()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Match(
                x =>
                {
                    trace.Add("onValue", x);
                    return "Has " + x;
                },
                () =>
                {
                    trace.Add("onNone");
                    return "None";
                });

            Expect.Equal(result, "None");
            Assert.That(trace.ToString(), Is.EqualTo("[onNone()]"));
        }

        [Test]
        public void Match_NullCallback_ThrowsNullReferenceOnlyForActiveBranch()
        {
            Func<int, string> nullOnValue = null;
            Func<string> nullOnNone = null;

            Expect.Equal(Maybe<int>.From(10).Match(x => "Has " + x, nullOnNone), "Has 10");
            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(10).Match(nullOnValue, () => "None"));

            Expect.Equal(Maybe<int>.None.Match(nullOnValue, () => "None"), "None");
            Assert.Throws<NullReferenceException>(() => Maybe<int>.None.Match(x => "Has " + x, nullOnNone));
        }

        [Test]
        public void Match_CallbackThrows_PropagatesSameExceptionInstanceWithoutRunningOtherBranch()
        {
            var valueBoom = new InvalidOperationException("onValue boom");
            var valueTrace = new Trace();
            Func<int, string> throwingOnValue = x =>
            {
                valueTrace.Add("onValue", x);
                throw valueBoom;
            };
            Func<string> recordingOnNone = () =>
            {
                valueTrace.Add("onNone");
                return "None";
            };

            var thrownFromValue = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(10).Match(throwingOnValue, recordingOnNone));
            Assert.That(thrownFromValue, Is.SameAs(valueBoom));
            Assert.That(valueTrace.ToString(), Is.EqualTo("[onValue(10)]"));

            var noneBoom = new InvalidOperationException("onNone boom");
            var noneTrace = new Trace();
            Func<int, string> recordingOnValue = x =>
            {
                noneTrace.Add("onValue", x);
                return "Has " + x;
            };
            Func<string> throwingOnNone = () =>
            {
                noneTrace.Add("onNone");
                throw noneBoom;
            };

            var thrownFromNone = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.Match(recordingOnValue, throwingOnNone));
            Assert.That(thrownFromNone, Is.SameAs(noneBoom));
            Assert.That(noneTrace.ToString(), Is.EqualTo("[onNone()]"));
        }
    }
}
