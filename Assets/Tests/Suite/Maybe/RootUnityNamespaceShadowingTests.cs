using NUnit.Framework;

// Stand-in root Unity.* namespace so this compile guard runs on plain .NET as well as Unity (#145, #148).
namespace Unity.NopeShadowCheck
{
    public static class Sentinel
    {
        public const int Value = 42;
    }
}

// Declared under NOPE.Runtime.* on purpose: if any NOPE assembly adds a namespace segment named
// exactly "Unity" (e.g. NOPE.Runtime.Unity), unqualified "Unity.*" lookups inside NOPE.Runtime.*
// resolve to NOPE.Runtime.Unity and fail to compile with CS0234.
namespace NOPE.Runtime.Core.Maybe
{
    internal static class RootUnityNamespaceShadowProbe
    {
        public static int ReadStandInRootUnityNamespace() => Unity.NopeShadowCheck.Sentinel.Value;

#if UNITY_5_3_OR_NEWER
        public static Unity.Collections.Allocator ReadUnityCollectionsAllocator() => Unity.Collections.Allocator.Temp;
#endif
    }
}

namespace NOPE.Tests.Suite.Maybes
{
    public sealed class RootUnityNamespaceShadowingTests
    {
        [Test]
        public void RootUnityNamespace_IsNotShadowedInsideNopeRuntimeNamespace()
        {
            Assert.That(NOPE.Runtime.Core.Maybe.RootUnityNamespaceShadowProbe.ReadStandInRootUnityNamespace(), Is.EqualTo(42));
#if UNITY_5_3_OR_NEWER
            Assert.That(NOPE.Runtime.Core.Maybe.RootUnityNamespaceShadowProbe.ReadUnityCollectionsAllocator(), Is.EqualTo(Unity.Collections.Allocator.Temp));
#endif
        }
    }
}
