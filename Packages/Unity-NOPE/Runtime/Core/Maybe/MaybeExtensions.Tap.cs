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
        public static async UniTask<Maybe<T>> Tap<T>(
            this Maybe<T> maybe,
            Func<T, UniTask> asyncAction)
        {
            if (maybe._hasValue)
                await asyncAction(maybe._value);
            return maybe;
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
        /// Reserved for #105, the asynchronous state overloads: obsolete as an error, so a call never compiles, and the
        /// body only throws. Without it an action that returns a task would bind the synchronous Tap(state, action) and
        /// drop the task; with it that call is CS0619, and #105 can replace this method without changing the binding of
        /// any call that compiles.
        /// </summary>
        [Obsolete(ThrowHelper.ReservedForIssue105, true)]
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static UniTask<Maybe<T>> Tap<T, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<T, TState, UniTask> asyncAction)
        {
            throw new NotSupportedException(ThrowHelper.ReservedForIssue105);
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
        /// Reserved for #105, the asynchronous state overloads: obsolete as an error, so a call never compiles, and the
        /// body only throws. Without it an action that returns a task would bind the synchronous Tap(state, action) and
        /// drop the task; with it that call is CS0619, and #105 can replace this method without changing the binding of
        /// any call that compiles.
        /// </summary>
        [Obsolete(ThrowHelper.ReservedForIssue105, true)]
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static Awaitable<Maybe<T>> Tap<T, TState>(
            this Maybe<T> maybe,
            TState state,
            Func<T, TState, Awaitable> asyncAction)
        {
            throw new NotSupportedException(ThrowHelper.ReservedForIssue105);
        }
#endif

    }
}
