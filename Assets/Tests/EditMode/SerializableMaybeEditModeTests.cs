using System.IO;
using NOPE.Editor;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using NOPE.Tests.Suite.Maybes;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace NOPE.Tests.EditMode
{
    /// <summary>
    /// SerializableMaybe&lt;T&gt; in asset files (#85): a prefab and a ScriptableObject written to disk and read back, with
    /// int, string, enum, UnityEngine.Object and [Serializable] struct values, alone and in a List; unassigned and missing
    /// object references; and the property drawer of NOPE.Editor in IMGUI and UI Toolkit. The runtime round trips
    /// (Instantiate, JsonUtility) are in Assets/Tests/Suite/Maybe/SerializableMaybeTests.cs.
    /// </summary>
    [Category("UnityOnly")]
    public sealed class SerializableMaybeEditModeTests
    {
        private static readonly string[] SingleLineFields = { "Number", "Text", "Kind", "Target" };

        private string _folder;

        [SetUp]
        public void CreateFolder()
        {
            _folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets", "NopeSerializableMaybeTests"));
            Assert.That(_folder, Is.Not.Empty);
        }

        [TearDown]
        public void DeleteFolder()
        {
            if (!string.IsNullOrEmpty(_folder)) AssetDatabase.DeleteAsset(_folder);
        }

        [Test]
        public void Prefab_RoundTripsEveryField_ThroughTheFileAndAnInstance()
        {
            var path = _folder + "/Holder.prefab";
            var root = new GameObject("Holder");
            try
            {
                var child = new GameObject("Target");
                child.transform.SetParent(root.transform);
                root.AddComponent<SerializableMaybeHolder>().Fill(child, root);
                PrefabUtility.SaveAsPrefabAsset(root, path, out var saved);
                Assert.That(saved, Is.True, "SaveAsPrefabAsset");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            var yaml = File.ReadAllText(path);
            StringAssert.Contains("_hasValue: 1", yaml);
            StringAssert.Contains("_value: 42", yaml);
            StringAssert.Contains("_value: forty-two", yaml);

            var prefab = Reimport<GameObject>(path);
            SerializableMaybeSamples.AssertFilled(prefab.GetComponent<SerializableMaybeHolder>().Snapshot(), prefab.transform.Find("Target").gameObject, prefab);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                SerializableMaybeSamples.AssertFilled(instance.GetComponent<SerializableMaybeHolder>().Snapshot(), instance.transform.Find("Target").gameObject, instance);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void ScriptableObject_RoundTripsEveryField_ThroughTheFile()
        {
            var path = _folder + "/Holder.asset";
            var targetPath = _folder + "/Target.asset";
            var otherPath = _folder + "/Other.asset";
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SerializableMaybeAsset>(), targetPath);
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SerializableMaybeAsset>(), otherPath);
            var asset = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            asset.Fill(AssetDatabase.LoadAssetAtPath<SerializableMaybeAsset>(targetPath), AssetDatabase.LoadAssetAtPath<SerializableMaybeAsset>(otherPath));
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();

            var yaml = File.ReadAllText(path);
            StringAssert.Contains("_hasValue: 1", yaml);
            StringAssert.Contains("_value: 42", yaml);
            StringAssert.Contains(AssetDatabase.AssetPathToGUID(targetPath), yaml);

            var loaded = Reimport<SerializableMaybeAsset>(path);
            SerializableMaybeSamples.AssertFilled(loaded.Snapshot(),
                AssetDatabase.LoadAssetAtPath<SerializableMaybeAsset>(targetPath), AssetDatabase.LoadAssetAtPath<SerializableMaybeAsset>(otherPath));
        }

        [Test]
        public void Prefab_UnassignedObject_IsNone()
        {
            var path = _folder + "/Unassigned.prefab";
            var root = new GameObject("Unassigned");
            try
            {
                var holder = root.AddComponent<SerializableMaybeHolder>();
                holder.Target = new SerializableMaybe<Object>(null);
                holder.Targets.Add(new SerializableMaybe<Object>(null));
                PrefabUtility.SaveAsPrefabAsset(root, path, out var saved);
                Assert.That(saved, Is.True, "SaveAsPrefabAsset");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            StringAssert.Contains("_value: {fileID: 0}", File.ReadAllText(path));
            var loaded = Reimport<GameObject>(path).GetComponent<SerializableMaybeHolder>();
            Assert.That(loaded.Target.ToMaybe(), Is.EqualTo(Maybe<Object>.None));
            Assert.That(loaded.Targets.Count, Is.EqualTo(1));
            Assert.That(loaded.Targets[0].ToMaybe(), Is.EqualTo(Maybe<Object>.None));
        }

        [Test]
        public void ScriptableObject_ReferenceToADeletedAsset_IsNone()
        {
            var path = _folder + "/Missing.asset";
            var targetPath = _folder + "/Deleted.asset";
            var target = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            AssetDatabase.CreateAsset(target, targetPath);
            var asset = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            asset.Target = new SerializableMaybe<Object>(target);
            asset.Targets.Add(new SerializableMaybe<Object>(target));
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            Assert.That(asset.Target.ToMaybe().HasValue, Is.True, "precondition: the target exists");

            Assert.That(AssetDatabase.DeleteAsset(targetPath), Is.True, "DeleteAsset");
            Assert.That(asset.Target.ToMaybe(), Is.EqualTo(Maybe<Object>.None), "in memory");

            var loaded = Reimport<SerializableMaybeAsset>(path);
            Assert.That(loaded.Target.ToMaybe(), Is.EqualTo(Maybe<Object>.None), "read back: a missing reference");
            Assert.That(loaded.Targets[0].ToMaybe(), Is.EqualTo(Maybe<Object>.None), "read back, in a list");
        }

        [Test]
        public void ToggleOff_KeepsTheValue_AndToMaybeIsNone()
        {
            var asset = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            try
            {
                asset.Number = new SerializableMaybe<int>(5);
                var serialized = new SerializedObject(asset);
                var hasValue = serialized.FindProperty("Number").FindPropertyRelative(SerializableMaybeDrawer.HasValueName);
                var value = serialized.FindProperty("Number").FindPropertyRelative(SerializableMaybeDrawer.ValueName);
                Assert.That(hasValue.boolValue, Is.True);

                hasValue.boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(asset.Number.ToMaybe(), Is.EqualTo(Maybe<int>.None));
                Assert.That(value.intValue, Is.EqualTo(5), "the value stays");

                hasValue.boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(asset.Number.ToMaybe(), Is.EqualTo(Maybe<int>.From(5)));
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void Drawer_FieldNames_AreTheSerializedFieldsOfEveryKind()
        {
            var asset = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            try
            {
                asset.Fill(asset, asset);
                var serialized = new SerializedObject(asset);
                foreach (var name in new[] { "Number", "Text", "Kind", "Target", "Point", "Numbers.Array.data[0]", "Points.Array.data[1]" })
                {
                    var property = serialized.FindProperty(name);
                    Assert.That(property, Is.Not.Null, name);
                    Assert.That(property.FindPropertyRelative(SerializableMaybeDrawer.HasValueName), Is.Not.Null, name + "." + SerializableMaybeDrawer.HasValueName);
                    Assert.That(property.FindPropertyRelative(SerializableMaybeDrawer.ValueName), Is.Not.Null, name + "." + SerializableMaybeDrawer.ValueName);
                }
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void Drawer_IMGUI_IsUsedForEveryClosedType_OneLineForASimpleValue()
        {
            var asset = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            try
            {
                asset.Fill(asset, asset);
                var serialized = new SerializedObject(asset);
                var line = EditorGUIUtility.singleLineHeight;

                // Without the drawer an expanded struct takes three lines: its foldout, the toggle and the value.
                foreach (var name in SingleLineFields)
                {
                    var property = serialized.FindProperty(name);
                    property.isExpanded = true;
                    Assert.That(EditorGUI.GetPropertyHeight(property), Is.EqualTo(line), name);
                }

                var element = serialized.FindProperty("Numbers").GetArrayElementAtIndex(0);
                element.isExpanded = true;
                Assert.That(EditorGUI.GetPropertyHeight(element), Is.EqualTo(line), "a List element");

                // A value with children keeps its foldout: the height is the value's.
                var point = serialized.FindProperty("Point");
                point.isExpanded = true;
                var pointValue = point.FindPropertyRelative(SerializableMaybeDrawer.ValueName);
                pointValue.isExpanded = false;
                Assert.That(EditorGUI.GetPropertyHeight(point), Is.EqualTo(line), "Point, folded");
                pointValue.isExpanded = true;
                Assert.That(EditorGUI.GetPropertyHeight(point), Is.EqualTo(EditorGUI.GetPropertyHeight(pointValue, true)), "Point, unfolded");
                Assert.That(EditorGUI.GetPropertyHeight(point), Is.GreaterThan(line), "Point, unfolded");
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void Drawer_UIToolkit_ToggleAndValue_ValueDisabledWhileOff()
        {
            var asset = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            try
            {
                asset.Number = new SerializableMaybe<int>(5);
                asset.Text = SerializableMaybe<string>.None;
                var serialized = new SerializedObject(asset);
                var drawer = new SerializableMaybeDrawer();

                var on = drawer.CreatePropertyGUI(serialized.FindProperty("Number"));
                Assert.That(on.ClassListContains(SerializableMaybeDrawer.UssClassName), Is.True);
                var toggle = on.Q<Toggle>(className: SerializableMaybeDrawer.ToggleUssClassName);
                Assert.That(toggle, Is.Not.Null, "the toggle");
                Assert.That(toggle.bindingPath, Is.EqualTo("Number." + SerializableMaybeDrawer.HasValueName));
                var field = on.Q<PropertyField>(className: SerializableMaybeDrawer.ValueUssClassName);
                Assert.That(field, Is.Not.Null, "the value");
                Assert.That(field.bindingPath, Is.EqualTo("Number." + SerializableMaybeDrawer.ValueName));
                Assert.That(field.label, Is.EqualTo("Number"));
                Assert.That(field.enabledSelf, Is.True, "toggle on: the value is enabled");

                var off = drawer.CreatePropertyGUI(serialized.FindProperty("Text"));
                Assert.That(off.Q<PropertyField>(className: SerializableMaybeDrawer.ValueUssClassName).enabledSelf, Is.False, "toggle off: the value is disabled");
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        // Reads the file again: a loaded ScriptableObject is unloaded first (Unity cannot unload a prefab's GameObject, but
        // the forced import of a prefab reads the file).
        private static T Reimport<T>(string path) where T : Object
        {
            var inMemory = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (inMemory != null) Resources.UnloadAsset(inMemory);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            var loaded = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(loaded, Is.Not.Null, "load " + path);
            return loaded;
        }
    }
}
