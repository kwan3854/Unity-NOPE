// Lists every generated ProbeGenerated.* type in every loaded assembly (Editor and player), with its Info() string.
// In a player started with `-probeOut <file>` it writes the report and quits.
using System;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace ProbeApp
{
    public static class ProbeRuntime
    {
        public static string Header()
        {
            string backend =
#if ENABLE_IL2CPP
                "IL2CPP";
#elif ENABLE_CORECLR
                "CoreCLR";
#elif ENABLE_MONO
                "Mono";
#else
                "unknown";
#endif
            return "unity=" + Application.unityVersion + "\tframework=" + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription +
                   "\tbackendDefine=" + backend + "\tisEditor=" + Application.isEditor + "\tdebugBuild=" + Debug.isDebugBuild;
        }

        public static string GeneratedTypes()
        {
            var sb = new StringBuilder();
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies().OrderBy(a => a.GetName().Name, StringComparer.Ordinal))
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                foreach (var t in types.Where(t => t.Namespace == "ProbeGenerated").OrderBy(t => t.Name, StringComparer.Ordinal))
                {
                    var info = t.GetMethod("Info", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null) as string;
                    sb.Append("GEN\t").Append(asm.GetName().Name).Append('\t').Append(t.Name).Append('\t').Append(info).Append('\n');
                }
            }
            return sb.ToString();
        }

        // A compile-time reference: Assembly-CSharp only compiles if the Assets-level incremental generator ran for it.
        public static string DirectReference() => ProbeGenerated.Inc_C.Info();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void PlayerReport()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-probeOut");
            if (Application.isEditor || i < 0 || i + 1 >= args.Length) return;
            var sb = new StringBuilder();
            sb.Append("# ").Append(Header()).Append('\n');
            sb.Append("DIRECT\tAssembly-CSharp\tInc_C\t").Append(DirectReference()).Append('\n');
            sb.Append(GeneratedTypes());
            sb.Append("RELOAD\tcounter=").Append(ReloadProbe.Counter).Append("\tresetCounter=").Append(ReloadProbe.ResetCounter).Append('\n');
            System.IO.File.WriteAllText(args[i + 1], sb.ToString());
            Application.Quit(0);
        }
    }
}
