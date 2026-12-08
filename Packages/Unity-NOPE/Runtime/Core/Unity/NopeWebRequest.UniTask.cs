#if NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;
using UnityEngine.Networking;

namespace NOPE.Runtime.Unity
{
    public static partial class NopeWebRequest
    {
        /// <summary>
        /// GETs <paramref name="url"/> and returns the body as text, or the request's error. Creates the request and
        /// disposes it on every path. A cancelled token aborts the request and throws <see cref="OperationCanceledException"/>.
        /// </summary>
        public static async UniTask<Result<string, NopeError>> GetTextUniTask(string url, CancellationToken cancellationToken = default)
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
        /// GETs <paramref name="url"/> and returns the body as bytes, or the request's error. Creates the request and
        /// disposes it on every path. A cancelled token aborts the request and throws <see cref="OperationCanceledException"/>.
        /// </summary>
        public static async UniTask<Result<byte[], NopeError>> GetBytesUniTask(string url, CancellationToken cancellationToken = default)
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
        /// <see cref="OperationCanceledException"/>. Do not dispose the request while this is pending.
        /// </summary>
        public static async UniTask<Result<UnityWebRequest, NopeError>> SendUniTask(UnityWebRequest request, CancellationToken cancellationToken = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            cancellationToken.ThrowIfCancellationRequested();
            await Send(request, cancellationToken);
            return RequestOf(request, cancellationToken);
        }
    }
}
#endif
