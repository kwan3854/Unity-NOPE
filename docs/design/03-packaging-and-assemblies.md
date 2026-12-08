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
  package.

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

**Fix.** Add to `NOPE.Runtime.asmdef`:

```json
"versionDefines": [
  { "name": "com.cysharp.unitask", "expression": "2.0.0", "define": "NOPE_UNITASK" }
]
```

Compatibility, case by case:

| Project today | After the change |
|---|---|
| UniTask via UPM, `NOPE_UNITASK` defined by hand | No change. The symbol is defined twice, which is harmless. The manual define can be removed. |
| UniTask via UPM, define missing, async API wanted | Starts working. |
| UniTask copied into `Assets/` (`.unitypackage` install) | No change. `versionDefines` only sees packages, so the manual define stays the documented fallback. |
| No UniTask | No change. |
| UniTask via UPM, define deliberately absent | **The UniTask overloads appear.** See below. |

The last row is the only risk, in two ways. The first is code size: the 121 UniTask overloads add
575 KB of native code to an IL2CPP build at the default managed stripping level, whether or not they are
called ([A-10](02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)). The second is overload
resolution. New overloads can change how existing code binds:

```csharp
// Before: Map(Func<T, TNew>) with TNew = UniTask<int>      -> Result<UniTask<int>, E>
// After:  Map(Func<T, UniTask<TNew>>) is more specific     -> UniTask<Result<int, E>>
var r = result.Map(x => LoadAsync(x));
```

The change is visible at compile time (the variable's type changes, so later code fails to compile) and it only
affects projects that have UniTask installed, chose not to enable it in NOPE, and still pass UniTask-returning
lambdas to NOPE. To make the upgrade safe for them too, add an opt-out symbol: the async blocks compile under
`#if NOPE_UNITASK && !NOPE_DISABLE_UNITASK`. The condition is written once, in the code generator
([A-9](02-async-architecture.md#a-9-two-hand-written-copies-of-121-overloads)).

**Breaking?** No, with the opt-out. The release notes must describe the last row, including the code size and
the symbol that turns the overloads off.
**Issue:** #104.

### K-2. `Awaitable` stays opt-in in 1.x

`versionDefines` can also test the editor version (`"name": "Unity", "expression": "2023.1"`), so
`NOPE_AWAITABLE` could be defined automatically. It must not be, for two reasons:

1. With both backends compiled in, every `async` lambda passed to NOPE is ambiguous
   ([A-5](02-async-architecture.md#a-5-both-backends-at-once-compile-error-then-ambiguity)). Auto-enabling
   `Awaitable` would break UniTask users on Unity 2023.1 and later.
2. The package does not compile with both defines today (#46).

`NOPE_AWAITABLE` remains a manual define until the `Awaitable` overloads move to their own assembly
(#112).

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
    MessagePipe/NOPE.MessagePipe.asmdef   needs com.cysharp.messagepipe (only if E-6 finds a helper worth shipping)
```

```json
{
  "name": "NOPE.R3",
  "references": ["NOPE.Runtime", "R3.Unity"],
  "overrideReferences": true,
  "precompiledReferences": ["R3.dll"],
  "autoReferenced": true,
  "versionDefines": [{ "name": "com.cysharp.r3", "expression": "1.0.0", "define": "NOPE_R3_INTEGRATION" }],
  "defineConstraints": ["NOPE_R3_INTEGRATION"]
}
```

Notes:

- R3's core is a precompiled `R3.dll` delivered through NuGetForUnity; `com.cysharp.r3` (assembly `R3.Unity`,
  `overrideReferences: true`, `precompiledReferences: ["R3.dll", ...]`) is the Unity layer. A NOPE integration
  needs the DLL reference for `Observable<T>`. The package version define is a proxy for "R3 is installed".
- Every new file and folder needs a `.meta` file (release rule from #44).
- `[assembly: InternalsVisibleTo("NOPE.R3")]` in the core lets integrations use the unchecked accessors from
  [P-1](01-runtime-performance.md#p-1-accessors-and-factories-are-called-out-of-line).
- What each integration should contain is in [4. Ecosystem coexistence](04-ecosystem-coexistence.md).

**Why not separate UPM packages** (`com.kwanjoong.nope.r3`)? They would declare real dependencies in
`package.json`, but each needs its own version, tag prefix and OpenUPM entry. The integrations are a few files.
One package with constraint-gated assemblies keeps one version number and one release.

**Why UniTask does not move out.** The UniTask overloads include static members of `Result` (`Result.Of`,
`Result.SuccessIf`, `Result.Combine`), which cannot be defined in another assembly. And every asmdef-based
consumer references `NOPE.Runtime` only; moving the extension methods would break their compilation until they
add a reference. Both are breaking changes and are evaluated for 2.0 only.

**What an assembly costs when it is not used.** Nothing: an assembly that no code in the build references is
dropped before IL2CPP runs (measured at *Minimal*, the least aggressive level IL2CPP offers). An assembly that
is referenced is kept whole at that level, so the unit of code-size cost is the assembly, not the method. That is an argument
for keeping optional surface in its own assembly, and it applies to the 2.0 question of where the async
overloads live (#112).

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
outside Unity have established alternatives. The positioning document (its section 2.3) reports that under
Unity 7's NuGet policy a NuGet package may not use Unity APIs and a UPM package may not import a NuGet package.
If that holds at release, a NuGet build could only be the engine-free core, for code shared with a server, and
Unity projects keep installing through UPM ([8. Roadmap](08-roadmap.md#differentiation-track)).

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

## 3.3 Target layout

```
Packages/Unity-NOPE/
  Runtime/                        NOPE.Runtime      1.5: versionDefines for UniTask, opt-out symbol
  Integrations/R3/                NOPE.R3           1.6
  Integrations/MessagePipe/       NOPE.MessagePipe  1.6 (if kept, see 4. Ecosystem coexistence)
  Analyzers/                      NOPE.Analyzers.dll (RoslynAnalyzer label)  1.6
  Samples~/                       importable samples  1.6
  # 2.0, if approved:
  Runtime/                        NOPE              noEngineReferences: true, namespace NOPE
  Runtime.UniTask/                NOPE.UniTask      or kept inside the core; decided in the 2.0 issue
  Runtime.Awaitable/              NOPE.Awaitable    namespace NOPE.Awaitables
```
