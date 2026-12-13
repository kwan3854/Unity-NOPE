#if NOPE_UNITASK
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace NOPE.TestKit
{
    /// <summary>
    /// A UniTask the test completes by hand. Continuations run inline inside SetResult / SetException /
    /// SetCanceled, so a test controls exactly when the code under test resumes: no PlayerLoop, no
    /// threads, no clock.
    /// It is its own task source, and it accepts one await only, as the pooled sources behind
    /// <c>async UniTask</c> methods do: a second await throws and is counted (contract A5).
    /// A <c>UniTaskCompletionSource</c> would accept any number of awaits.
    /// SetException keeps the instance it is given, also an OperationCanceledException, as the task
    /// of an <c>async</c> method does after a suspension. (<c>UniTaskCompletionSource.TrySetException</c>
    /// replaces an OperationCanceledException by a new one.)
    /// </summary>
    public sealed class ManualUniTask<T> : IUniTaskSource<T>, IManualSource<T>
    {
        private readonly ManualUniTaskCore _core = new ManualUniTaskCore();
        private T _result;

        public UniTask<T> Task => new UniTask<T>(this, 0);

        public bool IsCompleted => _core.Status != UniTaskStatus.Pending;

        /// <summary>How many times the task was awaited. Anything above 1 has already thrown in the code under test.</summary>
        public int AwaitCount => _core.AwaitCount;

        /// <summary>
        /// How many times the code under test read the task's status (<c>UniTask.Status</c>, also through
        /// <c>GetAwaiter().IsCompleted</c>). An <c>await</c> reads it once; so does the synchronous fast path of #82, which
        /// takes a completed receiver's result without entering the operator's async method.
        /// </summary>
        public int StatusReads => _core.StatusReads;

        public static UniTask<T> Completed(T value)
        {
            var source = new ManualUniTask<T>();
            source.SetResult(value);
            return source.Task;
        }

        public static UniTask<T> Faulted(Exception exception)
        {
            var source = new ManualUniTask<T>();
            source.SetException(exception);
            return source.Task;
        }

        public static UniTask<T> Canceled(CancellationToken token)
        {
            var source = new ManualUniTask<T>();
            source.SetCanceled(token);
            return source.Task;
        }

        public void SetResult(T value)
        {
            _core.RequirePending();
            _result = value;
            _core.Complete(UniTaskStatus.Succeeded, null, default);
        }

        public void SetException(Exception exception) => _core.Fail(exception);

        /// <summary>Awaiting the task throws a new OperationCanceledException without a token.</summary>
        public void SetCanceled() => SetCanceled(CancellationToken.None);

        /// <summary>Awaiting the task throws a new OperationCanceledException with this token.</summary>
        public void SetCanceled(CancellationToken token) => _core.Complete(UniTaskStatus.Canceled, null, token);

        public UniTaskStatus GetStatus(short token) => _core.ReadStatus();

        public UniTaskStatus UnsafeGetStatus() => _core.Status;

        public void OnCompleted(Action<object> continuation, object state, short token) => _core.OnCompleted(continuation, state);

        public T GetResult(short token)
        {
            _core.GetResult();
            return _result;
        }

        void IUniTaskSource.GetResult(short token) => _core.GetResult();
    }

    /// <summary>The variant without a result, for callbacks that return a plain UniTask.</summary>
    public sealed class ManualUniTask : IUniTaskSource, IManualVoidSource
    {
        /// <summary>True: a manual source of this flavor knows how often its task was awaited.</summary>
        public static readonly bool CountsAwaits = true;

        private readonly ManualUniTaskCore _core = new ManualUniTaskCore();

        public UniTask Task => new UniTask(this, 0);

        public bool IsCompleted => _core.Status != UniTaskStatus.Pending;

        public int AwaitCount => _core.AwaitCount;

        /// <summary>How many times the code under test read the task's status; see <see cref="ManualUniTask{T}.StatusReads"/>.</summary>
        public int StatusReads => _core.StatusReads;

        public static UniTask Completed()
        {
            var source = new ManualUniTask();
            source.SetResult();
            return source.Task;
        }

        public void SetResult() => _core.Complete(UniTaskStatus.Succeeded, null, default);

        public void SetException(Exception exception) => _core.Fail(exception);

        public void SetCanceled() => SetCanceled(CancellationToken.None);

        public void SetCanceled(CancellationToken token) => _core.Complete(UniTaskStatus.Canceled, null, token);

        public UniTaskStatus GetStatus(short token) => _core.ReadStatus();

        public UniTaskStatus UnsafeGetStatus() => _core.Status;

        public void OnCompleted(Action<object> continuation, object state, short token) => _core.OnCompleted(continuation, state);

        public void GetResult(short token) => _core.GetResult();
    }

    internal sealed class ManualUniTaskCore
    {
        private const string AwaitedTwice =
            "ManualUniTask: awaited more than once. The task of an async UniTask method can be awaited only once.";

        private ExceptionDispatchInfo _exception;
        private CancellationToken _token;
        private Action<object> _continuation;
        private object _state;
        private int _continuations;
        private int _results;

        public UniTaskStatus Status { get; private set; } = UniTaskStatus.Pending;

        public int AwaitCount => Math.Max(_continuations, _results);

        public int StatusReads { get; private set; }

        public UniTaskStatus ReadStatus()
        {
            StatusReads++;
            return Status;
        }

        public void RequirePending()
        {
            if (Status != UniTaskStatus.Pending) throw new InvalidOperationException("ManualUniTask was already completed.");
        }

        public void Fail(Exception exception)
        {
            Complete(exception is OperationCanceledException ? UniTaskStatus.Canceled : UniTaskStatus.Faulted, exception, default);
        }

        public void Complete(UniTaskStatus status, Exception exception, CancellationToken token)
        {
            RequirePending();
            Status = status;
            _exception = exception != null ? ExceptionDispatchInfo.Capture(exception) : null;
            _token = token;

            var continuation = _continuation;
            _continuation = null;
            if (continuation != null) continuation(_state);
        }

        public void OnCompleted(Action<object> continuation, object state)
        {
            _continuations++;
            if (_continuations > 1 || _results > 0) throw new InvalidOperationException(AwaitedTwice);

            if (Status != UniTaskStatus.Pending)
            {
                continuation(state);
                return;
            }

            _continuation = continuation;
            _state = state;
        }

        public void GetResult()
        {
            if (Status == UniTaskStatus.Pending) throw new InvalidOperationException("ManualUniTask: GetResult was called before completion.");

            _results++;
            if (_results > 1) throw new InvalidOperationException(AwaitedTwice);
            if (_exception != null) _exception.Throw();
            if (Status == UniTaskStatus.Canceled) throw new OperationCanceledException(_token);
        }
    }

    public static class UniTaskProbe
    {
        /// <summary>
        /// Calls the code under test and subscribes to the returned UniTask without blocking.
        /// A synchronous throw of the call itself is recorded as <see cref="OutcomeKind.Threw"/>.
        /// </summary>
        public static Probe<T> Observe<T>(Func<UniTask<T>> call)
        {
            var probe = new Probe<T>();
            UniTask<T> task;
            try
            {
                task = call();
            }
            catch (Exception e)
            {
                probe.Complete(Outcome<T>.Threw(e), true);
                return probe;
            }

            var awaiter = task.GetAwaiter();
            if (awaiter.IsCompleted) probe.Complete(Read(awaiter), true);
            else awaiter.OnCompleted(() => probe.Complete(Read(awaiter), false));
            return probe;
        }

        private static Outcome<T> Read<T>(UniTask<T>.Awaiter awaiter)
        {
            try
            {
                return Outcome<T>.OfValue(awaiter.GetResult());
            }
            catch (OperationCanceledException e)
            {
                return Outcome<T>.Canceled(e);
            }
            catch (Exception e)
            {
                return Outcome<T>.Faulted(e);
            }
        }
    }
}
#endif
