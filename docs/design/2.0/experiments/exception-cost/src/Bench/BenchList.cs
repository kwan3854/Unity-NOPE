// Every measured row. Ids follow the assignment (S1..S8, A1..A7); extra rows: S5b, S5n (see README).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ExceptionCost
{
    public static class BenchList
    {
        private static readonly int[] Depths = { 1, 4, 16 };
        private static readonly int[] Chains = { 2, 3, 5 };

        public static List<Bench> Create()
        {
            var l = new List<Bench>();

            // ---- synchronous, depth d ----
            foreach (int d in Depths)
                l.Add(new Bench("S1", "sync", d, "success, plain int return", "ok d=" + d, n => SyncRows.RunS1(d, n)));
            foreach (int d in Depths)
                l.Add(new Bench("S2", "sync", d, "success, struct result checked per level", "ok d=" + d, n => SyncRows.RunS2(d, n, false)));
            foreach (int d in Depths)
                l.Add(new Bench("S3", "sync", d, "success, try/catch per level, nothing thrown", "ok d=" + d, n => SyncRows.RunS3(d, n)));
            foreach (int d in Depths)
                l.Add(new Bench("S4", "sync", d, "failure as struct result, checked per level", "fail d=" + d, n => SyncRows.RunS2(d, n, true)));
            foreach (int d in Depths)
                l.Add(new Bench("S5", "sync", d, "throw new, caught once at the top", "fail d=" + d, n => SyncRows.RunS5(d, n)));
            foreach (int d in Depths)
                l.Add(new Bench("S6", "sync", d, "throw new, catch + throw; per level", "fail+handlers d=" + d, n => SyncRows.RunS6(d, n)));
            foreach (int d in Depths)
                l.Add(new Bench("S7", "sync", d, "throw a pre-allocated instance, caught at the top", "fail d=" + d, n => SyncRows.RunS7(d, n)));
            foreach (int d in Depths)
                l.Add(new Bench("S8", "sync", d, "throw new, try/finally per level", "fail+handlers d=" + d, n => SyncRows.RunS8(d, n)));

            l.Add(new Bench("S5b", "sync", 1, "S5 with 64 extra frames below the catching frame", "fail d=1",
                n => SyncRows.Descend(64, 1, n)));

            var none = new Bench("S5n", "sync", 16, "S5 with Application.SetStackTraceLogType(all, None)", "fail d=16",
                n => SyncRows.RunS5(16, n));
            var saved = new StackTraceLogType[5];
            none.Setup = () =>
            {
                for (int t = 0; t < 5; t++)
                {
                    saved[t] = Application.GetStackTraceLogType((LogType)t);
                    Application.SetStackTraceLogType((LogType)t, StackTraceLogType.None);
                }
            };
            none.Teardown = () =>
            {
                for (int t = 0; t < 5; t++) Application.SetStackTraceLogType((LogType)t, saved[t]);
            };
            l.Add(none);

            foreach (int d in new[] { 4, 16 })
            {
                Exception thrown = null;
                var capture = new Bench("X1", "sync", d, "ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",
                    "capture", n => SyncRows.RunCapture(thrown, n));
                capture.Setup = () => { if (thrown == null) thrown = SyncRows.ThrownAt(d); };
                l.Add(capture);
            }

            // ---- UniTask chains, depth n ----
            foreach (int c in Chains)
                l.Add(new Bench("A1", "UniTask", c, "success, completed synchronously", "async ok n=" + c,
                    n => UniTaskRows.Run(n, c, Leaf.Ok, Completion.None)));
            foreach (int c in Chains)
                l.Add(new Bench("A2", "UniTask", c, "success, innermost suspends once (Gate)", "async ok n=" + c,
                    n => UniTaskRows.Run(n, c, Leaf.Pending, Completion.Release)));
            foreach (int c in Chains)
                l.Add(new Bench("A3", "UniTask", c, "OCE: ThrowIfCancellationRequested, synchronous", "async cancel n=" + c,
                    n => UniTaskRows.Run(n, c, Leaf.ThrowIfCanceled, Completion.None)));
            foreach (int c in Chains)
                l.Add(new Bench("A4", "UniTask", c, "OCE after one suspension (Gate TrySetCanceled)", "async cancel n=" + c,
                    n => UniTaskRows.Run(n, c, Leaf.Pending, Completion.Cancel)));
            foreach (int c in Chains)
                l.Add(new Bench("A5s", "UniTask", c, "cancel as value: SuppressCancellationThrow, synchronous", "async cancel n=" + c,
                    n => UniTaskRows.RunR(n, c, RLeaf.SuppressCompleted, Completion.None)));
            foreach (int c in Chains)
                l.Add(new Bench("A5p", "UniTask", c, "cancel as value: SuppressCancellationThrow after suspension", "async cancel n=" + c,
                    n => UniTaskRows.RunR(n, c, RLeaf.SuppressPending, Completion.Cancel)));
            foreach (int c in Chains)
                l.Add(new Bench("A6v", "UniTask", c, "failure as struct result, synchronous", "async fail n=" + c,
                    n => UniTaskRows.RunR(n, c, RLeaf.FailValue, Completion.None)));
            foreach (int c in Chains)
                l.Add(new Bench("A6t", "UniTask", c, "failure thrown (InvalidOperationException), synchronous", "async fail n=" + c,
                    n => UniTaskRows.Run(n, c, Leaf.Throw, Completion.None)));

            // ---- Task and Awaitable references (A7) ----
            foreach (int c in Chains)
                l.Add(new Bench("A1", "Task", c, "success, completed synchronously", "async ok n=" + c,
                    n => TaskRows.Run(n, c, Leaf.Ok)));
            foreach (int c in Chains)
                l.Add(new Bench("A3", "Task", c, "OCE: ThrowIfCancellationRequested, synchronous", "async cancel n=" + c,
                    n => TaskRows.Run(n, c, Leaf.ThrowIfCanceled)));
            foreach (int c in Chains)
                l.Add(new Bench("A6t", "Task", c, "failure thrown (InvalidOperationException), synchronous", "async fail n=" + c,
                    n => TaskRows.Run(n, c, Leaf.Throw)));
            foreach (int c in Chains)
                l.Add(new Bench("A1", "Awaitable", c, "success, completed synchronously", "async ok n=" + c,
                    n => AwaitableRows.Run(n, c, Leaf.Ok)));
            foreach (int c in Chains)
                l.Add(new Bench("A3", "Awaitable", c, "OCE: ThrowIfCancellationRequested, synchronous", "async cancel n=" + c,
                    n => AwaitableRows.Run(n, c, Leaf.ThrowIfCanceled)));
            return l;
        }
    }
}
