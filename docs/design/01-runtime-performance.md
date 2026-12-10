# 1. Runtime performance model: Mono, IL2CPP, CoreCLR

Baseline: NOPE 1.4.1 (`develop` @ `6abe4a6`). Every number below comes from the reproducible harness in
[`experiments/NopeAudit`](experiments/NopeAudit/README.md); the raw tables are in
[`experiments/NopeAudit/results`](experiments/NopeAudit/results/SUMMARY.md). Method and caveats are in
[7. Benchmark methodology](07-benchmark-methodology.md).

- **current** is the shipping package, compiled from `Packages/Unity-NOPE/Runtime`.
- **next** is a prototype of the changes proposed here ([`Prototype.cs`](experiments/NopeAudit/src/Prototype/Prototype.cs)).
- **next+inline** is the prototype with `AggressiveInlining` on the small extension methods.

All three run the same scenario source and must produce the same checksum. Times are the median nanoseconds for
one pipeline (4–5 chained operations), measured on an Apple M4 Max with .NET 9.0.3 and Unity 6000.3.30f1 (IL2CPP
builds use *Faster runtime*, *Release* compiler configuration, *Minimal* managed stripping unless *Master* is
stated explicitly).

## 1.1 The short version

| Runtime | What a `Map → Bind → Ensure → Tap → Match` pipeline costs today | What dominates |
|---|---:|---|
| CoreCLR (.NET 9 console, and a Unity 7000.0.0a23 player) | 4 ns | Delegate calls, and whatever dynamic PGO does not see through. |
| IL2CPP, *Faster runtime* (*Release*) | 15 ns | Out-of-line calls to `Value`, `Error`, `Success`, `Failure`, plus delegate calls. |
| Mono JIT (Unity player) | 49 ns | The same out-of-line calls, struct copies, and no inlining across them. |
| IL2CPP, *Faster (smaller) builds* | 185 ns | Fully shared generic code: every value is handled through `memcpy` and run-time size lookups. |

Three conclusions shape the rest of this document:

1. **CoreCLR hides most of the library's overhead; Mono and IL2CPP do not.** One internal change is worth
   1.6–2.9× on Mono and IL2CPP (*Release*) in every `Result` scenario — and holds with 12–24 call sites per
   combinator and under IL2CPP *Master* at 1.6–2.1× ([P-1](#p-1-accessors-and-factories-are-called-out-of-line)).
   On CoreCLR the same change is neutral with PGO off, warm-up-order-dependent under dynamic PGO in a small
   mixed suite (0.5–2.0× in S2 across execution orders), 1.0–1.4× with 12–24 call sites per combinator, 1.86× in
   isolated S1 (100% ok), and 9–11% slower in S3 on .NET 9 in every order. A CoreCLR-only micro-benchmark would
   have misjudged it.
2. **The biggest wins are structural, and they hold on every runtime**: removing closures
   ([P-4](#p-4-captured-state-allocates-on-every-call), [P-5](#p-5-mapsafe-and-bindsafe-allocate-a-closure-and-a-delegate-per-call)),
   removing LINQ ([P-6](#p-6-combinevaluesparams-uses-linq)), and skipping async state machines when nothing is pending
   ([2. Async architecture](02-async-architecture.md)).
3. **The IL2CPP code generation setting matters more than anything the library can do.** *Faster (smaller) builds*
   makes the same pipelines 4–22× slower ([P-9](#p-9-il2cpp-faster-smaller-builds-costs-an-order-of-magnitude)).

## 1.2 How each runtime compiles NOPE

### CoreCLR (.NET 9, and the Unity 7 player)

- `Result<T, E>` code is specialized for each value-type instantiation. Reference-type arguments share one
  canonical body.
- Tiered compilation with dynamic PGO inlines the small extension methods and the property getters. The
  redundant `IsSuccess` re-check inside `Value` disappears, and so does the `throw` path.
- Delegate calls are the real cost. Dynamic PGO can turn a delegate call into a guarded direct call and inline
  the lambda, and it decides from a profile that belongs to the *callee*. A library method's profile is therefore
  a blend of everything that calls it. With one call site the optimization works every time. With many it becomes
  unreliable, and the current code and the prototype react to that differently. See
  [P-1](#p-1-accessors-and-factories-are-called-out-of-line).
- Unity 7000.0.0a23 runs players on CoreCLR (it reports .NET 10.0.10-dev). The audit player was built and
  measured there too. One trap is specific to it: see
  [P-13](#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default).

### Mono JIT (Unity 6 Editor and Mono players)

- One compilation tier, no profile data. Value-type instantiations are specialized, reference types are shared.
- The inliner only takes very small methods unless they are marked `AggressiveInlining`. `Value` and `Error`
  contain a `throw new InvalidOperationException(...)` and are not inlined. Neither are the static factories
  when they are reached through an implicit conversion (`op_Implicit` → `Success` → constructor).
- Struct returns are copied at every step. A pipeline of five operations copies the result at least ten times.

### IL2CPP (AOT, all Unity 6 mobile/console/WebGL targets, and AOT targets in Unity 7)

- C# becomes C++. With *Faster runtime* each value-type instantiation gets its own function. Enums share
  code by underlying type, so `Result<int, ErrorCode>` and `Result<int, OtherEnum>` are one function
  (`..._TisInt32Enum_...`). Reference types share a `RuntimeObject*` body.
- The C++ compiler inlines only inside one translation unit, and IL2CPP spreads generic code over hundreds
  of files (445 in the audit player). IL2CPP itself inlines trivial field getters (`get_IsSuccess` becomes
  `..._inline`), and it emits a `static inline` copy of any method marked `AggressiveInlining`. Nothing else
  crosses a file boundary.
- Generated code for the shipping `Map<int, int, ErrorCode>`:

  ```cpp
  // ResultExtensions_Map_TisInt32_..._TisInt32Enum_..._gshared   (GenericMethods__N.cpp)
  il2cpp_rgctx_method_init(method);                      // lazy metadata init check
  bool ok = Result_2_get_IsSuccess_..._inline(&result);  // inlined by IL2CPP
  if (!ok) {
      int32_t e = Result_2_get_Error_...(&result);       // call into Generics__89.cpp: re-checks, may throw
      return Result_2_Failure_...(e);                    // call
  }
  int32_t v = Result_2_get_Value_...(&result);           // call into Generics__89.cpp: re-checks, may throw
  NullCheck(selector);
  int32_t r = Func_2_Invoke_..._inline(selector, v);     // one indirect call through invoke_impl
  return Result_2_Success_...(r);                        // call
  ```

  The prototype reads `result.____isSuccess`, `result.____value` and `result.____error` directly and constructs
  the return value in place. Only the delegate call remains.

## 1.3 Findings

Each finding lists the mechanism, the evidence, the fix, and whether the fix is breaking.

### P-1. Accessors and factories are called out of line

**Mechanism.** Every combinator is written against the public surface:

```csharp
return result.IsSuccess
    ? Result<TNew, E>.Success(selector(result.Value))   // Value re-checks IsSuccess and can throw
    : Result<TNew, E>.Failure(result.Error);            // Error re-checks IsFailure and can throw
```

`Value` and `Error` contain a second branch and a `throw` expression. On CoreCLR the JIT inlines the getter and
removes the dead branch. On Mono the getter is a real call. On IL2CPP it is a call into another translation unit
that also sets up exception metadata. `Success`/`Failure` add one more call each.

**Evidence** (ns per pipeline, current → next → next+inline):

| Scenario | CoreCLR isolated | Mono player | IL2CPP Faster runtime (*Release*) |
|---|---:|---:|---:|
| S1 `Result<int, enum>`, 100% ok | 3.99 → 2.14 → 2.14 | 48.6 → 33.0 → 28.1 | 15.3 → 9.3 → 7.1 |
| S1 50% ok | 2.42 → 2.84 → 2.53 | 47.0 → 29.5 → 24.9 | 13.7 → 8.3 → 4.8 |
| S2 `Result<class, string>` | 3.50 → 3.50 → 3.50 | 144.7 → 84.2 → 78.2 | 24.9 → 18.2 → 15.7 |
| S3 48-byte struct payload | 13.9 → 15.3 → 15.4 | 117.3 → 69.3 → 62.5 | 41.0 → 22.4 → 14.9 |
| S6 `CombineValues` 3-tuple | 2.12 → 2.07 → 2.05 | 46.0 → 24.4 → 24.5 | 13.7 → 6.4 → 5.6 |

On CoreCLR the answer depends on how the benchmark is built
([B-4](07-benchmark-methodology.md#b-4-coreclr-results-are-reported-in-two-modes)). Same three columns, four
ways of running them:

| Scenario, CoreCLR | .NET 9, isolated | .NET 9, mixed (documented order; see point 2) | .NET 9, mixed, PGO off | Unity 7 player (.NET 10), mixed (documented order; see point 2) |
|---|---:|---:|---:|---:|
| S1 100% ok | 3.99 → 2.14 → 2.14 | 4.06 → 2.17 → 2.22 | 6.34 → 6.36 → 6.34 | 4.14 → 2.38 → 2.41 |
| S1 50% ok | 2.42 → 2.84 → 2.53 | 4.67 → 2.99 → 2.82 | 5.55 → 5.57 → 5.66 | 4.42 → 2.83 → 2.72 |
| S2 `Result<class, string>` | 3.50 → 3.50 → 3.50 | 7.14 → 3.59 → 3.58 | 7.27 → 7.32 → 7.31 | 6.41 → 2.94 → 2.94 |
| S3 48-byte struct payload | 13.9 → 15.3 → 15.4 | 13.9 → 15.3 → 15.4 | 14.5 → 14.6 → 14.6 | 24.6 → 16.4 → 16.5 |
| S6 `CombineValues` 3-tuple | 2.12 → 2.07 → 2.05 | 4.92 → 2.65 → 2.63 | 2.88 → 2.87 → 2.88 | 3.86 → 2.59 → 2.54 |

1. **In isolation the change looks like almost nothing.** One scenario per process, one call site per method:
   S1 at 50%, S2 and S6 are within 5%. Only S1 at 100% success gains (1.86×), and that holds in both variant
   orders.
2. **In the documented mixed order the table shows 1.5–2.2×, but that is a dynamic-PGO warm-up-order effect,
   not a general CoreCLR win.** With PGO off the three variants cost the same in both modes, so every difference
   in this table comes from dynamic PGO. Reversing the scenario order collapses S1, S2 and S6 to within ~5% of
   1.0× on both .NET 9 and the Unity 7 player (S1 100% ok becomes 0.94–1.00×); reversing the variant order flips
   S2 from ~2.0× to 0.46–0.51× (Claude Opus review of #114, §2.1). With 12–24 distinct call sites per combinator,
   where no single delegate target dominates the profile, CoreCLR measures 1.0–1.4× (review §2.2), while Mono
   and IL2CPP keep their 1.6–2.7× gains. The real lesson on CoreCLR is that a single-call-site benchmark
   overstates PGO devirtualization (`current` S2: 3.50 ns isolated vs 7.14 ns mixed), and a fixed-order mixed
   benchmark biases PGO toward whichever variant warms first.
3. **The attribute is not what helps here.** `next` and `next+inline` differ by no more than the run-to-run
   variation on CoreCLR. The JIT inlines the combinators into the scenario method in every case: the
   disassembly of the S2 method (`DOTNET_JitDisasm`) lists the same twelve profiled inlinees for the current
   code and for the prototype, in both modes. What differs is which delegate call gets devirtualized under the
   recorded profile: in the documented order the prototype's optimized body is 956 bytes in both modes, while
   the current code's is 956 bytes in isolation and 1,048 bytes, with one more out-of-line call, in the mixed
   process.
4. **S3 changes sign between runtime versions, in every order.** On .NET 9 the prototype is 9–11% slower in
   isolated and mixed modes across every execution order, and equal with PGO off. In the Unity 7 player
   (.NET 10) it is ~1.50× faster in every order, because the current code costs 24.6 ns there against 13.9 ns on
   .NET 9. The cause on .NET 9 was not isolated because the prototype changes field order, construction and
   accessors together; #98 carries isolating or justifying it as an acceptance criterion.
5. **The documented-order S4 slowdown is the mirror image of S2.** Both S2 and S4 call the same `Ensure`, `Map`
   and `Match` instantiations over `Result<Entity, string>` with different lambdas. Whichever variant warms
   first gets "S2 slow, S4 fast", and the others get "S2 fast, S4 slow". In the documented order (`current`
   first) S4 looks 8–20% slower (16.0 → 19.0 ns on .NET 9, 19.2 → 21.7 ns in Unity 7); reversing variant order
   flips it to 1.18–1.19× *faster*, and reversing scenario order brings it to 0.94–0.99×. It is not a real
   regression of #98, and the state-passing overloads make the capturing path moot anyway
   ([P-4](#p-4-captured-state-allocates-on-every-call)).

**Fix.**

1. Inside the library, read the fields directly (`internal readonly` fields, or `internal` unchecked accessors).
   The public `Value`/`Error` keep their checks.
2. Move the `throw` into a `ThrowHelper` method marked `NoInlining`, so the getters become small enough to inline
   everywhere.
3. Mark the getters, the constructor and the factories `AggressiveInlining`.
4. Construct results with the constructor, not through implicit conversions.

**Breaking?** No. Public API, behavior and exception messages are unchanged.
**Issue:** #98.

### P-2. Field order wastes 8 bytes on Mono and IL2CPP

**Mechanism.** The fields are declared `_value`, `_error`, then the `IsSuccess` backing field. CoreCLR reorders
fields of generic structs that contain references. Mono and IL2CPP keep declaration order, so
`Result<int, string>` is laid out as `int`, 4 bytes padding, reference, `bool`, 7 bytes padding.

**Evidence** (`UnsafeUtility.SizeOf<T>()` in the players, `Unsafe.SizeOf<T>()` on CoreCLR):

| Type | CoreCLR | Mono / IL2CPP today | Mono / IL2CPP with `_value, _isSuccess, _error` |
|---|---:|---:|---:|
| `Result<int, string>` | 16 | 24 | 16 |
| `Result<bool, string>` | 16 | 24 | 16 |
| `Result<Unit, string>` | 16 | 24 | 16 |
| `Result<int, ErrorCode>` | 12 | 12 | 12 |
| `Result<Entity, ErrorCode>` | 16 | 16 | 16 |
| `Result<Entity, string>` | 24 | 24 | 24 |
| `Result<HitInfo, ErrorCode>` (48-byte payload) | 56 | 56 | 56 |

`Result<Unit, string>` and `Result<bool, string>` are what a "did it work" method returns, so the affected
shapes are common. A 16-byte struct is returned in two registers on arm64 and x64; a 24-byte struct is returned
through a hidden pointer. The size is measured. The speed effect of this change alone was not isolated, because
no scenario in the suite separates it from P-1.

**Fix.** Declare the fields as `_value`, `_isSuccess`, `_error`. No measured shape gets larger.

**Breaking?** No for supported use. The layout of a struct with private fields is not public API. Code that
reinterprets `Result<T, E>` bytes (`UnsafeUtility.As`, `MemoryMarshal`, raw `NativeArray` persistence) would see
the change; the release notes should say so.
**Issue:** #98 (same change set as P-1).

### P-3. `AggressiveInlining` on the small combinators

**Mechanism.** `Map`, `Bind`, `Tap`, `Ensure`, `Match`, `MapError`, `Where`, `GetValueOrDefault` are a branch, a
delegate call and a constructor. Inlined, the result never leaves registers between steps and the branch on
`IsSuccess` is folded with the previous step's. Mono inlines them only when asked. IL2CPP can only inline them
across files when asked.

**Evidence.** The `next → next+inline` columns above isolate this. Mono: 7–15% faster on S1–S3, 30% on the `Maybe`
pipeline (S7: 42.5 → 29.5), and 1.76× faster in the 24-method X1 benchmark (54.7 → 31.0 ns). IL2CPP *Release*:
24–42% faster on S1 and S3. IL2CPP *Master* (the compiler configuration Unity recommends for shipping builds,
measured in the #114 review §2.4): **no gain, and S3 is 11–13% slower** (X2 and X3 up to 9% slower), while the
underlying P-1/P-2 change (`current → next`) still wins 1.6–2.1×. CoreCLR: no change, in isolation or with mixed
call sites, on .NET 9 or in the Unity 7 player; the JIT already inlines the prototype's bodies without being asked
([P-1](#p-1-accessors-and-factories-are-called-out-of-line), point 3).

**Cost.** Inlining copies code into every call site. Measured on the audit player (IL2CPP *Release*, *Faster
runtime*, all 15 scenarios, ~35 call sites): compiled C# grows from 35,531,048 to 35,533,172 bytes (+2,124 B).
Measured over 180 call sites in the #114 review (§2.3): about 200–230 B per five-step pipeline, roughly 40–46 B
per combinator call — so 1,000 to 2,000 call sites pay 40 to 90 KB. That is small next to the async overloads
([A-10](02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)) and a fair price on Mono, but buys
nothing under IL2CPP *Master*.

**Fix.** Evaluate `AggressiveInlining` on the synchronous combinators listed above under IL2CPP *Master* as well
as Mono (#98): keep the attribute only where it does not regress IL2CPP *Master*, or record the Mono vs *Master*
trade explicitly. Do not mark anything with a `try`/`catch`, a loop, or an `await`.

**Breaking?** No.
**Issue:** #98.

### P-4. Captured state allocates on every call

**Mechanism.** Gameplay lambdas almost always need something from the enclosing scope: `e => e.Team != attackerTeam`.
The compiler allocates a closure object per scope entry and a delegate per lambda. The current API offers no
alternative, so "zero allocation" only holds for lambdas that capture nothing.

**Evidence** (S4: `Find → Ensure → Map → Tap → Match`, three lambdas capturing two locals and one object):

| S4 | CoreCLR isolated | Mono player | IL2CPP Faster runtime |
|---|---:|---:|---:|
| current, closures | 15.0 ns, 160 B | 324.5 ns | 96.9 ns |
| next+inline, closures | 15.0 ns, 160 B | 273.0 ns | 84.3 ns |
| next+inline, `TState` overloads | 3.95 ns, 0 B | 83.2 ns | 15.4 ns |

Standalone Mono (SGen) reports 288.2 B per pipeline for the
closure version and 0 B for `TState`.

**Fix.** Add state-passing overloads. The audit's prototype uses the R3 style, state first:

```csharp
public static Result<TNew, E> Map<T, TState, TNew, E>(
    this Result<T, E> result, TState state, Func<T, TState, TNew> selector);

result.Map((world, baseDamage), static (e, s) => e.Hp - (s.baseDamage + s.world.DamageBonus));
```

The `static` modifier (C# 9, available in Unity 2021.2+) makes the compiler reject accidental captures.

**Breaking?** No, additive. The cost is API surface: see
[6. Feature candidates](06-feature-candidates.md#f-1-state-passing-tstate-overloads) for which methods get the
overload and which do not.
**Issue:** #81, filed by the positioning work with its own measurement (3.8× on IL2CPP, 5.9× on
Mono in a purchase pipeline). It proposes the other parameter order, `(func, state)`; the audit's reasons for
state first are a comment there, and the decision is made in that issue.

### P-5. `MapSafe` and `BindSafe` allocate a closure and a delegate per call

**Mechanism.** The implementation is `Result.Of(() => selector(result.Value), errorHandler)`. The lambda captures
`selector` and `result`, so every call allocates a closure and a delegate. The closure is created at method entry,
so even a failed input pays for it. `TapSafe` already uses a plain `try`/`catch` and does not have the problem.

**Evidence** (S5, no exception thrown):

| S5 `MapSafe` | CoreCLR isolated | Mono player | IL2CPP Faster runtime |
|---|---:|---:|---:|
| current | 10.2 ns, 97.6 B | 137.4 ns | 49.2 ns |
| next+inline | 2.77 ns, 0 B | 14.7 ns | 3.2 ns |

**Fix.** Write the `try`/`catch` inline, as `TapSafe` does.

**Breaking?** No. Same exceptions caught, same handler called.
**Issue:** #99.

### P-6. `CombineValues(params)` uses LINQ

**Mechanism.** `CombineValues(params Result<T, E>[] results)` ends with `results.Select(r => r.Value).ToArray()`.
That allocates an enumerator and a buffer, and calls the checked `Value` getter through a delegate for every
element. The tuple overloads (2 to 5 results) do not use LINQ and are fine after P-1.

**Evidence** (S6, six results, a failure every 61st call):

| S6 `CombineValues(params)` | CoreCLR isolated | Mono player | IL2CPP Faster runtime |
|---|---:|---:|---:|
| current | 21.6 ns, 182.7 B | 254.9 ns | 219.9 ns |
| next+inline | 13.5 ns, 139.3 B | 117.1 ns | 48.6 ns |

The remaining allocation is the `params` array and the result array, which the signature requires.

**Fix.** Two passes over the array: find the first failure, then copy values into a new array.

**Breaking?** No.
**Issue:** #100.

### P-7. Equality and hashing

**Mechanism.** `Equals` uses `EqualityComparer<T>.Default`; `GetHashCode` uses `_value?.GetHashCode()`.

- CoreCLR treats `EqualityComparer<T>.Default.Equals` as an intrinsic and devirtualizes it for value types.
- Mono and IL2CPP load the comparer from a static field and make a virtual call. IL2CPP output:
  `EqualityComparer_1_get_Default_..._inline(...)` followed by `VirtualFuncInvoker2<bool, int32_t, int32_t>::Invoke(8, ...)`.
  The arguments are passed unboxed.
- A struct `T` that does not implement `IEquatable<T>` gets `ObjectEqualityComparer<T>`, which boxes its
  arguments. That was measured on Mono, on IL2CPP and in a Unity 7 CoreCLR player. For a user's type it is the
  user's choice. But NOPE's own `Unit` is such a struct, so comparing two `Result<Unit, E>` values allocates.
- `GetHashCode` is a constrained call on the field. For a primitive or an enum it does not box on Mono or
  IL2CPP. The audit expected boxing for enums there and measured none.

**Evidence.** One million operations each ([`Probes.cs`](experiments/NopeAudit/unity/Probes.cs)). The second figure
is the number of garbage collections during the loop, the allocation signal that is available under Boehm.

| Operation | Editor (Release) | Mono player | IL2CPP Faster runtime | Unity 7 CoreCLR player |
|---|---:|---:|---:|---:|
| `Result<int, ErrorCode> ==`, both success (`int` compare) | 12.3 ns, 0 | 13.7 ns, 0 | 7.1 ns, 0 | 0.4 ns, 0 |
| `Result<int, ErrorCode> ==`, both failure (enum compare) | 12.3 ns, 0 | 13.4 ns, 0 | 8.6 ns, 0 | 0.4 ns, 0 |
| `Maybe<ErrorCode> ==` | 7.8 ns, 0 | 8.3 ns, 0 | 6.7 ns, 0 | 0.4 ns, 0 |
| `Result<int, ErrorCode>.GetHashCode()`, enum error | 5.3 ns, 0 | 5.5 ns, 0 | 2.5 ns, 0 | 0.3 ns, 0 |
| `Result<HitInfo, ErrorCode> ==` (48-byte struct without `IEquatable`) | 146.7 ns, 39 | 193.4 ns, 1551 | 99.8 ns, 623 | 196.2 ns, 78 |
| `Result<Unit, ErrorCode> ==` | 42.9 ns, 8 | 52.6 ns, 312 | 40.5 ns, 122 | 5.8 ns, 2 |

The comparers the runtimes pick are the same everywhere: `GenericEqualityComparer` for `int`,
`EnumEqualityComparer` for the enum, `ObjectEqualityComparer` for `HitInfo` and for `Unit`. The collection
counts are not comparable between garbage collectors (CoreCLR collects far less often than Boehm for the same
allocation), but a count above zero means the loop allocated: the last two rows box on CoreCLR as well.

**Fix.** Keep `EqualityComparer<T>.Default`; it is the correct general answer and equality is not on the hot
path of a pipeline. The one thing to fix is NOPE's own type: `Unit` becomes a
`readonly struct` that implements `IEquatable<Unit>`, so that `Result<Unit, E>` compares without boxing.

**Breaking?** No for compilation and binaries: `Unit` has no instance fields, and the public API diff shows
additions only. Some observable details change, and the behavior contract's `Unit` entry (section 2) is updated
with them:

- `GetHashCode()` becomes `0`. Today it is not 0: a struct without fields falls back to `ValueType.GetHashCode`,
  which returned a different non-zero value in each run of a .NET 9 process (`1926265140`, then `1470755128`),
  and the reviews of this document measured other non-zero values on .NET 9 and Unity Mono. So
  `Unit.Value.GetHashCode()`, and the hash codes of `Result<Unit, E>` and `Maybe<Unit>` that include it, change.
  Nothing may rely on a hash code across processes, and today's value is not even stable between runs. Because
  `CONTRIBUTING.md` counts changed return values as breaking, the maintainer signed off on the hash-code change on
  #102 ([sign-off](https://github.com/kwan3854/Unity-NOPE/issues/102#issuecomment-7586228657)), which closes that
  policy check.
- `EqualityComparer<Unit>.Default` becomes `GenericEqualityComparer<Unit>` (the point of the change), and `Unit` is
  `IEquatable<Unit>` and carries `IsReadOnlyAttribute`. `IEquatable<Unit>.Equals` is implemented explicitly, so
  `unit.Equals(other)` still binds to `Equals(object)` and no call that compiled against 1.6.0 rebinds, because a
  public `Equals(Unit)` would make a recompiled `unit.Equals(default)` bind to it and return `true` instead of
  `false`.
- `unit == null` compiles through the lifted `operator ==` and is always `false`, where before it was error CS0019.
  The compiler warns with CS8073 at warning level 5 or higher, and not at all at Unity's level 4.

**Issues:** #102 (`Unit` becomes a `readonly struct` that implements `IEquatable<Unit>`; this is
item 12 of #62). The README should say that a struct used as `T` or `E` needs `IEquatable<T>` for
allocation-free comparison: #92.

### P-8. Null checks on a generic `T`

**Mechanism.** `Maybe<T>.From(value)` contains `if (value == null) return None;` on an unconstrained `T`. In IL
this is `box T` followed by a null test.

**Evidence.** All three runtimes remove the check for value types in optimized code. IL2CPP output for
`Maybe<int>.From`:

```cpp
Maybe_1_... Maybe_1_From_..._gshared (int32_t ___0_value, const RuntimeMethod* method)
{
    { goto IL_000e; }          // the null check is gone
IL_000e:
    ...  Maybe_1__ctor_...((&L_2), L_1, (bool)1, ...);  return L_2;
}
```

*Faster (smaller) builds* keeps a run-time test (`il2cpp_codegen_class_is_value_type`), because one body
serves every `T`. The Editor is the exception while it runs with Debug code optimization, which is its
default: `Maybe<int>.From` then boxes on every call (30.3 ns and 8 collections per million calls, against
1.8 ns and none with Release code optimization). Allocation seen while profiling `Maybe` in the Editor in that
mode is not there in a player.

**Fix.** None needed. The Unity "destroyed object" case is a semantic question, not a performance one; see
[5. Unity semantics](05-unity-semantics.md#u-1-maybetfrom-and-destroyed-unity-objects).

### P-9. IL2CPP *Faster (smaller) builds* costs an order of magnitude

**Mechanism.** That setting (`Il2CppCodeGeneration.OptimizeSize`) uses full generic sharing: one native body per
generic method for all type arguments. Values are passed as `Il2CppFullySharedGenericAny`, sized at run time
(`il2cpp_codegen_sizeof`), stack-allocated with `alloca`, and moved with `il2cpp_codegen_memcpy`. Nothing can be
inlined. NOPE is all small generic methods over structs, which is the worst case for this mode.

**Evidence.**

| Scenario | IL2CPP Faster runtime | IL2CPP Faster (smaller) builds | Slowdown |
|---|---:|---:|---:|
| S1 100% ok, current | 15.3 | 185.2 | 12× |
| S1 100% ok, next+inline | 7.1 | 155.1 | 22× |
| S6 `CombineValues` 3-tuple, current | 13.7 | 269.0 | 20× |
| S5 `MapSafe`, current | 49.2 | 195.1 | 4× |
| A1 async, completed, current | 71.2 | 902.6 | 13× |
| A1 async, completed, next+inline | 41.9 | 451.9 | 11× |

`GameAssembly.dylib` for the audit player: 51.3 MB (*Faster runtime*) against 26.3 MB (*Faster (smaller) builds*).

**Fix.** There is no library-side fix: an `AggressiveInlining` hint does not survive full sharing. The proposed
changes still help in this mode because they remove work (A1 halves, S5 drops from 195 to 86 ns), but the mode
stays an order of magnitude slower. The README should say which setting NOPE is designed for and what the other
one costs.

**Breaking?** No (documentation).
**Issue:** #92.

### P-10. Struct copies and `in` parameters

**Mechanism.** Extension methods take `this Result<T, E> result` by value. A 56-byte result is copied into each
call and out of each return.

**Evidence.** S3 (48-byte payload) is the scenario built to expose this. After P-1 and P-3 the copies are mostly
gone on Mono and IL2CPP without touching signatures: 117.3 → 62.5 ns and 41.0 → 14.9 ns. CoreCLR shows no gain.

**Fix.** None now. `this in Result<T, E>` would change every signature (binary breaking, and it breaks method-group
conversions), cannot be used on `async` methods, and after inlining there is little left to win. Revisit only if a
benchmark with a payload above ~64 bytes shows a gap that inlining does not close.

### P-11. Delegates are the floor

After the fixes above, a synchronous step costs one delegate call. On IL2CPP that is one indirect call through
`invoke_impl`; on CoreCLR it is an indirect call unless PGO devirtualizes it. Non-capturing lambdas are cached by
the C# compiler, so they cost a static field load and a null test per call, not an allocation.

Going below that floor needs struct "functor" overloads
(`Map<T, TNew, E, TFunc>(..., TFunc f) where TFunc : struct, IFunc<T, TNew>`). They inline completely on every
runtime, but C# cannot infer `TNew` from a constraint, so every call site must spell out four type arguments, and
each functor type is a new native instantiation. This is not proposed for the main API. It is listed as an
experiment in the differentiation track ([8. Roadmap](08-roadmap.md#differentiation-track)).

### P-12. `Maybe` collection helpers

**Mechanism.**

- `TryFind` exists only for `IDictionary<TKey, TValue>`. A `Dictionary<,>` argument is dispatched through the
  interface, and an `IReadOnlyDictionary<,>` argument does not compile at all.
- `TryFirst`/`TryLast` take `IEnumerable<T>`, so a `List<T>` enumerator is boxed, and `TryLast` walks the whole
  sequence even for a list.
- `TryFirst` returns `Maybe<T>.From(element)`, so a sequence whose first element is `null` yields `None` and
  cannot be told apart from an empty sequence.

**Evidence** (S7: `TryFind → Where → Map → GetValueOrDefault`, 5% misses; the prototype adds a
`Dictionary<,>` overload):

| S7 | CoreCLR isolated | Mono player | IL2CPP Faster runtime |
|---|---:|---:|---:|
| current → next+inline | 3.90 → 3.04 | 44.6 → 29.5 | 16.4 → 11.4 |

**Fix.** Add `Dictionary<,>` and `IReadOnlyDictionary<,>` overloads of `TryFind`; add `IReadOnlyList<T>`/array
fast paths inside `TryFirst`/`TryLast`. The `null` first element behavior is documented, not changed.

**Breaking?** No. Adding the concrete `Dictionary<,>` overload is needed anyway: without it, a call with a
`Dictionary<,>` argument would become ambiguous as soon as the `IReadOnlyDictionary<,>` overload exists.
**Issue:** #103.

### P-13. Unity 7 alpha compiles a player's C# in Debug mode by default

**Mechanism.** In Unity 6 a non-development player is compiled with optimizations whatever the Editor's own
code optimization mode is. In Unity 7000.0.0a23 the player's assemblies come out the way the building Editor
compiles its scripts, and an Editor started in batch mode defaults to Debug. Assemblies compiled without
optimizations carry `DebuggableAttribute(DisableOptimizations)`, and CoreCLR then does not optimize their code
at all: no inlining, no tiering up, no PGO.

**Evidence.** The same project, the same build method (`BuildOptions.None`), two Editor command lines:

| Unity 7000.0.0a23 CoreCLR player, current API | Editor started with `-releaseCodeOptimization` | Editor started without it |
|---|---:|---:|
| `DebuggableAttribute` on `NOPE.Runtime.dll` | `IgnoreSymbolStoreSequencePoints` (0x02) | `Default`, `DisableOptimizations`, `EnableEditAndContinue` (0x107) |
| Calibration loop (no library code) | 1.60 ns | 6.17 ns |
| S1 small-struct pipeline, 100% ok | 4.14 ns | 62.8 ns |
| S2 `Result<class, string>` | 6.41 ns | 78.5 ns |
| A1 async pipeline, source already completed | 30.9 ns, 0 B | 351.4 ns, 592 B |

The Debug player is 11–15× slower in the three library rows (3–19× over all scenarios), and its async pipeline
allocates, because the C# compiler emits `async` state machines as classes when optimizations are off. The Unity 6000.3 Mono and IL2CPP players built by
the same script without the flag contain optimized assemblies.

**Fix.** None in the library. Until Unity changes this, a project on Unity 7 has to build its players from an
Editor in Release mode (`-releaseCodeOptimization` on the command line, or the Release setting in the Editor).
The README should say so next to the numbers, and every benchmark or allocation test that runs in a Unity 7
player has to pass the flag. #75 already does that for the test runner scripts.

**Limits of this finding.** One alpha build (7000.0.0a23), macOS arm64, a batch-mode build of a non-development
player. An interactive Editor set to Release mode was not tried. The behavior may change before Unity 7 ships.

**Breaking?** No (documentation and build scripts).
**Issue:** #92, #97.

## 1.4 What the fixes add up to

Speed-up of **next+inline** over **current**, same scenario source (the two CoreCLR mixed columns show the
documented execution order and are warm-up-order-dependent for S1, S2 and S6 — see [P-1](#p-1-accessors-and-factories-are-called-out-of-line), point 2):

| Scenario | CoreCLR (.NET 9) isolated | CoreCLR (.NET 9) mixed (documented order; order-dependent) | Unity 7 CoreCLR player (documented order; order-dependent) | Mono player | IL2CPP Faster runtime (*Release*) |
|---|---:|---:|---:|---:|---:|
| S1 small struct, 100% ok | 1.86× | 1.83× | 1.72× | 1.73× | 2.14× |
| S2 reference payload | 1.00× | 1.99× | 2.18× | 1.85× | 1.59× |
| S3 48-byte payload | 0.91× | 0.90× | 1.50× | 1.88× | 2.75× |
| S4 captured state, closures → `TState` | 3.80× | 3.38× | 5.03× | 3.90× | 6.29× |
| S5 `MapSafe` | 3.69× | 3.32× | 5.13× | 9.33× | 15.4× |
| S6 `CombineValues` 3-tuple | 1.03× | 1.87× | 1.52× | 1.88× | 2.45× |
| S6 `CombineValues(params)` | 1.60× | 1.83× | 1.65× | 2.18× | 4.52× |
| S7 `Maybe` lookup | 1.28× | 1.30× | 1.16× | 1.51× | 1.44× |

Across execution orders in the small mixed suite, S2 ranges `0.46–2.21×` and S1/S6 collapse to within ~5% of
`1.0×` when scenarios are reversed; the structural wins (S4 `TState`, S5 `MapSafe`, S7 `Maybe`) and S3's sign
(`.NET 9` vs `.NET 10`) hold in every order. None of these changes alters a public signature or an observable
behavior. The S4 row uses the new state-passing overloads, which are an addition to the API
([P-4](#p-4-captured-state-allocates-on-every-call)).

## 1.5 Rejected ideas

| Idea | Why not |
|---|---|
| Remove the checks from the public `Value`/`Error` | They are the safety contract of the type. The library does not need them removed, only bypassed internally. |
| `in` parameters on extension methods | See P-10: breaking, incompatible with `async`, little left to gain. |
| Make `Result<T, E>` a class | One allocation per result, which is the cost the library exists to avoid. |
| Struct functor overloads in the main API | See P-11: unusable call sites, one native instantiation per functor. |
| `unsafe` code or `Unsafe.As` tricks | No measured need, and `allowUnsafeCode` would spread to every consumer's review. |
| Caching `EqualityComparer<T>.Default` in a static generic field | Adds static state and a type initializer check per access; equality is not hot. |
