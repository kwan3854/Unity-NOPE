# 5. Unity semantics

Baseline: NOPE 1.4.1 (`develop` @ `6abe4a6`), Unity 6000.3.30f1, and Unity 7000.0.0a23 for the CoreCLR player.
The probes quoted here are in [`experiments/NopeAudit/unity/Probes.cs`](experiments/NopeAudit/unity/Probes.cs);
their output for the Editor, a Mono player, an IL2CPP player and a Unity 7 CoreCLR player is in
[`results/SUMMARY.md`](experiments/NopeAudit/results/SUMMARY.md).

## U-1. `Maybe<T>.From` and destroyed Unity objects

**Mechanism.** `Maybe<T>.From(value)` tests `value == null` on an unconstrained `T`. For a generic `T` that is a
reference comparison. Unity's "null" for a destroyed object is not a null reference: `UnityEngine.Object`
overloads `==`, and that overload is only used when the static type is a Unity type. So:

```csharp
Destroy(enemy);                       // later in the frame, or DestroyImmediate
Maybe<Enemy> m = enemy;               // implicit conversion calls From
if (m.HasValue) m.Value.TakeDamage(); // HasValue is true -> MissingReferenceException
```

`Maybe<T>` promises "a value or nothing", and for Unity objects it currently means "a reference that may be dead".

A second case exists only in the Editor. `GetComponent<T>()` for a component that is not there returns a real
null in a player. In the Editor it returns a placeholder object that compares equal to null, so that using it
throws `MissingComponentException` with a readable message. `Maybe<T>.From(GetComponent<T>())` therefore has a
value in the Editor and none in a player: the same line behaves differently in Play Mode and in the build.
`TryGetComponent` gives a real null everywhere.

**Evidence.**

Unity 6000.3.30f1 for the first three columns, a Unity 7000.0.0a23 CoreCLR player for the last. The Editor
column is the same with Debug and Release code optimization.

| Observation | Editor | Mono player | IL2CPP player | Unity 7 CoreCLR player |
|---|---|---|---|---|
| Destroyed `GameObject`: `go == null` | true | true | true | true |
| `ReferenceEquals(go, null)` | false | false | false | false |
| `go.Equals(null)` | true | true | true | true |
| `Maybe<GameObject>.From(go).HasValue` | **true** | **true** | **true** | **true** |
| implicit conversion to `Maybe<GameObject>`, `HasValue` | **true** | **true** | **true** | **true** |
| Missing component, `c = GetComponent<Camera>()`: `c == null` | true | true | true | true |
| `ReferenceEquals(c, null)` | false | true | true | true |
| `Maybe<Camera>.From(c).HasValue` | **true** | false | false | false |
| `TryGetComponent(out c)`, then `Maybe<Camera>.From(c).HasValue` | false | false | false | false |

The move to CoreCLR does not change any of this: a destroyed object is still a live managed reference.

**Options.**

| | Change | Breaking? |
|---|---|---|
| A | Document it. Tell users to write `obj != null ? Maybe<T>.From(obj) : Maybe<T>.None`. | No |
| B | Add `obj.ToMaybe()` for `T : UnityEngine.Object`, which uses Unity's null check, and an analyzer warning on `Maybe<T>.From(x)` and the implicit conversion when `T` is a Unity type. | No, additive |
| C | Make `From` itself Unity-aware. | Yes |

Option C does not need a reference to `UnityEngine`. `UnityEngine.Object` overrides `Equals(object)`, and
`destroyed.Equals(null)` returns `true` (see the probe). The check can be limited to types that could hold a Unity
object, decided once per `T`:

```csharp
public static Maybe<T> From(T value)
{
    if (value == null) return None;
    if (MaybeTraits<T>.MayHoldUnityObject && value.Equals(null)) return None;
    return new Maybe<T>(value, true);
}
// MayHoldUnityObject: true if T derives from a type named UnityEngine.Object, is an interface, or is System.Object.
// false for value types and for every other class (a non-Unity class cannot have a Unity subclass).
```

Value types and ordinary classes pay one read of a static flag per `T`. That is a constant after tiering on
CoreCLR; on IL2CPP it has not been checked. A static field of a generic class can cost a class-initialization
check and a load per call there, on a path where IL2CPP today removes the `null` check for value types entirely
([P-8](01-runtime-performance.md#p-8-null-checks-on-a-generic-t)). Before #110 is taken, the generated C++ for
`Maybe<int>.From` must show no added work, or the value-type case moves out of the static read (for example
behind `typeof(T).IsValueType`, if IL2CPP folds that per instantiation). Interfaces and `object` pay a virtual
call — which also invokes user code (`Equals(null)`): a user override that dereferences its argument will throw
out of `From` (and the implicit conversion), and one that returns `true` turns a live value into `None`. Option C
makes the Editor agree with the player for a missing component and covers `Maybe<IWeapon>` automatically, though
note that option B (`NOPE.Unity`) can also cover interface-typed holders through a `where T : class` helper that
checks `value is UnityEngine.Object` at run time (because `NOPE.Unity` may reference `UnityEngine`).

Option C reaches every path that constructs a `Maybe<T>` through `From`: not only `From` and the implicit
conversion, but also `Map`, `Select`, `TryFirst`, `TryLast` and `TryFind` (contract rule X4). For example,
`enemies.TryFirst()` on a list whose element 0 is destroyed and element 1 is alive returns `None` (neither the
dead reference nor the first live enemy). It also only checks at construction: a `Maybe<T>` created before
`Destroy(obj)` continues to hold the dead reference later.

It is breaking because results change: code that today gets `HasValue == true` for a destroyed object and then
handles the dead reference itself would get `None`.

**Recommendation.** B in 1.6 (#85, filed by the positioning work as a `NOPE.Unity`
assembly); C as a 2.0 design input (#110, label `2.0-design`). The positioning document prefers to stop at B and
describes C as needing a type test per call and an engine reference in the core. The sketch above needs
neither, so the decision in #110 is about behavior only.

## U-2. `default(Result<T, E>)` is a failure with a default error

**Mechanism.** `Result<T, E>` is a struct, so `default`, `new Result<T, E>()`, an unassigned field and every slot
of a new array are valid values. All fields are zero: `IsSuccess == false`, and `Error` returns `default(E)`,
which is `null` for a reference type.

**Evidence.** `default(Result<int, string>)` reports `IsSuccess == false`, `IsFailure == true` and `Error == null`, identically in the Editor, a Mono player, an IL2CPP player and a Unity 7 CoreCLR player.

A `Match(onFailure: e => e.Message)` on such a value throws `NullReferenceException` far from the cause. R3's
`Result` makes the opposite choice (`default` is success), so there is no ecosystem convention to follow.

**Options.**

| | Change | Verdict |
|---|---|---|
| A | Document: "`default(Result<T, E>)` is a failure whose error is `default(E)`". Show it in `ToString()`. Analyzer warning on `default(Result<,>)` and `new Result<,>()`. | **Yes** |
| B | Track "uninitialized" as a third state and throw from `Error` | No. Breaking, and `IsFailure` could no longer be `!IsSuccess`. |
| C | Make `default` a success | No. Silent success with a default value is worse than a failure with a null error. |

`Success(null)` and `Failure(null)` are also accepted today. Adding argument checks would change behavior and cost
a branch on the hot path. Nullable annotations on the public API (#107) express the intent at compile
time instead.

**Issues:** #90 (`ToString`), #92 (documentation), #84 (analyzer rule, proposed in the audit's comment there).

## U-3. `ToString` and the debugger

**Resolved in 1.7.0 by #90**: `Success(42)` / `Failure(NotFound)`, `Some(42)` / `None`, `()`, `[DebuggerDisplay]` and
`Deconstruct` (extension methods); the text is in [behavior-contract.md](../testing/behavior-contract.md), section 2. The message of `Value` on a
failure stays as it was: naming the error means boxing it on the getter's call path (in the getter or in a helper it
calls), and Burst does not compile a method that boxes, nor one that calls such a method (`BC1020`), so every Burst job
that reads `Value` of a `Result` with an unmanaged error would stop compiling.
The audit's finding below describes 1.6.0.

**Mechanism.** Neither `Result<T, E>`, `Maybe<T>` nor `Unit` overrides `ToString()`.

**Evidence.** In the Editor, a Mono player and an IL2CPP player alike, `Result<int, string>.Success(1).ToString()` returns

``NOPE.Runtime.Core.Result.Result`2[[System.Int32, mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089],[System.String, mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089]]``

and `Maybe<int>.From(1)` and `default(Unit)` print their type names the same way. A Unity 7 CoreCLR player prints the shorter form of the same thing,
``NOPE.Runtime.Core.Result.Result`2[System.Int32,System.String]``, so the text also differs between runtimes.

`Debug.Log(result)` prints a type name. The debugger shows `_value`, `_error` and a backing field, and the reader
has to work out which one is meaningful.

**Fix.**

| Type | `ToString()` |
|---|---|
| `Result<T, E>` | `Success(42)` / `Failure(NotFound)` |
| `Maybe<T>` | `Some(42)` / `None` |
| `Unit` | `()` |

Add `[DebuggerDisplay]` with the same text. Include the error in the exception thrown by `Value` on a failed
result ("Attempted to access Value of a failed Result. Error: NotFound"), built inside the throw helper so the
success path pays nothing.

**Breaking?** No by the project's policy. The strings change, but the current output carries no information
anyone could depend on. The behavior contract pins the current exception message of `Value` on a failed result
(section 2), so that entry changes with #90.
**Issue:** #90.

## U-4. Domain reload disabled

With *Enter Play Mode Options* and domain reload off, static fields survive from one play session to the next.

**Evidence.** The runtime declares one static field, `Unit.Value`, which is `readonly` and has nothing in it
(checked by script over `Packages/Unity-NOPE/Runtime`). The only other statics are the compiler-generated caches
for non-capturing lambdas, which hold stateless delegates.

**Rule.** The core keeps it that way: no mutable static state, no global configuration switches, no pools of its
own. A per-`T` trait such as `MaybeTraits<T>` (U-1) is allowed because it is immutable and derived from the type.
A reflection test should enforce the rule (proposed to #52).

This rule is also why the cancellation policy in
[A-7](02-async-architecture.md#a-7-cancellation-becomes-a-failure-value) is a parameter and not a global setting.

## U-5. Other Unity-specific notes

- **IL2CPP and AOT.** The runtime uses no reflection and no generic virtual methods, which are the two usual
  causes of AOT failures. Every generic instantiation is visible to IL2CPP at build time, and nothing in the
  runtime is reached only by name, so no `link.xml` is needed. The stripping level does decide how much unused
  NOPE code stays in the build: all of it at the default level, none at *High*
  ([A-10](02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)).
- **Inspector serialization.** `Maybe<T>` and `Result<T, E>` have private `readonly` fields and are not
  serializable. That is correct for them. The serializable optional for the Inspector is a separate, mutable
  type, `SerializableMaybe<T>` (#85): in `NOPE.Runtime` under `NOPE.Runtime.UnityKit`, like the liveness helpers of
  #148, with `ToMaybe()` built on `Maybe<T>.FromAlive`, and its property drawer in the Editor-only `NOPE.Editor`.
- **Burst and jobs.** `Result<T, E>` and `Maybe<T>` with unmanaged arguments are themselves unmanaged and compile
  under Burst (`TryGetValue`, `Deconstruct`, `GetValueOrDefault` included), but every combinator takes a
  delegate, which Burst cannot compile (`BC1016`). Type-level compatibility is documented
  (`Packages/Unity-NOPE/Documentation~/performance.md#burst`) and tested in Unity CI (`Assets/Tests/Burst`, #93).
  **Decision (#93):** Burst-compatible operators (built on the struct-functor prototype in
  `docs/design/experiments/positioning/Scenarios/NopePrototypes.cs`) are added only on request, in their own separate
  assembly — never in `NOPE.Runtime`.
- **`Result.Of` catches everything**, including `NullReferenceException` and `MissingReferenceException`. That is
  the documented purpose of the method, but it also converts programming errors into domain failures. The README
  should recommend narrow use at I/O boundaries.
