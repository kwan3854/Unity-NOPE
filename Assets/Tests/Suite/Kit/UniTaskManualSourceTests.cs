#if NOPE_UNITASK
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    /// <summary>
    /// What both flavors of the manual sources and probes promise: a task that completes exactly when
    /// the test says so, with exactly what the test gave it, and a probe that records it.
    /// </summary>
    public sealed class ManualUniTaskTests
    {
        private static readonly CancellationToken Token = CancelTokens.Create("a token");

        private static async UniTask<int> PlusOne(UniTask<int> task) => await task + 1;

        private static async UniTask<int> Then(UniTask task, int result)
        {
            await task;
            return result;
        }

        [Test]
        public void APendingTask_CompletesInsideSetResult()
        {
            var source = new ManualUniTask<int>();
            var probe = UniTaskProbe.Observe(() => PlusOne(source.Task));

            Assert.IsFalse(source.IsCompleted);
            Assert.IsTrue(probe.IsPending);
            Assert.IsFalse(probe.IsCompleted);
            Assert.AreEqual(0, probe.CompletionCount);

            source.SetResult(4);

            Assert.IsTrue(source.IsCompleted);
            Expect.Equal(probe.Outcome, Outcome<int>.OfValue(5));
            Assert.AreEqual(1, probe.CompletionCount);
            Assert.IsFalse(probe.CompletedSynchronously);
        }

        [Test]
        public void ATaskThatIsCompletedWhenHandedOut_IsObservedSynchronously()
        {
            var fault = new InvalidOperationException("boom");

            var value = UniTaskProbe.Observe(() => ManualUniTask<int>.Completed(5));
            var faulted = UniTaskProbe.Observe(() => ManualUniTask<int>.Faulted(fault));
            var canceled = UniTaskProbe.Observe(() => ManualUniTask<int>.Canceled(Token));

            Expect.Equal(value.Outcome, Outcome<int>.OfValue(5));
            Expect.Equal(faulted.Outcome, Outcome<int>.Faulted(fault));
            Expect.Equal(canceled.Outcome, Outcome<int>.Canceled(Token));
            Assert.IsTrue(value.CompletedSynchronously);
            Assert.IsTrue(faulted.CompletedSynchronously);
            Assert.IsTrue(canceled.CompletedSynchronously);
            Assert.AreEqual(1, value.CompletionCount);
        }

        [Test]
        public void SetException_ComesOutAsTheSameInstance()
        {
            var fault = new InvalidOperationException("boom");
            var source = new ManualUniTask<int>();
            var probe = UniTaskProbe.Observe(() => source.Task);

            source.SetException(fault);

            Assert.IsTrue(source.IsCompleted);
            Assert.AreEqual(OutcomeKind.Faulted, probe.Outcome.Kind);
            Assert.AreSame(fault, probe.Outcome.Exception);
        }

        [Test]
        public void SetException_WithAnOperationCanceledException_CancelsAndKeepsTheInstance()
        {
            var cancellation = new OperationCanceledException(Token);
            var source = new ManualUniTask<int>();
            var probe = UniTaskProbe.Observe(() => source.Task);

            source.SetException(cancellation);

            Assert.AreEqual(OutcomeKind.Canceled, probe.Outcome.Kind);
            Assert.AreSame(cancellation, probe.Outcome.Exception);
            Assert.AreEqual(Token, probe.Outcome.Token);
        }

        [Test]
        public void SetCanceled_WithAToken_ComesOutWithThatToken()
        {
            var source = new ManualUniTask<int>();
            var probe = UniTaskProbe.Observe(() => source.Task);

            source.SetCanceled(Token);

            Assert.IsTrue(source.IsCompleted);
            Assert.AreEqual(OutcomeKind.Canceled, probe.Outcome.Kind);
            Assert.AreEqual(Token, probe.Outcome.Token);
        }

        [Test]
        public void SetCanceled_WithoutAToken_ComesOutWithoutOne()
        {
            var plain = new ManualUniTask<int>();
            var none = new ManualUniTask<int>();
            var plainProbe = UniTaskProbe.Observe(() => plain.Task);
            var noneProbe = UniTaskProbe.Observe(() => none.Task);

            plain.SetCanceled();
            none.SetCanceled(CancellationToken.None);

            Expect.Equal(plainProbe.Outcome, Outcome<int>.Canceled(CancellationToken.None));
            Expect.Equal(noneProbe.Outcome, Outcome<int>.Canceled(CancellationToken.None));
        }

        [Test]
        public void CompletingTwice_Throws()
        {
            Action<Action<ManualUniTask<int>>> twice = complete =>
            {
                var source = new ManualUniTask<int>();
                source.SetResult(1);
                var e = Assert.Throws<InvalidOperationException>(() => complete(source));
                Assert.AreEqual("ManualUniTask was already completed.", e.Message);
                Expect.Equal(UniTaskProbe.Observe(() => source.Task).Outcome, Outcome<int>.OfValue(1), "the refused completion changed nothing");
            };

            twice(source => source.SetResult(2));
            twice(source => source.SetException(new InvalidOperationException("boom")));
            twice(source => source.SetCanceled());
            twice(source => source.SetCanceled(Token));
        }

        [Test]
        public void TheSourceWithoutAResult_BehavesTheSame()
        {
            var fault = new InvalidOperationException("boom");
            var pending = new ManualUniTask();
            var faulted = new ManualUniTask();
            var canceled = new ManualUniTask();
            var canceledWithoutToken = new ManualUniTask();
            var pendingProbe = UniTaskProbe.Observe(() => Then(pending.Task, 1));
            var faultedProbe = UniTaskProbe.Observe(() => Then(faulted.Task, 1));
            var canceledProbe = UniTaskProbe.Observe(() => Then(canceled.Task, 1));
            var canceledWithoutTokenProbe = UniTaskProbe.Observe(() => Then(canceledWithoutToken.Task, 1));
            var completedProbe = UniTaskProbe.Observe(() => Then(ManualUniTask.Completed(), 2));

            Assert.IsFalse(pending.IsCompleted);
            Assert.IsTrue(pendingProbe.IsPending);
            pending.SetResult();
            faulted.SetException(fault);
            canceled.SetCanceled(Token);
            canceledWithoutToken.SetCanceled();

            Assert.IsTrue(pending.IsCompleted);
            Assert.IsTrue(faulted.IsCompleted);
            Assert.IsTrue(canceled.IsCompleted);
            Expect.Equal(pendingProbe.Outcome, Outcome<int>.OfValue(1));
            Expect.Equal(faultedProbe.Outcome, Outcome<int>.Faulted(fault));
            Expect.Equal(canceledProbe.Outcome, Outcome<int>.Canceled(Token));
            Expect.Equal(canceledWithoutTokenProbe.Outcome, Outcome<int>.Canceled(CancellationToken.None));
            Expect.Equal(completedProbe.Outcome, Outcome<int>.OfValue(2));
            Assert.IsTrue(completedProbe.CompletedSynchronously);

            var e = Assert.Throws<InvalidOperationException>(() => pending.SetResult());
            Assert.AreEqual("ManualUniTask was already completed.", e.Message);
            Assert.Throws<InvalidOperationException>(() => faulted.SetException(fault));
            Assert.Throws<InvalidOperationException>(() => canceled.SetCanceled());
        }

        [Test]
        public void Probe_ACallThatThrows_IsRecordedAsThrew()
        {
            var fault = new InvalidOperationException("boom");
            Func<UniTask<int>> call = () => throw fault;

            var probe = UniTaskProbe.Observe(call);

            Expect.Equal(probe.Outcome, Outcome<int>.Threw(fault));
            Assert.IsTrue(probe.CompletedSynchronously);
            Assert.AreEqual(1, probe.CompletionCount);
        }

        [Test]
        public void Probe_APendingTaskThatFaultsOrIsCanceled_IsRecordedWhenItCompletes()
        {
            var fault = new InvalidOperationException("boom");
            var faulted = new ManualUniTask<int>();
            var canceled = new ManualUniTask<int>();
            var faultedProbe = UniTaskProbe.Observe(() => PlusOne(faulted.Task));
            var canceledProbe = UniTaskProbe.Observe(() => PlusOne(canceled.Task));

            Assert.IsTrue(faultedProbe.IsPending);
            Assert.IsTrue(canceledProbe.IsPending);
            faulted.SetException(fault);
            canceled.SetCanceled(Token);

            Expect.Equal(faultedProbe.Outcome, Outcome<int>.Faulted(fault));
            Expect.Equal(canceledProbe.Outcome, Outcome<int>.Canceled(Token));
            Assert.IsFalse(faultedProbe.CompletedSynchronously);
            Assert.IsFalse(canceledProbe.CompletedSynchronously);
        }
    }
}
#endif
