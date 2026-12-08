// Batch player build: -executeMethod Lifetimes.EditorSide.BuildScript.Build -lifetimesBackend il2cpp|mono|coreclr -lifetimesOut <.app>
// Non-development build, IL2CPP Release C++ configuration, managed stripping Minimal, default IL2CPP code generation.
// Run the Editor with -releaseCodeOptimization (Unity 7000.0.0a23 otherwise compiles the player's C# unoptimized).
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lifetimes.EditorSide
{
    public static class BuildScript
    {
        public static void Build()
        {
            string[] args = Environment.GetCommandLineArgs();
            string backend = Arg(args, "-lifetimesBackend", "il2cpp");
            string output = Arg(args, "-lifetimesOut", "Build/Lifetimes.app");

            Scenes.Ensure();
            var target = NamedBuildTarget.Standalone;
            string backendName = backend == "mono" ? "Mono2x" : backend == "coreclr" ? "CoreCLR" : "IL2CPP";
            PlayerSettings.SetScriptingBackend(target, (ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), backendName));
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetIl2CppCompilerConfiguration(target, Il2CppCompilerConfiguration.Release);
            PlayerSettings.productName = "Lifetimes";
            PlayerSettings.companyName = "LifetimesProbe";
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 320;
            PlayerSettings.defaultScreenHeight = 240;
            PlayerSettings.resizableWindow = true;
#if UNITY_EDITOR_OSX && !UNITY_7000_0_OR_NEWER
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.ARM64;
#endif
            var options = new BuildPlayerOptions
            {
                scenes = new[] { Scenes.Main, Scenes.Empty, Scenes.Additive },
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            string config = "backend=" + backendName +
                            " stripping=" + PlayerSettings.GetManagedStrippingLevel(target) +
                            " il2cppCompilerConfiguration=" + PlayerSettings.GetIl2CppCompilerConfiguration(target) +
#if UNITY_6000_0_OR_NEWER
                            " il2cppCodeGeneration=" + PlayerSettings.GetIl2CppCodeGeneration(target) +
#endif
                            " development=false" +
                            " result=" + s.result + " errors=" + s.totalErrors +
                            " seconds=" + s.totalTime.TotalSeconds.ToString("F0");
            File.WriteAllText(output + ".build.txt", "unity=" + Application.unityVersion + " " + config + "\n");
            Debug.Log("Lifetimes build: " + config);
            EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        static string Arg(string[] args, string name, string fallback)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }
    }
}
