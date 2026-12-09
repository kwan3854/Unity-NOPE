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
    /// Result.Ensure. The synchronous anchors pin the row of the contract table (behavior-contract.md,
    /// section 4): on a success the predicate decides between the receiver and Failure(error); a
    /// failure keeps its own error, not the error argument. Rules S1 to S4 (section 3).
    /// </summary>
    public sealed class EnsureTests
    {
        private const string EnsureError = "not ensured";

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Ensure_S2_OnSuccess_PredicateTrue_RunsItOnceWithTheValue_AndReturnsTheReceiver()
        {
            var trace = new Trace();

            var result = Ok.Ensure(x =>
            {
                trace.Add("predicate", x);
                return true;
            }, EnsureError);

            Expect.Equal(result, Ok);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3)]"));
        }

        [Test]
        public void Ensure_S2_OnSuccess_PredicateFalse_RunsItOnceWithTheValue_AndReturnsFailureOfTheErrorArgument()
        {
            var trace = new Trace();

            var result = Ok.Ensure(x =>
            {
                trace.Add("predicate", x);
                return false;
            }, EnsureError);

            Expect.Equal(result, Result<int, string>.Failure(EnsureError));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3)]"));
        }

        [Test]
        public void Ensure_S2_S3_OnFailure_DoesNotRunThePredicate_AndKeepsItsOwnError_NotTheErrorArgument()
        {
            var trace = new Trace();

            var result = Err.Ensure(x =>
            {
                trace.Add("predicate", x);
                return false;
            }, EnsureError);

            Expect.Equal(result, Result<int, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "the predicate ran off-path");
        }

        [Test]
        public void Ensure_S4_AnExceptionFromThePredicate_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<int, bool> predicate = x =>
            {
                trace.Add("predicate", x);
                throw boom;
            };

            Expect.Equal(Run(() => Ok.Ensure(predicate, EnsureError)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3)]"));
        }

        [Test]
        public void Ensure_S1_NullPredicate_ThrowsNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Func<int, bool> predicate = null;

            var onPath = Run(() => Ok.Ensure(predicate, EnsureError));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Err.Ensure(predicate, EnsureError), Err);
        }

#if NOPE_UNITASK || NOPE_AWAITABLE
        /// <summary>Success(0) fails the predicate.</summary>
        private static readonly Result<int, string>[] EnsureReceivers = { Ok, Result<int, string>.Success(0), Err, default };

        private static bool Positive(int x) => x > 0;
#endif

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        [Test]
        public void Ensure_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, int, bool, Result<int, string>>(
                "Result.Ensure", EnsureReceivers, Positive,
                (r, f) => r.Ensure(f, EnsureError),
                (r, f) => r.Ensure(f, EnsureError),
                (r, f) => r.Ensure(f, EnsureError),
                (r, f) => r.Ensure(f, EnsureError));
        }

        [Test]
        public void Ensure_UniTask_A5_EachInputTaskIsAwaitedOnce_ThePredicatesTaskOnlyOnSuccess()
        {
            var invalid = Result<int, string>.Failure(EnsureError);

            UniTaskRules.CallbackTaskAwaitedOnce("Ensure(Result, async predicate), success", false, true, predicate => Ok.Ensure(x => predicate(), EnsureError), invalid);
            UniTaskRules.CallbackTaskAwaitedOnce("Ensure(Result, async predicate), failure", false, false, predicate => Err.Ensure(x => predicate(), EnsureError), Err);
            UniTaskRules.ReceiverAwaitedOnce("Ensure(UniTask<Result>, predicate), success", Ok, t => t.Ensure(x => false, EnsureError), invalid);
            UniTaskRules.ReceiverAwaitedOnce("Ensure(UniTask<Result>, predicate), failure", Err, t => t.Ensure(x => false, EnsureError), Err);
            UniTaskRules.BothAwaitedOnce("Ensure(UniTask<Result>, async predicate), success", Ok, true, true, (t, predicate) => t.Ensure(x => predicate(), EnsureError), Ok);
            UniTaskRules.BothAwaitedOnce("Ensure(UniTask<Result>, async predicate), failure", Err, true, false, (t, predicate) => t.Ensure(x => predicate(), EnsureError), Err);
        }

        [Test]
        public void Ensure_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in EnsureReceivers)
            {
                var expected = receiver.Ensure(x => Positive(x), EnsureError);
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("Ensure(Result, async predicate)" + text,
                    () => receiver.Ensure(x => ManualUniTask<bool>.Completed(Positive(x)), EnsureError), expected);
                UniTaskRules.CompletesSynchronously("Ensure(UniTask<Result>, predicate)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).Ensure(x => Positive(x), EnsureError), expected);
                UniTaskRules.CompletesSynchronously("Ensure(UniTask<Result>, async predicate)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).Ensure(x => ManualUniTask<bool>.Completed(Positive(x)), EnsureError), expected);
            }
        }

        [Test]
        public void Ensure_UniTask_X7_AThrownCancellation_IsANewInstanceUntilTheMethodHasSuspended_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("Ensure X7 token");
            Func<int, bool> predicate = x => throw thrown;
            Func<int, UniTask<bool>> asyncPredicate = x => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();
            var predicateTask = new ManualUniTask<bool>();

            UniTaskRules.ANewInstanceWithTheSameToken("Ensure(Result, async predicate)", () => Ok.Ensure(asyncPredicate, EnsureError), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Ensure(completed UniTask<Result>, predicate)", () => ManualUniTask<Result<int, string>>.Completed(Ok).Ensure(predicate, EnsureError), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Ensure(completed UniTask<Result>, async predicate)", () => ManualUniTask<Result<int, string>>.Completed(Ok).Ensure(asyncPredicate, EnsureError), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("Ensure(pending UniTask<Result>, predicate)", () => receiver.Task.Ensure(predicate, EnsureError), () => receiver.SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Ensure(pending UniTask<Result>, async predicate)", () => receiver2.Task.Ensure(asyncPredicate, EnsureError), () => receiver2.SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Ensure(Result, async predicate whose pending task is canceled)", () => Ok.Ensure(x => predicateTask.Task, EnsureError), () => predicateTask.SetException(thrown), thrown);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable ---------------------------------------------------------------------------

        [Test]
        public void Ensure_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, bool, Result<int, string>>(
                "Result.Ensure", EnsureReceivers, Positive,
                (r, f) => r.Ensure(f, EnsureError),
                (r, f) => r.Ensure(f, EnsureError),
                (r, f) => r.Ensure(f, EnsureError),
                (r, f) => r.Ensure(f, EnsureError));
        }

        [Test]
        public void Ensure_Awaitable_A5_EachInputTaskIsAwaitedOnce_ThePredicatesTaskOnlyOnSuccess()
        {
            var invalid = Result<int, string>.Failure(EnsureError);

            AwaitableRules.CallbackTaskAwaitedOnce("Ensure(Result, async predicate), success", false, true, predicate => Ok.Ensure(x => predicate(), EnsureError), invalid);
            AwaitableRules.CallbackTaskAwaitedOnce("Ensure(Result, async predicate), failure", false, false, predicate => Err.Ensure(x => predicate(), EnsureError), Err);
            AwaitableRules.ReceiverAwaitedOnce("Ensure(Awaitable<Result>, predicate), success", Ok, t => t.Ensure(x => false, EnsureError), invalid);
            AwaitableRules.ReceiverAwaitedOnce("Ensure(Awaitable<Result>, predicate), failure", Err, t => t.Ensure(x => false, EnsureError), Err);
            AwaitableRules.BothAwaitedOnce("Ensure(Awaitable<Result>, async predicate), success", Ok, true, true, (t, predicate) => t.Ensure(x => predicate(), EnsureError), Ok);
            AwaitableRules.BothAwaitedOnce("Ensure(Awaitable<Result>, async predicate), failure", Err, true, false, (t, predicate) => t.Ensure(x => predicate(), EnsureError), Err);
        }

        [Test]
        public void Ensure_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in EnsureReceivers)
            {
                var expected = receiver.Ensure(x => Positive(x), EnsureError);
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("Ensure(Result, async predicate)" + text,
                    () => receiver.Ensure(x => ManualAwaitable<bool>.Completed(Positive(x)), EnsureError), expected);
                AwaitableRules.CompletesSynchronously("Ensure(Awaitable<Result>, predicate)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).Ensure(x => Positive(x), EnsureError), expected);
                AwaitableRules.CompletesSynchronously("Ensure(Awaitable<Result>, async predicate)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).Ensure(x => ManualAwaitable<bool>.Completed(Positive(x)), EnsureError), expected);
            }
        }

        [Test]
        public void Ensure_Awaitable_X7_AThrownCancellation_IsTheThrownInstanceWhetherOrNotTheMethodHasSuspended_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("Ensure X7 token");
            Func<int, bool> predicate = x => throw thrown;
            Func<int, Awaitable<bool>> asyncPredicate = x => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();
            var predicateTask = new ManualAwaitable<bool>();

            AwaitableRules.TheThrownInstanceWithoutSuspending("Ensure(Result, async predicate)", () => Ok.Ensure(asyncPredicate, EnsureError), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Ensure(completed Awaitable<Result>, predicate)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).Ensure(predicate, EnsureError), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Ensure(completed Awaitable<Result>, async predicate)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).Ensure(asyncPredicate, EnsureError), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("Ensure(pending Awaitable<Result>, predicate)", () => receiver.Task.Ensure(predicate, EnsureError), () => receiver.SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Ensure(pending Awaitable<Result>, async predicate)", () => receiver2.Task.Ensure(asyncPredicate, EnsureError), () => receiver2.SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Ensure(Result, async predicate whose pending task is canceled)", () => Ok.Ensure(x => predicateTask.Task, EnsureError), () => predicateTask.SetException(thrown), thrown);
        }
#endif
    }
}
