using System;
using System.Threading;
using System.Threading.Tasks;
using NOPE.Runtime.Core.Result;
using R3;

namespace NOPE.R3
{
    /// <summary>
    /// R3 operators for <see cref="Observable{T}"/> streams carrying <see cref="Result{T, TError}"/> values,
    /// and for capturing <c>OnErrorResume</c> signals into failure values.
    /// Every operator allocates 0 B per element after subscription when given non-capturing callbacks
    /// (or state-passing overloads with <see langword="static"/> lambdas).
    /// </summary>
    public static class ResultObservableExtensions
    {
        /// <summary>
        /// Splits a result stream to its success channel, emitting only the values of successful
        /// items and dropping failures.
        /// </summary>
        public static Observable<T> WhereSuccess<T, TError>(this Observable<Result<T, TError>> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return new WhereSuccessObservable<T, TError>(source);
        }

        /// <summary>
        /// Splits a result stream to its failure channel, emitting only the errors of failed items
        /// and dropping successes.
        /// </summary>
        public static Observable<TError> WhereFailure<T, TError>(this Observable<Result<T, TError>> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return new WhereFailureObservable<T, TError>(source);
        }

        /// <summary>
        /// Projects the value of each successful <see cref="Result{T, TError}"/> in the stream; failures
        /// pass through unchanged without invoking <paramref name="selector"/>.
        /// </summary>
        public static Observable<Result<TNew, TError>> SelectSuccess<TOriginal, TNew, TError>(
            this Observable<Result<TOriginal, TError>> source,
            Func<TOriginal, TNew> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            return new MapObservable<TOriginal, TNew, TError>(source, selector);
        }

        /// <summary>
        /// State-passing overload of <see cref="SelectSuccess{TOriginal, TNew, TError}(Observable{Result{TOriginal, TError}}, Func{TOriginal, TNew})"/>
        /// that passes <paramref name="state"/> to <paramref name="selector"/> without a closure.
        /// </summary>
        public static Observable<Result<TNew, TError>> SelectSuccess<TOriginal, TNew, TError, TState>(
            this Observable<Result<TOriginal, TError>> source,
            TState state,
            Func<TOriginal, TState, TNew> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            return new MapStateObservable<TOriginal, TNew, TError, TState>(source, state, selector);
        }

        /// <summary>
        /// Binds each successful <see cref="Result{T, TError}"/> in the stream through
        /// <paramref name="binder"/>; failures pass through unchanged.
        /// </summary>
        public static Observable<Result<TNew, TError>> BindSuccess<TOriginal, TNew, TError>(
            this Observable<Result<TOriginal, TError>> source,
            Func<TOriginal, Result<TNew, TError>> binder)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (binder == null) throw new ArgumentNullException(nameof(binder));
            return new BindObservable<TOriginal, TNew, TError>(source, binder);
        }

        /// <summary>
        /// State-passing overload of <see cref="BindSuccess{TOriginal, TNew, TError}(Observable{Result{TOriginal, TError}}, Func{TOriginal, Result{TNew, TError}})"/>
        /// that passes <paramref name="state"/> to <paramref name="binder"/> without a closure.
        /// </summary>
        public static Observable<Result<TNew, TError>> BindSuccess<TOriginal, TNew, TError, TState>(
            this Observable<Result<TOriginal, TError>> source,
            TState state,
            Func<TOriginal, TState, Result<TNew, TError>> binder)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (binder == null) throw new ArgumentNullException(nameof(binder));
            return new BindStateObservable<TOriginal, TNew, TError, TState>(source, state, binder);
        }

        /// <summary>
        /// Asynchronously binds each successful <see cref="Result{T, TError}"/> in the stream using R3's
        /// <see cref="AwaitOperation"/> scheduling; failures bypass <paramref name="asyncBinder"/>
        /// and forward without allocating.
        /// </summary>
        public static Observable<Result<TNew, TError>> BindAwait<TOriginal, TNew, TError>(
            this Observable<Result<TOriginal, TError>> source,
            Func<TOriginal, CancellationToken, ValueTask<Result<TNew, TError>>> asyncBinder,
            AwaitOperation awaitOperation = AwaitOperation.Sequential,
            bool configureAwait = true,
            bool cancelOnCompleted = true,
            int maxConcurrent = -1)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (asyncBinder == null) throw new ArgumentNullException(nameof(asyncBinder));
            var selector = new BindAwaitSelector<TOriginal, TNew, TError>(asyncBinder);
            return source.SelectAwait(selector.Invoke, awaitOperation, configureAwait, cancelOnCompleted, maxConcurrent);
        }

        /// <summary>
        /// State-passing overload of <see cref="BindAwait{TOriginal, TNew, TError}(Observable{Result{TOriginal, TError}}, Func{TOriginal, CancellationToken, ValueTask{Result{TNew, TError}}}, AwaitOperation, bool, bool, int)"/>
        /// that passes <paramref name="state"/> to <paramref name="asyncBinder"/> without a closure,
        /// using <see cref="AwaitOperation.Sequential"/>.
        /// </summary>
        public static Observable<Result<TNew, TError>> BindAwait<TOriginal, TNew, TError, TState>(
            this Observable<Result<TOriginal, TError>> source,
            TState state,
            Func<TOriginal, TState, CancellationToken, ValueTask<Result<TNew, TError>>> asyncBinder)
        {
            return BindAwait(source, state, asyncBinder, AwaitOperation.Sequential);
        }

        /// <summary>
        /// State-passing overload of <see cref="BindAwait{TOriginal, TNew, TError}(Observable{Result{TOriginal, TError}}, Func{TOriginal, CancellationToken, ValueTask{Result{TNew, TError}}}, AwaitOperation, bool, bool, int)"/>
        /// that passes <paramref name="state"/> to <paramref name="asyncBinder"/> without a closure,
        /// with an explicit <see cref="AwaitOperation"/>.
        /// </summary>
        public static Observable<Result<TNew, TError>> BindAwait<TOriginal, TNew, TError, TState>(
            this Observable<Result<TOriginal, TError>> source,
            TState state,
            Func<TOriginal, TState, CancellationToken, ValueTask<Result<TNew, TError>>> asyncBinder,
            AwaitOperation awaitOperation)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (asyncBinder == null) throw new ArgumentNullException(nameof(asyncBinder));
            var selector = new BindAwaitStateSelector<TOriginal, TNew, TError, TState>(state, asyncBinder);
            return source.SelectAwait(selector.Invoke, awaitOperation);
        }

        /// <summary>
        /// Runs <paramref name="action"/> for each successful <see cref="Result{T, TError}"/> in the stream
        /// and forwards every item unchanged.
        /// </summary>
        public static Observable<Result<T, TError>> DoSuccess<T, TError>(
            this Observable<Result<T, TError>> source,
            Action<T> action)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (action == null) throw new ArgumentNullException(nameof(action));
            return new TapObservable<T, TError>(source, action);
        }

        /// <summary>
        /// State-passing overload of <see cref="DoSuccess{T, TError}(Observable{Result{T, TError}}, Action{T})"/>
        /// that passes <paramref name="state"/> to <paramref name="action"/> without a closure.
        /// </summary>
        public static Observable<Result<T, TError>> DoSuccess<T, TError, TState>(
            this Observable<Result<T, TError>> source,
            TState state,
            Action<T, TState> action)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (action == null) throw new ArgumentNullException(nameof(action));
            return new TapStateObservable<T, TError, TState>(source, state, action);
        }

        /// <summary>
        /// Runs <paramref name="action"/> for each failed <see cref="Result{T, TError}"/> in the stream
        /// (an inline failure side channel) and forwards every item unchanged.
        /// </summary>
        public static Observable<Result<T, TError>> DoFailure<T, TError>(
            this Observable<Result<T, TError>> source,
            Action<TError> action)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (action == null) throw new ArgumentNullException(nameof(action));
            return new TapErrorObservable<T, TError>(source, action);
        }

        /// <summary>
        /// State-passing overload of <see cref="DoFailure{T, TError}(Observable{Result{T, TError}}, Action{TError})"/>
        /// that passes <paramref name="state"/> to <paramref name="action"/> without a closure.
        /// </summary>
        public static Observable<Result<T, TError>> DoFailure<T, TError, TState>(
            this Observable<Result<T, TError>> source,
            TState state,
            Action<TError, TState> action)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (action == null) throw new ArgumentNullException(nameof(action));
            return new TapErrorStateObservable<T, TError, TState>(source, state, action);
        }

        /// <summary>
        /// Projects the error of each failed <see cref="Result{T, TError}"/> in the stream; successes
        /// pass through unchanged without invoking <paramref name="errorSelector"/>.
        /// </summary>
        public static Observable<Result<T, TNewError>> SelectFailure<T, TError, TNewError>(
            this Observable<Result<T, TError>> source,
            Func<TError, TNewError> errorSelector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (errorSelector == null) throw new ArgumentNullException(nameof(errorSelector));
            return new MapErrorObservable<T, TError, TNewError>(source, errorSelector);
        }

        /// <summary>
        /// State-passing overload of <see cref="SelectFailure{T, TError, TNewError}(Observable{Result{T, TError}}, Func{TError, TNewError})"/>
        /// that passes <paramref name="state"/> to <paramref name="errorSelector"/> without a closure.
        /// </summary>
        public static Observable<Result<T, TNewError>> SelectFailure<T, TError, TNewError, TState>(
            this Observable<Result<T, TError>> source,
            TState state,
            Func<TError, TState, TNewError> errorSelector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (errorSelector == null) throw new ArgumentNullException(nameof(errorSelector));
            return new MapErrorStateObservable<T, TError, TNewError, TState>(source, state, errorSelector);
        }

        /// <summary>
        /// Validates each successful <see cref="Result{T, TError}"/> with <paramref name="predicate"/>,
        /// replacing items that fail the check with <see cref="Result{T, TError}.Failure(TError)"/>.
        /// Existing failures pass through unchanged.
        /// </summary>
        public static Observable<Result<T, TError>> EnsureSuccess<T, TError>(
            this Observable<Result<T, TError>> source,
            Func<T, bool> predicate,
            TError error)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            return new EnsureObservable<T, TError>(source, predicate, error);
        }

        /// <summary>
        /// State-passing overload of <see cref="EnsureSuccess{T, TError}(Observable{Result{T, TError}}, Func{T, bool}, TError)"/>
        /// that passes <paramref name="state"/> to <paramref name="predicate"/> without a closure.
        /// </summary>
        public static Observable<Result<T, TError>> EnsureSuccess<T, TError, TState>(
            this Observable<Result<T, TError>> source,
            TState state,
            Func<T, TState, bool> predicate,
            TError error)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            return new EnsureStateObservable<T, TError, TState>(source, state, predicate, error);
        }

        /// <summary>
        /// Subscribes to a stream of <see cref="Result{T, TError}"/> values, dispatching successes to
        /// <paramref name="onSuccess"/> and failures to <paramref name="onFailure"/>.
        /// Named <c>SubscribeResult</c> rather than <c>Subscribe</c> so R3's two-lambda
        /// <c>Subscribe(Action&lt;T&gt;, Action&lt;R3.Result&gt;)</c> never becomes ambiguous.
        /// </summary>
        public static IDisposable SubscribeResult<T, TError>(
            this Observable<Result<T, TError>> source,
            Action<T> onSuccess,
            Action<TError> onFailure)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (onSuccess == null) throw new ArgumentNullException(nameof(onSuccess));
            if (onFailure == null) throw new ArgumentNullException(nameof(onFailure));
            return source.Subscribe(new SubscribeResultObserver<T, TError>(onSuccess, onFailure));
        }

        /// <summary>
        /// State-passing overload of <see cref="SubscribeResult{T, TError}(Observable{Result{T, TError}}, Action{T}, Action{TError})"/>
        /// that passes <paramref name="state"/> to both callbacks without a closure.
        /// </summary>
        public static IDisposable SubscribeResult<T, TError, TState>(
            this Observable<Result<T, TError>> source,
            TState state,
            Action<T, TState> onSuccess,
            Action<TError, TState> onFailure)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (onSuccess == null) throw new ArgumentNullException(nameof(onSuccess));
            if (onFailure == null) throw new ArgumentNullException(nameof(onFailure));
            return source.Subscribe(new SubscribeResultStateObserver<T, TError, TState>(state, onSuccess, onFailure));
        }

        /// <summary>
        /// Lifts an <see cref="Observable{T}"/> into <see cref="Observable{T}"/> of
        /// <see cref="Result{T, TError}"/>, wrapping each emitted value as a success and turning each
        /// non-terminal <c>OnErrorResume</c> exception into a failure value through
        /// <paramref name="errorFactory"/>. Terminal <c>OnCompleted</c> signals pass through unchanged.
        /// </summary>
        public static Observable<Result<T, TError>> ToResultObservable<T, TError>(
            this Observable<T> source,
            Func<Exception, TError> errorFactory)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (errorFactory == null) throw new ArgumentNullException(nameof(errorFactory));
            return new ToResultObservableImpl<T, TError>(source, errorFactory);
        }

        /// <summary>
        /// State-passing overload of <see cref="ToResultObservable{T, TError}(Observable{T}, Func{Exception, TError})"/>
        /// that passes <paramref name="state"/> to <paramref name="errorFactory"/> without a closure.
        /// </summary>
        public static Observable<Result<T, TError>> ToResultObservable<T, TError, TState>(
            this Observable<T> source,
            TState state,
            Func<Exception, TState, TError> errorFactory)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (errorFactory == null) throw new ArgumentNullException(nameof(errorFactory));
            return new ToResultStateObservableImpl<T, TError, TState>(source, state, errorFactory);
        }

        private sealed class WhereSuccessObservable<T, TError> : Observable<T>
        {
            private readonly Observable<Result<T, TError>> _source;

            public WhereSuccessObservable(Observable<Result<T, TError>> source)
            {
                _source = source;
            }

            protected override IDisposable SubscribeCore(Observer<T> observer)
            {
                return _source.Subscribe(new WhereSuccessObserver(observer));
            }

            private sealed class WhereSuccessObserver : Observer<Result<T, TError>>
            {
                private readonly Observer<T> _observer;

                public WhereSuccessObserver(Observer<T> observer)
                {
                    _observer = observer;
                }

                protected override void OnNextCore(Result<T, TError> value)
                {
                    if (value.TryGetValue(out var ok))
                    {
                        _observer.OnNext(ok);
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

        private sealed class WhereFailureObservable<T, TError> : Observable<TError>
        {
            private readonly Observable<Result<T, TError>> _source;

            public WhereFailureObservable(Observable<Result<T, TError>> source)
            {
                _source = source;
            }

            protected override IDisposable SubscribeCore(Observer<TError> observer)
            {
                return _source.Subscribe(new WhereFailureObserver(observer));
            }

            private sealed class WhereFailureObserver : Observer<Result<T, TError>>
            {
                private readonly Observer<TError> _observer;

                public WhereFailureObserver(Observer<TError> observer)
                {
                    _observer = observer;
                }

                protected override void OnNextCore(Result<T, TError> value)
                {
                    if (value.TryGetError(out var error))
                    {
                        _observer.OnNext(error);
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

        private sealed class MapObservable<TOriginal, TNew, TError> : Observable<Result<TNew, TError>>
        {
            private readonly Observable<Result<TOriginal, TError>> _source;
            private readonly Func<TOriginal, TNew> _selector;

            public MapObservable(Observable<Result<TOriginal, TError>> source, Func<TOriginal, TNew> selector)
            {
                _source = source;
                _selector = selector;
            }

            protected override IDisposable SubscribeCore(Observer<Result<TNew, TError>> observer)
            {
                return _source.Subscribe(new MapObserver(observer, _selector));
            }

            private sealed class MapObserver : Observer<Result<TOriginal, TError>>
            {
                private readonly Observer<Result<TNew, TError>> _observer;
                private readonly Func<TOriginal, TNew> _selector;

                public MapObserver(Observer<Result<TNew, TError>> observer, Func<TOriginal, TNew> selector)
                {
                    _observer = observer;
                    _selector = selector;
                }

                protected override void OnNextCore(Result<TOriginal, TError> value)
                {
                    // Avoid ResultExtensions.Map/Bind/Tap/MapError/Ensure here: those method groups
                    // also carry UniTask/Awaitable overloads in NOPE.Runtime, so overload resolution
                    // would force NOPE.R3 to reference UniTask or UnityEngine (CS0012) even though
                    // NOPE.R3 is intentionally independent of both (#88).
                    if (value.TryGetValue(out var ok))
                    {
                        _observer.OnNext(Result<TNew, TError>.Success(_selector(ok)));
                    }
                    else
                    {
                        value.TryGetError(out var error);
                        _observer.OnNext(Result<TNew, TError>.Failure(error));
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

        private sealed class MapStateObservable<TOriginal, TNew, TError, TState> : Observable<Result<TNew, TError>>
        {
            private readonly Observable<Result<TOriginal, TError>> _source;
            private readonly TState _state;
            private readonly Func<TOriginal, TState, TNew> _selector;

            public MapStateObservable(
                Observable<Result<TOriginal, TError>> source,
                TState state,
                Func<TOriginal, TState, TNew> selector)
            {
                _source = source;
                _state = state;
                _selector = selector;
            }

            protected override IDisposable SubscribeCore(Observer<Result<TNew, TError>> observer)
            {
                return _source.Subscribe(new MapStateObserver(observer, _state, _selector));
            }

            private sealed class MapStateObserver : Observer<Result<TOriginal, TError>>
            {
                private readonly Observer<Result<TNew, TError>> _observer;
                private readonly TState _state;
                private readonly Func<TOriginal, TState, TNew> _selector;

                public MapStateObserver(
                    Observer<Result<TNew, TError>> observer,
                    TState state,
                    Func<TOriginal, TState, TNew> selector)
                {
                    _observer = observer;
                    _state = state;
                    _selector = selector;
                }

                protected override void OnNextCore(Result<TOriginal, TError> value)
                {
                    if (value.TryGetValue(out var ok))
                    {
                        _observer.OnNext(Result<TNew, TError>.Success(_selector(ok, _state)));
                    }
                    else
                    {
                        value.TryGetError(out var error);
                        _observer.OnNext(Result<TNew, TError>.Failure(error));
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

        private sealed class BindObservable<TOriginal, TNew, TError> : Observable<Result<TNew, TError>>
        {
            private readonly Observable<Result<TOriginal, TError>> _source;
            private readonly Func<TOriginal, Result<TNew, TError>> _binder;

            public BindObservable(Observable<Result<TOriginal, TError>> source, Func<TOriginal, Result<TNew, TError>> binder)
            {
                _source = source;
                _binder = binder;
            }

            protected override IDisposable SubscribeCore(Observer<Result<TNew, TError>> observer)
            {
                return _source.Subscribe(new BindObserver(observer, _binder));
            }

            private sealed class BindObserver : Observer<Result<TOriginal, TError>>
            {
                private readonly Observer<Result<TNew, TError>> _observer;
                private readonly Func<TOriginal, Result<TNew, TError>> _binder;

                public BindObserver(Observer<Result<TNew, TError>> observer, Func<TOriginal, Result<TNew, TError>> binder)
                {
                    _observer = observer;
                    _binder = binder;
                }

                protected override void OnNextCore(Result<TOriginal, TError> value)
                {
                    if (value.TryGetValue(out var ok))
                    {
                        _observer.OnNext(_binder(ok));
                    }
                    else
                    {
                        value.TryGetError(out var error);
                        _observer.OnNext(Result<TNew, TError>.Failure(error));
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

        private sealed class BindStateObservable<TOriginal, TNew, TError, TState> : Observable<Result<TNew, TError>>
        {
            private readonly Observable<Result<TOriginal, TError>> _source;
            private readonly TState _state;
            private readonly Func<TOriginal, TState, Result<TNew, TError>> _binder;

            public BindStateObservable(
                Observable<Result<TOriginal, TError>> source,
                TState state,
                Func<TOriginal, TState, Result<TNew, TError>> binder)
            {
                _source = source;
                _state = state;
                _binder = binder;
            }

            protected override IDisposable SubscribeCore(Observer<Result<TNew, TError>> observer)
            {
                return _source.Subscribe(new BindStateObserver(observer, _state, _binder));
            }

            private sealed class BindStateObserver : Observer<Result<TOriginal, TError>>
            {
                private readonly Observer<Result<TNew, TError>> _observer;
                private readonly TState _state;
                private readonly Func<TOriginal, TState, Result<TNew, TError>> _binder;

                public BindStateObserver(
                    Observer<Result<TNew, TError>> observer,
                    TState state,
                    Func<TOriginal, TState, Result<TNew, TError>> binder)
                {
                    _observer = observer;
                    _state = state;
                    _binder = binder;
                }

                protected override void OnNextCore(Result<TOriginal, TError> value)
                {
                    if (value.TryGetValue(out var ok))
                    {
                        _observer.OnNext(_binder(ok, _state));
                    }
                    else
                    {
                        value.TryGetError(out var error);
                        _observer.OnNext(Result<TNew, TError>.Failure(error));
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

        private sealed class BindAwaitSelector<TOriginal, TNew, TError>
        {
            private readonly Func<TOriginal, CancellationToken, ValueTask<Result<TNew, TError>>> _asyncBinder;

            public BindAwaitSelector(Func<TOriginal, CancellationToken, ValueTask<Result<TNew, TError>>> asyncBinder)
            {
                _asyncBinder = asyncBinder;
            }

            public ValueTask<Result<TNew, TError>> Invoke(Result<TOriginal, TError> result, CancellationToken cancellationToken)
            {
                if (result.TryGetValue(out var value))
                {
                    return _asyncBinder(value, cancellationToken);
                }

                result.TryGetError(out var error);
                return new ValueTask<Result<TNew, TError>>(Result<TNew, TError>.Failure(error));
            }
        }

        private sealed class BindAwaitStateSelector<TOriginal, TNew, TError, TState>
        {
            private readonly TState _state;
            private readonly Func<TOriginal, TState, CancellationToken, ValueTask<Result<TNew, TError>>> _asyncBinder;

            public BindAwaitStateSelector(
                TState state,
                Func<TOriginal, TState, CancellationToken, ValueTask<Result<TNew, TError>>> asyncBinder)
            {
                _state = state;
                _asyncBinder = asyncBinder;
            }

            public ValueTask<Result<TNew, TError>> Invoke(Result<TOriginal, TError> result, CancellationToken cancellationToken)
            {
                if (result.TryGetValue(out var value))
                {
                    return _asyncBinder(value, _state, cancellationToken);
                }

                result.TryGetError(out var error);
                return new ValueTask<Result<TNew, TError>>(Result<TNew, TError>.Failure(error));
            }
        }

        private sealed class TapObservable<T, TError> : Observable<Result<T, TError>>
        {
            private readonly Observable<Result<T, TError>> _source;
            private readonly Action<T> _action;

            public TapObservable(Observable<Result<T, TError>> source, Action<T> action)
            {
                _source = source;
                _action = action;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                return _source.Subscribe(new TapObserver(observer, _action));
            }

            private sealed class TapObserver : Observer<Result<T, TError>>
            {
                private readonly Observer<Result<T, TError>> _observer;
                private readonly Action<T> _action;

                public TapObserver(Observer<Result<T, TError>> observer, Action<T> action)
                {
                    _observer = observer;
                    _action = action;
                }

                protected override void OnNextCore(Result<T, TError> value)
                {
                    if (value.TryGetValue(out var ok))
                    {
                        _action(ok);
                    }

                    _observer.OnNext(value);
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

        private sealed class TapStateObservable<T, TError, TState> : Observable<Result<T, TError>>
        {
            private readonly Observable<Result<T, TError>> _source;
            private readonly TState _state;
            private readonly Action<T, TState> _action;

            public TapStateObservable(Observable<Result<T, TError>> source, TState state, Action<T, TState> action)
            {
                _source = source;
                _state = state;
                _action = action;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                return _source.Subscribe(new TapStateObserver(observer, _state, _action));
            }

            private sealed class TapStateObserver : Observer<Result<T, TError>>
            {
                private readonly Observer<Result<T, TError>> _observer;
                private readonly TState _state;
                private readonly Action<T, TState> _action;

                public TapStateObserver(Observer<Result<T, TError>> observer, TState state, Action<T, TState> action)
                {
                    _observer = observer;
                    _state = state;
                    _action = action;
                }

                protected override void OnNextCore(Result<T, TError> value)
                {
                    if (value.TryGetValue(out var ok))
                    {
                        _action(ok, _state);
                    }

                    _observer.OnNext(value);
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

        private sealed class TapErrorObservable<T, TError> : Observable<Result<T, TError>>
        {
            private readonly Observable<Result<T, TError>> _source;
            private readonly Action<TError> _action;

            public TapErrorObservable(Observable<Result<T, TError>> source, Action<TError> action)
            {
                _source = source;
                _action = action;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                return _source.Subscribe(new TapErrorObserver(observer, _action));
            }

            private sealed class TapErrorObserver : Observer<Result<T, TError>>
            {
                private readonly Observer<Result<T, TError>> _observer;
                private readonly Action<TError> _action;

                public TapErrorObserver(Observer<Result<T, TError>> observer, Action<TError> action)
                {
                    _observer = observer;
                    _action = action;
                }

                protected override void OnNextCore(Result<T, TError> value)
                {
                    if (value.TryGetError(out var error))
                    {
                        _action(error);
                    }

                    _observer.OnNext(value);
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

        private sealed class TapErrorStateObservable<T, TError, TState> : Observable<Result<T, TError>>
        {
            private readonly Observable<Result<T, TError>> _source;
            private readonly TState _state;
            private readonly Action<TError, TState> _action;

            public TapErrorStateObservable(Observable<Result<T, TError>> source, TState state, Action<TError, TState> action)
            {
                _source = source;
                _state = state;
                _action = action;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                return _source.Subscribe(new TapErrorStateObserver(observer, _state, _action));
            }

            private sealed class TapErrorStateObserver : Observer<Result<T, TError>>
            {
                private readonly Observer<Result<T, TError>> _observer;
                private readonly TState _state;
                private readonly Action<TError, TState> _action;

                public TapErrorStateObserver(Observer<Result<T, TError>> observer, TState state, Action<TError, TState> action)
                {
                    _observer = observer;
                    _state = state;
                    _action = action;
                }

                protected override void OnNextCore(Result<T, TError> value)
                {
                    if (value.TryGetError(out var error))
                    {
                        _action(error, _state);
                    }

                    _observer.OnNext(value);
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

        private sealed class MapErrorObservable<T, TError, TNewError> : Observable<Result<T, TNewError>>
        {
            private readonly Observable<Result<T, TError>> _source;
            private readonly Func<TError, TNewError> _errorSelector;

            public MapErrorObservable(Observable<Result<T, TError>> source, Func<TError, TNewError> errorSelector)
            {
                _source = source;
                _errorSelector = errorSelector;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TNewError>> observer)
            {
                return _source.Subscribe(new MapErrorObserver(observer, _errorSelector));
            }

            private sealed class MapErrorObserver : Observer<Result<T, TError>>
            {
                private readonly Observer<Result<T, TNewError>> _observer;
                private readonly Func<TError, TNewError> _errorSelector;

                public MapErrorObserver(Observer<Result<T, TNewError>> observer, Func<TError, TNewError> errorSelector)
                {
                    _observer = observer;
                    _errorSelector = errorSelector;
                }

                protected override void OnNextCore(Result<T, TError> value)
                {
                    if (value.TryGetValue(out var ok))
                    {
                        _observer.OnNext(Result<T, TNewError>.Success(ok));
                    }
                    else
                    {
                        value.TryGetError(out var error);
                        _observer.OnNext(Result<T, TNewError>.Failure(_errorSelector(error)));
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

        private sealed class MapErrorStateObservable<T, TError, TNewError, TState> : Observable<Result<T, TNewError>>
        {
            private readonly Observable<Result<T, TError>> _source;
            private readonly TState _state;
            private readonly Func<TError, TState, TNewError> _errorSelector;

            public MapErrorStateObservable(
                Observable<Result<T, TError>> source,
                TState state,
                Func<TError, TState, TNewError> errorSelector)
            {
                _source = source;
                _state = state;
                _errorSelector = errorSelector;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TNewError>> observer)
            {
                return _source.Subscribe(new MapErrorStateObserver(observer, _state, _errorSelector));
            }

            private sealed class MapErrorStateObserver : Observer<Result<T, TError>>
            {
                private readonly Observer<Result<T, TNewError>> _observer;
                private readonly TState _state;
                private readonly Func<TError, TState, TNewError> _errorSelector;

                public MapErrorStateObserver(
                    Observer<Result<T, TNewError>> observer,
                    TState state,
                    Func<TError, TState, TNewError> errorSelector)
                {
                    _observer = observer;
                    _state = state;
                    _errorSelector = errorSelector;
                }

                protected override void OnNextCore(Result<T, TError> value)
                {
                    if (value.TryGetValue(out var ok))
                    {
                        _observer.OnNext(Result<T, TNewError>.Success(ok));
                    }
                    else
                    {
                        value.TryGetError(out var error);
                        _observer.OnNext(Result<T, TNewError>.Failure(_errorSelector(error, _state)));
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

        private sealed class EnsureObservable<T, TError> : Observable<Result<T, TError>>
        {
            private readonly Observable<Result<T, TError>> _source;
            private readonly Func<T, bool> _predicate;
            private readonly TError _error;

            public EnsureObservable(Observable<Result<T, TError>> source, Func<T, bool> predicate, TError error)
            {
                _source = source;
                _predicate = predicate;
                _error = error;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                return _source.Subscribe(new EnsureObserver(observer, _predicate, _error));
            }

            private sealed class EnsureObserver : Observer<Result<T, TError>>
            {
                private readonly Observer<Result<T, TError>> _observer;
                private readonly Func<T, bool> _predicate;
                private readonly TError _error;

                public EnsureObserver(Observer<Result<T, TError>> observer, Func<T, bool> predicate, TError error)
                {
                    _observer = observer;
                    _predicate = predicate;
                    _error = error;
                }

                protected override void OnNextCore(Result<T, TError> value)
                {
                    if (value.TryGetValue(out var ok) && !_predicate(ok))
                    {
                        _observer.OnNext(Result<T, TError>.Failure(_error));
                        return;
                    }

                    _observer.OnNext(value);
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

        private sealed class EnsureStateObservable<T, TError, TState> : Observable<Result<T, TError>>
        {
            private readonly Observable<Result<T, TError>> _source;
            private readonly TState _state;
            private readonly Func<T, TState, bool> _predicate;
            private readonly TError _error;

            public EnsureStateObservable(
                Observable<Result<T, TError>> source,
                TState state,
                Func<T, TState, bool> predicate,
                TError error)
            {
                _source = source;
                _state = state;
                _predicate = predicate;
                _error = error;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                return _source.Subscribe(new EnsureStateObserver(observer, _state, _predicate, _error));
            }

            private sealed class EnsureStateObserver : Observer<Result<T, TError>>
            {
                private readonly Observer<Result<T, TError>> _observer;
                private readonly TState _state;
                private readonly Func<T, TState, bool> _predicate;
                private readonly TError _error;

                public EnsureStateObserver(
                    Observer<Result<T, TError>> observer,
                    TState state,
                    Func<T, TState, bool> predicate,
                    TError error)
                {
                    _observer = observer;
                    _state = state;
                    _predicate = predicate;
                    _error = error;
                }

                protected override void OnNextCore(Result<T, TError> value)
                {
                    if (value.TryGetValue(out var ok) && !_predicate(ok, _state))
                    {
                        _observer.OnNext(Result<T, TError>.Failure(_error));
                        return;
                    }

                    _observer.OnNext(value);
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

        private sealed class SubscribeResultObserver<T, TError> : Observer<Result<T, TError>>
        {
            private readonly Action<T> _onSuccess;
            private readonly Action<TError> _onFailure;

            public SubscribeResultObserver(Action<T> onSuccess, Action<TError> onFailure)
            {
                _onSuccess = onSuccess;
                _onFailure = onFailure;
            }

            protected override void OnNextCore(Result<T, TError> value)
            {
                if (value.TryGetValue(out var ok))
                {
                    _onSuccess(ok);
                }
                else
                {
                    value.TryGetError(out var error);
                    _onFailure(error);
                }
            }

            protected override void OnErrorResumeCore(Exception error)
            {
                ObservableSystem.GetUnhandledExceptionHandler().Invoke(error);
            }

            protected override void OnCompletedCore(global::R3.Result result)
            {
                if (result.IsFailure)
                {
                    ObservableSystem.GetUnhandledExceptionHandler().Invoke(result.Exception);
                }
            }
        }

        private sealed class SubscribeResultStateObserver<T, TError, TState> : Observer<Result<T, TError>>
        {
            private readonly TState _state;
            private readonly Action<T, TState> _onSuccess;
            private readonly Action<TError, TState> _onFailure;

            public SubscribeResultStateObserver(
                TState state,
                Action<T, TState> onSuccess,
                Action<TError, TState> onFailure)
            {
                _state = state;
                _onSuccess = onSuccess;
                _onFailure = onFailure;
            }

            protected override void OnNextCore(Result<T, TError> value)
            {
                if (value.TryGetValue(out var ok))
                {
                    _onSuccess(ok, _state);
                }
                else
                {
                    value.TryGetError(out var error);
                    _onFailure(error, _state);
                }
            }

            protected override void OnErrorResumeCore(Exception error)
            {
                ObservableSystem.GetUnhandledExceptionHandler().Invoke(error);
            }

            protected override void OnCompletedCore(global::R3.Result result)
            {
                if (result.IsFailure)
                {
                    ObservableSystem.GetUnhandledExceptionHandler().Invoke(result.Exception);
                }
            }
        }

        private sealed class ToResultObservableImpl<T, TError> : Observable<Result<T, TError>>
        {
            private readonly Observable<T> _source;
            private readonly Func<Exception, TError> _errorFactory;

            public ToResultObservableImpl(Observable<T> source, Func<Exception, TError> errorFactory)
            {
                _source = source;
                _errorFactory = errorFactory;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                return _source.Subscribe(new ToResultObserver(observer, _errorFactory));
            }

            private sealed class ToResultObserver : Observer<T>
            {
                private readonly Observer<Result<T, TError>> _observer;
                private readonly Func<Exception, TError> _errorFactory;

                public ToResultObserver(Observer<Result<T, TError>> observer, Func<Exception, TError> errorFactory)
                {
                    _observer = observer;
                    _errorFactory = errorFactory;
                }

                protected override void OnNextCore(T value)
                {
                    _observer.OnNext(Result<T, TError>.Success(value));
                }

                protected override void OnErrorResumeCore(Exception error)
                {
                    TError mapped;
                    try
                    {
                        mapped = _errorFactory(error);
                    }
                    catch (Exception factoryError)
                    {
                        _observer.OnErrorResume(factoryError);
                        return;
                    }

                    _observer.OnNext(Result<T, TError>.Failure(mapped));
                }

                protected override void OnCompletedCore(global::R3.Result result)
                {
                    _observer.OnCompleted(result);
                }
            }
        }

        private sealed class ToResultStateObservableImpl<T, TError, TState> : Observable<Result<T, TError>>
        {
            private readonly Observable<T> _source;
            private readonly TState _state;
            private readonly Func<Exception, TState, TError> _errorFactory;

            public ToResultStateObservableImpl(
                Observable<T> source,
                TState state,
                Func<Exception, TState, TError> errorFactory)
            {
                _source = source;
                _state = state;
                _errorFactory = errorFactory;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                return _source.Subscribe(new ToResultStateObserver(observer, _state, _errorFactory));
            }

            private sealed class ToResultStateObserver : Observer<T>
            {
                private readonly Observer<Result<T, TError>> _observer;
                private readonly TState _state;
                private readonly Func<Exception, TState, TError> _errorFactory;

                public ToResultStateObserver(
                    Observer<Result<T, TError>> observer,
                    TState state,
                    Func<Exception, TState, TError> errorFactory)
                {
                    _observer = observer;
                    _state = state;
                    _errorFactory = errorFactory;
                }

                protected override void OnNextCore(T value)
                {
                    _observer.OnNext(Result<T, TError>.Success(value));
                }

                protected override void OnErrorResumeCore(Exception error)
                {
                    TError mapped;
                    try
                    {
                        mapped = _errorFactory(error, _state);
                    }
                    catch (Exception factoryError)
                    {
                        _observer.OnErrorResume(factoryError);
                        return;
                    }

                    _observer.OnNext(Result<T, TError>.Failure(mapped));
                }

                protected override void OnCompletedCore(global::R3.Result result)
                {
                    _observer.OnCompleted(result);
                }
            }
        }
    }
}
