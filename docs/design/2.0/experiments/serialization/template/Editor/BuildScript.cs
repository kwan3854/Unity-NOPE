// Builds the player check: a scene with PlayerHolder and a PlayerSO asset, macOS arm64, release (non-development).
//   Unity -batchmode -quit -projectPath <p> -executeMethod SerProbe.EditorProbe.BuildScript.Build
//         -serBackend IL2CPP|CoreCLR -serStrip Minimal|High -serBuildOut <path.app> -serReport <file>
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SerProbe.EditorProbe
{
    public static class BuildScript
    {
        static string Arg(string name, string fallback)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return fallback;
        }

        static void FillSo(PlayerSO s, GameObject go)
        {
            s.p_int = new Opt<int>(42);
            s.p_string = new Opt<string>("hello");
            s.p_go = new Opt<GameObject>(go);
            s.p_struct = new Opt<MySerializableStruct>(new MySerializableStruct { a = 3, f = 1.5f });
            s.p_none = default;
            s.p_res = Res<int, string>.Err("boom");
            s.p_array = new[] { new Opt<int>(1), default };
            s.p_list = new List<Opt<string>> { new Opt<string>("a"), default };
            s.p_sr = new Box<int> { value = 5 };
            s.p_dict = new Dictionary<int, string> { { 1, "one" } };
        }

        public static void Build()
        {
            string backend = Arg("-serBackend", "IL2CPP");
            string strip = Arg("-serStrip", "Minimal");
            string output = Arg("-serBuildOut", "Build/SerProbe.app");
            string reportPath = Arg("-serReport", "Build/report.txt");

            EditorSettings.serializationMode = SerializationMode.ForceText;
            if (!AssetDatabase.IsValidFolder("Assets/PlayerGen")) AssetDatabase.CreateFolder("Assets", "PlayerGen");
            var t = new GameObject("PlayerTarget");
            var targetPrefab = PrefabUtility.SaveAsPrefabAsset(t, "Assets/PlayerGen/PlayerTarget.prefab");
            UnityEngine.Object.DestroyImmediate(t);

            var so = ScriptableObject.CreateInstance<PlayerSO>();
            FillSo(so, targetPrefab);
            AssetDatabase.DeleteAsset("Assets/PlayerGen/PlayerSO.asset");
            AssetDatabase.CreateAsset(so, "Assets/PlayerGen/PlayerSO.asset");
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sceneTarget = new GameObject("SceneTarget");
            var holderGo = new GameObject("Holder");
            var h = holderGo.AddComponent<PlayerHolder>();
            h.p_int = new Opt<int>(42);
            h.p_string = new Opt<string>("hello");
            h.p_go = new Opt<GameObject>(sceneTarget);
            h.p_struct = new Opt<MySerializableStruct>(new MySerializableStruct { a = 3, f = 1.5f });
            h.p_none = default;
            h.p_res = Res<int, string>.Err("boom");
            h.p_array = new[] { new Opt<int>(1), default };
            h.p_list = new List<Opt<string>> { new Opt<string>("a"), default };
            h.p_sr = new Box<int> { value = 5 };
            h.p_dict = new Dictionary<int, string> { { 1, "one" } };
            h.p_so = so;
            const string scenePath = "Assets/PlayerGen/PlayerScene.unity";
            EditorSceneManager.SaveScene(scene, scenePath);

            var target = NamedBuildTarget.Standalone;
            PlayerSettings.SetScriptingBackend(target, (ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), backend));
            PlayerSettings.SetManagedStrippingLevel(target, (ManagedStrippingLevel)Enum.Parse(typeof(ManagedStrippingLevel), strip));
            PlayerSettings.SetIl2CppCompilerConfiguration(target, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.productName = "SerProbe";
            PlayerSettings.companyName = "SerProbe";
            PlayerSettings.SplashScreen.show = false;
#if UNITY_EDITOR_OSX && !UNITY_7000_0_OR_NEWER
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
#endif
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            var sum = report.summary;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
            File.WriteAllText(reportPath,
                "result=" + sum.result + "\nunity=" + Application.unityVersion + "\nbackend=" + PlayerSettings.GetScriptingBackend(target)
                + "\nstripping=" + PlayerSettings.GetManagedStrippingLevel(target) + "\nil2cppCompilerConfiguration=" + PlayerSettings.GetIl2CppCompilerConfiguration(target)
                + "\nil2cppCodeGeneration=" + PlayerSettings.GetIl2CppCodeGeneration(target) + "\ndevelopment=false\nerrors=" + sum.totalErrors
                + "\nsizeBytes=" + sum.totalSize + "\nseconds=" + sum.totalTime.TotalSeconds.ToString("F0") + "\n");
            Debug.Log("SerProbe build result: " + sum.result);
            EditorApplication.Exit(sum.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
