// The purchase pipeline written against NOPE's own state-passing overloads (#81, 1.7.0): the state goes before the
// callbacks, and the callbacks get it as their last argument. The same logic as NopeScenarios.Purchase_Closure and
// NopePrototypeScenarios.Purchase_State; only the API differs.
#if BENCH_NOPE && BENCH_STATE
using NOPE.Runtime.Core.Result;

namespace PositioningBench
{
    public static class NopeStateScenarios
    {
        private static Result<Item, GameError> FindItem(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, GameError>.Success(item)
                : Result<Item, GameError>.Failure(GameError.ItemNotFound);
        }

        private static Result<Receipt, GameError> Reserve(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, GameError>.Failure(GameError.InventoryFull);
            return Result<Receipt, GameError>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        /// <summary>A reference-type state: nothing is captured, and every lambda is static.</summary>
        public static int Purchase_State(World w, int id)
        {
            var player = w.Player;
            return FindItem(w, id)
                .Ensure(player, static (item, p) => item.RequiredLevel <= p.Level, GameError.LevelTooLow)
                .Ensure(player, static (item, p) => item.Price <= p.Gold, GameError.InsufficientGold)
                .Bind(w, static (item, world) => Reserve(world, item))
                .Map(static r => r.Paid + r.Slot)
                .Match(static v => v, static e => -(int)e);
        }

        /// <summary>
        /// A ValueTuple state, which is what a caller writes as soon as a step needs two values. A value-type state
        /// gets its own generic instantiation on IL2CPP (reference types share one).
        /// </summary>
        public static int Purchase_StateTuple(World w, int id)
        {
            var state = (player: w.Player, world: w);
            return FindItem(w, id)
                .Ensure(state, static (item, s) => item.RequiredLevel <= s.player.Level, GameError.LevelTooLow)
                .Ensure(state, static (item, s) => item.Price <= s.player.Gold, GameError.InsufficientGold)
                .Bind(state, static (item, s) => Reserve(s.world, item))
                .Map(static r => r.Paid + r.Slot)
                .Match(static v => v, static e => -(int)e);
        }
    }
}
#endif
