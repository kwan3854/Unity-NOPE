// AsyncCfeTask.cs of the positioning experiment, migrated to NOPE on UniTask by the rows of the migration guide only. // harness: what this file is
// TaskGate is the experiment's harness, not CFE code: it stays a Task, which an async UniTask method can await. // harness: why TaskGate is unchanged
#if NOPE_UNITASK // harness: the experiment compiles CFE code under BENCH_CFE; this is NOPE code on UniTask
using System.Threading.Tasks;
using Cysharp.Threading.Tasks; // guide: a-task-chains
using NOPE.Runtime.Core.Result; // guide: t-namespaces

namespace PositioningBench.Migrated // harness: next to the original, which the tests compare it with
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

        private static async UniTask<Result<Item, GameError>> LoadAsync(World w, int id) // guide: a-async-methods
        {
            if (Pending) await Gate.Wait();
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, GameError>.Success(item) // guide: f-success
                : Result<Item, GameError>.Failure(GameError.ItemNotFound); // guide: f-failure
        }

        private static async UniTask<Result<Receipt, GameError>> ReserveAsync(World w, Item item) // guide: a-async-methods
        {
            if (Pending) await Gate.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, GameError>.Failure(GameError.InventoryFull); // guide: f-failure
            return Result<Receipt, GameError>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63)); // guide: f-success
        }

        public static async UniTask<int> Flow_Baseline(int id) // guide: a-async-methods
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

        public static UniTask<int> Flow_Cfe(int id) // guide: a-task-chains
        {
            return LoadAsync(Session.World, id)
                .Ensure(item => item.RequiredLevel <= Session.World.Player.Level, GameError.LevelTooLow)
                .Bind(item => ReserveAsync(Session.World, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        public static long Drive(System.Func<int, UniTask<int>> flow, int[] ids, int n) // guide: a-task-chains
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
