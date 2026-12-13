// Generated from AdapterUniTaskAllocationTests.cs by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.
#if NOPE_AWAITABLE && NOPE_WEBREQUEST_SUPPORT
using NUnit.Framework;
#if !UNITY_5_3_OR_NEWER
using NOPE.ModuleDoubles;
using NOPE.Runtime.UnityKit;
using UnityEngine.Networking;
using static NOPE.Tests.Suite.Allocation.AwaitableAllocationInputs;
#endif

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The requests of the Unity adapters (#147) in the Awaitable flavor: one call that sends a request, which the
    /// UnityWebRequest double of .NET completes after the call, and its result (AllocationFixture explains a case).
    /// The rows in parentheses make the same request by hand, so where a member has their number, the adapter adds
    /// nothing to what the request costs. In Unity a request completes in a later frame, and the allocation suite
    /// measures calls that complete within one frame (test-architecture.md section 3): the test is skipped there,
    /// with that reason.
    /// </summary>
    public sealed class AdapterAwaitableAllocationTests : AllocationFixture
    {
        [Test]
        public void Requests_Awaitable_Allocation()
        {
#if UNITY_5_3_OR_NEWER
            Assert.Ignore(
                "Not measured in Unity: a request completes in a later frame, and the allocation suite measures calls that "
                + "complete within one frame (test-architecture.md section 3). The release players of the code-size gate measure them "
                + "over frames (#317: dotnet/benchmarks/HeadToHead/README.md, \"NOPE's Unity adapters in stripped players\").");
#else
            // The double records what was created and sent unless told not to; that list would grow in the measurement.
            WebRequestDouble.Reset();
            WebRequestDouble.Recording = false;
            try
            {
                Check(Sections.AdapterAwaitable,
                    Member("(UnityWebRequest.Get(String), sent, completed, its text read, disposed)")
                        .Bytes(248, "by hand", () =>
                        {
                            var request = UnityWebRequest.Get(Url);
                            request.SendWebRequest();
                            WebRequestDouble.Succeed(request, Body);
                            Keep(request.downloadHandler.text);
                            request.Dispose();
                        }).OnDouble(248),
                    Member("(UnityWebRequest.Get(String), sent, completed, its bytes read, disposed)")
                        .Bytes(248, "by hand", () =>
                        {
                            var request = UnityWebRequest.Get(Url);
                            request.SendWebRequest();
                            WebRequestDouble.Succeed(request, Body);
                            Keep(request.downloadHandler.data);
                            request.Dispose();
                        }).OnDouble(248),
                    Member("(UnityWebRequest.Get(String), sent, completed, disposed)")
                        .Bytes(216, "by hand", () =>
                        {
                            var request = UnityWebRequest.Get(Url);
                            request.SendWebRequest();
                            WebRequestDouble.Succeed(request, Body);
                            Keep(request);
                            request.Dispose();
                        }).OnDouble(216),
                    Member("NopeWebRequest.GetTextAwaitable(String, CancellationToken)")
                        .Bytes(248, "a response", () =>
                        {
                            var task = NopeWebRequest.GetTextAwaitable(Url);
                            WebRequestDouble.Succeed(WebRequestDouble.LastSent, Body);
                            Keep(Done(task));
                        }).OnDouble(512).Note(ByHand).NoteWithPooling(DoubleAwaitable)
                        .Bytes(152, "an HTTP error", () =>
                        {
                            var task = NopeWebRequest.GetTextAwaitable(Url);
                            WebRequestDouble.Fail(WebRequestDouble.LastSent, UnityWebRequest.Result.ProtocolError, NotFoundText, 404);
                            Keep(Done(task));
                        }).OnDouble(416).NoteWithPooling(DoubleAwaitable)
                        .NotMeasured("a cancellation in flight", Throws)
                        .NotMeasured("a null url", Throws),
                    Member("NopeWebRequest.GetBytesAwaitable(String, CancellationToken)")
                        .Bytes(248, "a response", () =>
                        {
                            var task = NopeWebRequest.GetBytesAwaitable(Url);
                            WebRequestDouble.Succeed(WebRequestDouble.LastSent, Body);
                            Keep(Done(task));
                        }).OnDouble(512).Note(ByHand).NoteWithPooling(DoubleAwaitable)
                        .NotMeasured("a cancellation in flight", Throws)
                        .NotMeasured("a null url", Throws),
                    Member("NopeWebRequest.SendAwaitable(UnityWebRequest, CancellationToken)")
                        .Bytes(216, "a response, the request created by the caller and disposed after the call", () =>
                        {
                            var request = UnityWebRequest.Get(Url);
                            var task = NopeWebRequest.SendAwaitable(request);
                            WebRequestDouble.Succeed(request, Body);
                            Keep(Done(task));
                            request.Dispose();
                        }).OnDouble(472).Note(ByHand).NoteWithPooling(DoubleAwaitable)
                        .NotMeasured("a cancellation in flight", Throws)
                        .NotMeasured("a null request", Throws));
            }
            finally
            {
                WebRequestDouble.Reset();
            }
#endif
        }

#if !UNITY_5_3_OR_NEWER
        private const string Url = "http://127.0.0.1:9/nope";
        private const string Body = "body";
        private const string NotFoundText = "HTTP/1.1 404 Not Found";
        private const string ByHand = "the request by hand (the row in parentheses) and nothing of the adapter's own: its wait object is pooled";
        private const string DoubleAwaitable =
            "on .NET also what the Awaitable double allocates for the call (the Awaitable and the state machine of the async method); Unity takes Awaitables from a pool";
#endif
    }
}
#endif
