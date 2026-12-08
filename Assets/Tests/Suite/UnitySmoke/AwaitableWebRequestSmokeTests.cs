#if UNITY_5_3_OR_NEWER && NOPE_AWAITABLE && NOPE_WEBREQUEST_SUPPORT
using System;
using System.Collections;
using System.IO;
using System.Threading;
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
    /// The request adapters of #147 against Unity's real UnityWebRequest, Awaitable flavor: the same cases as
    /// UniTaskWebRequestSmokeTests. No test uses the internet. They assert values and outcomes, never timing. Unity only.
    /// </summary>
    [Category("UnityOnly")]
    public sealed class AwaitableWebRequestSmokeTests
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
        public IEnumerator GetText_Awaitable_AFileUrl_IsTheFilesText()
        {
            return Run(FileTextBody());
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator Send_Awaitable_AFileUrl_IsTheSameRequest_AndToResultDoesNotAllocate()
        {
            return Run(FileSendBody());
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator GetText_Awaitable_ARefusedLoopbackPort_IsAConnectionError()
        {
            return Run(RefusedBody());
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator GetText_Awaitable_ALoopbackServerAnswering404_IsAProtocolError()
        {
            return Run(NotFoundBody());
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator Send_Awaitable_AHandlerThatRefusesTheData_IsADataProcessingError()
        {
            return Run(RefusingHandlerBody());
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator GetText_Awaitable_CanceledInFlightFromABackgroundThread_AbortsOnTheMainThread_AndIsCanceled()
        {
            return Run(CanceledBody());
        }

        private async Awaitable FileTextBody()
        {
            var result = await NopeWebRequest.GetTextAwaitable(new Uri(_path).AbsoluteUri);

            Expect.Equal(result, Result<string, NopeError>.Success(FileText));
        }

        private async Awaitable FileSendBody()
        {
            using (var request = UnityWebRequest.Get(new Uri(_path).AbsoluteUri))
            {
                var result = await NopeWebRequest.SendAwaitable(request);

                Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? "" : result.Error.ToString());
                Assert.That(result.Value, Is.SameAs(request));
                Assert.That(request.downloadHandler.text, Is.EqualTo(FileText), "the caller's request is not disposed");
                AllocAssert.Zero(() => _sink = request.ToResult(), "ToResult (success)");
            }
        }

        private static async Awaitable RefusedBody()
        {
            var result = await NopeWebRequest.GetTextAwaitable(LoopbackServer.ClosedPortUrl());

            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.Kind, Is.EqualTo(NopeErrorKind.ConnectionError), result.Error.ToString());
            Assert.That(result.Error.Message, Is.Not.Empty);
        }

        private static async Awaitable NotFoundBody()
        {
            using (var server = new LoopbackServer("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"))
            {
                var result = await NopeWebRequest.GetTextAwaitable(server.Url);

                Assert.That(result.IsFailure, Is.True);
                Assert.That(result.Error.Kind, Is.EqualTo(NopeErrorKind.ProtocolError), result.Error.ToString());
                Assert.That(result.Error.ResponseCode, Is.EqualTo(404L));
                Assert.That(result.Error.Message, Is.Not.Empty);
            }
        }

        private async Awaitable RefusingHandlerBody()
        {
            using (var request = new UnityWebRequest(new Uri(_path).AbsoluteUri, UnityWebRequest.kHttpVerbGET, new RefusingHandler(), null))
            {
                var result = await NopeWebRequest.SendAwaitable(request);

                Assert.That(result.IsFailure, Is.True);
                Assert.That(result.Error.Kind, Is.EqualTo(NopeErrorKind.DataProcessingError), result.Error.ToString());
            }
        }

        private static async Awaitable CanceledBody()
        {
            using (var server = new LoopbackServer(null))
            using (var source = new CancellationTokenSource())
            {
                var task = NopeWebRequest.GetTextAwaitable(server.Url, source.Token);
                while (!server.Accepted) await Awaitable.NextFrameAsync();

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
        }

        /// <summary>Drives an Awaitable from a coroutine: one frame at a time until it completes, then observes it once.</summary>
        private static IEnumerator Run(Awaitable body)
        {
            while (!body.IsCompleted) yield return null;
            body.GetAwaiter().GetResult();
        }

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
