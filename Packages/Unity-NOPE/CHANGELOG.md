# Changelog

All notable changes to `com.kwanjoong.nope` are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).
Section headings: Breaking, Added, Changed, Deprecated, Removed, Fixed, Performance, Security.

Entries up to 1.4.1 were reconstructed from GitHub release notes and commit history.

## [Unreleased]
### Added
- `Result<T, E>`, `Maybe<T>` and `Unit` print what they hold. `ToString()` returns `Success(42)` / `Failure(not enough gold)`, `Some(42)` / `None` and `()`, so `Debug.Log(result)`, string interpolation and test output show the state and the payload instead of a type name. `default(Result<int, string>)` prints `Failure(null)`: `default` is a failure. A null payload prints as `null`; an `IFormattable` payload (numbers, dates, enums) prints in the invariant culture, so `Success(1.5)` reads the same on every machine; strings print without quotes. Only the payload of the current state is printed, and an exception of its own `ToString()` passes through. `[DebuggerDisplay]` shows the same text in the debugger. `ToString()` allocates the text, and a box for a value-type payload; nothing else allocates more. With IL2CPP, every closed `Result` or `Maybe` type in a build keeps its `ToString()` whether anything calls it or not, because it overrides a virtual method: about 250 bytes of code per type at *High* managed stripping (Unity 6000.0.85f2, macOS arm64; `[DebuggerDisplay]` is removed at that level and costs nothing) (#90).
- `Deconstruct` for `Result<T, E>` and `Maybe<T>`, as extension methods in each type's namespace: `ResultExtensions.Deconstruct(this Result<T, E>, out bool isSuccess, out T value, out E error)` (`using NOPE.Runtime.Core.Result;`) and `MaybeExtensions.Deconstruct(this Maybe<T>, out bool hasValue, out T value)` (`using NOPE.Runtime.Core.Maybe;`): `var (ok, value, error) = result;` and positional patterns such as `case (true, var config, _):` or `maybe is (true, var player)`, at C# 9 (Unity 2022.3). They never throw; the absent side is `default`; they allocate nothing. One shape per type: CSharpFunctionalExtensions' `(isSuccess, isFailure, …)` shapes are not offered, because `isFailure` is always `!isSuccess`, and a second method with the same number of elements would make every deconstruction ambiguous (#90).
- `TapError`, `Check`, `EnsureWith` and `GetValueOrDefault` on `Result<T, E>`, in `NOPE.Runtime.Core.Result`: the operators a migration from CSharpFunctionalExtensions misses first. `TapError(Action<E>)` runs an action on a failure, with the error, and returns the receiver: the mirror of `Tap`. `Check(Func<T, Result<K, E>>)` runs a step on a success and keeps the original value; when the step fails, its error becomes the result. `EnsureWith(predicate, Func<T, E> errorFactory)` is `Ensure` with an error built from the value, and the factory runs only when the predicate fails. It has its own name rather than being an `Ensure` overload, so `Ensure(predicate, null)`, `Ensure(predicate, default)` and an error type that is itself a delegate keep binding to `Ensure`, unchanged. `GetValueOrDefault(defaultValue = default)` returns the value of a success, or the default. `TapError` and `Check` have the three asynchronous shapes of the other chain operators, per backend: a `Result` with an async callback, and a task with a sync or an async callback. `EnsureWith` has the shape with a task receiver and synchronous callbacks. `GetValueOrDefault` is synchronous only: `await` the task first. On Unity's Mono and IL2CPP, the three overloads with a `UniTask` receiver and a synchronous callback take the fast path of #82 when the receiver has already succeeded. With completed inputs and a callback that captures nothing, none of the 18 new methods allocates: 0 B per call on .NET 8 and .NET 9, and nothing on Unity's Mono and IL2CPP, where the allocation suite asserts it in CI. Not added, with the replacement:
  - CSharpFunctionalExtensions' `TapError(Action)`: write `TapError(_ => …)`.
  - The `Maybe` helpers `TapNoValue`, `Flatten`, `ToList` and `AsNullable`: `ExecuteNoValue`, `Bind(m => m)`, and the one-line recipes in the migration table (`docs/design/positioning.md`, section 9.1).
  - An error factory for `Maybe`'s `ToResult`: left to #81, which adds it with the state-passing overloads. `SuccessIf` and `FailureIf` get none, as in CSharpFunctionalExtensions 3.7.0.

  Code size, in an IL2CPP build that never calls them (Unity 6000.0.85f2, macOS arm64): +62,248 B of sections (+36,660 B of code) at the default stripping level (Minimal) with the UniTask backend, 3.06 % of the reference scenario there (NOPE's part of the positioning harness's scenarios, `docs/design/positioning.md` section 4.6) with #90 (2,031,145 B), +106,624 B with both backends, and none at High stripping, which removes them. Unity 7 was not measured (#91).
- **Your own `TapError`, `Check`, `EnsureWith` or `GetValueOrDefault` extension on `Result<T, E>` can stop compiling, and in three layouts it stops being called without an error or a warning.** The compiler calls the one it finds first: it searches from the call outward, and at each level it looks at the namespace's own types before that block's `using`s; the first level with a method of that name that fits the call decides.
  - Your helper is still called when it is declared in the namespace of the call, in an enclosing namespace, in the global namespace, or in a namespace imported inside the call's `namespace` block, while `using NOPE.Runtime.Core.Result;` is at the top of the file.
  - The call is CS0121 ("The call is ambiguous") when your helper has NOPE's parameters and its namespace is imported at the same level as `NOPE.Runtime.Core.Result` (also with `using static`).
  - NOPE's method is called instead of yours, silently, in three layouts. First, `using NOPE.Runtime.Core.Result;` inside the call's `namespace` block (StyleCop's SA1200 layout) is searched before an enclosing namespace, the global namespace and the file's own `using`s, so it wins over a helper declared or imported there; a `using` after a file-scoped `namespace Game;` declaration (C# 10 and later) is the same. Second, at the same level, NOPE's method wins over a helper that fits the call only through the default value of an optional parameter or through a `params` array, because NOPE's takes the arguments as written (`GetValueOrDefault()` is CS0121 when both need a default value). Third, at the same level, NOPE's method wins over a helper that takes the result as `this in Result<T, E>`, because for an argument passed without `in` the compiler prefers a parameter passed by value; that holds for every call, `GetValueOrDefault()` included.
  If your helper does something CSharpFunctionalExtensions' operator does not, such as logging, check for these three layouts. Rename the helper, call it as a static method (`MyHelpers.TapError(result, …)`), or delete it in favour of NOPE's. No call of NOPE's existing API binds differently, and no existing signature changed (#91).
- `Unit` is a `readonly struct` that implements `IEquatable<Unit>`, and has the operators `==` and `!=`: every `Unit` equals every other, so `Unit.Value == default` is `true`. It overrides `Equals(object)`, which answers as before (`true` for a boxed `Unit`, `false` for anything else), and `GetHashCode()` (see Changed). `IEquatable<Unit>.Equals` is implemented explicitly, unlike the sketch in #102: a public `Equals(Unit)` would make `unit.Equals(default)` bind to it and return `true` where 1.6.0 returns `false`, so every call that compiled against 1.6.0 binds and answers as before. New code compiles: `unit == null`, which is always `false` (the compiler warns with CS8073 only at warning level 5 or higher; Unity compiles at level 4 unless a `csc.rsp` raises it, so there is no warning), and generic code constrained to `IEquatable<T>`, which accepts `Unit` now; where an overload without that constraint took a `Unit` before, the compiler may now choose the constrained one, and both say that two `Unit`s are equal. `Unit` still has no instance field, so its size (1 byte), its layout and the way it is passed do not change, and neither does the size of a `Result` or `Maybe` that holds one. #102 left `ToString()` as it was; #90 changes it (see Changed).
- State-passing overloads, so that a pipeline that needs context allocates nothing: `Map`, `Bind`, `Tap`, `Ensure`, `EnsureWith`, `Match`, `MapError`, `OrElse`, `Finally`, `TapError` and `Check` on `Result<T, E>`, and `Map`, `Bind`, `Tap`, `Where` and `Match` on `Maybe<T>`, each get one more synchronous overload that takes a `TState state` before the callbacks and passes it to them as their last argument: `.Ensure(player, static (item, p) => item.Price <= p.Gold, GameError.InsufficientGold)`. A lambda that reads a local or a parameter allocates a closure and a delegate on every call: the purchase pipeline of the README allocates 224 B per call on .NET 9 and 486 B on Unity 6 and Unity 7 IL2CPP, as much as with CSharpFunctionalExtensions. With the state and `static` lambdas it allocates 0 B and runs in 10.6 ns instead of 26.5 ns on .NET 9. A `ValueTuple` carries several values without allocating. Each overload behaves as the method without a state called with `x => f(x, state)`: the same callbacks run on the same path, as often, and an exception passes through unchanged; `Ensure(state, predicate, error)` keeps the error as a value. `TState` is the last type parameter. `Maybe`'s `ToResult` gets its error factory as `ToResultWith(state, Func<TState, E> errorFactory)`, which runs the factory only for `None`; it has its own name for the reason `EnsureWith` has. Coming from CSharpFunctionalExtensions' `TContext` overloads, move the context argument in front of the callbacks. Every new overload has one parameter more than every other overload of its name, so no call of NOPE's existing API binds differently, with either backend or both; 102 calls with both backends defined and the overload pins check it. Your own extension that takes a state the same way (your own `Map(state, selector)` on `Result`, say), or your own `ToResultWith` on `Maybe<T>`, had no NOPE method to compete with until now; it now competes with NOPE's as a helper named `TapError` does (above): it is still called where the compiler finds it first, the call is CS0121 when both are imported at the same level, and in the same three layouts NOPE's method is called instead of yours without an error or a warning. The allocation suite asserts 0 B for each of the 17 on .NET, Mono and IL2CPP.
  - **Synchronous only.** There are no state overloads on a `UniTask` or `Awaitable` receiver (planned in #212), nor with an asynchronous callback (#105). A callback that returns a task, with `async` or without, still compiles against the synchronous overload: `Map(state, …)` returns a `Result` of the task, `Match`, `MapError`, `Finally` and `ToResultWith` return the task or a `Result` that holds it, and `Tap` and `TapError` run an `async` lambda as `async void`, which nobody awaits, and drop the task that a lambda without `async` returns, without a warning.

  Code size, in an IL2CPP build that never calls them (Unity 6000.0.85f2, macOS arm64, UniTask backend): +23,568 B of sections (+13,296 B of code) at the default stripping level (Minimal) in the reference scenario, 1.13 % of it with #91 (2,093,393 B), and none at High stripping, which removes them. 1.7.0 so far adds +116,732 B to the reference scenario, 5.84 % of v1.6.0's. A build that references NOPE and calls nothing grows by +23,544 B of sections (+13,296 B of code) with #81; against v1.6.0, 1.7.0 so far adds +110,448 B of sections (9.90 %) and +77,368 B of code (11.62 %) to it. Unity 7 was not measured (#81).

### Changed
- **The text of `ToString()` changed** for `Result<T, E>`, `Maybe<T>` and `Unit` (see Added). Until 1.6.0 they printed their type name: `Result` and `Maybe` in another format on CoreCLR (Unity 7) than on Mono and IL2CPP, `Unit` as `NOPE.Runtime.Core.Unit` everywhere. Code that compares that text, or parses logs for it, must change. `ToString()` of a `Result` or `Maybe` now calls the payload's `ToString()`, so it throws what that throws (#90).
- `Unit.GetHashCode()` returns `0`, and so do `Result<Unit, E>.Success(Unit.Value).GetHashCode()` and `Maybe<Unit>.From(Unit.Value).GetHashCode()`. Before, it was `ValueType.GetHashCode()`, a non-zero number that differed between runtimes and between runs, so nothing could rely on it. Equality does not change (#102).
- Internal: the `NOPE_UNITASK` and `NOPE_AWAITABLE` blocks of the runtime sources are generated sources now. A tool in the repository writes both backends' async overloads from one template per file, and CI fails when a block differs from its template; Unity never runs the tool. The only change in the package's files is in comments: each generated `#if` line names its template, and 22 `#endif` lines lose theirs. The compiled runtime is byte-for-byte the same as before in the 15 define combinations checked, so the public API, behaviour, timings and code size do not change (#101).

### Performance
- The core hot path reads `Result<T, E>` and `Maybe<T>` directly. The package's own combinators check `IsSuccess` and then read the value and error fields directly, and build their results with one internal constructor. They no longer go through the checked `Value` / `Error` getters, the `Success` / `Failure` factories or the implicit conversions. `Value` and `Error` of `Result<T, E>` and `Value` of `Maybe<T>` throw through a helper that is never inlined, so the getters themselves are small enough to inline. Stack traces change with it: the exception of these getters now has `ThrowHelper` as its top frame and as its `TargetSite` instead of the getter, and on Mono, on CoreCLR and in IL2CPP's native stack traces the frames of the inlined members and combinators no longer appear (an exception thrown in a `Map` callback shows the callback, then the method that called `Map`). The getters and the factories, conversions and state properties are marked `AggressiveInlining`. So are the small synchronous combinators: `Map`, `Bind`, `Tap`, `Ensure`, `Match` and `MapError` of `Result<T, E>`, and `Map`, `Where` and `GetValueOrDefault` of `Maybe<T>`. Mono and IL2CPP with the *Release* C++ compiler configuration now inline them into the caller; IL2CPP *Master* already did, and its timings are unchanged. On CoreCLR, RyuJIT already inlined these members in fully optimized code, and timings stay at those of 1.6.0, also for a `Result` whose value is a 48-byte struct. The cost is code size: compared with 1.6.0, the code an IL2CPP build generates where these combinators are called grows by about 30 bytes per call with *Release* and shrinks by about 8 bytes per call with *Master* (measured over 448 calls). A build that references the package also grows where nothing calls it: at *Minimal* managed stripping, IL2CPP keeps a fully shared body of every generic method, and these bodies add 12,716 bytes to a build without `NOPE_UNITASK` and 8,140 bytes to one with it (Unity 6000.0.85f2, macOS arm64); *High* stripping removes them. Exception types and messages are unchanged, and so are results, the order in which callbacks run, equality and hash codes. `MapSafe` and `BindSafe` read the fields and build their results the same way since #99 (#98).
- **The in-memory layout of `Result<T, E>` changed.** Its fields are now in the order value, success flag, error (before: value, error, flag): the flag is still the backing field of the auto-property `IsSuccess`, now declared between the two. On Mono and IL2CPP, which lay a struct out in declaration order, the flag now fills the padding after a small value. `Result<int, string>`, `Result<bool, string>` and `Result<Unit, string>` take 16 bytes instead of 24, and `Result<byte, int>` takes 8 bytes instead of 12. No `Result` gets bigger. On CoreCLR, a `Result` that holds a reference was already laid out automatically and keeps its size; one without references, such as `Result<byte, int>`, shrinks there too. Only code that depends on the bytes of a `Result` can notice: `UnsafeUtility.SizeOf` / `As`, `Unsafe.SizeOf` / `As`, `MemoryMarshal`, raw copies into native memory, or code that relies on the order of the fields. The field names are unchanged (`_value`, `<IsSuccess>k__BackingField`, `_error`), so a serializer that stores fields by name, such as Odin with private fields, still reads data stored with 1.6.0. Neither struct is `[Serializable]`, so Unity serialization and `JsonUtility` are not affected. `Maybe<T>` keeps its layout (#98).
- `Result.CombineValues(params Result<T, E>[])` no longer uses LINQ: one pass over the array finds the first failure, a second copies the values into the result array. With six results and a failure every 61st call, a call allocates 139.3 B on CoreCLR instead of 182.7 B: what is left is the `params` array and the result array, which the signature requires. An empty array returns `Array.Empty<T>()`, as before on CoreCLR and Mono; on IL2CPP it no longer allocates a new empty array on every call. The first failure in argument order still wins, the values keep their order, and a `null` array still throws `NullReferenceException`. The runtime no longer uses `System.Linq` anywhere, and CI keeps it out (#100).
- `MapSafe` and `BindSafe` no longer allocate a closure and a delegate on every call, and their asynchronous overloads no longer run the callback in an `async` lambda inside `Result.Of`: each overload has its own `try`/`catch`, with one `await` where it needs one, and reads the fields of the result and builds its own result directly, as the other combinators do since #98. On CoreCLR a call of a synchronous overload, or of a UniTask overload whose receiver is a value or a completed task and whose callback's task is complete, allocates nothing instead of 104 B on success and 40 B on failure. With a pending UniTask receiver the call's own allocation also drops from 104 B to 0 B once UniTask's pool of state machine runners is warm, as for `Map` and `Bind`. The `Awaitable` overloads lose the closure, the delegate and `Result.Of` in the same way. An overload whose callback returns an `Awaitable` still awaits it in one nested `async` method, so the handler runs on the kind of thread (main or background) that called the callback, as before. With a `Result` receiver, or an `Awaitable<Result>` receiver that has already completed, that is the kind of thread that started the call. With a pending `Awaitable<Result>` receiver it is the kind of thread on which the receiver resumed the call, which can be the other kind: an `AwaitableCompletionSource` completed on a worker thread resumes it there. Unity pools that method's `Awaitable`, so with completed inputs it allocates nothing there; the pending paths of these four overloads are not measured. The exceptions caught, the handler called and the instance it receives stay as they were, including the new `OperationCanceledException` that the UniTask flavor hands over when a callback cancels without suspending (X7, #78). Only the stack trace of a caught exception changes: the frames of the lambda and of `Result.Of` are gone. In their place, a callback that returns an `Awaitable` shows one frame of the private `AwaitWhereStarted`, and in the UniTask flavor a failure before anything is pending shows the private `FailedBeforeSuspension`, where it passes through `UniTask.FromException` (#99).
- Comparing two `Result<Unit, E>` or `Maybe<Unit>` values no longer boxes. `EqualityComparer<Unit>.Default`, which their `Equals`, `==` and `!=` use, is now the generic comparer of an `IEquatable<T>` type instead of `ObjectEqualityComparer<Unit>`, on CoreCLR, Mono and IL2CPP. On CoreCLR these calls allocate 0 B instead of 48 B (two boxes) when both hold a value, and `GetHashCode` of a `Unit`, of a `Result<Unit, E>` success and of a `Maybe<Unit>` with a value 0 B instead of 24 B; on Mono and IL2CPP they allocate nothing either, where 1.6.0 boxed on every call (#102).
- On Unity's Mono and IL2CPP, the UniTask overloads whose receiver is a `UniTask<Result<T, E>>` or a `UniTask<Maybe<T>>` no longer run a state machine when the receiver has already succeeded: they take its result, run the synchronous operator and return a completed task. This covers `Map`, `Bind`, `Ensure`, `Tap`, `MapError`, `Match`, `OrElse` and `Finally` of `Result<T, E>` with a synchronous callback (and `Bind` also with a binder that returns a `UniTask`); `Map`, `Bind`, `Tap`, `Match`, `OrElse` and `Finally` of `Maybe<T>` with a synchronous callback; and `MapSafe` and `BindSafe` with a callback that returns a `UniTask`, which skip it also when the callback's task has already completed. A receiver that is pending, faulted or canceled goes to the `async` method the overload was before this change (with 1.6.0's behaviour), which is now a private method behind the public one: a pending step pays one more call and one more status check. Nothing else changes: an exception of a callback faults the returned task and is never thrown at the call, an `OperationCanceledException` cancels it, the exception instance is the one 1.6.0 gives (including the new instance the UniTask flavor creates when nothing was pending, X7, #78), callbacks run in the same order and the same number of times, and every task is awaited once. A `Bind` whose binder returns a pending `UniTask` returns that task itself, which gives the same outcome as awaiting it. Stack traces change: on the fast path the exception of a callback passes through no state machine frame, and on the other path the state machine frame names the private method (for example `MapCore`) instead of the public one. The `Awaitable` overloads are unchanged: an `Awaitable` has no allocation-free completed task to return, and whether one has completed depends on the kind of thread that asks. On CoreCLR, which includes Unity 7's CoreCLR Editor and players (`ENABLE_CORECLR`), none of this is compiled: the overloads stay the `async` methods they were, with 1.6.0's behaviour. Measured there against 1.6.0, a pending receiver was 10–19% slower and a completed one at most 12% faster, which section 7.3 of the benchmark methodology does not allow; a later version may enable it on CoreCLR with numbers that pass that section (#82).

## [1.6.0] - 2026-12-09
### Added
- Roslyn analyzers ship in the package (`Runtime/Analyzers/NOPE.Analyzers.dll`) and run in every assembly that references `NOPE.Runtime`, on Unity 2022.3 and newer. `NOPE.Runtime` is auto-referenced, so that includes `Assembly-CSharp`. `NOPE001` (Warning) reports a statement that drops a `Result<T, E>`, also one inside a `UniTask`, `Awaitable`, `Task` or `ValueTask`; `_ =` says that dropping it is intended. `NOPE002` (off by default) reports a `catch (Exception)` or a `catch` without a type that follows a `try` block with an `await` and lets nothing of cancellation pass. No runtime code changed (#146).
- **A project that treats warnings as errors and ignores a result now fails to build.** `NOPE001` is a warning, so `-warnaserror+` in a `csc.rsp`, or a `.globalconfig` that raises every analyzer diagnostic to an error (`dotnet_analyzer_diagnostic.severity = error`), turns each ignored result into a compile error. Handle the result, discard it with `_ =`, or lower the rule to Info with one line: `<Rule Id="NOPE001" Action="Info" />` in `Assets/Default.ruleset`, or `dotnet_diagnostic.NOPE001.severity = suggestion` in `Assets/Default.globalconfig` (first line `is_global = true`). The `.globalconfig` line needs a compiler from Roslyn 3.11 on, and every Unity version CI tests brings one (Unity 2022.3.62f2 and 6000.0.85f2: Roslyn 4.3.1; 6000.6.12f1: 4.10.0; the Unity 7 alpha: 5.6.0). With Roslyn 3.8 or 3.9, `dotnet_analyzer_diagnostic.severity = error` wins over it and the ignored result stays an error; there, the ruleset line or `-nowarn:NOPE001` in a `csc.rsp` lowers the rule, as they do on every compiler. To silence one place, put `#pragma warning disable NOPE001` around it or `[SuppressMessage("NOPE", "NOPE001")]` on the member. A project that does not treat warnings as errors compiles as before and sees the warnings in the Unity Console (README, "Analyzers") (#146).
- `NOPE002` cannot fail a build that did not ask for it. Only a line that names the rule turns it on: `<Rule Id="NOPE002" Action="Warning" />` in a ruleset, or `dotnet_diagnostic.NOPE002.severity = warning` in a `.globalconfig`. Settings for many rules at once, such as `-warnaserror+` or `dotnet_analyzer_diagnostic.severity`, leave it off (#146).
- Non-breaking Unity liveness helpers for `Maybe<T>`: `Maybe<T>.FromAlive` (in `NOPE.Runtime.Core.Maybe`) and opt-in extension methods `MaybeAliveExtensions.WhereAlive` (sync, `NOPE_UNITASK`, and `NOPE_AWAITABLE`) and `MaybeAliveExtensions.TryGetAlive` in the new `NOPE.Runtime.UnityKit` namespace. Keeping the extensions in `NOPE.Runtime.UnityKit` avoids `CS0121` or silent rebinding for projects with their own `WhereAlive` / `TryGetAlive` helpers when importing `NOPE.Runtime.Core.Maybe` and avoids shadowing the root `Unity.*` namespace. Each helper checks Unity object liveness at call time on the Unity main thread without caching, covering `UnityEngine.Object` subclasses, interfaces, and `object` without changing existing `Maybe<T>.From` or `Maybe<T>` equality. Plain .NET builds remain engine-free; custom Unity copies embedded with `"noEngineReferences": true` can omit `Maybe.Alive.cs` and `MaybeAliveExtensions.cs` (#148). Such a copy must also omit the #147 adapters, `Runtime/Core/Unity/NopeJson.cs` and `NopeWebRequest*.cs`, or drop the asmdef's `versionDefines` for `com.unity.modules.unitywebrequest` and `com.unity.modules.jsonserialize`, because the adapters use `UnityEngine` whenever those modules are present (#147).
- Unity adapters that return `Result` instead of throwing or returning `null` (#147), in the new namespace `NOPE.Runtime.UnityKit` (in the `NOPE.Runtime` assembly; no new assembly reference). The namespace is opt-in: the existing namespaces get no new extension methods, so a `ToResult` helper of your own keeps binding until a file imports `NOPE.Runtime.UnityKit`; its last segment is not `Unity`, so `Unity.Collections` and other root `Unity.*` namespaces still resolve in code under `NOPE.Runtime`. One error type for all of them, `NopeError` (`Kind`, `Message`, `ResponseCode`), so a download and its parsing chain with `Bind`. `NopeWebRequest.GetTextUniTask` / `GetBytesUniTask` / `SendUniTask` (and the `…Awaitable` twins with `NOPE_AWAITABLE`) return `ConnectionError`, `ProtocolError` (with the status code) or `DataProcessingError` as a failure; a cancelled token aborts the request and throws `OperationCanceledException`, also when it is cancelled on another thread. `GetText*` / `GetBytes*` dispose the request they create and return `""` or an empty array for an empty body, never `null`; `Send*` and `request.ToResult()` (for coroutines) never dispose the caller's request, so headers, POST and the server's error body go through `Send*`. Unity's own `UriFormatException` (a URL it cannot parse) and `InvalidOperationException` (plain HTTP when the player settings do not allow it) pass through. `NopeJson.FromJson` / `FromJsonOverwrite` return `EmptyJson` (`null`, `""` or white space) or `InvalidJson` (with `JsonUtility`'s message, also for a type `JsonUtility` cannot create) and ignore one leading byte order mark. No allocation of the adapters' own on the success path. A project that disabled `com.unity.modules.unitywebrequest` or `com.unity.modules.jsonserialize` still compiles, without that adapter. Code size in an IL2CPP build that never calls the adapters (macOS arm64, Unity 6000.0): about +50 KB at *Minimal* managed stripping, up to about +150 KB with `NOPE_AWAITABLE`, and none at *High* stripping; the native engine modules on iOS, Android and WebGL were not measured (no build support for them was installed). No existing API changed.

## [1.5.0] - 2026-12-08
### Changed
- The runtime no longer imports `UnityEngine` unless `NOPE_AWAITABLE` is defined, so the core compiles as plain netstandard2.1 / C# 9 (#47).
- `Unit.Value` no longer needs a static constructor; its value is unchanged (#50).

### Fixed
- The package compiles with `NOPE_UNITASK` and `NOPE_AWAITABLE` defined together. Eight internal `Result.Of` calls in the asynchronous `MapSafe` / `BindSafe` overloads were ambiguous (CS0121) between the `UniTask` and `Awaitable` overloads; they now pass an explicitly typed delegate. No public signature and no behavior changed. With both defines, an `async` lambda in your own code needs an explicit return type (a typed delegate, a non-`async` lambda or a method group) when nothing else in the call picks the backend: on a plain `Result` / `Maybe` receiver, on a plain sequence, and in `Result.Of` / `SuccessIf` / `FailureIf`. On a `UniTask` or `Awaitable` receiver it compiles as before; see the README, "Using both defines". `NOPE_AWAITABLE` is still never defined automatically (#46).
- Asynchronous `TryFirst`, `TryLast`, `Choose` (task-of-sequence overloads) and `TryFind` (task-of-dictionary overload): when the awaited collection is `null`, the `ArgumentNullException` now names the method's parameter (`ParamName` `asyncSource` / `asyncDict` instead of the local variable `source` / `dict`) and says that the awaited sequence or dictionary was null (#51).
- Synchronous `Choose()` / `Choose(selector)` validate their arguments when called, like LINQ and like the asynchronous `Choose`: a `null` source or selector now throws `ArgumentNullException` at the call instead of at the first `MoveNext`. Enumeration is still lazy and results are unchanged (#61).

## [1.4.1] - 2025-08-06
### Fixed
- Synchronous `Result.Combine` / `CombineValues` now return the actual failed result instead of a default instance (#39).

## [1.4.0] - 2025-06-24
### Added
- Fallback methods: `Result.Or` / `OrElse`, `Maybe.OrElse` and `Maybe.ToResult` overloads, with sync, UniTask and Awaitable variants (#38).

## [1.3.5] - 2025-04-05
### Added
- README in Chinese, Japanese and Korean (#37).

## [1.3.4] - 2025-03-19
### Added
- Example scene and example code (`Assets/NOPE_Examples`) (#36).

## [1.3.3] - 2025-02-10
### Fixed
- `using Cysharp.Threading.Tasks` is now inside `#if NOPE_UNITASK`, so the package compiles without UniTask (#35).

## [1.3.2] - 2025-02-04
### Added
- `Result<T, E>` and `Maybe<T>` implement `IEquatable<>` and define `==` / `!=` (#31, #32).

### Fixed
- Hash code calculation of `Maybe<T>`.

## [1.3.1] - 2025-02-02
### Changed
- Extended unit tests for `Maybe` and `Result`; README fixes.

## [1.3.0] - 2025-01-31
### Breaking
- `FinallyAwaitable` was renamed to `Finally` for consistency (only affects `NOPE_AWAITABLE`) (#29).

## [1.2.0] - 2025-01-30
### Added
- `Result.TryGetValue` / `TryGetError` and `Maybe.TryGetValue` (#25, #28).

## [1.1.0] - 2025-01-30
### Added
- `BindSafe`, `MapSafe` and `TapSafe` for `Result` (#26, #27).
- `Tap` / `TapSafe` overloads that take a parameterless action.

## [1.0.3] - 2025-01-29
### Fixed
- Async `Result` factory methods take `Func<UniTask<>>` instead of `UniTask<>`; parameter names made consistent (#22, #23).

## [1.0.2] - 2025-01-29
### Changed
- More accurate comparison benchmarks and updated README results.

## [1.0.1] - 2025-01-29
### Fixed
- Wrong README examples.

## [1.0.0] - 2025-01-29
### Added
- First official release.

### Changed
- Combine methods renamed for clarity; improved result-combining logic.

## [0.3.0] - 2025-01-28
### Added
- `Maybe` extensions for dictionaries and enumerables (`TryFind`, `TryFirst`, `TryLast`, `Choose`).
- `Select` / `SelectMany` for `Maybe`; async `Maybe` and `Result` extensions for UniTask and Awaitable.
- `Result` combine methods.

### Changed
- `Result` and `Maybe` namespaces reorganized.

### Removed
- Async result extensions superseded by the combine methods.

## [0.2.1] - 2025-01-27
### Changed
- `SelectMany` takes a result selector (LINQ query syntax), with better handling of `None` in sync and async binding (#17).

## [0.2.0] - 2025-01-27
### Added
- `Maybe`: `GetValueOrThrow`, `GetValueOrDefault`, `Or`, `Where`, `Select`, `SelectMany`, plus async variants for UniTask and Awaitable.
- `Result`: `SuccessIf`, `FailureIf` (including lazy `Func<bool>` overloads) and `Of` (wraps a call with exception handling).
- Collection utility extensions.

### Changed
- Namespaces reorganized (#16).

## [0.1.0] - 2025-01-27
### Added
- Initial release: `Result<T, E>`, `Maybe<T>`, core extension methods (`Map`, `Bind`, `Tap`, `Ensure`, `Match`, ...) and UniTask / Awaitable async support (#13, #14, #15).

[Unreleased]: https://github.com/kwan3854/Unity-NOPE/compare/v1.6.0...HEAD
[1.6.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.5.0...v1.6.0
[1.5.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.4.1...v1.5.0
[1.4.1]: https://github.com/kwan3854/Unity-NOPE/compare/v1.4.0...v1.4.1
[1.4.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.5...v1.4.0
[1.3.5]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.4...v1.3.5
[1.3.4]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.3...v1.3.4
[1.3.3]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.2...v1.3.3
[1.3.2]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.1...v1.3.2
[1.3.1]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.0...v1.3.1
[1.3.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.0.3...v1.1.0
[1.0.3]: https://github.com/kwan3854/Unity-NOPE/compare/v1.0.2...v1.0.3
[1.0.2]: https://github.com/kwan3854/Unity-NOPE/compare/v1.0.1...v1.0.2
[1.0.1]: https://github.com/kwan3854/Unity-NOPE/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/kwan3854/Unity-NOPE/compare/v0.3.0...v1.0.0
[0.3.0]: https://github.com/kwan3854/Unity-NOPE/compare/v0.2.1...v0.3.0
[0.2.1]: https://github.com/kwan3854/Unity-NOPE/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/kwan3854/Unity-NOPE/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/kwan3854/Unity-NOPE/releases/tag/v0.1.0
