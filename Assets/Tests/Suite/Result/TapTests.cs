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
    /// Result.Tap. The synchronous anchors pin the rows Tap(Action&lt;T&gt;) and Tap(Action) of the
    /// contract table (behavior-contract.md, section 4) and rules S1 to S4. With an asynchronous action
    /// the action must be awaited (contract A4). The legacy tests set their flag before the first await
    /// and so also passed when Tap did not await at all (audit class 2; behavior mutants A01 and A02).
    /// </summary>
    public sealed class TapTests
    {
        // ---- synchronous anchors: Tap(Action<T>) -------------------------------------------------

        [Test]
        public void Tap_S2_OnSuccess_RunsTheActionOnceWithTheValue_AndReturnsTheReceiver()
        {
            var trace = new Trace();

            var result = Ok.Tap(x => trace.Add("action", x));

            Expect.Equal(result, Ok);
            Assert.That(trace.ToString(), Is.EqualTo("[action(3)]"));
        }

        [Test]
        public void Tap_S2_S3_OnFailure_DoesNotRunTheAction_AndReturnsTheReceiverWithItsError()
        {
            var trace = new Trace();

            var result = Err.Tap(x => trace.Add("action", x));

            Expect.Equal(result, Result<int, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "the action ran off-path");
        }

        [Test]
        public void Tap_S4_AnExceptionFromTheAction_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Action<int> action = x =>
            {
                trace.Add("action", x);
                throw boom;
            };

            Expect.Equal(Run(() => Ok.Tap(action)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[action(3)]"));
        }

        [Test]
        public void Tap_S1_NullAction_ThrowsNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Action<int> action = null;

            var onPath = Run(() => Ok.Tap(action));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Err.Tap(action), Err);
        }

        // ---- synchronous anchors: Tap(Action) ----------------------------------------------------

        [Test]
        public void Tap_ParameterlessAction_S2_OnSuccess_RunsTheActionOnce_AndReturnsTheReceiver()
        {
            var trace = new Trace();

            var result = Ok.Tap(() => trace.Add("action"));

            Expect.Equal(result, Ok);
            Assert.That(trace.ToString(), Is.EqualTo("[action()]"));
        }

        [Test]
        public void Tap_ParameterlessAction_S2_S3_OnFailure_DoesNotRunTheAction_AndReturnsTheReceiverWithItsError()
        {
            var trace = new Trace();

            var result = Err.Tap(() => trace.Add("action"));

            Expect.Equal(result, Result<int, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "the action ran off-path");
        }

        [Test]
        public void Tap_ParameterlessAction_S4_AnExceptionFromTheAction_PassesThroughAsTheSameInstance()
        {
            var boom = new InvalidOperationException("boom");
            var trace = new Trace();
            Action action = () =>
            {
                trace.Add("action");
                throw boom;
            };

            Expect.Equal(Run(() => Ok.Tap(action)), Outcome<Result<int, string>>.Threw(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[action()]"));
        }

        [Test]
        public void Tap_ParameterlessAction_S1_NullAction_ThrowsNullReferenceOnSuccess_AndNothingOnFailure()
        {
            Action action = null;

            var onPath = Run(() => Ok.Tap(action));

            Assert.That(onPath.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(onPath.Exception, Is.TypeOf<NullReferenceException>());
            Expect.Equal(Err.Tap(action), Err);
        }

#if NOPE_UNITASK
        [Test]
        public void Tap_UniTask_AsyncAction_IsAwaited_TheResultCompletesOnlyAfterTheAction()
        {
            var gate = new ManualUniTask();
            var trace = new Trace();
            var input = Result<int, string>.Success(7);

            var probe = UniTaskProbe.Observe(() => input.Tap(x =>
            {
                trace.Add("action", x);
                return gate.Task;
            }));

            Assert.That(trace.ToString(), Is.EqualTo("[action(7)]"), "the action runs once, with the value");
            Assert.That(probe.IsPending, Is.True, "Tap completed although its action is still running");

            gate.SetResult();

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(input));
            Assert.That(trace.Count, Is.EqualTo(1), "the action ran again");
        }

        [Test]
        public void Tap_UniTask_AsyncSource_AsyncAction_FaultOfTheActionPropagates_Unchanged()
        {
            var source = new ManualUniTask<Result<int, string>>();
            var gate = new ManualUniTask();
            var boom = new System.InvalidOperationException("boom");

            var probe = UniTaskProbe.Observe(() => source.Task.Tap(x => gate.Task));
            source.SetResult(Result<int, string>.Success(7));
            Assert.That(probe.IsPending, Is.True, "Tap completed although its action is still running");

            gate.SetException(boom);

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.Faulted(boom));
        }

        [Test]
        public void Tap_UniTask_Failure_DoesNotInvokeTheAction_AndCompletesSynchronously()
        {
            var trace = new Trace();
            var input = Result<int, string>.Failure("e1");

            var probe = UniTaskProbe.Observe(() => input.Tap(x =>
            {
                trace.Add("action", x);
                return Cysharp.Threading.Tasks.UniTask.CompletedTask;
            }));

            Assert.That(probe.CompletedSynchronously, Is.True);
            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(input));
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        private static UniTask<Result<int, string>> Completed(Result<int, string> receiver) => ManualUniTask<Result<int, string>>.Completed(receiver);

        [Test]
        public void Tap_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.UnaryAction<Result<int, string>, int, Result<int, string>>(
                "Result.Tap(Action<T>)", AsyncReceivers,
                (r, a) => r.Tap(a),
                (r, f) => r.Tap(f),
                (r, a) => r.Tap(a),
                (r, f) => r.Tap(f));
        }

        [Test]
        public void Tap_ParameterlessAction_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.NullaryAction<Result<int, string>, Result<int, string>>(
                "Result.Tap(Action)", AsyncReceivers,
                (r, a) => r.Tap(a),
                (r, f) => r.Tap(f),
                (r, a) => r.Tap(a),
                (r, f) => r.Tap(f));
        }

        [Test]
        public void Tap_UniTask_A5_EachInputTaskIsAwaitedOnce_TheActionsTaskOnlyOnSuccess()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var runs = receiver.IsSuccess;
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.ActionTaskAwaitedOnce("Tap(Result, async Action<T>)" + text, runs, action => receiver.Tap(x => action()), receiver);
                UniTaskRules.ReceiverAwaitedOnce("Tap(UniTask<Result>, Action<T>)" + text, receiver, t => t.Tap(x => { }), receiver);
                UniTaskRules.ReceiverAndActionTaskAwaitedOnce("Tap(UniTask<Result>, async Action<T>)" + text, receiver, runs, (t, action) => t.Tap(x => action()), receiver);
                UniTaskRules.ActionTaskAwaitedOnce("Tap(Result, async Action)" + text, runs, action => receiver.Tap(() => action()), receiver);
                UniTaskRules.ReceiverAwaitedOnce("Tap(UniTask<Result>, Action)" + text, receiver, t => t.Tap(() => { }), receiver);
                UniTaskRules.ReceiverAndActionTaskAwaitedOnce("Tap(UniTask<Result>, async Action)" + text, receiver, runs, (t, action) => t.Tap(() => action()), receiver);
            }
        }

        [Test]
        public void Tap_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("Tap(Result, async Action<T>)" + text, () => receiver.Tap(x => ManualUniTask.Completed()), receiver);
                UniTaskRules.CompletesSynchronously("Tap(UniTask<Result>, Action<T>)" + text, () => Completed(receiver).Tap(x => { }), receiver);
                UniTaskRules.CompletesSynchronously("Tap(UniTask<Result>, async Action<T>)" + text, () => Completed(receiver).Tap(x => ManualUniTask.Completed()), receiver);
                UniTaskRules.CompletesSynchronously("Tap(Result, async Action)" + text, () => receiver.Tap(() => ManualUniTask.Completed()), receiver);
                UniTaskRules.CompletesSynchronously("Tap(UniTask<Result>, Action)" + text, () => Completed(receiver).Tap(() => { }), receiver);
                UniTaskRules.CompletesSynchronously("Tap(UniTask<Result>, async Action)" + text, () => Completed(receiver).Tap(() => ManualUniTask.Completed()), receiver);
            }
        }

        [Test]
        public void Tap_UniTask_X7_AThrownCancellation_IsANewInstanceUntilTheMethodHasSuspended_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("Tap X7 token");
            Action<int> action = x => throw thrown;
            Func<int, UniTask> asyncAction = x => throw thrown;
            Action parameterless = () => throw thrown;
            Func<UniTask> asyncParameterless = () => throw thrown;
            var receivers = new[]
            {
                new ManualUniTask<Result<int, string>>(), new ManualUniTask<Result<int, string>>(),
                new ManualUniTask<Result<int, string>>(), new ManualUniTask<Result<int, string>>(),
            };
            var actionTask = new ManualUniTask();
            var parameterlessTask = new ManualUniTask();

            UniTaskRules.ANewInstanceWithTheSameToken("Tap(Result, async Action<T>)", () => Ok.Tap(asyncAction), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Tap(completed UniTask<Result>, Action<T>)", () => Completed(Ok).Tap(action), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Tap(completed UniTask<Result>, async Action<T>)", () => Completed(Ok).Tap(asyncAction), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Tap(Result, async Action)", () => Ok.Tap(asyncParameterless), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Tap(completed UniTask<Result>, Action)", () => Completed(Ok).Tap(parameterless), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Tap(completed UniTask<Result>, async Action)", () => Completed(Ok).Tap(asyncParameterless), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("Tap(pending UniTask<Result>, Action<T>)", () => receivers[0].Task.Tap(action), () => receivers[0].SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Tap(pending UniTask<Result>, async Action<T>)", () => receivers[1].Task.Tap(asyncAction), () => receivers[1].SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Tap(pending UniTask<Result>, Action)", () => receivers[2].Task.Tap(parameterless), () => receivers[2].SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Tap(pending UniTask<Result>, async Action)", () => receivers[3].Task.Tap(asyncParameterless), () => receivers[3].SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Tap(Result, async Action<T> whose pending task fails)", () => Ok.Tap(x => actionTask.Task), () => actionTask.SetException(thrown), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Tap(Result, async Action whose pending task fails)", () => Ok.Tap(() => parameterlessTask.Task), () => parameterlessTask.SetException(thrown), thrown);
        }
#endif

#if NOPE_AWAITABLE
        [Test]
        public void Tap_Awaitable_AsyncAction_IsAwaited_TheResultCompletesOnlyAfterTheAction()
        {
            var gate = new ManualAwaitable();
            var trace = new Trace();
            var input = Result<int, string>.Success(7);

            var probe = AwaitableProbe.Observe(() => input.Tap(x =>
            {
                trace.Add("action", x);
                return gate.Task;
            }));

            Assert.That(trace.ToString(), Is.EqualTo("[action(7)]"), "the action runs once, with the value");
            Assert.That(probe.IsPending, Is.True, "Tap completed although its action is still running");

            gate.SetResult();

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(input));
            Assert.That(trace.Count, Is.EqualTo(1), "the action ran again");
        }

        [Test]
        public void Tap_Awaitable_AsyncSource_AsyncAction_FaultOfTheActionPropagates_Unchanged()
        {
            var source = new ManualAwaitable<Result<int, string>>();
            var gate = new ManualAwaitable();
            var boom = new System.InvalidOperationException("boom");

            var probe = AwaitableProbe.Observe(() => source.Task.Tap(x => gate.Task));
            source.SetResult(Result<int, string>.Success(7));
            Assert.That(probe.IsPending, Is.True, "Tap completed although its action is still running");

            gate.SetException(boom);

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.Faulted(boom));
        }

        [Test]
        public void Tap_Awaitable_Failure_DoesNotInvokeTheAction_AndCompletesSynchronously()
        {
            var trace = new Trace();
            var input = Result<int, string>.Failure("e1");

            var probe = AwaitableProbe.Observe(() => input.Tap(x =>
            {
                trace.Add("action", x);
                return ManualAwaitable.Completed();
            }));

            Assert.That(probe.CompletedSynchronously, Is.True);
            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(input));
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void Tap_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.UnaryAction<Result<int, string>, int, Result<int, string>>(
                "Result.Tap(Action<T>)", AsyncReceivers,
                (r, a) => r.Tap(a),
                (r, f) => r.Tap(f),
                (r, a) => r.Tap(a),
                (r, f) => r.Tap(f));
        }

        [Test]
        public void Tap_ParameterlessAction_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.NullaryAction<Result<int, string>, Result<int, string>>(
                "Result.Tap(Action)", AsyncReceivers,
                (r, a) => r.Tap(a),
                (r, f) => r.Tap(f),
                (r, a) => r.Tap(a),
                (r, f) => r.Tap(f));
        }

        [Test]
        public void Tap_Awaitable_A5_EachInputTaskIsAwaitedOnce_TheActionsTaskOnlyOnSuccess()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var runs = receiver.IsSuccess;
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.ActionTaskAwaitedOnce("Tap(Result, async Action<T>)" + text, runs, action => receiver.Tap(x => action()), receiver);
                AwaitableRules.ReceiverAwaitedOnce("Tap(Awaitable<Result>, Action<T>)" + text, receiver, t => t.Tap(x => { }), receiver);
                AwaitableRules.ReceiverAndActionTaskAwaitedOnce("Tap(Awaitable<Result>, async Action<T>)" + text, receiver, runs, (t, action) => t.Tap(x => action()), receiver);
                AwaitableRules.ActionTaskAwaitedOnce("Tap(Result, async Action)" + text, runs, action => receiver.Tap(() => action()), receiver);
                AwaitableRules.ReceiverAwaitedOnce("Tap(Awaitable<Result>, Action)" + text, receiver, t => t.Tap(() => { }), receiver);
                AwaitableRules.ReceiverAndActionTaskAwaitedOnce("Tap(Awaitable<Result>, async Action)" + text, receiver, runs, (t, action) => t.Tap(() => action()), receiver);
            }
        }

        [Test]
        public void Tap_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("Tap(Result, async Action<T>)" + text, () => receiver.Tap(x => ManualAwaitable.Completed()), receiver);
                AwaitableRules.CompletesSynchronously("Tap(Awaitable<Result>, Action<T>)" + text, () => AwaitableRules.Completed(receiver).Tap(x => { }), receiver);
                AwaitableRules.CompletesSynchronously("Tap(Awaitable<Result>, async Action<T>)" + text, () => AwaitableRules.Completed(receiver).Tap(x => ManualAwaitable.Completed()), receiver);
                AwaitableRules.CompletesSynchronously("Tap(Result, async Action)" + text, () => receiver.Tap(() => ManualAwaitable.Completed()), receiver);
                AwaitableRules.CompletesSynchronously("Tap(Awaitable<Result>, Action)" + text, () => AwaitableRules.Completed(receiver).Tap(() => { }), receiver);
                AwaitableRules.CompletesSynchronously("Tap(Awaitable<Result>, async Action)" + text, () => AwaitableRules.Completed(receiver).Tap(() => ManualAwaitable.Completed()), receiver);
            }
        }

        [Test]
        public void Tap_Awaitable_X7_AThrownCancellation_IsTheThrownInstanceWhetherOrNotTheMethodHasSuspended_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("Tap X7 token");
            Action<int> action = x => throw thrown;
            Func<int, Awaitable> asyncAction = x => throw thrown;
            Action parameterless = () => throw thrown;
            Func<Awaitable> asyncParameterless = () => throw thrown;
            var receivers = new[]
            {
                new ManualAwaitable<Result<int, string>>(), new ManualAwaitable<Result<int, string>>(),
                new ManualAwaitable<Result<int, string>>(), new ManualAwaitable<Result<int, string>>(),
            };
            var actionTask = new ManualAwaitable();
            var parameterlessTask = new ManualAwaitable();

            AwaitableRules.TheThrownInstanceWithoutSuspending("Tap(Result, async Action<T>)", () => Ok.Tap(asyncAction), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Tap(completed Awaitable<Result>, Action<T>)", () => AwaitableRules.Completed(Ok).Tap(action), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Tap(completed Awaitable<Result>, async Action<T>)", () => AwaitableRules.Completed(Ok).Tap(asyncAction), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Tap(Result, async Action)", () => Ok.Tap(asyncParameterless), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Tap(completed Awaitable<Result>, Action)", () => AwaitableRules.Completed(Ok).Tap(parameterless), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Tap(completed Awaitable<Result>, async Action)", () => AwaitableRules.Completed(Ok).Tap(asyncParameterless), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("Tap(pending Awaitable<Result>, Action<T>)", () => receivers[0].Task.Tap(action), () => receivers[0].SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Tap(pending Awaitable<Result>, async Action<T>)", () => receivers[1].Task.Tap(asyncAction), () => receivers[1].SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Tap(pending Awaitable<Result>, Action)", () => receivers[2].Task.Tap(parameterless), () => receivers[2].SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Tap(pending Awaitable<Result>, async Action)", () => receivers[3].Task.Tap(asyncParameterless), () => receivers[3].SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Tap(Result, async Action<T> whose pending task fails)", () => Ok.Tap(x => actionTask.Task), () => actionTask.SetException(thrown), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Tap(Result, async Action whose pending task fails)", () => Ok.Tap(() => parameterlessTask.Task), () => parameterlessTask.SetException(thrown), thrown);
        }
#endif
    }
}
