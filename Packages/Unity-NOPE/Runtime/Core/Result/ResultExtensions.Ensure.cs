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
            if (result.IsSuccess)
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
            if (result.IsSuccess)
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

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Ensure.template
        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result.
        /// </summary>
        public static async UniTask<Result<T, E>> Ensure<T, E>(
            this Result<T, E> result,
            Func<T, UniTask<bool>> asyncPredicate,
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

            if (!completed) return EnsureCore(asyncResult, predicate, error);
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
        public static async UniTask<Result<T, E>> Ensure<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, UniTask<bool>> asyncPredicate,
            E error)
        {
            if (result.IsSuccess)
            {
                bool valid = await asyncPredicate(result._value, state);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second argument, so a
        /// static lambda can use it without capturing it (#212).
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> Ensure<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, bool> predicate,
            E error)
        {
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

            if (!completed) return EnsureCore(asyncResult, state, predicate, error);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> EnsureCore<T, E, TState>(
            UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, bool> predicate,
            E error)
#else
        public static async UniTask<Result<T, E>> Ensure<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, bool> predicate,
            E error)
#endif
        {
            var result = await asyncResult;
            if (result.IsSuccess && !predicate(result._value, state))
            {
                return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the asynchronous predicate, transforms it into a failure with the given
        /// error. Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second
        /// argument: a static lambda can use it, a CancellationToken for example, without capturing it (#105).
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> Ensure<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask<bool>> predicateAsync,
            E error)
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

            if (!completed) return EnsureCore(asyncResult, state, predicateAsync, error);
            return received.Ensure(state, predicateAsync, error);
        }

        private static async UniTask<Result<T, E>> EnsureCore<T, E, TState>(
            UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask<bool>> predicateAsync,
            E error)
#else
        public static async UniTask<Result<T, E>> Ensure<T, E, TState>(
            this UniTask<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, UniTask<bool>> predicateAsync,
            E error)
#endif
        {
            var result = await asyncResult;
            if (result.IsSuccess)
            {
                bool valid = await predicateAsync(result._value, state);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Ensure.template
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
        public static async Awaitable<Result<T, E>> Ensure<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, Awaitable<bool>> asyncPredicate,
            E error)
        {
            if (result.IsSuccess)
            {
                bool valid = await asyncPredicate(result._value, state);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the given error.
        /// Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second argument, so a
        /// static lambda can use it without capturing it (#212).
        /// </summary>
        public static async Awaitable<Result<T, E>> Ensure<T, E, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, bool> predicate,
            E error)
        {
            var result = await asyncResult;
            if (result.IsSuccess && !predicate(result._value, state))
            {
                return new Result<T, E>(default, false, error);
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the asynchronous predicate, transforms it into a failure with the given
        /// error. Otherwise, returns the original Result. The predicate gets <paramref name="state"/> as its second
        /// argument: a static lambda can use it, a CancellationToken for example, without capturing it (#105).
        /// </summary>
        public static async Awaitable<Result<T, E>> Ensure<T, E, TState>(
            this Awaitable<Result<T, E>> asyncResult,
            TState state,
            Func<T, TState, Awaitable<bool>> predicateAwaitable,
            E error)
        {
            var result = await asyncResult;
            if (result.IsSuccess)
            {
                bool valid = await predicateAwaitable(result._value, state);
                if (!valid)
                    return new Result<T, E>(default, false, error);
            }
            return result;
        }
#endif
    }
}
