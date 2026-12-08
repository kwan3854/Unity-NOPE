using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.Bind. The synchronous anchors pin the row of the contract table (behavior-contract.md,
    /// section 4) and rules S1 to S4 (section 3); they are the reference that the asynchronous
    /// overloads are compared with.
    /// </summary>
    public sealed class BindTests
    {
        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Bind_S2_OnSuccess_RunsTheBinderOnceWithTheValue_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            var result = Ok.Bind(x =>
            {
                trace.Add("binder", x);
                return Result<string, string>.Success("b" + x);
            });

            Expect.Equal(result, Result<string, string>.Success("b3"));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void Bind_OnSuccess_AFailureFromTheBinder_IsReturnedUnchanged()
        {
            var trace = new Trace();

            var result = Ok.Bind(x =>
            {
                trace.Add("binder", x);
                return Result<string, string>.Failure("from binder");
            });

            Expect.Equal(result, Result<string, string>.Failure("from binder"));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void Bind_S2_S3_OnFailure_DoesNotRunTheBinder_AndKeepsTheError()
        {
            var trace = new Trace();

            var result = Err.Bind(x =>
            {
                trace.Add("binder", x);
                return Result<string, string>.Success("b" + x);
            });

            Expect.Equal(result, Result<string, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "the binder ran off-path");
        }

        [Test]
        public void Bind_S4_AnExceptionFromTheBinder_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<int, Result<int, string>> binder = x =>
            {
                trace.Add("binder", x);
                throw boom;
            };

            Expect.Equal(Run(() => Ok.Bind(binder)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void Bind_S1_NullBinder_ThrowsNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Func<int, Result<int, string>> binder = null;

            var onPath = Run(() => Ok.Bind(binder));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Err.Bind(binder), Err);
        }
    }
}
