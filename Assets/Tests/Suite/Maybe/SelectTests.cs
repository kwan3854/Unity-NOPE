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
    /// Maybe.Select (docs/testing/behavior-contract.md, sections 3, 6 and 8 X4).
    /// Covers the synchronous overload and all 3 asynchronous overloads in both UniTask and Awaitable flavors,
    /// replacing legacy Maybe_Select_Tests.
    /// </summary>
    public sealed class SelectTests
    {
        private static readonly Maybe<int>[] IntReceivers =
        {
            Maybe<int>.From(7),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        private static readonly Maybe<string>[] StringReceivers =
        {
            Maybe<string>.From("a"),
            Maybe<string>.From("to-null"),
            Maybe<string>.None,
        };

        // ---- Synchronous ---------------------------------------------------------------------------

        [Test]
        public void Select_WithValue_TransformsValueAndInvokesSelectorOnce()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Select(x =>
            {
                trace.Add("selector", x);
                return x * 3;
            });

            Expect.Equal(result, Maybe<int>.From(30));
            Expect.Equal(result, Maybe<int>.From(10).Map(x => x * 3), "Select equals Map");
            Assert.That(trace.ToString(), Is.EqualTo("[selector(10)]"));

            var toZero = Maybe<int>.From(5).Select(x => x - 5);
            Expect.Equal(toZero, Maybe<int>.From(0));
        }

        [Test]
        public void Select_WithNone_ReturnsNoneAndDoesNotInvokeSelector()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Select(x =>
            {
                trace.Add("selector", x);
                return x * 3;
            });

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(result.HasValue, Is.False);
            Assert.Throws<InvalidOperationException>(() => { var _ = result.Value; });
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Select_SelectorReturnsNull_ProducesNone_X4_Issue62()
        {
            var trace = new Trace();

            var fromRef = Maybe<int>.From(10).Select(x =>
            {
                trace.Add("selector", x);
                return (string)null;
            });

            Expect.Equal(fromRef, Maybe<string>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[selector(10)]"));

            var fromNullable = Maybe<int>.From(10).Select(_ => (int?)null);
            Expect.Equal(fromNullable, Maybe<int?>.None);
        }

        [Test]
        public void Select_NullSelector_ThrowsNullReferenceOnlyWhenValuePresent()
        {
            Func<int, string> nullSelector = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(10).Select(nullSelector));
            Expect.Equal(Maybe<int>.None.Select(nullSelector), Maybe<string>.None);
        }

        [Test]
        public void Select_SelectorThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("select boom");
            var trace = new Trace();
            Func<int, string> selector = x =>
            {
                trace.Add("selector", x);
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(10).Select(selector));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(10)]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void Select_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Maybe<int>, int, int, Maybe<int>>(
                "Maybe.Select",
                IntReceivers,
                x => x * 3 - 1,
                (m, f) => m.Select(f),
                (m, f) => m.Select(f),
                (m, f) => m.Select(f),
                (m, f) => m.Select(f));
        }

        [Test]
        public void Select_UniTask_SelectorReturnsNull_ProducesNone_X4_Issue62()
        {
            UniTaskEquivalence.Unary<Maybe<string>, string, string, Maybe<string>>(
                "Maybe.Select (null -> None)",
                StringReceivers,
                s => s == "to-null" ? null : s + "!",
                (m, f) => m.Select(f),
                (m, f) => m.Select(f),
                (m, f) => m.Select(f),
                (m, f) => m.Select(f));
        }

        [Test]
        public void Select_UniTask_PendingReceiverAndPendingSelector_RunInOrder()
        {
            var receiver = new ManualUniTask<Maybe<int>>();
            var selectorTask = new ManualUniTask<int>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => receiver.Task.Select(x =>
            {
                trace.Add("selector", x);
                return selectorTask.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "selector ran before receiver completed");

            receiver.SetResult(Maybe<int>.From(30));

            Assert.That(probe.IsPending, Is.True, "completed before selector task");
            Assert.That(trace.ToString(), Is.EqualTo("[selector(30)]"));

            selectorTask.SetResult(60);

            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(60)));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
            Assert.That(receiver.AwaitCount, Is.EqualTo(1));
            Assert.That(selectorTask.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Select_UniTask_NullSelector_FaultsOnlyWhenValuePresent()
        {
            Func<int, UniTask<int>> nullAsync = null;
            Func<int, int> nullSync = null;

            var valueAsyncOnValue = UniTaskProbe.Observe(() => Maybe<int>.From(1).Select(nullAsync));
            Assert.That(valueAsyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Select(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncOnValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).Select(nullSync));
            Assert.That(taskSyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(
                UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Select(nullSync)).Outcome,
                Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncOnValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).Select(nullAsync));
            Assert.That(taskAsyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(
                UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Select(nullAsync)).Outcome,
                Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Select_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Maybe<int>, int, int, Maybe<int>>(
                "Maybe.Select",
                IntReceivers,
                x => x * 3 - 1,
                (m, f) => m.Select(f),
                (m, f) => m.Select(f),
                (m, f) => m.Select(f),
                (m, f) => m.Select(f));
        }

        [Test]
        public void Select_Awaitable_SelectorReturnsNull_ProducesNone_X4_Issue62()
        {
            AwaitableEquivalence.Unary<Maybe<string>, string, string, Maybe<string>>(
                "Maybe.Select (null -> None)",
                StringReceivers,
                s => s == "to-null" ? null : s + "!",
                (m, f) => m.Select(f),
                (m, f) => m.Select(f),
                (m, f) => m.Select(f),
                (m, f) => m.Select(f));
        }

        [Test]
        public void Select_Awaitable_PendingReceiverAndPendingSelector_RunInOrder()
        {
            var receiver = new ManualAwaitable<Maybe<int>>();
            var selectorTask = new ManualAwaitable<int>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => receiver.Task.Select(x =>
            {
                trace.Add("selector", x);
                return selectorTask.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "selector ran before receiver completed");

            receiver.SetResult(Maybe<int>.From(30));

            Assert.That(probe.IsPending, Is.True, "completed before selector task");
            Assert.That(trace.ToString(), Is.EqualTo("[selector(30)]"));

            selectorTask.SetResult(60);

            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(60)));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
        }

        [Test]
        public void Select_Awaitable_NullSelector_FaultsOnlyWhenValuePresent()
        {
            Func<int, Awaitable<int>> nullAsync = null;
            Func<int, int> nullSync = null;

            var valueAsyncOnValue = AwaitableProbe.Observe(() => Maybe<int>.From(1).Select(nullAsync));
            Assert.That(valueAsyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Select(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncOnValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).Select(nullSync));
            Assert.That(taskSyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(
                AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Select(nullSync)).Outcome,
                Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncOnValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).Select(nullAsync));
            Assert.That(taskAsyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(
                AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Select(nullAsync)).Outcome,
                Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }
#endif
    }
}
