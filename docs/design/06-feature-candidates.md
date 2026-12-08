# 6. Feature candidates, ranked by value against cost

This document decides what to add, what to defer and what to drop. The inputs are the measurements in
[1. Runtime performance](01-runtime-performance.md) and [2. Async architecture](02-async-architecture.md), the
ecosystem review in [4. Ecosystem coexistence](04-ecosystem-coexistence.md), and the cost model below.

Priorities that depend on the comparison with CSharpFunctionalExtensions are marked *differentiation* and are
**not final**: #45 owns that analysis (`positioning.md`, landing in PR #94), and the coordinator reconciles both
reports. The positioning work filed its items as #81 to #93 while this audit was running. Where one of them
covers a candidate below, the candidate links to that issue and the audit's evidence is a comment there; the
[roadmap](08-roadmap.md#differentiation-track) lists the overlaps and the points where the two reports differ.

## 6.1 The cost of one more method

A synchronous method is never one method:

| Per synchronous method | Count |
|---|---:|
| Synchronous overload | 1 |
| UniTask overloads (sync source/async delegate, async source/sync delegate, async/async) | 3 |
| `Awaitable` overloads | 3 |
| After the fast-path split ([A-1](02-async-architecture.md#a-1-a-completed-source-still-pays-for-a-state-machine)), UniTask core methods | +3 |
| **Total** | **7 public, 10 compiled** |

Today that is 62 synchronous entry points, 121 UniTask overloads and 121 `Awaitable` overloads.

What each one costs:

| Cost | When it is paid | Measured (IL2CPP, *Faster runtime*, arm64) |
|---|---|---|
| Documentation, tests, review | Always, per public overload. | |
| IL2CPP native code, fixed | In every build that references the package at Unity's default managed stripping level (*Minimal*), called or not: one fully shared body per generic method. Nothing at *High*. | 0.9 KB per synchronous method, 4.7 KB per UniTask overload, 3.7 KB per `Awaitable` overload |
| IL2CPP native code, per use | Once per distinct set of value-type arguments that is called (reference types share, enums share by underlying type). | About 150 bytes per specialized synchronous method. 98 KB for the 11 synchronous scenarios and 290 KB for the 4 async ones, most of it class-library and UniTask code instantiated for the new result types. |
| `AggressiveInlining` | A copy of the body at every call site. | 2,124 bytes for all 15 scenarios |

Before anything is called, the package costs 53 KB without the UniTask overloads and 628 KB with
them: the async overloads are 92% of the footprint. A new verb with its three UniTask overloads
adds about 15 KB to every default-stripped build, used or not. Details and the build matrix are in
[A-10](02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp).

Rules that follow:

1. **A new verb must earn seven overloads.** If it does not need async shapes, say so and ship only the
   synchronous one, which costs a fifth as much code as one async overload.
2. **State-passing (`TState`) overloads go on the hot verbs only**, not on everything.
3. **No second axis.** Anything that would multiply the whole surface (a second result type, a third async
   backend) needs its own approval.
4. **New async surface waits for the generator** ([A-9](02-async-architecture.md#a-9-two-hand-written-copies-of-121-overloads)).

## 6.2 Ranking

Value: what a user gains, weighted by how many users. Cost: overloads, code size, maintenance.

| # | Candidate | Value | Cost | Verdict | Target |
|---:|---|---|---|---|---|
| F-1 | Synchronous `TState` overloads | High: 3–6× and zero allocation for lambdas that need state | Medium: ~12 sync overloads, about 10 KB of native code | **Do** | 1.5.0 |
| F-2 | `ToString`, `DebuggerDisplay`, error in exception message | High: every user, every debugging session | Trivial | **Do** | 1.5.0 |
| F-3 | Lazy error factories (`Ensure`, `ToResult`, `SuccessIf`/`FailureIf`) | High: removes error construction from the success path | Low–medium | **Do** | 1.5.0 |
| F-4 | Analyzer: unused `Result` (must-use) | High: the most common misuse of any result type | Medium: new deliverable (DLL in the package) | **Do** | 1.6.0 |
| F-5 | Async `TState` overloads (carry `CancellationToken`) | Medium–high | Maintenance: high without the generator, low with it. Code size: about 100 KB for 22 UniTask overloads in every default-stripped IL2CPP build | **Do, after the generator, hot verbs only** | 1.6.0 |
| F-6 | Cancellation opt-in for `Of`/`*Safe` | High for async code | Low | **Do** | 1.6.0 |
| F-7 | R3 integration | Medium–high for R3 users | Medium: assembly, tests with R3 installed | **Do** | 1.6.0 |
| F-8 | `Deconstruct` | Medium: delegate-free consumption with patterns | Trivial, no async shapes | **Do** | 1.5.0 |
| F-9 | Collection helpers and fast paths | Medium | Low | **Do** | 1.5.0 |
| F-10 | `obj.ToMaybe()` for Unity objects + analyzer hint | Medium: prevents a real bug class | Low | **Do** | 1.6.0 |
| F-11 | Nullable reference annotations | Medium, rising with Unity 7 | Medium: whole public surface | **Do** | 1.6.0 |
| F-12 | More analyzers (async lambda to sync overload, `default(Result)`, Unity object to `Maybe.From`) | Medium | Low once F-4 exists | **Do, incrementally** | 1.6.x |
| F-13 | `Result.Of(Action, ...)` returning `Result<Unit, E>` | Low–medium | Low (1 + 3 + 3) | Defer: not in the parity list of #91; add on request | *differentiation* |
| F-14 | MessagePipe helpers | Low | Medium (assembly, tests) | **Sample only** | 1.6.0 |
| F-15 | VContainer helpers | Low | Medium | **Drop** (sample only) | – |
| F-16 | LINQ query syntax for `Result` | Low | High: 22 overloads, allocates by design | **Drop** | – |
| F-17 | Built-in `Error` type and/or `Result<T>` | Unknown | Very high if a new result type | **Drop** the second result type (the positioning document skips it too, section 7.2) | *differentiation* |
| F-18 | `ValueTask`/`Task` backend | Low in Unity | High: third copy of the async API | **Drop** (skipped by the positioning document as well) | *differentiation* |
| F-19 | Struct-functor (delegate-free) overloads | Low: niche | High: unusable call sites, code size | **Drop** from the main API | *differentiation* experiment |
| F-20 | `in` parameter overloads | Low after inlining | High: breaking | **Drop** | – |
| F-21 | Serializable optional for the Inspector, Unity API adapters, Burst-compatible subset | Possibly high as differentiators | Medium–high | Decided by #45: serializable optional in #85 (1.6.0); Burst is documented and tested at type level only (#93) | *differentiation* |

## 6.3 Notes on the candidates

### F-1. State-passing (`TState`) overloads

Evidence: [P-4](01-runtime-performance.md#p-4-captured-state-allocates-on-every-call).

Shape in the audit's prototype, following R3 (`Subscribe<T, TState>(source, state, Action<T, TState>)`): state is
the first argument after `this`, and the delegate receives the value first, the state second. The reasons are
that the IDE knows `TState` before the lambda is typed, so completion works inside it, and that a multi-line
lambda stays the last argument. #81 proposes `(func, state)`, the order of CSharpFunctionalExtensions'
`TContext` overloads, which keeps migrated code unchanged. Both orders measure the same; the decision is made
in that issue.

| Verb | `TState` overload | Reason |
|---|---|---|
| `Map`, `Bind`, `Tap`, `Ensure`, `Match`, `MapError` on `Result<T, E>` | Yes | The verbs of every pipeline. |
| `Map`, `Bind`, `Where`, `Match`, `Tap` on `Maybe<T>` | Yes | Same. |
| `Or`, `OrElse`, `Finally`, `MapSafe`, `BindSafe`, `TapSafe` | Not in the first round | Rarer; add on demand. |
| `Select`/`SelectMany` (query syntax), `Combine`, collection helpers | No | The compiler writes the lambdas, or there are none. |

`Ensure` gets the form `Ensure(state, predicate, errorFactory)` together with F-3, so that neither the predicate
nor the error needs a closure.

Issue: #81 (filed by the positioning work; its verb list adds `OrElse`, `Finally`, `TapError` and
`Check`, and it includes the async-source shapes, whose code-size cost the audit's comment there quantifies —
in the [roadmap](08-roadmap.md#150-minor-non-breaking-performance-and-infrastructure) those async-source shapes
move to 1.6.0 unless the 1.5.0 size budget is raised for them).
The shapes that take an asynchronous delegate are F-5.

### F-3. Lazy error factories

`Ensure(predicate, E error)`, `Maybe.ToResult(E error)` and `Result.SuccessIf(condition, value, E error)` take the
error by value. The caller constructs it before the call, whether or not it is needed. The repository's own
sample does this on the success path of every request:

```csharp
.Ensure(texture => texture != null, new SampleError("Texture is null"))
```

With a class error type that is one allocation per successful call. Add overloads that take
`Func<E>` / `Func<T, E>`, and the `TState` forms from F-1.

One hazard: when `E` is itself a delegate type, `Ensure(predicate, someFunc)` could bind to either overload. The
factory overloads therefore need a distinct parameter shape or name, decided in the issue.

Issue: #91, the parity-operator issue of the positioning work, which has `Ensure` with an error
factory. The audit's comment there asks for the same on `ToResult` and `SuccessIf`/`FailureIf`.

### F-4 and F-12. Analyzers

A result that is dropped is an error that is ignored:

```csharp
inventory.TryRemove(item);          // returns Result<Unit, InventoryError>; nobody looks at it
```

C# has no `[MustUse]`. An analyzer is the only way to catch this, and it is the feature users of result types ask
for first. Unity loads analyzers from a DLL with the `RoslynAnalyzer` asset label inside a package (Unity 2021.2+).
The DLL is built from the `dotnet/` solution added by #42 and committed to the package.

| Detects | Severity | In #84 |
|---|---|---|
| A `Result<T, E>`, `Maybe<T>` or a task of one is discarded | Warning | NOPE001 |
| `Value` or `Error` read without a check | Warning | NOPE002. Needs flow analysis; ship after NOPE001 |
| A capturing lambda where a state-passing overload exists | Info | NOPE003 |
| `Maybe<T>.From(x)` or the implicit conversion with `T : UnityEngine.Object` ([U-1](05-unity-semantics.md#u-1-maybetfrom-and-destroyed-unity-objects)) | Warning | NOPE004 |
| An `async` lambda converted to `Action` in a NOPE call ([A-8](02-async-architecture.md#a-8-async-lambdas-passed-to-synchronous-overloads)) | Warning | proposed by this audit in a comment |
| `default(Result<,>)` / `new Result<,>()` ([U-2](05-unity-semantics.md#u-2-defaultresultt-e-is-a-failure-with-a-default-error)) | Info | proposed by this audit in a comment |

Issue #10 asked for analyzers in 2025 and was closed as not planned. The case is stronger now: the CI solution
exists, and three findings in this audit have no library-side fix.

Issue: #84 (filed by the positioning work; rule numbers are its numbers).

### F-8. `Deconstruct`

```csharp
var (ok, value, error) = result;

switch (LoadConfig())
{
    case (true, var config, _): Apply(config); break;
    case (false, _, var e):     Report(e);     break;
}
```

Two methods (`Result<T, E>`, `Maybe<T>`), no async shapes, no delegates. It gives the fastest possible way to
consume a result on every runtime and complements `TryGetValue`. `Deconstruct` must not throw: it returns
`default` for the side that is absent.

Issue: #90, which also carries F-2 (`ToString`, `DebuggerDisplay`). It leaves the shape open
between CSharpFunctionalExtensions' `(isSuccess, isFailure, value, error)` and the three-element form above; the
audit recommends three elements, because `isFailure` is always `!isSuccess` and costs a position in every
pattern.

### F-9. Collection helpers

Evidence: [P-12](01-runtime-performance.md#p-12-maybe-collection-helpers).

- `TryFind` for `Dictionary<,>` and `IReadOnlyDictionary<,>`.
- `IReadOnlyList<T>` fast paths inside `TryFirst`/`TryLast`.
- `Combine`/`CombineValues` for `IReadOnlyList<Result<T, E>>`, so callers with a list do not need `ToArray()`.

Not proposed now: `Traverse`/`Sequence` and friends. They are easy to add later and nobody has asked.

Issue: #103.

### F-16. LINQ query syntax for `Result`: dropped

`Maybe<T>` already supports `from x in maybe ... select`. Doing the same for `Result<T, E>` would add `Select`
and `SelectMany` with their async shapes: 22 overloads if it mirrors `Maybe` (7 for `Select`, 15 for
`SelectMany`). Query syntax hides its lambdas: every `from` after the first captures the previous range
variables, so the feature allocates by construction and cannot be given `TState` overloads. `Where` has no meaning without an error value. A library whose argument is "fast on
IL2CPP" should not add its slowest feature. `Bind`/`Map` chains and `Combine` cover the use case.

### F-17. Built-in error type, `Result<T>`: dropped

A second result type (`Result<T>` with a fixed error type) would repeat the entire surface: 62 + 121 + 121
overloads again. An optional error *value* type that users plug into `Result<T, E>` costs nothing of the sort.
The positioning document reaches the same verdict from the migration side (its section 7.2: one result type;
use `Result<T, string>` and `Result<Unit, E>`). The constraint from this audit is rule 3 above: no second axis
without explicit approval.

## 6.4 What is deliberately not on the list

- Global configuration (static switches for cancellation, null handling, logging): conflicts with
  [U-4](05-unity-semantics.md#u-4-domain-reload-disabled).
- Pools or caches inside NOPE: there is nothing to pool once closures are gone.
- Test assertion helpers (`result.ShouldBeSuccess()`): useful, but a separate package concern; #52 can decide.
