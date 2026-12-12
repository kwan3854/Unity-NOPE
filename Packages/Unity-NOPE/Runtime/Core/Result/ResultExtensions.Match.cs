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
            if (result.IsSuccess)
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
            if (result.IsSuccess)
            {
                // A local copy, not the field itself, goes to the callback, as in the overload above (#98).
                T value = result._value;
                return onSuccess(value, state);
            }
            E error = result._error;
            return onFailure(error, state);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Match.template
        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async UniTask<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, TResult> onSuccess,
            Func<E, UniTask<TResult>> onFailureAsync)
        {
            if (result.IsSuccess) return onSuccess(result._value);
            return await onFailureAsync(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async UniTask<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, UniTask<TResult>> onSuccessAsync,
            Func<E, TResult> onFailure)
        {
            if (result.IsSuccess) return await onSuccessAsync(result._value);
            return onFailure(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async UniTask<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, UniTask<TResult>> onSuccessAsync,
            Func<E, UniTask<TResult>> onFailureAsync)
        {
            if (result.IsSuccess) return await onSuccessAsync(result._value);
            return await onFailureAsync(result._error);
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
            TResult outcome = default;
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

            if (!completed) return MatchCore(asyncResult, onSuccess, onFailure);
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
            return result.IsSuccess
                ? onSuccess(result._value)
                : await onFailureAsync(result._error);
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
            return result.IsSuccess
                ? await onSuccessAsync(result._value)
                : onFailure(result._error);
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
            return result.IsSuccess
                ? await onSuccessAsync(result._value)
                : await onFailureAsync(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value with two asynchronous functions, one for success and one for failure.
        /// Both get <paramref name="state"/> as their second argument: static lambdas can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        public static async UniTask<TResult> Match<T, E, TResult, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, UniTask<TResult>> onSuccessAsync,
            Func<E, TState, UniTask<TResult>> onFailureAsync)
        {
            if (result.IsSuccess)
                return await onSuccessAsync(result._value, state);
            return await onFailureAsync(result._error, state);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions: one for handling success, and one for
        /// handling failure. Both get <paramref name="state"/> as their second argument, so static lambdas can use it
        /// without capturing it (#212).
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<TResult> Match<T, E, TResult, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, TResult> onSuccess,
            Func<E, TState, TResult> onFailure)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            TResult outcome = default;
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

            if (!completed) return MatchCore(asyncResult, state, onSuccess, onFailure);
            return new UniTask<TResult>(outcome);
        }

        private static async UniTask<TResult> MatchCore<T, E, TResult, TState>(
            UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, TResult> onSuccess,
            Func<E, TState, TResult> onFailure)
#else
        public static async UniTask<TResult> Match<T, E, TResult, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, TResult> onSuccess,
            Func<E, TState, TResult> onFailure)
#endif
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? onSuccess(result._value, state)
                : onFailure(result._error, state);
        }

        /// <summary>
        /// Transforms a Result into a single value with two asynchronous functions, one for success and one for failure.
        /// Both get <paramref name="state"/> as their second argument: static lambdas can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<TResult> Match<T, E, TResult, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask<TResult>> onSuccessAsync,
            Func<E, TState, UniTask<TResult>> onFailureAsync)
        {
            // #82's fast path, forwarded (#105): see Map(UniTask<Result>, state, asyncSelector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> received = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    received = asyncResult.GetAwaiter().GetResult();
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<TResult>(ex);
            }

            if (!completed) return MatchCore(asyncResult, state, onSuccessAsync, onFailureAsync);
            return received.Match(state, onSuccessAsync, onFailureAsync);
        }

        private static async UniTask<TResult> MatchCore<T, E, TResult, TState>(
            UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask<TResult>> onSuccessAsync,
            Func<E, TState, UniTask<TResult>> onFailureAsync)
#else
        public static async UniTask<TResult> Match<T, E, TResult, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask<TResult>> onSuccessAsync,
            Func<E, TState, UniTask<TResult>> onFailureAsync)
#endif
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                return await onSuccessAsync(result._value, state);
            return await onFailureAsync(result._error, state);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Match.template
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
        public static async Awaitable<TResult> Match<T, E, TResult, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, Awaitable<TResult>> onSuccessAwaitable,
            Func<E, TState, Awaitable<TResult>> onFailureAwaitable)
        {
            if (result.IsSuccess)
                return await onSuccessAwaitable(result._value, state);
            return await onFailureAwaitable(result._error, state);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions: one for handling success, and one for
        /// handling failure. Both get <paramref name="state"/> as their second argument, so static lambdas can use it
        /// without capturing it (#212).
        /// </summary>
        public static async Awaitable<TResult> Match<T, E, TResult, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, TResult> onSuccess,
            Func<E, TState, TResult> onFailure)
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? onSuccess(result._value, state)
                : onFailure(result._error, state);
        }

        /// <summary>
        /// Transforms a Result into a single value with two asynchronous functions, one for success and one for failure.
        /// Both get <paramref name="state"/> as their second argument: static lambdas can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        public static async Awaitable<TResult> Match<T, E, TResult, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, Awaitable<TResult>> onSuccessAwaitable,
            Func<E, TState, Awaitable<TResult>> onFailureAwaitable)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                return await onSuccessAwaitable(result._value, state);
            return await onFailureAwaitable(result._error, state);
        }
#endif

    }
}
