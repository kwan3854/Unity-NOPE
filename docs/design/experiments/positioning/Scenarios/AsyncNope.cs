// Async pipeline on UniTask: NOPE 1.4.1, a hand-written baseline, and the fast-path prototypes.
// Leaf operations are real async methods. With Pending == false they complete synchronously
// (cache hit); with Pending == true each one suspends once and is resumed by the driver.
#if BENCH_NOPE
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace PositioningBench
{
    public sealed class UniTaskGate
    {
        private AutoResetUniTaskCompletionSource _current;

        public UniTask Wait()
        {
            _current = AutoResetUniTaskCompletionSource.Create(); // pooled by UniTask
            return _current.Task;
        }

        public bool Release()
        {
            var c = _current;
            if (c == null) return false;
            _current = null;
            c.TrySetResult();
            return true;
        }
    }

    public static class AsyncNope
    {
        public static bool Pending;
        public static readonly UniTaskGate Gate = new UniTaskGate();

        private static async UniTask<Result<Item, GameError>> LoadAsync(World w, int id)
        {
            if (Pending) await Gate.Wait();
            return w.Items.TryGetValue(id, out var item)
                ? Result<Item, GameError>.Success(item)
                : Result<Item, GameError>.Failure(GameError.ItemNotFound);
        }

        private static async UniTask<Result<Receipt, GameError>> ReserveAsync(World w, Item item)
        {
            if (Pending) await Gate.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity)
                return Result<Receipt, GameError>.Failure(GameError.InventoryFull);
            return Result<Receipt, GameError>.Success(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        /// <summary>Hand-written async method over the same leaf operations.</summary>
        public static async UniTask<int> Flow_Baseline(int id)
        {
            var w = Session.World;
            var loaded = await LoadAsync(w, id);
            if (loaded.IsFailure) return -(int)loaded.Error;
            var item = loaded.Value;
            if (item.RequiredLevel > w.Player.Level) return -(int)GameError.LevelTooLow;
            var reserved = await ReserveAsync(w, item);
            if (reserved.IsFailure) return -(int)reserved.Error;
            var r = reserved.Value;
            return r.Paid + r.Slot;
        }

        /// <summary>NOPE 1.4.1 as shipped.</summary>
        public static UniTask<int> Flow_Nope(int id)
        {
            return LoadAsync(Session.World, id)
                .Ensure(item => item.RequiredLevel <= Session.World.Player.Level, GameError.LevelTooLow)
                .Bind(item => ReserveAsync(Session.World, item))
                .Map(r => r.Paid + r.Slot)
                .Match(v => v, e => -(int)e);
        }

#if BENCH_PROTO
        /// <summary>Prototype: the same chain with synchronous fast paths.</summary>
        public static UniTask<int> Flow_NopeFastPath(int id)
        {
            return LoadAsync(Session.World, id)
                .EnsureFast(item => item.RequiredLevel <= Session.World.Player.Level, GameError.LevelTooLow)
                .BindFast(item => ReserveAsync(Session.World, item))
                .MapFast(r => r.Paid + r.Slot)
                .MatchFast(v => v, e => -(int)e);
        }

        /// <summary>The same without the exception guard (see NopeFastPathUnguarded): an upper bound, not a candidate.</summary>
        public static UniTask<int> Flow_NopeFastPathUnguarded(int id)
        {
            return LoadAsync(Session.World, id)
                .EnsureFastUnguarded(item => item.RequiredLevel <= Session.World.Player.Level, GameError.LevelTooLow)
                .BindFastUnguarded(item => ReserveAsync(Session.World, item))
                .MapFastUnguarded(r => r.Paid + r.Slot)
                .MatchFastUnguarded(v => v, e => -(int)e);
        }

        /// <summary>
        /// Does a callback that throws on an already-completed source fault the returned task (true), or does
        /// the exception escape from the operator call (false)? Run once per report by the harnesses.
        /// </summary>
        public static string ExceptionContractCheck()
        {
            return "NOPE 1.4.1: " + Observe(() => UniTask.FromResult(Result<int, GameError>.Success(1)).Map(Throw))
                   + "; fast-path prototype: " + Observe(() => UniTask.FromResult(Result<int, GameError>.Success(1)).MapFast(Throw))
                   + "; prototype without the guard: " + Observe(() => UniTask.FromResult(Result<int, GameError>.Success(1)).MapFastUnguarded(Throw));
        }

        private static int Throw(int v) => throw new System.InvalidOperationException("callback failed");

        private static string Observe(System.Func<UniTask<Result<int, GameError>>> call)
        {
            UniTask<Result<int, GameError>> task;
            try { task = call(); }
            catch (System.InvalidOperationException) { return "thrown by the operator call"; }
            try { task.GetAwaiter().GetResult(); }
            catch (System.InvalidOperationException) { return "observed when the task is awaited"; }
            return "lost";
        }
#endif

        public static long Drive(System.Func<int, UniTask<int>> flow, int[] ids, int n)
        {
            long sum = 0;
            int len = ids.Length;
            for (int i = 0; i < n; i++)
            {
                var t = flow(ids[i % len]);
                while (Gate.Release()) { }
                sum += t.GetAwaiter().GetResult();
            }
            return sum;
        }
    }
}
#endif
