using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    public sealed class OutcomeTests
    {
        private static readonly CancellationToken Token = CancelTokens.Create("my token");
        private static readonly CancellationToken OtherToken = CancelTokens.Create("other token");

        [Test]
        public void Factories_SetTheFields()
        {
            var fault = new InvalidOperationException("boom");
            var cancellation = new OperationCanceledException(Token);

            Assert.AreEqual(OutcomeKind.Pending, Outcome<int>.Pending.Kind);
            Assert.AreEqual(OutcomeKind.Pending, default(Outcome<int>).Kind);

            Assert.AreEqual(OutcomeKind.Value, Outcome<int>.OfValue(5).Kind);
            Assert.AreEqual(5, Outcome<int>.OfValue(5).Value);
            Assert.IsNull(Outcome<int>.OfValue(5).Exception);

            Assert.AreEqual(OutcomeKind.Threw, Outcome<int>.Threw(fault).Kind);
            Assert.AreSame(fault, Outcome<int>.Threw(fault).Exception);
            Assert.AreEqual(OutcomeKind.Faulted, Outcome<int>.Faulted(fault).Kind);
            Assert.AreSame(fault, Outcome<int>.Faulted(fault).Exception);

            Assert.AreEqual(OutcomeKind.Canceled, Outcome<int>.Canceled(cancellation).Kind);
            Assert.AreSame(cancellation, Outcome<int>.Canceled(cancellation).Exception);
            Assert.AreEqual(Token, Outcome<int>.Canceled(cancellation).Token);
            Assert.AreEqual(OutcomeKind.Canceled, Outcome<int>.Canceled(Token).Kind);
            Assert.AreEqual(Token, Outcome<int>.Canceled(Token).Token);
            Assert.IsNull(Outcome<int>.Canceled(Token).Exception);
        }

        [Test]
        public void Capture_RecordsTheValueOrTheThrownException()
        {
            var fault = new InvalidOperationException("boom");
            Func<int> throws = () => throw fault;

            Expect.Equal(Outcome<int>.Capture(() => 5), Outcome<int>.OfValue(5));
            Expect.Equal(Outcome<int>.Capture(throws), Outcome<int>.Threw(fault));
        }

        [Test]
        public void AsAsync_TurnsAThrowIntoWhatAnAsyncMethodGives()
        {
            var fault = new InvalidOperationException("boom");
            var cancellation = new OperationCanceledException(Token);

            var faulted = Outcome<int>.Threw(fault).AsAsync();
            var canceled = Outcome<int>.Threw(cancellation).AsAsync();

            Assert.AreEqual(OutcomeKind.Faulted, faulted.Kind);
            Assert.AreSame(fault, faulted.Exception);
            Assert.AreEqual(OutcomeKind.Canceled, canceled.Kind);
            Assert.AreSame(cancellation, canceled.Exception);
            Assert.AreEqual(Token, canceled.Token);
        }

        [Test]
        public void AsAsync_LeavesEverythingElseAlone()
        {
            var fault = new InvalidOperationException("boom");

            Assert.AreEqual(OutcomeKind.Value, Outcome<int>.OfValue(5).AsAsync().Kind);
            Assert.AreEqual(5, Outcome<int>.OfValue(5).AsAsync().Value);
            Assert.AreEqual(OutcomeKind.Faulted, Outcome<int>.Faulted(fault).AsAsync().Kind);
            Assert.AreEqual(OutcomeKind.Canceled, Outcome<int>.Canceled(Token).AsAsync().Kind);
            Assert.AreEqual(OutcomeKind.Pending, Outcome<int>.Pending.AsAsync().Kind);
        }

        [Test]
        public void Values_AreComparedByEquality_AndSequencesByElement()
        {
            Assert.IsTrue(Outcome<int>.OfValue(5).Equals(Outcome<int>.OfValue(5)));
            Assert.IsFalse(Outcome<int>.OfValue(5).Equals(Outcome<int>.OfValue(6)));
            Assert.IsTrue(Outcome<int[]>.OfValue(new[] { 1, 2 }).Equals(Outcome<int[]>.OfValue(new[] { 1, 2 })));
            Assert.IsFalse(Outcome<int[]>.OfValue(new[] { 1, 2 }).Equals(Outcome<int[]>.OfValue(new[] { 1, 3 })));
            Assert.IsTrue(Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("e"))
                .Equals(Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("e"))));
        }

        [Test]
        public void Values_AreComparedWithTheGivenComparer()
        {
            var ignoreCase = StringComparer.OrdinalIgnoreCase;

            Assert.IsFalse(Outcome<string>.OfValue("a").Equals(Outcome<string>.OfValue("A")));
            Assert.IsTrue(Outcome<string>.OfValue("a").Equals(Outcome<string>.OfValue("A"), ignoreCase));
            Assert.IsFalse(Outcome<string>.OfValue("a").Equals(Outcome<string>.OfValue("b"), ignoreCase));
        }

        [Test]
        public void Exceptions_AreComparedByInstance()
        {
            var fault = new InvalidOperationException("boom");
            var sameText = new InvalidOperationException("boom");

            Assert.IsTrue(Outcome<int>.Faulted(fault).Equals(Outcome<int>.Faulted(fault)));
            Assert.IsFalse(Outcome<int>.Faulted(fault).Equals(Outcome<int>.Faulted(sameText)));
            Assert.IsTrue(Outcome<int>.Threw(fault).Equals(Outcome<int>.Threw(fault)));
            Assert.IsFalse(Outcome<int>.Threw(fault).Equals(Outcome<int>.Threw(sameText)));
        }

        [Test]
        public void Cancellations_AreComparedByToken_NotByInstance()
        {
            var one = new OperationCanceledException(Token);
            var another = new OperationCanceledException(Token);

            Assert.IsTrue(Outcome<int>.Canceled(one).Equals(Outcome<int>.Canceled(another)));
            Assert.IsTrue(Outcome<int>.Canceled(one).Equals(Outcome<int>.Canceled(Token)));
            Assert.IsFalse(Outcome<int>.Canceled(one).Equals(Outcome<int>.Canceled(OtherToken)));
            Assert.IsFalse(Outcome<int>.Canceled(one).Equals(Outcome<int>.Canceled(new OperationCanceledException())));
            Assert.IsTrue(Outcome<int>.Canceled(new OperationCanceledException()).Equals(Outcome<int>.Canceled(CancellationToken.None)));
        }

        [Test]
        public void DifferentKinds_AreNeverEqual()
        {
            var fault = new InvalidOperationException("boom");
            var cancellation = new OperationCanceledException(Token);
            var outcomes = new[]
            {
                Outcome<int>.Pending, Outcome<int>.OfValue(0), Outcome<int>.Threw(fault), Outcome<int>.Faulted(fault),
                Outcome<int>.Threw(cancellation), Outcome<int>.Canceled(cancellation),
            };

            for (var i = 0; i < outcomes.Length; i++)
            {
                for (var j = 0; j < outcomes.Length; j++)
                {
                    // Threw(fault) and Threw(cancellation) are the same kind with different exceptions.
                    Assert.AreEqual(i == j, outcomes[i].Equals(outcomes[j]), outcomes[i] + " and " + outcomes[j]);
                }
            }
        }

        [Test]
        public void Equals_AndGetHashCode_AgreeWithTheTypedEquals()
        {
            object same = Outcome<int>.OfValue(5);

            Assert.IsTrue(Outcome<int>.OfValue(5).Equals(same));
            Assert.IsFalse(Outcome<int>.OfValue(6).Equals(same));
            Assert.IsFalse(Outcome<int>.OfValue(5).Equals("5"));
            Assert.IsFalse(Outcome<int>.OfValue(5).Equals((object)null));
            Assert.IsTrue(Outcome<int>.Pending.Equals(Outcome<int>.Pending));
            Assert.AreEqual(Outcome<int>.OfValue(5).GetHashCode(), Outcome<int>.OfValue(5).GetHashCode());
            Assert.AreNotEqual(Outcome<int>.OfValue(5).GetHashCode(), Outcome<int>.Pending.GetHashCode());
        }

        [Test]
        public void ToString_ShowsTheContents()
        {
            var fault = new InvalidOperationException("boom");

            Assert.AreEqual("Pending", Outcome<int>.Pending.ToString());
            Assert.AreEqual("Value(5)", Outcome<int>.OfValue(5).ToString());
            Assert.AreEqual("Value(Success(3))", Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(3)).ToString());
            Assert.AreEqual("Threw(InvalidOperationException: boom)", Outcome<int>.Threw(fault).ToString());
            Assert.AreEqual("Faulted(InvalidOperationException: boom)", Outcome<int>.Faulted(fault).ToString());
            Assert.AreEqual("Canceled(my token)", Outcome<int>.Canceled(new OperationCanceledException(Token)).ToString());
            Assert.AreEqual("Canceled(no token)", Outcome<int>.Canceled(CancellationToken.None).ToString());
        }

        [Test]
        public void Probe_RecordsEveryCompletion()
        {
            var probe = new Probe<int>();

            Assert.IsTrue(probe.IsPending);
            Assert.IsFalse(probe.IsCompleted);
            Assert.AreEqual(0, probe.CompletionCount);
            Assert.IsFalse(probe.CompletedSynchronously);

            probe.Complete(Outcome<int>.OfValue(1), true);

            Assert.IsFalse(probe.IsPending);
            Assert.IsTrue(probe.IsCompleted);
            Assert.AreEqual(1, probe.CompletionCount);
            Assert.IsTrue(probe.CompletedSynchronously);
            Expect.Equal(probe.Outcome, Outcome<int>.OfValue(1));

            probe.Complete(Outcome<int>.OfValue(2), false);

            Assert.AreEqual(2, probe.CompletionCount);
            Assert.IsFalse(probe.CompletedSynchronously);
            Expect.Equal(probe.Outcome, Outcome<int>.OfValue(2));
        }

        [Test]
        public void SameValues_ComparesSequencesElementByElement()
        {
            Assert.IsTrue(Same.Values(1, 1));
            Assert.IsFalse(Same.Values(1, 2));
            Assert.IsTrue(Same.Values("ab", "ab"));
            Assert.IsFalse(Same.Values("ab", "ba"));
            Assert.IsTrue(Same.Values<object>(null, null));
            Assert.IsFalse(Same.Values(null, new[] { 1 }));
            Assert.IsFalse(Same.Values(new[] { 1 }, null));

            Assert.IsTrue(Same.Values(new[] { 1, 2 }, new[] { 1, 2 }));
            Assert.IsFalse(Same.Values(new[] { 1, 2 }, new[] { 2, 1 }));
            Assert.IsFalse(Same.Values(new[] { 1, 2 }, new[] { 1 }));
            Assert.IsFalse(Same.Values(new[] { 1 }, new[] { 1, 2 }));
            Assert.IsTrue(Same.Values(new int[0], new int[0]));
            Assert.IsTrue(Same.Values<IEnumerable<int>>(new[] { 1, 2 }, new List<int> { 1, 2 }));
            Assert.IsTrue(Same.Values(new[] { new[] { 1 }, new[] { 2, 3 } }, new[] { new[] { 1 }, new[] { 2, 3 } }));
            Assert.IsFalse(Same.Values(new[] { new[] { 1 }, new[] { 2, 3 } }, new[] { new[] { 1 }, new[] { 2, 4 } }));
        }

        [Test]
        public void SameValues_DoesNotTakeAStringForASequenceOfCharacters()
        {
            Assert.IsFalse(Same.Values<object>("ab", new[] { 'a', 'b' }));
            Assert.IsFalse(Same.Values<object>(new[] { 'a', 'b' }, "ab"));
            Assert.IsFalse(Same.Values<object>(5, new[] { 5 }));
            Assert.IsFalse(Same.Values<object>(new[] { 5 }, 5));
        }

        private static void Seed181_RemovedInNextCommit()
        {
#if NET8_0_OR_GREATER
            using (var timer = TimeProvider.System.CreateTimer(_ => { }, null, TimeSpan.Zero, Timeout.InfiniteTimeSpan))
            {
                ITimer iface = timer;
                _ = iface.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
            }

            using (var periodic = new PeriodicTimer(TimeSpan.FromMilliseconds(1)))
            {
                _ = periodic;
            }

            _ = Task.CompletedTask.WaitAsync(TimeSpan.FromMilliseconds(1));
#endif
            _ = Task.Yield();
            _ = default(YieldAwaitable).GetAwaiter();
            _ = Task.CompletedTask.ContinueWith(_ => { }, TaskContinuationOptions.ExecuteSynchronously);
            using (var cts = new CancellationTokenSource(10))
            {
                cts.CancelAfter(10);
            }

            new[] { 1 }.AsParallel().ForAll(_ => { });
            using (var worker = new BackgroundWorker())
            {
                _ = worker;
            }

            new SynchronizationContext().Post(_ => { }, null);
            _ = TaskCreationOptions.RunContinuationsAsynchronously;
            _ = TaskContinuationOptions.RunContinuationsAsynchronously;
            _ = typeof(Thread);
            _ = typeof(Timer);
#if UNITY_5_3_OR_NEWER
            _ = Task
#if !UNITY_5_3_OR_NEWER
                .FromResult(1)
#else
                .Run(() => 1)
#endif
                ;
#endif
        }

        private sealed class Seed181Derived : TaskScheduler
        {
            protected override IEnumerable<Task> GetScheduledTasks() => Array.Empty<Task>();
            protected override void QueueTask(Task task) { }
            protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) => false;
        }
    }
}
