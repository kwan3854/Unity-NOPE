using NOPE.Runtime.Core.Maybe;
using NOPE.Tests.Suite.Maybes.UserCode;
using NUnit.Framework;

// This file must not import NOPE.Runtime.UnityKit. It stands for a project that defines its own
// WhereAlive / TryGetAlive helpers and imports only NOPE.Runtime.Core.Maybe (#145, #148).
namespace NOPE.Tests.Suite.Maybes.UserCode
{
    public static class UserMaybeAliveExtensions
    {
        public static int Calls;

        public static Maybe<T> WhereAlive<T>(this Maybe<T> maybe)
        {
            Calls++;
            return maybe;
        }

        public static bool TryGetAlive<T>(this Maybe<T> maybe, out T value)
        {
            Calls++;
            value = default;
            return false;
        }
    }
}

namespace NOPE.Tests.Suite.Maybes
{
    public sealed class AliveUserExtensionCollisionTests
    {
        [Test]
        public void UserExtensionsNamedLikeNopes_StillBind_WhenOnlyTheCoreNamespaceIsImported()
        {
            UserMaybeAliveExtensions.Calls = 0;
            var maybe = Maybe<string>.From("x");

            maybe.WhereAlive();
            maybe.TryGetAlive(out _);

            Assert.That(UserMaybeAliveExtensions.Calls, Is.EqualTo(2));
        }
    }
}
