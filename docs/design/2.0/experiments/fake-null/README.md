# Fake null: what C# null operators do on dead `UnityEngine.Object`s (research A, issue #121)

Status: correctness matrix complete on all 14 targets (Environment). Costs are **not measured**: the first timing runs
were taken while the shared machine had a load average above 200, are invalid and were deleted (see Costs).

## Question
What exactly do C#'s null-related operators do on destroyed `UnityEngine.Object`s, on missing components and on
unassigned or missing serialized references, in the Editor and in players? Which check must a generic library
(`Maybe<T>`, `Result<T>`) perform, and where does the Editor disagree with a build?

## Answer
Targets: Unity 6000.0.85f2 and 7000.0.0a23; Editor edit mode, play mode, play mode without domain reload; macOS arm64
players Mono (U6), IL2CPP (U6, U7), CoreCLR (U7), each development and release. Everything below is **measured** on
all 14 targets unless a column says otherwise (`results/table.tsv`, `results/summary.md`).

| check, with `x` statically typed as the Unity type | destroyed object (`Destroy` next frame, `DestroyImmediate`, scene unloaded) | `GetComponent<Rigidbody>()` miss, unassigned serialized `GameObject`/`Transform` field: **Editor** (all modes) | the same: **players** |
|---|---|---|---|
| `x == null`, `x != null`, `if (x)` | null | null | null |
| `x.Equals(null)` | true | true | throws `NullReferenceException` (`x` is a real null) |
| `x is null`, `(object)x == null`, `ReferenceEquals(x, null)`, `switch` null arm | **not null** | **not null** | null |
| `x?.name`, `x ?? y`, `x ??= y` | **not null**: `?.` calls through and throws, `??` keeps `x` | **not null**: `?.name` throws `MissingComponentException` / `UnassignedReferenceException` | null |
| `object.Equals(x, null)`, `EqualityComparer<T>.Default.Equals(x, null)` | **not null** | **not null** | null |
| `x.name`, `x.transform` | throws: Editor `MissingReferenceException`, players `NullReferenceException` | throws `MissingComponentException` / `UnassignedReferenceException` | throws `NullReferenceException` |

- **Engine-free check**: `x is null || x.Equals(null)` (no `UnityEngine` reference) is true for every destroyed,
  unloaded or Editor fake-null object and for genuine `null`, and false for live objects, on all 14 targets and through
  every static type tested (concrete type, `UnityEngine.Object`, `Component`, `MonoBehaviour`, interface, `object`,
  generic `T` unconstrained, `class`, interface- or `UnityEngine.Object`-constrained). Guarding the `Equals` call with a
  per-`T` flag (L2: `T` derives from a type named `UnityEngine.Object`, or is an interface or `object`) keeps every Unity
  result, but it avoids user types whose `Equals(null)` throws or returns true **only when `T` is that concrete type**.
  For `T` = interface or `object` the flag is always true, so L2 still calls the user's `Equals(null)`: it throws, or
  reports "none" for a live object. Only L3, which also checks the runtime type, protects those `T`
  (`library.tsv`; `results/l2-check.txt`, plain .NET, added after the cross-verification of PR #132).
- **GetComponent / TryGetComponent** for a component that is not there: `GetComponent<Rigidbody>()`,
  `GetComponent<Camera>()` and `GetComponent(typeof(Rigidbody))` return a fake-null object in the Editor (all modes;
  `== null` true, `is null` false, `?.name` throws `MissingComponentException`) and a genuine `null` in every player.
  For user types (`MonoBehaviour` subclass, interface, abstract base, `typeof(ProbeBehaviour)`) they return genuine
  `null` everywhere. `TryGetComponent<T>(out c)` returns false with `c` a genuine `null` everywhere, Editor included;
  `GetComponentInChildren`, `GameObject.Find`, `Resources.Load`, `FindFirstObjectByType`, `FindAnyObjectByType` misses
  are genuine `null` everywhere.
- **Interface-typed and generic references**: through an interface, `object`, unconstrained `T`, `T : class` or
  `T : IProbe`, C# binds `==` to a reference comparison, so a destroyed `MonoBehaviour` is "not null" for `==`, `is
  null`, `?.` and `??`; only `x.Equals(null)` reports it. Interface members that do not touch the native object still
  run on it (`x?.Ping()` returns 42), members that do throw (`x?.Name`). Through `UnityEngine.Object`, `Component`,
  `MonoBehaviour` or `T : UnityEngine.Object`, Unity's `==` applies.
- **Editor vs players**: the Editor-only fake-null wrappers above are genuine `null` in players; the Editor throws
  `MissingReferenceException` / `UnassignedReferenceException` / `MissingComponentException` where players throw a
  plain `NullReferenceException`. **Edit vs play mode** differ only for references into deleted assets and dangling
  local file IDs (Classification) and for edit-mode-only behaviour of `Destroy`, `DontDestroyOnLoad` and
  `destroyCancellationToken`. Domain reload on or off: no difference.
- **Builds**: Mono, IL2CPP and CoreCLR players give identical results; development and release players give identical
  results, exception messages included; Unity 6000.0 and 7000.0 differ only in the id API (`GetInstanceID()` of a
  dead object is 0 in U6 players; U7 players keep its non-zero `GetEntityId()`).

## Method
- One probe (`src/Runtime/*.cs`) evaluates every expression column on every subject row; each cell runs in its own
  `try/catch` and records the value, or `throws <ExceptionType>` with the first line of the message. Raw output, one
  line per cell (`target mode group subject view expression result message`), goes to `work/raw/<target>.tsv`
  (about 400 kB each, git-ignored); `summarize.py` derives the committed files from it (see Results).
- The **static type** decides what C# binds `==`, `?.`, `??`, `if (x)` to, so the `view` column names it. Rows for
  concrete Unity types (`GameObject`, `Rigidbody`, `ProbeBehaviour`, ...) are evaluated in
  `Views.Unity<T>(T x) where T : UnityEngine.Object`, which binds `==` to `UnityEngine.Object.op_Equality` like a
  variable of the concrete type; the `(non-generic)` views re-check that with ordinary `GameObject` / `ProbeBehaviour`
  variables (identical results).
- Scenes, prefab and broken references are made by `src/Editor/FakeNullEditor.cs` (`Setup`): a `RefHolder` in
  `FakeNullMain.unity` and in `Resources/FakeNullHolder.prefab` with fields never assigned, fields whose target object
  was deleted before the last save, a field pointing at a `ScriptableObject` asset deleted from the project, a field
  whose YAML points at a local `fileID` that does not exist ("dangling"), and a `List<GameObject>` / `GameObject[]` of
  `{ live, deleted, never assigned }`. `results/setup-yaml-u6.txt` / `-u7.txt` show what the saved files contain:
  deleting a scene or prefab object before saving writes `{fileID: 0}`, i.e. the same as "never assigned"; the deleted
  asset keeps its GUID; the dangling field keeps `4242424242424242`. Both scenes are in every player build.
- Subjects: 9 control (genuine null, live); 1 `DestroyImmediate(GameObject)`; 2 `Destroy` same frame / next frame;
  3 destroyed `MonoBehaviour`, `Rigidbody`, `Camera`, `ScriptableObject`, `Texture2D`, `Material`; 4 missing
  component and failed lookups; 5 serialized references loaded from scene, prefab asset and prefab instance;
  6 `AddComponent` fields; 7 a destroyed `MonoBehaviour` through interface, `object`, `UnityEngine.Object`,
  `Component`, `MonoBehaviour` and generic `T` with no / `class` / `UnityEngine.Object` / interface constraints;
  8 scene unload and `DontDestroyOnLoad`; L the engine-free library checks over many `T`.
- Targets: batch-mode Editor in edit mode (`-executeMethod`, no frames), play mode (`EnterPlaymode`) and play mode with
  domain reload disabled; macOS arm64 players, release and development, for Unity 6000.0.85f2 (Mono, IL2CPP) and
  7000.0.0a23 (CoreCLR, IL2CPP).
- Costs (`src/Runtime/FakeNullBench.cs`, run by `bench.sh` on already-built release players only): ns per call over a
  1024-entry array (64 distinct objects) so the check cannot be hoisted; one sample = 2^20 calls; the first pass warms
  up in 4 rounds with 150 ms pauses (CoreCLR tiering); 3 passes x 11 samples; min and median. `ref null check` is the
  loop itself.

## How to reproduce
```bash
cd docs/design/2.0/experiments/fake-null
./setup.sh 6000.0.85f2 && ./setup.sh 7000.0.0a23   # throwaway projects in work/proj and work-u7/proj (git-ignored)
./run-all.sh 6000.0.85f2      # edit, play, playnodr, then builds and runs mono/il2cpp x release/dev, one at a time
./run-all.sh 7000.0.0a23      # the same with coreclr/il2cpp
python3 -I summarize.py       # work/raw/*.tsv -> results/table.tsv, library.tsv, messages.tsv, summary.md
./l2-check.sh                 # plain .NET: L1-L3 with misbehaving Equals held as object -> results/l2-check.txt
# costs (not measured yet): on a quiet machine, build the four release players, then run the bench on them only;
# bench.sh never builds, records `uptime` before and after each run and refuses to start above load average 8
for v in "6000.0.85f2 mono" "6000.0.85f2 il2cpp" "7000.0.0a23 coreclr" "7000.0.0a23 il2cpp"; do ./build-player.sh $v release; done
./bench.sh 1 && ./bench.sh 2 && ./bench.sh 3 && python3 -I summarize.py
```
Single steps: `./run-editor.sh <version> edit|play|playnodr`, `./build-player.sh <version> <backend> release|dev`,
`./run-player.sh <version> <backend> release|dev`. Every Unity start goes through `preflight` (`_common.sh`): it
refuses to start with less than 25 GB free and waits while two other Unity projects are open; every Unity process has
a watchdog (20 to 40 minutes) that kills only that process by PID.

## Environment
- Machine: Apple M4 Max, macOS 26.4.1 (`Mac OS X 26.4.1`), arm64; shared with other agents (see Failures).
- Unity 6000.0.85f2 and 7000.0.0a23, installed by Unity Hub under `/Applications/Unity/Hub/Editor/`. The projects use
  the package set of Unity's default new project, recorded in `results/manifest-u6.json` and `manifest-u7.json`; the
  probe uses only `UnityEngine` core and physics. No third-party code; nothing vendored. The Unity packages are under
  Unity's own licence terms (Unity Companion License / Unity Terms of Service); `monodis` (Mono 6.12.0.162, MIT) was
  used only to read IL.

| code | target | runtime (`RuntimeInformation.FrameworkDescription`) | build | `Assembly-CSharp` optimized |
|---|---|---|---|---|
| E6e, E6p, E6n | U6 Editor: edit, play, play without domain reload | Mono 6.13.0 (explicit/31fc4219) | Editor, Debug code optimization | no |
| M6d / M6r | U6 Mono player dev / release | Mono 6.13.0 (explicit/31fc4219) | stripping Disabled | no / yes |
| I6d / I6r | U6 IL2CPP player dev / release | "Mono Unity IL2CPP" | IL2CPP C++ config Release, code generation OptimizeSpeed, stripping Minimal | no / yes |
| E7e, E7p, E7n | U7 Editor: edit, play, play without domain reload | .NET 10.0.10-dev (CoreCLR) | Editor, Debug code optimization | no |
| C7d / C7r | U7 CoreCLR player dev / release | .NET 10.0.10-dev | stripping Disabled | no / yes |
| I7d / I7r | U7 IL2CPP player dev / release | .NET 10.0.10-dev | C++ Release, OptimizeSpeed, stripping Minimal | no / yes |

Every player is built with `-releaseCodeOptimization`; release = `BuildOptions.None`, dev = `BuildOptions.Development`.
The last column is the `DebuggableAttribute` of `Assembly-CSharp` as each target reported it at run time. The build reports are in
`results/build-<major>-<backend>-<config>.json`, the architectures (`lipo -archs`: arm64; GameAssembly arm64) in
`.archs.txt`. Each raw table starts with the runtime header the player printed itself (`summary.md`, Targets).
Builds: development players Dec 8 (I7d Dec 9); release players Dec 8, rebuilt Dec 9 with the same settings after the
bench source changed (the probe source did not). The committed release tables are from the Dec 9 builds except I7r,
whose table is from the Dec 8 build (see Reproduction). The `build-*-release.json` files describe the Dec 9 builds.
All players and both Unity projects were deleted afterwards to free disk space.

## Results
Committed files (all **measured**, derived by `summarize.py` from `work/raw/`):
- `results/table.tsv`: one row per (group, subject, static type), one column per expression; a cell holds the value
  when all targets agree, else `targets: value | targets: value` with target codes and aliases (`Ed` all Editor modes,
  `Pl` all players, `Ed6`, `Pl7`, ...). `throws MRE#2` = exception type + message id.
- `results/library.tsv`: the engine-free library checks (group L) over many `T`.
- `results/l2-check.txt` (`l2-check.sh`, plain .NET, not derived by `summarize.py`): L1-L3 for classes whose
  `Equals(null)` throws or returns true, held as `object` and as their own type.
- `results/messages.tsv`: every exception message with its id and the targets that produced it.
- `results/summary.md`: the comparisons (a) to (d), condensed; exception messages; classification per subject;
  reproduction check.
- The raw per-target tables (`work/raw/<target>.tsv`, about 400 kB each, one line per cell with the full message) are
  not committed; `table.tsv` + `messages.tsv` hold the same information merged over targets.

### Classification (from `x == null` and `x is null` in the subject's own static type, then what `x.name` does)
**null** = genuine `null`; **fake** = non-null managed object that `==` reports as null; **live** = neither.
MRE / URE / MCE / NRE = `x.name` throws Missing / Unassigned Reference, MissingComponent, NullReference exception.
All Editor modes agree unless noted; all players agree. Source: `summary.md`, "Classification per subject".

| subject | Editor | players |
|---|---|---|
| genuine `null`, live object (controls) | null/NRE, live/ok | same |
| `DestroyImmediate` GameObject; destroyed `MonoBehaviour`, `Rigidbody`, `Camera`, `ScriptableObject`, `Texture2D`, `Material`; `MonoBehaviour` whose GameObject was destroyed | fake/MRE | fake/NRE |
| `Destroy(go)`, same frame | live/ok (`enabled` false except in edit mode) | live/ok (`enabled` false) |
| `Destroy(go)`, next frame (play mode only) | fake/MRE | fake/NRE |
| `GetComponent<Rigidbody>()`, `GetComponent<Camera>()`, `GetComponent(typeof(Rigidbody))` miss | **fake/MCE** | **null/NRE** |
| `GetComponent<ProbeBehaviour/IProbe/abstract base>()`, `GetComponent(typeof(ProbeBehaviour))`, `GetComponentInChildren`, `TryGetComponent` (returns false, `out` null), `GameObject.Find`, `Resources.Load`, `FindFirst/AnyObjectByType` misses | null/NRE | null/NRE |
| serialized `GameObject` / `Transform` field never assigned or target deleted before save (scene, prefab asset, prefab instance, `List<>` and array elements) | **fake/URE** | **null/NRE** |
| serialized `ProbeBehaviour` / `ProbeSO` (user script types) never assigned or target deleted before save | null/NRE | null/NRE |
| serialized `ProbeSO` field whose asset was deleted from the project | **edit mode: fake/MRE; play modes: null/NRE** | null/NRE |
| scene field with a dangling local fileID | **edit mode: fake/MRE; play modes: fake/URE** | null/NRE |
| prefab field with a dangling local fileID | fake/URE | null/NRE |
| fields of a component created by `AddComponent` | null/NRE | null/NRE |
| object in a scene unloaded with `UnloadSceneAsync` (play) / `EditorSceneManager.CloseScene` (edit) | fake/MRE | fake/NRE |
| object moved by `DontDestroyOnLoad`, then its scene unloaded | play: live/ok; edit mode: `DontDestroyOnLoad` throws `InvalidOperationException`, object dies with the scene (fake/MRE) | live/ok |
| destroyed `MonoBehaviour` seen as `IProbe`, `object`, unconstrained `T`, `T : class`, `T : IProbe` | `==` false (reference), `x.Equals(null)` true; `x.Name` throws MRE | same, NRE |
| destroyed `MonoBehaviour` seen as `UnityEngine.Object`, `Component`, `MonoBehaviour`, `T : UnityEngine.Object` | fake/MRE | fake/NRE |

### Operators on the three states (static type `GameObject`; `table.tsv` rows 9, 1, 4 and 5)
| expression | genuine `null` | destroyed (fake, all targets) | Editor fake: missing component / unassigned field | same subject in a player |
|---|---|---|---|---|
| `x == null`; `if (x)` takes the false branch | true | true | true | true (genuine null) |
| `x is null`, `(object)x == null`, `ReferenceEquals(x, null)` | true | **false** | **false** | true |
| `x is not null`, `x is { }`, `x is UnityEngine.Object` | false | **true** | **true** | false |
| `x is var y && y != null` | false | false | false | false |
| `x switch { null => ... }` | null arm | **object arm** | **object arm** | null arm |
| `x?.name` | null | **throws** MRE (Editor) / NRE (players) | **throws** MCE / URE | null |
| `x ?? fallback`, `x ??= fallback` | fallback | **x (kept)** | **x (kept)** | fallback |
| `x.Equals(null)` | throws NRE | **true** | **true** | throws NRE |
| `Equals(x, null)`, `EqualityComparer<T>.Default.Equals(x, null)` | true | **false** | **false** | true |
| `x.name`, `x.transform` | throws NRE | throws MRE (Editor) / NRE (players) | throws MCE / URE | throws NRE |
| `x.GetHashCode()` | throws NRE | returns non-zero | returns 0 | throws NRE |
| `x.ToString()` | throws NRE | `"null"` | `"null"` | throws NRE |
| `x.GetInstanceID()` (U6) / `GetEntityId()` (U7) | throws NRE | U6 Editor: non-zero; **U6 players: 0**; U7 all: non-zero `EntityId` | U6: 0; U7: `EntityId.None` | throws NRE |
| `x.gameObject` (on a `GameObject`) | throws NRE | returns the same dead object | returns the dead wrapper (unassigned) | throws NRE |
| `destroyCancellationToken` (destroyed `MonoBehaviour`) | throws NRE | throws `MissingReferenceException` "DestroyCancellation token should be called atleast once before destroying the monobehaviour object" on **all** targets, players included | n/a | n/a |

A token read before `DestroyImmediate` is cancelled afterwards in play mode and players, not in edit mode.
Through an interface, a destroyed `MonoBehaviour` still runs interface members that do not touch native state:
`x?.Ping()` returns 42 on every target, while `x?.Name` (which reads `name`) throws. **measured**

### Comparisons (`summary.md`, "Comparisons")
| comparison | differing cells | what differs |
|---|---|---|
| (a) Editor (each mode) vs players | 751 | exception types (MRE/URE/MCE in the Editor, NRE in players); Editor-only fake wrappers (rows above); U6 `GetInstanceID()` of a dead object (Editor keeps the id, players return 0); `Destroy` same frame: `enabled` true only in edit mode |
| (a') Editor edit mode vs play mode vs play mode without domain reload, U6 and U7 | 75 each | deleted-asset `ProbeSO` field (edit: fake/MRE, play: null); scene dangling fileID (edit: MRE "doesn't exist anymore", play: URE "has not been assigned"); `destroyCancellationToken` read before destroy (edit: not cancelled); `Destroy` same frame `enabled`; `DontDestroyOnLoad` (edit: throws) |
| play mode with vs without domain reload | 0 | |
| (b) Unity 6 vs Unity 7, each Editor mode and all players | 0 | apart from `GetInstanceID()` (U6) vs `GetEntityId()` (U7): on a dead object U6 players return 0, U7 players keep the non-zero `EntityId` |
| (c) Mono vs IL2CPP (U6), CoreCLR vs IL2CPP (U7), release and dev | 0 | |
| (d) development vs release, every backend | 0 | messages included: no cell throws the same exception type with a different message on two targets |

### Exception messages (`messages.tsv`)
- Players: always `NullReferenceException` "Object reference not set to an instance of an object" (dev and release),
  except `destroyCancellationToken` (`MissingReferenceException`, all targets). **measured**
- Editor: `MissingReferenceException` "The object of type 'X' has been destroyed but you are still trying to access
  it" (destroyed), "The variable danglingGo (or missingSo) of RefHolder doesn't exist anymore" (edit mode,
  dangling fileID or deleted asset); `UnassignedReferenceException` "The variable unassignedGo of RefHolder has not been assigned" (unassigned,
  deleted before save, play-mode dangling); `MissingComponentException` "There is no 'Rigidbody' attached to the
  "Bare" game object, but a script is trying to access it". **measured**
- No cell throws the same exception type with different messages on different targets. **measured**

### Library checks (`library.tsv`; identical on every target)
`L1 = x is null || x.Equals(null)`; `L2 = x is null || (Flag<T>.MayBeUnityObject && x.Equals(null))`, where the
per-`T` flag is true when `T` derives from a type named `UnityEngine.Object` (found by walking `Type.BaseType` and
comparing `FullName`, no reference to `UnityEngine`), or `T` is an interface or `object`; `L3` = L2 plus, for interface
and `object` `T`, a cached check that the runtime type derives from `UnityEngine.Object` (`src/Runtime/FakeNullProbe.cs`, `Lib`).

| subject (T) | `x is null` | `x.Equals(null)` | `Equals(x, null)` / `EqualityComparer<T>.Default` | L1 | L2 | L3 |
|---|---|---|---|---|---|---|
| live `GameObject` | false | false | false | false | false | false |
| destroyed `GameObject` (T = `GameObject`, `object`) | false | true | false | **true** | **true** | **true** |
| destroyed `MonoBehaviour` (T = `IProbe`) | false | true | false | **true** | **true** | **true** |
| Editor fake (missing component, unassigned, deleted before save) | Editor false / players true | Editor true | Editor false / players true | true | true | true |
| genuine `null` (GameObject, class, string, `int?`) | true | n/a | true | true | true | true |
| non-Unity class, string, struct, `int`, interface holding a non-Unity object or a live `MonoBehaviour` | false | false | false (on `int` and the struct, `EqualityComparer<T>.Default.Equals(x, default)` is true: the probed values equal `default`) | false | false | false |
| class whose `Equals(null)` throws (T = that class) | false | throws `InvalidOperationException` | false | **throws** | false | false |
| class whose `Equals(null)` returns true (T = that class) | false | true | false | **true (wrong)** | false | false |
| class whose `Equals(null)` throws (T = `object`; plain .NET, `l2-check.txt`) | | | | **throws** | **throws** | false |
| class whose `Equals(null)` returns true (T = `object`; plain .NET, `l2-check.txt`) | | | | **true (wrong)** | **true (wrong)** | false |
| `x is IEquatable<T>` for every Unity subject | false: `UnityEngine.Object` implements no `IEquatable<T>` (also cited below) | | | | | |

### Reproduction
Three release players were built twice with the same settings (Dec 8 and Dec 9) and probed once per build: M6r, I6r
and C7r agree cell for cell (2741 cells each, 0 differences, messages included; `summary.md`, "Reproduction"; the
Dec 8 tables are kept locally in `work/raw/previous/`). The Dec 9 I7r player was built but not probed (the preflight
bug under Failures), so I7r has one run. Editor play mode with and without domain reload, and the eight player pairs
of (c) and (d), also agree cell for cell. **measured**

### Costs: not measured
The first bench runs (Dec 8, 23:24 to 00:00 KST) were taken while about 15 agents ran Unity on the machine and the
load average was above 200: **invalid: taken under load average > 200**. They were deleted and are not reported. No
cost question of the brief is answered here: the per-call cost of `x.Equals(null)`, L1/L2/L3, Unity's `==` on live and
destroyed objects, and of the controls (non-Unity class, struct, string, interface holding a non-Unity object, types
whose `Equals(null)` throws or returns true) is **not measured**. The bench (`src/Runtime/FakeNullBench.cs`, 30 cases)
and `bench.sh` are ready: build the four release players, then run `bench.sh` on a quiet machine (How to reproduce);
it never builds, writes `uptime` before and after each run into `results/bench-<target>-run<N>.tsv`, and refuses to
start when the 1-minute load average is above 8 (`MAX_LOAD`; `FORCE=1` runs anyway and marks the file). The players
built for it were deleted to free disk space.
**inference** from the code (cited below), to be measured: on a Unity object `x.Equals(null)` does the same work as
Unity's `==` (`CompareBaseObjects`) plus one virtual call; L1 on a struct boxes the value for `ValueType.Equals`.

## Rules for a library (`Maybe<T>` and friends)
1. Treat "dead" as a state of a non-null reference. No reference null check (`is null`, `?.`, `??`, `??=`,
   `ReferenceEquals`, `switch`, `Equals(x, null)`, `EqualityComparer<T>.Default`) sees a destroyed object, on any
   target. **measured** (`table.tsv` groups 1, 3, 7, 8; 14 of 14 targets)
2. Detect it with a virtual `x.Equals(null)` after the reference check: `x is null || x.Equals(null)` is true for every
   destroyed, unloaded or Editor fake-null object through every static type tested, and false for live ones; it needs no
   `UnityEngine` reference. **measured** (`library.tsv`, L1; `table.tsv` column `x.Equals(null)`)
3. Call `Equals(null)` only when `T` can hold a `UnityEngine.Object`: a per-`T` static flag (base type named
   `UnityEngine.Object`, or `T` is an interface or `object`). Without it a user type whose `Equals(null)` throws makes
   the check throw and one that returns true makes it report "none"; with it both are "some" **when `T` is that
   type**, and every Unity row is unchanged. **measured** (`library.tsv`, L1 vs L2/L3)
4. For interface or `object` `T`, the flag is not enough: check the runtime type before calling `Equals(null)` (L3).
   **measured**: held as `object`, the throwing and the always-true class make L2 throw and report "none"; L3 gives
   "some" (`results/l2-check.txt`, plain .NET 9 running the same `Lib` code; the Unity runs probed these classes only as
   their own `T`, so this row was missing until the cross-verification of PR #132 pointed it out). L3 as written in the
   probe is not fit to ship: its cache (a static `Dictionary<Type, bool>` plus a last-type pair) is not thread-safe, and
   with domain reload off it survives play sessions (harmless for facts about types, but a mutable static). A library
   needs a thread-safe cache, or `x is UnityEngine.Object` in source that Unity compiles. **inference**
5. Check at use time, not once at construction: an object passes every check in the frame of `Destroy(go)` and is dead
   in the next frame; unloading a scene kills its objects. **measured** (groups 2 and 8)
6. Never test liveness by touching a member: `x?.name`, `x.transform` throw on dead objects, and members that do not
   touch native state still run on them (`x?.Ping()` returns 42). **measured** (groups 3, 7)
7. Do not catch `MissingReferenceException` / `UnassignedReferenceException` / `MissingComponentException` to detect
   death: players throw `NullReferenceException` instead (development builds too). **measured** (`messages.tsv`)
8. Accept that the Editor reports more objects as "none-but-present" than players: an Editor-only fake (unassigned
   built-in field, `GetComponent<built-in>()` miss) is `is null == false` in the Editor and genuine `null` in players;
   rule 2 gives "none" for both, so the library result does not differ between Editor and build. **measured** (group 4, 5)
9. Do not use the instance id as a liveness test: dead objects keep their id in the Editor and in Unity 7 players and
   return 0 only in Unity 6 players. **measured** (column `x.GetInstanceID()`)
10. No per-backend or per-configuration code is needed: Mono, IL2CPP and CoreCLR players, development and release,
    Unity 6000.0 and 7000.0 give identical results in every cell (except the id API). **measured** (comparisons b to d)
11. A dead object can stay a dictionary key: `GetHashCode()` never throws on a destroyed object. **measured** (column
    `x.GetHashCode()`; stability across calls not measured)

### Engine-free detection: what a library without a `UnityEngine` reference can call
- Works: `x.Equals(null)` (rule 2). It dispatches to `UnityEngine.Object.Equals(object)` →
  `CompareBaseObjects(this, null)` → `!IsNativeObjectAlive(this)` (cited below), the same test as `==`.
- Does not work: `object.Equals(x, null)` and `EqualityComparer<T>.Default.Equals(x, null)` (both return false as soon
  as one side is a null reference, without calling `x.Equals`), `x is IEquatable<T>` (not implemented), `==` on an unconstrained or `class`-constrained `T` (reference), `?.` / `??`.
  **measured**
- Finding out whether `T` is a Unity type without referencing `UnityEngine`: walk `typeof(T).BaseType` and compare
  `FullName` with `"UnityEngine.Object"` once per `T` (L2 / L3 flag). Works under IL2CPP with stripping Minimal and on
  CoreCLR. **measured** (L2/L3 rows identical on all targets)
- Alternative not measured here: the Unity-specific assembly of a library registers a delegate
  (`o => o is UnityEngine.Object u && u == null`) at start-up. **inference**: it would avoid user `Equals` entirely but
  adds an indirect call and an initialization order dependency.

## Implementation (cited)
Sources: UnityCsReference at the exact tags `6000.0.85f2` and `7000.0.0a23`,
`Runtime/Export/Scripting/UnityEngineObject.bindings.cs`
(https://github.com/Unity-Technologies/UnityCsReference/blob/6000.0.85f2/Runtime/Export/Scripting/UnityEngineObject.bindings.cs,
https://github.com/Unity-Technologies/UnityCsReference/blob/7000.0.0a23/Runtime/Export/Scripting/UnityEngineObject.bindings.cs,
accessed 2026-12-08). The reference source is the **Editor** build; the player variants were read from the installed
DLLs with `monodis` (`monodis` from Mono 6.12.0.162; output not committed):
Editor `Unity.app/Contents/Managed/UnityEngine/UnityEngine.CoreModule.dll` (6000.0.85f2) and
`Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll` (7000.0.0a23); players
`PlaybackEngines/MacStandaloneSupport/Variations/{mono,il2cpp,coreclr}/Managed/UnityEngine.CoreModule.dll`.
There is one managed CoreModule per backend, shared by development and release players.

| | Unity 6000.0.85f2 Editor | Unity 6000.0.85f2 players (Mono, IL2CPP) | Unity 7000.0.0a23 (Editor = CoreCLR = IL2CPP players) |
|---|---|---|---|
| link to the native object | `IntPtr m_CachedPtr` + `int m_InstanceID` + `string m_UnityRuntimeErrorString` (L86-90) | `m_CachedPtr` only; the instance ID is read from native memory | `EntityId m_EntityId` only (L154); the native pointer is looked up in `EntityIdStore` on every use (L224-235); `m_UnityRuntimeErrorString` (L156-159) Editor only |
| `operator ==` / `!=` (L666/668; U7 L1170/1172) | `CompareBaseObjects(x, y)` | same | same |
| `CompareBaseObjects` (L135-146; U7 L303-314) | both null: true; one null: `!IsNativeObjectAlive(other)`; else `m_InstanceID` equality | else **reference** equality (`ceq`) | else `GetEntityId()` equality |
| `IsNativeObjectAlive` (L154-178; U7 L316-337) | `m_CachedPtr != 0`, else `false` for `MonoBehaviour`/`ScriptableObject`, else icall `DoesObjectWithInstanceIDExist` | `m_CachedPtr != 0` only | `EntityIdStore` lookup + `IsInstanceOf` type check; else data-component check; else `false` for MB/SO; else icall `DoesObjectWithEntityIdExist` (the same IL in Editor and both players, although the comment at L333-335 says "only the editor does this last step") |
| `Equals(object)` (L118-127; U7 L285-296) | non-`Object` non-null argument: false; else `CompareBaseObjects(this, other)` | same | same |
| `implicit operator bool` (L130-133; U7 L298-301) | `!CompareBaseObjects(x, null)` | same | same |
| `GetHashCode` (L110-116; U7 L277-283) | `m_InstanceID` | `object.GetHashCode()` (IL) | `GetEntityId().GetHashCode()` |
| `GetInstanceID` (L101-107; U7 L273-275) | `m_InstanceID` (main thread only) | `m_CachedPtr == 0 ? 0 : *(int*)(m_CachedPtr + offset)` (IL) | `[Obsolete(error: true)]`, use `GetEntityId()` |
| touching a dead object (`x.name`, ...) | `TryThrowEditorNullExceptionObject`: `MissingReferenceException`, or the exception type named in `m_UnityRuntimeErrorString` (`UnassignedReferenceException`, `MissingComponentException`) (U6 L812; U7 L1621-1647) | the same method is **empty** in the player DLL (IL), so `ThrowHelper.ThrowNullReferenceException` throws a plain `NullReferenceException()` | same split: Editor builds the typed exception, the CoreCLR and IL2CPP player DLLs have an empty `TryThrowEditorNullExceptionObject` and throw `NullReferenceException()` |
| fake-null wrappers | created by native code | none | `CreateFakeNullWrapper` (L479-492, Editor DLL only): an uninitialised wrapper with `m_EntityId` = `None` (unassigned) or the dangling id, plus the error string |

Neither version implements `IEquatable<T>` on `UnityEngine.Object` (the class extends `System.Object` directly in all six
DLLs).

The measurements agree with the code: the typed exceptions exist only in the Editor; `GetInstanceID()` of a dead object
is 0 in U6 players (`m_CachedPtr == 0`) and the stored id elsewhere; `GetHashCode()` of a dead object does not throw
(U6 players: `object.GetHashCode()`; Editor: the stored id, 0 for an unassigned wrapper). **measured** + **cited**

## Failures, surprises, open points
- Harness gap (found by the cross-verification of PR #132, review 6247437163): the classes whose `Equals(null)` throws
  or returns true were probed only as their own `T`, where the L2 flag is false. Held as `object` or an interface, L2
  calls their `Equals(null)`. `l2-check.sh` adds that case on plain .NET; the Unity probe was not rerun, because the
  guards do not touch the engine for non-Unity objects. **measured** (`results/l2-check.txt`)
- Disk full: the first U6 IL2CPP release build and the first U7 IL2CPP development build failed with
  "System.IO.IOException: No space left on device" (Burst / Bee temp files) while about 15 agents shared the disk;
  both were rebuilt successfully afterwards. **measured** (`work*/logs/build-*.log`)
- `preflight` bug (fixed): with no Unity process running at all, `pgrep` exits 1 and `set -e` plus `pipefail` ended
  `run-player.sh` silently after it had deleted the old table; this happened once, for the Dec 9 I7r player (see
  Reproduction). The I7r table is the Dec 8 run, restored from `work/raw/previous/`. **measured**
  (`work/run-all-rebuild.out`)
- 7 of the 8 build reports say `result: Succeeded` with `totalErrors: 1`; every build log contains
  `[Licensing::Module] Error: Access token is unavailable` (**inference**: that is the counted error); every player
  ran. **measured** (`results/build-*.json`, `work*/logs/build-*.log`, local)
- Unity 7000.0.0a23 play mode logged its own `ArgumentOutOfRangeException` from `UnityEditor.Search.SearchDatabase.EnumerateAll`
  (QuickSearch indexing); the runner now ignores exceptions whose stack trace does not contain `FakeNull`.
- In edit mode `SceneManager.UnloadSceneAsync` on an additively opened scene returns an operation but the scene stays
  open (`CloseScene` then returned false); the edit-mode probe uses `EditorSceneManager.CloseScene` only.
- Surprise: a reference to a deleted `ScriptableObject` asset is a fake-null in edit mode but a genuine `null` in play
  mode (with and without domain reload) and in players. Reproduced on U6 and U7 and in scene, prefab asset and prefab
  instance. Cause not investigated. **measured**
- Surprise: unassigned or deleted-before-save fields of **user** script types (`MonoBehaviour`, `ScriptableObject`)
  are genuine `null` even in the Editor; only built-in types get fake wrappers. **measured**
- Not covered: Android/iOS/WebGL players, Windows, `Object.Destroy` on assets in players, async scene loading races,
  `[SerializeReference]`, Addressables. Costs: not measured (see Costs).
