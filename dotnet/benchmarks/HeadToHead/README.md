# Head-to-head benchmarks (#86)

NOPE and [CSharpFunctionalExtensions](https://github.com/vkhorikov/CSharpFunctionalExtensions) (CFE, by Vladimir
Khorikov, MIT license) on the same flows, each next to the hand-written code of the flow, with the method of
[docs/design/positioning.md](../../../docs/design/positioning.md), section 8. The page it publishes is
[docs/benchmarks/head-to-head.md](../../../docs/benchmarks/head-to-head.md); it is generated, never edited by hand,
and the repository's README quotes it, with the runtime, Unity version, OS and CPU of each number (#92).

The page measures CoreCLR (.NET 8 and .NET 9), the Unity 6 players (Mono and IL2CPP Release) on CI's Linux x64, and
CI's IL2CPP code sizes on Linux. The players and the code sizes run by dispatch; since #86 phase 3, `publish` and
`sizes-publish` put them on the page once two runs reproduce them ("Publishing"). Unity 7 (7000.0.0a23, an alpha;
CoreCLR and IL2CPP) runs on a workstation, with Unity 6 on the same machine ("Players on a workstation"), and so do
its code sizes ("Code size on a workstation"); `publish` and `sizes-publish` put a workstation's runs on the page as
series of their own, by those sections' rules. Those timed players and Unity 7's code sizes come after 1.7.0 (#221);
until then, the page says they are pending.

## Running it

### The whole table in one command

From `dotnet/`, on a quiet machine:

```sh
U6=/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity
python3 -B benchmarks/HeadToHead/tools/headtohead.py reproduce --unity "$U6"
```

#### Requirements and duration

| Part | OS | Needs |
|---|---|---|
| CoreCLR (`net8.0`, `net9.0`) | macOS, Linux, Windows | Python 3; the .NET SDK of `dotnet/global.json`; the .NET 8 and .NET 9 runtimes, one per framework; network for the first restore |
| Unity 6 players (`mono`, `il2cpp-release`) | macOS, Linux | Unity 6 (`6000.0.85f2`) with Mono and IL2CPP build support |
| Unity 7 players (`il2cpp-release`, `unity7-coreclr`) | macOS, Linux | Unity 7 (`7000.0.0a23`) with IL2CPP and CoreCLR build support |
| Code size (`sizes-local`) | macOS, Linux | IL2CPP build support and the `size` tool |

- **Every Unity part** (`--unity`) also needs:
  - an activated Unity license and 25 GB free on the disk;
  - network on the first run (CFE from NuGet, UniTask from UPM);
  - the Xcode Command Line Tools on macOS;
  - on Linux, a C++ toolchain, binutils' `size`, an X display (`DISPLAY`) and `--unity-version`;
  - a quiet machine: no other Unity instance, build or benchmark, and a 1-minute load average of at most 4.0.

  `--unity` does not run on Windows: it has no load average, and `sizes-local` reads only ELF64 and Mach-O 64 binaries.
- **Duration, as measured.**
  - CoreCLR: 19–20 min per framework in CI's head-to-head jobs (ubuntu-latest, 3 passes).
  - With `--quick`, `net9.0` took 471 s and 549 s, in two runs on a loaded macOS machine; isolated mode was 312 s and
    397 s of that.
  - The Unity players and the code size: not measured yet. `--quick` does not shorten `sizes-local`, which builds 4
    configurations at 2 stripping levels.
- **Upfront checks.** Before creating output or running any step, `reproduce` validates `--passes >= 1`, `dotnet` on `PATH` and matching SDK (`dotnet/global.json`), installed `Microsoft.NETCore.App` runtimes for every requested framework, and with `--unity`: supported OS (macOS/Linux; `DISPLAY` set on Linux), `size` on `PATH`, an existing executable Editor file, Unity 6 or later, and `--unity-version` agreement.
- **What it runs.**
  - `run` and `report` for each CoreCLR framework (`--frameworks net9.0` selects a subset; `--frameworks` alone skips CoreCLR).
  - With `--unity`: a locked restore of the CFE variant, `local` for each player configuration that Editor builds ("Players on a workstation"), then `sizes-local` ("Code size on a workstation").
- **Where the output goes.** Everything is written into `artifacts/head-to-head/local/reproduce/<UTC start>/`. `reproduce` never publishes to or overwrites `docs/benchmarks/head-to-head.md`.
- **`reproduce.md` and exit status.** `reproduce.md` states `Status: complete`, `Status: partial` or `Status: refused`, lists any skipped series, unmeasured or not-built rows and refused problems, flags uncommitted changes, names each series' tables, and compares each clean timed series with run 1 of `docs/benchmarks/head-to-head.md` by `compare`'s test (same commit, .NET patch, passes and settings; published again, on the same side of 1 and within 10%):
  - **Intentional subsets** (omitting a framework via `--frameworks`, or omitting `--unity`): prints `Status: partial` with the skipped parts listed, and exits `0` when every requested step passes without problems or unmeasured rows.
  - **Unmeasured rows or refused runs** (a failed `isolated` mode, missing rows, or any CoreCLR/player/size report with problems): lists the skipped/unmeasured rows or refusal reasons in `reproduce.md`, never claims full reproduction, and exits `1`.
  - **Dirty tree or other commit/.NET patch:** refuses comparison against run 1 and states why (a workstation's players are a series of their own, so the page has no run of theirs to compare with until published). To compare a CoreCLR series, run on a clean checkout of the commit the page names in its header. For a commit older than `reproduce`, use the steps one at a time, below, and `compare`.
- **When a step fails or load is high.**
  - A step that fails stops the command. Earlier steps keep their files.
  - A report that refuses its run (exit 1, below) does not stop later steps, but `reproduce` exits `1`.
  - `local` does not start a timed run while the 1-minute load average is above 4.0, which a Unity build right before it can push up. Run `reproduce --frameworks --unity "$U6"` again once the machine is quiet: it reuses the players built for the commit.

The steps one at a time:

Requirements: the .NET SDK of the framework you measure (CI installs 8.0 and 9.0) and Python 3 (standard library only).
From the repository root:

```sh
cd dotnet
python3 -B benchmarks/HeadToHead/tools/headtohead.py run --framework net9.0 --out artifacts/head-to-head/run
python3 -B benchmarks/HeadToHead/tools/headtohead.py report artifacts/head-to-head/run --tables artifacts/head-to-head/tables.json
```

A run takes about 21 minutes on a hosted runner (mixed mode about 8½, isolated mode 10 to 12: its 18 invocations each build BenchmarkDotNet's project once). `--passes 1` and `--skip-isolated` make it
shorter; `--quick` tries the pipeline in about four minutes, and the report refuses its numbers. On a workstation the numbers
are only as quiet as the machine: the environment records the load average at the start and at the end.

The self-tests:

```sh
python3 -B dotnet/benchmarks/HeadToHead/tools/test_headtohead.py
dotnet test dotnet/benchmarks/HeadToHead/Tests -c Release -f net9.0
```

## What is measured

`catalogue.json` lists every row, in order, with its library, task type, lambda style and label, and every family's
outcomes (how many of the 1024 operations succeed, and how many fail at each step); the C# catalogue
(`Scenarios/Common/Catalogue.cs`) registers the same rows, and both self-tests compare the two. `Tests/DataTests.cs`
checks the outcomes against the data (`Scenarios/Common/Domain.cs`): every step of a mixed family fails somewhere.

| Family | Flow |
|---|---|
| `P.enum.mixed`, `P.enum.ok`, `P.enum.fail` | A purchase (find the item, check the level, the gold and the inventory, reserve a slot, fold the receipt) with an enum error, over a mix of outcomes, over successes only, over failures at the first step |
| `P.string.mixed` | The purchase with a string error, CFE's default error type (`Result<T>`) |
| `P.struct.mixed`, `P.structeq.mixed` | The purchase with a struct error, without and with `IEquatable` |
| `M.mixed` | An optional lookup (`Maybe`): find, filter, map, default |
| `A.completed`, `A.suspended` | An async purchase whose awaited steps have already completed, or all suspend |

Every family has rows of three kinds:

- **hand-written**: the flow with `if` and `return`, no library. The async twins are written three times, on
  UniTask, `Task` and `ValueTask`, with a hand-written result struct (`Outcome<T>`); #82's prototype twin used NOPE's
  `Result` for its leaves, this one uses no library at all. In the Unity players a fourth twin runs on Unity's
  `Awaitable` ("Players").
- **NOPE**: the flow in NOPE's idiomatic style; async on UniTask, the task type NOPE's async API is built on, and in
  the players also on `Awaitable` (NOPE's `NOPE_AWAITABLE` overloads).
- **CFE**: the flow in CFE's idiomatic style; async on `Task` and on `ValueTask` (CFE's
  `CSharpFunctionalExtensions.ValueTasks`, which its net6.0 and net8.0 assets have).

Library rows come in both lambda styles: capturing (what most code looks like) and static (captures nothing). A call
runs 1024 operations and returns a checksum that folds each operation's result: the receipt or price of a success,
and of a failure an index of its error (the enum's value, the code of a string message, a struct's code and context),
so that two different errors never fold alike (`Fold` in `Domain.cs`). Every row of a family must return its
hand-written twin's checksum, in the verify process and in every mixed process, or the run is not published;
BenchmarkDotNet reports no checksum, so isolated mode is not checked.

`not-measured.md` lists what CFE offers that no number here shows; the page prints it under "Where CFE is as good or
better", after the rows the data puts there.

## How it is measured

The suite is the regression suite's harness and host (`../Regression`, #97) with two variants of its own:

- `Variants/H2HNope` (`NOPE.Regression.H2HNope`): the hand-written twins and NOPE's rows, compiled with NOPE's sources
  from the working tree.
- `Variants/H2HCfe` (`NOPE.Regression.H2HCfe`): the same twins and CFE's rows, with CFE from NuGet at the version
  `Directory.Packages.props` pins (`CfeVersion`).

Both compile `Scenarios/Common` (the data, the twins, the drivers, the probes); each adds its library's folder. The
host (`Host/`) links the regression host's sources (`../Regression/Host/*.cs`) rather than copying them, and adds two
commands of its own in `HeadToHeadProgram.cs`. Nothing under `../Regression` changes for this suite: its lock files
and its projects stay as they are. The suite's four projects are in `NOPE.sln`, which must hold every project under
`dotnet/`.

One library per process, as the harness requires (`Variant.RequireAlone`). The hand-written twins run in both
processes, which makes them the control: a NOPE/CFE ratio compares two processes, and it is published only when the
two processes' twins agree.

`headtohead.py run` starts, in this order:

| Mode | Processes | What it writes |
|---|---|---|
| inspect | one per library | every measured assembly (the variant, the harness, the host, UniTask, CFE): name, versions, SHA-256 of the file, `DebuggableAttribute`. A process refuses (exit 3) when one of them was compiled without optimization or carries no attribute |
| probe | one per library | the thread-affinity probes: where the code after an awaited step resumes when the step completes on a pool thread and the caller ran on a single-threaded main-thread context |
| verify | one per library | checksums, twice, and exact bytes per operation over 64 calls, twice, with dynamic PGO off (the regression suite's reason: `regression.py`, `VERIFY_PGO`) |
| mixed | 3 passes x 2 scenario orders x 2 library orders x 2 libraries = 24 | every row of the library in one process (warm-up sweep, pause, sweep, pause, 15 rounds), the shared-process time |
| isolated | one BenchmarkDotNet invocation per family and library, three processes per row; the libraries alternate which goes first (NOPE then CFE for the first family, CFE then NOPE for the second: ABBA) | each row alone in its processes, the JIT's best case, with `MemoryDiagnoser`; a family's two invocations run a minute apart at most |

The traps of positioning.md 8.2 that apply to CoreCLR are handled as in the regression suite: tiering (warm-up rounds
with pauses longer than the tiering delay), unoptimized code (refused), and drivers that never block: a flow that has
not completed after its gates are released fails the scenario (`Drive.FlowBlocked`) instead of waiting, and the `Task`
and `ValueTask` drivers run without a synchronization context (trap 3), the best case for `Task`. A leaf that suspends
awaits a pooled `AutoResetUniTaskCompletionSource` (UniTask), a new `TaskCompletionSource<bool>` (`Task`) or one of four
reusable `IValueTaskSource` objects (`ValueTask`), and the driver completes it on the same thread. A probe whose
pipeline never resumes fails at a deadline (`Affinity.DeadlineMs`) instead of hanging the .NET CI job. The players'
traps (trap 2, frame slicing, among them) belong to phase 2 and #97's players.

## What the page publishes

- A row's time in a mode is the median of its processes' medians (mixed: each process's median over its rounds;
  isolated: each launch's median); its minimum is the smallest time any process saw; its spread is the larger of the
  distance from the median to the minimum and half the range of the processes' medians, relative to the median.
- A row is marked, and no ratio of it is published, when its median is more than 1.25 times its minimum or half the
  range of its processes' medians is more than 25% of its median ("wide"), or, in mixed mode, when the medians of the
  two scenario orders differ by more than 25% ("orders"). Since #86 phase 2b a row that is both says both (**wide**,
  **orders**; its tables' `marks`, with `mark` the first as before).
- How far a ratio is from 1 counts the same both ways: max(r, 1/r) − 1, so 0.80 and 1.25 are both 25% away.
- **× hand**: a library row's time over the hand-written twin of the same task type in the same process; published
  only when it is further from 1 than the larger spread of its two rows, else "within spread".
- **NOPE's time over CFE's**: NOPE's row over CFE's row of the same lambda style, sync with sync, NOPE on UniTask with
  CFE on `Task` and on `ValueTask`. The twins' ratio (NOPE's process over CFE's, as the comparison) is shown next to
  every comparison. Published only when every twin of the task types compared agrees between the two processes
  within its spread, and the ratio is further from 1 than the rows' spread plus the twins' distance from 1; else "not
  comparable (processes disagree)", "marked (twin)" (a twin is marked itself and so cannot tell), "marked" or "within
  spread and twins", each with the raw ratio.
- Every published ratio is measured in two CI runs on the same CPU model, and stays published only when the second
  run publishes it too, on the same side of 1 and within 10% (`headtohead.py compare`): "reproduced". Otherwise the
  cell reads "not reproduced" with both runs' ratios and the reason (moved more than 10%, on the other side of 1,
  withheld in run 2), and no summary on the page quotes it. The tables show the first run.
- The header lists every run dispatched on the commit, in dispatch order, with its CPU model and whether it is run 1,
  the reproduction or not used. A published, reproduced comparison that a run not used puts on the other side of 1
  says so in its cell ("in the runs not used: …", with every such run's CPU model and ratio), in the comparison table
  and in "Where CFE is as good or better".
- "Where CFE is as good or better" lists every comparison with a cell that leans to CFE: a published, reproduced ratio
  above 1, a difference within the spread or within the spread and twins, a withheld ratio whose raw value is 1 or
  more or which is within its own spread ("within its ±S% spread: no lead either way"), a ratio run 2 did not
  reproduce when either run puts it at 1 or more (each with its reason), or CFE allocating no more than NOPE; then
  the thread-affinity probes and `not-measured.md`.
- "Async: the task types' floors" splits each comparison with CFE on `Task` into the floors of the two task types
  and what the two libraries add to them, two ways that can disagree: in ns (NOPE's lead = the floors' difference +
  the difference between what each library adds over its own floor) and by ratio (the floors' ratio × the ratio of
  each library's multiple of its own floor). It says from which the published, reproduced leads mostly come in each
  view, and in how many rows each library adds less in ns and takes the smaller multiple of its floor.
- B/op is exact (verify mode, counted twice). No claim is made about Android or iOS, nor about WebGL beyond its own series ("WebGL players", #214).
- A Unity player series (#86 phase 3; "Players") follows the same rules in mixed mode, its only mode: two runs
  dispatched on one commit, on one CPU model, picked by the same tie-breaker, and a ratio published only when run 2
  reproduces it. Its section on the page is run 1's player tables with each published ratio marked "(reproduced)"
  or "not reproduced". A series is one Unity version, configuration and build target
  (`player-<Unity version>-<configuration>-<target>`); no time or ratio is compared across series. In "Where CFE is
  as good or better" a player's B/op cell is the heap B/op with collection off when both processes are calibrated,
  else whether each heap grew, and a family the players withhold whatever its statistics say (IL2CPP's
  `A.suspended`) is not listed: it claims nothing either way.

`headtohead.py report` exits 1, and nothing is published, when: a measured assembly was compiled without
optimization or carries no `DebuggableAttribute`; the manifest differs from the pins (CFE's version, the SHA-256 of
its DLL, the content hash of its package in the lock file, a host built for another CFE, another UniTask, the harness
or host differing between the two processes, CFE loaded into NOPE's process); a catalogue differs from
`catalogue.json`; a checksum differs within a family, between calls or between modes; a row's two allocation counts
differ; a mixed process or an isolated invocation of the plan is missing, or one ran other rows; verify ran with
dynamic PGO on; the run used `--quick`.

## Players

The suite in Unity 6 (6000.0.85f2) players, Mono and IL2CPP Release: the regression suite's players
([../Regression/README.md](../Regression/README.md), "Players") with this suite's two variants. A player holds one
variant, so a run has two players, the nope player (`NOPE.Regression.H2HNope`: NOPE's working tree and NOPE's rows) and
the cfe player (`NOPE.Regression.H2HCfe`); the hand-written twins run in both, as on CoreCLR. From `dotnet/`, with the
.NET SDK and the Unity Editor (at most two Unity instances at once; check the free disk first):

```sh
dotnet restore benchmarks/HeadToHead/Variants/H2HCfe/NOPE.Regression.H2HCfe.csproj --locked-mode
python3 -B benchmarks/HeadToHead/tools/headtohead.py players-setup
python3 -B benchmarks/Regression/tools/players.py build --unity <Editor 6000.0.85f2> --config il2cpp-release \
  --project benchmarks/HeadToHead/obj/Unity --variants H2HNope,H2HCfe --builds benchmarks/HeadToHead/obj/Builds
python3 -B benchmarks/HeadToHead/tools/headtohead.py players-run --config il2cpp-release \
  --builds benchmarks/HeadToHead/obj/Builds/il2cpp-release --out artifacts/head-to-head/players-il2cpp
python3 -B benchmarks/HeadToHead/tools/headtohead.py players-report artifacts/head-to-head/players-il2cpp
# optional: the same builds at 1,024 operations per frame, then both runs side by side
python3 -B benchmarks/HeadToHead/tools/headtohead.py players-run --config il2cpp-release --frames 1024 \
  --builds benchmarks/HeadToHead/obj/Builds/il2cpp-release --out artifacts/head-to-head/players-il2cpp-1024
python3 -B benchmarks/HeadToHead/tools/headtohead.py players-frames artifacts/head-to-head/players-il2cpp-1024 \
  artifacts/head-to-head/players-il2cpp
rm -rf benchmarks/HeadToHead/obj      # the project, its Library/ and the players
```

- **The variants.** `players-setup` evaluates the two variant projects for `netstandard2.1`, Unity's profile, with
  `H2HPlayer=true`, and writes them into the project with `players.py`'s `generate()`, as the regression suite's setup
  writes its own. The rows of CFE on ValueTask need `H2H_CFE_VALUETASK`, CFE's ValueTask API, which only its net8.0
  asset has: the players do not build them, and their tables say so. The hand-written ValueTask twin runs.
- **The rows on Awaitable** (#86 phase 2b). `H2HPlayer=true` adds `H2H_AWAITABLE` to both variants and
  `NOPE_AWAITABLE` to NOPE's (`Variants/HeadToHead.targets`, `Variants/H2HNope`), so the players' NOPE compiles both
  backends, as a Unity 6 project that defines both does. With it the async families gain a hand-written `Awaitable`
  twin in both players (`Scenarios/Common/AsyncAwaitable.cs`) and NOPE's flow on `Awaitable` in both lambda styles
  (`Scenarios/Nope/NopeAwaitable.cs`), compared with CFE on Task, as NOPE on UniTask is; the floors split by the
  `Awaitable` twin. `catalogue.json` marks these rows with `H2H_AWAITABLE`, which no CoreCLR build has: the CoreCLR
  runs and `Tests/` never have them (the page has them only in the players' sections), and `headtohead.py` reads the
  CoreCLR runs against the catalogue without them (`coreclr_catalogue`). The `Awaitable` gate is a ring of four
  `AwaitableCompletionSource` objects reset before each wait. In the 6000.0.85f2 players an `Awaitable` from a
  completion source resumes its continuation inline on the thread that sets its result, and an `async Awaitable`
  method started on the main thread resumes its caller inline when it completes on the main thread, so every flow
  completes before the driver reads it, as with the other task types. A player built before this, without
  `H2H_AWAITABLE`, reports without them and its tables say so.
- **CFE.** No CFE binary is committed. `players-setup` takes the `netstandard2.0` DLL of the locked package from the
  NuGet cache, where the locked restore above puts it, after checking the lock file, the cache's content hash and the
  DLL's SHA-256 against `catalogue.json`. It becomes a plugin of the project that only the cfe player holds (the
  plugin's define constraint is the cfe variant's), and the cfe variant names it as a measured assembly
  (`NopeMeasuredAssembly`), so the player checks its optimization as it checks the variant's (P-13).
- **The post-build check.** Before it starts a player, `players-run` checks what the two builds hold, as inspect mode
  checks the CoreCLR processes: the project's CFE DLL has the pinned SHA-256; the cfe player holds CFE and the nope
  player does not; a Mono player, which is not stripped, holds the DLL unchanged (an IL2CPP player holds the linker's
  copy); both players hold the harness, the player and UniTask; the project resolved the UniTask version its
  `manifest.json` asks for. `environment.json` records the SHA-256 of every DLL of both players. Unlike the CoreCLR
  processes, the two players cannot be required to hold the same harness file: each build compiles every assembly
  with its own variant's define, so the files differ although their sources do not.
- **Frame-sliced.** Every player process runs frame-sliced (`-regressionFrames 4096`;
  `Regression/Player/Runtime/FrameSliced.cs`): at most 4,096 operations per frame, four calls of 1,024, the player loop
  running between slices. UniTask returns its pooled runners at the end of a frame (positioning.md 8.2, trap 2; #202),
  so a pass run in one frame measures a pool that never refills, and an IL2CPP player then shows heap growth in every
  UniTask row that suspends, hand-written or not, and about twice its time. Mixed mode times the slices, not the
  frames between them. Two other effects of slicing, measured on a local IL2CPP player against the same rows run in
  one frame (#202):
  - The first work after a frame boundary runs slower, as the player loop evicts what the row had warmed. With
    positioning's 1,024 operations per frame (one call per slice) the rows that allocate nothing read a median 18%
    slower than in one frame, and the calibration loop about 30%; with 4,096, 5%. Rows that do the same work per call
    share the cost, and it weighs most on the shortest rows, the hand-written floors. The UniTask rows still grow the
    heap by 0 B at 4,096.
  - Rows that allocate read 20 to 55% slower than in one frame, at either slice size. In one frame IL2CPP's incremental
    collector never gets to run (the heap grows instead); between slices it does, and the timed slices probably pay
    for its marking while it runs. Not isolated yet. Neither mode times the collector's own work between frames.
  - Neither mode times what UniTask does at the end of a frame either. On IL2CPP a suspending UniTask row's runners
    go back to their pools in the player loop (`LastPostLateUpdate`), between the timed slices; on Mono they go back
    inline, inside them. In run 48654174209 IL2CPP's `A.suspended` UniTask rows were out of line with Mono's (the
    hand-written twin took about 2.2 times Mono's time, where locally, at 1,024 per frame, IL2CPP was the faster: #202's
    A2, #82's twin). So the players' tables withhold IL2CPP's `A.suspended` whatever its statistics say, until a run
    at 1,024 and at 4,096 operations per frame from one IL2CPP build explains it (phase 2b). Such a run is a dispatch
    with `frames_compare` ("CI"); reading it, and lifting the hold, are the owner's decisions.
  - A Linux player that runs frames needs an X display, even with `-nographics`: without one both players crashed
    in their first frame (SIGSEGV, run 48651046428). The job runs them under `xvfb-run` (`players-run --launcher`).
- **The report.** `players-report` checks P-13 again from every raw file (each lists exactly the variant, the harness,
  the player, UniTask, and CFE in the cfe player, each optimized), the configuration and Unity version of every file,
  that every process ran frame-sliced as the run did, the pinned CFE, the catalogue (`catalogue.json`'s, less the rows
  the build left out) and the checksums of every family in both players and both modes. Its tables are mixed mode's,
  as there is no isolated mode in a player: each row over its hand-written twin in its own process, and NOPE's time
  over CFE's with the twins as the control. They apply the rules of one run from "What the page publishes" (spread,
  orders, twins), not reproduction, the pairing of CPU models or the run list: every table says "One run; not
  reproduced: no ratio here is published". `compare` and `publish` apply those three (#86 phase 3, "Publishing"):
  the page's player sections are run 1's tables with run 2's verdict on each published ratio. Under the comparisons,
  each async one against CFE on Task is split into the task types' floors and the combinators, as the page splits it,
  so that a ratio such as `0.04×` never stands without the floor that makes most of it. NOPE on UniTask over the
  hand-written UniTask twin in `A.completed` is the CI counterpart of the reference pipeline of #82. Allocation is the
  players' heap growth (the regression suite's B-6): `0 B`, about so many B/op when no collection happened, or the
  number of collections; it is reported, not judged. Collection counts follow each process's heap policy (the
  collector also runs between slices) and are not comparable across processes, not even for the same twin: only `0 B`
  against allocating means something. B/op is the next bullet's.
- **Heap B/op, GC off** (#86 phase 2b). The players cannot count allocated bytes:
  - Unity's class libraries have no `GC.GetTotalAllocatedBytes`.
  - IL2CPP does not implement `GC.GetAllocatedBytesForCurrentThread`.

  So a frame-sliced verify ends with heap growth while automatic collection is off (`FrameSliced.GcOff`). For each
  row it:
  1. warms the row for 16 frames and collects twice;
  2. sets `GarbageCollector.GCMode` to `Manual`;
  3. runs a drain phase, then the measured phase, frame-sliced; each phase stops at 65,536 operations or at 16 MB of
     growth;
  4. reads `GC.GetTotalMemory(false)` around the measured phase.

  If the collector ran anyway (an incremental cycle under way can finish), or the heap shrank, the reading is not
  valid, and the table says so. The heap grows in whole 4 KB blocks, so the reading is a little over the allocation:
  for the calibration sizes, by under 1 B/op. The collector rounds a larger object up to its size class, and an
  object over 2 KB takes whole blocks, so a row's reading can exceed what it allocates by more. It is the collector's
  bytes either way.

  Four calibration allocations of known size run the same way in every process (`GcOffCalibration`): 0, 48, 48 with
  references, and 160 B/op.
  - The sizes are `headtohead.py`'s own (`GC_OFF_CALIBRATION`), not the file's. A verify file that holds other
    calibrations, or states other sizes, is refused, and so is a run in which one process measured and the other
    did not.
  - The tables' "Heap B/op, GC off" column shows a process's numbers only when all four of its calibrations read
    within 1 B/op of their sizes. Otherwise it says "withheld (calibration)", the JSON holds no number for that
    process's rows, and the job summary warns. The timings are reported either way.
  - A local Mono player read 0, 48.19, 48.19 and 160.63 B/op.
- **Thread affinity on the player's main thread** (#86 phase 2b). After the timed launches, `players-run` starts each
  player once more with `-headToHeadMode probe`. That mode is an entry point of this suite (`Player/HeadToHeadPlayer.cs`,
  copied into the project as `HeadToHeadPlayer`); the regression suite's player is unchanged.
  - The player runs its variant's probes, the hand-written ones and then its library's (`Probes.Specs()`). They run on
    Unity's own main thread, under its `UnitySynchronizationContext`, with frames running while a trial waits: a
    coroutine, `Affinity.OnMainThread`, and nothing blocks the main thread.
  - `probe-<role>.json` counts, per probe, the trials whose continuation resumed off the main thread. It records the
    `SynchronizationContext` of the thread the probes started on. `players-report` requires Unity's, which Unity
    installs on the main thread only, and requires the file to be the run's player (role, variant, configuration,
    Unity version, a release player).
  - A probe that fails leaves the timed run as it is. `environment.json` records `probe: failed`, and the job fails
    after it saves. `players-report` still prints the timings, then exits 1, and `players-frames` refuses the run.
  - The tables list the probes after the families. A run from before them says so.
- **One build at two frame sizes.** `headtohead.py players-frames RUN RUN` puts two runs of one build side by side,
  the fewer operations per frame first: every row's mixed time and spread at each size, the first over the second,
  each over its hand-written twin in the same process and run, and the heap growth at each, `A.suspended` first,
  then the other families and the calibration loop. It refuses two runs that are not of one build (another SHA-256
  for any DLL of either player, or other build facts), of two configurations, at one size, on two CPU models, with
  other passes or mixed-mode settings, or a run with problems. `players-report` and `players-frames` both refuse a
  run whose record lacks the SHA-256 of each player's DLLs, which `players-run` writes after its post-build check.
  Each size is one run, not reproduced, and the table lifts no hold. The 1,024 run follows the 4,096 run on the same
  runner, so a drift of the runner between the two is not separated from the frame size.
- **On the page** (#86 phase 3). `publish` puts a player series on the page from two dispatched runs ("Publishing").
  It refuses a run whose probes did not run or did not finish, and a run without the heap B/op with collection off:
  the page shows both. Two runs of a series must also share the runtime as the build made it (Unity version,
  backend, configuration, IL2CPP settings, stripping, architecture), the frame size, CFE as the players held it, the
  Unity packages and the rows the build left out. Runs at 1,024 operations per frame (`players-frames`) are not
  published: `publish` refuses them as run 1 or run 2, and in `--also`, where such a dispatch is given by its 4,096
  tables. A run in `--also` that could not be run 1 or run 2 (problems, probes that did not finish, no heap B/op with
  collection off, another experiment than run 1) is listed with the reason, out of the tie-breaker.
- **Not measured yet.** CI's players do not cover:
  - desktop arm64, or any system but Linux x64 (a workstation's players do: "Players on a workstation");
  - IL2CPP's Master configuration, or code generation for size;
  - CFE's ValueTask rows (Unity 7's players build them: "Players on a workstation").

  The page and the players' tables say so. Code size has its own builds ("Code size"). WebGL has its own players
  and workflow ("WebGL players").

## Players on a workstation

Unity 7 (7000.0.0a23, an alpha) has no CI image, so its players run on a workstation (#86 phase 3b): CoreCLR
(`unity7-coreclr`) and IL2CPP Release (`il2cpp-release`). Unity 6's Mono and IL2CPP players run on the same machine
too, so that Unity 6 and Unity 7 can be compared on one machine. From `dotnet/`, one configuration at a time, with no
other Unity instance, build or benchmark on the machine:

```sh
dotnet restore benchmarks/HeadToHead/Variants/H2HCfe/NOPE.Regression.H2HCfe.csproj --locked-mode
U7=/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/MacOS/Unity
U6=/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity
python3 -B benchmarks/HeadToHead/tools/headtohead.py local --unity "$U7" --config unity7-coreclr
python3 -B benchmarks/HeadToHead/tools/headtohead.py local --unity "$U7" --config il2cpp-release
python3 -B benchmarks/HeadToHead/tools/headtohead.py local --unity "$U6" --config mono
python3 -B benchmarks/HeadToHead/tools/headtohead.py local --unity "$U6" --config il2cpp-release
python3 -B benchmarks/HeadToHead/tools/headtohead.py local --clean   # every local project and build
```

- **What `local` does.** It runs `players-setup` into `obj/Local/<Unity version>/Unity`, `players-build`,
  `players-run` and `players-report`, into `artifacts/head-to-head/local/<Unity version>-<config>/<UTC start>/`.
  - Each Unity version has its own project, so no Unity 6 Library is upgraded.
  - A configuration already built for the commit from a clean tree (`local-build.json` next to its players) is run
    again on that build, so that two runs of it measure one build. `--rebuild` builds again.
  - "A clean tree" covers everything the players are built from:
    - NOPE's runtime, this suite and the players' sources and harness;
    - `players.py` and `Packages/manifest.json`;
    - `dotnet/Directory.Build.props` and `Directory.Packages.props`.

    A build first removes the configuration's players and their `local-build.json`, and writes the stamp only once
    both players are built. A build that fails halfway leaves nothing a later run would reuse. `players-build` run
    alone removes the two players and the stamp as well, so a failed second session of Unity 7 leaves no cfe player
    of an earlier build next to the new nope player.
  - `players-build` takes the Editor's version from its bundle, following links, and refuses an Editor that is not
    the project's. It also checks the version each player's `build.txt` names, which covers an Editor without a
    bundle (Linux, a wrapper script). For such an Editor, `local` takes `--unity-version`; for an Editor with a
    bundle, `--unity-version` must agree with it.
  - A configuration the Unity version does not have (Mono on Unity 7, `unity7-coreclr` on Unity 6) is refused before
    `players-setup` writes anything.
  - When the run itself fails, `local` raises the run's error. It still writes the tables when the run got far
    enough (its probes failed after the timings).
- **Unity 7's players.**
  - **CFE's net8.0 asset.** Unity 7 compiles against .NET, not .NET Standard 2.1. `players-setup` evaluates the
    variants for `net8.0` and copies CFE's net8.0 asset, as round 1 did. With it, the players build CFE's ValueTask
    rows (`H2H_CFE_VALUETASK`). Unity 6's players load the netstandard2.0 asset and do not.
  - **One Editor session per player.** Unity 7 checks a plugin's define constraint against the defines the Editor
    started with, not against the build's (`BuildPlayerOptions.extraScriptingDefines`, as Unity 6 does), nor
    against defines set during the session. Built in one session, the cfe player would lack CFE (CS0246).
    `players-build` builds Unity 7's players in a session each:
    - the nope player's session keeps the constraint, which keeps CFE out;
    - the cfe player's session builds that player alone, with the constraint lifted, then restores the meta.

    The post-build check still refuses a nope player that holds CFE.
  - **No GC-off reading on CoreCLR.** The CoreCLR player cannot set `GarbageCollector.GCMode`: it throws "not
    supported on this platform". `FrameSliced.cs` records the mode as not applied and measures nothing, so the heap
    B/op column is withheld and heap growth stands in. IL2CPP sets it, and its calibration reads the known sizes.
  - **No stripping.** The CoreCLR player is not stripped, and holds CFE's DLL byte for byte, as a Mono player does.
- **The Mac players** are built for both architectures (Unity's default). On Apple silicon they run the arm64 code,
  and their runtime records `Arm64`.
- **A quiet machine.** A workstation shares its cores with whatever else runs on it.
  - `players-run` records when a run started and ended (UTC), and the machine's 1-minute load average every 10 s.
  - `local` does not start a timed run while the load average is above 4.0. A `--quick` run, for trying the
    pipeline, starts anyway.
  - A system without a load average (Windows) records none, and `local` starts only `--quick` runs there.
- **Publishing a workstation's runs** (#86 phase 3b). `publish` takes a workstation's player runs as a series of
  their own, `player-<Unity version>-<config>-<target>-workstation`, never paired with CI's.
  - **The list of runs is the operator's.** Give `publish` every `local` run made of the commit for that
    configuration: the two to publish, and the others with `--also`, problems included. No CI records them, and
    the page says that the list is the operator's.
  - **A run is not publishable** when:
    - the tree had uncommitted changes;
    - it has no record of when it started and ended and of the load, or a time that is not one, or an end before
      its start;
    - the 1-minute load average went above 4.0 at any sample while it lasted.

    Such a run is listed with its problem. It is never averaged with the others. `publish` and `page --check` check
    the two published runs' tables for these again, whatever problems the tables list.
  - **The pair.** Run 1 is the first run without problems, in the order the runs started. Run 2 is the first later
    run without problems that ran the same build (the same SHA-256 of both players' DLLs) and started at least an
    hour after run 1 ended. `local` reuses the commit's build, so a second run measures the first one's build.
  - **Everything else is CI's rule:** one CPU model, one experiment (the Unity runtime, the frame size, CFE, the
    Unity packages, the rows left out, the build target, and a workstation's runs or CI's), and a ratio published
    only when run 2 reproduces it.
  - **On the page**, the series is marked "workstation". Each run is named by the UTC time it started, with its end
    and its highest load average. An alpha or beta Unity version says so: "Unity 7000.0.0a23 (alpha)".

## WebGL players

The il2cpp-release players built for WebGL and run in headless Chrome (#214), on CI only:
`.github/workflows/benchmark-web.yml`, by dispatch and weekly, never on pull requests. They are the desktop players'
suite, variants and refusals (P-13, the pinned CFE, the checksums, the manifest), with these differences:

- **The build.** `RegressionPlayerBuild.cs` with `-regressionTarget webgl`, in game-ci's WebGL image of the same
  Editor (`unityci/editor:ubuntu-6000.0.85f2-webgl-4`), with the same four Unity secrets as the desktop players.
  - The settings: uncompressed (the server needs no encoding headers, and the sizes are the files'), no data caching,
    no decompression fallback, code optimized for runtime speed. `build.txt` records them (`webgl_*`).
  - The linker's assemblies are copied next to the build (`<variant>/Managed`) from the build's `ManagedStripped`
    folder. The post-build check reads the DLLs a WebGL player holds there, as it reads a desktop IL2CPP player's.
- **The run.** `players-run` reads the WebGL target from the build facts and serves the builds on 127.0.0.1.
  - Every answer is cross-origin isolated (`Cross-Origin-Opener-Policy`, `Cross-Origin-Embedder-Policy`), so
    `performance.now()`, which the player's `Stopwatch` reads, keeps its fine resolution. Nothing is cached.
  - Each launch is a fresh headless Chrome (`tools/web/run-page.mjs`: Puppeteer from `tools/web/package-lock.json`,
    installed with `--ignore-scripts`, and the Chrome for Testing `tools/web/install-chrome.mjs` verifies against its
    pinned SHA-256 in `tools/web/chrome.json`) on `tools/web/run.html` with the launch's options. No launch inherits another's
    compiled code, heap or caches, as no desktop process does.
  - The player reads its options from the page and saves its file there (`Regression/Player/Runtime/WebGLHost.cs` and
    `.jslib`). `players-run` writes the file where a desktop player writes it, and each launch's console to
    `logs/<launch>.log`.
  - The frames run through `setImmediate`, not the screen's 60 Hz `requestAnimationFrame`: uncapped, as the desktop
    players' frames are. The player asks for it on its first frame: Unity starts the page's loop at the screen's rate
    after the player's start-up code, which would undo an earlier call (the first CI run, 49074070974, ran at 60 Hz
    and took 7 minutes a launch).
- **No threads, no probes.** A browser gives a player no threads, so the thread-affinity probes are skipped
  (`probe: skipped`), and the tables say why. A desktop run that skipped them is refused.
- **No collector off.** Setting `GarbageCollector.GCMode` throws in a WebGL player, so "Heap B/op, GC off" is withheld,
  as for Unity 7's CoreCLR player, and the report says why. "Heap growth", with the collector running, is measured.
- **What the run records.**
  - The browser: version, headless, Puppeteer's version, the flags, and what the page saw (user agent, logical
    processors, WebGL renderer, cross-origin isolation).
  - Per launch: the main loop's timing when the player saved its file (the end of the measured work) and the clock's
    resolution.
  - The report refuses a run in another Chrome (`--chrome`, for trying the pipeline), a page that was not
    cross-origin isolated, a launch whose frames waited for the screen, and a record without the browser or the sizes.
- **Sizes, exact to the byte.** Each player's `Build/web.wasm` is read section by section: its preamble and every
  section's header and payload must add up to the file. Every file of the build is recorded too. The page shows both
  players and run 2's agreement. Their difference is the two libraries with their rows, not what a library adds to a
  game: that needs WebGL builds without a library, as "Code size" builds on desktop, which are not made.
- **On the page.** A WebGL series (`player-6000.0.85f2-il2cpp-release-webgl`) is a series of its own, published by the
  same rules from two dispatched runs on one CPU model, which must also share the browser (version, headless,
  Puppeteer, flags). Its heading and the header name the browser, the runner's CPU and what the page saw. Its ratios
  are never set against a desktop series', and the README's charts leave it out.

A build from CI can be run again on any machine with Node, for trying the pipeline (another Chrome: not for numbers):

```sh
gh run download <run id> -n head-to-head-webgl-builds-attempt1 -D benchmarks/HeadToHead/obj/Builds/WebGL
(cd benchmarks/HeadToHead/tools/web && PUPPETEER_SKIP_DOWNLOAD=true npm ci --ignore-scripts && node install-chrome.mjs)
python3 -B benchmarks/HeadToHead/tools/headtohead.py players-setup
python3 -B benchmarks/HeadToHead/tools/headtohead.py players-run --config il2cpp-release \
  --builds benchmarks/HeadToHead/obj/Builds/WebGL --out artifacts/head-to-head/players-webgl --passes 1
```

## Code size

What each library adds to an IL2CPP player, at Managed Stripping Level Minimal and High (#86 phase 2b).

Each of the four configurations is a Unity project of its own, generated by `headtohead.py sizes-setup` into
`obj/Sizes/<config>`. Each is built twice, by the configurations `il2cpp-size-minimal` and `il2cpp-size-high` of
`Regression/Player/Editor/RegressionPlayerBuild.cs`. Both are IL2CPP Release with OptimizeSpeed, and each sets its
stripping level and reads it back. The configuration's project defines come from `-regressionDefines`.

| Configuration | Variant | What it holds | Project defines |
|---|---|---|---|
| `base` | `H2HHand` | the hand-written twins, the harness, the player and UniTask; no library | `NOPE_UNITASK` |
| `nope` | `H2HNope` | base, NOPE's rows and NOPE as a game installs it | `NOPE_UNITASK` |
| `cfe` | `H2HCfe` | base, CFE's rows and CFE's `netstandard2.0` DLL (Unity 7: `net8.0`) as a plugin | `NOPE_UNITASK` |
| `both` | `H2HNope` | `nope`, with both of NOPE's backends compiled and the same call sites | `NOPE_UNITASK`, `NOPE_AWAITABLE` |

- **NOPE as a game installs it.**
  - `nope` and `both` reference the package by path in `manifest.json` (`com.kwanjoong.nope`) and its assembly
    `NOPE.Runtime`, instead of compiling NOPE's sources into the variant as the timed players do.
  - `link.xml` keeps the variant, the harness and the player whole, but not the libraries. So High strips
    `NOPE.Runtime` and CFE's DLL as it would in a game. Minimal keeps every package and user assembly whole.
  - `base` compiles `Scenarios/Common` with `Scenarios/Hand`, a catalogue without a library.
  - The size projects build no `Awaitable` row (no `H2HPlayer`). The probes of each variant are compiled in.
  - Every configuration lists Unity's modules `com.unity.modules.unitywebrequest` and
    `com.unity.modules.jsonserialize` (`SIZE_MODULES`, at the repository's versions), as a game holds Unity's default
    modules (#83). So `nope` and `both` hold `NOPE.Runtime`'s code behind `NOPE_WEBREQUEST_SUPPORT` and
    `NOPE_JSONSERIALIZE_SUPPORT`, which its asmdef defines only with those modules, and `base` pays what the modules
    themselves add: a delta over `base` stays NOPE's own. Runs before #83 (48793002576 and earlier) listed no module,
    and their NOPE held none of that code.
- **The configurations are round 1's** (`docs/design/experiments/positioning/unity/build.sh`), with one exception.
  - NOPE has no switch that turns its `Awaitable` backend off: `NOPE_AWAITABLE` is opt-in (#46). So `nope` is NOPE
    with the UniTask backend alone.
  - `both` adds `NOPE_AWAITABLE`, which compiles the second backend for the same call sites. Round 1's `both` also
    held CFE and its prototypes and was a speed build, so this `both` is not round 1's.
- **What is read.** `sizes-measure` reads GameAssembly's sections from the file itself: ELF section headers on Linux,
  and Mach-O load commands in the host's slice on macOS.
  - "Sections" is every loaded section with bytes in the file, the rule of round 1's `size -m` sum. On ELF that
    includes the dynamic linker's tables (`.rela.dyn`, `.rela.plt`, `.dynsym`, `.dynstr`, `.hash`, `.gnu.hash`,
    `.gnu.version*`, `.dynamic`), which a Mach-O dylib keeps in `__LINKEDIT`, outside any section, where `size -m`
    never counted them. In run 48875565940 they are 16.0% of `base`'s sections at Minimal and 16.2% at High, and
    22.6% of what NOPE adds at Minimal against 36.2% of what CFE adds. So ELF's sections are not round 1's measure: the tables list the
    tables' bytes as "Dynamic", and "Code" stays apart from both.
  - "Code" is the compiler's text section plus the `il2cpp` section, which holds every converted method
    (`IL2CPP_BINARY_SECTION_NAME`): round 1's `__text` and `il2cpp`. Another instruction section larger than 64 KB
    is a problem, as the count would miss it.
  - Both are exact to the byte. `size` cross-checks every section: `size -A` on Linux, `size -m -arch` on macOS. A
    host without a size tool for the file is a problem, as is a binary without code.
  - The file size moves in pages and is listed for reference only.
  - Also listed: `global-metadata.dat`, the generated C++ per assembly, and the IL that IL2CPP converted.
- **The smoke run.** Each build runs once in verify mode, frame-sliced at 4,096 operations per frame, as every
  head-to-head player runs ("Players").
  - It must be the build's player: its runtime facts (configuration, stripping level, Unity version, a release player)
    and its optimized assemblies (P-13: the variant, the harness, the player, UniTask and its library).
  - It must run every row the configuration builds, and every row of a family must return the family's checksum.
    `sizes-report` then compares each family's checksum across every configuration and level: `base`'s families have
    one row each, so only another configuration can disagree with them.
  - Its log must hold no crash. #192: a player can crash at quit and still exit 0.
  - In the tight loop, 4 of the 8 smoke runs of run 48770156266 hit #192's crash at quit (SIGSEGV at 0x20, after
    their output was complete), one of them with a non-zero exit. No frame-sliced player process has logged it (0 of
    168 in runs 48770156266, 48773122752 and 48761637547). Frame-slicing avoids that crash here; it does not fix it.
- **Refusals.** `sizes-measure` refuses a project whose `manifest.json` is not the one `sizes-setup` wrote, apart from
  Unity's build toolchain package. It reads `packages-lock.json` after the builds, as `players-run` does: each package
  must have resolved to the version `manifest.json` asks for, none but the toolchain may bring in another package
  (a dependency of NOPE's package would be counted as NOPE's), and the lock may hold no package that neither
  `manifest.json` nor the toolchain reaches (#83). The lock is recorded in full. `cfe`'s project must hold
  the DLL that `catalogue.json` pins. It also refuses build facts that are not the configuration's (level, defines,
  backend, optimization), and a player that lacks its library or holds another.
- **No linker root for NOPE (#83).** `sizes-measure` refuses a project whose linker files are not `Assets/link.xml` as
  `players.py` writes it (the variant, the harness and the player, never `NOPE.Runtime` or UniTask), with no other
  `link.xml` in its `Assets` or `Packages` or in NOPE's package. In `nope` and `both`, `NOPE.Runtime.dll` must be
  smaller at High than at Minimal: the evidence that the linker stripped it as a game's (run 48875565940: 160,768 B at
  Minimal, 14,336 B at High).
  - The sources the project compiles are read too (#224): its own (the harness, the rows, the players and their build
    script) and NOPE's package. Read with the source gates' lexer (`.github/scripts/cs_source.py`), they may name no
    linker root, such as `[DynamicDependency(..., "NOPE.Runtime")]`, `[Preserve]` or an `IUnityLinkerProcessor`. The
    exceptions are the two `[RuntimeInitializeOnLoadMethod]` entry points of the players (`SIZE_LINKER_ROOTS`).
  - The only response files allowed are the `csc.rsp` files `players.py` writes beside an assembly definition, holding
    `-define:` and `-langversion:` lines. A root or a response file could keep NOPE code that no row calls. The High
    check above sees only a whole assembly kept.
- **Stripped players (#83, #224).** `headtohead.py stripped-measure` reads the project of `full` (`sizes-setup --config
  full`) built as three Mono players by the configurations `mono-stripping-disabled`, `mono-stripping-minimal` and
  `mono-stripping-high`, and as an IL2CPP player by `il2cpp-size-high`. It runs each once as a size build's smoke run
  (every row, frame-sliced, checksums, no crash line), then once in the players' `adapters` mode (below). `full` is no
  size configuration: nothing measures it against `base`, so the budget and the published sizes stay those of the four
  configurations. It is `both`'s project with what the size builds leave out: the rows on Awaitable (`H2HPlayer`, as the
  Unity players have them; 37 rows where `both` runs 31) and NOPE's Unity adapters (`H2HAdapters`). It writes
  `stripped-full.json`, and refuses the same project problems, a build of another backend, level or defines, a player
  without `NOPE.Runtime`, a Mono High player whose `NOPE.Runtime.dll` is not smaller than the Disabled and the Minimal
  one's, an IL2CPP High player whose `NOPE.Runtime.dll` is not smaller than the Mono Disabled one's, and a Minimal
  player whose `UniTask.dll` is not smaller than the Disabled one's: the evidence that the linker ran at each level (run
  48882065072, of `nope`'s project: `NOPE.Runtime.dll` 159,744 B at Disabled, 160,768 B at Minimal, 14,336 B at High;
  `UniTask.dll` 476,672 B at Disabled, 472,064 B at Minimal; Minimal leaves `NOPE.Runtime` whole, hence the UniTask
  witness). CSharpFunctionalExtensions 3.7.0 fails in such Mono players at Minimal and High
  (`docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt`).
- **NOPE's Unity adapters in stripped players (#224).** No row of the catalogue calls `NopeJson` or `NopeWebRequest`:
  they have no CFE counterpart, and a request completes over frames, not within one call of the driver. Each player of
  `full` runs them once with `-headToHeadMode adapters -headToHeadRole full` (`Player/HeadToHeadPlayer.cs`;
  `Scenarios/Nope/NopeAdapters.cs`, compiled only with `H2H_ADAPTERS`): `NopeJson.FromJson` and `FromJsonOverwrite` on
  a `[Serializable]` class, white space (`EmptyJson`) and a syntax error (`InvalidJson`), then `GetText`, `GetBytes`
  and a refused request on UniTask and on Awaitable. The requests read a file of 44 bytes over `file://` and a loopback
  port that nothing listens on (`ConnectionError`), so no network is needed, and each text is chained into `NopeJson`
  with `Bind` and `Map`. `stripped-measure` compares each value with `ADAPTER_CHECKS` (an error by its kind: its
  message is Unity's), in order, and refuses a run in no frame, of another player, or with a crash line.
  - **What they allocate (#164).** The allocation suite measures calls that complete within one frame, so it measures
    the requests on .NET only (the Editor cannot, #317). After the checks, the same run measures them over frames
    (`NopeAdapters.Allocation`): after a full collection `GarbageCollector.GCMode` is `Manual`, as the players measure
    heap B/op (`FrameSliced`, GcOff), and the growth of `GC.GetTotalMemory(false)` over a second phase is divided by its
    requests (the first phase refills what the collection freed). A phase ends after 4,096 requests (1,048,576 reads
    of a finished request, 4,096 frames) or 16 MB of growth, which no request row reaches, 32 requests at a time, the
    player loop running until each has completed. The heap grows in 4 KB blocks, a byte per request over 4,096
    requests. The rows run after a warm-up that is not recorded (`hand.error` and `hand.text`, the most bytes and the
    most requests): the heap starts small in the player, and the row that first grew it, and the collector's tables
    with it, read 49 to 71 B per request too much (#281 review). Each adapter (`GetText`,
    `GetBytes`, `Send` and a refused `GetText`, on UniTask and on Awaitable; `ToResult` of a finished request) has a
    row by hand that makes the same request (`hand.*`), and the row `frames` is a frame alone. `ADAPTER_ALLOCATION`
    holds the rows; the gate's job summary (and `gate.md`) shows each player's B per request and the difference with the row by hand.
    Advisory (B-6): no number is gated, and a row that fails in the player says why there. A file without every row,
    in order and well formed, is a problem of the player.
- **The numbers to quote come from CI's Linux x64**, from a dispatch with `sizes` ("CI"), once `sizes-publish` has
  put them on the page ("Publishing").
  - `sizes-report` puts the four size files side by side. For each level it gives what `nope`, `cfe` and `both` add
    over `base`, and `both` over `nope`.
  - It refuses files of different commits, Unity versions, targets, binary formats or architectures, Unity packages
    (but NOPE's own) or build toolchains, a configuration given twice, and a file without both levels or without the
    packages its project resolved. Its output does not depend on the order of the files.
  - A macOS build gives other numbers (another compiler and format). A workstation's builds are a series of their
    own ("Code size on a workstation"); other local builds are for trying the pipeline.
- **The code-size gate (#83)** uses these builds, projects and files for what `nope` and `both` add over `base`
  ("The code-size gate").

From `dotnet/`, with the Unity Editor (one instance at a time), for each configuration:

```sh
python3 -B benchmarks/HeadToHead/tools/headtohead.py sizes-setup --config nope
for level in minimal high; do
  <Editor 6000.0.85f2> -batchmode -nographics -quit -projectPath benchmarks/HeadToHead/obj/Sizes/nope \
    -releaseCodeOptimization -executeMethod NOPE.Regression.Player.Editor.RegressionPlayerBuild.Build \
    -regressionConfig il2cpp-size-$level -regressionVariants H2HNope -regressionDefines NOPE_UNITASK \
    -regressionOut "$PWD/benchmarks/HeadToHead/obj/Sizes/Builds/nope/$level"
done
python3 -B benchmarks/HeadToHead/tools/headtohead.py sizes-measure --config nope \
  --builds benchmarks/HeadToHead/obj/Sizes/Builds/nope --out artifacts/head-to-head/sizes/nope
# after all four configurations:
python3 -B benchmarks/HeadToHead/tools/headtohead.py sizes-report artifacts/head-to-head/sizes/*/sizes-*.json
```

### Code size on a workstation

Unity 7's IL2CPP players for macOS, which CI does not build (#86 phase 3b). From `dotnet/`, with no other Unity
instance on the machine:

```sh
dotnet restore benchmarks/HeadToHead/Variants/H2HCfe/NOPE.Regression.H2HCfe.csproj --locked-mode
U7=/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/MacOS/Unity
python3 -B benchmarks/HeadToHead/tools/headtohead.py sizes-local --unity "$U7"
```

- **What `sizes-local` does.** For each configuration in turn:
  - `sizes-setup` into `obj/Local/<Unity version>/Sizes/<config>`;
  - a build at each level, each in an Editor session of its own, with the arguments of the CI jobs;
  - `sizes-measure`;
  - then it removes the project and its builds. Unity 7 also writes a solution, `global.json` and `NuGet.config`
    there, so every run starts from the project `sizes-setup` writes, with an empty Library.

  A build does not start with less than 25 GB free. Then `sizes-report` writes the run, with each build's log and
  facts and one `run.log` of all four configurations, into
  `artifacts/head-to-head/local/sizes-<Unity version>/<UTC start>/`. The Editor's bundle names the Unity version;
  `--unity-version` is for an Editor outside a bundle, and one the bundle contradicts is refused.
- **The same rows as Unity 6.** Unity 7 compiles against .NET, so `sizes-setup` evaluates the variants for `net8.0`
  and copies CFE's net8.0 asset, as `players-setup` does. It leaves out every row define, including
  `H2H_CFE_VALUETASK`, which the net8.0 evaluation sets. So each configuration builds the rows it builds on Unity 6.
- **CFE's define constraint.** Unity 7 checks a plugin's define constraint against the defines the Editor started
  with ("Players on a workstation"). A size project holds one variant, so on Unity 7 `sizes-setup` lifts the
  constraint of the `cfe` project's plugin; no other player is built there. `sizes-measure` still refuses a player
  that lacks its library or holds another.
- **The machine's load does not matter.** A size is not a timing. The size files record when the run started and the
  machine, not the load average.
- **Publishing a workstation's size runs.** `sizes-publish` takes them as a series per Unity version and target,
  `sizes-<Unity version>-<target>-workstation`, never paired with CI's `sizes`.
  - **The list of runs is the operator's.** Give `sizes-publish` every `sizes-local` run made of the commit with
    that Editor: the two to publish, and the others with `--also`, problems included.
  - **The pair.** Run 1 and run 2 are the first two runs without problems, in the order they started. Every run
    without problems must have built the same bytes, as in CI.
  - **Not publishable:** a run from a tree with uncommitted changes, or whose files do not say (`sizes-local` fails
    such a run, and `--also` lists it with that problem); a run without the time it started as a UTC time (a
    `sizes-measure` and `sizes-report` by hand), or without its machine's CPU model; a run whose builds name no Unity
    version, target or binary format. Run 1 and run 2 ran on one CPU model. A run's four size files are of one start
    and one machine, as a CI run's are of one event and one GitHub run.
  - **One machine's runs.** `--also` refuses a run of another CPU model than run 1's, or without the time it started
    as a UTC time, problems or not: the series is one machine's runs in the order they started. Its list names each
    run's CPU model and start, and `page --check` holds the committed list to the same.
  - **On the page**, the header and the section name the Unity version, the platform and format, and "workstation",
    and the header's machines name the workstation's CPU model. Each run is named by the UTC time it started. A
    Mach-O file has no section for the dynamic linker's tables, so the Dynamic column is 0, and its sections are not
    comparable with CI's ELF series.

### The code-size gate (#83)

`.github/workflows/code-size.yml` ("Code size and stripped players") builds `base`, `nope` and `both` as above, and
`full`'s project as the three Mono players and the IL2CPP High player of `stripped-measure`. `headtohead.py sizes-gate`
reads the run's four files (`sizes-base.json`, `sizes-nope.json`, `sizes-both.json`, `stripped-full.json`).

- **The budget.** `docs/testing/code-size-budget.json` holds 8 references: what `nope` and `both` add over `base`, in
  sections and in code, at Minimal and High. It also records the run that measured them, its commit, and what makes
  them comparable: the Unity version, the target, the binary format, the IL2CPP settings the size depends on
  (`il2cpp_compiler_configuration` Release, `il2cpp_code_generation` OptimizeSpeed, as `RegressionPlayerBuild.cs`
  builds `il2cpp-size-*`), the Unity packages the projects resolved (but NOPE's own), each configuration's defines and
  the rows it runs (this commit's catalogue: 13 for `base`, 31 for `nope` and `both`; each smoke run must run that
  many). A run where any of these differs is a problem, not a comparison, and so is a run whose builds differ from each
  other in Unity version, target, IL2CPP settings, binary format or architecture.
- **The verdict.** A delta fails when it is more than `threshold_percent` (10) above its reference, and when its
  reference is more than `stale_percent` (2) above it. The reference stays until a pull request records another, so
  the 10% adds up over pull requests. The 2% makes the budget follow develop down: a change that makes NOPE smaller
  records the smaller number. The resolution is 1 byte, from one build per configuration and level. The file size is
  reported, not gated. For a delta that fails, the output lists its sections and its generated C++ per assembly.
- **A decision.** A pull request whose growth is intended records it: `sizes-gate --write` with the run's files writes
  the run's deltas as the references. `.github/scripts/check_ratchet.py` counts a raised reference, a raised
  percentage, a reference removed and the file deleted as loosenings, and so is a narrower or other measurement: a
  configuration, a level, a define or row of a configuration, or a Unity package that the old budget names and the new
  one does not, or a target, binary format or IL2CPP setting of the old budget that the new one changes or drops.
  The Ratchet check fails on any of these unless a maintainer adds the label `ratchet-loosening`. A lower reference, a
  wider measurement and a changed version (of Unity, UniTask or the toolchain) need no label; the gate itself compares a
  run only with a budget of the same versions. `--write` refuses a run with problems, files that no
  run of CI wrote, and a working tree with changes, and keeps the budget's percentages.
- **The players.** Ten smoke runs: `full` as Mono at Disabled, Minimal and High and as IL2CPP at High
  (`stripped-measure`), and IL2CPP at Minimal and High for `nope`, `both` and `base`. Every one must pass, and each
  family's checksum must be the same in all of them and in `base`'s hand-written twin. Each of `full`'s four players
  must also have run NOPE's Unity adapters, each as it should. Any problem of the four files fails the gate too, so a
  linker file that names NOPE, a player whose assemblies show no stripping (above), or a smoke run of fewer rows than
  this commit's catalogue builds for its configuration, fails it.

```sh
python3 -B benchmarks/HeadToHead/tools/headtohead.py sizes-gate <run>/*/sizes-base.json <run>/*/sizes-nope.json \
  <run>/*/sizes-both.json <run>/*/stripped-full.json          # --write records the run's deltas
```

## CI

`.github/workflows/benchmark-head-to-head.yml` runs on pull requests that touch this folder, the page and its tables
(`docs/benchmarks/head-to-head.md`, `docs/benchmarks/head-to-head/`) or the regression code it compiles or imports
(`Regression/Harness`, `Regression/Host`, `Regression/Player`, `Regression/tools/regression.py` and `players.py`), and
by dispatch. It
is not a required check. Jobs: the script's self-tests, and a run with its report per framework (net8.0, net9.0) on
`ubuntu-latest`, about 21 minutes each. The suite's C# projects are in `NOPE.sln`, as the regression suite's are:
.NET CI builds and formats them, and runs `Tests/` on every pull request, with a floor in
`dotnet/tests/test-floors.json`. The artifact
`head-to-head-coreclr-<framework>-attempt<N>` holds the raw files and `tables-coreclr-<framework>.json`.

Dispatched with `players` (`gh workflow run benchmark-head-to-head.yml --ref <branch> -f players=true`), on any
branch, the workflow also runs the players ("Players"): a job per configuration (Mono, IL2CPP Release) that generates
the project, builds the two players with game-ci and the repository's Unity secrets as `benchmark-players.yml` does,
and runs and reports them; `-f coreclr=false` leaves out the CoreCLR jobs. Pull requests do not run the players. The
artifact `head-to-head-player-<config>-attempt<N>` holds the raw files, `tables-player-<config>.json` and `.md`, and
the build facts. With `-f frames_compare=true` as well, each player job runs its builds a second time at 1,024
operations per frame (`run-1024/`, `tables-player-<config>-1024.json` and `.md`, about 10 more minutes) and compares
the two runs (`players-frames`: `frames-player-<config>.json` and `.md`, also in the job summary); the Mono job runs it
as the control of the IL2CPP one. The 1,024 run starts only when the 4,096 run's report passed.

Dispatched with `sizes` (`-f sizes=true`), the workflow builds the code-size players ("Code size"):
- **The job per configuration** (`base`, `nope`, `cfe`, `both`) generates the project. game-ci then builds it at
  Minimal and at High; the defines are joined with commas, as game-ci passes `customParameters` unquoted. Last,
  `sizes-measure` reads both builds and runs each once. Each job takes about 30 minutes.
- **The report job** runs `sizes-report` on the four size files and writes the job summary.
- **The artifacts** are `head-to-head-sizes-<config>-attempt<N>` (the size file, the smoke runs and the build facts) and
  `head-to-head-sizes-report-attempt<N>` (`tables-sizes.json` and `.md`).
- **Re-runs.** Re-run every job of a dispatch, not only the failed ones: the report job reads only the artifacts of its
  own attempt.
- **Not required.** Like the players, these jobs are dispatch only. No pull request runs them, and none is a required
  check.

`.github/workflows/code-size.yml` is the code-size gate's own workflow (#83; "The code-size gate"). It runs on every
pull request into `develop`, on every push to `develop` and on dispatch:
- **What changed.** The job `changes` runs `headtohead.py gate-changes`: a pull request's own changes (from the merge
  base) or a push's, against `GATE_INPUTS` (NOPE's package, the Unity manifest, the budget, this suite's tools,
  scenarios, variants and player, the regression suite's harness, player, catalogue, variants, `players.py` and
  `regression.py`, the MSBuild files and SDK pin, the workflow and the scripts it runs, `cs_source.py`,
  `attempt_artifacts.py` and `code_size_retry.py`; never a Markdown file). The MSBuild files are those
  MSBuild reads on its own: `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props` and
  `Directory.Build.rsp` (whose switches `dotnet msbuild` takes as its own) in every folder above a project that
  `sizes-setup` evaluates, up to the repository's root, whether the file exists today or not. Paths are read as git stores them (`-z`, no quoting), so a file named in any script counts. A pull request's run
  that does not compare from the merge base fails. A dispatch always builds. With an input changed, the job also runs
  this script's self-tests.
- **The builds.** With an input changed, the jobs `sizes` (`base`, `nope`, `both`, as the size jobs above) and
  `mono-players` (`full`'s project as three Mono players and an IL2CPP player at High, then `stripped-measure`) build
  and run the players, about 15 minutes each. Each pulls the Editor image first, up to three times (Docker Hub sometimes answers 5xx).
  Each `game-ci/unity-builder` step passes `-regressionBuildLog build.log` and is paired with `.github/scripts/code_size_retry.py` (#328):
  when a build fails because `il2cpp --convert-to-cpp` or `UnityLinker` segfaulted (`exit 139` / `Segmentation fault`)
  — or the Unity process itself exited with `139` without a compile error or clean build failure — and no size table
  (`sizes-*.json`, `stripped-*.json`) exists yet, that build runs **once more**. Every other failure (C# compile
  errors, real build errors, non-139 linker/il2cpp errors, size over budget, a crash after a table exists, or a second
  segfault on retry) stays red immediately. When a retry runs, the crashed build's log is kept in the artifact as
  `builds/<build>.segfault-1.log`, and the build verdict prints a `::warning::` annotation and records the build, crash
  reason, and retry outcome in the job summary. Every crash seen so far ended Unity with exit code 1, so `build.log`
  is all the check can tell a segfault by. The build verdict therefore also fails a build that passed without
  leaving it, or without its `[Log] RegressionPlayerBuild: … Succeeded in` entry. The artifact keeps each build's
  last log as `builds/<build>.log`. Their
  artifacts are `code-size-sizes-<config>-attempt<N>` and `code-size-mono-players-attempt<N>`.
- **The verdict.** The job "Code size and stripped players" always runs; it is the check to require on `develop`. It
  fails closed: it passes at once only when `changes` succeeded and said that no input changed (`run` is `false`), and
  judges only when `changes` said `run` and `unity` are both `true`; any other value fails it. With an input changed but
  no Unity secrets (a pull request from a fork), it fails and says how a maintainer runs it: push the change to a branch
  of this repository and open the pull request from there (a dispatch builds the branch's head, not its merge into
  `develop`, so it does not judge the pull request). Otherwise it runs `sizes-gate` on the four files (with files
  missing, it names what it lacks), writes the job summary and `code-size-verdict-attempt<N>` (`gate.json`,
  `gate.md`), and also fails when a build job did not succeed.
- **Re-runs.** *Re-run failed jobs* is still enough after a failure that does not auto-retry (a Docker Hub 5xx, two
  segfaults in a row, or another transient runner failure): it runs the
  failed jobs and the verdict again, and the verdict reads each build job's artifact from the newest attempt of the
  run that has it (`.github/scripts/attempt_artifacts.py`, #224). A job that passed keeps the artifact of the attempt
  that ran it; every attempt of a run builds the same commit, and the script refuses an artifact that names another
  run, another head commit or a later attempt, or two of one name, and then downloads nothing (#249).
  `sizes-gate --write` also takes the files of one run's attempts, and records the newest attempt in the budget.
- **Develop (#224).** Strict up-to-date checks are off on `develop`, so two pull requests that each pass can together
  put it over the budget, and the push run of the second merge fails.
  - The job "Tracking issue" of a push run that judged (or whose `changes` failed) runs
    `headtohead.py gate-tracking-issue`. A failure opens the issue "The code-size gate fails on develop (#224)", with
    what the gate named (`gate.json` of the verdict's newest attempt), or comments on the open one. A pass comments on
    the open one, and a person closes it. The issue is the bot's, found by its title or by the mark in its body, as
    the nightly player benchmarks' issue is. It is the only job of the workflow with `issues: write`. The job runs
    one at a time across push runs (job `concurrency` group `code-size-tracking-issue`, #249), so two push runs that
    fail together open one issue; a run cancelled by hand says nothing. A dispatch runs "Tracking issue (dry run)",
    which says what a push run would do and writes nothing.
  - When a pull request's verdict fails, the step "Where develop stands" (`headtohead.py gate-develop`) adds develop's
    last push run that built the players, and the open tracking issue, to the failure and the job summary. If that
    run failed, a delta of the pull request may hold growth that is not its own. The step never changes the verdict.

### Publishing

1. Dispatch the workflow on the branch to publish (`gh workflow run benchmark-head-to-head.yml --ref <branch>`), at
   least twice, and without pushing in between, so that every run measures one commit: separate runs, not re-runs,
   so that the second is an independent sample. A pull request's run measures the merge commit, which is not
   published. The hosted runners differ in CPU model (eight runs on one day drew AMD EPYC 7763, 9V45 and 9V74, Intel
   Xeon Platinum 8370C and 8573C, Xeon 6973P-C and 6975P-C), and the two runs of a framework must share one: dispatch
   again until each framework has two runs on one model. The tie-breaker, when more than one model ends with two
   runs: per framework, go through the runs without problems in the order they were dispatched (run id), and stop at
   the first CPU model to reach two runs. Its first run is run 1, its second the reproduction. Not the pair that
   agrees best, nor the model with the most runs. The two frameworks may use different pairs.
2. Download every run's artifacts (before any re-run: a re-run hides the earlier attempt's artifacts).
3. For each framework: `headtohead.py publish RUN1/tables-coreclr-<fw>.json RUN2/tables-coreclr-<fw>.json --also
   <the tables of every other run dispatched on the commit>`. It refuses a run with problems, a local run (but a
   workstation's player runs, "Players on a workstation"), a pull request's run, the same run twice (two attempts of
   one run included), run 1 dispatched after run 2, two runs of different commits, runtimes, passes or mixed-mode
   settings, two runs on different CPU models, a run in `--also` of another framework or commit, and a pair other
   than the one the tie-breaker of step 1 picks among all the runs given. A run in `--also` with problems, or of
   another experiment than run 1 (another runtime, number of passes or mixed-mode settings), is listed with the
   reason: the tie-breaker skips it, and the page quotes none of its comparisons. It copies the two runs' tables to
   `docs/benchmarks/head-to-head/`, writes `coreclr-<fw>-runs.json` (every run given: its id, date, CPU model,
   commit, role, problems, and for the runs not used their comparisons), and regenerates the page and `samples.csv`.
   It writes nothing unless it can write all of these.
4. For each player configuration (#86 phase 3): the same, with `-f players=true` on the dispatches of step 1 and the
   tables of step 2's `head-to-head-player-<config>-attempt<N>` artifacts: `headtohead.py publish
   RUN1/tables-player-<config>.json RUN2/tables-player-<config>.json --also <every other run's>`. A player job draws
   its own runner, so its CPU model is its own, and the tie-breaker runs per configuration. Besides step 3's
   refusals, it refuses a run of another series (another configuration, Unity version or build target, in either
   position or in `--also`), a run at another frame size than 4,096 (in either position or in `--also`), a run whose
   probes did not finish or that has no heap B/op with collection off, and two runs that differ in the runtime as the
   build made it, CFE as the players held it, the Unity packages or the rows left out. In `--also`, a run whose probes
   did not finish, that has no heap B/op with collection off or that differs from run 1 in one of these is listed with
   the reason, as in step 3. It writes `player-<Unity version>-<config>-<target>-run1.json`, `run2` and `runs`.
5. The sizes: dispatch with `-f sizes=true` at least twice on the commit, and run `headtohead.py sizes-publish
   RUN1/tables-sizes.json RUN2/tables-sizes.json --also <every other size run's>` with the `head-to-head-sizes-report`
   artifacts. A size has no spread, so the rule is not the timings': run 1 and run 2 are the first two size runs
   without problems in dispatch order, and every size run without problems must have built the same bytes (each
   configuration's sections, dynamic tables, code, file and metadata, the generated C++ and the libraries' IL, at
   both levels), or nothing is published: a build that is not reproducible has no size to quote. It also refuses a
   local build (but a workstation's size runs, "Code size on a workstation"), one from a tree with uncommitted
   changes, the same run twice, run 1 dispatched after run 2, two runs of different series, commits, Unity versions,
   targets, formats, Unity packages, toolchains, configurations or CFE DLLs, CFE other than catalogue.json's pin (its
   netstandard2.0 asset; on Unity 7 its net8.0 asset), and a run in `--also` of another series, Unity version, target
   or format, or one without problems built with other packages, toolchain, configurations or CFE. A run in `--also`
   built from a tree with uncommitted changes is listed as not publishable. It writes `sizes-run1.json`,
   `sizes-run2.json` and `sizes-runs.json` (every size run given, with a digest of its numbers); a workstation's
   series, `sizes-<Unity version>-<target>-workstation-run1.json`, `run2` and `runs`.
6. Commit. `test_headtohead.py` checks that the committed page is what the committed tables give
   (`headtohead.py page --check`, which applies the refusals of steps 3 to 5 to the committed tables and run lists as
   well, and checks that what a list says of runs 1 and 2 is what their tables say). The list of runs is what
   `publish` was given; GitHub's list of the workflow's runs on the commit audits
   it. A dispatch with `coreclr=false` (the players only) is on GitHub's list but is not a CoreCLR run: it has no
   `tables-coreclr-<fw>.json`, and is neither given to `publish` for a framework nor missing from its list; likewise
   a dispatch without `players` for a player series and without `sizes` for the sizes.
7. Regenerate the README's charts (#232) in the same commit: `python3 dotnet/benchmarks/HeadToHead/tools/charts.py`
   writes `docs/benchmarks/charts/` from the committed tables, by the page's rules (a ratio only when it is
   reproduced). A WebGL series is left out: the charts are of the desktop runs the READMEs describe, and the WebGL
   series has its own section on the page. The *Docs* workflow runs `charts.py --check` on every PR and fails while a
   chart differs from the tables. The numbers the four READMEs and the performance guides quote in their text are not generated: check them
   against the new page (CONTRIBUTING.md, *The README's charts and numbers*).

### A new CFE version

`headtohead.py cfe-latest` compares the pin with NuGet's newest stable version: exit 0 when they are the same, 1 when
they are not, 2 when NuGet cannot be read (unknown, never a pass). It runs at every release (#213): *Prepare release*
writes its result into the release PR's body and run summary (`release.py cfe-check`), and the release PR's *Release
rules* check repeats it on every run, as a notice when the pin is current and as a warning when it is not or is unknown,
also in its job summary. A newer CFE warns, it does not block the release (the maintainer's decision on #213): moving
the pin needs new published runs, which is too heavy to force at release time, so it is a release of its own. To move the pin:
set `CfeVersion` in `Directory.Packages.props`; from `dotnet/`, `dotnet restore --force-evaluate` of
`benchmarks/HeadToHead/Host/NOPE.HeadToHead.csproj` and `benchmarks/HeadToHead/Tests/NOPE.HeadToHead.Tests.csproj`
(updates the lock files); `headtohead.py cfe-pin` (writes the package's
content hash and its DLLs' SHA-256 into `catalogue.json`, after checking the NuGet cache against the lock file); run the
self-tests; publish new runs. The page always names the version it measured. The migration guide pins CFE on its own
(`dotnet/migration/Directory.Packages.props`, #87): move it in the same release, and its tests list the families that
came or went.

`.github/workflows/benchmark-web.yml` runs the WebGL players ("WebGL players") by dispatch
(`gh workflow run benchmark-web.yml --ref <branch>`, `-f passes=<n>`) and on Sundays at 04:17 UTC, which checks that
the pipeline still works (a scheduled run measures the default branch and is not published). It never runs on pull
requests and is not a required check. One job builds both players, runs them and reports them. The artifact
`head-to-head-player-webgl-attempt<N>` holds the raw files, `tables-player-webgl.json` and `.md` and the build facts;
`head-to-head-webgl-builds-attempt<N>` holds the two players, for 14 days.

## Files

| Path | What |
|---|---|
| `catalogue.json` | the rows, the variants, the pinned CFE (version, author, license, content hash, DLL hashes) |
| `not-measured.md` | what CFE offers that the suite does not measure; printed on the page |
| `Directory.Packages.props` | `CfeVersion`, on top of the repository's central package versions |
| `Scenarios/Common` | data, hand-written twins, drivers, catalogue builder, affinity probes (both variants); `AsyncAwaitable.cs`, the players only |
| `Scenarios/Nope`, `Scenarios/Cfe` | each library's rows and probes; `NopeAwaitable.cs`, the players only |
| `Scenarios/Hand` | the empty library of the code-size configuration `base`: the hand-written twins and probes only |
| `Player/` | the players' probe mode (`HeadToHeadPlayer.cs`), copied into the players' and the size projects |
| `Variants/` | the two variant projects and their shared `HeadToHead.targets` |
| `Host/` | the host: the regression host's sources, linked, and `HeadToHeadProgram.cs` |
| `Tests/` | C# self-tests (catalogue, checksums, outcomes, error folding, twins, drivers, probes and their deadline, refusal of unoptimized code) |
| `tools/headtohead.py`, `tools/test_headtohead.py` | the runner, the report, the page, the players (setup, run, report); their tests |
| `tools/web/` | the WebGL players' launcher (`run-page.mjs`, `run.html`), verified Chrome installer (`install-chrome.mjs`, `chrome.json`), and pinned Puppeteer (`package.json`, `package-lock.json`) |
| `tools/charts.py`, `tools/test_charts.py` | the README's charts (`docs/benchmarks/charts/`, #232), generated from the page's tables; their tests |
| `obj/Unity`, `obj/Builds` | the players' Unity project and builds (generated, git-ignored) |
| `obj/Sizes` | the code-size projects and their builds (generated, git-ignored) |
| `obj/Local/<Unity version>` | a workstation's projects and builds per Unity version: the players' project (`Unity`) and builds (`Builds/<config>`, with `local-build.json`) of `local`, and the code sizes' (`Sizes/<config>`) of `sizes-local` (generated, git-ignored) |
