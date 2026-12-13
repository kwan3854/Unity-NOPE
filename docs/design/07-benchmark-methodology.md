# 7. Benchmark methodology

How NOPE measures performance so that the numbers predict what a game will see, and what counts as a regression.
The rules come from mistakes this audit nearly made; each one is tied to the measurement that exposed it.

The reference implementation is [`experiments/NopeAudit`](experiments/NopeAudit/README.md). The permanent home
of the suite is the benchmark project from #42 (CoreCLR) and the player runner from #43 (Mono, IL2CPP).

## 7.1 Four ways to fool yourself

### One call site per method

A micro-benchmark calls `Map` from one place with one lambda. On CoreCLR, dynamic PGO then sees a single target
for the delegate call inside `Map` and turns it into a direct call. A game calls `Map` from hundreds of places.

| CoreCLR, current API | isolated (one scenario per process) | mixed (all scenarios in one process) |
|---|---:|---:|
| S2 `Result<class, string>` pipeline | 3.50 ns | 7.14 ns |
| S6 `CombineValues` 3-tuple | 2.12 ns | 4.92 ns |

Same code, same machine. The isolated number is the best case and the mixed number shows how much dynamic PGO
devirtualization can cost when multiple call sites share a generic instantiation. Even in a mixed process,
however, a fixed warm-up order biases dynamic PGO toward whichever variant or scenario profiles the shared
instantiation first: reversing variant order in this audit's small mixed suite flipped S2 between 2.0× and
0.5× (and S4 between 0.85× and 1.19×), while reversing scenario order collapsed S1, S2 and S6 to ~1.0×.
Mixed-mode comparisons therefore require varying execution order and including a many-call-site scenario
([B-4](#b-4-coreclr-results-are-reported-in-two-modes)).

### One runtime

Speed-up from one change (direct field access, throw helpers, inlining), per scenario:

| Scenario | CoreCLR isolated | Mono player | IL2CPP Faster runtime |
|---|---:|---:|---:|
| S1 `Result<int, enum>`, 100% ok | 1.86× | 1.73× | 2.14× |
| S2 `Result<class, string>` | 1.00× | 1.85× | 1.59× |
| S3 48-byte struct payload | 0.91× | 1.88× | 2.75× |

Judged on an isolated CoreCLR run alone, the change is a win in one scenario, nothing in the second and a 10%
regression in the third, and a 5% gate would have blocked it. On the runtimes where games ship today it is the
most valuable non-breaking change in the audit.
The reverse also happens: an optimization tuned to CoreCLR's inliner can do nothing, or harm, elsewhere.

### One kind of lambda

The existing performance tests in `Assets/Tests/PerformanceBenchmarks` run a loop over `int` values with lambdas
that capture nothing.
That is the one case where every result library is allocation-free, so it cannot distinguish them, and it hides
the cost users actually pay: S4 (captured state) allocates 160 B
per pipeline with the same API.

### One success ratio, one payload

Branch predictors learn a loop that always succeeds. Struct size decides whether a result travels in registers.
S1 is measured at 100%, 90% and 50% success, and the suite carries a 12-byte, a 16/24-byte and a 56-byte result.

## 7.2 Rules

### B-1. Scenarios model use, not methods

A scenario is a pipeline a game would write, over a domain-shaped data set, returning a checksum. The catalogue:

| Id | Scenario | What it stresses |
|---|---|---|
| S1 | `Result<int, enum>`: `Map → Bind → Ensure → Tap → Match`, at 100% / 90% / 50% success | Small struct in registers, branch behavior |
| S2 | `Result<class, string>`: dictionary lookup, `Ensure → Map → Bind → Match` | Shared (reference-type) generic code |
| S3 | `Result<48-byte struct, enum>` | Copies of large payloads |
| S4 | Lambdas that capture per-call state; the same pipeline with `TState` overloads | Closure and delegate allocation |
| S5 | `MapSafe` when nothing throws | The cost of safety on the normal path |
| S6 | `CombineValues`: 3-tuple and `params` (6 results) | Aggregation |
| S7 | `Maybe`: `TryFind → Where → Map → GetValueOrDefault`, 5% misses | Optional values, collection helpers |
| A1 | Async pipeline, source already completed | State machine overhead |
| A2 | Async pipeline, source pending | Overhead of the fast-path check where it cannot help |
| A3 | Async pipeline, one real await mid-chain | The common mixed case |
| A4 | Async `MapSafe`, completed | Nested state machines |
| A5 | A1 with a `CancellationToken` as the state of three steps (since v1.8.0) | The state-passing overloads of the async shapes (#105, #212) |

Still to add when the suite moves to its permanent home: a failure-heavy `MapError → OrElse` recovery chain, a
long chain (12+ steps), `Maybe`/`Result` conversions, and an exception-throwing `MapSafe` path (reported
separately, since exception cost swamps everything else).

Adding or changing a scenario is a reviewed change with a stated reason. A scenario is never changed in the same
pull request as the optimization it measures.

### B-2. Every variant runs the same source

The scenario file is compiled once per variant with a different `using` and nothing else
([`Scenarios.cs`](experiments/NopeAudit/src/Scenarios/Scenarios.cs)). A competitor library that lacks an
operation gets the shortest equivalent written by hand, and the report says so.

### B-3. Checksums must match

Every scenario returns a checksum. All variants must produce the same value or the run is invalid. This catches
benchmarks that measure different work and loops the compiler removed.

### B-4. CoreCLR results are reported in two modes

*Isolated* (one scenario per process) and *mixed call sites* (all other scenarios run first in the same process).
A change is an improvement only if it is not worse in either. `BdnProgram.cs` implements this with a
`MixedCallSites` parameter.

The mixed number is not a constant, and repeating one fixed execution order does not average it out. Dynamic
PGO devirtualizes a shared generic instantiation for whichever call site profiles it first: in a fixed order
that bias repeats within 3% from process to process (the #114 review reproduced S2 at 1.90–2.21× in the
documented order — 1.90–1.98× on .NET 9 and 2.16–2.21× on the Unity 7 player — 0.46–0.51× with variants
reversed, and 0.98–1.03× with scenarios reversed). Even within one order, `next` measured 2.65, 2.64 and
2.08 ns in S6 across three processes. Two rules follow:

1. **Fixed, documented orders; geometric mean over variant orders; gate on the worse scenario order.**
   - Run mixed mode in **fixed, documented orders only** — never unseeded random shuffles that a pull request
     could re-roll:
     - **Scenario orders:** catalogue order and reversed (or fixed seeds committed to the repository, identical
       for baseline and candidate).
     - **Variant orders:** baseline-first and candidate-first (applies to both harnesses, including
       BenchmarkDotNet mixed mode whose setup warms cases in catalogue order).
   - **Cancel warm-up bias:** for each scenario and each scenario order, compute the **geometric mean** of the
     speedup (`baseline time / candidate time`, so below `1.00×` means the candidate is slower) over the two
     variant orders. In the #114 review's data this cancels the
     first-warmer bias cleanly (S2 .NET 9: `2.02×` and `0.50×` → `1.00×`; S2 Unity 7: `2.17×` and `0.46×` →
     `1.00×`; S4: `0.85×` and `1.19×` → `1.01×`).
   - **Gate statistic:** compare the **worse of the two scenario orders** (using its geometric-mean ratio over
     variant orders) against the existing 5% and 0.5 ns thresholds (real regressions like S3 on .NET 9 at
     `0.89–0.92×` / ~1.4 ns still trip it, while S1 100% ok reversed at `0.95×` / 0.2 ns does not).
   - Until mixed mode implements this fixed-order geometric-mean rule on a quiet runner, only isolated-mode
     timing blocks.
2. **Include a many-call-site scenario and gate it the same way.** Add a scenario with 12–24 distinct methods
   per combinator (distinct lambdas, both `Result<int, enum>` and `Result<class, string>`), where no single
   delegate target dominates the PGO profile, gated with the same fixed-order geometric-mean statistic.

### B-5. Three runtimes, five configurations

| Configuration | Tool | Runs |
|---|---|---|
| CoreCLR (.NET LTS/current) | BenchmarkDotNet | Every pull request that touches `Runtime/` |
| CoreCLR in a Unity 7 player | Player build from an Editor in Release mode ([P-13](01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default)) | Nightly and before each release, once CI has a Unity 7 image |
| Mono | Player build, or Unity's `mono` binary with the console host | Nightly and before each release |
| IL2CPP *Faster runtime* (*Release* nightly; *Master* before each release) | Player build | Nightly (*Release*) and before each release (*Master*) |
| IL2CPP *Faster (smaller) builds* (*Release*) | Player build | Before each release, informational |

The portable harness ([`MiniHarness.cs`](experiments/NopeAudit/src/Common/MiniHarness.cs)) exists because
BenchmarkDotNet cannot run inside a player. It warms up for 300 ms per case, then measures 21 rounds of about
20 ms with the cases interleaved so that thermal drift and GC state affect all variants alike, and reports the
median, minimum and 90th percentile. It is cross-checked against BenchmarkDotNet on CoreCLR:
29 of the 31 isolated rows that BenchmarkDotNet measured with an error below 5% agree with the harness within 5%. The other two are S1 at 50% success (−8% and +15%), the scenario whose rounds also scatter most in the harness.

Every run also measures a fixed integer loop that does not touch the library (the *calibration* case). Other
load on the machine can only add time, and it shows in two ways: the calibration loop is slower than the fastest
ever seen on that runtime, or the rounds of a case scatter. A run that fails either check is repeated
([`clean_run.py`](experiments/NopeAudit/tools/clean_run.py)); the decision never looks at how fast a scenario
ran. The scatter check alone is not enough. On a uniformly busy machine every round is slow by the same
amount: this audit discarded a table whose rounds agreed to 3% and whose times were all inflated. The same loop
exposed [P-13](01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default): in
the first Unity 7 player it ran four times slower than everywhere else, before any library code was involved. Each raw
table ends with the two figures of the run that was kept.

### B-6. Allocation is a hard number

| Runtime | How allocation is measured |
|---|---|
| CoreCLR | BenchmarkDotNet `MemoryDiagnoser` |
| Unity's Mono binary (SGen) | `GC.GetAllocatedBytesForCurrentThread()` |
| Unity 7 CoreCLR player | `GC.GetAllocatedBytesForCurrentThread()`. It reports the same bytes per operation as .NET 9. |
| Unity players and Editor (Boehm) | The counter is not usable. It reported nothing in the 6000.3.30f1 players of this audit (0, or an exception that the harness catches), and #72 reports that the same call aborts an IL2CPP player on 6000.0.85f2. Use collection count and heap growth over a fixed number of operations, as `Probes.cs` does, or the Profiler's GC allocation counters in the player configuration that #72 found to work. |

Scenarios that are expected to be allocation-free assert exactly 0 B. This is the claim in the README and it
should be a test, not a sentence. #72 asserts allocation per public member; the benchmark suite asserts it per
scenario, where captured state, `params` arrays and pending tasks show up.

### B-7. Code size is measured

Two figures, both from IL2CPP player builds with fixed settings
([`code-size.sh`](experiments/NopeAudit/unity/code-size.sh)):

- **Package footprint:** the package referenced, nothing called, default managed stripping. Today
  53 KB for the synchronous API and 575 KB more with the UniTask overloads.
- **Scenario cost:** what the scenario set adds on top. Today 98 KB for the synchronous scenarios and
  290 KB for the async ones. The builds that measure it leave the semantics probes out, because the
  probes call the API too.

Measure the `il2cpp` section of `GameAssembly` (`size -m` on macOS), which holds the code compiled from C#. The
file size is rounded to pages and includes engine code, and it hides small differences. The baseline build must
reference the same third-party packages as the measured one: referencing UniTask alone adds
18.74 MB of compiled C# (UniTask itself and the engine and class-library code it keeps alive), which an
empty-project baseline would charge to NOPE. A linker map (`-Wl,-map`) says which functions a difference
consists of ([`linkmap_diff.py`](experiments/NopeAudit/tools/linkmap_diff.py)).

### B-8. Results are published raw

Every published number links to a table with the environment (CPU, OS, runtime versions, and for IL2CPP the
compiler configuration *Release* or *Master* and managed stripping level), the commit, and all
variants including the ones NOPE loses. Charts in the README are regenerated from those tables.

## 7.3 What counts as a regression

| Gate | Threshold | Where |
|---|---|---|
| Allocation in a zero-allocation scenario | any increase | CoreCLR, every pull request. Blocking. |
| Allocation in other scenarios | any increase without a stated reason | CoreCLR, every pull request. Blocking. |
| Time, CoreCLR | slower by more than 5% **and** more than 0.5 ns per pipeline, in isolated mode or under [B-4](#b-4-coreclr-results-are-reported-in-two-modes)'s fixed-order geometric-mean statistic in mixed mode, outside the run's confidence interval | Every pull request. Blocking after a re-run confirms it, on a runner whose measured noise floor is below the threshold (see below); advisory until then (and only isolated-mode timing blocks until B-4's fixed-order gate is wired). Two ways past it, both written in the pull request: a **cross-runtime trade** or a **declared worst case** (below). |
| Time, Mono and IL2CPP | slower by more than 10% in any scenario | Nightly. Opens an issue; blocks the release. |
| IL2CPP code size | scenario cost against the budget of #83 (10% per minor release); package footprint against the budget the roadmap sets for the release (25% for 1.5.0, [8.2](08-roadmap.md#150-minor-non-breaking-performance-and-infrastructure); 35% for 1.6.0 — estimated +29–32%, [8.2](08-roadmap.md#160-minor-integrations-analyzers-async-state); 10% default thereafter) | The size job of #83. Growth needs a recorded decision. |
| Checksum mismatch | any | Always blocking. |

Thresholds are starting values. The first month of nightly runs should measure the real noise floor on the CI
hardware and the thresholds should be adjusted to about three times that. Until a runner's noise floor is known
and below the threshold, CoreCLR timing on it is reported on the pull request but does not block; allocation
and checksums block from the first day, because they do not depend on the machine. A shared hosted runner may
never get there; then CoreCLR timing blocks only when the job runs on a quiet machine. The positioning document
reaches the same conclusion for its own timing gate.

**Ways past the CoreCLR time gate.**

- **Cross-runtime trade.** The scenario is slower on CoreCLR, the pull request shows the Mono and IL2CPP
  tables, the same scenario is faster there, and the trade is stated.
- **Declared worst case.** Some changes have a scenario they cannot help and that pays for their check: A2 for
  the synchronous fast path, where every source is pending. Such a scenario may be slower if all of these hold:
  1. The pull request names the scenario as the change's worst case and says what the extra work is.
  2. It shows the scenario on **every** configuration of [B-5](#b-5-three-runtimes-five-configurations), not
     only CoreCLR — and in CoreCLR mixed mode using the [B-4](#b-4-coreclr-results-are-reported-in-two-modes)
     statistic (fixed documented orders, geometric mean over the two variant orders, taking the worse of the two
     scenario orders) so the recorded bound does not depend on warm-up order and cannot be re-rolled — and
     against the last release the slowdown is at most **15%** on each CoreCLR configuration and within the 10%
     Mono and IL2CPP gate of the table above, which no way past this gate relaxes.
  3. The scenarios the change is for are faster on every configuration, by a larger percentage than the worst
     case loses on that configuration.
  4. The bound is recorded in the benchmark baseline next to the scenario, so a later pull request cannot add
     another 15% on top: the bound is against the last release, not against the previous pull request.

  15% and 10% are ceilings. An issue may set a tighter bound for its own change, and #82 does: its reference
  scenario with two real suspensions may be at most **8%** slower than 1.4.1 in Unity 6 and Unity 7 IL2CPP
  players and the Unity 6 Mono player (and at most 15% on CoreCLR).

The synchronous fast path (#82) is the case this rule was written for. In the audit's prototype and the #114
review's multi-order runs ([A-1](02-async-architecture.md#a-1-a-completed-source-still-pays-for-a-state-machine)):
A2 is 10% slower in an isolated .NET 9 process, 1.13–1.15× faster in documented-order .NET 9 mixed and 5%
slower (0.95×) with scenarios reversed, 0.99–1.10× across five clean Unity 7 CoreCLR player processes in all
orders (an earlier single Unity 7 run that showed 56% slower was machine load, with a disturbed calibration
loop and S3 drop), 0.98–1.00× on Mono, 0.95–1.01× on IL2CPP *Faster runtime* (*Release*, 0.96–1.02× under
*Master*), and 10% faster on *Faster (smaller) builds*. Meanwhile A1 and A3 win everywhere (A1: 1.28–2.11×
across runtimes and orders, 1.47× under IL2CPP *Master*; A3: 1.23–1.42× in Unity 7 and 1.2–1.5× elsewhere). It
fails the cross-runtime trade (IL2CPP is not faster in A2) and passes the declared worst case in every order.

The implementation (#82, 1.7.0) did not pass it on CoreCLR. With the exception guard in every entry, the regression
suite against v1.6.0 (B-4 statistic) gave A1 0.88–0.90 on net8.0 and 0.89–1.07 on net9.0, A2 1.10–1.13 and
1.11–1.19: A1 does not win by more than A2 loses, so condition 3 fails, and A2 is above 15% in two of five
configurations run. On Mono and IL2CPP A1 was 0.59–0.74 and A3 0.67–0.93. IL2CPP A2 meets the release row of the
table above (slower by more than 10%) by the suite's statistic: 1.407 on *Release* (3ae486c) and 1.295 on *Master*
(c37d38f). The reversed scenario order gave 1.033 and 1.027. The per-pass minimum was +1.9% to +5.0% over four
*Release* runs (+4.2% on a6a558f) and +1.9% on *Master*, so it moves by about 3 points from run to run. The statistic
is inflated by a bimodal slow mode of the candidate process that S4, whose code #82 does not touch, shows on develop
as well (1.20–1.33). IL2CPP A2 was accepted by its per-pass minimum, by coordinator decision on #82
([#199](https://github.com/kwan3854/Unity-NOPE/pull/199)). The fast path is therefore compiled only
for Mono and IL2CPP (and for the .NET build that coverage and mutation testing measure), and CoreCLR keeps the
`async` methods as they were before #82, with 1.6.0's behaviour ([A-1](02-async-architecture.md#a-1-a-completed-source-still-pays-for-a-state-machine) has
the table). A later change may enable it on CoreCLR only with numbers that pass this section.

A pull request that claims a performance improvement shows the table for every configuration that CI can run. "Faster on
CoreCLR" is not a sufficient claim for this library.

## 7.4 Avoiding overfitting

- No fast path may exist only because a benchmark has that shape. Each one is justified by a user-reachable case
  (for example "the source `UniTask` is already complete", which is every cache hit).
- Optimizations are checked on S-scenarios they were not written for. The audit prototype is 9–11% slower than
  the current code in S3 on .NET 9 in every execution order, and is reported in
  [P-1](01-runtime-performance.md#p-1-accessors-and-factories-are-called-out-of-line), not hidden. (The 8–20%
  slowdown initially seen in S4 in documented mixed order was a warm-up-order artifact mirroring S2.)
- Comparisons with other libraries use their idiomatic API in the same scenario, built in Release, on the same
  three runtimes. The head-to-head is #86 (from #45); this document owns the rules it runs under.

**Issue:** #97.
