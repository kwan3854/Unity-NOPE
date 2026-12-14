#nullable enable

using System;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Finally.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Finally.template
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

        /// <summary>
        /// Executes a final function regardless of success or failure,
        /// returning whatever finalFunc produces. The function gets <paramref name="state"/> as its second argument,
        /// so a static lambda can use it without capturing it (#81).
        /// </summary>
        public static TOut Finally<T, E, TOut, TState>(
            this Result<T, E> result,
            TState state,
            Func<Result<T, E>, TState, TOut> finalFunc)
        {
            return finalFunc(result, state);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Finally.template#Finally
        /// <summary>
        /// Executes a final function regardless of success or failure,
        /// returning whatever finalFunc produces.
        /// </summary>
        public static UniTask<TOut> Finally<T, E, TOut>(
            this Result<T, E> result,
            Func<Result<T, E>, UniTask<TOut>> finalFunc)
        {
            return ResultExtensions.Finally<T, E, TOut>(new UniTask<Result<T, E>>(result), finalFunc);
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
            var completed = false;
            TOut outcome = default!;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Finally(finalFunc);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<TOut>(ex);
            }

            if (!completed) return FinallyCore<T, E, TOut>(asyncResult, finalFunc);
            return new UniTask<TOut>(outcome);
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

        /// <summary>
        /// Reserved for #105, the asynchronous state overloads: obsolete as an error, so a call never compiles, and the
        /// body only throws. Without it a finalFunc that returns a task would bind the synchronous
        /// Finally(state, finalFunc) and return the task without awaiting it; with it that call is CS0619, and #105 can
        /// replace this method without changing the binding of any call that compiles.
        /// </summary>
        [Obsolete(ThrowHelper.ReservedForIssue105, true)]
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static UniTask<TOut> Finally<T, E, TOut, TState>(
            this Result<T, E> result,
            TState state,
            Func<Result<T, E>, TState, UniTask<TOut>> finalFunc)
        {
            throw new NotSupportedException(ThrowHelper.ReservedForIssue105);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Finally.template#Finally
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

        /// <summary>
        /// Reserved for #105, the asynchronous state overloads: obsolete as an error, so a call never compiles, and the
        /// body only throws. Without it a finalFunc that returns a task would bind the synchronous
        /// Finally(state, finalFunc) and return the task without awaiting it; with it that call is CS0619, and #105 can
        /// replace this method without changing the binding of any call that compiles.
        /// </summary>
        [Obsolete(ThrowHelper.ReservedForIssue105, true)]
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static Awaitable<TOut> Finally<T, E, TOut, TState>(
            this Result<T, E> result,
            TState state,
            Func<Result<T, E>, TState, Awaitable<TOut>> finalFunc)
        {
            throw new NotSupportedException(ThrowHelper.ReservedForIssue105);
        }
#endif

    }
}
