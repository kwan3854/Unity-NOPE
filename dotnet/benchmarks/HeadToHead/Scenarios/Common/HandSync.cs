// The hand-written twins of the synchronous scenarios: the same flows with no result library, the floor every library
// row is compared with. Compiled into both variants (H2HNope and H2HCfe), so that each library is compared with the
// floor measured in its own process, and the two processes' twins show whether the processes are comparable.
namespace NOPE.HeadToHead
{
    public static class HandSync
    {
        // ---- the purchase: find the item, check the level, check the gold, reserve a slot, fold the receipt

        public static int Enum(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++) sum += PurchaseEnum(w, ids[i]);
            return sum;
        }

        public static int String(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++) sum += PurchaseString(w, ids[i]);
            return sum;
        }

        public static int Struct(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++) sum += PurchaseStruct(w, ids[i]);
            return sum;
        }

        public static int StructEq(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++) sum += PurchaseStructEq(w, ids[i]);
            return sum;
        }

        public static int Lookup(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++) sum += LookupPrice(w, ids[i]);
            return sum;
        }

        private static int PurchaseEnum(World w, int id)
        {
            GameError error;
            if (!w.Items.TryGetValue(id, out var item)) error = GameError.ItemNotFound;
            else if (item.RequiredLevel > w.Player.Level) error = GameError.LevelTooLow;
            else if (item.Price > w.Player.Gold) error = GameError.InsufficientGold;
            else if (w.Player.Load + item.Weight > w.Player.Capacity) error = GameError.InventoryFull;
            else
            {
                var r = new Receipt(item.Id, item.Price, w.NextSlot++ & 63);
                return r.Paid + r.Slot;
            }

            return Fold.Error(error);
        }

        private static int PurchaseString(World w, int id)
        {
            string error;
            if (!w.Items.TryGetValue(id, out var item)) error = Messages.ItemNotFound;
            else if (item.RequiredLevel > w.Player.Level) error = Messages.LevelTooLow;
            else if (item.Price > w.Player.Gold) error = Messages.InsufficientGold;
            else if (w.Player.Load + item.Weight > w.Player.Capacity) error = Messages.InventoryFull;
            else
            {
                var r = new Receipt(item.Id, item.Price, w.NextSlot++ & 63);
                return r.Paid + r.Slot;
            }

            return Fold.Error(error);
        }

        private static int PurchaseStruct(World w, int id)
        {
            ErrorInfo error;
            if (!w.Items.TryGetValue(id, out var item)) error = new ErrorInfo(GameError.ItemNotFound, id);
            else if (item.RequiredLevel > w.Player.Level) error = new ErrorInfo(GameError.LevelTooLow, id);
            else if (item.Price > w.Player.Gold) error = new ErrorInfo(GameError.InsufficientGold, id);
            else if (w.Player.Load + item.Weight > w.Player.Capacity) error = new ErrorInfo(GameError.InventoryFull, item.Id);
            else
            {
                var r = new Receipt(item.Id, item.Price, w.NextSlot++ & 63);
                return r.Paid + r.Slot;
            }

            return Fold.Error(error);
        }

        private static int PurchaseStructEq(World w, int id)
        {
            ErrorInfoEq error;
            if (!w.Items.TryGetValue(id, out var item)) error = new ErrorInfoEq(GameError.ItemNotFound, id);
            else if (item.RequiredLevel > w.Player.Level) error = new ErrorInfoEq(GameError.LevelTooLow, id);
            else if (item.Price > w.Player.Gold) error = new ErrorInfoEq(GameError.InsufficientGold, id);
            else if (w.Player.Load + item.Weight > w.Player.Capacity) error = new ErrorInfoEq(GameError.InventoryFull, item.Id);
            else
            {
                var r = new Receipt(item.Id, item.Price, w.NextSlot++ & 63);
                return r.Paid + r.Slot;
            }

            return Fold.Error(error);
        }

        // ---- the Maybe lookup: find the item, keep it when it is cheap, take its price, default -1

        private static int LookupPrice(World w, int id)
        {
            if (!w.Items.TryGetValue(id, out var item)) return -1;
            if (item.Price >= World.CheapLimit) return -1;
            return item.Price;
        }
    }

    /// <summary>The string errors, shared by every variant; the checksum folds each one's code (<see cref="Fold"/>).</summary>
    public static class Messages
    {
        public const string ItemNotFound = "Item not found";
        public const string LevelTooLow = "Level too low";
        public const string InsufficientGold = "Insufficient gold";
        public const string InventoryFull = "Inventory full";

        /// <summary>The code of a message: two messages of one length still fold differently.</summary>
        public static GameError Code(string message)
        {
            if (message == ItemNotFound) return GameError.ItemNotFound;
            if (message == LevelTooLow) return GameError.LevelTooLow;
            if (message == InsufficientGold) return GameError.InsufficientGold;
            if (message == InventoryFull) return GameError.InventoryFull;
            return GameError.InvalidState;
        }
    }
}
