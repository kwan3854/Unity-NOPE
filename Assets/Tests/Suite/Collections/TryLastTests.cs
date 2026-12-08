using System;
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Tests.Suite.Collections
{
    /// <summary>
    /// MaybeEnumerableExtensions.TryLast (docs/testing/behavior-contract.md, sections 7 and 8 X4/X6).
    /// Covers both synchronous overloads and all 4 asynchronous overloads in both UniTask and Awaitable flavors,
    /// replacing legacy Maybe_Enumerable_TryLast_Tests (including its 2 dead UniTask tests).
    /// </summary>
    public sealed class TryLastTests
    {
        private static readonly IEnumerable<int>[] IntSequences =
        {
            Array.Empty<int>(),
            new[] { 10 },
            new[] { 10, 0 },
            new[] { 10, 20, 30 },
        };

        private static readonly IEnumerable<string>[] StringSequences =
        {
            Array.Empty<string>(),
            new[] { "first", "last" },
            new string[] { "before", null },
            new string[] { null, "after" },
        };

        private static readonly IEnumerable<int>[] PredicateIntSequences =
        {
            Array.Empty<int>(),
            new[] { 2 },
            new[] { 3 },
            new[] { 1, 3, 5, 7 },
            new[] { 2, 4, 6, 7 },
            new[] { 5, 10, 15, 20 },
        };

        // ---- Synchronous ---------------------------------------------------------------------------

        [Test]
        public void TryLast_NoPredicate_EnumeratesOnceReturnsLastAndDisposesEnumerator()
        {
            var ints = new CountingEnumerable<int>(1, 2, 3, 4, 5);
            Expect.Equal(ints.TryLast(), Maybe<int>.From(5));
            Assert.That(ints.EnumerationCount, Is.EqualTo(1));
            Assert.That(ints.ItemsPulled, Is.EqualTo(5));
            Assert.That(ints.IsDisposed, Is.True);

            var singleZero = new CountingEnumerable<int>(0);
            Expect.Equal(singleZero.TryLast(), Maybe<int>.From(0));
            Assert.That(singleZero.EnumerationCount, Is.EqualTo(1));
            Assert.That(singleZero.ItemsPulled, Is.EqualTo(1));
            Assert.That(singleZero.IsDisposed, Is.True);

            var strings = new CountingEnumerable<string>("alpha", "beta", "gamma");
            Expect.Equal(strings.TryLast(), Maybe<string>.From("gamma"));
            Assert.That(strings.EnumerationCount, Is.EqualTo(1));
            Assert.That(strings.ItemsPulled, Is.EqualTo(3));
            Assert.That(strings.IsDisposed, Is.True);
        }

        [Test]
        public void TryLast_NoPredicate_EmptySequence_ReturnsNoneAndDisposesEnumerator()
        {
            var emptyInts = new CountingEnumerable<int>();
            var intResult = emptyInts.TryLast();
            Expect.Equal(intResult, Maybe<int>.None);
            Assert.Throws<InvalidOperationException>(() => { var _ = intResult.Value; });
            Assert.That(emptyInts.EnumerationCount, Is.EqualTo(1));
            Assert.That(emptyInts.ItemsPulled, Is.EqualTo(0));
            Assert.That(emptyInts.IsDisposed, Is.True);

            var emptyStrings = new CountingEnumerable<string>();
            Expect.Equal(emptyStrings.TryLast(), Maybe<string>.None);
            Assert.That(emptyStrings.EnumerationCount, Is.EqualTo(1));
            Assert.That(emptyStrings.ItemsPulled, Is.EqualTo(0));
            Assert.That(emptyStrings.IsDisposed, Is.True);
        }

        [Test]
        public void TryLast_WithPredicate_EnumeratesOnceRunsPredicatePerItemAndReturnsLastMatch()
        {
            var ints = new CountingEnumerable<int>(2, 3, 4, 5, 6, 7);
            var trace = new Trace();

            var match = ints.TryLast(x =>
            {
                trace.Add("predicate", x);
                return x % 2 == 0;
            });

            Expect.Equal(match, Maybe<int>.From(6), "G04: must return last match, not first");
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(2), predicate(3), predicate(4), predicate(5), predicate(6), predicate(7)]"));
            Assert.That(ints.EnumerationCount, Is.EqualTo(1));
            Assert.That(ints.ItemsPulled, Is.EqualTo(6));
            Assert.That(ints.IsDisposed, Is.True);

            var single = new CountingEnumerable<int>(8);
            Expect.Equal(single.TryLast(x => x == 8), Maybe<int>.From(8));
            Assert.That(single.EnumerationCount, Is.EqualTo(1));
            Assert.That(single.ItemsPulled, Is.EqualTo(1));
            Assert.That(single.IsDisposed, Is.True);

            var strings = new CountingEnumerable<string>("aa", "b", "ccc");
            Expect.Equal(strings.TryLast(s => s.Length > 1), Maybe<string>.From("ccc"));
            Assert.That(strings.EnumerationCount, Is.EqualTo(1));
            Assert.That(strings.ItemsPulled, Is.EqualTo(3));
            Assert.That(strings.IsDisposed, Is.True);
        }

        [Test]
        public void TryLast_WithPredicate_EmptyOrNoMatch_ReturnsNoneAndDisposesEnumerator()
        {
            var empty = new CountingEnumerable<int>();
            var emptyTrace = new Trace();
            Expect.Equal(empty.TryLast(x =>
            {
                emptyTrace.Add("predicate", x);
                return true;
            }), Maybe<int>.None);
            Assert.That(emptyTrace.Count, Is.EqualTo(0));
            Assert.That(empty.EnumerationCount, Is.EqualTo(1));
            Assert.That(empty.ItemsPulled, Is.EqualTo(0));
            Assert.That(empty.IsDisposed, Is.True);

            var noMatch = new CountingEnumerable<int>(1, 3, 5, 7);
            var trace = new Trace();
            var result = noMatch.TryLast(x =>
            {
                trace.Add("predicate", x);
                return x % 2 == 0;
            });
            Expect.Equal(result, Maybe<int>.None);
            Assert.Throws<InvalidOperationException>(() => { var _ = result.Value; });
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(1), predicate(3), predicate(5), predicate(7)]"));
            Assert.That(noMatch.EnumerationCount, Is.EqualTo(1));
            Assert.That(noMatch.ItemsPulled, Is.EqualTo(4));
            Assert.That(noMatch.IsDisposed, Is.True);
        }

        [Test]
        public void TryLast_NullItems_ProduceNoneWhenLastOrLastMatch_X4_Issue62()
        {
            var lastIsNull = new CountingEnumerable<string>("a", null);
            Expect.Equal(lastIsNull.TryLast(), Maybe<string>.None);
            Assert.That(lastIsNull.EnumerationCount, Is.EqualTo(1));
            Assert.That(lastIsNull.ItemsPulled, Is.EqualTo(2));
            Assert.That(lastIsNull.IsDisposed, Is.True);

            var firstIsNull = new CountingEnumerable<string>(null, "a");
            Expect.Equal(firstIsNull.TryLast(), Maybe<string>.From("a"));
            Assert.That(firstIsNull.EnumerationCount, Is.EqualTo(1));
            Assert.That(firstIsNull.ItemsPulled, Is.EqualTo(2));
            Assert.That(firstIsNull.IsDisposed, Is.True);

            var lastMatchIsNull = new CountingEnumerable<string>("a", null, "b");
            var trace = new Trace();
            var result = lastMatchIsNull.TryLast(s =>
            {
                trace.Add("predicate", s);
                return s != "b";
            });
            Expect.Equal(result, Maybe<string>.None, "X4 (#62): last matching item is null -> None");
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(\"a\"), predicate(null), predicate(\"b\")]"));
            Assert.That(lastMatchIsNull.ItemsPulled, Is.EqualTo(3));
            Assert.That(lastMatchIsNull.IsDisposed, Is.True);

            Expect.Equal(new string[] { null, "a" }.TryLast(s => true), Maybe<string>.From("a"));
        }

        [Test]
        public void TryLast_NullArguments_ThrowArgumentNullExceptionEagerlyWithParamName()
        {
            IEnumerable<int> nullSource = null;
            Func<int, bool> nullPredicate = null;

            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.TryLast()).ParamName, Is.EqualTo("source"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.TryLast(x => true)).ParamName, Is.EqualTo("source"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new[] { 1, 2 }.TryLast(nullPredicate)).ParamName, Is.EqualTo("predicate"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.TryLast(nullPredicate)).ParamName, Is.EqualTo("source"));
        }

        [Test]
        public void TryLast_PredicateThrows_PropagatesSameExceptionStopsAndDisposesEnumerator()
        {
            var boom = new InvalidOperationException("tryLast boom");
            var sequence = new CountingEnumerable<int>(1, 2, 3);
            var trace = new Trace();

            var thrown = Assert.Throws<InvalidOperationException>(() => sequence.TryLast(x =>
            {
                trace.Add("predicate", x);
                if (x == 2) throw boom;
                return true;
            }));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            Assert.That(sequence.ItemsPulled, Is.EqualTo(2));
            Assert.That(sequence.IsDisposed, Is.True);
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void TryLast_UniTask_AsyncSourceNoPredicate_SyncEqualsAsync()
        {
            UniTaskEquivalence.Inputs<IEnumerable<int>, Maybe<int>>(
                "TryLast(UniTask<IEnumerable<int>>)",
                IntSequences,
                s => s.TryLast(),
                s => s.TryLast());

            UniTaskEquivalence.Inputs<IEnumerable<string>, Maybe<string>>(
                "TryLast(UniTask<IEnumerable<string>>)",
                StringSequences,
                s => s.TryLast(),
                s => s.TryLast());
        }

        [Test]
        public void TryLast_UniTask_WithPredicate_SyncEqualsAsync()
        {
            UniTaskEquivalence.Sequence<IEnumerable<int>, int, bool, Maybe<int>>(
                "TryLast(predicate)",
                PredicateIntSequences,
                x => x % 2 == 0,
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p));

            UniTaskEquivalence.Sequence<IEnumerable<string>, string, bool, Maybe<string>>(
                "TryLast(predicate, null match X4)",
                new IEnumerable<string>[] { new string[] { "a", null }, new string[] { null, "a" } },
                s => true,
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p));
        }

        [Test]
        public void TryLast_UniTask_AsyncSourceNoPredicate_EnumeratesOnceAndDisposes()
        {
            var items = new CountingEnumerable<int>(10, 20, 30);
            var source = new ManualUniTask<IEnumerable<int>>();

            var probe = UniTaskProbe.Observe(() => source.Task.TryLast());
            Assert.That(probe.IsPending, Is.True);
            Assert.That(items.EnumerationCount, Is.EqualTo(0));

            source.SetResult(items);

            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(30)));
            Assert.That(items.EnumerationCount, Is.EqualTo(1));
            Assert.That(items.ItemsPulled, Is.EqualTo(3));
            Assert.That(items.IsDisposed, Is.True);
            Assert.That(source.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void TryLast_UniTask_AsyncSourceSyncPredicate_EnumeratesOnceAndDisposes()
        {
            // Completed task source + sync predicate
            var completedItems = new CountingEnumerable<int>(2, 3, 4, 5, 6, 7);
            var completedTrace = new Trace();
            var completedProbe = UniTaskProbe.Observe(() =>
                ManualUniTask<IEnumerable<int>>.Completed(completedItems).TryLast(x =>
                {
                    completedTrace.Add("predicate", x);
                    return x % 2 == 0;
                }));

            Expect.Equal(completedProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(6)));
            Assert.That(completedTrace.ToString(), Is.EqualTo("[predicate(2), predicate(3), predicate(4), predicate(5), predicate(6), predicate(7)]"));
            Assert.That(completedItems.EnumerationCount, Is.EqualTo(1), "H22: sequence must be enumerated once");
            Assert.That(completedItems.ItemsPulled, Is.EqualTo(6));
            Assert.That(completedItems.IsDisposed, Is.True);

            // Pending task source + sync predicate
            var pendingItems = new CountingEnumerable<int>(5, 10, 15, 20);
            var source = new ManualUniTask<IEnumerable<int>>();
            var pendingTrace = new Trace();
            var pendingProbe = UniTaskProbe.Observe(() => source.Task.TryLast(x =>
            {
                pendingTrace.Add("predicate", x);
                return x % 2 == 0;
            }));

            Assert.That(pendingProbe.IsPending, Is.True);
            Assert.That(pendingItems.EnumerationCount, Is.EqualTo(0));
            Assert.That(pendingTrace.Count, Is.EqualTo(0));

            source.SetResult(pendingItems);

            Expect.Equal(pendingProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(20)));
            Assert.That(pendingTrace.ToString(), Is.EqualTo("[predicate(5), predicate(10), predicate(15), predicate(20)]"));
            Assert.That(pendingItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(pendingItems.ItemsPulled, Is.EqualTo(4));
            Assert.That(pendingItems.IsDisposed, Is.True);
            Assert.That(source.AwaitCount, Is.EqualTo(1));

            // Throwing sync predicate still disposes enumerator
            var boom = new InvalidOperationException("tryLast sync predicate boom");
            var faultItems = new CountingEnumerable<int>(1, 2, 3);
            var faultSource = new ManualUniTask<IEnumerable<int>>();
            var faultProbe = UniTaskProbe.Observe(() => faultSource.Task.TryLast(x =>
            {
                if (x == 2) throw boom;
                return true;
            }));
            faultSource.SetResult(faultItems);

            Expect.Equal(faultProbe.Outcome, Outcome<Maybe<int>>.Faulted(boom));
            Assert.That(faultItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(faultItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(faultItems.IsDisposed, Is.True);
        }

        [Test]
        public void TryLast_UniTask_AsyncPredicate_AwaitsOneItemAtATime_EvaluatesAll_AndDisposes()
        {
            // Value source + async predicate
            var items = new CountingEnumerable<int>(2, 4, 5);
            var trace = new Trace();
            var pending = new Dictionary<int, ManualUniTask<bool>>();

            var probe = UniTaskProbe.Observe(() => items.TryLast(x =>
            {
                trace.Add("predicate", x);
                var task = new ManualUniTask<bool>();
                pending.Add(x, task);
                return task.Task;
            }));

            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(2)]"), "item 4 must not run before item 2 completes");
            Assert.That(items.ItemsPulled, Is.EqualTo(1));

            pending[2].SetResult(true);
            Assert.That(probe.IsPending, Is.True, "must keep searching after first match");
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(2), predicate(4)]"));
            Assert.That(items.ItemsPulled, Is.EqualTo(2));

            pending[4].SetResult(true);
            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(2), predicate(4), predicate(5)]"));
            Assert.That(items.ItemsPulled, Is.EqualTo(3));

            pending[5].SetResult(false);

            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(4)));
            Assert.That(items.EnumerationCount, Is.EqualTo(1));
            Assert.That(items.ItemsPulled, Is.EqualTo(3));
            Assert.That(items.IsDisposed, Is.True);
            Assert.That(pending[2].AwaitCount, Is.EqualTo(1));
            Assert.That(pending[4].AwaitCount, Is.EqualTo(1));
            Assert.That(pending[5].AwaitCount, Is.EqualTo(1));

            // Task source + async predicate
            var asyncItems = new CountingEnumerable<int>(5, 10, 15, 20);
            var source = new ManualUniTask<IEnumerable<int>>();
            var asyncTrace = new Trace();
            var asyncPending = new Dictionary<int, ManualUniTask<bool>>();

            var asyncProbe = UniTaskProbe.Observe(() => source.Task.TryLast(x =>
            {
                asyncTrace.Add("predicate", x);
                var task = new ManualUniTask<bool>();
                asyncPending.Add(x, task);
                return task.Task;
            }));

            Assert.That(asyncProbe.IsPending, Is.True);
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(0));

            source.SetResult(asyncItems);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(5)]"));
            asyncPending[5].SetResult(true);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(5), predicate(10)]"));
            asyncPending[10].SetResult(true);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(5), predicate(10), predicate(15)]"));
            asyncPending[15].SetResult(true);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(5), predicate(10), predicate(15), predicate(20)]"));
            asyncPending[20].SetResult(false);

            Expect.Equal(asyncProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(15)));
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(asyncItems.ItemsPulled, Is.EqualTo(4));
            Assert.That(asyncItems.IsDisposed, Is.True);
            Assert.That(source.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void TryLast_UniTask_AsyncPredicate_FaultOrCancelAtItem_PropagatesStopsAndDisposes()
        {
            var boom = new InvalidOperationException("tryLast predicate fault");
            var faultItems = new CountingEnumerable<int>(1, 2, 3);
            var faultTrace = new Trace();
            var faultPending = new Dictionary<int, ManualUniTask<bool>>();

            var faultProbe = UniTaskProbe.Observe(() => faultItems.TryLast(x =>
            {
                faultTrace.Add("predicate", x);
                var task = new ManualUniTask<bool>();
                faultPending.Add(x, task);
                return task.Task;
            }));

            faultPending[1].SetResult(true);
            faultPending[2].SetException(boom);

            Expect.Equal(faultProbe.Outcome, Outcome<Maybe<int>>.Faulted(boom));
            Assert.That(faultTrace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            Assert.That(faultItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(faultItems.IsDisposed, Is.True);

            var token = CancelTokens.Create("tryLast item cancel");
            var cancelItems = new CountingEnumerable<int>(1, 2, 3);
            var cancelTrace = new Trace();
            var cancelPending = new Dictionary<int, ManualUniTask<bool>>();

            var cancelProbe = UniTaskProbe.Observe(() => cancelItems.TryLast(x =>
            {
                cancelTrace.Add("predicate", x);
                var task = new ManualUniTask<bool>();
                cancelPending.Add(x, task);
                return task.Task;
            }));

            cancelPending[1].SetResult(true);
            cancelPending[2].SetCanceled(token);

            Expect.Equal(cancelProbe.Outcome, Outcome<Maybe<int>>.Canceled(token));
            Assert.That(cancelTrace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            Assert.That(cancelItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(cancelItems.IsDisposed, Is.True);
        }

        [Test]
        public void TryLast_UniTask_NullArguments_ReturnFaultedTaskWithExpectedParamNameAndMessage()
        {
            IEnumerable<int> nullSource = null;
            Func<int, bool> nullSyncPred = null;
            Func<int, UniTask<bool>> nullAsyncPred = null;
            Func<int, bool> syncPred = x => x > 0;
            Func<int, UniTask<bool>> asyncPred = x => ManualUniTask<bool>.Completed(x > 0);
            IEnumerable<int> valid = new[] { 1, 2, 3 };

            AssertFaultedArgNull(UniTaskProbe.Observe(() => nullSource.TryLast(asyncPred)), "source", null);
            AssertFaultedArgNull(UniTaskProbe.Observe(() => valid.TryLast(nullAsyncPred)), "predicateAsync", null);

            // Replaces dead legacy test TryLastAsync_FromAsyncSource_ThrowsArgumentNullException_WhenSourceIsNull
            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<int>>.Completed(null).TryLast()), "asyncSource", "The awaited sequence was null.");
            var pendingNull = new ManualUniTask<IEnumerable<int>>();
            var pendingProbe = UniTaskProbe.Observe(() => pendingNull.Task.TryLast());
            Assert.That(pendingProbe.IsPending, Is.True);
            pendingNull.SetResult(null);
            AssertFaultedArgNull(pendingProbe, "asyncSource", "The awaited sequence was null.");

            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<int>>.Completed(null).TryLast(syncPred)), "asyncSource", "The awaited sequence was null.");
            // Replaces dead legacy test TryLastAsync_FromAsyncSource_WithPredicate_ThrowsArgumentNullException_WhenPredicateIsNull
            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<int>>.Completed(valid).TryLast(nullSyncPred)), "predicate", null);

            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<int>>.Completed(null).TryLast(asyncPred)), "asyncSource", "The awaited sequence was null.");
            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<int>>.Completed(valid).TryLast(nullAsyncPred)), "predicateAsync", null);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void TryLast_Awaitable_AsyncSourceNoPredicate_SyncEqualsAsync()
        {
            AwaitableEquivalence.Inputs<IEnumerable<int>, Maybe<int>>(
                "TryLast(Awaitable<IEnumerable<int>>)",
                IntSequences,
                s => s.TryLast(),
                s => s.TryLast());

            AwaitableEquivalence.Inputs<IEnumerable<string>, Maybe<string>>(
                "TryLast(Awaitable<IEnumerable<string>>)",
                StringSequences,
                s => s.TryLast(),
                s => s.TryLast());
        }

        [Test]
        public void TryLast_Awaitable_WithPredicate_SyncEqualsAsync()
        {
            AwaitableEquivalence.Sequence<IEnumerable<int>, int, bool, Maybe<int>>(
                "TryLast(predicate)",
                PredicateIntSequences,
                x => x % 2 == 0,
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p));

            AwaitableEquivalence.Sequence<IEnumerable<string>, string, bool, Maybe<string>>(
                "TryLast(predicate, null match X4)",
                new IEnumerable<string>[] { new string[] { "a", null }, new string[] { null, "a" } },
                s => true,
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p),
                (s, p) => s.TryLast(p));
        }

        [Test]
        public void TryLast_Awaitable_AsyncSourceNoPredicate_EnumeratesOnceAndDisposes()
        {
            var items = new CountingEnumerable<int>(10, 20, 30);
            var source = new ManualAwaitable<IEnumerable<int>>();

            var probe = AwaitableProbe.Observe(() => source.Task.TryLast());
            Assert.That(probe.IsPending, Is.True);
            Assert.That(items.EnumerationCount, Is.EqualTo(0));

            source.SetResult(items);

            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(30)));
            Assert.That(items.EnumerationCount, Is.EqualTo(1));
            Assert.That(items.ItemsPulled, Is.EqualTo(3));
            Assert.That(items.IsDisposed, Is.True);
        }

        [Test]
        public void TryLast_Awaitable_AsyncSourceSyncPredicate_EnumeratesOnceAndDisposes()
        {
            // Completed task source + sync predicate
            var completedItems = new CountingEnumerable<int>(2, 3, 4, 5, 6, 7);
            var completedTrace = new Trace();
            var completedProbe = AwaitableProbe.Observe(() =>
                ManualAwaitable<IEnumerable<int>>.Completed(completedItems).TryLast(x =>
                {
                    completedTrace.Add("predicate", x);
                    return x % 2 == 0;
                }));

            Expect.Equal(completedProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(6)));
            Assert.That(completedTrace.ToString(), Is.EqualTo("[predicate(2), predicate(3), predicate(4), predicate(5), predicate(6), predicate(7)]"));
            Assert.That(completedItems.EnumerationCount, Is.EqualTo(1), "Awaitable twin of H22: sequence must be enumerated once");
            Assert.That(completedItems.ItemsPulled, Is.EqualTo(6));
            Assert.That(completedItems.IsDisposed, Is.True);

            // Pending task source + sync predicate
            var pendingItems = new CountingEnumerable<int>(5, 10, 15, 20);
            var source = new ManualAwaitable<IEnumerable<int>>();
            var pendingTrace = new Trace();
            var pendingProbe = AwaitableProbe.Observe(() => source.Task.TryLast(x =>
            {
                pendingTrace.Add("predicate", x);
                return x % 2 == 0;
            }));

            Assert.That(pendingProbe.IsPending, Is.True);
            Assert.That(pendingItems.EnumerationCount, Is.EqualTo(0));
            Assert.That(pendingTrace.Count, Is.EqualTo(0));

            source.SetResult(pendingItems);

            Expect.Equal(pendingProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(20)));
            Assert.That(pendingTrace.ToString(), Is.EqualTo("[predicate(5), predicate(10), predicate(15), predicate(20)]"));
            Assert.That(pendingItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(pendingItems.ItemsPulled, Is.EqualTo(4));
            Assert.That(pendingItems.IsDisposed, Is.True);

            // Throwing sync predicate still disposes enumerator
            var boom = new InvalidOperationException("tryLast sync predicate boom");
            var faultItems = new CountingEnumerable<int>(1, 2, 3);
            var faultSource = new ManualAwaitable<IEnumerable<int>>();
            var faultProbe = AwaitableProbe.Observe(() => faultSource.Task.TryLast(x =>
            {
                if (x == 2) throw boom;
                return true;
            }));
            faultSource.SetResult(faultItems);

            Expect.Equal(faultProbe.Outcome, Outcome<Maybe<int>>.Faulted(boom));
            Assert.That(faultItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(faultItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(faultItems.IsDisposed, Is.True);
        }

        [Test]
        public void TryLast_Awaitable_AsyncPredicate_AwaitsOneItemAtATime_EvaluatesAll_AndDisposes()
        {
            // Value source + async predicate
            var items = new CountingEnumerable<int>(2, 4, 5);
            var trace = new Trace();
            var pending = new Dictionary<int, ManualAwaitable<bool>>();

            var probe = AwaitableProbe.Observe(() => items.TryLast(x =>
            {
                trace.Add("predicate", x);
                var task = new ManualAwaitable<bool>();
                pending.Add(x, task);
                return task.Task;
            }));

            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(2)]"), "item 4 must not run before item 2 completes");
            Assert.That(items.ItemsPulled, Is.EqualTo(1));

            pending[2].SetResult(true);
            Assert.That(probe.IsPending, Is.True, "must keep searching after first match");
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(2), predicate(4)]"));
            Assert.That(items.ItemsPulled, Is.EqualTo(2));

            pending[4].SetResult(true);
            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(2), predicate(4), predicate(5)]"));
            Assert.That(items.ItemsPulled, Is.EqualTo(3));

            pending[5].SetResult(false);

            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(4)));
            Assert.That(items.EnumerationCount, Is.EqualTo(1));
            Assert.That(items.ItemsPulled, Is.EqualTo(3));
            Assert.That(items.IsDisposed, Is.True);

            // Task source + async predicate
            var asyncItems = new CountingEnumerable<int>(5, 10, 15, 20);
            var source = new ManualAwaitable<IEnumerable<int>>();
            var asyncTrace = new Trace();
            var asyncPending = new Dictionary<int, ManualAwaitable<bool>>();

            var asyncProbe = AwaitableProbe.Observe(() => source.Task.TryLast(x =>
            {
                asyncTrace.Add("predicate", x);
                var task = new ManualAwaitable<bool>();
                asyncPending.Add(x, task);
                return task.Task;
            }));

            Assert.That(asyncProbe.IsPending, Is.True);
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(0));

            source.SetResult(asyncItems);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(5)]"));
            asyncPending[5].SetResult(true);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(5), predicate(10)]"));
            asyncPending[10].SetResult(true);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(5), predicate(10), predicate(15)]"));
            asyncPending[15].SetResult(true);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(5), predicate(10), predicate(15), predicate(20)]"));
            asyncPending[20].SetResult(false);

            Expect.Equal(asyncProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(15)));
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(asyncItems.ItemsPulled, Is.EqualTo(4));
            Assert.That(asyncItems.IsDisposed, Is.True);
        }

        [Test]
        public void TryLast_Awaitable_AsyncPredicate_FaultOrCancelAtItem_PropagatesStopsAndDisposes()
        {
            var boom = new InvalidOperationException("tryLast predicate fault");
            var faultItems = new CountingEnumerable<int>(1, 2, 3);
            var faultTrace = new Trace();
            var faultPending = new Dictionary<int, ManualAwaitable<bool>>();

            var faultProbe = AwaitableProbe.Observe(() => faultItems.TryLast(x =>
            {
                faultTrace.Add("predicate", x);
                var task = new ManualAwaitable<bool>();
                faultPending.Add(x, task);
                return task.Task;
            }));

            faultPending[1].SetResult(true);
            faultPending[2].SetException(boom);

            Expect.Equal(faultProbe.Outcome, Outcome<Maybe<int>>.Faulted(boom));
            Assert.That(faultTrace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            Assert.That(faultItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(faultItems.IsDisposed, Is.True);

            var token = CancelTokens.Create("tryLast item cancel awaitable");
            var cancelItems = new CountingEnumerable<int>(1, 2, 3);
            var cancelTrace = new Trace();
            var cancelPending = new Dictionary<int, ManualAwaitable<bool>>();

            var cancelProbe = AwaitableProbe.Observe(() => cancelItems.TryLast(x =>
            {
                cancelTrace.Add("predicate", x);
                var task = new ManualAwaitable<bool>();
                cancelPending.Add(x, task);
                return task.Task;
            }));

            cancelPending[1].SetResult(true);
            cancelPending[2].SetCanceled(token);

            Expect.Equal(cancelProbe.Outcome, Outcome<Maybe<int>>.Canceled(token));
            Assert.That(cancelTrace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            Assert.That(cancelItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(cancelItems.IsDisposed, Is.True);
        }

        [Test]
        public void TryLast_Awaitable_NullArguments_ReturnFaultedTaskWithExpectedParamNameAndMessage()
        {
            IEnumerable<int> nullSource = null;
            Func<int, bool> nullSyncPred = null;
            Func<int, Awaitable<bool>> nullAsyncPred = null;
            Func<int, bool> syncPred = x => x > 0;
            Func<int, Awaitable<bool>> asyncPred = x => ManualAwaitable<bool>.Completed(x > 0);
            IEnumerable<int> valid = new[] { 1, 2, 3 };

            AssertFaultedArgNull(AwaitableProbe.Observe(() => nullSource.TryLast(asyncPred)), "source", null);
            AssertFaultedArgNull(AwaitableProbe.Observe(() => valid.TryLast(nullAsyncPred)), "predicateAwaitable", null);

            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<int>>.Completed(null).TryLast()), "asyncSource", "The awaited sequence was null.");
            var pendingNull = new ManualAwaitable<IEnumerable<int>>();
            var pendingProbe = AwaitableProbe.Observe(() => pendingNull.Task.TryLast());
            Assert.That(pendingProbe.IsPending, Is.True);
            pendingNull.SetResult(null);
            AssertFaultedArgNull(pendingProbe, "asyncSource", "The awaited sequence was null.");

            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<int>>.Completed(null).TryLast(syncPred)), "asyncSource", "The awaited sequence was null.");
            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<int>>.Completed(valid).TryLast(nullSyncPred)), "predicate", null);

            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<int>>.Completed(null).TryLast(asyncPred)), "asyncSource", "The awaited sequence was null.");
            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<int>>.Completed(valid).TryLast(nullAsyncPred)), "predicateAwaitable", null);
        }
#endif

#if NOPE_UNITASK || NOPE_AWAITABLE
        private static void AssertFaultedArgNull(Probe<Maybe<int>> probe, string expectedParam, string expectedMessagePrefix)
        {
            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(probe.Outcome.Exception, Is.TypeOf<ArgumentNullException>());
            var error = (ArgumentNullException)probe.Outcome.Exception;
            Assert.That(error.ParamName, Is.EqualTo(expectedParam));
            if (expectedMessagePrefix != null)
            {
                Assert.That(error.Message, Does.StartWith(expectedMessagePrefix));
            }
        }
#endif
    }
}
