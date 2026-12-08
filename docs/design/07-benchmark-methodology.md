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

Same code, same machine. The isolated number is the best case and the mixed number is closer to real use.
A comparison between two libraries, or two versions, can reverse between the two modes. In this audit the
prototype against the current code is 1.00× isolated and 1.99× mixed
in S2, and 1.00× isolated and 0.84× mixed in S4. The Unity 7 CoreCLR
player, which runs all scenarios in one process, agrees with the mixed column in both
(2.18× and 0.88×).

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

The mixed number is not a constant. What the JIT does with a shared call site depends on the profile it
happened to record, and that differs from one process to the next: in the three processes of this audit the current code and `next+inline` agree within 5% in every scenario, but `next` measured 2.65, 2.64 and 2.08 ns in S6 and 2.77, 2.75 and 2.45 ns in S1 at 90% success. Mixed mode is
therefore run in at least three processes and compared as a range.

### B-5. Three runtimes, five configurations

| Configuration | Tool | Runs |
|---|---|---|
| CoreCLR (.NET LTS/current) | BenchmarkDotNet | Every pull request that touches `Runtime/` |
| CoreCLR in a Unity 7 player | Player build from an Editor in Release mode ([P-13](01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default)) | Nightly and before each release, once CI has a Unity 7 image |
| Mono | Player build, or Unity's `mono` binary with the console host | Nightly and before each release |
| IL2CPP *Faster runtime* | Player build | Nightly and before each release |
| IL2CPP *Faster (smaller) builds* | Player build | Before each release, informational |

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

Every published number links to a table with the environment (CPU, OS, runtime versions), the commit, and all
variants including the ones NOPE loses. Charts in the README are regenerated from those tables.

## 7.3 What counts as a regression

| Gate | Threshold | Where |
|---|---|---|
| Allocation in a zero-allocation scenario | any increase | CoreCLR, every pull request. Blocking. |
| Allocation in other scenarios | any increase without a stated reason | CoreCLR, every pull request. Blocking. |
| Time, CoreCLR | slower by more than 5% **and** more than 0.5 ns per pipeline, in either mode, outside the run's confidence interval | Every pull request. Blocking after a re-run confirms it. The one way past it: the pull request shows the Mono and IL2CPP tables, the change is faster there, and the trade is stated. |
| Time, Mono and IL2CPP | slower by more than 10% in any scenario | Nightly. Opens an issue; blocks the release. |
| IL2CPP code size | package footprint and scenario cost, against the budget of #83 (10% per minor release) | The size job of #83. Growth needs a recorded decision. |
| Checksum mismatch | any | Always blocking. |

Thresholds are starting values. The first month of nightly runs should measure the real noise floor on the CI
hardware and the thresholds should be adjusted to about three times that.

A pull request that claims a performance improvement shows the table for every configuration that CI can run. "Faster on
CoreCLR" is not a sufficient claim for this library.

## 7.4 Avoiding overfitting

- No fast path may exist only because a benchmark has that shape. Each one is justified by a user-reachable case
  (for example "the source `UniTask` is already complete", which is every cache hit).
- Optimizations are checked on S-scenarios they were not written for. The audit prototype is 10% slower than
  the current code in S3 on .NET 9, and 8–20% slower in S4 with mixed call sites when the new state-passing
  overloads are not used. Both are reported in
  [P-1](01-runtime-performance.md#p-1-accessors-and-factories-are-called-out-of-line), not hidden.
- Comparisons with other libraries use their idiomatic API in the same scenario, built in Release, on the same
  three runtimes. The head-to-head is #86 (from #45); this document owns the rules it runs under.

**Issue:** #97.
