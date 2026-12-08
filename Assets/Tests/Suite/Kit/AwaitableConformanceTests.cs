#if NOPE_AWAITABLE
using System;
using System.Threading;
using NOPE.TestKit;
using NUnit.Framework;
using UnityEngine;

namespace NOPE.Tests.Suite.Kit
{
    /// <summary>
    /// What the suite relies on in an Awaitable. On .NET these tests run against the Awaitable double
    /// (dotnet/src/UnityEngine.AwaitableDouble), in Unity against the real type: the same source, so
    /// a difference between the double and Unity is a failing test and not a wrong assumption.
    /// The tests in the category "dotnet-only" state what only the double does.
    /// </summary>
    public sealed class AwaitableConformanceTests
    {
        private static async Awaitable<int> PlusOne(Awaitable<int> awaitable) => await awaitable + 1;

        private static async Awaitable<int> ThrowAfter(Awaitable awaitable, Exception exception)
        {
            await awaitable;
            throw exception;
        }

        [Test]
        public void ACompletedSource_GivesItsResult()
        {
            var source = new AwaitableCompletionSource<int>();
            source.SetResult(5);

            var awaiter = source.Awaitable.GetAwaiter();

            Assert.IsTrue(awaiter.IsCompleted);
            Assert.AreEqual(5, awaiter.GetResult());
        }

        [Test]
        public void APendingSource_RunsItsContinuationInsideSetResult()
        {
            var source = new AwaitableCompletionSource<int>();
            var awaiter = source.Awaitable.GetAwaiter();
            var result = 0;

            Assert.IsFalse(awaiter.IsCompleted);
            awaiter.OnCompleted(() => result = awaiter.GetResult());
            Assert.AreEqual(0, result);

            source.SetResult(5);

            Assert.AreEqual(5, result, "the continuation runs inline, without a frame in between");
        }

        [Test]
        public void ASourceWithoutAResult_CompletesTheSameWay()
        {
            var source = new AwaitableCompletionSource();
            var awaiter = source.Awaitable.GetAwaiter();
            var ran = false;

            Assert.IsFalse(awaiter.IsCompleted);
            awaiter.OnCompleted(() =>
            {
                awaiter.GetResult();
                ran = true;
            });
            Assert.IsFalse(ran);

            source.SetResult();

            Assert.IsTrue(ran);
        }

        [Test]
        public void AnException_IsRethrownAsTheSameInstance()
        {
            var fault = new InvalidOperationException("boom");
            var source = new AwaitableCompletionSource<int>();
            source.SetException(fault);

            var thrown = Assert.Throws<InvalidOperationException>(() => source.Awaitable.GetAwaiter().GetResult());

            Assert.AreSame(fault, thrown);
        }

        [Test]
        public void AnOperationCanceledException_IsRethrownAsTheSameInstance()
        {
            var cancellation = new OperationCanceledException(CancelTokens.Create("a token"));
            var source = new AwaitableCompletionSource<int>();
            source.SetException(cancellation);

            var thrown = Assert.Throws<OperationCanceledException>(() => source.Awaitable.GetAwaiter().GetResult());

            Assert.AreSame(cancellation, thrown);
        }

        [Test]
        public void SetCanceled_ThrowsAnOperationCanceledExceptionWithoutAToken()
        {
            var source = new AwaitableCompletionSource<int>();
            source.SetCanceled();

            var thrown = Assert.Throws<OperationCanceledException>(() => source.Awaitable.GetAwaiter().GetResult());

            Assert.AreEqual(CancellationToken.None, thrown.CancellationToken);
        }

        [Test]
        public void AnAsyncMethod_CompletesInsideTheCompletionOfWhatItAwaits()
        {
            var source = new AwaitableCompletionSource<int>();
            var awaiter = PlusOne(source.Awaitable).GetAwaiter();
            var result = 0;
            awaiter.OnCompleted(() => result = awaiter.GetResult());
            Assert.IsFalse(awaiter.IsCompleted);

            source.SetResult(4);

            Assert.AreEqual(5, result);
        }

        [Test]
        public void AnAsyncMethodThatThrows_RethrowsTheSameInstance_BeforeAndAfterASuspension()
        {
            var fault = new InvalidOperationException("boom");
            var cancellation = new OperationCanceledException(CancelTokens.Create("a token"));
            var pending = new AwaitableCompletionSource();
            var pendingCanceled = new AwaitableCompletionSource();

            var before = ThrowAfter(ManualAwaitable.Completed(), fault).GetAwaiter();
            var beforeCanceled = ThrowAfter(ManualAwaitable.Completed(), cancellation).GetAwaiter();
            var after = ThrowAfter(pending.Awaitable, fault).GetAwaiter();
            var afterCanceled = ThrowAfter(pendingCanceled.Awaitable, cancellation).GetAwaiter();
            pending.SetResult();
            pendingCanceled.SetResult();

            Assert.AreSame(fault, Assert.Throws<InvalidOperationException>(() => before.GetResult()));
            Assert.AreSame(fault, Assert.Throws<InvalidOperationException>(() => after.GetResult()));
            Assert.AreSame(cancellation, Assert.Throws<OperationCanceledException>(() => beforeCanceled.GetResult()));
            Assert.AreSame(cancellation, Assert.Throws<OperationCanceledException>(() => afterCanceled.GetResult()));
        }

        [Test]
        public void CompletingASourceTwice_Throws()
        {
            var source = new AwaitableCompletionSource<int>();
            source.SetResult(1);

            Assert.Throws<InvalidOperationException>(() => source.SetResult(2));
            Assert.IsFalse(source.TrySetResult(2));
            Assert.IsFalse(source.TrySetException(new InvalidOperationException("boom")));
            Assert.IsFalse(source.TrySetCanceled());
        }

        [Test]
        public void ManualAwaitable_CannotCountItsAwaits()
        {
            var source = new ManualAwaitable<int>();
            var withoutResult = new ManualAwaitable();
            AwaitableProbe.Observe(() => source.Task);

            Assert.IsFalse(ManualAwaitable.CountsAwaits);
            Assert.AreEqual(-1, source.AwaitCount);
            Assert.AreEqual(-1, withoutResult.AwaitCount);
        }

#if !UNITY_5_3_OR_NEWER
        // In Unity an Awaitable goes back to a pool when its result is taken; awaiting it again is
        // undefined there. The double makes that a failure, so the .NET runs find a second await
        // that the await counter of the UniTask flavor finds in the other half.

        private const string AwaitedTwice = "Awaitable double: awaited more than once. A Unity Awaitable is pooled and can be awaited only once.";

        [Test]
        [Category("dotnet-only")]
        public void Double_ASecondAwait_Throws()
        {
            var completed = new AwaitableCompletionSource<int>();
            completed.SetResult(1);
            var awaitable = completed.Awaitable;
            awaitable.GetAwaiter().GetResult();
            var pending = new AwaitableCompletionSource<int>().Awaitable;
            pending.GetAwaiter().OnCompleted(() => { });

            var afterResult = Assert.Throws<InvalidOperationException>(() => awaitable.GetAwaiter().GetResult());
            var subscribeAfterResult = Assert.Throws<InvalidOperationException>(() => awaitable.GetAwaiter().OnCompleted(() => { }));
            var secondSubscription = Assert.Throws<InvalidOperationException>(() => pending.GetAwaiter().OnCompleted(() => { }));

            Assert.AreEqual(AwaitedTwice, afterResult.Message);
            Assert.AreEqual(AwaitedTwice, subscribeAfterResult.Message);
            Assert.AreEqual(AwaitedTwice, secondSubscription.Message);
        }

        [Test]
        [Category("dotnet-only")]
        public void Double_GetResultBeforeCompletion_Throws()
        {
            var source = new AwaitableCompletionSource<int>();

            Assert.Throws<InvalidOperationException>(() => source.Awaitable.GetAwaiter().GetResult());
        }

        [Test]
        [Category("dotnet-only")]
        public void Double_Driver_ReportsASourceThatIsAwaitedTwice()
        {
            Func<Awaitable<int>, Func<int, int>, Awaitable<int>> awaitsTwice = async (x, f) =>
            {
                await x;
                return f(await x);
            };

            var e = Assert.Throws<AssertionException>(() => AwaitableEquivalence.Unary<int, int, int, int>("Toy.Apply", new[] { 3 }, v => v * 10,
                (x, f) => f(x),
                async (x, f) => await f(x),
                awaitsTwice,
                async (x, f) => await f(await x)));

            CollectionAssert.Contains((string[])e.Data[Failures.DataKey],
                "task receiver, sync callback: receiver=3/CompletedValue callback=CompletedValue: outcome Faulted(InvalidOperationException: "
                + AwaitedTwice + "), sync overload gives Value(30)");
        }
#endif
    }
}
#endif
