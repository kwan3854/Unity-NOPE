#nullable enable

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

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Tap.template#Tap
        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is.
        /// (side-effect only)
        /// </summary>
        public static UniTask<Result<T, E>> Tap<T, E>(
            this Result<T, E> result,
            Func<T, UniTask> asyncAction)
        {
            return ResultExtensions.Tap<T, E>(new UniTask<Result<T, E>>(result), asyncAction);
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

            if (!completed) return TapCore<T, E>(asyncResult, action);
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
        public static UniTask<Result<T, E>> Tap<T, E>(
            this Result<T, E> result,
            Func<UniTask> asyncAction)
        {
            return ResultExtensions.Tap<T, E>(new UniTask<Result<T, E>>(result), asyncAction);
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

            if (!completed) return TapCore<T, E>(asyncResult, action);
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
        public static UniTask<Result<T, E>> Tap<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, UniTask> asyncAction)
        {
            return ResultExtensions.Tap<T, E, TState>(new UniTask<Result<T, E>>(result), state, asyncAction);
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is. The action gets
        /// <paramref name="state"/> as its second argument, so a static lambda can use it without capturing it (#212).
        /// </summary>
        public static UniTask<Result<T, E>> Tap<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Action<T, TState> action)
        {
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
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

            if (completed) return new UniTask<Result<T, E>>(outcome);
#endif
            return AsyncCoreUniTask.Then<Result<T, E>, Result<T, E>, TapStateStepUniTask<T, E, TState>>(
                asyncResult, new TapStateStepUniTask<T, E, TState> { State = state, Action = action });
        }

        private struct TapStateStepUniTask<T, E, TState> : AsyncCoreUniTask.IThen<Result<T, E>, Result<T, E>>
        {
            internal TState State;
            internal Action<T, TState> Action;

            public Result<T, E> Invoke(Result<T, E> result)
            {
                return result.Tap(State, Action);
            }
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Result is successful, then returns the original Result as-is. The
        /// action gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        public static UniTask<Result<T, E>> Tap<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask> asyncAction)
        {
            return AsyncCoreUniTask.ThenTap<Result<T, E>, TapStateAsyncStepUniTask<T, E, TState>>(
                asyncResult, true, default, new TapStateAsyncStepUniTask<T, E, TState> { State = state, AsyncAction = asyncAction });
        }

        private struct TapStateAsyncStepUniTask<T, E, TState> : AsyncCoreUniTask.IThenTap<Result<T, E>>
        {
            internal TState State;
            internal Func<T, TState, UniTask> AsyncAction;

            public bool Start(Result<T, E> result, out UniTask pending)
            {
                if (!result.IsSuccess)
                {
                    pending = default!;
                    return false;
                }

                pending = AsyncAction(result._value, State);
                return true;
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Tap.template#Tap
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
        public static Awaitable<Result<T, E>> Tap<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, Awaitable> asyncAction)
        {
            return AsyncCoreAwaitable.ThenTap<Result<T, E>, TapStateAsyncStepAwaitable<T, E, TState>>(
                default!, false, result, new TapStateAsyncStepAwaitable<T, E, TState> { State = state, AsyncAction = asyncAction });
        }

        /// <summary>
        /// Executes the given action if the Result is successful, then returns the original Result as-is. The action gets
        /// <paramref name="state"/> as its second argument, so a static lambda can use it without capturing it (#212).
        /// </summary>
        public static Awaitable<Result<T, E>> Tap<T, E, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Action<T, TState> action)
        {
            return AsyncCoreAwaitable.Then<Result<T, E>, Result<T, E>, TapStateStepAwaitable<T, E, TState>>(
                asyncResult, new TapStateStepAwaitable<T, E, TState> { State = state, Action = action });
        }

        private struct TapStateStepAwaitable<T, E, TState> : AsyncCoreAwaitable.IThen<Result<T, E>, Result<T, E>>
        {
            internal TState State;
            internal Action<T, TState> Action;

            public Result<T, E> Invoke(Result<T, E> result)
            {
                return result.Tap(State, Action);
            }
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Result is successful, then returns the original Result as-is. The
        /// action gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for
        /// example, without capturing it (#105).
        /// </summary>
        public static Awaitable<Result<T, E>> Tap<T, E, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, Awaitable> asyncAction)
        {
            return AsyncCoreAwaitable.ThenTap<Result<T, E>, TapStateAsyncStepAwaitable<T, E, TState>>(
                asyncResult, true, default, new TapStateAsyncStepAwaitable<T, E, TState> { State = state, AsyncAction = asyncAction });
        }

        private struct TapStateAsyncStepAwaitable<T, E, TState> : AsyncCoreAwaitable.IThenTap<Result<T, E>>
        {
            internal TState State;
            internal Func<T, TState, Awaitable> AsyncAction;

            public bool Start(Result<T, E> result, out Awaitable pending)
            {
                if (!result.IsSuccess)
                {
                    pending = default!;
                    return false;
                }

                pending = AsyncAction(result._value, State);
                return true;
            }
        }
#endif
    }
}
