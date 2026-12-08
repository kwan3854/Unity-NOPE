# NopeAudit: the measurements behind `docs/design`

A small, self-contained benchmark and probe set. It is not part of the package and Unity never imports it
(it lives outside `Assets/` and `Packages/`). Its job is to make every number in the design documents
reproducible.

It compares three variants of the same API on the same scenario source:

| Variant | What it is |
|---|---|
| `current` | The shipping package, compiled from `Packages/Unity-NOPE/Runtime` |
| `next` | A prototype of the proposed changes ([`src/Prototype/Prototype.cs`](src/Prototype/Prototype.cs)) |
| `next+inline` | The prototype with `AggressiveInlining` on the small extension methods |

The prototype covers only what the scenarios call. It is evidence for the design, not an implementation to copy.

## Layout

```
src/Common/       Domain types and MiniHarness (portable timing harness)
src/Prototype/    The prototype API (namespaces NopeNext / NopeNextInl)
src/Scenarios/    One scenario file, compiled once per variant
src/Hosts/        Console host, BenchmarkDotNet host, case registry
proj/             .NET projects (net9.0 and net48) for the above
unity/            Player runner, semantics probes, build, probe and code-size scripts for Mono and IL2CPP players,
                  and build-coreclr-player.sh for a Unity 7 CoreCLR player
tools/            summarize.py: raw tables -> results/SUMMARY.md
                  clean_run.py: repeats a console run that other load on the machine disturbed
                  linkmap_diff.py: which functions a code-size difference consists of
results/          Raw result tables and the generated summary
probes/           Single-question compile and run probes, each with its own README
run-console.sh    CoreCLR and Unity-Mono console runs
```

## Requirements

- .NET SDK 9
- For the Unity runs: Unity 6000.3 with the *Mac Build Support (IL2CPP)* module, and a checkout of
  [UniTask](https://github.com/Cysharp/UniTask) (2.5.10 was used)
- For the Unity 7 CoreCLR player: a Unity 7 alpha Editor (7000.0.0a23 was used) and UniTask 2.5.11 or newer.
  UniTask 2.5.10 does not compile there: its Editor code uses `TreeView`, which is obsolete as an error in
  Unity 7.
- macOS for the scripts as written (the build target is `StandaloneOSX`, arm64)

## Running

```sh
cd docs/design/experiments/NopeAudit

# 1. CoreCLR (mixed three times, isolated, PGO off, tiering off) and Unity's Mono as a console process.
#    On a machine that is never idle, AUDIT_ATTEMPTS, AUDIT_IDLE and AUDIT_IDLE_WAIT bound the retries
#    (see tools/clean_run.py). The committed tables are one pass with AUDIT_ATTEMPTS=3 AUDIT_IDLE=55
#    AUDIT_IDLE_WAIT=10, then a second pass with AUDIT_RESUME=1 AUDIT_SPEED=1.17, which redid the eleven
#    processes that another build on the machine had disturbed and kept the rest.
MONO="/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/Resources/Scripting/MonoBleedingEdge/bin/mono"
./run-console.sh results "$MONO"
AUDIT_RESUME=1 ./run-console.sh results "$MONO"   # optional: redo only the runs that did not pass the checks

# 2. BenchmarkDotNet on CoreCLR (isolated and mixed call sites); about 30 minutes
dotnet run -c Release --project proj/NopeAudit.Bdn -- --filter '*'

# 3. Unity players: Mono, IL2CPP "Faster runtime", IL2CPP "Faster (smaller) builds"
UNITY=/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity
UNITASK=/path/to/UniTask/src/UniTask/Assets/Plugins/UniTask
unity/setup-unity-project.sh /tmp/NopeAuditProject "$UNITASK"
unity/build-players.sh /tmp/NopeAuditProject "$UNITY" /tmp/NopeAuditOut
#    copy /tmp/NopeAuditOut/result-*.tsv to results/ under the names listed in tools/summarize.py

# 4. Semantics probes: Editor (Debug and Release code optimization), Mono player, IL2CPP player
unity/run-probes.sh /tmp/NopeAuditProject "$UNITY" /tmp/NopeAuditOut
#    copy /tmp/NopeAuditOut/probes-*.tsv to results/

# 5. IL2CPP code size: package footprint and per-variant use (fourteen player builds, each with a linker map)
unity/code-size.sh /tmp/NopeAuditProject "$UNITASK" "$UNITY" /tmp/NopeAuditOut
#    copy /tmp/NopeAuditOut/il2cpp-code-size*.tsv to results/ (the maps are about 45 MB each and are not kept)

# 6. Unity 7 CoreCLR player. A project opened with Unity 7 cannot go back to Unity 6, so it gets its own folder.
#    Do not run two Unity 7000.0.0a23 batch builds concurrently on the same machine: concurrent builds hang in
#    CompileScriptsForPlayerSync with no log output until serialized.
#    Builds two players: one with -releaseCodeOptimization (three timing runs and the probes) and one without
#    it, which shows that a batch-mode build is a Debug build by default (finding P-13).
UNITY7=/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/MacOS/Unity
UNITASK_2_5_11=/path/to/UniTask-2.5.11/src/UniTask/Assets/Plugins/UniTask
unity/setup-unity-project.sh /tmp/NopeAuditProject7 "$UNITASK_2_5_11"
unity/build-coreclr-player.sh /tmp/NopeAuditProject7 "$UNITY7" /tmp/NopeAuditOut7
#    copy /tmp/NopeAuditOut7/result-coreclr-player*.tsv to results/unity-7000.0.0a23-coreclr-player*.tsv
#    (without their PROBE lines) and probes-unity7-coreclr-player.tsv to results/

# 7. Regenerate the summary
python3 tools/summarize.py results > results/SUMMARY.md
```

A player can also be started by hand:
`<Player>.app/Contents/MacOS/NopeAudit -batchmode -nographics -auditOut /abs/path/result.tsv [-auditLabel name] [-auditProbeOnly]`.

## Reading the results

- Times are the **median nanoseconds per pipeline execution**. A scenario runs its pipeline over 1000 entities
  per invocation; the harness divides by 1000.
- `MiniHarness` warms each case for 300 ms, then measures 21 rounds of about 20 ms with all cases interleaved.
- Every scenario returns a checksum. `tools/summarize.py` flags a row if the variants disagree.
- Every run also measures a fixed integer loop (the *calibration* case). `run-console.sh` starts each process
  through `tools/clean_run.py`, which repeats a run when that loop was slower than the fastest ever seen on the
  same runtime, or when the rounds of the run scatter. It never looks at how fast a scenario ran to decide.
  Each run in a table ends with a `# clean_run:` line that says how it scored and how many attempts it took;
  `SUMMARY.md` gives the range per table.
- "mixed" means all scenarios and variants ran in one process. "isolated" means one process per scenario.
  The difference matters on CoreCLR; see `docs/design/07-benchmark-methodology.md`. The mixed run is repeated
  in three processes because the JIT's profile, and with it the result, is not the same every time.
- Allocation (`B/op`) is only available where the runtime implements
  `GC.GetAllocatedBytesForCurrentThread()`: CoreCLR and Unity's standalone Mono. Unity players use Boehm and
  report nothing there; the probes use the collection count instead.
- Code size is the size of the `il2cpp` section of `GameAssembly.dylib`, which holds the code compiled from C#.
  Rows are compared with the row that has the same third-party code in it: UniTask alone adds about 19 MB.
- The Unity 7 player prints its runtime in the header line of each table (`.NET 10.0.10-dev` for 7000.0.0a23).
  Its table "built without -releaseCodeOptimization" is the same player source compiled in Debug mode; it is
  there to show the size of that effect, not as a measurement of NOPE.

To see what the CoreCLR JIT did with a scenario, run the console host with
`DOTNET_JitDisasm=<method name> DOTNET_JitStdOutFile=<file>`: the listing names the inlinees and gives the size
of the optimized body. That is how the statements about inlining in `01-runtime-performance.md` (P-1, P-3) were
checked.

## Environment of the committed results

| | |
|---|---|
| Machine | Apple M4 Max (arm64), macOS 26 |
| .NET | SDK 9.0.202, runtime 9.0.3 |
| Unity | 6000.3.30f1, Mono and IL2CPP, `StandaloneOSX` arm64, Release, non-development |
| Unity 7 | 7000.0.0a23, CoreCLR scripting backend (.NET 10.0.10-dev), `StandaloneOSX` arm64, non-development, Editor started with `-releaseCodeOptimization` |
| UniTask | 2.5.10 (2.5.11 in the Unity 7 project) |
| NOPE | 1.4.1. Probes and code size: `develop` @ `6abe4a6` (1.4.1 plus the removal of unused `using` lines). Player timing tables: `04779a1`, which differs from it only in `using` directives. Console tables: `9f02fe1`, which differs from it in whitespace, three XML comment lines and a redundant `= default` on `Unit.Value`. |

## Caveats

- One machine, one CPU architecture. Ratios between variants are the result; absolute numbers will differ
  elsewhere.
- The Unity 7 numbers come from one alpha build. The JIT, its defaults and the build pipeline can all change
  before release.
- Async scenarios are completed synchronously and deterministically (no PlayerLoop, no thread hops), so they
  measure the library's overhead and not scheduling latency.
- The prototype has not been through the test suite. Its checksums match the shipping API on these scenarios
  only.
