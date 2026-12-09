// A7: the same chain shapes as UniTaskRows on System.Threading.Tasks.Task (A1, A3, A6 thrown) and on
// UnityEngine.Awaitable (A1, A3). Every chain here completes synchronously, so no continuation is ever scheduled.
// The driver still removes the UnitySynchronizationContext while it runs, as AsyncCfeTask.Drive does in the
// positioning experiment: a Task continuation posted to it would only run when the player loop pumps it.
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ExceptionCost
{
    public static class TaskRows
    {
#pragma warning disable CS1998 // the innermost level completes without awaiting, on purpose (A1)
        public static async Task<int> Level(int level, int x, Leaf leaf, CancellationToken ct)
        {
            if (level > 1) return await Level(level - 1, x, leaf, ct) + 1;
            switch (leaf)
            {
                case Leaf.ThrowIfCanceled:
                    ct.ThrowIfCancellationRequested();
                    return x + 1;
                case Leaf.Throw:
                    throw new InvalidOperationException("x");
                default:
                    return x + 1;
            }
        }
#pragma warning restore CS1998

        public static long Run(int n, int levels, Leaf leaf)
        {
            CancellationToken ct = leaf == Leaf.ThrowIfCanceled ? UniTaskRows.Canceled : CancellationToken.None;
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                long s = 0;
                for (int i = 0; i < n; i++)
                {
                    int x = i & 1023;
                    try
                    {
                        s += Level(levels, x, leaf, ct).GetAwaiter().GetResult();
                    }
                    catch (OperationCanceledException)
                    {
                        s += x + UniTaskRows.CancelMark;
                    }
                    catch (InvalidOperationException)
                    {
                        s += x + SyncRows.FailMark;
                    }
                }
                return s;
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }
    }

    public static class AwaitableRows
    {
#pragma warning disable CS1998
        public static async UnityEngine.Awaitable<int> Level(int level, int x, Leaf leaf, CancellationToken ct)
        {
            if (level > 1) return await Level(level - 1, x, leaf, ct) + 1;
            if (leaf == Leaf.ThrowIfCanceled) ct.ThrowIfCancellationRequested();
            return x + 1;
        }
#pragma warning restore CS1998

        public static long Run(int n, int levels, Leaf leaf)
        {
            CancellationToken ct = leaf == Leaf.ThrowIfCanceled ? UniTaskRows.Canceled : CancellationToken.None;
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                int x = i & 1023;
                try
                {
                    s += Level(levels, x, leaf, ct).GetAwaiter().GetResult();
                }
                catch (OperationCanceledException)
                {
                    s += x + UniTaskRows.CancelMark;
                }
            }
            return s;
        }
    }
}
