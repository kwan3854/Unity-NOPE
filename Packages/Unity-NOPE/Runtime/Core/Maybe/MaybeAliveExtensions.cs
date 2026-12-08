using System.Runtime.CompilerServices;
using NOPE.Runtime.Core.Maybe;

#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Runtime.Unity
{
    /// <summary>
    /// Opt-in Unity object liveness extensions for <see cref="Maybe{T}"/>.
    /// Import <c>using NOPE.Runtime.Unity;</c> to enable <see cref="WhereAlive{T}(Maybe{T})"/>
    /// and <see cref="TryGetAlive{T}(Maybe{T}, out T)"/> without colliding with project-defined
    /// extensions in files that import only <c>NOPE.Runtime.Core.Maybe</c>.
    /// </summary>
    public static partial class MaybeAliveExtensions
    {
        /// <summary>
        /// Returns this Maybe if it has a value that is alive (in Unity, not a destroyed
        /// <c>UnityEngine.Object</c>); otherwise returns <see cref="Maybe{T}.None"/>.
        /// Checks liveness at call time without caching.
        /// </summary>
        /// <remarks>
        /// In Unity, <c>Object.Destroy</c> is deferred until the end of the current frame, so an object
        /// remains alive until the next frame; <c>Object.DestroyImmediate</c> takes effect immediately.
        /// Call on the Unity main thread when the Maybe holds (or may hold) a <c>UnityEngine.Object</c>:
        /// Unity's <c>== null</c> check throws <see cref="System.InvalidOperationException"/> off the
        /// main thread on Unity 6000.0 for destroyed non-script objects such as <c>GameObject</c> or
        /// <c>Transform</c>.
        /// </remarks>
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
        /// <remarks>
        /// In Unity, <c>Object.Destroy</c> is deferred until the end of the current frame, so an object
        /// remains alive until the next frame; <c>Object.DestroyImmediate</c> takes effect immediately.
        /// Call on the Unity main thread when the Maybe holds (or may hold) a <c>UnityEngine.Object</c>:
        /// Unity's <c>== null</c> check throws <see cref="System.InvalidOperationException"/> off the
        /// main thread on Unity 6000.0 for destroyed non-script objects such as <c>GameObject</c> or
        /// <c>Transform</c>.
        /// </remarks>
        /// <returns>
        /// <see langword="true"/> if the Maybe has a live value; <see langword="false"/> if it is
        /// <see cref="Maybe{T}.None"/> or its value is a destroyed <c>UnityEngine.Object</c>.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetAlive<T>(this Maybe<T> maybe, out T value)
        {
            if (!maybe.HasValue)
            {
                value = default;
                return false;
            }

            var candidate = maybe.Value;
#if UNITY_5_3_OR_NEWER
            if (IsDestroyedUnityObject(candidate))
            {
                value = default;
                return false;
            }
#endif
            value = candidate;
            return true;
        }

#if UNITY_5_3_OR_NEWER
        private static class UnityObjectTypeCheck<T>
        {
            internal static readonly bool IsValueType = typeof(T).IsValueType;

            internal static readonly bool IsNullableValueType =
                System.Nullable.GetUnderlyingType(typeof(T)) != null;

            internal static readonly bool CanBeUnityObject =
                typeof(UnityEngine.Object).IsAssignableFrom(typeof(T))
                || typeof(T).IsInterface
                || typeof(T) == typeof(object);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsValueType<T>()
        {
            return UnityObjectTypeCheck<T>.IsValueType;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsNullNullableValue<T>(T value)
        {
            return UnityObjectTypeCheck<T>.IsNullableValueType && value.Equals(null);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsDestroyedUnityObject<T>(T value)
        {
            if (!UnityObjectTypeCheck<T>.CanBeUnityObject)
                return false;

            return value is UnityEngine.Object unityObject && unityObject == null;
        }
#endif

#if NOPE_UNITASK
        /// <summary>
        /// Awaits an async Maybe and returns it if it has a live value (in Unity, not a destroyed
        /// <c>UnityEngine.Object</c>); otherwise returns <see cref="Maybe{T}.None"/>.
        /// Faults and <see cref="System.OperationCanceledException"/> propagate unchanged.
        /// </summary>
        /// <remarks>
        /// This method does not switch threads: it checks liveness on whichever thread completes
        /// <paramref name="asyncMaybe"/>. When holding a <c>UnityEngine.Object</c>, ensure the
        /// source completes on the Unity main thread (or switch back to the main thread before calling
        /// <c>WhereAlive</c>), because Unity's <c>== null</c> check throws
        /// <see cref="System.InvalidOperationException"/> off the main thread on Unity 6000.0 for
        /// destroyed non-script objects such as <c>GameObject</c> or <c>Transform</c>.
        /// </remarks>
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
        /// Faults and <see cref="System.OperationCanceledException"/> propagate unchanged.
        /// </summary>
        /// <remarks>
        /// This method does not switch threads: it checks liveness on whichever thread completes
        /// <paramref name="asyncMaybe"/>. When holding a <c>UnityEngine.Object</c>, ensure the
        /// source completes on the Unity main thread (or switch back to the main thread before calling
        /// <c>WhereAlive</c>), because Unity's <c>== null</c> check throws
        /// <see cref="System.InvalidOperationException"/> off the main thread on Unity 6000.0 for
        /// destroyed non-script objects such as <c>GameObject</c> or <c>Transform</c>.
        /// </remarks>
        public static async Awaitable<Maybe<T>> WhereAlive<T>(this Awaitable<Maybe<T>> asyncMaybe)
        {
            var maybe = await asyncMaybe;
            return maybe.WhereAlive();
        }
#endif
    }
}
