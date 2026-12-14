# NOPE guides

<sub>[← README](../../../README.md) · **English** · [한국어](ko/README.md) · [日本語](ja/README.md) · [中文](zh-CN/README.md)</sub>

The [README](../../../README.md) is the short version. These pages hold the details: every operator with examples, the async backends, the Unity adapters, the analyzers, and the benchmark numbers in full.

| Guide | What it covers |
|---|---|
| [Getting started](getting-started.md) | Installing (OpenUPM, a Git URL, a version tag), the defines `NOPE_UNITASK` and `NOPE_AWAITABLE`, stripped players, nullable reference types, the samples, R3 in the same file |
| [Result\<T, E\>](result.md) | Creating and combining results; `Bind`, `Map`, `Ensure`, `Tap`, `Match`, `Finally` and the rest; printing and deconstructing; state-passing overloads |
| [Maybe\<T\>](maybe.md) | Creating a maybe, its key methods, collection helpers, LINQ, Unity object liveness, Inspector fields (`SerializableMaybe<T>`) |
| [Async](async.md) | UniTask or `Awaitable`, both defines at once, sync ↔ async bridging, cancellation that stays a cancellation (`CatchPolicy`) |
| [Unity adapters](unity-adapters.md) | `UnityWebRequest` and `JsonUtility` as results, with one error type, `NopeError` |
| [R3 adapter](r3.md) | Optional `NOPE.R3` assembly for `Observable<Result<T, E>>` and `Maybe<T>` streams, 0 B per item |
| [MemoryPack adapter](memorypack.md) | Optional `NOPE.MemoryPack` formatters and IL2CPP-safe registration for `Result<T, E>` and `Maybe<T>` |
| [Analyzers](analyzers.md) | `NOPE001` (a dropped result), `NOPE002` (a catch that swallows cancellation), `NOPE003` (a `Value` read without a check), `NOPE004` (a capturing lambda where a state can be passed), `NOPE005` (`Maybe.From` of a `UnityEngine.Object`), `NOPE006` (an async lambda as a synchronous callback), `NOPE007` (a default `Result`) and `NOPE008` (a constant `null` in a `Result`): what they report, severity, suppression, and the code fixes of `NOPE003` to `NOPE005` |
| [Examples](examples.md) | Before and after, and short recipes |
| [Performance](performance.md) | The head-to-head numbers in full, the settings that change them more than the library does, and Burst (types only) |
| [When CSharpFunctionalExtensions is the better choice](when-cfe-is-better.md) | Every case where CFE is as good or better, with its numbers |
| [Migrating from CSharpFunctionalExtensions](migrating-from-csharpfunctionalextensions.md) | Each CFE method family and what it becomes in NOPE, and the behaviour that changes |

## Motivation & Identity

**NOPE** aims to eliminate **silent `null` checks** and **hidden exceptions** from your code. Instead, we use:
- **Result\<T,E\>**  for **explicit success/failure**.
- **Maybe\<T\>**  for optional values, similar to “nullable but without null pointer.”

Thus you can chain safe transformations (`Map`, `Bind`, `Tap`), or handle outcomes (`Match`, `Finally`) in a **clean, functional style**.

**Goal**: Make complex code more **readable**, safer, and explicit about error handling.  
**Philosophy**: No hidden exceptions or `null` surprises. Return “**Failure**” or “**None**” states explicitly, with or without user-defined error types.

## Features Overview

- **Result<T,E>**
    - chainable methods: `Map`, `Bind`, `Tap`, `TapError`, `Ensure`, `EnsureWith`, `Check`, `MapError`, `Match`, `Finally`
    - combine multiple results with `Combine`(no value) or `CombineValues`(with new tuple/array)

- **Maybe<T>**
    - “optional” type, no `null` needed
    - `Map`, `Bind`, `Tap`, `Match`, `Where`, `Execute` and more
    - LINQ integration (`Select`, `SelectMany`, `Where`)

- **Sync ↔ Async bridging**
    - For every method (`Bind`, `Map`, etc.), we have:
        - sync→sync, sync→async, async→sync, async→async
    - Works with **UniTask** (if `NOPE_UNITASK`) or **Awaitable** (if `NOPE_AWAITABLE`)
    - So you can seamlessly mix synchronous and asynchronous steps in a single chain.

- **Collection Utilities**
    - For `Maybe<T>`: `TryFind`, `TryFirst`, `TryLast`, `Choose`, etc.

## API Reference

**Result\<T,E\>**
- **Combine** / **CombineValues**
- **SuccessIf**, **FailureIf**, **Of**
- **Bind**, **Map**, **MapError**, **Tap**, **TapError**, **Ensure**, **EnsureWith**, **Check**, **Match**, **Finally**, **Or**, **OrElse**, **GetValueOrDefault**
- With a state: **Map**, **Bind**, **Tap**, **Ensure**, **EnsureWith**, **Match**, **MapError**, **OrElse**, **Finally**, **TapError**, **Check** ([Pipelines that need context](result.md#6-pipelines-that-need-context)). Since 1.8.0, **Map**, **Bind**, **Tap**, **Ensure** and **Match** take a state in async pipelines too, and since 1.9.0 **OrElse**, **TapError** and **Check** take one with a callback that returns a task.
- **BindSafe**, **MapSafe**, **TapSafe**. With `CatchPolicy.PropagateCancellation`, these and **Of** let a cancellation leave instead of turning it into a failure ([Cancellation: failure or cancellation](async.md#cancellation-failure-or-cancellation)).
- Overloads for sync→async bridging.

**Maybe\<T\>**
- **Map**, **Bind**, **Tap**, **Match**, **Finally**
- **Where**, **TryGetValue**, **FromAlive**, **Execute**, **Or**, **OrElse**, **ToResult**, **ToResultWith**, **GetValueOrThrow**, etc. (plus opt-in Unity liveness extensions **WhereAlive** and **TryGetAlive** in `NOPE.Runtime.UnityKit`).
- With a state: **Map**, **Bind**, **Tap**, **Where**, **Match**, **ToResultWith** ([Pipelines that need context](result.md#6-pipelines-that-need-context)). Since 1.9.0, **Map**, **Bind**, **Tap** and **Match** take one with a callback that returns a task too.
- **TryFind**, **TryFirst**, **TryLast**, **Choose** from collections.
- **SerializableMaybe\<T\>** (`NOPE.Runtime.UnityKit`): an optional Inspector field, a toggle and the value; **ToMaybe** reads it ([Inspector fields](maybe.md#6-inspector-fields-serializablemaybet)).
- LINQ operators: **Select**, **SelectMany**, **Where**.

**Unity adapters** (`NOPE.Runtime.UnityKit`)
- **NopeWebRequest**: **GetTextUniTask** / **GetBytesUniTask** / **SendUniTask**, the **Awaitable** twins, **ToResult**.
- **NopeJson**: **FromJson**, **FromJsonOverwrite**. Error type **NopeError** / **NopeErrorKind**.

**R3 adapter** (`NOPE.R3`, optional when `com.cysharp.r3` >= 1.0.4 is installed — 21 methods)
- **ResultObservableExtensions**: **WhereSuccess**, **WhereFailure**, **SelectSuccess**, **SelectFailure**, **BindSuccess**, **BindAwait**, **DoSuccess**, **DoFailure**, **EnsureSuccess**, **SubscribeResult**, **ToResultObservable** (synchronous transform, side-effect, subscribe, and conversion operators also have `TState` state-passing overloads).
- **MaybeObservableExtensions**: **WhereHasValue**.
- **R3ResultExtensions**: **ToNopeResult**.

**MemoryPack adapter** (`NOPE.MemoryPack`, optional when `com.cysharp.memorypack` is installed)
- **NopeMemoryPack**: **RegisterResult\<T, TError\>**, **RegisterMaybe\<T\>** (explicit IL2CPP-safe registration).

> For the complete list, see the `.cs` files in `NOPE.Runtime.Core.Result` / `NOPE.Runtime.Core.Maybe` / `NOPE.Runtime.UnityKit`.
