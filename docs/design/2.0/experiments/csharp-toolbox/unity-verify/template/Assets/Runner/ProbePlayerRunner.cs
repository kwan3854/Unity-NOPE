using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Profiling;

namespace Probes
{
    public sealed class ProbePlayerRunner : MonoBehaviour
    {
        private string _out;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-probeOut");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("ProbePlayerRunner");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<ProbePlayerRunner>();
            r._out = args[i + 1];
            r.RunAll();
        }

#if ENABLE_IL2CPP
        private const string Backend = "IL2CPP";
#elif ENABLE_CORECLR
        private const string Backend = "CoreCLR";
#else
        private const string Backend = "Mono";
#endif

        private void Emit(string line)
        {
            File.AppendAllText(_out, line + "\n");
            UnityEngine.Debug.Log(line);
        }

        private void RunAll()
        {
            File.WriteAllText(_out, "");
            Emit("META\tunity\t" + Application.unityVersion);
            Emit("META\tbackend\t" + Backend);
            Emit("META\truntime\t" + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
            Emit("META\tdevelopment\t" + UnityEngine.Debug.isDebugBuild);

            foreach (var kv in ProbeRegistry.All.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                try
                {
                    Emit("PROBE\t" + kv.Key + "\tOK\t" + kv.Value());
                }
                catch (Exception e)
                {
                    Emit("PROBE\t" + kv.Key + "\tFAIL\t" + e.GetType().FullName + ": " + e.Message);
                }
            }

#if UNITY_7000_0_OR_NEWER
            RunOne("b2_patterns_c14", P_B2_PatternsC14.Run);
            RunOne("d2_refstruct_c14", P_D2_RefStructC14.Run);
            RunOne("e_static_abstract", P_E_StaticAbstract.Run);
            RunOne("f_generic_attributes", P_F_GenericAttributes.Run);
            RunOne("g_extension_members", P_G_ExtensionMembers.Run);
#endif

            // Micro-timing benchmark of value-type generic Result<int, SmallErr> pipeline to compare
            // IL2CPP OptimizeSpeed (specialized generics) vs OptimizeSize (Full Generic Sharing).
            RunGenericSpeedProbe();

            Emit("DONE");
            Application.Quit(0);
        }

        private void RunOne(string name, Func<string> fn)
        {
            try
            {
                Emit("PROBE\t" + name + "\tOK\t" + fn());
            }
            catch (Exception e)
            {
                Emit("PROBE\t" + name + "\tFAIL\t" + e.GetType().FullName + ": " + e.Message);
            }
        }

        private static Result<int, SmallErr> Step1(int x) => (x & 3) == 0 ? new SmallErr(1, (short)x) : x + 1;
        private static Result<int, SmallErr> Step2(int x) => x * 3;

        private void RunGenericSpeedProbe()
        {
            const int N = 500_000;
            long sum = 0;
            // Warmup
            for (int i = 0; i < 10_000; i++)
            {
                var r = Step1(i);
                if (r.TryGetValue(out var v, out var e))
                    sum += Step2(v).TryGetValue(out var v2, out _) ? v2 : 0;
                else
                    sum += e.ToCode();
            }

            long bestTicks = long.MaxValue;
            long alloc = 0;
            for (int pass = 0; pass < 5; pass++)
            {
                long memBefore = GC.GetTotalMemory(false);
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < N; i++)
                {
                    var r = Step1(i);
                    if (r.TryGetValue(out var v, out var e))
                        sum += Step2(v).TryGetValue(out var v2, out _) ? v2 : 0;
                    else
                        sum += e.ToCode();
                }
                sw.Stop();
                long memAfter = GC.GetTotalMemory(false);
                if (sw.ElapsedTicks < bestTicks) bestTicks = sw.ElapsedTicks;
                alloc = memAfter - memBefore;
            }
            double nsPerOp = (bestTicks * 1_000_000_000.0 / Stopwatch.Frequency) / N;
            Emit("BENCH\ttryget_vv_500k\tOK\tmin_ns=" + nsPerOp.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
                 + "; heap_delta=" + alloc + "; checksum=" + sum);
        }
    }
}
