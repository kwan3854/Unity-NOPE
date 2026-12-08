// NOPE 2.0 synthesis prototype (#121): a Maybe that knows Unity's null and that Unity can serialize.
//
// One source, two builds:
//  - compiled by Unity (UNITY_5_3_OR_NEWER): the fields carry [SerializeField] and liveness is `x is UnityEngine.Object`;
//  - compiled by `dotnet` for NuGet: no Unity reference, no attribute, reference null only.
// Research A (A2.3) measured that a serializable optional needs non-readonly serialized fields, and that an
// engine-free assembly can only have them as public fields or as Unity-compiled source like this.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace NOPE
{
    [Serializable]
    public struct Maybe<T> : IEquatable<Maybe<T>>
    {
#if UNITY_5_3_OR_NEWER
        [UnityEngine.SerializeField]
#endif
        private bool hasValue;

#if UNITY_5_3_OR_NEWER
        [UnityEngine.SerializeField]
#endif
        private T value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Maybe(T value)
        {
            this.value = value;
            hasValue = true;
        }

        public static Maybe<T> None => default;

        /// <summary>
        /// False when there is no value, and also when the value is a Unity object that has been destroyed.
        /// The check runs at use time: an object is alive in the frame of <c>Destroy</c> and dead in the next
        /// (research A, A2.2), so a value stored at construction would lie one frame later.
        /// </summary>
        public readonly bool HasValue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => hasValue && !UnityNull.IsDead(value);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool TryGetValue([MaybeNullWhen(false)] out T result)
        {
            if (hasValue && !UnityNull.IsDead(value))
            {
                result = value;
                return true;
            }

            result = default!;
            return false;
        }

        public readonly T Value
        {
            get
            {
                if (!HasValue) Throw.NoMaybeValue();
                return value;
            }
        }

        public readonly T GetValueOr(T fallback) => HasValue ? value : fallback;

        public static implicit operator Maybe<T>(T value) => Maybe.From(value);

        public readonly Maybe<U> Map<U>(Func<T, U> selector) => HasValue ? Maybe.From(selector(value)) : default;
        public readonly Maybe<U> Bind<U>(Func<T, Maybe<U>> binder) => HasValue ? binder(value) : default;
        public readonly U Match<U>(Func<T, U> onValue, Func<U> onNone) => HasValue ? onValue(value) : onNone();

        public readonly Result<T, E> ToResult<E>(E error)
            => HasValue ? new Result<T, E>(value) : new Result<T, E>(error, true);

        /// <summary>Equality follows <see cref="HasValue"/>: a destroyed object equals None, as it equals null in Unity.</summary>
        public readonly bool Equals(Maybe<T> other)
        {
            bool a = HasValue, b = other.HasValue;
            if (!a || !b) return a == b;
            return EqualityComparer<T>.Default.Equals(value, other.value);
        }

        public override readonly bool Equals(object? obj) => obj is Maybe<T> other && Equals(other);
        public override readonly int GetHashCode() => HasValue ? EqualityComparer<T>.Default.GetHashCode(value!) : 0;
        public static bool operator ==(Maybe<T> left, Maybe<T> right) => left.Equals(right);
        public static bool operator !=(Maybe<T> left, Maybe<T> right) => !left.Equals(right);

        public override readonly string ToString() => HasValue ? "Some(" + value + ")" : "None";
    }

    public static class Maybe
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<T> From<T>(T value)
            => value is null || UnityNull.IsDead(value) ? default : new Maybe<T>(value);

        public static Maybe<T> From<T>(T? value) where T : struct
            => value.HasValue ? new Maybe<T>(value.GetValueOrDefault()) : default;
    }

    /// <summary>Unity's "fake null": a non-null reference to a destroyed object.</summary>
    public static class UnityNull
    {
        /// <summary>
        /// True when <paramref name="value"/> is a Unity object that has been destroyed.
        /// Value types answer false without any check (the first test is a constant for them).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsDead<T>(T value)
        {
            if (default(T) != null) return false; // non-nullable value type: folded away by the JIT and by IL2CPP
#if UNITY_5_3_OR_NEWER
            return value is UnityEngine.Object o && o == null;
#else
            return false;
#endif
        }
    }

    /// <summary>
    /// The engine-free alternative that research A measured (A2.2): no UnityEngine reference, so it compiles
    /// into a `noEngineReferences` assembly. It asks the object itself with the virtual <c>Equals(null)</c>, guarded
    /// by a per-T flag ("L2") and, for interfaces and <c>object</c>, by a runtime-type cache ("L3"). Kept here only to
    /// measure what the two designs cost; <see cref="Maybe{T}"/> uses <see cref="UnityNull"/>.
    /// </summary>
    public static class UnityNullEngineFree
    {
        private static class Flag<T>
        {
            // 0: T can never hold a Unity object. 1: T derives from UnityEngine.Object. 2: interface or object.
            public static readonly byte Mode = Compute();

            private static byte Compute()
            {
                var t = typeof(T);
                if (t.IsValueType) return 0;
                if (DerivesFromUnityObject(t)) return 1;
                return t.IsInterface || t == typeof(object) ? (byte)2 : (byte)0;
            }
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, bool> RuntimeTypes =
            new System.Collections.Concurrent.ConcurrentDictionary<Type, bool>();

        private static readonly Func<Type, bool> Derives = DerivesFromUnityObject;

        private static bool DerivesFromUnityObject(Type? type)
        {
            for (; type != null; type = type.BaseType)
                if (type.FullName == "UnityEngine.Object")
                    return true;
            return false;
        }

        public static bool IsDead<T>(T value)
        {
            byte mode = Flag<T>.Mode;
            if (mode == 0 || value is null) return false;
            if (mode == 2 && !RuntimeTypes.GetOrAdd(value.GetType(), Derives)) return false;
            return value.Equals(null);
        }
    }
}
