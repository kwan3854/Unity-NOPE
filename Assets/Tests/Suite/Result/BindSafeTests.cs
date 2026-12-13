using System;
using System.Collections.Generic;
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

        // ---- UniTask: every exception path of every overload, pinned before #99 removed the async lambda ------

        /// <summary>
        /// Every way through the three UniTask overloads in which the binder fails with <paramref name="thrown"/>: a value receiver
        /// with an async binder (3 cases), a completed or pending receiver task with a synchronous binder (2), and with an
        /// async binder (6). Each call creates its own sources.
        /// </summary>
        private static List<SafeCase<UniTask<Result<int, string>>>> UniTaskCases(Exception thrown)
        {
            var cases = new List<SafeCase<UniTask<Result<int, string>>>>();
            Func<int, Result<int, string>> throws = x => throw thrown;
            var asyncFailures = new[] { CallbackFailure.ThrowsBeforeItsTask, CallbackFailure.CompletedTaskFails, CallbackFailure.PendingTaskFails };

            foreach (var failure in asyncFailures)
            {
                var binder = FailingBinder_UniTask(failure, thrown, out var releaseBinder);
                cases.Add(new SafeCase<UniTask<Result<int, string>>>(
                    "BindSafe(Result, async binder " + FailureText(failure) + ")", false, failure, h => Ok.BindSafe(binder, h), releaseBinder));
            }

            cases.Add(new SafeCase<UniTask<Result<int, string>>>(
                "BindSafe(completed UniTask<Result>, binder that throws)", false, CallbackFailure.Throws, h => Completed(Ok).BindSafe(throws, h), null));
            var receiver = new ManualUniTask<Result<int, string>>();
            cases.Add(new SafeCase<UniTask<Result<int, string>>>(
                "BindSafe(pending UniTask<Result>, binder that throws)", true, CallbackFailure.Throws, h => receiver.Task.BindSafe(throws, h), () => receiver.SetResult(Ok)));

            foreach (var failure in asyncFailures)
            {
                var completedBinder = FailingBinder_UniTask(failure, thrown, out var releaseCompleted);
                cases.Add(new SafeCase<UniTask<Result<int, string>>>(
                    "BindSafe(completed UniTask<Result>, async binder " + FailureText(failure) + ")", false, failure,
                    h => Completed(Ok).BindSafe(completedBinder, h), releaseCompleted));

                var pendingReceiver = new ManualUniTask<Result<int, string>>();
                var pendingBinder = FailingBinder_UniTask(failure, thrown, out var releasePending);
                cases.Add(new SafeCase<UniTask<Result<int, string>>>(
                    "BindSafe(pending UniTask<Result>, async binder " + FailureText(failure) + ")", true, failure,
                    h => pendingReceiver.Task.BindSafe(pendingBinder, h),
                    () =>
                    {
                        pendingReceiver.SetResult(Ok);
                        if (releasePending != null) releasePending();
                    }));
            }

            return cases;
        }

        /// <summary>An async binder that fails with <paramref name="thrown"/> in the given way; <paramref name="release"/> fails its pending task.</summary>
        private static Func<int, UniTask<Result<int, string>>> FailingBinder_UniTask(CallbackFailure failure, Exception thrown, out Action release)
        {
            release = null;
            if (failure == CallbackFailure.ThrowsBeforeItsTask) return x => throw thrown;
            if (failure == CallbackFailure.CompletedTaskFails) return x => ManualUniTask<Result<int, string>>.Faulted(thrown);

            var task = new ManualUniTask<Result<int, string>>();
            release = () => task.SetException(thrown);
            return x => task.Task;
        }

        [Test]
        public void BindSafe_UniTask_Safe_TheHandlerReceivesTheThrownInstance_InEveryOverloadAndInputState_Issue99()
        {
            var boom = new InvalidOperationException("boom");

            foreach (var c in UniTaskCases(boom))
            {
                Assert.That(UniTaskRules.SeenByTheHandler(c.Name, c.Call, c.Release), Is.SameAs(boom), c.Name);
            }
        }

        /// <summary>
        /// #286: on its way to the handler, BindSafe captures and rethrows the binder's exception only when it is a cancellation
        /// (X7). Every capture and rethrow of one instance adds frames to its stack trace, without bound on IL2CPP, so a binder
        /// that throws the same instance on every call made that trace grow on every call. Only the cases in which the binder
        /// itself throws: a task that fails has captured the exception already. The trace the handler receives names no frame
        /// of <see cref="UniTaskRethrowSite"/> (which .NET shows, where the trace does not grow), and keeps its length from call to
        /// call (Mono and IL2CPP).
        /// </summary>
        [Test]
        public void BindSafe_UniTask_Safe_AnInstanceThrownOnEveryCall_ReachesTheHandlerWithoutARethrow_Issue286()
        {
            var reused = new InvalidOperationException("thrown on every call");
            var lengths = new List<int>[4];

            for (var call = 0; call < lengths.Length; call++)
            {
                lengths[call] = new List<int>();
                foreach (var c in UniTaskCases(reused))
                {
                    if (c.Failure != CallbackFailure.Throws && c.Failure != CallbackFailure.ThrowsBeforeItsTask) continue;
                    var seen = UniTaskRules.SeenByTheHandler(c.Name, c.Call, c.Release);
                    Assert.That(FramesNaming(seen, UniTaskRethrowSite), Is.EqualTo(0), c.Name + ": rethrown on its way to the handler");
                    lengths[call].Add(seen.StackTrace.Length);
                }
            }

            Assert.That(lengths[0].Count, Is.EqualTo(5), "cases in which the binder throws");
            CollectionAssert.AreEqual(lengths[0], lengths[lengths.Length - 1], "length of the stack trace the handler receives, first and last call");
        }

        /// <summary>
        /// #286: an exception of the handler leaves BindSafe as it was thrown, and the returned task faults with it: it is captured
        /// once, by the method builder or by UniTask.FromException, as it is when it leaves an async method, and not a second
        /// time on the way. The handler runs in the frame of <see cref="UniTaskRethrowSite"/>, so the trace names it once.
        /// </summary>
        [Test]
        public void BindSafe_UniTask_Safe_AHandlerThatThrows_ItsExceptionIsRethrownOnce_InEveryOverloadAndInputState_Issue286()
        {
            foreach (var c in UniTaskCases(new InvalidOperationException("binder")))
            {
                var thrownByTheHandler = new ArgumentException("handler");
                var outcome = UniTaskRules.WithAThrowingHandler(c.Name, c.Call, thrownByTheHandler, c.Release);

                Expect.Equal(outcome, Outcome<Result<int, string>>.Faulted(thrownByTheHandler), c.Name);
                Assert.That(FramesNaming(outcome.Exception, UniTaskRethrowSite), Is.LessThanOrEqualTo(1), c.Name + ": rethrown on its way to the caller");
            }
        }

        [Test]
        public void BindSafe_UniTask_X7_WhatTheHandlerReceivesForACancellation_InEveryOverloadAndInputState_Issue78()
        {
            // A cancellation that ends the async binder's part of the call before anything was pending reaches the handler as a
            // new instance with the same token (X7, #78): one the binder throws before it returns its task, and one carried by a
            // task that had already failed when the binder returned it. A synchronous binder, and a task that was pending when
            // it was awaited: the thrown instance.
            var thrown = UniTaskRules.Cancellation("BindSafe X7 matrix token");

            foreach (var c in UniTaskCases(thrown))
            {
                var seen = UniTaskRules.SeenByTheHandler(c.Name, c.Call, c.Release);
                if (c.CallbackIsAsync && !c.CallbackPending) UniTaskRules.IsANewInstanceWithTheSameToken(seen, thrown, c.Name);
                else Assert.That(seen, Is.SameAs(thrown), c.Name + ": expected the thrown instance (X7, #78)");
            }
        }

        [Test]
        public void BindSafe_UniTask_Safe_AHandlerThatThrows_FaultsTheTaskWithItsInstance_InEveryOverloadAndInputState_Issue99()
        {
            var handlerBoom = new ArgumentException("handler");

            foreach (var c in UniTaskCases(new InvalidOperationException("binder")))
            {
                Expect.Equal(UniTaskRules.WithAThrowingHandler(c.Name, c.Call, handlerBoom, c.Release), Outcome<Result<int, string>>.Faulted(handlerBoom), c.Name);
            }
        }

        [Test]
        public void BindSafe_UniTask_X7_AHandlerThatThrowsACancellation_CancelsTheTask_InEveryOverloadAndInputState_Issue78()
        {
            // The handler's cancellation leaves the method that called the handler. When that method had not suspended, UniTask
            // replaces the instance (X7, #78). Before #99 that method is Result.Of for an async binder, so the receiver task
            // does not count: only whether the binder's task was pending.
            var thrownByTheHandler = UniTaskRules.Cancellation("BindSafe X7 handler token");

            foreach (var c in UniTaskCases(new InvalidOperationException("binder")))
            {
                var outcome = UniTaskRules.WithAThrowingHandler(c.Name, c.Call, thrownByTheHandler, c.Release);

                Expect.Equal(outcome, Outcome<Result<int, string>>.Canceled(thrownByTheHandler.CancellationToken), c.Name);
                var suspended = c.CallbackIsAsync ? c.CallbackPending : c.ReceiverPending;
                if (suspended) Assert.That(outcome.Exception, Is.SameAs(thrownByTheHandler), c.Name + ": expected the thrown instance (X7, #78)");
                else UniTaskRules.IsANewInstanceWithTheSameToken(outcome.Exception, thrownByTheHandler, c.Name);
            }
        }

        [Test]
        public void BindSafe_UniTask_S3_AFailedReceiver_RunsNeitherCallback_AndKeepsItsError_InEveryOverloadAndInputState_Issue99()
        {
            foreach (var receiver in new[] { Err, default(Result<int, string>) })
            {
                var trace = new Trace();
                Func<int, Result<int, string>> binder = x =>
                {
                    trace.Add("binder", x);
                    return Result<int, string>.Success(x);
                };
                Func<int, UniTask<Result<int, string>>> asyncBinder = x =>
                {
                    trace.Add("async binder", x);
                    return ManualUniTask<Result<int, string>>.Completed(Result<int, string>.Success(x));
                };
                Func<Exception, string> handler = e =>
                {
                    trace.Add("handler", e);
                    return Handled;
                };
                var expected = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure(receiver.Error));
                var text = ", receiver " + Describe.Value(receiver);
                var pending = new ManualUniTask<Result<int, string>>();
                var pending2 = new ManualUniTask<Result<int, string>>();

                Expect.Equal(UniTaskProbe.Observe(() => receiver.BindSafe(asyncBinder, handler)).Outcome, expected, "BindSafe(Result, async binder)" + text);
                Expect.Equal(UniTaskProbe.Observe(() => Completed(receiver).BindSafe(binder, handler)).Outcome, expected, "BindSafe(completed UniTask<Result>, binder)" + text);
                Expect.Equal(UniTaskProbe.Observe(() => Completed(receiver).BindSafe(asyncBinder, handler)).Outcome, expected, "BindSafe(completed UniTask<Result>, async binder)" + text);

                var probe = UniTaskProbe.Observe(() => pending.Task.BindSafe(binder, handler));
                pending.SetResult(receiver);
                Expect.Equal(probe.Outcome, expected, "BindSafe(pending UniTask<Result>, binder)" + text);

                var probe2 = UniTaskProbe.Observe(() => pending2.Task.BindSafe(asyncBinder, handler));
                pending2.SetResult(receiver);
                Expect.Equal(probe2.Outcome, expected, "BindSafe(pending UniTask<Result>, async binder)" + text);

                Assert.That(trace.Count, Is.EqualTo(0), "a callback ran off-path" + text + ": " + trace);
            }
        }

        [Test]
        public void BindSafe_UniTask_Safe_AFailureFromTheBinder_IsReturnedAsItIs_InEveryOverloadAndInputState_Issue99()
        {
            // The error is a string of its own, so "as it is" can be checked by reference: nothing wraps or rebuilds it.
            var error = new string('b', 3);
            var fromBinder = Result<int, string>.Failure(error);
            var trace = new Trace();
            Func<int, Result<int, string>> binder = x =>
            {
                trace.Add("binder", x);
                return fromBinder;
            };
            Func<int, UniTask<Result<int, string>>> completedBinder = x =>
            {
                trace.Add("binder", x);
                return ManualUniTask<Result<int, string>>.Completed(fromBinder);
            };
            Func<Exception, string> handler = e =>
            {
                trace.Add("handler", e);
                return Handled;
            };

            void Returned(string overload, Func<UniTask<Result<int, string>>> call, params Action[] release)
            {
                var probe = UniTaskProbe.Observe(call);
                foreach (var step in release)
                {
                    Assert.That(probe.IsPending, Is.True, overload + ": completed before its pending input");
                    step();
                }

                Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(fromBinder), overload);
                Assert.That(probe.Outcome.Value.Error, Is.SameAs(error), overload + ": the binder's error was replaced");
            }

            var t1 = new ManualUniTask<Result<int, string>>();
            Returned("BindSafe(Result, async binder whose completed task returns a failure)", () => Ok.BindSafe(completedBinder, handler));
            Returned("BindSafe(Result, async binder whose pending task returns a failure)", () => Ok.BindSafe(x => t1.Task, handler), () => t1.SetResult(fromBinder));

            Returned("BindSafe(completed UniTask<Result>, binder that returns a failure)", () => Completed(Ok).BindSafe(binder, handler));
            Returned("BindSafe(completed UniTask<Result>, async binder whose completed task returns a failure)", () => Completed(Ok).BindSafe(completedBinder, handler));
            var t2 = new ManualUniTask<Result<int, string>>();
            Returned("BindSafe(completed UniTask<Result>, async binder whose pending task returns a failure)", () => Completed(Ok).BindSafe(x => t2.Task, handler), () => t2.SetResult(fromBinder));

            var r1 = new ManualUniTask<Result<int, string>>();
            Returned("BindSafe(pending UniTask<Result>, binder that returns a failure)", () => r1.Task.BindSafe(binder, handler), () => r1.SetResult(Ok));
            var r2 = new ManualUniTask<Result<int, string>>();
            Returned("BindSafe(pending UniTask<Result>, async binder whose completed task returns a failure)", () => r2.Task.BindSafe(completedBinder, handler), () => r2.SetResult(Ok));
            var r3 = new ManualUniTask<Result<int, string>>();
            var t3 = new ManualUniTask<Result<int, string>>();
            Returned("BindSafe(pending UniTask<Result>, async binder whose pending task returns a failure)", () => r3.Task.BindSafe(x => t3.Task, handler),
                () => r3.SetResult(Ok), () => t3.SetResult(fromBinder));

            Assert.That(trace.CountOf("handler"), Is.EqualTo(0), "the handler ran: " + trace);
            Assert.That(trace.CountOf("binder"), Is.EqualTo(5), "invocations of the binders that trace: " + trace);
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

        // ---- Awaitable: every exception path of every overload, pinned before #99 removed the async lambda ------

        /// <summary>
        /// Every way through the three Awaitable overloads in which the binder fails with <paramref name="thrown"/>: a value receiver
        /// with an async binder (3 cases), a completed or pending receiver task with a synchronous binder (2), and with an
        /// async binder (6). Each call creates its own sources.
        /// </summary>
        private static List<SafeCase<Awaitable<Result<int, string>>>> AwaitableCases(Exception thrown)
        {
            var cases = new List<SafeCase<Awaitable<Result<int, string>>>>();
            Func<int, Result<int, string>> throws = x => throw thrown;
            var asyncFailures = new[] { CallbackFailure.ThrowsBeforeItsTask, CallbackFailure.CompletedTaskFails, CallbackFailure.PendingTaskFails };

            foreach (var failure in asyncFailures)
            {
                var binder = FailingBinder_Awaitable(failure, thrown, out var releaseBinder);
                cases.Add(new SafeCase<Awaitable<Result<int, string>>>(
                    "BindSafe(Result, async binder " + FailureText(failure) + ")", false, failure, h => Ok.BindSafe(binder, h), releaseBinder));
            }

            cases.Add(new SafeCase<Awaitable<Result<int, string>>>(
                "BindSafe(completed Awaitable<Result>, binder that throws)", false, CallbackFailure.Throws, h => AwaitableRules.Completed(Ok).BindSafe(throws, h), null));
            var receiver = new ManualAwaitable<Result<int, string>>();
            cases.Add(new SafeCase<Awaitable<Result<int, string>>>(
                "BindSafe(pending Awaitable<Result>, binder that throws)", true, CallbackFailure.Throws, h => receiver.Task.BindSafe(throws, h), () => receiver.SetResult(Ok)));

            foreach (var failure in asyncFailures)
            {
                var completedBinder = FailingBinder_Awaitable(failure, thrown, out var releaseCompleted);
                cases.Add(new SafeCase<Awaitable<Result<int, string>>>(
                    "BindSafe(completed Awaitable<Result>, async binder " + FailureText(failure) + ")", false, failure,
                    h => AwaitableRules.Completed(Ok).BindSafe(completedBinder, h), releaseCompleted));

                var pendingReceiver = new ManualAwaitable<Result<int, string>>();
                var pendingBinder = FailingBinder_Awaitable(failure, thrown, out var releasePending);
                cases.Add(new SafeCase<Awaitable<Result<int, string>>>(
                    "BindSafe(pending Awaitable<Result>, async binder " + FailureText(failure) + ")", true, failure,
                    h => pendingReceiver.Task.BindSafe(pendingBinder, h),
                    () =>
                    {
                        pendingReceiver.SetResult(Ok);
                        if (releasePending != null) releasePending();
                    }));
            }

            return cases;
        }

        /// <summary>An async binder that fails with <paramref name="thrown"/> in the given way; <paramref name="release"/> fails its pending task.</summary>
        private static Func<int, Awaitable<Result<int, string>>> FailingBinder_Awaitable(CallbackFailure failure, Exception thrown, out Action release)
        {
            release = null;
            if (failure == CallbackFailure.ThrowsBeforeItsTask) return x => throw thrown;
            if (failure == CallbackFailure.CompletedTaskFails) return x => ManualAwaitable<Result<int, string>>.Faulted(thrown);

            var task = new ManualAwaitable<Result<int, string>>();
            release = () => task.SetException(thrown);
            return x => task.Task;
        }

        [Test]
        public void BindSafe_Awaitable_Safe_TheHandlerReceivesTheThrownInstance_InEveryOverloadAndInputState_Issue99()
        {
            var boom = new InvalidOperationException("boom");

            foreach (var c in AwaitableCases(boom))
            {
                Assert.That(AwaitableRules.SeenByTheHandler(c.Name, c.Call, c.Release), Is.SameAs(boom), c.Name);
            }
        }

        /// <summary>
        /// #286: BindSafe calls the async binder itself, inside its try, and awaits only the Awaitable it returns, in
        /// <see cref="AwaitableRethrowSite"/>: a binder that throws before it returns its Awaitable, like a synchronous one,
        /// reaches the handler as it was thrown. Until #286 the async binder was called inside that async method, whose builder
        /// captured the exception, and BindSafe rethrew it; every capture and rethrow of one instance adds frames to its stack
        /// trace, without bound on IL2CPP. The trace the handler receives names no frame of <see cref="AwaitableRethrowSite"/>
        /// (which .NET shows, where the trace does not grow), and keeps its length from call to call (Mono and IL2CPP).
        /// </summary>
        [Test]
        public void BindSafe_Awaitable_Safe_AnInstanceThrownOnEveryCall_ReachesTheHandlerWithoutARethrow_Issue286()
        {
            var reused = new InvalidOperationException("thrown on every call");
            var lengths = new List<int>[4];

            for (var call = 0; call < lengths.Length; call++)
            {
                lengths[call] = new List<int>();
                foreach (var c in AwaitableCases(reused))
                {
                    if (c.Failure != CallbackFailure.Throws && c.Failure != CallbackFailure.ThrowsBeforeItsTask) continue;
                    var seen = AwaitableRules.SeenByTheHandler(c.Name, c.Call, c.Release);
                    Assert.That(FramesNaming(seen, AwaitableRethrowSite), Is.EqualTo(0), c.Name + ": rethrown on its way to the handler");
                    lengths[call].Add(seen.StackTrace.Length);
                }
            }

            Assert.That(lengths[0].Count, Is.EqualTo(5), "cases in which the binder throws");
            CollectionAssert.AreEqual(lengths[0], lengths[lengths.Length - 1], "length of the stack trace the handler receives, first and last call");
        }

        /// <summary>
        /// #286: an exception of the handler leaves BindSafe as it was thrown, and the returned Awaitable faults with it: it is
        /// captured once, by BindSafe's method builder, as it is when it leaves an async method, and not a second time on the way.
        /// The handler runs in BindSafe's own frame, outside <see cref="AwaitableRethrowSite"/>. Not counted: a binder whose Awaitable
        /// was pending, whose completion resumes the call inside the continuation of <see cref="AwaitableRethrowSite"/>, so
        /// IL2CPP, which records the whole stack at a throw, shows its frames without any rethrow.
        /// </summary>
        [Test]
        public void BindSafe_Awaitable_Safe_AHandlerThatThrows_ItsExceptionIsRethrownOnce_InEveryOverloadAndInputState_Issue286()
        {
            foreach (var c in AwaitableCases(new InvalidOperationException("binder")))
            {
                var thrownByTheHandler = new ArgumentException("handler");
                var outcome = AwaitableRules.WithAThrowingHandler(c.Name, c.Call, thrownByTheHandler, c.Release);

                Expect.Equal(outcome, Outcome<Result<int, string>>.Faulted(thrownByTheHandler), c.Name);
                if (c.Failure == CallbackFailure.PendingTaskFails) continue;
                Assert.That(FramesNaming(outcome.Exception, AwaitableRethrowSite), Is.EqualTo(0), c.Name + ": rethrown on its way to the caller");
            }
        }

        [Test]
        public void BindSafe_Awaitable_X7_WhatTheHandlerReceivesForACancellation_InEveryOverloadAndInputState_Issue78()
        {
            // X7 does not apply to Awaitable: the handler receives the thrown instance in every case (#78).
            var thrown = AwaitableRules.Cancellation("BindSafe X7 matrix token");

            foreach (var c in AwaitableCases(thrown))
            {
                Assert.That(AwaitableRules.SeenByTheHandler(c.Name, c.Call, c.Release), Is.SameAs(thrown), c.Name + ": expected the thrown instance (#78)");
            }
        }

        [Test]
        public void BindSafe_Awaitable_Safe_AHandlerThatThrows_FaultsTheTaskWithItsInstance_InEveryOverloadAndInputState_Issue99()
        {
            var handlerBoom = new ArgumentException("handler");

            foreach (var c in AwaitableCases(new InvalidOperationException("binder")))
            {
                Expect.Equal(AwaitableRules.WithAThrowingHandler(c.Name, c.Call, handlerBoom, c.Release), Outcome<Result<int, string>>.Faulted(handlerBoom), c.Name);
            }
        }

        [Test]
        public void BindSafe_Awaitable_X7_AHandlerThatThrowsACancellation_CancelsTheTask_InEveryOverloadAndInputState_Issue78()
        {
            // X7 does not apply to Awaitable: the handler's cancellation leaves the call as the thrown instance in every case (#78).
            var thrownByTheHandler = AwaitableRules.Cancellation("BindSafe X7 handler token");

            foreach (var c in AwaitableCases(new InvalidOperationException("binder")))
            {
                var outcome = AwaitableRules.WithAThrowingHandler(c.Name, c.Call, thrownByTheHandler, c.Release);

                Expect.Equal(outcome, Outcome<Result<int, string>>.Canceled(thrownByTheHandler.CancellationToken), c.Name);
                Assert.That(outcome.Exception, Is.SameAs(thrownByTheHandler), c.Name + ": expected the thrown instance (#78)");
            }
        }

        [Test]
        public void BindSafe_Awaitable_S3_AFailedReceiver_RunsNeitherCallback_AndKeepsItsError_InEveryOverloadAndInputState_Issue99()
        {
            foreach (var receiver in new[] { Err, default(Result<int, string>) })
            {
                var trace = new Trace();
                Func<int, Result<int, string>> binder = x =>
                {
                    trace.Add("binder", x);
                    return Result<int, string>.Success(x);
                };
                Func<int, Awaitable<Result<int, string>>> asyncBinder = x =>
                {
                    trace.Add("async binder", x);
                    return ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(x));
                };
                Func<Exception, string> handler = e =>
                {
                    trace.Add("handler", e);
                    return Handled;
                };
                var expected = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure(receiver.Error));
                var text = ", receiver " + Describe.Value(receiver);
                var pending = new ManualAwaitable<Result<int, string>>();
                var pending2 = new ManualAwaitable<Result<int, string>>();

                Expect.Equal(AwaitableProbe.Observe(() => receiver.BindSafe(asyncBinder, handler)).Outcome, expected, "BindSafe(Result, async binder)" + text);
                Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(receiver).BindSafe(binder, handler)).Outcome, expected, "BindSafe(completed Awaitable<Result>, binder)" + text);
                Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(receiver).BindSafe(asyncBinder, handler)).Outcome, expected, "BindSafe(completed Awaitable<Result>, async binder)" + text);

                var probe = AwaitableProbe.Observe(() => pending.Task.BindSafe(binder, handler));
                pending.SetResult(receiver);
                Expect.Equal(probe.Outcome, expected, "BindSafe(pending Awaitable<Result>, binder)" + text);

                var probe2 = AwaitableProbe.Observe(() => pending2.Task.BindSafe(asyncBinder, handler));
                pending2.SetResult(receiver);
                Expect.Equal(probe2.Outcome, expected, "BindSafe(pending Awaitable<Result>, async binder)" + text);

                Assert.That(trace.Count, Is.EqualTo(0), "a callback ran off-path" + text + ": " + trace);
            }
        }

        [Test]
        public void BindSafe_Awaitable_Safe_AFailureFromTheBinder_IsReturnedAsItIs_InEveryOverloadAndInputState_Issue99()
        {
            // The error is a string of its own, so "as it is" can be checked by reference: nothing wraps or rebuilds it.
            var error = new string('b', 3);
            var fromBinder = Result<int, string>.Failure(error);
            var trace = new Trace();
            Func<int, Result<int, string>> binder = x =>
            {
                trace.Add("binder", x);
                return fromBinder;
            };
            Func<int, Awaitable<Result<int, string>>> completedBinder = x =>
            {
                trace.Add("binder", x);
                return ManualAwaitable<Result<int, string>>.Completed(fromBinder);
            };
            Func<Exception, string> handler = e =>
            {
                trace.Add("handler", e);
                return Handled;
            };

            void Returned(string overload, Func<Awaitable<Result<int, string>>> call, params Action[] release)
            {
                var probe = AwaitableProbe.Observe(call);
                foreach (var step in release)
                {
                    Assert.That(probe.IsPending, Is.True, overload + ": completed before its pending input");
                    step();
                }

                Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(fromBinder), overload);
                Assert.That(probe.Outcome.Value.Error, Is.SameAs(error), overload + ": the binder's error was replaced");
            }

            var t1 = new ManualAwaitable<Result<int, string>>();
            Returned("BindSafe(Result, async binder whose completed task returns a failure)", () => Ok.BindSafe(completedBinder, handler));
            Returned("BindSafe(Result, async binder whose pending task returns a failure)", () => Ok.BindSafe(x => t1.Task, handler), () => t1.SetResult(fromBinder));

            Returned("BindSafe(completed Awaitable<Result>, binder that returns a failure)", () => AwaitableRules.Completed(Ok).BindSafe(binder, handler));
            Returned("BindSafe(completed Awaitable<Result>, async binder whose completed task returns a failure)", () => AwaitableRules.Completed(Ok).BindSafe(completedBinder, handler));
            var t2 = new ManualAwaitable<Result<int, string>>();
            Returned("BindSafe(completed Awaitable<Result>, async binder whose pending task returns a failure)", () => AwaitableRules.Completed(Ok).BindSafe(x => t2.Task, handler), () => t2.SetResult(fromBinder));

            var r1 = new ManualAwaitable<Result<int, string>>();
            Returned("BindSafe(pending Awaitable<Result>, binder that returns a failure)", () => r1.Task.BindSafe(binder, handler), () => r1.SetResult(Ok));
            var r2 = new ManualAwaitable<Result<int, string>>();
            Returned("BindSafe(pending Awaitable<Result>, async binder whose completed task returns a failure)", () => r2.Task.BindSafe(completedBinder, handler), () => r2.SetResult(Ok));
            var r3 = new ManualAwaitable<Result<int, string>>();
            var t3 = new ManualAwaitable<Result<int, string>>();
            Returned("BindSafe(pending Awaitable<Result>, async binder whose pending task returns a failure)", () => r3.Task.BindSafe(x => t3.Task, handler),
                () => r3.SetResult(Ok), () => t3.SetResult(fromBinder));

            Assert.That(trace.CountOf("handler"), Is.EqualTo(0), "the handler ran: " + trace);
            Assert.That(trace.CountOf("binder"), Is.EqualTo(5), "invocations of the binders that trace: " + trace);
        }
#endif
    }
}
