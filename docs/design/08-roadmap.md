# 8. Roadmap

An opinionated path from 1.4.1 to a library that holds up next to UniTask and R3: measured on every runtime,
predictable in what it allocates, and small enough to maintain.

Versioning follows the release policy in #44: **patch** = fixes, **minor** = additive and non-breaking (including
performance), **major** = the 2.0 redesign, previewed as `X.Y.Z-preview.N`. Every issue names its target
version. Nothing here bumps a version; only release pull requests do.

## 8.1 Principles

1. **Tests before speed.** The performance work rewrites the inside of almost every method. It starts after the
   behavior contract and the cross-runtime tests from #52 and #43 can catch a mistake.
2. **Gates before claims.** The benchmark and allocation gates (#97) land before the changes they
   measure, so each change arrives with numbers from all runtimes.
3. **Generator before new async surface.** Async `TState` overloads and any further async API wait for
   #101.
4. **Non-breaking first.** Everything in 1.5 and 1.6 is additive. 2.0 is a redesign from zero with no
   compatibility constraint (the maintainer's decision); the breaking proposals collected here are inputs to that
   design, labeled `2.0-design`, not a list of changes to approve one by one.
5. **Fewer, better features.** See the drop list in [6. Feature candidates](06-feature-candidates.md).

## 8.2 Milestones

### 1.4.2 (patch): fixes already filed

#46, #51 and #61 were released in 1.5.0 (2026-12-08), a minor release because it also carries two `Changed`
entries (#47, #50); there is no 1.4.2. #54 and #55 were fixed in the tests and the sample by #124, which are not part
of the package, and #60 is still open. The milestones below keep the numbers they were planned with.

| Item | Issue |
|---|---|
| Package compiles with `NOPE_UNITASK` and `NOPE_AWAITABLE` together (merged: #116) | #46 |
| `ArgumentNullException.ParamName` in async `Maybe` collection overloads (merged: #118) | #51 |
| Tests and sample compile under `NOPE_AWAITABLE` | #55 |
| Unobserved exceptions in async tests | #54 |
| Synchronous `Choose` validates its arguments at the call (merged: #118) | #61 |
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
| `Combine(params)` and `CombineValues(params)` without LINQ (only `CombineValues` uses it today) | #100 | #52 |
| UniTask synchronous fast paths | #82 | #52, #101 |
| Generate the async overload families | #101 | #42 (public API gate) |
| State-passing overloads: synchronous methods. The async-source shapes move to 1.6.0 unless the size budget below is raised for them | #81 | #98 |
| Parity operators (`TapError`, `Check`, ...) and lazy error factories | #91 | #101 for the async shapes |
| `ToString`, `DebuggerDisplay`, `Deconstruct`, error in exception messages | #90 | – |
| `Unit` as a `readonly struct` with `IEquatable<Unit>` | #102 | – |
| Collection helpers and fast paths | #103 | – |
| UniTask detection: decide between staying opt-in (recommended) and detection that never acts where `NOPE_AWAITABLE` is defined ([K-1](03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)) | #104 | #101 if detection is chosen |
| README: qualified claims, build-setting notes (scripting defines are per build target), `default(Result)`, aliases | #92 | measurements from the items above |
| Published comparison, migration guide, Burst note (from #45) | #86, #87, #93 | #97 |

Exit criteria, on the scenario set of [7. Benchmark methodology](07-benchmark-methodology.md):

- Mono player and IL2CPP *Faster runtime* (*Release*): S1–S3 and S6 (tuple) at least 1.5× faster than 1.4.1; S5
  and A4 at least 5×; A1 at least 1.5×. IL2CPP *Master* is measured before release (`#98` still wins 1.6–2.1×
  there; `A1` measured 1.47×; `AggressiveInlining` is kept only where it does not regress *Master* or the
  Mono vs *Master* trade is recorded).
- CoreCLR: no scenario slower than 1.4.1 beyond the gate in either mode, except a declared worst case within
  its recorded bound ([7.3](07-benchmark-methodology.md#73-what-counts-as-a-regression)). For 1.5.0 that is A2
  for #82: at most 15% slower than 1.4.1 on the CoreCLR configurations and at most 10% on Mono and IL2CPP.
- 0 B per pipeline in S1–S3, S4 (`TState`), S5, S7, A1 and A4 on CoreCLR and on Unity's Mono.
- Public API diff against 1.4.1 contains additions only.
- IL2CPP package footprint at the default stripping level is measured and stated in the release notes. 1.4.1
  is 628 KB with the UniTask overloads. Growth beyond 25% (157 KB) needs a written justification. Estimates
  from the cost model in [6.1](06-feature-candidates.md#61-the-cost-of-one-more-method) (4.7 KB per UniTask
  overload, 0.7 KB per fast-path entry method, 0.9 KB per synchronous method):

  | Item | What it adds | Estimate |
  |---|---|---:|
  | #82 | One non-`async` entry method per UniTask overload (121) | about 85 KB |
  | #91 | `TapError` and `Check` in all shapes, `Ensure` with an error factory on an async source: about 7 UniTask overloads with their entries, plus the synchronous methods | about 45 KB |
  | #81, #90, #102, #103 | Synchronous methods only | about 20 KB |
  | **1.5.0 as listed** | | **about 150 KB (+24%)** |
  | #81 async-source shapes, if they stay in 1.5.0 | 11 to 15 UniTask overloads with their entries | 60–80 KB more: **+33–37%** |

  So the async-source shapes of #81 fit in 1.5.0 only with a written justification for about +35%; otherwise
  they ship in 1.6.0 with #105. The estimates are replaced by the measurement of #83 as each item lands.

### 1.6.0 (minor): integrations, analyzers, async state

Goal: NOPE is pleasant next to the Cysharp stack and catches its own misuse.

| Item | Issue | Depends on |
|---|---|---|
| State-passing overloads for the async-source shapes, unless they fit in 1.5.0 (see its size budget) | #81 | #101 |
| State-passing overloads for the async-delegate shapes (carry `CancellationToken`) | #105 | #101, #81, #82 |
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
- IL2CPP package footprint at *Minimal* stripping is measured via #83 and stated in the release notes. On top of
  1.5.0's estimated ~778 KB (with the UniTask overloads), 1.6.0 sets a recorded **35% budget** (~272 KB, an
  explicit exception to #83's 10% default per minor release because 1.6.0 carries the remaining async surface;
  growth beyond 35% requires written justification or trimming #105's verb list):

  | Item | What it adds (UniTask build) | Estimate |
  |---|---|---:|
  | #106 | 4 verbs × 3 async shapes (12 UniTask overloads with fast-path entries; `Awaitable` builds add ~44 KB) | about 65 KB |
  | #105 | Async-delegate `TState` overloads (~22 UniTask overloads on hot verbs) | about 100 KB |
  | #81 async-source shapes (if deferred from 1.5.0) | 11 to 15 UniTask overloads with entries | 60–80 KB |
  | **1.6.0 as listed** | | **225–245 KB (+29–32%)** |

  If #81's async-source shapes already shipped in 1.5.0, 1.6.0 adds about 165 KB (~+21% over 1.5.0). `NOPE.R3`
  and `NOPE.Unity` live in separate assemblies and add 0 B when unused ([K-3](03-packaging-and-assemblies.md#k-3-integration-assemblies)).
  Estimates are replaced by #83's measurements as each item lands.

### 2.0.0 (major): redesign from zero

The maintainer has decided that 2.0 is a redesign from zero with no compatibility constraint. The breaking
proposals of this audit and of the test audit are therefore not changes to approve one by one against 1.x; they
are inputs to that design, labeled `2.0-design`. Each issue states a problem in 1.x, what the audit would do about
it, and what it measured. The 2.0 design decides which of them it takes and in what form.

| Input | Issue | The audit's position | Earlier, in 1.x |
|---|---|---|---|
| `OperationCanceledException` propagates by default from `Of` and `*Safe` | #59 | Propagate by default | Opt-in policy, #106 (1.6) |
| `Maybe<T>.From` treats destroyed Unity objects as `None` | #110 | Do it, if the IL2CPP cost of the per-`T` check is shown to be nil for value types ([U-1](05-unity-semantics.md#u-1-maybetfrom-and-destroyed-unity-objects)) | #85 (1.6) |
| One namespace `NOPE`; `Result` becomes a static class; assembly name `NOPE.Runtime` kept | #111 | Do it | Aliases (documented in 1.5) |
| `Awaitable` overloads in `NOPE.Awaitable` (namespace `NOPE.Awaitables`, `AwaitableResult`); core `noEngineReferences: true`; UniTask extensions stay in `NOPE.Runtime` under namespace `NOPE.UniTasks` (Option 1: removes `CS0121` in `Awaitable` files while keeping `Result.Of` spelling) | #112 | Do it (Option 1) | Manual `NOPE_AWAITABLE` (today) |
| UniTask detection without a define | #104 | Detect in 2.0 under #112's `NOPE.UniTasks` namespace (so `Awaitable` files do not import UniTask extensions); stay opt-in in 1.x ([K-1](03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)) | Opt-in define (1.x) |
| UniTask `OrElse` with a synchronous receiver returns a faulted task instead of throwing | #58 | Option 1 there, written as a non-`async` entry method ([2.3](02-async-architecture.md#23-related-issues-from-the-test-audit)) | – |
| UniTask flavor: `MapSafe`/`BindSafe` hand the thrown cancellation instance to the handler | #78 | Moot if cancellation propagates (#59) | #99 keeps today's behavior |
| Other quirks pinned by the behavior contract (`Maybe.Map` and `null`, parameter names, generic parameter order, `Finally`) | #62 | Item by item | Items 6 and 7: #90; item 12: #102 (1.5) |
| NuGet / .NET distribution of the core | #113 | After the assembly layout | – |

The Antigravity review of this audit took the same positions on #111 and #112 (prior to the Option 1 namespace
split for UniTask extensions found by the Claude Opus review), and both reviews asked that #110 wait for
feedback on #85 in 1.6 and for a check of the generated IL2CPP code of `Maybe<int>.From`; the condition in the
#110 row is that check.

Process: `2.0.0-preview.N` releases. Because 2.0 does not keep compatibility, a migration guide from 1.x is part
of the 2.0.0 release, and 1.x receives fixes for at least one minor cycle after 2.0.0.

## Differentiation track

#45 asked for the measurable reasons to choose NOPE over CSharpFunctionalExtensions once Unity 7 runs on
CoreCLR. Its answer is `positioning.md` (landing in PR #94), and its items are filed as #81 to #93. This track
links the two reports: where they overlap, what this audit adds, and where they differ. **The priorities here
are not final**; the coordinator reconciles both reports.

The positioning document is under review in its own pull request (#94), and this track does not treat its claims
as established. Two of them did not hold in that review: the Fable review measured the async gap between NOPE and
CFE on Unity 7000.0.0a23 IL2CPP at 2.6× against CFE's `Task` API and 1.5× against its `ValueTask` API, not
25×, and found that a UPM package can depend on CFE in Unity 7. Where a row below cites the positioning document,
it reports what that document says. Nothing in 1.5 or 1.6 depends on a positioning claim; each item stands on
this audit's own measurements.

### Where the two reports overlap

The positioning issues were filed while this audit was running. Where one covered an item of this audit, no
second issue was filed; the audit's evidence, design and acceptance criteria are a comment on the existing one.

| Issue (from #45) | Target | This audit's finding | What the audit's comment adds |
|---|---|---|---|
| #81 State-passing overloads | 1.5.0 (synchronous); async-source shapes per the 1.5.0 size budget | [P-4](01-runtime-performance.md#p-4-captured-state-allocates-on-every-call), [F-1](06-feature-candidates.md#f-1-state-passing-tstate-overloads) | A second measurement (3.9× on Mono, 6.3× on IL2CPP, 5× in a Unity 7 player); the parameter-order question; the code-size cost of the async shapes |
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
| On CoreCLR, #98 is neutral with PGO off, warm-up-order-dependent in a small mixed suite (0.5–2.0× in S2), and 1.0–1.4× with 12–24 call sites per combinator ([P-1](01-runtime-performance.md#p-1-accessors-and-factories-are-called-out-of-line)) | #98's case is Mono and IL2CPP (1.6–2.9×, holding with many call sites and under *Master*), not CoreCLR. Head-to-head CoreCLR benchmarks (#86) must use fixed execution orders and include many-call-site scenarios ([B-4](07-benchmark-methodology.md#b-4-coreclr-results-are-reported-in-two-modes)). |
| In the audit's capturing scenario the Unity 7 player allocates as much as .NET 9 (160 B per pipeline) and is 5.03× slower than the state-passing form ([P-4](01-runtime-performance.md#p-4-captured-state-allocates-on-every-call)) | The positioning document saw 32 B and no time difference in its purchase scenario on Unity 7. .NET 10 removes some closures, not closures in general; #81 is worth doing for CoreCLR too. |
| `MapSafe`/`BindSafe` allocate on every call and are 3–15× slower than they need to be (#99) | The "zero-allocation" claim of #92 has this exception until it is fixed; the fix is internal. |
| Unity 7000.0.0a23 builds players with unoptimized C# unless the Editor is in Release mode ([P-13](01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default)) | Found by both reports independently. Any comparison on Unity 7 has to control it; it changes results by an order of magnitude. |

### Where the two reports differ

These are for the coordinator and the maintainer to settle. None blocks 1.5.0. The `Review` column is the view
of the Antigravity review of this audit.

| Topic | Positioning | This audit | Review | Where it is decided |
|---|---|---|---|---|
| Parameter order of state-passing overloads | `(func, state)`, as in CFE's `TContext` overloads | State first, as in R3: IDE completion inside the lambda, and the lambda stays last | State first. CFE has `TContext` on six families only, so the migration value of its order is limited | #81 |
| `Maybe<T>.From` and destroyed objects | Solve it in `NOPE.Unity` and stop there; changing `From` would need a type test per call and an engine reference | The helper first, then evaluate changing `From` in 2.0: it needs neither an engine reference nor a per-call type test (`Equals(null)` behind a per-`T` flag), but reaches `Map`/`Select`/`TryFirst`/`TryLast`/`TryFind`, runs user `Equals(null)` for interfaces/`object`, and `NOPE.Unity` can also cover interfaces via a `where T : class` check | Both reviews prefer shipping #85 first and waiting for 1.6 feedback plus an IL2CPP check on `Maybe<int>.From`; Opus notes option B can cover interfaces too | #110 (`2.0-design`) |
| What the size gate measures | The file size of a reference scenario, 10% budget | The same, plus the package footprint with nothing called, measured on the code section: unused async overloads grow every default-stripped build and no scenario sees them | This audit | #83 |
| Scope of #81 in 1.5.0 | Synchronous methods and async-source shapes, both backends | Synchronous methods in 1.5.0. The async-source shapes wait for the generator (#101) and fit the 1.5.0 size budget only with a written justification (about +35% instead of +24%), so by default they ship in 1.6.0 | The same | #81, #101 |
| Role of the CoreCLR benchmark | A tripwire; player numbers are the product; timing gates wait for a quiet runner | It is the only gate cheap enough for every pull request. Allocation and checksums block from the first day; timing blocks once the runner's noise floor is below the threshold, with mixed mode run in fixed documented orders (geometric mean over variant orders, gated on the worse scenario order), and with two stated ways past it: a cross-runtime trade or a declared worst case measured with the same statistic ([7.3](07-benchmark-methodology.md#73-what-counts-as-a-regression)) | Both reviews agree on the hybrid gate; the Opus review specifies the fixed-order geometric-mean / worse-scenario-order statistic for B-4 (until wired, only isolated-mode time blocks on a quiet runner) | #97 |

### Items this audit had parked for #45

| Candidate | Outcome |
|---|---|
| Built-in error type, `Result<T>` ([F-17](06-feature-candidates.md#62-ranking)) | Skipped by the parity policy (one result type). Agrees with the audit's rule against a second axis. |
| `Result.Of(Action)` and other parity features ([F-13](06-feature-candidates.md#62-ranking)) | The parity list is #91. `Result.Of(Action)` is not on it; add on request. |
| `ValueTask`/`Task` backend ([F-18](06-feature-candidates.md#62-ranking)) | Skipped by the parity policy. |
| Struct-functor API, Burst-compatible operators ([F-19, F-21](06-feature-candidates.md#62-ranking)) | The positioning document reports them no faster than a cached delegate on Mono and IL2CPP; this audit did not measure them and does not propose them. Type-level Burst compatibility is documented and tested (#93). |
| Serializable optional for the Inspector ([F-21](06-feature-candidates.md#62-ranking)) | Part of #85: `SerializableMaybe<T>` in `NOPE.Runtime.UnityKit`, its drawer in `NOPE.Editor`. |
| NuGet distribution (#113) | Stays after the 2.0 layout. The positioning document's reading of the Unity 7 NuGet policy (a UPM package may not import a NuGet package) did not hold in the review of #94, so the shape of a NuGet build is open ([K-5](03-packaging-and-assemblies.md#k-5-nuget--plain-net-distribution)). |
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
| Auto-defining `NOPE_AWAITABLE` | Adds the second backend to UniTask users and breaks their `async` lambdas on plain receivers ([K-2](03-packaging-and-assemblies.md#k-2-awaitable-stays-opt-in-in-1x)) |

## 8.4 Risks

| Risk | Mitigation |
|---|---|
| A fast path changes exception or cancellation timing | Sync ≡ async equivalence tests over completed, pending, faulted and canceled sources (#52) before #82 merges. |
| New overloads grow every default-stripped IL2CPP build, used or not (4.7 KB per UniTask overload, [A-10](02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)) | Package-footprint figure in #97; the cost model in [6.1](06-feature-candidates.md#61-the-cost-of-one-more-method); async `TState` overloads on the hot verbs only. |
| `AggressiveInlining` grows IL2CPP binaries and can regress *Master* | Measured at 2,124 B across ~35 call sites and 40–46 B per combinator call over 180 call sites (40–90 KB at 1,000–2,000 calls). Under IL2CPP *Master* it adds no gain and regressed S3 by 11–13% (review §2.4). Evaluate under *Master* before shipping (#98, [P-3](01-runtime-performance.md#p-3-aggressiveinlining-on-the-small-combinators)). |
| Generated code drifts from the template | CI regenerates and fails on a diff (#101). |
| UniTask detection, if #104 chooses it for 1.x, changes overload binding, hides exceptions in one `Tap` pattern, and adds code, for projects that had UniTask installed but not enabled in NOPE | Recommended: stay opt-in in 1.x. Otherwise: never detect where `NOPE_AWAITABLE` is defined, an opt-out symbol, and a release note that names all four changes ([K-1](03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)). |
| A declared worst case (A2 for #82) erodes further with each change | Its bound is recorded against the last release, not the previous pull request ([7.3](07-benchmark-methodology.md#73-what-counts-as-a-regression)). |
| 2.0 scope creep | 2.0 is a redesign; its scope is set by the 2.0 design, with the `2.0-design` issues as inputs. 1.x items do not wait for it. |
