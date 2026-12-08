using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.MapSafe(selector, errorHandler): Map whose selector is protected (behavior-contract.md,
    /// sections 4 and 5). Everything the selector throws becomes Failure(errorHandler(ex)); the
    /// handler itself is not protected. Cancellation is converted too: a declared deviation, #59 (X2).
    /// </summary>
    public sealed class MapSafeTests
    {
        private const string Handled = "handled";

        private static Func<int, int> Selector(Trace trace) => x =>
        {
            trace.Add("selector", x);
            return x * 2 + 1;
        };

        private static Func<int, int> Throwing(Trace trace, Exception thrown) => x =>
        {
            trace.Add("selector", x);
            throw thrown;
        };

        private static Func<Exception, string> Handler(Trace trace) => e =>
        {
            trace.Add("handler", e);
            return Handled;
        };

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void MapSafe_S2_OnSuccess_RunsTheSelectorOnceWithTheValue_AndReturnsSuccessOfItsResult_TheHandlerDoesNotRun()
        {
            var trace = new Trace();

            var result = Ok.MapSafe(Selector(trace), Handler(trace));

            Expect.Equal(result, Result<int, string>.Success(7));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(3)]"));
        }

        [Test]
        public void MapSafe_S2_S3_OnFailure_RunsNeitherCallback_AndKeepsTheError()
        {
            var trace = new Trace();

            var result = Err.MapSafe(Selector(trace), Handler(trace));

            Expect.Equal(result, Result<int, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "a callback ran off-path");
        }

        [Test]
        public void MapSafe_Safe_TheHandlerReceivesTheThrownInstanceOnce_AndItsResultBecomesTheFailure()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();

            var result = Ok.MapSafe(Throwing(trace, boom), Handler(trace));

            Expect.Equal(result, Result<int, string>.Failure(Handled));
            Expect.Equal(trace, TraceOf(("selector", Value), ("handler", boom)));
        }

        [Test]
        public void MapSafe_Safe_ANullSelector_IsConverted_TheHandlerReceivesTheNullReferenceException()
        {
            var trace = new Trace();
            Func<int, int> selector = null;

            var result = Ok.MapSafe(selector, e =>
            {
                trace.Add("handler", e.GetType().Name);
                return Handled;
            });

            Expect.Equal(result, Result<int, string>.Failure(Handled));
            Assert.That(trace.ToString(), Is.EqualTo("[handler(\"NullReferenceException\")]"));
            Expect.Equal(Err.MapSafe(selector, Handler(trace)), Err, "off-path the null selector is not invoked");
            Assert.That(trace.Count, Is.EqualTo(1), "the handler ran off-path");
        }

        [Test]
        public void MapSafe_Safe_AHandlerThatThrows_Propagates()
        {
            var boom = new InvalidOperationException("selector");
            var handlerBoom = new ArgumentException("handler");
            var trace = new Trace();
            Func<Exception, string> handler = e =>
            {
                trace.Add("handler", e);
                throw handlerBoom;
            };

            Expect.Equal(Run(() => Ok.MapSafe(Throwing(trace, boom), handler)), Outcome<Result<int, string>>.Threw(handlerBoom));
            Expect.Equal(trace, TraceOf(("selector", Value), ("handler", boom)));
        }

        [Test]
        public void MapSafe_Safe_ANullHandler_ThrowsOnlyWhenAnExceptionIsHandled()
        {
            var trace = new Trace();
            Func<Exception, string> handler = null;

            Expect.Equal(Ok.MapSafe(Selector(trace), handler), Result<int, string>.Success(7), "nothing to handle on success");
            Expect.Equal(Err.MapSafe(Selector(trace), handler), Err, "nothing to handle on failure");

            var handling = Run(() => Ok.MapSafe(Throwing(trace, new InvalidOperationException("boom")), handler));

            Assert.That(handling.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(handling.Exception, Is.TypeOf<NullReferenceException>());
            Assert.That(trace.ToString(), Is.EqualTo("[selector(3), selector(3)]"));
        }

        [Test]
        public void MapSafe_X2_AThrownCancellation_BecomesAFailure_TheHandlerReceivesTheSameInstance_Issue59()
        {
            // Declared deviation X2 (#59): the Safe family converts cancellation like any other exception.
            var canceled = new OperationCanceledException("canceled by the selector");
            var trace = new Trace();

            var result = Ok.MapSafe(Throwing(trace, canceled), Handler(trace));

            Expect.Equal(result, Result<int, string>.Failure(Handled));
            Expect.Equal(trace, TraceOf(("selector", Value), ("handler", canceled)));
        }
    }
}
