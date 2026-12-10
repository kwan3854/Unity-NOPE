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
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<TNew, E> Bind<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Result<TNew, E>> binder)
        {
            if (result._isSuccess)
            {
                // A local copy, not the field itself, goes to the callback: .NET 9 on x64 compiles the field argument into slower code for a large struct value (#98, scenario S3).
                TOriginal value = result._value;
                return binder(value);
            }
            E error = result._error;
            return new Result<TNew, E>(default, false, error);
        }

#if NOPE_UNITASK
        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        public static async UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder)
        {
            return result._isSuccess
                ? await asyncBinder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        public static async UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder)
        {
            var result = await asyncResult;
            return result._isSuccess
                ? binder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        public static async UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder)
        {
            var result = await asyncResult;
            return result._isSuccess
                ? await asyncBinder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }
#endif

#if NOPE_AWAITABLE
        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        public static async Awaitable<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Awaitable<Result<TNew, E>>> asyncBinder)
        {
            return result._isSuccess
                ? await asyncBinder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        public static async Awaitable<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder)
        {
            var result = await asyncResult;
            return result._isSuccess
                ? binder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        public static async Awaitable<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Awaitable<Result<TNew, E>>> asyncBinder)
        {
            var result = await asyncResult;
            return result._isSuccess
                ? await asyncBinder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }
#endif
    }
}
