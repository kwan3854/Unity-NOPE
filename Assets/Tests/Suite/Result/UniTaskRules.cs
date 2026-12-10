#if NOPE_UNITASK
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Checks of the asynchronous rules of behavior-contract.md (section 3) that the sync ≡ async matrix does
    /// not express, for the hand-written UniTask tests of the Result families:
    /// A5 (each input task is awaited at most once, and only when it is needed), A6 (with completed inputs the
    /// returned task is already completed) and X7 (#78: which OperationCanceledException instance comes out).
    /// Each check names the overload in its failure message.
    /// </summary>
    internal static class UniTaskRules
    {
        // ---- A6 ----------------------------------------------------------------------------------

        /// <summary>A6: every input is already completed, so the returned task must be completed when the call returns.</summary>
        public static void CompletesSynchronously<T>(string overload, Func<UniTask<T>> call, T expected)
        {
            var probe = UniTaskProbe.Observe(call);

            Expect.Equal(probe.Outcome, Outcome<T>.OfValue(expected), overload);
            Assert.That(probe.CompletedSynchronously, Is.True, overload + ": the inputs were completed, but the returned task was still pending when the call returned (A6)");
        }

        // ---- A5 ----------------------------------------------------------------------------------

        /// <summary>
        /// A5 for (task receiver, synchronous callback): the receiver task is pending when the call starts and must be
        /// awaited exactly once; the method completes only after it.
        /// </summary>
        public static void ReceiverAwaitedOnce<TSrc, TOut>(string overload, TSrc receiver, Func<UniTask<TSrc>, UniTask<TOut>> call, TOut expected)
        {
            var source = new ManualUniTask<TSrc>();

            var probe = UniTaskProbe.Observe(() => call(source.Task));

            Assert.That(probe.IsPending, Is.True, overload + ": completed before its receiver task");
            source.SetResult(receiver);
            Expect.Equal(probe.Outcome, Outcome<TOut>.OfValue(expected), overload);
            Assert.That(source.AwaitCount, Is.EqualTo(1), overload + ": awaits of the receiver task");
        }

        /// <summary>
        /// A5 for (receiver, asynchronous callback that returns a value): the callback's task is pending and must be
        /// awaited exactly once when the callback runs; when it does not run, its task is never created.
        /// </summary>
        public static void CallbackTaskAwaitedOnce<TCb, TOut>(
            string overload, TCb callbackResult, bool callbackRuns, Func<Func<UniTask<TCb>>, UniTask<TOut>> call, TOut expected)
        {
            var callbackTask = new ManualUniTask<TCb>();
            var created = 0;

            var probe = UniTaskProbe.Observe(() => call(() =>
            {
                created++;
                return callbackTask.Task;
            }));

            ReleaseCallback(overload, probe, created, callbackRuns, () => callbackTask.SetResult(callbackResult));
            Expect.Equal(probe.Outcome, Outcome<TOut>.OfValue(expected), overload);
            Assert.That(callbackTask.AwaitCount, Is.EqualTo(callbackRuns ? 1 : 0), overload + ": awaits of the callback's task");
        }

        /// <summary>As <see cref="CallbackTaskAwaitedOnce{TCb,TOut}"/>, for an asynchronous action (a plain UniTask).</summary>
        public static void ActionTaskAwaitedOnce<TOut>(string overload, bool actionRuns, Func<Func<UniTask>, UniTask<TOut>> call, TOut expected)
        {
            var actionTask = new ManualUniTask();
            var created = 0;

            var probe = UniTaskProbe.Observe(() => call(() =>
            {
                created++;
                return actionTask.Task;
            }));

            ReleaseCallback(overload, probe, created, actionRuns, actionTask.SetResult);
            Expect.Equal(probe.Outcome, Outcome<TOut>.OfValue(expected), overload);
            Assert.That(actionTask.AwaitCount, Is.EqualTo(actionRuns ? 1 : 0), overload + ": awaits of the action's task");
        }

        /// <summary>
        /// A5 for (task receiver, asynchronous callback that returns a value): both tasks are pending; the receiver task
        /// is awaited once, before the callback runs, and the callback's task once, only when the callback runs.
        /// </summary>
        public static void BothAwaitedOnce<TSrc, TCb, TOut>(
            string overload, TSrc receiver, TCb callbackResult, bool callbackRuns, Func<UniTask<TSrc>, Func<UniTask<TCb>>, UniTask<TOut>> call, TOut expected)
        {
            var source = new ManualUniTask<TSrc>();
            var callbackTask = new ManualUniTask<TCb>();
            var created = 0;

            var probe = UniTaskProbe.Observe(() => call(source.Task, () =>
            {
                created++;
                return callbackTask.Task;
            }));

            Assert.That(probe.IsPending, Is.True, overload + ": completed before its receiver task");
            Assert.That(created, Is.EqualTo(0), overload + ": created the callback's task before the receiver task completed");
            source.SetResult(receiver);
            ReleaseCallback(overload, probe, created, callbackRuns, () => callbackTask.SetResult(callbackResult));
            Expect.Equal(probe.Outcome, Outcome<TOut>.OfValue(expected), overload);
            Assert.That(source.AwaitCount, Is.EqualTo(1), overload + ": awaits of the receiver task");
            Assert.That(callbackTask.AwaitCount, Is.EqualTo(callbackRuns ? 1 : 0), overload + ": awaits of the callback's task");
        }

        /// <summary>As <see cref="BothAwaitedOnce{TSrc,TCb,TOut}"/>, for an asynchronous action (a plain UniTask).</summary>
        public static void ReceiverAndActionTaskAwaitedOnce<TSrc, TOut>(
            string overload, TSrc receiver, bool actionRuns, Func<UniTask<TSrc>, Func<UniTask>, UniTask<TOut>> call, TOut expected)
        {
            var source = new ManualUniTask<TSrc>();
            var actionTask = new ManualUniTask();
            var created = 0;

            var probe = UniTaskProbe.Observe(() => call(source.Task, () =>
            {
                created++;
                return actionTask.Task;
            }));

            Assert.That(probe.IsPending, Is.True, overload + ": completed before its receiver task");
            Assert.That(created, Is.EqualTo(0), overload + ": created the action's task before the receiver task completed");
            source.SetResult(receiver);
            ReleaseCallback(overload, probe, created, actionRuns, actionTask.SetResult);
            Expect.Equal(probe.Outcome, Outcome<TOut>.OfValue(expected), overload);
            Assert.That(source.AwaitCount, Is.EqualTo(1), overload + ": awaits of the receiver task");
            Assert.That(actionTask.AwaitCount, Is.EqualTo(actionRuns ? 1 : 0), overload + ": awaits of the action's task");
        }

        private static void ReleaseCallback<TOut>(string overload, Probe<TOut> probe, int created, bool callbackRuns, Action release)
        {
            if (!callbackRuns)
            {
                Assert.That(created, Is.EqualTo(0), overload + ": created the callback's task off-path");
                return;
            }

            Assert.That(created, Is.EqualTo(1), overload + ": invocations of the callback");
            Assert.That(probe.IsPending, Is.True, overload + ": completed before the callback's task completed (not awaited)");
            release();
        }

        // ---- X7 (#78) ----------------------------------------------------------------------------

        /// <summary>
        /// A canceled token with this name, and an OperationCanceledException of a derived type with a message of its
        /// own, so that "the same instance", "a new instance with the same token" and "the base type" can be told apart.
        /// </summary>
        public static CallbackCanceledException Cancellation(string name)
        {
            return new CallbackCanceledException(CancelTokens.Create(name));
        }

        /// <summary>
        /// X7: the call ends before its first suspension (a value receiver or a completed receiver task, a callback that
        /// throws). The UniTask flavor hands out a new OperationCanceledException with the same token, the default message
        /// and the base type (behavior-contract.md, "X7 in detail").
        /// </summary>
        public static void ANewInstanceWithTheSameToken<T>(string overload, Func<UniTask<T>> call, OperationCanceledException thrown)
        {
            var probe = UniTaskProbe.Observe(call);

            Expect.Equal(probe.Outcome, Outcome<T>.Canceled(thrown.CancellationToken), overload);
            Assert.That(probe.Outcome.Exception, Is.Not.SameAs(thrown), overload + ": expected a new instance (X7, #78)");
            Assert.That(probe.Outcome.Exception.GetType(), Is.EqualTo(typeof(OperationCanceledException)), overload + ": the derived type is not kept (X7, #78)");
            HasTheDefaultMessage(probe.Outcome.Exception, thrown, overload);
        }

        /// <summary>
        /// X7: the call suspends on a pending input, and <paramref name="release"/> completes it; then a callback throws
        /// (or the input carries) <paramref name="thrown"/>. After a suspension the instance is rethrown.
        /// </summary>
        public static void TheSameInstanceAfterASuspension<T>(string overload, Func<UniTask<T>> call, Action release, OperationCanceledException thrown)
        {
            var probe = UniTaskProbe.Observe(call);

            Assert.That(probe.IsPending, Is.True, overload + ": completed before its pending input");
            release();
            Expect.Equal(probe.Outcome, Outcome<T>.Canceled(thrown.CancellationToken), overload);
            Assert.That(probe.Outcome.Exception, Is.SameAs(thrown), overload + ": expected the thrown instance (X7, #78)");
        }

        /// <summary>
        /// The Safe family: runs the call with a handler that records what it receives, checks that the handler ran once
        /// and that its error became the failure, and returns the exception the handler received.
        /// <paramref name="release"/> completes a pending input; null when every input is already completed.
        /// </summary>
        public static Exception SeenByTheHandler<T>(string overload, Func<Func<Exception, string>, UniTask<Result<T, string>>> call, Action release = null)
        {
            Exception seen = null;
            var calls = 0;

            var probe = UniTaskProbe.Observe(() => call(e =>
            {
                seen = e;
                calls++;
                return "handled";
            }));

            if (release != null)
            {
                Assert.That(probe.IsPending, Is.True, overload + ": completed before its pending input");
                release();
            }

            Expect.Equal(probe.Outcome, Outcome<Result<T, string>>.OfValue(Result<T, string>.Failure("handled")), overload);
            Assert.That(calls, Is.EqualTo(1), overload + ": invocations of the handler");
            return seen;
        }

        /// <summary>
        /// X7, the Safe family: the handler received a new OperationCanceledException with the token of <paramref name="thrown"/>,
        /// the default message and the base type.
        /// </summary>
        public static void IsANewInstanceWithTheSameToken(Exception seen, OperationCanceledException thrown, string overload)
        {
            Assert.That(seen, Is.InstanceOf<OperationCanceledException>(), overload + ": the handler received " + Describe.Exception(seen));
            Assert.That(seen, Is.Not.SameAs(thrown), overload + ": expected a new instance (X7, #78)");
            Assert.That(seen.GetType(), Is.EqualTo(typeof(OperationCanceledException)), overload + ": the derived type is not kept (X7, #78)");
            HasTheDefaultMessage(seen, thrown, overload);
            Assert.That(((OperationCanceledException)seen).CancellationToken, Is.EqualTo(thrown.CancellationToken), overload + ": the token");
        }

        /// <summary>
        /// X7: the new instance has the message of an OperationCanceledException created from the token alone (the runtime's
        /// default, which may be localized), not the message of <paramref name="thrown"/>.
        /// </summary>
        private static void HasTheDefaultMessage(Exception created, OperationCanceledException thrown, string overload)
        {
            Assert.That(created.Message, Is.Not.EqualTo(thrown.Message), overload + ": the thrown message is not kept (X7, #78)");
            Assert.That(created.Message, Is.EqualTo(new OperationCanceledException(thrown.CancellationToken).Message),
                overload + ": expected the default message (X7, #78)");
        }

        /// <summary>
        /// The Safe family: runs the call with a handler that throws <paramref name="thrownByTheHandler"/>, checks that the
        /// handler ran once, and returns the outcome of the returned task (#99). <paramref name="release"/> completes a
        /// pending input; null when every input is already completed.
        /// </summary>
        public static Outcome<Result<T, string>> WithAThrowingHandler<T>(
            string overload, Func<Func<Exception, string>, UniTask<Result<T, string>>> call, Exception thrownByTheHandler, Action release = null)
        {
            var calls = 0;

            var probe = UniTaskProbe.Observe(() => call(e =>
            {
                calls++;
                throw thrownByTheHandler;
            }));

            if (release != null)
            {
                Assert.That(probe.IsPending, Is.True, overload + ": completed before its pending input");
                release();
            }

            Assert.That(probe.IsCompleted, Is.True, overload + ": never completed");
            Assert.That(calls, Is.EqualTo(1), overload + ": invocations of the handler");
            return probe.Outcome;
        }

        /// <summary>X2, the Safe family: the handler received an OperationCanceledException with this token (the returned task is not canceled).</summary>
        public static void IsACancellationWithTheToken(Exception seen, CancellationToken token, string overload)
        {
            Assert.That(seen, Is.InstanceOf<OperationCanceledException>(), overload + ": the handler received " + Describe.Exception(seen));
            Assert.That(((OperationCanceledException)seen).CancellationToken, Is.EqualTo(token), overload + ": the token");
        }
    }
}
#endif
