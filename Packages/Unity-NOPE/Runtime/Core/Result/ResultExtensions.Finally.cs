using System;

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
        /// Executes a final function regardless of success or failure,
        /// returning whatever finalFunc produces.
        /// </summary>
        public static TOut Finally<T, E, TOut>(
            this Result<T, E> result,
            Func<Result<T, E>, TOut> finalFunc)
        {
            return finalFunc(result);
        }

#if NOPE_UNITASK
        /// <summary>
        /// Executes a final function regardless of success or failure,
        /// returning whatever finalFunc produces.
        /// </summary>
        public static async UniTask<TOut> Finally<T, E, TOut>(
            this Result<T, E> result,
            Func<Result<T, E>, UniTask<TOut>> finalFunc)
        {
            return await finalFunc(result);
        }
        /// <summary>
        /// Executes a final function regardless of success or failure,
        /// returning whatever finalFunc produces.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<TOut> Finally<T, E, TOut>(
            this UniTask<Result<T, E>> asyncResult,
            Func<Result<T, E>, TOut> finalFunc)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                    return new UniTask<TOut>(asyncResult.GetAwaiter().GetResult().Finally(finalFunc));
            }
            catch (Exception ex)
            {
                return UniTask.FromException<TOut>(ex);
            }

            return FinallyCore(asyncResult, finalFunc);
        }

        private static async UniTask<TOut> FinallyCore<T, E, TOut>(
            UniTask<Result<T, E>> asyncResult,
            Func<Result<T, E>, TOut> finalFunc)
#else
        public static async UniTask<TOut> Finally<T, E, TOut>(
            this UniTask<Result<T, E>> asyncResult,
            Func<Result<T, E>, TOut> finalFunc)
#endif
        {
            var result = await asyncResult;
            return finalFunc(result);
        }

        /// <summary>
        /// Executes a final function regardless of success or failure,
        /// returning whatever finalFunc produces.
        /// </summary>
        public static async UniTask<TOut> Finally<T, E, TOut>(
            this UniTask<Result<T, E>> asyncResult,
            Func<Result<T, E>, UniTask<TOut>> finalFunc)
        {
            var result = await asyncResult;
            return await finalFunc(result);
        }
#endif

#if NOPE_AWAITABLE
        /// <summary>
        /// Executes a final function regardless of success or failure,
        /// returning whatever finalFunc produces.
        /// </summary>
        public static async Awaitable<TOut> Finally<T, E, TOut>(
            this Result<T, E> result,
            Func<Result<T, E>, Awaitable<TOut>> finalFunc)
        {
            return await finalFunc(result);
        }

        /// <summary>
        /// Executes a final function regardless of success or failure,
        /// returning whatever finalFunc produces.
        /// </summary>
        public static async Awaitable<TOut> Finally<T, E, TOut>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<Result<T, E>, TOut> finalFunc)
        {
            var result = await asyncResult;
            return finalFunc(result);
        }

        /// <summary>
        /// Executes a final function regardless of success or failure,
        /// returning whatever finalFunc produces.
        /// </summary>
        public static async Awaitable<TOut> Finally<T, E, TOut>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<Result<T, E>, Awaitable<TOut>> finalFunc)
        {
            var result = await asyncResult;
            return await finalFunc(result);
        }
#endif

    }
}
