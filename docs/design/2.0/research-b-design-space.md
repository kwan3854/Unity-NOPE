# NOPE 2.0 Research B — Design Space, Prior Art, and Cysharp Philosophy

- **Issue:** Part of #121 (epic #40)
- **Branch:** `research/2.0-design-space`
- **Access date for all external URLs and API queries:** `2026-12-08` (local Unity measurements completed `2026-12-08`–`2026-12-09`)
- **Machine & toolchains measured:**
  - Host: Apple M4 Max, macOS `26.4.1` (`Darwin` arm64)
  - `.NET` SDKs: system `.NET 9.0.202` (`9.0.3` runtime); Unity 7 bundled `.NET SDK 10.0.303` (`.NET 10.0.11` runtime)
  - Unity Editors: `6000.0.85f2` (Roslyn `4.3.1-3.22526.13`, default C# 9.0, `netstandard2.1`, Mono + IL2CPP), `6000.3.30f1` (inspected: same Roslyn `4.3.1`), `7000.0.0a23` (Roslyn `5.6.0-2.26377.103`, default C# 14.0, CoreCLR `.NET 10.0.10-dev` + IL2CPP)
- **Reproducible experiment harnesses (all outside `Packages/`, `Assets/`, and `dotnet/NOPE.sln`):**
  - [`experiments/prior-art-tasks/`](experiments/prior-art-tasks/) — 14 compiled & verified `.NET 10` Release samples implementing the same 3 tasks (`results/*.txt`), including CFE's imperative `TryGetValue` variant (`CFE/Tasks.cs`) and `CfeValueTaskAmbiguityProbe.cs`
  - [`experiments/unity-library-smoke/`](experiments/unity-library-smoke/) — TFM dependency resolution (`fetch.py` → `results/tfm.md`) and real Unity `6000.0.85f2` (Mono/IL2CPP) & `7000.0.0a23` (CoreCLR/IL2CPP) Minimal/High stripping player smoke tests (`results/*.tsv`)
  - [`experiments/early-return/TryAwait/`](experiments/early-return/TryAwait/) — C# 9 `await`-as-`?` prototype (`Result<T>`, pooled `ResultTask<T>`, sentinel-exception `SafeResult<T>`, arity probes, `using`/`finally` & misuse probes → `results/TryAwait-tc0.txt` with `DOTNET_TieredCompilation=0`, plus initial `results/TryAwait.txt`)
  - [`experiments/csharp-toolbox/`](experiments/csharp-toolbox/) — C# 9 & C# 14 positive/negative probes, two-assembly extension-member proof, Unity 7 Burst interceptor probe, and Unity 6/7 CoreCLR + IL2CPP (`OptimizeSpeed` vs `OptimizeSize` / FGS) player builds (`results/probes.txt`, `results/unity-*.tsv`)
- **Detailed workstream notes:** [`research-b/b1-notes.md`](research-b/b1-notes.md), [`research-b/b2-notes.md`](research-b/b2-notes.md), [`research-b/b3-notes.md`](research-b/b3-notes.md), [`research-b/b4-notes.md`](research-b/b4-notes.md).

---

## Executive Summary & Findings That Challenge Earlier Assumptions

Issue #121 asks the decisive question for NOPE 2.0: *given that `CSharpFunctionalExtensions` (CFE) is already installable in Unity and "fast enough" on Unity 7 CoreCLR/IL2CPP (PR #94 Fable review: 2.6× vs `Task`, 1.5× vs `ValueTask`), what actually makes a Unity developer reach for NOPE first, and how do Cysharp-grade libraries feel obvious?*

Across 14 implemented .NET prior-art projects, 10 libraries smoke-tested inside real Unity 6 and Unity 7 players, 8 other language ecosystems, 8 Cysharp/VContainer flagship libraries (from English and Japanese primary sources), and C# 9–15 compiler/IL2CPP probes, seven headline conclusions emerge — several directly contradicting or sharpening earlier beliefs in #121, PR #94, and PR #114:

1. **Every mainstream `.NET` result library runs on Unity 7 IL2CPP — and each carries Unity-relevant costs, some configurable and some structural.**
   - In our Unity `7000.0.0a23` smoke matrix, `CFE` (with `ValueTask`), `OneOf`, `ErrorOr`, `FluentResults`, `Ardalis.Result`, `Optional`, `DotNext 6.16.0`, and even `LanguageExt v5` (HKT static abstract traits!) all compiled and ran on **both CoreCLR and IL2CPP** (High stripping; `CFE`'s Unity 6 Mono `TypeInitializationException` disappears on Unity 7's CoreCLR BCL).
   - **Configurable defaults/idioms vs. structural costs:**
     - For **`CFE 3.7.0`**, the observed Unity frictions are defaults or usage styles that a user or a thin UPM layer can change: `Result.Try` turns `OperationCanceledException` into a failure unless the handler rethrows (one mutable setting `Result.Configuration.DefaultTryErrorHandler` covers the string overloads; `Try<T, E>` takes an explicit error-mapper delegate); `Result.Configuration.DefaultConfigureAwait` defaults to `false` but is a settable `public static bool`; the fluent `Task`-extension chain allocates `1,000 B` (`a/ok`) / `1,360 B` (`a/invalid`) vs Baseline `232 B / 416 B`, whereas rewriting Task (a) with CFE's own `TryGetValue(out T, out E)` allocates **`320 B / 528 B`**; and `Maybe.From` treats a destroyed `UnityEngine.Object` as `HasValue`, which an external helper can guard (PR #94 re-review). (An unmeasured-on-IL2CPP cost to check in Synthesis: CFE's `implicit operator Result<T, E>(T)` at `ResultTE.cs:49` tests `value is IResult<T, E>`, boxing value-type `T` on `.NET 10` when `E` is a reference type — `24 B` for `Result<int, string>`, `0 B` for `Result<int>` or `Result<int, enum>`.)
     - The **structural (non-configurable) costs** measured here are `ErrorOr`'s per-failure `List<Error>` (`88 B`) and lack of `Maybe`; `FluentResults`'s heap class `Result<T>` (`208 B` on a single `float` lookup) and `CS0121` ambiguity between its `Task` and `ValueTask` `Bind` overloads; `Ardalis.Result`'s heap class (`64 B`) and fixed 11-value HTTP enum; `OneOfBase` and `Dunet` allocating heap classes for named unions; `DotNext 6.x` and `LanguageExt v5` dropping Unity 6 (`net10.0`-only), while `DotNext 3.3.1` crashes Unity 6 IL2CPP Minimal (`TryCompareAsFunctionPointerType`) and `LanguageExt v4` stalls Unity 6 IL2CPP Minimal `IL2CPP_CodeGen` for >6 minutes (`6.6 MB` DLL) and breaks `NewType` under High stripping. `UniTask` has no `Result`; `R3.Result` is a non-generic `Exception`-only stream-completion token.
2. **Performance alone is unlikely to differentiate NOPE 2.0 — and Synthesis must test every candidate feature against a thin UPM layer over CFE.**
   - Cysharp libraries win by eliminating Unity-specific footguns *before* users write defensive boilerplate (UniTask vs Coroutines, R3 `OnErrorResume` vs dead subscriptions, MessagePipe Analyzer vs leaked `-=`, VContainer vs Zenject reflection, ZLogger vs `Debug.Log` boxing).
   - **Important correction on early return:** Dual-out `Result<T, E>.TryGetValue(out T, out E)` (`Result/Methods/TryGet.cs`) plus `implicit operator Result<T, E>(E)` (`Result/ResultTE.cs:60`) **already exist in CFE 3.7.0** (and `OneOf` ships `TryPickT0`), so flat early return (`if (!r.TryGetValue(out var v, out var e)) return e;`) is a **requirement** for NOPE 2.0, **not** a differentiator.
   - The candidate Unity-specific capabilities to weigh are: (a) cancellation-safe `Try`/`Of` defaults that never turn `OperationCanceledException` into a failure (#59 / Kotlin `runCatching` trap), (b) `UnityEngine.Object` lifetime-aware `Maybe` + Inspector serialization, (c) clean `UniTask` / `Awaitable` composition without `CS0121` or per-step `Task` allocations, (d) UPM-bundled Roslyn analyzers (`NOPE001` must-use, `default(Result)`, destroyed-object `Maybe`, `CS8509` exhaustiveness suppressor for error unions), and (e) failure-only diagnostics (`[CallerFilePath]`/`[CallerLineNumber]`/`[CallerArgumentExpression]` + `.WithContext(...)`). **For (a)–(e), this report does not show that a thin UPM layer over CFE could not provide them. Per #121, Synthesis must test that capability by capability.**
3. **Challenges the `await`-as-`?` dream (`AsyncMethodBuilder` early return):**
   - Tempting as a Rust `?` emulation in C# (and a potential argument to drop `Result<T, E>` for 1-arity `Result<T>`), our [`TryAwait`](experiments/early-return/TryAwait/) prototype exposed **two inherent blockers** and **one severe cost/correctness trade-off**: (1) hard C# arity-1 wall (`CS1983`/`CS8940`) unchanged even with C# 14 method-level `[AsyncMethodBuilder]`; (2) abandoning the state machine on short-circuit **silently skips `using` (`Dispose()`) and `try/finally`** (leaking `NativeArray`/`UnityWebRequest`/locks); (3) sentinel-exception unwinding runs `finally` but lets any user `catch (Exception)` swallow domain failures and costs **`~1.7–1.9 µs` (`1,692–1,915 ns`) and `72–176 B` per failure on `.NET 10` (M4 Max), which is `87–194×` a `TryGetValue` early return depending on JIT tiering**. (In this prototype, awaiting a failed `Result<T>` inside a plain `async Task` also aborts the process with `exit 134` because the awaiter throws from `UnsafeOnCompleted`; however, an awaiter that resumes foreign builders and throws from `GetResult()` turns that misuse into a catchable `InvalidOperationException` — verified — leaving the arity-1 wall and skipped `using`/`finally` as the inherent blockers.)
4. **Refines #112 (`AwaitableResult`) for Unity 7 — and highlights a standard C# shadowing trap:**
   - PR #114 / #112 assumed static factories (`Result.Of`) cannot be added to `Result` from a separate `NOPE.Awaitable` assembly. Our two-assembly Unity 7 probe (tested with fake task-like types `FakeUniTask`/`FakeAwaitable`) proved C# 14 `extension(Result)` **does** work across separate `.asmdef`s on both CoreCLR and IL2CPP — even on a `static class`. However, by standard C# member-lookup rules (declared type members beat extensions), keeping `UniTask` directly on `Result` while placing `Awaitable` in `extension(Result)` **silently shadows `Awaitable` on untyped `async () => ...` lambdas** instead of emitting `CS0121`; placing both backends in symmetric extension assemblies preserves honest `CS0121`. (Unity 6 C# 9 still requires #112's split or conditional compilation.)
5. **Contradicts the assumption that `[CallerArgumentExpression]` requires Unity 7 / C# 10:**
   - Although Unity 6 (`6000.0` & `6000.3`) defaults to `-langversion:9.0` and omits `CallerArgumentExpressionAttribute` from `netstandard.dll 2.1`, both ship Roslyn `4.3.1`, which does **not** gate `[CallerArgumentExpression]` behind `-langversion:10.0`. We proved an `internal` polyfill populates `expr="hp > 0"` even across separate assemblies and **inside a Unity `6000.0.85f2` IL2CPP player; `0 B/op` was measured on `.NET 10` only** (the player probe compiles out allocation measurement and prints `allocB=-1`).
6. **Clarifies the consumer setup cost of C# 12+ Interceptors in Unity 7:**
   - Unity `7000.0.0a23`'s `ScriptCompilationBuildProgram.exe` passes `/features:InterceptorsNamespaces=Unity.Burst.Interceptors` (used by Burst's `DirectCallInterceptorGenerator` in `Unity.Analyzers.Common.dll`) and applies `Assets/csc.rsp` after it, and Roslyn `5.6.0` keeps the last value (`last-flag-wins`). A consumer project's `Assets/csc.rsp` line listing both namespaces (`Unity.Burst.Interceptors;Nope.Interceptors`) compiles and runs an interceptor in Unity 7 (verified). Interceptors are therefore possible, but each consumer project must add a `csc.rsp` line that a UPM package cannot add for it, and that line must track Unity's own list; Unity 6 (`Roslyn 4.3.1`) has no interceptors. That makes interceptors a poor default mechanism, not an impossible one.
7. **Confirms Unity 7 IL2CPP supports modern C# features — while Full Generic Sharing (FGS) keeps its `26–39×` value-type timing penalty (and exposes IL2CPP measurement caveats):**
   - Static abstract interface members (`IError<TSelf>`), generic attributes, `allows ref struct` (`RefResult<ReadOnlySpan<char>, Code>`: `0 B` on CoreCLR; **not measured on IL2CPP** because `GC.GetAllocatedBytesForCurrentThread()` returns `0` there even for 64 KB of allocations), list patterns, and cross-assembly C# 14 extension members **all passed on Unity `7000.0.0a23` IL2CPP** (`OptimizeSpeed` and `OptimizeSize`). On a `Result<int, SmallErr>` `TryGetValue` loop, `OptimizeSize` (FGS) is **`25.9×` slower on Unity 6** (`4.12 → 106.75 ns`) and **`34–39×` slower on Unity 7** (`2.22–2.53 ns → 86.54–88.85 ns`). For `Section il2cpp` code size on Unity 7, a **clean** `OptimizeSpeed` build had a **`42.6 MB`** `il2cpp` section (`54.35 MB` `GameAssembly.dylib`), whereas rebuilding `OptimizeSpeed` immediately after `OptimizeSize` in the same project gave `8.40 MB` vs `5.50 MB` (`-35%` incremental vs `-87%` clean) — code-size deltas must be measured from a clean `Library` per configuration.

---

## B1. .NET Prior Art

Every library in the B1 brief was implemented against the **exact same three tasks** ([`experiments/prior-art-tasks/Common/Fakes.cs`](experiments/prior-art-tasks/Common/Fakes.cs), [`Runner.cs`](experiments/prior-art-tasks/Common/Runner.cs)):
- **(a) Load, parse, validate, map errors for UI:** Fetch JSON (`HttpRequestException` with `StatusCode` vs offline transport failure), parse `ProfileDto` (`JsonException` / `null` → corrupted), validate two independent rules (`Name` non-empty, `Level` in `1..100`, testing error accumulation), and map every case to fixed UI strings (`FakeNet` completes synchronously to isolate library allocations).
- **(b) Multi-step async flow with cancellation:** Three 20 ms async steps (`LoginAsync` throwing `AuthException`, `FetchInventoryAsync` capacity check, `GrantDailyRewardAsync`) with a `CancellationTokenSource` canceling at 30 ms (mid-step 2).
- **(c) Optional config lookup with default:** Read `"volume"` from `IReadOnlyDictionary<string, string>`, parse `float`, fall back to `0.8f` on missing or unparseable input.

All 14 projects built cleanly in `Release` on `.NET 10.0.11 Arm64` (`TieredPGO=false`) via [`experiments/prior-art-tasks/run-all.sh`](experiments/prior-art-tasks/run-all.sh) and passed every check (`RESULT: all checks passed`). Independently, 10 libraries were staged by [`experiments/unity-library-smoke/fetch.py`](experiments/unity-library-smoke/fetch.py) and executed inside standalone players on **Unity `6000.0.85f2`** (Mono & IL2CPP, Minimal & High stripping) and **Unity `7000.0.0a23`** (CoreCLR & IL2CPP, Minimal & High stripping) via [`run-smoke.sh`](experiments/unity-library-smoke/run-smoke.sh).

### B1.1 Side-by-Side Comparison Matrix

#### Adoption, Binary Footprint & Model (verified `2026-12-08` via GitHub/NuGet APIs & `.nupkg` inspection)

| Library | Version | Stars | NuGet Downloads | License | Result / Union Storage | Error Model | Optional | Async API | DLL Size | Shipped TFMs | `Emit` / `Expr` |
|---|---|---:|---:|---|---|---|---|---|---:|---|---|
| **CSharpFunctionalExtensions** | `3.7.0` (`2026-03`) | 2,830 | 41.61 M | MIT | `readonly struct` (`Result`, `<T>`, `<T,E>`, `UnitResult<E>`) | `string` or generic `E` | `Maybe<T>` | `Task` + `ValueTask` (`net6+`) | 667 KB (`netstandard2.0`) / 1.2 MB (`net8.0`) | `netstandard2.0`, `net6.0`, `net8.0` | No / No |
| **LanguageExt v4** | `4.4.9` (`2024-06`) | 7,086 | 52.18 M* | MIT | `struct` (`Fin`, `Either`, `Validation`, `Aff`, `Eff`, `Option`) | Built-in `Error` (`Expected`/`Exceptional`) or generic | `Option<A>` | `Aff<A>`, `*Async` (`ValueTask`) | **6,754 KB** | `netstandard2.0` | **Yes** / Yes |
| **LanguageExt v5** | `5.0.0-beta-78` (`2026-10`) | 7,086 | 52.18 M* | MIT | **`class`** (`Fin`, `Eff`, `IO`, `Validation`); `struct` `Option` | `Error` (`Monoid` → `ManyErrors`) or generic | `Option<A>` | Unified `Eff`/`IO` + `EnvIO` | **5,203 KB** | **`net10.0` only** | **Yes** / Yes |
| **OneOf** (+ SG) | `3.0.271` (`2024-05`) | 4,059 | 84.20 M (SG: 9.34 M) | MIT | `readonly struct OneOf<T0..T8>`; **`class`** `OneOfBase` | Arbitrary union types | `OneOf<T, None>` | None | 99 KB | `net35`..`netstandard2.0` | No / No |
| **ErrorOr** | `2.1.1` (`2026-05`) | 2,108 | 14.26 M | MIT | `readonly record struct` wrapping `T` or **`List<Error>`** | Built-in `Error` struct (`ErrorType` + `Code` + `NumericType`) | None | `Task` (`ThenAsync`, `MatchAsync`) | 70 KB | `netstandard2.0`, `net8.0`, `net10.0` | No / No |
| **FluentResults** | `4.0.0` (`2025-06`) | 2,650 | 40.73 M | MIT | **`class`** `Result<T>` (`List<IReason>`) | OOP `IError`/`Error` + `CausedBy` + `Metadata` | None | `Task` + `ValueTask` (`Bind`/`Try`) | 57 KB | `netstandard2.0`/`2.1`, `net8.0`/`9.0` | No / No |
| **Ardalis.Result** | `10.1.0` (`2024-10`) | 1,048 | 12.22 M | MIT | **`class`** `Result<T>` | Fixed 11-value HTTP `ResultStatus` + `ValidationErrors` | None (`NotFound`) | `Task` (`MapAsync`, `BindAsync`) | 45 KB | `netstandard2.0`, `net6.0`–`8.0` | No / No |
| **DotNext** (v6 / v3) | `6.16.0` (`2026-12`) / `3.3.1` | 1,970 | 11.90 M | MIT | `readonly struct Result<T>`, `Result<T, TError>` (v4+) | `Exception` or `where TError : struct, Enum` | `Optional<T>` (3-state) | `Task<Optional>` only (`AwaitableResult` in v6) | 787 KB (v6) / 370 KB (v3) | **`net10.0` only** (v6); `netstandard2.1` (v3) | No / Yes |
| **Optional (nlkl)** | `4.0.0` (`2018-02`) | 916 | 21.21 M | MIT | `struct Option<T>`, `Option<T, TException>` (not `readonly`) | Unconstrained generic `TException` | `Option<T>` | None | 34 KB | `net35`..`netstandard2.0` | No / No |
| **Dunet** | `1.16.2` (`2026-04`) | 887 | 1.26 M | MIT | **`abstract partial record`** (heap class per variant) | User-defined `[Union]` variants + **CS8509 suppressor** | User `[Union]` | `MatchAsync` on `Task<Union>` | 12 KB (runtime) | `netstandard2.0` | No / No |
| **ValueOf / StronglyTypedId / Vogen** | `2.0.31` / `1.0-b08` / `8.0.7` | 946 / 1,756 / 1,520 | 3.70 M / 9.49 M / 9.11 M | MIT / MIT / Apache-2.0 | `class` (`ValueOf`) → `readonly partial struct` (`StronglyTypedId`, `Vogen`) | `Vogen`: `Validation.Invalid` + `TryFrom` (`ValueObjectOrError<T>`) | None | N/A | 20 KB (`Vogen`) | `netstandard2.0`, `net10.0` (`Vogen`) | No / No (`ValueOf`: Expr) |
| **UniTask** | `2.5.11` (`2026-05`) | 11,337 | 1.15 M† | MIT | `readonly struct UniTask<T>` (pooled `IUniTaskSource`) | Exceptions + `SuppressCancellationThrow()` → `(bool, T)` | None | Native Unity PlayerLoop `async`/`await` | 991 KB | `netstandard2.0`/`2.1`, `net6.0`/`7.0` | No / No |
| **R3** (`R3.Result`) | `1.3.1` (`2026-05`) | 4,059 | 4.99 M† | MIT | Non-generic `readonly struct R3.Result` (`Exception?`) | `Success` or `Failure(Exception)` only | None | `Observable<T>` (`SelectAwait`, etc.) | 588 KB | `netstandard2.0`/`2.1`, `net6.0`/`8.0` | No / Yes |

*\*Combined `LanguageExt.Core` NuGet downloads. †Unity users install UniTask and R3 primarily via UPM/OpenUPM rather than NuGet.*

#### Measured Allocations & Ergonomics (`.NET 10.0.11 Arm64`, Release, `experiments/prior-art-tasks/results/*.txt`)

| Project | LOC (`Tasks.cs`) | Accumulates Errors | Task (b) Cancel Behavior | `a/ok` (B/call) | `a/invalid` (B/call) | `c/present` (B/call) | `c/missing` (B/call) |
|---|---:|:---:|---|---:|---:|---:|---:|
| **Baseline** (hand-written C#) | 52 | yes | threw `TaskCanceledException` | **232 B** | **416 B** | **0 B** | **0 B** |
| **UniTaskPlain** (`2.5.11`) | 66 | yes | returned `"Canceled"` (`SuppressCancellationThrow`) | **232 B** | **416 B** | **0 B** | **0 B** |
| **DotNext** (`6.16.0`) | 119 | yes (`[Flags]`) | threw `TaskCanceledException` | **312 B** | 728 B | **0 B** | **0 B** |
| **R3** (`1.3.1`, tuple + `Result`) | 87 | yes | threw `TaskCanceledException` | **312 B** | 624 B | **0 B** | **0 B** |
| **OptionalNlkl** (`4.0.0`) | 113 | yes (manual) | threw `TaskCanceledException` | **320 B** | **528 B** | 24 B* | 24 B* |
| **Vogen** (`8.0.7`) | 79 | yes (manual) | threw `TaskCanceledException` | **320 B** | 552 B | **0 B** | **0 B** |
| **Dunet** (`1.16.2`) | 108 | yes (manual) | threw `TaskCanceledException` | **328 B** | 536 B | 24 B | 24 B |
| **OneOf** (`3.0.271` + SG) | 99 | yes (manual) | threw `TaskCanceledException` | 440 B | 648 B | **0 B** | **0 B** |
| **ErrorOr** (`2.1.1`) | 97 | yes (`List<Error>`) | threw `TaskCanceledException` | 472 B | 848 B | **0 B** | **88 B** |
| **ArdalisResult** (`10.1.0`) | 109 | yes (`ValidationErrors`) | threw `TaskCanceledException` | 664 B | 1,016 B | 64 B | 64 B |
| **CFE** (`3.7.0`, fluent `Task` chain) | 77 | yes (`Combine`) | threw `TaskCanceledException` *(manual rethrow!)* | 1,000 B *(320 B `TryGetValue`†)* | 1,360 B *(528 B `TryGetValue`†)* | **0 B** | **0 B** |
| **FluentResults** (`4.0.0`) | 115 | yes (`Merge`) | threw `TaskCanceledException` | 1,848 B | 2,456 B | **208 B** | **208 B** |
| **LanguageExtV4** (`4.4.9`) | 72 | yes (`Validation`) | threw `TaskCanceledException` *(via `e.Throw()`)* | 3,112 B | 3,592 B | **0 B** | **0 B** |
| **LanguageExtV5** (`5.0.0-beta-78`) | 89 | yes (`Validation` `*`) | returned `"Canceled"` (`Errors.Cancelled`!) | **14,863 B** | **28,725 B** | **0 B** | **0 B** |

*\*Micro-diagnosis: `Optional.Collections.GetValueOrNone` targets `IEnumerable<KVP>`, allocating `24 B`; manual `TryGetValue` + `Option` is `0 B`.*
*†Style comparison caveat: `Baseline` is imperative (single `async` method), whereas the primary `CFE` row uses fluent `Task`-extension chains (`Result.Try().Bind().Bind().Match()`). Rewriting Task (a) imperatively with CFE 3.7.0's own `Result<T, E>.TryGetValue(out T, out E)` + implicit `E` (`LoadProfileImperativeAsync` in `CFE/Tasks.cs`, `results/CFE.txt`) allocates **`320 B`** (`a/ok`) / **`528 B`** (`a/invalid`). The `+680 B` delta over imperative code comes from fluent `Task`-extension chaining, not CFE's `Result<T, E>` struct.*

#### Measured Unity 6 (`6000.0.85f2`) & Unity 7 (`7000.0.0a23`) Player Smoke Matrix (`experiments/unity-library-smoke/results/*.tsv`)

| Library | U6 TFM & Extra Deps | U6 Mono (Minimal / High) | U6 IL2CPP (Minimal / High) | U7 CoreCLR (Minimal / High) | U7 IL2CPP (Minimal / High) | Cancel Behavior in Smoke (`Gate.CancelWhileSuspended`) |
|---|---|---|---|---|---|---|
| **CFE 3.7.0** | `netstandard2.0` (0 deps) | **FAIL** (`sync_result` throws `TypeInitializationException` via `TransactionManager` on BOTH Minimal & High) | **PASS** / **PASS** | **PASS** (incl. `ValueTask`) / **PASS** | **PASS** (incl. `ValueTask`) / **PASS** | **Swallowed** (`Result.Try` → `fail:TaskCanceledException`) |
| **LangExt4 4.4.9** | `netstandard2.0` (+ `AsyncInterfaces`; `Microsoft.CSharp` causes **`CS1703`** in U6!) | **PASS** (Minimal) / **`NewType` FAIL** (High: ctor stripped!) | **Stalled >6 min** in `IL2CPP_CodeGen` (Minimal, 6.6 MB DLL) / **`NewType` FAIL** (High: ctor stripped; core `Either`/`Aff`/`Validation` PASS) | **PASS** (incl. `NewType`, Minimal) | **`NewType` FAIL** (High: ctor stripped; core PASS) | **Swallowed** (`Aff.Run` → `fail:Exceptional`) |
| **LangExt5 `5.0.0-beta-78`** | **None loadable** (`net10.0`-only) | N/A | N/A | **PASS** (Minimal, incl. HKT `K<F,A>`) | **PASS** (High, incl. HKT `K<F,A>`) | **Swallowed as `Expected`** (`fail:Expected:cancelled`) |
| **OneOf 3.0.271** | `netstandard2.0` (0 deps) | **PASS** / **PASS** | **PASS** / **PASS** | **PASS** / **PASS** | **PASS** / **PASS** | Propagated (`TaskCanceledException`) |
| **ErrorOr 2.1.1** | `netstandard2.0` (+ `Bcl.HashCode`) | **PASS** / **PASS** | **PASS** / **PASS** | **PASS** / **PASS** | **PASS** / **PASS** | Propagated (`TaskCanceledException`) |
| **FluentResults 4.0.0** | `netstandard2.1` (+ `Logging.Abstractions`) | **PASS** / **PASS** *(hit `CS0121` on `Bind(async =>)`!)* | **PASS** / **PASS** | **PASS** / **PASS** | **PASS** / **PASS** | **Swallowed** (`Result.Try` → `fail:ExceptionalError`) |
| **Ardalis 10.1.0** | `netstandard2.0` (+ 4 `System.Text.Json` deps) | **PASS** / **PASS** | **PASS** / **PASS** | **PASS** / **PASS** | **PASS** / **PASS** | Propagated (`TaskCanceledException`) |
| **DotNext 3.3.1** (U6) | `netstandard2.1` (+ `Unsafe`; no `Result<T,E>`) | **PASS** / **PASS** | **COMPILER CRASH** (`Minimal`: `TryCompareAsFunctionPointerType` on `delegate*`, [`crash trace`](experiments/unity-library-smoke/results/u6-DotNext3-il2cpp-minimal-crash.txt)) / **PASS** (`High`) | N/A (replaced by v6) | N/A | Propagated (`TaskCanceledException`) |
| **DotNext 6.16.0** (U7) | **None loadable** in U6 (`net10.0`-only) | N/A | N/A | **PASS** / **PASS** | **PASS** / **PASS** | Propagated (`TaskCanceledException`) |
| **Optional 4.0.0** | `netstandard2.0` (0 deps) | **PASS** / **PASS** | **PASS** / **PASS** | **PASS** / **PASS** | **PASS** / **PASS** | Propagated (`TaskCanceledException`) |

> **Real-world Unity compilation traps discovered during smoke staging:**
> 1. **`FluentResults 4.0.0` & `CFE` `CS0121` ambiguity:** Because `FluentResults` overloads `Result<T>.Bind` on both `Func<T, Task<Result<U>>>` and `Func<T, ValueTask<Result<U>>>` in the same class, bare `async` lambdas trigger `CS0121` (`FluentResultsSmoke.cs`). `CFE` isolates `ValueTask` extensions into `CSharpFunctionalExtensions.ValueTasks`: on CFE's `net6.0+` assets, importing `CSharpFunctionalExtensions.ValueTasks` next to `CSharpFunctionalExtensions` gives `CS0121` for untyped async lambdas on sync receivers (`Result.Map`/`Bind`/`Tap`/`Ensure`/`Maybe.Map`), and none on `Task` receivers (verified in [`experiments/prior-art-tasks/CFE/CfeValueTaskAmbiguityProbe.cs`](experiments/prior-art-tasks/CFE/CfeValueTaskAmbiguityProbe.cs)). CFE's `netstandard2.0` asset, which Unity 6 loads, has no `ValueTasks` namespace.
> 2. **`LanguageExt.Core 4.4.9` `CS1703` duplicate assembly:** Dropping its transitive NuGet dependency `Microsoft.CSharp 4.7.0` into `Assets/Plugins/` fails Unity 6 compilation with `CS1703` against Unity's built-in `Microsoft.CSharp.dll`.

---

### B1.2 Library-by-Library Evaluations (with Real Verified Task Code)

Full runnable code for all 14 samples lives in [`experiments/prior-art-tasks/`](experiments/prior-art-tasks/); excerpts below highlight the distinctive idiom and friction of each library.

#### 1. `CSharpFunctionalExtensions` (`3.7.0`)
- **Model & Ergonomics** ([`CFE/Tasks.cs`](experiments/prior-art-tasks/CFE/Tasks.cs)): Four `readonly struct` result types (`Result`, `Result<T>`, `Result<T, E>`, `UnitResult<E>`) plus `readonly struct Maybe<T>`, with ~1,779 static extension methods spanning sync, `Task`, and (`net6+`) `ValueTask` (zero `UniTask` support). Task (a) and Task (c) read cleanly:
  ```csharp
  // (a) CFE/Tasks.cs:33-37 — railway pipeline
  public static Task<string> LoadProfileAsync(string url, CancellationToken ct) =>
      Result.Try(() => FakeNet.GetStringAsync(url, ct), FromHttp)
          .Bind(Parse).Bind(Validate).Match(Ui.Welcome, ToUi);

  // (b) CFE/Tasks.cs:68-73 — Result.Try swallows OCE unless manually rethrown; tuple threads `session`
  public static Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct) =>
      Result.Try(() => Backend.LoginAsync(user, ct),
              e => e is AuthException a ? new ClaimError.LoginFailed(a.Message) : Rethrow<ClaimError>(e))
          .Map(async session => (session, inventory: await Backend.FetchInventoryAsync(session, ct)))
          .Ensure(x => x.inventory.Length < Backend.InventoryCapacity, (ClaimError)new ClaimError.InventoryFull())
          .Map(x => Backend.GrantDailyRewardAsync(x.session, ct))
          .Match(Ui.Reward, ...);

  // (c) CFE/Tasks.cs:82-85 — 0 B lookup
  public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
      settings.TryFind("volume").Bind(ParseFloat).GetValueOrDefault(Settings.DefaultVolume);
  ```
- **Allocation & Unity/AOT story:** `c/present = 0 B`, `c/missing = 0 B`. Chained `Task` extensions allocate **`1,000 B` (`a/ok`) / `1,360 B` (`a/invalid`)** (4.3× Baseline), whereas rewriting Task (a) imperatively using CFE 3.7.0's own built-in `Result<T, E>.TryGetValue(out T, out E)` + `implicit operator Result<T, E>(E)` (`LoadProfileImperativeAsync` in `CFE/Tasks.cs`, `results/CFE.txt`) drops allocations to **`320 B` (`a/ok`) / `528 B` (`a/invalid`)**. Note also a separate CFE detail for Synthesis to check on IL2CPP: CFE's `implicit operator Result<T, E>(T)` (`ResultTE.cs:49`) tests `value is IResult<T, E>`, boxing value-type `T` on `.NET 10` when `E` is a reference type (`24 B` for `Result<int, string>`, `0 B` for `Result<int>` or `Result<int, enum>`). In Unity 6 Mono Minimal/High, `ResultExtensions`'s static field touching `System.Transactions.TransactionManager` throws `TypeInitializationException` (confirmed again here; absent on Unity 6 IL2CPP and Unity 7 CoreCLR/IL2CPP). `Result.Try` converts `OperationCanceledException` into a failure by default (rethrowable via `Result.Configuration.DefaultTryErrorHandler` for string overloads or via the explicit error-mapper delegate on `Try<T, E>`), and `Result.Configuration.DefaultConfigureAwait` defaults to `false` (mutable `public static bool`).
- **Praise & complaints:** Praised as the pragmatic DDD/ROP standard in .NET ([Khorikov's essays](https://enterprisecraftsmanship.com/posts/functional-c-handling-failures-input-errors/)). Community debates cover moving from string-error defaults to `Result<T, Error>` ([`#321`](https://github.com/vkhorikov/CSharpFunctionalExtensions/issues/321)), valueless `Result<E>` ([`#200`](https://github.com/vkhorikov/CSharpFunctionalExtensions/issues/200)), nested `Result<Maybe<T>>` friction ([Discussion `#616`](https://github.com/vkhorikov/CSharpFunctionalExtensions/discussions/616)), and async allocation/stack-trace overhead ([dev.to benchmark](https://dev.to/gramli/net-throwing-exceptions-vs-result-pattern-benchmark-4a62)).

#### 2. `LanguageExt` (`v4.4.9` and `v5.0.0-beta-78`)
- **Model & the v4 → v5 rewrite:** v4 packed hundreds of thousands of lines of code-generated sync/async twin structs (`Aff<A>`/`Eff<A>`, `OptionAsync`/`Option`, `Validation<F, A>`, `Fin<A>`) into a **6.75 MB** `netstandard2.0` DLL with `Reflection.Emit`. In **v5** ([Higher Kinds in C#](https://paullouth.com/higher-kinds-in-c-with-language-ext/); [PR #1327](https://github.com/louthy/language-ext/pull/1327)), Paul Louth bet on C# 11+ **static abstract interface members** (`K<F, A>` HKT traits), deleted `Aff` in favor of unified `Eff<A>`/`IO<A>` threading `EnvIO` (`CancellationToken` + resources), changed `Fin`/`Eff`/`IO`/`Validation` from **`struct` to `class`**, and dropped `netstandard2.0` (`net10.0`-only, **5.20 MB**).
- **Ergonomics** ([`LanguageExtV4/Tasks.cs`](experiments/prior-art-tasks/LanguageExtV4/Tasks.cs), [`LanguageExtV5/Tasks.cs`](experiments/prior-art-tasks/LanguageExtV5/Tasks.cs)): Concise LINQ query composition and native applicative validation (`Apply` in v4; `*` + `.As()` downcast in v5):
  ```csharp
  // (a) LanguageExtV5/Tasks.cs:36-40 & 54-57
  private static Eff<Profile> LoadProfile(string url) =>
      from json in Fetch(url)
      from dto in Parse(json)
      from profile in Eff.lift(() => Validate(dto).ToFin())
      select profile;

  private static Validation<Error, Profile> Validate(ProfileDto dto) =>
      (fun((string name, int level) => new Profile(name, level))
          .Map(ValidName(dto.Name)) * ValidLevel(dto.Level)).As();

  // (b) LanguageExtV5/Tasks.cs:98-105 — EnvIO threads ct, but cancellation becomes Expected Errors.Cancelled!
  private static Eff<int> ClaimDailyReward(string user) =>
      from session in Eff.lift(env => Backend.LoginAsync(user, env.Token))
                      | @catch(e => e.HasException<AuthException>(), e => FailEff<string>(new LoginFailed(e.Message)))
      from inventory in Eff.lift(env => Backend.FetchInventoryAsync(session, env.Token))
      from _ in guard(inventory.Length < Backend.InventoryCapacity, AppErrors.InventoryFull)
      from gold in Eff.lift(env => Backend.GrantDailyRewardAsync(session, env.Token))
      select gold;

  // (c) LanguageExtV5/Tasks.cs:108-111 — Option<T> remains a 0 B struct
  public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
      settings.TryGetValue("volume").Bind(parseFloat).IfNone(Settings.DefaultVolume);
  ```
- **Allocation & Unity/AOT story:** v4 allocates `3,112 B / 3,592 B`; **v5 jumps to `14,863 B / 28,725 B`** (64–69× Baseline: `EnvIO.New` alone = `448 B`, plus class-based free-monad AST nodes, closures, and `Fin` classes!). In Unity 6, v5 is unloadable (`net10.0`-only), and v4 stalls `IL2CPP_CodeGen` for >6 minutes at Minimal stripping and fails `NewType` under High stripping (reflection ctor stripped). Surprisingly, **v5 compiled and ran cleanly on Unity 7 CoreCLR and Unity 7 IL2CPP High** — proving Unity 7 IL2CPP handles HKT static abstract interfaces, though v5's 15–29 KB/call GC cost and `Errors.Cancelled` (`Expected`) semantics rule it out for Unity games.
- **Praise & complaints:** Praised for Haskell/Scala algebraic completeness ([Qiita guide](https://qiita.com/ak_cardamon/items/570d4a658dcf47986863)). Criticized for steep learning curve, giant DLL ([`#673`](https://github.com/louthy/language-ext/issues/673)), Unity setup friction ([`#340`](https://github.com/louthy/language-ext/issues/340)) and Xamarin.iOS AOT failure ([`#537`](https://github.com/louthy/language-ext/issues/537)), and breaking v4→v5 migration footguns ([Discussion `#1566`](https://github.com/louthy/language-ext/discussions/1566)).

#### 3. `OneOf` (`3.0.271`) & `OneOf.SourceGenerator`
- **Model & Ergonomics** ([`OneOf/Tasks.cs`](experiments/prior-art-tasks/OneOf/Tasks.cs)): Highest NuGet adoption in this survey (`84.2 M`). `OneOf<T0..T8>` are `readonly struct`s with exhaustive `Match` and `TryPickT0(out var val, out var remainder)`; `[GenerateOneOf]` creates named subclasses of heap **`class`** `OneOfBase<...>`. No async helpers, no `Bind`/`Map`, no implicit union widening (`fetchError.Match<ProfileLoad>(o => o, s => s)`), and `OneOf.SourceGenerator 3.0.271` crashes with `CS8785` on global-namespace types (`OneOf/Tasks.cs:13-15`):
  ```csharp
  // (a) OneOf/Tasks.cs:43-55 — TryPickT0 early return, manual widening
  var fetched = await FetchAsync(url, ct);
  if (!fetched.TryPickT0(out var json, out var fetchError))
      return fetchError.Match<ProfileLoad>(offline => offline, server => server);
  var parsed = Parse(json);
  if (!parsed.TryPickT0(out var dto, out var corrupted)) return corrupted;
  return Validate(dto).Match<ProfileLoad>(profile => profile, invalid => invalid);

  // (b) OneOf/Tasks.cs:105-114 — clean early return; cancellation propagates untouched
  var login = await LoginAsync(user, ct);
  if (!login.TryPickT0(out var session, out var failed)) return failed;
  var inventory = await Backend.FetchInventoryAsync(session, ct);
  if (inventory.Length >= Backend.InventoryCapacity) return new InventoryFull();
  return await Backend.GrantDailyRewardAsync(session, ct);

  // (c) OneOf/Tasks.cs:131-138 — OneOf<float, None> (0 B)
  public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
      ReadVolume(settings).Match(volume => volume, none => Settings.DefaultVolume);
  ```
- **Allocation & Unity/AOT story:** `440 B / 648 B / 0 B / 0 B` (`OneOf<float, None>` is `0 B`; `OneOfBase` class adds `+208 B` on Task (a)). Clean `99 KB` `netstandard2.0` DLL — **100% PASS across every Unity 6 and Unity 7 Mono/CoreCLR/IL2CPP Minimal/High run**.
- **Praise & complaints:** Praised for true compile-time exhaustiveness and zero dependencies. Criticized because `[GenerateOneOf]` only supports `class`, not `struct` ([`#177`](https://github.com/mcintyre321/OneOf/issues/177)), lacks `IsX`/`AsX` ([`#93`](https://github.com/mcintyre321/OneOf/issues/93)) and implicit `OneOf` → `Task<OneOf>` casts ([`#152`](https://github.com/mcintyre321/OneOf/issues/152)), and has slowed release cadence since May 2024.

#### 4. `ErrorOr` (`2.1.1`)
- **Model & Ergonomics** ([`ErrorOr/Tasks.cs`](experiments/prior-art-tasks/ErrorOr/Tasks.cs)): `readonly record struct ErrorOr<T>` holding either `T` or `List<Error>`, paired with a fixed `Error` struct (`Code`, `Description`, `ErrorType`, `NumericType`, optional `Metadata`), implicit conversions, and `Task<ErrorOr<T>>` (`Then`, `ThenAsync`, `FailIf`, `Match`, `MatchFirst`). No `Option<T>`, no `Try`, no `Combine`:
  ```csharp
  // (a) ErrorOr/Tasks.cs:27-31 — slick implicit conversions & Task chain
  public static Task<string> LoadProfileAsync(string url, CancellationToken ct) =>
      FetchAsync(url, ct).Then(Parse).Then(Validate).Match(Ui.Welcome, ToUi);

  // (b) ErrorOr/Tasks.cs:87-94 — cancellation propagates cleanly
  public static Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct) =>
      LoginAsync(user, ct)
          .ThenAsync(async session => (session, inventory: await Backend.FetchInventoryAsync(session, ct)))
          .FailIf(x => x.inventory.Length >= Backend.InventoryCapacity, AppErrors.InventoryFull)
          .ThenAsync(x => Backend.GrantDailyRewardAsync(x.session, ct))
          .MatchFirst(Ui.Reward, e => e == AppErrors.InventoryFull ? Ui.InventoryFull : Ui.LoginFailed(e.Description));

  // (c) ErrorOr/Tasks.cs:109-116 — no Option type; Error.NotFound allocates 88 B List<Error>!
  public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
      TryGetVolume(settings).MatchFirst(volume => volume, _ => Settings.DefaultVolume);
  ```
- **Allocation & Unity/AOT story:** `472 B / 848 B / 0 B / 88 B`. **Critical structural trap:** returning *even one static `Error`* allocates **`88 B`** (`new List<Error> { error }`). Passed **100%** of Unity 6 & Unity 7 Mono/CoreCLR/IL2CPP smoke runs (`70 KB`, needs `Microsoft.Bcl.HashCode` on Unity 6).
- **Praise & complaints:** Praised for low-ceremony implicit conversions and ASP.NET Clean Architecture fit. Criticized for always allocating `List<Error>`, missing `Combine` ([`#120`](https://github.com/error-or/error-or/issues/120)), missing `Exception` payload ([`#114`](https://github.com/error-or/error-or/issues/114)), non-exhaustive string matching, and a prior maintenance hiatus ([`#143`](https://github.com/error-or/error-or/issues/143)).

#### 5. `FluentResults` (`4.0.0`)
- **Model & Ergonomics** ([`FluentResults/Tasks.cs`](experiments/prior-art-tasks/FluentResults/Tasks.cs)): Heap **`class`** `Result<T>` storing `List<IReason>` (extensible OOP `Error` subclasses with `CausedBy` chains and `Metadata`), `Result.Merge`, `Result.Try`, and `Bind`/`Map` (`Task` + `ValueTask` in `FluentResults.Extensions`). No `Match` and no `Option<T>`:
  ```csharp
  // (a) FluentResults/Tasks.cs:28-35 & 67-71 — Result.Merge accumulates errors; manual IsSuccess check
  var result = await FetchAsync(url, ct).Bind(Parse).Bind(Validate);
  return result.IsSuccess ? Ui.Welcome(result.Value) : ToUi(result.Errors);

  private static Result<Profile> Validate(ProfileDto dto) =>
      Result.Merge(Result.FailIf(string.IsNullOrEmpty(dto.Name), NameEmpty),
                   Result.FailIf(dto.Level is < 1 or > 100, LevelRange))
          .Bind(() => Result.Ok(new Profile(dto.Name!, dto.Level)));

  // (b) FluentResults/Tasks.cs:90-94 — Task<Result<T>>.Bind (note: bare async lambdas hit CS0121 vs ValueTask!)
  var result = await LoginAsync(user, ct).Bind(s => CheckInventoryAsync(s, ct)).Bind(s => GrantAsync(s, ct));

  // (c) FluentResults/Tasks.cs:127-131 — 208 B per float lookup!
  var result = TryGetVolume(settings);
  return result.IsSuccess ? result.Value : Settings.DefaultVolume;
  ```
- **Allocation & Unity/AOT story:** **`1,848 B / 2,456 B / 208 B / 208 B`**. Micro-diagnosis: `Result.Ok(0.5f)` alone allocates `112 B` (`Result<T>` + `List<IReason>`), and checking `IsSuccess` + `Value` allocates another `96 B` via `Reasons.OfType<IError>()` LINQ enumeration! Passed all Unity 6 & Unity 7 smoke runs once working around the `Task`/`ValueTask` `CS0121` ambiguity, though `Result.Try` swallows `OperationCanceledException` into `ExceptionalError`.
- **Praise & complaints:** Praised for OOP error hierarchies and `CausedBy` root-cause chains ([Qiita guide](https://qiita.com/sho_ymgc/items/29d56623f198b0f0aafc)). Structural heap/list allocation overhead is measured directly above (`208 B` on Task (c), `1,848 B` on `a/ok`); community issues raise `Result.Try` async lambda ambiguity ([`#179`](https://github.com/altmann/FluentResults/issues/179)), C# 9 record boilerplate reduction ([`#79`](https://github.com/altmann/FluentResults/issues/79)), global static `Result.Setup`, and a missing `4.0.0` changelog ([`#237`](https://github.com/altmann/FluentResults/issues/237)).

#### 6. `Ardalis.Result` (`10.1.0`)
- **Model & Ergonomics** ([`ArdalisResult/Tasks.cs`](experiments/prior-art-tasks/ArdalisResult/Tasks.cs)): Heap **`class`** `Result<T>` keyed on a rigid 11-value REST/HTTP `ResultStatus` enum (`Ok`, `NotFound`, `Unauthorized`, `Invalid`, `Conflict`, `Unavailable`, `CriticalError`, ...) with `Errors` strings and `ValidationErrors`. No generic `E`, no `Match`, no `Option<T>`. In Task (a), carrying an arbitrary HTTP status code (`Server(int)`) requires stringifying it into `CriticalError("503")` and parsing it back (`ArdalisResult/Tasks.cs:25,45`); in Task (b), `InventoryFull` must be shoehorned into `ResultStatus.Conflict`; Task (c) uses `Result<float>.NotFound()`.
- **Allocation & Unity/AOT story:** `664 B / 1,016 B / 64 B / 64 B`. Passed all Unity 6 & Unity 7 smoke runs (`45 KB`), but pulls `System.Text.Json 8.0.4` + 3 transitive DLLs (~700 KB) on Unity 6.
- **Praise & complaints:** Praised for ASP.NET Core Clean Architecture conventions; its fixed `ResultStatus` enum cannot carry typed domain payloads without stringifying them into `Errors` (seen directly in `ArdalisResult/Tasks.cs:25,45`). Community issues also discuss ASP.NET `ProblemDetails` formatting ([`#193`](https://github.com/ardalis/Result/issues/193)) and paging info ([`#71`](https://github.com/ardalis/Result/issues/71)).

#### 7. `DotNext` (`6.16.0` & `3.3.1` — `Result`, `Optional`)
- **Model & Ergonomics** ([`DotNext/Tasks.cs`](experiments/prior-art-tasks/DotNext/Tasks.cs)): Systems-grade `readonly struct` primitives: `Result<T>` (`Exception`-backed), `Result<T, TError> where TError : struct, Enum` (added in v4+, zero-alloc on both paths, supports `[Flags]` validation), and 3-state `Optional<T>` (Present / Null / Undefined) with `|` coalescing:
  ```csharp
  // (a) DotNext/Tasks.cs:41-45 & 74-82 — [Flags] enum validation is 0 B, but payload errors require Exception wrapper
  var result = (await FetchAsync(url, ct)).Convert(Parse).Convert(dto => ToResult(Validate(dto)));

  // (c) DotNext/Tasks.cs:143-146 — 0 B Optional<T>, but IReadOnlyDictionary.TryGetValue shadows extension!
  public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
      DotNext.Collections.Generic.Dictionary.TryGetValue(settings, "volume")
          .Convert(ParseFloat) | Settings.DefaultVolume;
  ```
- **Allocation & Unity/AOT story:** **`312 B / 728 B / 0 B / 0 B`** (tied for lowest Result-library allocation!). **Unity 6 incompatibility:** `DotNext 6.16.0` is **`net10.0`-only** (unloadable in Unity 6); the last `netstandard2.1` version (`DotNext 3.3.1`) lacks `Result<T, TError>` *and* **crashes Unity 6 `6000.0.85f2` IL2CPP Minimal** inside `OrderingCompareExtensions.TryCompareAsFunctionPointerType` due to `delegate*` function pointers (passes only under High stripping). On **Unity 7**, `DotNext 6.16.0` passed CoreCLR and IL2CPP (Minimal & High) cleanly.
- **Praise & complaints:** Praised for zero-alloc `readonly struct` / `ref`-return engineering. Its `where TError : struct, Enum` constraint cannot carry typed payloads (forcing an `Exception` wrapper in `DotNext/Tasks.cs`); community discussions also raise `default(Result<T>)` traps ([`#266`](https://github.com/dotnet/dotNext/issues/266)), adopting .NET 11 unions ([Discussion `#288`](https://github.com/dotnet/dotNext/discussions/288)), and dropping `netstandard2.x`.

#### 8. `Optional` (`nlkl/Optional` `4.0.0`)
- **Model & Ergonomics** ([`OptionalNlkl/Tasks.cs`](experiments/prior-art-tasks/OptionalNlkl/Tasks.cs)): Tiny (`33.5 KB`) `struct Option<T>` and `Option<T, TException>` (unconstrained `TException` acts as `Result<T, E>`). Clean sync `FlatMap`/`Match`/`ValueOr`, but **no async combinators** (long-standing 2017 request [`#44`](https://github.com/nlkl/Optional/issues/44); Task (b) nests `async` lambdas inside `login.Match(...)`), no `readonly struct`, no NRT annotations, and no NuGet release since `4.0.0` (`2018-02`) / `5.0.0-alpha` (`2019-02`).
- **Allocation & Unity/AOT story:** `320 B / 528 B / 24 B / 24 B` (the `24 B` comes solely from `GetValueOrNone` taking `IEnumerable<KVP>` instead of `IReadOnlyDictionary`; direct `TryGetValue` + `Option` is `0 B`). Passed **100%** of Unity 6 & Unity 7 smoke runs.

#### 9. `Dunet` (`1.16.2`) & Other Source-Generated Unions
- **Model & Ergonomics** ([`Dunet/Tasks.cs`](experiments/prior-art-tasks/Dunet/Tasks.cs)): Incremental Roslyn source generator for `[Union] public partial record` hierarchies generating `Match`/`MatchAsync` and shipping a **`CS8509` `DiagnosticSuppressor`** (verified empirically: deleting one variant arm from `ToUi` immediately restores `warning CS8509`!). No `Bind`/`Map` (control flow stays plain C#):
  ```csharp
  // (a) Dunet/Tasks.cs:13-20 & 93-99 — exhaustive switch with NO `_ =>` discard arm!
  [Union(EnableImplicitConversions = false)] // avoids `LoadError e = 404;` from ServerError(int)!
  public partial record LoadError {
      public partial record Offline;
      public partial record ServerError(int Status);
      public partial record Corrupted;
      public partial record Invalid(IReadOnlyList<string> Problems);
  }
  private static string ToUi(LoadError error) => error switch {
      LoadError.Offline => Ui.Offline,
      LoadError.ServerError(var status) => Ui.Server(status),
      LoadError.Corrupted => Ui.Corrupted,
      LoadError.Invalid(var problems) => Ui.Invalid(problems),
  };
  ```
- **Allocation & Unity/AOT story:** `328 B / 536 B / 24 B / 24 B` — every variant is a heap `record class`, allocating `24 B` even for `Option<float>.None`. Top open issue is **`record struct` union support** ([`domn1995/dunet#101`](https://github.com/domn1995/dunet/issues/101)); Roslyn version coupling ([`#305`](https://github.com/domn1995/dunet/issues/305)) requires targeting Roslyn `4.3.0` for Unity 6.
- **Sibling union generators & analyzers:**
  - `RhoMicro.CodeAnalysis.UnionsGenerator` (unlisted at `22.0.3`, superseded by **`RhoMicro.CodeAnalysis.Janus`** `24.1.9`, 4.5 K downloads): proves zero-alloc tagged **`struct` unions** are feasible via Roslyn generators, though attribute syntax is heavier than Dunet's records.
  - `N.SourceGenerators.UnionTypes` (`0.28.2`, 154 K downloads): attribute-driven struct/class unions.
  - `ExhaustiveMatching.Analyzer` (`0.5.0`, 1.25 M downloads, dormant since 2020): `[Closed(...)]` analyzer flagging missing `switch` cases on classes/enums via explicit diagnostic rules rather than `CS8509` suppression.

#### 10. `ValueOf` → `StronglyTypedId` → `Vogen` (`8.0.7`) — The Generator Pattern Evolution
- **Three-generation arc** ([`Vogen/Tasks.cs`](experiments/prior-art-tasks/Vogen/Tasks.cs)):
  1. `ValueOf` (`2.0.31`, dormant): CRTP heap `class` + `Expression.New` (AOT-unfriendly, allows invalid `new T()` — [`#13`](https://github.com/mcintyre321/ValueOf/issues/13)).
  2. `StronglyTypedId` (`1.0.0-beta08`, stalled): `IIncrementalGenerator` emitting zero-alloc `readonly partial struct` IDs.
  3. **`Vogen`** (`8.0.7`, 9.11 M downloads, very active): `readonly partial struct` generator + **40+ Roslyn analyzers forbidding `default(T)` and `new T()`** + non-throwing **`TryFrom(...)` returning `ValueObjectOrError<T>`** + `[Instance("Default", ...)]`.
- **Allocation & lesson for NOPE 2.0:** `320 B / 552 B / 0 B / 0 B`. Vogen is not a control-flow library, but it establishes the **gold-standard C# struct-safety pattern**: zero-allocation `readonly struct`s *paired with Roslyn analyzers that outlaw uninitialized `default(T)`*!

#### 11. `UniTask` (`2.5.11` — `SuppressCancellationThrow` / `(bool, T)`)
- **Model & Ergonomics** ([`UniTaskPlain/Tasks.cs`](experiments/prior-art-tasks/UniTaskPlain/Tasks.cs)): Pooled `readonly struct UniTask<T>` running on Unity's `PlayerLoop` (11.3 K GitHub stars). Not a Result/Option library; its non-throwing cancellation idiom `SuppressCancellationThrow()` returns `(bool IsCanceled, T Result)`:
  ```csharp
  // (b) UniTaskPlain/Tasks.cs:58-75 — avoids OCE throw, but repeats 3x per flow
  var (loginCanceled, session) = await Backend.LoginAsync(user, ct)
      .AsUniTask(useCurrentSynchronizationContext: false).SuppressCancellationThrow();
  if (loginCanceled) return Ui.Canceled;
  var (invCanceled, inventory) = await Backend.FetchInventoryAsync(session, ct)
      .AsUniTask(useCurrentSynchronizationContext: false).SuppressCancellationThrow();
  if (invCanceled) return Ui.Canceled;
  ```
- **Allocation & caveats:** `232 B / 416 B / 0 B / 0 B` (ties Baseline). Caveats: only suppresses throwing at the leaf source (must be re-checked at every layer); `AsUniTask()` throws when `SynchronizationContext.Current == null`; and an open Nov 2026 bug ([`Cysharp/UniTask#742`](https://github.com/Cysharp/UniTask/issues/742)) notes `SuppressCancellationThrow()` skipping `GetResult()` and leaking pooled `IUniTaskSource` on certain paths.

#### 12. `R3`'s `Result` Type (`1.3.1`)
- **Model & Ergonomics** ([`R3/Tasks.cs`](experiments/prior-art-tasks/R3/Tasks.cs)): `R3.Result` is a **non-generic, 8-byte `readonly struct`** (`Exception?`) built solely as the terminal completion argument of `Observer<T>.OnCompleted(Result)` (Success vs `Failure(Exception)`). It carries **no value `T`**, **no typed error `E`**, and **no `Map`/`Bind`/`Match`**. Using it for Tasks (a)/(b) forces unsafe `(Profile? Value, Result Status)` tuples and `Exception` subclasses (`InvalidProfileException`, `InventoryFullException`); Task (c) falls back to Baseline.
- **Allocation & critical takeaway:** `312 B / 624 B / 0 B / 0 B`. Because R3 is rapidly becoming standard in Unity projects (4,059 stars), **`R3.Result` creates a direct `CS0104` name collision** with any library exporting `Result` in a common namespace (already documented in NOPE #111).

---

## B2. Other Languages & C# 9 vs. C# 14 Expressibility

Full citations (115 canonical URLs across official RFCs/specs and EN/JA/KO/ZH community articles, accessed `2026-12-08`) live in [`research-b/b2-notes.md`](research-b/b2-notes.md).

### B2.1 What Made Each Language Pleasant (and Where Each Hurts)

| Language / Library | Core Idea That Makes It Pleasant | Key Failure / Pitfall Lesson | Expressible in Unity 6 (C# 9) / Unity 7 (C# 14)? |
|---|---|---|---|
| **Rust** (`Result`, `?`, `thiserror`/`anyhow`, `Option`, `#[must_use]`) | Postfix `?` (`Try` / `FromResidual`, [RFC 3058](https://rust-lang.github.io/rfcs/3058-try-trait-v2.html)) **automatically widens** `E1 → E2` via `From`; `let Ok(v) = r else { return ...; }` ([RFC 3137](https://rust-lang.github.io/rfcs/3137-let-else.html)); crisp split between library enums ([`thiserror`](https://github.com/dtolnay/thiserror)) and app erased reports + `.context()` ([`anyhow`](https://github.com/dtolnay/anyhow)); `#[must_use]` compiler lint; lazy `ok_or_else` / `inspect` / `transpose`. | Without automatic `From` widening, `?` degrades into repetitive `.map_err(...)`; mixing library `anyhow` erases matchable errors ([Qiita guide](https://qiita.com/0h-n0/items/36b6071417025136f2a4), [Juejin](https://juejin.cn/post/7625941919236390947)). | **Partial:** No `?` syntax (`TryGetValue` emulates `let ... else`); `thiserror`/`anyhow` split maps to `Result<T, E>` + lightweight `Error` + `.WithContext()`; `#[must_use]` emulated via UPM Roslyn Analyzer (`NOPE001`). |
| **Swift 6** (typed throws [SE-0413](https://github.com/swiftlang/swift-evolution/blob/main/proposals/0413-typed-throws.md), `Result`, `try?`, `guard let`, [SE-0047](https://github.com/swiftlang/swift-evolution/blob/main/proposals/0047-nonvoid-warn.md)) | `throws(MyError)` gives exhaustive `do`/`catch` and zero existential boxing (`throws(Never)` unifies throwing/non-throwing generics); `guard let ... else { return }` keeps happy path unindented; **every non-`Void` function is must-use by default** (`@discardableResult` opt-out); `try?` bridges to optional. | **Typed throws vs cancellation clash:** `CancellationError` conforms to `Error`, so an `async throws(AppError)` function calling `Task.sleep` fails to compile unless `AppError` absorbs `CancellationError` or drops back to untyped `throws` ([SE-0304](https://github.com/swiftlang/swift-evolution/blob/main/proposals/0304-structured-concurrency.md)). | **Strong analogue:** `if (!r.TryGetValue(out var v, out var e)) return e;` mirrors `guard let`; keeping cancellation on `UniTask`/`Awaitable` and domain errors on `Result<T, E>` **avoids Swift 6's `CancellationError` collision**. |
| **Kotlin + Arrow 2.x** (`kotlin.Result`, `runCatching`, `Either`, [`Raise<E>`](https://arrow-kt.io/learn/typed-errors/from-either-to-raise/)) | Arrow's `either { val x = step().bind(); ensure(cond) { err } }` gives imperative early return *and* inline error accumulation via [`zipOrAccumulate` / `mapOrAccumulate`](https://arrow-kt.io/learn/typed-errors/validation/) (`NonEmptyList<E>`); Kotlin 2.2 Context Parameters ([KEEP-0367](https://github.com/Kotlin/KEEP/blob/main/proposals/KEEP-0367-context-parameters.md)) remove receiver clutter; Arrow's `nonFatalOrThrow()` rethrows cancellation. | **Notorious `runCatching` bug:** stdlib `runCatching` catches `Throwable`, silently swallowing `CancellationException` and breaking structured concurrency ([`kotlinx.coroutines#1814`](https://github.com/Kotlin/kotlinx.coroutines/issues/1814), [Qiita](https://qiita.com/grhg/items/7fff6f8f291352c319be), [Velog](https://velog.io/@mraz3068/Coroutine-CancellationException-UseCase), [Juejin](https://juejin.cn/post/7628131346834473010)) — **1:1 twin of NOPE #59!** | **No `Raise` non-local return** (Kotlin's `Raise` uses control-flow exceptions internally, unacceptable in Unity hot paths); **YES** to `nonFatalOrThrow()` discipline (`catch (OperationCanceledException) { throw; }`) and `Validate`/`Combine` helpers. |
| **F#** (`Result`, [`FsToolkit.ErrorHandling`](https://github.com/demystifyfp/FsToolkit.ErrorHandling), Wlaschin ROP) | Computation expressions unify sync/async/validation: `result { let! x = ... }` (fail-fast) vs `validation { let! a = ... and! b = ... }` ([RFC FS-1063](https://github.com/fsharp/fslang-design/blob/main/FSharp-5.0/FS-1063-support-letbang-andbang-for-applicative-functors.md) `MergeSources` error accumulation). | **`FsToolkit` v5 lesson:** removed `MergeSources` (`and!`) from fail-fast `result {}` because silently failing fast inside `and!` misled users. **Wlaschin's [*"Against ROP"*](https://fsharpforfunandprofit.com/posts/against-railway-oriented-programming/):** never wrap bugs/crashes, diagnostics, or hot inner loops in `Result`. | **No computation expressions** in C# (LINQ allocates closures and breaks on `await`); adopt FsToolkit v5's unambiguous fail-fast vs accumulating split and Wlaschin's boundary rules. |
| **Zig** ([Error unions](https://ziglang.org/documentation/master/), `try`, `errdefer`, Error Return Traces) | `try` = `catch \|err\| return err`; `errdefer` runs cleanup **only on error exit**; discarding an error union is a compile error; **Error Return Traces** ([Kelley 2018](https://andrewkelley.me/post/zig-january-2018-in-review.html)) record `@returnAddress()` into a stack buffer on propagation with **zero heap allocation**. | Inferred error sets (`!T`) disable recursion and leak implementation details across public API boundaries. | **No `try`/`errdefer` or hidden register traces** in C#; approximate Error Return Traces with zero-alloc compile-time `[CallerFilePath]`/`[CallerLineNumber]` + failure-only `.WithContext(...)`. |
| **Go** (`(T, error)`, `errors.Is`/`As`/`%w`/`Join`) | Dead-simple explicit control flow (`if err != nil`); Go 1.13 [`%w` wrapping + `errors.Is`/`As`](https://go.dev/blog/go1.13-errors) and Go 1.20 [`errors.Join`](https://go.dev/doc/go1.20) solve context chains and multi-errors with tiny API surface. | Seven years of error-syntax proposals (`check`/`handle`, `try`, `?`) rejected ([Go Blog, June 2025](https://go.dev/blog/error-syntax)). Compiler allows silent ignored errors (needs [`errcheck`](https://github.com/kisielk/errcheck)); `(T, error)` leaves `T` readable on failure; typed-`nil` interface trap ([Go FAQ](https://go.dev/doc/faq#nil_error), [yunabe.jp](https://www.yunabe.jp/docs/golang_pitfall.html)). | Go's history illustrates explicit guard returns in languages without `?`, while its pitfalls motivate a tagged `Result` (not `(T, E)` tuples), guarding against `default(Result)`, and bundling an `errcheck`-like Roslyn analyzer. |
| **TypeScript** ([`neverthrow`](https://github.com/supermacro/neverthrow), [`Effect`](https://effect.website/docs/error-management/expected-errors/)) | `neverthrow` emulates `?` via two-way JS generators (`safeTry(function* () { const x = yield* step(); })`) + [`eslint-plugin-neverthrow`](https://github.com/ninoseki/eslint-plugin-neverthrow/blob/main/docs/rules/must-use-result.md). **`Effect<A, E, R>`** formalizes the **3-way failure ontology** in `Cause<E>`: `Fail(E)` (expected), `Die(defect)` (bugs), `Interrupt` (cancellation — never caught by `catchTag`/`catchAll`!). | C# `yield return` is one-way (cannot return unwrapped `T` back into the method), so `safeTry`/`Effect.gen` cannot port to C# iterators. Effect's full runtime carries steep framework lock-in ([Zenn](https://zenn.dev/bitkey_dev/articles/192224cc6b66d1), [Velog](https://velog.io/@j_6367/Typescript%EC%9D%98-Effect-TS-%EC%82%AC%EC%9A%A9%ED%95%B4%EB%B3%B4%EA%B8%B0)). | **Direct validation of NOPE 2.0's thesis:** stay lightweight like `neverthrow`, adopt `Effect`'s strict 3-way split (`Result` = `Fail`, uncaught `Exception` = `Die`, `OperationCanceledException` = `Interrupt`). |
| **Elm & Haskell** ([Elm Guide](https://guide.elm-lang.org/error_handling/), [`Data.Validation`](https://hackage.haskell.org/package/validation/docs/Data-Validation.html)) | **Elm:** zero user-code exceptions + [*"Compiler Errors for Humans"*](https://elm-lang.org/news/compiler-errors-for-humans). **Haskell:** proves mathematically why **`Monad` (`>>=`) cannot accumulate errors** (continuation `a -> m b` cannot run without `a`), whereas **`Applicative` (`Validation` + `Semigroup`)** combines independent failures; [`ApplicativeDo`](https://ghc.gitlab.haskell.org/ghc/doc/users_guide/exts/applicative_do.html) desugars independent steps automatically. | Full monad transformer stacks (`ExceptT`) collapse ergonomics in OOP languages like C#. | Write Elm-grade Roslyn diagnostic messages + quick fixes; keep sequential `Bind`/`TryGetValue` fail-fast and expose explicit applicative `Validate`/`Combine` for accumulation. |

---

### B2.2 Deep Dive on the Four Cross-Cutting Themes (C# 9 vs. C# 14)

#### (i) Early-Return Ergonomics — The `?` Problem in C# (Empirical `TryAwait` Verdict)

To avoid hand-waving about whether C# can emulate Rust's `?` via custom `[AsyncMethodBuilder]` (`async Result<T>` / `async ResultTask<T>`), we built and benchmarked [`experiments/early-return/TryAwait/`](experiments/early-return/TryAwait/) (`Core.cs`, `ResultTask.cs`, `SafeResult.cs`, `ArityProbe.cs`, `NestedProbe.cs`, `MethodBuilderProbe.cs`) in Release on `.NET 10.0.11 Arm64` with `DOTNET_TieredCompilation=0` ([`results/TryAwait-tc0.txt`](experiments/early-return/results/TryAwait-tc0.txt), host `uptime` load `5.13 / 6.11 / 14.03`) and default tiering (load `5.36–6.1`; note that the initial [`results/TryAwait.txt`](experiments/early-return/results/TryAwait.txt) run used a 30 ms sleep under heavy load without guaranteeing Tier-1 codegen, inflating ratios):

| Mechanism | C# 9 (U6) | C# 14 (U7) | 3-Step Latency `TC=0` (ok / fail)* | Alloc `.NET 10` (ok / fail) | `using` / `finally` Safe? | Works for `Result<T, E>`? | Critical Hazards / Verdict |
|---|:---:|:---:|---:|---:|:---:|:---:|---|
| **`if (!r.TryGetValue(out var v, out var e)) return e;`** | Yes | Yes | **`15.6 ns` / `10.1 ns`** *(def: `35.8 / 20.9 ns`; `~9–21 ns` fail across runs)* | **`0.0 B` / `0.0 B`** *(players unmeasured)* | **Yes** | **Yes (any arity)** | **Baseline idiom (requirement, not a differentiator — CFE 3.7.0 already ships `Result<T, E>.TryGetValue(out T, out E)` + implicit `E`).** Compiles, and runs `finally` on both paths, inside `async UniTask` on `.NET 10` (verifier probe). Untested with `Awaitable` and on players. Zero IL2CPP state-machine bloat, normal debugger stepping. (NOPE 1.x lacks the 2-out overload.) |
| **`async Result<T>` (`await` abandons state machine)** | Arity-1 only | Arity-1 only | `16.9 ns` / `17.3 ns` *(def: `60.5 / 50.2 ns`)* | `0.0 B` / `0.0 B` | **NO — silently skipped!** | **NO** (`CS1983`/`CS8940`) | **Unsuitable as core.** Roslyn guards `finally` with `if (<>1__state < 0)`; abandoning the state machine leaks `NativeArray`, `UnityWebRequest`, locks. In this prototype, awaiting failed `Result<T>` inside plain `async Task` crashes (`exit 134`) because the awaiter throws from `UnsafeOnCompleted`; resuming foreign builders and throwing from `GetResult()` turns this into a catchable `InvalidOperationException` (verified). Remaining inherent blockers: arity-1 wall and skipped `using`/`finally`. |
| **`async ResultTask<T>` (intrusive pooled builder)** | Arity-1 only | Arity-1 only | Sync `31.2`/`26.8 ns`; Susp `87.9`/`96.0 ns` *(def: `92.7`/`83.7`; `224.1`/`232.5 ns`)* | `0.0 B` / `0.0 B` | **NO — silently skipped!** | **NO** (`CS1983`) | Same `using`/`finally` skip hazard on both sync-fail and async-fail, plus IL2CPP per-method `(TStateMachine, TAwaiter)` codegen bloat. |
| **`async SafeResult<T>` (cached sentinel exception)** | Arity-1 only | Arity-1 only | `17.1 ns` / **`1,691.6 ns`** *(def: `66.8 / 1,915.3 ns`)* | `0.0 B` / **`72.0 B`** *(def: `176.0 B`)* | Yes *(breaks `catch(Exception)`!)* | **NO** (`CS1983`) | **Unsuitable for hot paths.** Any user `catch (Exception)` silently swallows domain failure; breaks debugger "break on throw"; costs **`~1.7–1.9 µs` and `72–176 B` per failure (`87–194×` a `TryGetValue` early return depending on JIT tiering)**. |
| **LINQ query (`from a in ... from b in ...`)** | Yes | Yes | Slow (closures) | Allocates display classes | Yes | Same `E` only | Incompatible with `await`; closure allocations on every multi-`from` step. |
| **Fluent `Bind` / `Map` + `TState` overloads** | Yes | Yes | Fast with `static` lambdas | `0 B` with `TState` | Yes | Yes | Good for short 2–3 step transforms; painful when threading local variables across async steps (`CFE/Tasks.cs:71` tuple hack). |
| **Roslyn Source Generator / C# 12 Interceptors** | No interceptors | Requires consumer `csc.rsp` | N/A | N/A | N/A | N/A | Interceptors cannot inject caller `return` statements; in Unity 7 they require each consumer project to maintain a `csc.rsp` listing both `Unity.Burst.Interceptors` and NOPE's namespace (see B4.2 #9). |

*\*Timing note: `TC=0` = `DOTNET_TieredCompilation=0` (`results/TryAwait-tc0.txt`, M4 Max arm64, `uptime` load `5.13 / 6.11 / 14.03`); `def` = default tiering (`load 5.36–6.1`). All timings are 3-step chains including a delegate call per step; for `SafeResult<T>` fail, cross-verification measured `1,705.9 ns` vs `8.8 ns` (`194×`, `TC=0`) and `1,815.9 ns` vs `20.9 ns` (`87×`, default tiering).*

> **Core B2/B4 takeaway on `?`:** Even C# 14's method-level `[AsyncMethodBuilder(typeof(TwoMBuilder<,>))]` fails with `CS1983` for 2-arity `Result<T, E>` (`MethodBuilderProbe.cs`), and `await`-as-`?` on 1-arity `Result<T>` skips `using`/`finally` unless it pays sentinel-exception unwinding (`~1.7–1.9 µs` + `72–176 B`, `87–194×` slower) and breaks `catch (Exception)`. **Make `if (!r.TryGetValue(out var v, out var e)) return e;` (+ implicit `E → Result<T, E>`) the baseline early-return idiom** (matching what CFE 3.7.0 already provides), alongside lean `Bind`/`Map`/`Match` combinators for linear pipelines.

#### (ii) Error Context and Tracing
- **Happy path = `0 B`:** Store nothing beyond the `Result` discriminant and payload.
- **Leaf provenance (works in Unity 6 C# 9 AND Unity 7 C# 14):** Attach `[CallerFilePath]`, `[CallerLineNumber]`, `[CallerMemberName]`, and polyfilled `internal` `[CallerArgumentExpression]` (populated inside Unity `6000.0.85f2` IL2CPP; `0 B/op` verified on `.NET 10` only — see B4.2 #10) on opt-in/debug `Error` factories as compile-time interned constants. Document `-pathmap:` so shipping builds don't leak local filesystem paths.
- **Failure-only context chains (`anyhow` / Go `%w` style):** `.WithContext("loading save slot")` allocates a lightweight linked/immutable inner `Error` node *only on the failure path*, supporting `HasCode(...)` / `Unwrap()` traversal without expensive `System.Diagnostics.StackTrace` captures. On Unity 7 (C# 14 / .NET 10), an `[InterpolatedStringHandler]` lets `.WithContext($"slot {id}")` skip string formatting completely when `result.IsSuccess`!

#### (iii) Must-Use Enforcement
- C# lacks Rust's `#[must_use]` and Swift's default warn-unused (`SE-0047`), and `.NET`'s global `IDE0058` is too noisy (`List.Remove`, `StringBuilder.Append`, Unity builders).
- **Solution (identical on Unity 6 & Unity 7):** Ship a UPM-bundled Roslyn analyzer (`RoslynAnalyzer` asset label, targeting `netstandard2.0` + `Microsoft.CodeAnalysis.CSharp 4.3.0`):
  - `NOPE001`: Unused `Result<T, E>`, `Result<T>`, `UniTask<Result<...>>`, `Awaitable<Result<...>>` expression statement (explicit opt-out via `_ = expr;`), with Elm-grade wording and IDE CodeFixes (`Handle with TryGetValue`, `Discard with _ =`).
  - `NOPE002`: Unchecked `.Value`/`.Error` access or `default(Result<T, E>)` construction (Vogen lesson).
  - `NOPE003`: Catching `Exception` in `async` code without rethrowing `OperationCanceledException` (Kotlin `runCatching` / NOPE #59 lesson).

#### (iv) Validation That Accumulates Errors
- Respect Haskell's `Monad` vs `Applicative` proof and `FsToolkit.ErrorHandling` v5's lesson: **keep `Result` fail-fast** (`TryGetValue`, `Bind`), and provide explicit **applicative entrypoints** (`Result.Validate(r1, r2, ...)` / `PartitionResults`) returning `Result<TCombined, ErrorList<E>>`.
- **Unity-native zero-alloc trick:** Design `ErrorList<E>` as a `readonly struct` storing **the first error inline (`_first`)** plus an overflow `E[]?` / `List<E>?` (`_rest`) allocated **only when ≥2 errors occur** — making 0-error and 1-error paths completely `0 B`, unlike `ErrorOr`'s `88 B` single-error `List<Error>`! On Unity 7 (C# 14), expose `ReadOnlySpan<E>` views and `ref struct` stack-only `ValidationScope<E>` accumulators.

---

## B3. Cysharp Philosophy (and VContainer)

Full primary-source analysis (English & Japanese essays on `neue.cc`, `tech.cygames.co.jp`, `medium.com/@neuecc`, `hadashia.hatenablog.com`, SpeakerDeck, Qiita, and GitHub READMEs/source, accessed `2026-12-08`) lives in [`research-b/b3-notes.md`](research-b/b3-notes.md).

### B3.1 Core Architecture Across the 8 Flagship Libraries

| Library | Structural Pain Removed at the Source | Key Compiler / Runtime Mechanism | What It Deliberately Refuses to Support |
|---|---|---|---|
| **UniTask** ([README](https://github.com/Cysharp/UniTask), [Cygames Blog JA](https://tech.cygames.co.jp/archives/3417/), [`neue.cc`](https://neue.cc/2021/02/26_599.html)) | Coroutines lack return values/`try-finally` and silently skip cleanup on `Destroy`; `Task` allocates 4 heap objects and hits `UnitySynchronizationContext`/ThreadPool (broken on WebGL). | Custom C# 7 `AsyncUniTaskMethodBuilder<T>` + pooled `IUniTaskSource` (`TaskPool`), `PlayerLoopHelper` (16 trimmable timings), `UniTaskVoid`, `SuppressCancellationThrow`, `TimeoutController`, `UniTaskTracker`. | Double-await by default (must opt in via `.Preserve()`); `SynchronizationContext` / `ExecutionContext` (`AsyncLocal`) capture; ThreadPool timers. |
| **R3** ([README](https://github.com/Cysharp/R3), [`neue.cc` JA](https://neue.cc/2024/02/27_R3.html), [Medium EN](https://neuecc.medium.com/r3-a-new-modern-reimplementation-of-reactive-extensions-for-c-cf29abcc5826)) | Rewrote UniRx from scratch for the `async/await` era ("LINQ to Events"): fixed Rx's "billion-dollar mistake" (`OnError` auto-unsubscribing live UI streams), broken/allocating `IScheduler`, and closure allocations. | Abstract `Observable<T>`/`Observer<T>` (non-virtual entry, Observer *is* `IDisposable`, central `ObservableTracker`), `OnErrorResume` vs `OnCompleted(R3.Result)`, `.NET 8 TimeProvider` + `FrameProvider`, `TState` overloads, `SelectAwait` (`6` `AwaitOperation` modes). | `IObservable<T>` core; `IScheduler` & synchronous schedulers (`ImmediateScheduler`); `OnError` auto-unsubscribe; `AsyncSubject` / single-value Rx; query syntax; **all operator aliases**; bundled `ReactiveCollection`/`MessageBroker`. |
| **MessagePipe** ([README](https://github.com/Cysharp/MessagePipe), [`MessagePipe.asmdef`](https://raw.githubusercontent.com/Cysharp/MessagePipe/master/src/MessagePipe.Unity/Assets/Plugins/MessagePipe/Runtime/MessagePipe.asmdef)) | Replaces leaky raw C# `event`s, slow `UnityEvent`, and 78×-slower `EventAggregator`/MediatR with zero-alloc DI-first pub/sub + middleware filters. | `IPublisher<T>`/`ISubscriber<T>`, `DisposableBag` (array-free for 1–7 items), `MessagePipe.Analyzer` compile error on ignored `IDisposable`, `noEngineReferences: true`, UniTask async, `MessagePipeDiagnosticsInfo`. | `OnCompleted` on brokers; weak-reference subscriptions ("anti-pattern"); conflating in-memory and networked/IPC interfaces (`IDistributedPublisher` is separate). |
| **VContainer** ([README](https://github.com/hadashiA/VContainer), [hadashiA JA](https://hadashia.hatenablog.com/entry/2020/07/02/185200), [perf JA](https://hadashia.hatenablog.com/entry/2020/08/17/024922)) | Replaces Zenject's scene reflection scan, runtime GC churn, and ~9× IL2CPP bloat with an immutable, 5–50× faster DI container. | Lock-free `FixedTypeKeyHashtable` (from neuecc's `MicroResolver`), "pay slowness upfront", Roslyn Source Generator (`[Preserve]`, migrated off `Mono.Cecil` IL weaving in v1.13), `LifetimeScope`, pure-C# `PlayerLoopSystem` (`IStartable`/`ITickable`), `VContainerDiagnosticsWindow`. | Scene-wide reflection scanning; `NonLazy`; `Signal`; `MemoryPool`; custom `SceneLoader`; mutable post-build container; deep opaque fluent chains. |
| **MemoryPack** ([README](https://github.com/Cysharp/MemoryPack), [`neue.cc` JA](https://neue.cc/2022/11/04_memorypack.html), [MsgPack v4](https://neue.cc/2026/10/23_csharpkaigi_msgpack_v4preview.html)) | Wire tags/VarInt cap MessagePack (`Vector3[10000]` = 30k tag writes) and older AOT needed external `mpc.exe`. | Zero-encoding C#-native bulk `memcpy` (50–200× faster on unmanaged arrays), Incremental Roslyn SG (35+ diagnostics), `ref struct` + `IBufferWriter<byte>` + C# 11 `static abstract`, in-place `ref` deserialization. | Self-describing wire tags; runtime `IL.Emit`; big-endian; **untrusted public inputs** (candid top-of-README advisory redirects untrusted traffic to MessagePack v4). |
| **ZLogger** ([README](https://github.com/Cysharp/ZLogger), [`neue.cc` v2 JA](https://neue.cc/2023/12/19_zlogger2.html)) | Eliminates `Debug.Log`/`ILogger` value-type boxing, UTF-16 temp strings, double-framework Serilog/NLog bridges, and disabled-log arg evaluation. | Direct `Microsoft.Extensions.Logging.ILoggerProvider`, C# 10 `[InterpolatedStringHandler]`, `MagicalBox` (zero-boxing unmanaged buffer), `[ZLoggerMessage]` SG, async `Channels` default, `AddZLoggerUnityDebug()`. | Inventing a proprietary `IZLogger` interface; slow synchronous flush-per-line defaults. |
| **ObservableCollections** ([README](https://github.com/Cysharp/ObservableCollections)) | BCL `ObservableCollection<T>` boxes value types, allocates `IList` per item, lacks batch/`Sort`/`Reverse`, and forces manual UI list index sync. | Generic `in NotifyCollectionChangedEventArgs<T>` (`readonly ref struct` + `ReadOnlySpan<T>`), `ISynchronizedView<T, TView>` (1× transform + dynamic filter/sort sync for Unity UI prefabs), `ObservableCollections.R3`. | Putting non-generic `INotifyCollectionChanged` on core collections (strictly opt-in via `.ToNotifyCollectionChanged()`); supporting `dotnet/reactive`. |
| **Utf8StringInterpolation** ([README](https://github.com/Cysharp/Utf8StringInterpolation), [`neue.cc` JA](https://neue.cc/2023/10/13_Utf8StringInterpolation.html), [ZString retro](https://neue.cc/2024/11/19_cysharp_oss.html)) | Eliminates UTF-16 `string` + `Encoding.UTF8.GetBytes` double allocations and `ZString`'s painful `StandardFormat` date limitations. | `[InterpolatedStringHandler]` writing directly into `IBufferWriter<byte>` via `ref struct Utf8StringWriter` + `.NET 8` `IUtf8SpanFormattable` (superseding ZString's buffer-owning builder). | Owning internal string buffers by default; duplicating UTF-16 interpolation already solved by C# 10 `DefaultInterpolatedStringHandler`. |

### B3.2 Recurring Cysharp Design Principles (Direct Playbook for NOPE 2.0)

1. **API Shape & Naming — Zero Aliases, BCL Vocabulary First, `TState` Overloads:**
   - Adopt standard `.NET` primitives (`CancellationToken`, `TimeProvider`, `ILogger`, `IBufferWriter<byte>`, `Enumerable` verb names) and invent a new type *only* when the BCL abstraction is structurally broken.
   - **Strict zero-alias policy:** In [`neue.cc/2024/02/27_R3.html`](https://neue.cc/2024/02/27_R3.html), neuecc writes bluntly: *"Aliases must be strictly avoided. Mapping `Select` to `Map` or `Where` to `Filter` is peak foolishness"* (`エイリアスは絶対にやめるべき。SelectをMap、WhereをFilterにマッピングするみたいなエイリアスは愚かの極みです`). Distinct semantics get distinct names (`OnErrorResume` vs `OnError`, `AttachExternalCancellation` vs `WithCancellation`, `IDistributedPublisher` vs `IAsyncPublisher`). Directly challenges NOPE 1.x's `Maybe.Tap`/`Execute` and `Map`/`Select` duplication!
   - **One flat namespace** (`using R3;`, `using MessagePipe;`, `using VContainer;`, `using MemoryPack;`, `using ZLogger;`) — directly validates NOPE #111 (`using NOPE;`).
   - **First-class closure-free `TState` overloads** (`Subscribe(state, static (x, s) => ...)` in R3; `string.Create(len, state, static ...)` in MemoryPack) — validates NOPE #81's state-first order.
2. **Unity Integration Without Core Pollution:**
   - Core assemblies stay engine-free (`"noEngineReferences": true` in `MessagePipe.asmdef`, or pure NuGet DLLs in R3/ZLogger/MemoryPack/ObservableCollections).
   - Unity glue lives in thin adapters: `PlayerLoop` runners, Inspector bridges (`SerializableReactiveProperty<T>`, `LifetimeScope`), defensive lifecycle (`AddTo(this)` handling never-activated GameObjects where `destroyCancellationToken` doesn't fire!), and **opt-in Editor Diagnostics/Tracker windows** (`UniTaskTracker`, `ObservableTracker`, `MessagePipe Diagnostics`, `VContainer Diagnostics`) — **always OFF by default** with explicit stack-trace overhead warnings.
   - Roslyn Analyzers + `BannedApiAnalyzers` recipes convert misuse into compile errors (`MessagePipe.Analyzer`, `MemoryPack` `MEMPACK001`–`043`, `ZLogger`/`UniTask` banned APIs).
3. **Performance Presentation — BenchmarkDotNet + Disasm + IL2CPP + Radical Honesty:**
   - Neuecc relies on BenchmarkDotNet + `[DisassemblyDiagnoser]` + branch-misprediction counters ([`neue.cc/2026/07/06_highperformancecode_with_ai.html`](https://neue.cc/2026/07/06_highperformancecode_with_ai.html); [`neue.cc/2024/05/01_R3_Presentation.html`](https://neue.cc/2024/05/01_R3_Presentation.html) benchmarking `TimeProvider` with BenchmarkDotNet), measures Unity libraries on **real IL2CPP players**, refuses benchmark hacks like single-type `lastEntry` caches ([`neue.cc/2026/10/23_csharpkaigi_msgpack_v4preview.html`](https://neue.cc/2026/10/23_csharpkaigi_msgpack_v4preview.html)), and prominently states losses/caveats (UniTask Debug-build state-machine classes, ZLogger admitting tuned NLog's speed, MemoryPack's untrusted-data security warning, UniTask recommending `Awaitable` for zero-dep library public APIs).
4. **Documentation Style — README-as-Complete-Manual + Bilingual Depth:**
   - Single-page self-contained READMEs (700–2,340 lines) with TOC, problem + benchmark visual + 1-line install + copy-paste quick start on Screen 1, exhaustive comparison/migration tables (R3's UniRx checklist, VContainer's Zenject side-by-side), explicit `Limitations / When NOT to use` sections, and paired Japanese/English architectural deep dives.
5. **Unity vs. `.NET` in One Codebase — Cysharp's 2023–2025 Packaging Pivot:**
   - **Era 1 (2014–2022, UniTask/MessagePipe):** `#if UNITY_*` source files in UPM + separate `.csproj` for NuGet → handcuffed core libraries to Unity's C# 9.0 lag and forced manual dependency/analyzer bundling.
   - **Era 2 (Dec 2023–2025, ZLogger v2 / R3 / MemoryPack / MessagePack v3 / ZLinq):** Neuecc completely reversed his stance ([`neue.cc/2023/12/19_zlogger2.html`](https://neue.cc/2023/12/19_zlogger2.html), [`neue.cc/2024/01/15_shareprojectinunity.html`](https://neue.cc/2024/01/15_shareprojectinunity.html)): ship a **modern-C# NuGet core DLL** (`netstandard2.0`/`2.1` + `net8.0+`, installed via `NuGetForUnity` which auto-labels `RoslynAnalyzer` DLLs!) plus a **thin UPM `*.Unity` adapter**. Dev monorepos use `<ArtifactsPath>$(MSBuildThisFileDirectory).artifacts</ArtifactsPath>` (Unity ignores `.`-prefixed directories) or a local `package.json` pointing into `bin/Debug/netstandard2.0`!
   - **Crucial nuance for NOPE 2.0:** `R3` hit a Unity 7 CoreCLR alpha snag ([`Cysharp/R3#404`](https://github.com/Cysharp/R3/issues/404)) *only* because `Microsoft.Bcl.TimeProvider` transitively pulled `Microsoft.Bcl.AsyncInterfaces`, and Unity devs still complain when `NuGetForUnity` is mandatory ([`Cysharp/R3#264`](https://github.com/Cysharp/R3/issues/264)). Because **NOPE 2.0's core has zero external NuGet dependencies**, it can ship cleanly on **both** OpenUPM/UPM (zero-NuGet friction for Unity teams!) *and* NuGet (`netstandard2.1` + `net8.0`/`net10.0`), with thin `NOPE.UniTask` / `NOPE.Awaitable` / `NOPE.Unity` adapters!

### B3.3 Concrete Examples of "Removes the Pain at the Source" (Before & After)

Full 8-library catalog in [`research-b/b3-notes.md`](research-b/b3-notes.md#part-4-8-concrete-removes-the-pain-at-the-source-examples-before--after); four representative examples illustrate the pattern NOPE 2.0 aims to match:

#### 1. UniTask — Coroutine Cleanup & Callback Plumbing → Zero-Alloc `async UniTask<T>`
```csharp
// BEFORE (Unity Coroutine): no return value, no try/finally around yield, OnDestroy silently skips Dispose()!
IEnumerator FetchProfile(string url, Action<string> onOk, Action<string> onErr) {
    var req = UnityWebRequest.Get(url);
    yield return req.SendWebRequest();
    if (req.result != UnityWebRequest.Result.Success) onErr(req.error);
    else onOk(req.downloadHandler.text);
    req.Dispose();
}

// AFTER (UniTask): pooled struct UniTask<T>, guaranteed `using`, PlayerLoop-native, zero-throw cancel
async UniTask<string> FetchProfileAsync(string url, CancellationToken ct) {
    using var req = UnityWebRequest.Get(url);
    var (isCanceled, op) = await req.SendWebRequest().WithCancellation(ct).SuppressCancellationThrow();
    return isCanceled ? string.Empty : op.downloadHandler.text;
}
```

#### 2. R3 — Dead Subscriptions on Error, Double-Click Races & Closures → `SelectAwait(Drop)` + `OnErrorResume` + `TState`
```csharp
// BEFORE (UniRx): any exception kills the button permanently; manual bool race guard; `this` closure alloc
bool isBusy = false;
submitBtn.OnClickAsObservable().Where(_ => !isBusy).Do(_ => isBusy = true)
    .SelectMany(_ => FetchAsync().ToObservable()
        .Catch<string, Exception>(ex => { Debug.LogException(ex); return Observable.Empty<string>(); })
        .Finally(() => isBusy = false))
    .Subscribe(text => label.text = text).AddTo(this);

// AFTER (R3): built-in Drop concurrency, OnErrorResume keeps stream alive, closure-free TState overload
submitBtn.OnClickAsObservable()
    .SelectAwait(async (_, ct) => await FetchAsync(ct), AwaitOperation.Drop)
    .Subscribe(this, static (text, self) => self.label.text = text)
    .RegisterTo(this.destroyCancellationToken);
```

#### 3. ZLogger v2 — `Debug.Log`/`ILogger` Boxing & Eager Arg Eval → `[InterpolatedStringHandler]` + `MagicalBox`
```csharp
// BEFORE: allocates UTF-16 string, boxes `hp`, evaluates GetExpensiveId() even when Debug logging is OFF!
Debug.Log($"Player {player.GetExpensiveId()} HP={hp}");
logger.LogDebug("Player {Id} HP={Hp}", player.GetExpensiveId(), hp);

// AFTER (ZLogger v2): compiler emits `if (logger.IsEnabled(Debug))` BEFORE evaluating args; zero boxing, direct UTF-8
logger.ZLogDebug($"Player {player.GetExpensiveId():@id} HP={hp}");
```

#### 4. MessagePipe — Leaky `-=` Events → DI Decoupling + Compile-Time Analyzer Enforcement
```csharp
// BEFORE (raw C# event): direct publisher coupling, cached lambda field, forgetting `-=` leaks silently
this.handler = e => { if (e.Amount > 0) Render(e); };
this.damageSystem.OnDamaged += handler; // no compiler warning if Dispose() forgets -=

// AFTER (MessagePipe): decoupled ISubscriber<T>, zero-alloc publish, MessagePipe.Analyzer errors if return ignored!
subscriber.Subscribe(e => Render(e), e => e.Amount > 0).AddTo(bag);
```

> **The Cysharp litmus test for NOPE 2.0 (hypothesis for Synthesis):** Does NOPE 2.0 have an unmistakable Before/After replacing *try/catch swallowing `OperationCanceledException` + `Maybe.From(destroyedGo)` `MissingReferenceException` + `Task` closure/state-machine allocations + ignored error returns* with cancellation-preserving `UniTask`/`Awaitable` + analyzer-enforced Unity code — **and** does it deliver advantages that a thin UPM layer over CFE cannot? Synthesis must answer that explicitly.

---

## B4. C# Language Toolbox for 2.0

All compiler probes, exact `CSxxxx` error diagnostics, Roslyn DLL inspections, and Unity 6/7 standalone player verifications live in [`experiments/csharp-toolbox/`](experiments/csharp-toolbox/) (`results/probes.txt`, `results/unity-*.tsv`) and [`research-b/b4-notes.md`](research-b/b4-notes.md).

### B4.1 Inspected Unity 6 & Unity 7 Toolchains

| Unity Editor | Shipped `csc.dll` (Roslyn) | `AssemblyVersion` | Default `-langversion` | Max `-langversion` | BCL / Runtime | Built-in `/features` in `ScriptCompilationBuildProgram.exe` |
|---|---|---|---|---|---|---|
| **`6000.0.85f2`** | `4.3.1-3.22526.13` (`41a5af9d`) | `4.3.0.0` | **`9.0`** | `10.0` (`preview` = C# 11 preview) | `netstandard2.1` (Mono / IL2CPP) | `/unsafe+ /deterministic /optimize+` |
| **`6000.3.30f1`** | `4.3.1-3.22526.13` (`41a5af9d`) | `4.3.0.0` | **`9.0`** | `10.0` (`preview` = C# 11 preview) | `netstandard2.1` (Mono / IL2CPP) | `/unsafe+ /deterministic /optimize+` |
| **`7000.0.0a23`** | `5.6.0-2.26377.103` (`e730f1db`) | `5.6.0.0` | **`14.0`** | `14.0` (`preview` = C# 15 preview) | CoreCLR **`.NET 10.0.10-dev`** / IL2CPP | `/unsafe+ /deterministic /optimize+` **`/features:InterceptorsNamespaces=Unity.Burst.Interceptors`** |

> **Critical version finding:** Even Unity `6000.3.30f1` ships the exact same Roslyn `4.3.1` as `6000.0.85f2`. Every Roslyn analyzer, `DiagnosticSuppressor`, or `IIncrementalGenerator` shipped in NOPE 2.0's UPM package **must** target `netstandard2.0` + `Microsoft.CodeAnalysis.CSharp 4.3.0` (which loads forward-compatibly in Unity 7's Roslyn `5.6.0`).

### B4.2 Feature-by-Feature Probe Matrix (Compiled & Verified on `.NET`, Unity 6 IL2CPP, and Unity 7 CoreCLR + IL2CPP)

| Language Feature | Unity 6 (`6000.0.85f2` C# 9, IL2CPP) | Unity 7 (`7000.0.0a23` C# 14, CoreCLR & IL2CPP) | Empirical Probe & Concrete NOPE 2.0 Verdict |
|---|---|---|---|
| **1. Implicit conversions `T` & `E` → `Result<T, E>`** | **PASS** (`a_implicit.cs`) | **PASS** (CoreCLR + IL2CPP) | Target-typed `?:`, `switch`, and `async` unwrapped returns work cleanly. **Verified traps:** `Result<int, int> = 5` → **`CS0457`**; interface-typed source `IShape s` → **`CS0029`** (cannot convert from interface, `CS0552`); `Task.FromResult(5)` → **`CS0029`** (needs type arg); `Result<object, string> = "hi"` → silently **`Fail("hi")`**, `Result<long, int> = 5` → silently **`Fail(5)`** (exact match on `E` beats widening to `T`!), `Result<int, string> = null!` → **`Fail(null)`**; `default` → `Failure(default)`. **Keep implicit conversions**, pair with a Roslyn analyzer warning on `Result<T, T>`, widening traps, and `default(Result)`. |
| **2. Deconstruction, property & list patterns, `switch` exhaustiveness** | **PASS** (`b_patterns_c9.cs`: `Deconstruct`, `{ IsSuccess: true, Value: >= 1 }`) | **PASS** (+ `b2_patterns_c14.cs`: extended property `{ Value.Level: >= 10 }` + C# 11 list patterns `[var first, .. var rest]` on error lists!) | Switching on `enum` without `_` emits **`CS8524`**; switching on closed classes emits **`CS8509`**. A UPM `DiagnosticSuppressor` (Dunet pattern, Roslyn `4.3.0+`) can silence `CS8509`/`CS8524` *only* when all generated union cases are covered, giving true compile-time exhaustiveness in Unity 6 & 7. |
| **3. `TryGetValue(out T, out E)` + `[MaybeNullWhen]`** | **PASS** (`c_trygetvalue.cs`; **`MaybeNullWhenAttribute` & `NotNullWhenAttribute` are already `public` in Unity 6 `netstandard.dll 2.1` & `mscorlib.dll`!**) | **PASS** (CoreCLR + IL2CPP) | **Zero polyfill needed in Unity 6 or 7!** Zero `CS8602` warnings in both branches under `#nullable enable`, **`0 B/op` on `.NET 10`** (`~9–21 ns` per 3-step chain including a delegate call; player allocation not measured where `allocB=-1`), works with any `Result<T, E>` arity, and executes every `using`/`finally`. **Baseline early-return idiom** (already shipped in CFE 3.7.0, so a requirement rather than a differentiator). |
| **4. `ref struct` / `scoped` / `allows ref struct`** | C# 9 `ref struct` **PASS** (`d_refstruct_c9.cs`, stack validation collector); generic arg fails **`CS0306`** (lacks `ByRefFields`/`ByRefLikeGenerics`) | **PASS** (`d2_refstruct_c14.cs`: `RefResult<ReadOnlySpan<char>, Code>` with `scoped` + `allows ref struct` → **`0 B` on CoreCLR; NOT measured on IL2CPP**, because `GC.GetAllocatedBytesForCurrentThread()` returns `0` there even for 64 KB of allocations) | Still forbidden across `await` (**`CS4007`**) and incompatible with `UniTask<T>`/`Awaitable<T>`. Use C# 9 `ref struct` for stack-only validation builders; gate `allows ref struct` sync APIs behind `#if NET9_0_OR_GREATER`. |
| **5. Static abstract interface members (C# 11)** | **BLOCKED** (**`CS8703`** + runtime-gated **`CS8919`**; `netstandard.dll 2.1` lacks `RuntimeFeature.VirtualStaticsInInterfaces` — even `csc.rsp -langversion:preview` cannot unlock it) | **PASS on BOTH CoreCLR AND IL2CPP** (`e_static_abstract.cs`: `IError<TSelf>.FromException(Exception)` passed in `unity-u7-coreclr-speed`, `unity-u7-il2cpp-speed`, `unity-u7-il2cpp-size`! Also confirmed by `LangExt5` HKT on U7 IL2CPP!) | Directly answers B4: **NO on Unity 6, YES on Unity 7 CoreCLR and IL2CPP.** Cannot be required by core `Result<T, E>` while Unity 6 is supported; usable only as `#if NET7_0_OR_GREATER` opt-in sugar (e.g., `Result.Try<T, E>()` without passing an error mapper delegate). |
| **6. Generic attributes (C# 11)** | **BLOCKED** (`CS8652` in C# 9) | **PASS on CoreCLR & IL2CPP** (`f_generic_attributes.cs`: `[ErrorUnion<NetErr, ParseErr>]` reflection verified) | Ship `typeof(...)` constructors as universal C# 9 baseline; optionally add `#if NET7_0_OR_GREATER` generic attribute sugar. |
| **7. Extension members (C# 14)** | **BLOCKED** (`CS1519` parse error in Roslyn `4.3.1`) | **PASS across two separate Unity `.asmdef` assemblies (`ExtCore` + `ExtAwaitable`) on CoreCLR & IL2CPP!** (`g_extension_members.cs` passed on `u7-coreclr`, `u7-il2cpp-speed`, `u7-il2cpp-size`; tested with fake task-like types `FakeUniTask`/`FakeAwaitable`) | **Solves #112 (`AwaitableResult`) in Unity 7** — `extension(Result)` adds `Result.Of(Func<Awaitable<T>>)` directly onto `NOPE.Result` (even if `Result` is a `static class`!). **Shadowing trap (`g_dual_backend_lambda_c14.cs` vs `g_dual_ext_symmetric_c14.cs`):** by standard C# member-lookup rules (type members beat extensions), if `UniTask` `Of` is declared directly on `Result` and `Awaitable` `Of` lives in `extension(Result)`, untyped `async () => ...` **silently picks UniTask** (failing later with `CS0029`) instead of emitting `CS0121`. Putting **both** `NOPE.UniTask` and `NOPE.Awaitables` in symmetric `extension(Result)` assemblies preserves honest **`CS0121`**. |
| **8. Discriminated unions & closed hierarchies (C# 15 / .NET 11)** | Not available | **NOT in Unity 7.0** (ships `.NET 10.0.11`, lacks `IUnion`/`UnionAttribute` → **`CS0518`/`CS0656`**). However, Unity 7's Roslyn `5.6.0 -langversion:preview` **already parses `public union` and custom non-boxing `[Union]`** (`HasValue` + `TryGetValue`) when polyfilled! | C# 15 shipped with `.NET 11` (Nov 2026, [`csharp-15.0/unions.md`](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-15.0/unions.md)) and also adds **closed hierarchies** alongside unions; Unity support awaits a `.NET 11` runtime (no announced date). Critically, C# 15 unions are **type unions, not tagged unions**: `public union Same(int, int)` fails **`CS0111`**, and `MyResult<int, int>` loses exhaustiveness (**`CS8509`**). Thus C# 15 unions and closed hierarchies will complement `Result<T, E>` as the error type `E`, *not* replace tagged `Result<T, E>`. |
| **9. Source generators, interceptors, analyzers & code fixes in UPM** | **Analyzers / Suppressors / `IIncrementalGenerator`:** Supported via `RoslynAnalyzer` asset label (all platforms unchecked, `netstandard2.0`, Roslyn `4.3.0`). **Interceptors:** Absent in Roslyn `4.3.1`. | **Analyzers/Generators:** Forward-compatible. **Interceptors (`[InterceptsLocation]`):** Possible with consumer `Assets/csc.rsp` setup (poor default mechanism). | Unity 7 passes `/features:InterceptorsNamespaces=Unity.Burst.Interceptors` (used by Burst's `DirectCallInterceptorGenerator` in `Unity.Analyzers.Common.dll`) and applies `Assets/csc.rsp` after it, and Roslyn `5.6.0` keeps the last value. A `csc.rsp` line listing **both** namespaces (`Unity.Burst.Interceptors;Nope.Interceptors`) compiles and runs an interceptor in Unity 7 (verified). Interceptors are therefore possible, but each consumer project must add a `csc.rsp` line that a package cannot add for it, and that line must track Unity's own list (which may change as Unity uses interceptors itself). Unity 6 has no interceptors. That makes interceptors a poor default mechanism rather than an impossible one. Also note: `CodeFixProvider` runs in Rider/VS/VS Code only (ignored by Unity `csc.dll`), so ship code fixes cleanly without breaking `csc`. Use author-time generation (checked-in `.g.cs`) for async overload matrices (0 ms user compile cost), and user-time `IIncrementalGenerator` only for opt-in `[ErrorUnion]` structs. |
| **10. Caller info attributes & `[CallerArgumentExpression]`** | **SURPRISE WIN — PASS in Unity `6000.0.85f2` IL2CPP!** (`h_callerinfo_c9.cs`: `expr="hp > 0"(populated=True)`!) | **PASS** (native in `.NET 10`, `0 B/op` on `.NET 10`) | Unity 6's `netstandard.dll 2.1` omits `CallerArgumentExpressionAttribute`, **but Roslyn `4.3.1` does NOT gate it behind `-langversion:10.0`!** Populated across **two separate assemblies** (`Lib.dll` with `internal sealed class CallerArgumentExpressionAttribute` → `App.dll`) and **inside a Unity `6000.0.85f2` IL2CPP player; `0 B/op` measured on `.NET 10` only** (player runs print `allocB=-1`). **Privacy caveat:** `/deterministic` alone still leaks full local paths in `[CallerFilePath]`; `-pathmap:<Root>=/_/` strips them cleanly. |

### B4.3 IL2CPP Generic Sharing & Full Generic Sharing (FGS) Measurements

To quantify how `Il2CppCodeGeneration.OptimizeSpeed` (specialized value-type generics) vs `Il2CppCodeGeneration.OptimizeSize` ("Faster (smaller) builds" / aggressive Full Generic Sharing) affects a NOPE 2.0-style value-type `Result<T, E>`, we compiled and executed [`experiments/csharp-toolbox/probes/positive/i_il2cpp_generics.cs`](experiments/csharp-toolbox/probes/positive/i_il2cpp_generics.cs) + a 500,000-iteration two-step `Result<int, SmallErr>` `TryGetValue` loop across 5 standalone players (`experiments/csharp-toolbox/unity-verify/run-unity.sh`, Release, Minimal stripping, Apple M4 Max arm64):

| Unity Version & Backend | `Il2CppCodeGeneration` | All Probes Passed? | `tryget_vv_500k` Min Latency | `GetTotalMemory` Delta† | `GameAssembly.dylib` Total | `Section il2cpp` (`size -m`)‡ | Host `uptime` Load (1m / 5m / 15m) |
|---|---|---|---:|---:|---:|---:|---|
| **`6000.0.85f2` IL2CPP** | `OptimizeSpeed` (specialized) | 6/6 C# 9 OK (incl. `[CallerArgumentExpression]`) | **`4.12 ns/op`** | `0 B` | `24.42 MB` (`24,422,950 B`) | `17.41 MB` (`17,407,332 B`) | `16.34 / 16.55 / 57.45` |
| **`6000.0.85f2` IL2CPP** | `OptimizeSize` (FGS) | 6/6 C# 9 OK | **`106.75 ns/op`** (**25.9× slower**) | `0 B` | `6.83 MB` (`6,828,518 B`) | `4.02 MB` (`4,021,676 B`) | `15.61 / 16.38 / 56.67` |
| **`7000.0.0a23` CoreCLR** | N/A (RyuJIT `.NET 10`) | 11/11 (C# 9 + all 5 C# 14) OK | **`0.43 ns/op`** | `0 B` | N/A | N/A | `11.24 / 15.17 / 54.16` |
| **`7000.0.0a23` IL2CPP** | `OptimizeSpeed` (specialized) | 11/11 (C# 9 + all 5 C# 14) OK | **`2.53 ns/op`** *(verifier min: `2.22 ns`)* | `0 B` | `12.15 MB` *(incremental)* / **`54.35 MB`** *(clean)* | `8.40 MB` *(incremental)* / **`42.57 MB`** *(clean)* | `14.55 / 15.34 / 52.41` |
| **`7000.0.0a23` IL2CPP** | `OptimizeSize` (FGS) | 11/11 (C# 9 + all 5 C# 14) OK | **`86.54 ns/op`** *(verifier min: `86.91 ns`; **34–39× slower**)* | `0 B` | `8.41 MB` (`8,409,814 B`) | `5.50 MB` (`5,496,648 B`) | `13.69 / 15.01 / 50.80` |

*All 5 runs verified identical checksum `1426313611380` (source: `experiments/csharp-toolbox/results/unity-*.tsv`).*
*†Allocation-counter caveat: `tryget_vv_500k` reports `GC.GetTotalMemory(false)` delta (`0 B` across 500k iterations), while per-probe `GC.GetAllocatedBytesForCurrentThread()` is compiled out (`allocB=-1`) in Unity 6 probes and **returns `0` on Unity 7 IL2CPP even for `1,000 × new byte[64]` (`64 KB`)**. Synthesis must therefore use a working IL2CPP counter (Unity Profiler `GC.Alloc` recorder or multi-MB `GC.GetTotalMemory` deltas) for any player allocation claim.*
*‡Code-size build-history caveat: On Unity 7, a **clean** `OptimizeSpeed` build had a **`42.57 MB`** `il2cpp` section (`GameAssembly.dylib` `54.35 MB`), whereas rebuilding `OptimizeSpeed` immediately after an `OptimizeSize` build in the same project gave `8.40 MB` (`GameAssembly.dylib` `12.15 MB`) — a `-35%` incremental delta vs `-87%` clean (both Speed binaries timed identically at `2.25–2.51 ns`). Code-size deltas must be measured from a **clean `Library` per configuration**.*

**Design implications for IL2CPP bloat & FGS:**
1. **FGS's `26–39×` value-type timing penalty persists into Unity 7 IL2CPP:** Every extra generic combinator call in a `Result<T, E>` chain amplifies FGS's runtime `memcpy` + RGCTX lookup penalty (consistent with PR #114 P-9's 4–22× measurement on Unity 6). Keeping combinators shallow, favoring `TryGetValue` in hot paths, and accessing internal fields directly (PR #114 P-1) pays off even more under FGS.
2. **Avoid generic explosion on value types:** Under `OptimizeSpeed`, every unique value-type `(T, E)` × called combinator generates specialized C++ code (`Result<int, Code>`, `Result<float, SmallErr>`), and every `async` combinator or custom `[AsyncMethodBuilder]` multiplies C++ codegen by `(TStateMachine, TAwaiter)` pairs (PR #114 A-10 measured 4.7 KB per unused UniTask overload at Minimal stripping). Keep the async surface lean and generated at author time.
3. **Avoid boxing in generic helpers:** Always use `EqualityComparer<T>.Default` (intrinsified by IL2CPP for primitives and `IEquatable<T>` structs) or `where E : struct, IErr` constraints; never call unconstrained `object.Equals`/`ToString` on `T` or `E` on hot paths.
4. **Stay flat against IL2CPP's recursive generic depth limit (`--maximum-recursive-generic-depth=7`):** Never design APIs that nest `Result<Result<...>>` or deeply recursive HKT wrappers.

---

## B5. Design-Space Map

The table below maps the seven architectural axes of NOPE 2.0, grounding every option in concrete B1–B4 evidence and Unity-game trade-offs (Unity 6 C# 9 + Unity 7 CoreCLR/IL2CPP, Boehm GC, IL2CPP code size, stripping, and team ergonomics).

| Design Axis | Options | Concrete Examples (B1–B4) | Unity-Game Trade-Offs (IL2CPP, Boehm GC, Ergonomics, U6 vs U7) |
|---|---|---|---|
| **1. Error representation** | **A. Generic `Result<T, E>` only** | NOPE 1.x, Rust `Result<T, E>`, `Optional<T, E>` | **Pros:** Zero-alloc enum/struct `E`; full domain exhaustiveness; no forced schema. **Cons:** App code gets tired of inventing micro-error types for every helper; `Result<T, T>` breaks implicit conversions (`CS0457`); each distinct struct `E` multiplies IL2CPP `OptimizeSpeed` specializations. |
| | **B. Fixed built-in `Error` struct (`Result<T>`)** | `ErrorOr<T>`, `LanguageExt` `Fin<A>`, `anyhow::Error` | **Pros:** Single type parameter (`Result<T>`) should reduce API and IL2CPP code size (not measured here); effortless propagation across layers without `.MapError`; matches #121's ready-made lightweight `Error`. **Cons:** Non-exhaustive matching on string/int codes (unless wrapped); `ErrorOr`'s `List<Error>` costs `88 B` even on single error; loses strict type-level separation of domain error cases. |
| | **C. Hybrid: `Result<T, E>` + built-in lightweight `Error` struct** *(optionally paired with `[ErrorUnion]` SG for typed `E`)* | Rust (`thiserror` + `anyhow`), `CFE` (`Result<T, E>` + `Result<T>`), #121 baseline | **Pros:** Domain/library code uses closed enum/struct `E` (zero alloc, exhaustive); game-app code uses `Result<T, Error>` (or `Error` carrying `(Code, Message)` + failure-only `.WithContext()` breadcrumbs & zero-cost `[CallerLineNumber]`). **Cons:** Must avoid CFE's 4-result-type combinator explosion (`Result`, `Result<T>`, `Result<T, E>`, `UnitResult<E>` × 7 async shapes = 1,779 methods!). Keeping **one** generic `Result<T, E>` (with `Unit` for void and a ready-made `Error` struct — or a tiny non-duplicating `Error` default) avoids multiplying IL2CPP surface. |
| | **D. Multi-error / Error trees by default** | `FluentResults` (`List<IReason>` + `CausedBy`), `ErrorOr` (`List<Error>`), Effect `Cause<E>` | **Pros:** Built-in validation accumulation and causal trees. **Cons:** High GC tax on allocation-sensitive Unity hot paths if baked into every `Result` (`FluentResults`: `208 B` on Task (c); `ErrorOr`: `88 B` on single error). **Alternative to evaluate:** single error on `Result<T, E>`, plus an explicit `readonly struct ErrorList<E>` (inline `_first` + overflow array only at ≥2 errors) for `Result.Validate(...)`. |
| | **E. Arbitrary N-case union (`OneOf` / `Dunet` / C# 15 `union`)** | `OneOf<T0..T8>`, `Dunet`, `RhoMicro.Janus`, C# 15 `public union` | **Pros:** Exhaustive per-method return cases. **Cons:** `OneOfBase`/`Dunet` allocate heap classes; no implicit widening across layers; C# 15 unions aren't in Unity 6 or Unity 7.0 (`.NET 10`) and cannot represent tagged `Result<T, T>`. Best used *as the `E` type* inside `Result<T, E>`, not as a replacement for `Result<T, E>`. |
| **2. Cancellation** | **A. Orthogonal channel (`OperationCanceledException` propagates; never a `Result` failure)** | Effect-TS (`Cause.Interrupt`), Arrow `nonFatalOrThrow()`, `OneOf`, `ErrorOr`, `Ardalis`, #121 baseline | **Pros:** Avoids Swift 6's `CancellationError` clash with typed errors AND fixes Kotlin `runCatching` / CFE `Result.Try` / NOPE #59's silent cancellation swallowing! Works natively with `destroyCancellationToken` and `UniTask` / `Awaitable`. **Cons:** Throwing `OCE` has measurable cost on hot cancel paths (if canceling every frame, pair with UniTask's `SuppressCancellationThrow()`). |
| | **B. Cancellation as a failure value (`Error` / `Exceptional`)** | NOPE 1.4.1 `Of`/`*Safe`, CFE `Result.Try`, `FluentResults.Try`, `LanguageExt` v4/v5 (`Errors.Cancelled`) | **Pros:** Uniform `try { ... } catch (Exception)` implementation. **Cons:** **Proven bug factory across Kotlin, CFE, and NOPE #59** — turns scene unload / `destroyCancellationToken` into "Operation failed!" UI toasts, retries, and error logs. |
| | **C. Third state on `Result` (`Ok \| Err \| Canceled`) or separate `CancellableResult`** | Custom 3-state enum; UniTask `(bool IsCanceled, T)` | **Pros:** Zero-throw cancellation handling. **Cons:** Forces *every* synchronous `Result` consumer to handle a `Canceled` branch that can never occur in sync code, breaking `Match(onOk, onErr)` ergonomics everywhere. Keep cancellation on the async task layer (with an explicit opt-in `.SuppressCancellationTo(canceledError)` helper for callers who want zero-throw cancel at an async boundary). |
| **3. Early return** | **A. Explicit dual-out guard: `if (!r.TryGetValue(out var v, out var e)) return e;`** (+ implicit `E → Result<T, E>`) | `CFE 3.7.0` (`Result<T, E>.TryGetValue` + implicit `E`), `OneOf.TryPickT0`, Swift `guard let`, Go `if err != nil`, B4 `c_trygetvalue.cs` | **Pros:** **Works in Unity 6 C# 9 & Unity 7 C# 14**, `0 B/op` on `.NET 10` (`~9–21 ns` per 3-step chain; player allocation unmeasured), supports any `Result<T, E>` arity, compiles and runs `finally` inside `async UniTask` on `.NET 10` (verifier probe; untested with `Awaitable` and on players), zero IL2CPP state-machine bloat, crystal-clear debugging. **Cons:** Already shipped in CFE 3.7.0 (so a requirement, not a differentiator); 1 explicit line per step instead of a 1-char `?` postfix; implicit `E` conversion fails when `T == E` (use `Result.Fail(e)`). |
| | **B. Fluent combinator chains (`Map` / `Bind` / `Ensure` / `Match` + `TState`)** | CFE, NOPE 1.x, Rust combinators | **Pros:** Great for short linear transforms without intermediate locals; `0 B` on `.NET 10` when using `static` lambdas + `TState` (R3 pattern). **Cons:** Capturing locals allocates closures (`160–486 B`); threading multi-step variables forces ugly tuples (`CFE/Tasks.cs:71`); chained `Task` extensions add ~`680 B` over imperative code on Task (a) and multiply overload counts / IL2CPP code size. Best as a **slim companion** to `TryGetValue`, not the only way to compose. |
| | **C. Custom `[AsyncMethodBuilder]` (`await`-as-`?`)** | B4 `TryAwait` (`async Result<T>` / `async ResultTask<T>`) | **Pros:** Looks visually closest to Rust `?`. **Cons:** **Blocked for general use by two inherent issues:** C# hard arity-1 cap (`CS1983`/`CS8940` even in C# 14) and silently skipping `using`/`finally` on failure (leaking `NativeArray`/`UnityWebRequest`), plus IL2CPP `(TStateMachine, TAwaiter)` codegen growth. Sentinel-exception unwinding runs `finally` but breaks `catch (Exception)` and costs **`~1.7–1.9 µs` + `72–176 B` per failure (`87–194×` `TryGetValue` depending on JIT tiering)**. (In this prototype, awaiting failed `Result` in `async Task` also aborts with `exit 134` due to throwing in `UnsafeOnCompleted`, though resuming foreign builders and throwing in `GetResult()` converts that misuse into a catchable `InvalidOperationException`.) |
| | **D. LINQ query syntax (`from a in ... select ...`)** | `LanguageExt` v4/v5 | **Pros:** Native C# syntax for monad chaining. **Cons:** Allocates closure display classes on every multi-`from` step, doesn't mix cleanly with `await`, rejected by PR #114 F-16 and Cysharp R3. |
| | **E. Source-generator / Interceptor body rewriting** | Experimental C# `Try`-block rewriters | **Pros:** Could hypothetically rewrite syntax. **Cons:** C# SGs are additive-only (awkward `partial` stubs, broken debugger stepping); interceptors cannot inject caller `return`, are absent in Unity 6, and in Unity 7 require each consumer project to maintain an `Assets/csc.rsp` listing both `Unity.Burst.Interceptors` and NOPE's namespace (a poor default mechanism). |
| **4. Async integration** | **A. Separate per-backend assemblies & namespaces (`NOPE.UniTask`, `NOPE.Awaitable`, optional `NOPE.Tasks`)** | CFE (`CSharpFunctionalExtensions.ValueTasks`), NOPE #112, B4 symmetric `extension(Result)` probe | **Pros:** Eliminates `CS0121` async-lambda collisions between `UniTask` / `Awaitable` / `ValueTask` / `Task`; lets `NOPE` core set `noEngineReferences: true` and ship to NuGet with zero dependencies; prevents paying 575 KB IL2CPP Minimal-stripping tax for an unused async backend (PR #114 A-10). In Unity 7 (C# 14), **symmetric `extension(Result)` blocks** let both `NOPE.UniTask` and `NOPE.Awaitables` attach `Result.Of(...)` cleanly to `NOPE.Result`! **Cons:** In Unity 6 (C# 9), static `Result.Of` cannot be extended across assemblies (`AwaitableResult.Of` or conditional compilation needed). |
| | **B. One async backend baked into core (UniTask-only or `ValueTask`-only)** | NOPE 1.x `#if NOPE_UNITASK`, `CFE` (`Task`/`ValueTask`) | **Pros:** Single `using NOPE;` for UniTask users in Unity 6 (`Result.Of(async () => ...)`). **Cons:** Leaves Unity 6/7 `Awaitable` users out (or forces manual defines that collide on `CS0121`, as in `FluentResults 4.0.0` and NOPE #46); couples core NuGet package to UniTask if not `#if`-gated. |
| | **C. Lean async surface (favor `async UniTask<Result<T, E>>` + `TryGetValue`, keep only essential async combinators)** | `UniTask` + `TryGetValue`, `OneOf`, `Dunet` | **Pros:** Should substantially reduce IL2CPP code size and maintenance (exact savings vs 1.x to be measured in Synthesis): instead of 242+ hand-copied sync×async overloads (PR #114 A-9/A-10 measured 575 KB unused native code at Minimal stripping), users write standard `async UniTask<Result<T, E>>` / `async Awaitable<Result<T, E>>` with `if (!(await Step()).TryGetValue(out var v, out var e)) return e;`, reserving generated async helpers for the highest-value boundaries (`TryAsync`, `Map`, `Bind`, `Match`, `WhenAll`/`Combine`) generated at author build time. **Cons:** Users who strictly prefer long fluent `.Bind().Map().Tap()` async chains get a smaller fluent surface unless they opt into the async extension assembly. |
| **5. Optional (`Maybe<T>`)** | **A. Keep `Maybe<T>` `readonly struct` with Unity-aware `UnityEngine.Object` semantics** | NOPE #110 (`MaybeTraits<T>`), #85 (`NOPE.Unity` + Inspector `SerializableMaybe<T>`) | **Pros:** Addresses a genuine Unity-only bug class where destroyed `GameObject`/`MonoBehaviour` and Editor placeholder missing components pass `value != null` (`MissingReferenceException`); `MaybeTraits<T>` costs 1 static bool read for non-Unity types without referencing `UnityEngine` (PR #114 U-1); `SerializableMaybe<T>` + PropertyDrawer brings Unity Inspector integration that plain NuGet libraries do not ship out of the box (though Synthesis should test whether a thin UPM wrapper over CFE can offer an equivalent). **Cons:** Construction-time snapshot only (a `Maybe<Enemy>` created *before* `Destroy(enemy)` still holds a dead ref later — document honestly, and measure `Maybe<int>` IL2CPP static-init cost). |
| | **B. Drop `Maybe<T>` and rely on C# nullable `T?`** | `ErrorOr`, `FluentResults`, `Ardalis.Result` | **Pros:** Smaller API surface; aligns with C# NRTs. **Cons:** Rejected by #121 ("The name `Maybe` stays"); C# `T?` splits `Nullable<T>` (value types) from NRT annotations (reference types, erased at runtime!), still fails on destroyed `UnityEngine.Object`, and cannot be serialized cleanly in Unity's Inspector (`[SerializeField] int?` is not serialized by Unity!). |
| | **C. 3-state `Optional<T>` (Present / Null / Undefined)** | `DotNext.Optional<T>` | **Pros:** Distinguishes JSON omitted vs explicit `null`. **Cons:** Over-engineered for 99% of game code and clashes with Unity developers' mental model of `Maybe<T>`. |
| **6. Unity coupling (core vs. adapters)** | **A. Engine-free zero-dep core (`NOPE`) + thin Unity adapters (`NOPE.Unity`, `NOPE.UniTask`, `NOPE.Awaitable`, `NOPE.R3`)** | Cysharp Era 2 (`R3` + `R3.Unity`, `ZLogger` + `ZLogger.Unity`, `MessagePipe` `noEngineReferences: true`), #121 baseline | **Pros:** Core ships cleanly to **both** OpenUPM/UPM (zero `NuGetForUnity` friction!) and NuGet (`netstandard2.1` + `net8.0`/`net10.0`) with **zero transitive dependencies** (immune to `Cysharp/R3#404`'s Unity 7 BCL drift and `LanguageExt`'s `CS1703` collisions!). `NOPE.Unity` carries `SerializableMaybe<T>`, `UnityEngine.Object` helpers (`ToMaybe()`), `UnityWebRequest`/async adapters, and Editor windows cleanly behind `UnityEngine` references. **Cons:** Requires disciplined asmdef/package boundaries so users don't fight multiple `using`s (keep core + adapters cohesive under `NOPE` / `NOPE.Unity` / `NOPE.UniTask` / `NOPE.Awaitables`). |
| | **B. Monolithic Unity-coupled UPM package** | NOPE 1.x (`noEngineReferences: false`, `#if` defines) | **Pros:** One install, one assembly. **Cons:** Blocks pure-.NET shared server/client codebases (MagicOnion / shared simulation), forces `#if` define collisions (#46), and drags unused `Awaitable`/`UniTask` IL2CPP code into every build. |
| **7. Tooling (analyzers, generators, editor tracker)** | **A. UPM-bundled Roslyn Analyzers + CodeFixes (`NOPE.Analyzers.dll`, Roslyn `4.3.0`, `RoslynAnalyzer` label)** | Rust `#[must_use]`, `MessagePipe.Analyzer`, `Vogen` (`default(T)` ban), Elm diagnostics | **Pros:** Analyzers have no runtime cost and work on Unity 6 and Unity 7, targeting the top result-pattern pitfalls (`NOPE001` ignored `Result`/`UniTask<Result>`/`Awaitable<Result>`, `NOPE002` `default(Result<T, E>)` / unchecked `.Value`, `NOPE003` swallowing `OperationCanceledException` in `catch (Exception)`, `NOPE004` destroyed `UnityEngine.Object` to raw `Maybe`, `NOPE005` implicit conversion footguns like `Result<T, T>` / `Result<object, string>` / `Result<long, int>`). **Cons / open check:** No analyzer was built or measured here, and an external CFE analyzer already exists (PR #94 re-review); whether analyzers differentiate NOPE depends on rules that cannot be written for CFE types, which this report does not show. |
| | **B. Opt-in `IIncrementalGenerator` + `DiagnosticSuppressor` for `[ErrorUnion]` value-type error enums (`thiserror` + `Dunet` struct union)** | `Dunet` (`CS8509` suppressor), `RhoMicro.Janus` (struct union), Rust `thiserror` | **Pros:** Could give Unity 6 & Unity 7 developers **zero-allocation tagged `readonly struct` error unions with exhaustive native C# `switch` (no `_ =>` wildcard)** until Unity ships a `.NET 11` runtime (no announced date; C# 15 also adds closed hierarchies alongside unions). Works with Roslyn `4.3.0` (`ForAttributeWithMetadataName`). **Cons:** Moderate maintenance & Roslyn-testing burden; keep opt-in so core NOPE stays light. |
| | **C. Opt-in Unity Editor Failure / Error Tracker Window (`Window -> NOPE -> Error Tracker`)** | `UniTaskTracker`, R3 `ObservableTracker`, `MessagePipeDiagnosticsInfo`, `VContainerDiagnosticsWindow` | **Pros:** Signature Cysharp DX: in Play Mode, shows recent/hot `Result` failures with clickable `[CallerFilePath]`/`[CallerLineNumber]` links, failure counts, and `.WithContext()` breadcrumbs — **strictly OFF by default and compiled out of release builds (`#if UNITY_EDITOR || NOPE_DIAGNOSTICS`)** so release players include no tracking code path. **Cons:** Unlike active tasks/subscriptions (which have live lifetimes to track for leaks), `Result` is an ephemeral value, so a tracker must be a bounded ring buffer of recent failures (opt-in hook inside `Error` creation / `Result.Failure` in Editor), not a leak tracker — avoid adding any branch to release builds. |

---

## Summary of Open Inputs & Gaps for Synthesis (Next Phase of #121)

Research B maps the design space without locking the final product direction (that belongs to the Synthesis step of #121). Eight strategic tensions and empirical gaps ready for Synthesis to resolve alongside Research A's community pain-point findings:

1. **The CFE-layer test (required by #121):** Dual-out `Result<T, E>.TryGetValue(out T, out E)` and `implicit operator Result<T, E>(E)` already exist in `CFE 3.7.0`; OCE handling (`Result.Configuration.DefaultTryErrorHandler` / explicit handler) and `DefaultConfigureAwait` are one setting each; `Maybe.From` fake-null can be wrapped externally; an external CFE analyzer exists; and CFE's `Result<T, E>` compiles and runs inside `async UniTask`. Synthesis must test capability by capability whether a standalone NOPE 2.0 justifies itself over a thin UPM layer + analyzers on top of CFE.
2. **Identity hypothesis — "Minimalist Guard + Analyzer Kit" vs. "Full Fluent Railway + Unity Toolkit":** Hypothesis for Synthesis to measure: centering NOPE 2.0 on `TryGetValue(out v, out e)` + Roslyn analyzers + lightweight `Error` + slim `UniTask`/`Awaitable` boundaries may address most practical Unity pain with a smaller IL2CPP footprint than 1.x, whereas keeping full fluent async combinators targets CFE/ROP migrants. Neither the pain coverage nor the IL2CPP footprint reduction vs 1.x was measured here.
3. **One `Result<T, E>` (with ready-made `Error`) vs. adding `Result<T>`:** Since B4 showed `await`-as-`?` (`AsyncMethodBuilder`) skips `using`/`finally` even for 1-arity `Result<T>`, the main technical pressure to split `Result<T>` disappears — keeping **one** `Result<T, E>` (with `Unit` + ready-made `Error`, or thin factory aliases) should reduce API and IL2CPP code size (not measured here).
4. **The `R3.Result` (`CS0104`) coexistence question:** `R3` is already widely adopted in Unity (4,059 stars) and claims `R3.Result` and `R3.Unit`. Synthesis should weigh keeping `NOPE.Result` (familiar, requires `using Result = NOPE.Result;` alongside R3) against any alternative naming.
5. **Opt-in `[ErrorUnion]` struct generator + `CS8509` suppressor:** Worth shipping in 2.0 (giving Unity 6/7 devs zero-alloc exhaustive `thiserror`-style error unions until Unity ships a `.NET 11` runtime — no announced date; note C# 15 also adds closed hierarchies alongside unions), or deferring to 2.1 while focusing 2.0 on core types and `NOPE.Analyzers`?
6. **Unity 6 (C# 9) vs. Unity 7 (C# 14) dual-backend packaging:** In Unity 7, symmetric C# 14 `extension(Result)` assemblies (`NOPE.UniTask` + `NOPE.Awaitables`) resolve #112 without `AwaitableResult` (verified with fake task-like types); in Unity 6 C# 9, static extension members do not exist. Synthesis should decide how to bridge Unity 6 and Unity 7 without splitting documentation in two, and test real `Awaitable<Result<T, E>>` on players (untested here).
7. **Missing `NOPE 1.4.1` baseline in `prior-art-tasks/`:** `NOPE 1.4.1` was not added as a row in `experiments/prior-art-tasks/`. Synthesis needs that row on the same three tasks to quantify what NOPE 2.0 actually improves over 1.x.
8. **IL2CPP measurement gaps to close in Synthesis:**
   - **CFE's `ResultTE.cs:49` boxing & fluent overhead on IL2CPP:** CFE's `implicit operator Result<T, E>(T)` checks `value is IResult<T, E>`, boxing value-type `T` on `.NET 10` when `E` is a reference type (`24 B` for `Result<int, string>`, `0 B` for `Result<int>` / `Result<int, enum>`), and its fluent `Task` chain adds `~680 B` over imperative code on Task (a). Both need IL2CPP measurements before being used as arguments.
   - **Working IL2CPP player allocation counter:** `GC.GetAllocatedBytesForCurrentThread()` is compiled out (`allocB=-1`) in our Unity 6 probes and returns `0` on Unity 7 IL2CPP even for `64 KB` of allocations. Every player "0 B" claim in Synthesis needs a counter that works on IL2CPP (e.g., Unity Profiler `GC.Alloc` recorder or multi-MB `GC.GetTotalMemory` deltas).
   - **Clean-`Library` IL2CPP code-size comparisons:** On Unity 7, incremental `OptimizeSpeed` after `OptimizeSize` gave `8.40 MB` `Section il2cpp` vs `42.57 MB` from a clean `Library` (`-35%` vs `-87%`). Always measure IL2CPP code-size deltas from a clean `Library` per configuration.
