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
    /// Maybe.Execute and Maybe.ExecuteNoValue (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class ExecuteTests
    {
        private static readonly Maybe<int>[] Receivers =
        {
            Maybe<int>.From(42),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        [Test]
        public void Execute_WithValue_InvokesActionOnceWithValueAndReturnsReceiver()
        {
            var maybe = Maybe<int>.From(42);
            var trace = new Trace();

            var result = maybe.Execute(x => trace.Add("action", x));

            Expect.Equal(result, maybe);
            Assert.That(trace.ToString(), Is.EqualTo("[action(42)]"));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).Execute(_ => { });
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void Execute_WithNone_DoesNotInvokeActionAndReturnsNone()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Execute(x => trace.Add("action", x));

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Execute_NullAction_ThrowsNullReferenceOnlyWhenValuePresent()
        {
            Action<int> nullAction = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(42).Execute(nullAction));
            Expect.Equal(Maybe<int>.None.Execute(nullAction), Maybe<int>.None);
        }

        [Test]
        public void Execute_ActionThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("execute boom");
            var trace = new Trace();
            Action<int> action = x =>
            {
                trace.Add("action", x);
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(42).Execute(action));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[action(42)]"));
        }

        [Test]
        public void ExecuteNoValue_WithNone_InvokesActionOnceAndReturnsNone()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.ExecuteNoValue(() => trace.Add("action"));

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[action()]"));
        }

        [Test]
        public void ExecuteNoValue_WithValue_DoesNotInvokeActionAndReturnsReceiver()
        {
            var maybe = Maybe<int>.From(42);
            var trace = new Trace();

            var result = maybe.ExecuteNoValue(() => trace.Add("action"));

            Expect.Equal(result, maybe);
            Assert.That(trace.Count, Is.EqualTo(0));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).ExecuteNoValue(() => { });
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void ExecuteNoValue_NullAction_ThrowsNullReferenceOnlyWhenNone()
        {
            Action nullAction = null;

            Expect.Equal(Maybe<int>.From(42).ExecuteNoValue(nullAction), Maybe<int>.From(42));
            Assert.Throws<NullReferenceException>(() => Maybe<int>.None.ExecuteNoValue(nullAction));
        }

        [Test]
        public void ExecuteNoValue_ActionThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("executeNoValue boom");
            var trace = new Trace();
            Action action = () =>
            {
                trace.Add("action");
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.ExecuteNoValue(action));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[action()]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void Execute_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.UnaryAction<Maybe<int>, int, Maybe<int>>(
                "Maybe.Execute",
                Receivers,
                (m, a) => m.Execute(a),
                (m, a) => m.Execute(a),
                (m, a) => m.Execute(a),
                (m, a) => m.Execute(a));
        }

        [Test]
        public void ExecuteNoValue_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.NullaryAction<Maybe<int>, Maybe<int>>(
                "Maybe.ExecuteNoValue",
                Receivers,
                (m, a) => m.ExecuteNoValue(a),
                (m, a) => m.ExecuteNoValue(a),
                (m, a) => m.ExecuteNoValue(a),
                (m, a) => m.ExecuteNoValue(a));
        }

        [Test]
        public void Execute_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = UniTaskProbe.Observe(() => Maybe<int>.From(100).Execute(_ => ManualUniTask.Completed()));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var noneAsync = UniTaskProbe.Observe(() => Maybe<int>.None.Execute(_ => ManualUniTask.Completed()));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(200)).Execute(_ => { }));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(200)));

            var taskSyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Execute(_ => { }));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(300)).Execute(_ => ManualUniTask.Completed()));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(300)));

            var taskAsyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Execute(_ => ManualUniTask.Completed()));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void Execute_UniTask_PendingInputs_ActionIsAwaitedAndInputsAwaitedOnce()
        {
            var payload = new object();
            var receiver = new ManualUniTask<Maybe<object>>();
            var actionGate = new ManualUniTask();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => receiver.Task.Execute(x =>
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
            var syncProbe = UniTaskProbe.Observe(() => Maybe<int>.From(100).Execute(x =>
            {
                syncTrace.Add("action", x);
                return syncActionGate.Task;
            }));
            Assert.That(syncProbe.IsPending, Is.True, "completed before action task completed");
            syncActionGate.SetResult();
            Expect.Equal(syncProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));
            Assert.That(syncTrace.ToString(), Is.EqualTo("[action(100)]"));
            Assert.That(syncActionGate.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Execute_UniTask_NullAction_FaultsOnlyWhenValuePresent()
        {
            Action<int> nullSync = null;
            Func<int, UniTask> nullAsync = null;

            var valueAsyncFault = UniTaskProbe.Observe(() => Maybe<int>.From(42).Execute(nullAsync));
            Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Execute(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).Execute(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Execute(nullSync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).Execute(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Execute(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void ExecuteNoValue_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var noneAsync = UniTaskProbe.Observe(() => Maybe<int>.None.ExecuteNoValue(() => ManualUniTask.Completed()));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var valueAsync = UniTaskProbe.Observe(() => Maybe<int>.From(100).ExecuteNoValue(() => ManualUniTask.Completed()));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var taskSyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).ExecuteNoValue(() => { }));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(400)).ExecuteNoValue(() => { }));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(400)));

            var taskAsyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).ExecuteNoValue(() => ManualUniTask.Completed()));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(500)).ExecuteNoValue(() => ManualUniTask.Completed()));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(500)));
        }

        [Test]
        public void ExecuteNoValue_UniTask_PendingInputs_ActionIsAwaitedAndInputsAwaitedOnce()
        {
            var receiver = new ManualUniTask<Maybe<int>>();
            var actionGate = new ManualUniTask();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => receiver.Task.ExecuteNoValue(() =>
            {
                trace.Add("action");
                return actionGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "action ran before receiver completed");

            receiver.SetResult(Maybe<int>.None);
            Assert.That(probe.IsPending, Is.True, "completed before action task completed");
            Assert.That(trace.ToString(), Is.EqualTo("[action()]"));

            actionGate.SetResult();
            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Assert.That(trace.Count, Is.EqualTo(1));
            Assert.That(receiver.AwaitCount, Is.EqualTo(1));
            Assert.That(actionGate.AwaitCount, Is.EqualTo(1));

            var syncActionGate = new ManualUniTask();
            var syncTrace = new Trace();
            var syncProbe = UniTaskProbe.Observe(() => Maybe<int>.None.ExecuteNoValue(() =>
            {
                syncTrace.Add("action");
                return syncActionGate.Task;
            }));
            Assert.That(syncProbe.IsPending, Is.True, "completed before action task completed");
            syncActionGate.SetResult();
            Expect.Equal(syncProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Assert.That(syncTrace.ToString(), Is.EqualTo("[action()]"));
            Assert.That(syncActionGate.AwaitCount, Is.EqualTo(1));

            var payload = new object();
            var valueReceiver = new ManualUniTask<Maybe<object>>();
            var valueTrace = new Trace();
            var valueProbe = UniTaskProbe.Observe(() => valueReceiver.Task.ExecuteNoValue(() =>
            {
                valueTrace.Add("action");
                return ManualUniTask.Completed();
            }));
            valueReceiver.SetResult(Maybe<object>.From(payload));
            Assert.That(valueProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(valueProbe.Outcome.Value.HasValue, Is.True);
            Assert.That(valueProbe.Outcome.Value.Value, Is.SameAs(payload));
            Assert.That(valueTrace.Count, Is.EqualTo(0));
            Assert.That(valueReceiver.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void ExecuteNoValue_UniTask_NullAction_FaultsOnlyWhenNone()
        {
            Action nullSync = null;
            Func<UniTask> nullAsync = null;

            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.From(42).ExecuteNoValue(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            var valueAsyncFault = UniTaskProbe.Observe(() => Maybe<int>.None.ExecuteNoValue(nullAsync));
            Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).ExecuteNoValue(nullSync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            var taskSyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).ExecuteNoValue(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).ExecuteNoValue(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            var taskAsyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).ExecuteNoValue(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Execute_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.UnaryAction<Maybe<int>, int, Maybe<int>>(
                "Maybe.Execute",
                Receivers,
                (m, a) => m.Execute(a),
                (m, a) => m.Execute(a),
                (m, a) => m.Execute(a),
                (m, a) => m.Execute(a));
        }

        [Test]
        public void ExecuteNoValue_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.NullaryAction<Maybe<int>, Maybe<int>>(
                "Maybe.ExecuteNoValue",
                Receivers,
                (m, a) => m.ExecuteNoValue(a),
                (m, a) => m.ExecuteNoValue(a),
                (m, a) => m.ExecuteNoValue(a),
                (m, a) => m.ExecuteNoValue(a));
        }

        [Test]
        public void Execute_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = AwaitableProbe.Observe(() => Maybe<int>.From(100).Execute(_ => ManualAwaitable.Completed()));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var noneAsync = AwaitableProbe.Observe(() => Maybe<int>.None.Execute(_ => ManualAwaitable.Completed()));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(200)).Execute(_ => { }));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(200)));

            var taskSyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Execute(_ => { }));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(300)).Execute(_ => ManualAwaitable.Completed()));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(300)));

            var taskAsyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Execute(_ => ManualAwaitable.Completed()));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void Execute_Awaitable_PendingInputs_ActionIsAwaitedAndInputsAwaitedOnce()
        {
            var payload = new object();
            var receiver = new ManualAwaitable<Maybe<object>>();
            var actionGate = new ManualAwaitable();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => receiver.Task.Execute(x =>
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
            var syncProbe = AwaitableProbe.Observe(() => Maybe<int>.From(100).Execute(x =>
            {
                syncTrace.Add("action", x);
                return syncActionGate.Task;
            }));
            Assert.That(syncProbe.IsPending, Is.True, "completed before action task completed");
            syncActionGate.SetResult();
            Expect.Equal(syncProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));
            Assert.That(syncTrace.ToString(), Is.EqualTo("[action(100)]"));
        }

        [Test]
        public void Execute_Awaitable_NullAction_FaultsOnlyWhenValuePresent()
        {
            Action<int> nullSync = null;
            Func<int, Awaitable> nullAsync = null;

            var valueAsyncFault = AwaitableProbe.Observe(() => Maybe<int>.From(42).Execute(nullAsync));
            Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Execute(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).Execute(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Execute(nullSync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).Execute(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Execute(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void ExecuteNoValue_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var noneAsync = AwaitableProbe.Observe(() => Maybe<int>.None.ExecuteNoValue(() => ManualAwaitable.Completed()));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var valueAsync = AwaitableProbe.Observe(() => Maybe<int>.From(100).ExecuteNoValue(() => ManualAwaitable.Completed()));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var taskSyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).ExecuteNoValue(() => { }));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(400)).ExecuteNoValue(() => { }));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(400)));

            var taskAsyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).ExecuteNoValue(() => ManualAwaitable.Completed()));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(500)).ExecuteNoValue(() => ManualAwaitable.Completed()));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(500)));
        }

        [Test]
        public void ExecuteNoValue_Awaitable_PendingInputs_ActionIsAwaitedAndInputsAwaitedOnce()
        {
            var receiver = new ManualAwaitable<Maybe<int>>();
            var actionGate = new ManualAwaitable();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => receiver.Task.ExecuteNoValue(() =>
            {
                trace.Add("action");
                return actionGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "action ran before receiver completed");

            receiver.SetResult(Maybe<int>.None);
            Assert.That(probe.IsPending, Is.True, "completed before action task completed");
            Assert.That(trace.ToString(), Is.EqualTo("[action()]"));

            actionGate.SetResult();
            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Assert.That(trace.Count, Is.EqualTo(1));

            var syncActionGate = new ManualAwaitable();
            var syncTrace = new Trace();
            var syncProbe = AwaitableProbe.Observe(() => Maybe<int>.None.ExecuteNoValue(() =>
            {
                syncTrace.Add("action");
                return syncActionGate.Task;
            }));
            Assert.That(syncProbe.IsPending, Is.True, "completed before action task completed");
            syncActionGate.SetResult();
            Expect.Equal(syncProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Assert.That(syncTrace.ToString(), Is.EqualTo("[action()]"));

            var payload = new object();
            var valueReceiver = new ManualAwaitable<Maybe<object>>();
            var valueTrace = new Trace();
            var valueProbe = AwaitableProbe.Observe(() => valueReceiver.Task.ExecuteNoValue(() =>
            {
                valueTrace.Add("action");
                return ManualAwaitable.Completed();
            }));
            valueReceiver.SetResult(Maybe<object>.From(payload));
            Assert.That(valueProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(valueProbe.Outcome.Value.HasValue, Is.True);
            Assert.That(valueProbe.Outcome.Value.Value, Is.SameAs(payload));
            Assert.That(valueTrace.Count, Is.EqualTo(0));
        }

        [Test]
        public void ExecuteNoValue_Awaitable_NullAction_FaultsOnlyWhenNone()
        {
            Action nullSync = null;
            Func<Awaitable> nullAsync = null;

            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.From(42).ExecuteNoValue(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            var valueAsyncFault = AwaitableProbe.Observe(() => Maybe<int>.None.ExecuteNoValue(nullAsync));
            Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).ExecuteNoValue(nullSync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            var taskSyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).ExecuteNoValue(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).ExecuteNoValue(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            var taskAsyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).ExecuteNoValue(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }
#endif
    }
}
