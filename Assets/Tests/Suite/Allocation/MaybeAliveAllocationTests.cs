using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using NOPE.TestKit;
using NUnit.Framework;
#if UNITY_5_3_OR_NEWER
using NOPE.Tests.Suite.Maybes;
#endif

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// Zero-allocation assertions for Maybe Unity liveness helpers (FromAlive, WhereAlive, TryGetAlive).
    /// Excluded from API scan, coverage, and mutation metrics by namespace NOPE.Tests.Suite.Allocation.
    /// </summary>
    public sealed class MaybeAliveAllocationTests
    {
        private static readonly Maybe<int> SomeInt = Maybe<int>.From(42);
        private static readonly Maybe<int?> SomeNullableInt = Maybe<int?>.From(42);
        private static readonly Maybe<PlainAllocStruct?> SomeNullablePlainStruct = Maybe<PlainAllocStruct?>.From(new PlainAllocStruct { Value = 7 });
        private static readonly Maybe<string> SomeString = Maybe<string>.From("alive");
        private static readonly Maybe<string> NoneString = Maybe<string>.None;
        private static readonly IPlainAllocTarget PlainTarget = new PlainAllocTarget();
        private static readonly Maybe<IPlainAllocTarget> SomeInterface = Maybe<IPlainAllocTarget>.From(PlainTarget);
        private static readonly Maybe<object> SomeObject = Maybe<object>.From(PlainTarget);

        private Maybe<int> _intMaybeSink;
        private Maybe<int?> _nullableIntMaybeSink;
        private Maybe<PlainAllocStruct?> _nullablePlainStructMaybeSink;
        private Maybe<string> _stringMaybeSink;
        private Maybe<IPlainAllocTarget> _interfaceMaybeSink;
        private Maybe<object> _objectMaybeSink;
        private bool _boolSink;
        private int _intSink;
        private int? _nullableIntSink;
        private PlainAllocStruct? _nullablePlainStructSink;
        private string _stringSink;
        private IPlainAllocTarget _interfaceSink;
        private object _objectSink;

        [Test]
        public void FromAlive_Sync_DoesNotAllocate()
        {
            AllocAssert.Zero(() => _intMaybeSink = Maybe<int>.FromAlive(42), "Maybe<int>.FromAlive");
            AllocAssert.Zero(() => _nullableIntMaybeSink = Maybe<int?>.FromAlive(42), "Maybe<int?>.FromAlive (value)");
            AllocAssert.Zero(() => _nullableIntMaybeSink = Maybe<int?>.FromAlive(null), "Maybe<int?>.FromAlive (null)");
            AllocAssert.Zero(() => _nullablePlainStructMaybeSink = Maybe<PlainAllocStruct?>.FromAlive(new PlainAllocStruct { Value = 7 }), "Maybe<PlainAllocStruct?>.FromAlive (value)");
            AllocAssert.Zero(() => _nullablePlainStructMaybeSink = Maybe<PlainAllocStruct?>.FromAlive(null), "Maybe<PlainAllocStruct?>.FromAlive (null)");
            AllocAssert.Zero(() => _stringMaybeSink = Maybe<string>.FromAlive("alive"), "Maybe<string>.FromAlive (value)");
            AllocAssert.Zero(() => _stringMaybeSink = Maybe<string>.FromAlive(null), "Maybe<string>.FromAlive (null)");
            AllocAssert.Zero(() => _interfaceMaybeSink = Maybe<IPlainAllocTarget>.FromAlive(PlainTarget), "Maybe<IPlainAllocTarget>.FromAlive");
            AllocAssert.Zero(() => _objectMaybeSink = Maybe<object>.FromAlive(PlainTarget), "Maybe<object>.FromAlive");
        }

        [Test]
        public void WhereAlive_Sync_DoesNotAllocate()
        {
            AllocAssert.Zero(() => _intMaybeSink = SomeInt.WhereAlive(), "Maybe<int>.WhereAlive");
            AllocAssert.Zero(() => _nullableIntMaybeSink = SomeNullableInt.WhereAlive(), "Maybe<int?>.WhereAlive");
            AllocAssert.Zero(() => _nullablePlainStructMaybeSink = SomeNullablePlainStruct.WhereAlive(), "Maybe<PlainAllocStruct?>.WhereAlive");
            AllocAssert.Zero(() => _stringMaybeSink = SomeString.WhereAlive(), "Maybe<string>.WhereAlive (value)");
            AllocAssert.Zero(() => _stringMaybeSink = NoneString.WhereAlive(), "Maybe<string>.WhereAlive (None)");
            AllocAssert.Zero(() => _interfaceMaybeSink = SomeInterface.WhereAlive(), "Maybe<IPlainAllocTarget>.WhereAlive");
            AllocAssert.Zero(() => _objectMaybeSink = SomeObject.WhereAlive(), "Maybe<object>.WhereAlive");
        }

        [Test]
        public void TryGetAlive_Sync_DoesNotAllocate()
        {
            AllocAssert.Zero(() => _boolSink = SomeInt.TryGetAlive(out _intSink), "Maybe<int>.TryGetAlive");
            AllocAssert.Zero(() => _boolSink = SomeNullableInt.TryGetAlive(out _nullableIntSink), "Maybe<int?>.TryGetAlive");
            AllocAssert.Zero(() => _boolSink = SomeNullablePlainStruct.TryGetAlive(out _nullablePlainStructSink), "Maybe<PlainAllocStruct?>.TryGetAlive");
            AllocAssert.Zero(() => _boolSink = SomeString.TryGetAlive(out _stringSink), "Maybe<string>.TryGetAlive (value)");
            AllocAssert.Zero(() => _boolSink = NoneString.TryGetAlive(out _stringSink), "Maybe<string>.TryGetAlive (None)");
            AllocAssert.Zero(() => _boolSink = SomeInterface.TryGetAlive(out _interfaceSink), "Maybe<IPlainAllocTarget>.TryGetAlive");
            AllocAssert.Zero(() => _boolSink = SomeObject.TryGetAlive(out _objectSink), "Maybe<object>.TryGetAlive");
        }

#if UNITY_5_3_OR_NEWER
        private UnityEngine.GameObject _liveGo;
        private UnityEngine.GameObject _deadGo;
        private IMaybeAliveTestTarget _liveUnityInterface;
        private IMaybeAliveTestTarget _deadUnityInterface;
        private object _liveUnityObject;
        private object _deadUnityObject;
        private Maybe<UnityEngine.GameObject> _liveGoMaybe;
        private Maybe<UnityEngine.GameObject> _deadGoMaybe;
        private Maybe<IMaybeAliveTestTarget> _liveUnityInterfaceMaybe;
        private Maybe<IMaybeAliveTestTarget> _deadUnityInterfaceMaybe;
        private Maybe<object> _liveUnityObjectMaybe;
        private Maybe<object> _deadUnityObjectMaybe;
        private Maybe<UnityEngine.GameObject> _goMaybeSink;
        private Maybe<IMaybeAliveTestTarget> _unityInterfaceMaybeSink;
        private UnityEngine.GameObject _goSink;
        private IMaybeAliveTestTarget _unityInterfaceSink;

        [Test]
        [Category("UnityOnly")]
        public void UnityObject_LiveAndDestroyed_Helpers_DoNotAllocate()
        {
            _liveGo = new UnityEngine.GameObject("nope-alloc-live");
            _deadGo = new UnityEngine.GameObject("nope-alloc-dead");
            try
            {
                var liveComp = _liveGo.AddComponent<MaybeAliveTestBehaviour>();
                var deadComp = _deadGo.AddComponent<MaybeAliveTestBehaviour>();

                _liveUnityInterface = liveComp;
                _deadUnityInterface = deadComp;
                _liveUnityObject = liveComp;
                _deadUnityObject = deadComp;

                _liveGoMaybe = Maybe<UnityEngine.GameObject>.From(_liveGo);
                _deadGoMaybe = Maybe<UnityEngine.GameObject>.From(_deadGo);
                _liveUnityInterfaceMaybe = Maybe<IMaybeAliveTestTarget>.From(liveComp);
                _deadUnityInterfaceMaybe = Maybe<IMaybeAliveTestTarget>.From(deadComp);
                _liveUnityObjectMaybe = Maybe<object>.From(liveComp);
                _deadUnityObjectMaybe = Maybe<object>.From(deadComp);

                UnityEngine.Object.DestroyImmediate(_deadGo);

                AllocAssert.Zero(() => _goMaybeSink = Maybe<UnityEngine.GameObject>.FromAlive(_liveGo), "FromAlive (live GameObject)");
                AllocAssert.Zero(() => _goMaybeSink = Maybe<UnityEngine.GameObject>.FromAlive(_deadGo), "FromAlive (destroyed GameObject)");
                AllocAssert.Zero(() => _goMaybeSink = _liveGoMaybe.WhereAlive(), "WhereAlive (live GameObject)");
                AllocAssert.Zero(() => _goMaybeSink = _deadGoMaybe.WhereAlive(), "WhereAlive (destroyed GameObject)");
                AllocAssert.Zero(() => _boolSink = _liveGoMaybe.TryGetAlive(out _goSink), "TryGetAlive (live GameObject)");
                AllocAssert.Zero(() => _boolSink = _deadGoMaybe.TryGetAlive(out _goSink), "TryGetAlive (destroyed GameObject)");

                AllocAssert.Zero(() => _unityInterfaceMaybeSink = Maybe<IMaybeAliveTestTarget>.FromAlive(_liveUnityInterface), "FromAlive (live interface)");
                AllocAssert.Zero(() => _unityInterfaceMaybeSink = Maybe<IMaybeAliveTestTarget>.FromAlive(_deadUnityInterface), "FromAlive (destroyed interface)");
                AllocAssert.Zero(() => _unityInterfaceMaybeSink = _liveUnityInterfaceMaybe.WhereAlive(), "WhereAlive (live interface)");
                AllocAssert.Zero(() => _unityInterfaceMaybeSink = _deadUnityInterfaceMaybe.WhereAlive(), "WhereAlive (destroyed interface)");
                AllocAssert.Zero(() => _boolSink = _liveUnityInterfaceMaybe.TryGetAlive(out _unityInterfaceSink), "TryGetAlive (live interface)");
                AllocAssert.Zero(() => _boolSink = _deadUnityInterfaceMaybe.TryGetAlive(out _unityInterfaceSink), "TryGetAlive (destroyed interface)");

                AllocAssert.Zero(() => _objectMaybeSink = Maybe<object>.FromAlive(_liveUnityObject), "FromAlive (live object)");
                AllocAssert.Zero(() => _objectMaybeSink = Maybe<object>.FromAlive(_deadUnityObject), "FromAlive (destroyed object)");
                AllocAssert.Zero(() => _objectMaybeSink = _liveUnityObjectMaybe.WhereAlive(), "WhereAlive (live object)");
                AllocAssert.Zero(() => _objectMaybeSink = _deadUnityObjectMaybe.WhereAlive(), "WhereAlive (destroyed object)");
                AllocAssert.Zero(() => _boolSink = _liveUnityObjectMaybe.TryGetAlive(out _objectSink), "TryGetAlive (live object)");
                AllocAssert.Zero(() => _boolSink = _deadUnityObjectMaybe.TryGetAlive(out _objectSink), "TryGetAlive (destroyed object)");
            }
            finally
            {
                if (_liveGo != null)
                    UnityEngine.Object.DestroyImmediate(_liveGo);
                if (_deadGo != null)
                    UnityEngine.Object.DestroyImmediate(_deadGo);
            }
        }
#endif

        private interface IPlainAllocTarget
        {
        }

        private sealed class PlainAllocTarget : IPlainAllocTarget
        {
        }

        private struct PlainAllocStruct
        {
            public int Value;
        }
    }
}
