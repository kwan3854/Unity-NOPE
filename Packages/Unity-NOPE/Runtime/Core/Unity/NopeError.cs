#nullable enable

using System;
using System.Globalization;

namespace NOPE.Runtime.UnityKit
{
    /// <summary>What went wrong in a Unity adapter (<c>NopeWebRequest</c>, <c>NopeJson</c>).</summary>
    public enum NopeErrorKind
    {
        /// <summary>No error: the kind of <c>default(NopeError)</c>. No adapter returns it.</summary>
        None = 0,

        /// <summary>
        /// The request produced no usable response: offline, DNS, refused, TLS, timeout, an abort, or too many redirects
        /// ("Redirect limit exceeded", with the last 3xx code in <see cref="NopeError.ResponseCode"/>).
        /// </summary>
        ConnectionError = 1,

        /// <summary>The server answered with an error status; <see cref="NopeError.ResponseCode"/> holds it.</summary>
        ProtocolError = 2,

        /// <summary>
        /// The response arrived but Unity reports that its download handler could not process it: a handler that decodes
        /// (AssetBundle, texture, audio) given data it cannot decode. <c>GetText*</c> and <c>GetBytes*</c> use a buffer,
        /// which never reports it. A <c>DownloadHandlerScript</c> whose <c>ReceiveData</c> returns <c>false</c> reports it
        /// only from Unity 6000.6 on; on 2022.3 and 6000.0 that request ends in a success.
        /// </summary>
        DataProcessingError = 3,

        /// <summary>The JSON text was <c>null</c>, empty or white space.</summary>
        EmptyJson = 4,

        /// <summary><c>JsonUtility</c> rejected the JSON text or the type (one it cannot create), or produced no object.</summary>
        InvalidJson = 5,
    }

    /// <summary>
    /// The error of every Unity adapter, so that a download and its parsing chain with one <c>Bind</c>.
    /// A value type that compares by value: <c>Result&lt;T, NopeError&gt;</c> never boxes it.
    /// </summary>
    public readonly struct NopeError : IEquatable<NopeError>
    {
        private readonly string? _message;

        /// <summary>Creates an error.</summary>
        /// <param name="kind">What went wrong.</param>
        /// <param name="message">Unity's description; <c>null</c> is stored as an empty string.</param>
        /// <param name="responseCode">The HTTP status code, or 0 when there is none.</param>
        public NopeError(NopeErrorKind kind, string? message, long responseCode = 0)
        {
            Kind = kind;
            _message = message;
            ResponseCode = responseCode;
        }

        /// <summary>What went wrong.</summary>
        public NopeErrorKind Kind { get; }

        /// <summary>Unity's description of the error (<c>UnityWebRequest.error</c>, or the message of <c>JsonUtility</c>'s exception). Never <c>null</c>.</summary>
        public string Message => _message ?? string.Empty;

        /// <summary>The HTTP status code of the response, or 0 when there was none.</summary>
        public long ResponseCode { get; }

        /// <summary>Whether two errors have the same kind, message (ordinal) and response code.</summary>
        public static bool operator ==(NopeError left, NopeError right) => left.Equals(right);

        /// <summary>Whether two errors differ in kind, message (ordinal) or response code.</summary>
        public static bool operator !=(NopeError left, NopeError right) => !left.Equals(right);

        /// <summary>Whether this error has the same kind, message (ordinal) and response code as <paramref name="other"/>.</summary>
        public bool Equals(NopeError other)
        {
            return Kind == other.Kind && ResponseCode == other.ResponseCode && string.Equals(Message, other.Message, StringComparison.Ordinal);
        }

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is NopeError other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => HashCode.Combine(Kind, ResponseCode, StringComparer.Ordinal.GetHashCode(Message));

        /// <summary>For example <c>ProtocolError (404): HTTP/1.1 404 Not Found</c> or <c>EmptyJson: The JSON text is null, empty or white space.</c></summary>
        public override string ToString()
        {
            return ResponseCode == 0
                ? Kind + ": " + Message
                : Kind + " (" + ResponseCode.ToString(CultureInfo.InvariantCulture) + "): " + Message;
        }
    }
}
