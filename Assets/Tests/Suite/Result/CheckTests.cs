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
    /// Result.Check (#91). The synchronous anchors pin the row Check(Func&lt;T, Result&lt;K, E&gt;&gt;) of the contract
    /// table (behavior-contract.md, section 4): on a success the binder runs once with the value; its success keeps
    /// the receiver (the binder's value is discarded), its failure becomes the result with the binder's error. A
    /// failure keeps its own error and the binder does not run. Rules S1 to S4 (section 3); A1 to A6 and X7.
    /// </summary>
    public sealed class CheckTests
    {
        private const string CheckError = "check failed";

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Check_S2_OnSuccess_BinderSucceeds_RunsItOnceWithTheValue_AndReturnsTheReceiver_NotTheBindersValue()
        {
            var trace = new Trace();

            var result = Ok.Check(x =>
            {
                trace.Add("binder", x);
                return Result<string, string>.Success("discarded");
            });

            Expect.Equal(result, Ok);
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void Check_S2_OnSuccess_BinderFails_RunsItOnceWithTheValue_AndReturnsFailureOfTheBindersError()
        {
            var trace = new Trace();

            var result = Ok.Check(x =>
            {
                trace.Add("binder", x);
                return Result<string, string>.Failure(CheckError);
            });

            Expect.Equal(result, Result<int, string>.Failure(CheckError));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void Check_S2_OnSuccess_ABinderThatReturnsDefault_GivesAFailureWithTheNullError()
        {
            var result = Ok.Check(x => default(Result<string, string>));

            Expect.Equal(result, Result<int, string>.Failure(null));
        }

        [Test]
        public void Check_S2_S3_OnFailure_DoesNotRunTheBinder_AndKeepsItsOwnError()
        {
            var trace = new Trace();

            var result = Err.Check(x =>
            {
                trace.Add("binder", x);
                return Result<string, string>.Failure(CheckError);
            });

            Expect.Equal(result, Result<int, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "the binder ran off-path");
        }

        [Test]
        public void Check_S4_AnExceptionFromTheBinder_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<int, Result<string, string>> binder = x =>
            {
                trace.Add("binder", x);
                throw boom;
            };

            Expect.Equal(Run(() => Ok.Check(binder)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(3)]"));
        }

        [Test]
        public void Check_S1_NullBinder_ThrowsNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Func<int, Result<string, string>> binder = null;

            var onPath = Run(() => Ok.Check(binder));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Err.Check(binder), Err);
        }

#if NOPE_UNITASK || NOPE_AWAITABLE
        /// <summary>Success(0) fails the binder.</summary>
        private static readonly Result<int, string>[] CheckReceivers = { Ok, Result<int, string>.Success(0), Err, default };

        private static Result<string, string> PositiveOrError(int x) =>
            x > 0 ? Result<string, string>.Success("checked " + x) : Result<string, string>.Failure(CheckError);

        private static readonly Result<string, string> Rejected = Result<string, string>.Failure(CheckError);
        private static readonly Result<string, string> Accepted = Result<string, string>.Success("discarded");
#endif

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        [Test]
        public void Check_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, int, Result<string, string>, Result<int, string>>(
                "Result.Check", CheckReceivers, PositiveOrError,
                (r, f) => r.Check(f),
                (r, f) => r.Check(f),
                (r, f) => r.Check(f),
                (r, f) => r.Check(f));
        }

        [Test]
        public void Check_UniTask_A5_EachInputTaskIsAwaitedOnce_TheBindersTaskOnlyOnSuccess()
        {
            var rejected = Result<int, string>.Failure(CheckError);

            UniTaskRules.CallbackTaskAwaitedOnce("Check(Result, async binder), success", Rejected, true, binder => Ok.Check(x => binder()), rejected);
            UniTaskRules.CallbackTaskAwaitedOnce("Check(Result, async binder), failure", Rejected, false, binder => Err.Check(x => binder()), Err);
            UniTaskRules.ReceiverAwaitedOnce("Check(UniTask<Result>, binder), success", Ok, t => t.Check(x => Rejected), rejected);
            UniTaskRules.ReceiverAwaitedOnce("Check(UniTask<Result>, binder), failure", Err, t => t.Check(x => Rejected), Err);
            UniTaskRules.BothAwaitedOnce("Check(UniTask<Result>, async binder), success", Ok, Accepted, true, (t, binder) => t.Check(x => binder()), Ok);
            UniTaskRules.BothAwaitedOnce("Check(UniTask<Result>, async binder), failure", Err, Accepted, false, (t, binder) => t.Check(x => binder()), Err);
        }

        [Test]
        public void Check_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in CheckReceivers)
            {
                var expected = receiver.Check(x => PositiveOrError(x));
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("Check(Result, async binder)" + text,
                    () => receiver.Check(x => ManualUniTask<Result<string, string>>.Completed(PositiveOrError(x))), expected);
                UniTaskRules.CompletesSynchronously("Check(UniTask<Result>, binder)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).Check(x => PositiveOrError(x)), expected);
                UniTaskRules.CompletesSynchronously("Check(UniTask<Result>, async binder)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).Check(x => ManualUniTask<Result<string, string>>.Completed(PositiveOrError(x))), expected);
            }
        }

        /// <summary>X7 (#78): UniTask hands out a new instance with the same token until the method has suspended, the thrown instance after.</summary>
        [Test]
        public void Check_UniTask_X7_AThrownCancellation_FollowsTheInstanceRuleOfTheFlavor_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("Check X7 token");
            Func<int, Result<string, string>> binder = x => throw thrown;
            Func<int, UniTask<Result<string, string>>> asyncBinder = x => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();
            var binderTask = new ManualUniTask<Result<string, string>>();

            UniTaskRules.ANewInstanceWithTheSameToken("Check(Result, async binder)", () => Ok.Check(asyncBinder), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Check(completed UniTask<Result>, binder)", () => ManualUniTask<Result<int, string>>.Completed(Ok).Check(binder), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Check(completed UniTask<Result>, async binder)", () => ManualUniTask<Result<int, string>>.Completed(Ok).Check(asyncBinder), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("Check(pending UniTask<Result>, binder)", () => receiver.Task.Check(binder), () => receiver.SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Check(pending UniTask<Result>, async binder)", () => receiver2.Task.Check(asyncBinder), () => receiver2.SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Check(Result, async binder whose pending task is canceled)", () => Ok.Check(x => binderTask.Task), () => binderTask.SetException(thrown), thrown);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Check_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, Result<string, string>, Result<int, string>>(
                "Result.Check", CheckReceivers, PositiveOrError,
                (r, f) => r.Check(f),
                (r, f) => r.Check(f),
                (r, f) => r.Check(f),
                (r, f) => r.Check(f));
        }

        [Test]
        public void Check_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheBindersTaskOnlyOnSuccess()
        {
            var rejected = Result<int, string>.Failure(CheckError);

            AwaitableRules.CallbackTaskAwaitedOnce("Check(Result, async binder), success", Rejected, true, binder => Ok.Check(x => binder()), rejected);
            AwaitableRules.CallbackTaskAwaitedOnce("Check(Result, async binder), failure", Rejected, false, binder => Err.Check(x => binder()), Err);
            AwaitableRules.ReceiverAwaitedOnce("Check(Awaitable<Result>, binder), success", Ok, t => t.Check(x => Rejected), rejected);
            AwaitableRules.ReceiverAwaitedOnce("Check(Awaitable<Result>, binder), failure", Err, t => t.Check(x => Rejected), Err);
            AwaitableRules.BothAwaitedOnce("Check(Awaitable<Result>, async binder), success", Ok, Accepted, true, (t, binder) => t.Check(x => binder()), Ok);
            AwaitableRules.BothAwaitedOnce("Check(Awaitable<Result>, async binder), failure", Err, Accepted, false, (t, binder) => t.Check(x => binder()), Err);
        }

        [Test]
        public void Check_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in CheckReceivers)
            {
                var expected = receiver.Check(x => PositiveOrError(x));
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("Check(Result, async binder)" + text,
                    () => receiver.Check(x => ManualAwaitable<Result<string, string>>.Completed(PositiveOrError(x))), expected);
                AwaitableRules.CompletesSynchronously("Check(Awaitable<Result>, binder)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).Check(x => PositiveOrError(x)), expected);
                AwaitableRules.CompletesSynchronously("Check(Awaitable<Result>, async binder)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).Check(x => ManualAwaitable<Result<string, string>>.Completed(PositiveOrError(x))), expected);
            }
        }

        /// <summary>X7 (#78): Awaitable keeps the thrown instance, whether or not the method has suspended.</summary>
        [Test]
        public void Check_Awaitable_X7_AThrownCancellation_FollowsTheInstanceRuleOfTheFlavor_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("Check X7 token");
            Func<int, Result<string, string>> binder = x => throw thrown;
            Func<int, Awaitable<Result<string, string>>> asyncBinder = x => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();
            var binderTask = new ManualAwaitable<Result<string, string>>();

            AwaitableRules.TheThrownInstanceWithoutSuspending("Check(Result, async binder)", () => Ok.Check(asyncBinder), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Check(completed Awaitable<Result>, binder)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).Check(binder), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Check(completed Awaitable<Result>, async binder)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).Check(asyncBinder), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("Check(pending Awaitable<Result>, binder)", () => receiver.Task.Check(binder), () => receiver.SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Check(pending Awaitable<Result>, async binder)", () => receiver2.Task.Check(asyncBinder), () => receiver2.SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Check(Result, async binder whose pending task is canceled)", () => Ok.Check(x => binderTask.Task), () => binderTask.SetException(thrown), thrown);
        }
#endif
    }
}
