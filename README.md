
[![openupm](https://img.shields.io/npm/v/com.kwanjoong.nope?label=openupm&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.kwanjoong.nope/)
[![License](https://img.shields.io/badge/License-MIT-brightgreen.svg)](LICENSE.md)

<div align="center" style="margin: 20px 0">
  <h3>📚 Documentation Languages</h3>
  <a href="README.md"><img src="https://img.shields.io/badge/🇺🇸_English-Current-blue?style=for-the-badge" alt="English"></a>
  <a href="README-KR.md"><img src="https://img.shields.io/badge/🇰🇷_한국어-Available-success?style=for-the-badge" alt="Korean"></a>
  <a href="README-JP.md"><img src="https://img.shields.io/badge/🇯🇵_日本語-Available-success?style=for-the-badge" alt="Japanese"></a>
  <a href="README-CN.md"><img src="https://img.shields.io/badge/🇨🇳_中文-Available-success?style=for-the-badge" alt="Chinese"></a>
</div>

# NOPE (No Overused Possibly Evil Exceptions)

![Image 1](Documentation~/NOPE.png)

A lightweight, **zero-allocation** functional extensions library for Unity, inspired by **CSharpFunctionalExtensions**.  
Focuses on **explicitly handling success/failure** without throwing exceptions and **optional values** without null, using `Result<T,E>` and `Maybe<T>` types.

- **Supports** both **synchronous** and **asynchronous** workflows:
    - **UniTask** integration (if `Cysharp.Threading.Tasks` is installed and `NOPE_UNITASK` define is set).
    - **Awaitable** integration (if on **Unity6+** with built-in `Awaitable`, using `NOPE_AWAITABLE` define).
- **Full sync ↔ async bridging** for both `Result<T,E>` and `Maybe<T>`:  
  Map/Bind/Tap/Match/Finally now have **"all combos"** (sync→async, async→sync, async→async).
- **Minimal GC pressure**: implemented as `readonly struct` to keep allocations low.

> **Define Symbol** Usage:  
> \- In your **Project Settings**, define **`NOPE_UNITASK`** if you want UniTask-based async.  
> \- Or define **`NOPE_AWAITABLE`** (Unity6+) if you want the built-in Awaitable integrations.  
> \- If you only plan to use synchronous methods, you can omit both defines.

---

## Table of Contents

1. [Motivation & Identity](#motivation--identity)
2. [Performance Comparison](#performance-comparison)
3. [Installation](#installation)
4. [Example Project](#example-project)
5. [Migrating from CSharpFunctionalExtensions](#migrating-from-csharpfunctionalextensions)
6. [Quick “Before & After”](#quick-before--after)
7. [Features Overview](#features-overview)
8. [Result\<T,E\> Usage](#resultte-usage)
    - [Creating a Result](#1-creating-a-result)
    - [Combine / CombineValues](#2-combine--combinevalues)
    - [SuccessIf, FailureIf, Of](#3-successif-failureif-of)
    - [Bind, Map, MapError, Tap, Ensure, Match, Finally](#4-bind-map-maperror-tap-ensure-match-finally)
    - [Printing and deconstructing](#5-printing-and-deconstructing)
    - [Pipelines that need context](#6-pipelines-that-need-context)
9. [Maybe\<T\> Usage](#maybet-usage)
    - [Creating a Maybe](#1-creating-a-maybe)
    - [Key Maybe Methods](#2-key-maybe-methods)
    - [Collection Helpers](#3-collection-helpers)
    - [LINQ Integration](#4-linq-integration)
    - [Unity Object Liveness (Destroyed Objects)](#5-unity-object-liveness-destroyed-objects)
10. [Async Support](#async-support)
    - [NOPE_UNITASK or NOPE_AWAITABLE](#nope_unitask-or-nope_awaitable)
    - [Sync ↔ Async bridging](#sync--async-bridging)
11. [Unity Adapters: UnityWebRequest and JsonUtility](#unity-adapters-unitywebrequest-and-jsonutility)
12. [Analyzers](#analyzers)
13. [Usage Examples](#usage-examples)
14. [API Reference](#api-reference)
15. [License](#license)

---

## Motivation & Identity

**NOPE** aims to eliminate **silent `null` checks** and **hidden exceptions** from your code. Instead, we use:
- **Result\<T,E\>**  for **explicit success/failure**.
- **Maybe\<T\>**  for optional values, similar to “nullable but without null pointer.”

Thus you can chain safe transformations (`Map`, `Bind`, `Tap`), or handle outcomes (`Match`, `Finally`) in a **clean, functional style**.

**Goal**: Make complex code more **readable**, safer, and explicit about error handling.  
**Philosophy**: No hidden exceptions or `null` surprises. Return “**Failure**” or “**None**” states explicitly, with or without user-defined error types.

---

## Performance Comparison
The following performance measurements were taken in an environment where the NOPE library's features were used comprehensively. The tests include comparisons with `CSharpFunctionalExtensions`, `Optional`, `LanguageExt`, and `OneOf` libraries.

> Please note that not all libraries support exactly the same features. In some cases, similar functions that produce equivalent results from the user's perspective were used for comparison.

![Image 2](Documentation~/Bench_Memory_250129.svg)
![Image 1](Documentation~/Bench_Time_250129.svg)


## Installation

1. **Via Git (UPM)**:  
   In `Packages/manifest.json`:
   ```json
   {
     "dependencies": {
       "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE"
     }
   }
   ```
   Without a tag you get the latest commit of `main`, which is always the latest release. Unity pins the commit it installed in `Packages/packages-lock.json`, so a newer release arrives only when you update the package.

   To specify a version, append its tag. Tags have a `v` prefix (`#v1.5.0`, not `#1.5.0`); every version is listed under [Releases](https://github.com/kwan3854/Unity-NOPE/releases):
   ```json
    {
      "dependencies": {
        "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.5.0"
      }
    }
   ```
2. **Unity Package Manager (Git)**:
    1) `Window → Package Manager`
    2) “+” → “Add package from git URL…”
    3) Paste `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE`. To specify a version, append its tag, like `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.5.0`.

3. **OpenUPM**:  
   On CLI, `openupm add com.kwanjoong.nope`.
4. **Manual Download**:  
   Clone or download, then place in `Packages/` or `Assets/Plugins`.

> [!NOTE] 
> **Defines**:
> - `NOPE_UNITASK` for using **UniTask** integration
> - `NOPE_AWAITABLE` for Unity6+ built-in **Awaitable** integration
> - Omit both if you only want synchronous usage.
> - Defining both is supported, but `async` lambdas may then need an explicit return type (see [Using both defines](#using-both-defines)).

> [!NOTE]
> **Stripped players**: NOPE has no package dependencies and needs no `link.xml` or `[Preserve]`. CI ([Code size and stripped players](https://github.com/kwan3854/Unity-NOPE/actions/workflows/code-size.yml)) builds Unity 6000.0.85f2 players that hold NOPE as a game installs it, and runs every head-to-head scenario in each, through NOPE's synchronous and UniTask APIs: Mono at managed stripping level Disabled, Minimal and High, and IL2CPP at Minimal and High. The same job keeps a budget on the code NOPE adds to an IL2CPP player. CSharpFunctionalExtensions 3.7.0 fails only on Unity 6 Mono with non-default stripping (Minimal or High), where its first `Result` extension call throws `TypeInitializationException`; it runs on IL2CPP at both levels. That failure was measured outside this job, on Unity 6000.0.85f2 ([`mono-stripping-6000.0.85f2.txt`](docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt)). Unity 7 (7000.0.0a23, CoreCLR and IL2CPP players) was tested by hand at Minimal only, with NOPE 1.4.1 ([positioning, 4.6](docs/design/positioning.md#46-code-size-and-stripping)).

---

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

Most operator names are the same as in CSharpFunctionalExtensions, but a search-and-replace is not a migration. In CSharpFunctionalExtensions, `default(Result<T, E>)` is a success and `Result.Of` catches nothing; in NOPE, `default` is a failure and `Result.Of` catches. The [migration guide](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md) lists every method family of CSharpFunctionalExtensions 3.7.0 with what it becomes in NOPE, and every behaviour that changes although the code still compiles. Tests run both libraries side by side to keep it true.

To migrate in steps, import the package's **CSharpFunctionalExtensions interop** sample (Package Manager → Unity NOPE → *Samples*) into a project that already has CSharpFunctionalExtensions: it converts results and maybes both ways. NOPE itself does not depend on CSharpFunctionalExtensions.

## Quick “Before & After”

**Imagine** a function that checks two or three conditions, fetches some data asynchronously, ensures the data is valid, and returns either a success result or logs some error.

### Without NOPE

```csharp
public async Task<string> DoStuff()
{
    // a) check some condition
    if (!CheckA()) 
        throw new Exception("Condition A failed!");

    // b) fetch data
    var data = await FetchData(); // might return null?
    if (data == null)
        return null; // ?

    // c) parse & validate
    var parsed = Parse(data);
    if (parsed <= 0)
        return "Negative value?";

    // d) do final step
    if (!await FinalStep(parsed))
        return "Final step failed!";
    
    return "All Good!";
}
```
**Problems**: We have a mix of thrown exceptions, `null`, special strings. It’s easy to forget checks or accidentally skip error paths.

### With NOPE

```csharp
public async UniTask<Result<string, string>> DoStuff()
{
    return await Result.SuccessIf(CheckA(), Unit.Value, "Condition A failed!")
        .Bind(_ =>  FetchData()
            .Map(data => Parse(data))
            .Ensure(x => x > 0, "Parsed <= 0?"))
        .Bind(parsed => FinalStep(parsed)
            .Map(success => success 
                ? "All Good!" 
                : "Final step failed!"));
}
```

Here, each step returns a `Result<T>`, we do **Bind/Map/Ensure** to unify success/failure in **one chain**. No `null` or thrown exceptions.

---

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

---

## Result\<T,E\> Usage

### 1) Creating a Result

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

### 2) Combine / CombineValues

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

### 3) SuccessIf, FailureIf, Of

- **`SuccessIf(condition, successValue, error)`**  
  → “if condition is true → success, else → fail.”
- **`FailureIf(condition, successValue, error)`**  
  → “if condition is true → fail, else → success.”
- **`Of(func, errorConverter)`**  
  → Wrap a try/catch block, returning success if no exception, else fail(error).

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

### 4) Bind, Map, MapError, Tap, Ensure, Match, Finally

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

### 5) Printing and deconstructing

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

### 6) Pipelines that need context

A lambda that reads a local or a parameter captures it. C# then allocates a closure object and a new delegate **on every call** of the method that builds the pipeline. A purchase pipeline like the one below allocates 224 B per call on .NET 9 and 486 B on Unity 6 and Unity 7 IL2CPP, and CSharpFunctionalExtensions allocates as much for the same code.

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

When a step needs more than one value, pass a tuple: `.Ensure((player, shop), static (item, s) => item.Price <= s.player.Gold - s.shop.Tax, GameError.InsufficientGold)`. A tuple is copied, never allocated, and so is any struct state; it is copied into each call and again into the callback, so for a large struct pass a class or a small tuple of references. Wrap a method group in a `static` lambda, `.Map(ctx, static (x, c) => Add(x, c))` rather than `.Map(ctx, Add)`: before C# 11 (Unity compiles C# 9) a method group creates a new delegate on every call, 64 B on .NET 9.

| Type | Methods with a state |
|---|---|
| `Result<T, E>` | `Map`, `Bind`, `Tap`, `Ensure(state, predicate, error)`, `Match`, `MapError`, `OrElse`, `Finally`, `TapError`, `Check`, `EnsureWith` |
| `Maybe<T>` | `Map`, `Bind`, `Tap`, `Where`, `Match(state, onValue, onNone)`, `ToResultWith(state, errorFactory)` |

Each one behaves as the method without a state, with the state captured: the callbacks run on the same path, as often, and an exception passes through unchanged. `ToResultWith` runs its factory only for `None`.

Measured with the positioning harness (`docs/design/experiments/positioning`, the purchase pipeline with 70 % successes; the median time per call and the bytes allocated per call):

| Runtime | Capturing lambdas | `static` lambdas, state of a class | `static` lambdas, tuple state |
|---|---:|---:|---:|
| .NET 9 | 26.5 ns, 224 B | 10.6 ns, 0 B | 10.5 ns, 0 B |

Notes:

- **Synchronous only, for now.** These overloads exist on `Result<T, E>` and `Maybe<T>`, not on `UniTask<…>` or `Awaitable<…>` receivers, and they take synchronous callbacks. A callback that returns a task does not compile with a state, with or without `async`: `Map(state, static (x, s) => LoadAsync(x, s))` and `Tap(state, async (x, s) => await SaveAsync(x, s))` are error CS0619, "Reserved for #105" (an `async` lambda is CS0121 when both backends are defined). Those shapes are reserved for the asynchronous state overloads of #105, so that they can arrive without silently changing what any call that compiles today does. When they arrive, a few calls that compile today become CS0121, as their forms without a state already are: an untyped `null`, a `default` or a lambda that only throws, passed with a state to `Ensure`, `OrElse` or `Where` (to `Bind` or `Check` only with explicit type arguments). Pass a typed delegate. A lambda that only throws, given to `Tap` or `TapError`, is CS0619 too: declare the action with its type, `Action<T, TState>`. One shape is not reserved: `Finally(state, …)` with a callback that returns a task without a result returns that task, as `Finally` without a state does. In async code, keep the async overloads with a capturing lambda, or `await` first and continue synchronously. State-passing overloads on task receivers are planned in #212, and with asynchronous callbacks in #105.
- **IL2CPP code size.** A state of a reference type shares one compiled body per method. A value-type state, a tuple included, can get its own copy of each method it uses. In the purchase pipeline above, adding the tuple version to a build that has the class version added 312 B (Unity 6000.0.85f2, IL2CPP, Minimal).
- The state comes first, before the callbacks, as in R3's `Select(state, …)`. `TState` is the last type parameter, so explicit type arguments keep the order of the method without a state.

---

## Maybe\<T\> Usage

`Maybe<T>` represents an optional value (like a `Nullable<T>` but without boxing and no null checks).

```csharp
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => no value
```

### 1) Creating a Maybe

```csharp
// Basic creation
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => no value

// From a nullable type
int? nullableInt = 10;
Maybe<int?> m3 = Maybe<int?>.From(nullableInt); // => HasValue=true
Assert.IsTrue(m3.HasValue);

nullableInt = null;
Maybe<int?> m4 = Maybe<int?>.From(nullableInt); // => no value
Assert.IsFalse(m4.HasValue);
```

### 2) Key Maybe Methods

- **Map**: transform the value if it exists.
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<string> m2 = m1.Map(x => $"Value is {x}");
  
  Assert.IsTrue(m2.HasValue);
  Assert.AreEqual("Value is 10", m2.Value);
  
  Maybe<int> m3 = Maybe<int>.None;
  Maybe<string> m4 = m3.Map(x => $"Value is {x}");
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Bind**: transform the value into another `Maybe<T>`.
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<string> m2 = m1.Bind(x => Maybe<string>.From($"Value is {x}"));
  
  Assert.IsTrue(m2.HasValue);
  Assert.AreEqual("Value is 10", m2.Value);
  
  Maybe<int> m3 = Maybe<int>.None;
  Maybe<string> m4 = m3.Bind(x => Maybe<string>.From($"Value is {x}"));
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Tap**: run a side effect if the value exists.
  ```csharp
  Maybe<int> m1 = 10;
  m1.Tap(x => Console.WriteLine($"Value = {x}"));
  
  Maybe<int> m2 = Maybe<int>.None;
  m2.Tap(x => Console.WriteLine($"Value = {x}")); // No output
  ```

- **Match**: convert a `Maybe<T>` into a single outcome.
  ```csharp
  Maybe<int> m1 = 10;
  string result1 = m1.Match(
      onValue: val => $"Value = {val}",
      onNone: () => "No value"
  );
  
  Assert.AreEqual("Value = 10", result1);
  
  Maybe<int> m2 = Maybe<int>.None;
  string result2 = m2.Match(
      onValue: val => $"Value = {val}",
      onNone: () => "No value"
  );
  
  Assert.AreEqual("No value", result2);
  ```

- **Where**: if `HasValue` but doesn’t satisfy the predicate, becomes None.
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<int> m2 = m1.Where(x => x > 5);
  
  Assert.IsTrue(m2.HasValue);
  
  Maybe<int> m3 = 3;
  Maybe<int> m4 = m3.Where(x => x > 5);
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Execute**: run an action if the Maybe<T> has a value.
  ```csharp
    Maybe<int> m1 = 10;
    m1.Execute(val => Console.WriteLine($"This will print: {val}"));
    Assert.AreEqual(10, m1.Value);
    
    Maybe<int> m2 = Maybe<int>.None;
    m2.Execute(val => Console.WriteLine($"This will not print: {val}"));
    Assert.IsFalse(m2.HasValue);
  ```

- **Or**: provide a fallback value if None.
  ```csharp
    Maybe<int> m1 = 10;
    Maybe<int> maybeValue1 = m1.Or(0);
  
    Assert.AreEqual(10, maybeValue1.Value);
  
    Maybe<int> m2 = Maybe<int>.None;
    var maybeValue2 = m2.Or(0);
  
    Assert.AreEqual(0, maybeValue2.Value);
  ```

- **GetValueOrThrow**, **GetValueOrDefault**: for direct extraction.
  ```csharp
  Maybe<int> m1 = 10;
  int value1 = m1.GetValueOrThrow();
  
  Assert.AreEqual(10, value1);
  
  Maybe<int> m2 = Maybe<int>.None;
  int value2 = m2.GetValueOrDefault(0);
  
  Assert.AreEqual(0, value2);
  ```

- **OrElse**: provide a fallback Maybe<T> through a function if None.
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<int> result1 = m1.OrElse(() => Maybe<int>.From(100));
  
  Assert.AreEqual(10, result1.Value);  // Original value
  
  Maybe<int> m2 = Maybe<int>.None;
  Maybe<int> result2 = m2.OrElse(() => Maybe<int>.From(100));
  
  Assert.AreEqual(100, result2.Value);  // Fallback value
  
  // Can also return a Result<T,E> when Maybe is None
  Maybe<int> m3 = Maybe<int>.None;
  Result<int, string> result3 = m3.OrElse(() => 
      Result<int, string>.Failure("No value found"));
  
  Assert.IsTrue(result3.IsFailure);
  ```

- **ToResult**: convert Maybe<T> to Result<T,E> with error for None case.
  ```csharp
  Maybe<int> m1 = 10;
  Result<int, string> result1 = m1.ToResult("No value");
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);
  
  Maybe<int> m2 = Maybe<int>.None;
  Result<int, string> result2 = m2.ToResult("No value");
  
  Assert.IsTrue(result2.IsFailure);
  Assert.AreEqual("No value", result2.Error);
  ```

### 3) Collection Helpers

We provide **collection** helpers returning a `Maybe<T>`:

- `dict.TryFind(key) -> Maybe<TValue>`
  ```csharp
  Dictionary<string, int> dict = new() { { "apple", 10 }, { "banana", 5 } };
  Maybe<int> found = dict.TryFind("banana");
  
  Assert.IsTrue(found.HasValue);
  Assert.AreEqual(5, found.Value);
  
  Maybe<int> notFound = dict.TryFind("cherry");
  
  Assert.IsFalse(notFound.HasValue);
  ```

- `source.TryFirst()`, `source.TryLast()` → Maybe<T>
  ```csharp
  List<int> list = new() { 1, 2, 3 };
  Maybe<int> first = list.TryFirst();
  
  Assert.IsTrue(first.HasValue);
  Assert.AreEqual(1, first.Value);
  
  Maybe<int> last = list.TryLast();
  
  Assert.IsTrue(last.HasValue);
  Assert.AreEqual(3, last.Value);
  
  List<int> emptyList = new();
  Maybe<int> none = emptyList.TryFirst();
  
  Assert.IsFalse(none.HasValue);
  ```

- `Choose(...)` to filter out None from a sequence of `Maybe<T>`.
  ```csharp
  List<Maybe<int>> list = new() { Maybe<int>.From(1), Maybe<int>.None, Maybe<int>.From(3) };
  List<int> chosen = list.Choose().ToList();
  
  Assert.AreEqual(2, chosen.Count);
  Assert.AreEqual(1, chosen[0]);
  Assert.AreEqual(3, chosen[1]);
  ```

### 4) LINQ Integration

We have `Select`, `SelectMany`, `Where` so you can do:
```csharp
Maybe<int> maybeNum = 50;
var query =
    from x in maybeNum
    where x > 10
    select x * 2;
// => Maybe(100)
```

This detailed explanation should now be on par with the `Result<T,E>` section.

### 5) Unity Object Liveness (Destroyed Objects)

In Unity, a destroyed `UnityEngine.Object` still holds a non-null C# wrapper reference ("fake null"). For backward compatibility in 1.x, `Maybe<T>.From(destroyedObject)` and `Maybe<T>` equality do not treat a destroyed Unity object as `None`.

When holding a `UnityEngine.Object` (or an interface / `object` whose runtime value may be a `UnityEngine.Object`), use the opt-in liveness helpers:

- **`Maybe<T>.FromAlive(value)`** (in `NOPE.Runtime.Core.Maybe`) — returns `Maybe<T>.None` when `value` is `null` or a destroyed `UnityEngine.Object`; otherwise `Maybe<T>.From(value)`.
- **`maybe.WhereAlive()`** (in opt-in namespace **`NOPE.Runtime.UnityKit`**) — checks liveness at call time and returns `Maybe<T>.None` if `maybe` is `None` or its value has been destroyed; otherwise returns `maybe`. Also has `UniTask<Maybe<T>>` (`NOPE_UNITASK`) and `Awaitable<Maybe<T>>` (`NOPE_AWAITABLE`) overloads for values that may be destroyed across an `await` boundary.
- **`maybe.TryGetAlive(out T value)`** (in opt-in namespace **`NOPE.Runtime.UnityKit`**) — checks liveness at call time; returns `true` and outputs `value` when alive, or `false` with `value = default` when `None` or destroyed.

Import `using NOPE.Runtime.UnityKit;` to opt into `WhereAlive` and `TryGetAlive`. Keeping the extensions in `NOPE.Runtime.UnityKit` ensures existing code that imports only `NOPE.Runtime.Core.Maybe` alongside project-defined `WhereAlive` / `TryGetAlive` extensions never hits `CS0121` or silent rebinding, and avoids shadowing the root `Unity.*` namespace inside `NOPE.Runtime.*`.

```csharp
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit; // opt-in for WhereAlive and TryGetAlive

// Guard style in Update / LateUpdate (zero allocation, checked at each call):
private Maybe<Transform> _target;

void LateUpdate()
{
    if (_target.TryGetAlive(out var target))
        transform.LookAt(target);
}

// Creation and functional chaining:
Maybe<ITarget> enemy = Maybe<ITarget>.FromAlive(enemyBehaviour);
Vector3 pos = _target
    .WhereAlive()
    .Map(t => t.position)
    .GetValueOrDefault(Vector3.zero);

// Async chain (NOPE_UNITASK / NOPE_AWAITABLE):
Maybe<Transform> live = await FindTargetAsync().WhereAlive();
```

Notes:
- **Main thread:** Call `FromAlive`, `WhereAlive`, and `TryGetAlive` on the Unity main thread when holding a `UnityEngine.Object` (just like any `UnityEngine.Object` access). In the Unity Editor (seen on 6000.0 and 6000.3), Unity's `== null` check throws `InvalidOperationException` off the main thread for destroyed non-script objects such as `GameObject` or `Transform`. Async `WhereAlive()` does **not** switch threads: it checks liveness on whichever thread completes the receiver, so switch back to the main thread before calling `WhereAlive()` if your upstream task completes on a background thread.
- Liveness is checked on every call without caching, so `Object.Destroy(obj)` remains alive during the current frame and becomes `None` on the next frame (while `Object.DestroyImmediate(obj)` becomes `None` immediately).
- Works for `T : UnityEngine.Object`, interfaces, and `object` without invoking user `Equals(null)` overrides.
- `Maybe<T>.From` and `Maybe<T>` equality (`==`, `Equals`, `GetHashCode`) remain unchanged; equality and hash follow liveness on the `Maybe<T>` returned by `FromAlive` or `WhereAlive` (`maybe.WhereAlive() == Maybe<T>.None`).
- Outside Unity (`!UNITY_5_3_OR_NEWER`), every non-null value is treated as alive and the core stays engine-free. If you embed NOPE's runtime sources inside a custom Unity `.asmdef` with `"noEngineReferences": true`, omit `Maybe.Alive.cs` and `MaybeAliveExtensions.cs`, and also the Unity adapters `Runtime/Core/Unity/NopeJson.cs` and `NopeWebRequest*.cs` (or drop the `versionDefines` for `com.unity.modules.unitywebrequest` and `com.unity.modules.jsonserialize`), because the adapters use `UnityEngine` whenever those modules are present.

---

## Async Support

### NOPE_UNITASK or NOPE_AWAITABLE

If you define **`NOPE_UNITASK`**, we add `UniTask<Result<T,E>>` / `UniTask<Maybe<T>>` overloads for Map/Bind/etc.  
If you define **`NOPE_AWAITABLE`** (Unity6+), we add `Awaitable<Result<T,E>>` / `Awaitable<Maybe<T>>` overloads.

### Using both defines

Defining `NOPE_UNITASK` and `NOPE_AWAITABLE` together is supported. Many async overloads then exist twice, once for `UniTask` and once for `Awaitable`, and an `async` lambda has no return type of its own. When nothing else in the call picks the backend, C# cannot choose and reports CS0121 ("The call is ambiguous"). That happens when the `async` lambda is passed:

- to a method on a plain `Result<T, E>` or `Maybe<T>` (`Map`, `Bind`, `Tap`, `Match`, ...),
- to a method on a plain sequence (`TryFirst` / `TryLast` with an async predicate, `Choose` with an async selector),
- to a static factory: `Result.Of`, `Result.SuccessIf`, `Result.FailureIf`.

On a task receiver the backend is already chosen, so `async` lambdas compile as usual: `uniTaskResult.Map(async x => await LoadAsync(x))` binds to the `UniTask` overload.

What binds where, with both defines (#159). Measured with the compilers of Unity 6000.0.85f2 (Roslyn 4.3.1) and of the .NET SDK at C# 9, which print the same messages; the Unity 7 alpha's compiler (7000.0.0a23, Roslyn 5.6.0) reported the same 37 locations at C# 9 and at its default C# 14 (before 1.7.0 added `TapError` and `Check`, whose 2 have the same shape). [`Assets/Tests/BothDefines/BothDefinesCallSites.cs`](Assets/Tests/BothDefines/BothDefinesCallSites.cs) holds 598 call sites of every callback-taking async operator family, for the rows and receivers of this table: 559 that compile, each pinned to the overload it binds to, and the 39 that are CS0121. CI compiles it and checks both:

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

### Sync ↔ Async bridging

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

---

## Unity Adapters: UnityWebRequest and JsonUtility

`NOPE.Runtime.UnityKit` returns the failures of `UnityWebRequest` and `JsonUtility` as a `Result` with one error type, `NopeError` (`Kind`, `Message`, `ResponseCode`), so a download and its parsing chain with a plain `Bind`:

```csharp
using NOPE.Runtime.UnityKit;

Result<SaveData, NopeError> save = await NopeWebRequest.GetTextUniTask(url, ct)   // or GetTextAwaitable
    .Bind(json => NopeJson.FromJson<SaveData>(json));

if (save.IsFailure && save.Error.Kind == NopeErrorKind.ProtocolError && save.Error.ResponseCode == 404)
    { /* not found */ }
```

| API | Success | Failure (`NopeErrorKind`) |
|---|---|---|
| `NopeWebRequest.GetTextUniTask` / `GetBytesUniTask` (`…Awaitable`) | the body (`""` or an empty array when there is none, never `null`) | `ConnectionError`, `ProtocolError` (with `ResponseCode`) |
| `NopeWebRequest.SendUniTask(request)` (`SendAwaitable`) | the same request, to read its handler | `ConnectionError`, `ProtocolError`, `DataProcessingError` |
| `request.ToResult()` (after `yield return request.SendWebRequest()`) | the same request | as above |
| `NopeJson.FromJson<T>(json)`, `NopeJson.FromJsonOverwrite(json, obj)` | the object | `EmptyJson` (`null`, `""` or white space), `InvalidJson` (with `JsonUtility`'s message) |

**Headers, POST, a timeout, or the server's error body: use `Send*`.** `GetText*` / `GetBytes*` dispose their request, so after a `ProtocolError` the body and headers of the response are gone. With `Send*` the request is yours and stays readable after a failure:

```csharp
using (var request = UnityWebRequest.Post(url, json, "application/json"))
{
    request.SetRequestHeader("Authorization", "Bearer " + token);
    request.timeout = 10; // seconds; a timeout is a ConnectionError

    var sent = await NopeWebRequest.SendUniTask(request, ct);   // or SendAwaitable
    if (sent.IsFailure && sent.Error.Kind == NopeErrorKind.ProtocolError)
    {
        string errorBody = request.downloadHandler.text;           // e.g. the server's JSON error
        string retryAfter = request.GetResponseHeader("Retry-After");
    }

    Result<Reply, NopeError> reply = sent.Bind(r => NopeJson.FromJson<Reply>(r.downloadHandler.text));
}
```

- **Ownership.** `GetText*` / `GetBytes*` create the request and always dispose it. `Send*` and `ToResult` never dispose: the request is yours (`using`). Do not dispose it while `Send*` is pending; cancel instead.
- **Cancellation is not a failure.** A cancelled token aborts the request and throws `OperationCanceledException`; it never becomes a `NopeError`. A token cancelled on another thread (`CancelAfter`) aborts on the main thread. The exception arrives when Unity has completed the aborted request, not at the moment of the cancellation.
- **Bugs stay exceptions**: a `null` url, request or object, a request sent twice, `ToResult` before the request finished.
- **Unity's own exceptions pass through.** `UnityWebRequest.Get` throws `UriFormatException` for a URL it cannot parse (`"http://"`, `"http://[bad"`), and sending plain `http://` to a host that is not a loopback address throws `InvalidOperationException` ("Insecure connection not allowed") unless *Player Settings › Allow downloads over HTTP* permits it. Other malformed URLs (`""`, `"not a url"`) come back as `ConnectionError`. A URL from remote configuration is data: check it with `Uri.TryCreate` before the call.
- **`Success` is what Unity reports.** `DataProcessingError` comes from handlers that decode (AssetBundle, texture, audio) and get data they cannot decode; `GetText*` / `GetBytes*` use a buffer and never return it. A `DownloadHandlerScript` whose `ReceiveData` returns `false` ends in `Success` on Unity 2022.3 and 6000.0 (`DataProcessingError` from 6000.6 on), so such a handler must keep its own failure state. `ConnectionError` also covers too many redirects ("Redirect limit exceeded", with the last 3xx code in `ResponseCode`).
- **JSON.** White space alone is `EmptyJson`, as `""` is. One leading byte order mark (U+FEFF) is ignored: `downloadHandler.text` keeps it when a body starts with a UTF-8 BOM, and `JsonUtility` would reject it. A type `JsonUtility` cannot create (a `UnityEngine.Object` such as a `MonoBehaviour` or `ScriptableObject`, an abstract class, an interface) is `InvalidJson` for every text: a bug the first test of the call shows, so do not treat every `InvalidJson` as a corrupt file without that test. A type it does not fill (`int`, `List<T>`, `Dictionary<,>`) is a success with an empty or default value, and a member of the wrong type is not reported (a string for an `int` field leaves 0): validate the content with `Ensure` or `Bind`.
- **Namespace.** Everything here, the types and the `ToResult` extension, is in the opt-in namespace `NOPE.Runtime.UnityKit`; `NOPE.Runtime.Core.Result` and `NOPE.Runtime.Core.Maybe` get no new extension methods. A `ToResult(this UnityWebRequest)` of your own keeps working: a file that does not import `NOPE.Runtime.UnityKit` is unaffected, and a helper in the caller's own namespace wins even when it does. A file that imports both `NOPE.Runtime.UnityKit` and another namespace with such a helper gets CS0121; qualify the call or drop one import. The last segment is `UnityKit`, not `Unity`, so that `Unity.Collections` or `Unity.Mathematics` still resolve in code whose namespace is under `NOPE.Runtime`.
- **Where it compiles.** The adapters are part of the `NOPE.Runtime` assembly (no new assembly reference). `NopeError` and the synchronous adapters need no define; the request methods exist for `NOPE_UNITASK` (`…UniTask`) and `NOPE_AWAITABLE` (`…Awaitable`). A project that disabled the built-in module `com.unity.modules.unitywebrequest` or `com.unity.modules.jsonserialize` still compiles, without that adapter.
- **Cost when you do not use them.** They are compiled into every project with those modules, so an IL2CPP build that never calls them still carries them: about +50 KB of code at *Minimal* managed stripping (Unity's IL2CPP default), and up to about +150 KB with `NOPE_AWAITABLE` (+83 KB and +150 KB in two measured projects; macOS arm64, Unity 6000.0). At *High* stripping they leave no code: `GameAssembly` has the same size, to the byte, with and without them. Not measured: the UniTask flavor, and the native engine modules (`UnityWebRequest`, `JSONSerialize`) that *Strip Engine Code* removes on iOS, Android or WebGL (no build support for them was installed); `NOPE.Runtime` refers to them while the modules are enabled.
- **Cost when you use them.** No allocation of the adapter's own on the success path: `ToResult` and `NopeError` allocate nothing, and a request allocates only what Unity allocates for it.

Design and the full behavior: [docs/design/09-unity-adapters.md](docs/design/09-unity-adapters.md), [behavior contract, section 13](docs/testing/behavior-contract.md#13-unity-adapters-added-in-147).

---

## Analyzers

The package ships two Roslyn analyzers (`Runtime/Analyzers/NOPE.Analyzers.dll`). There is nothing to install: Unity runs them in the assemblies that reference `NOPE.Runtime`, on Unity 2022.3, 6000.0, 6000.6 and the Unity 7 alpha. `NOPE.Runtime` is auto-referenced, so these are `Assembly-CSharp` and every assembly whose `.asmdef` references `NOPE.Runtime`. An assembly that does not reference `NOPE.Runtime` is never reported in, and the DLL is not copied into a player build.

| Rule | Default | What it reports |
|---|---|---|
| `NOPE001` | Warning | A statement drops a `Result<T, E>`, so a failure would vanish. Also when the result is inside a `Task`, `ValueTask`, `UniTask` or `Awaitable`, awaited or not. |
| `NOPE002` | Off | A `catch (Exception)` or a `catch` without a type follows a `try` block that awaits. Cancelling the awaited operation throws `OperationCanceledException`, and this catch handles it like any failure. |

```csharp
Save(data);                         // NOPE001
await SaveAsync(data);              // NOPE001
store?.Save(data);                  // NOPE001
button.onClick.AddListener(() => Save(data));   // NOPE001: the handler drops the result

_ = Save(data);                     // fine: the discard is explicit
return Save(data);                  // fine
Log(Save(data));                    // fine: an argument
Save(data).Match(ok => 1, e => 0);  // fine: the chain ends in a value that is not a Result

try { await LoadAsync(token); }
catch (Exception e) { return e.Message; }   // NOPE002: a cancelled load is now a failure

try { await LoadAsync(token); }
catch (Exception e) { throw new LoadException(e); }   // NOPE002: a failure for the caller too

try { await LoadAsync(token); }
catch (OperationCanceledException) { throw; }
catch (Exception e) { return e.Message; }   // fine

try { await LoadAsync(token); }
catch (Exception e) when (!(e is OperationCanceledException)) { return e.Message; }   // fine

try { await LoadAsync(token); }
catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
catch (Exception e) { return e.Message; }   // fine: a timeout is a failure here, on purpose
```

**Not reported, on purpose.**

- `NOPE001`: `_ = call`, an assignment, a `return`, an argument, and a chain whose last call returns something else (`Match`, `TryGetValue`, ...). A lambda that becomes an expression tree, as in `mock.Verify(s => s.Save())`: nothing runs there, and `_ =` does not compile in one. A lambda that NUnit takes as a test delegate, as in `Assert.Throws(() => Save())`.
- `NOPE002`: a catch with any `when` filter; a catch after an earlier clause that takes every `OperationCanceledException` (a `catch (OperationCanceledException)` without a filter, `catch (Exception e) when (e is OperationCanceledException)`, or UniTask's `when (e.IsOperationCanceledException())`); a catch after `catch (OperationCanceledException) when (token.IsCancellationRequested)` or another filter of that clause on a `CancellationToken`, which is how code tells its own cancellation from a timeout; a catch block that rethrows (`throw;`, `throw e;`, a throw of an `OperationCanceledException`, `ExceptionDispatchInfo.Capture(e).Throw()`, also inside a `try`/`finally` of the block), or that looks at cancellation (`OperationCanceledException`, `IsCancellationRequested`, `ThrowIfCancellationRequested`, UniTask's `IsOperationCanceledException()`); a `try` block without an `await` of its own, or whose only awaits are of UniTask's `SuppressCancellationThrow()`, which returns a cancellation as a value; a narrower catch such as `catch (IOException)`.

**Known gaps.**

- `NOPE001` loses a result once its task is used as a task without a value: `Task t = SaveAsync(); await t;`, a method `Task Run() => SaveAsync();`, `Func<Task> f = () => SaveAsync();`, `await SaveUniTask().AsUniTask();`. It does not look inside another value either: a tuple, an array, `Task.WhenAll(...)`, `SuppressCancellationThrow()`, a `Maybe<Result<T, E>>`. `Maybe<T>` and the result types of other libraries are not covered.
- `NOPE001` reports `await Task.WhenAny(a, b);` for tasks of results, because the statement drops the task that finished first. Write `_ = await Task.WhenAny(a, b);` when the tasks are read afterwards.
- `NOPE002` looks at the catch of everything only: `catch (SystemException)` swallows cancellation too and is not reported. It does not judge conditions: `if (e is IOException) throw;` counts as a rethrow. It trusts a filter on a token: after `catch (OperationCanceledException) when (token.IsCancellationRequested)`, the cancellations of other tokens reach the catch of everything without a report. An `await` inside a nested `try` that handles cancellation itself still counts as an `await` of the outer `try`.

**Severity.** `NOPE001` is a warning: the Unity Console shows it, and by itself it does not stop a compile.

> **If your project turns warnings into errors, an ignored result now fails the compile.** That is the case with `-warnaserror+` in a `csc.rsp`, and with a `.globalconfig` that raises every analyzer diagnostic (`dotnet_analyzer_diagnostic.severity = error`). Handle the result, discard it with `_ =`, or lower the rule to `Info` with one line.

In a ruleset (`Assets/Default.ruleset`), the line is `<Rule Id="NOPE001" Action="Info" />`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<RuleSet Name="NOPE" ToolsVersion="15.0">
  <Rules AnalyzerId="NOPE.Analyzers" RuleNamespace="NOPE.Analyzers">
    <Rule Id="NOPE001" Action="Info" />
  </Rules>
</RuleSet>
```

In a `.globalconfig` (`Assets/Default.globalconfig`), it is `dotnet_diagnostic.NOPE001.severity = suggestion`:

```ini
is_global = true
dotnet_diagnostic.NOPE001.severity = suggestion
```

The `.globalconfig` line needs a compiler from Roslyn 3.11 on: from there, a line that names a rule wins over `dotnet_analyzer_diagnostic.severity`. Every Unity version that CI tests brings one: Roslyn 4.3.1 in Unity 2022.3.62f2 and 6000.0.85f2, 4.10.0 in 6000.6.12f1, 5.6.0 in the Unity 7 alpha. With Roslyn 3.8 or 3.9 the line for every analyzer wins and the ignored result stays an error; there, use the ruleset line or `-nowarn:NOPE001` in a `csc.rsp`. Those two, `dotnet_analyzer_diagnostic.category-NOPE.severity` and the per-site suppressions below work on every compiler.

`NOPE002` is off. It would reach every `catch (Exception)` after an `await` in `Assembly-CSharp` and in every assembly that references NOPE, so a project turns it on when it wants it: `<Rule Id="NOPE002" Action="Warning" />` in the ruleset, or `dotnet_diagnostic.NOPE002.severity = warning` in the `.globalconfig`. Only a line that names `NOPE002` turns it on. `-warnaserror+`, `dotnet_analyzer_diagnostic.severity` and `dotnet_analyzer_diagnostic.category-<name>.severity` leave it off, whatever they are set to.

- `Assets/Default.ruleset` applies to every assembly of the project. A `.ruleset` next to an `.asmdef` applies to that assembly and replaces `Default.ruleset` there.
- `Assets/Default.globalconfig` applies to every assembly too, and a `.globalconfig` next to an `.asmdef` replaces it there. A ruleset does not replace a `.globalconfig`, so name a rule in one of the two files, not in both.
- `Action` is `Error`, `Warning`, `Info`, `Hidden` or `None` (off). In a `.globalconfig` the values are `error`, `warning`, `suggestion`, `silent` and `none`.
- Both rules are in the category `NOPE`. `dotnet_analyzer_diagnostic.category-NOPE.severity` sets `NOPE001`; a line for another category does not reach the rules.
- In an assembly compiled with `-warnaserror+`, `-warnaserror-:NOPE001` in the same `csc.rsp` keeps `NOPE001` a warning. `-warnaserror+:NOPE002` names the rule, so it turns it on as an error.

**Suppressing one place.** `#pragma warning disable NOPE001` around the lines, or `[SuppressMessage("NOPE", "NOPE001")]` on the member. `-nowarn:NOPE001` in a `csc.rsp` switches the rule off for that assembly.

---

## Usage Examples

1. **Chaining multiple checks & async calls** with `Result<int>`:
   ```csharp
    public async UniTask<string> ComplexOperation()
    {
        return await Result.SuccessIf(CheckA(), 0, "CheckA failed!")
            .Bind(_ => FetchDataAsync()) // => UniTask<Result<string>>
            .Ensure(str => !string.IsNullOrEmpty(str), "Empty data!")
            .Map(str => str.Length)
            .Bind(FinalStepAsync)
            .Match(
                onSuccess: val => $"Final OK: {val}",
                onFailure: err => $"Failure: {err}"
            );
    }
   ```

2. **Maybe usage** with dictionary:
   ```csharp
   Dictionary<string,int> dict = new() {
     {"apple", 10}, {"banana", 5}
   };
   var found = dict.TryFind("banana")
       .Where(x => x >= 5)
       .Map(x => x*2) // => Maybe(10)
       .Execute(value => Debug.Log("HasValue: " + value))
       .ExecuteNoValue(() => Debug.LogWarning("Not found or zero"));
   
   // found => Maybe(10)
   ```

3. **Combine / CombineValues**:
   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var merged = Result.CombineValues(r1, r2);
    // => Result<(int,int)>.Success((2,3))
   
    var justCheck = Result.Combine(r1, r2);
    // => Result.Success() or first error
   ```

4. **LINQ with Maybe**:
   ```csharp
   Maybe<int> maybeNum = 10;
   var query =
       from x in maybeNum
       where x > 5
       select x*3;
   // => Maybe(30)
   ```

---

## API Reference

**Result\<T,E\>**
- **Combine** / **CombineValues**
- **SuccessIf**, **FailureIf**, **Of**
- **Bind**, **Map**, **MapError**, **Tap**, **TapError**, **Ensure**, **EnsureWith**, **Check**, **Match**, **Finally**, **Or**, **OrElse**, **GetValueOrDefault**
- With a state: **Map**, **Bind**, **Tap**, **Ensure**, **EnsureWith**, **Match**, **MapError**, **OrElse**, **Finally**, **TapError**, **Check** ([Pipelines that need context](#6-pipelines-that-need-context)).
- **BindSafe**, **MapSafe**, **TapSafe**
- Overloads for sync→async bridging.

**Maybe\<T\>**
- **Map**, **Bind**, **Tap**, **Match**, **Finally**
- **Where**, **TryGetValue**, **FromAlive**, **Execute**, **Or**, **OrElse**, **ToResult**, **ToResultWith**, **GetValueOrThrow**, etc. (plus opt-in Unity liveness extensions **WhereAlive** and **TryGetAlive** in `NOPE.Runtime.UnityKit`).
- With a state: **Map**, **Bind**, **Tap**, **Where**, **Match**, **ToResultWith** ([Pipelines that need context](#6-pipelines-that-need-context)).
- **TryFind**, **TryFirst**, **TryLast**, **Choose** from collections.
- LINQ operators: **Select**, **SelectMany**, **Where**.

**Unity adapters** (`NOPE.Runtime.UnityKit`)
- **NopeWebRequest**: **GetTextUniTask** / **GetBytesUniTask** / **SendUniTask**, the **Awaitable** twins, **ToResult**.
- **NopeJson**: **FromJson**, **FromJsonOverwrite**. Error type **NopeError** / **NopeErrorKind**.

> For the complete list, see the `.cs` files in `NOPE.Runtime.Core.Result` / `NOPE.Runtime.Core.Maybe` / `NOPE.Runtime.UnityKit`.

---

## License

**MIT** License.  
Contributions & Pull requests are welcome.

---