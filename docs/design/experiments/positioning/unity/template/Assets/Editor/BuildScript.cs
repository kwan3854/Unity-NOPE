// Batch-mode player build for the positioning experiment.
// -executeMethod PositioningBench.BuildScript.Build -benchBackend il2cpp|mono|coreclr -benchStrip disabled|minimal|low|medium|high
// (mono exists up to Unity 6.x, coreclr from Unity 7; "disabled" stripping is only valid for mono)
//   -benchDefines "A;B" -benchOut <path to .app> -benchReport <json>
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PositioningBench
{
    public static partial class BuildScript
    {
        public static void Build()
        {
            string[] args = Environment.GetCommandLineArgs();
            string backend = Arg(args, "-benchBackend", "il2cpp");
            string strip = Arg(args, "-benchStrip", "minimal");
            string defines = Arg(args, "-benchDefines", "");
            string output = Arg(args, "-benchOut", "Build/Bench.app");
            string reportPath = Arg(args, "-benchReport", "Build/report.json");

            var target = NamedBuildTarget.Standalone;
            // Parsed by name so that one script compiles on Unity 6 (Mono2x, IL2CPP) and Unity 7 (CoreCLR, IL2CPP).
            string backendName = backend == "mono" ? "Mono2x" : backend == "coreclr" ? "CoreCLR" : "IL2CPP";
            PlayerSettings.SetScriptingBackend(target,
                (ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), backendName));
            PlayerSettings.SetManagedStrippingLevel(target, ParseStrip(strip));
            PlayerSettings.SetIl2CppCompilerConfiguration(target, Il2CppCompilerConfiguration.Release);
#if !UNITY_7000_0_OR_NEWER
            PlayerSettings.SetApiCompatibilityLevel(target, ApiCompatibilityLevel.NET_Standard);
#endif
            PlayerSettings.productName = "Bench";
            PlayerSettings.companyName = "PositioningBench";
            PlayerSettings.SplashScreen.show = false;
#if UNITY_EDITOR_OSX && !UNITY_7000_0_OR_NEWER
            // Unity 7 builds Apple silicon only and made this setting an error.
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
#endif

            // A new scene for every build. It holds the probes of #85: a UnityObjectProbe whose Assigned field points
            // to a live child and whose Unassigned field stays empty (PlayerRunner.FromAliveCheck), and, in the variants
            // that hold NOPE, the SerializableMaybe round trip (PrepareScene, in unity/template/NopeUnity/Editor).
            const string scenePath = "Assets/Main.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var probes = new GameObject("Probes");
            var live = new GameObject("live child");
            live.transform.SetParent(probes.transform, false);
            probes.AddComponent<UnityObjectProbe>().Assigned = live;
            PrepareScene(probes);
            if (!EditorSceneManager.SaveScene(scene, scenePath)) throw new InvalidOperationException("SaveScene failed");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
                extraScriptingDefines = defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries),
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
            File.WriteAllText(reportPath,
                "{\n" +
                "  \"result\": \"" + summary.result + "\",\n" +
                "  \"backend\": \"" + backend + "\",\n" +
                "  \"strip\": \"" + strip + "\",\n" +
                "  \"defines\": \"" + defines + "\",\n" +
                "  \"unity\": \"" + Application.unityVersion + "\",\n" +
                "  \"totalSizeBytes\": " + summary.totalSize + ",\n" +
                "  \"buildSeconds\": " + summary.totalTime.TotalSeconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "\n" +
                "}\n");
            Debug.Log("Build result: " + summary.result + ", errors: " + summary.totalErrors);
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        static partial void PrepareScene(GameObject sceneRoot);

        private static ManagedStrippingLevel ParseStrip(string s)
        {
            switch (s)
            {
                case "disabled": return ManagedStrippingLevel.Disabled;
                case "high": return ManagedStrippingLevel.High;
                case "medium": return ManagedStrippingLevel.Medium;
                case "low": return ManagedStrippingLevel.Low;
                default: return ManagedStrippingLevel.Minimal;
            }
        }

        private static string Arg(string[] args, string name, string fallback)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }
    }
}
