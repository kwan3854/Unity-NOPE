# When CSharpFunctionalExtensions is the better choice

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/when-cfe-is-better.md) · [日本語](ja/when-cfe-is-better.md) · [中文](zh-CN/when-cfe-is-better.md)</sub>

CSharpFunctionalExtensions (CFE) 3.7.0 is the better choice, or as good, in these cases. As in [Performance](performance.md), the head-to-head numbers on this page come from the CI runs of the [benchmark page](../../../docs/benchmarks/head-to-head.md), on GitHub-hosted runners, Linux x64. The page lists every measured case [where CFE is as good or better](../../../docs/benchmarks/head-to-head.md#where-cfe-is-as-good-or-better).

## You need more than results and optional values

CFE's API is wider. Of its 62 method families, NOPE has 29 under the same name and 9 under another, and skips 24 on purpose. CFE also has domain-modelling base classes (`Entity`, `ValueObject` and others), `System.Text.Json` converters (in its net8.0 asset), a global `Result.Configuration`, and four result types where NOPE has `Result<T, E>` only. The [migration guide](migrating-from-csharpfunctionalextensions.md) lists each family, and the [15 behaviour differences](migrating-from-csharpfunctionalextensions.md#behaviour-differences) that a search-and-replace does not catch.

## Your async code is on `Task` or `ValueTask`

CFE's async API runs on `Task` and `ValueTask`, which every .NET runtime has, with no other package. NOPE's needs UniTask or Unity 6's `Awaitable` ([asynchronous code](migrating-from-csharpfunctionalextensions.md#asynchronous-code)). On CoreCLR the two are close:

- When every step completes at once, the page withholds the ratio against CFE on `Task`, and CFE on `Task` is ahead in the raw numbers on .NET 8.0.34 (AMD EPYC 9V74): NOPE on UniTask takes 1.37× its time with capturing lambdas and 1.44× with `static` lambdas in a shared process ([.NET 8.0.34 rows](../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)). In all eight rows of this scenario on .NET 8.0.34 and .NET 9.0.23 (Intel Xeon 6975P-C; [.NET 9.0.23 rows](../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)), NOPE's operators add 9.61 to 51.8 ns more over UniTask's floor than CFE's add over `Task`'s ([the split](../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors)).
- CFE on `ValueTask` allocates 0 B in that scenario with `static` lambdas, as NOPE does, and 160 B per purchase with capturing lambdas, as NOPE does (.NET 8.0.34 and .NET 9.0.23). Its time is not lower: NOPE on UniTask takes 0.83× and 0.82× of it with capturing and `static` lambdas on .NET 8.0.34 (AMD EPYC 9V74), and 0.69× and 0.63× on .NET 9.0.23 (Intel Xeon 6975P-C), all four in isolated processes and reproduced ([.NET 8.0.34 rows](../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once), [.NET 9.0.23 rows](../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)).
- Where NOPE is faster on CoreCLR (every step suspends, in [Async pipelines](performance.md#async-pipelines)), most of its lead is UniTask's lower floor.
## You use `Awaitable`

NOPE's `Awaitable` backend costs more CPU than CFE on `Task` when every step completes at once. On the Unity 6000.0.85f2 Mono player (Linux x64, AMD EPYC 7763), it takes 1.99× CFE's time with `static` lambdas (3,461 against 1,739 ns) and 1.80× with capturing lambdas; there a hand-written `async Awaitable` method takes 1,581 ns and a hand-written `async Task` method 703 ns ([Mono rows](../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3)). When every step suspends, it takes 0.75× and 0.78× CFE's time (5,248 against 6,958 ns with `static` lambdas, where a hand-written `async Awaitable` method takes 2,705 ns and an `async Task` method 3,383 ns; [Mono rows](../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3)). On the Unity 6000.0.85f2 IL2CPP player (Linux x64, AMD EPYC 9V45), when every step completes at once, it took 12,894 ns against CFE on `Task`'s 4,334 ns, with hand-written methods at 6,172 ns (`Awaitable`) and 1,572 ns (`Task`). That ratio is not reproduced: the second run withheld it because the hand-written twins in its two processes disagreed ([IL2CPP rows](../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)). With `static` lambdas it allocates 0 B on both players. For speed, use NOPE's UniTask backend.

## You rely on returning to the main thread

With `Result.Configuration.DefaultConfigureAwait = true`, CFE on `Task` resumed on the main thread in 20 of 20 trials after a `TaskCompletionSource` completed on a thread-pool thread. NOPE adds no thread hop and has no such setting: after a `UniTaskCompletionSource` completed on a pool thread, NOPE on UniTask continued off the main thread in 20 of 20 trials, as hand-written UniTask code did. Measured on .NET 8.0.34 with a simulated main thread, and on the main thread of both Unity 6000.0.85f2 players, Linux x64 ([thread affinity](../../../docs/benchmarks/head-to-head.md#thread-affinity)). With NOPE, return to the main thread yourself where the next step needs it, for example with `await UniTask.SwitchToMainThread()`.

## Your lambdas capture

Both libraries then allocate the same closure: 152.094 B per purchase each on .NET 8.0.34 and .NET 9.0.23, and 325 B each on both Unity 6000.0.85f2 players (Linux x64) when every purchase succeeds. In that scenario NOPE's lead narrows to 0.83× CFE's time on the Mono player (AMD EPYC 7763; [Mono rows](../../../docs/benchmarks/head-to-head.md#penumok-purchase-enum-error-every-purchase-succeeds-3)), and several CoreCLR rows show no difference beyond the spread. In synchronous code, `static` lambdas or the [state-passing overloads](result.md#6-pipelines-that-need-context) remove the closure. The state-passing overloads are synchronous only in 1.7.0; since 1.8.0 `Map`, `Bind`, `Tap`, `Ensure` and `Match` of `Result` take a state in async steps too.

## You strip with *High*

At Managed Stripping Level High, CFE adds 409,496 B of sections to the Unity 6000.0.85f2 IL2CPP player (Linux x64) and NOPE 542,088 B. At Minimal, NOPE adds much less: 3,268,008 B against 8,167,380 B ([Code size](performance.md#code-size)).

## You want one `using`

NOPE's core API is in three namespaces, `NOPE.Runtime.Core.Result`, `NOPE.Runtime.Core.Maybe` and `NOPE.Runtime.Core` (for `Unit`); the Unity adapters and the liveness helpers `WhereAlive` and `TryGetAlive` are in the opt-in `NOPE.Runtime.UnityKit`. A file needs each namespace it uses. CFE puts nearly all of its API in `CSharpFunctionalExtensions` ([namespaces](migrating-from-csharpfunctionalextensions.md#namespaces-and-types)).

If you move between the two, the [migration guide](migrating-from-csharpfunctionalextensions.md) maps each family, and the package's *CSharpFunctionalExtensions interop* sample converts results at the boundary.
