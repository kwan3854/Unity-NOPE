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
    /// Result.OrElse(fallbackFunc). Its on-path is the failure: the fallback runs once, with no
    /// argument, and OrElse returns what it returns; a success is returned as it is, and the fallback
    /// is not invoked (behavior-contract.md, section 4). Rules S1 to S4 (section 3).
    /// </summary>
    public sealed class OrElseTests
    {
        private static readonly Result<int, string> FallbackOk = Result<int, string>.Success(9);
        private static readonly Result<int, string> FallbackErr = Result<int, string>.Failure("fallback");

        private static Func<Result<int, string>> Fallback(Trace trace, Result<int, string> returns) => () =>
        {
            trace.Add("fallback");
            return returns;
        };

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void OrElse_S2_OnFailure_RunsTheFallbackOnce_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            Expect.Equal(Err.OrElse(Fallback(trace, FallbackOk)), FallbackOk, "the fallback returns a success");
            Expect.Equal(Err.OrElse(Fallback(trace, FallbackErr)), FallbackErr, "the fallback returns a failure");
            Assert.That(trace.ToString(), Is.EqualTo("[fallback(), fallback()]"), "once per call");
        }

        [Test]
        public void OrElse_S2_S3_OnSuccess_DoesNotRunTheFallback_AndReturnsTheReceiver()
        {
            var trace = new Trace();

            var result = Ok.OrElse(Fallback(trace, FallbackErr));

            Expect.Equal(result, Ok);
            Assert.That(trace.Count, Is.EqualTo(0), "the fallback ran off-path");
        }

        [Test]
        public void OrElse_S4_AnExceptionFromTheFallback_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<Result<int, string>> fallback = () =>
            {
                trace.Add("fallback");
                throw boom;
            };

            Expect.Equal(Run(() => Err.OrElse(fallback)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[fallback()]"));
        }

        [Test]
        public void OrElse_S1_NullFallback_ThrowsNullReferenceOnFailure_AndNothingOnSuccess()
        {
            Func<Result<int, string>> fallback = null;

            var onPath = Run(() => Err.OrElse(fallback));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Ok.OrElse(fallback), Ok);
        }

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        private static UniTask<Result<int, string>> Completed(Result<int, string> receiver) => ManualUniTask<Result<int, string>>.Completed(receiver);

        private static Deviation X1() => Deviation.SynchronousThrow(58,
            "X1: OrElse(Result, Func<UniTask<Result>>) is not an async method; a fallback that throws before it returns its task throws synchronously");

        [Test]
        public void OrElse_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            foreach (var fallback in new[] { FallbackOk, FallbackErr })
            {
                UniTaskEquivalence.Nullary<Result<int, string>, Result<int, string>, Result<int, string>>(
                    "Result.OrElse, the fallback returns " + Describe.Value(fallback), AsyncReceivers, () => fallback,
                    (r, f) => r.OrElse(f),
                    (r, f) => r.OrElse(f),
                    (r, f) => r.OrElse(f),
                    (r, f) => r.OrElse(f),
                    X1());
            }
        }

        [Test]
        public void OrElse_UniTask_X1_AFallbackThatThrowsOrIsNull_ThrowsSynchronously_WithAValueReceiver_Issue58()
        {
            // Declared deviation X1 (#58): A1 asks for a faulted task. With a task receiver the method is async, as A1 asks.
            var boom = new InvalidOperationException("fallback");
            Func<UniTask<Result<int, string>>> throwing = () => throw boom;
            Func<UniTask<Result<int, string>>> missing = null;

            var thrown = Run(() => Err.OrElse(throwing));
            Assert.That(thrown.Kind, Is.EqualTo(OutcomeKind.Threw), "OrElse(Result, async fallback that throws)");
            Assert.That(thrown.Exception, Is.SameAs(boom));

            var nullThrown = Run(() => Err.OrElse(missing));
            Assert.That(nullThrown.Kind, Is.EqualTo(OutcomeKind.Threw), "OrElse(Result, null async fallback)");
            Assert.That(nullThrown.Exception, Is.TypeOf<NullReferenceException>());

            UniTaskRules.CompletesSynchronously("OrElse(Result success, async fallback that throws): not invoked", () => Ok.OrElse(throwing), Ok);
            UniTaskRules.CompletesSynchronously("OrElse(Result success, null async fallback): not invoked", () => Ok.OrElse(missing), Ok);

            Expect.Equal(UniTaskProbe.Observe(() => Completed(Err).OrElse(throwing)).Outcome, Outcome<Result<int, string>>.Faulted(boom),
                "OrElse(UniTask<Result>, async fallback that throws): a faulted task");
            var nullFaulted = UniTaskProbe.Observe(() => Completed(Err).OrElse(missing)).Outcome;
            Assert.That(nullFaulted.Kind, Is.EqualTo(OutcomeKind.Faulted), "OrElse(UniTask<Result>, null async fallback): a faulted task");
            Assert.That(nullFaulted.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void OrElse_UniTask_A5_EachInputTaskIsAwaitedOnce_TheFallbacksTaskOnlyOnFailure()
        {
            UniTaskRules.CallbackTaskAwaitedOnce("OrElse(Result, async fallback), failure", FallbackOk, true, fallback => Err.OrElse(fallback), FallbackOk);
            UniTaskRules.CallbackTaskAwaitedOnce("OrElse(Result, async fallback), success", FallbackOk, false, fallback => Ok.OrElse(fallback), Ok);
            UniTaskRules.ReceiverAwaitedOnce("OrElse(UniTask<Result>, fallback), failure", Err, t => t.OrElse(() => FallbackOk), FallbackOk);
            UniTaskRules.ReceiverAwaitedOnce("OrElse(UniTask<Result>, fallback), success", Ok, t => t.OrElse(() => FallbackOk), Ok);
            UniTaskRules.BothAwaitedOnce("OrElse(UniTask<Result>, async fallback), failure", Err, FallbackOk, true, (t, fallback) => t.OrElse(fallback), FallbackOk);
            UniTaskRules.BothAwaitedOnce("OrElse(UniTask<Result>, async fallback), success", Ok, FallbackOk, false, (t, fallback) => t.OrElse(fallback), Ok);
        }

        [Test]
        public void OrElse_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var expected = receiver.OrElse(() => FallbackErr);
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("OrElse(Result, async fallback)" + text, () => receiver.OrElse(() => Completed(FallbackErr)), expected);
                UniTaskRules.CompletesSynchronously("OrElse(UniTask<Result>, fallback)" + text, () => Completed(receiver).OrElse(() => FallbackErr), expected);
                UniTaskRules.CompletesSynchronously("OrElse(UniTask<Result>, async fallback)" + text, () => Completed(receiver).OrElse(() => Completed(FallbackErr)), expected);
            }
        }

        [Test]
        public void OrElse_UniTask_X7_AThrownCancellation_IsANewInstanceUntilTheMethodHasSuspended_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("OrElse X7 token");
            Func<Result<int, string>> fallback = () => throw thrown;
            Func<UniTask<Result<int, string>>> asyncFallback = () => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();
            var fallbackTask = new ManualUniTask<Result<int, string>>();

            // X1 (#58): OrElse(Result, async fallback) is not async; the instance is thrown as it is.
            var synchronous = Run(() => Err.OrElse(asyncFallback));
            Assert.That(synchronous.Kind, Is.EqualTo(OutcomeKind.Threw), "OrElse(Result, async fallback): X1");
            Assert.That(synchronous.Exception, Is.SameAs(thrown), "OrElse(Result, async fallback): X1");

            UniTaskRules.ANewInstanceWithTheSameToken("OrElse(completed UniTask<Result>, fallback)", () => Completed(Err).OrElse(fallback), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("OrElse(completed UniTask<Result>, async fallback)", () => Completed(Err).OrElse(asyncFallback), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("OrElse(pending UniTask<Result>, fallback)", () => receiver.Task.OrElse(fallback), () => receiver.SetResult(Err), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("OrElse(pending UniTask<Result>, async fallback)", () => receiver2.Task.OrElse(asyncFallback), () => receiver2.SetResult(Err), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("OrElse(Result, async fallback whose pending task is canceled)", () => Err.OrElse(() => fallbackTask.Task), () => fallbackTask.SetException(thrown), thrown);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable ---------------------------------------------------------------------------

        [Test]
        public void OrElse_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            // X1 (#58) does not apply: OrElse(Result, Func<Awaitable<Result>>) is async, so the matrix runs with no deviation.
            foreach (var fallback in new[] { FallbackOk, FallbackErr })
            {
                AwaitableEquivalence.Nullary<Result<int, string>, Result<int, string>, Result<int, string>>(
                    "Result.OrElse, the fallback returns " + Describe.Value(fallback), AsyncReceivers, () => fallback,
                    (r, f) => r.OrElse(f),
                    (r, f) => r.OrElse(f),
                    (r, f) => r.OrElse(f),
                    (r, f) => r.OrElse(f));
            }
        }

        [Test]
        public void OrElse_Awaitable_X1_AFallbackThatThrowsOrIsNull_FaultsTheReturnedTask_WithAValueReceiver_Issue58()
        {
            // Unlike the UniTask twin (X1, #58), OrElse(Result, Func<Awaitable<Result>>) is an async method:
            // a throwing or null fallback faults the returned task, as rule A1 asks.
            var boom = new InvalidOperationException("fallback");
            Func<Awaitable<Result<int, string>>> throwing = () => throw boom;
            Func<Awaitable<Result<int, string>>> missing = null;

            Expect.Equal(AwaitableProbe.Observe(() => Err.OrElse(throwing)).Outcome, Outcome<Result<int, string>>.Faulted(boom),
                "OrElse(Result, async fallback that throws): a faulted task (not X1)");
            var nullFaultedValue = AwaitableProbe.Observe(() => Err.OrElse(missing)).Outcome;
            Assert.That(nullFaultedValue.Kind, Is.EqualTo(OutcomeKind.Faulted), "OrElse(Result, null async fallback): a faulted task (not X1)");
            Assert.That(nullFaultedValue.Exception, Is.TypeOf<NullReferenceException>());

            AwaitableRules.CompletesSynchronously("OrElse(Result success, async fallback that throws): not invoked", () => Ok.OrElse(throwing), Ok);
            AwaitableRules.CompletesSynchronously("OrElse(Result success, null async fallback): not invoked", () => Ok.OrElse(missing), Ok);

            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).OrElse(throwing)).Outcome, Outcome<Result<int, string>>.Faulted(boom),
                "OrElse(Awaitable<Result>, async fallback that throws): a faulted task");
            var nullFaulted = AwaitableProbe.Observe(() => AwaitableRules.Completed(Err).OrElse(missing)).Outcome;
            Assert.That(nullFaulted.Kind, Is.EqualTo(OutcomeKind.Faulted), "OrElse(Awaitable<Result>, null async fallback): a faulted task");
            Assert.That(nullFaulted.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void OrElse_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheFallbacksTaskOnlyOnFailure()
        {
            AwaitableRules.CallbackTaskAwaitedOnce("OrElse(Result, async fallback), failure", FallbackOk, true, fallback => Err.OrElse(fallback), FallbackOk);
            AwaitableRules.CallbackTaskAwaitedOnce("OrElse(Result, async fallback), success", FallbackOk, false, fallback => Ok.OrElse(fallback), Ok);
            AwaitableRules.ReceiverAwaitedOnce("OrElse(Awaitable<Result>, fallback), failure", Err, t => t.OrElse(() => FallbackOk), FallbackOk);
            AwaitableRules.ReceiverAwaitedOnce("OrElse(Awaitable<Result>, fallback), success", Ok, t => t.OrElse(() => FallbackOk), Ok);
            AwaitableRules.BothAwaitedOnce("OrElse(Awaitable<Result>, async fallback), failure", Err, FallbackOk, true, (t, fallback) => t.OrElse(fallback), FallbackOk);
            AwaitableRules.BothAwaitedOnce("OrElse(Awaitable<Result>, async fallback), success", Ok, FallbackOk, false, (t, fallback) => t.OrElse(fallback), Ok);
        }

        [Test]
        public void OrElse_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var expected = receiver.OrElse(() => FallbackErr);
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("OrElse(Result, async fallback)" + text, () => receiver.OrElse(() => AwaitableRules.Completed(FallbackErr)), expected);
                AwaitableRules.CompletesSynchronously("OrElse(Awaitable<Result>, fallback)" + text, () => AwaitableRules.Completed(receiver).OrElse(() => FallbackErr), expected);
                AwaitableRules.CompletesSynchronously("OrElse(Awaitable<Result>, async fallback)" + text, () => AwaitableRules.Completed(receiver).OrElse(() => AwaitableRules.Completed(FallbackErr)), expected);
            }
        }

        [Test]
        public void OrElse_Awaitable_X7_AThrownCancellation_IsTheThrownInstanceWhetherOrNotTheMethodHasSuspended_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("OrElse X7 token");
            Func<Result<int, string>> fallback = () => throw thrown;
            Func<Awaitable<Result<int, string>>> asyncFallback = () => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();
            var fallbackTask = new ManualAwaitable<Result<int, string>>();

            // OrElse(Result, async fallback) is async in this flavor (unlike X1, #58) and keeps the thrown instance.
            AwaitableRules.TheThrownInstanceWithoutSuspending("OrElse(Result, async fallback)", () => Err.OrElse(asyncFallback), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("OrElse(completed Awaitable<Result>, fallback)", () => AwaitableRules.Completed(Err).OrElse(fallback), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("OrElse(completed Awaitable<Result>, async fallback)", () => AwaitableRules.Completed(Err).OrElse(asyncFallback), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("OrElse(pending Awaitable<Result>, fallback)", () => receiver.Task.OrElse(fallback), () => receiver.SetResult(Err), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("OrElse(pending Awaitable<Result>, async fallback)", () => receiver2.Task.OrElse(asyncFallback), () => receiver2.SetResult(Err), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("OrElse(Result, async fallback whose pending task is canceled)", () => Err.OrElse(() => fallbackTask.Task), () => fallbackTask.SetException(thrown), thrown);
        }
#endif
    }
}
