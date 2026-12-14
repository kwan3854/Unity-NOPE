// The call sites of the probe: a template that Program.cs expands once per backend. $Sites becomes UniTaskSites or
// AwaitableSites, $T the task type (UniTask, Awaitable) and $Async the suffix of its parameter names (Async,
// Awaitable), $Using its namespace. Each site is one method named by a letter and a number; the call it probes is the outermost call of
// its body. A site marked B3 is one of the forms that behavior-contract.md section 10 lets fail with CS0121 since
// #105 or #238 (an untyped null, default, target-typed-return or throw-only callback, or a mixed method group, with a
// state). Every lambda that should capture
// nothing is static; a capturing one reads a local. Sites keep their names: the ones added for #238 continue each
// group's numbers (R23, K20, N14, H17, T25 and A29 onwards).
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
    private static object R23() => RF.TapError(Token, static async (e, c) => await Report(e, c));
    private static void R24() { var prefix = "p"; RF.TapError(Ctx, (e, c) => Report(prefix + e, c)); }
    private static object R25() => RF.TapError(state: Ctx, asyncAction: static (e, c) => Report(e, c));
    private static object R26() => RF.TapError(Ctx, (Func<string, Context, $T>)Report);
    private static object R27() => M.Map(Token, static async (x, c) => await Next(x, c));
    private static object R28() { var bonus = 2; return M.Map(Ctx, (x, c) => Next(x + bonus, c)); }
    private static object R29() => M.Map(state: Ctx, asyncSelector: static (x, c) => Next(x, c));
    private static object R30() => M.Tap(Token, static async (x, c) => await Log(x, c));
    private static void R31() { var bonus = 2; M.Tap(Ctx, (x, c) => Log(x + bonus, c)); }
    private static object R32() => M.Tap(state: Ctx, asyncAction: static (x, c) => Log(x, c));
    private static object R33() => Maybe<int>.None.Match(Token, static async (x, c) => await Next(x, c), static async c => await Zero(c));
    private static object R34() { var bonus = 2; return M.Match(Ctx, (x, c) => Next(x + bonus, c), c => Zero(c)); }
    private static object R35() => M.Match(state: Ctx, onValueAsync: static (x, c) => Next(x, c), onNoneAsync: static c => Zero(c));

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
    private static object K20() => RF.OrElse(Ctx, static c => Result<int, string>.Success(c.Bonus));
    private static object K21() { var bonus = 2; return RF.OrElse(Ctx, c => Result<int, string>.Success(bonus)); }
    private static object K22() => RF.OrElse(state: Ctx, fallbackFunc: static c => Result<int, string>.Success(0));
    private static object K23() => RF.OrElse((Context)null, static c => Result<int, string>.Success(0));
    private static object K24() => RF.OrElse(Ctx, (Func<Context, Result<int, string>>)null);
    private static object K25() => RF.TapError(Ctx, static (e, c) => P.Report(e, c));
    private static object K26() => RF.TapError(Ctx, static (e, c) => { Report(e, c); });
    private static object K27() => RF.TapError(state: Ctx, action: static (e, c) => Report(e, c));
    private static object K28() => R.Check(Ctx, static (x, c) => P.Half(x, c));
    private static object K29() { var bonus = 2; return R.Check(Ctx, (x, c) => P.Half(x + bonus, c)); }
    private static object K30() => R.Check(state: Ctx, binder: static (x, c) => P.Half(x, c));
    private static object K31() => R.Check<int, int, string, Context>(Ctx, (Func<int, Context, Result<int, string>>)null);
    private static object K32() => M.Map(state: Ctx, selector: static (x, c) => Next(x, c));
    private static object K33() => M.Map(Ctx, NextGroup);
    private static object K34() => M.Bind(Ctx, static (x, c) => Maybe<int>.From(P.Next(x, c)));
    private static object K35() => M.Bind(state: Ctx, binder: static (x, c) => Maybe<int>.From(P.Next(x, c)));
    private static object K36() => M.Tap(Ctx, static (x, c) => P.Log(x, c));
    private static object K37() => M.Tap(Ctx, static (x, c) => { Log(x, c); });
    private static object K38() => M.Tap(state: Ctx, action: static (x, c) => Log(x, c));
    private static object K39() => M.Match(Ctx, static (x, c) => x, static c => 0);
    private static object K40() => M.Match(state: Ctx, onValue: static (x, c) => Next(x, c), onNone: static c => Zero(c));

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
    private static object N14() => RF.OrElse(Token, static async c => await Fallback(c));
    private static object N15() { var ctx = Ctx; return RF.OrElse(Ctx, c => Fallback(ctx)); }
    private static object N16() => RF.OrElse(state: Ctx, asyncFallbackFunc: static c => Fallback(c));
    private static object N17() => RF.OrElse(Ctx, (Func<Context, $T<Result<int, string>>>)Fallback);
    private static object N18() => R.Check(Token, static async (x, c) => await Half(x, c));
    private static object N19() { var bonus = 2; return R.Check(Ctx, (x, c) => Half(x + bonus, c)); }
    private static object N20() => R.Check(state: Ctx, asyncBinder: static (x, c) => Half(x, c));
    private static object N21() => M.Bind(Token, static async (x, c) => await Some(x, c));
    private static object N22() { var bonus = 2; return M.Bind(Ctx, (x, c) => Some(x + bonus, c)); }
    private static object N23() => M.Bind(state: Ctx, asyncBinder: static (x, c) => Some(x, c));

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
    private static object H17() => RF.OrElse(Ctx, static c => throw new InvalidOperationException()); // B3
    private static object H18() => RF.OrElse(Ctx, static c => { throw new InvalidOperationException(); }); // B3
    private static object H19() => RF.OrElse(Ctx, null); // B3
    private static object H20() => RF.OrElse(Ctx, default); // B3
    private static object H21() => R.Check<int, int, string, Context>(Ctx, static (x, c) => throw new InvalidOperationException()); // B3
    private static object H22() => R.Check<int, int, string, Context>(Ctx, null); // B3
    private static object H23() => R.Check(Ctx, static (x, c) => throw new InvalidOperationException());
    private static object H24() => M.Bind<int, int, Context>(Ctx, static (x, c) => throw new InvalidOperationException()); // B3
    private static object H25() => M.Bind<int, int, Context>(Ctx, null); // B3
    private static object H26() => M.Bind(Ctx, static (x, c) => throw new InvalidOperationException());
    private static object H27() => RF.TapError(Ctx, static (e, c) => throw new InvalidOperationException());
    private static object H28() => RF.TapError(Ctx, static (e, c) => { throw new InvalidOperationException(); });
    private static object H29() => RF.TapError(Ctx, null);
    private static object H30() => M.Map<int, int, Context>(Ctx, static (x, c) => throw new InvalidOperationException());
    private static object H31() => M.Map<int, int, Context>(Ctx, null);
    private static object H32() => M.Tap(Ctx, static (x, c) => throw new InvalidOperationException());
    private static object H33() => M.Tap(Ctx, null);
    private static object H34() => M.Match<int, int, Context>(Ctx, static (x, c) => throw new InvalidOperationException(), static c => throw new InvalidOperationException());
    private static object H35() => M.Match(Ctx, static (x, c) => x, static c => Zero(c));
    private static object H36() => M.Match(Ctx, static (x, c) => Next(x, c), static c => 0);
    private static object H37() => RF.OrElse(Ctx, FallbackMixed); // B3
    private static object H38() => R.Check(Ctx, HalfMixed);
    private static object H39() => M.Bind(Ctx, SomeMixed);
    private static object H40() => RF.TapError(Ctx, ReportMixed);
    private static object H41() => R.Check<int, int, string, Context>(Ctx, HalfMixed); // B3
    private static object H42() => M.Bind<int, int, Context>(Ctx, SomeMixed); // B3
    private static object H43() => RF.OrElse(Ctx, static c => default); // B3
    private static object H44() => R.Check<int, int, string, Context>(Ctx, static (x, c) => default); // B3
    private static object H45() => M.Bind<int, int, Context>(Ctx, static (x, c) => default); // B3
    private static object H46() => RF.OrElse(Ctx, static c => null); // B3
    private static object H47() => M.Tap(Ctx, LogMixed);

    // ---- T: a task receiver with a state and a synchronous callback (the 17 operators #212 names, five of them in 1.8.0),
    // and from T25 an untyped null there, which only an asynchronous overload of #238 takes.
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
    private static object T25() => TRF().OrElse(Ctx, null);
    private static object T26() => TRF().TapError(Ctx, null);
    private static object T27() => TR().Check<int, int, string, Context>(Ctx, null);
    private static object T28() => TM().Map<int, int, Context>(Ctx, null);
    private static object T29() => TM().Bind<int, int, Context>(Ctx, null);
    private static object T30() => TM().Tap(Ctx, null);
    private static object T31() => TM().Match<int, int, Context>(Ctx, null, null);

    // ---- A: a task receiver with a state and a task callback (#105, #238).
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
    private static object A29() => TRF().TapError(Token, static async (e, c) => await Report(e, c));
    private static void A30() { var prefix = "p"; TRF().TapError(Ctx, (e, c) => Report(prefix + e, c)); }
    private static object A31() => TRF().TapError(state: Ctx, asyncAction: static (e, c) => Report(e, c));
    private static object A32() => TRF().OrElse(Token, static async c => await Fallback(c));
    private static object A33() { var ctx = Ctx; return TRF().OrElse(Ctx, c => Fallback(ctx)); }
    private static object A34() => TRF().OrElse(state: Ctx, asyncFallbackFunc: static c => Fallback(c));
    private static object A35() => TR().Check(Token, static async (x, c) => await Half(x, c));
    private static object A36() => TR().Check(state: Ctx, asyncBinder: static (x, c) => Half(x, c));
    private static object A37() => TM().Map(Token, static async (x, c) => await Next(x, c));
    private static object A38() => TM().Map(state: Ctx, asyncSelector: static (x, c) => Next(x, c));
    private static object A39() => TM().Bind(Token, static async (x, c) => await Some(x, c));
    private static object A40() => TM().Bind(state: Ctx, asyncBinder: static (x, c) => Some(x, c));
    private static object A41() => TM().Tap(Token, static async (x, c) => await Log(x, c));
    private static object A42() => TM().Tap(state: Ctx, asyncAction: static (x, c) => Log(x, c));
    private static object A43() => TMN().Match(Token, static async (x, c) => await Next(x, c), static async c => await Zero(c));
    private static object A44() => TM().Match(state: Ctx, onValueAsync: static (x, c) => Next(x, c), onNoneAsync: static c => Zero(c));
}
