// The same async pipeline on System.Threading.Tasks.Task with CSharpFunctionalExtensions 3.7.0.
// This is the only async shape CFE offers to Unity's Mono / IL2CPP today (netstandard2.0 build).
#if BENCH_CFE
using System.Threading.Tasks;
using CSharpFunctionalExtensions;

namespace PositioningBench
{
    public sealed class TaskGate
    {
        private TaskCompletionSource<bool> _current;

        public Task Wait()
        {
            _current = new TaskCompletionSource<bool>(); // Task has no reusable completion source
            return _current.Task;
        }

        public bool Release()
        {
            var c = _current;
            if (c == null) return false;
            _current = null;
            c.TrySetResult(true);
            return true;
        }
    }

    public static class AsyncCfeTask
    {
        public static bool Pending;
        public static readonly TaskGate Gate = new TaskGate();

        private static async Task<Result<Item, GameError>> LoadAsync(World w, int id)
        {
            if (Pending) await Gate.Wait();
            return w.Items.TryGetValue(id, out var item)
                ? Result.Success<Item, GameError>(item)
                : Result.Failure<Item, GameError>(GameError.ItemNotFound);
        }

        private static async Task<Result<Receipt, GameError>> ReserveAsync(World w, Item item)
        {
            if (Pending) await Gate.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result.Failure<Receipt, GameError>(GameError.InventoryFull);
            return Result.Success<Receipt, GameError>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        public static async Task<int> Flow_Baseline(int id)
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

        public static Task<int> Flow_Cfe(int id)
        {
            return LoadAsync(Session.World, id)
                .Ensure(item => item.RequiredLevel <= Session.World.Player.Level, GameError.LevelTooLow)
                .Bind(item => ReserveAsync(Session.World, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        public static long Drive(System.Func<int, Task<int>> flow, int[] ids, int n)
        {
            // In a Unity player the main thread has a UnitySynchronizationContext: a Task continuation is
            // posted to it and only runs when the player loop pumps it, so this blocking driver would
            // deadlock (it did, on IL2CPP). The context is removed here, which is the best case for Task:
            // continuations run inline, with no Post allocation and no wait for the next pump.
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
