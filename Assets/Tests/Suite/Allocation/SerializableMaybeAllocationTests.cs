#if UNITY_5_3_OR_NEWER
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using NOPE.TestKit;
using NUnit.Framework;
#endif

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// SerializableMaybe&lt;T&gt;.ToMaybe (#85) of a Unity object, alive, destroyed or unassigned: 0 B per conversion. The
    /// other values are cases of the catalogue (MaybeAllocationTests.SerializableMaybe_Allocation). Excluded from API scan,
    /// coverage, and mutation metrics by namespace NOPE.Tests.Suite.Allocation.
    /// </summary>
    public sealed class SerializableMaybeAllocationTests
    {
#if UNITY_5_3_OR_NEWER
        private SerializableMaybe<UnityEngine.Object> _liveTarget;
        private SerializableMaybe<UnityEngine.Object> _deadTarget;
        private SerializableMaybe<UnityEngine.Object> _unassignedTarget;
        private SerializableMaybe<UnityEngine.GameObject> _liveGameObject;
        private Maybe<UnityEngine.Object> _targetSink;
        private Maybe<UnityEngine.GameObject> _gameObjectSink;

        [Test]
        [Category("UnityOnly")]
        public void ToMaybe_UnityObject_LiveDestroyedAndUnassigned_DoesNotAllocate()
        {
            var live = new UnityEngine.GameObject("nope-alloc-serializable-live");
            var dead = new UnityEngine.GameObject("nope-alloc-serializable-dead");
            try
            {
                _liveTarget = new SerializableMaybe<UnityEngine.Object>(live);
                _deadTarget = new SerializableMaybe<UnityEngine.Object>(dead);
                // Toggle on (_hasValue = true) with no object assigned so ToMaybe() exercises FromAlive.
                _unassignedTarget = UnityEngine.JsonUtility.FromJson<SerializableMaybe<UnityEngine.Object>>("{\"_hasValue\":true}");
                Assert.That(_unassignedTarget.ToMaybe().HasNoValue, Is.True, "precondition: unassigned target is None");
                _liveGameObject = new SerializableMaybe<UnityEngine.GameObject>(live);
                UnityEngine.Object.DestroyImmediate(dead);

                AllocAssert.Zero(() => _targetSink = _liveTarget.ToMaybe(), "SerializableMaybe<Object>.ToMaybe (live)");
                AllocAssert.Zero(() => _targetSink = _deadTarget.ToMaybe(), "SerializableMaybe<Object>.ToMaybe (destroyed)");
                AllocAssert.Zero(() => _targetSink = _unassignedTarget.ToMaybe(), "SerializableMaybe<Object>.ToMaybe (unassigned)");
                AllocAssert.Zero(() => _gameObjectSink = _liveGameObject.ToMaybe(), "SerializableMaybe<GameObject>.ToMaybe (live)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(live);
                if (dead != null) UnityEngine.Object.DestroyImmediate(dead);
            }
        }
#endif
    }
}
