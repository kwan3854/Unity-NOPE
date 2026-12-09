#if NOPE_AWAITABLE
using System;
using System.Threading;
using UnityEngine;
#if !UNITY_5_3_OR_NEWER
using NOPE.AwaitableDouble;
#endif

namespace NOPE.TestKit
{
    /// <summary>
    /// An Awaitable the test completes by hand (AwaitableCompletionSource). On the main thread the
    /// continuation runs inline inside SetResult / SetException / SetCanceled, so a test controls
    /// exactly when the code under test resumes: no PlayerLoop, no frames, no clock.
    /// An Awaitable may be awaited once and goes back to a pool afterwards, so completion is tracked
    /// here and the instance is never touched again after it was handed out. For the same reason the
    /// number of awaits cannot be read: on .NET the Awaitable double throws on a second await, in
    /// Unity a second await is undefined.
    /// </summary>
    public sealed class ManualAwaitable<T> : IManualSource<T>
    {
        private readonly AwaitableCompletionSource<T> _source = new AwaitableCompletionSource<T>();

        public Awaitable<T> Task => _source.Awaitable;

        public bool IsCompleted { get; private set; }

        /// <summary>-1: an Awaitable cannot be asked how often it was awaited.</summary>
        public int AwaitCount => -1;

        /// <summary>
        /// Whether anything has subscribed to (<c>OnCompleted</c>) or read (<c>GetResult</c>) this task.
        /// Available on the .NET Awaitable double; <c>null</c> in Unity, where <c>UnityEngine.Awaitable</c>
        /// does not expose it.
        /// </summary>
        public bool? Observed =>
#if !UNITY_5_3_OR_NEWER
            AwaitableObservation.IsObserved(_source.Awaitable);
#else
            null;
#endif

        public static Awaitable<T> Completed(T value)
        {
            var source = new ManualAwaitable<T>();
            source.SetResult(value);
            return source.Task;
        }

        public static Awaitable<T> Faulted(Exception exception)
        {
            var source = new ManualAwaitable<T>();
            source.SetException(exception);
            return source.Task;
        }

        public static Awaitable<T> Canceled(CancellationToken token)
        {
            var source = new ManualAwaitable<T>();
            source.SetCanceled(token);
            return source.Task;
        }

        public void SetResult(T value)
        {
            MarkCompleted();
            _source.SetResult(value);
        }

        public void SetException(Exception exception)
        {
            MarkCompleted();
            _source.SetException(exception);
        }

        /// <summary>Awaiting the task throws a new OperationCanceledException without a token.</summary>
        public void SetCanceled()
        {
            MarkCompleted();
            _source.SetCanceled();
        }

        /// <summary>
        /// Awaiting the task throws an OperationCanceledException with this token.
        /// <c>AwaitableCompletionSource.SetCanceled()</c> takes no token, so the exception is set instead;
        /// an Awaitable rethrows the instance it was given.
        /// </summary>
        public void SetCanceled(CancellationToken token)
        {
            if (token.Equals(CancellationToken.None)) SetCanceled();
            else SetException(new OperationCanceledException(token));
        }

        private void MarkCompleted()
        {
            if (IsCompleted) throw new InvalidOperationException("ManualAwaitable was already completed.");
            IsCompleted = true;
        }
    }

    /// <summary>The variant without a result, for callbacks that return a plain Awaitable.</summary>
    public sealed class ManualAwaitable : IManualVoidSource
    {
        /// <summary>False: an Awaitable is pooled after its await, so a manual source cannot count the awaits.</summary>
        public static readonly bool CountsAwaits = false;

        private readonly AwaitableCompletionSource _source = new AwaitableCompletionSource();

        public Awaitable Task => _source.Awaitable;

        public bool IsCompleted { get; private set; }

        public int AwaitCount => -1;

        /// <summary>
        /// Whether anything has subscribed to (<c>OnCompleted</c>) or read (<c>GetResult</c>) this task.
        /// Available on the .NET Awaitable double; <c>null</c> in Unity, where <c>UnityEngine.Awaitable</c>
        /// does not expose it.
        /// </summary>
        public bool? Observed =>
#if !UNITY_5_3_OR_NEWER
            AwaitableObservation.IsObserved(_source.Awaitable);
#else
            null;
#endif

        public static Awaitable Completed()
        {
            var source = new ManualAwaitable();
            source.SetResult();
            return source.Task;
        }

        public void SetResult()
        {
            MarkCompleted();
            _source.SetResult();
        }

        public void SetException(Exception exception)
        {
            MarkCompleted();
            _source.SetException(exception);
        }

        public void SetCanceled()
        {
            MarkCompleted();
            _source.SetCanceled();
        }

        public void SetCanceled(CancellationToken token)
        {
            if (token.Equals(CancellationToken.None)) SetCanceled();
            else SetException(new OperationCanceledException(token));
        }

        private void MarkCompleted()
        {
            if (IsCompleted) throw new InvalidOperationException("ManualAwaitable was already completed.");
            IsCompleted = true;
        }
    }

    public static class AwaitableProbe
    {
        /// <summary>
        /// Calls the code under test and subscribes to the returned Awaitable without blocking.
        /// A synchronous throw of the call itself is recorded as <see cref="OutcomeKind.Threw"/>.
        /// </summary>
        public static Probe<T> Observe<T>(Func<Awaitable<T>> call)
        {
            var probe = new Probe<T>();
            Awaitable<T> task;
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

        private static Outcome<T> Read<T>(Awaitable<T>.Awaiter awaiter)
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
