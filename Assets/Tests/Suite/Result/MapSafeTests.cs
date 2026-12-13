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

#if NOPE_UNITASK || NOPE_AWAITABLE
        private static int Doubled(int x) => x * 2 + 1;
#endif

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        private static UniTask<Result<int, string>> Completed(Result<int, string> receiver) => ManualUniTask<Result<int, string>>.Completed(receiver);

        [Test]
        public void MapSafe_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            // ErrorOf names a cancellation by its token: the UniTask flavor hands the handler a new instance (X7, #78).
            UniTaskEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                "Result.MapSafe", AsyncReceivers, Doubled,
                (r, f) => r.MapSafe(f, ErrorOf),
                (r, f) => r.MapSafe(f, ErrorOf),
                (r, f) => r.MapSafe(f, ErrorOf),
                (r, f) => r.MapSafe(f, ErrorOf));
        }

        [Test]
        public void MapSafe_UniTask_A5_EachInputTaskIsAwaitedOnce_TheSelectorsTaskOnlyOnSuccess()
        {
            var mapped = Result<int, string>.Success(10);

            UniTaskRules.CallbackTaskAwaitedOnce("MapSafe(Result, async selector), success", 10, true, selector => Ok.MapSafe(x => selector(), ErrorOf), mapped);
            UniTaskRules.CallbackTaskAwaitedOnce("MapSafe(Result, async selector), failure", 10, false, selector => Err.MapSafe(x => selector(), ErrorOf), Err);
            UniTaskRules.ReceiverAwaitedOnce("MapSafe(UniTask<Result>, selector), success", Ok, t => t.MapSafe(x => 10, ErrorOf), mapped);
            UniTaskRules.ReceiverAwaitedOnce("MapSafe(UniTask<Result>, selector), failure", Err, t => t.MapSafe(x => 10, ErrorOf), Err);
            UniTaskRules.BothAwaitedOnce("MapSafe(UniTask<Result>, async selector), success", Ok, 10, true, (t, selector) => t.MapSafe(x => selector(), ErrorOf), mapped);
            UniTaskRules.BothAwaitedOnce("MapSafe(UniTask<Result>, async selector), failure", Err, 10, false, (t, selector) => t.MapSafe(x => selector(), ErrorOf), Err);
        }

        [Test]
        public void MapSafe_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var expected = receiver.MapSafe(x => Doubled(x), ErrorOf);
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("MapSafe(Result, async selector)" + text,
                    () => receiver.MapSafe(x => ManualUniTask<int>.Completed(Doubled(x)), ErrorOf), expected);
                UniTaskRules.CompletesSynchronously("MapSafe(UniTask<Result>, selector)" + text,
                    () => Completed(receiver).MapSafe(x => Doubled(x), ErrorOf), expected);
                UniTaskRules.CompletesSynchronously("MapSafe(UniTask<Result>, async selector)" + text,
                    () => Completed(receiver).MapSafe(x => ManualUniTask<int>.Completed(Doubled(x)), ErrorOf), expected);
            }
        }

        [Test]
        public void MapSafe_UniTask_X2_ACancellationOfTheSelector_BecomesAFailure_TheTaskIsNotCanceled_Issue59()
        {
            // Declared deviation X2 (#59): A4 lets a cancellation propagate; the Safe family hands it to the handler.
            var token = CancelTokens.Create("MapSafe X2 token");
            var thrown = new OperationCanceledException(token);
            Func<int, int> selector = x => throw thrown;
            Func<int, UniTask<int>> asyncSelector = x => throw thrown;
            var pending = new ManualUniTask<int>();
            var pending2 = new ManualUniTask<int>();

            void Converted(string overload, Func<Func<Exception, string>, UniTask<Result<int, string>>> call, Action release = null)
            {
                UniTaskRules.IsACancellationWithTheToken(UniTaskRules.SeenByTheHandler(overload, call, release), token, overload);
            }

            Converted("MapSafe(Result, async selector whose task is canceled)", h => Ok.MapSafe(x => ManualUniTask<int>.Canceled(token), h));
            Converted("MapSafe(Result, async selector whose pending task is canceled)", h => Ok.MapSafe(x => pending.Task, h), () => pending.SetCanceled(token));
            Converted("MapSafe(Result, async selector that throws it)", h => Ok.MapSafe(asyncSelector, h));
            Converted("MapSafe(UniTask<Result>, selector that throws it)", h => Completed(Ok).MapSafe(selector, h));
            Converted("MapSafe(UniTask<Result>, async selector whose task is canceled)", h => Completed(Ok).MapSafe(x => ManualUniTask<int>.Canceled(token), h));
            Converted("MapSafe(UniTask<Result>, async selector whose pending task is canceled)", h => Completed(Ok).MapSafe(x => pending2.Task, h), () => pending2.SetCanceled(token));
            Converted("MapSafe(UniTask<Result>, async selector that throws it)", h => Completed(Ok).MapSafe(asyncSelector, h));
        }

        [Test]
        public void MapSafe_UniTask_X7_TheHandlerReceivesANewInstance_WhenTheAsyncSelectorThrowsBeforeReturningItsTask_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("MapSafe X7 token");
            Func<int, int> selector = x => throw thrown;
            Func<int, UniTask<int>> asyncSelector = x => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();
            var selectorTask = new ManualUniTask<int>();

            // The async selector throws before it returns its task: MapSafe runs it in an async lambda that ends before it
            // suspends, so the handler receives a new instance with the same token, whatever the state of the receiver.
            UniTaskRules.IsANewInstanceWithTheSameToken(
                UniTaskRules.SeenByTheHandler("MapSafe(Result, async selector)", h => Ok.MapSafe(asyncSelector, h)), thrown, "MapSafe(Result, async selector)");
            UniTaskRules.IsANewInstanceWithTheSameToken(
                UniTaskRules.SeenByTheHandler("MapSafe(completed UniTask<Result>, async selector)", h => Completed(Ok).MapSafe(asyncSelector, h)), thrown, "MapSafe(completed UniTask<Result>, async selector)");
            UniTaskRules.IsANewInstanceWithTheSameToken(
                UniTaskRules.SeenByTheHandler("MapSafe(pending UniTask<Result>, async selector)", h => receiver.Task.MapSafe(asyncSelector, h), () => receiver.SetResult(Ok)), thrown, "MapSafe(pending UniTask<Result>, async selector)");

            // A synchronous selector, and a selector task that fails after a suspension: the thrown instance.
            Assert.That(UniTaskRules.SeenByTheHandler("MapSafe(completed UniTask<Result>, selector)", h => Completed(Ok).MapSafe(selector, h)), Is.SameAs(thrown),
                "MapSafe(completed UniTask<Result>, selector)");
            Assert.That(UniTaskRules.SeenByTheHandler("MapSafe(pending UniTask<Result>, selector)", h => receiver2.Task.MapSafe(selector, h), () => receiver2.SetResult(Ok)), Is.SameAs(thrown),
                "MapSafe(pending UniTask<Result>, selector)");
            Assert.That(UniTaskRules.SeenByTheHandler("MapSafe(Result, async selector whose pending task fails)", h => Ok.MapSafe(x => selectorTask.Task, h), () => selectorTask.SetException(thrown)), Is.SameAs(thrown),
                "MapSafe(Result, async selector whose pending task fails)");
        }

        [Test]
        public void MapSafe_UniTask_Safe_AHandlerThatThrows_FaultsTheReturnedTask()
        {
            var boom = new InvalidOperationException("selector");
            var handlerBoom = new ArgumentException("handler");
            Func<int, int> selector = x => throw boom;
            Func<int, UniTask<int>> asyncSelector = x => throw boom;
            Func<Exception, string> handler = e => throw handlerBoom;
            var faulted = Outcome<Result<int, string>>.Faulted(handlerBoom);

            Expect.Equal(UniTaskProbe.Observe(() => Ok.MapSafe(asyncSelector, handler)).Outcome, faulted, "MapSafe(Result, async selector)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).MapSafe(selector, handler)).Outcome, faulted, "MapSafe(UniTask<Result>, selector)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).MapSafe(asyncSelector, handler)).Outcome, faulted, "MapSafe(UniTask<Result>, async selector)");
        }

        [Test]
        public void MapSafe_UniTask_Safe_ANullHandler_FaultsTheTaskOnlyWhenAnExceptionIsHandled()
        {
            Func<Exception, string> handler = null;
            Func<int, int> selector = x => throw new InvalidOperationException("selector");
            Func<int, UniTask<int>> asyncSelector = x => throw new InvalidOperationException("selector");

            Expect.Equal(UniTaskProbe.Observe(() => Ok.MapSafe(x => ManualUniTask<int>.Completed(7), handler)).Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(7)), "nothing to handle");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).MapSafe(selector, handler)).Outcome, Outcome<Result<int, string>>.OfValue(Err), "off-path");

            foreach (var outcome in new[]
                     {
                         UniTaskProbe.Observe(() => Ok.MapSafe(asyncSelector, handler)).Outcome,
                         UniTaskProbe.Observe(() => Completed(Ok).MapSafe(selector, handler)).Outcome,
                         UniTaskProbe.Observe(() => Completed(Ok).MapSafe(asyncSelector, handler)).Outcome,
                     })
            {
                Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "a faulted task, not a synchronous throw (A1)");
                Assert.That(outcome.Exception, Is.TypeOf<NullReferenceException>());
            }
        }

        [Test]
        public void MapSafe_UniTask_Safe_ANullSelector_IsConverted_OnSuccessOnly()
        {
            Func<int, int> selector = null;
            Func<int, UniTask<int>> asyncSelector = null;
            Func<Exception, string> typeName = e => e.GetType().Name;
            var converted = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("NullReferenceException"));
            var offPath = Outcome<Result<int, string>>.OfValue(Err);

            Expect.Equal(UniTaskProbe.Observe(() => Ok.MapSafe(asyncSelector, typeName)).Outcome, converted, "MapSafe(Result, async selector)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).MapSafe(selector, typeName)).Outcome, converted, "MapSafe(UniTask<Result>, selector)");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Ok).MapSafe(asyncSelector, typeName)).Outcome, converted, "MapSafe(UniTask<Result>, async selector)");
            Expect.Equal(UniTaskProbe.Observe(() => Err.MapSafe(asyncSelector, typeName)).Outcome, offPath, "MapSafe(Result, async selector), failure");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).MapSafe(selector, typeName)).Outcome, offPath, "MapSafe(UniTask<Result>, selector), failure");
            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).MapSafe(asyncSelector, typeName)).Outcome, offPath, "MapSafe(UniTask<Result>, async selector), failure");
        }

        // ---- UniTask: every exception path of every overload, pinned before #99 removed the async lambda ------

        /// <summary>
        /// Every way through the three UniTask overloads in which the selector fails with <paramref name="thrown"/>: a value receiver
        /// with an async selector (3 cases), a completed or pending receiver task with a synchronous selector (2), and with an
        /// async selector (6). Each call creates its own sources.
        /// </summary>
        private static List<SafeCase<UniTask<Result<int, string>>>> UniTaskCases(Exception thrown)
        {
            var cases = new List<SafeCase<UniTask<Result<int, string>>>>();
            Func<int, int> throws = x => throw thrown;
            var asyncFailures = new[] { CallbackFailure.ThrowsBeforeItsTask, CallbackFailure.CompletedTaskFails, CallbackFailure.PendingTaskFails };

            foreach (var failure in asyncFailures)
            {
                var selector = FailingSelector_UniTask(failure, thrown, out var releaseSelector);
                cases.Add(new SafeCase<UniTask<Result<int, string>>>(
                    "MapSafe(Result, async selector " + FailureText(failure) + ")", false, failure, h => Ok.MapSafe(selector, h), releaseSelector));
            }

            cases.Add(new SafeCase<UniTask<Result<int, string>>>(
                "MapSafe(completed UniTask<Result>, selector that throws)", false, CallbackFailure.Throws, h => Completed(Ok).MapSafe(throws, h), null));
            var receiver = new ManualUniTask<Result<int, string>>();
            cases.Add(new SafeCase<UniTask<Result<int, string>>>(
                "MapSafe(pending UniTask<Result>, selector that throws)", true, CallbackFailure.Throws, h => receiver.Task.MapSafe(throws, h), () => receiver.SetResult(Ok)));

            foreach (var failure in asyncFailures)
            {
                var completedSelector = FailingSelector_UniTask(failure, thrown, out var releaseCompleted);
                cases.Add(new SafeCase<UniTask<Result<int, string>>>(
                    "MapSafe(completed UniTask<Result>, async selector " + FailureText(failure) + ")", false, failure,
                    h => Completed(Ok).MapSafe(completedSelector, h), releaseCompleted));

                var pendingReceiver = new ManualUniTask<Result<int, string>>();
                var pendingSelector = FailingSelector_UniTask(failure, thrown, out var releasePending);
                cases.Add(new SafeCase<UniTask<Result<int, string>>>(
                    "MapSafe(pending UniTask<Result>, async selector " + FailureText(failure) + ")", true, failure,
                    h => pendingReceiver.Task.MapSafe(pendingSelector, h),
                    () =>
                    {
                        pendingReceiver.SetResult(Ok);
                        if (releasePending != null) releasePending();
                    }));
            }

            return cases;
        }

        /// <summary>An async selector that fails with <paramref name="thrown"/> in the given way; <paramref name="release"/> fails its pending task.</summary>
        private static Func<int, UniTask<int>> FailingSelector_UniTask(CallbackFailure failure, Exception thrown, out Action release)
        {
            release = null;
            if (failure == CallbackFailure.ThrowsBeforeItsTask) return x => throw thrown;
            if (failure == CallbackFailure.CompletedTaskFails) return x => ManualUniTask<int>.Faulted(thrown);

            var task = new ManualUniTask<int>();
            release = () => task.SetException(thrown);
            return x => task.Task;
        }

        [Test]
        public void MapSafe_UniTask_Safe_TheHandlerReceivesTheThrownInstance_InEveryOverloadAndInputState_Issue99()
        {
            var boom = new InvalidOperationException("boom");

            foreach (var c in UniTaskCases(boom))
            {
                Assert.That(UniTaskRules.SeenByTheHandler(c.Name, c.Call, c.Release), Is.SameAs(boom), c.Name);
            }
        }

        /// <summary>
        /// #286: on its way to the handler, MapSafe captures and rethrows the selector's exception only when it is a cancellation
        /// (X7). Every capture and rethrow of one instance adds frames to its stack trace, without bound on IL2CPP, so a selector
        /// that throws the same instance on every call made that trace grow on every call. Only the cases in which the selector
        /// itself throws: a task that fails has captured the exception already. The trace the handler receives names no frame
        /// of <see cref="UniTaskRethrowSite"/> (which .NET shows, where the trace does not grow), and keeps its length from call to
        /// call (Mono and IL2CPP).
        /// </summary>
        [Test]
        public void MapSafe_UniTask_Safe_AnInstanceThrownOnEveryCall_ReachesTheHandlerWithoutARethrow_Issue286()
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

            Assert.That(lengths[0].Count, Is.EqualTo(5), "cases in which the selector throws");
            CollectionAssert.AreEqual(lengths[0], lengths[lengths.Length - 1], "length of the stack trace the handler receives, first and last call");
        }

        /// <summary>
        /// #286: an exception of the handler leaves MapSafe as it was thrown, and the returned task faults with it: it is captured
        /// once, by the method builder or by UniTask.FromException, as it is when it leaves an async method, and not a second
        /// time on the way. The handler runs in the frame of <see cref="UniTaskRethrowSite"/>, so the trace names it once.
        /// </summary>
        [Test]
        public void MapSafe_UniTask_Safe_AHandlerThatThrows_ItsExceptionIsRethrownOnce_InEveryOverloadAndInputState_Issue286()
        {
            foreach (var c in UniTaskCases(new InvalidOperationException("selector")))
            {
                var thrownByTheHandler = new ArgumentException("handler");
                var outcome = UniTaskRules.WithAThrowingHandler(c.Name, c.Call, thrownByTheHandler, c.Release);

                Expect.Equal(outcome, Outcome<Result<int, string>>.Faulted(thrownByTheHandler), c.Name);
                Assert.That(FramesNaming(outcome.Exception, UniTaskRethrowSite), Is.LessThanOrEqualTo(1), c.Name + ": rethrown on its way to the caller");
            }
        }

        [Test]
        public void MapSafe_UniTask_X7_WhatTheHandlerReceivesForACancellation_InEveryOverloadAndInputState_Issue78()
        {
            // A cancellation that ends the async selector's part of the call before anything was pending reaches the handler as a
            // new instance with the same token (X7, #78): one the selector throws before it returns its task, and one carried by a
            // task that had already failed when the selector returned it. A synchronous selector, and a task that was pending when
            // it was awaited: the thrown instance.
            var thrown = UniTaskRules.Cancellation("MapSafe X7 matrix token");

            foreach (var c in UniTaskCases(thrown))
            {
                var seen = UniTaskRules.SeenByTheHandler(c.Name, c.Call, c.Release);
                if (c.CallbackIsAsync && !c.CallbackPending) UniTaskRules.IsANewInstanceWithTheSameToken(seen, thrown, c.Name);
                else Assert.That(seen, Is.SameAs(thrown), c.Name + ": expected the thrown instance (X7, #78)");
            }
        }

        [Test]
        public void MapSafe_UniTask_Safe_AHandlerThatThrows_FaultsTheTaskWithItsInstance_InEveryOverloadAndInputState_Issue99()
        {
            var handlerBoom = new ArgumentException("handler");

            foreach (var c in UniTaskCases(new InvalidOperationException("selector")))
            {
                Expect.Equal(UniTaskRules.WithAThrowingHandler(c.Name, c.Call, handlerBoom, c.Release), Outcome<Result<int, string>>.Faulted(handlerBoom), c.Name);
            }
        }

        [Test]
        public void MapSafe_UniTask_X7_AHandlerThatThrowsACancellation_CancelsTheTask_InEveryOverloadAndInputState_Issue78()
        {
            // The handler's cancellation leaves the method that called the handler. When that method had not suspended, UniTask
            // replaces the instance (X7, #78). Before #99 that method is Result.Of for an async selector, so the receiver task
            // does not count: only whether the selector's task was pending.
            var thrownByTheHandler = UniTaskRules.Cancellation("MapSafe X7 handler token");

            foreach (var c in UniTaskCases(new InvalidOperationException("selector")))
            {
                var outcome = UniTaskRules.WithAThrowingHandler(c.Name, c.Call, thrownByTheHandler, c.Release);

                Expect.Equal(outcome, Outcome<Result<int, string>>.Canceled(thrownByTheHandler.CancellationToken), c.Name);
                var suspended = c.CallbackIsAsync ? c.CallbackPending : c.ReceiverPending;
                if (suspended) Assert.That(outcome.Exception, Is.SameAs(thrownByTheHandler), c.Name + ": expected the thrown instance (X7, #78)");
                else UniTaskRules.IsANewInstanceWithTheSameToken(outcome.Exception, thrownByTheHandler, c.Name);
            }
        }

        [Test]
        public void MapSafe_UniTask_S3_AFailedReceiver_RunsNeitherCallback_AndKeepsItsError_InEveryOverloadAndInputState_Issue99()
        {
            foreach (var receiver in new[] { Err, default(Result<int, string>) })
            {
                var trace = new Trace();
                Func<int, int> selector = x =>
                {
                    trace.Add("selector", x);
                    return x;
                };
                Func<int, UniTask<int>> asyncSelector = x =>
                {
                    trace.Add("async selector", x);
                    return ManualUniTask<int>.Completed(x);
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

                Expect.Equal(UniTaskProbe.Observe(() => receiver.MapSafe(asyncSelector, handler)).Outcome, expected, "MapSafe(Result, async selector)" + text);
                Expect.Equal(UniTaskProbe.Observe(() => Completed(receiver).MapSafe(selector, handler)).Outcome, expected, "MapSafe(completed UniTask<Result>, selector)" + text);
                Expect.Equal(UniTaskProbe.Observe(() => Completed(receiver).MapSafe(asyncSelector, handler)).Outcome, expected, "MapSafe(completed UniTask<Result>, async selector)" + text);

                var probe = UniTaskProbe.Observe(() => pending.Task.MapSafe(selector, handler));
                pending.SetResult(receiver);
                Expect.Equal(probe.Outcome, expected, "MapSafe(pending UniTask<Result>, selector)" + text);

                var probe2 = UniTaskProbe.Observe(() => pending2.Task.MapSafe(asyncSelector, handler));
                pending2.SetResult(receiver);
                Expect.Equal(probe2.Outcome, expected, "MapSafe(pending UniTask<Result>, async selector)" + text);

                Assert.That(trace.Count, Is.EqualTo(0), "a callback ran off-path" + text + ": " + trace);
            }
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable ---------------------------------------------------------------------------

        [Test]
        public void MapSafe_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                "Result.MapSafe", AsyncReceivers, Doubled,
                (r, f) => r.MapSafe(f, ErrorOf),
                (r, f) => r.MapSafe(f, ErrorOf),
                (r, f) => r.MapSafe(f, ErrorOf),
                (r, f) => r.MapSafe(f, ErrorOf));
        }

        [Test]
        public void MapSafe_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheSelectorsTaskOnlyOnSuccess()
        {
            var mapped = Result<int, string>.Success(10);

            AwaitableRules.CallbackTaskAwaitedOnce("MapSafe(Result, async selector), success", 10, true, selector => Ok.MapSafe(x => selector(), ErrorOf), mapped);
            AwaitableRules.CallbackTaskAwaitedOnce("MapSafe(Result, async selector), failure", 10, false, selector => Err.MapSafe(x => selector(), ErrorOf), Err);
            AwaitableRules.ReceiverAwaitedOnce("MapSafe(Awaitable<Result>, selector), success", Ok, t => t.MapSafe(x => 10, ErrorOf), mapped);
            AwaitableRules.ReceiverAwaitedOnce("MapSafe(Awaitable<Result>, selector), failure", Err, t => t.MapSafe(x => 10, ErrorOf), Err);
            AwaitableRules.BothAwaitedOnce("MapSafe(Awaitable<Result>, async selector), success", Ok, 10, true, (t, selector) => t.MapSafe(x => selector(), ErrorOf), mapped);
            AwaitableRules.BothAwaitedOnce("MapSafe(Awaitable<Result>, async selector), failure", Err, 10, false, (t, selector) => t.MapSafe(x => selector(), ErrorOf), Err);
        }

        [Test]
        public void MapSafe_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var expected = receiver.MapSafe(x => Doubled(x), ErrorOf);
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("MapSafe(Result, async selector)" + text,
                    () => receiver.MapSafe(x => ManualAwaitable<int>.Completed(Doubled(x)), ErrorOf), expected);
                AwaitableRules.CompletesSynchronously("MapSafe(Awaitable<Result>, selector)" + text,
                    () => AwaitableRules.Completed(receiver).MapSafe(x => Doubled(x), ErrorOf), expected);
                AwaitableRules.CompletesSynchronously("MapSafe(Awaitable<Result>, async selector)" + text,
                    () => AwaitableRules.Completed(receiver).MapSafe(x => ManualAwaitable<int>.Completed(Doubled(x)), ErrorOf), expected);
            }
        }

        [Test]
        public void MapSafe_Awaitable_X2_ACancellationOfTheSelector_BecomesAFailure_TheTaskIsNotCanceled_Issue59()
        {
            // Declared deviation X2 (#59): A4 lets a cancellation propagate; the Safe family hands it to the handler.
            var token = CancelTokens.Create("MapSafe X2 token");
            var thrown = new OperationCanceledException(token);
            Func<int, int> selector = x => throw thrown;
            Func<int, Awaitable<int>> asyncSelector = x => throw thrown;
            var pending = new ManualAwaitable<int>();
            var pending2 = new ManualAwaitable<int>();

            void Converted(string overload, Func<Func<Exception, string>, Awaitable<Result<int, string>>> call, Action release = null)
            {
                AwaitableRules.IsACancellationWithTheToken(AwaitableRules.SeenByTheHandler(overload, call, release), token, overload);
            }

            Converted("MapSafe(Result, async selector whose task is canceled)", h => Ok.MapSafe(x => ManualAwaitable<int>.Canceled(token), h));
            Converted("MapSafe(Result, async selector whose pending task is canceled)", h => Ok.MapSafe(x => pending.Task, h), () => pending.SetCanceled(token));
            Converted("MapSafe(Result, async selector that throws it)", h => Ok.MapSafe(asyncSelector, h));
            Converted("MapSafe(Awaitable<Result>, selector that throws it)", h => AwaitableRules.Completed(Ok).MapSafe(selector, h));
            Converted("MapSafe(Awaitable<Result>, async selector whose task is canceled)", h => AwaitableRules.Completed(Ok).MapSafe(x => ManualAwaitable<int>.Canceled(token), h));
            Converted("MapSafe(Awaitable<Result>, async selector whose pending task is canceled)", h => AwaitableRules.Completed(Ok).MapSafe(x => pending2.Task, h), () => pending2.SetCanceled(token));
            Converted("MapSafe(Awaitable<Result>, async selector that throws it)", h => AwaitableRules.Completed(Ok).MapSafe(asyncSelector, h));
        }

        [Test]
        public void MapSafe_Awaitable_X7_TheHandlerReceivesTheThrownInstance_WhateverTheReceiver_Issue78()
        {
            // X7 does not apply to Awaitable: an async Awaitable method keeps the thrown OperationCanceledException instance
            // even when it ends before suspending, so the handler receives the thrown instance in every case (#78).
            var thrown = AwaitableRules.Cancellation("MapSafe X7 token");
            Func<int, int> selector = x => throw thrown;
            Func<int, Awaitable<int>> asyncSelector = x => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();
            var selectorTask = new ManualAwaitable<int>();

            Assert.That(AwaitableRules.SeenByTheHandler("MapSafe(Result, async selector)", h => Ok.MapSafe(asyncSelector, h)), Is.SameAs(thrown),
                "MapSafe(Result, async selector)");
            Assert.That(AwaitableRules.SeenByTheHandler("MapSafe(completed Awaitable<Result>, async selector)", h => AwaitableRules.Completed(Ok).MapSafe(asyncSelector, h)), Is.SameAs(thrown),
                "MapSafe(completed Awaitable<Result>, async selector)");
            Assert.That(AwaitableRules.SeenByTheHandler("MapSafe(pending Awaitable<Result>, async selector)", h => receiver.Task.MapSafe(asyncSelector, h), () => receiver.SetResult(Ok)), Is.SameAs(thrown),
                "MapSafe(pending Awaitable<Result>, async selector)");
            Assert.That(AwaitableRules.SeenByTheHandler("MapSafe(completed Awaitable<Result>, selector)", h => AwaitableRules.Completed(Ok).MapSafe(selector, h)), Is.SameAs(thrown),
                "MapSafe(completed Awaitable<Result>, selector)");
            Assert.That(AwaitableRules.SeenByTheHandler("MapSafe(pending Awaitable<Result>, selector)", h => receiver2.Task.MapSafe(selector, h), () => receiver2.SetResult(Ok)), Is.SameAs(thrown),
                "MapSafe(pending Awaitable<Result>, selector)");
            Assert.That(AwaitableRules.SeenByTheHandler("MapSafe(Result, async selector whose pending task fails)", h => Ok.MapSafe(x => selectorTask.Task, h), () => selectorTask.SetException(thrown)), Is.SameAs(thrown),
                "MapSafe(Result, async selector whose pending task fails)");
        }

        [Test]
        public void MapSafe_Awaitable_Safe_AHandlerThatThrows_FaultsTheReturnedTask()
        {
            var boom = new InvalidOperationException("selector");
            var handlerBoom = new ArgumentException("handler");
            Func<int, int> selector = x => throw boom;
            Func<int, Awaitable<int>> asyncSelector = x => throw boom;
            Func<Exception, string> handler = e => throw handlerBoom;
            var faulted = Outcome<Result<int, string>>.Faulted(handlerBoom);

            Expect.Equal(AwaitableProbe.Observe(() => Ok.MapSafe(asyncSelector, handler)).Outcome, faulted, "MapSafe(Result, async selector)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).MapSafe(selector, handler)).Outcome, faulted, "MapSafe(Awaitable<Result>, selector)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).MapSafe(asyncSelector, handler)).Outcome, faulted, "MapSafe(Awaitable<Result>, async selector)");
        }

        [Test]
        public void MapSafe_Awaitable_Safe_ANullHandler_FaultsTheTaskOnlyWhenAnExceptionIsHandled()
        {
            Func<Exception, string> handler = null;
            Func<int, int> selector = x => throw new InvalidOperationException("selector");
            Func<int, Awaitable<int>> asyncSelector = x => throw new InvalidOperationException("selector");

            Expect.Equal(AwaitableProbe.Observe(() => Ok.MapSafe(x => ManualAwaitable<int>.Completed(7), handler)).Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(7)), "nothing to handle");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).MapSafe(selector, handler)).Outcome, Outcome<Result<int, string>>.OfValue(Err), "off-path");

            foreach (var outcome in new[]
                     {
                         AwaitableProbe.Observe(() => Ok.MapSafe(asyncSelector, handler)).Outcome,
                         AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).MapSafe(selector, handler)).Outcome,
                         AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).MapSafe(asyncSelector, handler)).Outcome,
                     })
            {
                Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "a faulted task, not a synchronous throw (A1)");
                Assert.That(outcome.Exception, Is.TypeOf<NullReferenceException>());
            }
        }

        [Test]
        public void MapSafe_Awaitable_Safe_ANullSelector_IsConverted_OnSuccessOnly()
        {
            Func<int, int> selector = null;
            Func<int, Awaitable<int>> asyncSelector = null;
            Func<Exception, string> typeName = e => e.GetType().Name;
            var converted = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("NullReferenceException"));
            var offPath = Outcome<Result<int, string>>.OfValue(Err);

            Expect.Equal(AwaitableProbe.Observe(() => Ok.MapSafe(asyncSelector, typeName)).Outcome, converted, "MapSafe(Result, async selector)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).MapSafe(selector, typeName)).Outcome, converted, "MapSafe(Awaitable<Result>, selector)");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Ok).MapSafe(asyncSelector, typeName)).Outcome, converted, "MapSafe(Awaitable<Result>, async selector)");
            Expect.Equal(AwaitableProbe.Observe(() => Err.MapSafe(asyncSelector, typeName)).Outcome, offPath, "MapSafe(Result, async selector), failure");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).MapSafe(selector, typeName)).Outcome, offPath, "MapSafe(Awaitable<Result>, selector), failure");
            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).MapSafe(asyncSelector, typeName)).Outcome, offPath, "MapSafe(Awaitable<Result>, async selector), failure");
        }

        // ---- Awaitable: every exception path of every overload, pinned before #99 removed the async lambda ------

        /// <summary>
        /// Every way through the three Awaitable overloads in which the selector fails with <paramref name="thrown"/>: a value receiver
        /// with an async selector (3 cases), a completed or pending receiver task with a synchronous selector (2), and with an
        /// async selector (6). Each call creates its own sources.
        /// </summary>
        private static List<SafeCase<Awaitable<Result<int, string>>>> AwaitableCases(Exception thrown)
        {
            var cases = new List<SafeCase<Awaitable<Result<int, string>>>>();
            Func<int, int> throws = x => throw thrown;
            var asyncFailures = new[] { CallbackFailure.ThrowsBeforeItsTask, CallbackFailure.CompletedTaskFails, CallbackFailure.PendingTaskFails };

            foreach (var failure in asyncFailures)
            {
                var selector = FailingSelector_Awaitable(failure, thrown, out var releaseSelector);
                cases.Add(new SafeCase<Awaitable<Result<int, string>>>(
                    "MapSafe(Result, async selector " + FailureText(failure) + ")", false, failure, h => Ok.MapSafe(selector, h), releaseSelector));
            }

            cases.Add(new SafeCase<Awaitable<Result<int, string>>>(
                "MapSafe(completed Awaitable<Result>, selector that throws)", false, CallbackFailure.Throws, h => AwaitableRules.Completed(Ok).MapSafe(throws, h), null));
            var receiver = new ManualAwaitable<Result<int, string>>();
            cases.Add(new SafeCase<Awaitable<Result<int, string>>>(
                "MapSafe(pending Awaitable<Result>, selector that throws)", true, CallbackFailure.Throws, h => receiver.Task.MapSafe(throws, h), () => receiver.SetResult(Ok)));

            foreach (var failure in asyncFailures)
            {
                var completedSelector = FailingSelector_Awaitable(failure, thrown, out var releaseCompleted);
                cases.Add(new SafeCase<Awaitable<Result<int, string>>>(
                    "MapSafe(completed Awaitable<Result>, async selector " + FailureText(failure) + ")", false, failure,
                    h => AwaitableRules.Completed(Ok).MapSafe(completedSelector, h), releaseCompleted));

                var pendingReceiver = new ManualAwaitable<Result<int, string>>();
                var pendingSelector = FailingSelector_Awaitable(failure, thrown, out var releasePending);
                cases.Add(new SafeCase<Awaitable<Result<int, string>>>(
                    "MapSafe(pending Awaitable<Result>, async selector " + FailureText(failure) + ")", true, failure,
                    h => pendingReceiver.Task.MapSafe(pendingSelector, h),
                    () =>
                    {
                        pendingReceiver.SetResult(Ok);
                        if (releasePending != null) releasePending();
                    }));
            }

            return cases;
        }

        /// <summary>An async selector that fails with <paramref name="thrown"/> in the given way; <paramref name="release"/> fails its pending task.</summary>
        private static Func<int, Awaitable<int>> FailingSelector_Awaitable(CallbackFailure failure, Exception thrown, out Action release)
        {
            release = null;
            if (failure == CallbackFailure.ThrowsBeforeItsTask) return x => throw thrown;
            if (failure == CallbackFailure.CompletedTaskFails) return x => ManualAwaitable<int>.Faulted(thrown);

            var task = new ManualAwaitable<int>();
            release = () => task.SetException(thrown);
            return x => task.Task;
        }

        [Test]
        public void MapSafe_Awaitable_Safe_TheHandlerReceivesTheThrownInstance_InEveryOverloadAndInputState_Issue99()
        {
            var boom = new InvalidOperationException("boom");

            foreach (var c in AwaitableCases(boom))
            {
                Assert.That(AwaitableRules.SeenByTheHandler(c.Name, c.Call, c.Release), Is.SameAs(boom), c.Name);
            }
        }

        /// <summary>
        /// #286: MapSafe calls the async selector itself, inside its try, and awaits only the Awaitable it returns, in
        /// <see cref="AwaitableRethrowSite"/>: a selector that throws before it returns its Awaitable, like a synchronous one,
        /// reaches the handler as it was thrown. Until #286 the async selector was called inside that async method, whose builder
        /// captured the exception, and MapSafe rethrew it; every capture and rethrow of one instance adds frames to its stack
        /// trace, without bound on IL2CPP. The trace the handler receives names no frame of <see cref="AwaitableRethrowSite"/>
        /// (which .NET shows, where the trace does not grow), and keeps its length from call to call (Mono and IL2CPP).
        /// </summary>
        [Test]
        public void MapSafe_Awaitable_Safe_AnInstanceThrownOnEveryCall_ReachesTheHandlerWithoutARethrow_Issue286()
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

            Assert.That(lengths[0].Count, Is.EqualTo(5), "cases in which the selector throws");
            CollectionAssert.AreEqual(lengths[0], lengths[lengths.Length - 1], "length of the stack trace the handler receives, first and last call");
        }

        /// <summary>
        /// #286: an exception of the handler leaves MapSafe as it was thrown, and the returned Awaitable faults with it: it is
        /// captured once, by MapSafe's method builder, as it is when it leaves an async method, and not a second time on the way.
        /// The handler runs in MapSafe's own frame, outside <see cref="AwaitableRethrowSite"/>. Not counted: a selector whose Awaitable
        /// was pending, whose completion resumes the call inside the continuation of <see cref="AwaitableRethrowSite"/>, so
        /// IL2CPP, which records the whole stack at a throw, shows its frames without any rethrow.
        /// </summary>
        [Test]
        public void MapSafe_Awaitable_Safe_AHandlerThatThrows_ItsExceptionIsRethrownOnce_InEveryOverloadAndInputState_Issue286()
        {
            foreach (var c in AwaitableCases(new InvalidOperationException("selector")))
            {
                var thrownByTheHandler = new ArgumentException("handler");
                var outcome = AwaitableRules.WithAThrowingHandler(c.Name, c.Call, thrownByTheHandler, c.Release);

                Expect.Equal(outcome, Outcome<Result<int, string>>.Faulted(thrownByTheHandler), c.Name);
                if (c.Failure == CallbackFailure.PendingTaskFails) continue;
                Assert.That(FramesNaming(outcome.Exception, AwaitableRethrowSite), Is.EqualTo(0), c.Name + ": rethrown on its way to the caller");
            }
        }

        [Test]
        public void MapSafe_Awaitable_X7_WhatTheHandlerReceivesForACancellation_InEveryOverloadAndInputState_Issue78()
        {
            // X7 does not apply to Awaitable: the handler receives the thrown instance in every case (#78).
            var thrown = AwaitableRules.Cancellation("MapSafe X7 matrix token");

            foreach (var c in AwaitableCases(thrown))
            {
                Assert.That(AwaitableRules.SeenByTheHandler(c.Name, c.Call, c.Release), Is.SameAs(thrown), c.Name + ": expected the thrown instance (#78)");
            }
        }

        [Test]
        public void MapSafe_Awaitable_Safe_AHandlerThatThrows_FaultsTheTaskWithItsInstance_InEveryOverloadAndInputState_Issue99()
        {
            var handlerBoom = new ArgumentException("handler");

            foreach (var c in AwaitableCases(new InvalidOperationException("selector")))
            {
                Expect.Equal(AwaitableRules.WithAThrowingHandler(c.Name, c.Call, handlerBoom, c.Release), Outcome<Result<int, string>>.Faulted(handlerBoom), c.Name);
            }
        }

        [Test]
        public void MapSafe_Awaitable_X7_AHandlerThatThrowsACancellation_CancelsTheTask_InEveryOverloadAndInputState_Issue78()
        {
            // X7 does not apply to Awaitable: the handler's cancellation leaves the call as the thrown instance in every case (#78).
            var thrownByTheHandler = AwaitableRules.Cancellation("MapSafe X7 handler token");

            foreach (var c in AwaitableCases(new InvalidOperationException("selector")))
            {
                var outcome = AwaitableRules.WithAThrowingHandler(c.Name, c.Call, thrownByTheHandler, c.Release);

                Expect.Equal(outcome, Outcome<Result<int, string>>.Canceled(thrownByTheHandler.CancellationToken), c.Name);
                Assert.That(outcome.Exception, Is.SameAs(thrownByTheHandler), c.Name + ": expected the thrown instance (#78)");
            }
        }

        [Test]
        public void MapSafe_Awaitable_S3_AFailedReceiver_RunsNeitherCallback_AndKeepsItsError_InEveryOverloadAndInputState_Issue99()
        {
            foreach (var receiver in new[] { Err, default(Result<int, string>) })
            {
                var trace = new Trace();
                Func<int, int> selector = x =>
                {
                    trace.Add("selector", x);
                    return x;
                };
                Func<int, Awaitable<int>> asyncSelector = x =>
                {
                    trace.Add("async selector", x);
                    return ManualAwaitable<int>.Completed(x);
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

                Expect.Equal(AwaitableProbe.Observe(() => receiver.MapSafe(asyncSelector, handler)).Outcome, expected, "MapSafe(Result, async selector)" + text);
                Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(receiver).MapSafe(selector, handler)).Outcome, expected, "MapSafe(completed Awaitable<Result>, selector)" + text);
                Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(receiver).MapSafe(asyncSelector, handler)).Outcome, expected, "MapSafe(completed Awaitable<Result>, async selector)" + text);

                var probe = AwaitableProbe.Observe(() => pending.Task.MapSafe(selector, handler));
                pending.SetResult(receiver);
                Expect.Equal(probe.Outcome, expected, "MapSafe(pending Awaitable<Result>, selector)" + text);

                var probe2 = AwaitableProbe.Observe(() => pending2.Task.MapSafe(asyncSelector, handler));
                pending2.SetResult(receiver);
                Expect.Equal(probe2.Outcome, expected, "MapSafe(pending Awaitable<Result>, async selector)" + text);

                Assert.That(trace.Count, Is.EqualTo(0), "a callback ran off-path" + text + ": " + trace);
            }
        }
#endif
    }
}
