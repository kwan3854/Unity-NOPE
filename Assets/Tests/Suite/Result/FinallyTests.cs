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
    /// Result.Finally: a terminal projection, finalFunc(result). The callback runs in both states, so
    /// both are on-path (behavior-contract.md, section 4) and a null callback throws in both (S1).
    /// </summary>
    public sealed class FinallyTests
    {
        private static string Show(Result<int, string> r) => r.IsSuccess ? "ok:" + r.Value : "failed:" + r.Error;

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Finally_S2_OnSuccess_RunsTheCallbackOnceWithTheReceiver_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            var result = Ok.Finally(r =>
            {
                trace.Add("finalFunc", r);
                return Show(r);
            });

            Assert.That(result, Is.EqualTo("ok:3"));
            Expect.Equal(trace, TraceOf(("finalFunc", Ok)));
        }

        [Test]
        public void Finally_S2_OnFailure_RunsTheCallbackOnceWithTheReceiver_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            var result = Err.Finally(r =>
            {
                trace.Add("finalFunc", r);
                return Show(r);
            });

            Assert.That(result, Is.EqualTo("failed:e1"));
            Expect.Equal(trace, TraceOf(("finalFunc", Err)));
        }

        [Test]
        public void Finally_S4_AnExceptionFromTheCallback_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<Result<int, string>, string> finalFunc = r =>
            {
                trace.Add("finalFunc", r);
                throw boom;
            };

            Expect.Equal(Run(() => Ok.Finally(finalFunc)), Outcome<string>.Threw(boom), "on success");
            Expect.Equal(Run(() => Err.Finally(finalFunc)), Outcome<string>.Threw(boom), "on failure");
            Expect.Equal(trace, TraceOf(("finalFunc", Ok), ("finalFunc", Err)));
        }

        [Test]
        public void Finally_S1_NullCallback_ThrowsNullReferenceInBothStates_BecauseItIsAlwaysInvoked()
        {
            Func<Result<int, string>, string> finalFunc = null;

            foreach (var receiver in new[] { Ok, Err })
            {
                var outcome = Run(() => receiver.Finally(finalFunc));

                Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Threw), Show(receiver));
                Assert.That(outcome.Exception, Is.TypeOf<NullReferenceException>(), Show(receiver));
            }
        }

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        [Test]
        public void Finally_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, Result<int, string>, string, string>(
                "Result.Finally", AsyncReceivers, Show,
                (r, f) => r.Finally(f),
                (r, f) => r.Finally(f),
                (r, f) => r.Finally(f),
                (r, f) => r.Finally(f));
        }

        [Test]
        public void Finally_UniTask_A5_EachInputTaskIsAwaitedOnce_TheCallbacksTaskInBothStates()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CallbackTaskAwaitedOnce("Finally(Result, async finalFunc)" + text, "final", true, finalFunc => receiver.Finally(r => finalFunc()), "final");
                UniTaskRules.ReceiverAwaitedOnce("Finally(UniTask<Result>, finalFunc)" + text, receiver, t => t.Finally(r => "final"), "final");
                UniTaskRules.BothAwaitedOnce("Finally(UniTask<Result>, async finalFunc)" + text, receiver, "final", true, (t, finalFunc) => t.Finally(r => finalFunc()), "final");
            }
        }

        [Test]
        public void Finally_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var expected = Show(receiver);
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("Finally(Result, async finalFunc)" + text,
                    () => receiver.Finally(r => ManualUniTask<string>.Completed(Show(r))), expected);
                UniTaskRules.CompletesSynchronously("Finally(UniTask<Result>, finalFunc)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).Finally(r => Show(r)), expected);
                UniTaskRules.CompletesSynchronously("Finally(UniTask<Result>, async finalFunc)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).Finally(r => ManualUniTask<string>.Completed(Show(r))), expected);
            }
        }

        [Test]
        public void Finally_UniTask_X7_AThrownCancellation_IsANewInstanceUntilTheMethodHasSuspended_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("Finally X7 token");
            Func<Result<int, string>, string> finalFunc = r => throw thrown;
            Func<Result<int, string>, UniTask<string>> asyncFinalFunc = r => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();
            var finalTask = new ManualUniTask<string>();

            UniTaskRules.ANewInstanceWithTheSameToken("Finally(Result, async finalFunc)", () => Ok.Finally(asyncFinalFunc), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Finally(completed UniTask<Result>, finalFunc)", () => ManualUniTask<Result<int, string>>.Completed(Err).Finally(finalFunc), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Finally(completed UniTask<Result>, async finalFunc)", () => ManualUniTask<Result<int, string>>.Completed(Ok).Finally(asyncFinalFunc), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("Finally(pending UniTask<Result>, finalFunc)", () => receiver.Task.Finally(finalFunc), () => receiver.SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Finally(pending UniTask<Result>, async finalFunc)", () => receiver2.Task.Finally(asyncFinalFunc), () => receiver2.SetResult(Err), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Finally(Result, async finalFunc whose pending task is canceled)", () => Ok.Finally(r => finalTask.Task), () => finalTask.SetException(thrown), thrown);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable ---------------------------------------------------------------------------

        [Test]
        public void Finally_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, Result<int, string>, string, string>(
                "Result.Finally", AsyncReceivers, Show,
                (r, f) => r.Finally(f),
                (r, f) => r.Finally(f),
                (r, f) => r.Finally(f),
                (r, f) => r.Finally(f));
        }

        [Test]
        public void Finally_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheCallbacksTaskInBothStates()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CallbackTaskAwaitedOnce("Finally(Result, async finalFunc)" + text, "final", true, finalFunc => receiver.Finally(r => finalFunc()), "final");
                AwaitableRules.ReceiverAwaitedOnce("Finally(Awaitable<Result>, finalFunc)" + text, receiver, t => t.Finally(r => "final"), "final");
                AwaitableRules.BothAwaitedOnce("Finally(Awaitable<Result>, async finalFunc)" + text, receiver, "final", true, (t, finalFunc) => t.Finally(r => finalFunc()), "final");
            }
        }

        [Test]
        public void Finally_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var expected = Show(receiver);
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("Finally(Result, async finalFunc)" + text,
                    () => receiver.Finally(r => ManualAwaitable<string>.Completed(Show(r))), expected);
                AwaitableRules.CompletesSynchronously("Finally(Awaitable<Result>, finalFunc)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).Finally(r => Show(r)), expected);
                AwaitableRules.CompletesSynchronously("Finally(Awaitable<Result>, async finalFunc)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).Finally(r => ManualAwaitable<string>.Completed(Show(r))), expected);
            }
        }

        [Test]
        public void Finally_Awaitable_X7_AThrownCancellation_IsTheThrownInstanceWhetherOrNotTheMethodHasSuspended_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("Finally X7 token");
            Func<Result<int, string>, string> finalFunc = r => throw thrown;
            Func<Result<int, string>, Awaitable<string>> asyncFinalFunc = r => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();
            var finalTask = new ManualAwaitable<string>();

            AwaitableRules.TheThrownInstanceWithoutSuspending("Finally(Result, async finalFunc)", () => Ok.Finally(asyncFinalFunc), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Finally(completed Awaitable<Result>, finalFunc)", () => ManualAwaitable<Result<int, string>>.Completed(Err).Finally(finalFunc), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Finally(completed Awaitable<Result>, async finalFunc)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).Finally(asyncFinalFunc), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("Finally(pending Awaitable<Result>, finalFunc)", () => receiver.Task.Finally(finalFunc), () => receiver.SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Finally(pending Awaitable<Result>, async finalFunc)", () => receiver2.Task.Finally(asyncFinalFunc), () => receiver2.SetResult(Err), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Finally(Result, async finalFunc whose pending task is canceled)", () => Ok.Finally(r => finalTask.Task), () => finalTask.SetException(thrown), thrown);
        }
#endif
    }
}
