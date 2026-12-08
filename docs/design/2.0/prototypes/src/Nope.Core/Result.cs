// NOPE 2.0 synthesis prototype (#121). Evidence, not a product: the smallest core that carries the "Guard" direction.
// Written in C# 9 so that Unity 6000.0 compiles it unchanged; the same file is compiled by `dotnet` without Unity.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace NOPE
{
    /// <summary>The one result type. A success holds a <typeparamref name="T"/>, a failure an <typeparamref name="E"/>.</summary>
    /// <remarks>
    /// <c>default(Result&lt;T, E&gt;)</c> is a failure that carries <c>default(E)</c>; with the ready-made
    /// <see cref="Error"/> that is <see cref="ErrorKind.Uninitialized"/>, so an unassigned result can never read as a success.
    /// The struct has no managed field of its own: it is unmanaged whenever T and E are.
    /// </remarks>
    public readonly struct Result<T, E> : IEquatable<Result<T, E>>
    {
        private readonly T _value;
        private readonly E _error;
        private readonly bool _isSuccess;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Result(T value)
        {
            _value = value;
            _error = default!;
            _isSuccess = true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Result(E error, bool failure)
        {
            _value = default!;
            _error = error;
            _isSuccess = false;
        }

        public bool IsSuccess
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _isSuccess;
        }

        public bool IsFailure
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => !_isSuccess;
        }

        /// <summary>The early-return guard: <c>if (!r.TryGetValue(out var v, out var e)) return e;</c></summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetValue([MaybeNullWhen(false)] out T value, [MaybeNullWhen(true)] out E error)
        {
            value = _value;
            error = _error;
            return _isSuccess;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetValue([MaybeNullWhen(false)] out T value)
        {
            value = _value;
            return _isSuccess;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetError([MaybeNullWhen(false)] out E error)
        {
            error = _error;
            return !_isSuccess;
        }

        /// <summary>The value. Reading it from a failure is a bug, so it throws.</summary>
        public T Value
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if (!_isSuccess) Throw.NoValue(_error);
                return _value;
            }
        }

        /// <summary>The error. Reading it from a success is a bug, so it throws.</summary>
        public E Error
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if (_isSuccess) Throw.NoError();
                return _error;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T GetValueOr(T fallback) => _isSuccess ? _value : fallback;

        public static implicit operator Result<T, E>(T value) => new Result<T, E>(value);
        public static implicit operator Result<T, E>(E error) => new Result<T, E>(error, true);
        public static implicit operator Result<T, E>(Ok<T> ok) => new Result<T, E>(ok.Value);
        public static implicit operator Result<T, E>(Fail<E> fail) => new Result<T, E>(fail.Error, true);

        public void Deconstruct(out bool isSuccess, out T value, out E error)
        {
            isSuccess = _isSuccess;
            value = _value;
            error = _error;
        }

        // ---- The small synchronous combinator set. Async code uses plain `await` and the guard instead. ----

        public Result<U, E> Map<U>(Func<T, U> selector)
            => _isSuccess ? new Result<U, E>(selector(_value)) : new Result<U, E>(_error, true);

        public Result<U, E> Map<U, TState>(TState state, Func<TState, T, U> selector)
            => _isSuccess ? new Result<U, E>(selector(state, _value)) : new Result<U, E>(_error, true);

        public Result<U, E> Bind<U>(Func<T, Result<U, E>> binder)
            => _isSuccess ? binder(_value) : new Result<U, E>(_error, true);

        public Result<U, E> Bind<U, TState>(TState state, Func<TState, T, Result<U, E>> binder)
            => _isSuccess ? binder(state, _value) : new Result<U, E>(_error, true);

        public Result<T, F> MapError<F>(Func<E, F> selector)
            => _isSuccess ? new Result<T, F>(_value) : new Result<T, F>(selector(_error), true);

        public Result<T, E> Ensure(Func<T, bool> predicate, E error)
            => !_isSuccess || predicate(_value) ? this : new Result<T, E>(error, true);

        public Result<T, E> Tap(Action<T> action)
        {
            if (_isSuccess) action(_value);
            return this;
        }

        public U Match<U>(Func<T, U> onSuccess, Func<E, U> onFailure)
            => _isSuccess ? onSuccess(_value) : onFailure(_error);

        public U Match<U, TState>(TState state, Func<TState, T, U> onSuccess, Func<TState, E, U> onFailure)
            => _isSuccess ? onSuccess(state, _value) : onFailure(state, _error);

        public bool Equals(Result<T, E> other)
            => _isSuccess == other._isSuccess
               && (_isSuccess
                   ? EqualityComparer<T>.Default.Equals(_value, other._value)
                   : EqualityComparer<E>.Default.Equals(_error, other._error));

        public override bool Equals(object? obj) => obj is Result<T, E> other && Equals(other);

        public override int GetHashCode()
            => _isSuccess
                ? (_value is null ? 1 : EqualityComparer<T>.Default.GetHashCode(_value) * 397 + 1)
                : (_error is null ? 0 : EqualityComparer<E>.Default.GetHashCode(_error) * 397);

        public static bool operator ==(Result<T, E> left, Result<T, E> right) => left.Equals(right);
        public static bool operator !=(Result<T, E> left, Result<T, E> right) => !left.Equals(right);

        public override string ToString() => _isSuccess ? "Ok(" + _value + ")" : "Err(" + _error + ")";
    }

    /// <summary>Carrier for <see cref="Result.Ok{T}"/>: converts to any <c>Result&lt;T, E&gt;</c>, also when T and E are the same type.</summary>
    public readonly struct Ok<T>
    {
        public readonly T Value;
        public Ok(T value) => Value = value;
    }

    /// <summary>Carrier for <see cref="Result.Fail{E}"/>: converts to any <c>Result&lt;T, E&gt;</c>.</summary>
    public readonly struct Fail<E>
    {
        public readonly E Error;
        public Fail(E error) => Error = error;
    }

    public readonly struct Unit : IEquatable<Unit>
    {
        public static readonly Unit Value = default;
        public bool Equals(Unit other) => true;
        public override bool Equals(object? obj) => obj is Unit;
        public override int GetHashCode() => 0;
        public override string ToString() => "()";
    }

    public static class Result
    {
        public static Ok<T> Ok<T>(T value) => new Ok<T>(value);
        public static Ok<Unit> Ok() => new Ok<Unit>(default);
        public static Fail<E> Fail<E>(E error) => new Fail<E>(error);

        /// <summary>
        /// Turns an exception thrown by <paramref name="func"/> into a failure. Cancellation is not a failure:
        /// <see cref="OperationCanceledException"/> is never caught. There is no global setting.
        /// </summary>
        public static Result<T, Error> Try<T>(Func<T> func,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            try
            {
                return new Result<T, Error>(func());
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                return new Result<T, Error>(NOPE.Error.FromException(e, file, line), true);
            }
        }

        public static Result<T, E> Try<T, E>(Func<T> func, Func<Exception, E> onException)
        {
            try
            {
                return new Result<T, E>(func());
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                return new Result<T, E>(onException(e), true);
            }
        }

        /// <summary>First failure in argument order, or success. No allocation, no params array.</summary>
        public static Result<Unit, E> Combine<T1, T2, E>(Result<T1, E> r1, Result<T2, E> r2)
        {
            if (r1.TryGetError(out var e1)) return e1;
            if (r2.TryGetError(out var e2)) return e2;
            return default(Unit);
        }
    }

    internal static class Throw
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void NoValue<E>(E error)
            => throw new InvalidOperationException("Result is a failure and has no Value. Error: " + error);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void NoError()
            => throw new InvalidOperationException("Result is a success and has no Error.");

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void NoMaybeValue()
            => throw new InvalidOperationException("Maybe has no value.");
    }
}
