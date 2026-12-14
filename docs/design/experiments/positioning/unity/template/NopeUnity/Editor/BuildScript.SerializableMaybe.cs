// Writes the assets of the SerializableMaybe<T> round trip (#85; Bench/SerializableMaybeRoundTrip.cs) before each build:
// a prefab and two ScriptableObject assets, and a scene object that references them so that the build includes them.
// Copied by setup.sh into the variants that hold NOPE; without this file, the partial method does not exist.
using UnityEditor;
using UnityEngine;

namespace PositioningBench
{
    public static partial class BuildScript
    {
        private const string ProbeFolder = "Assets/SerializableMaybeProbe";

        static partial void PrepareScene(GameObject sceneRoot)
        {
            if (AssetDatabase.IsValidFolder(ProbeFolder)) AssetDatabase.DeleteAsset(ProbeFolder);
            AssetDatabase.CreateFolder("Assets", "SerializableMaybeProbe");

            var other = ScriptableObject.CreateInstance<SerializableMaybeProbeAsset>();
            AssetDatabase.CreateAsset(other, ProbeFolder + "/Other.asset");
            var asset = ScriptableObject.CreateInstance<SerializableMaybeProbeAsset>();
            AssetDatabase.CreateAsset(asset, ProbeFolder + "/Asset.asset");

            // The prefab references its own child and the asset.
            var root = new GameObject("SerializableMaybe prefab");
            var child = new GameObject("prefab child");
            child.transform.SetParent(root.transform, false);
            var probe = root.AddComponent<SerializableMaybeProbe>();
            probe.Write(ProbeFields.Written(child, asset));
            ToggleOnWithoutObject(probe);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, ProbeFolder + "/Probe.prefab", out bool saved);
            Object.DestroyImmediate(root);
            if (!saved) throw new System.InvalidOperationException("SaveAsPrefabAsset failed");

            // The asset references the prefab and the other asset.
            asset.Write(ProbeFields.Written(prefab, other));
            ToggleOnWithoutObject(asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();

            var roundTrip = sceneRoot.AddComponent<SerializableMaybeRoundTrip>();
            roundTrip.Prefab = prefab.GetComponent<SerializableMaybeProbe>();
            roundTrip.Asset = asset;
            roundTrip.Other = other;
        }

        // What the property drawer stores when the toggle is on and no object is assigned.
        private static void ToggleOnWithoutObject(Object holder)
        {
            var serialized = new SerializedObject(holder);
            SerializedProperty hasValue = serialized.FindProperty("Unassigned._hasValue");
            if (hasValue == null) throw new System.InvalidOperationException("Unassigned._hasValue not found");
            hasValue.boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
