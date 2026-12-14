#if NOPE_UNITASK
using System;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// ToMaybe() of a UniTask&lt;(bool IsCanceled, T Result)&gt;, the task that UniTask's SuppressCancellationThrow()
    /// returns (#106; behavior-contract.md, section 6): "a value, unless canceled". The method exists for UniTask
    /// only, since an Awaitable has no such operator. So these tests name no flavor: there is no Awaitable twin to
    /// write (gate 6 pairs the tests that name one).
    /// </summary>
    public sealed class ToMaybeTests
    {
        private static UniTask<(bool IsCanceled, T Result)> Completed<T>(bool isCanceled, T result)
        {
            return ManualUniTask<(bool IsCanceled, T Result)>.Completed((isCanceled, result));
        }

        private static Outcome<Maybe<T>> Observed<T>(UniTask<(bool IsCanceled, T Result)> task)
        {
            var probe = UniTaskProbe.Observe(() => task.ToMaybe());

            Assert.That(probe.CompletedSynchronously, Is.True, "a completed task gives a completed task (A6)");
            return probe.Outcome;
        }

        [Test]
        public void ToMaybe_OfATaskThatWasNotCanceled_IsSomeOfItsResult()
        {
            Expect.Equal(Observed(Completed(false, 42)), Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            Expect.Equal(Observed(Completed(false, "text")), Outcome<Maybe<string>>.OfValue(Maybe<string>.From("text")));
            Expect.Equal(Observed(Completed(false, 0)), Outcome<Maybe<int>>.OfValue(Maybe<int>.From(0)), "the default of a value type is a value");
        }

        [Test]
        public void ToMaybe_OfACanceledTask_IsNone_WhateverItsResult()
        {
            Expect.Equal(Observed(Completed(true, 0)), Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Expect.Equal(Observed(Completed<string>(true, null)), Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
            Expect.Equal(Observed(Completed(true, 42)), Outcome<Maybe<int>>.OfValue(Maybe<int>.None), "IsCanceled decides, not the result");
        }

        [Test]
        public void ToMaybe_OfATaskThatCompletedWithNull_IsNone_AsForACanceledTask()
        {
            // The documented limit: Maybe.From(null) is None, so a null result and a cancellation give the same Maybe.
            Expect.Equal(Observed(Completed<string>(false, null)), Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
            Expect.Equal(Observed(Completed<int?>(false, null)), Outcome<Maybe<int?>>.OfValue(Maybe<int?>.None));
            Expect.Equal(Observed(Completed<int?>(false, 7)), Outcome<Maybe<int?>>.OfValue(Maybe<int?>.From(7)));
        }

        [Test]
        public void ToMaybe_OfAFaultedTask_FaultsTheReturnedTask_WithTheSameInstance()
        {
            // SuppressCancellationThrow turns a cancellation into a value, not a fault: a fault is not a cancellation.
            var boom = new InvalidOperationException("boom");
            var pending = new ManualUniTask<(bool IsCanceled, int Result)>();

            Expect.Equal(Observed(ManualUniTask<(bool IsCanceled, int Result)>.Faulted(boom)), Outcome<Maybe<int>>.Faulted(boom), "completed");

            var probe = UniTaskProbe.Observe(() => pending.Task.ToMaybe());
            Assert.That(probe.IsPending, Is.True, "completed before its task");
            pending.SetException(boom);
            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.Faulted(boom), "pending");
        }

        [Test]
        public void ToMaybe_OfATupleTaskThatIsItselfCanceled_CancelsTheReturnedTask()
        {
            // Not what SuppressCancellationThrow returns, but a task of the tuple can be canceled like any other task.
            var token = CancelTokens.Create("ToMaybe token");

            Expect.Equal(Observed(ManualUniTask<(bool IsCanceled, int Result)>.Canceled(token)), Outcome<Maybe<int>>.Canceled(token));
        }

        [Test]
        public void ToMaybe_OfAPendingTask_CompletesWhenTheTaskCompletes_AndAwaitsItOnce()
        {
            var succeeded = new ManualUniTask<(bool IsCanceled, int Result)>();
            var canceled = new ManualUniTask<(bool IsCanceled, int Result)>();

            var some = UniTaskProbe.Observe(() => succeeded.Task.ToMaybe());
            var none = UniTaskProbe.Observe(() => canceled.Task.ToMaybe());

            Assert.That(some.IsPending && none.IsPending, Is.True, "completed before its task");
            succeeded.SetResult((false, 42));
            canceled.SetResult((true, 0));
            Expect.Equal(some.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            Expect.Equal(none.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Assert.That(succeeded.AwaitCount, Is.EqualTo(1), "awaits of the task (A5)");
            Assert.That(canceled.AwaitCount, Is.EqualTo(1), "awaits of the task (A5)");
        }

        [Test]
        public void ToMaybe_AfterSuppressCancellationThrow_IsSomeOfTheResult_NoneWhenCanceled_AndAFaultStaysAFault()
        {
            var token = CancelTokens.Create("ToMaybe SuppressCancellationThrow token");
            var boom = new InvalidOperationException("boom");
            var pendingValue = new ManualUniTask<int>();
            var pendingCancellation = new ManualUniTask<int>();

            Expect.Equal(Observed(ManualUniTask<int>.Completed(42).SuppressCancellationThrow()), Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)), "completed");
            Expect.Equal(Observed(ManualUniTask<int>.Canceled(token).SuppressCancellationThrow()), Outcome<Maybe<int>>.OfValue(Maybe<int>.None), "canceled");
            Expect.Equal(Observed(ManualUniTask<int>.Faulted(boom).SuppressCancellationThrow()), Outcome<Maybe<int>>.Faulted(boom), "faulted");

            var some = UniTaskProbe.Observe(() => pendingValue.Task.SuppressCancellationThrow().ToMaybe());
            var none = UniTaskProbe.Observe(() => pendingCancellation.Task.SuppressCancellationThrow().ToMaybe());
            Assert.That(some.IsPending && none.IsPending, Is.True, "completed before its task");
            pendingValue.SetResult(7);
            pendingCancellation.SetCanceled(token);
            Expect.Equal(some.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(7)), "pending, then completed");
            Expect.Equal(none.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None), "pending, then canceled");
        }
    }
}
#endif
