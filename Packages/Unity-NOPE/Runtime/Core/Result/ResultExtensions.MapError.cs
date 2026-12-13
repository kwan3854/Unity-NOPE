#nullable enable

using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.MapError.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.MapError.template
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
            if (!result.IsSuccess)
            {
                var newErr = errorSelector(result._error);
                return new Result<T, E2>(default, false, newErr);
            }
            // Success
            return new Result<T, E2>(result._value, true, default);
        }

        /// <summary>
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// The selector gets <paramref name="state"/> as its second argument, so a static lambda can use it without
        /// capturing it (#81).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E2> MapError<T, E1, E2, TState>(
            this Result<T, E1> result,
            TState state,
            Func<E1, TState, E2> errorSelector)
        {
            if (!result.IsSuccess)
            {
                var newErr = errorSelector(result._error, state);
                return new Result<T, E2>(default, false, newErr);
            }
            // Success
            return new Result<T, E2>(result._value, true, default);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.MapError.template#MapError
        /// <summary>
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// </summary>
        public static async UniTask<Result<T, E2>> MapError<T, E1, E2>(
            this Result<T, E1> result,
            Func<E1, UniTask<E2>> errorSelectorAsync)
        {
            if (!result.IsSuccess)
            {
                var newErr = await errorSelectorAsync(result._error);
                return new Result<T, E2>(default, false, newErr);
            }
            return new Result<T, E2>(result._value, true, default);
        }

        /// <summary>
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E2>> MapError<T, E1, E2>(
            this UniTask<Result<T, E1>> asyncResult,
            Func<E1, E2> errorSelector)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E2> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().MapError(errorSelector);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E2>>(ex);
            }

            if (!completed) return MapErrorCore<T, E1, E2>(asyncResult, errorSelector);
            return new UniTask<Result<T, E2>>(outcome);
        }

        private static async UniTask<Result<T, E2>> MapErrorCore<T, E1, E2>(
            UniTask<Result<T, E1>> asyncResult,
            Func<E1, E2> errorSelector)
#else
        public static async UniTask<Result<T, E2>> MapError<T, E1, E2>(
            this UniTask<Result<T, E1>> asyncResult,
            Func<E1, E2> errorSelector)
#endif
        {
            var r = await asyncResult;
            if (!r.IsSuccess)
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
            if (!r.IsSuccess)
            {
                var newErr = await errorSelectorAsync(r._error);
                return new Result<T, E2>(default, false, newErr);
            }
            return new Result<T, E2>(r._value, true, default);
        }

        /// <summary>
        /// Reserved for #105, the asynchronous state overloads: obsolete as an error, so a call never compiles, and the
        /// body only throws. Without it an errorSelector that returns a task would bind the synchronous
        /// MapError(state, errorSelector) and carry the task as its new error; with it that call is CS0619, and #105
        /// can replace this method without changing the binding of any call that compiles.
        /// </summary>
        [Obsolete(ThrowHelper.ReservedForIssue105, true)]
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static UniTask<Result<T, E2>> MapError<T, E1, E2, TState>(
            this Result<T, E1> result,
            TState state,
            Func<E1, TState, UniTask<E2>> errorSelectorAsync)
        {
            throw new NotSupportedException(ThrowHelper.ReservedForIssue105);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.MapError.template#MapError
        /// <summary>
        /// If failure => transform the error E1->E2. If success => keep Value same, return Result&lt;T,E2&gt;.Success.
        /// </summary>
        public static async Awaitable<Result<T, E2>> MapError<T, E1, E2>(
            this Result<T, E1> result,
            Func<E1, Awaitable<E2>> errorSelectorAwaitable)
        {
            if (!result.IsSuccess)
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
            if (!r.IsSuccess)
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
            if (!r.IsSuccess)
            {
                var newErr = await errorSelectorAwaitable(r._error);
                return new Result<T, E2>(default, false, newErr);
            }
            return new Result<T, E2>(r._value, true, default);
        }

        /// <summary>
        /// Reserved for #105, the asynchronous state overloads: obsolete as an error, so a call never compiles, and the
        /// body only throws. Without it an errorSelector that returns a task would bind the synchronous
        /// MapError(state, errorSelector) and carry the task as its new error; with it that call is CS0619, and #105
        /// can replace this method without changing the binding of any call that compiles.
        /// </summary>
        [Obsolete(ThrowHelper.ReservedForIssue105, true)]
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static Awaitable<Result<T, E2>> MapError<T, E1, E2, TState>(
            this Result<T, E1> result,
            TState state,
            Func<E1, TState, Awaitable<E2>> errorSelectorAwaitable)
        {
            throw new NotSupportedException(ThrowHelper.ReservedForIssue105);
        }
#endif
    }
}
