// The call sites of the probe: a template that Program.cs expands once per backend. $Sites becomes UniTaskSites or
// AwaitableSites, $T the task type (UniTask, Awaitable), $Func the name of the task callback of Result.Of (asyncFunc,
// awaitedFunc) and $Using the using of its namespace. Each site is one method named by a letter and a number; the
// call it probes is the outermost call of its body. The sites are in a namespace that imports NOPE inside its block,
// so that a user's extension can be nearer than NOPE (in the namespace), at the same level (imported next to it) or
// farther (outside the block). A site marked D1 is one that binds a new overload instead of the user's own method; a
// site marked D2 is one that becomes ambiguous (README.md). Sites keep their names.
#pragma warning disable CS1998
namespace Game
{
    using System;
    using System.Threading;
    $Using
    using NOPE.Runtime.Core.Result;
    using UserLibrary;
    using static P;

    public static partial class $Sites
    {
        // ---- O: Result.Of as it is called today.
        private static object O01() => Result.Of(static () => One(), static e => Message(e));
        private static object O02() => Result.Of(One, Message);
        private static object O03() => Result.Of<int, string>(One, Message);
        private static object O04() => Result.Of(func: static () => One(), errorConverter: static e => Message(e));
        private static object O05() => Result.Of(errorConverter: static e => Message(e), func: static () => One());
        private static object O06() { var bonus = 2; return Result.Of(() => One() + bonus, e => Message(e) + bonus); }
        private static object O07() => Result.Of(static () => Throw0(), static e => Message(e));
        private static object O08() => Result.Of(static () => Cancel0(), static e => Message(e));
        private static object O09() => Result.Of<int, string>(static () => throw new InvalidOperationException("boom"), static e => Message(e));
        private static object O10() => Result.Of(static () => throw new InvalidOperationException("boom"), static e => Message(e));
        private static object O11() => Result.Of<int, string>(null, static e => Message(e));
        private static object O12() => Result.Of((Func<int>)null, static e => Message(e));
        private static object O13() => Result.Of(static () => One(), (Func<Exception, string>)null);
        private static object O14() => Result.Of<int, string>(static () => One(), null);
        private static object O15() => Result.Of<int, string>(static () => One(), default);
        private static object O16() => Result.Of(static () => OneTask(), static e => Message(e));
        private static object O17() => Result.Of(OneTask, Message);
        private static object O18() => Result.Of<int, string>(OneTask, Message);
        private static object O19() => Result.Of((Func<$T<int>>)OneTask, Message);
        private static object O20() => Result.Of(static async () => await OneTask(), static e => Message(e));
        private static object O21() => Result.Of($Func: static () => OneTask(), errorConverter: static e => Message(e));
        private static object O22() => Result.Of(static () => CancelTask0(), static e => Message(e));
        private static object O23() => Result.Of(static () => ThrowCancelTask0(), static e => Message(e));
        private static object O24() { Func<Func<int>, Func<Exception, string>, Result<int, string>> of = Result.Of; return of(One, Message); }

        // ---- M: MapSafe as it is called today.
        private static object M01() => R.MapSafe(static x => x + 1, static e => Message(e));
        private static object M02() => R.MapSafe(Inc, Message);
        private static object M03() => R.MapSafe<int, int, string>(Inc, Message);
        private static object M04() => R.MapSafe(selector: static x => x + 1, errorHandler: static e => Message(e));
        private static object M05() => R.MapSafe(errorHandler: static e => Message(e), selector: static x => x + 1);
        private static object M06() { var bonus = 2; return R.MapSafe(x => x + bonus, e => Message(e) + bonus); }
        private static object M07() => ResultExtensions.MapSafe(R, static x => x + 1, static e => Message(e));
        private static object M08() => R.MapSafe(static x => Throw(x), static e => Message(e));
        private static object M09() => R.MapSafe(static x => Cancel(x), static e => Message(e));
        private static object M10() => RF.MapSafe(static x => x + 1, static e => Message(e));
        private static object M11() => R.MapSafe<int, int, string>(static x => throw new InvalidOperationException("boom"), static e => Message(e));
        private static object M12() => R.MapSafe<int, int, string>(null, static e => Message(e));
        private static object M13() => R.MapSafe((Func<int, int>)null, static e => Message(e));
        private static object M14() => R.MapSafe(static x => x + 1, (Func<Exception, string>)null);
        private static object M15() => R.MapSafe<int, int, string>(static x => x + 1, null);
        private static object M16() => R.MapSafe<int, int, string>(static x => x + 1, default);
        private static object M17() => R.MapSafe(static x => IncTask(x), static e => Message(e));
        private static object M18() => R.MapSafe(IncTask, Message);
        private static object M19() => R.MapSafe(static async x => await IncTask(x), static e => Message(e));
        private static object M20() => R.MapSafe(asyncSelector: static x => IncTask(x), errorHandler: static e => Message(e));
        private static object M21() => TR().MapSafe(static x => x + 1, static e => Message(e));
        private static object M22() => TR().MapSafe(Inc, Message);
        private static object M23() => TR().MapSafe(static x => IncTask(x), static e => Message(e));
        private static object M24() => TR().MapSafe(IncTask, Message);
        private static object M25() => TR().MapSafe(static async x => await IncTask(x), static e => Message(e));
        private static object M26() => TR().MapSafe(asyncSelector: static x => IncTask(x), errorHandler: static e => Message(e));
        private static object M27() => TRF().MapSafe(static x => IncTask(x), static e => Message(e));
        private static object M28() => R.MapSafe(static x => CancelTask(x), static e => Message(e));
        private static object M29() => TR().MapSafe(static x => CancelTask(x), static e => Message(e));
        private static object M30() => TR().MapSafe(static x => Cancel(x), static e => Message(e));
        private static object M31() => TR().MapSafe(static x => ThrowCancelTask(x), static e => Message(e));
        private static object M32() => TR().MapSafe(static x => FaultTask(x), static e => Message(e));
        private static object M33() => ResultExtensions.MapSafe(TR(), static x => IncTask(x), static e => Message(e));
        private static object M34() => TR().MapSafe<int, int, string>(null, static e => Message(e));
        private static object M35() { Func<Result<int, string>, Func<int, int>, Func<Exception, string>, Result<int, string>> map = ResultExtensions.MapSafe; return map(R, Inc, Message); }

        // ---- B: BindSafe as it is called today.
        private static object B01() => R.BindSafe(static x => Half(x), static e => Message(e));
        private static object B02() => R.BindSafe(Half, Message);
        private static object B03() => R.BindSafe<int, int, string>(Half, Message);
        private static object B04() => R.BindSafe(binder: static x => Half(x), errorHandler: static e => Message(e));
        private static object B05() => R.BindSafe(errorHandler: static e => Message(e), binder: static x => Half(x));
        private static object B06() { var bonus = 2; return R.BindSafe(x => Half(x + bonus), e => Message(e) + bonus); }
        private static object B07() => ResultExtensions.BindSafe(R, static x => Half(x), static e => Message(e));
        private static object B08() => R.BindSafe(static x => HalfCancel(x), static e => Message(e));
        private static object B09() => RF.BindSafe(static x => Half(x), static e => Message(e));
        private static object B10() => R.BindSafe<int, int, string>(static x => throw new InvalidOperationException("boom"), static e => Message(e));
        private static object B11() => R.BindSafe<int, int, string>(null, static e => Message(e));
        private static object B12() => R.BindSafe<int, int, string>(static x => Half(x), null);
        private static object B13() => R.BindSafe<int, int, string>(static x => Half(x), default);
        private static object B14() => R.BindSafe(static x => HalfTask(x), static e => Message(e));
        private static object B15() => R.BindSafe(HalfTask, Message);
        private static object B16() => R.BindSafe(static async x => await HalfTask(x), static e => Message(e));
        private static object B17() => R.BindSafe(asyncBinder: static x => HalfTask(x), errorHandler: static e => Message(e));
        private static object B18() => TR().BindSafe(static x => Half(x), static e => Message(e));
        private static object B19() => TR().BindSafe(Half, Message);
        private static object B20() => TR().BindSafe(static x => HalfTask(x), static e => Message(e));
        private static object B21() => TR().BindSafe(HalfTask, Message);
        private static object B22() => TR().BindSafe(static async x => await HalfTask(x), static e => Message(e));
        private static object B23() => TR().BindSafe(asyncBinder: static x => HalfTask(x), errorHandler: static e => Message(e));
        private static object B24() => R.BindSafe(static x => HalfCancelTask(x), static e => Message(e));
        private static object B25() => TR().BindSafe(static x => HalfCancelTask(x), static e => Message(e));
        private static object B26() => TR().BindSafe(static x => HalfCancel(x), static e => Message(e));

        // ---- T: TapSafe as it is called today.
        private static object T01() => R.TapSafe(static x => Log(x), static e => Message(e));
        private static object T02() => R.TapSafe(static () => Log0(), static e => Message(e));
        private static object T03() => R.TapSafe(Log, Message);
        private static object T04() => R.TapSafe(Log0, Message);
        private static object T05() => R.TapSafe<int, string>(Log, Message);
        private static object T06() => R.TapSafe(action: static x => Log(x), errorHandler: static e => Message(e));
        private static object T07() => R.TapSafe(errorHandler: static e => Message(e), action: static x => Log(x));
        private static object T08() { var bonus = 2; return R.TapSafe(x => Log(x + bonus), e => Message(e) + bonus); }
        private static object T09() => ResultExtensions.TapSafe(R, static x => Log(x), static e => Message(e));
        private static object T10() => R.TapSafe(static x => LogCancel(x), static e => Message(e));
        private static object T11() => R.TapSafe(static () => LogCancel0(), static e => Message(e));
        private static object T12() => RF.TapSafe(static x => Log(x), static e => Message(e));
        private static object T13() => R.TapSafe(static x => { Log(x); }, static e => Message(e));
        private static object T14() => R.TapSafe(static x => throw new InvalidOperationException("boom"), static e => Message(e));
        private static object T15() => R.TapSafe<int, string>(null, static e => Message(e));
        private static object T16() => R.TapSafe((Action<int>)null, static e => Message(e));
        private static object T17() => R.TapSafe<int, string>(static x => Log(x), null);
        private static object T18() => R.TapSafe<int, string>(static x => Log(x), default);
        private static void T19() { R.TapSafe(static x => Log(x), static e => Message(e)); }
        private static object T20() => R.TapSafe(static x => LogTask(x), static e => Message(e));
        private static object T21() => R.TapSafe(static () => LogTask0(), static e => Message(e));
        private static object T22() => R.TapSafe(LogTask, Message);
        private static object T23() => R.TapSafe(LogTask0, Message);
        private static object T24() => R.TapSafe(static async x => await LogTask(x), static e => Message(e));
        private static object T25() => R.TapSafe(asyncAction: static x => LogTask(x), errorHandler: static e => Message(e));
        private static object T26() => TR().TapSafe(static x => Log(x), static e => Message(e));
        private static object T27() => TR().TapSafe(static () => Log0(), static e => Message(e));
        private static object T28() => TR().TapSafe(Log, Message);
        private static object T29() => TR().TapSafe(static x => LogTask(x), static e => Message(e));
        private static object T30() => TR().TapSafe(static () => LogTask0(), static e => Message(e));
        private static object T31() => TR().TapSafe(LogTask, Message);
        private static object T32() => TR().TapSafe(static async x => await LogTask(x), static e => Message(e));
        private static object T33() => TR().TapSafe(asyncAction: static x => LogTask(x), errorHandler: static e => Message(e));
        private static object T34() => R.TapSafe(static x => LogCancelTask(x), static e => Message(e));
        private static object T35() => TR().TapSafe(static x => LogCancelTask(x), static e => Message(e));
        private static object T36() => TR().TapSafe(static () => LogCancelTask0(), static e => Message(e));
        private static object T37() => TR().TapSafe(static x => LogCancel(x), static e => Message(e));
        private static void T38() { TR().TapSafe(static async x => await LogTask(x), static e => Message(e)); }

        // ---- N: the overloads with a policy. They do not compile against the release.
        private static object N01() => Result.Of(static () => One(), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N02() => Result.Of(static () => Cancel0(), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N03() => Result.Of(static () => Cancel0(), static e => Message(e), CatchPolicy.IncludeCancellation);
        private static object N04() => Result.Of(static () => Throw0(), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N05() => Result.Of(One, Message, CatchPolicy.PropagateCancellation);
        private static object N06() => Result.Of(static () => One(), static e => Message(e), default);
        private static object N07() => Result.Of(func: static () => One(), errorConverter: static e => Message(e), policy: CatchPolicy.PropagateCancellation);
        private static object N08() => Result.Of(static () => CancelTask0(), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N09() => Result.Of(static () => ThrowCancelTask0(), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N10() => Result.Of(static async () => await OneTask(), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N11() => Result.Of(static () => CancelTask0(), static e => Message(e), CatchPolicy.IncludeCancellation);
        private static object N12() => R.MapSafe(static x => Cancel(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N13() => R.MapSafe(Inc, Message, CatchPolicy.PropagateCancellation);
        private static object N14() => R.MapSafe(selector: static x => x + 1, errorHandler: static e => Message(e), policy: CatchPolicy.PropagateCancellation);
        private static object N15() => R.MapSafe(static x => CancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N16() => TR().MapSafe(static x => Cancel(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N17() => TR().MapSafe(static x => CancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N18() => TR().MapSafe(static x => ThrowCancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N19() => TR().MapSafe(static x => FaultTask(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N20() => TR().MapSafe(IncTask, Message, CatchPolicy.PropagateCancellation);
        private static object N21() => R.BindSafe(static x => HalfCancel(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N22() => R.BindSafe(Half, Message, CatchPolicy.PropagateCancellation);
        private static object N23() => R.BindSafe(static x => HalfCancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N24() => TR().BindSafe(static x => HalfCancel(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N25() => TR().BindSafe(static x => HalfCancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N26() => R.TapSafe(static x => LogCancel(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N27() => R.TapSafe(static () => LogCancel0(), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N28() => R.TapSafe(Log, Message, CatchPolicy.PropagateCancellation);
        private static object N29() => R.TapSafe(static x => LogCancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N30() => R.TapSafe(static () => LogCancelTask0(), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N31() => TR().TapSafe(static x => LogCancel(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N32() => TR().TapSafe(static () => LogCancel0(), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N33() => TR().TapSafe(static x => LogCancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N34() => TR().TapSafe(static () => LogCancelTask0(), static e => Message(e), CatchPolicy.PropagateCancellation);
        private static object N35() => TR().TapSafe(static async x => await LogTask(x), static e => Message(e), CatchPolicy.PropagateCancellation);

        // ---- U: a user's own extension with a third argument (Shared.cs). MapSafe is declared farther from these sites
        // than NOPE's namespace is imported, BindSafe nearer, TapSafe at the same level.
        private static object U01() => R.MapSafe(Inc, Message, 0); // D1
        private static object U02() => R.MapSafe(static x => x + 1, static e => Message(e), default); // D1
        private static object U03() { const int None = 0; return R.MapSafe(Inc, Message, None); } // D1
        private static object U04() => R.MapSafe(Inc, Message, 3);
        private static object U05() { var retries = 0; return R.MapSafe(Inc, Message, retries); }
        private static object U06() => R.MapSafe(Inc, Message, retries: 0);
        private static object U07() => FarUserExtensions.MapSafe(R, Inc, Message, 0);
        private static object U08() => R.BindSafe(Half, Message, 0);
        private static object U09() => R.BindSafe(static x => Half(x), static e => Message(e), default);
        private static object U10() => R.BindSafe(Half, Message, 3);
        private static object U11() => R.TapSafe(Log, Message, 0);
        private static object U12() => R.TapSafe(static x => Log(x), static e => Message(e), default); // D2
        private static object U13() => R.TapSafe(Log, Message, 3);
        private static object U14() { var retries = 0; return R.TapSafe(Log, Message, retries); }
        private static object U15() => R.TapSafe(static x => Log(x), static e => Message(e), default(int));
        private static object U16() => R.TapSafe(Log, Message, retries: default);
        private static object U17() => R.TapSafe(Log0, Message, 0); // D2
        private static object U18() => R.TapSafe(static () => Log0(), static e => Message(e), default); // D2
        private static object U19() => R.TapSafe(Log0, Message, 0f);
        private static object U20() => R.TapSafe(Log0, Message, 0.5f);
        private static object U21() => R.TapSafe(Log0, Message, delaySeconds: 0);
        private static object U22() => R.MapSafe(Inc, Message, 0f); // D1
        private static object U23() => R.MapSafe(Inc, Message, 0.5f);
        private static object U24() => R.MapSafe(Inc, Message, default(int)); // D1
        private static object U25() => R.TapSafe(Log, Message, 0f);
        // Same-level helpers that silently rebind (D1): a supertype of CatchPolicy (object), a trailing optional
        // parameter, and a `this in` receiver; plus a plain same-level CancellationToken helper (D2 on `default`).
        private static object U26() => TR().MapSafe(Inc, Message, 0); // D1
        private static object U27() => TR().MapSafe(Inc, Message, default); // D1
        private static object U28() => TR().MapSafe(Inc, Message, null);
        private static object U29() => TR().MapSafe(Inc, Message, (object)0);
        private static object U30() => TR().MapSafe(Inc, Message, context: 0);
        private static object U31() => TR().BindSafe(Half, Message, 0); // D1
        private static object U32() => TR().BindSafe(Half, Message, default); // D1
        private static object U33() => TR().BindSafe(Half, Message, 0f);
        private static object U34() => TR().BindSafe(Half, Message, delaySeconds: 0);
        private static object U35() => R.TapSafe(LogTask, Message, default); // D1
        private static object U36() => R.TapSafe(LogTask, Message, CancellationToken.None);
        private static object U37() => R.TapSafe(LogTask0, Message, default); // D2
        private static object U38() => R.TapSafe(LogTask0, Message, CancellationToken.None);
    }
}
