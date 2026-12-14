# 2. Async architecture: UniTask and Awaitable

Baseline: NOPE 1.4.1 (`develop` @ `6abe4a6`), UniTask 2.5.10, `UnityEngine.Awaitable` from Unity 6000.3
(read from UnityCsReference). Numbers come from [`experiments/NopeAudit`](experiments/NopeAudit/README.md).

## 2.1 The shape today

Every synchronous operation is repeated in three asynchronous shapes, once per backend:

| Shape | Example |
|---|---|
| sync source, async delegate | `Map(this Result<T, E>, Func<T, UniTask<TNew>>)` |
| async source, sync delegate | `Map(this UniTask<Result<T, E>>, Func<T, TNew>)` |
| async source, async delegate | `Map(this UniTask<Result<T, E>>, Func<T, UniTask<TNew>>)` |

Counted from the sources: 62 synchronous entry points, 121 UniTask overloads behind `NOPE_UNITASK`, and 121
`Awaitable` overloads behind `NOPE_AWAITABLE`. 118 of the 121 UniTask overloads and all 121 `Awaitable`
overloads are `async` methods. The three exceptions are the `OrElse` overloads that already return
`UniTask.FromResult(...)` without a state machine. They also throw synchronously when the fallback throws,
where every other overload returns a faulted task (#58).

The two backend blocks are hand-written copies of each other.

## 2.2 Findings

### A-1. A completed source still pays for a state machine

**Mechanism.** In a chain such as `LoadCached(id).Map(...).Bind(...).Ensure(...).Tap(...)` the source is often
already complete: a cache hit, a validation that failed synchronously, an operation that finished inside the
same frame. Each overload is an `async` method, so each step still initializes a state machine and a builder,
enters a `try` block, asks the awaiter whether it is complete, and copies the result through the builder.
UniTask avoids the *allocation* in this case, but not the work.

**Evidence** (four chained operations; current → next+inline):

| Scenario | CoreCLR (.NET 9) isolated | CoreCLR (.NET 9) mixed | Unity 7 CoreCLR player | Mono player | IL2CPP Faster runtime | IL2CPP Faster (smaller) builds |
|---|---:|---:|---:|---:|---:|---:|
| A1: source already completed | 28.5 → 19.7 | 32.1 → 21.3 | 30.9 → 19.3 | 246.8 → 118.2 | 71.2 → 41.9 | 902.6 → 451.9 |
| A3: one real await mid-chain | 102.5 → 79.9 | 118.9 → 89.5 | 111.3 → 83.0 | 657.8 → 449.7 | 498.3 → 338.1 | 1814.2 → 1270.0 |
| A2: source pending | 128.3 → 141.3 | 149.0 → 141.7 | 144.0 → 137.1 | 800.3 → 797.6 | 703.8 → 740.8 | 2485.3 → 2245.6 |

A1 is the best case for the fast path, A2 the worst: every step is pending, so the check is pure overhead.
That overhead is within noise on Mono and +5% on IL2CPP. On CoreCLR it depends on the mode: +10% in an isolated .NET 9 process (128.3 → 141.3 ns), and 1–5% *faster* with mixed call sites, on .NET 9 and in the Unity 7 player. A3 is
the common case in between: the steps before the real await complete synchronously and skip their state
machines.

**Fix.** Split each overload into a non-`async` entry and an `async` core:

```csharp
public static UniTask<Result<TNew, E>> Map<T, TNew, E>(
    this UniTask<Result<T, E>> asyncResult, Func<T, TNew> selector)
{
    if (asyncResult.Status == UniTaskStatus.Succeeded)
    {
        var result = asyncResult.GetAwaiter().GetResult();
        if (!result._isSuccess)
            return new UniTask<Result<TNew, E>>(new Result<TNew, E>(result._error, false));
        try { return new UniTask<Result<TNew, E>>(new Result<TNew, E>(selector(result._value))); }
        catch (Exception ex) { return UniTask.FromException<Result<TNew, E>>(ex); }
    }
    return MapCore(asyncResult, selector);   // the async method that exists today
}
```

Rules that keep the behavior identical to today's `async` methods:

1. **Exceptions from user delegates are delivered through the returned task**, never thrown at the call site.
   `UniTask.FromException` is what the UniTask method builder itself uses, and it maps
   `OperationCanceledException` to a canceled task the same way.
2. **Only `Succeeded` takes the fast path.** Faulted, canceled and pending sources go to the `async` core, which
   awaits them as before.
3. **The source is consumed exactly once**, by `GetResult()` on the fast path or by `await` in the core.
4. When the delegate itself returns a `UniTask`, `Bind` returns that task directly instead of awaiting it.
   As implemented (#82): only while that task is pending. A task that has already completed is read inside the
   `try`, as the core's `await` would read it: returning a canceled one directly would hand the caller the
   thrown `OperationCanceledException`, where the `async` method gives a new instance (X7, #78).

One difference remained in this sketch, for an input that is not supported: a `UniTask` that was already awaited.
`Status` validates the token and throws at the call site, where the `async` method puts the exception in the
returned task. The implementation (#82, 1.7.0) reads `Status` inside the `try` of the entry, so that exception
faults the returned task as before, and the difference is gone. Unlike the sketch, it computes the outcome inside
the `try` and builds the completed task after it (see *Gap to the prototype* below). `MapSafe` and `BindSafe` with an asynchronous
callback (A-2) do on the fast path what their core does after its `await`, with `FailedBeforeSuspension`, and
await a callback's task that is still pending in a small private `async` method.

**Where it is compiled (#82, 1.7.0).** Only where it pays: Unity's Mono and IL2CPP (`ENABLE_MONO`,
`ENABLE_IL2CPP`), and the .NET build that the tests, coverage and mutation testing measure (`NOPE_SYNC_FAST_PATH`,
an internal symbol of `dotnet/src/NOPE.Runtime`); a Unity 7 IL2CPP player defines `ENABLE_IL2CPP` and has it too.
Elsewhere, CoreCLR included (Unity 7's Editor and CoreCLR players define `ENABLE_CORECLR` and neither of the other
two), an `#else` branch makes each entry the `async` method as
it was before #82: byte for byte the text of develop 8b42bcd (after #98 and #99), with 1.6.0's behaviour. The evidence is the regression suite against v1.6.0 (B-4 statistic, worse scenario
order):

| | Mono player | IL2CPP *Release* player | CoreCLR net8.0 / net9.0 |
|---|---:|---:|---:|
| A1, source completed | 0.585, 0.637 | 0.724, 0.735 | 0.881–0.903 / 0.892–1.065 |
| A3, one real await | 0.672, 0.759 | 0.802, 0.927 | 0.803–0.846 / 0.808–0.867 |
| A2, source pending | 0.965, 1.050 | 1.416, 1.328 (1.010, 1.014 reversed) | 1.100–1.131 / 1.112–1.186 |

On Mono and IL2CPP A1 and A3 gain a lot. A2 stays within its 8% bound on Mono. On IL2CPP its per-pass minimum is
1.9–5.0% slower than v1.6.0 over four *Release* runs (4.2% on a6a558f) and the reversed order 1.01–1.06. The
catalogue-order statistic is inflated by a bimodal slow mode of the candidate process that S4, whose code this change
does not touch, shows on develop as well (1.20–1.33).
On CoreCLR A1 gains at most 12% and in some runs loses, while A2 loses 10–19%. So the declared worst case of
[7.3](07-benchmark-methodology.md#73-what-counts-as-a-regression) fails its third condition there (the target
scenarios must win by more than the worst case loses, on every configuration), and the cross-runtime trade does not
apply (A2 is faster nowhere). An entry without exception handling that the JIT can inline (A2 1.08–1.14) did not
change that, and it made an already-awaited receiver throw at the call. Enabling the fast path on CoreCLR needs
numbers that pass 7.3. `tests/NOPE.Tests` runs the suite against the fast path and `tests/NOPE.Tests.NoFastPath`
against the CoreCLR shape; `SyncFastPath_UniTask_ExistsExactlyInTheBuildsThatSelectIt_Issue82` checks which shape a
build has, and fails in a Unity before Unity 7 that defines neither `ENABLE_MONO` nor `ENABLE_IL2CPP`.

**Against hand-written `async UniTask`** (#82's first item: at most 1.7 times the hand-written pipeline on the Unity 6
and Unity 7 IL2CPP players). Local players of the positioning harness, not CI evidence:
`docs/design/experiments/positioning/unity/setup.sh <version>` and `build.sh both il2cpp minimal <version>` (IL2CPP,
*Release* C++, Minimal stripping, macOS arm64) for 6000.0.85f2 and 7000.0.0a23. Each run started after the CPU was at
least 50% idle, with a load average of 3.3–8.0 from other agents. The table gives NOPE's time ÷ the hand-written row
of the same process. The statistic is the minimum over all passes of a player; in brackets, the median over the
processes of each process's ratio of medians. The reports, the commands and the scripts are in
[`experiments/positioning/results/issue82-il2cpp/`](experiments/positioning/results/issue82-il2cpp/README.md).

| IL2CPP player, sync pipeline (group 4) | v1.6.0 | Fast path, task built in the `try` (cc4341e) | Fast path, task built after the `try` | Issue's prototype (group 4 only) |
|---|---:|---:|---:|---:|
| Unity 6000.0.85f2 | 2.13 (2.16) | 1.76 (1.72) | **1.48** (1.47) | 1.35 |
| Unity 7000.0.0a23 | 2.16 (2.17) | 1.87 (1.86) | **1.60** (1.65) | 1.46 |

- **v1.6.0 column:** the review round of #199, four players (this change at cc4341e and v1.6.0's runtime), six
  interleaved rounds of 5 passes × 15 iterations, `-benchFilter "Async pipeline"`. In that series cc4341e gave 1.79
  (1.78) and 1.89 (1.90).
- **The two fast-path columns:** the diagnosis of #199 below. Before and after the change, for both Unity versions,
  in six interleaved rounds of the same size. Every process ratio of the change is below 1.7: 1.47–1.52 on Unity 6
  and 1.57–1.64 on Unity 7.
- **Prototype column:** a group-4-only series of three rounds of the same four players, in which the change gave 1.47 and
  1.59. With group 5 interleaved, the prototype on Unity 6
  measured 1.78, because rows that use its `BindFast` slowed down; NOPE's rows did not change.
- **NOPE's own time in the sync pipeline:** 73.5 → 62.3 ns on Unity 6 and 68.5 → 58.6 ns on Unity 7.
- **Two suspensions (group 5):** 1.91 → 1.89 and 1.87 → 1.89. No step completes synchronously there, and the ratio
  is that of v1.6.0 (1.80 and 1.78 in the review round).
- **Against v1.6.0, derived across the two series** (each player normalised by its own process's hand-written row):
  the sync pipeline is 0.69 on Unity 6 and 0.74 on Unity 7 (bound: at least 25% faster, so at most 0.75), and the two
  suspensions 1.05 and 1.07 (bound 1.08). Chained through cc4341e, which both series measured, Unity 7's sync pipeline
  is 0.745. Its margin, 0.5–1.1 points, is smaller than the 4% between two builds of the same code; a series that
  runs v1.6.0 and this change together would settle it.
- **Acceptance:** met, as measured on these local players at a6a558f: every process is below 1.7, with a margin of
  0.22 on Unity 6 and 0.10 on Unity 7 (0.05 by the median). The coordinator records the decision on #82. A CI twin of
  the hand-written pipeline, which would give the nightly players this ratio, belongs to #86 (phase 2).

**Gap to the prototype (#82 diagnosis).** The prototype keeps the same contract as NOPE, its exception guard
included, and calls the same build's public synchronous operators. To find the gap, each of its four operators was put
in turn into NOPE's pipeline, in a throwaway copy of the scenarios and in the same processes. The first two numeric
columns give NOPE's minimum minus that hybrid's, in ns, on Unity 6 / Unity 7 (group 4 only, six processes each). The
last column gives the same after the change (group 4 only, three processes each). The C++ comes from
`il2cppOutput`; the machine code comes from the players with their dSYM:

| Difference: NOPE's entry vs the prototype's | Where | Before | Class | After |
|---|---|---:|---|---:|
| The completed task was built inside the `try` and returned from it. IL2CPP returns from a `try` through a local, and clang copies that local with 16- and 32-byte loads over narrower stores, which defeats store-to-load forwarding. The prototype builds it after the `try`, in the return slot. | every entry whose task result exceeds 16 bytes; measured on Ensure and Map | Ensure 3.6 / 2.0, Map 10.3 / 8.1 | (i): changed | Ensure 0.2 / 0.0, Map 2.4 / −1.0 |
| The same in `Match`, whose `UniTask<int>` comes back in registers | Match | 0.6 / 1.4 | (i): same change | 0.3 / −0.9 |
| `Status` is read inside the `try` | every entry | within the rows above: the same instructions, with the `try` starting earlier | (ii): read outside, a consumed receiver would throw at the call | — |
| `Bind` with an async binder reads a completed binder task (`Status`, `GetAwaiter`, `GetResult`, a new task), where the prototype returns it as it is | Bind | 12.2 / 7.8, with the first row's copy | (ii): returning it would hand the caller a canceled task's thrown exception (X7) and a source-backed task that can be awaited only once | 4.9 / 4.2 |
| The failure branch of `Bind` uses the fields and the internal constructor, where the prototype uses checked accessors and `Result.Failure` | Bind | in NOPE's favour | — | — |
| Reading the result (`GetAwaiter().GetResult()`), the delegate call (`Func.Invoke`), generic sharing, the call into the entry, the synchronous operators and the runtime | every entry | 0: the same calls in the C++ | — | — |
| Row order | — | NOPE again after the prototype: −0.2 to +0.5 | — | — |

Notes on the table:
- **Generic sharing:** both sides are `_gshared`, with references shared as objects and enums as `Int32Enum`; neither
  is fully shared.
- **The call into the entry:** neither entry is inlined into the flow.
- **The hybrids do not add up:** on Unity 6 their savings sum to 26.7 ns against a gap of 18.3 ns, so each is an upper
  bound of its operator's share.
- **The change:** every entry computes its outcome inside the `try` and builds the completed task after it. The status
  read, every callback, `GetResult` and `FailedBeforeSuspension` stay inside the `try`, and the core is still called
  outside it, so the behaviour is unchanged.
- **After the change:** Ensure, Map and Match match the prototype's machine code except for RGCTX slot offsets and
  branch layout. The gap left, about 5 ns on both players (0.12× on Unity 6 and 0.14× on Unity 7), is the completed
  binder task of `Bind`, which is class (ii).

**For #101's generator.** The per-backend hook for these overloads is on #101. Its rules:
- The `///` doc comment goes before the `#if`, so that it serves both branches.
- The entry is public, non-`async`, and the only method with `this`. The core is `private`, named `<name>Core`, and
  takes the receiver as its first parameter.
- `SyncFastPath_UniTask_ExistsExactlyInTheBuildsThatSelectIt_Issue82` counts exactly those cores, so its
  `FastPathOverloads` must follow the generated set (19 for #82, 22 since #91 added `TapError`, `Check` and
  `EnsureWith`).
- The `#else` branch holds the public `async` signature and nothing else; `BuildRegions` refuses code there.
- `AwaitSelected` and `AwaitBound` sit in their own fast-path `#if`, without an `#else`.
- The completed task is built after the `try`, as described above.

**Breaking?** No.
**Issue:** #82.

### A-2. Async `MapSafe` and `BindSafe` stack up to four state machines and a closure

**Mechanism.** The async-source overload is:

```csharp
var result = await asyncResult;
return result.IsSuccess
    ? await Result.Of(async () => await asyncSelector(result.Value), errorHandler)
    : Result<TNew, E>.Failure(result.Error);
```

That is three state machines (the outer method, the `async` lambda, `Result.Of`), a closure and a delegate.
`BindSafe` adds `.Bind(x => x)` on top, which is a fourth.

**Evidence** (A4, nothing throws, everything already complete):

| A4 async `MapSafe` | CoreCLR (.NET 9) isolated | Unity 7 CoreCLR player | Mono player | IL2CPP Faster runtime |
|---|---:|---:|---:|---:|
| current | 26.3 ns, 97.6 B | 30.9 ns, 97.6 B | 286.3 ns | 94.5 ns |
| next+inline | 5.00 ns, 0 B | 6.25 ns, 0 B | 49.0 ns | 14.6 ns |

**Fix.** One `try`/`catch` around one `await`, plus the fast path from A-1. On the fast path, an exception that
the asynchronous selector throws synchronously must still come back through `UniTask.FromException`, so that the
behavior contract's X7 (#78) holds: the audit's prototype calls the error handler directly there
([`Prototype.cs`](experiments/NopeAudit/src/Prototype/Prototype.cs)), which is fine for the measurement and wrong
for the implementation. #99 states the requirement.

**Breaking?** No.
**Issue:** #99.

### A-3. No double-await bugs in the package

A script checked all `async` methods in the runtime for a parameter awaited more than once (231 methods
matched; none awaits a parameter twice). This matters for both backends: a pooled `UniTask` source and every
`Awaitable` may be awaited only once.

The fast path in A-1 must keep that property. The proposed test contract (#52: sync ≡ async across completed,
pending, faulted and canceled sources) covers it if the pending sources are pooled ones such as
`AutoResetUniTaskCompletionSource<T>`, which throw on a second `GetResult`.

### A-4. `Awaitable` cannot have an allocation-free fast path

**Mechanism** (from `Awaitable.cs`, `AwaitableT.cs`, `Awaitable.AsyncMethodBuilderT.cs`):

- `Awaitable<T>` is a class taken from a per-thread pool. `GetResult()` returns it to the pool, so an instance
  is valid for exactly one await.
- The method builder always rents a state machine box and an `Awaitable<T>`, even when the method completes
  synchronously.
- There is no public equivalent of `UniTask.FromResult`. A completed `Awaitable<T>` can only be produced by an
  `async` method or by `AwaitableCompletionSource<T>`, which is itself a class that holds a pooled instance.

So an `Awaitable` overload can at best skip *its own* state machine by reading a completed input, and it still
has to rent an object for the return value.

**Fix.** None. Keep the `Awaitable` overloads as plain `async` methods and say so in the README: users who care
about per-call overhead use the UniTask backend, or call `awaitable.AsUniTask()` at the boundary.

### A-5. Both backends at once: compile error, then ambiguity

**Mechanism.** `UniTask<T>` and `Awaitable<T>` are both task-like types. An `async` lambda has no type of its
own; it converts equally well to `Func<T, UniTask<U>>` and `Func<T, Awaitable<U>>`. When both overloads are
visible the compiler reports CS0121.

**Evidence** (netstandard2.1 compile of the package against `UnityEngine.CoreModule` 6000.3.30f1 and UniTask
2.5.10):

| Defines | Result |
|---|---|
| none | compiles |
| `NOPE_UNITASK` | compiles |
| `NOPE_AWAITABLE` | compiles (the `Awaitable` paths are valid code; the *tests* and the sample are not, see #55) |
| both | 8 × CS0121 inside the package (`MapSafe`, `BindSafe`), tracked in #46; compiles since #116 (released in 1.5.0) |

Fixing the eight internal call sites is not the end of it. With both defines, *user* code hits the same error
whenever no other argument picks the backend: a method on a plain `Result<T, E>` or `Maybe<T>` (`Map`, `Bind`,
`Match`, ...), a plain `IEnumerable<T>` source (`TryFirst`, `TryLast`, `Choose` with an async delegate), and the
static factories `Result.Of`, `Result.SuccessIf`, `Result.FailureIf`. On a task receiver (`UniTask<...>` or
`Awaitable<...>`) only that backend's overloads apply, and an `async` lambda compiles (behavior contract on
`develop`, sections 9 and 10):

```csharp
result.Map(async x => await LoadAsync(x));   // CS0121: UniTask or Awaitable?
result.Map(x => LoadAsync(x));               // fine: the lambda has a return type
result.Map(LoadAsync);                       // fine: method group
uniTaskOfResult.Map(async x => await LoadAsync(x));   // fine: the receiver picks UniTask
```

Measured for every callback-taking async operator family in #159. `Assets/Tests/BothDefines/BothDefinesCallSites.cs`
holds 835 user-like call sites: 759 that compile, each pinned to the overload it binds to (`Binds<...>`; 80 of them are
the explicit forms in `ExplicitForms`, 102 the synchronous state-passing overloads of #81 in `StatePassing`, 92 the
state-passing overloads of the async shapes (#105, #212, #238) in `AsyncStatePassing`, and 6, in the obsolete method
`Reserved`, the overloads still reserved for #105 that a task-returning callback with a state binds to), the 39 with an
`async` lambda where both flavours apply, which are CS0121 (#91 added the families `TapError`, `Check` and
`EnsureWith`: 35 call sites, 2 of them CS0121), and the 37 of `ReservedProbe`: a task-returning callback with a state
is CS0619 for the 3 shapes still reserved (6), an `async` lambda or a lambda that only throws, with a state, is CS0121
between the two flavours' reserved or asynchronous state overloads (19), and an untyped `null`, `default` or
throw-only callback with a state to `Ensure` or `OrElse`, or to `Bind`, `Check` or `Maybe`'s `Bind` with explicit
type arguments, is CS0121 between the synchronous and the asynchronous overload with any defines since #105 and #238
(12; `behavior-contract.md` section 10).
Unity 6000.0.85f2's compiler (Roslyn 4.3.1) and the .NET SDK's at C# 9 print the same messages; the Unity 7 alpha's
(7000.0.0a23, Roslyn 5.6.0) reported the same 37 locations of #159 at C# 9 and at its default C# 14, with fully
qualified type names (the 2 of #91 have the shape of `Tap` and `Bind` and were not measured on it). Another 140 call sites, with a callback of the other flavour than its task receiver, were measured once and are
not in the file: 56 bind to a synchronous overload and 84 do not compile, as with one define (README, "Using both
defines", footnote ¹). CI does not check those 140.

An added overload does not settle it (one taking `Func<T, Task<TNew>>` makes the call ambiguous three ways), and
`[OverloadResolutionPriority]` does not either: Roslyn 4.3.1 ignores it, newer compilers reject it in source at C# 9
(CS8773), and it resolves the call only with Roslyn 4.12 or newer and C# 13 or newer at the call site (measured with
Roslyn 4.3.1, 4.13 and 5.6.0). Making one flavour win takes either

- a signature change, such as a trailing optional parameter on the other flavour's overloads: a breaking change of
  the both-defines API (precompiled callers fail with `MissingMethodException`); or
- new public instance members on `Result<T, E>` and `Maybe<T>` that exist only under
  `#if NOPE_UNITASK && NOPE_AWAITABLE` and forward to the extension methods: not breaking (C# does not look at
  extension methods when an instance member applies, and the extension methods stay), and they remove 33 of the 39
  shapes, not the 3 sequence and 3 factory shapes. They can rebind a user's own extension method of the same name,
  and they make the public surface differ by define.

Either one picks a winning flavour, which is a design decision for the maintainer. Until it is made, 1.x keeps the
explicit forms of the README. CI compiles the 598 call sites and checks that the 39 fail with CS0121 and nothing else
(`Assets/Tests/BothDefines`, job "Compile with NOPE_UNITASK + NOPE_AWAITABLE").

**Fix.**

- *1.x:* fix the internal call sites (#46, done in #116) so that defining both is possible, and document that
  `async` lambdas on plain receivers need an explicit return type in that configuration (done in the README and
  the behavior contract). Do not auto-define `NOPE_AWAITABLE`
  ([K-2](03-packaging-and-assemblies.md#k-2-awaitable-stays-opt-in-in-1x)), and do not let UniTask detection
  act in a project that defines it ([K-1](03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)):
  either would add the second backend to projects that chose one, and break their `async` lambdas on plain
  receivers.
- *2.0:* separate the two backends' extension-method namespaces (Option 1 of the #114 review): move the
  `Awaitable` overloads to their own assembly (`NOPE.Awaitable`, namespace `NOPE.Awaitables`, static factories
  on `AwaitableResult`), and place the UniTask extension methods in their own namespace (`NOPE.UniTasks`, still
  in `NOPE.Runtime`, with UniTask static factories staying on `NOPE.Result`). Because `using NOPE;` then imports
  only the synchronous core, a file importing `using NOPE;` plus one backend's namespace (`NOPE.UniTasks` or
  `NOPE.Awaitables`) sees only one backend's extension methods, and `async` lambdas on plain receivers cannot
  collide. A 2.0 design input: #112.

### A-6. `CancellationToken` flow

**Mechanism.** No NOPE method takes a `CancellationToken`. A user delegate that needs one captures it:

```csharp
result.Bind(x => SaveAsync(x, ct));   // closure + delegate per call
```

**Options.**

| Option | Cost | Verdict |
|---|---|---|
| Add a `CancellationToken` parameter to every async overload | Doubles 242 overloads; the token is only forwarded, never observed by NOPE | No |
| State-passing overloads on the async shapes | The token is the state: `Bind(ct, static (x, ct) => SaveAsync(x, ct))`. Also covers every other captured value. | Yes |
| Nothing | Closures stay | No |

**Fix.** Async `TState` overloads for the shapes that take an async delegate. They depend on the code generator
in A-9, because they multiply the hand-written surface. Adding them in 1.6 after 1.5's synchronous `TState`
overloads (#81) carries the same overload-rebinding hazard probed in
[K-1](03-packaging-and-assemblies.md#k-1-detect-unitask-automatically): `result.Map(ct, static (x, ct) => LoadAsync(x, ct))`
compiles in 1.5 as `Result<UniTask<T>, E>` and rebinds in 1.6 to `UniTask<Result<T, E>>`, while
`result.Tap(ct, static (x, ct) => SaveAsync(x, ct));` as a statement silently changes from synchronous
fire-and-forget (`Action<T, TState>`) in 1.5 to an unawaited `UniTask` in 1.6. #105 therefore requires a
compile-and-run check of 1.5-era call sites modeled on the K-1 probe.

**Breaking?** No, additive (with the rebinding check above).
**Issue:** #105.

**As built.** 1.8.0 has them for `Map`, `Bind`, `Tap`, `Ensure` and `Match` of `Result`, also on a task receiver
with a synchronous callback (#212). After 1.8.0, #238 adds `OrElse`, `TapError` and `Check` of `Result` and `Map`,
`Bind`, `Tap` and `Match` of `Maybe` with a callback that returns a task, and moves all of them onto three shared
`async` methods per backend (`Runtime/Core/AsyncCore.cs`, generated from `AsyncCore.template`): an overload passes its
receiver, state and callback to one of them and names a fieldless struct, its step, as a type argument. IL2CPP then
compiles one state machine per shared method for the overloads that nothing calls, instead of one per overload
(about 2.5 KB of sections per overload instead of 7 to 10 KB on macOS arm64; the design note on #238 has the
measurements).

### A-7. Cancellation becomes a failure value

**Mechanism.** `Result.Of`, `MapSafe`, `BindSafe` and `TapSafe` catch `Exception`. `OperationCanceledException`
is an `Exception`, so a canceled operation is passed to `errorHandler` and comes back as
`Result.Failure(someDomainError)`.

```csharp
var r = await Result.Of(() => LoadAsync(id, destroyCancellationToken), ex => new LoadError(ex.Message));
// The object was destroyed. r is a normal failure. The chain continues:
await r.OrElse(() => LoadFallbackAsync(id))       // "recovers" from cancellation
       .Tap(data => view.Show(data));             // touches a destroyed view
```

Everywhere else in Unity async code, cancellation unwinds. UniTask reports it as `UniTaskStatus.Canceled` and
does not log it as an error. `destroyCancellationToken` exists so that work stops when the object dies. NOPE turns
that signal into data, and the caller has to remember to test for it in every `errorHandler`.

**Options.**

| | Behavior | Breaking? |
|---|---|---|
| A | Keep. Document that `errorHandler` should rethrow cancellation. | No. The trap stays. |
| B | Add an opt-in: `Result.Of(func, errorHandler, CatchPolicy.PropagateCancellation)` and the same for the `*Safe` methods, as new overloads next to the existing ones. | No, additive. |
| C | Propagate `OperationCanceledException` by default. Offer `CatchPolicy.IncludeCancellation` for the old behavior. | Yes. |

**Recommendation.** B in 1.x (#106), C in 2.0 (#59, a 2.0 design input). B is useful on its
own and becomes the migration tool for C: a project can switch call sites one at a time before the default flips.

B must be **new overloads**, not an optional parameter on the existing methods. Adding
`CatchPolicy policy = CatchPolicy.IncludeCancellation` to the existing signatures replaces them: assemblies
compiled against 1.5 fail with `MissingMethodException` until they are recompiled (precompiled plugins and
packages that ship DLLs), a method group such as `Func<..., Result<T, E>> f = Result.Of` no longer converts, and
the public API gate (#42) reports removed members. The existing two-argument signatures stay exactly as they are.

The UniTask bridge in the same issue (`SuppressCancellationThrow()` then `ToMaybe()`, giving "a value, unless
canceled") has one documented limit: `ToMaybe()` follows the `Maybe` rule that `null` is `None`, so for a
reference type a canceled task and a task that completed with `null` both give `None`. Code that has to tell them
apart keeps the tuple.

**Code size.** Four verbs (`Result.Of`, `MapSafe`, `BindSafe`, `TapSafe`) × three async shapes × two backends is
12 UniTask overloads (about 65 KB at IL2CPP *Minimal* stripping: 4.7 KB per overload plus 0.7 KB per fast-path
entry) and 12 `Awaitable` overloads (about 44 KB at 3.7 KB each, [6.1](06-feature-candidates.md#61-the-cost-of-one-more-method)).
#106 reports the IL2CPP package footprint before and after through #83 as part of the 1.6.0 size budget.

The test audit filed the decision as #59 while this audit was running, with one detail worth keeping:
cancellation of the *receiver* (`canceledTask.MapSafe(...)`) already propagates today, because only the callback
is inside the `try`. So the behavior depends on where the cancellation happens. Option C removes that
difference. The audit's analysis of impact and migration is a comment on that issue.

### A-8. `async` lambdas passed to synchronous overloads

When a project has neither define, or calls an API that has no async overload, an `async` lambda still compiles:
it binds to `Func<T, TNew>` with `TNew = Task<...>`, or to `Action<T>` as `async void`. The first silently
produces `Result<Task<X>, E>`. The second loses exceptions.

This cannot be fixed in the library. It is the second rule proposed for the analyzer package
(#84).

### A-9. Two hand-written copies of 121 overloads

**Mechanism.** The UniTask and `Awaitable` blocks are maintained by hand. Until #55, the `Awaitable` block had
never been compiled in this repository. The fast path (A-1) adds a second method per overload on the UniTask
side, and the `TState` overloads (A-6) add more.

**Fix.** Generate the async families from one description of the synchronous method. The generator runs offline
(a script or T4 template in the repository), its output is committed, and CI fails if the committed output is
stale. Unity never runs it. The generator also gives one place to change the `#if` condition
([K-1](03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)) and to emit a third backend if one is ever
approved.

**Breaking?** No. The first generated output must be API-identical to the hand-written code; the public API gate
from #42 verifies that.
**Issue:** #101.

**Done in 1.7.0 (#101).** `dotnet/tools/AsyncOverloads` writes both backends' blocks from one template per runtime
file (`dotnet/tools/AsyncOverloads/Templates`), in place: each generated `#if` line names its template, so the files,
their `.meta` and the file × region entries of `docs/testing/baseline.json` stay where they were. `@fastpath` emits
the shape of A-1's "For #101's generator", and `Backend.cs` is the one place for the `#if` conditions (K-1). The
first output reproduces the hand-written code, drift included: the runtime diff is comments on directive lines,
and the runtime DLLs of 15 define combinations are byte-identical before and after
(`docs/design/experiments/issue101/`). The 16 places where the two copies had drifted apart are kept as
`@uniTask` / `@awaitable` sections; #203 wrote each of them once for both backends, which changes the IL of four
`MoveNext` bodies of the UniTask builds only (`docs/design/experiments/issue203/`). CI runs `check` in the build job; CONTRIBUTING.md,
"Adding or changing an async overload", shows how to add one.

Only the backend dimension is generated: each async shape of an operation is still written out in the template,
because the bodies differ per shape. A Roslyn source generator was rejected for three reasons:

- Unity applies a `RoslynAnalyzer` DLL to every assembly that references `NOPE.Runtime`.
- The package would stop shipping the source users read and step into.
- The gates that read the runtime text would see none of it: `BuildRegions`, ApiCoverage, `baseline.json` and
  Stryker.

Since #206 the web-request adapter is generated too: its template's `@condition NOPE_WEBREQUEST_SUPPORT` puts the
module's symbol before the backend's condition in each generated `#if`, so no async code of the runtime is written by
hand (`docs/design/experiments/issue206/`).

### A-10. Code size of async overloads on IL2CPP

**Mechanism.** An `async` method is a state machine struct, its `MoveNext`, and instantiations of the builder's
generic methods (`Start<TStateMachine>`, `AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>`) and of UniTask's
pooled runner (`AsyncUniTask<TStateMachine, T>`). IL2CPP pays for that twice:

- **Fixed cost, called or not.** Unity's default managed stripping level for IL2CPP (*Minimal*) keeps every
  method of a user assembly that the build references. For each generic method IL2CPP then compiles a fully
  shared body (`..._TisIl2CppFullySharedGenericAny_..._gshared`), the fallback for type arguments that were
  not known at build time (reflection, generic virtual methods). For an async overload that includes its state
  machine and the builder and runner instantiations for it.
- **Cost per use.** Every distinct set of value-type arguments that the game really calls gets a specialized
  copy of the overload and its state machine. And every new value-type result that flows through a `UniTask<T>`
  instantiates UniTask's generic types for that `T`, and the class-library types those reach.

**Evidence** (IL2CPP, *Faster runtime*, arm64, size of the code compiled from C#; one player build per row,
[`code-size.sh`](experiments/NopeAudit/unity/code-size.sh)):

| Build | Code from C# | Added |
|---|---:|---:|
| UniTask referenced, NOPE not referenced | 35,137,780 | |
| + NOPE referenced, synchronous API only, nothing called | 35,190,704 | 53 KB (0.9 KB per method) |
| + the 121 UniTask overloads compiled in, nothing called | 35,765,392 | 575 KB (4.7 KB per overload) |
| the same with the 121 `Awaitable` overloads instead | 35,636,588 | 446 KB (3.7 KB per overload) |
| + the 11 synchronous audit scenarios | 35,863,516 | 98 KB |
| + the 4 async audit scenarios | 36,153,668 | 290 KB |

The linker maps of the builds say what each difference consists of
([`linkmap_diff.py`](experiments/NopeAudit/tools/linkmap_diff.py); full tables in
[`SUMMARY.md`](experiments/NopeAudit/results/SUMMARY.md)):

- **The 121 unused UniTask overloads, 575 KB.** 483 KB (84%) is the fully shared `MoveNext` and
  `SetStateMachine` bodies of their state machines, about 4 KB per overload. 84 KB is the 121 entry methods,
  0.7 KB each.
- **The eleven synchronous scenarios, 98 KB.** 19 KB is 132 specialized NOPE methods, about 150 bytes each.
  60 KB is class-library code instantiated for the new types (comparers, lists, tuples), and 16 KB is the
  scenarios themselves.
- **The four async scenarios, 290 KB.** 186 KB is class-library code (`Task<T>`, `ValueTask<T>`, their builders,
  comparers, tuples) and 75 KB is UniTask's own generic types. Both are instantiated for the one value-type
  result that these scenarios put into a `UniTask<T>`: `Result<int, ErrorCode>`. The map shows five new
  instantiations of each `Task<T>` and `AsyncTaskMethodBuilder<T>` method. `UniTask<T>` converts implicitly to
  `ValueTask<T>` and has `AsTask()`, and its `SuppressCancellationThrow()` returns `UniTask<(bool, T)>`, which is
  a new `T` with the same members again; the default stripping level keeps all of that. The specialized state
  machines of the overloads that the scenarios call are 17 KB, the scenario code is 21 KB, and NOPE's own methods
  are 1.4 KB.

With managed stripping set to *High*, the unused package costs 64 bytes, and the package with
all fifteen scenarios costs 256 KB where the default level costs 1016 KB. The async scenarios
alone drop from 290 KB to 136 KB. Most of what the default level costs is code that nothing
calls. The level is the project's choice (*High* also removes code that is reached only through
reflection), so the library cannot rely on it. A package that the build does not reference costs nothing.

Consequences:

- **What grows with the API surface is the fixed cost.** Unused, an async overload costs
  5.6× what a synchronous method does, in every default-stripped build. New async surface
  has to earn that.
- **Calling the API is cheap in NOPE's own code.** A specialized method is about 150 bytes.
- **The large per-use cost belongs to the result type, not to NOPE's overloads.** The first
  `UniTask<Result<int, ErrorCode>>` in a build costs about a quarter of a megabyte at the default stripping
  level, and a hand-written `async UniTask<Result<int, ErrorCode>>` method would pay it too. Reference types
  share one instantiation and enums share by underlying type, so what counts is how many distinct value-type
  shapes of `Result<T, E>` cross an `await`. A `Map` to a new value type in an async chain adds one. The audit
  measured one shape; what a second one adds was not measured separately.
- The fast path ([A-1](#a-1-a-completed-source-still-pays-for-a-state-machine)) adds a non-`async` entry method
  per overload (today's entry methods are 0.7 KB each in shared form) and removes nothing. Its footprint has to
  be measured when it is implemented.
- Enabling the UniTask overloads is not free for a project that never calls them
  ([K-1](03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)).

**Since #307** the fixed cost is smaller where one overload can serve another without a cost a caller can see.
A UniTask overload with a `Result` or `Maybe` receiver and a callback that returns a task, whose overload with a
task receiver has the same body after it awaits the receiver, is no longer `async`: it calls that overload with
`new UniTask<Result<T, E>>(result)`, a completed task that allocates nothing and whose `await` does not suspend.
35 overloads are such forwarders, and IL2CPP compiles no state machine, builder or runner instantiation for them;
their callbacks run as before, and an exception of one faults the returned task as before. `Bind`, `BindSafe` and
`MapSafe` reach the fast path of [A-1](#a-1-a-completed-source-still-pays-for-a-state-machine) through it on
Mono and IL2CPP. The `Awaitable` overloads cannot do the same: an `Awaitable` has no completed task that allocates
nothing ([A-1](#a-1-a-completed-source-still-pays-for-a-state-machine)). The template keeps their text
(`@uniTask` / `@awaitable`, `dotnet/tools/AsyncOverloads/README.md`).

**Fix.** Apart from #307, there is nothing to fix in the existing overloads. The numbers set a budget for new ones: see
[6. Feature candidates](06-feature-candidates.md#61-the-cost-of-one-more-method). The README should mention the
stripping level (#92), and the size gate should track both figures: the package footprint and
the cost of a reference scenario (#83, which owns the gate; #97).

## 2.3 Related issues from the test audit

Filed under #52 while this audit was running. They are decisions about behavior, and the designs above have to
work with either outcome. (The positioning work filed #82 for the fast path of A-1 itself; the design above is
a comment there.)

| Issue | Topic | What this audit adds |
|---|---|---|
| #58 | Three UniTask `OrElse` overloads throw synchronously; their `Awaitable` twins return a faulted task | The entry method of [A-1](#a-1-a-completed-source-still-pays-for-a-state-machine) is non-`async` and wraps the delegate call in `try`/`catch` → `UniTask.FromException`. The same pattern gives these three overloads a faulted task without a state machine, so consistency no longer costs the fast path. Until #58 is decided, the fast-path work leaves them as they are. |
| #60 | `Or(…, task)` and async `Combine` leave input tasks un-awaited | Observing the dropped tasks changes no result and no timing, and the generator ([A-9](#a-9-two-hand-written-copies-of-121-overloads)) is the one place to do it for both backends. A fast path must not read fewer inputs than today's code does. |
| #62 | Inventory of quirks pinned by the behavior contract | Items 6 and 7 are covered without a breaking change by #90, item 12 by #102; item 8 is #85 and #110; the rest are 2.x decisions. |
| #78 | UniTask flavor: an `OperationCanceledException` thrown by an asynchronous selector reaches the `MapSafe`/`BindSafe` handler as a new instance | The closure-free rewrite of [A-2](#a-2-async-mapsafe-and-bindsafe-stack-up-to-four-state-machines-and-a-closure) would hand over the thrown instance if written as one plain `try`/`catch`. #99 keeps today's behavior with `UniTask.FromException` on the synchronous-throw path until #78 is decided. The fast path of A-1 uses the same call, so it behaves like an `async` method that has not suspended. |
| #72 | Allocation assertions per public member | The benchmark suite (#97) asserts per scenario, where captured state and pending tasks show up. Both use the same helper. |

## 2.4 Target design

1. One generated source of truth for all async shapes (#101).
2. UniTask overloads: non-`async` entry with a `Succeeded` fast path, `async` core (#82).
3. `Awaitable` overloads: plain `async` methods, opt-in, moved to their own assembly in 2.0
   (#112).
4. State-passing async overloads carry `CancellationToken` and any other state (#105).
5. Cancellation propagates: opt-in in 1.x (#106), default in 2.0 (#59).
6. No `ValueTask`/`Task` backend for now. With the generator it is cheap to produce, but it is a third copy of
   the API to document and test. The positioning document skips it for the same reason (its section 7.2).
