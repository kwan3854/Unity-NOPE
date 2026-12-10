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
            if (result.IsSuccess)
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
            return result.IsSuccess
                ? await asyncBinder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                    return new UniTask<Result<TNew, E>>(asyncResult.GetAwaiter().GetResult().Bind(binder));
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            return BindCore(asyncResult, binder);
        }

        private static async UniTask<Result<TNew, E>> BindCore<TOriginal, TNew, E>(
            UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder)
#else
        public static async UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder)
#endif
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? binder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs. A binder's
            // task that is still pending is returned as it is: the caller awaits it, where the async method would await
            // it and pass on what it gives. One that has completed is read here, as that await would read it.
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    var result = asyncResult.GetAwaiter().GetResult();
                    if (!result.IsSuccess) return new UniTask<Result<TNew, E>>(new Result<TNew, E>(default, false, result._error));

                    var bound = asyncBinder(result._value);
                    if (bound.Status == UniTaskStatus.Pending) return bound;
                    return new UniTask<Result<TNew, E>>(bound.GetAwaiter().GetResult());
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            return BindCore(asyncResult, asyncBinder);
        }

        private static async UniTask<Result<TNew, E>> BindCore<TOriginal, TNew, E>(
            UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder)
#else
        public static async UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder)
#endif
        {
            var result = await asyncResult;
            return result.IsSuccess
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
            return result.IsSuccess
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
            return result.IsSuccess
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
            return result.IsSuccess
                ? await asyncBinder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }
#endif
    }
}
