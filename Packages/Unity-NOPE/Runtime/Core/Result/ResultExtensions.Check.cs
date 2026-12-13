#nullable enable

using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Check.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Check.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// If this Result is successful, runs the binder on its value and keeps the original Result when the
        /// binder succeeds; when the binder fails, returns its error. The binder's value is discarded.
        /// A failed Result is returned as-is, and the binder does not run.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> Check<T, K, E>(
            this Result<T, E> result,
            Func<T, Result<K, E>> binder)
        {
            if (result.IsSuccess)
            {
                // A local copy, not the field itself, goes to the callback: .NET 9 on x64 compiles the field argument into slower code for a large struct value (#98, scenario S3).
                T value = result._value;
                var checkResult = binder(value);
                if (checkResult.IsFailure)
                    return new Result<T, E>(default, false, checkResult._error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful, runs the binder on its value and keeps the original Result when the
        /// binder succeeds; when the binder fails, returns its error. The binder's value is discarded.
        /// A failed Result is returned as-is, and the binder does not run. The binder gets <paramref name="state"/> as
        /// its second argument, so a static lambda can use it without capturing it (#81).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> Check<T, K, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, Result<K, E>> binder)
        {
            if (result.IsSuccess)
            {
                // A local copy, not the field itself, goes to the callback, as in the overload above (#98).
                T value = result._value;
                var checkResult = binder(value, state);
                if (checkResult.IsFailure)
                    return new Result<T, E>(default, false, checkResult._error);
            }
            return result;
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Check.template#Check
        /// <summary>
        /// If this Result is successful, runs the binder on its value and keeps the original Result when the
        /// binder succeeds; when the binder fails, returns its error. The binder's value is discarded.
        /// A failed Result is returned as-is, and the binder does not run.
        /// </summary>
        public static async UniTask<Result<T, E>> Check<T, K, E>(
            this Result<T, E> result,
            Func<T, UniTask<Result<K, E>>> asyncBinder)
        {
            if (result.IsSuccess)
            {
                var checkResult = await asyncBinder(result._value);
                if (checkResult.IsFailure)
                    return new Result<T, E>(default, false, checkResult._error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful, runs the binder on its value and keeps the original Result when the
        /// binder succeeds; when the binder fails, returns its error. The binder's value is discarded.
        /// A failed Result is returned as-is, and the binder does not run.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> Check<T, K, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, Result<K, E>> binder)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Check(binder);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return CheckCore<T, K, E>(asyncResult, binder);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> CheckCore<T, K, E>(
            UniTask<Result<T, E>> asyncResult,
            Func<T, Result<K, E>> binder)
#else
        public static async UniTask<Result<T, E>> Check<T, K, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, Result<K, E>> binder)
#endif
        {
            var result = await asyncResult;
            if (result.IsSuccess)
            {
                var checkResult = binder(result._value);
                if (checkResult.IsFailure)
                    return new Result<T, E>(default, false, checkResult._error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful, runs the binder on its value and keeps the original Result when the
        /// binder succeeds; when the binder fails, returns its error. The binder's value is discarded.
        /// A failed Result is returned as-is, and the binder does not run.
        /// </summary>
        public static async UniTask<Result<T, E>> Check<T, K, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, UniTask<Result<K, E>>> asyncBinder)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
            {
                var checkResult = await asyncBinder(result._value);
                if (checkResult.IsFailure)
                    return new Result<T, E>(default, false, checkResult._error);
            }
            return result;
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Check.template#Check
        /// <summary>
        /// If this Result is successful, runs the binder on its value and keeps the original Result when the
        /// binder succeeds; when the binder fails, returns its error. The binder's value is discarded.
        /// A failed Result is returned as-is, and the binder does not run.
        /// </summary>
        public static async Awaitable<Result<T, E>> Check<T, K, E>(
            this Result<T, E> result,
            Func<T, Awaitable<Result<K, E>>> asyncBinder)
        {
            if (result.IsSuccess)
            {
                var checkResult = await asyncBinder(result._value);
                if (checkResult.IsFailure)
                    return new Result<T, E>(default, false, checkResult._error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful, runs the binder on its value and keeps the original Result when the
        /// binder succeeds; when the binder fails, returns its error. The binder's value is discarded.
        /// A failed Result is returned as-is, and the binder does not run.
        /// </summary>
        public static async Awaitable<Result<T, E>> Check<T, K, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, Result<K, E>> binder)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
            {
                var checkResult = binder(result._value);
                if (checkResult.IsFailure)
                    return new Result<T, E>(default, false, checkResult._error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful, runs the binder on its value and keeps the original Result when the
        /// binder succeeds; when the binder fails, returns its error. The binder's value is discarded.
        /// A failed Result is returned as-is, and the binder does not run.
        /// </summary>
        public static async Awaitable<Result<T, E>> Check<T, K, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, Awaitable<Result<K, E>>> asyncBinder)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
            {
                var checkResult = await asyncBinder(result._value);
                if (checkResult.IsFailure)
                    return new Result<T, E>(default, false, checkResult._error);
            }
            return result;
        }
#endif
    }
}
