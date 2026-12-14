// The UniTask half of the asynchronous callbacks and task receivers (AwaitableHelpers.cs is the other). Every task
// has completed when it is returned.
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

public static partial class UniTaskSites
{
    private static UniTask<Result<int, string>> TR() => UniTask.FromResult(P.R);

    private static UniTask<Result<int, string>> TRF() => UniTask.FromResult(P.RF);

    private static UniTask<Maybe<int>> TM() => UniTask.FromResult(P.M);

    private static UniTask<Maybe<int>> TMN() => UniTask.FromResult(Maybe<int>.None);

    private static UniTask<int> Next(int x, object s) => UniTask.FromResult(P.Next(x, s));

    private static UniTask Log(int x, object s) { P.Log(x, s); return UniTask.CompletedTask; }

    private static UniTask<bool> Check(int x, object s) => UniTask.FromResult(P.Positive(x, s));

    private static UniTask<Result<int, string>> Half(int x, object s) => UniTask.FromResult(P.Half(x, s));

    private static UniTask<int> Code(string e, object s) => UniTask.FromResult(P.Code(e, s));

    private static UniTask Report(string e, object s) { P.Report(e, s); return UniTask.CompletedTask; }

    private static UniTask<int> Describe(Result<int, string> r, object s) { P.Hit("Describe", r.IsSuccess, s); return UniTask.FromResult(r.IsSuccess ? 1 : 0); }

    private static UniTask<Result<int, string>> Fallback(object s) { P.Hit("Fallback", "", s); return UniTask.FromResult(Result<int, string>.Success(0)); }

    private static UniTask<Maybe<int>> Some(int x, object s) { P.Hit("Some", x, s); return UniTask.FromResult(Maybe<int>.From(x)); }

    private static UniTask<int> Zero(object s) { P.Hit("Zero", "", s); return UniTask.FromResult(0); }

    private static UniTask<string> Missing(object s) { P.Hit("Missing", "", s); return UniTask.FromResult("missing"); }

    // Method groups with one overload per shape: the synchronous one takes the Context, the asynchronous one an object.
    private static Result<int, string> FallbackMixed(Context c) { P.Hit("FallbackMixed", "", c); return Result<int, string>.Success(0); }

    private static UniTask<Result<int, string>> FallbackMixed(object s) => Fallback(s);

    private static Result<int, string> HalfMixed(int x, Context c) => P.Half(x, c);

    private static UniTask<Result<int, string>> HalfMixed(int x, object s) => Half(x, s);

    private static Maybe<int> SomeMixed(int x, Context c) { P.Hit("SomeMixed", x, c); return Maybe<int>.From(x); }

    private static UniTask<Maybe<int>> SomeMixed(int x, object s) => Some(x, s);

    private static void ReportMixed(string e, Context c) => P.Report(e, c);

    private static UniTask ReportMixed(string e, object s) => Report(e, s);

    private static void LogMixed(int x, Context c) => P.Log(x, c);

    private static UniTask LogMixed(int x, object s) => Log(x, s);
}
