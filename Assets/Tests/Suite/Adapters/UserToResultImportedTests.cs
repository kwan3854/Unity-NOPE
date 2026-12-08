#if NOPE_WEBREQUEST_SUPPORT
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.Tests.Suite.Adapters.UserHelpers;
using NUnit.Framework;
using UnityEngine.Networking;

// A compile test (#145): the 1.x namespaces NOPE.Runtime.Core.Maybe and NOPE.Runtime.Core.Result get no new extension
// methods from the Unity kit. User code written before the upgrade, which imports both of them and a helper namespace
// of its own with a ToResult(this UnityWebRequest), still compiles and still calls the helper. The helper returns a
// string, so the file only compiles if the call binds to it.
namespace NOPE.Tests.Suite.Adapters.UserHelpers
{
    internal static class UserImportedRequestExtensions
    {
        public const string Marker = "the user's imported ToResult";

        public static string ToResult(this UnityWebRequest request) => Marker;
    }
}

namespace NOPE.Tests.Suite.Adapters.UserGame
{
    public sealed class UserToResultImportedTests
    {
        [Test]
        public void ToResult_AUserExtensionImportedWithTheOneXNamespaces_StillBinds()
        {
            UnityWebRequest request = null;

            string bound = request.ToResult();

            Assert.That(bound, Is.EqualTo(UserImportedRequestExtensions.Marker));
            Assert.That(Maybe<int>.From(1).HasValue, Is.True);
            Assert.That(Result<int, string>.Success(1).IsSuccess, Is.True);
        }
    }
}
#endif
