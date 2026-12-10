using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace NOPE.Runtime.Core.Result
{
    /// <summary>
    /// Represents the outcome of an operation that can either succeed (with a value T)
    /// or fail (with an error E).
    /// </summary>
    public readonly struct Result<T, E> : IEquatable<Result<T, E>>
    {
        // Declared value, state, error: Mono and IL2CPP lay a struct out in declaration order, and the bool then
        // fills the padding after a small value (Result<int, string> is 16 bytes, not 24). The package's own
        // methods read these fields directly; the public Value and Error check the state (#98).
        internal readonly T _value;
        internal readonly bool _isSuccess;
        internal readonly E _error;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Result(T value, bool isSuccess, E error)
        {
            _value = value;
            _isSuccess = isSuccess;
            _error = error;
        }

        /// <summary>Whether this result represents a successful outcome.</summary>
        public bool IsSuccess
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _isSuccess;
        }

        /// <summary>Whether this result represents a failed outcome.</summary>
        public bool IsFailure
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => !_isSuccess;
        }

        /// <summary>
        /// The value of the result if it is successful; otherwise throws an exception.
        /// </summary>
        public T Value
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if (!_isSuccess) ThrowHelper.ValueOfAFailedResult();
                return _value;
            }
        }

        /// <summary>
        /// The error of the result if it is failed; otherwise throws an exception.
        /// </summary>
        public E Error
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if (_isSuccess) ThrowHelper.ErrorOfASuccessfulResult();
                return _error;
            }
        }

        /// <summary>Creates a successful result with the given value.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> Success(T value)
            => new Result<T, E>(value, true, default);

        /// <summary>Creates a failed result with the given error.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> Failure(E error)
            => new Result<T, E>(default, false, error);

        /// <summary>
        /// Implicitly converts a value of type T to a successful Result.
        /// (Convenience for quickly returning success without explicit .Success())
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator Result<T, E>(T value)
            => new Result<T, E>(value, true, default);

        /// <summary>
        /// Implicitly converts an E (error) to a failed Result (for convenience).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator Result<T, E>(E error)
            => new Result<T, E>(default, false, error);

        public override bool Equals(object obj)
        {
            return obj is Result<T, E> other && Equals(other);
        }

        public bool Equals(Result<T, E> other)
        {
            if (this.IsSuccess != other.IsSuccess)
                return false;

            if (this.IsSuccess)
                return EqualityComparer<T>.Default.Equals(this._value, other._value);
            else
                return EqualityComparer<E>.Default.Equals(this._error, other._error);
        }

        public override int GetHashCode()
        {
            if (IsSuccess)
            {
                return _value?.GetHashCode() ?? 0;
            }
            else
            {
                return _error?.GetHashCode() ?? 0;
            }
        }

        public static bool operator ==(Result<T, E> left, Result<T, E> right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(Result<T, E> left, Result<T, E> right)
        {
            return !left.Equals(right);
        }
    }
}
