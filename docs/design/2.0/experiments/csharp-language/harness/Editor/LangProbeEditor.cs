// Editor entry points (batch mode):
//   -executeMethod LangProbe.EditorHost.LangProbeEditor.RunInEditor -langprobeOut <file.tsv> [-langprobeEnvOut <file.txt>]
//   -executeMethod LangProbe.EditorHost.LangProbeEditor.EnvReport   -langprobeOut <file.txt>
//   -executeMethod LangProbe.EditorHost.LangProbeEditor.Build -langprobeBackend il2cpp|mono|coreclr -langprobeApp <path.app>
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LangProbe.EditorHost
{
    public static class LangProbeEditor
    {
        static string Arg(string name, string fallback = null)
        {
            string[] a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
        }

        public static void RunInEditor()
        {
            FeatureRunner.RunAll("editor", Arg("-langprobeOut", "editor.tsv"));
            if (Arg("-langprobeEnvOut") != null) WriteEnv(Arg("-langprobeEnvOut"));
            EditorApplication.Exit(0);
        }

        public static void EnvReport()
        {
            WriteEnv(Arg("-langprobeOut", "env.txt"));
            EditorApplication.Exit(0);
        }

        static void WriteEnv(string path)
        {
            var sb = new StringBuilder();
            var target = NamedBuildTarget.Standalone;
            sb.AppendLine("unity\t" + Application.unityVersion);
            sb.AppendLine("ApiCompatibilityLevel names\t" + string.Join(", ", Enum.GetNames(typeof(ApiCompatibilityLevel))
                .Select(n => n + "=" + (int)Enum.Parse(typeof(ApiCompatibilityLevel), n))));
            sb.AppendLine("ApiCompatibilityLevel (Standalone)\t" + PlayerSettings.GetApiCompatibilityLevel(target));
            sb.AppendLine("ScriptingImplementation names\t" + string.Join(", ", Enum.GetNames(typeof(ScriptingImplementation))));
            sb.AppendLine("ScriptingBackend (Standalone)\t" + PlayerSettings.GetScriptingBackend(target));
            sb.AppendLine("AdditionalCompilerArguments (Standalone)\t[" + string.Join(" ", PlayerSettings.GetAdditionalCompilerArguments(target)) + "]");
            sb.AppendLine("suppressCommonWarnings\t" + PlayerSettings.suppressCommonWarnings);
            foreach (var p in typeof(PlayerSettings).GetProperties(BindingFlags.Public | BindingFlags.Static))
                if (p.Name.IndexOf("Nullable", StringComparison.OrdinalIgnoreCase) >= 0 || p.Name.IndexOf("LangVersion", StringComparison.OrdinalIgnoreCase) >= 0
                    || p.Name.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0 || p.Name.IndexOf("DotNet", StringComparison.OrdinalIgnoreCase) >= 0)
                    sb.AppendLine("PlayerSettings." + p.Name + "\t" + SafeGet(p));
            foreach (var m in typeof(PlayerSettings).GetMethods(BindingFlags.Public | BindingFlags.Static))
                if (m.Name.IndexOf("Nullable", StringComparison.OrdinalIgnoreCase) >= 0 || m.Name.IndexOf("LangVersion", StringComparison.OrdinalIgnoreCase) >= 0
                    || m.Name.IndexOf("ApiCompat", StringComparison.OrdinalIgnoreCase) >= 0)
                    sb.AppendLine("PlayerSettings method\t" + m);
            sb.AppendLine("#nullable annotations on UnityEngine (attributes on return value / method / declaring type):");
            Describe(sb, typeof(Component).GetMethods().First(m => m.Name == "GetComponent" && m.IsGenericMethod && m.GetParameters().Length == 0));
            Describe(sb, typeof(GameObject).GetMethod("Find", new[] { typeof(string) }));
            Describe(sb, typeof(Component).GetMethod("TryGetComponent", new[] { typeof(Type), typeof(Component).MakeByRefType() }));
            Describe(sb, typeof(UnityEngine.Object).GetMethod("FindFirstObjectByType", new[] { typeof(Type) }));
            int annotated = 0, total = 0;
            foreach (var t in typeof(GameObject).Assembly.GetExportedTypes())
            {
                total++;
                if (t.CustomAttributes.Any(a => a.AttributeType.Name == "NullableContextAttribute" || a.AttributeType.Name == "NullableAttribute")) annotated++;
            }
            sb.AppendLine("UnityEngine.CoreModule exported types with Nullable/NullableContext attribute\t" + annotated + " of " + total);
            sb.AppendLine("UnityEngine.CoreModule module-level NullablePublicOnly\t" +
                typeof(GameObject).Assembly.ManifestModule.CustomAttributes.Any(a => a.AttributeType.Name == "NullablePublicOnlyAttribute"));
            File.WriteAllText(path, sb.ToString());
        }

        static string SafeGet(PropertyInfo p) { try { return Convert.ToString(p.GetValue(null)); } catch (Exception e) { return "(" + e.GetType().Name + ")"; } }

        static void Describe(StringBuilder sb, MethodInfo m)
        {
            if (m == null) { sb.AppendLine("  (method not found)"); return; }
            string Names(System.Collections.Generic.IEnumerable<CustomAttributeData> c) =>
                string.Join(",", c.Select(a => a.AttributeType.Name + (a.ConstructorArguments.Count > 0 ? "(" + a.ConstructorArguments[0].Value + ")" : "")));
            sb.AppendLine("  " + m.DeclaringType.Name + "." + m.Name + "\treturn:[" + Names(m.ReturnParameter.CustomAttributes) + "] method:["
                + Names(m.CustomAttributes) + "] type:[" + Names(m.DeclaringType.CustomAttributes) + "]");
        }

        public static void Build()
        {
            string backend = Arg("-langprobeBackend", "il2cpp");
            string app = Arg("-langprobeApp", "Build/LangProbe.app");
            var target = NamedBuildTarget.Standalone;
            string backendName = backend == "mono" ? "Mono2x" : backend == "coreclr" ? "CoreCLR" : "IL2CPP";
            var impl = (ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), backendName);
            PlayerSettings.SetScriptingBackend(target, impl);
            if (PlayerSettings.GetScriptingBackend(target) != impl) { Debug.LogError("backend not applied"); EditorApplication.Exit(3); return; }
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetIl2CppCompilerConfiguration(target, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.productName = "LangProbe";
            PlayerSettings.companyName = "LangProbe";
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
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = app,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            });
            Debug.Log("LANGPROBE BUILD " + backend + ": " + report.summary.result + " errors=" + report.summary.totalErrors
                      + " stripping=" + PlayerSettings.GetManagedStrippingLevel(target) + " il2cppConfig=" + PlayerSettings.GetIl2CppCompilerConfiguration(target));
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
