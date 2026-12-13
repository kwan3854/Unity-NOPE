using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using NOPE.TestKit;
using NUnit.Framework;
using NOPE.Tests.Suite.Maybes;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// Zero-allocation assertions for SerializableMaybe&lt;T&gt;.ToMaybe (#85): 0 B per conversion, for each kind of value
    /// the round-trip tests serialize. Excluded from API scan, coverage, and mutation metrics by namespace
    /// NOPE.Tests.Suite.Allocation.
    /// </summary>
    public sealed class SerializableMaybeAllocationTests
    {
        private SerializableMaybe<int> _number = new SerializableMaybe<int>(42);
        private SerializableMaybe<int> _noNumber = SerializableMaybe<int>.None;
        private SerializableMaybe<string> _text = new SerializableMaybe<string>("text");
        private SerializableMaybe<string> _nullText = new SerializableMaybe<string>(null);
        private SerializableMaybe<SerializableMaybeKind> _kind = new SerializableMaybe<SerializableMaybeKind>(SerializableMaybeKind.First);
        private SerializableMaybe<SerializableMaybePoint> _point = new SerializableMaybe<SerializableMaybePoint>(new SerializableMaybePoint(1, "p"));

        private Maybe<int> _numberSink;
        private Maybe<string> _textSink;
        private Maybe<SerializableMaybeKind> _kindSink;
        private Maybe<SerializableMaybePoint> _pointSink;

        [Test]
        public void ToMaybe_DoesNotAllocate()
        {
            AllocAssert.Zero(() => _numberSink = _number.ToMaybe(), "SerializableMaybe<int>.ToMaybe (value)");
            AllocAssert.Zero(() => _numberSink = _noNumber.ToMaybe(), "SerializableMaybe<int>.ToMaybe (None)");
            AllocAssert.Zero(() => _textSink = _text.ToMaybe(), "SerializableMaybe<string>.ToMaybe (value)");
            AllocAssert.Zero(() => _textSink = _nullText.ToMaybe(), "SerializableMaybe<string>.ToMaybe (null)");
            AllocAssert.Zero(() => _kindSink = _kind.ToMaybe(), "SerializableMaybe<enum>.ToMaybe");
            AllocAssert.Zero(() => _pointSink = _point.ToMaybe(), "SerializableMaybe<struct>.ToMaybe");
        }

#if UNITY_5_3_OR_NEWER
        private SerializableMaybe<UnityEngine.Object> _liveTarget;
        private SerializableMaybe<UnityEngine.Object> _deadTarget;
        private SerializableMaybe<UnityEngine.Object> _unassignedTarget = new SerializableMaybe<UnityEngine.Object>(null);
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
