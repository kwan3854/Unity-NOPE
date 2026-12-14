#nullable enable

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
        /// A static lambda can use the state without capturing it (#81). The name is EnsureWith's sibling: a factory
        /// form of an operator that takes an error value ends in With. Rule 7 (positioning.md §7.3) is why ToResult has
        /// no factory overload without a state, ToResult(Func&lt;E&gt;): an error type that is itself a delegate would
        /// compete with it.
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

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.ToResult.template#ToResult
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

        /// <summary>
        /// Reserved for #105, the asynchronous state overloads: obsolete as an error, so a call never compiles, and the
        /// body only throws. Without it an errorFactory that returns a task would bind the synchronous
        /// ToResultWith(state, errorFactory) and carry the task as its error; with it that call is CS0619, and #105 can
        /// replace this method without changing the binding of any call that compiles.
        /// </summary>
        [Obsolete(ThrowHelper.ReservedForIssue105, true)]
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static UniTask<Result<T, E>> ToResultWith<T, E, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<TState, UniTask<E>> asyncErrorFactory)
        {
            throw new NotSupportedException(ThrowHelper.ReservedForIssue105);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.ToResult.template#ToResult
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

        /// <summary>
        /// Reserved for #105, the asynchronous state overloads: obsolete as an error, so a call never compiles, and the
        /// body only throws. Without it an errorFactory that returns a task would bind the synchronous
        /// ToResultWith(state, errorFactory) and carry the task as its error; with it that call is CS0619, and #105 can
        /// replace this method without changing the binding of any call that compiles.
        /// </summary>
        [Obsolete(ThrowHelper.ReservedForIssue105, true)]
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static Awaitable<Result<T, E>> ToResultWith<T, E, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<TState, Awaitable<E>> asyncErrorFactory)
        {
            throw new NotSupportedException(ThrowHelper.ReservedForIssue105);
        }
#endif
    }
}
