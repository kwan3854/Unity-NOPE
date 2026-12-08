// CSharpFunctionalExtensions 3.7.0, the same pipelines with the same lambdas.
#if BENCH_CFE
using System.Collections.Generic;
using CSharpFunctionalExtensions;

namespace PositioningBench
{
    public static class CfeScenarios
    {
        // ---------- E = GameError (enum) ----------

        private static Result<Item, GameError> FindItem(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result.Success<Item, GameError>(item)
                : Result.Failure<Item, GameError>(GameError.ItemNotFound);
        }

        private static Result<Receipt, GameError> Reserve(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result.Failure<Receipt, GameError>(GameError.InventoryFull);
            return Result.Success<Receipt, GameError>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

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

        public static int Purchase_Static(int id)
        {
            return FindItem(Session.World, id)
                .Ensure(item => item.RequiredLevel <= Session.World.Player.Level, GameError.LevelTooLow)
                .Ensure(item => item.Price <= Session.World.Player.Gold, GameError.InsufficientGold)
                .Bind(item => Reserve(Session.World, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        // Note: CFE 3.7.0 has closure-free "TContext" overloads only for Result.Map / MapError / MapIf
        // and Maybe.Bind / Map / Match. Ensure and Result.Bind, which are the steps that need context
        // in this pipeline, have none, so there is no closure-free way to write it with CFE.

        // ---------- E = string: CFE's idiomatic Result<T> ----------

        private static Result<Item> FindItemS(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result.Success(item)
                : Result.Failure<Item>("Item not found");
        }

        private static Result<Receipt> ReserveS(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result.Failure<Receipt>("Inventory full");
            return Result.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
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
                ? Result.Success<Item, ErrorInfo>(item)
                : Result.Failure<Item, ErrorInfo>(new ErrorInfo(GameError.ItemNotFound, id));
        }

        private static Result<Receipt, ErrorInfo> ReserveI(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result.Failure<Receipt, ErrorInfo>(new ErrorInfo(GameError.InventoryFull, item.Id));
            return Result.Success<Receipt, ErrorInfo>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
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
                ? Result.Success<Item, ErrorInfoEq>(item)
                : Result.Failure<Item, ErrorInfoEq>(new ErrorInfoEq(GameError.ItemNotFound, id));
        }

        private static Result<Receipt, ErrorInfoEq> ReserveQ(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result.Failure<Receipt, ErrorInfoEq>(new ErrorInfoEq(GameError.InventoryFull, item.Id));
            return Result.Success<Receipt, ErrorInfoEq>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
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
