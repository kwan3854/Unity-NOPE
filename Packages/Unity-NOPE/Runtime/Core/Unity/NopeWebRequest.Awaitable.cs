#nullable enable

#if NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE
using System;
using System.Threading;
using NOPE.Runtime.Core.Result;
using UnityEngine;
using UnityEngine.Networking;

namespace NOPE.Runtime.UnityKit
{
    public static partial class NopeWebRequest
    {
        /// <summary>
        /// GETs <paramref name="url"/> and returns the body as text, or the request's error. Creates the request and
        /// disposes it on every path. A cancelled token aborts the request and throws <see cref="OperationCanceledException"/>.
        /// Unity's own exceptions pass through: <see cref="UriFormatException"/> for a URL it cannot parse, and
        /// <see cref="InvalidOperationException"/> for plain <c>http://</c> to another host when the player settings do not
        /// allow HTTP.
        /// </summary>
        public static async Awaitable<Result<string, NopeError>> GetTextAwaitable(string url, CancellationToken cancellationToken = default)
        {
            if (url == null) throw new ArgumentNullException(nameof(url));
            cancellationToken.ThrowIfCancellationRequested();
            using (var request = UnityWebRequest.Get(url))
            {
                await Send(request, cancellationToken);
                return TextOf(request, cancellationToken);
            }
        }

        /// <summary>
        /// GETs <paramref name="url"/> and returns the body as bytes (an empty array for an empty body, never <c>null</c>),
        /// or the request's error. Creates the request and disposes it on every path. A cancelled token aborts the request
        /// and throws <see cref="OperationCanceledException"/>.
        /// Unity's own exceptions pass through: <see cref="UriFormatException"/> for a URL it cannot parse, and
        /// <see cref="InvalidOperationException"/> for plain <c>http://</c> to another host when the player settings do not
        /// allow HTTP.
        /// </summary>
        public static async Awaitable<Result<byte[], NopeError>> GetBytesAwaitable(string url, CancellationToken cancellationToken = default)
        {
            if (url == null) throw new ArgumentNullException(nameof(url));
            cancellationToken.ThrowIfCancellationRequested();
            using (var request = UnityWebRequest.Get(url))
            {
                await Send(request, cancellationToken);
                return BytesOf(request, cancellationToken);
            }
        }

        /// <summary>
        /// Sends a request the caller created and owns, and returns the same request on success (to read its
        /// handler), or its error. Never disposes the request. A cancelled token aborts the request and throws
        /// <see cref="OperationCanceledException"/>. Do not dispose the request while this is pending. Unity's own
        /// <see cref="InvalidOperationException"/> passes through, for example for plain <c>http://</c> to another host when
        /// the player settings do not allow HTTP.
        /// </summary>
        public static async Awaitable<Result<UnityWebRequest, NopeError>> SendAwaitable(UnityWebRequest request, CancellationToken cancellationToken = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            cancellationToken.ThrowIfCancellationRequested();
            await Send(request, cancellationToken);
            return RequestOf(request, cancellationToken);
        }
    }
}
#endif
