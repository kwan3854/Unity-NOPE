using System;
using System.Threading;
using System.Threading.Tasks;
using NOPE.Runtime.Core.Result;
using R3;

namespace NOPE.R3
{
    /// <summary>
    /// Factories that turn asynchronous calls into cold <see cref="Observable{T}"/> streams of
    /// <see cref="Result{T, TError}"/>.
    /// </summary>
    public static class NopeObservable
    {
        /// <summary>
        /// Creates a cold observable that invokes <paramref name="asyncFactory"/> on each subscription,
        /// emitting <see cref="Result{T, TError}.Success(T)"/> on completion or
        /// <see cref="Result{T, TError}.Failure(TError)"/> for non-cancellation exceptions mapped through
        /// <paramref name="errorFactory"/>. Disposing the subscription cancels the token passed to
        /// <paramref name="asyncFactory"/>; external <see cref="OperationCanceledException"/>s
        /// terminate the stream with failure rather than being mapped to <typeparamref name="TError"/>.
        /// </summary>
        public static Observable<Result<T, TError>> FromAsync<T, TError>(
            Func<CancellationToken, ValueTask<T>> asyncFactory,
            Func<Exception, TError> errorFactory)
        {
            if (asyncFactory == null) throw new ArgumentNullException(nameof(asyncFactory));
            if (errorFactory == null) throw new ArgumentNullException(nameof(errorFactory));
            return new FromAsyncObservable<T, TError>(asyncFactory, errorFactory);
        }

        /// <summary>
        /// State-passing overload of <see cref="FromAsync{T, TError}(Func{CancellationToken, ValueTask{T}}, Func{Exception, TError})"/>
        /// that passes <paramref name="state"/> to <paramref name="asyncFactory"/> without a closure.
        /// </summary>
        public static Observable<Result<T, TError>> FromAsync<T, TError, TState>(
            TState state,
            Func<TState, CancellationToken, ValueTask<T>> asyncFactory,
            Func<Exception, TError> errorFactory)
        {
            if (asyncFactory == null) throw new ArgumentNullException(nameof(asyncFactory));
            if (errorFactory == null) throw new ArgumentNullException(nameof(errorFactory));
            return new FromAsyncStateObservable<T, TError, TState>(state, asyncFactory, errorFactory);
        }

        /// <summary>
        /// Creates a cold observable that invokes a <see cref="Result{T, TError}"/>-returning async call
        /// on each subscription, emitting its result and mapping unexpected non-cancellation exceptions
        /// through <paramref name="errorFactory"/>. Disposing the subscription cancels the token passed
        /// to <paramref name="asyncFactory"/>; external <see cref="OperationCanceledException"/>s
        /// terminate the stream with failure rather than being mapped to <typeparamref name="TError"/>.
        /// </summary>
        public static Observable<Result<T, TError>> FromResultAsync<T, TError>(
            Func<CancellationToken, ValueTask<Result<T, TError>>> asyncFactory,
            Func<Exception, TError> errorFactory)
        {
            if (asyncFactory == null) throw new ArgumentNullException(nameof(asyncFactory));
            if (errorFactory == null) throw new ArgumentNullException(nameof(errorFactory));
            return new FromResultAsyncObservable<T, TError>(asyncFactory, errorFactory);
        }

        /// <summary>
        /// State-passing overload of <see cref="FromResultAsync{T, TError}(Func{CancellationToken, ValueTask{Result{T, TError}}}, Func{Exception, TError})"/>
        /// that passes <paramref name="state"/> to <paramref name="asyncFactory"/> without a closure.
        /// </summary>
        public static Observable<Result<T, TError>> FromResultAsync<T, TError, TState>(
            TState state,
            Func<TState, CancellationToken, ValueTask<Result<T, TError>>> asyncFactory,
            Func<Exception, TError> errorFactory)
        {
            if (asyncFactory == null) throw new ArgumentNullException(nameof(asyncFactory));
            if (errorFactory == null) throw new ArgumentNullException(nameof(errorFactory));
            return new FromResultAsyncStateObservable<T, TError, TState>(state, asyncFactory, errorFactory);
        }

        private static void EmitMappedError<T, TError>(
            Observer<Result<T, TError>> observer,
            AsyncSubscription subscription,
            Exception error,
            Func<Exception, TError> errorFactory)
        {
            TError mapped;
            try
            {
                mapped = errorFactory(error);
            }
            catch (Exception factoryError)
            {
                if (!subscription.IsDisposed)
                {
                    observer.OnCompleted(global::R3.Result.Failure(factoryError));
                }

                return;
            }

            observer.OnNext(Result<T, TError>.Failure(mapped));
            if (!subscription.IsDisposed)
            {
                observer.OnCompleted();
            }
        }

        private static void CompleteValueSynchronously<T, TError>(
            ValueTask<T> task,
            Observer<Result<T, TError>> observer,
            AsyncSubscription subscription,
            Func<Exception, TError> errorFactory)
        {
            T value;
            try
            {
                value = task.GetAwaiter().GetResult();
            }
            catch (OperationCanceledException ex)
            {
                subscription.MarkCompletedAndRelease();
                if (!subscription.IsDisposed)
                {
                    observer.OnCompleted(global::R3.Result.Failure(ex));
                }

                return;
            }
            catch (Exception ex)
            {
                subscription.MarkCompletedAndRelease();
                if (!subscription.IsDisposed)
                {
                    EmitMappedError(observer, subscription, ex, errorFactory);
                }

                return;
            }

            subscription.MarkCompletedAndRelease();
            if (!subscription.IsDisposed)
            {
                observer.OnNext(Result<T, TError>.Success(value));
                if (!subscription.IsDisposed)
                {
                    observer.OnCompleted();
                }
            }
        }

        private static async void AwaitValueAndComplete<T, TError>(
            ValueTask<T> task,
            Observer<Result<T, TError>> observer,
            AsyncSubscription subscription,
            Func<Exception, TError> errorFactory)
        {
            T value;
            try
            {
                value = await task;
            }
            catch (OperationCanceledException ex)
            {
                subscription.MarkCompletedAndRelease();
                if (!subscription.IsDisposed)
                {
                    observer.OnCompleted(global::R3.Result.Failure(ex));
                }

                return;
            }
            catch (Exception ex)
            {
                subscription.MarkCompletedAndRelease();
                if (!subscription.IsDisposed)
                {
                    EmitMappedError(observer, subscription, ex, errorFactory);
                }

                return;
            }

            subscription.MarkCompletedAndRelease();
            if (!subscription.IsDisposed)
            {
                observer.OnNext(Result<T, TError>.Success(value));
                if (!subscription.IsDisposed)
                {
                    observer.OnCompleted();
                }
            }
        }

        private static void CompleteResultSynchronously<T, TError>(
            ValueTask<Result<T, TError>> task,
            Observer<Result<T, TError>> observer,
            AsyncSubscription subscription,
            Func<Exception, TError> errorFactory)
        {
            Result<T, TError> result;
            try
            {
                result = task.GetAwaiter().GetResult();
            }
            catch (OperationCanceledException ex)
            {
                subscription.MarkCompletedAndRelease();
                if (!subscription.IsDisposed)
                {
                    observer.OnCompleted(global::R3.Result.Failure(ex));
                }

                return;
            }
            catch (Exception ex)
            {
                subscription.MarkCompletedAndRelease();
                if (!subscription.IsDisposed)
                {
                    EmitMappedError(observer, subscription, ex, errorFactory);
                }

                return;
            }

            subscription.MarkCompletedAndRelease();
            if (!subscription.IsDisposed)
            {
                observer.OnNext(result);
                if (!subscription.IsDisposed)
                {
                    observer.OnCompleted();
                }
            }
        }

        private static async void AwaitResultAndComplete<T, TError>(
            ValueTask<Result<T, TError>> task,
            Observer<Result<T, TError>> observer,
            AsyncSubscription subscription,
            Func<Exception, TError> errorFactory)
        {
            Result<T, TError> result;
            try
            {
                result = await task;
            }
            catch (OperationCanceledException ex)
            {
                subscription.MarkCompletedAndRelease();
                if (!subscription.IsDisposed)
                {
                    observer.OnCompleted(global::R3.Result.Failure(ex));
                }

                return;
            }
            catch (Exception ex)
            {
                subscription.MarkCompletedAndRelease();
                if (!subscription.IsDisposed)
                {
                    EmitMappedError(observer, subscription, ex, errorFactory);
                }

                return;
            }

            subscription.MarkCompletedAndRelease();
            if (!subscription.IsDisposed)
            {
                observer.OnNext(result);
                if (!subscription.IsDisposed)
                {
                    observer.OnCompleted();
                }
            }
        }

        private sealed class FromAsyncObservable<T, TError> : Observable<Result<T, TError>>
        {
            private readonly Func<CancellationToken, ValueTask<T>> _asyncFactory;
            private readonly Func<Exception, TError> _errorFactory;

            public FromAsyncObservable(
                Func<CancellationToken, ValueTask<T>> asyncFactory,
                Func<Exception, TError> errorFactory)
            {
                _asyncFactory = asyncFactory;
                _errorFactory = errorFactory;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                var subscription = new AsyncSubscription();
                ValueTask<T> task;
                try
                {
                    task = _asyncFactory(subscription.Token);
                }
                catch (OperationCanceledException ex)
                {
                    subscription.MarkCompletedAndRelease();
                    if (!subscription.IsDisposed)
                    {
                        observer.OnCompleted(global::R3.Result.Failure(ex));
                    }

                    return subscription;
                }
                catch (Exception ex)
                {
                    subscription.MarkCompletedAndRelease();
                    if (!subscription.IsDisposed)
                    {
                        EmitMappedError(observer, subscription, ex, _errorFactory);
                    }

                    return subscription;
                }

                if (task.IsCompleted)
                {
                    CompleteValueSynchronously(task, observer, subscription, _errorFactory);
                    return subscription;
                }

                AwaitValueAndComplete(task, observer, subscription, _errorFactory);
                return subscription;
            }
        }

        private sealed class FromAsyncStateObservable<T, TError, TState> : Observable<Result<T, TError>>
        {
            private readonly TState _state;
            private readonly Func<TState, CancellationToken, ValueTask<T>> _asyncFactory;
            private readonly Func<Exception, TError> _errorFactory;

            public FromAsyncStateObservable(
                TState state,
                Func<TState, CancellationToken, ValueTask<T>> asyncFactory,
                Func<Exception, TError> errorFactory)
            {
                _state = state;
                _asyncFactory = asyncFactory;
                _errorFactory = errorFactory;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                var subscription = new AsyncSubscription();
                ValueTask<T> task;
                try
                {
                    task = _asyncFactory(_state, subscription.Token);
                }
                catch (OperationCanceledException ex)
                {
                    subscription.MarkCompletedAndRelease();
                    if (!subscription.IsDisposed)
                    {
                        observer.OnCompleted(global::R3.Result.Failure(ex));
                    }

                    return subscription;
                }
                catch (Exception ex)
                {
                    subscription.MarkCompletedAndRelease();
                    if (!subscription.IsDisposed)
                    {
                        EmitMappedError(observer, subscription, ex, _errorFactory);
                    }

                    return subscription;
                }

                if (task.IsCompleted)
                {
                    CompleteValueSynchronously(task, observer, subscription, _errorFactory);
                    return subscription;
                }

                AwaitValueAndComplete(task, observer, subscription, _errorFactory);
                return subscription;
            }
        }

        private sealed class FromResultAsyncObservable<T, TError> : Observable<Result<T, TError>>
        {
            private readonly Func<CancellationToken, ValueTask<Result<T, TError>>> _asyncFactory;
            private readonly Func<Exception, TError> _errorFactory;

            public FromResultAsyncObservable(
                Func<CancellationToken, ValueTask<Result<T, TError>>> asyncFactory,
                Func<Exception, TError> errorFactory)
            {
                _asyncFactory = asyncFactory;
                _errorFactory = errorFactory;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                var subscription = new AsyncSubscription();
                ValueTask<Result<T, TError>> task;
                try
                {
                    task = _asyncFactory(subscription.Token);
                }
                catch (OperationCanceledException ex)
                {
                    subscription.MarkCompletedAndRelease();
                    if (!subscription.IsDisposed)
                    {
                        observer.OnCompleted(global::R3.Result.Failure(ex));
                    }

                    return subscription;
                }
                catch (Exception ex)
                {
                    subscription.MarkCompletedAndRelease();
                    if (!subscription.IsDisposed)
                    {
                        EmitMappedError(observer, subscription, ex, _errorFactory);
                    }

                    return subscription;
                }

                if (task.IsCompleted)
                {
                    CompleteResultSynchronously(task, observer, subscription, _errorFactory);
                    return subscription;
                }

                AwaitResultAndComplete(task, observer, subscription, _errorFactory);
                return subscription;
            }
        }

        private sealed class FromResultAsyncStateObservable<T, TError, TState> : Observable<Result<T, TError>>
        {
            private readonly TState _state;
            private readonly Func<TState, CancellationToken, ValueTask<Result<T, TError>>> _asyncFactory;
            private readonly Func<Exception, TError> _errorFactory;

            public FromResultAsyncStateObservable(
                TState state,
                Func<TState, CancellationToken, ValueTask<Result<T, TError>>> asyncFactory,
                Func<Exception, TError> errorFactory)
            {
                _state = state;
                _asyncFactory = asyncFactory;
                _errorFactory = errorFactory;
            }

            protected override IDisposable SubscribeCore(Observer<Result<T, TError>> observer)
            {
                var subscription = new AsyncSubscription();
                ValueTask<Result<T, TError>> task;
                try
                {
                    task = _asyncFactory(_state, subscription.Token);
                }
                catch (OperationCanceledException ex)
                {
                    subscription.MarkCompletedAndRelease();
                    if (!subscription.IsDisposed)
                    {
                        observer.OnCompleted(global::R3.Result.Failure(ex));
                    }

                    return subscription;
                }
                catch (Exception ex)
                {
                    subscription.MarkCompletedAndRelease();
                    if (!subscription.IsDisposed)
                    {
                        EmitMappedError(observer, subscription, ex, _errorFactory);
                    }

                    return subscription;
                }

                if (task.IsCompleted)
                {
                    CompleteResultSynchronously(task, observer, subscription, _errorFactory);
                    return subscription;
                }

                AwaitResultAndComplete(task, observer, subscription, _errorFactory);
                return subscription;
            }
        }

        private sealed class AsyncSubscription : IDisposable
        {
            private readonly CancellationTokenSource _cts = new CancellationTokenSource();
            private int _disposed;
            private int _completed;
            private int _refs = 2;

            public CancellationToken Token => _cts.Token;

            public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

            public void MarkCompletedAndRelease()
            {
                Volatile.Write(ref _completed, 1);
                Release();
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                {
                    return;
                }

                try
                {
                    if (Volatile.Read(ref _completed) == 0)
                    {
                        _cts.Cancel();
                    }
                }
                finally
                {
                    Release();
                }
            }

            private void Release()
            {
                if (Interlocked.Decrement(ref _refs) == 0)
                {
                    _cts.Dispose();
                }
            }
        }
    }
}
