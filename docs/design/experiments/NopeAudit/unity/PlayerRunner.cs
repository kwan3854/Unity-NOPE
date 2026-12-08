// Runs the audit scenarios inside a built player (Mono or IL2CPP) and writes the result table to a file.
// Launch: <player> -batchmode -nographics -auditOut /absolute/path/result.tsv [-auditLabel name] [-auditProbeOnly]
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace NopeAudit
{
    public static class PlayerRunner
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            string outPath = null;
#if ENABLE_IL2CPP
            string label = "il2cpp";
#else
            string label = "mono-player";
#endif
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-auditOut") outPath = args[i + 1];
                if (args[i] == "-auditLabel") label = args[i + 1];
            }
            if (outPath == null) return; // normal launch: do nothing
#if AUDIT_ROOT_UNITASK
            // code-size.sh: keeps the UniTask assembly in the player without anything from NOPE.
            if (Cysharp.Threading.Tasks.UniTask.CompletedTask.Status != Cysharp.Threading.Tasks.UniTaskStatus.Succeeded) return;
#endif
#if AUDIT_ROOT_NOPE
            // code-size.sh: keeps NOPE.Runtime in the player without instantiating any of its generic code.
            if (default(NOPE.Runtime.Core.Unit).Equals(null)) return;
#endif
            bool probeOnly = Array.IndexOf(args, "-auditProbeOnly") >= 0;

            var sb = new StringBuilder();
            sb.AppendLine("# unity " + Application.unityVersion + " / " + SystemInfo.processorType + " / " + label
                          + " / " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
            try
            {
                Probes.Report(line => sb.AppendLine("PROBE\t" + label + "\t" + line));
                if (!probeOnly)
                {
                    AllCases.ReportSizes((variant, type, size) => sb.AppendLine("SIZE\t" + label + "\t" + variant + "\t" + type + "\t" + size));
                    MiniHarness.RunAll(AllCases.Create(), label, line => sb.AppendLine("RESULT\t" + line));
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR\t" + ex);
            }
            File.WriteAllText(outPath, sb.ToString());
            Application.Quit(0);
        }
    }
}
