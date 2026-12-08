# 8. Roadmap

An opinionated path from 1.4.1 to a library that holds up next to UniTask and R3: measured on every runtime,
predictable in what it allocates, and small enough to maintain.

Versioning follows the release policy in #44: **patch** = fixes, **minor** = additive and non-breaking (including
performance), **major** = approved breaking changes, previewed as `X.Y.Z-preview.N`. Every issue names its target
version. Nothing here bumps a version; only release pull requests do.

## 8.1 Principles

1. **Tests before speed.** The performance work rewrites the inside of almost every method. It starts after the
   behavior contract and the cross-runtime tests from #52 and #43 can catch a mistake.
2. **Gates before claims.** The benchmark and allocation gates (#97) land before the changes they
   measure, so each change arrives with numbers from all runtimes.
3. **Generator before new async surface.** Async `TState` overloads and any further async API wait for
   #101.
4. **Non-breaking first.** Everything in 1.5 and 1.6 is additive. Breaking changes are collected, approved one by
   one, and shipped together in 2.0 with previews.
5. **Fewer, better features.** See the drop list in [6. Feature candidates](06-feature-candidates.md).

## 8.2 Milestones

### 1.4.2 (patch): fixes already filed

| Item | Issue |
|---|---|
| Package compiles with `NOPE_UNITASK` and `NOPE_AWAITABLE` together | #46 |
| `ArgumentNullException.ParamName` in async `Maybe` collection overloads | #51 |
| Tests and sample compile under `NOPE_AWAITABLE` | #55 |
| Unobserved exceptions in async tests | #54 |
| Synchronous `Choose` validates its arguments at the call | #61 |
| `Or(…, task)` and async `Combine` observe the tasks they do not await (option 1 of that issue: no result or timing changes) | #60 |

These come from #42, #43 and #52. They are listed here because 1.5 builds on them.

### 1.5.0 (minor): non-breaking performance and infrastructure

Goal: the same API, measurably faster on Mono and IL2CPP, with the gates that keep it that way.

| Item | Issue | Depends on |
|---|---|---|
| Regression benchmark suite and gates | #97 | #42, #43 |
| IL2CPP size budget and stripped-player matrix | #83 | #43 |
| Core hot path: direct field access, throw helpers, inlining, field order | #98 | #52, #97 |
| `MapSafe`/`BindSafe` without closures | #99 | #52 |
| `Combine(params)` without LINQ | #100 | #52 |
| UniTask synchronous fast paths | #82 | #52, #101 |
| Generate the async overload families | #101 | #42 (public API gate) |
| State-passing overloads: synchronous methods and async-source shapes | #81 | #98; #101 for the async shapes |
| Parity operators (`TapError`, `Check`, ...) and lazy error factories | #91 | #101 for the async shapes |
| `ToString`, `DebuggerDisplay`, `Deconstruct`, error in exception messages | #90 | – |
| `Unit` as a `readonly struct` with `IEquatable<Unit>` | #102 | – |
| Collection helpers and fast paths | #103 | – |
| UniTask auto-detection through `versionDefines` | #104 | #101 (opt-out symbol) |
| README: qualified claims, build-setting notes, `default(Result)`, aliases | #92 | measurements from the items above |
| Published comparison, migration guide, Burst note (from #45) | #86, #87, #93 | #97 |

Exit criteria, on the scenario set of [7. Benchmark methodology](07-benchmark-methodology.md):

- Mono player and IL2CPP *Faster runtime*: S1–S3 and S6 (tuple) at least 1.5× faster than 1.4.1; S5 and A4 at
  least 5×; A1 at least 1.5×.
- CoreCLR: no scenario slower than 1.4.1 beyond the gate in either mode.
- 0 B per pipeline in S1–S3, S4 (`TState`), S5, S7, A1 and A4 on CoreCLR and on Unity's Mono.
- Public API diff against 1.4.1 contains additions only.
- IL2CPP package footprint at the default stripping level is measured and stated in the release notes. 1.4.1
  is 628 KB with the UniTask overloads. The fast path adds one non-`async` entry method per UniTask
  overload, about 85 KB if each costs what today's entry methods do. Growth beyond 25% needs a written
  justification.

### 1.6.0 (minor): integrations, analyzers, async state

Goal: NOPE is pleasant next to the Cysharp stack and catches its own misuse.

| Item | Issue | Depends on |
|---|---|---|
| State-passing overloads for the async-delegate shapes (carry `CancellationToken`) | #105 | #101, #81 |
| Opt-in cancellation propagation, `SuppressCancellationThrow` bridge | #106 | – |
| Analyzers: must-use result first, then the others | #84 | #42 (solution) |
| R3 adapter assembly; VContainer and MessagePipe as samples only | #88 | #43 (tests with R3 installed) |
| `NOPE.Unity`: destroyed-object-aware conversion to `Maybe`, serializable optional | #85 | – |
| Nullable reference annotations | #107 | – |
| Importable samples (`Samples~`): basics, UniTask, and the home for the samples of #87 and #88 | #108 | – |
| Coexistence smoke test (NOPE + UniTask + R3 + VContainer + MessagePipe) | #109 | #43 |

Exit criteria:

- A project with all four libraries installed compiles the smoke test with no alias beyond the two documented
  ones.
- The R3 adapter's operators allocate nothing per item.
- Analyzer rule NOPE001 has no false positives on the repository's own samples and tests.

### 2.0.0 (major): approved breaking changes only

Each item needs maintainer approval before any work starts. Each issue states the problem, the user impact, the
migration path, the non-breaking alternative and a recommendation.

| Item | Issue | Recommendation | Non-breaking alternative shipped earlier |
|---|---|---|---|
| `OperationCanceledException` propagates by default from `Of` and `*Safe` | #59 | Approve | #106 (1.6) |
| `Maybe<T>.From` treats destroyed Unity objects as `None` | #110 | Approve | #85 (1.6) |
| One namespace `NOPE`; `Result` becomes a static class | #111 | Approve, with a migration script | Aliases (documented in 1.5) |
| `Awaitable` overloads move to their own assembly and namespace; core becomes `noEngineReferences` | #112 | Approve | Manual `NOPE_AWAITABLE` (today) |
| UniTask `OrElse` with a synchronous receiver returns a faulted task instead of throwing | #58 | Approve option 1 there, written as a non-`async` entry method ([2.3](02-async-architecture.md#23-related-issues-from-the-test-audit)) | – |
| UniTask flavor: `MapSafe`/`BindSafe` hand the thrown cancellation instance to the handler | #78 | Moot if the first row is approved (the handler is then not called for cancellation); otherwise decide there | #99 keeps today's behavior |
| Other quirks pinned by the behavior contract (`Maybe.Map` and `null`, parameter names, generic parameter order, `Finally`) | #62 | Decide item by item; each approved item becomes its own issue | Items 6 and 7: #90; item 12: #102 (1.5) |
| NuGet / .NET distribution of the core | #113 | After the two layout decisions above | – |

Process: `2.0.0-preview.N` releases carry the approved items as they land. A migration guide is part of the
definition of done for each one. 1.x receives fixes for at least one minor cycle after 2.0.0.

## Differentiation track

#45 asked for the measurable reasons to choose NOPE over CSharpFunctionalExtensions once Unity 7 runs on
CoreCLR. Its answer is [`positioning.md`](positioning.md), and its items are filed as #81 to #93. This track
links the two reports: where they overlap, what this audit adds, and where they differ. **The priorities here
are not final**; the coordinator reconciles both reports.

### Where the two reports overlap

The positioning issues were filed while this audit was running. Where one covered an item of this audit, no
second issue was filed; the audit's evidence, design and acceptance criteria are a comment on the existing one.

| Issue (from #45) | Target | This audit's finding | What the audit's comment adds |
|---|---|---|---|
| #81 State-passing overloads | 1.5.0 | [P-4](01-runtime-performance.md#p-4-captured-state-allocates-on-every-call), [F-1](06-feature-candidates.md#f-1-state-passing-tstate-overloads) | A second measurement (3.9× on Mono, 6.3× on IL2CPP, 5× in a Unity 7 player); the parameter-order question; the code-size cost of the async shapes |
| #82 Synchronous fast path | 1.5.0 | [A-1](02-async-architecture.md#a-1-a-completed-source-still-pays-for-a-state-machine) | The entry/core shape and its five rules; the pending case in two CoreCLR modes; why `Awaitable` cannot have one |
| #83 Size budget, stripped players | before 1.5.0 | [A-10](02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp), [B-7](07-benchmark-methodology.md#b-7-code-size-is-measured) | The package footprint as a second figure; section against file size |
| #84 Analyzers | 1.6.0 | [F-4, F-12](06-feature-candidates.md#f-4-and-f-12-analyzers) | Three more rules; ship the must-use rule first |
| #85 `NOPE.Unity` | 1.6.0 | [U-1](05-unity-semantics.md#u-1-maybetfrom-and-destroyed-unity-objects) | The Editor differs from players for a missing component; the breaking option needs no engine reference |
| #86 Published comparison | with 1.5.0 | [7. Benchmark methodology](07-benchmark-methodology.md) | Two CoreCLR modes; a check for unoptimized player builds; the calibration loop |
| #88 Adapters | 1.6.0 | [E-5 to E-7](04-ecosystem-coexistence.md#e-5-r3), [K-3](03-packaging-and-assemblies.md#k-3-integration-assemblies) | The asmdef pattern, verified; the R3 surface; the measured collisions |
| #90 `ToString`, `Deconstruct` | 1.5.0 | [U-3](05-unity-semantics.md#u-3-tostring-and-the-debugger), [F-8](06-feature-candidates.md#f-8-deconstruct) | The text already differs between runtimes; the exception message; the three-element `Deconstruct` |
| #91 Parity operators | 1.5.0 | [F-3](06-feature-candidates.md#f-3-lazy-error-factories) | Error factories for `ToResult` and `SuccessIf`; what "all shapes" costs |
| #92 README | next release | [P-9](01-runtime-performance.md#p-9-il2cpp-faster-smaller-builds-costs-an-order-of-magnitude), [P-13](01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default), [U-2](05-unity-semantics.md#u-2-defaultresultt-e-is-a-failure-with-a-default-error), [E-1](04-ecosystem-coexistence.md#e-1-unit-and-result-collide-with-r3) | Build-setting notes, code size by stripping level, semantics notes, R3 aliases |

#87 (migration guide), #89 (C# 15 unions) and #93 (Burst) have no counterpart in this audit and no conflict
with it.

### What this audit adds to the positioning question

| Evidence from this audit | Relevance |
|---|---|
| The same pipeline costs about 4 ns on CoreCLR, 15 ns on IL2CPP and 49 ns on Mono, and the gap is in library-shaped code ([1.1](01-runtime-performance.md#11-the-short-version)) | The positioning document says the product is the IL2CPP and Mono player numbers. The hot-path work (#98) is what moves them: 1.6–2.9×, with no API change, and it is not on the positioning list because it is invisible to users. |
| In a Unity 7 CoreCLR player the current code costs 4–6 ns per pipeline and the prototype 2–3 ns; the gain only shows when call sites are mixed ([P-1](01-runtime-performance.md#p-1-accessors-and-factories-are-called-out-of-line)) | Library shape still matters on CoreCLR, but the absolute cost is small. A head-to-head has to be run with mixed call sites (#86). |
| In the audit's capturing scenario the Unity 7 player allocates as much as .NET 9 (160 B per pipeline) and is 5.03× slower than the state-passing form ([P-4](01-runtime-performance.md#p-4-captured-state-allocates-on-every-call)) | The positioning document saw 32 B and no time difference in its purchase scenario on Unity 7. .NET 10 removes some closures, not closures in general; #81 is worth doing for CoreCLR too. |
| `MapSafe`/`BindSafe` allocate on every call and are 3–15× slower than they need to be (#99) | The "zero-allocation" claim of #92 has this exception until it is fixed; the fix is internal. |
| Unity 7000.0.0a23 builds players with unoptimized C# unless the Editor is in Release mode ([P-13](01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default)) | Found by both reports independently. Any comparison on Unity 7 has to control it; it changes results by an order of magnitude. |

### Where the two reports differ

These are for the coordinator and the maintainer to settle. None blocks 1.5.0.

| Topic | Positioning | This audit | Where it is decided |
|---|---|---|---|
| Parameter order of state-passing overloads | `(func, state)`, as in CFE's `TContext` overloads | State first, as in R3: IDE completion inside the lambda, and the lambda stays last | #81 |
| `Maybe<T>.From` and destroyed objects | Solve it in `NOPE.Unity` and stop there; changing `From` would need a type test per call and an engine reference | The helper first, then change `From` in 2.0: it needs neither (one static read per `T`, `Equals(null)`), and only it covers interface-typed holders | #110 (needs approval) |
| What the size gate measures | The file size of a reference scenario, 10% budget | The same, plus the package footprint with nothing called, measured on the code section: unused async overloads grow every default-stripped build and no scenario sees them | #83 |
| Scope of #81 in 1.5.0 | Synchronous methods and async-source shapes, both backends | Synchronous methods in 1.5.0; async shapes once they can be generated (#101), because each costs about 4.7 KB in every build | #81, #101 |
| Role of the CoreCLR benchmark | A tripwire; player numbers are the product | The same, with one addition: it is the only gate cheap enough for every pull request, so it blocks, with a stated way past it when Mono and IL2CPP win ([7.3](07-benchmark-methodology.md#73-what-counts-as-a-regression)) | #97 |

### Items this audit had parked for #45

| Candidate | Outcome |
|---|---|
| Built-in error type, `Result<T>` ([F-17](06-feature-candidates.md#62-ranking)) | Skipped by the parity policy (one result type). Agrees with the audit's rule against a second axis. |
| `Result.Of(Action)` and other parity features ([F-13](06-feature-candidates.md#62-ranking)) | The parity list is #91. `Result.Of(Action)` is not on it; add on request. |
| `ValueTask`/`Task` backend ([F-18](06-feature-candidates.md#62-ranking)) | Skipped by the parity policy. |
| Struct-functor API, Burst-compatible operators ([F-19, F-21](06-feature-candidates.md#62-ranking)) | Rejected by measurement in the positioning document: no faster than a cached delegate on Mono and IL2CPP. Type-level Burst compatibility is documented and tested (#93). |
| Serializable optional for the Inspector ([F-21](06-feature-candidates.md#62-ranking)) | Part of #85. |
| NuGet distribution (#113) | Stays after the 2.0 layout. Under the Unity 7 NuGet policy described in the positioning document, it could only be the engine-free core. |
| Head-to-head benchmarks against other libraries | #86, under the rules of [7. Benchmark methodology](07-benchmark-methodology.md). |

## 8.3 Dropped

| Idea | Reason |
|---|---|
| LINQ query syntax for `Result` | Allocates by construction; 22 overloads ([F-16](06-feature-candidates.md#f-16-linq-query-syntax-for-result-dropped)) |
| VContainer integration assembly | One-line helpers; sample instead ([E-7](04-ecosystem-coexistence.md#e-7-vcontainer)) |
| `in` parameters | Breaking; nothing left to gain after inlining ([P-10](01-runtime-performance.md#p-10-struct-copies-and-in-parameters)) |
| `Awaitable` fast paths | Not possible without allocation ([A-4](02-async-architecture.md#a-4-awaitable-cannot-have-an-allocation-free-fast-path)) |
| A second result type (`Result<T>`), a `ValueTask`/`Task` backend | Each multiplies the whole surface ([6.1](06-feature-candidates.md#61-the-cost-of-one-more-method)); the positioning document skips both |
| `CancellationToken` parameter on every overload | Covered by async `TState` ([A-6](02-async-architecture.md#a-6-cancellationtoken-flow)) |
| Global settings | Static state ([U-4](05-unity-semantics.md#u-4-domain-reload-disabled)) |
| Auto-defining `NOPE_AWAITABLE` | Breaks UniTask users' `async` lambdas ([K-2](03-packaging-and-assemblies.md#k-2-awaitable-stays-opt-in-in-1x)) |

## 8.4 Risks

| Risk | Mitigation |
|---|---|
| A fast path changes exception or cancellation timing | Sync ≡ async equivalence tests over completed, pending, faulted and canceled sources (#52) before #82 merges. |
| New overloads grow every default-stripped IL2CPP build, used or not (4.7 KB per UniTask overload, [A-10](02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)) | Package-footprint figure in #97; the cost model in [6.1](06-feature-candidates.md#61-the-cost-of-one-more-method); async `TState` overloads on the hot verbs only. |
| `AggressiveInlining` grows IL2CPP binaries | Measured at 2,124 bytes for the scenario set. Inlining stays limited to the list in [P-3](01-runtime-performance.md#p-3-aggressiveinlining-on-the-small-combinators). |
| Generated code drifts from the template | CI regenerates and fails on a diff (#101). |
| UniTask auto-detection changes overload binding, and adds code, for projects that had UniTask installed but not enabled in NOPE | Opt-out symbol and a release note ([K-1](03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)). |
| 2.0 scope creep | Only items with `needs-approval` resolved go in. Everything else waits for 2.1. |
