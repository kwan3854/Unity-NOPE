#if NOPE_WEBREQUEST_SUPPORT
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using NUnit.Framework;
using UnityEngine.Networking;

// A compile test (#145): every extension method of the Unity kit is in the opt-in namespace NOPE.Runtime.UnityKit.
// User code that has its own ToResult(this UnityWebRequest) in its own namespace, and imports NOPE.Runtime.UnityKit next
// to the 1.x namespaces at the top of the file, keeps calling its own helper: the compiler looks in the caller's
// namespace before the using directives of the file, so there is no CS0121 and no silent rebinding. The helper returns
// a string, so the file only compiles if the call binds to it.
namespace NOPE.Tests.Suite.Adapters.UserCode
{
    internal static class UserRequestExtensions
    {
        public const string Marker = "the user's ToResult";

        public static string ToResult(this UnityWebRequest request) => Marker;
    }

    public sealed class UserToResultInScopeTests
    {
        [Test]
        public void ToResult_AUserExtensionInTheCallersNamespace_WinsOverNopeRuntimeUnityKit()
        {
            UnityWebRequest request = null;

            string bound = request.ToResult();

            Assert.That(bound, Is.EqualTo(UserRequestExtensions.Marker));
        }

        [Test]
        public void ToResult_AUserExtensionInTheCallersNamespace_LeavesTheOtherImportsUsable()
        {
            // The imports are in use: the file is the upgrade case, not a file that only names the namespaces.
            Assert.That(Maybe<int>.None.HasValue, Is.False);
            Assert.That(Result<int, NopeError>.Success(1).IsSuccess, Is.True);
        }
    }
}
#endif
