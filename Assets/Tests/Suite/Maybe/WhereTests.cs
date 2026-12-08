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
    /// Maybe.Where (docs/testing/behavior-contract.md, sections 3 and 6).
    /// Covers the synchronous overload and all 3 asynchronous overloads in both UniTask and Awaitable flavors,
    /// replacing legacy Maybe_Where_Tests.
    /// </summary>
    public sealed class WhereTests
    {
        private static readonly Maybe<int>[] IntReceivers =
        {
            Maybe<int>.From(10),
            Maybe<int>.From(-5),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        // ---- Synchronous ---------------------------------------------------------------------------

        [Test]
        public void Where_WithValue_PredicateTrue_ReturnsOriginalMaybeAndInvokesPredicateOnce()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Where(x =>
            {
                trace.Add("predicate", x);
                return x > 5;
            });

            Expect.Equal(result, Maybe<int>.From(10));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(10)]"), "B10: predicate must run once");

            var zero = Maybe<int>.From(0).Where(x => x == 0);
            Expect.Equal(zero, Maybe<int>.From(0));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).Where(x => ReferenceEquals(x, payload));
            Assert.That(refResult.HasValue, Is.True);
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void Where_WithValue_PredicateFalse_ReturnsNoneAndInvokesPredicateOnce()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Where(x =>
            {
                trace.Add("predicate", x);
                return x > 20;
            });

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(result.HasValue, Is.False);
            Assert.Throws<InvalidOperationException>(() => { var _ = result.Value; });
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(10)]"));
        }

        [Test]
        public void Where_WithNone_ReturnsNoneAndDoesNotInvokePredicate()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Where(x =>
            {
                trace.Add("predicate", x);
                return true;
            });

            Expect.Equal(result, Maybe<int>.None);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Where_NullPredicate_ThrowsNullReferenceOnlyWhenValuePresent()
        {
            Func<int, bool> nullPredicate = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(10).Where(nullPredicate));
            Expect.Equal(Maybe<int>.None.Where(nullPredicate), Maybe<int>.None);
        }

        [Test]
        public void Where_PredicateThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("where boom");
            var trace = new Trace();
            Func<int, bool> predicate = x =>
            {
                trace.Add("predicate", x);
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(10).Where(predicate));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(10)]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void Where_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Maybe<int>, int, bool, Maybe<int>>(
                "Maybe.Where",
                IntReceivers,
                x => x > 0,
                (m, p) => m.Where(p),
                (m, p) => m.Where(p),
                (m, p) => m.Where(p),
                (m, p) => m.Where(p));
        }

        [Test]
        public void Where_UniTask_PendingReceiverAndPendingPredicate_RunInOrder()
        {
            // Predicate resolves true
            var receiverTrue = new ManualUniTask<Maybe<int>>();
            var predicateTrue = new ManualUniTask<bool>();
            var traceTrue = new Trace();

            var probeTrue = UniTaskProbe.Observe(() => receiverTrue.Task.Where(x =>
            {
                traceTrue.Add("predicate", x);
                return predicateTrue.Task;
            }));

            Assert.That(probeTrue.IsPending, Is.True, "completed before receiver");
            Assert.That(traceTrue.Count, Is.EqualTo(0), "predicate ran before receiver completed");

            receiverTrue.SetResult(Maybe<int>.From(35));

            Assert.That(probeTrue.IsPending, Is.True, "completed before predicate task");
            Assert.That(traceTrue.ToString(), Is.EqualTo("[predicate(35)]"));

            predicateTrue.SetResult(true);

            Expect.Equal(probeTrue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(35)));
            Assert.That(probeTrue.CompletionCount, Is.EqualTo(1));
            Assert.That(receiverTrue.AwaitCount, Is.EqualTo(1));
            Assert.That(predicateTrue.AwaitCount, Is.EqualTo(1));

            // Predicate resolves false
            var receiverFalse = new ManualUniTask<Maybe<int>>();
            var predicateFalse = new ManualUniTask<bool>();
            var traceFalse = new Trace();

            var probeFalse = UniTaskProbe.Observe(() => receiverFalse.Task.Where(x =>
            {
                traceFalse.Add("predicate", x);
                return predicateFalse.Task;
            }));

            receiverFalse.SetResult(Maybe<int>.From(35));
            Assert.That(probeFalse.IsPending, Is.True);
            predicateFalse.SetResult(false);

            Expect.Equal(probeFalse.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Assert.That(traceFalse.ToString(), Is.EqualTo("[predicate(35)]"));
            Assert.That(receiverFalse.AwaitCount, Is.EqualTo(1));
            Assert.That(predicateFalse.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Where_UniTask_NullPredicate_FaultsOnlyWhenValuePresent()
        {
            Func<int, UniTask<bool>> nullAsync = null;
            Func<int, bool> nullSync = null;

            var valueAsyncOnValue = UniTaskProbe.Observe(() => Maybe<int>.From(1).Where(nullAsync));
            Assert.That(valueAsyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Where(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncOnValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).Where(nullSync));
            Assert.That(taskSyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(
                UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Where(nullSync)).Outcome,
                Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncOnValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).Where(nullAsync));
            Assert.That(taskAsyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(
                UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Where(nullAsync)).Outcome,
                Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Where_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Maybe<int>, int, bool, Maybe<int>>(
                "Maybe.Where",
                IntReceivers,
                x => x > 0,
                (m, p) => m.Where(p),
                (m, p) => m.Where(p),
                (m, p) => m.Where(p),
                (m, p) => m.Where(p));
        }

        [Test]
        public void Where_Awaitable_PendingReceiverAndPendingPredicate_RunInOrder()
        {
            // Predicate resolves true
            var receiverTrue = new ManualAwaitable<Maybe<int>>();
            var predicateTrue = new ManualAwaitable<bool>();
            var traceTrue = new Trace();

            var probeTrue = AwaitableProbe.Observe(() => receiverTrue.Task.Where(x =>
            {
                traceTrue.Add("predicate", x);
                return predicateTrue.Task;
            }));

            Assert.That(probeTrue.IsPending, Is.True, "completed before receiver");
            Assert.That(traceTrue.Count, Is.EqualTo(0), "predicate ran before receiver completed");

            receiverTrue.SetResult(Maybe<int>.From(35));

            Assert.That(probeTrue.IsPending, Is.True, "completed before predicate task");
            Assert.That(traceTrue.ToString(), Is.EqualTo("[predicate(35)]"));

            predicateTrue.SetResult(true);

            Expect.Equal(probeTrue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(35)));
            Assert.That(probeTrue.CompletionCount, Is.EqualTo(1));

            // Predicate resolves false
            var receiverFalse = new ManualAwaitable<Maybe<int>>();
            var predicateFalse = new ManualAwaitable<bool>();
            var traceFalse = new Trace();

            var probeFalse = AwaitableProbe.Observe(() => receiverFalse.Task.Where(x =>
            {
                traceFalse.Add("predicate", x);
                return predicateFalse.Task;
            }));

            receiverFalse.SetResult(Maybe<int>.From(35));
            Assert.That(probeFalse.IsPending, Is.True);
            predicateFalse.SetResult(false);

            Expect.Equal(probeFalse.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
            Assert.That(traceFalse.ToString(), Is.EqualTo("[predicate(35)]"));
        }

        [Test]
        public void Where_Awaitable_NullPredicate_FaultsOnlyWhenValuePresent()
        {
            Func<int, Awaitable<bool>> nullAsync = null;
            Func<int, bool> nullSync = null;

            var valueAsyncOnValue = AwaitableProbe.Observe(() => Maybe<int>.From(1).Where(nullAsync));
            Assert.That(valueAsyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(valueAsyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Where(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncOnValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).Where(nullSync));
            Assert.That(taskSyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(
                AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Where(nullSync)).Outcome,
                Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskAsyncOnValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).Where(nullAsync));
            Assert.That(taskAsyncOnValue.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncOnValue.Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(
                AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Where(nullAsync)).Outcome,
                Outcome<Maybe<int>>.OfValue(Maybe<int>.None));
        }
#endif
    }
}
