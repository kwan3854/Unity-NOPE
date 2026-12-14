#nullable enable

using System;
#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Tap.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Tap.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeExtensions
    {
        /// <summary>
        /// Executes the given action if there is a value; otherwise does nothing.
        /// Returns the original maybe unmodified.
        /// </summary>
        public static Maybe<T> Tap<T>(
            this Maybe<T> maybe,
            Action<T> action)
        {
            if (maybe._hasValue)
            {
                action(maybe._value);
            }
            return maybe;
        }

        /// <summary>
        /// Executes the given action if there is a value; otherwise does nothing.
        /// Returns the original maybe unmodified. The action gets <paramref name="state"/> as its second argument,
        /// so a static lambda can use it without capturing it (#81).
        /// </summary>
        public static Maybe<T> Tap<T, TState>(
            this Maybe<T> maybe,
            TState state,
            Action<T, TState> action)
        {
            if (maybe._hasValue)
            {
                action(maybe._value, state);
            }
            return maybe;
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Tap.template#Tap
        // ------------------- UniTask-based Async Methods (TAP) -------------------

        /// <summary>
        /// Executes the given action if there is a value; otherwise does nothing.
        /// Returns the original maybe unmodified.
        /// </summary>
        public static UniTask<Maybe<T>> Tap<T>(
            this Maybe<T> maybe,
            Func<T, UniTask> asyncAction)
        {
            return MaybeExtensions.Tap<T>(new UniTask<Maybe<T>>(maybe), asyncAction);
        }

        /// <summary>
        /// Executes the given action if there is a value; otherwise does nothing.
        /// Returns the original maybe unmodified.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Maybe<T>> Tap<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Action<T> action)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Maybe<T> outcome = default;
            try
            {
                if (asyncMaybe.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncMaybe.GetAwaiter().GetResult().Tap(action);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Maybe<T>>(ex);
            }

            if (!completed) return TapCore<T>(asyncMaybe, action);
            return new UniTask<Maybe<T>>(outcome);
        }

        private static async UniTask<Maybe<T>> TapCore<T>(
            UniTask<Maybe<T>> asyncMaybe,
            Action<T> action)
#else
        public static async UniTask<Maybe<T>> Tap<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Action<T> action)
#endif
        {
            var maybe = await asyncMaybe;
            if (maybe._hasValue)
                action(maybe._value);
            return maybe;
        }

        /// <summary>
        /// Executes the given action if there is a value; otherwise does nothing.
        /// Returns the original maybe unmodified.
        /// </summary>
        public static async UniTask<Maybe<T>> Tap<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, UniTask> asyncAction)
        {
            var maybe = await asyncMaybe;
            if (maybe._hasValue)
                await asyncAction(maybe._value);
            return maybe;
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Maybe has a value, then returns the original Maybe as-is. The
        /// action gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken
        /// for example, without capturing it (#238; the overload reserved in 1.7.0).
        /// </summary>
        public static UniTask<Maybe<T>> Tap<T, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<T, TState, UniTask> asyncAction)
        {
            return MaybeExtensions.Tap<T, TState>(new UniTask<Maybe<T>>(maybe), state, asyncAction);
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Maybe has a value, then returns the original Maybe as-is. The
        /// action gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken
        /// for example, without capturing it (#238).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Maybe<T>> Tap<T, TState>(
            this UniTask<Maybe<T>> asyncMaybe,
            TState state,
            Func<T, TState, UniTask> asyncAction)
        {
            return AsyncCoreUniTask.ThenTap<Maybe<T>, TState, Func<T, TState, UniTask>, TapStateAsyncStepUniTask<T, TState>>(
                asyncMaybe, state, asyncAction);
        }

        private struct TapStateAsyncStepUniTask<T, TState> : AsyncCoreUniTask.IThenTap<Maybe<T>, TState, Func<T, TState, UniTask>>
        {
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public bool Runs(Maybe<T> maybe)
            {
                return maybe._hasValue;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public UniTask Start(Maybe<T> maybe, TState state, Func<T, TState, UniTask> asyncAction)
            {
                return asyncAction(maybe._value, state);
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Tap.template#Tap
        // ------------------- Awaitable-based Async Methods (TAP) -------------------

        /// <summary>
        /// Executes the given action if there is a value; otherwise does nothing.
        /// Returns the original maybe unmodified.
        /// </summary>
        public static async Awaitable<Maybe<T>> Tap<T>(
            this Maybe<T> maybe,
            Func<T, Awaitable> asyncAction)
        {
            if (maybe._hasValue)
                await asyncAction(maybe._value);
            return maybe;
        }

        /// <summary>
        /// Executes the given action if there is a value; otherwise does nothing.
        /// Returns the original maybe unmodified.
        /// </summary>
        public static async Awaitable<Maybe<T>> Tap<T>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Action<T> action)
        {
            var maybe = await asyncMaybe;
            if (maybe._hasValue)
                action(maybe._value);
            return maybe;
        }

        /// <summary>
        /// Executes the given action if there is a value; otherwise does nothing.
        /// Returns the original maybe unmodified.
        /// </summary>
        public static async Awaitable<Maybe<T>> Tap<T>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Awaitable> asyncAction)
        {
            var maybe = await asyncMaybe;
            if (maybe._hasValue)
                await asyncAction(maybe._value);
            return maybe;
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Maybe has a value, then returns the original Maybe as-is. The
        /// action gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken
        /// for example, without capturing it (#238; the overload reserved in 1.7.0).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Maybe<T>> Tap<T, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<T, TState, Awaitable> asyncAction)
        {
            return AsyncCoreAwaitable.ThenTap<Maybe<T>, TState, Func<T, TState, Awaitable>, TapStateAsyncStepAwaitable<T, TState>>(
                default!, false, maybe, state, asyncAction);
        }

        /// <summary>
        /// Awaits the given asynchronous action if the Maybe has a value, then returns the original Maybe as-is. The
        /// action gets <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken
        /// for example, without capturing it (#238).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Maybe<T>> Tap<T, TState>(
            this Awaitable<Maybe<T>> asyncMaybe,
            TState state,
            Func<T, TState, Awaitable> asyncAction)
        {
            return AsyncCoreAwaitable.ThenTap<Maybe<T>, TState, Func<T, TState, Awaitable>, TapStateAsyncStepAwaitable<T, TState>>(
                asyncMaybe, state, asyncAction);
        }

        private struct TapStateAsyncStepAwaitable<T, TState> : AsyncCoreAwaitable.IThenTap<Maybe<T>, TState, Func<T, TState, Awaitable>>
        {
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public bool Runs(Maybe<T> maybe)
            {
                return maybe._hasValue;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public Awaitable Start(Maybe<T> maybe, TState state, Func<T, TState, Awaitable> asyncAction)
            {
                return asyncAction(maybe._value, state);
            }
        }
#endif

    }
}
