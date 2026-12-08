# NOPE 2.0 Research B — Workstream B1: .NET / C# / Unity Prior-Art Survey & Empirical Benchmark

> **Access date for all external URLs, GitHub API queries, and NuGet API queries:** `2026-12-08`  
> **Empirical harness:** `docs/design/2.0/experiments/prior-art-tasks/` (all 14 projects compiled in `Release` on `.NET 10.0.11 Arm64`, `TieredPGO=false`, `InvariantGlobalization=true`; raw outputs in `results/*.txt`).

---

## 1. Executive Summary & Empirical Benchmark Results

Every library in this survey was evaluated along five axes: **adoption signals**, **type & error model**, **ergonomics on three concrete tasks**, **allocation & AOT/Unity characteristics**, and **documented community praise and complaints**.

The three prior-art tasks (`Common/Fakes.cs`, `Common/Runner.cs`) are:
- **Task (a) — Load, parse, validate, map to UI**: Fetch JSON (`HttpRequestException` with `StatusCode` vs transport offline), deserialize `ProfileDto` (`JsonException` / null -> corrupted), validate two independent rules (`Name` non-empty and `Level` in `1..100`, checking whether both errors accumulate), and map every outcome to exact UI strings. `FakeNet.GetStringAsync` completes synchronously so allocation numbers measure the library, not network I/O.
- **Task (b) — Multi-step async flow with cancellation**: Three 20 ms async backend steps (`LoginAsync` throwing `AuthException`, `FetchInventoryAsync` checking capacity, `GrantDailyRewardAsync`) with a `CancellationTokenSource` firing at 30 ms (mid-step 2). Measures how cancellation interacts with error pipelines.
- **Task (c) — Optional config lookup with default**: Read `"volume"` from `IReadOnlyDictionary<string, string>`, parse `float`, and fall back to `0.8f` on missing or unparseable values.

### 1.1 Empirical Harness Results (`results/*.txt`, `.NET 10.0.11 Arm64`)

| Sample Project | Version Tested | Non-comment LOC (`Tasks.cs`) | Accumulates All Validation Errors | Task (b) Cancellation Outcome | `a/ok` (B/call) | `a/invalid` (B/call) | `c/present` (B/call) | `c/missing` (B/call) | Result |
|---|---|---:|:---:|---|---:|---:|---:|---:|---|
| **Baseline** | Hand-written C# | 52 | yes | threw `TaskCanceledException` | **232 B** | **416 B** | **0 B** | **0 B** | pass |
| **UniTaskPlain** | `UniTask 2.5.11` | 66 | yes | returned `"Canceled"` | **232 B** | **416 B** | **0 B** | **0 B** | pass |
| **DotNext** | `DotNext 6.16.0` | 119 | yes | threw `TaskCanceledException` | **312 B** | 728 B | **0 B** | **0 B** | pass |
| **R3** | `R3 1.3.1` | 87 | yes | threw `TaskCanceledException` | **312 B** | 624 B | **0 B** | **0 B** | pass |
| **OptionalNlkl** | `Optional 4.0.0` | 113 | yes | threw `TaskCanceledException` | **320 B** | **528 B** | 24 B | 24 B | pass |
| **Vogen** | `Vogen 8.0.7` | 79 | yes | threw `TaskCanceledException` | **320 B** | 552 B | **0 B** | **0 B** | pass |
| **Dunet** | `Dunet 1.16.2` | 108 | yes | threw `TaskCanceledException` | **328 B** | 536 B | 24 B | 24 B | pass |
| **OneOf** | `OneOf 3.0.271` + SG | 99 | yes | threw `TaskCanceledException` | 440 B | 648 B | **0 B** | **0 B** | pass |
| **ErrorOr** | `ErrorOr 2.1.1` | 97 | yes | threw `TaskCanceledException` | 472 B | 848 B | **0 B** | **88 B** | pass |
| **ArdalisResult** | `Ardalis.Result 10.1.0` | 109 | yes | threw `TaskCanceledException` | 664 B | 1,016 B | 64 B | 64 B | pass |
| **CFE** | `CSharpFunctionalExtensions 3.7.0` | 77 | yes | threw `TaskCanceledException` | 1,000 B *(320 B imperative)* | 1,360 B *(528 B imperative)* | **0 B** | **0 B** | pass |
| **FluentResults** | `FluentResults 4.0.0` | 115 | yes | threw `TaskCanceledException` | 1,848 B | 2,456 B | 208 B | 208 B | pass |
| **LanguageExtV4** | `LanguageExt.Core 4.4.9` | 72 | yes | threw `TaskCanceledException` | 3,112 B | 3,592 B | **0 B** | **0 B** | pass |
| **LanguageExtV5** | `LanguageExt.Core 5.0.0-beta-78` | 89 | yes | returned `"Canceled"` | **14,863 B** | **28,725 B** | **0 B** | **0 B** | pass |

*Micro-diagnosis of notable allocation mechanisms (measured in Release on `.NET 10.0.11 Arm64`, 10,000 calls after 2,000 warm-up):*
- `ErrorOr<float>` success = `0 B`; `ErrorOr<float>` single static `Error` = **`88 B`** (`new List<Error> { error }` allocates a 32 B `List<Error>` + 56 B `Error[]` backing array on every error).
- `FluentResults.Result.Ok(0.5f)` alone = **`112 B`** (`Result<T>` class + internal `List<IReason>`), and inspecting `result.IsSuccess` + `result.Value` adds another **`96 B`** (total **`208 B`** on Task (c)) because `IsSuccess`/`IsFailed` walks `Reasons.OfType<IError>()`.
- `Optional.Collections.GetValueOrNone` on `IReadOnlyDictionary<string, string>` alone = **`24 B`** on both present and missing keys (whereas manual `TryGetValue` + `Option.Some/None` + `.FlatMap(ParseFloat).ValueOr(...)` = **`0 B`**).
- `LanguageExt` v5 `EnvIO.New(token: default)` + `Dispose()` alone = **`448 B`**; trivial `Eff.Success(1).RunAsync(env)` = **`832 B`**; full 3-step `Eff<Profile>` pipeline with LINQ + `@catch` + `Validation<Error, Profile>` = **`14,863 B`** (`a/ok`) and **`28,725 B`** (`a/invalid`) due to cold class-based `IO<A>`/`Eff<A>` free-monad AST nodes, closures, `Fin<A>` class instances, and `ManyErrors` `Seq<Error>` allocations.

---

### 1.2 Adoption Signals Table (Verified via GitHub API & NuGet API on `2026-12-08`)

| Library | GitHub Repository | Stars | License | Latest Stable (NuGet Date) | Latest Pre-release (Date) | NuGet Package ID | NuGet Total Downloads |
|---|---|---:|---|---|---|---|---:|
| **CSharpFunctionalExtensions** | [vkhorikov/CSharpFunctionalExtensions](https://github.com/vkhorikov/CSharpFunctionalExtensions) | 2,830 | MIT | `3.7.0` (`2026-03-02`) | — | `CSharpFunctionalExtensions` | 41,609,364 |
| **LanguageExt** (v4 & v5) | [louthy/language-ext](https://github.com/louthy/language-ext) | 7,086 | MIT | `4.4.9` (`2024-06-26`) | `5.0.0-beta-78` (`2026-10-09`) | `LanguageExt.Core` | 52,181,018 |
| **OneOf** | [mcintyre321/OneOf](https://github.com/mcintyre321/OneOf) | 4,059 | MIT | `3.0.271` (`2024-05-16`) | — | `OneOf` | 84,199,515 |
| **OneOf.SourceGenerator** | [mcintyre321/OneOf](https://github.com/mcintyre321/OneOf) | 4,059 | MIT | `3.0.271` (`2024-05-16`) | — | `OneOf.SourceGenerator` | 9,341,807 |
| **ErrorOr** | [error-or/error-or](https://github.com/error-or/error-or) | 2,108 | MIT | `2.1.1` (`2026-05-15`) | — | `ErrorOr` | 14,261,352 |
| **FluentResults** | [altmann/FluentResults](https://github.com/altmann/FluentResults) | 2,650 | MIT | `4.0.0` (`2025-06-29`) | — | `FluentResults` | 40,727,716 |
| **Ardalis.Result** | [ardalis/Result](https://github.com/ardalis/Result) | 1,048 | MIT | `10.1.0` (`2024-10-28`) | — | `Ardalis.Result` | 12,216,457 |
| **DotNext** | [dotnet/dotNext](https://github.com/dotnet/dotNext) | 1,970 | MIT | `6.16.0` (`2026-12-06`) | — | `DotNext` | 11,897,679 |
| **Optional (nlkl)** | [nlkl/Optional](https://github.com/nlkl/Optional) | 916 | MIT | `4.0.0` (`2018-02-01`) | `5.0.0-alpha` (`2019-02-05`) | `Optional` | 21,213,314 |
| **Dunet** | [domn1995/dunet](https://github.com/domn1995/dunet) | 887 | MIT | `1.16.2` (`2026-04-25`) | — | `Dunet` | 1,259,188 |
| **RhoMicro Unions -> Janus** | [SleepWellPupper/RhoMicro.CodeAnalysis](https://github.com/SleepWellPupper/RhoMicro.CodeAnalysis) | 29 | MIT/untagged* | `24.1.9` (`2026-06-30`) (`UnionsGenerator` unlisted at `22.0.3`) | — | `RhoMicro.CodeAnalysis.Janus` | 4,512 |
| **ExhaustiveMatching.Analyzer** | [WalkerCodeRanger/ExhaustiveMatching](https://github.com/WalkerCodeRanger/ExhaustiveMatching) | 86 | BSD-3-Clause | `0.5.0` (`2020-05-26`) | — | `ExhaustiveMatching.Analyzer` | 1,246,049 |
| **N.SourceGenerators.UnionTypes** | [Ne4to/N.SourceGenerators.UnionTypes](https://github.com/Ne4to/N.SourceGenerators.UnionTypes) | 11 | MIT | `0.28.2` (`2026-02-12`) | — | `N.SourceGenerators.UnionTypes` | 153,567 |
| **ValueOf** | [mcintyre321/ValueOf](https://github.com/mcintyre321/ValueOf) | 946 | MIT | `2.0.31` (`2022-03-04`) | — | `ValueOf` | 3,698,205 |
| **StronglyTypedId** | [andrewlock/StronglyTypedId](https://github.com/andrewlock/StronglyTypedId) | 1,756 | MIT | `0.2.1` (`2020-05-17`) | `1.0.0-beta08` (`2024-04-25`) | `StronglyTypedId` | 9,489,574 |
| **Vogen** | [SteveDunn/Vogen](https://github.com/SteveDunn/Vogen) | 1,520 | Apache-2.0 | `8.0.7` (`2026-07-21`) | `9.0.0-beta.2` (`2026-07-21`) | `Vogen` | 9,109,804 |
| **UniTask** | [Cysharp/UniTask](https://github.com/Cysharp/UniTask) | 11,337 | MIT | `2.5.11` (`2026-05-19`) | — | `UniTask` | 1,147,600† |
| **R3** | [Cysharp/R3](https://github.com/Cysharp/R3) | 4,059 | MIT | `1.3.1` (`2026-05-19`) | — | `R3` | 4,994,223† |

\* `SleepWellPupper/RhoMicro.CodeAnalysis` GitHub API reports `license: null`.  
† `UniTask` and `R3` NuGet downloads severely undercount Unity adoption because Unity projects primarily install them via UPM Git URL / `.unitypackage` / OpenUPM rather than NuGet.

---

### 1.3 Technical & Binary Footprint Matrix (Measured from NuGet Package Cache on `2026-12-08`)

| Library (Tested Ver) | Result/Union Storage | Error Model | Multi-Error | Optional Type | Async Support | SG / Analyzer | DLL Size (latest TFM) | Shipped TFMs | `Reflection.Emit` / `Expressions` |
|---|---|---|:---:|---|---|:---:|---:|---|---|
| **CSharpFunctionalExtensions** `3.7.0` | `readonly struct` (`Result`, `Result<T>`, `Result<T,E>`, `UnitResult<E>`) | `string` or generic `E` | Via `Combine` + custom merger | `readonly struct Maybe<T>` | Extensive `Task` + `ValueTask` combinators | No | 667.0 KB | `netstandard2.0`, `net6.0`, `net8.0` | Emit: No, Expr: No |
| **LanguageExt v4** `4.4.9` | `struct` (`Fin<A>`, `Option<A>`, `Either<L,R>`, `Validation<F,A>`, `Aff<A>`, `Eff<A>`) | Built-in `Error` (`Expected` / `Exceptional`) or generic `L`/`F` | Native (`Validation` + `Seq<F>`) | `readonly struct Option<A>` | `Aff<A>`, `OptionAsync<A>`, `EitherAsync<L,R>` (`ValueTask`) | Separate `CodeGen` (legacy) | **6,753.5 KB** | `netstandard2.0` | **Emit: Yes**, Expr: Yes |
| **LanguageExt v5** `5.0.0-beta-78` | **`class`** (`Fin<A>`, `Eff<A>`, `IO<A>`, `Validation<F,A>`); `struct` (`Option<A>`) | Built-in `Error` (`Monoid<Error>` -> `ManyErrors`) or generic `L`/`F` | Native (`Validation<Error,A>` + `*`) | `readonly struct Option<A>` | Unified `IO<A>`/`Eff<A>` + `EnvIO` (`Task`/`ValueTask`) | No (HKT traits replaced CodeGen) | **5,203.0 KB** | **`net10.0` only** | **Emit: Yes**, Expr: Yes |
| **OneOf** `3.0.271` | `readonly struct OneOf<T0..T8>`; **`class`** `OneOfBase<...>` | Arbitrary union types | Manual | `OneOf<T, None>` | None built-in | `OneOf.SourceGenerator` (class-only) | 99.0 KB | `net35`, `net45`, `netstandard1.3`, `netstandard2.0` | Emit: No, Expr: No |
| **ErrorOr** `2.1.1` | `readonly record struct ErrorOr<T>` wrapping `T` or **`List<Error>`** | Built-in `Error` struct (`ErrorType` + `Code` + `Description`) | Native (`List<Error>`) | None | `Task<ErrorOr<T>>` (`ThenAsync`, `MatchAsync`, `FailIf`) | No | 69.5 KB | `netstandard2.0`, `net8.0`, `net10.0` | Emit: No, Expr: No |
| **FluentResults** `4.0.0` | **`class`** `Result` / `Result<T>` (`List<IReason>`) | OOP `IError` / `Error` hierarchy + metadata + causes | Native (`Result.Merge`, `Reasons`) | None | `Task` + `ValueTask` (`Bind`, `Map`, `Try`) | No | 57.0 KB | `netstandard2.0`, `netstandard2.1`, `net8.0`, `net9.0` | Emit: No, Expr: No |
| **Ardalis.Result** `10.1.0` | **`class`** `Result` / `Result<T>` | Fixed 11-value `ResultStatus` enum + `Errors` strings + `ValidationError` | `ValidationErrors` list | None (uses `NotFound`) | `Task` (`MapAsync`, `BindAsync`) | No | 45.0 KB | `netstandard2.0`, `net6.0`, `net7.0`, `net8.0` | Emit: No, Expr: No |
| **DotNext** `6.16.0` | `readonly struct Result<T>` & `readonly struct Result<T, TError>` | `Exception` (`Result<T>`) or `where TError : struct, Enum` | `[Flags]` enum only | `readonly struct Optional<T>` (3-state) | `Task<Optional<T>>` extensions; none for `Result` | No | 787.4 KB | **`net10.0` only** | Emit: No, Expr: Yes |
| **Optional (nlkl)** `4.0.0` | `struct Option<T>` & `struct Option<T, TException>` | Unconstrained generic `TException` | Manual | `Option<T>` | None built-in | No | 33.5 KB | `net35`, `net45`, `netstandard1.0`, `netstandard2.0` | Emit: No, Expr: No |
| **Dunet** `1.16.2` | **`abstract partial record`** (heap class per variant) | Arbitrary user-defined union variants | Manual | User-defined `[Union] Option<T>` | `MatchAsync` / `MatchOptionAsync` on `Task<Union>` | Incremental SG + **CS8509 suppressor** | 11.5 KB (runtime) | `netstandard2.0` | Emit: No, Expr: No |
| **Vogen** `8.0.7` | Generated `readonly partial struct` (or `class`/`record struct`) | `Validation.Invalid(string)` + `ValueObjectOrError<T>` (`TryFrom`) | Manual across fields | None | N/A (value objects) | Incremental SG + rich Roslyn analyzers | 20.0 KB (runtime) | `netstandard2.0`, `net10.0` | Emit: No, Expr: No |
| **UniTask** `2.5.11` | `readonly struct UniTask` / `UniTask<T>` (pooled `IUniTaskSource`) | Exceptions + `SuppressCancellationThrow()` -> `(bool, T)` | N/A | None | Native Unity PlayerLoop `async`/`await` | No | 991.0 KB | `netstandard2.0`, `netstandard2.1`, `net6.0`, `net7.0` | Emit: No, Expr: No |
| **R3** `1.3.1` | `readonly struct R3.Result` (non-generic!) | `Success` or `Failure(Exception)` only | No | None | `Observable<T>` + `async/await` (`FirstAsync`, `SubscribeAwait`) | No | 587.5 KB | `netstandard2.0`, `netstandard2.1`, `net6.0`, `net8.0` | Emit: No, Expr: Yes (`EveryValueChanged`) |

---

## 2. Library-by-Library Deep Dives

### 2.1 `CSharpFunctionalExtensions` (`3.7.0`)

1. **Adoption signals**:
   - Repo: [https://github.com/vkhorikov/CSharpFunctionalExtensions](https://github.com/vkhorikov/CSharpFunctionalExtensions) — **2,830 stars**, MIT license (accessed `2026-12-08`).
   - Latest release: `v3.7.0` (`2026-03-02`).
   - NuGet: `CSharpFunctionalExtensions` — **41,609,364** total downloads (accessed `2026-12-08`).
   - Popularized by Vladimir Khorikov's DDD/ROP essays ([Exceptions for Flow Control](https://enterprisecraftsmanship.com/posts/exceptions-for-flow-control/), [Functional C#: Handling Failures, Input Errors](https://enterprisecraftsmanship.com/posts/functional-c-handling-failures-input-errors/), accessed `2026-12-08`).
2. **Model & core types**:
   - Value-type (`readonly struct`) core: `Result` (string error), `Result<T>` (string error), `Result<T, E>` (generic error), `UnitResult<E>` (generic error, no value), and `Maybe<T>` (`readonly struct` optional).
   - Single error by default; multi-error accumulation supported via `Result.Combine(Func<IEnumerable<E>, E> composer, params UnitResult<E>[] results)` or `ICombine` interface.
   - Massive combinator surface (`Bind`, `Map`, `Tap`, `Ensure`, `EnsureNotNull`, `Match`, `Compensate`, `Result.Try`) replicated across sync, `Task`, and `ValueTask` (zero `UniTask` support). No Roslyn source generators or analyzers.
3. **Ergonomics across the 3 tasks** (`CFE/Tasks.cs`, 77 LOC):
   - **Strengths**: Cleanest railway-oriented pipeline among mainstream Result libraries. Task (a) reads top-to-bottom (`Result.Try(...).Bind(Parse).Bind(Validate).Match(Ui.Welcome, ToUi)`); Task (c) (`settings.TryFind("volume").Bind(ParseFloat).GetValueOrDefault(...)`) is 3 lines and zero-allocation.
   - **Friction**:
     - `Result.Try` catches *all* `Exception`s, including `OperationCanceledException` and programming bugs, by default. For string-error overloads, `Result.Configuration.DefaultTryErrorHandler` is a mutable global setting that can rethrow `OperationCanceledException`; for `Try<T, E>` the user supplies the error-mapper delegate (in Tasks (a) and (b) we rethrow via `ExceptionDispatchInfo.Capture(e).Throw()`).
     - Notice that `CFE 3.7.0` also ships `Result<T, E>.TryGetValue(out T, out E)` (`Result/Methods/TryGet.cs`) + `implicit operator Result<T, E>(E)` (`Result/ResultTE.cs:60`). Rewriting Task (a) imperatively with CFE's own `TryGetValue` (`LoadProfileImperativeAsync` in `CFE/Tasks.cs`) drops allocations from `1,000 B / 1,360 B` to **`320 B / 528 B`** (`results/CFE.txt`) — showing that the 4.3× overhead is a property of chained `Task`-extension combinators, not of CFE's `Result<T, E>` struct.
     - Note also: on CFE's `net6.0+` assets, importing `CSharpFunctionalExtensions.ValueTasks` alongside `CSharpFunctionalExtensions` triggers 5 `CS0121` errors on untyped async lambdas for sync receivers (`Result.Map`/`Bind`/`Tap`/`Ensure`/`Maybe.Map`) and none on `Task` receivers, while the control build without `ValueTasks` passes with exit 0 — verified in `CFE/CfeValueTaskAmbiguityProbe.cs` and recorded in `results/CFE-ambiguity-probe.txt` (`netstandard2.0` has no `ValueTasks` namespace).
     - Because C# lacks sealed-union exhaustiveness for `abstract record LoadError`, the edge `switch` needs a defensive `_ => throw new ArgumentOutOfRangeException(...)`.
     - Upcasting concrete error subtypes (`(LoadError)e`, `(ClaimError)new ClaimError.InventoryFull()`) adds mild friction with `UnitResult.FailureIf` + `Result.Combine`.
     - Notice Task (b) needed a tuple `(session, inventory)` inside `.Map(async session => ...)` to keep `session` in scope across `.Ensure(...)` -> `.Map(...)`.
4. **Allocation & AOT/Unity notes**:
   - Measured: `a/ok = 1,000 B` (fluent `Task` chain) / **`320 B`** (imperative `CFE.TryGetValue`), `a/invalid = 1,360 B` (fluent) / **`528 B`** (imperative `CFE.TryGetValue`), `c/present = 0 B`, `c/missing = 0 B`.
   - Even though `Result<T, E>` and `Maybe<T>` are structs (giving `0 B` on Task (c)), chaining async `Task<Result<T, E>>` extension methods (`Result.Try` + `.Bind` + `.Bind` + `.Match`) creates an `async` state machine + `Task` allocation at *each* combinator boundary (`1,000 B` vs Baseline `232 B` — **4.3× Baseline**, or `+680 B` above CFE's own `320 B` imperative `TryGetValue` flow), plus `params UnitResult<LoadError.Invalid>[]` array + LINQ `SelectMany().ToArray()` on `a/invalid` (`1,360 B`). Note also: CFE's `implicit operator Result<T, E>(T)` (`ResultTE.cs:49`) checks `value is IResult<T, E>`, which boxes value-type `T` on `.NET 10` when `E` is a reference type (`24 B` for `Result<int, string>`, `0 B` for `Result<int>` or `Result<int, enum>`) — worth measuring on IL2CPP in Synthesis.
   - Binary: `667.0 KB`, ships `netstandard2.0` with no `Reflection.Emit` or `System.Linq.Expressions`, making it generally AOT/IL2CPP-friendly (Unity 6/7 smoke tests will quantify IL2CPP generic code-size expansion from the huge async overload matrix).
5. **User praise & complaints**:
   - **Praised**: Pragmatic, battle-tested DDD ergonomics; `Maybe<T>` + `Result<T, E>` pair seamlessly; huge `Task`/`ValueTask` combinator coverage.
   - **Complaints**:
     - String-error defaults (`Result` / `Result<T>`) vs custom error types sparked long-running design debates ([vkhorikov/CSharpFunctionalExtensions#321](https://github.com/vkhorikov/CSharpFunctionalExtensions/issues/321), maintainer's proposal to move to `Result<T, Error>`, +31 reactions, 49 comments; [#200](https://github.com/vkhorikov/CSharpFunctionalExtensions/issues/200) requesting valueless `Result<E>`, 35 comments; [#125](https://github.com/vkhorikov/CSharpFunctionalExtensions/issues/125), accessed `2026-12-08`).
     - Nested monad friction (`Result<Maybe<T>>`) and questions on how CFE adapts to upcoming native C# unions ([Discussion #616](https://github.com/vkhorikov/CSharpFunctionalExtensions/discussions/616), [Discussion #615](https://github.com/vkhorikov/CSharpFunctionalExtensions/discussions/615), accessed `2026-12-08`).
     - High allocation overhead in multi-step async chains and harder lambda stack traces compared to plain `async`/`await` (e.g., [dev.to benchmark discussion](https://dev.to/gramli/net-throwing-exceptions-vs-result-pattern-benchmark-4a62), accessed `2026-12-08`).

---

### 2.2 `LanguageExt` (`v4.4.9` AND `v5.0.0-beta-78`) — Including the v4 -> v5 Architectural Rewrite

1. **Adoption signals**:
   - Repo: [https://github.com/louthy/language-ext](https://github.com/louthy/language-ext) — **7,086 stars**, MIT license (accessed `2026-12-08`).
   - Latest stable (v4): `4.4.9` (`2024-06-26`); latest v5 pre-release: `5.0.0-beta-78` (`2026-10-09`, merged into `main` via [PR #1327](https://github.com/louthy/language-ext/pull/1327)).
   - NuGet: `LanguageExt.Core` — **52,181,018** total downloads (accessed `2026-12-08`).
2. **Why Paul Louth rewrote LanguageExt from v4 -> v5**:
   - In **v4**, C# lacked static abstract interface members, so achieving generic monads, transformers, and async variants required: (a) splitting sync/async into colored twin types (`Eff<A>` vs `Aff<A>`, `Option<A>` vs `OptionAsync<A>`, `Either<L,R>` vs `EitherAsync<L,R>`); (b) hundreds of thousands of lines of T4 / Roslyn code-generated combinators (`LanguageExt.Core.dll` ballooned to **6.75 MB**); and (c) `struct` type-class witnesses (`MOption<A>`, `OrdInt`, etc.) that still couldn't abstract over higher-kinded constructors cleanly.
   - In **v5** ([Higher Kinds in C# with language-ext](https://paullouth.com/higher-kinds-in-c-with-language-ext/); [Effects docs](https://louthy.github.io/language-ext/LanguageExt.Core/Effects/index.html), accessed `2026-12-08`), Louth bet completely on C# 11+ **static abstract interface members** and higher-kinded encoding `K<F, A>`:
     - **Dropped `Aff<A>` and `*Async` monads** entirely in favor of unified `IO<A>` and `Eff<A>` (built on `IO<Fin<A>>`), which handle both sync and async effects lazily and thread `EnvIO` (carrying `CancellationToken`, `Resources`, `SynchronizationContext`) automatically through every lifted effect.
     - **Replaced T4/CodeGen with Higher-Kinded Traits** (`Functor<F>`, `Applicative<F>`, `Monad<M>`, `Fallible<F>`, `MonadT<M,N>`), deleting `LanguageExt.CodeGen` and `LanguageExt.Transformers` ([Issue #875](https://github.com/louthy/language-ext/issues/875), accessed `2026-12-08`).
     - **Changed core types from `struct` to `class` hierarchies**: `Fin<A>`, `Validation<F, A>`, `Eff<A>`, `IO<A>` are now heap-allocated reference types implementing `K<F, A>` (so they can participate in HKT trait dispatch without boxing structs to `K<F, A>` repeatedly; `Option<A>` remains a `readonly struct`).
     - **Dropped `netstandard2.0` completely**: `LanguageExt.Core 5.0.0-beta-78` targets **`net10.0` only** (`5.20 MB`), making v5 unusable on Unity 6's `.NET Standard 2.1` runtime.
3. **Model & core types**:
   - **v4**: `Aff<A>` (async effect, `ValueTask`-based), `Eff<A>` (sync effect), `Fin<A>` (struct `Succ | Fail(Error)`), `Validation<F, A>` (struct, accumulates `Seq<F>`), `Option<A>` (struct), `Error` (`Expected` / `Exceptional` record hierarchy).
   - **v5**: `Eff<A>` / `IO<A>` (class, unified sync/async + `EnvIO`), `Fin<A>` (class), `Validation<Error, A>` (class, uses `Error` as a `Monoid` combining into `ManyErrors` via applicative `*` operator), `Option<A>` (struct).
4. **Ergonomics across the 3 tasks** (`LanguageExtV4/Tasks.cs` 72 LOC; `LanguageExtV5/Tasks.cs` 89 LOC):
   - **Strengths**: Shortest declarative pipelines when using LINQ query syntax (`from json in Fetch(...) from dto in Parse(json) ...`) and native applicative error accumulation (`Validation.Apply` in v4; `fun(...).Map(...) * ...` in v5). Task (c) (`settings.TryGetValue("volume").Bind(parseFloat).IfNone(...)`) is 3 lines and `0 B` in both v4 and v5.
   - **Friction**:
     - **v4**: Requires bridging `Task<T>` to `ValueTask<T>` (`ToValue()`), splitting `Aff` vs `Eff`, and `@catch` predicates inspect `Exception`.
     - **v5**:
       - Higher-kinded downcasting noise (`.As()` after `Validation` applicative `*`).
       - **`EnvIO` lifecycle & cancellation semantics break standard .NET expectations**: In v4, `Aff.Run()` wrapped `TaskCanceledException` in an `Exceptional` error so `e.Throw()` rethrew `TaskCanceledException`. In **v5**, `EnvIO` + `IO<A>` converts cancellation into `Errors.Cancelled` (an **`Expected`** error, NOT `Exceptional`), so calling `e.Throw()` throws `ExpectedException("cancelled")` rather than `OperationCanceledException`! Callers must explicitly match `e.Is(Errors.Cancelled)` at the boundary (which in our sample cleanly returns `Ui.Canceled`).
       - Breaking API footguns during v4->v5 migration (e.g., `Either.Match` argument order flipped to `(Left, Right)` and swapped calls still compile when types match — [Discussion #1566](https://github.com/louthy/language-ext/discussions/1566), accessed `2026-12-08`).
5. **Allocation & AOT/Unity notes**:
   - **Measured**:
     - **v4**: `a/ok = 3,112 B`, `a/invalid = 3,592 B`, `c/present = 0 B`, `c/missing = 0 B`.
     - **v5**: **`a/ok = 14,863 B`**, **`a/invalid = 28,725 B`**, `c/present = 0 B`, `c/missing = 0 B`.
   - **Why v5 allocates 4.8×–8× more than v4 (64×–69× Baseline)**: Every `RunAsync` allocates an `EnvIO` (`448 B` alone including `CancellationTokenSource` + `Resources`), even a trivial `Eff.Success(1).RunAsync(env)` allocates `832 B`, and every LINQ step + `@catch` constructs class-based free-monad/trampoline AST nodes (`IO<A>`, `Eff<A>`), `Fin<A>` classes, and `Validation<Error, A>` classes + `ManyErrors`/`Seq<Error>`.
   - **Unity / IL2CPP / AOT issues**:
     - Both v4 (`6.75 MB`) and v5 (`5.20 MB`) contain `System.Reflection.Emit` (`DynamicMethod`) and `System.Linq.Expressions` references, which are AOT hazards on Xamarin.iOS/MonoTouch ([Issue #537: `MTOUCH: error MT3001: Could not AOT the assembly`](https://github.com/louthy/language-ext/issues/537), Xamarin.iOS, accessed `2026-12-08`).
     - Heavy binary footprint raised repeatedly for mobile/Unity ([Issue #673: "A very heavy dll of LanguageExt.Core"](https://github.com/louthy/language-ext/issues/673), 17 comments; [Issue #340: "Getting LanguageExt.Core to work with Unity"](https://github.com/louthy/language-ext/issues/340), 18 comments, accessed `2026-12-08`).
     - v5 targets `net10.0` only — unusable in Unity 6 (`netstandard2.1`).
6. **User praise & complaints**:
   - **Praised**: Unmatched Haskell/Scala-grade algebraic completeness (`Validation`, `Option`, `Seq`, `Eff`, STM, parser combinators), elegant LINQ composition ([Qiita article](https://qiita.com/ak_cardamon/items/570d4a658dcf47986863), [StackOverflow applicative validation](https://stackoverflow.com/questions/61466151/how-to-use-applicative-validation-using-languageext), accessed `2026-12-08`).
   - **Complaints**: Extreme learning curve and team onboarding barrier; fighting C# idioms (camelCase prelude functions, HKT `.As()` casts); multi-megabyte DLL; severe allocation overhead in effect pipelines; non-trivial v4->v5 migration ([Discussion #1566](https://github.com/louthy/language-ext/discussions/1566), [Discussion #1570 on C# unions](https://github.com/louthy/language-ext/discussions/1570), accessed `2026-12-08`).

---

### 2.3 `OneOf` (`3.0.271`) and `OneOf.SourceGenerator` (`3.0.271`)

1. **Adoption signals**:
   - Repo: [https://github.com/mcintyre321/OneOf](https://github.com/mcintyre321/OneOf) — **4,059 stars**, MIT license (accessed `2026-12-08`).
   - Latest release: `3.0.271` (`2024-05-16` on NuGet; no GitHub Releases tags used).
   - NuGet: `OneOf` — **84,199,515** downloads (highest in this entire survey); `OneOf.SourceGenerator` — **9,341,807** downloads (accessed `2026-12-08`).
2. **Model & core types**:
   - `OneOf<T0..T8>` are **`readonly struct`s** holding fields for every type argument plus an `_index` discriminator (note: struct size grows linearly with the sum of all `Ti` sizes!).
   - `OneOfBase<T0..T8>` is a **`class`** designed to be subclassed with `[GenerateOneOf]` (`OneOf.SourceGenerator`) to create named reusable union types with implicit conversions.
   - Arbitrary types as cases (no built-in `Error` type); `OneOf.Types` provides marker structs (`None`, `NotFound`, `Success`, `Error<T>`).
   - No built-in `Bind`/`Map`, no `Task`/`ValueTask` combinators, no `Try` helper, no validation accumulation.
3. **Ergonomics across the 3 tasks** (`OneOf/Tasks.cs`, 99 LOC):
   - **Strengths**: True compile-time exhaustiveness via `Match(f0, f1, ...)` — adding a 6th type argument immediately breaks every call site at compile time. `TryPickT0(out var val, out var remainder)` makes early returns clean for small unions. Task (c) (`OneOf<float, None>`) is concise and `0 B`.
   - **Friction**:
     - **No implicit union widening**: Converting `OneOf<Offline, ServerError>` into `ProfileLoad` (`OneOfBase<Profile, Offline, ServerError, Corrupted, Invalid>`) requires manual `.Match<ProfileLoad>(offline => offline, server => server)` re-wrapping.
     - **Positional / type-identity limitations**: Cannot have two cases of the same type without creating wrapper structs (`LoginFailed`, `InventoryFull`), and `T0..T8` positional signatures grow noisy past 3–4 cases.
     - **Global namespace source-generator bug**: `OneOf.SourceGenerator 3.0.271` crashes with `CS8785` (invalid hintName `'<global namespace>_ProfileLoad.g.cs'`) if a `[GenerateOneOf]` class is declared in the global namespace (verified empirically in `OneOf/Tasks.cs` lines 13–15!).
     - No async helpers (`Task<OneOf<...>>` requires manual `await` + `TryPickT0` / `Match`).
4. **Allocation & AOT/Unity notes**:
   - Measured: `a/ok = 440 B`, `a/invalid = 648 B`, `c/present = 0 B`, `c/missing = 0 B`.
   - `OneOf<float, None>` is a `readonly struct` (`0 B` on Task (c)), whereas `[GenerateOneOf] public partial class ProfileLoad : OneOfBase<...>` is a heap-allocated `class`, accounting for most of the `+208 B` over Baseline on `a/ok` (plus closure/delegate overhead in `Match`).
   - Binary: `99.0 KB`, targets `netstandard2.0`, zero `Reflection.Emit` or `Expressions` — clean for Unity/IL2CPP (though large arity `OneOf<T0..T8>` structs carry struct-copy cost and IL2CPP generic specialization bloat if many distinct generic combinations are instantiated).
5. **User praise & complaints**:
   - **Praised**: Minimalist, zero-dependency, compile-time exhaustive `Match`, widely familiar across .NET teams.
   - **Complaints**:
     - `[GenerateOneOf]` only supports `class` (`OneOfBase`), not `struct` ([mcintyre321/OneOf#177: "Please can you add a source generator for value typed OneOf?"](https://github.com/mcintyre321/OneOf/issues/177), open, accessed `2026-12-08`).
     - Missing `IsX`/`AsX` generated properties ([#93](https://github.com/mcintyre321/OneOf/issues/93)) and requests for implicit `OneOf<>` → `Task<OneOf<>>` conversion ([#152: "Implicit cast from OneOf<> to Task<OneOf<>>"](https://github.com/mcintyre321/OneOf/issues/152), [#84](https://github.com/mcintyre321/OneOf/issues/84), accessed `2026-12-08`).
     - Slow release cadence (last release May 2024) and uncertainty ahead of native C# unions ([Qiita .NET 11 / C# 15 union boxing analysis](https://qiita.com/tomokusaba/items/8c7ef4dcbbecf1c08296), accessed `2026-12-08`).

---

### 2.4 `ErrorOr` (`2.1.1`)

1. **Adoption signals**:
   - Repo: [https://github.com/error-or/error-or](https://github.com/error-or/error-or) (transferred from `amantinband/error-or`) — **2,108 stars**, MIT license (accessed `2026-12-08`).
   - Latest release: `v2.1.1` (`2026-05-15`; after a ~2-year pause following `2.0.1`).
   - NuGet: `ErrorOr` — **14,261,352** total downloads (accessed `2026-12-08`).
2. **Model & core types**:
   - `readonly record struct ErrorOr<TValue>` containing either `_value` (`TValue`) or `_errors` (`List<Error>`).
   - Built-in `readonly record struct Error` with `Code`, `Description`, `ErrorType` enum (`Failure`, `Unexpected`, `Validation`, `Conflict`, `NotFound`, `Unauthorized`, `Forbidden`), `NumericType` (`int`), and optional `Dictionary<string, object>? Metadata`. Custom numeric error codes via `Error.Custom(int type, string code, string description)`.
   - Implicit conversions from `TValue`, `Error`, `List<Error>`, `Error[]`.
   - Rich `Task<ErrorOr<T>>` extension methods (`Then`, `ThenAsync`, `ThenDo`, `ThenEnsure`, `FailIf`, `Else`, `Match`, `MatchFirst`, `Switch`, `SwitchFirst`). No `ValueTask` or `UniTask` overloads; no `Option<T>` type; no `Try` helper; no built-in `Combine` combinator.
3. **Ergonomics across the 3 tasks** (`ErrorOr/Tasks.cs`, 97 LOC):
   - **Strengths**: Very slick implicit conversions (`return AppErrors.Offline;`, `return errors;`, `return new Profile(...);`), clean async chaining (`FetchAsync(...).Then(Parse).Then(Validate).Match(...)`), and `Error.Custom((int)status, ...)` cleanly stores an HTTP status integer in `NumericType` without allocating a `Metadata` dictionary. Multi-error validation is natural via `List<Error>`.
   - **Friction**:
     - **No `Option<T>` type**: Task (c) must abuse `ErrorOr<float>` + `Error.NotFound()` (or abandon `ErrorOr`), exposing the error-path heap allocation.
     - **Non-exhaustive string/numeric matching**: Because `Error` is a flat value struct rather than a closed ADT, `ToUi(List<Error>)` switches on `ErrorType` / `Error.Code` strings and requires a fallback throw arm.
     - **No built-in `Combine`**: Merging multiple independent `ErrorOr<T>` calls requires manual `List<Error>` aggregation ([error-or/error-or#120](https://github.com/error-or/error-or/issues/120), open, accessed `2026-12-08`).
     - No `Result.Try`, so exceptions are caught explicitly at the boundary (which actually keeps cancellation clean — `OperationCanceledException` propagates untouched!).
4. **Allocation & AOT/Unity notes**:
   - Measured: `a/ok = 472 B`, `a/invalid = 848 B`, `c/present = 0 B`, **`c/missing = 88 B`**.
   - **Key structural finding**: `ErrorOr<T>` is `0 B` on the happy path (`c/present`), making it far cheaper than `CFE` (`1,000 B`) or `FluentResults` (`1,848 B`) on `a/ok` (`472 B`). However, returning *even a single static `readonly Error`* allocates **`88 B`** (`new List<Error> { error }` -> 32 B `List<Error>` + 56 B `Error[]` backing array), visible directly in `c/missing = 88 B`! In a game loop or frequent lookup miss, ErrorOr's error path is not zero-allocation.
   - Binary: `69.5 KB`, targets `netstandard2.0` / `net8.0` / `net10.0`, zero `Reflection.Emit` or `Expressions` — clean for Unity/IL2CPP.
5. **User praise & complaints**:
   - **Praised**: Minimal ceremony via implicit conversions; great fit for ASP.NET Core / MediatR / Clean Architecture controllers; first-class multiple validation errors.
   - **Complaints**:
     - Maintenance hiatus anxiety prior to the May 2026 `2.1.x` release ([error-or/error-or#143: "Is this Project still maintained?"](https://github.com/error-or/error-or/issues/143), +17 reactions; [#131: "Release 2.1.0 request"](https://github.com/error-or/error-or/issues/131), 53 comments, accessed `2026-12-08`).
     - Always allocates `List<Error>` on error; no `Combine` helper ([#120](https://github.com/error-or/error-or/issues/120)); no `Exception` property on `Error` ([#114](https://github.com/error-or/error-or/issues/114), accessed `2026-12-08`); ASP.NET mapping boilerplate ([StackOverflow #78400476](https://stackoverflow.com/questions/78400476/erroror-is-giving-error-when-returning-iactionresult-from-api), accessed `2026-12-08`).

---

### 2.5 `FluentResults` (`4.0.0`)

1. **Adoption signals**:
   - Repo: [https://github.com/altmann/FluentResults](https://github.com/altmann/FluentResults) — **2,650 stars**, MIT license (accessed `2026-12-08`).
   - Latest release: `4.0.0` (`2025-06-29` on NuGet; `v4.0` GitHub release `2025-07-10`).
   - NuGet: `FluentResults` — **40,727,716** total downloads (accessed `2026-12-08`).
2. **Model & core types**:
   - Reference-type (`class`) containers: `Result` and `Result<T>` inheriting `ResultBase<TResult>`, backed by mutable `List<IReason> Reasons` (storing both `IError` and `ISuccess` instances).
   - Extensible OOP `IError` / `Error` classes with hierarchical `.CausedBy(...)` chains and `Dictionary<string, object> Metadata`.
   - Native multi-error aggregation via `Result.Merge(...)` / `Result.FailIf(...)`.
   - Sync + `Task` + `ValueTask` `Bind` / `Map` / `Try` (in `FluentResults.Extensions` namespace). **No built-in `Match` method** and **no `Option<T>` type**.
3. **Ergonomics across the 3 tasks** (`FluentResults/Tasks.cs`, 115 LOC):
   - **Strengths**: Rich OOP error subclassing (`ServerError(int status) : Error`), straightforward `Result.Merge(Result.FailIf(...), Result.FailIf(...))` validation accumulation, and `ValueTask` async `Bind` support.
   - **Friction**:
     - `Task<Result<T>>.Bind(...)` requires a separate `using FluentResults.Extensions;` import (easy trap when starting from `using FluentResults;`).
     - No `Match` method — callers manually inspect `result.IsSuccess ? ... : ToUi(result.Errors)` and risk `InvalidOperationException` if accessing `.Value` on a failed result ([StackOverflow #72608656](https://stackoverflow.com/questions/72608656/fluentresults-throws-invalidoperationexception-on-getting-or-serializing-value), accessed `2026-12-08`).
     - No `Option<T>` type — Task (c) falls back to `Result<float>` (paying 208 B/call!).
     - Global mutable static configuration (`Result.Setup(...)`) is an anti-pattern in modular/testable codebases.
4. **Allocation & AOT/Unity notes**:
   - Measured: **`a/ok = 1,848 B`**, **`a/invalid = 2,456 B`**, **`c/present = 208 B`**, **`c/missing = 208 B`**.
   - **Why it is 8× Baseline (and 208 B on a single float lookup)**: `Result<T>` is a heap class whose constructor initializes `Reasons` (`List<IReason>`), costing **`112 B` for `Result.Ok(0.5f)` alone**; then reading `IsSuccess` / `Value` scans `Reasons.OfType<IError>()` via LINQ iterators, adding another **`96 B`** (`208 B` total!). Every `.Bind` step allocates a fresh `Result<T>` class and merges `Reasons` lists. Completely unsuitable for allocation-sensitive Unity hot paths.
   - Binary: `57.0 KB`, targets `netstandard2.0` / `netstandard2.1` / `net8.0` / `net9.0`, zero `Reflection.Emit` or `Expressions` — AOT-compatible despite high GC churn.
5. **User praise & complaints**:
   - **Praised**: Clean OOP extensibility (`Error` subclasses, `CausedBy` root-cause chains, `Metadata`, `ISuccess` audit trails); well-liked in enterprise .NET & Japanese community ([altmann/FluentResults#34](https://github.com/altmann/FluentResults/issues/34), +26 reactions; [Qiita FluentResults Japanese guide](https://qiita.com/sho_ymgc/items/29d56623f198b0f0aafc), 18 likes; [StackOverflow MediatR pipeline #62860749](https://stackoverflow.com/questions/62860749/using-fluent-results-inside-a-mediatr-validation-pipeline-to-return-a-resulttre), accessed `2026-12-08`).
   - **Complaints**:
     - `Result.Try` overload ambiguity with async statement lambdas since 3.11 ([altmann/FluentResults#179](https://github.com/altmann/FluentResults/issues/179), +22 reactions, still open, accessed `2026-12-08`).
     - Missing changelog on v4.0.0 ([Issue #237](https://github.com/altmann/FluentResults/issues/237), accessed `2026-12-08`).
     - Heap class/list allocation overhead (measured directly here: `208 B` on Task (c), `1,848 B` on `a/ok`); community proposals also ask for C# 9 `record` support to cut error-class boilerplate ([Issue #79](https://github.com/altmann/FluentResults/issues/79), accessed `2026-12-08`).

---

### 2.6 `Ardalis.Result` (`10.1.0`)

1. **Adoption signals**:
   - Repo: [https://github.com/ardalis/Result](https://github.com/ardalis/Result) — **1,048 stars**, MIT license (accessed `2026-12-08`).
   - Latest release: `10.1.0` (`2024-10-28`).
   - NuGet: `Ardalis.Result` — **12,216,457** total downloads (accessed `2026-12-08`).
2. **Model & core types**:
   - Reference-type (`class`) `Result` and `Result<T>` carrying a fixed 11-value `ResultStatus` enum (`Ok`, `Created`, `Error`, `Forbidden`, `Unauthorized`, `Invalid`, `NotFound`, `NoContent`, `Conflict`, `CriticalError`, `Unavailable`), `IEnumerable<string> Errors`, `IEnumerable<ValidationError> ValidationErrors`, plus HTTP-oriented metadata (`Location`, `CorrelationId`, `SuccessMessage`).
   - No generic `E` parameter; no `Match` method; no `Option<T>` type (`NotFound()` stands in for missing records).
   - Extension methods: `Map`, `MapAsync`, `Bind`, `BindAsync` over `Task<Result<T>>` (no `ValueTask`/`UniTask`).
3. **Ergonomics across the 3 tasks** (`ArdalisResult/Tasks.cs`, 109 LOC):
   - **Strengths**: Maps naturally to standard web-API/CRUD scenarios (`NotFound`, `Unauthorized`, `Conflict`, `Unavailable`, `Invalid(List<ValidationError>)`), accumulating all validation errors cleanly in `ValidationErrors`.
   - **Friction**:
     - **Fixed HTTP-shaped enum cannot carry custom typed payloads**: Representing an arbitrary HTTP status code (`Server(int status)`) beyond `404 -> NotFound` forces stuffing the integer into string `Errors` (e.g. `CriticalError("503")`) and parsing it back at the UI edge. Game-domain errors (cooldowns, insufficient stamina, inventory full, save corruption) must be shoe-horned into REST statuses like `Conflict` or `Error`.
     - No `Match` method — callers write a `switch` on `result.Status` with a wildcard throw arm.
     - No `Option<T>` — Task (c) reuses `Result<float>.NotFound()`, paying class allocation on every lookup.
4. **Allocation & AOT/Unity notes**:
   - Measured: `a/ok = 664 B`, `a/invalid = 1,016 B`, `c/present = 64 B`, `c/missing = 64 B`.
   - Because `Result<T>` is a class with 9 properties, every single call allocates at least `64 B` (`c/present` and `c/missing`), plus `BindAsync` `Task` wrappers on Task (a).
   - Binary: `45.0 KB`, targets `netstandard2.0` / `net6.0–8.0`, zero `Reflection.Emit` or `Expressions` — AOT-safe, but designed for ASP.NET Clean Architecture rather than Unity game loops.
5. **User praise & complaints**:
   - **Praised**: Zero-decision HTTP/Clean Architecture conventions (`Ardalis.Result.AspNetCore` translates `ResultStatus` straight to `ActionResult`); simple for teams already using Ardalis CleanArchitecture templates.
   - **Complaints**:
     - Rigid `ResultStatus` enum cannot express custom domain error payloads without stringly-typed `Errors` (seen directly in `ArdalisResult/Tasks.cs:25,45`, which must stringify HTTP status codes into `CriticalError("503")`); community issues also discuss ASP.NET `ProblemDetails` formatting ([ardalis/Result#193](https://github.com/ardalis/Result/issues/193), 13 comments) and paging info ([#71](https://github.com/ardalis/Result/issues/71), accessed `2026-12-08`).

---

### 2.7 `DotNext` (`6.16.0` — `Result<T>`, `Result<T, TError>`, `Optional<T>`)

1. **Adoption signals**:
   - Repo: [https://github.com/dotnet/dotNext](https://github.com/dotnet/dotNext) (part of the `.NET Foundation` org) — **1,970 stars**, MIT license (accessed `2026-12-08`).
   - Latest release: `6.16.0` (`2026-12-06` — actively maintained, frequent releases).
   - NuGet: `DotNext` — **11,897,679** total downloads (accessed `2026-12-08`).
   - Official docs: [Result](https://dotnet.github.io/dotNext/features/core/result.html), [Optional](https://dotnet.github.io/dotNext/features/core/optional.html) (accessed `2026-12-08`).
2. **Model & core types**:
   - **`readonly struct Result<T>`**: Zero-allocation success, `Exception? Error` on failure (reuses `Exception` without requiring throwing).
   - **`readonly struct Result<T, TError> where TError : struct, Enum`**: Zero-allocation on *both* success and failure, where `default(TError)` (`0`) means success and non-zero enum values mean error — **cannot carry arbitrary typed error payloads** (`int Status`, `string Reason`, `IReadOnlyList<string> Problems`), though `[Flags]` enums can encode bitmask validation errors!
   - **`readonly struct Optional<T>`**: 3-state optional distinguishing **Present**, **Null**, and **Undefined (`None`)**, with `.Convert(...)`, `.Or(...)`, `|` coalescing operator, and `Task<Optional<T>>` extensions.
   - Sync `.Convert(...)` combinators (supporting both `Converter<T, U>` and zero-allocation value-delegate/struct-functor overloads); **no async combinators for `Result<T>` or `Result<T, TError>`**.
3. **Ergonomics across the 3 tasks** (`DotNext/Tasks.cs`, 119 LOC — highest LOC in the suite):
   - **Strengths**: `Optional<T>` with `.Convert(ParseFloat) | Settings.DefaultVolume` is concise and **`0 B`**. Using `[Flags] enum ProfileValidationError` with `Result<Profile, ProfileValidationError>` accumulates multiple validation errors with **zero heap allocation**.
   - **Friction**:
     - **`TError : struct, Enum` constraint forces a split model**: Because `Result<T, TError>` cannot carry payloads (like HTTP status code or `AuthException.Message`), Task (a) must combine `Result<Profile, ProfileValidationError>` with exception-backed `Result<T>` (creating a `ProfileValidationException` wrapper class solely to bridge into `Result<T>`).
     - **Extension-method shadowing trap on Task (c)**: `IReadOnlyDictionary<K,V>` defines an instance method `TryGetValue(K, out V)`, which shadows DotNext's `TryGetValue(K)` extension method — causing `CS7036` unless called statically as `DotNext.Collections.Generic.Dictionary.TryGetValue(settings, "volume")`!
     - No `Match` method and no async `Result` combinators, so Task (b) stays explicit `if (!r.IsSuccessful)` branching.
4. **Allocation & AOT/Unity notes**:
   - Measured: **`a/ok = 312 B`** (tied for lowest among Result libraries, only `+80 B` over Baseline!), `a/invalid = 728 B`, **`c/present = 0 B`**, **`c/missing = 0 B`**.
   - **CRITICAL Unity TFM blocker**: `DotNext 6.16.0` ships **`lib/net10.0/DotNext.dll` ONLY** (`787.4 KB`, `Expr=True`, `Emit=False`). It dropped `.NET Standard 2.0/2.1` long ago (targeting only current .NET STS/LTS), making modern DotNext **impossible to use on Unity 6 (`.NET Standard 2.1`)** and usable only if Unity 7 CoreCLR targets `.NET 10+`.
5. **User praise & complaints**:
   - **Praised**: High-performance, systems-level .NET engineering (`readonly struct`, `ref` returns `ValueRef`, `IResultMonad`/`IOptionMonad`, zero-allocation `Optional<T>` and enum `Result<T, TError>`).
   - **Complaints**:
     - `default(Result<T>)` uninitialized-struct semantics edge cases ([dotnet/dotNext#266: "Default-initialization of `Result` struct type not handled"](https://github.com/dotnet/dotNext/issues/266), accessed `2026-12-08`).
     - Narrow `where TError : struct, Enum` constraint cannot carry typed error payloads (requiring an `Exception` wrapper class in `DotNext/Tasks.cs`); community discussions also ask about adopting .NET 11 discriminated unions ([dotnet/dotNext Discussion #288: "Plans for DU and Option/Result"](https://github.com/dotnet/dotNext/discussions/288), accessed `2026-12-08`).
     - Aggressive TFM drop (latest major requires latest .NET runtime; no `netstandard2.x`).

---

### 2.8 `Optional` (`nlkl/Optional` `4.0.0`)

1. **Adoption signals**:
   - Repo: [https://github.com/nlkl/Optional](https://github.com/nlkl/Optional) — **916 stars**, MIT license (accessed `2026-12-08`).
   - Latest stable: `4.0.0` (`2018-02-01`); latest pre-release: `5.0.0-alpha` (`2019-02-05`) — **effectively unmaintained for 7+ years**.
   - NuGet: `Optional` — **21,213,314** total downloads (reflecting long historical adoption; accessed `2026-12-08`).
2. **Model & core types**:
   - `struct Option<T>` and `struct Option<T, TException>` ("exceptional option" — despite the parameter name `TException`, it has **no type constraint**, so it works as a general `Result<T, E>`!).
   - Clean functional API: `Map`, `FlatMap`, `Filter`, `NotNull`, `SomeNotNull`, `Match`, `ValueOr`, `WithException` / `WithoutException`, `Optional.Collections.GetValueOrNone`, plus opt-in `Optional.Unsafe`.
   - **No built-in async combinators**, no `Try` helper, no multi-error accumulation, no `readonly struct` (predates C# 7.2 / NRTs — nullable reference type annotations are absent!).
3. **Ergonomics across the 3 tasks** (`OptionalNlkl/Tasks.cs`, 113 LOC):
   - **Strengths**: Very clean sync `FlatMap` + `Match` chain in Task (a) and super readable Task (c) (`settings.GetValueOrNone("volume").FlatMap(ParseFloat).ValueOr(Settings.DefaultVolume)`).
   - **Friction**:
     - **No built-in async `FlatMapAsync`**: Task (b) must unwrap `Task<Option<...>>` by nesting an `async` lambda inside `login.Match(some: async session => ..., none: error => Task.FromResult(...))` (or using `Optional.Unsafe`), which is clunky and verbose.
     - No nullable reference annotations (built in 2018 for `netstandard1.0`/`2.0`), no `readonly struct` defensive-copy avoidance.
     - No validation accumulation helper (must accumulate manually in plain C#).
4. **Allocation & AOT/Unity notes**:
   - Measured: **`a/ok = 320 B`**, **`a/invalid = 528 B`** (second-lowest among full Result libraries!), **`c/present = 24 B`**, **`c/missing = 24 B`**.
   - **Micro-diagnosis surprise**: Why did struct `Option<T>` allocate `24 B` on Task (c)? Our diagnostic isolated it to **`Optional.Collections.GetValueOrNone` (`24 B` alone)**, because `GetValueOrNone` is declared on `IEnumerable<KeyValuePair<TKey, TValue>>` rather than `IReadOnlyDictionary<TKey, TValue>`! Replacing `GetValueOrNone` with `TryGetValue` + `Option.Some/None` + `.FlatMap(ParseFloat).ValueOr(...)` drops Task (c) to **`0 B`**.
   - Binary: `33.5 KB` (`netstandard1.0` / `netstandard2.0`), zero `Reflection.Emit` or `Expressions` — AOT-safe, though missing NRT annotations and `readonly struct` modifier.
5. **User praise & complaints**:
   - **Praised**: Tiny, clean, zero-dependency, intuitive API that popularized `Option<T, TError>` in C# before newer libraries existed.
   - **Complaints**:
     - No NuGet release since `4.0.0` (`2018-02-01`) / `5.0.0-alpha` (`2019-02-05`); long-standing requests for async `Map`/`Bind` remain unmerged ([nlkl/Optional#44: "Async map & bind"](https://github.com/nlkl/Optional/issues/44), opened 2017, 23 comments; [#3: "Implement async option in Optional.Async"](https://github.com/nlkl/Optional/issues/3), 18 comments; [PR #62](https://github.com/nlkl/Optional/pull/62), accessed `2026-12-08`).

---

### 2.9 `Dunet` (`1.16.2`) & Other Source-Generated Unions / Exhaustiveness Analyzers

#### A. `Dunet` (`1.16.2`)
1. **Adoption signals**:
   - Repo: [https://github.com/domn1995/dunet](https://github.com/domn1995/dunet) — **887 stars**, MIT license; latest `v1.16.2` (`2026-04-25`); NuGet `Dunet` — **1,259,188** total downloads (accessed `2026-12-08`).
2. **Model & core types**:
   - Incremental Roslyn source generator for `[Union] public partial record ...` with nested `public partial record` variants.
   - Generates `Match`, `MatchAsync` (on `Task<TUnion>`), `Unwrap*`, implicit conversions for single-property variants (opt-out via `[Union(EnableImplicitConversions = false)]`), AND ships a **Roslyn `DiagnosticSuppressor` for `CS8509`**!
   - **Empirical CS8509 suppressor verification** (tested on `.NET 10.0.11`, `Dunet 1.16.2` in Release):
     - A `switch` expression covering all variants of `[Union] partial record Color` (`Red`, `Green`, `Blue`) with **no `_ =>` discard arm** compiles with **0 warnings** (Dunet's suppressor silences `CS8509`).
     - Deleting the `Color.Blue` arm immediately surfaces **`warning CS8509`**: *"The switch expression does not handle all possible values of its input type (it is not exhaustive)."*
     - **Important caveat for NOPE 2.0**: Because this relies on `CS8509` suppression, adding a `_ =>` wildcard still defeats exhaustiveness silently, and Unity's Roslyn analyzer host version must support `DiagnosticSuppressor` cleanly.
3. **Ergonomics across the 3 tasks** (`Dunet/Tasks.cs`, 108 LOC):
   - **Strengths**: Idiomatic C# pattern matching (`LoadError.ServerError(var status) => ...`) with genuine exhaustiveness checking and zero discard arms; `MatchAsync` handles `Task<LoadResult>` smoothly.
   - **Friction**:
     - Implicit conversions are a subtle hazard when a variant wraps a primitive (`ServerError(int Status)` generates `implicit operator LoadError(int)`, allowing `LoadError e = 404;` unless `EnableImplicitConversions = false` is set!).
     - No `Bind`/`Map` combinators (unions are pure data; control flow stays manual `try`/`catch` and early `return`).
4. **Allocation & AOT/Unity notes**:
   - Measured: `a/ok = 328 B`, `a/invalid = 536 B`, **`c/present = 24 B`**, **`c/missing = 24 B`**.
   - **Why `24 B` on Task (c)**: Every `[Union]` is an `abstract partial record` (`class`), so *every* variant (`Option<float>.Some(0.5f)` and `new Option<float>.None()`) allocates a 24-byte heap object!
   - Runtime DLL is tiny (`11.5 KB`, `netstandard2.0`, no Emit/Expressions), making generated code AOT-safe, though Unity's Roslyn version sensitivity matters (see [domn1995/dunet#305](https://github.com/domn1995/dunet/issues/305), accessed `2026-12-08`).
5. **User praise & complaints**:
   - **Praised**: Cleanest F#-like syntax in C# today; `CS8509` suppressor ([domn1995/dunet#27](https://github.com/domn1995/dunet/issues/27)) gives real native `switch` exhaustiveness without `Match` lambda overhead.
   - **Complaints**:
     - **No `record struct` / value-type union support** — #1 most-requested open issue ([domn1995/dunet#101: "Record struct union support"](https://github.com/domn1995/dunet/issues/101), +14 reactions, open since 2023, accessed `2026-12-08`).
     - Roslyn compiler version coupling ([#305](https://github.com/domn1995/dunet/issues/305)) and occasional IDE source-generator caching hiccups.

#### B. Other Source-Generated Unions & Exhaustiveness Tools
- **`OneOf.SourceGenerator`** (`3.0.271`, 9.34M downloads): Covered in §2.3 — generates named `OneOfBase` subclasses (heap-allocated `class`es only; crashes in global namespace with `CS8785`).
- **`RhoMicro.CodeAnalysis.UnionsGenerator` -> `RhoMicro.CodeAnalysis.Janus`**:
  - Repo: [https://github.com/SleepWellPupper/RhoMicro.CodeAnalysis](https://github.com/SleepWellPupper/RhoMicro.CodeAnalysis) (**29 stars**, accessed `2026-12-08`).
  - `RhoMicro.CodeAnalysis.UnionsGenerator` (85 versions, last `22.0.3`) is now **unlisted on NuGet** and superseded by **`RhoMicro.CodeAnalysis.Janus`** (`24.1.9`, published `2026-06-30`, **4,512** total downloads).
  - **Key design insight for NOPE 2.0**: Unlike Dunet (class records only), Janus/UnionsGenerator supports **`struct` unions** using `[UnionType<T0, T1>]` attributes and generates compact tagged-union storage (`[StructLayout]` / overlapping value/reference slots where safe) plus `Is*`/`As*`/`Match`/JSON converters — proving value-type generated unions work in C#, though its attribute syntax is noisier than Dunet's nested records and adoption remains niche.
- **`ExhaustiveMatching.Analyzer`** (`0.5.0`, published `2020-05-26`, **1,246,049** downloads):
  - Repo: [https://github.com/WalkerCodeRanger/ExhaustiveMatching](https://github.com/WalkerCodeRanger/ExhaustiveMatching) (**86 stars**, BSD-3-Clause, last push `2023-11-19`, accessed `2026-12-08`).
  - Uses `[Closed(typeof(SubA), typeof(SubB))]` on abstract classes/interfaces plus `default: throw ExhaustiveMatch.Failed(x);` to emit analyzer errors (`EM0001`/`EM0101`) when a `switch` omits a subtype or enum member.
  - Shows an alternative exhaustiveness strategy to Dunet's `CS8509` suppressor: an explicit Roslyn analyzer rule (which can flag missing cases even on `switch` statements and enums!), though the package itself has been stagnant since 2020.
- **Other struct/union generators**:
  - **`N.SourceGenerators.UnionTypes`** ([Ne4to/N.SourceGenerators.UnionTypes](https://github.com/Ne4to/N.SourceGenerators.UnionTypes), 11 stars, MIT, `0.28.2` `2026-02-12`, **153,567** NuGet downloads): generates struct/class unions via `[UnionType(typeof(...))]` attributes with `Match`, `Switch`, `TryPick*`, and JSON support.
  - **`NoahStolk.UnionStruct`** (`0.5.0`, 9,619 downloads) & **`UnionTypeGenerator`** ([martinothamar/UnionTypeGenerator](https://github.com/martinothamar/UnionTypeGenerator), `0.1.5-preview`, 534 downloads): small experimental generators exploring zero-allocation struct unions.

---

### 2.10 `ValueOf` / `StronglyTypedId` / `Vogen` — Evolution of the C# Value-Object Generator Pattern

These three libraries form a textbook **three-generation evolution** in .NET library design — highly instructive for how NOPE 2.0 should design any Roslyn source generator / analyzer layer:

| Generation | Library | Mechanism | Storage | Validation & Errors | Analyzers | NuGet Downloads | Stars | Status (`2026-12-08`) |
|---|---|---|---|---|---|---:|---:|---|
| **Gen 1: Runtime Base Class** | **ValueOf** (`2.0.31`) | `class PlayerId : ValueOf<int, PlayerId>` + `Expression.New` factory | **`class`** (always heap-allocated) | `Validate()` override (throws!) | None | 3,698,205 | 946 | Dormant (`2022-03-04`) |
| **Gen 2: Template Source Generator** | **StronglyTypedId** (`0.2.1` / `1.0.0-beta08`) | `[StronglyTypedId]` incremental SG + customizable templates | `readonly partial struct` | IDs only (minimal validation) | Minimal | 9,489,574 | 1,756 | Beta-stalled (`2024-04-25`) |
| **Gen 3: Validation + Analyzer SG** | **Vogen** (`8.0.7` / `9.0.0-beta.2`) | `[ValueObject<T>]` incremental SG + 40+ Roslyn analyzers | `readonly partial struct` (or `class`/`record struct`) | `Validate()` + **`TryFrom` (`ValueObjectOrError<T>`)** | Extensive (blocks `default`/`new()`) | 9,109,804 | 1,520 | Very active (`2026-07-21`) |

1. **Gen 1 — `ValueOf`** ([mcintyre321/ValueOf](https://github.com/mcintyre321/ValueOf), 946 stars, MIT, `2.0.31` `2022-03-04`):
   - Pre-source-generator cleverness using CRTP (`ValueOf<TValue, TThis>`) and a compiled `Expression.New` factory.
   - **Fatal flaws**: Forces `class` heap allocation; requires a `public` parameterless constructor (allowing invalid instances via `new CustomerId()` — [mcintyre321/ValueOf#13](https://github.com/mcintyre321/ValueOf/issues/13), accessed `2026-12-08`); expression-tree compilation (`Expression.Compile`) is slow/broken on strict AOT/IL2CPP; largely obsoleted by C# `record`s ([#18](https://github.com/mcintyre321/ValueOf/issues/18)) and source generators.
2. **Gen 2 — `StronglyTypedId`** ([andrewlock/StronglyTypedId](https://github.com/andrewlock/StronglyTypedId), 1,756 stars, MIT, `0.2.1` `2020-05-17`, `1.0.0-beta08` `2024-04-25`):
   - Popularized Roslyn-generated zero-allocation `readonly partial struct` IDs ([Andrew Lock's StronglyTypedId series](https://andrewlock.net/series/using-strongly-typed-entity-ids-to-avoid-primitive-obsession/), accessed `2026-12-08`), migrating to `IIncrementalGenerator` in v1 betas.
   - **Lessons**: Template-based extensibility solved EF Core / System.Text.Json / `IParsable<T>` integration, but scope stayed locked to IDs, clean-architecture converter placement caused friction ([#111](https://github.com/andrewlock/StronglyTypedId/issues/111), [#61](https://github.com/andrewlock/StronglyTypedId/issues/61)), and v1.0 has remained in beta since April 2024 ([#115: "Plans for v1.0 Release"](https://github.com/andrewlock/StronglyTypedId/issues/115), accessed `2026-12-08`).
3. **Gen 3 — `Vogen`** ([SteveDunn/Vogen](https://github.com/SteveDunn/Vogen), 1,520 stars, Apache-2.0, `8.0.7` `2026-07-21`, `9.0.0-beta.2` `2026-07-21`; [docs](https://stevedunn.github.io/Vogen/), accessed `2026-12-08`):
   - **Why Gen 3 won**: Combines zero-allocation `readonly partial struct` generation with **compile-time Roslyn analyzers** that forbid `default(PlayerName)` and `new PlayerName()` (solving the #1 C# `struct` safety hole!), auto-generates JSON/EF/Dapper/`IParsable` converters, supports `[Instance("Default", ...)]` well-known values, AND evolved from throwing-only `From(...)` to non-throwing **`TryFrom(...)` returning `ValueObjectOrError<T>`** (and `TryFrom(raw, out var vo)`).
   - **Ergonomics across the 3 tasks** (`Vogen/Tasks.cs`, 79 LOC):
     - Validation rules live inside `PlayerName`, `Level`, and `Volume` themselves (`PlayerName.TryFrom`, `Level.TryFrom`, `Volume.TryFrom` + `Volume.Default`).
     - Not a Result/control-flow library: I/O error handling in Task (a) and all of Task (b) remain plain Baseline `try`/`catch`.
   - **Allocation & AOT/Unity notes**:
     - Measured: **`a/ok = 320 B`**, `a/invalid = 552 B`, **`c/present = 0 B`**, **`c/missing = 0 B`**.
     - Runtime DLL `Vogen.SharedTypes.dll` is `20.0 KB` (`netstandard2.0` + `net10.0`, zero Emit/Expressions). Generated structs are zero-allocation on hot paths.
     - Known AOT issue is confined to EF Core compiled models ([SteveDunn/Vogen#781](https://github.com/SteveDunn/Vogen/issues/781), accessed `2026-12-08`); users also ask for union support ([#984](https://github.com/SteveDunn/Vogen/issues/984)) and clean-architecture DB converter placement ([#737](https://github.com/SteveDunn/Vogen/issues/737)).
   - **Takeaway for NOPE 2.0**: Vogen proves that **Roslyn analyzers preventing invalid `default(T)` struct states** + **zero-allocation `TryFrom`/`Result` patterns** are the gold standard for modern C# value-type libraries.

---

### 2.11 `UniTask` (`2.5.11` — `SuppressCancellationThrow` / `(bool, T)` Patterns)

1. **Adoption signals**:
   - Repo: [https://github.com/Cysharp/UniTask](https://github.com/Cysharp/UniTask) — **11,337 stars** (highest GitHub stars in this entire survey!), MIT license (accessed `2026-12-08`).
   - Latest release: `2.5.11` (`2026-05-19`).
   - NuGet: `UniTask` — **1,147,600** downloads (primarily distributed via UPM Git URL & `.unitypackage` across the Unity ecosystem; official Chinese docs at [README_CN.md](https://github.com/Cysharp/UniTask/blob/master/README_CN.md), architecture post by Yoshifumi Kawai / neuecc at [UniTask v2 blog](https://medium.com/@neuecc/unitask-v2-zero-allocation-async-await-for-unity-with-asynchronous-linq-1aa9c96aa7dd), accessed `2026-12-08`).
2. **Model & core types**:
   - `readonly struct UniTask` and `readonly struct UniTask<T>` backed by pooled `IUniTaskSource` / `IUniTaskSource<T>` + custom `AsyncUniTaskMethodBuilder` running on Unity's `PlayerLoop` (no `ThreadPool`, works on WebGL/WASM).
   - **Not a Result or Option library**: Uses exceptions for error propagation (`UniTaskScheduler.UnobservedTaskException`, silently ignoring `OperationCanceledException`).
   - **Signature non-throwing cancellation idiom**: `SuppressCancellationThrow()`:
     - On `UniTask`: returns `UniTask<bool>` (`bool isCanceled`).
     - On `UniTask<T>`: returns `UniTask<(bool IsCanceled, T Result)>`.
     - Explicit README caveat: *"Only suppress throws if you call directly into the most source method. Otherwise, the return value will be converted, but the entire pipeline will not suppress throws."*
3. **Ergonomics across the 3 tasks** (`UniTaskPlain/Tasks.cs`, 66 LOC):
   - **Strengths**:
     - Task (b) demonstrates `var (isCanceled, value) = await ...SuppressCancellationThrow(); if (isCanceled) return Ui.Canceled;` — clean, explicit, and returns `"Canceled"` without throwing `OperationCanceledException` to the caller (`b/cancel: the task returned the value "Canceled"`).
     - `async UniTask<string>` can `await` standard BCL `Task<T>` directly without `.AsUniTask()`.
   - **Friction**:
     - **Non-Unity `SynchronizationContext` footgun**: Calling `task.AsUniTask()` with default arguments (`useCurrentSynchronizationContext: true`) throws `InvalidOperationException: The current SynchronizationContext may not be used as a TaskScheduler` in console/test apps where `SynchronizationContext.Current == null`; callers must pass `AsUniTask(useCurrentSynchronizationContext: false)`.
     - **Thread-switch footgun with `AsUniTask(false)`**: Bridging an already-completed `Task<T>` via `.AsUniTask(useCurrentSynchronizationContext: false)` dispatches continuation via `TaskScheduler.Default` (observed empirically when measuring thread-local allocations on Task (a) before switching to direct `await FakeNet.GetStringAsync(...)`).
     - **Repetitive `if (isCanceled) return ...;` boilerplate** at every single `await` step in multi-step flows (3 separate `SuppressCancellationThrow()` checks in Task (b) — exactly the boilerplate a Result/UniTask integration like NOPE aims to compose!).
     - No `Result<T, E>` or `Option<T>` type — Tasks (a) and (c) stay identical to Baseline.
4. **Allocation & AOT/Unity notes**:
   - Measured: **`a/ok = 232 B`**, **`a/invalid = 416 B`**, **`c/present = 0 B`**, **`c/missing = 0 B`** — **identical to Baseline** even with `.AsTask()` at the Runner boundary (and inside Unity without `.AsTask()`, `UniTask<T>` eliminates even the `Task<T>` wrapper via pooled `IUniTaskSource`).
   - Binary: `991.0 KB`, targets `netstandard2.0` / `netstandard2.1` / `net6.0` / `net7.0`, zero `Reflection.Emit` or `Expressions` — built specifically for Unity IL2CPP / WebGL / mobile AOT.
5. **User praise & complaints**:
   - **Praised**: De facto standard async runtime for Unity; zero-allocation PlayerLoop coroutines replacement; `SuppressCancellationThrow()` widely praised in Japanese/Chinese/Korean/English Unity articles for avoiding `OperationCanceledException` overhead and `try/catch` clutter on UI skip/cancel paths ([Qiita UniTask cancellation guide](https://qiita.com/IShix/items/dcf86cb5ca1b587a88ad), 18 likes, accessed `2026-12-08`).
   - **Complaints / pitfalls**:
     - **Recent pool-leak bug in `SuppressCancellationThrow()`**: [Cysharp/UniTask#742](https://github.com/Cysharp/UniTask/issues/742) (open, `2026-11-03`): *"SuppressCancellationThrow() skips GetResult() on Succeeded/Canceled paths, leaking pooled IUniTaskSource"*!
     - `SuppressCancellationThrow` doesn't propagate automatically up multi-layer pipelines (must be applied at the leaf source and re-checked at every layer), and had third-party plugin edge cases ([Cysharp/UniTask#618](https://github.com/Cysharp/UniTask/issues/618), accessed `2026-12-08`).
     - Community questions on UniTask's long-term status vs Unity 6's built-in `Awaitable` ([Cysharp/UniTask Discussion #697: "The current status of UniTask?"](https://github.com/Cysharp/UniTask/discussions/697), +7 upvotes, accessed `2026-12-08`).
     - Single-await-only (`ValueTask`-like) footgun if callers forget `.Preserve()`.

---

### 2.12 `R3`'s `Result` Type (`1.3.1`)

1. **Adoption signals**:
   - Repo: [https://github.com/Cysharp/R3](https://github.com/Cysharp/R3) — **4,059 stars**, MIT license (accessed `2026-12-08`).
   - Latest release: `1.3.1` (`2026-05-19`).
   - NuGet: `R3` — **4,994,223** downloads (plus heavy Unity UPM/NuGetForUnity adoption; architecture post by neuecc at [R3 Medium announcement](https://neuecc.medium.com/r3-a-new-modern-reimplementation-of-reactive-extensions-for-c-cf29abcc5826), accessed `2026-12-08`).
2. **Model & core types (`R3.Result` specifically)**:
   - `R3.Result` is a **non-generic, exception-backed `readonly struct Result`** with only two states: `Result.Success` (`Exception == null`) and `Result.Failure(Exception exception)`.
   - Its complete public surface is: `Success`, `Failure(Exception)`, `Exception`, `IsSuccess`, `IsFailure`, `TryThrow()`, `ToString()`.
   - **Why it exists**: R3 redesigned Rx's `IObserver<T>` into `Observer<T>` with `OnNext(T)`, `OnErrorResume(Exception)` (does *not* unsubscribe!), and `OnCompleted(Result result)` — consolidating classic Rx's `OnError | OnCompleted` terminal contract into one method.
   - **What it explicitly is NOT**: It is **NOT a `Result<T, E>` value carrier**, carries no success value `T`, accepts only `System.Exception` (not custom error structs/enums/unions), has zero `Map`/`Bind`/`Match` combinators, and R3's own README states: *"Single asynchronous operations should be entirely left to async/await."*
3. **Ergonomics across the 3 tasks** (`R3/Tasks.cs`, 87 LOC):
   - **What we observed honestly**:
     - Because `R3.Result` has no `T` payload, Tasks (a) and (b) must return tuples `(Profile? Value, Result Status)` and `(int Gold, Result Status)` — losing type-level enforcement that `Value` is non-null only when `Status.IsSuccess`.
     - Because `Result.Failure` only accepts `System.Exception`, non-exception domain failures (`InvalidProfileException`, `InventoryFullException`) must inherit from `Exception` (even when constructed as plain objects without throwing).
     - Task (c): R3 has no `Option<T>` type and `R3.Result` carries no value, so Task (c) falls back to plain Baseline `TryGetValue`.
4. **Allocation & AOT/Unity notes**:
   - Measured: **`a/ok = 312 B`**, `a/invalid = 624 B`, **`c/present = 0 B`**, **`c/missing = 0 B`**.
   - `R3.Result` itself is a 1-pointer `readonly struct` (`8 B`, zero allocation on `Result.Success`), so `a/ok` adds only `+80 B` over Baseline (the async tuple wrapper). However, any non-cached failure requires allocating an `Exception` subclass (`a/invalid = 624 B`).
   - Binary: `587.5 KB`, targets `netstandard2.0` / `netstandard2.1` / `net6.0` / `net8.0`, zero `Reflection.Emit` (`Expr=True` only for `Observable.EveryValueChanged`) — engineered specifically for Unity/IL2CPP/AOT.
5. **User praise & complaints**:
   - **Praised**: Massive performance/allocation leap over `dotnet/reactive` and `UniRx`; `OnErrorResume` + `OnCompleted(Result)` cleanly fixes classic Rx's fragile auto-unsubscription on error; strong Japanese Unity ecosystem coverage ([toRisouP Qiita R3 Intro](https://qiita.com/toRisouP/items/eae3e71c55e8ea4fd09e), 27 likes; [toRisouP Qiita R3 Operators Summary](https://qiita.com/toRisouP/items/3d045aa248824571b809), 50 likes, accessed `2026-12-08`).
   - **Complaints**:
     - Unity installation friction requiring `NuGetForUnity` instead of standalone `.unitypackage` ([Cysharp/R3#264](https://github.com/Cysharp/R3/issues/264), accessed `2026-12-08`).
     - Migration surprises from `UniRx` (`Repeat` removed, `OnError` -> `OnErrorResume` behavioral change: [Qiita migration note](https://qiita.com/harashima318/items/ba418dda24e13656286c), accessed `2026-12-08`).
     - **Important naming takeaway for NOPE 2.0**: Because R3 is becoming ubiquitous in Unity projects and defines `R3.Result`, any Unity Result library that also uses the unqualified name `Result` in a global/common namespace will collide (`CS0104: ambiguous reference between R3.Result and ...`) unless cleanly namespaced or differentiated!

---

## 3. Synthesis & Key Design Takeaways for NOPE 2.0

1. **The allocation cliff is structural, not incidental**:
   - `struct` containers with flat control flow (`Baseline`, `UniTaskPlain`, `DotNext`, `Optional`, `Vogen`) stay in **`232–328 B`** on Task (a) and **`0 B`** on Task (c).
   - Every design shortcut that hides a heap allocation shows up immediately in microbenchmarks:
     - `class Result<T>` (`Ardalis.Result` `64 B`, `FluentResults` `208 B` on Task (c) due to `List<IReason>` + LINQ `OfType<IError>()`).
     - `class` generated unions (`Dunet` `24 B`, `OneOfBase` `+208 B`).
     - `List<Error>` inside a struct (`ErrorOr` `0 B` success -> **`88 B`** even for a single static `Error`!).
     - Chained `Task<Result<T, E>>` extension methods (`CFE` fluent **`1,000 B`** = 4.3× Baseline, vs **`320 B`** when using CFE's own imperative `TryGetValue` style).
     - Cold free-monad / HKT class hierarchies (`LanguageExt` v4 `3,112 B`, v5 **`14,863 B / 28,725 B`** = 64–69× Baseline).
   - **Implication for NOPE 2.0**: Keep `Result<T, E>` / `Maybe<T>` as **`readonly struct`s**, keep error storage single-value by default (no mandatory `List<Error>` allocation on single-error failure!), avoid per-step `Task` state-machine proliferation when integrating with `UniTask` / `Awaitable` / `ValueTask`, and make sure dictionary/collection helpers target `IReadOnlyDictionary<K, V>` directly (avoiding `Optional.Collections`'s 24 B `IEnumerable` trap!).

2. **Cancellation semantics are a sharp fault line**:
   - Generic `Result.Try` helpers (like CFE's) silently catch `OperationCanceledException` unless the user manually rethrows via `ExceptionDispatchInfo`.
   - `LanguageExt` v5 silently turns cancellation into an `Expected` `Errors.Cancelled` value, breaking `catch (OperationCanceledException)` callers at boundaries.
   - `UniTask`'s `SuppressCancellationThrow()` avoids throwing `OperationCanceledException`, returning `(bool IsCanceled, T Result)`, but forces repetitive `if (isCanceled)` checks at every `await` (and had a subtle pool-leak bug in `UniTask#742`).
   - **Implication for NOPE 2.0**: Explicitly design cancellation policy — `Try` boundaries must **never** swallow `OperationCanceledException` silently, and UniTask/`Awaitable` integrations should make cancellation propagation vs explicit cancellation-as-result unambiguous and leak-free.

3. **Unity 6 (`netstandard2.1` + IL2CPP) vs Unity 7 (`CoreCLR` / `.NET 10`) compatibility**:
   - Two major modern .NET libraries (**LanguageExt v5** and **DotNext 6.x**) already ship **`net10.0`-only** binaries and cannot run on Unity 6 at all; **LanguageExt** v4 & v5 also ship 5–6.75 MB DLLs referencing `System.Reflection.Emit`.
   - Libraries targeting `netstandard2.0`/`netstandard2.1` with zero `Reflection.Emit` / `Expressions` (`CFE`, `OneOf`, `ErrorOr`, `FluentResults`, `Ardalis.Result`, `Dunet`, `Vogen`, `UniTask`, `R3`) stay AOT/IL2CPP-compatible across both Unity 6 and Unity 7.

4. **Source generators & Roslyn analyzers are now table stakes — with concrete pitfalls**:
   - **Vogen** demonstrates the highest-leverage analyzer role for `struct` Result/Maybe types: **forbidding uninitialized `default(Result<T, E>)`** (the exact footgun reported in `dotnet/dotNext#266`).
   - **Dunet** demonstrates that a `CS8509` `DiagnosticSuppressor` makes native C# `switch` expressions feel genuinely exhaustive, while `OneOf#177` and `Dunet#101` prove users strongly want **`struct` unions** (not heap `class`es).
   - **Namespace collision watch**: `R3.Result` (`using R3;`), `Ardalis.Result`, `FluentResults.Result`, `DotNext.Result`, and `CSharpFunctionalExtensions.Result` all claim the name `Result`; Unity projects heavily adopting `R3` will immediately hit `CS0104` if NOPE 2.0 places an unqualified `Result` in a globally imported namespace without care.
