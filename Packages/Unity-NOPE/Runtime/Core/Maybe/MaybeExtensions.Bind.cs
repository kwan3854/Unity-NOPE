using System;

#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeExtensions
    {
        /// <summary>
        /// Converts the inner value into another Maybe if present; otherwise returns None.
        /// (similar to Bind/flatMap)
        /// </summary>
        public static Maybe<TNew> Bind<TOriginal, TNew>(
            this Maybe<TOriginal> maybe,
            Func<TOriginal, Maybe<TNew>> binder)
        {
            return maybe._hasValue
                ? binder(maybe._value)
                : default(Maybe<TNew>);
        }

#if NOPE_UNITASK
        // ------------------- UniTask-based Async Methods (BIND) -------------------

        /// <summary>
        /// Converts the inner value into another Maybe if present; otherwise returns None.
        /// (similar to Bind/flatMap)
        /// </summary>
        public static async UniTask<Maybe<TNew>> Bind<T, TNew>(
            this Maybe<T> maybe,
            Func<T, UniTask<Maybe<TNew>>> asyncBinder)
        {
            if (!maybe._hasValue)
                return default(Maybe<TNew>);

            return await asyncBinder(maybe._value);
        }

        /// <summary>
        /// Converts the inner value into another Maybe if present; otherwise returns None.
        /// (similar to Bind/flatMap)
        /// </summary>
        public static async UniTask<Maybe<TNew>> Bind<T, TNew>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, Maybe<TNew>> binder)
        {
            var maybe = await asyncMaybe;
            return maybe._hasValue ? binder(maybe._value) : default(Maybe<TNew>);
        }

        /// <summary>
        /// Converts the inner value into another Maybe if present; otherwise returns None.
        /// (similar to Bind/flatMap)
        /// </summary>
        public static async UniTask<Maybe<TNew>> Bind<T, TNew>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, UniTask<Maybe<TNew>>> asyncBinder)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TNew>);

            return await asyncBinder(maybe._value);
        }
#endif // NOPE_UNITASK

#if NOPE_AWAITABLE
        // ------------------- Awaitable-based Async Methods (BIND) -------------------

        /// <summary>
        /// Converts the inner value into another Maybe if present; otherwise returns None.
        /// (similar to Bind/flatMap)
        /// </summary>
        public static async Awaitable<Maybe<TNew>> Bind<T, TNew>(
            this Maybe<T> maybe,
            Func<T, Awaitable<Maybe<TNew>>> asyncBinder)
        {
            if (!maybe._hasValue)
                return default(Maybe<TNew>);

            return await asyncBinder(maybe._value);
        }

        /// <summary>
        /// Converts the inner value into another Maybe if present; otherwise returns None.
        /// (similar to Bind/flatMap)
        /// </summary>
        public static async Awaitable<Maybe<TNew>> Bind<T, TNew>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Maybe<TNew>> binder)
        {
            var maybe = await asyncMaybe;
            return maybe._hasValue ? binder(maybe._value) : default(Maybe<TNew>);
        }

        /// <summary>
        /// Converts the inner value into another Maybe if present; otherwise returns None.
        /// (similar to Bind/flatMap)
        /// </summary>
        public static async Awaitable<Maybe<TNew>> Bind<T, TNew>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Awaitable<Maybe<TNew>>> asyncBinder)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TNew>);

            return await asyncBinder(maybe._value);
        }
#endif // NOPE_AWAITABLE

    }
}
