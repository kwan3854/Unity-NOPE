using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.Ensure. The synchronous anchors pin the row of the contract table (behavior-contract.md,
    /// section 4): on a success the predicate decides between the receiver and Failure(error); a
    /// failure keeps its own error, not the error argument. Rules S1 to S4 (section 3).
    /// </summary>
    public sealed class EnsureTests
    {
        private const string EnsureError = "not ensured";

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Ensure_S2_OnSuccess_PredicateTrue_RunsItOnceWithTheValue_AndReturnsTheReceiver()
        {
            var trace = new Trace();

            var result = Ok.Ensure(x =>
            {
                trace.Add("predicate", x);
                return true;
            }, EnsureError);

            Expect.Equal(result, Ok);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3)]"));
        }

        [Test]
        public void Ensure_S2_OnSuccess_PredicateFalse_RunsItOnceWithTheValue_AndReturnsFailureOfTheErrorArgument()
        {
            var trace = new Trace();

            var result = Ok.Ensure(x =>
            {
                trace.Add("predicate", x);
                return false;
            }, EnsureError);

            Expect.Equal(result, Result<int, string>.Failure(EnsureError));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3)]"));
        }

        [Test]
        public void Ensure_S2_S3_OnFailure_DoesNotRunThePredicate_AndKeepsItsOwnError_NotTheErrorArgument()
        {
            var trace = new Trace();

            var result = Err.Ensure(x =>
            {
                trace.Add("predicate", x);
                return false;
            }, EnsureError);

            Expect.Equal(result, Result<int, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "the predicate ran off-path");
        }

        [Test]
        public void Ensure_S4_AnExceptionFromThePredicate_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<int, bool> predicate = x =>
            {
                trace.Add("predicate", x);
                throw boom;
            };

            Expect.Equal(Run(() => Ok.Ensure(predicate, EnsureError)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3)]"));
        }

        [Test]
        public void Ensure_S1_NullPredicate_ThrowsNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Func<int, bool> predicate = null;

            var onPath = Run(() => Ok.Ensure(predicate, EnsureError));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Err.Ensure(predicate, EnsureError), Err);
        }
    }
}
