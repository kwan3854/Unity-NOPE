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
    /// Maybe.SelectMany (docs/testing/behavior-contract.md, sections 3, 6 and 8 X4).
    /// Covers the synchronous overload and all 7 asynchronous overloads in both UniTask and Awaitable flavors,
    /// replacing legacy Maybe_SelectMany_Tests.
    /// </summary>
    public sealed class SelectManyTests
    {
        private static readonly Maybe<int>[] IntReceivers =
        {
            Maybe<int>.From(10),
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
        public void SelectMany_WithValueAndBinderValue_InvokesBothOnceWithValueAndIntermediate()
        {
            var trace = new Trace();

            var mixed = Maybe<int>.From(10).SelectMany(
                x =>
                {
                    trace.Add("binder", x);
                    return Maybe<string>.From("A" + x);
                },
                (x, mid) =>
                {
                    trace.Add("selector", (x, mid));
                    return x + ":" + mid + "!";
                });

            Expect.Equal(mixed, Maybe<string>.From("10:A10!"));
            Assert.That(trace.ToString(), Is.EqualTo("[binder(10), selector((10, \"A10\"))]"));

            // Same-type T and TIntermediate: asymmetric combination ensures (value, intermediate) cannot
            // be confused with (default, intermediate), (intermediate, intermediate), or (intermediate, value).
            var sameTypeTrace = new Trace();
            var sameType = Maybe<int>.From(7).SelectMany(
                x =>
                {
                    sameTypeTrace.Add("binder", x);
                    return Maybe<int>.From(3);
                },
                (x, y) =>
                {
                    sameTypeTrace.Add("selector", (x, y));
                    return x * 100 + y;
                });

            Expect.Equal(sameType, Maybe<int>.From(703));
            Assert.That(sameTypeTrace.ToString(), Is.EqualTo("[binder(7), selector((7, 3))]"));
        }

        [Test]
        public void SelectMany_WithValueAndBinderNone_ReturnsNoneAndDoesNotInvokeResultSelector()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).SelectMany(
                x =>
                {
                    trace.Add("binder", x);
                    return Maybe<string>.None;
                },
                (x, mid) =>
                {
                    trace.Add("selector", (x, mid));
                    return x + ":" + mid;
                });

            Expect.Equal(result, Maybe<string>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[binder(10)]"));
        }

        [Test]
        public void SelectMany_WithNone_ReturnsNoneAndDoesNotInvokeBinderOrResultSelector()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.SelectMany(
                x =>
                {
                    trace.Add("binder", x);
                    return Maybe<string>.From("never");
                },
                (x, mid) =>
                {
                    trace.Add("selector", (x, mid));
                    return x + ":" + mid;
                });

            Expect.Equal(result, Maybe<string>.None);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void SelectMany_ResultSelectorReturnsNull_ProducesNone_X4_Issue62()
        {
            var trace = new Trace();

            var fromRef = Maybe<int>.From(10).SelectMany(
                x =>
                {
                    trace.Add("binder", x);
                    return Maybe<string>.From("mid");
                },
                (x, mid) =>
                {
                    trace.Add("selector", (x, mid));
                    return (string)null;
                });

            Expect.Equal(fromRef, Maybe<string>.None);
            Assert.That(trace.ToString(), Is.EqualTo("[binder(10), selector((10, \"mid\"))]"));

            var fromNullable = Maybe<int>.From(10).SelectMany(_ => Maybe<int>.From(2), (x, y) => (int?)null);
            Expect.Equal(fromNullable, Maybe<int?>.None);
        }

        [Test]
        public void SelectMany_NullCallbacks_ThrowNullReferenceOnlyWhenInvoked()
        {
            Func<int, Maybe<string>> nullBinder = null;
            Func<int, string, string> nullSelector = null;

            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(10).SelectMany(nullBinder, (x, s) => s));
            Expect.Equal(Maybe<int>.None.SelectMany(nullBinder, (x, s) => s), Maybe<string>.None);

            Expect.Equal(Maybe<int>.None.SelectMany(x => Maybe<string>.From("m"), nullSelector), Maybe<string>.None);
            Expect.Equal(Maybe<int>.From(10).SelectMany(x => Maybe<string>.None, nullSelector), Maybe<string>.None);
            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(10).SelectMany(x => Maybe<string>.From("m"), nullSelector));
        }

        [Test]
        public void SelectMany_CallbackThrows_PropagatesSameExceptionInstance()
        {
            var binderBoom = new InvalidOperationException("binder boom");
            var binderTrace = new Trace();
            Func<int, Maybe<string>> throwingBinder = x =>
            {
                binderTrace.Add("binder", x);
                throw binderBoom;
            };

            var caughtBinder = Assert.Throws<InvalidOperationException>(() =>
                Maybe<int>.From(10).SelectMany(throwingBinder, (x, s) =>
                {
                    binderTrace.Add("selector", (x, s));
                    return s;
                }));
            Assert.That(caughtBinder, Is.SameAs(binderBoom));
            Assert.That(binderTrace.ToString(), Is.EqualTo("[binder(10)]"));

            var selectorBoom = new ArgumentException("selector boom");
            var selectorTrace = new Trace();
            Func<int, string, string> throwingSelector = (x, s) =>
            {
                selectorTrace.Add("selector", (x, s));
                throw selectorBoom;
            };

            var caughtSelector = Assert.Throws<ArgumentException>(() =>
                Maybe<int>.From(10).SelectMany(x =>
                {
                    selectorTrace.Add("binder", x);
                    return Maybe<string>.From("m");
                }, throwingSelector));
            Assert.That(caughtSelector, Is.SameAs(selectorBoom));
            Assert.That(selectorTrace.ToString(), Is.EqualTo("[binder(10), selector((10, \"m\"))]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void SelectMany_UniTask_SyncEqualsAsync_ForAllSevenOverloads()
        {
            UniTaskEquivalence.Chain<Maybe<int>, int, Maybe<string>, string, string, Maybe<string>>(
                "Maybe.SelectMany",
                IntReceivers,
                x => x > 0 ? Maybe<string>.From("m" + x) : Maybe<string>.None,
                (x, mid) => x + ":" + mid,
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s));
        }

        [Test]
        public void SelectMany_UniTask_SameTypeArguments_PassesValueAndIntermediateInOrder()
        {
            UniTaskEquivalence.Chain<Maybe<int>, int, Maybe<int>, int, int, Maybe<int>>(
                "Maybe.SelectMany (same-type args)",
                new[] { Maybe<int>.From(7), Maybe<int>.None },
                x => Maybe<int>.From(x + 20),
                (x, y) => x * 100 + y,
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s));
        }

        [Test]
        public void SelectMany_UniTask_ResultSelectorReturnsNull_ProducesNone_X4_Issue62()
        {
            UniTaskEquivalence.Chain<Maybe<string>, string, Maybe<string>, string, string, Maybe<string>>(
                "Maybe.SelectMany (null -> None)",
                StringReceivers,
                s => Maybe<string>.From("mid:" + s),
                (x, mid) => x == "to-null" ? null : x + "+" + mid,
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s));
        }

        [Test]
        public void SelectMany_UniTask_PendingReceiver_PendingBinder_PendingResultSelector_RunStrictlyInOrder()
        {
            var receiver = new ManualUniTask<Maybe<int>>();
            var binderTask = new ManualUniTask<Maybe<string>>();
            var selectorTask = new ManualUniTask<string>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => receiver.Task.SelectMany(
                x =>
                {
                    trace.Add("binder", x);
                    return binderTask.Task;
                },
                (x, mid) =>
                {
                    trace.Add("selector", (x, mid));
                    return selectorTask.Task;
                }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "binder ran before receiver completed");

            receiver.SetResult(Maybe<int>.From(40));

            Assert.That(probe.IsPending, Is.True, "completed before binder task");
            Assert.That(trace.ToString(), Is.EqualTo("[binder(40)]"), "resultSelector ran before binder completed");

            binderTask.SetResult(Maybe<string>.From("D40"));

            Assert.That(probe.IsPending, Is.True, "completed before resultSelector task");
            Assert.That(trace.ToString(), Is.EqualTo("[binder(40), selector((40, \"D40\"))]"));

            selectorTask.SetResult("D40%");

            Expect.Equal(probe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("D40%")));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
            Assert.That(receiver.AwaitCount, Is.EqualTo(1));
            Assert.That(binderTask.AwaitCount, Is.EqualTo(1));
            Assert.That(selectorTask.AwaitCount, Is.EqualTo(1));

            // Pending binder returning None must complete with None without invoking resultSelector.
            var binderNoneTask = new ManualUniTask<Maybe<string>>();
            var noneTrace = new Trace();
            var noneProbe = UniTaskProbe.Observe(() => Maybe<int>.From(40).SelectMany(
                x =>
                {
                    noneTrace.Add("binder", x);
                    return binderNoneTask.Task;
                },
                (x, mid) =>
                {
                    noneTrace.Add("selector", (x, mid));
                    return ManualUniTask<string>.Completed(x + mid);
                }));

            Assert.That(noneProbe.IsPending, Is.True);
            binderNoneTask.SetResult(Maybe<string>.None);

            Expect.Equal(noneProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
            Assert.That(noneTrace.ToString(), Is.EqualTo("[binder(40)]"));
            Assert.That(binderNoneTask.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void SelectMany_UniTask_NullCallbacks_FaultOnlyWhenInvoked()
        {
            Func<int, Maybe<string>> nullSyncBinder = null;
            Func<int, UniTask<Maybe<string>>> nullAsyncBinder = null;
            Func<int, string, string> nullSyncSelector = null;
            Func<int, string, UniTask<string>> nullAsyncSelector = null;
            Func<int, Maybe<string>> someSyncBinder = x => Maybe<string>.From("m");
            Func<int, Maybe<string>> noneSyncBinder = _ => Maybe<string>.None;
            Func<int, UniTask<Maybe<string>>> someAsyncBinder = x => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.From("m"));
            Func<int, UniTask<Maybe<string>>> noneAsyncBinder = _ => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.None);

            // Null binder on value faults; on None returns None.
            Assert.That(UniTaskProbe.Observe(() => Maybe<int>.From(1).SelectMany(nullAsyncBinder, (x, s) => s)).Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.SelectMany(nullAsyncBinder, (x, s) => s)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            Assert.That(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).SelectMany(nullSyncBinder, (x, s) => s)).Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).SelectMany(nullSyncBinder, (x, s) => s)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            // Null resultSelector faults only when binder produces a value.
            Assert.That(UniTaskProbe.Observe(() => Maybe<int>.From(1).SelectMany(someAsyncBinder, nullSyncSelector)).Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.From(1).SelectMany(noneAsyncBinder, nullSyncSelector)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            Assert.That(UniTaskProbe.Observe(() => Maybe<int>.From(1).SelectMany(someSyncBinder, nullAsyncSelector)).Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.From(1).SelectMany(noneSyncBinder, nullAsyncSelector)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            Assert.That(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).SelectMany(someAsyncBinder, nullAsyncSelector)).Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).SelectMany(noneAsyncBinder, nullAsyncSelector)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void SelectMany_Awaitable_SyncEqualsAsync_ForAllSevenOverloads()
        {
            AwaitableEquivalence.Chain<Maybe<int>, int, Maybe<string>, string, string, Maybe<string>>(
                "Maybe.SelectMany",
                IntReceivers,
                x => x > 0 ? Maybe<string>.From("m" + x) : Maybe<string>.None,
                (x, mid) => x + ":" + mid,
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s));
        }

        [Test]
        public void SelectMany_Awaitable_SameTypeArguments_PassesValueAndIntermediateInOrder()
        {
            AwaitableEquivalence.Chain<Maybe<int>, int, Maybe<int>, int, int, Maybe<int>>(
                "Maybe.SelectMany (same-type args)",
                new[] { Maybe<int>.From(7), Maybe<int>.None },
                x => Maybe<int>.From(x + 20),
                (x, y) => x * 100 + y,
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s));
        }

        [Test]
        public void SelectMany_Awaitable_ResultSelectorReturnsNull_ProducesNone_X4_Issue62()
        {
            AwaitableEquivalence.Chain<Maybe<string>, string, Maybe<string>, string, string, Maybe<string>>(
                "Maybe.SelectMany (null -> None)",
                StringReceivers,
                s => Maybe<string>.From("mid:" + s),
                (x, mid) => x == "to-null" ? null : x + "+" + mid,
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s),
                (m, b, s) => m.SelectMany(b, s));
        }

        [Test]
        public void SelectMany_Awaitable_PendingReceiver_PendingBinder_PendingResultSelector_RunStrictlyInOrder()
        {
            var receiver = new ManualAwaitable<Maybe<int>>();
            var binderTask = new ManualAwaitable<Maybe<string>>();
            var selectorTask = new ManualAwaitable<string>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => receiver.Task.SelectMany(
                x =>
                {
                    trace.Add("binder", x);
                    return binderTask.Task;
                },
                (x, mid) =>
                {
                    trace.Add("selector", (x, mid));
                    return selectorTask.Task;
                }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "binder ran before receiver completed");

            receiver.SetResult(Maybe<int>.From(40));

            Assert.That(probe.IsPending, Is.True, "completed before binder task");
            Assert.That(trace.ToString(), Is.EqualTo("[binder(40)]"), "resultSelector ran before binder completed");

            binderTask.SetResult(Maybe<string>.From("D40"));

            Assert.That(probe.IsPending, Is.True, "completed before resultSelector task");
            Assert.That(trace.ToString(), Is.EqualTo("[binder(40), selector((40, \"D40\"))]"));

            selectorTask.SetResult("D40%");

            Expect.Equal(probe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("D40%")));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));

            // Pending binder returning None must complete with None without invoking resultSelector.
            var binderNoneTask = new ManualAwaitable<Maybe<string>>();
            var noneTrace = new Trace();
            var noneProbe = AwaitableProbe.Observe(() => Maybe<int>.From(40).SelectMany(
                x =>
                {
                    noneTrace.Add("binder", x);
                    return binderNoneTask.Task;
                },
                (x, mid) =>
                {
                    noneTrace.Add("selector", (x, mid));
                    return ManualAwaitable<string>.Completed(x + mid);
                }));

            Assert.That(noneProbe.IsPending, Is.True);
            binderNoneTask.SetResult(Maybe<string>.None);

            Expect.Equal(noneProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
            Assert.That(noneTrace.ToString(), Is.EqualTo("[binder(40)]"));
        }

        [Test]
        public void SelectMany_Awaitable_NullCallbacks_FaultOnlyWhenInvoked()
        {
            Func<int, Maybe<string>> nullSyncBinder = null;
            Func<int, Awaitable<Maybe<string>>> nullAsyncBinder = null;
            Func<int, string, string> nullSyncSelector = null;
            Func<int, string, Awaitable<string>> nullAsyncSelector = null;
            Func<int, Maybe<string>> someSyncBinder = x => Maybe<string>.From("m");
            Func<int, Maybe<string>> noneSyncBinder = _ => Maybe<string>.None;
            Func<int, Awaitable<Maybe<string>>> someAsyncBinder = x => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.From("m"));
            Func<int, Awaitable<Maybe<string>>> noneAsyncBinder = _ => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.None);

            // Null binder on value faults; on None returns None.
            Assert.That(AwaitableProbe.Observe(() => Maybe<int>.From(1).SelectMany(nullAsyncBinder, (x, s) => s)).Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.SelectMany(nullAsyncBinder, (x, s) => s)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            Assert.That(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).SelectMany(nullSyncBinder, (x, s) => s)).Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).SelectMany(nullSyncBinder, (x, s) => s)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            // Null resultSelector faults only when binder produces a value.
            Assert.That(AwaitableProbe.Observe(() => Maybe<int>.From(1).SelectMany(someAsyncBinder, nullSyncSelector)).Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.From(1).SelectMany(noneAsyncBinder, nullSyncSelector)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            Assert.That(AwaitableProbe.Observe(() => Maybe<int>.From(1).SelectMany(someSyncBinder, nullAsyncSelector)).Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.From(1).SelectMany(noneSyncBinder, nullAsyncSelector)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            Assert.That(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).SelectMany(someAsyncBinder, nullAsyncSelector)).Outcome.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).SelectMany(noneAsyncBinder, nullAsyncSelector)).Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
        }
#endif
    }
}
