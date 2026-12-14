# Test architecture

Part of #52. This is the design of the suite that replaces `Assets/Tests/{ResultTests,MaybeTests}`. The reasons for replacing it are in [audit.md](audit.md); the behavior it has to pin is in [behavior-contract.md](behavior-contract.md).

Status: design, proven by a prototype that ran on four runtimes in both flavors (§11). The infrastructure issue (#63) turned the prototype into the kit under `Assets/Tests/TestKit`, the first tests under `Assets/Tests/Suite` and the tools under `dotnet/tools`; [README.md](README.md) says how to use them.

## 1. Decisions

| Question | Decision | Section |
|---|---|---|
| How does one test source run on CoreCLR, Mono, IL2CPP and Unity 7? | Tests are plain synchronous NUnit `[Test]` methods that use only what every runner has. | §2, §3 |
| `async Task` tests or `[UnityTest]` + `UniTask.ToCoroutine`? | Neither. The test completes its own pending sources and observes the result through the awaiter. | §3 |
| Where do the tests live? | `Assets/Tests/` (not inside the package). | §4 |
| How are UniTask and `Awaitable` kept in step? | Same call-site text in two `#if` blocks, name suffixes `_UniTask` / `_Awaitable`, and a CI parity check. | §5.4, §10 |
| What is the oracle for asynchronous overloads? | The synchronous overload of the same method (`sync ≡ async`), over every combination of completed / pending / faulted / canceled inputs. | §5.2 |
| How does the `Awaitable` build run under `dotnet test`? | Against a behavioral double of `UnityEngine.Awaitable`; the same tests run against the real type in Unity. | §5.5 |
| Property-based tests under IL2CPP? | A seeded generator in plain C# (no reflection, no code generation). FsCheck is not adopted. | §7 |
| Allocation assertions? | One `AllocAssert` API; byte-exact on CoreCLR, GC.Alloc recorder in Unity; a canary proves the measurement works before any zero is asserted. | §8 |
| "Every public overload is tested"? | IL reference scan of the test assembly against the runtime assembly, per flavor. | §9 |
| Gates? | Mutation score, coverage, API references, flavor parity, test-set equality across runtimes, banned APIs, `[Ignore]` needs an issue. Thresholds ratchet from today's baseline. | §10 |

## 2. Runtimes

| Target | Runner | Flavors | What only this target can show |
|---|---|---|---|
| .NET 8 / 9, CoreCLR | `dotnet test` (#42, PR #50) | none, UniTask, `Awaitable` (double) | Coverage, mutation score, API scan, byte-exact allocation; runs in seconds on every PR |
| Unity 6000.0 Mono, editor PlayMode | Unity Test Framework (#43, `scripts/test-mono`) | UniTask, `Awaitable` (real) | Real `Awaitable`; Mono JIT |
| Unity 6000.0 IL2CPP, standalone player | UTF player with #43's hooks (`scripts/test-il2cpp`) | UniTask, `Awaitable` (real) | AOT, generic sharing, stripping |
| Unity 7 alpha, CoreCLR editor and player | `scripts/test-coreclr` | UniTask, `Awaitable` (real) | The runtime NOPE 2.x targets |

A test is valid only if it means the same thing on all of them. That rules out anything that depends on a scheduler, a thread, a frame or a clock.

## 3. The shape of an asynchronous test

Three shapes were on the table:

| | `[Test] async Task` | `[UnityTest]` + `UniTask.ToCoroutine` | `[Test] void` + manual sources |
|---|---|---|---|
| Runs under `dotnet test` | yes | only through shims that replace the scheduler (PR #50) | yes |
| Runs under UTF (editor and player) | yes | yes | yes |
| Runs under a minimal player runner (`[Test] void` only) | no (silently skipped by RuntimeUnitTestToolkit, see PR #57) | yes | yes |
| What makes a task pending | `UniTask.Yield`, `Delay`, thread pool | PlayerLoop frames, `Delay` | The test itself: it holds the completion source |
| Can assert *when* something happens ("not before the source completed") | no | no | yes |
| Same scheduler on every runtime | no | no (PlayerLoop in Unity, thread pool in the shim) | yes: there is none |
| A forgotten `await` in the test | exception surfaces later, in another test (#54) | same | cannot happen: the probe always reads the outcome |
| Time per test | frames or milliseconds | frames | microseconds |

**Decision: every asynchronous test is a synchronous `[Test] public void`.** It works because `UniTaskCompletionSource<T>` and `AwaitableCompletionSource<T>` run continuations inline when they are completed, and an `async` method runs synchronously up to its first pending `await`. So the test can:

1. create a pending source,
2. call the method under test and attach to the returned task through `GetAwaiter()` (`IsCompleted` / `OnCompleted` / `GetResult`),
3. assert that nothing has happened yet,
4. complete the source,
5. assert what happened, in which order, how often.

```csharp
[Test]
public void Map_UniTask_PendingSource_RunsTheSelectorOnlyAfterTheSourceCompletes()
{
    var source = new ManualUniTask<Result<int, string>>();
    var trace = new Trace();

    var probe = UniTaskProbe.Observe(() => source.Task.Map(x =>
    {
        trace.Add("selector", x);
        return x + 1;
    }));

    Assert.That(probe.IsPending, Is.True, "Map completed before its source");
    Assert.That(trace.Count, Is.EqualTo(0), "the selector ran before the source completed");

    source.SetResult(Result<int, string>.Success(41));

    Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
    Assert.That(trace.ToString(), Is.EqualTo("[selector(41)]"));
    Assert.That(probe.CompletionCount, Is.EqualTo(1));
}
```

This test, unchanged, passes on .NET 9, Unity Mono, Unity IL2CPP and Unity 7 CoreCLR (§11).

Rules for test code (enforced by the banned-API gate, §10):

- No `async` test methods, no `[UnityTest]`, no `Assert.ThrowsAsync`.
- No `UniTask.Yield` / `Delay` / `DelayFrame` / `WaitForSeconds` / `Run`, no `Awaitable.NextFrameAsync` / `WaitForSecondsAsync`, no `Task.Delay`, `Thread.Sleep`, `Stopwatch`, `DateTime.Now`, `System.Random`.
- Nothing hands work to another thread or blocks on a wait (#179, #181, #283, #299): no `Task.Run`, `Task.Factory.StartNew` / `TaskFactory.StartNew`, `ThreadPool.QueueUserWorkItem` / `UnsafeQueueUserWorkItem` / `UnsafeQueueNativeOverlapped` / `RegisterWaitForSingleObject`, `new Thread(…)`, `Parallel.For` / `ForEach` / `Invoke` (and `ForAsync` / `ForEachAsync`), `System.Threading.Timer`, `System.Timers.Timer`, `TaskScheduler.Default`, `TimeProvider` (`CreateTimer`), `ITimer`, `PeriodicTimer`, `Task.Yield` / `YieldAwaitable`, `ConfigureAwaitOptions` / `Task.ConfigureAwait(ConfigureAwaitOptions)`, `Task.ContinueWith`, `CancellationTokenSource.CancelAfter` or its delayed constructors (`(int)` / `(TimeSpan)` / `(TimeSpan, TimeProvider)`), `Task.WaitAsync`, blocking, spinning or timed waits (`Task.Wait`, `Task.WaitAll` / `WaitAny`, `SemaphoreSlim.Wait`, `ManualResetEventSlim.Wait`, `Monitor.Wait`, `CountdownEvent.Wait`, `SpinWait.SpinUntil`, `WaitHandle.SignalAndWait`, `Barrier.SignalAndWait`, timed `Monitor.TryEnter` / `SpinLock.TryEnter` / `Lock.TryEnter`, the timed `ReaderWriterLockSlim.TryEnterReadLock` / `TryEnterWriteLock` / `TryEnterUpgradeableReadLock` and `ReaderWriterLock.AcquireReaderLock` / `AcquireWriterLock` / `UpgradeToWriterLock`, timed `WaitHandle.WaitOne(…)` and `WaitHandle.WaitAll` / `WaitAny`; zero-arg `WaitOne()` on any `WaitHandle`, such as the `Mutex` of `AllocationCatalogueTests`, remains allowed), PLINQ (`ParallelEnumerable`, `ParallelQuery`, `.AsParallel`), `BackgroundWorker`, `SynchronizationContext.Post` / `new SynchronizationContext(…)` (a test subclass such as `QueueContext` may derive from `SynchronizationContext` only if its declaration overrides `Post`, `Send`, and `CreateCopy` without calling base/unqualified `Post` or `base.CreateCopy`; parts of a `partial` type in the same file and the same `#if` branch are merged before the override check, while parts split across files are not merged, and an override inside an `#if` of the type body or with an `#if` splitting its header or a type header does not count, since the gate cannot tell which symbols are defined, #299), `TaskCompletionSource` / `TaskCompletionSource<T>`, `TaskCreationOptions` / `TaskContinuationOptions` (`RunContinuationsAsynchronously`, `LongRunning`, casts, nullable casts, enum arithmetic, `Enum.Parse` / `Enum.ToObject`, or `is`-patterns), `Activator.CreateInstance` / `Activator.CreateInstanceFrom` (except 1-argument `Activator.CreateInstance(Type)` in `Assets/Tests/Suite/Allocation/AllocationCatalogueTests.cs` in the text half, #299), the generic factories of the BCL that construct `T` with its parameterless constructor (#334: `new Lazy<T>()`, `new Lazy<T>(bool)`, `new Lazy<T>(LazyThreadSafetyMode)`, the same three of `Lazy<T, TMetadata>`, `LazyInitializer.EnsureInitialized(ref T)` and `(ref T, ref bool, ref object)`; `new Lazy<SynchronizationContext>().Value` would be a base context; the overloads that take a factory stay allowed, and the text half, which cannot see overloads, passes `new Lazy<T>(…)` only with one type argument and a factory as its first argument and `EnsureInitialized(…)` only with a factory as its last (with no `#if` splitting the call and only `valueFactory:` as a named-argument label), where a factory is a lambda, an anonymous method or the name of a non-explicit-interface method declared in the innermost enclosing type in a conditional branch covering the call that the file writes elsewhere only before `(` or `<` or as another such factory (`new Lazy<…>(Collect)` of `AllocationCatalogueTests`) — so `new Lazy<T>(value)` and a `Lazy<T, TMetadata>` with a factory are known false positives, none in the suite today), `RuntimeHelpers.GetUninitializedObject` / `FormatterServices.GetUninitializedObject` / `FormatterServices.GetSafeUninitializedObject` (#334: banned rather than an accepted limit, because no source of the suite or the kit uses them and they make an object of any type, a base `SynchronizationContext` included, without its constructor), the blocking and timed adds and takes of `BlockingCollection<T>` (#334: `Add`, `Take`, `GetConsumingEnumerable`, `TryAdd` / `TryTake` with a timeout, `AddToAny` / `TakeFromAny` and the timed `TryAddToAny` / `TryTakeFromAny`; the zero-timeout `TryAdd(x)` / `TryTake(out x)` / `TryAddToAny(…, x)` / `TryTakeFromAny(…, out x)` cannot block — they wait on their semaphore with a zero timeout — so `RS0030` leaves them, but the text half cannot tell `.Take(` from LINQ's and fails every use of the name `BlockingCollection`), `Thread.CurrentThread` (use `Environment.CurrentManagedThreadId` when a thread ID is needed), `Type.GetType(…)` / `Assembly.GetType(…)`, `typeof(…)` naming, anywhere inside its parentheses (arrays and generic arguments such as `typeof(Thread[])`, `typeof(Timer[,])`, `typeof(List<Thread>)`), one of `Thread`, `ThreadPool`, `Timer`, `SynchronizationContext`, `Task`, `TaskScheduler`, `TaskFactory`, `TaskCompletionSource`, `TaskCreationOptions`, `TaskContinuationOptions`, `ConfigureAwaitOptions`, `PeriodicTimer`, `TimeProvider`, `ITimer`, `BackgroundWorker`, `CancellationTokenSource`, `Parallel`, `ParallelEnumerable`, `ParallelQuery`, `WaitHandle`, `SemaphoreSlim`, `ManualResetEventSlim`, `SpinWait`, `Barrier`, `Monitor`, `CountdownEvent`, `SpinLock`, `Stopwatch` and `Random`, a type derived from one of them in any tracked file the gate reads, or a `using` alias of either (an alias counts every name on its right-hand side, type arguments included: after `using L = List<Ctx>;`, `typeof(L)` names `Ctx`), or, in code outside `Suite/UnitySmoke`, any type name declared there, an attribute declared there by its short name (`[Hop]` applies `HopAttribute`), or an extension method declared there (`x.Hop()` names no type; compiler-lowered extension methods such as `Deconstruct`, `GetEnumerator`, `GetAwaiter`, `Add`, and LINQ query operators are disallowed in `Suite/UnitySmoke`, #299), just as there is no `UniTask.SwitchToThreadPool` and no `Awaitable.BackgroundThreadAsync`. Work on another thread races the test, and a branch that only some runs take (an `await` that finds its task completed in one run and pending in the next) makes the coverage of gate 4 differ between runs. Nor `new Task(…)` with `Task.Start` or any `TaskFactory`, and no `using static` or alias directive that names one of these types (or `Activator`, `Lazy`, `WaitHandle`, `SpinWait`, `Barrier`, `Monitor`, `CountdownEvent`, `SpinLock`, `Type`, `Assembly`, `Stopwatch`, `DateTime`, `Random`, `UniTask`, `Awaitable`, `Time`, `Assert`): after `using static System.Threading.Tasks.Task;` a call reads `Run(…)`, and the text half of gate 7 reads names. In the same way, no type in the suite or kit may derive — directly or across files, including from a base class declared in any tracked `*.cs` file under `Assets/`, `Packages/`, `dotnet/src` and `dotnet/tests` outside non-smoke `Suite` and `TestKit` (#334: these are the folders an assembly that runs the suite can see — Unity compiles only `Assets/` and `Packages/`, and the projects that run the suite on .NET reference only `dotnet/src` and `dotnet/tests`, which `test_check_suite_sources.py` checks — so a type in `docs/`, `dotnet/benchmarks`, `dotnet/migration` or `dotnet/tools` is neither a base nor a name of the suite, and a file under those folders that the reader cannot parse fails closed; every tracked `*.cs` file is still lexed for analyzer switches) (a `using` alias is resolved both in the file that declares a type and in the file that derives from it, creates it or names it in `typeof`, as C# reads it: in the namespace body where the name is written, where a sibling body's alias of the same name never applies, through an alias of an alias to the end, and past the type arguments of an outer type, so `Outer<int>.Inner` names `Inner`) — from one of those banned types, the unsealed waits `EventWaitHandle`, `SemaphoreSlim`, `ManualResetEventSlim`, `ReaderWriterLockSlim`, `Barrier` and `CountdownEvent` included (a subclass calls `Wait(10)` with no `.` before it, #299), and `Lazy<T>` and `BlockingCollection<T>` (#334) (except `SynchronizationContext`, which requires every non-smoke subclass to override `Post`, `Send`, and `CreateCopy`, and non-smoke code may not name a `SynchronizationContext` or banned-type subclass declared outside non-smoke `Suite` and `TestKit` at all, by name or alias: not to create it with `new X(…)` or `new X { … }`, also as the nested type of a generic type, `new Outer<int>.X()`, not to read a static member (`RegContext.Instance`, a context nothing checked) or call a static method (`RegTask.Run(…)` is `Task.Run` under another name), #299), and no `#if`/`#elif`/`#else`/`#endif` directive may split a type header, member access (`.`, `?.`, `::`), `new`, or `typeof(…)` (#181, #283, #299). For the same reason a source of the suite or the kit writes the type it creates: every target-typed `new(…)` fails wherever it is (`Thread t = new(body);`, `List<int> xs = new();`, an argument whose parameter another file declares), and every `where T : new()` constructor constraint fails outside `Suite/UnitySmoke` too (#299: the compiler emits `new T()` as `Activator.CreateInstance<T>()`, which lets a generic factory construct a base `SynchronizationContext`). An object or collection initializer with no argument list calls the constructor too, so every rule here that names `new X(…)` (`Thread`, `Task`, `Task<…>`, `SynchronizationContext`, an outside-declared subclass) also fails on `new X { … }` (#283, #299). A `@` before a name or the type arguments of `Task<…>` hide no call and no name: `Task<int>.Run` is a thread hop, and the `Random` of `Task<Random>` is read. A variable or member named `Timer` may be assigned (`var Timer = 1;`), but any other use of the name fails, also reading it: the text half cannot tell it from the type, so name it otherwise. Likewise, because the text half reads names without types, it matches `.Post`, `.WaitAsync`, `.ContinueWith`, `.CancelAfter`, `.AsParallel`, `.CreateTimer`, `.SpinUntil`, `.SignalAndWait`, `.TryEnter`, `.TryEnterReadLock`, `.TryEnterWriteLock`, `.TryEnterUpgradeableReadLock`, `.AcquireReaderLock`, `.AcquireWriterLock`, `.UpgradeToWriterLock`, `.Wait` (call or method group), `.WaitOne(…)` (with arguments) or `.WaitOne` method groups, and `.GetType(…)` (with arguments) or `.GetType` method groups on any receiver (#299) — this deliberately errs on the safe side and produces known false positives on `UnityWebRequest.Post`, `SemaphoreSlim.WaitAsync`, and UniTask's `ContinueWith` (none of which the suite needs today; if a test ever needs an HTTP POST, construct `new UnityWebRequest(url, "POST")` (on .NET this uses the `UnityWebRequest` double in `dotnet/src/UnityEngine.ModuleDoubles/UnityWebRequest.cs` driven through `NOPE.ModuleDoubles.WebRequestDouble`; `UnityWebRequest.kHttpVerbPOST` is Unity-only because the .NET double defines only `kHttpVerbGET`); instead of `SemaphoreSlim.WaitAsync` or blocking `.Wait(…)`, complete a `ManualUniTask` / `ManualAwaitable` inline on the test's thread; instead of UniTask's `ContinueWith`, observe completion through `UniTaskProbe.Observe` or `GetAwaiter().OnCompleted`; for custom test members, name them otherwise; zero-arg `WaitOne()` and `object.GetType()` pass). Accepted limits (#283, #299): single-argument `Activator.CreateInstance(Type)` inside `Assets/Tests/Suite/Allocation/AllocationCatalogueTests.cs` (allowed there in the text half and left unbanned in `BannedSymbols.txt` so that file needs no `RS0030` suppression) and general reflection (`Assembly.GetTypes()`, `Type.GetMethods()`, `MethodInfo.Invoke()`) remain allowed because `AllocationCatalogueTests` legitimately uses them to discover and run every `AllocationFixture` — banning them would break test infrastructure; helper types declared in `Assets/Tests/Regression` or `dotnet/tests` that do not derive from `SynchronizationContext` or a banned base type remain outside gate 7's scope because those folders are not scanned for banned calls; and `partial` `SynchronizationContext` subclasses split across files are not merged (fails closed on the part carrying the base list). The exception is one statement whose test is about the thread hop: [thread-hops.txt](thread-hops.txt) names its file, its method (`Namespace.Type.Method`), the statement and the reason. Where .NET compiles the statement, it stands alone between `#pragma warning disable RS0030` and `#pragma warning restore RS0030`, so the analyzer is off for its lines and nowhere else; a statement that only Unity compiles has no pragma. The gate fails unless the method is the only declaration of its name in the file (no overload, no other or nested type with that name, no constructor, no partial type, not in both branches of an `#if`), the statement occurs once in it, token by token, holds a thread hop and no body (`{`, `=>`, `delegate`), and the pragma pair names `RS0030` alone with nothing between it and the statement, no directive either. No other pragma and no `SuppressMessage` may switch `RS0030` off in `Suite`, `TestKit`, `Regression` or `dotnet/tests` (including backslash-escaped diagnostic strings such as `"\u0052S0030"`, #161), and a pragma has one shape, `#pragma warning disable|restore <names> // why`: a `/* */` comment on the line, a name with `@` or a `\u` escape, any other token and any other pragma fail, because the compiler may read `RS0030` where the gate cannot (`disable RS0030 /* x */` turns it off). A source with a line terminator other than LF or CRLF (a lone CR, U+0085, U+2028, U+2029) fails closed too: files are read without universal-newline normalization (`newline=""`), because the compiler ends a comment or directive at each of them (#161). So does a Unicode format character (category `Cf`, such as U+200C, U+200D, U+00AD or a mid-file U+FEFF) outside comments and string/char literals, because the compiler strips `Cf` characters from identifiers (#181). Build-file routes around `RS0030` (`Directory.Build.props`/`.targets`, `NoWarn`, `WarningsNotAsErrors`, `WarningLevel`, `CodeAnalysisRuleSet`, `CompilerResponseFile`, `AdditionalFiles`/`Analyzer`, `Condition=`, XML character entities, and `*.ruleset`/`*.rsp` files) are watched by *Ratchet* and disallowed in `check_suite_sources.py shape` (#161). a rule of the waits and clocks above is never allowed, and a line that matches nothing fails. Adding a line loosens the gate: the check *Ratchet* fails without the label `ratchet-loosening`. Today the list has the two `AllocAssert` self-tests whose second thread allocates next to the measurement and runs no library code. The cancellation on another thread of the `NopeWebRequest` adapter tests runs on the test's thread with no `SynchronizationContext` current, which is all the library compares; the smoke tests cancel on a real background thread. The kit drivers start no thread; the smoke set below is exempt as a folder.
- Only NUnit API that Unity's NUnit 3.5 has (`Assert.That`, `Assert.Throws`, `CollectionAssert`). Unity compiling the same files is the check.
- C# 9 (the language level of Unity 2022.3 / 6000.0).

One deliberate exception: a small **Unity smoke set** (`Assets/Tests/Suite/UnitySmoke/`, at most ten `[UnityTest]`s per flavor, plus two for Awaitable that pin the threads on which `MapSafe` and `BindSafe` (#99) and `TapSafe` and `Result.Of` (#196) call the error handler (A6a of the [contract](behavior-contract.md); only Unity shows that thread, so `SuiteConventionTests.UnityTests_AtMostTenPerFlavor` leaves these two out of the cap by name), compiled only in Unity, category `UnityOnly`; NUnit 3.5 of Unity rejects a `-` in a category name). The deterministic suite completes every source inline on the test thread, which is the one situation where rule A6 of the contract ("no scheduling") cannot fail. The smoke set covers the rest. #63 builds it; its minimum per flavor is:

| Smoke test | UniTask | `Awaitable` |
|---|---|---|
| A chain (`Map` → `Bind` → `Tap`) over a source that completes on a later frame | `UniTask.Yield` / `UniTask.NextFrame` | `Awaitable.NextFrameAsync` |
| A source completed from a background thread: the continuation of the chain runs on the completing thread (A6: the library does not switch thread or capture a context) | `UniTaskCompletionSource` completed from `Task.Run` | `AwaitableCompletionSource` completed from `Task.Run` |
| A round trip to a background thread and back inside a callback | `UniTask.SwitchToThreadPool` → `SwitchToMainThread` | `Awaitable.BackgroundThreadAsync` → `MainThreadAsync` |

The smoke set asserts values and threads, never timing. It is excluded from the coverage and mutation metrics, but it is not optional: "the smoke set ran and passed" is part of gate 11 on every Unity target (#73).

## 4. Layout

```
Assets/Tests/
  NOPE.Tests.asmdef            one player-capable test assembly (as set up by #43)
  TestKit/                     namespace NOPE.TestKit: no test methods, no assertions about NOPE itself
    Outcome.cs  Probe.cs  Trace.cs  Failures.cs  AsyncMode.cs  Describe.cs  Expect.cs
    Gen.cs  Property.cs  AllocAssert.cs
    UniTaskKit.cs              #if NOPE_UNITASK    ManualUniTask, UniTaskProbe, UniTaskEquivalence
    AwaitableKit.cs            #if NOPE_AWAITABLE  ManualAwaitable, AwaitableProbe, AwaitableEquivalence
  Suite/
    Kit/                       self-tests of the kit against known-bad implementations (§5.6)
    Result/  Maybe/            one file per method family: synchronous anchors, the matrix call, flavor-specific tests
    Combine/  Collections/
    Laws/                      algebraic laws and properties (§6, §7)
    Contract/                  the explicit exceptions X1–X6 of the contract; every test names its issue
    Adapters/                  the Unity adapters of #147 (contract §13); requests on .NET against src/UnityEngine.ModuleDoubles
    Allocation/                (§8)
    UnitySmoke/                Unity only (§3)
  Runner/  PerformanceBenchmarks/        owned by #43
  Regression/                            issue regression tests (legacy ResultTests/ deleted in #64/#69/#65, MaybeTests/ in #67/#68/#70)

dotnet/                        owned by #42
  tests/NOPE.Tests/            UniTask build: links Assets/Tests/TestKit and Assets/Tests/Suite; with #82's fast path
                               (NOPE_SYNC_FAST_PATH, as Unity's Mono and IL2CPP), what coverage and mutation measure
  tests/NOPE.Tests.NoFastPath/ UniTask build without the fast path, as CoreCLR compiles it (#82)
  tests/NOPE.Tests.Awaitable/  Awaitable build, against the double
  tests/NOPE.Tests.Plain/      no defines: proves the synchronous suite needs neither package
  src/UnityEngine.AwaitableDouble/   behavioral double (§5.5)
  src/UnityEngine.ModuleDoubles/     behavioral doubles of UnityWebRequest, AsyncOperation, JsonUtility (#147)
  tools/ApiCoverage/           IL reference scan (§9)
  tools/BehaviorMutants/       the 72 hand-written mutants of the audit, as a runner
```

The kit lives in the test assembly, in its own namespace. The API scan ignores `NOPE.TestKit`, `NOPE.Tests.Suite.Kit` (the self-tests of the kit) and `NOPE.Tests.Suite.Allocation`, so a call made by the kit, by its self-tests or by an allocation test never counts as "this overload is tested".

### `Assets/Tests` or `Packages/Unity-NOPE/Tests` with `testables`?

| | `Assets/Tests/` (chosen) | `Packages/Unity-NOPE/Tests/` |
|---|---|---|
| Shipped to users | No. | Yes: every OpenUPM / git install downloads the suite and the kit (several hundred KB of source plus one `.meta` per file), unless the release pipeline strips it. |
| Users can run the package tests in their project (`testables`) | No. | Yes. Useful for engine packages with platform-specific native code; NOPE is pure C# and is tested on every runtime in CI. |
| `.meta` files | Needed (Unity generates them; they are committed). | Needed, and a missing one breaks the immutable package for users. Release rule: everything inside the package needs a `.meta`. |
| Package-content gate (#44, PR #56) | Unaffected. | Has to allow and audit a `Tests` folder; test-only references (UniTask, test framework) appear in the package's asmdefs. |
| Compile cost for users | None. | Asmdefs are imported; compiled only when listed in `testables`. |
| Player test runner (#43), `dotnet test` (#42) | Works today: #43 already made `Assets/Tests/NOPE.Tests.asmdef` player-capable, and PR #50 links `Assets/Tests`. | Would work, with changes in both. |
| Unity 7 project sync (`scripts/test-coreclr`) | Works today. | Works. |

Nothing in the list favors shipping the tests. If a later integration package (R3, VContainer) needs the kit, `TestKit/` can move into its own assembly without touching test code, because tests only use its namespace.

## 5. The test kit

### 5.1 Manual sources and the probe

| Type | Role |
|---|---|
| `ManualUniTask<T>`, `ManualUniTask` | A UniTask source the test completes by hand. `Task`, `SetResult`, `SetException`, `SetCanceled(token)`, `IsCompleted`, `AwaitCount`, `StatusReads`, and `Completed` / `Faulted` / `Canceled` for inputs that are already done. It implements `IUniTaskSource<T>` itself: it counts `OnCompleted` and `GetResult`, and a second await throws, as it does with the pooled sources that `async UniTask` methods return. `SetException` keeps the instance it is given, also an `OperationCanceledException`, as the task of an `async` method does after a suspension (`UniTaskCompletionSource.TrySetException` replaces it; X7 of the contract). `StatusReads` counts the reads of `Status` through the task (`GetStatus`), which `UniTask.Status` and every `await` make; `UnsafeGetStatus` is not counted. An `async` method reads a completed receiver's status once, in its await, and so does the synchronous fast path of #82 in its check; an entry that checks and then falls back to its `async` core anyway reads it twice, which `ReceiverStateTests` reports. An entry that hands every receiver to its core without checking reads it once too, so the count cannot catch it; in the .NET build that defines `NOPE_SYNC_FAST_PATH`, `ReceiverStateTests` therefore also checks that a callback called for a receiver that has already succeeded does not run inside the state machine of a `…Core` method (`InCore`, .NET only: IL2CPP does not keep those stack frames reliably). (The prototype wrapped `UniTaskCompletionSource`, which accepts any number of awaits, so it could not see a double await in the UniTask flavor. #63 replaced it.) |
| `ManualAwaitable<T>`, `ManualAwaitable` | Wraps `AwaitableCompletionSource`. Tracks completion itself, because an `Awaitable` is pooled and must not be touched after it was awaited. |
| `UniTaskProbe.Observe(() => call)`, `AwaitableProbe.Observe(...)` | Runs the call, attaches to the returned task without blocking, returns a `Probe<T>`. A synchronous throw of the call is recorded as `Threw`. |
| `Probe<T>` | `IsPending`, `Outcome`, `CompletedSynchronously`, `CompletionCount`. |
| `Outcome<T>` | `OfValue(v)`, `Threw(ex)`, `Faulted(ex)`, `Canceled(ex)`, `Pending`. Values compare with `EqualityComparer<T>`. Thrown and faulted outcomes compare the exception by **reference** (the same instance must come out). Canceled outcomes compare the `CancellationToken` only: the contract does not promise the instance, the message or the derived type of an `OperationCanceledException` (X7, #78). The prototype compared canceled outcomes by kind only; #63 added the token. |
| `Trace` | Ordered list of callback events with their arguments. `Count`, `CountOf(name)`, equality, `ToString()` such as `[selector(41)]`. Replaces the `bool` flags of the legacy suite. |
| `Failures` | Collects every failing case of a matrix so one run reports all of them. |

Every task a test creates is observed: the probe reads the outcome of the returned task, and a manual source keeps its fault in a field and has no finalizer, so a source that the code under test never awaits reports nothing. Unobserved exceptions (#54) cannot occur by construction, and a suite-level fixture fails the run if one occurs anyway (§10).

Both manual sources enforce rule A5 of the contract (each input is awaited at most once): a second await of a `ManualUniTask` or of an `Awaitable` from the double throws, so a library change that awaits an input twice fails in both flavors.

### 5.2 The oracle: `sync ≡ async`

For a family such as `Map`, the synchronous overload is the reference. An asynchronous overload is correct when, for every state its inputs can be in, it produces the same outcome and the same callback trace as the synchronous overload, and does not do anything early.

`AsyncMode` enumerates the states of one asynchronous input:

| Mode | Receiver task | Callback task |
|---|---|---|
| `CompletedValue`, `PendingValue` | yes | yes |
| `CompletedFault`, `PendingFault` | yes | yes |
| `CompletedCancel`, `PendingCancel` | yes | yes |
| `SyncThrow` (throws before returning a task) | – | yes |
| `SyncCancel` (throws `OperationCanceledException` before returning a task) | – | yes |

For each case the driver:

1. computes the expected outcome and trace by calling the **synchronous** overload with a callback that returns, throws, or throws `OperationCanceledException`, according to the callback mode ("throws" is read as "faulted", A1 of the contract). The `OperationCanceledException` carries a canceled `CancellationToken` that only this case uses, so a lost token is visible although the instance is not compared (X7);
2. calls the asynchronous overload with scripted inputs and observes it with a probe;
3. while the receiver is pending: fails if the method has completed or the callback has run;
4. releases the receiver; while a callback task is pending: fails if the method has completed;
5. releases the callback task; fails if the method is still pending, completed more than once, or its outcome or trace differ from the reference.

The failure messages name the defect: `completed before its source completed`, `invoked the callback before its source completed`, `completed before the callback's task completed (not awaited)`, `never completed`, `outcome X, sync overload gives Y`, `callback trace X, sync overload gives Y`.

A family with the usual three asynchronous overloads has 74 cases per receiver value: 8 for (receiver, async callback), 6 × 3 for (task receiver, sync callback; the callback returns, throws or throws `OperationCanceledException`), 6 × 8 for (task receiver, async callback). `Result.Map` with four receiver values is 296 cases per flavor.

### 5.3 Driver shapes

One driver per call shape, each in both flavors. Together they cover all 121 asynchronous overloads.

| Driver | Shape | Families |
|---|---|---|
| `Unary` | receiver + `Func<TArg, TRet>` | `Result`: `Map`, `Bind`, `MapError`, `Ensure`, `Finally`, `MapSafe`, `BindSafe`. `Maybe`: `Map`, `Select`, `Bind`, `Where` |
| `UnaryAction` | receiver + `Action<TArg>` | `Result.Tap`, `TapSafe`; `Maybe.Tap`, `Execute`, `Finally` |
| `Nullary` | receiver + `Func<TRet>` | `Result.OrElse`, both `Maybe.OrElse` |
| `NullaryAction` | receiver + `Action` | `Result.Tap(Action)`, `TapSafe(Action)`, `Maybe.ExecuteNoValue` |
| `Binary` | receiver + two callbacks, exactly one runs | `Result.Match`, `Maybe.Match` (7 overloads each) |
| `Chain` | receiver + binder + result selector | `Maybe.SelectMany` (7 overloads) |
| `Inputs` | 1…N task inputs, no callback | `Or`, `Combine`, `CombineValues`, `ToResult`, `GetValueOrDefault`, `GetValueOrThrow`, `Maybe.Or`, `TryFind`, and `Choose` / `TryFirst` / `TryLast` with a task source |
| `Factory` | one `Func<Task<T>>`, no receiver | `SuccessIf`, `FailureIf`, `Result.Of` |
| `Sequence` | collection + one callback per item | `Choose(selector)`, `TryFirst(predicate)`, `TryLast(predicate)` |

Known deviations from the reference are passed to the driver as data, each with its issue number, for example X1: "(receiver, async callback) with `SyncThrow` gives `Threw` instead of `Faulted` in the UniTask flavor, #58". A deviation that no longer occurs fails the test, so fixing the issue forces the contract and the test to change together.

The prototype had `Unary` only. #63 built all nine in both flavors (`Assets/Tests/TestKit`).

### 5.4 One call site, two flavors

The delegate types select the overload, so the same four lambdas work for both flavors:

```csharp
#if NOPE_UNITASK
[Test]
public void Map_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
{
    UniTaskEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
        "Result.Map", Sources, x => x * 2 + 1,
        (r, f) => r.Map(f),     // Result,           Func<int, int>            (reference)
        (r, f) => r.Map(f),     // Result,           Func<int, UniTask<int>>
        (r, f) => r.Map(f),     // UniTask<Result>,  Func<int, int>
        (r, f) => r.Map(f));    // UniTask<Result>,  Func<int, UniTask<int>>
}
#endif

#if NOPE_AWAITABLE
[Test]
public void Map_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
{
    AwaitableEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
        "Result.Map", Sources, x => x * 2 + 1,
        (r, f) => r.Map(f),
        (r, f) => r.Map(f),
        (r, f) => r.Map(f),
        (r, f) => r.Map(f));
}
#endif
```

A missing overload is a compile error in that flavor. Both flavors are verified against the same synchronous reference, so they are equivalent to each other wherever no deviation is declared.

Naming: `Family_Flavor_Scenario`, with the flavor segment `UniTask` or `Awaitable` and no flavor segment for synchronous tests. No test name is repeated across `#if` blocks, so the suite still compiles when both defines are on (after #46).

Hand-written flavor-specific tests (pending-order tests, the explicit exceptions) are written once per flavor. They are few, because the drivers carry the bulk; the parity gate (§10) requires every `_UniTask` test to have an `_Awaitable` twin, and each flavor has its own mutation-score gate, so a twin cannot quietly become weaker.

### 5.5 `Awaitable` outside Unity

`UnityEngine.Awaitable` exists only in Unity, and PR #50's `UnityEngine.Stubs` is compile-only by design. To measure coverage and mutation score of the 121 `Awaitable` overloads, the .NET build needs something that behaves.

`UnityEngine.AwaitableDouble` is a small implementation of the surface NOPE and the kit use: `Awaitable`, `Awaitable<T>`, their awaiters and async method builders, `AwaitableCompletionSource`, `AwaitableCompletionSource<T>`. It runs continuations inline and **throws on a second await** of the same instance, so a library bug that awaits an input twice fails on .NET, where the real type would silently misbehave.

Fidelity is not argued, it is tested: the identical test sources run against the double under `dotnet test` and against the real type in Unity. A difference between the two shows up as a test that passes on one side only, and the test-set equality gate (§10) makes sure both sides run the same tests. In the prototype all `Awaitable` tests agree between the double (.NET 9) and the real type (Mono, IL2CPP, Unity 7).

The double reports one thing Unity does not: when an `async` `Awaitable` method faults and nobody reads the result, a finalizer raises `NOPE.AwaitableDouble.UnobservedAwaitable.UnobservedException` (not for a cancellation, and not for a fault set through a completion source, such as the kit's inputs). Gate 9 subscribes to it, so on .NET a dropped `Awaitable` fault fails the run; in Unity nothing reports it (§10).

This has already caught one defect of the double. The first version turned an `OperationCanceledException` that ends an `async` method into a "canceled" state and threw a new exception on await. The real type rethrows the stored instance (measured in Unity 6000.0 Mono and Unity 7, see X7 of the contract). The probes for X7 failed against the double and passed in Unity until the double was corrected. #63 keeps this as a conformance list that runs on both sides: completed and pending results, exception, cancellation, exception identity (also for `OperationCanceledException`), inline continuation, single await.

### 5.6 The kit tests itself

A driver that stops checking something would weaken hundreds of tests at once without failing any. `Suite/Kit/` therefore runs every driver against **known-bad implementations** and asserts the exact failure message:

| Known-bad implementation | Must be reported as |
|---|---|
| does not await the callback's task | `completed before the callback's task completed (not awaited)` |
| invokes the callback before awaiting the receiver | `invoked the callback before its source completed` |
| invokes the callback twice | `callback trace …` |
| passes `default` to the callback | `callback trace …` |
| swallows the callback's exception | `outcome …` |
| turns a canceled receiver into a value | `outcome …` |
| wraps the exception in a new one | `outcome …` (identity) |
| never completes | `never completed` |

The same list exists for both flavors. In the audit, the same idea was applied to the runtime itself: of the 16 behavior mutants in the code that the prototype's law, `Map` and `Tap` tests target, the prototype kills 13, including 8 of the 9 that survive all 429 legacy tests (the other three sit in `Tap` overloads the prototype does not call).

## 6. Law tests

Laws hold for any correct implementation, so they survive every performance refactor. Each is a property over generated inputs (§7).

| Group | Laws |
|---|---|
| Functor | `r.Map(x => x) == r`; `r.Map(f).Map(g) == r.Map(x => g(f(x)))` for `Result.Map`, `Result.MapError` (on the error), `Maybe.Map` / `Select`. For `Maybe` the composition law is asserted for non-null results and its failure for `null` is pinned as a documented deviation (#62). |
| Monad | left identity, right identity, associativity of `Bind` (`Result`, `Maybe`); `SelectMany(b, s) == Bind(x => b(x).Map(y => s(x, y)))` |
| Derived operations | `Map(f) == Bind(x => Success(f(x)))`; `Ensure(p, e) == Bind(x => p(x) ? Success(x) : Failure(e))`; `Where(p) == Bind(x => p(x) ? From(x) : None)`; `Tap(a)` returns its receiver; `MapSafe(f, h) == Map(f)` when `f` does not throw; `Match(Success, Failure) == r`; `Finally(f) == f(r)`; `Combine(r1…rn)` equals the left fold with `Bind` |
| Choice | `Maybe.Or`: left identity (`None.Or(m) == m`), right identity (`m.Or(None) == m`), associativity. `Result.Or`: associativity, `Success(x).Or(r) == Success(x)` and `Failure(e).Or(r) == r`; it has no right identity, because `Failure(e1).Or(Failure(e2))` is `Failure(e2)`. Both: `OrElse(f) == Or(f())`, and `f` runs only when needed |
| Conversion | `m.ToResult(e).IsSuccess == m.HasValue`; `TryGetValue` agrees with `HasValue` / `Value`; `TryGetError` agrees with `IsFailure` / `Error` |
| Equality and hashing | reflexive, symmetric, transitive; `==`, `!=`, `Equals(T)`, `Equals(object)` agree; equal values have equal hash codes; the hash code is the payload's hash code (pins today's contract, #62) |
| `sync ≡ async` | §5.2, for every asynchronous overload |

## 7. Property-based generation

Requirements: the same inputs on every runtime, no reflection (IL2CPP), reproducible from a failure message.

- `Rng`: SplitMix64, implemented in the kit. `System.Random` is not used because its sequence is not guaranteed across runtimes.
- `Gen<T>` is a delegate `T Gen(Rng)`. Combinators are ordinary generic methods with closed generic arguments at the call site: nothing for IL2CPP to discover at run time. No `MakeGenericMethod`, no expression trees, no attributes that are read by reflection.
- Generators favor edge values (`0`, `±1`, `int.MinValue`, `int.MaxValue`, `""`) and small domains, so counterexamples are small without a shrinker.
- Generated functions are `NamedFunc` values that print as their source text (`x => x * 3 + 1`), and all of them depend on their argument, so "wrong argument" defects are visible.
- `Property.ForAll(gen…, property)`: fixed default seed (`0x4E4F5045`), 200 cases. A failure reports the seed, the case index and the inputs:

  ```
  Property failed at case #17 (seed 0x4E4F5045) for inputs: Failure(e2), x => x ^ -3, x => 2 - x
  ```

- `Property.Check(gen…, property).AssertInputs(checksum)` is the form of a law in `Suite/Laws`. It draws the cases of `ForAll` and returns a report with the number of cases that held and a checksum of the inputs: FNV-1a (64 bits) over the UTF-16 code units of each case's inputs as the failure message prints them, one line per case. `AssertInputs` fails when the property ran fewer cases than the run asked for and, with the default seed, when the checksum differs from the expected one, so a generator that draws other values on one runtime fails there by name, not by luck.
- PR runs are deterministic (fixed seed). The nightly workflow (`.github/workflows/nightly-laws.yml`) runs `Suite/Laws` on .NET with `NOPE_TEST_SEED` (a random seed, or the one given when it is started by hand) and `NOPE_TEST_CASES=5000`. It prints the seed in the log and in the run summary, and fails when fewer or more tests ran than `Suite/Laws` has laws (`dotnet test` passes when its filter matches nothing). A scheduled run that fails opens the issue "Nightly laws: a law failed with a random seed", or reopens it and comments, with the seed, the number of cases, the failing laws and the procedure below; only that job may write issues. With another seed than the default, `AssertInputs` checks the number of cases and prints the seed and the checksum instead of comparing it. To reproduce a run: `NOPE_TEST_SEED=0x… NOPE_TEST_CASES=5000 dotnet test tests/NOPE.Tests.Plain -c Release -f net9.0 --filter "FullyQualifiedName~NOPE.Tests.Suite.Laws."` in `dotnet/`.
- A counterexample from the nightly run becomes a fixed regression case: a `[Test]` next to the law, named after it with the issue number, that calls the property's body with the printed inputs as literals (a generated function as `new NamedFunc<int, int>("x => x * 3 + 1", x => x * 3 + 1)`). The law keeps its default seed and checksum.

FsCheck is not adopted. It needs reflection and FSharp.Core, so it could only run on .NET, which would make the property tests a second, .NET-only test source. If shrinking is ever missed, it can be added to the nightly .NET job without touching the suite.

The prototype's law tests run under IL2CPP unchanged (§11).

## 8. Allocation assertions

```csharp
AllocAssert.Zero(() => _sink = Ok.Map(x => x + 1), "Result.Map (success)");
AllocAssert.Bytes(40, () => _sink = Result.CombineValues(Oks), "Result.CombineValues (an existing array)");   // exact where the runtime counts bytes
AllocAssert.Allocates(() => _sink = Result.CombineValues(Oks), "Result.CombineValues (the array of the values)");
AllocMeasurement measured = AllocAssert.Measured(() => …);   // for recording: allocated or not, and the bytes where they are counted
```

| Runtime | Measurement | Resolution |
|---|---|---|
| .NET (CoreCLR), and Unity 7 on CoreCLR | `GC.GetAllocatedBytesForCurrentThread()` delta | bytes of the calling thread, exact: zero and exact numbers (`CombineValues` of an existing array of three successes: 40 B per call today) |
| Unity Mono, IL2CPP | A `ProfilerRecorder` on the marker `GC.Alloc`, created with `CollectOnlyOnCurrentThread`: one sample per allocation of the calling thread. For the size the profiler counter "GC Allocated In Frame" | allocates / does not allocate, exact for the calling thread; the bytes are those of every thread, so the number of calls that allocate is the smallest of 3 measurements |

**One measurement, on every runtime.** 16 warm-up calls that are not measured (JIT, static lambda caches, pools), then **N = 64 measured calls in a row**, counted by a counter of the calling thread. That is the whole window: there is no second window, no repeat and no tolerance (retry limit: 0), and every measured call counts, so one allocation anywhere in the 64 calls is "allocated". `Zero` and `Allocates` make exactly these 80 calls. Only for the byte number that `Measured` reports on Mono and IL2CPP, calls that allocate are measured two more times (64 calls each), because the byte counter counts every thread; that never changes whether the calls allocate.

What it covers, and what it does not: an allocation that happens at least once in any 64 calls in a row is always seen. A rarer one is seen when one of its allocations falls into the 17th to 80th call of the delegate: an allocation in every 75th call is (call 75), and so is a list that doubles (calls 17, 33 and 65). One that falls outside is not, on any runtime; a test that needs more must make more calls inside its delegate. The kit's self-tests pin this on every runtime (`AllocAssertTests`): `Zero_Fails_OnAStaticListThatGrows`, `Zero_Fails_OnAnAmortisedAllocation` (`List<byte>.Add(1)`), `Zero_Fails_OnAnAllocationInEvery75thCall`, `Zero_Fails_ForOneAllocationInAnyOfTheMeasuredCalls` (each of the calls 17 to 80, and not 16 or 81) and `Zero_Fails_ForAPeriodicAllocation_UpToThePeriodOfTheMeasuredCalls`.

**Why not the recorder of the Unity Test Framework.** `Is.AllocatingGCMemory()` measures with `Recorder.Get("GC.Alloc")` and `FilterToCurrentThread()`. That recorder is filtered to the calling thread, but while another thread of the process allocates it sometimes counts samples of that thread. Measured in Unity 6000.0.85f2 on macOS arm64, 88,680 windows per runtime (no-ops, `new object()` 64 times, and loops of 25 µs to 1.8 ms; half of the windows next to a thread that allocates all the time, one that allocates now and then, or eight thread-pool loops of `Task.Delay(1)`, the other half alone or next to a thread that only calls `GC.Collect()`):

| Runtime | Filtered `Recorder`: windows with a foreign sample | Most in one window | `ProfilerRecorder` of the calling thread: windows that are off |
|---|---:|---:|---:|
| Mono, editor | 13 of 88,680 | 1 | 0 |
| Mono, player | 26 of 88,680 | 1 | 0 |
| IL2CPP, player | 226 of 88,680 | 5 | 0 |

- **Source.** A sample that another thread records while the recorder is enabled. Every one of the 265 windows was measured while another thread allocated; none of the 133,020 windows measured alone or next to the collecting thread has one. It is not the read after `CollectFromAllThreads()` (the count read before that call was the same in every window, and the samples also appear when the filter is never lifted), and not a collection (253 of the 265 windows had none).
- **Size.** In the table above: one sample per window on Mono (up to three elsewhere, see below), up to five on IL2CPP, in up to 2.3% of the windows of one kind (IL2CPP, a single call next to the thread that allocates all the time). It grows with what the other thread allocates. The kit's own comparison (below) measured, until #185, next to a thread that allocated without a pause, 400 windows of 64 calls; two local runs per runtime counted a foreign sample in 27 and 40 windows in the Mono editor, 68 and 82 in a Mono player (once two samples in one window) and 62 and 1 in an IL2CPP player: between 0.25% and 20% of the windows. In the 400 windows measured alone: none, in every run.
- **In CI.** The same comparison in the jobs of commit `347a841` (Linux; windows with a foreign sample, of 400 next to the thread that allocates): 3 in the Mono job on 2022.3.62f2 (once three samples in one window), 3 on 6000.0.85f2, 11 on 6000.6.12f1, 68 in the IL2CPP player, and none in the Mono job on debug C#. In no job a window measured alone has one, and the recorder of `AllocAssert` counted nothing in any of the 4,000 windows. The numbers change from run to run; each job prints its own (the lines `[alloc-census]` of its result file).
- **Where.** Wherever another thread allocates during the measurement, on Mono and on IL2CPP, in the editor and in a player: the Mono jobs and the IL2CPP job of CI. Not on Unity 7 with CoreCLR (local runs, no CI job), which measures with `GC.GetAllocatedBytesForCurrentThread()` and uses no recorder. `NextToAThreadThatAllocates_TheRecorderOfAllocAssertCountsOnlyTheCallingThread` measures the same calls both ways in every Unity run on Mono and IL2CPP, 800 windows alone and 800 next to a thread that allocates while the calls are made (400 until the review of #227), asserts that the recorder of `AllocAssert` counts nothing in any of them and every `new object()`, and that the other thread allocated during at least one of the windows of `AllocAssert` next to it, and writes what the filtered recorder counted into its output, with the collections of each census, the windows of each recorder during which the other thread allocated, and what it allocated in all (the lines `[alloc-census]` of the result file of each job).
- **The other thread keeps pace with the test (#185).** After each call of a measured delegate that the test thread makes, the other thread allocates `byte[48]` after `byte[48]`, at most 1,024 of them, and then only yields its core (`Thread.Yield()`) until the next call; the test thread counts its calls and never waits. `Zero_IsNotDisturbedByAnotherThreadThatAllocates` measures until 100 of its measurements have each seen the other thread allocate, from before the assertion to after it, and fails instead of hanging the test until its timeout (review of #227): as soon as the other thread has ended, when it allocated nothing during 100,000 measurements in a row (10,000,000 with the counter of .NET and CoreCLR, whose measurement takes under 1 µs against about 0.1 ms with the recorder of Unity), and after ten times as many in all: with a fixed 100 measurements, in 2 of 42 jobs of six runs of CI the other thread allocated 890 and 2,225 arrays in all, against 17,000 to 104,000 in the others, and measuring until its first array still left a run with 3,145. While the test thread calls, the other thread allocates all the time, also across the steps between two measurements where the filtered recorder is switched on and off; when the test thread is held up, the other thread stops within 1,024 arrays. Until #185 it allocated without a pause, and a test thread that the runner held up found ever more garbage and collections ahead of it: the Mono editors of 2022.3.62f2 and 6000.6.12f1 have small managed heaps (about 20 and 50 MB, against 1 GB on 6000.0.85f2) and collect every few megabytes, so in 26 runs of CI the census took a median of 11 s and 15 s there (up to 280 s, and three runs failed at NUnit's timeout of 180 s), against 1.3 s on 6000.0.85f2 and 0.3 s in the IL2CPP player, and in a diagnostic run the IL2CPP player, too, once spent 188 s in one window next to that thread. Allocating in bursts with `Thread.Yield()` between them does not bound it: the yield returns at once on a free core, and the census still took 16 s on 6000.6.12f1. A bound of 64 arrays per call was as fast as 1,024, but the other thread then stopped between two measurements, and in the Mono jobs the filtered recorder counted a foreign sample in none of the 400 windows in 13 of 15 censuses (3 at most); with 1,024 and 400 windows, in ten runs of CI the census test took 0.7 to 3.0 s in every Mono job and 0.2 to 0.4 s in the IL2CPP players, and the filtered recorder counted a foreign sample in 0 to 16 of 400 windows in the Mono jobs (fewer than before on 2022.3.62f2 and 6000.6.12f1: 0 to 3 and 0 to 16, against 0 to 9 and 2 to 34 then, and none at all in 3 of the 10 runs on 2022.3.62f2) and in 1 to 107 in the IL2CPP players; the recorder of `AllocAssert`, in none. Since the review of #227 the census has 800 windows, for more foreign samples per run where they are rare; PR #227 has the numbers.

An assertion on the filtered recorder therefore has to tolerate or repeat. The first version of this kit repeated a measurement with fewer samples than calls, up to 24 times, after a new warm-up each time, and took the first one without a sample: an allocation in every 75th call, a list that doubles and `List<byte>.Add(1)` all passed it (the review of PR #156). No rule on that recorder separates one foreign sample from one real allocation in 75 calls, so the kit does not use it.

The suite (#72) asserts exact bytes on .NET and "nothing" or "something" in Unity, and records the Unity bytes in [allocation-baseline.md](allocation-baseline.md). How a case is written: [README.md](README.md#the-allocation-suite).

Four things the prototype taught, all of which are part of the design:

1. **Canary.** A zero-allocation assertion passes trivially where the runtime cannot record allocations. `AllocAssert.Zero` therefore first proves, once per run, that a known allocation (`new object()`) *is* detected, and fails loudly otherwise. The canary passes in the Unity 6000.3 editor, the Unity 7 editor and the IL2CPP development player. In a non-development IL2CPP player it fails every allocation test with "the canary was expected to allocate, but no allocation was recorded", which is the intended result there.
2. **Editor code optimization.** In batch mode the editor compiles scripts in Debug mode by default (`/optimize-`). Async state machines are then classes, and every asynchronous call that enters one allocates. `Map` over a completed UniTask failed its zero assertion on Mono until the run used `-releaseCodeOptimization` (24/25 → 25/25). Optimized allocation assertions require release code optimization. Where the option cannot be passed, `-optimize+` as an additional compiler argument does the same for the compiler: the Mono jobs of CI use it, because `game-ci/unity-test-runner` always passes `-debugCodeOptimization` ([README.md](README.md#the-allocation-suite), runner configuration). `AllocAssert.OptimizedCode` says which code runs, with two probes that must agree after the canary: an `async` method that completes synchronously allocates nothing, and its state machine is a struct in the metadata. If they disagree it throws, so nothing can take "not known" for "optimized". Unoptimized code fails every allocation test, except in a Unity Mono run that says it is unoptimized on purpose (the define `NOPE_DEBUG_CODE`: the debug job of CI, `scripts/test-mono --debug-code`), where the cases assert their debug C# expectations (`On.MonoDebug`, #162) and the suite fails if the code is optimized after all.
3. **IL2CPP test players compile C# in Debug mode.** The test player that the Unity Test Framework builds is a development build, and its scripts are compiled with `/optimize-` and `DEBUG`, also when the editor runs with `-releaseCodeOptimization`. The synchronous zero assertions pass there, the asynchronous one fails for the reason in point 2. **Fix:** add `-optimize+` to the *Additional Compiler Arguments* of the Standalone player settings (`PlayerSettings.SetAdditionalCompilerArguments`). The compiler response file of the player scripts then ends with `/optimize- -optimize+`, the last option wins, and the IL2CPP player passes every allocation test, including the asynchronous one (§11).
4. **A non-development player is not an alternative, and `System.GC` is not a measurement on IL2CPP.** Measured in Unity 6000.0.85f2 IL2CPP players (macOS arm64):

   | | Development player | Non-development player |
   |---|---|---|
   | C# compile of the player scripts | `/optimize-` (`/optimize- -optimize+` with the fix of point 3) | `/optimize+` |
   | `Recorder.Get("GC.Alloc")`, used by `Is.AllocatingGCMemory()` | 64 samples for 64 objects | valid, but 0 samples |
   | `ProfilerRecorder` on the marker `GC.Alloc` (what `AllocAssert` uses) | 64 samples for 64 objects | no sample: the canary fails, and with it every allocation test |
   | `ProfilerRecorder`, "GC Allocated In Frame" | valid, in bytes: 1,024 for 64 objects | not valid |
   | `GC.GetAllocatedBytesForCurrentThread()` | aborts the process (SIGTRAP) | aborts the process |
   | `GC.GetTotalMemory(false)` delta for 64 objects | 0 | 0 |
   | Builds with test assemblies | yes | only without `com.unity.inputsystem` 1.20.0, whose test hooks need a development build |

   So allocation tests run in development players with `-optimize+`. The byte counter of `ProfilerRecorder` ("GC Allocated In Frame") gives the size of an allocation on Mono and IL2CPP as well; #72 records it per runtime. It counts every thread, so the suite does not assert it: in Unity a case asserts only whether the calling thread allocated (`ProfilerRecorderOptions.CollectOnlyOnCurrentThread` on `GC.Alloc`), and `AllocAssert.MeasureOnce` forces `Allocated = false` and `TotalBytes = 0` when the byte counter is available (or `-1` otherwise) whenever that current-thread recorder records 0 samples. That keeps cross-thread bytes (such as the 360 B per 64 calls seen on `List<byte>.Add` on the Awaitable Mono job) from flaking true zero-allocation assertions (0 allocation flakes across 10 consecutive `develop` Unity CI runs, #163; we continue to watch). In `AllocAssertTests.NextToAThreadThatAllocates_TheRecorderOfAllocAssertCountsOnlyTheCallingThread`, the noise census compares `AllocAssert` and `Recorder.Get("GC.Alloc")` in alternating windows of the same `Busy` delegate rather than nesting both on the same calls: alternating 800 windows against the same continuous `Neighbour` thread keeps each recorder's setup isolated while exposing both to the same background allocation pressure, and `Census` counts and reports how many windows of each saw the neighbour allocate (`alongside` and `filteredAlongside`, asserting `alongside > 0`, #163).

Scope of the allocation suite (#72): every public member, one case per path: the synchronous overloads with non-capturing callbacks, the asynchronous overloads on already completed inputs, and one pending input per family and flavor (.NET only, a baseline). The numbers asserted are **today's** numbers, as regression guards; they are listed in [allocation-baseline.md](allocation-baseline.md). Budgets are #41's decision; this suite is how they will be enforced.

## 9. API → test coverage

`dotnet/tools/ApiCoverage` (Mono.Cecil) lists every public method, property accessor and operator of the runtime assembly and searches the IL of the test assembly for a reference to it (`call`, `callvirt`, `newobj`, `ldftn`; generic instantiations are resolved to their definitions; compiler-generated lambda classes are scanned too; a `constrained.` call of an `Object` method on a struct, such as `maybe.GetHashCode()`, counts for the struct's override).

- It runs once per flavor. `NOPE.TestKit`, `NOPE.Tests.Suite.Kit` and `NOPE.Tests.Suite.Allocation` do not count as test code.
- Any unreferenced member fails the build and is printed with its full signature.
- Exemptions live in a text file, one signature per line with an issue number.

On the legacy suite the scan reports 168 of 202 members referenced (the 34 others are listed in the audit) and 0 of 121 for the `Awaitable` build. The audit's scan reported 166 and 36: it did not yet count constrained calls, and missed the legacy tests' calls of `GetHashCode()` on `Result` and `Maybe`.

A reference is not an assertion. The scan guarantees that no overload is forgotten; the mutation-score gate guarantees that referenced code is actually checked. The scan reads the compiled assembly rather than `PublicAPI.Shipped.txt`, so it cannot drift from the code; the public API analyzer of #42 remains the gate for *changes* to the surface.

## 10. CI gates

All gates run in the .NET job of #42 unless the last column says otherwise. "Baseline" is the value on `develop` today; a gate starts at its baseline when #63 lands and is raised by each area PR. Lowering a threshold needs the label `ratchet-loosening` on the PR, which only the maintainer adds (the check *Ratchet* fails without it; CONTRIBUTING.md, "Test suite gates").

| # | Gate | Baseline | Final threshold | Where |
|---:|---|---|---|---|
| 1 | Tests pass: no-define, UniTask and `Awaitable` builds | 429 pass (UniTask only) | all pass, three builds | .NET |
| 2 | Mutants (Stryker.NET, level `Complete`), UniTask build | 72.4% killed | **no survivor outside the allowlist**; the allowlist holds at most 5% of the tested mutants of the build and 10% of those of one runtime file (score ≥ 95% / ≥ 90%) | .NET |
| 3 | Mutants, `Awaitable` build | not measurable | as gate 2 | .NET |
| 4 | Line / branch coverage (coverlet), each build | 77.6% / 60.8% | **≥ 99% / ≥ 95%** | .NET |
| 5 | Public members without a test reference, each flavor | 34 / 121 | **0** | .NET |
| 6 | Flavor parity: every `X_UniTask_Y` test has an `X_Awaitable_Y` twin and vice versa, except names in a reviewed exceptions file | not applicable | 0 unmatched | .NET (`--list-tests` of both builds) |
| 7 | Banned APIs in `Assets/Tests/Suite` (§3) | legacy tests: 142 calls (79 `UniTask.Yield`, 43 `UniTask.Delay`, 11 `DelayFrame`, 5 `Task.Delay`, 4 `UniTask.Run`), 132 `async Task` tests, 103 `[UnityTest]`s | 0 | .NET (`BannedApiAnalyzers`, plus a check for `async` test and lifecycle (`[SetUp]`/`[TearDown]`/`[OneTimeSetUp]`/`[OneTimeTearDown]`) methods and `[UnityTest]`/`[UnitySetUp]`/`[UnityTearDown]` outside `UnitySmoke/`) |
| 8 | `[Ignore]`, `[Explicit]`, `[Platform]`, `[TestCase(..., ExcludePlatform/IncludePlatform = ...)]`, `Assert.Ignore`, `Assert.Inconclusive` and `Assume.That` must carry `#<issue>` in their reason/message, and `[UnityPlatform]` (which has no `Reason` property) must carry `#<issue>` in a comment on the attribute's line or the line directly above it; every cited issue must be open | 0 uses | 0 violations | .NET (script) |
| 9 | Unobserved exceptions: a suite fixture subscribes to `UniTaskScheduler.UnobservedTaskException`, `TaskScheduler.UnobservedTaskException` and, in the .NET `Awaitable` build, the double's `UnobservedAwaitable` (§5.5), forces finalization at the end, and fails if any was reported (details below) | fails today (#54) | 0 | every runtime; a faulted `Awaitable` only on .NET, because Unity reports nothing (README, gate 9, lists what the gate does not see) |
| 10 | Test-set equality: the set of test names executed on each Unity target equals the .NET set, except tests in the categories `DotnetOnly` / `UnityOnly` | – | equal | Unity jobs (#43) compare their NUnit XML with the list from the .NET job |
| 11 | Unity runs green: Mono, IL2CPP player, Unity 7 editor and player, each with UniTask and `Awaitable`. The run must contain the Unity smoke set (§3) | 424–429 of 429, UniTask only; no smoke set | all pass, both flavors; the smoke tests of the flavor are among the executed tests | Unity jobs (#43) |
| 12 | Allocation suite | none | passes on .NET (bytes), on Unity with optimized C# (editor: `-releaseCodeOptimization`; players: `-optimize+`, §8), and on Unity Mono debug C# against its debug expectations (`On.MonoDebug`, #162) | .NET + Unity jobs |
| 13 | Behavior mutants (the audit's 72 plus those added per area; anchor-scoped matching, below) | 38 / 72 killed | all killed | .NET, nightly and on PRs that touch `Assets/Tests/TestKit` (`NOPE.Tools.Tests` checks every entry on every PR) |
| 14 | Every file and folder under `Assets/Tests` has a `.meta`, and no `.meta` is orphaned | – | 0 violations | .NET (script) |
| 15 | Stripped players and code size (#83): NOPE as a game installs it (its package; a `link.xml` that never names it), every head-to-head scenario, through NOPE's synchronous and UniTask APIs, in Unity 6000.0.85f2 players (Mono at managed stripping Disabled, Minimal and High; IL2CPP at Minimal and High), and in the stripped players also through Awaitable, with NOPE's Unity adapters run once each (#224), and what NOPE adds to an IL2CPP player (sections and code, with the UniTask backend and with both backends, at Minimal and High) against `docs/testing/code-size-budget.json`. The package has no dependencies, no linker file and no linker-root attribute (`release.py package-check`) | the budget, recorded from #83's own run | every player passes with each family's checksum; no delta more than 10% above its reference, and no reference more than 2% above its delta | `.github/workflows/code-size.yml` (the check *Code size and stripped players*; dotnet/benchmarks/HeadToHead/README.md, "The code-size gate") |

Notes on the thresholds:

- **Gates 2 and 3 are a list, not a percentage.** A percentage alone can be met with all survivors in one overload (three survivors in one arity of `Result.Combine.Async.cs` would still be 91.7% for that file). So every mutant that survives or has no coverage must be on a committed allowlist with the file, the mutator, the original and the mutated text, and the reason why it is equivalent (for example: reordering two independent checks). A survivor that is not on the list fails the gate, and so does a list entry that no longer matches a survivor. The percentages limit how long the list may get. Until the last area lands, the gate is the ratchet: no runtime file and build region below its baseline.
- **Permanent Unity-only regions (#150, #161).** `Packages/Unity-NOPE/Runtime/Core/Maybe/Maybe.Alive.cs` and `MaybeAliveExtensions.cs` contain internal `#if UNITY_5_3_OR_NEWER` blocks that wrap `UnityEngine.Object` lifetime checks and cannot compile on .NET. They are permanently exempt from `docs/testing/measurement-exclusions.txt` (which holds only temporary exclusions tied to an open issue) and are covered instead by Unity CI `UnityOnly` EditMode/PlayMode tests. `dotnet/tools/ApiCoverage/BuildRegions.cs` (`UnityRegionAllowedFiles`) allowlists those two files and forbids `public` declarations inside `#if UNITY_5_3_OR_NEWER`; both `ApiCoverage` and `check_suite_sources.py exclusions` reject `#if`/`#elif UNITY_5_3_OR_NEWER` in any other runtime file, and *Ratchet* (`check_ratchet.py`) fails any addition to `UnityRegionAllowedFiles` or removal of its guard without `ratchet-loosening`.
- **Gate 5 can be met by a trivial call**, because a reference is not an assertion (§9). It exists to make a forgotten overload visible on the day it is added. Gates 2, 3 and 13 are the backstop: a call that asserts nothing leaves the mutants of that overload alive.
- **Gate 9 must see what the finalizer thread reports.** In Unity, UniTask posts an unobserved exception from the finalizer thread to the main thread (`UniTaskScheduler.DispatchUnityMainThread`, default `true`), so it would arrive frames after a synchronous check, and it drops unobserved cancellations (`PropagateOperationCanceledException`, default `false`). For the duration of the run the fixture sets `DispatchUnityMainThread = false` and `PropagateOperationCanceledException = true`, and restores both at the end. The handler then runs on the finalizer thread, inside `GC.WaitForPendingFinalizers()`, and writes to a thread-safe list. At the end the fixture runs `GC.Collect(); GC.WaitForPendingFinalizers();` twice and fails if the list is not empty. #63 must show a seeded leak failing the run on .NET, Unity Mono, the IL2CPP player and Unity 7. If a runtime does not finalize the leaked source at that point, the check for that runtime moves into a last `[UnityTest]` that yields frames before it looks. #73 requires the seeded-leak evidence from the IL2CPP player, not only from .NET. The gate is blind where no runtime reports: a faulted `Awaitable` in Unity, a dropped cancellation, a fault after the teardown, a faulted task still referenced at the teardown; the README section on gate 9 lists them. In Unity, an `Awaitable` overload that does not await a callback's task is caught only by the drivers ("completed before the callback's task completed (not awaited)"), which is one more reason to give every `Awaitable` family its matrix.
- The whole Stryker run takes 13 s for the legacy suite (679 mutants, 429 tests). The new suite is faster per test, so mutation testing runs on every PR that touches `Packages/Unity-NOPE/Runtime` or `Assets/Tests`, not only nightly.
- Gate 10 is what would have caught the legacy suite's largest defect: 215 tests that no runner ever compiled.
- **Gate 13 searches each mutant's `old` text only inside its anchored member (#195).** Both `BehaviorMutants --check` and mutant application delimit each member body with `.github/scripts/cs_source.py` (which handles strings, verbatim, interpolated and raw strings, char literals, comments and preprocessor directives, as well as the `#if` / `#else` split headers of `#82`'s fast path). When an entry has a non-empty `anchor`, `anchor` must match uniquely in the file, and `old` is searched only from the end of `anchor` to the end of that anchored member's body, outside comments and directives and without straddling trivia (so replacement never deletes a comment or `#else`/`#endif` line):
  - a match only outside the anchored member (for example in a later overload or a `…Core` helper below a fast-path entry) is a stale-mutant error;
  - more than one match in scope (inside the anchored member, or across the file when `anchor` is empty) is an error unless the entry sets the optional 1-based integer `"occurrence"` field to pick one; setting `"occurrence"` when `old` occurs only once, or to an out-of-range or non-positive value, is also an error;
  - the catalogue's `legacy` column was dropped in #195 once all legacy tests were removed (synchronous `ResultTests` in #64, factory `ResultTests` in #69, remaining asynchronous `ResultTests` in #65, and `MaybeTests` in #67/#68/#70); `docs/testing/audit.md` §4 preserves the 1.4.1 audit's 38/72 legacy baseline.

Wiring: gates 1–8, 13 and 14 are additions to `.github/workflows/dotnet-ci.yml` and `dotnet/` (owned by #42); gates 9–12 need the Unity jobs of #43 to run both flavors, compile optimized C# (§8), and publish their NUnit XML. Both proposals are posted on #42 and #43; #73 implements the wiring together with those owners. Step 1 of #73 wired gates 1 to 11 and 14 at the baseline of the day, as a ratchet; [README.md, "Gates"](README.md#gates) lists the jobs, the files and what is not covered yet (Unity 7). Gates 12 and 13 are step 2.

## 11. Prototype evidence

The prototype is the kit of §5 (`Outcome`, `Probe`, `Trace`, `Failures`, `Gen`, `Property`, `AllocAssert`, `Expect`, `Describe`, both flavor kits with the `Unary` driver), the `Awaitable` double, the API scan, the behavior-mutant runner, and 57 tests in the UniTask build: 15 law tests, the `Map` pending test and 201-case matrix, 3 `Tap` tests (awaited, fault, off-path), 7 allocation tests and 30 contract probes (17 flavor-neutral, 13 for UniTask). The `Awaitable` build has 49: 7 flavor probes instead of 13, and one `Tap` test and one allocation test fewer. About 2,800 lines in total. Two probes per flavor were added after the review of this document (X7 of the contract); before that the counts were 55 and 47.

#63 turned these sources into the kit, the suite and the tools; [README.md](README.md) has the commands. The prototype itself is in the history of #52 only.

| Runtime | UniTask build | `Awaitable` build |
|---|---|---|
| .NET 9 (CoreCLR), `dotnet test` | 57 / 57 | 49 / 49 (behavioral double) |
| Unity 6000.0.85f2 Mono, editor PlayMode, `-releaseCodeOptimization` | 57 / 57 | 49 / 49 (`UnityEngine.Awaitable`) |
| Unity 6000.3.30f1 Mono, editor PlayMode, `-releaseCodeOptimization` | 57 / 57 | 49 / 49 (`UnityEngine.Awaitable`) |
| Unity 6000.0.85f2 IL2CPP, standalone player (macOS arm64), runner of PR #57 unchanged, `-optimize+` (§8) | 57 / 57 | 49 / 49 (`UnityEngine.Awaitable`) |
| Unity 7000.0.0a23 CoreCLR (.NET 10.0.10), editor PlayMode, `-releaseCodeOptimization` | 57 / 57 | 49 / 49 (`UnityEngine.Awaitable`) |

Each build has one runtime-specific test (the byte budget exists only on .NET, the probe for destroyed `UnityEngine.Object`s only in Unity), which is why the totals are equal. The Unity 7 player was not run in phase 1.

Without the two build settings of §8 the only failures are allocation tests: on Mono without `-releaseCodeOptimization`, and in the IL2CPP player without `-optimize+`, `Map_UniTask_CompletedSource_SyncSelector_DoesNotAllocate` fails because Debug IL allocates the state machine.

What the three examples the task asked for show:

| Example | Test | Result |
|---|---|---|
| Deterministic pending source | `Map_*_PendingSource_RunsTheSelectorOnlyAfterTheSourceCompletes` (§3) | passes in every cell above |
| Law test | `ResultLawTests` / `MaybeLawTests`: functor, monad, equality and hash laws, 200 generated cases each | passes in every cell above, including IL2CPP |
| Allocation assertion | `ResultAllocationTests`: canary, `Map` / `Bind` / `Match` / `Ensure` zero, `Map` over a completed UniTask zero, `MapSafe` allocates | passes in every cell above |

Other results worth recording:

- This was the first time any `Awaitable` overload of NOPE was executed by a test, on any runtime.
- The generic-heavy kit (`Outcome<Result<int, string>>`, four-parameter generic drivers, `Gen<T>` delegates) needs no IL2CPP-specific code.
- The same sources compile with Unity's NUnit 3.5 and NUnit 3.14, and with C# 9.
- Unity 7000.0.0a23 needs UniTask 2.5.11 (2.5.10's editor assembly does not compile there); PR #57 already bumps it.
- The matrix found no defect in `Result.Map`. The contract probes confirmed five behaviors that became issues #58–#62. The review of this document found a sixth (#78, X7), which the prototype had missed for two reasons: the prototype compares canceled outcomes by kind only, and its double did not keep the exception instance.

## 12. Migration and issues

The old suite is replaced area by area, never all at once:

1. #63 adds the kit, the tools and the gates' measurement side. Legacy tests keep running next to the new ones in the same assembly.
2. Each area PR adds the new tests for its runtime files and deletes the legacy files it replaces **in the same PR**. It must show, with the Stryker report, that the mutation score of those runtime files is at or above the target and not below the value before the PR, in both flavors.
3. Each area PR raises the thresholds of gates 2–5 to the new measured values (ratchet).
4. When the last legacy file is gone, #73 sets the final thresholds and turns gate 7 on for the whole test tree.

| Order | Issue | Area | Depends on | Mutation-score target for the files in scope |
|---:|---|---|---|---|
| 1 | #63 | Test infrastructure core: kit, nine drivers in both flavors, `Awaitable` double, API scan, mutation and behavior-mutant tooling, baseline file | PR #50, PR #57 | kit itself ≥ 90% (Stryker on the kit, kit self-tests only); runtime score not below 72.4% |
| 2 | #64 | `Result`, synchronous, and the `Result` type (30 members) | #63 | 100%: `Result.cs` (66.7% today) and the synchronous regions of 13 `ResultExtensions.*` files |
| 2 | #67 | `Maybe`, synchronous, and the `Maybe` type (26 members) | #63 | 100%: `Maybe.cs` (78.9% today) and the synchronous regions of the `Maybe` files outside collections and LINQ |
| 2 | #69 | `Combine` / `CombineValues` and the factories, synchronous and both flavors (15 + 13 + 13 members) | #63 | ≥ 95% for both `Combine` files (0% today); factories stay at 100% |
| 2 | #70 | `Maybe` collections and LINQ operators, synchronous and both flavors (10 + 26 + 26 members) | #63 | ≥ 95% per file and build (asynchronous collections are at 64% today) |
| 2 | #71 | Laws and properties | #63 | no file of its own: the law tests alone kill 17 listed behavior mutants; overall score not lower |
| 2 | #72 | Allocation suite | #63, #43 | excluded from the score; instead ≥ 8 seeded allocation regressions must be detected |
| 2, then last | #73 | CI gates (step 1: baseline ratchet; step 2: final thresholds) | #63, #42, #43; step 2 after all others | enforces ≥ 95% per build and ≥ 90% per runtime file |
| 3 | #65 | `Result`, asynchronous, UniTask (46 overloads) | #64 | ≥ 95% per file, UniTask regions (`Match` 53.8%, `TapSafe` 62.5%, `Tap` 75.0% today) |
| 3 | #68 | `Maybe`, asynchronous, both flavors (36 + 36 overloads) | #67 | ≥ 95% per file, in each build |
| 4 | #66 | `Result`, asynchronous, `Awaitable` (46 overloads) | #65 | ≥ 95% per file, `Awaitable` build (not measurable today) |

Every area issue also lists the behavior mutants it has to kill (all 34 survivors of the audit are assigned), the behavior mutants it has to add, the public members the API scan must find, and the legacy files it deletes (all 46 are assigned).

Issues with the same order number can be worked on in parallel.

## 13. Open points

1. **Allocation tests in players.** Solved for the IL2CPP player in the prototype (§8, point 3). Still to do: apply `-optimize+` for the test build only, from the runner (#43); confirm the same for the Mono player and the Unity 7 players (#72).
2. **Both defines together** (#46). The suite is written so that it compiles with both; it cannot be run that way until the runtime compiles.
3. **Unity 2022.3** has no `Awaitable`; there the suite runs the UniTask build only.
4. **`Awaitable` double.** PR #50 documents `UnityEngine.Stubs` as compile-only. Decided on #42: the double is a second project next to the stub, and the stub stays for the public API gate.
5. **The contract outside `Result.Map`** was read from source and probed selectively. The area issues run the matrix over every family; any difference is handled as a finding against the contract. The first such finding came from the review of this document: X7 (#78).
6. **Cross-thread completion** is covered only by the Unity smoke set (§3). The deterministic suite cannot show a context capture or a thread switch, because it completes every source on the test thread.
