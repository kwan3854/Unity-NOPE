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
    /// Result.TapError (#91). The synchronous anchors pin the row TapError(Action&lt;E&gt;) of the contract table
    /// (behavior-contract.md, section 4): the mirror of Tap(Action&lt;T&gt;), with the action on the failure path and
    /// the error as its argument. Rules S1 to S4 (section 3); with an asynchronous action, rules A1 to A6 and X7.
    /// </summary>
    public sealed class TapErrorTests
    {
        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void TapError_S2_OnFailure_RunsTheActionOnceWithTheError_AndReturnsTheReceiver()
        {
            var trace = new Trace();

            var result = Err.TapError(e => trace.Add("action", e));

            Expect.Equal(result, Err);
            Assert.That(trace.ToString(), Is.EqualTo(TraceOf(("action", Error)).ToString()));
        }

        [Test]
        public void TapError_S2_S3_OnSuccess_DoesNotRunTheAction_AndReturnsTheReceiverWithItsValue()
        {
            var trace = new Trace();

            var result = Ok.TapError(e => trace.Add("action", e));

            Expect.Equal(result, Result<int, string>.Success(Value));
            Assert.That(trace.Count, Is.EqualTo(0), "the action ran off-path");
        }

        [Test]
        public void TapError_S2_OnDefaultResult_RunsTheActionWithTheNullError()
        {
            var trace = new Trace();
            Result<int, string> receiver = default;

            var result = receiver.TapError(e => trace.Add("action", e));

            Expect.Equal(result, receiver);
            Assert.That(trace.ToString(), Is.EqualTo(TraceOf(("action", null)).ToString()));
        }

        [Test]
        public void TapError_S4_AnExceptionFromTheAction_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Action<string> action = e =>
            {
                trace.Add("action", e);
                throw boom;
            };

            Expect.Equal(Run(() => Err.TapError(action)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo(TraceOf(("action", Error)).ToString()));
        }

        [Test]
        public void TapError_S1_NullAction_ThrowsNullReferenceOnFailure_AndNothingOnSuccess()
        {
            Action<string> action = null;

            var onPath = Run(() => Err.TapError(action));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Ok.TapError(action), Ok);
        }

        [Test]
        public void TapError_IsTapOfTheMirroredResult()
        {
            // TapError on (T, E) runs where Tap runs on the result with value and error exchanged, with the same argument.
            foreach (var receiver in AsyncReceivers)
            {
                var errorSide = new Trace();
                var mirrored = new Trace();
                var mirror = receiver.IsSuccess ? Result<string, int>.Failure(receiver.Value) : Result<string, int>.Success(receiver.Error);

                receiver.TapError(e => errorSide.Add("action", e));
                mirror.Tap(e => mirrored.Add("action", e));

                Assert.That(errorSide.ToString(), Is.EqualTo(mirrored.ToString()), Describe.Value(receiver));
            }
        }

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        [Test]
        public void TapError_UniTask_AsyncAction_IsAwaited_TheResultCompletesOnlyAfterTheAction()
        {
            var gate = new ManualUniTask();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => Err.TapError(e =>
            {
                trace.Add("action", e);
                return gate.Task;
            }));

            Assert.That(trace.ToString(), Is.EqualTo(TraceOf(("action", Error)).ToString()), "the action runs once, with the error");
            Assert.That(probe.IsPending, Is.True, "TapError completed although its action is still running");

            gate.SetResult();

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Err));
            Assert.That(trace.Count, Is.EqualTo(1), "the action ran again");
        }

        [Test]
        public void TapError_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.UnaryAction<Result<int, string>, string, Result<int, string>>(
                "Result.TapError(Action<E>)", AsyncReceivers,
                (r, a) => r.TapError(a),
                (r, f) => r.TapError(f),
                (r, a) => r.TapError(a),
                (r, f) => r.TapError(f));
        }

        [Test]
        public void TapError_UniTask_A5_EachInputTaskIsAwaitedOnce_TheActionsTaskOnlyOnFailure()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var runs = receiver.IsFailure;
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.ActionTaskAwaitedOnce("TapError(Result, async Action<E>)" + text, runs, action => receiver.TapError(e => action()), receiver);
                UniTaskRules.ReceiverAwaitedOnce("TapError(UniTask<Result>, Action<E>)" + text, receiver, t => t.TapError(e => { }), receiver);
                UniTaskRules.ReceiverAndActionTaskAwaitedOnce("TapError(UniTask<Result>, async Action<E>)" + text, receiver, runs, (t, action) => t.TapError(e => action()), receiver);
            }
        }

        [Test]
        public void TapError_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("TapError(Result, async Action<E>)" + text,
                    () => receiver.TapError(e => ManualUniTask.Completed()), receiver);
                UniTaskRules.CompletesSynchronously("TapError(UniTask<Result>, Action<E>)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).TapError(e => { }), receiver);
                UniTaskRules.CompletesSynchronously("TapError(UniTask<Result>, async Action<E>)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).TapError(e => ManualUniTask.Completed()), receiver);
            }
        }

        /// <summary>X7 (#78): UniTask hands out a new instance with the same token until the method has suspended, the thrown instance after.</summary>
        [Test]
        public void TapError_UniTask_X7_AThrownCancellation_FollowsTheInstanceRuleOfTheFlavor_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("TapError X7 token");
            Action<string> action = e => throw thrown;
            Func<string, UniTask> asyncAction = e => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();
            var actionTask = new ManualUniTask();

            UniTaskRules.ANewInstanceWithTheSameToken("TapError(Result, async Action<E>)", () => Err.TapError(asyncAction), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("TapError(completed UniTask<Result>, Action<E>)", () => ManualUniTask<Result<int, string>>.Completed(Err).TapError(action), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("TapError(completed UniTask<Result>, async Action<E>)", () => ManualUniTask<Result<int, string>>.Completed(Err).TapError(asyncAction), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("TapError(pending UniTask<Result>, Action<E>)", () => receiver.Task.TapError(action), () => receiver.SetResult(Err), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("TapError(pending UniTask<Result>, async Action<E>)", () => receiver2.Task.TapError(asyncAction), () => receiver2.SetResult(Err), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("TapError(Result, async Action<E> whose pending task fails)", () => Err.TapError(e => actionTask.Task), () => actionTask.SetException(thrown), thrown);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void TapError_Awaitable_AsyncAction_IsAwaited_TheResultCompletesOnlyAfterTheAction()
        {
            var gate = new ManualAwaitable();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => Err.TapError(e =>
            {
                trace.Add("action", e);
                return gate.Task;
            }));

            Assert.That(trace.ToString(), Is.EqualTo(TraceOf(("action", Error)).ToString()), "the action runs once, with the error");
            Assert.That(probe.IsPending, Is.True, "TapError completed although its action is still running");

            gate.SetResult();

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Err));
            Assert.That(trace.Count, Is.EqualTo(1), "the action ran again");
        }

        [Test]
        public void TapError_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.UnaryAction<Result<int, string>, string, Result<int, string>>(
                "Result.TapError(Action<E>)", AsyncReceivers,
                (r, a) => r.TapError(a),
                (r, f) => r.TapError(f),
                (r, a) => r.TapError(a),
                (r, f) => r.TapError(f));
        }

        [Test]
        public void TapError_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheActionsTaskOnlyOnFailure()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var runs = receiver.IsFailure;
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.ActionTaskAwaitedOnce("TapError(Result, async Action<E>)" + text, runs, action => receiver.TapError(e => action()), receiver);
                AwaitableRules.ReceiverAwaitedOnce("TapError(Awaitable<Result>, Action<E>)" + text, receiver, t => t.TapError(e => { }), receiver);
                AwaitableRules.ReceiverAndActionTaskAwaitedOnce("TapError(Awaitable<Result>, async Action<E>)" + text, receiver, runs, (t, action) => t.TapError(e => action()), receiver);
            }
        }

        [Test]
        public void TapError_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("TapError(Result, async Action<E>)" + text,
                    () => receiver.TapError(e => ManualAwaitable.Completed()), receiver);
                AwaitableRules.CompletesSynchronously("TapError(Awaitable<Result>, Action<E>)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).TapError(e => { }), receiver);
                AwaitableRules.CompletesSynchronously("TapError(Awaitable<Result>, async Action<E>)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).TapError(e => ManualAwaitable.Completed()), receiver);
            }
        }

        /// <summary>X7 (#78): Awaitable keeps the thrown instance, whether or not the method has suspended.</summary>
        [Test]
        public void TapError_Awaitable_X7_AThrownCancellation_FollowsTheInstanceRuleOfTheFlavor_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("TapError X7 token");
            Action<string> action = e => throw thrown;
            Func<string, Awaitable> asyncAction = e => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();
            var actionTask = new ManualAwaitable();

            AwaitableRules.TheThrownInstanceWithoutSuspending("TapError(Result, async Action<E>)", () => Err.TapError(asyncAction), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("TapError(completed Awaitable<Result>, Action<E>)", () => ManualAwaitable<Result<int, string>>.Completed(Err).TapError(action), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("TapError(completed Awaitable<Result>, async Action<E>)", () => ManualAwaitable<Result<int, string>>.Completed(Err).TapError(asyncAction), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("TapError(pending Awaitable<Result>, Action<E>)", () => receiver.Task.TapError(action), () => receiver.SetResult(Err), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("TapError(pending Awaitable<Result>, async Action<E>)", () => receiver2.Task.TapError(asyncAction), () => receiver2.SetResult(Err), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("TapError(Result, async Action<E> whose pending task fails)", () => Err.TapError(e => actionTask.Task), () => actionTask.SetException(thrown), thrown);
        }
#endif
    }
}
