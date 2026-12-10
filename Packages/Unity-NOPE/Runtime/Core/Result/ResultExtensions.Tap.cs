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
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> Tap<T, E>(
            this Result<T, E> result,
            Action<T> action)
        {
            if (result._isSuccess)
                action(result._value);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> Tap<T, E>(
            this Result<T, E> result,
            Action action)
        {
            if (result._isSuccess)
                action();
            return result;
        }

#if NOPE_UNITASK
        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async UniTask<Result<T, E>> Tap<T, E>(
            this Result<T, E> result,
            Func<T, UniTask> asyncAction)
        {
            if (result._isSuccess)
                await asyncAction(result._value);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async UniTask<Result<T, E>> Tap<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action<T> action)
        {
            var result = await asyncResult;
            if (result._isSuccess)
                action(result._value);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async UniTask<Result<T, E>> Tap<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, UniTask> asyncAction)
        {
            var result = await asyncResult;
            if (result._isSuccess)
                await asyncAction(result._value);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async UniTask<Result<T, E>> Tap<T, E>(
            this Result<T, E> result,
            Func<UniTask> asyncAction)
        {
            if (result._isSuccess)
                await asyncAction();
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async UniTask<Result<T, E>> Tap<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action action)
        {
            var result = await asyncResult;
            if (result._isSuccess)
                action();
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async UniTask<Result<T, E>> Tap<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<UniTask> asyncAction)
        {
            var result = await asyncResult;
            if (result._isSuccess)
                await asyncAction();
            return result;
        }
#endif

#if NOPE_AWAITABLE
        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async Awaitable<Result<T, E>> Tap<T, E>(
            this Result<T, E> result,
            Func<T, Awaitable> asyncAction)
        {
            if (result._isSuccess)
                await asyncAction(result._value);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async Awaitable<Result<T, E>> Tap<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Action<T> action)
        {
            var result = await asyncResult;
            if (result._isSuccess)
                action(result._value);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async Awaitable<Result<T, E>> Tap<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, Awaitable> asyncAction)
        {
            var result = await asyncResult;
            if (result._isSuccess)
                await asyncAction(result._value);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async Awaitable<Result<T, E>> Tap<T, E>(
            this Result<T, E> result,
            Func<Awaitable> asyncAction)
        {
            if (result._isSuccess)
                await asyncAction();
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async Awaitable<Result<T, E>> Tap<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Action action)
        {
            var result = await asyncResult;
            if (result._isSuccess)
                action();
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async Awaitable<Result<T, E>> Tap<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<Awaitable> asyncAction)
        {
            var result = await asyncResult;
            if (result._isSuccess)
                await asyncAction();
            return result;
        }
#endif
    }
}
