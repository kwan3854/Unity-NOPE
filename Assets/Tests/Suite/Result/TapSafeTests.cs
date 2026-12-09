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

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        private static UniTask<Result<int, string>> Completed(Result<int, string> receiver) => ManualUniTask<Result<int, string>>.Completed(receiver);

        [Test]
        public void TapSafe_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            // ErrorOf names a cancellation by its token, as the matrix compares cancellations (X7, #78).
            UniTaskEquivalence.UnaryAction<Result<int, string>, int, Result<int, string>>(
                "Result.TapSafe(Action<T>)", AsyncReceivers,
                (r, a) => r.TapSafe(a, ErrorOf),
                (r, f) => r.TapSafe(f, ErrorOf),
                (r, a) => r.TapSafe(a, ErrorOf),
                (r, f) => r.TapSafe(f, ErrorOf));
        }

        [Test]
        public void TapSafe_ParameterlessAction_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.NullaryAction<Result<int, string>, Result<int, string>>(
                "Result.TapSafe(Action)", AsyncReceivers,
                (r, a) => r.TapSafe(a, ErrorOf),
                (r, f) => r.TapSafe(f, ErrorOf),
                (r, a) => r.TapSafe(a, ErrorOf),
                (r, f) => r.TapSafe(f, ErrorOf));
        }

        [Test]
        public void TapSafe_UniTask_A5_EachInputTaskIsAwaitedOnce_TheActionsTaskOnlyOnSuccess()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var runs = receiver.IsSuccess;
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.ActionTaskAwaitedOnce("TapSafe(Result, async Action<T>)" + text, runs, action => receiver.TapSafe(x => action(), ErrorOf), receiver);
                UniTaskRules.ReceiverAwaitedOnce("TapSafe(UniTask<Result>, Action<T>)" + text, receiver, t => t.TapSafe(x => { }, ErrorOf), receiver);
                UniTaskRules.ReceiverAndActionTaskAwaitedOnce("TapSafe(UniTask<Result>, async Action<T>)" + text, receiver, runs, (t, action) => t.TapSafe(x => action(), ErrorOf), receiver);
                UniTaskRules.ActionTaskAwaitedOnce("TapSafe(Result, async Action)" + text, runs, action => receiver.TapSafe(() => action(), ErrorOf), receiver);
                UniTaskRules.ReceiverAwaitedOnce("TapSafe(UniTask<Result>, Action)" + text, receiver, t => t.TapSafe(() => { }, ErrorOf), receiver);
                UniTaskRules.ReceiverAndActionTaskAwaitedOnce("TapSafe(UniTask<Result>, async Action)" + text, receiver, runs, (t, action) => t.TapSafe(() => action(), ErrorOf), receiver);
            }
        }

        [Test]
        public void TapSafe_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("TapSafe(Result, async Action<T>)" + text, () => receiver.TapSafe(x => ManualUniTask.Completed(), ErrorOf), receiver);
                UniTaskRules.CompletesSynchronously("TapSafe(UniTask<Result>, Action<T>)" + text, () => Completed(receiver).TapSafe(x => { }, ErrorOf), receiver);
                UniTaskRules.CompletesSynchronously("TapSafe(UniTask<Result>, async Action<T>)" + text, () => Completed(receiver).TapSafe(x => ManualUniTask.Completed(), ErrorOf), receiver);
                UniTaskRules.CompletesSynchronously("TapSafe(Result, async Action)" + text, () => receiver.TapSafe(() => ManualUniTask.Completed(), ErrorOf), receiver);
                UniTaskRules.CompletesSynchronously("TapSafe(UniTask<Result>, Action)" + text, () => Completed(receiver).TapSafe(() => { }, ErrorOf), receiver);
                UniTaskRules.CompletesSynchronously("TapSafe(UniTask<Result>, async Action)" + text, () => Completed(receiver).TapSafe(() => ManualUniTask.Completed(), ErrorOf), receiver);
            }
        }

        [Test]
        public void TapSafe_UniTask_X2_ACancellationOfTheAction_BecomesAFailure_TheTaskIsNotCanceled_Issue59()
        {
            // Declared deviation X2 (#59): A4 lets a cancellation propagate; the Safe family hands it to the handler.
            var token = CancelTokens.Create("TapSafe X2 token");
            var thrown = new OperationCanceledException(token);
            Action<int> action = x => throw thrown;
            Func<int, UniTask> asyncAction = x => throw thrown;
            Action parameterless = () => throw thrown;
            Func<UniTask> asyncParameterless = () => throw thrown;
            var pending = new[] { new ManualUniTask(), new ManualUniTask(), new ManualUniTask(), new ManualUniTask() };

            void Converted(string overload, Func<Func<Exception, string>, UniTask<Result<int, string>>> call, Action release = null)
            {
                UniTaskRules.IsACancellationWithTheToken(UniTaskRules.SeenByTheHandler(overload, call, release), token, overload);
            }

            Converted("TapSafe(Result, async Action<T> whose task is canceled)", h => Ok.TapSafe(x => Canceled(token), h));
            Converted("TapSafe(Result, async Action<T> whose pending task is canceled)", h => Ok.TapSafe(x => pending[0].Task, h), () => pending[0].SetCanceled(token));
            Converted("TapSafe(Result, async Action<T> that throws it)", h => Ok.TapSafe(asyncAction, h));
            Converted("TapSafe(UniTask<Result>, Action<T> that throws it)", h => Completed(Ok).TapSafe(action, h));
            Converted("TapSafe(UniTask<Result>, async Action<T> whose pending task is canceled)", h => Completed(Ok).TapSafe(x => pending[1].Task, h), () => pending[1].SetCanceled(token));
            Converted("TapSafe(UniTask<Result>, async Action<T> that throws it)", h => Completed(Ok).TapSafe(asyncAction, h));
            Converted("TapSafe(Result, async Action whose task is canceled)", h => Ok.TapSafe(() => Canceled(token), h));
            Converted("TapSafe(Result, async Action whose pending task is canceled)", h => Ok.TapSafe(() => pending[2].Task, h), () => pending[2].SetCanceled(token));
            Converted("TapSafe(Result, async Action that throws it)", h => Ok.TapSafe(asyncParameterless, h));
            Converted("TapSafe(UniTask<Result>, Action that throws it)", h => Completed(Ok).TapSafe(parameterless, h));
            Converted("TapSafe(UniTask<Result>, async Action whose pending task is canceled)", h => Completed(Ok).TapSafe(() => pending[3].Task, h), () => pending[3].SetCanceled(token));
            Converted("TapSafe(UniTask<Result>, async Action that throws it)", h => Completed(Ok).TapSafe(asyncParameterless, h));
        }

        [Test]
        public void TapSafe_UniTask_X7_TheHandlerReceivesTheThrownInstance_WhateverTheReceiver_Issue78()
        {
            // Unlike MapSafe and BindSafe, TapSafe invokes the action inside its own try: the handler receives the thrown
            // instance, also when an async action throws before it returns its task.
            var thrown = UniTaskRules.Cancellation("TapSafe X7 token");
            Action<int> action = x => throw thrown;
            Func<int, UniTask> asyncAction = x => throw thrown;
            Action parameterless = () => throw thrown;
            Func<UniTask> asyncParameterless = () => throw thrown;
            var receivers = new[]
            {
                new ManualUniTask<Result<int, string>>(), new ManualUniTask<Result<int, string>>(),
                new ManualUniTask<Result<int, string>>(), new ManualUniTask<Result<int, string>>(),
            };

            void TheThrownInstance(string overload, Func<Func<Exception, string>, UniTask<Result<int, string>>> call, Action release = null)
            {
                Assert.That(UniTaskRules.SeenByTheHandler(overload, call, release), Is.SameAs(thrown), overload + ": the handler received another instance (X7, #78)");
            }

            TheThrownInstance("TapSafe(Result, async Action<T>)", h => Ok.TapSafe(asyncAction, h));
            TheThrownInstance("TapSafe(completed UniTask<Result>, Action<T>)", h => Completed(Ok).TapSafe(action, h));
            TheThrownInstance("TapSafe(completed UniTask<Result>, async Action<T>)", h => Completed(Ok).TapSafe(asyncAction, h));
            TheThrownInstance("TapSafe(pending UniTask<Result>, Action<T>)", h => receivers[0].Task.TapSafe(action, h), () => receivers[0].SetResult(Ok));
            TheThrownInstance("TapSafe(pending UniTask<Result>, async Action<T>)", h => receivers[1].Task.TapSafe(asyncAction, h), () => receivers[1].SetResult(Ok));
            TheThrownInstance("TapSafe(Result, async Action)", h => Ok.TapSafe(asyncParameterless, h));
            TheThrownInstance("TapSafe(completed UniTask<Result>, Action)", h => Completed(Ok).TapSafe(parameterless, h));
            TheThrownInstance("TapSafe(completed UniTask<Result>, async Action)", h => Completed(Ok).TapSafe(asyncParameterless, h));
            TheThrownInstance("TapSafe(pending UniTask<Result>, Action)", h => receivers[2].Task.TapSafe(parameterless, h), () => receivers[2].SetResult(Ok));
            TheThrownInstance("TapSafe(pending UniTask<Result>, async Action)", h => receivers[3].Task.TapSafe(asyncParameterless, h), () => receivers[3].SetResult(Ok));
        }

        [Test]
        public void TapSafe_UniTask_Safe_AHandlerThatThrows_FaultsTheReturnedTask()
        {
            var boom = new InvalidOperationException("action");
            var handlerBoom = new ArgumentException("handler");
            Action<int> action = x => throw boom;
            Func<int, UniTask> asyncAction = x => throw boom;
            Action parameterless = () => throw boom;
            Func<UniTask> asyncParameterless = () => throw boom;
            Func<Exception, string> handler = e => throw handlerBoom;
            var faulted = Outcome<Result<int, string>>.Faulted(handlerBoom);

            Expect.Equal(UniTaskProbe.Observe(() => Ok.TapSafe(asyncAction, handler)).Outcome, faulted, "TapSafe(Result, async Action<T>)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).TapSafe(action, handler)).Outcome, faulted, "TapSafe(UniTask<Result>, Action<T>)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).TapSafe(asyncAction, handler)).Outcome, faulted, "TapSafe(UniTask<Result>, async Action<T>)");
            Expect.Equal(UniTaskProbe.Observe(() => Ok.TapSafe(asyncParameterless, handler)).Outcome, faulted, "TapSafe(Result, async Action)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).TapSafe(parameterless, handler)).Outcome, faulted, "TapSafe(UniTask<Result>, Action)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).TapSafe(asyncParameterless, handler)).Outcome, faulted, "TapSafe(UniTask<Result>, async Action)");
        }

        [Test]
        public void TapSafe_UniTask_Safe_ANullHandler_FaultsTheTaskOnlyWhenAnExceptionIsHandled()
        {
            Func<Exception, string> handler = null;
            Action<int> action = x => throw new InvalidOperationException("action");
            Func<int, UniTask> asyncAction = x => throw new InvalidOperationException("action");
            Action parameterless = () => throw new InvalidOperationException("action");
            Func<UniTask> asyncParameterless = () => throw new InvalidOperationException("action");

            Expect.Equal(UniTaskProbe.Observe(() => Ok.TapSafe(x => ManualUniTask.Completed(), handler)).Outcome, Outcome<Result<int, string>>.OfValue(Ok), "nothing to handle");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).TapSafe(action, handler)).Outcome, Outcome<Result<int, string>>.OfValue(Err), "off-path");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).TapSafe(parameterless, handler)).Outcome, Outcome<Result<int, string>>.OfValue(Err), "off-path, Action");

            foreach (var outcome in new[]
                     {
                         UniTaskProbe.Observe(() => Ok.TapSafe(asyncAction, handler)).Outcome,
                         UniTaskProbe.Observe(() => Completed(Ok).TapSafe(action, handler)).Outcome,
                         UniTaskProbe.Observe(() => Completed(Ok).TapSafe(asyncAction, handler)).Outcome,
                         UniTaskProbe.Observe(() => Ok.TapSafe(asyncParameterless, handler)).Outcome,
                         UniTaskProbe.Observe(() => Completed(Ok).TapSafe(parameterless, handler)).Outcome,
                         UniTaskProbe.Observe(() => Completed(Ok).TapSafe(asyncParameterless, handler)).Outcome,
                     })
            {
                Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "a faulted task, not a synchronous throw (A1)");
                Assert.That(outcome.Exception, Is.TypeOf<NullReferenceException>());
            }
        }

        [Test]
        public void TapSafe_UniTask_Safe_ANullAction_IsConverted_OnSuccessOnly()
        {
            Action<int> action = null;
            Func<int, UniTask> asyncAction = null;
            Action parameterless = null;
            Func<UniTask> asyncParameterless = null;
            Func<Exception, string> typeName = e => e.GetType().Name;
            var converted = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("NullReferenceException"));
            var offPath = Outcome<Result<int, string>>.OfValue(Err);

            Expect.Equal(UniTaskProbe.Observe(() => Ok.TapSafe(asyncAction, typeName)).Outcome, converted, "TapSafe(Result, async Action<T>)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).TapSafe(action, typeName)).Outcome, converted, "TapSafe(UniTask<Result>, Action<T>)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).TapSafe(asyncAction, typeName)).Outcome, converted, "TapSafe(UniTask<Result>, async Action<T>)");
            Expect.Equal(UniTaskProbe.Observe(() => Ok.TapSafe(asyncParameterless, typeName)).Outcome, converted, "TapSafe(Result, async Action)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).TapSafe(parameterless, typeName)).Outcome, converted, "TapSafe(UniTask<Result>, Action)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).TapSafe(asyncParameterless, typeName)).Outcome, converted, "TapSafe(UniTask<Result>, async Action)");
            Expect.Equal(UniTaskProbe.Observe(() => Err.TapSafe(asyncAction, typeName)).Outcome, offPath, "TapSafe(Result, async Action<T>), failure");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).TapSafe(action, typeName)).Outcome, offPath, "TapSafe(UniTask<Result>, Action<T>), failure");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).TapSafe(asyncAction, typeName)).Outcome, offPath, "TapSafe(UniTask<Result>, async Action<T>), failure");
            Expect.Equal(UniTaskProbe.Observe(() => Err.TapSafe(asyncParameterless, typeName)).Outcome, offPath, "TapSafe(Result, async Action), failure");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).TapSafe(parameterless, typeName)).Outcome, offPath, "TapSafe(UniTask<Result>, Action), failure");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).TapSafe(asyncParameterless, typeName)).Outcome, offPath, "TapSafe(UniTask<Result>, async Action), failure");
        }

        private static UniTask Canceled(System.Threading.CancellationToken token)
        {
            var source = new ManualUniTask();
            source.SetCanceled(token);
            return source.Task;
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable ---------------------------------------------------------------------------

        [Test]
        public void TapSafe_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.UnaryAction<Result<int, string>, int, Result<int, string>>(
                "Result.TapSafe(Action<T>)", AsyncReceivers,
                (r, a) => r.TapSafe(a, ErrorOf),
                (r, f) => r.TapSafe(f, ErrorOf),
                (r, a) => r.TapSafe(a, ErrorOf),
                (r, f) => r.TapSafe(f, ErrorOf));
        }

        [Test]
        public void TapSafe_ParameterlessAction_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.NullaryAction<Result<int, string>, Result<int, string>>(
                "Result.TapSafe(Action)", AsyncReceivers,
                (r, a) => r.TapSafe(a, ErrorOf),
                (r, f) => r.TapSafe(f, ErrorOf),
                (r, a) => r.TapSafe(a, ErrorOf),
                (r, f) => r.TapSafe(f, ErrorOf));
        }

        [Test]
        public void TapSafe_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheActionsTaskOnlyOnSuccess()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var runs = receiver.IsSuccess;
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.ActionTaskAwaitedOnce("TapSafe(Result, async Action<T>)" + text, runs, action => receiver.TapSafe(x => action(), ErrorOf), receiver);
                AwaitableRules.ReceiverAwaitedOnce("TapSafe(Awaitable<Result>, Action<T>)" + text, receiver, t => t.TapSafe(x => { }, ErrorOf), receiver);
                AwaitableRules.ReceiverAndActionTaskAwaitedOnce("TapSafe(Awaitable<Result>, async Action<T>)" + text, receiver, runs, (t, action) => t.TapSafe(x => action(), ErrorOf), receiver);
                AwaitableRules.ActionTaskAwaitedOnce("TapSafe(Result, async Action)" + text, runs, action => receiver.TapSafe(() => action(), ErrorOf), receiver);
                AwaitableRules.ReceiverAwaitedOnce("TapSafe(Awaitable<Result>, Action)" + text, receiver, t => t.TapSafe(() => { }, ErrorOf), receiver);
                AwaitableRules.ReceiverAndActionTaskAwaitedOnce("TapSafe(Awaitable<Result>, async Action)" + text, receiver, runs, (t, action) => t.TapSafe(() => action(), ErrorOf), receiver);
            }
        }

        [Test]
        public void TapSafe_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("TapSafe(Result, async Action<T>)" + text, () => receiver.TapSafe(x => ManualAwaitable.Completed(), ErrorOf), receiver);
                AwaitableRules.CompletesSynchronously("TapSafe(Awaitable<Result>, Action<T>)" + text, () => AwaitableRules.Completed(receiver).TapSafe(x => { }, ErrorOf), receiver);
                AwaitableRules.CompletesSynchronously("TapSafe(Awaitable<Result>, async Action<T>)" + text, () => AwaitableRules.Completed(receiver).TapSafe(x => ManualAwaitable.Completed(), ErrorOf), receiver);
                AwaitableRules.CompletesSynchronously("TapSafe(Result, async Action)" + text, () => receiver.TapSafe(() => ManualAwaitable.Completed(), ErrorOf), receiver);
                AwaitableRules.CompletesSynchronously("TapSafe(Awaitable<Result>, Action)" + text, () => AwaitableRules.Completed(receiver).TapSafe(() => { }, ErrorOf), receiver);
                AwaitableRules.CompletesSynchronously("TapSafe(Awaitable<Result>, async Action)" + text, () => AwaitableRules.Completed(receiver).TapSafe(() => ManualAwaitable.Completed(), ErrorOf), receiver);
            }
        }

        [Test]
        public void TapSafe_Awaitable_X2_ACancellationOfTheAction_BecomesAFailure_TheTaskIsNotCanceled_Issue59()
        {
            // Declared deviation X2 (#59): A4 lets a cancellation propagate; the Safe family hands it to the handler.
            var token = CancelTokens.Create("TapSafe X2 token");
            var thrown = new OperationCanceledException(token);
            Action<int> action = x => throw thrown;
            Func<int, Awaitable> asyncAction = x => throw thrown;
            Action parameterless = () => throw thrown;
            Func<Awaitable> asyncParameterless = () => throw thrown;
            var pending = new[] { new ManualAwaitable(), new ManualAwaitable(), new ManualAwaitable(), new ManualAwaitable() };

            void Converted(string overload, Func<Func<Exception, string>, Awaitable<Result<int, string>>> call, Action release = null)
            {
                AwaitableRules.IsACancellationWithTheToken(AwaitableRules.SeenByTheHandler(overload, call, release), token, overload);
            }

            Converted("TapSafe(Result, async Action<T> whose task is canceled)", h => Ok.TapSafe(x => AwaitableRules.Canceled(token), h));
            Converted("TapSafe(Result, async Action<T> whose pending task is canceled)", h => Ok.TapSafe(x => pending[0].Task, h), () => pending[0].SetCanceled(token));
            Converted("TapSafe(Result, async Action<T> that throws it)", h => Ok.TapSafe(asyncAction, h));
            Converted("TapSafe(Awaitable<Result>, Action<T> that throws it)", h => AwaitableRules.Completed(Ok).TapSafe(action, h));
            Converted("TapSafe(Awaitable<Result>, async Action<T> whose pending task is canceled)", h => AwaitableRules.Completed(Ok).TapSafe(x => pending[1].Task, h), () => pending[1].SetCanceled(token));
            Converted("TapSafe(Awaitable<Result>, async Action<T> that throws it)", h => AwaitableRules.Completed(Ok).TapSafe(asyncAction, h));
            Converted("TapSafe(Result, async Action whose task is canceled)", h => Ok.TapSafe(() => AwaitableRules.Canceled(token), h));
            Converted("TapSafe(Result, async Action whose pending task is canceled)", h => Ok.TapSafe(() => pending[2].Task, h), () => pending[2].SetCanceled(token));
            Converted("TapSafe(Result, async Action that throws it)", h => Ok.TapSafe(asyncParameterless, h));
            Converted("TapSafe(Awaitable<Result>, Action that throws it)", h => AwaitableRules.Completed(Ok).TapSafe(parameterless, h));
            Converted("TapSafe(Awaitable<Result>, async Action whose pending task is canceled)", h => AwaitableRules.Completed(Ok).TapSafe(() => pending[3].Task, h), () => pending[3].SetCanceled(token));
            Converted("TapSafe(Awaitable<Result>, async Action that throws it)", h => AwaitableRules.Completed(Ok).TapSafe(asyncParameterless, h));
        }

        [Test]
        public void TapSafe_Awaitable_X7_TheHandlerReceivesTheThrownInstance_WhateverTheReceiver_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("TapSafe X7 token");
            Action<int> action = x => throw thrown;
            Func<int, Awaitable> asyncAction = x => throw thrown;
            Action parameterless = () => throw thrown;
            Func<Awaitable> asyncParameterless = () => throw thrown;
            var receivers = new[]
            {
                new ManualAwaitable<Result<int, string>>(), new ManualAwaitable<Result<int, string>>(),
                new ManualAwaitable<Result<int, string>>(), new ManualAwaitable<Result<int, string>>(),
            };

            void TheThrownInstance(string overload, Func<Func<Exception, string>, Awaitable<Result<int, string>>> call, Action release = null)
            {
                Assert.That(AwaitableRules.SeenByTheHandler(overload, call, release), Is.SameAs(thrown), overload + ": the handler received another instance (X7, #78)");
            }

            TheThrownInstance("TapSafe(Result, async Action<T>)", h => Ok.TapSafe(asyncAction, h));
            TheThrownInstance("TapSafe(completed Awaitable<Result>, Action<T>)", h => AwaitableRules.Completed(Ok).TapSafe(action, h));
            TheThrownInstance("TapSafe(completed Awaitable<Result>, async Action<T>)", h => AwaitableRules.Completed(Ok).TapSafe(asyncAction, h));
            TheThrownInstance("TapSafe(pending Awaitable<Result>, Action<T>)", h => receivers[0].Task.TapSafe(action, h), () => receivers[0].SetResult(Ok));
            TheThrownInstance("TapSafe(pending Awaitable<Result>, async Action<T>)", h => receivers[1].Task.TapSafe(asyncAction, h), () => receivers[1].SetResult(Ok));
            TheThrownInstance("TapSafe(Result, async Action)", h => Ok.TapSafe(asyncParameterless, h));
            TheThrownInstance("TapSafe(completed Awaitable<Result>, Action)", h => AwaitableRules.Completed(Ok).TapSafe(parameterless, h));
            TheThrownInstance("TapSafe(completed Awaitable<Result>, async Action)", h => AwaitableRules.Completed(Ok).TapSafe(asyncParameterless, h));
            TheThrownInstance("TapSafe(pending Awaitable<Result>, Action)", h => receivers[2].Task.TapSafe(parameterless, h), () => receivers[2].SetResult(Ok));
            TheThrownInstance("TapSafe(pending Awaitable<Result>, async Action)", h => receivers[3].Task.TapSafe(asyncParameterless, h), () => receivers[3].SetResult(Ok));
        }

        [Test]
        public void TapSafe_Awaitable_Safe_AHandlerThatThrows_FaultsTheReturnedTask()
        {
            var boom = new InvalidOperationException("action");
            var handlerBoom = new ArgumentException("handler");
            Action<int> action = x => throw boom;
            Func<int, Awaitable> asyncAction = x => throw boom;
            Action parameterless = () => throw boom;
            Func<Awaitable> asyncParameterless = () => throw boom;
            Func<Exception, string> handler = e => throw handlerBoom;
            var faulted = Outcome<Result<int, string>>.Faulted(handlerBoom);

            Expect.Equal(AwaitableProbe.Observe(() => Ok.TapSafe(asyncAction, handler)).Outcome, faulted, "TapSafe(Result, async Action<T>)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(action, handler)).Outcome, faulted, "TapSafe(Awaitable<Result>, Action<T>)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(asyncAction, handler)).Outcome, faulted, "TapSafe(Awaitable<Result>, async Action<T>)");
            Expect.Equal(AwaitableProbe.Observe(() => Ok.TapSafe(asyncParameterless, handler)).Outcome, faulted, "TapSafe(Result, async Action)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(parameterless, handler)).Outcome, faulted, "TapSafe(Awaitable<Result>, Action)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(asyncParameterless, handler)).Outcome, faulted, "TapSafe(Awaitable<Result>, async Action)");
        }

        [Test]
        public void TapSafe_Awaitable_Safe_ANullHandler_FaultsTheTaskOnlyWhenAnExceptionIsHandled()
        {
            Func<Exception, string> handler = null;
            Action<int> action = x => throw new InvalidOperationException("action");
            Func<int, Awaitable> asyncAction = x => throw new InvalidOperationException("action");
            Action parameterless = () => throw new InvalidOperationException("action");
            Func<Awaitable> asyncParameterless = () => throw new InvalidOperationException("action");

            Expect.Equal(AwaitableProbe.Observe(() => Ok.TapSafe(x => ManualAwaitable.Completed(), handler)).Outcome, Outcome<Result<int, string>>.OfValue(Ok), "nothing to handle");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).TapSafe(action, handler)).Outcome, Outcome<Result<int, string>>.OfValue(Err), "off-path");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).TapSafe(parameterless, handler)).Outcome, Outcome<Result<int, string>>.OfValue(Err), "off-path, Action");

            foreach (var outcome in new[]
                     {
                         AwaitableProbe.Observe(() => Ok.TapSafe(asyncAction, handler)).Outcome,
                         AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(action, handler)).Outcome,
                         AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(asyncAction, handler)).Outcome,
                         AwaitableProbe.Observe(() => Ok.TapSafe(asyncParameterless, handler)).Outcome,
                         AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(parameterless, handler)).Outcome,
                         AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(asyncParameterless, handler)).Outcome,
                     })
            {
                Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "a faulted task, not a synchronous throw (A1)");
                Assert.That(outcome.Exception, Is.TypeOf<NullReferenceException>());
            }
        }

        [Test]
        public void TapSafe_Awaitable_Safe_ANullAction_IsConverted_OnSuccessOnly()
        {
            Action<int> action = null;
            Func<int, Awaitable> asyncAction = null;
            Action parameterless = null;
            Func<Awaitable> asyncParameterless = null;
            Func<Exception, string> typeName = e => e.GetType().Name;
            var converted = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("NullReferenceException"));
            var offPath = Outcome<Result<int, string>>.OfValue(Err);

            Expect.Equal(AwaitableProbe.Observe(() => Ok.TapSafe(asyncAction, typeName)).Outcome, converted, "TapSafe(Result, async Action<T>)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(action, typeName)).Outcome, converted, "TapSafe(Awaitable<Result>, Action<T>)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(asyncAction, typeName)).Outcome, converted, "TapSafe(Awaitable<Result>, async Action<T>)");
            Expect.Equal(AwaitableProbe.Observe(() => Ok.TapSafe(asyncParameterless, typeName)).Outcome, converted, "TapSafe(Result, async Action)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(parameterless, typeName)).Outcome, converted, "TapSafe(Awaitable<Result>, Action)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).TapSafe(asyncParameterless, typeName)).Outcome, converted, "TapSafe(Awaitable<Result>, async Action)");
            Expect.Equal(AwaitableProbe.Observe(() => Err.TapSafe(asyncAction, typeName)).Outcome, offPath, "TapSafe(Result, async Action<T>), failure");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).TapSafe(action, typeName)).Outcome, offPath, "TapSafe(Awaitable<Result>, Action<T>), failure");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).TapSafe(asyncAction, typeName)).Outcome, offPath, "TapSafe(Awaitable<Result>, async Action<T>), failure");
            Expect.Equal(AwaitableProbe.Observe(() => Err.TapSafe(asyncParameterless, typeName)).Outcome, offPath, "TapSafe(Result, async Action), failure");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).TapSafe(parameterless, typeName)).Outcome, offPath, "TapSafe(Awaitable<Result>, Action), failure");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).TapSafe(asyncParameterless, typeName)).Outcome, offPath, "TapSafe(Awaitable<Result>, async Action), failure");
        }
#endif
    }
}
