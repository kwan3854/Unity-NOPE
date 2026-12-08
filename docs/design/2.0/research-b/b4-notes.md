# NOPE 2.0 Research B — Workstream B4: C# Language Toolbox & Early-Return (`TryAwait`) Empirical Audit

> **Access date for all external URLs & web documentation:** `2026-12-08`  
> **Local toolchains inspected (read-only on disk):**
> - Unity `6000.0.85f2`: Roslyn `csc.dll` **`4.3.1-3.22526.13 (41a5af9d)`** (`AssemblyVersion 4.3.0.0`), `NetCoreRuntime 6.0.21`, `netstandard.dll 2.1.0.0`, `unity-4.8-api/mscorlib.dll`
> - Unity `6000.3.30f1`: Roslyn `csc.dll` **`4.3.1-3.22526.13 (41a5af9d)`** (`AssemblyVersion 4.3.0.0`), `NetCoreRuntime 6.0.21`, `netstandard.dll 2.1.0.0`, `unity-4.8-api/mscorlib.dll`
> - Unity `7000.0.0a23`: Roslyn `csc.dll` **`5.6.0-2.26377.103 (e730f1db...)`** (`AssemblyVersion 5.6.0.0`), `.NET SDK 10.0.303`, CoreCLR **`.NET 10.0.11`** (`System.Private.CoreLib.dll 10.0.0.0`)
>
> **Empirical harnesses & raw outputs:**
> - Early-return prototype: [`docs/design/2.0/experiments/early-return/TryAwait/`](../experiments/early-return/TryAwait/) -> [`results/TryAwait-tc0.txt`](../experiments/early-return/results/TryAwait-tc0.txt), [`results/TryAwait-default.txt`](../experiments/early-return/results/TryAwait-default.txt), and [`results/TryAwait.txt`](../experiments/early-return/results/TryAwait.txt) *(compiler/misuse probes; timings superseded)*
> - C# toolbox probes (C# 9 + C# 14 + 15 automated negative probes + two-assembly extensions + interceptors): [`docs/design/2.0/experiments/csharp-toolbox/`](../experiments/csharp-toolbox/) -> [`results/probes.txt`](../experiments/csharp-toolbox/results/probes.txt)

---

## Executive Summary & Design Takeaways for NOPE 2.0

| Capability | Unity 6 (`6000.0` / `6000.3`, C# 9, Roslyn `4.3.1`, `netstandard2.1`) | Unity 7 (`7000.0.0a23`, C# 14, Roslyn `5.6.0`, CoreCLR `.NET 10.0.11`) | Verdict for NOPE 2.0 |
|---|---|---|---|
| **Implicit conversions `T` / `E` -> `Result<T, E>`** | Yes | Yes | **Keep, with documented traps** (`Result<T,T>` -> `CS0457`; interfaces -> `CS0029`; `Result<object,string>` / `Result<long,int>` silent wrong-case conversion; `null` literal). |
| **Deconstruction & patterns** | `Deconstruct`, property & relational patterns; `switch` warns `CS8524` (enum) / `CS8509` (closed class) | + C# 10 extended property patterns + C# 11 list patterns `[var first, .. var rest]` | **Core C# 9 API + optional `DiagnosticSuppressor`** for exhaustive `switch` on generated error unions. |
| **`TryGetValue(out T, out E)` + `[MaybeNullWhen]`** | **Full BCL support** (`MaybeNullWhenAttribute` is `public` in BOTH `netstandard.dll 2.1` and `unity-4.8-api/mscorlib.dll`!) | Full BCL support | **Baseline zero-alloc (`.NET 10`), any-arity, `using`/`finally`-safe early-return idiom** (`0.0 B/op`, `~9–21 ns/op` per 3-step chain; already shipped in CFE 3.7.0, so a requirement rather than a differentiator). |
| **`await`-as-`?` (`AsyncMethodBuilder` `TryAwait`)** | Compiles under C# 9, **arity-1 only** (`CS1983`/`CS8940`), **skips `using`/`finally` on fail** | Same arity-1 limit (`CS1983` even with method-level `[AsyncMethodBuilder]`) and same `finally`-skip trap | **Unsuitable as NOPE 2.0's primary early-return mechanism.** State-machine abandonment silently skips `Dispose()`/`finally`; sentinel-exception unwinding breaks `catch (Exception)` and costs **about `1.5–1.9 µs` and `72 B` per failure** (`176 B` under default tiering) — roughly two orders of magnitude above a `TryGetValue` early return. (This prototype's `exit 134` misuse abort is avoidable by resuming foreign builders and throwing in `GetResult()`.) |
| **`ref struct` / `scoped` / `allows ref struct`** | C# 9 `ref struct` only (`CS0306` as generic arg; lacks `RuntimeFeature.ByRefFields` & `ByRefLikeGenerics`) | Full `scoped` + `allows ref struct` (`0 B` `RefResult<ReadOnlySpan<char>, E>`); still forbidden across `await` (`CS4007`) | Use C# 9 `ref struct` for stack-only validation collectors; gate `allows ref struct` APIs to `#if NET9_0_OR_GREATER` (Unity 7+). |
| **Static abstract interface members (C# 11)** | **Blocked at compiler & runtime** (`CS8703` + `CS8919`; `netstandard2.1` lacks `VirtualStaticsInInterfaces`) | Full support (`IError<TSelf>.FromException(Exception)`) | **Unity 7-only opt-in** (`#if NET7_0_OR_GREATER`); cannot be required by Unity 6 core. |
| **Generic attributes (C# 11)** | Blocked (`CS8652` in C# 9) | Full support (`[ErrorUnion<E1, E2>]`) | Support `typeof(...)` constructor in C# 9; optionally offer generic attribute overload in Unity 7+. |
| **C# 14 Extension members (`extension(...)`)** | Syntax error (`CS1519`, Roslyn `4.3.1` predates C# 14) | **Full cross-assembly static & instance extensions** on BOTH `struct Result` AND `static class`! | **Cleanly solves #112 (`AwaitableResult`) in Unity 7** if `NOPE.UniTask` & `NOPE.Awaitables` are symmetric extension assemblies (avoids silent shadowing!). |
| **C# 15 Discriminated Unions (`.NET 11`, Nov 2026)** | Not available | **NOT in Unity 7.0 CoreCLR `.NET 10.0.11`** (`CS0518`/`CS0656`), though Roslyn `5.6.0 -langversion:preview` already parses `public union`! Nominal type unions fail on `Result<T, T>` (`CS0111`/`CS8509`). C# 15 also adds closed hierarchies alongside unions. | **Cannot depend on C# 15 unions for core `Result<T, E>`** until Unity ships a `.NET 11` runtime (no announced date); keep `HasValue`/`TryGetValue` layout forward-compatible for future error unions / closed hierarchies. |
| **Roslyn analyzers / suppressors / `IIncrementalGenerator`** | **Supported** via `RoslynAnalyzer` asset label; MUST target `netstandard2.0` + `Microsoft.CodeAnalysis.CSharp 4.3.0` | **Forward-compatible** (Roslyn `5.6.0` loads `4.3.0` analyzers/generators) | **High leverage** for misuse/exhaustiveness analyzers + opt-in `thiserror`-style error union generator. |
| **C# 12+ Interceptors (`[InterceptsLocation]`)** | **Unsupported** (Roslyn `4.3.1` predates C# 12) | **Possible in Unity 7, with consumer `csc.rsp` setup cost:** Unity 7 passes `/features:InterceptorsNamespaces=Unity.Burst.Interceptors` and applies `Assets/csc.rsp` after it (last-flag-wins in Roslyn `5.6.0`), so a consumer `csc.rsp` listing *both* namespaces compiles and runs an interceptor (`CS9137` if Burst's list isn't combined). | **Poor default mechanism for a UPM package** (consumer must maintain `csc.rsp` tracking Unity's own list; unavailable in Unity 6). |
| **Caller info + `[CallerArgumentExpression]`** | **SURPRISE WIN:** Polyfilled `internal` `[CallerArgumentExpression]` **WORKS in Unity 6 Roslyn `4.3.1 -langversion:9.0` EVEN ACROSS TWO ASSEMBLIES** (`0 B/op` on `.NET 10`; populated in Unity 6 IL2CPP player where `allocB=-1`); `-pathmap:` needed for privacy | Native in CoreCLR `.NET 10` (`0 B/op` on `.NET 10`) | **Ship `internal` `[CallerArgumentExpression]` polyfill** (`#if !NETCOREAPP3_0_OR_GREATER`) for `Ensure(hp > 0)` diagnostics in Unity 6 & 7; document `-pathmap:` for shipping builds. |
| **IL2CPP & Full Generic Sharing (FGS)** | FGS active; `OptimizeSpeed` (default) specializes value-type generics; `OptimizeSize` shares value types (~15%+ slower, smaller/faster builds) | CoreCLR + IL2CPP (`il2cpp` CLI unchanged generic flags) | Keep `Result<T, E>` small, avoid combinator/state-machine generic explosion, verify `probes/positive/i_il2cpp_generics.cs` in Unity 6 & 7 IL2CPP players (Wave 2). |

---

## Part 1: Early-Return Prototype (`TryAwait` — `await` as Rust's `?`)

### 1.1 Implementation & Scope (`docs/design/2.0/experiments/early-return/TryAwait/`)

Compiles cleanly under `<LangVersion>9.0</LangVersion>` (Unity 6 compatible, 0 warnings) with:
- [`Core.cs`](../experiments/early-return/TryAwait/Core.cs): `Result<T>` + `ResultBuilder<T>` (synchronous early-return builder; abandoning the state machine on failed `Result<U>`).
- [`ResultTask.cs`](../experiments/early-return/TryAwait/ResultTask.cs): `ResultTask<T>` + `ResultTaskBuilder<T>` with an **intrusive singly-linked pool** (`StateMachineRunner<TStateMachine, TResult>` & `FaultedResultTaskSource<T>`, matching Cysharp's `UniTask` `TaskPool<T>` design — replacing `ConcurrentStack<T>` eliminated its 32 B/push internal node allocation!). Inside `async ResultTask<T>`, user code can `await` `Result<U>`, `ResultTask<U>`, and regular `Task`/`Task<U>` seamlessly; failures short-circuit immediately, `OperationCanceledException` propagates as cancellation (NOT converted to `Error`), and unexpected bugs propagate via `ExceptionDispatchInfo`. External `async Task` callers bridge cleanly via `await rt.AsResult()`.
- [`SafeResult.cs`](../experiments/early-return/TryAwait/SafeResult.cs): Sentinel-exception alternative (`SafeResult<T>` throwing a cached `ShortCircuitSentinelException.Instance` inside `GetResult()` so the runtime unwinds `using` and `try/finally` blocks before `Builder.SetException` catches it).
- [`Program.cs`](../experiments/early-return/TryAwait/Program.cs): Full implementation of B1 **Task (a)** (`LoadProfileAsync`) and **Task (b)** (`ClaimDailyRewardAsync`), edge-case probes, misuse crash probe, and Release microbenchmarks.

### 1.2 Hard Compiler Arity Wall (C# 9 through C# 14)

All four probes in [`results/TryAwait.txt`](../experiments/early-return/results/TryAwait.txt) confirm that C# **categorically rejects** arity-2 task-like types (`Result<T, E>`) — across C# 9, C# 14, nested wrapper tricks (`Outer<E>.Of<T>`), AND C# 10+ method-level `[AsyncMethodBuilder(typeof(TwoMBuilder<,>))]`:

| Probe File | C# Version | Exact Compiler Diagnostic |
|---|---:|---|
| [`ArityProbe.cs`](../experiments/early-return/TryAwait/ArityProbe.cs) (`Two<T, E>`) | `9.0` & `14.0` | `error CS1983: The return type of an async method must be void, Task, Task<T>, a task-like type, IAsyncEnumerable<T>, or IAsyncEnumerator<T>` |
| [`NestedProbe.cs`](../experiments/early-return/TryAwait/NestedProbe.cs) (`Outer<E>.Of<T>`) | `9.0` & `14.0` | `error CS8940: A generic task-like return type was expected, but the type 'Outer<>.Builder<>' found in 'AsyncMethodBuilder' attribute was not suitable. It must be an unbound generic type of arity one, and its containing type (if any) must be non-generic.` |
| [`MethodBuilderProbe.cs`](../experiments/early-return/TryAwait/MethodBuilderProbe.cs) (`[AsyncMethodBuilder(typeof(TwoMBuilder<,>))]` on method) | `14.0` | `error CS1983: The return type of an async method must be void, Task, Task<T>, a task-like type, IAsyncEnumerable<T>, or IAsyncEnumerator<T>` |

**Implication:** `await`-as-`?` can **ONLY** ever work for a fixed-error arity-1 `Result<T>` / `ResultTask<T>`, never for generic `Result<T, E>`.

### 1.3 Critical Semantic Hazards Discovered Empirically

1. **CRITICAL HAZARD #1 — State-machine abandonment silently skips `using` (`IDisposable.Dispose`) and `try / finally`!**
   When `awaiter.IsCompleted` returns `false`, Roslyn's lowered `MoveNext()` sets `<>1__state = 0`, invokes `builder.AwaitUnsafeOnCompleted(...)`, and executes `return;` **bypassing every enclosing `finally` block** (Roslyn guards `finally` with `if (<>1__state < 0)` so cleanup only runs on normal exit or exception unwind, never on suspension). Because `TryAwait` never resumes the state machine on short-circuit:
   ```text
   async Result<T>     happy -> Success(43), Disposed=True, FinallyRan=True
   async Result<T>     fail  -> Failure(E99: boom), Disposed=False, FinallyRan=False  <-- CRITICAL: SKIPPED!
   async ResultTask<T> sync-fail -> Failure(E99: boom), Disposed=False, FinallyRan=False  <-- CRITICAL: SKIPPED!
   async ResultTask<T> async-ok   -> Success(43), Disposed=True, FinallyRan=True
   async ResultTask<T> async-fail -> Failure(E99: boom), Disposed=False, FinallyRan=False  <-- CRITICAL: SKIPPED!
   ```
   In Unity games this silently leaks `NativeArray<T>`, `UnityWebRequest`, `CancellationTokenRegistration`, `SemaphoreSlim`, file streams, and locks whenever an `await` short-circuits inside a `using` block!

2. **CRITICAL HAZARD #2 — The `finally`-safe sentinel-exception fix breaks `catch (Exception)` AND destroys failure performance:**
   Throwing a cached sentinel exception inside `GetResult()` (`SafeResult<T>`) DOES unwind `using`/`finally`, **but**:
   ```text
   SafeResult<T>       fail       -> IsSuccess=False, Disposed=True, FinallyRan=True  (finally runs)
   SafeResult<T>       catch(Ex)  -> IsSuccess=True, Value=-999  <-- TRAP: catch(Exception) swallowed failure!
   ```
   Any user `try { var x = await Step(); } catch (Exception ex)` silently intercepts the internal sentinel as if it were a bug, breaks debugger "break on thrown exceptions" workflows, and costs **about `1.5–1.9 µs` and `72 B` per failure** (`176 B` under default tiering) on `.NET 10` (M4 Max) — roughly two orders of magnitude above a `TryGetValue` early return (see [`results/TryAwait-tc0.txt`](../experiments/early-return/results/TryAwait-tc0.txt) and [`results/TryAwait-default.txt`](../experiments/early-return/results/TryAwait-default.txt)).

3. **PROTOTYPE CAVEAT #3 — Runtime misuse guard is silent on happy path; `exit 134` is specific to throwing in `UnsafeOnCompleted`:**
   - Awaiting a **succeeded** `Result<T>` inside a regular `async Task` method returns `IsCompleted == true`, so `UnsafeOnCompleted` is **never called** -> silently passes tests (`misuse Success in Task -> returned 42`)!
   - In **this prototype**, awaiting a **failed** `Result<T>` inside a regular `async Task` throws from `UnsafeOnCompleted`, which `AsyncTaskMethodBuilder` rethrows via `Task.ThrowAsync` on the ThreadPool (killing the process with `exit 134` bypassing caller `try/catch`). However, this crash is a property of **this prototype's awaiter**, not inherent to `await`-as-`?`: an awaiter that queues the foreign builder's continuation and throws from `GetResult()` turns misuse into a catchable `InvalidOperationException` (`exit 0`). The remaining inherent blockers are the **arity-1 wall (`CS1983`/`CS8940`)** and the **skipped `using`/`finally` blocks**.

### 1.4 Release Benchmarks & Task (a)/(b) Results (`.NET 10.0.11 Arm64`, `results/TryAwait-tc0.txt` & `results/TryAwait-default.txt`)

- **Task (a) & (b) correctness:** All 9 checks (`a/ok`, `a/badjson`, `a/invalid` [accumulates both rules], `a/404`, `a/offline`, `b/ann`, `b/banned`, `b/hoarder`, `b/cancel -> TaskCanceledException`) **PASS**.
- **Microbenchmarks (3-step pipeline, Release, `.NET 10.0.11 Arm64`):**
  - `TC=0` (`DOTNET_TieredCompilation=0`): [`results/TryAwait-tc0.txt`](../experiments/early-return/results/TryAwait-tc0.txt), host `uptime` load `5.13 / 6.11 / 14.03`.
  - `default` (default tiered compilation): [`results/TryAwait-default.txt`](../experiments/early-return/results/TryAwait-default.txt), host `uptime` load `5.37 / 6.71 / 10.42`.
  *(Note: the earlier `results/TryAwait.txt` run is marked superseded for microbenchmarks because a 30 ms sleep under heavy load did not guarantee Tier-1 codegen.)*

| Pattern / Path | Latency (`TC=0` / `default`) | Heap Alloc (`TC=0` / `default`) | `using` / `finally` Safe? | Supports `Result<T, E>`? |
|---|---:|---:|:---:|:---:|
| **`TryGetValue` 3-step ok** | **`15.6 ns`** / `55.3 ns` | **`0.0 B`** | Yes | **Yes (any arity)** |
| **`TryGetValue` 3-step fail** | **`10.1 ns`** / `31.5 ns` | **`0.0 B`** | Yes | **Yes (any arity)** |
| `async Result<T>` 3-step ok | `16.9 ns` / `74.6 ns` | **`0.0 B`** | Yes | No (arity 1 only) |
| `async Result<T>` 3-step fail | `17.3 ns` / `47.0 ns` | **`0.0 B`** | **NO (skipped!)** | No (arity 1 only) |
| `SafeResult<T>` 3-step ok | `17.1 ns` / `62.7 ns` | **`0.0 B`** | Yes | No (arity 1 only) |
| `SafeResult<T>` 3-step fail (sentinel throw) | **`1,691.6 ns`** / **`1,766.7 ns`** *(~`1.5–1.9 µs` across sessions)* | **`72.0 B`** / `176.0 B` | Yes *(breaks `catch(Exception)`)* | No (arity 1 only) |
| `ResultTask<T>` sync 3-step ok | `31.2 ns` / `86.5 ns` | **`0.0 B`** | Yes | No (arity 1 only) |
| `ResultTask<T>` sync 3-step fail | `26.8 ns` / `80.6 ns` | **`0.0 B`** | **NO (skipped!)** | No (arity 1 only) |
| `ResultTask<T>` suspended ok (intrusive pool) | `87.9 ns` / `211.2 ns` | **`0.0 B`** | Yes | No (arity 1 only) |
| `ResultTask<T>` suspended fail (intrusive pool) | `96.0 ns` / `219.5 ns` | **`0.0 B`** | **NO (skipped!)** | No (arity 1 only) |
| `ResultTask<T>` suspended cancel (OCE) | `4,056.6 ns` / `3,561.7 ns` | `928.0 B` / `632.0 B` | Yes | No (arity 1 only) |

- **Task (a) end-to-end allocations vs B1 `Baseline` (`232 B` / `416 B`):**
  - `LoadProfileAsync` using `res.Match(Ui.Welcome, e => e.Message)` under C# 9: **`296 B`** (`a/ok`), **`480 B`** (`a/invalid`) — **+64 B strictly from C# 9's uncached method-group delegate conversion `Ui.Welcome`** (method-group delegate caching was added in C# 11 / Roslyn 4.4, NOT in Unity 6 C# 9!).
  - `LoadProfileAsyncNoDelegate` using `res.TryGetValue(out var p, out var e) ? Ui.Welcome(p) : e.Message`: **`232 B`** (`a/ok`), **`416 B`** (`a/invalid`) — **byte-for-byte identical to hand-written `Baseline`!**
  - Raw `ResultTask<Profile>` without `Task<string>` wrapper: **`96 B`** (`a/ok`, pure JSON DTO + `Profile` allocation).

---

## Part 2: C# Language Toolbox Audit (B4 Items 1–11)

All positive and negative probes live under [`docs/design/2.0/experiments/csharp-toolbox/`](../experiments/csharp-toolbox/) and are automated via [`run-probes.sh`](../experiments/csharp-toolbox/run-probes.sh) -> [`results/probes.txt`](../experiments/csharp-toolbox/results/probes.txt). All C# 9 positive probes in `probes/core/` + `probes/positive/` were verified to compile with **0 errors and 0 warnings** under **Unity 6's actual Roslyn `4.3.1` (`-langversion:9.0` + `netstandard.dll 2.1.0`)**, ready for Wave 2 Unity 6 & Unity 7 IL2CPP player builds.

### 2.1 Implicit Conversions from `T` and `E`

Probes: [`probes/positive/a_implicit.cs`](../experiments/csharp-toolbox/probes/positive/a_implicit.cs), [`probes/negative/a_*.cs`](../experiments/csharp-toolbox/probes/negative/).

**Works cleanly in C# 9 & C# 14:**
- Return statements, C# 9 target-typed `b ? 5 : "err"`, C# 9 target-typed `switch`, `async Task<Result<T, E>>` / `async ValueTask<Result<T, E>>` unwrapped returns, explicitly typed lambdas (`Func<Result<int, string>> f = () => 5;`), concrete class -> interface `T` (`Result<IShape, string> s = new Square();` works via standard conversion `Square -> IShape` followed by user-defined `IShape -> Result<IShape, string>`).

**Verified compile errors (negative probes):**

| Trap | Probe | LangVersion | Exact Diagnostic |
|---|---|---:|---|
| Same `T` and `E` (`Result<int, int> = 5`) | `a_same_type.cs` | 9.0 | `CS0457: Ambiguous user defined conversions 'Result<int, int>.implicit operator Result<int, int>(int)' and ...` |
| Source expression statically typed as interface (`IShape s -> Result<IShape, string>`) | `a_interface_source.cs` | 9.0 | `CS0029: Cannot implicitly convert type 'Probes.Neg.IShape' to 'Probes.Result<Probes.Neg.IShape, string>'` |
| Defining conversion operator on interface directly | `a_interface_operator.cs` | 9.0 | `CS0552: 'ConcreteRes.implicit operator ConcreteRes(IErr)': user-defined conversions to or from an interface are not allowed` |
| `Task.FromResult(5)` assigned to `Task<Result<int, string>>` | `a_task_fromresult.cs` | 9.0 | `CS0029: Cannot implicitly convert type 'System.Threading.Tasks.Task<int>' to 'System.Threading.Tasks.Task<Probes.Result<int, string>>'` (must write `Task.FromResult<Result<int, string>>(5)`) |
| `var f = () => Result<int, string>.Ok(5);` | `a_natural_lambda_c9.cs` | 9.0 | `CS8773: Feature 'inferred delegate type' is not available in C# 9.0. Please use language version 10.0 or greater.` |
| `var f = (bool b) => { if (b) return 5; return "err"; };` | `a_natural_lambda_c14.cs` | 14.0 | `CS8917: The delegate type could not be inferred.` |

**Silent runtime footguns verified in `a_implicit.cs`:**
- `Result<object, string> o = "hello";` -> **`Fail(hello)`** (exact match on `E=string` beats implicit upcast to `T=object`! Only `(object)"hello"` produces `Ok(hello)`).
- `Result<long, int> li = 5;` -> **`Fail(5)`**; `Result<double, int> di = 1;` -> **`Fail(1)`** (exact `int` match on `E` beats numeric widening to `long`/`double`; must write `5L` or `Result.Success(...)`).
- `Result<int, string> n = null!;` -> **`Fail(null)`** (only `E=string` is nullable), whereas `Result<string, Code> sc = null!;` -> **`Ok(null)`**.
- `Result<int, string> d = default;` -> **`Kind = Failure` (`0`)** (no conversion runs; `default` is all-zero bits).

**Recommendation for NOPE 2.0:** Keep implicit conversions for `Result<T, E>` (huge ergonomic win on early returns and `return err;`), pair with a Roslyn analyzer warning on dangerous instantiations (`Result<T, T>`, `Result<object, string>`, `Result<long, int>`, `Result<IShape, E>` implicit usage) and `default(Result<T, E>)`!

---

### 2.2 Deconstruction, Property & List Patterns, and `switch` Exhaustiveness

Probes: [`probes/positive/b_patterns_c9.cs`](../experiments/csharp-toolbox/probes/positive/b_patterns_c9.cs), [`probes/positive_c14/b2_patterns_c14.cs`](../experiments/csharp-toolbox/probes/positive_c14/b2_patterns_c14.cs), [`probes/negative/b_switch_nonexhaustive.cs`](../experiments/csharp-toolbox/probes/negative/b_switch_nonexhaustive.cs), [`probes/negative/b_switch_class_cs8509.cs`](../experiments/csharp-toolbox/probes/negative/b_switch_class_cs8509.cs).

- **C# 9 (Unity 6):** `Deconstruct(out bool isSuccess, out T value, out E error)` enables positional patterns (`r is (true, var v, _)`), `switch` over `(bool, T, E)` (exhaustive on `true`/`false`!), property patterns (`r is { IsSuccess: true, Value: var v }`), and relational combinators (`{ IsSuccess: true, Value: >= 1 and <= 100 }`).
- **Two distinct compiler non-exhaustiveness diagnostics:**
  - Switching on an `enum` (`ResultKind.Success` / `ResultKind.Failure`) without `_`: **`warning CS8524: The switch expression does not handle some values of its input type (it is not exhaustive) involving an unnamed enum value. For example, the pattern '(Probes.ResultKind)2' is not covered.`**
  - Switching on a closed class hierarchy (`ClosedErr.Net` / `ClosedErr.Parse`) without `_`: **`warning CS8509: The switch expression does not handle all possible values of its input type (it is not exhaustive). For example, the pattern '_' is not covered.`**
- **C# 10+ / C# 11+ (Unity 7 C# 14):**
  - Extended property patterns (`{ IsSuccess: true, Value.Level: >= 10, Value.Name: var n }`) remove nested braces.
  - List patterns (`{ IsSuccess: false, Error: [var first, .. var rest] }`) make multi-error validation results (`IReadOnlyList<E>` / `E[]`) first-class in pattern matching.
- **Exhaustiveness via Roslyn `DiagnosticSuppressor`:** Just like Dunet (`1.16.2`, see [`Dunet/Tasks.cs`](../experiments/prior-art-tasks/Dunet/Tasks.cs) lines 91–99), a UPM-shipped `DiagnosticSuppressor` (`Microsoft.CodeAnalysis.Diagnostics.DiagnosticSuppressor`, supported in Roslyn `4.3.0+`!) can suppress `CS8509` / `CS8524` **only when every generated union case or enum member is explicitly covered**, preserving compiler warnings whenever a new error variant is added — without forcing users into `_ => throw`!

---

### 2.3 `TryGetValue(out T, out E)` Idiom & Nullable Flow Attributes

Probe: [`probes/positive/c_trygetvalue.cs`](../experiments/csharp-toolbox/probes/positive/c_trygetvalue.cs).

- **BCL inspection of Unity 6 & Unity 7 (`System.Reflection.Metadata`):**

| Assembly on Disk | `MaybeNullWhenAttribute` | `NotNullWhenAttribute` | `NotNullIfNotNullAttribute` |
|---|---|---|---|
| Unity `6000.0.85f2` `NetStandard/ref/2.1.0/netstandard.dll` | **public (present)** | **public (present)** | **public (present)** |
| Unity `6000.0.85f2` `unity-4.8-api/mscorlib.dll` & `net_4_x-*/mscorlib.dll` & `unityaot-*/mscorlib.dll` | **present** | **present** | **present** |
| Unity `6000.3.30f1` `NetStandard/ref/2.1.0/netstandard.dll` & `unity-4.8-api/mscorlib.dll` | **public (present)** | **public (present)** | **public (present)** |
| Unity `7000.0.0a23` `CoreCLR/lib/System.Private.CoreLib.dll` (`10.0.0.0`) | **public (present)** | **public (present)** | **public (present)** |

  *(No internal polyfill is needed on Unity 6 or Unity 7! Only a pure `.NET Standard 2.0` / `.NET Framework 4.7.2` non-Unity target would need a polyfill.)*
- **Ergonomics & guarantees:**
  ```csharp
  if (!Step1().TryGetValue(out var s, out var err)) return err; // err is non-null here!
  // s is non-null here!
  ```
  Verified with `#nullable enable`: zero `CS8602` warnings in both branches, works for **any `Result<T, E>` arity**, executes every `using`/`finally` block deterministically, compiles in Unity 6 C# 9, and runs at **`0.0 B/op` on `.NET 10`** (`~9–21 ns/op` per 3-step chain including a delegate call; player allocation not measured by `c_trygetvalue.cs`, which prints `allocB=-1`).

---

### 2.4 `ref struct` / `scoped` / `allows ref struct`

Probes: [`probes/positive/d_refstruct_c9.cs`](../experiments/csharp-toolbox/probes/positive/d_refstruct_c9.cs), [`probes/positive_c14/d2_refstruct_c14.cs`](../experiments/csharp-toolbox/probes/positive_c14/d2_refstruct_c14.cs), [`probes/negative/d_refstruct_generic_c9.cs`](../experiments/csharp-toolbox/probes/negative/d_refstruct_generic_c9.cs), [`probes/negative/d_refstruct_across_await.cs`](../experiments/csharp-toolbox/probes/negative/d_refstruct_across_await.cs).

- **C# 9 (Unity 6):** `ref struct` works today for stack-only validation builders/collectors backed by `stackalloc Span<T>` (`d_refstruct_c9.cs`: **`0 B/op`**). However, `ref struct` cannot be a generic type argument (`CS0306: The type 'ReadOnlySpan<char>' may not be used as a type argument`), and Unity 6's `netstandard.dll 2.1` lacks `RuntimeFeature.ByRefFields` and `RuntimeFeature.ByRefLikeGenerics`.
- **C# 11 `scoped` + C# 13 `allows ref struct` (Unity 7 C# 14 / CoreCLR `.NET 10`):**
  - Unlocks zero-alloc `readonly ref struct RefResult<T, E> where T : allows ref struct where E : allows ref struct`, proven in `d2_refstruct_c14.cs` (`RefResult<ReadOnlySpan<char>, Code>` slicing strings at **`0 B/op`**) and `scoped ReadOnlySpan<char>` safe stackalloc parameters.
  - **Still forbidden across `await`:** `d_refstruct_across_await.cs` fails with **`error CS4007: Instance of type 'Probes.Neg.SpanBox<System.ReadOnlySpan<char>>' cannot be preserved across 'await' or 'yield' boundary.`** And `Task<T>` / `UniTask<T>` / `Awaitable<T>` do NOT declare `where T : allows ref struct`, so `UniTask<Result<Span<byte>, E>>` remains impossible even in C# 14.
  - Note: Making `Result<T, E>` itself a `ref struct` would forbid storing it in fields, collections, `Task<Result<T, E>>`, or `UniTask<Result<T, E>>`; hence `allows ref struct` is only suitable for a dedicated sync-only `RefResult<T, E>` or helper methods in `#if NET9_0_OR_GREATER`.

---

### 2.5 Static Abstract Interface Members (C# 11)

Probes: [`probes/positive_c14/e_static_abstract.cs`](../experiments/csharp-toolbox/probes/positive_c14/e_static_abstract.cs), [`probes/negative/e_static_abstract_c9.cs`](../experiments/csharp-toolbox/probes/negative/e_static_abstract_c9.cs).

- **Unity 6 (`6000.0` / `6000.3`) — double-blocked:** Compiling `static abstract TSelf FromException(Exception e)` on Unity 6 Roslyn `4.3.1` produces BOTH:
  - `error CS8703: The modifier 'abstract' is not valid for this item in C# 9.0. Please use language version 'preview' or greater.`
  - `error CS8919: Target runtime doesn't support static abstract members in interfaces.`
  Inspection of `System.Runtime.CompilerServices.RuntimeFeature` confirms `netstandard.dll 2.1.0` only advertises `PortablePdb` and `DefaultImplementationsOfInterfaces` — **`VirtualStaticsInInterfaces` is absent**, so even overriding `-langversion:preview` in `csc.rsp` cannot enable it in Unity 6!
- **Unity 7 (`7000.0.0a23`, CoreCLR `.NET 10`):** `RuntimeFeature.VirtualStaticsInInterfaces` IS present; `P_E_StaticAbstract` compiles and runs cleanly (`TryRun<int, DomainError>` calls `E.FromException(ex)` with zero delegate allocation). Wave 2 will additionally confirm Unity 7 IL2CPP player execution.

---

### 2.6 Generic Attributes (C# 11)

Probes: [`probes/positive_c14/f_generic_attributes.cs`](../experiments/csharp-toolbox/probes/positive_c14/f_generic_attributes.cs), [`probes/negative/f_generic_attr_c9.cs`](../experiments/csharp-toolbox/probes/negative/f_generic_attr_c9.cs).

- **Unity 6 C# 9:** Fails with `error CS8652: The feature 'generic attributes' is currently in Preview and *unsupported*. To use Preview features, use the 'preview' language version.`
- **Unity 7 C# 14:** `[ErrorUnion<NetErr, ParseErr>]` compiles and reflects cleanly (`c14AttrPresent=True`).
- **Recommendation:** Any NOPE 2.0 generator attribute must provide a C# 9 `typeof(...)` form (`[ErrorUnion(typeof(NetErr), typeof(ParseErr))]`) as the universal baseline, with optional `#if NET7_0_OR_GREATER` generic attribute sugar.

---

### 2.7 C# 14 Extension Members — Two-Assembly Proof & #112 / #46 Resolution

Probes:
- Assembly 1: [`harness/ExtCore/NopeCore.cs`](../experiments/csharp-toolbox/harness/ExtCore/NopeCore.cs) (`NopeExt.Result` readonly struct matching NOPE's actual `public readonly partial struct Result`, plus `StaticResultHelper` static class)
- Assembly 2: [`harness/ExtAwaitable/NopeAwaitables.cs`](../experiments/csharp-toolbox/harness/ExtAwaitable/NopeAwaitables.cs) (separate assembly `ExtAwaitable` declaring C# 14 `extension(Result)`, `extension<T, E>(Result<T, E> result)`, and `extension(StaticResultHelper)`)
- Consumer & negative probes: [`probes/positive_c14/g_extension_members.cs`](../experiments/csharp-toolbox/probes/positive_c14/g_extension_members.cs), [`probes/negative/g_ext_members_c9.cs`](../experiments/csharp-toolbox/probes/negative/g_ext_members_c9.cs), [`probes/negative/g_dual_backend_lambda_c14.cs`](../experiments/csharp-toolbox/probes/negative/g_dual_backend_lambda_c14.cs), [`probes/negative/g_dual_ext_symmetric_c14.cs`](../experiments/csharp-toolbox/probes/negative/g_dual_ext_symmetric_c14.cs).

**Empirically proven results:**
1. **Cross-assembly static extension members WORK on BOTH `struct Result` AND `static class`:**
   ```text
   [g_extension_members] uni=Success(10)/Success(11); aw=Success(20)/Success(22); tag=Awaitable-StaticExtProperty; IsOk=True; ValueOr=99; staticClassExt=StaticClass-OK
   ```
   A separate `NOPE.Awaitables` assembly CAN add `Result.Of(Func<Awaitable<T>>)` directly onto `NOPE.Result` (and extension properties like `result.IsOk`) — **completely eliminating #112's `AwaitableResult` separate-type split in Unity 7!**
2. **CRITICAL OVERLOAD-RESOLUTION SUBTLETY when BOTH `using NOPE;` (UniTask) and `using NOPE.Awaitables;` are imported:**
   - **Typed lambdas & method groups** (`Result.Of(FetchUniTask)`, `Result.Of(FetchAwaitable)`, `Result.Of(() => new FakeAwaitable<int>(20))`) resolve cleanly with **zero ambiguity**.
   - **Asymmetric layout (UniTask `Of` declared directly on `Result`; Awaitable `Of` in `extension(Result)`):** Because C# member lookup ALWAYS prefers declared members on `Result` over extension blocks whenever applicable, `var r = Result.Of(async () => { await ...; return 42; });` **SILENTLY chooses `FakeUniTask` with NO ambiguity warning** (failing only later with `CS0029` when assigned to `FakeAwaitable`!).
   - **Symmetric layout (BOTH UniTask `Of` and Awaitable `Of` live in separate `extension(Result)` assemblies):** `Result.Of(async () => ...)` produces an honest, explicit compile-time error:
     `error CS0121: The call is ambiguous between the following methods or properties: 'Probes.SymUniTask.UniExt.extension(NopeExt.Result).OfSym<T>(System.Func<NopeExt.FakeUniTask<T>>)' and 'Probes.SymAwaitable.AwExt.extension(NopeExt.Result).OfSym<T>(System.Func<NopeExt.Awaitables.FakeAwaitable<T>>)'`
   - **Architectural rule for Unity 7 NOPE 2.0:** Keep `NOPE` core backend-agnostic and put **BOTH** `NOPE.UniTask` and `NOPE.Awaitables` in separate `extension(Result)` assemblies so single-backend users get seamless `Result.Of(async () => ...)` and dual-backend users get honest `CS0121` (never silent UniTask shadowing!).
3. **Unity 6 C# 9:** Fails to parse (`CS1519`, `CS8124`, `CS1022`). Unity 6 must retain `#if` or separate static facade (`AwaitableResult` / conditional compilation in `NOPE.Runtime`).

*Refs (accessed `2026-12-08`):*
- Microsoft Learn, *What's new in C# 14*: `https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-14`
- Microsoft Learn, *Extension members (C# programming guide)*: `https://learn.microsoft.com/dotnet/csharp/programming-guide/classes-and-structs/extension-members`

---

### 2.8 Discriminated Unions (C# 15 / .NET 11 Status as of `2026-12-08`)

- **Official status:** **C# 15 shipped with .NET 11 in November 2026** with first-class **nominal type unions** (`proposals/csharp-15.0/unions.md` in `dotnet/csharplang`):
  - Shorthand syntax: `public union Pet(Cat, Dog, Bird);` (generates a struct backed by `object? Value` implementing `IUnion` and marked `[Union]`).
  - Custom non-boxing union pattern: `[Union]` struct implementing `IUnion` (`object? Value`) + single-parameter constructors + `public bool HasValue { get; }` + `public bool TryGetValue(out CaseType value)` per case (compiler uses `HasValue` + `TryGetValue` during pattern matching to avoid boxing value types!). Advanced providers can also use nested `IUnionMembers`.
- **Empirical test on Unity `7000.0.0a23`'s shipped Roslyn `5.6.0-2.26377.103` (`-langversion:preview`):**
  1. **Not available out-of-the-box in Unity 7.0:** Unity `7000.0.0a23` ships CoreCLR **`.NET 10.0.11`** (default C# 14), whose `System.Private.CoreLib.dll` does **NOT** contain `System.Runtime.CompilerServices.UnionAttribute` or `IUnion`. Compiling `public union Pet(Cat, Dog);` fails with:
     - `error CS0518: Predefined type 'System.Runtime.CompilerServices.IUnion' is not defined or imported`
     - `error CS0656: Missing compiler required member 'System.Runtime.CompilerServices.UnionAttribute..ctor'`
  2. **Polyfilling `UnionAttribute` + `IUnion` under Roslyn `5.6.0 -langversion:preview` ALREADY works:** Both `public union Pet(Cat, Dog);`, `public union MyResult<T, E>(T, E);`, and custom non-boxing `[Union] readonly struct CustomResult<T, E> : IUnion` (with `HasValue` + `TryGetValue`) compile with **0 `CS8509` errors**! Struct unions emit `warning CS8655` if `null => ...` (representing `default` / `!HasValue`) is omitted, and **0 warnings** once `null => ...` is included.
  3. **Duplicate case types (`Result<T, T>`) — WHY C# 15 unions do NOT replace tagged `Result<T, E>`:**
     - Closed duplicate declaration `public union Same(int, int);` fails with **`error CS0111: Type 'Same' already defines a member called 'Same' with the same parameter types`**.
     - Generic duplicate instantiation `MyResult<int, int>` **loses union exhaustiveness** (`error CS8509: The switch expression does not handle all possible values of its input type`) AND cannot distinguish `Ok(5)` from `Fail(5)` by type alone!
     - As the C# 15 spec itself states, C# 15 unions are **type unions, not tagged/discriminated unions** — tagged `Result<T, E>` requires distinct wrapper types (`Ok<T>`/`Err<E>`) OR a dedicated tagged `Result<T, E>` struct.
- **Unity timeline & NOPE 2.0 guidance:** Native C# 15 unions (and C# 15 closed hierarchies, which also matter for exhaustive error types) require Unity to ship a `.NET 11` runtime (no announced date). NOPE 2.0 **cannot** rely on C# 15 unions for `Result<T, E>`, **but** should: (a) keep `Result<T, E>` as a tagged zero-alloc struct, and (b) expect C# 15 `public union MyError(Offline, ServerError, Corrupted);` (or closed hierarchies) to pair naturally as the **`E` type parameter** inside `Result<T, MyError>` once Unity adopts `.NET 11`.

*Refs (accessed `2026-12-08`):*
- `dotnet/csharplang` Unions specification: `https://github.com/dotnet/csharplang/blob/main/proposals/csharp-15.0/unions.md` (and `proposals/unions.md`)
- Microsoft Learn, *What's new in C# 15*: `https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-15`
- Microsoft Learn, *Tutorial: Explore C# union types*: `https://learn.microsoft.com/dotnet/csharp/whats-new/tutorials/unions`

---

### 2.9 Source Generators, Interceptors, Analyzers & Code Fixes in a UPM Package

#### A. Exact Roslyn & Compiler Pipeline Matrix (Inspected Directly from Local Editors)

| Unity Version | `csc.dll` Product Version | `Microsoft.CodeAnalysis(.CSharp)` `AssemblyVersion` | `csc.dll -langversion:?` Max | Unity Default `-langversion` | Built-in `/features` Flags in `ScriptCompilationBuildProgram.exe` |
|---|---|---|---|---|---|
| `6000.0.85f2` | `4.3.1-3.22526.13 (41a5af9d)` | `4.3.0.0` | `10.0` (+ `preview` = C# 11 preview) | `9.0` | `/unsafe+ /deterministic /optimize+` |
| `6000.3.30f1` | `4.3.1-3.22526.13 (41a5af9d)` | `4.3.0.0` | `10.0` (+ `preview` = C# 11 preview) | `9.0` | `/unsafe+ /deterministic /optimize+` |
| `7000.0.0a23` | `5.6.0-2.26377.103` | `5.6.0.0` | `14.0 (default)` (+ `preview` = C# 15 preview) | `14.0` (`.NET 10.0.11`) | `/unsafe+ /deterministic /optimize+` **`/features:InterceptorsNamespaces=Unity.Burst.Interceptors`** |

*Note:* Even Unity `6000.3.30f1` still ships the exact same Roslyn `4.3.1` as `6000.0.85f2`! Any analyzer, `DiagnosticSuppressor`, or `IIncrementalGenerator` shipped in a UPM package that supports Unity 6 **MUST** target `netstandard2.0` and reference `Microsoft.CodeAnalysis.CSharp` **`4.3.0`** (which loads forward-compatibly in Unity 7's Roslyn `5.6.0` as well).

#### B. Interceptors (C# 12+) — Consumer Setup Cost in Unity 7 (Unavailable in Unity 6)

Probes: [`harness/InterceptorProbe/`](../experiments/csharp-toolbox/harness/InterceptorProbe/) + section `3b` of [`results/probes.txt`](../experiments/csharp-toolbox/results/probes.txt).

1. **Unity 6 (`6000.0` / `6000.3`):** Roslyn `4.3.1` predates interceptors (introduced in Roslyn `4.7`/`4.8`) — completely unavailable.
2. **Legacy vs `version: 1` format:** Legacy `[InterceptsLocation(string filePath, int line, int character)]` triggers `warning CS9270: 'InterceptsLocationAttribute(string, int, int)' is not supported. Move to 'InterceptableLocation'-based generation of these attributes instead.` Modern generators must call `SemanticModel.GetInterceptableLocation(invocation)` (Roslyn `4.11+` API — **unavailable when targeting `Microsoft.CodeAnalysis.CSharp 4.3.0` for Unity 6!**) to emit `[InterceptsLocation(version: 1, data: "...")]`.
3. **UNITY 7 `InterceptorsNamespaces` SETUP COST (`results/probes.txt` section 3b):**
   Unity 7's `ScriptCompilationBuildProgram.exe` passes `/features:InterceptorsNamespaces=Unity.Burst.Interceptors` (for Unity's own Burst `DirectCallInterceptorGenerator` in `Unity.Analyzers.Common.dll`), applies `Assets/csc.rsp` after it, and Roslyn `5.6.0` applies **last-flag-wins**:
   - `-features:InterceptorsNamespaces=Unity.Burst.Interceptors` THEN `-features:InterceptorsNamespaces=Nope.Interceptors` -> `Nope.Interceptors` works, Burst's namespace is overwritten.
   - `-features:InterceptorsNamespaces=Nope.Interceptors` THEN `-features:InterceptorsNamespaces=Unity.Burst.Interceptors` -> **`error CS9137: The 'interceptors' feature is not enabled in this namespace.`**
   - Combined `-features:InterceptorsNamespaces=Unity.Burst.Interceptors;Nope.Interceptors` in a consumer project's `Assets/csc.rsp` -> **compiles and runs an interceptor in Unity 7** (cross-verified).
   - **Verdict:** Interceptors are possible in Unity 7, not impossible, but each consumer project must add and maintain an `Assets/csc.rsp` line that tracks Unity's own internal list (which a UPM package cannot add automatically), and Unity 6 lacks interceptors. That makes interceptors a poor default mechanism for a UPM package.

#### C. Packaging Analyzers, Suppressors, Code Fixes & Incremental Generators in UPM

- **Layout:** Place compiled `netstandard2.0` analyzer/generator DLLs (e.g., `NOPE.Analyzers.dll`, `NOPE.Generators.dll`) inside the UPM package (e.g. `Packages/com.nope/Analyzers/`), configure `.dll.meta` with **all platform checkboxes unchecked** (`anyPlatform: 0`, no Editor/Standalone/iOS/Android), and set the Unity Asset Label **`RoslynAnalyzer`** (exact casing).
- **Unity `csc` vs IDE (Rider / VS / VS Code):**
  - `DiagnosticAnalyzer`, `DiagnosticSuppressor`, and `IIncrementalGenerator` run in **both** Unity's Bee/Roslyn compilation pipeline AND IDE background analysis (via generated `.csproj` `<Analyzer Include="..." />`).
  - `CodeFixProvider` classes (requiring `Microsoft.CodeAnalysis.Workspaces` / `CodeFixes`) are **ignored by Unity's `csc.dll`** and **only execute inside IDEs** (Rider / Visual Studio / VS Code C# Dev Kit). Ship code fixes in a separate `RoslynAnalyzer`-labeled DLL (or keep dependencies strictly `netstandard2.0` so Unity's `csc` never throws missing-assembly load errors!).
  - Scope limitation: Unity applies `RoslynAnalyzer`-labeled DLLs inside a UPM package to **assemblies referencing that package** (or globally if placed in `Assets/`), keeping compile overhead isolated to NOPE consumers.

#### D. Evaluation of Concrete Source Generator Uses for NOPE 2.0

| Generator Idea | Value | Risks / Costs | Recommendation |
|---|---|---|---|
| **1. `thiserror`-style Error Union Generator (`[ErrorUnion]` / `[Union]` struct)** | **High** — zero-alloc tagged struct union, exhaustive `switch` via `DiagnosticSuppressor` (silencing `CS8509`/`CS8524`), implicit conversions from variant structs, optional `ToString`/`Display` formatting, works in Unity 6 C# 9! | Small compile cost with `IIncrementalGenerator` (`ForAttributeWithMetadataName`, Roslyn `4.3+`!); user learns one opt-in attribute. | **Strong candidate (opt-in separate package/assembly `NOPE.Unions` or built-in opt-in).** |
| **2. `Try`-block / early-return syntax rewriter** | Medium — tries to emulate Rust `?`. | **High risk:** C# generators are additive-only (cannot rewrite method bodies without interceptors or awkward partial-method stubs), breaks IDE debugging/stepping, corrupts line numbers & stack traces, slow incremental editing, no Unity 6 interceptor support. | **Reject.** Use `TryGetValue(out var v, out var err)` instead. |
| **3. Interceptors (transparent call-site optimization / rewriting)** | Low | Unavailable in Unity 6 (`4.3.1`), requires Roslyn `4.11+` API, and requires each Unity 7 consumer's `Assets/csc.rsp` to combine Unity's own `Unity.Burst.Interceptors` list with NOPE's namespace. | **Poor default mechanism for a UPM package.** |
| **4. Internal async overload generator (UniTask / Awaitable / Task combinatorial explosion)** | **High (maintainer-side)** — eliminates hundreds of hand-copied `Map`/`Bind`/`Tap`/`Ensure`/`Combine` files across `Task`/`ValueTask`/`UniTask`/`Awaitable` while keeping runtime zero-overhead. | Better run at **package-author build time** (checking generated `.g.cs` files into `Packages/`) than as a user-time `IIncrementalGenerator`, so users pay **0 ms** generator overhead and get normal Go-To-Definition! | **Adopt as author-time build generator, NOT user-time Roslyn generator.** |

*Refs (accessed `2026-12-08`):*
- Unity 6000.0 Manual, *Code analysis and source generation*: `https://docs.unity3d.com/6000.0/Documentation/Manual/roslyn-analyzers.html`
- Unity 6000.0 Manual, *PluginImporter*: `https://docs.unity3d.com/6000.0/Documentation/Manual/PluginImporter.html`
- Roslyn Interceptors spec / CS9270: `https://github.com/dotnet/roslyn/issues/72133`

---

### 2.10 Caller Info Attributes & `[CallerArgumentExpression]`

Probes: [`probes/positive/h_callerinfo_c9.cs`](../experiments/csharp-toolbox/probes/positive/h_callerinfo_c9.cs) + Unity 6 Roslyn `4.3.1` single-assembly and two-assembly (`Lib.dll` -> `App.dll`) checks + `-pathmap:` check.

1. **Standard C# 5/9 attributes (`[CallerFilePath]`, `[CallerLineNumber]`, `[CallerMemberName]`):** Present in Unity 6 `netstandard.dll 2.1`, `mscorlib.dll`, and Unity 7 CoreCLR. Baked as interned IL string/int constants at compile time -> **`0.0 B/op`** runtime allocation (verified in `results/probes.txt`: `allocB=0`).
2. **SURPRISE EMPIRICAL DISCOVERY — `[CallerArgumentExpression]` WORKS in Unity 6 (`-langversion:9.0`)!**
   - `CallerArgumentExpressionAttribute` is **missing** from Unity 6's `netstandard.dll 2.1` and `unity-4.8-api/mscorlib.dll` (and present in Unity 7's CoreCLR `.NET 10`).
   - However, Unity 6 ships **Roslyn `4.3.1`** (a C# 10 compiler), and **Roslyn `4.3.1` does NOT gate `[CallerArgumentExpression]` behind `-langversion:10.0`!**
   - We verified directly with Unity 6's actual `csc.dll 4.3.1 -langversion:9.0` + `netstandard.dll 2.1.0`:
     - Single assembly (`results/probes.txt` line 18): `[u6_roslyn_4.3.1_lang9_callerinfo] member=Run; fileBase=h_callerinfo_c9.cs; line=57; expr="hp > 0"(populated=True); absPath=True; allocB=0`
     - **Two separate assemblies** (`Lib.dll` declaring `internal sealed class CallerArgumentExpressionAttribute` + `public static string Check(bool cond, [CallerArgumentExpression("cond")] string expr = "")`; `App.dll` compiled separately referencing `Lib.dll`): **`TWO_ASM_RESULT = "hp > 0"`** with **0 errors and 0 warnings**!
   - **Actionable win for NOPE 2.0:** Ship an `#if !NETCOREAPP3_0_OR_GREATER` `internal sealed class CallerArgumentExpressionAttribute` inside `NOPE.Runtime`. Because it is `internal`, it cannot collide with another package's polyfill, and user assemblies on Unity 6 (`C# 9`) get automatic expression capture on `Result.Ensure(hp > 0)` / `Assert` diagnostics (`0 B/op` verified on `.NET 10`; populated in Unity `6000.0.85f2` IL2CPP player where `allocB=-1`).
3. **Privacy / Path-stripping hazard (`[CallerFilePath]`):**
   - Verified directly on Unity 6 `csc.dll 4.3.1`: Unity passes `/deterministic` by default, **but `/deterministic` alone STILL embeds the developer's full absolute path** into IL string literals (`without -pathmap -> ['/tmp/u6_pathmap/Site.cs']`).
   - Adding `-pathmap:<ProjectRoot>=/_/` (e.g., via `csc.rsp` or CI build script) cleanly strips machine/username paths (`with -pathmap:/tmp/u6_pathmap=/_/ -> ['/_/Site.cs']`).
   - **Design advice:** Do NOT embed `[CallerFilePath]` unconditionally in hot-path release `Error` structs unless opt-in (both for metadata string table size and path-leak privacy unless `-pathmap:` is configured, or compile-time stripped via `[Conditional]` / define).

---

### 2.11 IL2CPP & Full Generic Sharing (FGS) Mechanics

Probe prepared for Wave 2 Unity 6 & Unity 7 IL2CPP players: [`probes/positive/i_il2cpp_generics.cs`](../experiments/csharp-toolbox/probes/positive/i_il2cpp_generics.cs) (exercises `Result<T, E>` across all 4 `val`/`ref` combinations, nested `Result<Maybe<int>, Code>`, constrained struct interface calls `where E : struct, IErrCode`, generic virtual method dispatch `IResultMapper.Apply<T, U, E>`, and per-closed-generic static fields `GenericStaticProbe<T>.ImplementsErr`).

**Inspected Unity 6 (`6000.0.85f2`, `6000.3.30f1`) & Unity 7 (`7000.0.0a23`) `il2cpp` CLI & architecture:**
- All three editors ship `il2cpp` with `--generics-option=<value>`, `--disable-generic-sharing`, `--maximum-recursive-generic-depth=<value>` (default `7`), and `--generic-virtual-method-iterations=<value>` (default `1`).
- **How `Il2CppCodeGeneration` affects `Result<T, E>` (configured via `PlayerSettings.SetIl2CppCodeGeneration` in Unity 6+):**
  1. **`Il2CppCodeGeneration.OptimizeSpeed` (default for release):** IL2CPP shares generic C++ code for reference-type arguments (`Result<string, Exception>`, `Result<Profile, ApiError>`) via `__Il2CppFullySharedGenericType` / `RuntimeObject*`, **but generates specialized C++ structs & methods for every unique value-type combination** (`Result<int, SmallErr>`, `Result<float, Code>`, `Result<Vector3, SmallErr>`). Runtime speed matches native C++ (zero boxing on constrained `where E : struct, IErrCode` calls), **at the cost of binary size and C++ compile time** proportional to `|distinct value-type (T, E) pairs| * |called combinators|`.
  2. **`Il2CppCodeGeneration.OptimizeSize` ("Faster (smaller) builds" / aggressive Full Generic Sharing):** Forces value-type generic instantiations through universal FGS shared C++ implementations that pass value types via pointers + `RuntimeMethod*` RGCTX size metadata. Dramatically shrinks `libil2cpp` binary size and incremental build times (and eliminates missing-AOT `ExecutionEngineException` on generic virtual methods), **at a ~15%+ runtime performance penalty** on value-type-heavy generic methods.
- **Specific IL2CPP risks for NOPE 2.0 API design:**
  1. **`AsyncMethodBuilder` state-machine explosion:** Every `async Result<T>` / `async ResultTask<T>` method generates a unique compiler struct `TStateMachine`, which instantiates `ResultTaskBuilder<T>.AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>` AND `StateMachineRunner<TStateMachine, T>` per `(method, awaiter-type)` pair! Under `OptimizeSpeed`, each distinct `(TStateMachine, TAwaiter)` generates fresh C++ functions and static pool fields (`StateMachineRunner<TSM, T>.Head`), bloating binary size significantly compared to plain `TryGetValue` early returns (which generate **zero** generic state-machine types).
  2. **Per-generic static constructors (`GenericStatic<T>`):** Initializing static fields like `ShortCircuit<TAwaiter>.Is` triggers a one-time `il2cpp_codegen_runtime_class_init` check per closed generic type (`typeof(I).IsAssignableFrom(typeof(T))` is AOT-safe since it inspects type metadata only, no `Reflection.Emit`, verified in `i_il2cpp_generics.cs`).
  3. **Virtual/interface dispatch on structs:** Calling `object.ToString()` / `Equals` / `GetHashCode` or an interface method on an unconstrained generic `T` boxes value types on both Mono/CoreCLR and IL2CPP; **always constrain `where E : struct, IEquatable<E>`** or use `EqualityComparer<T>.Default` (which IL2CPP intrinsifies/devirtualizes for primitives and `IEquatable<T>` structs) to avoid accidental boxing in `Result<T, E>.Equals` and `Match`.
  4. **Recursive generic depth limit (default `7`):** Deeply chained nested `Result<Result<...>>` or recursive generic combinators can hit `--maximum-recursive-generic-depth=7`; keep `Result` combinators flat (`Bind` flattens `Result<T, E>`, never nesting `Result<Result<U, E>, E>`).

*Refs (accessed `2026-12-08`):*
- Unity 6000.0 Scripting API, `Il2CppCodeGeneration` / `PlayerSettings.SetIl2CppCodeGeneration`: `https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Build.Il2CppCodeGeneration.html`
- Unity Blog, *Feature preview: IL2CPP Full Generic Sharing in Unity 2022.1 beta*: `https://unity.com/blog/engine-platform/il2cpp-full-generic-sharing-in-unity-2022-1-beta`
