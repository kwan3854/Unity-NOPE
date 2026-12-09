// Synchronous rows S1..S8 (plus the extra rows S5b and S5n). Every row runs an operation through d frames of
// [MethodImpl(NoInlining)] recursion; every frame adds Step (= 1) to the result of the frame below it.
//
// Why Step is a static field read after the call and not the constant 1: clang (IL2CPP's C++ compiler) can turn
// "return f(d - 1) + 1" into a loop (accumulator tail-recursion elimination), which would remove the frames
// this experiment wants to measure. A static field read after the call cannot be moved above it, because the
// callee may write the field, so every frame stays a real call. The README records how this was checked in the
// generated code.
//
// Checksums: the success rows return x + d per operation; the failure rows add x + FailMark per operation at the
// top (from the propagated error code for the value rows, from the catch block for the throwing rows); S6 and S8
// also add 1,000,000 per handler execution (d per operation), which proves every catch / finally ran.
using System;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace ExceptionCost
{
    /// <summary>The small result struct of S2 / S4: { bool ok; int value; int error; }.</summary>
    public struct R
    {
        public bool Ok;
        public int Value;
        public int Error;

        public static R Success(int value) { R r; r.Ok = true; r.Value = value; r.Error = 0; return r; }
        public static R Fail(int error) { R r; r.Ok = false; r.Value = 0; r.Error = error; return r; }
    }

    public static class SyncRows
    {
        public const int FailMark = 100000;
        public static int Step = 1;
        public static int Handlers;
        public static readonly InvalidOperationException Shared = new InvalidOperationException("x");

        // S1: plain int return.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int S1(int d, int x)
        {
            if (d == 1) return x + Step;
            return S1(d - 1, x) + Step;
        }

        // S2 / S4: struct result, checked at every level; the innermost frame fails when fail is true.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static R S2(int d, int x, bool fail)
        {
            if (d == 1) return fail ? R.Fail(x) : R.Success(x + Step);
            R r = S2(d - 1, x, fail);
            if (!r.Ok) return r;
            return R.Success(r.Value + Step);
        }

        // S3: a try/catch at every level, nothing thrown.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int S3(int d, int x)
        {
            try
            {
                if (d == 1) return x + Step;
                return S3(d - 1, x) + Step;
            }
            catch (InvalidOperationException)
            {
                Handlers++;
                return -1;
            }
        }

        // S5: throw new from the innermost frame, no handler in between.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int S5(int d, int x)
        {
            if (d == 1) throw new InvalidOperationException("x");
            return S5(d - 1, x) + Step;
        }

        // S6: catch + rethrow at every level.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int S6(int d, int x)
        {
            try
            {
                if (d == 1) throw new InvalidOperationException("x");
                return S6(d - 1, x) + Step;
            }
            catch (InvalidOperationException)
            {
                Handlers++;
                throw;
            }
        }

        // S7: the same pre-allocated exception instance thrown every time.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int S7(int d, int x)
        {
            if (d == 1) throw Shared;
            return S7(d - 1, x) + Step;
        }

        // S8: try/finally at every level, throw from the bottom.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int S8(int d, int x)
        {
            try
            {
                if (d == 1) throw new InvalidOperationException("x");
                return S8(d - 1, x) + Step;
            }
            finally
            {
                Handlers++;
            }
        }

        // ---- drivers: n operations, the catch (if any) is here, "once at the top" ----

        public static long RunS1(int d, int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) s += S1(d, i & 1023);
            return s;
        }

        public static long RunS2(int d, int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                R r = S2(d, i & 1023, fail);
                s += r.Ok ? r.Value : r.Error + FailMark;
            }
            return s;
        }

        public static long RunS3(int d, int n)
        {
            int h0 = Handlers;
            long s = 0;
            for (int i = 0; i < n; i++) s += S3(d, i & 1023);
            return s + (Handlers - h0) * 1000000L; // must stay unchanged: nothing is thrown
        }

        public static long RunS5(int d, int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                int x = i & 1023;
                try { s += S5(d, x); }
                catch (InvalidOperationException) { s += x + FailMark; }
            }
            return s;
        }

        public static long RunS6(int d, int n)
        {
            int h0 = Handlers;
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                int x = i & 1023;
                try { s += S6(d, x); }
                catch (InvalidOperationException) { s += x + FailMark; }
            }
            return s + (Handlers - h0) * 1000000L;
        }

        public static long RunS7(int d, int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                int x = i & 1023;
                try { s += S7(d, x); }
                catch (InvalidOperationException) { s += x + FailMark; }
            }
            return s;
        }

        public static long RunS8(int d, int n)
        {
            int h0 = Handlers;
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                int x = i & 1023;
                try { s += S8(d, x); }
                catch (InvalidOperationException) { s += x + FailMark; }
            }
            return s + (Handlers - h0) * 1000000L;
        }

        // X1: ExceptionDispatchInfo.Capture of an exception that was thrown through d frames, without throwing.
        // Every await that rethrows a faulted Task (and UniTask's ExceptionHolder / ExceptionResultSource) captures
        // the exception this way; on Unity's Mono class libraries the capture builds a StackTrace object.
        public static Exception ThrownAt(int d)
        {
            try { S5(d, 0); }
            catch (Exception e) { return e; }
            return null;
        }

        public static long RunCapture(Exception e, int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                ExceptionDispatchInfo edi = ExceptionDispatchInfo.Capture(e);
                s += (i & 1023) + (ReferenceEquals(edi.SourceException, e) ? FailMark : 0);
            }
            return s;
        }

        // S5b: S5 at d = 1, but the catching frame sits on top of `extra` additional frames. If the cost of a
        // throw grows with frames that are *below* the catch, the runtime walks the whole stack (IL2CPP captures
        // the stack trace with backtrace(), see README).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static long Descend(int extra, int d, int n)
        {
            if (extra == 0) return RunS5(d, n);
            return Descend(extra - 1, d, n) + Step - 1;
        }
    }
}
