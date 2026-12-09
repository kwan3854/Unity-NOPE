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
    /// Result.MapError. Its on-path is the failure: the selector runs on the error, and a success is
    /// passed on. The synchronous anchors pin the row of the contract table (behavior-contract.md,
    /// section 4) and rules S1 to S4 (section 3).
    /// </summary>
    public sealed class MapErrorTests
    {
        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void MapError_S2_OnFailure_RunsTheSelectorOnceWithTheError_AndReturnsFailureOfItsResult()
        {
            var trace = new Trace();

            var result = Err.MapError(e =>
            {
                trace.Add("errorSelector", e);
                return e.Length + 40;
            });

            Expect.Equal(result, Result<int, int>.Failure(42));
            Assert.That(trace.ToString(), Is.EqualTo("[errorSelector(\"e1\")]"));
        }

        [Test]
        public void MapError_S2_S3_OnSuccess_DoesNotRunTheSelector_AndKeepsTheValue()
        {
            var trace = new Trace();

            var result = Ok.MapError(e =>
            {
                trace.Add("errorSelector", e);
                return e.Length + 40;
            });

            Expect.Equal(result, Result<int, int>.Success(Value));
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran off-path");
        }

        [Test]
        public void MapError_S4_AnExceptionFromTheSelector_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<string, int> errorSelector = e =>
            {
                trace.Add("errorSelector", e);
                throw boom;
            };

            Expect.Equal(Run(() => Err.MapError(errorSelector)), Outcome<Result<int, int>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[errorSelector(\"e1\")]"));
        }

        [Test]
        public void MapError_S1_NullSelector_ThrowsNullReferenceOnFailure_AndNothingOnSuccess()
        {
            Func<string, int> errorSelector = null;

            var onPath = Run(() => Err.MapError(errorSelector));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Ok.MapError(errorSelector), Result<int, int>.Success(Value));
        }

#if NOPE_UNITASK || NOPE_AWAITABLE
        private static string Mapped(string e) => "mapped " + e;
#endif

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        [Test]
        public void MapError_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, string, string, Result<int, string>>(
                "Result.MapError", AsyncReceivers, Mapped,
                (r, f) => r.MapError(f),
                (r, f) => r.MapError(f),
                (r, f) => r.MapError(f),
                (r, f) => r.MapError(f));
        }

        [Test]
        public void MapError_UniTask_A5_EachInputTaskIsAwaitedOnce_TheSelectorsTaskOnlyOnFailure()
        {
            var mapped = Result<int, string>.Failure("mapped");

            UniTaskRules.CallbackTaskAwaitedOnce("MapError(Result, async selector), failure", "mapped", true, selector => Err.MapError(e => selector()), mapped);
            UniTaskRules.CallbackTaskAwaitedOnce("MapError(Result, async selector), success", "mapped", false, selector => Ok.MapError(e => selector()), Ok);
            UniTaskRules.ReceiverAwaitedOnce("MapError(UniTask<Result>, selector), failure", Err, t => t.MapError(e => "mapped"), mapped);
            UniTaskRules.ReceiverAwaitedOnce("MapError(UniTask<Result>, selector), success", Ok, t => t.MapError(e => "mapped"), Ok);
            UniTaskRules.BothAwaitedOnce("MapError(UniTask<Result>, async selector), failure", Err, "mapped", true, (t, selector) => t.MapError(e => selector()), mapped);
            UniTaskRules.BothAwaitedOnce("MapError(UniTask<Result>, async selector), success", Ok, "mapped", false, (t, selector) => t.MapError(e => selector()), Ok);
        }

        [Test]
        public void MapError_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var expected = receiver.MapError(e => Mapped(e));
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("MapError(Result, async selector)" + text,
                    () => receiver.MapError(e => ManualUniTask<string>.Completed(Mapped(e))), expected);
                UniTaskRules.CompletesSynchronously("MapError(UniTask<Result>, selector)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).MapError(e => Mapped(e)), expected);
                UniTaskRules.CompletesSynchronously("MapError(UniTask<Result>, async selector)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).MapError(e => ManualUniTask<string>.Completed(Mapped(e))), expected);
            }
        }

        [Test]
        public void MapError_UniTask_X7_AThrownCancellation_IsANewInstanceUntilTheMethodHasSuspended_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("MapError X7 token");
            Func<string, string> selector = e => throw thrown;
            Func<string, UniTask<string>> asyncSelector = e => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();
            var selectorTask = new ManualUniTask<string>();

            UniTaskRules.ANewInstanceWithTheSameToken("MapError(Result, async selector)", () => Err.MapError(asyncSelector), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("MapError(completed UniTask<Result>, selector)", () => ManualUniTask<Result<int, string>>.Completed(Err).MapError(selector), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("MapError(completed UniTask<Result>, async selector)", () => ManualUniTask<Result<int, string>>.Completed(Err).MapError(asyncSelector), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("MapError(pending UniTask<Result>, selector)", () => receiver.Task.MapError(selector), () => receiver.SetResult(Err), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("MapError(pending UniTask<Result>, async selector)", () => receiver2.Task.MapError(asyncSelector), () => receiver2.SetResult(Err), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("MapError(Result, async selector whose pending task is canceled)", () => Err.MapError(e => selectorTask.Task), () => selectorTask.SetException(thrown), thrown);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable ---------------------------------------------------------------------------

        [Test]
        public void MapError_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, string, string, Result<int, string>>(
                "Result.MapError", AsyncReceivers, Mapped,
                (r, f) => r.MapError(f),
                (r, f) => r.MapError(f),
                (r, f) => r.MapError(f),
                (r, f) => r.MapError(f));
        }

        [Test]
        public void MapError_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheSelectorsTaskOnlyOnFailure()
        {
            var mapped = Result<int, string>.Failure("mapped");

            AwaitableRules.CallbackTaskAwaitedOnce("MapError(Result, async selector), failure", "mapped", true, selector => Err.MapError(e => selector()), mapped);
            AwaitableRules.CallbackTaskAwaitedOnce("MapError(Result, async selector), success", "mapped", false, selector => Ok.MapError(e => selector()), Ok);
            AwaitableRules.ReceiverAwaitedOnce("MapError(Awaitable<Result>, selector), failure", Err, t => t.MapError(e => "mapped"), mapped);
            AwaitableRules.ReceiverAwaitedOnce("MapError(Awaitable<Result>, selector), success", Ok, t => t.MapError(e => "mapped"), Ok);
            AwaitableRules.BothAwaitedOnce("MapError(Awaitable<Result>, async selector), failure", Err, "mapped", true, (t, selector) => t.MapError(e => selector()), mapped);
            AwaitableRules.BothAwaitedOnce("MapError(Awaitable<Result>, async selector), success", Ok, "mapped", false, (t, selector) => t.MapError(e => selector()), Ok);
        }

        [Test]
        public void MapError_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var expected = receiver.MapError(e => Mapped(e));
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("MapError(Result, async selector)" + text,
                    () => receiver.MapError(e => ManualAwaitable<string>.Completed(Mapped(e))), expected);
                AwaitableRules.CompletesSynchronously("MapError(Awaitable<Result>, selector)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).MapError(e => Mapped(e)), expected);
                AwaitableRules.CompletesSynchronously("MapError(Awaitable<Result>, async selector)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).MapError(e => ManualAwaitable<string>.Completed(Mapped(e))), expected);
            }
        }

        [Test]
        public void MapError_Awaitable_X7_AThrownCancellation_IsTheThrownInstanceWhetherOrNotTheMethodHasSuspended_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("MapError X7 token");
            Func<string, string> selector = e => throw thrown;
            Func<string, Awaitable<string>> asyncSelector = e => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();
            var selectorTask = new ManualAwaitable<string>();

            AwaitableRules.TheThrownInstanceWithoutSuspending("MapError(Result, async selector)", () => Err.MapError(asyncSelector), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("MapError(completed Awaitable<Result>, selector)", () => ManualAwaitable<Result<int, string>>.Completed(Err).MapError(selector), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("MapError(completed Awaitable<Result>, async selector)", () => ManualAwaitable<Result<int, string>>.Completed(Err).MapError(asyncSelector), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("MapError(pending Awaitable<Result>, selector)", () => receiver.Task.MapError(selector), () => receiver.SetResult(Err), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("MapError(pending Awaitable<Result>, async selector)", () => receiver2.Task.MapError(asyncSelector), () => receiver2.SetResult(Err), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("MapError(Result, async selector whose pending task is canceled)", () => Err.MapError(e => selectorTask.Task), () => selectorTask.SetException(thrown), thrown);
        }
#endif
    }
}
