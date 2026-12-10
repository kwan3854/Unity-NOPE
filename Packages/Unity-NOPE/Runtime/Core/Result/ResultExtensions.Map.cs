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
        /// <summary>Maps the value of a successful Result into a new form.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<TNew, E> Map<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, TNew> selector)
        {
            if (result._isSuccess)
            {
                // A local copy, not the field itself, goes to the callback: .NET 9 on x64 compiles the field argument into slower code for a large struct value (#98, scenario S3).
                TOriginal value = result._value;
                return new Result<TNew, E>(selector(value), true, default);
            }
            E error = result._error;
            return new Result<TNew, E>(default, false, error);
        }

#if NOPE_UNITASK
        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async UniTask<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, UniTask<TNew>> asyncSelector)
        {
            if (!result._isSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value);
            return new Result<TNew, E>(newVal, true, default);
        }

        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async UniTask<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector)
        {
            var result = await asyncResult;
            return result._isSuccess
                ? new Result<TNew, E>(selector(result._value), true, default)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async UniTask<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<TNew>> asyncSelector)
        {
            var result = await asyncResult;
            if (!result._isSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value);
            return new Result<TNew, E>(newVal, true, default);
        }
#endif

#if NOPE_AWAITABLE
        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Awaitable<TNew>> asyncSelector)
        {
            if (!result._isSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value);
            return new Result<TNew, E>(newVal, true, default);
        }

        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector)
        {
            var result = await asyncResult;
            return result._isSuccess
                ? new Result<TNew, E>(selector(result._value), true, default)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Awaitable<TNew>> asyncSelector)
        {
            var result = await asyncResult;
            if (!result._isSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value);
            return new Result<TNew, E>(newVal, true, default);
        }
#endif
    }
}
