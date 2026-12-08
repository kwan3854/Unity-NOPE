// Shared by every scenario. Plain C# 9, no Unity or library dependencies,
// so the same file compiles in the console harness and in the IL2CPP player.
using System;
using System.Collections.Generic;

namespace PositioningBench
{
    /// <summary>Error code enum: the most common error payload in game code.</summary>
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

    /// <summary>A struct error as most users write it: no IEquatable, no overrides.</summary>
    public readonly struct ErrorInfo
    {
        public readonly GameError Code;
        public readonly int Context;

        public ErrorInfo(GameError code, int context)
        {
            Code = code;
            Context = context;
        }
    }

    /// <summary>The same struct error with IEquatable implemented (the "careful" version).</summary>
    public readonly struct ErrorInfoEq : IEquatable<ErrorInfoEq>
    {
        public readonly GameError Code;
        public readonly int Context;

        public ErrorInfoEq(GameError code, int context)
        {
            Code = code;
            Context = context;
        }

        public bool Equals(ErrorInfoEq other) => Code == other.Code && Context == other.Context;
        public override bool Equals(object obj) => obj is ErrorInfoEq o && Equals(o);
        public override int GetHashCode() => ((int)Code * 397) ^ Context;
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
    /// A small shop: 256 items. Ids 0..255 exist; some purchases fail on level, gold or capacity
    /// so that the mixed workload exercises success and failure paths (about 70% / 30%).
    /// </summary>
    public sealed class World
    {
        public const int ItemCount = 256;
        public readonly Dictionary<int, Item> Items = new Dictionary<int, Item>(ItemCount);
        public readonly Item[] ItemArray = new Item[ItemCount];
        public readonly Player Player = new Player { Level = 40, Gold = 5000, Capacity = 1000, Load = 0 };
        public int NextSlot;
        public long Audit;

        public World()
        {
            // Deterministic pseudo-random content (LCG), identical on every runtime.
            uint s = 12345;
            for (int i = 0; i < ItemCount; i++)
            {
                s = s * 1664525u + 1013904223u;
                var item = new Item
                {
                    Id = i,
                    Price = (int)(s >> 8) % 6000 + 1,          // ~17% cost more than the player's gold
                    RequiredLevel = (int)(s >> 20) % 46 + 1,   // ~13% above the player's level
                    Weight = (int)(s >> 4) % 20 + 1,
                };
                Items.Add(i, item);
                ItemArray[i] = item;
            }
        }

        /// <summary>Ids used by the mixed workload: 1 in 16 does not exist.</summary>
        public static int MixedId(int i)
        {
            int id = (i * 7) & 0xFF;
            return (i & 15) == 15 ? id + 1000 : id;
        }

        /// <summary>Ids used by the success-only workload: always an affordable, low-level item.</summary>
        public int[] BuildAlwaysOkIds()
        {
            var ok = new List<int>();
            foreach (var kv in Items)
            {
                if (kv.Value.RequiredLevel <= Player.Level && kv.Value.Price <= Player.Gold)
                    ok.Add(kv.Key);
            }
            return ok.ToArray();
        }
    }
}
