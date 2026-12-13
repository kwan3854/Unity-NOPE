// NOPE's basics in one purchase: a synchronous Result pipeline, Maybe, deconstruction and the state-passing overloads.
// Every lambda is static, so it captures nothing: a pipeline allocates no closure and no delegate per call. What a step
// needs from outside (the player, the item id) goes in as the state, the argument before the lambda.
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace NOPE.Samples.Basics
{
    public static class PurchaseExamples
    {
        /// <summary>
        /// Buys an item: <c>Success</c> with the gold left, or <c>Failure</c> with the reason. The steps run in order
        /// and the first failure skips the rest. Nothing throws.
        /// </summary>
        public static Result<int, string> Buy(Shop shop, Player player, string itemId)
        {
            return shop.Find(itemId)
                // Maybe to Result. The factory runs only when the item is missing, so only then is a message built.
                .ToResultWith(itemId, static id => "there is no item '" + id + "'")
                // A constant error is passed as it is: there is nothing to build.
                .Ensure(player, static (item, p) => p.Level >= item.RequiredLevel, "your level is too low")
                // An error made from the values: EnsureWith takes a factory, which runs only when the check fails.
                .EnsureWith(player,
                    static (item, p) => p.Gold >= item.Price,
                    static (item, p) => "you need " + (item.Price - p.Gold) + " more gold")
                // A side effect, on success only.
                .Tap(player, static (item, p) => p.Pay(item.Price))
                .Map(player, static (item, p) => p.Gold);
        }

        /// <summary>Maybe on its own: the item's price if the player can pay it, otherwise <c>None</c>.</summary>
        public static Maybe<int> AffordablePrice(Shop shop, Player player, string itemId)
        {
            return shop.Find(itemId)
                .Where(player, static (item, p) => item.Price <= p.Gold)
                .Map(static item => item.Price);
        }

        /// <summary>A positional pattern reads a Result without <c>IsSuccess</c>, <c>Value</c> and <c>Error</c>.</summary>
        public static string Describe(Result<int, string> purchase)
        {
            return purchase switch
            {
                (true, var goldLeft, _) => "Bought: " + goldLeft + " gold left",
                (_, _, var error) => "Not bought: " + error,
            };
        }

        /// <summary>Deconstruction works for a Maybe too: its state and its value.</summary>
        public static string Describe(Maybe<int> price)
        {
            var (hasValue, value) = price;
            return hasValue ? "Affordable for " + value + " gold" : "Not affordable";
        }

        /// <summary>Runs every example on a small shop and returns one line per example.</summary>
        public static List<string> Run()
        {
            var shop = new Shop()
                .Add(new Item("potion", price: 10, requiredLevel: 1))
                .Add(new Item("bow", price: 60, requiredLevel: 1))
                .Add(new Item("sword", price: 30, requiredLevel: 5));
            var player = new Player(gold: 50, level: 3);

            return new List<string>
            {
                Describe(Buy(shop, player, "potion")), // Bought: 40 gold left
                Describe(Buy(shop, player, "shield")), // Not bought: there is no item 'shield'
                Describe(Buy(shop, player, "sword")), // Not bought: your level is too low
                Describe(Buy(shop, player, "bow")), // Not bought: you need 20 more gold
                Describe(AffordablePrice(shop, player, "potion")), // Affordable for 10 gold
                Describe(AffordablePrice(shop, player, "bow")), // Not affordable
            };
        }
    }
}
