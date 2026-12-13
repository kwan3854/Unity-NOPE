using System;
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
    }
}
