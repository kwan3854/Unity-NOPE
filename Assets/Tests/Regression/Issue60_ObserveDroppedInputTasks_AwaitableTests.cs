#if NOPE_AWAITABLE
using System;
using System.Linq;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NOPE.Tests.Regression
{
    /// <summary>
    /// #60 (option 1), <see cref="Awaitable"/> flavor: <c>Or(…, awaitable)</c> and the asynchronous <c>Combine</c> /
    /// <c>CombineValues</c> await and discard every input they do not await. Unity's <see cref="Awaitable"/> exposes no
    /// way to count reads, so these tests pin what must not change (outcome, the moment of completion, the fault
    /// instance) and that observing a dropped input, now or when it completes later, throws and logs nothing.
    /// Inputs come from <see cref="AwaitableCompletionSource{T}"/> and are completed by the test; nothing suspends.
    /// </summary>
    public class Issue60_ObserveDroppedInputTasks_AwaitableTests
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

        private sealed class Input<T>
        {
            private readonly AwaitableCompletionSource<T> _source = new AwaitableCompletionSource<T>();

            public Exception Fault { get; } = new InvalidOperationException("input fault");
            public Awaitable<T> Task => _source.Awaitable;

            public void SetResult(T value) => _source.SetResult(value);
            public void SetFault() => _source.SetException(Fault);
            public void SetCanceled() => _source.SetCanceled();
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

        /// <summary>A dropped input that is still pending completes later (with a fault): nothing may throw or log.</summary>
        private static void CompleteLater<T>(Input<T> dropped, InputState state)
        {
            if (state == InputState.Pending)
                dropped.SetFault();
            LogAssert.NoUnexpectedReceived();
        }

        private static TResult AssertSucceeded<TResult>(Awaitable<TResult> task)
        {
            var awaiter = task.GetAwaiter();
            Assert.That(awaiter.IsCompleted, Is.True, "completes synchronously, as in 1.4.1");
            return awaiter.GetResult();
        }

        private static void AssertFaultedOrCanceledLike<TResult, TInput>(Awaitable<TResult> task, Input<TInput> input, InputState state)
        {
            var awaiter = task.GetAwaiter();
            Assert.That(awaiter.IsCompleted, Is.True);
            if (state == InputState.Faulted)
            {
                var ex = Assert.Throws<InvalidOperationException>(() => awaiter.GetResult());
                Assert.That(ex, Is.SameAs(input.Fault));
            }
            else
            {
                Assert.Catch<OperationCanceledException>(() => awaiter.GetResult());
            }
        }

        [Test]
        public void Or_SuccessReceiver_CompletesAtOnce_AndDropsTheFallbackQuietly([Values] InputState fallbackState)
        {
            var fallback = Make(fallbackState, Ok);

            var task = Result<int, string>.Success(7).Or(fallback.Task);

            Assert.That(AssertSucceeded(task), Is.EqualTo(Result<int, string>.Success(7)));
            CompleteLater(fallback, fallbackState);
        }

        [Test]
        public void OrTask_SuccessReceiver_CompletesWithTheReceiver([Values] InputState fallbackState)
        {
            var receiver = Make(InputState.Pending, Ok);
            var fallback = Make(fallbackState, Ok);

            var task = receiver.Task.Or(fallback.Task);

            Assert.That(task.GetAwaiter().IsCompleted, Is.False, "waits for the receiver");
            receiver.SetResult(Result<int, string>.Success(7));
            Assert.That(AssertSucceeded(task), Is.EqualTo(Result<int, string>.Success(7)));
            CompleteLater(fallback, fallbackState);
        }

        [Test]
        public void OrTask_FaultedReceiver_PropagatesTheSameException([Values] InputState fallbackState)
        {
            var receiver = Make(InputState.Faulted, Ok);
            var fallback = Make(fallbackState, Ok);

            var task = receiver.Task.Or(fallback.Task);

            AssertFaultedOrCanceledLike(task, receiver, InputState.Faulted);
            CompleteLater(fallback, fallbackState);
        }

        [Test]
        public void OrTask_FailureReceiver_StillAwaitsTheFallback()
        {
            var receiver = Make(InputState.Succeeded, Fail);
            var fallback = Make(InputState.Pending, Ok);

            var task = receiver.Task.Or(fallback.Task);

            Assert.That(task.GetAwaiter().IsCompleted, Is.False, "waits for the fallback");
            fallback.SetResult(Result<int, string>.Success(9));
            Assert.That(AssertSucceeded(task), Is.EqualTo(Result<int, string>.Success(9)));
        }

        [Test]
        public void Combine3_FirstInputFailsFaultsOrCancels_SameOutcome(
            [Values(InputState.Succeeded, InputState.Faulted, InputState.Canceled)] InputState firstState,
            [Values] InputState restState)
        {
            var r1 = Make(firstState, Fail);
            var r2 = Make(restState, Ok);
            var r3 = Make(restState, Ok);

            var task = Result.Combine(r1.Task, r2.Task, r3.Task);

            if (firstState == InputState.Succeeded)
                Assert.That(AssertSucceeded(task), Is.EqualTo(Result<Unit, string>.Failure("e")));
            else
                AssertFaultedOrCanceledLike(task, r1, firstState);
            CompleteLater(r2, restState);
            CompleteLater(r3, restState);
        }

        [Test]
        public void CombineValuesParams_SecondInputFails_SameOutcome([Values] InputState restState)
        {
            var inputs = new[]
            {
                Make(InputState.Succeeded, Ok),
                Make(InputState.Succeeded, Result<int, string>.Failure("e2")),
                Make(restState, Ok),
                Make(restState, Ok),
            };

            var result = AssertSucceeded(Result.CombineValues(inputs.Select(i => i.Task).ToArray()));

            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error, Is.EqualTo("e2"));
            CompleteLater(inputs[2], restState);
            CompleteLater(inputs[3], restState);
        }

        [Test]
        public void CombineValues3_AllSucceed_SameValues()
        {
            var r1 = Make(InputState.Succeeded, Result<int, string>.Success(1));
            var r2 = Make(InputState.Pending, Ok);
            var r3 = Make(InputState.Succeeded, Result<int, string>.Success(3));

            var task = Result.CombineValues(r1.Task, r2.Task, r3.Task);

            Assert.That(task.GetAwaiter().IsCompleted, Is.False, "waits for the second input");
            r2.SetResult(Result<int, string>.Success(2));
            Assert.That(AssertSucceeded(task), Is.EqualTo(Result<(int, int, int), string>.Success((1, 2, 3))));
        }
    }
}
#endif
