// NOPE 1.4.1 (package sources as shipped), written the way the README teaches.
#if BENCH_NOPE
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace PositioningBench
{
    public static class NopeScenarios
    {
        // ---------- E = GameError (enum) ----------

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

        /// <summary>As most people write it: the lambdas capture locals (one closure + three delegates per call).</summary>
        public static int Purchase_Closure(World w, int id)
        {
            var player = w.Player;
            return FindItem(w, id)
                .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
                .Ensure(item => item.Price <= player.Gold, GameError.InsufficientGold)
                .Bind(item => Reserve(w, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        /// <summary>Allocation-conscious: nothing captured, state comes from a static session.</summary>
        public static int Purchase_Static(int id)
        {
            return FindItem(Session.World, id)
                .Ensure(item => item.RequiredLevel <= Session.World.Player.Level, GameError.LevelTooLow)
                .Ensure(item => item.Price <= Session.World.Player.Gold, GameError.InsufficientGold)
                .Bind(item => Reserve(Session.World, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        // ---------- E = string ----------

        private static Result<Item, string> FindItemS(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, string>.Success(item)
                : Result<Item, string>.Failure("Item not found");
        }

        private static Result<Receipt, string> ReserveS(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, string>.Failure("Inventory full");
            return Result<Receipt, string>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        public static int PurchaseString_Static(int id)
        {
            return FindItemS(Session.World, id)
                .Ensure(item => item.RequiredLevel <= Session.World.Player.Level, "Level too low")
                .Ensure(item => item.Price <= Session.World.Player.Gold, "Insufficient gold")
                .Bind(item => ReserveS(Session.World, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -e.Length);
        }

        // ---------- E = ErrorInfo (plain struct, no IEquatable) ----------

        private static Result<Item, ErrorInfo> FindItemI(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, ErrorInfo>.Success(item)
                : Result<Item, ErrorInfo>.Failure(new ErrorInfo(GameError.ItemNotFound, id));
        }

        private static Result<Receipt, ErrorInfo> ReserveI(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, ErrorInfo>.Failure(new ErrorInfo(GameError.InventoryFull, item.Id));
            return Result<Receipt, ErrorInfo>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        public static int PurchaseStruct_Static(int id)
        {
            return FindItemI(Session.World, id)
                .Ensure(item => item.RequiredLevel <= Session.World.Player.Level, new ErrorInfo(GameError.LevelTooLow, id))
                .Ensure(item => item.Price <= Session.World.Player.Gold, new ErrorInfo(GameError.InsufficientGold, id))
                .Bind(item => ReserveI(Session.World, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e.Code);
        }

        // ---------- E = ErrorInfoEq (struct with IEquatable) ----------

        private static Result<Item, ErrorInfoEq> FindItemQ(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, ErrorInfoEq>.Success(item)
                : Result<Item, ErrorInfoEq>.Failure(new ErrorInfoEq(GameError.ItemNotFound, id));
        }

        private static Result<Receipt, ErrorInfoEq> ReserveQ(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, ErrorInfoEq>.Failure(new ErrorInfoEq(GameError.InventoryFull, item.Id));
            return Result<Receipt, ErrorInfoEq>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        public static int PurchaseStructEq_Static(int id)
        {
            return FindItemQ(Session.World, id)
                .Ensure(item => item.RequiredLevel <= Session.World.Player.Level, new ErrorInfoEq(GameError.LevelTooLow, id))
                .Ensure(item => item.Price <= Session.World.Player.Gold, new ErrorInfoEq(GameError.InsufficientGold, id))
                .Bind(item => ReserveQ(Session.World, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e.Code);
        }

        // ---------- Maybe ----------

        public static int Lookup(World w, int id)
        {
            return w.Items.TryFind(id)
                .Where(i => i.Price < 3000)
                .Map(i => i.Price)
                .GetValueOrDefault(-1);
        }
    }
}
#endif
