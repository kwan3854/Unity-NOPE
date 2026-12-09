using NUnit.Framework;

// A compile test (#145): the kit's namespace is NOPE.Runtime.UnityKit. A namespace NOPE.Runtime.Unity would hide the
// root namespace Unity in every file whose namespace is under NOPE.Runtime: there the name Unity would find
// NOPE.Runtime.Unity first, so Unity.Collections.NativeArray<int>, or a using Unity.Mathematics; inside the namespace
// block, would fail with CS0234 where it compiled before. This file declares a stand-in root namespace,
// Unity.NopeStandIn, and names it from inside NOPE.Runtime.UserHelpers, as a user's helpers in a NOPE namespace would;
// in Unity it also names the real Unity.Collections.
namespace Unity.NopeStandIn
{
    internal static class StandInMarker
    {
        public const int Value = 145;
    }
}

namespace NOPE.Runtime.UserHelpers
{
    public sealed class RootUnityNamespaceTests
    {
        [Test]
        public void ARootUnityNamespace_ResolvesFromInsideNopeRuntime()
        {
            Assert.That(Unity.NopeStandIn.StandInMarker.Value, Is.EqualTo(145));
        }

#if UNITY_5_3_OR_NEWER
        [Test]
        [Category("UnityOnly")]
        public void UnityCollections_ResolvesFromInsideNopeRuntime()
        {
            var array = new Unity.Collections.NativeArray<int>(1, Unity.Collections.Allocator.Temp);
            try
            {
                array[0] = 145;

                Assert.That(array[0], Is.EqualTo(145));
            }
            finally
            {
                array.Dispose();
            }
        }
#endif
    }
}
