# Contributing to NOPE

NOPE (`com.kwanjoong.nope`) is a Unity package that provides `Result<T, E>` and `Maybe<T>`. This guide covers how changes get into it.

- [Repository layout](#repository-layout)
- [Branches and pull requests](#branches-and-pull-requests)
- [Backward compatibility and breaking changes](#backward-compatibility-and-breaking-changes)
- [Coding standards](#coding-standards)
- [Adding or changing an async overload](#adding-or-changing-an-async-overload)
- [Running the checks locally](#running-the-checks-locally)
- [CHANGELOG](#changelog)
- [Versioning and releases](#versioning-and-releases)
- [Reviews](#reviews)

## Repository layout

| Path | Contents |
|---|---|
| `Packages/Unity-NOPE/` | **The package** (what users install). Runtime sources: `Runtime/Core/{Result,Maybe}` |
| `Assets/Tests/` | NUnit tests (Unity Test Framework), shared with the .NET test run |
| `Packages/Unity-NOPE/Samples~/` | The importable samples (*Basics*, *Async with UniTask*, *CSharpFunctionalExtensions interop*), listed in `package.json`; compiled in Unity by the *Unity samples* workflow ([dotnet/migration/Unity](dotnet/migration/Unity/README.md)) |
| `dotnet/` | Out-of-Unity build: analyzers, public API gate, CoreCLR tests, benchmarks, and the source of the analyzers the package ships ([dotnet/README.md](dotnet/README.md)) |
| `docs/` | Design notes (`docs/design/`) and process docs (`docs/process/`) |
| `.github/` | CI workflows, issue and PR templates |

The repository root is a Unity project (editor version in `ProjectSettings/ProjectVersion.txt`). The package supports Unity **2022.3+**.

## Branches and pull requests

```
feature/fix branch ──PR──▶ develop ──release PR (release/vX.Y.Z)──▶ main ──tag vX.Y.Z──▶ OpenUPM
```

- **`develop`** is the integration branch. Start every change from `origin/develop` and open the PR **into `develop`**.
- **`main`** is the last release. It changes only through a release PR from `develop`, which the maintainer approves.
- Nobody pushes directly to `develop` or `main`, and nobody creates tags or GitHub Releases by hand. OpenUPM publishes every `v*` tag permanently.
- Work from an issue. The PR description says `Closes #<n>` (or `Part of #<n>`) and fills in the [PR template](.github/pull_request_template.md): compatibility, runtimes tested, and the review link.
- Keep PRs small and focused. Put mechanical changes (formatting, renames) in their own commit, separate from logic changes.
- Every CI check must be green before merge.

## Backward compatibility and breaking changes

NOPE is **backward compatible by default**. A change is *breaking* when it:

- removes or changes any public type or member: signature, parameter name or default, return type, generic constraint, `struct`/`class`, `readonly`, ...,
- changes observable behavior: return values, exception type or message contract, when callbacks run, async continuation/cancellation semantics, allocation guarantees that users rely on, or
- raises the minimum Unity version or adds a required dependency.

Breaking changes are **never implemented first**. The process:

1. Open an issue with the **Breaking change proposal** template. It gets the `breaking-change` + `needs-approval` labels.
2. The maintainer decides on the issue. On approval they remove `needs-approval` and comment.
3. Only then open the PR, linking the approved issue in the PR template's breaking-change checkbox. Where possible, add the new API first and mark the old one `[Obsolete]` in a minor release; remove it in the next major.

### Public API gate

`dotnet build` compares the runtime's public API with `dotnet/api/{core,modules,unitask,awaitable}/PublicAPI.*.txt` (one set per scripting define; `modules` is the set of the Unity adapters that needs a built-in module, `NOPE_WEBREQUEST_SUPPORT` / `NOPE_JSONSERIALIZE_SUPPORT`, but no flavor) and fails on any difference:

- **New public API** → `RS0016`. Add the symbol to the matching `PublicAPI.Unshipped.txt`. The IDE quick fix, or `dotnet format analyzers NOPE.sln --diagnostics RS0016` run from `dotnet/` (so its `global.json` SDK pin applies), writes the line for you. The diff of that file is the API review.
- **Removed or changed public API** → `RS0017`. This is a breaking change, so follow the process above. Do not edit `PublicAPI.Shipped.txt` to silence it.
- **New public API also needs one call in the coexistence smoke test** (#109): `NopeSurface` in [`dotnet/tests/NOPE.Coexistence/Unity/Assets/Coexistence/AllNamespaces.cs`](dotnet/tests/NOPE.Coexistence/Unity/Assets/Coexistence/AllNamespaces.cs) uses every public type, extension-method family (name and receiver) and static method name, next to every namespace of UniTask, R3, VContainer and MessagePipe. The jobs *Coexistence* (.NET) and *Coexistence in Unity* fail until it does, and fail when a new name collides with one of those libraries ([its README](dotnet/tests/NOPE.Coexistence/README.md)).

## Coding standards

- **Language level: C# 9**, the level Unity 2022.3 / 6000.x compile with. The `dotnet/` build enforces it (`LangVersion 9.0`), so newer syntax fails CI.
- The runtime must compile **without UnityEngine** unless `NOPE_AWAITABLE` is defined. Put `using UnityEngine;` and any Unity API inside `#if NOPE_AWAITABLE`. UniTask code goes inside `#if NOPE_UNITASK`. The `NOPE_UNITASK` and `NOPE_AWAITABLE` blocks of `Packages/Unity-NOPE/Runtime` are generated from one template (next section); do not write them by hand.
- Formatting and style come from [`.editorconfig`](.editorconfig) (Allman braces, 4 spaces, LF, no trailing whitespace, no unused usings). `dotnet format --verify-no-changes` enforces it in CI.
- Analyzers: .NET analyzers (`AnalysisMode` *Recommended*) run with **warnings as errors** on the runtime. Fix the finding; if a rule really doesn't fit, turn it down in `dotnet/build/NOPE.Runtime.globalconfig` with a written reason, in the same PR.
- Any new file or folder under `Packages/Unity-NOPE/` needs its Unity `.meta` file, with a fresh GUID, committed. Unity ignores assets without one in an immutable (registry) package.
- The analyzers the package ships (`Packages/Unity-NOPE/Runtime/Analyzers/NOPE.Analyzers.dll`) and their code fixes (`NOPE.Analyzers.CodeFixes.dll`, next to it) are built from `dotnet/src/NOPE.Analyzers` and `dotnet/src/NOPE.Analyzers.CodeFixes`, and the DLLs are committed. After any change to those sources, run `python3 .github/scripts/check_analyzer_binary.py --write` and commit the DLLs in the same PR: CI rebuilds them on Linux and Windows and fails when the bytes differ. The same check fails on any other binary in the package, and on any other `.meta` that imports a plugin or carries the `RoslynAnalyzer` label. `NOPE001` is a `Warning` by default and `NOPE002` is off (the maintainer's decision in #146). A rule that is a warning by default fails the build of a project that treats warnings as errors wherever it reports, so a new rule at `Warning`, a rule turned on by default, a raised severity, and a rule that reports more than before all need the maintainer's approval and a CHANGELOG entry that says so ([dotnet/README.md](dotnet/README.md#the-analyzers-of-the-package)).
- Performance work: do not trade real-game performance for micro-benchmark wins. Include BenchmarkDotNet numbers (`dotnet/benchmarks`) with the environment header, before and after. Pull requests are measured on CoreCLR; to measure a branch in the Mono and IL2CPP players as well, run Actions → *Benchmark players* → *Run workflow* on the branch (or `gh workflow run benchmark-players.yml --ref <branch> -f suite=nightly`; `suite=pre-release` for IL2CPP *Master*). No pull request check runs the players; the nightly does ([`dotnet/benchmarks/Regression/README.md`](dotnet/benchmarks/Regression/README.md#players-phase-2)). No pull request check compiles `dotnet/benchmarks/Regression/Player/` or the catalogue's Unity-only code (`#if UNITY_5_3_OR_NEWER`) either: when you change them, dispatch the players on your branch before you ask for review, and link the run.

## Adding or changing an async overload

Every async overload exists twice, once per backend: UniTask behind `NOPE_UNITASK` and `UnityEngine.Awaitable` behind `NOPE_AWAITABLE`. Both copies are generated from one template by `dotnet/tools/AsyncOverloads` (#101, [its README](dotnet/tools/AsyncOverloads/README.md) has the syntax). You write the synchronous code by hand, and each async overload once, in the template of its file. CI runs `check` in *Build, analyzers, API gate, tests* and fails when a generated block differs from its template.

The first users are #81, #91 and #105: any async overload they add goes through a template. The example below adds the async overloads of #91's `TapError`. It shows the steps; the operation itself is #91's to add.

**1. Write the synchronous method by hand, and mark where the overloads go.** In a new file, `Packages/Unity-NOPE/Runtime/Core/Result/ResultExtensions.TapError.cs`, the first marked pair holds the `using` of each backend; each further pair holds the `@block` of the template that its markers name after a `#` (#273). Leave the pairs empty; `generate` fills them. The marker names the template (and the block), and the pairs are UniTask, one blank line, Awaitable:

```csharp
using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapError.template
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapError.template
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<T, E> TapError<T, E>(
            this Result<T, E> result,
            Action<E> action)
        {
            if (result.IsFailure)
                action(result._error);
            return result;
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapError.template#TapError
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapError.template#TapError
#endif
    }
}
```

In an existing file, the pairs are already there: add your overloads to the template's `@block` that the pair's markers name. Pairs are matched by that name, so moving a pair (with its markers) in the file needs no change of the template.

**2. Write the template**, `dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapError.template` (the path of the runtime file under `Runtime/Core`). It holds the three shapes once: `$Task` is `UniTask` or `Awaitable`, and `@fastpath` gives the async-source overload with a synchronous delegate #82's fast path in the UniTask block:

```text
@// The async overloads of Packages/Unity-NOPE/Runtime/Core/Result/ResultExtensions.TapError.cs, for both backends (#101).
@// Syntax: dotnet/tools/AsyncOverloads/README.md. After a change, run in dotnet/: dotnet run -c Release --project tools/AsyncOverloads -- generate
@block TapError
        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// </summary>
        public static async $Task<Result<T, E>> TapError<T, E>(
            this Result<T, E> result,
            Func<E, $Task> asyncAction)
        {
            if (result.IsFailure)
                await asyncAction(result._error);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// </summary>
@fastpath
        public static async $Task<Result<T, E>> TapError<T, E>(
            this $Task<Result<T, E>> asyncResult,
            Action<E> action)
        {
            var result = await asyncResult;
            if (result.IsFailure)
                action(result._error);
            return result;
        }

        /// <summary>
        /// Executes the given action if the Result failed, then returns the original Result as-is.
        /// </summary>
        public static async $Task<Result<T, E>> TapError<T, E>(
            this $Task<Result<T, E>> asyncResult,
            Func<E, $Task> asyncAction)
        {
            var result = await asyncResult;
            if (result.IsFailure)
                await asyncAction(result._error);
            return result;
        }
```

**3. Run `generate`** in `dotnet/`:

```text
$ dotnet run -c Release --project tools/AsyncOverloads -- generate
generated Packages/Unity-NOPE/Runtime/Core/Result/ResultExtensions.TapError.cs
generated blocks are up to date (1 file(s) written, 32 template(s))
```

The file now has `using Cysharp.Threading.Tasks;` and `using UnityEngine;` in the first pair, and both backends' overloads in the second. The UniTask overload marked `@fastpath` comes out in #82's shape:

```csharp
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<T, E>> TapError<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action<E> action)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<T, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().TapError(action);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<T, E>>(ex);
            }

            if (!completed) return TapErrorCore<T, E>(asyncResult, action);
            return new UniTask<Result<T, E>>(outcome);
        }

        private static async UniTask<Result<T, E>> TapErrorCore<T, E>(
            UniTask<Result<T, E>> asyncResult,
            Action<E> action)
#else
        public static async UniTask<Result<T, E>> TapError<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action<E> action)
#endif
        {
            var result = await asyncResult;
            if (result.IsFailure)
                action(result._error);
            return result;
        }
```

`list` shows what you added, one row per overload and backend (file, backend, method, shape, fast path; tab-separated, aligned here):

```text
$ dotnet run -c Release --project tools/AsyncOverloads -- list | grep TapError
Result/ResultExtensions.TapError.cs  UniTask    TapError(this Result<T, E> result, Func<E, UniTask> asyncAction)                  sync source, async delegate
Result/ResultExtensions.TapError.cs  UniTask    TapError(this UniTask<Result<T, E>> asyncResult, Action<E> action)                async source, sync arguments  yes
Result/ResultExtensions.TapError.cs  UniTask    TapError(this UniTask<Result<T, E>> asyncResult, Func<E, UniTask> asyncAction)    async source, async delegate
Result/ResultExtensions.TapError.cs  Awaitable  TapError(this Result<T, E> result, Func<E, Awaitable> asyncAction)                sync source, async delegate
Result/ResultExtensions.TapError.cs  Awaitable  TapError(this Awaitable<Result<T, E>> asyncResult, Action<E> action)              async source, sync arguments
Result/ResultExtensions.TapError.cs  Awaitable  TapError(this Awaitable<Result<T, E>> asyncResult, Func<E, Awaitable> asyncAction)  async source, async delegate
```

**4. Forgetting `generate` fails CI.** Add a fourth overload to the template and push without running `generate`, and `check` (the CI step, or `dotnet test`) says:

```text
$ dotnet run -c Release --project tools/AsyncOverloads -- check
Packages/Unity-NOPE/Runtime/Core/Result/ResultExtensions.TapError.cs(97): differs from what Templates/Result/ResultExtensions.TapError.template generates: the template changed without `generate` or the block was edited by hand. Change the template, then run `generate`.
    file:      #endif
    generated: (blank line)
1 problem(s). Fix the template or the file, then run in dotnet/: dotnet run -c Release --project tools/AsyncOverloads -- generate
```

It exits with 1. The same message names a hand edit inside a generated block, with the line that differs (`file:      await asyncAction(result._error).ConfigureAwait(false);` / `generated: await asyncAction(result._error);`): change the template instead, and run `generate`. A hand-written `#if NOPE_UNITASK` without the marker fails too (`a hand-written '#if NOPE_UNITASK'. Async overloads are generated: …`); a file that cannot be generated would be listed, with the reason, in `dotnet/tools/AsyncOverloads/HandWritten.cs`, which is empty since #206. Async code that needs one of Unity's modules is generated with `@condition <symbol>` in its template, as the web-request adapter is.

**5. The rest of the PR**, as for any new public API:

- the `.meta` file of a new runtime file (see [Coding standards](#coding-standards));
- the new symbols in `PublicAPI.Unshipped.txt` (`RS0016`, see [Public API gate](#public-api-gate)): the async overloads in `dotnet/api/unitask/` and `dotnet/api/awaitable/`, a new synchronous method in `dotnet/api/core/`;
- tests for both flavors: gate 6 wants an `_Awaitable_` twin of every `_UniTask_` suite test ([Test suite gates](#test-suite-gates));
- for each new `@fastpath`, one more in `FastPathOverloads` (`Assets/Tests/Suite/Contract/ReceiverStateTests.cs`); a test of the tool fails until the two counts agree;
- a CHANGELOG entry.

**Changing an overload** that exists already works the same way: edit the template, run `generate`, and commit both. Commit the template and the generated text in the same commit, so `check` passes on every commit. A difference that exists in one backend only goes into an `@uniTask` or `@awaitable` section, with an `@//` line that says why ([README](dotnet/tools/AsyncOverloads/README.md#template-syntax)).

**A state overload of an async shape goes on a shared core** (#238). It is a method that is not `async`: it passes its receiver, its state and its callback to `AsyncCore$Task.Then`, `ThenAwait` or `ThenTap` (`Templates/AsyncCore.template`) and names a step, a `private struct` without fields that holds what the overload does around the `await`s. Copy the nearest one, `Check` in `Templates/Result/ResultExtensions.Check.template` for example; [the README](dotnet/tools/AsyncOverloads/README.md#the-shared-cores) describes the cores. An `async` method of its own would add 7 to 10 KB to every IL2CPP player at Minimal stripping whether a game calls it or not, and the code-size gate counts that; on a core it is about 2.5 KB (macOS arm64; about 4.6 KB on the gate's Linux x64). For a `@fastpath` on such an entry, add one to `SharedCoreEntries` in `ReceiverStateTests.cs` as well as to `FastPathOverloads`.

**Two traps:**

- `generate` replaces everything inside a generated block, so whatever you type there is lost. Type it into the template.
- `dotnet format` in fix mode (without `--verify-no-changes`) can rewrite a generated block, and `check` then reports a hand edit. Put the change into the template and run `generate`.

**Merge conflicts.** Two branches that add overloads to the same template conflict twice when merged: in the template, and in the generated blocks of its file.

- Resolve the template only, then run `generate`. It rewrites every generated block from the resolved template, conflict markers included.
- Never merge a generated block by hand.
- `check` tells the two cases apart:
  - "a merge conflict marker in a generated block": resolve the template, then run `generate`;
  - "a merge conflict marker in hand-written lines": resolve it in the file. `generate` keeps those lines as they are.

Some develop changes break a branch without a text conflict: a change to the tool (`dotnet/tools/AsyncOverloads`, including `Backend.cs` and `FastPath.cs`) since your branch started. Your blocks were generated by the old tool. Merge develop, run `generate` and `check`, and push before the PR is merged.

## Running the checks locally

You need the .NET SDK 9.x; the net8.0 tests also need the .NET 8 runtime. From `dotnet/`:

```sh
dotnet build NOPE.sln -c Release            # all define variants, analyzers as errors, public API gate
dotnet test  NOPE.sln -c Release            # Assets/Tests on CoreCLR (net8.0 + net9.0)
dotnet format NOPE.sln --verify-no-changes  # style gate; run without the flag to fix
dotnet run -c Release --project tools/AsyncOverloads -- check   # the generated async overloads equal their templates
dotnet run -c Release --project benchmarks/NOPE.Benchmarks -f net8.0 -- --filter '*' --job dry
# the executed-test gate, as CI runs it (TestResults is emptied first so old results never count):
rm -rf TestResults && dotnet test NOPE.sln -c Release --logger trx --results-directory TestResults \
  && python3 ../.github/scripts/check_test_counts.py --floors tests/test-floors.json --solution NOPE.sln TestResults/*.trx
```

CI also checks that the tests actually ran (`dotnet/tests/test-floors.json`):

- Every project file (`*.csproj`, `*.fsproj`, `*.vbproj`) under `dotnet/` must be in `NOPE.sln`. CI runs `dotnet test NOPE.sln`, so every test project writes results, and a result from a project without an entry fails. Every entry must name a project of `NOPE.sln`.
- Each entry lists exactly the project's target frameworks. Every framework needs one result with at least `minPassed` passed tests and at least `minPassed` executed tests, so skipped or not-run tests cannot make up the count (one number, or `{"net8.0": n, "net9.0": m}` when the frameworks differ); a result for an unlisted framework fails.
- The passed count may be at most `maxAboveFloor` (10) above `minPassed`. When it is more, raise `minPassed` in your PR, even if the new tests came from PRs merged before it.
- Every folder under `Assets/Tests` with `*.cs` files must be listed in `NOPE.Tests.csproj`, either as compiled (`UnityTestFolder`) or as excluded (`UnityTestFolderExcluded`), and no `*.cs` file may sit directly in `Assets/Tests`.

### Test suite gates

The job *Suite gates* of `.github/workflows/dotnet-ci.yml` and a step of every Unity job enforce the gates of [docs/testing/test-architecture.md §10](docs/testing/test-architecture.md#10-ci-gates) at today's numbers (#73). [docs/testing/README.md, "Gates"](docs/testing/README.md#gates) lists them with their commands. In short: no runtime file may lose mutation score or coverage against [`docs/testing/baseline.json`](docs/testing/baseline.json); a public member that no test references must be on the list of its flavor (`docs/testing/not-yet-referenced.*.txt`); a `_UniTask_` suite test needs its `_Awaitable_` twin; the suite uses no clock, delay or thread hop, no `async` test and no `[UnityTest]` outside `Suite/UnitySmoke`; a skipped test names an open issue; every file under `Assets/Tests` has its `.meta`; and each Unity job runs the tests of the .NET build of its flavor (except the categories `UnityOnly` / `DotnetOnly`) and its smoke tests.

**Raising** a gate is part of the PR that earns it: when your tests raise a number above the baseline (the job summary says so), regenerate `baseline.json` (`dotnet run -c Release --project tools/Measure -- baseline` in `dotnet/`, about 5 minutes: 20 coverage runs and 3 mutation runs per build); when a test references a listed member, remove its line. A runtime file may not hide code from the measurement: a comment Stryker reads as its own (`// Stryker disable all`, also `//Strykerdisable all`), any `#line` directive, an `<auto-generated>` mark or a `.designer.cs` name, or `[ExcludeFromCodeCoverage]` under `Packages/Unity-NOPE/Runtime` fails *Suite gates* unless `docs/testing/measurement-exclusions.txt` lists the file with an open issue. Nor may the suite switch off the banned-API analyzer: a `#pragma warning disable` that names `RS0030` or nothing, a pragma of another shape than `#pragma warning disable|restore <names> // why` (a `/* */` comment on the line, say), a `SuppressMessage` for `RS0030`, or an `.editorconfig` other than the root one (or any `.globalconfig`) fails *Suite gates*. The one exception is a statement whose test is about a thread hop (#179): `docs/testing/thread-hops.txt` names its file, its method (`Namespace.Type.Method`) and the statement with the reason, and where .NET compiles it the statement stands alone between `#pragma warning disable RS0030` and `#pragma warning restore RS0030`; that pair suppresses only the statement's lines, no other pragma and no `SuppressMessage` for `RS0030` is allowed, and a line that matches nothing fails. Adding a line there lowers the gate (below).

**Lowering** a gate fails the check *Ratchet* (`.github/workflows/ratchet.yml`, `.github/scripts/check_ratchet.py`) unless a maintainer approves the loosening for the current head commit (#161): read Ratchet's summary on the head commit, submit a PR review by a user with write, maintain, or admin permission on the repository with `Approve ratchet-loosening for <40-hex head sha>` as the first line of a `COMMENT` review (or an `APPROVE` review; a `COMMENT` review is enough, since the author cannot `APPROVE` their own PR — exact and case-sensitive after trimming spaces, not indented 4+ spaces, with optional notes on later lines; **only the maintainer writes this line — automated agents and reviewers must never write it**), and make sure the `ratchet-loosening` label is on the PR. Both the review's `commit_id` and the 40-hex SHA in the approval line must equal `head_sha`, so the approval is bound to the exact commit whose summary you read and cannot approve a push that arrived afterwards. Any later push — including merging `develop` or pushing to a batch branch — moves the head commit and fails Ratchet again while the PR's merge still loosens a gate, until the maintainer submits a new review with the exact line for the new head; a label applied at PR creation never counts without a review on that head commit. Likewise, for a batch PR that combines a loosening PR, approvals on component PRs do not carry over — the batch PR itself needs the `ratchet-loosening` label and the exact approval line for the batch PR's own head commit. To retract an approval on the current head, dismiss the approving review, edit it to remove the approval line, or remove the `ratchet-loosening` label (a later `CHANGES_REQUESTED` review alone does not cancel an earlier non-dismissed approving review on the same head). Submitting, editing, or dismissing a review (`pull_request_review`), adding or removing any label, editing the PR, or closing or merging another open PR on the same head commit runs the check again (#237), and the check reads the labels, reviews, and reviewer permissions from the API when it starts, so a re-run decides with the state of that moment. Note that a PR runs its own checkout of `.github/workflows/ratchet.yml` and `.github/scripts/check_ratchet.py`, and Ratchet does not flag edits to those files; `.github/CODEOWNERS` (#161), which makes the maintainer the owner of every file, is the trust boundary for changes to the gate itself and to the workflows. Say in the PR why the gate goes down. Lowering is: an entry of `docs/testing/baseline.json` removed, with a lower ratio, a range that reaches lower, or nothing left to measure; a line added to `docs/testing/not-yet-referenced.*.txt`, `dotnet/tests/flavor-parity-exceptions.txt`, `docs/testing/measurement-exclusions.txt` or `docs/testing/thread-hops.txt`; a name or flavor removed from `dotnet/tests/unity-smoke-tests.json`; a floor lowered or removed in `dotnet/tests/test-floors.json`, or its `maxAboveFloor` raised; a symbol removed from `dotnet/build/BannedSymbols.txt`; in `dotnet/benchmarks/Regression/baseline.json` (the regression benchmark gates, #97), `release` moved to a lower version or its `commit` changed under the same `release`, a scenario removed from `catalogue` or its zero-allocation mark cleared (on one framework too: a framework that leaves the mark's list, such as `["net8.0", ...]` becoming `["net9.0"]`; a list that widens, or becomes `true`, raises the gate), or its kind or `ops` changed, or the scenarios reordered, a `since` added to a scenario the file already had, raised, or removed while `release` is older than it (removing it is fine once `release` reaches it, as release step 5 does), an allocation ceiling raised or removed (removing one is fine when `release` moves up), an allocation increase added, raised, widened to both frameworks or re-pointed (its `against` changed), a declared worst case or cross-runtime trade added, re-pointed or widened (a higher bound or player bound, a target or player removed, a player's ratio raised), and, when `release` changes, every allocation increase and declaration kept across the move; in `dotnet/benchmarks/Regression/results/players/noise-floor.json` (the players' time gates, #97), a configuration's time gate moved down (blocking to advisory or informational), its floor widened (a lower low or higher high of `mixed_range`, a higher `mixed_p90_deviation`) or its entry removed; in `docs/testing/code-size-budget.json` (the code-size gate, #83), a reference raised or removed (what `nope` or `both` adds over `base`, per stripping level, in sections or code) or `threshold_percent` or `stale_percent` raised or removed, which is how a PR records that NOPE's code is meant to grow by more than the threshold, and the measurement narrowed or changed: a configuration, a level, a define or a row of a configuration, or a Unity package removed from what the budget names (a budget measured on less would pass a build that leaves code out), or the target, the binary format or an IL2CPP setting it records (`il2cpp_compiler_configuration`, `il2cpp_code_generation`) changed or dropped (another one measures other code); a changed version of Unity, UniTask or the toolchain alone is not a loosening, and the gate itself refuses a run on another Unity version than the budget's; a change to the lines of any `.editorconfig` or `.globalconfig` that switch `RS0030` (or set `root`, `is_global`, `generated_code`, `dotnet_analyzer_diagnostic`); in a `.props`, `.targets` or `.csproj`, a removed line that names the banned-API analyzer, its list or `TreatWarningsAsErrors`, or an added one that names `RS0030`, `RunAnalyzers`, `WarningsNotAsErrors` or the analyzer config files (`docs/testing/README.md`, gate 7, lists every build-file route); a line added to a workflow that hands an analyzer or restore switch to MSBuild or NuGet (`RunAnalyzers: false` in an `env`, a `-p:` of an analyzer, restore or path property, `NoWarn`, `--force-evaluate`, `--configfile`, `NUGET_PACKAGES`; a static scan of the workflow's text, #311); a NuGet package file added to the repository; and deleting one of those files. The check merges the PR's head afresh into the current tip of `develop` and compares the merge with that tip; it judges every open PR into `develop` with the same head commit, and passes a loosening only when each of them carries the label and a commit-bound approval review for that head (the pattern of the Package gate, #152). It fails closed when it cannot judge (a head that does not merge cleanly, a base it cannot find, a list of open PRs that is empty, is not JSON or is not a list of PRs with valid `state`, `head.sha`, `base.ref` and `labels` (#237, #161), an unreadable review or collaborator-permission API response (#161), a file that is not valid JSON; for the benchmark baseline also a repeated key, NaN or Infinity, a `release` that is not `vX.Y.Z`, a `commit` that is not 40 lowercase hex digits, an `ops` that is not a whole number above 0, a `zero_allocation` that is not `true`, `false` or a list of some of the frameworks, a `since` that is not `vX.Y.Z`). A push to `develop` has no PR event payload: there the check accepts a loosening only when the pushed commit is the merge commit of a merged PR that carries the label and has a commit-bound approval review for that merged PR's head commit, so a direct push or unapproved merge that lowers a gate turns `develop` red; approval added to the merged PR afterwards counts once the push run is re-run.

The CI workflow `.github/workflows/dotnet-ci.yml` runs these on Ubuntu and Windows for every PR, and also on macOS for pushes to `develop`/`main`. Unity runs (EditMode/PlayMode on Mono, IL2CPP players) are covered by the Unity workflows and local runner scripts. Each Unity job checks its executed test count per platform against the `unity` section of `dotnet/tests/test-floors.json`, with the same `maxAboveFloor` rule; when you add or remove Unity tests, change those floors in the same PR (`docs/ci-unity.md`). Tick what you ran in the PR template.

## CHANGELOG

User-visible changes go into [`Packages/Unity-NOPE/CHANGELOG.md`](Packages/Unity-NOPE/CHANGELOG.md) under `## [Unreleased]`, using [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) headings: `### Breaking`, `Added`, `Changed`, `Deprecated`, `Removed`, `Fixed`, `Performance`, `Security`. End each entry with the PR or issue number.

The *Package gate* workflow enforces this on every PR into `develop`:

- If the PR changes anything under `Packages/Unity-NOPE/Runtime/`, it must add an entry under `## [Unreleased]`. For changes with no user-visible effect (pure refactor, comments), a maintainer can add the `skip-changelog` label instead.
- **Feature PRs never change `version` in `package.json`**, and never add or remove released sections. Only release PRs do.

*Release rules* judges the PR's own change. Each run merges the PR afresh into the current tip of its base (the base the PR has now, see *When the Package gate runs*) and compares the result with its merge base, which is that tip. So a release that reached `develop` after your branch was cut does not count as your change, and you need not merge `develop` just to make the check pass. What the merge itself does still counts: an entry that slides into a released section when your PR merges fails (see *Back-merge*), and so does a PR that does not merge cleanly. Run it locally with `python3 .github/scripts/release.py pr-check --base-ref origin/develop --target develop`, on your branch or on a merge: it compares HEAD with its merge base with `origin/develop`. When that is not the tip, a notice says so: changes on `develop` after the merge base are not part of the result.

If HEAD and `develop` have more than one merge base (your branch contains a commit that reached `develop` another way: you merged `main`, or stacked the branch on a PR that has merged since), *Release rules* takes the one on `develop`'s first-parent history, where `develop` was, and otherwise the first parent of HEAD. If neither decides, it fails and asks you to merge `develop` into the branch. A fresh merge has one merge base, so in CI this does not come up.

**When the Package gate runs.** On every push to `develop` and `main`, and on these events of a PR into either: opened, synchronize (a push), reopened, edited (a new base, title or body), labeled or unlabeled (any label), and closed (closed or merged). Required checks belong to a commit, not to a PR: the merge box of a PR reads the newest run of the workflow on its head commit, whichever PR or push started that run. So no run judges only the PR of its event. Its first job, *Open PRs on this commit*, asks the API for the open PRs into `develop` or `main` whose head is the run's commit, with their base and labels as they are now. The three required jobs judge each of them on a fresh merge into the current tip of its base, and fail if any of them fails; on a push or a manual run, *Package content* and *Release tooling* also judge the commit itself. So a PR moved from `develop` to `main` is judged as a release PR, the labels that count are the ones on the PR when the run starts (`skip-changelog`, `released-changelog-edit`, `breaking-change`, `needs-approval`), whichever event started it, and an event on a closed PR either judges the open PRs on the same commit again or, when there is none, judges nothing. Two open PRs with the same head commit pass only if both pass; when one of them is closed or merged, the run of that event judges the other one again without it (#158), so a failure that was the closed PR's does not stay on the other one. A job that does not run is skipped under another name, never under its required name: in the list of checks it appears under the text of its condition (`needs.prs.outputs.count …`), because GitHub does not evaluate the name of a skipped job. GitHub counts a skipped job as passed, so a skip under the required name would stand in for a failed or missing result on the same commit. While a run is in progress, the PRs on its commit wait for it. If the first job fails, the required jobs are skipped and the PRs keep waiting until the run is re-run. It fails rather than read a list of PRs it cannot trust as "no open PR": an empty answer (the API prints `[]` when no PR is open), text that is not JSON, or an entry that is not a PR (no whole number, a JSON `true` or `false` included, or labels it cannot read; #158). GitHub takes the workflow file of a PR's run from the PR's last merge commit, the PR's branch merged into its base. So a change to this workflow, or to `gate` and `gate-prs` (they run from the same commit; the checks themselves run on the fresh merge), reaches a PR's events only once its branch or its base contains the change, and every such change leaves gaps for older PRs (#149, #158):

- A PR closed before #152 keeps the #138 file, so a label on it can still hide the checks of an open PR with the same head commit.
- A PR whose merge commit does not contain #158 starts no run when it is closed, so another open PR on its commit keeps a failure that was the closed PR's. Closing a PR into `main` starts a run only when its branch contains #158, or once a release has brought #158 to `main`.
- A PR whose branch does not contain #152, whether cut before it from `develop` or cut from `main` before 1.7.0 brought it there, started no run when its base was changed to `main` while `main` lacked it, and kept the result it had against `develop`. Since 1.7.0, `main` has it.

In each case any later event on the open PR (a label, say) runs the gate for it again. Before you change a PR's base to `main`, merge `develop` into its branch. Renaming the workflow file would separate the old runs, but GitHub then counts the newest run of each file, so an old failure would stay on an open PR until its next push.

The headings also decide the minimum version bump (next section).

## Versioning and releases

NOPE is published on [OpenUPM](https://openupm.com/packages/com.kwanjoong.nope/). OpenUPM watches this repository's tags and **automatically and permanently publishes every new `v*` tag**. A published version can never be changed or deleted. Therefore:

- **Nobody creates tags or GitHub Releases by hand, and nobody pushes test tags to this repository**, not even pre-release ones. Workflows create them only from `main`. Test the workflows in dry-run mode or on a fork.
- `Packages/Unity-NOPE/package.json` `version` is the single source of truth. The tag is always `v<version>`.

### SemVer policy

| Bump | When | `[Unreleased]` headings that require it |
|---|---|---|
| **patch** `x.y.Z` | Bug fixes only | `Fixed`, `Security` |
| **minor** `x.Y.0` | Additive, non-breaking changes, including performance work | `Added`, `Changed`, `Deprecated`, `Performance` |
| **major** `X.0.0` | Only approved `breaking-change` items | `Breaking`, `Removed` |

Previews are only for majors: `X.0.0-preview.1`, then `-preview.2`, ... and finally `X.0.0`. OpenUPM treats them as pre-releases. Version numbers are never skipped, and a major always needs at least one `Breaking`/`Removed` entry. Every `[Unreleased]` bullet must sit under one of the headings above.

**Only the newest line is released.** `main` always carries the newest version line, so a new version must be greater, by SemVer precedence, than **every** existing `v*` tag and than the branch's `package.json` version, and must not be tagged yet. After `2.0.0-preview.1`, the next release from `main` is `2.0.0-preview.2` or `2.0.0`; `1.4.2` or `1.5.0` are refused, because they would publish the 2.0 code as a 1.x version. A fix for an older line needs a `support/v<major>` branch flow, which is not set up yet (#80). Every tag must be `vX.Y.Z` or `vX.Y.Z-preview.N` (ASCII digits). Any other tag (for example `v3.0.0-rc.1`, `3.0.0` or `upm/3.0.0`, forms OpenUPM may read and publish) stops every release check until it is resolved, because "greater than every tag" cannot be decided without it. The newest stable version is marked "Latest" on GitHub; previews never are.

**Graduating a preview.** `X.0.0` after `X.0.0-preview.N` is prepared like any release, but `[Unreleased]` may be empty. The new `[X.0.0]` section combines `[Unreleased]` and every `[X.0.0-preview.*]` section, grouped by heading, so its release notes list everything since the previous stable release (the compare link also starts there). The preview sections stay in the CHANGELOG as history.

These rules are checked three times: by *Prepare release*, by the release-PR gate, and again by *Publish release* on `main` before it tags anything. Any check that cannot read the tags on `origin` fails instead of assuming a tag is free.

### Release steps (maintainer)

0. **Player benchmarks** (#97). The release PR's required check *Release rules (CHANGELOG / version)* runs `players.py release-check` on the PR merged into `main`, and fails until the player benchmarks have measured exactly the files being released. Before you prepare the release:
   1. Make sure `develop`'s head has a passing **full nightly** run of Actions → *Benchmark players* (Mono and IL2CPP *Release*). Until the workflow reaches `main` with this release, the schedule does not run: dispatch it on `develop` by hand, `gh workflow run benchmark-players.yml --ref develop -f suite=nightly` (about 18 minutes). Afterwards the scheduled nightly (18:17 UTC) measures `develop` every day.
   2. Dispatch the **pre-release** suite on `develop`: `gh workflow run benchmark-players.yml --ref develop -f suite=pre-release` (IL2CPP *Master* and IL2CPP *Faster (smaller) builds*, about 40 minutes). A full run is one with the defaults: no `aa`, 3 passes, no `configs`.
   3. Make sure the nightly's tracking issue ("Nightly player benchmarks fail on develop (#97)", opened by `github-actions[bot]`) is closed.
   4. Run the Unity 7 CoreCLR player on a workstation (the suite's README, *Running the players on a workstation*) and keep `players-unity7-coreclr.md` for the release PR. No check verifies this step; the release PR says which machine ran it.

   A run counts when the commit it measured has the same files as the release under `Packages/Unity-NOPE/Runtime`, `dotnet/benchmarks/Regression` (its Markdown, committed results other than `noise-floor.json`, and self-tests aside), `Packages/manifest.json`, the MSBuild files of `dotnet/` and `dotnet/build/`, and the test kit's `AllocAssert.cs`, and its workflow file is the release's (`MEASURED_PATHS` in `players.py`). Only the newest full run of those files decides, per suite, and it must have passed; the dates of commits play no part. So any change to those files on `develop` after the runs (a merged PR, even one written before them) needs both suites run again on the new head; a change elsewhere (documentation, other code, `package.json`, the CHANGELOG) does not. A run older than 48 hours only warns. Check it yourself at any time: `python3 dotnet/benchmarks/Regression/tools/players.py release-check --against origin/develop` (needs `gh`, read-only; it reads the repository from the remote `origin`, or pass `--repo OWNER/NAME`).

   What holds a release here: a checksum that differs from CoreCLR's, a player built without optimization (P-13), a player that holds another variant's assembly (the one-variant check), a failed or missing full run of the released files, and an open tracking issue. **No player time gate blocks today**: Mono, IL2CPP *Release* and IL2CPP *Master* report a slower scenario as a warning in the run's summary, so read those warnings before you prepare. IL2CPP *Release* is advisory because two runs of identical code on AMD EPYC 7763 runners measured L1 at 0.837 ([run 48434852762](https://github.com/kwan3854/Unity-NOPE/actions/runs/48434852762)) and S3 at 1.097 ([run 48440449303](https://github.com/kwan3854/Unity-NOPE/actions/runs/48440449303)); L1 is 16% off in runs of the same code, past the 10% gate, and the noise floor's rule makes a gate advisory then (the suite's README, *The players' noise floor*). A sturdier statistic is #188.
1. **Prepare.** First check the READMEs' numbers against the benchmark page (*The README's charts and numbers*, below). Then Actions → *Prepare release* → *Run workflow* on `develop`, with `version` set to `auto` (the smallest bump the CHANGELOG allows), `major`/`minor`/`patch`, or an exact version. Keep **dry run** ticked first and check the diff and notes in the run summary. Run it again with dry run unticked. The workflow first checks the player benchmarks of `develop`'s head (step 0; a read-only job runs `players.py release-check`, and *Prepare* starts only when it passes; a dry run still shows the diff and notes, and its summary says when the benchmarks hold the release) and that `develop` contains `main` (merge the last back-merge PR before releasing again, otherwise released entries would be listed twice), then validates the version (rules above), bumps `package.json`, renames `[Unreleased]` to `[<version>] - <date>`, pushes `release/v<version>`, and opens the release PR into `main`. It writes nothing that the release PR's *Release rules* would refuse: a date before that of another section, the new section anywhere but right below `[Unreleased]` (with `[Unreleased]` moved below a released section, say), or link definitions that do not match the versions. The PR's body and the run summary say whether the head-to-head suite's CSharpFunctionalExtensions pin is current (`release.py cfe-check`, which runs `headtohead.py cfe-latest` against NuGet, #213): current, not current, or unknown when NuGet cannot be read. A newer CFE does not block the release; moving the pin is the suite's procedure (`dotnet/benchmarks/HeadToHead/README.md`, "A new CFE version") and needs new published runs. Prepared locally instead (`python3 .github/scripts/release.py prepare --version <version> --write`, then push `release/v<version>` and open the PR), `prepare` runs the same player check before it writes anything and stops with the reasons when it fails (for the repository of `origin`; `--repo OWNER/NAME` names another); `--skip-player-benchmarks` skips it locally, but not on the release PR.
2. **Release PR gate.** On the PR into `main`, CI checks that it comes from this repository's `release/v<version>` branch (never a fork), the version follows the same rules as *Prepare release* (bumped compared with `main`, matches the section's headings, nothing skipped), the tag doesn't exist yet, the CHANGELOG section exists and has entries with a plausible date in its heading (a real `YYYY-MM-DD` date, not after tomorrow and not before the date of any other section, wherever that one sits), the section sits right below `[Unreleased]` (where *Prepare release* puts it), the sections `main` already released are unchanged and in the same order, `[Unreleased]` included, `[Unreleased]` is empty, the link definitions at the end of the file match the versions, the player benchmarks allow it (step 0; `players.py release-check` on the PR merged into `main`, in the same check), and the package content is valid. The same check says whether the CFE pin is current (`release.py cfe-check`, #213): a notice when it is, a warning when it is not or when NuGet cannot be read, in the check's annotations and job summary. It never fails the check; an unknown result means asking `headtohead.py cfe-latest` again before merging. When the player benchmarks are what fails, run what step 0 says and then re-run the *Release rules* job (Actions → the run → *Re-run failed jobs*). All other CI gates run as well. No approving review is required (see *One-time repository setup*); the maintainer merges with a **merge commit**.
3. **Publish (after the maintainer's approval).** The push to `main` runs *Publish release*. Its publish job uses the `release` environment and waits until the maintainer approves the deployment (Actions → the run → *Review deployments*); nothing is tagged before that. It then creates the tag `v<version>` and a GitHub Release whose notes are the CHANGELOG section (marked pre-release for `-preview.N`), and opens a back-merge PR from `back-merge/v<version>` (a back-merge commit on top of the released commit) into `develop`. Merge that PR with a merge commit (see *Back-merge* below). Tags are only ever created from `main`: a manual *Publish release* run with dry run unticked (to retry a failed publish) fails on any other branch, and re-running a publish that already created the release does nothing.
4. **Post-release check (automatic).** The same workflow polls `https://package.openupm.com/com.kwanjoong.nope` until the version appears, for up to 60 minutes (the repository variable `OPENUPM_TIMEOUT_MINUTES` or the manual run's input changes this, up to 300). On timeout it warns and opens an issue that links the [OpenUPM build page](https://openupm.com/packages/com.kwanjoong.nope/); it does not fail the run, because the release itself is already done.
5. **Move the benchmark baseline** (after the tag exists; stable `vX.Y.Z` releases only, a preview leaves the baseline on the last stable release). The regression benchmarks (`dotnet/benchmarks/Regression`, #97) measure every PR against the last stable release, which their `baseline.json` names by tag and commit. The release PR cannot move it: the tag does not exist until step 3, and *fetch-baseline* refuses a tag it cannot find. Once `v<version>` exists, push one commit to `back-merge/v<version>` before merging the back-merge PR (or open a PR into `develop` right after it). If a PR merged into `develop` after the cut edited `dotnet/benchmarks/Regression/baseline.json`, first merge `origin/develop` into `back-merge/v<version>` (as in *Back-merge* below): both sides changed the file since the cut, so the branch would conflict with `develop`, and the commit must see the post-cut entries. The commit:
   - sets `release` to `v<version>` and `commit` to the tag's commit (`git rev-parse v<version>^{commit}`);
   - removes the entries made before *Prepare release* cut the release branch: the release carries those gains and costs;
   - keeps the entries of PRs merged into `develop` after the cut, with `against` re-pointed to `v<version>`, because the release does not carry their changes and `develop` does. `git log --oneline -p v<version>..origin/develop -- dotnet/benchmarks/Regression/baseline.json` lists them. A kept ceiling needs no label (dropped, its gain could be lost unnoticed); a kept increase record or declaration needs the label `ratchet-loosening` on the back-merge PR, because the maintainer approves each cost again against the new release (dropped, the back-merge PR's own benchmark run fails on the cost);
   - gives the zero-allocation mark to each scenario the release runs at 0 B, in `baseline.json` and in its `Catalogue/*.cs` flag together: `true` when it is 0 B on both frameworks, a list of the one framework (`["net9.0"]`, `ZeroAllocation.On("net9.0")`) when it is 0 B there only;
   - removes `since` from each scenario whose `since` is `v<version>` or older, with its `#if NOPE_SINCE_...` in `Catalogue/*.cs`: the release has the API, so the scenario counts for both roles from now on. This needs no label. The tooling refuses a `since` that is not newer than `release` rather than reading it as absent, because the release may lack the API (it came with a PR merged after the cut); then raise `since` to the next release instead, which needs the label `ratchet-loosening`.

   Until then every PR is still measured against the previous release, which the job summary warns about. The suite's README, *When a release ships*, has the details, the two cases the kept entries cover, and how the back-merge PR's job summary checks the result.

   Once the move is on `develop`, merge `develop` into every open PR that touches `dotnet/benchmarks/Regression/baseline.json`. Such a PR was measured against the previous release and can still merge cleanly (`develop` does not require branches to be up to date), leaving `develop` with an entry against the previous release or a `since` the release reached. Merged with `develop`, its own benchmark run fails on that entry until it is re-pointed. If one slips through, PRs that do not touch the suite stay green, because the committed file is checked only when the benchmark job measures; the PR that fixes it needs the label `ratchet-loosening` when it re-points an increase record or a declaration, because the Ratchet counts a changed `against` as an entry approved again.

**The dry run on every PR.** *Release tooling* also runs every release step read-only on each PR merged into its base (and on a pushed commit): `publish-plan`, `prepare --version auto --write` (the tree is restored afterwards), and `notes`, with the result in the job summary. A failing publish plan fails *Release tooling*, on purpose (#158): *Publish release* runs the same plan on `main` after the merge and would refuse to tag, so the PR finds out first. It fails when a tag on `origin` is not `vX.Y.Z` or `vX.Y.Z-preview.N` (remove the tag; every release check refuses to decide while it exists, see *SemVer policy*), when the tags on `origin` cannot be read (re-run the job), and when `package.json` names a version that has no tag and whose CHANGELOG section is not releasable. Nothing to prepare is not a failure. Before #152 the shell step ignored a failing plan.

A broken release is never "fixed" by moving or deleting a tag. Release a new patch version instead.

### The README's charts and numbers

The README's charts (`docs/benchmarks/charts/`, #232) are generated from the tables of the [head-to-head page](docs/benchmarks/head-to-head.md), with the page's rules: a NOPE/CFE ratio is drawn only when the page publishes it and a second run reproduced it, and a withheld comparison is drawn as withheld. A time comparison leads with its speed-up ("2.9× faster than CFE", or "CFE 2.0× faster"), computed from the unrounded ratio, with the page's ratio after it. Each chart comes in two widths with the same type sizes: 480 units for phones and 720 (`-wide.svg`) for wider screens; the READMEs center each chart and pick the file with `<source media>`, dark first. A chart and its caption link to the page section that holds the chart's numbers (`charts.py` finds it on the page and fails when no one section does; the time and allocation charts draw every series, so theirs is the page's top) and to its table in the table view; `test_charts.py` checks that the four READMEs link there.

- **When the head-to-head data changes** (`headtohead.py publish`, `sizes-publish` or `page`), regenerate the charts in the same commit: `python3 dotnet/benchmarks/HeadToHead/tools/charts.py`. The *Docs* workflow runs `charts.py --check` on every PR and push and fails while a chart, or its table view `docs/benchmarks/charts/README.md`, differs from the committed tables. Look at the new charts in light and dark before you commit; the table view lists every number they draw.
- **Check the README's claims against the page** before each release, and in any PR that changes the page: every number the four READMEs quote in their text (the bullets of *Why NOPE*, the chart captions and their run ids, the paragraphs under the charts, *When CSharpFunctionalExtensions is the better choice*) and the guides' *Performance* and *When CSharpFunctionalExtensions is the better choice* pages. Each must be on the page, for the runtime, CPU and run it names, and a ratio the page withholds is never quoted as a result. A speed-up in the text is the one the charts draw (the table view's *At a glance*); never work one out from a rounded ratio. The text is not generated, so no check reads it; `test_charts.py` only checks that each ratio the READMEs quote is on the page, each speed-up (2.9×, 2.9배, 2.9 倍) is in the table view, and each run id is a run of the charts.
- **Links.** The *Docs* workflow also runs `.github/scripts/check_doc_links.py`: every relative link and anchor of the READMEs, the guides (`Packages/Unity-NOPE/Documentation~`) and this file must resolve, and each README keeps the anchors `.github/scripts/doc-anchors.json` lists (old section anchors, and `README.md#analyzers`, the analyzers' help link). Renaming a heading that a link or that list uses fails the check; add an `<a id="...">` with the old anchor, or update the links.

### Package content gate

The *Package gate* workflow also checks the package folder on every PR. Everything under `Packages/Unity-NOPE/` ships to users, so it must contain exactly what Unity needs:

- Every file and folder has a `.meta` file (except hidden and `~`-suffixed paths, which Unity ignores), there are no orphan `.meta` files, and GUIDs are unique.
- No build or tool artifacts (`bin/`, `obj/`, `*.csproj`, `*.sln`, lock files, ..., matched case-insensitively, so `Bin/` counts too). Files that Unity should not import go outside the package or into a `Folder~/`.
- `package.json` keeps the name `com.kwanjoong.nope` and a valid version, and has no `"private": true` (a private package cannot be published). Raising the minimum `unity` version requires an approved breaking-change issue (the PR carries `breaking-change` without `needs-approval`); the release PR of the next major ships it.
- No dependencies (#83). `package.json` lists none, and every assembly definition that Unity compiles from the package (not those under `Samples~`) has no `precompiledReferences` and references only `UniTask` (the optional backend, by name or by the GUID of its asmdef) or another of the package's own assemblies; every assembly definition reference (`.asmref`) adds its folder to one of the package's own assemblies (not to UniTask's: NOPE's sources would then compile into UniTask). Extensions count in any case (`.ASMDEF` too, as Unity reads them). No `csc.rsp` or `mcs.rsp` anywhere in the package: a response file gives an assembly defines, references and options that no asmdef shows. No symbolic link either: the checks would not read what it points at. No label turns this off: a dependency would be a breaking change, and the check itself would have to change in a reviewed PR.
- No linker roots (#83). No `link.xml` anywhere in the package, and no C# source of it names `Preserve`, `RequireDerived`, `RequireImplementors`, `RequiredMember`, `RequiredInterface`, `RequireAttributeUsages`, `AlwaysLinkAssembly`, `DynamicDependency`, `DynamicallyAccessedMembers` or `RuntimeInitializeOnLoadMethod` (with or without `Attribute`), or `IUnityLinkerProcessor` (comments and strings do not count). The sources under `Samples~` are read too: an imported sample is the game's own code, and a root there would keep NOPE's code in the game's player. NOPE runs in stripped players without them. The workflow *Code size and stripped players* is what shows that it does.
- `npm pack --dry-run` ships exactly the tracked files.

Run the same checks locally: `python3 .github/scripts/release.py package-check` and `python3 .github/scripts/release.py pr-check --base-ref origin/develop --target develop`.

### First release (bootstrap)

*Prepare release* and the manual *Publish release* run are `workflow_dispatch` workflows. GitHub only offers those once the workflow file is on the default branch (`main`), and `main` gets the workflows through the first release PR. So the first release is prepared by hand; everything after that runs as described above.

```sh
git fetch origin --tags
git switch -c release/next origin/develop
python3 .github/scripts/release.py prepare --version auto --write   # validates, bumps package.json, dates the CHANGELOG
v=$(python3 .github/scripts/release.py version)
git branch -m "release/v$v"
git commit -am "Release v$v"
git push origin "release/v$v"
python3 .github/scripts/release.py notes --version "$v" > /tmp/notes.md
gh pr create --base main --head "release/v$v" --title "Release v$v" --body-file /tmp/notes.md
```

What runs, and what does not, for that first release:

| Step | Runs? |
|---|---|
| Release PR into `main`: *.NET CI*, *Package gate* (package content, release rules for `main`, tooling tests), Unity workflows | Yes. `pull_request` workflows run from the PR's own files, so they don't need to be on `main` yet. Because you open this PR with your own account, CI starts without `RELEASE_TOKEN`. |
| Merge → push to `main` → *Publish release* (plan, tag + Release, back-merge PR, OpenUPM check) | Yes. Push workflows run from the pushed commit, which now contains them. |
| *Prepare release* / manual *Publish release* dispatch | Not until the release PR is merged. From then on they are available. |

### Back-merge

The release commit only adds a `## [<version>] - <date>` line above the headings `[Unreleased]` had when the release branch was cut. If `develop` got new bullets under one of those headings afterwards, git merges the back-merge PR **without a conflict** and those bullets end up inside the released section, where they would never be released. *Release rules* on the back-merge PR therefore compares every released section of the merge result (its date and its lines) with `main` and fails if one differs, listing the extra or missing lines. To fix it:

```sh
git fetch origin
git switch back-merge/v<version>
git merge origin/develop                 # the same merge GitHub shows
# move the listed bullets from '## [<version>]' back under '## [Unreleased]' in Packages/Unity-NOPE/CHANGELOG.md
git commit -am "Back-merge: keep post-cut entries in [Unreleased]"
git push
```

**Merge it right after a fresh check.** `develop` does not require branches to be up to date (`strict: false`), so the PR can be merged with a green check that is older than `develop`. A bullet merged into `develop` after that check still slides into the released section. Therefore, right before merging the back-merge PR, merge `develop` into `back-merge/v<version>` (the same commands as above) and wait for *Release rules* to pass on that push. Three later checks catch a slide that gets through anyway, whether it adds a bullet, extends an existing one (also on a wrapped continuation line), or moves one to another heading. They compare each released section's entries (a bullet with its continuation lines, under its `###` heading); re-wrapping the same words or changing blank lines only warns: *Release rules* fails on a PR into `develop` whose merge result changes the bullets of a released section, *Prepare release* refuses to run while a released section on `develop` differs from `main`, and the release-PR gate refuses a release branch whose released sections differ from `main`.

A deliberate edit of released CHANGELOG text (a typo fix, say) is allowed explicitly: label the PR `released-changelog-edit`, and tick *allow_released_edits* when running *Prepare release*. The checks then only warn. The date in a released heading counts as released text too, and so does the order of the sections, `[Unreleased]` included (a released section above it, or `[Unreleased]` below a released one, would make the next release land in the wrong place); a line below a link definition (`[x]: url`) belongs to its section, except for the block of definitions at the end of the file. That block must be the last lines of the file and match the versions, as *Prepare release* writes it: `[Unreleased]` compares the newest version with `HEAD`, then one line per version, newest first, compares it with the release before it (a version with no older section may compare with a lower one, or name its tag; a stable version never compares with a preview). A definition right above the block, with only blank lines between, counts as part of it, so it must be one of these lines too: a reference link's definition goes before the last entry of its section. No label relaxes this (#158): a line after the block would make the block part of the oldest section, and every later release PR, which adds its link to the block, would change that released section. Put such a line above the definitions. A section that is there twice (two `## [1.5.0]` headings, or two `## [Unreleased]`) fails *Release rules* on every PR, and *Prepare release* refuses it: every check and the release notes read only the first, so the second would never be checked; no label relaxes it. The back-merge itself also refuses a released section that `main` does not have, and a changed date.

The back-merge branch must be named `back-merge/v<package.json version>`. Any other `back-merge/...` branch fails *Release rules*; *Publish release* refuses to reuse an existing `back-merge/v<version>` branch that does not contain the released commit.

**The back-merge PR gets checks of its own.** Required checks belong to a commit, and the released commit is `main`'s head, which already has the results of `main`'s push runs. Before #136, `back-merge/v<version>` pointed at that commit, and the push run had reported *Release rules* there as skipped, which GitHub counts as passed; that is how #135 merged without a *Release rules* run of its own. Two things prevent it now:

- *Publish release* creates the branch with a back-merge commit on top of the released commit (same tree, `.github/scripts/back-merge-branch.sh`), so the PR's head is a commit that no push run has checked. Every required check of the PR, *Release rules* included, must come from the PR's own runs, on the merge into `develop`. A branch that an older run left at the released commit itself gets that commit when the job runs again.
- A push never reports a check under the name *Release rules (CHANGELOG / version)* for the pushed commit itself: it judges only the open PRs whose head is that commit, as PRs into their base, and with none it skips the job under another name (see *When the Package gate runs*). So a PR whose head is a commit of `main` or `develop`, such as a back-merge opened by hand from `main`, gets *Release rules* from a push run only by being judged as itself.

The back-merge PR is opened by GitHub Actions, so its checks do not start on their own: the runs show *action_required* until a maintainer clicks *Approve and run* (or closes and reopens the PR), unless `RELEASE_TOKEN` is set. Until they have run and passed, the required checks of the PR's head are missing, so the PR cannot merge.

### One-time repository setup (maintainer)

Applied by the maintainer on 2026-12-08 and extended since. The list below is what `gh api repos/kwan3854/Unity-NOPE/branches/<branch>/protection/required_status_checks` returned on 2026-12-15 (#122); when protection changes, change this list in the same step.

- Branch protection on `develop` and `main`: a PR is required with **0 required approvals**, `enforce_admins` is on, and branches need not be up to date before merging (`strict: false`). These 14 status checks are required on both branches (exact names):
  - *.NET CI*: `Build, analyzers, API gate, tests (ubuntu-latest)`, `Build, analyzers, API gate, tests (windows-latest)`, `Format (dotnet format --verify-no-changes)`, `Benchmark smoke (BenchmarkDotNet --job dry)`, `Compile with NOPE_UNITASK + NOPE_AWAITABLE`, `Suite gates` (#133).
  - *Package gate*: `Package content (.meta, artifacts, package.json, npm pack)`, `Release rules (CHANGELOG / version)`, `Release tooling tests + dry run`.
  - *Benchmark regression*: `Benchmark regression, CoreCLR (net8.0)`, `Benchmark regression, CoreCLR (net9.0)` (#97; dotnet/benchmarks/Regression/README.md).
  - *Unity Runtime Tests*:
    - `Mono (EditMode + PlayMode) — Unity 6000.0.85f2`, added after its first green run (#122). When the Unity license secrets are missing, this matrix job is skipped under its unexpanded name (`… Unity ${{ matrix.unityVersion }}`). The required check then stays pending rather than passing (docs/ci-unity.md).
    - `Mono (EditMode + PlayMode) — Unity 2022.3.62f2`, required since #124 made it green. It is the same matrix job, so it is skipped the same way.
    - `Mono (EditMode + PlayMode, Awaitable) — Unity 6000.0.85f2` (#133).
- Two more checks are required on **`develop` only**, for 16 there:
  - `Ratchet` (#133, #73). Never require `Ratchet` on `main`. `.github/workflows/ratchet.yml` runs only for PRs into `develop`, because a release PR carries changes that were each judged on their own PR into `develop`. A release PR into `main` would wait for it forever.
  - `Code size and stripped players` (`.github/workflows/code-size.yml`, #83). It is on `develop` only like `Ratchet`, because the workflow runs only for PRs into `develop` and for pushes to `develop`.
    - It runs on every such PR. It passes at once when the PR changes nothing the gate builds.
    - Its Unity jobs are never required: `Code size, IL2CPP players (…)` and `Code size, stripped players (Mono at every level, IL2CPP at High)`.
    - A PR from a fork that changes the gate's inputs fails it, because forks get no Unity secrets. Push the change to a branch of this repository and open the PR from there.
    - A dispatch of the workflow on such a branch builds the branch's head as it is, not its merge into `develop`, so it does not judge the PR.
    - A PR retargeted to `develop` from another base gets no run of the workflow from the retarget, because the workflow does not run on `edited`. Push to the PR, or close and reopen it.
    - Strict up-to-date checks are off on `develop`, so two PRs that each pass can together put `develop` over the budget (#224). The push run that judged the merge then opens or updates the issue "The code-size gate fails on develop (#224)". A later PR's failure names `develop`'s last push run that built the players; that growth is not the later PR's.
- Not required:
  - the macOS leg (push only) and `Check Unity license secrets`;
  - the other Unity jobs, all green in `develop`'s recent runs: `Mono (EditMode + PlayMode) — Unity 6000.6.12f1`, `Mono, debug C# (EditMode + PlayMode) — Unity 6000.0.85f2`, `IL2CPP (Linux Standalone Player) — Unity 6000.0.85f2`, `IL2CPP (Linux Standalone Player, Awaitable) — Unity 6000.0.85f2`, `MemoryPack IL2CPP (Linux Standalone Player) — Unity 6000.0.85f2`, the two `Coexistence in Unity (…)` jobs, and `.NET test lists for the Unity gates (10, 11)`.

  #122 decided to keep them optional. They build players or use a second Editor version, which is where runner-side crashes occur (an exit 139 in the UnityLinker; the 2022.3 Mono crash that #322 retries). A required check that crashes blocks a merge that has no code cause. Optional checks do not let red code in either: GitHub shows a PR with a failed check as unstable, and a PR into `develop` is merged only when every check of its head has passed, optional ones included. To require one of them later, add its exact name to the protection of both branches and to this list in the same step.
- Settings → Actions → General: the default `GITHUB_TOKEN` is **read-only**, and *Allow GitHub Actions to create and approve pull requests* is **on**, which the release and back-merge PRs need. Jobs that write ask for it with their own `permissions:` block.
- Optional: a `RELEASE_TOKEN` secret (fine-grained PAT, contents + pull requests read/write). PRs opened with the default `GITHUB_TOKEN` don't start CI; without the secret, approve the waiting runs or close and reopen the release and back-merge PRs to run the checks.
- The `release` environment (Settings → Environments): the maintainer is a **required reviewer**, and deployments are limited to `main`. GitHub refuses a publish job from any other branch, and the publish job waits for the maintainer's approval before any tag is created.

## Reviews

The review process is described in [docs/process/review-policy.md](docs/process/review-policy.md). Codex reviews every PR first. When it is unavailable, Claude and Antigravity fallback reviewers take over, and high-risk PRs get two independent reviews. Every PR needs at least one completed review of its head commit with all blocking findings resolved, plus green CI. Release PRs also need the maintainer's go-ahead: they merge the release PR and approve the `release` deployment before anything is tagged.
