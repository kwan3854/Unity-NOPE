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
    /// Result.Bind. The synchronous anchors pin the row of the contract table (behavior-contract.md,
    /// section 4) and rules S1 to S4 (section 3); they are the reference that the asynchronous
    /// overloads are compared with: for every state of the receiver and of the binder they must give
    /// the same outcome and the same binder calls (A1 to A4), await each input task once (A5) and
    /// complete synchronously when every input is completed (A6).
    /// </summary>
    public sealed class BindTests
    {
        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Bind_S2_OnSuccess_RunsTheBinderOnceWithTheValue_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            var result = Ok.Bind(x =>
            {
                trace.Add("binder", x);
                return Result<string, string>.Success("b" + x);
            });

            Expect.Equal(result, Result<string, string>.Success("b3"));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void Bind_OnSuccess_AFailureFromTheBinder_IsReturnedUnchanged()
        {
            var trace = new Trace();

            var result = Ok.Bind(x =>
            {
                trace.Add("binder", x);
                return Result<string, string>.Failure("from binder");
            });

            Expect.Equal(result, Result<string, string>.Failure("from binder"));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void Bind_S2_S3_OnFailure_DoesNotRunTheBinder_AndKeepsTheError()
        {
            var trace = new Trace();

            var result = Err.Bind(x =>
            {
                trace.Add("binder", x);
                return Result<string, string>.Success("b" + x);
            });

            Expect.Equal(result, Result<string, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "the binder ran off-path");
        }

        [Test]
        public void Bind_S4_AnExceptionFromTheBinder_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<int, Result<int, string>> binder = x =>
            {
                trace.Add("binder", x);
                throw boom;
            };

            Expect.Equal(Run(() => Ok.Bind(binder)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void Bind_S1_NullBinder_ThrowsNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Func<int, Result<int, string>> binder = null;

            var onPath = Run(() => Ok.Bind(binder));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Err.Bind(binder), Err);
        }

#if NOPE_UNITASK || NOPE_AWAITABLE
        /// <summary>Success(0) makes the binder return a failure.</summary>
        private static readonly Result<int, string>[] BindReceivers = { Ok, Result<int, string>.Success(0), Err, default };

        private static Result<int, string> Binder(int x) => x > 0 ? Result<int, string>.Success(x * 2 + 1) : Result<int, string>.Failure("bound " + x);
#endif

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        [Test]
        public void Bind_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, int, Result<int, string>, Result<int, string>>(
                "Result.Bind", BindReceivers, Binder,
                (r, f) => r.Bind(f),
                (r, f) => r.Bind(f),
                (r, f) => r.Bind(f),
                (r, f) => r.Bind(f));
        }

        [Test]
        public void Bind_UniTask_A5_EachInputTaskIsAwaitedOnce_TheBindersTaskOnlyOnSuccess()
        {
            var bound = Result<int, string>.Success(10);

            UniTaskRules.CallbackTaskAwaitedOnce("Bind(Result, async binder), success", bound, true, binder => Ok.Bind(x => binder()), bound);
            UniTaskRules.CallbackTaskAwaitedOnce("Bind(Result, async binder), failure", bound, false, binder => Err.Bind(x => binder()), Err);
            UniTaskRules.ReceiverAwaitedOnce("Bind(UniTask<Result>, binder), success", Ok, t => t.Bind(x => bound), bound);
            UniTaskRules.ReceiverAwaitedOnce("Bind(UniTask<Result>, binder), failure", Err, t => t.Bind(x => bound), Err);
            UniTaskRules.BothAwaitedOnce("Bind(UniTask<Result>, async binder), success", Ok, bound, true, (t, binder) => t.Bind(x => binder()), bound);
            UniTaskRules.BothAwaitedOnce("Bind(UniTask<Result>, async binder), failure", Err, bound, false, (t, binder) => t.Bind(x => binder()), Err);
        }

        [Test]
        public void Bind_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in BindReceivers)
            {
                var expected = receiver.Bind(x => Binder(x));
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("Bind(Result, async binder)" + text,
                    () => receiver.Bind(x => ManualUniTask<Result<int, string>>.Completed(Binder(x))), expected);
                UniTaskRules.CompletesSynchronously("Bind(UniTask<Result>, binder)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).Bind(x => Binder(x)), expected);
                UniTaskRules.CompletesSynchronously("Bind(UniTask<Result>, async binder)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).Bind(x => ManualUniTask<Result<int, string>>.Completed(Binder(x))), expected);
            }
        }

        [Test]
        public void Bind_UniTask_X7_AThrownCancellation_IsANewInstanceUntilTheMethodHasSuspended_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("Bind X7 token");
            Func<int, Result<int, string>> binder = x => throw thrown;
            Func<int, UniTask<Result<int, string>>> asyncBinder = x => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var binderTask = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();

            UniTaskRules.ANewInstanceWithTheSameToken("Bind(Result, async binder)", () => Ok.Bind(asyncBinder), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Bind(completed UniTask<Result>, binder)", () => ManualUniTask<Result<int, string>>.Completed(Ok).Bind(binder), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Bind(completed UniTask<Result>, async binder)", () => ManualUniTask<Result<int, string>>.Completed(Ok).Bind(asyncBinder), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("Bind(pending UniTask<Result>, binder)", () => receiver.Task.Bind(binder), () => receiver.SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Bind(pending UniTask<Result>, async binder)", () => receiver2.Task.Bind(asyncBinder), () => receiver2.SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Bind(Result, async binder whose pending task is canceled)", () => Ok.Bind(x => binderTask.Task), () => binderTask.SetException(thrown), thrown);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable ---------------------------------------------------------------------------

        [Test]
        public void Bind_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, Result<int, string>, Result<int, string>>(
                "Result.Bind", BindReceivers, Binder,
                (r, f) => r.Bind(f),
                (r, f) => r.Bind(f),
                (r, f) => r.Bind(f),
                (r, f) => r.Bind(f));
        }

        [Test]
        public void Bind_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheBindersTaskOnlyOnSuccess()
        {
            var bound = Result<int, string>.Success(10);

            AwaitableRules.CallbackTaskAwaitedOnce("Bind(Result, async binder), success", bound, true, binder => Ok.Bind(x => binder()), bound);
            AwaitableRules.CallbackTaskAwaitedOnce("Bind(Result, async binder), failure", bound, false, binder => Err.Bind(x => binder()), Err);
            AwaitableRules.ReceiverAwaitedOnce("Bind(Awaitable<Result>, binder), success", Ok, t => t.Bind(x => bound), bound);
            AwaitableRules.ReceiverAwaitedOnce("Bind(Awaitable<Result>, binder), failure", Err, t => t.Bind(x => bound), Err);
            AwaitableRules.BothAwaitedOnce("Bind(Awaitable<Result>, async binder), success", Ok, bound, true, (t, binder) => t.Bind(x => binder()), bound);
            AwaitableRules.BothAwaitedOnce("Bind(Awaitable<Result>, async binder), failure", Err, bound, false, (t, binder) => t.Bind(x => binder()), Err);
        }

        [Test]
        public void Bind_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in BindReceivers)
            {
                var expected = receiver.Bind(x => Binder(x));
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("Bind(Result, async binder)" + text,
                    () => receiver.Bind(x => ManualAwaitable<Result<int, string>>.Completed(Binder(x))), expected);
                AwaitableRules.CompletesSynchronously("Bind(Awaitable<Result>, binder)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).Bind(x => Binder(x)), expected);
                AwaitableRules.CompletesSynchronously("Bind(Awaitable<Result>, async binder)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).Bind(x => ManualAwaitable<Result<int, string>>.Completed(Binder(x))), expected);
            }
        }

        [Test]
        public void Bind_Awaitable_X7_AThrownCancellation_IsTheThrownInstanceWhetherOrNotTheMethodHasSuspended_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("Bind X7 token");
            Func<int, Result<int, string>> binder = x => throw thrown;
            Func<int, Awaitable<Result<int, string>>> asyncBinder = x => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var binderTask = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();

            AwaitableRules.TheThrownInstanceWithoutSuspending("Bind(Result, async binder)", () => Ok.Bind(asyncBinder), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Bind(completed Awaitable<Result>, binder)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).Bind(binder), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Bind(completed Awaitable<Result>, async binder)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).Bind(asyncBinder), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("Bind(pending Awaitable<Result>, binder)", () => receiver.Task.Bind(binder), () => receiver.SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Bind(pending Awaitable<Result>, async binder)", () => receiver2.Task.Bind(asyncBinder), () => receiver2.SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Bind(Result, async binder whose pending task is canceled)", () => Ok.Bind(x => binderTask.Task), () => binderTask.SetException(thrown), thrown);
        }
#endif
    }
}
