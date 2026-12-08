// Unity 7 only (copied into Assets/U7Statics with its own asmdef and .globalconfig by run-analyzers.sh).
// Unmarked: plain static state, which UAL0010/UAL0013 should flag when the analysis is on.
// AutoCleaned: the documented [AutoStaticsCleanup] pattern (partial type), which Unity's code generator resets.
using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace U7Statics
{
    public static class Unmarked
    {
        public static int Counter;
        public static event Action Evt;
        public static int Subscribers => Evt == null ? 0 : Evt.GetInvocationList().Length;
    }

    public static partial class AutoCleaned
    {
        [AutoStaticsCleanup] public static int Counter;
        [AutoStaticsCleanup] public static event Action Evt;
        public static int Subscribers => Evt == null ? 0 : Evt.GetInvocationList().Length;
    }

    public static class Probe
    {
        static void Handler() { }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OnPlay()
        {
            Unmarked.Counter++; Unmarked.Evt += Handler;
            AutoCleaned.Counter++; AutoCleaned.Evt += Handler;
            string line = "U7Statics\tunmarked.counter=" + Unmarked.Counter + "\tunmarked.subscribers=" + Unmarked.Subscribers +
                          "\tautoCleaned.counter=" + AutoCleaned.Counter + "\tautoCleaned.subscribers=" + AutoCleaned.Subscribers;
            Debug.Log("PROBE_RELOAD " + line);
#if UNITY_EDITOR
            string dir = System.IO.Path.Combine(Application.dataPath, "../Library");
            string tagFile = System.IO.Path.Combine(dir, "probe-session.txt");
            string tag = System.IO.File.Exists(tagFile) ? System.IO.File.ReadAllText(tagFile).Trim() : "untagged";
            System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "probe-reload.tsv"), tag + "\t" + line + "\n");
#endif
        }
    }
}
