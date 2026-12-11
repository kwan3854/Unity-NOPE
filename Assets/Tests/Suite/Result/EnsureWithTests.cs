using System;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_AWAITABLE
using UnityEngine;
#endif
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.EnsureWith (#91), Ensure whose error is built from the value by a factory. The synchronous anchors pin
    /// the row of the contract table (behavior-contract.md, section 4): on a success the predicate runs once with the
    /// value; when it holds, the receiver is returned and the factory does not run; when it fails, the factory runs
    /// once with the value and its error is the result's. A failure keeps its own error, and neither callback runs.
    /// Rules S1 to S4 (section 3). The asynchronous overload has a task receiver and synchronous callbacks only: A1 to
    /// A6 and X7, and S1 and S4 through the returned task (A1), on a completed and on a pending receiver.
    /// </summary>
    public sealed class EnsureWithTests
    {
        private static string ErrorFor(int x) => "not ensured: " + x;

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void EnsureWith_S2_OnSuccess_PredicateTrue_RunsItOnceWithTheValue_ReturnsTheReceiver_AndNeverRunsTheFactory()
        {
            var trace = new Trace();

            var result = Ok.EnsureWith(
                x =>
                {
                    trace.Add("predicate", x);
                    return true;
                },
                x =>
                {
                    trace.Add("factory", x);
                    return ErrorFor(x);
                });

            Expect.Equal(result, Ok);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3)]"));
        }

        [Test]
        public void EnsureWith_S2_OnSuccess_PredicateFalse_RunsTheFactoryOnceWithTheValue_AndReturnsFailureOfItsError()
        {
            var trace = new Trace();

            var result = Ok.EnsureWith(
                x =>
                {
                    trace.Add("predicate", x);
                    return false;
                },
                x =>
                {
                    trace.Add("factory", x);
                    return ErrorFor(x);
                });

            Expect.Equal(result, Result<int, string>.Failure("not ensured: 3"));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3), factory(3)]"));
        }

        [Test]
        public void EnsureWith_S2_S3_OnFailure_RunsNeitherCallback_AndKeepsItsOwnError()
        {
            var trace = new Trace();

            var result = Err.EnsureWith(
                x =>
                {
                    trace.Add("predicate", x);
                    return false;
                },
                x =>
                {
                    trace.Add("factory", x);
                    return ErrorFor(x);
                });

            Expect.Equal(result, Result<int, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "a callback ran off-path");
        }

        [Test]
        public void EnsureWith_S4_AnExceptionFromThePredicate_PassesThroughAsTheSameInstance_AndTheFactoryDoesNotRun()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<int, bool> predicate = x =>
            {
                trace.Add("predicate", x);
                throw boom;
            };
            Func<int, string> factory = x =>
            {
                trace.Add("factory", x);
                return ErrorFor(x);
            };

            Expect.Equal(Run(() => Ok.EnsureWith(predicate, factory)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3)]"));
        }

        [Test]
        public void EnsureWith_S4_AnExceptionFromTheFactory_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            Func<int, string> factory = x => throw boom;

            Expect.Equal(Run(() => Ok.EnsureWith(x => false, factory)), Outcome<Result<int, string>>.Threw(boom));
        }

        [Test]
        public void EnsureWith_S1_NullPredicate_ThrowsNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Func<int, bool> predicate = null;

            var onPath = Run(() => Ok.EnsureWith(predicate, ErrorFor));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Err.EnsureWith(predicate, ErrorFor), Err);
        }

        [Test]
        public void EnsureWith_S1_NullFactory_ThrowsNullReferenceOnlyWhenThePredicateFails()
        {
            Func<int, string> factory = null;

            var onPath = Run(() => Ok.EnsureWith(x => false, factory));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Ok.EnsureWith(x => true, factory), Ok);
            Expect.Equal(Err.EnsureWith(x => false, factory), Err);
        }

        [Test]
        public void EnsureWith_IsEnsureWithTheErrorTheFactoryBuilds()
        {
            foreach (var receiver in new[] { Ok, Result<int, string>.Success(0), Err, default })
            {
                Expect.Equal(
                    receiver.EnsureWith(x => x > 0, ErrorFor),
                    receiver.IsSuccess ? receiver.Ensure(x => x > 0, ErrorFor(receiver.Value)) : receiver,
                    Describe.Value(receiver));
            }
        }

#if NOPE_UNITASK || NOPE_AWAITABLE
        /// <summary>Success(0) fails the predicate.</summary>
        private static readonly Result<int, string>[] EnsureWithReceivers = { Ok, Result<int, string>.Success(0), Err, default };

        private static bool Positive(int x) => x > 0;
#endif

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        [Test]
        public void EnsureWith_UniTask_SyncEqualsAsync_ForEveryInputState()
        {
            UniTaskEquivalence.Inputs<Result<int, string>, Result<int, string>>(
                "Result.EnsureWith(UniTask<Result>, predicate, factory)", EnsureWithReceivers,
                r => r.EnsureWith(Positive, ErrorFor),
                t => t.EnsureWith(Positive, ErrorFor));
        }

        [Test]
        public void EnsureWith_UniTask_PendingReceiver_RunsTheCallbacksOnlyAfterItCompletes()
        {
            var receiver = new ManualUniTask<Result<int, string>>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => receiver.Task.EnsureWith(
                x =>
                {
                    trace.Add("predicate", x);
                    return false;
                },
                x =>
                {
                    trace.Add("factory", x);
                    return ErrorFor(x);
                }));

            Assert.That(probe.IsPending, Is.True, "EnsureWith completed before its receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "a callback ran before the receiver completed");

            receiver.SetResult(Ok);

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("not ensured: 3")));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3), factory(3)]"));
        }

        [Test]
        public void EnsureWith_UniTask_A5_TheReceiverTaskIsAwaitedOnce()
        {
            var invalid = Result<int, string>.Failure("not ensured: 3");

            UniTaskRules.ReceiverAwaitedOnce("EnsureWith(UniTask<Result>, predicate, factory), success", Ok, t => t.EnsureWith(x => false, ErrorFor), invalid);
            UniTaskRules.ReceiverAwaitedOnce("EnsureWith(UniTask<Result>, predicate, factory), failure", Err, t => t.EnsureWith(x => false, ErrorFor), Err);
        }

        [Test]
        public void EnsureWith_UniTask_A6_WithACompletedReceiver_CompletesSynchronously()
        {
            foreach (var receiver in EnsureWithReceivers)
            {
                UniTaskRules.CompletesSynchronously("EnsureWith(UniTask<Result>, predicate, factory), receiver " + Describe.Value(receiver),
                    () => ManualUniTask<Result<int, string>>.Completed(receiver).EnsureWith(Positive, ErrorFor), receiver.EnsureWith(Positive, ErrorFor));
            }
        }

        /// <summary>X7 (#78): UniTask hands out a new instance with the same token until the method has suspended, the thrown instance after.</summary>
        [Test]
        public void EnsureWith_UniTask_X7_AThrownCancellation_FollowsTheInstanceRuleOfTheFlavor_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("EnsureWith X7 token");
            Func<int, bool> predicate = x => throw thrown;
            Func<int, string> factory = x => throw thrown;
            var receiver = new ManualUniTask<Result<int, string>>();
            var receiver2 = new ManualUniTask<Result<int, string>>();

            UniTaskRules.ANewInstanceWithTheSameToken("EnsureWith(completed UniTask<Result>, throwing predicate)", () => ManualUniTask<Result<int, string>>.Completed(Ok).EnsureWith(predicate, ErrorFor), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("EnsureWith(completed UniTask<Result>, throwing factory)", () => ManualUniTask<Result<int, string>>.Completed(Ok).EnsureWith(x => false, factory), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("EnsureWith(pending UniTask<Result>, throwing predicate)", () => receiver.Task.EnsureWith(predicate, ErrorFor), () => receiver.SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("EnsureWith(pending UniTask<Result>, throwing factory)", () => receiver2.Task.EnsureWith(x => false, factory), () => receiver2.SetResult(Ok), thrown);
        }

        /// <summary>
        /// The outcome of <paramref name="call"/> on a receiver that has already completed with
        /// <paramref name="value"/> (on Mono and IL2CPP the UniTask flavor takes the fast path of #82 there) and on one
        /// that completes with it later (the async body), in that order.
        /// </summary>
        private static Outcome<Result<int, string>>[] UniTaskOutcomes(Result<int, string> value, Func<UniTask<Result<int, string>>, UniTask<Result<int, string>>> call)
        {
            var completed = UniTaskProbe.Observe(() => call(ManualUniTask<Result<int, string>>.Completed(value)));
            var receiver = new ManualUniTask<Result<int, string>>();
            var pending = UniTaskProbe.Observe(() => call(receiver.Task));
            Assert.That(pending.IsPending, Is.True, "EnsureWith completed before its receiver");
            receiver.SetResult(value);
            return new[] { completed.Outcome, pending.Outcome };
        }

        private static readonly string[] UniTaskReceivers = { "a completed receiver", "a pending receiver" };

        /// <summary>
        /// A1 with S4: an exception of the predicate or of the factory that is not a cancellation faults the returned
        /// task with the same instance, and is never thrown at the call. The factory runs once, with the value.
        /// </summary>
        [Test]
        public void EnsureWith_UniTask_A1_S4_AnExceptionFromThePredicateOrTheFactory_FaultsTheReturnedTaskWithTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<int, bool> throwingPredicate = x => throw boom;
            Func<int, string> throwingFactory = x =>
            {
                trace.Add("factory", x);
                throw boom;
            };

            var fromPredicate = UniTaskOutcomes(Ok, t => t.EnsureWith(throwingPredicate, ErrorFor));
            var fromFactory = UniTaskOutcomes(Ok, t => t.EnsureWith(x => false, throwingFactory));

            for (var i = 0; i < 2; i++)
            {
                Expect.Equal(fromPredicate[i], Outcome<Result<int, string>>.Faulted(boom), "throwing predicate, " + UniTaskReceivers[i]);
                Expect.Equal(fromFactory[i], Outcome<Result<int, string>>.Faulted(boom), "throwing factory, " + UniTaskReceivers[i]);
            }

            Assert.That(trace.ToString(), Is.EqualTo("[factory(3), factory(3)]"));
        }

        /// <summary>A1 with S1: a null predicate faults the returned task with NullReferenceException on a success, and is not called on a failure.</summary>
        [Test]
        public void EnsureWith_UniTask_A1_S1_NullPredicate_FaultsWithNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Func<int, bool> predicate = null;

            var onPath = UniTaskOutcomes(Ok, t => t.EnsureWith(predicate, ErrorFor));
            var offPath = UniTaskOutcomes(Err, t => t.EnsureWith(predicate, ErrorFor));

            for (var i = 0; i < 2; i++)
            {
                Assert.That(onPath[i].Kind, Is.EqualTo(OutcomeKind.Faulted), "success, " + UniTaskReceivers[i]);
                Assert.That(onPath[i].Exception, Is.TypeOf<NullReferenceException>(), "success, " + UniTaskReceivers[i]);
                Expect.Equal(offPath[i], Outcome<Result<int, string>>.OfValue(Err), "failure, " + UniTaskReceivers[i]);
            }
        }

        /// <summary>A1 with S1: a null factory faults the returned task with NullReferenceException only when the predicate fails.</summary>
        [Test]
        public void EnsureWith_UniTask_A1_S1_NullFactory_FaultsWithNullReferenceOnlyWhenThePredicateFails()
        {
            Func<int, string> factory = null;

            var predicateFails = UniTaskOutcomes(Ok, t => t.EnsureWith(x => false, factory));
            var predicateHolds = UniTaskOutcomes(Ok, t => t.EnsureWith(x => true, factory));
            var failure = UniTaskOutcomes(Err, t => t.EnsureWith(x => false, factory));

            for (var i = 0; i < 2; i++)
            {
                Assert.That(predicateFails[i].Kind, Is.EqualTo(OutcomeKind.Faulted), "predicate fails, " + UniTaskReceivers[i]);
                Assert.That(predicateFails[i].Exception, Is.TypeOf<NullReferenceException>(), "predicate fails, " + UniTaskReceivers[i]);
                Expect.Equal(predicateHolds[i], Outcome<Result<int, string>>.OfValue(Ok), "predicate holds, " + UniTaskReceivers[i]);
                Expect.Equal(failure[i], Outcome<Result<int, string>>.OfValue(Err), "failure, " + UniTaskReceivers[i]);
            }
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void EnsureWith_Awaitable_SyncEqualsAsync_ForEveryInputState()
        {
            AwaitableEquivalence.Inputs<Result<int, string>, Result<int, string>>(
                "Result.EnsureWith(Awaitable<Result>, predicate, factory)", EnsureWithReceivers,
                r => r.EnsureWith(Positive, ErrorFor),
                t => t.EnsureWith(Positive, ErrorFor));
        }

        [Test]
        public void EnsureWith_Awaitable_PendingReceiver_RunsTheCallbacksOnlyAfterItCompletes()
        {
            var receiver = new ManualAwaitable<Result<int, string>>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => receiver.Task.EnsureWith(
                x =>
                {
                    trace.Add("predicate", x);
                    return false;
                },
                x =>
                {
                    trace.Add("factory", x);
                    return ErrorFor(x);
                }));

            Assert.That(probe.IsPending, Is.True, "EnsureWith completed before its receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "a callback ran before the receiver completed");

            receiver.SetResult(Ok);

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("not ensured: 3")));
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(3), factory(3)]"));
        }

        [Test]
        public void EnsureWith_Awaitable_A5_TheReceiverTaskIsAwaitedOnce()
        {
            var invalid = Result<int, string>.Failure("not ensured: 3");

            AwaitableRules.ReceiverAwaitedOnce("EnsureWith(Awaitable<Result>, predicate, factory), success", Ok, t => t.EnsureWith(x => false, ErrorFor), invalid);
            AwaitableRules.ReceiverAwaitedOnce("EnsureWith(Awaitable<Result>, predicate, factory), failure", Err, t => t.EnsureWith(x => false, ErrorFor), Err);
        }

        [Test]
        public void EnsureWith_Awaitable_A6_WithACompletedReceiver_CompletesSynchronously()
        {
            foreach (var receiver in EnsureWithReceivers)
            {
                AwaitableRules.CompletesSynchronously("EnsureWith(Awaitable<Result>, predicate, factory), receiver " + Describe.Value(receiver),
                    () => ManualAwaitable<Result<int, string>>.Completed(receiver).EnsureWith(Positive, ErrorFor), receiver.EnsureWith(Positive, ErrorFor));
            }
        }

        /// <summary>X7 (#78): Awaitable keeps the thrown instance, whether or not the method has suspended.</summary>
        [Test]
        public void EnsureWith_Awaitable_X7_AThrownCancellation_FollowsTheInstanceRuleOfTheFlavor_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("EnsureWith X7 token");
            Func<int, bool> predicate = x => throw thrown;
            Func<int, string> factory = x => throw thrown;
            var receiver = new ManualAwaitable<Result<int, string>>();
            var receiver2 = new ManualAwaitable<Result<int, string>>();

            AwaitableRules.TheThrownInstanceWithoutSuspending("EnsureWith(completed Awaitable<Result>, throwing predicate)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).EnsureWith(predicate, ErrorFor), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("EnsureWith(completed Awaitable<Result>, throwing factory)", () => ManualAwaitable<Result<int, string>>.Completed(Ok).EnsureWith(x => false, factory), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("EnsureWith(pending Awaitable<Result>, throwing predicate)", () => receiver.Task.EnsureWith(predicate, ErrorFor), () => receiver.SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("EnsureWith(pending Awaitable<Result>, throwing factory)", () => receiver2.Task.EnsureWith(x => false, factory), () => receiver2.SetResult(Ok), thrown);
        }

        /// <summary>
        /// The outcome of <paramref name="call"/> on a receiver that has already completed with
        /// <paramref name="value"/> and on one that completes with it later, in that order. The Awaitable flavor has no
        /// fast path: both go through the async method, which awaits the receiver.
        /// </summary>
        private static Outcome<Result<int, string>>[] AwaitableOutcomes(Result<int, string> value, Func<Awaitable<Result<int, string>>, Awaitable<Result<int, string>>> call)
        {
            var completed = AwaitableProbe.Observe(() => call(ManualAwaitable<Result<int, string>>.Completed(value)));
            var receiver = new ManualAwaitable<Result<int, string>>();
            var pending = AwaitableProbe.Observe(() => call(receiver.Task));
            Assert.That(pending.IsPending, Is.True, "EnsureWith completed before its receiver");
            receiver.SetResult(value);
            return new[] { completed.Outcome, pending.Outcome };
        }

        private static readonly string[] AwaitableReceivers = { "a completed receiver", "a pending receiver" };

        /// <summary>
        /// A1 with S4: an exception of the predicate or of the factory that is not a cancellation faults the returned
        /// task with the same instance, and is never thrown at the call. The factory runs once, with the value.
        /// </summary>
        [Test]
        public void EnsureWith_Awaitable_A1_S4_AnExceptionFromThePredicateOrTheFactory_FaultsTheReturnedTaskWithTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Func<int, bool> throwingPredicate = x => throw boom;
            Func<int, string> throwingFactory = x =>
            {
                trace.Add("factory", x);
                throw boom;
            };

            var fromPredicate = AwaitableOutcomes(Ok, t => t.EnsureWith(throwingPredicate, ErrorFor));
            var fromFactory = AwaitableOutcomes(Ok, t => t.EnsureWith(x => false, throwingFactory));

            for (var i = 0; i < 2; i++)
            {
                Expect.Equal(fromPredicate[i], Outcome<Result<int, string>>.Faulted(boom), "throwing predicate, " + AwaitableReceivers[i]);
                Expect.Equal(fromFactory[i], Outcome<Result<int, string>>.Faulted(boom), "throwing factory, " + AwaitableReceivers[i]);
            }

            Assert.That(trace.ToString(), Is.EqualTo("[factory(3), factory(3)]"));
        }

        /// <summary>A1 with S1: a null predicate faults the returned task with NullReferenceException on a success, and is not called on a failure.</summary>
        [Test]
        public void EnsureWith_Awaitable_A1_S1_NullPredicate_FaultsWithNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Func<int, bool> predicate = null;

            var onPath = AwaitableOutcomes(Ok, t => t.EnsureWith(predicate, ErrorFor));
            var offPath = AwaitableOutcomes(Err, t => t.EnsureWith(predicate, ErrorFor));

            for (var i = 0; i < 2; i++)
            {
                Assert.That(onPath[i].Kind, Is.EqualTo(OutcomeKind.Faulted), "success, " + AwaitableReceivers[i]);
                Assert.That(onPath[i].Exception, Is.TypeOf<NullReferenceException>(), "success, " + AwaitableReceivers[i]);
                Expect.Equal(offPath[i], Outcome<Result<int, string>>.OfValue(Err), "failure, " + AwaitableReceivers[i]);
            }
        }

        /// <summary>A1 with S1: a null factory faults the returned task with NullReferenceException only when the predicate fails.</summary>
        [Test]
        public void EnsureWith_Awaitable_A1_S1_NullFactory_FaultsWithNullReferenceOnlyWhenThePredicateFails()
        {
            Func<int, string> factory = null;

            var predicateFails = AwaitableOutcomes(Ok, t => t.EnsureWith(x => false, factory));
            var predicateHolds = AwaitableOutcomes(Ok, t => t.EnsureWith(x => true, factory));
            var failure = AwaitableOutcomes(Err, t => t.EnsureWith(x => false, factory));

            for (var i = 0; i < 2; i++)
            {
                Assert.That(predicateFails[i].Kind, Is.EqualTo(OutcomeKind.Faulted), "predicate fails, " + AwaitableReceivers[i]);
                Assert.That(predicateFails[i].Exception, Is.TypeOf<NullReferenceException>(), "predicate fails, " + AwaitableReceivers[i]);
                Expect.Equal(predicateHolds[i], Outcome<Result<int, string>>.OfValue(Ok), "predicate holds, " + AwaitableReceivers[i]);
                Expect.Equal(failure[i], Outcome<Result<int, string>>.OfValue(Err), "failure, " + AwaitableReceivers[i]);
            }
        }
#endif
    }
}
