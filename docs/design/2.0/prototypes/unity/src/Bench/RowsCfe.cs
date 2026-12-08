// The same pipeline (see RowsOwn.cs) written with CSharpFunctionalExtensions 3.7.0, in the three ways a Unity
// project could use it:
//   CfeSync.Guard / CfeUniTask.Guard   the "Companion" direction: CFE's Result<T, E> with NOPE's Error struct,
//                                      CFE's own TryGetValue(out T, out E) and implicit conversion from E, on UniTask
//   CfeSync.GuardC                     the same with a 1-byte enum error
//   CfeSync.FluentString               CFE as its README shows it: Result<T> with a string error and a fluent chain
//   CfeTask.Fluent                     CFE's fluent chain over Task<Result<T, E>> (the only async flavour in the
//                                      netstandard2.0 asset that OpenUPM ships)
// Success values are built with Result.Success<T, E>(value), not with the implicit conversion from T, which boxes
// in some instantiations (research B, section on CFE); this is the best case for CFE.
#pragma warning disable CS1998
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;
using Cysharp.Threading.Tasks;
using Error = NOPE.Error;
using ErrorKind = NOPE.ErrorKind;

namespace ProtoBench
{
    public static class CfeSync
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Error> Parse(int x)
        {
            if (x == int.MinValue) return Error.New("parse.not_a_number", null, ErrorKind.Invalid);
            return Result.Success<int, Error>(x + 1);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Error> Validate(int v)
        {
            if (v < 0) return Error.New("level.out_of_range", null, ErrorKind.Invalid);
            return Result.Success<int, Error>(v + 1);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Error> Compute(int v) => Result.Success<int, Error>(v + 1);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Error> Guard(int x)
        {
            if (!Parse(x).TryGetValue(out int a, out Error e)) return e;
            if (!Validate(a).TryGetValue(out int b, out e)) return e;
            if (!Compute(b).TryGetValue(out int c, out e)) return e;
            return Result.Success<int, Error>(c);
        }

        public static long RunGuard(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
                s += Guard(Marks.In(i, fail)).TryGetValue(out int v, out Error e) ? v : Marks.Fail + (int)e.Kind;
            return s;
        }

        // ---- enum error ----
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Code> ParseC(int x)
        {
            if (x == int.MinValue) return Code.NotNumber;
            return Result.Success<int, Code>(x + 1);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Code> ValidateC(int v)
        {
            if (v < 0) return Code.OutOfRange;
            return Result.Success<int, Code>(v + 1);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Code> ComputeC(int v) => Result.Success<int, Code>(v + 1);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int, Code> GuardC(int x)
        {
            if (!ParseC(x).TryGetValue(out int a, out Code e)) return e;
            if (!ValidateC(a).TryGetValue(out int b, out e)) return e;
            if (!ComputeC(b).TryGetValue(out int c, out e)) return e;
            return Result.Success<int, Code>(c);
        }

        public static long RunGuardC(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
                s += GuardC(Marks.In(i, fail)).TryGetValue(out int v, out Code e) ? v : Marks.Fail + (int)e;
            return s;
        }

        // ---- the README style: Result<T> (string error), fluent ----
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int> ParseS(int x)
            => x == int.MinValue ? Result.Failure<int>("not a number") : Result.Success(x + 1);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int> ValidateS(int v)
            => v < 0 ? Result.Failure<int>("level out of range") : Result.Success(v + 1);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int> ComputeS(int v) => Result.Success(v + 1);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Result<int> FluentString(int x)
            => ParseS(x).Bind(static a => ValidateS(a)).Bind(static b => ComputeS(b));

        public static long RunFluentString(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                Result<int> r = FluentString(Marks.In(i, fail));
                s += r.IsSuccess ? r.Value : Marks.Fail + 2;
            }
            return s;
        }
    }

    public static class CfeUniTask
    {
        public static async UniTask<Result<int, Error>> Parse(int x)
        {
            if (x == int.MinValue) return Error.New("parse.not_a_number", null, ErrorKind.Invalid);
            return Result.Success<int, Error>(x + 1);
        }

        public static async UniTask<Result<int, Error>> ParseSuspending(int x)
        {
            int released = await OwnUniTask.Gate.Wait();
            return Result.Success<int, Error>(released + 1);
        }

        public static async UniTask<Result<int, Error>> Validate(int v)
        {
            if (v < 0) return Error.New("level.out_of_range", null, ErrorKind.Invalid);
            return Result.Success<int, Error>(v + 1);
        }

        public static async UniTask<Result<int, Error>> Compute(int v) => Result.Success<int, Error>(v + 1);

        public static async UniTask<Result<int, Error>> Guard(int x, bool suspend)
        {
            if (!(await (suspend ? ParseSuspending(x) : Parse(x))).TryGetValue(out int a, out Error e)) return e;
            if (!(await Validate(a)).TryGetValue(out int b, out e)) return e;
            if (!(await Compute(b)).TryGetValue(out int c, out e)) return e;
            return Result.Success<int, Error>(c);
        }

        public static long Run(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                Result<int, Error> r = Guard(Marks.In(i, fail), false).GetAwaiter().GetResult();
                s += r.TryGetValue(out int v, out Error e) ? v : Marks.Fail + (int)e.Kind;
            }
            return s;
        }

        public static long RunSuspended(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                int x = i & 1023;
                UniTask<Result<int, Error>> t = Guard(x, true);
                OwnUniTask.Gate.Release(x);
                Result<int, Error> r = t.GetAwaiter().GetResult();
                s += r.TryGetValue(out int v, out Error e) ? v : Marks.Fail + (int)e.Kind;
            }
            return s;
        }
    }

    public static class CfeTask
    {
        public static async Task<Result<int, Error>> Parse(int x)
        {
            if (x == int.MinValue) return Error.New("parse.not_a_number", null, ErrorKind.Invalid);
            return Result.Success<int, Error>(x + 1);
        }

        public static async Task<Result<int, Error>> Validate(int v)
        {
            if (v < 0) return Error.New("level.out_of_range", null, ErrorKind.Invalid);
            return Result.Success<int, Error>(v + 1);
        }

        public static async Task<Result<int, Error>> Compute(int v) => Result.Success<int, Error>(v + 1);

        public static Task<Result<int, Error>> Fluent(int x)
            => Parse(x).Bind(static a => Validate(a)).Bind(static b => Compute(b));

        public static long Run(int n, bool fail)
        {
            // A Task continuation posted to the UnitySynchronizationContext would only run when the player loop pumps
            // it; every chain here completes synchronously, and the context is removed to keep it that way.
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                long s = 0;
                for (int i = 0; i < n; i++)
                {
                    Result<int, Error> r = Fluent(Marks.In(i, fail)).GetAwaiter().GetResult();
                    s += r.TryGetValue(out int v, out Error e) ? v : Marks.Fail + (int)e.Kind;
                }
                return s;
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }
    }
}
