# Performance

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/performance.md) · [日本語](ja/performance.md) · [中文](zh-CN/performance.md)</sub>

Unless a sentence names another source, every number on this page is from the [head-to-head benchmark page](../../../docs/benchmarks/head-to-head.md), which a script generates from the CI runs of 2026-12-11. The page compares NOPE's sources at commit 438f452 with CSharpFunctionalExtensions (CFE) 3.7.0. That commit holds the runtime changes of 1.7.0 except the state-passing overloads (#81), which the page does not measure ([section 6](result.md#6-pipelines-that-need-context) has their own numbers). Every run is on a GitHub-hosted runner, Linux x64:

| Runtime | CPU of the published runs | On the page |
|---|---|---|
| CoreCLR, .NET 8.0.34 | AMD EPYC 9V74 | [CoreCLR net8.0](../../../docs/benchmarks/head-to-head.md#coreclr-net80-net-8034) |
| CoreCLR, .NET 9.0.23 | Intel Xeon 6975P-C | [CoreCLR net9.0](../../../docs/benchmarks/head-to-head.md#coreclr-net90-net-9023) |
| Unity 6000.0.85f2 IL2CPP player (Release, *Faster runtime*, Managed Stripping Level Minimal) | AMD EPYC 9V45 | [Unity 6 IL2CPP](../../../docs/benchmarks/head-to-head.md#unity-6000085f2-il2cpp-release-optimizespeed-stripping-minimal-player-il2cpp-release-linux-x64) |
| Unity 6000.0.85f2 Mono player | AMD EPYC 7763 | [Unity 6 Mono](../../../docs/benchmarks/head-to-head.md#unity-6000085f2-mono-player-mono-linux-x64) |

How to read the numbers ([in full](../../../docs/benchmarks/head-to-head.md#how-to-read-the-tables)):

- A ratio is NOPE's time over CFE's: below 1, NOPE is faster. The page publishes a ratio only when a second CI run on the same CPU model reproduces it.
- On CoreCLR, B is the bytes allocated per operation. On the players, it is the heap's growth per operation with the garbage collector off.
- **Unity 7 is pending (#221).** The Unity 7 players (7000.0.0a23, an alpha) and the runs on a macOS arm64 workstation are not on the page yet. No number on this page is about Unity 7 unless its sentence says so.
- Nothing here is a claim about Android, iOS or WebGL (#214).

## Synchronous pipelines

A purchase: find the item, check the level, the gold and the inventory, reserve a slot, fold the receipt. With `static` lambdas, the time per purchase, NOPE's first, and NOPE's time over CFE's:

| Scenario | Unity 6000.0.85f2 IL2CPP, Linux x64, AMD EPYC 9V45 | Unity 6000.0.85f2 Mono, Linux x64, AMD EPYC 7763 | .NET 8.0.34, Linux x64, AMD EPYC 9V74 (isolated) |
|---|---|---|---|
| Enum error, mixed outcomes | [0.35×](../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2): 60.5 ns, 0 B against 173 ns, 35 B | [0.40×](../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-3): 104 ns, 0 B against 260 ns, 35 B | [0.73×](../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes): 11.2 ns against 15.3 ns, 0 B each |
| Enum error, every purchase fails at the first step | [0.15×](../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-2): 16.6 ns, 0 B against 110 ns, 96 B | [0.25×](../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-3): 70.4 ns, 0 B against 285 ns, 96 B | [0.57×](../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step): 7.96 ns against 14.0 ns, 0 B each |
| Struct error without `IEquatable<T>`, mixed outcomes | [0.11×](../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-2): 74.3 ns, 0 B against 699 ns, 376 B | [0.06×](../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-3): 120 ns, 0 B against 1,864 ns, 445 B | [0.25×](../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes): 12.7 ns, 0 B against 51.7 ns, 102.375 B |

CFE checks the error of every successful step against `default(E)` with `EqualityComparer<E>.Default`, which boxes a struct that does not implement `IEquatable<E>`; NOPE does not allocate there.

With lambdas that capture, both libraries allocate a closure, and the gap narrows. In the first scenario NOPE allocates 152.094 B per purchase and CFE as much on .NET 8.0.34 and .NET 9.0.23 ([.NET 9.0.23 rows](../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-1)), and NOPE 325 B against CFE's 360 B on both Unity 6000.0.85f2 players (Linux x64). NOPE takes 0.77× CFE's time on the Mono player (549 against 717 ns, AMD EPYC 7763) and 0.92× on .NET 8.0.34 (29.8 against 32.5 ns, isolated, AMD EPYC 9V74). On the IL2CPP player the page gives no ratio, because NOPE's row is marked both "wide" and "orders": its processes' medians spread ±41% around 217 ns, and it took 284 ns when its process ran the scenarios in catalogue order and 165 ns in reverse order ([IL2CPP rows](../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2)). The [state-passing overloads](result.md#6-pipelines-that-need-context) remove the closure.

## Async pipelines

An async purchase: load the item (async), check the level, reserve a slot after checking the inventory (async), fold the receipt. NOPE runs on UniTask and CFE on `Task`, the task type each is built for. Part of each gap is the task types' own cost, so every row is paired with a hand-written `async` method of the same task type ([the task types' floors](../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors)).

On the Unity 6000.0.85f2 Mono player (Linux x64, AMD EPYC 7763), with `static` lambdas:

| Scenario | NOPE on UniTask | Hand-written `async UniTask` | CFE on `Task` | Hand-written `async Task` | NOPE / CFE |
|---|---|---|---|---|---|
| Every step completes at once | 370 ns, 0 B | 214 ns, 0 B | 1,739 ns, 637 B | 703 ns, 269 B | [0.21×](../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3) |
| Every step suspends | 1,854 ns, 0 B | 813 ns, 0 B | 6,958 ns, 2,565 B | 3,383 ns, 1,305 B | [0.27×](../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3) |

Much of that lead is UniTask's lower floor. Over its own hand-written method, NOPE adds 156 ns and 1,041 ns, and CFE adds 1,037 ns and 3,576 ns ([the split](../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors-2)). With capturing lambdas, the ratios are 0.37× and 0.32×, and NOPE allocates 341 B per purchase against CFE's 978 B and 2,906 B.

On the Unity 6000.0.85f2 IL2CPP player (Linux x64, AMD EPYC 9V45), when every step completes at once, with `static` lambdas: NOPE on UniTask takes 205 ns and 0 B (hand-written `async UniTask`: 142 ns), and CFE on `Task` takes 4,334 ns and 718 B (hand-written `async Task`: 1,572 ns and 331 B). The page publishes no ratio for this pair: it is not reproduced, because the second run withheld it when the hand-written twins in its two processes disagreed. The page also withholds the scenario in which every step suspends on IL2CPP until a run explains it ([IL2CPP rows](../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)).

On CoreCLR, when every step suspends, NOPE on UniTask takes 0.90× CFE on `Task`'s time with `static` lambdas (581 against 645 ns, where hand-written `async UniTask` takes 233 ns and `async Task` 293 ns) and 0.91× with capturing lambdas on .NET 8.0.34 (isolated, AMD EPYC 9V74), and 0.82× and 0.81× on .NET 9.0.23 (shared process, Intel Xeon 6975P-C). In all four, most of the lead is UniTask's lower floor. With `static` lambdas NOPE allocates 0 B and CFE on `Task` 944.094 B ([.NET 8.0.34 rows](../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends), [.NET 9.0.23 rows](../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-1)). When every step completes at once, the page publishes no CoreCLR ratio against CFE on `Task`, and CFE on `Task` is ahead in the raw numbers on .NET 8.0.34. Against CFE on `ValueTask`, NOPE on UniTask takes 0.83× and 0.82× its time with capturing and `static` lambdas on .NET 8.0.34 (AMD EPYC 9V74), and 0.69× and 0.63× on .NET 9.0.23 (Intel Xeon 6975P-C), all four in isolated processes and reproduced ([.NET 8.0.34 rows](../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once), [.NET 9.0.23 rows](../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)). See also [When CSharpFunctionalExtensions is the better choice](when-cfe-is-better.md).

The `Awaitable` backend costs more CPU than the UniTask backend; the same section has its numbers.

## Code size

What each library adds, with the page's scenarios, to a Unity 6000.0.85f2 IL2CPP player (Release, *Faster runtime*, StandaloneLinux64, ELF64), in bytes of sections ([code size](../../../docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player)):

| Managed Stripping Level | NOPE (UniTask backend) | CFE |
|---|---:|---:|
| [Minimal](../../../docs/benchmarks/head-to-head.md#managed-stripping-level-minimal), Unity's default for IL2CPP | +3,268,008 B (code +1,529,728 B) | +8,167,380 B (code +2,732,416 B) |
| [High](../../../docs/benchmarks/head-to-head.md#managed-stripping-level-high) | +542,088 B (code +279,776 B) | +409,496 B (code +192,496 B) |

NOPE is smaller at Minimal and larger at High. At both levels, each library's player ran every scenario with the right checksum. Compiling both of NOPE's backends (`NOPE_UNITASK` and `NOPE_AWAITABLE`) adds 1,497,188 B more at Minimal and 0 B at High. Unity 7's code sizes are pending (#221).

## Performance notes

Settings and patterns that change the numbers more than the choice of library does. Each comes from NOPE's architecture audit, which measured NOPE 1.4.1 on an Apple M4 Max (macOS arm64) with Unity 6000.3.30f1 unless the note names another version.

- **IL2CPP code generation.** With *Faster (smaller) builds* (`Il2CppCodeGeneration.OptimizeSize`), the same five-step pipeline took 185.2 ns instead of 15.3 ns with *Faster runtime*, 12× as long, and 4× to 22× across the audit's scenarios (IL2CPP, Release, Minimal; [P-9](../../../docs/design/01-runtime-performance.md#p-9-il2cpp-faster-smaller-builds-costs-an-order-of-magnitude)). No change in the library can recover it. NOPE is designed for *Faster runtime*, the setting of every IL2CPP number above.
- **Unity 7 players built from the command line.** A Unity 7000.0.0a23 CoreCLR player built by an Editor in batch mode without `-releaseCodeOptimization` contains C# compiled in Debug mode. It ran the audit's scenarios 3× to 19× slower, and its async pipeline took 351.4 ns and 592 B per call instead of 30.9 ns and 0 B ([P-13](../../../docs/design/01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default)). Build Unity 7 players from an Editor in Release mode before you measure them. This was one alpha; it may change before Unity 7 ships.
- **Managed stripping and code size.** At *Minimal*, referencing NOPE added 53 KB of native code with nothing called, and compiling in its 121 UniTask overloads added 575 KB more (446 KB for the 121 `Awaitable` overloads instead). At *High*, the unused package cost 64 bytes (IL2CPP, *Faster runtime*; [A-10](../../../docs/design/02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)).
- **`IEquatable<T>` on struct payloads and errors.** `==` and `Equals` on a result box a struct `T` or `E` that does not implement `IEquatable<T>`. A million comparisons of a `Result` with a 48-byte struct payload took 193.4 ns each with 1,551 garbage collections in a Mono player, 99.8 ns with 623 in an IL2CPP player, and 196.2 ns with 78 in a Unity 7000.0.0a23 (alpha) CoreCLR player, against 0.4 to 13.7 ns and none for a `Result<int, ErrorCode>` with an enum error ([P-7](../../../docs/design/01-runtime-performance.md#p-7-equality-and-hashing)). Implement `IEquatable<T>` on such structs. NOPE's own `Unit` implements it since 1.7.0 (#102).
- **`Awaitable` has no allocation-free fast path.** `Awaitable<T>` has no public factory for a completed value, so NOPE's `Awaitable` overloads remain plain `async` methods and cannot skip that work when every step has already completed, as the UniTask backend does ([A-4](../../../docs/design/02-async-architecture.md#a-4-awaitable-cannot-have-an-allocation-free-fast-path)). Where the cost per call matters, use the UniTask backend, or `awaitable.AsUniTask()` at the boundary.
- **Code Optimization in Debug mode and development builds (unoptimized C#).** With the Editor's **Code Optimization** set to **Debug** (toggle via the bug icon at the right of the Editor status bar, or *Preferences > General > Code Optimization On Startup*), and in development player builds, C# compiles without optimizations: expect 104 to 560 B per call on completed UniTask overloads that enter an `async` state machine (synchronous methods and fast-path UniTask overloads stay 0 B). Optimized builds (Release code optimization, non-development players) allocate 0 B on all of those paths ([allocation baseline](../../../docs/testing/allocation-baseline.md)); switch to Release before you profile allocations.

## Reusing one exception on IL2CPP

On IL2CPP, each time the same exception instance is captured and rethrown with `ExceptionDispatchInfo`, the runtime adds that rethrow's frames to the instance, and its `StackTrace` grows without bound. Every `async` method, UniTask, `Awaitable` and NOPE's asynchronous operators do that when an exception passes through them. In #157, 500 rethrows of one instance grew its `StackTrace` from 5,379 to 2,728,921 characters (+7.84 MB live) on a Unity 6000.0.85f2 IL2CPP player, and a test class that reused its exceptions reached 8 GB in 21 s on Unity 7000.0.0a23 IL2CPP (an alpha). So do not keep one exception in a field and throw it on every failure: create one per failure, or return an error value, which is what `Result<T, E>` is for.

## Burst

**Types yes, operators no.**

With unmanaged type arguments (primitives, enums, and unmanaged structs), `Result<T, E>` and `Maybe<T>` are unmanaged structs and compile under Unity Burst (`[BurstCompile]`):

- **Works inside Burst:** constructing (`Success`, `Failure`, implicit conversions, `Maybe<T>.From`, `Maybe<T>.None`), branching (`IsSuccess`, `IsFailure`, `HasValue`, `HasNoValue`), reading (`Value`, `Error`), `TryGetValue`, `TryGetError`, `Deconstruct` (including positional patterns), and `GetValueOrDefault`. In a Burst player build, reading `Value` on a failure or `Error` on a success aborts the application instead of throwing, because Burst turns a `throw` into an abort; prefer `TryGetValue` and `TryGetError` inside jobs.
- **Does not work inside Burst:** NOPE's pipeline operators (`Map`, `Bind`, `Ensure`, `Tap`, `Match`, `Finally`, `OrElse`, `Check`, and their state-passing overloads). Each of these operators takes a managed delegate (`Func<>` or `Action<>`), which Burst rejects with `BC1016` (`The managed function ... is not supported`). A single `BC1016` makes Burst fall back to managed code for every entry point in that assembly, and fails Burst AOT player builds. `Equals`, `==` and `!=` (they call `EqualityComparer<T>.Default`: `BC1016`, whatever `T` and `E` are) and `ToString()` (allocates a `string`) are also not Burst-compatible; compare with `TryGetValue` / `TryGetError` and the payloads' own `==`.

Inside a Burst job, use `Result<T, E>` and `Maybe<T>` as data and branch by hand instead of chaining operators:

```csharp
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

public enum StepError { None, OutOfRange, InvalidWeight }

[BurstCompile]
public struct ComputeScoreJob : IJob
{
    public int Input;
    public NativeArray<int> Output;
    public NativeArray<StepError> Error;

    public void Execute()
    {
        Result<int, StepError> step = Validate(Input);
        if (!step.TryGetValue(out int valid))
        {
            Error[0] = step.TryGetError(out StepError error) ? error : StepError.None;
            return;
        }

        Maybe<int> bonus = valid > 10 ? Maybe<int>.From(valid * 2) : Maybe<int>.None;
        Output[0] = bonus.TryGetValue(out int b) ? b : valid;
        Error[0] = StepError.None;
    }

    private static Result<int, StepError> Validate(int value)
    {
        if (value <= 0) return Result<int, StepError>.Failure(StepError.OutOfRange);
        if (value > 1000) return Result<int, StepError>.Failure(StepError.InvalidWeight);
        return Result<int, StepError>.Success(value);
    }
}
```

With `NOPE_UNITASK` defined, a Burst assembly that calls NOPE extension methods such as `GetValueOrDefault` must also reference `UniTask` in its `.asmdef` (otherwise C# overload resolution fails with `CS0012`), as any assembly using NOPE under the UniTask backend must.

NOPE does not ship Burst-compatible pipeline operators. Delegate-free struct-functor operators (`MapF<..., TFunc>`) compile under Burst, but were measured no faster than a cached delegate on IL2CPP or Mono, require explicit type arguments at every call site, and cannot take lambdas ([positioning, 4.7](../../../docs/design/positioning.md#47-unity-semantics-and-burst), [6.3](../../../docs/design/positioning.md#63-rejected-with-the-measurement-that-rejected-it)). If Burst operators are requested, they belong in their own separate assembly rather than `NOPE.Runtime`. The shipped package `com.kwanjoong.nope` does not depend on `com.unity.burst`; the repository's Unity CI verifies type-level Burst compilation with `Assets/Tests/Burst` (`NOPE.Tests.Burst`).
