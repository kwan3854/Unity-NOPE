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
    /// Maybe.Tap (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class TapTests
    {
        private static readonly Maybe<int>[] Receivers =
        {
            Maybe<int>.From(42),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        [Test]
        public void Tap_WithValue_InvokesActionOnceWithValueAndReturnsReceiver()
        {
            var maybe = Maybe<int>.From(42);
            var trace = new Trace();

            var result = maybe.Tap(x => trace.Add("action", x));

            Expect.Equal(result, maybe);
            Assert.That(trace.ToString(), Is.EqualTo("[action(42)]"));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).Tap(_ => { });
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void Tap_WithNone_DoesNotInvokeActionAndReturnsNone()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Tap(x => trace.Add("action", x));

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Tap_NullAction_ThrowsNullReferenceOnlyWhenValuePresent()
        {
            Action<int> nullAction = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(42).Tap(nullAction));
            Expect.Equal(Maybe<int>.None.Tap(nullAction), Maybe<int>.None);
        }

        [Test]
        public void Tap_ActionThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("tap boom");
            var trace = new Trace();
            Action<int> action = x =>
            {
                trace.Add("action", x);
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(42).Tap(action));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[action(42)]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void Tap_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.UnaryAction<Maybe<int>, int, Maybe<int>>(
                "Maybe.Tap",
                Receivers,
                (m, a) => m.Tap(a),
                (m, a) => m.Tap(a),
                (m, a) => m.Tap(a),
                (m, a) => m.Tap(a));
        }

        [Test]
        public void Tap_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = UniTaskProbe.Observe(() => Maybe<int>.From(100).Tap(_ => ManualUniTask.Completed()));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var noneAsync = UniTaskProbe.Observe(() => Maybe<int>.None.Tap(_ => ManualUniTask.Completed()));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(200)).Tap(_ => { }));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(200)));

            var taskSyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Tap(_ => { }));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(300)).Tap(_ => ManualUniTask.Completed()));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(300)));

            var taskAsyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Tap(_ => ManualUniTask.Completed()));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void Tap_UniTask_PendingInputs_ActionIsAwaitedAndInputsAwaitedOnce()
        {
            var payload = new object();
            var receiver = new ManualUniTask<Maybe<object>>();
            var actionGate = new ManualUniTask();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => receiver.Task.Tap(x =>
            {
                trace.Add("action", ReferenceEquals(x, payload));
                return actionGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "action ran before receiver completed");

            receiver.SetResult(Maybe<object>.From(payload));
            Assert.That(probe.IsPending, Is.True, "completed before action task completed");
            Assert.That(trace.ToString(), Is.EqualTo("[action(True)]"));

            actionGate.SetResult();
            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(probe.Outcome.Value.HasValue, Is.True);
            Assert.That(probe.Outcome.Value.Value, Is.SameAs(payload));
            Assert.That(trace.Count, Is.EqualTo(1));
            Assert.That(receiver.AwaitCount, Is.EqualTo(1));
            Assert.That(actionGate.AwaitCount, Is.EqualTo(1));

            var syncActionGate = new ManualUniTask();
            var syncTrace = new Trace();
            var syncProbe = UniTaskProbe.Observe(() => Maybe<int>.From(7).Tap(x =>
            {
                syncTrace.Add("action", x);
                return syncActionGate.Task;
            }));
            Assert.That(syncProbe.IsPending, Is.True, "completed before action task completed");
            syncActionGate.SetResult();
            Expect.Equal(syncProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(7)));
            Assert.That(syncTrace.ToString(), Is.EqualTo("[action(7)]"));
            Assert.That(syncActionGate.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Tap_UniTask_NullAction_FaultsOnlyWhenValuePresent()
        {
            Action<int> nullSync = null;
            Func<int, UniTask> nullAsync = null;

            var valueAsyncFault = UniTaskProbe.Observe(() => Maybe<int>.From(42).Tap(nullAsync));
            Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Tap(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).Tap(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Tap(nullSync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).Tap(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Tap(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Tap_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.UnaryAction<Maybe<int>, int, Maybe<int>>(
                "Maybe.Tap",
                Receivers,
                (m, a) => m.Tap(a),
                (m, a) => m.Tap(a),
                (m, a) => m.Tap(a),
                (m, a) => m.Tap(a));
        }

        [Test]
        public void Tap_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = AwaitableProbe.Observe(() => Maybe<int>.From(100).Tap(_ => ManualAwaitable.Completed()));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var noneAsync = AwaitableProbe.Observe(() => Maybe<int>.None.Tap(_ => ManualAwaitable.Completed()));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(200)).Tap(_ => { }));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(200)));

            var taskSyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Tap(_ => { }));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(300)).Tap(_ => ManualAwaitable.Completed()));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(300)));

            var taskAsyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Tap(_ => ManualAwaitable.Completed()));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void Tap_Awaitable_PendingInputs_ActionIsAwaitedAndInputsAwaitedOnce()
        {
            var payload = new object();
            var receiver = new ManualAwaitable<Maybe<object>>();
            var actionGate = new ManualAwaitable();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => receiver.Task.Tap(x =>
            {
                trace.Add("action", ReferenceEquals(x, payload));
                return actionGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "action ran before receiver completed");

            receiver.SetResult(Maybe<object>.From(payload));
            Assert.That(probe.IsPending, Is.True, "completed before action task completed");
            Assert.That(trace.ToString(), Is.EqualTo("[action(True)]"));

            actionGate.SetResult();
            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(probe.Outcome.Value.HasValue, Is.True);
            Assert.That(probe.Outcome.Value.Value, Is.SameAs(payload));
            Assert.That(trace.Count, Is.EqualTo(1));

            var syncActionGate = new ManualAwaitable();
            var syncTrace = new Trace();
            var syncProbe = AwaitableProbe.Observe(() => Maybe<int>.From(7).Tap(x =>
            {
                syncTrace.Add("action", x);
                return syncActionGate.Task;
            }));
            Assert.That(syncProbe.IsPending, Is.True, "completed before action task completed");
            syncActionGate.SetResult();
            Expect.Equal(syncProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(7)));
            Assert.That(syncTrace.ToString(), Is.EqualTo("[action(7)]"));
        }

        [Test]
        public void Tap_Awaitable_NullAction_FaultsOnlyWhenValuePresent()
        {
            Action<int> nullSync = null;
            Func<int, Awaitable> nullAsync = null;

            var valueAsyncFault = AwaitableProbe.Observe(() => Maybe<int>.From(42).Tap(nullAsync));
            Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Tap(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).Tap(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Tap(nullSync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).Tap(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Tap(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }
#endif
    }
}
