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
    /// MaybeEnumerableExtensions.TryFirst (docs/testing/behavior-contract.md, sections 7 and 8 X4/X6).
    /// Covers both synchronous overloads and all 4 asynchronous overloads in both UniTask and Awaitable flavors,
    /// replacing legacy Maybe_Enumerable_TryFirst_Tests (including its 2 dead UniTask tests).
    /// </summary>
    public sealed class TryFirstTests
    {
        private static readonly IEnumerable<int>[] IntSequences =
        {
            Array.Empty<int>(),
            new[] { 10 },
            new[] { 0, 20 },
            new[] { 10, 20, 30 },
        };

        private static readonly IEnumerable<string>[] StringSequences =
        {
            Array.Empty<string>(),
            new[] { "first", "second" },
            new string[] { null, "after" },
        };

        private static readonly IEnumerable<int>[] PredicateIntSequences =
        {
            Array.Empty<int>(),
            new[] { 5 },
            new[] { 15 },
            new[] { 5, 8, 13, 21 },
            new[] { 20, 30, 40 },
            new[] { 1, 2, 3 },
        };

        // ---- Synchronous ---------------------------------------------------------------------------

        [Test]
        public void TryFirst_NoPredicate_ReadsOnlyFirstItemAndDisposesEnumerator()
        {
            var ints = new CountingEnumerable<int>(10, 20, 30);
            var firstInt = ints.TryFirst();
            Expect.Equal(firstInt, Maybe<int>.From(10));
            Assert.That(ints.EnumerationCount, Is.EqualTo(1));
            Assert.That(ints.ItemsPulled, Is.EqualTo(1), "G07: TryFirst() must pull only the first item");
            Assert.That(ints.IsDisposed, Is.True);

            var singleZero = new CountingEnumerable<int>(0);
            Expect.Equal(singleZero.TryFirst(), Maybe<int>.From(0));
            Assert.That(singleZero.EnumerationCount, Is.EqualTo(1));
            Assert.That(singleZero.ItemsPulled, Is.EqualTo(1));
            Assert.That(singleZero.IsDisposed, Is.True);

            var strings = new CountingEnumerable<string>("alpha", "beta");
            Expect.Equal(strings.TryFirst(), Maybe<string>.From("alpha"));
            Assert.That(strings.EnumerationCount, Is.EqualTo(1));
            Assert.That(strings.ItemsPulled, Is.EqualTo(1));
            Assert.That(strings.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_NoPredicate_EmptySequence_ReturnsNoneAndDisposesEnumerator()
        {
            var emptyInts = new CountingEnumerable<int>();
            var intResult = emptyInts.TryFirst();
            Expect.Equal(intResult, Maybe<int>.None);
            Assert.Throws<InvalidOperationException>(() => { var _ = intResult.Value; });
            Assert.That(emptyInts.EnumerationCount, Is.EqualTo(1));
            Assert.That(emptyInts.ItemsPulled, Is.EqualTo(0));
            Assert.That(emptyInts.IsDisposed, Is.True);

            var emptyStrings = new CountingEnumerable<string>();
            Expect.Equal(emptyStrings.TryFirst(), Maybe<string>.None);
            Assert.That(emptyStrings.EnumerationCount, Is.EqualTo(1));
            Assert.That(emptyStrings.ItemsPulled, Is.EqualTo(0));
            Assert.That(emptyStrings.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_WithPredicate_StopsAtFirstMatchAndInvokesPredicateOncePerVisitedItem()
        {
            var ints = new CountingEnumerable<int>(5, 8, 13, 21);
            var trace = new Trace();

            var match = ints.TryFirst(x =>
            {
                trace.Add("predicate", x);
                return x > 10;
            });

            Expect.Equal(match, Maybe<int>.From(13));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(5), predicate(8), predicate(13)]"), "G03: must stop at first match");
            Assert.That(ints.EnumerationCount, Is.EqualTo(1));
            Assert.That(ints.ItemsPulled, Is.EqualTo(3));
            Assert.That(ints.IsDisposed, Is.True);

            var firstMatch = new CountingEnumerable<int>(10, 20, 30);
            var firstTrace = new Trace();
            Expect.Equal(firstMatch.TryFirst(x =>
            {
                firstTrace.Add("predicate", x);
                return x >= 10;
            }), Maybe<int>.From(10));
            Assert.That(firstTrace.ToString(), Is.EqualTo("[predicate(10)]"));
            Assert.That(firstMatch.ItemsPulled, Is.EqualTo(1));
            Assert.That(firstMatch.IsDisposed, Is.True);

            var strings = new CountingEnumerable<string>("a", "bb", "ccc");
            Expect.Equal(strings.TryFirst(s => s.Length > 1), Maybe<string>.From("bb"));
            Assert.That(strings.ItemsPulled, Is.EqualTo(2));
            Assert.That(strings.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_WithPredicate_EmptyOrNoMatch_ReturnsNoneAndDisposesEnumerator()
        {
            var empty = new CountingEnumerable<int>();
            var emptyTrace = new Trace();
            var emptyResult = empty.TryFirst(x =>
            {
                emptyTrace.Add("predicate", x);
                return true;
            });
            Expect.Equal(emptyResult, Maybe<int>.None);
            Assert.That(emptyTrace.Count, Is.EqualTo(0));
            Assert.That(empty.EnumerationCount, Is.EqualTo(1));
            Assert.That(empty.ItemsPulled, Is.EqualTo(0));
            Assert.That(empty.IsDisposed, Is.True);

            var noMatch = new CountingEnumerable<int>(5, 8, 13, 21);
            var trace = new Trace();
            var result = noMatch.TryFirst(x =>
            {
                trace.Add("predicate", x);
                return x > 100;
            });
            Expect.Equal(result, Maybe<int>.None);
            Assert.Throws<InvalidOperationException>(() => { var _ = result.Value; });
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(5), predicate(8), predicate(13), predicate(21)]"));
            Assert.That(noMatch.EnumerationCount, Is.EqualTo(1));
            Assert.That(noMatch.ItemsPulled, Is.EqualTo(4));
            Assert.That(noMatch.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_NullItems_ProduceNone_AndNullMatchStopsSearch_X4_Issue62()
        {
            var firstIsNull = new CountingEnumerable<string>(null, "a");
            Expect.Equal(firstIsNull.TryFirst(), Maybe<string>.None);
            Assert.That(firstIsNull.ItemsPulled, Is.EqualTo(1));
            Assert.That(firstIsNull.IsDisposed, Is.True);

            var nullMatches = new CountingEnumerable<string>("a", null, "b");
            var trace = new Trace();
            var result = nullMatches.TryFirst(s =>
            {
                trace.Add("predicate", s);
                return s == null || s == "b";
            });
            Expect.Equal(result, Maybe<string>.None, "X4 (#62): matching null item becomes None and stops search");
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(\"a\"), predicate(null)]"));
            Assert.That(nullMatches.ItemsPulled, Is.EqualTo(2));
            Assert.That(nullMatches.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_NullArguments_ThrowArgumentNullExceptionEagerlyWithParamName()
        {
            IEnumerable<int> nullSource = null;
            Func<int, bool> nullPredicate = null;

            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.TryFirst()).ParamName, Is.EqualTo("source"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.TryFirst(x => true)).ParamName, Is.EqualTo("source"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new[] { 1, 2 }.TryFirst(nullPredicate)).ParamName, Is.EqualTo("predicate"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.TryFirst(nullPredicate)).ParamName, Is.EqualTo("source"));
        }

        [Test]
        public void TryFirst_PredicateThrows_PropagatesSameExceptionAndDisposesEnumerator()
        {
            var boom = new InvalidOperationException("tryFirst boom");
            var sequence = new CountingEnumerable<int>(1, 2, 3);
            var trace = new Trace();

            var thrown = Assert.Throws<InvalidOperationException>(() => sequence.TryFirst(x =>
            {
                trace.Add("predicate", x);
                if (x == 2) throw boom;
                return false;
            }));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            Assert.That(sequence.ItemsPulled, Is.EqualTo(2));
            Assert.That(sequence.IsDisposed, Is.True);
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void TryFirst_UniTask_AsyncSourceNoPredicate_SyncEqualsAsync()
        {
            UniTaskEquivalence.Inputs<IEnumerable<int>, Maybe<int>>(
                "TryFirst(UniTask<IEnumerable<int>>)",
                IntSequences,
                s => s.TryFirst(),
                s => s.TryFirst());

            UniTaskEquivalence.Inputs<IEnumerable<string>, Maybe<string>>(
                "TryFirst(UniTask<IEnumerable<string>>)",
                StringSequences,
                s => s.TryFirst(),
                s => s.TryFirst());
        }

        [Test]
        public void TryFirst_UniTask_WithPredicate_SyncEqualsAsync()
        {
            UniTaskEquivalence.Sequence<IEnumerable<int>, int, bool, Maybe<int>>(
                "TryFirst(predicate)",
                PredicateIntSequences,
                x => x > 10,
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p));

            UniTaskEquivalence.Sequence<IEnumerable<string>, string, bool, Maybe<string>>(
                "TryFirst(predicate, null match X4)",
                new IEnumerable<string>[] { new string[] { "a", null, "b" } },
                s => s == null || s == "b",
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p));
        }

        [Test]
        public void TryFirst_UniTask_AsyncSourceNoPredicate_PullsOnlyFirstItemAndDisposes()
        {
            var items = new CountingEnumerable<int>(100, 200, 300);
            var source = new ManualUniTask<IEnumerable<int>>();

            var probe = UniTaskProbe.Observe(() => source.Task.TryFirst());
            Assert.That(probe.IsPending, Is.True);
            Assert.That(items.EnumerationCount, Is.EqualTo(0));

            source.SetResult(items);

            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));
            Assert.That(items.EnumerationCount, Is.EqualTo(1));
            Assert.That(items.ItemsPulled, Is.EqualTo(1));
            Assert.That(items.IsDisposed, Is.True);
            Assert.That(source.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void TryFirst_UniTask_AsyncSourceSyncPredicate_StopsAtFirstMatchAndDisposes()
        {
            // Completed task source + sync predicate
            var completedItems = new CountingEnumerable<int>(5, 8, 13, 21);
            var completedTrace = new Trace();
            var completedProbe = UniTaskProbe.Observe(() =>
                ManualUniTask<IEnumerable<int>>.Completed(completedItems).TryFirst(x =>
                {
                    completedTrace.Add("predicate", x);
                    return x > 10;
                }));

            Expect.Equal(completedProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(13)));
            Assert.That(completedTrace.ToString(), Is.EqualTo("[predicate(5), predicate(8), predicate(13)]"));
            Assert.That(completedItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(completedItems.ItemsPulled, Is.EqualTo(3));
            Assert.That(completedItems.IsDisposed, Is.True, "H21: enumerator must be disposed");

            // Pending task source + sync predicate
            var pendingItems = new CountingEnumerable<int>(50, 75, 100);
            var source = new ManualUniTask<IEnumerable<int>>();
            var pendingTrace = new Trace();
            var pendingProbe = UniTaskProbe.Observe(() => source.Task.TryFirst(x =>
            {
                pendingTrace.Add("predicate", x);
                return x > 60;
            }));

            Assert.That(pendingProbe.IsPending, Is.True);
            Assert.That(pendingItems.EnumerationCount, Is.EqualTo(0));
            Assert.That(pendingTrace.Count, Is.EqualTo(0));

            source.SetResult(pendingItems);

            Expect.Equal(pendingProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(75)));
            Assert.That(pendingTrace.ToString(), Is.EqualTo("[predicate(50), predicate(75)]"));
            Assert.That(pendingItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(pendingItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(pendingItems.IsDisposed, Is.True);
            Assert.That(source.AwaitCount, Is.EqualTo(1));

            // Throwing sync predicate still disposes enumerator
            var boom = new InvalidOperationException("tryFirst sync predicate boom");
            var faultItems = new CountingEnumerable<int>(1, 2, 3);
            var faultSource = new ManualUniTask<IEnumerable<int>>();
            var faultProbe = UniTaskProbe.Observe(() => faultSource.Task.TryFirst(x =>
            {
                if (x == 2) throw boom;
                return false;
            }));
            faultSource.SetResult(faultItems);

            Expect.Equal(faultProbe.Outcome, Outcome<Maybe<int>>.Faulted(boom));
            Assert.That(faultItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(faultItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(faultItems.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_UniTask_AsyncPredicate_AwaitsOneItemAtATime_StopsAtFirstMatch_AndDisposes()
        {
            // Value source + async predicate
            var items = new CountingEnumerable<int>(10, 20, 30);
            var trace = new Trace();
            var pending = new Dictionary<int, ManualUniTask<bool>>();

            var probe = UniTaskProbe.Observe(() => items.TryFirst(x =>
            {
                trace.Add("predicate", x);
                var task = new ManualUniTask<bool>();
                pending.Add(x, task);
                return task.Task;
            }));

            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(10)]"), "item 20 must not run before item 10 completes");
            Assert.That(items.ItemsPulled, Is.EqualTo(1));

            pending[10].SetResult(false);
            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(10), predicate(20)]"), "item 30 must not run before item 20 completes");
            Assert.That(items.ItemsPulled, Is.EqualTo(2));

            pending[20].SetResult(true);

            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(20)));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(10), predicate(20)]"), "G05: predicate runs once per item and stops at match");
            Assert.That(items.EnumerationCount, Is.EqualTo(1));
            Assert.That(items.ItemsPulled, Is.EqualTo(2));
            Assert.That(items.IsDisposed, Is.True);
            Assert.That(pending[10].AwaitCount, Is.EqualTo(1));
            Assert.That(pending[20].AwaitCount, Is.EqualTo(1));

            // Task source + async predicate
            var asyncItems = new CountingEnumerable<int>(50, 75, 100);
            var source = new ManualUniTask<IEnumerable<int>>();
            var asyncTrace = new Trace();
            var asyncPending = new Dictionary<int, ManualUniTask<bool>>();

            var asyncProbe = UniTaskProbe.Observe(() => source.Task.TryFirst(x =>
            {
                asyncTrace.Add("predicate", x);
                var task = new ManualUniTask<bool>();
                asyncPending.Add(x, task);
                return task.Task;
            }));

            Assert.That(asyncProbe.IsPending, Is.True);
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(0));

            source.SetResult(asyncItems);
            Assert.That(asyncProbe.IsPending, Is.True);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(50)]"));

            asyncPending[50].SetResult(false);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(50), predicate(75)]"));

            asyncPending[75].SetResult(true);

            Expect.Equal(asyncProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(75)));
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(asyncItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(asyncItems.IsDisposed, Is.True);
            Assert.That(source.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void TryFirst_UniTask_AsyncPredicate_FaultOrCancelAtItem_PropagatesStopsAndDisposes()
        {
            var boom = new InvalidOperationException("predicate fault");
            var faultItems = new CountingEnumerable<int>(1, 2, 3);
            var faultTrace = new Trace();
            var faultPending = new Dictionary<int, ManualUniTask<bool>>();

            var faultProbe = UniTaskProbe.Observe(() => faultItems.TryFirst(x =>
            {
                faultTrace.Add("predicate", x);
                var task = new ManualUniTask<bool>();
                faultPending.Add(x, task);
                return task.Task;
            }));

            faultPending[1].SetResult(false);
            faultPending[2].SetException(boom);

            Expect.Equal(faultProbe.Outcome, Outcome<Maybe<int>>.Faulted(boom));
            Assert.That(faultTrace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            Assert.That(faultItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(faultItems.IsDisposed, Is.True);

            var token = CancelTokens.Create("tryFirst item cancel");
            var cancelItems = new CountingEnumerable<int>(1, 2, 3);
            var cancelTrace = new Trace();
            var cancelPending = new Dictionary<int, ManualUniTask<bool>>();

            var cancelProbe = UniTaskProbe.Observe(() => cancelItems.TryFirst(x =>
            {
                cancelTrace.Add("predicate", x);
                var task = new ManualUniTask<bool>();
                cancelPending.Add(x, task);
                return task.Task;
            }));

            cancelPending[1].SetResult(false);
            cancelPending[2].SetCanceled(token);

            Expect.Equal(cancelProbe.Outcome, Outcome<Maybe<int>>.Canceled(token));
            Assert.That(cancelTrace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            Assert.That(cancelItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(cancelItems.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_UniTask_NullArguments_ReturnFaultedTaskWithExpectedParamNameAndMessage()
        {
            IEnumerable<int> nullSource = null;
            Func<int, bool> nullSyncPred = null;
            Func<int, UniTask<bool>> nullAsyncPred = null;
            Func<int, bool> syncPred = x => x > 0;
            Func<int, UniTask<bool>> asyncPred = x => ManualUniTask<bool>.Completed(x > 0);
            IEnumerable<int> valid = new[] { 1, 2, 3 };

            AssertFaultedArgNull(UniTaskProbe.Observe(() => nullSource.TryFirst(asyncPred)), "source", null);
            AssertFaultedArgNull(UniTaskProbe.Observe(() => valid.TryFirst(nullAsyncPred)), "predicateAsync", null);

            // Replaces dead legacy test TryFirstAsync_FromAsyncSource_ThrowsArgumentNullException_WhenSourceIsNull
            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<int>>.Completed(null).TryFirst()), "asyncSource", "The awaited sequence was null.");
            var pendingNull = new ManualUniTask<IEnumerable<int>>();
            var pendingProbe = UniTaskProbe.Observe(() => pendingNull.Task.TryFirst());
            Assert.That(pendingProbe.IsPending, Is.True);
            pendingNull.SetResult(null);
            AssertFaultedArgNull(pendingProbe, "asyncSource", "The awaited sequence was null.");

            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<int>>.Completed(null).TryFirst(syncPred)), "asyncSource", "The awaited sequence was null.");
            // Replaces dead legacy test TryFirstAsync_FromAsyncSource_WithPredicate_ThrowsArgumentNullException_WhenPredicateIsNull
            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<int>>.Completed(valid).TryFirst(nullSyncPred)), "predicate", null);

            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<int>>.Completed(null).TryFirst(asyncPred)), "asyncSource", "The awaited sequence was null.");
            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<int>>.Completed(valid).TryFirst(nullAsyncPred)), "predicateAsync", null);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void TryFirst_Awaitable_AsyncSourceNoPredicate_SyncEqualsAsync()
        {
            AwaitableEquivalence.Inputs<IEnumerable<int>, Maybe<int>>(
                "TryFirst(Awaitable<IEnumerable<int>>)",
                IntSequences,
                s => s.TryFirst(),
                s => s.TryFirst());

            AwaitableEquivalence.Inputs<IEnumerable<string>, Maybe<string>>(
                "TryFirst(Awaitable<IEnumerable<string>>)",
                StringSequences,
                s => s.TryFirst(),
                s => s.TryFirst());
        }

        [Test]
        public void TryFirst_Awaitable_WithPredicate_SyncEqualsAsync()
        {
            AwaitableEquivalence.Sequence<IEnumerable<int>, int, bool, Maybe<int>>(
                "TryFirst(predicate)",
                PredicateIntSequences,
                x => x > 10,
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p));

            AwaitableEquivalence.Sequence<IEnumerable<string>, string, bool, Maybe<string>>(
                "TryFirst(predicate, null match X4)",
                new IEnumerable<string>[] { new string[] { "a", null, "b" } },
                s => s == null || s == "b",
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p),
                (s, p) => s.TryFirst(p));
        }

        [Test]
        public void TryFirst_Awaitable_AsyncSourceNoPredicate_PullsOnlyFirstItemAndDisposes()
        {
            var items = new CountingEnumerable<int>(100, 200, 300);
            var source = new ManualAwaitable<IEnumerable<int>>();

            var probe = AwaitableProbe.Observe(() => source.Task.TryFirst());
            Assert.That(probe.IsPending, Is.True);
            Assert.That(items.EnumerationCount, Is.EqualTo(0));

            source.SetResult(items);

            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));
            Assert.That(items.EnumerationCount, Is.EqualTo(1));
            Assert.That(items.ItemsPulled, Is.EqualTo(1));
            Assert.That(items.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_Awaitable_AsyncSourceSyncPredicate_StopsAtFirstMatchAndDisposes()
        {
            // Completed task source + sync predicate
            var completedItems = new CountingEnumerable<int>(5, 8, 13, 21);
            var completedTrace = new Trace();
            var completedProbe = AwaitableProbe.Observe(() =>
                ManualAwaitable<IEnumerable<int>>.Completed(completedItems).TryFirst(x =>
                {
                    completedTrace.Add("predicate", x);
                    return x > 10;
                }));

            Expect.Equal(completedProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(13)));
            Assert.That(completedTrace.ToString(), Is.EqualTo("[predicate(5), predicate(8), predicate(13)]"));
            Assert.That(completedItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(completedItems.ItemsPulled, Is.EqualTo(3));
            Assert.That(completedItems.IsDisposed, Is.True, "Awaitable twin of H21: enumerator must be disposed");

            // Pending task source + sync predicate
            var pendingItems = new CountingEnumerable<int>(50, 75, 100);
            var source = new ManualAwaitable<IEnumerable<int>>();
            var pendingTrace = new Trace();
            var pendingProbe = AwaitableProbe.Observe(() => source.Task.TryFirst(x =>
            {
                pendingTrace.Add("predicate", x);
                return x > 60;
            }));

            Assert.That(pendingProbe.IsPending, Is.True);
            Assert.That(pendingItems.EnumerationCount, Is.EqualTo(0));
            Assert.That(pendingTrace.Count, Is.EqualTo(0));

            source.SetResult(pendingItems);

            Expect.Equal(pendingProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(75)));
            Assert.That(pendingTrace.ToString(), Is.EqualTo("[predicate(50), predicate(75)]"));
            Assert.That(pendingItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(pendingItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(pendingItems.IsDisposed, Is.True);

            // Throwing sync predicate still disposes enumerator
            var boom = new InvalidOperationException("tryFirst sync predicate boom");
            var faultItems = new CountingEnumerable<int>(1, 2, 3);
            var faultSource = new ManualAwaitable<IEnumerable<int>>();
            var faultProbe = AwaitableProbe.Observe(() => faultSource.Task.TryFirst(x =>
            {
                if (x == 2) throw boom;
                return false;
            }));
            faultSource.SetResult(faultItems);

            Expect.Equal(faultProbe.Outcome, Outcome<Maybe<int>>.Faulted(boom));
            Assert.That(faultItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(faultItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(faultItems.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_Awaitable_AsyncPredicate_AwaitsOneItemAtATime_StopsAtFirstMatch_AndDisposes()
        {
            // Value source + async predicate
            var items = new CountingEnumerable<int>(10, 20, 30);
            var trace = new Trace();
            var pending = new Dictionary<int, ManualAwaitable<bool>>();

            var probe = AwaitableProbe.Observe(() => items.TryFirst(x =>
            {
                trace.Add("predicate", x);
                var task = new ManualAwaitable<bool>();
                pending.Add(x, task);
                return task.Task;
            }));

            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(10)]"), "item 20 must not run before item 10 completes");
            Assert.That(items.ItemsPulled, Is.EqualTo(1));

            pending[10].SetResult(false);
            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(10), predicate(20)]"), "item 30 must not run before item 20 completes");
            Assert.That(items.ItemsPulled, Is.EqualTo(2));

            pending[20].SetResult(true);

            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(20)));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(10), predicate(20)]"), "Awaitable twin of G05: predicate runs once per item and stops at match");
            Assert.That(items.EnumerationCount, Is.EqualTo(1));
            Assert.That(items.ItemsPulled, Is.EqualTo(2));
            Assert.That(items.IsDisposed, Is.True);

            // Task source + async predicate
            var asyncItems = new CountingEnumerable<int>(50, 75, 100);
            var source = new ManualAwaitable<IEnumerable<int>>();
            var asyncTrace = new Trace();
            var asyncPending = new Dictionary<int, ManualAwaitable<bool>>();

            var asyncProbe = AwaitableProbe.Observe(() => source.Task.TryFirst(x =>
            {
                asyncTrace.Add("predicate", x);
                var task = new ManualAwaitable<bool>();
                asyncPending.Add(x, task);
                return task.Task;
            }));

            Assert.That(asyncProbe.IsPending, Is.True);
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(0));

            source.SetResult(asyncItems);
            Assert.That(asyncProbe.IsPending, Is.True);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(50)]"));

            asyncPending[50].SetResult(false);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[predicate(50), predicate(75)]"));

            asyncPending[75].SetResult(true);

            Expect.Equal(asyncProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(75)));
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(asyncItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(asyncItems.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_Awaitable_AsyncPredicate_FaultOrCancelAtItem_PropagatesStopsAndDisposes()
        {
            var boom = new InvalidOperationException("predicate fault");
            var faultItems = new CountingEnumerable<int>(1, 2, 3);
            var faultTrace = new Trace();
            var faultPending = new Dictionary<int, ManualAwaitable<bool>>();

            var faultProbe = AwaitableProbe.Observe(() => faultItems.TryFirst(x =>
            {
                faultTrace.Add("predicate", x);
                var task = new ManualAwaitable<bool>();
                faultPending.Add(x, task);
                return task.Task;
            }));

            faultPending[1].SetResult(false);
            faultPending[2].SetException(boom);

            Expect.Equal(faultProbe.Outcome, Outcome<Maybe<int>>.Faulted(boom));
            Assert.That(faultTrace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            Assert.That(faultItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(faultItems.IsDisposed, Is.True);

            var token = CancelTokens.Create("tryFirst item cancel awaitable");
            var cancelItems = new CountingEnumerable<int>(1, 2, 3);
            var cancelTrace = new Trace();
            var cancelPending = new Dictionary<int, ManualAwaitable<bool>>();

            var cancelProbe = AwaitableProbe.Observe(() => cancelItems.TryFirst(x =>
            {
                cancelTrace.Add("predicate", x);
                var task = new ManualAwaitable<bool>();
                cancelPending.Add(x, task);
                return task.Task;
            }));

            cancelPending[1].SetResult(false);
            cancelPending[2].SetCanceled(token);

            Expect.Equal(cancelProbe.Outcome, Outcome<Maybe<int>>.Canceled(token));
            Assert.That(cancelTrace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            Assert.That(cancelItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(cancelItems.IsDisposed, Is.True);
        }

        [Test]
        public void TryFirst_Awaitable_NullArguments_ReturnFaultedTaskWithExpectedParamNameAndMessage()
        {
            IEnumerable<int> nullSource = null;
            Func<int, bool> nullSyncPred = null;
            Func<int, Awaitable<bool>> nullAsyncPred = null;
            Func<int, bool> syncPred = x => x > 0;
            Func<int, Awaitable<bool>> asyncPred = x => ManualAwaitable<bool>.Completed(x > 0);
            IEnumerable<int> valid = new[] { 1, 2, 3 };

            AssertFaultedArgNull(AwaitableProbe.Observe(() => nullSource.TryFirst(asyncPred)), "source", null);
            AssertFaultedArgNull(AwaitableProbe.Observe(() => valid.TryFirst(nullAsyncPred)), "predicateAwaitable", null);

            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<int>>.Completed(null).TryFirst()), "asyncSource", "The awaited sequence was null.");
            var pendingNull = new ManualAwaitable<IEnumerable<int>>();
            var pendingProbe = AwaitableProbe.Observe(() => pendingNull.Task.TryFirst());
            Assert.That(pendingProbe.IsPending, Is.True);
            pendingNull.SetResult(null);
            AssertFaultedArgNull(pendingProbe, "asyncSource", "The awaited sequence was null.");

            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<int>>.Completed(null).TryFirst(syncPred)), "asyncSource", "The awaited sequence was null.");
            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<int>>.Completed(valid).TryFirst(nullSyncPred)), "predicate", null);

            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<int>>.Completed(null).TryFirst(asyncPred)), "asyncSource", "The awaited sequence was null.");
            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<int>>.Completed(valid).TryFirst(nullAsyncPred)), "predicateAwaitable", null);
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
