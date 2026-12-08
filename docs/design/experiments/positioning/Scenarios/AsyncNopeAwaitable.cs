// The same async pipeline on UnityEngine.Awaitable: NOPE 1.4.1's second backend (NOPE_AWAITABLE) and a
// hand-written baseline. Unity players only; the console harness has no UnityEngine.
#if BENCH_NOPE && BENCH_AWAITABLE
using NOPE.Runtime.Core.Result;
using UnityEngine;

namespace PositioningBench
{
    public sealed class AwaitableGate
    {
        private readonly AwaitableCompletionSource _source = new AwaitableCompletionSource();
        private bool _armed;

        public Awaitable Wait()
        {
            _source.Reset(); // takes a pooled Awaitable; the previous one went back to the pool when it was awaited
            _armed = true;
            return _source.Awaitable;
        }

        public bool Release()
        {
            if (!_armed) return false;
            _armed = false;
            _source.SetResult();
            return true;
        }
    }

    public static class AsyncNopeAwaitable
    {
        public static bool Pending;
        public static readonly AwaitableGate Gate = new AwaitableGate();

        private static async Awaitable<Result<Item, GameError>> LoadAsync(World w, int id)
        {
            if (Pending) await Gate.Wait();
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, GameError>.Success(item)
                : Result<Item, GameError>.Failure(GameError.ItemNotFound);
        }

        private static async Awaitable<Result<Receipt, GameError>> ReserveAsync(World w, Item item)
        {
            if (Pending) await Gate.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, GameError>.Failure(GameError.InventoryFull);
            return Result<Receipt, GameError>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        /// <summary>Hand-written async method over the same leaf operations.</summary>
        public static async Awaitable<int> Flow_Baseline(int id)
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

        /// <summary>NOPE 1.4.1 as shipped, Awaitable backend.</summary>
        public static Awaitable<int> Flow_Nope(int id)
        {
            return LoadAsync(Session.World, id)
                .Ensure(item => item.RequiredLevel <= Session.World.Player.Level, GameError.LevelTooLow)
                .Bind(item => ReserveAsync(Session.World, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        public static long Drive(System.Func<int, Awaitable<int>> flow, int[] ids, int n)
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
    }
}
#endif
