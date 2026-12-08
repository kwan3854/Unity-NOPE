using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Probes.Editor
{
    public static class BuildScript
    {
        public static void Build()
        {
            string[] args = Environment.GetCommandLineArgs();
            string backend = Arg(args, "-probeBackend", "il2cpp");
            string codegen = Arg(args, "-probeCodeGen", "speed");
            string strip = Arg(args, "-probeStrip", "minimal");
            string output = Arg(args, "-probeOut", "Build/Probes.app");
            string reportPath = Arg(args, "-probeReport", "Build/report.json");

            var target = NamedBuildTarget.Standalone;
            string backendName = backend == "mono" ? "Mono2x" : backend == "coreclr" ? "CoreCLR" : "IL2CPP";
            PlayerSettings.SetScriptingBackend(target,
                (ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), backendName));
            PlayerSettings.SetManagedStrippingLevel(target, strip == "high" ? ManagedStrippingLevel.High : ManagedStrippingLevel.Minimal);
            PlayerSettings.SetIl2CppCompilerConfiguration(target, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(target,
                codegen == "size" ? Il2CppCodeGeneration.OptimizeSize : Il2CppCodeGeneration.OptimizeSpeed);
#if !UNITY_7000_0_OR_NEWER
            PlayerSettings.SetApiCompatibilityLevel(target, ApiCompatibilityLevel.NET_Standard);
#endif
            PlayerSettings.productName = "ToolboxProbes";
            PlayerSettings.companyName = "NopeResearch";
            PlayerSettings.SplashScreen.show = false;
#if UNITY_EDITOR_OSX && !UNITY_7000_0_OR_NEWER
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
#endif

            const string scenePath = "Assets/Main.unity";
            if (!File.Exists(scenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, scenePath);
            }

            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
            File.WriteAllText(reportPath,
                "{\n" +
                "  \"result\": \"" + summary.result + "\",\n" +
                "  \"backend\": \"" + backend + "\",\n" +
                "  \"codegen\": \"" + codegen + "\",\n" +
                "  \"strip\": \"" + strip + "\",\n" +
                "  \"unity\": \"" + Application.unityVersion + "\",\n" +
                "  \"totalErrors\": " + summary.totalErrors + ",\n" +
                "  \"buildSeconds\": " + summary.totalTime.TotalSeconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "\n" +
                "}\n");
            Debug.Log("Build result: " + summary.result + ", errors: " + summary.totalErrors);
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static string Arg(string[] args, string name, string fallback)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }
    }
}
