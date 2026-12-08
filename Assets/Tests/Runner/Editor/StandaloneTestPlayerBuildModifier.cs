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

        private static bool s_DecoupledBuild;
        private static string s_OutputPath;
        private static string s_InitTestScene;
        private static bool s_ChangedBackend;
        private static ScriptingImplementation s_OriginalBackend;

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

                Debug.Log(
                    $"[NOPE-TEST] Building standalone test player: target={playerOptions.target} " +
                    $"backend={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone)} " +
                    $"decoupled={s_DecoupledBuild} output={playerOptions.locationPathName}");

                return playerOptions;
            }
            catch
            {
                RestoreBackendIfChanged();
                s_DecoupledBuild = false;
                s_OutputPath = null;
                s_InitTestScene = null;
                throw;
            }
        }

        public void Cleanup()
        {
            if (!s_DecoupledBuild && !s_ChangedBackend)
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
                RestoreBackendIfChanged();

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

        private static void RestoreBackendIfChanged()
        {
            if (!s_ChangedBackend)
            {
                return;
            }

            Debug.Log($"[NOPE-TEST] Restoring Standalone scripting backend: {s_OriginalBackend}");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, s_OriginalBackend);
            AssetDatabase.SaveAssets();
            s_ChangedBackend = false;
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

            Console.WriteLine($"[NOPE-RUNTIME] UnityVersion={Application.unityVersion}");
            Console.WriteLine($"[NOPE-RUNTIME] EditorCompileDefineBackend={backend}");
            Console.WriteLine($"[NOPE-RUNTIME] FrameworkDescription={RuntimeInformation.FrameworkDescription}");
            Console.WriteLine($"[NOPE-RUNTIME] EnvironmentVersion={Environment.Version}");
            Console.WriteLine($"[NOPE-RUNTIME] ProcessArchitecture={RuntimeInformation.ProcessArchitecture}");
            Console.WriteLine($"[NOPE-RUNTIME] StandaloneScriptingBackend={standaloneBackend}");
            Console.WriteLine($"[NOPE-RUNTIME] AvailableScriptingImplementations={availableBackends}");
            Console.WriteLine($"[NOPE-RUNTIME] StandaloneDefines={defines}");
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
