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
    /// Result.Map. The synchronous anchors pin the row of the contract table (behavior-contract.md,
    /// section 4) and rules S1 to S4 (section 3); they are the reference of the matrix. The asynchronous
    /// overloads are compared with the synchronous one for every state of the receiver and of the
    /// selector (A1 to A6). Every test is a plain synchronous [Test]: the test completes the pending
    /// inputs itself.
    /// </summary>
    public sealed class MapTests
    {
        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Map_S2_OnSuccess_RunsTheSelectorOnceWithTheValue_AndReturnsSuccessOfItsResult()
        {
            var trace = new Trace();

            var result = Ok.Map(x =>
            {
                trace.Add("selector", x);
                return "v" + x;
            });

            Expect.Equal(result, Result<string, string>.Success("v3"));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(3)]"));
        }

        [Test]
        public void Map_S2_S3_OnFailure_DoesNotRunTheSelector_AndKeepsTheError()
        {
            var trace = new Trace();

            var result = Err.Map(x =>
            {
                trace.Add("selector", x);
                return "v" + x;
            });

            Expect.Equal(result, Result<string, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran off-path");
        }

        [Test]
        public void Map_S4_AnExceptionFromTheSelector_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<int, int> selector = x =>
            {
                trace.Add("selector", x);
                throw boom;
            };

            Expect.Equal(Run(() => Ok.Map(selector)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(3)]"));
        }

        [Test]
        public void Map_S1_NullSelector_ThrowsNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Func<int, int> selector = null;

            var onPath = Run(() => Ok.Map(selector));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Err.Map(selector), Err);
        }

        private static readonly Result<int, string>[] Receivers =
        {
            Result<int, string>.Success(3),
            Result<int, string>.Success(0),
            Result<int, string>.Failure("e1"),
            default,
        };

#if NOPE_UNITASK
        [Test]
        public void Map_UniTask_PendingReceiver_RunsTheSelectorOnlyAfterTheReceiverCompletes()
        {
            var receiver = new ManualUniTask<Result<int, string>>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => receiver.Task.Map(x =>
            {
                trace.Add("selector", x);
                return x + 1;
            }));

            Assert.That(probe.IsPending, Is.True, "Map completed before its receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran before the receiver completed");

            receiver.SetResult(Result<int, string>.Success(41));

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(41)]"));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
            Assert.That(receiver.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Map_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                "Result.Map", Receivers, x => x * 2 + 1,
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f));
        }

        [Test]
        public void Map_UniTask_A5_EachInputTaskIsAwaitedOnce_TheSelectorsTaskOnlyOnSuccess()
        {
            var mapped = Result<int, string>.Success(10);

            UniTaskRules.CallbackTaskAwaitedOnce("Map(Result, async selector), success", 10, true, selector => Ok.Map(x => selector()), mapped);
            UniTaskRules.CallbackTaskAwaitedOnce("Map(Result, async selector), failure", 10, false, selector => Err.Map(x => selector()), Err);
            UniTaskRules.ReceiverAwaitedOnce("Map(UniTask<Result>, selector), failure", Err, t => t.Map(x => 10), Err);
            UniTaskRules.BothAwaitedOnce("Map(UniTask<Result>, async selector), success", Ok, 10, true, (t, selector) => t.Map(x => selector()), mapped);
            UniTaskRules.BothAwaitedOnce("Map(UniTask<Result>, async selector), failure", Err, 10, false, (t, selector) => t.Map(x => selector()), Err);
        }

        [Test]
        public void Map_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in Receivers)
            {
                var expected = receiver.Map(x => x * 2 + 1);
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("Map(Result, async selector)" + text,
                    () => receiver.Map(x => ManualUniTask<int>.Completed(x * 2 + 1)), expected);
                UniTaskRules.CompletesSynchronously("Map(UniTask<Result>, selector)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).Map(x => x * 2 + 1), expected);
                UniTaskRules.CompletesSynchronously("Map(UniTask<Result>, async selector)" + text,
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).Map(x => ManualUniTask<int>.Completed(x * 2 + 1)), expected);
            }
        }

        [Test]
        public void Map_UniTask_X7_AThrownCancellation_IsANewInstanceUntilTheMethodHasSuspended_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("Map X7 token");
            Func<int, int> selector = x => throw thrown;
            Func<int, UniTask<int>> asyncSelector = x => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();
            var selectorTask = new ManualUniTask<int>();

            UniTaskRules.ANewInstanceWithTheSameToken("Map(Result, async selector)", () => Ok.Map(asyncSelector), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Map(completed UniTask<Result>, selector)", () => ManualUniTask<Result<int, string>>.Completed(Ok).Map(selector), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Map(completed UniTask<Result>, async selector)", () => ManualUniTask<Result<int, string>>.Completed(Ok).Map(asyncSelector), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("Map(pending UniTask<Result>, selector)", () => receiver.Task.Map(selector), () => receiver.SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Map(pending UniTask<Result>, async selector)", () => receiver2.Task.Map(asyncSelector), () => receiver2.SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Map(Result, async selector whose pending task is canceled)", () => Ok.Map(x => selectorTask.Task), () => selectorTask.SetException(thrown), thrown);
        }
#endif

#if NOPE_AWAITABLE
        [Test]
        public void Map_Awaitable_PendingReceiver_RunsTheSelectorOnlyAfterTheReceiverCompletes()
        {
            var receiver = new ManualAwaitable<Result<int, string>>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => receiver.Task.Map(x =>
            {
                trace.Add("selector", x);
                return x + 1;
            }));

            Assert.That(probe.IsPending, Is.True, "Map completed before its receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran before the receiver completed");

            receiver.SetResult(Result<int, string>.Success(41));

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(41)]"));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
        }

        [Test]
        public void Map_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                "Result.Map", Receivers, x => x * 2 + 1,
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f));
        }

        [Test]
        public void Map_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheSelectorsTaskOnlyOnSuccess()
        {
            var mapped = Result<int, string>.Success(10);

            AwaitableRules.CallbackTaskAwaitedOnce("Map(Result, async selector), success", 10, true, selector => Ok.Map(x => selector()), mapped);
            AwaitableRules.CallbackTaskAwaitedOnce("Map(Result, async selector), failure", 10, false, selector => Err.Map(x => selector()), Err);
            AwaitableRules.ReceiverAwaitedOnce("Map(Awaitable<Result>, selector), failure", Err, t => t.Map(x => 10), Err);
            AwaitableRules.BothAwaitedOnce("Map(Awaitable<Result>, async selector), success", Ok, 10, true, (t, selector) => t.Map(x => selector()), mapped);
            AwaitableRules.BothAwaitedOnce("Map(Awaitable<Result>, async selector), failure", Err, 10, false, (t, selector) => t.Map(x => selector()), Err);
        }

        [Test]
        public void Map_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in Receivers)
            {
                var expected = receiver.Map(x => x * 2 + 1);
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("Map(Result, async selector)" + text,
                    () => receiver.Map(x => ManualAwaitable<int>.Completed(x * 2 + 1)), expected);
                AwaitableRules.CompletesSynchronously("Map(Awaitable<Result>, selector)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).Map(x => x * 2 + 1), expected);
                AwaitableRules.CompletesSynchronously("Map(Awaitable<Result>, async selector)" + text,
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).Map(x => ManualAwaitable<int>.Completed(x * 2 + 1)), expected);
            }
        }

        [Test]
        public void Map_Awaitable_X7_AThrownCancellation_IsTheThrownInstanceWhetherOrNotTheMethodHasSuspended_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("Map X7 token");
            Func<int, int> selector = x => throw thrown;
            Func<int, Awaitable<int>> asyncSelector = x => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();
            var selectorTask = new ManualAwaitable<int>();

            AwaitableRules.TheThrownInstanceWithoutSuspending("Map(Result, async selector)", () => Ok.Map(asyncSelector), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Map(completed Awaitable<Result>, selector)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).Map(selector), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Map(completed Awaitable<Result>, async selector)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).Map(asyncSelector), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("Map(pending Awaitable<Result>, selector)", () => receiver.Task.Map(selector), () => receiver.SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Map(pending Awaitable<Result>, async selector)", () => receiver2.Task.Map(asyncSelector), () => receiver2.SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Map(Result, async selector whose pending task is canceled)", () => Ok.Map(x => selectorTask.Task), () => selectorTask.SetException(thrown), thrown);
        }
#endif
    }
}
