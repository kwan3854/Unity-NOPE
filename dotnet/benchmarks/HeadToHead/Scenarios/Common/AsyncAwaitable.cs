// The async purchase on Unity's Awaitable (#86 phase 2b): its gate, its driver and its hand-written twin, beside those
// of UniTask, Task and ValueTask in Async.cs. Awaitable is UnityEngine's, so this file compiles only in the Unity players
// (H2H_AWAITABLE, which tools/headtohead.py players-setup sets through H2HPlayer in Variants/HeadToHead.targets); the
// CoreCLR host, its runs and Tests/ never have these rows, and catalogue.json marks them with that define.
//
// How an Awaitable resumes decides what these rows measure (UnityEngine.CoreModule of the 6000.0.85f2 players):
// - The gate is a ring of four AwaitableCompletionSource objects, reset before each wait. An Awaitable taken from a
//   completion source has no thread affinity, so SetResult runs its continuation inline, on the releasing thread, as
//   the UniTask and ValueTask gates do. Reset takes an Awaitable from Unity's pool, and awaiting it returns it.
// - An `async Awaitable` method started on the main thread resumes its caller inline when it completes on the main
//   thread (Awaitable.RunOrScheduleContinuation compares managed thread ids); on another thread it would post to the
//   main thread instead. The players run every row on the main thread and the driver releases the gates there, so a
//   flow completes before the driver reads it, as with the other task types; a flow that did not fails the row
//   (Drive.FlowBlocked), it is never waited for.
#if H2H_AWAITABLE
using System;
using UnityEngine;

namespace NOPE.HeadToHead
{
    public static partial class Gates
    {
        public static readonly AwaitableGate Awaitable = new AwaitableGate();
    }

    /// <summary>A reusable Awaitable gate: four completion sources in turn, so that none is reset while awaited.</summary>
    public sealed class AwaitableGate
    {
        private readonly AwaitableCompletionSource[] _ring =
        {
            new AwaitableCompletionSource(), new AwaitableCompletionSource(), new AwaitableCompletionSource(),
            new AwaitableCompletionSource(),
        };

        private int _next;
        private AwaitableCompletionSource _current;

        public Awaitable Wait()
        {
            var s = _ring[_next++ & 3];
            s.Reset();
            _current = s;
            return s.Awaitable;
        }

        public bool Release()
        {
            var c = _current;
            if (c == null) return false;
            _current = null;
            c.SetResult();
            return true;
        }
    }

    public static partial class Drive
    {
        public static int Awaitable(Func<int, Awaitable<int>> flow, int[] ids, bool pending)
        {
            Gates.Pending = pending;
            Shop.Begin();
            var sum = 0;
            for (var i = 0; i < ids.Length; i++)
            {
                var awaiter = flow(ids[i]).GetAwaiter();
                while (Gates.Awaitable.Release())
                {
                }

                if (!awaiter.IsCompleted) throw FlowBlocked("Awaitable");
                sum += awaiter.GetResult();
            }

            return sum;
        }
    }

    public static partial class HandAsync
    {
        public static readonly Func<int, Awaitable<int>> AwaitableFlow = FlowAwaitable;

        private static async Awaitable<Outcome<Item>> LoadAwaitable(World w, int id)
        {
            if (Gates.Pending) await Gates.Awaitable.Wait();
            return w.Items.TryGetValue(id, out var item) ? new Outcome<Item>(item) : new Outcome<Item>(GameError.ItemNotFound);
        }

        private static async Awaitable<Outcome<Receipt>> ReserveAwaitable(World w, Item item)
        {
            if (Gates.Pending) await Gates.Awaitable.Wait();
            var p = w.Player;
            if (p.Load + item.Weight > p.Capacity) return new Outcome<Receipt>(GameError.InventoryFull);
            return new Outcome<Receipt>(new Receipt(item.Id, item.Price, w.NextSlot++ & 63));
        }

        private static async Awaitable<int> FlowAwaitable(int id)
        {
            var w = Shop.World;
            var loaded = await LoadAwaitable(w, id);
            if (loaded.Error != GameError.None) return -(int)loaded.Error;
            var item = loaded.Value;
            if (item.RequiredLevel > w.Player.Level) return -(int)GameError.LevelTooLow;
            var reserved = await ReserveAwaitable(w, item);
            if (reserved.Error != GameError.None) return -(int)reserved.Error;
            return reserved.Value.Paid + reserved.Value.Slot;
        }
    }
}
#endif
