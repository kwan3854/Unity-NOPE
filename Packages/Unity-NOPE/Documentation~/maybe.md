# Maybe\<T\> Usage

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/maybe.md) · [日本語](ja/maybe.md) · [中文](zh-CN/maybe.md)</sub>

`Maybe<T>` represents an optional value (like a `Nullable<T>` but without boxing and no null checks).

```csharp
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => no value
```

## 1) Creating a Maybe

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

## 2) Key Maybe Methods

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

## 3) Collection Helpers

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

  `TryFind` takes a `Dictionary<TKey, TValue>`, an `IDictionary<TKey, TValue>` or an `IReadOnlyDictionary<TKey, TValue>`. A `Dictionary` is searched directly, not through an interface. `SortedDictionary`, `ConcurrentDictionary`, `ReadOnlyDictionary`, `SortedList` and your own types that implement both interfaces use the `IDictionary` overload, as before. A key that maps to `null` gives `None`. **If your project has a `TryFind` extension of its own on a dictionary (or uses CSharpFunctionalExtensions'), read the CHANGELOG entry of #103:** one on `Dictionary` imported next to NOPE's namespace is now ambiguous (CS0121), and one on `IReadOnlyDictionary` stops being called only when `using NOPE.Runtime.Core.Maybe;` sits in an inner scope relative to it: inside your `namespace` block (or after a file-scoped `namespace`) while your helper is imported at the top of the file. With both `using`s at the same level, inside the `namespace` block included, yours is still called. CSharpFunctionalExtensions' `TryFind` returns its own `Maybe`, so a call that moves to NOPE's returns NOPE's `Maybe<TValue>`, and a `null` dictionary throws `ArgumentNullException` instead of `NullReferenceException`.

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

  An array, a `List<T>` or any other `IList<T>` / `IReadOnlyList<T>` is read by index: `TryFirst()` and `TryLast()` allocate nothing, and `TryLast()` does not walk the list. With a predicate, an array or a `List<T>` allocates nothing either. A first (or last) element that is `null` gives `None`, the same as an empty sequence.

- `Choose(...)` to filter out None from a sequence of `Maybe<T>`.
  ```csharp
  List<Maybe<int>> list = new() { Maybe<int>.From(1), Maybe<int>.None, Maybe<int>.From(3) };
  List<int> chosen = list.Choose().ToList();
  
  Assert.AreEqual(2, chosen.Count);
  Assert.AreEqual(1, chosen[0]);
  Assert.AreEqual(3, chosen[1]);
  ```

## 4) LINQ Integration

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

## 5) Unity Object Liveness (Destroyed Objects)

In Unity, a destroyed `UnityEngine.Object` still holds a non-null C# wrapper reference ("fake null"). For backward compatibility in 1.x, `Maybe<T>.From(destroyedObject)` and `Maybe<T>` equality do not treat a destroyed Unity object as `None`.

When holding a `UnityEngine.Object` (or an interface / `object` whose runtime value may be a `UnityEngine.Object`), use the opt-in liveness helpers:

- **`Maybe<T>.FromAlive(value)`** (in `NOPE.Runtime.Core.Maybe`) — returns `Maybe<T>.None` when `value` is `null` or a destroyed `UnityEngine.Object`; otherwise `Maybe<T>.From(value)`.
- **`maybe.WhereAlive()`** (in opt-in namespace **`NOPE.Runtime.UnityKit`**) — checks liveness at call time and returns `Maybe<T>.None` if `maybe` is `None` or its value has been destroyed; otherwise returns `maybe`. Also has `UniTask<Maybe<T>>` (`NOPE_UNITASK`) and `Awaitable<Maybe<T>>` (`NOPE_AWAITABLE`) overloads for values that may be destroyed across an `await` boundary.
- **`maybe.TryGetAlive(out T value)`** (in opt-in namespace **`NOPE.Runtime.UnityKit`**) — checks liveness at call time; returns `true` and outputs `value` when alive, or `false` with `value = default` when `None` or destroyed.

Import `using NOPE.Runtime.UnityKit;` to opt into `WhereAlive` and `TryGetAlive`. Keeping the extensions in `NOPE.Runtime.UnityKit` ensures existing code that imports only `NOPE.Runtime.Core.Maybe` alongside project-defined `WhereAlive` / `TryGetAlive` extensions never hits `CS0121` or silent rebinding, and avoids shadowing the root `Unity.*` namespace inside `NOPE.Runtime.*`.

```csharp
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit; // opt-in for WhereAlive and TryGetAlive

// Guard style in Update / LateUpdate (TryGetAlive allocates nothing; checked at each call):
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
- **Main thread:** Call `FromAlive`, `WhereAlive`, and `TryGetAlive` on the Unity main thread when holding a `UnityEngine.Object` (just like any `UnityEngine.Object` access). In the Unity Editor (seen on 6000.0 and 6000.3), Unity's `== null` check throws `InvalidOperationException` off the main thread for destroyed non-script objects such as `GameObject` or `Transform`. Async `WhereAlive()` adds **no** thread switch: it checks liveness where the code after its `await` resumes. With UniTask, that is the thread that completes the receiver. With `Awaitable`, Unity decides by the receiver: an `AwaitableCompletionSource` resumes on the thread that completes it, and an `async Awaitable` method resumes on the kind of thread that started it, so on the main thread when it was started there, whichever thread it finished on. If the receiver can resume on a background thread, switch back to the main thread before calling `WhereAlive()`.
- Liveness is checked on every call without caching, so `Object.Destroy(obj)` remains alive during the current frame and becomes `None` on the next frame (while `Object.DestroyImmediate(obj)` becomes `None` immediately).
- Works for `T : UnityEngine.Object`, interfaces, and `object` without invoking user `Equals(null)` overrides.
- `Maybe<T>.From` and `Maybe<T>` equality (`==`, `Equals`, `GetHashCode`) remain unchanged; equality and hash follow liveness on the `Maybe<T>` returned by `FromAlive` or `WhereAlive` (`maybe.WhereAlive() == Maybe<T>.None`).
- Outside Unity (`!UNITY_5_3_OR_NEWER`), every non-null value is treated as alive and the core stays engine-free. If you embed NOPE's runtime sources inside a custom Unity `.asmdef` with `"noEngineReferences": true`, omit `Maybe.Alive.cs`, `MaybeAliveExtensions.cs` and `SerializableMaybe.cs`, and also the Unity adapters `Runtime/Core/Unity/NopeJson.cs` and `NopeWebRequest*.cs` (or drop the `versionDefines` for `com.unity.modules.unitywebrequest` and `com.unity.modules.jsonserialize`), because the adapters use `UnityEngine` whenever those modules are present.

## 6) Inspector Fields: `SerializableMaybe<T>`

Unity does not serialize `Maybe<T>`. For an optional field that is set in the Inspector, such as an override or a target, use `SerializableMaybe<T>` (in **`NOPE.Runtime.UnityKit`**) and call `ToMaybe()` where the code reads it:

```csharp
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using UnityEngine;

public sealed class Turret : MonoBehaviour
{
    [SerializeField] private SerializableMaybe<float> _rangeOverride; // toggle off: the default range
    [SerializeField] private SerializableMaybe<Transform> _target;    // toggle on, nothing assigned: None
    [SerializeField] private List<SerializableMaybe<int>> _ammoPerWave;

    private float Range => _rangeOverride.ToMaybe().GetValueOrDefault(10f);

    private void Update()
    {
        if (_target.ToMaybe().TryGetValue(out var target))
            transform.LookAt(target);
    }
}
```

- The Inspector shows a toggle and the value, which is disabled while the toggle is off. The drawer is in the package's Editor assembly, for UI Toolkit and IMGUI inspectors, and never reaches a player.
- `ToMaybe()` is `None` while the toggle is off, and otherwise `Maybe<T>.FromAlive(value)`: a `null` value and a `UnityEngine.Object` that is unassigned, missing or destroyed are `None`. It allocates nothing. For Unity objects, call it on the main thread, as `FromAlive`.
- Unity saves it in scenes, prefabs and ScriptableObjects, alone or in a `List<T>`, for any `T` that Unity serializes: `int`, `string`, enums, `UnityEngine.Object` references, `[Serializable]` structs and classes.
- Unity keeps the value while the toggle is off, so turning the toggle on again restores it. Even though Unity materializes `""` for `string` or a default instance for a `[Serializable]` class in the value field, the toggle (`_hasValue`) decides, so `None` round-trips as `None`; turning the toggle on in the Inspector returns that materialized value from `ToMaybe()`.
- In code: `new SerializableMaybe<int>(5)`, `new SerializableMaybe<T>(null)` gives `None` (toggle off, matching `Maybe<T>.From(null)`), and `SerializableMaybe<int>.None` is the same as `default`. `SerializableMaybe<T>` does not override value equality; compare values via `ToMaybe()`.
