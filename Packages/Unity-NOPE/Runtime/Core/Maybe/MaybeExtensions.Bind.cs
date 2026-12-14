#nullable enable

using System;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Bind.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Bind.template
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

        /// <summary>
        /// Converts the inner value into another Maybe if present; otherwise returns None.
        /// The binder gets <paramref name="state"/> as its second argument, so a static lambda can use it without
        /// capturing it (#81). (similar to Bind/flatMap)
        /// </summary>
        public static Maybe<TNew> Bind<TOriginal, TNew, TState>(
            this Maybe<TOriginal> maybe,
            TState state,
            Func<TOriginal, TState, Maybe<TNew>> binder)
        {
            return maybe._hasValue
                ? binder(maybe._value, state)
                : default(Maybe<TNew>);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Bind.template#Bind
        // ------------------- UniTask-based Async Methods (BIND) -------------------

        /// <summary>
        /// Converts the inner value into another Maybe if present; otherwise returns None.
        /// (similar to Bind/flatMap)
        /// </summary>
        public static UniTask<Maybe<TNew>> Bind<T, TNew>(
            this Maybe<T> maybe,
            Func<T, UniTask<Maybe<TNew>>> asyncBinder)
        {
            return MaybeExtensions.Bind<T, TNew>(new UniTask<Maybe<T>>(maybe), asyncBinder);
        }

        /// <summary>
        /// Converts the inner value into another Maybe if present; otherwise returns None.
        /// (similar to Bind/flatMap)
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Maybe<TNew>> Bind<T, TNew>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, Maybe<TNew>> binder)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Maybe<TNew> outcome = default;
            try
            {
                if (asyncMaybe.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncMaybe.GetAwaiter().GetResult().Bind(binder);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Maybe<TNew>>(ex);
            }

            if (!completed) return BindCore<T, TNew>(asyncMaybe, binder);
            return new UniTask<Maybe<TNew>>(outcome);
        }

        private static async UniTask<Maybe<TNew>> BindCore<T, TNew>(
            UniTask<Maybe<T>> asyncMaybe,
            Func<T, Maybe<TNew>> binder)
#else
        public static async UniTask<Maybe<TNew>> Bind<T, TNew>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, Maybe<TNew>> binder)
#endif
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

        /// <summary>
        /// If the Maybe has a value, awaits the Maybe the given asynchronous function returns; otherwise returns None.
        /// The function gets <paramref name="state"/> as its second argument: a static lambda can use it, a
        /// CancellationToken for example, without capturing it (#238).
        /// </summary>
        public static UniTask<Maybe<TNew>> Bind<TOriginal, TNew, TState>(
            this Maybe<TOriginal> maybe,
            TState state,
            Func<TOriginal, TState, UniTask<Maybe<TNew>>> asyncBinder)
        {
            return MaybeExtensions.Bind<TOriginal, TNew, TState>(new UniTask<Maybe<TOriginal>>(maybe), state, asyncBinder);
        }

        /// <summary>
        /// If the Maybe has a value, awaits the Maybe the given asynchronous function returns; otherwise returns None.
        /// The function gets <paramref name="state"/> as its second argument: a static lambda can use it, a
        /// CancellationToken for example, without capturing it (#238).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Maybe<TNew>> Bind<TOriginal, TNew, TState>(
            this UniTask<Maybe<TOriginal>> asyncMaybe,
            TState state,
            Func<TOriginal, TState, UniTask<Maybe<TNew>>> asyncBinder)
        {
            return AsyncCoreUniTask.ThenAwait<Maybe<TOriginal>, TState, Func<TOriginal, TState, UniTask<Maybe<TNew>>>, byte, Maybe<TNew>, Maybe<TNew>, BindStateAsyncStepUniTask<TOriginal, TNew, TState>>(
                asyncMaybe, state, asyncBinder, AsyncCoreUniTask.NoExtra);
        }

        private struct BindStateAsyncStepUniTask<TOriginal, TNew, TState> : AsyncCoreUniTask.IThenAwait<Maybe<TOriginal>, TState, Func<TOriginal, TState, UniTask<Maybe<TNew>>>, byte, Maybe<TNew>, Maybe<TNew>>
        {
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public bool Runs(Maybe<TOriginal> maybe)
            {
                return maybe._hasValue;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public UniTask<Maybe<TNew>> Start(Maybe<TOriginal> maybe, TState state, Func<TOriginal, TState, UniTask<Maybe<TNew>>> asyncBinder, byte unused)
            {
                return asyncBinder(maybe._value, state);
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public Maybe<TNew> Skip(Maybe<TOriginal> maybe)
            {
                return default(Maybe<TNew>);
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public Maybe<TNew> Finish(Maybe<TOriginal> maybe, byte unused, Maybe<TNew> bound)
            {
                return bound;
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Bind.template#Bind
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

        /// <summary>
        /// If the Maybe has a value, awaits the Maybe the given asynchronous function returns; otherwise returns None.
        /// The function gets <paramref name="state"/> as its second argument: a static lambda can use it, a
        /// CancellationToken for example, without capturing it (#238).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Maybe<TNew>> Bind<TOriginal, TNew, TState>(
            this Maybe<TOriginal> maybe,
            TState state,
            Func<TOriginal, TState, Awaitable<Maybe<TNew>>> asyncBinder)
        {
            return AsyncCoreAwaitable.ThenAwait<Maybe<TOriginal>, TState, Func<TOriginal, TState, Awaitable<Maybe<TNew>>>, byte, Maybe<TNew>, Maybe<TNew>, BindStateAsyncStepAwaitable<TOriginal, TNew, TState>>(
                default!, false, maybe, state, asyncBinder, AsyncCoreAwaitable.NoExtra);
        }

        /// <summary>
        /// If the Maybe has a value, awaits the Maybe the given asynchronous function returns; otherwise returns None.
        /// The function gets <paramref name="state"/> as its second argument: a static lambda can use it, a
        /// CancellationToken for example, without capturing it (#238).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Maybe<TNew>> Bind<TOriginal, TNew, TState>(
            this Awaitable<Maybe<TOriginal>> asyncMaybe,
            TState state,
            Func<TOriginal, TState, Awaitable<Maybe<TNew>>> asyncBinder)
        {
            return AsyncCoreAwaitable.ThenAwait<Maybe<TOriginal>, TState, Func<TOriginal, TState, Awaitable<Maybe<TNew>>>, byte, Maybe<TNew>, Maybe<TNew>, BindStateAsyncStepAwaitable<TOriginal, TNew, TState>>(
                asyncMaybe, state, asyncBinder, AsyncCoreAwaitable.NoExtra);
        }

        private struct BindStateAsyncStepAwaitable<TOriginal, TNew, TState> : AsyncCoreAwaitable.IThenAwait<Maybe<TOriginal>, TState, Func<TOriginal, TState, Awaitable<Maybe<TNew>>>, byte, Maybe<TNew>, Maybe<TNew>>
        {
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public bool Runs(Maybe<TOriginal> maybe)
            {
                return maybe._hasValue;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public Awaitable<Maybe<TNew>> Start(Maybe<TOriginal> maybe, TState state, Func<TOriginal, TState, Awaitable<Maybe<TNew>>> asyncBinder, byte unused)
            {
                return asyncBinder(maybe._value, state);
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public Maybe<TNew> Skip(Maybe<TOriginal> maybe)
            {
                return default(Maybe<TNew>);
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public Maybe<TNew> Finish(Maybe<TOriginal> maybe, byte unused, Maybe<TNew> bound)
            {
                return bound;
            }
        }
#endif

    }
}
