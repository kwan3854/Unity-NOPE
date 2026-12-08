#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// Returns the result if it is `Success`; otherwise returns the provided `fallbackResult`.
        /// </summary>
        public static Result<T, E> Or<T, E>(
            this Result<T, E> result,
            Result<T, E> fallbackResult)
        {
            return result.IsSuccess ? result : fallbackResult;
        }

#if NOPE_UNITASK
        // --- UniTask --

        /// <summary>
        /// Returns the result if it is `Success`; otherwise returns the provided `fallbackResult`.
        /// </summary>
        public static async UniTask<Result<T, E>> Or<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Result<T, E> fallbackResult)
        {
            var result = await asyncResult;
            return result.Or(fallbackResult);
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise returns the provided `fallbackResult`.
        /// </summary>
        public static async UniTask<Result<T, E>> Or<T, E>(
            this Result<T, E> result,
            UniTask<Result<T, E>> asyncFallbackResult)
        {
            if (result.IsSuccess)
            {
                // The fallback is not needed: observe it instead of dropping it (#60).
                DroppedTask.Observe(asyncFallbackResult);
                return result;
            }

            return await asyncFallbackResult;
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise returns the provided `fallbackResult`.
        /// </summary>
        public static async UniTask<Result<T, E>> Or<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            UniTask<Result<T, E>> asyncFallbackResult)
        {
            var fallbackAwaited = false;
            try
            {
                var result = await asyncResult;
                if (result.IsSuccess)
                    return result;

                fallbackAwaited = true;
                return await asyncFallbackResult;
            }
            finally
            {
                // A success, a fault or a cancellation of the receiver leaves the fallback un-awaited: observe it (#60).
                if (!fallbackAwaited)
                    DroppedTask.Observe(asyncFallbackResult);
            }
        }
#endif

#if NOPE_AWAITABLE
        // --- Awaitable ---

        /// <summary>
        /// Returns the result if it is `Success`; otherwise returns the provided `fallbackResult`.
        /// </summary>
        public static async Awaitable<Result<T, E>> Or<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Result<T, E> fallbackResult)
        {
            var result = await asyncResult;
            return result.Or(fallbackResult);
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise returns the provided `fallbackResult`.
        /// </summary>
        public static async Awaitable<Result<T, E>> Or<T, E>(
            this Result<T, E> result,
            Awaitable<Result<T, E>> asyncFallbackResult)
        {
            if (result.IsSuccess)
            {
                // The fallback is not needed: observe it instead of dropping it (#60).
                DroppedTask.Observe(asyncFallbackResult);
                return result;
            }

            return await asyncFallbackResult;
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise returns the provided `fallbackResult`.
        /// </summary>
        public static async Awaitable<Result<T, E>> Or<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Awaitable<Result<T, E>> asyncFallbackResult)
        {
            var fallbackAwaited = false;
            try
            {
                var result = await asyncResult;
                if (result.IsSuccess)
                    return result;

                fallbackAwaited = true;
                return await asyncFallbackResult;
            }
            finally
            {
                // A success, a fault or a cancellation of the receiver leaves the fallback un-awaited: observe it (#60).
                if (!fallbackAwaited)
                    DroppedTask.Observe(asyncFallbackResult);
            }
        }
#endif
    }
}
