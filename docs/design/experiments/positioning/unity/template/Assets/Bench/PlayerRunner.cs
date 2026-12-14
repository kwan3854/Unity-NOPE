// Runs the shared benchmark list inside a Unity player (IL2CPP, Mono or CoreCLR) and writes the report.
// Command line: -benchOut <file> [-benchFilter <text>] [-benchIters <n>] [-benchPasses <n>] [-benchSlice <ops per frame>]
//
// Work is sliced across frames instead of running in one tight loop, because a tight loop
// misrepresents both async stacks inside a player:
//  - UniTask on IL2CPP returns its pooled async runners from the player loop (LastPostLateUpdate,
//    an IL2CPP workaround in UniTask). Without frames, nothing returns to the pool and every
//    operation allocates, which no real game sees.
//  - Task continuations are posted to UnitySynchronizationContext and run when the player loop
//    pumps it (see AsyncCfeTask.Drive, which removes the context: the best case for Task).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace PositioningBench
{
    public sealed partial class PlayerRunner : MonoBehaviour
    {
        private string _outPath, _filter;
        private int _iterations = 15;      // timed iterations per pass
        private int _passes = 3;           // passes over the whole list
        private int _slice = 1024;         // operations per frame
        private const int WarmupRounds = 6;
        private const int WarmupFrames = 40;
        private const float WarmupPauseSeconds = 0.12f;
        private const int AllocFrames = 16;
        private const int FramesPerIteration = 16;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-benchOut") < 0) return; // launched without arguments: do nothing

            var go = new GameObject("PositioningBench");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<PlayerRunner>();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-benchOut") runner._outPath = args[++i];
                else if (args[i] == "-benchFilter") runner._filter = args[++i];
                else if (args[i] == "-benchIters") runner._iterations = int.Parse(args[++i]);
                else if (args[i] == "-benchPasses") runner._passes = int.Parse(args[++i]);
                else if (args[i] == "-benchSlice") runner._slice = int.Parse(args[++i]);
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            // An exception inside the coroutine would otherwise leave the player idling forever.
            Application.logMessageReceived += runner.OnLog;
            runner.StartCoroutine(runner.RunAll());
        }

        private string _current = "(startup)";

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception) return;
            Application.logMessageReceived -= OnLog;
            File.WriteAllText(_outPath,
                "## FAILED: Unity " + Application.unityVersion + " player, " + Backend + "\n\n" +
                "- Variant: " + Variant() + "\n- While running: " + _current + "\n\n```\n" + condition + "\n" + stackTrace + "```\n");
            Application.Quit(3);
        }

#if ENABLE_IL2CPP
        private const string Backend = "IL2CPP";
#elif ENABLE_CORECLR
        private const string Backend = "CoreCLR player";
#else
        private const string Backend = "Mono player";
#endif

        private IEnumerator RunAll()
        {
            const string backend = Backend;
            var sb = new StringBuilder();
            sb.AppendLine("## Unity " + Application.unityVersion + " player, " + backend);
            sb.AppendLine();
            sb.AppendLine("- Variant: " + Variant());
            sb.AppendLine("- Platform: " + Application.platform + ", " + SystemInfo.processorType);
            sb.AppendLine("- Runtime: " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
            sb.AppendLine("- Allocation probe: " + SelectAllocationProbe());
            sb.AppendLine("- Harness: " + _slice + " operations per frame; " + _passes + " passes over the list; first pass warms up in "
                          + WarmupRounds + " rounds of " + WarmupFrames + " frames with " + (int)(WarmupPauseSeconds * 1000)
                          + " ms pauses; allocation over " + AllocFrames + " frames per pass (minimum); " + _iterations
                          + " timed iterations of " + FramesPerIteration + " frames per pass; median and minimum over all "
                          + (_passes * _iterations) + " samples of a row.");
            sb.AppendLine("- Base async check: " + BaseAsync.Touch());

            // Destroy takes effect at the end of the frame: destroy one object now, look at it again in the next frame.
            var destroyedAtEndOfFrame = new GameObject("destroyed at the end of the frame");
            Destroy(destroyedAtEndOfFrame);
#if BENCH_NOPE
            bool aliveInTheSameFrame = NOPE.Runtime.Core.Maybe.Maybe<GameObject>.FromAlive(destroyedAtEndOfFrame).HasValue;
#endif
            yield return null;

            sb.AppendLine("- Destroyed UnityEngine.Object: " + DestroyedObjectCheck());
#if BENCH_NOPE
            sb.AppendLine("- NOPE `Maybe<GameObject>.FromAlive` on Unity objects (#85): " + FromAliveCheck(destroyedAtEndOfFrame, aliveInTheSameFrame));
            string roundTrip = "not checked (this variant has no SerializableMaybe probes)";
            SerializableMaybeCheck(ref roundTrip);
            sb.AppendLine("- NOPE `SerializableMaybe<T>` through a prefab and a ScriptableObject built into the player (#85): " + roundTrip);
#endif
#if BENCH_NOPE && BENCH_PROTO
            sb.AppendLine("- A callback that throws on an already-completed source: " + AsyncNope.ExceptionContractCheck());
#endif

            var benches = new List<Bench>();
            List<Bench> all = BenchList.Create();
#if BENCH_NOPE
            UnityObjectBenches.Add(all);
#endif
            foreach (var bench in all)
                if (Harness.Matches(bench, _filter)) benches.Add(bench);

            // Several passes over the whole list, so that the samples of one row are spread over the run
            // (see Harness.RunAll): a burst of interference from other processes costs a few samples of
            // several rows instead of every sample of one row.
            var merged = new Measurement[benches.Count];
            var sw = new Stopwatch();
            for (int pass = 0; pass < _passes; pass++)
            {
                for (int b = 0; b < benches.Count; b++)
                {
                    Bench bench = benches[b];
                    _current = bench.Group + " / " + bench.Name + " / " + bench.Lib;

                    Harness.BeforeEach?.Invoke();
                    long checksum = bench.Run(Harness.ChecksumOps);
                    yield return null;

                    // Warm-up in rounds separated by idle time. CoreCLR starts every method in unoptimised
                    // tier-0 code and installs the optimised version from a background thread only after a
                    // quiet period (about 100 ms); without the pauses a short benchmark is measured almost
                    // entirely in tier 0. Later passes find the code already compiled.
                    int rounds = pass == 0 ? WarmupRounds : 1;
                    for (int round = 0; round < rounds; round++)
                    {
                        for (int i = 0; i < WarmupFrames; i++)
                        {
                            bench.Run(_slice);
                            yield return null;
                        }
                        yield return new WaitForSecondsRealtime(WarmupPauseSeconds);
                    }

                    Harness.AllocPassBegin?.Invoke();
                    long before = Harness.AllocatedBytes();
                    for (int i = 0; i < AllocFrames; i++)
                    {
                        bench.Run(_slice);
                        yield return null;
                    }
                    long after = Harness.AllocatedBytes();
                    Harness.AllocPassEnd?.Invoke();
                    double bytes = (after - before) / (double)(AllocFrames * _slice);

                    var times = new double[_iterations];
                    for (int it = 0; it < _iterations; it++)
                    {
                        long ticks = 0;
                        for (int f = 0; f < FramesPerIteration; f++)
                        {
                            sw.Restart();
                            bench.Run(_slice);
                            sw.Stop();
                            ticks += sw.ElapsedTicks;
                            yield return null;
                        }
                        times[it] = ticks * (1e9 / Stopwatch.Frequency) / (FramesPerIteration * _slice);
                    }
                    Array.Sort(times);

                    var m = new Measurement
                    {
                        Group = bench.Group,
                        Name = bench.Name,
                        Lib = bench.Lib,
                        OpsPerIteration = FramesPerIteration * _slice,
                        MedianNsPerOp = times[_iterations / 2],
                        MinNsPerOp = times[0],
                        BytesPerOp = bytes < 0.5 ? 0 : bytes,
                        Checksum = checksum,
                        Samples = times,
                    };
                    merged[b] = pass == 0 ? m : Harness.Merge(merged[b], m);
                }
            }

            var report = new Report(backend);
            foreach (Measurement m in merged) report.Add(m);

            sb.Append(report);
            string text = sb.ToString();
            Debug.Log(text);
            File.WriteAllText(_outPath, text);
            Application.Quit(0);
        }

        // What does each library's Maybe do with a destroyed UnityEngine.Object ("fake null")?
        private static string DestroyedObjectCheck()
        {
            var go = new GameObject("destroyed");
            DestroyImmediate(go);
            var parts = new List<string>
            {
                "`go == null` is " + (go == null),
                "`(object)go == null` is " + ((object)go == null),
            };
#if BENCH_NOPE
            parts.Add("NOPE `Maybe<GameObject>.From(go).HasValue` is " + NOPE.Runtime.Core.Maybe.Maybe<GameObject>.From(go).HasValue);
            parts.Add("NOPE `Maybe<GameObject>.FromAlive(go).HasValue` is " + NOPE.Runtime.Core.Maybe.Maybe<GameObject>.FromAlive(go).HasValue);
#endif
#if BENCH_CFE
            parts.Add("CFE `Maybe<GameObject>.From(go).HasValue` is " + CSharpFunctionalExtensions.Maybe<GameObject>.From(go).HasValue);
#endif
            return string.Join("; ", parts);
        }

#if BENCH_NOPE
        // The other cases of #85 for the conversion that sees destroyed objects: Destroy followed by the end of the
        // frame, an unassigned serialised field and a live object, both read from the scene (UnityObjectProbe, which
        // BuildScript saves into it). Only the live object has a value.
        private static string FromAliveCheck(GameObject destroyedAtEndOfFrame, bool aliveInTheSameFrame)
        {
            var immediate = new GameObject("destroyed immediately");
            DestroyImmediate(immediate);
            bool afterDestroyImmediate = NOPE.Runtime.Core.Maybe.Maybe<GameObject>.FromAlive(immediate).HasValue;
            bool afterEndOfFrame = NOPE.Runtime.Core.Maybe.Maybe<GameObject>.FromAlive(destroyedAtEndOfFrame).HasValue;
            var parts = new List<string>
            {
                "after `DestroyImmediate(go)`: " + afterDestroyImmediate,
                "after `Destroy(go)`: " + aliveInTheSameFrame + " in the same frame (Destroy is deferred), " + afterEndOfFrame + " after the end of the frame",
            };
            UnityObjectProbe probe = UnityObjectProbe.Instance;
            bool ok = !afterDestroyImmediate && aliveInTheSameFrame && !afterEndOfFrame && probe != null;
            if (probe == null)
            {
                parts.Add("the scene holds no UnityObjectProbe");
            }
            else
            {
                bool unassigned = NOPE.Runtime.Core.Maybe.Maybe<GameObject>.FromAlive(probe.Unassigned).HasValue;
                bool assigned = NOPE.Runtime.Core.Maybe.Maybe<GameObject>.FromAlive(probe.Assigned).HasValue;
                parts.Add("an unassigned serialised field: " + unassigned + " (`(object)field == null` is " + ((object)probe.Unassigned == null) + ")");
                parts.Add("a live object from a serialised field: " + assigned);
                ok &= !unassigned && assigned;
            }
            return (ok ? "as expected" : "UNEXPECTED") + " (`HasValue`: " + string.Join("; ", parts) + ")";
        }
#endif

        // Implemented in SerializableMaybeRoundTrip's folder (unity/template/NopeUnity), which setup.sh copies into the
        // variants that hold NOPE.
        static partial void SerializableMaybeCheck(ref string line);

        private static string Variant()
        {
            var parts = new List<string>();
#if BENCH_NOPE
            parts.Add("NOPE");
#endif
#if BENCH_CFE
            parts.Add("CFE");
#endif
#if BENCH_NOPE && BENCH_AWAITABLE
            parts.Add("NOPE Awaitable backend");
#endif
            return parts.Count == 0 ? "base (no Result library)" : string.Join(" + ", parts);
        }

        private static string SelectAllocationProbe()
        {
#if ENABLE_CORECLR
            return "GC.GetAllocatedBytesForCurrentThread";
#else
            // GC.GetAllocatedBytesForCurrentThread is unusable on Unity's Boehm-based runtimes: IL2CPP does not
            // implement it (the call traps) and the Mono player returns a constant, so everything reads as 0 B.
            // Measure managed heap growth over a fixed number of operations with the collector disabled.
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
            return "heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)";
#endif
        }
    }
}
