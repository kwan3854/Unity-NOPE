// Hand-written imperative versions of every scenario: the floor every library is compared with.
using System.Collections.Generic;

namespace PositioningBench
{
    public static class BaselineScenarios
    {
        public static int Purchase(World w, int id)
        {
            if (!w.Items.TryGetValue(id, out var item)) return -(int)GameError.ItemNotFound;
            var p = w.Player;
            if (item.RequiredLevel > p.Level) return -(int)GameError.LevelTooLow;
            if (item.Price > p.Gold) return -(int)GameError.InsufficientGold;
            if (p.Load + item.Weight > p.Capacity) return -(int)GameError.InventoryFull;
            var r = new Receipt(item.Id, item.Price, w.NextSlot++ & 63);
            return r.Paid + r.Slot;
        }

        public static int Lookup(World w, int id)
        {
            if (!w.Items.TryGetValue(id, out var item)) return -1;
            if (item.Price >= 3000) return -1;
            return item.Price;
        }
    }
}
