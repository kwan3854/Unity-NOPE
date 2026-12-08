#if UNITY_5_3_OR_NEWER && NOPE_UNITASK && NOPE_WEBREQUEST_SUPPORT
using System;
using System.Collections;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.Unity;
using NOPE.TestKit;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.TestTools;

namespace NOPE.Tests.Suite.UnitySmoke
{
    /// <summary>
    /// The request adapters of #147 against Unity's real UnityWebRequest, UniTask flavor: a file:// URL, a refused
    /// loopback port, a loopback server that answers 404 or never, and a download handler that refuses the data.
    /// No test uses the internet. They assert values and outcomes, never timing. Unity only.
    /// </summary>
    [Category("UnityOnly")]
    public sealed class UniTaskWebRequestSmokeTests
    {
        private const string FileText = "NOPE #147 smoke: héllo";

        private string _path;
        private Result<UnityWebRequest, NopeError> _sink;

        [SetUp]
        public void WriteFile()
        {
            _path = Path.Combine(Application.temporaryCachePath, "nope-147-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(_path, FileText);
        }

        [TearDown]
        public void DeleteFile()
        {
            if (File.Exists(_path)) File.Delete(_path);
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator GetText_UniTask_AFileUrl_IsTheFilesText() => UniTask.ToCoroutine(async () =>
        {
            var result = await NopeWebRequest.GetTextUniTask(new Uri(_path).AbsoluteUri);

            Expect.Equal(result, Result<string, NopeError>.Success(FileText));
        });

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator Send_UniTask_AFileUrl_IsTheSameRequest_AndToResultDoesNotAllocate() => UniTask.ToCoroutine(async () =>
        {
            using (var request = UnityWebRequest.Get(new Uri(_path).AbsoluteUri))
            {
                var result = await NopeWebRequest.SendUniTask(request);

                Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? "" : result.Error.ToString());
                Assert.That(result.Value, Is.SameAs(request));
                Assert.That(request.downloadHandler.text, Is.EqualTo(FileText), "the caller's request is not disposed");
                AllocAssert.Zero(() => _sink = request.ToResult(), "ToResult (success)");
            }
        });

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator GetText_UniTask_ARefusedLoopbackPort_IsAConnectionError() => UniTask.ToCoroutine(async () =>
        {
            var result = await NopeWebRequest.GetTextUniTask(LoopbackServer.ClosedPortUrl());

            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.Kind, Is.EqualTo(NopeErrorKind.ConnectionError), result.Error.ToString());
            Assert.That(result.Error.Message, Is.Not.Empty);
        });

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator GetText_UniTask_ALoopbackServerAnswering404_IsAProtocolError() => UniTask.ToCoroutine(async () =>
        {
            using (var server = new LoopbackServer("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"))
            {
                var result = await NopeWebRequest.GetTextUniTask(server.Url);

                Assert.That(result.IsFailure, Is.True);
                Assert.That(result.Error.Kind, Is.EqualTo(NopeErrorKind.ProtocolError), result.Error.ToString());
                Assert.That(result.Error.ResponseCode, Is.EqualTo(404L));
                Assert.That(result.Error.Message, Is.Not.Empty);
            }
        });

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator Send_UniTask_AHandlerThatRefusesTheData_IsADataProcessingError() => UniTask.ToCoroutine(async () =>
        {
            using (var request = new UnityWebRequest(new Uri(_path).AbsoluteUri, UnityWebRequest.kHttpVerbGET, new RefusingHandler(), null))
            {
                var result = await NopeWebRequest.SendUniTask(request);

                Assert.That(result.IsFailure, Is.True);
                Assert.That(result.Error.Kind, Is.EqualTo(NopeErrorKind.DataProcessingError), result.Error.ToString());
            }
        });

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator GetText_UniTask_CanceledInFlightFromABackgroundThread_AbortsOnTheMainThread_AndIsCanceled() => UniTask.ToCoroutine(async () =>
        {
            using (var server = new LoopbackServer(null))
            using (var source = new CancellationTokenSource())
            {
                var task = NopeWebRequest.GetTextUniTask(server.Url, source.Token);
                await UniTask.WaitUntil(() => server.Accepted);

                // CancelAfter and worker threads cancel off the main thread; UnityWebRequest.Abort would throw there.
                var canceller = new Thread(source.Cancel);
                canceller.Start();
                canceller.Join();

                var canceled = false;
                try
                {
                    await task;
                }
                catch (OperationCanceledException e)
                {
                    canceled = true;
                    Assert.That(e.CancellationToken, Is.EqualTo(source.Token));
                }

                Assert.That(canceled, Is.True, "a cancellation is never a failure value");
            }
        });

        /// <summary>A download handler that refuses the first data it receives.</summary>
        private sealed class RefusingHandler : DownloadHandlerScript
        {
            public RefusingHandler()
                : base(new byte[256])
            {
            }

            protected override bool ReceiveData(byte[] data, int dataLength) => false;
        }
    }
}
#endif
