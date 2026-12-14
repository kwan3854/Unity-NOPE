# Result\<T,E\> Usage

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/result.md) · [日本語](ja/result.md) · [中文](zh-CN/result.md)</sub>

## 1) Creating a Result

```csharp
// Basic success/failure
var r1 = Result<int, string>.Success(100);
var r2 = Result<int, string>.Failure("Oops"); 

// Implicit conversion
Result<int, string> r3 = 10;
Assert.IsTrue(r3.IsSuccess);
Assert.AreEqual(10, r3.Value);

Result<int, string> r4 = "Error";
Assert.IsTrue(r4.IsFailure);
Assert.AreEqual("Error", r4.Error);

var a = 100;
var b = 200;
Result<int, string> r5 = b == 0 ?
    "Divide by zero"
    : 100;
Assert.IsTrue(r5.IsSuccess);
Assert.AreEqual(100, r5.Value);

// If you use a custom error type E:
var r6 = Result<int, SomeErrorEnum>.Failure(SomeErrorEnum.FileNotFound);
```

## 2) Combine / CombineValues

1. **`Combine`**
    - Gathers multiple `Result<T,E>` into a single **“valueless”** `Result<Unit, E>` (only success/failure).
    - If **all** are success → returns Success(). If **any** fail → returns the first error.

   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var combined = Result.Combine(r1, r2);
    
    Assert.IsTrue(combined.IsSuccess);
    Assert.AreEqual(Unit.Value, combined.Value);
    
    var r3 = Result<int, string>.Failure("Fail");
    var combined2 = Result.Combine(r1, r3);
    Assert.IsTrue(combined2.IsFailure);
    Assert.AreEqual("Fail", combined2.Error);
   ```

2. **`CombineValues`**
    - Gathers multiple `Result<T,E>` into a single `Result<(T1,T2,...) , E>` or `Result<T[], E>`.
    - If any fail, returns that error. Otherwise, returns a new combined “value.”

   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var r3 = Result<int, string>.Failure("Fail");
   
    // Combine two results into a tuple
    var combinedTuple = Result.CombineValues(r1, r2);
    Assert.IsTrue(combinedTuple.IsSuccess);
    Assert.AreEqual((2, 3), combinedTuple.Value);
   
    // Combine three results into an array
    var combinedArray = Result.CombineValues(r1, r2, r3);
    Assert.IsTrue(combinedArray.IsFailure);
    Assert.AreEqual("Fail", combinedArray.Error)
   ```

3. **A list of results**
    - `Result.Combine(list)` and `Result.CombineValues(list)` take a `List<Result<T, E>>` or any other `IReadOnlyList<Result<T, E>>`, without `ToArray()`. `CombineValues` returns the values as an array. An array argument still calls the `params` overloads.

   ```csharp
    var results = new List<Result<int, string>> { r1, r2 };
    var values = Result.CombineValues(results); // Success(new[] { 2, 3 })
    var combined = Result.Combine(results);     // Success(Unit.Value)
   ```

## 3) SuccessIf, FailureIf, Of

- **`SuccessIf(condition, successValue, error)`**  
  → “if condition is true → success, else → fail.”
- **`FailureIf(condition, successValue, error)`**  
  → “if condition is true → fail, else → success.”
- **`Of(func, errorConverter)`**  
  → Wrap a try/catch block, returning success if no exception, else fail(error).
- **`Of(func, errorConverter, CatchPolicy.PropagateCancellation)`**  
  → The same, except that an `OperationCanceledException` leaves the call instead of becoming a failure. `MapSafe`, `BindSafe` and `TapSafe` take the policy too: [Cancellation: failure or cancellation](async.md#cancellation-failure-or-cancellation).

```csharp
var x = 10;

var r1 = Result.SuccessIf(() => x > 5, x, "TooSmall");
Assert.IsTrue(r1.IsSuccess);

var r2 = Result.FailureIf(() => x % 2 == 0, 999, "CondFailed");
Assert.IsTrue(r2.IsFailure);
Assert.AreEqual("CondFailed", r2.Error);

var r3 = Result.Of(() => x / 0, ex => $"{ex.Message} Added info");
Assert.IsTrue(r3.IsFailure);
Assert.AreEqual("Attempted to divide by zero. Added info", r3.Error);
```

## 4) Bind, Map, MapError, Tap, Ensure, Match, Finally

- **Bind**: transform `Result<TOriginal,E>` → `Result<TNew,E>` if success, else pass through error.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Bind(x => Result<string, string>.Success($"Value is {x}"));
    
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual("Value is 10", r2.Value);
    
  var r3 = Result<int, string>.Failure("Initial failure");
  var r4 = r3.Bind(x => Result<string, string>.Success($"Value is {x}"));
    
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("Initial failure", r4.Error);
  ```
- **Map**: transform the **value** if success → `Result<U,E>`, no extra error.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Map(x => x + 1);
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(11, r2.Value);
  
  var r3 = Result<int, string>.Failure("Initial failure");
  var r4 = r3.Map(x => x + 1);
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("Initial failure", r4.Error);
  ```
> [!TIP]
> ## Bind vs Map
> ### Map
> Simple transformation on success (T → U)
> ```csharp
> // mapFunc:  int => string
> string mapFunc(int x) => $"Value is {x}";
> 
> var r1 = Result<int, string>.Success(10);
> var r2 = r1.Map(mapFunc);
> 
> // r2 : Result<string, string>
> // Success => "Value is 10"
> ```
> Since `mapFunc` itself returns a string, `Map` internally creates `Result<string, E>.Success(mapFunc(x))`. If `mapFunc` needs to produce an exception or failure, it is not possible (you would have to throw directly, which is outside the Result pattern).
> ### Bind
> Another Result on success (T → Result<U,E>)
> ```csharp
> // bindFunc:  int => Result<string,string>
> Result<string,string> bindFunc(int x)
> {
>   if (x > 5)
>     return Result<string,string>.Success($"Value is {x}");
>   else
>     return Result<string,string>.Failure("x <= 5");
> }
> 
> var r3 = Result<int,string>.Success(10);
> var r4 = r3.Bind(bindFunc);
> 
> // r4 : Result<string,string>
> // Success => "Value is 10"
> ```
> `bindFunc` contains logic to directly produce "success or failure". `Bind` works by "calling `bindFunc` and returning its result (success or failure) if the input is successful", "keeping the existing failure if the input is a failure".

- **MapError**: only changes the error.
  ```csharp
  var r1 = Result<int, string>.Failure("Initial error");
  var r2 = r1.MapError(e => $"Custom: {e}");
  
  Assert.IsTrue(r2.IsFailure);
  Assert.AreEqual("Custom: Initial error", r2.Error);
  
  var r3 = Result<int, string>.Success(10);
  var r4 = r3.MapError(e => $"Custom: {e}");
  
  Assert.IsTrue(r4.IsSuccess);
  Assert.AreEqual(10, r4.Value);
  ```
- **Tap**: run side effect if success.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Tap(x => Debug.Log($"Value = {x}"));
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(10, r2.Value);
  
  var r3 = Result<int, string>.Failure("Initial failure");
  var r4 = r3.Tap(x => Debug.Log($"Value = {x}"));
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("Initial failure", r4.Error);
  ```
- **Ensure**: “if success but fails predicate => become fail(error).”
  ```csharp
  var r1 = Result<int, string>.Success(15);
  var r2 = r1.Ensure(x => x > 10, "too small?");
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(15, r2.Value);
  
  var r3 = Result<int, string>.Success(5);
  var r4 = r3.Ensure(x => x > 10, "too small?");
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("too small?", r4.Error);
  ```
- **TapError**, **Check**, **EnsureWith**, **GetValueOrDefault** (1.7.0): `TapError` runs a side effect on a failure, the mirror of `Tap`. `Check` runs a `Result`-returning step and keeps the original value, or fails with the step's error. `EnsureWith` is `Ensure` whose error is built from the value, only when the predicate fails (an error type that is itself a delegate stays unambiguous: it is a separate name, not an `Ensure` overload). `GetValueOrDefault` returns the value, or the default you pass.
  ```csharp
  var failed = Result<int, string>.Failure("not found");
  var logged = failed.TapError(e => Debug.LogWarning(e)); // logs "not found", returns `failed`

  var id = Result<int, string>.Success(7);
  var checkedId = id.Check(x => Save(x));               // Save returns Result<Unit, string>; keeps 7 or fails with its error

  var big = Result<int, string>.Success(5)
      .EnsureWith(x => x > 10, x => $"{x} is too small"); // the message is built only on failure
  Assert.AreEqual("5 is too small", big.Error);

  Assert.AreEqual(0, failed.GetValueOrDefault());       // the value, or default(T) / your default
  Assert.AreEqual(-1, failed.GetValueOrDefault(-1));
  ```
- **Match**: convert a `Result<T,E>` into a single outcome:
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var result1 = r1.Match(
      onSuccess: val => $"Value = {val}",
      onFailure: err => $"Err = {err}"
  );
  
  Assert.AreEqual("Value = 10", result1);
  
  var r2 = Result<int, string>.Failure("Initial failure");
  var result2 = r2.Match(
      onSuccess: val => $"Value = {val}",
      onFailure: err => $"Err = {err}"
  );
  
  Assert.AreEqual("Err = Initial failure", result2);
  ```
- **Finally**: “chain termination” with a final function.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var finalString1 = r1.Finally(res =>
  {
      // do side effects
      return res.IsSuccess ? "OK" : $"Fail({res.Error})";
  });
  
  Assert.AreEqual("OK", finalString1);
  
  var r2 = Result<int, string>.Failure("Initial failure");
  var finalString2 = r2.Finally(res =>
  {
      // do side effects
      return res.IsSuccess ? "OK" : $"Fail({res.Error})";
  });
  
  Assert.AreEqual("Fail(Initial failure)", finalString2);
  ```
- **Or**: provide a fallback Result<T,E> if the current Result is a failure.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = Result<int, string>.Success(20);
  var result1 = r1.Or(r2);
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);  // Original success value
  
  var r3 = Result<int, string>.Failure("First error");
  var r4 = Result<int, string>.Success(30);
  var result2 = r3.Or(r4);
  
  Assert.IsTrue(result2.IsSuccess);
  Assert.AreEqual(30, result2.Value);  // Fallback value
  
  var r5 = Result<int, string>.Failure("First error");
  var r6 = Result<int, string>.Failure("Second error");
  var result3 = r5.Or(r6);
  
  Assert.IsTrue(result3.IsFailure);
  Assert.AreEqual("Second error", result3.Error);  // Fallback error
  ```
- **OrElse**: provide a fallback Result<T,E> through a function if the current Result is a failure.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var result1 = r1.OrElse(() => Result<int, string>.Success(100));
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);  // Original value
  
  var r2 = Result<int, string>.Failure("Error");
  var result2 = r2.OrElse(() => Result<int, string>.Success(100));
  
  Assert.IsTrue(result2.IsSuccess);
  Assert.AreEqual(100, result2.Value);  // Fallback value
  
  // The fallback function is only executed if needed
  var r3 = Result<int, string>.Success(10);
  var executionCount = 0;
  var result3 = r3.OrElse(() => 
  {
      executionCount++;
      return Result<int, string>.Success(100);
  });
  
  Assert.AreEqual(0, executionCount);  // Not executed
  Assert.AreEqual(10, result3.Value);
  ```

> All these methods have **sync → async** or **async → async** variants if `NOPE_UNITASK`/`NOPE_AWAITABLE` is set.

## 5) Printing and deconstructing

`ToString()` names the state and the payload, so `Debug.Log(result)` and string interpolation print something readable, and debuggers show the same text (`[DebuggerDisplay]`).

```csharp
Debug.Log(Result<int, string>.Success(42));                // Success(42)
Debug.Log(Result<int, string>.Failure("not enough gold")); // Failure(not enough gold)
Debug.Log(default(Result<int, string>));                   // Failure(null)
Debug.Log(Maybe<int>.From(42));                            // Some(42)
Debug.Log(Maybe<int>.None);                                // None
Debug.Log(Result<Unit, string>.Success(Unit.Value));       // Success(())
```

`default(Result<T, E>)` is a failure, so it prints `Failure(null)` for a reference-type error. Numbers and other `IFormattable` payloads print in the invariant culture (`Success(1.5)` on every machine), and strings print without quotes.

`Deconstruct` splits a result into `(isSuccess, value, error)` and a maybe into `(hasValue, value)`. The absent side is `default`, and it never throws. It is an extension method in the type's own namespace, like the rest of the API. If your project already declares a `Deconstruct` for these types, the compiler calls the one it finds first. It searches from the call outward, and at each level it looks at the namespace's own types before that block's `using`s. So yours is called when it is declared in the namespace of the call, or in an enclosing namespace while NOPE's namespace is imported at the top of the file. A `using` of NOPE's namespace inside a `namespace` block is searched before outer namespaces and the file's own `using`s, so there NOPE's is called. Two `using`s at the same level make the call ambiguous (CS0121). Positional patterns consume a result without a delegate (C# 9, Unity 2022.3 and later):

```csharp
using NOPE.Runtime.Core.Maybe;   // Deconstruct of Maybe<T>
using NOPE.Runtime.Core.Result;  // Deconstruct of Result<T, E>

var (ok, value, error) = LoadConfig();

switch (LoadConfig())
{
    case (true, var config, _): Apply(config); break;
    case (false, _, var reason): Report(reason); break;
}

if (FindPlayer() is (true, var player)) Follow(player);
```

## 6) Pipelines that need context

A lambda that reads a local or a parameter captures it. C# then allocates a closure object and a new delegate **on every call** of the method that builds the pipeline. In a purchase pipeline like the one below, that is 485 to 487 B per call on the Unity 6000.0.85f2 IL2CPP and Mono players and the Unity 7000.0.0a23 (alpha) IL2CPP player, and 32 B on the Unity 7000.0.0a23 (alpha) CoreCLR player (macOS arm64; the table below). CSharpFunctionalExtensions captures the same way ([capturing lambdas](performance.md#synchronous-pipelines)).

The state-passing overloads take that context as an argument instead. Pass it as `state` before the callbacks; each callback gets it as its last argument. Mark the lambdas `static`, and the compiler refuses an accidental capture (C# 9, Unity 2022.3 and later).

```csharp
// Captures player and shop: a closure object and three delegates on every call.
Result<int, GameError> Buy(Player player, Shop shop, int id) =>
    FindItem(shop, id)
        .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
        .Ensure(item => item.Price <= player.Gold, GameError.InsufficientGold)
        .Bind(item => shop.Reserve(item))
        .Map(receipt => receipt.Paid);

// The same pipeline with state: nothing is captured, and nothing is allocated.
Result<int, GameError> Buy(Player player, Shop shop, int id) =>
    FindItem(shop, id)
        .Ensure(player, static (item, p) => item.RequiredLevel <= p.Level, GameError.LevelTooLow)
        .Ensure(player, static (item, p) => item.Price <= p.Gold, GameError.InsufficientGold)
        .Bind(shop, static (item, s) => s.Reserve(item))
        .Map(static receipt => receipt.Paid);
```

When a step needs more than one value, pass a tuple: `.Ensure((player, shop), static (item, s) => item.Price <= s.player.Gold - s.shop.Tax, GameError.InsufficientGold)`. A tuple is copied, never allocated, and so is any struct state; it is copied into each call and again into the callback, so for a large struct pass a class or a small tuple of references. Wrap a method group in a `static` lambda, `.Map(ctx, static (x, c) => Add(x, c))` rather than `.Map(ctx, Add)`: before C# 11 (Unity compiles C# 9) a method group creates a new delegate on every call.

| Type | Methods with a state |
|---|---|
| `Result<T, E>` | `Map`¹, `Bind`¹, `Tap`¹, `Ensure(state, predicate, error)`¹, `Match`¹, `MapError`, `OrElse`², `Finally`, `TapError`², `Check`², `EnsureWith` |
| `Maybe<T>` | `Map`², `Bind`², `Tap`², `Where`, `Match(state, onValue, onNone)`², `ToResultWith(state, errorFactory)` |

¹ Also in async pipelines, since 1.8.0: with a callback that returns a task, and on a `UniTask<Result<…>>` or `Awaitable<Result<…>>` (below).

² Also with a callback that returns a task, on a plain receiver and on a `UniTask<…>` or `Awaitable<…>` (after 1.8.0, #238; below).

Each one behaves as the method without a state, with the state captured: the callbacks run on the same path, as often, and an exception passes through unchanged. `ToResultWith` runs its factory only for `None`.

**A `CancellationToken` without a closure (1.8.0).** An async step that takes a token captures it, as any context. Pass the token as the state instead:

```csharp
// Captures ct and shop: a closure object and delegates on every call.
UniTask<Result<int, GameError>> BuyAsync(Shop shop, int id, CancellationToken ct) =>
    LoadItemAsync(id, ct)
        .Ensure(item => item.Price <= shop.Budget, GameError.InsufficientGold)
        .Bind(item => shop.ReserveAsync(item, ct))
        .Map(receipt => receipt.Paid);

// The same with state: nothing is captured.
UniTask<Result<int, GameError>> BuyAsync(Shop shop, int id, CancellationToken ct) =>
    LoadItemAsync(id, ct)
        .Ensure(shop, static (item, s) => item.Price <= s.Budget, GameError.InsufficientGold)
        .Bind((shop, ct), static (item, s) => s.shop.ReserveAsync(item, s.ct))
        .Map(static receipt => receipt.Paid);
```

On a plain `Result` the same overloads take a callback that returns a task: `result.Bind(ct, static (x, ct) => SaveAsync(x, ct))`. They exist for UniTask and for `Awaitable`, and each behaves as its async overload without a state. With completed tasks the pipeline allocates nothing ([allocation baseline](../../../docs/testing/allocation-baseline.md); the regression suite's scenario A5).

**A fallback or an error report that needs the token (after 1.8.0, #238).** `OrElse`, `TapError` and `Check` of `Result`, and `Map`, `Bind`, `Tap` and `Match` of `Maybe`, take a state with a callback that returns a task, on a plain receiver and on a `UniTask<…>` or `Awaitable<…>`:

```csharp
UniTask<Result<Profile, GameError>> LoadProfileAsync(Api api, int id, CancellationToken ct) =>
    api.FetchAsync(id, ct)
        .TapError((api, ct), static (error, s) => s.api.ReportAsync(error, s.ct))
        .OrElse((api, id, ct), static s => s.api.LoadCachedAsync(s.id, s.ct));
```

On a task receiver these seven take a state only with a callback that returns a task; a synchronous callback with a state there is planned in #238.

The [allocation suite](../../../docs/testing/allocation-baseline.md#synchronous-api) asserts that every state-passing overload allocates nothing, with a reference state and with a `ValueTuple` state: 0 B on .NET 8 and .NET 9, and no allocation in the Unity test jobs of [CI run 48898215491](https://github.com/kwan3854/Unity-NOPE/actions/runs/48898215491) on the merge of #211 (Mono on Unity 2022.3.62f2, 6000.0.85f2 and 6000.6.12f1; an IL2CPP Linux player on 6000.0.85f2).

Their speed was measured with the positioning harness on four players of one workstation: local runs on macOS arm64 (Apple M4 Max), not CI, on 2026-12-11, with NOPE at 4bde728, the head of PR #211. The pipeline is the purchase pipeline with 70 % successes; each time is the smallest of one run over the harness's whole list ([the report](../../../docs/design/experiments/positioning/results/issue81-players/README.md#results)). The [benchmark page](performance.md) does not measure these overloads yet.

| Player | Capturing lambdas | `static` lambdas, state of a class | `static` lambdas, tuple state | `static` lambdas, no context |
|---|---:|---:|---:|---:|
| Unity 6000.0.85f2 IL2CPP (Release, Minimal) | 79.2 ns, 486–487 B | 19.8 ns, 0 B | 19.4 ns, 0 B | 19.7 ns |
| Unity 6000.0.85f2 Mono (stripping Disabled) | 317.3 ns, 485–486 B | 53.7 ns, 0 B | 60.5 ns, 0 B | 53.1 ns |
| Unity 7000.0.0a23 CoreCLR (alpha, Minimal) | 11.7 ns, 32 B | 9.7 ns, 0 B | 9.8 ns, 0 B | 11.0 ns |
| Unity 7000.0.0a23 IL2CPP (alpha, Release, Minimal) | 73.0 ns, 486–487 B | 16.9 ns, 0 B | 18.7 ns, 0 B | 18.8 ns |

What the closure costs on IL2CPP depends on what else the player runs: in nine rounds that ran this pipeline alone, the capturing row took 217.8 ns on the Unity 6000.0.85f2 IL2CPP player and 141.7 ns on the Unity 7000.0.0a23 (alpha) one.

Notes:

- **Async shapes.** Since 1.8.0, `Map`, `Bind`, `Tap`, `Ensure` and `Match` of `Result` take a state in their async shapes: on a `Result` with a callback that returns a task, and on a task receiver with a synchronous callback or one that returns a task (#105, #212). `Match` has no state overload that mixes a synchronous and an asynchronous callback. After 1.8.0, `OrElse`, `TapError` and `Check` of `Result` and `Map`, `Bind`, `Tap` and `Match` of `Maybe` take a state with a callback that returns a task, on a plain receiver and on a task receiver (#238); on a task receiver they take no synchronous callback with a state yet. The others take a synchronous callback on a plain receiver only; their async shapes are planned in #238. For three of them a callback that returns a task does not compile with a state, with or without `async`: `MapError` and `Finally` of `Result` and `ToResultWith` of `Maybe` are error CS0619, "Reserved for #105", so that their async overloads can arrive without silently changing what any call that compiles today does. In those, keep the async overloads with a capturing lambda, or `await` first and continue synchronously. One shape is not reserved: `Finally(state, …)` with a callback that returns a task without a result returns that task, as `Finally` without a state does.
- **Calls that became CS0121 in 1.8.0.** An untyped `null`, a `default` or a lambda that only throws, passed with a state to `Ensure` (to `Bind` only with explicit type arguments), now fits the synchronous and the async overload, as its form without a state already does. Pass a typed delegate. So does a method group with a synchronous and an asynchronous overload (`Ensure(context, Check, error)`): name the one you mean with a cast. With both backends defined, an `async` lambda with a state on a plain `Result` fits UniTask and `Awaitable` alike (CS0121); on a task receiver the receiver picks the backend. After 1.8.0 the same forms are CS0121 for `OrElse` with a state, and for `Check` and `Maybe`'s `Bind` with a state and explicit type arguments, which have async overloads since then (#238): `result.OrElse(state, null)` compiled in 1.8.0.
- **Your own helper of a new shape.** The async state overloads add twelve shapes per backend that 1.7.0 did not reserve: `Bind` and `Ensure` with a callback that returns a task on a `Result`, and all five methods on a `UniTask<Result<…>>` or `Awaitable<Result<…>>`. After 1.8.0 there are ten more (#238): `OrElse`, `Check` and `Maybe`'s `Bind` with a callback that returns a task on a plain receiver, and the seven methods of footnote ² on a task receiver. Your project may already have an extension method of one of them, such as `Bind(this Result<T, E> result, CancellationToken token, Func<T, CancellationToken, UniTask<Result<TNew, E>>> binder)`. C# looks for an extension method level by level, from the `namespace` block of the call outward to the file: at each level, first the types declared in that namespace, then that level's `using`s. The first level with a method that fits the call wins, and levels further out are not searched. So with `using NOPE.Runtime.Core.Result;` inside your `namespace` block and your helper's `using` at the top of the file, the call binds NOPE's overload, with no error or warning, and whatever more your helper did no longer runs. To keep your helper, move its `using` into the same `namespace` block as NOPE's, or call it as a static method: `MyExtensions.Bind(result, ct, …)`. In the same block, a helper with more specific parameters than NOPE's (a `CancellationToken` where NOPE has `TState`) is called, and one with NOPE's parameters makes the call ambiguous (CS0121). A helper declared in the namespace of the call or in the global namespace keeps its calls.
- **IL2CPP code size.** A state of a reference type shares one compiled body per method. A value-type state, a tuple included, can get its own copy of each method it uses. In the purchase pipeline above, adding the tuple version to a build that has the class version added 312 B of sections (Unity 6000.0.85f2 IL2CPP, Managed Stripping Level Minimal, macOS arm64; [positioning, 4.6](../../../docs/design/positioning.md#46-code-size-and-stripping)).
- The state comes first, before the callbacks, as in R3's `Select(state, …)`. `TState` is the last type parameter, so explicit type arguments keep the order of the method without a state.
