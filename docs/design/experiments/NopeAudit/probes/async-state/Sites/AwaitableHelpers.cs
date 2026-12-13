// The Awaitable half of the asynchronous callbacks and task receivers (UniTaskHelpers.cs is the other), against the
// behavioral Awaitable double of dotnet/src/UnityEngine.AwaitableDouble. An async method without an await completes
// its Awaitable before it returns.
#pragma warning disable CS1998
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using UnityEngine;

public static partial class AwaitableSites
{
    private static async Awaitable<T> Done<T>(T value) => value;

    private static async Awaitable Done() { }

    private static Awaitable<Result<int, string>> TR() => Done(P.R);

    private static Awaitable<Result<int, string>> TRF() => Done(P.RF);

    private static Awaitable<Maybe<int>> TM() => Done(P.M);

    private static Awaitable<Maybe<int>> TMN() => Done(Maybe<int>.None);

    private static Awaitable<int> Next(int x, object s) => Done(P.Next(x, s));

    private static Awaitable Log(int x, object s) { P.Log(x, s); return Done(); }

    private static Awaitable<bool> Check(int x, object s) => Done(P.Positive(x, s));

    private static Awaitable<Result<int, string>> Half(int x, object s) => Done(P.Half(x, s));

    private static Awaitable<int> Code(string e, object s) => Done(P.Code(e, s));

    private static Awaitable Report(string e, object s) { P.Report(e, s); return Done(); }

    private static Awaitable<int> Describe(Result<int, string> r, object s) { P.Hit("Describe", r.IsSuccess, s); return Done(r.IsSuccess ? 1 : 0); }

    private static Awaitable<Result<int, string>> Fallback(object s) { P.Hit("Fallback", "", s); return Done(Result<int, string>.Success(0)); }

    private static Awaitable<Maybe<int>> Some(int x, object s) { P.Hit("Some", x, s); return Done(Maybe<int>.From(x)); }

    private static Awaitable<int> Zero(object s) { P.Hit("Zero", "", s); return Done(0); }

    private static Awaitable<string> Missing(object s) { P.Hit("Missing", "", s); return Done("missing"); }
}
