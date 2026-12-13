# Regression benchmarks (#97)

Measures a change against the last release, from one scenario source, by the rules of
[docs/design/07-benchmark-methodology.md](../../../docs/design/07-benchmark-methodology.md) (B-1 to B-8, 7.3).
Phase 1 is CoreCLR (.NET 8 and 9), on every pull request. Phase 2 runs the same source in Unity players: Mono and
IL2CPP nightly, IL2CPP *Master* and the Unity 7 CoreCLR player before a release ([Players](#players-phase-2)).
The CFE head-to-head (#86) and the README numbers (#92) reuse the catalogue, the harness, the player runner and
the tables.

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
Harness                ScenarioCase, the catalogue interface, the mixed-mode runner, the variant loader, the raw
                       files' writer (RawResult), the scenario selection (CaseSelection); no NOPE, no CoreCLR-only
                       API: the players compile it too
Host                   the CoreCLR process: verify | mixed | isolated, one variant per process
Player/Runtime         the player's entry point: verify | mixed, one variant per player, refuses unoptimized code
Player/Editor          builds one release player per variant for a player configuration
tools/regression.py    fetches the baseline, starts the processes in the documented orders, applies the gates
tools/players.py       generates the players' Unity project, builds and runs the players, their report and CI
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
| S5 | MapSafe, nothing thrown | yes | the try/catch path when nothing throws |
| S6.tuple, S6.params | CombineValues of 3 results (tuple), of 6 (params array) | tuple: yes | arities, the params array |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | yes | Maybe |
| M1.int, M2.class | 16 distinct pipelines per combinator, distinct lambdas, `Result<int, enum>` and `Result<class, string>` | yes | B-4 rule 2: no delegate target dominates the PGO profile |
| F1 | 75% failures: MapError, OrElse, Ensure, MapError, OrElse | yes | the failure path, recovery |
| L1 | 13 steps on `Result<int, enum>` | yes | long chains |
| C1 | Maybe to Result to Maybe to Result | yes | conversions |
| A1, A2, A3 | async (UniTask): source completed, source pending, one real await mid-chain | yes | the async paths of #82 |
| A4 | async MapSafe, source completed | yes | |
| A5 | A1 with a CancellationToken that Bind, Ensure and Tap take as their state (`since` v1.8.0) | yes | the state-passing overloads of the async shapes (#105, #212): a token without a closure |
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
the release does not have needs two things in one commit: its entry says `"since": "v1.8.0"` (the release that brings
the API, newer than `release`), and its registration in `Catalogue/*.cs` sits inside `#if NOPE_SINCE_1_8_0`.
`regression.py run` defines that symbol for the **Candidate** variant only (`NopeSinceDefines`,
[`Variants/Variant.targets`](Variants/Variant.targets)), so the Baseline variant, the release, leaves the scenario out;
`players.py setup` does the same for the players ([Players](#players-phase-2)).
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
The players run it the same way (#189).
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
compile symbols it needs (A1 to A5: `NOPE_UNITASK`) and, for new API, `since`. The report fails when either variant
measured anything else (the Baseline variant without the `since` scenarios): a scenario removed, renamed, repeated or
added without its entry, an empty catalogue, a changed mark, kind, ops or order. Each verify file records its
variant's whole catalogue in registration order, so a `since` scenario listed in the wrong place fails on its pull
request, although it runs apart, after the others (#186). A lost `NOPE_UNITASK` in `Variants/Variant.targets` drops A1 to A5 from both variants, and that fails too.
Since the list is in `baseline.json`, the ratchet sees a scenario leave or lose its mark.

Every scenario that runs a side-effect-only operator (`Tap`: S1, S4, M1, M2, L1, A1 to A3, A5) folds what the action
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

**Baseline** is the release in `baseline.json` (now `v1.7.0`). `regression.py fetch-baseline` runs
`git archive` of the tag into `Variants/Baseline/obj/source/` (git-ignored), fetching the tag first when the
checkout lacks it (`git fetch --depth=1 origin +refs/tags/v1.7.0:refs/tags/v1.7.0`, which a shallow CI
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
configuration, and what verify checks with PGO off is the catalogue's marks. The players are not held to this
setting ([Players](#players-phase-2)): Mono and IL2CPP have no dynamic PGO, and the Unity 7 CoreCLR player runs on its
runtime's default (`players.py` sets no `DOTNET_TieredPGO`), since allocation is advisory in the players (B-6) and
checksums do not depend on the profile.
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
  "release": "v1.7.0",
  "commit": "5d68f381e1d0d74404a446edac6ec2d7b3313505",
  "catalogue": {
    "S1.100": {"kind": "sync", "ops": 1000, "zero_allocation": true},
    "S6.params": {"kind": "sync", "ops": 1000, "zero_allocation": ["net9.0"]},
    "A1": {"kind": "async", "ops": 1000, "zero_allocation": true, "defines": ["NOPE_UNITASK"]},
    "S8": {"kind": "sync", "ops": 1000, "zero_allocation": true, "since": "v1.8.0"}
  },
  "allocation_ceilings": [],
  "allocation_increases": [],
  "declared": []
}
```

(The catalogue is shortened here, and S6.params's list and S8 show the two forms that the file does not use yet: a
mark on one framework, a scenario for new API. The file lists all twenty-five scenarios.)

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
as worst case or as target. A player's own run (`report --player`, [Players](#players-phase-2)) evaluates each
declaration on that player with the B-4 statistic and shows the recorded `ratio` next to the measured one.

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

## Players (phase 2)

The same `Catalogue/` and the same `Harness/` run in Unity players, one variant per player, in the orders of B-4
(B-5: the configurations differ, and one runtime's numbers do not predict another's). The players write the raw
files of the CoreCLR host, so one report reads both.

| Configuration | Player | When | Time gate |
|---|---|---|---|
| `mono` | Mono, Unity 6000.0.85f2 | nightly; any branch on request | 10%, advisory (see [noise floor](#the-players-noise-floor)) |
| `il2cpp-release` | IL2CPP *Faster runtime*, compiler configuration *Release* | nightly; any branch | 10%, **blocking** on what a second build confirms ([#188](#the-time-gate-188)) |
| `il2cpp-master` | IL2CPP *Faster runtime*, *Master* | before a release | 10%, advisory (see noise floor) |
| `il2cpp-smaller` | IL2CPP *Faster (smaller) builds*, *Release* | before a release | informational |
| `unity7-coreclr` | Unity 7 (7000.0.0a23) CoreCLR | before a release, on a workstation | 10%, advisory (no CI floor) |

What blocks, in every configuration: a checksum that differs from CoreCLR's for any scenario in any process (B-3),
a player that refuses to report because code under test was compiled without optimization (P-13), and a run that
cannot be judged (a file missing or malformed, a development player, a player whose backend, IL2CPP compiler
configuration or Unity version is not its configuration's, a player that holds another variant's assembly (the
one-variant check, below), a CoreCLR reference from another commit). The 10% time gate (7.3) blocks only where the
committed noise floor allows it (below): today on IL2CPP *Release*, on a slowdown of the fastest processes that an
independent build on another runner shows too ([#188](#the-time-gate-188)). In the other configurations a slower
scenario is a warning. Allocation is advisory (B-6).

### How a player is made

```
Player/Runtime/PlayerMain.cs         -regressionMode verify|mixed: the entry point ([RuntimeInitializeOnLoadMethod])
Player/Runtime/FrameSliced.cs        the frame-sliced mode (-regressionFrames), the mode CI runs (#202)
Player/Runtime/PlayerExit.cs         how every process quits: a few frames after its file is written (#192)
Player/Runtime/PlayerEnvironment.cs  the build facts and the `runtime` object of every raw file
Player/Editor/RegressionPlayerBuild.cs  one release player per variant, for one configuration
tools/players.py setup               generates the Unity project (git-ignored, Player/obj/Unity)
```

`players.py setup` asks MSBuild what each variant project compiles (`dotnet msbuild -getItem:Compile
-getProperty:DefineConstants ...`, Release, with the `NopeSinceDefines` that `regression.py run` passes to the CoreCLR
build) and writes it as a Unity assembly: the same files (the release's or the working tree's `Runtime/**/*.cs` and
`Catalogue/**/*.cs`), the same defines (`NOPE_UNITASK`, and in the Candidate the `NOPE_SINCE_*` symbols of
`baseline.json`'s `since` scenarios, in a `csc.rsp`), C# 9, and the same `AssemblyMetadata` (`NopeVariantSource`,
which names the release and its commit). The harness and the player's own two folders join them. So a variant is still
one project file (`Variants/<Name>`), and there is no second list of sources to keep in step. The baseline's sources
must be on disk first (`regression.py fetch-baseline`); a variant that compiles the stub `Missing.cs` is refused.

Both variants live in one project. Each variant's asmdef has the define constraint
`NOPE_REGRESSION_VARIANT_<NAME>`, and each build sets only its own (`BuildPlayerOptions.extraScriptingDefines`),
so a player holds exactly one NOPE. `players.py run` checks that before it starts a player: the assemblies in the
build's `Managed/` folders (`<product>_Data/Managed` for Mono and CoreCLR; for IL2CPP the ones it converted,
`<product>_BackUpThisFolder_ButDontShipItWithYourGame/Managed`) must include `NOPE.Regression.<its variant>` and no
other variant, and the variant must be the one `build.txt` names. Not `ScriptingAssemblies.json`: when one Editor
session builds both players, the second player's list still names the first one's variant. It
records what it found in `environment.json` (`builds.<role>.regression_assemblies`), the report refuses a run
without that record, and `Variant.RequireAlone` checks the loaded assemblies again at run time. `link.xml` keeps
the variants, the harness and the attributes read before measuring (IL2CPP strips with *Minimal*, Mono not at
all).

UniTask comes from the repository's `Packages/manifest.json` (2.5.11, OpenUPM); the CoreCLR host compiles against
NuGet's 2.5.10, the newest there. The catalogue uses API common to both. A variant's NuGet package becomes a Unity
package through `UNITY_PACKAGES` in `players.py`; an unknown package fails the setup.

The Editor method writes `build.txt` next to each player (configuration, variant, Unity version, backend, IL2CPP
compiler configuration and code generation, stripping, the Editor's code optimization, additional compiler
arguments and scripting defines, the variant's defines from its `csc.rsp`, result, build time, size) and the same
facts into the player's `StreamingAssets`, which the player checks against what it finds at run time. The report
checks the variant's defines too: the Candidate's `NOPE_SINCE_*` symbols must be `environment.json`'s
`since_defines`, and the Baseline has none (otherwise setup read another `baseline.json` than run did, and the run
cannot be judged); and `since_defines` must be the symbols that `baseline.json`'s `since` gives (a blocking line
otherwise).

### What a player does

`players.py run` starts each player the way `regression.py run` starts the host: verify for each role, then the 24
mixed processes of B-4 (`regression.mixed_plan`, the same file names). The candidate runs `baseline.json`'s `since`
scenarios apart, as on CoreCLR: `-regressionExcept` leaves them out of its verify and mixed processes, and one more
verify process runs them alone (`-regressionScenarios`, `verify-candidate-since.json`); `environment.json` records
`since_defines` and `since_scenarios`. The selection is the CoreCLR host's code (`Harness/CaseSelection.cs`). An
option that takes a value but is the last argument fails the launch with exit 1, so `-regressionExcept` without ids
never runs the whole catalogue. Before it measures, a player refuses to report, exits with 3 and writes a `refused` file with its reasons, when:

- the variant, the harness, the entry point or UniTask was compiled without optimization:
  `DebuggableAttribute.IsJITOptimizerDisabled`, failing closed when the attribute is missing (P-13);
- it is a development player, or its backend or Unity version is not the one its build facts name.

`players.py run` stops at a refusal, and the report fails with the reasons. The report checks P-13 again from the
`runtime` object of every verify and mixed file: it must list exactly the measured assemblies, `NOPE.Regression.
<the file's variant>` (the NOPE runtime and the catalogue, which `setup` compiles into one assembly, as MSBuild
compiles them into one CoreCLR project), `NOPE.Regression.Harness`, `NOPE.Regression.Player` and `UniTask`
(`MEASURED_ASSEMBLIES` in `players.py`), each with `DebuggableAttribute` modes that do not disable optimization.
An empty list, a missing or extra assembly, or an empty mode blocks. A variant whose code calls another assembly
names it with `[assembly: AssemblyMetadata("NopeMeasuredAssembly", "<name>")]`, and the player checks that one too
(#86's CFE variant does; the regression variants name none). Shown on Unity 7000.0.0a23: a CoreCLR
player built in batch mode without `-releaseCodeOptimization` reports `Default, IgnoreSymbolStoreSequencePoints,
EnableEditAndContinue, DisableOptimizations` for all four assemblies and refuses; with the flag it reports
`IgnoreSymbolStoreSequencePoints` and measures. Unity 6 compiles a release player's scripts with optimization.

Verify mode checks each checksum twice and measures allocation (B-6): after 16 warm-up calls and a full
collection, `GC.CollectionCount(0)` and `GC.GetTotalMemory(false)` around 256,000 operations (6,400 for the
exceptional scenario), twice. The players have no exact byte counter
(`GC.GetAllocatedBytesForCurrentThread` aborts an IL2CPP player of 6000.0.85f2), so allocation is reported, never
gated: exact B/op stays on CoreCLR. The runtimes differ: Mono collects (S4: about 430 collections), IL2CPP's
incremental collector grows the heap instead (S4: 87 MB, no collection counted). The report notes, as advisories:
a scenario that is zero-allocation on CoreCLR but shows a collection or more than 8 KB of heap growth (one heap
block or allocation context) in a player; a candidate that allocates where the release did not; a candidate with
more collections than the release (by 10% and at least 3).

**Frame-sliced mode** (#86 phase 2, #202). Every player run is frame-sliced: `players.py run` runs every process at
most `FRAMES` (65,536) operations per frame (`-regressionFrames N`; `Player/Runtime/FrameSliced.cs`) and lets the
player loop run between slices: the same checksums, the same two allocation measurements (after 16 warm-up frames and
a full collection, across the sliced frames), and mixed mode's warm-up, pause and rounds with each round's time summed
over its slices, never over the frames between them. The mode is players.py's default, not an argument of the
workflow, because the scheduled nightly runs the default branch's workflow file against `develop`'s players.py: an
argument would reach the nightly only with a release. `run --frames N` runs another slice; `run --tight` runs each
verify measurement and each mixed round in one frame, as the CoreCLR host does, which was the players' mode until
#202. `environment.json` records `frame_slice_ops` (`null` in the tight loop), and so does each raw file of a
frame-sliced process (a tight-loop raw file has no such key). The report blocks a run any of whose processes did not
run the mode `environment.json` records, the candidate's `since` process (`verify-candidate-since.json`) included, and
notes the mode. A table, a sample and a floor entry carry `frame_slice_ops`; the floor of a configuration is measured
in `FRAMES` once a sample of that mode exists (the tight loop's otherwise), and a time gate is advisory when its floor
describes another mode than `FRAMES`, or the run another mode than its floor (a local `--tight` run). A confirmation
refuses a first run of another mode. The head-to-head players always run frame-sliced.

Why (#202): UniTask returns its pooled runners at the end of a frame (positioning.md 8.2, trap 2), so on IL2CPP a
UniTask scenario run in one frame rents a new runner for every suspended method of every operation, from a pool that
never refills. Run 49089834997 ran the same A/A builds in both modes, one after the other on one runner each (B/op is
the heap growth of verify; ns/op the fastest process of mixed mode):

| Row | IL2CPP *Release*, tight loop | IL2CPP *Release*, 65,536 per frame | Mono, tight loop | Mono, 65,536 per frame |
|---|---|---|---|---|
| A2 (source pending) | 2,086 B/op, 2,770 ns | **0** B/op, **2,112** ns | 0 B/op | 0 B/op, 1.00 of the tight loop |
| A3 (one real await) | 896 B/op, 1,413 ns | **0** B/op, **1,114** ns | 0 B/op | 0 B/op, 0.99 |
| A1, A4 | 0 B/op, 168.6 and 78.1 ns | 0 B/op, 168.7 and 78.1 ns | 0 B/op | 0 B/op, 0.99 and 1.00 |
| the other rows of mixed mode | | median 0.999 of the tight loop (0.989 to 1.119) | | median 1.001 (0.957 to 1.011) |

In one frame, A2 and A3 measured UniTask's allocation too (about 660 and 300 ns of every operation, 31% and 27% of
their frame-sliced time), so a slowdown of NOPE's code showed as a smaller ratio: 15% of A2's frame-sliced time is
11.4% of its tight-loop time. The runner was a Xeon Platinum 8573C (IL2CPP) and an AMD
EPYC 9V74 (Mono); a second frame-sliced pass on the same runner gave the same figures (A2 2,134 ns, A3 1,116 ns; the
other rows 0.993 to 1.115). One row of IL2CPP moved by more than 2.1%: P1.closure, which allocates a closure per call,
1.119 (360 against 322 ns; 1.115 in the second pass, 1.066 at 4,096 per frame), so the floor is measured in the mode the
gate compares. Slices of 4,096 and 1,024 operations removed the allocation as well, but moved the other rows more
(medians 1.004 and 1.011; at 4,096 S1.100 reached 1.118, and at 1,024 S6.params reached 1.146, S4 1.222 and P1.closure
1.256). A Linux player that runs frames needs an X display,
even with `-nographics`: without one both head-to-head players crashed in their first frame (SIGSEGV, run
48651046428). Since #192 that holds for `--tight` too, which runs a few frames before it quits (below). So
`players.py run` starts each player under `xvfb-run --auto-servernum` on Linux when there is no `DISPLAY` and
`--launcher` gives no other prefix, records it as `launcher` in `environment.json`, and refuses to start a player
when there is neither a display nor `xvfb-run` (#298). The display does not depend on the workflow: the scheduled
nightly runs develop's `players.py` with the default branch's benchmark-players.yml, and v1.7.0's passed no
`--launcher`, so every player of the nightly of 2026-12-13 (run 49082763394) crashed after its complete output, in
the frames before it quits (exit -11), and the run failed.

**How a player quits** (#192). The tight loop used to call `Application.Quit` in the frame that measured, before the
player loop had run a frame, and about one process in twelve then crashed while the player shut down, after its file
was complete: `Received signal SIGSEGV (11) - code:1 errno:0 addr:0x20` (IL2CPP) or `Got a SIGSEGV while executing
native code` (Mono), on a thread of `UnityPlayer.so` other than the main one, with the same frames every time. That was
225 of 2,782 processes in the 58 runs of 2026-12-09 to 12-12 (IL2CPP Release 10.5%, Master 10.7%, Faster (smaller)
builds 8.0%, Mono 4.7%), in both roles, in verify and mixed processes. The exit code was mostly 0, so most of those
runs passed. The frame-sliced players, which quit from a coroutine after frames, never crashed. Now every process ends in
`Player/Runtime/PlayerExit.cs`: its file is written as before, then the player loop runs ten frames in which nothing is
measured, then the player quits with its code. `players.py run` still counts what the logs say: `environment.json`
records `player_processes` and `shutdown_crashes` (each crash's file, exit code, line, and whether it came after the
process's complete output: its last line of output and its file written; only such a crash is called one while it
shut down), the report shows the count (a warning when there is one, a note when there is none), and a run that stops
on an exit code other than 0, or on an exit 0 without its file, names the crash. A Mono player that crashed without an
X display printed a third line, `Caught fatal signal - signo:11` (#298), which counts as well. Any exit code other
than 0 still fails the run (through `xvfb-run` a signal is 128 plus its number, 139 for SIGSEGV), and nothing is
retried.

### The report

```sh
python3 dotnet/benchmarks/Regression/tools/regression.py run --framework net9.0 --out /tmp/coreclr --skip-mixed --skip-isolated
python3 dotnet/benchmarks/Regression/tools/regression.py report /tmp/coreclr --player /tmp/players-mono [--player ...] --tables DIR
```

The first argument is the CoreCLR run of the same commit whose verify files hold the reference checksums. It must
not be an A/A run, both of its roles must hold the same scenarios, and each checksum must have been stable;
otherwise the run cannot be judged. The report has the phase 1 layout with the player's environment line (Unity version, backend, configuration and
IL2CPP compiler configuration, code generation, stripping, GC mode, OS, CPU, runner, commits and the candidate's
`NOPE_SINCE_*` symbols, passes), a table of
checksums and allocation, and the time table: B-4's statistic and the gate's (*Fastest processes*, below), with
each row's bound (10%, or a declared worst case's `player_bound`); a row is marked by the gate's. Declared worst
cases and cross-runtime trades in `baseline.json` are evaluated on the player whose name they use (`mono`,
`il2cpp-release`, `il2cpp-master`, `unity7-coreclr`), with the gate's statistic. `--tables` writes
`players-<config>[-aa].json` and `.md`; with `--confirm-of FIRST.json` (one `--player`) the run confirms the first
run of that table, and the tables are `players-<config>[-aa]-confirmation.*`.

Two rules of the CoreCLR suite (#182) work differently here. Verify on CoreCLR runs with `DOTNET_TieredPGO=0`; the
players are not held to it: Mono and IL2CPP have no dynamic PGO, and the Unity 7 CoreCLR player runs on its runtime's
default (`players.py` sets no `DOTNET_TieredPGO`), which is enough while allocation is advisory here (B-6); the
checksums do not depend on the profile. The CoreCLR reference still is held to it, since `regression.py run` makes
it. A zero-allocation mark that holds on some CoreCLR frameworks only (`["net9.0"]`) is read and shown
with its frameworks; allocation stays advisory in the players.

Two rules are the same. Each player verify file records its variant's whole catalogue in registration order (#186),
written by the CoreCLR host's code (`Harness/RawResult.Catalogue`) and read by its reader, so a file without it cannot
be judged and an order other than `baseline.json`'s blocks. And a `since` scenario runs in the candidate only (#189):
the report reads `verify-candidate-since.json` with the CoreCLR report's checks (`regression.read_verify`: the role,
variant, source, runtime and catalogue of `verify-candidate.json`, exactly the `since_scenarios`), fails a run that did
not run them apart or whose baseline ran one, and judges such a scenario by its checksum, which must equal the CoreCLR
candidate's (the reference run has it from its own process apart). Its row says "— (not in it)" in the release's
column and has no time.

### The time gate (#188)

B-4's statistic takes, per cell (scenario order, variant order, role), the median over the passes of each process's
median, and per scenario order the geometric mean over the two variant orders. On the hosted runners it moved past
the gate in runs of the same code, for two reasons that the 46 runs of the same code downloaded for #188 (15 Mono,
12 IL2CPP *Release*, 11 *Master*, 8 *Faster (smaller) builds*; AMD EPYC 7763, 9V45 and 9V74, Intel Xeon 8573C and
6975P/6973P) show apart:

- **Slow processes.** Now and then a whole process runs 20% to 100% slower: S6.params cells of 60 ns against 82 to
  101 ns, P1.closure 190 against 395 ns, S3 113.6 against 137 and 170 ns. Two slow passes of three move a cell's
  median. Nothing makes a process faster than its code, so the gate compares **the fastest process of each role**:
  per scenario order, the minimum over every pass and both variant orders, candidate over baseline; the worse order
  decides (`players.py` `GATE_STATISTIC`; the table's *Fastest processes*). In those 12 IL2CPP *Release* runs it
  stayed below 1.042 upwards; B-4's statistic reached 1.097.
- **A build's own bias.** In run 48434852762 (EPYC 7763) L1 measured 0.837 because that run's baseline player was
  slow: 117.8 ns, where the same v1.6.0 code took about 98 ns in 15 other runs on that CPU and the run's candidate
  97.5 ns. Every process of that build is slow, so no statistic of one run can tell it from a change; about one build
  in 70 did this. A second build can. So on IL2CPP *Release* (`CONFIGS` `confirm`) a time failure of the player job
  is **confirmed** by an independent build on another runner, and blocks only when both runs show it.

How a run goes ([`benchmark-players.yml`](../../../.github/workflows/benchmark-players.yml)): the player job reports
its time failures as *to be confirmed* (warnings, and `to_confirm` in its table). *Time failures to confirm* reads
that table (`players.py confirm-needed`, from the newest attempt that has it); when it lists failures and the first
run failed nothing else, *Confirmation (il2cpp-release)* builds both players again, runs them as the player job did,
and reports with `--confirm-of` the first table: a failure both runs show blocks, and its line gives both runs'
figures; one the second run does not show is a note ("not confirmed"); one only the second run shows is a warning. A
missing or unreadable first table fails the check, so a time failure never passes unconfirmed. Re-running a failed
confirmation is a third independent build: a slowdown fails it again. Mono and IL2CPP *Master* have no confirmation
run, so one run would decide, and their gates stay advisory.

What the fastest process cannot see: a slowdown that only some processes show. A slowdown of every call moves every
process; one that comes in bursts longer than a round, or with some state of a process, moves B-4's statistic, which
the table shows next to the gate's, but not the fastest processes.

**Proof, on top of #192's shutdown fix** (in the tight loop, before #202). Five runs of IL2CPP *Release* with a 15% slowdown seeded into the
candidate's S3, L1, A2 and P1.closure (3 of every 20 calls run twice; a commit that was never merged) blocked S3, L1
and P1.closure in all five: the player job listed them (1.114 to 1.494 on the fastest processes), and the
confirmation, on another runner, showed them again (1.109 to 1.355). A2 never reached the gate, which is right for
that seed. A2 runs 1 to 4 calls per 10 ms round, so the seed slowed whole rounds in bursts rather than every call,
and half of the candidate's processes ran at the baseline's speed (run 49058637651: 2,034 to 2,094 ns, the other half
2,697 to 3,369 ns). The 20 unseeded rows of those runs run the same code in both roles over 10 independent builds on
5 CPU models. What a run's two builds both showed stayed within 0.945 to 1.018. One build reached 1.137 once:
S6.params, whose garbage collections make about half of its catalogue-order processes slow, and all six of that
build's candidate processes were slow. Its confirmation cleared it. The seed also moves code of the candidate's
assembly: M1.int measured about 0.945 on both AMD 9V models and S1.50 about 1.05 on the Xeon 6973P in every build.
An A/A run on top of #192 (49067441812, Xeon 6975P; none of its 26 player processes crashed) stayed within 0.994 to
1.004 on the fastest processes, while B-4's statistic reached 1.190 (P1.closure). It is not among the floor's samples:
it would widen B-4's recorded range, which is the maintainer's call (the Ratchet). With it, the gate's floor would stay
0.993 to 1.025 (28 pairs on 5 CPU models).

### The players' noise floor

Measured on `ubuntu-latest` (4 cores) with the settings of CI, from runs in which both roles ran the same code. On a
perfect machine every ratio would be 1.00. Mono and IL2CPP *Release* are measured frame-sliced at `FRAMES` (65,536
operations per frame), as CI runs them (#202): four A/A runs of v1.7.0 (the release player in both roles), the
diagnostic 49089834997 (its main tables; its second frame-sliced pass is not a sample) and 49109307542, 49109314559,
49109321373, on AMD EPYC 7763 and 9V74 and Intel Xeon Platinum 8573C (Mono) and AMD EPYC 9V74 and Intel Xeon Platinum
8573C and 6975P-C (IL2CPP *Release*); none of their 208 player processes crashed. An A/A run uses one build in both
roles, so this floor has no difference between two builds of the same code; for IL2CPP *Release* the confirmation, an
independent build, covers that ([#188](#the-time-gate-188)). IL2CPP *Master* and *Faster (smaller) builds* keep the
tight loop's floor (below) until a pre-release A/A run measures them frame-sliced: until then their gates are advisory
or informational for that reason as well.

| Configuration | Mode | Runs | Mixed, B-4 statistic | 90% of rows within | The gate's statistic (#188) | 90% of rows within | Time gate (7.3) |
|---|---|---|---|---|---|---|---|
| `mono` | 65,536 per frame | 4 | 0.973 (A1) to 1.071 (A1) | ±1.2% | 0.976 to 1.026 (S6.params), single runs | ±1.2% | **advisory**: no confirmation run |
| `il2cpp-release` | 65,536 per frame | 4 | 0.941 (P1.closure) to **1.182** (S6.params) | ±1.8% | **0.994 to 1.009** (A3), what both runs of 6 pairs show | ±0.2% | **blocking** |
| `il2cpp-master` | tight loop | 4 | 0.965 to **1.215** (S5) | ±2.0% | 0.988 to 1.034 (S1.100), single runs | ±1.8% | **advisory**: no confirmation run, and a floor of the tight loop |
| `il2cpp-smaller` | tight loop | 1 | 0.995 to 1.149 (S5) | ±1.9% | 0.996 to 1.031 (S1.50), single runs | ±2.4% | informational (B-5) |

B-4's statistic of IL2CPP *Release* reaches 1.182 on S6.params in catalogue order in 49109307542 (80.6 against
68.2 ns), whose fastest processes gave 0.9995 and whose reversed order gave 1.002: the processes that S6.params's
garbage collections make slow (#188), which the gate's statistic does not read. With Mono's A1 at 0.973 (49109321373,
AMD EPYC 7763), the frame-sliced floor widens three of B-4's figures against the tight loop's (IL2CPP *Release*
0.837 to 1.097 and ±1.7%, Mono 0.974 to 1.120), a loosening under the Ratchet (`ratchet-loosening`, #202), while the
statistic the gate compares narrows from 0.993 to 1.025 (±0.6%) to 0.994 to 1.009 (±0.2%).

The tight loop's floor was measured on the pull request that added the players (AMD EPYC 7763, 9V45 and 9V74 and an
Intel Xeon Platinum 8573C machine): three A/A runs of v1.6.0 (48412666217, 48412672785, 48412679689) and the runs of
the candidate against v1.6.0 while the working tree's runtime was v1.6.0's, which compare two players built
separately from identical sources (nightly suite: 48408772368, 48412652639, and for IL2CPP *Release* the later
48434852762 and 48440449303; pre-release suite: 48412658371). Run 48408772368 failed one gate, a CoreCLR reference
from another commit (the workflow then checked out the branch by name, fixed since); its player code was the final
one, so its times count. Its figures for Mono and IL2CPP *Release*, which no longer decide:

| Configuration | Runs | Mixed, B-4 statistic | 90% of rows within | The gate's statistic (#188) | 90% of rows within |
|---|---|---|---|---|---|
| `mono` | 5 | 0.974 to **1.120** (S1.50) | ±3.1% | 0.964 to **1.099** (A1), single runs | ±3.6% |
| `il2cpp-release` | 7 | **0.837** (L1) to 1.097 (S3) | ±1.7% | 0.993 to 1.025 (M1.int), what both runs of 21 pairs show | ±0.6% |

[`results/players/noise-floor.json`](results/players/noise-floor.json) holds these figures, and
[`results/players/samples.json`](results/players/samples.json) where they come from: one record per run (its run
id, commits, runner, CPU, Unity version, checksums against CoreCLR, blocking lines, each scenario's mixed statistic
and, since #188, the gate's: `gate_statistics`, computed for the 17 runs of the tight loop from their artifacts, where
B-4's statistic came out as committed; since #202 its mode, `frame_slice_ops`). A configuration's floor is computed
from its samples of the mode `FRAMES` once it has one, from the tight loop's otherwise, and records the mode, so a
floor of one mode never mixes in the other's runs. A test checks that the floor is computed from the samples. The
full tables stay in each run's artifact and job summary; the samples keep what the floor needs. `players.py noise
TABLE.json... --write results/players/noise-floor.json` adds runs: it takes a table only from an A/A run, or from a
run whose two commits have the same `Packages/Unity-NOPE/Runtime` (a `git diff` it runs itself); a run that
measured a change is refused, since it is not noise.

The report decides from the floor, per configuration, and says why in the job summary. The floor of the gate's
statistic (`gate` in `noise-floor.json`) is of single runs, or, for a configuration whose failures are confirmed, of
every pair of its runs: per scenario, what both runs show (the smaller ratio when both are above 1, the larger when
both are below, 1 when they disagree), which is what a confirmed failure has to exceed. The time gate blocks when the
configuration has a confirmation run, at least three runs on at least two CPU models are measured, the gate floor's
largest deviation is below **half** the 10% gate (#188: "well inside" it), and three times its 90% figure fits
within the gate (7.3: a threshold of about three times the floor). So **IL2CPP *Release* blocks**: 6 pairs of its 4
frame-sliced runs on 3 CPU models stay within 0.994 and 1.009. Mono and IL2CPP *Master* report their time rows as
warnings: one run would decide there. A floor of another mode than `FRAMES`, or a run of another mode than its floor,
is advisory too (#202). It fails closed: a missing, empty or malformed
`noise-floor.json`, a configuration CI measures without an entry, or an entry whose recorded gate is not what its
figures give, stops the report instead of turning a gate advisory. Only the Unity 7 CoreCLR player, measured on a
workstation, is advisory without an entry. `noise-floor.json` is under the ratchet (`check_ratchet.py`): a time
gate moved down (blocking to advisory), a wider floor or a removed entry needs the label `ratchet-loosening`, and so
does a gate floor that is removed, of another statistic, no longer confirmed by a second run, wider, or with a higher
90% figure. `read_floor` holds the recorded gate to what the figures and the rule give, and a gate floor's
`confirmed` to the configuration's `confirm`, so the rule cannot change without the floor. A new floor is a change to
`noise-floor.json` and `samples.json` in one pull request, not an edit of the thresholds.

In the tight loop, IL2CPP *Release* blocked on its first five runs (0.992 to 1.044). Two later runs of the same code,
both on AMD EPYC 7763 runners, measured L1 at **0.837** (run 48434852762, commit abb7836) and S3 at **1.097** (run 48440449303,
commit 4c3562f), while 90% of the floor's rows stay within ±1.7%. One row past the gate in runs of the same code is
what the rule above reads, so the gate became advisory: the floor was recomputed with the rule unchanged, and the
maintainer approved the loosening (`ratchet-loosening` on #184). #188 made it blocking again with the statistic and
the confirmation above, keeping B-4's floor as it was: L1's 0.837 was the baseline build's bias, which a second build
does not repeat, and S3's 1.097 came from slow processes (its fastest processes: 1.002).

Mono's outliers are between two builds, not between two runs of one build: in its A/A runs no row passed 1.039,
while two runs of separately built players gave S1.50 1.120 and 1.001 (S1.90 1.075 and 1.000). Comparing two
players is what the gate does, so those runs belong in the floor.

### Running the players on a workstation

From the repository root, with the .NET SDK and a Unity Editor (at most two Unity instances at once, and check the
free disk first: each generated project's `Library/` is a few hundred MB, IL2CPP builds more):

```sh
python3 dotnet/benchmarks/Regression/tools/regression.py fetch-baseline
python3 dotnet/benchmarks/Regression/tools/players.py setup
python3 dotnet/benchmarks/Regression/tools/players.py build --unity /Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity --config mono
python3 dotnet/benchmarks/Regression/tools/players.py run --config mono --builds dotnet/benchmarks/Regression/Player/obj/Builds/mono --out /tmp/players-mono
python3 dotnet/benchmarks/Regression/tools/regression.py run --framework net9.0 --out /tmp/coreclr --skip-mixed --skip-isolated
python3 dotnet/benchmarks/Regression/tools/regression.py report /tmp/coreclr --player /tmp/players-mono
rm -rf dotnet/benchmarks/Regression/Player/obj      # the project, its Library/ and the players
```

`build` passes `-releaseCodeOptimization` to every Editor, as the CI builder step does, and builds for the workstation's platform
(`--target linux64|macos|windows64` for another). `run --quick` tries the pipeline in about a minute; `run --aa`
runs the baseline player in both roles. `run` runs every pass frame-sliced at players.py `FRAMES` (65,536 operations
per frame), as CI does; `--frames N` runs at most N operations per frame, and `--tight` every pass in one frame, the
tight loop, whose time gate is advisory (#202). Local times are not evidence: other work on the machine moves them.

**Unity 7 CoreCLR player** (before a release, while Unity 7 is in alpha and has no CI image): the same commands
with a project of its own, so that the Unity 6 project is not upgraded.

```sh
python3 dotnet/benchmarks/Regression/tools/players.py setup --project dotnet/benchmarks/Regression/Player/obj/Unity7 --unity-version 7000.0.0a23
python3 dotnet/benchmarks/Regression/tools/players.py build --unity /Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/MacOS/Unity \
  --config unity7-coreclr --project dotnet/benchmarks/Regression/Player/obj/Unity7
python3 dotnet/benchmarks/Regression/tools/players.py run --config unity7-coreclr --builds dotnet/benchmarks/Regression/Player/obj/Builds/unity7-coreclr --out /tmp/players-unity7
python3 dotnet/benchmarks/Regression/tools/regression.py report /tmp/coreclr --player /tmp/players-unity7 --tables /tmp/players-unity7-tables
```

It writes the same files as the CI players. `-releaseCodeOptimization` matters here (P-13), and the player refuses
to report without it. Run it on a quiet machine, attach `players-unity7-coreclr.md` to the release PR, and say
which machine it was; its time gate is advisory, as no CI floor exists for it.

### CI

[`.github/workflows/benchmark-players.yml`](../../../.github/workflows/benchmark-players.yml), on `ubuntu-latest`;
no job of it is a pull request check:

- **Nightly** (`schedule`, 18:17 UTC): `mono` and `il2cpp-release`, `develop` against the release `baseline.json`
  names. A scheduled run starts on the default branch (`main`), so the schedule begins once the workflow file
  reaches `main` with a release; until then, dispatch the nightly suite on `develop`. On a failure, the job
  *Tracking issue* opens the issue "Nightly player benchmarks fail on develop (#97)" (labels `performance`,
  `area:ci`), or comments on it if it is open: one issue, never one per night. It does so whatever failed, the plan
  or the CoreCLR job with no artifact included, but not for a run cancelled by hand (#249). It lists the failed
  gates of the tables of the commit it reports only: a table of an earlier attempt that measured another commit is
  named, not read (#249). A passing nightly comments on an open issue and leaves closing it to a person. The issue is the one `github-actions[bot]` opened (by its title, or by a mark in its body if it was
  renamed); an issue somebody else opens with that title is not it.
- **Pre-release** (`workflow_dispatch`, suite `pre-release`, on `develop`): `il2cpp-master` and
  `il2cpp-smaller` (informational). The Unity 7 CoreCLR player runs on a workstation (above).
- **Any branch** (`workflow_dispatch`): Actions → *Benchmark players* → *Run workflow*, pick the branch, or
  `gh workflow run benchmark-players.yml --ref <branch> -f suite=nightly`. Inputs: `suite`, `configs`
  (a comma-separated list instead of the suite's), `aa` (A/A), `passes`.
- Jobs: *Plan* (the script's tests, the configurations, the mode), *CoreCLR checksums (net9.0), <mode> run of
  <configs> at <commit>* (verify mode of both variants: the reference), one *Player (<config>), <mode> run at
  <commit>* per configuration (generate the project, build both players with
  [game-ci/unity-builder](https://github.com/game-ci/unity-builder) in the `unityci/editor` IL2CPP image, run them,
  report into the job summary), *Time failures to confirm* and *Confirmation (<config>), <mode> run at <commit>*
  (IL2CPP *Release*: [#188](#the-time-gate-188); the confirmation runs only when the player job's table lists time
  failures to confirm), and *Tracking issue* (scheduled runs only, the one job with `issues: write`) or
  *Tracking issue (dry run)* (dispatched runs: read-only, prints what the nightly would do). The plan job resolves
  the measured commit once (`develop`'s head for the nightly, the dispatched commit otherwise), and every job checks
  out that commit. The mode is `full` (no A/A, 3 passes), `A/A` or `<n> passes`; the job names are what the release
  check reads (below), so they say what a run measured.
  The Unity license secrets go to the builder step only. No `Library/` cache: the project is small, and the
  repository's cache budget belongs to the test jobs.
- Artifacts: `benchmark-players-<config>[-aa]-attempt<n>` (the raw files, the players' logs, the tables, each
  build's `build.txt`), `benchmark-players-<config>[-aa]-confirmation-attempt<n>` (the same, of a confirmation) and
  `benchmark-players-coreclr-attempt<n>`, for 90 days.
- Re-runs (#193): *Re-run failed jobs* can pass. It does not run the CoreCLR job again when that passed, so a player
  job reads the CoreCLR artifact from the newest attempt of the run that has it, and the tracking issue reads each
  player's tables the same way (`.github/scripts/attempt_artifacts.py`). Every attempt of a run builds the same
  commit; the script refuses an artifact of another run, head commit or later attempt, or two of one name, and then
  downloads nothing (#249), and the report refuses a reference of another commit than the players'. The release check reads a run's final attempt only (below).

Cost, measured in the runs above (GitHub-hosted `ubuntu-latest`; this repository is public, so the minutes are
free; a private copy would pay for the Linux minutes):

| Run | Wall time | Jobs (runner minutes) |
|---|---|---|
| Nightly (`mono`, `il2cpp-release`) | about 18 min | Mono 8.6 (build 2.9, run 5.4), IL2CPP *Release* 16.7 (build 10.9, run 5.5), CoreCLR checksums 0.6, plan and issue 0.2: about 26 |
| Pre-release (`il2cpp-master`, `il2cpp-smaller`) | about 40 min | IL2CPP *Master* 38.5 (build 32.6: *Master* links slowly), IL2CPP *Faster (smaller) builds* 15.0 (build 8.9, run 5.8), the rest 1: about 55 |
| A/A of `mono`, `il2cpp-release`, `il2cpp-master` | about 18 min | 9.2, 13.2 and 18.4 (one player each), the rest 1: about 42 |

The build step includes pulling the `unityci/editor` image (about two minutes) and two players; the run step is
verify (2 processes: 12 s on Mono, 33 s on IL2CPP) and 24 mixed processes (about 300 s, the same settings as
CoreCLR). Those figures are of the tight loop. Frame-sliced (#202), the run step of the A/A runs 49109307542,
49109314559 and 49109321373 took 8.1 to 8.8 minutes on Mono and 9.0 to 10.5 on IL2CPP *Release*; on one runner each,
run 49089834997 measured verify at 68 s against 13 s in the tight loop (Mono) and 115 s against 34 s (IL2CPP), and
mixed mode at 414 s against 383 s and 476 s against 381 s: about 1.4 to 2.9 more runner minutes per player job. The job timeout is 120 minutes. #188 adds *Time failures to confirm* (under a minute) to every run with
IL2CPP *Release*, and a confirmation, one more IL2CPP *Release* player job (about 17 minutes), to a run whose player
job has a time failure to confirm; in the runs of the same code above that would have been none.

### A release waits for the players

`players.py release-check --against <release head>` is the one implementation (CONTRIBUTING.md, release step 0).
The gate is the required check *Release rules (CHANGELOG / version)* of the release PR (`release/v*` into `main`,
`package-gate.yml`): it runs the check on the PR merged into `main`, what the merge will release, and no other PR
runs it. `release.py prepare` runs it too, on `develop`'s head, as early feedback, and so does *Prepare release*
in a read-only job of its own. The check passes when:

- for the nightly suite and, separately, the pre-release suite, the newest **full** run of this workflow
  (started by `schedule` or `workflow_dispatch`, not A/A, the default 3 passes, every configuration of the suite)
  whose measured commit has the release's files **passed**. The files are `MEASURED_PATHS` in `players.py`:
  `Packages/Unity-NOPE/Runtime`, this folder (its Markdown, its committed results but `noise-floor.json`, and its
  self-tests aside), `Packages/manifest.json` (the players' UniTask), what MSBuild reads for the variants and the
  CoreCLR reference (`dotnet/Directory.*.props`, `global.json`, `NuGet.config`, `dotnet/build/`) and the test
  kit's `AllocAssert.cs`, compared with `git diff` at the commit the run measured (from its job names); and this
  workflow file, compared at the commit the run took it from (a scheduled run takes `main`'s). A newer full run of
  the same files that failed holds the release even if an older one passed; a cancelled one proves nothing either
  way. A run on another branch or commit counts when, and only when, its files are the release's; a dispatched
  run must name its own head commit as measured, and a scheduled run must be on `main`. The dates of
  commits play no part: a change committed before a run and merged after it is a different tree, so that run
  does not count. A run is its **final attempt** (#193): its conclusion and the jobs the API lists for that attempt
  (`runs/<id>/attempts/<n>/jobs`; a job listed under another attempt fails the check), which after *Re-run failed
  jobs* are the jobs it ran and the ones it kept as they ended. An earlier attempt that passed never counts, and
  one that failed does not hold a run whose final attempt passed in full;
- the tracking issue (the bot's) is closed.

A run fails when a player's checksums differ from CoreCLR's, when a player was built without optimization (P-13),
when a player holds another variant's assembly (the one-variant check), when the run cannot be judged, or when its
confirmation shows a time failure on IL2CPP *Release* ([#188](#the-time-gate-188)); so what holds a release is those,
a failed or missing full run of the released files, and an open tracking issue. A run's conclusion includes its
confirmation job. In Mono and IL2CPP *Master* a slower scenario is a warning in the run's summary.

A run older than 48 hours is a warning, not a block: its files are the release's, so it is still evidence, and a
weekend cannot hold a correct release. A schedule that stopped shows up as "no full nightly run measured the files
this release has". Every API failure, rate limit, missing field or unreadable answer fails the check with its
reason. It reads the Actions API and the issue list read-only (`actions: read`, `issues: read`), of the repository
that `--repo` names, else `GITHUB_REPOSITORY` (GitHub Actions), else the GitHub URL of the remote `origin` (a
workstation, `release.py prepare`); with none of them, or an `origin` that is not on GitHub, it stops and asks for
`--repo`.

### How #86 plugs in

The head-to-head with CSharpFunctionalExtensions (`../HeadToHead/README.md`, "Players") uses these players with its
own two variants: `headtohead.py players-setup` evaluates them and calls `players.py`'s `generate()`, which writes the
project as `setup` does (the harness, one asmdef per variant with its define constraint, the player, `link.xml`,
`manifest.json`). A NuGet package without a Unity package reaches a player as a DLL plugin instead: CFE's
`netstandard2.0` DLL from the locked package in the NuGet cache, never committed, which `generate()` copies under
`Assets/Regression/Plugins/` with the define constraint of the variants that reference it. `players.py build` and the
CI builder build the two players (`-regressionVariants H2HNope,H2HCfe`); `headtohead.py players-run` checks the builds
and runs them frame-sliced in its own plan, with this script's `player_process`, `read_build` and `check_variant`;
`headtohead.py players-report` reads the raw files with this script's readers. The regression suite's own runs and
reports are unchanged.
