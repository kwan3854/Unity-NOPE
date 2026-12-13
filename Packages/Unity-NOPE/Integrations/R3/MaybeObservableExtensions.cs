using System;
using System.Threading;
using System.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using R3;

namespace NOPE.R3
{
    /// <summary>
    /// Operators bridging <see cref="Maybe{T}"/> and R3 <see cref="Observable{T}"/>.
    /// </summary>
    public static class MaybeObservableExtensions
    {
        /// <summary>
        /// Filters an observable of <see cref="Maybe{T}"/> values, emitting only the inner value
        /// of items that have a value and dropping <see cref="Maybe{T}.None"/> items.
        /// </summary>
        public static Observable<T> WhereHasValue<T>(this Observable<Maybe<T>> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return new WhereHasValueObservable<T>(source);
        }

        /// <summary>
        /// Converts a <see cref="Maybe{T}"/> into an observable that emits the value and completes
        /// when present, or completes immediately without emitting when <see cref="Maybe{T}.None"/>.
        /// </summary>
        public static Observable<T> ToObservable<T>(this Maybe<T> maybe)
        {
            return maybe.TryGetValue(out var value)
                ? Observable.Return(value)
                : Observable.Empty<T>();
        }

        /// <summary>
        /// Asynchronously waits for the first item emitted by <paramref name="source"/> and returns
        /// it wrapped in a <see cref="Maybe{T}"/>, or <see cref="Maybe{T}.None"/> if the stream
        /// completes without emitting (or emits <see langword="null"/> for a reference type).
        /// </summary>
        public static ValueTask<Maybe<T>> TryFirstAsync<T>(
            this Observable<T> source,
            CancellationToken cancellationToken = default)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (cancellationToken.IsCancellationRequested)
            {
                return new ValueTask<Maybe<T>>(Task.FromCanceled<Maybe<T>>(cancellationToken));
            }

            var observer = new TryFirstObserver<T>();
            source.Subscribe(observer);
            return observer.WaitAsync(cancellationToken);
        }

        private sealed class WhereHasValueObservable<T> : Observable<T>
        {
            private readonly Observable<Maybe<T>> _source;

            public WhereHasValueObservable(Observable<Maybe<T>> source)
            {
                _source = source;
            }

            protected override IDisposable SubscribeCore(Observer<T> observer)
            {
                return _source.Subscribe(new WhereHasValueObserver(observer));
            }

            private sealed class WhereHasValueObserver : Observer<Maybe<T>>
            {
                private readonly Observer<T> _observer;

                public WhereHasValueObserver(Observer<T> observer)
                {
                    _observer = observer;
                }

                protected override void OnNextCore(Maybe<T> value)
                {
                    if (value.TryGetValue(out var inner))
                    {
                        _observer.OnNext(inner);
                    }
                }

                protected override void OnErrorResumeCore(Exception error)
                {
                    _observer.OnErrorResume(error);
                }

                protected override void OnCompletedCore(global::R3.Result result)
                {
                    _observer.OnCompleted(result);
                }
            }
        }

        private sealed class TryFirstObserver<T> : Observer<T>
        {
            private readonly object _gate = new object();
            private bool _finished;
            private Maybe<T> _result;
            private Exception _exception;
            private TaskCompletionSource<Maybe<T>> _tcs;
            private CancellationToken _cancellationToken;
            private CancellationTokenRegistration _registration;

            public ValueTask<Maybe<T>> WaitAsync(CancellationToken cancellationToken)
            {
                TaskCompletionSource<Maybe<T>> tcs;
                lock (_gate)
                {
                    if (_finished)
                    {
                        return _exception != null
                            ? new ValueTask<Maybe<T>>(Task.FromException<Maybe<T>>(_exception))
                            : new ValueTask<Maybe<T>>(_result);
                    }

                    _cancellationToken = cancellationToken;
                    tcs = new TaskCompletionSource<Maybe<T>>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _tcs = tcs;
                }

                if (cancellationToken.CanBeCanceled)
                {
                    var registration = cancellationToken.Register(
                        static state => ((TryFirstObserver<T>)state).Cancel(),
                        this);
                    var disposeNow = false;
                    lock (_gate)
                    {
                        if (_finished)
                        {
                            disposeNow = true;
                        }
                        else
                        {
                            _registration = registration;
                        }
                    }

                    if (disposeNow)
                    {
                        registration.Dispose();
                    }
                }

                return new ValueTask<Maybe<T>>(tcs.Task);
            }

            protected override void OnNextCore(T value)
            {
                TaskCompletionSource<Maybe<T>> tcs;
                CancellationTokenRegistration registration;
                var maybe = Maybe<T>.From(value);
                lock (_gate)
                {
                    if (_finished) return;
                    _finished = true;
                    _result = maybe;
                    tcs = _tcs;
                    registration = _registration;
                    _registration = default;
                }

                registration.Dispose();
                Dispose();
                tcs?.TrySetResult(maybe);
            }

            protected override void OnErrorResumeCore(Exception error)
            {
                ObservableSystem.GetUnhandledExceptionHandler().Invoke(error);
            }

            protected override void OnCompletedCore(global::R3.Result result)
            {
                TaskCompletionSource<Maybe<T>> tcs;
                CancellationTokenRegistration registration;
                Exception exception = null;
                lock (_gate)
                {
                    if (_finished) return;
                    _finished = true;
                    if (result.IsFailure)
                    {
                        exception = result.Exception;
                        _exception = exception;
                    }
                    else
                    {
                        _result = Maybe<T>.None;
                    }

                    tcs = _tcs;
                    registration = _registration;
                    _registration = default;
                }

                registration.Dispose();
                if (tcs != null)
                {
                    if (exception != null)
                    {
                        tcs.TrySetException(exception);
                    }
                    else
                    {
                        tcs.TrySetResult(Maybe<T>.None);
                    }
                }
            }

            private void Cancel()
            {
                TaskCompletionSource<Maybe<T>> tcs;
                CancellationToken token;
                lock (_gate)
                {
                    if (_finished) return;
                    _finished = true;
                    tcs = _tcs;
                    token = _cancellationToken;
                    _registration = default;
                }

                Dispose();
                tcs?.TrySetCanceled(token);
            }
        }
    }
}
