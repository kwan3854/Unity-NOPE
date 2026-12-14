# 4. Ecosystem coexistence: UniTask, R3, VContainer, MessagePipe

Verified against the sources of UniTask 2.5.10, R3 1.3.1 (`a8d5fb3`), MessagePipe 1.8.2 (`47f036c`) and
VContainer 1.19.0 (`c99e50a`). Collision claims were reproduced with small compile-only projects.

A library in this ecosystem has two jobs: stay out of the way when it is imported next to the others, and add
something where the types meet. This document covers both.

## 4.1 Name collisions

### E-1. `Unit` and `Result` collide with R3

**Mechanism.** NOPE defines `NOPE.Runtime.Core.Unit` and a non-generic `NOPE.Runtime.Core.Result.Result` (an empty
`readonly partial struct` that hosts the static factories). R3 defines `R3.Unit` and `R3.Result` (a struct that
reports how an observable completed). A file that imports both libraries cannot use either simple name.

**Evidence** (C# 9, `using R3;` plus the three NOPE namespaces):

| Code | Result |
|---|---|
| `Result<int, string> r = 1;` | compiles: the generic `Result<T, E>` has no rival |
| `Result<Unit, string> r = ...;` | CS0104: `Unit` is ambiguous between `NOPE.Runtime.Core.Unit` and `R3.Unit` |
| `Result.Of(...)`, `Result.SuccessIf(...)`, `Result.Combine(...)` | CS0104: `Result` is ambiguous between `NOPE.Runtime.Core.Result.Result` and `R3.Result` |
| `maybe.Select(...)`, `maybe.Where(...)` next to R3's `Select`/`Where` | compiles: different receiver types |

The same applies to any other library with a `Unit` (UniRx, System.Reactive, MediatR, LanguageExt).

Two names collide, and they are not equally painful. `Unit` appears in type positions. `Result.` is the entry
point of every factory call, so a file that uses R3 and builds results will hit it constantly.

**Fix.**

- *1.x, non-breaking:* document the alias. A using alias wins over namespace imports, so one line per file is
  enough:

  ```csharp
  using Result = NOPE.Runtime.Core.Result.Result;
  using Unit = NOPE.Runtime.Core.Unit;
  ```

  Add a compile-only smoke test that imports NOPE with R3, UniTask, VContainer and MessagePipe and exercises the
  public surface, so that a future name does not add a new collision unnoticed (#109).
  Done in #109: [`dotnet/tests/NOPE.Coexistence`](../../dotnet/tests/NOPE.Coexistence/README.md), on .NET and in
  Unity, with the collisions of this table and of E-2 pinned as the errors they give.
- *2.0:* renaming does not remove the problem; a `using NOPE; using R3;` file still has two `Result`s. What can
  change is how often users must *name* the colliding types. Options are in #111: make `Result` a
  `static class` (it has no instances worth having), and add factories that do not require naming `Unit`.

**Breaking?** The 1.x part is documentation and a test.

### E-2. A namespace named like its type

**Mechanism.** `NOPE.Runtime.Core.Result` is a namespace and contains the types `Result` and `Result<T, E>`.
`NOPE.Runtime.Core.Maybe` does the same for `Maybe<T>`. C# looks names up in enclosing namespaces before it
looks at using directives, so a namespace segment called `Result` hides the type.

**Evidence.**

| Where the code lives | `Result.Of(...)` |
|---|---|
| `namespace MyGame.Combat` | compiles |
| `namespace MyGame.Result` or any namespace under it | CS0234: binds to the *namespace* `MyGame.Result` |
| a namespace under `NOPE.Runtime.Core` other than `Result` itself, such as `NOPE.Runtime.Core.Maybe` | CS0234: binds to the namespace `NOPE.Runtime.Core.Result` |

Feature folders named `Result` or `Maybe` are plausible in a project that adopted the pattern. Integration code
placed under `NOPE.Runtime.Core.*` would hit the second case.

**Fix.** Only a namespace change removes it: one namespace `NOPE` that contains the types. This is breaking for
every file that uses the library (the `using` lines change) and is proposed for 2.0 with type-forwarding-style
migration help: #111.

### E-3. Extension method names

NOPE's verbs (`Map`, `Bind`, `Tap`, `Ensure`, `Match`, `MapError`, `Or`, `OrElse`, `Finally`, `Combine`,
`Choose`, `TryFind`, `TryFirst`, `TryLast`) do not exist in R3, UniTask, VContainer or MessagePipe.
`Select`/`Where`/`SelectMany` on `Maybe<T>` share names with LINQ and R3 but never the receiver type.

Rule for future API: an extension method whose receiver is a foreign type (`Observable<T>`, `UniTask<T>`,
`IObjectResolver`, `ISubscriber<T>`) must not reuse a name that library defines on the same receiver. For R3 that
excludes `Select`, `Where`, `Do`, `Catch`, `Cast`, `OfType`, `Materialize`, `WhereNotNull`, `Subscribe` and the
rest of its operator list.

## 4.2 What each integration should offer

The test for an integration is whether it removes code users would otherwise write at every call site. A helper
that saves one obvious line does not justify an assembly, a define and a test matrix.

### E-4. UniTask (already in the core)

UniTask is the async backend, so the integration is the 121 overloads. Two additions are worth making, both about
cancellation ([A-7](02-async-architecture.md#a-7-cancellation-becomes-a-failure-value)):

- The opt-in `CatchPolicy.PropagateCancellation` for `Result.Of` and the `*Safe` methods (#106).
- A bridge from UniTask's own cancellation-as-value API. `SuppressCancellationThrow()` returns
  `UniTask<(bool IsCanceled, T Result)>`; `ToMaybe()` on that tuple task gives `UniTask<Maybe<T>>`, which reads as
  "a value, unless canceled". Same issue.

Not proposed: wrappers around `UniTask.WhenAll`/`WhenAny`. `Result.Combine` already covers the common case, and
the rest is a one-line `Map` over the tuple.

### E-5. R3

This is the integration with the most substance, because `Observable<Result<T, E>>` and `Observable<Maybe<T>>`
are natural stream types and working with them through `Select(r => r.Map(...))` is noisy.

| Group | API (receiver → return) | Notes |
|---|---|---|
| Split | `WhereSuccess()`: `Observable<Result<T, E>>` → `Observable<T>` | |
| | `WhereFailure()`: `Observable<Result<T, E>>` → `Observable<E>` | |
| | `WhereHasValue()`: `Observable<Maybe<T>>` → `Observable<T>` | `Choose` is the NOPE name for the same operation on `IEnumerable<Maybe<T>>`; offer both names or pick one in review |
| Lift | `SelectSuccess`, `SelectFailure`, `BindSuccess`, `BindAwait`, `DoSuccess`, `DoFailure`, `EnsureSuccess` on `Observable<Result<T, TError>>` | Shipped with R3-idiomatic `*Success`/`*Failure` verbs (each synchronous operator also has a `TState` overload; `BindAwait` wraps R3's `SelectAwait` with `cancelOnCompleted = false` default). Reusing `ResultExtensions`'s `Map`/`Bind`/`Tap`/`TapError`/`MapError`/`Ensure` names pulls `NOPE.Runtime`'s `UniTask` overloads into overload resolution and triggers `CS0012` in any user `.asmdef` that references `NOPE.Runtime` and `NOPE.R3` without referencing `UniTask` (#88). |
| Consume | `SubscribeResult(onSuccess, onFailure)` on `Observable<Result<T, E>>` | Plus the `TState` form, following R3's `Subscribe<T, TState>(state, ...)` parameter order. Named `SubscribeResult` (not `Subscribe`) per [E-3](#e-3-extension-method-names): naming it `Subscribe` collides with `R3.ObservableSubscribeExtensions.Subscribe<T>(Observable<T>, Action<T>, Action<R3.Result>)` (`CS0121` on two-lambda calls like `results.Subscribe(x => ..., e => ...)`). |
| Convert | `ToNopeResult`: `R3.Result` → `Result<Unit, Exception>`; `Observable<T>.ToResultObservable(Func<Exception, TError>)` (plus `TState`) | Turns `OnErrorResume` into failure values |

Constraints:

- Implement operators as R3 operator classes or with R3's `TState` overloads, so that subscribing allocates what
  an R3 operator allocates and each item allocates nothing.
- R3 awaits with `ValueTask` (`SelectAwait`, `SubscribeAwait`). The integration does not add UniTask-flavored
  variants of those.
- The assembly uses `overrideReferences: false` (auto-referencing `R3.dll` and its transitive DLLs) with
  `noEngineReferences: true` and `versionDefines` floor `1.0.4`
  ([K-3](03-packaging-and-assemblies.md#k-3-integration-assemblies)).

**Issue:** #88.

### E-6. MessagePipe

`Result<T, E>` already works as a message or response type because MessagePipe is generic:
`IRequestHandler<TRequest, Result<TResponse, E>>` and `IAsyncRequestHandler<...>` (which returns
`UniTask<TResponse>` in the Unity build) need nothing from NOPE.

Candidates:

| API | Value |
|---|---|
| `ISubscriber<Result<T, E>>.Subscribe(onSuccess, onFailure)` | Small. Saves a `Match` inside the handler. |
| An `AsyncRequestHandlerFilter` that converts exceptions to failures | Awkward: the filter is constructed by the container and needs a `Func<Exception, E>` from somewhere. A per-project filter of ten lines does this better than a generic one. |

**Recommendation.** Do not ship an assembly yet. Ship a sample that shows a request handler returning
`UniTask<Result<T, E>>` and a subscriber using `Match`. Revisit when users ask for a specific helper.
#88 takes the same decision (samples only); the two candidates are recorded in the audit's comment there.

### E-7. VContainer

The only overlap is "resolve something that may not be registered". VContainer already has
`TryResolve<T>(out T)` and `ResolveOrDefault<T>()`. A `ResolveOrNone<T>()` returning `Maybe<T>` would save one
line. Container misconfiguration is a programming error, and exceptions are the right tool for it.

**Recommendation.** No integration assembly. Keep VContainer in the sample, where it shows how use cases that
return `Result` are registered and injected (#108).

### E-8. MemoryPack

MemoryPack (`com.cysharp.memorypack` + `MemoryPack` NuGet) cannot read `Result<T, E>` or `Maybe<T>` directly
when either type argument holds a reference, because `NOPE.Runtime` cannot carry `[MemoryPackable]` without
taking a dependency. An optional assembly `NOPE.MemoryPack` (`Integrations/MemoryPack/NOPE.MemoryPack.asmdef`,
gated by `versionDefines` on `com.cysharp.memorypack >= 1.21.0` and `defineConstraints`) ships internal
formatters behind a 2-method public API: `NopeMemoryPack.RegisterResult<T, TError>()` and `RegisterMaybe<T>()`.

- **Registration.** Explicit static registration only (element formatter + `ArrayFormatter` + `ListFormatter`),
  with zero reflection, `MakeGenericType`, `[Preserve]`, or `[RuntimeInitializeOnLoadMethod]`. No JIT-only
  `RegisterGenericType` helper is shipped so missing registrations fail consistently in Editor and IL2CPP.
- **Wire format.** Reference-containing instantiations use a 1-byte tag (`0` = failure/`None`, `1` =
  success/`Some`) plus payload (1 B for `Maybe<T>.None`; `default(Result<T, TError>)` is a failure; invalid tag
  bytes and `Maybe` tag `1` with `null` throw `MemoryPackSerializationException`). Unmanaged instantiations
  follow MemoryPack's `NullableFormatter<T>` (`DangerousWriteUnmanaged`/`DangerousReadUnmanaged`), because
  MemoryPack's top-level serializer, array writers, and source generator bypass formatters for every unmanaged
  struct. Direct reference-containing `[MemoryPackable]` fields require `[MemoryPackAllowSerialize]`.
- **StructLayout & floor.** `Result<T, E>` and `Maybe<T>` keep their existing sequential layout (no `StructLayout`
  change); `MemoryPackLayoutProbeTests` and committed .NET golden `.bytes` files verify identical sizes and
  offsets on 64-bit .NET, Unity Mono, and Unity IL2CPP. The version floor is `1.21.0`: `1.21.0` is the oldest
  version NOPE tests (`NOPE.MemoryPack.Floor`); versions before `1.20.0` are the source package with asmdef
  `MemoryPack`.

## 4.3 Summary

| Library | Collisions | Integration | Target |
|---|---|---|---|
| UniTask | none | In the core. Add cancellation opt-in and `SuppressCancellationThrow` bridge. | 1.5 / 1.6 |
| R3 | `Unit`, `Result` (alias; smoke test) | `NOPE.R3` assembly: split, lift, consume, convert | 1.6 |
| MemoryPack | none | `NOPE.MemoryPack` assembly: explicit IL2CPP-safe formatters (`RegisterResult`, `RegisterMaybe`) | 1.8 |
| MessagePipe | none | Sample only; assembly when a concrete helper is requested | 1.6 (sample) |
| VContainer | none | Sample only | 1.6 (sample) |
