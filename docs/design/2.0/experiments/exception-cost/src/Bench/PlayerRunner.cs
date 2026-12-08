// Runs every row inside a Unity player (IL2CPP, Mono or CoreCLR) and writes a Markdown report with a CSV block.
// Command line: -benchOut <file> [-benchFilter <a,b>] [-benchIters <n>] [-benchPasses <n>] [-benchFrameMs <ms>]
//
// Approach taken from the positioning experiment's PlayerRunner (branch kwan3854/nope-positioning):
//  - work is sliced across frames, so that UniTask's IL2CPP runners return to their pool (they do so at
//    LastPostLateUpdate on IL2CPP) and the player loop runs between slices as in a game;
//  - warm-up in rounds separated by pauses, so that CoreCLR's tiered JIT installs optimised code;
//  - several passes over the whole list; median and minimum over all samples of a row;
//  - checksums prove that the work happened (see SyncRows.cs).
// Difference: the number of operations per frame is calibrated per row (throwing rows are thousands of times
// slower than value rows), so that every frame of every row does about -benchFrameMs of work.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ExceptionCost
{
    public sealed class PlayerRunner : MonoBehaviour
    {
        private string _outPath, _filter;
        private int _iterations = 12;      // timed samples per pass
        private int _passes = 2;           // passes over the whole list inside one process
        private double _frameMs = 1.0;     // target work per frame
        private const int WarmupRounds = 5;
        private const int WarmupFrames = 24;
        private const float WarmupPauseSeconds = 0.12f;
        private const int AllocFrames = 16;
        private const int AllocOpsPerFrameCap = 1024;
        private const int AllocOpsPerFrameMin = 64;
        private const int FramesPerSample = 8;
        private const int MaxSlice = 1 << 20;
        private string _current = "(startup)";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-benchOut") < 0) return; // launched without arguments: do nothing

            var go = new GameObject("ExceptionCost");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<PlayerRunner>();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-benchOut") runner._outPath = args[++i];
                else if (args[i] == "-benchFilter") runner._filter = args[++i];
                else if (args[i] == "-benchIters") runner._iterations = int.Parse(args[++i]);
                else if (args[i] == "-benchPasses") runner._passes = int.Parse(args[++i]);
                else if (args[i] == "-benchFrameMs") runner._frameMs = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            runner.StartCoroutine(runner.RunAll());
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            // An exception that escapes the coroutine would otherwise leave the player idling forever.
            if (type != LogType.Exception) return;
            Application.logMessageReceived -= OnLog;
            File.WriteAllText(_outPath,
                "## FAILED: Unity " + Application.unityVersion + " player, " + Backend + "\n\n- While running: " + _current
                + "\n\n```\n" + condition + "\n" + stackTrace + "```\n");
            Application.Quit(3);
        }

#if ENABLE_IL2CPP
        private const string Backend = "IL2CPP";
#elif ENABLE_CORECLR
        private const string Backend = "CoreCLR";
#else
        private const string Backend = "Mono";
#endif

        private IEnumerator RunAll()
        {
            var sb = new StringBuilder();
            sb.AppendLine("## Unity " + Application.unityVersion + " player, " + Backend);
            sb.AppendLine();
            sb.AppendLine("- Runtime: " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription
                          + "; scripting backend " + Backend + "; Debug.isDebugBuild = " + Debug.isDebugBuild);
            sb.AppendLine("- Build: " + BuildInfoText());
            sb.AppendLine("- Player C# assembly: " + DebuggableText());
            sb.AppendLine("- Platform: " + Application.platform + ", " + SystemInfo.processorType + ", "
                          + SystemInfo.processorCount + " logical processors, " + SystemInfo.systemMemorySize + " MB, " + SystemInfo.operatingSystem);
            sb.AppendLine("- Stack trace log types (Log, Warning, Error, Exception): "
                          + Application.GetStackTraceLogType(LogType.Log) + ", " + Application.GetStackTraceLogType(LogType.Warning) + ", "
                          + Application.GetStackTraceLogType(LogType.Error) + ", " + Application.GetStackTraceLogType(LogType.Exception));
            sb.AppendLine("- Allocation probe: " + SelectAllocationProbe());
            sb.AppendLine("- Harness: operations per frame calibrated per row to about " + _frameMs + " ms of work; first pass warms up in "
                          + WarmupRounds + " rounds of " + WarmupFrames + " frames with " + (int)(WarmupPauseSeconds * 1000)
                          + " ms pauses; allocation over " + AllocFrames + " frames of " + AllocOpsPerFrameMin + " to " + AllocOpsPerFrameCap
                          + " operations (minimum over passes); " + _iterations + " samples of " + FramesPerSample
                          + " frames per pass, " + _passes + " passes over the list; median and minimum over all samples of a row.");
            sb.AppendLine();
            sb.AppendLine("### S9: first throws in the process");
            sb.AppendLine();
            sb.AppendLine(Probes.FirstThrowReport());
            sb.AppendLine();
            sb.AppendLine("### Exception.StackTrace in this player");
            sb.AppendLine();
            sb.Append(Probes.StackTraceReport());
            sb.AppendLine();
            sb.AppendLine("### UniTask chains started with .Forget()");
            sb.AppendLine();
            sb.Append(Probes.ForgetReport());
            File.WriteAllText(_outPath, sb + "\n(partial: measuring)\n");

            Application.logMessageReceived += OnLog;
            yield return null;

            var benches = new List<Bench>();
            foreach (var bench in BenchList.Create())
                if (Harness.Matches(bench, _filter)) benches.Add(bench);

            var merged = new Measurement[benches.Count];
            var slices = new int[benches.Count];
            var sw = new Stopwatch();
            for (int pass = 0; pass < _passes; pass++)
            {
                for (int b = 0; b < benches.Count; b++)
                {
                    Bench bench = benches[b];
                    _current = bench.Key;
                    bench.Setup?.Invoke();

                    double firstOpNs = 0;
                    long checksum;
                    if (pass == 0)
                    {
                        sw.Restart();
                        bench.Run(1);
                        sw.Stop();
                        firstOpNs = Ns(sw);
                        checksum = bench.Run(Harness.ChecksumOps);
                        yield return null;

                        // Calibrate: grow the slice until a frame takes a quarter of the target, then scale.
                        int slice = 1;
                        while (true)
                        {
                            sw.Restart();
                            bench.Run(slice);
                            sw.Stop();
                            yield return null;
                            double ns = Ns(sw);
                            if (ns >= _frameMs * 1e6 / 4 || slice >= MaxSlice)
                            {
                                slice = Scale(slice, ns);
                                break;
                            }
                            slice = Math.Min(MaxSlice, slice * 4);
                        }

                        // Warm-up in rounds separated by idle time (CoreCLR installs tier-1 code from a background
                        // thread after a quiet period), then calibrate again on the warmed-up code.
                        for (int round = 0; round < WarmupRounds; round++)
                        {
                            for (int i = 0; i < WarmupFrames; i++)
                            {
                                bench.Run(slice);
                                yield return null;
                            }
                            yield return new WaitForSecondsRealtime(WarmupPauseSeconds);
                        }
                        // The fastest of five frames: a frame slowed down by another process would shrink the slice.
                        var probe = new double[5];
                        for (int i = 0; i < probe.Length; i++)
                        {
                            sw.Restart();
                            bench.Run(slice);
                            sw.Stop();
                            probe[i] = Ns(sw);
                            yield return null;
                        }
                        Array.Sort(probe);
                        slices[b] = Scale(slice, probe[0]);
                    }
                    else
                    {
                        checksum = bench.Run(Harness.ChecksumOps);
                        for (int i = 0; i < WarmupFrames; i++)
                        {
                            bench.Run(slices[b]);
                            yield return null;
                        }
                    }
                    int n = slices[b];

                    // At least AllocOpsPerFrameMin operations per frame, also for slow rows: the heap-growth probe
                    // of the Boehm runtimes has block granularity and needs enough allocations to resolve.
                    int allocOps = Math.Max(AllocOpsPerFrameMin, Math.Min(n, AllocOpsPerFrameCap));
                    Harness.AllocPassBegin?.Invoke();
                    long before = Harness.AllocatedBytes();
                    for (int i = 0; i < AllocFrames; i++)
                    {
                        bench.Run(allocOps);
                        yield return null;
                    }
                    long after = Harness.AllocatedBytes();
                    Harness.AllocPassEnd?.Invoke();
                    double bytes = (after - before) / (double)(AllocFrames * allocOps);

                    var times = new double[_iterations];
                    for (int it = 0; it < _iterations; it++)
                    {
                        double total = 0;
                        for (int f = 0; f < FramesPerSample; f++)
                        {
                            sw.Restart();
                            bench.Run(n);
                            sw.Stop();
                            total += Ns(sw);
                            yield return null;
                        }
                        times[it] = total / (FramesPerSample * (double)n);
                    }
                    Array.Sort(times);
                    bench.Teardown?.Invoke();

                    var m = new Measurement
                    {
                        Bench = bench,
                        Slice = n,
                        FirstOpNs = pass == 0 ? firstOpNs : merged[b].FirstOpNs,
                        BytesPerOp = bytes < 0.5 ? 0 : bytes,
                        Checksum = checksum,
                        Samples = times,
                    };
                    merged[b] = pass == 0 ? m : Harness.Merge(merged[b], m);
                }
            }

            var report = new Report();
            foreach (Measurement m in merged) report.Add(m);
            sb.AppendLine();
            sb.Append(report);
            string text = sb.ToString();
            File.WriteAllText(_outPath, text);
            Application.logMessageReceived -= OnLog;
            Application.Quit(0);
        }

        private int Scale(int slice, double ns)
        {
            double target = _frameMs * 1e6;
            double scaled = slice * target / Math.Max(ns, 1.0);
            return (int)Math.Max(1, Math.Min(MaxSlice, Math.Round(scaled)));
        }

        private static double Ns(Stopwatch sw) => sw.ElapsedTicks * (1e9 / Stopwatch.Frequency);

        private static string BuildInfoText()
        {
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "buildinfo.txt");
                return File.Exists(path) ? File.ReadAllText(path).Trim() : "(no buildinfo.txt)";
            }
            catch (Exception e)
            {
                return "(buildinfo.txt unreadable: " + e.GetType().Name + ")";
            }
        }

        private static string DebuggableText()
        {
            var attr = typeof(SyncRows).Assembly.GetCustomAttribute<DebuggableAttribute>();
            if (attr == null) return "no DebuggableAttribute (compiled with optimisations)";
            return "DebuggableAttribute IsJITOptimizerDisabled = " + attr.IsJITOptimizerDisabled
                   + ", IsJITTrackingEnabled = " + attr.IsJITTrackingEnabled;
        }

        private static string SelectAllocationProbe()
        {
#if ENABLE_CORECLR
            return "GC.GetAllocatedBytesForCurrentThread";
#else
            // GC.GetAllocatedBytesForCurrentThread is unusable on Unity's Boehm-based runtimes (IL2CPP traps, the
            // Mono player returns a constant). Measure managed heap growth with the collector disabled instead.
            Harness.AllocatedBytes = () => GC.GetTotalMemory(false);
            Harness.AllocPassBegin = () =>
            {
                GC.Collect();
                UnityEngine.Scripting.GarbageCollector.GCMode = UnityEngine.Scripting.GarbageCollector.Mode.Disabled;
            };
            Harness.AllocPassEnd = () =>
            {
                UnityEngine.Scripting.GarbageCollector.GCMode = UnityEngine.Scripting.GarbageCollector.Mode.Enabled;
            };
            return "managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)";
#endif
        }
    }
}
