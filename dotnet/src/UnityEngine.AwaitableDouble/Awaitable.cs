// Behavioral test double of UnityEngine.Awaitable for running the Awaitable half of NOPE on plain .NET.
// It models the parts of Unity's contract that NOPE's code and tests depend on:
//   * completion runs the continuation inline (as Unity does on the main thread),
//   * an Awaitable may be awaited ONCE. Unity returns the instance to a pool after GetResult, so a
//     second await is a use-after-free there; the double throws instead, which turns that bug into
//     a test failure,
//   * AwaitableCompletionSource / AwaitableCompletionSource<T>, Cancel(), faulted and canceled states,
//   * an exception that ends an async method is rethrown by the await as the same instance, also an
//     OperationCanceledException; only Cancel() / SetCanceled() create a new one.
// It does not model the PlayerLoop (NextFrameAsync etc.), threads, or pooling itself.
using System;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace UnityEngine
{
    internal enum AwaitableState
    {
        Pending,
        Succeeded,
        Faulted,
        Canceled,
    }

    internal sealed class AwaitableCore
    {
        private AwaitableState _state;
        private ExceptionDispatchInfo _error;
        private Action _continuation;
        private bool _resultTaken;

        public bool IsCompleted => _state != AwaitableState.Pending;

        public bool TryComplete(AwaitableState state, Exception error)
        {
            if (_state != AwaitableState.Pending) return false;
            _state = state;
            if (error != null) _error = ExceptionDispatchInfo.Capture(error);
            var continuation = _continuation;
            _continuation = null;
            continuation?.Invoke();
            return true;
        }

        public void OnCompleted(Action continuation)
        {
            if (_resultTaken || _continuation != null)
                throw new InvalidOperationException("Awaitable double: awaited more than once. A Unity Awaitable is pooled and can be awaited only once.");
            if (IsCompleted) continuation();
            else _continuation = continuation;
        }

        public void GetResult()
        {
            if (_resultTaken)
                throw new InvalidOperationException("Awaitable double: awaited more than once. A Unity Awaitable is pooled and can be awaited only once.");
            if (_state == AwaitableState.Pending)
                throw new InvalidOperationException("Awaitable double: GetResult called before completion.");
            _resultTaken = true;
            if (_state == AwaitableState.Faulted) _error.Throw();
            if (_state == AwaitableState.Canceled) throw new OperationCanceledException();
        }
    }

    internal sealed class StateMachineBox<TStateMachine> where TStateMachine : IAsyncStateMachine
    {
        public TStateMachine StateMachine;

        public void MoveNext() => StateMachine.MoveNext();
    }

    [AsyncMethodBuilder(typeof(AwaitableAsyncMethodBuilder))]
    public class Awaitable
    {
        internal readonly AwaitableCore Core = new AwaitableCore();

        public bool IsCompleted => Core.IsCompleted;

        public void Cancel() => Core.TryComplete(AwaitableState.Canceled, null);

        public Awaiter GetAwaiter() => new Awaiter(this);

        public readonly struct Awaiter : INotifyCompletion
        {
            private readonly Awaitable _awaitable;

            internal Awaiter(Awaitable awaitable)
            {
                _awaitable = awaitable;
            }

            public bool IsCompleted => _awaitable.Core.IsCompleted;

            public void OnCompleted(Action continuation) => _awaitable.Core.OnCompleted(continuation);

            public void GetResult() => _awaitable.Core.GetResult();
        }

        public struct AwaitableAsyncMethodBuilder
        {
            private Awaitable _awaitable;
            private Action _moveNext;

            public static AwaitableAsyncMethodBuilder Create() => default;

            public Awaitable Task => _awaitable ??= new Awaitable();

            public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
            {
                stateMachine.MoveNext();
            }

            public void SetStateMachine(IAsyncStateMachine stateMachine)
            {
            }

            public void SetResult() => Task.Core.TryComplete(AwaitableState.Succeeded, null);

            // As in Unity: the exception is stored and rethrown as it is, also an
            // OperationCanceledException (the same instance comes out of the await).
            public void SetException(Exception exception) => Task.Core.TryComplete(AwaitableState.Faulted, exception);

            public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
                where TAwaiter : INotifyCompletion
                where TStateMachine : IAsyncStateMachine
            {
                awaiter.OnCompleted(GetMoveNext(ref stateMachine));
            }

            public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
                where TAwaiter : ICriticalNotifyCompletion
                where TStateMachine : IAsyncStateMachine
            {
                awaiter.UnsafeOnCompleted(GetMoveNext(ref stateMachine));
            }

            private Action GetMoveNext<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
            {
                if (_moveNext == null)
                {
                    // Create the shared pieces before the state machine is copied into the box,
                    // so the boxed copy of this builder refers to the same Awaitable and delegate.
                    _ = Task;
                    var box = new StateMachineBox<TStateMachine>();
                    _moveNext = box.MoveNext;
                    box.StateMachine = stateMachine;
                }

                return _moveNext;
            }
        }

        public struct AwaitableAsyncMethodBuilder<T>
        {
            private Awaitable<T> _awaitable;
            private Action _moveNext;

            public static AwaitableAsyncMethodBuilder<T> Create() => default;

            public Awaitable<T> Task => _awaitable ??= new Awaitable<T>();

            public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
            {
                stateMachine.MoveNext();
            }

            public void SetStateMachine(IAsyncStateMachine stateMachine)
            {
            }

            public void SetResult(T result)
            {
                Task.Result = result;
                Task.Core.TryComplete(AwaitableState.Succeeded, null);
            }

            // As in Unity: the exception is stored and rethrown as it is, also an
            // OperationCanceledException (the same instance comes out of the await).
            public void SetException(Exception exception) => Task.Core.TryComplete(AwaitableState.Faulted, exception);

            public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
                where TAwaiter : INotifyCompletion
                where TStateMachine : IAsyncStateMachine
            {
                awaiter.OnCompleted(GetMoveNext(ref stateMachine));
            }

            public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
                where TAwaiter : ICriticalNotifyCompletion
                where TStateMachine : IAsyncStateMachine
            {
                awaiter.UnsafeOnCompleted(GetMoveNext(ref stateMachine));
            }

            private Action GetMoveNext<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
            {
                if (_moveNext == null)
                {
                    _ = Task;
                    var box = new StateMachineBox<TStateMachine>();
                    _moveNext = box.MoveNext;
                    box.StateMachine = stateMachine;
                }

                return _moveNext;
            }
        }
    }

    [AsyncMethodBuilder(typeof(Awaitable.AwaitableAsyncMethodBuilder<>))]
    public class Awaitable<T>
    {
        internal readonly AwaitableCore Core = new AwaitableCore();
        internal T Result;

        public void Cancel() => Core.TryComplete(AwaitableState.Canceled, null);

        public Awaiter GetAwaiter() => new Awaiter(this);

        public readonly struct Awaiter : INotifyCompletion
        {
            private readonly Awaitable<T> _awaitable;

            internal Awaiter(Awaitable<T> awaitable)
            {
                _awaitable = awaitable;
            }

            public bool IsCompleted => _awaitable.Core.IsCompleted;

            public void OnCompleted(Action continuation) => _awaitable.Core.OnCompleted(continuation);

            public T GetResult()
            {
                _awaitable.Core.GetResult();
                return _awaitable.Result;
            }
        }
    }

    public class AwaitableCompletionSource
    {
        public Awaitable Awaitable { get; private set; } = new Awaitable();

        public void SetResult() => Require(TrySetResult());

        public void SetCanceled() => Require(TrySetCanceled());

        public void SetException(Exception exception) => Require(TrySetException(exception));

        public bool TrySetResult() => Awaitable.Core.TryComplete(AwaitableState.Succeeded, null);

        public bool TrySetCanceled() => Awaitable.Core.TryComplete(AwaitableState.Canceled, null);

        public bool TrySetException(Exception exception) => Awaitable.Core.TryComplete(AwaitableState.Faulted, exception);

        public void Reset() => Awaitable = new Awaitable();

        private static void Require(bool transitioned)
        {
            if (!transitioned) throw new InvalidOperationException("Can't raise completion of the same Awaitable twice");
        }
    }

    public class AwaitableCompletionSource<T>
    {
        public Awaitable<T> Awaitable { get; private set; } = new Awaitable<T>();

        public void SetResult(in T value) => Require(TrySetResult(value));

        public void SetCanceled() => Require(TrySetCanceled());

        public void SetException(Exception exception) => Require(TrySetException(exception));

        public bool TrySetResult(in T value)
        {
            if (Awaitable.Core.IsCompleted) return false;
            Awaitable.Result = value;
            return Awaitable.Core.TryComplete(AwaitableState.Succeeded, null);
        }

        public bool TrySetCanceled() => Awaitable.Core.TryComplete(AwaitableState.Canceled, null);

        public bool TrySetException(Exception exception) => Awaitable.Core.TryComplete(AwaitableState.Faulted, exception);

        public void Reset() => Awaitable = new Awaitable<T>();

        private static void Require(bool transitioned)
        {
            if (!transitioned) throw new InvalidOperationException("Can't raise completion of the same Awaitable twice");
        }
    }
}
