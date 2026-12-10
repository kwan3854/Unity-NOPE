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
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E2> MapError<T, E1, E2>(
            this Result<T, E1> result,
            Func<E1, E2> errorSelector)
        {
            if (!result._isSuccess)
            {
                var newErr = errorSelector(result._error);
                return new Result<T, E2>(default, false, newErr);
            }
            // Success
            return new Result<T, E2>(result._value, true, default);
        }

#if NOPE_UNITASK
        /// <summary>
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// </summary>
        public static async UniTask<Result<T, E2>> MapError<T, E1, E2>(
            this Result<T, E1> result,
            Func<E1, UniTask<E2>> errorSelectorAsync)
        {
            if (!result._isSuccess)
            {
                var newErr = await errorSelectorAsync(result._error);
                return new Result<T, E2>(default, false, newErr);
            }
            return new Result<T, E2>(result._value, true, default);
        }

        /// <summary>
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// </summary>
        public static async UniTask<Result<T, E2>> MapError<T, E1, E2>(
            this UniTask<Result<T, E1>> asyncResult,
            Func<E1, E2> errorSelector)
        {
            var r = await asyncResult;
            if (!r._isSuccess)
            {
                var newErr = errorSelector(r._error);
                return new Result<T, E2>(default, false, newErr);
            }
            return new Result<T, E2>(r._value, true, default);
        }

        /// <summary>
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// </summary>
        public static async UniTask<Result<T, E2>> MapError<T, E1, E2>(
            this UniTask<Result<T, E1>> asyncResult,
            Func<E1, UniTask<E2>> errorSelectorAsync)
        {
            var r = await asyncResult;
            if (!r._isSuccess)
            {
                var newErr = await errorSelectorAsync(r._error);
                return new Result<T, E2>(default, false, newErr);
            }
            return new Result<T, E2>(r._value, true, default);
        }
#endif // NOPE_UNITASK

#if NOPE_AWAITABLE
        /// <summary>
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// </summary>
        public static async Awaitable<Result<T, E2>> MapError<T, E1, E2>(
            this Result<T, E1> result,
            Func<E1, Awaitable<E2>> errorSelectorAwaitable)
        {
            if (!result._isSuccess)
            {
                var newErr = await errorSelectorAwaitable(result._error);
                return new Result<T, E2>(default, false, newErr);
            }
            return new Result<T, E2>(result._value, true, default);
        }

        /// <summary>
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// </summary>
        public static async Awaitable<Result<T, E2>> MapError<T, E1, E2>(
            this Awaitable<Result<T, E1>> asyncResult,
            Func<E1, E2> errorSelector)
        {
            var r = await asyncResult;
            if (!r._isSuccess)
            {
                var newErr = errorSelector(r._error);
                return new Result<T, E2>(default, false, newErr);
            }
            return new Result<T, E2>(r._value, true, default);
        }

        /// <summary>
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// </summary>
        public static async Awaitable<Result<T, E2>> MapError<T, E1, E2>(
            this Awaitable<Result<T, E1>> asyncResult,
            Func<E1, Awaitable<E2>> errorSelectorAwaitable)
        {
            var r = await asyncResult;
            if (!r._isSuccess)
            {
                var newErr = await errorSelectorAwaitable(r._error);
                return new Result<T, E2>(default, false, newErr);
            }
            return new Result<T, E2>(r._value, true, default);
        }
#endif // NOPE_AWAITABLE
    }
}
