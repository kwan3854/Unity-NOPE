using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.Match: exactly one of the two callbacks runs, once, with the payload of its state, and
    /// Match returns what it returns (behavior-contract.md, section 4). Rules S1 to S4 (section 3) apply
    /// to each callback on its own path.
    /// </summary>
    public sealed class MatchTests
    {
        private static Func<int, string> OnSuccess(Trace trace) => x =>
        {
            trace.Add("onSuccess", x);
            return "ok:" + x;
        };

        private static Func<string, string> OnFailure(Trace trace) => e =>
        {
            trace.Add("onFailure", e);
            return "failed:" + e;
        };

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Match_S2_OnSuccess_RunsOnlyOnSuccess_OnceWithTheValue_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            var result = Ok.Match(OnSuccess(trace), OnFailure(trace));

            Assert.That(result, Is.EqualTo("ok:3"));
            Assert.That(trace.ToString(), Is.EqualTo("[onSuccess(3)]"));
        }

        [Test]
        public void Match_S2_OnFailure_RunsOnlyOnFailure_OnceWithTheError_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            var result = Err.Match(OnSuccess(trace), OnFailure(trace));

            Assert.That(result, Is.EqualTo("failed:e1"));
            Assert.That(trace.ToString(), Is.EqualTo("[onFailure(\"e1\")]"));
        }

        [Test]
        public void Match_S4_AnExceptionFromEitherCallback_PassesThroughAsTheSameInstance()
        {
            var trace = new Trace();
            var boomSuccess = new InvalidOperationException("onSuccess");
            var boomFailure = new ArgumentException("onFailure");
            Func<int, string> onSuccess = x =>
            {
                trace.Add("onSuccess", x);
                throw boomSuccess;
            };
            Func<string, string> onFailure = e =>
            {
                trace.Add("onFailure", e);
                throw boomFailure;
            };

            Expect.Equal(Run(() => Ok.Match(onSuccess, onFailure)), Outcome<string>.Threw(boomSuccess), "on success");
            Expect.Equal(Run(() => Err.Match(onSuccess, onFailure)), Outcome<string>.Threw(boomFailure), "on failure");
            Assert.That(trace.ToString(), Is.EqualTo("[onSuccess(3), onFailure(\"e1\")]"));
        }

        [Test]
        public void Match_S1_NullCallback_ThrowsNullReferenceOnlyOnItsOwnPath()
        {
            var trace = new Trace();
            Func<int, string> nullOnSuccess = null;
            Func<string, string> nullOnFailure = null;

            var successWithNullOnSuccess = Run(() => Ok.Match(nullOnSuccess, OnFailure(trace)));
            var failureWithNullOnFailure = Run(() => Err.Match(OnSuccess(trace), nullOnFailure));

            Assert.That(successWithNullOnSuccess.Kind, Is.EqualTo(OutcomeKind.Threw), "null onSuccess on a success");
            Assert.That(successWithNullOnSuccess.Exception, Is.TypeOf<NullReferenceException>(), "null onSuccess on a success");
            Assert.That(failureWithNullOnFailure.Kind, Is.EqualTo(OutcomeKind.Threw), "null onFailure on a failure");
            Assert.That(failureWithNullOnFailure.Exception, Is.TypeOf<NullReferenceException>(), "null onFailure on a failure");
            Assert.That(trace.Count, Is.EqualTo(0), "the other callback ran");

            Assert.That(Ok.Match(OnSuccess(trace), nullOnFailure), Is.EqualTo("ok:3"), "null onFailure on a success");
            Assert.That(Err.Match(nullOnSuccess, OnFailure(trace)), Is.EqualTo("failed:e1"), "null onSuccess on a failure");
            Assert.That(trace.ToString(), Is.EqualTo("[onSuccess(3), onFailure(\"e1\")]"));
        }
    }
}
