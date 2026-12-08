// Timing and allocation helpers shared by the Editor probe (ConsoleProbe.cs) and the player probe (PlayerProbe.cs).
// Every benchmark runs `passes` times, interleaved with the others; each pass times `ops` operations.
// Reported: minimum and median ns/op over the passes, and bytes/op from a separate allocation pass.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;
using F = ProbeLib.File;

namespace Probe
{
    public sealed class BenchCase
    {
        public string Group, Name;
        public Action<int> Run;           // runs n operations
        public Action Before, After;      // settings to apply around every pass (stack trace type, ...)
        public int Ops;
        public readonly List<double> NsPerOp = new List<double>();
        public double BytesPerOp = double.NaN;
    }

    public static class Bench
    {
        public static string AllocProbeName
        {
            get
            {
#if ENABLE_IL2CPP
                return "GC.GetTotalMemory growth with GarbageCollector.GCMode=Disabled (IL2CPP has no per-thread counter)";
#elif UNITY_7000_0_OR_NEWER
                return "GC.GetAllocatedBytesForCurrentThread (CoreCLR)";
#else
                return "GC.GetTotalMemory growth after GC.Collect (Mono Editor; approximate)";
#endif
            }
        }

        private static long Allocated()
        {
#if ENABLE_IL2CPP || !UNITY_7000_0_OR_NEWER
            return GC.GetTotalMemory(false);
#else
            return GC.GetAllocatedBytesForCurrentThread();
#endif
        }

        private static void AllocBegin()
        {
#if ENABLE_IL2CPP || !UNITY_7000_0_OR_NEWER
            GC.Collect();
#endif
#if ENABLE_IL2CPP
            UnityEngine.Scripting.GarbageCollector.GCMode = UnityEngine.Scripting.GarbageCollector.Mode.Disabled;
#endif
        }

        private static void AllocEnd()
        {
#if ENABLE_IL2CPP
            UnityEngine.Scripting.GarbageCollector.GCMode = UnityEngine.Scripting.GarbageCollector.Mode.Enabled;
#endif
        }

        public static void RunAll(List<BenchCase> cases, int passes, Action<string> progress = null)
        {
            var sw = new Stopwatch();
            // warm-up: three rounds separated by idle time. CoreCLR installs tier-1 code from a background thread
            // after a quiet period of about 100 ms; the pauses let that happen before anything is timed.
            for (int w = 0; w < 3; w++)
            {
                foreach (var c in cases) { c.Before?.Invoke(); c.Run(Math.Max(1, c.Ops / 4)); c.After?.Invoke(); }
                System.Threading.Thread.Sleep(200);
            }

            for (int p = 0; p < passes; p++)
            {
                foreach (var c in cases)
                {
                    c.Before?.Invoke();
                    sw.Restart();
                    c.Run(c.Ops);
                    sw.Stop();
                    c.After?.Invoke();
                    c.NsPerOp.Add(sw.Elapsed.TotalMilliseconds * 1e6 / c.Ops);
                }
                progress?.Invoke("pass " + (p + 1) + "/" + passes);
            }

            // allocation: three passes, minimum
            foreach (var c in cases)
            {
                double best = double.MaxValue;
                for (int r = 0; r < 3; r++)
                {
                    c.Before?.Invoke();
                    AllocBegin();
                    long before = Allocated();
                    c.Run(c.Ops);
                    long after = Allocated();
                    AllocEnd();
                    c.After?.Invoke();
                    best = Math.Min(best, (after - before) / (double)c.Ops);
                }
                c.BytesPerOp = best;
            }
        }

        public static string Table(List<BenchCase> cases, string label)
        {
            var sb = new StringBuilder();
            sb.AppendLine("label\tgroup\tcase\tops_per_pass\tpasses\tns_min\tns_median\tbytes_per_op");
            foreach (var c in cases)
            {
                var s = new List<double>(c.NsPerOp); s.Sort();
                double median = s.Count == 0 ? double.NaN : (s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2);
                sb.Append(label).Append('\t').Append(c.Group).Append('\t').Append(c.Name).Append('\t').Append(c.Ops).Append('\t')
                  .Append(s.Count).Append('\t').Append(F1(s.Count > 0 ? s[0] : double.NaN)).Append('\t').Append(F1(median)).Append('\t')
                  .Append(F1(c.BytesPerOp)).AppendLine();
            }
            return sb.ToString();
        }

        private static string F1(double v) => v.ToString("F1", CultureInfo.InvariantCulture);

        // ---- the benchmark lists ----

        public static int Sink;

        /// <summary>Mechanism g: what it costs to remember where an error value was created.</summary>
        public static List<BenchCase> CaptureCases(int ops)
        {
            return new List<BenchCase>
            {
                new BenchCase { Group = "capture", Name = "g1 New + [Caller*] attributes", Ops = ops,
                    Run = n => { for (int i = 0; i < n; i++) Sink += F.ProbeError.New("Save.Corrupt").Line; } },
                new BenchCase { Group = "capture", Name = "g2 new StackTrace(1, true), first frame", Ops = ops / 10,
                    Run = n => { for (int i = 0; i < n; i++) Sink += F.ProbeError.NewStackTrace("Save.Corrupt").Line; } },
                new BenchCase { Group = "capture", Name = "g3 new StackTrace(1, true).ToString()", Ops = ops / 10,
                    Run = n => { for (int i = 0; i < n; i++) Sink += F.ProbeError.NewStackTraceString("Save.Corrupt").Trace.Length; } },
                new BenchCase { Group = "capture", Name = "g4 throw + catch at creation", Ops = ops / 10,
                    Run = n => { for (int i = 0; i < n; i++) Sink += (F.ProbeError.NewThrow("Save.Corrupt").Trace ?? "").Length; } },
                new BenchCase { Group = "capture", Name = "g5 StackTraceUtility.ExtractStackTrace()", Ops = ops / 10,
                    Run = n => { for (int i = 0; i < n; i++) Sink += F.ProbeError.NewUnityTrace("Save.Corrupt").Trace.Length; } },
            };
        }

        /// <summary>Players: the cost of one "log this failure" call per mechanism and stack-trace setting.</summary>
        public static List<BenchCase> LogCases(int ops, Object context, string syntheticLine)
        {
            var settings = new (string name, Action before, Action after)[]
            {
                ("default", null, null),
                ("StackTraceLogType.None",
                    () => { Application.SetStackTraceLogType(LogType.Error, StackTraceLogType.None); Application.SetStackTraceLogType(LogType.Exception, StackTraceLogType.None); },
                    () => { Application.SetStackTraceLogType(LogType.Error, s_DefaultError); Application.SetStackTraceLogType(LogType.Exception, s_DefaultException); }),
                ("logEnabled=false",
                    () => Debug.unityLogger.logEnabled = false,
                    () => Debug.unityLogger.logEnabled = true),
            };
            var err = F.ProbeError.New("Save.Corrupt");
            string msg = "[bench] Save.Corrupt";
            var list = new List<BenchCase>();
            foreach (var s in settings)
            {
                list.Add(new BenchCase { Group = "log/" + s.name, Name = "a Debug.LogError(msg, ctx) via library", Ops = ops, Before = s.before, After = s.after,
                    Run = n => { for (int i = 0; i < n; i++) F.Log.Plain(msg, context); } });
                list.Add(new BenchCase { Group = "log/" + s.name, Name = "b [HideInCallstack] library method", Ops = ops, Before = s.before, After = s.after,
                    Run = n => { for (int i = 0; i < n; i++) F.Log.Hidden(msg, context); } });
                list.Add(new BenchCase { Group = "log/" + s.name, Name = "d LogOption.NoStacktrace + synthetic frame", Ops = ops, Before = s.before, After = s.after,
                    Run = n => { for (int i = 0; i < n; i++) F.Log.NoStacktrace(msg + "\n" + syntheticLine, context); } });
                list.Add(new BenchCase { Group = "log/" + s.name, Name = "f LogException(synthetic trace)", Ops = ops, Before = s.before, After = s.after,
                    Run = n => { for (int i = 0; i < n; i++) F.Log.Exception(new F.SyntheticTraceException(msg, syntheticLine), context); } });
                list.Add(new BenchCase { Group = "log/" + s.name, Name = "s LogIfFailed(error, ctx) [HideInCallstack]", Ops = ops, Before = s.before, After = s.after,
                    Run = n => { for (int i = 0; i < n; i++) F.Log.LogIfFailed(err, context); } });
            }
            return list;
        }

        private static StackTraceLogType s_DefaultError = StackTraceLogType.ScriptOnly, s_DefaultException = StackTraceLogType.ScriptOnly;

        public static void RememberDefaults()
        {
            s_DefaultError = Application.GetStackTraceLogType(LogType.Error);
            s_DefaultException = Application.GetStackTraceLogType(LogType.Exception);
        }
    }
}
