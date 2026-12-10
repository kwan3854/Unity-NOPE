# Regression benchmarks (#97)

Measures a change against the last release, from one scenario source, by the rules of
[docs/design/07-benchmark-methodology.md](../../../docs/design/07-benchmark-methodology.md) (B-1 to B-8, 7.3).
Phase 1, this folder, is CoreCLR (.NET 8 and 9). Phase 2 adds the Mono and IL2CPP players from the same source
([below](#phase-2-the-players)). The CFE head-to-head (#86) and the README numbers (#92) reuse the catalogue,
the harness and the tables.

What blocks a pull request, from the first day, because it does not depend on the machine:

- a **checksum mismatch** in any scenario, any mode, any process (B-3);
- **any byte** in a zero-allocation scenario, on each framework its mark names (B-6, 7.3);
- an **allocation increase** in any other scenario without a reason recorded in [`baseline.json`](baseline.json),
  or any allocation above a **ceiling** that an earlier pull request of the cycle earned;
- a measured **catalogue** that differs from the one `baseline.json` lists;
- a malformed `baseline.json`, or a run that **cannot be judged** (a result file missing or malformed, a mode that
  did not finish, a pull request's run that is not a full measurement of the change).

`baseline.json` is under the ratchet: loosening it needs the label `ratchet-loosening`
([below](#baselinejson)).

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

Timing measured on a workstation while other work runs is noise. Use interleaved passes and the median of
three (the script does both), and never quote a local time without saying where it came from. Allocation counts and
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

*Zero-alloc* marks a scenario that must allocate exactly 0 B on CoreCLR. The mark is the catalogue's claim, judged
on each framework separately: a zero-allocation scenario that the **baseline** breaks fails the run as a catalogue
error, and so does the converse, an unmarked scenario that the baseline runs at 0 B (the release's bytes never change,
so either the mark is missing or the measurement, built from the pull request's tree, reads 0 and every allocation
gate would pass). A scenario gets the mark in `baseline.json` and in its `Catalogue/*.cs` flag in the same commit: the
catalogue gate compares the two, and so does the self-test (without dotnet).

**On one framework only.** A scenario that is 0 B on one framework and allocates on the other (the JIT of .NET 9 puts
some boxes that do not escape on the stack, the JIT of .NET 8 does not) gets the mark for that framework only:
`"zero_allocation": ["net9.0"]` in `baseline.json`, `ZeroAllocation.On("net9.0")` in `Catalogue/*.cs` (where `true` and
`false` stay as they are). On net9.0 it is a zero-allocation scenario, and any byte fails; on net8.0 it is not, and the
allocation gates and H apply as to any other. A list names some but not all frameworks, each once, in the order
net8.0, net9.0 (both is `true`). Marked `true`, such a scenario would fail on net8.0; unmarked, H would fail it on
net9.0.

**A scenario for new API** (`since`). The catalogue compiles against the last release, so a scenario that uses API
the release does not have needs two things in one commit: its entry says `"since": "v1.7.0"` (the release that brings
the API, newer than `release`), and its registration in `Catalogue/*.cs` sits inside `#if NOPE_SINCE_1_7_0`.
`regression.py run` defines that symbol for the **Candidate** variant only (`NopeSinceDefines`,
[`Variants/Variant.targets`](Variants/Variant.targets)), so the Baseline variant, the release, leaves the scenario out.
The report judges it in the candidate alone, says so in the job summary ("Ran in the candidate only") and in the
tables (`ran_in`), and fails a baseline that ran it anyway. That catches a missing or wrong `#if`, nothing more: the
`#if` keeps any scenario out of the Baseline variant, so whether the scenario really needs new API is the reviewer's
to check. A new scenario of released API with a `since` passes, and has no release comparison (bytes, checksum, H,
time) until that release, while its mark and its ceiling still hold; on a scenario the file already had, `since` is
a loosening the Ratchet flags. No gate limits how far ahead `since` may lie, because a limit would refuse a
legitimate case: between the cut and the move, new API arrives with the release after next. Nothing compares it with
a release yet, so the gates are its own: its checksum (the same value twice in its one verify process; there is no
reference value until the release has the API), its zero-allocation mark, and an allocation ceiling, which an
allocating scenario must have (`allocation_ceilings`, at its measured bytes; an exception path gets none and is only
reported). An increase record or a declared trade on it is refused: both compare with the release. Its time has no
ratio. The candidate runs it **apart**: in a verify process of its own (`verify-candidate-since.json`) and in no mixed
process (`--except`; `environment.json` lists it in `since_scenarios`, and the report fails a run that did otherwise).
In the processes that measure the shared scenarios it would run before they are measured, in the warm-up sweeps or
between the rounds, and change what they measure in one role only: a seeded run with `since` on S5 (#182) moved X1's
bytes from 640 to 424 B/op in the baseline, which no longer ran S5 before it (both use `MapSafe`), and reported an
increase that no change had made. That case came from dynamic PGO, which verify now switches off ([Modes](#modes)),
but running apart is what keeps both roles' processes alike in general, and mixed mode's timing fair. Its own bytes
are measured without the shared scenarios before it; when step 5 moves it into the shared processes, check its
verdict in the back-merge run, since a ceiling recorded in the apart process may need a new figure. `dotnet build NOPE.sln` does not define the symbol, so the scenario is compiled and
run by the benchmark job only. When the release that has the API becomes the baseline, the `since` and the `#if` go
([below](#baselinejson), "When a release ships").

The C# sources add the scenarios; [`baseline.json`](baseline.json)'s `catalogue` lists what they must add, in
catalogue order: each id with its kind, its pipeline executions per call (`ops`), its zero-allocation mark, the
compile symbols it needs (A1 to A4: `NOPE_UNITASK`) and, for new API, `since`. The report fails when either variant
measured anything else (the Baseline variant without the `since` scenarios): a scenario removed, renamed, repeated or
added without its entry, an empty catalogue, a changed mark, kind, ops or order. Each verify file records its
variant's whole catalogue in registration order, so a `since` scenario listed in the wrong place fails on its pull
request, although it runs apart, after the others (#186). A lost `NOPE_UNITASK` in `Variants/Variant.targets` drops A1 to A4 from both variants, and that fails too.
Since the list is in `baseline.json`, the ratchet sees a scenario leave or lose its mark.

Every scenario that runs a side-effect-only operator (`Tap`: S1, S4, M1, M2, L1, A1 to A3) folds what the action
wrote into its checksum: the action writes a static (S4: `World.Applied`) that the scenario resets when it starts.
A `Tap` that skipped its action, or ran it twice, changes the checksum. M1.int's pipelines fail in every stage on
some inputs, as S1.90's do: per 1,000 entities, 106 at `Validate`, 87 at `Bind`, 66 at `Ensure`.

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

- **verify**: one process per variant, and one more for the candidate's `since` scenarios, which run apart
  ([The catalogue](#the-catalogue));
- **mixed**: one process per variant, scenario order and pass (the candidate's without its `since` scenarios);
- **isolated**: BenchmarkDotNet, one process per scenario and variant, for the scenarios the baseline has.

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
when the canary says the code is not optimized). The two measurements must agree, in both variants: a scenario
whose bytes differ between them fails the run, since neither number can be trusted (taking the larger of a
baseline's two would raise what the candidate may allocate).

Verify runs with **dynamic PGO off** (`DOTNET_TieredPGO=0`, which `regression.py run` sets for the verify processes
only; the report fails a verify file whose runtime says otherwise, and a mixed file that is not on the default). With
dynamic PGO on, a scenario's exact bytes depend on which scenarios ran before it in its process. X1 (`MapSafe`,
every call throws) read 568 B/op after S5 (`MapSafe`, nothing thrown) and 400 without it on net9.0 (640 and 424 on
net8.0): the profile S5 leaves changes how X1's throw is compiled. With PGO off X1 reads 568 (640) whatever ran
before it, alone too, and every other scenario reads exactly the bytes it reads with PGO on, alone or after the
others, in both variants (#183: local net9.0 runs of both variants with and without S5, and both frameworks in CI).
An allocation gate compares like with like, and the players the library targets (Mono, IL2CPP) have no dynamic PGO.
In those runs no scenario read fewer bytes with PGO off than with PGO on (X1's 568 against 400; the others the same),
so the gate takes the larger figure. The library's zero-allocation claims are still checked with PGO on: the
allocation suite of NOPE.Tests (#72, `Assets/Tests/Suite/Allocation`) runs on net8.0 and net9.0 in the default
configuration, and what verify checks with PGO off is the catalogue's marks. A Unity 7 CoreCLR player
([phase 2](#phase-2-the-players)) may run with dynamic PGO; phase 2 settles the setting its runs use.
Both roles still run the same set of shared scenarios (the `since` scenarios apart): adding or removing a shared
scenario could move another's bytes through other process state, and then it moves them in both roles alike. The
timing modes (mixed, isolated) run the default configuration, PGO on, as CoreCLR applications do.

**mixed** (B-4, call sites shared): one process runs the whole catalogue (without X1, and in the candidate's
processes without its `since` scenarios) plus a calibration loop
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
| Inputs | every result file the run's `environment.json` promises exists and holds what it should: verify done, each verify file with its variant's whole catalogue (and `verify-candidate-since.json` with exactly the `since_scenarios` and the catalogue of `verify-candidate.json`), every process of the mixed plan (`8 × passes` files, each with every timed scenario but the `since_scenarios`, and the calibration loop), `isolated.json` when isolated mode finished; byte counts are integers ≥ 0 (never the `-1` of "not counted"), calls and ops > 0, times finite and > 0; no NaN, Infinity or repeated key | blocking (cannot be judged) |
| Run | the baseline is the release and commit that `baseline.json` pins; the candidate role runs the working tree; verify ran with dynamic PGO off and mixed mode on the default; a pull request's run is never A/A, runs mixed mode and the full settings | blocking |
| Catalogue | both variants ran `baseline.json`'s catalogue (ids in order, kind, ops, zero-allocation mark); the baseline without the `since` scenarios, and none of them; the candidate ran them apart, after the others; each variant's whole catalogue, as its verify file records it, is in `baseline.json`'s order, the `since` scenarios in their place | blocking |
| Checksum | every value in every verify and mixed process equals the baseline's; each variant returns the same value twice | blocking |
| Allocation stability | each variant's two measurements of a scenario agree | blocking |
| Allocation measurement | a scenario not marked zero-allocation on the run's framework whose baseline allocates 0 B there: the measurement or the catalogue is wrong | blocking |
| Zero allocation | on each framework the mark names: candidate 0 B in 64 calls; a baseline that allocates is a catalogue error | blocking |
| Allocation ceiling | candidate B/op at most the scenario's ceiling, when it has one; a `since` scenario that allocates must have one | blocking |
| Allocation increase | candidate B/op > baseline B/op needs a record in `baseline.json` that allows at least the measured B/op | blocking |
| `baseline.json` | the rules below | blocking |
| Isolated mode | a failure of isolated mode (BenchmarkDotNet) is a warning in the summary: it feeds no blocking gate | warning |
| Time | B-4 statistic (mixed) and isolated ratio against 5% and 0.5 ns | advisory |
| Calibration | the calibration loop's ratio within 5% in both orders; otherwise a note that the machine was disturbed | advisory |

A run that cannot be judged stops the report with one `::error` and a job summary that says why; it never shows
"passed" over partial data.

### `baseline.json`

```json
{
  "release": "v1.6.0",
  "commit": "55ad50b07d69b83824b474239301ae9e544ac1bc",
  "catalogue": {
    "S1.100": {"kind": "sync", "ops": 1000, "zero_allocation": true},
    "S6.params": {"kind": "sync", "ops": 1000, "zero_allocation": ["net9.0"]},
    "A1": {"kind": "async", "ops": 1000, "zero_allocation": true, "defines": ["NOPE_UNITASK"]},
    "S8": {"kind": "sync", "ops": 1000, "zero_allocation": true, "since": "v1.7.0"}
  },
  "allocation_ceilings": [],
  "allocation_increases": [],
  "declared": []
}
```

(The catalogue is shortened here, and S6.params's list and S8 show the two forms that the file does not use yet: a
mark on one framework, a scenario for new API. The file lists all twenty scenarios.)

`release` is the last release: the Baseline variant's tag, and what every entry is against. `commit` pins it:
`fetch-baseline` refuses a tag that resolves to any other commit (a release tag never moves, CONTRIBUTING.md), and
the report refuses a baseline built from another one. `catalogue` is the expected catalogue
([above](#the-catalogue)); a `since` must be newer than `release`.

An **allocation ceiling** locks in a gain made during the release cycle. When a pull request makes a scenario
allocate less than the release does, it adds the new figure:

```json
{"scenario": "S5", "against": "v1.6.0", "bytes_per_op": 0, "issue": 123}
```

From then on the report fails when the scenario allocates more than `bytes_per_op`, although that is still no more
than the release (without a ceiling, a later pull request could go back to the release's 97.6 B/op unnoticed). A
pull request that improves the scenario further lowers the number. A ceiling of 0 holds a scenario at zero before
a release can carry the zero-allocation mark. `"framework": "net8.0"` limits a ceiling to one runtime.

A ceiling is a number of bytes, not a ratio, and the workflow takes the newest 8.0.x and 9.0.x patch
(`setup-dotnet`). Most scenarios allocate the same bytes on every patch, but an exception path does not: X1
allocates 640 B/op on .NET 8.0.34 and 568 on 9.0.23, and a servicing update may change that. A servicing update
that changed the bytes under a ceiling would fail both jobs on every pull request at once, until the ceiling (or
the SDK pin) is updated. So **no ceiling on X1**, or on any other exception path; a record (`allocation_increases`)
compares the candidate with the release on the same runtime and is safe.

An **allocation increase** (non-zero-allocation scenarios only; nothing lets a zero-allocation scenario
allocate):

```json
{"scenario": "S6.params", "against": "v1.6.0", "bytes_per_op": 190, "reason": "the array is now copied", "issue": 123}
```

`bytes_per_op` is the most the candidate may allocate; `"framework": "net8.0"` limits a record to one runtime:

```json
{"scenario": "X1", "against": "v1.6.0", "bytes_per_op": 700, "reason": "a larger exception", "issue": 124, "framework": "net8.0"}
```

One entry per scenario and framework: two records, or a record and a ceiling, for the same scenario on the same
runtime are refused (no precedence to guess).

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
target faster by more than the worst case loses (a target that is slower fails, even when the worst case is
faster too), each player's ratio within its bound. M1.int and M2.class are judged by the mixed statistic only,
as worst case or as target. Player entries stay "pending" until phase 2 measures them.

**Under the ratchet.** `check_ratchet.py` judges every change to this file (CONTRIBUTING.md, "Test suite
gates"); loosening it fails the check *Ratchet* unless the maintainer adds the label `ratchet-loosening`:

- `release` moved to a lower version, or `commit` changed while `release` stays (another baseline);
- a scenario removed from `catalogue`, its zero-allocation mark cleared (on one framework: a framework that leaves
  the mark's list clears it there), its kind or its `ops` changed (a lower `ops` shrinks AllocAssert's window and
  changes the scenario), or the order of the scenarios changed (mixed mode runs them in catalogue order; a new scenario
  may go anywhere);
- a `since` raised, added to a scenario that the file already had (the baseline role stops running it), or removed
  while `release` is still older than it (a release move to or past it removes it with no label: the scenario then
  counts for both roles);
- a ceiling raised, or removed while `release` stays;
- an increase record added, raised, widened from one framework to both, or re-pointed (its `against` changed
  while `release` stays: the fix-up of an entry that predates a move is approved again, as the move would have it);
- a declaration added or re-pointed, its `bound` or effective `player_bound` raised, a target or a player removed, a
  player's ratio raised;
- when `release` changes, every increase record and declaration the file keeps: each was approved against the
  previous release, and is approved again against the new one;
- the file deleted.

The ratchet reads the file as strictly as `regression.py` does: a repeated key, NaN or Infinity, a `release` that
is not `vX.Y.Z`, a `commit` that is not 40 lowercase hex digits, an `ops` that is not a whole number above 0, a
`zero_allocation` that is not `true`, `false` or a list as above, or a `since` that is not `vX.Y.Z` fails it as
unreadable, in a new file too. What depends on the release (an `against` that is not `release`, a `since` that is not
newer) only `regression.py` refuses, when the job measures: after a release move, develop's file can hold such an
entry from a pull request that predates the move, and the ratchet, which compares every PR with develop, must still
read it. Adding a scenario (with or without `since`), setting a mark or widening its list, lowering a `since`,
lowering or adding a ceiling and removing a record are tightenings and need no label.

**When a release ships.** The baseline moves on stable releases (`vX.Y.Z`) only. A preview
(`vX.0.0-preview.N`) leaves it on the last stable release: `release` must be `vX.Y.Z`, and the "newer release"
warning ignores previews. The release pull request cannot move it either: the tag is created only after it merges
and the maintainer approves the publish deployment, and `fetch-baseline` refuses a tag it cannot find. So the
release PR into `main`, like every PR before it, is measured against the previous release, which is right: its
changes are the cycle's changes, and its job summary shows `vX.Y.Z`'s bytes per operation in the candidate column.
Once `vX.Y.Z` exists, one commit moves the baseline, pushed to `back-merge/vX.Y.Z` before the back-merge PR merges
(or in a PR into `develop` right after it; CONTRIBUTING.md, release step 5). When a pull request merged into `develop`
after the cut edited `baseline.json`, merge `origin/develop` into `back-merge/vX.Y.Z` first: both sides changed the file
since the cut, and the commit has to see the post-cut entries (otherwise the branch conflicts with `develop`, and the
ratchet cannot merge it).

The entries fall in two groups. Those made before *Prepare release* cut `release/vX.Y.Z` from `develop` are in the
release, which carries their gains and costs. Those made by pull requests merged into `develop` after the cut are
not in the release, and `develop` still carries their changes. This lists the second group, with what each
commit changed:

```sh
git log --oneline -p vX.Y.Z..origin/develop -- dotnet/benchmarks/Regression/baseline.json
```

The commit:

1. sets `release` to `vX.Y.Z` and `commit` to the tag's commit (`git rev-parse vX.Y.Z^{commit}`);
2. removes the entries made before the cut;
3. keeps every entry made after the cut, with `against` re-pointed to `vX.Y.Z`;
4. gives the zero-allocation mark to each scenario that `vX.Y.Z` runs at 0 B, in `baseline.json` and in its
   `Catalogue/*.cs` flag: `true` when it is 0 B on both frameworks, `["net9.0"]` (`ZeroAllocation.On("net9.0")`) when on
   one only (without the mark, the report blocks the release's 0 B on that framework as a measurement or catalogue
   error);
5. removes `since` from each scenario whose `since` is `vX.Y.Z` or older, and its `#if NOPE_SINCE_...` in
   `Catalogue/*.cs`: the release has the API, and the scenario counts for both roles from now on. The tooling does
   not read a stale `since` as absent: `regression.py` refuses a `since` that is not newer than `release`, because the
   release may not have the API after all (a pull request merged after the cut brought it, and it ships with the next
   release; then raise `since` to that release instead, which needs the label). Removing it needs no label. A
   ceiling made for such a scenario before the cut goes with the other pre-cut entries (step 2).

Why step 3, in the two cases it covers:

- **(a) A cost after the cut.** A post-cut pull request recorded S5 at 97.6 + N B/op against the last release. Had
  the move dropped the record, the back-merge PR's own run (`develop` with the release, against `vX.Y.Z`) would find
  S5 N B/op above `vX.Y.Z` with no record, and both required checks would fail on it. Kept and re-pointed, the
  record lets it pass. The ratchet judges every increase record and declaration kept across a move as new, so the
  back-merge PR needs `ratchet-loosening`: the maintainer approves each cost again, against the new release. If the
  maintainer does not, the post-cut change that costs the bytes is reverted on `develop` first.
- **(b) A gain after the cut.** A post-cut pull request brought S6.params to 0 B/op and added a ceiling of 0.
  `vX.Y.Z` does not hold that gain. The ratchet lets ceilings go when `release` moves up, so it would not stop the
  move from dropping this one, and a later pull request could lose the gain unnoticed. Kept and re-pointed, the
  ceiling needs no label.

The back-merge PR's job summary checks the result. A ceiling noted "locks nothing in" is one the release already
holds; a scenario whose verdict is *less* without a ceiling is a gain the release does not hold (a post-cut pull
request lowered or removed an older entry) and gets a ceiling at the measured figure; a kept record whose scenario's
verdict is not *recorded* is no longer needed. Fix those with another commit on `back-merge/vX.Y.Z` before the
merge: there the release still moves, so dropping a ceiling needs no label (adding one never does).

Until the move, `fetch-baseline` warns on every run that a newer stable release exists.

**After the move lands on `develop`**, merge `develop` into every open pull request that touches `baseline.json`.
Such a pull request was measured against the previous release, and `develop` does not require branches to be up to
date, so it could still merge cleanly with an entry against the previous release (or a `since` that the release
reached), and `develop`'s file would be invalid. Merged with `develop`, its own run fails on that entry until it is
re-pointed. If one slips through anyway, pull requests that do not touch the suite stay green: the committed file is
checked when the job measures (`check-baseline`, then `report`), not in the self-test step that every pull request
runs ([CI](#ci)); every pull request that measures fails with the entry named, until a pull request fixes it. That
pull request needs the label `ratchet-loosening` when it re-points an increase record or a declaration: the Ratchet
counts a changed `against` as an entry approved again, as the move itself does.

### Tables

`report --tables DIR` writes `regression-<framework>[-aa].json` and `.md`. The JSON (schema 2; the committed
tables of #178 are schema 1, without `warnings` and ceilings) is what #86 and the README (#92) read:
`environment` (the environment line: runtime, OS, CPU, runner, candidate commit and PR head, baseline release and
commit, passes, the state of each mode; `runtime.tiered_pgo` is the setting the times ran with, `default`, or null
when no timing mode ran, and `verify_tiered_pgo` the one the bytes ran with, `0`), `scenarios` (per scenario:
checksums, B/op of both variants, the ceiling and the verdict, the mixed statistic with both orders' ratios and times,
the isolated medians with intervals), `calibration`, `declared`, `blocking`, `warnings`, `notes`. The raw files of
every process are next to it in the run directory (`environment.json`, `verify-*.json`, `mixed-*.json`,
`isolated.json`, BenchmarkDotNet's own reports under `bdn/`).

The raw files live in the CI artifact, for 90 days; [`results/`](results) keeps only the tables, which is what the
noise floor is computed from (`noise --identical`). The per-pass process medians are in the raw files only: a
later change to the statistic is re-evaluated on new runs, not on these.

## CI

[`.github/workflows/benchmark-regression.yml`](../../../.github/workflows/benchmark-regression.yml), job
*Benchmark regression, CoreCLR (net8.0)* and *(net9.0)*, on `ubuntu-latest`:

- **Pull requests into develop and main.** The job always runs and never skips under its name: *Benchmark
  regression, CoreCLR (net8.0)* and *(net9.0)* are required checks on both branches. Its scope step measures
  when the change touches `Packages/Unity-NOPE/Runtime/`, this folder (with its lock files and
  `Variant.targets`), `AllocAssert.cs`, the workflow, or a file that MSBuild, NuGet or the SDK read on the way to
  the suite (`Directory.Build.props`/`.targets`/`.rsp` and `Directory.Packages.props`, `global.json`,
  `NuGet.config`, `.editorconfig` and `*.globalconfig`, at the root, in `dotnet/` and in `dotnet/benchmarks/`);
  otherwise it reports "not measured" in under a minute. Only an explicit `run=false` skips: a scope step that
  wrote no output measures.
- **Manual runs** (`workflow_dispatch`, from the default branch): `aa` for an A/A run, `passes`.
- Steps: the script's tests, `check-baseline`, `fetch-baseline`, locked restore, `run`, `report` into the job
  summary, and the run directory with the tables as the artifact `benchmark-regression-<framework>[-aa]-attempt<n>`.
  The script's tests run on every pull request, before the scope step, so they read nothing of the committed data that
  a release move can invalidate: `baseline.json`'s validity depends on the release it names (each `against`, each
  `since`, the marks against the records), so `check-baseline` judges it when the job measures, and `report` again.
  The tests do compare the catalogue source with `baseline.json`'s catalogue (ids, marks, `#if` symbols), which step 5
  of a release changes in both files at once.
- What fails the job: a blocking gate, a run that cannot be judged, a failed build, verify or mixed process.
  A failed isolated mode does not: it is a warning in the summary and the log, and its times are missing.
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

The committed tables, and so the floor's M1.int rows, predate commit 231d801, which made M1.int's `Bind` and
`Ensure` fail on some inputs (per 1,000 entities, 106 failures at `Validate`, 87 at `Bind`, 66 at `Ensure`; before,
`Ensure` never failed and `Bind` took the same path on every call of a pipeline). Those rows describe the old
pipeline. Measuring the floor again takes three A/A runs per framework (about half an hour of CI and a temporary
workflow change: `workflow_dispatch` runs from the default branch, `main`, which gets this workflow with the next
release), so it waits for the next change to the settings or to the timed scenarios (#182 kept this note for that
reason). The checksums in
those tables are the old catalogue's too (the `Tap` fold changed them); the floor does not use checksums.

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
