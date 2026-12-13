# Probe: what #105 and #212 change for code written against 1.7.0

Evidence for the state-passing overloads of the async shapes (#105, #212): no call of NOPE's own API that compiles
against v1.7.0 changes the overload it binds or what it does.

**Question.** 1.8.0 adds overloads that take a state and an asynchronous callback (#105: `Result.Map`, `Bind`, `Tap`,
`Ensure`, `Match` on a plain receiver and on a task receiver) and overloads on a task receiver that take a state and a
synchronous callback (#212, the same five verbs). Three of them replace the overloads that 1.7.0 reserved for #105
(`[Obsolete(error: true)]`, #81). Can a call that compiles against v1.7.0 bind one of the new overloads, or stop
compiling?

**Method.** `Program.cs` compiles the call sites of `Sites/CallSites.cs` with Roslyn at C# 9 (Unity's language
version) against the package sources of v1.7.0 (`git archive` of its tag) and of the working tree, with each define
set: `NOPE_UNITASK`, `NOPE_AWAITABLE` (against the behavioral Awaitable double of
`dotnet/src/UnityEngine.AwaitableDouble`) and both. `NOPE_SYNC_FAST_PATH` is on with UniTask, as in a player. The sites
are a template expanded once per backend (`$T` is `UniTask` or `Awaitable`); with both defines both expansions are
compiled. For each site it records the compiler errors or the overload the call binds (by its declaration: name,
parameter types and names, `[Obsolete]`). Then it compiles the sites that have no error again, runs each one, awaits
what it returns, and records the value and the callbacks that ran with the state each got. A site that compiles
against both copies must bind the same overload and run the same way. The only other outcomes allowed for a call that
compiles against v1.7.0 are the forms marked B3: an untyped `null`, `default` or throw-only callback given with a state
to `Ensure`, or to `Bind` with explicit type arguments, which now fits both overloads and fails with CS0121
(`docs/testing/behavior-contract.md`, section 10). `run.sh` exits 1 otherwise.

| File | What it holds |
|---|---|
| `Sites/CallSites.cs` | The call sites, one per method, by group (below). |
| `Sites/Shared.cs`, `Sites/UniTaskHelpers.cs`, `Sites/AwaitableHelpers.cs` | Receivers, states and callbacks; every callback records its call. |
| `Program.cs`, `Probe.csproj` | The compiler and runner. |
| `run.sh` | Extracts v1.7.0, runs the probe, writes `results.md` and `details.txt` (every binding and run; not committed). |

```sh
docs/design/experiments/NopeAudit/probes/async-state/run.sh
```

The groups: **Z** calls without a state; **R** the shapes reserved for #105, a task callback with a state on a plain
receiver; **K** the same verbs with a synchronous callback, or with the parameter names of the synchronous overloads;
**N** shapes that were not reserved; **H** callbacks that fit a synchronous and an asynchronous overload alike;
**T** a task receiver with a state and a synchronous callback (the 17 operators #212 names, five of them in 1.8.0);
**A** a task receiver with a state and a task callback. Each group has static and capturing lambdas, `async` lambdas, statements and named arguments.

**Result** (.NET SDK 9.0.202, Microsoft.CodeAnalysis.CSharp 4.12.0, macOS arm64; 4 cells per site: each backend
alone, then each backend's sites with both defines):

| Site | Call (`$T`: UniTask or Awaitable) | UniTask | Awaitable | Both defines, UniTask site | Both defines, Awaitable site |
|---|---|---|---|---|---|
| Z01 | `R.Map(static x => x + 1)` | same | same | same | same |
| Z02 | `R.Map(static x => Next(x, null))` | same | same | same | same |
| Z03 | `TR().Map(static x => x + 1)` | same | same | same | same |
| Z04 | `R.Tap(static x => Log(x, null))` | same | same | same | same |
| Z05 | `R.Ensure(static x => x > 0, "e")` | same | same | same | same |
| R01 | `R.Map(Ctx, static (x, c) => Next(x, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R02 | `R.Map(Token, static async (x, c) => await Next(x, c))` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| R03 | `R.Map(Ctx, (x, c) => Next(x + bonus, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R04 | `R.Map(state: Ctx, asyncSelector: static (x, c) => Next(x, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R05 | `R.Map(Ctx, (Func<int, Context, $T<int>>)Next)` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R06 | `R.Tap(Ctx, static (x, c) => Log(x, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R07 | `R.Tap(Ctx, static (x, c) => Log(x, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R08 | `R.Tap(Token, static async (x, c) => await Log(x, c))` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| R09 | `R.Tap(Ctx, (x, c) => Log(x + bonus, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R10 | `R.Tap(state: Ctx, asyncAction: static (x, c) => Log(x, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R11 | `R.Match(Ctx, static (x, c) => Next(x, c), static (e, c) => Code(e, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R12 | `RF.Match(Token, static async (x, c) => await Next(x, c), static async (e, c) => await Code(e, c))` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| R13 | `RF.Match(Ctx, (x, c) => Next(x + bonus, c), (e, c) => Code(e + bonus, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R14 | `R.Match(state: Ctx, onSuccess$Async: static (x, c) => Next(x, c), onFailure$Async: static (e, c) => Code(e, c))` | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles | CS0619 → compiles |
| R15 | `RF.MapError(Ctx, static (e, c) => Code(e, c))` | same error CS0619 | same error CS0619 | same error CS0619 | same error CS0619 |
| R16 | `RF.MapError(Token, static async (e, c) => await Code(e, c))` | same error CS0619 | same error CS0619 | same error CS0121 | same error CS0121 |
| R17 | `R.Finally(Ctx, static (r, c) => Describe(r, c))` | same error CS0619 | same error CS0619 | same error CS0619 | same error CS0619 |
| R18 | `RF.TapError(Ctx, static (e, c) => Report(e, c))` | same error CS0619 | same error CS0619 | same error CS0619 | same error CS0619 |
| R19 | `M.Map(Ctx, static (x, c) => Next(x, c))` | same error CS0619 | same error CS0619 | same error CS0619 | same error CS0619 |
| R20 | `M.Tap(Ctx, static (x, c) => Log(x, c))` | same error CS0619 | same error CS0619 | same error CS0619 | same error CS0619 |
| R21 | `M.Match(Ctx, static (x, c) => Next(x, c), static c => Zero(c))` | same error CS0619 | same error CS0619 | same error CS0619 | same error CS0619 |
| R22 | `Maybe<int>.None.ToResultWith(Ctx, static c => Missing(c))` | same error CS0619 | same error CS0619 | same error CS0619 | same error CS0619 |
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
| N01 | `R.Bind(Ctx, static (x, c) => Half(x, c))` | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) |
| N02 | `R.Bind(Token, static async (x, c) => await Half(x, c))` | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → CS0121 | CS0411 → CS0121 |
| N03 | `R.Bind(Ctx, (x, c) => Half(x + bonus, c))` | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) | CS0411 → compiles (new API) |
| N04 | `R.Bind(state: Ctx, asyncBinder: static (x, c) => Half(x, c))` | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) |
| N05 | `R.Ensure(Ctx, static (x, c) => Check(x, c), "e")` | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) |
| N06 | `R.Ensure(Token, static async (x, c) => await Check(x, c), "e")` | CS4010 → compiles (new API) | CS4010 → compiles (new API) | CS4010 → CS0121 | CS4010 → CS0121 |
| N07 | `R.Ensure(Ctx, (x, c) => Check(x - min, c), "e")` | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) | CS0029 CS1662 → compiles (new API) |
| N08 | `R.Ensure(state: Ctx, asyncPredicate: static (x, c) => Check(x, c), error: "e")` | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) |
| N09 | `RF.OrElse(Ctx, static c => Fallback(c))` | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 |
| N10 | `R.Check(Ctx, static (x, c) => Half(x, c))` | same error CS0411 | same error CS0411 | same error CS0411 | same error CS0411 |
| N11 | `R.EnsureWith(Ctx, static (x, c) => Check(x, c), static (x, c) => "e")` | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 |
| N12 | `M.Bind(Ctx, static (x, c) => Some(x, c))` | same error CS0411 | same error CS0411 | same error CS0411 | same error CS0411 |
| N13 | `M.Where(Ctx, static (x, c) => Check(x, c))` | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 | same error CS0029 CS1662 |
| H01 | `R.Ensure(Ctx, static (x, c) => throw new InvalidOperationException(), "e")` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H02 | `R.Ensure(Ctx, static (x, c) => { throw new InvalidOperationException(); }, "e")` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H03 | `R.Ensure(Ctx, null, "e")` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H04 | `R.Ensure(Ctx, default, "e")` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H05 | `R.Bind<int, int, string, Context>(Ctx, static (x, c) => throw new InvalidOperationException())` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H06 | `R.Bind<int, int, string, Context>(Ctx, null)` | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) | compiles → CS0121 (B3) |
| H07 | `R.Bind(Ctx, static (x, c) => throw new InvalidOperationException())` | same error CS0411, other candidates | same error CS0411, other candidates | same error CS0411, other candidates | same error CS0411, other candidates |
| H08 | `R.Map<int, int, string, Context>(Ctx, static (x, c) => throw new InvalidOperationException())` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| H09 | `R.Map<int, int, string, Context>(Ctx, null)` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| H10 | `R.Tap(Ctx, static (x, c) => throw new InvalidOperationException())` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| H11 | `R.Tap(Ctx, static (x, c) => throw new InvalidOperationException())` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| H12 | `R.Tap(Ctx, static (x, c) => { throw new InvalidOperationException(); })` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| H13 | `R.Tap(Ctx, null)` | CS0619 → compiles | CS0619 → compiles | same error CS0121, other candidates | same error CS0121, other candidates |
| H14 | `R.Match<int, string, int, Context>(Ctx, static (x, c) => throw new InvalidOperationException(), static (e, c) => throw new InvalidOperationException())` | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates | same error CS0121, other candidates |
| H15 | `R.Match(Ctx, static (x, c) => x, static (e, c) => Code(e, c))` | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates |
| H16 | `R.Match(Ctx, static (x, c) => Next(x, c), static (e, c) => -1)` | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates | same error CS0029 CS1662, other candidates |
| T01 | `TR().Map(Ctx, static (x, c) => P.Next(x, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T02 | `TR().Map(Ctx, (x, c) => x + bonus)` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T03 | `TR().Map(state: Ctx, selector: static (x, c) => P.Next(x, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T04 | `TR().Bind(Ctx, static (x, c) => P.Half(x, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T05 | `TR().Bind(Ctx, (x, c) => P.Half(x + bonus, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T06 | `TR().Tap(Ctx, static (x, c) => P.Log(x, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T07 | `TR().Tap(Ctx, (x, c) => P.Log(x + bonus, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T08 | `TR().Ensure(Ctx, static (x, c) => x > 0, "e")` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T09 | `TR().Ensure(Ctx, (x, c) => x > min, "e")` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T10 | `TR().Ensure(state: Ctx, predicate: static (x, c) => x > 0, error: "e")` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T11 | `TR().Match(Ctx, static (x, c) => x, static (e, c) => -1)` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T12 | `TRF().Match(Ctx, (x, c) => x + bonus, (e, c) => -bonus)` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| T13 | `TR().EnsureWith(Ctx, static (x, c) => x > 0, static (x, c) => "e")` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T14 | `TRF().MapError(Ctx, static (e, c) => P.Code(e, c))` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T15 | `TRF().OrElse(Ctx, static c => Result<int, string>.Success(0))` | same error CS1929 | same error CS1929 | same error CS1929 | same error CS1929 |
| T16 | `TR().Finally(Ctx, static (r, c) => r.IsSuccess)` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T17 | `TRF().TapError(Ctx, static (e, c) => P.Report(e, c))` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T18 | `TR().Check(Ctx, static (x, c) => P.Half(x, c))` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T19 | `TM().Map(Ctx, static (x, c) => P.Next(x, c))` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T20 | `TM().Bind(Ctx, static (x, c) => Maybe<int>.From(x))` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T21 | `TM().Tap(Ctx, static (x, c) => P.Log(x, c))` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T22 | `TM().Where(Ctx, static (x, c) => x > 0)` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T23 | `TM().Match(Ctx, static (x, c) => x, static c => 0)` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| T24 | `TMN().ToResultWith(Ctx, static c => "missing")` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| A01 | `TR().Map(Ctx, static (x, c) => Next(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A02 | `TR().Map(Token, static async (x, c) => await Next(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A03 | `TR().Map(Ctx, (x, c) => Next(x + bonus, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| A04 | `TR().Map(state: Ctx, asyncSelector: static (x, c) => Next(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A05 | `TR().Bind(Ctx, static (x, c) => Half(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A06 | `TR().Bind(Token, static async (x, c) => await Half(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A07 | `TR().Bind(Ctx, (x, c) => Half(x + bonus, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| A08 | `TR().Tap(Ctx, static (x, c) => Log(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A09 | `TR().Tap(Token, static async (x, c) => await Log(x, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A10 | `TR().Tap(Ctx, (x, c) => Log(x + bonus, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| A11 | `TR().Ensure(Ctx, static (x, c) => Check(x, c), "e")` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A12 | `TR().Ensure(Token, static async (x, c) => await Check(x, c), "e")` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A13 | `TR().Ensure(state: Ctx, predicate$Async: static (x, c) => Check(x, c), error: "e")` | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) | CS1739 CS8821 → compiles (new API) |
| A14 | `TR().Match(Ctx, static (x, c) => Next(x, c), static (e, c) => Code(e, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A15 | `TRF().Match(Token, static async (x, c) => await Next(x, c), static async (e, c) => await Code(e, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A16 | `TR().Match(Ctx, (x, c) => Next(x + bonus, c), (e, c) => Code(e, c))` | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) | CS1061 → compiles (new API) |
| A17 | `TR().Match(state: Ctx, onSuccess$Async: static (x, c) => Next(x, c), onFailure$Async: static (e, c) => Code(e, c))` | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) | CS1061 CS8821 → compiles (new API) |
| A18 | `TRF().MapError(Ctx, static (e, c) => Code(e, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A19 | `TR().Finally(Ctx, static (r, c) => Describe(r, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A20 | `TRF().TapError(Ctx, static (e, c) => Report(e, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A21 | `TRF().OrElse(Ctx, static c => Fallback(c))` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |
| A22 | `TR().Check(Ctx, static (x, c) => Half(x, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A23 | `TM().Map(Ctx, static (x, c) => Next(x, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A24 | `TM().Bind(Ctx, static (x, c) => Some(x, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A25 | `TM().Tap(Ctx, static (x, c) => Log(x, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A26 | `TM().Where(Ctx, static (x, c) => Check(x, c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A27 | `TM().Match(Ctx, static (x, c) => Next(x, c), static c => Zero(c))` | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 | same error CS1061 CS8821 |
| A28 | `TMN().ToResultWith(Ctx, static c => Missing(c))` | same error CS1061 | same error CS1061 | same error CS1061 | same error CS1061 |

| Verdict | Cells |
|---|---:|
| CS0029 CS1662 → compiles (new API) | 8 |
| CS0411 → CS0121 | 2 |
| CS0411 → compiles (new API) | 10 |
| CS0619 → compiles | 58 |
| CS1061 CS8821 → compiles (new API) | 48 |
| CS1061 → compiles (new API) | 64 |
| CS1739 CS8821 → compiles (new API) | 12 |
| CS4010 → CS0121 | 2 |
| CS4010 → compiles (new API) | 2 |
| compiles → CS0121 (B3) | 24 |
| same | 96 |
| same error CS0029 CS1662 | 12 |
| same error CS0029 CS1662, other candidates | 8 |
| same error CS0121 | 2 |
| same error CS0121, other candidates | 26 |
| same error CS0411 | 8 |
| same error CS0411, other candidates | 4 |
| same error CS0619 | 30 |
| same error CS1061 | 52 |
| same error CS1061 CS8821 | 36 |
| same error CS1929 | 4 |

Every call of NOPE's own API that compiles against v1.7.0 binds the same overload and runs the same way (`same`: Z,
K), except the B3 forms (H01 to H06), which now fail with CS0121. The other differences are calls that did not compile
against v1.7.0:

- **CS0619 → compiles** (R01 to R14, H10 to H13): the reserved `Map`, `Tap` and `Match` overloads are now real, with
  the same signatures and parameter names. That includes `Tap` given a throw-only lambda or an untyped `null` (H10 to
  H13), which fits the task overload better than the `Action` one (a callback that returns a value beats one that
  returns void): with one backend it now compiles and returns a task that faults; with both defines it stays CS0121,
  as in 1.7.0. With both defines, an `async` lambda with a state (R02, R08, R12) fits both backends' overloads and
  stays CS0121, as in 1.7.0. The other seven reserved shapes keep their stubs (R15 to R22: same error CS0619).
- **New API** (N01 to N08, T01 to T12, A01 to A17): `Bind` and `Ensure` with a state and a task callback, and the five
  verbs on a task receiver. Before, CS0411, CS0029, CS1061, CS1739 or CS4010 (CS8821 is Roslyn's follow-up error for a
  static lambda that the failed call could not bind).
- **CS0411 or CS4010 → CS0121** (N02, N06, with both defines): an `async` lambda given with a state to `Bind` or `Ensure`
  on a plain receiver fits the UniTask and the Awaitable overload, as an `async` lambda without a state already does
  (`Ambiguous` in `Assets/Tests/BothDefines/BothDefinesCallSites.cs`). It did not compile before either.
- **Same error** for the shapes left for a later release (N09 to N13, T13 to T24, A18 to A28) and for the forms that
  were already errors (H07 to H09, H14 to H16; "other candidates": the error is the same, the candidate list grew).

**Not covered.** Analyzer diagnostics (the analyzer tests pin those), and calls whose receiver or callback is of the
other backend than the defines (they do not depend on the defines; `BothDefinesCallSites.cs`, footnote 1).
