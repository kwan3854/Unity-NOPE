// The asynchronous half of the head-to-head suite: the gates that make a leaf operation really suspend, the drivers
// that run a flow over a list of ids, and the hand-written twins of the async purchase on UniTask, Task and ValueTask.
// Compiled into both variants (the hand-written twins run in both processes). Those of Unity's Awaitable, which only
// the players compile, are in AsyncAwaitable.cs.
//
// A leaf operation (load the item, reserve the slot) is an async method. When Gates.Pending is false it completes
// synchronously (a cache hit); when it is true it awaits its gate, and the driver releases the gate on the same
// thread: two real suspensions for a purchase that reaches the inventory, one for a purchase that fails before it.
// The gates are a pooled AutoResetUniTaskCompletionSource (UniTask), a new TaskCompletionSource<bool> (Task; it
// allocates) and four reusable IValueTaskSource objects (ValueTask). Nothing waits for a player loop or another
// thread, so what is measured is the async machinery and the library, not scheduling latency.
//
// Two traps of positioning.md, section 8.2, are handled here:
// - trap 3: no driver blocks. After releasing the gates, a flow that has not completed fails the scenario
//   (FlowBlocked) instead of waiting on it, which in a Unity player would deadlock the main thread whose
//   SynchronizationContext the continuation was posted to. The Task and ValueTask drivers also remove the
//   SynchronizationContext while they run, so that continuations run inline: the best case for Task, and the page says
//   so ("How to read the tables").
// - trap 2 (UniTask returns its pooled runners from the player loop on IL2CPP) is the players' to handle: they slice
//   the calls across frames (Regression/Player/Runtime/FrameSliced.cs; headtohead.py players-run, #86 phase 2, #202).
//   On CoreCLR the runners return to the pool at once.
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Sources;
using Cysharp.Threading.Tasks;

namespace NOPE.HeadToHead
{
    /// <summary>The gates of the leaf operations, one per task type, and whether they are used.</summary>
    public static partial class Gates
    {
        /// <summary>True: every leaf operation suspends once; false: it completes synchronously.</summary>
        public static bool Pending;

        public static readonly UniTaskGate UniTask = new UniTaskGate();
        public static readonly TaskGate Task = new TaskGate();
        public static readonly ValueTaskGate ValueTask = new ValueTaskGate();
    }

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

    public sealed class TaskGate
    {
        private TaskCompletionSource<bool> _current;

        public Task Wait()
        {
            _current = new TaskCompletionSource<bool>(); // Task has no reusable completion source
            return _current.Task;
        }

        public bool Release()
        {
            var c = _current;
            if (c == null) return false;
            _current = null;
            c.TrySetResult(true);
            return true;
        }
    }

    /// <summary>A reusable, allocation-free ValueTask source: the best case for ValueTask leaf operations.</summary>
    public sealed class ValueTaskGate
    {
        private readonly Source[] _ring = { new Source(), new Source(), new Source(), new Source() };
        private int _next;
        private Source _current;

        public ValueTask Wait()
        {
            var s = _ring[_next++ & 3];
            s.Core.Reset();
            _current = s;
            return new ValueTask(s, s.Core.Version);
        }

        public bool Release()
        {
            var c = _current;
            if (c == null) return false;
            _current = null;
            c.Core.SetResult(true);
            return true;
        }

        private sealed class Source : IValueTaskSource
        {
            public ManualResetValueTaskSourceCore<bool> Core;

            public void GetResult(short token)
            {
                Core.GetResult(token);
            }

            public ValueTaskSourceStatus GetStatus(short token)
            {
                return Core.GetStatus(token);
            }

            public void OnCompleted(Action<object> continuation, object state, short token, ValueTaskSourceOnCompletedFlags flags)
            {
                Core.OnCompleted(continuation, state, token, flags);
            }
        }
    }

    /// <summary>
    /// Runs a flow once per id and returns the sum of its results. Every driver starts the shop over
    /// (<see cref="Shop.Begin"/>) and never blocks on a flow that has not completed.
    /// </summary>
    public static partial class Drive
    {
        public static int UniTask(Func<int, UniTask<int>> flow, int[] ids, bool pending)
        {
            Gates.Pending = pending;
            Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                var t = flow(ids[i]);
                while (Gates.UniTask.Release())
                {
                }

                if (!t.Status.IsCompleted()) throw FlowBlocked("UniTask");
                sum += t.GetAwaiter().GetResult();
            }

            return sum;
        }

        public static int Task(Func<int, Task<int>> flow, int[] ids, bool pending)
        {
            Gates.Pending = pending;
            Shop.Begin();
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                var sum = 0;
                for (var i = 0; i < ids.Length; i++)
                {
                    var t = flow(ids[i]);
                    while (Gates.Task.Release())
                    {
                    }

                    if (!t.IsCompleted) throw FlowBlocked("Task");
                    sum += t.GetAwaiter().GetResult();
                }

                return sum;
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        public static int ValueTask(Func<int, ValueTask<int>> flow, int[] ids, bool pending)
        {
            Gates.Pending = pending;
            Shop.Begin();
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                var sum = 0;
                for (var i = 0; i < ids.Length; i++)
                {
                    var t = flow(ids[i]);
                    while (Gates.ValueTask.Release())
                    {
                    }

                    if (!t.IsCompleted) throw FlowBlocked("ValueTask");
                    sum += t.GetAwaiter().GetResult();
                }

                return sum;
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        /// <summary>
        /// A flow that is still pending once every gate is released would need a wait. In a Unity player that wait would
        /// block the main thread, to which its continuation may be posted: a deadlock (positioning.md 8.2, trap 3). The
        /// scenario fails instead.
        /// </summary>
        public static InvalidOperationException FlowBlocked(string kind)
        {
            return new InvalidOperationException(
                "a " + kind + " flow did not complete after its gates were released; a driver never blocks on it, since a "
                + "blocked main thread deadlocks a continuation posted to it");
        }
    }

    /// <summary>The result of a hand-written leaf operation: a value, or an error code. No library.</summary>
    public readonly struct Outcome<T>
    {
        public readonly T Value;
        public readonly GameError Error;

        public Outcome(T value)
        {
            Value = value;
            Error = GameError.None;
        }

        public Outcome(GameError error)
        {
            Value = default;
            Error = error;
        }
    }

    /// <summary>
    /// The hand-written twins of the async purchase (load the item, check the level, reserve a slot, fold the receipt),
    /// once per task type: plain async methods and if/return, no result library. The UniTask one is the twin of #82's
    /// reference pipeline.
    /// </summary>
    public static partial class HandAsync
    {
        public static readonly Func<int, UniTask<int>> UniTaskFlow = FlowUniTask;
        public static readonly Func<int, Task<int>> TaskFlow = FlowTask;
        public static readonly Func<int, ValueTask<int>> ValueTaskFlow = FlowValueTask;

        // ---- UniTask

        private static async UniTask<Outcome<Item>> LoadUniTask(World w, int id)
        {
            if (Gates.Pending) await Gates.UniTask.Wait();
            return w.Items.TryGetValue(id, out var item) ? new Outcome<Item>(item) : new Outcome<Item>(GameError.ItemNotFound);
        }

        private static async UniTask<Outcome<Receipt>> ReserveUniTask(World w, Item item)
        {
            if (Gates.Pending) await Gates.UniTask.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return new Outcome<Receipt>(GameError.InventoryFull);
            return new Outcome<Receipt>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        private static async UniTask<int> FlowUniTask(int id)
        {
            var w = Shop.World;
            var loaded = await LoadUniTask(w, id);
            if (loaded.Error != GameError.None) return -(int)loaded.Error;
            var item = loaded.Value;
            if (item.RequiredLevel > w.Player.Level) return -(int)GameError.LevelTooLow;
            var reserved = await ReserveUniTask(w, item);
            if (reserved.Error != GameError.None) return -(int)reserved.Error;
            return reserved.Value.Paid + reserved.Value.Slot;
        }

        // ---- Task

        private static async Task<Outcome<Item>> LoadTask(World w, int id)
        {
            if (Gates.Pending) await Gates.Task.Wait();
            return w.Items.TryGetValue(id, out var item) ? new Outcome<Item>(item) : new Outcome<Item>(GameError.ItemNotFound);
        }

        private static async Task<Outcome<Receipt>> ReserveTask(World w, Item item)
        {
            if (Gates.Pending) await Gates.Task.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return new Outcome<Receipt>(GameError.InventoryFull);
            return new Outcome<Receipt>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        private static async Task<int> FlowTask(int id)
        {
            var w = Shop.World;
            var loaded = await LoadTask(w, id);
            if (loaded.Error != GameError.None) return -(int)loaded.Error;
            var item = loaded.Value;
            if (item.RequiredLevel > w.Player.Level) return -(int)GameError.LevelTooLow;
            var reserved = await ReserveTask(w, item);
            if (reserved.Error != GameError.None) return -(int)reserved.Error;
            return reserved.Value.Paid + reserved.Value.Slot;
        }

        // ---- ValueTask

        private static async ValueTask<Outcome<Item>> LoadValueTask(World w, int id)
        {
            if (Gates.Pending) await Gates.ValueTask.Wait();
            return w.Items.TryGetValue(id, out var item) ? new Outcome<Item>(item) : new Outcome<Item>(GameError.ItemNotFound);
        }

        private static async ValueTask<Outcome<Receipt>> ReserveValueTask(World w, Item item)
        {
            if (Gates.Pending) await Gates.ValueTask.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return new Outcome<Receipt>(GameError.InventoryFull);
            return new Outcome<Receipt>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        private static async ValueTask<int> FlowValueTask(int id)
        {
            var w = Shop.World;
            var loaded = await LoadValueTask(w, id);
            if (loaded.Error != GameError.None) return -(int)loaded.Error;
            var item = loaded.Value;
            if (item.RequiredLevel > w.Player.Level) return -(int)GameError.LevelTooLow;
            var reserved = await ReserveValueTask(w, item);
            if (reserved.Error != GameError.None) return -(int)reserved.Error;
            return reserved.Value.Paid + reserved.Value.Slot;
        }
    }
}
