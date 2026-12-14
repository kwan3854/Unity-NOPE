# Positioning experiments (issue #45)

Throwaway code behind the numbers in [`docs/design/positioning.md`](../../positioning.md). It compares NOPE
(the package sources of this repository, untouched) with CSharpFunctionalExtensions 3.7.0 from NuGet and with
hand-written baselines, on every runtime a Unity project can run on.

The committed reports fall into two rounds (each report file records its round and commit in its header):

- **Round 2 (`develop` at `022f845`, version 1.4.1 in `package.json`, including #46; harness at `a7a4805`):**
  `results/coreclr-net9.md`, `results/unity-6000.0.85f2-il2cpp-player.md`, `results/unity-6000.0.85f2-mono-player.md`,
  `results/unity-6000.0.85f2-mono-player-stripping-minimal.md`, `results/unity-7000.0.0a23-coreclr-player.md`,
  `results/unity-7000.0.0a23-il2cpp-player.md`, `results/ensure-error-factory-overload.md`, and
  `results/upm-package-depending-on-cfe.md`.
- **Round 1 (stale relative to `022f845`: measured at commit `04779a1`, first-round harness):**
  `results/il2cpp-code-size-6000.0.85f2.txt` (byte-exact `sections`/`code` bytes were read via `size -m` from
  those preserved round-1 builds rather than rebuilt at `022f845`, so the deltas must be re-measured on
  `develop` before a CI size gate uses them), `results/mono-stripping-6000.0.85f2.txt` (not rerun; the
  Minimal failure was separately reproduced in round 2 by `unity-6000.0.85f2-mono-player-stripping-minimal.md`),
  `results/unity-6000.0.85f2-mono-jit.md`, `results/coreclr-net9-isolated-rows.md`,
  `results/coreclr-net9-benchmarkdotnet.md`, and `results/burst-check-6000.0.85f2.md`.
- **#82 (PR #199, IL2CPP players of this harness at cc4341e, a6a558f's runtime and v1.6.0):**
  `results/issue82-il2cpp/`, with its own README (players, commands, statistics, scripts). `summarize.py` does not
  read it.

**Third-party code.** Nothing is vendored and no binary is committed. The scripts restore
CSharpFunctionalExtensions 3.7.0 (MIT), UniTask 2.5.10 / 2.5.11 (MIT) and BenchmarkDotNet 0.14.0 (MIT) from
NuGet and OpenUPM into the local caches; the generated Unity projects copy the CFE DLL from the NuGet
cache and are git-ignored.

Nothing here is part of the package and nothing here is built by Unity when the repository is opened:
the directory is outside `Assets/` and `Packages/`.

## Layout

| Path | What it is |
|---|---|
| `Scenarios/` | The benchmark scenarios, shared by every harness. `BenchList.cs` is the list of rows; `NopePrototypes.cs` holds the experimental overloads (state-passing, struct functors, sync fast path with and without the exception guard) that are **not** part of NOPE; `AsyncNopeAwaitable.cs` is the async flow on NOPE's `Awaitable` backend (Unity players only) |
| `NopeRuntime/` | A project that compiles `Packages/Unity-NOPE/Runtime/**/*.cs` as they are, for `net9.0` and `net48` |
| `Console/` | Console harness. `net9.0` runs on CoreCLR, the `net48` build runs on the Mono that ships inside the Unity editor |
| `Bdn/` | BenchmarkDotNet versions of the key rows, to cross-check the console harness on CoreCLR |
| `unity/` | Scripts and templates that generate throwaway Unity projects and build players: IL2CPP and Mono on Unity 6, CoreCLR and IL2CPP on Unity 7 |
| `unity/burst/` | A small project that asks Burst to compile four methods |
| `unity/stripping-check.sh` | Builds players with managed stripping (Mono on Unity 6, CoreCLR on Unity 7) and runs every scenario once |
| `unity/template/NopeUnity/` | Copied into the variants that hold NOPE: the `SerializableMaybe<T>` round trip of #85 (a prefab and two `ScriptableObject` assets that the Editor writes before each build, and the player's check of every field) |
| `unity/adapters-player-check.sh` | Runs the tests of NOPE's R3 and MemoryPack adapters (#88) from `dotnet/tests/NOPE.Coexistence/Unity` in an IL2CPP player at Managed Stripping Level High, with any Unity version (Unity 7 has no CI: #134) |
| `unity/upm-bridge-check.sh`, `unity/upm-bridge/` | A throwaway UPM package that depends on `org.nuget.csharpfunctionalextensions` from OpenUPM and uses `UnityEngine`: can Unity resolve, compile and run it? |
| `OverloadProbe/` | What existing `Ensure(predicate, null / default)` calls do once an `Ensure(predicate, errorFactory)` overload exists (issue #91). `OverloadProbe/run.sh > results/ensure-error-factory-overload.md` |
| `results/` | Reports written by the runs below. `summary.md` is generated from them by `summarize.py` |

## Reproduce

Requirements: macOS on Apple silicon, .NET 9 SDK, Unity 6000.0.85f2 with *Mac Build Support (IL2CPP)*,
optionally Unity 7000.0.0a23 (its steps are skipped when it is not installed).

```sh
./run-all.sh                      # everything; about two hours, most of it Unity builds and BenchmarkDotNet
STEPS="console" ./run-all.sh      # one step: builds | players | console | isolated | sizes | stripping | upm | burst | bdn
python3 summarize.py results > results/summary.md   # also done at the end of run-all.sh
```

Other versions: `./run-all.sh <unity-6-version> <unity-7-version>`.

The throwaway Unity projects reference `Packages/Unity-NOPE` by path. Unity 7 (7000.0.0a23) writes
`*.gen.csproj` and `*.Analyzers.gen.props` next to the assembly definitions of such a package, and a Unity 6
editor that opens the package afterwards adds a `.meta` for each. `unity/build.sh` deletes them when it ends;
if a run is interrupted, check `git status` for them before committing anything under `Packages/`.

## Scenarios

One realistic flow, a shop purchase: find the item, check the level, check the gold, reserve an inventory
slot, compute the receipt, fold to an `int`. The same flow is written by hand (the baseline), with NOPE and
with CFE; a checksum over 4,096 operations proves that all variants compute the same thing (`Checksum`
column: `ok`).

1. Sync pipeline, `enum` error: 70 % success mix, all succeed, all fail at the first step.
   Lambdas that capture their context versus lambdas that capture nothing (`static`).
2. Sync pipeline with other error payloads: `string`, a plain `struct`, a `struct` with `IEquatable<T>`.
3. `Maybe`: dictionary lookup, filter, map, default.
4. Async pipeline in which every step completes synchronously (a cache hit). On UniTask, `Task`,
   `ValueTask` (where the runtime loads CFE's `net8.0` asset) and, in Unity players, `Awaitable`.
5. Async pipeline with two real suspensions per operation.
6. Thread affinity: which thread runs the continuation after background work, for three kinds of source
   (`Task.Run`, a completion source set on a pool thread, a step that switches to the thread pool); console
   harness only.
7. Unity objects (players only, `unity/template/Assets/Bench/UnityObjectBenches.cs`, #85): `Maybe<T>.FromAlive`,
   `SerializableMaybe<T>.ToMaybe()`, `WhereAlive` and `TryGetAlive` on live and on destroyed `GameObject`s, next to
   `Maybe<T>.From`, Unity's `!=` and Unity's `!=` followed by `From` (what any conversion that checks liveness must
   do at least). Each row calls its operation directly in its loop, without the delegate per operation of the other
   rows, so that the ratios to `From` are not understated. `-benchFilter "7. Unity objects"` runs this group alone.

Every report also records whether a callback that throws on an already-completed source faults the
returned task (the contract of NOPE's async operators) or escapes from the operator call, for NOPE and for
the two fast-path prototypes. A player report records what each library's `Maybe` does with a destroyed
`GameObject` (`Destroyed UnityEngine.Object`) and, in the variants that hold NOPE, what `Maybe<T>.FromAlive` does
after `DestroyImmediate`, after `Destroy` and the end of the frame, with an unassigned serialised field and with a
live object read from the scene (`UnityObjectProbe`, which `BuildScript` saves into it), and whether the
`SerializableMaybe<T>` fields of the prefab and the assets came back as written (#85).

## Measurement traps found on the way

Each of these produced wrong numbers before it was fixed. They are handled in the code and described in
`positioning.md`, section 8.2.

1. `GC.GetAllocatedBytesForCurrentThread` is unusable on Unity's Boehm-based runtimes: an IL2CPP player
   traps on it, a Mono player returns a constant (every row reads 0 B). The players measure managed heap
   growth with the collector disabled instead.
2. On IL2CPP, UniTask returns its pooled async runners from the player loop. A tight loop never pumps the
   loop, so every operation appears to allocate. The player harness slices the work across frames.
3. `Task` continuations are posted to `UnitySynchronizationContext`. A driver that blocks the main thread
   deadlocks. The `Task` rows remove the context, which is the best case for `Task`.
4. Unity compiles the scripts of a player unoptimised when the build is started from the command line,
   unless `-releaseCodeOptimization` is passed (seen here on 7000.0.0a23). Precompiled DLLs (CFE) are not affected, which makes
   the DLL look several times faster than the source packages.
5. CoreCLR runs new code in tier 0 first. A frame-sliced benchmark of a few milliseconds is over before the
   optimised code is installed; the warm-up needs pauses.
6. Unity merges its default package set into the manifest of a folder it opens for the first time, which
   adds megabytes of unrelated code to an IL2CPP size comparison. `unity/build.sh` detects this and rebuilds.

## One process or many (CoreCLR only)

BenchmarkDotNet runs every benchmark in its own process. A delegate call inside an operator then sees a
single lambda, and the JIT's profile-guided devirtualisation inlines it. The console harness and the player
harness run all rows in one process, where the same call sites see many lambdas, as they do in a game.
For non-capturing lambdas on CoreCLR the two situations differ by a factor of almost two (NOPE: 6.5 ns
alone, 11.7 ns in the shared process). `results/coreclr-net9-isolated-rows.md` (step `isolated`) repeats the
rows with one process each and reproduces the BenchmarkDotNet numbers. Mono and IL2CPP have no such
mechanism.

## Noise

The numbers in `results/` were taken on a machine shared with other jobs (load average far above the core
count during some runs). The harnesses therefore run several interleaved passes over all rows, and the
reports contain the median and the minimum of the timed iterations. The summary uses the minimum, which is
the better estimate of the undisturbed cost in that situation. Runs were repeated until the median stayed
within 25 % of the minimum for almost every row; conclusions in `positioning.md` rely on differences that
are much larger than that spread.
