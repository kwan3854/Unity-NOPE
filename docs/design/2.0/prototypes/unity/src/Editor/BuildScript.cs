// Batch-mode player build for the synthesis prototypes (called by build.sh; adapted from
// ../../experiments/exception-cost/src/Editor/BuildScript.cs).
// -executeMethod ProtoBench.Editor.BuildScript.Build -benchBackend il2cpp|mono|coreclr -benchCodegen speed|size
//   -benchStripping minimal|low|medium|high -benchOut <path to .app> -benchReport <json>
//   [-benchUniTask <version>] [-benchFlags <text>] [-benchVariant <name>]
// macOS arm64, non-development, IL2CPP C++ compiler configuration Release.
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProtoBench.Editor
{
    public static class BuildScript
    {
        public static void Build()
        {
            string[] args = Environment.GetCommandLineArgs();
            string backend = Arg(args, "-benchBackend", "il2cpp");
            string codegen = Arg(args, "-benchCodegen", "speed");
            string output = Arg(args, "-benchOut", "Build/Bench.app");
            string reportPath = Arg(args, "-benchReport", "Build/report.json");
            string unitask = Arg(args, "-benchUniTask", "?");
            string flags = Arg(args, "-benchFlags", "");
            string variant = Arg(args, "-benchVariant", "bench");
            string strippingName = Arg(args, "-benchStripping", "minimal");
            ManagedStrippingLevel stripping = strippingName == "high" ? ManagedStrippingLevel.High
                : strippingName == "medium" ? ManagedStrippingLevel.Medium
                : strippingName == "low" ? ManagedStrippingLevel.Low : ManagedStrippingLevel.Minimal;

            var target = NamedBuildTarget.Standalone;
            // Parsed by name so that one script compiles on Unity 6 (Mono2x, IL2CPP) and Unity 7 (CoreCLR, IL2CPP).
            string backendName = backend == "mono" ? "Mono2x" : backend == "coreclr" ? "CoreCLR" : "IL2CPP";
            var impl = (ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), backendName);
            PlayerSettings.SetScriptingBackend(target, impl);
            if (PlayerSettings.GetScriptingBackend(target) != impl)
            {
                Debug.LogError("Scripting backend " + impl + " was not applied.");
                EditorApplication.Exit(3);
                return;
            }
            PlayerSettings.SetManagedStrippingLevel(target, stripping);
            PlayerSettings.SetIl2CppCompilerConfiguration(target, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(target,
                codegen == "size" ? Il2CppCodeGeneration.OptimizeSize : Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.productName = "Bench";
            PlayerSettings.companyName = "NopeProto";
            PlayerSettings.SplashScreen.show = false;
            EditorUserBuildSettings.development = false;
#if UNITY_EDITOR_OSX && !UNITY_7000_0_OR_NEWER
            // Unity 7 builds Apple silicon only and made this setting an error.
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
#endif

            const string scenePath = "Assets/Main.unity";
            if (!File.Exists(scenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, scenePath);
            }

            // What was really applied, read back from the editor; copied into the player and printed by the runner.
            string info =
                "variant " + variant + "; Unity " + Application.unityVersion
                + "; backend " + PlayerSettings.GetScriptingBackend(target)
                + (impl.ToString() == "IL2CPP"
                    ? "; IL2CPP code generation " + PlayerSettings.GetIl2CppCodeGeneration(target)
                      + ", C++ compiler configuration " + PlayerSettings.GetIl2CppCompilerConfiguration(target)
                      + ", stack trace information " + Il2CppStacktraceInformation(target)
                    : "")
                + "; managed stripping " + PlayerSettings.GetManagedStrippingLevel(target)
                + "; development build " + EditorUserBuildSettings.development
                + "; script debugging " + EditorUserBuildSettings.allowDebugging
                + "; editor flags \"" + flags + "\""
                + "; UniTask " + unitask
                + "; PlayerSettings stack trace for Exception " + PlayerSettings.GetStackTraceLogType(LogType.Exception)
                + ", for Log " + PlayerSettings.GetStackTraceLogType(LogType.Log);
            Directory.CreateDirectory("Assets/StreamingAssets");
            File.WriteAllText("Assets/StreamingAssets/buildinfo.txt", info + "\n");
            AssetDatabase.Refresh();

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None, // release, non-development
            });
            var summary = report.summary;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
            File.WriteAllText(reportPath,
                "{\n" +
                "  \"result\": \"" + summary.result + "\",\n" +
                "  \"info\": \"" + info.Replace("\"", "'") + "\",\n" +
                "  \"totalSizeBytes\": " + summary.totalSize + ",\n" +
                "  \"buildSeconds\": " + summary.totalTime.TotalSeconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "\n" +
                "}\n");
            Debug.Log("Build result: " + summary.result + ", errors: " + summary.totalErrors + "; " + info);
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        // PlayerSettings.GetIl2CppStacktraceInformation does not exist on every version; read it by reflection.
        private static string Il2CppStacktraceInformation(NamedBuildTarget target)
        {
            try
            {
                MethodInfo m = typeof(PlayerSettings).GetMethod("GetIl2CppStacktraceInformation", new[] { typeof(NamedBuildTarget) });
                return m == null ? "(API not present)" : m.Invoke(null, new object[] { target }).ToString();
            }
            catch (Exception e)
            {
                return "(unreadable: " + e.GetType().Name + ")";
            }
        }

        private static string Arg(string[] args, string name, string fallback)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }
    }
}
