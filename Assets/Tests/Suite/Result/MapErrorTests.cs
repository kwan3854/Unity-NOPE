using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.MapError. Its on-path is the failure: the selector runs on the error, and a success is
    /// passed on. The synchronous anchors pin the row of the contract table (behavior-contract.md,
    /// section 4) and rules S1 to S4 (section 3).
    /// </summary>
    public sealed class MapErrorTests
    {
        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void MapError_S2_OnFailure_RunsTheSelectorOnceWithTheError_AndReturnsFailureOfItsResult()
        {
            var trace = new Trace();

            var result = Err.MapError(e =>
            {
                trace.Add("errorSelector", e);
                return e.Length + 40;
            });

            Expect.Equal(result, Result<int, int>.Failure(42));
            Assert.That(trace.ToString(), Is.EqualTo("[errorSelector(\"e1\")]"));
        }

        [Test]
        public void MapError_S2_S3_OnSuccess_DoesNotRunTheSelector_AndKeepsTheValue()
        {
            var trace = new Trace();

            var result = Ok.MapError(e =>
            {
                trace.Add("errorSelector", e);
                return e.Length + 40;
            });

            Expect.Equal(result, Result<int, int>.Success(Value));
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran off-path");
        }

        [Test]
        public void MapError_S4_AnExceptionFromTheSelector_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<string, int> errorSelector = e =>
            {
                trace.Add("errorSelector", e);
                throw boom;
            };

            Expect.Equal(Run(() => Err.MapError(errorSelector)), Outcome<Result<int, int>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[errorSelector(\"e1\")]"));
        }

        [Test]
        public void MapError_S1_NullSelector_ThrowsNullReferenceOnFailure_AndNothingOnSuccess()
        {
            Func<string, int> errorSelector = null;

            var onPath = Run(() => Err.MapError(errorSelector));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Ok.MapError(errorSelector), Result<int, int>.Success(Value));
        }
    }
}
