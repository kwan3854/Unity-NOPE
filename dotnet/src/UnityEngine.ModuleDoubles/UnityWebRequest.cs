// Behavioral test double of UnityEngine.Networking.UnityWebRequest, UnityWebRequestAsyncOperation,
// DownloadHandler and DownloadHandlerBuffer, as far as the Unity adapters use them. It models:
//   * result is InProgress until the request completes; error and responseCode describe the outcome,
//   * SendWebRequest once: a second call throws InvalidOperationException, as in Unity,
//   * Abort on a request in flight ends it as a ConnectionError "Request aborted" (at once, or when the test
//     says so: WebRequestDouble.AbortCompletesAtOnce); Abort on a finished request does nothing,
//   * Dispose also disposes the download handler; using a disposed request throws ObjectDisposedException
//     (Unity fails on its released native object), which turns a use-after-dispose into a test failure,
//   * DownloadHandler.data returns a new array and DownloadHandler.text a new string on every read, as Unity does,
//   * when no byte arrived (an empty body), DownloadHandler.data is null and DownloadHandler.text is "", as in Unity.
// Nothing is sent anywhere: a test completes each request through NOPE.ModuleDoubles.WebRequestDouble.
using System;
using System.Text;
using NOPE.ModuleDoubles;

namespace UnityEngine.Networking
{
    public class UnityWebRequestAsyncOperation : AsyncOperation
    {
        internal UnityWebRequestAsyncOperation(UnityWebRequest webRequest)
        {
            this.webRequest = webRequest;
        }

        public UnityWebRequest webRequest { get; }
    }

    public class UnityWebRequest : IDisposable
    {
        public const string kHttpVerbGET = "GET";

        private Result _result;
        private string _error;
        private long _responseCode;
        private DownloadHandler _downloadHandler;

        public UnityWebRequest(string url, string method)
        {
            this.url = url;
            this.method = method;
            WebRequestDouble.Created(this);
        }

        public enum Result
        {
            InProgress,
            Success,
            ConnectionError,
            ProtocolError,
            DataProcessingError,
        }

        public string url { get; }

        public string method { get; }

        public Result result => Alive()._result;

        public string error => Alive()._error;

        public long responseCode => Alive()._responseCode;

        public bool isDone => Alive().Operation != null && Operation.isDone;

        public DownloadHandler downloadHandler
        {
            get => Alive()._downloadHandler;
            set => Alive()._downloadHandler = value;
        }

        internal UnityWebRequestAsyncOperation Operation { get; private set; }

        internal bool IsDisposed { get; private set; }

        internal int AbortCalls { get; private set; }

        public static UnityWebRequest Get(string uri)
        {
            return new UnityWebRequest(uri, kHttpVerbGET) { downloadHandler = new DownloadHandlerBuffer() };
        }

        public UnityWebRequestAsyncOperation SendWebRequest()
        {
            Alive();
            if (Operation != null) throw new InvalidOperationException("UnityWebRequest has already been sent; cannot begin sending the request again");
            Operation = new UnityWebRequestAsyncOperation(this);
            WebRequestDouble.Sent(this);
            return Operation;
        }

        public void Abort()
        {
            Alive();
            AbortCalls++;
            if (Operation == null || Operation.isDone) return;
            if (WebRequestDouble.AbortCompletesAtOnce) Finish(Result.ConnectionError, "Request aborted", 0, null);
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            _downloadHandler?.Dispose();
        }

        internal void Finish(Result outcome, string errorText, long code, byte[] body)
        {
            Alive();
            if (Operation == null) throw new InvalidOperationException("The double completes only a request that was sent.");
            _result = outcome;
            _error = errorText;
            _responseCode = code;
            if (body != null && _downloadHandler != null) _downloadHandler.Receive(body);
            Operation.Complete();
        }

        private UnityWebRequest Alive()
        {
            if (IsDisposed) throw new ObjectDisposedException(nameof(UnityWebRequest), "The UnityWebRequest was used after Dispose.");
            return this;
        }
    }

    public class DownloadHandler : IDisposable
    {
        private byte[] _body = Array.Empty<byte>();

        public bool isDisposed { get; private set; }

        public byte[] data
        {
            get
            {
                Alive();
                return _body.Length == 0 ? null : (byte[])_body.Clone();
            }
        }

        public string text
        {
            get
            {
                Alive();
                return Encoding.UTF8.GetString(_body);
            }
        }

        public void Dispose()
        {
            isDisposed = true;
        }

        internal void Receive(byte[] body)
        {
            _body = (byte[])body.Clone();
        }

        private void Alive()
        {
            if (isDisposed) throw new ObjectDisposedException(nameof(DownloadHandler), "The DownloadHandler was used after Dispose.");
        }
    }

    public sealed class DownloadHandlerBuffer : DownloadHandler
    {
    }
}
