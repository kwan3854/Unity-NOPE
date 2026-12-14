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
    "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.9.0"
  }
}
```

### Versions

A Git URL without a tag installs the latest commit of `main`, which is always the latest release. Unity pins the commit it installed in `Packages/packages-lock.json`, so a newer release arrives only when you update the package. To pin a version, append its tag, as above. Tags have a `v` prefix (`#v1.9.0`, not `#1.9.0`); every version is listed under [Releases](https://github.com/kwan3854/Unity-NOPE/releases).

### Defines

| Scripting define | What it adds | What it needs |
|---|---|---|
| (none) | the synchronous API | nothing |
| `NOPE_UNITASK` | the async overloads on `UniTask` | [UniTask](https://github.com/Cysharp/UniTask) in the project |
| `NOPE_AWAITABLE` | the async overloads on `Awaitable` | Unity 6 or later |

Set them in **Player Settings › Other Settings › Scripting Define Symbols**, for every build target you ship ([why](async.md#nope_unitask-or-nope_awaitable)). Defining both is supported, but `async` lambdas may then need an explicit return type ([Using both defines](async.md#using-both-defines)).

The Editor checks this setup for you. When scripts load, and again after you switch build target, NOPE logs one warning if UniTask is installed but the active build target defines neither symbol, or if `NOPE_UNITASK` or `NOPE_AWAITABLE` is defined for other build targets but not the active one. The check is in the Editor-only assembly `NOPE.Editor` and adds nothing to players. To turn it off for a build target, define `NOPE_NO_SETUP_WARNING` there.

### Stripped players

NOPE has no package dependencies and needs no `link.xml` or `[Preserve]`. CI ([Code size and stripped players](https://github.com/kwan3854/Unity-NOPE/actions/workflows/code-size.yml)) builds Unity 6000.0.85f2 players that hold NOPE as a game installs it, and runs every head-to-head scenario in each, through NOPE's synchronous and UniTask APIs: Mono at managed stripping level Disabled, Minimal and High, and IL2CPP at Minimal and High. The same job keeps a budget on the code NOPE adds to an IL2CPP player. CSharpFunctionalExtensions 3.7.0 fails only on Unity 6 Mono with non-default stripping (Minimal or High), where its first `Result` extension call throws `TypeInitializationException`; it runs on IL2CPP at both levels. That failure was measured outside this job, on Unity 6000.0.85f2 ([`mono-stripping-6000.0.85f2.txt`](../../../docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt)). Mono is removed in Unity 7. Unity 7 (7000.0.0a23, CoreCLR and IL2CPP players) was tested by hand at Minimal only, with NOPE 1.4.1 ([positioning, 4.6](../../../docs/design/positioning.md#46-code-size-and-stripping)).

### Nullable reference types

NOPE's public API carries nullable annotations. They matter only in code that enables nullable reference types (`#nullable enable` in a file, or `-nullable:enable` in a `csc.rsp`); without that, the compiler ignores them. Either way they change nothing at run time, and no call binds to a different overload.

| API | Annotation | In code with nullable enabled |
|---|---|---|
| `Maybe<T>.From`, the conversion from `T`, `Or(fallbackValue)`, `Maybe.FromAlive` | take a `T?` | null is accepted and gives `None`; `Value` is a `T`, not null after `HasValue` |
| `TryGetValue`, `TryGetError`, `TryGetAlive` | `[MaybeNullWhen(false)] out T` | the out value is not null where the call returned `true` |
| `GetValueOrDefault(defaultValue = default)` | returns `T?`, `[NotNullIfNotNull]` | not null when you pass a non-null default; possibly null without one (CS8602 on use) |
| `GetValueOrDefault(defaultValue)` on a `UniTask<Maybe<T>>` or `Awaitable<Maybe<T>>` | returns `UniTask<T?>` or `Awaitable<T?>` | possibly null even with a non-null default (CS8602 on use): the attribute cannot reach a task's type argument. `await` the `Maybe` first, then call the synchronous `GetValueOrDefault(defaultValue)` |
| `Deconstruct` | `out T? value`, `out E? error` | the side that is absent is `default`: check `isSuccess` or `hasValue`, then use `!` or `Value` |
| `Success(value)`, `Failure(error)`, the conversions to `Result<T, E>`, `Ensure(…, error)` and the other operators | `T` and `E` as given | null for a non-null `T` or `E` warns (CS8625, CS8604); write `Result<string?, E>` when null is a valid value |
| `Value`, `Error` | `T`, `E` | not null for non-null type arguments, with no check needed after `IsSuccess` |
| `TryFind(key)` on a `Dictionary<TKey, TValue>` | `where TKey : notnull`, as `Dictionary` has on .NET | calling it on a `Dictionary<string?, V>` warns (CS8714); the `IReadOnlyDictionary<TKey, TValue>` overload has no such constraint |

What the compiler does not see: `default(Result<T, E>)` is a failure whose `Error` is `default(E)`, null for a reference type ([U-2](../../../docs/design/05-unity-semantics.md)); and a `Result<string?, E>` that holds a null success value returns null from `GetValueOrDefault("x")`. Where `E` is inferred from a null argument (`result.Ensure(check, null)`), Roslyn 4.3 and later report the receiver (CS8620) rather than the null (CS8625).

## Samples

<a id="example-project"></a>The package comes with five samples. To import one, open **Window › Package Manager › Unity NOPE › Samples** and press **Import**. Unity copies it to `Assets/Samples/Unity NOPE/<version>/<sample>`, and from then on it is your code.

| Sample | What it shows | It compiles when |
|---|---|---|
| **Basics** | A `Result` pipeline, `Maybe`, deconstruction, and the state-passing overloads with `static` lambdas and error factories that run only on failure | NOPE 1.7.0 or newer is installed |
| **Async with UniTask** | An async pipeline that takes the fast path when its tasks have already completed, a `CancellationToken` passed as the state, and a cancellation that does not become a failure | UniTask is installed and `NOPE_UNITASK` is defined |
| **NOPE with VContainer** | A service returning `Result<T, E>` and an `IStartable` presenter wired through `LifetimeScope`, keeping errors as values across the DI boundary | NOPE 1.7.0 or newer and VContainer 1.7.0 or newer (`jp.hadashikick.vcontainer`) are installed |
| **NOPE with MessagePipe** | An async request handler returning `UniTask<Result<T, E>>`, a subscriber consuming published results with `Match`, and cancellation kept apart from failure | UniTask, `NOPE_UNITASK` and MessagePipe 1.3.0 or newer (`com.cysharp.messagepipe`) are present |
| **CSharpFunctionalExtensions interop** | `ToNope()` and `ToCfe()`, for a migration in steps ([below](#migrating-from-csharpfunctionalextensions)) | always: import it only into a project that has CSharpFunctionalExtensions, or the project stops compiling with CS0246 |

Every sample except CSharpFunctionalExtensions interop has define constraints: imported without what it needs, it compiles to nothing instead of breaking the project. Each sample has a README, and the runnable samples include a component to add to a GameObject that logs what it does in Play Mode.

If your own code is in an assembly definition and you define `NOPE_UNITASK`, reference `UniTask` next to `NOPE.Runtime`, as the samples do. Some of NOPE's overloads then use UniTask types, and without the reference the compiler reports CS0012 on calls such as `Map` or `TryFind`.

## Migrating from CSharpFunctionalExtensions

Most operator names are the same as in CSharpFunctionalExtensions, but a search-and-replace is not a migration. In CSharpFunctionalExtensions, `default(Result<T, E>)` is a success and `Result.Of` catches nothing; in NOPE, `default` is a failure and `Result.Of` catches. The [migration guide](migrating-from-csharpfunctionalextensions.md) lists every method family of CSharpFunctionalExtensions 3.7.0 with what it becomes in NOPE, and every behaviour that changes although the code still compiles. Tests run both libraries side by side to keep it true.

To migrate in steps, import the package's **CSharpFunctionalExtensions interop** sample (Package Manager → Unity NOPE → *Samples*) into a project that already has CSharpFunctionalExtensions: it converts results and maybes both ways. NOPE itself does not depend on CSharpFunctionalExtensions.

## Using NOPE with R3

R3 also declares `Unit` and `Result`, so a file that imports `R3` and NOPE's namespaces gets error CS0104 (an ambiguous reference) on `Unit` and on `Result.Of(...)`, `Result.SuccessIf(...)` and the other factories. Two aliases at the top of the file fix it ([E-1](../../../docs/design/04-ecosystem-coexistence.md#e-1-unit-and-result-collide-with-r3)):
```csharp
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;
```

When `com.cysharp.r3` (1.0.4+) is installed, the optional `NOPE.R3` assembly compiles automatically with operators for `Observable<Result<T, E>>` and `Maybe<T>` streams ([R3 adapter guide](r3.md)).

## Using NOPE with MemoryPack

When `com.cysharp.memorypack` (1.21.0+) is installed alongside MemoryPack's NuGet assemblies, the optional `NOPE.MemoryPack` assembly compiles automatically with IL2CPP-safe formatters for `Result<T, E>` and `Maybe<T>`. Call `NopeMemoryPack.RegisterResult<T, TError>()` and `NopeMemoryPack.RegisterMaybe<T>()` once at startup for each closed type you serialize, and add `[MemoryPackAllowSerialize]` on direct reference-containing `Result`/`Maybe` fields in `[MemoryPackable]` types ([MemoryPack adapter guide](memorypack.md)).
