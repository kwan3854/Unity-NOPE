// The same async pipeline on ValueTask with CSharpFunctionalExtensions 3.7.0.
// CFE compiles its ValueTask extensions only for net5.0+ (#if NET5_0_OR_GREATER in its sources), so this file
// only builds against CFE's net8.0 asset. BENCH_VALUETASK is defined where that asset is used: the net9.0
// console build and the Unity 7 CoreCLR player. Unity 6 gets the netstandard2.0 asset, which has no ValueTask API.
#if BENCH_VALUETASK
using System;
using System.Threading.Tasks;
using System.Threading.Tasks.Sources;
using CSharpFunctionalExtensions;
using CSharpFunctionalExtensions.ValueTasks;

namespace PositioningBench
{
    /// <summary>A reusable, allocation-free ValueTask source (the best case for ValueTask leaf operations).</summary>
    public sealed class ValueTaskGate
    {
        private sealed class Source : IValueTaskSource
        {
            public ManualResetValueTaskSourceCore<bool> Core;
            public void GetResult(short token) => Core.GetResult(token);
            public ValueTaskSourceStatus GetStatus(short token) => Core.GetStatus(token);
            public void OnCompleted(Action<object> continuation, object state, short token, ValueTaskSourceOnCompletedFlags flags)
                => Core.OnCompleted(continuation, state, token, flags);
        }

        private readonly Source[] _ring = { new Source(), new Source(), new Source(), new Source() };
        private int _next;
        private Source _current;

        public ValueTask Wait()
        {
            var s = _ring[_next++ & 3];
            s.Core.Reset();
            _current = s;
            return new ValueTask(s, s.Core.Version);
        }

        public bool Release()
        {
            var c = _current;
            if (c == null) return false;
            _current = null;
            c.Core.SetResult(true);
            return true;
        }
    }

    public static class AsyncCfeValueTask
    {
        public static bool Pending;
        public static readonly ValueTaskGate Gate = new ValueTaskGate();

        private static async ValueTask<Result<Item, GameError>> LoadAsync(World w, int id)
        {
            if (Pending) await Gate.Wait();
            return w.Items.TryGetValue(id, out var item)
                ? Result.Success<Item, GameError>(item)
                : Result.Failure<Item, GameError>(GameError.ItemNotFound);
        }

        private static async ValueTask<Result<Receipt, GameError>> ReserveAsync(World w, Item item)
        {
            if (Pending) await Gate.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result.Failure<Receipt, GameError>(GameError.InventoryFull);
            return Result.Success<Receipt, GameError>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        public static async ValueTask<int> Flow_Baseline(int id)
        {
            var w = Session.World;
            var loaded = await LoadAsync(w, id);
            if (loaded.IsFailure) return -(int)loaded.Error;
            var item = loaded.Value;
            if (item.RequiredLevel > w.Player.Level) return -(int)GameError.LevelTooLow;
            var reserved = await ReserveAsync(w, item);
            if (reserved.IsFailure) return -(int)reserved.Error;
            var r = reserved.Value;
            return r.Paid + r.Slot;
        }

        public static ValueTask<int> Flow_Cfe(int id)
        {
            return LoadAsync(Session.World, id)
                .Ensure(item => item.RequiredLevel <= Session.World.Player.Level, GameError.LevelTooLow)
                .Bind(item => ReserveAsync(Session.World, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        public static long Drive(Func<int, ValueTask<int>> flow, int[] ids, int n)
        {
            // Same as AsyncCfeTask.Drive: without the Unity synchronization context (best case for ValueTask).
            var previous = System.Threading.SynchronizationContext.Current;
            System.Threading.SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                long sum = 0;
                int len = ids.Length;
                for (int i = 0; i < n; i++)
                {
                    var t = flow(ids[i % len]);
                    while (Gate.Release()) { }
                    sum += t.GetAwaiter().GetResult();
                }
                return sum;
            }
            finally
            {
                System.Threading.SynchronizationContext.SetSynchronizationContext(previous);
            }
        }
    }
}
#endif
