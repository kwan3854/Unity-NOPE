#if UNITY_5_3_OR_NEWER && NOPE_AWAITABLE && NOPE_WEBREQUEST_SUPPORT
using System;
using System.Collections;
using System.IO;
using System.Text;
using System.Threading;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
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

        [Serializable]
        public sealed class LevelData
        {
            public int level;
        }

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
        public IEnumerator GetBytes_Awaitable_AnEmptyFile_IsAnEmptyArray()
        {
            return Run(EmptyFileBytesBody());
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator GetBytes_Awaitable_ALoopbackServerAnswering204_IsAnEmptyArray()
        {
            return Run(NoContentBytesBody());
        }

#if NOPE_JSONSERIALIZE_SUPPORT
        [UnityTest]
        [Timeout(30000)]
        public IEnumerator GetText_Awaitable_AJsonFileWithAByteOrderMark_ChainsWithFromJson()
        {
            return Run(ByteOrderMarkJsonBody());
        }
#endif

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
        public IEnumerator Send_Awaitable_AHandlerThatCannotDecodeTheData_IsADataProcessingError()
        {
            return Run(UndecodableBundleBody());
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

        private async Awaitable EmptyFileBytesBody()
        {
            // Unity's downloadHandler.data is null when no byte arrived; the adapter returns an empty array.
            File.WriteAllText(_path, "");

            var result = await NopeWebRequest.GetBytesAwaitable(new Uri(_path).AbsoluteUri);

            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? "" : result.Error.ToString());
            Assert.That(result.Value, Is.Not.Null.And.Empty);
        }

        private static async Awaitable NoContentBytesBody()
        {
            using (var server = new LoopbackServer("HTTP/1.1 204 No Content\r\nConnection: close\r\n\r\n"))
            {
                var result = await NopeWebRequest.GetBytesAwaitable(server.Url);

                Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? "" : result.Error.ToString());
                Assert.That(result.Value, Is.Not.Null.And.Empty);
            }
        }

#if NOPE_JSONSERIALIZE_SUPPORT
        private async Awaitable ByteOrderMarkJsonBody()
        {
            // Encoding.UTF8 writes a byte order mark, which downloadHandler.text keeps and JsonUtility rejects.
            File.WriteAllText(_path, "{\"level\":7}", new UTF8Encoding(true));

            var level = (await NopeWebRequest.GetTextAwaitable(new Uri(_path).AbsoluteUri))
                .Bind(json => NopeJson.FromJson<LevelData>(json))
                .Map(data => data.level);

            Expect.Equal(level, Result<int, NopeError>.Success(7));
        }
#endif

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

        private async Awaitable UndecodableBundleBody()
        {
            // A text file is not an AssetBundle: the bundle handler fails to decode it and Unity reports a data
            // processing error. A DownloadHandlerScript that refuses the data cannot stand in: on 2022.3 and 6000.0
            // that request still ends in Success. Unity 7 also logs the decoding failure as an error ("Error while
            // downloading Asset Bundle: ..."), which the test framework counts as a failure; Unity 6 does not log it.
            // The log is Unity's, not the adapter's, so this test alone ignores it.
            LogAssert.ignoreFailingMessages = true;
            try
            {
                using (var request = UnityWebRequestAssetBundle.GetAssetBundle(new Uri(_path).AbsoluteUri))
                {
                    var result = await NopeWebRequest.SendAwaitable(request);

                    Assert.That(result.IsFailure, Is.True);
                    Assert.That(result.Error.Kind, Is.EqualTo(NopeErrorKind.DataProcessingError), result.Error.ToString());
                }
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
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
    }
}
#endif
