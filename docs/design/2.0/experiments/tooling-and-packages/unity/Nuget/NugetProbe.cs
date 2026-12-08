// Part 2 report (Assets/Editor of the NuGet probe project).
//   -executeMethod NugetProbe.Report -probeOut <file>
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

public static class NugetProbe
{
    public static void Report()
    {
        var sb = new StringBuilder();
        sb.Append("# unity=").Append(Application.unityVersion).Append("\tframework=")
          .Append(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription).Append('\n');
        foreach (var a in CompilationPipeline.GetAssemblies(AssembliesType.Editor).Where(a => a.name.StartsWith("Uses", StringComparison.Ordinal) ||
                     a.name.StartsWith("Dummy", StringComparison.Ordinal) || a.name.StartsWith("Assembly-CSharp", StringComparison.Ordinal) || a.name.StartsWith("NuDep", StringComparison.Ordinal)))
            sb.Append("ASM\t").Append(a.name).Append("\tdefines=")
              .Append(string.Join(",", a.defines.Where(d => d.StartsWith("HAS_", StringComparison.Ordinal) || d.StartsWith("PROBE_", StringComparison.Ordinal))))
              .Append("\trefs=").Append(string.Join(",", a.compiledAssemblyReferences.Select(Path.GetFileName).Where(n => n.StartsWith("CSharpFunctional") || n.StartsWith("Dummy") || n.StartsWith("Microsoft.Bcl") || n.StartsWith("System.Runtime.CompilerServices.Unsafe"))))
              .Append('\n');
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies().OrderBy(x => x.GetName().Name))
        {
            string n = asm.GetName().Name;
            if (!(n.StartsWith("CSharpFunctional") || n.StartsWith("Dummy") || n.StartsWith("UsesCfe") || n.StartsWith("NuDep") || n.StartsWith("Microsoft.Bcl.Async") || n == "System.Runtime.CompilerServices.Unsafe")) continue;
            string loc; try { loc = asm.Location; } catch { loc = "?"; }
            loc = loc.Replace(Path.GetFullPath("."), "<project>");
            sb.Append("LOADED\t").Append(asm.GetName().FullName).Append('\t').Append(loc).Append('\n');
        }
        foreach (var call in new[] { "UsesCfe.Api, UsesCfe", "ProbeApp.UseNuget, Assembly-CSharp", "Dummy.Core.Info, Dummy.Core", "NuDep.Api, NuDep" })
        {
            try
            {
                var t = Type.GetType(call);
                var m = t?.GetMethod(t.Name == "Info" ? "Describe" : "Run", BindingFlags.Public | BindingFlags.Static);
                sb.Append("CALL\t").Append(call).Append('\t').Append(m == null ? "type or method not found" : m.Invoke(null, null)).Append('\n');
            }
            catch (Exception e) { sb.Append("CALL\t").Append(call).Append("\tthrew ").Append(e.GetBaseException().GetType().Name).Append(": ").Append(e.GetBaseException().Message).Append('\n'); }
        }
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-probeOut");
        if (i >= 0 && i + 1 < args.Length) File.WriteAllText(args[i + 1], sb.ToString());
        Debug.Log("NUGET_PROBE\n" + sb);
    }
}
