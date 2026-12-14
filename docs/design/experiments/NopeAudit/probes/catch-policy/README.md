# Probe: what the overloads with a `CatchPolicy` change for code written against the last release

Evidence for the opt-in cancellation policy of `Result.Of`, `MapSafe`, `BindSafe` and `TapSafe` (#106): no call of
NOPE's own API that compiles against the last release, or against `develop` before #106, changes the overload it binds
or what it does.

**Question.** #106 adds, next to every overload of `Result.Of`, `MapSafe`, `BindSafe` and `TapSafe`, one that takes a
`CatchPolicy` as its last parameter: 5 synchronous ones and 13 per backend. The existing overloads keep their
signatures. Can a call that compiles today bind one of the new overloads, or stop compiling?

**Method.** As in [`../async-state`](../async-state/README.md), whose compiler and runner this probe copies.
`Program.cs` compiles the call sites of `Sites/CallSites.cs` with Roslyn at C# 9 (Unity's language version) against the
package sources of another commit (`git archive`; the tag v1.8.0 unless `run.sh` gets another) and of the working
tree, with each define set: `NOPE_UNITASK`, `NOPE_AWAITABLE` (against the behavioral Awaitable double of
`dotnet/src/UnityEngine.AwaitableDouble`) and both. `NOPE_SYNC_FAST_PATH` is on with UniTask, as in a player. The sites
are a template expanded once per backend (`$T` is `UniTask` or `Awaitable`, `$Func` the name of `Result.Of`'s task
callback); with both defines both expansions are compiled. For each site it records the compiler errors or the
overload the call binds (by its declaration: name, parameter types and names). Then it compiles the sites that have no
error again, runs each one, awaits what it returns, and records the value and the callbacks that ran. A site that
compiles against both copies must bind the same overload and run the same way, and none may stop compiling. The only
exceptions are sites that call **a user's own extension** named like NOPE's with a third argument, marked D1 and D2
(below). `run.sh` exits 1 otherwise.

| File | What it holds |
|---|---|
| `Sites/CallSites.cs` | The call sites, one per method, by group (below). |
| `Sites/Shared.cs`, `Sites/UniTaskHelpers.cs`, `Sites/AwaitableHelpers.cs` | Receivers and callbacks (every callback records its call), and the user's own extensions. |
| `Program.cs`, `Probe.csproj` | The compiler and runner. |
| `run.sh` | Extracts the other commit, runs the probe, writes `results.md` and `details.txt` (every binding and run; not committed). |

```sh
docs/design/experiments/NopeAudit/probes/catch-policy/run.sh                  # against v1.8.0
docs/design/experiments/NopeAudit/probes/catch-policy/run.sh origin/develop   # against another commit
```

The groups: **O** `Result.Of`, **M** `MapSafe`, **B** `BindSafe` and **T** `TapSafe` as they are called today; **N** the
overloads with a policy; **U** a user's own extension with a third argument. O, M, B and T each have lambdas, `static`
lambdas, capturing lambdas, method groups, explicit type arguments, named arguments in both orders, the static-call
form, an untyped and a typed `null`, `default`, a lambda that only throws, a callback that throws, one that throws an
`OperationCanceledException` and one whose task is canceled, on a plain receiver and on a task receiver, with a
synchronous callback and with one that returns a task (`async` or not), and the method converted to a delegate (O24,
M35).

The sites are in the namespace `Game`, which imports `NOPE.Runtime.Core.Result` inside its block. That gives the three
distances a user's own extension can have: `BindSafe(…, int retries)` in `Game` itself, which the compiler finds
before NOPE's; in `UserLibrary`, imported next to NOPE's at the same level, `TapSafe(…, int retries)`,
`TapSafe(Action, …, float delaySeconds)`, `TapSafe(…, CancellationToken ct)`, and the three same-level shapes that
still silently rebind (`MapSafe(…, object context)`, `BindSafe(…, float delaySeconds, string tag = null)`, and
`TapSafe(this in Result<T, E>, …, CancellationToken ct)`); and `MapSafe(…, int retries)` / `MapSafe(…, float delaySeconds)`
in the global namespace, which the compiler reaches only when nothing of NOPE's takes the call.

**Result against v1.8.0** (.NET SDK 9.0.202, Microsoft.CodeAnalysis.CSharp 4.12.0, macOS arm64; 196 sites, 4 cells
per site: each backend alone, then each backend's sites with both defines). **The run against `develop` before #106**
(`99985876`, the merge of #338) **gives the same table**, cell for cell.

| Site | Call (`$T`: UniTask or Awaitable) | UniTask | Awaitable | Both defines, UniTask site | Both defines, Awaitable site |
|---|---|---|---|---|---|
| O01 | `Result.Of(static () => One(), static e => Message(e))` | same | same | same | same |
| O02 | `Result.Of(One, Message)` | same | same | same | same |
| O03 | `Result.Of<int, string>(One, Message)` | same | same | same | same |
| O04 | `Result.Of(func: static () => One(), errorConverter: static e => Message(e))` | same | same | same | same |
| O05 | `Result.Of(errorConverter: static e => Message(e), func: static () => One())` | same | same | same | same |
| O06 | `Result.Of(() => One() + bonus, e => Message(e) + bonus)` | same | same | same | same |
| O07 | `Result.Of(static () => Throw0(), static e => Message(e))` | same | same | same | same |
| O08 | `Result.Of(static () => Cancel0(), static e => Message(e))` | same | same | same | same |
| O09 | `Result.Of<int, string>(static () => throw new InvalidOperationException("boom"), static e => Message(e))` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| O10 | `Result.Of(static () => throw new InvalidOperationException("boom"), static e => Message(e))` | same error CS0411, other candidates | same error CS0411, other candidates | same error CS0411, other candidates | same error CS0411, other candidates |
| O11 | `Result.Of<int, string>(null, static e => Message(e))` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| O12 | `Result.Of((Func<int>)null, static e => Message(e))` | same | same | same | same |
| O13 | `Result.Of(static () => One(), (Func<Exception, string>)null)` | same | same | same | same |
| O14 | `Result.Of<int, string>(static () => One(), null)` | same | same | same | same |
| O15 | `Result.Of<int, string>(static () => One(), default)` | same | same | same | same |
| O16 | `Result.Of(static () => OneTask(), static e => Message(e))` | same | same | same | same |
| O17 | `Result.Of(OneTask, Message)` | same | same | same | same |
| O18 | `Result.Of<int, string>(OneTask, Message)` | same | same | same | same |
| O19 | `Result.Of((Func<$T<int>>)OneTask, Message)` | same | same | same | same |
| O20 | `Result.Of(static async () => await OneTask(), static e => Message(e))` | same | same | same error CS0121, other candidates | same error CS0121, other candidates |
| O21 | `Result.Of($Func: static () => OneTask(), errorConverter: static e => Message(e))` | same | same | same | same |
| O22 | `Result.Of(static () => CancelTask0(), static e => Message(e))` | same | same | same | same |
| O23 | `Result.Of(static () => ThrowCancelTask0(), static e => Message(e))` | same | same | same | same |
| O24 | `of(One, Message)` | same | same | same | same |
| M01 | `R.MapSafe(static x => x + 1, static e => Message(e))` | same | same | same | same |
| M02 | `R.MapSafe(Inc, Message)` | same | same | same | same |
| M03 | `R.MapSafe<int, int, string>(Inc, Message)` | same | same | same | same |
| M04 | `R.MapSafe(selector: static x => x + 1, errorHandler: static e => Message(e))` | same | same | same | same |
| M05 | `R.MapSafe(errorHandler: static e => Message(e), selector: static x => x + 1)` | same | same | same | same |
| M06 | `R.MapSafe(x => x + bonus, e => Message(e) + bonus)` | same | same | same | same |
| M07 | `ResultExtensions.MapSafe(R, static x => x + 1, static e => Message(e))` | same | same | same | same |
| M08 | `R.MapSafe(static x => Throw(x), static e => Message(e))` | same | same | same | same |
| M09 | `R.MapSafe(static x => Cancel(x), static e => Message(e))` | same | same | same | same |
| M10 | `RF.MapSafe(static x => x + 1, static e => Message(e))` | same | same | same | same |
| M11 | `R.MapSafe<int, int, string>(static x => throw new InvalidOperationException("boom"), static e => Message(e))` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| M12 | `R.MapSafe<int, int, string>(null, static e => Message(e))` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| M13 | `R.MapSafe((Func<int, int>)null, static e => Message(e))` | same | same | same | same |
| M14 | `R.MapSafe(static x => x + 1, (Func<Exception, string>)null)` | same | same | same | same |
| M15 | `R.MapSafe<int, int, string>(static x => x + 1, null)` | same | same | same | same |
| M16 | `R.MapSafe<int, int, string>(static x => x + 1, default)` | same | same | same | same |
| M17 | `R.MapSafe(static x => IncTask(x), static e => Message(e))` | same | same | same | same |
| M18 | `R.MapSafe(IncTask, Message)` | same | same | same | same |
| M19 | `R.MapSafe(static async x => await IncTask(x), static e => Message(e))` | same | same | same error CS0121, other candidates | same error CS0121, other candidates |
| M20 | `R.MapSafe(asyncSelector: static x => IncTask(x), errorHandler: static e => Message(e))` | same | same | same | same |
| M21 | `TR().MapSafe(static x => x + 1, static e => Message(e))` | same | same | same | same |
| M22 | `TR().MapSafe(Inc, Message)` | same | same | same | same |
| M23 | `TR().MapSafe(static x => IncTask(x), static e => Message(e))` | same | same | same | same |
| M24 | `TR().MapSafe(IncTask, Message)` | same | same | same | same |
| M25 | `TR().MapSafe(static async x => await IncTask(x), static e => Message(e))` | same | same | same | same |
| M26 | `TR().MapSafe(asyncSelector: static x => IncTask(x), errorHandler: static e => Message(e))` | same | same | same | same |
| M27 | `TRF().MapSafe(static x => IncTask(x), static e => Message(e))` | same | same | same | same |
| M28 | `R.MapSafe(static x => CancelTask(x), static e => Message(e))` | same | same | same | same |
| M29 | `TR().MapSafe(static x => CancelTask(x), static e => Message(e))` | same | same | same | same |
| M30 | `TR().MapSafe(static x => Cancel(x), static e => Message(e))` | same | same | same | same |
| M31 | `TR().MapSafe(static x => ThrowCancelTask(x), static e => Message(e))` | same | same | same | same |
| M32 | `TR().MapSafe(static x => FaultTask(x), static e => Message(e))` | same | same | same | same |
| M33 | `ResultExtensions.MapSafe(TR(), static x => IncTask(x), static e => Message(e))` | same | same | same | same |
| M34 | `TR().MapSafe<int, int, string>(null, static e => Message(e))` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| M35 | `map(R, Inc, Message)` | same | same | same | same |
| B01 | `R.BindSafe(static x => Half(x), static e => Message(e))` | same | same | same | same |
| B02 | `R.BindSafe(Half, Message)` | same | same | same | same |
| B03 | `R.BindSafe<int, int, string>(Half, Message)` | same | same | same | same |
| B04 | `R.BindSafe(binder: static x => Half(x), errorHandler: static e => Message(e))` | same | same | same | same |
| B05 | `R.BindSafe(errorHandler: static e => Message(e), binder: static x => Half(x))` | same | same | same | same |
| B06 | `R.BindSafe(x => Half(x + bonus), e => Message(e) + bonus)` | same | same | same | same |
| B07 | `ResultExtensions.BindSafe(R, static x => Half(x), static e => Message(e))` | same | same | same | same |
| B08 | `R.BindSafe(static x => HalfCancel(x), static e => Message(e))` | same | same | same | same |
| B09 | `RF.BindSafe(static x => Half(x), static e => Message(e))` | same | same | same | same |
| B10 | `R.BindSafe<int, int, string>(static x => throw new InvalidOperationException("boom"), static e => Message(e))` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| B11 | `R.BindSafe<int, int, string>(null, static e => Message(e))` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| B12 | `R.BindSafe<int, int, string>(static x => Half(x), null)` | same | same | same | same |
| B13 | `R.BindSafe<int, int, string>(static x => Half(x), default)` | same | same | same | same |
| B14 | `R.BindSafe(static x => HalfTask(x), static e => Message(e))` | same | same | same | same |
| B15 | `R.BindSafe(HalfTask, Message)` | same | same | same | same |
| B16 | `R.BindSafe(static async x => await HalfTask(x), static e => Message(e))` | same | same | same error CS0121, other candidates | same error CS0121, other candidates |
| B17 | `R.BindSafe(asyncBinder: static x => HalfTask(x), errorHandler: static e => Message(e))` | same | same | same | same |
| B18 | `TR().BindSafe(static x => Half(x), static e => Message(e))` | same | same | same | same |
| B19 | `TR().BindSafe(Half, Message)` | same | same | same | same |
| B20 | `TR().BindSafe(static x => HalfTask(x), static e => Message(e))` | same | same | same | same |
| B21 | `TR().BindSafe(HalfTask, Message)` | same | same | same | same |
| B22 | `TR().BindSafe(static async x => await HalfTask(x), static e => Message(e))` | same | same | same | same |
| B23 | `TR().BindSafe(asyncBinder: static x => HalfTask(x), errorHandler: static e => Message(e))` | same | same | same | same |
| B24 | `R.BindSafe(static x => HalfCancelTask(x), static e => Message(e))` | same | same | same | same |
| B25 | `TR().BindSafe(static x => HalfCancelTask(x), static e => Message(e))` | same | same | same | same |
| B26 | `TR().BindSafe(static x => HalfCancel(x), static e => Message(e))` | same | same | same | same |
| T01 | `R.TapSafe(static x => Log(x), static e => Message(e))` | same | same | same | same |
| T02 | `R.TapSafe(static () => Log0(), static e => Message(e))` | same | same | same | same |
| T03 | `R.TapSafe(Log, Message)` | same | same | same | same |
| T04 | `R.TapSafe(Log0, Message)` | same | same | same | same |
| T05 | `R.TapSafe<int, string>(Log, Message)` | same | same | same | same |
| T06 | `R.TapSafe(action: static x => Log(x), errorHandler: static e => Message(e))` | same | same | same | same |
| T07 | `R.TapSafe(errorHandler: static e => Message(e), action: static x => Log(x))` | same | same | same | same |
| T08 | `R.TapSafe(x => Log(x + bonus), e => Message(e) + bonus)` | same | same | same | same |
| T09 | `ResultExtensions.TapSafe(R, static x => Log(x), static e => Message(e))` | same | same | same | same |
| T10 | `R.TapSafe(static x => LogCancel(x), static e => Message(e))` | same | same | same | same |
| T11 | `R.TapSafe(static () => LogCancel0(), static e => Message(e))` | same | same | same | same |
| T12 | `RF.TapSafe(static x => Log(x), static e => Message(e))` | same | same | same | same |
| T13 | `R.TapSafe(static x => { Log(x); }, static e => Message(e))` | same | same | same | same |
| T14 | `R.TapSafe(static x => throw new InvalidOperationException("boom"), static e => Message(e))` | same | same | same error CS0121, other candidates | same error CS0121, other candidates |
| T15 | `R.TapSafe<int, string>(null, static e => Message(e))` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| T16 | `R.TapSafe((Action<int>)null, static e => Message(e))` | same | same | same | same |
| T17 | `R.TapSafe<int, string>(static x => Log(x), null)` | same | same | same | same |
| T18 | `R.TapSafe<int, string>(static x => Log(x), default)` | same | same | same | same |
| T19 | `R.TapSafe(static x => Log(x), static e => Message(e))` | same | same | same | same |
| T20 | `R.TapSafe(static x => LogTask(x), static e => Message(e))` | same | same | same | same |
| T21 | `R.TapSafe(static () => LogTask0(), static e => Message(e))` | same | same | same | same |
| T22 | `R.TapSafe(LogTask, Message)` | same | same | same | same |
| T23 | `R.TapSafe(LogTask0, Message)` | same | same | same | same |
| T24 | `R.TapSafe(static async x => await LogTask(x), static e => Message(e))` | same | same | same error CS0121 CS8821, other candidates | same error CS0121 CS8821, other candidates |
| T25 | `R.TapSafe(asyncAction: static x => LogTask(x), errorHandler: static e => Message(e))` | same | same | same | same |
| T26 | `TR().TapSafe(static x => Log(x), static e => Message(e))` | same | same | same | same |
| T27 | `TR().TapSafe(static () => Log0(), static e => Message(e))` | same | same | same | same |
| T28 | `TR().TapSafe(Log, Message)` | same | same | same | same |
| T29 | `TR().TapSafe(static x => LogTask(x), static e => Message(e))` | same | same | same | same |
| T30 | `TR().TapSafe(static () => LogTask0(), static e => Message(e))` | same | same | same | same |
| T31 | `TR().TapSafe(LogTask, Message)` | same | same | same | same |
| T32 | `TR().TapSafe(static async x => await LogTask(x), static e => Message(e))` | same | same | same | same |
| T33 | `TR().TapSafe(asyncAction: static x => LogTask(x), errorHandler: static e => Message(e))` | same | same | same | same |
| T34 | `R.TapSafe(static x => LogCancelTask(x), static e => Message(e))` | same | same | same | same |
| T35 | `TR().TapSafe(static x => LogCancelTask(x), static e => Message(e))` | same | same | same | same |
| T36 | `TR().TapSafe(static () => LogCancelTask0(), static e => Message(e))` | same | same | same | same |
| T37 | `TR().TapSafe(static x => LogCancel(x), static e => Message(e))` | same | same | same | same |
| T38 | `TR().TapSafe(static async x => await LogTask(x), static e => Message(e))` | same | same | same | same |
| N01 | `Result.Of(static () => One(), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N02 | `Result.Of(static () => Cancel0(), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N03 | `Result.Of(static () => Cancel0(), static e => Message(e), CatchPolicy.IncludeCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N04 | `Result.Of(static () => Throw0(), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N05 | `Result.Of(One, Message, CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N06 | `Result.Of(static () => One(), static e => Message(e), default)` | CS1501 → compiles (new API) | CS1501 → compiles (new API) | CS1501 → compiles (new API) | CS1501 → compiles (new API) |
| N07 | `Result.Of(func: static () => One(), errorConverter: static e => Message(e), policy: CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N08 | `Result.Of(static () => CancelTask0(), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N09 | `Result.Of(static () => ThrowCancelTask0(), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N10 | `Result.Of(static async () => await OneTask(), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → CS0121 | CS0103 → CS0121 |
| N11 | `Result.Of(static () => CancelTask0(), static e => Message(e), CatchPolicy.IncludeCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N12 | `R.MapSafe(static x => Cancel(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N13 | `R.MapSafe(Inc, Message, CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N14 | `R.MapSafe(selector: static x => x + 1, errorHandler: static e => Message(e), policy: CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N15 | `R.MapSafe(static x => CancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N16 | `TR().MapSafe(static x => Cancel(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N17 | `TR().MapSafe(static x => CancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N18 | `TR().MapSafe(static x => ThrowCancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N19 | `TR().MapSafe(static x => FaultTask(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N20 | `TR().MapSafe(IncTask, Message, CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N21 | `R.BindSafe(static x => HalfCancel(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N22 | `R.BindSafe(Half, Message, CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N23 | `R.BindSafe(static x => HalfCancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N24 | `TR().BindSafe(static x => HalfCancel(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N25 | `TR().BindSafe(static x => HalfCancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N26 | `R.TapSafe(static x => LogCancel(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N27 | `R.TapSafe(static () => LogCancel0(), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N28 | `R.TapSafe(Log, Message, CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N29 | `R.TapSafe(static x => LogCancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N30 | `R.TapSafe(static () => LogCancelTask0(), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N31 | `TR().TapSafe(static x => LogCancel(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N32 | `TR().TapSafe(static () => LogCancel0(), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N33 | `TR().TapSafe(static x => LogCancelTask(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N34 | `TR().TapSafe(static () => LogCancelTask0(), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| N35 | `TR().TapSafe(static async x => await LogTask(x), static e => Message(e), CatchPolicy.PropagateCancellation)` | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) | CS0103 → compiles (new API) |
| U01 | `R.MapSafe(Inc, Message, 0)` | rebinds (D1) | rebinds (D1) | rebinds (D1) | rebinds (D1) |
| U02 | `R.MapSafe(static x => x + 1, static e => Message(e), default)` | rebinds (D1) | rebinds (D1) | rebinds (D1) | rebinds (D1) |
| U03 | `R.MapSafe(Inc, Message, None)` | rebinds (D1) | rebinds (D1) | rebinds (D1) | rebinds (D1) |
| U04 | `R.MapSafe(Inc, Message, 3)` | same | same | same | same |
| U05 | `R.MapSafe(Inc, Message, retries)` | same | same | same | same |
| U06 | `R.MapSafe(Inc, Message, retries: 0)` | same | same | same | same |
| U07 | `FarUserExtensions.MapSafe(R, Inc, Message, 0)` | same | same | same | same |
| U08 | `R.BindSafe(Half, Message, 0)` | same | same | same | same |
| U09 | `R.BindSafe(static x => Half(x), static e => Message(e), default)` | same | same | same | same |
| U10 | `R.BindSafe(Half, Message, 3)` | same | same | same | same |
| U11 | `R.TapSafe(Log, Message, 0)` | same | same | same | same |
| U12 | `R.TapSafe(static x => Log(x), static e => Message(e), default)` | compiles → CS0121 (D2) | compiles → CS0121 (D2) | compiles → CS0121 (D2) | compiles → CS0121 (D2) |
| U13 | `R.TapSafe(Log, Message, 3)` | same | same | same | same |
| U14 | `R.TapSafe(Log, Message, retries)` | same | same | same | same |
| U15 | `R.TapSafe(static x => Log(x), static e => Message(e), default(int))` | same | same | same | same |
| U16 | `R.TapSafe(Log, Message, retries: default)` | same | same | same | same |
| U17 | `R.TapSafe(Log0, Message, 0)` | compiles → CS0121 (D2) | compiles → CS0121 (D2) | compiles → CS0121 (D2) | compiles → CS0121 (D2) |
| U18 | `R.TapSafe(static () => Log0(), static e => Message(e), default)` | compiles → CS0121 (D2) | compiles → CS0121 (D2) | compiles → CS0121 (D2) | compiles → CS0121 (D2) |
| U19 | `R.TapSafe(Log0, Message, 0f)` | same | same | same | same |
| U20 | `R.TapSafe(Log0, Message, 0.5f)` | same | same | same | same |
| U21 | `R.TapSafe(Log0, Message, delaySeconds: 0)` | same | same | same | same |
| U22 | `R.MapSafe(Inc, Message, 0f)` | rebinds (D1) | rebinds (D1) | rebinds (D1) | rebinds (D1) |
| U23 | `R.MapSafe(Inc, Message, 0.5f)` | same | same | same | same |
| U24 | `R.MapSafe(Inc, Message, default(int))` | rebinds (D1) | rebinds (D1) | rebinds (D1) | rebinds (D1) |
| U25 | `R.TapSafe(Log, Message, 0f)` | CS1503 → compiles (new API) | CS1503 → compiles (new API) | CS1503 → compiles (new API) | CS1503 → compiles (new API) |
| U26 | `TR().MapSafe(Inc, Message, 0)` | rebinds (D1) | rebinds (D1) | rebinds (D1) | rebinds (D1) |
| U27 | `TR().MapSafe(Inc, Message, default)` | rebinds (D1) | rebinds (D1) | rebinds (D1) | rebinds (D1) |
| U28 | `TR().MapSafe(Inc, Message, null)` | same | same | same | same |
| U29 | `TR().MapSafe(Inc, Message, (object)0)` | same | same | same | same |
| U30 | `TR().MapSafe(Inc, Message, context: 0)` | same | same | same | same |
| U31 | `TR().BindSafe(Half, Message, 0)` | rebinds (D1) | rebinds (D1) | rebinds (D1) | rebinds (D1) |
| U32 | `TR().BindSafe(Half, Message, default)` | rebinds (D1) | rebinds (D1) | rebinds (D1) | rebinds (D1) |
| U33 | `TR().BindSafe(Half, Message, 0f)` | same | same | same | same |
| U34 | `TR().BindSafe(Half, Message, delaySeconds: 0)` | same | same | same | same |
| U35 | `R.TapSafe(LogTask, Message, default)` | rebinds (D1) | rebinds (D1) | rebinds (D1) | rebinds (D1) |
| U36 | `R.TapSafe(LogTask, Message, CancellationToken.None)` | same | same | same | same |
| U37 | `R.TapSafe(LogTask0, Message, default)` | compiles → CS0121 (D2) | compiles → CS0121 (D2) | compiles → CS0121 (D2) | compiles → CS0121 (D2) |
| U38 | `R.TapSafe(LogTask0, Message, CancellationToken.None)` | same | same | same | same |

| Verdict | Cells |
|---|---:|
| CS0103 → CS0121 | 2 |
| CS0103 → compiles (new API) | 134 |
| CS1501 → compiles (new API) | 4 |
| CS1503 → compiles (new API) | 4 |
| compiles → CS0121 (D2) | 16 |
| rebinds (D1) | 40 |
| same | 538 |
| same error CS0121 CS8821, other candidates | 2 |
| same error CS0121, other candidates | 40 |
| same error CS0411, other candidates | 4 |

**Every call of NOPE's own API that compiles binds the same overload and runs the same way** (`same`: O, M, B and T,
538 cells with the U sites that keep the user's method). A new overload has one parameter more than every existing
overload of its name, so a call with two arguments cannot bind it. The calls that did not compile still fail with the
same error ("other candidates": the candidate list grew): a lambda that only throws and an untyped `null` callback,
which fit the synchronous and the task overload alike (O09 to O11, M11, M12, M34, B10, B11, T15), and with both
defines an `async` lambda on a plain receiver, which fits both backends (O20, M19, B16, T24, and T14, a lambda that
only throws; behavior-contract.md section 10). In particular a cancellation still becomes a failure in every existing
overload (O08, O22, O23, M09, M28 to M31, B08, B24 to B26, T10, T11, T34 to T37: #59).

**The new overloads** (N; before, CS0103 for `CatchPolicy`, or CS1501 for N06, whose third argument is `default`):

- With `CatchPolicy.PropagateCancellation`, a synchronous overload throws the callback's
  `OperationCanceledException` at the call and the handler does not run (N02, N12, N21, N26, N27); an asynchronous one
  returns a task that is canceled, whether the callback threw before it returned its task (N09, N18), returned a
  canceled task (N08, N15, N17, N23, N25, N29, N30, N33, N34), or was a synchronous callback on a task receiver (N16,
  N24, N31, N32). The handler does not run.
- Any other exception still becomes a failure through the handler (N04, N19), and with `IncludeCancellation` a
  cancellation becomes one too, as in the overload without a policy (N03, N11). `default` is `IncludeCancellation`
  (N06).
- With both defines an `async` lambda given to `Result.Of` with a policy is CS0121 (N10), as it is without one (O20).
- The policy overloads bind where a user's own three-argument method is in reach: its `int` does not take a
  `CatchPolicy` (N22 next to the user's `BindSafe`, N28 next to the user's `TapSafe`).

**A user's own extension with a third argument** (U). Before #106 no NOPE method of these names took three arguments,
so such a call could only bind the user's method. Now NOPE's overload competes for it when the third argument converts
to `CatchPolicy`. Two kinds of argument do: `default`, and a numeric constant zero, which the compiler converts to
every enum: `0`, `0f`, `default(int)`, a `const` whose value is zero. A variable, a non-zero constant and a named
argument do not reach NOPE's overload.

| The user's method is | Third argument | Outcome | Sites |
|---|---|---|---|
| found before NOPE's (in the caller's namespace) | any | the user's method, as before | U08 to U10 |
| imported at the same level as NOPE's | a constant zero of the parameter's own type (`0` or `default(int)` for an `int`, `0f` for a `float`), `null`, a variable, a non-zero constant, a typed value (`(object)0`, `CancellationToken.None`), a named argument | the user's method, as before: a conversion that changes nothing is the better one, or NOPE does not apply | U11, U13 to U16, U19 to U21, U28 to U30, U33, U34, U36, U38 |
| imported at the same level as NOPE's (unrelated 3rd parameter type, exact arity, by-value receiver) | `default`, or a constant zero of another type than the parameter's (`0` for a `float`) | **CS0121 (D2)** | U12, U17, U18, U37 |
| imported at the same level as NOPE's, and (a) its 3rd parameter is a supertype of `CatchPolicy` (`object`, `ValueType`, `Enum`, `IComparable`, `IFormattable`, `IConvertible`), (b) it omits a trailing optional parameter, or (c) its receiver is `this in Result<T, E>` | (a) `default` or any numeric constant zero (`0`, `0f`, …); (b) & (c) `default`, or a numeric constant zero of another type than the 3rd parameter (`0` for a `float`) | **binds NOPE's overload without a diagnostic (D1)**: `CatchPolicy` is a better conversion target than (a), and tie-breaking prefers NOPE over omitted optional parameters (b) or `this in` (c) | U26, U27, U31, U32, U35 |
| found after NOPE's (NOPE imported inside the caller's `namespace` block, or after a C# 10 file-scoped `namespace`, with the user's method outside it) | `default`, or a numeric constant zero (`0`, `0f`, `default(int)`, `const int None = 0`) | **binds NOPE's overload without a diagnostic (D1)**: the user's method no longer runs | U01 to U03, U22, U24 |
| found after NOPE's | a variable, a non-zero constant, a named argument, or the static-call form | the user's method, as before | U04 to U07, U23 |

A call that did not compile can compile now for the same reason: `R.TapSafe(Log, Message, 0f)` next to the user's
`TapSafe(…, int retries)` was CS1503 and now binds NOPE's overload with `IncludeCancellation` (U25).

The remedies: name the argument (`retries: 0`, `context: 0`), which picks the user's method because NOPE's parameter is
named `policy`; call the user's method as a static method; or rename it. In the same-level cases a value of the
parameter's own type is enough (`default(int)`, `0f`, `CancellationToken.None`, `(object)0`, or `null` instead of
`default` for a reference type). `docs/testing/behavior-contract.md`, section 10, and the CHANGELOG record both
outcomes.

**Not covered.** Analyzer diagnostics (the analyzer tests pin those); a build without a backend, where only the five
synchronous overloads exist and the same argument-count rule holds (the suites of `NOPE.Tests.Plain` call them);
reflection by name (`typeof(Result).GetMethod("Of")` now finds two methods in a build without a backend, as it found
two with a backend before).
