using System.Runtime.CompilerServices;

namespace NOPE.Runtime.Core.Maybe
{
    public readonly partial struct Maybe<T>
    {
        /// <summary>
        /// Constructs a Maybe from a given value if it is non-null and, in Unity, not a destroyed
        /// <c>UnityEngine.Object</c>. Otherwise returns <see cref="None"/>.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<T> FromAlive(T value)
        {
#if UNITY_5_3_OR_NEWER
            if (MaybeExtensions.IsValueType<T>())
                return MaybeExtensions.IsNullNullableValue(value) ? None : new Maybe<T>(value, true);
#endif
            if (value == null)
                return None;

#if UNITY_5_3_OR_NEWER
            if (MaybeExtensions.IsDestroyedUnityObject(value))
                return None;
#endif
            return new Maybe<T>(value, true);
        }
    }
}
