using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.Finally (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class FinallyTests
    {
        private static readonly Maybe<int>[] Receivers =
        {
            Maybe<int>.From(42),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        [Test]
        public void Finally_WithValue_InvokesActionOnceWithReceiverAndReturnsReceiver()
        {
            var maybe = Maybe<int>.From(42);
            var trace = new Trace();

            var result = maybe.Finally(m => trace.Add("final", m));

            Expect.Equal(result, maybe);
            Assert.That(trace.ToString(), Is.EqualTo("[final(Some(42))]"));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).Finally(_ => { });
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void Finally_WithNone_InvokesActionOnceWithNoneAndReturnsNone()
        {
            var maybe = Maybe<int>.None;
            var trace = new Trace();

            var result = maybe.Finally(m => trace.Add("final", m));

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[final(None)]"));
        }

        [Test]
        public void Finally_NullAction_ThrowsNullReferenceForBothValueAndNone()
        {
            Action<Maybe<int>> nullAction = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(42).Finally(nullAction));
            Assert.Throws<NullReferenceException>(() => Maybe<int>.None.Finally(nullAction));
        }

        [Test]
        public void Finally_ActionThrows_PropagatesSameExceptionInstance()
        {
            var valueBoom = new InvalidOperationException("finally value boom");
            var valueTrace = new Trace();
            Action<Maybe<int>> valueAction = m =>
            {
                valueTrace.Add("final", m);
                throw valueBoom;
            };

            var thrownFromValue = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(42).Finally(valueAction));
            Assert.That(thrownFromValue, Is.SameAs(valueBoom));
            Assert.That(valueTrace.ToString(), Is.EqualTo("[final(Some(42))]"));

            var noneBoom = new InvalidOperationException("finally none boom");
            var noneTrace = new Trace();
            Action<Maybe<int>> noneAction = m =>
            {
                noneTrace.Add("final", m);
                throw noneBoom;
            };

            var thrownFromNone = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.Finally(noneAction));
            Assert.That(thrownFromNone, Is.SameAs(noneBoom));
            Assert.That(noneTrace.ToString(), Is.EqualTo("[final(None)]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void Finally_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.UnaryAction<Maybe<int>, Maybe<int>, Maybe<int>>(
                "Maybe.Finally",
                Receivers,
                (m, a) => m.Finally(a),
                (m, a) => m.Finally(a),
                (m, a) => m.Finally(a),
                (m, a) => m.Finally(a));
        }

        [Test]
        public void Finally_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = UniTaskProbe.Observe(() => Maybe<int>.From(100).Finally(_ => ManualUniTask.Completed()));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var noneAsync = UniTaskProbe.Observe(() => Maybe<int>.None.Finally(_ => ManualUniTask.Completed()));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(200)).Finally(_ => { }));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(200)));

            var taskSyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Finally(_ => { }));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(300)).Finally(_ => ManualUniTask.Completed()));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(300)));

            var taskAsyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Finally(_ => ManualUniTask.Completed()));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void Finally_UniTask_PendingInputs_ActionIsAwaitedAndInputsAwaitedOnce()
        {
            var payload = new object();
            var valueReceiver = new ManualUniTask<Maybe<object>>();
            var valueGate = new ManualUniTask();
            var valueTrace = new Trace();

            var valueProbe = UniTaskProbe.Observe(() => valueReceiver.Task.Finally(m =>
            {
                valueTrace.Add("final", m.HasValue && ReferenceEquals(m.Value, payload));
                return valueGate.Task;
            }));

            Assert.That(valueProbe.IsPending, Is.True, "completed before receiver");
            Assert.That(valueTrace.Count, Is.EqualTo(0), "action ran before receiver completed");

            valueReceiver.SetResult(Maybe<object>.From(payload));
            Assert.That(valueProbe.IsPending, Is.True, "completed before final action task completed");
            Assert.That(valueTrace.ToString(), Is.EqualTo("[final(True)]"));

            valueGate.SetResult();
            Assert.That(valueProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(valueProbe.Outcome.Value.HasValue, Is.True);
            Assert.That(valueProbe.Outcome.Value.Value, Is.SameAs(payload));
            Assert.That(valueTrace.Count, Is.EqualTo(1));
            Assert.That(valueReceiver.AwaitCount, Is.EqualTo(1));
            Assert.That(valueGate.AwaitCount, Is.EqualTo(1));

            var noneReceiver = new ManualUniTask<Maybe<int>>();
            var noneGate = new ManualUniTask();
            var noneTrace = new Trace();

            var noneProbe = UniTaskProbe.Observe(() => noneReceiver.Task.Finally(m =>
            {
                noneTrace.Add("final", m);
                return noneGate.Task;
            }));

            Assert.That(noneProbe.IsPending, Is.True);
            noneReceiver.SetResult(Maybe<int>.None);
            Assert.That(noneProbe.IsPending, Is.True, "completed before final action on None completed");
            Assert.That(noneTrace.ToString(), Is.EqualTo("[final(None)]"));

            noneGate.SetResult();
            Expect.Equal(noneProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Assert.That(noneReceiver.AwaitCount, Is.EqualTo(1));
            Assert.That(noneGate.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Finally_UniTask_NullAction_FaultsForBothValueAndNone()
        {
            Action<Maybe<int>> nullSync = null;
            Func<Maybe<int>, UniTask> nullAsync = null;

            foreach (var receiver in new[] { Maybe<int>.From(42), Maybe<int>.None })
            {
                var valueAsyncFault = UniTaskProbe.Observe(() => receiver.Finally(nullAsync));
                Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
                Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

                var taskSyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(receiver).Finally(nullSync));
                Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
                Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

                var taskAsyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(receiver).Finally(nullAsync));
                Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
                Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            }
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Finally_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.UnaryAction<Maybe<int>, Maybe<int>, Maybe<int>>(
                "Maybe.Finally",
                Receivers,
                (m, a) => m.Finally(a),
                (m, a) => m.Finally(a),
                (m, a) => m.Finally(a),
                (m, a) => m.Finally(a));
        }

        [Test]
        public void Finally_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = AwaitableProbe.Observe(() => Maybe<int>.From(100).Finally(_ => ManualAwaitable.Completed()));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var noneAsync = AwaitableProbe.Observe(() => Maybe<int>.None.Finally(_ => ManualAwaitable.Completed()));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(200)).Finally(_ => { }));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(200)));

            var taskSyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Finally(_ => { }));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(300)).Finally(_ => ManualAwaitable.Completed()));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(300)));

            var taskAsyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Finally(_ => ManualAwaitable.Completed()));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void Finally_Awaitable_PendingInputs_ActionIsAwaitedAndInputsAwaitedOnce()
        {
            var payload = new object();
            var valueReceiver = new ManualAwaitable<Maybe<object>>();
            var valueGate = new ManualAwaitable();
            var valueTrace = new Trace();

            var valueProbe = AwaitableProbe.Observe(() => valueReceiver.Task.Finally(m =>
            {
                valueTrace.Add("final", m.HasValue && ReferenceEquals(m.Value, payload));
                return valueGate.Task;
            }));

            Assert.That(valueProbe.IsPending, Is.True, "completed before receiver");
            Assert.That(valueTrace.Count, Is.EqualTo(0), "action ran before receiver completed");

            valueReceiver.SetResult(Maybe<object>.From(payload));
            Assert.That(valueProbe.IsPending, Is.True, "completed before final action task completed");
            Assert.That(valueTrace.ToString(), Is.EqualTo("[final(True)]"));

            valueGate.SetResult();
            Assert.That(valueProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(valueProbe.Outcome.Value.HasValue, Is.True);
            Assert.That(valueProbe.Outcome.Value.Value, Is.SameAs(payload));
            Assert.That(valueTrace.Count, Is.EqualTo(1));

            var noneReceiver = new ManualAwaitable<Maybe<int>>();
            var noneGate = new ManualAwaitable();
            var noneTrace = new Trace();

            var noneProbe = AwaitableProbe.Observe(() => noneReceiver.Task.Finally(m =>
            {
                noneTrace.Add("final", m);
                return noneGate.Task;
            }));

            Assert.That(noneProbe.IsPending, Is.True);
            noneReceiver.SetResult(Maybe<int>.None);
            Assert.That(noneProbe.IsPending, Is.True, "completed before final action on None completed");
            Assert.That(noneTrace.ToString(), Is.EqualTo("[final(None)]"));

            noneGate.SetResult();
            Expect.Equal(noneProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void Finally_Awaitable_NullAction_FaultsForBothValueAndNone()
        {
            Action<Maybe<int>> nullSync = null;
            Func<Maybe<int>, Awaitable> nullAsync = null;

            foreach (var receiver in new[] { Maybe<int>.From(42), Maybe<int>.None })
            {
                var valueAsyncFault = AwaitableProbe.Observe(() => receiver.Finally(nullAsync));
                Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
                Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

                var taskSyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(receiver).Finally(nullSync));
                Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
                Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

                var taskAsyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(receiver).Finally(nullAsync));
                Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
                Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            }
        }
#endif
    }
}
