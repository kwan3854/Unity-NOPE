// Static state that a play session leaves behind (copied into Assets/Scripts, i.e. Assembly-CSharp).
// Each play session increments a counter and subscribes a handler to a static event. With a domain (code) reload between
// sessions both start from zero again; without one they accumulate. ResetCounter shows the documented library pattern:
// reset in [RuntimeInitializeOnLoadMethod(SubsystemRegistration)].
// In the Editor every session appends one line to Library/probe-reload.tsv; in a player, ProbeRuntime writes its report.
using System;
using UnityEngine;

namespace ProbeApp
{
    public static class ReloadProbe
    {
        public static int Counter;
        public static int ResetCounter;
        public static int FieldInitRuns;
        static readonly int InitMarker = ++FieldInitRuns; // static field initializer: runs once per type load
        public static event Action Evt;
        public static int Subscribers => Evt == null ? 0 : Evt.GetInvocationList().Length;
        static void Handler() { }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { ResetCounter = 0; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OnPlay()
        {
            Counter++;
            ResetCounter++;
            Evt += Handler;
            string line = "Assembly-CSharp\tcounter=" + Counter + "\tsubscribers=" + Subscribers + "\tresetCounter=" + ResetCounter +
                          "\tfieldInitRuns=" + FieldInitRuns + "\tinitMarker=" + InitMarker;
            string pkg = ProbePkgPlain.PkgStatics.OnPlay();
            Debug.Log("PROBE_RELOAD " + line + " | " + pkg);
#if UNITY_EDITOR
            System.IO.File.AppendAllText(System.IO.Path.Combine(Application.dataPath, "../Library/probe-reload.tsv"),
                ProbeSessionTag.Current + "\t" + line + "\n" + ProbeSessionTag.Current + "\t" + pkg + "\n");
#endif
        }
    }

    // The Editor driver sets this (through a file) so each line says which setting and which session it belongs to.
    public static class ProbeSessionTag
    {
        public static string Current
        {
            get
            {
#if UNITY_EDITOR
                string path = System.IO.Path.Combine(Application.dataPath, "../Library/probe-session.txt");
                return System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path).Trim() : "untagged";
#else
                return "player";
#endif
            }
        }
    }
}
