// One-off probes printed in the header of every report:
//  - S9: the first throws in the process (run at SubsystemRegistration, before any other code of this project)
//  - what Exception.StackTrace contains in a release player, for several row shapes
//  - what a caller observes when a cancelled / failing UniTask chain is started with .Forget()
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace ExceptionCost
{
    public static class Probes
    {
        private static double[] _firstThrowNs;
        private static string _firstThrowNote = "not run";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void FirstThrows()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-benchOut") < 0) return;
            _firstThrowNote = "S5 shape at d = 4, caught by the calling frame; ";
#if !ENABLE_IL2CPP
            // Compile the methods involved first, so that sample 1 is the first throw and not the first JIT
            // compilation of S5 (Mono, CoreCLR; IL2CPP code is compiled ahead of time).
            try
            {
                RuntimeHelpers.PrepareMethod(typeof(SyncRows).GetMethod("S5").MethodHandle);
                RuntimeHelpers.PrepareMethod(typeof(Probes).GetMethod("CatchOnce").MethodHandle);
                _firstThrowNote += "S5 and its caller were compiled with RuntimeHelpers.PrepareMethod before sample 1";
            }
            catch (Exception e)
            {
                _firstThrowNote += "PrepareMethod failed (" + e.GetType().Name + "), so sample 1 includes JIT compilation";
            }
#else
            _firstThrowNote += "ahead-of-time compiled";
#endif
            var times = new double[40];
            var sw = new Stopwatch();
            long sink = 0;
            for (int i = 0; i < times.Length; i++)
            {
                sw.Restart();
                sink += CatchOnce(i);
                sw.Stop();
                times[i] = sw.ElapsedTicks * (1e9 / Stopwatch.Frequency);
            }
            _firstThrowNs = times;
            if (sink == 42) Console.WriteLine(sink);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static long CatchOnce(int x)
        {
            try { return SyncRows.S5(4, x); }
            catch (InvalidOperationException) { return x + SyncRows.FailMark; }
        }

        public static string FirstThrowReport()
        {
            if (_firstThrowNs == null) return "not measured";
            var rest = new double[_firstThrowNs.Length - 10];
            Array.Copy(_firstThrowNs, 10, rest, 0, rest.Length);
            Array.Sort(rest);
            return string.Format(CultureInfo.InvariantCulture,
                "sample 1: {0:F0} ns, sample 2: {1:F0} ns, sample 3: {2:F0} ns, median of samples 11-40: {3:F0} ns ({4})",
                _firstThrowNs[0], _firstThrowNs[1], _firstThrowNs[2], rest[rest.Length / 2], _firstThrowNote);
        }

        // ---- Exception.StackTrace ----

        public static string StackTraceReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("| Shape | Exception | StackTrace length (chars) | Lines | First line | Last line |");
            sb.AppendLine("|---|---|---:|---:|---|---|");
            Trace(sb, "S5 d=1", () => SyncRows.S5(1, 0));
            Trace(sb, "S5 d=4", () => SyncRows.S5(4, 0));
            Trace(sb, "S5 d=16", () => SyncRows.S5(16, 0));
            Describe(sb, "S5 d=1, caught right away, 64 extra frames below the catching frame", DeepCatch(64));
            Trace(sb, "S6 d=4 (catch + throw; per level)", () => SyncRows.S6(4, 0));
            Trace(sb, "S7 d=16 (shared instance)", () => SyncRows.S7(16, 0));
            Trace(sb, "S7 d=1 (same instance again)", () => SyncRows.S7(1, 0));
            Trace(sb, "A3 UniTask n=3", () => UniTaskRows.Level(3, 0, Leaf.ThrowIfCanceled, UniTaskRows.Canceled).GetAwaiter().GetResult());
            Trace(sb, "A6t UniTask n=3", () => UniTaskRows.Level(3, 0, Leaf.Throw, CancellationToken.None).GetAwaiter().GetResult());
            Trace(sb, "A3 Task n=3", () => TaskRows.Level(3, 0, Leaf.ThrowIfCanceled, UniTaskRows.Canceled).GetAwaiter().GetResult());
            return sb.ToString();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Exception DeepCatch(int extra)
        {
            if (extra == 0)
            {
                try { SyncRows.S5(1, 0); }
                catch (Exception e) { return e; }
                return null;
            }
            Exception r = DeepCatch(extra - 1);
            SyncRows.Handlers += SyncRows.Step - 1; // keeps the frame from becoming a tail call
            return r;
        }

        private static void Trace(StringBuilder sb, string shape, Func<int> body)
        {
            Exception caught = null;
            try { body(); }
            catch (Exception e) { caught = e; }
            Describe(sb, shape, caught);
        }

        private static void Describe(StringBuilder sb, string shape, Exception caught)
        {
            if (caught == null)
            {
                sb.AppendLine("| " + shape + " | (nothing thrown) | | | | |");
                return;
            }
            string st = caught.StackTrace ?? "";
            string[] lines = st.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            sb.AppendLine("| " + shape + " | " + caught.GetType().Name + " | " + st.Length + " | " + lines.Length + " | "
                          + Cell(lines.Length > 0 ? lines[0] : "") + " | " + Cell(lines.Length > 0 ? lines[lines.Length - 1] : "") + " |");
        }

        private static string Cell(string s)
        {
            s = s.Trim().Replace("|", "\\|").Replace("`", "'");
            return s.Length > 110 ? "`" + s.Substring(0, 110) + "...`" : "`" + s + "`";
        }

        // ---- .Forget() ----

        public static string ForgetReport()
        {
            var sb = new StringBuilder();
            var logs = new List<string>();
            Application.LogCallback cb = (condition, stackTrace, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error) logs.Add(type + ": " + condition);
            };
            int handlerCalls = 0;
            Action<Exception> handler = e => handlerCalls++;

            Application.logMessageReceived += cb;
            try
            {
                sb.AppendLine("| Chain started with .Forget() | PropagateOperationCanceledException | UnobservedTaskException handler | Exception/Error logs | Handler calls |");
                sb.AppendLine("|---|---|---|---:|---:|");
                foreach (bool propagate in new[] { false, true })
                {
                    foreach (bool withHandler in new[] { false, true })
                    {
                        UniTaskScheduler.PropagateOperationCanceledException = propagate;
                        if (withHandler) UniTaskScheduler.UnobservedTaskException += handler;
                        Row(sb, logs, ref handlerCalls, propagate, withHandler, "A3 n=3 (OCE, synchronous)",
                            () => UniTaskRows.Level(3, 0, Leaf.ThrowIfCanceled, UniTaskRows.Canceled).Forget());
                        Row(sb, logs, ref handlerCalls, propagate, withHandler, "A4 n=3 (OCE after suspension)",
                            () => { UniTaskRows.Level(3, 0, Leaf.Pending, CancellationToken.None).Forget(); UniTaskRows.Gate.Cancel(UniTaskRows.Canceled); });
                        Row(sb, logs, ref handlerCalls, propagate, withHandler, "A6t n=3 (InvalidOperationException)",
                            () => UniTaskRows.Level(3, 0, Leaf.Throw, CancellationToken.None).Forget());
                        if (withHandler) UniTaskScheduler.UnobservedTaskException -= handler;
                    }
                }
            }
            finally
            {
                UniTaskScheduler.PropagateOperationCanceledException = false;
                Application.logMessageReceived -= cb;
            }
            return sb.ToString();
        }

        private static void Row(StringBuilder sb, List<string> logs, ref int handlerCalls, bool propagate, bool withHandler, string what, Action start)
        {
            logs.Clear();
            handlerCalls = 0;
            string thrown = "";
            try { start(); }
            catch (Exception e) { thrown = " (the call itself threw " + e.GetType().Name + ")"; }
            sb.AppendLine("| " + what + thrown + " | " + propagate + " | " + (withHandler ? "registered" : "none") + " | "
                          + logs.Count + (logs.Count > 0 ? " (" + Cell(logs[0]) + ")" : "") + " | " + handlerCalls + " |");
        }
    }
}
