using System;
using System.Runtime.CompilerServices;
using NOPE.Runtime.Core.Maybe;

namespace NOPE.Runtime.UnityKit
{
    /// <summary>
    /// An optional value that Unity serializes: a field of this type shows in the Inspector as a toggle and the value,
    /// and is saved with scenes, prefabs and ScriptableObjects. Read it in code with <see cref="ToMaybe"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>default</c> is <see cref="None"/>. Unity keeps the value while the toggle is off, so turning the toggle on
    /// again in the Inspector restores it; <see cref="ToMaybe"/> ignores it.
    /// </para>
    /// <para>
    /// Declare fields of a closed type, such as <c>SerializableMaybe&lt;int&gt;</c> or
    /// <c>List&lt;SerializableMaybe&lt;Enemy&gt;&gt;</c>: Unity serializes a field of a generic type from Unity 2020.1
    /// on, and <c>T</c> must be a type that Unity serializes. Unity stores a <c>null</c> string as <c>""</c>, which
    /// <see cref="ToMaybe"/> returns as a value.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of the value.</typeparam>
    [Serializable]
    public struct SerializableMaybe<T>
    {
#if UNITY_5_3_OR_NEWER
        [UnityEngine.SerializeField]
#endif
        private bool _hasValue;

#if UNITY_5_3_OR_NEWER
        [UnityEngine.SerializeField]
#endif
        private T _value;

        /// <summary>
        /// A SerializableMaybe with the toggle on and <paramref name="value"/>. A <c>null</c> value, or in Unity a
        /// destroyed <c>UnityEngine.Object</c>, still converts to <see cref="Maybe{T}.None"/>.
        /// </summary>
        public SerializableMaybe(T value)
        {
            _hasValue = true;
            _value = value;
        }

        /// <summary>
        /// A SerializableMaybe with the toggle off: the same as <c>default</c>.
        /// </summary>
        public static SerializableMaybe<T> None
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => default;
        }

        /// <summary>
        /// The value as a <see cref="Maybe{T}"/>: <see cref="Maybe{T}.None"/> when the toggle is off, otherwise
        /// <see cref="Maybe{T}.FromAlive(T)"/> of the value. So a <c>null</c> value, and in Unity a
        /// <c>UnityEngine.Object</c> field that is unassigned, missing or destroyed, is None. Allocates nothing.
        /// </summary>
        /// <remarks>
        /// Liveness is checked at each call, without caching. Call on the Unity main thread when <typeparamref name="T"/>
        /// is (or may hold) a <c>UnityEngine.Object</c>, as for <see cref="Maybe{T}.FromAlive(T)"/>.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly Maybe<T> ToMaybe()
        {
            return _hasValue ? Maybe<T>.FromAlive(_value) : default;
        }
    }
}
