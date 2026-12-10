using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace NOPE.Runtime.Core.Maybe
{
    /// <summary>
    /// Represents an optional value: either it has a value (of type T) or it does not (None).
    /// </summary>
    public readonly partial struct Maybe<T> : IEquatable<Maybe<T>>
    {
        // The package's own methods read these fields directly; the public Value checks the state (#98).
        internal readonly bool _hasValue;
        internal readonly T _value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Maybe(T value, bool hasValue)
        {
            _value = value;
            _hasValue = hasValue;
        }

        /// <summary>
        /// Whether this maybe actually contains a value.
        /// </summary>
        public bool HasValue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _hasValue;
        }

        /// <summary>
        /// Whether this maybe does not contain a value.
        /// </summary>
        public bool HasNoValue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => !_hasValue;
        }

        /// <summary>
        /// Returns the contained value if it exists; otherwise throws an exception.
        /// </summary>
        public T Value
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if (!_hasValue) ThrowHelper.NoValueInMaybe();
                return _value;
            }
        }

        /// <summary>
        /// Constructs a Maybe from a given value (if non-null).
        /// If the value is null, returns None.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<T> From(T value)
        {
            if (value == null)
                return default;
            return new Maybe<T>(value, true);
        }

        /// <summary>
        /// A Maybe that has no value.
        /// </summary>
        public static Maybe<T> None
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => default;
        }

        /// <summary>
        /// Implicitly converts a value of type T to Maybe&lt;T&gt; (useful for direct returns).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator Maybe<T>(T value) => From(value);

        public override bool Equals(object obj)
        {
            return obj is Maybe<T> other && Equals(other);
        }

        public bool Equals(Maybe<T> other)
        {
            if (!this._hasValue && !other._hasValue)
                return true;

            if (this._hasValue != other._hasValue)
                return false;

            return EqualityComparer<T>.Default.Equals(this._value, other._value);
        }

        public override int GetHashCode()
        {
            return _hasValue ? _value.GetHashCode() : 0;
        }

        public static bool operator ==(Maybe<T> left, Maybe<T> right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(Maybe<T> left, Maybe<T> right)
        {
            return !left.Equals(right);
        }
    }
}
