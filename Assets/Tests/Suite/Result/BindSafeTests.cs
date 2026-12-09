using System;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_AWAITABLE
using UnityEngine;
#endif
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

#if NOPE_UNITASK || NOPE_AWAITABLE
        /// <summary>Success(0) makes the binder return a failure, which BindSafe returns unchanged.</summary>
        private static readonly Result<int, string>[] BindReceivers = { Ok, Result<int, string>.Success(0), Err, default };

        private static Result<int, string> Bound(int x) => x > 0 ? Result<int, string>.Success(x * 2 + 1) : Result<int, string>.Failure("bound " + x);
#endif

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        private static UniTask<Result<int, string>> Completed(Result<int, string> result) => ManualUniTask<Result<int, string>>.Completed(result);

        [Test]
        public void BindSafe_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            // ErrorOf names a cancellation by its token: the UniTask flavor hands the handler a new instance (X7, #78).
            UniTaskEquivalence.Unary<Result<int, string>, int, Result<int, string>, Result<int, string>>(
                "Result.BindSafe", BindReceivers, Bound,
                (r, f) => r.BindSafe(f, ErrorOf),
                (r, f) => r.BindSafe(f, ErrorOf),
                (r, f) => r.BindSafe(f, ErrorOf),
                (r, f) => r.BindSafe(f, ErrorOf));
        }

        [Test]
        public void BindSafe_UniTask_A5_EachInputTaskIsAwaitedOnce_TheBindersTaskOnlyOnSuccess()
        {
            var bound = Result<int, string>.Success(10);

            UniTaskRules.CallbackTaskAwaitedOnce("BindSafe(Result, async binder), success", bound, true, binder => Ok.BindSafe(x => binder(), ErrorOf), bound);
            UniTaskRules.CallbackTaskAwaitedOnce("BindSafe(Result, async binder), failure", bound, false, binder => Err.BindSafe(x => binder(), ErrorOf), Err);
            UniTaskRules.ReceiverAwaitedOnce("BindSafe(UniTask<Result>, binder), success", Ok, t => t.BindSafe(x => bound, ErrorOf), bound);
            UniTaskRules.ReceiverAwaitedOnce("BindSafe(UniTask<Result>, binder), failure", Err, t => t.BindSafe(x => bound, ErrorOf), Err);
            UniTaskRules.BothAwaitedOnce("BindSafe(UniTask<Result>, async binder), success", Ok, bound, true, (t, binder) => t.BindSafe(x => binder(), ErrorOf), bound);
            UniTaskRules.BothAwaitedOnce("BindSafe(UniTask<Result>, async binder), failure", Err, bound, false, (t, binder) => t.BindSafe(x => binder(), ErrorOf), Err);
        }

        [Test]
        public void BindSafe_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in BindReceivers)
            {
                var expected = receiver.BindSafe(x => Bound(x), ErrorOf);
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("BindSafe(Result, async binder)" + text,
                    () => receiver.BindSafe(x => Completed(Bound(x)), ErrorOf), expected);
                UniTaskRules.CompletesSynchronously("BindSafe(UniTask<Result>, binder)" + text,
                    () => Completed(receiver).BindSafe(x => Bound(x), ErrorOf), expected);
                UniTaskRules.CompletesSynchronously("BindSafe(UniTask<Result>, async binder)" + text,
                    () => Completed(receiver).BindSafe(x => Completed(Bound(x)), ErrorOf), expected);
            }
        }

        [Test]
        public void BindSafe_UniTask_X2_ACancellationOfTheBinder_BecomesAFailure_TheTaskIsNotCanceled_Issue59()
        {
            // Declared deviation X2 (#59): A4 lets a cancellation propagate; the Safe family hands it to the handler.
            var token = CancelTokens.Create("BindSafe X2 token");
            var thrown = new OperationCanceledException(token);
            Func<int, Result<int, string>> binder = x => throw thrown;
            Func<int, UniTask<Result<int, string>>> asyncBinder = x => throw thrown;
            var pending = new ManualUniTask<Result<int, string>>();
            var pending2 = new ManualUniTask<Result<int, string>>();

            void Converted(string overload, Func<Func<Exception, string>, UniTask<Result<int, string>>> call, Action release = null)
            {
                UniTaskRules.IsACancellationWithTheToken(UniTaskRules.SeenByTheHandler(overload, call, release), token, overload);
            }

            Converted("BindSafe(Result, async binder whose task is canceled)", h => Ok.BindSafe(x => ManualUniTask<Result<int, string>>.Canceled(token), h));
            Converted("BindSafe(Result, async binder whose pending task is canceled)", h => Ok.BindSafe(x => pending.Task, h), () => pending.SetCanceled(token));
            Converted("BindSafe(Result, async binder that throws it)", h => Ok.BindSafe(asyncBinder, h));
            Converted("BindSafe(UniTask<Result>, binder that throws it)", h => Completed(Ok).BindSafe(binder, h));
            Converted("BindSafe(UniTask<Result>, async binder whose task is canceled)", h => Completed(Ok).BindSafe(x => ManualUniTask<Result<int, string>>.Canceled(token), h));
            Converted("BindSafe(UniTask<Result>, async binder whose pending task is canceled)", h => Completed(Ok).BindSafe(x => pending2.Task, h), () => pending2.SetCanceled(token));
            Converted("BindSafe(UniTask<Result>, async binder that throws it)", h => Completed(Ok).BindSafe(asyncBinder, h));
        }

        [Test]
        public void BindSafe_UniTask_X7_TheHandlerReceivesANewInstance_WhenTheAsyncBinderThrowsBeforeReturningItsTask_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("BindSafe X7 token");
            Func<int, Result<int, string>> binder = x => throw thrown;
            Func<int, UniTask<Result<int, string>>> asyncBinder = x => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();
            var binderTask = new ManualUniTask<Result<int, string>>();

            // The async binder throws before it returns its task: BindSafe runs it in an async lambda that ends before it
            // suspends, so the handler receives a new instance with the same token, whatever the state of the receiver.
            UniTaskRules.IsANewInstanceWithTheSameToken(
                UniTaskRules.SeenByTheHandler("BindSafe(Result, async binder)", h => Ok.BindSafe(asyncBinder, h)), thrown, "BindSafe(Result, async binder)");
            UniTaskRules.IsANewInstanceWithTheSameToken(
                UniTaskRules.SeenByTheHandler("BindSafe(completed UniTask<Result>, async binder)", h => Completed(Ok).BindSafe(asyncBinder, h)), thrown, "BindSafe(completed UniTask<Result>, async binder)");
            UniTaskRules.IsANewInstanceWithTheSameToken(
                UniTaskRules.SeenByTheHandler("BindSafe(pending UniTask<Result>, async binder)", h => receiver.Task.BindSafe(asyncBinder, h), () => receiver.SetResult(Ok)), thrown, "BindSafe(pending UniTask<Result>, async binder)");

            // A synchronous binder, and a binder task that fails after a suspension: the thrown instance.
            Assert.That(UniTaskRules.SeenByTheHandler("BindSafe(completed UniTask<Result>, binder)", h => Completed(Ok).BindSafe(binder, h)), Is.SameAs(thrown),
                "BindSafe(completed UniTask<Result>, binder)");
            Assert.That(UniTaskRules.SeenByTheHandler("BindSafe(pending UniTask<Result>, binder)", h => receiver2.Task.BindSafe(binder, h), () => receiver2.SetResult(Ok)), Is.SameAs(thrown),
                "BindSafe(pending UniTask<Result>, binder)");
            Assert.That(UniTaskRules.SeenByTheHandler("BindSafe(Result, async binder whose pending task fails)", h => Ok.BindSafe(x => binderTask.Task, h), () => binderTask.SetException(thrown)), Is.SameAs(thrown),
                "BindSafe(Result, async binder whose pending task fails)");
        }

        [Test]
        public void BindSafe_UniTask_Safe_AHandlerThatThrows_FaultsTheReturnedTask()
        {
            var boom = new InvalidOperationException("binder");
            var handlerBoom = new ArgumentException("handler");
            Func<int, Result<int, string>> binder = x => throw boom;
            Func<int, UniTask<Result<int, string>>> asyncBinder = x => throw boom;
            Func<Exception, string> handler = e => throw handlerBoom;
            var faulted = Outcome<Result<int, string>>.Faulted(handlerBoom);

            Expect.Equal(UniTaskProbe.Observe(() => Ok.BindSafe(asyncBinder, handler)).Outcome, faulted, "BindSafe(Result, async binder)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).BindSafe(binder, handler)).Outcome, faulted, "BindSafe(UniTask<Result>, binder)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).BindSafe(asyncBinder, handler)).Outcome, faulted, "BindSafe(UniTask<Result>, async binder)");
        }

        [Test]
        public void BindSafe_UniTask_Safe_ANullHandler_FaultsTheTaskOnlyWhenAnExceptionIsHandled()
        {
            Func<Exception, string> handler = null;
            Func<int, Result<int, string>> binder = x => throw new InvalidOperationException("binder");
            Func<int, UniTask<Result<int, string>>> asyncBinder = x => throw new InvalidOperationException("binder");

            Expect.Equal(UniTaskProbe.Observe(() => Ok.BindSafe(x => Completed(Result<int, string>.Success(7)), handler)).Outcome,
                Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(7)), "nothing to handle");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).BindSafe(binder, handler)).Outcome, Outcome<Result<int, string>>.OfValue(Err), "off-path");

            foreach (var outcome in new[]
                     {
                         UniTaskProbe.Observe(() => Ok.BindSafe(asyncBinder, handler)).Outcome,
                         UniTaskProbe.Observe(() => Completed(Ok).BindSafe(binder, handler)).Outcome,
                         UniTaskProbe.Observe(() => Completed(Ok).BindSafe(asyncBinder, handler)).Outcome,
                     })
            {
                Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "a faulted task, not a synchronous throw (A1)");
                Assert.That(outcome.Exception, Is.TypeOf<NullReferenceException>());
            }
        }

        [Test]
        public void BindSafe_UniTask_Safe_ANullBinder_IsConverted_OnSuccessOnly()
        {
            Func<int, Result<int, string>> binder = null;
            Func<int, UniTask<Result<int, string>>> asyncBinder = null;
            Func<Exception, string> typeName = e => e.GetType().Name;
            var converted = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("NullReferenceException"));
            var offPath = Outcome<Result<int, string>>.OfValue(Err);

            Expect.Equal(UniTaskProbe.Observe(() => Ok.BindSafe(asyncBinder, typeName)).Outcome, converted, "BindSafe(Result, async binder)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).BindSafe(binder, typeName)).Outcome, converted, "BindSafe(UniTask<Result>, binder)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).BindSafe(asyncBinder, typeName)).Outcome, converted, "BindSafe(UniTask<Result>, async binder)");
            Expect.Equal(UniTaskProbe.Observe(() => Err.BindSafe(asyncBinder, typeName)).Outcome, offPath, "BindSafe(Result, async binder), failure");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).BindSafe(binder, typeName)).Outcome, offPath, "BindSafe(UniTask<Result>, binder), failure");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).BindSafe(asyncBinder, typeName)).Outcome, offPath, "BindSafe(UniTask<Result>, async binder), failure");
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable ---------------------------------------------------------------------------

        [Test]
        public void BindSafe_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, Result<int, string>, Result<int, string>>(
                "Result.BindSafe", BindReceivers, Bound,
                (r, f) => r.BindSafe(f, ErrorOf),
                (r, f) => r.BindSafe(f, ErrorOf),
                (r, f) => r.BindSafe(f, ErrorOf),
                (r, f) => r.BindSafe(f, ErrorOf));
        }

        [Test]
        public void BindSafe_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheBindersTaskOnlyOnSuccess()
        {
            var bound = Result<int, string>.Success(10);

            AwaitableRules.CallbackTaskAwaitedOnce("BindSafe(Result, async binder), success", bound, true, binder => Ok.BindSafe(x => binder(), ErrorOf), bound);
            AwaitableRules.CallbackTaskAwaitedOnce("BindSafe(Result, async binder), failure", bound, false, binder => Err.BindSafe(x => binder(), ErrorOf), Err);
            AwaitableRules.ReceiverAwaitedOnce("BindSafe(Awaitable<Result>, binder), success", Ok, t => t.BindSafe(x => bound, ErrorOf), bound);
            AwaitableRules.ReceiverAwaitedOnce("BindSafe(Awaitable<Result>, binder), failure", Err, t => t.BindSafe(x => bound, ErrorOf), Err);
            AwaitableRules.BothAwaitedOnce("BindSafe(Awaitable<Result>, async binder), success", Ok, bound, true, (t, binder) => t.BindSafe(x => binder(), ErrorOf), bound);
            AwaitableRules.BothAwaitedOnce("BindSafe(Awaitable<Result>, async binder), failure", Err, bound, false, (t, binder) => t.BindSafe(x => binder(), ErrorOf), Err);
        }

        [Test]
        public void BindSafe_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in BindReceivers)
            {
                var expected = receiver.BindSafe(x => Bound(x), ErrorOf);
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("BindSafe(Result, async binder)" + text,
                    () => receiver.BindSafe(x => AwaitableRules.Completed(Bound(x)), ErrorOf), expected);
                AwaitableRules.CompletesSynchronously("BindSafe(Awaitable<Result>, binder)" + text,
                    () => AwaitableRules.Completed(receiver).BindSafe(x => Bound(x), ErrorOf), expected);
                AwaitableRules.CompletesSynchronously("BindSafe(Awaitable<Result>, async binder)" + text,
                    () => AwaitableRules.Completed(receiver).BindSafe(x => AwaitableRules.Completed(Bound(x)), ErrorOf), expected);
            }
        }

        [Test]
        public void BindSafe_Awaitable_X2_ACancellationOfTheBinder_BecomesAFailure_TheTaskIsNotCanceled_Issue59()
        {
            // Declared deviation X2 (#59): A4 lets a cancellation propagate; the Safe family hands it to the handler.
            var token = CancelTokens.Create("BindSafe X2 token");
            var thrown = new OperationCanceledException(token);
            Func<int, Result<int, string>> binder = x => throw thrown;
            Func<int, Awaitable<Result<int, string>>> asyncBinder = x => throw thrown;
            var pending = new ManualAwaitable<Result<int, string>>();
            var pending2 = new ManualAwaitable<Result<int, string>>();

            void Converted(string overload, Func<Func<Exception, string>, Awaitable<Result<int, string>>> call, Action release = null)
            {
                AwaitableRules.IsACancellationWithTheToken(AwaitableRules.SeenByTheHandler(overload, call, release), token, overload);
            }

            Converted("BindSafe(Result, async binder whose task is canceled)", h => Ok.BindSafe(x => ManualAwaitable<Result<int, string>>.Canceled(token), h));
            Converted("BindSafe(Result, async binder whose pending task is canceled)", h => Ok.BindSafe(x => pending.Task, h), () => pending.SetCanceled(token));
            Converted("BindSafe(Result, async binder that throws it)", h => Ok.BindSafe(asyncBinder, h));
            Converted("BindSafe(Awaitable<Result>, binder that throws it)", h => AwaitableRules.Completed(Ok).BindSafe(binder, h));
            Converted("BindSafe(Awaitable<Result>, async binder whose task is canceled)", h => AwaitableRules.Completed(Ok).BindSafe(x => ManualAwaitable<Result<int, string>>.Canceled(token), h));
            Converted("BindSafe(Awaitable<Result>, async binder whose pending task is canceled)", h => AwaitableRules.Completed(Ok).BindSafe(x => pending2.Task, h), () => pending2.SetCanceled(token));
            Converted("BindSafe(Awaitable<Result>, async binder that throws it)", h => AwaitableRules.Completed(Ok).BindSafe(asyncBinder, h));
        }

        [Test]
        public void BindSafe_Awaitable_X7_TheHandlerReceivesTheThrownInstance_WhateverTheReceiver_Issue78()
        {
            // X7 does not apply to Awaitable: an async Awaitable method keeps the thrown OperationCanceledException instance
            // even when it ends before suspending, so the handler receives the thrown instance in every case (#78).
            var thrown = AwaitableRules.Cancellation("BindSafe X7 token");
            Func<int, Result<int, string>> binder = x => throw thrown;
            Func<int, Awaitable<Result<int, string>>> asyncBinder = x => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();
            var binderTask = new ManualAwaitable<Result<int, string>>();

            Assert.That(AwaitableRules.SeenByTheHandler("BindSafe(Result, async binder)", h => Ok.BindSafe(asyncBinder, h)), Is.SameAs(thrown),
                "BindSafe(Result, async binder)");
            Assert.That(AwaitableRules.SeenByTheHandler("BindSafe(completed Awaitable<Result>, async binder)", h => AwaitableRules.Completed(Ok).BindSafe(asyncBinder, h)), Is.SameAs(thrown),
                "BindSafe(completed Awaitable<Result>, async binder)");
            Assert.That(AwaitableRules.SeenByTheHandler("BindSafe(pending Awaitable<Result>, async binder)", h => receiver.Task.BindSafe(asyncBinder, h), () => receiver.SetResult(Ok)), Is.SameAs(thrown),
                "BindSafe(pending Awaitable<Result>, async binder)");
            Assert.That(AwaitableRules.SeenByTheHandler("BindSafe(completed Awaitable<Result>, binder)", h => AwaitableRules.Completed(Ok).BindSafe(binder, h)), Is.SameAs(thrown),
                "BindSafe(completed Awaitable<Result>, binder)");
            Assert.That(AwaitableRules.SeenByTheHandler("BindSafe(pending Awaitable<Result>, binder)", h => receiver2.Task.BindSafe(binder, h), () => receiver2.SetResult(Ok)), Is.SameAs(thrown),
                "BindSafe(pending Awaitable<Result>, binder)");
            Assert.That(AwaitableRules.SeenByTheHandler("BindSafe(Result, async binder whose pending task fails)", h => Ok.BindSafe(x => binderTask.Task, h), () => binderTask.SetException(thrown)), Is.SameAs(thrown),
                "BindSafe(Result, async binder whose pending task fails)");
        }

        [Test]
        public void BindSafe_Awaitable_Safe_AHandlerThatThrows_FaultsTheReturnedTask()
        {
            var boom = new InvalidOperationException("binder");
            var handlerBoom = new ArgumentException("handler");
            Func<int, Result<int, string>> binder = x => throw boom;
            Func<int, Awaitable<Result<int, string>>> asyncBinder = x => throw boom;
            Func<Exception, string> handler = e => throw handlerBoom;
            var faulted = Outcome<Result<int, string>>.Faulted(handlerBoom);

            Expect.Equal(AwaitableProbe.Observe(() => Ok.BindSafe(asyncBinder, handler)).Outcome, faulted, "BindSafe(Result, async binder)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).BindSafe(binder, handler)).Outcome, faulted, "BindSafe(Awaitable<Result>, binder)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).BindSafe(asyncBinder, handler)).Outcome, faulted, "BindSafe(Awaitable<Result>, async binder)");
        }

        [Test]
        public void BindSafe_Awaitable_Safe_ANullHandler_FaultsTheTaskOnlyWhenAnExceptionIsHandled()
        {
            Func<Exception, string> handler = null;
            Func<int, Result<int, string>> binder = x => throw new InvalidOperationException("binder");
            Func<int, Awaitable<Result<int, string>>> asyncBinder = x => throw new InvalidOperationException("binder");

            Expect.Equal(AwaitableProbe.Observe(() => Ok.BindSafe(x => AwaitableRules.Completed(Result<int, string>.Success(7)), handler)).Outcome,
                Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(7)), "nothing to handle");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).BindSafe(binder, handler)).Outcome, Outcome<Result<int, string>>.OfValue(Err), "off-path");

            foreach (var outcome in new[]
                     {
                         AwaitableProbe.Observe(() => Ok.BindSafe(asyncBinder, handler)).Outcome,
                         AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).BindSafe(binder, handler)).Outcome,
                         AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).BindSafe(asyncBinder, handler)).Outcome,
                     })
            {
                Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "a faulted task, not a synchronous throw (A1)");
                Assert.That(outcome.Exception, Is.TypeOf<NullReferenceException>());
            }
        }

        [Test]
        public void BindSafe_Awaitable_Safe_ANullBinder_IsConverted_OnSuccessOnly()
        {
            Func<int, Result<int, string>> binder = null;
            Func<int, Awaitable<Result<int, string>>> asyncBinder = null;
            Func<Exception, string> typeName = e => e.GetType().Name;
            var converted = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("NullReferenceException"));
            var offPath = Outcome<Result<int, string>>.OfValue(Err);

            Expect.Equal(AwaitableProbe.Observe(() => Ok.BindSafe(asyncBinder, typeName)).Outcome, converted, "BindSafe(Result, async binder)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).BindSafe(binder, typeName)).Outcome, converted, "BindSafe(Awaitable<Result>, binder)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).BindSafe(asyncBinder, typeName)).Outcome, converted, "BindSafe(Awaitable<Result>, async binder)");
            Expect.Equal(AwaitableProbe.Observe(() => Err.BindSafe(asyncBinder, typeName)).Outcome, offPath, "BindSafe(Result, async binder), failure");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).BindSafe(binder, typeName)).Outcome, offPath, "BindSafe(Awaitable<Result>, binder), failure");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).BindSafe(asyncBinder, typeName)).Outcome, offPath, "BindSafe(Awaitable<Result>, async binder), failure");
        }
#endif
    }
}
