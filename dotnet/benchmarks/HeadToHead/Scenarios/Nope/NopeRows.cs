// NOPE's rows of the head-to-head suite, written the way the README teaches, against the working tree's package
// sources (Variants/H2HNope). Every family twice: lambdas that capture their context (how most code is written) and
// static lambdas that capture nothing (the shop is static, as most games keep it).
using System;
using Cysharp.Threading.Tasks;
using NOPE.Regression.Harness;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

[assembly: ScenarioCatalogue(typeof(NOPE.HeadToHead.NopeCatalogue))]

namespace NOPE.HeadToHead
{
    public sealed class NopeCatalogue : IScenarioCatalogue, ILibraryRows
    {
        public System.Collections.Generic.IReadOnlyList<ScenarioCase> Create()
        {
            return CatalogueBuilder.Create(this);
        }

        public void Add(string family, CatalogueBuilder rows)
        {
            var ids = Families.Ids(family);
            switch (family)
            {
                case Families.EnumMixed:
                case Families.EnumOk:
                case Families.EnumFail:
                    rows.Add("nope.capturing", "NOPE, capturing lambdas", () => NopeSync.EnumCapturing(ids));
                    rows.Add("nope.static", "NOPE, static lambdas", () => NopeSync.EnumStatic(ids));
                    break;
                case Families.StringMixed:
                    rows.Add("nope.capturing", "NOPE Result<T, string>, capturing lambdas", () => NopeSync.StringCapturing(ids));
                    rows.Add("nope.static", "NOPE Result<T, string>, static lambdas", () => NopeSync.StringStatic(ids));
                    break;
                case Families.StructMixed:
                    rows.Add("nope.capturing", "NOPE, capturing lambdas", () => NopeSync.StructCapturing(ids));
                    rows.Add("nope.static", "NOPE, static lambdas", () => NopeSync.StructStatic(ids));
                    break;
                case Families.StructEqMixed:
                    rows.Add("nope.capturing", "NOPE, capturing lambdas", () => NopeSync.StructEqCapturing(ids));
                    rows.Add("nope.static", "NOPE, static lambdas", () => NopeSync.StructEqStatic(ids));
                    break;
                case Families.Maybe:
                    rows.Add("nope.capturing", "NOPE, capturing lambdas", () => NopeSync.LookupCapturing(ids));
                    rows.Add("nope.static", "NOPE, static lambdas", () => NopeSync.LookupStatic(ids));
                    break;
                case Families.AsyncCompleted:
                case Families.AsyncSuspended:
                    var pending = family == Families.AsyncSuspended;
                    rows.Add("unitask.nope.capturing", "NOPE on UniTask, capturing lambdas", () => Drive.UniTask(NopeAsync.Capturing, ids, pending));
                    rows.Add("unitask.nope.static", "NOPE on UniTask, static lambdas", () => Drive.UniTask(NopeAsync.Static, ids, pending));
#if H2H_AWAITABLE
                    rows.Add("awaitable.nope.capturing", "NOPE on Awaitable, capturing lambdas", () => Drive.Awaitable(NopeAwaitable.Capturing, ids, pending));
                    rows.Add("awaitable.nope.static", "NOPE on Awaitable, static lambdas", () => Drive.Awaitable(NopeAwaitable.Static, ids, pending));
#endif
                    break;
                default:
                    throw new InvalidOperationException("no NOPE rows for " + family);
            }
        }
    }

    public static class NopeSync
    {
        // ---- E = GameError (enum)

        private static Result<Item, GameError> FindItem(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, GameError>.Success(item)
                : Result<Item, GameError>.Failure(GameError.ItemNotFound);
        }

        private static Result<Receipt, GameError> Reserve(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result<Receipt, GameError>.Failure(GameError.InventoryFull);
            return Result<Receipt, GameError>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        public static int EnumCapturing(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                var player = w.Player;
                sum += FindItem(w, ids[i])
                    .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
                    .Ensure(item => item.Price <= player.Gold, GameError.InsufficientGold)
                    .Bind(item => Reserve(w, item))
                    .Map(r => r.Paid + r.Slot)
                    .Match(v => v, e => -(int)e);
            }

            return sum;
        }

        public static int EnumStatic(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                sum += FindItem(w, ids[i])
                    .Ensure(static item => item.RequiredLevel <= Shop.World.Player.Level, GameError.LevelTooLow)
                    .Ensure(static item => item.Price <= Shop.World.Player.Gold, GameError.InsufficientGold)
                    .Bind(static item => Reserve(Shop.World, item))
                    .Map(static r => r.Paid + r.Slot)
                    .Match(static v => v, static e => -(int)e);
            }

            return sum;
        }

        // ---- E = string

        private static Result<Item, string> FindItemS(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, string>.Success(item)
                : Result<Item, string>.Failure(Messages.ItemNotFound);
        }

        private static Result<Receipt, string> ReserveS(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result<Receipt, string>.Failure(Messages.InventoryFull);
            return Result<Receipt, string>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        public static int StringCapturing(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                var player = w.Player;
                sum += FindItemS(w, ids[i])
                    .Ensure(item => item.RequiredLevel <= player.Level, Messages.LevelTooLow)
                    .Ensure(item => item.Price <= player.Gold, Messages.InsufficientGold)
                    .Bind(item => ReserveS(w, item))
                    .Map(r => r.Paid + r.Slot)
                    .Match(v => v, e => Fold.Error(e));
            }

            return sum;
        }

        public static int StringStatic(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                sum += FindItemS(w, ids[i])
                    .Ensure(static item => item.RequiredLevel <= Shop.World.Player.Level, Messages.LevelTooLow)
                    .Ensure(static item => item.Price <= Shop.World.Player.Gold, Messages.InsufficientGold)
                    .Bind(static item => ReserveS(Shop.World, item))
                    .Map(static r => r.Paid + r.Slot)
                    .Match(static v => v, static e => Fold.Error(e));
            }

            return sum;
        }

        // ---- E = ErrorInfo (a plain struct, no IEquatable)

        private static Result<Item, ErrorInfo> FindItemI(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, ErrorInfo>.Success(item)
                : Result<Item, ErrorInfo>.Failure(new ErrorInfo(GameError.ItemNotFound, id));
        }

        private static Result<Receipt, ErrorInfo> ReserveI(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result<Receipt, ErrorInfo>.Failure(new ErrorInfo(GameError.InventoryFull, item.Id));
            return Result<Receipt, ErrorInfo>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        public static int StructCapturing(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                var player = w.Player;
                var id = ids[i];
                sum += FindItemI(w, id)
                    .Ensure(item => item.RequiredLevel <= player.Level, new ErrorInfo(GameError.LevelTooLow, id))
                    .Ensure(item => item.Price <= player.Gold, new ErrorInfo(GameError.InsufficientGold, id))
                    .Bind(item => ReserveI(w, item))
                    .Map(r => r.Paid + r.Slot)
                    .Match(v => v, e => Fold.Error(e));
            }

            return sum;
        }

        public static int StructStatic(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                var id = ids[i];
                sum += FindItemI(w, id)
                    .Ensure(static item => item.RequiredLevel <= Shop.World.Player.Level, new ErrorInfo(GameError.LevelTooLow, id))
                    .Ensure(static item => item.Price <= Shop.World.Player.Gold, new ErrorInfo(GameError.InsufficientGold, id))
                    .Bind(static item => ReserveI(Shop.World, item))
                    .Map(static r => r.Paid + r.Slot)
                    .Match(static v => v, static e => Fold.Error(e));
            }

            return sum;
        }

        // ---- E = ErrorInfoEq (a struct with IEquatable)

        private static Result<Item, ErrorInfoEq> FindItemQ(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, ErrorInfoEq>.Success(item)
                : Result<Item, ErrorInfoEq>.Failure(new ErrorInfoEq(GameError.ItemNotFound, id));
        }

        private static Result<Receipt, ErrorInfoEq> ReserveQ(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result<Receipt, ErrorInfoEq>.Failure(new ErrorInfoEq(GameError.InventoryFull, item.Id));
            return Result<Receipt, ErrorInfoEq>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        public static int StructEqCapturing(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                var player = w.Player;
                var id = ids[i];
                sum += FindItemQ(w, id)
                    .Ensure(item => item.RequiredLevel <= player.Level, new ErrorInfoEq(GameError.LevelTooLow, id))
                    .Ensure(item => item.Price <= player.Gold, new ErrorInfoEq(GameError.InsufficientGold, id))
                    .Bind(item => ReserveQ(w, item))
                    .Map(r => r.Paid + r.Slot)
                    .Match(v => v, e => Fold.Error(e));
            }

            return sum;
        }

        public static int StructEqStatic(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                var id = ids[i];
                sum += FindItemQ(w, id)
                    .Ensure(static item => item.RequiredLevel <= Shop.World.Player.Level, new ErrorInfoEq(GameError.LevelTooLow, id))
                    .Ensure(static item => item.Price <= Shop.World.Player.Gold, new ErrorInfoEq(GameError.InsufficientGold, id))
                    .Bind(static item => ReserveQ(Shop.World, item))
                    .Map(static r => r.Paid + r.Slot)
                    .Match(static v => v, static e => Fold.Error(e));
            }

            return sum;
        }

        // ---- Maybe: find the item, keep it when it is cheap, take its price, default -1

        public static int LookupCapturing(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                var limit = World.CheapLimit; // a local the lambda captures, as code that reads a setting does
                sum += w.Items.TryFind(ids[i])
                    .Where(item => item.Price < limit)
                    .Map(item => item.Price)
                    .GetValueOrDefault(-1);
            }

            return sum;
        }

        public static int LookupStatic(int[] ids)
        {
            var w = Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                sum += w.Items.TryFind(ids[i])
                    .Where(static item => item.Price < World.CheapLimit)
                    .Map(static item => item.Price)
                    .GetValueOrDefault(-1);
            }

            return sum;
        }
    }

    public static class NopeAsync
    {
        public static readonly Func<int, UniTask<int>> Capturing = FlowCapturing;
        public static readonly Func<int, UniTask<int>> Static = FlowStatic;

        private static async UniTask<Result<Item, GameError>> LoadAsync(World w, int id)
        {
            if (Gates.Pending) await Gates.UniTask.Wait();
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, GameError>.Success(item)
                : Result<Item, GameError>.Failure(GameError.ItemNotFound);
        }

        private static async UniTask<Result<Receipt, GameError>> ReserveAsync(World w, Item item)
        {
            if (Gates.Pending) await Gates.UniTask.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result<Receipt, GameError>.Failure(GameError.InventoryFull);
            return Result<Receipt, GameError>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        private static UniTask<int> FlowCapturing(int id)
        {
            var w = Shop.World;
            var player = w.Player;
            return LoadAsync(w, id)
                .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
                .Bind(item => ReserveAsync(w, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        private static UniTask<int> FlowStatic(int id)
        {
            return LoadAsync(Shop.World, id)
                .Ensure(static item => item.RequiredLevel <= Shop.World.Player.Level, GameError.LevelTooLow)
                .Bind(static item => ReserveAsync(Shop.World, item))
                .Map(static r => r.Paid + r.Slot)
                .Match(static v => v, static e => -(int)e);
        }
    }
}
