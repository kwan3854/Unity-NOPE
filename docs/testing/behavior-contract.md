# Behavior contract: NOPE 1.4.1

Part of #52. This document records what the public API of `com.kwanjoong.nope` 1.4.1 **does today**. It is the compatibility baseline for the test rewrite: a new test asserts a sentence of this document, and a change to a sentence is a behavior change that needs its own issue.

It does not say what the behavior *should* be. Where current behavior looks wrong, the sentence is marked ⚠ and links the issue that decides it. Until that issue is resolved, tests pin the current behavior.

**How it was checked.** The tables were written from the source of every overload. The statements that are easy to get wrong (type edge cases, `null` handling, the `Safe` family, cancellation, collections, `Combine`, completion shape, and every explicit exception in §8) are also asserted by executable probes, first in the prototype of #52 (30 in the UniTask build and 24 in the `Awaitable` build). Since #63 they are tests of the suite: [`Assets/Tests/Suite/Contract/`](../../Assets/Tests/Suite/Contract/), where every explicit exception of §8 has a test named `X<n>_…_Issue<issue>`; [README.md](README.md#running-the-tests) says how to run them. The prototype probes passed on .NET 9 (CoreCLR), Unity 6000.0 and 6000.3 Mono, a Unity 6000.0 IL2CPP player, and Unity 7000.0.0a23 (CoreCLR, .NET 10). In Unity the `Awaitable` probes run against the real `UnityEngine.Awaitable`.

An independent review of this document checked 91 of its claims with its own probes (UniTask flavor, .NET 9). Two were wrong, both about the identity of an `OperationCanceledException`; they are corrected here (A1, §5, X7).

The `sync ≡ async` matrix described in [test-architecture.md](test-architecture.md) covers `Result.Map` so far (296 cases per flavor). The per-area issues extend it to every family; a mismatch found there is a finding against this document and is handled as one (fix the sentence, or file an issue).

## 1. Vocabulary

| Term | Meaning |
|---|---|
| receiver | The `Result<T,E>` / `Maybe<T>` (or a task of one) the extension method is called on |
| callback | A delegate parameter: selector, binder, action, predicate, fallback function, handler |
| on-path | The state in which the callback is meant to run (for `Map`: success) |
| off-path | The other state (for `Map`: failure) |
| flavor | `NOPE_UNITASK` (tasks are `UniTask` / `UniTask<T>`) or `NOPE_AWAITABLE` (`UnityEngine.Awaitable` / `Awaitable<T>`) |
| sync throw | The call throws before it returns a task |
| faulted | The call returns a task; awaiting the task throws the exception |
| canceled | The call returns a task; awaiting the task throws `OperationCanceledException` |
| completes synchronously | The returned task is already completed when the call returns |

Public surface: 114 members without defines (97 until #81 added 17 synchronous state-passing overloads, 11 on `Result` and 6 on `Maybe`; 84 until #102 gave `Unit` four equality members; 88 until #90 gave `Result`, `Maybe` and `Unit` a `ToString()` and `Result` and `Maybe` an extension `Deconstruct`; 93 until #91 gave `Result` `TapError`, `Check`, `EnsureWith` and `GetValueOrDefault`), plus 129 members per flavor (66 on `Result`, 63 on `Maybe`; 122 until #91 added seven on `Result`). The 129 signatures of the two flavors are identical after replacing the task type; only parameter names differ (see §9). The Unity adapters (#147, §12) add 12 members without a flavor define (`NopeError` 9, `NopeJson` 2, `ToResult`) and 3 per flavor, plus the enum `NopeErrorKind`.

## 2. Types

### `Result<T, E>` (readonly struct)

| Member | Behavior |
|---|---|
| `Success(value)` / `Failure(error)` | Any payload is accepted, including `null`. |
| implicit `T → Result`, `E → Result` | Same as `Success` / `Failure`. When `T` and `E` are the same type the conversion does not compile (CS0457); use the factory methods. |
| `default(Result<T,E>)` | A **failure** whose `Error` is `default(E)`. Equal to `Failure(default)`. |
| `IsSuccess`, `IsFailure` | Complementary. |
| `Value` | The value; on a failure throws `InvalidOperationException("Attempted to access Value of a failed Result.")`. |
| `Error` | The error; on a success throws `InvalidOperationException("Attempted to access Error of a successful Result.")`. |
| `Equals(Result)`, `==`, `!=` | Equal when both are in the same state and the payloads are equal by `EqualityComparer<T>.Default` (so arrays compare by reference). `Success(x)` never equals `Failure(x)`. |
| `Equals(object)` | `true` only for a boxed `Result<T,E>` of the same closed type that is equal. |
| `GetHashCode()` | The hash code of the payload of the current state; `0` for a `null` payload. `Success(x)` and `Failure(x)` have the same hash code and are not equal. |
| `Deconstruct(out isSuccess, out value, out error)` | The state, the value and the error; the absent side is `default` (the value of a failure, the error of a success). Never throws. `var (isSuccess, value, error) = result;` and positional patterns (`case (true, var value, _):`, `result is (false, _, var error)`) compile at C# 9; a `switch` expression over `(true, …)` and `(false, …)` is exhaustive. One shape only (#90): a second method with three `out` parameters would make every deconstruction ambiguous. An extension method of `ResultExtensions`, so it needs `using NOPE.Runtime.Core.Result;`, not a member (#90): a member would take over an extension `Deconstruct` with three `out` parameters that user code already declares, silently with `var`. The compiler searches outward from the call, at each level the namespace's own types first and then the `using` directives of that namespace block; the first level with a `Deconstruct` decides. So a user's own in the caller's namespace, with `using NOPE.Runtime.Core.Result;` at the top of the file, keeps binding; one imported at the same level as NOPE's namespace makes the call CS0121; and a `using NOPE.Runtime.Core.Result;` inside the caller's `namespace` block finds NOPE's before a user's own of an outer namespace or of a file-level `using`, without an error at the call. |
| `ToString()` | `Success(value)` or `Failure(error)`: only the payload of the current state, as `null` for a null reference (also a `Nullable<T>` without a value), by `ToString(null, CultureInfo.InvariantCulture)` for an `IFormattable`, otherwise by its own `ToString()`, which prints nothing when it returns `null`. No quotes: `Success("")` prints `Success()`. `default` prints `Failure(null)` for a reference-type error and `Failure(0)` for `int`. An exception of the payload's `ToString()` passes through unchanged. Allocates the text, and a box for a value-type payload. Until 1.6.0 it was not overridden and printed the type name, in another format on CoreCLR than on Mono and IL2CPP (#90). |
| `[DebuggerDisplay]` | `{ToString(),nq}`: a debugger shows the text of `ToString()` without quotes. No effect at run time. |

### `Maybe<T>` (readonly struct)

| Member | Behavior |
|---|---|
| `From(value)`, implicit `T → Maybe` | `None` when `value` is `null` (also for `Nullable<T>`); otherwise a value. The check is a reference check: a destroyed `UnityEngine.Object` is not `null` here, so `From(destroyedObject)` has a value (#41, #62). |
| `FromAlive(value)` | `None` when `value` is `null` (also for `Nullable<T>`) or, under `UNITY_5_3_OR_NEWER`, a destroyed `UnityEngine.Object` (concrete `UnityEngine.Object`, interface, or `object`); otherwise `From(value)`. Checks liveness with `is UnityEngine.Object o && o == null` without calling a non-Unity type's `Equals(null)`. Because it returns `None` for a destroyed object, equality and hash on the returned `Maybe<T>` follow liveness; existing `Maybe<T>` equality does not change (#148). |
| `None`, `default(Maybe<T>)` | No value. |
| `HasValue`, `HasNoValue` | Complementary. |
| `Value` | The value; on `None` throws `InvalidOperationException("No value in Maybe.")`. |
| `Equals(Maybe)`, `==`, `!=` | Two `None` are equal; a value equals a value when `EqualityComparer<T>.Default` says so; a value never equals `None`. |
| `GetHashCode()` | The hash code of the value; `0` for `None` (so `From(0)` and `None` collide and are not equal). |
| `Deconstruct(out hasValue, out value)` | The state and the value; the value of `None` is `default`. Never throws. `var (hasValue, value) = maybe;` and `maybe is (true, var value)` compile at C# 9. An extension method of `MaybeExtensions`, so it needs `using NOPE.Runtime.Core.Maybe;`, as in `Result` (#90), with the same binding rules for a user's own with two `out` parameters. |
| `ToString()` | `Some(value)` or `None`, the value printed as in `Result`. `default` prints `None`; `From("None")` prints `Some(None)`, so a value is never mistaken for `None`. An exception of the value's `ToString()` passes through unchanged. Until 1.6.0 not overridden (#90). |
| `[DebuggerDisplay]` | `{ToString(),nq}`, as in `Result`. |

### `Unit` (readonly struct, `IEquatable<Unit>`)

An empty struct: no instance field, one static field `Unit.Value` (`default`). Until 1.6.0 it was a mutable (non-`readonly`) struct without `IEquatable<Unit>`, operators or equality members of its own (item 12 of #62); #102 made it a `readonly struct` that implements `IEquatable<Unit>`.

| Member | Behavior |
|---|---|
| `Value`, `default(Unit)`, `new Unit()` | One value. |
| `==`, `!=` | Every `Unit` equals every other: `==` returns `true`, `!=` returns `false`. `Unit.Value == default` is `true`. |
| `IEquatable<Unit>.Equals(Unit)` | `true`. Implemented **explicitly**, so it is not a public member and `unit.Equals(x)` never binds to it (below). |
| `Equals(object)` | `true` for a boxed `Unit` (also a `Unit?` with a value); `false` for `null`, a `Unit?` without a value and anything that is not a `Unit`. The same answers as `ValueType.Equals`, which it was until 1.6.0. `unit.Equals(default)` is `false`: the literal is a `null` object. |
| `GetHashCode()` | `0`, so `Result<Unit, E>.Success(Unit.Value)` and `Maybe<Unit>.From(Unit.Value)` hash to `0` as well, and none of them boxes. Until 1.6.0 it was `ValueType.GetHashCode()`: one non-zero value per process that differed between runtimes and runs, and it boxed the `Unit` (24 B on CoreCLR). `GetHashCode` promises nothing across processes or versions; the maintainer accepted the change on #102 ([sign-off](https://github.com/kwan3854/Unity-NOPE/issues/102#issuecomment-7586228657)). |
| `ToString()` | `()` (#90), so `Result<Unit, E>.Success(Unit.Value)` prints `Success(())`. Allocates nothing. Until 1.6.0 it was not overridden and printed `NOPE.Runtime.Core.Unit` on every runtime. `[DebuggerDisplay("()")]`. |
| `EqualityComparer<Unit>.Default` | `GenericEqualityComparer<Unit>` on CoreCLR, Mono and IL2CPP, the comparer of `int`; until 1.6.0 `ObjectEqualityComparer<Unit>`, which boxes. So `Equals`, `==`, `!=` and `GetHashCode` of `Result<Unit, E>` and `Maybe<Unit>` allocate nothing. |
| Size and layout | 1 byte, sequential, not `[Serializable]`, no instance field to serialize. `readonly` changed neither the size nor how a `Unit` is passed, nor the size of a `Result` or `Maybe` that holds one. |

**A deliberate departure from the sketch in #102.** The issue proposed a public `Equals(Unit)`. With it, a call compiled again would bind differently and answer differently: `unit.Equals(default)` and `unit.Equals(new())` would pick `Equals(Unit)` and return `true`, where 1.6.0 binds them to `Equals(object)` with a `null` or a new `object` and returns `false`. A 1.x member must not make an existing call rebind silently, so `IEquatable<Unit>.Equals` is explicit: every call that compiled against 1.6.0 binds as before and gets the same answer, and the comparer, which calls through the interface, still does not box.

What compiles now that did not: `unit == x` and `unit != x` (in 1.6.0 error CS0019); `unit == null` compiles and is always `false` (`unit != null` always `true`). The compiler warns with CS8073, a warning of warning wave 5, only at warning level 5 or higher; the .NET SDK projects of this repository compile at 8 (`net8.0`) and 9 (`net9.0`) and get it, while Unity compiles at csc's default level 4 unless a `csc.rsp` raises it, and gives no warning. It is not CS0472, the warning of `int == null`, so suppressing CS0472 does not silence it. Generic code constrained to `IEquatable<T>` accepts `Unit`; where an overload without the constraint took a `Unit` before, the compiler may now pick the constrained one, and both say that two `Unit`s are equal. No member of NOPE has such a constraint, so no call of NOPE's API binds differently, in either flavor or with both defines (#167).

`ToString()`, `[DebuggerDisplay]` and `Deconstruct` of the three types are verified by [`Suite/Result/DisplayTests.cs`](../../Assets/Tests/Suite/Result/DisplayTests.cs); its Unity-only `DebugLog_PrintsTheText` checks what `Debug.Log` prints in the editor and in the players. Where a deconstruction binds next to a user's own `Deconstruct`: [`Suite/Result/DeconstructInScopeTests.cs`](../../Assets/Tests/Suite/Result/DeconstructInScopeTests.cs) (the caller's namespace, in every suite) and [`DeconstructBindingTests`](../../dotnet/tests/NOPE.Analyzers.Tests/DeconstructBindingTests.cs) (also CS0121, no `using`, and NOPE's `using` inside the caller's `namespace` block, with the compilers of Unity).

Verified by the `Unit_*` tests of [`Suite/Result/ResultTypeTests.cs`](../../Assets/Tests/Suite/Result/ResultTypeTests.cs) (the comparer probe runs on .NET and in every Unity job), the sizes in [`ResultLayoutTests.cs`](../../Assets/Tests/Suite/Result/ResultLayoutTests.cs) (`Unsafe.SizeOf` on .NET, `UnsafeUtility.SizeOf` on Mono and IL2CPP), and the allocation suite (`Unit.*`, and the `Result<Unit, E>` and `Maybe<Unit>` paths of `Equals`, `GetHashCode`, `==` and `!=`).

## 3. Rules shared by every extension method

### Synchronous overloads

- **S1. No argument validation.** A `null` callback throws `NullReferenceException` when it is invoked, and nothing when it is not (off-path). Exceptions: the collection methods (§7) validate arguments, and the `Safe` family (§5) converts the `NullReferenceException`.
- **S2. At most once, on-path only.** A callback runs at most once per call, only on its path, and receives the payload of that path (`Value` on success / has-value, `Error` on failure).
- **S3. Off-path keeps the payload.** Off-path, the result carries the original error (or value) unchanged.
- **S4. Exceptions pass through.** An exception thrown by a callback leaves the method unchanged (same instance). Exception: the `Safe` family.

### Asynchronous overloads

- **A1. `async` methods.** Every asynchronous overload is an `async` method: it never throws synchronously. A `null` callback, a callback that throws before returning its task, and an argument check all surface as a **faulted** task carrying the same exception instance. An `OperationCanceledException` surfaces as a **canceled** task: awaiting it throws an `OperationCanceledException` with the same `CancellationToken`. Whether it is the same instance depends on the flavor and on whether the method had suspended (X7). Exceptions: X1, X7. Since 1.7.0, on Unity's Mono and IL2CPP, the 22 UniTask overloads listed in `ReceiverStateTests` (with a task receiver and a synchronous callback: `Map`, `Bind`, `Ensure`, `Tap`, `MapError`, `Match`, `OrElse` and `Finally` of `Result`, and since #91 its `TapError`, `Check` and `EnsureWith`, and `Map`, `Bind`, `Tap`, `Match`, `OrElse` and `Finally` of `Maybe`; plus `Bind`, `MapSafe` and `BindSafe` of `Result` with a callback that returns a `UniTask`) are a non-`async` entry with a synchronous fast path for a receiver that has already succeeded, and the `async` method as it was before #82 behind it (#82). Every other overload, and on CoreCLR all of them, is still a plain `async` method. The 22 entries behave as that `async` method in every rule of this section and in X7: an exception of a callback on the fast path faults the returned task through `UniTask.FromException`, which is what the method builder returns before a suspension. Verified for completed, pending, faulted and canceled receivers by `ReceiverStates_*_Issue82` in [`Suite/Contract/ReceiverStateTests.cs`](../../Assets/Tests/Suite/Contract/ReceiverStateTests.cs), written against 1.6.0's code before #82 changed it.
- **A2. Receiver first.** When the receiver is a task it is awaited before anything else. No callback runs before it completes. If it is faulted or canceled, that outcome propagates unchanged and no callback or handler runs (this includes the `Safe` family).
- **A3. Same decisions as the synchronous overload.** After the receiver is known, S2 and S3 apply: same callback, same argument, same count, same result.
- **A4. Callback tasks are awaited.** When a callback returns a task, the method completes only after that task completes; its fault or cancellation propagates (the `Safe` family converts it instead).
- **A5. Each input task is awaited at most once**, and only when its value is needed. An input that is not needed is neither awaited nor observed (X3).
- **A6. No scheduling.** The library never yields, delays, switches thread or captures a context. With inputs that are already completed the returned task completes synchronously; otherwise the continuation runs wherever the awaited task completes it. ⚠ One exception, kept from 1.6.0: in Unity, `MapSafe` and `BindSafe` with a callback that returns an `Awaitable` finish on the kind of thread that called the callback, because Unity schedules it. That is the kind of thread that started the call, unless a pending `Awaitable<Result>` receiver resumed the call on the other kind (§5, "Thread of the handler").

A1–A4 together are the `sync ≡ async` law: for every combination of {completed, pending, faulted, canceled} receiver and callback, an asynchronous overload produces the outcome and the callback trace of the synchronous overload, with "throws" read as "faulted" (or "canceled" for an `OperationCanceledException`).

Two outcomes are the same when:

| Outcome | Compared by |
|---|---|
| value | equality of the values |
| faulted | the exception **instance** |
| canceled | the `CancellationToken` of the `OperationCanceledException`. The instance, the message and a derived type are not part of the law, because the UniTask flavor does not keep them (X7). A task canceled without an exception (`SetCanceled()`) has the token `CancellationToken.None`. |

## 4. `Result` families

"Async" is the number of asynchronous overloads per flavor. The shape `3` means: (receiver, async callback), (task receiver, sync callback), (task receiver, async callback).

| Method | Callback runs when | Callback receives | Returns on-path | Returns off-path | Async |
|---|---|---|---|---|---:|
| `Map(selector)` | success | `Value` | `Success(selector(value))` | `Failure(error)` | 3 |
| `Bind(binder)` | success | `Value` | what `binder` returns | `Failure(error)` | 3 |
| `MapError(errorSelector)` | failure | `Error` | `Failure(errorSelector(error))` | `Success(value)` | 3 |
| `Tap(Action<T>)` | success | `Value` | the receiver | the receiver | 3 |
| `Tap(Action)` | success | nothing | the receiver | the receiver | 3 |
| `Ensure(predicate, error)` | success | `Value` | the receiver if `true`, else `Failure(error)` | the receiver (its own error, not `error`) | 3 |
| `EnsureWith(predicate, errorFactory)` (#91) | success: `predicate`; `errorFactory` only when it returns `false` | `Value` (both) | the receiver if `true`, else `Failure(errorFactory(value))` | the receiver; neither callback runs | 1 |
| `TapError(Action<E>)` (#91) | failure | `Error` | the receiver | the receiver | 3 |
| `Check(binder)` (#91) | success | `Value` | the receiver if `binder` succeeds (its value is discarded), else `Failure(binder's error)` | the receiver | 3 |
| `Match(onSuccess, onFailure)` | always, exactly one of the two | `Value` or `Error` | what the callback returns | – | 7 |
| `Finally(finalFunc)` | always | the receiver | what `finalFunc` returns | – | 3 |
| `Or(fallbackResult)` | – | – | the receiver if success, else the fallback | – | 3 |
| `OrElse(fallbackFunc)` | failure | nothing | what `fallbackFunc` returns | the receiver | 3 |
| `MapSafe(selector, errorHandler)` | success | `Value` | `Success(selector(value))`, or `Failure(errorHandler(ex))` | `Failure(error)` | 3 |
| `BindSafe(binder, errorHandler)` | success | `Value` | what `binder` returns, or `Failure(errorHandler(ex))` | `Failure(error)` | 3 |
| `TapSafe(Action<T>, errorHandler)` | success | `Value` | the receiver, or `Failure(errorHandler(ex))` | the receiver | 3 |
| `TapSafe(Action, errorHandler)` | success | nothing | the receiver, or `Failure(errorHandler(ex))` | the receiver | 3 |
| `TryGetValue(out value)` | – | – | `true` + value | `false` + `default` | 0 |
| `TryGetError(out error)` | – | – | `true` + error | `false` + `default` | 0 |
| `GetValueOrDefault(defaultValue = default)` (#91) | – | – | the value | `defaultValue` (the error is discarded) | 0 |

Notes:

- `Match` has seven asynchronous overloads: every combination of {receiver, task receiver} × {sync, async `onSuccess`} × {sync, async `onFailure`} except the all-synchronous one. There are no `Action` overloads.
- `Or` has no callback. Its asynchronous overloads are (task receiver, fallback), (receiver, task fallback), (task receiver, task fallback).
- `Finally` is a terminal projection (`finalFunc(result)`), not a "run and pass through". `Maybe.Finally` is different (§6).
- `EnsureWith` has one asynchronous overload, (task receiver, sync `predicate`, sync `errorFactory`); it is `Ensure` with an error factory under its own name (§10). `TapError` is `Tap(Action<T>)` with the paths exchanged. `Check(f)` is `Bind(x => f(x).Map(_ => x))`, whatever the type `K` of the binder's value. `GetValueOrDefault` is `Match(x => x, _ => defaultValue)`; it has no asynchronous overload (`await` the task first). The laws are in `Suite/Laws/DerivedOperationLawTests.cs`.

### State-passing overloads (#81)

`Map`, `Bind`, `Tap(Action<T>)`, `Ensure`, `EnsureWith`, `Match`, `MapError`, `OrElse`, `Finally`, `TapError` and `Check` each have one more synchronous overload, with a parameter `TState state` before the callbacks; `TState` is the last type parameter. Each callback receives the state after its usual argument: `selector(value, state)`, `onFailure(error, state)`, `finalFunc(result, state)`; `OrElse`'s `fallbackFunc(state)` receives the state alone. `Ensure(state, predicate, error)` keeps the error as a value; `EnsureWith(state, predicate, errorFactory)` passes the state to both callbacks.

| Overload | Is |
|---|---|
| `Op(state, f)` | `Op(x => f(x, state))` in every row and column of the table above and in S1–S4 |
| `Ensure(state, p, error)` | `Ensure(x => p(x, state), error)` |
| `EnsureWith(state, p, factory)` | `EnsureWith(x => p(x, state), x => factory(x, state))` |
| `Match(state, onSuccess, onFailure)` | `Match(x => onSuccess(x, state), e => onFailure(e, state))` |
| `OrElse(state, fallbackFunc)` | `OrElse(() => fallbackFunc(state))` |

The state is passed as given and is never checked, invoked or awaited: `null`, `default`, a delegate, a `CancellationToken` or a `ValueTuple` reaches the callback unchanged, and off-path nothing reads it. There is no asynchronous state overload (§10). A static lambda with a state does not allocate where the same lambda capturing the state allocates a closure and a delegate on every call ([`allocation-baseline.md`](allocation-baseline.md)). A method group is not a static lambda: before C# 11 its conversion creates a delegate on every call (64 B on .NET 9 at C# 9, the language version of Unity and of NOPE's builds), so wrap it in one, `static (x, s) => Add(x, s)`. The laws are in `Suite/Laws/StatePassingLawTests.cs`, S1–S4 for each overload in `Suite/Result/ResultStatePassingTests.cs`.

## 5. The `Safe` family and the factories

### `MapSafe`, `BindSafe`, `TapSafe`

- **Only the callback is protected.** Everything the callback throws becomes `Failure(errorHandler(ex))`, and the handler receives the thrown instance. ⚠ One exception: in the UniTask flavor, the asynchronous `MapSafe` / `BindSafe` overloads hand the handler a **new** `OperationCanceledException` with the same `CancellationToken` when an asynchronous callback throws one before it returns its task, or returns a task that has already failed with one (X7, #78). What is protected includes:
  - a `NullReferenceException` from a `null` callback,
  - a fault of the task an asynchronous callback returns,
  - ⚠ cancellation: a thrown `OperationCanceledException` and a canceled callback task also become a failure; the returned task is **not** canceled (#59).
- **The receiver is not protected.** A faulted or canceled task receiver propagates (A2) and the handler does not run.
- **The handler is not protected.** An exception thrown by `errorHandler` propagates (sync throw, or faulted in asynchronous overloads). An `OperationCanceledException` of the handler cancels the task; in the UniTask flavor it is sometimes a new instance with the same token (X7, #78). A `null` handler throws `NullReferenceException` only when an exception has to be handled.
- `BindSafe` returns the failure of the binder unchanged when the binder returns a failure.
- **Thread of the handler (`Awaitable` flavor, Unity).** The four overloads whose callback returns an `Awaitable` (`MapSafe` and `BindSafe`, each on a `Result` and on an `Awaitable<Result>`) call the callback and await it in a private `async` method, `AwaitWhereStarted(callback, value)` in `ResultExtensions.MapSafe.cs`; the overload then awaits that method. Unity posts the continuation of an `async Awaitable` method back to the kind of thread, main or background, that started it. So the handler, and the rest of the call, run on the kind of thread that called the callback, whichever thread completes the callback's `Awaitable`. With a `Result` receiver, or an `Awaitable<Result>` receiver that has already completed, that is the kind of thread that called the overload. With a pending `Awaitable<Result>` receiver it is the kind of thread on which the receiver resumed the call, which is not always the caller's: an `AwaitableCompletionSource` completed on a worker thread resumes it there, so the callback is called there and the handler runs on a background thread. 1.6.0 did the same, because its lambda started at the same point, after the receiver was awaited. Without that boundary they would run on the completing thread, which is where an `Awaitable` of an `AwaitableCompletionSource` resumes its continuation. The rule: every call of these four overloads that reaches the callback goes through `AwaitWhereStarted`, also when the callback throws before it returns its `Awaitable` or returns one that is already complete; the delegate and the value are arguments, not a closure. This is 1.6.0's behavior, where the boundary was the `async` lambda that `Result.Of` awaited; #99 kept it (review of #194). An `async Awaitable` method keeps the exception it ends with, so the boundary does not change what the handler receives. Verified in Unity by `SafeHandler_Awaitable_RunsOnTheKindOfThreadThatStartedTheCall` (smoke set, [`UnitySmoke/AwaitableSmokeTests.cs`](../../Assets/Tests/Suite/UnitySmoke/AwaitableSmokeTests.cs)), for a call started on the main thread and one started on a background thread, with a `Result` receiver and with an `Awaitable<Result>` receiver that has already completed; a pending receiver that resumes the call on the other kind of thread is not in the test. The .NET double of `Awaitable` has no thread rule, so only Unity runs this check. The UniTask overloads have no such boundary: UniTask runs a continuation where the task completes.

### `Result.SuccessIf`, `Result.FailureIf`, `Result.Of`

| Method | Behavior |
|---|---|
| `SuccessIf(bool, value, error)` | `Success(value)` when `true`, else `Failure(error)`. |
| `SuccessIf(Func<bool>, …)` | Invokes the condition once, then as above. |
| `SuccessIf(Func<Task<bool>>, …)` | `async`; invokes the condition once and awaits it; fault and cancellation propagate. |
| `FailureIf(…)` | The mirror image: `Failure(error)` when `true`. |
| `Of(func, errorConverter)` | `Success(func())`; any exception (⚠ including `OperationCanceledException`, #59, and the `NullReferenceException` of a `null` `func`) becomes `Failure(errorConverter(ex))` with the same instance. An exception thrown by the converter propagates. |
| `Of(Func<Task<T>>, errorConverter)` | `async`; as above, also for a faulted or canceled task. An exception that `func` throws before it returns its task reaches the converter as the same instance, in both flavors. For a canceled task the converter receives the `OperationCanceledException` that awaiting the task throws. |

### `Result.Combine`, `Result.CombineValues`

| Overload | Behavior |
|---|---|
| `Combine(r1 … rN)`, N = 2–5 | `Success(Unit.Value)` when all succeed; otherwise the error of the **first failure in argument order**. |
| `CombineValues(r1 … rN)`, N = 2–5 | `Success((v1, …, vN))` (a `ValueTuple`); otherwise the error of the first failure in argument order. |
| `Combine(params Result<Unit,E>[])` | As above; an empty array is a success; a `null` array throws `NullReferenceException`. |
| `CombineValues(params Result<T,E>[])` | `Success(T[])` in input order; an empty array gives an empty array; a `null` array throws `NullReferenceException`. |
| asynchronous overloads (task arguments) | `async`. ⚠ The tasks are awaited **one after another in argument order**, and awaiting stops at the first failure; the remaining tasks are never awaited (#60). A faulted or canceled task propagates when it is reached. A `null` array gives a faulted task. |

Overload resolution: two to five arguments of the same type bind to the fixed-arity overload, so `CombineValues(a, b, c)` returns a tuple, not an array. The generic parameter order differs between the two families: `Combine<E, T1, T2>` and `CombineValues<T1, T2, E>` (#62).

## 6. `Maybe` families

| Method | Callback runs when | Callback receives | Returns on-path | Returns off-path | Async |
|---|---|---|---|---|---:|
| `Map(selector)`, `Select(selector)` | has value | `Value` | `Maybe.From(selector(value))` | `None` | 3 each |
| `Bind(binder)` | has value | `Value` | what `binder` returns | `None` | 3 |
| `SelectMany(binder, resultSelector)` | has value; `resultSelector` only when the binder returned a value | `Value`; then `(Value, intermediate)` | `Maybe.From(resultSelector(value, intermediate))` | `None` | 7 |
| `Where(predicate)` | has value | `Value` | the receiver if `true`, else `None` | `None` | 3 |
| `WhereAlive()` | – | – | the receiver if alive (under `UNITY_5_3_OR_NEWER`, not a destroyed `UnityEngine.Object`), else `None` | `None` | 1 |
| `Tap(action)`, `Execute(action)` | has value | `Value` | the receiver | the receiver | 3 each |
| `ExecuteNoValue(action)` | no value | nothing | the receiver | the receiver | 3 |
| `Match(onValue, onNone)` | always, exactly one of the two | `Value` or nothing | what the callback returns | – | 7 |
| `Finally(finalAction)` | always | the receiver | the receiver | – | 3 |
| `Or(fallbackMaybe)` | – | – | the receiver if it has a value, else the fallback | – | 1 |
| `Or(fallbackValue)` | – | – | the receiver if it has a value, else `Maybe.From(fallbackValue)` | – | 1 |
| `OrElse(Func<Maybe<T>>)` | no value | nothing | what the fallback returns | the receiver | 3 |
| `OrElse(Func<Result<T,E>>)` | no value | nothing | what the fallback returns | `Success(value)` | 3 |
| `ToResult(error)` | – | – | `Success(value)` | `Failure(error)` | 1 |
| `ToResultWith(state, errorFactory)` (#81) | no value | `state` | `Success(value)` (`errorFactory` does not run) | `Failure(errorFactory(state))` | 0 |
| `GetValueOrDefault(defaultValue = default)` | – | – | the value | `defaultValue` | 1 |
| `GetValueOrThrow(customException = null)` | – | – | the value | throws `customException` (the given instance) or `InvalidOperationException("No value present in Maybe.")` | 1 |
| `TryGetValue(out value)` | – | – | `true` + value | `false` + `default` | 0 |
| `TryGetAlive(out value)` | – | – | `true` + value if alive (under `UNITY_5_3_OR_NEWER`, not a destroyed `UnityEngine.Object`), else `false` + `default` | `false` + `default` | 0 |

Notes:

- ⚠ **`null` becomes `None`.** `Map`, `Select`, `SelectMany` and `Or(fallbackValue)` wrap their result with `Maybe.From`, so a selector that returns `null` produces `None`. The functor composition law therefore does not hold when the first function returns `null` (#62).
- `Or` exists only with a task receiver in its asynchronous form (no task fallback). `ToResult`, `GetValueOrDefault` and `GetValueOrThrow` have one asynchronous overload each (task receiver). `GetValueOrThrow` on a task of `None` gives a faulted task.
- The message of `GetValueOrThrow` ("No value present in Maybe.") differs from the message of `Value` ("No value in Maybe.") (#62).
- `Select` and `SelectMany` exist for LINQ query syntax; `Select` is `Map`.
- State-passing overloads (#81), as in §4: `Map(state, selector)`, `Bind(state, binder)`, `Tap(state, action)`, `Where(state, predicate)` and `Match(state, onValue, onNone)`, with `onNone(state)`, are synchronous and are `Op(x => f(x, state))`; `Select`, `Execute` and the rest have none. `ToResultWith(state, errorFactory)` is `ToResult` with an error built from the state, only when there is no value; it has its own name for the reason `EnsureWith` has (§10). The laws are in `Suite/Laws/StatePassingLawTests.cs`, S1–S4 in `Suite/Maybe/MaybeStatePassingTests.cs`.
- `FromAlive` (`NOPE.Runtime.Core.Maybe.Maybe<T>.FromAlive`) and the opt-in extensions `WhereAlive` and `TryGetAlive` (`NOPE.Runtime.UnityKit.MaybeAliveExtensions`, #148) check Unity object liveness at each call without caching, covering `T : UnityEngine.Object`, interface-typed values, and `object` via `is UnityEngine.Object o && o == null` without calling user `Equals(null)` overrides. Outside Unity (`!UNITY_5_3_OR_NEWER`), every non-null value is alive. In Unity, call them on the main thread when holding a `UnityEngine.Object` (in the Unity Editor, seen on 6000.0 and 6000.3, Unity's `== null` throws `InvalidOperationException` off the main thread for destroyed non-script objects such as `GameObject` or `Transform`). `WhereAlive` has one asynchronous overload per flavor (task receiver; follows A1–A6, propagating faults and `OperationCanceledException` unchanged and running on the completing thread without switching threads). Under `WhereAlive()` and `FromAlive()`, equality and hash follow liveness because a destroyed object yields `Maybe<T>.None`; existing `Maybe<T>` equality (`Equals`, `==`, `!=`, `GetHashCode`) is unchanged.

## 7. Collections

| Method | Behavior |
|---|---|
| `Choose()` / `Choose(selector)` on `IEnumerable<Maybe<T>>` | The values (or `selector(value)`) of the items that have one, in order. **Changed in 1.5.0 by #61:** the arguments are validated at the call: `ArgumentNullException` for `source`, then `selector`, is thrown by `Choose` itself, before anything is enumerated (before: by the first `MoveNext`). ⚠ Enumeration stays **lazy**: nothing is read and no selector runs until the result is enumerated, and the source is read and the selector runs again on every enumeration (unchanged). |
| `Choose` asynchronous (4 overloads) | `async`, **eager**: the whole sequence is processed before the task completes and the result is a `List<T>`. Asynchronous selectors are awaited one item at a time, in order. Argument checks surface as a faulted task. |
| `TryFirst()` / `TryLast()` | `Maybe.From(first)` / `Maybe.From(last)`; `None` for an empty sequence. ⚠ A `null` item gives `None`, so "empty" and "the item is `null`" are indistinguishable (#62). `TryFirst()` reads only the first item; `TryLast()` enumerates everything. |
| `TryFirst(predicate)` | `Maybe.From` of the first item the predicate accepts; the search stops there (⚠ also when that item is `null`, which gives `None`). |
| `TryLast(predicate)` | `Maybe.From` of the last item the predicate accepts (⚠ `None` when that item is `null`). The whole sequence is enumerated and the predicate runs once per item. |
| `TryFirst` / `TryLast` asynchronous (4 overloads each) | `async`; asynchronous predicates are awaited one item at a time, in order, with the same stop rule. |
| `TryFind(key)` on `IDictionary<TKey,TValue>` | `Maybe.From(value)` when the key exists, else `None`. A key that maps to `null` gives `None`. A `null` key throws whatever the dictionary throws. One asynchronous overload (task of dictionary). |

Argument validation (collections only): the synchronous `TryFirst`, `TryLast`, `TryFind` and (since 1.5.0, #61) `Choose` throw `ArgumentNullException` immediately, with the parameter name (`source`, `predicate`, `selector`, `dict`). The asynchronous overloads deliver it as a faulted task. **Changed in 1.5.0 by #51:** when the awaited collection is `null`, `ParamName` is the parameter's name, `asyncSource` / `asyncDict`, and the message is "The awaited sequence was null." / "The awaited dictionary was null." (before: `ParamName` `source` / `dict`, the local variable, with the default message).

## 8. Explicit exceptions to the shared rules

| # | Exception | Status |
|---|---|---|
| X1 | UniTask flavor only: `Result.OrElse(Result, Func<UniTask<Result>>)`, `Maybe.OrElse(Maybe, Func<UniTask<Maybe>>)` and `Maybe.OrElse(Maybe, Func<UniTask<Result>>)` are **not** `async` methods. A fallback that throws (or is `null`) throws **synchronously**; when the receiver is a success (or has a value) the fallback is not invoked and an already completed task is returned. The `Awaitable` twins are `async` and return a faulted task. | ⚠ #58 |
| X2 | The `Safe` family and `Result.Of` convert cancellation into a failure (§5). | ⚠ #59 |
| X3 | Input tasks that are never awaited: the fallback task of `Or(…, task)` when the receiver is a success (and, for `Or(task, task)`, when the receiver is faulted or canceled); every task after the first failure, fault or cancellation in asynchronous `Combine` / `CombineValues`. Such a task is neither awaited nor observed: a fault in it is never observed, and a pooled UniTask source is never returned to its pool. 1.x keeps this. Observing it is not result-neutral, because observing a `UniTask.Defer` task starts its factory, which 1.4.1 never runs; see #60. For a lazy fallback, use `OrElse(func)`, which invokes the function only when it is needed. | ⚠ #60 (2.0 design) |
| X4 | `Maybe.Map` / `Select` / `SelectMany` / `Or(T)` / `TryFirst` / `TryLast` / `TryFind` turn `null` into `None`. | ⚠ #62 |
| X5 | Synchronous `Choose` is lazy (selector re-run per enumeration); asynchronous `Choose` is eager. The deferred argument checks are gone: **resolved in 1.5.0 by #61** (validated at the call). The lazy / eager difference itself stays; it is a separate design question (#62). | ⚠ #61 (argument checks resolved) |
| X6 | ~~`ArgumentNullException.ParamName` of the asynchronous collection overloads names a local variable.~~ **Resolved in 1.5.0 by #51**: it names the parameter (`asyncSource`, `asyncDict`). | #51 (resolved) |
| X7 | UniTask flavor only: the **instance** of an `OperationCanceledException` is replaced when the `async` method ends before its first suspension. Details below. | ⚠ #78 |

### X7 in detail

`thrown` is the `OperationCanceledException` a callback throws, for example `new OperationCanceledException("custom", token)`.

| Case | UniTask flavor | `Awaitable` flavor |
|---|---|---|
| Synchronous overloads | `thrown` | `thrown` |
| Asynchronous overload; the receiver is a value or an already completed task, so nothing was pending before the throw | a **new** `OperationCanceledException`: same `CancellationToken`, default message, base type | `thrown` |
| Asynchronous overload; the task receiver was pending | `thrown` | `thrown` |
| `MapSafe` / `BindSafe`, asynchronous callback that throws before it returns its task: what the handler receives | a **new** instance with the same token, for a value receiver, a completed task receiver and a pending task receiver | `thrown` |
| `MapSafe` / `BindSafe`, asynchronous callback whose task throws `thrown` after a suspension | `thrown` | `thrown` |
| `MapSafe` / `BindSafe`, asynchronous callback whose task has already failed with `thrown` when the callback returns it | a **new** instance with the same token, for every receiver | `thrown` |
| `MapSafe` / `BindSafe`, an asynchronous overload whose handler throws `thrown`: what the caller's task throws | `thrown` when the callback's task was pending, or, with a synchronous callback, when the task receiver was; otherwise a **new** instance with the same token | `thrown` |
| `TapSafe` with an asynchronous action; `Result.Of(Func<Task<T>>)`: what the handler receives | `thrown` | `thrown` |
| `MapSafe` / `BindSafe` / `TapSafe` on a task receiver with a synchronous callback | `thrown` | `thrown` |
| A task that was canceled without an exception (`SetCanceled()`) | a new `OperationCanceledException`, token `None` | a new `OperationCanceledException`, token `None` |

Why:

- An `async UniTask` method that ends with an exception before its first suspension returns `UniTask.FromException(ex)`. For an `OperationCanceledException` this is `UniTask.FromCanceled(ex.CancellationToken)`, and awaiting it creates a new exception. After a suspension the stored instance is rethrown.
- Until 1.6.0, `MapSafe` and `BindSafe` passed `async () => await asyncSelector(result.Value)` to `Result.Of`. That lambda ends before it suspends when the callback throws or returns a task that has already failed, so the handler saw the converted exception; and `Result.Of`, which had not suspended either, converted an exception of the handler. Since #99 (1.7.0) they call the callback inside their own `try`, with no lambda; when a callback fails without suspending, its exception goes through `UniTask.FromException` before the handler sees it, and an exception of the handler leaves through `UniTask.FromException` too (`FailedBeforeSuspension` in `ResultExtensions.MapSafe.cs`), so each row above is what 1.6.0 gives. `TapSafe` and `Result.Of` invoke the callback inside their own `try`.
- Since #82 (1.7.0), on Unity's Mono and IL2CPP, each of the 22 UniTask overloads listed in `ReceiverStateTests` (A1 names them) whose task receiver has already succeeded runs the callback in its non-`async` entry and returns `UniTask.FromException` when it throws, as the builder does before a suspension, so the rows above still hold. `MapSafe` and `BindSafe` with an asynchronous callback do there what their `async` core does after its await, with `FailedBeforeSuspension`; a callback's task that is still pending is awaited by a private `async` method, as the core would await it. CoreCLR compiles the `async` methods as they were before #82 instead, with 1.6.0's behaviour (the fast path costs a pending receiver more there than it saves a completed one); `tests/NOPE.Tests` runs the suite against the fast path and `tests/NOPE.Tests.NoFastPath` against the `async` methods. A receiver that was already awaited is undefined input; in both shapes reading its status throws inside the method, so the returned task faults and no callback runs (`Assets/Tests/Regression/Issue82_ConsumedReceiverTests.cs`).
- `UnityEngine.Awaitable` stores the exception of an `async` method and rethrows it.
- The rows "after a suspension" and "the task receiver was pending" are about a task that an `async` method returns. A task completed with `UniTaskCompletionSource.TrySetException(thrown)` already gives a new instance when it is awaited; that is UniTask's behavior, not NOPE's. So the kit's `ManualUniTask.SetException` keeps the instance it is given, as the task of an `async` method does after a suspension ([test-architecture.md §5.1](test-architecture.md)).

Exceptions of any other type keep their instance in every case (A1, S4).

Verified by `X7_Cancellation_UniTask_TheInstanceIsReplaced_UnlessTheMethodHasSuspended_Issue78` and `X7_Cancellation_Awaitable_TheThrownInstanceIsKept_WhetherOrNotTheMethodHasSuspended_Issue78` in [`Suite/Contract/ExplicitExceptionTests.cs`](../../Assets/Tests/Suite/Contract/ExplicitExceptionTests.cs), which also check what the handlers of `MapSafe`, `BindSafe`, `TapSafe` and `Result.Of` receive; the `MapSafe` and `BindSafe` rows in every overload and input state by `*_X7_WhatTheHandlerReceivesForACancellation_InEveryOverloadAndInputState_Issue78` and `*_X7_AHandlerThatThrowsACancellation_CancelsTheTask_InEveryOverloadAndInputState_Issue78` (both flavors) in [`Suite/Result/MapSafeTests.cs`](../../Assets/Tests/Suite/Result/MapSafeTests.cs) and [`BindSafeTests.cs`](../../Assets/Tests/Suite/Result/BindSafeTests.cs), written against 1.6.0's code before #99 changed it; before #63 by the prototype's probes and a 38-case report run before the probes were written. Results: identical on .NET 9 (UniTask 2.5.10), Unity 6000.0.85f2 Mono and Unity 7000.0.0a23 CoreCLR (UniTask 2.5.11) for the UniTask flavor; identical on Unity 6000.0.85f2 Mono and Unity 7000.0.0a23 for the real `UnityEngine.Awaitable`.

## 9. Differences between the flavors

- Behavior: X1 and X7.
- Parameter names: 32 of the 129 asynchronous signatures use different parameter names, so named arguments are not portable between flavors: `selectorAsync` / `selectorAwaitable`, `binderAsync` / `binderAwaitable`, `resultSelectorAsync` / `resultSelectorAwaitable`, `predicateAsync` / `predicateAwaitable`, `actionAsync` / `actionAwaitable`, `onSuccessAsync` / `onSuccessAwaitable`, `onFailureAsync` / `onFailureAwaitable`, `conditionAsync` / `conditionAwaitable`, `errorSelectorAsync` / `errorSelectorAwaitable`, `asyncFunc` / `awaitedFunc` (#62).
- **Changed in 1.5.0 by #46.** Before: both defines together do not compile (8 × CS0121 inside `MapSafe` / `BindSafe`). After: the package compiles with both defines; the behavior of every overload is unchanged (the single-define assemblies have identical IL). With both defines, an `async` lambda in user code is ambiguous (CS0121) when no other argument picks the backend, and then needs an explicit return type (§10). With `NOPE_AWAITABLE` alone the runtime compiles, the legacy tests and the sample do not (#55).
- An `Awaitable` may be awaited once and is pooled afterwards. The library awaits each input at most once (A5), so this never shows; a test must not touch an `Awaitable` after handing it over.

## 10. Overload resolution notes

These are compile-time properties of the 1.4.1 signatures, recorded because tests and samples run into them.

- A lambda whose body only throws (`x => throw …`) and a `null` literal are ambiguous between the synchronous and the task-returning overload of the same method (CS0121, or CS0411 when type arguments are inferred). Pass a typed delegate. The exception is a lambda that only throws given to `Tap` or `TapError`: it binds the task overload, because it fits a callback with a return type better than an action (`Tap(x => throw …)` binds `Tap(Func<T, UniTask>)`).
- `Result<T, T>` cannot use the implicit conversions (CS0457).
- `Combine` / `CombineValues` with two to five arguments of one type bind to the fixed-arity overloads (§5).
- An error argument never competes with a delegate in the same position (positioning.md §7.3, rule 7; #91). `Ensure` with an error factory is `EnsureWith`, and `ToResult`, `SuccessIf` and `FailureIf` have no factory overload, so `Ensure(predicate, null)`, `Ensure(predicate, default)` and the same forms of the three others keep binding to the error overload for a `string`, enum or struct error, and an error type that is itself a delegate is stored, never invoked. `Suite/Contract/OverloadPinTests.cs` pins each call to its overload's return type. A user's own `TapError`, `Check`, `EnsureWith` or `GetValueOrDefault` extension on `Result` competes with NOPE's (#91) as a user's own `Deconstruct` does (§2): the compiler searches outward from the call, at each level the namespace's own types first and then the `using` directives of that namespace block, and the first level with an applicable method of the name decides. So a user's own keeps binding when it is declared in the caller's namespace, in an enclosing namespace, in the global namespace, or in a namespace imported inside the caller's `namespace` block, with `using NOPE.Runtime.Core.Result;` at the top of the file (`Suite/Result/UserParityHelperInScopeTests.cs` runs the first in every suite). One with NOPE's parameters imported at the same level as `NOPE.Runtime.Core.Result`, also by `using static`, makes the call CS0121. Three layouts bind to NOPE's method without an error or a warning at the call. First, a `using NOPE.Runtime.Core.Result;` inside the caller's `namespace` block finds NOPE's before a user's own of an enclosing namespace, of the global namespace or of a file-level `using`; with NOPE's `using` at the top of the file instead, the first two keep binding and the third is CS0121. A `using` after a file-scoped `namespace` declaration (C# 10 and later) belongs to that namespace and acts as one inside its block. Second, at the same level, a user's own that takes the call only with the default value of an optional parameter or as a `params` array loses to NOPE's, which takes the arguments as written; `GetValueOrDefault()` is CS0121 when both methods need a default value. Third, at the same level, a user's own whose receiver is `this in Result<T, E>` loses to NOPE's in every call, `GetValueOrDefault()` included: for an argument without `in`, a parameter passed by value is the better one. A user's own that is called as a static method (`UserHelpers.TapError(result, …)`) is never affected. [`ParityOperatorBindingTests`](../../dotnet/tests/NOPE.Analyzers.Tests/ParityOperatorBindingTests.cs) pins each layout at C# 9 on Roslyn 3.8, 4.3 and 5.6, except the file-scoped form, which needs C# 10.
- The state-passing overloads (#81) have exactly one parameter more than every other overload of their names, so no call of NOPE's existing API binds to one. `Ensure(state, predicate, error)` keeps the error as a value: a `null`, `default`, enum or delegate error is the error, never the state or a factory; a delegate or `CancellationToken` state reaches the callback and is never invoked. `Maybe`'s error factory is `ToResultWith(state, errorFactory)`, not a `ToResult` overload, by rule 7. `Suite/Contract/OverloadPinTests.cs` pins these; `Assets/Tests/BothDefines/BothDefinesCallSites.cs` pins 102 calls with both defines in `StatePassing()`: each overload with a lambda, a static lambda, a method group, a `ValueTuple`, a `CancellationToken` and a typed `null` state; `Reserved()` pins 20 more (next item). A user's own extension that takes a state the same way (say `Map(state, selector)` on `Result`), or a user's own `ToResultWith` on `Maybe`, had no NOPE method of that shape to compete with before #81; now it competes with NOPE's as a user's own `TapError` does (the item above): with NOPE's parameters it keeps binding where the compiler finds it first, it makes the call CS0121 imported at the same level (also when it takes the receiver as `this ref`), and in the same three layouts the call binds to NOPE's method without an error or a warning. A fourth layout is new with #81: a helper whose state parameter has a concrete type (a class, an interface, `object`, `long`), the shape such a helper had before, is never CS0121 at the same level. An argument of exactly that type keeps the helper, which is less generic; an argument that needs a conversion (a subclass, an interface's implementation, anything for `object`, an `int` for `long`) binds NOPE's overload, which infers `TState` as the argument's own type (an identity conversion), without an error or a warning. Found first, the helper keeps every call. The remedies: call the helper with its own parameter names, rename it, or call it as a static method. A helper whose callback returns a task (`Tap(this Result<T, E> result, CancellationToken token, Func<T, CancellationToken, UniTask> action)`, written to pass a token before NOPE took a state) meets the overloads reserved for #105 (next item) instead of the synchronous ones: in the three layouts, and in the fourth with an argument that needs a conversion, the call is CS0619 ("Reserved for #105: …", whose message names the same remedies), not a silent change; a generic helper of the reserved shape imported at the same level makes it CS0121. [`StateOverloadBindingTests`](../../dotnet/tests/NOPE.Analyzers.Tests/StateOverloadBindingTests.cs) pins each layout with `Map`, for the 16 overloads that add a parameter to an existing name, and `ToResultWith`, the one new name, and the fourth with a class, an interface, `object` and `long` state, each with an exact and a converted argument, at C# 9 on Roslyn 3.8, 4.3 and 5.6; `ReservedStateOverloadTests` pins a helper whose callback returns a task in the first and the fourth layout.
- **The overloads reserved for #105.** A callback that returns a task, given with a state, would bind a synchronous state overload, with `async` or without, for the 10 of the 17 whose callback returns a type parameter or nothing: `Map(state, async (x, s) => …)` would return `Result<Task<T>, E>`, `Match` and `Finally` the callbacks' task, `MapError` and `ToResultWith` a `Result` whose error is the task, and `Tap` and `TapError` would run an `async` lambda as `async void` and drop the task of a lambda without `async`. #105's asynchronous state overloads would then take those calls over and change what they do without a diagnostic, which #105's own criterion and the 1.x rule forbid. So each backend declares #105's shapes for those 10 operators now (`Map`, `Tap`, `Match`, `MapError`, `Finally`, `TapError` on `Result`; `Map`, `Tap`, `Match`, `ToResultWith` on `Maybe`): the state after the receiver, callbacks `(value, state)` that return `UniTask` or `UniTask<T>` (`Awaitable`, `Awaitable<T>`), the return types of the asynchronous overloads without a state (`ToResultWith`, which has none, returns the task of a `Result`), `[Obsolete(…, error: true)]`, `[EditorBrowsable(Never)]` (hidden from completion where the IDE reads NOPE as a compiled assembly, the default for an OpenUPM or git install; a project generated for the package's sources lists them), a body that throws `NotSupportedException`, generated from the #101 templates. Such a call binds the reserved overload and is CS0619. With both backends an `async` lambda, or a lambda that only throws, fits both reserved overloads and is CS0121, as for the overloads without a state; a lambda that returns a `UniTask` or an `Awaitable` is CS0619. A lambda that only throws, given to `Tap` or `TapError` (expression or block), binds the reserved overload too, because it fits a callback with a return type better than an action, as `Tap(x => throw …)` binds `Tap(Func<T, UniTask>)`. Synchronous lambdas, method groups, typed `null` states and typed `null` callbacks bind the synchronous overloads; an untyped `null` callback (`Tap(state, null)`) no longer compiles, as `Tap(null)` does not. Not reserved: `Finally(state, …)` with a callback that returns a task without a result binds the synchronous overload with the task as `TOut`, as `Finally` without a state does, which has no such overload either. #105 replaces the reserved overloads with its own, with the same parameter names, and no call that compiles silently changes its binding. Some become CS0121, as their forms without a state are today, when #105 adds the asynchronous twins of the other state overloads: an untyped `null`, a `default` or a lambda that only throws, passed with a state to `Ensure`, `OrElse` or `Where`, or to `Bind`, `Check` or `Maybe`'s `Bind` with explicit type arguments. Pass a typed delegate. #105 adds no `Match` state overload with one synchronous and one asynchronous callback (recorded on #105), so a `Match` with a state and an untyped `null` callback keeps its binding, and so does one whose `TResult` is inferred as `object` from a task and a value. Already CS0121 with one backend: `Map` with explicit type arguments and an untyped `null` or a lambda that only throws, which fits both the synchronous and the reserved overload. Two forms choose the synchronous overload for a callback that returns a task, as the overloads without a state do, and #105 does not change them: named arguments with the synchronous parameter names (`selector:`, `action:`, `onSuccess:` and `onFailure:`, `errorSelector:`, `onValue:` and `onNone:`, `errorFactory:`; the reserved overloads are named as #105's, `asyncSelector`, `asyncAction` and so on, except `Finally`, whose `finalFunc` is the same, so its named form is CS0619), and explicit type arguments. With the Awaitable backend, a callback that returns an `Awaitable<T>` given to `Tap` or `TapError` binds the synchronous overload and its task is dropped, because `Awaitable<T>` does not convert to `Awaitable` (`UniTask<T>` converts to `UniTask`, so with UniTask the call is CS0619); `Tap` without a state does the same, and #105 does not change it. A member that is itself `[Obsolete]` can call them (C# does not report obsolete uses there); they throw. Pins: [`Suite/Contract/ReservedOverloadTests.cs`](../../Assets/Tests/Suite/Contract/ReservedOverloadTests.cs) (per backend, the 10 reserved overloads are the only members obsolete as errors, hidden, with the #105 message, and each call of one, from an obsolete test, binds it by its return type and throws); [`ReservedStateOverloadTests`](../../dotnet/tests/NOPE.Analyzers.Tests/ReservedStateOverloadTests.cs) (UniTask alone: 26 calls are CS0619, the 10 with a lambda that returns a task, the 10 with an `async` lambda, a statement, a chain and 4 lambdas that only throw; 16 synchronous calls bind the synchronous overloads; a user's own helper whose callback returns a task, in the first and the fourth of the layouts above, is CS0619, its own parameter names and a static call keep it, and a generic helper of the reserved shape at the same level is CS0121); `BothDefinesCallSites.cs` (`Reserved()`: 20 bindings, two per operator; `ReservedProbe()`: 22 CS0619 and 14 CS0121 in the probe build). The 36 call forms of the existing API that the review of #211 compiled (named arguments, method groups, delegate-typed values, `in` receivers) bind as on develop, with UniTask alone and with both backends. The other seven state overloads expect a `bool`, a `Result` or a `Maybe` from the callback and do not compile with a task-returning lambda.
- With both `NOPE_UNITASK` and `NOPE_AWAITABLE` defined (supported since 1.5.0, #46), an `async` lambda converts equally well to `Func<…, UniTask<T>>` and `Func<…, Awaitable<T>>`. It is ambiguous (CS0121) exactly when no other argument picks the backend: an overload whose receiver is a plain `Result<T,E>` / `Maybe<T>` (for example `Map`, `Bind`, `Match`), a plain `IEnumerable<T>` / `IEnumerable<Maybe<T>>` source (`TryFirst` / `TryLast` with an async predicate, `Choose` with an async selector), and the static factories `Result.Of`, `Result.SuccessIf`, `Result.FailureIf`. With a task receiver (`UniTask<…>` or `Awaitable<…>`) only that backend's overloads apply, so an `async` lambda compiles (`UniTask<Result<int,string>>.Map(async x => …)` binds to the UniTask overload). A non-`async` lambda that returns a task, a method group or a typed delegate always resolves.

## 11. Issues that decide the marked behaviors

| Issue | Behavior | Labels |
|---|---|---|
| #46 | Both defines together do not compile (changed in 1.5.0: compiles) | `bug` |
| #51 | `ParamName` of asynchronous collection overloads (resolved in 1.5.0) | `bug` |
| #55 | `NOPE_AWAITABLE` alone: tests and sample do not compile | `bug` |
| #58 | UniTask `OrElse` with a synchronous receiver throws synchronously; the `Awaitable` twin returns a faulted task | `bug`, `breaking-change`, `needs-approval` |
| #59 | Cancellation is converted into a failure by `Result.Of`, `MapSafe`, `BindSafe`, `TapSafe` | `breaking-change`, `needs-approval` |
| #60 | `Or` / asynchronous `Combine` leave input tasks un-awaited | `bug` |
| #61 | Synchronous `Choose` validates lazily and differs from the eager asynchronous `Choose` (argument checks at the call since 1.5.0; lazy / eager difference unchanged) | `bug` |
| #62 | Inventory of API and behavior quirks pinned by this contract (null → `None`, messages, parameter names, generic parameter order, `Unit`, `ToString`) | `design`, `breaking-change`, `needs-approval` |
| #78 | UniTask flavor: a thrown `OperationCanceledException` is replaced by a new instance unless the method has suspended; `MapSafe` / `BindSafe` hand a copy to the handler | `bug`, `breaking-change`, `needs-approval` |

## 12. Analyzers (added by #146)

The package ships `Runtime/Analyzers/NOPE.Analyzers.dll` with two diagnostics. They are not members of the runtime API, so they have no row in §2 to §7; these sentences are their contract. Each one is asserted by a test in `dotnet/tests/NOPE.Analyzers.Tests`, which runs the shipped assembly on the three compilers Unity brings (Roslyn 3.8.0, 4.3.1, 5.6.0). The ones marked **U** are also asserted in Unity by the probe assemblies in `Assets/Tests/AnalyzerProbe` (compile log and EditMode tests).

### Both rules

- **AN1. Reach.** A rule reports only in a compilation that references an assembly named `NOPE.Runtime` (case-sensitive) that declares `NOPE.Runtime.Core.Result.Result<T, E>`. Everywhere else it registers no action and reports nothing: an assembly without that reference, `NOPE.Runtime` itself, an assembly that only references a referencer, and a compilation that declares a type of the same full name itself. **U**
- **AN2. Defaults.** Both rules are in the category `NOPE`. `NOPE001` is a `Warning` and enabled: the compiler prints it, and it is an error under `-warnaserror+`, and under a global config that raises every analyzer diagnostic (`dotnet_analyzer_diagnostic.severity`) or the category `NOPE`. **U** `NOPE002` is `Info` and not enabled: it reports nothing until a setting names it, and then at the severity that setting gives. `-warnaserror+`, `dotnet_analyzer_diagnostic.severity` and `dotnet_analyzer_diagnostic.category-<name>.severity` do not name it and leave it off; a ruleset `<Rule Id="NOPE002" …>`, `dotnet_diagnostic.NOPE002.severity` and `-warnaserror+:NOPE002` do. **U** A line for the category `Reliability` reaches neither rule. **U**
- **AN2a. Set per rule.** A ruleset or a global config that names a rule sets its severity: lowered to `Info`, `NOPE001` prints nothing and is no error under `-warnaserror+` **U**; a line that names `NOPE001` wins over a line for every analyzer diagnostic; `-warnaserror-:NOPE001` keeps it a warning under `-warnaserror+`; `-nowarn` and the action `None` remove a rule's findings. Turned on as a warning, `NOPE002` is an error under `-warnaserror+`; turned on at `Info`, it is not.
- **AN3. Suppression.** `#pragma warning disable` and `[SuppressMessage]` suppress a finding, also one that would be an error. **U** Generated code is not analyzed.
- **AN4. Load.** The assembly references Microsoft.CodeAnalysis 3.8.0, `System.Collections.Immutable` and `netstandard`, nothing else; its analyzers run concurrently.
- **AN5. Code with errors.** The rules run on code that does not compile and do not throw there. A name that does not resolve is never taken for the type it is spelled like (`Task`, `Exception` without their `using`), and a statement next to an error, or one that lacks its semicolon, is reported as usual.

### `NOPE001`: a result is ignored

- **AN6. Reported** when an expression statement is a call, an `await` or a `?.` call whose value is a `Result<T, E>`, or a `Task<…>`, `ValueTask<…>`, `UniTask<…>` or `Awaitable<…>` of one, nested to any depth; also through `Nullable<…>` and through what `ConfigureAwait` returns, awaited or not, and through any awaitable whose `await` yields one. The callee does not matter (method, interface member, delegate, local function, extension method in a chain), and neither does the place of the statement: an expression-bodied `void` member, a lambda converted to a delegate without a return value (`onClick.AddListener(() => Save())`), a top-level statement, a constructor, an accessor. **U**
- **AN7. Place and message.** The finding covers the dropped expression, without the semicolon. The message names the constructed result type and the member the value came from (`await SaveAsync().ConfigureAwait(false)` names `SaveAsync`).
- **AN8. Not reported:** `_ = call`; an assignment; a `return`; an argument; a chain whose last call returns something that is not a result (`Match`, `TryGetValue`); a lambda that returns the result; `Forget()` on a `UniTask`. **U**
- **AN8a. Not reported, because the statement is never run for its value:** a statement anywhere inside a lambda that becomes an expression tree (a conversion to `Expression<TDelegate>` or, from C# 10, to `LambdaExpression` or `Expression`); the body of a lambda that converts to NUnit's `TestDelegate`, `AsyncTestDelegate` or `ActualValueDelegate<T>`, matched by name and namespace, so a delegate of the same name elsewhere is an ordinary delegate. A lambda for another delegate inside such a test delegate is reported, and so is a statement next to an expression tree. A lambda whose target type is unknown, in code that does not compile, is reported.
- **AN9. Not looked for:** a result inside any other type (a tuple, an array, `Maybe<Result<T, E>>`); a task of a result that is used as a task without a value (`Task t = SaveAsync(); await t;`, a method that returns it as `Task`, `Func<Task>`, `AsUniTask()`), `Task.WhenAll`, an awaiter; `new` expressions; `Maybe<T>`; a type named `Result`, `Task`, `ValueTask`, `UniTask` or `Awaitable` in another namespace or assembly. `await Task.WhenAny(a, b);` on tasks of results is reported, because its value is a task of a result.

### `NOPE002`: a catch swallows cancellation

- **AN10. Reported** on a catch clause without a `when` filter whose type is `System.Exception` (also through an alias) or absent, when its `try` block awaits (`await`, `await foreach`, `await using`, at any depth, but not inside a lambda or a local function), no earlier clause of the same `try` takes every cancellation, and its block neither rethrows nor looks at cancellation. **U** A block that throws another exception (`throw new LoadException(e)`) is reported: it turns the cancellation into a failure.
- **AN11. Takes every cancellation:** an earlier clause that catches `System.OperationCanceledException`, `SystemException` or `Exception` without a filter, or with the filter `e is OperationCanceledException` on the caught exception (also `e is OperationCanceledException name`, and as one side of an `||`). A clause that takes only some does not count: `catch (TaskCanceledException)`, a filter for a derived type, any other filter (`when (token.IsCancellationRequested)`, `when (false)`, a negated test), a narrower type with a cancellation filter, and a later clause.
- **AN12. Rethrows or looks at cancellation.** Rethrows: `throw;`, `throw e;` with the caught exception, a throw of an `OperationCanceledException` or of a type derived from it, a call of `ExceptionDispatchInfo.Throw`. Looks at cancellation: the block names `OperationCanceledException` itself, reads `IsCancellationRequested` or calls `ThrowIfCancellationRequested` on a `CancellationToken` or a `CancellationTokenSource`, or calls UniTask's `IsOperationCanceledException()`. None of these counts inside a lambda or a local function of the block; a throw inside a `try` statement of the block does not count; a derived type (`TaskCanceledException`) and `nameof(OperationCanceledException)` are not a look at cancellation, and neither are members of the same names on other types. A rethrow under a condition counts: the rule does not judge conditions.
- **AN13. Place.** The finding covers the `catch` keyword. Each `try` statement is judged on its own, also when it is nested in another `try`, `catch` or `finally`.
- **AN14. Not reported:** a catch with any `when` filter; a narrower catch (`catch (IOException)`; also `catch (SystemException)`, which swallows cancellation too and is a known gap); a type named `Exception` in another namespace; a `try` block whose only awaits are in its `catch` or `finally`, or inside a lambda or a local function; a `foreach` or `using` without `await`. **U**

## 13. Unity adapters (added in #147)

Namespace `NOPE.Runtime.UnityKit`, assembly `NOPE.Runtime`. Every type and extension method of this section is in that namespace and nowhere else: the 1.x namespaces get no new extension method, so a user's own `ToResult(this UnityWebRequest)` keeps binding (compile tests `Suite/Adapters/UserToResultInScopeTests.cs` and `UserToResultImportedTests.cs`). No namespace segment is named `Unity`, so the root namespace `Unity` still resolves in code under `NOPE.Runtime` (compile test `Suite/Adapters/RootUnityNamespaceTests.cs`). Design: [docs/design/09-unity-adapters.md](../design/09-unity-adapters.md). `NopeError` compiles in every build; `NopeJson` needs `com.unity.modules.jsonserialize` (`NOPE_JSONSERIALIZE_SUPPORT`), `NopeWebRequest` needs `com.unity.modules.unitywebrequest` (`NOPE_WEBREQUEST_SUPPORT`); both defines come from the `versionDefines` of `NOPE.Runtime.asmdef`. Tests: [`Suite/Adapters/`](../../Assets/Tests/Suite/Adapters/), [`Suite/Allocation/AdapterAllocationTests.cs`](../../Assets/Tests/Suite/Allocation/AdapterAllocationTests.cs) and the request smoke tests in [`Suite/UnitySmoke/`](../../Assets/Tests/Suite/UnitySmoke/). On .NET the requests and `JsonUtility` are the doubles of `dotnet/src/UnityEngine.ModuleDoubles`; the smoke tests run real requests (a `file://` URL, an empty file, a refused loopback port, a loopback server answering 404, 204 or never) in Unity, never over the internet.

### `NopeError` and `NopeErrorKind`

| Member | Behavior |
|---|---|
| `NopeErrorKind` | `None = 0`, `ConnectionError = 1`, `ProtocolError = 2`, `DataProcessingError = 3`, `EmptyJson = 4`, `InvalidJson = 5`. The numbers are stable. No adapter returns `None`; it is the kind of `default(NopeError)`. |
| `new NopeError(kind, message, responseCode = 0)` | Stores the three values. |
| `Kind`, `ResponseCode` | The stored values. |
| `Message` | The stored message; a `null` message (also of `default(NopeError)`) reads as `""`, never `null`. |
| `Equals(NopeError)`, `==`, `!=` | Equal when kind, response code and message (ordinal, case-sensitive) are equal; `null` and `""` messages are equal. |
| `Equals(object)` | `Equals(NopeError)` for a boxed `NopeError`, otherwise `false`. |
| `GetHashCode()` | Equal for equal errors; depends on all three values. |
| `ToString()` | `"<Kind>: <Message>"`, or `"<Kind> (<ResponseCode>): <Message>"` when the code is not 0, with the code in invariant digits. |

`NopeError` implements `IEquatable<NopeError>`, so `Result<T, NopeError>` compares errors without boxing (zero allocation, asserted).

### `NopeJson`

| Method | Behavior |
|---|---|
| `FromJson<T>(json)` | One leading U+FEFF (byte order mark) is removed first; only then does the text allocate (a copy without it). `null`, `""` or white space (`string.IsNullOrWhiteSpace`) → `Failure(EmptyJson, "The JSON text is null, empty or white space.")`, also for a struct `T` (where `JsonUtility.FromJson<T>` throws `NullReferenceException`). Otherwise `JsonUtility.FromJson(json, typeof(T))`: an object → `Success`; an `ArgumentException` (a syntax error, a root that is not an object, a second BOM, a type `JsonUtility` cannot create: an abstract class, an interface, and in Unity a `ScriptableObject` or `MonoBehaviour`) → `Failure(InvalidJson, <the exception's message>)`; `null` → `Failure(InvalidJson, "JsonUtility produced no object from the JSON text.")`. A type `JsonUtility` does not fill (`int`, `List<int>`, `Dictionary<string, int>`): Unity reports nothing for these today, so the result is a `Success` with the default or an empty collection. That is `JsonUtility`'s behaviour, passed through, not a NOPE guarantee: if a later Unity throws `ArgumentException` for such a type, the result is `InvalidJson` by the rule above (the test that pins today's behaviour is the signal). Other exceptions are not caught. The text (without its BOM) and `typeof(T)` are passed on unchanged. |
| `FromJsonOverwrite<T>(json, objectToOverwrite)` (`T : class`) | A `null` object throws `ArgumentNullException` (`objectToOverwrite`) whatever the text (`JsonUtility` itself ignores it when the text is empty). One leading U+FEFF is removed, as in `FromJson`. `null`, `""` or white space → `Failure(EmptyJson, …)` and the object is not touched. Otherwise `JsonUtility.FromJsonOverwrite`: `Success(objectToOverwrite)`, the same instance, with the fields the text names overwritten and the others kept; an `ArgumentException` → `Failure(InvalidJson, <message>)`, the object not touched. Other exceptions are not caught. |

`JsonUtility` cannot report a missing or ill-typed member, so a success says only that the text was parsed. The adapter allocates nothing beyond what `JsonUtility` allocates (asserted to the byte on .NET; `FromJsonOverwrite` with `int` fields allocates nothing in Unity, asserted with a precondition on `JsonUtility` itself).

### `NopeWebRequest`

| Method | Behavior |
|---|---|
| `ToResult(this request)` | `null` → `ArgumentNullException` (`request`). A request that was not sent or has not finished (`result` is `InProgress`) → `InvalidOperationException`. `Success` → `Success(request)`, the same instance. `ProtocolError` → `Failure(ProtocolError, request.error, request.responseCode)`; `DataProcessingError` → `Failure(DataProcessingError, …)`; `ConnectionError` and any other value → `Failure(ConnectionError, …)`. Never disposes the request. Zero allocation on .NET; zero on success in Unity. |
| `GetTextUniTask(url, ct)` / `GetTextAwaitable` | `async`: argument errors and cancellation surface through the task (A1). `null` url → faulted with `ArgumentNullException` (`url`), checked before the token. A token cancelled before the call → canceled task with that token, completed synchronously, no request created. Otherwise creates `UnityWebRequest.Get(url)`, sends it, and stays pending until Unity completes the operation (it completes synchronously only when the operation is already done after `SendWebRequest`). Then: the token cancelled meanwhile → canceled (cancellation wins over a response that has arrived); otherwise `ToResult`'s failure, or `Success(downloadHandler.text)`. The request is disposed on every path once the operation has completed. |
| `GetBytesUniTask` / `GetBytesAwaitable` | As `GetText*`, with `Success(downloadHandler.data)`, or `Success` of an empty array when Unity's `data` is `null` (no byte arrived: a 204, a 304, a 200 with no body, an empty file). Never `Success(null)`. |
| `SendUniTask(request, ct)` / `SendAwaitable` | As `GetText*` for a request the caller created: `null` → faulted (`request`); a cancelled token → canceled, the request not sent; a request sent before → faulted with Unity's `InvalidOperationException`; success → `Success(request)`, the same instance. Never disposes the request, so after a failure its response body and headers stay readable. |
| Unity's exceptions (all six) | Not caught: `UriFormatException` from `UnityWebRequest.Get` for a URL Unity cannot parse, and `InvalidOperationException` from `SendWebRequest` (plain HTTP to a host that is not a loopback address when the player settings do not allow HTTP) fault the task. `GetText*` / `GetBytes*` dispose their request on that path too. |
| Cancellation in flight (all six) | The token's cancellation aborts the request (`UnityWebRequest.Abort`) and the task stays pending until Unity completes the aborted operation; then it is canceled with the token, never a failure value. On the thread of the caller's `SynchronizationContext` (or without one) the abort runs at once; from another thread it is posted to that context, and a posted abort that arrives after the request has completed does nothing (also when another request already waits in the pooled wait object). A cancellation after the task completed does nothing. |
| Waiting | One handler on `AsyncOperation.completed` per request, from a per-thread pool; no `PlayerLoop`, no `Awaitable.FromAsyncOperation`, no UniTask `UnityWebRequest` integration. On .NET the UniTask flavor allocates exactly what the raw calls (create, send, read, dispose) allocate (asserted to the byte). |
