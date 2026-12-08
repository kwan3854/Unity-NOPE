#if NOPE_UNITASK
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace NOPE.Tests.Regression
{
    /// <summary>
    /// #60 (option 1): <c>Or(…, task)</c> and the asynchronous <c>Combine</c> / <c>CombineValues</c> observe every input task
    /// they do not await, so that no fault is left for the garbage collector to report. Results and timing do not change:
    /// the inputs that 1.4.1 awaits are awaited exactly as before (once, in argument order), the returned task completes
    /// at the same moment with the same outcome, and an input that is not awaited is read once when it completes.
    /// Every input is a <see cref="Input"/>, a manually completed UniTask source that counts reads and continuations.
    /// No test suspends: pending inputs are completed by the test itself.
    /// </summary>
    public class Issue60_ObserveDroppedInputTasksTests
    {
        public enum InputState
        {
            Succeeded,
            Pending,
            Faulted,
            Canceled,
        }

        private static readonly Result<int, string> Ok = Result<int, string>.Success(1);
        private static readonly Result<int, string> Fail = Result<int, string>.Failure("e");
        private static readonly Result<Unit, string> UnitOk = Result<Unit, string>.Success(Unit.Value);
        private static readonly Result<Unit, string> UnitFail = Result<Unit, string>.Failure("e");

        /// <summary>A UniTask source completed by the test; counts GetResult and OnCompleted calls.</summary>
        private sealed class Input<T> : IUniTaskSource<T>
        {
            private UniTaskCompletionSourceCore<T> _core;

            public Exception Fault { get; } = new InvalidOperationException("input fault");
            public int Reads { get; private set; }
            public int Continuations { get; private set; }
            public UniTask<T> Task => new UniTask<T>(this, _core.Version);

            public void SetResult(T value) => _core.TrySetResult(value);
            public void SetFault() => _core.TrySetException(Fault);
            public void SetCanceled() => _core.TrySetCanceled();

            public T GetResult(short token)
            {
                Reads++;
                return _core.GetResult(token);
            }

            void IUniTaskSource.GetResult(short token) => GetResult(token);
            public UniTaskStatus GetStatus(short token) => _core.GetStatus(token);
            public UniTaskStatus UnsafeGetStatus() => _core.UnsafeGetStatus();

            public void OnCompleted(Action<object> continuation, object state, short token)
            {
                Continuations++;
                _core.OnCompleted(continuation, state, token);
            }
        }

        private static Input<T> Make<T>(InputState state, T value)
        {
            var input = new Input<T>();
            switch (state)
            {
                case InputState.Succeeded: input.SetResult(value); break;
                case InputState.Faulted: input.SetFault(); break;
                case InputState.Canceled: input.SetCanceled(); break;
            }
            return input;
        }

        private List<Exception> _reported;
        private Action<Exception> _handler;

        [SetUp]
        public void SetUp()
        {
            _reported = new List<Exception>();
            _handler = ex => _reported.Add(ex);
            UniTaskScheduler.UnobservedTaskException += _handler;
        }

        [TearDown]
        public void TearDown()
        {
            UniTaskScheduler.UnobservedTaskException -= _handler;
        }

        /// <summary>
        /// A dropped input is read exactly once: at once when it is already completed, or when it completes. A fault
        /// (including one that happens after the call) is reported once through UniTaskScheduler; a cancellation is not
        /// reported (UniTask's default).
        /// </summary>
        private void AssertObservedOnce<T>(Input<T> dropped, InputState state)
        {
            if (state == InputState.Pending)
            {
                Assert.That(dropped.Reads, Is.EqualTo(0), "a pending input is not read before it completes");
                Assert.That(dropped.Continuations, Is.EqualTo(1), "a pending dropped input is observed when it completes");
                dropped.SetFault();
            }

            Assert.That(dropped.Reads, Is.EqualTo(1), "the dropped input is read exactly once");
            var expectedReports = state == InputState.Faulted || state == InputState.Pending ? 1 : 0;
            Assert.That(_reported.Count(e => ReferenceEquals(e, dropped.Fault)), Is.EqualTo(expectedReports),
                "a fault of the dropped input is reported once, when it happens");
        }

        private static void AssertUntouched<T>(Input<T> input)
        {
            Assert.That(input.Reads, Is.EqualTo(0), "not read before the earlier inputs complete");
            Assert.That(input.Continuations, Is.EqualTo(0), "not awaited before the earlier inputs complete");
        }

        private static TResult AssertSucceeded<TResult>(UniTask<TResult> task)
        {
            Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            return task.GetAwaiter().GetResult();
        }

        // ---------------------------------------------------------------- Or(Result, UniTask<Result>)

        [Test]
        public void Or_SuccessReceiver_CompletesAtOnce_AndObservesTheFallback(
            [Values] InputState fallbackState)
        {
            var fallback = Make(fallbackState, Ok);

            var task = Result<int, string>.Success(7).Or(fallback.Task);

            Assert.That(AssertSucceeded(task), Is.EqualTo(Result<int, string>.Success(7)));
            AssertObservedOnce(fallback, fallbackState);
        }

        [Test]
        public void Or_FailureReceiver_StillAwaitsTheFallback()
        {
            var fallback = Make(InputState.Pending, Ok);

            var task = Fail.Or(fallback.Task);

            Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Pending));
            fallback.SetResult(Result<int, string>.Success(9));
            Assert.That(AssertSucceeded(task), Is.EqualTo(Result<int, string>.Success(9)));
            Assert.That(fallback.Reads, Is.EqualTo(1));
        }

        // ---------------------------------------------------------------- Or(UniTask<Result>, UniTask<Result>)

        [Test]
        public void OrTask_SuccessReceiver_ObservesTheFallback(
            [Values(InputState.Succeeded, InputState.Pending)] InputState receiverState,
            [Values] InputState fallbackState)
        {
            var receiver = Make(receiverState, Result<int, string>.Success(7));
            var fallback = Make(fallbackState, Ok);

            var task = receiver.Task.Or(fallback.Task);

            if (receiverState == InputState.Pending)
            {
                Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Pending));
                AssertUntouched(fallback);
                receiver.SetResult(Result<int, string>.Success(7));
            }

            Assert.That(AssertSucceeded(task), Is.EqualTo(Result<int, string>.Success(7)));
            Assert.That(receiver.Reads, Is.EqualTo(1));
            AssertObservedOnce(fallback, fallbackState);
        }

        [Test]
        public void OrTask_FaultedOrCanceledReceiver_PropagatesIt_AndObservesTheFallback(
            [Values(InputState.Faulted, InputState.Canceled)] InputState receiverState,
            [Values] InputState fallbackState)
        {
            var receiver = Make(receiverState, Ok);
            var fallback = Make(fallbackState, Ok);

            var task = receiver.Task.Or(fallback.Task);

            AssertFaultedOrCanceledLike(task, receiver, receiverState);
            AssertObservedOnce(fallback, fallbackState);
        }

        [Test]
        public void OrTask_ReceiverFaultsOrCancelsLater_PropagatesIt_AndObservesTheFallback(
            [Values(InputState.Faulted, InputState.Canceled)] InputState receiverOutcome)
        {
            var receiver = Make(InputState.Pending, Ok);
            var fallback = Make(InputState.Pending, Ok);

            var task = receiver.Task.Or(fallback.Task);

            Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Pending));
            AssertUntouched(fallback);
            if (receiverOutcome == InputState.Faulted) receiver.SetFault();
            else receiver.SetCanceled();

            AssertFaultedOrCanceledLike(task, receiver, receiverOutcome);
            AssertObservedOnce(fallback, InputState.Pending);
        }

        /// <summary>The returned task carries the input's fault (same instance) or cancellation, as in 1.4.1.</summary>
        private static void AssertFaultedOrCanceledLike<TResult, TInput>(UniTask<TResult> task, Input<TInput> input, InputState state)
        {
            Assert.That(input.Reads, Is.EqualTo(1), "the faulted or canceled input was awaited once");
            if (state == InputState.Faulted)
            {
                Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Faulted));
                var ex = Assert.Throws<InvalidOperationException>(() => task.GetAwaiter().GetResult());
                Assert.That(ex, Is.SameAs(input.Fault));
            }
            else
            {
                Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Canceled));
                Assert.Catch<OperationCanceledException>(() => task.GetAwaiter().GetResult());
            }
        }

        // ---------------------------------------------------------------- Combine / CombineValues, fixed arity

        [Test]
        public void CombineValues3_FirstInputFailsFaultsOrCancels_ObservesTheRest(
            [Values(InputState.Succeeded, InputState.Faulted, InputState.Canceled)] InputState firstState,
            [Values] InputState restState)
        {
            // Succeeded here means "completed with a failure Result".
            var r1 = Make(firstState, Fail);
            var r2 = Make(restState, Ok);
            var r3 = Make(restState, Ok);

            var task = Result.CombineValues(r1.Task, r2.Task, r3.Task);

            if (firstState == InputState.Succeeded)
            {
                Assert.That(AssertSucceeded(task), Is.EqualTo(Result<(int, int, int), string>.Failure("e")));
                Assert.That(r1.Reads, Is.EqualTo(1));
            }
            else
            {
                AssertFaultedOrCanceledLike(task, r1, firstState);
            }
            AssertObservedOnce(r2, restState);
            AssertObservedOnce(r3, restState);
        }

        [Test]
        public void Combine3_FirstInputFailsFaultsOrCancels_ObservesTheRest(
            [Values(InputState.Succeeded, InputState.Faulted, InputState.Canceled)] InputState firstState,
            [Values] InputState restState)
        {
            var r1 = Make(firstState, Fail);
            var r2 = Make(restState, Ok);
            var r3 = Make(restState, Ok);

            var task = Result.Combine(r1.Task, r2.Task, r3.Task);

            if (firstState == InputState.Succeeded)
            {
                Assert.That(AssertSucceeded(task), Is.EqualTo(Result<Unit, string>.Failure("e")));
                Assert.That(r1.Reads, Is.EqualTo(1));
            }
            else
            {
                AssertFaultedOrCanceledLike(task, r1, firstState);
            }
            AssertObservedOnce(r2, restState);
            AssertObservedOnce(r3, restState);
        }

        [Test]
        public void CombineValues3_MiddleInputFails_ObservesOnlyTheInputsAfterIt(
            [Values] InputState lastState)
        {
            var r1 = Make(InputState.Succeeded, Ok);
            var r2 = Make(InputState.Succeeded, Result<int, string>.Failure("e2"));
            var r3 = Make(lastState, Ok);

            var task = Result.CombineValues(r1.Task, r2.Task, r3.Task);

            Assert.That(AssertSucceeded(task), Is.EqualTo(Result<(int, int, int), string>.Failure("e2")));
            Assert.That(r1.Reads, Is.EqualTo(1));
            Assert.That(r2.Reads, Is.EqualTo(1));
            AssertObservedOnce(r3, lastState);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combine3_PendingFirstInput_TouchesNothingElseUntilItCompletes(bool values)
        {
            var r1 = Make(InputState.Pending, Ok);
            var r2 = Make(InputState.Faulted, Ok);
            var r3 = Make(InputState.Pending, Ok);

            UniTask<bool> task = values
                ? Result.CombineValues(r1.Task, r2.Task, r3.Task).ContinueWith(r => r.IsSuccess)
                : Result.Combine(r1.Task, r2.Task, r3.Task).ContinueWith(r => r.IsSuccess);

            Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Pending));
            AssertUntouched(r2);
            AssertUntouched(r3);

            r1.SetResult(Fail);

            Assert.That(AssertSucceeded(task), Is.False);
            AssertObservedOnce(r2, InputState.Faulted);
            AssertObservedOnce(r3, InputState.Pending);
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void CombineValues_EveryArity_FirstInputFails_ObservesEveryOtherInput(int arity)
        {
            var inputs = Enumerable.Range(0, arity).Select(i => Make(i == 0 ? InputState.Succeeded : InputState.Faulted, i == 0 ? Fail : Ok)).ToArray();
            var t = inputs.Select(i => i.Task).ToArray();

            bool isFailure;
            switch (arity)
            {
                case 2: isFailure = AssertSucceeded(Result.CombineValues(t[0], t[1])).IsFailure; break;
                case 3: isFailure = AssertSucceeded(Result.CombineValues(t[0], t[1], t[2])).IsFailure; break;
                case 4: isFailure = AssertSucceeded(Result.CombineValues(t[0], t[1], t[2], t[3])).IsFailure; break;
                default: isFailure = AssertSucceeded(Result.CombineValues(t[0], t[1], t[2], t[3], t[4])).IsFailure; break;
            }

            Assert.That(isFailure, Is.True);
            Assert.That(inputs[0].Reads, Is.EqualTo(1));
            foreach (var input in inputs.Skip(1))
                AssertObservedOnce(input, InputState.Faulted);
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void Combine_EveryArity_FirstInputFails_ObservesEveryOtherInput(int arity)
        {
            var inputs = Enumerable.Range(0, arity).Select(i => Make(i == 0 ? InputState.Succeeded : InputState.Faulted, i == 0 ? Fail : Ok)).ToArray();
            var t = inputs.Select(i => i.Task).ToArray();

            Result<Unit, string> result;
            switch (arity)
            {
                case 2: result = AssertSucceeded(Result.Combine(t[0], t[1])); break;
                case 3: result = AssertSucceeded(Result.Combine(t[0], t[1], t[2])); break;
                case 4: result = AssertSucceeded(Result.Combine(t[0], t[1], t[2], t[3])); break;
                default: result = AssertSucceeded(Result.Combine(t[0], t[1], t[2], t[3], t[4])); break;
            }

            Assert.That(result, Is.EqualTo(Result<Unit, string>.Failure("e")));
            Assert.That(inputs[0].Reads, Is.EqualTo(1));
            foreach (var input in inputs.Skip(1))
                AssertObservedOnce(input, InputState.Faulted);
        }

        [Test]
        public void CombineValues3_AllSucceed_AwaitsEachInputExactlyOnce()
        {
            var r1 = Make(InputState.Succeeded, Result<int, string>.Success(1));
            var r2 = Make(InputState.Pending, Ok);
            var r3 = Make(InputState.Succeeded, Result<int, string>.Success(3));

            var task = Result.CombineValues(r1.Task, r2.Task, r3.Task);

            Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Pending));
            AssertUntouched(r3);
            r2.SetResult(Result<int, string>.Success(2));

            Assert.That(AssertSucceeded(task), Is.EqualTo(Result<(int, int, int), string>.Success((1, 2, 3))));
            Assert.That(new[] { r1.Reads, r2.Reads, r3.Reads }, Is.EqualTo(new[] { 1, 1, 1 }));
            Assert.That(_reported, Is.Empty);
        }

        // ---------------------------------------------------------------- params overloads

        [Test]
        public void CombineValuesParams_SecondInputFails_ObservesTheInputsAfterIt(
            [Values] InputState restState)
        {
            var inputs = new[]
            {
                Make(InputState.Succeeded, Ok),
                Make(InputState.Succeeded, Result<int, string>.Failure("e2")),
                Make(restState, Ok),
                Make(restState, Ok),
            };

            var task = Result.CombineValues(inputs.Select(i => i.Task).ToArray());

            var result = AssertSucceeded(task);
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error, Is.EqualTo("e2"));
            Assert.That(inputs[0].Reads, Is.EqualTo(1));
            Assert.That(inputs[1].Reads, Is.EqualTo(1));
            AssertObservedOnce(inputs[2], restState);
            AssertObservedOnce(inputs[3], restState);
        }

        [Test]
        public void CombineParams_SecondInputFails_ObservesTheInputsAfterIt(
            [Values] InputState restState)
        {
            var inputs = new[]
            {
                Make(InputState.Succeeded, UnitOk),
                Make(InputState.Succeeded, UnitFail),
                Make(restState, UnitOk),
                Make(restState, UnitOk),
            };

            var task = Result.Combine(inputs.Select(i => i.Task).ToArray());

            Assert.That(AssertSucceeded(task), Is.EqualTo(UnitFail));
            Assert.That(inputs[0].Reads, Is.EqualTo(1));
            Assert.That(inputs[1].Reads, Is.EqualTo(1));
            AssertObservedOnce(inputs[2], restState);
            AssertObservedOnce(inputs[3], restState);
        }

        [Test]
        public void CombineParams_FirstInputFaults_PropagatesIt_AndObservesTheRest()
        {
            var inputs = new[]
            {
                Make(InputState.Faulted, UnitOk),
                Make(InputState.Pending, UnitOk),
                Make(InputState.Faulted, UnitOk),
            };

            var task = Result.Combine(inputs.Select(i => i.Task).ToArray());

            AssertFaultedOrCanceledLike(task, inputs[0], InputState.Faulted);
            AssertObservedOnce(inputs[1], InputState.Pending);
            AssertObservedOnce(inputs[2], InputState.Faulted);
        }

        [Test]
        public void CombineValuesParams_AllSucceed_AwaitsEachInputExactlyOnce()
        {
            var inputs = Enumerable.Range(1, 4).Select(i => Make(InputState.Succeeded, Result<int, string>.Success(i))).ToArray();

            var task = Result.CombineValues(inputs.Select(i => i.Task).ToArray());

            Assert.That(AssertSucceeded(task).Value, Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(inputs.Select(i => i.Reads), Is.EqualTo(new[] { 1, 1, 1, 1 }));
            Assert.That(_reported, Is.Empty);
        }
    }
}
#endif
