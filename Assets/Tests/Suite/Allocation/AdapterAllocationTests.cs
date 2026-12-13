#if NOPE_JSONSERIALIZE_SUPPORT || !UNITY_5_3_OR_NEWER
using System;
#endif
#if !UNITY_5_3_OR_NEWER
using System.Reflection;
#endif
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using NUnit.Framework;
#if NOPE_JSONSERIALIZE_SUPPORT
using UnityEngine;
#endif
#if NOPE_WEBREQUEST_SUPPORT && !UNITY_5_3_OR_NEWER
using NOPE.ModuleDoubles;
using UnityEngine.Networking;
#endif

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The synchronous members of the Unity adapters (#147): NopeError in every build, NopeJson and
    /// NopeWebRequest.ToResult where the module defines are set (AllocationFixture explains a case). On .NET,
    /// JsonUtility and UnityWebRequest are the doubles of UnityEngine.ModuleDoubles, so a number there includes
    /// what the double allocates; the rows in parentheses call the double directly. NopeErrorKind is an enum:
    /// its members are constants, which the catalogue does not measure.
    /// </summary>
    public sealed class AdapterAllocationTests : AllocationFixture
    {
        private const string NotFoundText = "HTTP/1.1 404 Not Found";

        private static readonly NopeError NotFound = new NopeError(NopeErrorKind.ProtocolError, NotFoundText, 404);
        private static readonly NopeError NotFoundAgain = new NopeError(NopeErrorKind.ProtocolError, NotFoundText, 404);
        private static readonly NopeError Offline = new NopeError(NopeErrorKind.ConnectionError, "offline");
        private static readonly object BoxedNotFound = NotFoundAgain;
        private static readonly object NotAnError = "text";
        private static readonly Result<int, NopeError> FailedRequest = Result<int, NopeError>.Failure(NotFound);
        private static readonly Result<int, NopeError> FailedRequestAgain = Result<int, NopeError>.Failure(NotFoundAgain);
#if !UNITY_5_3_OR_NEWER
        // CoreCLR stores RuntimeTypeCache (which holds EnumInfo for Enum.ToString and ActivatorCache /
        // MemberInfoCache for reflection) behind a weak GC handle on RuntimeType.m_cache. Without a strong
        // reference to a MemberInfo of the type (whose m_reflectedTypeCache roots that cache), any Gen 0 GC
        // during a 64-call measurement window evicts the cache and charges its rebuild to the next call (#170).
        // Unity (including Unity 7 CoreCLR) asserts only whether a call allocated and takes the minimum of
        // repeated windows for the baseline record, so this pin is needed only on .NET (#163).
        private static readonly FieldInfo[] PinnedErrorKindFields =
            typeof(NopeErrorKind).GetFields(BindingFlags.Public | BindingFlags.Static);
#endif

        [Test]
        public void NopeError_Allocation()
        {
            Check(Sections.AdapterError,
                Member("(NopeError as the error of a Result: Result<int, NopeError> == Result<int, NopeError>)")
                    .Zero("two equal failures", () => Keep(FailedRequest == FailedRequestAgain))
                    .Note("NopeError implements IEquatable<NopeError>, so Result compares the errors without boxing them"),
                Member("NopeError..ctor(NopeErrorKind, String, Int64)")
                    .Zero("a kind, a message and a response code", () => Keep(new NopeError(NopeErrorKind.ProtocolError, NotFoundText, 404)))
                    .Zero("the default response code", () => Keep(new NopeError(NopeErrorKind.ConnectionError, "offline"))),
                Member("NopeError.Kind")
                    .Zero("an error", () => Keep(NotFound.Kind)),
                Member("NopeError.Message")
                    .Zero("a message", () => Keep(NotFound.Message))
                    .Zero("default(NopeError): the empty string", () => Keep(default(NopeError).Message)),
                Member("NopeError.ResponseCode")
                    .Zero("an error", () => Keep(NotFound.ResponseCode)),
                Member("NopeError.Equals(NopeError)")
                    .Zero("equal", () => Keep(NotFound.Equals(NotFoundAgain)))
                    .Zero("another kind", () => Keep(NotFound.Equals(Offline))),
                Member("NopeError.Equals(object)")
                    .Zero("an equal error, boxed before the call", () => Keep(NotFound.Equals(BoxedNotFound)))
                    .Zero("another type", () => Keep(NotFound.Equals(NotAnError))),
                Member("NopeError.GetHashCode()")
                    .Zero("an error", () => Keep(NotFound.GetHashCode())),
                Member("NopeError.op_Equality(NopeError, NopeError)")
                    .Zero("equal", () => Keep(NotFound == NotFoundAgain)),
                Member("NopeError.op_Inequality(NopeError, NopeError)")
                    .Zero("another kind", () => Keep(NotFound != Offline)),
                Member("NopeError.ToString()")
                    .Bytes(232, "a response code", () => Keep(NotFound.ToString())).Note(ErrorText)
                    .Bytes(96, "no response code", () => Keep(Offline.ToString())).Note(ErrorText));
#if !UNITY_5_3_OR_NEWER
            // Reads the field for IDE0052 and ensures initialization during catalogue collection; the static field itself is the GC root.
            GC.KeepAlive(PinnedErrorKindFields);
#endif
        }

        private const string ErrorText =
            "the text it returns, and the name of the kind; on CoreCLR, the first call after a GC that evicted the runtime's weakly held type cache also rebuilds the enum's name table (~608 B, BCL behaviour, #170)";

#if NOPE_JSONSERIALIZE_SUPPORT
        private const string LevelJson = "{\"level\":5,\"score\":12}";
        private const string LevelJsonAfterAByteOrderMark = "\uFEFF{\"level\":5,\"score\":12}";
        private const string InvalidJson =
            "JsonUtility throws ArgumentException, which the runtime allocates with its stack trace; NopeJson returns its message as InvalidJson";

        private const string DoubleParses =
            "Unity's JsonUtility writes the int fields in native code without a managed allocation; the .NET double parses the text in managed code";

        private static readonly Counters Target = new Counters();
#if !UNITY_5_3_OR_NEWER
        // Keeps CoreCLR's RuntimeTypeCache (ActivatorCache and MemberInfoCache<RuntimeFieldInfo>) rooted for
        // Counters while the .NET JsonUtility double reflects on it; see PinnedErrorKindFields above (#170).
        private static readonly FieldInfo[] PinnedCountersFields =
            typeof(Counters).GetFields(BindingFlags.Public | BindingFlags.Instance);
#endif

        [Serializable]
        public sealed class Counters
        {
            public int level;
            public int score;
        }

        [Test]
        public void NopeJson_Allocation()
        {
            Check(Sections.AdapterModules,
                Member("(JsonUtility.FromJson(String, Type), called directly)")
                    .Bytes(736, "an object with two int fields", () => Keep(JsonUtility.FromJson(LevelJson, typeof(Counters))))
                    .Note("on .NET the double; in Unity the engine: the object it creates"),
                Member("(JsonUtility.FromJsonOverwrite(String, Object), called directly)")
                    .Bytes(712, "two int fields", () => JsonUtility.FromJsonOverwrite(LevelJson, Target))
                    .Differs(On.Unity, DoubleParses),
                Member("NopeJson.FromJson(String)")
                    .Bytes(736, "an object with two int fields", () => Keep(NopeJson.FromJson<Counters>(LevelJson)))
                    .Note("what JsonUtility allocates (the row in parentheses)")
                    .Bytes(808, "a text after a byte order mark", () => Keep(NopeJson.FromJson<Counters>(LevelJsonAfterAByteOrderMark)))
                    .Note("the text without the mark, then what JsonUtility allocates")
                    .Zero("white space", () => Keep(NopeJson.FromJson<Counters>("   ")))
                    .NotMeasured("invalid JSON", InvalidJson),
                Member("NopeJson.FromJsonOverwrite(String, T)")
                    .Bytes(712, "two int fields", () => Keep(NopeJson.FromJsonOverwrite(LevelJson, Target)))
                    .Note("what JsonUtility allocates (the row in parentheses)")
                    .Differs(On.Unity, DoubleParses)
                    .Bytes(784, "a text after a byte order mark", () => Keep(NopeJson.FromJsonOverwrite(LevelJsonAfterAByteOrderMark, Target)))
                    .Note("the text without the mark, then what JsonUtility allocates (expected in Unity: only the copy without the mark, since JsonUtility overwrites int fields without a managed allocation)")
                    .Zero("white space", () => Keep(NopeJson.FromJsonOverwrite("   ", Target)))
                    .NotMeasured("invalid JSON", InvalidJson)
                    .NotMeasured("a null object", Throws));
#if !UNITY_5_3_OR_NEWER
            // Reads the field for IDE0052 and ensures initialization during catalogue collection; the static field itself is the GC root.
            GC.KeepAlive(PinnedCountersFields);
#endif
        }
#endif

#if NOPE_WEBREQUEST_SUPPORT
        [Test]
        public void ToResult_Allocation()
        {
#if UNITY_5_3_OR_NEWER
            Assert.Ignore(
                "Not measured in Unity: ToResult reads a request that has finished, a request finishes in a later frame, and the "
                + "allocation suite does not wait for frames (test-architecture.md section 3). Measuring the requests of the "
                + "adapters in Unity is done by the release players of the code-size gate over frames (#164: "
                + "dotnet/benchmarks/HeadToHead/README.md, \"NOPE's Unity adapters in stripped players\").");
#else
            Check(Sections.AdapterModules,
                Member("NopeWebRequest.ToResult(UnityWebRequest)")
                    .Zero("a request that succeeded", () => Keep(Succeeded.ToResult()))
                    .Zero("a request that failed", () => Keep(Failed.ToResult()))
                    .Note("the .NET double returns the error text it stores; in Unity the text comes from the engine, which the code-size gate's release players measure (#164)")
                    .NotMeasured("a request that has not finished", Throws));
#endif
        }

#if !UNITY_5_3_OR_NEWER
        private const string Url = "http://127.0.0.1:9/nope";

        private static readonly UnityWebRequest Succeeded = Finished(true);
        private static readonly UnityWebRequest Failed = Finished(false);

        private static UnityWebRequest Finished(bool succeeded)
        {
            var request = UnityWebRequest.Get(Url);
            request.SendWebRequest();
            if (succeeded) WebRequestDouble.Succeed(request, "body");
            else WebRequestDouble.Fail(request, UnityWebRequest.Result.ProtocolError, NotFoundText, 404);
            return request;
        }
#endif
#endif
    }
}
