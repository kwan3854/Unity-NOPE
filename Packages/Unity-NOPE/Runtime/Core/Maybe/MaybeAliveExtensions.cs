#nullable enable

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using NOPE.Runtime.Core.Maybe;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeAliveExtensions.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeAliveExtensions.template
using UnityEngine;
#endif

namespace NOPE.Runtime.UnityKit
{
    /// <summary>
    /// Opt-in Unity object liveness extensions for <see cref="Maybe{T}"/>.
    /// Import <c>using NOPE.Runtime.UnityKit;</c> to enable <see cref="WhereAlive{T}(Maybe{T})"/>
    /// and <see cref="TryGetAlive{T}(Maybe{T}, out T)"/> without colliding with project-defined
    /// extensions in files that import only <c>NOPE.Runtime.Core.Maybe</c> and without shadowing
    /// the root <c>Unity.*</c> namespace inside <c>NOPE.Runtime.*</c>.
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
        /// main thread in the Unity Editor (seen on 6000.0 and 6000.3) for destroyed non-script
        /// objects such as <c>GameObject</c> or <c>Transform</c>.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<T> WhereAlive<T>(this Maybe<T> maybe)
        {
#if UNITY_5_3_OR_NEWER
            if (maybe._hasValue && IsDestroyedUnityObject(maybe._value))
                return default(Maybe<T>);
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
        /// main thread in the Unity Editor (seen on 6000.0 and 6000.3) for destroyed non-script
        /// objects such as <c>GameObject</c> or <c>Transform</c>.
        /// </remarks>
        /// <returns>
        /// <see langword="true"/> if the Maybe has a live value; <see langword="false"/> if it is
        /// <see cref="Maybe{T}.None"/> or its value is a destroyed <c>UnityEngine.Object</c>.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetAlive<T>(this Maybe<T> maybe, [MaybeNullWhen(false)] out T value)
        {
            if (!maybe._hasValue)
            {
                value = default;
                return false;
            }

            var candidate = maybe._value;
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
            // 0 = non-nullable value type, 1 = Nullable<S>, 2 = non-Unity ref type, 3 = potential UnityEngine.Object.
            internal static readonly int Kind = ComputeKind();

            private static int ComputeKind()
            {
                if (typeof(T).IsValueType)
                    return System.Nullable.GetUnderlyingType(typeof(T)) != null ? 1 : 0;

                if (typeof(UnityEngine.Object).IsAssignableFrom(typeof(T))
                    || typeof(T).IsInterface
                    || typeof(T) == typeof(object))
                {
                    return 3;
                }

                return 2;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool TryCheckAlive<T>(T? value, out bool isAlive)
        {
            switch (UnityObjectTypeCheck<T>.Kind)
            {
                case 0:
                    isAlive = true;
                    return true;
                case 1:
                    isAlive = !value!.Equals(null);
                    return true;
                case 2:
                    isAlive = value != null;
                    return true;
                default:
                    isAlive = value != null && !(value is UnityEngine.Object unityObject && unityObject == null);
                    return true;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsDestroyedUnityObject<T>(T value)
        {
            if (UnityObjectTypeCheck<T>.Kind != 3)
                return false;

            return value is UnityEngine.Object unityObject && unityObject == null;
        }
#endif

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeAliveExtensions.template#WhereAlive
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
        /// <see cref="System.InvalidOperationException"/> off the main thread in the Unity Editor
        /// (seen on 6000.0 and 6000.3) for destroyed non-script objects such as <c>GameObject</c>
        /// or <c>Transform</c>.
        /// </remarks>
        public static async UniTask<Maybe<T>> WhereAlive<T>(this UniTask<Maybe<T>> asyncMaybe)
        {
            var maybe = await asyncMaybe;
            return maybe.WhereAlive();
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeAliveExtensions.template#WhereAlive
        /// <summary>
        /// Awaits an async Maybe and returns it if it has a live value (in Unity, not a destroyed
        /// <c>UnityEngine.Object</c>); otherwise returns <see cref="Maybe{T}.None"/>.
        /// Faults and <see cref="System.OperationCanceledException"/> propagate unchanged.
        /// </summary>
        /// <remarks>
        /// This method adds no thread switch: it checks liveness where Unity resumes the code after it awaits
        /// <paramref name="asyncMaybe"/>, and Unity decides that by the receiver. An <c>Awaitable</c> of an
        /// <c>AwaitableCompletionSource</c> resumes on the thread that completes it, or on the calling thread
        /// if it has already completed. An <c>Awaitable</c> returned by an <c>async Awaitable</c> method resumes
        /// on the kind of thread, main or background, that started that method, whichever thread it finished on:
        /// on the main thread when it was started there. When holding a <c>UnityEngine.Object</c>, ensure the
        /// check runs on the Unity main thread (or switch back to the main thread before calling
        /// <c>WhereAlive</c>), because Unity's <c>== null</c> check throws
        /// <see cref="System.InvalidOperationException"/> off the main thread in the Unity Editor
        /// (seen on 6000.0 and 6000.3) for destroyed non-script objects such as <c>GameObject</c>
        /// or <c>Transform</c>.
        /// </remarks>
        public static async Awaitable<Maybe<T>> WhereAlive<T>(this Awaitable<Maybe<T>> asyncMaybe)
        {
            var maybe = await asyncMaybe;
            return maybe.WhereAlive();
        }
#endif
    }
}
