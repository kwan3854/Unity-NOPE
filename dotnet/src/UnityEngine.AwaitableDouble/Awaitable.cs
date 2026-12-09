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
// It adds two things Unity does not have, both under NOPE.AwaitableDouble:
//   * UnobservedAwaitable reports the fault of an async method that nobody read, so that gate 9 sees it
//     in the Awaitable flavor on .NET,
//   * AwaitableObservation reports whether anything has subscribed to (OnCompleted) or read (GetResult)
//     an Awaitable, so tests can assert that an unawaited input was neither awaited nor observed (X3).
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
        private bool _observed;
        private UnobservedFault _unobserved;

        public bool IsCompleted => _state != AwaitableState.Pending;

        public bool Observed => _observed;

        /// <summary>
        /// Completes with the exception that ended an async method (the builders' SetException). Unlike a
        /// fault set through a completion source, it is reported when the Awaitable is collected without
        /// anyone reading it (<see cref="NOPE.AwaitableDouble.UnobservedAwaitable"/>), except a cancellation.
        /// </summary>
        public void FailAsyncMethod(Exception error)
        {
            if (_state == AwaitableState.Pending && !(error is OperationCanceledException)) _unobserved = new UnobservedFault(error);
            TryComplete(AwaitableState.Faulted, error);
        }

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
            _observed = true;
            if (IsCompleted) continuation();
            else _continuation = continuation;
        }

        public void GetResult()
        {
            if (_resultTaken)
                throw new InvalidOperationException("Awaitable double: awaited more than once. A Unity Awaitable is pooled and can be awaited only once.");
            if (_state == AwaitableState.Pending)
                throw new InvalidOperationException("Awaitable double: GetResult called before completion.");
            _observed = true;
            _resultTaken = true;
            if (_unobserved != null)
            {
                GC.SuppressFinalize(_unobserved);
                _unobserved = null;
            }

            if (_state == AwaitableState.Faulted) _error.Throw();
            if (_state == AwaitableState.Canceled) throw new OperationCanceledException();
        }
    }

    /// <summary>
    /// Held only by the <see cref="AwaitableCore"/> of a faulted async method until its result is read. When
    /// the core is collected first, the finalizer reports the exception, as Task's exception holder does.
    /// </summary>
    internal sealed class UnobservedFault
    {
        private readonly Exception _error;

        public UnobservedFault(Exception error)
        {
            _error = error;
        }

        ~UnobservedFault()
        {
            NOPE.AwaitableDouble.UnobservedAwaitable.Report(_error);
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
            public void SetException(Exception exception) => Task.Core.FailAsyncMethod(exception);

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
            public void SetException(Exception exception) => Task.Core.FailAsyncMethod(exception);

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

namespace NOPE.AwaitableDouble
{
    /// <summary>
    /// Not part of Unity, which reports nothing when an async Awaitable method faults and nobody awaits it.
    /// The double raises <see cref="UnobservedException"/> on the finalizer thread when the garbage collector
    /// collects such an Awaitable, as TaskScheduler.UnobservedTaskException does for a Task. Only the faults
    /// of async methods are reported: not a cancellation (OperationCanceledException, as for a Task), and not
    /// a fault set through AwaitableCompletionSource (the kit's ManualAwaitable inputs, which a library may
    /// correctly leave unawaited). The suite's UnobservedExceptionFixture subscribes (gate 9).
    /// </summary>
    public static class UnobservedAwaitable
    {
        public static event Action<Exception> UnobservedException;

        internal static void Report(Exception error)
        {
            UnobservedException?.Invoke(error);
        }
    }

    /// <summary>
    /// Not part of Unity, where <c>UnityEngine.Awaitable</c> is opaque. Reports whether anything has
    /// called <c>OnCompleted</c> or <c>GetResult</c> on the double's <c>Awaitable</c>, so the suite's
    /// <c>ManualAwaitable.Observed</c> can verify that an ignored input (such as <c>Result.Or</c>'s
    /// fallback on success, X3 / #60) was neither awaited nor observed without touching the instance again.
    /// </summary>
    public static class AwaitableObservation
    {
        public static bool IsObserved(UnityEngine.Awaitable awaitable) => awaitable != null && awaitable.Core.Observed;

        public static bool IsObserved<T>(UnityEngine.Awaitable<T> awaitable) => awaitable != null && awaitable.Core.Observed;
    }
}
