#nullable enable

using System;
using NOPE.Runtime.Core.Result;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.OrElse.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.OrElse.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeExtensions
    {
        /// <summary>
        /// If the Maybe has a value, returns it; otherwise executes the fallback function and returns its result.
        /// </summary>
        public static Maybe<T> OrElse<T>(
            this Maybe<T> maybe,
            Func<Maybe<T>> fallbackFunc)
        {
            return maybe._hasValue ? maybe : fallbackFunc();
        }

        /// <summary>
        /// If the Maybe has a value, returns it as a Result.Success; otherwise executes the fallback function and returns its result.
        /// </summary>
        public static Result<T, E> OrElse<T, E>(
            this Maybe<T> maybe,
            Func<Result<T, E>> fallbackFunc)
        {
            return maybe._hasValue
                ? new Result<T, E>(maybe._value, true, default)
                : fallbackFunc();
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.OrElse.template#OrElse
        // --- UniTask-based Async Methods (OrElse) ---

        /// <summary>
        /// Asynchronously returns the maybe if it has a value, otherwise executes the synchronous fallback function.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Maybe<T>> OrElse<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<Maybe<T>> fallbackFunc)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Maybe<T> outcome = default;
            try
            {
                if (asyncMaybe.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncMaybe.GetAwaiter().GetResult().OrElse(fallbackFunc);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Maybe<T>>(ex);
            }

            if (!completed) return OrElseCore<T>(asyncMaybe, fallbackFunc);
            return new UniTask<Maybe<T>>(outcome);
        }

        private static async UniTask<Maybe<T>> OrElseCore<T>(
            UniTask<Maybe<T>> asyncMaybe,
            Func<Maybe<T>> fallbackFunc)
#else
        public static async UniTask<Maybe<T>> OrElse<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<Maybe<T>> fallbackFunc)
#endif
        {
            var maybe = await asyncMaybe;
            return maybe.OrElse(fallbackFunc);
        }

        /// <summary>
        /// Asynchronously returns the maybe if it has a value, otherwise executes the asynchronous fallback function.
        /// </summary>
        public static async UniTask<Maybe<T>> OrElse<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<UniTask<Maybe<T>>> asyncFallbackFunc)
        {
            var maybe = await asyncMaybe;
            return maybe._hasValue ? maybe : await asyncFallbackFunc();
        }

        /// <summary>
        /// Returns the maybe if it has a value, otherwise executes the asynchronous fallback function.
        /// </summary>
        public static UniTask<Maybe<T>> OrElse<T>(
            this Maybe<T> maybe,
            Func<UniTask<Maybe<T>>> asyncFallbackFunc)
        {
            return maybe._hasValue ? UniTask.FromResult(maybe) : asyncFallbackFunc();
        }

        /// <summary>
        /// Asynchronously converts the maybe to a Result, or executes the synchronous fallback function if it has no value.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> OrElse<T, E>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<Result<T, E>> fallbackFunc)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncMaybe.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncMaybe.GetAwaiter().GetResult().OrElse(fallbackFunc);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return OrElseCore<T, E>(asyncMaybe, fallbackFunc);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> OrElseCore<T, E>(
            UniTask<Maybe<T>> asyncMaybe,
            Func<Result<T, E>> fallbackFunc)
#else
        public static async UniTask<Result<T, E>> OrElse<T, E>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<Result<T, E>> fallbackFunc)
#endif
        {
            var maybe = await asyncMaybe;
            return maybe.OrElse(fallbackFunc);
        }

        /// <summary>
        /// Asynchronously converts the maybe to a Result, or executes the asynchronous fallback function if it has no value.
        /// </summary>
        public static async UniTask<Result<T, E>> OrElse<T, E>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<UniTask<Result<T, E>>> asyncFallbackFunc)
        {
            var maybe = await asyncMaybe;
            return maybe._hasValue ? new Result<T, E>(maybe._value, true, default) : await asyncFallbackFunc();
        }

        /// <summary>
        /// Converts the maybe to a Result, or executes the asynchronous fallback function if it has no value.
        /// </summary>
        public static UniTask<Result<T, E>> OrElse<T, E>(
            this Maybe<T> maybe,
            Func<UniTask<Result<T, E>>> asyncFallbackFunc)
        {
            return maybe._hasValue ? UniTask.FromResult(new Result<T, E>(maybe._value, true, default)) : asyncFallbackFunc();
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.OrElse.template#OrElse
        // --- Awaitable-based Async Methods (OrElse) ---

        /// <summary>
        /// Asynchronously returns the maybe if it has a value, otherwise executes the synchronous fallback function.
        /// </summary>
        public static async Awaitable<Maybe<T>> OrElse<T>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<Maybe<T>> fallbackFunc)
        {
            var maybe = await asyncMaybe;
            return maybe.OrElse(fallbackFunc);
        }

        /// <summary>
        /// Asynchronously returns the maybe if it has a value, otherwise executes the asynchronous fallback function.
        /// </summary>
        public static async Awaitable<Maybe<T>> OrElse<T>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<Awaitable<Maybe<T>>> asyncFallbackFunc)
        {
            var maybe = await asyncMaybe;
            return maybe._hasValue ? maybe : await asyncFallbackFunc();
        }

        /// <summary>
        /// Returns the maybe if it has a value, otherwise executes the asynchronous fallback function.
        /// </summary>
        public static async Awaitable<Maybe<T>> OrElse<T>(
            this Maybe<T> maybe,
            Func<Awaitable<Maybe<T>>> asyncFallbackFunc)
        {
            if (maybe._hasValue) return maybe;
            return await asyncFallbackFunc();
        }

        /// <summary>
        /// Asynchronously converts the maybe to a Result, or executes the synchronous fallback function if it has no value.
        /// </summary>
        public static async Awaitable<Result<T, E>> OrElse<T, E>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<Result<T, E>> fallbackFunc)
        {
            var maybe = await asyncMaybe;
            return maybe.OrElse(fallbackFunc);
        }

        /// <summary>
        /// Asynchronously converts the maybe to a Result, or executes the asynchronous fallback function if it has no value.
        /// </summary>
        public static async Awaitable<Result<T, E>> OrElse<T, E>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<Awaitable<Result<T, E>>> asyncFallbackFunc)
        {
            var maybe = await asyncMaybe;
            return maybe._hasValue ? new Result<T, E>(maybe._value, true, default) : await asyncFallbackFunc();
        }

        /// <summary>
        /// Converts the maybe to a Result, or executes the asynchronous fallback function if it has no value.
        /// </summary>
        public static async Awaitable<Result<T, E>> OrElse<T, E>(
            this Maybe<T> maybe,
            Func<Awaitable<Result<T, E>>> asyncFallbackFunc)
        {
            if (maybe._hasValue) return new Result<T, E>(maybe._value, true, default);
            return await asyncFallbackFunc();
        }
#endif
    }
}
