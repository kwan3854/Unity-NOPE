using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.OrElse(fallbackFunc). Its on-path is the failure: the fallback runs once, with no
    /// argument, and OrElse returns what it returns; a success is returned as it is, and the fallback
    /// is not invoked (behavior-contract.md, section 4). Rules S1 to S4 (section 3).
    /// </summary>
    public sealed class OrElseTests
    {
        private static readonly Result<int, string> FallbackOk = Result<int, string>.Success(9);
        private static readonly Result<int, string> FallbackErr = Result<int, string>.Failure("fallback");

        private static Func<Result<int, string>> Fallback(Trace trace, Result<int, string> returns) => () =>
        {
            trace.Add("fallback");
            return returns;
        };

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void OrElse_S2_OnFailure_RunsTheFallbackOnce_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            Expect.Equal(Err.OrElse(Fallback(trace, FallbackOk)), FallbackOk, "the fallback returns a success");
            Expect.Equal(Err.OrElse(Fallback(trace, FallbackErr)), FallbackErr, "the fallback returns a failure");
            Assert.That(trace.ToString(), Is.EqualTo("[fallback(), fallback()]"), "once per call");
        }

        [Test]
        public void OrElse_S2_S3_OnSuccess_DoesNotRunTheFallback_AndReturnsTheReceiver()
        {
            var trace = new Trace();

            var result = Ok.OrElse(Fallback(trace, FallbackErr));

            Expect.Equal(result, Ok);
            Assert.That(trace.Count, Is.EqualTo(0), "the fallback ran off-path");
        }

        [Test]
        public void OrElse_S4_AnExceptionFromTheFallback_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<Result<int, string>> fallback = () =>
            {
                trace.Add("fallback");
                throw boom;
            };

            Expect.Equal(Run(() => Err.OrElse(fallback)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[fallback()]"));
        }

        [Test]
        public void OrElse_S1_NullFallback_ThrowsNullReferenceOnFailure_AndNothingOnSuccess()
        {
            Func<Result<int, string>> fallback = null;

            var onPath = Run(() => Err.OrElse(fallback));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Ok.OrElse(fallback), Ok);
        }
    }
}
