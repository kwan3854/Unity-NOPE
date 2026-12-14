#nullable enable

using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Ensure.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Ensure.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> Ensure<T, E>(
            this Result<T, E> result,
            Func<T, bool> predicate,
            E error)
        {
#if ENABLE_MONO || ENABLE_IL2CPP
            if (result.IsSuccess)
#else
            // CoreCLR: the state through an accessor that takes the result by value (#197, see Result.IsSuccessOf).
            if (Result<T, E>.IsSuccessOf(result))
#endif
            {
                // A local copy, not the field itself, goes to the callback: .NET 9 on x64 compiles the field argument into slower code for a large struct value (#98, scenario S3).
                T value = result._value;
                if (!predicate(value))
                {
                    return new Result<T, E>(default, false, error);
                }
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second argument,
        /// so a static lambda can use it without capturing it (#81).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> Ensure<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, bool> predicate,
            E error)
        {
#if ENABLE_MONO || ENABLE_IL2CPP
            if (result.IsSuccess)
#else
            // CoreCLR: the state through IsSuccessOf, as in the overload above (#197).
            if (Result<T, E>.IsSuccessOf(result))
#endif
            {
                // A local copy, not the field itself, goes to the callback, as in the overload above (#98).
                T value = result._value;
                if (!predicate(value, state))
                {
                    return new Result<T, E>(default, false, error);
                }
            }
            return result;
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Ensure.template#Ensure
        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static UniTask<Result<T, E>> Ensure<T, E>(
            this Result<T, E> result,
            Func<T, UniTask<bool>> asyncPredicate,
            E error)
        {
            return ResultExtensions.Ensure<T, E>(new UniTask<Result<T, E>>(result), asyncPredicate, error);
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> Ensure<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, bool> predicate,
            E error)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Ensure(predicate, error);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return EnsureCore<T, E>(asyncResult, predicate, error);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> EnsureCore<T, E>(
            UniTask<Result<T, E>> asyncResult,
            Func<T, bool> predicate,
            E error)
#else
        public static async UniTask<Result<T, E>> Ensure<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, bool> predicate,
            E error)
#endif
        {
            var result = await asyncResult;
            if (result.IsSuccess && !predicate(result._value))
            {
                return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async UniTask<Result<T, E>> Ensure<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, UniTask<bool>> predicateAsync,
            E error)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
            {
                bool valid = await predicateAsync(result._value);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the asynchronous predicate, transforms it into a failure with the given
        /// error. Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second
        /// argument: a static lambda can use it, a CancellationToken for example, without capturing it (#105).
        /// </summary>
        public static UniTask<Result<T, E>> Ensure<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, UniTask<bool>> asyncPredicate,
            E error)
        {
            return ResultExtensions.Ensure<T, E, TState>(new UniTask<Result<T, E>>(result), state, asyncPredicate, error);
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second argument, so a
        /// static lambda can use it without capturing it (#212).
        /// </summary>
        public static UniTask<Result<T, E>> Ensure<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, bool> predicate,
            E error)
        {
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Ensure(state, predicate, error);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (completed) return new UniTask<Result<T, E>>(outcome);
#endif
            return AsyncCoreUniTask.Then<Result<T, E>, TState, Func<T, TState, bool>, E, Result<T, E>, EnsureStateStepUniTask<T, E, TState>>(
                asyncResult, state, predicate, error);
        }

        private struct EnsureStateStepUniTask<T, E, TState> : AsyncCoreUniTask.IThen<Result<T, E>, TState, Func<T, TState, bool>, E, Result<T, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<T, E> Invoke(Result<T, E> result, TState state, Func<T, TState, bool> predicate, E error)
            {
                return result.Ensure(state, predicate, error);
            }
        }

        /// <summary>
        /// If this Result is successful but fails the asynchronous predicate, transforms it into a failure with the given
        /// error. Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second
        /// argument: a static lambda can use it, a CancellationToken for example, without capturing it (#105).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<T, E>> Ensure<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask<bool>> predicateAsync,
            E error)
        {
            return AsyncCoreUniTask.ThenAwait<Result<T, E>, TState, Func<T, TState, UniTask<bool>>, E, bool, Result<T, E>, EnsureStateAsyncStepUniTask<T, E, TState>>(
                asyncResult, state, predicateAsync, error);
        }

        private struct EnsureStateAsyncStepUniTask<T, E, TState> : AsyncCoreUniTask.IThenAwait<Result<T, E>, TState, Func<T, TState, UniTask<bool>>, E, bool, Result<T, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Result<T, E> result)
            {
                return result.IsSuccess;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public UniTask<bool> Start(Result<T, E> result, TState state, Func<T, TState, UniTask<bool>> asyncPredicate, E error)
            {
                return asyncPredicate(result._value, state);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<T, E> Skip(Result<T, E> result)
            {
                return result;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<T, E> Finish(Result<T, E> result, E error, bool value)
            {
                return value ? result : new Result<T, E>(default, false, error);
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Ensure.template#Ensure
        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async Awaitable<Result<T, E>> Ensure<T, E>(
            this Result<T, E> result,
            Func<T, Awaitable<bool>> asyncPredicate,
            E error)
        {
            if (result.IsSuccess)
            {
                bool valid = await asyncPredicate(result._value);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async Awaitable<Result<T, E>> Ensure<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, bool> predicate,
            E error)
        {
            var result = await asyncResult;
            if (result.IsSuccess && !predicate(result._value))
            {
                return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async Awaitable<Result<T, E>> Ensure<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, Awaitable<bool>> predicateAwaitable,
            E error)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
            {
                bool valid = await predicateAwaitable(result._value);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the asynchronous predicate, transforms it into a failure with the given
        /// error. Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second
        /// argument: a static lambda can use it, a CancellationToken for example, without capturing it (#105).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<T, E>> Ensure<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, Awaitable<bool>> asyncPredicate,
            E error)
        {
            return AsyncCoreAwaitable.ThenAwait<Result<T, E>, TState, Func<T, TState, Awaitable<bool>>, E, bool, Result<T, E>, EnsureStateAsyncStepAwaitable<T, E, TState>>(
                default!, false, result, state, asyncPredicate, error);
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second argument, so a
        /// static lambda can use it without capturing it (#212).
        /// </summary>
        public static Awaitable<Result<T, E>> Ensure<T, E, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, bool> predicate,
            E error)
        {
            return AsyncCoreAwaitable.Then<Result<T, E>, TState, Func<T, TState, bool>, E, Result<T, E>, EnsureStateStepAwaitable<T, E, TState>>(
                asyncResult, state, predicate, error);
        }

        private struct EnsureStateStepAwaitable<T, E, TState> : AsyncCoreAwaitable.IThen<Result<T, E>, TState, Func<T, TState, bool>, E, Result<T, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<T, E> Invoke(Result<T, E> result, TState state, Func<T, TState, bool> predicate, E error)
            {
                return result.Ensure(state, predicate, error);
            }
        }

        /// <summary>
        /// If this Result is successful but fails the asynchronous predicate, transforms it into a failure with the given
        /// error. Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second
        /// argument: a static lambda can use it, a CancellationToken for example, without capturing it (#105).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<T, E>> Ensure<T, E, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, Awaitable<bool>> predicateAwaitable,
            E error)
        {
            return AsyncCoreAwaitable.ThenAwait<Result<T, E>, TState, Func<T, TState, Awaitable<bool>>, E, bool, Result<T, E>, EnsureStateAsyncStepAwaitable<T, E, TState>>(
                asyncResult, state, predicateAwaitable, error);
        }

        private struct EnsureStateAsyncStepAwaitable<T, E, TState> : AsyncCoreAwaitable.IThenAwait<Result<T, E>, TState, Func<T, TState, Awaitable<bool>>, E, bool, Result<T, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Result<T, E> result)
            {
                return result.IsSuccess;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Awaitable<bool> Start(Result<T, E> result, TState state, Func<T, TState, Awaitable<bool>> asyncPredicate, E error)
            {
                return asyncPredicate(result._value, state);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<T, E> Skip(Result<T, E> result)
            {
                return result;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<T, E> Finish(Result<T, E> result, E error, bool value)
            {
                return value ? result : new Result<T, E>(default, false, error);
            }
        }
#endif
    }
}
