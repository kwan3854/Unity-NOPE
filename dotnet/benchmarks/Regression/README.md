# Regression benchmarks (#97)

Measures a change against the last release, from one scenario source, by the rules of
[docs/design/07-benchmark-methodology.md](../../../docs/design/07-benchmark-methodology.md) (B-1 to B-8, 7.3).
Phase 1, this folder, is CoreCLR (.NET 8 and 9). Phase 2 adds the Mono and IL2CPP players from the same source
([below](#phase-2-the-players)). The CFE head-to-head (#86) and the README numbers (#92) reuse the catalogue,
the harness and the tables.

What blocks a pull request, from the first day, because it does not depend on the machine:

- a **checksum mismatch** in any scenario, any mode, any process (B-3);
- **any byte** in a zero-allocation scenario (B-6, 7.3);
- an **allocation increase** in any other scenario without a reason recorded in [`baseline.json`](baseline.json);
- a malformed `baseline.json`.

Timing is **advisory**: it goes to the job summary, next to the hosted runner's measured noise floor, and does
not block (7.3: not until a runner's noise floor is below the 5% threshold).

## Running it

From the repository root (Python 3 standard library and the .NET 9 SDK; net8.0 needs the .NET 8 runtime):

```sh
python3 dotnet/benchmarks/Regression/tools/regression.py fetch-baseline      # the release's sources, once per release
python3 dotnet/benchmarks/Regression/tools/regression.py run --framework net9.0 --out /tmp/regression
python3 dotnet/benchmarks/Regression/tools/regression.py report /tmp/regression   # the gates; exit 1 when one fails
python3 -B dotnet/benchmarks/Regression/tools/test_regression.py              # the script's own tests
```

`run --quick` tries the pipeline in about a minute; its times are not numbers (too short for tier-1 code in
isolated mode). `run --aa` gives the candidate's role to the baseline as well: an A/A run, for the noise floor.
`--skip-mixed`, `--skip-isolated` and `--scenarios S2,A2` (isolated mode only) narrow a run.

Timing measured on a workstation while other work runs is noise. Use interleaved passes and the minimum (the
script does both), and never quote a local time without saying where it came from. Allocation counts and
checksums are exact everywhere.

## Architecture

```
Catalogue/*.cs         the scenarios, written once                         ─┐ compiled into each variant
Variants/Variant.targets   one assembly per variant: NOPE sources + Catalogue ─┘ (netstandard2.1, C# 9, NOPE_UNITASK)
Variants/Baseline      the release that baseline.json names (obj/source, from git archive of its tag)
Variants/Candidate     the working tree's Packages/Unity-NOPE/Runtime
Harness                ScenarioCase, the catalogue interface, the mixed-mode runner, the variant loader (no NOPE)
Host                   the CoreCLR process: verify | mixed | isolated, one variant per process
tools/regression.py    fetches the baseline, starts the processes in the documented orders, applies the gates
```

### The catalogue

[`Catalogue/`](Catalogue) is the only scenario source. Each variant compiles it against its own copy of the
NOPE sources and nothing else differs (B-2). Each scenario is a pipeline over 1,000 entities (X1: 100) and
returns a checksum (B-3). It compiles against the last release, so it uses only API that release has.

| Id | Scenario | Zero-alloc | Why it is here |
|---|---|:---:|---|
| S1.100, S1.90, S1.50 | `Result<int, enum>`: Map, Bind, Ensure, Tap, Match at 100%, 90%, 50% success | yes | the hot path; the failure ratio moves branch prediction |
| S2 | `Result<class, string>`: lookup, Ensure, Map, Bind, Match | yes | reference payloads, shared generic code |
| S3 | `Result<48-byte struct, enum>`: Ensure, Map, Bind, Match | yes | copies of a large payload |
| S4 | lambdas that capture per-call state | no | what closures cost (the allocation is the user's) |
| S5 | MapSafe, nothing thrown | no | the try/catch path when nothing throws |
| S6.tuple, S6.params | CombineValues of 3 results (tuple), of 6 (params array) | tuple: yes | arities, the params array |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | yes | Maybe |
| M1.int, M2.class | 16 distinct pipelines per combinator, distinct lambdas, `Result<int, enum>` and `Result<class, string>` | yes | B-4 rule 2: no delegate target dominates the PGO profile |
| F1 | 75% failures: MapError, OrElse, Ensure, MapError, OrElse | yes | the failure path, recovery |
| L1 | 13 steps on `Result<int, enum>` | yes | long chains |
| C1 | Maybe to Result to Maybe to Result | yes | conversions |
| A1, A2, A3 | async (UniTask): source completed, source pending, one real await mid-chain | yes | the async paths of #82 |
| A4 | async MapSafe, source completed | no | |
| X1 | MapSafe, every call throws | no | **reported separately**: an exception's cost swamps the library's; isolated mode only |

*Zero-alloc* marks a scenario that must allocate exactly 0 B on CoreCLR. The mark is the catalogue's claim: a
zero-allocation scenario that the **baseline** breaks fails the run as a catalogue error.

Rules: a scenario changes in its own reviewed pull request, never with the optimization it measures (B-1); a
lambda that captures nothing is `static`; C# 9 and netstandard2.1, so a Unity player compiles the same files.
`ManyCallSites.cs` was generated once and is maintained by hand.

### Variants, and why each runs in its own process

A variant is an assembly `NOPE.Regression.<Name>`: [`Variants/Variant.targets`](Variants/Variant.targets)
compiled with one property, the folder of its NOPE sources. **Adding a variant is a project file**, not a copy:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <NopeVariant>Candidate</NopeVariant>
    <NopeVariantRuntimeDir>$(NopeRuntimeDir)</NopeVariantRuntimeDir>
    <NopeVariantSource>working tree</NopeVariantSource>
  </PropertyGroup>
  <Import Project="../Variant.targets" />
</Project>
```

The host references every variant, so their assemblies sit next to it, and **loads one per process**
(`Variant.Load`, then `Variant.RequireAlone` checks that no other variant was loaded). Two copies of
`NOPE.Runtime` would coexist in one process without a type clash (each is compiled into its own assembly), but
they would share the JIT: tiered compilation, Dynamic PGO and guarded devirtualization profile a shared generic
instantiation of `System.*` code for whichever variant reaches it first, and that bias repeats with the order
(B-4: S2 at 1.90–2.21× in one order, 0.46–0.51× in the other). So no variant's JIT state can warm the other:

- **verify**: one process per variant;
- **mixed**: one process per variant, scenario order and pass;
- **isolated**: BenchmarkDotNet, one process per scenario and variant.

**Baseline** is the release in `baseline.json` (now `v1.6.0`). `regression.py fetch-baseline` runs
`git archive` of the tag into `Variants/Baseline/obj/source/` (git-ignored), fetching the tag first when the
checkout lacks it (`git fetch --depth=1 origin +refs/tags/v1.6.0:refs/tags/v1.6.0`, which a shallow CI
checkout needs), and warns when origin has a newer release. Without those sources the Baseline project
compiles a stub whose catalogue says to run `fetch-baseline`, so `dotnet build NOPE.sln` works everywhere. The
extracted sources are marked generated code, so `dotnet format` and the analyzers leave the release as it was
released.

**Candidate** is the working tree's `Packages/Unity-NOPE/Runtime`. Both variants build with `NOPE_UNITASK`, as
`src/NOPE.Runtime` does (the build that the tests and `NOPE.Benchmarks` use).

Every process refuses an assembly built without the JIT optimizer (`DebuggableAttribute.IsJITOptimizerDisabled`),
the variant's, the harness's and the host's.

### Modes

**verify** (exact): per scenario, warm-up sweeps (100 ms each, a pause for tier-1, 50 ms each, a pause), then
the checksum, twice, and the allocation of 64 calls after 16 warm-up calls, twice, with `AllocAssert.Measured`
of the allocation suite (#72; `GC.GetAllocatedBytesForCurrentThread`, a canary first; the host refuses to run
when the canary says the code is not optimized). The larger of the two measurements counts.

**mixed** (B-4, call sites shared): one process runs the whole catalogue (without X1) plus a calibration loop
that touches no library code (B-5), interleaved: a warm-up sweep of 300 ms per case in run order, a 250 ms pause
for the tiered JIT, a second sweep of 150 ms per case, another pause, then 15 rounds of about 10 ms per case in
run order; median, minimum and p90 per case. The warm-up is the 300 ms of B-5's portable harness, and it matters:
with 150 ms, about one .NET 9 process in six took another dynamic-PGO profile for S1.x, A1 and A4 (up to 2×
apart from the other processes of the same order and variant: the call-counting delay and the background tier-1
compiles did not always finish within a case's slot). With 300 ms it still happens, rarely: in the A/A runs on
the hosted runners, one S2 process in 16 ran at 4.0 ns against 8.2 ns in the other 15. The orders are fixed and
documented; per pass:

```
for scenario order in (catalogue, reversed):
    for variant order in (baseline-first, candidate-first):
        the first variant's process, then the second's
```

Three passes (24 processes). A cell's time is the **median over the passes** of the process's median: not the
minimum, which picked that one rare process for one role and not the other (S2's statistic was 1.43 in an A/A
run with the minimum of two passes); the median of three drops one rare or disturbed process per cell. For each
scenario and scenario order, the **candidate/baseline time ratio** is the geometric mean over the two variant
orders; the statistic is the **worse (larger)** of the two scenario orders. Above 1.00 the candidate is slower
(07 writes the same rule with the speedup, baseline/candidate).

**isolated** (B-4, one scenario per process): BenchmarkDotNet 0.15.8, three processes (launches) per scenario and
variant, the variants alternating which goes first from one scenario to the next; 3 warm-up and 10 measured
iterations of 100 ms per process, `MemoryDiagnoser`. The time is the **median of the three processes' medians**;
the 99.9% confidence interval is BenchmarkDotNet's, over all 30 iterations. One process is not enough: in the A/A
runs on the hosted runners, two processes of the same code settled at levels up to 1.5× apart (A4 39 and 58 ns,
L1 13.4 and 15.1 ns), each with a tight interval, so the intervals of a single process do not show it.

A row is **marked slower** when it is slower by more than 5% and by more than 0.5 ns per pipeline (7.3); in
isolated mode only when, in addition, the two 99.9% confidence intervals are disjoint. M1.int and M2.class are
judged by the mixed statistic only (B-4 rule 2; [Noise floor](#noise-floor)). Marks do not block.

### Gates

`regression.py report` applies them and exits 1 when a blocking gate fails; every failure is also an `::error`
annotation.

| Gate | Rule | |
|---|---|---|
| Checksum | every value in every verify and mixed process equals the baseline's; each variant returns the same value twice | blocking |
| Zero allocation | candidate 0 B in 64 calls; a baseline that allocates is a catalogue error | blocking |
| Allocation increase | candidate bytes > baseline bytes needs a record in `baseline.json` that allows at least the measured B/op | blocking |
| `baseline.json` | the rules below | blocking |
| Time | B-4 statistic (mixed) and isolated ratio against 5% and 0.5 ns | advisory |
| Calibration | the calibration loop's ratio within 5% in both orders; otherwise a note that the machine was disturbed | advisory |

### `baseline.json`

```json
{
  "release": "v1.6.0",
  "allocation_increases": [],
  "declared": []
}
```

`release` is the last release: the Baseline variant's tag, and what every record is against. When a release
ships, the release pull request moves it and empties both lists (a record "goes when the release changes": the
increase is then part of the release).

An **allocation increase** (non-zero-allocation scenarios only; nothing lets a zero-allocation scenario
allocate):

```json
{"scenario": "S6.params", "against": "v1.6.0", "bytes_per_op": 190, "reason": "the array is now copied", "issue": 123}
```

`bytes_per_op` is the most the candidate may allocate; `"framework": "net8.0"` limits a record to one runtime.

**Declared trades and worst cases** (7.3, "Ways past the CoreCLR time gate"). Timing is advisory today, so they
change no verdict yet; the format and its check exist so that a pull request can record one the day it needs
to. No scenario needs one now.

```json
{"kind": "worst-case", "scenario": "A2", "against": "v1.6.0", "issue": 82,
 "bound": 0.15, "player_bound": 0.08, "work": "a completion check before the state machine", "targets": ["A1", "A3"],
 "players": {"mono": {"ratio": 1.01, "table": "<link to the raw table>"}}}

{"kind": "cross-runtime-trade", "scenario": "S6.tuple", "against": "v1.6.0", "issue": 123,
 "statement": "slower on CoreCLR, faster on Mono and IL2CPP",
 "players": {"mono": {"ratio": 0.82, "table": "<link>"}, "il2cpp-release": {"ratio": 0.90, "table": "<link>"}}}
```

Checked on every run: a worst case's `bound` is at most 0.15 and its `player_bound` at most 0.10 (an issue may
set tighter ones, as #82 does with 0.08); it says what the extra work is and names the scenarios it is for; a
trade states itself and shows Mono and IL2CPP *Release* faster (ratio below 1.00). Players are `mono`,
`il2cpp-release`, `il2cpp-master`, `unity7-coreclr`; `ratio` is candidate/baseline time. The report evaluates
each declaration against the run: the CoreCLR ratios (mixed statistic and isolated) within `1 + bound`, each
target faster by more than the worst case loses, each player's ratio within its bound. Player entries stay
"pending" until phase 2 measures them.

### Tables

`report --tables DIR` writes `regression-<framework>[-aa].json` and `.md`. The JSON (schema 1) is what #86 and
the README (#92) read: `environment` (the environment line: runtime, OS, CPU, runner, candidate commit and PR
head, baseline release and commit, passes), `scenarios` (per scenario: checksums, B/op of both variants and the
verdict, the mixed statistic with both orders' ratios and times, the isolated medians with intervals),
`calibration`, `declared`, `blocking`, `notes`. The raw files of every process are next to it in the run
directory (`verify-*.json`, `mixed-*.json`, `isolated.json`, BenchmarkDotNet's own reports under `bdn/`).

## CI

[`.github/workflows/benchmark-regression.yml`](../../../.github/workflows/benchmark-regression.yml), job
*Benchmark regression, CoreCLR (net8.0)* and *(net9.0)*, on `ubuntu-latest`:

- **Pull requests into develop and main.** The job always runs and never skips under its name (it can become a
  required check as it is). Its scope step measures when the change touches `Packages/Unity-NOPE/Runtime/`,
  this folder, `AllocAssert.cs`, the central .NET build files or the workflow; otherwise it reports "not
  measured" in under a minute.
- **Manual runs** (`workflow_dispatch`, from the default branch): `aa` for an A/A run, `passes`.
- Steps: the script's tests, `check-baseline`, `fetch-baseline`, locked restore, `run`, `report` into the job
  summary, and the run directory with the tables as the artifact `benchmark-regression-<framework>[-aa]-attempt<n>`.
- About 10 minutes per framework when it measures (verify 8 s; mixed, 24 processes of about 13 s, 5 minutes;
  isolated, 120 BenchmarkDotNet processes, about 3.5 minutes; the rest is setup, restore and build). The timeout
  is 25 minutes.

### Noise floor

Measured on the pull request that added the suite (#178) with the final settings, three runs per framework of the
same code in both roles: two A/A runs (run 48350100521, attempts 1 and 2: the last release in both roles) and the
pull request's own run (48354760824: v1.6.0 against a working tree whose runtime is v1.6.0). On a perfect
machine every ratio would be 1.00. `ubuntu-latest`, 4 cores; the runs got AMD EPYC 7763, 9V45 and 9V74 machines:

| Framework | Mixed, B-4 statistic | Isolated, ratio | Rows marked slower per run |
|---|---|---|---|
| net8.0 | 0.974 to 1.109; 90% of rows within ±3.4% | 0.899 to 1.103; 90% within ±6.1% | 0, 1, 1 (of 19) |
| net9.0 | 0.979 to 1.084; 90% of rows within ±3.5% | 0.887 to 1.132; 90% within ±5.3% | 2, 1, 2 (of 19) |

The isolated ratios of M1.int and M2.class are not in that column: 0.96 to **2.35** (net8.0) and 0.94 to 1.12
(net9.0). An isolated M2.class process runs its 16 pipelines with no documented warm-up order, and single
processes of the same code took 20 to 89 ns; B-4 rule 2 gates the many-call-site scenarios with the mixed
statistic, so the report shows their isolated ratio and never marks it.

[`results/noise-floor.json`](results/noise-floor.json) holds these figures (`regression.py noise --identical` writes
it from the tables in [`results/`](results)); the job summary prints them under every time table. The floor is
above the 5% threshold, and 7.3 wants a threshold of about three times the floor, so **timing stays advisory on
hosted runners**: a blocking time gate needs a quiet runner whose floor is measured the same way.

How the settings came from the A/A runs (same runner type):

| Settings | Mixed statistic | Isolated ratio |
|---|---|---|
| warm-up 300 ms, minimum of 2 passes; 1 launch per isolated case | 0.971 to **1.431** (S2: one process in 16 at 4.0 ns, the rest 8.2) | 0.887 to **1.514** |
| median of 3 passes; 1 launch | 0.950 to 1.060 | 0.884 to **1.760** (two processes 1.5× apart, tight intervals) |
| median of 3 passes; median of 3 launches (CI today) | 0.974 to 1.109 | 0.887 to 1.132 (M1, M2 apart) |

Absolute times differ between runs of the same job, because the hosted machines differ: compare ratios within
one run, never times across runs.

## Phase 2: the players

Phase 2 runs the same `Catalogue/` in Mono and IL2CPP *Faster runtime* players (*Release* nightly, *Master*
before a release) and a Unity 7 CoreCLR player before a release (B-5). What phase 1 already provides:

- The catalogue is netstandard2.1 and C# 9 and uses no API outside NOPE, UniTask and the BCL.
- [`Harness/`](Harness) has no dependency on BenchmarkDotNet or on the CoreCLR host: `MixedRunner` is the
  portable interleaved runner (B-5), with the calibration loop, and `JsonWriter` writes the same raw format.
  A player references a Harness build and one variant assembly per player (a player build cannot load two
  NOPE copies side by side any more than a process should: one player per variant).
- `Variant.IsJitOptimizerDisabled` is the check that refuses unoptimized scripts; the player's entry point calls
  it on its assemblies (P-13: a Unity 7 player compiles C# in Debug unless told otherwise).
- Every raw file carries a `runtime` object with a `configuration` field (`Release` on CoreCLR); a player
  writes *Release* or *Master* there, which every environment line must carry (B-8).
- `baseline.json`'s `players` entries and the report's player checks exist: the player job writes
  `ratio` and `table` per player, and the report checks them against the bounds.

Allocation in the players comes from collection counts and heap growth (B-6: the counter is not usable there),
so the exact allocation gates stay on CoreCLR. Phase 2 adds a `--player` input to `regression.py report` that
reads the players' raw files next to the CoreCLR ones.
