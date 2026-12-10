// The data of the head-to-head suite (#86; docs/design/positioning.md, section 8): a small shop. Shared by every
// variant (Variants/HeadToHead.targets), with no library in it, so that NOPE, CFE and the hand-written code run over
// the same items. It started from docs/design/experiments/positioning/Scenarios/Domain.cs; this suite replaces that
// experiment, and its data differs where the experiment's could not tell two flows apart (the inventory check never
// failed, and two error messages had the same length). C# 9 and netstandard2.1: a Unity player compiles it too.
using System;
using System.Collections.Generic;

namespace NOPE.HeadToHead
{
    /// <summary>The most common error payload in game code: an enum.</summary>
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

        public bool Equals(ErrorInfoEq other)
        {
            return Code == other.Code && Context == other.Context;
        }

        public override bool Equals(object obj)
        {
            return obj is ErrorInfoEq o && Equals(o);
        }

        public override int GetHashCode()
        {
            return ((int)Code * 397) ^ Context;
        }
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
    /// A small shop of 256 items. Purchases fail on every step: the lookup (no such item), the level, the gold and the
    /// inventory (the player's bag is nearly full, so an item heavier than 16 does not fit), and the mix runs both
    /// outcomes. catalogue.json gives each family's counts; Tests/ counts them again.
    /// </summary>
    public sealed class World
    {
        public const int ItemCount = 256;

        /// <summary>The price below which the Maybe lookup keeps an item.</summary>
        public const int CheapLimit = 3000;

        public readonly Dictionary<int, Item> Items = new Dictionary<int, Item>(ItemCount);
        /// <summary>The bag's load, which leaves room for an item of weight 16 at most: 112 mixed purchases fail on it.</summary>
        public const int BagLoad = 984;

        public readonly Player Player = new Player { Level = 40, Gold = 5000, Capacity = 1000, Load = BagLoad };

        /// <summary>The next inventory slot; every scenario call starts it at 0 (<see cref="Shop.Begin"/>).</summary>
        public int NextSlot;

        public World()
        {
            // Deterministic pseudo-random content (LCG), identical on every runtime.
            uint s = 12345;
            for (var i = 0; i < ItemCount; i++)
            {
                s = s * 1664525u + 1013904223u;
                var item = new Item
                {
                    Id = i,
                    Price = (int)(s >> 8) % 6000 + 1,          // about 17% cost more than the player's gold
                    RequiredLevel = (int)(s >> 20) % 46 + 1,   // about 13% above the player's level
                    Weight = (int)(s >> 4) % 20 + 1,
                };
                Items.Add(i, item);
            }
        }

        /// <summary>The ids of items the player can always buy (level, gold and room in the bag suffice).</summary>
        public int[] AffordableIds()
        {
            var ok = new List<int>();
            for (var i = 0; i < ItemCount; i++)
            {
                var item = Items[i];
                if (item.RequiredLevel <= Player.Level && item.Price <= Player.Gold
                    && Player.Load + item.Weight <= Player.Capacity) ok.Add(i);
            }

            return ok.ToArray();
        }
    }

    /// <summary>
    /// The shop of the current session, static as most games keep it (GameManager.Instance and friends): a lambda that
    /// reads it captures nothing. Every scenario call runs <see cref="Ops"/> purchases over one of the id lists and
    /// starts with <see cref="Begin"/>, so that every call computes the same checksum.
    /// </summary>
    public static class Shop
    {
        /// <summary>Pipeline executions per scenario call (the harness's OpsPerInvoke).</summary>
        public const int Ops = 1024;

        public static readonly World World = new World();

        /// <summary>
        /// The mix: of the 1024 purchases 612 succeed; 116 fail on the level, 120 on the gold, 112 on the inventory and 64
        /// (1 id in 16) find no item. The async flow has no gold step: 708 succeed, 116 fail on the level, 136 on the
        /// inventory, 64 find no item.
        /// </summary>
        public static readonly int[] MixedIds = BuildMixed();

        /// <summary>Every purchase succeeds.</summary>
        public static readonly int[] AffordableIds = Cycle(World.AffordableIds());

        /// <summary>Every purchase fails at the first step: the item does not exist.</summary>
        public static readonly int[] MissingIds = BuildMissing();

        /// <summary>Resets what a purchase changes (the next slot), so that every call returns the same checksum.</summary>
        public static World Begin()
        {
            World.NextSlot = 0;
            return World;
        }

        private static int[] BuildMixed()
        {
            var ids = new int[Ops];
            for (var i = 0; i < Ops; i++)
            {
                var id = (i * 7) & 0xFF;
                ids[i] = (i & 15) == 15 ? id + 1000 : id;
            }

            return ids;
        }

        private static int[] BuildMissing()
        {
            var ids = new int[Ops];
            for (var i = 0; i < Ops; i++) ids[i] = 1000 + (i & 0xFF);
            return ids;
        }

        private static int[] Cycle(int[] source)
        {
            var ids = new int[Ops];
            for (var i = 0; i < Ops; i++) ids[i] = source[i % source.Length];
            return ids;
        }
    }

    /// <summary>
    /// What a failed purchase adds to the checksum, the same in every row: the error's code, and a struct error's context
    /// too. A row that confuses two errors, skips a step or loses the context computes another checksum.
    /// </summary>
    public static class Fold
    {
        /// <summary>Room for a context (an id below 1256) under each code.</summary>
        public const int CodeScale = 4096;

        public static int Error(GameError error)
        {
            return -(int)error;
        }

        public static int Error(string message)
        {
            return -(int)Messages.Code(message);
        }

        public static int Error(ErrorInfo error)
        {
            return -((int)error.Code * CodeScale + error.Context);
        }

        public static int Error(ErrorInfoEq error)
        {
            return -((int)error.Code * CodeScale + error.Context);
        }
    }
}
