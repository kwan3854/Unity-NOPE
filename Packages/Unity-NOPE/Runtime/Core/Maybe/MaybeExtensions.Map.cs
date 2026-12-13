#nullable enable

using System;
using System.Runtime.CompilerServices;
#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Map.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Map.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeExtensions
    {
        /// <summary>
        /// Projects the inner value to a new form if present; otherwise returns None.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<TNew> Map<TOriginal, TNew>(
            this Maybe<TOriginal> maybe,
            Func<TOriginal, TNew> selector)
        {
            return maybe._hasValue
                ? Maybe<TNew>.From(selector(maybe._value))
                : default(Maybe<TNew>);
        }

        /// <summary>
        /// Projects the inner value to a new form if present; otherwise returns None. The selector gets
        /// <paramref name="state"/> as its second argument, so a static lambda can use it without capturing it (#81).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<TNew> Map<TOriginal, TNew, TState>(
            this Maybe<TOriginal> maybe,
            TState state,
            Func<TOriginal, TState, TNew> selector)
        {
            return maybe._hasValue
                ? Maybe<TNew>.From(selector(maybe._value, state))
                : default(Maybe<TNew>);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Map.template#Map
        // ------------------- UniTask-based Async Methods (MAP) -------------------

        /// <summary>
        /// Projects the inner value to a new form if present; otherwise returns None.
        /// </summary>
        public static async UniTask<Maybe<TNew>> Map<T, TNew>(
            this Maybe<T> maybe,
            Func<T, UniTask<TNew>> asyncSelector)
        {
            if (!maybe._hasValue)
                return default(Maybe<TNew>);

            var newValue = await asyncSelector(maybe._value);
            return Maybe<TNew>.From(newValue);
        }

        /// <summary>
        /// Projects the inner value to a new form if present; otherwise returns None.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Maybe<TNew>> Map<T, TNew>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, TNew> selector)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Maybe<TNew> outcome = default;
            try
            {
                if (asyncMaybe.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncMaybe.GetAwaiter().GetResult().Map(selector);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Maybe<TNew>>(ex);
            }

            if (!completed) return MapCore<T, TNew>(asyncMaybe, selector);
            return new UniTask<Maybe<TNew>>(outcome);
        }

        private static async UniTask<Maybe<TNew>> MapCore<T, TNew>(
            UniTask<Maybe<T>> asyncMaybe,
            Func<T, TNew> selector)
#else
        public static async UniTask<Maybe<TNew>> Map<T, TNew>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, TNew> selector)
#endif
        {
            var maybe = await asyncMaybe;
            return maybe._hasValue
                ? Maybe<TNew>.From(selector(maybe._value))
                : default(Maybe<TNew>);
        }

        /// <summary>
        /// Projects the inner value to a new form if present; otherwise returns None.
        /// </summary>
        public static async UniTask<Maybe<TNew>> Map<T, TNew>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, UniTask<TNew>> asyncSelector)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TNew>);

            var newValue = await asyncSelector(maybe._value);
            return Maybe<TNew>.From(newValue);
        }

        /// <summary>
        /// Reserved for #105, the asynchronous state overloads: obsolete as an error, so a call never compiles, and the
        /// body only throws. Without it a selector that returns a task would bind the synchronous Map(state, selector)
        /// and carry the task as its new value; with it that call is CS0619, and #105 can replace this method without
        /// changing the binding of any call that compiles.
        /// </summary>
        [Obsolete(ThrowHelper.ReservedForIssue105, true)]
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static UniTask<Maybe<TNew>> Map<TOriginal, TNew, TState>(
            this Maybe<TOriginal> maybe,
            TState state,
            Func<TOriginal, TState, UniTask<TNew>> asyncSelector)
        {
            throw new NotSupportedException(ThrowHelper.ReservedForIssue105);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Map.template#Map
        // ------------------- Awaitable-based Async Methods (MAP) -------------------

        /// <summary>
        /// Projects the inner value to a new form if present; otherwise returns None.
        /// </summary>
        public static async Awaitable<Maybe<TNew>> Map<T, TNew>(
            this Maybe<T> maybe,
            Func<T, Awaitable<TNew>> asyncSelector)
        {
            if (!maybe._hasValue)
                return default(Maybe<TNew>);

            var newValue = await asyncSelector(maybe._value);
            return Maybe<TNew>.From(newValue);
        }

        /// <summary>
        /// Projects the inner value to a new form if present; otherwise returns None.
        /// </summary>
        public static async Awaitable<Maybe<TNew>> Map<T, TNew>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, TNew> selector)
        {
            var maybe = await asyncMaybe;
            return maybe._hasValue
                ? Maybe<TNew>.From(selector(maybe._value))
                : default(Maybe<TNew>);
        }

        /// <summary>
        /// Projects the inner value to a new form if present; otherwise returns None.
        /// </summary>
        public static async Awaitable<Maybe<TNew>> Map<T, TNew>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Awaitable<TNew>> asyncSelector)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return default(Maybe<TNew>);

            var newValue = await asyncSelector(maybe._value);
            return Maybe<TNew>.From(newValue);
        }

        /// <summary>
        /// Reserved for #105, the asynchronous state overloads: obsolete as an error, so a call never compiles, and the
        /// body only throws. Without it a selector that returns a task would bind the synchronous Map(state, selector)
        /// and carry the task as its new value; with it that call is CS0619, and #105 can replace this method without
        /// changing the binding of any call that compiles.
        /// </summary>
        [Obsolete(ThrowHelper.ReservedForIssue105, true)]
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static Awaitable<Maybe<TNew>> Map<TOriginal, TNew, TState>(
            this Maybe<TOriginal> maybe,
            TState state,
            Func<TOriginal, TState, Awaitable<TNew>> asyncSelector)
        {
            throw new NotSupportedException(ThrowHelper.ReservedForIssue105);
        }
#endif

    }
}
