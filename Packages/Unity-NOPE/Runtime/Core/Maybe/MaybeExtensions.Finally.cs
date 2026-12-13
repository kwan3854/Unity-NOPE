#nullable enable

using System;
#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Finally.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Finally.template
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

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Finally.template#Finally
        // ------------------- UniTask-based Async Methods (FINALLY) -------------------

        /// <summary>
        /// Executes an action regardless of whether the Maybe has a value or not.
        /// Returns the original Maybe.
        /// </summary>
        public static UniTask<Maybe<T>> Finally<T>(
            this Maybe<T> maybe,
            Func<Maybe<T>, UniTask> finalAction)
        {
            return MaybeExtensions.Finally<T>(new UniTask<Maybe<T>>(maybe), finalAction);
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
            var completed = false;
            Maybe<T> outcome = default;
            try
            {
                if (asyncMaybe.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncMaybe.GetAwaiter().GetResult().Finally(finalAction);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Maybe<T>>(ex);
            }

            if (!completed) return FinallyCore<T>(asyncMaybe, finalAction);
            return new UniTask<Maybe<T>>(outcome);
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
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeExtensions.Finally.template#Finally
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
#endif

    }
}
