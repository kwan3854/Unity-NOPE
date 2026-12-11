// The scenarios of pipelines that need context (#81): the purchase of docs/design/positioning.md, section 4 (P1), in the
// three ways it can be written, and S4 written with the state-passing overloads.
//
// - P1.closure and P1.static use the API of the last release and run in both variants. They are the comparison rows:
//   the closures a capturing lambda costs (positioning.md 4.4) and the non-capturing form that #81's state-passing
//   rows are measured against.
// - P1.state, P1.tuple and S4.state use the state-passing overloads that arrive with 1.7.0: "since": "v1.7.0" in
//   baseline.json, registered inside #if NOPE_SINCE_1_7_0 (Scenarios.cs). The candidate runs them apart.
// - Every P1 row runs one purchase per call of its own static method, as the positioning harness does, so that a
//   capturing lambda allocates its closure per purchase and not once per scenario call. The four methods differ only
//   in how the lambdas reach the player and the shop, so the four checksums are the same, and S4.state's is S4's.
using NOPE.Runtime.Core.Result;

namespace NOPE.Regression.Catalogue
{
    public sealed partial class Scenarios
    {
        /// <summary>The shop of the purchase scenarios. Static, so that P1.static's lambdas reach it without capturing.</summary>
        private static readonly Shop s_shop = new Shop();

        private static Result<Item, GameError> FindItem(Shop shop, int id)
        {
            return shop.Items.TryGetValue(id, out var item)
                ? Result<Item, GameError>.Success(item)
                : Result<Item, GameError>.Failure(GameError.ItemNotFound);
        }

        private static Result<Receipt, GameError> Reserve(Shop shop, Item item)
        {
            var p = shop.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, GameError>.Failure(GameError.InventoryFull);
            return Result<Receipt, GameError>.Success(new Receipt(item.Id, item.Price, shop.NextSlot++ & 63));
        }

        // ---- P1.closure: as most code is written, the lambdas capture the player and the shop

        private static int PurchaseClosure()
        {
            var shop = s_shop;
            shop.NextSlot = 0;
            var sum = 0;
            for (var i = 0; i < N; i++) sum += PurchaseClosure(shop, Shop.MixedId(i));
            return sum;
        }

        private static int PurchaseClosure(Shop shop, int id)
        {
            var player = shop.Player;
            return FindItem(shop, id)
                .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
                .Ensure(item => item.Price <= player.Gold, GameError.InsufficientGold)
                .Bind(item => Reserve(shop, item))
                .Map(static r => r.Paid + r.Slot)
                .Match(static v => v, static e => -(int)e);
        }

        // ---- P1.static: nothing captured, the lambdas read a static shop

        private static int PurchaseStatic()
        {
            s_shop.NextSlot = 0;
            var sum = 0;
            for (var i = 0; i < N; i++) sum += PurchaseStatic(Shop.MixedId(i));
            return sum;
        }

        private static int PurchaseStatic(int id)
        {
            return FindItem(s_shop, id)
                .Ensure(static item => item.RequiredLevel <= s_shop.Player.Level, GameError.LevelTooLow)
                .Ensure(static item => item.Price <= s_shop.Player.Gold, GameError.InsufficientGold)
                .Bind(static item => Reserve(s_shop, item))
                .Map(static r => r.Paid + r.Slot)
                .Match(static v => v, static e => -(int)e);
        }

#if NOPE_SINCE_1_7_0
        // DRAFT (#81): written in the (state, func) order the plan recommends; the parameter order is the maintainer's
        // decision and this file follows it.

        // ---- P1.state: the state-passing overloads with reference-type state

        private static int PurchaseState()
        {
            var shop = s_shop;
            shop.NextSlot = 0;
            var sum = 0;
            for (var i = 0; i < N; i++) sum += PurchaseState(shop, Shop.MixedId(i));
            return sum;
        }

        private static int PurchaseState(Shop shop, int id)
        {
            var player = shop.Player;
            return FindItem(shop, id)
                .Ensure(player, static (item, p) => item.RequiredLevel <= p.Level, GameError.LevelTooLow)
                .Ensure(player, static (item, p) => item.Price <= p.Gold, GameError.InsufficientGold)
                .Bind(shop, static (item, s) => Reserve(s, item))
                .Map(static r => r.Paid + r.Slot)
                .Match(static v => v, static e => -(int)e);
        }

        // ---- P1.tuple: the same with a ValueTuple as state, what a caller writes once a step needs two values. Each
        //      value-type state is its own generic instantiation on IL2CPP; reference types share one.

        private static int PurchaseTuple()
        {
            var shop = s_shop;
            shop.NextSlot = 0;
            var sum = 0;
            for (var i = 0; i < N; i++) sum += PurchaseTuple(shop, Shop.MixedId(i));
            return sum;
        }

        private static int PurchaseTuple(Shop shop, int id)
        {
            var state = (player: shop.Player, shop);
            return FindItem(shop, id)
                .Ensure(state, static (item, s) => item.RequiredLevel <= s.player.Level, GameError.LevelTooLow)
                .Ensure(state, static (item, s) => item.Price <= s.player.Gold, GameError.InsufficientGold)
                .Bind(state, static (item, s) => Reserve(s.shop, item))
                .Map(static r => r.Paid + r.Slot)
                .Match(static v => v, static e => -(int)e);
        }

        // ---- S4.state: S4's pipeline, its per-call values passed as one ValueTuple state instead of captured

        private static int StatePassing()
        {
            var world = s_world;
            world.Applied = 0;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                var state = (world, attackerTeam: i & 3, baseDamage: 5 + (i & 15));
                sum += Find(N - 1 - i)
                    .Ensure(state, static (e, s) => e.Team != s.attackerTeam, "friendly fire")
                    .Map(state, static (e, s) => e.Hp - (s.baseDamage + s.world.DamageBonus))
                    .Tap(state, static (hp, s) => s.world.Applied += hp)
                    .Match(static hp => hp, static err => 0);
            }

            return unchecked(sum * 31 + world.Applied);
        }
#endif
    }
}
