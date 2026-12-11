using System.Collections.Generic;

namespace NOPE.Regression.Catalogue
{
    // The data of the purchase scenarios (P1): the reference scenario of issue #81 and of docs/design/positioning.md,
    // section 4. From docs/design/experiments/positioning/Scenarios/Domain.cs, unchanged in substance, so that the
    // suite's numbers stay comparable with the issue's. One name differs: the positioning harness calls the shop
    // World, and this catalogue has a World already.

    /// <summary>The purchase's error: an enum, the most common error payload in game code.</summary>
    public enum GameError
    {
        None = 0,
        ItemNotFound,
        LevelTooLow,
        InsufficientGold,
        InventoryFull,
        InvalidState,
        Network,
        Timeout,
    }

    public sealed class Item
    {
        public int Id;
        public int Price;
        public int RequiredLevel;
        public int Weight;
    }

    public sealed class Player
    {
        public int Level;
        public int Gold;
        public int Capacity;
        public int Load;
    }

    public readonly struct Receipt
    {
        public readonly int ItemId;
        public readonly int Paid;
        public readonly int Slot;

        public Receipt(int itemId, int paid, int slot)
        {
            ItemId = itemId;
            Paid = paid;
            Slot = slot;
        }
    }

    /// <summary>
    /// A small shop: 256 items with ids 0 to 255. Some purchases fail on the level, the gold or the capacity, so that
    /// the mixed workload takes the success path and every failure path (about 70% succeed).
    /// </summary>
    public sealed class Shop
    {
        public const int ItemCount = 256;

        public readonly Dictionary<int, Item> Items = new Dictionary<int, Item>(ItemCount);
        public readonly Player Player = new Player { Level = 40, Gold = 5000, Capacity = 1000, Load = 0 };

        /// <summary>The next reservation slot. A purchase scenario resets it when it starts, so its checksum repeats.</summary>
        public int NextSlot;

        public Shop()
        {
            // Deterministic pseudo-random content (LCG), the same on every runtime.
            uint s = 12345;
            for (var i = 0; i < ItemCount; i++)
            {
                s = s * 1664525u + 1013904223u;
                var item = new Item
                {
                    Id = i,
                    Price = (int)(s >> 8) % 6000 + 1,        // about 17% cost more than the player's gold
                    RequiredLevel = (int)(s >> 20) % 46 + 1, // about 13% need a higher level than the player's
                    Weight = (int)(s >> 4) % 20 + 1,
                };
                Items.Add(i, item);
            }
        }

        /// <summary>The ids of the mixed workload: 1 in 16 does not exist.</summary>
        public static int MixedId(int i)
        {
            var id = (i * 7) & 0xFF;
            return (i & 15) == 15 ? id + 1000 : id;
        }
    }
}
