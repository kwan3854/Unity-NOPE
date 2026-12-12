using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Tap.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Tap.template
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
            if (result.IsSuccess)
                action(result._value);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// The action gets <paramref name="state"/> as its second argument, so a static lambda can use it without
        /// capturing it (#81). (side-effect only)
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> Tap<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Action<T, TState> action)
        {
            if (result.IsSuccess)
                action(result._value, state);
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
            if (result.IsSuccess)
                action();
            return result;
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Tap.template
        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async UniTask<Result<T, E>> Tap<T, E>(
            this Result<T, E> result,
            Func<T, UniTask> asyncAction)
        {
            if (result.IsSuccess)
                await asyncAction(result._value);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> Tap<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action<T> action)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Tap(action);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return TapCore(asyncResult, action);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> TapCore<T, E>(
            UniTask<Result<T, E>> asyncResult,
            Action<T> action)
#else
        public static async UniTask<Result<T, E>> Tap<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action<T> action)
#endif
        {
            var result = await asyncResult;
            if (result.IsSuccess)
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
            if (result.IsSuccess)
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
            if (result.IsSuccess)
                await asyncAction();
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> Tap<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action action)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Tap(action);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return TapCore(asyncResult, action);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> TapCore<T, E>(
            UniTask<Result<T, E>> asyncResult,
            Action action)
#else
        public static async UniTask<Result<T, E>> Tap<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action action)
#endif
        {
            var result = await asyncResult;
            if (result.IsSuccess)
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
            if (result.IsSuccess)
                await asyncAction();
            return result;
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Result is successful, then returns the original Result as-is. The
        /// action gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        public static async UniTask<Result<T, E>> Tap<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, UniTask> asyncAction)
        {
            if (result.IsSuccess)
                await asyncAction(result._value, state);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is. The action gets
        /// <paramref name="state"/> as its second argument, so a static lambda can use it without capturing it (#212).
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> Tap<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Action<T, TState> action)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Tap(state, action);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return TapCore(asyncResult, state, action);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> TapCore<T, E, TState>(
            UniTask<Result<T, E>> asyncResult,
            TState state,
            Action<T, TState> action)
#else
        public static async UniTask<Result<T, E>> Tap<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Action<T, TState> action)
#endif
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                action(result._value, state);
            return result;
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Result is successful, then returns the original Result as-is. The
        /// action gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> Tap<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask> asyncAction)
        {
            // #82's fast path, forwarded (#105): see Map(UniTask<Result>, state, asyncSelector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> received = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    received = asyncResult.GetAwaiter().GetResult();
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return TapCore(asyncResult, state, asyncAction);
            return received.Tap(state, asyncAction);
        }

        private static async UniTask<Result<T, E>> TapCore<T, E, TState>(
            UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask> asyncAction)
#else
        public static async UniTask<Result<T, E>> Tap<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask> asyncAction)
#endif
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                await asyncAction(result._value, state);
            return result;
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Tap.template
        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static async Awaitable<Result<T, E>> Tap<T, E>(
            this Result<T, E> result,
            Func<T, Awaitable> asyncAction)
        {
            if (result.IsSuccess)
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
            if (result.IsSuccess)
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
            if (result.IsSuccess)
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
            if (result.IsSuccess)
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
            if (result.IsSuccess)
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
            if (result.IsSuccess)
                await asyncAction();
            return result;
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Result is successful, then returns the original Result as-is. The
        /// action gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        public static async Awaitable<Result<T, E>> Tap<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, Awaitable> asyncAction)
        {
            if (result.IsSuccess)
                await asyncAction(result._value, state);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is. The action gets
        /// <paramref name="state"/> as its second argument, so a static lambda can use it without capturing it (#212).
        /// </summary>
        public static async Awaitable<Result<T, E>> Tap<T, E, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Action<T, TState> action)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                action(result._value, state);
            return result;
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Result is successful, then returns the original Result as-is. The
        /// action gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        public static async Awaitable<Result<T, E>> Tap<T, E, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, Awaitable> asyncAction)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
                await asyncAction(result._value, state);
            return result;
        }
#endif
    }
}
