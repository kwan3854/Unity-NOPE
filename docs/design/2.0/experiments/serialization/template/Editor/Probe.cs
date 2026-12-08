// Batch-mode probe of Unity's serializer, Inspector and JSON utilities.
//   Phase 1: Unity -batchmode -projectPath <p> -executeMethod SerProbe.EditorProbe.Probe.Write -serOut <dir> -serLabel <name>
//            (no -quit: the method waits some editor frames for the UI Toolkit test and then exits by itself)
//   Phase 2: Unity -batchmode -quit -projectPath <p> -executeMethod SerProbe.EditorProbe.Probe.Read -serOut <dir> -serLabel <name>
//            (a fresh Editor process loads the assets phase 1 saved)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using SerProbe.EngineFree;
using SerProbe.Pkg;
using SerProbe.Pkg.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace SerProbe.EditorProbe
{
    public class ProbeWindow : EditorWindow { }

    // IMGUI window: OnGUI draws every probed property with EditorGUILayout.PropertyField.
    public class ImguiProbeWindow : EditorWindow
    {
        public static SerializedObject Target;
        public static string[] Paths;
        public static readonly List<string> Events = new List<string>();
        void OnGUI()
        {
            if (Target == null) return;
            Events.Add(Event.current.type.ToString());
            Target.Update();
            foreach (var p in Paths) { var sp = Target.FindProperty(p); if (sp != null) EditorGUILayout.PropertyField(sp, true); }
        }
    }

    public static class Probe
    {
        const string Gen = "Assets/Gen";
        const string PSo = Gen + "/ProbeSO.asset";
        const string PMb = Gen + "/ProbeMB.prefab";
        const string PLegacySo = Gen + "/Legacy.asset";
        const string PLegacyMb = Gen + "/Legacy.prefab";
        const string PMissing = Gen + "/Missing.asset";
        const string PScene = Gen + "/PrefabScene.unity";

        static StringBuilder s_sb;
        static string s_out, s_label;
        static void W(string line) => s_sb.AppendLine(line);
        static void W(params object[] cols) => s_sb.AppendLine(string.Join("\t", cols.Select(c => c == null ? "null" : JsonProbe.OneLine(c.ToString()))));

        static string Arg(string name, string fallback = null)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return fallback;
        }

        static void Step(string name, Action a)
        {
            try { a(); }
            catch (Exception e) { W("ERROR", name, e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n').FirstOrDefault()); }
        }

        static void Begin()
        {
            s_out = Arg("-serOut", "SerOut"); s_label = Arg("-serLabel", Application.unityVersion);
            Directory.CreateDirectory(s_out);
            s_sb = new StringBuilder();
            W("# unity " + Application.unityVersion + " / " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription + " / " + s_label);
        }
        static void Save(string file) { File.WriteAllText(Path.Combine(s_out, file), s_sb.ToString()); }

        // ============================================================================================================
        public static void Write()
        {
            Begin();
            EditorSettings.serializationMode = SerializationMode.ForceText;
            if (AssetDatabase.IsValidFolder(Gen)) AssetDatabase.DeleteAsset(Gen);
            AssetDatabase.CreateFolder("Assets", "Gen");

            GameObject targetPrefab = null; MyScriptableObject payload = null;
            Step("targets", () =>
            {
                var t = new GameObject("Target");
                targetPrefab = PrefabUtility.SaveAsPrefabAsset(t, Gen + "/Target.prefab");
                Object.DestroyImmediate(t);
                payload = ScriptableObject.CreateInstance<MyScriptableObject>();
                payload.payload = 7;
                AssetDatabase.CreateAsset(payload, Gen + "/Payload.asset");
            });

            // ---- F: what a brand-new instance holds (field initialisers run) ----
            Step("fresh", () => DumpValues("FRESH-SO", ScriptableObject.CreateInstance<ProbeSO>()));

            // ---- ScriptableObject: fill, save, dump, reload ----
            ProbeSO so = null;
            Step("so-fill", () =>
            {
                so = ScriptableObject.CreateInstance<ProbeSO>();
                Fill(so, targetPrefab, payload);
                AssetDatabase.CreateAsset(so, PSo);
                var sobj = new SerializedObject(so);
                SetThroughSerializedProperty(sobj, targetPrefab);
                EditorUtility.SetDirty(so);
                AssetDatabase.SaveAssets();
                DumpProps("SO", new SerializedObject(so));
                DumpValues("BEFORE-SO", so);
                CopyText(PSo, "yaml-ProbeSO.asset.txt");
            });
            Step("so-reload", () =>
            {
                AssetDatabase.ImportAsset(PSo, ImportAssetOptions.ForceUpdate);
                Resources.UnloadAsset(so);
                var so2 = AssetDatabase.LoadAssetAtPath<ProbeSO>(PSo);
                W("RELOAD-SO", "same managed instance after unload", ReferenceEquals(so, so2));
                DumpValues("RELOAD-SO", so2);
                so = so2;
            });

            // ---- MonoBehaviour in a prefab: fill, save, dump, reload ----
            Step("mb", () =>
            {
                var go = new GameObject("ProbeMBRoot");
                var mb = go.AddComponent<ProbeMB>();
                Fill(mb, targetPrefab, payload);
                SetThroughSerializedProperty(new SerializedObject(mb), targetPrefab);
                DumpProps("MB", new SerializedObject(mb));
                DumpValues("BEFORE-MB", mb);
                PrefabUtility.SaveAsPrefabAsset(go, PMb);
                Object.DestroyImmediate(go);
                CopyText(PMb, "yaml-ProbeMB.prefab.txt");
                AssetDatabase.ImportAsset(PMb, ImportAssetOptions.ForceUpdate);
                DumpValues("RELOAD-MB", AssetDatabase.LoadAssetAtPath<GameObject>(PMb).GetComponent<ProbeMB>());
            });

            // ---- F: a field added after the asset was saved (simulated by deleting its YAML lines) ----
            Step("legacy", () =>
            {
                string[] fFields = { "f_initSome", "f_noInit", "f_stringInit", "f_plainInit" };
                WriteText(PLegacySo, RemoveYamlKeys(File.ReadAllText(PSo), fFields));
                WriteText(PLegacyMb, RemoveYamlKeys(File.ReadAllText(PMb), fFields));
                AssetDatabase.ImportAsset(PLegacySo, ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset(PLegacyMb, ImportAssetOptions.ForceUpdate);
                CopyText(PLegacySo, "yaml-Legacy.asset.txt");
                DumpValues("LEGACY-SO", AssetDatabase.LoadAssetAtPath<ProbeSO>(PLegacySo), "f_");
                DumpValues("LEGACY-MB", AssetDatabase.LoadAssetAtPath<GameObject>(PLegacyMb).GetComponent<ProbeMB>(), "f_");
            });

            // ---- E: a [SerializeReference] type that no longer exists ----
            Step("missing", MissingTypeProbe);

            // ---- G ----
            Step("json", () => JsonProbe.Run(W));
            Step("editorjson", () => EditorJsonProbe(so, targetPrefab));

            // ---- H ----
            Step("prefab-overrides", PrefabOverrideProbe);
            Step("multi-object", MultiObjectProbe);

            // ---- drawers ----
            // Re-load: NewScene(Single) in the prefab probe unloads assets nothing in the scene references.
            Step("drawers", () => DrawerProbe(AssetDatabase.LoadAssetAtPath<ProbeSO>(PSo)));
            Save("probe-write.tsv");

            // UI Toolkit binds on the panel's update; give it editor frames, then exit.
            try { StartWindowProbe(AssetDatabase.LoadAssetAtPath<ProbeSO>(PSo)); }
            catch (Exception e)
            {
                W("ERROR", "uitk-window", e.GetType().Name + ": " + e.Message);
                Save("probe-uitk.tsv");
                EditorApplication.Exit(0);
            }
        }

        // ============================================================================================================
        public static void Read()
        {
            Begin();
            Step("read-so", () => DumpValues("READ-SO", AssetDatabase.LoadAssetAtPath<ProbeSO>(PSo)));
            Step("read-mb", () => DumpValues("READ-MB", AssetDatabase.LoadAssetAtPath<GameObject>(PMb).GetComponent<ProbeMB>()));
            Step("read-legacy", () => DumpValues("READ-LEGACY-SO", AssetDatabase.LoadAssetAtPath<ProbeSO>(PLegacySo), "f_"));
            Step("read-missing", () =>
            {
                var m = AssetDatabase.LoadAssetAtPath<ProbeSO>(PMissing);
                W("READ-MISSING", "HasManagedReferencesWithMissingTypes", SerializationUtility.HasManagedReferencesWithMissingTypes(m));
                DumpValues("READ-MISSING", m, "e_");
            });
            Save("probe-read.tsv");
        }

        // A ProbeSO asset written by another Editor version (cross-version.sh copies it in with this project's script GUID).
        public static void ReadForeign()
        {
            Begin();
            string path = Arg("-serAsset");
            Step("foreign", () =>
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var o = AssetDatabase.LoadAssetAtPath<ProbeSO>(path);
                W("FOREIGN", "asset", path + " loaded=" + (o != null));
                W("FOREIGN", "HasManagedReferencesWithMissingTypes", SerializationUtility.HasManagedReferencesWithMissingTypes(o));
                foreach (var t in SerializationUtility.GetManagedReferencesWithMissingTypes(o))
                    W("FOREIGN", "missing type", t.namespaceName + "." + t.className + ", " + t.assemblyName + " data=" + t.serializedData);
                DumpValues("FOREIGN", o);
                EditorUtility.SetDirty(o);
                AssetDatabase.SaveAssets();
            });
            Save("probe-foreign.tsv");
        }

        // ============================================================================================================
        static Opt<T> S<T>(T v) => new Opt<T>(v);

        static void Set(object o, string field, object value)
        {
            var f = o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f == null) { W("FILL", field, "no such field"); return; }
            f.SetValue(o, value); // also writes readonly fields: their serialisation is what is under test
        }

        static void Fill(object o, GameObject target, MyScriptableObject payload)
        {
            Set(o, "a_int", S(42));
            Set(o, "a_string", S("hello"));
            Set(o, "a_so", S(payload));
            Set(o, "a_class", S(new MySerializableClass { a = 1, s = "c" }));
            Set(o, "a_optOpt", S(S(3)));
            Set(o, "a_array", new[] { S(1), default, S(3) });
            Set(o, "a_list", new List<Opt<int>> { default, S(2) });
            Set(o, "a_optList", S(new List<int> { 1, 2 }));
            Set(o, "a_optArray", S(new[] { 4, 5 }));
            Set(o, "a_curve", S(AnimationCurve.Linear(0, 0, 1, 1)));
            Set(o, "a_inClass", new OptInClass { inner = S(8), s = S("in") });
            Set(o, "a_inStruct", new OptInStruct { inner = S(9), go = S(target) });
            Set(o, "a_deep11", S(S(S(S(S(S(S(S(S(S(S(11))))))))))));
            Node head = null; for (int i = 15; i >= 1; i--) head = new Node { v = i, next = head };
            Set(o, "a_recursive", head);
            Set(o, "a_stringSomeNull", S<string>(null));
            Set(o, "a_goSomeNull", S<GameObject>(null));
            Set(o, "a_private", S(77));
            Set(o, "b_readonlyStruct", new ROpt<int>(5));
            Set(o, "b_propPrivateSet", new PropOpt<int>(5));
            Set(o, "b_propInit", new InitOpt<int> { HasValue = true, Value = 5 });
            Set(o, "b_propGetOnly", new GetOnlyOpt<int>(5));
            Set(o, "b_condAttr", new CondOpt<int>(5));
            Set(o, "b_engineFreePublic", new EfOpt<int>(5));
            Set(o, "b_engineFreeCond", new EfCondOpt<int>(5));
            // C: values different from the initialisers, so a reload shows which fields were really written.
            Set(o, "c_privateNoAttr", 101); Set(o, "c_nonSerialized", 102); Set(o, "<c_property>k__BackingField", 105);
            Set(o, "c_privateWithAttr", 106); Set(o, "c_publicReadonly", 107); Set(o, "c_readonlyWithAttr", 108);
            Set(o, "<c_autoProp>k__BackingField", 109); Set(o, "c_protected", 110); Set(o, "c_internal", 111);
            Set(o, "d_nullableInt", (int?)5);
            Set(o, "d_nullableVec", (Vector3?)Vector3.one);
            Set(o, "d_nullableStruct", (MySerializableStruct?)new MySerializableStruct { a = 1, f = 2 });
            Set(o, "d_tuple", (1, "t"));
            Set(o, "d_kvp", new KeyValuePair<int, string>(1, "k"));
            Set(o, "d_dict", new Dictionary<int, string> { { 1, "a" }, { 2, "b" } });
            Set(o, "d_dictOpt", new Dictionary<string, Opt<int>> { { "x", S(1) }, { "y", default } });
            Set(o, "d_dictSF", new Dictionary<int, string> { { 1, "a" }, { 2, "b" } });
            Set(o, "d_dictOptSF", new Dictionary<string, Opt<int>> { { "x", S(1) }, { "y", default } });
            Set(o, "d_recClass", new RecClass { a = 1, b = "r" });
            Set(o, "d_recPos", new RecPos(2, "p"));
            Set(o, "d_recProp", new RecProp { A = 3, B = "q" });
#if UNITY_7000_0_OR_NEWER
            Set(o, "d_recStruct", new RecStruct { a = 4, b = "s" });
            Set(o, "d_recStructPos", new RecStructPos(5, "sp"));
#endif
            Set(o, "d_boxInt", new Box<int> { value = 4 });
            Set(o, "d_efPlainOptedIn", new EfPlainClass { x = 5 });
            Set(o, "d_efPlainControl", new EfPlainClass2 { x = 6 });
            Set(o, "e_efPlainOptedIn", new EfPlainClass { x = 7 });
            Set(o, "e_efPlainControl", new EfPlainClass2 { x = 8 });
            Set(o, "d_resIntString", Res<int, string>.Err("boom"));
            Set(o, "d_resGoErr", Res<GameObject, MyErrorEnum>.Ok(target));
            Set(o, "e_plain", new ThingA { a = 1 });
            Set(o, "e_generic", new Box<int> { value = 2 });
            Set(o, "e_objectClass", new ThingA { a = 3 });
            Set(o, "e_objectBoxedInt", 5);
            Set(o, "e_structBoxed", new StructThing { x = 6 });
            Set(o, "e_abstract", new ConcreteThing { s = "c" });
            Set(o, "e_list", new List<IThing> { new ThingA { a = 7 }, null, new Box<string> { value = "b" }, null });
            Set(o, "e_missing", new MissingSoon { z = 8 });
            var shared = new ThingA { a = 9 };
            Set(o, "e_shared1", shared); Set(o, "e_shared2", shared);
            Set(o, "e_optSome", new SomeRef<int> { value = 10 });
            Set(o, "dr_optB", new OptB<int> { hasValue = true, value = 1 });
            Set(o, "dr_pkgInt", new PkgOpt<int>(1));
            Set(o, "dr_pkgString", new PkgOpt<string>("p"));
        }

        static void SetThroughSerializedProperty(SerializedObject s, GameObject target)
        {
            void Prop(string path, Action<SerializedProperty> a)
            {
                var p = s.FindProperty(path);
                W("SP-SET", s.targetObject.GetType().Name + "." + path, p == null ? "property absent" : "ok");
                if (p != null) a(p);
            }
            Prop("a_float.hasValue", p => p.boolValue = true); Prop("a_float.value", p => p.floatValue = 1.5f);
            Prop("a_enum.hasValue", p => p.boolValue = true); Prop("a_enum.value", p => p.enumValueIndex = 2);
            Prop("a_vec3.hasValue", p => p.boolValue = true); Prop("a_vec3.value", p => p.vector3Value = new Vector3(1, 2, 3));
            Prop("a_go.hasValue", p => p.boolValue = true); Prop("a_go.value", p => p.objectReferenceValue = target);
            Prop("a_struct.hasValue", p => p.boolValue = true); Prop("a_struct.value.a", p => p.intValue = 3); Prop("a_struct.value.f", p => p.floatValue = 2.5f);
            Prop("dr_closedInt.hasValue", p => p.boolValue = true); Prop("dr_closedInt.value", p => p.intValue = 2);
            // B: shapes whose fields may not exist as serialized properties
            Prop("b_readonlyStruct.value", p => p.intValue = 6);
            Prop("b_propInit.<Value>k__BackingField", p => p.intValue = 6);
            Prop("b_propGetOnly.<Value>k__BackingField", p => p.intValue = 6);
            s.ApplyModifiedPropertiesWithoutUndo();
        }

        // ============================================================================================================
        static void DumpValues(string section, Object o, string prefix = null)
        {
            if (o == null) { W(section, "object", "null"); return; }
            foreach (var f in o.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (prefix != null && !f.Name.StartsWith(prefix)) continue;
                string v;
                try { v = Fmt.Of(f.GetValue(o)); } catch (Exception e) { v = "EXC " + e.GetType().Name; }
                W(section, f.Name, v);
            }
            if (prefix == null || prefix == "e_")
            {
                var f1 = o.GetType().GetField("e_shared1"); var f2 = o.GetType().GetField("e_shared2");
                if (f1 != null) W(section, "e_shared1 ReferenceEquals e_shared2", ReferenceEquals(f1.GetValue(o), f2.GetValue(o)));
            }
        }

        static void DumpProps(string label, SerializedObject s)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# " + Application.unityVersion + " " + label + ": every visible SerializedProperty (NextVisible(true))");
            sb.AppendLine("path\tpropertyType\ttype\tdepth\tisArray\thasVisibleChildren\tmanagedReferenceFullTypename");
            var it = s.GetIterator();
            int maxDepth = 0; string deepest = "";
            while (it.NextVisible(true))
            {
                string mr = it.propertyType == SerializedPropertyType.ManagedReference ? it.managedReferenceFullTypename : "";
                sb.AppendLine(it.propertyPath + "\t" + it.propertyType + "\t" + it.type + "\t" + it.depth + "\t" + it.isArray + "\t" + it.hasVisibleChildren + "\t" + mr);
                if (it.depth > maxDepth) { maxDepth = it.depth; deepest = it.propertyPath; }
            }
            File.WriteAllText(Path.Combine(s_out, "props-" + label + ".tsv"), sb.ToString());
            // Top level, hidden ones included: which fields exist at all.
            var top = new List<string>();
            it = s.GetIterator();
            if (it.Next(true)) do top.Add(it.name + ":" + it.propertyType); while (it.Next(false));
            W("PROPS-" + label, "top-level", string.Join(" ", top));
            W("PROPS-" + label, "max depth", maxDepth + " at " + deepest);
        }

        static void CopyText(string assetPath, string file) => File.Copy(assetPath, Path.Combine(s_out, file), true);
        static void WriteText(string assetPath, string text) => File.WriteAllText(assetPath, text);

        // Deletes "  key:" lines (two-space indent, MonoBehaviour level) together with their more-indented children.
        static string RemoveYamlKeys(string yaml, string[] keys)
        {
            var lines = yaml.Split('\n');
            var outp = new List<string>();
            bool skipping = false;
            foreach (var l in lines)
            {
                if (skipping)
                {
                    if (l.StartsWith("   ") || l.StartsWith("  - ")) continue; // child line
                    skipping = false;
                }
                if (keys.Any(k => l.StartsWith("  " + k + ":"))) { skipping = true; continue; }
                outp.Add(l);
            }
            return string.Join("\n", outp);
        }

        // ============================================================================================================
        static void MissingTypeProbe()
        {
            string yaml = File.ReadAllText(PSo);
            int n = Regex.Matches(yaml, "class: MissingSoon\\b").Count;
            W("MISSING", "occurrences of 'class: MissingSoon' in the saved YAML", n);
            WriteText(PMissing, Regex.Replace(yaml, "class: MissingSoon\\b", "class: MissingSoonRenamed"));
            AssetDatabase.ImportAsset(PMissing, ImportAssetOptions.ForceUpdate);
            var m = AssetDatabase.LoadAssetAtPath<ProbeSO>(PMissing);
            W("MISSING", "HasManagedReferencesWithMissingTypes", SerializationUtility.HasManagedReferencesWithMissingTypes(m));
            foreach (var t in SerializationUtility.GetManagedReferencesWithMissingTypes(m))
                W("MISSING", "missing type", t.namespaceName + "." + t.className + ", " + t.assemblyName + " rid=" + t.referenceId + " data=" + t.serializedData);
            DumpValues("MISSING", m, "e_");
            // Edit something else and save: is the unresolved reference data kept?
            var s = new SerializedObject(m);
            s.FindProperty("a_int.value").intValue = 43;
            s.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            string after = File.ReadAllText(PMissing);
            W("MISSING", "after an unrelated edit + save, YAML still names MissingSoonRenamed", after.Contains("MissingSoonRenamed"));
            CopyText(PMissing, "yaml-Missing-after-save.asset.txt");
            // Rename back: does the value come back?
            WriteText(PMissing, after.Replace("MissingSoonRenamed", "MissingSoon"));
            AssetDatabase.ImportAsset(PMissing, ImportAssetOptions.ForceUpdate);
            m = AssetDatabase.LoadAssetAtPath<ProbeSO>(PMissing);
            W("MISSING", "after renaming the type back: HasManagedReferencesWithMissingTypes", SerializationUtility.HasManagedReferencesWithMissingTypes(m));
            W("MISSING", "after renaming the type back: e_missing", Fmt.Of(m.e_missing));
            // Leave the asset broken for phase 2
            WriteText(PMissing, after);
            AssetDatabase.ImportAsset(PMissing, ImportAssetOptions.ForceUpdate);
        }

        // ============================================================================================================
        static void EditorJsonProbe(ProbeSO so, GameObject target)
        {
            void T(string name, Func<object> f)
            {
                string r; try { r = Fmt.Of(f()); } catch (Exception e) { r = "EXC " + e.GetType().Name + ": " + e.Message; }
                W("EDITORJSON", name, r);
            }
            T("EditorJsonUtility.ToJson Opt<int> Some(5)", () => EditorJsonUtility.ToJson(new Opt<int>(5)));
            T("EditorJsonUtility.ToJson Opt<GameObject> Some(prefab)", () => EditorJsonUtility.ToJson(new Opt<GameObject>(target)));
            T("JsonUtility.ToJson Opt<GameObject> Some(prefab)", () => JsonUtility.ToJson(new Opt<GameObject>(target)));
            T("EditorJsonUtility.ToJson ROpt<int> Some(5)", () => EditorJsonUtility.ToJson(new ROpt<int>(5)));
            T("EditorJsonUtility.FromJsonOverwrite boxed Opt<int>", () =>
            {
                object boxed = default(Opt<int>);
                EditorJsonUtility.FromJsonOverwrite("{\"hasValue\":true,\"value\":5}", boxed);
                return boxed;
            });
            string ej = EditorJsonUtility.ToJson(so, true);
            File.WriteAllText(Path.Combine(s_out, "editorjson-ProbeSO.json"), ej);
            string rj = JsonUtility.ToJson(so, true);
            File.WriteAllText(Path.Combine(s_out, "jsonutility-ProbeSO.json"), rj);
            var a = ScriptableObject.CreateInstance<ProbeSO>();
            EditorJsonUtility.FromJsonOverwrite(ej, a);
            DumpValues("EDITORJSON-RT-SO", a);
            var b = ScriptableObject.CreateInstance<ProbeSO>();
            JsonUtility.FromJsonOverwrite(rj, b);
            DumpValues("JSONUTILITY-RT-SO", b);
        }

        // ============================================================================================================
        static void PrefabOverrideProbe()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PMb);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var mb = inst.GetComponent<ProbeMB>();
            var s = new SerializedObject(mb);
            string[] watch = { "a_int", "a_int.hasValue", "a_int.value", "a_string", "a_string.hasValue", "a_string.value",
                               "a_go", "a_go.value", "a_array", "a_array.Array.size", "a_array.Array.data[1]", "a_array.Array.data[1].hasValue",
                               "e_plain", "e_plain.a" };
            void Flags(string when)
            {
                s.Update();
                foreach (var p in watch)
                {
                    var sp = s.FindProperty(p);
                    W("PREFAB", when + " | " + p, sp == null ? "absent" : "prefabOverride=" + sp.prefabOverride + " isDefaultOverride=" + sp.isDefaultOverride);
                }
            }
            W("PREFAB", "isPartOfPrefabInstance", PrefabUtility.IsPartOfPrefabInstance(mb));
            Flags("untouched");
            s.FindProperty("a_int.value").intValue = 99;
            s.FindProperty("a_string.hasValue").boolValue = false;
            s.FindProperty("a_array.Array.data[1].hasValue").boolValue = true;
            s.FindProperty("e_plain.a").intValue = 55;
            s.ApplyModifiedPropertiesWithoutUndo();
            Flags("after a_int.value=99, a_string.hasValue=false, a_array[1].hasValue=true, e_plain.a=55");
            foreach (var m in PrefabUtility.GetPropertyModifications(inst) ?? new PropertyModification[0])
                if (m.target is ProbeMB) W("PREFAB", "modification", m.propertyPath + " = " + m.value + (m.objectReference != null ? " ref=" + m.objectReference.name : ""));
            W("PREFAB", "instance a_int", Fmt.Of(mb.a_int));
            W("PREFAB", "instance a_string", Fmt.Of(mb.a_string));
            EditorSceneManager.SaveScene(scene, PScene);
            CopyText(PScene, "yaml-PrefabScene.unity.txt");
            // Revert the parent property: are both children reverted?
            PrefabUtility.RevertPropertyOverride(s.FindProperty("a_int"), InteractionMode.AutomatedAction);
            Flags("after RevertPropertyOverride(a_int)");
            W("PREFAB", "instance a_int after revert", Fmt.Of(mb.a_int));
            // Change the prefab asset: does the instance follow on the non-overridden child?
            var contents = PrefabUtility.LoadPrefabContents(PMb);
            var pmb = contents.GetComponent<ProbeMB>();
            pmb.a_string = new Opt<string>("changed-in-prefab");
            pmb.a_int = new Opt<int>(1000);
            PrefabUtility.SaveAsPrefabAsset(contents, PMb);
            PrefabUtility.UnloadPrefabContents(contents);
            W("PREFAB", "instance a_string after the prefab changed (hasValue overridden to false, value not overridden)", Fmt.Of(mb.a_string));
            W("PREFAB", "instance a_int after the prefab changed (no override left)", Fmt.Of(mb.a_int));
            // restore the prefab asset value for phase 2
            contents = PrefabUtility.LoadPrefabContents(PMb);
            contents.GetComponent<ProbeMB>().a_string = new Opt<string>("hello");
            contents.GetComponent<ProbeMB>().a_int = new Opt<int>(42);
            PrefabUtility.SaveAsPrefabAsset(contents, PMb);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        static void MultiObjectProbe()
        {
            var x = ScriptableObject.CreateInstance<ProbeSO>(); x.a_int = new Opt<int>(1);
            var y = ScriptableObject.CreateInstance<ProbeSO>(); y.a_int = default;
            var m = new SerializedObject(new Object[] { x, y });
            W("MULTI", "isEditingMultipleObjects", m.isEditingMultipleObjects);
            foreach (var p in new[] { "a_int", "a_int.hasValue", "a_int.value" })
                W("MULTI", "Some(1) vs None: " + p + ".hasMultipleDifferentValues", m.FindProperty(p).hasMultipleDifferentValues);
            m.FindProperty("a_int.value").intValue = 7;
            m.ApplyModifiedPropertiesWithoutUndo();
            W("MULTI", "after setting a_int.value=7 on both", Fmt.Of(x.a_int) + " / " + Fmt.Of(y.a_int));
            m.Update();
            W("MULTI", "then a_int.hasMultipleDifferentValues", m.FindProperty("a_int").hasMultipleDifferentValues);
            m.FindProperty("a_int.hasValue").boolValue = true;
            m.ApplyModifiedPropertiesWithoutUndo();
            W("MULTI", "after setting a_int.hasValue=true on both", Fmt.Of(x.a_int) + " / " + Fmt.Of(y.a_int));
            // Different types of the same generic definition cannot be multi-edited together; record the shared-type case only.
            var g1 = new SerializedObject(new Object[] { x, y });
            g1.FindProperty("a_string.value").stringValue = "multi";
            g1.ApplyModifiedPropertiesWithoutUndo();
            W("MULTI", "a_string after multi-set value only", Fmt.Of(x.a_string) + " / " + Fmt.Of(y.a_string));
        }

        // ============================================================================================================
        static readonly Type SAU = typeof(Editor).Assembly.GetType("UnityEditor.ScriptAttributeUtility");
        static readonly string[] DrawerPaths =
        {
            "a_int", "a_float", "a_string", "a_go", "a_so", "a_class", "a_struct", "a_optOpt", "a_optOpt.value", "a_array",
            "a_array.Array.data[0]", "a_list.Array.data[0]", "a_optList", "a_optArray", "a_curve", "a_inClass.inner", "a_inStruct.inner",
            "a_deep11", "a_private", "b_readonlyStruct", "b_propPrivateSet", "d_resIntString", "d_boxInt",
            "dr_optB", "dr_closedInt", "dr_closedString", "dr_gbox", "dr_intGBox", "dr_gboxNC", "dr_intGBoxNC",
            "dr_pkgInt", "dr_pkgString", "dr_pkg2Int", "e_generic", "e_optSome", "d_dictOpt", "d_dictOptSF"
        };

        static string Hits()
        {
            var r = string.Join(" ", DrawerLog.Hits.Select(h => h));
            DrawerLog.Hits.Clear();
            return r.Length == 0 ? "-" : r;
        }

        static void DrawerProbe(ProbeSO so)
        {
            var s = new SerializedObject(so);
            MethodInfo getFieldInfo = SAU?.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).FirstOrDefault(m => m.Name == "GetFieldInfoFromProperty");
            MethodInfo getDrawerType = SAU?.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).FirstOrDefault(m => m.Name == "GetDrawerTypeForType");
            MethodInfo getHandler = SAU?.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).FirstOrDefault(m => m.Name == "GetHandler" && m.GetParameters().Length == 1);
            W("DRAWER", "reflection", "SAU=" + (SAU != null) + " GetFieldInfoFromProperty=" + Sig(getFieldInfo) + " GetDrawerTypeForType=" + Sig(getDrawerType) + " GetHandler=" + Sig(getHandler));
            W("DRAWER", "columns", "path | static field type | GetDrawerTypeForType(type) | GetHandler(prop).propertyDrawer | EditorGUI.GetPropertyHeight + drawer hits | EditorGUI.PropertyField (IMGUI) hits | PropertyField.BindProperty (no panel) hits");
            foreach (var path in DrawerPaths)
            {
                var p = s.FindProperty(path);
                if (p == null) { W("DRAWER", path, "property absent"); continue; }
                string fieldType = "?", drawerForType = "?", handler = "?", height = "?", imgui = "?", uitk = "?";
                Type t = null;
                try
                {
                    var args = new object[] { p, null };
                    getFieldInfo?.Invoke(null, args);
                    t = args[1] as Type;
                    fieldType = t == null ? "null" : Nice(t);
                }
                catch (Exception e) { fieldType = "EXC " + e.InnerException?.Message; }
                try
                {
                    if (t != null && getDrawerType != null)
                    {
                        var ps = getDrawerType.GetParameters();
                        var args = new object[ps.Length];
                        args[0] = t;
                        for (int i = 1; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
                        drawerForType = (getDrawerType.Invoke(null, args) as Type)?.Name ?? "none";
                    }
                }
                catch (Exception e) { drawerForType = "EXC " + (e.InnerException ?? e).Message; }
                try
                {
                    var h = getHandler?.Invoke(null, new object[] { p });
                    if (h != null)
                    {
                        var pd = h.GetType().GetProperty("propertyDrawer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(h);
                        handler = pd?.GetType().Name ?? "none";
                    }
                }
                catch (Exception e) { handler = "EXC " + (e.InnerException ?? e).Message; }
                DrawerLog.Hits.Clear();
                try { height = EditorGUI.GetPropertyHeight(p, null, true) + " " + Hits(); } catch (Exception e) { height = "EXC " + e.Message; Hits(); }
                try { imgui = ImguiPropertyField(p); }
                catch (Exception e) { var x = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e; imgui = "EXC " + x.GetType().Name + ": " + x.Message; Hits(); }
                try
                {
                    var pf = new PropertyField(p.Copy());
                    pf.BindProperty(p.Copy());
                    uitk = Hits() + " children=" + pf.childCount + (pf.childCount > 0 ? " first=" + pf[0].GetType().Name + "#" + pf[0].name : "");
                }
                catch (Exception e) { uitk = "EXC " + e.GetType().Name + ": " + e.Message; Hits(); }
                W("DRAWER", path, fieldType + " | " + drawerForType + " | " + handler + " | " + height + " | " + imgui + " | " + uitk);
            }
        }

        static string Sig(MethodInfo m) => m == null ? "missing" : "(" + string.Join(",", m.GetParameters().Select(x => x.ParameterType.Name)) + ")";
        static string Nice(Type t) => t.IsGenericType ? t.Name.Split('`')[0] + "<" + string.Join(",", t.GetGenericArguments().Select(Nice)) + ">" : t.IsArray ? Nice(t.GetElementType()) + "[]" : t.Name;

        // Calls EditorGUI.PropertyField outside OnGUI by opening a GUI frame through the internal GUIUtility.BeginGUI.
        static string ImguiPropertyField(SerializedProperty p)
        {
            var begin = typeof(GUIUtility).GetMethod("BeginGUI", BindingFlags.Static | BindingFlags.NonPublic);
            var end = typeof(GUIUtility).GetMethod("EndGUI", BindingFlags.Static | BindingFlags.NonPublic);
            if (begin == null || end == null) return "BeginGUI/EndGUI not found";
            object[] Defaults(MethodInfo m) => m.GetParameters().Select(x => x.ParameterType.IsValueType ? Activator.CreateInstance(x.ParameterType) : null).ToArray();
            var saved = Event.current;
            Event.current = new Event { type = EventType.MouseMove };
            begin.Invoke(null, Defaults(begin));
            try { EditorGUI.PropertyField(new Rect(0, 0, 400, 400), p, true); }
            finally { end.Invoke(null, Defaults(end)); Event.current = saved; }
            return Hits();
        }

        // ============================================================================================================
        static int s_frames;
        static ProbeWindow s_win;
        static double s_start;

        static void StartWindowProbe(ProbeSO so)
        {
            s_sb = new StringBuilder();
            W("# unity " + Application.unityVersion + " UI Toolkit in an EditorWindow (InspectorElement + Bind)");
            DrawerLog.Hits.Clear();
            s_win = ScriptableObject.CreateInstance<ProbeWindow>();
            s_win.Show();
            var root = s_win.rootVisualElement;
            W("UITK", "window panel after Show()", root.panel != null);
            root.Add(new InspectorElement(so));
            var box = new VisualElement();
            var s = new SerializedObject(so);
            foreach (var path in DrawerPaths) { var p = s.FindProperty(path); if (p != null) box.Add(new PropertyField(p) { name = "pf-" + path }); }
            root.Add(box);
            box.Bind(s);
            ImguiProbeWindow.Target = new SerializedObject(so);
            ImguiProbeWindow.Paths = DrawerPaths;
            s_imgui = ScriptableObject.CreateInstance<ImguiProbeWindow>();
            s_imgui.Show();
            W("UITK", "hits right after Bind()", DrawerLog.Hits.Count);
            s_start = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        static ImguiProbeWindow s_imgui;
        static void Tick()
        {
            s_frames++;
            if (s_imgui != null && (s_frames == 10 || s_frames == 20))
            {
                s_imgui.Repaint();
                // A command event reaches OnGUI through the window's own event dispatch, repaint or not.
                s_imgui.SendEvent(EditorGUIUtility.CommandEvent("SerProbe"));
            }
            if (s_frames < 60 && EditorApplication.timeSinceStartup - s_start < 20) return;
            EditorApplication.update -= Tick;
            try
            {
                W("UITK", "frames waited", s_frames + " in " + (EditorApplication.timeSinceStartup - s_start).ToString("F1") + " s");
                W("IMGUI", "OnGUI events seen", string.Join(",", ImguiProbeWindow.Events.GroupBy(e => e).Select(g => g.Key + " x" + g.Count())));
                foreach (var g in DrawerLog.Hits.Where(h => h.Contains(".OnGUI@")).GroupBy(h => h)) W("IMGUI", "hit", g.Key + " x" + g.Count());
                var groups = DrawerLog.Hits.Where(h => !h.Contains(".OnGUI@") && !h.Contains(".GetPropertyHeight@")).GroupBy(h => h).Select(g => g.Key + " x" + g.Count());
                foreach (var g in groups) W("UITK", "hit", g);
                var pfs = s_win.rootVisualElement.Query<PropertyField>().ToList();
                W("UITK", "PropertyField elements in window", pfs.Count);
                foreach (var pf in pfs.Where(x => x.name != null && x.name.StartsWith("pf-")))
                    W("UITK", pf.name.Substring(3), "children=" + pf.childCount + (pf.childCount > 0 ? " first=" + pf[0].GetType().Name + "#" + pf[0].name : ""));
            }
            catch (Exception e) { W("ERROR", "uitk-tick", e.ToString()); }
            Save("probe-uitk.tsv");
            EditorApplication.Exit(0);
        }
    }
}
