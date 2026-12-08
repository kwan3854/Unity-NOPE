// The purchase pipeline written against the NOPE 2.x prototypes in NopePrototypes.cs.
#if BENCH_NOPE && BENCH_PROTO
using NOPE.Runtime.Core.Result;

namespace PositioningBench
{
    public static class NopePrototypeScenarios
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

        /// <summary>Same logic as Purchase_Closure, but the context is passed as an argument: nothing is captured.</summary>
        public static int Purchase_State(World w, int id)
        {
            var player = w.Player;
            return FindItem(w, id)
                .Ensure((item, p) => item.RequiredLevel <= p.Level, player, GameError.LevelTooLow)
                .Ensure((item, p) => item.Price <= p.Gold, player, GameError.InsufficientGold)
                .Bind((item, world) => Reserve(world, item), w)
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        /// <summary>
        /// The same with a value tuple as state, which is what a caller writes as soon as a step needs two
        /// values. A value-type state gets its own generic instantiation on IL2CPP (reference types share one).
        /// </summary>
        public static int Purchase_StateTuple(World w, int id)
        {
            var state = (player: w.Player, world: w);
            return FindItem(w, id)
                .Ensure((item, s) => item.RequiredLevel <= s.player.Level, state, GameError.LevelTooLow)
                .Ensure((item, s) => item.Price <= s.player.Gold, state, GameError.InsufficientGold)
                .Bind((item, s) => Reserve(s.world, item), state)
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        // ---- struct functors: every type argument must be spelled out, lambdas cannot be used ----

        private struct LevelOk : IFunc<Item, bool>
        {
            public Player Player;
            public bool Invoke(Item item) => item.RequiredLevel <= Player.Level;
        }

        private struct GoldOk : IFunc<Item, bool>
        {
            public Player Player;
            public bool Invoke(Item item) => item.Price <= Player.Gold;
        }

        private struct ReserveIn : IFunc<Item, Result<Receipt, GameError>>
        {
            public World World;
            public Result<Receipt, GameError> Invoke(Item item) => Reserve(World, item);
        }

        private struct Total : IFunc<Receipt, int>
        {
            public int Invoke(Receipt r) => r.Paid + r.Slot;
        }

        private struct Identity : IFunc<int, int>
        {
            public int Invoke(int v) => v;
        }

        private struct NegativeCode : IFunc<GameError, int>
        {
            public int Invoke(GameError e) => -(int)e;
        }

        public static int Purchase_StructFunctor(World w, int id)
        {
            var player = w.Player;
            return FindItem(w, id)
                .EnsureF<Item, GameError, LevelOk>(new LevelOk { Player = player }, GameError.LevelTooLow)
                .EnsureF<Item, GameError, GoldOk>(new GoldOk { Player = player }, GameError.InsufficientGold)
                .BindF<Item, Receipt, GameError, ReserveIn>(new ReserveIn { World = w })
                .MapF<Receipt, int, GameError, Total>(default)
                .MatchF<int, GameError, int, Identity, NegativeCode>(default, default);
        }
    }
}
#endif
