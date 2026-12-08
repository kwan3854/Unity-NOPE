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
    /// Maybe.Match (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class MatchTests
    {
        private static readonly Maybe<int>[] Receivers =
        {
            Maybe<int>.From(10),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        [Test]
        public void Match_WithValue_InvokesOnlyOnValueOnceAndReturnsResult()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(10).Match(
                x =>
                {
                    trace.Add("onValue", x);
                    return "Has " + x;
                },
                () =>
                {
                    trace.Add("onNone");
                    return "None";
                });

            Expect.Equal(result, "Has 10");
            Assert.That(trace.ToString(), Is.EqualTo("[onValue(10)]"));
        }

        [Test]
        public void Match_WithNone_InvokesOnlyOnNoneOnceAndReturnsResult()
        {
            var trace = new Trace();

            var result = Maybe<int>.None.Match(
                x =>
                {
                    trace.Add("onValue", x);
                    return "Has " + x;
                },
                () =>
                {
                    trace.Add("onNone");
                    return "None";
                });

            Expect.Equal(result, "None");
            Assert.That(trace.ToString(), Is.EqualTo("[onNone()]"));
        }

        [Test]
        public void Match_NullCallback_ThrowsNullReferenceOnlyForActiveBranch()
        {
            Func<int, string> nullOnValue = null;
            Func<string> nullOnNone = null;

            Expect.Equal(Maybe<int>.From(10).Match(x => "Has " + x, nullOnNone), "Has 10");
            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(10).Match(nullOnValue, () => "None"));

            Expect.Equal(Maybe<int>.None.Match(nullOnValue, () => "None"), "None");
            Assert.Throws<NullReferenceException>(() => Maybe<int>.None.Match(x => "Has " + x, nullOnNone));
        }

        [Test]
        public void Match_CallbackThrows_PropagatesSameExceptionInstanceWithoutRunningOtherBranch()
        {
            var valueBoom = new InvalidOperationException("onValue boom");
            var valueTrace = new Trace();
            Func<int, string> throwingOnValue = x =>
            {
                valueTrace.Add("onValue", x);
                throw valueBoom;
            };
            Func<string> recordingOnNone = () =>
            {
                valueTrace.Add("onNone");
                return "None";
            };

            var thrownFromValue = Assert.Throws<InvalidOperationException>(() => Maybe<int>.From(10).Match(throwingOnValue, recordingOnNone));
            Assert.That(thrownFromValue, Is.SameAs(valueBoom));
            Assert.That(valueTrace.ToString(), Is.EqualTo("[onValue(10)]"));

            var noneBoom = new InvalidOperationException("onNone boom");
            var noneTrace = new Trace();
            Func<int, string> recordingOnValue = x =>
            {
                noneTrace.Add("onValue", x);
                return "Has " + x;
            };
            Func<string> throwingOnNone = () =>
            {
                noneTrace.Add("onNone");
                throw noneBoom;
            };

            var thrownFromNone = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.Match(recordingOnValue, throwingOnNone));
            Assert.That(thrownFromNone, Is.SameAs(noneBoom));
            Assert.That(noneTrace.ToString(), Is.EqualTo("[onNone()]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void Match_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Binary<Maybe<int>, int, string>(
                "Maybe.Match",
                Receivers,
                x => "v" + x,
                () => "none",
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n));
        }

        [Test]
        public void Match_UniTask_CompletedInputs_CompleteSynchronously()
        {
            Func<int, string> syncVal = x => "V" + x;
            Func<string> syncNone = () => "N";
            Func<int, UniTask<string>> asyncVal = x => ManualUniTask<string>.Completed("AV" + x);
            Func<UniTask<string>> asyncNone = () => ManualUniTask<string>.Completed("AN");

            void AssertSync(Probe<string> probe, string expected, string label)
            {
                Assert.That(probe.CompletedSynchronously, Is.True, label);
                Expect.Equal(probe.Outcome, Outcome<string>.OfValue(expected), label);
            }

            AssertSync(UniTaskProbe.Observe(() => Maybe<int>.From(5).Match(syncVal, asyncNone)), "V5", "value + sync/async (value)");
            AssertSync(UniTaskProbe.Observe(() => Maybe<int>.None.Match(syncVal, asyncNone)), "AN", "value + sync/async (none)");
            AssertSync(UniTaskProbe.Observe(() => Maybe<int>.From(7).Match(asyncVal, syncNone)), "AV7", "value + async/sync (value)");
            AssertSync(UniTaskProbe.Observe(() => Maybe<int>.None.Match(asyncVal, syncNone)), "N", "value + async/sync (none)");
            AssertSync(UniTaskProbe.Observe(() => Maybe<int>.From(12).Match(asyncVal, asyncNone)), "AV12", "value + async/async (value)");
            AssertSync(UniTaskProbe.Observe(() => Maybe<int>.None.Match(asyncVal, asyncNone)), "AN", "value + async/async (none)");

            AssertSync(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(20)).Match(syncVal, syncNone)), "V20", "task + sync/sync (value)");
            AssertSync(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Match(syncVal, syncNone)), "N", "task + sync/sync (none)");
            AssertSync(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(21)).Match(syncVal, asyncNone)), "V21", "task + sync/async (value)");
            AssertSync(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Match(syncVal, asyncNone)), "AN", "task + sync/async (none)");
            AssertSync(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(22)).Match(asyncVal, syncNone)), "AV22", "task + async/sync (value)");
            AssertSync(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Match(asyncVal, syncNone)), "N", "task + async/sync (none)");
            AssertSync(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(23)).Match(asyncVal, asyncNone)), "AV23", "task + async/async (value)");
            AssertSync(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Match(asyncVal, asyncNone)), "AN", "task + async/async (none)");
        }

        [Test]
        public void Match_UniTask_UnusedBranch_NeverCreatesATask_AcrossAllOverloads()
        {
            var createdUnusedTasks = 0;
            Func<int, UniTask<string>> unusedAsyncValue = _ =>
            {
                createdUnusedTasks++;
                return ManualUniTask<string>.Completed("unexpected");
            };
            Func<UniTask<string>> unusedAsyncNone = () =>
            {
                createdUnusedTasks++;
                return ManualUniTask<string>.Completed("unexpected");
            };
            Func<int, string> unusedSyncValue = _ =>
            {
                createdUnusedTasks++;
                return "unexpected";
            };
            Func<string> unusedSyncNone = () =>
            {
                createdUnusedTasks++;
                return "unexpected";
            };

            // Value receiver: sync/async, async/sync, async/async
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.From(1).Match(x => "v" + x, unusedAsyncNone)).Outcome, Outcome<string>.OfValue("v1"));
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Match(unusedSyncValue, () => ManualUniTask<string>.Completed("n"))).Outcome, Outcome<string>.OfValue("n"));

            var vGate1 = new ManualUniTask<string>();
            var p1 = UniTaskProbe.Observe(() => Maybe<int>.From(2).Match(_ => vGate1.Task, unusedSyncNone));
            Assert.That(p1.IsPending, Is.True);
            vGate1.SetResult("av2");
            Expect.Equal(p1.Outcome, Outcome<string>.OfValue("av2"));
            Assert.That(vGate1.AwaitCount, Is.EqualTo(1));

            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Match(unusedAsyncValue, () => "n2")).Outcome, Outcome<string>.OfValue("n2"));

            var vGate2 = new ManualUniTask<string>();
            var p2 = UniTaskProbe.Observe(() => Maybe<int>.From(3).Match(_ => vGate2.Task, unusedAsyncNone));
            Assert.That(p2.IsPending, Is.True);
            vGate2.SetResult("av3");
            Expect.Equal(p2.Outcome, Outcome<string>.OfValue("av3"));
            Assert.That(vGate2.AwaitCount, Is.EqualTo(1));

            var nGate1 = new ManualUniTask<string>();
            var p3 = UniTaskProbe.Observe(() => Maybe<int>.None.Match(unusedAsyncValue, () => nGate1.Task));
            Assert.That(p3.IsPending, Is.True);
            nGate1.SetResult("an3");
            Expect.Equal(p3.Outcome, Outcome<string>.OfValue("an3"));
            Assert.That(nGate1.AwaitCount, Is.EqualTo(1));

            // Task receiver: all four callback combinations, both paths, with pending inputs (A5)
            var r4v = new ManualUniTask<Maybe<int>>();
            var p4v = UniTaskProbe.Observe(() => r4v.Task.Match(x => "v" + x, unusedSyncNone));
            r4v.SetResult(Maybe<int>.From(4));
            Expect.Equal(p4v.Outcome, Outcome<string>.OfValue("v4"));
            Assert.That(r4v.AwaitCount, Is.EqualTo(1));

            var r4n = new ManualUniTask<Maybe<int>>();
            var p4n = UniTaskProbe.Observe(() => r4n.Task.Match(unusedSyncValue, () => "n4"));
            r4n.SetResult(Maybe<int>.None);
            Expect.Equal(p4n.Outcome, Outcome<string>.OfValue("n4"));
            Assert.That(r4n.AwaitCount, Is.EqualTo(1));

            var r5v = new ManualUniTask<Maybe<int>>();
            var p5v = UniTaskProbe.Observe(() => r5v.Task.Match(x => "v" + x, unusedAsyncNone));
            r5v.SetResult(Maybe<int>.From(5));
            Expect.Equal(p5v.Outcome, Outcome<string>.OfValue("v5"));
            Assert.That(r5v.AwaitCount, Is.EqualTo(1));

            var r5n = new ManualUniTask<Maybe<int>>();
            var nGate5 = new ManualUniTask<string>();
            var p5n = UniTaskProbe.Observe(() => r5n.Task.Match(unusedSyncValue, () => nGate5.Task));
            r5n.SetResult(Maybe<int>.None);
            Assert.That(p5n.IsPending, Is.True);
            nGate5.SetResult("an5");
            Expect.Equal(p5n.Outcome, Outcome<string>.OfValue("an5"));
            Assert.That(r5n.AwaitCount, Is.EqualTo(1));
            Assert.That(nGate5.AwaitCount, Is.EqualTo(1));

            var r6v = new ManualUniTask<Maybe<int>>();
            var vGate6 = new ManualUniTask<string>();
            var p6v = UniTaskProbe.Observe(() => r6v.Task.Match(_ => vGate6.Task, unusedSyncNone));
            r6v.SetResult(Maybe<int>.From(6));
            Assert.That(p6v.IsPending, Is.True);
            vGate6.SetResult("av6");
            Expect.Equal(p6v.Outcome, Outcome<string>.OfValue("av6"));
            Assert.That(r6v.AwaitCount, Is.EqualTo(1));
            Assert.That(vGate6.AwaitCount, Is.EqualTo(1));

            var r6n = new ManualUniTask<Maybe<int>>();
            var p6n = UniTaskProbe.Observe(() => r6n.Task.Match(unusedAsyncValue, () => "n6"));
            r6n.SetResult(Maybe<int>.None);
            Expect.Equal(p6n.Outcome, Outcome<string>.OfValue("n6"));
            Assert.That(r6n.AwaitCount, Is.EqualTo(1));

            var r7v = new ManualUniTask<Maybe<int>>();
            var vGate7 = new ManualUniTask<string>();
            var p7v = UniTaskProbe.Observe(() => r7v.Task.Match(_ => vGate7.Task, unusedAsyncNone));
            r7v.SetResult(Maybe<int>.From(7));
            Assert.That(p7v.IsPending, Is.True);
            vGate7.SetResult("av7");
            Expect.Equal(p7v.Outcome, Outcome<string>.OfValue("av7"));
            Assert.That(r7v.AwaitCount, Is.EqualTo(1));
            Assert.That(vGate7.AwaitCount, Is.EqualTo(1));

            var r7n = new ManualUniTask<Maybe<int>>();
            var nGate7 = new ManualUniTask<string>();
            var p7n = UniTaskProbe.Observe(() => r7n.Task.Match(unusedAsyncValue, () => nGate7.Task));
            r7n.SetResult(Maybe<int>.None);
            Assert.That(p7n.IsPending, Is.True);
            nGate7.SetResult("an7");
            Expect.Equal(p7n.Outcome, Outcome<string>.OfValue("an7"));
            Assert.That(r7n.AwaitCount, Is.EqualTo(1));
            Assert.That(nGate7.AwaitCount, Is.EqualTo(1));

            Assert.That(createdUnusedTasks, Is.EqualTo(0), "the inactive branch must never be invoked or create a task");
        }

        [Test]
        public void Match_UniTask_NullCallback_FaultsOnlyForActiveBranch()
        {
            Func<int, string> nullSyncVal = null;
            Func<string> nullSyncNone = null;
            Func<int, UniTask<string>> nullAsyncVal = null;
            Func<UniTask<string>> nullAsyncNone = null;
            Func<int, string> okSyncVal = x => "v" + x;
            Func<string> okSyncNone = () => "n";
            Func<int, UniTask<string>> okAsyncVal = x => ManualUniTask<string>.Completed("av" + x);
            Func<UniTask<string>> okAsyncNone = () => ManualUniTask<string>.Completed("an");

            void AssertNullRefFault(Probe<string> probe, string label)
            {
                Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), label);
                Assert.That(probe.Outcome.Exception, Is.TypeOf<NullReferenceException>(), label);
            }

            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.From(1).Match(okSyncVal, nullAsyncNone)).Outcome, Outcome<string>.OfValue("v1"));
            AssertNullRefFault(UniTaskProbe.Observe(() => Maybe<int>.From(1).Match(nullSyncVal, okAsyncNone)), "value sync/async null onValue");
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Match(nullSyncVal, okAsyncNone)).Outcome, Outcome<string>.OfValue("an"));
            AssertNullRefFault(UniTaskProbe.Observe(() => Maybe<int>.None.Match(okSyncVal, nullAsyncNone)), "value sync/async null onNone");

            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.From(1).Match(okAsyncVal, nullSyncNone)).Outcome, Outcome<string>.OfValue("av1"));
            AssertNullRefFault(UniTaskProbe.Observe(() => Maybe<int>.From(1).Match(nullAsyncVal, okSyncNone)), "value async/sync null onValue");
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Match(nullAsyncVal, okSyncNone)).Outcome, Outcome<string>.OfValue("n"));
            AssertNullRefFault(UniTaskProbe.Observe(() => Maybe<int>.None.Match(okAsyncVal, nullSyncNone)), "value async/sync null onNone");

            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.From(1).Match(okAsyncVal, nullAsyncNone)).Outcome, Outcome<string>.OfValue("av1"));
            AssertNullRefFault(UniTaskProbe.Observe(() => Maybe<int>.From(1).Match(nullAsyncVal, okAsyncNone)), "value async/async null onValue");
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.None.Match(nullAsyncVal, okAsyncNone)).Outcome, Outcome<string>.OfValue("an"));
            AssertNullRefFault(UniTaskProbe.Observe(() => Maybe<int>.None.Match(okAsyncVal, nullAsyncNone)), "value async/async null onNone");

            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).Match(okSyncVal, nullSyncNone)).Outcome, Outcome<string>.OfValue("v1"));
            AssertNullRefFault(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).Match(nullSyncVal, okSyncNone)), "task sync/sync null onValue");
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Match(nullSyncVal, okSyncNone)).Outcome, Outcome<string>.OfValue("n"));
            AssertNullRefFault(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Match(okSyncVal, nullSyncNone)), "task sync/sync null onNone");

            AssertNullRefFault(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Match(okSyncVal, nullAsyncNone)), "task sync/async null onNone");
            AssertNullRefFault(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).Match(nullAsyncVal, okSyncNone)), "task async/sync null onValue");
            AssertNullRefFault(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(1)).Match(nullAsyncVal, okAsyncNone)), "task async/async null onValue");
            AssertNullRefFault(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Match(okAsyncVal, nullAsyncNone)), "task async/async null onNone");
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Match_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Binary<Maybe<int>, int, string>(
                "Maybe.Match",
                Receivers,
                x => "v" + x,
                () => "none",
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n),
                (m, v, n) => m.Match(v, n));
        }

        [Test]
        public void Match_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            Func<int, string> syncVal = x => "V" + x;
            Func<string> syncNone = () => "N";
            Func<int, Awaitable<string>> asyncVal = x => ManualAwaitable<string>.Completed("AV" + x);
            Func<Awaitable<string>> asyncNone = () => ManualAwaitable<string>.Completed("AN");

            void AssertSync(Probe<string> probe, string expected, string label)
            {
                Assert.That(probe.CompletedSynchronously, Is.True, label);
                Expect.Equal(probe.Outcome, Outcome<string>.OfValue(expected), label);
            }

            AssertSync(AwaitableProbe.Observe(() => Maybe<int>.From(5).Match(syncVal, asyncNone)), "V5", "value + sync/async (value)");
            AssertSync(AwaitableProbe.Observe(() => Maybe<int>.None.Match(syncVal, asyncNone)), "AN", "value + sync/async (none)");
            AssertSync(AwaitableProbe.Observe(() => Maybe<int>.From(7).Match(asyncVal, syncNone)), "AV7", "value + async/sync (value)");
            AssertSync(AwaitableProbe.Observe(() => Maybe<int>.None.Match(asyncVal, syncNone)), "N", "value + async/sync (none)");
            AssertSync(AwaitableProbe.Observe(() => Maybe<int>.From(12).Match(asyncVal, asyncNone)), "AV12", "value + async/async (value)");
            AssertSync(AwaitableProbe.Observe(() => Maybe<int>.None.Match(asyncVal, asyncNone)), "AN", "value + async/async (none)");

            AssertSync(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(20)).Match(syncVal, syncNone)), "V20", "task + sync/sync (value)");
            AssertSync(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Match(syncVal, syncNone)), "N", "task + sync/sync (none)");
            AssertSync(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(21)).Match(syncVal, asyncNone)), "V21", "task + sync/async (value)");
            AssertSync(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Match(syncVal, asyncNone)), "AN", "task + sync/async (none)");
            AssertSync(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(22)).Match(asyncVal, syncNone)), "AV22", "task + async/sync (value)");
            AssertSync(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Match(asyncVal, syncNone)), "N", "task + async/sync (none)");
            AssertSync(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(23)).Match(asyncVal, asyncNone)), "AV23", "task + async/async (value)");
            AssertSync(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Match(asyncVal, asyncNone)), "AN", "task + async/async (none)");
        }

        [Test]
        public void Match_Awaitable_UnusedBranch_NeverCreatesATask_AcrossAllOverloads()
        {
            var createdUnusedTasks = 0;
            Func<int, Awaitable<string>> unusedAsyncValue = _ =>
            {
                createdUnusedTasks++;
                return ManualAwaitable<string>.Completed("unexpected");
            };
            Func<Awaitable<string>> unusedAsyncNone = () =>
            {
                createdUnusedTasks++;
                return ManualAwaitable<string>.Completed("unexpected");
            };
            Func<int, string> unusedSyncValue = _ =>
            {
                createdUnusedTasks++;
                return "unexpected";
            };
            Func<string> unusedSyncNone = () =>
            {
                createdUnusedTasks++;
                return "unexpected";
            };

            // Value receiver: sync/async, async/sync, async/async
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.From(1).Match(x => "v" + x, unusedAsyncNone)).Outcome, Outcome<string>.OfValue("v1"));
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Match(unusedSyncValue, () => ManualAwaitable<string>.Completed("n"))).Outcome, Outcome<string>.OfValue("n"));

            var vGate1 = new ManualAwaitable<string>();
            var p1 = AwaitableProbe.Observe(() => Maybe<int>.From(2).Match(_ => vGate1.Task, unusedSyncNone));
            Assert.That(p1.IsPending, Is.True);
            vGate1.SetResult("av2");
            Expect.Equal(p1.Outcome, Outcome<string>.OfValue("av2"));

            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Match(unusedAsyncValue, () => "n2")).Outcome, Outcome<string>.OfValue("n2"));

            var vGate2 = new ManualAwaitable<string>();
            var p2 = AwaitableProbe.Observe(() => Maybe<int>.From(3).Match(_ => vGate2.Task, unusedAsyncNone));
            Assert.That(p2.IsPending, Is.True);
            vGate2.SetResult("av3");
            Expect.Equal(p2.Outcome, Outcome<string>.OfValue("av3"));

            var nGate1 = new ManualAwaitable<string>();
            var p3 = AwaitableProbe.Observe(() => Maybe<int>.None.Match(unusedAsyncValue, () => nGate1.Task));
            Assert.That(p3.IsPending, Is.True);
            nGate1.SetResult("an3");
            Expect.Equal(p3.Outcome, Outcome<string>.OfValue("an3"));

            // Task receiver: all four callback combinations, both paths, with pending inputs (A5)
            var r4v = new ManualAwaitable<Maybe<int>>();
            var p4v = AwaitableProbe.Observe(() => r4v.Task.Match(x => "v" + x, unusedSyncNone));
            r4v.SetResult(Maybe<int>.From(4));
            Expect.Equal(p4v.Outcome, Outcome<string>.OfValue("v4"));

            var r4n = new ManualAwaitable<Maybe<int>>();
            var p4n = AwaitableProbe.Observe(() => r4n.Task.Match(unusedSyncValue, () => "n4"));
            r4n.SetResult(Maybe<int>.None);
            Expect.Equal(p4n.Outcome, Outcome<string>.OfValue("n4"));

            var r5v = new ManualAwaitable<Maybe<int>>();
            var p5v = AwaitableProbe.Observe(() => r5v.Task.Match(x => "v" + x, unusedAsyncNone));
            r5v.SetResult(Maybe<int>.From(5));
            Expect.Equal(p5v.Outcome, Outcome<string>.OfValue("v5"));

            var r5n = new ManualAwaitable<Maybe<int>>();
            var nGate5 = new ManualAwaitable<string>();
            var p5n = AwaitableProbe.Observe(() => r5n.Task.Match(unusedSyncValue, () => nGate5.Task));
            r5n.SetResult(Maybe<int>.None);
            Assert.That(p5n.IsPending, Is.True);
            nGate5.SetResult("an5");
            Expect.Equal(p5n.Outcome, Outcome<string>.OfValue("an5"));

            var r6v = new ManualAwaitable<Maybe<int>>();
            var vGate6 = new ManualAwaitable<string>();
            var p6v = AwaitableProbe.Observe(() => r6v.Task.Match(_ => vGate6.Task, unusedSyncNone));
            r6v.SetResult(Maybe<int>.From(6));
            Assert.That(p6v.IsPending, Is.True);
            vGate6.SetResult("av6");
            Expect.Equal(p6v.Outcome, Outcome<string>.OfValue("av6"));

            var r6n = new ManualAwaitable<Maybe<int>>();
            var p6n = AwaitableProbe.Observe(() => r6n.Task.Match(unusedAsyncValue, () => "n6"));
            r6n.SetResult(Maybe<int>.None);
            Expect.Equal(p6n.Outcome, Outcome<string>.OfValue("n6"));

            var r7v = new ManualAwaitable<Maybe<int>>();
            var vGate7 = new ManualAwaitable<string>();
            var p7v = AwaitableProbe.Observe(() => r7v.Task.Match(_ => vGate7.Task, unusedAsyncNone));
            r7v.SetResult(Maybe<int>.From(7));
            Assert.That(p7v.IsPending, Is.True);
            vGate7.SetResult("av7");
            Expect.Equal(p7v.Outcome, Outcome<string>.OfValue("av7"));

            var r7n = new ManualAwaitable<Maybe<int>>();
            var nGate7 = new ManualAwaitable<string>();
            var p7n = AwaitableProbe.Observe(() => r7n.Task.Match(unusedAsyncValue, () => nGate7.Task));
            r7n.SetResult(Maybe<int>.None);
            Assert.That(p7n.IsPending, Is.True);
            nGate7.SetResult("an7");
            Expect.Equal(p7n.Outcome, Outcome<string>.OfValue("an7"));

            Assert.That(createdUnusedTasks, Is.EqualTo(0), "the inactive branch must never be invoked or create a task");
        }

        [Test]
        public void Match_Awaitable_NullCallback_FaultsOnlyForActiveBranch()
        {
            Func<int, string> nullSyncVal = null;
            Func<string> nullSyncNone = null;
            Func<int, Awaitable<string>> nullAsyncVal = null;
            Func<Awaitable<string>> nullAsyncNone = null;
            Func<int, string> okSyncVal = x => "v" + x;
            Func<string> okSyncNone = () => "n";
            Func<int, Awaitable<string>> okAsyncVal = x => ManualAwaitable<string>.Completed("av" + x);
            Func<Awaitable<string>> okAsyncNone = () => ManualAwaitable<string>.Completed("an");

            void AssertNullRefFault(Probe<string> probe, string label)
            {
                Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), label);
                Assert.That(probe.Outcome.Exception, Is.TypeOf<NullReferenceException>(), label);
            }

            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.From(1).Match(okSyncVal, nullAsyncNone)).Outcome, Outcome<string>.OfValue("v1"));
            AssertNullRefFault(AwaitableProbe.Observe(() => Maybe<int>.From(1).Match(nullSyncVal, okAsyncNone)), "value sync/async null onValue");
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Match(nullSyncVal, okAsyncNone)).Outcome, Outcome<string>.OfValue("an"));
            AssertNullRefFault(AwaitableProbe.Observe(() => Maybe<int>.None.Match(okSyncVal, nullAsyncNone)), "value sync/async null onNone");

            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.From(1).Match(okAsyncVal, nullSyncNone)).Outcome, Outcome<string>.OfValue("av1"));
            AssertNullRefFault(AwaitableProbe.Observe(() => Maybe<int>.From(1).Match(nullAsyncVal, okSyncNone)), "value async/sync null onValue");
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Match(nullAsyncVal, okSyncNone)).Outcome, Outcome<string>.OfValue("n"));
            AssertNullRefFault(AwaitableProbe.Observe(() => Maybe<int>.None.Match(okAsyncVal, nullSyncNone)), "value async/sync null onNone");

            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.From(1).Match(okAsyncVal, nullAsyncNone)).Outcome, Outcome<string>.OfValue("av1"));
            AssertNullRefFault(AwaitableProbe.Observe(() => Maybe<int>.From(1).Match(nullAsyncVal, okAsyncNone)), "value async/async null onValue");
            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.None.Match(nullAsyncVal, okAsyncNone)).Outcome, Outcome<string>.OfValue("an"));
            AssertNullRefFault(AwaitableProbe.Observe(() => Maybe<int>.None.Match(okAsyncVal, nullAsyncNone)), "value async/async null onNone");

            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).Match(okSyncVal, nullSyncNone)).Outcome, Outcome<string>.OfValue("v1"));
            AssertNullRefFault(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).Match(nullSyncVal, okSyncNone)), "task sync/sync null onValue");
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Match(nullSyncVal, okSyncNone)).Outcome, Outcome<string>.OfValue("n"));
            AssertNullRefFault(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Match(okSyncVal, nullSyncNone)), "task sync/sync null onNone");

            AssertNullRefFault(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Match(okSyncVal, nullAsyncNone)), "task sync/async null onNone");
            AssertNullRefFault(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).Match(nullAsyncVal, okSyncNone)), "task async/sync null onValue");
            AssertNullRefFault(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(1)).Match(nullAsyncVal, okAsyncNone)), "task async/async null onValue");
            AssertNullRefFault(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Match(okAsyncVal, nullAsyncNone)), "task async/async null onNone");
        }
#endif
    }
}
