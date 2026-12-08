// Player side. Command line: -probeOut <file> [-probePasses n] [-probeLogOps n] [-probeCaptureOps n]
// 1. writes what each mechanism hands to Application.logMessageReceived (the same text Player.log gets), once with
//    the default stack-trace settings and once with StackTraceLogType.None for Error and Exception;
// 2. writes the strings [CallerFilePath] baked into this build;
// 3. times the capture variants (g) and one "log this failure" call per mechanism and setting.
using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Game;
using UnityEngine;
using Debug = UnityEngine.Debug;
using A = ProbeLib.Assets;
using E = ProbeLib.Embedded;
using F = ProbeLib.File;
using C = ProbeLib.Cache;

namespace Probe
{
    public sealed class PlayerProbe : MonoBehaviour
    {
        private string _out;
        private int _passes = 7, _logOps = 200, _captureOps = 20000;
        private readonly StringBuilder _sb = new StringBuilder();
        private string _lastCondition, _lastStack;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-probeOut") < 0) return;
            var go = new GameObject("SaveSystem");
            DontDestroyOnLoad(go);
            var p = go.AddComponent<PlayerProbe>();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-probeOut") p._out = args[i + 1];
                else if (args[i] == "-probePasses") p._passes = int.Parse(args[i + 1]);
                else if (args[i] == "-probeLogOps") p._logOps = int.Parse(args[i + 1]);
                else if (args[i] == "-probeCaptureOps") p._captureOps = int.Parse(args[i + 1]);
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            p.StartCoroutine(p.Run());
        }

#if ENABLE_IL2CPP
        private const string Backend = "IL2CPP";
#elif ENABLE_CORECLR
        private const string Backend = "CoreCLR";
#else
        private const string Backend = "Mono";
#endif

        private void OnLog(string condition, string stackTrace, LogType type) { _lastCondition = condition; _lastStack = stackTrace; }

        private IEnumerator Run()
        {
            yield return null;
            yield return null;
            Bench.RememberDefaults();
            _sb.AppendLine("# player probe");
            _sb.AppendLine("unity\t" + Application.unityVersion);
            _sb.AppendLine("framework\t" + RuntimeInformation.FrameworkDescription);
            _sb.AppendLine("backend\t" + Backend);
            _sb.AppendLine("isDebugBuild\t" + Debug.isDebugBuild);
            _sb.AppendLine("stackTraceLogType.Error\t" + Application.GetStackTraceLogType(LogType.Error));
            _sb.AppendLine("stackTraceLogType.Exception\t" + Application.GetStackTraceLogType(LogType.Exception));
            _sb.AppendLine("stackTraceLogType.Log\t" + Application.GetStackTraceLogType(LogType.Log));
            _sb.AppendLine("allocProbe\t" + Bench.AllocProbeName);
            _sb.AppendLine();

            _sb.AppendLine("## [CallerFilePath] and PDB file names in this build");
            _sb.AppendLine("caller.Assets/Game (user code)\t" + SaveGame.Load().File + ":" + SaveGame.Load().Line);
            _sb.AppendLine("caller.lib.Assets\t" + A.Log.OwnCallerFilePath());
            _sb.AppendLine("caller.lib.Embedded\t" + E.Log.OwnCallerFilePath());
            _sb.AppendLine("caller.lib.File\t" + F.Log.OwnCallerFilePath());
            _sb.AppendLine("caller.lib.Cache\t" + C.Log.OwnCallerFilePath());
            _sb.AppendLine("frame.lib.File\t" + (F.Log.OwnFrameFile() ?? "(null)"));
            var g2 = F.ProbeError.NewStackTrace("x");
            _sb.AppendLine("g2.firstFrame\t" + (g2.File ?? "(null)") + ":" + g2.Line + " " + g2.Member);
            _sb.AppendLine("g4.throwTrace\t" + Esc(F.ProbeError.NewThrow("x").Trace));
            _sb.AppendLine();
            Flush();

            Application.logMessageReceived += OnLog;
            var ctx = gameObject;
            var create = SaveGame.CreateSite;
            string rel = "Assets/Game/SaveGame.cs";
            string synthetic = "Game.SaveGame:Load () (at " + rel + ":" + create.Line + ")";
            string hyperlink = "<a href=\"" + rel + "\" line=\"" + create.Line + "\">" + rel + ":" + create.Line + "</a>";
            for (int pass = 0; pass < 2; pass++)
            {
                string setting = pass == 0 ? "default" : "StackTraceLogType.None";
                if (pass == 1)
                {
                    Application.SetStackTraceLogType(LogType.Error, StackTraceLogType.None);
                    Application.SetStackTraceLogType(LogType.Exception, StackTraceLogType.None);
                }
                _sb.AppendLine("## entries, " + setting);
                Debug.Log("=== PROBE-ENTRIES-BEGIN " + setting);
                Entry(setting, "a.plain", () => SaveGame.A_File("[a] Save.Corrupt", ctx));
                Entry(setting, "b.hidden", () => SaveGame.B_File("[b] Save.Corrupt", ctx));
                Entry(setting, "b.nested", () => SaveGame.B_Nested("[b2] Save.Corrupt", ctx));
                Entry(setting, "c.stacktracehidden", () => SaveGame.C_StackTraceHidden("[c1] Save.Corrupt", ctx));
                Entry(setting, "c.debuggerhidden", () => SaveGame.C_DebuggerHidden("[c2] Save.Corrupt", ctx));
                Entry(setting, "c.stepthrough", () => SaveGame.C_DebuggerStepThrough("[c3] Save.Corrupt", ctx));
                Entry(setting, "c.inlined", () => SaveGame.C_Inlined("[c4] Save.Corrupt", ctx));
                Entry(setting, "d.nostacktrace+synthetic", () => SaveGame.D_NoStacktrace("[d1] Save.Corrupt\n" + synthetic, ctx));
                Entry(setting, "e.hyperlink", () => SaveGame.D_NoStacktrace("[e1] Save.Corrupt " + hyperlink, ctx));
                Entry(setting, "f.exception.synthetic", () => SaveGame.F_Exception("[f1] Save.Corrupt", synthetic, ctx));
                Entry(setting, "s.LogIfFailed", () => SaveGame.S_LogIfFailed(ctx));
                Entry(setting, "r.recipe", () => SaveGame.R_Recipe(ctx));
                Debug.Log("=== PROBE-ENTRIES-END " + setting);
                _sb.AppendLine();
                Flush();
                yield return null;
            }
            Application.SetStackTraceLogType(LogType.Error, StackTraceLogType.ScriptOnly);
            Application.SetStackTraceLogType(LogType.Exception, StackTraceLogType.ScriptOnly);
            Bench.RememberDefaults();
            Application.logMessageReceived -= OnLog;
            yield return null;

            var capture = Bench.CaptureCases(_captureOps);
            Bench.RunAll(capture, _passes);
            _sb.AppendLine("## capture cost");
            _sb.Append(Bench.Table(capture, "player-" + Backend + (Debug.isDebugBuild ? "-dev" : "-release")));
            _sb.AppendLine();
            Flush();
            yield return null;

            Debug.Log("=== PROBE-LOGBENCH-BEGIN");
            var logs = Bench.LogCases(_logOps, ctx, synthetic);
            Bench.RunAll(logs, _passes);
            Debug.Log("=== PROBE-LOGBENCH-END");
            _sb.AppendLine("## log call cost (each call writes one entry to Player.log)");
            _sb.Append(Bench.Table(logs, "player-" + Backend + (Debug.isDebugBuild ? "-dev" : "-release")));
            _sb.AppendLine("sink\t" + Bench.Sink);
            Flush();
            yield return null;
            Application.Quit(0);
        }

        private void Entry(string setting, string id, Func<Site> call)
        {
            _lastCondition = _lastStack = null;
            Site site = call();
            _sb.AppendLine("entry\t" + setting + "\t" + id + "\tcall=" + Path.GetFileName(site.File) + ":" + site.Line
                           + "\tcondition=" + Esc(_lastCondition) + "\tstackTrace=" + Esc(_lastStack));
        }

        private static string Esc(string s) => s == null ? "(null)" : s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");

        private void Flush()
        {
            if (_out == null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_out)));
            File.WriteAllText(_out, _sb.ToString());
        }
    }
}
