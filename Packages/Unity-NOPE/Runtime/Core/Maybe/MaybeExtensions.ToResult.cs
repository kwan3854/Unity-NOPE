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
