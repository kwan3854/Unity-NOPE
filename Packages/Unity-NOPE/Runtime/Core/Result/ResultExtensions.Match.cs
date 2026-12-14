#nullable enable

using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Match.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Match.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TResult Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, TResult> onSuccess,
            Func<E, TResult> onFailure)
        {
#if ENABLE_MONO || ENABLE_IL2CPP
            if (result.IsSuccess)
#else
            // CoreCLR: the state through an accessor that takes the result by value (#197, see Result.IsSuccessOf).
            if (Result<T, E>.IsSuccessOf(result))
#endif
            {
                // A local copy, not the field itself, goes to the callback: .NET 9 on x64 compiles the field argument into slower code for a large struct value (#98, scenario S3).
                T value = result._value;
                return onSuccess(value);
            }
            E error = result._error;
            return onFailure(error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure. Each gets <paramref name="state"/> as its second
        /// argument, so static lambdas can use it without capturing it (#81).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TResult Match<T, E, TResult, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, TResult> onSuccess,
            Func<E, TState, TResult> onFailure)
        {
#if ENABLE_MONO || ENABLE_IL2CPP
            if (result.IsSuccess)
#else
            // CoreCLR: the state through IsSuccessOf, as in the overload above (#197).
            if (Result<T, E>.IsSuccessOf(result))
#endif
            {
                // A local copy, not the field itself, goes to the callback, as in the overload above (#98).
                T value = result._value;
                return onSuccess(value, state);
            }
            E error = result._error;
            return onFailure(error, state);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Match.template#Match
        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static UniTask<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, TResult> onSuccess,
            Func<E, UniTask<TResult>> onFailureAsync)
        {
            return ResultExtensions.Match<T, E, TResult>(new UniTask<Result<T, E>>(result), onSuccess, onFailureAsync);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static UniTask<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, UniTask<TResult>> onSuccessAsync,
            Func<E, TResult> onFailure)
        {
            return ResultExtensions.Match<T, E, TResult>(new UniTask<Result<T, E>>(result), onSuccessAsync, onFailure);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static UniTask<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, UniTask<TResult>> onSuccessAsync,
            Func<E, UniTask<TResult>> onFailureAsync)
        {
            return ResultExtensions.Match<T, E, TResult>(new UniTask<Result<T, E>>(result), onSuccessAsync, onFailureAsync);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<TResult> Match<T, E, TResult>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, TResult> onSuccess,
            Func<E, TResult> onFailure)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            TResult outcome = default!;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Match(onSuccess, onFailure);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<TResult>(ex);
            }

            if (!completed) return MatchCore<T, E, TResult>(asyncResult, onSuccess, onFailure);
            return new UniTask<TResult>(outcome);
        }

        private static async UniTask<TResult> MatchCore<T, E, TResult>(
            UniTask<Result<T, E>> asyncResult,
            Func<T, TResult> onSuccess,
            Func<E, TResult> onFailure)
#else
        public static async UniTask<TResult> Match<T, E, TResult>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, TResult> onSuccess,
            Func<E, TResult> onFailure)
#endif
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? onSuccess(result._value)
                : onFailure(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async UniTask<TResult> Match<T, E, TResult>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, TResult> onSuccess,
            Func<E, UniTask<TResult>> onFailureAsync)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                return onSuccess(result._value);
            return await onFailureAsync(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async UniTask<TResult> Match<T, E, TResult>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, UniTask<TResult>> onSuccessAsync,
            Func<E, TResult> onFailure)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                return await onSuccessAsync(result._value);
            return onFailure(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async UniTask<TResult> Match<T, E, TResult>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, UniTask<TResult>> onSuccessAsync,
            Func<E, UniTask<TResult>> onFailureAsync)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                return await onSuccessAsync(result._value);
            return await onFailureAsync(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value with two asynchronous functions, one for success and one for failure.
        /// Both get <paramref name="state"/> as their second argument: static lambdas can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        public static UniTask<TResult> Match<T, E, TResult, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, UniTask<TResult>> onSuccessAsync,
            Func<E, TState, UniTask<TResult>> onFailureAsync)
        {
            return ResultExtensions.Match<T, E, TResult, TState>(new UniTask<Result<T, E>>(result), state, onSuccessAsync, onFailureAsync);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions: one for handling success, and one for
        /// handling failure. Both get <paramref name="state"/> as their second argument, so static lambdas can use it
        /// without capturing it (#212).
        /// </summary>
        public static UniTask<TResult> Match<T, E, TResult, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, TResult> onSuccess,
            Func<E, TState, TResult> onFailure)
        {
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            TResult outcome = default!;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Match(state, onSuccess, onFailure);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<TResult>(ex);
            }

            if (completed) return new UniTask<TResult>(outcome);
#endif
            return AsyncCoreUniTask.Then<Result<T, E>, TState, Func<T, TState, TResult>, Func<E, TState, TResult>, TResult, MatchStateStepUniTask<T, E, TResult, TState>>(
                asyncResult, state, onSuccess, onFailure);
        }

        private struct MatchStateStepUniTask<T, E, TResult, TState> : AsyncCoreUniTask.IThen<Result<T, E>, TState, Func<T, TState, TResult>, Func<E, TState, TResult>, TResult>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public TResult Invoke(Result<T, E> result, TState state, Func<T, TState, TResult> onSuccess, Func<E, TState, TResult> onFailure)
            {
                return result.Match(state, onSuccess, onFailure);
            }
        }

        /// <summary>
        /// Transforms a Result into a single value with two asynchronous functions, one for success and one for failure.
        /// Both get <paramref name="state"/> as their second argument: static lambdas can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UniTask<TResult> Match<T, E, TResult, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask<TResult>> onSuccessAsync,
            Func<E, TState, UniTask<TResult>> onFailureAsync)
        {
            return AsyncCoreUniTask.ThenAwait<Result<T, E>, TState, Func<T, TState, UniTask<TResult>>, Func<E, TState, UniTask<TResult>>, TResult, TResult, MatchStateAsyncStepUniTask<T, E, TResult, TState>>(
                asyncResult, state, onSuccessAsync, onFailureAsync);
        }

        private struct MatchStateAsyncStepUniTask<T, E, TResult, TState> : AsyncCoreUniTask.IThenAwait<Result<T, E>, TState, Func<T, TState, UniTask<TResult>>, Func<E, TState, UniTask<TResult>>, TResult, TResult>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Result<T, E> result)
            {
                return true;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public UniTask<TResult> Start(Result<T, E> result, TState state, Func<T, TState, UniTask<TResult>> onSuccess, Func<E, TState, UniTask<TResult>> onFailure)
            {
                return result.IsSuccess ? onSuccess(result._value, state) : onFailure(result._error, state);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public TResult Skip(Result<T, E> result)
            {
                return default!;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public TResult Finish(Result<T, E> result, Func<E, TState, UniTask<TResult>> onFailure, TResult value)
            {
                return value;
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Match.template#Match
        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async Awaitable<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, TResult> onSuccess,
            Func<E, Awaitable<TResult>> onFailureAwaitable)
        {
            if (result.IsSuccess)
                return onSuccess(result._value);
            return await onFailureAwaitable(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async Awaitable<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, Awaitable<TResult>> onSuccessAwaitable,
            Func<E, TResult> onFailure)
        {
            if (result.IsSuccess)
                return await onSuccessAwaitable(result._value);
            return onFailure(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async Awaitable<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, Awaitable<TResult>> onSuccessAwaitable,
            Func<E, Awaitable<TResult>> onFailureAwaitable)
        {
            if (result.IsSuccess)
                return await onSuccessAwaitable(result._value);
            return await onFailureAwaitable(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async Awaitable<TResult> Match<T, E, TResult>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, TResult> onSuccess,
            Func<E, TResult> onFailure)
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? onSuccess(result._value)
                : onFailure(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async Awaitable<TResult> Match<T, E, TResult>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, TResult> onSuccess,
            Func<E, Awaitable<TResult>> onFailureAwaitable)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                return onSuccess(result._value);
            return await onFailureAwaitable(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async Awaitable<TResult> Match<T, E, TResult>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, Awaitable<TResult>> onSuccessAwaitable,
            Func<E, TResult> onFailure)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                return await onSuccessAwaitable(result._value);
            return onFailure(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async Awaitable<TResult> Match<T, E, TResult>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, Awaitable<TResult>> onSuccessAwaitable,
            Func<E, Awaitable<TResult>> onFailureAwaitable)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                return await onSuccessAwaitable(result._value);
            return await onFailureAwaitable(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value with two asynchronous functions, one for success and one for failure.
        /// Both get <paramref name="state"/> as their second argument: static lambdas can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<TResult> Match<T, E, TResult, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, Awaitable<TResult>> onSuccessAwaitable,
            Func<E, TState, Awaitable<TResult>> onFailureAwaitable)
        {
            return AsyncCoreAwaitable.ThenAwait<Result<T, E>, TState, Func<T, TState, Awaitable<TResult>>, Func<E, TState, Awaitable<TResult>>, TResult, TResult, MatchStateAsyncStepAwaitable<T, E, TResult, TState>>(
                default!, false, result, state, onSuccessAwaitable, onFailureAwaitable);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions: one for handling success, and one for
        /// handling failure. Both get <paramref name="state"/> as their second argument, so static lambdas can use it
        /// without capturing it (#212).
        /// </summary>
        public static Awaitable<TResult> Match<T, E, TResult, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, TResult> onSuccess,
            Func<E, TState, TResult> onFailure)
        {
            return AsyncCoreAwaitable.Then<Result<T, E>, TState, Func<T, TState, TResult>, Func<E, TState, TResult>, TResult, MatchStateStepAwaitable<T, E, TResult, TState>>(
                asyncResult, state, onSuccess, onFailure);
        }

        private struct MatchStateStepAwaitable<T, E, TResult, TState> : AsyncCoreAwaitable.IThen<Result<T, E>, TState, Func<T, TState, TResult>, Func<E, TState, TResult>, TResult>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public TResult Invoke(Result<T, E> result, TState state, Func<T, TState, TResult> onSuccess, Func<E, TState, TResult> onFailure)
            {
                return result.Match(state, onSuccess, onFailure);
            }
        }

        /// <summary>
        /// Transforms a Result into a single value with two asynchronous functions, one for success and one for failure.
        /// Both get <paramref name="state"/> as their second argument: static lambdas can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<TResult> Match<T, E, TResult, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, Awaitable<TResult>> onSuccessAwaitable,
            Func<E, TState, Awaitable<TResult>> onFailureAwaitable)
        {
            return AsyncCoreAwaitable.ThenAwait<Result<T, E>, TState, Func<T, TState, Awaitable<TResult>>, Func<E, TState, Awaitable<TResult>>, TResult, TResult, MatchStateAsyncStepAwaitable<T, E, TResult, TState>>(
                asyncResult, state, onSuccessAwaitable, onFailureAwaitable);
        }

        private struct MatchStateAsyncStepAwaitable<T, E, TResult, TState> : AsyncCoreAwaitable.IThenAwait<Result<T, E>, TState, Func<T, TState, Awaitable<TResult>>, Func<E, TState, Awaitable<TResult>>, TResult, TResult>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Result<T, E> result)
            {
                return true;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Awaitable<TResult> Start(Result<T, E> result, TState state, Func<T, TState, Awaitable<TResult>> onSuccess, Func<E, TState, Awaitable<TResult>> onFailure)
            {
                return result.IsSuccess ? onSuccess(result._value, state) : onFailure(result._error, state);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public TResult Skip(Result<T, E> result)
            {
                return default!;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public TResult Finish(Result<T, E> result, Func<E, TState, Awaitable<TResult>> onFailure, TResult value)
            {
                return value;
            }
        }
#endif

    }
}
