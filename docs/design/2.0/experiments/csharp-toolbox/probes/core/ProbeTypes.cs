// Tiny Result<T,E> / Maybe<T> written only for the C# toolbox probes (NOPE 2.0 research B4).
// Deliberately C# 9 so it compiles with Unity 6's default -langversion:9.0. Not NOPE's API.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Probes
{
    public enum ResultKind : byte { Failure = 0, Success = 1 }

    public readonly struct Result<T, E>
    {
        private readonly T _value;
        private readonly E _error;
        public readonly ResultKind Kind;

        private Result(ResultKind kind, T value, E error)
        {
            Kind = kind;
            _value = value;
            _error = error;
        }

        public bool IsSuccess => Kind == ResultKind.Success;
        public bool IsFailure => Kind != ResultKind.Success;
        public T Value => IsSuccess ? _value : throw new InvalidOperationException("Value read on a failure");
        public E Error => IsFailure ? _error : throw new InvalidOperationException("Error read on a success");

        public static Result<T, E> Ok(T value) => new Result<T, E>(ResultKind.Success, value, default!);
        public static Result<T, E> Fail(E error) => new Result<T, E>(ResultKind.Failure, default!, error);

        public static implicit operator Result<T, E>(T value) => Ok(value);
        public static implicit operator Result<T, E>(E error) => Fail(error);

        public void Deconstruct(out bool isSuccess, out T value, out E error)
        {
            isSuccess = IsSuccess;
            value = _value;
            error = _error;
        }

        public bool TryGetValue([MaybeNullWhen(false)] out T value)
        {
            value = _value;
            return IsSuccess;
        }

        public bool TryGetValue([MaybeNullWhen(false)] out T value, [MaybeNullWhen(true)] out E error)
        {
            value = _value;
            error = _error;
            return IsSuccess;
        }

        public Result<U, E> Map<U>(Func<T, U> f) => IsSuccess ? Result<U, E>.Ok(f(_value)) : Result<U, E>.Fail(_error);
        public Result<U, E> Bind<U>(Func<T, Result<U, E>> f) => IsSuccess ? f(_value) : Result<U, E>.Fail(_error);

        public override string ToString() => IsSuccess ? "Ok(" + Show(_value) + ")" : "Fail(" + Show(_error) + ")";

        private static string Show(object? o) => o == null ? "null" : o.ToString() ?? "null";
    }

    public readonly struct Maybe<T>
    {
        private readonly T _value;
        public readonly bool HasValue;

        private Maybe(T value)
        {
            _value = value;
            HasValue = value != null;
        }

        public T Value => HasValue ? _value : throw new InvalidOperationException("No value");
        public static Maybe<T> None => default;
        public static implicit operator Maybe<T>(T value) => new Maybe<T>(value);

        public bool TryGetValue([MaybeNullWhen(false)] out T value)
        {
            value = _value;
            return HasValue;
        }

        public override string ToString() => HasValue ? "Some(" + _value + ")" : "None";
    }

    // Registry filled by each probe (Unity: RuntimeInitializeOnLoadMethod; console: direct calls).
    public static class ProbeRegistry
    {
        public static readonly List<KeyValuePair<string, Func<string>>> All = new List<KeyValuePair<string, Func<string>>>();
        public static void Add(string name, Func<string> run) => All.Add(new KeyValuePair<string, Func<string>>(name, run));
    }
}
