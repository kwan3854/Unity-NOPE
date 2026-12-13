#nullable enable

#if NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Unity/NopeWebRequest.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Unity/NopeWebRequest.template
using UnityEngine;
#endif

#if NOPE_WEBREQUEST_SUPPORT
using System;
using System.Runtime.CompilerServices;
using System.Threading;
using NOPE.Runtime.Core.Result;
using UnityEngine.Networking;

// The UniTask and Awaitable methods (GetText, GetBytes, Send) are generated at the end of the file (#206).
namespace NOPE.Runtime.UnityKit
{
    /// <summary>
    /// <c>UnityWebRequest</c> with the failures as values: <see cref="NopeErrorKind.ConnectionError"/>,
    /// <see cref="NopeErrorKind.ProtocolError"/> and <see cref="NopeErrorKind.DataProcessingError"/>.
    /// Cancellation is never a failure value: it throws <see cref="OperationCanceledException"/>.
    /// </summary>
    public static partial class NopeWebRequest
    {
        /// <summary>
        /// The outcome of a finished request: the same request on success, otherwise its error with
        /// <c>UnityWebRequest.error</c> as the message and <c>responseCode</c>. Does not dispose the request.
        /// A request that has not finished (or was never sent) is a bug: <see cref="InvalidOperationException"/>.
        /// </summary>
        public static Result<UnityWebRequest, NopeError> ToResult(this UnityWebRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            switch (request.result)
            {
                case UnityWebRequest.Result.Success:
                    return Result<UnityWebRequest, NopeError>.Success(request);
                case UnityWebRequest.Result.InProgress:
                    throw new InvalidOperationException("The request has not finished: send it and wait until it is done before calling ToResult.");
                case UnityWebRequest.Result.ProtocolError:
                    return Result<UnityWebRequest, NopeError>.Failure(new NopeError(NopeErrorKind.ProtocolError, request.error, request.responseCode));
                case UnityWebRequest.Result.DataProcessingError:
                    return Result<UnityWebRequest, NopeError>.Failure(new NopeError(NopeErrorKind.DataProcessingError, request.error, request.responseCode));
                default:
                    // ConnectionError, and any value a later Unity adds: the request did not produce a response.
                    return Result<UnityWebRequest, NopeError>.Failure(new NopeError(NopeErrorKind.ConnectionError, request.error, request.responseCode));
            }
        }

        /// <summary>Sends the request and returns what the asynchronous methods await: the end of the operation, or of its abort.</summary>
        internal static RequestCompletion Send(UnityWebRequest request, CancellationToken cancellationToken)
        {
            return new RequestCompletion(request, request.SendWebRequest(), cancellationToken);
        }

        /// <summary>The body text of a request that has completed, unless the token was cancelled meanwhile (cancellation wins).</summary>
        internal static Result<string, NopeError> TextOf(UnityWebRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = request.ToResult();
            return result.IsSuccess
                ? Result<string, NopeError>.Success(request.downloadHandler.text)
                : Result<string, NopeError>.Failure(result.Error);
        }

        /// <summary>
        /// The body bytes of a request that has completed, unless the token was cancelled meanwhile (cancellation wins).
        /// An empty body is an empty array, never <c>null</c>: Unity's <c>downloadHandler.data</c> is <c>null</c> when no
        /// byte arrived (a 204, a 304, a 200 with no body, an empty file).
        /// </summary>
        internal static Result<byte[], NopeError> BytesOf(UnityWebRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = request.ToResult();
            return result.IsSuccess
                ? Result<byte[], NopeError>.Success(request.downloadHandler.data ?? Array.Empty<byte>())
                : Result<byte[], NopeError>.Failure(result.Error);
        }

        /// <summary>The request itself, unless the token was cancelled meanwhile (cancellation wins).</summary>
        internal static Result<UnityWebRequest, NopeError> RequestOf(UnityWebRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return request.ToResult();
        }
    }

    /// <summary>
    /// Awaits the end of a <c>UnityWebRequestAsyncOperation</c> in either flavor, without UniTask's
    /// <c>UnityWebRequest</c> integration or <c>Awaitable.FromAsyncOperation</c>. While it waits, a cancellation
    /// of the token aborts the request; the wait still ends only when Unity completes the operation.
    /// </summary>
    internal readonly struct RequestCompletion
    {
        private readonly UnityWebRequest _request;
        private readonly UnityWebRequestAsyncOperation _operation;
        private readonly CancellationToken _cancellationToken;

        public RequestCompletion(UnityWebRequest request, UnityWebRequestAsyncOperation operation, CancellationToken cancellationToken)
        {
            _request = request;
            _operation = operation;
            _cancellationToken = cancellationToken;
        }

        public Awaiter GetAwaiter() => new Awaiter(this);

        internal readonly struct Awaiter : ICriticalNotifyCompletion
        {
            private readonly RequestCompletion _completion;

            public Awaiter(RequestCompletion completion)
            {
                _completion = completion;
            }

            public bool IsCompleted => _completion._operation.isDone;

            public void GetResult()
            {
            }

            public void OnCompleted(Action continuation) => UnsafeOnCompleted(continuation);

            public void UnsafeOnCompleted(Action continuation)
            {
                RequestBridge.Wait(_completion._request, _completion._operation, continuation, _completion._cancellationToken);
            }
        }
    }

    /// <summary>
    /// Connects <c>AsyncOperation.completed</c> (and a cancellation) to a continuation. Pooled per thread, so a
    /// request costs no allocation of its own here; Unity raises <c>completed</c> on the main thread, where the
    /// operation was started, so a bridge returns to the pool it came from.
    /// </summary>
    internal sealed class RequestBridge
    {
        private static readonly Action<object?> OnCanceledCallback = OnCanceled;
        private static readonly SendOrPostCallback OnPostedAbortCallback = OnPostedAbort;

        [ThreadStatic]
        private static RequestBridge? s_pool;

        private readonly Action<UnityEngine.AsyncOperation> _onCompleted;
        private RequestBridge? _next;
        private Action? _continuation;
        private UnityWebRequest? _request;
        private SynchronizationContext? _context;
        private CancellationTokenRegistration _registration;

        // Changes each time the bridge is returned, so that an abort posted for an earlier request does nothing.
        private int _version;

        private RequestBridge()
        {
            _onCompleted = OnCompleted;
        }

        public static void Wait(UnityWebRequest request, UnityEngine.AsyncOperation operation, Action continuation, CancellationToken cancellationToken)
        {
            var bridge = s_pool;
            if (bridge == null)
            {
                bridge = new RequestBridge();
            }
            else
            {
                s_pool = bridge._next;
                bridge._next = null;
            }

            bridge._continuation = continuation;
            bridge._request = request;
            if (cancellationToken.CanBeCanceled)
            {
                // Registered before the operation completes the bridge: `completed` may be raised at once.
                bridge._context = SynchronizationContext.Current;
                bridge._registration = cancellationToken.Register(OnCanceledCallback, bridge);
            }

            // Unity invokes a handler added after the operation is done at once, and raises `completed` once.
            operation.completed += bridge._onCompleted;
        }

        private void OnCompleted(UnityEngine.AsyncOperation operation)
        {
            // Waits for a cancellation callback running on another thread; afterwards none runs for this request.
            _registration.Dispose();
            var continuation = _continuation;
            _continuation = null;
            _request = null;
            _context = null;
            _registration = default;
            unchecked
            {
                _version++;
            }

            _next = s_pool;
            s_pool = this;
            continuation!();
        }

        private static void OnCanceled(object? state)
        {
            var bridge = (RequestBridge)state!;
            var context = bridge._context;
            if (context == null || context == SynchronizationContext.Current)
            {
                // Read before the abort: Unity may complete the operation inside Abort, which returns the bridge.
                var request = bridge._request;
                request!.Abort();
            }
            else
            {
                // UnityWebRequest is a main-thread API; a token is often cancelled elsewhere (CancelAfter, a worker thread).
                context.Post(OnPostedAbortCallback, new PostedAbort(bridge, bridge._version));
            }
        }

        private static void OnPostedAbort(object? state)
        {
            var posted = (PostedAbort)state!;
            var bridge = posted.Bridge;
            if (bridge._version != posted.Version) return; // that request completed before the post arrived
            var request = bridge._request;
            request!.Abort();
        }

        private sealed class PostedAbort
        {
            public PostedAbort(RequestBridge bridge, int version)
            {
                Bridge = bridge;
                Version = version;
            }

            public RequestBridge Bridge { get; }

            public int Version { get; }
        }
    }
}
#endif

#if NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Unity/NopeWebRequest.template#Requests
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
        /// GETs <paramref name="url"/> and returns the body as bytes (an empty array for an empty body, never <c>null</c>),
        /// or the request's error. Creates the request and disposes it on every path. A cancelled token aborts the request
        /// and throws <see cref="OperationCanceledException"/>.
        /// Unity's own exceptions pass through: <see cref="UriFormatException"/> for a URL it cannot parse, and
        /// <see cref="InvalidOperationException"/> for plain <c>http://</c> to another host when the player settings do not
        /// allow HTTP.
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
        /// <see cref="OperationCanceledException"/>. Do not dispose the request while this is pending. Unity's own
        /// <see cref="InvalidOperationException"/> passes through, for example for plain <c>http://</c> to another host when
        /// the player settings do not allow HTTP.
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

#if NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Unity/NopeWebRequest.template#Requests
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
