# B3 Research Notes: Cysharp Philosophy & Unity Modern C# OSS Flagships

- **Workstream**: B3 (Cysharp philosophy & VContainer) — NOPE 2.0 Research B
- **Access Date for All Web Sources**: `2026-12-08`
- **Scope**: Primary English and Japanese sources (GitHub READMEs/source/issues, `neue.cc`, `medium.com/@neuecc`, `tech.cygames.co.jp`, `vcontainer.hadashikick.jp`, `hadashia.hatenablog.com`, SpeakerDeck, Qiita) across **UniTask**, **R3**, **MessagePipe**, **VContainer**, **MemoryPack**, **ZLogger**, **ObservableCollections**, and **Utf8StringInterpolation** (with **ZString** and **ZLinq** / **MessagePack v3–v4** context).

---

## Executive Summary

Across a decade of high-adoption C# and Unity OSS — led by Yoshifumi Kawai (**neuecc**, CEO/CTO of Cysharp) and closely aligned author **hadashiA** (creator of VContainer and co-designer of ZLogger v2) — a remarkably coherent engineering philosophy emerges. Rather than wrapping existing abstractions with thin syntactic sugar or chasing enterprise/academic purity, Cysharp libraries **remove structural pain at the source** by aligning directly with the C# compiler, modern .NET primitives, and Unity's actual execution model (`PlayerLoop`, IL2CPP/AOT, Boehm GC, single-threaded engine callbacks).

Six core pillars define this philosophy and directly inform NOPE 2.0:

1. **Compiler- and Runtime-Native Performance, Not Afterthought Tuning**: Use custom `AsyncMethodBuilder`s (UniTask), `abstract class` + sealed operator dispatch (R3), Roslyn Incremental Source Generators (MemoryPack, VContainer, ZLogger, MessagePack v3), C# 10 `[InterpolatedStringHandler]` (ZLogger v2, Utf8StringInterpolation), `ref struct` / `ReadOnlySpan<T>` / `IBufferWriter<byte>` (ObservableCollections, MemoryPack, Utf8StringInterpolation), and immutable containers (VContainer) so the happy path is zero-allocation by design.
2. **BCL Familiarity, Zero Aliases, Explicit Defaults**: Adopt standard .NET abstractions (`CancellationToken`, `TimeProvider`, `ILogger`, `IBufferWriter<byte>`, `IUtf8SpanFormattable`, `Enumerable` method names) whenever they fit; invent a new primitive only when the standard abstraction is structurally broken for the domain (`Observable<T>` over `IObservable<T>`, `UniTask` over `Task`, `NotifyCollectionChangedEventArgs<T>` over `NotifyCollectionChangedEventArgs`). Refuse duplicate aliases and implicit magic.
3. **Deliberate Anti-Features**: Great libraries are defined as much by what they refuse to support (R3 dropping `IScheduler`, synchronous schedulers, single-value Observables, and `OnError` auto-unsubscribe; VContainer refusing scene-wide reflection scanning, `NonLazy`, `Signal`, and `MemoryPool`; UniTask forbidding double-await without `.Preserve()`; MemoryPack refusing untrusted cross-boundary input).
4. **First-Class Unity Ergonomics Without Engine Pollution**: Keep core packages engine-agnostic (`noEngineReferences: true` or pure NuGet DLLs), then layer crisp Unity integration: `PlayerLoop` hooks, Inspector-serializable bridges (`SerializableReactiveProperty`, `LifetimeScope`), lifecycle cancellation (`destroyCancellationToken`, `AddTo`), and opt-in Editor Diagnostics/Tracker windows (`UniTaskTracker`, `ObservableTracker`, `MessagePipe Diagnostics`, `VContainer Diagnostics`).
5. **Ruthless Benchmark Honesty & README-as-Manual**: Publish reproducible BenchmarkDotNet (and Unity IL2CPP) measurements against real built-in/incumbent pain points, reject benchmark hacks, explicitly document caveats (Debug vs Release builds, security boundaries, pooling trade-offs), and make the GitHub README a complete, copy-pasteable manual backed by deep bilingual Japanese/English architectural essays.
6. **The 2023–2025 Packaging Inflection**: Cysharp abandoned `#if UNITY_*` source-only UPM/`.unitypackage` distribution in favor of **modern-C# NuGet core DLL (`NuGetForUnity`) + thin UPM `*.Unity` adapter**, liberating library authors from Unity's lagging C# language version while delivering automatic Roslyn Source Generator/Analyzer activation and clean `.NET` + Unity code sharing ("C# Grand Unified Theory" / C#大統一理論).

---

## Part 1: Deep-Dive Library Studies (All 8 Libraries)

### 1. UniTask (`Cysharp/UniTask`)

- **Primary Sources**:
  - GitHub README: https://github.com/Cysharp/UniTask (accessed `2026-12-08`)
  - English deep dive (UniTask v2): https://medium.com/@neuecc/unitask-v2-zero-allocation-async-await-for-unity-with-asynchronous-linq-1aa9c96aa7dd (accessed `2026-12-08`)
  - Japanese deep dive (UniTask v2, Cygames Engineers' Blog): https://tech.cygames.co.jp/archives/3417/ (accessed `2026-12-08`)
  - Japanese v1 launch (`neue.cc`): https://neue.cc/2018/07/12_567.html (accessed `2026-12-08`)
  - Japanese v2.2.0 & Timeout/PlayerLoop customization (`neue.cc`): https://neue.cc/2021/02/26_599.html (accessed `2026-12-08`)
  - Japanese cancellation & zero-alloc CTS patterns (`neue.cc`): https://neue.cc/2022/07/13_Cancellation.html (accessed `2026-12-08`)
  - UnityWebRequest async decorator pattern (EN/JA): https://medium.com/@neuecc/extends-unitywebrequest-via-async-decorator-pattern-advanced-techniques-of-unitask-ceff9c5ee846 and https://neue.cc/2020/08/20_594.html (accessed `2026-12-08`)

#### Why Standard `Task` and Unity Coroutines Were Not Enough
1. **Four worst-case allocations per `async Task` call**: In `tech.cygames.co.jp/archives/3417/`, neuecc decomposes the compiler-generated state machine and shows that standard `async Task<T>` incurs up to four heap allocations: (a) the `Task<T>` object itself (even on synchronous cache hits!), (b) boxing the `struct` `IAsyncStateMachine` on the first suspension, (c) `MoveNextRunner`, and (d) the cached `MoveNext` delegate. Even `.NET Standard 2.1`'s `ValueTask<T>` still allocates on async suspension without pooling.
2. **`SynchronizationContext` / `ExecutionContext` tax**: Unity's built-in `UnitySynchronizationContext` captures context on every `await` and posts back through `ScriptRunDelayedTasks` — expensive and redundant because Unity's native C++ `AsyncOperation` callbacks already resume on the main thread, and single-slot synchronization cannot express `FixedUpdate` vs `PreLateUpdate` vs `PostLateUpdate` timing (`Cysharp/UniTask` README; `tech.cygames.co.jp/archives/3417/`).
3. **ThreadPool incompatibility with Unity/WebGL**: `Task.Delay` and `CancellationTokenSource.CancelAfter` rely on threading timers / ThreadPool, which fail on single-threaded WebGL/WASM and desynchronize from Unity's `Time.timeScale` and frame loop (`Cysharp/UniTask` README; `neue.cc/2021/02/26_599.html`).
4. **Coroutine structural defects**: Unity's `IEnumerator` coroutines cannot return values, forbid `try/catch/finally` around `yield`, allocate enumerators + yield instructions + closure lambdas, cannot compose sequentially/in parallel cleanly, and **silently stop calling `MoveNext()` when a `GameObject` is destroyed without executing `finally` blocks** (`tech.cygames.co.jp/archives/3417/`).

#### Architectural Solutions
- **Value-type `UniTask<T>` + custom C# 7.0 `AsyncUniTaskMethodBuilder<T>` + aggressive pooling**: Synchronous completions return a struct with zero allocation; async suspensions rent a combined strongly-typed `IStateMachineRunnerPromise<T>` / `IUniTaskSource<T>` from `TaskPool` (no state machine boxing!) and automatically return it to the pool inside `GetResult()` (`tech.cygames.co.jp/archives/3417/`). Configurable via `TaskPool.SetMaxPoolSize` and inspectable via `TaskPool.GetCacheSizeInfo()` (`Cysharp/UniTask` README).
- **Single-consumption rule + `.Preserve()`**: Because returning the promise in `GetResult()` enables zero-alloc pooling, awaiting the same `UniTask` twice throws — matching `.NET`'s `ValueTask`/`IValueTaskSource` contract. Callers who intentionally store or multi-await opt in via `.Preserve()` or `UniTask.Lazy` (`Cysharp/UniTask` README).
- **Custom `PlayerLoop` injection (`PlayerLoopHelper`)**: Injects runners at the start and end of every Unity `PlayerLoop` phase (`Initialization`, `EarlyUpdate`, `FixedUpdate`, `PreUpdate`, `Update`, `PreLateUpdate`, `PostLateUpdate`, `TimeUpdate` — 16 `PlayerLoopTiming` points on Unity 2020.2+). Since v2.2.0, projects can trim overhead via `PlayerLoopHelper.Initialize(ref loop, InjectPlayerLoopTimings.Minimum)` and enforce banned timings at compile time using `Microsoft.CodeAnalysis.BannedApiAnalyzers` (`neue.cc/2021/02/26_599.html`; `Cysharp/UniTask` README).
- **`UniTaskVoid` and `.Forget()`**: Replaces `async void` (which runs on the standard C# task system, bypasses UniTask tracking, and swallows/crashes exceptions awkwardly) with zero-awaiter fire-and-forget `async UniTaskVoid` (usable even on `MonoBehaviour.Start()`), routing unhandled exceptions to `UniTaskScheduler.UnobservedTaskException` while silently ignoring `OperationCanceledException`. `UniTask.Action` / `UniTask.UnityAction` safely wrap event lambdas (`Cysharp/UniTask` README).
- **Zero-throw cancellation (`SuppressCancellationThrow`) & `TimeoutController`**: Catching `OperationCanceledException` has measurable overhead; `.SuppressCancellationThrow()` returns `(bool IsCanceled, T Result)` when applied directly to the source awaitable. `CancellationTokenSource.CancelAfterSlim` runs timeouts on `PlayerLoop` rather than threading timers, and `TimeoutController` reuses a `CancellationTokenSource` across successful calls for zero timeout allocation (`Cysharp/UniTask` README; `neue.cc/2021/02/26_599.html`).
- **Lifecycle binding**: `this.GetCancellationTokenOnDestroy()` pioneered GameObject-scoped cancellation tokens before Unity itself adopted `MonoBehaviour.destroyCancellationToken` and `Application.exitCancellationToken` in Unity 2022.2 (`Cysharp/UniTask` README).
- **Unity `AsyncOperation` / `UnityWebRequest` / external asset awaiters**: Uniform 3-tier extension API (`await op;`, `.WithCancellation(ct)`, `.ToUniTask(progress, timing, ct)`) plus allocation-free `Progress.Create<T>` (replacing allocating `System.Progress<T>`), separate asmdefs for `TextMeshPro`, `Addressables`, `DOTween`, and `UniTask.Linq` (`Cysharp/UniTask` README).
- **Diagnostics (`UniTaskTracker`)**: Unity Editor window (`Window -> UniTask Tracker`) showing active/leaked tasks, elapsed time, status, and optional stack traces (explicitly documented as high-overhead and for debug sessions only).
- **Honest stance on Unity 6 `Awaitable`**: The README explicitly acknowledges Unity 6's `Awaitable` (noting it was influenced by UniTask), clarifies `Awaitable` is a coroutine-level subset lacking `WhenAll`, `DelayFrame`, fine `PlayerLoopTiming`, and a Tracker window, and pragmatically recommends **`Awaitable` for zero-dependency library public APIs** and **`UniTask` for application code** (`Cysharp/UniTask` README, `#vs-awaitable`).

---

### 2. R3 (`Cysharp/R3`) — Why UniRx Was Rewritten from Scratch

- **Primary Sources**:
  - GitHub README: https://github.com/Cysharp/R3 (accessed `2026-12-08`)
  - English announcement (Medium): https://neuecc.medium.com/r3-a-new-modern-reimplementation-of-reactive-extensions-for-c-cf29abcc5826 (accessed `2026-12-08`)
  - Japanese deep dive (`neue.cc`): https://neue.cc/2024/02/27_R3.html (accessed `2026-12-08`)
  - Japanese performance & `TimeProvider` talk follow-up (`neue.cc` & SpeakerDeck): https://neue.cc/2024/05/01_R3_Presentation.html and https://speakerdeck.com/neuecc/r3nokodokarajian-rushi-jian-linqshi-zhuang-zui-shi-hua-konkarentopuroguramingushi-li (accessed `2026-12-08`)
  - Source files inspected directly: `Observable.cs`, `Result.cs`, `ObservableSubscribeExtensions.cs` at https://github.com/Cysharp/R3 (accessed `2026-12-08`)
  - Unity 7 CoreCLR issue: https://github.com/Cysharp/R3/issues/404 (accessed `2026-12-08`)
  - Japanese ecosystem migration guides recommended by neuecc: https://qiita.com/toRisouP/items/e7be5a5a43058556db8f and https://qiita.com/toRisouP/items/4344fbcba7b7e8d8ce16 (accessed `2026-12-08`)

#### Why UniRx / `dotnet/reactive` Had to Be Replaced from Scratch
In `neue.cc/2024/02/27_R3.html` and the `Cysharp/R3` README, neuecc frames Rx as three generations: **1st gen** `dotnet/reactive` (2009, C# 3.0 / .NET 3.5 — *before* `Task` and `async/await` existed!), **2nd gen** `UniRx` (Unity port), and **3rd gen** **R3** (2024, C# 12 / .NET 8). He considered keeping `IObservable<T>` compatibility, then deliberately rejected it because fixing every structural flaw required breaking the 2009 contract:

1. **Rediscovering Rx's real job — "LINQ to Events", not "LINQ to Everything"**: `async/await` definitively won single async operations; `IAsyncEnumerable<T>` and `System.Threading.Channels` (plus `System.IO.Pipelines`) won pull-based async streams and backpressure; GraphQL/gRPC/MagicOnion/Orleans won distributed queries. Trying to use Rx for single async values or distributed queries is harmful noise. Rx's true enduring domain is **in-memory push-based event processing** (UI and complex game event pipelines), akin to Kotlin Flow and Swift Combine (`neue.cc/2024/02/27_R3.html`).
2. **Splitting `OnError` ("Rx's billion-dollar mistake") into `OnErrorResume` vs `OnCompleted(Result)`**:
   - In classic Rx, `IObservable<T>` was modeled as the mathematical dual of `IEnumerable<T>`, so any exception in `Select`/`Where` triggered `OnError` and **unsubscribed the entire pipeline**. Neuecc calls this Rx's *"billion-dollar mistake"* (`neue.cc/2024/02/27_R3.html`): unlike a short-lived `foreach`, event subscriptions are long-lived, and resubscribing via `Catch`/`Retry` is notoriously bug-prone (risking infinite loops on already-completed sources).
   - R3 separates non-fatal errors from termination: `OnErrorResume(Exception)` delivers the exception **without unsubscribing**, while `OnCompleted(Result)` consolidates terminal success/failure using `readonly struct R3.Result` (`Result.Success` where `Exception == null` vs `Result.Failure(Exception)`). Converting non-stopping to stopping is trivial and zero-cost (`.OnErrorResumeAsFailure()`), whereas the reverse is impossible once a `Dispose` chain has torn down state (`Cysharp/R3` README; `neue.cc/2024/02/27_R3.html`; `src/R3/Result.cs`).
3. **`IObservable<T>`/`IObserver<T>` Interfaces -> `Observable<T>`/`Observer<T>` Abstract Classes**:
   - Interfaces cannot enforce Rx's subtle contracts (single terminal notification, auto-disposal on completion, deterministic error routing, exception safety on `SubscribeCore` failure).
   - In `src/R3/Observable.cs`, `Observable<T>.Subscribe(Observer<T>)` is a **non-virtual** template method calling `protected abstract SubscribeCore`, which (a) guarantees contract compliance, (b) makes `Observer<T>` itself the returned `IDisposable` subscription chain (eliminating wrapper `IDisposable` allocations!), (c) improves devirtualization and hides plumbing from stack traces via `[StackTraceHidden, DebuggerStepThrough]`, and (d) routes **every subscription in the process through one central point**, enabling **`ObservableTracker`** leak visualization (`Cysharp/R3` README; `neue.cc/2024/02/27_R3.html`).
   - R3 also replaces `dotnet/reactive`'s `ImmutableArray`-backed `Subject` (which allocates a new array on every subscribe/dispose — catastrophic under game-scale churn) with a custom low-alloc subscription structure (`Cysharp/R3` README).
4. **Replacing broken `IScheduler` with `.NET 8 TimeProvider` + `FrameProvider`**:
   - Neuecc demonstrates that `IScheduler` was already internally broken (`破綻しています`): `dotnet/reactive` had to bolt on `ISchedulerPeriodic`, `ISchedulerLongRunning`, and `IStopwatchProvider` to dodge per-tick recursive `Schedule()` allocations. Worse, `ImmediateScheduler` (used silently by `Merge` and `Range`) allocates `new AsyncLockScheduler()` -> `LocalScheduler` -> `SystemClock.Register` -> `lock` + `new WeakReference` + `HashSet.Add` on every schedule, solely because `IScheduler.Now` uses `DateTimeOffset` and monitors OS clock changes! (`neue.cc/2024/02/27_R3.html`; `neue.cc/2024/05/01_R3_Presentation.html`).
   - R3 deletes `IScheduler` and synchronous schedulers (`ImmediateScheduler`/`CurrentThreadScheduler`) completely, adopting `.NET 8`'s **`System.TimeProvider`** (`CreateTimer` for reusable `ITimer` + monotonic `long GetTimestamp()`, avoiding `DateTimeOffset` overhead and clock-skew bugs) plus a symmetrical **`FrameProvider`** (`GetFrameCount()` + `Register(IFrameRunnerWorkItem)`) that brings UniRx's beloved frame operators (`DelayFrame`, `EveryUpdate`, `EveryValueChanged`, `ChunkFrame`, `DebounceFrame`, etc.) to **every .NET UI/game platform** (Unity, Godot, WPF, Avalonia, MAUI, WinForms, WinUI3, Blazor, Stride, MonoGame, Uno, LogicLooper).
   - Platform providers are globally replaceable via `ObservableSystem.DefaultTimeProvider` / `DefaultFrameProvider` (in Unity, `UnityTimeProvider.Update` and `UnityFrameProvider.Update` run on `PlayerLoop`, eliminating ThreadPool and boilerplate `ObserveOnMainThread`!), and unit testing uses standard `FakeTimeProvider` + `FakeFrameProvider` + `ToLiveList()` (`Cysharp/R3` README).
5. **Closure-free `TState` overloads (`Subscribe(state, static (x, s) => ...)`)**:
   - `ObservableSubscribeExtensions`, `Select`, `Where`, `Do`, `SubscribeAwait`, `Create`, `Append`, and `Prepend` provide explicit `TState` overloads so callers can pass `this` or a value tuple as `state` with C# 9 `static` lambdas, completely avoiding closure display-class allocations (`src/R3/ObservableSubscribeExtensions.cs`; `Cysharp/R3` README).
6. **First-class `async/await` & completion everywhere**:
   - Single-value operators (`FirstAsync`, `LastAsync`, `CountAsync`, etc.) return `Task<T>`; `AsyncSubject` is deleted in favor of `TaskCompletionSource<T>`.
   - `SelectAwait`, `WhereAwait`, and `SubscribeAwait` accept `Func<T, CancellationToken, ValueTask<...>>` with 6 explicit concurrency strategies (`AwaitOperation`: `Sequential`, `Drop`, `Switch`, `Parallel`, `SequentialParallel`, `ThrottleFirstLast`), plus async overloads for `Debounce`, `ThrottleFirst/Last`, `Chunk`, `SkipUntil`, `TakeUntil`.
   - *"Every Observable can complete"*: factories (`FromEvent`, `Timer`, `EveryUpdate`, etc.) accept `CancellationToken` to emit `OnCompleted`, and `Subject.Dispose()` emits `OnCompleted` by default to prevent leaks from both upstream and downstream (`neue.cc/2024/02/27_R3.html`).
7. **Unity Integration & NuGet Split**:
   - Distributed as **`R3` on NuGet** (via `NuGetForUnity`) + thin UPM **`R3.Unity`** (`?path=src/R3.Unity/Assets/R3.Unity`). Includes `Window -> Observable Tracker`, `SerializableReactiveProperty<T>` (Inspector-editable reactive properties), `UnityTimeProvider` (`Scaled` / `IgnoreTimeScale` / `Realtime`), `R3.Triggers`, and `AddTo(this)` using `ObservableDestroyTrigger` (solving Unity's edge case where never-activated GameObjects don't cancel `destroyCancellationToken`), plus `Disposable.CreateBuilder()` + `.RegisterTo(destroyCancellationToken)` (`Cysharp/R3` README).

---

### 3. MessagePipe (`Cysharp/MessagePipe`)

- **Primary Sources**:
  - GitHub README: https://github.com/Cysharp/MessagePipe (accessed `2026-12-08`)
  - Runtime `.asmdef` verified directly: https://raw.githubusercontent.com/Cysharp/MessagePipe/master/src/MessagePipe.Unity/Assets/Plugins/MessagePipe/Runtime/MessagePipe.asmdef (accessed `2026-12-08`)
  - `neue.cc` 2021 year review: https://neue.cc/2021/12/31.html (accessed `2026-12-08`)

#### Architecture & Design Philosophy
- **Zero-alloc pub/sub & mediator faster than C# `event`**: Built to replace `UnityEvent`, raw C# `event`, Prism `EventAggregator` (**78x faster**), MediatR, and Zenject `SignalBus`, with **zero allocation per `Publish`** (`Cysharp/MessagePipe` README).
- **DI-first design**: Consumers inject `IPublisher<T>` or `ISubscriber<T>` (or keyed `IPublisher<TKey, TMessage>` / `ISubscriber<TKey, TMessage>`, buffered `IBuffered*`, explicit `ISingleton*`/`IScoped*`, or mediator `IRequestHandler<TReq, TRes>` / `IRequestAllHandler`) just like `ILogger<T>`. Scoped brokers automatically unsubscribe all subscribers when their DI scope disposes. For per-instance events outside global topics, `EventFactory.CreateEvent<T>()` returns a deconstructible `(IDisposablePublisher<T>, ISubscriber<T>)` pair ("better event") (`Cysharp/MessagePipe` README).
- **Deliberately omits `OnCompleted` and weak references**: Unlike Rx's `Subject`, MessagePipe provides only `Publish` (equivalent to RxSwift's `Relay`) because ambiguous `OnCompleted` semantics across multi-event subscribers cause confusion. It explicitly rejects WPF-style weak-reference event subscriptions as an *"anti-pattern"* — instead mandating explicit `IDisposable` management (`DisposableBag.Create` optimized for 1–7 items without arrays, `DisposableBag.CreateBuilder()`), enforced at compile time by **`MessagePipe.Analyzer`** (which errors on ignored `Subscribe` return values) (`Cysharp/MessagePipe` README).
- **Composable middleware filters**: `MessageHandlerFilter<T>`, `AsyncMessageHandlerFilter<T>`, and `RequestHandlerFilter<TReq, TRes>` can be attached globally, via attributes on handlers, or per-subscription (with deterministic `Order` and per-subscription state — enabling `ChangedValueFilter`, `PredicateFilter`, `LockFilter`, `IgnoreErrorFilter`, `LoggingFilter`, `DispatcherFilter`).
- **Async & distributed separation**: `IAsyncPublisher<T>` / `IAsyncSubscriber<T>` / `IAsyncMessageHandler<T>` support fire-and-forget `Publish` or awaitable `PublishAsync` with `AsyncPublishStrategy.Parallel` / `Sequential`. Networked/IPC messaging (`MessagePipe.Redis`, `MessagePipe.Interprocess`) deliberately uses **distinct interfaces** (`IDistributedPublisher` / `IDistributedSubscriber` / `IRemoteRequestHandler`) because *"processing over the network is fundamentally different, you need to use a different interface to avoid confusion"* (`Cysharp/MessagePipe` README).
- **Unity integration (`noEngineReferences`, UniTask, Diagnostics)**:
  - `MessagePipe.asmdef` sets **`"noEngineReferences": true`** — keeping the core runtime free of `UnityEngine` dependencies — and uses `versionDefines` (`jp.hadashikick.vcontainer >= 1.14.0` -> `MESSAGEPIPE_OPENGENERICS_SUPPORT`) to enable automatic open-generic broker resolution on Unity 2022.1+ while keeping explicit `RegisterMessageBroker<T>` for older IL2CPP builds (`MessagePipe.asmdef`; `Cysharp/MessagePipe` README).
  - Replaces `.NET`'s `ValueTask` with **`UniTask`** in Unity, supports VContainer, Zenject, and a zero-dependency `BuiltinContainerBuilder`, and ships **`MessagePipeDiagnosticsInfo`** + Unity Editor **`Window -> MessagePipe Diagnostics`** (with opt-in `EnableCaptureStackTrace` grouped by caller to pinpoint subscription leaks).

---

### 4. VContainer (`hadashiA/VContainer`)

- **Primary Sources**:
  - GitHub README: https://github.com/hadashiA/VContainer (accessed `2026-12-08`)
  - Official Docs: https://vcontainer.hadashikick.jp/comparing/comparing-to-zenject , https://vcontainer.hadashikick.jp/optimization/source-generator , https://vcontainer.hadashikick.jp/integrations/entrypoint , https://vcontainer.hadashikick.jp/diagnostics/diagnostics-window (accessed `2026-12-08`)
  - hadashiA's Japanese design & optimization essays:
    - Release manifesto (`v0.0.1`): https://hadashia.hatenablog.com/entry/2020/07/02/185200 (accessed `2026-12-08`)
    - Why VContainer is the fastest DI container for Unity: https://hadashia.hatenablog.com/entry/2020/08/17/024922 (accessed `2026-12-08`)
    - Why enterprise patterns don't translate blindly to games: https://hadashia.hatenablog.com/entry/2020/12/22/162525 (accessed `2026-12-08`)

#### Cysharp Lineage & Why Zenject/Extenject Was Replaced
VContainer shares DNA directly with Cysharp: hadashiA explicitly credits neuecc's `MicroResolver` and borrows its lock-free read-only **`FixedTypeKeyHashtable`** (`hadashia.hatenablog.com/entry/2020/07/02/185200`, `.../2020/08/17/024922`) — and later co-designed ZLogger v2 with neuecc (`neue.cc/2023/12/19_zlogger2.html`).

- **5–10x faster Resolve (20–50x with CodeGen/SourceGenerator), zero GC alloc, ~1/9th IL2CPP code size**:
  - **Immutable container**: Once built, no registrations can be added (only child scopes created). This eliminates locks, allows array-backed structures (`FixedTypeKeyHashtable`), enables off-main-thread async container building, and forbids container misuse (`hadashia.hatenablog.com/entry/2020/07/02/185200`, `.../2020/08/17/024922`).
  - **"Pay slowness upfront" (`遅さを前払いする`)**: Reflection inspection and validation happen exclusively during container build, never during steady-state `Resolve`, where GC allocation is **zero** (excluding newly instantiated user objects). Internal types are `sealed` to maximize static `.call` dispatch over `.callvirt` in IL2CPP (`hadashia.hatenablog.com/entry/2020/08/17/024922`).
  - **Zero runtime reflection via Roslyn Source Generator**: VContainer originally used `Mono.Cecil` `ILPostProcessor` (v0.9.0) to generate direct `new ClassA(resolver.Resolve<Service1>(), ...)` injectors without Zenject's `object[]` reflection-baking wrapper; in **v1.13.0** it migrated to **Roslyn Source Generator** (`VContainer.SourceGenerator.dll` labeled `RoslynAnalyzer`) because generated C# is far more debuggable and maintainable than IL weaving, and automatically annotates targets with `[Preserve]` against IL2CPP stripping (`vcontainer.hadashikick.jp/optimization/source-generator`).
- **Deliberate small scope & refusal of Zenject magic**:
  - hadashiA writes: *"The reason VContainer has only minimal features is quite intentional — it is an argument that using DI properly actually works better with fewer features"* (`hadashia.hatenablog.com/entry/2020/07/02/185200`).
  - Refuses Zenject's expensive scene-wide reflection scanning of all `GameObject`s on startup, `Signal` (use `MessagePipe` or `VitalRouter`), `MemoryPool`, `SceneLoader`, `FromComponentInNewPrefabResource`, `NonLazy` (use `IInitializable`/`IStartable` instead of constructor side effects), and deep opaque fluent-API chains (VContainer picks the valid contract at `builder.Register*` — e.g., `RegisterInstance` cannot even accept `Lifetime.Transient`).
  - Encourages **injecting `MonoBehaviour` views *into* pure C# entry points**, rather than treating `MonoBehaviour`s as heavily auto-injected data containers (`comparing-to-zenject.mdx`).
- **Unity Integration**:
  - **`LifetimeScope`**: Single `MonoBehaviour` component replacing Zenject's `SceneContext`/`ProjectContext`/`MonoInstaller` split, plus flexible code-first child creation (`CreateChild`, `CreateChildFromPrefab`) and async additive scene parenting (`using (LifetimeScope.EnqueueParent(currentScope)) await SceneManager.LoadSceneAsync(...)`) without hijacking the app's scene loader.
  - **Pure C# Entry Points on `PlayerLoopSystem`**: `IInitializable`, `IPostInitializable`, `IStartable`, `IAsyncStartable` (UniTask or Unity `Awaitable`), `IPostStartable`, `ITickable`, `IFixedTickable`, `ILateTickable`, and `IDisposable` run on VContainer's own `PlayerLoopSystem`, cleanly decoupling domain logic from `MonoBehaviour` (`vcontainer.hadashikick.jp/integrations/entrypoint`).
  - **`VContainerDiagnosticsWindow`**: `Window -> VContainer Diagnostics` (opt-in via `VContainerSettings` with explicit performance/GC warning) renders the live dependency tree, clickable registration file/line links, and live instance field values (`vcontainer.hadashikick.jp/diagnostics/diagnostics-window`).

---

### 5. MemoryPack (`Cysharp/MemoryPack`)

- **Primary Sources**:
  - GitHub README: https://github.com/Cysharp/MemoryPack (accessed `2026-12-08`)
  - English deep dive (Medium): https://medium.com/@neuecc/how-to-make-the-fastest-net-serializer-with-net-7-c-11-case-of-memorypack-ad28c0366516 (accessed `2026-12-08`)
  - Japanese deep dive (`neue.cc`): https://neue.cc/2022/11/04_memorypack.html (accessed `2026-12-08`)
  - Context on MessagePack v3 & v4 (`neue.cc`): https://neue.cc/2024/12/06_MessagePack_v3.html and https://neue.cc/2026/10/23_csharpkaigi_msgpack_v4preview.html (accessed `2026-12-08`)

#### Why MessagePack-CSharp Was Not Enough
Having built `ZeroFormatter`, `Utf8Json`, and `MessagePack for C#`, neuecc identified a hard ceiling imposed by the **wire specification itself** (`neue.cc/2022/11/04_memorypack.html`):
- Standard binary formats (MessagePack, Protobuf, CBOR) use VarInt encoding and per-element type tags (e.g., every `float` in MessagePack is 5 bytes `[0xca, f0, f1, f2, f3]`). Serializing `Vector3[10000]` requires **30,000** capacity checks, tag writes, and offset updates. Even though `MessagePack-CSharp` had an optional `UnsafeBlitResolver`, almost nobody enabled a non-default extension that broke cross-language compatibility.
- **Zero-encoding C#-native layout**: MemoryPack copies raw C# memory layout directly (`MemoryMarshal.AsBytes` / `Unsafe.CopyBlockUnaligned`), turning `Vector3[10000]` into **one capacity check and one bulk `memcpy`** — achieving **2–5x** speedup over binary serializers on standard objects, **50–200x** on unmanaged struct arrays, and **3–10x** over Unity's `JsonUtility` (`Cysharp/MemoryPack` README; `neue.cc/2022/11/04_memorypack.html`).
- **String decoding optimization**: Stores *both* UTF-8 byte length and UTF-16 char length in the header so deserialization allocates the exact `string` once via `string.Create` + `Utf8.ToUtf16`, eliminating the double-scan inside `Encoding.UTF8.GetString` (`neue.cc/2022/11/04_memorypack.html`).

#### Modern C# / AOT Engineering & Honest Scope Limits
- **Incremental Roslyn Source Generator (`[MemoryPackable] partial`)**: Zero runtime `IL.Emit`, making it natively compatible with **Unity IL2CPP and .NET NativeAOT** without an external CLI generator (`mpc.exe`). Emits 35+ compile-time diagnostics (`MEMPACK001`–`MEMPACK043`) and `<remarks>` XML docs showing serialized members in IntelliSense (`Cysharp/MemoryPack` README).
- **`ref struct` + `IBufferWriter<byte>` + C# 11 `static abstract`**: `MemoryPackWriter<TBufferWriter>` uses C# 11 `ref` fields to inline `Span<byte>` and accept mutable struct `IBufferWriter<byte>` safely; `IMemoryPackable<T>` uses `static abstract` members on .NET 7+ to avoid virtual calls; `ListFormatter<T>` uses `CollectionsMarshal.AsSpan`; `Deserialize(ref T? value)` overwrites existing instances to achieve zero-alloc deserialization (`neue.cc/2022/11/04_memorypack.html`).
- **Refuses dynamic/schema-less/untrusted-network bloat**: Format is strictly C#-schema-driven (not self-describing), little-endian only, no untyped dynamic blobs. Crucially, the MemoryPack README now carries a prominent **`[!IMPORTANT]` security advisory**: MemoryPack is for **trusted data only** (not public endpoints or user-supplied files); for untrusted or cross-boundary data, Cysharp directs users to **MessagePack for C# v4** (*"Performant by default, Secure by default, Schema-resilient by default"*) and is actively removing cross-boundary features like the TypeScript generator (`Cysharp/MemoryPack` README; `neue.cc/2026/10/23_csharpkaigi_msgpack_v4preview.html`).
- **Runtime-layout honesty & Unity split**: Documents `LayoutKind.Auto` incompatibilities between .NET 9, .NET 10, and Unity (`DateTimeOffset`, `ValueTuple`), providing `Net10DateTimeOffset`, `UnityDateTimeOffset`, `SafeNullable<T>` (no uninitialized padding bytes), and diagnostic `MEMPACK043`. Distributed via `MemoryPack` on NuGet (`NuGetForUnity`) + thin UPM `MemoryPack.Unity` + `MemoryPack.UnityShims` (`Cysharp/MemoryPack` README).

---

### 6. ZLogger (`Cysharp/ZLogger`)

- **Primary Sources**:
  - GitHub README: https://github.com/Cysharp/ZLogger (accessed `2026-12-08`)
  - English v2 architecture (Medium): https://neuecc.medium.com/zlogger-v2-architecture-leveraging-net-8-to-maximize-performance-2d9733b43789 (accessed `2026-12-08`)
  - Japanese v2 deep dive + Unity C# 10/11 + NuGetForUnity (`neue.cc`): https://neue.cc/2023/12/19_zlogger2.html (accessed `2026-12-08`)
  - Japanese v1 launch (Cygames Engineers' Blog): https://tech.cygames.co.jp/archives/3401/ (accessed `2026-12-08`)

#### Architecture & Design Philosophy
- **Builds directly on `Microsoft.Extensions.Logging.ILogger`** (never invents yet another logger interface): Most loggers (Serilog, NLog) own a separate logging pipeline and attach to `Microsoft.Extensions.Logging` through a bridge, incurring double-framework overhead (and, as neuecc verified in source code, high-overhead bridge code in Serilog). ZLogger implements `ILoggerProvider` directly, inheriting standard log levels, category filtering, `BeginScope`, configuration binding, and Generic Host shutdown flushing with zero bridge tax (`Cysharp/ZLogger` README; `tech.cygames.co.jp/archives/3401/`; `neue.cc/2023/12/19_zlogger2.html`).
- **C# 10 `[InterpolatedStringHandler]` + `Utf8StringInterpolation` + `MagicalBox`**:
  - Calling `logger.ZLogInformation($"Hello, {name} ({age})")` compiles to an `if (logger.IsEnabled(...))` guard followed by `AppendLiteral` / generic `AppendFormatted<T>` calls — **zero argument evaluation when disabled**, zero runtime format-string parsing, and zero value-type boxing.
  - To retain typed parameters for JSON structured logging without `List<object>` boxing, ZLogger v2 stores unmanaged values into a pooled `byte[]` via `Unsafe.WriteUnaligned` (**`MagicalBox`**), writes text directly as UTF-8 via `Utf8StringInterpolation`, and writes JSON straight to `System.Text.Json.Utf8JsonWriter` (`neue.cc/2023/12/19_zlogger2.html`).
  - Uses `[CallerArgumentExpression]` for automatic JSON property names, plus custom format extensions (`{expr:@alias:yyyy-MM-dd}`, `{user:json}`, `{level:short}` emitting `"DBG"u8` literals) and `.NET 8` `XxHash3` over Non-GC Heap interned string addresses for ultra-fast literal cache lookup (`neue.cc/2023/12/19_zlogger2.html`).
- **`[ZLoggerMessage]` Source Generator**: Even Microsoft's own `[LoggerMessage]` generator boxes value types into `KeyValuePair<string, object?>` for structured logging! `[ZLoggerMessage]` generates a `readonly struct : IZLoggerFormattable` with pre-encoded `JsonEncodedText` keys and `"..."u8` literals writing directly to `IBufferWriter<byte>` and `Utf8JsonWriter` (with `JsonSerializerContext` support for NativeAOT) (`neue.cc/2023/12/19_zlogger2.html`; `Cysharp/ZLogger` README).
- **Fastest by default + `BannedApiAnalyzers`**: Uses async buffered `System.Threading.Channels` by default (preventing flush-every-line stalls on cloud/Docker storage while auto-flushing on DI/app exit) and documents `Microsoft.CodeAnalysis.BannedApiAnalyzers` rules to forbid accidental calls to allocating `LoggerExtensions.Log*` or `System.Console` (`Cysharp/ZLogger` README).
- **Unity `Debug.Log` bridge & hybrid NuGet distribution**: Replaces Unity's weak `Debug.Log` (which lacks log levels, categories, structured JSON, and file providers) via `AddZLoggerUnityDebug()`. Pioneered Cysharp's hybrid distribution: `ZLogger` core from NuGet (`NuGetForUnity`) + thin UPM `ZLogger.Unity`, unlocking C# 10/11 in Unity 2022.2 / 2022.3.12f1+ via `csc.rsp` (`-langVersion:10` / `preview`) and `Cysharp/CsprojModifier` (`neue.cc/2023/12/19_zlogger2.html`; `Cysharp/ZLogger` README).

---

### 7. ObservableCollections (`Cysharp/ObservableCollections`)

- **Primary Sources**:
  - GitHub README: https://github.com/Cysharp/ObservableCollections (accessed `2026-12-08`)
  - R3 integration section: https://github.com/Cysharp/R3#observablecollections (accessed `2026-12-08`)

#### Why BCL `ObservableCollection<T>` Fails
As stated directly in the `Cysharp/ObservableCollections` README:
1. **Non-generic boxing on every mutation**: `INotifyCollectionChanged`, `NotifyCollectionChangedEventHandler`, and `NotifyCollectionChangedEventArgs` are non-generic — every value type is boxed and heap-allocated on every change.
2. **Array/`IList` allocation for single items**: `NotifyCollectionChangedEventArgs` wraps even a single added/removed item in an `IList`.
3. **No batch/range semantics**: Adding `N` items fires `N` individual notifications instead of one range notification.
4. **No thread safety, no `Sort`/`Reverse` notification, and no synchronized Model->View projection**.

#### Cysharp Design
- **Generic `readonly ref struct` + `ReadOnlySpan<T>` event protocol**:
  `public delegate void NotifyCollectionChangedEventHandler<T>(in NotifyCollectionChangedEventArgs<T> e);` passes a `readonly ref struct` by `in` reference containing `IsSingleItem`, `NewItem`/`OldItem`, `ReadOnlySpan<T> NewItems`/`OldItems` (zero-alloc batch ranges!), and `SortOperation<T>` (`IsClear`, `IsReverse`, `IsSort`, `Comparer`) (`Cysharp/ObservableCollections` README).
- **Rich data structure family**: `ObservableList<T>`, `ObservableDictionary<TKey, TValue>`, `ObservableHashSet<T>`, `ObservableQueue<T>`, `ObservableStack<T>`, `ObservableRingBuffer<T>`, and `ObservableFixedSizeRingBuffer<T>` (ideal for bounded rolling logs/feeds).
- **`ISynchronizedView<T, TView>` (and `IWritableSynchronizedView`)**: Separates Model from View/ViewModel. `collection.CreateView(transform)` invokes `transform` **exactly once per added item** — ideal for Unity prefab instantiation (`collection.CreateView(x => Instantiate(prefab))`) — and keeps the view automatically synced across `AddRange`, `Remove`, `Move`, `Sort`, `Reverse`, and dynamic `AttachFilter`/`ResetFilter` (`Cysharp/ObservableCollections` README).
- **Opt-in XAML bridge**: Core collections intentionally do *not* implement slow `INotifyCollectionChanged`; XAML/WPF/Avalonia users opt in via `.ToNotifyCollectionChanged(ICollectionEventDispatcher)` (or `.ToNotifyCollectionChangedSlim()`), explicitly documenting WPF's range-operation caveats (`Cysharp/ObservableCollections` README).
- **R3 integration & Unity distribution**: `ObservableCollections.R3` exposes `ObserveAdd`, `ObserveRemove`, `ObserveReplace`, `ObserveMove`, `ObserveReset`, `ObserveClear`, `ObserveSort`, `ObserveReverse`, and `ObserveCountChanged` — cleanly replacing UniRx's deprecated `ReactiveCollection`/`ReactiveDictionary`. Installed in Unity directly via `NuGetForUnity` (no Unity-specific adapter even needed!).

---

### 8. Utf8StringInterpolation (`Cysharp/Utf8StringInterpolation`) & ZString (`Cysharp/ZString`)

- **Primary Sources**:
  - GitHub README (`Utf8StringInterpolation`): https://github.com/Cysharp/Utf8StringInterpolation (accessed `2026-12-08`)
  - Japanese announcement (`neue.cc`): https://neue.cc/2023/10/13_Utf8StringInterpolation.html (accessed `2026-12-08`)
  - GitHub README (`ZString`): https://github.com/Cysharp/ZString (accessed `2026-12-08`)
  - English/Japanese `ZString` launch posts: https://medium.com/@neuecc/zstring-zero-allocation-stringbuilder-for-net-core-and-unity-f3163c88c887 and https://tech.cygames.co.jp/archives/3383/ (accessed `2026-12-08`)
  - Retrospective deprecating `ZString` (`neue.cc`): https://neue.cc/2024/11/19_cysharp_oss.html (accessed `2026-12-08`)

#### Evolution from ZString -> Utf8StringInterpolation
- **Why `ZString` existed (2020, pre-C# 10)**: Standard `string.Format("x:{0}", x)` boxed value types; `"x:" + x + " y:" + y` allocated per-value `.ToString()` strings plus a `params` array. `ZString` eliminated intermediate allocations using mutable `struct` builders (`Utf16ValueStringBuilder`, `Utf8ValueStringBuilder`) backed by `ArrayPool`/`ThreadStatic` buffers, 16 generic overloads (`T1..T16`), and Unity TextMeshPro `tmp.SetTextFormat(...)` writing straight to TMP's `char[]` buffer (`Cysharp/ZString` README).
- **Why `ZString` became half-obsolete**: C# 10's *Improved Interpolated Strings* (`DefaultInterpolatedStringHandler`) baked compile-time format decomposition and boxing-free generic formatting directly into the C# compiler and .NET 6+ runtime for UTF-16 `string` (`neue.cc/2023/10/13_Utf8StringInterpolation.html`; `neue.cc/2024/11/19_cysharp_oss.html`). *(Nuance: Unity's `.NET Standard 2.1` runtime still lacks `DefaultInterpolatedStringHandler`, so standard `$""` in Unity still falls back to `string.Format` unless routed through a custom handler like ZLogger or Utf8StringInterpolation — `neue.cc/2023/12/19_zlogger2.html`.)*
- **Utf8StringInterpolation's two architectural leaps**:
  1. **Custom `[InterpolatedStringHandler]` for direct UTF-8**: `Utf8String.Format(bufferWriter, $"Today is {DateTime.Now:yyyy-MM-dd}")` compiles directly into `AppendLiteral` / `AppendFormatted<T>` calls on a `ref struct Utf8StringWriter<TBufferWriter>`, bypassing UTF-16 `string` creation and `Encoding.UTF8.GetBytes` completely. On .NET 8+, it dispatches to **`IUtf8SpanFormattable.TryFormat`**, finally supporting standard format specifiers (`.###`, `yyyy-MM-dd`) that `ZString`'s `Utf8Formatter` + `StandardFormat` painfully lacked; on `.NET Standard 2.0/2.1`/`.NET 6`, it falls back to `Utf8Formatter` plus custom `DateTime`/`DateTimeOffset`/`TimeSpan` formatters (`neue.cc/2023/10/13_Utf8StringInterpolation.html`; `Cysharp/Utf8StringInterpolation` README).
  2. **Builder -> Writer (`IBufferWriter<byte>`)**: Neuecc admits `ZString` was *"too pulled toward `StringBuilder`"* owning its own internal buffer; modern .NET I/O centers on `IBufferWriter<byte>` (`PipeWriter`, `ArrayBufferWriter<byte>`), so `Utf8StringWriter` writes directly into the caller's buffer and advances on `Flush()`/`Dispose()` — with a pooled `Utf8StringBuffer` convenience overload (`using var buffer = Utf8String.CreateWriter(out var writer)`) when callers simply want a `ReadOnlySpan<byte>` or `byte[]` (`neue.cc/2023/10/13_Utf8StringInterpolation.html`).

---

## Part 2: Synthesized Cysharp Design Principles

### 1. API Shape & Naming

| Principle | Concrete Evidence Across Cysharp + VContainer |
|---|---|
| **Adopt .NET/BCL vocabulary & abstractions first** | `UniTask` mirrors `Task`/`ValueTask`/`IValueTaskSource`/`CancellationToken`/`IProgress<T>`; `R3` adopts `System.TimeProvider` and aligns operator names with `System.Linq.Enumerable` (`Chunk`, `Prepend`, `DistinctBy`, `Index`); `ZLogger` builds directly on `Microsoft.Extensions.Logging.ILogger`; `MemoryPack` & `Utf8StringInterpolation` center on `IBufferWriter<byte>`, `ReadOnlySpan<byte>`, `IUtf8SpanFormattable`. |
| **Zero aliases — one canonical name per concept** | In `neue.cc/2024/02/27_R3.html`, neuecc explicitly rejects aliases (`Sample` vs `ThrottleLast`, `Map` vs `Select`): *"Aliases must be strictly avoided. Mapping `Select` to `Map` or `Where` to `Filter` is peak foolishness"* (`エイリアスは絶対にやめるべき。SelectをMap、WhereをFilterにマッピングするみたいなエイリアスは愚かの極みです`). |
| **Small, transparent core vocabulary** | `VContainer` picks valid options in the initial `builder.Register*` call instead of deep fluent builder chains (`hadashia.hatenablog.com/entry/2020/07/02/185200`); `MessagePipe` revolves around `IPublisher<T>`/`ISubscriber<T>` + `Filter`; `R3.Result` is a single-field `readonly struct` (`Exception?`). |
| **Different semantics demand distinct names/interfaces** | `UniTask` renamed `UniTask.WithCancellation` to `AttachExternalCancellation` to distinguish external-ignore cancellation from internal abort (`neue.cc/2021/02/26_599.html`); `MessagePipe` separates `IAsyncPublisher` (in-memory) from `IDistributedPublisher` (network/IPC); `R3` renamed `OnError` to `OnErrorResume` so users never confuse non-stopping errors with classic Rx termination. |
| **Closure-free `TState` overloads as a first-class pattern** | `R3` supplies `(TState state, Action<T, TState> ...)` across `Subscribe`, `Select`, `Where`, `Do`, `SubscribeAwait`, `Create`, `Append`, `Prepend`; `MemoryPack` uses `string.Create(len, state, static ...)`; `UniTask` recommends `static async UniTask Core(self, ...)` and implementing `IProgress<T>` on `this`. |
| **Low-level complexity hidden beneath clean surface ergonomics** | `UniTask` hides pooled `IUniTaskSource` state-machine runners behind `async UniTask<T>`; `ZLogger` hides `MagicalBox` + `XxHash3` + `Utf8StringWriter` behind `logger.ZLogInformation($"...")`; `ObservableCollections` hides `readonly ref struct` + `ReadOnlySpan<T>` behind `CreateView`. |
| **Explicit-by-default + Roslyn Analyzers to remove pain** | `MessagePack-CSharp` insists on explicit `[Key(n)]` rather than brittle implicit ordering, pairing it with an Analyzer + Code Fix (`neue.cc/2024/12/06_MessagePack_v3.html`); `MessagePipe` mandates explicit `IDisposable` handling + `MessagePipe.Analyzer`; `UniTask` and `ZLogger` ship `BannedApiAnalyzers` recipes to turn footguns into compile errors. |
| **Minimal, flat namespaces** | `using R3;`, `using MessagePipe;`, `using MemoryPack;`, `using ZLogger;`, `using VContainer;`, `using ObservableCollections;`, `using Utf8StringInterpolation;`, `using Cysharp.Threading.Tasks;` — one primary `using` unlocks the core API. |

### 2. What They Refuse to Support (Deliberate Anti-Features)

| Library | Deliberately Refused Feature | Why Refused |
|---|---|---|
| **UniTask** | Multiple awaits on a `UniTask` by default; `SynchronizationContext`/`ExecutionContext` capture (`AsyncLocal`); thread-timer `CancelAfter` | Blocking double-await enables zero-alloc promise pooling (opt in via `.Preserve()`); cutting `SynchronizationContext` eliminates per-await capture overhead and matches Unity's PlayerLoop (`tech.cygames.co.jp/archives/3417/`). |
| **R3** | `IObservable<T>` as core interface; `OnError` auto-unsubscribe; `IScheduler` & synchronous schedulers (`ImmediateScheduler`/`CurrentThreadScheduler`); single-value Observables & `AsyncSubject`; C# query syntax; operator aliases; backpressure/distributed Rx (`Reactive Streams`, `IQbservable`); bundled `ReactiveCollection`/`MessageBroker`/`Logger` | Every omitted piece was a proven source of leaks, catastrophic allocations, conceptual noise in the `async/await` era, or duplicated scope already solved better by `UniTask`, `ObservableCollections`, `MessagePipe`, and `ZLogger` (`Cysharp/R3` README; `neue.cc/2024/02/27_R3.html`). |
| **MessagePipe** | `OnCompleted` on brokers; weak-reference subscriptions; runtime open-generic reflection on older IL2CPP; conflating in-memory and networked interfaces | `OnCompleted` creates ambiguous multi-topic lifecycles; weak references hide leaks ("anti-pattern"); explicit disposal + Roslyn Analyzer makes leaks compile errors (`Cysharp/MessagePipe` README). |
| **VContainer** | Scene-wide GameObject reflection scan; `NonLazy`; `Signal`; `MemoryPool`; custom `SceneLoader`; `FromComponentInNewPrefabResource`; mutable post-build container | DI is a technique, not an application framework; fewer features prevent container abuse, keep IL2CPP size at 1/9th of Zenject, and guarantee thread-safe immutability (`hadashia.hatenablog.com/entry/2020/07/02/185200`; `comparing-to-zenject.mdx`). |
| **MemoryPack** | Self-describing wire tags / VarInt; runtime `IL.Emit` dynamic codegen; big-endian wire support; untrusted public-network inputs (explicitly redirected to MessagePack v4) | Refusing cross-language/self-describing wire encoding unlocks 50–200x memcpy speed; refusing untrusted endpoints preserves security honesty (`Cysharp/MemoryPack` README; `neue.cc/2022/11/04_memorypack.html`). |
| **ZLogger** | Inventing a proprietary `IZLogger` interface; per-write synchronous file flushing as default | Direct `Microsoft.Extensions.Logging.ILogger` implementation eliminates bridge overhead and integrates natively with Generic Host/ASP.NET/OpenTelemetry; async-buffered default prevents hidden cloud I/O cliffs (`neue.cc/2023/12/19_zlogger2.html`). |
| **ObservableCollections** | Putting `INotifyCollectionChanged` on core collections; supporting `dotnet/reactive` | Non-generic `INotifyCollectionChanged` forces boxing/allocations; XAML binding is strictly an opt-in view adapter (`ToNotifyCollectionChanged()`) (`Cysharp/ObservableCollections` README). |
| **MessagePack v4** | Benchmark-hack `lastEntry` single-type converter cache | Cheats synthetic single-type microbenchmarks while adding branch mispredictions in real multi-type apps (`neue.cc/2026/10/23_csharpkaigi_msgpack_v4preview.html`). |

### 3. How They Integrate with Unity

1. **PlayerLoop as the universal heartbeat**: `UniTask` (`PlayerLoopHelper`, 16 timings, trimmable via `InjectPlayerLoopTimings`), `R3` (`UnityTimeProvider` scaled/unscaled/realtime + `UnityFrameProvider` across all 8 phases via `[RuntimeInitializeOnLoadMethod(AfterAssembliesLoaded)]`), and `VContainer` (custom `PlayerLoopSystem` driving `IStartable`/`ITickable`/`IFixedTickable`/`ILateTickable`) all replace `MonoBehaviour` coroutine/update overhead with pure-C# PlayerLoop runners — making them WebGL/WASM-safe (zero threads by default) and deterministic.
2. **Inspector & Serialization bridges without polluting core types**: Core `R3.ReactiveProperty<T>` stays pure .NET; Unity gets `SerializableReactiveProperty<T>` with custom Inspector property drawers. Core `VContainer` container stays engine-free; Unity gets `LifetimeScope` and `VContainerSettings` (`ScriptableObject` preloaded asset).
3. **Opt-in Editor Diagnostics / Tracker Windows**: A hallmark Cysharp + VContainer pattern — **all four stateful runtime libraries ship a dedicated Unity Editor leak/graph inspector**:
   - `Window -> UniTask Tracker` (`UniTaskTracker`)
   - `Window -> Observable Tracker` (`ObservableTracker`)
   - `Window -> MessagePipe Diagnostics` (`MessagePipeDiagnosticsInfo`)
   - `Window -> VContainer Diagnostics` (`DiagnosticsContext`)
   Crucially, **tracking and stack-trace capture are OFF by default** in every library, with explicit documentation warning developers to turn them on only during leak-hunting sessions because stack-trace capture incurs heavy allocations/CPU cost.
4. **Defensive Unity lifecycle binding**: `GetCancellationTokenOnDestroy()` -> Unity 2022.2+ `destroyCancellationToken` & `Application.exitCancellationToken`; `AddTo(this)` in R3 even handles Unity's subtle trap where **never-activated GameObjects never invoke `OnDestroy` or cancel `destroyCancellationToken`**, via `ObservableDestroyTrigger` (`Cysharp/R3` README).
5. **AOT / IL2CPP / Code-Size / Assembly Hygiene**:
   - Zero `System.Reflection.Emit` in hot paths -> **Roslyn Source Generators** (`MemoryPack`, `VContainer`, `ZLogger`, `MessagePack v3`).
   - `sealed` internal classes and minimal `.callvirt` to minimize IL2CPP C++ bloat (`VContainer`: 1/9th of Zenject; `R3`: non-virtual base entry + sealed operators).
   - `[Preserve]` emitted by Source Generators to prevent IL2CPP managed code stripping (`VContainer`).
   - `"noEngineReferences": true` in pure-C# `.asmdef` files (`MessagePipe.asmdef`) and modular optional asmdefs (`UniTask.Linq`, `UniTask.Addressables`, `UniTask.DOTween`, `UniTask.TextMeshPro`) via UPM `versionDefines` to avoid pulling unused code into builds.

### 4. How They Present Performance

1. **Tooling discipline — BenchmarkDotNet + Unity IL2CPP, never ad-hoc `Stopwatch`**:
   - Neuecc states bluntly in `neue.cc/2024/05/01_R3_Presentation.html`: *"Always use BenchmarkDotNet for microbenchmarks. (micro)benchmark is hard. If someone measures with Stopwatch, noise comes from everywhere and the numbers tell you nothing — I judge such articles useless and ignore them."*
   - In 2026 (`neue.cc/2026/07/06_highperformancecode_with_ai.html`), Cysharp's benchmarking standard extends beyond `Mean` and `Allocated` to default **JIT Disassembler (`[DisassemblyDiagnoser]`) and hardware counters (`BranchMispredictions/Op`)** so optimizations are proven at the machine-instruction level.
   - For Unity-specific costs, both Cysharp (`MemoryPack` vs `JsonUtility`, `UniTask` profiler checks) and `VContainer` (Unity Performance Testing Extension on **IL2CPP Standalone** + Unity Profiler GC Alloc screenshots) measure on **real IL2CPP builds**, not just Editor Mono.
   - Continuous CI benchmarking (`ZLinq` runs `benchmark.yaml` on GitHub Actions, alongside porting 9,000 `dotnet/runtime` `System.Linq.Tests` cases — `neue.cc/2025/05/05_ZLinq.html`).
2. **Real-world baselines, not strawmen**: Benchmarks pit libraries against the actual built-in or incumbent tool developers already use (`dotnet/reactive` `Observable.Range`/`Subject` churn, `C# event` + `Prism EventAggregator`, `Zenject`, `System.Text.Json` + `protobuf-net` + `MessagePack-CSharp` + `JsonUtility`, `NLog`/`Serilog` configured *for maximum speed* rather than default slow settings — `Cysharp/ZLogger` README).
3. **Radical honesty about caveats and losses**:
   - `UniTask` warns why Unity Profiler shows `AsyncStateMachine` allocations in Editor/Debug builds (C# compiler emits state machines as `class` in Debug, `struct` in Release) and tells users how to flip Unity's `Code Optimization` mode (`Cysharp/UniTask` README).
   - `ZLogger` openly admits *"in allocations we are overwhelming — I'm hedging because carefully tuned NLog was faster than I expected, grr..."* (`neue.cc/2023/12/19_zlogger2.html`) and warns that local M.2 SSD benchmarks hide cloud/Docker flush stalls.
   - `VContainer` explicitly qualifies *"zero allocation (without spawned instances)"* (`VContainer` README).
   - `ZLinq` openly notes structural cases where it loses to `System.Linq` (`neue.cc/2025/05/05_ZLinq.html`).
   - `MemoryPack` puts a top-of-README security disclaimer redirecting untrusted workloads to MessagePack v4 (`Cysharp/MemoryPack` README).
   - `MessagePack v4` calls out and refuses single-type `lastEntry` benchmark hacks (`neue.cc/2026/10/23_csharpkaigi_msgpack_v4preview.html`).

### 5. Documentation Style

Every flagship Cysharp/VContainer repo shares an unmistakable documentation blueprint:
- **README-as-Complete-Manual**: Long, self-contained single-file references (`R3.md`: 2,340 lines; `MemoryPack.md`: 1,524 lines; `MessagePipe.md`: 1,330 lines; `UniTask.md`: 1,171 lines; `ZLogger.md`: 958 lines; `ObservableCollections.md`: 701 lines) with auto-generated `doctoc` Tables of Contents. Users rarely need to hunt across broken external wikis (and when a docs site exists, like `vcontainer.hadashikick.jp`, the GitHub README still includes benchmark charts, installation, full working examples, and credits).
- **Hook -> Why -> Benchmark Visual -> Copy-Paste Quick Start in the first screen**: Within lines 1–60, every README states the concrete problem, shows a visual benchmark chart or architectural diagram, gives the exact 1-line install command, and drops a realistic, copy-pasteable code block demonstrating the 80% use case immediately.
- **High-density comparison & migration tables**:
  - `UniTask`: `Compare with Standard Task API` two-table split (*"Use standard type"* vs *"Use UniTask type"*).
  - `R3`: Complete `Factory` and `Operator` signature tables + `Class/Method name changes from dotnet/reactive and neuecc/UniRx` checklist (lines 2309–2336).
  - `VContainer`: Side-by-side `Comparing to Zenject` HTML code tables including an explicit `Not supported` rationale table.
  - `MemoryPack` & `ZLogger`: Option/attribute/formatter tables and runtime compatibility matrices (`DateTimeOffset` across .NET 9 / .NET 10 / Unity).
- **Explicit "Limitations / Gotchas / When NOT to use" sections**: `UniTask` (`ThreadPool limitation`, `IEnumerator.ToUniTask limitation`, `For UnityEditor`, `vs Awaitable`), `R3` (`Concurrency Policy`, `Using R3 on Unity 7`), `MemoryPack` (security warning, `Target framework dependency`, `Unity` limitations), `ZString` (mutable `struct` `ref` traps, `notNested` rules).
- **Bilingual JA/EN Architectural Storytelling**: Almost every major release ships paired long-form deep dives — Japanese on `neue.cc` / `tech.cygames.co.jp` / `hadashia.hatenablog.com` + English on `neuecc.medium.com` + SpeakerDeck slide decks — explaining *why* the internals work (even showing lowered compiler state machines, `IL` vs C# source generation, and `MemoryMarshal` code), plus community CJK reach (e.g., `UniTask/README_CN.md`, toRisouP's Qiita guides, Korean Velog/Tistory migration articles).

---

## Part 3: Unity vs .NET in One Codebase — Cysharp's 2023–2025 Strategic Shift

### Historical Timeline of Cysharp's Distribution Strategy

| Era | Model | Exemplars | Pain Points Solved / Remaining |
|---|---|---|---|
| **Era 1 (2014–2022)** | Single repo, `#if UNITY_*` source files shipped via `.unitypackage` and UPM Git URL (`?path=...`), plus separate `.csproj` for NuGet | `UniRx`, `UniTask`, `ZString`, `MessagePipe`, `ZLogger v1` | Core code was **handcuffed to Unity's lagging C# version** (C# 7.3 / C# 9.0); transitive `.NET` dependencies (`System.Runtime.CompilerServices.Unsafe`, `Microsoft.Extensions.*`) had to be manually bundled in `.unitypackage` or manually fetched for UPM Git installs (`ZString.md` L205); AOT required external CLI tools (`mpc.exe`). |
| **Era 2 (Dec 2023–2025)** | **NuGet Core DLL (via `NuGetForUnity`) + thin UPM `*.Unity` Git-URL adapter**; `.unitypackage` and external CLI codegen retired | `ZLogger v2` (Dec 2023), `R3` (Feb 2024), `MemoryPack` (Unity v1.21+), `ObservableCollections`, `MessagePack v3` (Dec 2024), `ZLinq` (May 2025) | **Game-changer**: core libraries are written in C# 12/13/14 and compiled to `netstandard2.0`/`netstandard2.1` + `net8.0+` IL DLLs; `NuGetForUnity` resolves transitive dependencies from official NuGet and auto-tags Source Generators as `RoslynAnalyzer`; thin UPM `*.Unity` holds only `UnityEngine`/Editor integration. |
| **Era 3 (2025–2026+)** | **Unity 7 CoreCLR + modern .NET** transitional phase | `R3` on Unity 7 (`Cysharp/R3#404`), `neue.cc/2025/12/30_year.html` | Unity's move from Mono to CoreCLR brings modern .NET/C# 14+ to Unity, validating NuGet-core architecture — though early Unity 7 alphas exhibit BCL runtime/reference mismatches (e.g., `Microsoft.Bcl.AsyncInterfaces` missing at runtime in `7000.0.0a7`, documented in `Cysharp/R3#404`). |

### Why neuecc Reversed His Stance on NuGet for Unity

In `neue.cc/2023/12/19_zlogger2.html` (Dec 2023) and `neue.cc/2024/01/15_shareprojectinunity.html` (Jan 2024), neuecc candidly documents his complete reversal:

- **Before**: *"Until recently I was negative about NuGet distribution, thinking we ought to distribute source code properly for Unity."*
- **After (2024)**: *"Now I am super-positive about NuGet distribution... All future libraries will use NuGet distribution, and existing ones will migrate."* (`neue.cc/2024/01/15_shareprojectinunity.html`).

Five concrete technical drivers forced this shift:
1. **Breaking free of Unity's C# language-version lag**: Compiled IL targeting `netstandard2.0`/`2.1` does not care whether the source used C# 12 primary constructors, collection expressions, or `scoped ref` (`neue.cc/2023/12/19_zlogger2.html`; `neue.cc/2024/01/15_shareprojectinunity.html`).
2. **Transitive `.NET` dependency management**: Modern Cysharp libraries depend on standard BCL extensions (`Microsoft.Extensions.Logging`, `Microsoft.Bcl.TimeProvider`, `System.IO.Hashing`, `System.Threading.Channels`). `NuGetForUnity` pulls directly from Microsoft's official NuGet registry and drops resolved DLLs into `Assets/Packages`, which neuecc prefers over `UnityNuGet`'s custom registry (`neue.cc/2023/12/19_zlogger2.html`).
3. **Zero-friction Roslyn Source Generators & Analyzers**: `NuGetForUnity` automatically applies Unity's `RoslynAnalyzer` asset label to generator/analyzer DLLs inside NuGet packages — eliminating `mpc.exe` and manual Inspector labeling (`neue.cc/2023/12/19_zlogger2.html`; `neue.cc/2024/12/06_MessagePack_v3.html`).
4. **Clean separation of Unity-specific glue**: `UnityEngine.dll`-dependent code and Unity-version `#if` branches stay tiny and isolated inside a thin UPM Git-URL package (`R3.Unity`, `ZLogger.Unity`, `MemoryPack.Unity`).
5. **Ergonomic monorepo development tricks (`neue.cc/2024/01/15_shareprojectinunity.html`)**:
   - **Shared source code (e.g., MagicOnion app DTOs)**: Put `.NET Standard 2.0/2.1` class library in `.NET` repo, add `Directory.Build.props` setting `<ArtifactsPath>$(MSBuildThisFileDirectory).artifacts</ArtifactsPath>` (Unity ignores `.`-prefixed folders, preventing `bin/`/`obj/` import collisions!), exclude `package.json`/`*.asmdef`/`*.meta` from `.csproj`, and reference via UPM relative `file:../../Shared` + `Cysharp/SlnMerge`.
   - **Modern-C# NuGet core developed alongside Unity adapter (R3 pattern)**: Place a minimal `package.json` (no `.asmdef`) inside `src/R3/bin/Debug/netstandard2.0` (tracking only `package.json` + `.meta` in git) and reference that folder as a local UPM package so Unity consumes the freshly compiled C# 12 DLL without committing binaries into git!

### Direct Strategic Implications for NOPE 2.0

| Cysharp Lesson | Concrete Recommendation for NOPE 2.0 |
|---|---|
| **1. Core vs Unity Adapter Split (Packaging)** | NOPE 1.x currently bundles everything in one UPM package (`Packages/Unity-NOPE`) gated by global `#if NOPE_UNITASK` and `#if NOPE_AWAITABLE` scripting defines (`README.md` L112–118). Following Cysharp's Era 2 model: design **`NOPE` core** as a pure, zero-dependency, `netstandard2.0`/`netstandard2.1` + `net8.0+` library (`noEngineReferences: true` if also mirrored as UPM source, OR NuGet core via `NuGetForUnity` + optional UPM source mirror for zero-NuGet Unity teams). Isolate async integrations into **separate thin adapter packages/asmdefs** (`NOPE.UniTask`, `NOPE.Unity` for `Awaitable` / Inspector / `UnityEngine.Object` null-safe `Maybe` helpers) using UPM `versionDefines` instead of manual scripting defines that collide when both are enabled! |
| **2. Zero-Dependency Core -> Eliminate Unity 7 BCL Hazard** | Notice `Cysharp/R3#404`: R3 hit Unity 7 CoreCLR breakage *only* because `Microsoft.Bcl.TimeProvider` transitively pulled `Microsoft.Bcl.AsyncInterfaces`. A `Result<T, E>` / `Maybe<T>` core needs **zero external NuGet dependencies** — keeping NOPE 2.0 immune to Unity 6/7 CoreCLR BCL drift while still publishing cleanly to both NuGet and OpenUPM/UPM! |
| **3. Naming Discipline & Zero Aliases** | Follow R3's strict anti-alias rule: pick ONE idiomatic C#/.NET vocabulary for NOPE 2.0 (don't ship both `Map` and `Select`, or both `Bind` and `FlatMap`/`AndThen` unless LINQ query comprehension explicitly requires `Select`/`SelectMany` in a dedicated namespace). Keep names aligned with C# / `.NET` expectations (`TryGetValue`, `IsSuccess`/`IsFailure` with `[MemberNotNullWhen]` nullability attributes just like `R3.Result`!). |
| **4. Closure-Free `TState` Overloads** | Just like `R3`'s `Subscribe(state, static (x, s) => ...)` and `Select(state, static (x, s) => ...)`, hot-path Unity game loops using `Result.Map`/`Bind`/`Match`/`Tap` suffer GC pressure from closure captures. Providing `TState` overloads (`result.Map(state, static (v, s) => ...)`) eliminates closure allocations at the API source without hurting simple lambda ergonomics. |
| **5. Roslyn Analyzer for Unhandled `Result` (MessagePipe Pattern)** | A `Result<T, E>` that callers silently discard is as dangerous as an un-disposed `MessagePipe` subscription. Shipping a lightweight **`NOPE.Analyzer`** (auto-activated via NuGetForUnity and UPM `RoslynAnalyzer` DLL) that flags discarded `Result` return values — or misused `default(Result<T, E>)` — enforces safety at compile time rather than relying on discipline. |
| **6. Deliberate Anti-Features** | Refuse to bloat NOPE 2.0 into a Haskell/LanguageExt kitchen sink or enterprise validation framework. Stay ruthlessly focused on zero-alloc `Result` + `Maybe` + clean sync/async composition (plus `Unit` if needed), explicitly documenting what NOPE 2.0 is *not* (e.g., not an exception-catching framework for control flow, not a DI/messaging system). |
| **7. Benchmark Honesty (BDN + IL2CPP)** | Run BenchmarkDotNet with `[MemoryDiagnoser]` (and disassembly checks on hot paths) on `.NET` *plus* Unity IL2CPP benchmarks; compare against plain C# `try/catch`, nullable/tuple returns, `R3.Result`, and `CSharpFunctionalExtensions`; document caveats honestly (e.g., `struct` copy size for large `T`/`E`, `async` state-machine Debug vs Release allocations, avoiding benchmark hacks). |
| **8. README-as-Manual + Bilingual Depth** | Keep NOPE's README as a self-contained manual with immediate Before/After, clear performance charts, concise method tables, explicit `When NOT to use / Caveats` section, and migration table from NOPE 1.x -> 2.0 (mirroring `R3`'s UniRx migration table and `VContainer`'s Zenject comparison table). |

---

## Part 4: 8 Concrete "Removes the Pain at the Source" Examples (Before & After)

### Example 1 — UniTask: Eliminating Coroutine Callback Plumbing, Missing Return Values, and Leaked Cleanup

**Structural pain eliminated**: Unity coroutines cannot return values, cannot use `try/catch/finally` across `yield`, silently skip `finally` cleanup when a `GameObject` is destroyed, and cannot parallelize cleanly. Meanwhile `System.Threading.Tasks.Task` allocates 4 heap objects and captures `UnitySynchronizationContext`. `UniTask` solves all four at the compiler/PlayerLoop level (`tech.cygames.co.jp/archives/3417/`; `Cysharp/UniTask` README).

**Before (Standard Unity Coroutine):**
```csharp
// Cannot return string, cannot try/catch around yield, allocates IEnumerator + closures,
// and OnDestroy silently stops MoveNext() without running cleanup!
IEnumerator FetchProfileCoroutine(string url, Action<string> onSuccess, Action<string> onError)
{
    var req = UnityWebRequest.Get(url);
    yield return req.SendWebRequest(); // cannot wrap in try/finally for guaranteed Dispose on Destroy!

    if (req.result != UnityWebRequest.Result.Success)
        onError(req.error);
    else
        onSuccess(req.downloadHandler.text);

    req.Dispose();
}
```

**After (Cysharp/UniTask):**
```csharp
using Cysharp.Threading.Tasks;

// Zero-alloc pooled struct UniTask<T>, PlayerLoop-native, guaranteed Dispose via using,
// zero-throw cancellation via SuppressCancellationThrow, GameObject-bound token.
async UniTask<string> FetchProfileAsync(string url, CancellationToken ct)
{
    using var req = UnityWebRequest.Get(url);
    var (isCanceled, op) = await req.SendWebRequest()
        .WithCancellation(ct)
        .SuppressCancellationThrow();

    if (isCanceled) return string.Empty;
    return op.downloadHandler.text;
}

// Caller: parallel fetch with value-tuple deconstruction & GameObject lifetime binding
var ct = this.destroyCancellationToken; // or this.GetCancellationTokenOnDestroy()
var (a, b) = await UniTask.WhenAll(FetchProfileAsync(urlA, ct), FetchProfileAsync(urlB, ct));
```

---

### Example 2 — R3: Eliminating Dead Subscriptions on Error, Double-Click Races, and Closure Allocations

**Structural pain eliminated**: In classic Rx / `UniRx`, an exception in a button-click pipeline terminates the subscription (`OnError` auto-unsubscribes), forcing fragile `Catch`/`Retry` loops; combining push events with `async/await` requires awkward `SelectMany` + `Observable.FromCoroutine`/`ToObservable`; and capturing `this` inside `.Subscribe(x => ...)` allocates a closure class. `R3` fixes all three at the core `Observable<T>` / `Observer<T>` design level (`neue.cc/2024/02/27_R3.html`; `Cysharp/R3` README).

**Before (Classic UniRx / Rx.NET):**
```csharp
// Pain 1: Any transient network exception triggers OnError and kills the button subscription permanently
//         unless wrapped in awkward Catch/Retry resubscription.
// Pain 2: Mixing async/await requires awkward Observable.FromAsync/ToObservable + manual double-click guard.
// Pain 3: Capturing `this` allocates closure display classes; Observable.Timer uses legacy IScheduler.
bool isBusy = false;
submitButton.OnClickAsObservable()
    .Where(_ => !isBusy)
    .Do(_ => isBusy = true)
    .SelectMany(_ => FetchDataAsync().ToObservable()
        .Catch<string, Exception>(ex => { Debug.LogException(ex); return Observable.Empty<string>(); })
        .Finally(() => isBusy = false))
    .Subscribe(text => statusLabel.text = text)
    .AddTo(this);
```

**After (Cysharp/R3):**
```csharp
using R3;

// Fixed at the source:
// 1. AwaitOperation.Drop natively drops clicks while async work runs (zero manual bool guard).
// 2. Exceptions route to OnErrorResume — the button subscription NEVER dies!
// 3. Passing `this` as TState + `static` lambda eliminates closure heap allocations.
var d = Disposable.CreateBuilder();
submitButton.OnClickAsObservable()
    .SelectAwait(async (_, ct) => await FetchDataAsync(ct), AwaitOperation.Drop)
    .Subscribe(this, static (text, self) => self.statusLabel.text = text)
    .AddTo(ref d);
d.RegisterTo(this.destroyCancellationToken);
```

---

### Example 3 — MessagePipe: Eliminating Event Coupling, Forgotten `-=` Leaks, and `EventAggregator` Overhead

**Structural pain eliminated**: Raw C# `event`s require holding direct publisher references, easily leak when `-=` is forgotten (and lambdas cannot be unsubscribed without saving delegates), lack middleware filters, and cannot run async strategies; Prism's `EventAggregator` is 78x slower and allocates on publish. `MessagePipe` decouples via DI, makes unsubscription `IDisposable`, enforces disposal via `MessagePipe.Analyzer`, and publishes with zero allocation (`Cysharp/MessagePipe` README).

**Before (Raw C# `event` / tight coupling):**
```csharp
public class DamageSystem
{
    public event Action<DamageEvent> OnDamaged; // direct coupling, no middleware, easy leak
    public void Apply(DamageEvent e) => OnDamaged?.Invoke(e);
}

public class HudPresenter : IDisposable
{
    readonly DamageSystem system;
    readonly Action<DamageEvent> handler; // must manually cache delegate to unsubscribe!

    public HudPresenter(DamageSystem system)
    {
        this.system = system;
        this.handler = e => { if (e.Amount > 0) Render(e); };
        this.system.OnDamaged += handler; // forgetting -= in Dispose leaks forever (no compiler check)
    }
    public void Dispose() => system.OnDamaged -= handler;
}
```

**After (Cysharp/MessagePipe):**
```csharp
using MessagePipe;

public class DamageSystem(IPublisher<DamageEvent> publisher)
{
    public void Apply(DamageEvent e) => publisher.Publish(e); // zero-alloc publish, fully decoupled
}

public class HudPresenter : IDisposable
{
    readonly IDisposable subscription;

    public HudPresenter(ISubscriber<DamageEvent> subscriber)
    {
        var bag = DisposableBag.CreateBuilder();
        // Built-in predicate/middleware filter + MessagePipe.Analyzer errors if IDisposable is ignored!
        subscriber.Subscribe(e => Render(e), e => e.Amount > 0).AddTo(bag);
        subscription = bag.Build();
    }
    public void Dispose() => subscription.Dispose();
}
```

---

### Example 4 — VContainer: Eliminating Zenject Reflection Scanning, `PlaceholderFactory` Boilerplate, and `MonoBehaviour` Entry Points

**Structural pain eliminated**: Zenject scans scene `GameObject`s via reflection, allocates per-resolve keys, inflates IL2CPP code size (~9x), and requires nested `PlaceholderFactory` classes plus verbose fluent chains. VContainer isolates build-time metadata, uses an immutable lock-free container (+ optional Roslyn Source Generator), and schedules pure C# entry points directly on Unity's `PlayerLoop` (`vcontainer.hadashikick.jp/comparing/comparing-to-zenject`; `hadashia.hatenablog.com/entry/2020/08/17/024922`).

**Before (Zenject):**
```csharp
public class Enemy
{
    public Enemy(float speed, Player player) { /* ... */ }
    public class Factory : PlaceholderFactory<float, Enemy> { } // boilerplate factory subclass
}

public class GameInstaller : MonoInstaller
{
    public override void InstallBindings()
    {
        Container.BindInterfacesTo<ActorPresenter>().AsCached().NonLazy();
        Container.BindFactory<float, Enemy, Enemy.Factory>();
        Container.Bind<ActorsView>().FromComponentInHierarchy().AsCached();
    }
}
```

**After (hadashiA/VContainer):**
```csharp
using VContainer;
using VContainer.Unity;

public class Enemy(float speed, Player player) { } // plain POCO, no PlaceholderFactory subclass

public class GameLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        // Pure C# entry point (IStartable/ITickable/IAsyncStartable) on VContainer's PlayerLoopSystem
        builder.RegisterEntryPoint<ActorPresenter>();
        builder.RegisterComponentInHierarchy<ActorsView>();
        // Explicit, zero-magic factory delegate; immutable container -> 0B GC alloc on Resolve
        builder.RegisterFactory<float, Enemy>(container =>
        {
            var player = container.Resolve<Player>();
            return speed => new Enemy(speed, player);
        }, Lifetime.Scoped);
    }
}
```

---

### Example 5 — MemoryPack: Eliminating Per-Element Wire Encoding and External CLI Codegen (`mpc.exe`)

**Structural pain eliminated**: Serializing `Vector3[10000]` in a tag/VarInt wire format like MessagePack executes 30,000 per-field capacity checks and tag writes, and MessagePack v2 required running an external `mpc.exe` CLI build step for Unity IL2CPP. MemoryPack eliminates both via an Incremental Roslyn Source Generator and zero-encoding unmanaged `memcpy`, plus in-place `ref` deserialization (`neue.cc/2022/11/04_memorypack.html`; `Cysharp/MemoryPack` README).

**Before (Traditional Binary Serializer + External AOT CLI):**
```csharp
// Requires `[Key(n)]` + running external `mpc -i ... -o Generated.cs` for IL2CPP (pre-v3),
// and encodes every float with a 1-byte type tag (30,000 writes for Vector3[10000]).
[MessagePackObject]
public class MeshChunk
{
    [Key(0)] public Vector3[] Vertices { get; set; }
}
byte[] bytes = MessagePackSerializer.Serialize(chunk);
var restored = MessagePackSerializer.Deserialize<MeshChunk>(bytes); // always allocates new object
```

**After (Cysharp/MemoryPack — trusted data):**
```csharp
using MemoryPack;

// Roslyn Source Generator emits zero-reflection formatter at compile time (IL2CPP & NativeAOT native).
// Unmanaged Vector3[] serializes/deserializes in ONE bulk memcpy (50-200x faster).
[MemoryPackable]
public partial class MeshChunk
{
    public Vector3[] Vertices { get; set; }
}

// Writes directly to pooled IBufferWriter<byte>; overwrites existing instance with zero object alloc
MemoryPackSerializer.Serialize(bufferWriter, chunk);
MemoryPackSerializer.Deserialize(bufferWriter.WrittenSpan, ref reusableChunk);
```

---

### Example 6 — ZLogger: Eliminating Boxing, UTF-16 String Allocation, and Disabled-Log Evaluation

**Structural pain eliminated**: `Debug.Log($"...")` and standard `ILogger.LogInformation("...", args)` box every value type into `object[]`, allocate a UTF-16 `string` (only to re-encode it to UTF-8 for stdout/file/JSON!), and eagerly evaluate argument expressions even when the log level is disabled. Even Microsoft's `[LoggerMessage]` boxes structured parameters into `KeyValuePair<string, object?>`. ZLogger v2 removes all of these via C# 10 `[InterpolatedStringHandler]`, `MagicalBox`, and `[ZLoggerMessage]` directly on `Microsoft.Extensions.Logging.ILogger` (`neue.cc/2023/12/19_zlogger2.html`; `Cysharp/ZLogger` README).

**Before (Standard `ILogger` / Unity `Debug.Log`):**
```csharp
// Allocates UTF-16 string + boxes int `hp` + evaluates `GetExpensiveDebugId()` even if Debug is disabled!
Debug.Log($"Player {player.GetExpensiveDebugId()} HP={hp}");

// Standard ILogger boxes `hp` into object[] and parses format string at runtime;
// bridging to Serilog/NLog adds a second logging pipeline on top.
logger.LogDebug("Player {Id} HP={Hp}", player.GetExpensiveDebugId(), hp);
```

**After (Cysharp/ZLogger v2):**
```csharp
using Microsoft.Extensions.Logging;
using ZLogger;

// Compiles to `if (logger.IsEnabled(LogLevel.Debug))` guard BEFORE calling GetExpensiveDebugId()!
// Zero boxing (MagicalBox), direct UTF-8 write to Console/File/JSON (or Unity Debug.Log bridge).
logger.ZLogDebug($"Player {player.GetExpensiveDebugId():@id} HP={hp}");

// Or compile-time Source Generator for peak zero-alloc structured JSON (pre-encoded JsonEncodedText + u8 literals):
[ZLoggerMessage(LogLevel.Debug, "Player {id} HP={hp}")]
static partial void LogPlayerHp(this ILogger logger, int id, int hp);
```

---

### Example 7 — ObservableCollections: Eliminating `ObservableCollection<T>` Boxing and Manual Model-to-UI View Sync

**Structural pain eliminated**: BCL `ObservableCollection<T>` boxes value types into non-generic `IList` inside `NotifyCollectionChangedEventArgs`, lacks `AddRange`/`Sort`/`Reverse` notifications, and forces developers to hand-code error-prone index bookkeeping to keep Unity UI `GameObject` lists synchronized with filtered/sorted data. `ObservableCollections` solves both via generic `readonly ref struct` + `ReadOnlySpan<T>` events and `ISynchronizedView<T, TView>` (`Cysharp/ObservableCollections` README).

**Before (BCL `ObservableCollection<T>` + Manual Unity UI List Sync):**
```csharp
// Boxes int on every Add, wraps single item in IList, no AddRange/Sort notification,
// and UI code must manually track filtered indices and instantiate/destroy GameObjects.
var items = new ObservableCollection<int>();
items.CollectionChanged += (s, e) =>
{
    if (e.Action == NotifyCollectionChangedAction.Add)
        foreach (object raw in e.NewItems) // unbox!
            SpawnButton((int)raw);
    // Must hand-write Remove/Move/Reset/Filter/Sort sync logic...
};
foreach (var x in batch) items.Add(x); // N separate boxing notifications!
```

**After (Cysharp/ObservableCollections + R3):**
```csharp
using ObservableCollections;

// Zero-alloc generic `in NotifyCollectionChangedEventArgs<int>` (readonly ref struct + ReadOnlySpan<T>),
// batch AddRange, Sort/Reverse propagation, dynamic filtering, and 1x-per-item View creation:
var items = new ObservableList<int>();
ISynchronizedView<int, GameObject> view = items.CreateView(x => SpawnButton(x));
view.AttachFilter(x => x % 2 == 0);
view.ViewChanged += (in SynchronizedViewChangedEventArgs<int, GameObject> e) =>
{
    if (e.Action == NotifyCollectionChangedAction.Remove)
        GameObject.Destroy(e.OldItem.View);
};

items.AddRange(batch); // single batch notification
items.Sort();          // automatically reflected in filtered/unfiltered view!
```

---

### Example 8 — Utf8StringInterpolation: Eliminating Intermediate UTF-16 `string` and `byte[]` Allocations

**Structural pain eliminated**: Generating UTF-8 payloads for network sockets, HTTP bodies, or structured logs in standard C# formats into a temporary UTF-16 `string` (often scanning twice or allocating intermediate buffers) and then calls `Encoding.UTF8.GetBytes`, allocating a second `byte[]`. Even `ZString`'s UTF-8 builder suffered from `Utf8Formatter`'s severely limited `StandardFormat` (unable to format `yyyy-MM-dd`). `Utf8StringInterpolation` writes interpolated expressions directly into `IBufferWriter<byte>` as UTF-8 with full `.NET 8` `IUtf8SpanFormattable` specifiers (`neue.cc/2023/10/13_Utf8StringInterpolation.html`; `Cysharp/Utf8StringInterpolation` README).

**Before (Standard C# UTF-16 -> UTF-8 Encoding):**
```csharp
// Allocates temporary UTF-16 string, then encodes and allocates a byte[] before writing to buffer!
string temp = $"Today is {DateTime.Now:yyyy-MM-dd}, id={id,10}";
byte[] bytes = Encoding.UTF8.GetBytes(temp);
await stream.WriteAsync(bytes, ct);
```

**After (Cysharp/Utf8StringInterpolation):**
```csharp
using Utf8StringInterpolation;

// Compiler lowers `$""` directly into ref struct Utf8StringWriter<PipeWriter> calls:
// zero UTF-16 string, zero byte[], direct IUtf8SpanFormattable write into PipeWriter/IBufferWriter<byte>!
var pipeWriter = PipeWriter.Create(stream);
Utf8String.Format(pipeWriter, $"Today is {DateTime.Now:yyyy-MM-dd}, id={id,10}");
await pipeWriter.FlushAsync(ct);
```

---

## Part 5: Verified Primary Source Index (All Accessed `2026-12-08`)

### GitHub Repositories & Primary Source Files
- **UniTask**: https://github.com/Cysharp/UniTask (README, `v2` architecture, `vs Awaitable`, `Compare with Standard Task API`)
- **R3**: https://github.com/Cysharp/R3 (README, `src/R3/Observable.cs`, `src/R3/Result.cs`, `src/R3/ObservableSubscribeExtensions.cs`, and Unity 7 CoreCLR issue https://github.com/Cysharp/R3/issues/404)
- **MessagePipe**: https://github.com/Cysharp/MessagePipe (README and `src/MessagePipe.Unity/Assets/Plugins/MessagePipe/Runtime/MessagePipe.asmdef`)
- **VContainer**: https://github.com/hadashiA/VContainer (README and official docs at https://vcontainer.hadashikick.jp/comparing/comparing-to-zenject , https://vcontainer.hadashikick.jp/optimization/source-generator , https://vcontainer.hadashikick.jp/integrations/entrypoint , https://vcontainer.hadashikick.jp/diagnostics/diagnostics-window)
- **MemoryPack**: https://github.com/Cysharp/MemoryPack (README, security advisory, binary spec, Unity/NuGetForUnity guide)
- **ZLogger**: https://github.com/Cysharp/ZLogger (README, v2 InterpolatedStringHandler, `[ZLoggerMessage]`, `BannedApiAnalyzers`, Unity C# 10/11 setup)
- **ObservableCollections**: https://github.com/Cysharp/ObservableCollections (README, `NotifyCollectionChangedEventArgs<T>`, `ISynchronizedView`, R3 & Unity usage)
- **Utf8StringInterpolation & ZString**: https://github.com/Cysharp/Utf8StringInterpolation and https://github.com/Cysharp/ZString

### Japanese Primary Technical Essays (`neue.cc`, `tech.cygames.co.jp`, `hadashia.hatenablog.com`, SpeakerDeck, Qiita)
- Yoshifumi Kawai (`neue.cc`):
  - UniTask v1 (2018-07-12): https://neue.cc/2018/07/12_567.html
  - UniTask v2 (Cygames Engineers' Blog, 2020-06-04): https://tech.cygames.co.jp/archives/3417/
  - ZString (Cygames Engineers' Blog, 2020): https://tech.cygames.co.jp/archives/3383/
  - ZLogger v1 (Cygames Engineers' Blog, 2020-05-01): https://tech.cygames.co.jp/archives/3401/
  - OSS design manifesto (2020-07-09): https://neue.cc/2020/07/09_593.html
  - UnityWebRequest async decorator (2020-08-20): https://neue.cc/2020/08/20_594.html
  - UniTask v2.2.0 / PlayerLoop customization / TimeoutController (2021-02-26): https://neue.cc/2021/02/26_599.html
  - 2021 Year in Review (MessagePipe, ObservableCollections, 2021-12-31): https://neue.cc/2021/12/31.html
  - Cancellation & zero-alloc CTS patterns (2022-07-13): https://neue.cc/2022/07/13_Cancellation.html
  - MemoryPack .NET 7 / C# 11 optimization techniques (2022-11-04): https://neue.cc/2022/11/04_memorypack.html
  - Utf8StringInterpolation launch (2023-10-13): https://neue.cc/2023/10/13_Utf8StringInterpolation.html
  - ZLogger v2 + Unity C# 10/11 + NuGetForUnity hybrid distribution (2023-12-19): https://neue.cc/2023/12/19_zlogger2.html
  - .NET & Unity code sharing + NuGetForUnity reversal (2024-01-15): https://neue.cc/2024/01/15_shareprojectinunity.html
  - R3 modern reimplementation of Rx (2024-02-27): https://neue.cc/2024/02/27_R3.html
  - R3 performance optimizations & `TimeProvider` / BenchmarkDotNet rule (2024-05-01): https://neue.cc/2024/05/01_R3_Presentation.html
  - Cysharp OSS Top 10 / ZString & Ulid retrospective (2024-11-19): https://neue.cc/2024/11/19_cysharp_oss.html
  - MessagePack for C# v3 Source Generator & explicit defaults (2024-12-06): https://neue.cc/2024/12/06_MessagePack_v3.html
  - 2024 Year in Review ("C# Grand Unified Theory", 2024-12-30): https://neue.cc/2024/12/30_year.html
  - ZLinq release & architecture (2025-05-05): https://neue.cc/2025/05/05_ZLinq.html
  - 2025 Year in Review (Shadowverse: Worlds Beyond stack, Unity CoreCLR, 2025-12-30): https://neue.cc/2025/12/30_year.html
  - BenchmarkDotNet + JIT Disassembler in 2026 (2026-07-06): https://neue.cc/2026/07/06_highperformancecode_with_ai.html
  - C# Kaigi 2026 & MessagePack v4 preview / rejecting benchmark hacks (2026-10-23): https://neue.cc/2026/10/23_csharpkaigi_msgpack_v4preview.html
- SpeakerDeck talks by Yoshifumi Kawai:
  - CEDEC 2023 Modern High-Performance C#: https://speakerdeck.com/neuecc/cedec-2023-modanhaipahuomansuc-number-2023-edition
  - R3 LINQ Implementation Optimization & Concurrency: https://speakerdeck.com/neuecc/r3nokodokarajian-rushi-jian-linqshi-zhuang-zui-shi-hua-konkarentopuroguramingushi-li
- hadashiA (`hadashia.hatenablog.com`):
  - VContainer v0.0.1 release & minimalism philosophy (2020-07-02): https://hadashia.hatenablog.com/entry/2020/07/02/185200
  - Why VContainer is the fastest DI container in Unity (2020-08-17): https://hadashia.hatenablog.com/entry/2020/08/17/024922
  - Why enterprise app patterns don't fit game dev directly (2020-12-22): https://hadashia.hatenablog.com/entry/2020/12/22/162525
- Japanese community deep dives recommended by neuecc (Qiita):
  - toRisouP, Next-gen Rx "R3" explanation: https://qiita.com/toRisouP/items/e7be5a5a43058556db8f
  - toRisouP, Unity R3 vs UniRx comparison: https://qiita.com/toRisouP/items/4344fbcba7b7e8d8ce16

### English Primary Technical Essays (`medium.com/@neuecc`)
- UniTask v2: https://medium.com/@neuecc/unitask-v2-zero-allocation-async-await-for-unity-with-asynchronous-linq-1aa9c96aa7dd
- UnityWebRequest async decorator: https://medium.com/@neuecc/extends-unitywebrequest-via-async-decorator-pattern-advanced-techniques-of-unitask-ceff9c5ee846
- ZString: https://medium.com/@neuecc/zstring-zero-allocation-stringbuilder-for-net-core-and-unity-f3163c88c887
- MemoryPack: https://medium.com/@neuecc/how-to-make-the-fastest-net-serializer-with-net-7-c-11-case-of-memorypack-ad28c0366516
- R3: https://neuecc.medium.com/r3-a-new-modern-reimplementation-of-reactive-extensions-for-c-cf29abcc5826
- ZLogger v2: https://neuecc.medium.com/zlogger-v2-architecture-leveraging-net-8-to-maximize-performance-2d9733b43789
- MessagePack v3: https://neuecc.medium.com/messagepack-for-c-v3-release-with-source-generator-support-893ed30d0e89
- ZLinq: https://neuecc.medium.com/zlinq-a-zero-allocation-linq-library-for-net-1bb0a3e5c749
- BenchmarkDotNet in the AI Era: https://neuecc.medium.com/how-to-write-the-fastest-code-with-benchmarkdotnet-in-c-in-the-ai-era-6a585e634488
