using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.BindSafe(binder, errorHandler): Bind whose binder is protected (behavior-contract.md,
    /// sections 4 and 5). Everything the binder throws becomes Failure(errorHandler(ex)); a failure the
    /// binder returns is returned unchanged; the handler itself is not protected. Cancellation is
    /// converted too: a declared deviation, #59 (X2).
    /// </summary>
    public sealed class BindSafeTests
    {
        private const string Handled = "handled";

        private static Func<int, Result<string, string>> Binder(Trace trace, Result<string, string> returns) => x =>
        {
            trace.Add("binder", x);
            return returns;
        };

        private static Func<int, Result<string, string>> Throwing(Trace trace, Exception thrown) => x =>
        {
            trace.Add("binder", x);
            throw thrown;
        };

        private static Func<Exception, string> Handler(Trace trace) => e =>
        {
            trace.Add("handler", e);
            return Handled;
        };

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void BindSafe_S2_OnSuccess_RunsTheBinderOnceWithTheValue_AndReturnsWhatItReturns_TheHandlerDoesNotRun()
        {
            var trace = new Trace();

            var result = Ok.BindSafe(Binder(trace, Result<string, string>.Success("b3")), Handler(trace));

            Expect.Equal(result, Result<string, string>.Success("b3"));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void BindSafe_Safe_AFailureFromTheBinder_IsReturnedUnchanged_TheHandlerDoesNotRun()
        {
            var trace = new Trace();

            var result = Ok.BindSafe(Binder(trace, Result<string, string>.Failure("from binder")), Handler(trace));

            Expect.Equal(result, Result<string, string>.Failure("from binder"));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void BindSafe_S2_S3_OnFailure_RunsNeitherCallback_AndKeepsTheError()
        {
            var trace = new Trace();

            var result = Err.BindSafe(Binder(trace, Result<string, string>.Success("b3")), Handler(trace));

            Expect.Equal(result, Result<string, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "a callback ran off-path");
        }

        [Test]
        public void BindSafe_Safe_TheHandlerReceivesTheThrownInstanceOnce_AndItsResultBecomesTheFailure()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();

            var result = Ok.BindSafe(Throwing(trace, boom), Handler(trace));

            Expect.Equal(result, Result<string, string>.Failure(Handled));
            Expect.Equal(trace, TraceOf(("binder", Value), ("handler", boom)));
        }

        [Test]
        public void BindSafe_Safe_ANullBinder_IsConverted_TheHandlerReceivesTheNullReferenceException()
        {
            var trace = new Trace();
            Func<int, Result<string, string>> binder = null;

            var result = Ok.BindSafe(binder, e =>
            {
                trace.Add("handler", e.GetType().Name);
                return Handled;
            });

            Expect.Equal(result, Result<string, string>.Failure(Handled));
            Assert.That(trace.ToString(), Is.EqualTo("[handler(\"NullReferenceException\")]"));
            Expect.Equal(Err.BindSafe(binder, Handler(trace)), Result<string, string>.Failure(Error), "off-path the null binder is not invoked");
            Assert.That(trace.Count, Is.EqualTo(1), "the handler ran off-path");
        }

        [Test]
        public void BindSafe_Safe_AHandlerThatThrows_Propagates()
        {
            var boom = new InvalidOperationException("binder");
            var handlerBoom = new ArgumentException("handler");
            var trace = new Trace();
            Func<Exception, string> handler = e =>
            {
                trace.Add("handler", e);
                throw handlerBoom;
            };

            Expect.Equal(Run(() => Ok.BindSafe(Throwing(trace, boom), handler)), Outcome<Result<string, string>>.Threw(handlerBoom));
            Expect.Equal(trace, TraceOf(("binder", Value), ("handler", boom)));
        }

        [Test]
        public void BindSafe_Safe_ANullHandler_ThrowsOnlyWhenAnExceptionIsHandled()
        {
            var trace = new Trace();
            Func<Exception, string> handler = null;
            var successFromBinder = Result<string, string>.Success("from binder");
            var failureFromBinder = Result<string, string>.Failure("from binder");

            Expect.Equal(Ok.BindSafe(Binder(trace, successFromBinder), handler), successFromBinder, "nothing to handle: the binder returned a success");
            Expect.Equal(Ok.BindSafe(Binder(trace, failureFromBinder), handler), failureFromBinder, "nothing to handle: the binder returned a failure");
            Expect.Equal(Err.BindSafe(Binder(trace, failureFromBinder), handler), Result<string, string>.Failure(Error), "nothing to handle on failure");

            var handling = Run(() => Ok.BindSafe(Throwing(trace, new InvalidOperationException("boom")), handler));

            Assert.That(handling.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(handling.Exception, Is.TypeOf<NullReferenceException>());
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3), binder(3), binder(3)]"));
        }

        [Test]
        public void BindSafe_X2_AThrownCancellation_BecomesAFailure_TheHandlerReceivesTheSameInstance_Issue59()
        {
            // Declared deviation X2 (#59): the Safe family converts cancellation like any other exception.
            var canceled = new OperationCanceledException("canceled by the binder");
            var trace = new Trace();

            var result = Ok.BindSafe(Throwing(trace, canceled), Handler(trace));

            Expect.Equal(result, Result<string, string>.Failure(Handled));
            Expect.Equal(trace, TraceOf(("binder", Value), ("handler", canceled)));
        }
    }
}
