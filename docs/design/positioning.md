# Positioning: measurable reasons to choose NOPE over CSharpFunctionalExtensions

| | |
|---|---|
| Issue | #45 (part of the roadmap epic #40) |
| Date | 2026-12-08 |
| Measured | NOPE 1.4.1 (commit `04779a1`) against CSharpFunctionalExtensions 3.7.0 (CFE below). `develop` at `9f02fe1` differs from `04779a1` in `using` lines, whitespace, XML comments and one redundant initialiser only |
| Evidence | [`experiments/positioning/`](experiments/positioning/README.md): code, scripts and raw reports for every number in this document |

Contents: [1 Summary](#1-summary) · [2 Situation](#2-the-situation-verified-at-the-source) ·
[3 Competitive matrix](#3-competitive-matrix) · [4 Experiments](#4-experiments) ·
[5 Value proposition](#5-value-proposition-for-the-readme) ·
[6 Differentiators](#6-differentiators-ranked-by-user-value-against-cost) ·
[7 Feature-parity policy](#7-feature-parity-policy) · [8 Benchmark plan](#8-head-to-head-benchmark-plan) ·
[9 Migration](#9-migrating-from-csharpfunctionalextensions) ·
[10 Roadmap impact](#10-what-this-changes-for-the-roadmap-41) · [11 Sources](#11-sources)

## 1. Summary

The concern behind #45 is that Unity 7 makes CFE easy to use and leaves NOPE without a reason to exist.
The sources and the measurements give a different picture:

1. **CFE is already one command away** in Unity 2022.3 and Unity 6 (OpenUPM, through UnityNuGet). Unity 7
   does not change that. What Unity 7 does change is written into its NuGet policy: a NuGet package may not
   use Unity APIs, and a UPM package may not import a NuGet package. CFE can never become Unity-aware, and
   no Unity package can depend on it. NOPE can do both (section 2.3).
2. **Unity 7's CoreCLR player is desktop only.** iOS, Android, consoles and WebGL stay on IL2CPP with the
   Boehm collector "for the foreseeable future". Those are the runtimes where the measured gap between the
   two libraries is largest (section 4).
3. **On those runtimes NOPE wins today, by numbers a README can quote.** In an IL2CPP player an async flow
   whose steps complete synchronously costs 95 ns and 0 B with NOPE on UniTask and 2,370 ns and 708 B with
   CFE on `Task`. With real suspensions it is 478 ns and 0 B against 1,487 ns and 2,658 B. A pipeline with
   a plain `struct` error costs 32 ns and 0 B against 395 ns and 404 B. CFE's `Result` extensions throw on
   first use in a Mono player with managed stripping. At IL2CPP's default stripping level NOPE adds
   2.0 MB to the binary and CFE 4.9 MB.
4. **NOPE does not win everywhere, and the README must stop implying it.** With capturing lambdas, the
   style of the README's own examples, NOPE allocates as much as CFE (486 against 514 B per pipeline on
   IL2CPP). On CoreCLR the speed gap is a few nanoseconds. CFE prints `Success(42)` where NOPE prints a
   type name. CFE has five times the API (section 4.8).
5. **Two additive changes turn the weakest point into the strongest claim.** State-passing overloads make
   pipelines with context allocation-free on every runtime (IL2CPP: 106 ns and 486 B become 28 ns and 0 B);
   CFE 3.7.0 has such overloads for six method families and none for `Bind`, `Ensure`, `Tap` or `Match`.
   A synchronous fast path cuts the async overhead by a third on IL2CPP. Neither is a breaking change.

**Positioning in one sentence:** NOPE is the `Result` / `Maybe` library for the runtimes Unity games ship
on: no garbage, async that stays on the main thread, no configuration in stripped builds, and numbers
measured in players instead of on a server JIT.

### Verdict on each thesis

| Thesis | Verdict | Deciding measurement | Section |
|---|---|---|---|
| UniTask / `Awaitable`-native async beats `Task` / `ValueTask` | **Proven on Mono and IL2CPP** for time and allocation; on CoreCLR for allocation only. The `Awaitable` half is unmeasured: it does not compile (#46, #55) | IL2CPP 95 ns / 0 B against 2,370 ns / 708 B; .NET 9 67.8 ns / 0 B against 65.7 ns / 484 B | 4.5 |
| Synchronous fast paths for async operators | **Proven** when steps complete synchronously; a small cost when they suspend, so it ships behind a gate | Minus 34 % on IL2CPP, minus 32 % on the Mono player; plus 1 % and plus 5 % with suspensions | 4.5 |
| Delegate-free struct-functor overloads, "inline everywhere" | **Rejected** as a general API | IL2CPP 28.8 ns against 27.9 ns with a cached delegate; Mono player 75.5 against 71.0 ns. Only a JIT with inlining gains (.NET 9: 4.5 ns against 6.5 to 11.7 ns for delegates) | 4.3, 6.3 |
| Burst compatibility | **Narrowed**: the types compile under Burst today, the operators cannot without struct functors | Burst 1.8.30: construct, branch, `TryGetValue` compile; `Map(Func)` is `BC1016` | 4.7 |
| IL2CPP speed | **Proven** | 2.0 times faster in the mixed case, 3.6 times on the failure path, 12 times with a plain `struct` error | 4.3, 4.4 |
| IL2CPP code size | **Proven at the default stripping level, rejected at High** | Minimal: plus 2.0 MB against plus 4.9 MB. High: plus 299 kB against plus 266 kB | 4.6 |
| Fewer allocations per pipeline | **Split.** Equal with capturing lambdas; NOPE 0 B and CFE 27 to 478 B with non-capturing lambdas and value-type errors on Mono and IL2CPP. State-passing overloads would settle it | IL2CPP: 486 against 514 B with closures; 0 B with the prototype | 4.4 |
| Unity semantics: destroyed-object-aware `Maybe`, serialisable optional | **An opening, not yet an advantage.** Both libraries are wrong today; only a UPM package is allowed to fix it | `Maybe<GameObject>.From(destroyed).HasValue` is `true` for both on three player runtimes | 4.7 |
| Ecosystem adapters (R3, VContainer, MessagePipe, MemoryPack) | **Unproven.** Nothing to measure yet and no recorded demand; R3 first because its `Result` and `Unit` collide with NOPE's names | n/a | 6.1 |
| Analyzers | **Plausible, not measured.** CFE has no official analyzer; the unofficial one has one rule family and no commit since 2024-07 | n/a | 2.1, 6.1 |
| Debugging experience | **Rejected: NOPE is behind** | `Debug.Log(result)` prints the type name | 6.2 |
| Not in the task: stripping robustness | **New finding for NOPE** | CFE: `TypeInitializationException` on the first `Result` extension call in a Mono player with stripping level Minimal or High; NOPE runs in all of them | 4.6 |
| Not in the task: thread affinity | **New finding for NOPE** | CFE's default resumed off the main thread in 20 of 20 runs; NOPE in 0 of 20 | 4.5 |

## 2. The situation, verified at the source

Checked on 2026-12-08. Links and versions are listed in [section 11](#11-sources).

### 2.1 CSharpFunctionalExtensions today

- **Version 3.7.0**, released 2026-03-02 (3.6.0: 2025-04-06). MIT, 2,830 stars, 41.6 M NuGet downloads.
  Target frameworks: `netstandard2.0`, `net6.0`, `net8.0`.
- **Size**: 341 source files, 24.4 k lines, about 1,779 public static method declarations. NOPE 1.4.1 has 339.
  The difference is mostly multiplication: CFE has four result types (`Result`, `Result<T>`, `Result<T,E>`,
  `UnitResult<E>`) times seven shapes per operator (sync, three `Task` shapes, three `ValueTask` shapes).
- **Types**: all four result types and `Maybe<T>` are `readonly struct`, like NOPE.
- **Guards in the constructor**: every `Result<T,E>` construction runs `ResultCommonLogic.ErrorStateGuard`.
  On success it evaluates `EqualityComparer<E>.Default.Equals(error, default)`; on failure it evaluates
  `error == null || error is string && error.Equals(string.Empty)` and throws for a null or empty error.
  Both box a value-type `E` on some runtimes (measured in section 4).
- **Async**: `async Task` methods that await `task.DefaultAwait()`, which is
  `ConfigureAwait(Result.Configuration.DefaultConfigureAwait)`. The default is `false` (758 call sites), so a
  continuation after real asynchronous work does **not** return to the Unity main thread unless the project
  changes a global static.
- **`ValueTask` API** exists only under `#if NET5_0_OR_GREATER`. The `netstandard2.0` asset, the only one
  Unity 6 can load, has no `ValueTask` extensions.
- **Context overloads** (`TContext`, to avoid closures) arrived in 3.7.0 for six method families only:
  `Result.Map`, `MapError`, `MapIf` and `Maybe.Bind`, `Map`, `Match`. `Bind`, `Ensure`, `Tap` and `Match`
  on `Result` have none.
- **Global mutable state**: `Result.Configuration` (`ErrorMessagesSeparator`, `DefaultConfigureAwait`,
  `DefaultTryErrorHandler`).
- **A static initialiser that touches `System.Transactions`**: `ResultExtensions` has the field
  `_transactionOptions = new TransactionOptions { Timeout = TransactionManager.DefaultTimeout }`. Because
  every `Result` extension method lives in that class, the first call to `Map`, `Bind`, `Ensure`, `Tap` or
  `Match` runs `TransactionManager`'s static constructor (consequence measured in section 4.6).
- **Also in the package**: DDD base classes (`ValueObject`, `Entity`), JSON converters, `TransactionScope`
  wrappers, `ToString()` (`Success(value)` / `Failure(error)`).
- **Ecosystem**: `CSharpFunctionalExtensions.Analyzers` 1.4.1 is unofficial, has 7 stars, was last pushed
  on 2024-07-03 and checks one thing (`Value` read without an `IsSuccess` check). Fluent assertion and
  ASP.NET `HttpResults` packages exist.

### 2.2 CFE is already one command away in Unity

The premise "Unity 7 makes CFE easy to use" understates the present. `org.nuget.csharpfunctionalextensions`
3.7.0 is on OpenUPM today through UnityNuGet, and the `netstandard2.0` DLL loads in Unity 2022.3 and Unity 6.
A UniTask fork exists (`ext.csharpfunctionalextensions.unitask`), frozen at CFE 2.38.0 since 2023-04-07.
NOPE therefore already competes with an installable CFE; Unity 7 changes less than it seems, and partly in
NOPE's favour (2.3).

### 2.3 Unity 7: what actually changes

| Fact | Source |
|---|---|
| Unity 7.0 alpha has been public since 2026-10-05. The editor runs on CoreCLR; Mono is gone. Unity 6.7 LTS is the last release with Mono | Forum: "Unity 7.0 Alpha is now available", "CoreCLR, Scripting, and .NET Update, October 2026" |
| .NET 10 and C# 14 are available from 7.0 alpha 22. The manual page for the compiler still says C# 9.0 (page last updated two months before 2026-12-08) | Same forum post (edited); manual "C# compiler and language version reference" |
| Measured here on 7000.0.0a23: the player reports `.NET 10.0.10-dev` | `results/unity-7000.0.0a23-coreclr-player.md` |
| The **CoreCLR player exists only on desktop**: Windows x86/x64/Arm64, macOS Arm64, Linux x64. "Any platform not mentioned in the previous list of CoreCLR platforms is IL2CPP-only." | Manual "Introduction to scripting back ends" |
| iOS, Android, consoles, WebGL and visionOS stay on **IL2CPP**, which "will continue to use the existing Boehm GC for the foreseeable future" | Unity staff, October 2026 thread, post 24 |
| Even on desktop the manual says: "prefer IL2CPP if Player builds need faster startup, stricter platform compliance, and more predictable performance" | Manual, same page |
| "Performance later": 7.0 targets parity with 6.7 LTS; performance work is planned for the following 7.x LTS | October 2026 post |
| No domain reload: static fields are not reset between play sessions | "Path to CoreCLR, 2026: Upgrade Guide" |

**NuGet policy** (manual page "NuGet package policy", updated about 2026-11-30). Quotes:

- "Unity doesn't support the use of NuGet as an alternative to the Unity Package Manager (UPM) for
  developing and distributing Unity Editor or Engine functionality."
- "Any NuGet package that uses Unity APIs is blocked by the compilation pipeline." (diagnostic `MSBU0006`)
- "Any UPM or Asset Store package that imports a NuGet package is blocked."
- A block list covers packages "that are known to break in Unity, that have incompatible licenses, or that
  a UPM package supersedes" (`MSBU0007`).

What this means for the comparison:

1. **CFE can never become Unity-aware as a NuGet package.** UniTask or `Awaitable` overloads, awareness of
   destroyed `UnityEngine.Object`s, serialisable types and inspector drawers all need Unity APIs. They can
   only ship as a UPM package, and a UPM package may not import the CFE NuGet package, so it would have to
   vendor CFE's source. That is what the frozen UniTask fork did.
2. **A UPM or Asset Store library cannot depend on CFE from NuGet. It can depend on NOPE.** For package
   authors NOPE is the only one of the two that can appear in a `package.json` dependency list.
3. On the platforms where most Unity games ship (mobile, consoles, web) the runtime stays IL2CPP with the
   Boehm collector. Allocation and AOT behaviour remain the constraints that matter, and that is where the
   measured gap between the two libraries is largest.

### 2.4 C# unions

- The `union` keyword is a **C# 15 / .NET 11** feature (preview since .NET 11 Preview 2, Microsoft blog of
  2026-04-02; .NET 11.0.0 shipped 2026-11-10). Unity 7.0 is on C# 14 / .NET 10, so unions are not available
  in Unity 7.0.
- They are *type unions*: a compiler-generated union stores its case in a single `object?` field, so
  **value-type cases are boxed**. `Result<int, MyErrorEnum>` as a language union would allocate on every
  construction.
- A hand-written type can opt in to the pattern-matching support with `[Union]`, one-parameter constructors
  and a `Value` property, and can avoid boxing with the `HasValue` / `TryGetValue(out T)` access pattern.
  A struct-based library can therefore offer exhaustive `switch` without giving up its layout.

Conclusion: unions do not make `Result<T,E>` libraries obsolete for allocation-sensitive code; they give
them a better `switch`. NOPE should adopt the opt-in pattern when Unity ships C# 15 (#89).

## 3. Competitive matrix

Versions as of 2026-12-08. "Unity 6" means loadable under the .NET Standard 2.1 profile.

| Library | Version (date) | Result representation | Error model | Async | Loads in Unity 6 | Unity-aware | Stars |
|---|---|---|---|---|---|---|---:|
| **NOPE** | 1.4.1 | `readonly struct Result<T,E>`, `Maybe<T>` | any `E` | UniTask or `Awaitable`, all shapes | yes, UPM / OpenUPM, no dependencies | can be (UPM); today only through the async backends | 36 |
| **CSharpFunctionalExtensions** | 3.7.0 (2026-03-02) | four `readonly struct` result types, `Maybe<T>` | `string` or any `E`; null and empty errors throw | `Task`; `ValueTask` on net5.0+ only | yes, `netstandard2.0` asset through UnityNuGet; no `ValueTask` API | no, and cannot be as a NuGet package | 2,830 |
| ErrorOr | 2.1.1 (2026-05-15) | `readonly partial record struct ErrorOr<T>` holding a `List<Error>` | fixed `Error` record struct with a `Dictionary<string, object>` | `Task` | yes (`netstandard2.0`) | no | 2,108 |
| FluentResults | 4.0.0 (2025-06-29) | `class Result`, `Result<T>` with `List<IReason>` | reason objects | none built in | yes | no | 2,650 |
| LanguageExt | 5.0.0-beta-78 (2026-10-09); stable 4.4.9 | v5: `abstract record Either<L,R>`, `abstract class Fin<A>`, `struct Option<A>` | any | own effect system | v5: no (`net10.0` only); v4: yes | no | 7,086 |
| DotNext | 6.16.0 (2026-12-06) | `readonly struct Result<T>` (exception), `Result<T,TError>` with `TError : struct, Enum`, `Optional<T>` | exception or enum | `Task` / `ValueTask` | no (`net10.0` only) | no | 1,971 |
| OneOf | 3.0.271 (2024-05-16) | `readonly struct OneOf<T0,...>`: one field per case plus an index | any types | none | yes | no | 4,060 |
| Optional | 4.0.0 (2018) | `struct Option<T>`, `Option<T,TException>` | any | none | yes | no | 916 |
| `R3.Result` (inside R3 1.3.1) | n/a | `readonly struct Result` carrying an `Exception` | exception | n/a | yes | n/a | n/a |
| C# 15 `union` | .NET 11 (2026-11-10) | reference to `object?`, boxes value types | any types | n/a | no (Unity 7.0 is C# 14) | n/a | n/a |

Reading the matrix:

- CFE is the only library with the same model as NOPE (struct `Result<T,E>` plus `Maybe<T>`, railway
  operators, async shapes). The others are either allocation-heavy by design (ErrorOr, FluentResults,
  LanguageExt 5), not loadable in Unity 6 (DotNext, LanguageExt 5) or not a pipeline library (OneOf).
  The positioning question really is "NOPE or CFE".
- `R3.Result` and `R3.Unit` collide by simple name with NOPE's `Result` and `Unit`. Projects that use both
  need aliases today (#88).

## 4. Experiments

Code, scripts and raw reports: [`experiments/positioning/`](experiments/positioning/README.md). File names
that start with `results/`, `Scenarios/` or `unity/` are relative to that directory.

### 4.1 Method

- **Scenario.** A shop purchase: find the item, check the level, check the gold, reserve an inventory slot,
  compute the receipt, fold to an `int`. Written three times: by hand (baseline), with NOPE 1.4.1 (package
  sources at commit `04779a1`, compiled unchanged) and with CFE 3.7.0 from NuGet. A checksum over 4,096
  operations must agree between the three, otherwise the row is rejected. The async variants load the item
  and reserve the slot asynchronously, once with every step completing synchronously (a cache hit) and once
  with two real suspensions per operation.
- **Variants.** Capturing lambdas (how most code is written), non-capturing `static` lambdas, four error
  payloads (an enum, a string, a plain struct, a struct with `IEquatable<T>`), and three prototypes that
  are not part of NOPE: state-passing overloads, struct-functor overloads and a synchronous fast path for
  the async overloads (`Scenarios/NopePrototypes.cs`).
- **Runtimes.** .NET 9.0.3 CoreCLR (console); Unity 7000.0.0a23 CoreCLR player (.NET 10.0.10-dev);
  Unity 6000.0.85f2 Mono player (Mono 6.13.0, Boehm GC) and IL2CPP player (Release, arm64); and the Mono
  binary of the editor running the console harness (SGen GC), as a quick check. Apple M4 Max, macOS.
  CFE is used in the asset each runtime would really load: `net8.0` on CoreCLR, `netstandard2.0` on Unity 6.
- **Harness.** Custom, because BenchmarkDotNet cannot run inside a player. Console: three passes over all
  rows, 15 iterations of about 100 ms per row and pass. Players: 1,024 operations per frame, five passes,
  15 iterations of 16 frames per row and pass. Allocation is measured in separate passes. All rows of a
  report share one process. BenchmarkDotNet cross-checks the CoreCLR numbers (end of section 4.2).
- **Statistic.** The tables show the **minimum** over all iterations of a row. The machine was shared with
  other jobs; early runs were visibly disturbed and were repeated until the median stayed within 25 % of
  the minimum for every row but three: two CFE rows, where the minimum is the reading that favours CFE,
  and one `Maybe` row on Unity 7 that no conclusion uses. Medians are in the report files.
- Six measurement traps had to be fixed before the numbers made sense; they are part of the benchmark plan
  (section 8.2).

### 4.2 Results

Minimum ns per operation / bytes allocated per operation, from the five report files in
[`experiments/positioning/results/`](experiments/positioning/results/) (the same table is generated there as
`summary.md`; the report files also contain the medians). "Prototype" rows are not part of NOPE.

**1. Sync purchase pipeline, enum error**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|
| mixed 70/30 | baseline (hand-written) | 3.8 / 0 B | 2.0 / 0 B | 12.0 / 0 B | 16.1 / 0 B | 13.1 / 0 B |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 24.1 / 224 B | 11.6 / 32 B | 89.6 / 416 B | 420 / 485 B | 106 / 486 B |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 25.5 / 224 B | 13.4 / 32 B | 100 / 437 B | 406 / 513 B | 134 / 514 B |
| mixed 70/30 | NOPE prototype, state overloads | 10.0 / 0 B | 9.9 / 0 B | 64.6 / 0 B | 71.6 / 0 B | 27.6 / 0 B |
| mixed 70/30 | NOPE prototype, struct functors | 4.5 / 0 B | 6.2 / 0 B | 57.7 / 0 B | 75.5 / 0 B | 28.8 / 0 B |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 11.7 / 0 B | 11.5 / 0 B | 63.4 / 0 B | 71.0 / 0 B | 27.9 / 0 B |
| mixed 70/30 | CFE 3.7.0, static lambdas | 15.2 / 0 B | 13.7 / 0 B | 80.9 / 21 B | 102 / 27 B | 55.0 / 28 B |
| all succeed | baseline (hand-written) | 3.6 / 0 B | 2.4 / 0 B | 10.5 / 0 B | 14.1 / 0 B | 7.7 / 0 B |
| all succeed | NOPE 1.4.1, static lambdas | 9.0 / 0 B | 9.5 / 0 B | 58.1 / 0 B | 65.0 / 0 B | 25.2 / 0 B |
| all succeed | CFE 3.7.0, static lambdas | 13.5 / 0 B | 11.4 / 0 B | 71.6 / 0 B | 80.8 / 0 B | 42.6 / 0 B |
| all fail at step 1 | baseline (hand-written) | 4.0 / 0 B | 3.2 / 0 B | 6.5 / 0 B | 7.1 / 0 B | 4.9 / 0 B |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 7.8 / 0 B | 7.1 / 0 B | 37.9 / 0 B | 45.4 / 0 B | 17.0 / 0 B |
| all fail at step 1 | CFE 3.7.0, static lambdas | 11.3 / 0 B | 8.9 / 0 B | 59.5 / 72 B | 122 / 95 B | 60.4 / 95 B |

**2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|
| string error | NOPE 1.4.1 Result<T,string> | 7.2 / 0 B | 6.7 / 0 B | 84.7 / 0 B | 180 / 0 B | 37.6 / 0 B |
| string error | CFE 3.7.0 Result<T> | 12.2 / 0 B | 10.1 / 0 B | 128 / 0 B | 229 / 0 B | 46.6 / 0 B |
| struct error (no IEquatable) | NOPE 1.4.1 | 7.4 / 0 B | 6.6 / 0 B | 77.3 / 0 B | 106 / 0 B | 32.4 / 0 B |
| struct error (no IEquatable) | CFE 3.7.0 | 29.9 / 113 B | 24.7 / 113 B | 383 / 360 B | 682 / 478 B | 395 / 404 B |
| struct error (IEquatable) | NOPE 1.4.1 | 7.5 / 0 B | 7.2 / 0 B | 77.7 / 0 B | 106 / 0 B | 32.1 / 0 B |
| struct error (IEquatable) | CFE 3.7.0 | 11.1 / 0 B | 9.2 / 0 B | 102 / 21 B | 135 / 27 B | 55.2 / 28 B |

**3. Maybe: dictionary lookup, filter, map, default**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|
| mixed ids | baseline (hand-written) | 3.7 / 0 B | 4.0 / 0 B | 10.4 / 0 B | 15.1 / 0 B | 8.1 / 0 B |
| mixed ids | NOPE 1.4.1 | 8.1 / 0 B | 4.0 / 0 B | 48.5 / 0 B | 65.5 / 0 B | 21.5 / 0 B |
| mixed ids | CFE 3.7.0 | 9.8 / 0 B | 5.6 / 0 B | 63.7 / 12 B | 76.4 / 15 B | 37.7 / 15 B |

**4. Async pipeline, every step completes synchronously (cache hit)**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|
| mixed 70/30 | baseline: hand-written async UniTask | 33.4 / 0 B | 37.9 / 0 B | 112 / 0 B | 134 / 0 B | 43.4 / 0 B |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 67.8 / 0 B | 60.8 / 0 B | 265 / 0 B | 309 / 0 B | 95.0 / 0 B |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 34.7 / 0 B | 36.5 / 0 B | 171 / 0 B | 209 / 0 B | 62.9 / 0 B |
| mixed 70/30 | baseline: hand-written async Task | 29.6 / 220 B | 29.6 / 220 B | 180 / 244 B | 493 / 283 B | 939 / 332 B |
| mixed 70/30 | CFE 3.7.0 on Task | 65.7 / 484 B | 61.7 / 484 B | 477 / 544 B | 1113 / 627 B | 2370 / 708 B |
| mixed 70/30 | baseline: hand-written async ValueTask | 45.7 / 0 B | 41.0 / 0 B | n/a | n/a | n/a |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 90.0 / 0 B | 83.0 / 0 B | n/a | n/a | n/a |

**5. Async pipeline, two real suspensions per operation**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|
| all succeed | baseline: hand-written async UniTask | 127 / 0 B | 124 / 0 B | 486 / 0 B | 702 / 0 B | 269 / 0 B |
| all succeed | NOPE 1.4.1 on UniTask | 238 / 0 B | 243 / 0 B | 915 / 0 B | 1286 / 0 B | 478 / 0 B |
| all succeed | NOPE prototype, sync fast path on UniTask | 264 / 0 B | 254 / 0 B | 933 / 0 B | 1345 / 0 B | 484 / 0 B |
| all succeed | baseline: hand-written async Task | 156 / 544 B | 230 / 544 B | 903 / 1176 B | 2315 / 1407 B | 840 / 1425 B |
| all succeed | CFE 3.7.0 on Task | 294 / 968 B | 380 / 968 B | 1667 / 2200 B | 4154 / 2607 B | 1487 / 2658 B |
| all succeed | baseline: hand-written async ValueTask | 171 / 464 B | 228 / 464 B | n/a | n/a | n/a |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 346 / 1056 B | 423 / 1056 B | n/a | n/a | n/a |

**Cross-check with BenchmarkDotNet** (`results/coreclr-net9-benchmarkdotnet.md`, .NET 9; rows that other
jobs on the machine disturbed are left out):

| Row | Console harness (minimum) | BenchmarkDotNet (mean) |
|---|---:|---:|
| NOPE on UniTask, steps complete synchronously | 67.8 ns / 0 B | 72.6 ns / 0 B |
| Prototype fast path, same scenario | 34.7 ns / 0 B | 33.4 ns / 0 B |
| NOPE on UniTask, two suspensions | 237.9 ns / 0 B | 231.5 ns / 0 B |
| CFE on `Task`, two suspensions | 294.4 ns / 968 B | 283.3 ns / 968 B |
| CFE on `ValueTask`, two suspensions | 346.2 ns / 1,056 B | 323.5 ns / 1,056 B |
| Sync, plain `struct` error, CFE | 29.9 ns / 113 B | 32.6 ns / 113 B |
| Sync, plain `struct` error, NOPE | 7.4 ns / 0 B | 5.9 ns / 0 B |
| Sync, prototype state-passing overloads | 10.0 ns / 0 B | 5.8 ns / 0 B |
| Sync, prototype struct functors | 4.5 ns / 0 B | 3.5 ns / 0 B |

Allocation agrees to the byte, and the async rows and CFE's boxing row agree within 9 %. NOPE's synchronous
rows are faster under BenchmarkDotNet (5.8 against 10.0 ns), and the reason matters for every CoreCLR
number in this document.

**One process or many.** BenchmarkDotNet runs each benchmark in its own process. A delegate call inside an
operator then sees a single lambda, and the JIT's profile-guided devirtualisation inlines it. In the console
and player harnesses all rows share a process, so the same call sites see many lambdas, as they do in a
game. Repeating the console rows with one process each reproduces the BenchmarkDotNet level
(`results/coreclr-net9-isolated-rows.md`):

| .NET 9, mixed 70/30, minimum ns per operation | Shared process | One process per row |
|---|---:|---:|
| Hand-written baseline | 3.8 | 5.7 |
| NOPE 1.4.1, non-capturing lambdas | 11.7 | 6.5 |
| CFE 3.7.0, non-capturing lambdas | 15.2 | 13.5 |
| Prototype, state-passing overloads | 10.0 | 6.5 |
| Prototype, struct functors | 4.5 | 3.6 |
| NOPE 1.4.1, capturing lambdas | 24.1 | 25.4 |
| CFE 3.7.0, capturing lambdas | 25.5 | 26.7 |

Three consequences. Differences of a few nanoseconds on CoreCLR depend on what else the process runs (the
hand-written baseline itself moves between 3.8 and 5.7 ns), so none of them is used as a conclusion.
Struct functors are the only form whose cost does not depend on it. Mono and IL2CPP have no such
mechanism, so the player numbers are not affected.

IL2CPP code size (`results/il2cpp-code-size-6000.0.85f2.txt`), macOS arm64 player, the same scenario set per
library, each compared with a project that contains UniTask and the hand-written baseline only:

| Managed stripping level | Baseline `GameAssembly.dylib` | NOPE adds | CFE adds |
|---|---:|---:|---:|
| Minimal (the IL2CPP default) | 18,374,918 B | **+2,010,256 B** (and +92,876 B metadata) | +4,852,352 B (and +465,540 B metadata) |
| High | 10,903,062 B | +299,296 B (and +16,976 B metadata) | **+266,112 B** (and +24,040 B metadata) |

All six stripped IL2CPP players run every scenario of their variant.

### 4.3 Synchronous pipelines

- **NOPE is faster than CFE on every runtime, by a factor that grows as the runtime gets weaker.**
  Non-capturing lambdas, 70 % success: 11.7 against 15.2 ns on .NET 9 (1.3 times; 6.5 against 13.5 ns
  when each pipeline has a process to itself), 11.5 against 13.7 ns on Unity 7 CoreCLR (1.2 times),
  71 against 102 ns on the Mono player (1.4 times), 27.9 against 55.0 ns on IL2CPP (2.0 times). On the
  failure path the gap is 1.3 to 1.5 times on CoreCLR, 2.7 times on Mono and 3.6 times on IL2CPP, because
  CFE's failure guard allocates there (4.4).
- **Both cost a multiple of hand-written code**: NOPE's pipeline is 2.1 times the baseline on IL2CPP,
  3.1 times on .NET 9, 4.4 times on Mono. In absolute terms that is 8 to 55 ns for a four-step flow.
- **Struct functors pay off only under a JIT that inlines them.** They reach the hand-written baseline on
  .NET 9 (4.5 against 3.8 ns) and halve the cost on Unity 7 CoreCLR (6.2 against 11.5 ns). Even there the
  JIT often does the same for delegates by itself: 6.5 ns when the call sites see a single lambda. On the
  Mono player (75.5 against 71.0 ns) and on IL2CPP (28.8 against 27.9 ns) they are no faster than a cached
  delegate. They also need explicit type arguments at each call
  (`.EnsureF<Item, GameError, LevelOk>(new LevelOk { Player = player }, error)`) and cannot be written as
  lambdas. **Verdict: rejected as a general API** (section 6.3).

### 4.4 Allocations

- **With capturing lambdas the two libraries are the same.** 224 B per operation each on .NET 9; 485 and
  513 B on the Mono player; 486 and 514 B on IL2CPP. The closures and delegates dominate, and time follows:
  on the Mono player CFE is even 3 % faster (406 against 420 ns). The README's "zero-allocation" is not
  true for this style, which is the style of the README's own examples.
- **The price of a closure depends heavily on the runtime.** The same NOPE pipeline with and without
  captures: 24.1 against 11.7 ns on .NET 9, 105.5 against 27.9 ns on IL2CPP, 420 against 71 ns on the Mono
  player. On Unity 7 CoreCLR the difference is gone (11.6 against 11.5 ns, 32 B): .NET 10 keeps most of
  these objects off the heap. Closures are therefore a problem of exactly the runtimes that mobile and
  console builds keep.
- **State-passing overloads remove it**: 0 B on every runtime and the speed of non-capturing lambdas
  (27.6 ns on IL2CPP, 3.8 times faster than the closure version; 71.6 ns on the Mono player, 5.9 times
  faster), while the code still reads `.Ensure((item, p) => item.Price <= p.Gold, player, error)`.
  CFE 3.7.0 has such overloads for `Result.Map`, `MapError`, `MapIf` and three `Maybe` methods; its `Bind`,
  `Ensure`, `Tap` and `Match` have none, so the purchase flow cannot be written without closures in CFE.
  **Verdict: proven, and the cheapest large win available.**
- **CFE boxes value-type errors in its guards; NOPE never does.** A plain `struct` error costs CFE 113 B per
  operation on CoreCLR, 478 B on the Mono player and 404 B on IL2CPP, and makes it 4 times (.NET 9) to
  12 times (IL2CPP) slower than NOPE. With `IEquatable<T>` the cost disappears on CoreCLR but 27 B remain
  on Mono and IL2CPP. Even an `enum` error allocates there: 27 B per operation in the mixed case and 95 B
  per failed pipeline. `Maybe` shows the same pattern (15 B). NOPE is at 0 B in every one of these rows.
- **A console run on Mono understates allocation cost.** The closure pipeline takes 90 ns under the
  editor's Mono with SGen and 420 ns in a real Mono player with Boehm. Allocation claims must be measured
  in players.

### 4.5 Async

The async rows use non-capturing lambdas for both libraries, so the allocations shown are those of the
async machinery alone; a capturing lambda adds the same closure cost to either library.

- **Steps that complete synchronously** (cache hits, already-loaded assets): NOPE on UniTask allocates 0 B
  on every runtime. CFE on `Task` allocates 484 B on CoreCLR, 627 B on the Mono player and 708 B on IL2CPP.
  Time: 95 against 2,370 ns on IL2CPP (25 times), 309 against 1,113 ns on the Mono player (3.6 times),
  and parity on CoreCLR (67.8 against 65.7 ns on .NET 9; 60.8 against 61.7 ns on Unity 7).
  The IL2CPP gap is not CFE's doing: a hand-written `async Task<T>` method with a struct result costs
  939 ns there, against 43 ns for hand-written UniTask. A sample profile of the player taken during these
  rows is dominated by runtime type-metadata lookups under a lock (`Type.GetTypeFromHandle`,
  `il2cpp::metadata::Il2CppTypeHash::Hash`); which call in the `Task<T>` path triggers them was not
  investigated.
- **Two real suspensions**: 478 ns and 0 B against 1,487 ns and 2,658 B on IL2CPP (3.1 times); 1,286 ns and
  0 B against 4,154 ns and 2,607 B on the Mono player (3.2 times); 238 ns and 0 B against 294 ns and 968 B
  on .NET 9 (1.2 times); 243 ns and 0 B against 380 ns and 968 B on Unity 7 CoreCLR (1.6 times).
- **`ValueTask`**, which CFE offers only in the assets that Unity 6 cannot load: 0 B when everything
  completes synchronously, at 83 to 90 ns (NOPE: 61 to 68 ns); 1,056 B and 346 to 423 ns with suspensions.
- **NOPE's own overhead**: each operator is an `async` method, so a pipeline of four costs 1.6 to 2.3 times
  the hand-written `async UniTask` method when nothing suspends (2.2 times on IL2CPP: 95 against 43 ns). The
  **fast-path prototype** (check `UniTask.Status`, run the synchronous operator, fall back to the `async`
  method) removes most of it: minus 49 % on .NET 9, minus 40 % on Unity 7, minus 32 % on the Mono player,
  minus 34 % on IL2CPP. It costs when the source is really pending: plus 1 % on IL2CPP, plus 5 % on the
  Mono player and on Unity 7, plus 11 % on .NET 9. **Verdict: worth shipping behind a measurable gate**
  (#82).
- **Thread affinity.** `Task.Run(parse).Map(...).Tap(updateUi)` on a simulated main thread: with CFE's
  defaults the `Tap` lambda ran off the main thread in 20 of 20 runs; with
  `Result.Configuration.DefaultConfigureAwait = true`, 0 of 20; with NOPE on UniTask, 0 of 20. In Unity the
  first case is an exception from the first Unity API call, and the fix is a global static that every CFE
  user in Unity must know about.
- **Not measured**: the `Awaitable` backend. It does not compile together with UniTask (#46) and the test
  project does not compile with it alone (#55), so "Awaitable-native" is a claim without a number today.

### 4.6 Code size and stripping

- At the **default** stripping level of IL2CPP the same scenarios cost 2.0 MB with NOPE and 4.9 MB with
  CFE: user assemblies are kept whole at that level, so each library pays for its whole API, and CFE's
  is five times larger and pulls in `System.Transactions` and `System.Configuration`. At **High** only used
  code remains and the two are close, CFE being 11 % smaller (266 kB against 299 kB).
  **Verdict: a real advantage at the default setting, none for projects that strip aggressively.**
- Either number is large for a handful of pipelines. Every operator instantiated with value types is
  separate native code, and every async operator adds a state machine. This is the cost that the growth
  rules of section 7.3 are meant to contain.
- **CFE fails in a Mono player with managed stripping** (`results/mono-stripping-6000.0.85f2.txt`,
  `results/unity-6000.0.85f2-mono-player-stripping-minimal.md`). The static field in `ResultExtensions`
  (section 2.1) runs `TransactionManager`'s static constructor, which reads a configuration section whose
  type the linker has removed:
  `TypeInitializationException: The type initializer for 'CSharpFunctionalExtensions.ResultExtensions' threw an exception`
  on the first `Map`, `Bind`, `Ensure`, `Tap` or `Match`. Scope, stated carefully: Unity 6000.0.85f2, Mono
  back end, Managed Stripping Level *Minimal* and *High*. With stripping *Disabled* (the Mono default) CFE
  works, and on IL2CPP it works at Minimal and High. The workaround is a `link.xml`.
- **NOPE ran every scenario in every configuration tried**: Mono at Disabled, Minimal and High, IL2CPP at
  Minimal and High, Unity 7 CoreCLR. It references nothing outside the core library, and no project
  contained a `link.xml`.

### 4.7 Unity semantics and Burst

- **Destroyed objects.** After `DestroyImmediate(go)`, `go == null` is `true` and `(object)go == null` is
  `false`. `Maybe<GameObject>.From(go).HasValue` is `true` for **both** libraries on the IL2CPP, Mono and
  CoreCLR players (first lines of the three player reports). Neither library protects against the most
  common Unity null today. NOPE can fix it in a Unity-specific assembly; a NuGet package may not reference
  Unity (section 2.3). **Verdict: an opening, not yet an advantage.**
- **Burst** (`results/burst-check-6000.0.85f2.md`, Burst 1.8.30): code that constructs, branches on and
  reads a `Result<int, MyEnum>` compiles, including `TryGetValue`. NOPE's operators do not
  (`BC1016: The managed function ... is not supported`, because they take delegates). The struct-functor
  prototype compiles. **Verdict: the types are Burst-compatible data; a Burst operator set is possible but
  is the only place where struct functors earn their cost.**

### 4.8 Where CFE is as good or better

1. **Breadth and maturity**: five times the API, 41.6 M downloads, years of answers and articles.
2. **Debugging**: `ToString()` and `Deconstruct`; NOPE prints a type name.
3. **CoreCLR, async steps that complete synchronously**: CFE on `Task` takes the same time as NOPE
   (65.7 against 67.8 ns on .NET 9), though it allocates 484 B.
4. **CoreCLR with `ValueTask`**: 0 B in that same case.
5. **Capturing lambdas**: no difference in allocation on any runtime, and none in time on Mono.
6. **IL2CPP code size at High stripping**: CFE is 11 % smaller for the same scenarios.
7. **Synchronous code on CoreCLR**: the gap is 2 to 7 ns per pipeline, and the hand-written baseline
   itself varies by 2 ns between the two process setups of section 4.2.
8. **Unity 7 desktop**: .NET 10 removes most closure allocations, so NOPE's allocation advantage with
   closures does not exist there, with or without state overloads.
9. **Interop**: `Task`-based .NET libraries compose with CFE without conversion.

## 5. Value proposition for the README

Proposed paragraph. Every number in it is a row of section 4.2.

> **NOPE is a `Result<T, E>` and `Maybe<T>` library made for the runtimes Unity games actually ship on.**
> Its types are plain structs and its operators plain static calls, so a pipeline of non-capturing lambdas
> allocates nothing on Mono, IL2CPP or CoreCLR, whatever the error type. Async pipelines run on UniTask or
> `Awaitable`: they allocate nothing and continue on the main thread. NOPE depends on nothing outside the
> core library, so it works in stripped Mono and IL2CPP players without a `link.xml`, and as a UPM package
> without dependencies it can be a dependency of your own packages. In an IL2CPP player a four-step async
> flow whose steps complete synchronously costs 95 ns and 0 B with NOPE and 2,370 ns and 708 B with
> CSharpFunctionalExtensions on `Task`; the synchronous flow with a `struct` error costs 32 ns and 0 B
> against 395 ns and 404 B. If you write `Task`-first server code, need domain-driven-design base classes,
> or want the widest operator set, CSharpFunctionalExtensions is the better choice; the
> [benchmark page](#) shows every scenario on every runtime, including the ones it wins.

Which sentences are true when:

| Claim | True today (1.4.1) | Becomes true or stronger with |
|---|---|---|
| "allocates nothing with non-capturing lambdas, whatever the error type" | Yes for the operators of the measured pipelines: `Ensure`, `Bind`, `Map`, `Match`, and `Where` / `Map` on `Maybe` (section 4.4). **No for `MapSafe`, `BindSafe`, `TapSafe`**, which allocate a closure internally (104 B per call on .NET 9, measured by #52) | A runtime fix from #41; the per-member table of #72 |
| "allocates nothing" without the qualifier, as the README says now | **No**: 486 B per pipeline on IL2CPP with capturing lambdas | State-passing overloads (#81), and then only for code that uses them |
| "async allocates nothing and continues on the main thread" | Yes on UniTask (0 B on four runtimes, 0 of 20 runs off the main thread). **Not verified on `Awaitable`** | #46, #55, and the `Awaitable` rows of the benchmark suite (#86) |
| "works in stripped players without a `link.xml`" | Yes: IL2CPP at Minimal and High, Mono player at Minimal and High (sections 4.2 and 4.6) | The gate of #83 keeps it true |
| "can be a dependency of your own packages" | Yes: `dependencies` is empty | The gate of #83 keeps it empty |
| The two number pairs | Yes on the measured machine (macOS arm64). Not yet measured on Android, iOS or WebGL | The benchmark suite (#86) on a mobile target |
| "the benchmark page shows every scenario" | **No**: the README has two charts from January 2025 without runtime, version or method | The benchmark suite (#86) and the README issue (#92) |

Sentences the README must **not** use, because the measurements contradict them: "faster than
CSharpFunctionalExtensions" without naming a runtime, "smaller builds" without naming the stripping level,
"zero-allocation" without the lambda style, "Burst-compatible" without "types only", and any comparison of
debugging experience.

## 6. Differentiators, ranked by user value against cost

"Have" means it is true of 1.4.1 and needs protecting. Target versions are proposals; the roadmap of #41
decides the sequence. The issues are listed in section 6.4.

### 6.1 Reasons to choose NOPE

| Rank | Differentiator | User value | Cost | Status | Evidence (section 4) |
|---:|---|---|---|---|---|
| 1 | **Allocation-free pipelines on every Unity runtime (#81)**, including pipelines that need context (state-passing overloads), enforced by an allocation gate | Very high: garbage is the first performance concern on the Boehm collector, which every non-desktop platform keeps | Medium: about 40 generated overloads for tier A, plus tests | Half: 0 B with non-capturing lambdas today; with capturing lambdas NOPE allocates as much as CFE | IL2CPP: 106 ns and 486 B with closures, 28 ns and 0 B with state overloads. CFE boxes a struct error at 404 B per operation and has context overloads for six families only |
| 2 | **Unity-native async (#82)**: UniTask or `Awaitable`, 0 B, continues on the main thread | Very high: every network, asset and save flow is async | Medium: sync-completed fast path, a working `Awaitable` backend (#46, #55), cancellation semantics (#59) | Have (UniTask); `Awaitable` unproven | IL2CPP: 95 ns / 0 B against 2,370 ns / 708 B when steps complete synchronously, 478 ns / 0 B against 1,487 ns / 2,658 B with real suspensions. CFE's default leaves the main thread in 20 of 20 runs |
| 3 | **Runs in stripped and AOT builds without configuration; small at default stripping (#83)** | High on mobile and consoles | Small: CI jobs on the player infrastructure of #43 / #75 | Have; unprotected | CFE's `Result` extensions throw in a Mono player with managed stripping (levels Minimal and High); NOPE runs. IL2CPP at the default level: NOPE adds 2.0 MB, CFE 4.9 MB |
| 4 | **UPM-native (#83, #92)**: no dependencies, can be a dependency of other packages, may use Unity APIs | High for package authors, medium for games | Small: keep `dependencies` empty, document it | Have | Unity 7 NuGet policy (section 2.3) |
| 5 | **Analyzers shipped in the package (#84)**: ignored `Result`, unchecked `Value`, capturing lambda where a state overload exists | High: catches the bug class the library exists to prevent, and makes rank 1 discoverable | Medium to large | Missing | CFE has only an unofficial analyzer with one rule family |
| 6 | **Unity semantics (#85)** in a `NOPE.Unity` assembly: `Maybe` that treats a destroyed `UnityEngine.Object` as `None`, a serialisable optional with an inspector drawer | Medium to high for gameplay code | Medium | Missing | Both libraries report a value for a destroyed object on all three player runtimes; a NuGet package may not reference Unity |
| 7 | **Published cross-runtime benchmarks (#86)**, including the rows CFE wins | Medium: credibility of every claim above | Medium: the experiment is the prototype | Prototype | Section 8 |
| 8 | **A paved migration path from CFE (#87)**: guide, interop sample, later a code fix | Medium: lowers the cost of switching | Small (guide, sample) | Missing | Section 9 |
| 9 | **Ecosystem adapters (#88)**: R3 first, MemoryPack second; VContainer and MessagePipe as samples only | Medium, unproven | Medium each | Missing | Not measured. `R3.Result` and `R3.Unit` collide with NOPE's names today |
| 10 | **C# 15 union pattern (#89)** on `Result` and `Maybe` | Future | Small | Blocked until Unity ships C# 15 | Section 2.4 |

### 6.2 Reasons to choose CFE today that NOPE should remove

| Rank | Deficit | Cost | Note |
|---:|---|---|---|
| 1 | No `ToString()`, `[DebuggerDisplay]` or `Deconstruct` (#90): `Debug.Log(result)` prints a type name | Small | The best value for cost in this document; listed in #62 as an open decision |
| 2 | Missing everyday operators (#91): `TapError`, `Check`, `Ensure` with an error factory, `GetValueOrDefault` on `Result`, a few `Maybe` helpers | Small to medium | Section 7.1; everything else in CFE's surface is skipped on purpose |
| 3 | The README claims "zero-allocation" without qualification and shows charts without method (#92) | Small | True only for non-capturing lambdas until rank 1 above lands |
| 4 | The `Awaitable` backend has never been compiled in the configurations users are told to use (#46, #55) | Bugs #46 and #55 | Half of differentiator 2 is a claim, not a fact, until they are fixed |

### 6.3 Rejected, with the measurement that rejected it

| Thesis | Verdict | Why |
|---|---|---|
| Delegate-free struct-functor overloads as a general API ("inline everywhere") | **Rejected** | They help only where a JIT can devirtualise and inline: 4.5 ns against 11.7 ns on .NET 9, 6.2 ns against 11.5 ns on Unity 7 CoreCLR. Even there the JIT inlines a delegate by itself when its call site sees a single lambda (6.5 ns). On the Mono player (75.5 ns against 71.0 ns) and on IL2CPP (28.8 ns against 27.9 ns) they are not faster than a cached delegate. They need explicit type arguments at every call and cannot take a lambda. One generic parameter more per call site also means more instantiations on IL2CPP |
| "Burst-compatible" as a headline | **Narrowed** | The types already are: Burst 1.8.30 compiles code that builds and reads a `Result<int, MyEnum>`. The operators are not (`BC1016`, delegates), and only struct functors would fix that. Demand for railway pipelines inside Burst jobs is unproven; document the type-level compatibility, test it (#93), and add operators only on request |
| "Faster than CFE" as a headline on CoreCLR | **Rejected as a headline** | True but small: 1.2 times on Unity 7 CoreCLR for synchronous code, and CFE on `Task` matches NOPE's time when async steps complete synchronously (62 ns against 61 ns), at the price of 484 B. The honest CoreCLR claim is "no allocation", not "faster" |
| "Smaller IL2CPP code" in general | **Rejected at high stripping** | At the default level NOPE's footprint is 2.4 times smaller. At the High level only the code a game uses remains, and CFE is 11 % smaller (266 kB against 299 kB) |
| Debugging experience as a differentiator | **Rejected**: NOPE is behind | Deficit 1 |

### 6.4 Issues

One issue per item, each part of #40 and referring to #45, with a target version and acceptance criteria
that contain a measurable claim. None of them is a breaking change.

| Issue | Item | Target | Table |
|---|---|---|---|
| #81 | State-passing overloads for the tier A operators, allocation gate | 1.5.0 | 6.1 rank 1 |
| #82 | Synchronous fast path for the async operators | 1.5.0 | 6.1 rank 2 |
| #83 | Stripping, AOT and code-size gate | CI only; before 1.5.0 | 6.1 ranks 3 and 4 |
| #84 | Analyzers shipped in the package | 1.6.0 | 6.1 rank 5 |
| #85 | `NOPE.Unity`: destroyed-object-aware `Maybe`, serialisable optional | 1.6.0 | 6.1 rank 6 |
| #86 | Head-to-head benchmark suite and published results | repository only; first publication with 1.5.0 | 6.1 rank 7 |
| #87 | Migration guide and interop sample for CFE users | 1.5.0 | 6.1 rank 8 |
| #88 | Ecosystem adapters: R3, MemoryPack; samples for VContainer and MessagePipe | 1.6.0 and later | 6.1 rank 9 |
| #89 | C# 15 union pattern on `Result` and `Maybe` | blocked until Unity ships C# 15 | 6.1 rank 10 |
| #90 | `ToString()`, `[DebuggerDisplay]`, `Deconstruct` | 1.5.0 | 6.2 rank 1 |
| #91 | Parity operators: `TapError`, `Check`, `Ensure` with an error factory, `GetValueOrDefault`, `Maybe` helpers | 1.5.0 | 6.2 rank 2 |
| #92 | README: value proposition, qualified claims, "where CFE is as good or better" | with the next release | 6.2 rank 3 |
| #93 | Burst: document and test type-level compatibility | 1.5.0 (documentation and a test) | 6.3 |

Existing issues that carry part of a differentiator, with the evidence of this document added as comments:
#41 (roadmap; UniTask detection through `versionDefines`), #46 and #55 (`Awaitable` backend), #62 (items 6,
7, 8 and 12), #72 (allocation suite).

## 7. Feature-parity policy

CFE has about five times NOPE's public surface. Chasing it method for method would be expensive on exactly
the axis where NOPE wins: every synchronous operator in NOPE has three async shapes (async source, async
delegate, both) on two backends, so one new operator is up to seven methods, and each one that a game
instantiates with value types becomes separate native code on IL2CPP.

### 7.1 Match (cheap, and their absence is felt on the first day of a migration)

| Item | Why | Shapes |
|---|---|---|
| `ToString()`, `[DebuggerDisplay]` on `Result` and `Maybe` | `Debug.Log(result)` prints a type name today; CFE prints `Success(42)` | members, no overloads |
| `Deconstruct` | `var (ok, value, error) = result;` | members |
| `TapError` | The most common missing operator: log the failure and keep going | all shapes (tier A) |
| `Check` | Run a `Result`-returning step for its failure only, keep the original value | all shapes (tier A) |
| `Ensure` with an error factory (`Func<T, E>`) | Error messages that mention the value, without building them on the success path | sync + async source |
| `GetValueOrDefault` on `Result` | Exists on `Maybe` only | sync |
| `Maybe`: `TapNoValue`, `AsNullable`, `Flatten`, `ToList` | Small, sync only | sync |
| State-passing overloads (CFE: `TContext`) on tier A | Section 4.4; CFE has them for six families, NOPE can have them for all of tier A | sync + async source |

### 7.2 Skip deliberately

| CFE feature | Decision | Reason |
|---|---|---|
| `Result<T>`, non-generic `Result`, `UnitResult<E>` | Skip; use `Result<T, string>` and `Result<Unit, E>` | Four result types are what multiplies CFE to 1,779 methods. One type keeps every operator at seven shapes instead of twenty-eight |
| `ValueObject`, `Entity` | Skip | Domain-modelling helpers, unrelated to error handling; reflection-based equality is a poor fit for IL2CPP |
| `WithTransactionScope`, `MapWithTransactionScope`, `BindWithTransactionScope` | Skip | No `System.Transactions` use case in a game client, and it is the cause of CFE's failure under stripping (section 4.6) |
| JSON converters inside the core package | Skip in core | Serialisation belongs in optional adapters (MemoryPack first) |
| `Result.Configuration` and any other global mutable setting | Skip | Statics are not reset without a domain reload (Unity 7); behaviour that depends on a global is not testable in isolation |
| Throwing on `null` or empty error | Skip | It is the guard that boxes value-type errors; an analyzer can flag `Failure(null)` instead |
| `BindIf`, `MapIf`, `TapIf`, `CheckIf`, `TapErrorIf`, `TapIfTry` | Skip | Each is a one-line composition of an existing operator and a condition; six families times seven shapes for no new capability |
| LINQ query syntax on `Result` (`Select`, `SelectMany`) | Defer | Useful to a minority; `SelectMany` needs many shapes. Revisit on demand |
| `BindZip`, `CombineInOrder` | Defer | Revisit on demand |
| `ValueTask` overloads | Skip | UniTask and `Awaitable` are the Unity-native choices; a third backend adds 120 methods |

### 7.3 Rules for growing the API without exploding IL2CPP generic instantiations

1. **One result type.** No `Result<T>` alias type, no `UnitResult<E>`.
2. **Tiers.** Tier A (`Map`, `Bind`, `Tap`, `TapError`, `Ensure`, `Check`, `Match`, `MapError`, `OrElse`,
   `Finally`) gets every shape. Tier B (everything else) gets the synchronous method and, where chaining is
   plausible, the async-source shape with a synchronous delegate. A user can always `await` and continue
   synchronously; nobody can work around an operator that is missing entirely.
3. **Backends are generated, not hand-copied.** The UniTask and `Awaitable` files must come from one
   template (a dev-time generator with its output checked in). Bugs #46 and #51 are both drift between
   hand-maintained copies.
4. **Admission test for a new operator.** It (a) exists in CFE or was requested in an issue, (b) cannot be
   written as a composition of at most two existing operators, (c) comes with an allocation test and
   (d) reports its IL2CPP size delta from the size job (section 8.1). An operator that fails (b) goes into
   the documentation as a recipe.
5. **Size budget.** The reference scenario of section 4 must not grow by more than 10 % of NOPE's own
   footprint per minor release without an explicit decision. Section 4.6 gives the starting numbers.
6. **No new generic parameter without need.** Struct-functor overloads (`TFunc : struct, IFunc<...>`)
   multiply instantiations per call site and bought nothing on Mono or IL2CPP (section 4.3). They stay out
   of the general API.

## 8. Head-to-head benchmark plan

The experiment code in `docs/design/experiments/positioning/` is the prototype of this plan. The plan is to
promote it into a maintained suite that runs for every release and whose output replaces the two charts
from January 2025 in the README, which give no runtime, no version and no method. The CoreCLR part goes
into `dotnet/benchmarks/NOPE.Benchmarks` (seed scenarios exist since #50 and wait for a scenario
catalogue); the player part builds on the runners of #43 and #75.

### 8.1 What is measured

| Dimension | Values |
|---|---|
| Libraries | NOPE at the commit under test; CFE pinned by version (3.7.0 today), in the asset each runtime would really load (`netstandard2.0` on Unity 6, `net8.0` on CoreCLR); a hand-written baseline for every scenario |
| Runtimes | .NET CoreCLR (console, BenchmarkDotNet); Unity 6 LTS Mono player; Unity 6 LTS IL2CPP player; Unity 7 CoreCLR player; Unity 7 IL2CPP player once the suite is stable there |
| Platforms | Desktop arm64 and x64 for every runtime. One mobile IL2CPP target (Android arm64) and WebGL before any claim is made about them; neither has been measured yet |
| Scenarios | The six of the experiment (sync with four error payloads and three success mixes, `Maybe`, async completed synchronously, async with real suspensions, thread affinity), plus the `Awaitable` backend once it compiles (#46, #55) |
| Metrics | Time per operation (median and minimum), managed bytes per operation, IL2CPP code size per stripping level, and a pass/fail smoke run per stripping level |

Scenario rules, to prevent overfitting:

- Every scenario is a flow somebody would write (a purchase, a lookup, a load-then-validate chain), with at
  least four steps and both outcomes. No single-operator microbenchmarks in the published table.
- A scenario is written once per library in that library's idiomatic style; a checksum over 4,096
  operations must match the baseline, otherwise the row is not reported.
- Both lambda styles are always shown: capturing (what most code looks like) and non-capturing.
- A scenario is added when a user reports a pattern, never because it favours NOPE.

### 8.2 How it is measured

- **CoreCLR**: two numbers per row, both published and labelled. BenchmarkDotNet with `MemoryDiagnoser`
  gives allocation and the time of a pipeline that has a process to itself, which is the JIT's best case.
  The shared-process harness gives the time when all pipelines run in one process, as in a game; it is
  the number used in comparisons (section 4.2). The console harness is also the only way to run the same
  code on the Mono that ships with the editor.
- **Unity players**: the frame-sliced runner (`unity/template/Assets/Bench/PlayerRunner.cs`). Release
  IL2CPP configuration, a fixed number of operations per frame, warm-up rounds with pauses, allocation
  passes separate from timing passes.
- **Environment**: a quiet machine. The experiment ran next to other jobs (load average far above the core
  count), which is why its summary uses the minimum; CI must use a dedicated runner or report the spread
  and refuse to publish when it exceeds a threshold.

Six traps cost real time during the experiment. The suite must keep the fixes:

| # | Trap | Symptom | Fix |
|---|---|---|---|
| 1 | `GC.GetAllocatedBytesForCurrentThread` on Boehm runtimes | IL2CPP player dies with SIGTRAP; Mono player reports 0 B for everything, including code that obviously allocates | Measure `GC.GetTotalMemory(false)` growth over a fixed number of operations with `GarbageCollector.GCMode = Disabled` |
| 2 | UniTask returns pooled async runners from the player loop on IL2CPP (`#if ENABLE_IL2CPP` workaround in `StateMachineRunner.cs`) | A tight loop shows 1.5 to 3 kB per operation for code that allocates nothing in a game | Slice the work across frames |
| 3 | `Task` continuations are posted to `UnitySynchronizationContext` | A driver that blocks the main thread deadlocks | Never block; or remove the context and label the row as the best case for `Task` |
| 4 | Unity compiles player scripts unoptimised in command-line builds (seen here on 7000.0.0a23; #72 reports the same for batch-mode editor runs and development players of Unity 6) | Source packages (NOPE, UniTask) look two to ten times slower than a precompiled DLL (CFE); async state machines become classes and allocate | Pass `-releaseCodeOptimization`; assert in the runner that the assemblies do not carry `DebuggableAttribute` with `DisableOptimizations` |
| 5 | CoreCLR tiered compilation | A benchmark that lasts a few milliseconds runs in tier 0 and reports numbers unrelated to steady state | Warm-up rounds separated by pauses longer than the tiering delay |
| 6 | Unity adds its default packages to a folder it opens for the first time | The IL2CPP binary grows from 18 MB to 47 MB and hides the libraries under test | Compare the manifest with the expected one after the build and rebuild |

### 8.3 How it is reported

1. Always the full table: every scenario, every library, every runtime, with the hand-written baseline.
   No "up to N times faster" sentence without the row it comes from.
2. A fixed section **"Where CFE is as good or better"** in the README, generated from the same data.
   Today it would contain the items of section 4.8.
3. Versions, hardware, date and the commit of the suite in the header; raw CSV committed next to the table.
4. Ratios are quoted only when they are larger than the spread between median and minimum.
5. A regression gate in CI on allocations (exact: 0 B must stay 0 B; the per-member suite is #72) and on
   IL2CPP size (10 %); timing regressions are reported, not gated, until a quiet runner exists.

## 9. Migrating from CSharpFunctionalExtensions

### 9.1 Mapping (CFE 3.7.0 to NOPE 1.4.1)

| CFE | NOPE | Note |
|---|---|---|
| `Result<T, E>` | `Result<T, E>` | Namespace `NOPE.Runtime.Core.Result` |
| `Result<T>` | `Result<T, string>` | One result type in NOPE (section 7.2) |
| `Result` (no value) | `Result<Unit, string>` | `Unit` is in `NOPE.Runtime.Core` |
| `UnitResult<E>` | `Result<Unit, E>` | |
| `Maybe<T>` | `Maybe<T>` | Namespace `NOPE.Runtime.Core.Maybe` |
| `Result.Success<T, E>(v)`, `Result.Failure<T, E>(e)` | `Result<T, E>.Success(v)`, `Result<T, E>.Failure(e)`, or implicit conversion from `T` / `E` | |
| `Result.SuccessIf`, `Result.FailureIf` | same names | |
| `Result.Try(func, errorHandler)` | `Result.Of(func, errorConverter)` | **Name trap**: CFE's own `Result.Of(value)` wraps a value as success and catches nothing |
| `Map`, `Bind`, `Tap`, `Ensure`, `Match`, `MapError`, `Finally` | same names | |
| `MapTry`, `BindTry`, `TapTry` | `MapSafe`, `BindSafe`, `TapSafe` | |
| `Compensate`, `OnFailureCompensate` | `OrElse` | `Or(fallbackResult)` for an eager fallback |
| `Result.Combine` | `Result.Combine`, `Result.CombineValues` | |
| `TryGetValue`, `TryGetError` | same names | |
| `TapError`, `Check`, `Deconstruct`, `ToString`, `GetValueOrDefault` (on `Result`) | not yet | Parity list, section 7.1 |
| `BindIf`, `MapIf`, `TapIf`, `CheckIf`, `TapErrorIf`, `BindZip`, `EnsureNotNull`, LINQ on `Result` | none | Skipped or deferred, section 7.2 |
| `Maybe`: `Bind`, `Map`, `Match`, `Where`, `Select`, `SelectMany`, `Tap`, `Or`, `GetValueOrDefault`, `GetValueOrThrow`, `Execute`, `ExecuteNoValue`, `ToResult`, `TryFind`, `TryFirst`, `TryLast`, `Choose` | same names | NOPE adds `OrElse`, `Finally` |
| `Maybe`: `TapNoValue`, `AsNullable`, `Flatten`, `ToList`, `ToInvertedResult`, `ToUnitResult`, `AsMaybe`, `Deconstruct` | not yet | Parity list, section 7.1 |
| `Task<Result<T, E>>` chains, `ValueTask` chains | `UniTask<Result<T, E>>` or `Awaitable<Result<T, E>>` chains | Bridge existing tasks with `task.AsUniTask()` |
| `Result.Configuration.DefaultConfigureAwait` | nothing to configure | UniTask and `Awaitable` continue on the player loop |
| `ValueObject`, `Entity`, `WithTransactionScope`, JSON converters | none | Out of scope by policy |

### 9.2 Behaviour differences that a search-and-replace will not catch

| Topic | CFE 3.7.0 | NOPE 1.4.1 |
|---|---|---|
| `default(Result<T, E>)` | success with `default(T)` | failure with `default(E)` |
| Failure with a `null` or empty-string error | throws | allowed |
| Reading `Value` of a failure | throws `ResultFailureException<E>` | throws `InvalidOperationException` |
| Continuation after real async work | thread pool by default (`ConfigureAwait(false)`) | Unity main thread |
| `result.ToString()` | `Success(42)` / `Failure(error)` | type name, until #90 lands |
| `Maybe<T>.From(destroyedUnityObject)` | has a value | has a value (both wrong for Unity; section 4.7) |

### 9.3 Interop helpers without a dependency on CFE

A project in the middle of a migration needs to convert at the boundary. The helpers are a handful of
one-line methods (`ToNope()`, `ToCfe()` for `Result<T, E>`, `Result<T>`, `UnitResult<E>` and `Maybe<T>`, plus
`Task<Result<T, E>>` to `UniTask<Result<T, E>>`). They must not make `com.kwanjoong.nope` depend on CFE:

1. **Ship them as a UPM sample** (`Samples~/CSharpFunctionalExtensionsInterop`). The code only enters a
   project that imports the sample, and that project already has CFE. This works on every Unity version,
   including Unity 7, where a UPM package may not import a NuGet package at all.
2. Do **not** use an optional assembly that is switched on by `versionDefines`: `versionDefines` detects
   UPM packages, and CFE normally arrives as a DLL (UnityNuGet or a manual copy), so the switch would be
   unreliable. An assembly definition with a *define constraint* that the user sets by hand is acceptable
   but offers nothing over the sample.
3. Compile the sample against CFE 3.7.0 in CI, in a project under `dotnet/` that references both
   libraries the way the experiment's console project does.

A code fix that rewrites CFE call sites to NOPE belongs to the analyzer package (#84), again without
a runtime dependency.

## 10. What this changes for the roadmap (#41)

1. **Optimise and gate on IL2CPP and Mono players, not on CoreCLR.** Unity 7 does not move mobile, console
   or web builds off IL2CPP and Boehm. CoreCLR is the runtime where NOPE's advantage is smallest and where
   the runtime itself removes the costs NOPE avoids: on Unity 7 (.NET 10) the closure pipeline allocates
   32 B and runs as fast as the closure-free one. A budget set on the BenchmarkDotNet project in `dotnet/`
   would optimise for the wrong machine; it is a regression tripwire, the player numbers are the product.
2. **State-passing overloads before anything exotic.** They are worth 3.8 times on IL2CPP and 5.9 times on
   the Mono player for code that needs context, and CFE has started to add them (3.7.0, six families).
   The window in which "allocation-free pipelines" is NOPE's claim alone closes if CFE finishes first.
3. **Do not build struct-functor operators into the general API.** They are no faster than a cached
   delegate on IL2CPP and Mono (section 4.3), CoreCLR inlines delegates by itself in the favourable case,
   and they add a generic parameter per call site. Keep them as the known answer if Burst operators are
   ever requested.
4. **The async operators cost 2.2 times a hand-written `async UniTask` method** when nothing suspends
   (95 against 43 ns on IL2CPP). The fast path brings that to 1.45 times. It adds 1 to 5 % when the source
   is pending on Unity's runtimes, so it needs the gate described in its issue, not a blanket rewrite.
5. **The `Awaitable` backend is half of the async claim and has never compiled** in the configurations the
   README describes (#46, #55). No `Awaitable` number exists. Fix and measure before 1.5.0 repeats the claim.
6. **Code size is the price of every new operator.** The reference scenario costs 2.0 MB of native code at
   IL2CPP's default stripping level. The parity policy (section 7) is built around that: one result type,
   tiers, generated backends, a size budget per release.
7. **Every differentiator in this document is additive.** 1.5.0 and 1.6.0 can deliver the positioning
   without waiting for the breaking decisions of #58, #59 and #62. Proposed order: 1.5.0 for debugging
   output, state-passing overloads, parity operators, the fast path, README and benchmark page, migration
   guide; 1.6.0 for analyzers, `NOPE.Unity` and the first adapter.
8. **Two opinions on open breaking decisions**, from the migration point of view:
   `default(Result<T, E>)` as a failure (#62 item 6) is the opposite of CFE and the safer of the two; keep
   it and document it. `Maybe<T>.From(destroyedObject)` (#62 item 8) can be solved without a breaking
   change by an explicit API in a Unity-specific assembly plus an analyzer; changing `From` itself would
   put a type test into every call and a `UnityEngine` reference into the core.
9. **UniTask detection through `versionDefines`** (#41, question 2) is also a positioning item: CFE in
   Unity needs a scoped registry, a `link.xml` under stripping and a global `ConfigureAwait` switch; NOPE
   should need one command and no define.
10. **Measurement facts for #72 and #75**: a heap-growth probe (`GC.GetTotalMemory` with the collector
    disabled, over tens of thousands of operations) measures allocation in non-development IL2CPP and Mono
    players, where the profiler recorders do not work; Unity 7.0.0a23 needs `-releaseCodeOptimization` for
    command-line player builds; on CoreCLR, BenchmarkDotNet's process per benchmark measures the JIT's best
    case (section 4.2); the six traps of section 8.2.
11. **The README's "zero-allocation" needs a qualifier now**, independent of any release.

## 11. Sources

All checked on 2026-12-08. Source code was read at the tagged version, not from memory.

**CSharpFunctionalExtensions**

- Repository, tag `v3.7.0` (commit `e0fc908`, 2026-03-02): <https://github.com/vkhorikov/CSharpFunctionalExtensions>.
  Files cited: `Result/ResultTE.cs`, `Result/Internal/ResultCommonLogic.cs`,
  `Result/Methods/Extensions/WithTransactionScope.cs`, `Result/Methods/Try.cs`, `Result/Methods/Of.cs`,
  `Maybe/Maybe.cs`
- NuGet 3.7.0: <https://www.nuget.org/packages/CSharpFunctionalExtensions/3.7.0>
- OpenUPM (UnityNuGet) package: <https://openupm.com/packages/org.nuget.csharpfunctionalextensions/>
- UniTask fork (2.38.0, 2023-04-07): <https://openupm.com/packages/ext.csharpfunctionalextensions.unitask/>
- Unofficial analyzers (1.4.1, last push 2024-07-03): <https://github.com/AlmarAubel/CSharpFunctionalExtensions.Analyzers>

**Other libraries**

- ErrorOr 2.1.1: <https://github.com/amantinband/error-or>
- FluentResults 4.0.0: <https://github.com/altmann/FluentResults>
- LanguageExt 5.0.0-beta-78 / 4.4.9: <https://github.com/louthy/language-ext>
- DotNext 6.16.0: <https://github.com/dotnet/dotNext>
- OneOf 3.0.271: <https://github.com/mcintyre321/OneOf>
- Optional 4.0.0: <https://github.com/nlkl/Optional>
- UniTask 2.5.11 (2026-05-19): <https://github.com/Cysharp/UniTask>; the IL2CPP pool workaround is in
  `src/UniTask/Assets/Plugins/UniTask/Runtime/CompilerServices/StateMachineRunner.cs`
- R3 1.3.1 (`R3.Result`, `R3.Unit`): <https://github.com/Cysharp/R3>
- VContainer 1.19.0: <https://github.com/hadashiA/VContainer>; MessagePipe 1.8.2:
  <https://github.com/Cysharp/MessagePipe>; MemoryPack 1.22.0: <https://github.com/Cysharp/MemoryPack>

**Unity 7**

- "Unity 7.0 Alpha is now available" (2026-10-05): <https://discussions.unity.com/t/unity-7-0-alpha-is-now-available/1738310>
- "CoreCLR, Scripting, and .NET Update, October 2026" (2026-10-05, first post later edited to announce
  .NET 10 and C# 14 from alpha 22; post 24, Unity staff, on IL2CPP and the Boehm GC):
  <https://discussions.unity.com/t/coreclr-scripting-and-net-update-october-2026/1738338>
- "CoreCLR, Scripting, and Serialization Update - June 2026" (2026-06-16): <https://discussions.unity.com/t/coreclr-scripting-and-serialization-update-june-2026/1723299>
- "Path to CoreCLR, 2026: Upgrade Guide" (2026-03-26): <https://discussions.unity.com/t/path-to-coreclr-2026-upgrade-guide/1714279>
- "CoreCLR, Scripting, and ECS Status Update - March 2026" (2026-03-06): <https://discussions.unity.com/t/coreclr-scripting-and-ecs-status-update-march-2026/1711852>
- Manual 7000.0, "NuGet package policy": <https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/script-compilation/msbuild/nuget-policy>
- Manual 7000.0, "Introduction to scripting back ends": <https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/scripting-backends/intro>
- Manual 7000.0, "CoreCLR scripting back end": <https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/scripting-backends/coreclr>
- Manual 7000.0, "IL2CPP scripting back end": <https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/scripting-backends/il2cpp>
- Manual 7000.0, "C# compiler and language version reference": <https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/overview-of-dot-net-in-unity/csharp-compiler>
- Manual 6000.0, "Configure managed code stripping" (default levels per back end):
  <https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/managed-code-stripping/configure>
- Runtime facts of 7000.0.0a23 measured by the runtime-test work: PR #57

**C# unions**

- ".NET Blog: Explore union types in C# 15" (2026-04-02): <https://devblogs.microsoft.com/dotnet/csharp-15-union-types/>
- Proposal and champion issue: <https://github.com/dotnet/csharplang/blob/main/proposals/unions.md>,
  <https://github.com/dotnet/csharplang/issues/9662>
- Roslyn language feature status: <https://github.com/dotnet/roslyn/blob/main/docs/Language%20Feature%20Status.md>
- .NET release index (.NET 11.0.0, 2026-11-10): <https://github.com/dotnet/core/blob/main/release-notes/releases-index.json>

**Measurements**

- Code and raw reports: [`docs/design/experiments/positioning/`](experiments/positioning/README.md)
- Machine: Apple M4 Max, macOS (Darwin 25.4.0), arm64. .NET SDK 9.0.202 (runtime 9.0.3), Unity 6000.0.85f2
  (Mono 6.13.0, IL2CPP), Unity 7000.0.0a23 (.NET 10.0.10-dev), UniTask 2.5.10 (2.5.11 on Unity 7),
  BenchmarkDotNet 0.14.0
