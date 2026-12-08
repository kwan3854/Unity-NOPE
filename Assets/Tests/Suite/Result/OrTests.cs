#if NOPE_UNITASK
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
#endif
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.Or(fallbackResult): the receiver if it is a success, else the fallback
    /// (behavior-contract.md, section 4). Or has no callback, so S1, S2 and S4 do not apply; the table
    /// is pinned for every combination of states.
    /// </summary>
    public sealed class OrTests
    {
        private static readonly Result<int, string> FallbackOk = Result<int, string>.Success(9);
        private static readonly Result<int, string> FallbackErr = Result<int, string>.Failure("fallback");

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Or_OnSuccess_ReturnsTheReceiver_WhateverTheFallback()
        {
            Expect.Equal(Ok.Or(FallbackOk), Ok, "fallback is a success");
            Expect.Equal(Ok.Or(FallbackErr), Ok, "fallback is a failure");
        }

        [Test]
        public void Or_OnFailure_ReturnsTheFallback_WhateverItIs()
        {
            Expect.Equal(Err.Or(FallbackOk), FallbackOk, "fallback is a success");
            Expect.Equal(Err.Or(FallbackErr), FallbackErr, "fallback is a failure: its error, not the receiver's");
        }

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        private static readonly Result<int, string>[] Fallbacks = { FallbackOk, FallbackErr };

        private static UniTask<Result<int, string>> Completed(Result<int, string> result) => ManualUniTask<Result<int, string>>.Completed(result);

        private static InputsNotAwaited<T> X3<T>(Func<T, int> awaited) => Deviation.InputsNotAwaited(60,
            "X3: the fallback task is not awaited when the receiver is a success (or, for a task receiver, faulted or canceled)", awaited);

        [Test]
        public void Or_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            foreach (var fallback in Fallbacks)
            {
                UniTaskEquivalence.Inputs<Result<int, string>, Result<int, string>>(
                    "Result.Or(UniTask<Result>, Result), fallback " + Describe.Value(fallback), AsyncReceivers,
                    r => r.Or(fallback),
                    t => t.Or(fallback));
            }

            foreach (var receiver in AsyncReceivers)
            {
                var options = receiver.IsSuccess ? new DriverOption[] { X3<Result<int, string>>(fallback => 0) } : new DriverOption[0];
                UniTaskEquivalence.Inputs<Result<int, string>, Result<int, string>>(
                    "Result.Or(Result, UniTask<Result>), receiver " + Describe.Value(receiver), Fallbacks,
                    f => receiver.Or(f),
                    t => receiver.Or(t),
                    options);
            }

            var pairs = new List<(Result<int, string>, Result<int, string>)>();
            foreach (var receiver in AsyncReceivers)
            {
                foreach (var fallback in Fallbacks) pairs.Add((receiver, fallback));
            }

            UniTaskEquivalence.Inputs<Result<int, string>, Result<int, string>, Result<int, string>>(
                "Result.Or(UniTask<Result>, UniTask<Result>)", pairs,
                (r, f) => r.Or(f),
                (t, f) => t.Or(f),
                X3<(Result<int, string>, Result<int, string>)>(values => values.Item1.IsSuccess ? 1 : 2));
        }

        [Test]
        public void Or_UniTask_X3_OnSuccess_TheFallbackTaskIsNeverAwaited_Issue60()
        {
            // Declared deviation X3 (#60): the fallback task is neither awaited nor observed.
            var fallback = new ManualUniTask<Result<int, string>>();

            UniTaskRules.CompletesSynchronously("Or(Result success, UniTask<Result>)", () => Ok.Or(fallback.Task), Ok);
            UniTaskRules.CompletesSynchronously("Or(completed UniTask<Result> success, UniTask<Result>)", () => Completed(Ok).Or(fallback.Task), Ok);
            UniTaskRules.ReceiverAwaitedOnce("Or(pending UniTask<Result> success, UniTask<Result>)", Ok, t => t.Or(fallback.Task), Ok);

            var thrown = new InvalidOperationException("receiver");
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Result<int, string>>.Faulted(thrown).Or(fallback.Task)).Outcome,
                Outcome<Result<int, string>>.Faulted(thrown), "Or(faulted UniTask<Result>, UniTask<Result>)");

            Assert.That(fallback.AwaitCount, Is.EqualTo(0), "the fallback task was awaited (X3, #60)");
            Assert.That(fallback.IsCompleted, Is.False);
        }

        [Test]
        public void Or_UniTask_A5_OnFailure_TheFallbackTaskIsAwaitedExactlyOnce()
        {
            var fallback = new ManualUniTask<Result<int, string>>();

            var probe = UniTaskProbe.Observe(() => Err.Or(fallback.Task));

            Assert.That(probe.IsPending, Is.True, "Or(Result failure, UniTask<Result>): completed before the fallback task");
            fallback.SetResult(FallbackOk);
            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(FallbackOk));
            Assert.That(fallback.AwaitCount, Is.EqualTo(1), "awaits of the fallback task");

            UniTaskRules.ReceiverAwaitedOnce("Or(UniTask<Result>, Result), failure", Err, t => t.Or(FallbackErr), FallbackErr);
            UniTaskRules.ReceiverAwaitedOnce("Or(UniTask<Result>, Result), success", Ok, t => t.Or(FallbackErr), Ok);
        }

        [Test]
        public void Or_UniTask_A5_ATaskReceiver_IsAwaitedBeforeTheFallbackTask()
        {
            var receiver = new ManualUniTask<Result<int, string>>();
            var fallback = new ManualUniTask<Result<int, string>>();

            var probe = UniTaskProbe.Observe(() => receiver.Task.Or(fallback.Task));

            Assert.That(receiver.AwaitCount, Is.EqualTo(1), "the receiver task is awaited first");
            Assert.That(fallback.AwaitCount, Is.EqualTo(0), "the fallback task was awaited before the receiver task completed");
            receiver.SetResult(Err);
            Assert.That(fallback.AwaitCount, Is.EqualTo(1), "the receiver is a failure: the fallback task is awaited");
            Assert.That(probe.IsPending, Is.True, "completed before the fallback task");
            fallback.SetResult(FallbackErr);
            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(FallbackErr));
            Assert.That(receiver.AwaitCount, Is.EqualTo(1), "awaits of the receiver task");
            Assert.That(fallback.AwaitCount, Is.EqualTo(1), "awaits of the fallback task");
        }

        [Test]
        public void Or_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                foreach (var fallback in Fallbacks)
                {
                    var expected = receiver.Or(fallback);
                    var text = ", receiver " + Describe.Value(receiver) + ", fallback " + Describe.Value(fallback);

                    UniTaskRules.CompletesSynchronously("Or(UniTask<Result>, Result)" + text, () => Completed(receiver).Or(fallback), expected);
                    UniTaskRules.CompletesSynchronously("Or(Result, UniTask<Result>)" + text, () => receiver.Or(Completed(fallback)), expected);
                    UniTaskRules.CompletesSynchronously("Or(UniTask<Result>, UniTask<Result>)" + text, () => Completed(receiver).Or(Completed(fallback)), expected);
                }
            }
        }

        [Test]
        public void Or_UniTask_X7_ACancellationOfAnInputTask_IsANewInstanceUntilTheMethodHasSuspended_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("Or X7 token");
            var receiver = new ManualUniTask<Result<int, string>>();
            var fallback = new ManualUniTask<Result<int, string>>();
            var fallback2 = new ManualUniTask<Result<int, string>>();

            UniTaskRules.ANewInstanceWithTheSameToken("Or(completed UniTask<Result> that throws it, Result)",
                () => ManualUniTask<Result<int, string>>.Faulted(thrown).Or(FallbackOk), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Or(Result failure, completed UniTask<Result> that throws it)",
                () => Err.Or(ManualUniTask<Result<int, string>>.Faulted(thrown)), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Or(completed UniTask<Result> failure, completed UniTask<Result> that throws it)",
                () => Completed(Err).Or(ManualUniTask<Result<int, string>>.Faulted(thrown)), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("Or(pending UniTask<Result> that throws it, Result)",
                () => receiver.Task.Or(FallbackOk), () => receiver.SetException(thrown), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Or(Result failure, pending UniTask<Result> that throws it)",
                () => Err.Or(fallback.Task), () => fallback.SetException(thrown), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Or(completed UniTask<Result> failure, pending UniTask<Result> that throws it)",
                () => Completed(Err).Or(fallback2.Task), () => fallback2.SetException(thrown), thrown);
        }
#endif
    }
}
