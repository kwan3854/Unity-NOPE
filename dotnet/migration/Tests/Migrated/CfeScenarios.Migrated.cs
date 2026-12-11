// CfeScenarios.cs of the positioning experiment, migrated to NOPE by the rows of the migration guide only. // harness: what this file is
#if true // harness: the experiment compiles CFE code under BENCH_CFE; this is NOPE code
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe; // guide: t-namespaces
using NOPE.Runtime.Core.Result; // guide: t-namespaces

namespace PositioningBench.Migrated // harness: next to the original, which the tests compare it with
{
    public static class CfeScenarios
    {
        // ---------- E = GameError (enum) ----------

        private static Result<Item, GameError> FindItem(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, GameError>.Success(item) // guide: f-success
                : Result<Item, GameError>.Failure(GameError.ItemNotFound); // guide: f-failure
        }

        private static Result<Receipt, GameError> Reserve(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, GameError>.Failure(GameError.InventoryFull); // guide: f-failure
            return Result<Receipt, GameError>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63)); // guide: f-success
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

        private static Result<Item, string> FindItemS(World w, int id) // guide: t-result-t
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, string>.Success(item) // guide: f-success
                : Result<Item, string>.Failure("Item not found"); // guide: f-failure
        }

        private static Result<Receipt, string> ReserveS(World w, Item item) // guide: t-result-t
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, string>.Failure("Inventory full"); // guide: f-failure
            return Result<Receipt, string>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63)); // guide: f-success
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
                ? Result<Item, ErrorInfo>.Success(item) // guide: f-success
                : Result<Item, ErrorInfo>.Failure(new ErrorInfo(GameError.ItemNotFound, id)); // guide: f-failure
        }

        private static Result<Receipt, ErrorInfo> ReserveI(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, ErrorInfo>.Failure(new ErrorInfo(GameError.InventoryFull, item.Id)); // guide: f-failure
            return Result<Receipt, ErrorInfo>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63)); // guide: f-success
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
                ? Result<Item, ErrorInfoEq>.Success(item) // guide: f-success
                : Result<Item, ErrorInfoEq>.Failure(new ErrorInfoEq(GameError.ItemNotFound, id)); // guide: f-failure
        }

        private static Result<Receipt, ErrorInfoEq> ReserveQ(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, ErrorInfoEq>.Failure(new ErrorInfoEq(GameError.InventoryFull, item.Id)); // guide: f-failure
            return Result<Receipt, ErrorInfoEq>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63)); // guide: f-success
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
