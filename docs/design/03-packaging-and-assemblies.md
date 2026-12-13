# 3. Packaging and assembly layout

Baseline: NOPE 1.4.1 (`develop` @ `6abe4a6`). Ecosystem facts are read from the sources of UniTask 2.5.10,
VContainer 1.19.0, MessagePipe 1.8.2 and R3 1.3.1.

## 3.1 The layout today

```
Packages/Unity-NOPE/
  package.json                 com.kwanjoong.nope, unity 2022.3, no dependencies
  Runtime/
    NOPE.Runtime.asmdef        references ["UniTask"], no versionDefines, noEngineReferences: false
    Core/Unit.cs               namespace NOPE.Runtime.Core
    Core/Result/*.cs           namespace NOPE.Runtime.Core.Result
    Core/Maybe/*.cs            namespace NOPE.Runtime.Core.Maybe
```

- One assembly. UniTask overloads are compiled in when the *project* defines `NOPE_UNITASK`; `Awaitable` overloads
  when it defines `NOPE_AWAITABLE`. Both are scripting define symbols the user types into Player Settings, once
  per build target.
- The asmdef references `UniTask` by name. Unity ignores a named reference that does not resolve, so the package
  compiles without UniTask as long as the define is off.
- The sample (`Assets/NOPE_Examples`) and the tests (`Assets/Tests`) live in the development project, not in the
  package. (The sample was removed in #108; the samples are in the package's `Samples~` now: K-7.)

## 3.2 Findings

### K-1. Detect UniTask automatically

**Mechanism.** A project-wide define is easy to get wrong. It is stored per build target, so a project that
defines `NOPE_UNITASK` for Standalone loses the async API when it switches to Android. It is also lost when
`ProjectSettings.asset` is regenerated: that happened to the audit's own throwaway project, and the build failed
with "Scripts have compiler errors" until the define was patched back in.

Unity solves this with `versionDefines`: an asmdef can define a symbol for its own compilation when a package is
installed. VContainer uses this for the same dependency:

```json
"references": ["Unity.Collections", "Unity.Entities", "UniTask"],
"versionDefines": [
  { "name": "com.cysharp.unitask", "expression": "", "define": "VCONTAINER_UNITASK_INTEGRATION" }
]
```

**Design.** Detection may only act for a project that has chosen nothing. `versionDefines` cannot test another
symbol, so it must not define `NOPE_UNITASK` itself: that would also switch the UniTask overloads on in a project
that chose `Awaitable`, and with both backends compiled in, an `async` lambda passed to a method on a plain
`Result<T, E>` or `Maybe<T>`, a plain collection or a static factory is ambiguous
([A-5](02-async-architecture.md#a-5-both-backends-at-once-compile-error-then-ambiguity)). The asmdef reports a
fact, and the sources decide:

```json
"versionDefines": [
  { "name": "com.cysharp.unitask", "expression": "2.0.0", "define": "NOPE_UNITASK_INSTALLED" }
]
```

```csharp
#if !NOPE_DISABLE_UNITASK && (NOPE_UNITASK || (NOPE_UNITASK_INSTALLED && !NOPE_AWAITABLE))
// UniTask overloads
#endif
```

| Symbol | Set by | Meaning |
|---|---|---|
| `NOPE_UNITASK` | the project (Player Settings), as today | UniTask overloads on. |
| `NOPE_AWAITABLE` | the project, as today | `Awaitable` overloads on. Also: no automatic detection. |
| `NOPE_DISABLE_UNITASK` | the project, new | UniTask overloads off, whatever else is set. |
| `NOPE_UNITASK_INSTALLED` | `NOPE.Runtime.asmdef`, new | The package `com.cysharp.unitask` 2.0.0 or later is in the project, as a direct dependency or as a dependency of another package. Visible inside `NOPE.Runtime` only. Not a setting. |

An explicit "off" wins over an explicit "on", and both win over detection. Per build target:

| `NOPE_UNITASK` | `NOPE_AWAITABLE` | UniTask is a package | UniTask overloads in 1.4.x | With detection |
|---|---|---|---|---|
| defined | – | yes or no | on | on (unchanged) |
| defined | defined | yes or no | on, next to `Awaitable` (compiles since #116, which fixes #46 in 1.5.0) | on (unchanged) |
| – | defined | **yes** | off | **off (unchanged)** |
| – | defined | no | off | off (unchanged) |
| – | – | **yes** | off | **on**, unless `NOPE_DISABLE_UNITASK` is defined |
| – | – | no (none, or copied into `Assets/`) | off | off (unchanged) |

The first version of this finding defined `NOPE_UNITASK` directly from `versionDefines`. The review of this
document found what that does to the third row: a Unity 6 project that uses the `Awaitable` overloads and has
UniTask in its package list, often only because another package depends on it, would get both backends on
upgrade, and every `result.Map(async x => ...)` on a plain receiver in it would stop compiling with CS0121. #116
(released in 1.5.0, fixing #46) makes the package compile with both symbols; it does not make those
user lambdas compile, and the README and sections 9 and 10 of the behavior contract say so. That row is why the
condition has the `!NOPE_AWAITABLE` term.

Notes:

- A project that wants both backends still defines both symbols, as today.
- `versionDefines` only sees packages. UniTask copied into `Assets/` (`.unitypackage` install) keeps needing the
  manual define.
- The symbol from `versionDefines` exists only while `NOPE.Runtime` compiles. An assembly built on NOPE that
  needs to know whether the UniTask overloads exist repeats the condition: the same `versionDefines` entry and the
  three project-wide symbols.
- The condition is written once, in the code generator
  ([A-9](02-async-architecture.md#a-9-two-hand-written-copies-of-121-overloads)), plus the files with the static
  factories that stay hand-written.
- The public API gate (#42) can check the table: each combination of symbols must produce exactly the public API
  file of the flavor in its last column.

**What the fifth row changes.** One group is left: UniTask is a package in the project and neither symbol is
defined. Nothing in such a project says whether the missing define was a choice. The same user code was compiled
and run against the 1.4.1 sources with and without the UniTask overloads
([probe](experiments/NopeAudit/probes/unitask-autodetect/README.md)). Four things change:

| | Pattern in user code | Without the overloads (today) | With the overloads | Visible? |
|---|---|---|---|---|
| 1 | `var r = result.Map(x => LoadAsync(x));` (also `Maybe<T>.Map`) | `Result<UniTask<int>, E>` | Binds to `Map(Func<T, UniTask<TNew>>)`: `UniTask<Result<int, E>>` | Compile error where `r` is used (CS0029) |
| 2 | A lambda that only throws: `result.Map<int, int, string>(x => throw ...)`, `Bind<...>(x => throw ...)`, `Ensure(x => throw ..., error)` | Compiles | Ambiguous (CS0121); section 10 of the behavior contract | Compile error |
| 3 | `result.Tap(x => SaveAsync(x));` as a statement, or `result.Tap(x => throw ...);` | Binds to `Tap(Action<T>)`. An exception thrown by the lambda reaches the caller. | Binds to `Tap(Func<T, UniTask>)` and returns a `UniTask<Result<T, E>>` that nobody awaits. **The exception does not reach the caller.** | **No.** Compiles as before. |
| 4 | Any IL2CPP build | – | 575 KB more native code at the default managed stripping level, called or not ([A-10](02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)); 64 bytes more at *High* | No |

`NOPE_DISABLE_UNITASK` undoes all four. Rows 1 and 2 are loud and each has a one-line fix. Rows 3 and 4 are
silent, and row 3 changes what running code does.

**Breaking?** For every project that defines `NOPE_UNITASK` or `NOPE_AWAITABLE`: no. For the fifth row: yes, by
this repository's definition (observable behavior changes), and without a compiler message in rows 3 and 4.

**Recommendation.** Do not turn detection on in 1.x. The problem it removes is loud and takes a minute to fix: the
async API is missing on a build target, the compiler says so, the define is added. Detection would trade that
for a silent change in projects that asked for nothing, and 1.x promises compatibility. The two outcomes, for
the maintainer:

| | 1.x | Cost |
|---|---|---|
| **B. Stay opt-in in 1.x** (recommended) | The README says that scripting defines are per build target and names the symptom (#92). Nothing else changes. | The define pitfall stays until 2.0. |
| **A. Detect in 1.5.0, with the condition above** | New projects need no define; a lost or per-target define no longer removes the async API. | The four changes above for the fifth row, two of them silent. Needs the maintainer's approval as a breaking change, a release note that names all four, and the opt-out symbol. |

**Decision (#104): B, final for 1.x.** Detection stays off. Turning the UniTask overloads on because UniTask is
installed changes what compiles in projects that chose nothing (the fifth row: rows 1 and 2, CS0029 and CS0121 on
`async` and throw-only lambdas) and what runs (row 3). That is a behaviour change, and 1.x does not make one. 2.0 is
not pursued, so "until 2.0" in the table above means for as long as 1.x lasts, and nothing of `NOPE_UNITASK_INSTALLED`
or `NOPE_DISABLE_UNITASK` above goes into `NOPE.Runtime`.

What 1.x does instead is make the real problem visible when it happens, not at the next build: a define is stored
per build target and gets lost. The package has a second assembly for this, `NOPE.Editor`
(`Packages/Unity-NOPE/Editor/`):

- `includePlatforms: ["Editor"]`, `autoReferenced: false`, and one reference, `NOPE.Runtime`, for the property drawer
  of `SerializableMaybe<T>` (#85). It never reaches a player, so code size is unchanged. `release.py package-check`
  holds it to the Editor (`PACKAGE_ASSEMBLIES`: an asmdef the gate does not know fails, and so does `NOPE.Editor`
  with any other platform or a player assembly that references it).
- Its own `versionDefines` entry defines `NOPE_UNITASK_INSTALLED` (`com.cysharp.unitask` 2.0.0 or later) for
  `NOPE.Editor` alone. It decides a warning, never what NOPE compiles.
- After a domain reload it logs **one** warning when either holds for the active build target:
  - UniTask is installed and the target defines neither `NOPE_UNITASK` nor `NOPE_AWAITABLE`;
  - `NOPE_UNITASK` or `NOPE_AWAITABLE` is defined for another build target (Player Settings, read per
    `NamedBuildTarget`) and not for this one, whether UniTask is installed or not. This is the lost define, and it
    is checked first.

  The text names the active target and the targets that have the symbol, says where to add it, and says that
  scripting define symbols are stored per build target.
- A build-target switch recompiles the scripts, so the check runs again after it. The `IActiveBuildTargetChanged`
  callback only re-arms the warning: during the callback the compiled symbols still belong to the previous target.
- The active target's symbols are the ones `NOPE.Editor` was compiled with (Player Settings, `csc.rsp`, a build
  profile's defines) plus that target's Player Settings.
- `NOPE_NO_SETUP_WARNING`, defined for the active build target, turns the check off. A define is the simplest
  opt-out: it is shared with the project like the symbols it is about, where an EditorPrefs key is per machine and a
  ProjectSettings key needs a file of its own. When `NOPE.Editor` is compiled with it, the check returns before it
  reads any build target.
- One warning per Editor session and text: `SessionState` keeps the last one logged, and a reload logs again only
  when the text changed; a reload with nothing to say forgets it.
- The build targets are `NamedBuildTarget`'s public static fields, without the obsolete ones and `Unknown`: no
  `NamedBuildTarget.FromBuildTargetGroup`, which throws for every retired `BuildTargetGroup` (14 of them in
  6000.0.85f2; Stadia only from 2023.1). An active target without a group (`BuildTarget.NoTarget`) is not checked;
  an active platform without a field of its own (GameCoreXboxSeries, GameCoreXboxOne; PS5 on 2022.3) is named by
  `FromBuildTargetGroup`, which has a name for every platform the Editor builds for. Symbols are split on `;`, `,`
  and spaces, as Unity splits them.
- The check never throws into a domain reload: an unexpected exception becomes at most one warning per session that
  names NOPE and says how to turn the check off.
- The decisions are pure functions, `SetupCheck.Warning(installed, defines per target, active target)` and
  `SetupCheck.Report(warning, session state, log)`, which `Assets/Tests/EditMode/SetupCheckTests.cs` tests in the
  Unity CI's Mono jobs, with the re-arming on a build-target switch and a check that throws.

*Kept as it was written; 2.0 is not pursued.* For 2.0, which is a redesign without a compatibility constraint, detection is a design input (label
`2.0-design`), not a compatibility question: there is no existing project to surprise. Under #112's Option 1
layout — UniTask extension methods in namespace `NOPE.UniTasks` (inside `NOPE.Runtime`) and `Awaitable`
overloads in assembly `NOPE.Awaitable` / namespace `NOPE.Awaitables` — auto-detecting UniTask no longer collides
with `Awaitable` files, because `using NOPE; using NOPE.Awaitables;` does not import `NOPE.UniTasks`. Keeping
UniTask inside `NOPE.Runtime` preserves `Result.Of` spelling and single-asmdef ergonomics, at the measured trade
of carrying row 4's ~575 KB IL2CPP *Minimal*-stripping footprint in any project that uses NOPE and has UniTask
installed (even only as a transitive dependency). Moving UniTask into its own `NOPE.UniTask` assembly under the
same `NOPE.UniTasks` namespace eliminates that ~575 KB cost when unreferenced (measured at *Minimal* in
[K-3](#k-3-integration-assemblies)), at the cost of moving UniTask static factories off `Result` (to a
`UniTaskResult`) — a 2.0 design trade weighed in #112.

**Issue:** #104 (decided: B, with the setup warning of `NOPE.Editor`).

### K-2. `Awaitable` stays opt-in in 1.x

`versionDefines` can also test the editor version (`"name": "Unity", "expression": "2023.1"`), so
`NOPE_AWAITABLE` could be defined automatically. It must not be: with both backends compiled in, an `async`
lambda passed to a method on a plain receiver, a plain collection or a static factory is ambiguous
([A-5](02-async-architecture.md#a-5-both-backends-at-once-compile-error-then-ambiguity)), so auto-enabling
`Awaitable` would break those `async` lambdas for every UniTask user on Unity 2023.1 and later. With #116 (released
in 1.5.0) the package compiles with both symbols, and the README documents the explicit return type that user code
then needs; that makes the combination usable for a project that asks for it, not a default.

For the same reason K-1 never detects UniTask in a project that defines `NOPE_AWAITABLE`.

`NOPE_AWAITABLE` remains a manual define in 1.x. A layout in which the two backends cannot collide (separate
assemblies and namespaces) is a 2.0 design input: #112.

### K-3. Integration assemblies

**Mechanism.** An integration with R3, MessagePipe or VContainer must not make the core depend on them, and must
not produce compile errors when the other library is missing. Unity offers two patterns, both used by Cysharp:

| Pattern | Used by | How it works |
|---|---|---|
| `versionDefines` + `#if` around every file | `UniTask.Addressables`, `UniTask.TextMeshPro`, `UniTask.DOTween` | The assembly always exists; it is empty when the dependency is missing. |
| `versionDefines` + `defineConstraints` | Unity's own packages | The assembly is not compiled at all when the dependency is missing. |

Both patterns were checked in Unity 6000.3.30f1 with throwaway assemblies. An asmdef whose `versionDefines` entry for `com.cysharp.unitask` produces the symbol named in its own `defineConstraints` was compiled when UniTask was installed. One that asked for `com.cysharp.r3`, which was not installed, was skipped without an error, although it listed a precompiled reference (`R3.dll`) that did not exist. The second pattern is the better fit: the integration assembly does not exist at all in a project without the other library, and its sources need no `#if`.

**Fix.** New assemblies inside the same package, next to `Runtime/` (not under it, so they are not swallowed by
`NOPE.Runtime.asmdef`):

```
Packages/Unity-NOPE/
  Runtime/                         NOPE.Runtime            (core + UniTask + Awaitable, as today)
  Integrations/
    R3/NOPE.R3.asmdef              needs com.cysharp.r3
    MemoryPack/NOPE.MemoryPack.asmdef  needs com.cysharp.memorypack
```

```json
{
  "name": "NOPE.R3",
  "rootNamespace": "NOPE.R3",
  "references": ["NOPE.Runtime"],
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "versionDefines": [{ "name": "com.cysharp.r3", "expression": "1.0.4", "define": "NOPE_R3_INTEGRATION" }],
  "defineConstraints": ["NOPE_R3_INTEGRATION"],
  "noEngineReferences": true
}
```

Notes:

- R3's core is a precompiled `R3.dll` delivered through NuGetForUnity or UnityNuGet (`org.nuget.r3`), bringing
  four transitive DLLs (`Microsoft.Bcl.TimeProvider`, `System.Threading.Channels`,
  `System.ComponentModel.Annotations`, `System.Runtime.CompilerServices.Unsafe`); `com.cysharp.r3` (`R3.Unity`)
  is the Unity layer. `NOPE.R3` ships with `overrideReferences: false` and `precompiledReferences: []` so it
  auto-references `R3.dll` and its transitive DLLs without referencing `R3.Unity` or loosening the #83 package
  gate (`release.py check_assembly_definitions` rejects `precompiledReferences` and foreign asmdef references).
  `expression` is `1.0.4`, the first R3 version whose `SelectAwait` accepts `cancelOnCompleted`, guarded by
  `dotnet/src/NOPE.R3.Floor` in CI (#88).
- Every new file and folder needs a `.meta` file (release rule from #44).
- `NOPE.R3` uses public `TryGetValue`/`TryGetError` and `Result.Success`/`Failure` instead of adding
  `[assembly: InternalsVisibleTo("NOPE.R3")]` to `NOPE.Runtime`, keeping `NOPE.Runtime` untouched.
- What each integration should contain is in [4. Ecosystem coexistence](04-ecosystem-coexistence.md).

**Why not separate UPM packages** (`com.kwanjoong.nope.r3`)? They would declare real dependencies in
`package.json`, but each needs its own version, tag prefix and OpenUPM entry. The integrations are a few files.
One package with constraint-gated assemblies keeps one version number and one release.

**Why UniTask does not move out.** The UniTask overloads include static members of `Result` (`Result.Of`,
`Result.SuccessIf`, `Result.Combine`), which cannot be defined in another assembly. And every asmdef-based
consumer references `NOPE.Runtime` only; moving the extension methods would break their compilation until they
add a reference. Both are breaking changes and are evaluated for 2.0 only.

**What an assembly costs when it is not used.** Nothing for a package assembly: a package assembly that no code
in the build uses is dropped before IL2CPP runs, even at *Minimal* managed stripping (the least aggressive level
IL2CPP offers). An unused assembly under `Assets/` is kept at *Minimal* (+16,528 B of `GameAssembly`, macOS arm64,
6000.0.85f2, measured in the delta review of PR #151); NOPE's assemblies are package assemblies. Measured in
the audit's IL2CPP code-size table ([`results/SUMMARY.md`](experiments/NopeAudit/results/SUMMARY.md#il2cpp-code-size-faster-runtime-arm64),
rows 1–3, where both `UniTask` and `autoReferenced` `NOPE.Runtime` are in the manifest and compiled on every row,
and only the code roots differ):

- row 1 (neither used): 16,394,076 B of compiled C#;
- row 2 (one UniTask call): +18,743,704 B (`NOPE.Runtime` still absent);
- row 3 (one `default(Unit).Equals(null)`): +52,924 B (sync `NOPE.Runtime` kept whole).

An assembly that is used is kept whole at *Minimal*, so the unit of code-size cost is the assembly, not the
method. That is an argument for keeping optional surface in its own assembly, and it defines the 2.0 trade in
#112: keeping UniTask overloads inside `NOPE.Runtime` charges ~575 KB at *Minimal* to every NOPE project that
has UniTask installed (even transitively), whereas a separate `NOPE.UniTask` assembly costs nothing until a file
calls into it.

**Breaking?** No, additive.
**Issue:** #88 (the R3 adapter; MessagePipe and VContainer as samples only).

### K-4. Can the core be `noEngineReferences`?

**Mechanism.** `noEngineReferences: true` removes `UnityEngine.*` and `UnityEditor.*` from an assembly's
references. It proves the code is engine-independent and lets the same sources ship as a plain .NET library.

**Evidence.**

- After #47 the only `UnityEngine` usage in the runtime is `Awaitable`, inside `#if NOPE_AWAITABLE`.
- MessagePipe's Unity assembly is `noEngineReferences: true` *and* references `UniTask`, so the combination is
  legal.
- A copy of the runtime sources in an assembly with `noEngineReferences: true`, a reference to `UniTask` and a `versionDefines` entry that sets `NOPE_UNITASK` compiled in Unity 6000.3.30f1. The synchronous API and the UniTask overloads are engine-free as they stand.

**Conclusion.** The core cannot set the flag while the `Awaitable` overloads live in it: `Awaitable` is defined in
`UnityEngine.CoreModule`, and a project that defines `NOPE_AWAITABLE` would stop compiling. So:

- *1.x:* leave the flag off. CI already compiles the sources without Unity (`dotnet/src/NOPE.Runtime.Plain` from
  #42), which gives the same guarantee without touching the asmdef.
- *2.0:* when the `Awaitable` overloads move to `NOPE.Awaitable` (#112), set
  `noEngineReferences: true` on the core.

### K-5. NuGet / plain .NET distribution

The sources already build outside Unity (#42). Publishing is a different question, because of how the
assembly is cut:

| Option | Problem |
|---|---|
| One NuGet package, compiled with `NOPE_UNITASK` | Forces a UniTask dependency on every consumer. |
| Two packages with the same assembly name, with and without UniTask | Two different `NOPE.Runtime.dll` with the same identity cannot coexist in one dependency graph. |
| `NOPE` (core) + `NOPE.UniTask` (extensions) as separate assemblies | Clean, but needs the async static factories (`Result.Of(Func<UniTask<T>>, ...)`) to leave the `Result` type. Breaking. |

**Conclusion.** Do not publish to NuGet from the 1.x layout. Decide the assembly split for 2.0 first
(#111, #112), then publish from that. Demand is low: Unity users install through UPM/OpenUPM, and .NET users
outside Unity have established alternatives. The positioning document (its section 2.3) reads Unity 7's NuGet
policy as: a NuGet package may not use Unity APIs, and a UPM package may not import a NuGet package. The second
half did not hold in the review of that document (#94), which found that a UPM package can depend on
CSharpFunctionalExtensions in Unity 7. What a NuGet build of NOPE could be in Unity 7 is therefore open; the
2.0 layout decides it ([8. Roadmap](08-roadmap.md#differentiation-track)).

**Issue:** #113.

### K-6. Namespaces

`using NOPE.Runtime.Core; using NOPE.Runtime.Core.Result; using NOPE.Runtime.Core.Maybe;` is three lines for one
small library, and two of the namespaces have the same name as the type they contain. The second point causes
real compile errors; see [E-2](04-ecosystem-coexistence.md#e-2-a-namespace-named-like-its-type). Flattening to a
single `NOPE` namespace is a breaking change proposed for 2.0: #111.

### K-7. Samples and package metadata

- The sample is not shipped. Unity's convention is a `Samples~` folder plus a `samples` array in `package.json`,
  which adds an *Import* button in the Package Manager. The sample asmdef should use `defineConstraints` so
  that it does not break a project without UniTask or VContainer (#55 hit this in the development project).
- `package.json` can carry `changelogUrl` and `licensesUrl`.

**Issue:** #108.

**Done in #108** (samples only): `Samples~` holds *Basics*, *Async with UniTask* and *CSharpFunctionalExtensions
interop* (#87), each listed in `package.json`'s `samples`. Basics and Async with UniTask have `versionDefines` on
`com.kwanjoong.nope` and `defineConstraints` (Async with UniTask also `NOPE_UNITASK`), so that an import without their
dependencies compiles nothing instead of failing. The interop sample has none: CSharpFunctionalExtensions comes as a DLL,
which no version define can detect, so its description warns first (#87). The *Unity samples* workflow compiles every
sample in Unity, with and without UniTask (#216), and `release.py package-check` matches the `samples` entries with the
folders. `Assets/NOPE_Examples` is gone. `changelogUrl` and `licensesUrl` are still open.

## 3.3 Target layout

```
Packages/Unity-NOPE/
  Runtime/                        NOPE.Runtime      no UniTask detection (K-1: #104 chose option B)
  Editor/                         NOPE.Editor       Editor only: the setup warning of K-1 (#104), the drawer of SerializableMaybe<T> (#85)
  Integrations/R3/                NOPE.R3           1.6
  Analyzers/                      NOPE.Analyzers.dll (RoslynAnalyzer label)  1.6
  Samples~/                       importable samples  1.6
  # 2.0 design inputs (#111, #112; label 2.0-design), not decisions (Option 1):
  Runtime/                        NOPE.Runtime      noEngineReferences: true; sync core in namespace NOPE, UniTask extensions in NOPE.UniTasks (UniTask factories stay on NOPE.Result)
  Runtime.Awaitable/              NOPE.Awaitable    namespace NOPE.Awaitables (factories on AwaitableResult), Unity 2023.1+
```

Keeping UniTask inside `NOPE.Runtime` trades ~575 KB of IL2CPP *Minimal*-stripping code size in projects that
have UniTask installed (even only transitively) for keeping `Result.Of(async () => ...)` spelling and a single
asmdef reference. Moving UniTask into its own `NOPE.UniTask` assembly (under the same `NOPE.UniTasks` namespace)
eliminates that ~575 KB when unreferenced ([K-3](#k-3-integration-assemblies)) and enables a UniTask-free core
for plain-.NET NuGet (#113), at the cost of moving UniTask static factories off `Result` (to `UniTaskResult`).
Weighing ~575 KB against `Result.Of` spelling is a 2.0 design choice in #112.
