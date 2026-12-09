using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.TestTools;
using UnityEngine;
using UnityEngine.TestTools;

[assembly: TestPlayerBuildModifier(typeof(NOPE.Tests.Runner.Editor.StandaloneTestPlayerBuildModifier))]
[assembly: PostBuildCleanup(typeof(NOPE.Tests.Runner.Editor.StandaloneTestPlayerBuildModifier))]

namespace NOPE.Tests.Runner.Editor
{
    public sealed class StandaloneTestPlayerBuildModifier : ITestPlayerBuildModifier, IPostBuildCleanup
    {
        private const string BuildPathArg = "-nopeBuildTestPlayer";
        private const string BackendArg = "-nopeScriptingBackend";
        private const string BuildTargetArg = "-nopeBuildTarget";
        private const string DebugCodeArg = "-nopeDebugCode";
        private const string NonDevelopmentArg = "-nopeNonDevelopmentPlayer";
        private const string OptimizeCompilerArg = "-optimize+";

        private static bool s_DecoupledBuild;
        private static string s_OutputPath;
        private static string s_InitTestScene;
        private static bool s_ChangedBackend;
        private static ScriptingImplementation s_OriginalBackend;
        private static bool s_ChangedCompilerArgs;
        private static bool s_HadStandaloneCompilerArgsEntry;
        private static string[] s_OriginalCompilerArgs;

        public BuildPlayerOptions ModifyOptions(BuildPlayerOptions playerOptions)
        {
            string outputPath = GetArgValue(BuildPathArg);
            string backendStr = GetArgValue(BackendArg);

            if (string.IsNullOrEmpty(outputPath) && string.IsNullOrEmpty(backendStr))
            {
                s_DecoupledBuild = false;
                return playerOptions;
            }

            try
            {
                if (!string.IsNullOrEmpty(backendStr))
                {
                    if (!Enum.TryParse(backendStr, ignoreCase: true, out ScriptingImplementation targetBackend) ||
                        !Enum.IsDefined(typeof(ScriptingImplementation), targetBackend))
                    {
                        string available = string.Join(", ", Enum.GetNames(typeof(ScriptingImplementation)));
                        throw new ArgumentException(
                            $"[NOPE-TEST] Unknown scripting backend '{backendStr}'. Available: {available}");
                    }

                    s_OriginalBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
                    if (s_OriginalBackend != targetBackend)
                    {
                        Debug.Log($"[NOPE-TEST] Switching Standalone scripting backend: {s_OriginalBackend} -> {targetBackend}");
                        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, targetBackend);
                        s_ChangedBackend = true;
                    }

                    ScriptingImplementation actualBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
                    if (actualBackend != targetBackend)
                    {
                        throw new InvalidOperationException(
                            $"[NOPE-TEST] Failed to switch Standalone scripting backend to {targetBackend}: " +
                            $"Unity {Application.unityVersion} kept {actualBackend}. " +
                            $"Verify that {targetBackend} is supported by this Editor version and its build module is installed.");
                    }
                }

                if (!HasFlag(DebugCodeArg))
                {
                    ApplyReleaseCompilerOptimization();
                }

                if (HasFlag(NonDevelopmentArg))
                {
                    // Not the configuration of the test runs: a player without the profiler cannot record
                    // allocations on Mono and IL2CPP, and the allocation tests must fail there (their canary).
                    playerOptions.options &= ~(BuildOptions.Development | BuildOptions.AllowDebugging);
                }

                if (!string.IsNullOrEmpty(outputPath))
                {
                    s_DecoupledBuild = true;
                    s_OutputPath = Path.GetFullPath(outputPath);

                    // Decouple build from run: disable auto-launch and PlayerConnection wait.
                    playerOptions.options &= ~(BuildOptions.AutoRunPlayer | BuildOptions.ConnectToHost | BuildOptions.WaitForPlayerConnection);

                    string targetStr = GetArgValue(BuildTargetArg);
                    if (!string.IsNullOrEmpty(targetStr))
                    {
                        if (!Enum.TryParse(targetStr, ignoreCase: true, out BuildTarget parsedTarget) ||
                            !Enum.IsDefined(typeof(BuildTarget), parsedTarget))
                        {
                            throw new ArgumentException($"[NOPE-TEST] Unknown build target '{targetStr}'.");
                        }

                        playerOptions.target = parsedTarget;
                    }
                    else
                    {
                        playerOptions.target = DefaultStandaloneTarget();
                    }

                    playerOptions.locationPathName = s_OutputPath;

                    if (playerOptions.scenes != null)
                    {
                        s_InitTestScene = playerOptions.scenes
                            .FirstOrDefault(s => !string.IsNullOrEmpty(s) && s.StartsWith("Assets/InitTestScene", StringComparison.Ordinal));
                        playerOptions.scenes = playerOptions.scenes
                            .Where(s => !string.IsNullOrEmpty(s) && File.Exists(s))
                            .ToArray();
                    }
                }
                else
                {
                    s_DecoupledBuild = false;
                    s_OutputPath = null;
                    s_InitTestScene = null;
                }

                string[] activeCompilerArgs = PlayerSettings.GetAdditionalCompilerArguments(NamedBuildTarget.Standalone) ?? Array.Empty<string>();
                Debug.Log(
                    $"[NOPE-TEST] Building standalone test player: target={playerOptions.target} " +
                    $"backend={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone)} " +
                    $"compilerArgs=[{string.Join(" ", activeCompilerArgs)}] " +
                    $"development={(playerOptions.options & BuildOptions.Development) != 0} " +
                    $"decoupled={s_DecoupledBuild} output={playerOptions.locationPathName}");

                return playerOptions;
            }
            catch
            {
                RestoreSettingsIfChanged();
                s_DecoupledBuild = false;
                s_OutputPath = null;
                s_InitTestScene = null;
                throw;
            }
        }

        public void Cleanup()
        {
            if (!s_DecoupledBuild && !s_ChangedBackend && !s_ChangedCompilerArgs)
            {
                return;
            }

            bool wasDecoupled = s_DecoupledBuild;
            string expectedOutput = s_OutputPath;
            string initTestScene = s_InitTestScene;
            s_DecoupledBuild = false;
            s_OutputPath = null;
            s_InitTestScene = null;

            try
            {
                RestoreSettingsIfChanged();

                if (wasDecoupled && !string.IsNullOrEmpty(initTestScene) && File.Exists(initTestScene))
                {
                    AssetDatabase.DeleteAsset(initTestScene);
                }
            }
            finally
            {
                if (wasDecoupled && Application.isBatchMode && Environment.GetCommandLineArgs().Contains("-runTests"))
                {
                    bool outputExists = PlayerExecutableExists(expectedOutput);
                    int exitCode = outputExists ? 0 : 1;

                    if (!outputExists)
                    {
                        Debug.LogError($"[NOPE-TEST] Expected test player executable not found for output: {expectedOutput}");
                    }

                    EditorApplication.update += () => EditorApplication.Exit(exitCode);
                }
            }
        }

        private static void ApplyReleaseCompilerOptimization()
        {
            s_HadStandaloneCompilerArgsEntry = HasStandaloneCompilerArgsEntry();
            s_OriginalCompilerArgs = PlayerSettings.GetAdditionalCompilerArguments(NamedBuildTarget.Standalone) ?? Array.Empty<string>();

            if (!ContainsCompilerArg(s_OriginalCompilerArgs, OptimizeCompilerArg))
            {
                string[] updatedArgs = s_OriginalCompilerArgs.Concat(new[] { OptimizeCompilerArg }).ToArray();
                Debug.Log(
                    $"[NOPE-TEST] Setting Standalone additional compiler args: " +
                    $"[{string.Join(" ", s_OriginalCompilerArgs)}] -> [{string.Join(" ", updatedArgs)}]");
                PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.Standalone, updatedArgs);
                s_ChangedCompilerArgs = true;
            }

            string[] actualArgs = PlayerSettings.GetAdditionalCompilerArguments(NamedBuildTarget.Standalone) ?? Array.Empty<string>();
            if (!ContainsCompilerArg(actualArgs, OptimizeCompilerArg))
            {
                throw new InvalidOperationException(
                    $"[NOPE-TEST] Failed to apply '{OptimizeCompilerArg}' to Standalone additional compiler arguments " +
                    $"on Unity {Application.unityVersion}. Actual args: [{string.Join(" ", actualArgs)}].");
            }
        }

        private static bool ContainsCompilerArg(string[] args, string targetArg)
        {
            return args != null && args.Any(a => string.Equals(a, targetArg, StringComparison.OrdinalIgnoreCase));
        }

        private static bool HasStandaloneCompilerArgsEntry()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0 || assets[0] == null)
            {
                return false;
            }

            using (var serialized = new SerializedObject(assets[0]))
            {
                SerializedProperty mapProp = serialized.FindProperty("additionalCompilerArguments");
                if (mapProp == null || !mapProp.isArray)
                {
                    return false;
                }

                for (int i = 0; i < mapProp.arraySize; i++)
                {
                    SerializedProperty entry = mapProp.GetArrayElementAtIndex(i);
                    SerializedProperty keyProp = entry?.FindPropertyRelative("first");
                    if (keyProp != null && string.Equals(keyProp.stringValue, "Standalone", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void RemoveStandaloneCompilerArgsEntry()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0 || assets[0] == null)
            {
                return;
            }

            using (var serialized = new SerializedObject(assets[0]))
            {
                serialized.Update();
                SerializedProperty mapProp = serialized.FindProperty("additionalCompilerArguments");
                if (mapProp == null || !mapProp.isArray)
                {
                    return;
                }

                for (int i = mapProp.arraySize - 1; i >= 0; i--)
                {
                    SerializedProperty entry = mapProp.GetArrayElementAtIndex(i);
                    SerializedProperty keyProp = entry?.FindPropertyRelative("first");
                    if (keyProp != null && string.Equals(keyProp.stringValue, "Standalone", StringComparison.Ordinal))
                    {
                        mapProp.DeleteArrayElementAtIndex(i);
                    }
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void RestoreSettingsIfChanged()
        {
            bool modified = false;

            if (s_ChangedCompilerArgs)
            {
                string[] restoreArgs = s_OriginalCompilerArgs ?? Array.Empty<string>();
                if (!s_HadStandaloneCompilerArgsEntry && restoreArgs.Length == 0)
                {
                    Debug.Log("[NOPE-TEST] Removing Standalone additional compiler args entry (restoring absent key)");
                    PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.Standalone, Array.Empty<string>());
                    RemoveStandaloneCompilerArgsEntry();
                }
                else
                {
                    Debug.Log($"[NOPE-TEST] Restoring Standalone additional compiler args: [{string.Join(" ", restoreArgs)}]");
                    PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.Standalone, restoreArgs);
                }

                s_ChangedCompilerArgs = false;
                s_HadStandaloneCompilerArgsEntry = false;
                s_OriginalCompilerArgs = null;
                modified = true;
            }

            if (s_ChangedBackend)
            {
                Debug.Log($"[NOPE-TEST] Restoring Standalone scripting backend: {s_OriginalBackend}");
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, s_OriginalBackend);
                s_ChangedBackend = false;
                modified = true;
            }

            if (modified)
            {
                AssetDatabase.SaveAssets();
            }
        }

        private static bool PlayerExecutableExists(string outputPath)
        {
            if (string.IsNullOrEmpty(outputPath))
            {
                return false;
            }

            if (outputPath.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            {
                string macOsDir = Path.Combine(outputPath, "Contents", "MacOS");
                if (!Directory.Exists(macOsDir))
                {
                    return false;
                }

                return Directory.EnumerateFiles(macOsDir)
                    .Any(f => new FileInfo(f).Length > 0);
            }

            return File.Exists(outputPath) || File.Exists(outputPath + ".x86_64");
        }

        public static void PrintRuntimeInfo()
        {
            string backend =
#if ENABLE_CORECLR
                "CoreCLR";
#elif ENABLE_MONO
                "Mono";
#elif ENABLE_IL2CPP
                "IL2CPP";
#else
                "Unknown";
#endif
            string availableBackends = string.Join(", ", Enum.GetNames(typeof(ScriptingImplementation)));
            var standaloneBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            string defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone);
            string[] compilerArgs = PlayerSettings.GetAdditionalCompilerArguments(NamedBuildTarget.Standalone) ?? Array.Empty<string>();

            Console.WriteLine($"[NOPE-RUNTIME] UnityVersion={Application.unityVersion}");
            Console.WriteLine($"[NOPE-RUNTIME] EditorCompileDefineBackend={backend}");
            Console.WriteLine($"[NOPE-RUNTIME] FrameworkDescription={RuntimeInformation.FrameworkDescription}");
            Console.WriteLine($"[NOPE-RUNTIME] EnvironmentVersion={Environment.Version}");
            Console.WriteLine($"[NOPE-RUNTIME] ProcessArchitecture={RuntimeInformation.ProcessArchitecture}");
            Console.WriteLine($"[NOPE-RUNTIME] StandaloneScriptingBackend={standaloneBackend}");
            Console.WriteLine($"[NOPE-RUNTIME] AvailableScriptingImplementations={availableBackends}");
            Console.WriteLine($"[NOPE-RUNTIME] StandaloneDefines={defines}");
            Console.WriteLine($"[NOPE-RUNTIME] StandaloneAdditionalCompilerArgs=[{string.Join(" ", compilerArgs)}]");
        }

        private static BuildTarget DefaultStandaloneTarget()
        {
            switch (SystemInfo.operatingSystemFamily)
            {
                case OperatingSystemFamily.Windows:
                    return BuildTarget.StandaloneWindows64;
                case OperatingSystemFamily.MacOSX:
                    return BuildTarget.StandaloneOSX;
                default:
                    return BuildTarget.StandaloneLinux64;
            }
        }

        private static bool HasFlag(string flag)
        {
            return Environment.GetCommandLineArgs().Any(a => string.Equals(a, flag, StringComparison.Ordinal));
        }

        private static string GetArgValue(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.Ordinal))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
