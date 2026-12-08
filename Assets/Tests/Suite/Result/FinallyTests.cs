using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.Finally: a terminal projection, finalFunc(result). The callback runs in both states, so
    /// both are on-path (behavior-contract.md, section 4) and a null callback throws in both (S1).
    /// </summary>
    public sealed class FinallyTests
    {
        private static string Show(Result<int, string> r) => r.IsSuccess ? "ok:" + r.Value : "failed:" + r.Error;

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Finally_S2_OnSuccess_RunsTheCallbackOnceWithTheReceiver_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            var result = Ok.Finally(r =>
            {
                trace.Add("finalFunc", r);
                return Show(r);
            });

            Assert.That(result, Is.EqualTo("ok:3"));
            Expect.Equal(trace, TraceOf(("finalFunc", Ok)));
        }

        [Test]
        public void Finally_S2_OnFailure_RunsTheCallbackOnceWithTheReceiver_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            var result = Err.Finally(r =>
            {
                trace.Add("finalFunc", r);
                return Show(r);
            });

            Assert.That(result, Is.EqualTo("failed:e1"));
            Expect.Equal(trace, TraceOf(("finalFunc", Err)));
        }

        [Test]
        public void Finally_S4_AnExceptionFromTheCallback_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<Result<int, string>, string> finalFunc = r =>
            {
                trace.Add("finalFunc", r);
                throw boom;
            };

            Expect.Equal(Run(() => Ok.Finally(finalFunc)), Outcome<string>.Threw(boom), "on success");
            Expect.Equal(Run(() => Err.Finally(finalFunc)), Outcome<string>.Threw(boom), "on failure");
            Expect.Equal(trace, TraceOf(("finalFunc", Ok), ("finalFunc", Err)));
        }

        [Test]
        public void Finally_S1_NullCallback_ThrowsNullReferenceInBothStates_BecauseItIsAlwaysInvoked()
        {
            Func<Result<int, string>, string> finalFunc = null;

            foreach (var receiver in new[] { Ok, Err })
            {
                var outcome = Run(() => receiver.Finally(finalFunc));

                Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Threw), Show(receiver));
                Assert.That(outcome.Exception, Is.TypeOf<NullReferenceException>(), Show(receiver));
            }
        }
    }
}
