# Testing

Part of #52: the audit of the 1.4.1 test suite, the design of its replacement, and (since #63) the kit and the tools it is built with.

| Document | What it answers |
|---|---|
| [audit.md](audit.md) | How good is the current suite? Coverage, mutation score, defect classes with counts, a verdict per file. |
| [behavior-contract.md](behavior-contract.md) | What does the public API do today? Shared rules per method family and the explicit exceptions. New tests assert sentences of this document. |
| [test-architecture.md](test-architecture.md) | How is the new suite built? One test source for .NET, Mono, IL2CPP and Unity 7; deterministic asynchronous tests; laws and properties; allocation assertions; CI gates; the implementation plan. |
| [behavior-mutants.json](behavior-mutants.json) | The 72 hand-written behavior mutants of the audit, and those added since (field `added`), as data: id, file, build region, anchor, replacement, and the result of the legacy tests and of the suite. |
| [baseline.json](baseline.json) | Today's numbers per runtime file and build region: mutation score, line and branch coverage, public members without a test reference. Written by a tool, one entry per line. #73 turns it into gates. |

## Where things are

| Path | What |
|---|---|
| `Assets/Tests/TestKit/` | The kit, namespace `NOPE.TestKit`: manual sources, probes, `Outcome`, `Trace`, the nine drivers in both flavors, generators, `AllocAssert`. No tests. |
| `Assets/Tests/Suite/` | The new suite: `Kit/` (self-tests of the kit), `Result/`, `Laws/`, `Allocation/`, `Contract/`, `UnitySmoke/` (Unity only), and `UnobservedExceptionFixture.cs` (gate 9). |
| `Assets/Tests/MaybeTests/` | The legacy tests, deleted area by area (test-architecture.md §12). `ResultTests/` was deleted by #65. |
| `dotnet/tests/` | `NOPE.Tests` (UniTask, plus legacy), `NOPE.Tests.Awaitable` (against the `Awaitable` double), `NOPE.Tests.Plain` (no defines), `NOPE.TestKit` + `NOPE.TestKit.Tests` (the kit as an assembly of its own, for mutation testing). |
| `dotnet/src/UnityEngine.AwaitableDouble/` | The behavioral double of `UnityEngine.Awaitable` (test-architecture.md §5.5). The compile-only stub `UnityEngine.Stubs` stays for the public API gate. |
| `dotnet/tools/` | `ApiCoverage`, `Measure` (coverage, mutation, baseline), `BehaviorMutants`, `FlavorTwins`, and their tests (`NOPE.Tools.Tests`). |
| `dotnet/tests/NOPE.Analyzers.Tests*` | The tests of the package's analyzers (#146), three projects with the same sources: the shipped DLL on the compilers of Unity 2022.3 (Roslyn 3.8.0), 6000.x (4.3.1) and 7 (5.6.0). They are not part of `Assets/Tests/Suite` and do not run in Unity: they drive the compiler API. ([dotnet/README.md](../../dotnet/README.md#the-analyzers-of-the-package)) |
| `Assets/Tests/AnalyzerProbe/` | Assemblies that Unity compiles so that CI can read the analyzers' diagnostics in each Unity version's log ([ci-unity.md](../ci-unity.md#analyzer-probe)). |

## Writing a test with the kit

Every asynchronous test is a plain synchronous `[Test] public void`: the test holds the pending inputs, completes them itself and reads the outcome through the awaiter. Nothing waits for a frame, a thread or a clock, so the same file means the same thing on .NET, Mono, IL2CPP and Unity 7.

Rules (test-architecture.md §3; the banned-API gate of #73 enforces them):

- No `async` test methods, no `[UnityTest]` (except `Suite/UnitySmoke`), no `Assert.ThrowsAsync`.
- No `UniTask.Yield` / `Delay` / `DelayFrame` / `Run`, no `Awaitable.NextFrameAsync` / `WaitForSecondsAsync`, no `Task.Delay`, `Thread.Sleep`, `Stopwatch`, `DateTime.Now`, `System.Random`.
- Only NUnit API that Unity's NUnit 3.5 has (`Assert.That`, `Assert.Throws`, `CollectionAssert`), C# 9.
- Names: `Family_Flavor_Scenario`, flavor `UniTask` or `Awaitable`, none for synchronous tests. Every `_UniTask` test has an `_Awaitable` twin.
- `[Ignore]`, `[Explicit]`, `Assert.Ignore`, `Assert.Inconclusive` carry `#<issue>` in their reason.

### A pending input, step by step

```csharp
[Test]
public void Map_UniTask_PendingReceiver_RunsTheSelectorOnlyAfterTheReceiverCompletes()
{
    var receiver = new ManualUniTask<Result<int, string>>();   // pending until the test completes it
    var trace = new Trace();

    var probe = UniTaskProbe.Observe(() => receiver.Task.Map(x => { trace.Add("selector", x); return x + 1; }));

    Assert.That(probe.IsPending, Is.True, "Map completed before its receiver");
    Assert.That(trace.Count, Is.EqualTo(0), "the selector ran before the receiver completed");

    receiver.SetResult(Result<int, string>.Success(41));

    Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
    Assert.That(trace.ToString(), Is.EqualTo("[selector(41)]"));
    Assert.That(receiver.AwaitCount, Is.EqualTo(1));          // a second await throws (rule A5)
}
```

`ManualUniTask` and `ManualAwaitable` (and their non-generic forms) have `Completed(v)`, `Faulted(e)` and `Canceled(token)` for inputs that are already done. Cancel with a named token (`CancelTokens.Create("…")`): `Outcome` compares two cancellations by their token, so a lost or replaced token fails, and the message names the token.

### The matrix: `sync ≡ async`

For a method family, one driver call compares every asynchronous overload with the synchronous one over every state of every input (completed, pending, faulted, canceled, throwing before it returns a task):

```csharp
UniTaskEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
    "Result.Map", Receivers, x => x * 2 + 1,
    (r, f) => r.Map(f),   // Result,          Func<int, int>          (the reference)
    (r, f) => r.Map(f),   // Result,          Func<int, UniTask<int>>
    (r, f) => r.Map(f),   // UniTask<Result>, Func<int, int>
    (r, f) => r.Map(f));  // UniTask<Result>, Func<int, UniTask<int>>
```

The drivers are `Unary`, `UnaryAction`, `Nullary`, `NullaryAction`, `Binary`, `Chain`, `Inputs` (and `InputArray`), `Factory` and `Sequence`, in `UniTaskEquivalence` and `AwaitableEquivalence` (test-architecture.md §5.3). A known difference from the synchronous reference is passed as data with its issue, for example `Deviation.SynchronousThrow(58, "X1: …")`. A declared deviation that does not occur fails the test, so fixing the issue forces the test to change.

`AwaitableEquivalence.cs` and the `Awaitable*` files in `Suite/Kit` and `Suite/Contract` are generated from their UniTask files. Change the UniTask file and run `dotnet run -c Release --project dotnet/tools/FlavorTwins -- write`; `NOPE.Tools.Tests` fails when a twin is out of date.

### Laws, allocations, contract

- Laws: `Property.Check(LawInputs.ResultIntStr, Gens.IntFunc, (r, f) => Expect.Equal(r.Map(f.Invoke), …)).AssertInputs(0x…UL)`, one test per law in `Suite/Laws`, named after the law. Fixed seed, 200 cases; a failure prints the seed, the case index and the inputs, with functions as source text. `AssertInputs` checks the number of cases and a checksum of the inputs, so every runtime must draw the same cases; after a deliberate generator change, the failure message gives the new checksum. `NOPE_TEST_SEED` (`0x…` or decimal) and `NOPE_TEST_CASES` change the run; the nightly workflow uses a random seed and 5,000 cases (test-architecture.md §7, including how a counterexample becomes a regression case).
- Allocations: `AllocAssert.Zero(() => _sink = Ok.Map(x => x + 1), "Result.Map (success)")`. A canary first proves that the runtime records allocations. Tests that call `RequireOptimizedCode(issue)` are skipped, naming the issue, without optimized C# (not inconclusive: the Unity Test Framework counts that as a failure). Put them in `Suite/Allocation` (namespace `NOPE.Tests.Suite.Allocation`), which does not count toward the runtime's numbers (API scan, coverage, mutation score, behavior mutants): any change that allocates fails them, whatever it does.
- Contract: a behavior that differs from the shared rules is an explicit exception (behavior-contract.md §8). Its test is in `Suite/Contract/ExplicitExceptionTests.cs`, named `X<n>_…_Issue<issue>`.

## Running the tests

In `dotnet/`:

```sh
dotnet test NOPE.sln -c Release                          # every test project, net8.0 and net9.0
dotnet test tests/NOPE.Tests -c Release -f net9.0        # one build
```

Unity (the scripts of #43; each runs the whole test assembly):

```sh
scripts/test-mono                                        # Unity 6000.0 Mono, editor, UniTask
scripts/test-mono --awaitable                            # the same with NOPE_AWAITABLE alone
scripts/test-il2cpp [--awaitable]                        # IL2CPP standalone player
scripts/test-coreclr [--awaitable]                       # Unity 7 CoreCLR editor
scripts/test-il2cpp --editor 7000.0.0a23 --backend CoreCLR [--awaitable]   # Unity 7 CoreCLR player
```

### The unobserved-exception fixture (gate 9)

`UnobservedExceptionFixture` fails the run when a task fault or a UniTask cancellation was reported as unobserved. It listens to `TaskScheduler.UnobservedTaskException`, to `UniTaskScheduler.UnobservedTaskException` where UniTask is compiled, and in the .NET `Awaitable` build to the double's `UnobservedAwaitable.UnobservedException`: the fault of an `async` `Awaitable` method that nobody read (test-architecture.md §5.5). `Suite/Kit/AwaitableDoubleReportTests.cs` (`DotnetOnly`) pins what the double reports: such a fault once; not a fault that was read, a cancellation, or a fault the kit set on an input. A report is only stored when it arrives; the teardown prints the first 20 and the total, so a mass leak fails the run quickly.

An input that the code under test is right not to await (the fallback of `Or` after a success, the second task of `Combine` after a failure) must be a kit source when it faults: `ManualUniTask`, `ManualAwaitable` or their `Faulted(…)`. The task of a real `async` method that faults is reported when it is dropped, in every channel above, even though the library was right to drop it.

The evidence that it sees a leak is `Suite/SeededLeak.cs`, compiled only with `NOPE_SEEDED_LEAK`. With it, every run must fail: with three reports where UniTask is compiled (a faulted `Task`, a faulted `UniTask`, a canceled `UniTask` that was forgotten), with two in the .NET `Awaitable` build (the faulted `Task` and a faulted `Awaitable`), with one in the .NET build without either (the faulted `Task`):

```sh
dotnet test tests/NOPE.Tests -c Release -f net9.0 -p:NopeSeededLeak=true             # in dotnet/; 3 reports
dotnet test tests/NOPE.Tests.Awaitable -c Release -f net9.0 -p:NopeSeededLeak=true   # 2 reports
dotnet test tests/NOPE.Tests.Plain -c Release -f net9.0 -p:NopeSeededLeak=true       # 1 report
scripts/test-mono --defines "NOPE_UNITASK;NOPE_SEEDED_LEAK"
scripts/test-il2cpp --defines "NOPE_UNITASK;NOPE_SEEDED_LEAK"
scripts/test-coreclr --defines "NOPE_UNITASK;NOPE_SEEDED_LEAK"
```

What the gate does not see. A run with one of these leaks is green and prints `0 unobserved exception(s)`:

| Leak | Why |
|---|---|
| A faulted `Awaitable` in Unity, dropped by a test or by a library overload that does not await a callback's task (the #54 defect) | `UnityEngine.Awaitable` reports nothing. The .NET `Awaitable` build reports it through the double. In Unity, the drivers' check "completed before the callback's task completed (not awaited)" is the only guard, so every `Awaitable` family needs its matrix. |
| A canceled `UniTask` or `Awaitable` that is dropped without `Forget` | No runtime reports a dropped cancellation: UniTask reports one only for `Forget` and `async UniTaskVoid`; `Task` and the double never do. |
| A faulted `ManualUniTask` or `ManualAwaitable` that is never awaited | By design (test-architecture.md §5.1): an input that a library must not await may fault. A hand-written test notices a wrongly skipped input only through an `AwaitCount` assertion (UniTask; `ManualAwaitable` cannot count awaits). |
| A fault that happens after the fixture's teardown | The check runs once, at the end. A real delay that outlives the run faults too late; the legacy tests still use real delays. |
| A faulted `Task`, or on .NET a faulted `Awaitable`, that is still referenced at the teardown | It is not collected, so it is not finalized and not reported. |

## Measuring

All commands run in `dotnet/`. Raw reports go to `dotnet/artifacts/measure` (not committed). Every summary is per runtime file and build region (`none` = always compiled, `NOPE_UNITASK`, `NOPE_AWAITABLE`). The sources of the analyzers (`dotnet/src/NOPE.Analyzers`) are a target of their own, `analyzers`: no regions, every test of `NOPE.Analyzers.Tests`, files named `NOPE.Analyzers/<file>`.

| What | Command | Time |
|---|---|---|
| Public members without a test reference | `dotnet run -c Release --project tools/ApiCoverage -- tests/NOPE.Tests/bin/Release/net9.0/NOPE.Runtime.dll tests/NOPE.Tests/bin/Release/net9.0/NOPE.Tests.dll --by-file` (after a Release build; `NOPE.Tests.Awaitable` for the other flavor) | seconds |
| Line and branch coverage | `dotnet run -c Release --project tools/Measure -- coverage --target unitask\|awaitable [--runs 5] [--tests legacy]` | 1 min per run |
| Mutation score, runtime | `dotnet run -c Release --project tools/Measure -- mutation --target unitask\|awaitable [--survivors] [--tests legacy]` | minutes |
| Coverage and mutation score, analyzers | `dotnet run -c Release --project tools/Measure -- coverage --target analyzers` and `-- mutation --target analyzers [--survivors]` (mutates `NOPE.Analyzers`, runs `NOPE.Analyzers.Tests` on the Roslyn 3.8.0 host) | 1 min each |
| Mutation score, kit | `dotnet run -c Release --project tools/Measure -- mutation --target kit --survivors` (mutates `NOPE.TestKit`, runs only `Suite/Kit`). `NOPE.TestKit` is built with `NOPE_UNITASK` only, so this is the score of the UniTask kit: `AwaitableKit.cs`, `AwaitableEquivalence.cs` and the `Awaitable` double are not mutation-measured. | minutes |
| Behavior mutants | `dotnet run -c Release --project tools/BehaviorMutants -- [--tests suite\|legacy] [--rev COMMIT] [--only A01,B07]` | 3 to 11 min |
| Behavior mutants, one folder | `dotnet run -c Release --project tools/BehaviorMutants -- --filter "FullyQualifiedName~NOPE.Tests.Suite.Laws." [--only …]`: runs only the tests that match the `dotnet test` filter, without the kit's self-tests and the allocation suite (as `--tests suite`), and compares nothing with the catalogue, which records only `--tests suite` and `legacy`. A filter that matches no test fails the run (exit code 2); `--filter` cannot be combined with `--tests` | 3 to 11 min |
| Behavior mutants of the analyzers | The same tool: a mutant with `"target": "analyzers"` in `behavior-mutants.json` (ids `KA…`) is patched into `dotnet/src/NOPE.Analyzers` and run against `NOPE.Analyzers.Tests`. There are no legacy tests of the analyzers, so under `--tests legacy` they are reported as survived without a run. | 20 s per mutant |
| Behavior mutants still apply | `dotnet run -c Release --project tools/BehaviorMutants -- --check` | seconds |
| Baseline file | `dotnet run -c Release --project tools/Measure -- baseline`; 5 coverage and 5 mutation runs per build (`--runs`, `--mutation-runs`); writes `docs/testing/baseline.json` | 5 min |
| Baseline file, one build only | `dotnet run -c Release --project tools/Measure -- baseline --only unitask\|awaitable\|analyzers`: measures that build again with the runs and configuration the file states, and leaves every other entry as it is | minutes |

The default test selection, `--tests suite`, is every test of the test project except the kit's self-tests and the allocation suite (`NOPE.TestKit`, `NOPE.Tests.Suite.Kit`, `NOPE.Tests.Suite.Allocation`, the list of `ApiScanner.NotTests`): they do not count toward the runtime's numbers. `--tests legacy` runs only the legacy tests (`Assets/Tests/MaybeTests`, and `ResultTests` at revisions before #65), as the audit did. To reproduce the audit's numbers, measure the base commit: `BehaviorMutants --tests legacy --rev <commit>` works on a snapshot of that commit; for Stryker and the API scan, check the commit out in a worktree.

## The numbers in one place

| | 1.4.1 (audit) | After #63 | Target |
|---|---:|---:|---:|
| Tests that exist / are ever compiled | 644 / 429 | every test is compiled in at least one build: 671 run in the UniTask build, 415 in the `Awaitable` build (Unity) | every test runs on every runtime |
| Mutation score (sync + UniTask build) | 72.4% | 77.9% (377 of 484) | ≥ 95% |
| Mutation score (`Awaitable` region) | not measurable, 0 tests run | 13.4% (39 of 291) | ≥ 95% |
| Line / branch coverage (sync + UniTask build) | 77.6% / 60.8% | 82.1% / 66.1% | ≥ 99% / ≥ 95% |
| Public members no test references | 34 of 202 (the audit's scan said 36, [audit.md §5](audit.md#5-api--test-references)), and all 121 `Awaitable` members | 22 of 202, and 96 of 121 `Awaitable` members | 0 |
| Hand-seeded behavior mutants killed | 38 of 72 | 47 of the audit's 72; with D15, added in the review of #63, 48 of 73 | all |
| Cancellation tests, allocation assertions, invocation-count assertions | 0, 0, 0 | in the `Map` and `Tap` matrices and the allocation suite | part of every family |

The column after #63 sums [baseline.json](baseline.json), which has the values per file and region; coverage is the lowest of the five runs. The runtime there includes the 1.5.0 fixes (#116, #118), which is why it has 484 mutants where the audit's had 474. The runtime's numbers leave out the kit's self-tests and the allocation suite (see [Measuring](#measuring)).

These numbers are measured, not enforced yet. CI fails on the build, the tests, the executed-test floors (`dotnet/tests/test-floors.json`: each .NET test project and, since #126, each Unity CI job), `NOPE.Tools.Tests` and gate 9 (the fixture fails `dotnet test` and the Unity runs). A change that lowers the mutation score, the coverage, the API references or the behavior-mutant count passes CI until #73 turns these numbers into gates.

The `Awaitable` numbers from Unity (415 tests) come from local runs (`scripts/test-* --awaitable`). CI runs the `Awaitable` flavor only against the .NET double, so `Suite/UnitySmoke` and the conformance tests against the real `UnityEngine.Awaitable` run in CI only once #73 adds a Unity job with `NOPE_AWAITABLE`.

## Implementation plan

The rewrite is split into issues that can be worked on in parallel after the first one. Order and dependencies are in [test-architecture.md §12](test-architecture.md#12-migration-and-issues).

| Order | Issue | Area |
|---:|---|---|
| 1 | #63 | Test infrastructure core |
| 2 | #64 | `Result`, synchronous |
| 2 | #67 | `Maybe`, synchronous |
| 2 | #69 | `Combine` and factories |
| 2 | #70 | Collections and LINQ operators |
| 2 | #71 | Laws and properties |
| 2 | #72 | Allocation suite |
| 2, then last | #73 | CI gates |
| 3 | #65 | `Result`, asynchronous, UniTask |
| 3 | #68 | `Maybe`, asynchronous, both flavors |
| 4 | #66 | `Result`, asynchronous, `Awaitable` |

Behavior that looks wrong was not changed. It is recorded in the contract and tracked in #58, #59, #60, #61, #62 and #78 (and the earlier #46, #51, #54, #55).
