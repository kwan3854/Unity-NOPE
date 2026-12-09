// Editor entry points (Assembly-CSharp-Editor). All write plain text that run-*.sh copies into results/.
//   -executeMethod ProbeEditor.Report        -probeOut <file>      compile pipeline facts + generated types per assembly
//   -executeMethod ProbeEditor.PlayModeProbe -probeOut <file>      two play sessions under each Enter Play Mode setting
//                                                                  (start WITHOUT -quit; the driver exits by itself)
//   -executeMethod ProbeEditor.BuildPlayer   -probeBackend IL2CPP|CoreCLR -probeBuildOut <path.app>
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ProbeEditor
{
    internal static string Arg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
        return null;
    }

    internal static string MsBuildState()
    {
        // UnityEditor has an internal IsUsingMSBuild() on Unity 7; it does not exist on Unity 6.
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.StartsWith("UnityEditor", StringComparison.Ordinal)))
        {
            Type[] types;
            try { types = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
            foreach (var t in types)
            {
                var m = t.GetMethod("IsUsingMSBuild", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (m != null && m.ReturnType == typeof(bool))
                {
                    try { return t.FullName + ".IsUsingMSBuild()=" + m.Invoke(null, null); } catch (Exception e) { return "IsUsingMSBuild threw " + e.GetType().Name; }
                }
            }
        }
        return "IsUsingMSBuild=not-present";
    }

    internal static string PlayModeSettings()
    {
        return "enterPlayModeOptionsEnabled=" + EditorSettings.enterPlayModeOptionsEnabled +
               "\tenterPlayModeOptions=" + EditorSettings.enterPlayModeOptions +
               "\tenumNames=" + string.Join(",", Enum.GetNames(typeof(EnterPlayModeOptions)).Select(n => n + "=" + (int)Enum.Parse(typeof(EnterPlayModeOptions), n)));
    }

    static string Prop(object o, string name)
    {
        var p = o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (p == null) return "n/a";
        var v = p.GetValue(o);
        if (v is string[] arr) return arr.Length + ":" + string.Join(",", arr.Select(Path.GetFileName));
        return v == null ? "null" : v.ToString();
    }

    public static void Report()
    {
        var sb = new StringBuilder();
        sb.Append("# ").Append(ProbeApp.ProbeRuntime.Header()).Append('\n');
        sb.Append("# ").Append(MsBuildState()).Append('\n');
        sb.Append("# ").Append(PlayModeSettings()).Append('\n');
        foreach (var a in CompilationPipeline.GetAssemblies(AssembliesType.Editor).OrderBy(a => a.name, StringComparer.Ordinal))
        {
            if (!a.name.StartsWith("Probe", StringComparison.Ordinal) && !a.name.StartsWith("App", StringComparison.Ordinal) &&
                !a.name.StartsWith("Assembly-CSharp", StringComparison.Ordinal) && !a.name.StartsWith("Dummy", StringComparison.Ordinal) &&
                !a.name.StartsWith("Empty", StringComparison.Ordinal) && !a.name.StartsWith("Uses", StringComparison.Ordinal)) continue;
            var o = a.compilerOptions;
            sb.Append("ASM\t").Append(a.name)
              .Append("\tanalyzers=").Append(Prop(o, "RoslynAnalyzerDllPaths"))
              .Append("\tadditionalFiles=").Append(Prop(o, "RoslynAdditionalFilePaths"))
              .Append("\truleset=").Append(Prop(o, "RoslynAnalyzerRulesetPath"))
              .Append("\tanalyzerConfig=").Append(Prop(o, "AnalyzerConfigPath"))
              .Append("\targs=").Append(string.Join(" ", o.AdditionalCompilerArguments ?? new string[0]))
              .Append("\trefs=").Append(string.Join(",", a.assemblyReferences.Select(r => r.name)))
              .Append("\tdefines=").Append(string.Join(",", a.defines.Where(d => d.StartsWith("PROBE", StringComparison.Ordinal) || d.StartsWith("HAS_", StringComparison.Ordinal))))
              .Append('\n');
        }
        sb.Append(ProbeApp.ProbeRuntime.GeneratedTypes());
        Write(sb.ToString());
    }

    internal static void Write(string text)
    {
        string path = Arg("-probeOut");
        if (path != null) File.WriteAllText(path, text);
        Debug.Log("PROBE_REPORT\n" + text);
    }

    public static void PlayModeProbe() => PlayModeProbeDriver.Start();

    // ---------------------------------------------------------------- player build
    public static void BuildPlayer()
    {
        string backendName = Arg("-probeBackend") ?? "IL2CPP";
        string location = Arg("-probeBuildOut") ?? "Build/Probe.app";
        const string scenePath = "Assets/Scenes/Empty.unity";
        if (!File.Exists(scenePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, scenePath);
        }
        var target = NamedBuildTarget.Standalone;
        var backend = (ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), backendName);
        PlayerSettings.SetScriptingBackend(target, backend);
        if (PlayerSettings.GetScriptingBackend(target) != backend) { Debug.LogError("backend not applied"); EditorApplication.Exit(3); return; }
        if (backendName == "IL2CPP")
        {
            PlayerSettings.SetIl2CppCompilerConfiguration(target, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Minimal);
        }
        EditorUserBuildSettings.SetPlatformSettings("OSXUniversal", "Architecture", "ARM64");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = location,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None,
        });
        Debug.Log("PROBE_BUILD result=" + report.summary.result + " errors=" + report.summary.totalErrors + " warnings=" + report.summary.totalWarnings +
                  " seconds=" + report.summary.totalTime.TotalSeconds.ToString("F1") + " backend=" + PlayerSettings.GetScriptingBackend(target) +
                  " stripping=" + PlayerSettings.GetManagedStrippingLevel(target));
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
