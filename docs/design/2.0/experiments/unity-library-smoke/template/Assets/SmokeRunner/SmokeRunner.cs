// Runs every registered LibrarySmoke inside a Unity player and writes one line per step.
// Command line: -smokeOut <file> [-smokeStepTimeout <seconds>]
// Line format (tab separated):  SMOKE <library> <step> OK|FAIL|NA|TIMEOUT <detail>
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Smoke
{
    public sealed class SmokeRunner : MonoBehaviour
    {
        private string _out;
        private float _stepTimeout = 10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-smokeOut");
            if (i < 0 || i + 1 >= args.Length) return;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            var go = new GameObject("SmokeRunner");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<SmokeRunner>();
            r._out = args[i + 1];
            int j = Array.IndexOf(args, "-smokeStepTimeout");
            if (j >= 0 && j + 1 < args.Length) r._stepTimeout = float.Parse(args[j + 1]);
            File.WriteAllText(r._out, "");
            Application.targetFrameRate = 120;
            r.StartCoroutine(r.Run());
        }

        private void Update() => Gate.Tick();

        private void Emit(string line)
        {
            File.AppendAllText(_out, line + "\n");
            Debug.Log(line);
        }

#if ENABLE_IL2CPP
        private const string Backend = "IL2CPP";
#elif ENABLE_CORECLR
        private const string Backend = "CoreCLR";
#else
        private const string Backend = "Mono";
#endif

        private IEnumerator Run()
        {
            Emit("META\tunity\t" + Application.unityVersion);
            Emit("META\tbackend\t" + Backend);
            Emit("META\truntime\t" + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
            Emit("META\tdevelopment\t" + Debug.isDebugBuild);
            List<LibrarySmoke> libs;
            lock (SmokeRegistry.All) libs = SmokeRegistry.All.OrderBy(l => l.Name, StringComparer.Ordinal).ToList();
            Emit("META\tlibraries\t" + string.Join(",", libs.Select(l => l.Name)));

            foreach (var lib in libs)
            {
                List<SmokeStep> steps;
                try { steps = lib.Steps().ToList(); }
                catch (Exception e)
                {
                    Emit("SMOKE\t" + lib.Name + "\t(steps)\tFAIL\t" + Describe.Exception(e));
                    continue;
                }

                foreach (var step in steps)
                {
                    string head = "SMOKE\t" + lib.Name + "\t" + step.Name + "\t";
                    if (step.NotApplicable != null) { Emit(head + "NA\t" + step.NotApplicable); continue; }
                    if (step.Sync != null)
                    {
                        try { Emit(head + "OK\t" + Describe.OneLine(step.Sync())); }
                        catch (Exception e) { Emit(head + "FAIL\t" + Describe.Exception(e)); }
                        continue;
                    }

                    Task<string> task = null;
                    try { task = step.Async(); }
                    catch (Exception e) { Emit(head + "FAIL\t(sync part) " + Describe.Exception(e)); continue; }

                    float until = Time.realtimeSinceStartup + _stepTimeout;
                    while (!task.IsCompleted && Time.realtimeSinceStartup < until) yield return null;

                    if (!task.IsCompleted) Emit(head + "TIMEOUT\tnot completed after " + _stepTimeout + " s");
                    else if (task.IsFaulted) Emit(head + "FAIL\t" + Describe.Exception(task.Exception));
                    else if (task.IsCanceled) Emit(head + "FAIL\ttask canceled");
                    else Emit(head + "OK\t" + Describe.OneLine(task.Result));
                }
            }

            Emit("DONE");
            Application.Quit(0);
        }
    }
}
