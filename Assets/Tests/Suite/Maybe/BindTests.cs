#pragma warning disable RS0030 // seeded (#133 delta review): must fail gate 7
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
    /// Maybe.Bind (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class BindTests
    {
        private static readonly Maybe<int>[] Receivers =
        {
            Maybe<int>.From(10),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        [Test]
        public void Bind_WithValue_BinderReturnsValue_ReturnsBinderResultAndInvokesOnce()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Bind(x =>
            {
                trace.Add("binder", x);
                return Maybe<string>.From("Number " + x);
            });

            Expect.Equal(result, Maybe<string>.From("Number 10"));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(10)]"));
        }

        [Test]
        public void Bind_WithValue_BinderReturnsNone_ReturnsNoneAndInvokesOnce()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Bind(x =>
            {
                trace.Add("binder", x);
                return Maybe<string>.None;
            });

            Expect.Equal(result, Maybe<string>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[binder(10)]"));
        }

        [Test]
        public void Bind_WithNone_ReturnsNoneAndDoesNotInvokeBinder()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Bind(x =>
            {
                trace.Add("binder", x);
                return Maybe<string>.From("Number " + x);
            });

            Expect.Equal(result, Maybe<string>.None);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Bind_NullBinder_ThrowsNullReferenceOnlyWhenValuePresent()
        {
            Func<int, Maybe<string>> nullBinder = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(10).Bind(nullBinder));
            Expect.Equal(Maybe<int>.None.Bind(nullBinder), Maybe<string>.None);
        }

        [Test]
        public void Bind_BinderThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("bind boom");
            var trace = new Trace();
            Func<int, Maybe<string>> binder = x =>
            {
                trace.Add("binder", x);
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(10).Bind(binder));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(10)]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void Bind_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Maybe<int>, int, Maybe<string>, Maybe<string>>(
                "Maybe.Bind",
                Receivers,
                x => x == 0 ? Maybe<string>.None : Maybe<string>.From("v" + x),
                (m, f) => m.Bind(f),
                (m, f) => m.Bind(f),
                (m, f) => m.Bind(f),
                (m, f) => m.Bind(f));
        }

        [Test]
        public void Bind_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = UniTaskProbe.Observe(() => Maybe<int>.From(20).Bind(x => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.From("Value " + x))));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("Value 20")));

            var valueAsyncNone = UniTaskProbe.Observe(() => Maybe<int>.From(20).Bind(_ => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.None)));
            Assert.That(valueAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsyncNone.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var noneAsync = UniTaskProbe.Observe(() => Maybe<int>.None.Bind(x => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.From("Value " + x))));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskSyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(30)).Bind(x => Maybe<string>.From("Sync " + x)));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("Sync 30")));

            var taskSyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Bind(x => Maybe<string>.From("Sync " + x)));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskAsyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(40)).Bind(x => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.From("Async " + x))));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("Async 40")));

            var taskAsyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Bind(x => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.From("Async " + x))));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
        }

        [Test]
        public void Bind_UniTask_PendingInputs_AwaitedAtMostOnce_AndBinderRunsAfterReceiver()
        {
            var receiver = new ManualUniTask<Maybe<int>>();
            var binderGate = new ManualUniTask<Maybe<string>>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => receiver.Task.Bind(x =>
            {
                trace.Add("binder", x);
                return binderGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "binder ran before receiver completed");

            receiver.SetResult(Maybe<int>.From(40));
            Assert.That(probe.IsPending, Is.True, "completed before binder task");
            Assert.That(trace.ToString(), Is.EqualTo("[binder(40)]"));

            binderGate.SetResult(Maybe<string>.From("Async 40"));
            Expect.Equal(probe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("Async 40")));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(40)]"));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
            Assert.That(receiver.AwaitCount, Is.EqualTo(1));
            Assert.That(binderGate.AwaitCount, Is.EqualTo(1));

            var noneReceiver = new ManualUniTask<Maybe<int>>();
            var noneTrace = new Trace();
            var noneProbe = UniTaskProbe.Observe(() => noneReceiver.Task.Bind(x =>
            {
                noneTrace.Add("binder", x);
                return ManualUniTask<Maybe<string>>.Completed(Maybe<string>.From("Async " + x));
            }));

            Assert.That(noneProbe.IsPending, Is.True);
            noneReceiver.SetResult(Maybe<int>.None);
            Expect.Equal(noneProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
            Assert.That(noneTrace.Count, Is.EqualTo(0));
            Assert.That(noneReceiver.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Bind_UniTask_NullBinder_FaultsOnlyWhenValuePresent()
        {
            Func<int, Maybe<string>> nullSync = null;
            Func<int, UniTask<Maybe<string>>> nullAsync = null;

            var valueAsyncFault = UniTaskProbe.Observe(() => Maybe<int>.From(10).Bind(nullAsync));
            Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Bind(nullAsync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskSyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(10)).Bind(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Bind(nullSync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskAsyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(10)).Bind(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Bind(nullAsync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Bind_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Maybe<int>, int, Maybe<string>, Maybe<string>>(
                "Maybe.Bind",
                Receivers,
                x => x == 0 ? Maybe<string>.None : Maybe<string>.From("v" + x),
                (m, f) => m.Bind(f),
                (m, f) => m.Bind(f),
                (m, f) => m.Bind(f),
                (m, f) => m.Bind(f));
        }

        [Test]
        public void Bind_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = AwaitableProbe.Observe(() => Maybe<int>.From(20).Bind(x => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.From("Value " + x))));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("Value 20")));

            var valueAsyncNone = AwaitableProbe.Observe(() => Maybe<int>.From(20).Bind(_ => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.None)));
            Assert.That(valueAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsyncNone.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var noneAsync = AwaitableProbe.Observe(() => Maybe<int>.None.Bind(x => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.From("Value " + x))));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskSyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(30)).Bind(x => Maybe<string>.From("Sync " + x)));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("Sync 30")));

            var taskSyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Bind(x => Maybe<string>.From("Sync " + x)));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskAsyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(40)).Bind(x => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.From("Async " + x))));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("Async 40")));

            var taskAsyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Bind(x => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.From("Async " + x))));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
        }

        [Test]
        public void Bind_Awaitable_PendingInputs_AwaitedAtMostOnce_AndBinderRunsAfterReceiver()
        {
            var receiver = new ManualAwaitable<Maybe<int>>();
            var binderGate = new ManualAwaitable<Maybe<string>>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => receiver.Task.Bind(x =>
            {
                trace.Add("binder", x);
                return binderGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "binder ran before receiver completed");

            receiver.SetResult(Maybe<int>.From(40));
            Assert.That(probe.IsPending, Is.True, "completed before binder task");
            Assert.That(trace.ToString(), Is.EqualTo("[binder(40)]"));

            binderGate.SetResult(Maybe<string>.From("Async 40"));
            Expect.Equal(probe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("Async 40")));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(40)]"));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));

            var noneReceiver = new ManualAwaitable<Maybe<int>>();
            var noneTrace = new Trace();
            var noneProbe = AwaitableProbe.Observe(() => noneReceiver.Task.Bind(x =>
            {
                noneTrace.Add("binder", x);
                return ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.From("Async " + x));
            }));

            Assert.That(noneProbe.IsPending, Is.True);
            noneReceiver.SetResult(Maybe<int>.None);
            Expect.Equal(noneProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
            Assert.That(noneTrace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Bind_Awaitable_NullBinder_FaultsOnlyWhenValuePresent()
        {
            Func<int, Maybe<string>> nullSync = null;
            Func<int, Awaitable<Maybe<string>>> nullAsync = null;

            var valueAsyncFault = AwaitableProbe.Observe(() => Maybe<int>.From(10).Bind(nullAsync));
            Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Bind(nullAsync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskSyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(10)).Bind(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Bind(nullSync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskAsyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(10)).Bind(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Bind(nullAsync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
        }
#endif
    }
}
