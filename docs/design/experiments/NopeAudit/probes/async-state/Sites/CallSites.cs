// The call sites of the probe: a template that Program.cs expands once per backend. $Sites becomes UniTaskSites or
// AwaitableSites, $T the task type (UniTask, Awaitable) and $Async the suffix of its parameter names (Async,
// Awaitable), $Using its namespace. Each site is one method named by a letter and a number; the call it probes is the outermost call of
// its body. A site marked B3 is one of the forms that behavior-contract.md section 10 lets fail with CS0121 since
// #105 (an untyped null, default or throw-only callback with a state). Every lambda that should capture nothing is
// static; a capturing one reads a local.
#pragma warning disable CS1998
using System;
$Using
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using static P;

public static partial class $Sites
{
    // ---- Z: no state. Calls that the change does not touch.
    private static object Z01() => R.Map(static x => x + 1);
    private static object Z02() => R.Map(static x => Next(x, null));
    private static object Z03() => TR().Map(static x => x + 1);
    private static object Z04() => R.Tap(static x => Log(x, null));
    private static object Z05() => R.Ensure(static x => x > 0, "e");

    // ---- R: the shapes reserved for #105 (obsolete as errors in 1.7.0), on a plain receiver with a task callback.
    private static object R01() => R.Map(Ctx, static (x, c) => Next(x, c));
    private static object R02() => R.Map(Token, static async (x, c) => await Next(x, c));
    private static object R03() { var bonus = 2; return R.Map(Ctx, (x, c) => Next(x + bonus, c)); }
    private static object R04() => R.Map(state: Ctx, asyncSelector: static (x, c) => Next(x, c));
    private static object R05() => R.Map(Ctx, (Func<int, Context, $T<int>>)Next);
    private static object R06() => R.Tap(Ctx, static (x, c) => Log(x, c));
    private static void R07() { R.Tap(Ctx, static (x, c) => Log(x, c)); }
    private static void R08() { R.Tap(Token, static async (x, c) => await Log(x, c)); }
    private static void R09() { var bonus = 2; R.Tap(Ctx, (x, c) => Log(x + bonus, c)); }
    private static object R10() => R.Tap(state: Ctx, asyncAction: static (x, c) => Log(x, c));
    private static object R11() => R.Match(Ctx, static (x, c) => Next(x, c), static (e, c) => Code(e, c));
    private static object R12() => RF.Match(Token, static async (x, c) => await Next(x, c), static async (e, c) => await Code(e, c));
    private static object R13() { var bonus = 2; return RF.Match(Ctx, (x, c) => Next(x + bonus, c), (e, c) => Code(e + bonus, c)); }
    private static object R14() => R.Match(state: Ctx, onSuccess$Async: static (x, c) => Next(x, c), onFailure$Async: static (e, c) => Code(e, c));
    private static object R15() => RF.MapError(Ctx, static (e, c) => Code(e, c));
    private static object R16() => RF.MapError(Token, static async (e, c) => await Code(e, c));
    private static object R17() => R.Finally(Ctx, static (r, c) => Describe(r, c));
    private static object R18() => RF.TapError(Ctx, static (e, c) => Report(e, c));
    private static object R19() => M.Map(Ctx, static (x, c) => Next(x, c));
    private static object R20() => M.Tap(Ctx, static (x, c) => Log(x, c));
    private static object R21() => M.Match(Ctx, static (x, c) => Next(x, c), static c => Zero(c));
    private static object R22() => Maybe<int>.None.ToResultWith(Ctx, static c => Missing(c));

    // ---- K: the same verbs with a state and a synchronous callback, or the synchronous overload's parameter names.
    private static object K01() => R.Map(Ctx, static (x, c) => P.Next(x, c));
    private static object K02() { var bonus = 2; return R.Map(Ctx, (x, c) => x + bonus); }
    private static object K03() => R.Map(Ctx, NextGroup);
    private static object K04() => R.Map((Context)null, static (x, c) => x);
    private static object K05() => R.Map(state: Ctx, selector: static (x, c) => Next(x, c));
    private static object K06() => R.Map(selector: static (x, c) => Next(x, c), state: Ctx);
    private static object K07() => R.Map(Ctx, (Func<int, Context, int>)NextGroup);
    private static object K08() => R.Tap(Ctx, static (x, c) => P.Log(x, c));
    private static object K09() => R.Tap(Ctx, static (x, c) => { Log(x, c); });
    private static object K10() => R.Tap(state: Ctx, action: static (x, c) => Log(x, c));
    private static object K11() => R.Match(Ctx, static (x, c) => x, static (e, c) => -1);
    private static object K12() => R.Match(state: Ctx, onSuccess: static (x, c) => Next(x, c), onFailure: static (e, c) => Code(e, c));
    private static object K13() => R.Bind(Ctx, static (x, c) => P.Half(x, c));
    private static object K14() => R.Bind(state: Ctx, binder: static (x, c) => P.Half(x, c));
    private static object K15() => R.Ensure(Ctx, static (x, c) => x > 0, "e");
    private static object K16() => R.Ensure(Ctx, PositiveGroup, "e");
    private static object K17() => R.Ensure(state: Ctx, predicate: static (x, c) => x > 0, error: "e");
    private static object K18() => RF.MapError(Ctx, static (e, c) => P.Code(e, c));
    private static object K19() => M.Map(Ctx, static (x, c) => P.Next(x, c));

    // ---- N: shapes that were not reserved, on a plain receiver with a task callback.
    private static object N01() => R.Bind(Ctx, static (x, c) => Half(x, c));
    private static object N02() => R.Bind(Token, static async (x, c) => await Half(x, c));
    private static object N03() { var bonus = 2; return R.Bind(Ctx, (x, c) => Half(x + bonus, c)); }
    private static object N04() => R.Bind(state: Ctx, asyncBinder: static (x, c) => Half(x, c));
    private static object N05() => R.Ensure(Ctx, static (x, c) => Check(x, c), "e");
    private static object N06() => R.Ensure(Token, static async (x, c) => await Check(x, c), "e");
    private static object N07() { var min = 0; return R.Ensure(Ctx, (x, c) => Check(x - min, c), "e"); }
    private static object N08() => R.Ensure(state: Ctx, asyncPredicate: static (x, c) => Check(x, c), error: "e");
    private static object N09() => RF.OrElse(Ctx, static c => Fallback(c));
    private static object N10() => R.Check(Ctx, static (x, c) => Half(x, c));
    private static object N11() => R.EnsureWith(Ctx, static (x, c) => Check(x, c), static (x, c) => "e");
    private static object N12() => M.Bind(Ctx, static (x, c) => Some(x, c));
    private static object N13() => M.Where(Ctx, static (x, c) => Check(x, c));

    // ---- H: callbacks that fit a synchronous and an asynchronous overload alike, with a state.
    private static object H01() => R.Ensure(Ctx, static (x, c) => throw new InvalidOperationException(), "e"); // B3
    private static object H02() => R.Ensure(Ctx, static (x, c) => { throw new InvalidOperationException(); }, "e"); // B3
    private static object H03() => R.Ensure(Ctx, null, "e"); // B3
    private static object H04() => R.Ensure(Ctx, default, "e"); // B3
    private static object H05() => R.Bind<int, int, string, Context>(Ctx, static (x, c) => throw new InvalidOperationException()); // B3
    private static object H06() => R.Bind<int, int, string, Context>(Ctx, null); // B3
    private static object H07() => R.Bind(Ctx, static (x, c) => throw new InvalidOperationException());
    private static object H08() => R.Map<int, int, string, Context>(Ctx, static (x, c) => throw new InvalidOperationException());
    private static object H09() => R.Map<int, int, string, Context>(Ctx, null);
    private static object H10() => R.Tap(Ctx, static (x, c) => throw new InvalidOperationException());
    private static void H11() { R.Tap(Ctx, static (x, c) => throw new InvalidOperationException()); }
    private static object H12() => R.Tap(Ctx, static (x, c) => { throw new InvalidOperationException(); });
    private static object H13() => R.Tap(Ctx, null);
    private static object H14() => R.Match<int, string, int, Context>(Ctx, static (x, c) => throw new InvalidOperationException(), static (e, c) => throw new InvalidOperationException());
    private static object H15() => R.Match(Ctx, static (x, c) => x, static (e, c) => Code(e, c));
    private static object H16() => R.Match(Ctx, static (x, c) => Next(x, c), static (e, c) => -1);

    // ---- T: a task receiver with a state and a synchronous callback (the 17 operators #212 names, five of them in 1.8.0).
    private static object T01() => TR().Map(Ctx, static (x, c) => P.Next(x, c));
    private static object T02() { var bonus = 2; return TR().Map(Ctx, (x, c) => x + bonus); }
    private static object T03() => TR().Map(state: Ctx, selector: static (x, c) => P.Next(x, c));
    private static object T04() => TR().Bind(Ctx, static (x, c) => P.Half(x, c));
    private static object T05() { var bonus = 2; return TR().Bind(Ctx, (x, c) => P.Half(x + bonus, c)); }
    private static object T06() => TR().Tap(Ctx, static (x, c) => P.Log(x, c));
    private static void T07() { var bonus = 2; TR().Tap(Ctx, (x, c) => P.Log(x + bonus, c)); }
    private static object T08() => TR().Ensure(Ctx, static (x, c) => x > 0, "e");
    private static object T09() { var min = 0; return TR().Ensure(Ctx, (x, c) => x > min, "e"); }
    private static object T10() => TR().Ensure(state: Ctx, predicate: static (x, c) => x > 0, error: "e");
    private static object T11() => TR().Match(Ctx, static (x, c) => x, static (e, c) => -1);
    private static object T12() { var bonus = 2; return TRF().Match(Ctx, (x, c) => x + bonus, (e, c) => -bonus); }
    private static object T13() => TR().EnsureWith(Ctx, static (x, c) => x > 0, static (x, c) => "e");
    private static object T14() => TRF().MapError(Ctx, static (e, c) => P.Code(e, c));
    private static object T15() => TRF().OrElse(Ctx, static c => Result<int, string>.Success(0));
    private static object T16() => TR().Finally(Ctx, static (r, c) => r.IsSuccess);
    private static object T17() => TRF().TapError(Ctx, static (e, c) => P.Report(e, c));
    private static object T18() => TR().Check(Ctx, static (x, c) => P.Half(x, c));
    private static object T19() => TM().Map(Ctx, static (x, c) => P.Next(x, c));
    private static object T20() => TM().Bind(Ctx, static (x, c) => Maybe<int>.From(x));
    private static object T21() => TM().Tap(Ctx, static (x, c) => P.Log(x, c));
    private static object T22() => TM().Where(Ctx, static (x, c) => x > 0);
    private static object T23() => TM().Match(Ctx, static (x, c) => x, static c => 0);
    private static object T24() => TMN().ToResultWith(Ctx, static c => "missing");

    // ---- A: a task receiver with a state and a task callback (#105).
    private static object A01() => TR().Map(Ctx, static (x, c) => Next(x, c));
    private static object A02() => TR().Map(Token, static async (x, c) => await Next(x, c));
    private static object A03() { var bonus = 2; return TR().Map(Ctx, (x, c) => Next(x + bonus, c)); }
    private static object A04() => TR().Map(state: Ctx, asyncSelector: static (x, c) => Next(x, c));
    private static object A05() => TR().Bind(Ctx, static (x, c) => Half(x, c));
    private static object A06() => TR().Bind(Token, static async (x, c) => await Half(x, c));
    private static object A07() { var bonus = 2; return TR().Bind(Ctx, (x, c) => Half(x + bonus, c)); }
    private static object A08() => TR().Tap(Ctx, static (x, c) => Log(x, c));
    private static object A09() => TR().Tap(Token, static async (x, c) => await Log(x, c));
    private static void A10() { var bonus = 2; TR().Tap(Ctx, (x, c) => Log(x + bonus, c)); }
    private static object A11() => TR().Ensure(Ctx, static (x, c) => Check(x, c), "e");
    private static object A12() => TR().Ensure(Token, static async (x, c) => await Check(x, c), "e");
    private static object A13() => TR().Ensure(state: Ctx, predicate$Async: static (x, c) => Check(x, c), error: "e");
    private static object A14() => TR().Match(Ctx, static (x, c) => Next(x, c), static (e, c) => Code(e, c));
    private static object A15() => TRF().Match(Token, static async (x, c) => await Next(x, c), static async (e, c) => await Code(e, c));
    private static object A16() { var bonus = 2; return TR().Match(Ctx, (x, c) => Next(x + bonus, c), (e, c) => Code(e, c)); }
    private static object A17() => TR().Match(state: Ctx, onSuccess$Async: static (x, c) => Next(x, c), onFailure$Async: static (e, c) => Code(e, c));
    private static object A18() => TRF().MapError(Ctx, static (e, c) => Code(e, c));
    private static object A19() => TR().Finally(Ctx, static (r, c) => Describe(r, c));
    private static object A20() => TRF().TapError(Ctx, static (e, c) => Report(e, c));
    private static object A21() => TRF().OrElse(Ctx, static c => Fallback(c));
    private static object A22() => TR().Check(Ctx, static (x, c) => Half(x, c));
    private static object A23() => TM().Map(Ctx, static (x, c) => Next(x, c));
    private static object A24() => TM().Bind(Ctx, static (x, c) => Some(x, c));
    private static object A25() => TM().Tap(Ctx, static (x, c) => Log(x, c));
    private static object A26() => TM().Where(Ctx, static (x, c) => Check(x, c));
    private static object A27() => TM().Match(Ctx, static (x, c) => Next(x, c), static c => Zero(c));
    private static object A28() => TMN().ToResultWith(Ctx, static c => Missing(c));
}
