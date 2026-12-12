// CSharpFunctionalExtensions' rows of the head-to-head suite, the same flows with the same lambdas, in CFE's idiomatic
// style (Variants/H2HCfe; the version is pinned in ../../Directory.Packages.props). Every family twice: capturing and
// static lambdas. CFE 3.7.0 has state ("TContext") overloads for Result.Map, MapError, MapIf and three Maybe methods
// only; Ensure and Bind, the steps that need context in the purchase, have none, so the capturing rows capture as code
// written with CFE would.
//
// CFE ships its ValueTask extensions only in its net6.0 and net8.0 assets (#if NET5_0_OR_GREATER in its sources). The
// ValueTask rows exist where the variant is compiled against such an asset (H2H_CFE_VALUETASK: the net8.0 build, which
// the CoreCLR host loads, and later the Unity 7 players); Unity 6 loads the netstandard2.0 asset, which has none.
using System;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;
using NOPE.Regression.Harness;
#if H2H_CFE_VALUETASK
using CSharpFunctionalExtensions.ValueTasks;
#endif

[assembly: ScenarioCatalogue(typeof(NOPE.HeadToHead.CfeCatalogue))]

namespace NOPE.HeadToHead
{
    public sealed class CfeCatalogue : IScenarioCatalogue, ILibraryRows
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
                    rows.Add("cfe.capturing", "CFE, capturing lambdas", () => CfeSync.EnumCapturing(ids));
                    rows.Add("cfe.static", "CFE, static lambdas", () => CfeSync.EnumStatic(ids));
                    break;
                case Families.StringMixed:
                    rows.Add("cfe.capturing", "CFE Result<T>, capturing lambdas", () => CfeSync.StringCapturing(ids));
                    rows.Add("cfe.static", "CFE Result<T>, static lambdas", () => CfeSync.StringStatic(ids));
                    break;
                case Families.StructMixed:
                    rows.Add("cfe.capturing", "CFE, capturing lambdas", () => CfeSync.StructCapturing(ids));
                    rows.Add("cfe.static", "CFE, static lambdas", () => CfeSync.StructStatic(ids));
                    break;
                case Families.StructEqMixed:
                    rows.Add("cfe.capturing", "CFE, capturing lambdas", () => CfeSync.StructEqCapturing(ids));
                    rows.Add("cfe.static", "CFE, static lambdas", () => CfeSync.StructEqStatic(ids));
                    break;
                case Families.Maybe:
                    rows.Add("cfe.capturing", "CFE, capturing lambdas", () => CfeSync.LookupCapturing(ids));
                    rows.Add("cfe.static", "CFE, static lambdas", () => CfeSync.LookupStatic(ids));
                    break;
                case Families.AsyncCompleted:
                case Families.AsyncSuspended:
                    var pending = family == Families.AsyncSuspended;
                    rows.Add("task.cfe.capturing", "CFE on Task, capturing lambdas", () => Drive.Task(CfeTask.Capturing, ids, pending));
                    rows.Add("task.cfe.static", "CFE on Task, static lambdas", () => Drive.Task(CfeTask.Static, ids, pending));
#if H2H_CFE_VALUETASK
                    rows.Add("valuetask.cfe.capturing", "CFE on ValueTask, capturing lambdas", () => Drive.ValueTask(CfeValueTask.Capturing, ids, pending));
                    rows.Add("valuetask.cfe.static", "CFE on ValueTask, static lambdas", () => Drive.ValueTask(CfeValueTask.Static, ids, pending));
#endif
                    break;
                default:
                    throw new InvalidOperationException("no CFE rows for " + family);
            }
        }
    }

    public static class CfeSync
    {
        // ---- E = GameError (enum)

        private static Result<Item, GameError> FindItem(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result.Success<Item, GameError>(item)
                : Result.Failure<Item, GameError>(GameError.ItemNotFound);
        }

        private static Result<Receipt, GameError> Reserve(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result.Failure<Receipt, GameError>(GameError.InventoryFull);
            return Result.Success<Receipt, GameError>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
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

        // ---- E = string: CFE's idiomatic Result<T>

        private static Result<Item> FindItemS(World w, int id)
        {
            return w.Items.TryGetValue(id, out var item)
                ? Result.Success(item)
                : Result.Failure<Item>(Messages.ItemNotFound);
        }

        private static Result<Receipt> ReserveS(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result.Failure<Receipt>(Messages.InventoryFull);
            return Result.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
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
                ? Result.Success<Item, ErrorInfo>(item)
                : Result.Failure<Item, ErrorInfo>(new ErrorInfo(GameError.ItemNotFound, id));
        }

        private static Result<Receipt, ErrorInfo> ReserveI(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result.Failure<Receipt, ErrorInfo>(new ErrorInfo(GameError.InventoryFull, item.Id));
            return Result.Success<Receipt, ErrorInfo>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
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
                ? Result.Success<Item, ErrorInfoEq>(item)
                : Result.Failure<Item, ErrorInfoEq>(new ErrorInfoEq(GameError.ItemNotFound, id));
        }

        private static Result<Receipt, ErrorInfoEq> ReserveQ(World w, Item item)
        {
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result.Failure<Receipt, ErrorInfoEq>(new ErrorInfoEq(GameError.InventoryFull, item.Id));
            return Result.Success<Receipt, ErrorInfoEq>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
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
        //
        // CFE also has a fused GetValueOrDefault(selector, defaultValue), which would skip the Maybe<int> that Map builds.
        // The rows keep Map(...).GetValueOrDefault(-1), the four steps of the flow, so that both libraries run the same
        // operators (NOPE has no fused overload).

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

    /// <summary>The async purchase on Task: the only async shape CFE offers to Unity 6's Mono and IL2CPP.</summary>
    public static class CfeTask
    {
        public static readonly Func<int, Task<int>> Capturing = FlowCapturing;
        public static readonly Func<int, Task<int>> Static = FlowStatic;

        private static async Task<Result<Item, GameError>> LoadAsync(World w, int id)
        {
            if (Gates.Pending) await Gates.Task.Wait();
            return w.Items.TryGetValue(id, out var item)
                ? Result.Success<Item, GameError>(item)
                : Result.Failure<Item, GameError>(GameError.ItemNotFound);
        }

        private static async Task<Result<Receipt, GameError>> ReserveAsync(World w, Item item)
        {
            if (Gates.Pending) await Gates.Task.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result.Failure<Receipt, GameError>(GameError.InventoryFull);
            return Result.Success<Receipt, GameError>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        private static Task<int> FlowCapturing(int id)
        {
            var w = Shop.World;
            var player = w.Player;
            return LoadAsync(w, id)
                .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
                .Bind(item => ReserveAsync(w, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        private static Task<int> FlowStatic(int id)
        {
            return LoadAsync(Shop.World, id)
                .Ensure(static item => item.RequiredLevel <= Shop.World.Player.Level, GameError.LevelTooLow)
                .Bind(static item => ReserveAsync(Shop.World, item))
                .Map(static r => r.Paid + r.Slot)
                .Match(static v => v, static e => -(int)e);
        }
    }

#if H2H_CFE_VALUETASK
    /// <summary>The async purchase on ValueTask, where the runtime loads CFE's net8.0 asset.</summary>
    public static class CfeValueTask
    {
        public static readonly Func<int, ValueTask<int>> Capturing = FlowCapturing;
        public static readonly Func<int, ValueTask<int>> Static = FlowStatic;

        private static async ValueTask<Result<Item, GameError>> LoadAsync(World w, int id)
        {
            if (Gates.Pending) await Gates.ValueTask.Wait();
            return w.Items.TryGetValue(id, out var item)
                ? Result.Success<Item, GameError>(item)
                : Result.Failure<Item, GameError>(GameError.ItemNotFound);
        }

        private static async ValueTask<Result<Receipt, GameError>> ReserveAsync(World w, Item item)
        {
            if (Gates.Pending) await Gates.ValueTask.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return Result.Failure<Receipt, GameError>(GameError.InventoryFull);
            return Result.Success<Receipt, GameError>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        private static ValueTask<int> FlowCapturing(int id)
        {
            var w = Shop.World;
            var player = w.Player;
            return LoadAsync(w, id)
                .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
                .Bind(item => ReserveAsync(w, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

        private static ValueTask<int> FlowStatic(int id)
        {
            return LoadAsync(Shop.World, id)
                .Ensure(static item => item.RequiredLevel <= Shop.World.Player.Level, GameError.LevelTooLow)
                .Bind(static item => ReserveAsync(Shop.World, item))
                .Map(static r => r.Paid + r.Slot)
                .Match(static v => v, static e => -(int)e);
        }
    }
#endif
}
