using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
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
#endif
    }
}
