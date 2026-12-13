#nullable enable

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
    /// <c>default</c> is <see cref="None"/>. <c>_hasValue</c> decides whether a value is present, not the serialized
    /// value field: while the toggle is off, Unity keeps the value field (and materializes <c>""</c> for <c>string</c>
    /// or a default instance for a <c>[Serializable]</c> class), so turning the toggle on again in the Inspector
    /// restores it while <see cref="ToMaybe"/> still returns <see cref="Maybe{T}.None"/>.
    /// </para>
    /// <para>
    /// Declare fields of a closed type, such as <c>SerializableMaybe&lt;int&gt;</c> or
    /// <c>List&lt;SerializableMaybe&lt;Enemy&gt;&gt;</c>: Unity serializes a field of a generic type from Unity 2020.1
    /// on, and <c>T</c> must be a type that Unity serializes. <c>new SerializableMaybe&lt;T&gt;(null)</c> gives
    /// <see cref="None"/> (toggle off), matching <see cref="Maybe{T}.From(T)"/>, so <see cref="None"/> round-trips
    /// through Unity serialization even when Unity materializes <c>""</c> or a default instance in the value field.
    /// Turning the toggle on in the Inspector with an empty string or default class instance returns that value from
    /// <see cref="ToMaybe"/>.
    /// </para>
    /// <para>
    /// <c>SerializableMaybe&lt;T&gt;</c> is a serialization container and does not override value equality; compare
    /// values via <see cref="ToMaybe"/>.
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

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private SerializableMaybe(T? value, bool hasValue)
        {
            _hasValue = hasValue;
            _value = value!;
        }

        /// <summary>
        /// A SerializableMaybe with the toggle on and <paramref name="value"/>, or <see cref="None"/> (toggle off)
        /// when <paramref name="value"/> is <c>null</c>, matching <see cref="Maybe{T}.From(T)"/>. In Unity, a
        /// destroyed <c>UnityEngine.Object</c> still converts to <see cref="Maybe{T}.None"/> in <see cref="ToMaybe"/>.
        /// </summary>
        public SerializableMaybe(T? value)
        {
            // Keep the conditional expression: under -optimize- (Debug C#), `if (value == null)` allocates on Mono
            // for value types, whereas this ternary matches Maybe<T>.From (#162) and stays 0 B.
            this = value != null ? new SerializableMaybe<T>(value, true) : default;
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
