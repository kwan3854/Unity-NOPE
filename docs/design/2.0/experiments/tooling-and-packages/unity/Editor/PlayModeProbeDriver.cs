// Drives two play sessions under each "Enter Play Mode" setting, surviving the domain reloads it causes.
// State lives in Library/probe-driver.txt (step index, domain id at the last forced reload, start time, output path).
// ReloadProbe (Assembly-CSharp) appends one line per session to Library/probe-reload.tsv, tagged with Library/probe-session.txt.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class PlayModeProbeDriver
{
    static readonly string DomainId = Guid.NewGuid().ToString("N").Substring(0, 8);
    const string StateFile = "Library/probe-driver.txt";
    const string SessionFile = "Library/probe-session.txt";
    const string ResultFile = "Library/probe-reload.tsv";
    static int s_Frames;

    struct Mode { public string Name; public bool Keep; public bool Enabled; public EnterPlayModeOptions Options; }

    static readonly Mode[] Modes =
    {
        // First the project's own setting, untouched.
        new Mode { Name = "AsFound", Keep = true },
        new Mode { Name = "ReloadDomainAndScene(optionsDisabled)", Enabled = false, Options = EnterPlayModeOptions.None },
        new Mode { Name = "ReloadSceneOnly(DisableDomainReload)", Enabled = true, Options = EnterPlayModeOptions.DisableDomainReload },
        new Mode { Name = "NoReload(DisableDomainReload|DisableSceneReload)", Enabled = true, Options = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload },
    };

    // Per mode: 0 configure + force a reload, 1 wait for it, then twice: tag, enter, wait playing, wait frames, exit, wait edit.
    const int StepsPerMode = 2 + 2 * 6;

    static PlayModeProbeDriver()
    {
        if (File.Exists(StateFile)) EditorApplication.update += Tick;
        File.AppendAllText("Library/probe-domains.txt", DateTime.Now.ToString("HH:mm:ss.fff") + " domain " + DomainId + " loaded, playing=" + EditorApplication.isPlayingOrWillChangePlaymode + "\n");
    }

    public static void Start()
    {
        string outPath = ProbeEditor.Arg("-probeOut") ?? Path.GetFullPath("probe-playmode.txt");
        File.Delete(ResultFile);
        File.WriteAllText(ResultFile, "# " + ProbeApp.ProbeRuntime.Header() + "\n# initial " + ProbeEditor.PlayModeSettings() + "\n# " + ProbeEditor.MsBuildState() + "\n");
        Save(0, "", DateTime.UtcNow.Ticks, outPath);
        EditorApplication.update += Tick;
    }

    static void Save(int step, string domain, long startTicks, string outPath) =>
        File.WriteAllText(StateFile, step + "\n" + domain + "\n" + startTicks + "\n" + outPath + "\n");

    static void Tick()
    {
        if (!File.Exists(StateFile)) { EditorApplication.update -= Tick; return; }
        string[] s = File.ReadAllLines(StateFile);
        int step = int.Parse(s[0]); string domain = s[1]; long start = long.Parse(s[2]); string outPath = s[3];
        if (TimeSpan.FromTicks(DateTime.UtcNow.Ticks - start).TotalSeconds > 900) { Finish(outPath, "TIMEOUT at step " + step); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

        int modeIndex = step / StepsPerMode, sub = step % StepsPerMode;
        if (modeIndex >= Modes.Length) { Finish(outPath, "done"); return; }
        var mode = Modes[modeIndex];
        void Next() => Save(step + 1, domain, start, outPath);

        switch (sub)
        {
            case 0:
                if (EditorApplication.isPlaying) return;
                if (!mode.Keep)
                {
                    EditorSettings.enterPlayModeOptionsEnabled = mode.Enabled;
                    EditorSettings.enterPlayModeOptions = mode.Options;
                }
                File.AppendAllText(ResultFile, "# mode " + mode.Name + " -> " + ProbeEditor.PlayModeSettings() + "\n");
                Save(step + 1, DomainId, start, outPath);
                EditorUtility.RequestScriptReload(); // start each mode from a freshly loaded domain
                return;
            case 1:
                if (domain == DomainId) return; // still the old domain
                Next(); return;
        }
        int session = (sub - 2) / 6 + 1, phase = (sub - 2) % 6;
        switch (phase)
        {
            case 0: File.WriteAllText(SessionFile, mode.Name + "\tsession" + session); s_Frames = 0; Next(); return;
            case 1: Next(); EditorApplication.EnterPlaymode(); return;
            case 2: if (EditorApplication.isPlaying) { s_Frames = 0; Next(); } return;
            case 3: if (++s_Frames > 20) Next(); return;
            case 4: Next(); EditorApplication.ExitPlaymode(); return;
            case 5: if (!EditorApplication.isPlayingOrWillChangePlaymode) Next(); return;
        }
    }

    static void Finish(string outPath, string why)
    {
        EditorApplication.update -= Tick;
        File.Delete(StateFile);
        File.AppendAllText(ResultFile, "# finished: " + why + "\n");
        string domains = File.Exists("Library/probe-domains.txt") ? File.ReadAllText("Library/probe-domains.txt") : "";
        File.WriteAllText(outPath, File.ReadAllText(ResultFile) + "# domain loads:\n" + domains);
        Debug.Log("PROBE_PLAYMODE " + why + "\n" + File.ReadAllText(outPath));
        EditorApplication.Exit(why == "done" ? 0 : 2);
    }
}
