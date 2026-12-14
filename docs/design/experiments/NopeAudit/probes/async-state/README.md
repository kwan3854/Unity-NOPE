# Probe: what the asynchronous state overloads change for code written against the last release

Evidence for the state-passing overloads of the async shapes (#105, #212, #238): no call of NOPE's own API that
compiles against the last release changes the overload it binds or what it does.

**Question.** After 1.8.0, #238 adds overloads that take a state and an asynchronous callback, on a plain receiver and
on a task receiver, for `OrElse`, `TapError` and `Check` of `Result` and for `Map`, `Bind`, `Tap` and `Match` of
`Maybe`. Four of them replace overloads that 1.7.0 reserved for #105 (`[Obsolete(error: true)]`, #81): `TapError` and
`Maybe`'s `Map`, `Tap` and `Match` on a plain receiver. Can a call that compiles against v1.8.0 bind one of the new
overloads, or stop compiling?

**Method.** `Program.cs` compiles the call sites of `Sites/CallSites.cs` with Roslyn at C# 9 (Unity's language
version) against the package sources of a release (`git archive` of its tag; v1.8.0 unless `run.sh` gets another) and
of the working tree, with each define set: `NOPE_UNITASK`, `NOPE_AWAITABLE` (against the behavioral Awaitable double of
`dotnet/src/UnityEngine.AwaitableDouble`) and both. `NOPE_SYNC_FAST_PATH` is on with UniTask, as in a player. The sites
are a template expanded once per backend (`$T` is `UniTask` or `Awaitable`); with both defines both expansions are
compiled. For each site it records the compiler errors or the overload the call binds (by its declaration: name,
parameter types and names, `[Obsolete]`). Then it compiles the sites that have no error again, runs each one, awaits
what it returns, and records the value and the callbacks that ran with the state each got. A site that compiles
against both copies must bind the same overload and run the same way. The only other outcomes allowed for a call that
compiles against the release are the forms marked B3: a callback that fits the synchronous and the asynchronous
overload alike (an untyped `null`, `default`, a lambda that only throws or returns a target-typed `default`/`null`, or
a method group with one overload for each), given with a state, which fails with CS0121 once both overloads exist
(`docs/testing/behavior-contract.md`, section 10). `run.sh` exits 1 otherwise.

| File | What it holds |
|---|---|
| `Sites/CallSites.cs` | The call sites, one per method, by group (below). |
| `Sites/Shared.cs`, `Sites/UniTaskHelpers.cs`, `Sites/AwaitableHelpers.cs` | Receivers, states and callbacks; every callback records its call. |
| `Program.cs`, `Probe.csproj` | The compiler and runner. |
| `run.sh` | Extracts the release, runs the probe, writes `results.md` and `details.txt` (every binding and run; not committed). |

```sh
docs/design/experiments/NopeAudit/probes/async-state/run.sh           # against v1.8.0
docs/design/experiments/NopeAudit/probes/async-state/run.sh v1.7.0    # against another release
```

The groups: **Z** calls without a state; **R** the shapes reserved for #105, a task callback with a state on a plain
receiver; **K** the same verbs with a synchronous callback, or with the parameter names of the synchronous overloads;
**N** shapes that were not reserved; **H** callbacks that fit a synchronous and an asynchronous overload alike;
**T** a task receiver with a state and a synchronous callback (the 17 operators #212 names, five of them in 1.8.0), and
from T25 an untyped `null` there; **A** a task receiver with a state and a task callback. Each group has static and
capturing lambdas, `async` lambdas, statements and named arguments. Sites keep their names: the ones added for #238
continue each group's numbers (R23, K20, N14, H17, T25 and A29 onwards).

**Result against v1.8.0** (.NET SDK 9.0.202, Microsoft.CodeAnalysis.CSharp 4.12.0, macOS arm64; 225 sites, 4 cells
per site: each backend alone, then each backend's sites with both defines):

| Site | Call (`$T`: UniTask or Awaitable) | UniTask | Awaitable | Both defines, UniTask site | Both defines, Awaitable site |
|---|---|---|---|---|---|
| Z01 | `R.Map(static x => x + 1)` | same | same | same | same |
| Z02 | `R.Map(static x => Next(x, null))` | same | same | same | same |
| Z03 | `TR().Map(static x => x + 1)` | same | same | same | same |
| Z04 | `R.Tap(static x => Log(x, null))` | same | same | same | same |
| Z05 | `R.Ensure(static x => x > 0, "e")` | same | same | same | same |
| R01 | `R.Map(Ctx, static (x, c) => Next(x, c))` | same | same | same | same |
| R02 | `R.Map(Token, static async (x, c) => await Next(x, c))` | same | same | same error CS0121 | same error CS0121 |
| R03 | `R.Map(Ctx, (x, c) => Next(x + bonus, c))` | same | same | same | same |
| R04 | `R.Map(state: Ctx, asyncSelector: static (x, c) => Next(x, c))` | same | same | same | same |
| R05 | `R.Map(Ctx, (Func<int, Context, $T<int>>)Next)` | same | same | same | same |
| R06 | `R.Tap(Ctx, static (x, c) => Log(x, c))` | same | same | same | same |
| R07 | `R.Tap(Ctx, static (x, c) => Log(x, c))` | same | same | same | same |
| R08 | `R.Tap(Token, static async (x, c) => await Log(x, c))` | same | same | same error CS0121 | same error CS0121 |
| R09 | `R.Tap(Ctx, (x, c) => Log(x + bonus, c))` | same | same | same | same |
| R10 | `R.Tap(state: Ctx, asyncAction: static (x, c) => Log(x, c))` | same | same | same | same |
| R11 | `R.Match(Ctx, static (x, c) => Next(x, c), static (e, c) => Code(e, c))` | same | same | same | same |
| R12 | `RF.Match(Token, static async (x, c) => await Next(x, c), static async (e, c) => await Code(e, c))` | same | same | same error CS0121 | same error CS0121 |
| R13 | `RF.Match(Ctx, (x, c) => Next(x + bonus, c), (e, c) => Code(e + bonus, c))` | same | same | same | same |
| R14 | `R.Match(state: Ctx, onSuccess$Async: static (x, c) => Next(x, c), onFailure$Async: static (e, c) => Code(e, c))` | same | same | same | same |
| R15 | `RF.MapError(Ctx, static (e, c) => Code(e, c))` | same error CS0619 | same error CS0619 | same error CS0619 | same error CS0619 |
| R16 | `RF.MapError(Token, static async (e, c) => await Code(e, c))` | same error CS0619 | same error CS0619 | same error CS0121 | same error CS0121 |
| R17 | `R.Finally(Ctx, static (r, c) => Describe(r, c))` | same error CS0619 | same error CS0619 | same error CS0619 | same error CS0619 |
| R18 | `RF.TapError(Ctx, static (e, c) => Report(e, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R19 | `M.Map(Ctx, static (x, c) => Next(x, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R20 | `M.Tap(Ctx, static (x, c) => Log(x, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R21 | `M.Match(Ctx, static (x, c) => Next(x, c), static c => Zero(c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R22 | `Maybe<int>.None.ToResultWith(Ctx, static c => Missing(c))` | same error CS0619 | same error CS0619 | same error CS0619 | same error CS0619 |
| R23 | `RF.TapError(Token, static async (e, c) => await Report(e, c))` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| R24 | `RF.TapError(Ctx, (e, c) => Report(prefix + e, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R25 | `RF.TapError(state: Ctx, asyncAction: static (e, c) => Report(e, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R26 | `RF.TapError(Ctx, (Func<string, Context, $T>)Report)` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R27 | `M.Map(Token, static async (x, c) => await Next(x, c))` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| R28 | `M.Map(Ctx, (x, c) => Next(x + bonus, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R29 | `M.Map(state: Ctx, asyncSelector: static (x, c) => Next(x, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R30 | `M.Tap(Token, static async (x, c) => await Log(x, c))` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| R31 | `M.Tap(Ctx, (x, c) => Log(x + bonus, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R32 | `M.Tap(state: Ctx, asyncAction: static (x, c) => Log(x, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R33 | `Maybe<int>.None.Match(Token, static async (x, c) => await Next(x, c), static async c => await Zero(c))` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| R34 | `M.Match(Ctx, (x, c) => Next(x + bonus, c), c => Zero(c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R35 | `M.Match(state: Ctx, onValueAsync: static (x, c) => Next(x, c), onNoneAsync: static c => Zero(c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| K01 | `R.Map(Ctx, static (x, c) => P.Next(x, c))` | same | same | same | same |
| K02 | `R.Map(Ctx, (x, c) => x + bonus)` | same | same | same | same |
| K03 | `R.Map(Ctx, NextGroup)` | same | same | same | same |
| K04 | `R.Map((Context)null, static (x, c) => x)` | same | same | same | same |
| K05 | `R.Map(state: Ctx, selector: static (x, c) => Next(x, c))` | same | same | same | same |
| K06 | `R.Map(selector: static (x, c) => Next(x, c), state: Ctx)` | same | same | same | same |
| K07 | `R.Map(Ctx, (Func<int, Context, int>)NextGroup)` | same | same | same | same |
| K08 | `R.Tap(Ctx, static (x, c) => P.Log(x, c))` | same | same | same | same |
| K09 | `R.Tap(Ctx, static (x, c) => { Log(x, c); })` | same | same | same | same |
| K10 | `R.Tap(state: Ctx, action: static (x, c) => Log(x, c))` | same | same | same | same |
| K11 | `R.Match(Ctx, static (x, c) => x, static (e, c) => -1)` | same | same | same | same |
| K12 | `R.Match(state: Ctx, onSuccess: static (x, c) => Next(x, c), onFailure: static (e, c) => Code(e, c))` | same | same | same | same |
| K13 | `R.Bind(Ctx, static (x, c) => P.Half(x, c))` | same | same | same | same |
| K14 | `R.Bind(state: Ctx, binder: static (x, c) => P.Half(x, c))` | same | same | same | same |
| K15 | `R.Ensure(Ctx, static (x, c) => x > 0, "e")` | same | same | same | same |
| K16 | `R.Ensure(Ctx, PositiveGroup, "e")` | same | same | same | same |
| K17 | `R.Ensure(state: Ctx, predicate: static (x, c) => x > 0, error: "e")` | same | same | same | same |
| K18 | `RF.MapError(Ctx, static (e, c) => P.Code(e, c))` | same | same | same | same |
| K19 | `M.Map(Ctx, static (x, c) => P.Next(x, c))` | same | same | same | same |
| K20 | `RF.OrElse(Ctx, static c => Result<int, string>.Success(c.Bonus))` | same | same | same | same |
| K21 | `RF.OrElse(Ctx, c => Result<int, string>.Success(bonus))` | same | same | same | same |
| K22 | `RF.OrElse(state: Ctx, fallbackFunc: static c => Result<int, string>.Success(0))` | same | same | same | same |
| K23 | `RF.OrElse((Context)null, static c => Result<int, string>.Success(0))` | same | same | same | same |
| K24 | `RF.OrElse(Ctx, (Func<Context, Result<int, string>>)null)` | same | same | same | same |
| K25 | `RF.TapError(Ctx, static (e, c) => P.Report(e, c))` | same | same | same | same |
| K26 | `RF.TapError(Ctx, static (e, c) => { Report(e, c); })` | same | same | same | same |
| K27 | `RF.TapError(state: Ctx, action: static (e, c) => Report(e, c))` | same | same | same | same |
| K28 | `R.Check(Ctx, static (x, c) => P.Half(x, c))` | same | same | same | same |
| K29 | `R.Check(Ctx, (x, c) => P.Half(x + bonus, c))` | same | same | same | same |
| K30 | `R.Check(state: Ctx, binder: static (x, c) => P.Half(x, c))` | same | same | same | same |
| K31 | `R.Check<int, int, string, Context>(Ctx, (Func<int, Context, Result<int, string>>)null)` | same | same | same | same |
| K32 | `M.Map(state: Ctx, selector: static (x, c) => Next(x, c))` | same | same | same | same |
| K33 | `M.Map(Ctx, NextGroup)` | same | same | same | same |
| K34 | `M.Bind(Ctx, static (x, c) => Maybe<int>.From(P.Next(x, c)))` | same | same | same | same |
| K35 | `M.Bind(state: Ctx, binder: static (x, c) => Maybe<int>.From(P.Next(x, c)))` | same | same | same | same |
| K36 | `M.Tap(Ctx, static (x, c) => P.Log(x, c))` | same | same | same | same |
| K37 | `M.Tap(Ctx, static (x, c) => { Log(x, c); })` | same | same | same | same |
| K38 | `M.Tap(state: Ctx, action: static (x, c) => Log(x, c))` | same | same | same | same |
| K39 | `M.Match(Ctx, static (x, c) => x, static c => 0)` | same | same | same | same |
| K40 | `M.Match(state: Ctx, onValue: static (x, c) => Next(x, c), onNone: static c => Zero(c))` | same | same | same | same |
| N01 | `R.Bind(Ctx, static (x, c) => Half(x, c))` | same | same | same | same |
| N02 | `R.Bind(Token, static async (x, c) => await Half(x, c))` | same | same | same error CS0121 | same error CS0121 |
| N03 | `R.Bind(Ctx, (x, c) => Half(x + bonus, c))` | same | same | same | same |
| N04 | `R.Bind(state: Ctx, asyncBinder: static (x, c) => Half(x, c))` | same | same | same | same |
| N05 | `R.Ensure(Ctx, static (x, c) => Check(x, c), "e")` | same | same | same | same |
| N06 | `R.Ensure(Token, static async (x, c) => await Check(x, c), "e")` | same | same | same error CS0121 | same error CS0121 |
| N07 | `R.Ensure(Ctx, (x, c) => Check(x - min, c), "e")` | same | same | same | same |
| N08 | `R.Ensure(state: Ctx, asyncPredicate: static (x, c) => Check(x, c), error: "e")` | same | same | same | same |
| N09 | `RF.OrElse(Ctx, static c => Fallback(c))` | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) |
| N10 | `R.Check(Ctx, static (x, c) => Half(x, c))` | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) |
| N11 | `R.EnsureWith(Ctx, static (x, c) => Check(x, c), static (x, c) => "e")` | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 |
| N12 | `M.Bind(Ctx, static (x, c) => Some(x, c))` | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) |
| N13 | `M.Where(Ctx, static (x, c) => Check(x, c))` | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 |
| N14 | `RF.OrElse(Token, static async c => await Fallback(c))` | CS4010 → compiles (new API) | CS4010 → compiles (new API) | CS4010 → CS0121 | CS4010 → CS0121 |
| N15 | `RF.OrElse(Ctx, c => Fallback(ctx))` | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) |
| N16 | `RF.OrElse(state: Ctx, asyncFallbackFunc: static c => Fallback(c))` | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) |
| N17 | `RF.OrElse(Ctx, (Func<Context, $T<Result<int, string>>>)Fallback)` | CS1503 → compiles (new API) | CS1503 → compiles (new API) | CS1503 → compiles (new API) | CS1503 → compiles (new API) |
| N18 | `R.Check(Token, static async (x, c) => await Half(x, c))` | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → CS0121 | CS0411 → CS0121 |
| N19 | `R.Check(Ctx, (x, c) => Half(x + bonus, c))` | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) |
| N20 | `R.Check(state: Ctx, asyncBinder: static (x, c) => Half(x, c))` | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) |
| N21 | `M.Bind(Token, static async (x, c) => await Some(x, c))` | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → CS0121 | CS0411 → CS0121 |
| N22 | `M.Bind(Ctx, (x, c) => Some(x + bonus, c))` | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) |
| N23 | `M.Bind(state: Ctx, asyncBinder: static (x, c) => Some(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| H01 | `R.Ensure(Ctx, static (x, c) => throw new InvalidOperationException(), "e")` | same error CS0121 | same error CS0121 | same error CS0121 | same error CS0121 |
| H02 | `R.Ensure(Ctx, static (x, c) => { throw new InvalidOperationException(); }, "e")` | same error CS0121 | same error CS0121 | same error CS0121 | same error CS0121 |
| H03 | `R.Ensure(Ctx, null, "e")` | same error CS0121 | same error CS0121 | same error CS0121 | same error CS0121 |
| H04 | `R.Ensure(Ctx, default, "e")` | same error CS0121 | same error CS0121 | same error CS0121 | same error CS0121 |
| H05 | `R.Bind<int, int, string, Context>(Ctx, static (x, c) => throw new InvalidOperationException())` | same error CS0121 | same error CS0121 | same error CS0121 | same error CS0121 |
| H06 | `R.Bind<int, int, string, Context>(Ctx, null)` | same error CS0121 | same error CS0121 | same error CS0121 | same error CS0121 |
| H07 | `R.Bind(Ctx, static (x, c) => throw new InvalidOperationException())` | same error CS0411 | same error CS0411 | same error CS0411 | same error CS0411 |
| H08 | `R.Map<int, int, string, Context>(Ctx, static (x, c) => throw new InvalidOperationException())` | same error CS0121 | same error CS0121 | same error CS0121 | same error CS0121 |
| H09 | `R.Map<int, int, string, Context>(Ctx, null)` | same error CS0121 | same error CS0121 | same error CS0121 | same error CS0121 |
| H10 | `R.Tap(Ctx, static (x, c) => throw new InvalidOperationException())` | same | same | same error CS0121 | same error CS0121 |
| H11 | `R.Tap(Ctx, static (x, c) => throw new InvalidOperationException())` | same | same | same error CS0121 | same error CS0121 |
| H12 | `R.Tap(Ctx, static (x, c) => { throw new InvalidOperationException(); })` | same | same | same error CS0121 | same error CS0121 |
| H13 | `R.Tap(Ctx, null)` | same | same | same error CS0121 | same error CS0121 |
| H14 | `R.Match<int, string, int, Context>(Ctx, static (x, c) => throw new InvalidOperationException(), static (e, c) => throw new InvalidOperationException())` | same error CS0121 | same error CS0121 | same error CS0121 | same error CS0121 |
| H15 | `R.Match(Ctx, static (x, c) => x, static (e, c) => Code(e, c))` | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 |
| H16 | `R.Match(Ctx, static (x, c) => Next(x, c), static (e, c) => -1)` | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 |
| H17 | `RF.OrElse(Ctx, static c => throw new InvalidOperationException())` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H18 | `RF.OrElse(Ctx, static c => { throw new InvalidOperationException(); })` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H19 | `RF.OrElse(Ctx, null)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H20 | `RF.OrElse(Ctx, default)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H21 | `R.Check<int, int, string, Context>(Ctx, static (x, c) => throw new InvalidOperationException())` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H22 | `R.Check<int, int, string, Context>(Ctx, null)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H23 | `R.Check(Ctx, static (x, c) => throw new InvalidOperationException())` | same error CS0411, other candidates | same error CS0411, other candidates | same error CS0411, other candidates | same error CS0411, other candidates |
| H24 | `M.Bind<int, int, Context>(Ctx, static (x, c) => throw new InvalidOperationException())` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H25 | `M.Bind<int, int, Context>(Ctx, null)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H26 | `M.Bind(Ctx, static (x, c) => throw new InvalidOperationException())` | same error CS0411, other candidates | same error CS0411, other candidates | same error CS0411, other candidates | same error CS0411, other candidates |
| H27 | `RF.TapError(Ctx, static (e, c) => throw new InvalidOperationException())` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| H28 | `RF.TapError(Ctx, static (e, c) => { throw new InvalidOperationException(); })` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| H29 | `RF.TapError(Ctx, null)` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| H30 | `M.Map<int, int, Context>(Ctx, static (x, c) => throw new InvalidOperationException())` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| H31 | `M.Map<int, int, Context>(Ctx, null)` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| H32 | `M.Tap(Ctx, static (x, c) => throw new InvalidOperationException())` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| H33 | `M.Tap(Ctx, null)` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| H34 | `M.Match<int, int, Context>(Ctx, static (x, c) => throw new InvalidOperationException(), static c => throw new InvalidOperationException())` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| H35 | `M.Match(Ctx, static (x, c) => x, static c => Zero(c))` | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates |
| H36 | `M.Match(Ctx, static (x, c) => Next(x, c), static c => 0)` | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates |
| H37 | `RF.OrElse(Ctx, FallbackMixed)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H38 | `R.Check(Ctx, HalfMixed)` | same | same | same | same |
| H39 | `M.Bind(Ctx, SomeMixed)` | same | same | same | same |
| H40 | `RF.TapError(Ctx, ReportMixed)` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| H41 | `R.Check<int, int, string, Context>(Ctx, HalfMixed)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H42 | `M.Bind<int, int, Context>(Ctx, SomeMixed)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H43 | `RF.OrElse(Ctx, static c => default)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H44 | `R.Check<int, int, string, Context>(Ctx, static (x, c) => default)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H45 | `M.Bind<int, int, Context>(Ctx, static (x, c) => default)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H46 | `RF.OrElse(Ctx, static c => null)` | same | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H47 | `M.Tap(Ctx, LogMixed)` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| T01 | `TR().Map(Ctx, static (x, c) => P.Next(x, c))` | same | same | same | same |
| T02 | `TR().Map(Ctx, (x, c) => x + bonus)` | same | same | same | same |
| T03 | `TR().Map(state: Ctx, selector: static (x, c) => P.Next(x, c))` | same | same | same | same |
| T04 | `TR().Bind(Ctx, static (x, c) => P.Half(x, c))` | same | same | same | same |
| T05 | `TR().Bind(Ctx, (x, c) => P.Half(x + bonus, c))` | same | same | same | same |
| T06 | `TR().Tap(Ctx, static (x, c) => P.Log(x, c))` | same | same | same | same |
| T07 | `TR().Tap(Ctx, (x, c) => P.Log(x + bonus, c))` | same | same | same | same |
| T08 | `TR().Ensure(Ctx, static (x, c) => x > 0, "e")` | same | same | same | same |
| T09 | `TR().Ensure(Ctx, (x, c) => x > min, "e")` | same | same | same | same |
| T10 | `TR().Ensure(state: Ctx, predicate: static (x, c) => x > 0, error: "e")` | same | same | same | same |
| T11 | `TR().Match(Ctx, static (x, c) => x, static (e, c) => -1)` | same | same | same | same |
| T12 | `TRF().Match(Ctx, (x, c) => x + bonus, (e, c) => -bonus)` | same | same | same | same |
| T13 | `TR().EnsureWith(Ctx, static (x, c) => x > 0, static (x, c) => "e")` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T14 | `TRF().MapError(Ctx, static (e, c) => P.Code(e, c))` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T15 | `TRF().OrElse(Ctx, static c => Result<int, string>.Success(0))` | CS1929 → CS0029 CS1662 | CS1929 → CS0029 CS1662 | CS1929 → CS0029 CS1662 | CS1929 → CS0029 CS1662 |
| T16 | `TR().Finally(Ctx, static (r, c) => r.IsSuccess)` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T17 | `TRF().TapError(Ctx, static (e, c) => P.Report(e, c))` | CS1061 → CS0029 CS1662 | CS1061 → CS0029 CS1662 | CS1061 → CS0029 CS1662 | CS1061 → CS0029 CS1662 |
| T18 | `TR().Check(Ctx, static (x, c) => P.Half(x, c))` | CS1061 → CS0411 | CS1061 → CS0411 | CS1061 → CS0411 | CS1061 → CS0411 |
| T19 | `TM().Map(Ctx, static (x, c) => P.Next(x, c))` | CS1061 → CS0411 | CS1061 → CS0411 | CS1061 → CS0411 | CS1061 → CS0411 |
| T20 | `TM().Bind(Ctx, static (x, c) => Maybe<int>.From(x))` | CS1061 → CS0411 | CS1061 → CS0411 | CS1061 → CS0411 | CS1061 → CS0411 |
| T21 | `TM().Tap(Ctx, static (x, c) => P.Log(x, c))` | CS1061 → CS0029 CS1662 | CS1061 → CS0029 CS1662 | CS1061 → CS0029 CS1662 | CS1061 → CS0029 CS1662 |
| T22 | `TM().Where(Ctx, static (x, c) => x > 0)` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T23 | `TM().Match(Ctx, static (x, c) => x, static c => 0)` | CS1061 → CS0411 | CS1061 → CS0411 | CS1061 → CS0411 | CS1061 → CS0411 |
| T24 | `TMN().ToResultWith(Ctx, static c => "missing")` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T25 | `TRF().OrElse(Ctx, null)` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T26 | `TRF().TapError(Ctx, null)` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T27 | `TR().Check<int, int, string, Context>(Ctx, null)` | CS1929 → compiles (new API) | CS1929 → compiles (new API) | CS1929 → compiles (new API) | CS1929 → compiles (new API) |
| T28 | `TM().Map<int, int, Context>(Ctx, null)` | CS1929 → compiles (new API) | CS1929 → compiles (new API) | CS1929 → compiles (new API) | CS1929 → compiles (new API) |
| T29 | `TM().Bind<int, int, Context>(Ctx, null)` | CS1929 → compiles (new API) | CS1929 → compiles (new API) | CS1929 → compiles (new API) | CS1929 → compiles (new API) |
| T30 | `TM().Tap(Ctx, null)` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T31 | `TM().Match<int, int, Context>(Ctx, null, null)` | CS1929 → compiles (new API) | CS1929 → compiles (new API) | CS1929 → compiles (new API) | CS1929 → compiles (new API) |
| A01 | `TR().Map(Ctx, static (x, c) => Next(x, c))` | same | same | same | same |
| A02 | `TR().Map(Token, static async (x, c) => await Next(x, c))` | same | same | same | same |
| A03 | `TR().Map(Ctx, (x, c) => Next(x + bonus, c))` | same | same | same | same |
| A04 | `TR().Map(state: Ctx, asyncSelector: static (x, c) => Next(x, c))` | same | same | same | same |
| A05 | `TR().Bind(Ctx, static (x, c) => Half(x, c))` | same | same | same | same |
| A06 | `TR().Bind(Token, static async (x, c) => await Half(x, c))` | same | same | same | same |
| A07 | `TR().Bind(Ctx, (x, c) => Half(x + bonus, c))` | same | same | same | same |
| A08 | `TR().Tap(Ctx, static (x, c) => Log(x, c))` | same | same | same | same |
| A09 | `TR().Tap(Token, static async (x, c) => await Log(x, c))` | same | same | same | same |
| A10 | `TR().Tap(Ctx, (x, c) => Log(x + bonus, c))` | same | same | same | same |
| A11 | `TR().Ensure(Ctx, static (x, c) => Check(x, c), "e")` | same | same | same | same |
| A12 | `TR().Ensure(Token, static async (x, c) => await Check(x, c), "e")` | same | same | same | same |
| A13 | `TR().Ensure(state: Ctx, predicate$Async: static (x, c) => Check(x, c), error: "e")` | same | same | same | same |
| A14 | `TR().Match(Ctx, static (x, c) => Next(x, c), static (e, c) => Code(e, c))` | same | same | same | same |
| A15 | `TRF().Match(Token, static async (x, c) => await Next(x, c), static async (e, c) => await Code(e, c))` | same | same | same | same |
| A16 | `TR().Match(Ctx, (x, c) => Next(x + bonus, c), (e, c) => Code(e, c))` | same | same | same | same |
| A17 | `TR().Match(state: Ctx, onSuccess$Async: static (x, c) => Next(x, c), onFailure$Async: static (e, c) => Code(e, c))` | same | same | same | same |
| A18 | `TRF().MapError(Ctx, static (e, c) => Code(e, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A19 | `TR().Finally(Ctx, static (r, c) => Describe(r, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A20 | `TRF().TapError(Ctx, static (e, c) => Report(e, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A21 | `TRF().OrElse(Ctx, static c => Fallback(c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| A22 | `TR().Check(Ctx, static (x, c) => Half(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A23 | `TM().Map(Ctx, static (x, c) => Next(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A24 | `TM().Bind(Ctx, static (x, c) => Some(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A25 | `TM().Tap(Ctx, static (x, c) => Log(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A26 | `TM().Where(Ctx, static (x, c) => Check(x, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A27 | `TM().Match(Ctx, static (x, c) => Next(x, c), static c => Zero(c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A28 | `TMN().ToResultWith(Ctx, static c => Missing(c))` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| A29 | `TRF().TapError(Token, static async (e, c) => await Report(e, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A30 | `TRF().TapError(Ctx, (e, c) => Report(prefix + e, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| A31 | `TRF().TapError(state: Ctx, asyncAction: static (e, c) => Report(e, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A32 | `TRF().OrElse(Token, static async c => await Fallback(c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| A33 | `TRF().OrElse(Ctx, c => Fallback(ctx))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| A34 | `TRF().OrElse(state: Ctx, asyncFallbackFunc: static c => Fallback(c))` | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) |
| A35 | `TR().Check(Token, static async (x, c) => await Half(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A36 | `TR().Check(state: Ctx, asyncBinder: static (x, c) => Half(x, c))` | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) |
| A37 | `TM().Map(Token, static async (x, c) => await Next(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A38 | `TM().Map(state: Ctx, asyncSelector: static (x, c) => Next(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A39 | `TM().Bind(Token, static async (x, c) => await Some(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A40 | `TM().Bind(state: Ctx, asyncBinder: static (x, c) => Some(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A41 | `TM().Tap(Token, static async (x, c) => await Log(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A42 | `TM().Tap(state: Ctx, asyncAction: static (x, c) => Log(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A43 | `TMN().Match(Token, static async (x, c) => await Next(x, c), static async c => await Zero(c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A44 | `TM().Match(state: Ctx, onValueAsync: static (x, c) => Next(x, c), onNoneAsync: static c => Zero(c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |

| Verdict | Cells |
|---|---:|
| CS0029 CS1662 → compiles (new API) | 8 |
| CS0411 → CS0121 | 4 |
| CS0411 → compiles (new API) | 20 |
| CS0619 → compiles | 78 |
| CS1061 CS8821 → compiles (new API) | 72 |
| CS1061 → CS0029 CS1662 | 8 |
| CS1061 → CS0411 | 16 |
| CS1061 → compiles (new API) | 28 |
| CS1503 → compiles (new API) | 4 |
| CS1739 CS8821 → compiles (new API) | 16 |
| CS1929 → CS0029 CS1662 | 4 |
| CS1929 → compiles (new API) | 16 |
| CS4010 → CS0121 | 2 |
| CS4010 → compiles (new API) | 2 |
| compiles → CS0121 (B3) | 59 |
| same | 391 |
| same error CS0029 CS1662 | 16 |
| same error CS0029 CS1662, other candidates | 8 |
| same error CS0121 | 56 |
| same error CS0121, other candidates | 30 |
| same error CS0411 | 4 |
| same error CS0411, other candidates | 8 |
| same error CS0619 | 14 |
| same error CS1061 | 24 |
| same error CS1061 CS8821 | 12 |

Every call of NOPE's own API that compiles against v1.8.0 binds the same overload and runs the same way (`same`: Z,
K01 to K40, the shapes 1.8.0 shipped in R, N, T and A, H38, H39, and H46 with UniTask alone), except the B3 forms,
which now fail with CS0121:

- **compiles → CS0121 (B3)** (H17 to H22, H24, H25, H37, H41 to H46). `OrElse(state, …)` with a lambda that only
  throws (expression or block), returns a target-typed `default` (H43) or `null` under `Awaitable` (H46, where
  `Awaitable<T>` is a class and `Result<int, string>` converts implicitly from `null`; UniTask keeps the synchronous
  overload because `UniTask<T>` is a struct), an untyped `null` or `default` (H17 to H20), or a method group that has a
  synchronous and a task-returning overload (H37); `Check` and `Maybe`'s `Bind` with explicit type arguments and a
  lambda that only throws, returns a target-typed `default`, an untyped `null`, or a mixed method group (H21, H22, H24,
  H25, H41, H42, H44, H45). Each bound the synchronous overload in 1.8.0, whose behavior-contract.md section 10 says
  they would join `Ensure` and `Bind` here. Without type arguments the same untyped callbacks given to `Check` and
  `Maybe`'s `Bind` did not compile before and do not now (H23, H26: CS0411), and a mixed method group keeps the
  synchronous overload there when the synchronous member is the better match (H38, H39: the task overload infers no type
  argument from it).

The other differences are calls that did not compile against v1.8.0:

- **CS0619 → compiles** (R18 to R21, R23 to R35, H27 to H29, H32, H33, H40, H47): the reserved `TapError` and the
  reserved `Map`, `Tap` and `Match` of `Maybe` are now real, with the same signatures and parameter names. That includes
  `TapError` and `Maybe`'s `Tap` given a lambda that only throws, an untyped `null` or a method group with both
  overloads (H27 to H29, H32, H33, H40, H47), which fit the task overload better than the `Action` one (a callback that
  returns a value beats one that returns void): with one backend they compile and return a task that faults, or call
  the task-returning overload of the group; a method group with an `Action` and one backend's task overload (H40, H47)
  compiles with both defines as well. With both defines an `async` lambda (R23, R27, R30, R33), a lambda that only
  throws and an untyped `null` fit both backends' overloads and stay CS0121, as in 1.8.0. The other three reserved
  shapes keep their stubs (R15 to R17, R22: same error CS0619).
- **New API** (N09, N10, N12, N14 to N23, A20 to A25, A27, A29 to A44): `OrElse`, `Check` and `Maybe`'s `Bind` with a
  state and a task callback on a plain receiver, and the seven verbs on a task receiver with a task callback. Before,
  CS0029, CS0411, CS1061, CS1503, CS1739 or CS4010 (CS8821 is Roslyn's follow-up error for a static lambda that the
  failed call could not bind). With both defines an `async` lambda on a plain receiver (N14, N18, N21) fits the UniTask
  and the Awaitable overload and is CS0121, as an `async` lambda without a state already is.
- **An untyped `null` on a task receiver** (T25 to T31) compiles now and binds the asynchronous overload, the only
  state overload there; the task it returns faults with a `NullReferenceException`. Before, CS1061 or CS1929. When the
  overloads with a synchronous callback ship for these verbs (#238), the forms of `OrElse`, `Check`, `Map`, `Bind` and
  `Match` become CS0121 (B3), and `TapError` and `Tap` keep the asynchronous one; behavior-contract.md section 10 says
  so now.
- **Another error than before** (T15, T17 to T21, T23): a synchronous callback with a state on a task receiver, the
  shape of #212 that these verbs do not have yet. The call now finds the asynchronous overload and fails on the
  callback (CS0029, CS0411) instead of on the name (CS1061, CS1929).
- **Same error** for the shapes left for later (R15 to R17, R22, N11, N13, T13, T14, T16, T22, T24, A18, A19, A26, A28)
  and for the forms that were already errors (H01 to H09, H14 to H16, H23, H26, H30, H31, H34 to H36; "other
  candidates": the error is the same, the candidate list grew).

**The run of #105 and #212 against v1.7.0** (1.8.0: 127 sites) is this file at the tag `v1.8.0`. `run.sh v1.7.0`
repeats it with today's sites: the calls that compile against v1.7.0 bind and run the same, except the B3 forms of
1.8.0 (H01 to H06) and the ones above.

**Not covered.** Analyzer diagnostics (the analyzer tests pin those), and calls whose receiver or callback is of the
other backend than the defines (they do not depend on the defines; `BothDefinesCallSites.cs`, footnote 1).
