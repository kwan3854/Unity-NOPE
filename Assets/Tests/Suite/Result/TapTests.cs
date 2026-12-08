using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.Tap with an asynchronous action: the action must be awaited (contract A4). The legacy
    /// tests set their flag before the first await and so also passed when Tap did not await at all
    /// (audit class 2; behavior mutants A01 and A02).
    /// </summary>
    public sealed class TapTests
    {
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
        public void Tap_UniTask_Failure_DoesNotInvokeTheAction_AndCompletesSynchronously_Renamed()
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
