#nullable enable

using System;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.SelectMany.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.SelectMany.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    /// <summary>
    /// Provides all possible overloads for 'SelectMany' method 
    /// in sync/async binder + sync/async resultSelector combinations.
    /// </summary>
    public static partial class MaybeSelectManyExtensions
    {
        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static Maybe<TResult> SelectMany<T, TIntermediate, TResult>(
            this Maybe<T> maybe,
            Func<T, Maybe<TIntermediate>> binder,
            Func<T, TIntermediate, TResult> resultSelector)
        {
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = binder(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(resultSelector(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.SelectMany.template#SyncSource
        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async UniTask<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this Maybe<T> maybe,
            Func<T, UniTask<Maybe<TIntermediate>>> binderAsync,
            Func<T, TIntermediate, TResult> resultSelector)
        {
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = await binderAsync(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(resultSelector(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async UniTask<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this Maybe<T> maybe,
            Func<T, Maybe<TIntermediate>> binder,
            Func<T, TIntermediate, UniTask<TResult>> resultSelectorAsync)
        {
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = binder(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(await resultSelectorAsync(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async UniTask<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this Maybe<T> maybe,
            Func<T, UniTask<Maybe<TIntermediate>>> binderAsync,
            Func<T, TIntermediate, UniTask<TResult>> resultSelectorAsync)
        {
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = await binderAsync(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(await resultSelectorAsync(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.SelectMany.template#SyncSource
        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async Awaitable<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this Maybe<T> maybe,
            Func<T, Awaitable<Maybe<TIntermediate>>> binderAwaitable,
            Func<T, TIntermediate, TResult> resultSelector)
        {
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = await binderAwaitable(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(resultSelector(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async Awaitable<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this Maybe<T> maybe,
            Func<T, Maybe<TIntermediate>> binder,
            Func<T, TIntermediate, Awaitable<TResult>> resultSelectorAwaitable)
        {
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = binder(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(await resultSelectorAwaitable(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async Awaitable<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this Maybe<T> maybe,
            Func<T, Awaitable<Maybe<TIntermediate>>> binderAwaitable,
            Func<T, TIntermediate, Awaitable<TResult>> resultSelectorAwaitable)
        {
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = await binderAwaitable(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(await resultSelectorAwaitable(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }
#endif

        // ========================
        // 2) this UniTask<Maybe<T>>
        // ========================
#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.SelectMany.template#AsyncSource
        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async UniTask<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, Maybe<TIntermediate>> binder,
            Func<T, TIntermediate, TResult> resultSelector)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = binder(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(resultSelector(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async UniTask<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, UniTask<Maybe<TIntermediate>>> binderAsync,
            Func<T, TIntermediate, TResult> resultSelector)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = await binderAsync(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(resultSelector(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async UniTask<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, Maybe<TIntermediate>> binder,
            Func<T, TIntermediate, UniTask<TResult>> resultSelectorAsync)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = binder(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(await resultSelectorAsync(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async UniTask<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, UniTask<Maybe<TIntermediate>>> binderAsync,
            Func<T, TIntermediate, UniTask<TResult>> resultSelectorAsync)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = await binderAsync(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(await resultSelectorAsync(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.SelectMany.template#AsyncSource
        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async Awaitable<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Maybe<TIntermediate>> binder,
            Func<T, TIntermediate, TResult> resultSelector)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = binder(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(resultSelector(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async Awaitable<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Awaitable<Maybe<TIntermediate>>> binderAwaitable,
            Func<T, TIntermediate, TResult> resultSelector)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = await binderAwaitable(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(resultSelector(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async Awaitable<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Maybe<TIntermediate>> binder,
            Func<T, TIntermediate, Awaitable<TResult>> resultSelectorAwaitable)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = binder(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(await resultSelectorAwaitable(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }

        /// <summary>
        /// Projects each element of a sequence to an intermediate sequence and flattens the resulting sequences into one sequence.
        /// </summary>
        public static async Awaitable<Maybe<TResult>> SelectMany<T, TIntermediate, TResult>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Awaitable<Maybe<TIntermediate>>> binderAwaitable,
            Func<T, TIntermediate, Awaitable<TResult>> resultSelectorAwaitable)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TResult>);

            var intermediate = await binderAwaitable(maybe._value);
            return intermediate._hasValue
                ? Maybe<TResult>.From(await resultSelectorAwaitable(maybe._value, intermediate._value))
                : default(Maybe<TResult>);
        }
#endif

    }
}
