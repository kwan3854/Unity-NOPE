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
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> Ensure<T, E>(
            this Result<T, E> result,
            Func<T, bool> predicate,
            E error)
        {
            if (result._isSuccess && !predicate(result._value))
            {
                return new Result<T, E>(default, false, error);
            }
            return result;
        }

#if NOPE_UNITASK
        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async UniTask<Result<T, E>> Ensure<T, E>(
            this Result<T, E> result,
            Func<T, UniTask<bool>> asyncPredicate,
            E error)
        {
            if (result._isSuccess)
            {
                bool valid = await asyncPredicate(result._value);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async UniTask<Result<T, E>> Ensure<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, bool> predicate,
            E error)
        {
            var result = await asyncResult;
            if (result._isSuccess && !predicate(result._value))
            {
                return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async UniTask<Result<T, E>> Ensure<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, UniTask<bool>> predicateAsync,
            E error)
        {
            var result = await asyncResult;
            if (result._isSuccess)
            {
                bool valid = await predicateAsync(result._value);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }
#endif

#if NOPE_AWAITABLE
        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async Awaitable<Result<T, E>> Ensure<T, E>(
            this Result<T, E> result,
            Func<T, Awaitable<bool>> asyncPredicate,
            E error)
        {
            if (result._isSuccess)
            {
                bool valid = await asyncPredicate(result._value);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async Awaitable<Result<T, E>> Ensure<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, bool> predicate,
            E error)
        {
            var result = await asyncResult;
            if (result._isSuccess && !predicate(result._value))
            {
                return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async Awaitable<Result<T, E>> Ensure<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, Awaitable<bool>> predicateAwaitable,
            E error)
        {
            var result = await asyncResult;
            if (result._isSuccess)
            {
                bool valid = await predicateAwaitable(result._value);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }
#endif
    }
}
