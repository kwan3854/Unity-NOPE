using System;
using System.Runtime.CompilerServices;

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
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TResult Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, TResult> onSuccess,
            Func<E, TResult> onFailure)
        {
            if (result._isSuccess)
            {
                // A local copy, not the field itself, goes to the callback: .NET 9 on x64 compiles the field argument into slower code for a large struct value (#98, scenario S3).
                T value = result._value;
                return onSuccess(value);
            }
            E error = result._error;
            return onFailure(error);
        }

#if NOPE_UNITASK
        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async UniTask<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, TResult> onSuccess,
            Func<E, UniTask<TResult>> onFailureAsync)
        {
            if (result._isSuccess) return onSuccess(result._value);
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
            if (result._isSuccess) return await onSuccessAsync(result._value);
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
            if (result._isSuccess) return await onSuccessAsync(result._value);
            return await onFailureAsync(result._error);
        }

        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async UniTask<TResult> Match<T, E, TResult>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, TResult> onSuccess,
            Func<E, TResult> onFailure)
        {
            var result = await asyncResult;
            return result._isSuccess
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
            return result._isSuccess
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
            return result._isSuccess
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
            return result._isSuccess
                ? await onSuccessAsync(result._value)
                : await onFailureAsync(result._error);
        }
#endif

#if NOPE_AWAITABLE
        /// <summary>
        /// Transforms a Result into a single value by providing two functions:
        /// one for handling success, and one for handling failure.
        /// </summary>
        public static async Awaitable<TResult> Match<T, E, TResult>(
            this Result<T, E> result,
            Func<T, TResult> onSuccess,
            Func<E, Awaitable<TResult>> onFailureAwaitable)
        {
            if (result._isSuccess)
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
            if (result._isSuccess)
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
            if (result._isSuccess)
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
            return result._isSuccess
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
            if (result._isSuccess)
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
            if (result._isSuccess)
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
            if (result._isSuccess)
                return await onSuccessAwaitable(result._value);
            return await onFailureAwaitable(result._error);
        }
#endif

    }
}
