# Test-suite audit: NOPE 1.4.1

Part of #52. This is the measured state of `Assets/Tests/ResultTests` and `Assets/Tests/MaybeTests` at 1.4.1 (`develop` at `c1112cd`), before the rewrite. The replacement design is in [test-architecture.md](test-architecture.md); the behavior the new tests must pin is in [behavior-contract.md](behavior-contract.md).

## Summary

| Question | Answer |
|---|---|
| How many tests exist? | 644 |
| How many are ever compiled and run? | 429 (66.6%). The 215 `NOPE_AWAITABLE` tests have never been compiled. |
| Line / branch coverage of the runtime (sync + UniTask build) | **77.6% / 60.8%** |
| Mutation score (Stryker.NET, sync + UniTask build) | **72.4%** (343 of 474 mutants killed) |
| Coverage and mutation score of the `Awaitable` build | 0% / not measurable: no test executes it |
| Public members never referenced by an executed test | 34 of 202 (sync + UniTask; the first scan said 36, §5), 121 of 121 (`Awaitable`) |
| Hand-seeded behavior mutants killed | 38 of 72 (52.8%) |
| Cancellation tests / allocation assertions / invocation-count assertions | 0 / 0 / 0 |
| Runs green on every runtime? | No. Mono 429/429, IL2CPP 424–426/429, Unity 7 CoreCLR 425–427/429, with different tests failing from run to run (#54) |

The synchronous half of the suite is sound but shallow: exact-value assertions, 100% mutation score on most synchronous extension methods, and no check that a callback runs once. The asynchronous half cannot be trusted: 109 of its 238 tests never see a pending task, 25 can pass when nothing is awaited, the rest depend on the PlayerLoop or the wall clock, and its `Awaitable` copy is dead code. `Result.Combine` / `CombineValues` (20 public overloads) have no test at all, although the only change in 1.4.1 was a fix in exactly that code.

Verdict per file (46 files): **keep 10, rewrite 31, delete 5**. Per test: keep 179, rewrite 240, delete 225. Details in §8.

## 1. Method

The suite was built and run outside Unity on CoreCLR (net9.0) with the harness of PR #50 (`dotnet/`, from #42): the runtime sources compiled with `NOPE_UNITASK`, the test sources linked from `Assets/Tests`, `[UnityTest]` and the PlayerLoop-bound UniTask calls bridged by that PR's shims.

**Which tree was measured.** The numbers were measured on PR #50's tree, which is `develop` since `9f02fe1`. The runtime sources at `c1112cd` do not build under that PR's analyzer settings (CS1570 in two XML comments, CA1805 in `Unit.cs`), so PR #50 changed whitespace, XML comments and `Unit.Value = default` → `Unit.Value` in the runtime. `git diff -w c1112cd 9f02fe1 -- Packages/Unity-NOPE/Runtime` shows nothing else. The test sources are the same in both trees. PR #50 later added one test of its own shim, so `dotnet test` reports 430 tests there: the 429 of the suite plus that one.

On top of the harness:

| Measurement | Tool | Notes |
|---|---|---|
| Line / branch coverage | coverlet.collector 6.0.4 (Cobertura), Debug build | `NOPE.Runtime` only. 943 of 1,215 lines, 569 of 936 branches. A Release build has fewer sequence points (905 lines) and gives 76.5% / 61.2% for the same tests. |
| Mutation score | Stryker.NET 4.16.0, mutation level `Complete`, coverage analysis `perTest` | 679 mutants generated; 197 dropped by Stryker's own filters, 8 did not compile, **474 tested** |
| Behavior mutants | 72 hand-written source patches, one at a time, full suite run each. Catalogue: [`behavior-mutants.json`](behavior-mutants.json). Runner: [`dotnet/tools/BehaviorMutants`](../../dotnet/tools/BehaviorMutants/Program.cs) | Defects that Stryker's operators do not produce (§4) |
| API → test references | Mono.Cecil scan of the test assembly's IL: [`dotnet/tools/ApiCoverage`](../../dotnet/tools/ApiCoverage/Program.cs) | Every public method, property and operator of the runtime assembly |
| Defect classification | Script over the test sources plus manual review of every flagged pattern | Counts in §6 |
| Per-runtime results | #43 (PR #57) baseline, plus one IL2CPP player run of the same suite for this audit | §7 |

Limits of the measurement:

- Only the sync + UniTask build can be measured, because no `Awaitable` test compiles into any test assembly.
- On CoreCLR the UniTask tests run through PR #50's shims (thread-pool continuations), not the PlayerLoop. Coverage and mutation numbers therefore describe what the assertions can detect, not how the tests behave in a player; §7 covers that.
- The 72 behavior mutants are a hand-picked sample of defect classes, not a statistical estimate.

## 2. Inventory

| Block | `[Test]` | `[UnityTest]` | Total | Compiled today |
|---|---:|---:|---:|---|
| No `#if` (synchronous API) | 191 | 0 | 191 | yes |
| `#if NOPE_UNITASK` | 135 (132 of them `async Task`) | 103 (`IEnumerator` via `UniTask.ToCoroutine`) | 238 | yes |
| `#if NOPE_AWAITABLE` | 215 | 0 | 215 | **never** |
| Total | 541 | 103 | 644 | 429 |

The dev project defines `NOPE_UNITASK` only. With `NOPE_AWAITABLE` alone, two test files and the sample do not compile (#55); with both defines the runtime does not compile (#46). So the 121 public `Awaitable` overloads have shipped without a single executed test.

## 3. Coverage and mutation score

### Overall (sync + UniTask build)

| Scope | Lines | Line % | Branches | Branch % | Mutants | Killed | Survived | No coverage | Score |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| All | 1215 | 77.6 | 936 | 60.8 | 474 | 343 | 16 | 115 | **72.4%** |
| Synchronous methods | | 81 | | 67 | 186 | 145 | | | 78.0% |
| UniTask methods | | 76 | | 59 | 288 | 198 | | | 68.8% |
| `Awaitable` methods | not compiled | – | | – | – | – | – | – | – |

95.5% of the mutants that any test reaches are killed (343 of 359). The low score comes from code no test reaches (115 mutants), not from weak assertions on reached code. That is also why the Stryker score flatters the suite: Stryker's operators mostly flip conditions and remove statements, and the suite's exact-value assertions catch those. The behavior mutants in §4 show what it does not catch.

### Per API area

| Area | Build | Line % | Branch % | Killed / tested | Score |
|---|---|---:|---:|---:|---:|
| `Result<T,E>` type | sync | 92 | 75 | 12 / 18 | 67% |
| Factories (`SuccessIf`, `FailureIf`, `Of`) | sync | 100 | 100 | 10 / 10 | 100% |
| | UniTask | 100 | 90 | 6 / 6 | 100% |
| **`Combine` / `CombineValues`** | sync | **0** | **0** | 0 / 30 | **0%** |
| | UniTask | **0** | **0** | 0 / 36 | **0%** |
| `Map` / `Bind` / `MapError` | sync | 100 | 100 | 6 / 6 | 100% |
| | UniTask | 100 | 88 | 16 / 16 | 100% |
| `Tap` / `Ensure` / `Finally` / `Match` | sync | 100 | 100 | 11 / 11 | 100% |
| | UniTask | 72 | 59 | 24 / 34 | 71% |
| `MapSafe` / `BindSafe` / `TapSafe` | sync | 100 | 100 | 10 / 10 | 100% |
| | UniTask | 67 | 71 | 21 / 30 | 70% |
| `Or` / `OrElse` / `TryGet*` | sync | 100 | 100 | 10 / 10 | 100% |
| | UniTask | 100 | 77 | 10 / 10 | 100% |
| `Maybe<T>` type | sync | 91 | 86 | 15 / 19 | 79% |
| `Maybe` transforms (`Map`, `Bind`, `Tap`, `Match`, `Finally`, `Select`, `SelectMany`, `Where`) | sync | 100 | 100 | 16 / 16 | 100% |
| | UniTask | 87 | 70 | 50 / 58 | 86% |
| `Maybe` `Or` / `OrElse` / `ToResult` / `TryGetValue` / `Execute*` / `GetValueOr*` | sync | 100 | 100 | 23 / 24 | 96% |
| | UniTask | 96 | 75 | 30 / 34 | 88% |
| `Maybe` collections (`Choose`, `TryFirst`, `TryLast`, `TryFind`) | sync | 100 | 100 | 32 / 32 | 100% |
| | UniTask | 94 | 72 | 41 / 64 | 64% |
| **Total** | sync | | | 145 / 186 | 78% |
| | UniTask | | | 198 / 288 | 69% |

Worst areas, in order: the whole `Awaitable` build (nothing runs), `Combine` / `CombineValues` (0%), asynchronous `Match` (file score 53.8%), `TapSafe` (62.5%), asynchronous collections (64%), the `Result<T,E>` type itself (66.7%).

### Per runtime file

| Runtime file | Lines | Line % | Branches | Branch % | Killed / survived / no coverage | Score % |
|---|---:|---:|---:|---:|---|---:|
| `Maybe/Maybe.cs` | 35 | 91.4 | 14 | 85.7 | 15 / 3 / 1 | 78.9 |
| `Maybe/MaybeDictionaryExtensions.TryFind.cs` | 14 | 100.0 | 10 | 90.0 | 4 / 0 / 0 | 100.0 |
| `Maybe/MaybeEnumerableExtensions.Choose.cs` | 71 | 90.1 | 54 | 81.5 | 25 / 0 / 7 | 78.1 |
| `Maybe/MaybeEnumerableExtensions.TryFirst.cs` | 47 | 95.7 | 50 | 74.0 | 21 / 0 / 7 | 75.0 |
| `Maybe/MaybeEnumerableExtensions.TryLast.cs` | 65 | 100.0 | 54 | 79.6 | 23 / 2 / 7 | 71.9 |
| `Maybe/MaybeExtensions.Bind.cs` | 20 | 95.0 | 16 | 68.8 | 5 / 1 / 0 | 83.3 |
| `Maybe/MaybeExtensions.Finally.cs` | 18 | 100.0 | 8 | 75.0 | 4 / 0 / 0 | 100.0 |
| `Maybe/MaybeExtensions.Map.cs` | 24 | 100.0 | 16 | 87.5 | 6 / 0 / 0 | 100.0 |
| `Maybe/MaybeExtensions.Match.cs` | 44 | 59.1 | 40 | 45.0 | 7 / 0 / 3 | 70.0 |
| `Maybe/MaybeExtensions.OrElse.cs` | 30 | 100.0 | 24 | 75.0 | 14 / 0 / 0 | 100.0 |
| `Maybe/MaybeExtensions.Select.cs` | 12 | 100.0 | 6 | 83.3 | 4 / 0 / 0 | 100.0 |
| `Maybe/MaybeExtensions.SelectMany.cs` | 68 | 91.2 | 56 | 75.0 | 20 / 4 / 0 | 83.3 |
| `Maybe/MaybeExtensions.Tap.cs` | 24 | 100.0 | 16 | 87.5 | 8 / 0 / 0 | 100.0 |
| `Maybe/MaybeExtensions.ToResult.cs` | 9 | 100.0 | 4 | 100.0 | 3 / 0 / 0 | 100.0 |
| `Maybe/MaybeExtensions.TryGet.cs` | 6 | 100.0 | 2 | 100.0 | 3 / 0 / 0 | 100.0 |
| `Maybe/MaybeExtensions.Where.cs` | 24 | 100.0 | 24 | 91.7 | 12 / 0 / 0 | 100.0 |
| `Maybe/MaybeUtilExtensions.Execute.cs` | 44 | 100.0 | 32 | 87.5 | 16 / 0 / 0 | 100.0 |
| `Maybe/MaybeUtilExtensions.General.cs` | 36 | 91.7 | 28 | 75.0 | 17 / 1 / 4 | 77.3 |
| `Result/Result.Combine.Async.cs` | 100 | 0.0 | 124 | 0.0 | 0 / 0 / 36 | 0.0 |
| `Result/Result.Combine.Sync.cs` | 69 | 0.0 | 66 | 0.0 | 0 / 0 / 30 | 0.0 |
| `Result/Result.ResultFactory.cs` | 48 | 100.0 | 18 | 94.4 | 16 / 0 / 0 | 100.0 |
| `Result/Result.cs` | 40 | 92.5 | 16 | 75.0 | 12 / 5 / 1 | 66.7 |
| `Result/ResultExtensions.Bind.cs` | 22 | 100.0 | 16 | 93.8 | 8 / 0 / 0 | 100.0 |
| `Result/ResultExtensions.BindSafe.cs` | 22 | 100.0 | 24 | 91.7 | 8 / 0 / 0 | 100.0 |
| `Result/ResultExtensions.Ensure.cs` | 32 | 100.0 | 24 | 83.3 | 12 / 0 / 0 | 100.0 |
| `Result/ResultExtensions.Finally.cs` | 14 | 100.0 | 8 | 50.0 | 4 / 0 / 0 | 100.0 |
| `Result/ResultExtensions.Map.cs` | 24 | 100.0 | 16 | 87.5 | 6 / 0 / 0 | 100.0 |
| `Result/ResultExtensions.MapError.cs` | 30 | 100.0 | 16 | 87.5 | 8 / 0 / 0 | 100.0 |
| `Result/ResultExtensions.MapSafe.cs` | 22 | 100.0 | 20 | 90.0 | 8 / 0 / 0 | 100.0 |
| `Result/ResultExtensions.Match.cs` | 41 | 56.1 | 40 | 47.5 | 7 / 0 / 6 | 53.8 |
| `Result/ResultExtensions.Or.cs` | 14 | 100.0 | 14 | 78.6 | 7 / 0 / 0 | 100.0 |
| `Result/ResultExtensions.OrElse.cs` | 14 | 100.0 | 12 | 83.3 | 7 / 0 / 0 | 100.0 |
| `Result/ResultExtensions.Tap.cs` | 44 | 72.7 | 32 | 68.8 | 12 / 0 / 4 | 75.0 |
| `Result/ResultExtensions.TapSafe.cs` | 76 | 60.5 | 32 | 53.1 | 15 / 0 / 9 | 62.5 |
| `Result/ResultExtensions.TryGet.cs` | 12 | 100.0 | 4 | 100.0 | 6 / 0 / 0 | 100.0 |

The 16 surviving mutants: exception messages of `Value` / `Error` / `GetValueOrThrow` (4), `Maybe.Equals` and both `GetHashCode` implementations (5), asynchronous `TryLast` (2), `Maybe.Bind` (1), `SelectMany` with a task receiver (4).

Branch coverage is low even where line coverage is 100% because every `await` has two paths (already completed, still pending) and most tests exercise only one of them (§6, class 4).

## 4. Behavior mutants

Stryker cannot express "the action is no longer awaited" or "the selector runs twice". 72 such defects were written by hand as one-line patches to the runtime, and the full suite was run against each.

The catalogue is [`behavior-mutants.json`](behavior-mutants.json), one mutant per line: id, defect class, file, build region (`none` or `NOPE_UNITASK`), the anchor that selects the overload, the text that is replaced, the replacement, a one-sentence description, and whether the legacy suite kills it. 36 mutants are in always-compiled code and 36 in `NOPE_UNITASK` regions; there is none in a `NOPE_AWAITABLE` region, because no test could have run against it.

How they were chosen: by hand. The twelve classes below are the ways an implementation of these methods can be wrong while still returning a plausible value. For each class, mutants were placed in overloads where that defect is possible, spread over the method families: 29 of the 36 runtime files have at least one. There is none in the two `Combine` files (no test references `Combine`, so every mutant there would survive), in `Select`, `TryGetValue` / `TryGetError`, `TryFind` and `Unit`. The sample is neither random nor exhaustive, so 52.8% describes these 72 defects and is not an estimate for all possible ones. The area issues add mutants for the families that have none.

To repeat the run (about 8 minutes), use a checkout of `develop` at `936f454` or earlier (before #234 removed `--tests legacy` and the `legacy` catalogue column once all legacy tests were deleted) and run in `dotnet/`: `dotnet run -c Release --project tools/BehaviorMutants -- --tests legacy --rev 4f8a5c6`. It works on a snapshot of `4f8a5c6` (the last commit before #63 changed the legacy tests), prints one line per mutant, and exits with 1 when a result differs from the catalogue.

| Defect class | Example | Killed / total |
|---|---|---:|
| Callback task not awaited | `Tap` fires the asynchronous action and returns immediately | 2 / 12 |
| Callback invoked twice | `Map` calls the selector twice | **0 / 10** |
| Wrong argument | `Bind` passes `default(T)` to the binder | 9 / 10 |
| Error identity lost | off-path returns `Failure(default)` instead of the original error | 11 / 12 |
| Value identity lost | `Tap` returns `Success(default)` | 2 / 2 |
| Fallback evaluated when not needed | `Match` also invokes the other branch | 6 / 8 |
| Exception identity | `Result.Of` hands a different exception to the converter | 2 / 2 |
| Exception swallowed | asynchronous `Map` catches the selector's exception and returns a failure | 2 / 6 |
| Cancellation | a canceled source becomes `Failure(default)` / `None` | **0 / 2** |
| Hash contract | `GetHashCode` ignores the payload | **0 / 2** |
| Collection semantics | `TryFirst()` enumerates the whole sequence | 3 / 5 |
| Equality | all failures compare equal | 1 / 1 |
| **Total** | | **38 / 72 (52.8%)** |

The 34 survivors, by cause:

- **No test observes when something completes** (10): `Tap`, `Execute`, `ExecuteNoValue`, `Finally` with an asynchronous action can stop awaiting it (A01–A09, A12).
- **No test counts invocations** (11): every double-invocation mutant survives (B01–B10), and so does an asynchronous `TryFirst` that evaluates its predicate twice per item (G05).
- **No test checks that the other branch stays untouched** (2): `Match` may run both callbacks (E05, E06).
- **Untested overloads and paths** (6): `Tap(task, Action<T>)` (C07), `Match(task, async, async)` (D13), fault paths of asynchronous `Bind` / `Tap` / `Map` / `Ensure` (F03, F05, F07, F08).
- **No cancellation test** (2): F09, F10.
- **`GetHashCode` is called but never asserted by a test** (2): G01, G02. (Stryker reports its mutants as survived, not as uncovered.)
- **Laziness is never observed** (1): `TryFirst()` may enumerate everything (G07).

The mutant catalogue (id, file, patch) is the regression set for the rewrite: every area issue lists the ids it has to kill.

## 5. API → test references

IL scan of the compiled test assembly against the sync + UniTask runtime assembly: **202 public members, 168 referenced, 34 never referenced**. (The first scan reported 166 and 36. It did not count `result.GetHashCode()`, which compiles to a `constrained.` call of `Object.GetHashCode()`; the scanner counts it since #63.)

| Never referenced | Count |
|---|---:|
| `Result.Combine` / `Result.CombineValues`, synchronous | 10 |
| `Result.Combine` / `Result.CombineValues`, UniTask | 10 |
| `Result.Match(UniTask<Result>, …)` with at least one asynchronous callback | 3 |
| `Maybe.Match(UniTask<Maybe>, …)` with at least one asynchronous callback | 3 |
| `Result.Tap(UniTask<Result>, Action)` and `(…, Action<T>)` | 2 |
| `Result.TapSafe(UniTask<Result>, Action / Action<T> / Func<T, UniTask>, handler)` | 3 |
| `Equals(object)` of `Result<T,E>` and `Maybe<T>` | 2 |
| `Unit.Value` | 1 |

All 121 `Awaitable` members are unreferenced by any compiled test.

`Combine` deserves a note. Release 1.4.1 consists of one fix (`83e8d59`): `Combine(params)` and `CombineValues(params)` used `FirstOrDefault(r => r.IsFailure)` on a struct whose default value is a failure, so an all-success input was reported as a failure. The fix shipped without a test, and the fixed lines still have 0% coverage.

## 6. Defect classes

Counts are for the 429 compiled tests unless a row says otherwise.

| # | Class | Count | What it means |
|---:|---|---:|---|
| 1 | Never compiled | 215 tests | The `NOPE_AWAITABLE` blocks. 2 files do not compile (#55). |
| 2 | Vacuous asynchronous assertion | 25 (+24 in the `Awaitable` copies) | The callback sets a flag *before* its first `await`; the test asserts the flag. It passes when the library does not await the callback at all. `Result_Tap` 8, `Result_TapSafe` 7, `Maybe_Execute` 7, `Maybe_Tap` 3. |
| 3 | Dead test | 6 | `[Test] public async Task X() => UniTask.ToCoroutine(async () => { … })`: the coroutine is created and dropped, the body never runs. `TryFirst` 2, `TryLast` 2, `Maybe_UtilExtensions` 2. |
| 4 | Completed-only asynchronous test | 109 of 238 | Every task the test hands in is already completed (`UniTask.FromResult`), so the pending path of each `await` is never taken. `Result_BindSafe` 14/14, `Maybe_OrElse` 13/13, `Result_OrElse` 9/11, `Result_Or` 8/10. |
| 5 | Pending only through the PlayerLoop or the clock | 129 of 238 | The other asynchronous tests become pending through `UniTask.Yield` / `DelayFrame` / `Delay`. 43 of them wait on the wall clock (`UniTask.Delay`, `WaitForSeconds`). None controls *when* a task completes, so none can assert ordering. |
| 6 | One-sided `try` / `catch` | 12 (+10) | The assertion sits in the `catch`; the test passes when nothing is thrown. `Result_Match` 5, `Result_Map` 3, `Result_MapError` 3, `Result_Finally` 1. |
| 7 | Wrong expectation | 6 (part of class 6) | The asynchronous `Map` / `MapError` tests expect a synchronous throw from an `async` method and never await the returned task. The call returns a faulted task; the exception is never observed and surfaces later, in another test (#54). |
| 8 | Callback checked with a `bool` only | 77 | 0 tests count invocations; 0 tests check the order of callbacks. |
| 9 | Failure asserted as `IsFailure` only | 7 | The error value is not checked. |
| 10 | Duplicated test names across `#if` blocks | 25 names in 5 files | `Result_BindSafe` 14, `Result_Bind` 6, `FailureIf` 2, `SuccessIf` 2, `Of` 1. With both defines these collide (CS0111). |
| 11 | Redundant tests | 10 in 5 files | `Result_IsSuccess`, `Result_IsFailure`, `Result_Value`, `Result_Error` repeat the assertions of `Result_*_Implicit_Tests`; `Maybe_TryGetValue_Tests` repeats `Maybe_TryGet_Tests`. |
| 12 | Missing entirely | – | Cancellation: 0 tests. Allocation: 0 assertions. Faulted or canceled *source* task: 0 tests. `Combine`: 0 tests. Law or property tests: 0. |

## 7. Per-runtime evidence

Baseline of the same 429 tests from #43 (PR #57), plus one extra IL2CPP run made for this audit:

| Runtime | Result | Failing tests |
|---|---|---|
| Unity 6000.0 Mono, PlayMode | 429 / 429 | – |
| Unity 6000.0 IL2CPP player (#43) | 424 / 429 | 5 |
| Unity 6000.0 IL2CPP player (this audit, same commit) | 426 / 429 | 3, a different set |
| Unity 7000.0.0a23 CoreCLR editor (#43) | 425 / 429 | 4 |
| Unity 7000.0.0a23 CoreCLR player (#43) | 427 / 429 | 2 |
| .NET 9 CoreCLR, `dotnet test` (PR #50 shims) | 429 / 429 | – |

The failing tests differ between runs and are not the tests that contain the bug. In the audit's IL2CPP run, `Match_UniTask_AsyncResult_SyncHandlers_SuccessCase` (a correct success-path test) failed with `Unhandled log message: InvalidOperationException: Boom!`: an exception left unobserved by an earlier test (classes 3 and 7) was reported when the garbage collector finalized its task. Which test is blamed depends on GC timing, which is why Mono, IL2CPP and CoreCLR disagree. This is the mechanism behind #54, and it cannot be fixed test by test; it needs a harness in which every task is observed (see the architecture document).

## 8. Verdict per file

- **keep**: assertions are exact and sound. Port unchanged into the new layout (possibly merged into a larger file) and add the trace-based checks.
- **rewrite**: the scenarios are worth having, the test bodies are not trustworthy. Re-express on the deterministic harness.
- **delete**: nothing to port. Either a duplicate, or an `Awaitable` copy that the flavor-neutral tests replace.

File verdict: a file is **keep** or **delete** when all of its tests are; otherwise **rewrite**.

| File | Sync | UniTask | `Awaitable` | File verdict | Main reasons |
|---|---|---|---|---|---|
| `Maybe_Bind_Tests` | 2 keep | 4 rewrite | 4 delete | rewrite | PlayerLoop-pending; `Awaitable` copy has 3 vacuous tests |
| `Maybe_Dictionary_TryFind_Tests` | 3 keep | 3 rewrite | 3 delete | rewrite | 3/3 completed-only |
| `Maybe_Enumerable_TryFirst_Tests` | 7 keep | 7 rewrite | 7 delete | rewrite | 2 dead tests, 3 completed-only |
| `Maybe_Enumerable_TryLast_Tests` | 7 keep | 7 rewrite | 6 delete | rewrite | 2 dead tests, 3 completed-only |
| `Maybe_Equality_Tests` | 4 keep | – | – | keep | `Equals(object)` never referenced, `GetHashCode` never asserted by a test: extend |
| `Maybe_Execute_Tests` | 4 keep | 12 rewrite | 12 delete | rewrite | 7 vacuous |
| `Maybe_Finally_Tests` | 2 keep | 4 rewrite | 3 delete | rewrite | no test that the action is awaited |
| `Maybe_IEnumerable_Choose_Tests` | 5 keep | 4 rewrite | 3 delete | rewrite | laziness never asserted |
| `Maybe_LINQ_Tests` | 4 keep | – | – | keep | |
| `Maybe_Map_Tests` | 2 keep | 4 rewrite | 4 delete | rewrite | |
| `Maybe_Match_Tests` | 2 keep | 8 rewrite | 8 delete | rewrite | 3 overloads untested |
| `Maybe_OrElse_Tests` | 9 keep | 13 rewrite | 13 delete | rewrite | 13/13 completed-only; `Awaitable` block does not compile (#55) |
| `Maybe_SelectMany_Tests` | 3 keep | 11 rewrite | 6 delete | rewrite | 4 surviving mutants |
| `Maybe_Select_Tests` | 2 keep | 6 rewrite | 6 delete | rewrite | |
| `Maybe_Tap_Tests` | 2 keep | 6 rewrite | 6 delete | rewrite | 3 vacuous |
| `Maybe_Tests` | 6 keep | – | – | keep | |
| `Maybe_ToResult_Tests` | 11 keep | 8 rewrite | 8 delete | rewrite | 7 completed-only, 1 wall-clock; `Awaitable` block does not compile (#55) |
| `Maybe_TryGetValue_Tests` | 2 delete | – | – | delete | duplicates `Maybe_TryGet_Tests` |
| `Maybe_TryGet_Tests` | 4 keep | – | – | keep | |
| `Maybe_UtilExtensions_Tests` | 9 keep | 9 rewrite | 9 delete | rewrite | 2 dead tests, 7 completed-only |
| `Maybe_Where_Tests` | 3 keep | 9 rewrite | 9 delete | rewrite | |
| `Result_BindSafe_Tests` | 5 keep | 14 rewrite | 14 delete | rewrite | 14/14 completed-only; 14 duplicated names |
| `Result_Bind_Tests` | 2 keep | 12 rewrite | 6 delete | rewrite | 8 wall-clock; 6 duplicated names |
| `Result_Ensure_Tests` | 3 keep | 9 rewrite | 9 delete | rewrite | fault of the predicate untested |
| `Result_Equality_Tests` | 5 keep | – | – | keep | `Equals(object)` never referenced, `GetHashCode` never asserted by a test: extend |
| `Result_Error_Tests` | 2 delete | – | – | delete | duplicates `Result_Failure_Implicit_Tests` |
| `Result_FailureIf_Tests` | 4 keep | 2 rewrite | 2 delete | rewrite | 2 duplicated names |
| `Result_Failure_Implicit_Tests` | 4 keep | – | – | keep | merge the four type files into one |
| `Result_Failure_Tests` | 4 keep | – | – | keep | |
| `Result_Finally_Tests` | 3 keep | 7 rewrite | 7 delete | rewrite | 1 one-sided `try` / `catch` |
| `Result_IsFailure_Tests` | 2 delete | – | – | delete | duplicate |
| `Result_IsSuccess_Tests` | 2 delete | – | – | delete | duplicate |
| `Result_MapError_Tests` | 4 keep | 9 rewrite | 9 delete | rewrite | 6 wall-clock; 3 wrong expectations |
| `Result_MapSafe_Tests` | 3 keep | 9 rewrite | 9 delete | rewrite | 6 wall-clock |
| `Result_Map_Tests` | 3 keep | 9 rewrite | 9 delete | rewrite | 6 wall-clock; 3 wrong expectations (source of #54) |
| `Result_Match_Tests` | 2 keep, 2 rewrite | 11 rewrite | 8 delete | rewrite | 5 one-sided `try` / `catch`; 8 wall-clock; 3 overloads untested |
| `Result_Of_Tests` | 3 keep | 3 rewrite | 3 delete | rewrite | 3 wall-clock |
| `Result_OrElse_Tests` | 10 keep | 11 rewrite | 11 delete | rewrite | 9 completed-only |
| `Result_Or_Tests` | 7 keep | 10 rewrite | 10 delete | rewrite | 8 completed-only |
| `Result_SuccessIf_Tests` | 4 keep | 2 rewrite | 2 delete | rewrite | 2 wall-clock; 2 duplicated names |
| `Result_Success_Implicit_Tests` | 4 keep | – | – | keep | |
| `Result_Success_Tests` | 4 keep | – | – | keep | |
| `Result_TapSafe_Tests` | 6 keep | 7 rewrite | 7 delete | rewrite | 7/7 vacuous |
| `Result_Tap_Tests` | 4 keep | 8 rewrite | 2 delete | rewrite | 8/8 vacuous |
| `Result_TryGet_Tests` | 4 keep | – | – | keep | |
| `Result_Value_Tests` | 2 delete | – | – | delete | duplicate |
| *(no file)* `Combine` / `CombineValues` | – | – | – | **write** | 20 public overloads without a test |

Totals:

| | keep | rewrite | delete |
|---|---:|---:|---:|
| Files (46) | 10 | 31 | 5 |
| Synchronous tests (191) | 179 | 2 | 10 |
| UniTask tests (238) | 0 | 238 | 0 |
| `Awaitable` tests (215) | 0 | 0 | 215 |
| All tests (644) | 179 | 240 | 225 |

Every UniTask test is marked rewrite, including the ones whose assertions are correct, because the way they become asynchronous (PlayerLoop, thread pool, wall clock) is what makes the suite behave differently per runtime. The `Awaitable` blocks are deleted rather than repaired: in the new design the `Awaitable` tests come from the same source lines as the UniTask tests, so a hand-maintained copy has no place.

## 9. What the rewrite has to deliver

Measured against the same tools:

| Metric | 1.4.1 | Target (gate) |
|---|---:|---:|
| Mutation score, sync + UniTask build | 72.4% | ≥ 95% |
| Mutation score, `Awaitable` build | not measurable | ≥ 95% |
| Line / branch coverage, each build | 77.6% / 60.8% | ≥ 99% / ≥ 95% |
| Public members without a test reference | 34 + 121 (§5) | 0 |
| Behavior mutants killed | 38 / 72 | 72 / 72 |
| Tests that depend on PlayerLoop, threads or the clock | 129 | 0 (outside a small Unity smoke set) |
| Runtimes with identical, deterministic results | 2 of 5 | 5 of 5 |

The gates, their ratchet from today's baseline to these targets, and the split into issues are in [test-architecture.md](test-architecture.md).

## Reproduction

Use `develop` from `9f02fe1` (see "Which tree was measured" in §1) to `4f8a5c6`; later commits change the runtime (the 1.5.0 fixes, #116 and #118) and the legacy tests (#63). All commands run in `dotnet/`. The coverage and Stryker commands run in a checkout of that range (`git worktree add <dir> 4f8a5c6`); the coverage step changes three tracked files (the test project, `Directory.Packages.props` and a lock file), so undo that before committing anything. The behavior-mutant runner and the API scan are tools of #63: run them from a current checkout; the runner takes the commit with `--rev`, and the scan takes the two assemblies built in the old checkout.

```sh
# coverage: 77.6% line, 60.8% branch (Debug build; the per-file table of §3 merges the classes of one file)
dotnet add tests/NOPE.Tests package coverlet.collector --version 6.0.4
dotnet test tests/NOPE.Tests -c Debug -f net9.0 --collect:"XPlat Code Coverage" \
  -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include="[NOPE.Runtime]*"

# mutation score: 72.36% (Stryker 5.x does not install on the .NET 9 SDK; 4.16.0 does)
dotnet tool install dotnet-stryker --version 4.16.0 --tool-path .tools
cd tests/NOPE.Tests
../../.tools/dotnet-stryker --project NOPE.Runtime.csproj --target-framework net9.0 \
  --configuration Release --mutation-level Complete
cd ../..

# behavior mutants: 38 of 72 (works on a snapshot of 4f8a5c6, about 8 minutes;
# requires the tools from a checkout at 936f454 or earlier, before #234 removed --tests legacy)
dotnet run -c Release --project tools/BehaviorMutants -- --tests legacy --rev 4f8a5c6

# API reference scan: 166 of 202
dotnet build tests/NOPE.Tests -c Release -f net9.0                     # in the old checkout
dotnet run -c Release --project tools/ApiCoverage -- \
  <old>/dotnet/src/NOPE.Runtime/bin/Release/netstandard2.1/NOPE.Runtime.dll <old>/dotnet/tests/NOPE.Tests/bin/Release/net9.0/NOPE.Tests.dll
```

Notes on the Stryker command:

- Coverage analysis `perTest` is the default of Stryker 4.16.0 (the log says "Capture mutant coverage using 'CoverageBasedTest' mode"). The command line has no option for it; to set it explicitly, pass a config file with `-f`: `{"stryker-config":{"coverage-analysis":"perTest"}}`.
- Expected log: 679 mutants created, 8 compile errors, 197 ignored ("Removed by block already covered filter"), 115 without coverage, 359 tested, final score 72.36%. An independent rerun during the review of this document gave the same numbers for every row of the per-file table in §3.

#63 turned these commands into the tools under `dotnet/tools` (see [README.md](README.md#measuring)). Their `--tests legacy` option ran the legacy tests alone, as above; both `--tests legacy` options were removed once all legacy tests were deleted (from `BehaviorMutants` in #234 and from `Measure` in #245), so repeating the legacy runs requires a checkout at `936f454` or earlier.
