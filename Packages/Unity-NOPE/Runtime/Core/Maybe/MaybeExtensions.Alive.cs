using System.Runtime.CompilerServices;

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
        /// Returns this Maybe if it has a value that is alive (in Unity, not a destroyed
        /// <c>UnityEngine.Object</c>); otherwise returns <see cref="Maybe{T}.None"/>.
        /// Checks liveness at call time without caching.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<T> WhereAlive<T>(this Maybe<T> maybe)
        {
#if UNITY_5_3_OR_NEWER
            if (maybe.HasValue && IsDestroyedUnityObject(maybe.Value))
                return Maybe<T>.None;
#endif
            return maybe;
        }

        /// <summary>
        /// Tries to get the value from a <see cref="Maybe{T}"/> if it has a value that is alive
        /// (in Unity, not a destroyed <c>UnityEngine.Object</c>).
        /// Checks liveness at call time without caching.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the Maybe has a live value; <see langword="false"/> if it is
        /// <see cref="Maybe{T}.None"/> or its value is a destroyed <c>UnityEngine.Object</c>.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetAlive<T>(this Maybe<T> maybe, out T value)
        {
            if (!maybe.TryGetValue(out value))
                return false;

#if UNITY_5_3_OR_NEWER
            if (IsDestroyedUnityObject(value))
            {
                value = default;
                return false;
            }
#endif
            return true;
        }

#if UNITY_5_3_OR_NEWER
        private static class UnityObjectTypeCheck<T>
        {
            public static readonly bool CanBeUnityObject =
                typeof(UnityEngine.Object).IsAssignableFrom(typeof(T))
                || typeof(T).IsInterface
                || typeof(T) == typeof(object);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsDestroyedUnityObject<T>(T value)
        {
            if (default(T) != null)
                return false;

            if (!UnityObjectTypeCheck<T>.CanBeUnityObject)
                return false;

            return value is UnityEngine.Object unityObject && unityObject == null;
        }
#endif

#if NOPE_UNITASK
        /// <summary>
        /// Awaits an async Maybe and returns it if it has a live value (in Unity, not a destroyed
        /// <c>UnityEngine.Object</c>); otherwise returns <see cref="Maybe{T}.None"/>.
        /// </summary>
        public static async UniTask<Maybe<T>> WhereAlive<T>(this UniTask<Maybe<T>> asyncMaybe)
        {
            var maybe = await asyncMaybe;
            return maybe.WhereAlive();
        }
#endif

#if NOPE_AWAITABLE
        /// <summary>
        /// Awaits an async Maybe and returns it if it has a live value (in Unity, not a destroyed
        /// <c>UnityEngine.Object</c>); otherwise returns <see cref="Maybe{T}.None"/>.
        /// </summary>
        public static async Awaitable<Maybe<T>> WhereAlive<T>(this Awaitable<Maybe<T>> asyncMaybe)
        {
            var maybe = await asyncMaybe;
            return maybe.WhereAlive();
        }
#endif
    }
}
