// Generated from UniTaskWebRequestTests.cs by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.
#if NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE
using System;
using System.Threading;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using NOPE.TestKit;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Networking;
#if !UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using NOPE.ModuleDoubles;
#endif

namespace NOPE.Tests.Suite.Adapters
{
    /// <summary>
    /// GetTextAwaitable, GetBytesAwaitable and SendAwaitable (#147): docs/testing/behavior-contract.md, section 13.
    /// What needs no ended request runs everywhere; the rest runs on .NET, where the double of UnityWebRequest lets
    /// the test end each request (dotnet/src/UnityEngine.ModuleDoubles). Real requests are in Suite/UnitySmoke.
    /// </summary>
    public sealed class AwaitableWebRequestTests
    {
        private const string Url = "http://127.0.0.1:9/nope";

        private static readonly CancellationToken Canceled = new CancellationToken(true);

        [Test]
        public void GetText_Awaitable_NullUrl_IsAFaultedTask()
        {
            var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(null));

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "A1: never a synchronous throw");
            Assert.That(((ArgumentNullException)probe.Outcome.Exception).ParamName, Is.EqualTo("url"));
        }

        [Test]
        public void GetBytes_Awaitable_NullUrl_IsAFaultedTask()
        {
            var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetBytesAwaitable(null));

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "A1: never a synchronous throw");
            Assert.That(((ArgumentNullException)probe.Outcome.Exception).ParamName, Is.EqualTo("url"));
        }

        [Test]
        public void Send_Awaitable_NullRequest_IsAFaultedTask()
        {
            var probe = AwaitableProbe.Observe(() => NopeWebRequest.SendAwaitable(null));

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "A1: never a synchronous throw");
            Assert.That(((ArgumentNullException)probe.Outcome.Exception).ParamName, Is.EqualTo("request"));
        }

        [Test]
        public void GetText_Awaitable_NullUrlAndACanceledToken_IsTheArgumentError()
        {
            // The argument is checked first: a bug is reported even when the caller has given up.
            var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(null, Canceled));

            Assert.That(probe.Outcome.Exception, Is.TypeOf<ArgumentNullException>());
        }

        [Test]
        public void GetText_Awaitable_CanceledToken_IsCanceled_Synchronously()
        {
            Func<Awaitable<Result<string, NopeError>>> call = () => NopeWebRequest.GetTextAwaitable(Url, Canceled);
            var probe = AwaitableProbe.Observe(call);

            Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.Canceled(Canceled)));
            Assert.That(probe.CompletedSynchronously, Is.True);
        }

        [Test]
        public void GetBytes_Awaitable_CanceledToken_IsCanceled_Synchronously()
        {
            var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetBytesAwaitable(Url, Canceled));

            Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<byte[], NopeError>>.Canceled(Canceled)));
            Assert.That(probe.CompletedSynchronously, Is.True);
        }

        [Test]
        public void Send_Awaitable_CanceledToken_IsCanceled_Synchronously_AndLeavesTheRequestUnsent()
        {
            using (var request = UnityWebRequest.Get(Url))
            {
                var probe = AwaitableProbe.Observe(() => NopeWebRequest.SendAwaitable(request, Canceled));

                Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<UnityWebRequest, NopeError>>.Canceled(Canceled)));
                Assert.That(probe.CompletedSynchronously, Is.True);
                Assert.Throws<InvalidOperationException>(() => request.ToResult(), "the request has no outcome: it was not sent");
            }
        }

#if !UNITY_5_3_OR_NEWER
        private static readonly byte[] Body = { 0, 1, 2, 254, 255 };

        [SetUp]
        public void ResetDouble() => WebRequestDouble.Reset();

        [TearDown]
        public void ResetDoubleAfter() => WebRequestDouble.Reset();

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_CanceledToken_CreatesNoRequest()
        {
            AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url, Canceled));
            AwaitableProbe.Observe(() => NopeWebRequest.GetBytesAwaitable(Url, Canceled));

            Assert.That(WebRequestDouble.CreatedRequests, Is.Empty);
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_IsPendingUntilUnityEndsTheRequest_ThenTheBody()
        {
            var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url));

            Assert.That(probe.IsPending, Is.True);
            var request = WebRequestDouble.LastSent;
            Assert.That(request.url, Is.EqualTo(Url));
            Assert.That(request.method, Is.EqualTo("GET"));
            Assert.That(WebRequestDouble.CreatedRequests, Is.EqualTo(new[] { request }));
            Assert.That(WebRequestDouble.IsDisposed(request), Is.False, "not disposed while in flight");

            WebRequestDouble.Succeed(request, "héllo");

            Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.OfValue(Result<string, NopeError>.Success("héllo"))));
            Assert.That(WebRequestDouble.IsDisposed(request), Is.True, "the adapter created the request, so it disposes it");
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetBytes_Awaitable_IsPendingUntilUnityEndsTheRequest_ThenTheBody()
        {
            var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetBytesAwaitable(Url));

            Assert.That(probe.IsPending, Is.True);
            var request = WebRequestDouble.LastSent;
            Assert.That(request.url, Is.EqualTo(Url));
            Assert.That(request.method, Is.EqualTo("GET"));
            WebRequestDouble.Succeed(request, Body);

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(probe.Outcome.Value.Value, Is.EqualTo(Body));
            Assert.That(WebRequestDouble.IsDisposed(request), Is.True);
        }

        [TestCase(204L)]
        [TestCase(200L)]
        [Category("DotnetOnly")]
        public void GetBytes_Awaitable_AnEmptyBody_IsAnEmptyArray_NeverNull(long responseCode)
        {
            // Unity's downloadHandler.data is null when no byte arrived (a 204, a 304, a 200 with no body, an empty
            // file), and so is the double's.
            var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetBytesAwaitable(Url));
            WebRequestDouble.Succeed(WebRequestDouble.LastSent, Array.Empty<byte>(), responseCode);

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(probe.Outcome.Value.IsSuccess, Is.True);
            Assert.That(probe.Outcome.Value.Value, Is.Not.Null.And.Empty);
        }

        [Test]
        [Category("DotnetOnly")]
        public void Send_Awaitable_IsPendingUntilUnityEndsTheRequest_ThenTheSameRequest_NotDisposed()
        {
            using (var request = UnityWebRequest.Get(Url))
            {
                var probe = AwaitableProbe.Observe(() => NopeWebRequest.SendAwaitable(request));

                Assert.That(probe.IsPending, Is.True);
                Assert.That(WebRequestDouble.LastSent, Is.SameAs(request));
                WebRequestDouble.Succeed(request, "body");

                Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<UnityWebRequest, NopeError>>.OfValue(Result<UnityWebRequest, NopeError>.Success(request))));
                Assert.That(WebRequestDouble.IsDisposed(request), Is.False, "the caller owns the request");
                Assert.That(request.downloadHandler.text, Is.EqualTo("body"));
            }
        }

        [TestCase(UnityWebRequest.Result.ConnectionError, "Cannot connect to destination host", 0L, NopeErrorKind.ConnectionError)]
        [TestCase(UnityWebRequest.Result.ProtocolError, "HTTP/1.1 404 Not Found", 404L, NopeErrorKind.ProtocolError)]
        [TestCase(UnityWebRequest.Result.DataProcessingError, "Data Processing Error, see Download Handler error", 200L, NopeErrorKind.DataProcessingError)]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_AFailedRequest_IsAFailureValue_AndDisposes(UnityWebRequest.Result outcome, string error, long responseCode, NopeErrorKind kind)
        {
            var text = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url));
            var textRequest = WebRequestDouble.LastSent;
            WebRequestDouble.Fail(textRequest, outcome, error, responseCode);
            var bytes = AwaitableProbe.Observe(() => NopeWebRequest.GetBytesAwaitable(Url));
            var bytesRequest = WebRequestDouble.LastSent;
            WebRequestDouble.Fail(bytesRequest, outcome, error, responseCode);

            var expected = new NopeError(kind, error, responseCode);
            Assert.That(text.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.OfValue(Result<string, NopeError>.Failure(expected))));
            Assert.That(bytes.Outcome, Is.EqualTo(Outcome<Result<byte[], NopeError>>.OfValue(Result<byte[], NopeError>.Failure(expected))));
            Assert.That(WebRequestDouble.IsDisposed(textRequest), Is.True);
            Assert.That(WebRequestDouble.IsDisposed(bytesRequest), Is.True);
        }

        [Test]
        [Category("DotnetOnly")]
        public void Send_Awaitable_AFailedRequest_IsAFailureValue_NotDisposed()
        {
            using (var request = UnityWebRequest.Get(Url))
            {
                var probe = AwaitableProbe.Observe(() => NopeWebRequest.SendAwaitable(request));
                WebRequestDouble.Fail(request, UnityWebRequest.Result.ProtocolError, "HTTP/1.1 500 Internal Server Error", 500);

                var expected = new NopeError(NopeErrorKind.ProtocolError, "HTTP/1.1 500 Internal Server Error", 500);
                Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<UnityWebRequest, NopeError>>.OfValue(Result<UnityWebRequest, NopeError>.Failure(expected))));
                Assert.That(WebRequestDouble.IsDisposed(request), Is.False);
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void Send_Awaitable_ARequestSentBefore_IsAFaultedTask_NotDisposed()
        {
            // Unity's own InvalidOperationException: sending twice is a bug.
            using (var request = UnityWebRequest.Get(Url))
            {
                request.SendWebRequest();

                var probe = AwaitableProbe.Observe(() => NopeWebRequest.SendAwaitable(request));

                Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
                Assert.That(probe.Outcome.Exception, Is.TypeOf<InvalidOperationException>());
                Assert.That(WebRequestDouble.IsDisposed(request), Is.False);
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetTextAndGetBytes_Awaitable_SendWebRequestThrows_IsAFaultedTask_AndDisposes()
        {
            // Unity's InvalidOperationException for plain HTTP that the player settings do not allow comes from
            // SendWebRequest; it is not caught, and the request the adapter created is still disposed.
            var insecure = new InvalidOperationException("Insecure connection not allowed");
            WebRequestDouble.OnSend = request => throw insecure;

            var text = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url));
            var textRequest = WebRequestDouble.LastSent;
            var bytes = AwaitableProbe.Observe(() => NopeWebRequest.GetBytesAwaitable(Url));
            var bytesRequest = WebRequestDouble.LastSent;

            Assert.That(text.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(text.Outcome.Exception, Is.SameAs(insecure));
            Assert.That(bytes.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(bytes.Outcome.Exception, Is.SameAs(insecure));
            Assert.That(WebRequestDouble.IsDisposed(textRequest), Is.True);
            Assert.That(WebRequestDouble.IsDisposed(bytesRequest), Is.True);
        }

        [Test]
        [Category("DotnetOnly")]
        public void Send_Awaitable_SendWebRequestThrows_IsAFaultedTask_NotDisposed()
        {
            var insecure = new InvalidOperationException("Insecure connection not allowed");
            WebRequestDouble.OnSend = sent => throw insecure;
            using (var request = UnityWebRequest.Get(Url))
            {
                var probe = AwaitableProbe.Observe(() => NopeWebRequest.SendAwaitable(request));

                Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
                Assert.That(probe.Outcome.Exception, Is.SameAs(insecure));
                Assert.That(WebRequestDouble.IsDisposed(request), Is.False, "the caller owns the request");
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_RequestEndsInsideSend_CompletesSynchronously()
        {
            WebRequestDouble.OnSend = request => WebRequestDouble.Succeed(request, "at once");

            var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url));

            Assert.That(probe.CompletedSynchronously, Is.True);
            Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.OfValue(Result<string, NopeError>.Success("at once"))));
            Assert.That(WebRequestDouble.IsDisposed(WebRequestDouble.LastSent), Is.True);
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_CanceledInFlight_AbortsTheRequest_AndIsCanceledWhenUnityEndsIt()
        {
            using (var source = new CancellationTokenSource())
            {
                var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url, source.Token));
                var request = WebRequestDouble.LastSent;

                source.Cancel();

                Assert.That(WebRequestDouble.AbortCalls(request), Is.EqualTo(1), "aborted at once, on the thread that cancelled");
                Assert.That(probe.IsPending, Is.True, "still waiting for Unity to end the aborted request");
                Assert.That(WebRequestDouble.IsDisposed(request), Is.False, "not disposed while Unity still owns the operation");

                WebRequestDouble.CompleteAborted(request);

                Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.Canceled(source.Token)), "never a failure value");
                Assert.That(WebRequestDouble.IsDisposed(request), Is.True);
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetBytes_Awaitable_CanceledInFlight_WhenAbortEndsTheRequestAtOnce_IsCanceledAtOnce()
        {
            WebRequestDouble.AbortCompletesAtOnce = true;
            using (var source = new CancellationTokenSource())
            {
                var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetBytesAwaitable(Url, source.Token));
                var request = WebRequestDouble.LastSent;

                source.Cancel();

                Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<byte[], NopeError>>.Canceled(source.Token)));
                Assert.That(WebRequestDouble.AbortCalls(request), Is.EqualTo(1));
                Assert.That(WebRequestDouble.IsDisposed(request), Is.True);
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void Send_Awaitable_CanceledInFlight_AbortsTheRequest_IsCanceled_NotDisposed()
        {
            using (var source = new CancellationTokenSource())
            using (var request = UnityWebRequest.Get(Url))
            {
                var probe = AwaitableProbe.Observe(() => NopeWebRequest.SendAwaitable(request, source.Token));

                source.Cancel();
                WebRequestDouble.CompleteAborted(request);

                Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<UnityWebRequest, NopeError>>.Canceled(source.Token)));
                Assert.That(WebRequestDouble.AbortCalls(request), Is.EqualTo(1));
                Assert.That(WebRequestDouble.IsDisposed(request), Is.False, "the caller owns the request");
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_CanceledAfterTheResponseArrived_IsCanceled()
        {
            // Cancellation wins: the response is there, but the caller has given up before the adapter looked at it.
            using (var source = new CancellationTokenSource())
            {
                WebRequestDouble.OnSend = request =>
                {
                    WebRequestDouble.Succeed(request, "late");
                    source.Cancel();
                };

                var text = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url, source.Token));
                var textRequest = WebRequestDouble.LastSent;

                Assert.That(text.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.Canceled(source.Token)));
                Assert.That(WebRequestDouble.AbortCalls(textRequest), Is.EqualTo(0), "nothing to abort");
                Assert.That(WebRequestDouble.IsDisposed(textRequest), Is.True);
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetBytesAndSend_Awaitable_CanceledAfterTheResponseArrived_IsCanceled()
        {
            using (var bytesSource = new CancellationTokenSource())
            using (var sendSource = new CancellationTokenSource())
            using (var request = UnityWebRequest.Get(Url))
            {
                WebRequestDouble.OnSend = sent =>
                {
                    WebRequestDouble.Succeed(sent, "late");
                    bytesSource.Cancel();
                    sendSource.Cancel();
                };

                var bytes = AwaitableProbe.Observe(() => NopeWebRequest.GetBytesAwaitable(Url, bytesSource.Token));
                var send = AwaitableProbe.Observe(() => NopeWebRequest.SendAwaitable(request, sendSource.Token));

                Assert.That(bytes.Outcome, Is.EqualTo(Outcome<Result<byte[], NopeError>>.Canceled(bytesSource.Token)));
                Assert.That(send.Outcome, Is.EqualTo(Outcome<Result<UnityWebRequest, NopeError>>.Canceled(sendSource.Token)));
                Assert.That(WebRequestDouble.IsDisposed(request), Is.False);
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_CanceledAfterItEnded_DoesNothing()
        {
            using (var source = new CancellationTokenSource())
            {
                var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url, source.Token));
                var request = WebRequestDouble.LastSent;
                WebRequestDouble.Succeed(request, "done");

                // The request is disposed: an abort now would throw (ObjectDisposedException from the double).
                source.Cancel();

                Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.OfValue(Result<string, NopeError>.Success("done"))));
                Assert.That(WebRequestDouble.AbortCalls(request), Is.EqualTo(0));
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_CanceledOnTheCallingThread_WithAContext_AbortsAtOnce()
        {
            var context = new QueueContext();
            using (var source = new CancellationTokenSource())
            using (context.Install())
            {
                var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url, source.Token));
                var request = WebRequestDouble.LastSent;

                source.Cancel();

                Assert.That(WebRequestDouble.AbortCalls(request), Is.EqualTo(1), "the cancelling thread is the context's thread");
                Assert.That(context.Pending, Is.EqualTo(0), "nothing posted");
                WebRequestDouble.CompleteAborted(request);
                Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.Canceled(source.Token)));
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_CanceledOnAnotherThread_PostsTheAbortToTheCallersContext()
        {
            var context = new QueueContext();
            using (var source = new CancellationTokenSource())
            using (context.Install())
            {
                var probe = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url, source.Token));
                var request = WebRequestDouble.LastSent;

                AsFromAnotherThread(source.Cancel);

                Assert.That(WebRequestDouble.AbortCalls(request), Is.EqualTo(0), "UnityWebRequest is a main-thread API: not aborted on the cancelling thread");
                Assert.That(context.Pending, Is.EqualTo(1));

                context.RunPending();

                Assert.That(WebRequestDouble.AbortCalls(request), Is.EqualTo(1), "aborted on the caller's thread");
                WebRequestDouble.CompleteAborted(request);
                Assert.That(probe.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.Canceled(source.Token)));
                Assert.That(WebRequestDouble.IsDisposed(request), Is.True);
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_APostedAbortThatArrivesAfterTheRequestEnded_DoesNothing_AlsoWhenTheNextRequestWaits()
        {
            var context = new QueueContext();
            using (var source = new CancellationTokenSource())
            using (context.Install())
            {
                var first = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url, source.Token));
                var firstRequest = WebRequestDouble.LastSent;
                AsFromAnotherThread(source.Cancel);
                WebRequestDouble.Succeed(firstRequest, "first");
                Assert.That(first.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.Canceled(source.Token)), "cancellation wins");

                // The next request waits in the same pooled bridge; the abort posted for the first must not reach it.
                var second = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url));
                var secondRequest = WebRequestDouble.LastSent;
                context.RunPending();

                Assert.That(WebRequestDouble.AbortCalls(firstRequest), Is.EqualTo(0));
                Assert.That(WebRequestDouble.AbortCalls(secondRequest), Is.EqualTo(0));
                Assert.That(second.IsPending, Is.True);
                WebRequestDouble.Succeed(secondRequest, "second");
                Assert.That(second.Outcome, Is.EqualTo(Outcome<Result<string, NopeError>>.OfValue(Result<string, NopeError>.Success("second"))));
            }
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_RequestsInFlightTogether_EachGetsItsOwnBody()
        {
            // A first request leaves its wait object in the pool, so the requests below take pooled ones too.
            var first = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url));
            WebRequestDouble.Succeed(WebRequestDouble.LastSent, "first");
            Assert.That(first.Outcome.Value, Is.EqualTo(Result<string, NopeError>.Success("first")));

            var probes = new List<Probe<Result<string, NopeError>>>();
            var requests = new List<UnityWebRequest>();
            for (var i = 0; i < 3; i++)
            {
                probes.Add(AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url)));
                requests.Add(WebRequestDouble.LastSent);
            }

            WebRequestDouble.Succeed(requests[1], "b");
            WebRequestDouble.Succeed(requests[2], "c");
            WebRequestDouble.Succeed(requests[0], "a");

            // And again, now that every wait object comes from the pool.
            var again = AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url));
            WebRequestDouble.Succeed(WebRequestDouble.LastSent, "d");

            Assert.That(probes[0].Outcome.Value, Is.EqualTo(Result<string, NopeError>.Success("a")));
            Assert.That(probes[1].Outcome.Value, Is.EqualTo(Result<string, NopeError>.Success("b")));
            Assert.That(probes[2].Outcome.Value, Is.EqualTo(Result<string, NopeError>.Success("c")));
            Assert.That(again.Outcome.Value, Is.EqualTo(Result<string, NopeError>.Success("d")));
            Assert.That(probes, Has.All.Matches<Probe<Result<string, NopeError>>>(probe => probe.CompletionCount == 1));
        }

        [Test]
        [Category("DotnetOnly")]
        public void GetText_Awaitable_WaitsWithOneHandlerOnCompleted()
        {
            AwaitableProbe.Observe(() => NopeWebRequest.GetTextAwaitable(Url));
            var request = WebRequestDouble.LastSent;

            Assert.That(WebRequestDouble.CompletionHandlers(request), Is.EqualTo(1));
            WebRequestDouble.Succeed(request, "x");
        }

        /// <summary>
        /// Runs the action as the library sees a cancellation from another thread: on the test's thread, with no
        /// SynchronizationContext current, and the previous context back afterwards. NopeWebRequest chooses between the
        /// abort at once and the abort posted to the caller's context only by comparing the caller's context with
        /// SynchronizationContext.Current (OnCanceled), never by the thread, so the contract's row "from another thread it
        /// is posted to that context" (behavior-contract.md, NopeWebRequest, cancellation in flight) takes the same branch
        /// in every run. Gate 7 bans threads in the suite (#179); the cancellation on a real background thread is the smoke
        /// test GetText_Awaitable_CanceledInFlightFromABackgroundThread_AbortsOnTheMainThread_AndIsCanceled
        /// (Suite/UnitySmoke/AwaitableWebRequestSmokeTests.cs).
        /// </summary>
        private static void AsFromAnotherThread(Action action)
        {
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                action();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        /// <summary>A SynchronizationContext that queues what is posted until the test runs it, on the test's thread.</summary>
        private sealed class QueueContext : SynchronizationContext
        {
            private readonly Queue<(SendOrPostCallback Callback, object State)> _posted = new Queue<(SendOrPostCallback, object)>();

            public int Pending
            {
                get
                {
                    lock (_posted) return _posted.Count;
                }
            }

            public override void Post(SendOrPostCallback d, object state)
            {
                lock (_posted) _posted.Enqueue((d, state));
            }

            public override void Send(SendOrPostCallback d, object state)
            {
                d(state);
            }

            public override SynchronizationContext CreateCopy() => this;

            public void RunPending()
            {
                while (true)
                {
                    (SendOrPostCallback Callback, object State) next;
                    lock (_posted)
                    {
                        if (_posted.Count == 0) return;
                        next = _posted.Dequeue();
                    }

                    next.Callback(next.State);
                }
            }

            public IDisposable Install()
            {
                var previous = Current;
                SetSynchronizationContext(this);
                return new Restore(previous);
            }

            private sealed class Restore : IDisposable
            {
                private readonly SynchronizationContext _previous;

                public Restore(SynchronizationContext previous)
                {
                    _previous = previous;
                }

                public void Dispose() => SetSynchronizationContext(_previous);
            }
        }
#endif
    }
}
#endif
