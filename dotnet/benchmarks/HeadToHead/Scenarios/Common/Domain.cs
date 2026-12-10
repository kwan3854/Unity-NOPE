// The data of the head-to-head suite (#86; docs/design/positioning.md, section 8): a small shop. Shared by every
// variant (Variants/HeadToHead.targets), with no library in it, so that NOPE, CFE and the hand-written code run over
// the same items. From docs/design/experiments/positioning/Scenarios/Domain.cs, unchanged in substance, so that the
// numbers stay comparable with the positioning experiment. C# 9 and netstandard2.1: a Unity player compiles it too.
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
    /// A small shop of 256 items. Some purchases fail on the level or the gold, so that the 70/30 mix runs both outcomes
    /// and the failure of the lookup, level and gold steps. The capacity check never fails (nothing adds to the load);
    /// it stays, as in the positioning experiment, so that every flow keeps its steps. catalogue.json gives the counts.
    /// </summary>
    public sealed class World
    {
        public const int ItemCount = 256;

        /// <summary>The price below which the Maybe lookup keeps an item.</summary>
        public const int CheapLimit = 3000;

        public readonly Dictionary<int, Item> Items = new Dictionary<int, Item>(ItemCount);
        public readonly Player Player = new Player { Level = 40, Gold = 5000, Capacity = 1000, Load = 0 };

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

        /// <summary>The ids of items the player can always buy (level and gold suffice).</summary>
        public int[] AffordableIds()
        {
            var ok = new List<int>();
            for (var i = 0; i < ItemCount; i++)
            {
                var item = Items[i];
                if (item.RequiredLevel <= Player.Level && item.Price <= Player.Gold) ok.Add(i);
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

        /// <summary>The 70/30 mix: 724 of the 1024 purchases succeed; 116 fail on the level, 120 on the gold, 64 (1 id in 16) find no item.</summary>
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
}
