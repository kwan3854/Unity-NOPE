#nullable enable

using System.Runtime.CompilerServices;
#if UNITY_5_3_OR_NEWER
using NOPE.Runtime.UnityKit;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    public readonly partial struct Maybe<T>
    {
        /// <summary>
        /// Constructs a Maybe from a given value if it is non-null and, in Unity, not a destroyed
        /// <c>UnityEngine.Object</c>. Otherwise returns <see cref="None"/>.
        /// </summary>
        /// <remarks>
        /// In Unity, <c>Object.Destroy</c> is deferred until the end of the current frame, so an object
        /// remains alive until the next frame; <c>Object.DestroyImmediate</c> takes effect immediately.
        /// Call on the Unity main thread when <paramref name="value"/> is (or may be) a
        /// <c>UnityEngine.Object</c>: Unity's <c>== null</c> check throws
        /// <see cref="System.InvalidOperationException"/> off the main thread in the Unity Editor
        /// (seen on 6000.0 and 6000.3) for destroyed non-script objects such as <c>GameObject</c>
        /// or <c>Transform</c>.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<T> FromAlive(T? value)
        {
#if UNITY_5_3_OR_NEWER
            if (MaybeAliveExtensions.TryCheckAlive(value, out var isAlive))
                return isAlive ? new Maybe<T>(value, true) : None;
#endif
            if (value == null)
                return None;

            return new Maybe<T>(value, true);
        }
    }
}
