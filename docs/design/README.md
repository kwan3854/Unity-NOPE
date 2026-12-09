# NOPE design documents

Architecture and performance audit of NOPE 1.4.1 across Mono, IL2CPP and CoreCLR, and the roadmap that follows
from it. Written for #41, part of the epic #40.

- **Baseline:** `develop` @ `6abe4a6` (1.4.1).
- **Measured on:** Apple M4 Max, macOS 26.4, .NET 9.0.3, Unity 6000.3.30f1 (Mono and IL2CPP *Faster runtime*,
  *Release* compiler configuration, *Minimal* stripping) with UniTask 2.5.10, and a Unity 7000.0.0a23 CoreCLR
  player (.NET 10 preview) with UniTask 2.5.11. IL2CPP *Master* numbers cited from the #114 review use the same
  machine and Unity 6000.3.30f1.
- **Evidence:** every performance claim links to a scenario in [`experiments/NopeAudit`](experiments/NopeAudit/README.md)
  and its raw table in [`results/SUMMARY.md`](experiments/NopeAudit/results/SUMMARY.md). Claims about other
  libraries were checked against their sources at the versions named in each document.

## Summary

1. **NOPE is fast where it is measured today and slow where games ship.** A five-step pipeline costs about 4 ns
   on CoreCLR (.NET 9, and a Unity 7 alpha player), 15 ns on IL2CPP and 49 ns on Mono. The difference is not the
   runtimes' fault alone: the library calls its own checked accessors and factories out of line, and only
   CoreCLR optimizes that away, and only some of the time.
2. **Internal changes with no API impact make synchronous `Result` pipelines 1.6–2.9× faster on Mono and
   IL2CPP** (holding with 12–24 call sites per combinator and 1.6–2.1× under IL2CPP *Master*). On CoreCLR the same
   changes are neutral with PGO off, order-dependent under dynamic PGO in a small mixed suite (0.5–2.0× in S2
   depending on warm-up order), 1.0–1.4× with 12–24 call sites per combinator, 1.86× in isolated S1 (100% ok), and
   9–11% slower in S3 on .NET 9 in every order. A CoreCLR-only micro-benchmark would have misjudged them.
3. **"Zero allocation" holds only for lambdas that capture nothing.** Real gameplay lambdas capture state and
   allocate 160 B per pipeline. State-passing overloads
   remove that and are 3–6× faster. `MapSafe`/`BindSafe` allocate on every call even without captures; fixing
   them is 3–15× faster.
4. **Async overloads pay for a state machine even when nothing is pending.** A synchronous fast path makes
   completed-source chains 1.3–2.1× faster across runtimes and orders (1.47× on IL2CPP *Master*) and costs
   between nothing and 10% on fully pending chains (`A2` measured 0.99–1.10× across five clean Unity 7 CoreCLR
   player processes in all execution orders, settling an earlier load-disturbed single run;
   [7.3](07-benchmark-methodology.md#73-what-counts-as-a-regression)).
5. **Two build settings cost more than anything the library can win back.** IL2CPP's *Faster (smaller) builds*
   makes NOPE 4–22× slower than *Faster runtime*. A Unity 7000.0.0a23 player built from a batch-mode Editor
   without `-releaseCodeOptimization` contains unoptimized C# and is 3–19× slower. No library change
   fixes either; the README has to say it.
6. **The package did not compile with both async backends enabled** (#46, fixed by #116 in 1.5.0), and enabling
   both still makes an `async` lambda on a plain `Result`/`Maybe` receiver ambiguous in user code. That is also
   why UniTask may never be detected in a project that chose `Awaitable` (#104). `Awaitable` cannot get an
   allocation-free fast path at all.
7. **Cancellation is converted into a failure value** by `Result.Of` and the `*Safe` methods, and
   **`Maybe<T>.From` reports a destroyed Unity object as a value.** Both are correctness traps specific to Unity
   code, and both need a breaking change to fix properly.
8. **`Unit` and `Result` collide with R3**, and the `Result`/`Maybe` namespaces shadow their own types.
9. **The async API is 242 hand-written overloads in two copies.** It should be generated.
10. **Async overloads are the expensive kind of surface on IL2CPP.** At Unity's default managed stripping level
    the 121 UniTask overloads add 575 KB of native code to a build that never calls one, against
    53 KB for the whole synchronous API. The linker map shows that 84% of that is the shared `MoveNext` bodies of the state machines. New async surface has to earn that.

## Top recommendations, in priority order

1. **Rewrite the hot path behind the test and benchmark gates (1.5.0).** Direct field access, throw helpers,
   inlining, closure-free `MapSafe`/`BindSafe`, LINQ-free `Combine`. No API change.
   #98, #99, #100, gated by #52 and #97.
2. **Generate the async overloads and give the UniTask ones a synchronous fast path (1.5.0).**
   #101, #82.
3. **Make "zero allocation" true for real code, and assert it in CI (1.5.0).** State-passing overloads and lazy
   error factories. #81, #91, then #105 in 1.6.0.
4. **Fix the two Unity correctness traps: opt-in in 1.6.0, default in 2.0.0.** Cancellation
   (#106 → #59) and destroyed objects (#85 → #110).
   Ship the must-use analyzer alongside (#84).
5. **Keep the surface small.** Integrate with R3 only (#88), keep UniTask opt-in in 1.x (#104), and drop
   LINQ-for-`Result`, the VContainer assembly, `in` parameters and global settings.

## Documents

| | Document | Covers |
|---|---|---|
| 1 | [Runtime performance](01-runtime-performance.md) | How Mono, IL2CPP and CoreCLR compile NOPE; findings P-1 to P-13 |
| 2 | [Async architecture](02-async-architecture.md) | UniTask and `Awaitable` overloads, fast paths, cancellation; A-1 to A-10 |
| 3 | [Packaging and assemblies](03-packaging-and-assemblies.md) | `versionDefines`, integration assemblies, `noEngineReferences`, NuGet; K-1 to K-7 |
| 4 | [Ecosystem coexistence](04-ecosystem-coexistence.md) | Name collisions and integrations with UniTask, R3, MessagePipe, VContainer; E-1 to E-7 |
| 5 | [Unity semantics](05-unity-semantics.md) | Destroyed objects, `default(Result)`, `ToString`, domain reload; U-1 to U-5 |
| 6 | [Feature candidates](06-feature-candidates.md) | What to add, defer and drop, ranked by value against cost; F-1 to F-21 |
| 7 | [Benchmark methodology](07-benchmark-methodology.md) | Scenarios, runtimes, regression gates; B-1 to B-8 |
| 8 | [Roadmap](08-roadmap.md) | Milestones 1.4.2, 1.5.0, 1.6.0, 2.0.0 and the differentiation track |
| 9 | [Unity adapters](09-unity-adapters.md) | `UnityWebRequest` and `JsonUtility` as `Result` (#147): error type, names, ownership, cancellation |
| | `positioning.md` (PR #94) | Comparison with CSharpFunctionalExtensions (written under #45; lands when #94 merges) |
| | [experiments/NopeAudit](experiments/NopeAudit/README.md) | Reproducible benchmarks and probes |

Each finding states the mechanism, the evidence, the fix, and whether the fix is breaking.

## Findings and their issues

| Finding | Issue | Target | Breaking |
|---|---|---|---|
| P-1, P-2, P-3: accessors out of line, field order, inlining | #98 | 1.5.0 | no |
| P-4, F-1: captured state allocates | #81 | 1.5.0 | no |
| P-5, A-2: `MapSafe`/`BindSafe` closures | #99 | 1.5.0 | no |
| P-6: `CombineValues(params)` uses LINQ | #100 | 1.5.0 | no |
| P-7, P-9, P-13, A-10, U-2, E-1: README claims, IL2CPP and Unity 7 build settings, code size, `IEquatable`, `default(Result)`, aliases | #92 | 1.5.0 | no |
| P-12, F-9: collection helpers | #103 | 1.5.0 | no |
| A-1: state machine on completed sources | #82 | 1.5.0 | no |
| A-9: hand-written async copies | #101 | 1.5.0 | no |
| F-3: eager error construction | #91 | 1.5.0 | no |
| U-3, F-8: `ToString`, debugger, exception messages, `Deconstruct` | #90 | 1.5.0 | no |
| P-7: `Unit` equality boxes | #102 | 1.5.0 | no |
| K-1: manual `NOPE_UNITASK` define | #104 | 1.5.0: decide; recommended to stay opt-in in 1.x | only if detection is chosen |
| B-1 to B-8: regression benchmark suite and gates | #97 | 1.5.0 | no |
| B-7, A-10: IL2CPP code-size gate | #83 | before 1.5.0 | no |
| A-5: both backends enabled | #46 (existing), fixed by #116 | 1.5.0 (released) | no |
| A-6: `CancellationToken` flow | #105 | 1.6.0 | no |
| A-7: cancellation becomes failure (opt-in) | #106 | 1.6.0 | no |
| A-8, F-4, F-12: analyzers | #84 | 1.6.0 | no |
| E-5, E-6, E-7: R3 adapter; MessagePipe and VContainer as samples | #88 | 1.6.0 | no |
| U-1: destroyed objects (helper) | #85 | 1.6.0 | no |
| U-2, F-11: nullable annotations | #107 | 1.6.0 | no |
| K-7: samples in the package | #108 | 1.6.0 | no |
| E-1: coexistence smoke test | #109 | 1.6.0 | no |
| A-7: cancellation propagates by default | #59 | 2.0.0 | 2.0 design input |
| U-1: `Maybe.From` Unity-aware | #110 | 2.0.0 | 2.0 design input |
| E-1, E-2, K-6: namespace `NOPE`, static `Result` | #111 | 2.0.0 | 2.0 design input |
| A-5, K-4: `Awaitable` assembly, engine-free core | #112 | 2.0.0 | 2.0 design input |
| K-5: NuGet distribution | #113 | after 2.0.0 layout | no |

Not every issue in this table was filed by this audit. Two other workstreams filed issues while it was
running, and where one of them already covered a finding, the audit's evidence, design and acceptance criteria
went into a comment there instead of a second issue:

- **From the positioning work (#45):** #81 (state-passing overloads), #82 (fast path), #83 (size gate), #84
  (analyzers), #85 (`NOPE.Unity`), #88 (adapters), #90 (`ToString`, `Deconstruct`), #91 (parity operators,
  which include the lazy error factories), #92 (README). The [roadmap](08-roadmap.md#differentiation-track)
  lists what each comment adds and the five points where the two reports differ.
- **From the test audit (#52):** #59 (cancellation), #58 (`OrElse` throws synchronously), #60 (input
  tasks left un-awaited), #62 (inventory of quirks), #78 (which cancellation instance a handler receives).
  [2.3](02-async-architecture.md#23-related-issues-from-the-test-audit) says how the designs here relate to
  them.

## Reproducing

See [`experiments/NopeAudit/README.md`](experiments/NopeAudit/README.md). The CoreCLR console part needs only the
.NET 9 SDK; the Mono and IL2CPP parts need Unity 6000.3 with IL2CPP build support; the Unity 7 player needs a
Unity 7 alpha Editor.
