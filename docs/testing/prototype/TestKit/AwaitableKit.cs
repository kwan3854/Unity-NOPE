#if NOPE_AWAITABLE
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NOPE.TestKit
{
    /// <summary>
    /// An Awaitable the test completes by hand (AwaitableCompletionSource). On the main thread the
    /// continuation runs inline inside SetResult / SetException / SetCanceled, so a test controls
    /// exactly when the code under test resumes: no PlayerLoop, no frames, no clock.
    /// An Awaitable may be awaited once and is pooled afterwards, so completion is tracked here and
    /// the instance is never touched again after it was handed out.
    /// </summary>
    public sealed class ManualAwaitable<T>
    {
        private readonly AwaitableCompletionSource<T> _source = new AwaitableCompletionSource<T>();

        public Awaitable<T> Task => _source.Awaitable;

        public bool IsCompleted { get; private set; }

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

        public void SetCanceled()
        {
            MarkCompleted();
            _source.SetCanceled();
        }

        /// <summary>Awaitable does not report unobserved faults; nothing to do (kept for symmetry with UniTask).</summary>
        public void MarkObserved()
        {
        }

        public static Awaitable<T> Completed(T value)
        {
            var source = new AwaitableCompletionSource<T>();
            source.SetResult(value);
            return source.Awaitable;
        }

        public static Awaitable<T> Faulted(Exception exception)
        {
            var source = new AwaitableCompletionSource<T>();
            source.SetException(exception);
            return source.Awaitable;
        }

        public static Awaitable<T> Canceled()
        {
            var source = new AwaitableCompletionSource<T>();
            source.SetCanceled();
            return source.Awaitable;
        }

        private void MarkCompleted()
        {
            if (IsCompleted) throw new InvalidOperationException("ManualAwaitable was already completed.");
            IsCompleted = true;
        }
    }

    /// <summary>Non-generic variant, for callbacks that return a plain Awaitable.</summary>
    public sealed class ManualAwaitable
    {
        private readonly AwaitableCompletionSource _source = new AwaitableCompletionSource();

        public Awaitable Task => _source.Awaitable;

        public bool IsCompleted { get; private set; }

        public void SetResult()
        {
            IsCompleted = true;
            _source.SetResult();
        }

        public void SetException(Exception exception)
        {
            IsCompleted = true;
            _source.SetException(exception);
        }

        public void SetCanceled()
        {
            IsCompleted = true;
            _source.SetCanceled();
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
            if (awaiter.IsCompleted)
                probe.Complete(Read(awaiter), true);
            else
                awaiter.OnCompleted(() => probe.Complete(Read(awaiter), false));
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

    /// <summary>A scripted asynchronous input for the Awaitable flavor: completed, pending, faulted or canceled.</summary>
    public sealed class AwaitableInput<T>
    {
        private readonly AsyncMode _mode;
        private readonly T _value;
        private readonly Exception _exception;
        private readonly ManualAwaitable<T> _manual;

        public AwaitableInput(AsyncMode mode, T value, Exception exception)
        {
            _mode = mode;
            _value = value;
            _exception = exception;
            if (AsyncModes.IsPending(mode)) _manual = new ManualAwaitable<T>();
        }

        public bool IsPending => _manual != null && !_manual.IsCompleted;

        public Awaitable<T> Task
        {
            get
            {
                switch (_mode)
                {
                    case AsyncMode.CompletedValue: return ManualAwaitable<T>.Completed(_value);
                    case AsyncMode.CompletedFault: return ManualAwaitable<T>.Faulted(_exception);
                    case AsyncMode.CompletedCancel: return ManualAwaitable<T>.Canceled();
                    case AsyncMode.SyncThrow: throw _exception;
                    default: return _manual.Task;
                }
            }
        }

        /// <summary>Completes a pending input the way its mode says.</summary>
        public void Release()
        {
            switch (_mode)
            {
                case AsyncMode.PendingValue: _manual.SetResult(_value); break;
                case AsyncMode.PendingFault: _manual.SetException(_exception); break;
                case AsyncMode.PendingCancel: _manual.SetCanceled(); break;
                default: throw new InvalidOperationException("Not a pending input: " + _mode);
            }
        }

        public void MarkObserved() => _manual?.MarkObserved();
    }

    /// <summary>
    /// sync ≡ async equivalence for an API family of the form <c>source.Op(callback)</c>.
    /// The synchronous overload is the reference. Every asynchronous overload must produce the same
    /// outcome and the same callback trace for every combination of
    /// {completed, pending, faulted, canceled} source and callback, and must not complete, or invoke
    /// the callback, before the things it awaits have completed.
    /// </summary>
    public static class AwaitableEquivalence
    {
        public static void Unary<TSrc, TArg, TRet, TOut>(
            string family,
            IEnumerable<TSrc> sources,
            Func<TArg, TRet> callbackBody,
            Func<TSrc, Func<TArg, TRet>, TOut> sync,
            Func<TSrc, Func<TArg, Awaitable<TRet>>, Awaitable<TOut>> syncSourceAsyncCallback,
            Func<Awaitable<TSrc>, Func<TArg, TRet>, Awaitable<TOut>> asyncSourceSyncCallback,
            Func<Awaitable<TSrc>, Func<TArg, Awaitable<TRet>>, Awaitable<TOut>> asyncSourceAsyncCallback)
        {
            var failures = new Failures();
            foreach (var source in sources)
            {
                foreach (var callbackMode in AsyncModes.ForCallbacks)
                {
                    var cm = callbackMode;
                    var src = source;
                    Check(failures, family + "(sync source, async callback)", src, AsyncMode.CompletedValue, cm, callbackBody, sync,
                        (input, callback, trace) => syncSourceAsyncCallback(src, callback));
                }

                foreach (var sourceMode in AsyncModes.ForSources)
                {
                    foreach (var callbackMode in AsyncModes.ForSyncCallbacks)
                    {
                        var cm = callbackMode;
                        Check(failures, family + "(async source, sync callback)", source, sourceMode, cm, callbackBody, sync,
                            (input, callback, trace) => asyncSourceSyncCallback(input.Task, SyncCallback(trace, cm, callbackBody)));
                    }

                    foreach (var callbackMode in AsyncModes.ForCallbacks)
                    {
                        Check(failures, family + "(async source, async callback)", source, sourceMode, callbackMode, callbackBody, sync,
                            (input, callback, trace) => asyncSourceAsyncCallback(input.Task, callback));
                    }
                }
            }

            failures.AssertNone(family + ": sync ≡ async (Awaitable)");
        }

        private static readonly Exception SourceFault = new InvalidOperationException("source fault");
        private static readonly Exception CallbackFault = new InvalidOperationException("callback fault");

        private static Func<TArg, TRet> SyncCallback<TArg, TRet>(Trace trace, AsyncMode mode, Func<TArg, TRet> body)
        {
            return arg =>
            {
                trace.Add("callback", arg);
                if (AsyncModes.IsValue(mode)) return body(arg);
                if (AsyncModes.IsCancel(mode)) throw new OperationCanceledException();
                throw CallbackFault;
            };
        }

        private static void Check<TSrc, TArg, TRet, TOut>(
            Failures failures,
            string shape,
            TSrc source,
            AsyncMode sourceMode,
            AsyncMode callbackMode,
            Func<TArg, TRet> callbackBody,
            Func<TSrc, Func<TArg, TRet>, TOut> sync,
            Func<AwaitableInput<TSrc>, Func<TArg, Awaitable<TRet>>, Trace, Awaitable<TOut>> invoke)
        {
            failures.Case();
            var caseName = shape + " source=" + Describe.Value(source) + "/" + sourceMode + " callback=" + callbackMode;

            // Reference: the synchronous overload, with faults turned into throws.
            var expectedTrace = new Trace();
            Outcome<TOut> expected;
            if (AsyncModes.IsValue(sourceMode))
                expected = Outcome<TOut>.Capture(() => sync(source, SyncCallback(expectedTrace, callbackMode, callbackBody))).AsAsync();
            else if (AsyncModes.IsCancel(sourceMode))
                expected = Outcome<TOut>.Canceled(null);
            else
                expected = Outcome<TOut>.Faulted(SourceFault);

            // Actual: the asynchronous overload, driven step by step.
            var trace = new Trace();
            var input = new AwaitableInput<TSrc>(sourceMode, source, SourceFault);
            var callbackInputs = new List<AwaitableInput<TRet>>();
            Func<TArg, Awaitable<TRet>> callback = arg =>
            {
                trace.Add("callback", arg);
                var result = AsyncModes.IsValue(callbackMode) ? callbackBody(arg) : default;
                var callbackInput = new AwaitableInput<TRet>(callbackMode, result, CallbackFault);
                callbackInputs.Add(callbackInput);
                return callbackInput.Task;
            };

            var probe = AwaitableProbe.Observe(() => invoke(input, callback, trace));
            try
            {
                if (input.IsPending)
                {
                    if (probe.IsCompleted) failures.Add(caseName, "completed before its source completed: " + probe.Outcome);
                    if (trace.Count != 0) failures.Add(caseName, "invoked the callback before its source completed: " + trace);
                    input.Release();
                }

                for (var i = 0; i < callbackInputs.Count; i++)
                {
                    if (!callbackInputs[i].IsPending) continue;
                    if (probe.IsCompleted) failures.Add(caseName, "completed before the callback's task completed (not awaited): " + probe.Outcome);
                    callbackInputs[i].Release();
                }

                if (probe.IsPending) failures.Add(caseName, "never completed");
                else if (probe.CompletionCount != 1) failures.Add(caseName, "completed " + probe.CompletionCount + " times");
                if (!probe.Outcome.Equals(expected)) failures.Add(caseName, "outcome " + probe.Outcome + ", sync overload gives " + expected);
                if (!trace.Equals(expectedTrace)) failures.Add(caseName, "callback trace " + trace + ", sync overload gives " + expectedTrace);
            }
            finally
            {
                input.MarkObserved();
                for (var i = 0; i < callbackInputs.Count; i++) callbackInputs[i].MarkObserved();
            }
        }
    }
}
#endif
