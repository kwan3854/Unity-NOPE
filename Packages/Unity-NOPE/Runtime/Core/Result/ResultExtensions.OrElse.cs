#nullable enable

using System;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.OrElse.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.OrElse.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// Returns the result if it is `Success`; otherwise calls the `fallbackFunc` and returns its result.
        /// </summary>
        public static Result<T, E> OrElse<T, E>(
            this Result<T, E> result,
            Func<Result<T, E>> fallbackFunc)
        {
            return result.IsSuccess ? result : fallbackFunc();
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise calls the `fallbackFunc` with <paramref name="state"/> and
        /// returns its result. A static lambda can use the state without capturing it (#81).
        /// </summary>
        public static Result<T, E> OrElse<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<TState, Result<T, E>> fallbackFunc)
        {
            return result.IsSuccess ? result : fallbackFunc(state);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.OrElse.template#OrElse
        // --- UniTask-based Async Methods (OrElse) ---

        /// <summary>
        /// Returns the result if it is `Success`; otherwise calls the `fallbackFunc` and returns its result.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> OrElse<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<Result<T, E>> fallbackFunc)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().OrElse(fallbackFunc);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return OrElseCore<T, E>(asyncResult, fallbackFunc);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> OrElseCore<T, E>(
            UniTask<Result<T, E>> asyncResult,
            Func<Result<T, E>> fallbackFunc)
#else
        public static async UniTask<Result<T, E>> OrElse<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<Result<T, E>> fallbackFunc)
#endif
        {
            var result = await asyncResult;
            return result.OrElse(fallbackFunc);
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise calls the `fallbackFunc` and returns its result.
        /// </summary>
        public static UniTask<Result<T, E>> OrElse<T, E>(
            this Result<T, E> result,
            Func<UniTask<Result<T, E>>> asyncFallbackFunc)
        {
            return result.IsSuccess ? UniTask.FromResult(result) : asyncFallbackFunc();
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise calls the `fallbackFunc` and returns its result.
        /// </summary>
        public static async UniTask<Result<T, E>> OrElse<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<UniTask<Result<T, E>>> asyncFallbackFunc)
        {
            var result = await asyncResult;
            if (result.IsSuccess) return result;
            return await asyncFallbackFunc();
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise awaits what the `asyncFallbackFunc` returns. The fallback gets
        /// <paramref name="state"/> as its argument: a static lambda can use it, a CancellationToken for example,
        /// without capturing it (#238).
        /// </summary>
        public static UniTask<Result<T, E>> OrElse<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<TState, UniTask<Result<T, E>>> asyncFallbackFunc)
        {
            return result.IsSuccess ? UniTask.FromResult(result) : asyncFallbackFunc(state);
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise awaits what the `asyncFallbackFunc` returns. The fallback gets
        /// <paramref name="state"/> as its argument: a static lambda can use it, a CancellationToken for example,
        /// without capturing it (#238).
        /// </summary>
        public static UniTask<Result<T, E>> OrElse<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<TState, UniTask<Result<T, E>>> asyncFallbackFunc)
        {
            return AsyncCoreUniTask.ThenAwait<Result<T, E>, Result<T, E>, Result<T, E>, OrElseStateAsyncStepUniTask<T, E, TState>>(
                asyncResult, true, default, new OrElseStateAsyncStepUniTask<T, E, TState> { State = state, AsyncFallbackFunc = asyncFallbackFunc });
        }

        private struct OrElseStateAsyncStepUniTask<T, E, TState> : AsyncCoreUniTask.IThenAwait<Result<T, E>, Result<T, E>, Result<T, E>>
        {
            internal TState State;
            internal Func<TState, UniTask<Result<T, E>>> AsyncFallbackFunc;

            public bool Start(Result<T, E> result, out UniTask<Result<T, E>> pending, out Result<T, E> outcome)
            {
                outcome = result;
                if (result.IsSuccess)
                {
                    pending = default!;
                    return false;
                }

                pending = AsyncFallbackFunc(State);
                return true;
            }

            public Result<T, E> Finish(Result<T, E> result, Result<T, E> value)
            {
                return value;
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.OrElse.template#OrElse
        // --- Awaitable-based Async Methods (OrElse) ---

        /// <summary>
        /// Returns the result if it is `Success`; otherwise calls the `fallbackFunc` and returns its result.
        /// </summary>
        public static async Awaitable<Result<T, E>> OrElse<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<Result<T, E>> fallbackFunc)
        {
            var result = await asyncResult;
            return result.OrElse(fallbackFunc);
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise calls the `fallbackFunc` and returns its result.
        /// </summary>
        public static async Awaitable<Result<T, E>> OrElse<T, E>(
            this Result<T, E> result,
            Func<Awaitable<Result<T, E>>> asyncFallbackFunc)
        {
            if (result.IsSuccess) return result;
            return await asyncFallbackFunc();
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise calls the `fallbackFunc` and returns its result.
        /// </summary>
        public static async Awaitable<Result<T, E>> OrElse<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<Awaitable<Result<T, E>>> asyncFallbackFunc)
        {
            var result = await asyncResult;
            if (result.IsSuccess) return result;
            return await asyncFallbackFunc();
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise awaits what the `asyncFallbackFunc` returns. The fallback gets
        /// <paramref name="state"/> as its argument: a static lambda can use it, a CancellationToken for example,
        /// without capturing it (#238).
        /// </summary>
        public static Awaitable<Result<T, E>> OrElse<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<TState, Awaitable<Result<T, E>>> asyncFallbackFunc)
        {
            return AsyncCoreAwaitable.ThenAwait<Result<T, E>, Result<T, E>, Result<T, E>, OrElseStateAsyncStepAwaitable<T, E, TState>>(
                default!, false, result, new OrElseStateAsyncStepAwaitable<T, E, TState> { State = state, AsyncFallbackFunc = asyncFallbackFunc });
        }

        /// <summary>
        /// Returns the result if it is `Success`; otherwise awaits what the `asyncFallbackFunc` returns. The fallback gets
        /// <paramref name="state"/> as its argument: a static lambda can use it, a CancellationToken for example,
        /// without capturing it (#238).
        /// </summary>
        public static Awaitable<Result<T, E>> OrElse<T, E, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<TState, Awaitable<Result<T, E>>> asyncFallbackFunc)
        {
            return AsyncCoreAwaitable.ThenAwait<Result<T, E>, Result<T, E>, Result<T, E>, OrElseStateAsyncStepAwaitable<T, E, TState>>(
                asyncResult, true, default, new OrElseStateAsyncStepAwaitable<T, E, TState> { State = state, AsyncFallbackFunc = asyncFallbackFunc });
        }

        private struct OrElseStateAsyncStepAwaitable<T, E, TState> : AsyncCoreAwaitable.IThenAwait<Result<T, E>, Result<T, E>, Result<T, E>>
        {
            internal TState State;
            internal Func<TState, Awaitable<Result<T, E>>> AsyncFallbackFunc;

            public bool Start(Result<T, E> result, out Awaitable<Result<T, E>> pending, out Result<T, E> outcome)
            {
                outcome = result;
                if (result.IsSuccess)
                {
                    pending = default!;
                    return false;
                }

                pending = AsyncFallbackFunc(State);
                return true;
            }

            public Result<T, E> Finish(Result<T, E> result, Result<T, E> value)
            {
                return value;
            }
        }
#endif
    }
}
