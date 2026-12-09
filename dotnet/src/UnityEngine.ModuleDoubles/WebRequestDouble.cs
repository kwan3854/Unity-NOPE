// The test side of the UnityWebRequest double: what was created and sent, and how each request ends.
// Not part of Unity. Reset() before each test; the state is per thread, like the test that drives it.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.Networking;

namespace NOPE.ModuleDoubles
{
    public static class WebRequestDouble
    {
        [ThreadStatic]
        private static List<UnityWebRequest> s_created;

        [ThreadStatic]
        private static List<UnityWebRequest> s_sent;

        [ThreadStatic]
        private static Action<UnityWebRequest> s_onSend;

        [ThreadStatic]
        private static bool s_abortCompletesAtOnce;

        [ThreadStatic]
        private static bool s_notRecording;

        [ThreadStatic]
        private static UnityWebRequest s_lastSent;

        /// <summary>Every request created since <see cref="Reset"/>, in order.</summary>
        public static IReadOnlyList<UnityWebRequest> CreatedRequests => s_created ??= new List<UnityWebRequest>();

        /// <summary>Every request sent since <see cref="Reset"/>, in order.</summary>
        public static IReadOnlyList<UnityWebRequest> SentRequests => s_sent ??= new List<UnityWebRequest>();

        /// <summary>The request sent last; throws when none was sent.</summary>
        public static UnityWebRequest LastSent => s_lastSent ?? throw new InvalidOperationException("No request was sent.");

        /// <summary>
        /// Whether <see cref="CreatedRequests"/> and <see cref="SentRequests"/> grow (default true). Allocation tests turn
        /// it off, so that the lists' growth is not counted; <see cref="LastSent"/> is kept either way.
        /// </summary>
        public static bool Recording
        {
            get => !s_notRecording;
            set => s_notRecording = !value;
        }

        /// <summary>Called inside SendWebRequest, after the operation exists: completing the request here completes it before SendWebRequest returns.</summary>
        public static Action<UnityWebRequest> OnSend
        {
            get => s_onSend;
            set => s_onSend = value;
        }

        /// <summary>When true, Abort ends a request in flight at once (inside Abort); when false (default), only <see cref="CompleteAborted"/> ends it.</summary>
        public static bool AbortCompletesAtOnce
        {
            get => s_abortCompletesAtOnce;
            set => s_abortCompletesAtOnce = value;
        }

        public static void Reset()
        {
            s_created = null;
            s_sent = null;
            s_onSend = null;
            s_abortCompletesAtOnce = false;
            s_notRecording = false;
            s_lastSent = null;
        }

        /// <summary>Ends the request with Success, the status code and the body (UTF-8).</summary>
        public static void Succeed(UnityWebRequest request, string body, long responseCode = 200)
        {
            request.Finish(UnityWebRequest.Result.Success, null, responseCode, Encoding.UTF8.GetBytes(body));
        }

        /// <summary>Ends the request with Success, the status code and the body.</summary>
        public static void Succeed(UnityWebRequest request, byte[] body, long responseCode = 200)
        {
            request.Finish(UnityWebRequest.Result.Success, null, responseCode, body);
        }

        /// <summary>Ends the request with a failure result, Unity's error text and the status code.</summary>
        public static void Fail(UnityWebRequest request, UnityWebRequest.Result result, string error, long responseCode = 0)
        {
            if (result == UnityWebRequest.Result.Success || result == UnityWebRequest.Result.InProgress)
            {
                throw new ArgumentException("Use Succeed for a success; InProgress is not an end.", nameof(result));
            }

            request.Finish(result, error, responseCode, null);
        }

        /// <summary>Ends a request that was aborted while in flight, as Unity does after Abort.</summary>
        public static void CompleteAborted(UnityWebRequest request)
        {
            if (request.AbortCalls == 0) throw new InvalidOperationException("The request was not aborted.");
            request.Finish(UnityWebRequest.Result.ConnectionError, "Request aborted", 0, null);
        }

        public static bool IsDisposed(UnityWebRequest request) => request.IsDisposed;

        public static int AbortCalls(UnityWebRequest request) => request.AbortCalls;

        /// <summary>The number of handlers waiting for the request's `completed` event.</summary>
        public static int CompletionHandlers(UnityWebRequest request)
        {
            return request.Operation == null ? 0 : request.Operation.HandlerCount;
        }

        internal static void Created(UnityWebRequest request)
        {
            if (!s_notRecording) (s_created ??= new List<UnityWebRequest>()).Add(request);
        }

        internal static void Sent(UnityWebRequest request)
        {
            s_lastSent = request;
            if (!s_notRecording) (s_sent ??= new List<UnityWebRequest>()).Add(request);
            s_onSend?.Invoke(request);
        }
    }
}
