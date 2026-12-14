<div align="center">

<img src="Documentation~/NOPE.png" alt="NOPE: No Overused Possibly Evil Exceptions" width="480">

### Results and optional values for Unity, without exceptions or nulls

`Result<T, E>` and `Maybe<T>` as readonly structs, for synchronous code, UniTask and Unity 6 `Awaitable`.<br>
A pipeline whose lambdas capture nothing allocates nothing.

[![OpenUPM](https://img.shields.io/npm/v/com.kwanjoong.nope?label=OpenUPM&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.kwanjoong.nope/)
[![.NET CI](https://img.shields.io/github/actions/workflow/status/kwan3854/Unity-NOPE/dotnet-ci.yml?branch=main&label=tests)](https://github.com/kwan3854/Unity-NOPE/actions/workflows/dotnet-ci.yml?query=branch%3Amain)
[![Unity 2022.3+](https://img.shields.io/badge/Unity-2022.3%2B-555?logo=unity)](Packages/Unity-NOPE/package.json)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue)](LICENSE)

**English** · [한국어](README-KR.md) · [日本語](README-JP.md) · [中文](README-CN.md)

</div>

## Why NOPE

<a id="motivation--identity"></a>Measured against CSharpFunctionalExtensions (CFE) 3.7.0 in CI; every ratio is one a second run reproduced.

- **Faster pipelines:** up to 2.9× faster than CFE on a Unity 6 IL2CPP player ([chart](#synchronous-pipelines)).
- **No garbage:** 0 B per purchase with `static` lambdas, on every runtime measured ([chart](#allocation)).
- **Async on UniTask:** up to 4.7× faster than CFE on `Task`; on `Awaitable`, CFE is faster ([chart](#async-pipelines)).
- **Smaller IL2CPP players by default:** 4.90 MB less than CFE at Minimal stripping ([chart](#code-size)).
- **Nothing hidden:** no dependencies, no global settings, no thread hops ([features](#features-overview)).

<p align="center">
<a id="synchronous-pipelines" href="docs/benchmarks/head-to-head.md"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/sync-time-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/sync-time-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/sync-time-light-wide.svg">
  <img src="docs/benchmarks/charts/sync-time-light.svg" alt="Time per synchronous purchase, lower is better. Unity 6 IL2CPP: NOPE 60.5 ns, CFE 173 ns, 2.9× faster than CFE. Unity 6 Mono: NOPE 104 ns, CFE 260 ns, 2.5× faster than CFE. .NET 8: NOPE 11.2 ns, CFE 15.3 ns, 1.4× faster than CFE. .NET 9: withheld, the two processes disagree.">
</picture></a><br>
<sub>Unity 6000.0.85f2 IL2CPP (AMD EPYC 9V45) and Mono (AMD EPYC 7763) players, .NET 8.0.34 (AMD EPYC 9V74); Linux x64, GitHub-hosted runners. Runs <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890433493">48890433493</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890437495">48890437495</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48897165051">48897165051</a>. <a href="docs/benchmarks/head-to-head.md">Benchmark page</a> · <a href="docs/benchmarks/charts/README.md#time-per-synchronous-purchase">numbers as a table</a></sub>
</p>

## 30-second example

A purchase that can fail in four ways, without an exception, a `null` or an allocation:

```csharp
using NOPE.Runtime.Core.Result;

enum BuyError { NotFound, LevelTooLow, NotEnoughGold, InventoryFull }

Result<Receipt, BuyError> Buy(Player player, Shop shop, int itemId) =>
    shop.Find(itemId)                                        // Result<Item, BuyError>
        .Ensure(player, static (item, p) => item.Level <= p.Level, BuyError.LevelTooLow)
        .Ensure(player, static (item, p) => item.Price <= p.Gold, BuyError.NotEnoughGold)
        .Bind(shop, static (item, s) => s.Reserve(item))     // Result<Receipt, BuyError>
        .Tap(player, static (receipt, p) => p.Gold -= receipt.Price);

string message = Buy(player, shop, 42).Match(
    static receipt => $"Bought {receipt.Item}",
    static error => error == BuyError.NotEnoughGold ? "Not enough gold" : error.ToString());
```

- Each step runs only when the step before it succeeded. The first failure skips the rest and goes to `Match`.
- The error type is yours, here an enum, so the signature shows every way the call can fail.
- The lambdas are `static` and take their context as state, so the pipeline allocates nothing ([Pipelines that need context](Packages/Unity-NOPE/Documentation~/result.md#6-pipelines-that-need-context)).

Async steps chain the same way, on UniTask or Unity 6 `Awaitable` ([Async](Packages/Unity-NOPE/Documentation~/async.md)).

## Installation

```
openupm add com.kwanjoong.nope
```

Or in **Window › Package Manager › + › Add package from git URL…**:

```
https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE
```

Append a tag to pin a version, for example `#v1.9.0`. The package depends on no other package. For async code, add one scripting define:

| Define | Adds | Needs |
|---|---|---|
| `NOPE_UNITASK` | the async overloads on `UniTask` | [UniTask](https://github.com/Cysharp/UniTask) |
| `NOPE_AWAITABLE` | the async overloads on `Awaitable` | Unity 6 or later |

Without either, you get the synchronous API. [Getting started](Packages/Unity-NOPE/Documentation~/getting-started.md) has the details: versions, both defines at once, stripped players and the samples.

The Editor checks this setup: when UniTask is installed but the active build target defines neither symbol, or a symbol is defined for other build targets but not the active one, NOPE logs one warning ([details](Packages/Unity-NOPE/Documentation~/getting-started.md#defines)).

## Samples

Import them from **Window › Package Manager › Unity NOPE › Samples** ([details](Packages/Unity-NOPE/Documentation~/getting-started.md#samples)).

| Sample | Shows | Needs |
|---|---|---|
| Basics | `Result` pipelines, `Maybe`, deconstruction, state-passing overloads that allocate nothing | NOPE only |
| Async with UniTask | an async pipeline on the fast path, a `CancellationToken` passed as state, cancellation kept apart from failure | UniTask and `NOPE_UNITASK` |
| NOPE with VContainer | a service returning `Result<T, E>` and an `IStartable` presenter wired through `LifetimeScope` | VContainer |
| NOPE with MessagePipe | an async request handler returning `UniTask<Result<T, E>>`, a `Match` subscriber, cancellation apart from failure | UniTask, `NOPE_UNITASK`, MessagePipe |
| CSharpFunctionalExtensions interop | `ToNope()` and `ToCfe()` for a migration in steps | CSharpFunctionalExtensions |

## Performance

Measured in CI on GitHub-hosted Linux x64 runners, with every ratio reproduced by a second run ([benchmark page](docs/benchmarks/head-to-head.md)). Unity 7 is pending (#221), Android, iOS and WebGL are not covered (#214), and the [performance guide](Packages/Unity-NOPE/Documentation~/performance.md) has the full tables.

### Allocation

<p align="center">
<a href="docs/benchmarks/head-to-head.md"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/allocations-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/allocations-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/allocations-light-wide.svg">
  <img src="docs/benchmarks/charts/allocations-light.svg" alt="Bytes allocated per purchase, static lambdas, lower is better. Enum error: NOPE 0 B everywhere; CFE 35 B on both Unity 6 players and 0 B on .NET 8 and 9. Struct error without IEquatable: NOPE 0 B everywhere; CFE 376 B on IL2CPP, 445 B on Mono, 102 B on .NET.">
</picture></a><br>
<sub>Unity 6000.0.85f2 IL2CPP and Mono players: heap growth with the collector off; .NET 8.0.34 and 9.0.23: bytes the runtime counted. Runs <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890437495">48890437495</a>. <a href="docs/benchmarks/head-to-head.md">Benchmark page</a> · <a href="docs/benchmarks/charts/README.md#bytes-allocated-per-purchase">numbers as a table</a></sub>
</p>

CFE boxes a struct error that lacks `IEquatable<E>`. A capturing lambda allocates a closure in both libraries; NOPE's [state-passing overloads](Packages/Unity-NOPE/Documentation~/result.md#6-pipelines-that-need-context) remove it in sync code and `Result` async chains ([details](Packages/Unity-NOPE/Documentation~/performance.md#synchronous-pipelines), [allocation baseline](docs/testing/allocation-baseline.md)).

### Async pipelines

<p align="center">
<a href="docs/benchmarks/head-to-head.md#async-the-task-types-floors-2"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/async-mono-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/async-mono-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/async-mono-light-wide.svg">
  <img src="docs/benchmarks/charts/async-mono-light.svg" alt="Async purchase on the Unity 6 Mono player, static lambdas, lower is better. Every step completes at once: NOPE on UniTask 370 ns, hand-written UniTask 214 ns, NOPE on Awaitable 3,461 ns, hand-written Awaitable 1,581 ns, CFE on Task 1,739 ns, hand-written Task 703 ns. Every step suspends: 1,854, 813, 5,248, 2,705, 6,958 and 3,383 ns.">
</picture></a><br>
<sub>Unity 6000.0.85f2 Mono player, Linux x64, AMD EPYC 7763. Runs <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a> and <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890433493">48890433493</a>. <a href="docs/benchmarks/head-to-head.md#async-the-task-types-floors-2">Benchmark page</a> · <a href="docs/benchmarks/charts/README.md#async-purchase-on-the-unity-6000085f2-mono-player">numbers as a table</a></sub>
</p>

Each library runs on its own task type next to a hand-written baseline, the type's floor; much of NOPE's lead is UniTask's lower floor. On `Awaitable`, NOPE is slower than CFE on `Task` when steps complete at once, so use UniTask where speed matters ([details](Packages/Unity-NOPE/Documentation~/performance.md#async-pipelines)).

### Code size

<p align="center">
<a href="docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/code-size-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/code-size-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/code-size-light-wide.svg">
  <img src="docs/benchmarks/charts/code-size-light.svg" alt="What each library adds to an IL2CPP player, lower is better. Minimal stripping: NOPE 3.27 MB, CFE 8.17 MB. High stripping: NOPE 542 KB, CFE 409 KB.">
</picture></a><br>
<sub>Unity 6000.0.85f2, IL2CPP, Release, Faster runtime, Linux x64 (ELF64); bytes of sections over the same player without a library, NOPE with its UniTask backend; 1 MB = 1,000,000 bytes. Runs <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a> and <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48895969474">48895969474</a>. <a href="docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player">Benchmark page</a> · <a href="docs/benchmarks/charts/README.md#what-each-library-adds-to-an-il2cpp-player">numbers as a table</a></sub>
</p>

NOPE is smaller at Minimal (Unity's default) and larger at High ([details](Packages/Unity-NOPE/Documentation~/performance.md#code-size)). <a id="performance-notes"></a>Settings matter more than the library ([performance notes](Packages/Unity-NOPE/Documentation~/performance.md#performance-notes)). With unmanaged type arguments, `Result<T, E>` and `Maybe<T>` compile under [Burst](Packages/Unity-NOPE/Documentation~/performance.md#burst) as data; their operators do not.

## Features overview

<table>
<tr>
<td width="50%" valign="top"><b><code>Result&lt;T, E&gt;</code></b><br>Success or an error of your type, chained with <code>Bind</code>, <code>Map</code>, <code>Ensure</code>, <code>Tap</code>, <code>Match</code>, <code>Combine</code> and more. <a href="Packages/Unity-NOPE/Documentation~/result.md">Guide</a></td>
<td width="50%" valign="top"><b><code>Maybe&lt;T&gt;</code></b><br>A value or none, without <code>null</code>: LINQ, collection helpers, destroyed Unity objects as none, and <code>SerializableMaybe&lt;T&gt;</code> for Inspector fields. <a href="Packages/Unity-NOPE/Documentation~/maybe.md">Guide</a></td>
</tr>
<tr>
<td valign="top"><b>Sync and async</b><br>The same operators on UniTask or Unity 6 <code>Awaitable</code>, in every combination of synchronous and asynchronous steps. <a href="Packages/Unity-NOPE/Documentation~/async.md">Guide</a></td>
<td valign="top"><b>No garbage by design</b><br>Readonly structs and static operators; state-passing overloads carry context without a closure. <a href="Packages/Unity-NOPE/Documentation~/result.md#6-pipelines-that-need-context">Guide</a></td>
</tr>
<tr>
<td valign="top"><b>Unity adapters</b><br><code>UnityWebRequest</code> and <code>JsonUtility</code> failures as results, with one error type. <a href="Packages/Unity-NOPE/Documentation~/unity-adapters.md">Guide</a></td>
<td valign="top"><b>Analyzers</b><br><code>NOPE001</code> warns when a result is dropped. They ship in the package: nothing to install. <a href="#analyzers">Below</a></td>
</tr>
<tr>
<td valign="top"><b>No dependencies</b><br>Installs alone and needs no <code>link.xml</code>; CI runs it in stripped Mono and IL2CPP players. <a href="Packages/Unity-NOPE/Documentation~/getting-started.md#stripped-players">Guide</a></td>
<td valign="top"><b>No hidden behaviour</b><br>No global settings and no thread hops of its own; <code>default(Result&lt;T, E&gt;)</code> is a failure. <a href="Packages/Unity-NOPE/Documentation~/when-cfe-is-better.md#you-rely-on-returning-to-the-main-thread">Details</a></td>
</tr>
<tr>
<td valign="top"><b>R3 adapter</b><br>Optional <code>NOPE.R3</code> assembly for <code>Observable&lt;Result&lt;T, E&gt;&gt;</code> and <code>Maybe&lt;T&gt;</code> streams (0 B per item; compiles only when R3 is installed). <a href="Packages/Unity-NOPE/Documentation~/r3.md">Guide</a></td>
<td valign="top"><b>MemoryPack adapter</b><br>Optional <code>NOPE.MemoryPack</code> assembly with IL2CPP-safe formatters for <code>Result&lt;T, E&gt;</code> and <code>Maybe&lt;T&gt;</code> (compiles only when MemoryPack is installed; 0 B cost otherwise). <a href="Packages/Unity-NOPE/Documentation~/memorypack.md">Guide</a></td>
</tr>
</table>

## NOPE vs CFE at a glance

<a id="when-csharpfunctionalextensions-is-the-better-choice"></a>Where each library is ahead; each topic links to the details.

| | Ahead | In short |
|---|---|---|
| [Sync pipelines](#synchronous-pipelines) | **NOPE** | 2.9× (IL2CPP), 2.5× (Mono), 1.4× (.NET 8) faster |
| [Allocation](#allocation) | **NOPE** | 0 B with `static` lambdas; CFE on Unity 6: 35 B (enum error) to 445 B (struct error without `IEquatable`) |
| [Capturing lambdas](Packages/Unity-NOPE/Documentation~/when-cfe-is-better.md#your-lambdas-capture) | Close | the same closure in both; NOPE 0.83× CFE's time (Mono) |
| [NOPE on UniTask](#async-pipelines) | **NOPE** | 3.8× to 4.7× faster than CFE on `Task` (Unity 6 Mono) |
| [NOPE on `Awaitable`](Packages/Unity-NOPE/Documentation~/when-cfe-is-better.md#you-use-awaitable) | Split | CFE on `Task` 2.0× faster when steps complete at once; NOPE 1.3× faster when they suspend (Unity 6 Mono) |
| [Async on `Task` or `ValueTask`](Packages/Unity-NOPE/Documentation~/when-cfe-is-better.md#your-async-code-is-on-task-or-valuetask) | **CFE** | NOPE needs UniTask or `Awaitable` |
| [IL2CPP size, Minimal](#code-size) | **NOPE** | +3.27 MB against +8.17 MB; Minimal is Unity's default |
| [IL2CPP size, High](Packages/Unity-NOPE/Documentation~/when-cfe-is-better.md#you-strip-with-high) | **CFE** | +409 KB against +542 KB |
| [Analyzers](#analyzers) | **NOPE** | `NOPE001` to `NOPE008` ship in the package; CFE's package has none |
| [Main thread after `await`](Packages/Unity-NOPE/Documentation~/when-cfe-is-better.md#you-rely-on-returning-to-the-main-thread) | **CFE** | can opt in to resume on it; NOPE adds no hop |
| [API breadth](Packages/Unity-NOPE/Documentation~/when-cfe-is-better.md#you-need-more-than-results-and-optional-values) | **CFE** | NOPE has 38 of CFE's 62 method families, no `Entity` or `ValueObject` |
| [One `using`](Packages/Unity-NOPE/Documentation~/when-cfe-is-better.md#you-want-one-using) | **CFE** | NOPE's API is in three namespaces |

[Every measured case where CFE is as good or better](docs/benchmarks/head-to-head.md#where-cfe-is-as-good-or-better) · [Migrating from CFE](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)

## Analyzers

Eight Roslyn analyzers ship in the package and run in every assembly that references `NOPE.Runtime`, on Unity 2022.3 and later. There is nothing to install, and nothing reaches a player build.

| Rule | Default | Reports |
|---|---|---|
| `NOPE001` | Warning | A statement drops a `Result<T, E>`, awaited or not, so a failure would vanish. |
| `NOPE002` | Off | A `catch (Exception)` after an `await`, which also catches cancellation. |
| `NOPE003` | Off | A `Value` or `Error` read that can throw: no check on the path, or the wrong state. |
| `NOPE004` | Off | A lambda that captures, passed to an operator that has a state-passing overload: a closure on every call. |
| `NOPE005` | Off | `Maybe<T>.From` of a `UnityEngine.Object`, which keeps a destroyed object as a value; `FromAlive` makes it `None`. |
| `NOPE006` | Off | An `async` lambda that a NOPE method takes as a synchronous callback (`async void`, or a task inside the returned `Result`). |
| `NOPE007` | Off | `default(Result<T, E>)` or `new Result<T, E>()`: a failure that no code chose. |
| `NOPE008` | Off | `Success(null)`, `Failure(null)` or a constant `null` converted to a `Result`. |

`NOPE003`, `NOPE004` and `NOPE005` come with a code fix: Rider, Visual Studio and VS Code offer to rewrite the code, for example `Map(x => x + bonus)` into `Map(bonus, static (x, bonus) => x + bonus)`.

```csharp
Save(data);       // NOPE001: the failure is lost
_ = Save(data);   // fine: the discard is explicit
```

> [!IMPORTANT]
> If your project turns warnings into errors, an ignored result fails the compile. The [analyzers guide](Packages/Unity-NOPE/Documentation~/analyzers.md) shows how to handle it, lower the rule, or suppress one place.

## Guides

| Guide | What it covers |
|---|---|
| <a id="example-project"></a><a id="migrating-from-csharpfunctionalextensions"></a>[Getting started](Packages/Unity-NOPE/Documentation~/getting-started.md) | Installation in detail, defines, stripped players, the samples, R3 in the same file |
| <a id="resultte-usage"></a><a id="1-creating-a-result"></a><a id="2-combine--combinevalues"></a><a id="3-successif-failureif-of"></a><a id="4-bind-map-maperror-tap-ensure-match-finally"></a><a id="5-printing-and-deconstructing"></a><a id="6-pipelines-that-need-context"></a>[Result\<T, E\>](Packages/Unity-NOPE/Documentation~/result.md) | Creating, combining and chaining results; printing and deconstructing; state-passing overloads |
| <a id="maybet-usage"></a><a id="1-creating-a-maybe"></a><a id="2-key-maybe-methods"></a><a id="3-collection-helpers"></a><a id="4-linq-integration"></a><a id="5-unity-object-liveness-destroyed-objects"></a>[Maybe\<T\>](Packages/Unity-NOPE/Documentation~/maybe.md) | Creating a maybe, its methods, collection helpers, LINQ, Unity object liveness |
| <a id="async-support"></a><a id="nope_unitask-or-nope_awaitable"></a><a id="using-both-defines"></a><a id="sync--async-bridging"></a>[Async](Packages/Unity-NOPE/Documentation~/async.md) | UniTask or `Awaitable`, both defines at once, sync ↔ async bridging, cancellation that stays a cancellation (`CatchPolicy`) |
| <a id="unity-adapters-unitywebrequest-and-jsonutility"></a>[Unity adapters](Packages/Unity-NOPE/Documentation~/unity-adapters.md) | `UnityWebRequest` and `JsonUtility` as results |
| [Analyzers](Packages/Unity-NOPE/Documentation~/analyzers.md) | What `NOPE001` to `NOPE008` report and skip, severity, suppression, code fixes |
| <a id="quick-before--after"></a><a id="without-nope"></a><a id="with-nope"></a><a id="usage-examples"></a>[Examples](Packages/Unity-NOPE/Documentation~/examples.md) | Before and after, and short recipes |
| [Performance](Packages/Unity-NOPE/Documentation~/performance.md) | Every head-to-head number, the settings that matter more than the library, and Burst (types only) |
| [When CFE is the better choice](Packages/Unity-NOPE/Documentation~/when-cfe-is-better.md) | Each case above, with its numbers |
| [Migrating from CFE](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md) | Each CFE method family and what it becomes in NOPE; behaviour differences |
| <a id="api-reference"></a>[All guides and the API at a glance](Packages/Unity-NOPE/Documentation~/README.md) | The index, the feature list and the API reference |

## License

MIT; see [LICENSE](LICENSE). Contributions and pull requests are welcome: see [CONTRIBUTING.md](CONTRIBUTING.md).
