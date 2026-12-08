using System;
using System.Threading;

namespace NOPE.TestKit
{
    /// <summary>The side of a manual source that the drivers use. It is the same for both flavors.</summary>
    public interface IManualSource
    {
        bool IsCompleted { get; }

        /// <summary>How many times the task was awaited, or -1 when the flavor cannot tell (a pooled Awaitable).</summary>
        int AwaitCount { get; }

        void SetException(Exception exception);

        /// <summary>
        /// Cancels the task so that awaiting it throws an OperationCanceledException with this token.
        /// Every cancel mode of the drivers uses a token of its own; a lost token is then visible.
        /// </summary>
        void SetCanceled(CancellationToken token);
    }

    public interface IManualSource<T> : IManualSource
    {
        void SetResult(T value);
    }

    public interface IManualVoidSource : IManualSource
    {
        void SetResult();
    }

    /// <summary>
    /// One asynchronous input with a scripted behavior (<see cref="AsyncMode"/>). The flavor turns it
    /// into a task (<c>UniTaskEquivalence.Task</c> / <c>AwaitableEquivalence.Task</c>); the driver
    /// releases it when the mode is a pending one.
    /// </summary>
    public abstract class Scripted
    {
        private IManualSource _source;

        protected Scripted(string role, AsyncMode mode, Exception fault, OperationCanceledException cancel)
        {
            Role = role;
            Mode = mode;
            Fault = fault;
            Cancel = cancel;
        }

        /// <summary>What the input is, for messages: "source", "callback", "input 2".</summary>
        public string Role { get; }

        public AsyncMode Mode { get; }

        /// <summary>The exception of the fault modes.</summary>
        public Exception Fault { get; }

        /// <summary>The exception that <see cref="AsyncMode.SyncCancel"/> throws; its token cancels the task in the other cancel modes.</summary>
        public OperationCanceledException Cancel { get; }

        /// <summary>True once the flavor has created the task.</summary>
        public bool IsBound => _source != null;

        public bool IsPending => _source != null && !_source.IsCompleted;

        /// <summary>How many times the task was awaited; -1 when the flavor cannot tell.</summary>
        public int AwaitCount => _source == null ? 0 : _source.AwaitCount;

        /// <summary>The flavor calls this before it creates the task: a callback that throws before returning throws here.</summary>
        public void ThrowIfScripted()
        {
            if (Mode == AsyncMode.SyncThrow) throw Fault;
            if (Mode == AsyncMode.SyncCancel) throw Cancel;
        }

        /// <summary>Completes a pending input the way its mode says.</summary>
        public void Release()
        {
            if (!IsPending) throw new InvalidOperationException("Not a pending input: " + Role + " (" + Mode + ")");
            Complete();
        }

        protected void Attach(IManualSource source)
        {
            if (_source != null) throw new InvalidOperationException("The task of " + Role + " was requested twice.");
            _source = source;
            if (!AsyncModes.IsPending(Mode)) Complete();
        }

        protected abstract void SetResult();

        private void Complete()
        {
            if (AsyncModes.IsValue(Mode)) SetResult();
            else if (AsyncModes.IsCancel(Mode)) _source.SetCanceled(Cancel.CancellationToken);
            else _source.SetException(Fault);
        }
    }

    /// <summary>A scripted task with a result.</summary>
    public sealed class Scripted<T> : Scripted
    {
        private IManualSource<T> _source;

        public Scripted(string role, AsyncMode mode, T value, Exception fault, OperationCanceledException cancel)
            : base(role, mode, fault, cancel)
        {
            Value = value;
        }

        public T Value { get; }

        public void Bind(IManualSource<T> source)
        {
            _source = source;
            Attach(source);
        }

        protected override void SetResult() => _source.SetResult(Value);
    }

    /// <summary>A scripted task without a result (the task of an asynchronous action).</summary>
    public sealed class ScriptedVoid : Scripted
    {
        private IManualVoidSource _source;

        public ScriptedVoid(string role, AsyncMode mode, Exception fault, OperationCanceledException cancel)
            : base(role, mode, fault, cancel)
        {
        }

        public void Bind(IManualVoidSource source)
        {
            _source = source;
            Attach(source);
        }

        protected override void SetResult() => _source.SetResult();
    }
}
