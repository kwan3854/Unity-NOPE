using System;
using NOPE.Runtime.Core.Result;
#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.ToResult.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.ToResult.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeExtensions
    {
        /// <summary>
        /// Converts this Maybe to a Result, returning Success if it has a value,
        /// or Failure with the provided error if it does not.
        /// </summary>
        public static Result<T, E> ToResult<T, E>(
            this Maybe<T> maybe,
            E error)
        {
            return maybe._hasValue
                ? new Result<T, E>(maybe._value, true, default)
                : new Result<T, E>(default, false, error);
        }

        /// <summary>
        /// Converts this Maybe to a Result, returning Success if it has a value, or Failure with the error that
        /// errorFactory builds from <paramref name="state"/> if it does not; with a value, errorFactory does not run.
        /// A static lambda can use the state without capturing it (#81). The factory form has its own name, as
        /// EnsureWith has, so that an error type that is itself a delegate never competes with the factory for one
        /// overload of ToResult (positioning.md §7.3, rule 7).
        /// </summary>
        public static Result<T, E> ToResultWith<T, E, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<TState, E> errorFactory)
        {
            return maybe._hasValue
                ? new Result<T, E>(maybe._value, true, default)
                : new Result<T, E>(default, false, errorFactory(state));
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.ToResult.template
        /// <summary>
        /// Converts an asynchronous Maybe (UniTask&lt;Maybe&lt;T&gt;&gt;) to a Result.
        /// It awaits the Maybe and then converts it to a Result.
        /// </summary>
        public static async UniTask<Result<T, E>> ToResult<T, E>(
            this UniTask<Maybe<T>> asyncMaybe,
            E error)
        {
            var maybe = await asyncMaybe;
            return maybe.ToResult(error);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.ToResult.template
        /// <summary>
        /// Converts an asynchronous Maybe (Awaitable&lt;Maybe&lt;T&gt;&gt;) to a Result.
        /// It awaits the Maybe and then converts it to a Result.
        /// </summary>
        public static async Awaitable<Result<T, E>> ToResult<T, E>(
            this Awaitable<Maybe<T>> asyncMaybe,
            E error)
        {
            var maybe = await asyncMaybe;
            return maybe.ToResult(error);
        }
#endif
    }
}
