// Entry point in players and in Editor play mode. Does nothing unless the command line has -fnOut <file>.
//   -fnOut <tsv> -fnLabel <target name> [-fnBenchOut <tsv> -fnBenchPasses 3 -fnBenchSamples 11 -fnBenchOps 1048576]
// Editor edit mode runs Probes.All from Editor/FakeNullEditor.cs instead.
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace FakeNull
{
    public sealed class FakeNullRunner : MonoBehaviour
    {
        private string _out, _label, _benchOut;
        private int _passes = 3, _samples = 11, _ops = 1 << 20;
        private string _current = "(startup)";

        public static string Arg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Arg("-fnOut") == null) return;
            var go = new GameObject("FakeNullRunner");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<FakeNullRunner>();
            runner._out = Arg("-fnOut");
            runner._label = Arg("-fnLabel") ?? "unlabelled";
            runner._benchOut = Arg("-fnBenchOut");
            if (Arg("-fnBenchPasses") != null) runner._passes = int.Parse(Arg("-fnBenchPasses"));
            if (Arg("-fnBenchSamples") != null) runner._samples = int.Parse(Arg("-fnBenchSamples"));
            if (Arg("-fnBenchOps") != null) runner._ops = int.Parse(Arg("-fnBenchOps"));
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.logMessageReceived += runner.OnLog;
            runner.StartCoroutine(runner.Main());
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception) return;
#if UNITY_EDITOR
            // The Unity 7 alpha Editor logs its own exceptions (QuickSearch indexing) during play mode: ignore those.
            if (stackTrace == null || !stackTrace.Contains("FakeNull")) return;
#endif
            Application.logMessageReceived -= OnLog;
            File.WriteAllText(_out + ".FAILED.txt", "While: " + _current + "\n" + condition + "\n" + stackTrace);
            Quit(3);
        }

        private IEnumerator Main()
        {
            yield return null; // let the first scene finish loading
            var rec = new Recorder(_label, Application.isEditor ? "play" : "player");
            _current = "probes";
            IEnumerator body = Probes.All(rec, true);
            while (true)
            {
                object cur;
                try
                {
                    if (!body.MoveNext()) break;
                    cur = body.Current;
                }
                catch (Exception e)
                {
                    rec.Row("(runner)", "throws " + e.GetType().Name, Recorder.FirstLine(e.Message) + " @ " + Recorder.FirstLine(e.StackTrace));
                    break;
                }
                yield return cur;
            }
            File.WriteAllText(_out, EnvHeader(_label, Application.isEditor ? "play" : "player") + rec.Sb);
            Debug.Log("FakeNull: wrote " + rec.Rows + " rows to " + _out);

            if (_benchOut != null)
            {
                _current = "bench";
                var sb = new StringBuilder(EnvHeader(_label, "bench"));
                sb.Append("# bench: passes=").Append(_passes).Append(" samples/pass=").Append(_samples).Append(" ops/sample=").Append(_ops).Append('\n');
                yield return Bench.Run(sb, _label, _passes, _samples, _ops);
                File.WriteAllText(_benchOut, sb.ToString());
                Debug.Log("FakeNull: wrote bench to " + _benchOut);
            }
            Quit(0);
        }

        private static void Quit(int code)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(code);
#else
            Application.Quit(code);
#endif
        }

        public static string EnvHeader(string label, string mode)
        {
            var da = (DebuggableAttribute)Attribute.GetCustomAttribute(typeof(Recorder).Assembly, typeof(DebuggableAttribute));
            bool optimized = da == null || !da.IsJITOptimizerDisabled;
            string defines = "";
#if ENABLE_IL2CPP
            defines += " ENABLE_IL2CPP";
#endif
#if ENABLE_MONO
            defines += " ENABLE_MONO";
#endif
#if ENABLE_CORECLR
            defines += " ENABLE_CORECLR";
#endif
#if DEVELOPMENT_BUILD
            defines += " DEVELOPMENT_BUILD";
#endif
#if UNITY_EDITOR
            defines += " UNITY_EDITOR";
#endif
            var sb = new StringBuilder();
            sb.Append("# target: ").Append(label).Append(" (mode ").Append(mode).Append(")\n");
            sb.Append("# Application.unityVersion: ").Append(Application.unityVersion).Append('\n');
            sb.Append("# RuntimeInformation.FrameworkDescription: ").Append(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription).Append('\n');
            sb.Append("# defines:").Append(defines).Append('\n');
            sb.Append("# Application.isEditor=").Append(Application.isEditor).Append(" isPlaying=").Append(Application.isPlaying)
              .Append(" Debug.isDebugBuild=").Append(Debug.isDebugBuild).Append(" Assembly-CSharp optimized (DebuggableAttribute)=").Append(optimized).Append('\n');
            sb.Append("# platform: ").Append(Application.platform).Append(", ").Append(SystemInfo.processorType).Append(", ")
              .Append(SystemInfo.operatingSystem).Append(", ").Append(System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture).Append('\n');
            sb.Append("# columns: target\tmode\tgroup\tsubject\tview\texpression\tresult\tmessage\n");
            return sb.ToString();
        }
    }
}
