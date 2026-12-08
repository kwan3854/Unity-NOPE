// NOPE 2.0 synthesis prototype (#121): Unity's failable operations returned as values.
// Built on UnityEngine.Awaitable, which every supported Unity version has (minimum 6000.0), so this assembly needs no
// third-party package. `await` on an Awaitable also works inside `async UniTask` methods.
//
// Rules every adapter follows:
//  - an expected failure is a Result failure with a kind, a stable code and the caller's file and line;
//  - cancellation is not a failure: it leaves as OperationCanceledException, and the request is aborted
//    (Awaitable.FromAsyncOperation ignores a token cancelled after the call: research A, A2.4);
//  - a bug (null argument, wrong thread) stays an exception.
#nullable enable
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

namespace NOPE.Unity
{
    public static class Http
    {
        /// <summary>GET as text. Offline, DNS and TLS failures are <see cref="ErrorKind.Unavailable"/>; 4xx and 5xx carry the status.</summary>
        public static async Awaitable<Result<string, Error>> GetText(string url, CancellationToken cancellationToken = default,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            if (url == null) throw new ArgumentNullException(nameof(url));
            cancellationToken.ThrowIfCancellationRequested();

            using (var request = UnityWebRequest.Get(url))
            {
                var operation = request.SendWebRequest();
                using (cancellationToken.Register(AbortRequest, request))
                {
                    await Awaitable.FromAsyncOperation(operation);
                }

                cancellationToken.ThrowIfCancellationRequested();

                switch (request.result)
                {
                    case UnityWebRequest.Result.Success:
                        return request.downloadHandler.text;
                    case UnityWebRequest.Result.ProtocolError:
                        return Error.New("http.status." + request.responseCode, request.error, KindOfStatus(request.responseCode), file, line);
                    case UnityWebRequest.Result.DataProcessingError:
                        return Error.New("http.data", request.error, ErrorKind.Corrupt, file, line);
                    default:
                        return Error.New("http.connection", request.error, ErrorKind.Unavailable, file, line);
                }
            }
        }

        private static readonly Action<object> AbortRequest = state => ((UnityWebRequest)state).Abort();

        private static ErrorKind KindOfStatus(long status)
        {
            if (status == 404 || status == 410) return ErrorKind.NotFound;
            if (status == 401 || status == 403) return ErrorKind.Denied;
            if (status == 408 || status == 504) return ErrorKind.Timeout;
            if (status == 409) return ErrorKind.Conflict;
            return status >= 500 ? ErrorKind.Unavailable : ErrorKind.Invalid;
        }
    }

    public static class Json
    {
        /// <summary>
        /// <c>JsonUtility.FromJson</c> with its silent cases turned into failures: an empty string, a non-object and a
        /// syntax error. JsonUtility cannot report a missing or ill-typed member (research A, A2.3), so that
        /// validation stays the caller's.
        /// </summary>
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
                return value;
            }
            catch (ArgumentException e)
            {
                return Error.New("json.syntax", e.Message, ErrorKind.Corrupt, file, line);
            }
        }
    }

    public static class Assets
    {
        /// <summary><c>Resources.LoadAsync</c>: a missing asset is <see cref="ErrorKind.NotFound"/>, not a null to forget.</summary>
        public static async Awaitable<Result<T, Error>> Load<T>(string path, CancellationToken cancellationToken = default,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) where T : UnityEngine.Object
        {
            cancellationToken.ThrowIfCancellationRequested();
            ResourceRequest request = Resources.LoadAsync<T>(path);
            await Awaitable.FromAsyncOperation(request);
            cancellationToken.ThrowIfCancellationRequested();
            var asset = request.asset as T;
            if (asset == null)
                return Error.New("asset.not_found", path, ErrorKind.NotFound, file, line);
            return asset;
        }
    }

    public static class SaveFiles
    {
        /// <summary>A missing file is a failure the caller can tell from a damaged one; it is not "a new player" by accident (pain P10).</summary>
        public static Result<string, Error> ReadText(string path,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            try
            {
                return File.ReadAllText(path);
            }
            catch (FileNotFoundException)
            {
                return Error.New("save.not_found", path, ErrorKind.NotFound, file, line);
            }
            catch (DirectoryNotFoundException)
            {
                return Error.New("save.not_found", path, ErrorKind.NotFound, file, line);
            }
            catch (UnauthorizedAccessException e)
            {
                return Error.New("save.denied", e.Message, ErrorKind.Denied, file, line);
            }
            catch (IOException e)
            {
                return Error.New("save.io", e.Message, ErrorKind.Unavailable, file, line);
            }
        }

        public static Result<Unit, Error> WriteText(string path, string contents,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            try
            {
                string temp = path + ".tmp";
                File.WriteAllText(temp, contents);
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                return Unit.Value;
            }
            catch (UnauthorizedAccessException e)
            {
                return Error.New("save.denied", e.Message, ErrorKind.Denied, file, line);
            }
            catch (IOException e)
            {
                return Error.New("save.io", e.Message, ErrorKind.Unavailable, file, line);
            }
        }
    }

    public static class ErrorLog
    {
        /// <summary>
        /// Logs a failure so that a Console double-click opens the caller, not this file: every library frame between the
        /// caller and Debug.LogError carries [HideInCallstack] (research A, A2.6). The message carries the creation site.
        /// </summary>
        [HideInCallstack]
        public static void Report(in Error error, UnityEngine.Object? context = null)
        {
            Debug.LogError(error.ToString(), context);
        }
    }
}
