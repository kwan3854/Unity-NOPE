using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// SerializableMaybe&lt;T&gt;, the optional value that Unity serializes (#85): its conversion to Maybe&lt;T&gt; on
    /// every runtime, and in Unity its round trips through Unity's serialization (Instantiate, JsonUtility) and the
    /// liveness of an object value. The asset round trips (a prefab and a ScriptableObject file) are EditMode tests
    /// (Assets/Tests/EditMode/SerializableMaybeEditModeTests.cs).
    /// </summary>
    public sealed class SerializableMaybeTests
    {
        [Test]
        public void ToMaybe_ToggleOn_ReturnsTheValue()
        {
            Assert.That(new SerializableMaybe<int>(42).ToMaybe(), Is.EqualTo(Maybe<int>.From(42)));
            Assert.That(new SerializableMaybe<int>(0).ToMaybe(), Is.EqualTo(Maybe<int>.From(0)));
            Assert.That(new SerializableMaybe<string>("text").ToMaybe(), Is.EqualTo(Maybe<string>.From("text")));
            Assert.That(new SerializableMaybe<string>("").ToMaybe(), Is.EqualTo(Maybe<string>.From("")));
            Assert.That(new SerializableMaybe<SerializableMaybeKind>(SerializableMaybeKind.Zero).ToMaybe(),
                Is.EqualTo(Maybe<SerializableMaybeKind>.From(SerializableMaybeKind.Zero)));
            var point = new SerializableMaybePoint(3, "p");
            Assert.That(new SerializableMaybe<SerializableMaybePoint>(point).ToMaybe(), Is.EqualTo(Maybe<SerializableMaybePoint>.From(point)));
            Assert.That(new SerializableMaybe<int?>(7).ToMaybe(), Is.EqualTo(Maybe<int?>.From(7)));
        }

        [Test]
        public void ToMaybe_ToggleOff_IsNone_AndNoneIsDefault()
        {
            Assert.That(default(SerializableMaybe<int>).ToMaybe(), Is.EqualTo(Maybe<int>.None));
            Assert.That(SerializableMaybe<int>.None.ToMaybe(), Is.EqualTo(Maybe<int>.None));
            Assert.That(SerializableMaybe<string>.None.ToMaybe(), Is.EqualTo(Maybe<string>.None));
            Assert.That(SerializableMaybe<SerializableMaybePoint>.None.ToMaybe(), Is.EqualTo(Maybe<SerializableMaybePoint>.None));
            Assert.That(SerializableMaybe<int>.None, Is.EqualTo(default(SerializableMaybe<int>)));
        }

        [Test]
        public void ToMaybe_ToggleOnWithNull_IsNone()
        {
            Assert.That(new SerializableMaybe<string>(null).ToMaybe(), Is.EqualTo(Maybe<string>.None));
            Assert.That(new SerializableMaybe<object>(null).ToMaybe(), Is.EqualTo(Maybe<object>.None));
            Assert.That(new SerializableMaybe<int?>(null).ToMaybe(), Is.EqualTo(Maybe<int?>.None));
        }

#if UNITY_5_3_OR_NEWER
        // ---- Unity: serialization and liveness (EditMode and PlayMode, Mono and IL2CPP) ----------

        [Test]
        [Category("UnityOnly")]
        public void Instantiate_GameObject_CopiesEveryField_AndRemapsReferencesIntoTheCopy()
        {
            var root = new UnityEngine.GameObject("nope-serializable-maybe-root");
            UnityEngine.GameObject copy = null;
            try
            {
                var child = new UnityEngine.GameObject("Target");
                child.transform.SetParent(root.transform);
                root.AddComponent<SerializableMaybeHolder>().Fill(child, root);

                copy = UnityEngine.Object.Instantiate(root);
                var copied = copy.GetComponent<SerializableMaybeHolder>();
                SerializableMaybeSamples.AssertFilled(copied.Snapshot(), copy.transform.Find("Target").gameObject, copy);
            }
            finally
            {
                if (copy != null) UnityEngine.Object.DestroyImmediate(copy);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        [Category("UnityOnly")]
        public void Instantiate_ScriptableObject_CopiesEveryField()
        {
            var asset = UnityEngine.ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            var target = UnityEngine.ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            var other = new UnityEngine.GameObject("nope-serializable-maybe-other");
            SerializableMaybeAsset copy = null;
            try
            {
                asset.Fill(target, other);
                copy = UnityEngine.Object.Instantiate(asset);
                Assert.That(copy, Is.Not.SameAs(asset));
                SerializableMaybeSamples.AssertFilled(copy.Snapshot(), target, other);
            }
            finally
            {
                if (copy != null) UnityEngine.Object.DestroyImmediate(copy);
                UnityEngine.Object.DestroyImmediate(asset);
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(other);
            }
        }

        [Test]
        [Category("UnityOnly")]
        public void JsonUtility_RoundTripsEveryField()
        {
            var asset = UnityEngine.ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            var read = UnityEngine.ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            var target = UnityEngine.ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            var other = new UnityEngine.GameObject("nope-serializable-maybe-json");
            try
            {
                asset.Fill(target, other);
                var json = UnityEngine.JsonUtility.ToJson(asset);
                StringAssert.Contains("\"_hasValue\":true", json);
                UnityEngine.JsonUtility.FromJsonOverwrite(json, read);
                SerializableMaybeSamples.AssertFilled(read.Snapshot(), target, other);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
                UnityEngine.Object.DestroyImmediate(read);
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(other);
            }
        }

        [Test]
        [Category("UnityOnly")]
        public void ToMaybe_DestroyedObject_IsNone_AtEachCall()
        {
            var holderObject = new UnityEngine.GameObject("nope-serializable-maybe-destroyed");
            var target = new UnityEngine.GameObject("Target");
            try
            {
                var holder = holderObject.AddComponent<SerializableMaybeHolder>();
                holder.Target = new SerializableMaybe<UnityEngine.Object>(target);
                holder.Targets.Add(new SerializableMaybe<UnityEngine.Object>(target));
                Assert.That(holder.Target.ToMaybe().Value, Is.SameAs(target));

                UnityEngine.Object.DestroyImmediate(target);

                Assert.That(holder.Target.ToMaybe(), Is.EqualTo(Maybe<UnityEngine.Object>.None));
                Assert.That(holder.Targets[0].ToMaybe(), Is.EqualTo(Maybe<UnityEngine.Object>.None));
            }
            finally
            {
                if (target != null) UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(holderObject);
            }
        }

        [Test]
        [Category("UnityOnly")]
        public void ToMaybe_UnassignedObject_IsNone_AfterUnitySerializedIt()
        {
            var root = new UnityEngine.GameObject("nope-serializable-maybe-unassigned");
            UnityEngine.GameObject copy = null;
            try
            {
                var holder = root.AddComponent<SerializableMaybeHolder>();
                holder.Target = new SerializableMaybe<UnityEngine.Object>(null);
                holder.Targets.Add(new SerializableMaybe<UnityEngine.Object>(null));
                Assert.That(holder.Target.ToMaybe(), Is.EqualTo(Maybe<UnityEngine.Object>.None));

                // The copy's fields are what Unity deserialized: in the Editor an unassigned object field may hold a
                // placeholder that compares equal to null, in a player a null reference. Both are None.
                copy = UnityEngine.Object.Instantiate(root);
                var copied = copy.GetComponent<SerializableMaybeHolder>();
                Assert.That(copied.Target.ToMaybe(), Is.EqualTo(Maybe<UnityEngine.Object>.None));
                Assert.That(copied.Targets.Count, Is.EqualTo(1));
                Assert.That(copied.Targets[0].ToMaybe(), Is.EqualTo(Maybe<UnityEngine.Object>.None));
            }
            finally
            {
                if (copy != null) UnityEngine.Object.DestroyImmediate(copy);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
#endif
    }
}
