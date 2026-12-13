#nullable enable

using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Where.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Where.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    /// <summary>
    /// Provides all possible overloads for 'Where' method 
    /// in sync/async combinations (Maybe&lt;T&gt;, UniTask&lt;Maybe&lt;T&gt;&gt;, Awaitable&lt;Maybe&lt;T&gt;&gt;).
    /// </summary>
    public static partial class MaybeWhereExtensions
    {
        /// <summary>
        /// Returns this Maybe if the predicate is true; otherwise returns None.
        /// (If the Maybe is already None, it just remains None.)
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<T> Where<T>(
            this Maybe<T> maybe,
            Func<T, bool> predicate)
        {
            if (!maybe._hasValue)
                return maybe;
            return predicate(maybe._value) ? maybe : default(Maybe<T>);
        }

        /// <summary>
        /// Returns this Maybe if the predicate is true; otherwise returns None.
        /// (If the Maybe is already None, it just remains None.) The predicate gets <paramref name="state"/> as its
        /// second argument, so a static lambda can use it without capturing it (#81).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<T> Where<T, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<T, TState, bool> predicate)
        {
            if (!maybe._hasValue)
                return maybe;
            return predicate(maybe._value, state) ? maybe : default(Maybe<T>);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Where.template#Where
        /// <summary>
        /// Returns this Maybe if the predicate is true; otherwise returns None.
        /// (If the Maybe is already None, it just remains None.)
        /// </summary>
        public static async UniTask<Maybe<T>> Where<T>(
            this Maybe<T> maybe,
            Func<T, UniTask<bool>> predicateAsync)
        {
            if (!maybe._hasValue)
                return maybe;

            bool valid = await predicateAsync(maybe._value);
            return valid ? maybe : default(Maybe<T>);
        }

        /// <summary>
        /// Returns this Maybe if the predicate is true; otherwise returns None.
        /// (If the Maybe is already None, it just remains None.)
        /// </summary>
        public static async UniTask<Maybe<T>> Where<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, bool> predicate)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return maybe;

            return predicate(maybe._value) ? maybe : default(Maybe<T>);
        }

        /// <summary>
        /// Returns this Maybe if the predicate is true; otherwise returns None.
        /// (If the Maybe is already None, it just remains None.)
        /// </summary>
        public static async UniTask<Maybe<T>> Where<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, UniTask<bool>> predicateAsync)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return maybe;

            bool valid = await predicateAsync(maybe._value);
            return valid ? maybe : default(Maybe<T>);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Where.template#Where
        /// <summary>
        /// Returns this Maybe if the predicate is true; otherwise returns None.
        /// (If the Maybe is already None, it just remains None.)
        /// </summary>
        public static async Awaitable<Maybe<T>> Where<T>(
            this Maybe<T> maybe,
            Func<T, Awaitable<bool>> predicateAwaitable)
        {
            if (!maybe._hasValue)
                return maybe;

            bool valid = await predicateAwaitable(maybe._value);
            return valid ? maybe : default(Maybe<T>);
        }

        /// <summary>
        /// Returns this Maybe if the predicate is true; otherwise returns None.
        /// (If the Maybe is already None, it just remains None.)
        /// </summary>
        public static async Awaitable<Maybe<T>> Where<T>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, bool> predicate)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return maybe;

            return predicate(maybe._value) ? maybe : default(Maybe<T>);
        }

        /// <summary>
        /// Returns this Maybe if the predicate is true; otherwise returns None.
        /// (If the Maybe is already None, it just remains None.)
        /// </summary>
        public static async Awaitable<Maybe<T>> Where<T>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Awaitable<bool>> predicateAwaitable)
        {
            var maybe = await asyncMaybe;
            if (!maybe._hasValue)
                return maybe;

            bool valid = await predicateAwaitable(maybe._value);
            return valid ? maybe : default(Maybe<T>);
        }
#endif

    }
}
