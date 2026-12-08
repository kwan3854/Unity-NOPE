// Prototype: Rust's `?` emulated with C# 9 `await` on a one-parameter result type.
//
//   async Result<Profile> Load(string json)
//   {
//       var dto   = await Parse(json);        // returns early with the failure, like `?`
//       var name  = await ValidName(dto);
//       return new Profile(name, dto.Level);
//   }
//
// The compiler only accepts task-like types of arity one whose builder is not nested in a generic type
// (CS1983 / CS8940, see ArityProbe.cs and NestedProbe.cs), so this works for Result<T> with a fixed error
// type (here the lightweight Error struct) and not for Result<T, E>.
//
// Mechanism: awaiting a failed Result reports IsCompleted == false. The builder below recognises the
// awaiter type (a static per-type flag, computed once), asks it for the error through a [ThreadStatic] slot,
// stores the failure as the method's result and never resumes the state machine. No boxing, no exception,
// no allocation; the state machine stays a struct on the stack.
using System;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace TryAwait
{
    /// <summary>A small error value: a code, a message, and the place it was created (caller info, compile-time constants).</summary>
    public readonly struct Error
    {
        public readonly int Code;
        public readonly string Message;
        public readonly string File;
        public readonly int Line;

        public Error(int code, string message, string file = null, int line = 0)
        {
            Code = code; Message = message; File = file; Line = line;
        }

        public static Error New(int code, string message,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) => new Error(code, message, file, line);

        public override string ToString() => $"E{Code}: {Message}";
    }

    internal interface IShortCircuitAwaiter { }

    /// <summary>Per-awaiter-type flag. Reflection on types only, which IL2CPP supports.</summary>
    internal static class ShortCircuit<TAwaiter>
    {
        public static readonly bool Is = typeof(IShortCircuitAwaiter).IsAssignableFrom(typeof(TAwaiter));
    }

    /// <summary>Hand-off between a short-circuit awaiter and the builder, on the current thread.</summary>
    internal static class Sink
    {
        // Marker continuations: only the NOPE builders pass these to UnsafeOnCompleted.
        public static readonly Action Probe = () => { };
        public static readonly Action Attach = () => { };

        [ThreadStatic] public static int State;          // 0 none, 1 failed, 2 pending
        [ThreadStatic] public static Error Error;
        [ThreadStatic] public static IShortCircuitTarget Target;

        public static Exception Misuse() => new InvalidOperationException(
            "A Result was awaited outside an `async Result<T>` / `async ResultTask<T>` method. " +
            "Use Match, TryGetValue or `await task` that returns the Result instead.");
    }

    internal interface IShortCircuitTarget
    {
        void Resume();
        void Fail(in Error error);
    }

    [AsyncMethodBuilder(typeof(ResultBuilder<>))]
    public readonly struct Result<T>
    {
        private readonly T _value;
        private readonly Error _error;
        private readonly bool _ok;

        private Result(T value, Error error, bool ok) { _value = value; _error = error; _ok = ok; }

        public static Result<T> Success(T value) => new Result<T>(value, default, true);
        public static Result<T> Failure(Error error) => new Result<T>(default, error, false);

        public bool IsSuccess => _ok;
        public T Value => _ok ? _value : throw new InvalidOperationException("Failure: " + _error);
        public Error Error => !_ok ? _error : throw new InvalidOperationException("Success");

        public bool TryGetValue(out T value, out Error error)
        {
            value = _value; error = _error; return _ok;
        }

        public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<Error, TOut> onFailure) => _ok ? onSuccess(_value) : onFailure(_error);

        public static implicit operator Result<T>(Error error) => Failure(error);

        public Awaiter GetAwaiter() => new Awaiter(this);

        public override string ToString() => _ok ? $"Success({_value})" : $"Failure({_error})";

        public readonly struct Awaiter : ICriticalNotifyCompletion, IShortCircuitAwaiter
        {
            private readonly Result<T> _r;
            public Awaiter(Result<T> r) => _r = r;

            public bool IsCompleted => _r._ok;          // a failure "never completes": the builder ends the method
            public T GetResult() => _r._value;

            public void OnCompleted(Action continuation) => UnsafeOnCompleted(continuation);

            public void UnsafeOnCompleted(Action continuation)
            {
                if (!ReferenceEquals(continuation, Sink.Probe)) throw Sink.Misuse();
                Sink.State = 1;
                Sink.Error = _r._error;
            }
        }
    }

    public static class Result
    {
        public static Result<T> Success<T>(T value) => Result<T>.Success(value);
        public static Result<T> Failure<T>(Error error) => Result<T>.Failure(error);

        /// <summary>`await Result.Fail(e)` inside an async Result method: an explicit early return with a failure.</summary>
        public static Result<Unit> Fail(Error error) => Result<Unit>.Failure(error);
    }

    public readonly struct Unit { }

    /// <summary>
    /// Synchronous builder: the method runs to completion inside Start. Awaiting anything that is not a
    /// NOPE result throws, so an `async Result<T>` method can never suspend.
    /// </summary>
    public struct ResultBuilder<T>
    {
        private Result<T> _result;
        private ExceptionDispatchInfo _exception;

        public static ResultBuilder<T> Create() => default;

        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
            => stateMachine.MoveNext();

        public void SetStateMachine(IAsyncStateMachine stateMachine) { }

        public void SetResult(T value) => _result = Result<T>.Success(value);

        // Bugs are exceptions: they leave the method synchronously, with their original stack trace.
        public void SetException(Exception exception) => _exception = ExceptionDispatchInfo.Capture(exception);

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion where TStateMachine : IAsyncStateMachine
            => throw new InvalidOperationException("An `async Result<T>` method cannot await a real asynchronous operation; use `async ResultTask<T>`.");

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion where TStateMachine : IAsyncStateMachine
        {
            if (!ShortCircuit<TAwaiter>.Is)
                throw new InvalidOperationException("An `async Result<T>` method cannot await a real asynchronous operation; use `async ResultTask<T>`.");
            Sink.State = 0;
            awaiter.UnsafeOnCompleted(Sink.Probe);       // constrained call on a struct: no boxing
            if (Sink.State != 1)
                throw new InvalidOperationException("An `async Result<T>` method cannot await a pending ResultTask; use `async ResultTask<T>`.");
            _result = Result<T>.Failure(Sink.Error);
            // The state machine is not resumed: this is the early return.
        }

        public Result<T> Task
        {
            get
            {
                _exception?.Throw();
                return _result;
            }
        }
    }
}
