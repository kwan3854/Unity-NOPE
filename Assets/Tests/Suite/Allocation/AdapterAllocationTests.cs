using System;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_JSONSERIALIZE_SUPPORT
using UnityEngine;
#endif
#if NOPE_WEBREQUEST_SUPPORT
using UnityEngine.Networking;
#endif
#if NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK && !UNITY_5_3_OR_NEWER
using Cysharp.Threading.Tasks;
#endif
#if !UNITY_5_3_OR_NEWER && (NOPE_WEBREQUEST_SUPPORT || NOPE_JSONSERIALIZE_SUPPORT)
using NOPE.ModuleDoubles;
#endif

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The Unity adapters (#147) on their success path: no allocation the adapter could avoid (#145 rule 4,
    /// docs/design/09-unity-adapters.md, section 9.6). Where Unity allocates (the request, its body, what JsonUtility
    /// creates), the adapter must allocate exactly what the raw calls allocate; .NET measures that to the byte.
    /// </summary>
    public sealed class AdapterAllocationTests
    {
        private static readonly NopeError Offline = new NopeError(NopeErrorKind.ConnectionError, "offline");
        private static readonly Result<int, NopeError> Failed = Result<int, NopeError>.Failure(Offline);

        private bool _boolSink;

        [Test]
        public void NopeError_ResultEquality_DoesNotAllocate()
        {
            // IEquatable<NopeError>: Result.Equals compares the errors without boxing them.
            var other = Result<int, NopeError>.Failure(new NopeError(NopeErrorKind.ConnectionError, "offline"));
            AllocAssert.Zero(() => _boolSink = Failed == other, "Result<int, NopeError> ==");
            AllocAssert.Zero(() => _boolSink = Offline == new NopeError(NopeErrorKind.ConnectionError, "offline"), "NopeError ==");
        }

#if NOPE_JSONSERIALIZE_SUPPORT
        private const string LevelJson = "{\"level\":5,\"score\":12}";

        private readonly Counters _counters = new Counters();
        private Result<Counters, NopeError> _countersSink;

        [Serializable]
        public sealed class Counters
        {
            public int level;
            public int score;
        }

#if UNITY_5_3_OR_NEWER
        [Test]
        [Category("UnityOnly")]
        public void FromJsonOverwrite_Unity_IntFields_DoesNotAllocate()
        {
            // Precondition: Unity's JsonUtility itself writes int fields without managed allocation.
            AllocAssert.Zero(() => JsonUtility.FromJsonOverwrite(LevelJson, _counters), "JsonUtility.FromJsonOverwrite (int fields)");
            AllocAssert.Zero(() => _countersSink = NopeJson.FromJsonOverwrite(LevelJson, _counters), "NopeJson.FromJsonOverwrite (int fields)");
            Assert.That(_countersSink.Value.level, Is.EqualTo(5));
        }
#else
        [SetUp]
        public void ResetDoubles()
        {
            JsonDouble.Reset();
#if NOPE_WEBREQUEST_SUPPORT
            WebRequestDouble.Reset();
#endif
        }

        [Test]
        [Category("DotnetOnly")]
        public void FromJson_CoreClr_AllocatesWhatJsonUtilityAllocates()
        {
            object raw = null;
            var rawBytes = AllocAssert.BytesPerCall(() => raw = JsonUtility.FromJson(LevelJson, typeof(Counters)));
            var adapterBytes = AllocAssert.BytesPerCall(() => _countersSink = NopeJson.FromJson<Counters>(LevelJson));

            Assert.That(raw, Is.Not.Null);
            Assert.That(rawBytes, Is.GreaterThan(0L), "precondition: the double allocates, so equality means something");
            Assert.That(adapterBytes, Is.EqualTo(rawBytes), "NopeJson.FromJson adds no allocation of its own");
        }

        [Test]
        [Category("DotnetOnly")]
        public void FromJsonOverwrite_CoreClr_AllocatesWhatJsonUtilityAllocates()
        {
            var rawBytes = AllocAssert.BytesPerCall(() => JsonUtility.FromJsonOverwrite(LevelJson, _counters));
            var adapterBytes = AllocAssert.BytesPerCall(() => _countersSink = NopeJson.FromJsonOverwrite(LevelJson, _counters));

            Assert.That(rawBytes, Is.GreaterThan(0L), "precondition: the double allocates, so equality means something");
            Assert.That(adapterBytes, Is.EqualTo(rawBytes), "NopeJson.FromJsonOverwrite adds no allocation of its own");
        }
#endif
#endif

#if NOPE_WEBREQUEST_SUPPORT && !UNITY_5_3_OR_NEWER
        private const string Url = "http://127.0.0.1:9/nope";

        private Result<UnityWebRequest, NopeError> _requestSink;

        [Test]
        [Category("DotnetOnly")]
        public void ToResult_CoreClr_DoesNotAllocate()
        {
            using (var succeeded = UnityWebRequest.Get(Url))
            using (var failed = UnityWebRequest.Get(Url))
            {
                succeeded.SendWebRequest();
                WebRequestDouble.Succeed(succeeded, "body");
                failed.SendWebRequest();
                WebRequestDouble.Fail(failed, UnityWebRequest.Result.ProtocolError, "HTTP/1.1 404 Not Found", 404);

                AllocAssert.Zero(() => _requestSink = succeeded.ToResult(), "ToResult (success)");
                AllocAssert.Zero(() => _requestSink = failed.ToResult(), "ToResult (failure; Unity allocates when error is read, the double does not)");
            }
        }

#if NOPE_UNITASK
        private string _textSink;
        private Result<string, NopeError> _textResultSink;

        [Test]
        [Category("DotnetOnly")]
        public void GetText_UniTask_CoreClr_AllocatesWhatTheRawCallsAllocate()
        {
            // The UniTask state machine and the bridge to AsyncOperation.completed are pooled after the warm-up; what
            // is left is Unity's: the request, its handler, the operation and the body.
            AllocAssert.RequireOptimizedCode(147);
            WebRequestDouble.Recording = false;

            var rawBytes = AllocAssert.BytesPerCall(() =>
            {
                var request = UnityWebRequest.Get(Url);
                request.SendWebRequest();
                WebRequestDouble.Succeed(request, "body");
                _textSink = request.downloadHandler.text;
                request.Dispose();
            });
            var adapterBytes = AllocAssert.BytesPerCall(() =>
            {
                var task = NopeWebRequest.GetTextUniTask(Url);
                WebRequestDouble.Succeed(WebRequestDouble.LastSent, "body");
                _textResultSink = task.GetAwaiter().GetResult();
            });

            Assert.That(_textResultSink, Is.EqualTo(Result<string, NopeError>.Success("body")));
            Assert.That(adapterBytes, Is.EqualTo(rawBytes), "GetTextUniTask adds no allocation of its own (a pending request)");
        }

        [Test]
        [Category("DotnetOnly")]
        public void Send_UniTask_CoreClr_AllocatesWhatTheRawCallsAllocate()
        {
            AllocAssert.RequireOptimizedCode(147);
            WebRequestDouble.Recording = false;

            var rawBytes = AllocAssert.BytesPerCall(() =>
            {
                var request = UnityWebRequest.Get(Url);
                request.SendWebRequest();
                WebRequestDouble.Succeed(request, "body");
                _requestSink = Result<UnityWebRequest, NopeError>.Success(request);
                request.Dispose();
            });
            var adapterBytes = AllocAssert.BytesPerCall(() =>
            {
                var request = UnityWebRequest.Get(Url);
                UniTask<Result<UnityWebRequest, NopeError>> task = NopeWebRequest.SendUniTask(request);
                WebRequestDouble.Succeed(request, "body");
                _requestSink = task.GetAwaiter().GetResult();
                request.Dispose();
            });

            Assert.That(adapterBytes, Is.EqualTo(rawBytes), "SendUniTask adds no allocation of its own (a pending request)");
        }
#endif
#endif
    }
}
