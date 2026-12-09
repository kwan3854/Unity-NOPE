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
    /// Maybe.Map (docs/testing/behavior-contract.md, sections 3, 6 and 8).
    /// </summary>
    public sealed class MapTests
    {
        private static readonly Maybe<int>[] Receivers =
        {
            Maybe<int>.From(10),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        [Test]
        public void Map_WithValue_TransformsValueAndInvokesSelectorOnce()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Map(x =>
            {
                trace.Add("selector", x);
                return x * 2;
            });

            Expect.Equal(result, Maybe<int>.From(20));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(10)]"));

            var toZero = Maybe<int>.From(5).Map(x => x - 5);
            Expect.Equal(toZero, Maybe<int>.From(0));
        }

        [Test]
        public void Map_WithNone_ReturnsNoneAndDoesNotInvokeSelector()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Map(x =>
            {
                trace.Add("selector", x);
                return x * 2;
            });

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Map_SelectorReturnsNull_ProducesNone_X4_Issue62()
        {
            var trace = new Trace();

            var fromRef = Maybe<int>.From(10).Map(x =>
            {
                trace.Add("selector", x);
                return (string)null;
            });

            Expect.Equal(fromRef, Maybe<string>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[selector(10)]"));

            var fromNullable = Maybe<int>.From(10).Map(_ => (int?)null);
            Expect.Equal(fromNullable, Maybe<int?>.None);
        }

        [Test]
        public void Map_NullSelector_ThrowsNullReferenceOnlyWhenValuePresent()
        {
            Func<int, string> nullSelector = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(10).Map(nullSelector));
            Expect.Equal(Maybe<int>.None.Map(nullSelector), Maybe<string>.None);
        }

        [Test]
        public void Map_SelectorThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("map boom");
            var trace = new Trace();
            Func<int, string> selector = x =>
            {
                trace.Add("selector", x);
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(10).Map(selector));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(10)]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void Map_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Maybe<int>, int, string, Maybe<string>>(
                "Maybe.Map",
                Receivers,
                x => x == 0 ? null : "v" + x,
                (m, f) => m.Map(f),
                (m, f) => m.Map(f),
                (m, f) => m.Map(f),
                (m, f) => m.Map(f));
        }

        [Test]
        public void Map_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = UniTaskProbe.Observe(() => Maybe<int>.From(15).Map(x => ManualUniTask<int>.Completed(x + 5)));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(20)));

            var noneAsync = UniTaskProbe.Observe(() => Maybe<int>.None.Map(x => ManualUniTask<int>.Completed(x + 5)));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(25)).Map(x => x - 5));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(20)));

            var taskSyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Map(x => x - 5));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(30)).Map(x => ManualUniTask<int>.Completed(x * 3)));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(90)));

            var taskAsyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Map(x => ManualUniTask<int>.Completed(x * 3)));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void Map_UniTask_PendingInputs_AwaitedAtMostOnce_AndSelectorRunsAfterReceiver()
        {
            var receiver = new ManualUniTask<Maybe<int>>();
            var selectorGate = new ManualUniTask<int>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => receiver.Task.Map(x =>
            {
                trace.Add("selector", x);
                return selectorGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "selector ran before receiver completed");

            receiver.SetResult(Maybe<int>.From(15));
            Assert.That(probe.IsPending, Is.True, "completed before selector task");
            Assert.That(trace.ToString(), Is.EqualTo("[selector(15)]"));

            selectorGate.SetResult(20);
            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(20)));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(15)]"));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
            Assert.That(receiver.AwaitCount, Is.EqualTo(1));
            Assert.That(selectorGate.AwaitCount, Is.EqualTo(1));

            var noneReceiver = new ManualUniTask<Maybe<int>>();
            var noneTrace = new Trace();
            var noneProbe = UniTaskProbe.Observe(() => noneReceiver.Task.Map(x =>
            {
                noneTrace.Add("selector", x);
                return ManualUniTask<int>.Completed(x + 1);
            }));

            Assert.That(noneProbe.IsPending, Is.True);
            noneReceiver.SetResult(Maybe<int>.None);
            Expect.Equal(noneProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Assert.That(noneTrace.Count, Is.EqualTo(0));
            Assert.That(noneReceiver.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Map_UniTask_SelectorReturnsNull_ProducesNone_X4_Issue62()
        {
            // Declared deviation X4 (#62): Maybe.Map wraps selector results in Maybe.From, turning null into None.
            var syncGate = new ManualUniTask<string>();
            var fromValue = UniTaskProbe.Observe(() => Maybe<int>.From(10).Map(_ => syncGate.Task));
            Assert.That(fromValue.IsPending, Is.True);
            syncGate.SetResult(null);
            Expect.Equal(fromValue.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
            Assert.That(syncGate.AwaitCount, Is.EqualTo(1));

            var receiverSync = new ManualUniTask<Maybe<int>>();
            var fromTaskSync = UniTaskProbe.Observe(() => receiverSync.Task.Map(_ => (string)null));
            receiverSync.SetResult(Maybe<int>.From(10));
            Expect.Equal(fromTaskSync.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
            Assert.That(receiverSync.AwaitCount, Is.EqualTo(1));

            var receiverAsync = new ManualUniTask<Maybe<int>>();
            var nullableGate = new ManualUniTask<int?>();
            var fromTaskAsync = UniTaskProbe.Observe(() => receiverAsync.Task.Map(_ => nullableGate.Task));
            receiverAsync.SetResult(Maybe<int>.From(10));
            Assert.That(fromTaskAsync.IsPending, Is.True);
            nullableGate.SetResult(null);
            Expect.Equal(fromTaskAsync.Outcome, Outcome<Maybe<int?>>.OfValue(Maybe<int?>.None));
            Assert.That(receiverAsync.AwaitCount, Is.EqualTo(1));
            Assert.That(nullableGate.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Map_UniTask_NullSelector_FaultsOnlyWhenValuePresent()
        {
            Func<int, string> nullSync = null;
            Func<int, UniTask<string>> nullAsync = null;

            var valueAsyncFault = UniTaskProbe.Observe(() => Maybe<int>.From(10).Map(nullAsync));
            Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Map(nullAsync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskSyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(10)).Map(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Map(nullSync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskAsyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(10)).Map(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Map(nullAsync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Map_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Maybe<int>, int, string, Maybe<string>>(
                "Maybe.Map",
                Receivers,
                x => x == 0 ? null : "v" + x,
                (m, f) => m.Map(f),
                (m, f) => m.Map(f),
                (m, f) => m.Map(f),
                (m, f) => m.Map(f));
        }

        [Test]
        public void Map_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = AwaitableProbe.Observe(() => Maybe<int>.From(15).Map(x => ManualAwaitable<int>.Completed(x + 5)));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(20)));

            var noneAsync = AwaitableProbe.Observe(() => Maybe<int>.None.Map(x => ManualAwaitable<int>.Completed(x + 5)));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(25)).Map(x => x - 5));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(20)));

            var taskSyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Map(x => x - 5));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(30)).Map(x => ManualAwaitable<int>.Completed(x * 3)));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(90)));

            var taskAsyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Map(x => ManualAwaitable<int>.Completed(x * 3)));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }

        [Test]
        public void Map_Awaitable_PendingInputs_AwaitedAtMostOnce_AndSelectorRunsAfterReceiver()
        {
            var receiver = new ManualAwaitable<Maybe<int>>();
            var selectorGate = new ManualAwaitable<int>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => receiver.Task.Map(x =>
            {
                trace.Add("selector", x);
                return selectorGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "selector ran before receiver completed");

            receiver.SetResult(Maybe<int>.From(15));
            Assert.That(probe.IsPending, Is.True, "completed before selector task");
            Assert.That(trace.ToString(), Is.EqualTo("[selector(15)]"));

            selectorGate.SetResult(20);
            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(20)));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(15)]"));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));

            var noneReceiver = new ManualAwaitable<Maybe<int>>();
            var noneTrace = new Trace();
            var noneProbe = AwaitableProbe.Observe(() => noneReceiver.Task.Map(x =>
            {
                noneTrace.Add("selector", x);
                return ManualAwaitable<int>.Completed(x + 1);
            }));

            Assert.That(noneProbe.IsPending, Is.True);
            noneReceiver.SetResult(Maybe<int>.None);
            Expect.Equal(noneProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Assert.That(noneTrace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Map_Awaitable_SelectorReturnsNull_ProducesNone_X4_Issue62()
        {
            // Declared deviation X4 (#62): Maybe.Map wraps selector results in Maybe.From, turning null into None.
            var syncGate = new ManualAwaitable<string>();
            var fromValue = AwaitableProbe.Observe(() => Maybe<int>.From(10).Map(_ => syncGate.Task));
            Assert.That(fromValue.IsPending, Is.True);
            syncGate.SetResult(null);
            Expect.Equal(fromValue.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var receiverSync = new ManualAwaitable<Maybe<int>>();
            var fromTaskSync = AwaitableProbe.Observe(() => receiverSync.Task.Map(_ => (string)null));
            receiverSync.SetResult(Maybe<int>.From(10));
            Expect.Equal(fromTaskSync.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var receiverAsync = new ManualAwaitable<Maybe<int>>();
            var nullableGate = new ManualAwaitable<int?>();
            var fromTaskAsync = AwaitableProbe.Observe(() => receiverAsync.Task.Map(_ => nullableGate.Task));
            receiverAsync.SetResult(Maybe<int>.From(10));
            Assert.That(fromTaskAsync.IsPending, Is.True);
            nullableGate.SetResult(null);
            Expect.Equal(fromTaskAsync.Outcome, Outcome<Maybe<int?>>.OfValue(Maybe<int?>.None));
        }

        [Test]
        public void Map_Awaitable_NullSelector_FaultsOnlyWhenValuePresent()
        {
            Func<int, string> nullSync = null;
            Func<int, Awaitable<string>> nullAsync = null;

            var valueAsyncFault = AwaitableProbe.Observe(() => Maybe<int>.From(10).Map(nullAsync));
            Assert.That(valueAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Map(nullAsync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskSyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(10)).Map(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Map(nullSync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var taskAsyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(10)).Map(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Map(nullAsync)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
        }
#endif
    }
}
