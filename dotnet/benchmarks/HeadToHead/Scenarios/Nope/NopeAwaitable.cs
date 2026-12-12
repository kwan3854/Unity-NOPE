// NOPE's async purchase on Unity's Awaitable (#86 phase 2b): NopeAsync's flow (NopeRows.cs) with NOPE's Awaitable
// overloads (NOPE_AWAITABLE) in place of its UniTask ones, both lambda styles. Players only, as the Awaitable gate and
// twin (../Common/AsyncAwaitable.cs): H2H_AWAITABLE, set through H2HPlayer in Variants/HeadToHead.targets.
#if H2H_AWAITABLE
using System;
using NOPE.Runtime.Core.Result;
using UnityEngine;

namespace NOPE.HeadToHead
{
    public static class NopeAwaitable
    {
        public static readonly Func<int, Awaitable<int>> Capturing = FlowCapturing;
        public static readonly Func<int, Awaitable<int>> Static = FlowStatic;

        private static async Awaitable<Result<Item, GameError>> LoadAsync(World w, int id)
        {
            if (Gates.Pending) await Gates.Awaitable.Wait();
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, GameError>.Success(item)
                : Result<Item, GameError>.Failure(GameError.ItemNotFound);
        }

        private static async Awaitable<Result<Receipt, GameError>> ReserveAsync(World w, Item item)
        {
            if (Gates.Pending) await Gates.Awaitable.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result<Receipt, GameError>.Failure(GameError.InventoryFull);
            return Result<Receipt, GameError>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        private static Awaitable<int> FlowCapturing(int id)
        {
            var w = Shop.World;
            var player = w.Player;
            return LoadAsync(w, id)
                .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
                .Bind(item => ReserveAsync(w, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        private static Awaitable<int> FlowStatic(int id)
        {
            return LoadAsync(Shop.World, id)
                .Ensure(static item => item.RequiredLevel <= Shop.World.Player.Level, GameError.LevelTooLow)
                .Bind(static item => ReserveAsync(Shop.World, item))
                .Map(static r => r.Paid + r.Slot)
                .Match(static v => v, static e => -(int)e);
        }
    }
}
#endif
