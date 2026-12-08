// Editor-side build entry points for the audit players.
//   Unity -batchmode -quit -projectPath <proj> -executeMethod NopeAudit.BuildScript.BuildMono
//   Unity -batchmode -quit -projectPath <proj> -executeMethod NopeAudit.BuildScript.BuildIl2CppSpeed
//   Unity -batchmode -quit -projectPath <proj> -executeMethod NopeAudit.BuildScript.BuildIl2CppSize
//   Unity -batchmode -quit -projectPath <proj> -executeMethod NopeAudit.BuildScript.BuildCoreClr     (Unity 7 only)
// Optional: -auditBuildOut <path> overrides the output location, -auditStripping <Minimal|Low|Medium|High> the
// managed stripping level of an IL2CPP build, -auditLinkMap <file> makes the linker write a map of every symbol
// and its size (all used by code-size.sh).
//   Unity -batchmode -quit -projectPath <proj> -executeMethod NopeAudit.BuildScript.RunProbesInEditor -auditOut <file> [-auditLabel name]
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

namespace NopeAudit
{
    public static class BuildScript
    {
        public static void BuildMono() => Build(ScriptingImplementation.Mono2x, Il2CppCodeGeneration.OptimizeSpeed, "Build/AuditMono.app");
        public static void BuildIl2CppSpeed() => Build(ScriptingImplementation.IL2CPP, Il2CppCodeGeneration.OptimizeSpeed, "Build/AuditIl2CppSpeed.app");
        public static void BuildIl2CppSize() => Build(ScriptingImplementation.IL2CPP, Il2CppCodeGeneration.OptimizeSize, "Build/AuditIl2CppSize.app");

        // Unity 7 has a CoreCLR scripting backend. The value is looked up by name so that this file still compiles
        // in Unity 6, where the enum does not have it.
        public static void BuildCoreClr() => Build((ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), "CoreCLR"), Il2CppCodeGeneration.OptimizeSpeed, "Build/AuditCoreClr.app");

        public static void RunProbesInEditor()
        {
            // The Editor compiles scripts in Debug mode unless it is started with -releaseCodeOptimization.
            string label = Arg("-auditLabel") ?? "editor";
            var sb = new StringBuilder();
            sb.AppendLine("# unity " + UnityEngine.Application.unityVersion + " / " + UnityEngine.SystemInfo.processorType + " / " + label);
            Probes.Report(line => sb.AppendLine("PROBE\t" + label + "\t" + line));
            string outPath = Arg("-auditOut");
            if (outPath != null) File.WriteAllText(outPath, sb.ToString());
            UnityEngine.Debug.Log(sb.ToString());
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        static void Build(ScriptingImplementation backend, Il2CppCodeGeneration codeGeneration, string location)
        {
            location = Arg("-auditBuildOut") ?? location;
            const string scenePath = "Assets/Scenes/Empty.unity";
            if (!File.Exists(scenePath))
            {
                Directory.CreateDirectory("Assets/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, scenePath);
            }

            var target = NamedBuildTarget.Standalone;
            PlayerSettings.SetScriptingBackend(target, backend);
            if (PlayerSettings.GetScriptingBackend(target) != backend)
            {
                UnityEngine.Debug.LogError("Scripting backend " + backend + " was not applied.");
                EditorApplication.Exit(3);
                return;
            }
            PlayerSettings.SetIl2CppCompilerConfiguration(target, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(target, codeGeneration);
            // Unity's defaults, stated explicitly: Mono players are not stripped, IL2CPP players use Minimal.
            var stripping = backend == ScriptingImplementation.IL2CPP
                ? (ManagedStrippingLevel)Enum.Parse(typeof(ManagedStrippingLevel), Arg("-auditStripping") ?? "Minimal")
                : ManagedStrippingLevel.Disabled;
            PlayerSettings.SetManagedStrippingLevel(target, stripping);
            string linkMap = Arg("-auditLinkMap");
            PlayerSettings.SetAdditionalIl2CppArgs(linkMap == null ? "" : "--linker-flags=\"-Wl,-map," + linkMap + "\"");
            EditorUserBuildSettings.SetPlatformSettings("OSXUniversal", "Architecture", "ARM64");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = location,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None, // release, non-development
            });

            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
    }
}
