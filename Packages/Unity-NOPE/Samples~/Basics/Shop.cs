// The game state the examples work on: items, a shop that may not have the item you ask for, and a player who pays.
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;

namespace NOPE.Samples.Basics
{
    public sealed class Item
    {
        public Item(string id, int price, int requiredLevel)
        {
            Id = id;
            Price = price;
            RequiredLevel = requiredLevel;
        }

        public string Id { get; }
        public int Price { get; }
        public int RequiredLevel { get; }
    }

    public sealed class Player
    {
        public Player(int gold, int level)
        {
            Gold = gold;
            Level = level;
        }

        public int Gold { get; private set; }
        public int Level { get; }

        public void Pay(int amount) => Gold -= amount;
    }

    public sealed class Shop
    {
        private readonly Dictionary<string, Item> _items = new Dictionary<string, Item>();

        public Shop Add(Item item)
        {
            _items[item.Id] = item;
            return this;
        }

        /// <summary>The item, or <c>None</c>: a missing item is a value to handle, not a <c>null</c> to forget.</summary>
        public Maybe<Item> Find(string id) => _items.TryFind(id);
    }
}
