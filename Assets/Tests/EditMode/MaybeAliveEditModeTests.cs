using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using NOPE.Tests.Suite.Maybes;
using NUnit.Framework;
using UnityEngine;

namespace NOPE.Tests.EditMode
{
    /// <summary>
    /// Unity EditMode tests for Maybe liveness helpers using real <see cref="Object.DestroyImmediate(Object)"/>.
    /// </summary>
    [Category("UnityOnly")]
    public sealed class MaybeAliveEditModeTests
    {
        [Test]
        public void FromAlive_EditMode_LiveAndDestroyedGameObject_TreatsDestroyedAsNone_AndExistingFromUnchanged()
        {
            var go = new GameObject("nope-editmode-from");
            try
            {
                var alive = Maybe<GameObject>.FromAlive(go);
                Assert.That(alive.HasValue, Is.True);
                Assert.That(alive.Value, Is.SameAs(go));

                Object.DestroyImmediate(go);
                Assert.That(go == null, Is.True);

                var dead = Maybe<GameObject>.FromAlive(go);
                Assert.That(dead.HasValue, Is.False);
                Assert.That(dead == Maybe<GameObject>.None, Is.True);
                Assert.That(dead.GetHashCode(), Is.EqualTo(0));

                var legacy = Maybe<GameObject>.From(go);
                Assert.That(legacy.HasValue, Is.True);
                Assert.That(legacy == Maybe<GameObject>.None, Is.False);
            }
            finally
            {
                if (go != null)
                    Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WhereAlive_AndTryGetAlive_EditMode_DestroyedGameObject_ChecksAtUseWithoutCaching()
        {
            var go = new GameObject("nope-editmode-where");
            try
            {
                var maybe = Maybe<GameObject>.From(go);
                Assert.That(maybe.WhereAlive().HasValue, Is.True);
                Assert.That(maybe.TryGetAlive(out var aliveOut), Is.True);
                Assert.That(aliveOut, Is.SameAs(go));

                Object.DestroyImmediate(go);

                var filtered = maybe.WhereAlive();
                Assert.That(filtered.HasValue, Is.False);
                Assert.That(filtered == Maybe<GameObject>.None, Is.True);
                Assert.That(filtered.GetHashCode(), Is.EqualTo(0));

                var outVal = go;
                Assert.That(maybe.TryGetAlive(out outVal), Is.False);
                Assert.That(ReferenceEquals(outVal, null), Is.True);

                // Original Maybe<T> equality is unchanged.
                Assert.That(maybe.HasValue, Is.True);
                Assert.That(maybe == Maybe<GameObject>.None, Is.False);
            }
            finally
            {
                if (go != null)
                    Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WhereAlive_AndTryGetAlive_EditMode_DestroyedComponent_AndDestroyedGameObjectThroughComponent()
        {
            var host1 = new GameObject("nope-editmode-comp-only");
            var host2 = new GameObject("nope-editmode-go-through-comp");
            try
            {
                var comp1 = host1.AddComponent<MaybeAliveTestBehaviour>();
                Assert.That(comp1 != null, Is.True, "precondition: runtime MonoBehaviour attached in EditMode");
                var maybeComp1 = Maybe<MaybeAliveTestBehaviour>.From(comp1);
                Assert.That(maybeComp1.WhereAlive().HasValue, Is.True);
                Assert.That(maybeComp1.TryGetAlive(out var liveComp1), Is.True);
                Assert.That(liveComp1, Is.SameAs(comp1));

                Object.DestroyImmediate(comp1);

                Assert.That(Maybe<MaybeAliveTestBehaviour>.FromAlive(comp1).HasValue, Is.False);
                Assert.That(maybeComp1.WhereAlive() == Maybe<MaybeAliveTestBehaviour>.None, Is.True);
                Assert.That(maybeComp1.TryGetAlive(out var outComp1), Is.False);
                Assert.That(ReferenceEquals(outComp1, null), Is.True);
                Assert.That(Maybe<GameObject>.From(host1).WhereAlive().HasValue, Is.True);

                var comp2 = host2.AddComponent<MaybeAliveTestBehaviour>();
                Assert.That(comp2 != null, Is.True);
                var transform2 = host2.transform;
                var maybeComp2 = Maybe<MaybeAliveTestBehaviour>.From(comp2);
                var maybeTransform2 = Maybe<Transform>.From(transform2);
                Assert.That(maybeComp2.WhereAlive().HasValue, Is.True);
                Assert.That(maybeTransform2.WhereAlive().HasValue, Is.True);

                Object.DestroyImmediate(host2);

                Assert.That(maybeComp2.WhereAlive() == Maybe<MaybeAliveTestBehaviour>.None, Is.True);
                Assert.That(maybeComp2.TryGetAlive(out _), Is.False);
                Assert.That(maybeTransform2.WhereAlive() == Maybe<Transform>.None, Is.True);
                Assert.That(maybeTransform2.TryGetAlive(out _), Is.False);
            }
            finally
            {
                if (host1 != null)
                    Object.DestroyImmediate(host1);
                if (host2 != null)
                    Object.DestroyImmediate(host2);
            }
        }

        [Test]
        public void WhereAlive_AndTryGetAlive_EditMode_InterfaceAndObjectTypedUnityObject_AndUserEqualsOverride()
        {
            var host = new GameObject("nope-editmode-interface");
            try
            {
                var comp = host.AddComponent<MaybeAliveTestBehaviour>();
                Assert.That(comp != null, Is.True, "precondition: runtime MonoBehaviour attached in EditMode");
                var viaInterface = Maybe<IMaybeAliveTestTarget>.From(comp);
                var viaObject = Maybe<object>.From(comp);

                Assert.That(viaInterface.WhereAlive().HasValue, Is.True);
                Assert.That(viaObject.WhereAlive().HasValue, Is.True);

                Object.DestroyImmediate(host);

                Assert.That(comp.Equals(null), Is.False);
                Assert.That(Maybe<IMaybeAliveTestTarget>.FromAlive(comp) == Maybe<IMaybeAliveTestTarget>.None, Is.True);
                Assert.That(Maybe<object>.FromAlive(comp) == Maybe<object>.None, Is.True);
                Assert.That(viaInterface.WhereAlive() == Maybe<IMaybeAliveTestTarget>.None, Is.True);
                Assert.That(viaObject.WhereAlive() == Maybe<object>.None, Is.True);

                IMaybeAliveTestTarget outIface = comp;
                Assert.That(viaInterface.TryGetAlive(out outIface), Is.False);
                Assert.That(ReferenceEquals(outIface, null), Is.True);

                object outObj = comp;
                Assert.That(viaObject.TryGetAlive(out outObj), Is.False);
                Assert.That(ReferenceEquals(outObj, null), Is.True);

                var plainFakeNull = new PlainFakeNullEditModeTarget();
                Assert.That(plainFakeNull.Equals(null), Is.True);
                Assert.That(Maybe<IMaybeAliveTestTarget>.FromAlive(plainFakeNull).Value, Is.SameAs(plainFakeNull));
                Assert.That(Maybe<IMaybeAliveTestTarget>.From(plainFakeNull).WhereAlive().Value, Is.SameAs(plainFakeNull));
                Assert.That(Maybe<IMaybeAliveTestTarget>.From(plainFakeNull).TryGetAlive(out var plainOut), Is.True);
                Assert.That(plainOut, Is.SameAs(plainFakeNull));
            }
            finally
            {
                if (host != null)
                    Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void WhereAlive_AndTryGetAlive_EditMode_DestroyedScriptableObject()
        {
            var asset = ScriptableObject.CreateInstance<ScriptableObject>();
            try
            {
                var maybe = Maybe<ScriptableObject>.From(asset);
                Assert.That(maybe.WhereAlive().HasValue, Is.True);

                Object.DestroyImmediate(asset);

                Assert.That(Maybe<ScriptableObject>.FromAlive(asset) == Maybe<ScriptableObject>.None, Is.True);
                Assert.That(maybe.WhereAlive() == Maybe<ScriptableObject>.None, Is.True);
                Assert.That(maybe.TryGetAlive(out var outAsset), Is.False);
                Assert.That(ReferenceEquals(outAsset, null), Is.True);
            }
            finally
            {
                if (asset != null)
                    Object.DestroyImmediate(asset);
            }
        }

        private sealed class PlainFakeNullEditModeTarget : IMaybeAliveTestTarget
        {
            public int Tag => 1;

            public override bool Equals(object obj) => obj is null || ReferenceEquals(this, obj);

            public override int GetHashCode() => 0;
        }
    }
}
