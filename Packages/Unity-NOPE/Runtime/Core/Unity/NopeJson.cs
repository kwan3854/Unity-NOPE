#if NOPE_JSONSERIALIZE_SUPPORT
using System;
using NOPE.Runtime.Core.Result;
using UnityEngine;

namespace NOPE.Runtime.UnityKit
{
    /// <summary>
    /// <c>JsonUtility</c> with the failures as values: <see cref="NopeErrorKind.EmptyJson"/> and
    /// <see cref="NopeErrorKind.InvalidJson"/>. <c>JsonUtility</c> cannot report a missing or ill-typed member, so
    /// a success says only that the text was parsed; validate the content with <c>Ensure</c> or <c>Bind</c>.
    /// One leading byte order mark (U+FEFF) is ignored, as RFC 8259 allows: <c>JsonUtility</c> rejects it, and
    /// <c>downloadHandler.text</c> keeps it when a body starts with a UTF-8 BOM.
    /// </summary>
    public static class NopeJson
    {
        internal const string EmptyMessage = "The JSON text is null, empty or white space.";
        internal const string NoObjectMessage = "JsonUtility produced no object from the JSON text.";

        /// <summary>
        /// <c>JsonUtility.FromJson</c>: <see cref="NopeErrorKind.EmptyJson"/> for <c>null</c>, <c>""</c> or white space,
        /// <see cref="NopeErrorKind.InvalidJson"/> (with <c>JsonUtility</c>'s message) when it rejects the text or
        /// the type, or produces no object. A type it cannot create (a <c>UnityEngine.Object</c> such as a
        /// <c>MonoBehaviour</c> or <c>ScriptableObject</c>, an abstract class, an interface) is
        /// <see cref="NopeErrorKind.InvalidJson"/> for any text that is not empty: test each call once. A type it does
        /// not fill (a primitive, <c>List&lt;T&gt;</c>, <c>Dictionary&lt;TKey, TValue&gt;</c>) is a success with an empty or
        /// default value.
        /// </summary>
        public static Result<T, NopeError> FromJson<T>(string json)
        {
            json = WithoutByteOrderMark(json);
            if (string.IsNullOrWhiteSpace(json)) return Result<T, NopeError>.Failure(new NopeError(NopeErrorKind.EmptyJson, EmptyMessage));

            object value;
            try
            {
                GC.KeepAlive(new byte[1]);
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
        /// <see cref="NopeErrorKind.EmptyJson"/> for <c>null</c>, <c>""</c> or white space (the object is not touched), and
        /// <see cref="NopeErrorKind.InvalidJson"/> (with <c>JsonUtility</c>'s message) when it rejects the text or the
        /// object's type. A <c>null</c> object is a bug: <see cref="ArgumentNullException"/>. The check is a C#
        /// reference check, so a destroyed <c>UnityEngine.Object</c> is not <c>null</c> here.
        /// </summary>
        public static Result<T, NopeError> FromJsonOverwrite<T>(string json, T objectToOverwrite)
            where T : class
        {
            if (objectToOverwrite == null) throw new ArgumentNullException(nameof(objectToOverwrite));
            json = WithoutByteOrderMark(json);
            if (string.IsNullOrWhiteSpace(json)) return Result<T, NopeError>.Failure(new NopeError(NopeErrorKind.EmptyJson, EmptyMessage));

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

        /// <summary>The text without one leading byte order mark (U+FEFF). Allocates only when there is one.</summary>
        private static string WithoutByteOrderMark(string json)
        {
            return json != null && json.Length > 0 && json[0] == '\uFEFF' ? json.Substring(1) : json;
        }
    }
}
#endif
