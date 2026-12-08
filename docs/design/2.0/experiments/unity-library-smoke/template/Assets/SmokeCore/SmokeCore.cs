// Shared pieces of the Unity library smoke test. No UnityEngine dependency, so the same files also compile
// in the desktop reference run (console/), which uses this code unchanged.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Smoke
{
    /// <summary>A small user-defined error struct, used wherever a library accepts a typed error.</summary>
    public readonly struct ErrCode : IEquatable<ErrCode>
    {
        public readonly int Code;
        public readonly string Message;
        public ErrCode(int code, string message) { Code = code; Message = message; }
        public bool Equals(ErrCode other) => Code == other.Code && Message == other.Message;
        public override bool Equals(object obj) => obj is ErrCode o && Equals(o);
        public override int GetHashCode() => Code;
        public override string ToString() => "E" + Code + ":" + Message;
    }

    public sealed class SmokeStep
    {
        public readonly string Name;
        public readonly Func<string> Sync;
        public readonly Func<Task<string>> Async;
        public readonly string NotApplicable;

        private SmokeStep(string name, Func<string> sync, Func<Task<string>> async, string na)
        {
            Name = name; Sync = sync; Async = async; NotApplicable = na;
        }

        public static SmokeStep S(string name, Func<string> body) => new SmokeStep(name, body, null, null);
        public static SmokeStep A(string name, Func<Task<string>> body) => new SmokeStep(name, null, body, null);
        public static SmokeStep NA(string name, string why) => new SmokeStep(name, null, null, why);
    }

    /// <summary>One per library. Steps() must not touch library types itself: the step bodies do.</summary>
    public abstract class LibrarySmoke
    {
        public abstract string Name { get; }
        public abstract IEnumerable<SmokeStep> Steps();
    }

    public static class SmokeRegistry
    {
        public static readonly List<LibrarySmoke> All = new List<LibrarySmoke>();
        public static void Add(LibrarySmoke s) { lock (All) All.Add(s); }
    }

    public sealed class SmokeAssertException : Exception
    {
        public SmokeAssertException(string m) : base(m) { }
    }

    public static class Check
    {
        public static string Eq<T>(T actual, T expected, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(actual, expected))
                throw new SmokeAssertException(what + ": expected <" + expected + "> but got <" + actual + ">");
            return what + "=" + actual;
        }
    }

    /// <summary>
    /// Awaits that really suspend. NextFrame() completes from the driver's next tick (a Unity frame in the player,
    /// a loop iteration in the console), so every async chain crosses at least one real continuation.
    /// </summary>
    public static class Gate
    {
        private static readonly List<TaskCompletionSource<bool>> Pending = new List<TaskCompletionSource<bool>>();

        public static Task NextFrame(CancellationToken ct = default)
        {
            var tcs = new TaskCompletionSource<bool>();
            if (ct.CanBeCanceled)
                ct.Register(() => tcs.TrySetCanceled(ct));
            lock (Pending) Pending.Add(tcs);
            return tcs.Task;
        }

        public static async Task<T> Later<T>(T value, CancellationToken ct = default)
        {
            await NextFrame(ct);
            return value;
        }

        /// <summary>Called once per frame by the driver.</summary>
        public static void Tick()
        {
            TaskCompletionSource<bool>[] now;
            lock (Pending) { now = Pending.ToArray(); Pending.Clear(); }
            foreach (var t in now) t.TrySetResult(true);
        }

        /// <summary>
        /// Starts a chain with a fresh token, cancels the token while the chain is suspended at its first
        /// NextFrame(ct), and reports how the chain ended: canceled, or completed with some value.
        /// </summary>
        public static Task<string> CancelWhileSuspended<T>(Func<CancellationToken, Task<T>> chain, Func<T, string> show)
        {
            var cts = new CancellationTokenSource();
            Task<T> t = chain(cts.Token);
            cts.Cancel();
            return Describe.Outcome(t, show);
        }
    }

    public static class Describe
    {
        public static string Exception(Exception e)
        {
            var parts = new List<string>();
            for (var x = e; x != null; x = x.InnerException)
            {
                if (x is AggregateException ae && ae.InnerExceptions.Count == 1)
                {
                    parts.Add(x.GetType().FullName);
                    continue;
                }
                parts.Add(x.GetType().FullName + ": " + OneLine(x.Message));
            }
            return string.Join(" --> ", parts);
        }

        public static string OneLine(string s) => (s ?? "").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");

        /// <summary>How a finished task ended, for the cancellation step.</summary>
        public static async Task<string> Outcome<T>(Task<T> t, Func<T, string> onValue)
        {
            try
            {
                var v = await t;
                return "completed: " + onValue(v);
            }
            catch (OperationCanceledException e)
            {
                return "canceled (" + e.GetType().Name + " propagated)";
            }
        }
    }
}
