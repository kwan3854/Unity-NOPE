#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace NOPE.Runtime.Core.Result
{
    /// <summary>
    /// Represents the outcome of an operation that can either succeed (with a value T)
    /// or fail (with an error E).
    /// </summary>
    [DebuggerDisplay("{ToString(),nq}")]
    public readonly struct Result<T, E> : IEquatable<Result<T, E>>
    {
        // Declared value, state, error: Mono and IL2CPP lay a struct out in declaration order, and the bool then
        // fills the padding after a small value (Result<int, string> is 16 bytes, not 24). The compiler emits the
        // backing field of IsSuccess where the property is declared, so the state sits between the other two and
        // keeps the field name it had in 1.6.0, <IsSuccess>k__BackingField; a serializer that stores fields by
        // name still reads old data. The package's own methods read _value and _error directly; the public
        // Value and Error check the state (#98).
        internal readonly T _value;

        /// <summary>Whether this result represents a successful outcome.</summary>
        public bool IsSuccess
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get;
        }

        internal readonly E _error;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Result(T? value, bool isSuccess, E? error)
        {
            _value = value!;
            IsSuccess = isSuccess;
            _error = error!;
        }

#if ENABLE_MONO || ENABLE_IL2CPP
        // Mono and IL2CPP have no IsSuccessOf: the synchronous Ensure, Map, Bind and Match read result.IsSuccess (#197).
#else
        // How the synchronous Ensure, Map, Bind and Match read the state on CoreCLR (#197). C# cannot name the backing
        // field of IsSuccess, and reading the property of a by-value parameter takes the parameter's address (ldarga).
        // When RyuJIT inlines such a method, it then copies the whole argument into a temporary, and a pipeline of the
        // four over Result<48-byte struct, E> (scenario S3) was no faster than 1.6.0. Passed by value to this accessor,
        // the parameter's address is never taken, and the JIT drops the accessor's own copy, of which it reads only the
        // flag: S3's loop compiles to the same machine code as with a field read (.NET 8 and .NET 9, x64 and arm64).
        // Mono keeps that copy (S3 about 5% slower on Mono 6.12), so Unity's Mono and IL2CPP keep the property read and
        // do not compile this accessor: their IL is unchanged.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsSuccessOf(Result<T, E> result) => result.IsSuccess;
#endif

        /// <summary>Whether this result represents a failed outcome.</summary>
        public bool IsFailure
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => !IsSuccess;
        }

        /// <summary>
        /// The value of the result if it is successful; otherwise throws an exception.
        /// </summary>
        public T Value
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if (!IsSuccess) ThrowHelper.ValueOfAFailedResult();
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
                if (IsSuccess) ThrowHelper.ErrorOfASuccessfulResult();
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

        public override bool Equals(object? obj)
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

        /// <summary>
        /// <c>Success(value)</c> or <c>Failure(error)</c>: <c>null</c> for a null payload, an
        /// <see cref="IFormattable"/> payload in the invariant culture, any other by its own <c>ToString()</c>, no quotes.
        /// <c>default</c> is a failure and prints <c>Failure(null)</c> for a reference-type error. An exception of the
        /// payload's <c>ToString()</c> passes through.
        /// </summary>
        // Never inlined: IL2CPP keeps this override for every closed type a build uses (it is virtual), and an
        // inlined body would be copied into that type's adjustor thunk too (#90, docs/design/experiments/issue90).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public override string ToString()
        {
            return IsSuccess ? Display.Success(_value) : Display.Failure(_error);
        }
    }
}
