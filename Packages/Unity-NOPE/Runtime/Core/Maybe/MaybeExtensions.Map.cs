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
        public static UniTask<Maybe<TNew>> Map<T, TNew>(
            this Maybe<T> maybe,
            Func<T, UniTask<TNew>> asyncSelector)
        {
            return MaybeExtensions.Map<T, TNew>(new UniTask<Maybe<T>>(maybe), asyncSelector);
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
        /// If the Maybe has a value, awaits the given asynchronous function and wraps what it returns; otherwise returns
        /// None. The function gets <paramref name="state"/> as its second argument: a static lambda can use it, a
        /// CancellationToken for example, without capturing it (#238; the overload reserved in 1.7.0).
        /// </summary>
        public static UniTask<Maybe<TNew>> Map<TOriginal, TNew, TState>(
            this Maybe<TOriginal> maybe,
            TState state,
            Func<TOriginal, TState, UniTask<TNew>> asyncSelector)
        {
            return MaybeExtensions.Map<TOriginal, TNew, TState>(new UniTask<Maybe<TOriginal>>(maybe), state, asyncSelector);
        }

        /// <summary>
        /// If the Maybe has a value, awaits the given asynchronous function and wraps what it returns; otherwise returns
        /// None. The function gets <paramref name="state"/> as its second argument: a static lambda can use it, a
        /// CancellationToken for example, without capturing it (#238).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UniTask<Maybe<TNew>> Map<TOriginal, TNew, TState>(
            this UniTask<Maybe<TOriginal>> asyncMaybe,
            TState state,
            Func<TOriginal, TState, UniTask<TNew>> asyncSelector)
        {
            return AsyncCoreUniTask.ThenAwait<Maybe<TOriginal>, TState, Func<TOriginal, TState, UniTask<TNew>>, byte, TNew, Maybe<TNew>, MapStateAsyncStepUniTask<TOriginal, TNew, TState>>(
                asyncMaybe, state, asyncSelector, AsyncCoreUniTask.NoExtra);
        }

        private struct MapStateAsyncStepUniTask<TOriginal, TNew, TState> : AsyncCoreUniTask.IThenAwait<Maybe<TOriginal>, TState, Func<TOriginal, TState, UniTask<TNew>>, byte, TNew, Maybe<TNew>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Maybe<TOriginal> maybe)
            {
                return maybe._hasValue;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public UniTask<TNew> Start(Maybe<TOriginal> maybe, TState state, Func<TOriginal, TState, UniTask<TNew>> asyncSelector, byte unused)
            {
                return asyncSelector(maybe._value, state);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Maybe<TNew> Skip(Maybe<TOriginal> maybe)
            {
                return default(Maybe<TNew>);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Maybe<TNew> Finish(Maybe<TOriginal> maybe, byte unused, TNew newValue)
            {
                return Maybe<TNew>.From(newValue);
            }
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
        /// If the Maybe has a value, awaits the given asynchronous function and wraps what it returns; otherwise returns
        /// None. The function gets <paramref name="state"/> as its second argument: a static lambda can use it, a
        /// CancellationToken for example, without capturing it (#238; the overload reserved in 1.7.0).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Maybe<TNew>> Map<TOriginal, TNew, TState>(
            this Maybe<TOriginal> maybe,
            TState state,
            Func<TOriginal, TState, Awaitable<TNew>> asyncSelector)
        {
            return AsyncCoreAwaitable.ThenAwait<Maybe<TOriginal>, TState, Func<TOriginal, TState, Awaitable<TNew>>, byte, TNew, Maybe<TNew>, MapStateAsyncStepAwaitable<TOriginal, TNew, TState>>(
                default!, false, maybe, state, asyncSelector, AsyncCoreAwaitable.NoExtra);
        }

        /// <summary>
        /// If the Maybe has a value, awaits the given asynchronous function and wraps what it returns; otherwise returns
        /// None. The function gets <paramref name="state"/> as its second argument: a static lambda can use it, a
        /// CancellationToken for example, without capturing it (#238).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Maybe<TNew>> Map<TOriginal, TNew, TState>(
            this Awaitable<Maybe<TOriginal>> asyncMaybe,
            TState state,
            Func<TOriginal, TState, Awaitable<TNew>> asyncSelector)
        {
            return AsyncCoreAwaitable.ThenAwait<Maybe<TOriginal>, TState, Func<TOriginal, TState, Awaitable<TNew>>, byte, TNew, Maybe<TNew>, MapStateAsyncStepAwaitable<TOriginal, TNew, TState>>(
                asyncMaybe, state, asyncSelector, AsyncCoreAwaitable.NoExtra);
        }

        private struct MapStateAsyncStepAwaitable<TOriginal, TNew, TState> : AsyncCoreAwaitable.IThenAwait<Maybe<TOriginal>, TState, Func<TOriginal, TState, Awaitable<TNew>>, byte, TNew, Maybe<TNew>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Maybe<TOriginal> maybe)
            {
                return maybe._hasValue;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Awaitable<TNew> Start(Maybe<TOriginal> maybe, TState state, Func<TOriginal, TState, Awaitable<TNew>> asyncSelector, byte unused)
            {
                return asyncSelector(maybe._value, state);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Maybe<TNew> Skip(Maybe<TOriginal> maybe)
            {
                return default(Maybe<TNew>);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Maybe<TNew> Finish(Maybe<TOriginal> maybe, byte unused, TNew newValue)
            {
                return Maybe<TNew>.From(newValue);
            }
        }
#endif

    }
}
