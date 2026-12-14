#nullable enable

using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapError.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapError.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// (side-effect only; the error counterpart of Tap)
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> TapError<T, E>(
            this Result<T, E> result,
            Action<E> action)
        {
            if (result.IsFailure)
                action(result._error);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// The action gets <paramref name="state"/> as its second argument, so a static lambda can use it without
        /// capturing it (#81). (side-effect only; the error counterpart of Tap)
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> TapError<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Action<E, TState> action)
        {
            if (result.IsFailure)
                action(result._error, state);
            return result;
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapError.template#TapError
        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// (side-effect only; the error counterpart of Tap)
        /// </summary>
        public static UniTask<Result<T, E>> TapError<T, E>(
            this Result<T, E> result,
            Func<E, UniTask> asyncAction)
        {
            return ResultExtensions.TapError<T, E>(new UniTask<Result<T, E>>(result), asyncAction);
        }

        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// (side-effect only; the error counterpart of Tap)
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> TapError<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action<E> action)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().TapError(action);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return TapErrorCore<T, E>(asyncResult, action);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> TapErrorCore<T, E>(
            UniTask<Result<T, E>> asyncResult,
            Action<E> action)
#else
        public static async UniTask<Result<T, E>> TapError<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action<E> action)
#endif
        {
            var result = await asyncResult;
            if (result.IsFailure)
                action(result._error);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// (side-effect only; the error counterpart of Tap)
        /// </summary>
        public static async UniTask<Result<T, E>> TapError<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<E, UniTask> asyncAction)
        {
            var result = await asyncResult;
            if (result.IsFailure)
                await asyncAction(result._error);
            return result;
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Result failed, then returns the original Result as-is. The action
        /// gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for
        /// example, without capturing it (#238; the overload reserved in 1.7.0).
        /// </summary>
        public static UniTask<Result<T, E>> TapError<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<E, TState, UniTask> asyncAction)
        {
            return ResultExtensions.TapError<T, E, TState>(new UniTask<Result<T, E>>(result), state, asyncAction);
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Result failed, then returns the original Result as-is. The action
        /// gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for
        /// example, without capturing it (#238).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<T, E>> TapError<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<E, TState, UniTask> asyncAction)
        {
            return AsyncCoreUniTask.ThenTap<Result<T, E>, TState, Func<E, TState, UniTask>, TapErrorStateAsyncStepUniTask<T, E, TState>>(
                asyncResult, state, asyncAction);
        }

        private struct TapErrorStateAsyncStepUniTask<T, E, TState> : AsyncCoreUniTask.IThenTap<Result<T, E>, TState, Func<E, TState, UniTask>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Result<T, E> result)
            {
                return result.IsFailure;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public UniTask Start(Result<T, E> result, TState state, Func<E, TState, UniTask> asyncAction)
            {
                return asyncAction(result._error, state);
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapError.template#TapError
        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// (side-effect only; the error counterpart of Tap)
        /// </summary>
        public static async Awaitable<Result<T, E>> TapError<T, E>(
            this Result<T, E> result,
            Func<E, Awaitable> asyncAction)
        {
            if (result.IsFailure)
                await asyncAction(result._error);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// (side-effect only; the error counterpart of Tap)
        /// </summary>
        public static async Awaitable<Result<T, E>> TapError<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Action<E> action)
        {
            var result = await asyncResult;
            if (result.IsFailure)
                action(result._error);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// (side-effect only; the error counterpart of Tap)
        /// </summary>
        public static async Awaitable<Result<T, E>> TapError<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<E, Awaitable> asyncAction)
        {
            var result = await asyncResult;
            if (result.IsFailure)
                await asyncAction(result._error);
            return result;
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Result failed, then returns the original Result as-is. The action
        /// gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for
        /// example, without capturing it (#238; the overload reserved in 1.7.0).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<T, E>> TapError<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<E, TState, Awaitable> asyncAction)
        {
            return AsyncCoreAwaitable.ThenTap<Result<T, E>, TState, Func<E, TState, Awaitable>, TapErrorStateAsyncStepAwaitable<T, E, TState>>(
                default!, false, result, state, asyncAction);
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Result failed, then returns the original Result as-is. The action
        /// gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for
        /// example, without capturing it (#238).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<T, E>> TapError<T, E, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<E, TState, Awaitable> asyncAction)
        {
            return AsyncCoreAwaitable.ThenTap<Result<T, E>, TState, Func<E, TState, Awaitable>, TapErrorStateAsyncStepAwaitable<T, E, TState>>(
                asyncResult, state, asyncAction);
        }

        private struct TapErrorStateAsyncStepAwaitable<T, E, TState> : AsyncCoreAwaitable.IThenTap<Result<T, E>, TState, Func<E, TState, Awaitable>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Result<T, E> result)
            {
                return result.IsFailure;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Awaitable Start(Result<T, E> result, TState state, Func<E, TState, Awaitable> asyncAction)
            {
                return asyncAction(result._error, state);
            }
        }
#endif
    }
}
