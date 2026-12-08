using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.TapSafe(Action&lt;T&gt;, errorHandler) and TapSafe(Action, errorHandler): Tap whose action is
    /// protected (behavior-contract.md, sections 4 and 5). Everything the action throws becomes
    /// Failure(errorHandler(ex)); the handler itself is not protected. Cancellation is converted too:
    /// a declared deviation, #59 (X2).
    /// </summary>
    public sealed class TapSafeTests
    {
        private const string Handled = "handled";

        private static Action<int> Recording(Trace trace) => x => trace.Add("action", x);

        private static Action<int> Throwing(Trace trace, Exception thrown) => x =>
        {
            trace.Add("action", x);
            throw thrown;
        };

        private static Action ParameterlessRecording(Trace trace) => () => trace.Add("action");

        private static Action ParameterlessThrowing(Trace trace, Exception thrown) => () =>
        {
            trace.Add("action");
            throw thrown;
        };

        private static Func<Exception, string> Handler(Trace trace) => e =>
        {
            trace.Add("handler", e);
            return Handled;
        };

        private static Func<Exception, string> HandlerOfTypeName(Trace trace) => e =>
        {
            trace.Add("handler", e.GetType().Name);
            return Handled;
        };

        // ---- synchronous anchors: TapSafe(Action<T>, errorHandler) -------------------------------

        [Test]
        public void TapSafe_S2_OnSuccess_RunsTheActionOnceWithTheValue_AndReturnsTheReceiver_TheHandlerDoesNotRun()
        {
            var trace = new Trace();

            var result = Ok.TapSafe(Recording(trace), Handler(trace));

            Expect.Equal(result, Ok);
            Assert.That(trace.ToString(), Is.EqualTo("[action(3)]"));
        }

        [Test]
        public void TapSafe_S2_S3_OnFailure_RunsNeitherCallback_AndReturnsTheReceiverWithItsError()
        {
            var trace = new Trace();

            var result = Err.TapSafe(Recording(trace), Handler(trace));

            Expect.Equal(result, Result<int, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "a callback ran off-path");
        }

        [Test]
        public void TapSafe_Safe_TheHandlerReceivesTheThrownInstanceOnce_AndItsResultBecomesTheFailure()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();

            var result = Ok.TapSafe(Throwing(trace, boom), Handler(trace));

            Expect.Equal(result, Result<int, string>.Failure(Handled));
            Expect.Equal(trace, TraceOf(("action", Value), ("handler", boom)));
        }

        [Test]
        public void TapSafe_Safe_ANullAction_IsConvertedOnSuccess_AndNotInvokedOnFailure()
        {
            var trace = new Trace();
            Action<int> action = null;

            Expect.Equal(Ok.TapSafe(action, HandlerOfTypeName(trace)), Result<int, string>.Failure(Handled));
            Expect.Equal(Err.TapSafe(action, HandlerOfTypeName(trace)), Err);
            Assert.That(trace.ToString(), Is.EqualTo("[handler(\"NullReferenceException\")]"));
        }

        [Test]
        public void TapSafe_Safe_AHandlerThatThrows_Propagates()
        {
            var boom = new InvalidOperationException("action");
            var handlerBoom = new ArgumentException("handler");
            var trace = new Trace();
            Func<Exception, string> handler = e =>
            {
                trace.Add("handler", e);
                throw handlerBoom;
            };

            Expect.Equal(Run(() => Ok.TapSafe(Throwing(trace, boom), handler)), Outcome<Result<int, string>>.Threw(handlerBoom));
            Expect.Equal(trace, TraceOf(("action", Value), ("handler", boom)));
        }

        [Test]
        public void TapSafe_Safe_ANullHandler_ThrowsOnlyWhenAnExceptionIsHandled()
        {
            var trace = new Trace();
            Func<Exception, string> handler = null;

            Expect.Equal(Ok.TapSafe(Recording(trace), handler), Ok, "nothing to handle on success");
            Expect.Equal(Err.TapSafe(Recording(trace), handler), Err, "nothing to handle on failure");

            var handling = Run(() => Ok.TapSafe(Throwing(trace, new InvalidOperationException("boom")), handler));

            Assert.That(handling.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(handling.Exception, Is.TypeOf<NullReferenceException>());
            Assert.That(trace.ToString(), Is.EqualTo("[action(3), action(3)]"));
        }

        [Test]
        public void TapSafe_X2_AThrownCancellation_BecomesAFailure_TheHandlerReceivesTheSameInstance_Issue59()
        {
            // Declared deviation X2 (#59): the Safe family converts cancellation like any other exception.
            var canceled = new OperationCanceledException("canceled by the action");
            var trace = new Trace();

            var result = Ok.TapSafe(Throwing(trace, canceled), Handler(trace));

            Expect.Equal(result, Result<int, string>.Failure(Handled));
            Expect.Equal(trace, TraceOf(("action", Value), ("handler", canceled)));
        }

        // ---- synchronous anchors: TapSafe(Action, errorHandler) ----------------------------------

        [Test]
        public void TapSafe_ParameterlessAction_S2_OnSuccess_RunsTheActionOnce_AndReturnsTheReceiver_TheHandlerDoesNotRun()
        {
            var trace = new Trace();

            var result = Ok.TapSafe(ParameterlessRecording(trace), Handler(trace));

            Expect.Equal(result, Ok);
            Assert.That(trace.ToString(), Is.EqualTo("[action()]"));
        }

        [Test]
        public void TapSafe_ParameterlessAction_S2_S3_OnFailure_RunsNeitherCallback_AndReturnsTheReceiverWithItsError()
        {
            var trace = new Trace();

            var result = Err.TapSafe(ParameterlessRecording(trace), Handler(trace));

            Expect.Equal(result, Result<int, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "a callback ran off-path");
        }

        [Test]
        public void TapSafe_ParameterlessAction_Safe_TheHandlerReceivesTheThrownInstanceOnce_AndItsResultBecomesTheFailure()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();

            var result = Ok.TapSafe(ParameterlessThrowing(trace, boom), Handler(trace));

            Expect.Equal(result, Result<int, string>.Failure(Handled));
            var expected = new Trace();
            expected.Add("action");
            expected.Add("handler", boom);
            Expect.Equal(trace, expected);
        }

        [Test]
        public void TapSafe_ParameterlessAction_Safe_ANullAction_IsConvertedOnSuccess_AndNotInvokedOnFailure()
        {
            var trace = new Trace();
            Action action = null;

            Expect.Equal(Ok.TapSafe(action, HandlerOfTypeName(trace)), Result<int, string>.Failure(Handled));
            Expect.Equal(Err.TapSafe(action, HandlerOfTypeName(trace)), Err);
            Assert.That(trace.ToString(), Is.EqualTo("[handler(\"NullReferenceException\")]"));
        }

        [Test]
        public void TapSafe_ParameterlessAction_Safe_AHandlerThatThrows_Propagates()
        {
            var boom = new InvalidOperationException("action");
            var handlerBoom = new ArgumentException("handler");
            var trace = new Trace();
            Func<Exception, string> handler = e =>
            {
                trace.Add("handler", e);
                throw handlerBoom;
            };

            Expect.Equal(Run(() => Ok.TapSafe(ParameterlessThrowing(trace, boom), handler)), Outcome<Result<int, string>>.Threw(handlerBoom));
            var expected = new Trace();
            expected.Add("action");
            expected.Add("handler", boom);
            Expect.Equal(trace, expected);
        }

        [Test]
        public void TapSafe_ParameterlessAction_Safe_ANullHandler_ThrowsOnlyWhenAnExceptionIsHandled()
        {
            var trace = new Trace();
            Func<Exception, string> handler = null;

            Expect.Equal(Ok.TapSafe(ParameterlessRecording(trace), handler), Ok, "nothing to handle on success");
            Expect.Equal(Err.TapSafe(ParameterlessRecording(trace), handler), Err, "nothing to handle on failure");

            var handling = Run(() => Ok.TapSafe(ParameterlessThrowing(trace, new InvalidOperationException("boom")), handler));

            Assert.That(handling.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(handling.Exception, Is.TypeOf<NullReferenceException>());
            Assert.That(trace.ToString(), Is.EqualTo("[action(), action()]"));
        }

        [Test]
        public void TapSafe_ParameterlessAction_X2_AThrownCancellation_BecomesAFailure_TheHandlerReceivesTheSameInstance_Issue59()
        {
            // Declared deviation X2 (#59): the Safe family converts cancellation like any other exception.
            var canceled = new OperationCanceledException("canceled by the action");
            var trace = new Trace();

            var result = Ok.TapSafe(ParameterlessThrowing(trace, canceled), Handler(trace));

            Expect.Equal(result, Result<int, string>.Failure(Handled));
            var expected = new Trace();
            expected.Add("action");
            expected.Add("handler", canceled);
            Expect.Equal(trace, expected);
        }
    }
}
