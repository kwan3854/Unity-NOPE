# NOPE 2.0 synthesis: directions, killer features, prototypes, recommendation

| | |
|---|---|
| Issue | #121, step 3 (synthesis) |
| Inputs | [Research A](research-a-pain-points.md) (pain points and platform facts), [Research B](research-b-design-space.md) (design space and prior art), the [positioning report](../positioning.md) (#94) and the [architecture audit](../README.md) (#114; findings A-n are in [02-async-architecture.md](../02-async-architecture.md), E-n in [04-ecosystem-coexistence.md](../04-ecosystem-coexistence.md)) |
| Evidence produced here | [`prototypes/`](prototypes/): prototype libraries for the three directions, an analyzer, 3 benchmark players and 16 code-size players on Unity 6000.0.85f2 and 7000.0.0a23, .NET-side probes of CSharpFunctionalExtensions 3.7.0 |
| Machine | Apple M4 Max, macOS 26.4.1, arm64. Every timing table names its `uptime` |
| Decides | Nothing. It proposes; the maintainer chooses the product philosophy (section 9) |

Every statement is one of three kinds. **Measured** names a file under [`prototypes/results/`](prototypes/results/).
**Cited** names a section of an earlier report or a URL. **Inference** is marked as such. CFE means
CSharpFunctionalExtensions 3.7.0 as OpenUPM ships it (`org.nuget.csharpfunctionalextensions`, the `netstandard2.0`
asset). "Pages" are the distinct-page counts of Research A's ranked table.

## Contents

1. [Summary](#1-summary)
2. [What the evidence says before any design](#2-what-the-evidence-says-before-any-design)
3. [The CFE-layer test](#3-the-cfe-layer-test)
4. [The directions](#4-the-directions)
5. [API sketches: the same game code five ways](#5-api-sketches-the-same-game-code-five-ways)
6. [Prototypes and measurements](#6-prototypes-and-measurements)
7. [Comparison](#7-comparison)
8. [Recommendation](#8-recommendation)
9. [Decisions for the maintainer](#9-decisions-for-the-maintainer)
10. [Not measured, and open](#10-not-measured-and-open)
11. [Files](#11-files)

## 1. Summary

**The question.** Why would a Unity developer reach for NOPE first, instead of CFE or instead of no library at all?

**The short answer.** Not for a better `Result`. Three findings decide the shape of 2.0:

1. **The competitor is "no library", not CFE.** On OpenUPM last month UniTask had 133,089 downloads, CFE 70 and NOPE
   14 (**measured**, [`results/adoption/`](prototypes/results/adoption/openupm-downloads.txt)). Unity developers who
   handle failures do it with `try`/`catch`, `bool TryX(out …)` and UniTask. A plan that wins every comparison with
   CFE and gives that majority no reason to install anything has not answered the question.
2. **Almost every capability passes the CFE-layer test.** Of the 19 features examined in section 3, a Unity package
   on top of CFE can deliver 10 fully and 4 partly. The adapters, the analyzers, the structured error, the
   cancellation-safe `Try`, the Console report and even an Inspector-serializable optional do not need NOPE to own
   `Result`. The prototype analyzer reports ignored results on CFE's types without a single change (**measured**).
3. **What a layer cannot change is a short list of defaults and costs, not capabilities.** In CFE,
   `default(Result<T, E>)` is a *success* (**measured**); `Maybe<GameObject>` still has a value after the object is
   destroyed (**measured** on three players); `Result.Try` turns cancellation into a failure unless a process-wide
   static is changed (**measured**); a failing pipeline with a struct error allocates 128–256 B on Unity 6 IL2CPP
   (**measured**); one feature built on CFE makes an IL2CPP player 3.3–5.1 MB larger than the same feature in plain C#
   at the default stripping level, where the Guard build is 0.4–0.6 MB larger (**measured**; at High stripping the
   difference is gone, and the CFE build is slightly the smaller one); and the newcomer faces 1,801 public methods
   against 51 (**measured**).

**Three directions.**

| | Identity in one sentence | Owns |
|---|---|---|
| **A. Companion** | NOPE is the Unity kit for CSharpFunctionalExtensions: it owns no `Result`, and makes CFE's safe to use in a game. | `Error`, adapters, analyzers, helpers. Variant A2 also owns a Unity-native `Maybe` (split ownership) |
| **B. Guard** | NOPE is the failure-handling kit that Unity itself lacks: three small types, one plain-C# idiom, Unity's failable operations as values, and analyzers that hold the rules. | A small core (`Result<T, E>`, `Error`, `Maybe<T>`), adapters, analyzers. No fluent async matrix |
| **C. Railway** | NOPE is the complete railway-oriented toolkit for Unity: every combinator on every async type, allocation-free, with the Unity kit on top. | Everything in B plus the generated async combinator matrix for UniTask and `Awaitable` |

**Recommendation: B, Guard**, with two hedges: the analyzers also recognise CFE's types (it costs nothing and was
measured to work), and the fluent async combinators become an optional generated package later if users ask, not part
of 2.0.

Said plainly, as the brief demands: **Guard's killer features do not, by themselves, justify owning `Result`**. Four
of its five pass or partly pass the CFE-layer test. Owning the core is justified by a different argument: it is cheap
(three source files and 51 public methods in the prototype; the maintenance cost of 1.x is in the async matrix, which
Guard does not have), it removes the six defaults and costs listed above, and the user it is for has never installed
CFE and would have to learn CFE's 1,801 methods, and which of them to avoid in Unity, in order to get a Unity kit.
Owning `Maybe` is justified by a capability: the destroyed-object check on the default path (pain P01, 26 pages).

**The recommendation changes** if the maintainer's priority is code shared with a .NET server that already uses CFE,
or the existing CFE users in Unity: then A1 (pure Companion) is the honest product, and A2 (split ownership) should
not be built at all (section 4.1). It also changes if a preview shows that users ask for fluent async chains first
(section 8.2).

**What is not established.** No direction has evidence of demand: NOPE's 14 monthly downloads say nothing about what
would be adopted. The adapters for Addressables, AssetBundles and scene loading, which are what pain P06 is about,
were not prototyped. The Inspector drawer and
the analyzer inside a Unity Editor were not run here (Research A measured the mechanisms). Section 10 lists all of it.

## 2. What the evidence says before any design

### 2.1 The base rate: Unity projects do not use a Result library

OpenUPM downloads in the last month, fetched 2026-12-08
([`results/adoption/openupm-downloads.txt`](prototypes/results/adoption/openupm-downloads.txt), **measured**):

| Package | Downloads | |
|---|---:|---|
| `com.cysharp.unitask` | 133,089 | |
| `jp.hadashikick.vcontainer` | 30,817 | |
| `com.cysharp.r3` + `org.nuget.r3` | 3,632 + 1,884 | |
| `com.cysharp.messagepipe` | 2,119 | |
| `org.nuget.fluentresults` | 102 | Result library |
| `org.nuget.csharpfunctionalextensions` | 70 | Result library |
| `org.nuget.oneof` | 27 | union library |
| `com.kwanjoong.nope` | 14 | Result library; all 14 on one day |
| `ext.csharpfunctionalextensions.unitask` | 5 | the UniTask fork of CFE, frozen at CFE 2.38.0 since 2023-04-07 (**cited**: positioning 2.2) |

The four Result and union libraries together have 213 downloads against UniTask's 133,089, a ratio of about 1 to 600.

Limits of this number: OpenUPM counts registry downloads, so CI machines repeat and installs by git URL, by
NuGetForUnity or by copying source are not counted. CFE is large outside Unity (41.6 M NuGet downloads, **cited**:
positioning 2.1). **Inference:** an undercount of ten times would not change the picture. The Unity developer whom
NOPE has to convince uses no Result type today, and CFE's presence in Unity is about as small as NOPE's.

Two consequences for this document:

- "Better than CFE" is a necessary check, because anyone who looks for a Result library will find CFE. It is not the
  goal. The goal is a reason to install something at all.
- A fluent UniTask layer over CFE has been tried: it has 5 downloads a month and has been frozen for more than three and
  a half years. That is weak evidence (one package, one maintainer), but it is the only market evidence there is for
  "fluent Result chains on UniTask", and it is not encouraging.

### 2.2 What hurts, grouped by the kind of thing that removes it

Research A ranked 20 clusters from 282 cases and describes a 21st, P22, on why existing Result libraries are not
adopted. Grouped by what a library would have to ship (clusters and page counts
**cited** from Research A's ranked table; the grouping and the last column are **inference**):

| What would remove it | Clusters (pages) | Needs a `Result` type? |
|---|---|---|
| Unity operations that return their failure as a value | P06 asset and scene loading (19), P07 network (15), P10 saves and serialization (11); P08 platform SDKs (12) per SDK | Any result type will do |
| Rules the compiler does not check, checked by analyzers | P04 async exceptions vanish (27), P03 cancellation is an exception (14), P19 no team convention (14), parts of P01 | No type at all for most rules |
| An optional that understands Unity objects and the Inspector | P01 destroyed objects pass null checks (26), P15 optional values in the Inspector (6) | An optional type; whose it is matters (section 3) |
| An error value that says what and where, and a way to show it | P14 where did it fail (14), P13 Console navigation (10), P20 player-facing outcomes (10), P21 handled failures are invisible (9) | An error type, as `E` of any result |
| Lifetime helpers | P02 async work outlives its owner (22) | No |
| Expected failures that do not throw | P12 exceptions on IL2CPP and WebGL (19) | Any result type will do |
| Out of a library's reach, except in its own code | P11 stripping and AOT (23), P17 three async models (14), P16 required references (7), P05 (6), P18 (6) | No |

Two readings of this table matter more than any single row.

**No cluster asks for composition.** None of the 21 clusters is "I cannot chain fallible operations" or "I lack
`Map` and `Bind`". Research A's own reading is that "three of the top four are async and lifetime problems, not
'error values' problems" (**cited**: A1, "What the evidence says about who suffers and why"). P22, the cluster about
why existing Result libraries are *not* adopted (20 pages), lists "foreign style" and "overload ambiguity" among the
reasons (**cited**). A product whose centre is the combinator set answers a question the evidence does not ask.

**Most rows do not need NOPE's own `Result`.** The right-hand column is the CFE-layer test in miniature. Research A
reached the same conclusion: "a bridge covers most of the work, an Inspector-serializable optional included. One
core-type difference remains, for `Maybe` only" (**cited**: A3.2).

### 2.3 What CFE is inside Unity today

Measured here unless marked. Players: Unity 6000.0.85f2 IL2CPP, Unity 7000.0.0a23 IL2CPP, Unity 7000.0.0a23 CoreCLR.

| Fact | Evidence |
|---|---|
| It installs from OpenUPM with a scoped registry and runs on all three players. A UPM package can depend on it, on Unity 6 and on Unity 7 | the Companion prototype; **cited**: positioning 2.3 |
| It has `TryGetValue(out T, out E)` and an implicit conversion from `E`, so the flat early return `if (!r.TryGetValue(out var v, out var e)) return e;` is CFE's idiom too. It is a requirement for 2.0, not a differentiator | **cited**: Research B, finding 2; used in every Companion row of section 6 |
| `default(Result<int, Error>)` is a success with value 0. The same holds for `Result`, `Result<T>` and `UnitResult<E>` | [`cfe-probes.txt`](prototypes/results/dotnet/cfe-probes.txt) §1; the three players ("Correctness", INFO lines) |
| `Result.Try` returns a failure with the text "The operation was canceled." for an `OperationCanceledException`, sync and async | `cfe-probes.txt` §2; the three players |
| The fix for that is a writable static, `Result.Configuration.DefaultTryErrorHandler`, shared by every assembly in the process. Two more writable statics sit next to it (`DefaultConfigureAwait`, `ErrorMessagesSeparator`) | `cfe-probes.txt` §3. Statics survive between play sessions when domain reload is off, which is the default for new Unity 7 projects (**cited**: Research A, A3.3) |
| `Maybe<GameObject>` has a value one frame after `Destroy`, through `Maybe.From` and through the implicit conversion | the three players |
| `Maybe<T>` is not serialized by Unity (`readonly` fields) | **cited**: Research A, A2.3 |
| A three-step guard pipeline on `Result<int, Error>` takes 53–58 ns on IL2CPP against 16–19 ns for the prototype core; on CoreCLR both take 14–15 ns | [`results/players/summary.md`](prototypes/results/players/summary.md), rows C1 and G1 |
| A failing pipeline allocates 256 B with the 40-byte `Error` struct and 128 B with a 1-byte enum on Unity 6 IL2CPP; 0 B and 64 B on Unity 7 IL2CPP; 0 B on CoreCLR. The prototype core allocates 0 B everywhere | rows C1f, C2f, G1f, G2f. Mechanism (**cited**, not re-examined): the constructor guard compares the error with `EqualityComparer<E>.Default` and `error == null`, which box a value-type `E` on some runtimes (positioning 2.1 and 4.4) |
| Its fluent async chain is `Task`-based in the asset Unity can load: 560–923 B per three-step chain on every player, and 2.4–2.7 µs on Unity 6 IL2CPP (0.3 µs on Unity 7 IL2CPP, 0.08 µs on CoreCLR) | rows AF, AFf |
| In guard style on UniTask it allocates 0 B on success on every player | row AC |
| 42 public types and 1,801 public methods, 1,664 of them extension methods; six result and optional structs (`Result`, `Result<T>`, `Result<T, E>`, `UnitResult<E>`, `Maybe`, `Maybe<T>`) | `cfe-probes.txt` §6 |
| A feature built on it makes the IL2CPP player 5.1 MB (Unity 6) and 3.3 MB (Unity 7) larger than the same feature in plain C# at Minimal stripping, the IL2CPP default; 0.10 MB and 0.07 MB at High | section 6.5 |

**Reading (inference).** On Unity 7 the cost rows shrink: CoreCLR erases the timing difference, and Unity 7 IL2CPP
removes the allocation for an `IEquatable` struct error. The rows about defaults do not shrink: `default`, `Try`,
`Maybe` and the global statics behave the same on every runtime. An argument for owning `Result` that rests only on
speed gets weaker every year; one that rests on defaults does not.

## 3. The CFE-layer test

For each candidate feature: could a Unity package layered on CFE deliver it? **Yes** means the prototype did it, or an
earlier report did. **Partly** means the layer delivers the feature but something of CFE's stays in the way. **No**
means only the owner of the type can.

| # | Feature | Pain (pages) | Layer on CFE? | Evidence |
|---|---|---|---|---|
| F1 | Unity operations return failures as values: HTTP, asset load, JSON, save files | P06 (19), P07 (15), P10 (11) | **Yes** | `CfeJson.Parse` returns CFE's `Result<T, Error>`; the companion variant of the size feature runs the whole boot flow on CFE's types in both IL2CPP players ([`src/Nope.Cfe/`](prototypes/src/Nope.Cfe/CfeCompanion.cs), [`results/size/`](prototypes/results/size/)) |
| F2 | Analyzer: an ignored result is a warning, also through `await` and interfaces | P04 (27), P19 (14) | **Yes** | NOPE001 reports 7 of 7 expected diagnostics on CFE's `Result`, `Result<T>`, `Result<T, E>`, `UnitResult<E>` and `Maybe<T>` ([`analyzer.txt`](prototypes/results/dotnet/analyzer.txt)) |
| F3 | Analyzer: a `catch` that swallows cancellation after an `await` | P03 (14) | **Yes** | NOPE002 looks at `catch` clauses, not at result types (same file) |
| F4 | A `Try` that never catches cancellation | P03 (14), P02 (22) | **Partly** | `UnityResult.Try` over CFE lets `OperationCanceledException` through on three players. But CFE's own `Result.Try` stays one keystroke away with the opposite behaviour; only an analyzer rule can keep users off it |
| F5 | Cancellation as a value at one chosen boundary (`CancellationAsError`) | P03 (14) | **Yes** | An extension on `UniTask<Result<T, Error>>`; nothing in it depends on who owns `Result` |
| F6 | A structured `Error` with code, kind, message and creation site | P14 (14), P19 (14), P20 (10) | **Partly** | NOPE's `Error` works as `E` of CFE's `Result<T, E>` on three players. What stays: CFE's everyday type is `Result<T>` with a `string` error (**cited**: Research A, A3.2 item 4), the pipeline is 3 times slower on IL2CPP, and a failure allocates on Unity 6 IL2CPP (section 2.3) |
| F7 | A Console report that opens the failing line | P13 (10) | **Yes** | `ErrorLog.Report` takes an `Error`; recipe **cited** from Research A, A2.6 |
| F8 | An optional that is empty when its Unity object is destroyed, on the default path | P01 (26) | **No** | CFE's `HasValue` is true after `Destroy` on three players. The helper `TryGetAlive` works, when the caller remembers it |
| F9 | An optional that can be a serialized field | P15 (6) | **Yes, with a second type** | `SerializableMaybe<T>` round-trips through `JsonUtility` on three players and converts to CFE's `Maybe<T>`. The prototype's own `Maybe<T>` does the same in one type |
| F10 | A `default` result is a failure | P22 (20, "empty `default`") | **No** | section 2.3. An analyzer can flag the word `default`; it cannot see array elements, fields that were never assigned, or `out` parameters |
| F11 | 0 B on the failure path with a struct or enum error, on every player | P22 (20, "allocation") | **No** on Unity 6 IL2CPP; nearly yes on Unity 7 | section 2.3 |
| F12 | 0 B async on UniTask in guard style | P22 (20) | **Yes** on success | row AC: 0 B on three players. On failure F11 applies (row ACf: 256 B on Unity 6 IL2CPP) |
| F13 | Fluent async combinators on UniTask and `Awaitable` | none of the 21 clusters | **Yes**, for whoever maintains the matrix | The frozen fork did it for CFE 2.38.0 (**cited**: positioning 2.3). State-passing overloads over CFE's public API were verified at 0 B on .NET (**cited**: positioning 6.0 b). **Not prototyped here** |
| F14 | Lifetime helpers (owner destroyed means cancelled) | P02 (22) | **Yes** | **cited**: Research A, A3.1 ("helpers need no core type"). Not prototyped here |
| F15 | A small IL2CPP footprint | P22 (20, "size") | **No** at Minimal stripping, the IL2CPP default; **yes** at High | section 6.5: the layer carries all of CFE at Minimal (plus 3.3–5.1 MB against Guard's 0.4–0.6 MB); at High the Companion build is smaller than the Guard build |
| F16 | No dependency: install by git URL, no third-party repackaging of a NuGet package | P22 (20, "NuGet-only") | **No** | by construction; the consumer needs the OpenUPM scoped registry (**cited**: positioning 2.3) |
| F17 | A surface a newcomer can read in one sitting | P22 (20, "foreign style"), P19 (14) | **No** | 1,801 public methods against 51 (`cfe-probes.txt` §6). A layer adds to that number |
| F18 | No process-wide mutable configuration | – | **No** | `cfe-probes.txt` §3 |
| F19 | One engine-free result type shared with a .NET server | – | **Yes, and better** | CFE is that type already for many .NET teams; a NOPE core on NuGet starts at zero users (**inference**) |

Counted: **10 yes** (F1, F2, F3, F5, F7, F9, F12, F13, F14, F19), **4 partly** (F4, F6, F11, which is "no" on
Unity 6 and nearly "yes" on Unity 7, and F15, which is "no" at the default stripping level and "yes" at High),
**5 no** (F8, F10, F16, F17, F18).

### 3.1 What the test leaves

Take away everything a layer can do, and this is what owning the types buys:

1. **`Maybe` on the default path (F8).** The only capability on the list. It concerns `Maybe`, not `Result`.
2. **`default` is a failure (F10).** A semantic choice that cannot be retrofitted, and that an analyzer covers only
   in part.
3. **The trap that stays (F4) and the default that stays (F6).** A layer can add the safe `Try` and the structured
   error. It cannot remove the unsafe `Try` or the `string` error from IntelliSense or from CFE's README and examples.
4. **Costs (F11, F15, F16, F17, F18).** Allocation on Unity 6 IL2CPP, megabytes at the default stripping level (none
   at High), a
   dependency with a scoped registry, a surface 35 times larger, three global statics.

**Verdict of the test.** None of these is something a determined CFE user cannot work around. Items 2 to 4 are
defaults and costs. A direction that claims "features CFE cannot have" as its reason to exist fails this test; the
positioning report had already drawn the same line for 1.x (its section 6.0). The honest reason to own `Result` is of
a different kind: *the product is
for people who are not CFE users, and for them every default must be right without configuration and the thing they
install must be small.* Whether that reason is good enough is the maintainer's decision (section 9, D1). The
directions below are judged against this verdict, not against a list of exclusive features.

## 4. The directions

### 4.0 What all three share, and where they differ

Every direction ships the same **Unity kit**, because that is where Research A's pages are (section 2.2):

- **Adapters** that return failures as values: `Http.GetText`, `Json.Parse`, `Assets.Load`, `SaveFiles` (features F1).
- **Analyzers** in the package: ignored result, `catch` that swallows cancellation (F2, F3).
- **`Error`**: a struct with a stable code, a kind, a message and the creation site; `ErrorLog.Report` (F6, F7).
- **The cancellation rule**: `Try` never catches `OperationCanceledException`; turning cancellation into a value is an
  explicit call at one boundary (F4, F5).
- **An optional for Unity**: empty for destroyed objects, serializable (F8, F9), in whatever form the direction allows.

They also share the agreed constraints: minimum Unity 6000.0, call sites that compile as C# 9, errors are values, bugs
are exceptions, cancellation is not a failure, zero allocation as a measured contract.

They differ in three things only: **who owns `Result` and `Maybe`**, **what the composition idiom is**, and **what has
to be maintained for it**. The kit is the same work in all three. That is why this section is shorter on features than
on consequences.

The shared performance method, used in section 6 and proposed as the release gate of whichever direction is chosen:

- **Allocation** is measured in players, per operation, with a counter that has a positive control in the same
  process: `GC.GetAllocatedBytesForCurrentThread` on CoreCLR, growth of `GC.GetTotalMemory(false)` with the collector
  disabled on IL2CPP (the thread counter returns 0 on Unity 7 IL2CPP, **cited**: Research B, B4.3). Rows K1 and K2
  allocate on purpose and must not read 0; K0 must.
- **Timing** uses Research A's harness: work sliced over frames, several interleaved processes, median and minimum,
  `uptime` recorded.
- **Code size** is taken from a clean `Library` per variant (**cited**: Research B found a fivefold difference between
  a clean and an incremental IL2CPP build), as exact `size -m` section sizes.
- **Full generic sharing.** With IL2CPP code generation set to "Faster (smaller) builds", a value-type `Result` is 26
  times slower on Unity 6 and 34–39 times on Unity 7 (**cited**: Research B, B4.3). No direction escapes this; it was
  **not re-measured** with the 40-byte `Error`. The contract has to say which setting its numbers are for.

### 4.1 Direction A: Companion

> **NOPE is the Unity kit for CSharpFunctionalExtensions: it owns no `Result`, and makes CFE's safe to use in a game.**

This is the direction the CFE-layer test points to when read literally: 14 of 19 features are deliverable on CFE,
fully or partly, so
deliver them there and stop competing with a library that has 41.6 M NuGet downloads.

**The case for A at its strongest.**

1. CFE is mature and known: 41.6 M NuGet downloads and an API many .NET developers have already learned (**cited**:
   positioning 2.1). A from-zero NOPE core is new code with new bugs.
2. One result type on the client and on a .NET server.
3. The ecosystem gets a Unity kit without one more Result type. Research A's P22 is a catalogue of such types and of
   the reasons each was not adopted.
4. NOPE's maintainer owns the least code.
5. Time is on its side. On Unity 7 CoreCLR CFE's guard pipeline is as fast as the prototype's, and on Unity 7 IL2CPP
   the failure allocation is gone for an `IEquatable` struct error (section 2.3).

**Target users and jobs.**

- Teams whose game shares code with a .NET server that already returns CFE results: one result type on both sides of
  the wire, in shared DTO validation and shared rules.
- The developers who already use CFE in Unity (70 OpenUPM downloads a month) and today have none of the kit.
- .NET developers who arrive in Unity and know CFE.

**Killer features, pains and the test.**

| Killer feature | Pains (pages) | Layer on CFE? |
|---|---|---|
| Unity operations that return CFE results with a structured `Error` | P06 (19), P07 (15), P10 (11) | Yes (F1) |
| Analyzers for CFE code in Unity, including a rule against CFE's own `Result.Try` and `Maybe.From` on Unity objects | P04 (27), P03 (14), P19 (14), P01 (26) | Yes (F2, F3; the two extra rules are not prototyped) |
| Cancellation-safe `Try`, `CancellationAsError` | P03 (14), P02 (22) | Partly (F4), yes (F5) |
| `SerializableMaybe<T>` and `TryGetAlive` | P15 (6), P01 (26) | Yes with a second type (F9); P01 only when the helper is called (F8) |

Every feature passes, because the direction is the layer. **It does not justify owning core types and does not
claim to.** The question to ask of A is the reverse one: what does its user live with? The answer is section 3.1,
items 1 to 4, unchanged.

**Two variants.**

- **A1, pure.** NOPE owns `Error` and helpers. Optional values are CFE's `Maybe<T>` plus `SerializableMaybe<T>` for
  fields and `TryGetAlive` for Unity objects.
- **A2, split ownership.** As A1, but NOPE also ships its own Unity-native `Maybe<T>` (the one from direction B) next
  to CFE's `Result`. This is the option Research A asked the synthesis to weigh (A3.2).

**A2 was prototyped as a compile probe and should not be built** ([`name-collision.txt`](prototypes/results/dotnet/name-collision.txt), **measured**):

| Source file | Result |
|---|---|
| `using CSharpFunctionalExtensions; using NOPE;` then `Maybe<int>` | `CS0104`: ambiguous between `CSharpFunctionalExtensions.Maybe<T>` and `NOPE.Maybe<T>` (the same for `Result<,>` if NOPE keeps one) |
| only CFE's namespace imported, `Error` aliased, NOPE's optional written as `NOPE.Maybe<T>` in every signature | builds. A `using` alias cannot be an open generic type, so the choice is the namespace prefix everywhere or one alias per closed `Maybe<X>` |
| code placed in `namespace NOPE.Something` | builds, and the simple names bind to NOPE's types **silently**, before any `using` is looked at |

A user of A2 must import CFE's namespace to get `Result`, and that import brings CFE's `Maybe` with it. The agreed
name `Maybe` cannot be kept without a prefix or an alias in every file, and CFE's own combinators (`ToResult`, `Bind` over
`Maybe`) return and accept CFE's type, so the two optionals would meet at every boundary. Split ownership solves P01
on paper and creates a daily friction that neither A1 nor B has. **If A, then A1.**

**Package layout.**

| Assembly | Contents | References |
|---|---|---|
| `NOPE.Cfe` (runtime) | `Error`, `UnityResult.Try`/`TryAsync`, `UnityMaybe`, `SerializableMaybe<T>`, adapters returning CFE results | `CSharpFunctionalExtensions.dll`, UnityEngine |
| `NOPE.Cfe.UniTask` | `CancellationAsError`, UniTask forms of the adapters | the above, UniTask (compiled only when UniTask is installed) |
| `NOPE.Cfe.Editor` | drawer for `SerializableMaybe<T>` | |
| `NOPE.Analyzers.dll` | rules for CFE's types | Roslyn 4.3.x, `netstandard2.0` |

- **OpenUPM:** `com.kwanjoong.nope` with a dependency on `org.nuget.csharpfunctionalextensions`. The consumer needs
  the OpenUPM scoped registry; an install by git URL alone cannot resolve the dependency. A UPM package that depends on
  that package resolved, compiled and ran on Unity 6000.0.85f2 and 7000.0.0a23 (**cited**: positioning 2.3; again
  here, section 6).
- **NuGet:** a small `Nope.Error` package at most, for server code that wants the same error type. CFE's NuGet package
  cannot itself become Unity-aware (`MSBU0006`, **cited**: positioning 2.3), which is the room this direction lives in.
- **Async:** the asset Unity loads is `netstandard2.0`, which has CFE's `Task` extensions only, no `ValueTask`
  (**cited**: positioning 2.1). The Companion teaches guard style on UniTask and `Awaitable` and tells users to stay
  off the fluent `Task` chain (560–923 B and up to 2.7 µs per chain, section 2.3).
- **Coexistence:** UniTask and `Awaitable` as in B. R3: no collision of NOPE's making, because NOPE defines neither
  `Result` nor `Unit`; CFE's non-generic `Result` collides with `R3.Result` in a file that imports both (**inference**
  from the same rule as the architecture audit's E-1; not probed). VContainer and MessagePipe: no shared type names.

**Performance contract.** Only for NOPE's layer: it adds 0 B to what CFE does. It cannot promise 0 B on the failure
path on Unity 6 IL2CPP (256 B per failing pipeline with `Error`, 128 B with an enum, **measured**), and it inherits a
guard pipeline that is 3 times slower than the prototype core on IL2CPP and equal on CoreCLR (**measured**, rows C1
and G1). Code size: plus 5.1 MB (Unity 6) and 3.3 MB (Unity 7) for the size feature at Minimal stripping, plus 0.10 and 0.07 MB
at High (**measured**, section 6.5).

**Risks.**

| Risk | Assessment |
|---|---|
| Maintenance cost | Lowest of the three for the core (none), but NOPE now tracks someone else's API and a third-party repackaging of it (UnityNuGet on OpenUPM). **Inference** |
| IL2CPP code size | Highest of the three at the default stripping level; lowest at High (section 6.5) |
| Learning curve | Highest for a newcomer: CFE's surface plus the list of its members to avoid in Unity (`Result.Try`, `Maybe.From` on Unity objects, `Result<T>` with string errors, the `Task` chain). A product that starts with "do not use these parts of the thing we depend on" is hard to explain. **Inference** |
| Unity 6 against Unity 7 | Small. The layer is C# 9. On Unity 7 CFE's costs shrink (section 2.3) |
| CFE adds the same features | Cannot happen in the NuGet package for anything that touches `UnityEngine`. CFE could fix `Try` or add analyzers; that would help this direction, not hurt it |
| Nobody switches | The ceiling is CFE's Unity audience, which is as small as NOPE's today (section 2.1). The direction gives the no-library majority no new reason to adopt CFE first. **Inference** |
| Identity | NOPE stops being a Result library. The name and the 1.x users' types go |

**What 1.x users lose and gain.** They lose NOPE's `Result<T, E>` and `Maybe<T>` and move to CFE's (the mapping of
positioning section 9, read backwards), the UniTask and `Awaitable` combinators (CFE's are `Task`-based), and the 0 B
failure path on Unity 6 IL2CPP. They gain the kit and a result type that the .NET world already knows.

### 4.2 Direction B: Guard

> **NOPE is the failure-handling kit that Unity itself lacks: three small types, one plain-C# idiom, Unity's failable
> operations as values, and analyzers that hold the rules.**

The idiom is one line, and it is ordinary C#:

```csharp
if (!(await Http.GetText(url, ct)).TryGetValue(out string body, out Error error)) return error;
```

Nothing else has to be learned to use the library: no combinator vocabulary, no lambdas, no query syntax. `using`,
`try`/`finally`, loops and the debugger behave as in any other method, because it is any other method.

**Target users and jobs.**

- The majority of section 2.1: Unity developers on UniTask or `Awaitable` with no Result library, who meet
  `UnityWebRequest`, `JsonUtility` and asset loading and want failures they cannot forget. Solo developers dominate
  P07, P08 and P10; mid-size teams P06 and P14 (**cited**: Research A, A1).
- Teams that want one convention the compiler helps to hold (P19, 14 pages).
- Not served first: developers who want long fluent chains (see direction C and decision D2).

**Killer features, pains and the test.**

| # | Killer feature | Pains (pages) | Layer on CFE? | Prototyped here |
|---|---|---|---|---|
| G1 | **Unity operations that cannot fail silently.** Adapters with typed errors: offline, HTTP status, damaged JSON, missing asset, denied file access | P06 (19), P07 (15), P10 (11) | **Yes** (F1) | HTTP, JSON, `Resources`, files; correct on three players. **Not** Addressables, AssetBundles or scenes, which are most of P06 |
| G2 | **The warnings the compiler lacks.** Ignored results, through `await` and interfaces; `catch` that swallows cancellation | P04 (27), P03 (14), P19 (14) | **Yes** (F2, F3) | NOPE001, NOPE002 against Roslyn 4.3.1; not loaded into a Unity Editor here (mechanism **cited**: Research A, A2.5) |
| G3 | **One optional that Unity understands.** A field in the Inspector, empty when the object is destroyed, the same type in the API | P01 (26), P15 (6) | **No** on the default path (F8); yes with two types (F9) | Semantics and `JsonUtility` round-trip on three players; the Inspector drawer is not prototyped |
| G4 | **An error that says what and where.** Code, kind, message, file and line that survive release players; one call to report it to the Console | P14 (14), P13 (10), P20 (10) | **Partly** (F6), yes (F7) | Creation site correct on three players, where stack traces carry no file names |
| G5 | **Cancellation is never an error.** `Try` cannot swallow it, there is no setting to get wrong, and the opt-in conversion is one visible call | P03 (14), P02 (22) | **Partly** (F4), yes (F5) | On three players, including a request cancelled in flight |

**Plainly: four of the five pass or partly pass the test.** Guard does not have a feature list that CFE cannot
match. What it has is the list of section 3.1 as *defaults*: a user who installs the package and follows IntelliSense
gets the Unity-aware optional, the failing `default`, the safe `Try`, the structured error and 0 B on every player
without choosing any of them, from a core that is small enough to own without strain:

| | Prototype core | CFE 3.7.0 | |
|---|---:|---:|---|
| Source files | 3 | 341 | **measured** / **cited**: positioning 2.1 |
| Public types | 11 | 42 | **measured**: `cfe-probes.txt` §6 |
| Public methods | 51 | 1,801 | **measured**: same |
| Result and optional structs | 2 | 6 | **measured**: same |

The usual argument for *not* owning a core is its maintenance cost. In Guard that argument is weak, because the cost
of 1.x was never in the core. It was in the 242 hand-copied async overloads (**cited**: architecture audit, A-9), and
Guard has none.

**Package layout.**

| Assembly | Contents | References |
|---|---|---|
| `NOPE` | `Result<T, E>`, `Error`, `Maybe<T>`, `Unit`; a small synchronous combinator set (`Map`, `Bind`, `MapError`, `Ensure`, `Tap`, `Match`, with state-passing forms) | none. Shipped as source; `#if UNITY_5_3_OR_NEWER` adds `[SerializeField]` and the Unity liveness check (decision D4) |
| `NOPE.Unity` | adapters on `Awaitable`, `ErrorLog`; lifetime helpers (**not prototyped**) | `NOPE`, UnityEngine modules |
| `NOPE.UniTask` | `Try` for UniTask lambdas, `CancellationAsError`, UniTask forms of the adapters | `NOPE`, UniTask; compiled only when UniTask is installed |
| `NOPE.Addressables` | the Addressables adapter | compiled only when Addressables is installed. **Not prototyped** |
| `NOPE.Editor` | drawer for `Maybe<T>` | **Not prototyped** |
| `NOPE.Analyzers.dll` | NOPE001, NOPE002 and later rules | Roslyn 4.3.x, `netstandard2.0`, placed next to the runtime asmdef so that it reaches every referencing assembly (**cited**: Research A, A2.5) |

- **OpenUPM and git URL:** one package, no dependencies.
- **NuGet:** the same core source compiled without the Unity symbol. The prototype core builds for `netstandard2.1`
  as C# 9 with warnings as errors and passes its checks on .NET 10
  ([`core-checks.txt`](prototypes/results/dotnet/core-checks.txt), **measured**). The NuGet package must stay
  engine-free (a NuGet package that uses Unity APIs is blocked on Unity 7, and a UPM package may not import a NuGet
  package; **cited**: positioning 2.3), so Unity users get the source through UPM and servers get the DLL.
- **UniTask:** not required. The adapters are on `Awaitable`, which needs no package; projects on UniTask await them
  directly or use the UniTask forms. Measured: a guard pipeline on UniTask costs 57–120 ns and 0 B; the same on
  `Awaitable` that completes synchronously costs 0.5–1.1 µs and 0 B (rows AG, AA). So `Awaitable` is right for I/O
  adapters, where the operation takes milliseconds, and wrong for hot loops (decision D8).
- **R3:** the generic `Result<T, E>` has no rival; the static class `Result` and the type `Unit` collide with
  `R3.Result` and `R3.Unit` in a file that imports both (`CS0104`, **cited**: architecture audit, E-1; decision D7).
  Guard code names them rarely: the implicit conversions replace `Result.Ok`/`Result.Fail` in most returns, which
  leaves `Result.Try`, `Result.Combine` and `Unit`.
- **VContainer, MessagePipe:** no shared type names, no adapter needed (NOPE's verbs do not exist there, **cited**:
  architecture audit, E-3).

**Performance contract** (what CI would gate, with the method of section 4.0):

1. Core operations and the library's own share of each adapter allocate **0 B per operation on success and on
   failure** on Unity 6 IL2CPP, Unity 7 IL2CPP and Unity 7 CoreCLR. Measured for the prototype: rows G1, G2, G1f, G2f,
   AG, AGf, AA, AAf, SG, M1–M5, E1 are 0 B on all three. `WithContext` allocates by design (32–48 B, row E2), on the
   failure path only.
2. No operation throws for an expected failure. A failing guard pipeline costs 2.5–24 ns against 2.6–10 µs for a throw
   (rows G1f, G2f, P2f).
3. A code-size budget per assembly at Minimal and at High stripping. Measured for the size feature: plus 0.60 MB
   (Unity 6) and 0.38 MB (Unity 7) at Minimal, plus 0.13 and 0.08 MB at High, including the feature's own code (section 6.5).
4. Timings are published, not gated. Two measured facts belong in the documentation: a `Result<int, Error>` guard
   pipeline is 3 to 5 times slower than one with an enum error (rows G1, G2), so hot paths should use an enum or a
   small struct as `E`; and the full-generic-sharing penalty of section 4.0.

**Risks.**

| Risk | Assessment |
|---|---|
| Maintenance cost | Core: low. Adapters: a long tail. Each one follows a Unity API that changes between versions (`UnityWebRequest` changed its error fields, **cited**: Research A, EN2-01). The adapter list must be short and decided (D8). **Inference** |
| IL2CPP code size | Lowest of the three at the default stripping level. At High the Companion build is slightly smaller (section 6.5) |
| Learning curve | Lowest: one idiom. The price is verbosity: the guard line is long, and it repeats. C# has no `?` operator and an `await`-based imitation was rejected with measurements (**cited**: Research B, finding 3) |
| Unity 6 against Unity 7 | Smallest. The same C# 9 text on both; C# 14 adds one piece of sugar (section 5.8) |
| CFE adds the same features | CFE has the idiom already. It cannot add the Unity kit to its NuGet package. If a third party ships "CFE for Unity", that is direction A built by someone else; Guard's answer is the defaults of section 3.1 |
| Nobody switches | **The largest risk.** The idiom is so plain that a developer can say "I can write this struct myself", and Research A shows that they do (EN2-29: a type "that I find myself adding to all my projects"). The reason to install has to be the kit: the adapters and analyzers are what nobody writes for themselves. If the adapters turn out thin, Guard is a small struct with a README. **Inference** |
| Fluent users | 1.x users who chose NOPE for chains get fewer of them (D2) |

**What 1.x users lose and gain.** They lose the async combinators on UniTask and `Awaitable` (unless D2 chooses the
add-on), the `…Safe` variants (replaced by `Try`), `Finally`, `Or`/`OrElse`, the LINQ query methods on `Maybe`
(`Select`, `SelectMany`, `Where`) and the three 1.x namespaces. `Result.Of` becomes `Result.Try` and stops turning
cancellation into a failure, which was a bug in 1.x (#59, **cited**: Research B, B5 axis 2). They gain `Error`, the
adapters, the analyzers, an optional that is serializable and empty for destroyed objects, and `default` as a failure.
The player no longer carries the 121 UniTask overloads, which the architecture audit measured at 575 kB of native code
at the default stripping level, called or not (**cited**: architecture audit, A-10); a size comparison with 1.x on the
same feature was not made (section 10). There is no compatibility
layer; that was agreed.

### 4.3 Direction C: Railway

> **NOPE is the complete railway-oriented toolkit for Unity: every combinator on every async type, allocation-free,
> with the Unity kit on top.**

This is NOPE 1.x done properly: the same types as Guard, plus `Map`, `Bind`, `Ensure`, `Tap`, `Match`, `MapError`,
`Or` and the rest, each in every combination of sync and async receiver and function, for UniTask and for
`Awaitable`, each with a state-passing form, generated from one description.

**Target users and jobs.**

- Developers who think in pipelines: from F#, Rust or CFE's README. Existing NOPE 1.x users (14 OpenUPM downloads a
  month).
- The job: write a multi-step fallible flow as one expression, with no intermediate names and no allocation.

**Killer features, pains and the test.**

| # | Killer feature | Pains (pages) | Layer on CFE? | Prototyped here |
|---|---|---|---|---|
| R1 | **Fluent async chains on UniTask and `Awaitable` at 0 B**, with state-passing overloads | none of the 21 clusters; P22 names "overload ambiguity" and "foreign style" as barriers | **Yes**, by whoever maintains the matrix (F13) | 22 UniTask methods; 0 B with static lambdas on three players (rows AR, ARs, SR). No `Awaitable` set was written |
| R2 | Everything in Guard (G1–G5) | as in 4.2 | as in 4.2 | as in 4.2 |

**Plainly: the feature that distinguishes Railway from Guard passes the test and maps to no pain cluster.** A layer
can put UniTask combinators over CFE's types; one did, and has 5 downloads a month. Railway does not justify owning
the core types by its own feature. It inherits Guard's justification and adds the largest cost in the project.

That cost is measured in three places:

- **Surface.** 22 methods cover five verbs on one async type in the prototype. 1.x has 121 async overloads per
  backend, 242 in two hand-written copies, and each unused overload costs 4.7 kB of IL2CPP code at the default
  stripping level, 575 kB for the set (**cited**: architecture audit, A-9 and A-10). State-passing forms double the
  number. CFE, which follows the same logic to the end, has 1,664 extension methods (**measured**).
- **Speed and allocation.** The fluent chain is not faster than the guard: 147–152 ns against 109–120 ns on IL2CPP
  and 95 against 57 ns on CoreCLR for three synchronously completed steps, both 0 B (rows AR, AG); 284–316 against
  200–253 ns on IL2CPP when a step suspends (rows SR, SG). With lambdas that capture, the chain allocates 152–324 B (row ARc), so
  the 0 B promise holds only for code written with `static` lambdas and state parameters, which is the least readable
  form (section 5.5).
- **Two async types.** The adapters return `Awaitable` and the chain is on UniTask, so the prototype's Railway
  version of the size feature has to wrap every adapter call
  ([`src/Size/railway/Game.cs`](prototypes/unity/src/Size/railway/Game.cs)). Removing the wrapper means generating
  the whole matrix twice, and on Unity 6 the two sets collide with `CS0121` when both namespaces are imported
  (**cited**: architecture audit, A-5).

**Package layout.** As Guard, plus:

| Assembly | Contents | References |
|---|---|---|
| `NOPE.Railway.UniTask` | generated async combinators for UniTask | `NOPE`, UniTask |
| `NOPE.Railway.Awaitable` | the same for `Awaitable` | `NOPE`, UnityEngine |

OpenUPM, NuGet and coexistence as in Guard, with one addition: the verbs `Select`, `Where` and `SelectMany`, if kept,
share names with LINQ and R3 but not receivers (**cited**: architecture audit, E-3).

**Performance contract.** As Guard, plus: every generated combinator allocates 0 B when called with `static`
lambdas or state-passing overloads (measured for the 22: rows AR, ARs, ARf, SR). Capturing lambdas are outside the
contract; an analyzer would have to say so at the call site (not prototyped). The code-size budget is per backend
assembly, and a project that never calls a combinator still pays for it at Minimal stripping: the size feature costs
plus 1.16 MB (Unity 6) and 0.71 MB (Unity 7) against Guard's 0.60 and 0.38 MB, and plus 0.30 and 0.20 MB against
0.13 and 0.08 MB at High, with only 22 of the methods present
(**measured**, section 6.5).

**Risks.**

| Risk | Assessment |
|---|---|
| Maintenance cost | Highest. A generator, its tests, two backends, and a public surface in the hundreds that can never shrink after 2.0. **Inference** from the audit's counts |
| IL2CPP code size | Grows with the matrix, used or not, at the default stripping level |
| Learning curve | Two idioms in one library (the guard exists in C too), a vocabulary of verbs, and rules about lambdas for the allocation promise |
| Unity 6 against Unity 7 | Largest. `extension(Result)` solves the factory problem only on Unity 7; the dual-backend ambiguity needs different answers per era (section 5.8) |
| CFE adds the same features | CFE is already the reference implementation of this style. A race on combinator count against 1,664 methods is one NOPE loses by construction. NOPE's edge would be UniTask, `Awaitable` and 0 B: real, and narrow |
| Nobody switches | The one data point is the frozen fork (section 2.1). The audience that wants this style in Unity exists and appears to be small. **Inference** |

**What 1.x users lose and gain.** They lose least: the combinators stay, renamed and regenerated. They gain what
Guard's users gain. This is the direction of least regret for the current users and of least evidence for new ones.

### 4.4 Directions considered and not carried forward

| Idea | Why not |
|---|---|
| **A three-state `Result`** (success, failure, cancelled) | It is the one design that a layer on CFE cannot imitate at all (**cited**: Research A, A3.2 item 3), so it would be a real moat. It was rejected because every synchronous consumer would have to handle a state that cannot occur there, in every `Match` and every guard (**cited**: Research B, B5 axis 2 C), and because cancellation as an exception already does what the user wants: nothing after the `await` runs. Kept as an option in decision D3 |
| **`await` as the `?` operator** (a custom async method builder) | Skips `using` and `finally` on the failure path, or costs 1.5–1.9 µs and 72 B per failure with a sentinel exception; limited to one type parameter (**cited**: Research B, finding 3) |
| **Split ownership** (CFE's `Result`, NOPE's `Maybe`) | Section 4.1, variant A2 |
| **No `Maybe` at all**, nullable types instead | The name stays by agreement, and `T?` cannot be serialized or see a destroyed object (**cited**: Research B, B5 axis 5 B) |
| **Guard without any combinators** | Considered as the purest form. The prototype keeps six synchronous verbs (nine methods with the state-passing forms) because they live in the same file and need no second assembly, and `Map`/`Match` on a value is common in expression-bodied members. It is part of decision D2, not a direction |

## 5. API sketches: the same game code five ways

Columns: **plain** is C# with UniTask as most Unity projects write it today; **CFE** is CSharpFunctionalExtensions 3.7.0
as its README teaches it; **Companion**, **Guard** and **Railway** are the three directions.

Status of the code. The Guard, Railway and Companion members used below exist in the prototypes and ran on the three
players (section 6). One complete feature, "boot the profile" (scenarios 5.1 to 5.4 and 5.6 in one method), is compiled
and run in four styles in [`prototypes/unity/src/Size/`](prototypes/unity/src/Size/); the snippets are cut from those
files and from [`Correctness.cs`](prototypes/unity/src/Bench/Correctness.cs) and shortened. CFE snippets are adapted
from [`experiments/prior-art-tasks/CFE/Tasks.cs`](experiments/prior-art-tasks/CFE/Tasks.cs) (Research B, compiled and
run there). Snippets marked *sketch* were not compiled.

"Companion: the same text" means the same text once the Companion ships the same adapters over CFE's types. The
prototype's Companion layer has one adapter (`CfeJson.Parse`); its version of the feature writes the download and the
asset load by hand.

All Guard and Companion code is C# 9 and is the same text on Unity 6 and Unity 7. Section 5.8 collects what C# 14
changes.

### 5.0 The whole feature, once

Read the save file, or download defaults when there is none; parse; validate; load an icon; apply a setting if
present; grant gold; write the save. Seven outcomes, each with its own message. Guard version, complete, from
[`src/Size/guard/Game.cs`](prototypes/unity/src/Size/guard/Game.cs):

```csharp
private static async UniTask<Result<string, Error>> BootCore(
    string savePath, string defaultsUrl, IReadOnlyDictionary<string, string> settings, string icon, CancellationToken ct)
{
    Result<string, Error> saved = SaveFiles.ReadText(savePath);
    if (!saved.TryGetValue(out string json, out Error error))
    {
        if (error.Kind != ErrorKind.NotFound) return error;                       // unreadable is not "new player"
        if (!(await Http.GetText(defaultsUrl, ct)).TryGetValue(out json, out error)) return error;
    }

    if (!Json.Parse<Profile>(json).TryGetValue(out Profile profile, out error)) return error;
    if (!Validate(profile).TryGetValue(out profile, out error)) return error;
    if (!(await Assets.Load<TextAsset>(icon, ct)).TryGetValue(out TextAsset asset, out error)) return error;

    int fps = TargetFps(settings).GetValueOr(Ui.DefaultFps);

    if (profile.gold + 100 > Ui.MaxGold) return Error.New("wallet.full", null, ErrorKind.Conflict);
    profile.gold += 100;
    if (!SaveFiles.WriteText(savePath, JsonUtility.ToJson(profile)).TryGetValue(out _, out error)) return error;
    return Ui.Welcome(profile, fps, asset.text.Length);
}
```

The same feature in the four styles, all producing the same seven lines of output on both IL2CPP players
([`results/size/*.run.txt`](prototypes/results/size/), **measured**):

| Style | Lines of `Game.cs` | Notes |
|---|---:|---|
| plain C# + UniTask | 78 | three private exception classes and six `catch` clauses to keep the outcomes apart |
| Guard | 62 | |
| Railway | 77 | a `Context` struct and tuples to carry values along the chain, a wrapper from `Awaitable` to UniTask |
| Companion | 90 | includes the hand-written download and asset load (see above); with the full adapter set it would be Guard's text (**inference**) |

Line counts of one feature by one author are weak evidence. What they do show is that the fluent form did not come out
shorter than the guard form here, and that the plain form needs a type per outcome to tell its failures apart.

### 5.1 Load an asset (pain P06, 19 pages)

```csharp
// plain: the request never throws and never fails; a missing asset is a null to remember
ResourceRequest request = Resources.LoadAsync<Sprite>("Icons/" + id);
await request;
var icon = request.asset as Sprite;
if (icon == null) { Debug.LogError("icon missing: " + id); return; }

// CFE: no Unity adapter exists; each project writes this wrapper, usually with a string error
Result<Sprite> icon = await LoadIcon(id);          // Task<Result<Sprite>>, hand-written
if (icon.IsFailure) { Debug.LogError(icon.Error); return; }

// Companion (CFE's Result<T, E>, NOPE's Error and adapter)
if (!(await Assets.Load<Sprite>("Icons/" + id, ct)).TryGetValue(out Sprite icon, out Error error)) return error;

// Guard: the same line; Result is NOPE's
if (!(await Assets.Load<Sprite>("Icons/" + id, ct)).TryGetValue(out Sprite icon, out Error error)) return error;
//   error.Kind == ErrorKind.NotFound, error.Code == "asset.not_found", error.FileName/Line == this line

// Railway (sketch: needs the Awaitable combinator set, or a wrapper to UniTask as in the prototype)
return Assets.Load<Sprite>("Icons/" + id, ct).Map(static icon => new IconView(icon));
```

The Companion and Guard lines are the same text. That is the CFE-layer test for this feature in one glance: the
adapter does not care who owns `Result` (section 3, row F1).

The prototype's adapter wraps `Resources.LoadAsync`. Most of P06 is about Addressables, AssetBundles and scene loads,
where the failure is a log line or a status field (**cited**: Research A, P06). That adapter is not prototyped
(section 10).

### 5.2 Load a save file (pain P10, 11 pages)

```csharp
// plain: a missing file, an empty file and a damaged file are easy to confuse with "new player"
SaveData data;
try
{
    data = File.Exists(path) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(path)) : new SaveData();
}
catch (ArgumentException) { data = new SaveData(); }       // damaged save silently becomes a new game
if (data == null) data = new SaveData();                    // "" parses to null without an exception

// CFE (README style): Result.Try catches every exception, including OperationCanceledException
Result<SaveData> data = Result.Try(() => JsonUtility.FromJson<SaveData>(File.ReadAllText(path)))
    .Ensure(d => d != null, "empty save");                  // string errors: which one was it?

// Guard (Companion: the same text with CFE's Result)
Result<string, Error> text = SaveFiles.ReadText(path);
if (!text.TryGetValue(out string json, out Error error))
{
    if (error.Kind != ErrorKind.NotFound) return error;      // unreadable or denied: a real failure
    return SaveData.NewGame();                               // only a missing file is a new player
}
if (!Json.Parse<SaveData>(json).TryGetValue(out SaveData data, out error)) return error;   // Corrupt: "", "{", non-object
return data;

// Railway (sketch): recovering from one kind of failure needs a recovery verb (`OrElse` in 1.x),
// which the prototype's slice does not have
return SaveFiles.ReadText(path)
    .Bind(static json => Json.Parse<SaveData>(json))
    .OrElse(static e => e.Kind == ErrorKind.NotFound ? SaveData.NewGame() : Result.Fail(e));
```

In this chain only the file read can produce `NotFound`. With one more step that can (an asset load), a recovery at
the end would treat that as a new player too; in a chain the recovery has to be nested inside the step it belongs to,
where the guard version simply puts it next to that step.

`JsonUtility` cannot report a missing or ill-typed member (**cited**: Research A, A2.3), so `Json.Parse` promises only
what it checks: empty text, a non-object and a syntax error.

### 5.3 Call the network (pain P07, 15 pages; P03, 14 pages)

```csharp
// plain (UniTask): two catch blocks whose order matters, in every method that calls the network
try
{
    using var request = UnityWebRequest.Get(url);
    await request.SendWebRequest().WithCancellation(ct);
    return Parse(request.downloadHandler.text);
}
catch (OperationCanceledException) { throw; }               // forget this and a scene change shows "Network error"
catch (UnityWebRequestException e) { ShowError(e.Message); return null; }

// CFE (README style, Task-based): works in Unity, allocates, and Try swallows cancellation by default
Result<string> body = await Result.Try(() => Get(url, ct));                 // Get is hand-written, returns Task<string>

// Guard (Companion: the same text)
if (!(await Http.GetText(url, ct)).TryGetValue(out string body, out Error error)) return error;
//   offline, DNS, TLS      -> ErrorKind.Unavailable  "http.connection"
//   404 / 401 / 5xx        -> NotFound / Denied / Unavailable  "http.status.<code>"
//   cancelled token        -> OperationCanceledException, and the request is aborted
```

Measured in the three players ("Correctness" block of each file in
[`results/players/`](prototypes/results/players/)): a cancelled token throws before the request starts; cancelling a
request in flight against a local listener aborts it and throws, 0.00 s after the cancel; an unreachable `file://` URL
is a failure value.

### 5.4 Validate input (synchronous)

```csharp
// plain
static bool TryValidate(ProfileDto dto, out Profile profile, out string problem) { ... }

// CFE (README style)
static Result<Profile> Validate(ProfileDto dto) =>
    Result.SuccessIf(!string.IsNullOrEmpty(dto.Name), dto, "name is empty")
        .Ensure(d => d.Level is >= 1 and <= 100, "level must be 1-100")
        .Map(d => new Profile(d.Name, d.Level));

// Guard (Companion: the same with Result.Success<Profile, Error>(...) for the last line)
static Result<Profile, Error> Validate(ProfileDto dto)
{
    if (string.IsNullOrEmpty(dto.Name)) return Error.New("profile.name_empty", kind: ErrorKind.Invalid);
    if (dto.Level < 1 || dto.Level > 100) return Error.New("profile.level_range", kind: ErrorKind.Invalid);
    return new Profile(dto.Name, dto.Level);
}

// Railway
static Result<Profile, Error> Validate(ProfileDto dto)
{
    Result<ProfileDto, Error> start = dto;
    return start
        .Ensure(static d => !string.IsNullOrEmpty(d.Name), Error.New("profile.name_empty", kind: ErrorKind.Invalid))
        .Ensure(static d => d.Level >= 1 && d.Level <= 100, Error.New("profile.level_range", kind: ErrorKind.Invalid))
        .Map(static d => new Profile(d.Name, d.Level));
}
```

The core has no type that collects several validation errors. Research B's task (a) requires all messages at once;
its Guard-style version collects them in a list by hand and passes its checks
([`tasks-guard.txt`](prototypes/results/dotnet/tasks-guard.txt), **measured**). Research B describes an inline-first
`ErrorList<E>` for this (B5, axis 1, option D); it is not prototyped (section 10).

### 5.5 An async chain with cancellation (pains P02, P03 and P04: 22, 14 and 27 pages)

A button claims the daily reward: log in, fetch the inventory, grant the reward. The object that owns the button can be
destroyed at any await.

```csharp
// plain (UniTask)
async UniTaskVoid OnClaimClicked()
{
    try
    {
        var session = await backend.Login(user, destroyCancellationToken);          // throws AuthException
        var inventory = await backend.FetchInventory(session, destroyCancellationToken);
        if (inventory.IsFull) { view.Show("Inventory full"); return; }
        int gold = await backend.GrantDailyReward(session, destroyCancellationToken);
        view.Show("Reward " + gold);
    }
    catch (OperationCanceledException) { }                    // must come first; see NOPE002
    catch (Exception e) { view.ShowError(e.Message); }        // also catches bugs (NullReferenceException) as "errors"
}

// CFE (README style, adapted from experiments/prior-art-tasks/CFE/Tasks.cs; Task-based)
Task<string> Claim(string user, CancellationToken ct) =>
    Result.Try(() => backend.Login(user, ct), e => e is AuthException a ? new ClaimError.LoginFailed(a.Message) : Rethrow<ClaimError>(e))
        .Map(async session => (session, inventory: await backend.FetchInventory(session, ct)))
        .Ensure(x => !x.inventory.IsFull, (ClaimError)new ClaimError.InventoryFull())
        .Map(x => backend.GrantDailyReward(x.session, ct))
        .Match(gold => "Reward " + gold, ToText);

// Guard (Companion: the same text; the backend wrappers return CFE's Result)
async UniTaskVoid OnClaimClicked()
{
    Result<int, Error> result = await Claim(user, destroyCancellationToken);   // cancellation: nothing below runs
    if (!result.TryGetValue(out int gold, out Error error)) { view.ShowError(error); return; }
    view.Show("Reward " + gold);
}

async UniTask<Result<int, Error>> Claim(string user, CancellationToken ct)
{
    if (!(await backend.Login(user, ct)).TryGetValue(out Session session, out Error error)) return error;
    if (!(await backend.FetchInventory(session, ct)).TryGetValue(out Inventory inventory, out error)) return error;
    if (inventory.IsFull) return Error.New("inventory.full", kind: ErrorKind.Conflict);
    return await backend.GrantDailyReward(session, ct);
}

// Railway (sketch): `session` is needed two steps later, so it travels in a tuple
UniTask<Result<int, Error>> Claim(string user, CancellationToken ct) =>
    backend.Login(user, ct)
        .Bind((backend, ct), static (s, session) => s.backend.FetchInventory(session, s.ct).Map(session, static (session, inventory) => (session, inventory)))
        .Ensure(static x => !x.inventory.IsFull, Error.New("inventory.full", kind: ErrorKind.Conflict))
        .Bind((backend, ct), static (s, x) => s.backend.GrantDailyReward(x.session, s.ct));
```

The Railway version is written in the form that keeps the 0 B promise. With capturing lambdas it reads better and
allocates 152–324 B per call (**measured**, row ARc).

What happens to cancellation in each:

| | Token cancelled while awaiting | Evidence |
|---|---|---|
| plain | `OperationCanceledException`; correct only if every `catch (Exception)` is preceded by a filter | **cited**: Research A, P03 |
| CFE `Result.Try` | becomes a failure with the text "The operation was canceled." unless the lambda rethrows it or the process-wide handler is replaced | **measured**: [`cfe-probes.txt`](prototypes/results/dotnet/cfe-probes.txt) §2 and §3, and the three players |
| Companion, Guard, Railway `Try` | `OperationCanceledException` leaves `Try` untouched; there is no setting that changes it | **measured** in the three players |
| any of the three, opt-in | `.CancellationAsError()` at one boundary returns `Error.Canceled` and no exception reaches the caller | **measured** in the three players |

In the Guard version the handler has no `try`. An exception that escapes it is a bug or a cancellation, and both
should leave the method: that is the agreed rule "errors are values, bugs are exceptions, cancellation is not a
failure" written as code.

The cost of that choice is known: UniTask throws a new `OperationCanceledException` at every await level, 1.3–9.6 µs
each (**cited**: Research A, A3.3). Guard accepts it for the rare case (a scene change) and offers
`CancellationAsError` for a place that cancels often. Decision D3 lists the alternatives.

### 5.6 An optional reference that can be destroyed (pain P01, 26 pages; P15, 6 pages)

```csharp
// plain: correct here, because `!=` on a declared UnityEngine.Object type uses Unity's operator.
// The same check through an interface, a generic T, `?.`, `??` or `is null` passes for a destroyed object.
[SerializeField] Transform target;                     // "optional" is a comment, not a type
void LateUpdate() { if (target != null) transform.LookAt(target); }

// CFE: Maybe<T> is a readonly struct with readonly fields, so Unity does not serialize it (Research A, A2.3),
// and HasValue stays true after the object is destroyed (measured in the three players)
Maybe<Transform> target;                                // not visible in the Inspector
void LateUpdate() { if (target.HasValue) transform.LookAt(target.Value); }   // MissingReferenceException later

// Companion: a second type for the field, a helper for the check
[SerializeField] SerializableMaybe<Transform> target;
void LateUpdate() { if (target.ToMaybe().TryGetAlive(out Transform t)) transform.LookAt(t); }

// Guard and Railway: one type
[SerializeField] Maybe<Transform> target;
void LateUpdate() { if (target.TryGetValue(out Transform t)) transform.LookAt(t); }   // false when unset or destroyed
```

Measured in the three players: one frame after `Destroy`, the prototype's `Maybe<GameObject>.HasValue` is false, CFE's
is true, and CFE's with the Companion helper is false; the same for a `MonoBehaviour` held as an interface or as
`object` after `DestroyImmediate`. `JsonUtility` round-trips both the prototype's `Maybe<T>` and the Companion's
`SerializableMaybe<T>` in all three players. The Inspector drawer is not prototyped.

The check is not free and not hidden: 3.4–5.2 ns for a Unity object against 1.7–4.0 ns for Unity's own `!=` and
0.3 ns for CFE's `HasValue`, which does not check (**measured**, rows M4, M8, M6). For a type that can never be a Unity
object it costs 0.3–1.9 ns (rows M1, M3).

### 5.7 Report a failure where a developer will see it (pains P13 and P14, 10 and 14 pages)

```csharp
// plain: a log wrapper; double-click in the Console opens the wrapper, and a release player has no line numbers
GameLog.Error("load failed: " + e.Message);

// Guard, Railway, Companion
ErrorLog.Report(error, this);
//   Console: "asset.not_found: Icons/42 (ShopView.cs:57) <- opening the shop"; double-click opens ShopView.cs:57
```

The file and line come from caller-info attributes at the place where the error was created, so they exist in IL2CPP
and CoreCLR release players, which print no file names in stack traces (**measured**: the players report
`Environment.StackTrace has file names: no` and the error site correctly). Creating the error costs 1–7 ns and 0 B
(row E1). The `[HideInCallstack]` recipe for the double-click is Research A's (A2.6) and was not rerun here.

One finding against the prototype: `[CallerFilePath]` stores the **absolute path of the build machine** in the
player, with the user name in it (**measured**: the INFO line "Error.File" in each player report; Research B warned of
it in B4.2, row 10). `Error.FileName` trims it for display, but the string is in the binary. Decision D6 has the
options.

### 5.8 What C# 14 on Unity 7 changes

None of this was compiled here; the mechanisms are **cited** from Research B (B4.2), which verified them on Unity
7000.0.0a23 CoreCLR and IL2CPP with stand-in task types.

```csharp
// Unity 6 (C# 9): a backend assembly cannot add a static member to Result, so the UniTask factory has its own class
Result<Session, Error> r = await UniTaskResult.Try(() => sdk.LoginAsync(ct));

// Unity 7 (C# 14) (sketch): NOPE.UniTask and NOPE.Unity each declare `extension(Result) { static ... TryAsync(...) }`
Result<Session, Error> r = await Result.TryAsync(() => sdk.LoginAsync(ct));
```

| C# 14 feature | Guard | Railway |
|---|---|---|
| Static extension members (`extension(Result)`) | One factory moves from `UniTaskResult.Try` to `Result.TryAsync`. A factory declared on the type itself silently wins over an extension of the same name, so the async form needs its own name or all forms must be extensions (**cited**: Research B, finding 4) | The same, for every factory per backend |
| Static abstract interface members | Optional sugar: an error type that can build itself from an exception, so `Result.Try<T, E>()` needs no mapper. Blocked on Unity 6 (`CS8703`) | The same |
| Dual-backend overload ambiguity (`CS0121` on Unity 6 when both async namespaces are imported, **cited**: architecture audit, A-5) | Does not arise: there is no async combinator set | Arises for the whole matrix. Whether C# 13's `[OverloadResolutionPriority]` resolves it on Unity 7 was **not verified**; the attribute is ignored on Unity 6000.0 (**cited**: Research A, A3.3) |
| C# 15 unions | Not in Unity 7.0 (**cited**: Research B, B4.2 row 8). When they arrive they fit as the `E` of `Result<T, E>` in any direction | The same |

The guard line itself is identical in both eras. For Guard, Unity 7 changes one factory name; for Railway it changes
how the whole surface is declared and resolved. That difference is the "Unity 6 against Unity 7" row of section 7.

## 6. Prototypes and measurements

The prototypes are evidence, not products: each is the smallest thing that lets a claim be run in a player. Sources,
scripts and raw results are in [`prototypes/`](prototypes/README.md).

### 6.1 What ran where

| Prototype | Carries the case of | .NET 10 | Unity 6000.0.85f2 IL2CPP | Unity 7000.0.0a23 IL2CPP | Unity 7000.0.0a23 CoreCLR |
|---|---|---|---|---|---|
| Core: `Result<T, E>`, `Error`, `Maybe<T>` ([`src/Nope.Core/`](prototypes/src/Nope.Core/)) | Guard, Railway | checks, as `netstandard2.1` C# 9 | correctness, allocation, timing, size | the same | correctness, allocation, timing |
| Unity operations on `Awaitable` ([`src/Nope.Unity/`](prototypes/src/Nope.Unity/)) | Guard (G1, G4) | – | correctness, size | the same | correctness |
| UniTask boundary: `Try`, `CancellationAsError` ([`src/Nope.UniTask/`](prototypes/src/Nope.UniTask/)) | Guard (G5) | – | correctness, size | the same | correctness |
| Analyzer NOPE001, NOPE002 ([`analyzer/`](prototypes/analyzer/)) | Guard (G2), Companion | Roslyn 4.3.1, on own and on CFE types | not loaded in an Editor | not loaded | not loaded |
| Fluent async slice, 22 methods on UniTask ([`src/Nope.Railway/`](prototypes/src/Nope.Railway/)) | Railway (R1) | – | correctness (through the size feature), allocation, timing, size | the same | allocation, timing |
| Layer over CFE 3.7.0 ([`src/Nope.Cfe/`](prototypes/src/Nope.Cfe/)) | Companion | CFE fact probes | correctness, allocation, timing, size | the same | correctness, allocation, timing |
| Split ownership (A2) | Companion A2 | compile probes only | – | – | – |

Players are macOS arm64 standalone, non-development, IL2CPP code generation `OptimizeSpeed`, C++ configuration
Release. The benchmark players use managed stripping Minimal, the IL2CPP default. UniTask is 2.5.10 on Unity 6 and
2.5.11 on Unity 7. No mobile, console or WebGL player was built (section 10).

### 6.2 Correctness

One check list runs at the start of every benchmark process: **34 checks pass and none fails on each of the three
players, in each of the nine processes** ([`results/players/`](prototypes/results/players/), block "Correctness").
The checks cover the semantics this document relies on:

- `default(Result<int, Error>)` is a failure whose kind is `Uninitialized`.
- `Try` lets `OperationCanceledException` through (own types and the Companion's `Try` on CFE types); an exception
  after a real suspension becomes a failure; `CancellationAsError` returns `Error.Canceled` without a throw reaching
  the caller.
- An early `return` from a guard inside `async UniTask` and inside `async Awaitable` disposes a `using` and runs
  `finally`; an `Awaitable<Result<int, Error>>` carries a value across a real suspension. Research B had left real
  `Awaitable` on players untested.
- `Error` records the file name and line of its creation in players whose stack traces have no file names.
- `Json.Parse`, `SaveFiles`, `Assets.Load` and `Http.GetText` return the failures of section 5 as values; a cancelled
  token is an exception, and a request cancelled in flight is aborted.
- `Maybe<GameObject>` has a value in the frame of `Destroy` and none in the next; `Maybe<IProbe>` and `Maybe<object>`
  lose the value at once after `DestroyImmediate`; the engine-free check agrees with the Unity one.
- The prototype's `Maybe<T>` and the Companion's `SerializableMaybe<T>` round-trip through `JsonUtility`.

Six lines are recorded as facts, not checks, and read the same on all three players:

| Fact | Value |
|---|---|
| CFE `default(Result<int, Error>)` | `IsSuccess = True`, `Value = 0` |
| CFE `Result.Try(() => throw new OperationCanceledException())` | returns a failure, "The operation was canceled." |
| CFE `Maybe<GameObject>` of a destroyed object | `HasValue = True`; with the Companion's `TryGetAlive`: false |
| CFE `Maybe.From(destroyed object)` | `HasValue = True` |
| `Environment.StackTrace` has file names | no |
| `Error.File`, the string the compiler embedded | the absolute path of the source file on the build machine |

### 6.3 Timing and allocation

Each cell is **median (minimum) ns per operation / bytes per operation**. An operation is one three-step pipeline
(parse, validate, compute) for the pipeline rows and one check for the others. Three processes per player, interleaved
across players; two passes inside each process; 12 samples per pass. From
[`results/players/summary.md`](prototypes/results/players/summary.md), which has the per-player files with every
column behind it.

| Row | What | Unity 6000.0 IL2CPP | Unity 7000.0 IL2CPP | Unity 7000.0 CoreCLR |
|---|---|---:|---:|---:|
| **control** | | | | |
| K0 | empty loop (negative control: 0 B) | 0.68 (0.66) / 0 B | 0.68 (0.66) / 0 B | 1.15 (1.11) / 0 B |
| K1 | new object() per operation (positive control) | 13.6 (8.62) / 32 B | 9.91 (7.19) / 32 B | 4.00 (3.77) / 24 B |
| K2 | new long[4] per operation (positive control) | 25.9 (13.5) / 80 B | 19.4 (12.6) / 80 B | 5.32 (4.97) / 56 B |
| **sync** | | | | |
| P1 | no library: bool TryX(out value, out enum) | 2.17 (2.04) / 0 B | 2.18 (2.06) / 0 B | 2.35 (2.25) / 0 B |
| P2 | no library: exceptions, nothing thrown | 1.79 (1.77) / 0 B | 1.79 (1.77) / 0 B | 2.31 (2.21) / 0 B |
| G1 | Guard: own Result<int, Error>, TryGetValue guards | 19.0 (18.2) / 0 B | 15.8 (14.9) / 0 B | 14.4 (13.7) / 0 B |
| G2 | Guard: own Result<int, enum>, TryGetValue guards | 5.27 (4.47) / 0 B | 3.08 (2.88) / 0 B | 5.25 (4.47) / 0 B |
| G3 | own Result<int, Error>, fluent Bind with static lambdas | 14.6 (13.9) / 0 B | 10.5 (9.91) / 0 B | 14.1 (13.2) / 0 B |
| C1 | Companion: CFE Result<int, NOPE.Error>, TryGetValue guards | 58.4 (55.1) / 0 B | 53.1 (50.3) / 0 B | 15.3 (14.6) / 0 B |
| C2 | CFE Result<int, enum>, TryGetValue guards | 27.4 (26.1) / 0 B | 15.3 (14.5) / 0 B | 3.70 (3.47) / 0 B |
| C3 | CFE README style: Result<int> (string error), fluent Bind | 23.4 (22.1) / 0 B | 18.3 (17.6) / 0 B | 9.40 (8.45) / 0 B |
| **sync-fail** | | | | |
| P1f | no library: bool TryX(out value, out enum) | 1.74 (1.61) / 0 B | 1.81 (1.63) / 0 B | 2.09 (1.94) / 0 B |
| P2f | no library: throw, caught by the caller of the pipeline | 10,148 (9,705) / 396 B | 3,953 (3,716) / 336 B | 2,579 (2,394) / 480 B |
| G1f | Guard: own Result<int, Error>, Error.New at the failing step | 23.9 (22.4) / 0 B | 20.7 (19.6) / 0 B | 14.2 (13.5) / 0 B |
| G2f | Guard: own Result<int, enum> | 3.70 (3.37) / 0 B | 2.48 (2.22) / 0 B | 3.01 (2.86) / 0 B |
| G3f | own Result<int, Error>, fluent Bind with static lambdas | 19.4 (18.6) / 0 B | 17.4 (16.5) / 0 B | 17.9 (16.9) / 0 B |
| C1f | Companion: CFE Result<int, NOPE.Error> | 140.1 (98.9) / 256 B | 39.5 (37.4) / 0 B | 14.4 (13.7) / 0 B |
| C2f | CFE Result<int, enum> | 82.6 (62.1) / 128 B | 39.6 (33.5) / 64 B | 3.26 (3.14) / 0 B |
| C3f | CFE README style: Result<int> (string error), fluent Bind | 20.1 (19.2) / 0 B | 16.8 (16.3) / 0 B | 9.42 (7.98) / 0 B |
| **async** | | | | |
| AP | no library: async UniTask<int>, exceptions, nothing thrown | 28.8 (27.1) / 0 B | 22.8 (21.9) / 0 B | 9.86 (9.39) / 0 B |
| AG | Guard: own Result on UniTask, await + TryGetValue guards | 119.5 (112.7) / 0 B | 108.8 (102.1) / 0 B | 56.7 (53.9) / 0 B |
| AA | Guard: own Result on Awaitable, await + TryGetValue guards | 1,094 (1,022) / 0 B | 491.9 (467.0) / 0 B | 864.0 (808.1) / 0 B |
| AR | Railway: own fluent Bind on UniTask, static lambdas | 151.9 (145.6) / 0 B | 147.2 (139.8) / 0 B | 95.1 (89.2) / 0 B |
| ARs | Railway: own fluent Bind on UniTask, state-passing (TState) | 152.6 (146.6) / 0 B | 146.0 (136.6) / 0 B | 95.3 (91.3) / 0 B |
| ARc | Railway: own fluent Bind on UniTask, capturing lambdas | 244.7 (189.6) / 324 B | 206.1 (175.1) / 324 B | 109.0 (102.8) / 152 B |
| AC | Companion: CFE Result on UniTask, await + TryGetValue guards | 213.9 (202.5) / 0 B | 146.5 (140.4) / 0 B | 60.4 (56.8) / 0 B |
| AF | CFE fluent Bind over Task<Result<T, E>>, static lambdas | 2,741 (2,472) / 731 B | 314.6 (235.0) / 731 B | 83.2 (78.5) / 560 B |
| **async-fail** | | | | |
| APf | no library: throw in step 2, caught by the caller of the pipeline | 30,308 (27,148) / 2624 B | 11,719 (11,166) / 2378 B | 7,624 (6,776) / 1192 B |
| AGf | Guard: own Result on UniTask | 105.6 (98.8) / 0 B | 92.7 (85.9) / 0 B | 47.5 (45.2) / 0 B |
| AAf | Guard: own Result on Awaitable | 821.9 (783.1) / 0 B | 371.6 (356.4) / 0 B | 643.4 (595.7) / 0 B |
| ARf | Railway: own fluent Bind on UniTask, static lambdas | 146.3 (137.7) / 0 B | 138.9 (131.4) / 0 B | 93.3 (88.5) / 0 B |
| ACf | Companion: CFE Result on UniTask | 260.1 (209.8) / 256 B | 112.7 (107.6) / 0 B | 53.0 (49.9) / 0 B |
| AFf | CFE fluent Bind over Task<Result<T, E>> | 2,378 (2,053) / 923 B | 300.3 (225.7) / 731 B | 88.8 (83.7) / 560 B |
| **async-suspended** | | | | |
| SG | Guard: own Result on UniTask | 252.8 (239.1) / 0 B | 200.0 (187.2) / 0 B | 121.0 (110.0) / 0 B |
| SR | Railway: own fluent Bind on UniTask, static lambdas | 316.1 (300.6) / 0 B | 283.6 (270.7) / 0 B | 186.5 (174.7) / 0 B |
| SC | Companion: CFE Result on UniTask | 300.6 (285.9) / 0 B | 239.3 (225.2) / 0 B | 122.4 (113.2) / 0 B |
| **maybe** | | | | |
| M1 | own Maybe<int>.TryGetValue | 0.68 (0.64) / 0 B | 0.28 (0.27) / 0 B | 0.31 (0.28) / 0 B |
| M2 | CFE Maybe<int>.HasValue | 0.29 (0.27) / 0 B | 0.29 (0.27) / 0 B | 0.28 (0.26) / 0 B |
| M3 | own Maybe<string>.TryGetValue (type test, never a Unity object) | 1.88 (1.80) / 0 B | 1.80 (1.70) / 0 B | 0.53 (0.50) / 0 B |
| M4 | own Maybe<GameObject>.TryGetValue (liveness checked) | 3.46 (3.29) / 0 B | 5.20 (4.84) / 0 B | 3.43 (3.25) / 0 B |
| M5 | own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked) | 3.47 (3.06) / 0 B | 5.17 (4.93) / 0 B | 3.71 (3.48) / 0 B |
| M6 | CFE Maybe<GameObject>.HasValue (no liveness check) | 0.28 (0.27) / 0 B | 0.29 (0.27) / 0 B | 0.31 (0.29) / 0 B |
| M7 | Companion: CFE Maybe<GameObject> + TryGetAlive helper | 3.22 (3.03) / 0 B | 4.95 (4.67) / 0 B | 1.74 (1.67) / 0 B |
| M8 | no library: go != null (Unity operator) | 1.82 (1.66) / 0 B | 3.97 (3.72) / 0 B | 1.73 (1.65) / 0 B |
| M9 | no library: (object)go != null (misses destroyed objects) | 0.23 (0.22) / 0 B | 0.23 (0.22) / 0 B | 0.32 (0.30) / 0 B |
| M10 | engine-free check on GameObject (virtual Equals(null), per-T flag) | 3.93 (3.73) / 0 B | 5.68 (5.43) / 0 B | 1.74 (1.66) / 0 B |
| M11 | engine-free check on IProbe (runtime-type cache + Equals(null)) | 27.1 (25.6) / 0 B | 12.1 (11.6) / 0 B | 6.43 (6.06) / 0 B |
| **error** | | | | |
| E1 | Error.New(code, null, kind): creation with caller file and line | 7.01 (6.70) / 0 B | 7.04 (6.76) / 0 B | 0.98 (0.93) / 0 B |
| E2 | Error.New(...).WithContext(text): one context node | 22.9 (21.6) / 48 B | 21.8 (20.9) / 48 B | 4.50 (4.27) / 32 B |

**`uptime` for this table.** The machine was not idle: the maintainer's own Unity 6000.3.30f1 editor was open during
all nine processes, and other workers shared the machine. The script waits until the 1-minute load average is below 6
and records `uptime` before and after every process:

| Player | Process | Load averages before (1, 5, 15 min) | after | Unity editors running |
|---|---:|---|---|---|
| Unity 6000.0 IL2CPP | 1 | 5.97 12.26 10.61 | 4.04 10.79 10.16 | 81049:6000.3.30f1 |
| Unity 6000.0 IL2CPP | 2 | 3.51 8.66 9.39 | 2.63 7.63 8.96 | 81049:6000.3.30f1 |
| Unity 6000.0 IL2CPP | 3 | 2.51 6.10 8.21 | 2.85 5.61 7.90 | 81049:6000.3.30f1 |
| Unity 7000.0 IL2CPP | 1 | 3.12 9.49 9.71 | 3.51 8.66 9.39 | 81049:6000.3.30f1 |
| Unity 7000.0 IL2CPP | 2 | 2.51 6.82 8.59 | 2.51 6.10 8.21 | 81049:6000.3.30f1 |
| Unity 7000.0 IL2CPP | 3 | 2.44 5.09 7.58 | 2.90 4.77 7.32 | 81049:6000.3.30f1 |
| Unity 7000.0 CoreCLR | 1 | 4.04 10.79 10.16 | 3.12 9.49 9.71 | 81049:6000.3.30f1 |
| Unity 7000.0 CoreCLR | 2 | 2.63 7.63 8.96 | 2.51 6.82 8.59 | 81049:6000.3.30f1 |
| Unity 7000.0 CoreCLR | 3 | 2.85 5.61 7.90 | 2.44 5.09 7.58 | 81049:6000.3.30f1 |

Differences below about 10 % between rows should not be read as differences. The claims of this document rest on
ratios of 1.3 and more, on allocation counts, and on orders of magnitude.

**The allocation counter is validated in every process.** K0 (an empty loop) reads 0 B; K1 (`new object()`) reads
32 B on IL2CPP and 24 B on CoreCLR; K2 (`new long[4]`) reads 80 B and 56 B. A "0 B" elsewhere in the table is evidence
only because of these three rows. On IL2CPP the probe is heap growth with the collector disabled, which has block
granularity, so small non-zero values (the 324 against 325 B of row ARc across passes) are approximate.

### 6.4 What the numbers say

1. **Values against exceptions.** A failing three-step pipeline costs 2.5–24 ns and 0 B as a value, 2.6–10 µs and
   336–480 B as a throw caught one level up, and 7.6–30 µs and 1.2–2.6 kB as a throw that crosses two
   `async UniTask` methods (rows G1f, G2f, P2f, APf). This is Research A's result again (A2.1), on this pipeline. It argues for values, not for
   any direction: CFE's values are equally not exceptions.
2. **The prototype core against CFE in the same guard style.** On IL2CPP the core is 3.1–3.4 times faster with the
   `Error` struct (rows G1, C1) and 5 times with an enum error (rows G2, C2). On CoreCLR they are equal with `Error`
   and CFE is faster with the enum (3.7 against 5.3 ns). On UniTask the gap narrows to 1.3–1.8 times on IL2CPP and
   disappears on CoreCLR (rows AG, AC), because the cost of the async machinery dominates. **Inference:** this is a
   real but modest advantage that belongs to IL2CPP, which is every mobile, console and web target on Unity 7 as well
   (**cited**: positioning 2.3).
3. **Allocation on the failure path.** The prototype core: 0 B on every row and player. CFE with a struct error: 256 B
   per failing pipeline on Unity 6 IL2CPP and 0 B on Unity 7; with a 1-byte enum: 128 B on Unity 6 IL2CPP, 64 B on
   Unity 7 IL2CPP, 0 B on CoreCLR (rows C1f, C2f, ACf). The failing pipeline builds the failure twice (once where it
   happens, once in `return error`), so this is 128 B and 64 B per construction on Unity 6. The 64 B for the enum on
   Unity 7 IL2CPP differs from the positioning report, which found 0 B for enum errors there; the enum here has a
   `byte` underlying type. The cause was **not investigated**.
4. **CFE's fluent `Task` chain is the wrong tool in Unity 6**, not in general: 2.4–2.7 µs and 731–923 B per chain on
   Unity 6 IL2CPP, 0.3 µs on Unity 7 IL2CPP, 83–89 ns on CoreCLR, and never below 560 B (rows AF, AFf). Research
   A's and the positioning report's finding that the gap comes from Unity 6's class library is confirmed.
5. **Fluent against guard, same core.** The chain is 1.3–1.7 times slower than the guard when steps complete
   synchronously and 1.3–1.5 times when one suspends, at 0 B both ways, provided the lambdas are `static` (rows AR,
   ARs, AG, SR, SG). Capturing lambdas add 152–324 B (row ARc). Synchronously, with a struct error, the fluent form is
   slightly faster than the guard on IL2CPP (rows G3, G1: 10.5–14.6 against 15.8–19.0 ns); the cause was not
   investigated. Speed does not separate Guard from Railway in either direction.
6. **The `Error` struct is not free.** A pipeline on `Result<int, Error>` (48 bytes) costs 14–19 ns against 3–5 ns
   with an enum error (rows G1, G2). In absolute terms that is 9–14 ns per three steps and three orders of magnitude
   below a throw; in a per-frame inner loop it is the difference worth documenting (decision D6).
7. **`Awaitable` is slow when it completes synchronously.** 0.5–1.1 µs per three-step pipeline against 57–120 ns on
   UniTask, both 0 B (rows AA, AG). That is 4.5–15 times here; the positioning report found 7–16 times with
   NOPE 1.x (its section 6.2, row 4). Adapters for I/O can be
   on `Awaitable` at no visible cost; a hot path should not be.
8. **The liveness check costs about as much as Unity's own null check.** 3.4–5.2 ns for `Maybe<GameObject>` against
   1.7–4.0 ns for `go != null` (rows M4, M8). Research A had left this unmeasured. The engine-free form of the check
   costs the same for a concrete type and 6–27 ns when `T` is an interface (rows M10, M11), which is the price of a
   strictly engine-free core (decision D4).

### 6.5 Code size

One feature (section 5.0) built four ways, each from its own new project, on both IL2CPP players and at two
stripping levels. The feature runs once in every player and prints the same seven lines. Sizes are exact section
sizes from `size -m GameAssembly.dylib` and the size of `global-metadata.dat`
([`results/size/summary.md`](prototypes/results/size/summary.md), **measured**).

| Unity, stripping | `plain` `GameAssembly.dylib` | Guard | Railway (22 methods) | Companion |
|---|---:|---:|---:|---:|
| 6000.0.85f2, Minimal | 46,552,326 | **+598,352** (+421,340; +24,852) | **+1,163,120** (+784,088; +44,656) | **+5,084,800** (+2,752,264; +459,268) |
| 7000.0.0a23, Minimal | 59,762,870 | **+382,336** (+304,024; +43,132) | **+714,480** (+542,184; +82,144) | **+3,298,432** (+1,977,912; +620,968) |
| 6000.0.85f2, High | 35,988,086 | **+133,056** (+94,680; +8,212) | **+299,280** (+198,348; +14,956) | **+99,872** (+72,036; +10,692) |
| 7000.0.0a23, High | 45,555,446 | **+83,104** (+69,184; +12,832) | **+199,184** (+126,176; +25,844) | **+66,528** (+53,064; +13,576) |

Each cell is the difference to `plain` in bytes: **`GameAssembly.dylib` file size** (`__TEXT.il2cpp` section, the code generated from C#; `global-metadata.dat`).

How to read it:

- Each difference includes the feature written in that style, not only the library. The `plain` build already
  contains UniTask, `UnityWebRequest` and `JsonUtility`.
- **Minimal** is Unity's default for IL2CPP and keeps every method of every referenced assembly. That is why the
  Companion carries all of CFE there, and why Railway pays for combinators it does not call.
- **High** removes what is not reached. There the order changes: the Companion build is the smallest of the three
  (plus 99,872 B on Unity 6 and 66,528 B on Unity 7 against Guard's 133,056 B and 83,104 B). The positioning report
  found the same for NOPE 1.4.1 against CFE. **The size argument for owning the core holds at the default stripping
  level only.** Part of the remaining difference is the feature, not the library: the Companion version downloads and
  loads the asset by hand, where the Guard version calls generic adapters (**inference** that this explains it).
- The Railway slice has 22 of the methods a full matrix would have. Its row is a lower bound for direction C.
- For comparison, the positioning report measured NOPE 1.4.1 at +1,980,417 B and CFE at +4,769,667 B on Unity 6
  IL2CPP at Minimal, and +275,213 B against +249,127 B at High, for a different scenario set (**cited**: positioning
  4.6).

### 6.6 Probes outside the players

| Probe | Result | File |
|---|---|---|
| Core semantics on .NET 10, built as `netstandard2.1`, C# 9, warnings as errors | all checks pass; `Error` 40 B, `Result<int, Error>` 48 B, `Result<int, enum>` 12 B, `Maybe<int>` 8 B; 0 B for 100,000 successes and 100,000 failures | [`core-checks.txt`](prototypes/results/dotnet/core-checks.txt) |
| CFE facts by reflection and execution | section 2.3 | [`cfe-probes.txt`](prototypes/results/dotnet/cfe-probes.txt) |
| Analyzer, built against Roslyn 4.3.1 for `netstandard2.0` | 5 of 5 expected diagnostics on the prototype's types, 7 of 7 on CFE's, nothing unexpected | [`analyzer.txt`](prototypes/results/dotnet/analyzer.txt) |
| Split ownership: both namespaces imported | `CS0104` on `Maybe<>` and `Result<,>`; builds when NOPE's type is written with its namespace; binds silently to NOPE inside `namespace NOPE.*` | [`name-collision.txt`](prototypes/results/dotnet/name-collision.txt) |
| Research B's three tasks in Guard style | all checks pass; task (a) allocates 328 B (ok) and 512 B (invalid), task (c) 0 B. Research B measured 232 / 416 B for the baseline, 320 / 528 B for CFE with `TryGetValue` and 1,000 / 1,360 B for CFE fluent on the same tasks | [`tasks-guard.txt`](prototypes/results/dotnet/tasks-guard.txt); **cited**: Research B, finding 1 |

The last row answers part of Research B's open input 7. On tasks that use `Task` and reference-type DTOs, Guard, CFE
in guard style and the hand-written baseline allocate about the same; the allocation that separates them is the
fluent `Task` chain. A NOPE 1.x row was **not** added.

### 6.7 What the prototypes found that the plan did not expect

1. **`Try(Func<T>)` and `Try(Func<UniTask<T>>)` cannot share a class.** A lambda that only throws fits both, and the
   call is ambiguous. The Companion prototype had to rename its async form to `TryAsync`; the own-types prototype puts
   it in a second class. This is the same family of problem as GH-23 in Research A's P22 ("overload ambiguity"), and
   it argues for distinct names for async factories in every direction.
2. **`[CallerFilePath]` embeds the build machine's absolute path** (sections 5.7 and 6.2).
3. **Inside `namespace NOPE.*`, simple names bind to NOPE's types before any `using`.** It makes a split-ownership
   package hazardous for its own authors (section 4.1) and is the reason the Companion prototype lives in a namespace
   outside `NOPE`.
4. **UniTask 2.5.10 does not compile on Unity 7000.0.0a23**; 2.5.11 does. The optional UniTask assembly needs a
   version floor per Unity era.
5. **The Railway form needed a wrapper from `Awaitable` to UniTask for every adapter call** (section 4.3). An adapter
   set on one async type and a combinator set on another do not meet; a fluent direction has to pick one type for
   both or generate everything twice.


### 6.8 Research B's open inputs, and where this document answers them

| Open input (Research B, last section) | Answer |
|---|---|
| 1. The CFE-layer test, capability by capability | Section 3 |
| 2. "Guard and analyzer kit" against "fluent railway": pain coverage and footprint | Sections 4, 6.5 and 7. Coverage is a reading of Research A, not a measurement; footprint is measured for the size feature, not against 1.x |
| 3. One `Result<T, E>` with a ready-made `Error`, or a second `Result<T>` | Kept as agreed; every prototype uses one `Result<T, E>`. Not re-examined |
| 4. `R3.Result` and `R3.Unit` | Decision D7 |
| 5. An `[ErrorUnion]` generator in 2.0 or later | Later (section 8.4); not prototyped |
| 6. Unity 6 and Unity 7 packaging; real `Awaitable<Result<T, E>>` on players | Section 5.8; `Awaitable` guards run and are measured on three players (sections 6.2, 6.3) |
| 7. A NOPE 1.4.1 row on the three prior-art tasks | Not added. A Guard row was (section 6.6) |
| 8. IL2CPP gaps: a working allocation counter; clean-`Library` sizes; CFE's fluent overhead; CFE's boxing in the implicit conversion from `T` | Done (6.3, K rows); done (6.5); measured (rows AF, AFf); **not measured** (section 10) |

## 7. Comparison

Numbers are from section 6 unless a source is named. "Pages" in the first row are sums of Research A's cluster page
counts; a page can sit in two clusters, so the sums are upper bounds and serve only to compare columns: the 122 and 85
of the first row are 120 and 84 distinct URLs in Research A's [`evidence.jsonl`](research-a/evidence.jsonl). The 20
ranked clusters sum to 284 (263 distinct URLs).

| | A. Companion (A1) | B. Guard | C. Railway | CFE alone | No library |
|---|---|---|---|---|---|
| **Pain removed** (weighted by Research A) | The kit: P06\*, P07, P10, P12, P03, P13, P14, P15, P19 (122 pages) at the source; P04, P01, P02, P20 (85) partly. Weaker than B on P01 (the helper must be called), P03 (CFE's `Try` remains) and P15 (a second type) | The same 122 + 85. Stronger on P01 for optional references (default path) and P15 (one type). P22's lessons applied (`default`, no string error, small surface) | The same as B. The fluent matrix adds no cluster | P12 (19): failures are values. Makes P03 worse by default (`Try` swallows cancellation); `Maybe` reports a destroyed object as present (P01) | None. This is the state in which the 284 were collected |
| **API obviousness** | CFE's 1,801 public methods and six result structs, plus NOPE's layer, plus a list of CFE members to avoid in Unity | One idiom in plain C#; 51 public methods in the core. Verbose: one long line per step | Two idioms (guard and chain), a verb vocabulary, and rules about lambdas for the 0 B promise | Large and well documented for .NET; string errors and `Task` chains in every example | Nothing to learn, and no convention: P19 (14 pages) |
| **Performance** (three players) | Guard pipeline 53–58 ns on IL2CPP, 15 ns on CoreCLR; failures allocate 128–256 B on Unity 6 IL2CPP; 0 B async on success | 16–19 ns on IL2CPP, 14 ns on CoreCLR; 0 B on every measured row; 3–5 ns with an enum error | As B for guards; chains 1.3–1.7 times slower than guards, 0 B only with `static` lambdas | As A in guard style; fluent `Task` chain 2.4–2.7 µs and 731–923 B on Unity 6 IL2CPP | Fastest when nothing fails (2 ns); a throw costs 2.6–30 µs and 0.3–2.6 kB |
| **Code size** (size feature, Minimal / High, Unity 6 and 7) | +5.08 / +0.10 MB (Unity 6), +3.30 / +0.07 MB (Unity 7) | +0.60 / +0.13 MB, +0.38 / +0.08 MB | +1.16 / +0.30 MB, +0.71 / +0.20 MB (22 methods only) | not built separately; A without the bridge | baseline |
| **Unity 6 and Unity 7 fit** | Same C# 9 layer on both. Depends on a `netstandard2.0` asset repackaged by a third party; CFE's costs shrink on Unity 7 | Same text on both; one optional piece of C# 14 sugar | Largest divergence: factories, dual-backend ambiguity and overload resolution differ per era | Runs on both; no Unity awareness on either | Not applicable |
| **Ecosystem coexistence** | UniTask and `Awaitable` in guard style. NOPE adds no name collisions; CFE's `Result` meets `R3.Result` | UniTask optional, `Awaitable` built in. `Result` (static class) and `Unit` collide with R3 in files that import both (D7) | As B, plus the verbs; two generated backends must not be imported together on Unity 6 | Needs the OpenUPM scoped registry; `Task`-based; three global statics with domain reload off | Not applicable |
| **Maintenance cost** | No core. Tracks CFE's API and its Unity repackaging; adapters and analyzers | Small core (3 files), adapters and analyzers. The adapters are the long tail | B plus a generator, two backends and a surface in the hundreds that can never shrink | None for NOPE | None |
| **Reason to choose it over CFE** | It *is* CFE, made safe in Unity. The reason to choose it over CFE alone is the kit | Right defaults without configuration (section 3.1), an eighth of the added code size at the default stripping level (no size advantage at High), 0 B failures on Unity 6 IL2CPP, a surface 35 times smaller, no dependency. None of these is a capability CFE lacks; `Maybe` for destroyed objects is | B's reasons, plus fluent chains on UniTask and `Awaitable` at 0 B, which CFE does not have in Unity and a third party could add | – | CFE gives values instead of exceptions; little else in Unity |

\* P06 depends on the Addressables adapter, which is not prototyped.

The first row is the important one, and it is nearly flat across A, B and C. **The kit decides how much pain is
removed; the direction decides what it costs to live with.**

## 8. Recommendation

**Build direction B, Guard.** In one paragraph: NOPE 2.0 should be the package a Unity developer installs because
`UnityWebRequest`, `JsonUtility` and asset loading fail silently and async failures vanish, and NOPE is what makes
those failures impossible to miss. `Result<T, E>`, `Error` and `Maybe<T>` are the means, kept small enough to read in
one sitting. The answer to "why not CFE" is not a feature CFE lacks; it is that this user should not need CFE's 1,801
methods, a scoped registry and a list of traps in order to get a Unity kit, and that every default in the box is the
right one for a game.

### 8.1 Reasoning

1. **It aims at the user who exists.** Section 2.1: the Unity majority uses no Result library. Guard asks that user
   to learn one line of ordinary C#. Companion asks them to adopt CFE first; Railway asks them to adopt a style that
   P22 records as a barrier.
2. **It puts the work where the pages are.** Section 2.2: adapters, analyzers, the optional and the error cover 122
   pages at the source. Nothing in Research A asks for the combinator matrix, which is where 1.x spent its code and
   where Railway would spend 2.0's.
3. **Owning the core is cheap in this direction and only in this direction.** Three files and 51 methods against a
   dependency that brings megabytes at the default stripping level (section 6.5), allocation on Unity 6 IL2CPP
   failures, a `default` that succeeds and a `Try` that swallows cancellation. In Railway the same ownership costs a
   generator and hundreds of public methods. In Companion not owning it costs the user the items of section 3.1.
4. **It is the same product on Unity 6 and Unity 7.** The guard line does not change with the language version.
5. **It keeps the other two reachable.** A generated fluent package can be added to a Guard core later without
   breaking anyone (decision D2). The analyzers can serve CFE users from the first release (decision D9). The reverse
   moves are not available: a Railway surface cannot be withdrawn after 2.0, and a Companion cannot grow a `Result`
   later without becoming A2.

### 8.2 What would change the recommendation

| If this is true | Then |
|---|---|
| The maintainer's first priority is code shared with a .NET server on CFE, or serving today's CFE users in Unity | **A1.** It is the honest product for that goal, and section 3 shows it is feasible. Not A2 |
| The maintainer wants NOPE's identity to remain "the fluent Result library for Unity", knowing that no pain cluster asks for it | **C**, scoped by a generator from the first day, UniTask first. The measurements do not forbid it: the chains are 0 B and within 1.7 times of the guard |
| A preview of Guard draws requests for async chains before requests for more adapters | Promote the fluent package from "later" to "next" (D2). This is the cheapest experiment available and should be run in any case |
| The Addressables adapter cannot be built as a value (for example because failures are only observable through a global handler) | G1 loses most of P06 (19 pages). Guard still stands, on a thinner pitch; say so in the README |
| CFE ships its own Unity package, or fixes `default`, `Try` and the constructor guard | The defaults argument of section 3.1 shrinks to `Maybe`, size and surface. Re-run section 3. Nothing suggests this today: the Unity-facing fork is third-party and frozen (**inference**) |
| Unity ships a `Result` or an optional of its own, or C# unions reach Unity | Re-run the whole question. Not in Unity 7.0 (**cited**: Research B, B4.2 row 8) |

### 8.3 What the recommendation is not

- **Not a claim that NOPE's `Result` is better than CFE's.** On CoreCLR they are equally fast. The measured
  advantages are on IL2CPP and at the default stripping level, and they are modest.
- **Not a claim of demand.** Nothing here shows that Unity developers will install Guard. It shows that Guard is the
  direction that addresses the most evidence at the least cost.
- **Not "no fluent code".** The prototype core keeps a small synchronous set (`Map`, `Bind`, `MapError`, `Ensure`,
  `Tap`, `Match`) because it is nine methods in the same file.

### 8.4 A possible scope under Guard (proposal, for D8)

| Release | Contents |
|---|---|
| 2.0 | Core (`Result<T, E>`, `Error`, `Maybe<T>`, `Unit`); `NOPE.Unity` with adapters for `UnityWebRequest`, `JsonUtility`, files, `Resources` and scene loading, `ErrorLog`, the `Maybe<T>` drawer; `NOPE.UniTask`; the Addressables adapter as an optional assembly, after a feasibility prototype, because G1's claim on P06 depends on it; analyzers for ignored results, swallowed cancellation and explicit `default(Result)` |
| 2.x | Lifetime helpers (P02); `Result.TryAsync` through C# 14 extension members; an error list for validation; a small optional assembly that converts between NOPE's and CFE's results, for teams with CFE on the server (**cited**: positioning 9.3); the fluent async package if asked for |
| Not planned | Per-SDK adapters (P08); a three-state result; a tracker window |

## 9. Decisions for the maintainer

Each has options, the evidence, and a recommendation. D1 decides the product; D2 to D10 are written for Guard and say
where they differ under another choice.

**D1. What is NOPE 2.0?**
- (a) **Guard**: a small own core, the Unity kit, no async combinator matrix. *Recommended* (section 8).
- (b) **Companion (A1)**: no own `Result` or `Maybe`; the Unity kit on top of CFE.
- (c) **Railway**: Guard plus the generated fluent matrix for UniTask and `Awaitable`.

**D2. Fluent combinators.**
- (a) A small synchronous set in the core, no async combinators in 2.0. *Recommended.*
- (b) As (a), plus an optional generated package (`NOPE.Railway.UniTask`) in 2.x if users ask.
- (c) The async matrix in 2.0 (this is D1 c).
- (d) No combinators at all, not even synchronous ones.
- Evidence: section 4.3; rows AR, AG, ARc; architecture audit A-9 and A-10.

**D3. Cancellation.** The agreed rule is "cancellation is not a failure". How is it carried?
- (a) As `OperationCanceledException`: `Try` and the adapters never catch it; `CancellationAsError()` converts it at a
  boundary the caller chooses. *Recommended*; prototyped on three players.
- (b) As a third state of `Result`. The only real moat against a CFE layer, paid for in every synchronous consumer
  (section 4.4).
- (c) As a failure value by default (`Error.Canceled`). Contradicts the agreed rule.
- Evidence: section 5.5; Research A, A3.2 item 3 and A3.3 (1.3–9.6 µs per await level when a cancellation is thrown);
  on WebGL with exceptions disabled cancellation cannot propagate as an exception at all (**cited**: Research A, P03,
  GH-08), so (a) needs the conversion at the source there.
- What (a) does and does not remove: Research A's reading of P03 was that cancellation should be "an outcome of its
  own". Under (a) the `catch … when (!(e is OperationCanceledException))` boilerplate disappears because Guard code
  has no `catch` for expected failures, not because cancellation became a value. Where a `try` remains, NOPE002 is the
  safeguard.

**D4. How engine-free is the core inside Unity?** The agreed item is "an engine-free core that can also ship to
NuGet".
- (a) One source. Compiled by Unity it sees `UNITY_5_3_OR_NEWER`, puts `[SerializeField]` on `Maybe<T>`'s private
  fields and checks liveness with `is UnityEngine.Object`; compiled for NuGet it is engine-free. One `Maybe<T>` type.
  *Recommended*; this is the prototype. It refines the agreed item: the NuGet build is engine-free, the assembly inside
  Unity references the engine.
- (b) A strictly engine-free assembly in Unity as well (`noEngineReferences`). Then `Maybe<T>` needs public fields or
  a second serializable type in `NOPE.Unity`, and liveness goes through `Equals(null)` with a runtime-type cache:
  the same cost for concrete types, 6–27 ns for interfaces (rows M10, M11), and a user type with a wrong
  `Equals(null)` can be misreported (**cited**: Research A, A3.3).
- Evidence: Research A, A2.3 and A3.3; rows M4, M5, M10, M11.

**D5. When does `Maybe<T>` look at a Unity object?**
- (a) At use: `HasValue` is false once the object is destroyed; equality follows liveness, so a `Maybe` of a destroyed
  object equals `None` and its hash changes. *Recommended*; prototyped; 3.4–5.2 ns per check.
- (b) At construction only: a stable value that reports a dead object as present one frame later.
- Evidence: Research A, A3.2 item 2; section 6.2.

**D6. The shape of `Error`.**
- Size: (a) the prototype's 40-byte struct (code, kind, message, file, line, detail), which makes a guard pipeline 3
  to 5 times slower than an enum error and still nanoseconds; (b) a slimmer struct (code, kind, site) with the message
  behind the detail reference; (c) keep (a) and document enum errors for hot paths. *Recommended: (c)*, and measure
  (b) before 2.0.
- Creation site: (a) `[CallerFilePath]` as in the prototype, which embeds the build machine's absolute path in the
  player (**measured**), with `-pathmap` documented (**cited**: Research B, B4.2 row 10); (b) the file path in the
  Editor and development builds only, member name and line in release builds (**not verified** that one source can do
  this); (c) never the path. *Recommended: (b) if a prototype confirms it, otherwise (a) with the warning in the
  README.*

**D7. Names next to R3.** `R3.Result` and `R3.Unit` exist; the generic `Result<T, E>` does not collide.
- (a) Keep the static class `Result` and the type `Unit`; document one alias line for files that import both; add a
  compile-only coexistence test. *Recommended*: R3 has about 4 % of UniTask's OpenUPM downloads (section 2.1), and
  Guard code names `Result.` rarely because of the implicit conversions. **Inference.**
- (b) Rename the factory holder and the unit type to names R3 does not use.
- Evidence: architecture audit, E-1.

**D8. Adapters: which, and on which async type?**
- Async type: (a) `Awaitable` in `NOPE.Unity` (no dependency) plus UniTask forms in `NOPE.UniTask`. *Recommended.*
  (b) UniTask only: one async type and a dependency on the most-used package in the ecosystem. (c) `Awaitable` only.
- Scope: the list of section 8.4, or a shorter one. Every adapter is a maintenance promise.
- Evidence: rows AA, AG (an `Awaitable` that completes synchronously is 4–15 times slower than UniTask, which does not
  matter for I/O); Research A, P06, P07, P10.

**D9. Whom do the analyzers serve?**
- (a) NOPE's types and CFE's. *Recommended*: the prototype does it by metadata name at no cost, and it gives CFE users
  in Unity a reason to install NOPE's analyzers without a migration.
- (b) NOPE's types only.
- Evidence: [`analyzer.txt`](prototypes/results/dotnet/analyzer.txt).

**D10. The 1.x users.** No compatibility in 2.0 was agreed. What do they get?
- (a) A migration guide and 1.x fixes for a stated period. *Recommended.*
- (b) Also a legacy package with the 1.x combinators over the 2.0 core. It is the Railway surface by another name and
  should be decided with D2.
- (c) 1.x frozen at 1.5.x from the day 2.0 ships.

## 10. Not measured, and open

**Not prototyped.**

- The Addressables, AssetBundle and scene-loading adapters. Most of P06 is about them; the prototype covers
  `Resources` only.
- Lifetime helpers for P02 (22 pages). Research A measured the traps (A2.4); no helper was written.
- The Inspector drawer for `Maybe<T>`, and `Maybe<T>` through the asset serializer and a domain reload. Research A
  measured the field layout rule (A2.3); here only `JsonUtility` in players.
- The analyzers inside a Unity Editor. Research A measured that an analyzer DLL next to an asmdef reaches every
  referencing assembly on 6000.0 and 7000.0 (A2.5); the prototype analyzer ran against Roslyn 4.3.1 on .NET only.
- Further analyzer rules: explicit `default(Result)`, unchecked `Value`, capturing lambdas, CFE's `Result.Try` and
  `Maybe.From` on Unity objects.
- A fluent layer over CFE's types on UniTask (F13). Its feasibility is cited, not shown.
- An accumulating error list for validation; the `[ErrorUnion]` generator of Research B (open input 5). Proposed for
  later than 2.0.
- Every C# 14 sketch in section 5.8.

**Not measured.**

- Any mobile, console or WebGL player. All players are macOS arm64.
- IL2CPP "Faster (smaller) builds" (full generic sharing) with the 40-byte `Error`. Research B's 26–39 times is for a
  small struct error.
- NOPE 1.5.0 on the same rows and the same size feature. The comparison with 1.x rests on the positioning report and
  the architecture audit.
- CFE's implicit conversion from `T` with a reference-type `E` on IL2CPP (24 B on .NET 10, Research B open input 8).
  The benchmark rows build successes with `Result.Success`, the best case for CFE.
- The `[HideInCallstack]` double-click (Research A, A2.6) was not rerun.
- Whether `[OverloadResolutionPriority]` resolves the dual-backend ambiguity on Unity 7.
- Burst and job code: no direction was tested there.

**Discrepancies with earlier reports, not resolved.**

- CFE with a 1-byte enum error allocates 64 B per failing pipeline on Unity 7 IL2CPP here; the positioning report
  found 0 B for enum errors on that player.
- `Result.Failure<int, PlainStruct>` allocates 0 B on .NET 10 here (CFE's `net8.0` asset); the positioning report
  measured 113 B on .NET 9 and Unity 7 CoreCLR for a struct error without `IEquatable<T>`. Different runtime, and
  possibly a different asset.

**Open by nature.**

- Demand. Section 2.1 measures what is installed, not what would be.
- The grouping of clusters in section 2.2 and every "pages" sum are this document's reading of Research A.

## 11. Files

| Path | What |
|---|---|
| [`prototypes/README.md`](prototypes/README.md) | layout, how to reproduce, method notes |
| [`prototypes/src/`](prototypes/src/) | the prototype libraries: `Nope.Core`, `Nope.Unity`, `Nope.UniTask`, `Nope.Railway`, `Nope.Cfe` |
| [`prototypes/analyzer/`](prototypes/analyzer/) | NOPE001, NOPE002 and the runner that checks them |
| [`prototypes/dotnet/`](prototypes/dotnet/) | core checks, CFE probes, name-collision probes, Research B's tasks in Guard style |
| [`prototypes/unity/`](prototypes/unity/) | `build.sh`, `run.sh`, benchmark rows, correctness checks, the size feature in four styles |
| [`prototypes/results/players/`](prototypes/results/players/) | per-player reports and [`summary.md`](prototypes/results/players/summary.md); raw passes under `raw/` |
| [`prototypes/results/size/`](prototypes/results/size/) | [`summary.md`](prototypes/results/size/summary.md) and the output of each size player |
| [`prototypes/results/builds/`](prototypes/results/builds/) | build report, `size -m` output and `uptime` of every player build |
| [`prototypes/results/dotnet/`](prototypes/results/dotnet/) | outputs of the .NET-side probes |
| [`prototypes/results/adoption/`](prototypes/results/adoption/) | OpenUPM download counts and the script that fetched them |
