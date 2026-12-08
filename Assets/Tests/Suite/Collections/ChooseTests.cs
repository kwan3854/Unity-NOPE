using System;
using System.Collections.Generic;
using System.Linq;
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
    /// MaybeEnumerableExtensions.Choose (docs/testing/behavior-contract.md, sections 7 and 8 X5/X6).
    /// Covers both synchronous overloads and all 4 asynchronous overloads in both UniTask and Awaitable flavors,
    /// replacing legacy Maybe_IEnumerable_Choose_Tests.
    /// </summary>
    public sealed class ChooseTests
    {
        private static readonly IEnumerable<Maybe<int>>[] IntMaybeSequences =
        {
            Array.Empty<Maybe<int>>(),
            new[] { Maybe<int>.None, Maybe<int>.None },
            new Maybe<int>[] { 0 },
            new Maybe<int>[] { 1, Maybe<int>.None, 3, Maybe<int>.None, 5 },
        };

        private static readonly IEnumerable<Maybe<string>>[] StringMaybeSequences =
        {
            Array.Empty<Maybe<string>>(),
            new Maybe<string>[] { "a", Maybe<string>.None, "b" },
        };

        // ---- Synchronous ---------------------------------------------------------------------------

        [Test]
        public void Choose_NoSelector_YieldsValuesInOrderSkippingNoneAndDisposes()
        {
            var mixed = new CountingEnumerable<Maybe<int>>(1, Maybe<int>.None, 3, Maybe<int>.None, 5);
            CollectionAssert.AreEqual(new[] { 1, 3, 5 }, mixed.Choose().ToArray());
            Assert.That(mixed.EnumerationCount, Is.EqualTo(1));
            Assert.That(mixed.ItemsPulled, Is.EqualTo(5));
            Assert.That(mixed.IsDisposed, Is.True);

            var empty = new CountingEnumerable<Maybe<int>>();
            CollectionAssert.AreEqual(Array.Empty<int>(), empty.Choose().ToArray());
            Assert.That(empty.EnumerationCount, Is.EqualTo(1));
            Assert.That(empty.ItemsPulled, Is.EqualTo(0));
            Assert.That(empty.IsDisposed, Is.True);

            var allNone = new CountingEnumerable<Maybe<int>>(Maybe<int>.None, Maybe<int>.None);
            CollectionAssert.AreEqual(Array.Empty<int>(), allNone.Choose().ToArray());
            Assert.That(allNone.ItemsPulled, Is.EqualTo(2));
            Assert.That(allNone.IsDisposed, Is.True);

            CollectionAssert.AreEqual(new[] { 0 }, new Maybe<int>[] { 0 }.Choose().ToArray());
            CollectionAssert.AreEqual(new[] { "a", "b" }, new Maybe<string>[] { "a", Maybe<string>.None, "b" }.Choose().ToArray());
        }

        [Test]
        public void Choose_WithSelector_TransformsOnlyValuesInOrderAndInvokesSelectorOncePerValue()
        {
            var source = new CountingEnumerable<Maybe<int>>(2, Maybe<int>.None, 4, 6, Maybe<int>.None);
            var trace = new Trace();

            var result = source.Choose(x =>
            {
                trace.Add("selector", x);
                return x * 10;
            }).ToArray();

            CollectionAssert.AreEqual(new[] { 20, 40, 60 }, result);
            Assert.That(trace.ToString(), Is.EqualTo("[selector(2), selector(4), selector(6)]"));
            Assert.That(source.EnumerationCount, Is.EqualTo(1));
            Assert.That(source.ItemsPulled, Is.EqualTo(5));
            Assert.That(source.IsDisposed, Is.True);

            var allNoneTrace = new Trace();
            CollectionAssert.AreEqual(
                Array.Empty<int>(),
                new[] { Maybe<int>.None, Maybe<int>.None }.Choose(x =>
                {
                    allNoneTrace.Add("selector", x);
                    return x;
                }).ToArray());
            Assert.That(allNoneTrace.Count, Is.EqualTo(0));

            // Choose(selector) yields TResult directly, so a selector returning null yields null.
            CollectionAssert.AreEqual(
                new string[] { "a", null },
                new Maybe<string>[] { "a", Maybe<string>.None, "b" }.Choose(s => s == "b" ? null : s).ToArray());
        }

        [Test]
        public void Choose_IsLazy_ValidatesEagerly_ReEnumeratesOnSecondPass_X5_Issue61()
        {
            // Argument validation is eager at the call since 1.4.2 (#61).
            IEnumerable<Maybe<int>> nullSource = null;
            Func<int, int> nullSelector = null;

            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.Choose()).ParamName, Is.EqualTo("source"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.Choose(x => x * 2)).ParamName, Is.EqualTo("source"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new Maybe<int>[] { 1 }.Choose(nullSelector)).ParamName, Is.EqualTo("selector"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.Choose(nullSelector)).ParamName, Is.EqualTo("source"));

            // Enumeration stays lazy (X5, #61 / #62): nothing is pulled before enumeration.
            var noSelectorSource = new CountingEnumerable<Maybe<int>>(1, Maybe<int>.None, 3);
            var lazyNoSelector = noSelectorSource.Choose();
            Assert.That(noSelectorSource.EnumerationCount, Is.EqualTo(0), "Choose() must not enumerate before iteration");
            Assert.That(noSelectorSource.ItemsPulled, Is.EqualTo(0));

            using (var partial = lazyNoSelector.GetEnumerator())
            {
                Assert.That(partial.MoveNext(), Is.True);
                Assert.That(partial.Current, Is.EqualTo(1));
                Assert.That(noSelectorSource.ItemsPulled, Is.EqualTo(1));
            }
            Assert.That(noSelectorSource.IsDisposed, Is.True);

            CollectionAssert.AreEqual(new[] { 1, 3 }, lazyNoSelector.ToArray());
            Assert.That(noSelectorSource.EnumerationCount, Is.EqualTo(2));
            Assert.That(noSelectorSource.IsDisposed, Is.True);

            var selectorSource = new CountingEnumerable<Maybe<int>>(1, Maybe<int>.None, 3);
            var trace = new Trace();
            var lazyWithSelector = selectorSource.Choose(x =>
            {
                trace.Add("selector", x);
                return x * 10;
            });

            Assert.That(selectorSource.EnumerationCount, Is.EqualTo(0), "Choose(selector) must not enumerate before iteration");
            Assert.That(trace.Count, Is.EqualTo(0), "selector must not run before iteration");

            CollectionAssert.AreEqual(new[] { 10, 30 }, lazyWithSelector.ToArray());
            Assert.That(trace.ToString(), Is.EqualTo("[selector(1), selector(3)]"));
            Assert.That(selectorSource.EnumerationCount, Is.EqualTo(1));
            Assert.That(selectorSource.IsDisposed, Is.True);

            CollectionAssert.AreEqual(new[] { 10, 30 }, lazyWithSelector.ToArray());
            Assert.That(trace.ToString(), Is.EqualTo("[selector(1), selector(3), selector(1), selector(3)]"), "second enumeration re-runs selector");
            Assert.That(selectorSource.EnumerationCount, Is.EqualTo(2));
            Assert.That(selectorSource.IsDisposed, Is.True);
        }

        [Test]
        public void Choose_SelectorThrows_PropagatesSameExceptionStopsAndDisposesEnumerator()
        {
            var boom = new InvalidOperationException("choose boom");
            var source = new CountingEnumerable<Maybe<int>>(1, Maybe<int>.None, 2, 3);
            var trace = new Trace();

            var lazy = source.Choose(x =>
            {
                trace.Add("selector", x);
                if (x == 2) throw boom;
                return x * 10;
            });

            Assert.That(source.EnumerationCount, Is.EqualTo(0));

            var thrown = Assert.Throws<InvalidOperationException>(() => lazy.ToArray());
            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(1), selector(2)]"));
            Assert.That(source.ItemsPulled, Is.EqualTo(3));
            Assert.That(source.IsDisposed, Is.True);
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void Choose_UniTask_AsyncSourceNoSelector_SyncEqualsAsync()
        {
            UniTaskEquivalence.Inputs<IEnumerable<Maybe<int>>, IEnumerable<int>>(
                "Choose(UniTask<IEnumerable<Maybe<int>>>)",
                IntMaybeSequences,
                s => s.Choose().ToList(),
                s => s.Choose());

            UniTaskEquivalence.Inputs<IEnumerable<Maybe<string>>, IEnumerable<string>>(
                "Choose(UniTask<IEnumerable<Maybe<string>>>)",
                StringMaybeSequences,
                s => s.Choose().ToList(),
                s => s.Choose());
        }

        [Test]
        public void Choose_UniTask_WithSelector_SyncEqualsAsync()
        {
            UniTaskEquivalence.Sequence<IEnumerable<Maybe<int>>, int, int, IEnumerable<int>>(
                "Choose(selector)",
                IntMaybeSequences,
                x => x * 10 + 1,
                (s, f) => s.Choose(f).ToList(),
                (s, f) => s.Choose(f),
                (s, f) => s.Choose(f),
                (s, f) => s.Choose(f));
        }

        [Test]
        public void Choose_UniTask_IsEagerAndMaterializesList_X5_Issue61()
        {
            // (source, asyncSelector)
            var s1 = new CountingEnumerable<Maybe<int>>(1, Maybe<int>.None, 3);
            var calls1 = 0;
            var p1 = UniTaskProbe.Observe(() => s1.Choose(x =>
            {
                calls1++;
                return ManualUniTask<int>.Completed(x + 100);
            }));
            Assert.That(p1.Outcome.Value, Is.InstanceOf<List<int>>());
            Assert.That(calls1, Is.EqualTo(2));
            Assert.That(s1.EnumerationCount, Is.EqualTo(1));
            Assert.That(s1.IsDisposed, Is.True);
            CollectionAssert.AreEqual(new[] { 101, 103 }, p1.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { 101, 103 }, p1.Outcome.Value.ToArray());
            Assert.That(calls1, Is.EqualTo(2));
            Assert.That(s1.EnumerationCount, Is.EqualTo(1));

            // (asyncSource)
            var s2 = new CountingEnumerable<Maybe<int>>(10, Maybe<int>.None, 20);
            var p2 = UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<Maybe<int>>>.Completed(s2).Choose());
            Assert.That(p2.Outcome.Value, Is.InstanceOf<List<int>>());
            Assert.That(s2.EnumerationCount, Is.EqualTo(1));
            Assert.That(s2.IsDisposed, Is.True);
            CollectionAssert.AreEqual(new[] { 10, 20 }, p2.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { 10, 20 }, p2.Outcome.Value.ToArray());
            Assert.That(s2.EnumerationCount, Is.EqualTo(1));

            // (asyncSource, syncSelector)
            var s3 = new CountingEnumerable<Maybe<int>>(5, Maybe<int>.None, 15);
            var calls3 = 0;
            var p3 = UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<Maybe<int>>>.Completed(s3).Choose(x =>
            {
                calls3++;
                return "Value: " + x;
            }));
            Assert.That(p3.Outcome.Value, Is.InstanceOf<List<string>>());
            Assert.That(calls3, Is.EqualTo(2));
            CollectionAssert.AreEqual(new[] { "Value: 5", "Value: 15" }, p3.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { "Value: 5", "Value: 15" }, p3.Outcome.Value.ToArray());
            Assert.That(calls3, Is.EqualTo(2));
            Assert.That(s3.EnumerationCount, Is.EqualTo(1));
            Assert.That(s3.IsDisposed, Is.True);

            // (asyncSource, asyncSelector)
            var s4 = new CountingEnumerable<Maybe<int>>(7, Maybe<int>.None, 14);
            var calls4 = 0;
            var p4 = UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<Maybe<int>>>.Completed(s4).Choose(x =>
            {
                calls4++;
                return ManualUniTask<int>.Completed(x * x);
            }));
            Assert.That(p4.Outcome.Value, Is.InstanceOf<List<int>>());
            Assert.That(calls4, Is.EqualTo(2));
            CollectionAssert.AreEqual(new[] { 49, 196 }, p4.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { 49, 196 }, p4.Outcome.Value.ToArray());
            Assert.That(calls4, Is.EqualTo(2));
            Assert.That(s4.EnumerationCount, Is.EqualTo(1));
            Assert.That(s4.IsDisposed, Is.True);
        }

        [Test]
        public void Choose_UniTask_AsyncSelector_AwaitsOneItemAtATimeInOrder_AndDisposes()
        {
            // Value source + async selector
            var items = new CountingEnumerable<Maybe<int>>(1, Maybe<int>.None, 2, 3);
            var trace = new Trace();
            var pending = new Dictionary<int, ManualUniTask<int>>();

            var probe = UniTaskProbe.Observe(() => items.Choose(x =>
            {
                trace.Add("selector", x);
                var task = new ManualUniTask<int>();
                pending.Add(x, task);
                return task.Task;
            }));

            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[selector(1)]"), "item 2 must not start before item 1 completes");
            Assert.That(items.ItemsPulled, Is.EqualTo(1));

            pending[1].SetResult(10);
            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[selector(1), selector(2)]"), "None skipped and item 3 not started yet");
            Assert.That(items.ItemsPulled, Is.EqualTo(3));

            pending[2].SetResult(20);
            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[selector(1), selector(2), selector(3)]"));

            pending[3].SetResult(30);

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, probe.Outcome.Value.ToArray());
            Assert.That(items.EnumerationCount, Is.EqualTo(1));
            Assert.That(items.ItemsPulled, Is.EqualTo(4));
            Assert.That(items.IsDisposed, Is.True);
            Assert.That(pending[1].AwaitCount, Is.EqualTo(1));
            Assert.That(pending[2].AwaitCount, Is.EqualTo(1));
            Assert.That(pending[3].AwaitCount, Is.EqualTo(1));

            // Task source + async selector
            var asyncItems = new CountingEnumerable<Maybe<int>>(10, Maybe<int>.None, 20);
            var source = new ManualUniTask<IEnumerable<Maybe<int>>>();
            var asyncTrace = new Trace();
            var asyncPending = new Dictionary<int, ManualUniTask<int>>();

            var asyncProbe = UniTaskProbe.Observe(() => source.Task.Choose(x =>
            {
                asyncTrace.Add("selector", x);
                var task = new ManualUniTask<int>();
                asyncPending.Add(x, task);
                return task.Task;
            }));

            Assert.That(asyncProbe.IsPending, Is.True);
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(0));

            source.SetResult(asyncItems);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[selector(10)]"));

            asyncPending[10].SetResult(100);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[selector(10), selector(20)]"));

            asyncPending[20].SetResult(200);

            Assert.That(asyncProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            CollectionAssert.AreEqual(new[] { 100, 200 }, asyncProbe.Outcome.Value.ToArray());
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(asyncItems.IsDisposed, Is.True);
            Assert.That(source.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Choose_UniTask_AsyncSelector_FaultOrCancelAtItem_PropagatesStopsAndDisposes()
        {
            var boom = new InvalidOperationException("choose selector fault");
            var faultItems = new CountingEnumerable<Maybe<int>>(1, 2, 3);
            var faultTrace = new Trace();
            var faultPending = new Dictionary<int, ManualUniTask<int>>();

            var faultProbe = UniTaskProbe.Observe(() => faultItems.Choose(x =>
            {
                faultTrace.Add("selector", x);
                var task = new ManualUniTask<int>();
                faultPending.Add(x, task);
                return task.Task;
            }));

            faultPending[1].SetResult(10);
            faultPending[2].SetException(boom);

            Expect.Equal(faultProbe.Outcome, Outcome<IEnumerable<int>>.Faulted(boom));
            Assert.That(faultTrace.ToString(), Is.EqualTo("[selector(1), selector(2)]"));
            Assert.That(faultItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(faultItems.IsDisposed, Is.True);

            var token = CancelTokens.Create("choose item cancel");
            var cancelItems = new CountingEnumerable<Maybe<int>>(1, 2, 3);
            var cancelTrace = new Trace();
            var cancelPending = new Dictionary<int, ManualUniTask<int>>();

            var cancelProbe = UniTaskProbe.Observe(() => cancelItems.Choose(x =>
            {
                cancelTrace.Add("selector", x);
                var task = new ManualUniTask<int>();
                cancelPending.Add(x, task);
                return task.Task;
            }));

            cancelPending[1].SetResult(10);
            cancelPending[2].SetCanceled(token);

            Expect.Equal(cancelProbe.Outcome, Outcome<IEnumerable<int>>.Canceled(token));
            Assert.That(cancelTrace.ToString(), Is.EqualTo("[selector(1), selector(2)]"));
            Assert.That(cancelItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(cancelItems.IsDisposed, Is.True);
        }

        [Test]
        public void Choose_UniTask_NullArguments_ReturnFaultedTaskWithExpectedParamNameAndMessage()
        {
            IEnumerable<Maybe<int>> nullSource = null;
            Func<int, int> nullSyncSelector = null;
            Func<int, UniTask<int>> nullAsyncSelector = null;
            Func<int, int> syncSelector = x => x * 2;
            Func<int, UniTask<int>> asyncSelector = x => ManualUniTask<int>.Completed(x * 2);
            IEnumerable<Maybe<int>> valid = new Maybe<int>[] { 1, Maybe<int>.None, 2 };

            AssertFaultedArgNull(UniTaskProbe.Observe(() => nullSource.Choose(asyncSelector)), "source", null);
            AssertFaultedArgNull(UniTaskProbe.Observe(() => valid.Choose(nullAsyncSelector)), "selectorAsync", null);

            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<Maybe<int>>>.Completed(null).Choose()), "asyncSource", "The awaited sequence was null.");
            var pendingNull = new ManualUniTask<IEnumerable<Maybe<int>>>();
            var pendingProbe = UniTaskProbe.Observe(() => pendingNull.Task.Choose());
            Assert.That(pendingProbe.IsPending, Is.True);
            pendingNull.SetResult(null);
            AssertFaultedArgNull(pendingProbe, "asyncSource", "The awaited sequence was null.");

            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<Maybe<int>>>.Completed(null).Choose(syncSelector)), "asyncSource", "The awaited sequence was null.");
            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<Maybe<int>>>.Completed(valid).Choose(nullSyncSelector)), "selector", null);

            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<Maybe<int>>>.Completed(null).Choose(asyncSelector)), "asyncSource", "The awaited sequence was null.");
            AssertFaultedArgNull(UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<Maybe<int>>>.Completed(valid).Choose(nullAsyncSelector)), "selectorAsync", null);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Choose_Awaitable_AsyncSourceNoSelector_SyncEqualsAsync()
        {
            AwaitableEquivalence.Inputs<IEnumerable<Maybe<int>>, IEnumerable<int>>(
                "Choose(Awaitable<IEnumerable<Maybe<int>>>)",
                IntMaybeSequences,
                s => s.Choose().ToList(),
                s => s.Choose());

            AwaitableEquivalence.Inputs<IEnumerable<Maybe<string>>, IEnumerable<string>>(
                "Choose(Awaitable<IEnumerable<Maybe<string>>>)",
                StringMaybeSequences,
                s => s.Choose().ToList(),
                s => s.Choose());
        }

        [Test]
        public void Choose_Awaitable_WithSelector_SyncEqualsAsync()
        {
            AwaitableEquivalence.Sequence<IEnumerable<Maybe<int>>, int, int, IEnumerable<int>>(
                "Choose(selector)",
                IntMaybeSequences,
                x => x * 10 + 1,
                (s, f) => s.Choose(f).ToList(),
                (s, f) => s.Choose(f),
                (s, f) => s.Choose(f),
                (s, f) => s.Choose(f));
        }

        [Test]
        public void Choose_Awaitable_IsEagerAndMaterializesList_X5_Issue61()
        {
            // (source, asyncSelector)
            var s1 = new CountingEnumerable<Maybe<int>>(1, Maybe<int>.None, 3);
            var calls1 = 0;
            var p1 = AwaitableProbe.Observe(() => s1.Choose(x =>
            {
                calls1++;
                return ManualAwaitable<int>.Completed(x + 100);
            }));
            Assert.That(p1.Outcome.Value, Is.InstanceOf<List<int>>());
            Assert.That(calls1, Is.EqualTo(2));
            Assert.That(s1.EnumerationCount, Is.EqualTo(1));
            Assert.That(s1.IsDisposed, Is.True);
            CollectionAssert.AreEqual(new[] { 101, 103 }, p1.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { 101, 103 }, p1.Outcome.Value.ToArray());
            Assert.That(calls1, Is.EqualTo(2));
            Assert.That(s1.EnumerationCount, Is.EqualTo(1));

            // (asyncSource)
            var s2 = new CountingEnumerable<Maybe<int>>(10, Maybe<int>.None, 20);
            var p2 = AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<Maybe<int>>>.Completed(s2).Choose());
            Assert.That(p2.Outcome.Value, Is.InstanceOf<List<int>>());
            Assert.That(s2.EnumerationCount, Is.EqualTo(1));
            Assert.That(s2.IsDisposed, Is.True);
            CollectionAssert.AreEqual(new[] { 10, 20 }, p2.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { 10, 20 }, p2.Outcome.Value.ToArray());
            Assert.That(s2.EnumerationCount, Is.EqualTo(1));

            // (asyncSource, syncSelector)
            var s3 = new CountingEnumerable<Maybe<int>>(5, Maybe<int>.None, 15);
            var calls3 = 0;
            var p3 = AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<Maybe<int>>>.Completed(s3).Choose(x =>
            {
                calls3++;
                return "Value: " + x;
            }));
            Assert.That(p3.Outcome.Value, Is.InstanceOf<List<string>>());
            Assert.That(calls3, Is.EqualTo(2));
            CollectionAssert.AreEqual(new[] { "Value: 5", "Value: 15" }, p3.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { "Value: 5", "Value: 15" }, p3.Outcome.Value.ToArray());
            Assert.That(calls3, Is.EqualTo(2));
            Assert.That(s3.EnumerationCount, Is.EqualTo(1));
            Assert.That(s3.IsDisposed, Is.True);

            // (asyncSource, asyncSelector)
            var s4 = new CountingEnumerable<Maybe<int>>(7, Maybe<int>.None, 14);
            var calls4 = 0;
            var p4 = AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<Maybe<int>>>.Completed(s4).Choose(x =>
            {
                calls4++;
                return ManualAwaitable<int>.Completed(x * x);
            }));
            Assert.That(p4.Outcome.Value, Is.InstanceOf<List<int>>());
            Assert.That(calls4, Is.EqualTo(2));
            CollectionAssert.AreEqual(new[] { 49, 196 }, p4.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { 49, 196 }, p4.Outcome.Value.ToArray());
            Assert.That(calls4, Is.EqualTo(2));
            Assert.That(s4.EnumerationCount, Is.EqualTo(1));
            Assert.That(s4.IsDisposed, Is.True);
        }

        [Test]
        public void Choose_Awaitable_AsyncSelector_AwaitsOneItemAtATimeInOrder_AndDisposes()
        {
            // Value source + async selector
            var items = new CountingEnumerable<Maybe<int>>(1, Maybe<int>.None, 2, 3);
            var trace = new Trace();
            var pending = new Dictionary<int, ManualAwaitable<int>>();

            var probe = AwaitableProbe.Observe(() => items.Choose(x =>
            {
                trace.Add("selector", x);
                var task = new ManualAwaitable<int>();
                pending.Add(x, task);
                return task.Task;
            }));

            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[selector(1)]"), "item 2 must not start before item 1 completes");
            Assert.That(items.ItemsPulled, Is.EqualTo(1));

            pending[1].SetResult(10);
            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[selector(1), selector(2)]"), "None skipped and item 3 not started yet");
            Assert.That(items.ItemsPulled, Is.EqualTo(3));

            pending[2].SetResult(20);
            Assert.That(probe.IsPending, Is.True);
            Assert.That(trace.ToString(), Is.EqualTo("[selector(1), selector(2), selector(3)]"));

            pending[3].SetResult(30);

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, probe.Outcome.Value.ToArray());
            Assert.That(items.EnumerationCount, Is.EqualTo(1));
            Assert.That(items.ItemsPulled, Is.EqualTo(4));
            Assert.That(items.IsDisposed, Is.True);

            // Task source + async selector
            var asyncItems = new CountingEnumerable<Maybe<int>>(10, Maybe<int>.None, 20);
            var source = new ManualAwaitable<IEnumerable<Maybe<int>>>();
            var asyncTrace = new Trace();
            var asyncPending = new Dictionary<int, ManualAwaitable<int>>();

            var asyncProbe = AwaitableProbe.Observe(() => source.Task.Choose(x =>
            {
                asyncTrace.Add("selector", x);
                var task = new ManualAwaitable<int>();
                asyncPending.Add(x, task);
                return task.Task;
            }));

            Assert.That(asyncProbe.IsPending, Is.True);
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(0));

            source.SetResult(asyncItems);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[selector(10)]"));

            asyncPending[10].SetResult(100);
            Assert.That(asyncTrace.ToString(), Is.EqualTo("[selector(10), selector(20)]"));

            asyncPending[20].SetResult(200);

            Assert.That(asyncProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            CollectionAssert.AreEqual(new[] { 100, 200 }, asyncProbe.Outcome.Value.ToArray());
            Assert.That(asyncItems.EnumerationCount, Is.EqualTo(1));
            Assert.That(asyncItems.IsDisposed, Is.True);
        }

        [Test]
        public void Choose_Awaitable_AsyncSelector_FaultOrCancelAtItem_PropagatesStopsAndDisposes()
        {
            var boom = new InvalidOperationException("choose selector fault");
            var faultItems = new CountingEnumerable<Maybe<int>>(1, 2, 3);
            var faultTrace = new Trace();
            var faultPending = new Dictionary<int, ManualAwaitable<int>>();

            var faultProbe = AwaitableProbe.Observe(() => faultItems.Choose(x =>
            {
                faultTrace.Add("selector", x);
                var task = new ManualAwaitable<int>();
                faultPending.Add(x, task);
                return task.Task;
            }));

            faultPending[1].SetResult(10);
            faultPending[2].SetException(boom);

            Expect.Equal(faultProbe.Outcome, Outcome<IEnumerable<int>>.Faulted(boom));
            Assert.That(faultTrace.ToString(), Is.EqualTo("[selector(1), selector(2)]"));
            Assert.That(faultItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(faultItems.IsDisposed, Is.True);

            var token = CancelTokens.Create("choose item cancel awaitable");
            var cancelItems = new CountingEnumerable<Maybe<int>>(1, 2, 3);
            var cancelTrace = new Trace();
            var cancelPending = new Dictionary<int, ManualAwaitable<int>>();

            var cancelProbe = AwaitableProbe.Observe(() => cancelItems.Choose(x =>
            {
                cancelTrace.Add("selector", x);
                var task = new ManualAwaitable<int>();
                cancelPending.Add(x, task);
                return task.Task;
            }));

            cancelPending[1].SetResult(10);
            cancelPending[2].SetCanceled(token);

            Expect.Equal(cancelProbe.Outcome, Outcome<IEnumerable<int>>.Canceled(token));
            Assert.That(cancelTrace.ToString(), Is.EqualTo("[selector(1), selector(2)]"));
            Assert.That(cancelItems.ItemsPulled, Is.EqualTo(2));
            Assert.That(cancelItems.IsDisposed, Is.True);
        }

        [Test]
        public void Choose_Awaitable_NullArguments_ReturnFaultedTaskWithExpectedParamNameAndMessage()
        {
            IEnumerable<Maybe<int>> nullSource = null;
            Func<int, int> nullSyncSelector = null;
            Func<int, Awaitable<int>> nullAsyncSelector = null;
            Func<int, int> syncSelector = x => x * 2;
            Func<int, Awaitable<int>> asyncSelector = x => ManualAwaitable<int>.Completed(x * 2);
            IEnumerable<Maybe<int>> valid = new Maybe<int>[] { 1, Maybe<int>.None, 2 };

            AssertFaultedArgNull(AwaitableProbe.Observe(() => nullSource.Choose(asyncSelector)), "source", null);
            AssertFaultedArgNull(AwaitableProbe.Observe(() => valid.Choose(nullAsyncSelector)), "selectorAwaitable", null);

            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<Maybe<int>>>.Completed(null).Choose()), "asyncSource", "The awaited sequence was null.");
            var pendingNull = new ManualAwaitable<IEnumerable<Maybe<int>>>();
            var pendingProbe = AwaitableProbe.Observe(() => pendingNull.Task.Choose());
            Assert.That(pendingProbe.IsPending, Is.True);
            pendingNull.SetResult(null);
            AssertFaultedArgNull(pendingProbe, "asyncSource", "The awaited sequence was null.");

            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<Maybe<int>>>.Completed(null).Choose(syncSelector)), "asyncSource", "The awaited sequence was null.");
            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<Maybe<int>>>.Completed(valid).Choose(nullSyncSelector)), "selector", null);

            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<Maybe<int>>>.Completed(null).Choose(asyncSelector)), "asyncSource", "The awaited sequence was null.");
            AssertFaultedArgNull(AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<Maybe<int>>>.Completed(valid).Choose(nullAsyncSelector)), "selectorAwaitable", null);
        }
#endif

#if NOPE_UNITASK || NOPE_AWAITABLE
        private static void AssertFaultedArgNull(Probe<IEnumerable<int>> probe, string expectedParam, string expectedMessagePrefix)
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
