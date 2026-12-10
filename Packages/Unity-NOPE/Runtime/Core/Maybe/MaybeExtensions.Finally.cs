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
        /// Executes an action regardless of whether the Maybe has a value or not.
        /// Returns the original Maybe.
        /// </summary>
        public static Maybe<T> Finally<T>(
            this Maybe<T> maybe,
            Action<Maybe<T>> finalAction)
        {
            finalAction(maybe);
            return maybe;
        }

#if NOPE_UNITASK
        // ------------------- UniTask-based Async Methods (FINALLY) -------------------

        /// <summary>
        /// Executes an action regardless of whether the Maybe has a value or not.
        /// Returns the original Maybe.
        /// </summary>
        public static async UniTask<Maybe<T>> Finally<T>(
            this Maybe<T> maybe,
            Func<Maybe<T>, UniTask> finalAction)
        {
            await finalAction(maybe);
            return maybe;
        }

        /// <summary>
        /// Executes an action regardless of whether the Maybe has a value or not.
        /// Returns the original Maybe.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Maybe<T>> Finally<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Action<Maybe<T>> finalAction)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            try
            {
                if (asyncMaybe.Status == UniTaskStatus.Succeeded)
                    return new UniTask<Maybe<T>>(asyncMaybe.GetAwaiter().GetResult().Finally(finalAction));
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Maybe<T>>(ex);
            }

            return FinallyCore(asyncMaybe, finalAction);
        }

        private static async UniTask<Maybe<T>> FinallyCore<T>(
            UniTask<Maybe<T>> asyncMaybe,
            Action<Maybe<T>> finalAction)
#else
        public static async UniTask<Maybe<T>> Finally<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Action<Maybe<T>> finalAction)
#endif
        {
            var maybe = await asyncMaybe;
            finalAction(maybe);
            return maybe;
        }

        /// <summary>
        /// Executes an action regardless of whether the Maybe has a value or not.
        /// Returns the original Maybe.
        /// </summary>
        public static async UniTask<Maybe<T>> Finally<T>(
            this UniTask<Maybe<T>> asyncMaybe,
            Func<Maybe<T>, UniTask> finalAction)
        {
            var maybe = await asyncMaybe;
            await finalAction(maybe);
            return maybe;
        }
#endif // NOPE_UNITASK

#if NOPE_AWAITABLE
        // ------------------- Awaitable-based Async Methods (FINALLY) -------------------

        /// <summary>
        /// Executes an action regardless of whether the Maybe has a value or not.
        /// Returns the original Maybe.
        /// </summary>
        public static async Awaitable<Maybe<T>> Finally<T>(
            this Maybe<T> maybe,
            Func<Maybe<T>, Awaitable> finalAction)
        {
            await finalAction(maybe);
            return maybe;
        }

        /// <summary>
        /// Executes an action regardless of whether the Maybe has a value or not.
        /// Returns the original Maybe.
        /// </summary>
        public static async Awaitable<Maybe<T>> Finally<T>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Action<Maybe<T>> finalAction)
        {
            var maybe = await asyncMaybe;
            finalAction(maybe);
            return maybe;
        }

        /// <summary>
        /// Executes an action regardless of whether the Maybe has a value or not.
        /// Returns the original Maybe.
        /// </summary>
        public static async Awaitable<Maybe<T>> Finally<T>(
            this Awaitable<Maybe<T>> asyncMaybe,
            Func<Maybe<T>, Awaitable> finalAction)
        {
            var maybe = await asyncMaybe;
            await finalAction(maybe);
            return maybe;
        }
#endif // NOPE_AWAITABLE

    }
}
