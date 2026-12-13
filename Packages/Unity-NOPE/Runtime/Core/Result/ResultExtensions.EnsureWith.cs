#nullable enable

using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.EnsureWith.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.EnsureWith.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the error that
        /// errorFactory builds from the value. Otherwise, returns the original Result, and errorFactory does not run.
        /// Ensure with a factory has its own name so that an error type that is itself a delegate never competes
        /// with the factory for one overload (positioning.md §7.3, rule 7).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> EnsureWith<T, E>(
            this Result<T, E> result,
            Func<T, bool> predicate,
            Func<T, E> errorFactory)
        {
            if (result.IsSuccess)
            {
                // A local copy, not the field itself, goes to the callback: .NET 9 on x64 compiles the field argument into slower code for a large struct value (#98, scenario S3).
                T value = result._value;
                if (!predicate(value))
                {
                    return new Result<T, E>(default, false, errorFactory(value));
                }
            }
            return result;
        }

        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the error that
        /// errorFactory builds from the value. Otherwise, returns the original Result, and errorFactory does not run.
        /// The predicate and errorFactory get <paramref name="state"/> as their second argument, so static lambdas can
        /// use it without capturing it (#81).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> EnsureWith<T, E, TState>(
            this Result<T, E> result,
            TState state,
            Func<T, TState, bool> predicate,
            Func<T, TState, E> errorFactory)
        {
            if (result.IsSuccess)
            {
                // A local copy, not the field itself, goes to the callback, as in the overload above (#98).
                T value = result._value;
                if (!predicate(value, state))
                {
                    return new Result<T, E>(default, false, errorFactory(value, state));
                }
            }
            return result;
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.EnsureWith.template#EnsureWith
        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the error that
        /// errorFactory builds from the value. Otherwise, returns the original Result, and errorFactory does not run.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> EnsureWith<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, bool> predicate,
            Func<T, E> errorFactory)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().EnsureWith(predicate, errorFactory);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return EnsureWithCore<T, E>(asyncResult, predicate, errorFactory);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> EnsureWithCore<T, E>(
            UniTask<Result<T, E>> asyncResult,
            Func<T, bool> predicate,
            Func<T, E> errorFactory)
#else
        public static async UniTask<Result<T, E>> EnsureWith<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, bool> predicate,
            Func<T, E> errorFactory)
#endif
        {
            var result = await asyncResult;
            if (result.IsSuccess && !predicate(result._value))
            {
                return new Result<T, E>(default, false, errorFactory(result._value));
            }
            return result;
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.EnsureWith.template#EnsureWith
        /// <summary>
        /// If this Result is successful but fails the predicate, transforms it into a failure with the error that
        /// errorFactory builds from the value. Otherwise, returns the original Result, and errorFactory does not run.
        /// </summary>
        public static async Awaitable<Result<T, E>> EnsureWith<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, bool> predicate,
            Func<T, E> errorFactory)
        {
            var result = await asyncResult;
            if (result.IsSuccess && !predicate(result._value))
            {
                return new Result<T, E>(default, false, errorFactory(result._value));
            }
            return result;
        }
#endif
    }
}
