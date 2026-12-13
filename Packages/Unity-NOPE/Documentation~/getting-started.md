# Getting started

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/getting-started.md) · [日本語](ja/getting-started.md) · [中文](zh-CN/getting-started.md)</sub>

## Installation

Pick one way. Each installs the same package, `com.kwanjoong.nope`, which depends on no other package.

| Way | How |
|---|---|
| OpenUPM | `openupm add com.kwanjoong.nope` |
| Package Manager | **Window › Package Manager › + › Add package from git URL…**, then paste `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE` |
| `Packages/manifest.json` | add the same URL under `dependencies` (below) |
| A copy | clone or download the repository, then put `Packages/Unity-NOPE` in your project's `Packages/` or `Assets/Plugins` |

```json
{
  "dependencies": {
    "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.7.0"
  }
}
```

### Versions

A Git URL without a tag installs the latest commit of `main`, which is always the latest release. Unity pins the commit it installed in `Packages/packages-lock.json`, so a newer release arrives only when you update the package. To pin a version, append its tag, as above. Tags have a `v` prefix (`#v1.7.0`, not `#1.7.0`); every version is listed under [Releases](https://github.com/kwan3854/Unity-NOPE/releases).

### Defines

| Scripting define | What it adds | What it needs |
|---|---|---|
| (none) | the synchronous API | nothing |
| `NOPE_UNITASK` | the async overloads on `UniTask` | [UniTask](https://github.com/Cysharp/UniTask) in the project |
| `NOPE_AWAITABLE` | the async overloads on `Awaitable` | Unity 6 or later |

Set them in **Player Settings › Other Settings › Scripting Define Symbols**, for every build target you ship ([why](async.md#nope_unitask-or-nope_awaitable)). Defining both is supported, but `async` lambdas may then need an explicit return type ([Using both defines](async.md#using-both-defines)).

### Stripped players

NOPE has no package dependencies and needs no `link.xml` or `[Preserve]`. CI ([Code size and stripped players](https://github.com/kwan3854/Unity-NOPE/actions/workflows/code-size.yml)) builds Unity 6000.0.85f2 players that hold NOPE as a game installs it, and runs every head-to-head scenario in each, through NOPE's synchronous and UniTask APIs: Mono at managed stripping level Disabled, Minimal and High, and IL2CPP at Minimal and High. The same job keeps a budget on the code NOPE adds to an IL2CPP player. CSharpFunctionalExtensions 3.7.0 fails only on Unity 6 Mono with non-default stripping (Minimal or High), where its first `Result` extension call throws `TypeInitializationException`; it runs on IL2CPP at both levels. That failure was measured outside this job, on Unity 6000.0.85f2 ([`mono-stripping-6000.0.85f2.txt`](../../../docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt)). Mono is removed in Unity 7. Unity 7 (7000.0.0a23, CoreCLR and IL2CPP players) was tested by hand at Minimal only, with NOPE 1.4.1 ([positioning, 4.6](../../../docs/design/positioning.md#46-code-size-and-stripping)).

## Example Project

This repository includes an example Unity project that demonstrates the NOPE library in action. To use the example project:

1. Clone the entire repository:
   ```bash
   git clone https://github.com/kwan3854/Unity-NOPE.git
   ```
2. Open the cloned repository as a Unity project (the repository itself is the Unity project).
3. In the Unity Editor, navigate to and open example scenes located in: `Assets/NOPE_Examples/Scene/`
4. Run the example scenes to see various NOPE library features in action.
5. Study the example code in: `Assets/NOPE_Examples/Scripts/`

## Migrating from CSharpFunctionalExtensions

Most operator names are the same as in CSharpFunctionalExtensions, but a search-and-replace is not a migration. In CSharpFunctionalExtensions, `default(Result<T, E>)` is a success and `Result.Of` catches nothing; in NOPE, `default` is a failure and `Result.Of` catches. The [migration guide](migrating-from-csharpfunctionalextensions.md) lists every method family of CSharpFunctionalExtensions 3.7.0 with what it becomes in NOPE, and every behaviour that changes although the code still compiles. Tests run both libraries side by side to keep it true.

To migrate in steps, import the package's **CSharpFunctionalExtensions interop** sample (Package Manager → Unity NOPE → *Samples*) into a project that already has CSharpFunctionalExtensions: it converts results and maybes both ways. NOPE itself does not depend on CSharpFunctionalExtensions.

## Using NOPE with R3

R3 also declares `Unit` and `Result`, so a file that imports `R3` and NOPE's namespaces gets error CS0104 (an ambiguous reference) on `Unit` and on `Result.Of(...)`, `Result.SuccessIf(...)` and the other factories. Two aliases at the top of the file fix it ([E-1](../../../docs/design/04-ecosystem-coexistence.md#e-1-unit-and-result-collide-with-r3)):
```csharp
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;
```

## Using NOPE with MemoryPack

When `com.cysharp.memorypack` (1.21.0+) is installed alongside MemoryPack's NuGet assemblies, the optional `NOPE.MemoryPack` assembly compiles automatically with IL2CPP-safe formatters for `Result<T, E>` and `Maybe<T>`. Call `NopeMemoryPack.RegisterResult<T, TError>()` and `NopeMemoryPack.RegisterMaybe<T>()` once at startup for each closed type you serialize, and add `[MemoryPackAllowSerialize]` on direct reference-containing `Result`/`Maybe` fields in `[MemoryPackable]` types ([MemoryPack adapter guide](memorypack.md)).
