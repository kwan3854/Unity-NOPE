using System.IO;
using System.Reflection;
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

                // Simulate the Inspector state: toggle on (_hasValue = true) with no Object assigned.
                var serialized = new SerializedObject(holder);
                serialized.FindProperty("Target").FindPropertyRelative(SerializableMaybeDrawer.HasValueName).boolValue = true;
                serialized.FindProperty("Targets").GetArrayElementAtIndex(0).FindPropertyRelative(SerializableMaybeDrawer.HasValueName).boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path, out var saved);
                Assert.That(saved, Is.True, "SaveAsPrefabAsset");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            var yaml = File.ReadAllText(path);
            StringAssert.Contains("_hasValue: 1", yaml);
            StringAssert.Contains("_value: {fileID: 0}", yaml);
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
                foreach (var name in new[] { "Number", "Text", "Kind", "Target", "Point", "Payload", "Numbers.Array.data[0]", "Points.Array.data[1]", "Payloads.Array.data[1]" })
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

                // A value with children (struct or [Serializable] class) keeps its foldout: the height is the value's.
                foreach (var compositeName in new[] { "Point", "Payload" })
                {
                    var composite = serialized.FindProperty(compositeName);
                    composite.isExpanded = true;
                    var compositeValue = composite.FindPropertyRelative(SerializableMaybeDrawer.ValueName);
                    compositeValue.isExpanded = false;
                    Assert.That(EditorGUI.GetPropertyHeight(composite), Is.EqualTo(line), compositeName + ", folded");
                    compositeValue.isExpanded = true;
                    Assert.That(EditorGUI.GetPropertyHeight(composite), Is.EqualTo(EditorGUI.GetPropertyHeight(compositeValue, true)), compositeName + ", unfolded");
                    Assert.That(EditorGUI.GetPropertyHeight(composite), Is.GreaterThan(line), compositeName + ", unfolded");
                }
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

        [Test]
        public void Drawer_UIToolkit_UpdatesEnabled_OnToggleUndoAndPrefabRevert()
        {
            var prefabPath = _folder + "/DrawerRevert.prefab";
            var source = new GameObject("DrawerRevert");
            GameObject instance = null;
            var panelOwner = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            var panel = CreateEditorPanel(panelOwner);
            try
            {
                var sourceHolder = source.AddComponent<SerializableMaybeHolder>();
                sourceHolder.Number = SerializableMaybe<int>.None;
                var prefab = PrefabUtility.SaveAsPrefabAsset(source, prefabPath, out var saved);
                Assert.That(saved, Is.True, "SaveAsPrefabAsset");
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var holder = instance.GetComponent<SerializableMaybeHolder>();

                var serialized = new SerializedObject(holder);
                var drawer = new SerializableMaybeDrawer();
                var root = drawer.CreatePropertyGUI(serialized.FindProperty("Number"));
                panel.visualTree.Add(root);
                Assert.That(root.panel, Is.SameAs(panel), "precondition: attached to an Editor UI Toolkit panel");
                root.Bind(serialized);
                PumpBindings(panel);

                var toggle = root.Q<Toggle>(className: SerializableMaybeDrawer.ToggleUssClassName);
                var field = root.Q<PropertyField>(className: SerializableMaybeDrawer.ValueUssClassName);
                Assert.That(field.enabledSelf, Is.False, "initial prefab state: toggle off");

                // User turns the toggle on via the bound Toggle (Undo-recorded).
                Undo.IncrementCurrentGroup();
                toggle.value = true;
                PumpBindings(panel);
                Assert.That(field.enabledSelf, Is.True, "toggle turned on: field enabled");

                // Undo restores toggle off.
                Undo.PerformUndo();
                PumpBindings(panel);
                Assert.That(field.enabledSelf, Is.False, "after Undo: field disabled");

                // Redo turns toggle back on (creating a prefab override on _hasValue).
                Undo.PerformRedo();
                PumpBindings(panel);
                Assert.That(field.enabledSelf, Is.True, "after Redo: field enabled");

                // Prefab Revert restores _hasValue to false from the prefab.
                serialized.Update();
                var hasValueProp = serialized.FindProperty("Number").FindPropertyRelative(SerializableMaybeDrawer.HasValueName);
                Assert.That(hasValueProp.prefabOverride, Is.True, "precondition: _hasValue is overridden on instance");
                PrefabUtility.RevertPropertyOverride(hasValueProp, InteractionMode.AutomatedAction);
                PumpBindings(panel);
                Assert.That(field.enabledSelf, Is.False, "after Prefab Revert: field disabled");
            }
            finally
            {
                (panel as System.IDisposable)?.Dispose();
                Object.DestroyImmediate(panelOwner);
                if (instance != null) Object.DestroyImmediate(instance);
                Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void Drawer_UIToolkit_MultiObject_UpdatesEnabled_OnMixedUndoAndSecondaryChange()
        {
            var a = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            var b = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            var panelOwner = ScriptableObject.CreateInstance<SerializableMaybeAsset>();
            var panel = CreateEditorPanel(panelOwner);
            try
            {
                // Start mixed: A on, B off -> value field must be enabled.
                a.Number = new SerializableMaybe<int>(1);
                b.Number = SerializableMaybe<int>.None;

                var serialized = new SerializedObject(new Object[] { a, b });
                var drawer = new SerializableMaybeDrawer();
                var root = drawer.CreatePropertyGUI(serialized.FindProperty("Number"));
                panel.visualTree.Add(root);
                Assert.That(root.panel, Is.SameAs(panel), "precondition: attached to an Editor UI Toolkit panel");
                root.Bind(serialized);
                PumpBindings(panel);

                var toggle = root.Q<Toggle>(className: SerializableMaybeDrawer.ToggleUssClassName);
                var field = root.Q<PropertyField>(className: SerializableMaybeDrawer.ValueUssClassName);
                Assert.That(toggle.showMixedValue, Is.True, "precondition: toggle displays mixed state");
                Assert.That(field.enabledSelf, Is.True, "initial mixed (A on, B off): field enabled");

                // Set both off through the toggle, then Undo back to mixed (A on, B off).
                // Unity suppresses ChangeEvent<bool> when syncing a mixed property, so the drawer must re-enable it.
                Undo.IncrementCurrentGroup();
                toggle.value = false;
                PumpBindings(panel);
                Assert.That(toggle.showMixedValue, Is.False, "both off: toggle not mixed");
                Assert.That(field.enabledSelf, Is.False, "both off: field disabled");

                Undo.PerformUndo();
                PumpBindings(panel);
                Assert.That(toggle.showMixedValue, Is.True, "after Undo back to mixed: toggle mixed again");
                Assert.That(field.enabledSelf, Is.True, "after Undo back to mixed: field re-enabled");

                // Flip to mixed (A off, B on), then change only secondary target B to off while A stays off.
                SetHasValue(a, false);
                SetHasValue(b, true);
                serialized.SetIsDifferentCacheDirty();
                PumpBindings(panel);
                Assert.That(toggle.showMixedValue, Is.True, "mixed (A off, B on): toggle mixed");
                Assert.That(field.enabledSelf, Is.True, "mixed (A off, B on): field enabled");

                Undo.IncrementCurrentGroup();
                SetHasValue(b, false);
                serialized.SetIsDifferentCacheDirty();
                PumpBindings(panel);
                Assert.That(toggle.showMixedValue, Is.False, "secondary target B turned off: toggle not mixed");
                Assert.That(field.enabledSelf, Is.False, "secondary target B turned off (both off): field disabled");

                // Undo restores only secondary target B to on while A stays off (all off -> mixed).
                // A standalone SerializedObject has no InspectorWindow calling Editor.OnForceReloadInspector(),
                // so invalidate its multi-object diff cache the same way InspectorWindow does after Undo/Redo.
                Undo.PerformUndo();
                serialized.SetIsDifferentCacheDirty();
                PumpBindings(panel);
                Assert.That(toggle.showMixedValue, Is.True, "after Undo on secondary target B: toggle mixed");
                Assert.That(field.enabledSelf, Is.True, "after Undo on secondary target B (mixed): field re-enabled");

                // Redo turns only secondary target B back off while A stays off (mixed -> all off).
                Undo.PerformRedo();
                serialized.SetIsDifferentCacheDirty();
                PumpBindings(panel);
                Assert.That(toggle.showMixedValue, Is.False, "after Redo on secondary target B: toggle not mixed");
                Assert.That(field.enabledSelf, Is.False, "after Redo on secondary target B (both off): field disabled");
            }
            finally
            {
                (panel as System.IDisposable)?.Dispose();
                Object.DestroyImmediate(panelOwner);
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }

        private static void SetHasValue(Object target, bool hasValue)
        {
            var so = new SerializedObject(target);
            so.FindProperty("Number").FindPropertyRelative(SerializableMaybeDrawer.HasValueName).boolValue = hasValue;
            so.ApplyModifiedProperties();
        }

        private static IPanel CreateEditorPanel(ScriptableObject owner)
        {
            var panelType = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.Panel");
            var factory = panelType?.GetMethod("CreateEditorPanel", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(factory, Is.Not.Null, "Panel.CreateEditorPanel");
            var panel = (IPanel)factory.Invoke(null, new object[] { owner });
            Assert.That(panel, Is.Not.Null, "editor panel instance");
            return panel;
        }

        private static void PumpBindings(IPanel panel)
        {
            var panelType = panel.GetType();
            var scheduler = panelType.GetProperty("scheduler", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(panel);
            var updateScheduled = scheduler?.GetType().GetMethod("UpdateScheduledEvents", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var updateBindings = panelType.GetMethod("UpdateBindings", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var updateDataBinding = panelType.GetMethod("UpdateDataBinding", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(updateBindings, Is.Not.Null, "Panel.UpdateBindings");

            // VisualTreeBindingsUpdater throttles polling to every 100 ms unless disableBindingsThrottling is enabled.
            // In Unity 6, SerializedObjectBindingBase.Update only calls ResetUpdate() (clearing wasUpdated) on a
            // throttled tick, so each unthrottled pump is followed by a throttled tick to mirror real Editor frames.
            // Unity 6 runs SerializedObjectBindingContextUpdater in VisualTreeUpdatePhase.DataBinding (UpdateDataBinding),
            // while Unity 2022.3 runs it in VisualTreeUpdatePhase.Bindings (UpdateBindings).
            var updaterType = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.VisualTreeBindingsUpdater");
            var throttling = updaterType?.GetProperty("disableBindingsThrottling", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            var previous = throttling != null ? (bool)throttling.GetValue(null) : false;
            try
            {
                for (var i = 0; i < 2; i++)
                {
                    throttling?.SetValue(null, true);
                    updateScheduled?.Invoke(scheduler, null);
                    updateBindings.Invoke(panel, null);
                    updateDataBinding?.Invoke(panel, null);

                    throttling?.SetValue(null, false);
                    updateBindings.Invoke(panel, null);
                    updateDataBinding?.Invoke(panel, null);
                }
            }
            finally
            {
                throttling?.SetValue(null, previous);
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
