// NOPE 2.0 synthesis prototype (#121): the "Companion" direction. NOPE owns no Result and no Maybe here.
// Everything below is a layer over CSharpFunctionalExtensions 3.7.0 (the netstandard2.0 asset that OpenUPM ships):
//  - Try that never catches cancellation and has no global handler (CFE's Result.Try catches every exception and
//    reads Result.Configuration, a process-wide static);
//  - Unity-null helpers for CFE's Maybe<T>, which treats a destroyed object as a value;
//  - an Inspector-serializable optional that converts to and from CFE's Maybe<T>;
//  - one adapter, to show that the Unity operations of the "Guard" direction can return CFE's Result as well.
//
// The namespace is not nested in NOPE on purpose. Inside `namespace NOPE.X`, the simple names Result and Maybe bind
// to NOPE's types before any `using CSharpFunctionalExtensions;` is looked at, so a split-ownership package that
// keeps NOPE.Maybe<T> next to CFE's Maybe<T> has to deal with that (see dotnet/NameCollision).
#nullable enable
using System;
using System.Runtime.CompilerServices;
using CSharpFunctionalExtensions;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Error = NOPE.Error;
using ErrorKind = NOPE.ErrorKind;

namespace NopeCompanion
{
    public static class UnityResult
    {
        public static Result<T, Error> Try<T>(Func<T> func,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            try
            {
                return Result.Success<T, Error>(func());
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                return Result.Failure<T, Error>(Error.FromException(e, file, line));
            }
        }

        /// <summary>State-passing form: the lambda can be static, so the call allocates nothing.</summary>
        public static Result<T, Error> Try<TState, T>(TState state, Func<TState, T> func,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            try
            {
                return Result.Success<T, Error>(func(state));
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                return Result.Failure<T, Error>(Error.FromException(e, file, line));
            }
        }

        // A different name: Try(Func<T>) and Try(Func<UniTask<T>>) in one class are ambiguous for a lambda that only throws.
        public static async UniTask<Result<T, Error>> TryAsync<T>(Func<UniTask<T>> func,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            try
            {
                return Result.Success<T, Error>(await func());
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                return Result.Failure<T, Error>(Error.FromException(e, file, line));
            }
        }
    }

    public static class UnityMaybe
    {
        /// <summary>None for null and for a destroyed Unity object. <c>Maybe.From</c> of CFE keeps a destroyed object as a value.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Maybe<T> AliveOrNone<T>(T value)
            => value is null || IsDead(value) ? Maybe<T>.None : Maybe<T>.From(value);

        /// <summary>
        /// The use-time check that CFE's <c>HasValue</c> cannot do: the object may have been destroyed after the Maybe
        /// was created. The caller has to remember to call this instead of <c>HasValue</c>; an analyzer can remind.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetAlive<T>(this Maybe<T> maybe, out T value)
        {
            if (maybe.TryGetValue(out value) && !IsDead(value)) return true;
            value = default!;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsDead<T>(T value)
        {
            if (default(T) != null) return false;
            return value is UnityEngine.Object o && o == null;
        }
    }

    /// <summary>
    /// CFE's Maybe is a readonly struct with readonly fields, which Unity does not serialize (research A, A2.3).
    /// This second type is what a serialized field has to be declared as; it converts both ways.
    /// </summary>
    [Serializable]
    public struct SerializableMaybe<T>
    {
        [SerializeField] private bool hasValue;
        [SerializeField] private T value;

        public readonly Maybe<T> ToMaybe() => hasValue ? UnityMaybe.AliveOrNone(value) : Maybe<T>.None;

        public static implicit operator Maybe<T>(SerializableMaybe<T> serialized) => serialized.ToMaybe();

        public static implicit operator SerializableMaybe<T>(Maybe<T> maybe)
        {
            var result = new SerializableMaybe<T>();
            if (maybe.TryGetValue(out T v))
            {
                result.hasValue = true;
                result.value = v;
            }
            return result;
        }
    }

    public static class CfeJson
    {
        /// <summary>The same adapter as NOPE.Unity.Json.Parse, returning CFE's Result.</summary>
        public static Result<T, Error> Parse<T>(string? json,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            if (string.IsNullOrWhiteSpace(json))
                return Error.New("json.empty", "The text is empty.", ErrorKind.Corrupt, file, line);
            try
            {
                T value = JsonUtility.FromJson<T>(json);
                if (value == null)
                    return Error.New("json.null", "The text does not describe an object.", ErrorKind.Corrupt, file, line);
                return Result.Success<T, Error>(value);
            }
            catch (ArgumentException e)
            {
                return Error.New("json.syntax", e.Message, ErrorKind.Corrupt, file, line);
            }
        }
    }
}
