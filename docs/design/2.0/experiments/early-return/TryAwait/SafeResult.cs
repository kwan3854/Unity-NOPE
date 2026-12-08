// Alternative early-return mechanism for comparison: unwind the state machine by throwing
// a pre-allocated sentinel exception from Awaiter.GetResult(), then catch it in Builder.SetException.
//
// Pro: `using` blocks and `try / finally` blocks DO execute when short-circuiting!
// Con 1: A user's `catch (Exception)` inside the method accidentally intercepts the sentinel exception!
// Con 2: Every failure pays CLR/IL2CPP exception throw+unwind cost (hundreds/thousands of ns/op)
//        and breaks debugger "break on thrown exceptions" ergonomics.
using System;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace TryAwait
{
    internal sealed class ShortCircuitSentinelException : Exception
    {
        public static readonly ShortCircuitSentinelException Instance = new ShortCircuitSentinelException();
        private ShortCircuitSentinelException() : base("Internal NOPE short-circuit sentinel") { }
    }

    internal static class SentinelSink
    {
        [ThreadStatic] public static Error Error;
    }

    [AsyncMethodBuilder(typeof(SafeResultBuilder<>))]
    public readonly struct SafeResult<T>
    {
        private readonly T _value;
        private readonly Error _error;
        private readonly bool _ok;

        private SafeResult(T value, Error error, bool ok) { _value = value; _error = error; _ok = ok; }

        public static SafeResult<T> Success(T value) => new SafeResult<T>(value, default, true);
        public static SafeResult<T> Failure(Error error) => new SafeResult<T>(default, error, false);

        public bool IsSuccess => _ok;
        public T Value => _ok ? _value : throw new InvalidOperationException("Failure: " + _error);
        public Error Error => !_ok ? _error : throw new InvalidOperationException("Success");

        public Awaiter GetAwaiter() => new Awaiter(this);

        public readonly struct Awaiter : ICriticalNotifyCompletion
        {
            private readonly SafeResult<T> _r;
            public Awaiter(SafeResult<T> r) => _r = r;

            // Always completes synchronously; failure throws cached sentinel inside GetResult()
            // so the CLR unwinds `using` / `try-finally` blocks before reaching Builder.SetException.
            public bool IsCompleted => true;

            public T GetResult()
            {
                if (_r._ok) return _r._value;
                SentinelSink.Error = _r._error;
                throw ShortCircuitSentinelException.Instance;
            }

            public void OnCompleted(Action continuation) => throw Sink.Misuse();
            public void UnsafeOnCompleted(Action continuation) => throw Sink.Misuse();
        }
    }

    public struct SafeResultBuilder<T>
    {
        private SafeResult<T> _result;
        private ExceptionDispatchInfo _exception;

        public static SafeResultBuilder<T> Create() => default;

        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
            => stateMachine.MoveNext();

        public void SetStateMachine(IAsyncStateMachine stateMachine) { }
        public void SetResult(T value) => _result = SafeResult<T>.Success(value);

        public void SetException(Exception exception)
        {
            if (ReferenceEquals(exception, ShortCircuitSentinelException.Instance))
            {
                _result = SafeResult<T>.Failure(SentinelSink.Error);
                return;
            }
            _exception = ExceptionDispatchInfo.Capture(exception);
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion where TStateMachine : IAsyncStateMachine
            => throw new InvalidOperationException("SafeResult<T> cannot suspend asynchronously.");

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion where TStateMachine : IAsyncStateMachine
            => throw new InvalidOperationException("SafeResult<T> cannot suspend asynchronously.");

        public SafeResult<T> Task
        {
            get
            {
                _exception?.Throw();
                return _result;
            }
        }
    }
}
