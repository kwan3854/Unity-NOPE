// Pooled async task-like result type (`ResultTask<T>`) for NOPE 2.0 early-return prototype.
// Deliberately C# 9 (<LangVersion>9.0</LangVersion>) so it compiles under Unity 6.
//
// Inside an `async ResultTask<T>` method you can:
//   - `await otherResult`      (Result<U>): sync happy path 0 B; failure short-circuits immediately.
//   - `await otherResultTask`  (ResultTask<U>): sync happy/failure 0 B; pending attaches without boxing;
//                              async failure short-circuits immediately; exceptions/OCE propagate as exceptions.
//   - `await task`             (Task / Task<U> / ValueTask / any standard awaitable): suspends via pooled runner;
//                              OperationCanceledException stays cancellation; bugs stay exceptions.
//
// Outside an `async ResultTask<T>` method (e.g. in `async Task`), call `await resultTask.AsResult()`
// to obtain `Result<T>` (returning Success/Failure as data while rethrowing cancellation and bugs).
// Directly awaiting `ResultTask<T>` in a regular `async Task` throws Sink.Misuse().
using System;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace TryAwait
{
    internal enum ResultTaskStatus : byte
    {
        Pending = 0,
        Succeeded = 1,
        Failed = 2,
        Faulted = 3
    }

    /// <summary>
    /// Base pooled completion source shared by ResultTaskSource&lt;T&gt; and StateMachineRunner&lt;TSM, T&gt;.
    /// </summary>
    internal abstract class ResultTaskSource<T>
    {
        private static readonly object SentinelCompleted = new object();

        // Holds either null, IShortCircuitTarget (short-circuit awaiter), Action (AsResult awaiter),
        // or SentinelCompleted.
        private object _continuation;
        private byte _status;
        private T _value;
        private Error _error;
        private ExceptionDispatchInfo _exception;
        private short _token;

        public short Token => _token;

        protected void ResetCore()
        {
            _continuation = null;
            _status = (byte)ResultTaskStatus.Pending;
            _value = default;
            _error = default;
            _exception = null;
            unchecked { _token++; }
        }

        protected abstract void ReturnToPool();

        private void ValidateToken(short token)
        {
            if (token != _token)
                throw new InvalidOperationException("ResultTask was awaited more than once or accessed after completion.");
        }

        public ResultTaskStatus GetStatus(short token)
        {
            ValidateToken(token);
            return (ResultTaskStatus)Volatile.Read(ref _status);
        }

        public bool TryCompleteSuccess(T value)
        {
            _value = value;
            Volatile.Write(ref _status, (byte)ResultTaskStatus.Succeeded);
            var cont = Interlocked.Exchange(ref _continuation, SentinelCompleted);
            if (cont == null || ReferenceEquals(cont, SentinelCompleted)) return true;

            if (cont is IShortCircuitTarget target)
                target.Resume();
            else if (cont is Action action)
                action();
            return true;
        }

        public bool TryCompleteFailure(in Error error)
        {
            _error = error;
            Volatile.Write(ref _status, (byte)ResultTaskStatus.Failed);
            var cont = Interlocked.Exchange(ref _continuation, SentinelCompleted);
            if (cont == null || ReferenceEquals(cont, SentinelCompleted)) return true;

            if (cont is IShortCircuitTarget target)
            {
                // Outer will short-circuit without calling GetResult(); copy error and recycle now.
                var err = _error;
                ReturnToPool();
                target.Fail(in err);
            }
            else if (cont is Action action)
            {
                // AsResult() caller will call GetResultAsResult(token), which recycles this source.
                action();
            }
            return true;
        }

        public bool TryCompleteException(Exception exception)
        {
            _exception = ExceptionDispatchInfo.Capture(exception);
            Volatile.Write(ref _status, (byte)ResultTaskStatus.Faulted);
            var cont = Interlocked.Exchange(ref _continuation, SentinelCompleted);
            if (cont == null || ReferenceEquals(cont, SentinelCompleted)) return true;

            if (cont is IShortCircuitTarget target)
                target.Resume();
            else if (cont is Action action)
                action();
            return true;
        }

        public T GetValueOrThrow(short token)
        {
            ValidateToken(token);
            var status = (ResultTaskStatus)Volatile.Read(ref _status);
            if (status == ResultTaskStatus.Succeeded)
            {
                var value = _value;
                ReturnToPool();
                return value;
            }
            if (status == ResultTaskStatus.Faulted)
            {
                var edi = _exception;
                ReturnToPool();
                edi.Throw();
            }
            throw new InvalidOperationException("ResultTask is not in a value/faulted state: " + status);
        }

        public Error ConsumeFailure(short token)
        {
            ValidateToken(token);
            var err = _error;
            ReturnToPool();
            return err;
        }

        public Result<T> GetResultAsResult(short token)
        {
            ValidateToken(token);
            var status = (ResultTaskStatus)Volatile.Read(ref _status);
            if (status == ResultTaskStatus.Succeeded)
            {
                var value = _value;
                ReturnToPool();
                return Result<T>.Success(value);
            }
            if (status == ResultTaskStatus.Failed)
            {
                var err = _error;
                ReturnToPool();
                return Result<T>.Failure(err);
            }
            if (status == ResultTaskStatus.Faulted)
            {
                var edi = _exception;
                ReturnToPool();
                edi.Throw();
            }
            throw new InvalidOperationException("ResultTask has not completed yet.");
        }

        public void AttachShortCircuit(short token, IShortCircuitTarget target)
        {
            ValidateToken(token);
            var prev = Interlocked.CompareExchange(ref _continuation, target, null);
            if (ReferenceEquals(prev, SentinelCompleted))
            {
                var status = (ResultTaskStatus)Volatile.Read(ref _status);
                if (status == ResultTaskStatus.Failed)
                {
                    var err = _error;
                    ReturnToPool();
                    target.Fail(in err);
                }
                else
                {
                    target.Resume();
                }
            }
            else if (prev != null)
            {
                throw new InvalidOperationException("Multiple continuations attached to ResultTask.");
            }
        }

        public void OnCompletedForResult(short token, Action continuation)
        {
            ValidateToken(token);
            var prev = Interlocked.CompareExchange(ref _continuation, continuation, null);
            if (ReferenceEquals(prev, SentinelCompleted))
            {
                continuation();
            }
            else if (prev != null)
            {
                throw new InvalidOperationException("Multiple continuations attached to ResultTask.");
            }
        }

        private static byte VolatileReadStatus(ref ResultTaskStatus field)
        {
            // Helper not needed if we cast; keep simple via Unsafe-free property below.
            return (byte)field;
        }
    }

    internal sealed class FaultedResultTaskSource<T> : ResultTaskSource<T>
    {
        private static readonly object Gate = new object();
        private static FaultedResultTaskSource<T> Head;
        private static int Count;
        private FaultedResultTaskSource<T> _next;

        public static FaultedResultTaskSource<T> Rent(Exception exception, out short token)
        {
            FaultedResultTaskSource<T> source;
            lock (Gate)
            {
                source = Head;
                if (source != null)
                {
                    Head = source._next;
                    source._next = null;
                    Count--;
                }
            }
            if (source == null)
                source = new FaultedResultTaskSource<T>();
            token = source.Token;
            source.TryCompleteException(exception);
            return source;
        }

        protected override void ReturnToPool()
        {
            ResetCore();
            lock (Gate)
            {
                if (Count < 64)
                {
                    _next = Head;
                    Head = this;
                    Count++;
                }
            }
        }
    }

    internal abstract class RunnerBase<TResult> : ResultTaskSource<TResult>, IShortCircuitTarget
    {
        public abstract void Resume();

        public void Fail(in Error error)
        {
            TryCompleteFailure(in error);
        }
    }

    internal sealed class StateMachineRunner<TStateMachine, TResult> : RunnerBase<TResult>
        where TStateMachine : IAsyncStateMachine
    {
        // Intrusive singly-linked pool (like UniTask's TaskPool<T>) — 0 B allocation on Rent & Return!
        private static readonly object Gate = new object();
        private static StateMachineRunner<TStateMachine, TResult> Head;
        private static int Count;
        private StateMachineRunner<TStateMachine, TResult> _next;

        public TStateMachine StateMachine;
        public readonly Action MoveNextAction;

        private StateMachineRunner()
        {
            MoveNextAction = MoveNext;
        }

        public static StateMachineRunner<TStateMachine, TResult> RentEmpty(out short token)
        {
            StateMachineRunner<TStateMachine, TResult> runner;
            lock (Gate)
            {
                runner = Head;
                if (runner != null)
                {
                    Head = runner._next;
                    runner._next = null;
                    Count--;
                }
            }
            if (runner == null)
                runner = new StateMachineRunner<TStateMachine, TResult>();
            token = runner.Token;
            return runner;
        }

        private void MoveNext() => StateMachine.MoveNext();

        public override void Resume() => StateMachine.MoveNext();

        protected override void ReturnToPool()
        {
            StateMachine = default;
            ResetCore();
            lock (Gate)
            {
                if (Count < 64)
                {
                    _next = Head;
                    Head = this;
                    Count++;
                }
            }
        }
    }

    [AsyncMethodBuilder(typeof(ResultTaskBuilder<>))]
    public readonly struct ResultTask<T>
    {
        private readonly ResultTaskSource<T> _source;
        private readonly short _token;
        private readonly Result<T> _syncResult;

        internal ResultTask(Result<T> syncResult)
        {
            _source = null;
            _token = 0;
            _syncResult = syncResult;
        }

        internal ResultTask(ResultTaskSource<T> source, short token)
        {
            _source = source;
            _token = token;
            _syncResult = default;
        }

        public static ResultTask<T> FromResult(Result<T> result) => new ResultTask<T>(result);
        public static ResultTask<T> Success(T value) => new ResultTask<T>(Result<T>.Success(value));
        public static ResultTask<T> Failure(Error error) => new ResultTask<T>(Result<T>.Failure(error));

        public Awaiter GetAwaiter() => new Awaiter(this);

        /// <summary>
        /// Bridge for callers in regular `async Task` / `async ValueTask` methods.
        /// Completes with `Result&lt;T&gt;` on Success or Failure; rethrows cancellation and bugs.
        /// </summary>
        public ResultAwaitable AsResult() => new ResultAwaitable(this);

        public readonly struct Awaiter : ICriticalNotifyCompletion, IShortCircuitAwaiter
        {
            private readonly ResultTask<T> _task;
            internal Awaiter(ResultTask<T> task) => _task = task;

            public bool IsCompleted
            {
                get
                {
                    if (_task._source == null)
                        return _task._syncResult.IsSuccess; // sync failure returns false to trigger short-circuit
                    var status = _task._source.GetStatus(_task._token);
                    // Succeeded or Faulted (exception/OCE) completes normally so GetResult() returns or throws.
                    // Pending or Failed returns false so builder probes/attaches/short-circuits.
                    return status == ResultTaskStatus.Succeeded || status == ResultTaskStatus.Faulted;
                }
            }

            public T GetResult()
            {
                if (_task._source == null)
                    return _task._syncResult.Value;
                return _task._source.GetValueOrThrow(_task._token);
            }

            public void OnCompleted(Action continuation) => UnsafeOnCompleted(continuation);

            public void UnsafeOnCompleted(Action continuation)
            {
                if (ReferenceEquals(continuation, Sink.Probe))
                {
                    if (_task._source == null)
                    {
                        Sink.State = 1;
                        Sink.Error = _task._syncResult.Error;
                        return;
                    }
                    var status = _task._source.GetStatus(_task._token);
                    if (status == ResultTaskStatus.Failed)
                    {
                        Sink.State = 1;
                        Sink.Error = _task._source.ConsumeFailure(_task._token);
                    }
                    else if (status == ResultTaskStatus.Pending)
                    {
                        Sink.State = 2;
                    }
                    else
                    {
                        // Completed concurrently as Succeeded or Faulted between IsCompleted and Probe!
                        Sink.State = 3;
                    }
                }
                else if (ReferenceEquals(continuation, Sink.Attach))
                {
                    var target = Sink.Target;
                    Sink.Target = null;
                    _task._source.AttachShortCircuit(_task._token, target);
                }
                else
                {
                    throw Sink.Misuse();
                }
            }
        }

        public readonly struct ResultAwaitable
        {
            private readonly ResultTask<T> _task;
            internal ResultAwaitable(ResultTask<T> task) => _task = task;
            public ResultAwaiter GetAwaiter() => new ResultAwaiter(_task);
        }

        public readonly struct ResultAwaiter : ICriticalNotifyCompletion
        {
            private readonly ResultTask<T> _task;
            internal ResultAwaiter(ResultTask<T> task) => _task = task;

            public bool IsCompleted =>
                _task._source == null || _task._source.GetStatus(_task._token) != ResultTaskStatus.Pending;

            public Result<T> GetResult()
            {
                if (_task._source == null)
                    return _task._syncResult;
                return _task._source.GetResultAsResult(_task._token);
            }

            public void OnCompleted(Action continuation) => UnsafeOnCompleted(continuation);

            public void UnsafeOnCompleted(Action continuation)
            {
                if (_task._source == null)
                {
                    continuation();
                    return;
                }
                _task._source.OnCompletedForResult(_task._token, continuation);
            }
        }
    }

    public struct ResultTaskBuilder<T>
    {
        private RunnerBase<T> _runner;
        private short _runnerToken;
        private Result<T> _syncResult;
        private ResultTaskSource<T> _syncFault;
        private short _syncFaultToken;

        public static ResultTaskBuilder<T> Create() => default;

        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine
            => stateMachine.MoveNext();

        public void SetStateMachine(IAsyncStateMachine stateMachine) { }

        public void SetResult(T value)
        {
            if (_runner != null)
                _runner.TryCompleteSuccess(value);
            else
                _syncResult = Result<T>.Success(value);
        }

        public void SetException(Exception exception)
        {
            if (_runner != null)
                _runner.TryCompleteException(exception);
            else
                _syncFault = FaultedResultTaskSource<T>.Rent(exception, out _syncFaultToken);
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            var runner = EnsureRunner(ref stateMachine);
            awaiter.OnCompleted(runner.MoveNextAction);
        }

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (ShortCircuit<TAwaiter>.Is)
            {
                Sink.State = 0;
                awaiter.UnsafeOnCompleted(Sink.Probe);
                if (Sink.State == 1)
                {
                    // Short-circuit failure!
                    var err = Sink.Error;
                    if (_runner != null)
                        _runner.Fail(in err);
                    else
                        _syncResult = Result<T>.Failure(err);
                    // State machine is NOT resumed: this is the early return.
                    return;
                }
                if (Sink.State == 2)
                {
                    var runner = EnsureRunner(ref stateMachine);
                    Sink.Target = runner;
                    awaiter.UnsafeOnCompleted(Sink.Attach);
                    return;
                }
                if (Sink.State == 3)
                {
                    // Inner completed as Succeeded/Faulted right between IsCompleted and Probe:
                    // attach will immediately call runner.Resume().
                    var runner = EnsureRunner(ref stateMachine);
                    Sink.Target = runner;
                    awaiter.UnsafeOnCompleted(Sink.Attach);
                    return;
                }
                throw new InvalidOperationException("Unexpected short-circuit awaiter probe state: " + Sink.State);
            }

            var r = EnsureRunner(ref stateMachine);
            awaiter.UnsafeOnCompleted(r.MoveNextAction);
        }

        private StateMachineRunner<TStateMachine, T> EnsureRunner<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine
        {
            if (_runner == null)
            {
                var r = StateMachineRunner<TStateMachine, T>.RentEmpty(out _runnerToken);
                // Set _runner on `this` (the builder embedded inside `stateMachine`) BEFORE copying
                // `stateMachine` into `r.StateMachine`, so the heap copy sees the live runner!
                _runner = r;
                r.StateMachine = stateMachine;
                return r;
            }
            return (StateMachineRunner<TStateMachine, T>)_runner;
        }

        public ResultTask<T> Task
        {
            get
            {
                if (_runner != null)
                    return new ResultTask<T>(_runner, _runnerToken);
                if (_syncFault != null)
                    return new ResultTask<T>(_syncFault, _syncFaultToken);
                return new ResultTask<T>(_syncResult);
            }
        }
    }
}
