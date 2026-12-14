# Async Support

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/async.md) · [日本語](ja/async.md) · [中文](zh-CN/async.md)</sub>

## NOPE_UNITASK or NOPE_AWAITABLE

If you define **`NOPE_UNITASK`**, we add `UniTask<Result<T,E>>` / `UniTask<Maybe<T>>` overloads for Map/Bind/etc.  
If you define **`NOPE_AWAITABLE`** (Unity6+), we add `Awaitable<Result<T,E>>` / `Awaitable<Maybe<T>>` overloads.

Scripting define symbols are stored per build target (Player Settings → *Other Settings* → *Scripting Define Symbols*). A project that defines `NOPE_UNITASK` for Standalone loses the async overloads when it switches to Android, and its build stops with compiler errors on the async calls. Define the symbol for every build target you ship ([K-1](../../../docs/design/03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)). The Editor warns when the active build target lacks a symbol that another target defines ([Defines](getting-started.md#defines)).

## Using both defines

Defining `NOPE_UNITASK` and `NOPE_AWAITABLE` together is supported. Many async overloads then exist twice, once for `UniTask` and once for `Awaitable`, and an `async` lambda has no return type of its own. When nothing else in the call picks the backend, C# cannot choose and reports CS0121 ("The call is ambiguous"). That happens when the `async` lambda is passed:

- to a method on a plain `Result<T, E>` or `Maybe<T>` (`Map`, `Bind`, `Tap`, `Match`, ...),
- to a method on a plain sequence (`TryFirst` / `TryLast` with an async predicate, `Choose` with an async selector),
- to a static factory: `Result.Of`, `Result.SuccessIf`, `Result.FailureIf`.

On a task receiver the backend is already chosen, so `async` lambdas compile as usual: `uniTaskResult.Map(async x => await LoadAsync(x))` binds to the `UniTask` overload.

What binds where, with both defines (#159). Measured with the compilers of Unity 6000.0.85f2 (Roslyn 4.3.1) and of the .NET SDK at C# 9, which print the same messages; the Unity 7 alpha's compiler (7000.0.0a23, Roslyn 5.6.0) reported the same 37 locations at C# 9 and at its default C# 14 (before 1.7.0 added `TapError` and `Check`, whose 2 have the same shape). [`Assets/Tests/BothDefines/BothDefinesCallSites.cs`](../../../Assets/Tests/BothDefines/BothDefinesCallSites.cs) holds 598 call sites of every callback-taking async operator family, for the rows and receivers of this table: 559 that compile, each pinned to the overload it binds to, and the 39 that are CS0121. CI compiles it and checks both:

| Argument | On a plain `Result<T, E>`, `Maybe<T>` or sequence, or a static factory | On `UniTask<Result<T, E>>`, `UniTask<Maybe<T>>`, ... | On `Awaitable<Result<T, E>>`, `Awaitable<Maybe<T>>`, ... |
|---|---|---|---|
| `async x => ...` | **CS0121** | `UniTask` overload | `Awaitable` overload |
| a method group, `LoadAsync` | the flavour `LoadAsync` returns | `UniTask` overload ¹ | `Awaitable` overload ¹ |
| a lambda that returns a task without `async`, `x => LoadAsync(x)` | the flavour it returns | `UniTask` overload ¹ | `Awaitable` overload ¹ |
| a synchronous lambda, `x => x + 1` | the synchronous overload | `UniTask` overload | `Awaitable` overload |

¹ When it returns the receiver's flavour. A callback of the other flavour is never ambiguous, with one define or two, but it does not reach an async overload either: `uniTaskResult.Map(x => LoadAwaitable(x))` binds to the synchronous `Map` and returns `UniTask<Result<Awaitable<T>, E>>`, `uniTaskResult.Tap(x => SaveAwaitable(x))` binds to `Tap(Action<T>)` and never awaits the `Awaitable`, and `Bind` does not compile. The calls of this footnote were measured once (56 bind to a synchronous overload, 84 do not compile) and are not in the call-site file: CI does not check them.

With two callbacks (`Match`, `SelectMany`), one `async` lambda is enough when the other callback is synchronous or is also an untyped `async` lambda: `result.Match(async x => await LoadAsync(x), e => "")` is CS0121 too. When the other callback already names a flavour (a method group, or a lambda that returns a task without `async`), the call binds to that flavour and compiles: with `UniTask<string> FallbackAsync(string error)`, `result.Match(async x => await LoadAsync(x), FallbackAsync)` binds to `UniTask`. A CS0121 names both candidates, for example:

```
error CS0121: The call is ambiguous between the following methods or properties: 'ResultExtensions.Map<TOriginal, TNew, E>(Result<TOriginal, E>, Func<TOriginal, UniTask<TNew>>)' and 'ResultExtensions.Map<TOriginal, TNew, E>(Result<TOriginal, E>, Func<TOriginal, Awaitable<TNew>>)'
```

In the ambiguous cases, give the compiler the return type in one of these ways:

```csharp
result.Map(async x => await LoadAsync(x));             // CS0121 with both defines

result.Map(x => LoadAsync(x));                         // OK: the lambda returns UniTask<T> (or Awaitable<T>)
result.Map(LoadAsync);                                 // OK: method group
result.Map((Func<int, UniTask<string>>)(async x =>     // OK: explicit delegate type
    await LoadAsync(x)));
Func<int, UniTask<string>> load = async x => await LoadAsync(x);
result.Map(load);                                      // OK: a typed local (or a local function)
```

With only one of the two defines, `async` lambdas work as usual. NOPE never defines `NOPE_AWAITABLE` for you.

## Sync ↔ Async bridging

```csharp
// syncResult + asyncBinder
public static async UniTask<Result<TNew>> Bind<T,TNew>(
   this Result<T> result,
   Func<T, UniTask<Result<TNew>>> asyncBinder);

public static async Awaitable<Result<TNew>> Bind<T,TNew>(
   this Result<T> result,
   Func<T, Awaitable<Result<TNew>>> asyncBinder);
```

So you can seamlessly chain a synchronous step into an async step. Similarly, we have **asyncResult + sync transform** overloads.

`Map`, `Bind`, `Tap`, `Ensure` and `Match` of `Result` also take a state in these shapes, so a step that needs context, a `CancellationToken` included, can take it without a closure: [Pipelines that need context](result.md#6-pipelines-that-need-context). `OrElse`, `TapError` and `Check` of `Result`, and `Map`, `Bind`, `Tap` and `Match` of `Maybe`, take a state with a callback that returns a task, on a plain receiver and on a task receiver.

## Error handlers off the main thread (NOPE_AWAITABLE)

NOPE does not switch threads for you. With `NOPE_AWAITABLE`, the error handler of a `*Safe` method or of `Result.Of` whose callback returns an `Awaitable` runs here (#196):

| Method | The error handler runs |
|---|---|
| `MapSafe`, `BindSafe` | on the kind of thread, main or background, that started the call (with a pending `Awaitable<Result>` receiver: the kind on which the receiver resumed it) |
| `TapSafe`, `Result.Of` | where the callback's `Awaitable` completes: on a worker thread when a worker completes its `AwaitableCompletionSource` |

In both cases the code after `await` runs on the kind of thread that started the call. Most of the Unity API can only be called on the main thread and throws `UnityException` elsewhere, so keep Unity out of a `TapSafe` or `Result.Of` handler and use it after the `await`:

```csharp
// LoadOnWorker returns an Awaitable<string> that a worker thread may complete.
var text = await Result.Of(LoadOnWorker, ex => ex.Message);   // the handler may run on that worker
var shown = text.TapError(error => label.text = error);        // the main thread again, if the call started there
```

Or make the callback an `async` method: Unity then runs the handler on the kind of thread that called the callback.

```csharp
Func<Awaitable<string>> load = async () => await LoadOnWorker();
var text = await Result.Of(load, ex => { label.text = ex.Message; return ex.Message; });
```

With `NOPE_UNITASK`, every handler runs where the awaited task completes ([returning to the main thread](when-cfe-is-better.md#you-rely-on-returning-to-the-main-thread)). The rule for each overload: [behavior contract, A6a](../../../docs/testing/behavior-contract.md#asynchronous-overloads).

## Cancellation: failure or cancellation

`Result.Of`, `MapSafe`, `BindSafe` and `TapSafe` turn every exception of their callback into a failure. An `OperationCanceledException` is one of them: when the token of a destroyed object cancels a download, the pipeline goes on with a failure, and the error handler has to tell a cancellation from a real error.

To keep the two apart, pass `CatchPolicy.PropagateCancellation` as the last argument:

```csharp
UniTask<Result<Profile, GameError>> LoadAsync(int id, CancellationToken ct) =>
    Result.Of(() => DownloadAsync(id, ct), static _ => GameError.Server, CatchPolicy.PropagateCancellation);
```

- A cancellation of the callback leaves the call. A synchronous overload rethrows it; an asynchronous one returns a canceled task, as `Map` and `Bind` do. The error handler is not called for it.
- Every other exception still becomes a failure through the error handler.
- A cancellation is any `OperationCanceledException`, also a derived one such as `TaskCanceledException`, whatever its token.
- `CatchPolicy.IncludeCancellation` is what the overloads without a policy do, so existing code behaves as before.

Every overload of the four methods has this form, synchronous and asynchronous, with UniTask and with `Awaitable`.

**From `SuppressCancellationThrow()` to a `Maybe` (UniTask).** UniTask's `SuppressCancellationThrow()` returns `(bool IsCanceled, T Result)` instead of throwing. `ToMaybe()` makes a `Maybe<T>` of it: `None` when the task was canceled, otherwise the result.

```csharp
Maybe<Profile> profile = await DownloadAsync(id, ct).SuppressCancellationThrow().ToMaybe();
```

A `null` result is `None` too, as with `Maybe<T>.From(null)`, so `ToMaybe()` cannot tell a canceled task from one that completed with `null`. Where that difference matters, read `IsCanceled` yourself.

## Exceptions: one instance per failure

When a task faults, its `async` method or NOPE's asynchronous operator captures the exception with `ExceptionDispatchInfo`, and awaiting the task rethrows it. On IL2CPP, every such rethrow of the same instance makes its stack trace longer, without bound. Do not keep one exception in a field and throw it on every failure: create one per failure, or return an error value with `Result<T, E>`. [Performance](performance.md#reusing-one-exception-on-il2cpp) has the numbers.
