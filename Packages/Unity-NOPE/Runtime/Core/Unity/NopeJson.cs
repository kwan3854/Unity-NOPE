#if NOPE_JSONSERIALIZE_SUPPORT
using System;
using NOPE.Runtime.Core.Result;
using UnityEngine;

namespace NOPE.Runtime.Unity
{
    /// <summary>
    /// <c>JsonUtility</c> with the failures as values: <see cref="NopeErrorKind.EmptyJson"/> and
    /// <see cref="NopeErrorKind.InvalidJson"/>. <c>JsonUtility</c> cannot report a missing or ill-typed member, so
    /// a success says only that the text was parsed; validate the content with <c>Ensure</c> or <c>Bind</c>.
    /// </summary>
    public static class NopeJson
    {
        internal const string EmptyMessage = "The JSON text is null or empty.";
        internal const string NoObjectMessage = "JsonUtility produced no object from the JSON text.";

        /// <summary>
        /// <c>JsonUtility.FromJson</c>: <see cref="NopeErrorKind.EmptyJson"/> for <c>null</c> or <c>""</c>,
        /// <see cref="NopeErrorKind.InvalidJson"/> (with <c>JsonUtility</c>'s message) when it rejects the text or
        /// the type, or produces no object.
        /// </summary>
        public static Result<T, NopeError> FromJson<T>(string json)
        {
            if (string.IsNullOrEmpty(json)) return Result<T, NopeError>.Failure(new NopeError(NopeErrorKind.EmptyJson, EmptyMessage));

            object value;
            try
            {
                // Not FromJson<T>: that is this call plus a cast, which throws NullReferenceException for a struct when
                // JsonUtility produces no object.
#pragma warning disable CA2263 // Prefer generic overload
                value = JsonUtility.FromJson(json, typeof(T));
#pragma warning restore CA2263
            }
            catch (ArgumentException exception)
            {
                return Result<T, NopeError>.Failure(new NopeError(NopeErrorKind.InvalidJson, exception.Message));
            }

            return value is T typed
                ? Result<T, NopeError>.Success(typed)
                : Result<T, NopeError>.Failure(new NopeError(NopeErrorKind.InvalidJson, NoObjectMessage));
        }

        /// <summary>
        /// <c>JsonUtility.FromJsonOverwrite</c>: the overwritten <paramref name="objectToOverwrite"/> on success,
        /// <see cref="NopeErrorKind.EmptyJson"/> for <c>null</c> or <c>""</c> (the object is not touched), and
        /// <see cref="NopeErrorKind.InvalidJson"/> (with <c>JsonUtility</c>'s message) when it rejects the text.
        /// A <c>null</c> object is a bug: <see cref="ArgumentNullException"/>.
        /// </summary>
        public static Result<T, NopeError> FromJsonOverwrite<T>(string json, T objectToOverwrite)
            where T : class
        {
            if (objectToOverwrite == null) throw new ArgumentNullException(nameof(objectToOverwrite));
            if (string.IsNullOrEmpty(json)) return Result<T, NopeError>.Failure(new NopeError(NopeErrorKind.EmptyJson, EmptyMessage));

            try
            {
                JsonUtility.FromJsonOverwrite(json, objectToOverwrite);
            }
            catch (ArgumentException exception)
            {
                return Result<T, NopeError>.Failure(new NopeError(NopeErrorKind.InvalidJson, exception.Message));
            }

            return Result<T, NopeError>.Success(objectToOverwrite);
        }
    }
}
#endif
