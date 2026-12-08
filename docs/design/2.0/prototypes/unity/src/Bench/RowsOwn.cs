// Rows written with the prototype's own types (directions "Guard" and "Railway").
// One operation is a three-step pipeline: Parse (x + 1) -> Validate (fails when the value is negative, else + 1) ->
// Compute (+ 1). Success rows feed x in 0..1023, failure rows feed -2 - x, so every lambda is non-capturing.
// Every step is [NoInlining]: the cost of passing a Result across a call is what is being measured.
#pragma warning disable CS1998 // the "completed synchronously" rows contain async methods without await on purpose
using System;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;
using NOPE;
using NOPE.Railway;
using UnityEngine;

namespace ProtoBench
{
    public enum Code : byte { None = 0, NotNumber = 1, OutOfRange = 2 }

    public static class Marks
    {
        public const int Fail = 100000; // a failure adds Fail + 2 (ErrorKind.Invalid == Code.OutOfRange == 2)
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int In(int i, bool fail) => fail ? -2 - (i & 1023) : i & 1023;
    }

    public static class OwnSync
    {
        // ---- Result<int, Error> ----
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Error> Parse(int x)
        {
            if (x == int.MinValue) return Error.New("parse.not_a_number", null, ErrorKind.Invalid);
            return x + 1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Error> Validate(int v)
        {
            if (v < 0) return Error.New("level.out_of_range", null, ErrorKind.Invalid);
            return v + 1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Error> Compute(int v) => v + 1;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Error> Guard(int x)
        {
            if (!Parse(x).TryGetValue(out int a, out Error e)) return e;
            if (!Validate(a).TryGetValue(out int b, out e)) return e;
            if (!Compute(b).TryGetValue(out int c, out e)) return e;
            return c;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Error> Fluent(int x)
            => Parse(x).Bind(static a => Validate(a)).Bind(static b => Compute(b));

        public static long RunGuard(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
                s += Guard(Marks.In(i, fail)).TryGetValue(out int v, out Error e) ? v : Marks.Fail + (int)e.Kind;
            return s;
        }

        public static long RunFluent(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
                s += Fluent(Marks.In(i, fail)).TryGetValue(out int v, out Error e) ? v : Marks.Fail + (int)e.Kind;
            return s;
        }

        // ---- Result<int, Code>: the same guard with a 1-byte enum error, to price the 40-byte Error struct ----
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Code> ParseC(int x)
        {
            if (x == int.MinValue) return Code.NotNumber;
            return x + 1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Code> ValidateC(int v)
        {
            if (v < 0) return Code.OutOfRange;
            return v + 1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Code> ComputeC(int v) => v + 1;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Code> GuardC(int x)
        {
            if (!ParseC(x).TryGetValue(out int a, out Code e)) return e;
            if (!ValidateC(a).TryGetValue(out int b, out e)) return e;
            if (!ComputeC(b).TryGetValue(out int c, out e)) return e;
            return c;
        }

        public static long RunGuardC(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
                s += GuardC(Marks.In(i, fail)).TryGetValue(out int v, out Code e) ? v : Marks.Fail + (int)e;
            return s;
        }

        // ---- Error on its own ----
        public static long RunErrorNew(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
                s += Make(i).Line & 1;
            return s;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Error Make(int i) => Error.New("save.corrupt", null, (i & 1) == 0 ? ErrorKind.Corrupt : ErrorKind.Invalid);

        public static long RunErrorWithContext(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
                s += Make(i).WithContext("loading slot").Line & 1;
            return s;
        }
    }

    public static class OwnUniTask
    {
        public static readonly Gate Gate = new Gate();
        public static int Bonus; // always 0; read at run time so that the state-passing and capturing rows carry real state

        public static async UniTask<Result<int, Error>> Parse(int x)
        {
            if (x == int.MinValue) return Error.New("parse.not_a_number", null, ErrorKind.Invalid);
            return x + 1;
        }

        public static async UniTask<Result<int, Error>> ParseSuspending(int x)
        {
            int released = await Gate.Wait();
            return released + 1;
        }

        public static async UniTask<Result<int, Error>> Validate(int v)
        {
            if (v < 0) return Error.New("level.out_of_range", null, ErrorKind.Invalid);
            return v + 1;
        }

        public static async UniTask<Result<int, Error>> Compute(int v) => v + 1;

        // ---- Guard: plain awaits, one line per step ----
        public static async UniTask<Result<int, Error>> Guard(int x, bool suspend)
        {
            if (!(await (suspend ? ParseSuspending(x) : Parse(x))).TryGetValue(out int a, out Error e)) return e;
            if (!(await Validate(a)).TryGetValue(out int b, out e)) return e;
            if (!(await Compute(b)).TryGetValue(out int c, out e)) return e;
            return c;
        }

        // ---- Railway: the same pipeline as a fluent chain ----
        public static UniTask<Result<int, Error>> Fluent(int x, bool suspend)
            => (suspend ? ParseSuspending(x) : Parse(x))
                .Bind(static a => Validate(a))
                .Bind(static b => Compute(b));

        public static UniTask<Result<int, Error>> FluentState(int x)
            => Parse(x)
                .Bind(Bonus, static (bonus, a) => Validate(a + bonus))
                .Bind(Bonus, static (bonus, b) => Compute(b + bonus));

        public static UniTask<Result<int, Error>> FluentCapture(int x)
        {
            int bonus = Bonus;
            return Parse(x)
                .Bind(a => Validate(a + bonus))
                .Bind(b => Compute(b + bonus));
        }

        public delegate UniTask<Result<int, Error>> Pipeline(int x);

        public static long Run(int n, bool fail, Pipeline pipeline)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                Result<int, Error> r = pipeline(Marks.In(i, fail)).GetAwaiter().GetResult();
                s += r.TryGetValue(out int v, out Error e) ? v : Marks.Fail + (int)e.Kind;
            }
            return s;
        }

        /// <summary>Starts the chain, lets it suspend once at the bottom, resumes it, reads the result.</summary>
        public static long RunSuspended(int n, bool fluent)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                int x = i & 1023;
                UniTask<Result<int, Error>> t = fluent ? Fluent(x, true) : Guard(x, true);
                Gate.Release(x);
                Result<int, Error> r = t.GetAwaiter().GetResult();
                s += r.TryGetValue(out int v, out Error e) ? v : Marks.Fail + (int)e.Kind;
            }
            return s;
        }
    }

    public static class OwnAwaitable
    {
        public static async Awaitable<Result<int, Error>> Parse(int x)
        {
            if (x == int.MinValue) return Error.New("parse.not_a_number", null, ErrorKind.Invalid);
            return x + 1;
        }

        public static async Awaitable<Result<int, Error>> Validate(int v)
        {
            if (v < 0) return Error.New("level.out_of_range", null, ErrorKind.Invalid);
            return v + 1;
        }

        public static async Awaitable<Result<int, Error>> Compute(int v) => v + 1;

        public static async Awaitable<Result<int, Error>> Guard(int x)
        {
            if (!(await Parse(x)).TryGetValue(out int a, out Error e)) return e;
            if (!(await Validate(a)).TryGetValue(out int b, out e)) return e;
            if (!(await Compute(b)).TryGetValue(out int c, out e)) return e;
            return c;
        }

        public static long Run(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                Result<int, Error> r = Guard(Marks.In(i, fail)).GetAwaiter().GetResult();
                s += r.TryGetValue(out int v, out Error e) ? v : Marks.Fail + (int)e.Kind;
            }
            return s;
        }
    }

    /// <summary>A reusable source that really suspends (copied from ../../experiments/exception-cost/src/Bench/UniTaskRows.cs).</summary>
    public sealed class Gate : IUniTaskSource<int>
    {
        private UniTaskCompletionSourceCore<int> _core;
        private bool _pending;

        public UniTask<int> Wait()
        {
            _core.Reset();
            _pending = true;
            return new UniTask<int>(this, _core.Version);
        }

        public void Release(int value)
        {
            if (!_pending) return;
            _pending = false;
            _core.TrySetResult(value);
        }

        public int GetResult(short token) => _core.GetResult(token);
        void IUniTaskSource.GetResult(short token) => _core.GetResult(token);
        public UniTaskStatus GetStatus(short token) => _core.GetStatus(token);
        public UniTaskStatus UnsafeGetStatus() => _core.UnsafeGetStatus();
        public void OnCompleted(Action<object> continuation, object state, short token) => _core.OnCompleted(continuation, state, token);
    }
}
