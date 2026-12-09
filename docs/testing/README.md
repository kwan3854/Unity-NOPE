# Testing

Part of #52: the audit of the 1.4.1 test suite, the design of its replacement, and (since #63) the kit and the tools it is built with.

| Document | What it answers |
|---|---|
| [audit.md](audit.md) | How good is the current suite? Coverage, mutation score, defect classes with counts, a verdict per file. |
| [behavior-contract.md](behavior-contract.md) | What does the public API do today? Shared rules per method family and the explicit exceptions. New tests assert sentences of this document. |
| [test-architecture.md](test-architecture.md) | How is the new suite built? One test source for .NET, Mono, IL2CPP and Unity 7; deterministic asynchronous tests; laws and properties; allocation assertions; CI gates; the implementation plan. |
| [behavior-mutants.json](behavior-mutants.json) | The 72 hand-written behavior mutants of the audit, and those added since (field `added`), as data: id, file, build region, anchor, replacement, and the result of the legacy tests and of the suite. |
| [baseline.json](baseline.json) | Today's numbers per runtime file and build region, and per source file of the analyzers: mutation score, line and branch coverage, public members without a test reference. Written by a tool, one entry per line. Gates 2 to 4 compare each PR with it ([Gates](#gates)). |
| [not-yet-referenced.unitask.txt](not-yet-referenced.unitask.txt), [.awaitable.txt](not-yet-referenced.awaitable.txt) | Gate 5: the public members of each flavor that no test references yet, each with the issue whose tests will. The lists only shrink. |

## Where things are

| Path | What |
|---|---|
| `Assets/Tests/TestKit/` | The kit, namespace `NOPE.TestKit`: manual sources, probes, `Outcome`, `Trace`, the nine drivers in both flavors, generators, `AllocAssert`. No tests. |
| `Assets/Tests/Suite/` | The new suite: `Kit/` (self-tests of the kit), `Result/`, `Laws/`, `Allocation/`, `Contract/`, `UnitySmoke/` (Unity only), and `UnobservedExceptionFixture.cs` (gate 9). |
| `Assets/Tests/MaybeTests/` | The legacy tests, deleted area by area (test-architecture.md §12). `ResultTests/` was deleted by #65. |
| `dotnet/tests/` | `NOPE.Tests` (UniTask, plus legacy), `NOPE.Tests.Awaitable` (against the `Awaitable` double), `NOPE.Tests.Plain` (no defines), `NOPE.TestKit` + `NOPE.TestKit.Tests` (the kit as an assembly of its own, for mutation testing). |
| `dotnet/src/UnityEngine.AwaitableDouble/` | The behavioral double of `UnityEngine.Awaitable` (test-architecture.md §5.5). The compile-only stub `UnityEngine.Stubs` stays for the public API gate. |
| `dotnet/tools/` | `ApiCoverage`, `Measure` (coverage, mutation, baseline), `BehaviorMutants`, `FlavorTwins`, and their tests (`NOPE.Tools.Tests`). |
| `dotnet/tests/NOPE.Analyzers.Tests*` | The tests of the package's analyzers (#146), three projects with the same sources on Roslyn 3.8.0 (the API the analyzer is built against), 4.3.1 (the compiler of Unity 2022.3 and 6000.0) and 5.6.0 (Unity 7); the oldest also starts csc 3.8.0, 3.9.0 and 3.11.0 with the shipped DLL. They are not part of `Assets/Tests/Suite` and do not run in Unity: they drive the compiler API. ([dotnet/README.md](../../dotnet/README.md#the-analyzers-of-the-package)) |
| `Assets/Tests/AnalyzerProbe/` | Assemblies that Unity compiles so that CI can read the analyzers' diagnostics in each Unity version's log ([ci-unity.md](../ci-unity.md#analyzer-probe)). |

## Writing a test with the kit

Every asynchronous test is a plain synchronous `[Test] public void`: the test holds the pending inputs, completes them itself and reads the outcome through the awaiter. Nothing waits for a frame, a thread or a clock, so the same file means the same thing on .NET, Mono, IL2CPP and Unity 7.

Rules (test-architecture.md §3; gate 7 enforces them, [Gates](#gates)):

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

In Unity the fixture's failure is a `TearDown` failure of a `SetUpFixture`, not of a test case. The editor exits with 0 when no test case failed, so every Unity job checks the results for a suite that failed in its `SetUp` or `TearDown` and fails then ([ci-unity.md](../ci-unity.md)); the IL2CPP player runner fails such a run on its own.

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

## Gates

Since #73 CI enforces the gates of [test-architecture.md §10](test-architecture.md#10-ci-gates) at today's numbers: a ratchet. Each gate fails a PR that makes its number worse; the final thresholds of §10 come with the area PRs.

| # | Gate | Where (job) | How | Raised by |
|---:|---|---|---|---|
| 1 | Tests of the three builds pass | `.NET CI`, *Build, analyzers, API gate, tests* | `dotnet test NOPE.sln`, executed-test floors (`dotnet/tests/test-floors.json`) | the floors |
| 2, 3 | Mutation score per runtime file and build region (UniTask build: `none`, `NOPE_UNITASK`; `Awaitable` build: `NOPE_AWAITABLE`) | `.NET CI`, *Suite gates* | `Measure baseline --runs 5 --mutation-runs 1 --output …`, then `.github/scripts/check_baseline.py` against [baseline.json](baseline.json) | regenerating `baseline.json` |
| 4 | Line and branch coverage, same entries | *Suite gates* | as gates 2, 3 | as gates 2, 3 |
| 2 to 4, analyzers | The same ratchet for the source files of the package's analyzers (#146; entries `NOPE.Analyzers/…`, region `none`), a build of their own in the summary | *Suite gates* | the same command measures them (`Measure baseline` covers the targets `unitask`, `awaitable` and `analyzers`) | as gates 2, 3 (`baseline --only analyzers`) |
| 2 to 4 | Nothing hides runtime code from the measurement: no comment Stryker reads as its own (its 4.16.0 grammar: `//Strykerdisable all` counts as much as `// Stryker disable all`), no `#line` directive, no `<auto-generated>` mark or `.designer.cs` name, and no `ExcludeFromCodeCoverage` (or `ExcludeFromCoverage`, `GeneratedCode`, `CompilerGenerated`) under `Packages/Unity-NOPE/Runtime`, except the files [measurement-exclusions.txt](measurement-exclusions.txt) lists with an open issue | *Suite gates* | `check_suite_sources.py exclusions` | removing lines (a listed file without an exclusion fails) |
| all | No gate file is loosened without the label `ratchet-loosening` (below) | *Ratchet* (`.github/workflows/ratchet.yml`) | `.github/scripts/check_ratchet.py` | – |
| 5 | Every public member that no test references is listed in [not-yet-referenced.unitask.txt](not-yet-referenced.unitask.txt) / [.awaitable.txt](not-yet-referenced.awaitable.txt), and every line names such a member | *Suite gates* | `tools/ApiCoverage --regions … --not-yet-referenced …` | removing lines: a test that references a listed member must remove its line |
| 6 | Every `_UniTask_` suite test has its `_Awaitable_` twin and back, except [flavor-parity-exceptions.txt](../../dotnet/tests/flavor-parity-exceptions.txt) (`<name> #<issue> <reason>`; a stale line fails) | *Suite gates* | `.github/scripts/check_flavor_parity.py` on the NUnit XML of both builds | removing lines |
| 7 | No banned API in `Assets/Tests/{Suite,TestKit}` (clocks, delays, thread hops, `Assert.*Async`); no `async` test method; no `[UnityTest]` outside `Suite/UnitySmoke`; nothing switches `RS0030` off (a `#pragma warning disable` that names it or nothing, a `SuppressMessage` for it, an `.editorconfig` besides the root one, a `.globalconfig`) | the build (*Build, …*): `BannedApiAnalyzers`, `RS0030`, list in `dotnet/build/BannedSymbols.txt`, scope in `.editorconfig`; *Suite gates*: `check_suite_sources.py shape` (also the Unity-only code the .NET build does not compile) | | – |
| 8 | `[Ignore]`, `[Explicit]`, `Assert.Ignore`, `Assert.Inconclusive` and `RequireOptimizedCode` give `#<issue>`, and the issue is open | *Suite gates* | `check_suite_sources.py skips` | – |
| 9 | Unobserved exceptions fail the run | every test run (the fixture); every Unity job, step *Fixture failures, test-set equality and smoke set*, since the Unity editor passes a run whose only failure is a fixture's `TearDown`; *Suite gates* runs a canary: each .NET build with `NOPE_SEEDED_LEAK` must fail with its number of reports | [below](#the-unobserved-exception-fixture-gate-9) | – |
| 10 | The tests a Unity job ran are the tests of the .NET build of its flavor, except `UnityOnly` (Unity) and `DotnetOnly` (.NET); the legacy tests of an `Awaitable` job are matched against the UniTask build, the only .NET build that compiles them ([ci-unity.md](../ci-unity.md)) | every Unity job, step *Fixture failures, test-set equality and smoke set* | `check_unity_test_set.py run` against the NUnit XML of job *.NET test lists for the Unity gates* | – |
| 11 | A Unity job ran and passed every smoke test of its flavor ([unity-smoke-tests.json](../../dotnet/tests/unity-smoke-tests.json), which must list exactly the `[UnityTest]`s of `Suite/UnitySmoke`) | every Unity job; *Suite gates* checks the list | `check_unity_test_set.py run` / `sources` | – |
| 14 | Every file and folder under `Assets/Tests` has its `.meta`, and no `.meta` is orphaned | *Suite gates* | `check_suite_sources.py meta` | – |

Gates 12 (allocation suite) and 13 (behavior mutants) are step 2 of #73. What the gates do not cover yet: gate 11 has no Unity 7 run (GameCI publishes no Unity 7 images; [ci-unity.md](../ci-unity.md)), and gate 9 has seeded-leak evidence from .NET, Mono and the IL2CPP player, not from Unity 7: #134.

**Gates 7 and 8 read C#, not text.** `check_suite_sources.py` reads the sources with `.github/scripts/cs_source.py`, a small C# lexer and declaration parser: interpolated, verbatim and raw strings (the code in interpolation holes is code), comments, directive lines, attribute sections with targets (`[method: Test]`) and arguments. The reason of a skip is the text of the string literals of its own argument (`Ignore =`, `IgnoreReason =`, `Reason =` for `Explicit = true`), never a comment or another argument. A source it cannot read fails the gate with the line, and so does a scope with no source: the gate fails closed rather than skip code it does not understand.

**Mutation and coverage run only when needed.** On a pull request, *Suite gates* measures when the change touches `Packages/Unity-NOPE/Runtime`, `Assets/Tests`, `dotnet/`, `baseline.json`, the comparison scripts or `dotnet-ci.yml` (`.github/scripts/suite_gates_scope.py` decides, compared with the base branch); on a push or a manual run, always. Otherwise the job summary says so and shows the baseline. It runs coverage five times and Stryker once per build, about 2 minutes on the hosted runner: branch coverage of asynchronous code can vary between runs (#139; it did until #141 deleted the legacy tests with real delays), so the gate compares the highest of five measured runs with the lowest of the baseline's twenty.

**How the ratchet compares.** Per entry (runtime file and build region) and metric, the ratio (killed of mutants, covered of lines or branches) must not fall below the baseline's. A number that varied between the twenty coverage runs of the baseline is a range `[lowest, highest]`, and the gate takes the lowest ratio the baseline allows, against the highest count of the five CI runs, so the noise the baseline saw does not fail a PR. Until #141 (#70) made them deterministic, the UniTask branches of `Maybe` `Select` and `SelectMany` reached 3 to 5 of 6 and 36 to 38 of 52, and the baseline recorded exactly that; today's baseline has no range. To fail, all five CI runs would have to fall below the lowest of twenty. The price is slack: a real loss inside a recorded range passes. Uniting the five runs per branch (#139) would mean matching each `<condition>` of coverlet's Cobertura report across runs by line and number, and it would not remove the ranges, so it stays a follow-up. A file that grows needs tests for the new code; a baseline denominator of 0 counts as 100%, but nothing measured never does: a measurement or baseline without entries, a build with 0 mutants, lines or branches in all, and an entry measured with 0 where its baseline has more, all fail (an empty report, a lost file, or an exclusion the scan above did not see). An entry only one side has fails: a new runtime file comes with its baseline entry. When a number rises above the baseline, the job summary says so: regenerate the file (`dotnet run -c Release --project tools/Measure -- baseline` in `dotnet/`, 5 minutes) in the same PR to raise the ratchet. The CI measurement and the Stryker reports are the artifact `suite-gates-measurement`.

**Lowering a gate** fails the check *Ratchet* unless the PR carries the label `ratchet-loosening`, which the maintainer adds (CONTRIBUTING.md, "Test suite gates"). `check_ratchet.py` merges the PR's head afresh into the current tip of `develop` and compares the gate files of the merge with that tip: an entry of `baseline.json` removed, with a lower lowest ratio (a lower count, a range that reaches lower, a larger denominator) or with a denominator gone to 0; a line added to `not-yet-referenced.*.txt`, `flavor-parity-exceptions.txt` or `measurement-exclusions.txt`; a name or flavor removed from `unity-smoke-tests.json`; a floor lowered or removed in `test-floors.json`, or `maxAboveFloor` raised; a symbol removed from `BannedSymbols.txt`; the lines of any `.editorconfig` or `.globalconfig` that switch `RS0030` changed, or an MSBuild line that keeps the analyzer removed or one that switches it off added; any of these files deleted. Every label event and every edit of the PR runs the check again, and it reads the labels from the API when it starts, for every open PR into `develop` on the same head commit (the pattern of the Package gate, #152): a re-run decides with the labels of that moment. It fails closed: a head that does not merge cleanly, a base it cannot resolve, a file that is not JSON. With the label, the job summary and the log still list each loosening, for the review. A push to `develop` has no label: the check passes a loosening only when the pushed commit is the merge commit of a merged PR with the label (GitHub API), so a direct push that loosens a gate fails on `develop`.

The job summary of *Suite gates* has, per build, the tests passed, the mutation score, the line and branch coverage and the members no test references, each with its baseline and the difference.

Locally, in `dotnet/` after `dotnet build NOPE.sln -c Release`:

```sh
python3 ../.github/scripts/check_suite_sources.py shape --root ..     # gate 7 (the analyzer runs in the build)
python3 ../.github/scripts/check_suite_sources.py skips --root ..     # gate 8 (asks GitHub through gh; --offline does not)
python3 ../.github/scripts/check_suite_sources.py meta --root ..      # gate 14
python3 ../.github/scripts/check_suite_sources.py exclusions --root .. --offline   # gates 2 to 4: no hidden runtime code
python3 ../.github/scripts/check_ratchet.py --root .. --base-ref origin/develop    # what this branch loosens
dotnet run -c Release --project tools/ApiCoverage -- tests/NOPE.Tests/bin/Release/net9.0/NOPE.Runtime.dll \
  tests/NOPE.Tests/bin/Release/net9.0/NOPE.Tests.dll --regions none,NOPE_UNITASK \
  --not-yet-referenced ../docs/testing/not-yet-referenced.unitask.txt  # gate 5; NOPE.Tests.Awaitable with NOPE_AWAITABLE
dotnet test tests/NOPE.Tests -c Release -f net9.0 -- NUnit.TestOutputXml=$PWD/TestResults/nunit   # and NOPE.Tests.Awaitable
python3 ../.github/scripts/check_flavor_parity.py --unitask TestResults/nunit/NOPE.Tests.xml \
  --awaitable TestResults/nunit/NOPE.Tests.Awaitable.xml --exceptions tests/flavor-parity-exceptions.txt   # gate 6
dotnet run -c Release --project tools/Measure -- baseline --runs 5 --mutation-runs 1 --output artifacts/measured.json
python3 ../.github/scripts/check_baseline.py --baseline ../docs/testing/baseline.json \
  --measured artifacts/measured.json                                                               # gates 2 to 4
```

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
| Baseline file | `dotnet run -c Release --project tools/Measure -- baseline`; 20 coverage and 3 mutation runs per build (`--runs`, `--mutation-runs`); writes `docs/testing/baseline.json` | 5 min |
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

The column after #63 sums [baseline.json](baseline.json), which has the values per file and region; coverage is the lowest of the baseline's runs (five then, twenty since #133). The runtime there includes the 1.5.0 fixes (#116, #118), which is why it has 484 mutants where the audit's had 474. The runtime's numbers leave out the kit's self-tests and the allocation suite (see [Measuring](#measuring)).

Since #73 these numbers are gates ([Gates](#gates)): a change that lowers the mutation score, the coverage or the API references of a runtime file fails CI. The behavior-mutant count is not a gate yet (gate 13, step 2 of #73).

The `Awaitable` numbers from Unity (415 tests) come from local runs (`scripts/test-* --awaitable`) and, since #73, from the Unity jobs with `NOPE_AWAITABLE` (Mono and the IL2CPP player, Unity 6000.0), which run `Suite/UnitySmoke` and the conformance tests against the real `UnityEngine.Awaitable`.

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
