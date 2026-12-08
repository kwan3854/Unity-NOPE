// Batch-mode entry points (all exit the Editor themselves):
//   -executeMethod FakeNull.EditorTools.FakeNullEditor.Setup        builds the scenes, prefab and assets (run once)
//   -executeMethod FakeNull.EditorTools.FakeNullEditor.RunEditMode  -fnOut <tsv> -fnLabel <name>
//   -executeMethod FakeNull.EditorTools.FakeNullEditor.RunPlayMode  -fnOut <tsv> -fnLabel <name> [-fnBenchOut <tsv>]
//   -executeMethod FakeNull.EditorTools.FakeNullEditor.RunPlayModeNoDomainReload  (same arguments)
//   -executeMethod FakeNull.EditorTools.FakeNullEditor.BuildPlayer  -fnBackend mono|il2cpp|coreclr -fnDev 0|1
//                                                                   -fnBuildOut <path.app> -fnReport <json>
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FakeNull.EditorTools
{
    public static class FakeNullEditor
    {
        private const string Dir = "Assets/FakeNull/Generated";
        private const string PrefabPath = "Assets/Resources/FakeNullHolder.prefab";
        private const string GoneSoPath = Dir + "/GoneSO.asset";
        private const string MatPath = Dir + "/Template.mat";
        private const string DanglingFileId = "4242424242424242";

        private static string Arg(string name) => FakeNullRunner.Arg(name);

        // ------------------------------------------------------------------ setup
        public static void Setup()
        {
            try
            {
                DoSetup();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(2);
            }
        }

        private static void DoSetup()
        {
            Directory.CreateDirectory(Dir);
            Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.Refresh();

            Shader shader = null;
            foreach (string s in new[] { "Sprites/Default", "Unlit/Color", "Standard", "Hidden/InternalErrorShader" })
                if ((shader = Shader.Find(s)) != null) break;
            if (shader == null) throw new Exception("no shader found for the material template");
            AssetDatabase.CreateAsset(new Material(shader), MatPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);

            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ProbeSO>(), GoneSoPath);
            var gone = AssetDatabase.LoadAssetAtPath<ProbeSO>(GoneSoPath);
            AssetDatabase.SaveAssets();

            // Prefab: saved once with Victim, then Victim is deleted inside the prefab contents and the prefab saved again.
            var root = new GameObject("PrefabHolder");
            var ph = root.AddComponent<RefHolder>();
            var pVictim = new GameObject("Victim");
            pVictim.transform.SetParent(root.transform);
            var pVictimPb = pVictim.AddComponent<ProbeBehaviour>();
            var pLive = new GameObject("LiveTarget");
            pLive.transform.SetParent(root.transform);
            Fill(ph, pVictim, pVictimPb, pLive, gone, mat);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            Object.DestroyImmediate(contents.transform.Find("Victim").gameObject);
            PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            PrefabUtility.UnloadPrefabContents(contents);

            // Main scene: same procedure.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var holderGo = new GameObject("SceneHolder");
            var sh = holderGo.AddComponent<RefHolder>();
            var victim = new GameObject("Victim");
            var victimPb = victim.AddComponent<ProbeBehaviour>();
            var live = new GameObject("LiveTarget");
            Fill(sh, victim, victimPb, live, gone, mat);
            if (!EditorSceneManager.SaveScene(scene, Probes.MainScenePath)) throw new Exception("SaveScene failed (1)");
            Object.DestroyImmediate(victim);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, Probes.MainScenePath)) throw new Exception("SaveScene failed (2)");

            var second = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Doomed").AddComponent<ProbeBehaviour>();
            new GameObject("Survivor").AddComponent<ProbeBehaviour>();
            if (!EditorSceneManager.SaveScene(second, Probes.SecondScenePath)) throw new Exception("SaveScene failed (3)");

            // The ScriptableObject asset that missingSo points to is deleted from the project.
            if (!AssetDatabase.DeleteAsset(GoneSoPath)) throw new Exception("DeleteAsset failed");

            // danglingGo: point the YAML at a local fileID that no object in the file has.
            PatchDangling(Probes.MainScenePath);
            PatchDangling(PrefabPath);
            AssetDatabase.ImportAsset(Probes.MainScenePath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(Probes.MainScenePath, true),
                new EditorBuildSettingsScene(Probes.SecondScenePath, true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("FakeNull setup done with shader " + shader.name);
        }

        private static void Fill(RefHolder h, GameObject victim, ProbeBehaviour victimPb, GameObject live, ProbeSO gone, Material mat)
        {
            h.missingGo = victim;
            h.missingMb = victimPb;
            h.missingSo = gone;
            h.liveGo = live;
            h.goList = new List<GameObject> { live, victim, null };
            h.goArray = new[] { live, victim, null };
            h.materialTemplate = mat;
        }

        private static void PatchDangling(string path)
        {
            string text = File.ReadAllText(path);
            string patched = Regex.Replace(text, @"danglingGo: \{fileID: 0\}", "danglingGo: {fileID: " + DanglingFileId + "}");
            if (patched == text) throw new Exception("danglingGo: {fileID: 0} not found in " + path);
            File.WriteAllText(path, patched);
        }

        // ------------------------------------------------------------------ edit mode
        public static void RunEditMode()
        {
            int code = 0;
            try
            {
                string outPath = Arg("-fnOut");
                string label = Arg("-fnLabel") ?? "editor-edit";
                EditorSceneManager.OpenScene(Probes.MainScenePath, OpenSceneMode.Single);
                var rec = new Recorder(label, "edit");
                var it = Probes.All(rec, false);
                while (it.MoveNext()) { }
                File.WriteAllText(outPath, FakeNullRunner.EnvHeader(label, "edit") + rec.Sb);
                Debug.Log("FakeNull: wrote " + rec.Rows + " rows to " + outPath);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                code = 2;
            }
            EditorApplication.Exit(code);
        }

        // ------------------------------------------------------------------ play mode
        public static void RunPlayMode()
        {
            EditorSettings.enterPlayModeOptionsEnabled = false; // default: domain and scene reload
            EditorSceneManager.OpenScene(Probes.MainScenePath, OpenSceneMode.Single);
            // FakeNullRunner.Boot ([RuntimeInitializeOnLoadMethod]) sees -fnOut, runs, and exits the Editor.
            EditorApplication.EnterPlaymode();
        }

        // Same, with "Enter Play Mode Options: Disable Domain Reload" (a common project setting).
        public static void RunPlayModeNoDomainReload()
        {
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene(Probes.MainScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        // ------------------------------------------------------------------ players
        public static void BuildPlayer()
        {
            int code = 1;
            try { code = DoBuild(); }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(code);
        }

        private static int DoBuild()
        {
            string backend = Arg("-fnBackend") ?? "il2cpp";
            bool dev = Arg("-fnDev") == "1";
            string output = Arg("-fnBuildOut") ?? "Build/FakeNull.app";
            string reportPath = Arg("-fnReport") ?? "Build/report.json";

            var target = NamedBuildTarget.Standalone;
            string backendName = backend == "mono" ? "Mono2x" : backend == "coreclr" ? "CoreCLR" : "IL2CPP";
            var impl = (ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), backendName);
            PlayerSettings.SetScriptingBackend(target, impl);
            if (PlayerSettings.GetScriptingBackend(target) != impl) throw new Exception("backend " + backendName + " not applied");
            PlayerSettings.SetIl2CppCompilerConfiguration(target, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.SetManagedStrippingLevel(target, backend == "il2cpp" ? ManagedStrippingLevel.Minimal : ManagedStrippingLevel.Disabled);
            PlayerSettings.productName = "FakeNull";
            PlayerSettings.companyName = "FakeNullProbe";
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.runInBackground = true;
#if UNITY_EDITOR_OSX && !UNITY_7000_0_OR_NEWER
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
#endif
            var options = new BuildPlayerOptions
            {
                scenes = new[] { Probes.MainScenePath, Probes.SecondScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = dev ? BuildOptions.Development : BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
            File.WriteAllText(reportPath,
                "{\n" +
                "  \"result\": \"" + s.result + "\",\n" +
                "  \"unity\": \"" + Application.unityVersion + "\",\n" +
                "  \"backend\": \"" + PlayerSettings.GetScriptingBackend(target) + "\",\n" +
                "  \"developmentBuild\": " + (dev ? "true" : "false") + ",\n" +
                "  \"il2cppCompilerConfiguration\": \"" + PlayerSettings.GetIl2CppCompilerConfiguration(target) + "\",\n" +
                "  \"il2cppCodeGeneration\": \"" + PlayerSettings.GetIl2CppCodeGeneration(target) + "\",\n" +
                "  \"managedStrippingLevel\": \"" + PlayerSettings.GetManagedStrippingLevel(target) + "\",\n" +
                "  \"editorCodeOptimization\": \"" + UnityEditor.Compilation.CompilationPipeline.codeOptimization + "\",\n" +
                "  \"totalErrors\": " + s.totalErrors + ",\n" +
                "  \"totalWarnings\": " + s.totalWarnings + ",\n" +
                "  \"buildSeconds\": " + s.totalTime.TotalSeconds.ToString("F1", inv) + "\n" +
                "}\n");
            Debug.Log("FakeNull build result: " + s.result + ", errors: " + s.totalErrors);
            return s.result == BuildResult.Succeeded ? 0 : 1;
        }
    }
}
