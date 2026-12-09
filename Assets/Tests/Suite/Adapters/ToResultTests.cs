#if NOPE_WEBREQUEST_SUPPORT
using System;
using NOPE.Runtime.UnityKit;
using NUnit.Framework;
using UnityEngine.Networking;
#if !UNITY_5_3_OR_NEWER
using NOPE.ModuleDoubles;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
#endif

namespace NOPE.Tests.Suite.Adapters
{
    /// <summary>
    /// NopeWebRequest.ToResult (#147): docs/testing/behavior-contract.md, section 12. A request that ends needs a
    /// server, so the outcomes run on .NET against the double; Unity's own outcomes are in Suite/UnitySmoke.
    /// </summary>
    public sealed class ToResultTests
    {
        private const string Url = "http://127.0.0.1:9/nope";

#if !UNITY_5_3_OR_NEWER
        [SetUp]
        public void ResetDouble() => WebRequestDouble.Reset();

        [TearDown]
        public void ResetDoubleAfter() => WebRequestDouble.Reset();
#endif

        [Test]
        public void ToResult_NullRequest_Throws()
        {
            var error = Assert.Throws<ArgumentNullException>(() => NopeWebRequest.ToResult(null));
            Assert.That(error.ParamName, Is.EqualTo("request"));
        }

        [Test]
        public void ToResult_ARequestThatWasNotSent_Throws()
        {
            // A bug, not a failure value: the request has no outcome yet.
            using (var request = UnityWebRequest.Get(Url))
            {
                Assert.Throws<InvalidOperationException>(() => request.ToResult());
            }
        }

#if !UNITY_5_3_OR_NEWER
        [Test]
        [Category("DotnetOnly")]
        public void ToResult_ARequestInFlight_Throws()
        {
            using (var request = UnityWebRequest.Get(Url))
            {
                request.SendWebRequest();
                var error = Assert.Throws<InvalidOperationException>(() => request.ToResult());
                Assert.That(error.Message, Does.Contain("has not finished"));
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void ToResult_Success_IsTheSameRequest_NotDisposed()
        {
            using (var request = UnityWebRequest.Get(Url))
            {
                request.SendWebRequest();
                WebRequestDouble.Succeed(request, "body");

                var result = request.ToResult();

                Assert.That(result.IsSuccess, Is.True);
                Assert.That(result.Value, Is.SameAs(request));
                Assert.That(WebRequestDouble.IsDisposed(request), Is.False);
            }
        }

        [TestCase(UnityWebRequest.Result.ConnectionError, "Cannot connect to destination host", 0L, NopeErrorKind.ConnectionError)]
        [TestCase(UnityWebRequest.Result.ProtocolError, "HTTP/1.1 404 Not Found", 404L, NopeErrorKind.ProtocolError)]
        [TestCase(UnityWebRequest.Result.DataProcessingError, "Data Processing Error, see Download Handler error", 200L, NopeErrorKind.DataProcessingError)]
        [TestCase((UnityWebRequest.Result)99, "a result a later Unity adds", 0L, NopeErrorKind.ConnectionError)]
        [Category("DotnetOnly")]
        public void ToResult_AFailedRequest_IsItsError_NotDisposed(UnityWebRequest.Result outcome, string error, long responseCode, NopeErrorKind kind)
        {
            using (var request = UnityWebRequest.Get(Url))
            {
                request.SendWebRequest();
                WebRequestDouble.Fail(request, outcome, error, responseCode);

                Expect.Equal(request.ToResult(), Result<UnityWebRequest, NopeError>.Failure(new NopeError(kind, error, responseCode)));
                Assert.That(WebRequestDouble.IsDisposed(request), Is.False);
            }
        }
#endif
    }
}
#endif
