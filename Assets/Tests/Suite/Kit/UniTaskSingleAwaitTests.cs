#if NOPE_UNITASK
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    /// <summary>
    /// UniTask only: a ManualUniTask accepts one await, counts the awaits, and the drivers report an
    /// implementation that awaits a task twice (contract A5). This file has no Awaitable twin: an
    /// Awaitable cannot count, see AwaitableConformanceTests for what the double does.
    /// </summary>
    public sealed class UniTaskSingleAwaitTests
    {
        private const string AwaitedTwice =
            "ManualUniTask: awaited more than once. The task of an async UniTask method can be awaited only once.";

        private static readonly CancellationToken Token = CancelTokens.Create("a token");

        [Test]
        public void ManualUniTask_CountsItsAwaits()
        {
            var completed = new ManualUniTask<int>();
            var pending = new ManualUniTask<int>();
            completed.SetResult(1);

            Assert.IsTrue(ManualUniTask.CountsAwaits);
            Assert.AreEqual(0, completed.AwaitCount);
            Assert.AreEqual(0, pending.AwaitCount);

            UniTaskProbe.Observe(() => completed.Task);
            UniTaskProbe.Observe(() => pending.Task);

            Assert.AreEqual(1, completed.AwaitCount);
            Assert.AreEqual(1, pending.AwaitCount, "an await counts from the moment it subscribes");
            pending.SetResult(1);
            Assert.AreEqual(1, pending.AwaitCount);

            // The reads of the status, which tell the fast path of #82 from an await: UniTask.Status and IsCompleted count,
            // GetResult and UnsafeGetStatus do not.
            Assert.AreEqual(1, completed.StatusReads, "the probe's await read it once");
            Assert.AreEqual(1, pending.StatusReads);
            Assert.AreEqual(UniTaskStatus.Succeeded, completed.Task.Status);
            completed.UnsafeGetStatus();
            Assert.AreEqual(2, completed.StatusReads);
            var plain = new ManualUniTask();
            Assert.AreEqual(UniTaskStatus.Pending, plain.Task.Status);
            Assert.IsFalse(plain.Task.GetAwaiter().IsCompleted);
            plain.UnsafeGetStatus();
            Assert.AreEqual(2, plain.StatusReads);
        }

        [Test]
        public void ManualUniTask_ASecondAwaitOfACompletedTask_Throws()
        {
            var source = new ManualUniTask<int>();
            source.SetResult(1);
            var task = source.Task;
            Assert.AreEqual(1, task.GetAwaiter().GetResult());

            var e = Assert.Throws<InvalidOperationException>(() => task.GetAwaiter().GetResult());

            Assert.AreEqual(AwaitedTwice, e.Message);
            Assert.AreEqual(2, source.AwaitCount);
        }

        [Test]
        public void ManualUniTask_ASecondAwaitOfAPendingTask_Throws()
        {
            var source = new ManualUniTask<int>();
            var task = source.Task;
            task.GetAwaiter().OnCompleted(() => { });

            var e = Assert.Throws<InvalidOperationException>(() => task.GetAwaiter().OnCompleted(() => { }));

            Assert.AreEqual(AwaitedTwice, e.Message);
            Assert.AreEqual(2, source.AwaitCount);
        }

        [Test]
        public void ManualUniTask_AnAwaitAfterTheResultWasTaken_Throws()
        {
            var source = new ManualUniTask<int>();
            source.SetResult(1);
            var task = source.Task;
            task.GetAwaiter().GetResult();

            var e = Assert.Throws<InvalidOperationException>(() => task.GetAwaiter().OnCompleted(() => { }));

            Assert.AreEqual(AwaitedTwice, e.Message);
        }

        [Test]
        public void ManualUniTask_GetResultBeforeCompletion_Throws()
        {
            var source = new ManualUniTask<int>();

            var e = Assert.Throws<InvalidOperationException>(() => source.GetResult(0));

            Assert.AreEqual("ManualUniTask: GetResult was called before completion.", e.Message);
            Assert.AreEqual(0, source.AwaitCount);
        }

        [Test]
        public void ManualUniTask_OnCompletedOfACompletedTask_RunsTheContinuationAtOnce()
        {
            var source = new ManualUniTask<int>();
            source.SetResult(1);
            object seen = null;

            source.OnCompleted(state => seen = state, "state", 0);

            Assert.AreEqual("state", seen);
        }

        [Test]
        public void ManualUniTask_OnCompletedOfAPendingTask_RunsTheContinuationOnCompletion_WithItsState()
        {
            var source = new ManualUniTask<int>();
            object seen = null;
            source.OnCompleted(state => seen = state, "state", 0);
            Assert.IsNull(seen);

            source.SetResult(1);

            Assert.AreEqual("state", seen);
        }

        [Test]
        public void ManualUniTask_ReportsItsStatus()
        {
            var pending = new ManualUniTask<int>();
            var succeeded = new ManualUniTask<int>();
            var faulted = new ManualUniTask<int>();
            var canceled = new ManualUniTask<int>();
            var canceledByException = new ManualUniTask<int>();
            succeeded.SetResult(1);
            faulted.SetException(new InvalidOperationException("boom"));
            canceled.SetCanceled(Token);
            canceledByException.SetException(new OperationCanceledException(Token));

            Assert.AreEqual(UniTaskStatus.Pending, pending.GetStatus(0));
            Assert.AreEqual(UniTaskStatus.Pending, pending.UnsafeGetStatus());
            Assert.AreEqual(UniTaskStatus.Succeeded, succeeded.GetStatus(0));
            Assert.AreEqual(UniTaskStatus.Succeeded, succeeded.UnsafeGetStatus());
            Assert.AreEqual(UniTaskStatus.Faulted, faulted.GetStatus(0));
            Assert.AreEqual(UniTaskStatus.Canceled, canceled.GetStatus(0));
            Assert.AreEqual(UniTaskStatus.Canceled, canceledByException.GetStatus(0));
            Assert.AreEqual(UniTaskStatus.Faulted, faulted.Task.Status);
            Assert.AreEqual(UniTaskStatus.Canceled, canceled.Task.Status);
        }

        [Test]
        public void ManualUniTask_AsASourceWithoutAResult_GivesTheSameOutcome()
        {
            var fault = new InvalidOperationException("boom");
            var succeeded = new ManualUniTask<int>();
            var faulted = new ManualUniTask<int>();
            succeeded.SetResult(1);
            faulted.SetException(fault);

            ((IUniTaskSource)succeeded).GetResult(0);
            var e = Assert.Throws<InvalidOperationException>(() => ((IUniTaskSource)faulted).GetResult(0));

            Assert.AreSame(fault, e);
            Assert.AreEqual(1, succeeded.AwaitCount);
        }

        [Test]
        public void ManualUniTaskWithoutAResult_AcceptsOneAwait_AndReportsItsStatus()
        {
            var source = new ManualUniTask();
            var canceled = new ManualUniTask();
            Assert.AreEqual(UniTaskStatus.Pending, source.GetStatus(0));
            Assert.AreEqual(UniTaskStatus.Pending, source.UnsafeGetStatus());
            object seen = null;
            source.OnCompleted(state => seen = state, "state", 0);

            source.SetResult();
            canceled.SetException(new OperationCanceledException(Token));

            Assert.AreEqual("state", seen);
            Assert.AreEqual(UniTaskStatus.Succeeded, source.GetStatus(0));
            Assert.AreEqual(UniTaskStatus.Succeeded, source.UnsafeGetStatus());
            Assert.AreEqual(UniTaskStatus.Canceled, canceled.UnsafeGetStatus());
            source.GetResult(0);
            Assert.AreEqual(1, source.AwaitCount);
            var e = Assert.Throws<InvalidOperationException>(() => source.GetResult(0));
            Assert.AreEqual(AwaitedTwice, e.Message);
            Assert.AreEqual(2, source.AwaitCount);
        }

        // ---- the drivers report a second await --------------------------------------------------------

        private static string[] Report(Action driver)
        {
            var e = Assert.Throws<AssertionException>(() => driver());
            return (string[])e.Data[Failures.DataKey];
        }

        private static async UniTask<int> Apply(int x, Func<int, UniTask<int>> f) => x > 0 ? await f(x) : x;

        private static async UniTask<int> Apply(UniTask<int> x, Func<int, int> f)
        {
            var value = await x;
            return value > 0 ? f(value) : value;
        }

        private static async UniTask<int> Apply(UniTask<int> x, Func<int, UniTask<int>> f)
        {
            var value = await x;
            return value > 0 ? await f(value) : value;
        }

        [Test]
        public void Driver_ReportsASourceThatIsAwaitedTwice()
        {
            Func<UniTask<int>, Func<int, int>, UniTask<int>> awaitsTwice = async (x, f) =>
            {
                await x;
                var value = await x;
                return value > 0 ? f(value) : value;
            };

            var report = Report(() => UniTaskEquivalence.Unary<int, int, int, int>("Toy.Apply", new[] { 3 }, v => v * 10,
                (x, f) => x > 0 ? f(x) : x, Apply, awaitsTwice, Apply));

            const string name = "task receiver, sync callback: receiver=3/CompletedValue callback=CompletedValue: ";
            CollectionAssert.Contains(report, name + "outcome Faulted(InvalidOperationException: " + AwaitedTwice + "), sync overload gives Value(30)");
            CollectionAssert.Contains(report, name + "awaited its source 2 times");
        }

        [Test]
        public void Driver_ReportsACallbackTaskThatIsAwaitedTwice()
        {
            Func<int, Func<int, UniTask<int>>, UniTask<int>> awaitsTwice = async (x, f) =>
            {
                var task = f(x);
                await task;
                return await task;
            };

            var report = Report(() => UniTaskEquivalence.Unary<int, int, int, int>("Toy.Apply", new[] { 3 }, v => v * 10,
                (x, f) => f(x), awaitsTwice, Apply, Apply));

            const string name = "value receiver, async callback: receiver=3 callback=PendingValue: ";
            CollectionAssert.Contains(report, name + "outcome Faulted(InvalidOperationException: " + AwaitedTwice + "), sync overload gives Value(30)");
            CollectionAssert.Contains(report, name + "awaited the callback's task 2 times");
        }

        [Test]
        public void Driver_ReportsAnInputThatIsAwaitedTwice()
        {
            Func<UniTask<int>, UniTask<int>, UniTask<int>> awaitsTwice = async (a, b) =>
            {
                await a;
                return await a + await b;
            };

            var report = Report(() => UniTaskEquivalence.Inputs<int, int, int>("Toy.Add", new[] { (1, 2) }, (a, b) => a + b, awaitsTwice));

            CollectionAssert.Contains(report, "inputs: values=(1, 2) modes=[CompletedValue, CompletedValue]: awaited input 1 2 times");
        }
    }
}
#endif
