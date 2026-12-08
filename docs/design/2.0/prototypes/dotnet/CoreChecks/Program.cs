// Checks the semantics of the prototype core on .NET (engine-free build, C# 9 source).
// The same checks run inside Unity players from unity/template/Assets/Bench/Correctness.cs.
using System;
using System.Runtime.CompilerServices;
using System.Threading;
using NOPE;

internal static class Program
{
    private static int failures;

    private static void Check(string name, bool pass, string detail = "")
    {
        if (!pass) failures++;
        Console.WriteLine((pass ? "PASS " : "FAIL ") + name + (detail.Length == 0 ? "" : "  [" + detail + "]"));
    }

    private enum SaveError { None, Missing, Corrupt }

    private static Result<int, Error> ParseLevel(string text)
    {
        if (!int.TryParse(text, out int level)) return Error.New("level.not_a_number", text, ErrorKind.Invalid);
        if (level < 1 || level > 100) return Error.New("level.out_of_range", text, ErrorKind.Invalid);
        return level;
    }

    // The guard idiom: one line per step, the error type converts implicitly, `finally` runs on the early return.
    private static Result<string, Error> Describe(string text, ref int finallyRuns)
    {
        try
        {
            if (!ParseLevel(text).TryGetValue(out int level, out Error error))
                return error.WithContext("describing a level");
            return "Lv " + level;
        }
        finally
        {
            finallyRuns++;
        }
    }

    private static int Main()
    {
        Console.WriteLine("runtime: " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);

        // default(Result) is a failure, never a success carrying default(T).
        Result<int, Error> d = default;
        Check("default(Result<int,Error>) is a failure", d.IsFailure && !d.IsSuccess);
        Check("default(Result<int,Error>).Error is Uninitialized", d.TryGetError(out var de) && de.Kind == ErrorKind.Uninitialized, de.ToString());
        Result<int, SaveError> d2 = default;
        Check("default(Result<int,enum>) is a failure with default(E)", d2.IsFailure && d2.TryGetError(out var e2) && e2 == SaveError.None);

        // Guard idiom
        int finallyRuns = 0;
        var ok = Describe("7", ref finallyRuns);
        var bad = Describe("x", ref finallyRuns);
        Check("guard: success path", ok.TryGetValue(out var text) && text == "Lv 7");
        Check("guard: failure path keeps code and kind", bad.TryGetError(out var be) && be.Is("level.not_a_number") && be.Kind == ErrorKind.Invalid);
        Check("guard: early return runs finally", finallyRuns == 2, "finally ran " + finallyRuns + " times");
        Check("error: creation site is recorded", be.FileName == "Program.cs" && be.Line > 0, be.ToString());
        Check("error: context is appended", be.ToString().Contains("<- describing a level"));
        Check("error: equality is kind + code", be == Error.New("level.not_a_number", "other text", ErrorKind.Invalid) && be != Error.New("level.out_of_range", null, ErrorKind.Invalid));

        // Try never catches cancellation, and there is no global switch that could make it.
        var thrown = Result.Try<int>(() => throw new InvalidOperationException("boom"));
        Check("Try: exception becomes a failure", thrown.TryGetError(out var te) && te.Code == "exception.InvalidOperationException" && te.Exception is InvalidOperationException, te.ToString());
        bool rethrown = false;
        try { Result.Try<int>(() => throw new OperationCanceledException()); }
        catch (OperationCanceledException) { rethrown = true; }
        Check("Try: OperationCanceledException is not caught", rethrown);

        // Sync combinators exist for the cases where a chain reads better than guards.
        var chained = ParseLevel("7").Map(l => l * 2).Ensure(l => l < 100, Error.New("too.big")).Bind(l => ParseLevel(l.ToString()));
        Check("fluent sync: Map/Ensure/Bind", chained.TryGetValue(out int doubled) && doubled == 14);
        int captured = 3;
        var stated = ParseLevel("7").Map(captured, static (c, l) => l + c);
        Check("fluent sync: state-passing Map (no closure)", stated.GetValueOr(0) == 10);

        // Maybe
        Maybe<string> none = Maybe.From<string>(null!);
        Maybe<string> some = "x";
        Check("Maybe: null is None", !none.HasValue && none == Maybe<string>.None);
        Check("Maybe: value is Some", some.TryGetValue(out var s) && s == "x");
        Check("Maybe: default is None", !default(Maybe<int>).HasValue);
        Check("Maybe<int>: 0 is Some", Maybe.From(0).HasValue);
        Check("Maybe: ToResult", none.ToResult(SaveError.Missing).TryGetError(out var me) && me == SaveError.Missing);

        // Layout: what a Result costs to pass around.
        Console.WriteLine("sizeof Error                  = " + Unsafe.SizeOf<Error>() + " B");
        Console.WriteLine("sizeof Result<int, Error>     = " + Unsafe.SizeOf<Result<int, Error>>() + " B");
        Console.WriteLine("sizeof Result<string, Error>  = " + Unsafe.SizeOf<Result<string, Error>>() + " B");
        Console.WriteLine("sizeof Result<int, SaveError> = " + Unsafe.SizeOf<Result<int, SaveError>>() + " B");
        Console.WriteLine("sizeof Maybe<int>             = " + Unsafe.SizeOf<Maybe<int>>() + " B");
        Console.WriteLine("sizeof Maybe<string>          = " + Unsafe.SizeOf<Maybe<string>>() + " B");

        // Allocation: the success path and the failure path of the guard idiom.
        long before = GC.GetAllocatedBytesForCurrentThread();
        long sum = 0;
        for (int i = 0; i < 100_000; i++)
        {
            if (ParseLevel("42").TryGetValue(out int v, out _)) sum += v;
            if (!ParseLevel("-1").TryGetValue(out _, out Error err)) sum += (int)err.Kind;
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Check("alloc: 100,000 successes + 100,000 failures with Error = 0 B", bytes == 0, bytes + " B, checksum " + sum);

        Console.WriteLine(failures == 0 ? "RESULT: all checks passed" : "RESULT: FAILED (" + failures + ")");
        return failures == 0 ? 0 : 1;
    }
}
