// Batch-mode player build. -executeMethod Probe.EditorSide.BuildScript.Build
//   -probeBackend il2cpp|coreclr -probeDev true|false -probeBuildOut <path to .app> -probeReport <json>
// IL2CPP: compiler configuration Release, code generation OptimizeSpeed, managed stripping Minimal (Unity's defaults,
// set explicitly). Development builds get BuildOptions.Development only (no script debugging, no profiler).
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Probe.EditorSide
{
    public static class BuildScript
    {
        public static void Build()
        {
            string backend = Arg("-probeBackend", "il2cpp");
            bool dev = Arg("-probeDev", "false") == "true";
            string output = Arg("-probeBuildOut", "Build/Probe.app");
            string reportPath = Arg("-probeReport", "Build/report.json");

            var target = NamedBuildTarget.Standalone;
            string backendName = backend == "coreclr" ? "CoreCLR" : backend == "mono" ? "Mono2x" : "IL2CPP";
            PlayerSettings.SetScriptingBackend(target, (ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), backendName));
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetIl2CppCompilerConfiguration(target, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.productName = "ConsoleProbe";
            PlayerSettings.companyName = "ConsoleProbe";
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.runInBackground = true;
#if UNITY_EDITOR_OSX && !UNITY_7000_0_OR_NEWER
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
#endif
            const string scenePath = "Assets/Main.unity";
            if (!File.Exists(scenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, scenePath);
            }

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = dev ? BuildOptions.Development : BuildOptions.None,
            });
            var s = report.summary;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
            string il2cppStack = "";
            try
            {
                var m = typeof(PlayerSettings).GetMethod("GetIl2CppStacktraceInformation", new[] { typeof(NamedBuildTarget) });
                il2cppStack = m == null ? "n/a (no API)" : m.Invoke(null, new object[] { target }).ToString();
            }
            catch (Exception e) { il2cppStack = "n/a " + e.GetType().Name; }
            File.WriteAllText(reportPath,
                "{\n  \"result\": \"" + s.result + "\",\n  \"backend\": \"" + backendName + "\",\n  \"development\": " + (dev ? "true" : "false") +
                ",\n  \"unity\": \"" + Application.unityVersion + "\",\n  \"stripping\": \"" + PlayerSettings.GetManagedStrippingLevel(target) +
                "\",\n  \"il2cppCompilerConfiguration\": \"" + PlayerSettings.GetIl2CppCompilerConfiguration(target) +
                "\",\n  \"il2cppCodeGeneration\": \"" + PlayerSettings.GetIl2CppCodeGeneration(target) +
                "\",\n  \"il2cppStacktraceInformation\": \"" + il2cppStack +
                "\",\n  \"stackTraceLogType.Error\": \"" + PlayerSettings.GetStackTraceLogType(LogType.Error) +
                "\",\n  \"totalSizeBytes\": " + s.totalSize + ",\n  \"buildSeconds\": " + (int)s.totalTime.TotalSeconds + "\n}\n");
            Debug.Log("Build result: " + s.result + ", errors: " + s.totalErrors);
            EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static string Arg(string name, string fallback)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
        }
    }
}
