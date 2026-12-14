#nullable enable

using System;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Match.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Match.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeExtensions
    {
        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static TResult Match<T, TResult>(
            this Maybe<T> maybe,
            Func<T, TResult> onValue,
            Func<TResult> onNone)
        {
            return maybe._hasValue
                ? onValue(maybe._value)
                : onNone();
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not. Each gets <paramref name="state"/>, so static
        /// lambdas can use it without capturing it (#81).
        /// </summary>
        public static TResult Match<T, TResult, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<T, TState, TResult> onValue,
            Func<TState, TResult> onNone)
        {
            return maybe._hasValue
                ? onValue(maybe._value, state)
                : onNone(state);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Match.template#Match
        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static UniTask<TResult> Match<T, TResult>(
            this Maybe<T> maybe,
            Func<T, TResult> onValue,
            Func<UniTask<TResult>> onNoneAsync)
        {
            return MaybeExtensions.Match<T, TResult>(new UniTask<Maybe<T>>(maybe), onValue, onNoneAsync);
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static UniTask<TResult> Match<T, TResult>(
            this Maybe<T> maybe,
            Func<T, UniTask<TResult>> onValueAsync,
            Func<TResult> onNone)
        {
            return MaybeExtensions.Match<T, TResult>(new UniTask<Maybe<T>>(maybe), onValueAsync, onNone);
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static UniTask<TResult> Match<T, TResult>(
            this Maybe<T> maybe,
            Func<T, UniTask<TResult>> onValueAsync,
            Func<UniTask<TResult>> onNoneAsync)
        {
            return MaybeExtensions.Match<T, TResult>(new UniTask<Maybe<T>>(maybe), onValueAsync, onNoneAsync);
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<TResult> Match<T, TResult>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, TResult> onValue,
            Func<TResult> onNone)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            TResult outcome = default!;
            try
            {
                if (asyncMaybe.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncMaybe.GetAwaiter().GetResult().Match(onValue, onNone);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<TResult>(ex);
            }

            if (!completed) return MatchCore<T, TResult>(asyncMaybe, onValue, onNone);
            return new UniTask<TResult>(outcome);
        }

        private static async UniTask<TResult> MatchCore<T, TResult>(
            UniTask<Maybe<T>> asyncMaybe,
            Func<T, TResult> onValue,
            Func<TResult> onNone)
#else
        public static async UniTask<TResult> Match<T, TResult>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, TResult> onValue,
            Func<TResult> onNone)
#endif
        {
            var maybe = await asyncMaybe;
            return maybe._hasValue
                ? onValue(maybe._value)
                : onNone();
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static async UniTask<TResult> Match<T, TResult>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, TResult> onValue,
            Func<UniTask<TResult>> onNoneAsync)
        {
            var maybe = await asyncMaybe;
            if (maybe._hasValue)
                return onValue(maybe._value);
            else
                return await onNoneAsync();
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static async UniTask<TResult> Match<T, TResult>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, UniTask<TResult>> onValueAsync,
            Func<TResult> onNone)
        {
            var maybe = await asyncMaybe;
            if (maybe._hasValue)
                return await onValueAsync(maybe._value);
            else
                return onNone();
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static async UniTask<TResult> Match<T, TResult>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<T, UniTask<TResult>> onValueAsync,
            Func<UniTask<TResult>> onNoneAsync)
        {
            var maybe = await asyncMaybe;
            if (maybe._hasValue)
                return await onValueAsync(maybe._value);
            else
                return await onNoneAsync();
        }

        /// <summary>
        /// Converts a Maybe to a single value by awaiting one of two asynchronous functions: one for when there is a
        /// value, and one for when there is not. Each gets <paramref name="state"/> as its last argument: a static lambda
        /// can use it, a CancellationToken for example, without capturing it (#238; the overload reserved in 1.7.0).
        /// </summary>
        public static UniTask<TResult> Match<T, TResult, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<T, TState, UniTask<TResult>> onValueAsync,
            Func<TState, UniTask<TResult>> onNoneAsync)
        {
            return MaybeExtensions.Match<T, TResult, TState>(new UniTask<Maybe<T>>(maybe), state, onValueAsync, onNoneAsync);
        }

        /// <summary>
        /// Converts a Maybe to a single value by awaiting one of two asynchronous functions: one for when there is a
        /// value, and one for when there is not. Each gets <paramref name="state"/> as its last argument: a static lambda
        /// can use it, a CancellationToken for example, without capturing it (#238).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<TResult> Match<T, TResult, TState>(
            this UniTask<Maybe<T>> asyncMaybe,
            TState state,
            Func<T, TState, UniTask<TResult>> onValueAsync,
            Func<TState, UniTask<TResult>> onNoneAsync)
        {
            return AsyncCoreUniTask.ThenAwait<Maybe<T>, TState, Func<T, TState, UniTask<TResult>>, Func<TState, UniTask<TResult>>, TResult, TResult, MatchStateAsyncStepUniTask<T, TResult, TState>>(
                asyncMaybe, state, onValueAsync, onNoneAsync);
        }

        private struct MatchStateAsyncStepUniTask<T, TResult, TState> : AsyncCoreUniTask.IThenAwait<Maybe<T>, TState, Func<T, TState, UniTask<TResult>>, Func<TState, UniTask<TResult>>, TResult, TResult>
        {
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public bool Runs(Maybe<T> maybe)
            {
                return true;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public UniTask<TResult> Start(Maybe<T> maybe, TState state, Func<T, TState, UniTask<TResult>> onValueAsync, Func<TState, UniTask<TResult>> onNoneAsync)
            {
                return maybe._hasValue ? onValueAsync(maybe._value, state) : onNoneAsync(state);
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public TResult Skip(Maybe<T> maybe)
            {
                return default!;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public TResult Finish(Maybe<T> maybe, Func<TState, UniTask<TResult>> onNoneAsync, TResult value)
            {
                return value;
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Match.template#Match
        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static async Awaitable<TResult> Match<T, TResult>(
            this Maybe<T> maybe,
            Func<T, TResult> onValue,
            Func<Awaitable<TResult>> onNoneAsync)
        {
            if (maybe._hasValue)
                return onValue(maybe._value);
            else
                return await onNoneAsync();
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static async Awaitable<TResult> Match<T, TResult>(
            this Maybe<T> maybe,
            Func<T, Awaitable<TResult>> onValueAsync,
            Func<TResult> onNone)
        {
            if (maybe._hasValue)
                return await onValueAsync(maybe._value);
            else
                return onNone();
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static async Awaitable<TResult> Match<T, TResult>(
            this Maybe<T> maybe,
            Func<T, Awaitable<TResult>> onValueAsync,
            Func<Awaitable<TResult>> onNoneAsync)
        {
            if (maybe._hasValue)
                return await onValueAsync(maybe._value);
            else
                return await onNoneAsync();
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static async Awaitable<TResult> Match<T, TResult>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, TResult> onValue,
            Func<TResult> onNone)
        {
            var maybe = await asyncMaybe;
            return maybe._hasValue
                ? onValue(maybe._value)
                : onNone();
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static async Awaitable<TResult> Match<T, TResult>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, TResult> onValue,
            Func<Awaitable<TResult>> onNoneAsync)
        {
            var maybe = await asyncMaybe;
            if (maybe._hasValue)
                return onValue(maybe._value);
            else
                return await onNoneAsync();
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static async Awaitable<TResult> Match<T, TResult>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Awaitable<TResult>> onValueAsync,
            Func<TResult> onNone)
        {
            var maybe = await asyncMaybe;
            if (maybe._hasValue)
                return await onValueAsync(maybe._value);
            else
                return onNone();
        }

        /// <summary>
        /// Converts a Maybe to a single value by providing two functions:
        /// one for when there is a value, and one for when there is not.
        /// </summary>
        public static async Awaitable<TResult> Match<T, TResult>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<T, Awaitable<TResult>> onValueAsync,
            Func<Awaitable<TResult>> onNoneAsync)
        {
            var maybe = await asyncMaybe;
            if (maybe._hasValue)
                return await onValueAsync(maybe._value);
            else
                return await onNoneAsync();
        }

        /// <summary>
        /// Converts a Maybe to a single value by awaiting one of two asynchronous functions: one for when there is a
        /// value, and one for when there is not. Each gets <paramref name="state"/> as its last argument: a static lambda
        /// can use it, a CancellationToken for example, without capturing it (#238; the overload reserved in 1.7.0).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<TResult> Match<T, TResult, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<T, TState, Awaitable<TResult>> onValueAsync,
            Func<TState, Awaitable<TResult>> onNoneAsync)
        {
            return AsyncCoreAwaitable.ThenAwait<Maybe<T>, TState, Func<T, TState, Awaitable<TResult>>, Func<TState, Awaitable<TResult>>, TResult, TResult, MatchStateAsyncStepAwaitable<T, TResult, TState>>(
                default!, false, maybe, state, onValueAsync, onNoneAsync);
        }

        /// <summary>
        /// Converts a Maybe to a single value by awaiting one of two asynchronous functions: one for when there is a
        /// value, and one for when there is not. Each gets <paramref name="state"/> as its last argument: a static lambda
        /// can use it, a CancellationToken for example, without capturing it (#238).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<TResult> Match<T, TResult, TState>(
            this Awaitable<Maybe<T>> asyncMaybe,
            TState state,
            Func<T, TState, Awaitable<TResult>> onValueAsync,
            Func<TState, Awaitable<TResult>> onNoneAsync)
        {
            return AsyncCoreAwaitable.ThenAwait<Maybe<T>, TState, Func<T, TState, Awaitable<TResult>>, Func<TState, Awaitable<TResult>>, TResult, TResult, MatchStateAsyncStepAwaitable<T, TResult, TState>>(
                asyncMaybe, state, onValueAsync, onNoneAsync);
        }

        private struct MatchStateAsyncStepAwaitable<T, TResult, TState> : AsyncCoreAwaitable.IThenAwait<Maybe<T>, TState, Func<T, TState, Awaitable<TResult>>, Func<TState, Awaitable<TResult>>, TResult, TResult>
        {
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public bool Runs(Maybe<T> maybe)
            {
                return true;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public Awaitable<TResult> Start(Maybe<T> maybe, TState state, Func<T, TState, Awaitable<TResult>> onValueAsync, Func<TState, Awaitable<TResult>> onNoneAsync)
            {
                return maybe._hasValue ? onValueAsync(maybe._value, state) : onNoneAsync(state);
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public TResult Skip(Maybe<T> maybe)
            {
                return default!;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public TResult Finish(Maybe<T> maybe, Func<TState, Awaitable<TResult>> onNoneAsync, TResult value)
            {
                return value;
            }
        }
#endif

    }
}
