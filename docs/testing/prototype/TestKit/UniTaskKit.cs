#if NOPE_UNITASK
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

namespace NOPE.TestKit
{
    /// <summary>
    /// A UniTask the test completes by hand. Continuations run inline inside SetResult / SetException /
    /// SetCanceled, so a test controls exactly when the code under test resumes: no PlayerLoop, no
    /// threads, no clock.
    /// </summary>
    public sealed class ManualUniTask<T>
    {
        private readonly UniTaskCompletionSource<T> _source = new UniTaskCompletionSource<T>();

        public UniTask<T> Task => _source.Task;

        public bool IsCompleted => _source.UnsafeGetStatus() != UniTaskStatus.Pending;

        public void SetResult(T value) => Require(_source.TrySetResult(value));

        public void SetException(Exception exception) => Require(_source.TrySetException(exception));

        public void SetCanceled() => Require(_source.TrySetCanceled());

        /// <summary>
        /// Marks a fault as observed. A source the code under test never awaits (short-circuit) would
        /// otherwise report an unobserved exception when it is finalized (see issue #54).
        /// </summary>
        public void MarkObserved()
        {
            if (!IsCompleted) return;
            try
            {
                _source.GetResult(0);
            }
            catch (Exception)
            {
                // observed on purpose
            }
        }

        private static void Require(bool transitioned)
        {
            if (!transitioned) throw new InvalidOperationException("ManualUniTask was already completed.");
        }
    }

    /// <summary>Non-generic variant, for callbacks that return a plain UniTask.</summary>
    public sealed class ManualUniTask
    {
        private readonly UniTaskCompletionSource _source = new UniTaskCompletionSource();

        public UniTask Task => _source.Task;

        public bool IsCompleted => _source.UnsafeGetStatus() != UniTaskStatus.Pending;

        public void SetResult() => _source.TrySetResult();

        public void SetException(Exception exception) => _source.TrySetException(exception);

        public void SetCanceled() => _source.TrySetCanceled();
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
            if (awaiter.IsCompleted)
                probe.Complete(Read(awaiter), true);
            else
                awaiter.OnCompleted(() => probe.Complete(Read(awaiter), false));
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

    /// <summary>A scripted asynchronous input for the UniTask flavor: completed, pending, faulted or canceled.</summary>
    public sealed class UniTaskInput<T>
    {
        private readonly AsyncMode _mode;
        private readonly T _value;
        private readonly Exception _exception;
        private readonly ManualUniTask<T> _manual;

        public UniTaskInput(AsyncMode mode, T value, Exception exception)
        {
            _mode = mode;
            _value = value;
            _exception = exception;
            if (AsyncModes.IsPending(mode)) _manual = new ManualUniTask<T>();
        }

        public bool IsPending => _manual != null && !_manual.IsCompleted;

        public UniTask<T> Task
        {
            get
            {
                switch (_mode)
                {
                    case AsyncMode.CompletedValue: return UniTask.FromResult(_value);
                    case AsyncMode.CompletedFault: return UniTask.FromException<T>(_exception);
                    case AsyncMode.CompletedCancel: return UniTask.FromCanceled<T>();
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
    public static class UniTaskEquivalence
    {
        public static void Unary<TSrc, TArg, TRet, TOut>(
            string family,
            IEnumerable<TSrc> sources,
            Func<TArg, TRet> callbackBody,
            Func<TSrc, Func<TArg, TRet>, TOut> sync,
            Func<TSrc, Func<TArg, UniTask<TRet>>, UniTask<TOut>> syncSourceAsyncCallback,
            Func<UniTask<TSrc>, Func<TArg, TRet>, UniTask<TOut>> asyncSourceSyncCallback,
            Func<UniTask<TSrc>, Func<TArg, UniTask<TRet>>, UniTask<TOut>> asyncSourceAsyncCallback)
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

            failures.AssertNone(family + ": sync ≡ async (UniTask)");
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
            Func<UniTaskInput<TSrc>, Func<TArg, UniTask<TRet>>, Trace, UniTask<TOut>> invoke)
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
            var input = new UniTaskInput<TSrc>(sourceMode, source, SourceFault);
            var callbackInputs = new List<UniTaskInput<TRet>>();
            Func<TArg, UniTask<TRet>> callback = arg =>
            {
                trace.Add("callback", arg);
                var result = AsyncModes.IsValue(callbackMode) ? callbackBody(arg) : default;
                var callbackInput = new UniTaskInput<TRet>(callbackMode, result, CallbackFault);
                callbackInputs.Add(callbackInput);
                return callbackInput.Task;
            };

            var probe = UniTaskProbe.Observe(() => invoke(input, callback, trace));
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
