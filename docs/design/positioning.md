# Positioning: measurable reasons to choose NOPE over CSharpFunctionalExtensions

| | |
|---|---|
| Issue | #45 (part of the roadmap epic #40) |
| Date | 2026-12-08 |
| Measured | NOPE 1.4.1 (round 2: `develop` at `022f845`, including the dual-backend fix of #46) against CSharpFunctionalExtensions 3.7.0 (CFE below). Six reports are **first-round (`04779a1`, older harness; not rebuilt at `022f845`)**: `il2cpp-code-size-6000.0.85f2.txt` (byte-exact `size -m` section sizes read from those preserved builds), `mono-stripping-6000.0.85f2.txt`, `unity-6000.0.85f2-mono-jit.md`, `coreclr-net9-isolated-rows.md`, `coreclr-net9-benchmarkdotnet.md` and `burst-check-6000.0.85f2.md`. Each report header records its round and commit |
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
The sources and the measurements give a more nuanced picture — one that narrows NOPE's performance advantage in
Unity 7 and changes what 2.0 has to deliver:

1. **CFE is already one command away** in Unity 2022.3 and Unity 6 (OpenUPM, through UnityNuGet). Under
   Unity 7's NuGet policy (`MSBU0006`), the CFE NuGet package itself cannot reference Unity APIs and a UPM
   package cannot pull CFE through Unity 7's NuGet restore. However, a UPM package **can** depend on
   OpenUPM's `org.nuget.csharpfunctionalextensions` and use `UnityEngine` — verified in Unity 6000.0.85f2
   and Unity 7000.0.0a23 (section 2.3). Distribution is therefore **not** a moat for NOPE; what a third-party
   UPM bridge cannot change is CFE's core types, constructors, async surface and serialisation layout.
2. **Unity 7's CoreCLR player is desktop only**, while iOS, Android, consoles and WebGL stay on IL2CPP with
   the Boehm collector "for the foreseeable future". **Crucially, Unity 7 IL2CPP uses CoreCLR's class
   library**, not Unity 6's Mono class library. Most of the 23x async speed gap measured on Unity 6 IL2CPP
   comes from Unity 6's `Task` implementation, not from CFE: on Unity 7000.0.0a23 IL2CPP the same async flow
   is 2.4x faster against CFE on `Task` and 1.4x against CFE on `ValueTask` (which Unity 7 can load and
   which allocates 0 B when steps complete synchronously). Unity 6 IL2CPP and Unity 7 IL2CPP are different
   runtimes for this comparison, and every IL2CPP claim below names its version (section 4).
3. **What holds on both Unity 6 and Unity 7 IL2CPP** (and on Unity 6 Mono):
   - **0 B async on UniTask**, both when steps complete synchronously and with real suspensions: on Unity 7
     IL2CPP, **95.4 ns / 0 B** against CFE on `Task` **227 ns / 610 B** (hand-written `async Task`:
     104 ns / 282 B) and CFE on `ValueTask` **134 ns / 0 B**; with two suspensions, **380 ns / 0 B** against
     **692 ns / 1,184 B** (`Task`) and **739 ns / 1,207 B** (`ValueTask`). On Unity 6 IL2CPP, **106 ns / 0 B**
     against CFE on `Task` **2,474 ns / 708 B** (hand-written `async Task`: 993 ns / 331 B), and
     **507 ns / 0 B** against **1,618 ns / 2,658 B** with two suspensions. NOPE on `Awaitable` also
     allocates 0 B, but costs **745 ns** (Unity 7 IL2CPP) to **1,721 ns** (Unity 6 IL2CPP) when steps
     complete synchronously and is slower than CFE on `Task` when suspending.
   - **Plain `struct` error (without `IEquatable<T>`)**: **27.2 ns / 0 B** against CFE **236 ns / 376 B**
     on Unity 7 IL2CPP (**about 8x**; 7.9x–8.7x across runs due to 15–20 % spread on the CFE row), and
     **32.4 ns / 0 B** against **441 ns / 404 B** on Unity 6 IL2CPP (**13.6x**). With `IEquatable<T>`, CFE drops to 0 B on CoreCLR and Unity 7 IL2CPP (34.1 ns against
     26.7 ns) and 27 B on Unity 6 IL2CPP (57.1 ns against 32.5 ns).
   - **Capturing lambdas allocate 486 B per pipeline in both libraries on both Unity 6 and Unity 7 IL2CPP**,
     because IL2CPP does not perform .NET 10 CoreCLR's escape analysis. State-passing overloads (#81) remove
     that allocation completely on every runtime (Unity 7 IL2CPP: 89.2 ns / 486 B becomes 23.5 ns / 0 B;
     Unity 6 IL2CPP: 97.6 ns / 486 B becomes 26.8 ns / 0 B). CFE 3.7.0 has `TContext` overloads for six
     method families only and none for `Bind`, `Ensure`, `Tap` or `Match`.
   - **Code size and stripping** (scoped accurately; `il2cpp-code-size-6000.0.85f2.txt` and
     `mono-stripping-6000.0.85f2.txt` are first-round `04779a1` reports, not rebuilt at `022f845`): at
     Unity 6 IL2CPP's default stripping level (Minimal) NOPE adds 1,980,417 B of sections (+2.01 MB file
     size) against CFE's 4,769,667 B (+4.85 MB), while at High stripping CFE is 9.5 % smaller by exact
     section size (+249,127 B against +275,213 B; section 4.6 — starting gate budgets must be re-measured on
     `develop`). In a Unity 6 Mono player with non-default managed stripping (Minimal or High, no `link.xml`),
     CFE's `Result` extensions throw `TypeInitializationException` on first use (Minimal reproduced in round 2
     at `022f845`); that failure does **not** occur on IL2CPP, and Mono is removed in Unity 7.
4. **NOPE does not win everywhere, and the README must stop implying it.** With capturing lambdas, the
   style of the README's own examples, NOPE allocates as much as CFE on every runtime. On CoreCLR and Unity 7
   IL2CPP, pipeline speed gaps are small (1.2x to 2.4x); the exception is a plain `struct` error without
   `IEquatable<T>` (about 8x on Unity 7 IL2CPP, 4.1x on .NET 9). On Unity 7 IL2CPP, CFE's `ValueTask` API is loadable and
   allocates 0 B on synchronous completion. NOPE does **not** marshal continuations back to the main thread —
   a pipeline continues where its source completes (20 of 20 runs stay off the main thread when a
   `UniTaskCompletionSource` completes on a worker thread, where CFE with `DefaultConfigureAwait = true`
   returns 0 of 20). NOPE on `Awaitable` is 7x to 16x slower than UniTask. CFE prints `Success(42)` where
   NOPE prints a type name, puts its types in one primary namespace (`CSharpFunctionalExtensions`) where NOPE
   1.4.1 splits them across three, and has five times the API (section 4.8).
5. **Measured inputs vs open product question for 2.0 (#121).** State-passing overloads (#81) remove the
   486 B capturing-lambda allocation on both Unity 6 and Unity 7 IL2CPP, and the contract-keeping sync fast
   path (#82) cuts ~32 % off sync-completed UniTask pipelines on both IL2CPP versions. On the broader
   positioning question, the measurements establish two facts: (i) on Unity 7 IL2CPP the **speed** gap
   narrows (1.3x sync, 1.4x–2.4x async), while the **allocation** gap remains for async `Task` pipelines
   (610–1,184 B), suspending `ValueTask` pipelines (1,207 B), and plain `struct` errors without
   `IEquatable<T>` (376 B), with CFE's `ValueTask` path also reaching 0 B on sync completion; (ii) an
   external UPM package over OpenUPM CFE compiles and runs on both Unity 6 and Unity 7, and a reviewer
   probe showed that 0 B state-passing overloads can be written outside CFE; an external CFE analyzer
   already exists, this PR's own UPM bridge built a destroyed-object helper over CFE, and CFE already has a
   single primary namespace. How much Unity developers
   value those allocation differences, which Unity-specific capabilities genuinely require owning the core
   types, and which ones an external layer over CFE could equally provide are **product questions handed to
   the 2.0 direction research (#121)** rather than conclusions settled by these measurements (sections 6 and
   10).

**Positioning in one sentence:** NOPE is the `Result<T, E>` and `Maybe<T>` library built for Unity's
AOT/Boehm runtimes: zero-allocation sync and UniTask pipelines with non-capturing lambdas (and with
state-passing overloads once #81 ships), for any error type; no hidden thread hops or global static
settings; zero package dependencies; and every performance number measured in Unity players.

### Verdict on each thesis

| Thesis | Verdict | Deciding measurement | Section |
|---|---|---|---|
| UniTask / `Awaitable`-native async beats `Task` / `ValueTask` | **Proven for 0 B allocation everywhere; timing gap narrows sharply in Unity 7; `Awaitable` is slow** | Unity 7 IL2CPP: NOPE UniTask 95.4 ns / 0 B vs CFE `Task` 227 ns / 610 B (2.4x) and CFE `ValueTask` 134 ns / 0 B (1.4x); with suspensions 380 / 0 B vs 692 / 1,184 B (`Task`) and 739 / 1,207 B (`ValueTask`). Unity 6 IL2CPP: 106 / 0 B vs 2,474 / 708 B (hand-written `Task`: 993 ns). `Awaitable` is 0 B at 745 ns (Unity 7 IL2CPP) and 1,721 ns (Unity 6 IL2CPP), and slower than CFE `Task` when suspending | 4.5 |
| Synchronous fast paths for async operators | **Proven (contract-keeping)** when steps complete synchronously; modest cost when suspending, so it ships behind a gate | With `try`/`catch -> UniTask.FromException`: minus 32 % on Unity 6 IL2CPP (106 -> 71.8 ns), minus 32 % on Unity 7 IL2CPP (95.4 -> 64.9 ns), minus 33 % on Unity 6 Mono, minus 22 % on .NET 9; plus 3 to 6 % on Unity players and plus 14 % on .NET 9 with suspensions | 4.5 |
| Delegate-free struct-functor overloads, "inline everywhere" | **Rejected** as a general API | Unity 6 IL2CPP 28.3 vs 28.6 ns, Unity 7 IL2CPP 23.3 vs 24.8 ns, Unity 6 Mono 79.4 vs 73.7 ns (cached delegate). Only a JIT with inlining gains (.NET 9: 4.6 vs 12.2 ns; Unity 7 CoreCLR: 6.4 vs 11.7 ns) | 4.3, 6.3 |
| Burst compatibility | **Narrowed**: the types compile under Burst today, the operators cannot without struct functors | Burst 1.8.30 (round 1 `04779a1`): construct, branch, `TryGetValue` compile; `Map(Func)` is `BC1016` | 4.7 |
| IL2CPP speed | **Proven on both versions, but much smaller on Unity 7** | Unity 6 IL2CPP: 2.0x mixed, 3.6x failure, 13.6x plain `struct` error (no `IEquatable<T>`). Unity 7 IL2CPP: 1.3x mixed, 1.4x failure, ~8x (7.9x–8.7x) plain `struct` error | 4.3, 4.4 |
| IL2CPP code size | **Proven at default stripping (Minimal), rejected at High** | Unity 6 IL2CPP first-round (`04779a1`) byte-exact section sizes (`size -m`): Minimal +1,980,417 B vs +4,769,667 B (+2.01 vs +4.85 MB file); High +275,213 B vs +249,127 B (CFE 9.5 % smaller; re-measure on `develop` before gating) | 4.6 |
| Fewer allocations per pipeline | **Split.** Equal with capturing lambdas on every runtime (including 486 B on Unity 7 IL2CPP); NOPE 0 B on non-capturing lambdas and plain `struct` errors. State-passing overloads settle it | Unity 6 & 7 IL2CPP: 486 B with closures in both libraries; 0 B with state overloads (26.8 / 23.5 ns ref state, 29.5 / 26.5 ns tuple state). CFE boxes a plain `struct` error at 376 B (Unity 7 IL2CPP) to 404 B (Unity 6 IL2CPP) | 4.4 |
| Unity semantics: destroyed-object-aware `Maybe`, serialisable optional | **An opening for core-type design only, not distribution.** Both libraries are wrong today; an external UPM bridge can add helpers over OpenUPM CFE, but cannot change CFE's core types or serialised fields | `Maybe<GameObject>.From(destroyed).HasValue` is `true` for both on all four players; a local UPM bridge over OpenUPM CFE compiled and ran on Unity 6 and Unity 7 (`UnityMaybe.FromUnity` returns `false`) | 2.3, 4.7 |
| Ecosystem adapters (R3, VContainer, MessagePipe, MemoryPack) | **Unproven.** Nothing to measure yet and no recorded demand; R3 first because its `Result` and `Unit` collide with NOPE's names | n/a | 6.1 |
| Analyzers | **Plausible, not measured.** CFE has no official analyzer; the unofficial one has one rule family and no commit since 2024-07 | n/a | 2.1, 6.1 |
| Debugging experience | **Rejected: NOPE is behind** | `Debug.Log(result)` prints the type name | 6.2 |
| Not in the task: stripping robustness | **Narrow finding for Unity 6 Mono only** | CFE throws `TypeInitializationException` on first `Result` extension call in Unity 6 Mono with non-default stripping (Minimal or High, no `link.xml`); does **not** occur on IL2CPP, and Mono is gone in Unity 7 | 4.6 |
| Not in the task: thread affinity | **Reclassified (not a win for NOPE; source-dependent)** | NOPE continues where its source completes: 0/20 off-main for `Task.Run().AsUniTask()` (context captured by `AsUniTask`), but **20/20 off-main** for a worker-completed `UniTaskCompletionSource` or `SwitchToThreadPool()`. CFE default is 20/20 off-main; CFE with `DefaultConfigureAwait = true` is **0/20 off-main** for both `Task.Run` and `TaskCompletionSource` | 4.5 |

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
- **Context overloads** (`TContext`, to avoid closures) exist since 3.3.0 (present in 3.7.0) for six
  method families only:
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

The quotes describe what Unity's MSBuild pipeline does with packages it restores from NuGet. They do not
cover a UPM package that depends on the UnityNuGet repackaging of CFE on OpenUPM (section 2.2), and that
case was tested (`unity/upm-bridge-check.sh`, `results/upm-package-depending-on-cfe.md`): a local UPM
package whose `package.json` lists `"org.nuget.csharpfunctionalextensions": "3.7.0"` and whose code uses
both CFE and `UnityEngine` resolved, compiled and ran in Unity 7000.0.0a23 and in Unity 6000.0.85f2, with no
`MSBU0006` or `MSBU0007`. Its `UnityMaybe.FromUnity(destroyedGameObject)` returns no value, which CFE's own
`Maybe.From` does not (section 4.7). The consumer needs the OpenUPM scoped registry, and the DLL it gets is
the `netstandard2.0` build, without CFE's `ValueTask` API.

What this means for the comparison:

1. **The CFE NuGet package itself cannot become Unity-aware**: a NuGet package that references
   `UnityEngine` is blocked (`MSBU0006`), and a UPM package cannot pull CFE through Unity 7's NuGet restore.
2. **A third party can still ship a "CFE for Unity" UPM package on top of the OpenUPM build**, and other
   UPM packages can depend on it. Distribution is therefore not a moat for NOPE. Either library can be a
   dependency of a Unity package; NOPE needs no scoped registry and no third-party repackaging to be one.
3. **What such a bridge cannot change is CFE's core.** It can add helpers next to CFE's types (a
   destroyed-object-aware `Maybe` factory, as tested), but not change those types or their operators:
   UniTask or `Awaitable` shapes for every async operator mean re-implementing the async half of the
   library (the UniTask fork did that for CFE 2.38.0 and has been frozen since 2023-04-07); a
   Unity-serialisable `Maybe` or `Result` needs fields that Unity's serialiser can see, which only the owner
   of the type can add; and the boxing guard in the constructor, the `System.Transactions` initialiser, the
   four result types and the global configuration stay. The technical boundary between the two libraries is
   therefore in those core-type design decisions (assuming CFE's owner does not publish a Unity package), not
   in installability.
4. Mobile, consoles and web stay on IL2CPP with the Boehm collector. On Unity 7, however, IL2CPP uses
   CoreCLR's class library (manual, "Introduction to scripting back ends"), and most of the async gap measured
   on Unity 6 IL2CPP comes from Unity 6's class library (section 4.5). Unity 6 and Unity 7 IL2CPP are
   therefore two different runtimes for this comparison, and every IL2CPP number below names its version.

### 2.4 C# unions

- The `union` keyword is a **C# 15 / .NET 11** feature (preview since .NET 11 Preview 2, Microsoft blog of
  2026-04-02; .NET 11.0.0 shipped 2026-11-10). Unity 7.0 is on C# 14 / .NET 10, so unions are not available
  in Unity 7.0.
- They are *type unions*: a compiler-generated union stores its case in a single `object?` field, so
  **value-type cases are boxed**. `Result<int, MyErrorEnum>` as a language union would allocate on every
  construction.
- A hand-written type can opt in to the pattern-matching support with `[Union]`, one-parameter constructors
  and a `Value` property typed `object?`, and can avoid boxing with the `HasValue` / `TryGetValue(out T)`
  access pattern. Because NOPE's `Value` property is already typed `T`, opting in on `Result<T, E>` requires
  a separate member provider (`IUnionMembers`, or a redesign in 2.0), and `Result<T, T>` has two identical
  case types that a type pattern cannot distinguish. A struct-based library can still offer exhaustive
  `switch` without giving up its layout where `T` and `E` differ.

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
  sources of `develop` at `022f845`, compiled unchanged) and with CFE 3.7.0 from NuGet. A checksum over 4,096
  operations must agree between the three, otherwise the row is rejected. The async variants load the item
  and reserve the slot asynchronously, once with every step completing synchronously (a cache hit) and once
  with two real suspensions per operation, on UniTask, `UnityEngine.Awaitable` (Unity players, enabled
  together with UniTask since #46), `Task`, and `ValueTask` (where the runtime loads CFE's `net8.0` asset).
- **Variants.** Capturing lambdas (how most code is written), non-capturing `static` lambdas, four error
  payloads (an enum, a string, a plain struct, a struct with `IEquatable<T>`), and prototypes that are not
  part of NOPE (`Scenarios/NopePrototypes.cs`): state-passing overloads (with both reference-type state and
  `ValueTuple` state), struct-functor overloads, and a synchronous fast path for the async overloads both
  with the exception-preserving `try`/`catch -> UniTask.FromException` guard required by #82 and without it
  (kept only as an upper bound).
- **Runtimes.** .NET 9.0.3 CoreCLR (console); Unity 7000.0.0a23 CoreCLR player (`.NET 10.0.10-dev`);
  Unity 7000.0.0a23 IL2CPP player (Release, arm64, CoreCLR class library, Boehm GC); Unity 6000.0.85f2 Mono
  player (Mono 6.13.0, Boehm GC) and IL2CPP player (Release, arm64, Mono class library, Boehm GC); and the
  Mono binary of the Unity 6 editor running the console harness (SGen GC), as a quick check. Apple M4 Max,
  macOS. CFE is used in the asset each runtime would really load: `net8.0` on CoreCLR and Unity 7 IL2CPP,
  `netstandard2.0` on Unity 6.
- **Harness.** Custom, because BenchmarkDotNet cannot run inside a player. Console: three interleaved passes
  over all rows, 15 iterations of about 100 ms per row and pass. Players: 1,024 operations per frame, five
  interleaved passes, 15 iterations of 16 frames per row and pass. Allocation is measured in separate passes.
  All rows of a report share one process. BenchmarkDotNet cross-checks the CoreCLR numbers (end of section
  4.2).
- **Statistic.** The tables show the **minimum** over all iterations of a row. The machine was shared with
  other Unity jobs, so interleaved passes and the minimum are used to reject transient interference; medians
  are in the report files and any timing that could not be repeated cleanly is marked.
- Six measurement traps had to be fixed before the numbers made sense; they are part of the benchmark plan
  (section 8.2).

### 4.2 Results

Minimum ns per operation / bytes allocated per operation, from the six report files in
[`experiments/positioning/results/`](experiments/positioning/results/) (generated as `summary.md`; the
report files also contain the medians). "Prototype" rows are not part of NOPE. The `Unity 6 Mono JIT (console)`
column is from the first round at `04779a1` (not repeated cleanly while another worker held the machine above
load average 300; its fast-path row is therefore listed on the unguarded row, and the player columns carry
the full second-round set).

**1. Sync purchase pipeline, enum error**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player | Unity 7 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|---:|
| mixed 70/30 | baseline (hand-written) | 3.9 / 0 B | 2.1 / 0 B | 12.0 / 0 B | 15.8 / 0 B | 11.8 / 0 B | 10.2 / 0 B |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 24.6 / 224 B | 11.3 / 32 B | 89.6 / 416 B | 400 / 484 B | 97.6 / 486 B | 89.2 / 486 B |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 26.7 / 224 B | 13.2 / 32 B | 100 / 437 B | 408 / 511 B | 127 / 514 B | 97.2 / 486 B |
| mixed 70/30 | NOPE prototype, state overloads | 10.3 / 0 B | 9.9 / 0 B | 64.6 / 0 B | 75.8 / 0 B | 26.8 / 0 B | 23.5 / 0 B |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 10.7 / 0 B | 10.2 / 0 B | n/a | 88.3 / 0 B | 29.5 / 0 B | 26.5 / 0 B |
| mixed 70/30 | NOPE prototype, struct functors | 4.6 / 0 B | 6.4 / 0 B | 57.7 / 0 B | 79.4 / 0 B | 28.3 / 0 B | 23.3 / 0 B |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 12.2 / 0 B | 11.7 / 0 B | 63.4 / 0 B | 73.7 / 0 B | 28.6 / 0 B | 24.8 / 0 B |
| mixed 70/30 | CFE 3.7.0, static lambdas | 15.6 / 0 B | 13.9 / 0 B | 80.9 / 21 B | 99.1 / 27 B | 57.1 / 27 B | 32.9 / 0 B |
| all succeed | baseline (hand-written) | 3.8 / 0 B | 2.4 / 0 B | 10.5 / 0 B | 14.3 / 0 B | 8.3 / 0 B | 7.3 / 0 B |
| all succeed | NOPE 1.4.1, static lambdas | 9.4 / 0 B | 9.7 / 0 B | 58.1 / 0 B | 68.8 / 0 B | 25.6 / 0 B | 21.7 / 0 B |
| all succeed | CFE 3.7.0, static lambdas | 13.8 / 0 B | 11.6 / 0 B | 71.6 / 0 B | 80.7 / 0 B | 44.1 / 0 B | 30.4 / 0 B |
| all fail at step 1 | baseline (hand-written) | 4.1 / 0 B | 3.2 / 0 B | 6.5 / 0 B | 7.1 / 0 B | 5.2 / 0 B | 5.4 / 0 B |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 8.0 / 0 B | 7.1 / 0 B | 37.9 / 0 B | 45.9 / 0 B | 17.5 / 0 B | 15.4 / 0 B |
| all fail at step 1 | CFE 3.7.0, static lambdas | 11.9 / 0 B | 9.1 / 0 B | 59.5 / 72 B | 119 / 95 B | 63.3 / 95 B | 21.1 / 0 B |

**2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player | Unity 7 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|---:|
| string error | NOPE 1.4.1 Result<T,string> | 7.5 / 0 B | 7.0 / 0 B | 84.7 / 0 B | 179 / 0 B | 37.6 / 0 B | 31.0 / 0 B |
| string error | CFE 3.7.0 Result<T> | 12.5 / 0 B | 10.1 / 0 B | 128 / 0 B | 224 / 0 B | 48.4 / 0 B | 37.5 / 0 B |
| struct error (no IEquatable) | NOPE 1.4.1 | 7.4 / 0 B | 7.0 / 0 B | 77.3 / 0 B | 106 / 0 B | 32.4 / 0 B | 27.2 / 0 B |
| struct error (no IEquatable) | CFE 3.7.0 | 30.4 / 113 B | 23.6 / 113 B | 383 / 360 B | 730 / 478 B | 441 / 404 B | 236 / 376 B |
| struct error (IEquatable) | NOPE 1.4.1 | 7.7 / 0 B | 7.0 / 0 B | 77.7 / 0 B | 106 / 0 B | 32.5 / 0 B | 26.7 / 0 B |
| struct error (IEquatable) | CFE 3.7.0 | 11.6 / 0 B | 9.4 / 0 B | 102 / 21 B | 130 / 27 B | 57.1 / 27 B | 34.1 / 0 B |

**3. Maybe: dictionary lookup, filter, map, default**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player | Unity 7 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|---:|
| mixed ids | baseline (hand-written) | 3.8 / 0 B | 3.5 / 0 B | 10.4 / 0 B | 15.1 / 0 B | 8.6 / 0 B | 7.0 / 0 B |
| mixed ids | NOPE 1.4.1 | 8.9 / 0 B | 4.0 / 0 B | 48.5 / 0 B | 62.3 / 0 B | 21.9 / 0 B | 20.1 / 0 B |
| mixed ids | CFE 3.7.0 | 10.6 / 0 B | 5.8 / 0 B | 63.7 / 12 B | 80.0 / 15 B | 40.1 / 15 B | 26.5 / 0 B |

**4. Async pipeline, every step completes synchronously (cache hit)**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player | Unity 7 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|---:|
| mixed 70/30 | baseline: hand-written async UniTask | 33.7 / 0 B | 39.1 / 0 B | 112 / 0 B | 136 / 0 B | 48.5 / 0 B | 41.3 / 0 B |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 73.0 / 0 B | 76.4 / 0 B | 265 / 0 B | 322 / 0 B | 106 / 0 B | 95.4 / 0 B |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask (contract-keeping) | 56.9 / 0 B | 54.7 / 0 B | n/a | 216 / 0 B | 71.8 / 0 B | 64.9 / 0 B |
| mixed 70/30 | NOPE prototype, fast path without exception guard (upper bound) | 38.4 / 0 B | 37.5 / 0 B | 171 / 0 B | 211 / 0 B | 67.3 / 0 B | 59.6 / 0 B |
| mixed 70/30 | baseline: hand-written async Awaitable | n/a | 633 / 0 B | n/a | 1254 / 0 B | 798 / 0 B | 352 / 0 B |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | n/a | 1359 / 0 B | n/a | 2738 / 0 B | 1721 / 0 B | 745 / 0 B |
| mixed 70/30 | baseline: hand-written async Task | 30.8 / 220 B | 28.6 / 220 B | 180 / 244 B | 485 / 283 B | 993 / 331 B | 104 / 282 B |
| mixed 70/30 | CFE 3.7.0 on Task | 68.4 / 484 B | 58.5 / 484 B | 477 / 544 B | 1086 / 626 B | 2474 / 708 B | 227 / 610 B |
| mixed 70/30 | baseline: hand-written async ValueTask | 46.2 / 0 B | 42.9 / 0 B | n/a | n/a | n/a | 65.2 / 0 B |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 106 / 0 B | 90.9 / 0 B | n/a | n/a | n/a | 134 / 0 B |

**5. Async pipeline, two real suspensions per operation**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player | Unity 7 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|---:|
| all succeed | baseline: hand-written async UniTask | 133 / 0 B | 119 / 0 B | 486 / 0 B | 698 / 0 B | 286 / 0 B | 214 / 0 B |
| all succeed | NOPE 1.4.1 on UniTask | 250 / 0 B | 243 / 0 B | 915 / 0 B | 1300 / 0 B | 507 / 0 B | 380 / 0 B |
| all succeed | NOPE prototype, sync fast path on UniTask (contract-keeping) | 286 / 0 B | 261 / 0 B | n/a | 1338 / 0 B | 529 / 0 B | 402 / 0 B |
| all succeed | NOPE prototype, fast path without exception guard (upper bound) | 273 / 0 B | 263 / 0 B | 933 / 0 B | 1342 / 0 B | 523 / 0 B | 398 / 0 B |
| all succeed | baseline: hand-written async Awaitable | n/a | 1286 / 0 B | n/a | 2162 / 0 B | 1492 / 0 B | 624 / 0 B |
| all succeed | NOPE 1.4.1 on Awaitable | n/a | 2231 / 0 B | n/a | 4000 / 0 B | 2653 / 0 B | 1150 / 0 B |
| all succeed | baseline: hand-written async Task | 164 / 544 B | 172 / 544 B | 903 / 1176 B | 2332 / 1405 B | 920 / 1425 B | 400 / 696 B |
| all succeed | CFE 3.7.0 on Task | 310 / 968 B | 305 / 968 B | 1667 / 2200 B | 4236 / 2607 B | 1618 / 2658 B | 692 / 1184 B |
| all succeed | baseline: hand-written async ValueTask | 186 / 464 B | 177 / 464 B | n/a | n/a | n/a | 362 / 536 B |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 363 / 1056 B | 368 / 1056 B | n/a | n/a | n/a | 739 / 1207 B |

**Cross-check with BenchmarkDotNet** (`results/coreclr-net9-benchmarkdotnet.md`, .NET 9, from the first round
at `04779a1`; rows that other jobs on the machine disturbed are left out):

| Row | Console harness (minimum, round 1) | BenchmarkDotNet (mean) |
|---|---:|---:|
| NOPE on UniTask, steps complete synchronously | 67.8 ns / 0 B | 72.6 ns / 0 B |
| Prototype fast path (unguarded, round 1), same scenario | 34.7 ns / 0 B | 33.4 ns / 0 B |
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
(`results/coreclr-net9-isolated-rows.md`, round 1, two passes; exact single-process numbers vary by a few
nanoseconds between runs, e.g. 10.5 to 13.5 ns for CFE static lambdas):

| .NET 9, mixed 70/30, minimum ns per operation | Shared process (round 1) | One process per row |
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

**IL2CPP code size** (`results/il2cpp-code-size-6000.0.85f2.txt`, **first-round `04779a1` builds and
first-round harness — not rebuilt at `022f845`**; Unity 6000.0.85f2 macOS arm64 player, the same scenario
set per library, each compared with a project that contains UniTask and the hand-written baseline only).
Because `GameAssembly.dylib` and its segments move in 16 kB pages on arm64 macOS (so a small unrelated edit
can shift a file-size delta by 16,384 B when one build crosses a page boundary), `unity/sizes.sh` reports
**byte-exact section sizes** (`size -m`: `sections` = all non-zerofill sections, `code` = `__text` +
`il2cpp`) alongside the page-rounded file size. The `sections` and `code` figures below were read via
`size -m` from those preserved round-1 (`04779a1`) builds and must be re-measured on `develop` before a CI
size gate uses them as starting budgets:

| Managed stripping level (Unity 6000.0.85f2 IL2CPP, round 1 `04779a1`) | Baseline (`sections` / `code` / file) | NOPE adds (`sections` / `code` / file) | CFE adds (`sections` / `code` / file) |
|---|---:|---:|---:|
| Minimal (the IL2CPP default) | 18,038,469 / 14,212,192 / 18,374,918 B | **+1,980,417 / +1,387,468 / +2,010,256 B** (+92,876 B metadata) | +4,769,667 / +2,658,664 / +4,852,352 B (+465,540 B metadata) |
| High | 10,688,328 / 8,392,772 / 10,903,062 B | +275,213 / +211,960 / +299,296 B (+16,976 B metadata) | **+249,127 / +182,880 / +266,112 B** (+24,040 B metadata) |

All six stripped Unity 6 IL2CPP players ran every scenario of their variant.

### 4.3 Synchronous pipelines

- **NOPE is faster than CFE on every runtime, by a factor that shrinks in Unity 7.**
  Non-capturing lambdas, 70 % success: 12.2 against 15.6 ns on .NET 9 (1.3 times), 11.7 against 13.9 ns on
  Unity 7 CoreCLR (1.2 times), 73.7 against 99.1 ns on the Unity 6 Mono player (1.3 times), 28.6 against
  57.1 ns on **Unity 6 IL2CPP** (2.0 times), and 24.8 against 32.9 ns on **Unity 7 IL2CPP** (1.3 times).
  On the failure path the gap is 1.3 to 1.5 times on CoreCLR and **Unity 7 IL2CPP** (15.4 against 21.1 ns;
  0 B for both), 2.6 times on Unity 6 Mono (45.9 against 119 ns) and 3.6 times on **Unity 6 IL2CPP** (17.5
  against 63.3 ns), because CFE's failure guard allocates on Unity 6's Mono class library (4.4) and stops
  allocating for enum and `IEquatable<T>` errors on Unity 7's CoreCLR class library.
- **Both cost a multiple of hand-written code**: NOPE's pipeline is 2.4 times the baseline on Unity 6 and
  Unity 7 IL2CPP, 3.1 times on .NET 9, 4.7 times on Unity 6 Mono. In absolute terms that is 8 to 58 ns for
  a four-step flow.
- **Struct functors pay off only under a JIT that inlines them.** They come close to the hand-written
  baseline on .NET 9 (4.6 against 3.9 ns) and nearly halve the cost on Unity 7 CoreCLR (6.4 against
  11.7 ns). Even there the JIT often does the same for delegates by itself when the call sites see a single
  lambda. On the Unity 6 Mono player (79.4 against 73.7 ns), on **Unity 6 IL2CPP** (28.3 against 28.6 ns),
  and on **Unity 7 IL2CPP** (23.3 against 24.8 ns) they are no faster than a cached delegate. They also need
  explicit type arguments at each call
  (`.EnsureF<Item, GameError, LevelOk>(new LevelOk { Player = player }, error)`) and cannot be written as
  lambdas. **Verdict: rejected as a general API** (section 6.3).

### 4.4 Allocations

- **With capturing lambdas the two libraries are the same on every runtime.** 224 B per operation each on
  .NET 9; 32 B each on Unity 7 CoreCLR; 484 and 511 B on the Unity 6 Mono player; 486 and 514 B on
  **Unity 6 IL2CPP**; and **486 B each on Unity 7 IL2CPP**. The closures and delegates dominate, and the
  time differences between the two libraries are within run-to-run noise (e.g. 400 against 408 ns on Unity 6
  Mono; earlier runs ordered them the other way). The README's "zero-allocation" is not true for this style,
  which is the style of the README's own examples.
- **The price of a closure depends heavily on the runtime — and stays high on Unity 7 IL2CPP.** The same
  NOPE pipeline with and without captures: 24.6 against 12.2 ns on .NET 9, 97.6 against 28.6 ns on
  **Unity 6 IL2CPP**, **89.2 against 24.8 ns on Unity 7 IL2CPP**, and 400 against 73.7 ns on the Unity 6
  Mono player. On Unity 7 CoreCLR (desktop) the difference is gone (11.3 against 11.7 ns, 32 B): .NET 10
  keeps most of these objects off the heap. Because IL2CPP does not do that escape analysis, capturing
  lambdas remain a 486 B allocation on every mobile, console and web build in Unity 7 as well as Unity 6.
- **State-passing overloads remove it on every runtime**: 0 B everywhere. With reference-type state they
  match non-capturing lambdas (26.8 ns on Unity 6 IL2CPP, 3.6 times faster than closures; 23.5 ns on Unity 7
  IL2CPP, 3.8 times faster; 75.8 ns on Unity 6 Mono, 5.3 times faster), while the code still reads
  `.Ensure((item, p) => item.Price <= p.Gold, player, error)`. Passing a `ValueTuple` as state — what a
  caller writes as soon as a step needs two values — is also **0 B** on every runtime, with a small value-copy
  overhead on IL2CPP and Mono: 29.5 against 28.6 ns on Unity 6 IL2CPP, 26.5 against 24.8 ns on Unity 7
  IL2CPP, 88.3 against 73.7 ns on Unity 6 Mono, and parity on CoreCLR (10.7 against 12.2 ns on .NET 9; 10.2
  against 11.7 ns on Unity 7 CoreCLR). Note that unlike reference-type state (which IL2CPP shares across
  instantiations), each value-type `TState` produces its own IL2CPP generic instantiation. CFE 3.7.0 has
  `TContext` overloads for `Result.Map`, `MapError`, `MapIf` and three `Maybe` methods only; its `Bind`,
  `Ensure`, `Tap` and `Match` have none, so the purchase flow cannot be written without closures in CFE.
  **Verdict: proven on both Unity 6 and Unity 7 IL2CPP, and the cheapest large win available.**
- **CFE boxes a plain `struct` error (without `IEquatable<T>`) on every runtime; NOPE never does.** A plain
  `struct` error without `IEquatable<T>` costs CFE 113 B per operation on CoreCLR (30.4 against 7.4 ns on
  .NET 9, 23.6 against 7.0 ns on Unity 7 CoreCLR), 478 B on the Unity 6 Mono player (730 against 106 ns,
  6.9 times), 404 B on **Unity 6 IL2CPP** (441 against 32.4 ns, **13.6 times**), and **376 B on Unity 7
  IL2CPP** (236 against 27.2 ns, **about 8 times** — 7.9x–8.7x across runs due to 15–20 % spread on the CFE
  row). Once the error struct implements `IEquatable<T>`, CFE's
  allocation disappears on CoreCLR and on **Unity 7 IL2CPP** (34.1 against 26.7 ns, 0 B each), while 27 B
  remain on Unity 6 Mono and Unity 6 IL2CPP (57.1 against 32.5 ns). The same split holds for `enum` errors
  and `Maybe`: CFE allocates 15 to 95 B on Unity 6 Mono and Unity 6 IL2CPP, and **0 B** on CoreCLR and
  Unity 7 IL2CPP. NOPE is at 0 B in every one of these rows on every runtime.
- **A console run on Mono understates allocation cost.** The closure pipeline takes about 90 ns under the
  editor's Mono with SGen and 400 ns in a real Unity 6 Mono player with Boehm. Allocation claims must be
  measured in players.

### 4.5 Async

The async rows use non-capturing lambdas for both libraries, so the allocations shown are those of the
async machinery alone; a capturing lambda adds the same closure cost to either library.

- **Steps that complete synchronously** (cache hits, already-loaded assets): NOPE on UniTask allocates
  **0 B** on every runtime. CFE on `Task` allocates 484 B on CoreCLR, 626 B on the Unity 6 Mono player,
  708 B on Unity 6 IL2CPP and **610 B on Unity 7 IL2CPP**. Time depends heavily on the class library:
  - **Unity 6 IL2CPP** (Mono class library): NOPE on UniTask **106 ns / 0 B** against CFE on `Task`
    **2,474 ns / 708 B** (23 times). That gap is mostly Unity 6's `Task` implementation, not CFE: a
    hand-written `async Task<T>` method with a struct result costs **993 ns / 331 B** there, against
    48.5 ns for hand-written UniTask. A sample profile of the Unity 6 IL2CPP player during these rows is
    dominated by runtime type-metadata lookups under a lock (`Type.GetTypeFromHandle`,
    `il2cpp::metadata::Il2CppTypeHash::Hash`).
  - **Unity 7 IL2CPP** (CoreCLR class library): hand-written `async Task<T>` drops from 993 ns to
    **104 ns / 282 B**, so the 23x gap disappears. NOPE on UniTask is **95.4 ns / 0 B** against CFE on
    `Task` **227 ns / 610 B** (**2.4 times**) and against CFE on **`ValueTask` 134 ns / 0 B** (**1.4 times**,
    with 0 B allocated — Unity 7 IL2CPP loads CFE's `net8.0` asset).
  - **Unity 6 Mono player**: 322 ns / 0 B against 1,086 ns / 626 B (3.4 times).
  - **CoreCLR** (.NET 9 and Unity 7 desktop): time parity or CFE slightly ahead on `Task` (73.0 against
    68.4 ns on .NET 9; 76.4 against 58.5 ns on Unity 7 CoreCLR), at the cost of 484 B; CFE on `ValueTask`
    allocates **0 B** at 106 ns (.NET 9) and 90.9 ns (Unity 7 CoreCLR).
- **Two real suspensions**: NOPE on UniTask stays at **0 B** on every runtime, whereas both `Task` and
  `ValueTask` allocate when suspending:
  - **Unity 6 IL2CPP**: 507 ns / 0 B against CFE on `Task` 1,618 ns / 2,658 B (3.2 times).
  - **Unity 7 IL2CPP**: **380 ns / 0 B** against CFE on `Task` **692 ns / 1,184 B** (**1.8 times**) and CFE
    on `ValueTask` **739 ns / 1,207 B** (**1.9 times**).
  - **Unity 6 Mono player**: 1,300 ns / 0 B against 4,236 ns / 2,607 B (3.3 times).
  - **CoreCLR**: 250 ns / 0 B against 310 ns / 968 B (`Task`) and 363 ns / 1,056 B (`ValueTask`) on .NET 9;
    243 ns / 0 B against 305 ns / 968 B and 368 ns / 1,056 B on Unity 7 CoreCLR.
- **`Awaitable` backend (now measured on all four Unity players).** `NOPE_AWAITABLE` compiles alone and,
  since #46 landed on `develop`, together with `NOPE_UNITASK`. It allocates **0 B** in every row, but
  `UnityEngine.Awaitable` itself is much slower than UniTask:
  - Steps complete synchronously: **1,721 ns / 0 B** on Unity 6 IL2CPP (hand-written `async Awaitable`:
    798 ns; NOPE on UniTask: 106 ns — **16 times** faster), **745 ns / 0 B** on Unity 7 IL2CPP (hand-written:
    352 ns; NOPE on UniTask: 95.4 ns — **7.8 times** faster), 2,738 ns / 0 B on Unity 6 Mono, and 1,359 ns /
    0 B on Unity 7 CoreCLR.
  - Two real suspensions: **2,653 ns / 0 B** on Unity 6 IL2CPP, **1,150 ns / 0 B** on Unity 7 IL2CPP,
    4,000 ns / 0 B on Unity 6 Mono, and 2,231 ns / 0 B on Unity 7 CoreCLR. On every Unity player with real
    suspensions, **NOPE on `Awaitable` is slower than CFE on `Task`** (and slower than CFE on `ValueTask`
    where available), while still avoiding the 968 to 2,658 B heap allocation. Any README timing claim must
    therefore specify **on UniTask**, and `Awaitable` must be described as 0 B at higher CPU cost.
- **NOPE's own overhead and the contract-keeping fast path (#82)**: each operator is an `async` method, so a
  pipeline of four costs 1.9 to 2.3 times a hand-written `async UniTask` method when nothing suspends (2.2
  times on Unity 6 IL2CPP: 106 against 48.5 ns; 2.3 times on Unity 7 IL2CPP: 95.4 against 41.3 ns). The
  **fast-path prototype** checks `UniTask.Status == UniTaskStatus.Succeeded`, runs the synchronous operator
  inside `try`/`catch` and returns `UniTask.FromException` on throw — keeping the #82 contract that a
  callback exception is observed when the returned task is awaited, not thrown out of the operator call
  (verified in every report header; an unguarded variant is also measured to show the cost of the `try`/`catch`
  guard). With the contract kept:
  - Steps complete synchronously: **minus 32 %** on Unity 6 IL2CPP (106 -> 71.8 ns, 1.48x baseline; unguarded
    67.3 ns), **minus 32 %** on Unity 7 IL2CPP (95.4 -> 64.9 ns, 1.57x baseline; unguarded 59.6 ns),
    **minus 33 %** on Unity 6 Mono (322 -> 216 ns), **minus 28 %** on Unity 7 CoreCLR (76.4 -> 54.7 ns;
    unguarded 37.5 ns), and **minus 22 %** on .NET 9 (73.0 -> 56.9 ns; unguarded 38.4 ns). Notice that on
    CoreCLR the exception guard costs half the gain, whereas on IL2CPP and Mono it costs only ~5 ns.
  - Two real suspensions: plus 4 % on Unity 6 IL2CPP (507 -> 529 ns), plus 6 % on Unity 7 IL2CPP
    (380 -> 402 ns), plus 3 % on Unity 6 Mono, plus 7 % on Unity 7 CoreCLR, plus 14 % on .NET 9.
  - Because `UnityEngine.Awaitable` has no cheap synchronous-completion check equivalent to `UniTask.Status`,
    the fast path applies to UniTask only and requires a per-backend hook in the backend generator (section
    7.3 rule 3). **Verdict: worth shipping for UniTask behind a gate set from the contract-keeping numbers**
    (#82).
- **Thread affinity (corrected).** An earlier draft of this document claimed that NOPE "continues on the
  main thread" based on `Task.Run(...).AsUniTask()`. That was a property of `AsUniTask()`'s default
  `SynchronizationContext` capture, not of NOPE. NOPE's operators only `await` their source and continue on
  whichever thread that source completes on, with no hidden thread hop and no global setting. Measured on a
  simulated Unity main thread (`Console/ThreadAffinity.cs`, `results/coreclr-net9.md`, 20 runs each,
  `source.Map(...).Tap(recordThread)`):

  | Source completes on a worker thread through | Library and setting | `Tap` ran off the main thread |
  |---|---|---:|
  | `Task.Run(...)` | CFE 3.7.0 on `Task`, default (`DefaultConfigureAwait = false`) | 20 / 20 |
  | `Task.Run(...)` | CFE 3.7.0 on `Task`, `DefaultConfigureAwait = true` | 0 / 20 |
  | `Task.Run(...).AsUniTask()` | NOPE 1.4.1 on UniTask | 0 / 20 |
  | `TaskCompletionSource.TrySetResult` on a pool thread | CFE 3.7.0 on `Task`, default (`DefaultConfigureAwait = false`) | 20 / 20 |
  | `TaskCompletionSource.TrySetResult` on a pool thread | CFE 3.7.0 on `Task`, `DefaultConfigureAwait = true` | 0 / 20 |
  | `UniTaskCompletionSource.TrySetResult` on a pool thread | NOPE 1.4.1 on UniTask | **20 / 20** |
  | a step that does `await UniTask.SwitchToThreadPool()` | NOPE 1.4.1 on UniTask | **20 / 20** |

  *(Note on the `Task.Run` row: on a loaded host, if the `Task.Run` delegate completes before `.Map`
  attaches, the continuation runs inline on the main thread — a reviewer saw 19/20 in two of three runs for
  CFE default `Task.Run`. The `TaskCompletionSource` and NOPE rows were stable across all runs.)*

  For `task.AsUniTask()` (measured above) — and, by UniTask's player-loop design (inferred, not measured in
  the console harness which has no player loop), for Unity's own player-loop UniTask sources — a NOPE
  pipeline stays on the main thread without configuring a global static. When a socket, SDK or background
  helper completes a `UniTaskCompletionSource` on a worker thread (or switches to the thread pool), NOPE
  stays on that worker thread in 20 of 20 runs — so `.Tap(updateUi)` will throw Unity's main-thread
  exception unless the caller explicitly switches back (`UniTask.SwitchToMainThread()`). In that scenario
  CFE with `DefaultConfigureAwait = true` returns to the main thread and NOPE does not (section 4.8).

### 4.6 Code size and stripping

- At the **default** stripping level (Minimal) of **Unity 6000.0.85f2 IL2CPP** (`results/il2cpp-code-size-6000.0.85f2.txt`,
  first-round `04779a1` builds, not rebuilt at `022f845`), the same scenarios add **1,980,417 B of sections**
  (1,387,468 B of code; 2,010,256 B file size) with NOPE and **4,769,667 B of sections** (2,658,664 B of
  code; 4,852,352 B file size) with CFE: user assemblies are kept whole at that level, so each library pays
  for its whole API, and CFE's is five times larger and pulls in `System.Transactions` and
  `System.Configuration`. At **High** only used code remains and the two are close, CFE being 9.5 % smaller
  by exact section size (**+249,127 B** against **+275,213 B**; +182,880 B against +211,960 B of code).
  Starting budgets in #81, #83, #90 and #91 must be re-measured on `develop` before a CI gate enforces them.
  1.7.0 so far at Minimal, with the UniTask backend (`unity/sizes.sh`, the scenario minus `base`, Unity 6000.0.85f2),
  against v1.6.0's 2,000,229 B in that reference scenario: #98, #99, #100 and #82 together +24,832 B (+1.24 %, measured by #82
  on `c37d38f`), #101 0 B (the same runtime), #90 +10,112 B (against develop `7c0e3d8`, 2,024,525 B) and #91
  +62,248 B (against develop `6faa042`, which has #90: 2,031,145 B, so 3.06 %). That is +97,192 B, about 4.9 % against
  the 10 % budget of section 7.3, rule 5. #91's builds of `7c0e3d8` and `6faa042` differ by +6,620 B, not #90's
  +10,112 B (at High by +4,668 B, as #90 measured); with that figure the total is +93,700 B, about 4.7 %.
  Not measured: #102, and #82's last commit `8f06454`; develop `7c0e3d8`, which has both, gave 536 B less than
  `c37d38f` in #90's session. Unity 7 was not measured for #90 and #91.
  #81 (the 17 synchronous state-passing overloads) +23,568 B (+13,296 B of code) against develop `0951391`, which
  has #91 and measures 2,093,393 B, the figure #91 measured for its branch (+1.13 %). Measured directly, `0951391`
  is +93,164 B against v1.6.0, so 1.7.0 with #81 is **+116,732 B, 5.84 %** of the 10 % budget (6.04 % with the sum
  of the per-PR figures above). At High #81 adds 0 B: the scenario does not call the overloads, and High removes
  them. The 10 overloads reserved for #105 (section 7.1) add +6,480 B of sections (+760 B of code; the rest is
  metadata, +4,052 B of `global-metadata.dat`) at Minimal and 0 B at High, measured in one session against the branch
  before them (`f0f2199`, which gives the 2,116,961 B above to the byte): 2,123,441 B, so 1.7.0 with #81 is
  **+123,212 B, 6.16 %** of the 10 % budget. The uncalled package footprint (NOPE referenced and nothing called, minus
  `base`; reported only, since the budget of rule 5 is measured on the reference scenario) grows by +23,544 B of
  sections (+13,296 B of code) at Minimal (1,202,993 B to 1,226,537 B; code 729,612 B to 742,908 B) and by 0 B at High,
  and the reserved overloads add +6,512 B (+760 B of code) at Minimal and 0 B at High. Against v1.6.0's
  1,116,089 B (665,540 B of code), 1.7.0 with #81 is +116,960 B of sections (+10.48 %) and **+78,128 B of code
  (+11.74 %)** on this reading, over 10 % for both; develop `0951391`'s code alone is +64,072 B (+9.63 %). A pipeline that calls them pays
  for its own code, as with any operator: the purchase pipeline with a reference state and once more with a
  `ValueTuple` state (`BENCH_STATE`) add +13,952 B at Minimal and +17,760 B at High. The `ValueTuple` copy adds
  312 B of the 13,952: the generated generic code is the same size with and without it, and its 4,751 B of C++
  are in the scenario's own file, which suggests that IL2CPP inlined the `[AggressiveInlining]` `Ensure` and `Bind`
  overloads it calls instead of emitting an instantiation for the value-type state. Unity 7 was not measured for
  #81.
  1.8.0, #105 and #212 (`Map`, `Bind`, `Tap`, `Ensure` and `Match` of `Result` in the three async shapes, 15 overloads
  per backend, three of them in place of reserved ones): +139,228 B of sections (+84,316 B of code) at Minimal against
  develop `18e9670`, which measures 2,123,441 B, the figure above to the byte (**6.56 %** of the 10 % budget), and
  0 B at High; the package footprint grows by +139,368 B (+84,448 B of code) with UniTask, +255,408 B (+153,916 B)
  with both backends. A synchronous fast path for `Map`, `Tap`, `Ensure` and `Match` with a task receiver and a callback
  that returns a task added +8,720 B more at Minimal; it was left out until numbers show that it pays. All the async shapes of the 17 operators would have added about +459,704 B (21.6 %), so the
  other verbs wait for #238. Unity 7 was not measured.
  After 1.8.0, #238: those 15 overloads per backend now share three `async` methods per backend, and `OrElse`,
  `TapError` and `Check` of `Result` and `Map`, `Bind`, `Tap` and `Match` of `Maybe` get both shapes with a callback
  that returns a task on them (14 overloads per backend, four in place of reserved ones). Together: +20,760 B of
  sections (+14,372 B of code) at Minimal against develop `3ff9e76` with UniTask, +12,464 B (+3,024 B) with both
  backends, and 0 B at High. One more overload on the shared methods costs about 2.6 KB of sections (2.4 KB with
  `Awaitable`), where 1.8.0's cost 10.4 KB; the five verbs of 1.8.0 went from 109,080 B to 92,880 B (`Awaitable`:
  117,760 B to 76,080 B). On the code-size gate (Linux x64, section 7.3) the same change is +36,968 B (nope) and
  +50,192 B (both) of sections, 9.4 % and 14.7 % of what was left under 1.7.0's references: the five verbs alone
  take 28,072 B and 80,080 B off, and the 14 new overloads per backend add 65,040 B and 130,272 B (about 4.6 KB each).
  **Verdict: a real advantage at the default setting, none for projects that strip aggressively.**
- **Measurement resolution.** On arm64 macOS, `GameAssembly.dylib` file and segment sizes move in 16 kB
  pages, so a trivial harness edit can shift a file-size delta by 16,384 B (5.5 % of NOPE's High-stripping
  footprint, and five times larger than #90's 1 % budget) with no change to either library. Size budgets
  therefore measure byte-exact section sizes (`size -m`, reported by `unity/sizes.sh`), not file size
  (section 7.3 rule 5).
- Either number is large for a handful of pipelines. Every operator instantiated with value types is
  separate native code, and every async operator adds a state machine. This is the cost that the growth
  rules of section 7.3 are meant to contain.
- **CFE fails in a Unity 6 Mono player with non-default managed stripping** (`results/mono-stripping-6000.0.85f2.txt`,
  first-round `04779a1`, not rerun at `022f845`; the Minimal failure was reproduced in round 2 at `022f845` by
  `results/unity-6000.0.85f2-mono-player-stripping-minimal.md`). The static field in `ResultExtensions`
  (section 2.1) runs `TransactionManager`'s static constructor, which reads a configuration section whose
  type the linker has removed:
  `TypeInitializationException: The type initializer for 'CSharpFunctionalExtensions.ResultExtensions' threw an exception`
  on the first `Map`, `Bind`, `Ensure`, `Tap` or `Match`. Scope, stated carefully: **Unity 6000.0.85f2,
  Mono back end, Managed Stripping Level *Minimal* and *High* (both non-default for Mono)**. With stripping
  *Disabled* (the Mono default) CFE works; on **IL2CPP** CFE works at Minimal and High (all six stripped
  IL2CPP players ran); and **Mono is removed in Unity 7**. The workaround on Unity 6 Mono is a `link.xml`.
- **NOPE ran every scenario in every configuration tried**: Unity 6 Mono at Disabled, Minimal and High
  (Minimal/High checked in round 1 `04779a1`), Unity 6 IL2CPP at Minimal and High (round 1 `04779a1`, and
  Minimal rerun in round 2 `022f845`), and Unity 7 CoreCLR and Unity 7 IL2CPP at Minimal only (round 2
  `022f845`; Unity 7 High was not built). It references nothing outside the core library, and no project
  contained a `link.xml`.

### 4.7 Unity semantics and Burst

- **Destroyed objects.** After `DestroyImmediate(go)`, `go == null` is `true` and `(object)go == null` is
  `false`. `Maybe<GameObject>.From(go).HasValue` is `true` for **both** libraries on all four players
  (Unity 6 IL2CPP, Unity 6 Mono, Unity 7 CoreCLR and Unity 7 IL2CPP; first lines of the player reports).
  Neither library protects against the most common Unity null today. While CFE as a NuGet package cannot
  reference Unity, `unity/upm-bridge-check.sh` showed that a third-party UPM package depending on OpenUPM's
  CFE can still ship external helpers such as `UnityMaybe.FromUnity(go)` (which returns `HasValue == false`).
  What an external bridge cannot change is `Maybe<T>.From` itself or the fields of `Maybe<T>` / `Result<T, E>`
  for Unity serialisation (section 2.3). **Verdict: an opening for core-type design, not for distribution.**
- **Burst** (`results/burst-check-6000.0.85f2.md`, Burst 1.8.30, round 1 `04779a1`; rerun with #90 and #91): code that constructs,
  branches on and reads a `Result<int, MyEnum>` or `Maybe<int>` compiles, including `TryGetValue`,
  `GetValueOrDefault` (#91), and `Deconstruct` / positional patterns (#90); `Assets/Tests/Burst` (#93) also tests
  `Result<float, MyStruct>` and `TryGetError`. NOPE's operators do not (`BC1016: The managed function ... is not
  supported`, because they take delegates). The struct-functor prototype compiles. **Verdict: the types are
  Burst-compatible data; a Burst operator set is possible but is the only place where struct functors earn their
  cost.**
  **Decision (#93):** type-level compatibility is documented in `Packages/Unity-NOPE/Documentation~/performance.md#burst`
  and kept verified in Unity CI by `Assets/Tests/Burst` (`NOPE.Tests.Burst`, with `CompileSynchronously = true` and a
  `[BurstDiscard]` probe; the shipped package `Packages/Unity-NOPE` does not depend on `com.unity.burst`).
  Burst-compatible operators (built on the struct-functor prototype in `Scenarios/NopePrototypes.cs`) are **not**
  part of the core API and will be added **only on request, in their own separate assembly**.

### 4.8 Where CFE is as good or better

1. **Breadth and maturity**: five times the API, 41.6 M downloads, years of answers and articles.
2. **Debugging**: `ToString()` and `Deconstruct`; NOPE prints a type name.
3. **CoreCLR, async steps that complete synchronously**: CFE on `Task` matches or edges NOPE on time (68.4
   against 73.0 ns on .NET 9; 58.5 against 76.4 ns on Unity 7 CoreCLR), though it allocates 484 B.
4. **CoreCLR and Unity 7 IL2CPP with `ValueTask`**: 0 B when every step completes synchronously (106 ns on
   .NET 9, 90.9 ns on Unity 7 CoreCLR, and 134 ns on Unity 7 IL2CPP against NOPE's 95.4 ns).
5. **Unity 7 IL2CPP speed gap is modest**: 1.3x on sync enum pipelines, 1.4x on sync-completed `ValueTask`
   and 2.4x on `Task` (not the 23x seen on Unity 6 IL2CPP), and 0 B for CFE on `enum` and `IEquatable<T>`
   struct errors.
6. **NOPE's `Awaitable` backend is slower than CFE on `Task` when suspending**: on every Unity player with
   two suspensions, CFE on `Task` beats NOPE on `Awaitable` on wall-clock time (e.g. 692 against 1,150 ns on
   Unity 7 IL2CPP; 1,618 against 2,653 ns on Unity 6 IL2CPP), though `Task` allocates 968 to 2,658 B while
   `Awaitable` allocates 0 B.
7. **Worker-completed async sources**: with `DefaultConfigureAwait = true`, CFE returns to the main thread
   in 0 of 20 off-main runs even when a `TaskCompletionSource` is completed on a pool thread; NOPE stays on
   the worker thread in 20 of 20 runs when a `UniTaskCompletionSource` completes there or after
   `SwitchToThreadPool()` (section 4.5).
8. **Capturing lambdas**: equal allocation on every runtime (including 486 B on both Unity 6 and Unity 7
   IL2CPP), and time within run-to-run spread on Mono.
9. **IL2CPP code size at High stripping**: CFE is smaller for the same scenarios (section 4.6).
10. **Synchronous code on CoreCLR**: the gap is 2 to 4 ns per pipeline, inside the process-setup spread of
    section 4.2.
11. **Unity 7 desktop (CoreCLR)**: .NET 10 removes most closure allocations (32 B), so NOPE's allocation
    advantage with closures disappears on desktop CoreCLR.
12. **Interop**: `Task`-based .NET libraries compose with CFE without conversion.

## 5. Value proposition for the README

Proposed paragraph. Every number in it is a row of section 4.2, and it leads with the claims that hold on
both Unity 6 and Unity 7.

> **NOPE is a `Result<T, E>` and `Maybe<T>` library built for the runtimes Unity games ship on.**
> Its types are plain structs and its operators plain static calls, so a pipeline of non-capturing lambdas
> allocates nothing on Mono, IL2CPP or CoreCLR, whatever the error type — including a plain `struct` error
> without `IEquatable<T>`, which costs 27 ns and 0 B with NOPE against 236 ns and 376 B with
> CSharpFunctionalExtensions on Unity 7 IL2CPP (32 ns / 0 B against 441 ns / 404 B on Unity 6 IL2CPP).
> Async pipelines on UniTask allocate 0 B even across real suspensions: on Unity 7 IL2CPP, a four-step
> async flow costs 95 ns and 0 B on UniTask against 227 ns and 610 B with CFE on `Task` (hand-written
> `async Task`: 104 ns / 282 B) and 134 ns / 0 B on `ValueTask`, and 380 ns / 0 B against 692 ns / 1,184 B
> (`Task`) and 739 ns / 1,207 B (`ValueTask`) with two suspensions; on Unity 6 IL2CPP the same
> sync-completed flow is 106 ns / 0 B against 2,474 ns / 708 B (hand-written `async Task`: 993 ns).
> `UnityEngine.Awaitable` is also supported at 0 B, at higher CPU cost than UniTask. NOPE adds no thread
> hops and has no global static configuration: pipelines continue where their source completes. It has zero
> package dependencies, needs no scoped registry or third-party repackaging to be a UPM dependency, and runs
> without a `link.xml` in stripped IL2CPP players and in Unity 6 Mono players with managed stripping (where
> CFE's static initialiser fails at Minimal/High without one; Mono is removed in Unity 7). Capturing
> lambdas allocate equally in both libraries (486 B per pipeline on Unity 6 and Unity 7 IL2CPP). If you
> write `Task`-first server code, need domain-driven-design base classes, or want the widest operator set,
> CSharpFunctionalExtensions is the better choice; the [benchmark page](#) shows every scenario on every
> runtime, including the ones it wins.

Which sentences are true when:

| Claim | True today (1.4.1) | Becomes true or stronger with |
|---|---|---|
| "allocates nothing with non-capturing lambdas, whatever the error type" | Yes for the operators of the measured pipelines: `Ensure`, `Bind`, `Map`, `Match`, and `Where` / `Map` on `Maybe` (section 4.4). **No for `MapSafe`, `BindSafe`, `TapSafe`**, which allocate a closure internally (104 B per call on .NET 9, measured by #52) | #99 (runtime fix); the per-member table of #72 |
| "allocates nothing" without the qualifier, as the README says now | **No**: 486 B per pipeline on Unity 6 and Unity 7 IL2CPP with capturing lambdas | State-passing overloads (#81), and then only for code that uses them |
| "async on UniTask allocates 0 B; `Awaitable` allocates 0 B at higher CPU cost" | Yes on all four Unity players (section 4.5). Timing claims apply to **UniTask only** (`Awaitable` is 745 to 1,721 ns sync-completed and slower than CFE `Task` when suspending) | Sync fast path on UniTask (#82); ongoing suite (#86) |
| "no thread hops, no global static configuration; continues where its source completes" | Yes (section 4.5). Must **not** say "continues on the main thread": a worker-completed `UniTaskCompletionSource` stays off the main thread in 20 of 20 runs | Keep wording exact; document in migration guide (#87) |
| "works without a `link.xml` in stripped players" | Yes for the tested configurations: Unity 6 IL2CPP Minimal and High (round 1 `04779a1`; Minimal rerun at `022f845`), Unity 6 Mono Disabled/Minimal/High (Minimal/High checked at `04779a1`), and Unity 7 CoreCLR and IL2CPP at **Minimal only** (Unity 7 High was not measured; section 4.6). Scope the CFE failure explicitly to Unity 6 Mono with non-default stripping | The gate of #83 keeps it true and adds Unity 7 High |
| "zero dependencies, no scoped registry or repackaging needed" | Yes: `dependencies` is empty. Do **not** claim no UPM package can depend on CFE (section 2.3) | The gate of #83 keeps `dependencies` empty |
| The number pairs | Yes on the measured machine (macOS arm64) for the named Unity version. Not yet measured on Android or iOS; WebGL only as the Unity 6 IL2CPP player in headless Chrome on a CI runner (#214) | The benchmark suite (#86) on a mobile target |
| "the benchmark page shows every scenario" | **No**: the README has two charts from January 2025 without runtime, version or method | The benchmark suite (#86) and the README issue (#92) |

Sentences the README must **not** use, because the measurements contradict them: "faster than
CSharpFunctionalExtensions" without naming a runtime and Unity version, "smaller builds" without naming the
stripping level, "zero-allocation" without the lambda style, "continues on the main thread" as a property of
NOPE, "no Unity package can depend on CFE", "UniTask or `Awaitable`" next to UniTask timing numbers,
"Burst-compatible" without "types only", and any comparison of debugging experience.

## 6. Differentiators, ranked by user value against cost

"Have" means it is true of 1.4.1 and needs protecting. Note on versions: this section keeps the 1.5.0 / 1.6.0
targets recorded in issues #81–#93 for additive improvements, **and** records what the corrected Unity 7
numbers imply for the maintainer's decision on 2026-12-08 that **NOPE 2.0 is a from-zero redesign with no
backward-compatibility constraint** (#121).

### 6.0 Measured boundary vs open product question for 2.0 (#121)

Before ranking candidate differentiators, separate what was measured or probed from product judgment:

- **What the measurements show:** on Unity 7 IL2CPP the **speed** gap narrowed sharply relative to Unity 6
  (1.3x sync, 2.4x async `Task`, 1.4x async `ValueTask`), whereas the **allocation** gap did not disappear:
  CFE still allocates 610 B on sync-completed `Task` pipelines, 1,184–1,207 B on suspending `Task` and
  `ValueTask` pipelines, and 376 B per plain `struct` error (without `IEquatable<T>`), while both libraries
  allocate 486 B with capturing lambdas. CFE's `ValueTask` path also allocates 0 B on sync completion, and
  CFE allocates 0 B for enum and `IEquatable<T>` errors on Unity 7 IL2CPP. How much Unity teams value these
  allocation differences or whether CFE is "fast enough" was **not** measured.
- **What the probes show about building outside CFE:**
  - **(a) Requires owning the core types** (an external package over CFE cannot change these): CFE's
    constructor guard and the boxing it causes (376–404 B per plain `struct` error; 27 B per `IEquatable<T>`
    struct on Unity 6), the semantics of `Maybe<T>.From` itself, Unity-serialisable field layout on
    `Result`/`Maybe`, `Result.Configuration` global static state, and a `Task`-based async core.
  - **(b) An external layer over CFE can also build it** (though NOPE can ship it in-box without a scoped
    registry or third-party wrapper):
    - *State-passing overloads*: verified by a reviewer probe on PR #94 — an external static class adding
      `Ensure<T, E, TState>`, `Bind<T, K, E, TState>`, and `Tap<T, E, TState>` over CFE 3.7.0's public API
      compiles and allocates `0.000 B/op` over 1,000,000 operations on .NET 9 (and CFE's owner already ships
      `TContext` on six families).
    - *Analyzers*: an external CFE analyzer already exists (`CSharpFunctionalExtensions.Analyzers`, section
      2.1); a third party can ship analyzers for CFE, including Unity-aware rules.
    - *Destroyed-object helpers*: our own UPM bridge check (`unity/upm-bridge/package/Runtime/UnityMaybe.cs`)
      proved an external UPM package over OpenUPM CFE can ship `UnityMaybe.FromUnity(destroyedGameObject)`
      returning `HasValue == false` on both Unity 6 and Unity 7.
    - *Lightweight `Error` structs and cancellation helpers*: likewise buildable outside CFE.
  - **(c) CFE already has it**: *single-namespace ergonomics*. CFE 3.7.0 places every public type and
    extension method in `CSharpFunctionalExtensions` (except `.ValueTasks`, absent on `netstandard2.0`, and
    `.Json`), whereas NOPE 1.4.1 splits its types across `NOPE.Runtime.Core`, `.Result`, and `.Maybe`. That
    is a NOPE 1.4.1 deficit (section 6.2), not a differentiator.
- **Open question handed to #121 (not answered in this document):** which Unity-specific capabilities
  genuinely need ownership of the core types (group a), which capabilities an external layer over CFE could
  equally provide (group b), and whether the combination of (a), in-box ergonomics, and the measured
  allocation advantages justifies choosing NOPE over CFE in the from-zero 2.0 redesign (#121).

### 6.1 Reasons to choose NOPE

| Rank | Differentiator | User value | Cost | Status | Evidence (section 4) |
|---:|---|---|---|---|---|
| 1 | **Allocation-free pipelines on every Unity runtime (#81)**, including pipelines that need context (state-passing overloads), enforced by an allocation gate | Very high: garbage is the first performance concern on the Boehm collector, which every non-desktop platform keeps in Unity 7 | Medium: about 40 generated overloads for tier A, plus tests | Half: 0 B with non-capturing lambdas today; with capturing lambdas NOPE allocates 486 B on both Unity 6 and Unity 7 IL2CPP, same as CFE | Unity 7 IL2CPP: 89.2 ns / 486 B with closures becomes 23.5 ns / 0 B (ref state) or 26.5 ns / 0 B (tuple state); Unity 6 IL2CPP: 97.6 ns / 486 B -> 26.8 / 29.5 ns / 0 B. CFE boxes a plain `struct` error (no `IEquatable<T>`) at 376–404 B and has `TContext` for six families only |
| 2 | **0 B UniTask-native async (#82)**, with no hidden thread hops or global static settings (`Awaitable` also 0 B, at higher CPU cost) | High on Unity 6 and Unity 7 IL2CPP: avoids 610–2,658 B per async flow on `Task` and 1,207 B on suspending `ValueTask` | Medium: contract-keeping sync fast path for UniTask (per-backend hook in generator), cancellation semantics (#59, #105) | Have (UniTask and `Awaitable` both compile and measured); fast path prototyped | Unity 7 IL2CPP: 95.4 ns / 0 B vs CFE `Task` 227 ns / 610 B and `ValueTask` 134 ns / 0 B (sync-completed); 380 ns / 0 B vs 692 / 1,184 B and 739 / 1,207 B (suspending). Unity 6 IL2CPP: 106 vs 2,474 ns (`Task` baseline 993 ns). Note: NOPE does not marshal worker-completed sources to the main thread (section 4.5) |
| 3 | **Core-level Unity semantics (#85, #110 for 2.0)**: destroyed-object-aware `Maybe`, Unity-serialisable `Result`/`Maybe` with property drawers | High (hypothesis for 2.0: core-type Unity integration cannot be added by an external wrapper over CFE, assuming CFE's owner does not publish a Unity package) | Medium (1.x `NOPE.Unity` assembly); core redesign in 2.0 (#110, #121) | Missing | Both libraries return `HasValue == true` for a destroyed `GameObject` on all four players. An external UPM bridge can add wrapper helpers over OpenUPM CFE (`UnityMaybe.FromUnity`), but cannot change CFE's `Maybe<T>` / `Result<T, E>` fields or `From` semantics (section 2.3) |
| 4 | **Analyzers shipped in the package (#84)**: ignored `Result`, unchecked `Value`, capturing lambda where a state overload exists, destroyed `UnityEngine.Object` misuse | High: prevents the bug class the library exists for, and makes allocation-free and Unity-safe usage discoverable | Medium to large | Missing | CFE has only an unofficial analyzer with one rule family (last pushed 2024-07) and no Unity rules |
| 5 | **Zero-config AOT/stripping and small default IL2CPP footprint (#83)** | Medium to high on Unity 6 (Mono + IL2CPP); narrower in Unity 7 (Mono removed, High stripping ties) | Small: CI jobs on the player infrastructure of #43 / #75, gated on exact section sizes | Have; unprotected | CFE throws in Unity 6 Mono with non-default stripping (Minimal/High); does not occur on IL2CPP. Default IL2CPP stripping: NOPE smaller; High stripping: CFE slightly smaller (section 4.6) |
| 6 | **Clean UPM packaging with zero dependencies (#83, #92)** | Medium (convenience, **not** a moat): no scoped registry, no third-party UnityNuGet repackaging | Small: keep `dependencies` empty | Have | Section 2.3: a UPM package *can* depend on OpenUPM's CFE, so distribution alone does not separate the two |
| 7 | **Published cross-runtime benchmarks (#86)**, including Unity 6 and Unity 7 IL2CPP and the rows CFE wins | Medium: credibility of every claim above | Medium: the experiment is the prototype | Prototype | Section 8 |
| 8 | **A paved migration path from CFE (#87)**: guide, interop sample, later a code fix | Medium: lowers the cost of switching | Small (guide, sample) | Missing | Section 9 |
| 9 | **Ecosystem adapters (#88)**: R3 first, MemoryPack second; VContainer and MessagePipe as samples only | Medium, unproven | Medium each | Missing | Not measured. `R3.Result` and `R3.Unit` collide with NOPE's names today |
| 10 | **C# 15 union pattern (#89)** on `Result` and `Maybe` | Future | Small (needs `IUnionMembers` or 2.0 `Value` redesign) | Blocked until Unity ships C# 15 | Section 2.4 |

### 6.2 Reasons to choose CFE today that NOPE should remove

| Rank | Deficit | Cost | Note |
|---:|---|---|---|
| 1 | No `ToString()`, `[DebuggerDisplay]` or `Deconstruct` (#90): `Debug.Log(result)` prints a type name | Small | The best value for cost in this document; updates the pinned `ToString()` output of #52 (#62 item 7) |
| 2 | Missing everyday operators (#91): `TapError`, `Check`, `EnsureWith` (`Ensure` with an error factory under its own name so `Ensure(pred, null/default)` does not break), `GetValueOrDefault` on `Result`, a few `Maybe` helpers | Small to medium | Section 7.1; everything else in CFE's surface is skipped on purpose |
| 3 | The README claims "zero-allocation" without qualification and shows charts without method (#92) | Small | True only for non-capturing lambdas until rank 1 above lands |
| 4 | `Awaitable` backend build/test gaps (#55) and lack of published `Awaitable` measurements | Small (#46 already merged on `develop`) | `Awaitable` now compiles with UniTask and is measured in this document (0 B, 7–16x slower than UniTask); #55 remains for the test project |
| 5 | Fragmented namespaces in 1.4.1 (`NOPE.Runtime.Core`, `.Result`, `.Maybe`) against CFE's single primary namespace `CSharpFunctionalExtensions` | Breaking in 1.x; clean in 2.0 (#111) | CFE 3.7.0 puts every public type and extension method in `CSharpFunctionalExtensions` (except `.ValueTasks` and `.Json`); tracked for 2.0 in #111 |

### 6.3 Rejected, with the measurement that rejected it

| Thesis | Verdict | Why |
|---|---|---|
| Delegate-free struct-functor overloads as a general API ("inline everywhere") | **Rejected** | They help only where a JIT can devirtualise and inline: 4.6 ns against 12.2 ns on .NET 9, 6.4 ns against 11.7 ns on Unity 7 CoreCLR. Even there the JIT inlines a delegate by itself when its call site sees a single lambda. On the Unity 6 Mono player (79.4 against 73.7 ns), Unity 6 IL2CPP (28.3 against 28.6 ns) and Unity 7 IL2CPP (23.3 against 24.8 ns) they are not faster than a cached delegate. They need explicit type arguments at every call, cannot take a lambda, and add a generic parameter per call site on IL2CPP |
| "Burst-compatible" as a headline | **Narrowed** | The types already are: Burst compiles code that builds, branches on and reads `Result<int, MyEnum>`, `Result<float, MyStruct>` and `Maybe<int>` (`TryGetValue`, `Deconstruct`, `GetValueOrDefault` included). The operators are not (`BC1016`, delegates), and only struct functors would fix that. Demand for railway pipelines inside Burst jobs is unproven; type-level compatibility is documented and tested in CI (#93), and **Burst operators are added only on request, in their own separate assembly** |
| "Faster than CFE" as a headline on CoreCLR or as a 25x headline for Unity 7 | **Rejected as a headline** | On CoreCLR the sync gap is 2 to 4 ns and CFE `Task` matches or edges NOPE on sync-completed async time (at 484 B). On Unity 7 IL2CPP the 23x Unity 6 IL2CPP async gap shrinks to 2.4x (`Task`) and 1.4x (`ValueTask`, 0 B sync-completed). The honest cross-version headline is **0 B allocation** (async, struct errors, state-passing), not a Unity 6 `Task` multiplier |
| "Continues on the main thread" as a property of NOPE | **Rejected** | Measured in `ThreadAffinity.cs`: `AsUniTask()` captures the context (0/20 off-main), whereas a `UniTaskCompletionSource` completed on a worker thread or `SwitchToThreadPool()` leaves NOPE off the main thread in 20 of 20 runs. CFE with `DefaultConfigureAwait = true` returns in 0 of 20 |
| "No Unity package can depend on CFE" as a distribution moat | **Rejected** | `unity/upm-bridge-check.sh` resolved, compiled and ran a UPM package depending on OpenUPM's `org.nuget.csharpfunctionalextensions` in both Unity 6000.0.85f2 and Unity 7000.0.0a23 with no `MSBU0006`/`MSBU0007` |
| "Smaller IL2CPP code" in general | **Rejected at high stripping** | At Minimal (default) stripping NOPE's footprint is smaller; at High stripping only used code remains and CFE is slightly smaller (section 4.6) |
| Debugging experience as a differentiator | **Rejected**: NOPE is behind | Deficit 1 |

### 6.4 Issues

One issue per item, each part of #40 and referring to #45, with a target version and acceptance criteria
that contain a measurable claim. Almost all items are purely additive: **#91** uses a distinct name
(`EnsureWith`) specifically so existing `Ensure(pred, null/default)` calls do not break (`results/ensure-error-factory-overload.md`),
while **#90** changes `ToString()` output that #52 currently pins (#62 item 7, requiring test updates and
maintainer approval if `ToString()` text is treated as contract).

| Issue | Item | Target | Table |
|---|---|---|---|
| #81 | State-passing overloads for the tier A operators, allocation gate | 1.5.0 | 6.1 rank 1 |
| #82 | Contract-keeping synchronous fast path for UniTask async operators | 1.5.0 | 6.1 rank 2 |
| #83 | Stripping, AOT and section-size code-size gate | CI only; before 1.5.0 | 6.1 ranks 5 and 6 |
| #84 | Analyzers shipped in the package | 1.6.0 | 6.1 rank 4 |
| #85 | `NOPE.Unity`: destroyed-object-aware `Maybe`, serialisable optional | 1.6.0 (core redesign in 2.0 via #110) | 6.1 rank 3 |
| #86 | Head-to-head benchmark suite and published results | repository only; first publication with 1.5.0 | 6.1 rank 7 |
| #87 | Migration guide and interop sample for CFE users | 1.5.0 | 6.1 rank 8 |
| #88 | Ecosystem adapters: R3, MemoryPack; samples for VContainer and MessagePipe | 1.6.0 and later | 6.1 rank 9 |
| #89 | C# 15 union pattern on `Result` and `Maybe` | blocked until Unity ships C# 15 | 6.1 rank 10 |
| #90 | `ToString()`, `[DebuggerDisplay]`, `Deconstruct` (updates pinned `ToString()` output) | 1.5.0 | 6.2 rank 1 |
| #91 | Parity operators: `TapError`, `Check`, `EnsureWith`, `GetValueOrDefault`, `Maybe` helpers | 1.5.0 | 6.2 rank 2 |
| #92 | README: value proposition, qualified claims, "where CFE is as good or better" | with the next release | 6.2 rank 3 |
| #93 | Burst: document and test type-level compatibility | 1.5.0 (documentation and a test) | 6.3 |

Existing issues that carry part of a differentiator, with the evidence of this document added as comments:
#41 (roadmap), #46 (merged on `develop`) and #55 (`Awaitable` test project), #62 (items 6, 7, 8 and 12),
#72 (allocation suite), #104 (`versionDefines` UniTask detection), #105 (cancellation token state-passing),
and #121 (NOPE 2.0 product direction research).

## 7. Feature-parity policy

CFE has about five times NOPE's public surface. Chasing it method for method would be expensive on exactly
the axis where NOPE wins: every synchronous operator in NOPE has three async shapes (async source, async
delegate, both) on two backends, so one new operator is up to seven methods, and each one that a game
instantiates with value types becomes separate native code on IL2CPP.

### 7.1 Match (cheap, and their absence is felt on the first day of a migration)

| Item | Why | Shapes |
|---|---|---|
| `ToString()`, `[DebuggerDisplay]` on `Result` and `Maybe` | `Debug.Log(result)` prints a type name today; CFE prints `Success(42)` | members, no overloads |
| `Deconstruct` | `var (ok, value, error) = result;` | one extension method per type, in the type's namespace (#90: a member would take over a `Deconstruct` that user code declares) |
| `TapError` | The most common missing operator: log the failure and keep going | all shapes (tier A) |
| `Check` | Run a `Result`-returning step for its failure only, keep the original value | all shapes (tier A) |
| `EnsureWith` (`Ensure` with an error factory `Func<T, E>`, under its own name) | Error messages that mention the value, without building them on the success path. Not an `Ensure` overload: next to `Ensure(predicate, E error)`, existing calls with `null` or `default` as the error stop compiling (`CS0121`) or, if the overload is declared in a nearer namespace, silently bind to it and throw `NullReferenceException` on the failure path (`results/ensure-error-factory-overload.md`) | sync + async source |
| `GetValueOrDefault` on `Result` | Exists on `Maybe` only | sync |
| `Maybe`: `TapNoValue`, `AsNullable`, `Flatten`, `ToList` | Small, sync only | sync |
| State-passing overloads (CFE: `TContext`) on tier A | Section 4.4; CFE has them for six families, NOPE can have them for all of tier A | sync + async source |

Status (1.7.0, #91): `TapError` and `Check` are in with every shape, `EnsureWith` with the synchronous and the
async-source shape, and `GetValueOrDefault` on `Result` with the synchronous one; `TapError(Action)` without the
error is not (the recipe is `TapError(_ => …)`). The four `Maybe` helpers failed the admission test of section 7.3,
rule 4 (b): `TapNoValue` is `ExecuteNoValue` under another name, `Flatten` is `Bind(m => m)`, `ToList` is one
`Match`, and `AsNullable` is one conditional expression (section 9.1 has the recipes). An error factory for
`ToResult` belongs with the state-passing overloads (#81), which also decide its name; `SuccessIf` and `FailureIf`
get none, as in CFE 3.7.0. `ToString` and `Deconstruct` came with #90, in the same release. A user's own `TapError`,
`Check`, `EnsureWith` or `GetValueOrDefault` on `Result` is still called where the compiler finds it first (the
caller's namespace, an enclosing namespace, the global namespace, or a namespace imported inside the caller's
`namespace` block, with NOPE's `using` at the top of the file), is CS0121 when it has NOPE's parameters and is
imported at the same level as `NOPE.Runtime.Core.Result`, and loses to NOPE's without a diagnostic in three layouts:
NOPE's `using` inside the caller's `namespace` block, or after a file-scoped `namespace` declaration (C# 10 and
later), with the helper further out; a helper at the same level that fits the call only through an optional
parameter's default or a `params` array; and a helper at the same level whose receiver is `this in Result<T, E>`
(`behavior-contract.md` section 10, pinned by `ParityOperatorBindingTests` at C# 9 on Roslyn 3.8, 4.3 and 5.6).

Status (1.7.0, #81): the state-passing overloads are in for 17 operators, with the synchronous shape only:
`Map`, `Bind`, `Tap`, `Ensure`, `EnsureWith`, `Match`, `MapError`, `OrElse`, `Finally`, `TapError` and `Check` on
`Result`, `Map`, `Bind`, `Tap`, `Where` and `Match` on `Maybe`, and `Maybe`'s error factory as
`ToResultWith(state, errorFactory)`, a name of its own by rule 7 of section 7.3. The state comes before the
callbacks and `TState` is the last type parameter (`Map(state, (x, s) => …)`), as in R3; CFE puts its `context`
after them. A user's own helper of that shape competes with them in #91's three layouts and in a fourth: a helper
whose state parameter has a concrete type keeps an argument of exactly that type and loses, without a diagnostic, an
argument that needs a conversion to NOPE's overload, which infers `TState` as the argument's own type (a helper whose
callback returns a task gets CS0619 instead, from the reserved overloads below); its own parameter names, a new name
or a static call keep it (`behavior-contract.md` section 10). The asynchronous shapes
wait: on a task receiver with a synchronous callback for #212, with an asynchronous callback for #105. #105's shapes
are reserved now: for the 10 operators whose synchronous state overload would also take a callback that returns a
task (`Map`, `Tap`, `Match`, `MapError`, `Finally`, `TapError`; `Map`, `Tap`, `Match`, `ToResultWith` on `Maybe`),
each backend has an overload with #105's callback type, obsolete as an error, so such a call is CS0619 today and
#105 can replace them without silently changing the binding of any call that compiles (section 4.6 has their size).
With #105, an untyped `null`, a `default` or a lambda that only throws, passed with a state to `Ensure`, `OrElse` or
`Where`, becomes CS0121, as without a state today; #105 adds no `Match` state overload that mixes a synchronous and an
asynchronous callback (`behavior-contract.md` section 10 lists the forms). On the players
(`experiments/positioning/results/issue81-players`, macOS arm64, the purchase pipeline with 70 % successes), a
reference and a `ValueTuple` state allocate 0 B on Unity 6 Mono and IL2CPP and on Unity 7 CoreCLR and IL2CPP.
Capturing lambdas take at least 4.00× the time of the state overload on Unity 6 IL2CPP, 4.32× on Unity 7 IL2CPP and
5.67× on Unity 6 Mono, and at least 3.90× that of the `ValueTuple` state on IL2CPP: the lower figure of nine filtered
rounds and one run over the whole list, minimum statistic. On IL2CPP the reference state is 0.85–1.01× the time of
`static` lambdas and the `ValueTuple` state 0.98–1.03×, so #81's bounds (3× and 2.8×; 5 % and 20 %; 4× on Mono)
hold there. CI's players cannot check them: the `since` scenarios are not timed, and its Linux IL2CPP player
measures capturing at only 2.75–3.00× `static` lambdas (`P1`), so the 3× bound is not shown for that platform.

Status (1.8.0, #105, #212): the async shapes are in for `Map`, `Bind`, `Tap`, `Ensure` and `Match` on `Result`, per
backend: a plain receiver with a callback that returns a task, and a task receiver with a synchronous or an
asynchronous callback. They replace the reserved `Map`, `Tap` and `Match` overloads with the same signatures; the
other seven reserved overloads stay until #238 adds their shapes. A compile-and-run probe
(`experiments/NopeAudit/probes/async-state`) shows that no call of NOPE's own API that compiles against 1.7.0 binds
or runs differently, except that an untyped `null`, a `default` or a lambda that only throws, passed with a state to
`Ensure` or to `Bind` with explicit type arguments, becomes CS0121 (`OrElse`, `Where`, `Check` and `Maybe`'s `Bind`
follow with #238). A user's own extension method of one of the 12 shapes per backend that replaced no reserved
overload loses positional calls to NOPE's overload without a diagnostic, as the synchronous helpers of #81 did; the
1.8.0 entry of the changelog names the shapes and the remedies (behavior contract, section 10). The UniTask overloads
with a task receiver take #82's fast path where their forms without a state do (a synchronous callback, and `Bind`
with a binder that returns a task); `Map`, `Tap`, `Ensure` and `Match` with a task receiver and a callback that
returns a task are `async` methods, and a fast path for them waits for numbers. A pipeline that carries a
`CancellationToken` through three steps allocates 0 B with completed sources (regression scenario A5).

Status (after 1.8.0, #238): `OrElse`, `TapError` and `Check` on `Result` and `Map`, `Bind`, `Tap` and `Match` on
`Maybe` take a state with a callback that returns a task, on a plain receiver and on a task receiver, per backend.
They replace the reserved `TapError` and the reserved `Map`, `Tap` and `Match` of `Maybe` with the same signatures;
`MapError`, `Finally` and `ToResultWith` stay reserved. All asynchronous state overloads are now entries of three
shared `async` methods per backend (`AsyncCore.cs`), which is what made room for them (section 4.6). The
probe, run against 1.8.0 with 217 call sites, shows the same as before: no call of NOPE's own API that compiles
against 1.8.0 binds or runs differently, except that the forms above are now CS0121 for `OrElse` with a state, and for
`Check` and `Maybe`'s `Bind` with a state and explicit type arguments. Left for #238: a task receiver with a
synchronous callback and a state for the 12 verbs other than 1.8.0's five, and the shapes with a callback that returns
a task for `MapError`, `Finally`, `Where` and `ToResultWith`.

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
   template (a dev-time generator with its output checked in). Bugs #46 and #51 were both drift between
   hand-maintained copies. The template needs a per-backend hook for fast paths: UniTask exposes synchronous
   completion via `UniTask.Status`, whereas `Awaitable` has no cheap equivalent (#82).
4. **Admission test for a new operator.** It (a) exists in CFE or was requested in an issue, (b) cannot be
   written as a composition of at most two existing operators, (c) comes with an allocation test and
   (d) reports its IL2CPP size delta from the size job (section 8.1). An operator that fails (b) goes into
   the documentation as a recipe.
   Each of #91's four operators is one or two existing operators (`DerivedOperationLawTests` checks `Check`,
   `EnsureWith` and `GetValueOrDefault` against their compositions), and each passed (b) for a reason of its own.
   `TapError` is tier A by rule 2, the mirror of `Tap`, and a tier-A operator exists in every shape; `MapError(e => {
   action(e); return e; })` would need a block lambda per call site. `Check` is tier A as well, and its composition
   `Bind(x => step(x).Map(_ => x))` captures the value, so it allocates a closure on every success. `EnsureWith` is
   where a search-and-replace migration of CFE's `Ensure(predicate, errorFactory)` lands, which rule 7 does not allow
   under the name `Ensure`; written as `Bind`, the error factory is buried in a conditional at every call site.
   `GetValueOrDefault` is CFE's name on `Result` and already NOPE's on `Maybe`, and its composition `Match(x => x, _
   => fallback)` captures the fallback whenever it is a variable. The `Maybe` helpers had none of these reasons:
   `TapNoValue` is an operator NOPE has under another name, and `Flatten`, `ToList` and `AsNullable` capture nothing.
5. **Size budget.** The reference scenario of section 4 must not grow by more than 10 % of NOPE's own
   footprint per minor release without an explicit decision. That footprint is NOPE's part of the reference
   scenario (the scenario minus `base`: 2,000,229 B for v1.6.0 at Minimal); the uncalled package footprint, a
   build that references NOPE and calls nothing, is reported beside it but not budgeted (#81). Section 4.6 gives
   the starting numbers. The
   budget is measured on the byte-exact section sizes of `GameAssembly.dylib` (`unity/sizes.sh`: the sum of
   the sections with content, and the two code sections), not on the file size: the file and its segments
   grow in 16 kB pages on arm64 macOS, so a file-size delta can jump by 16,384 B without any change to the
   library. A budget smaller than about 20 kB is meaningless on the file size.
6. **No new generic parameter without need.** Struct-functor overloads (`TFunc : struct, IFunc<...>`)
   multiply instantiations per call site and bought nothing on Mono or IL2CPP (section 4.3). They stay out
   of the general API.
7. **No overload that a `null` or `default` argument can select.** Two overloads of one name may not differ
   only in a parameter of type `E` against a delegate (or any reference type) in the same position: a call
   with `null` or `default` there is ambiguous, or binds to whichever overload is in the nearer namespace.
   Such an operator gets its own name (`EnsureWith`, rule found in #91). A compile test with `null` and
   `default` for every such position is part of the admission test.
   The same holds for a lazy default: with `GetValueOrDefault(this Result<T, E>, T defaultValue = default)` shipped
   (and `Maybe`'s), a `GetValueOrDefault(Func<T>)` like CFE's cannot be added under that name. For a reference-type
   `T`, `GetValueOrDefault(null)` would become CS0121, and for a delegate-typed `T` a lambda can convert to both
   parameters. A lazy default needs its own name.

## 8. Head-to-head benchmark plan

The experiment code in `docs/design/experiments/positioning/` is the prototype of this plan. The plan is to
promote it into a maintained suite that runs for every release and whose output replaces the two charts
from January 2025 in the README, which give no runtime, no version and no method. The CoreCLR part goes
into `dotnet/benchmarks/NOPE.Benchmarks` (seed scenarios exist since #50 and wait for a scenario
catalogue); the player part builds on the runners of #43 and #75.

### 8.1 What is measured

| Dimension | Values |
|---|---|
| Libraries | NOPE at the commit under test; CFE pinned by version (3.7.0 today), in the asset each runtime would really load (`netstandard2.0` on Unity 6, `net8.0` on CoreCLR and Unity 7 IL2CPP); a hand-written baseline for every scenario |
| Runtimes | .NET CoreCLR (console, BenchmarkDotNet); Unity 6 LTS Mono player; Unity 6 LTS IL2CPP player; Unity 7 CoreCLR player; Unity 7 IL2CPP player (already running in `run-all.sh`) |
| Platforms | Desktop arm64 and x64 for every runtime. WebGL: the Unity 6 IL2CPP player in headless Chrome on a CI runner, a series of its own (#214). One mobile IL2CPP target (Android arm64) before any claim is made about it; not measured yet |
| Scenarios | The six of the experiment (sync with four error payloads and three success mixes, `Maybe`, async completed synchronously, async with real suspensions, thread affinity across `Task.Run`, completion sources and `SwitchToThreadPool`), including the `Awaitable` backend in all Unity players |
| Metrics | Time per operation (median and minimum), managed bytes per operation, IL2CPP section and code sizes (`size -m`) per stripping level, and a pass/fail smoke run per stripping level |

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
   IL2CPP section sizes (10 %, measured byte-exact via `size -m` rather than 16 kB page-rounded file size);
   timing regressions are reported, not gated, until a quiet runner exists.

## 9. Migrating from CSharpFunctionalExtensions

The guide for users is `Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md` (#87): every
method family of CFE 3.7.0 with its status in NOPE 1.7.0, the behaviour differences with the tests that run both
libraries (`dotnet/migration/Tests`), and the interop sample of section 9.3. This section keeps the reasoning; where
the two differ, the guide is the one that is checked.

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
| `TapError(Action<E>)`, `Check`, `GetValueOrDefault` (on `Result`) | same names | From 1.7.0 (#91), every shape for `TapError` and `Check`; `GetValueOrDefault` is synchronous |
| `TapError(Action)` (no argument) | `TapError(_ => …)` | |
| `Ensure(predicate, Func<T, E> errorFactory)` | `EnsureWith(predicate, errorFactory)` | From 1.7.0 (#91). A name of its own, so that `Ensure(predicate, null)` and an error type that is a delegate keep binding to `Ensure` (section 7.3, rule 7) |
| `ToResult(Func<E> errorFactory)` on `Maybe` | `ToResultWith(state, errorFactory)`, since 1.7.0 (#81): `maybe.ToResultWith(id, static id => new NotFoundError(id))` | The factory gets what it needs as the state and runs only without a value. A factory that captures allocates its closure and delegate on every call, the success path included: 88 B per call for `() => new NotFoundError(id)`, against 24 B for the eager `new NotFoundError(id)` and 0 B for a factory that captures nothing (.NET 9, #91). A name of its own, as `EnsureWith` (section 7.3, rule 7) |
| `TContext` overloads: `Map(func, context)` and `MapError(func, context)` on `Result`, `Map`, `Bind` and `Match(Some, None, context)` on `Maybe` | `Map(state, func)` and the other state-passing overloads, since 1.7.0 (#81) | Move the `context` argument in front of the callbacks; the callbacks keep their parameters, `(value, context)` and `None(context)`. NOPE also has them for `Bind`, `Tap`, `Ensure`, `EnsureWith`, `Match`, `OrElse`, `Finally`, `TapError` and `Check` on `Result` and `Tap` and `Where` on `Maybe`. Synchronous only; CFE's `Action` forms of `Maybe.Match` and `MapIf` have none |
| `ToString()` (on `Result`) | same name, since 1.7.0 (#90) | Same text: `Success(42)` / `Failure(error)`. Differences in section 9.2 |
| `Deconstruct` (on `Result`): `(isSuccess, isFailure)`, `(isSuccess, isFailure, value)`, `(isSuccess, isFailure, value, error)` | `var (isSuccess, value, error) = result;` with `using NOPE.Runtime.Core.Result;`, since 1.7.0 (#90) | One shape, an extension method. Replace `isFailure` with `!isSuccess`; section 9.2 lists the trap of the three-element form |
| `BindIf`, `MapIf`, `TapIf`, `CheckIf`, `TapErrorIf`, `BindZip`, `EnsureNotNull`, LINQ on `Result` | none | Skipped or deferred, section 7.2 |
| `Maybe`: `Bind`, `Map`, `Match`, `Where`, `Select`, `SelectMany`, `Tap`, `Or`, `GetValueOrDefault`, `GetValueOrThrow`, `Execute`, `ExecuteNoValue`, `ToResult`, `TryFind`, `TryFirst`, `TryLast`, `Choose` | same names | NOPE adds `OrElse`, `Finally` |
| `Maybe`: `TapNoValue` | `ExecuteNoValue` | Same operation, every shape |
| `Maybe`: `Flatten` | `Bind(m => m)` | |
| `Maybe`: `ToList` | `m.Match(v => new List<T> { v }, () => new List<T>())` | Not an operator: it fails the admission test (section 7.3, rule 4 (b)) |
| `Maybe`: `AsNullable` (value types) | `m.HasValue ? m.Value : (T?)null` | As `ToList` |
| `Maybe`: `ToInvertedResult`, `ToUnitResult`; `AsMaybe` on `Result` | recipes in the guide | Not operators: each is one conditional expression, or `ToResult` and a `Map` (section 7.3, rule 4 (b)) |
| `Maybe.AsMaybe(value)` | `Maybe<T>.From(value)` or the implicit conversion | |
| `Maybe`: `Deconstruct` (`(hasValue, value)`), `ToString()` | same names, since 1.7.0 (#90); `Deconstruct` with `using NOPE.Runtime.Core.Maybe;` | The same `Deconstruct` shape, an extension method. `ToString()` prints `Some(value)` / `None`, not the bare value / `No value` (section 9.2) |
| `Task<Result<T, E>>` chains, `ValueTask` chains | `UniTask<Result<T, E>>` or `Awaitable<Result<T, E>>` chains | Bridge existing tasks with `task.AsUniTask()` |
| `Result.Configuration.DefaultConfigureAwait` | nothing to configure, and nothing that changes threads | A NOPE pipeline continues where its source completes: on the main thread for `task.AsUniTask()` (measured, because `AsUniTask()` captures the context) and for Unity's player-loop UniTask sources (inferred from UniTask's design, not measured in the console harness); on a worker thread when the source completes there (section 4.5) |
| `ValueObject`, `Entity`, `WithTransactionScope`, JSON converters | none | Out of scope by policy |

### 9.2 Behaviour differences that a search-and-replace will not catch

| Topic | CFE 3.7.0 | NOPE 1.4.1 |
|---|---|---|
| `default(Result<T, E>)` | success with `default(T)` | failure with `default(E)` |
| Failure with a `null` or empty-string error | throws | allowed |
| Reading `Value` of a failure | throws `ResultFailureException<E>`, whose message contains the error | throws `InvalidOperationException("Attempted to access Value of a failed Result.")`, without the error: naming it would box it on the getter's call path, which Burst does not compile (`BC1020`, #90) |
| Continuation after real async work | thread pool by default (`ConfigureAwait(false)`); the main thread with `DefaultConfigureAwait = true`, whatever thread completed the source | where the source completed: the main thread for `AsUniTask()` (measured) and Unity player-loop sources (inferred from UniTask's design); a worker thread for a `UniTaskCompletionSource` completed there or after `SwitchToThreadPool()` |
| `result.ToString()` | `Success(42)` / `Failure(error)` | the same since 1.7.0 (#90); before, the type name |
| `ToString()` of a number, a date or another `IFormattable` payload | current culture: `Success(1,5)` on a German system | invariant culture: `Success(1.5)` everywhere (#90) |
| `ToString()` of a null payload; of `default` | `Success()`; `default` is a success, `Success(0)` | `Success(null)`; `default` is a failure, `Failure(null)` (#90) |
| `maybe.ToString()` | the bare value, or `No value` | `Some(value)` or `None`, so a maybe is not mistaken for its value (#90) |
| `var (isSuccess, isFailure, value) = result;` | the state twice, then the value | with `var` it always compiles, as NOPE's `(isSuccess, value, error)`: `isFailure` receives the value and `value` the error. Nothing warns where the types still fit: `if (isFailure)` with a `Result<bool, E>`, or `Use(value)` with a `Result<string, string>` (also `var (isSuccess, _, value) = result;`), which uses the error, `null` on a success. Rewrite as `var (isSuccess, value, _) = result;` (#90) |
| `Maybe<T>.From(destroyedUnityObject)` | has a value | has a value (both wrong for Unity; section 4.7) |

### 9.3 Interop helpers without a dependency on CFE

A project in the middle of a migration needs to convert at the boundary. The helpers are a handful of
one-line methods (`ToNope()`, `ToCfe()` for `Result<T, E>`, `Result<T>`, `UnitResult<E>` and `Maybe<T>`, plus
`Task<Result<T, E>>` to `UniTask<Result<T, E>>`). They must not make `com.kwanjoong.nope` depend on CFE:

1. **Ship them as a UPM sample** (`Samples~/CSharpFunctionalExtensionsInterop`). The code only enters a
   project that imports the sample, and that project already has CFE, however it got there (OpenUPM,
   a copied DLL, or Unity 7's NuGet restore of the project itself). `com.kwanjoong.nope` itself keeps an
   empty `dependencies` list.
2. Do **not** use an optional assembly that is switched on by `versionDefines`: `versionDefines` detects
   UPM packages, and CFE normally arrives as a DLL (UnityNuGet or a manual copy), so the switch would be
   unreliable. An assembly definition with a *define constraint* that the user sets by hand is acceptable
   but offers nothing over the sample.
3. Compile the sample against CFE 3.7.0 in CI, in a project under `dotnet/` that references both
   libraries the way the experiment's console project does.

A code fix that rewrites CFE call sites to NOPE belongs to the analyzer package (#84), again without
a runtime dependency.

## 10. What this changes for the roadmap (#41) and NOPE 2.0 (#121)

1. **Open product question handed to NOPE 2.0 (#121) — separated from the measurements.** The corrected
   measurements show two concrete facts: on Unity 7 IL2CPP, CoreCLR's class library narrows the **speed**
   gap from 23x to 2.4x against `Task` and 1.4x against `ValueTask` (and `ValueTask` is also 0 B when steps
   complete synchronously), while the **allocation** gap remains for `Task` (610–1,184 B), suspending
   `ValueTask` (1,207 B), and plain `struct` errors without `IEquatable<T>` (376 B); meanwhile, an external
   UPM package over OpenUPM CFE resolves, compiles, and runs on Unity 6 and Unity 7, and a reviewer
   probe showed that 0 B state-passing overloads can be written outside CFE; an external CFE analyzer
   already exists, this PR's own UPM bridge built a destroyed-object helper over CFE, and CFE already has a
   single primary namespace. Only changes to CFE's core
   types — its constructor guard, `Maybe<T>.From` semantics, Unity-serialisable field layout, global
   `Result.Configuration`, and `Task`-based async core — require owning the types themselves (section 6.0).
   Whether the measured allocation advantages are sufficient on their own, which Unity-specific capabilities
   genuinely need ownership of the core types, and which ones an external layer over CFE could equally
   provide are **product hypotheses and open questions for #121**, not conclusions answered by this document.
2. **Optimise and gate on IL2CPP players (both Unity 6 and Unity 7), not on CoreCLR.** Unity 7 does not
   move mobile, console or web builds off IL2CPP and Boehm. CoreCLR is the runtime where NOPE's advantage is
   smallest and where .NET 10 removes closure allocations (32 B). On both Unity 6 and Unity 7 IL2CPP,
   capturing lambdas still allocate 486 B per pipeline. A budget set on BenchmarkDotNet in `dotnet/` is a
   regression tripwire; the player numbers are the product.
3. **State-passing overloads remain the best additive win across both Unity 6 and Unity 7 IL2CPP.** They
   eliminate 486 B per pipeline on both versions and cut 3.6x to 3.8x off the time with reference-type state
   (and stay 0 B with a `ValueTuple` state at ~26–30 ns). CFE has had `TContext` overloads since 3.3.0 (six
   families in 3.7.0); covering the whole core API ships them in-box without an external wrapper.
4. **Do not build struct-functor operators into the general API.** They are no faster than a cached
   delegate on Unity 6 IL2CPP, Unity 7 IL2CPP or Unity 6 Mono (section 4.3), CoreCLR inlines delegates by
   itself in the favourable case, and they add a generic parameter per call site. Keep them as the known
   answer only if Burst operators are ever requested.
5. **The contract-keeping sync fast path (#82) is worth shipping on UniTask behind a gate.** NOPE's async
   operators cost 2.2x to 2.3x a hand-written `async UniTask` method when nothing suspends (106 vs 48.5 ns on
   Unity 6 IL2CPP; 95.4 vs 41.3 ns on Unity 7 IL2CPP). Keeping the `try`/`catch -> UniTask.FromException`
   contract, the fast path cuts ~32 % on both IL2CPP versions (to 1.48x–1.57x baseline) and ~22–28 % on
   CoreCLR, while adding 3–6 % on Unity players when suspending. `Awaitable` has no cheap equivalent, so the
   backend generator needs a per-backend hook (section 7.3 rule 3).
6. **`Awaitable` is now measured — and its CPU cost changes how it is positioned.** `NOPE_AWAITABLE` compiles
   alongside `NOPE_UNITASK` (#46 merged on `develop`) and allocates 0 B on all four Unity players, but it is
   7.8x to 16x slower than UniTask when sync-completed (745 ns on Unity 7 IL2CPP, 1,721 ns on Unity 6 IL2CPP)
   and slower than CFE on `Task` when suspending. Keep UniTask as the performance-first async backend and
   document `Awaitable` honestly as zero-allocation with Unity's built-in async primitive at higher CPU cost.
7. **Code size must be gated on byte-exact section sizes, not page-rounded file sizes.** On arm64 macOS,
   `GameAssembly.dylib` grows in 16 kB pages, which is larger than #90's 1 % budget and half of a 10 %
   budget at High stripping. Gate on `size -m` section/code bytes (`unity/sizes.sh`), and keep the parity
   rules of section 7 (one result type, tiers, generated backends, `EnsureWith` instead of ambiguous
   error-factory overloads).
8. **1.x additivity vs 2.0 redesign.** In the 1.x line, #81–#89 and #91–#93 are purely additive once #91
   uses `EnsureWith` (preventing silent `NullReferenceException` / `CS0121` on `Ensure(pred, null/default)`),
   with the single caveat that #90 updates the `ToString()` text pinned by #52 (#62 item 7). For **2.0**
   (#121), the no-compatibility-constraint decision removes the 1.x workarounds: `Maybe<T>.From` can be
   designed for Unity objects directly (#110), `Result` can become a single namespace / static helper (#111),
   `Awaitable` can move to its own assembly (#112), and the C# 15 union member layout (#89) does not have to
   work around a pre-existing `T Value` property.
9. **Two opinions that carry from 1.x into 2.0**: keep `default(Result<T, E>)` as a failure (#62 item 6 —
   safer than CFE's default-as-success), and keep UniTask auto-detection through `versionDefines` (#104) so
   NOPE requires zero manual defines or configuration.
10. **Measurement facts for #72 and #75**: a heap-growth probe (`GC.GetTotalMemory` with the collector
    disabled, over tens of thousands of operations) measures allocation in non-development IL2CPP and Mono
    players, where the profiler recorders do not work; Unity 7.0.0a23 needs `-releaseCodeOptimization` for
    command-line player builds; on CoreCLR, BenchmarkDotNet's process per benchmark measures the JIT's best
    case (section 4.2); the six traps of section 8.2.
11. **The README's claims need correction now (#92)**, independent of 2.0: qualify "zero-allocation", name
    the Unity version on every IL2CPP claim, lead with claims that hold on both Unity 6 and Unity 7, drop
    "continues on the main thread" and "no Unity package can depend on CFE", and separate UniTask timing
    from `Awaitable`.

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
- Proposal and champion issue: <https://github.com/dotnet/csharplang/blob/main/proposals/csharp-15.0/unions.md>,
  <https://github.com/dotnet/csharplang/issues/9662>
- Roslyn language feature status: <https://github.com/dotnet/roslyn/blob/main/docs/Language%20Feature%20Status.md>
- .NET release index (.NET 11.0.0, 2026-11-10): <https://github.com/dotnet/core/blob/main/release-notes/releases-index.json>

**Measurements**

- Code and raw reports: [`docs/design/experiments/positioning/`](experiments/positioning/README.md)
- Machine: Apple M4 Max, macOS (Darwin 25.4.0), arm64. .NET SDK 9.0.202 (runtime 9.0.3), Unity 6000.0.85f2
  (Mono 6.13.0, IL2CPP), Unity 7000.0.0a23 (.NET 10.0.10-dev), UniTask 2.5.10 (2.5.11 on Unity 7),
  BenchmarkDotNet 0.14.0
