// THROWAWAY (#109, reverted by the next commit): two NOPE extensions on R3's Observable<Result<T, E>>, as a NOPE.R3
// could add them, to show that the coexistence jobs fail.
using System;
using R3;

namespace NOPE.Runtime.Core.Result
{
    public static class ThrowawayObservableResultExtensions
    {
#if NOPE_UNITASK
        // Ties with R3's Subscribe(Action<T>, Action<R3.Result>) on a two-lambda call: CS0121 (E-5).
        public static IDisposable Subscribe<T, E>(this Observable<Result<T, E>> source, Action<T> onSuccess, Action<E> onFailure) =>
            ObservableSubscribeExtensions.Subscribe(source, result =>
            {
                if (result.IsSuccess) onSuccess(result.Value);
                else onFailure(result.Error);
            });
#endif
#if NOPE_AWAITABLE
        // Wins over R3's Where(Func<T, bool>) without an error: the call binds another method.
        public static Observable<Result<T, E>> Where<T, E>(this Observable<Result<T, E>> source, Func<Result<T, E>, bool> predicate) =>
            ObservableExtensions.Where(source, predicate);
#endif
    }
}
