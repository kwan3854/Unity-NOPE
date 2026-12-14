# Unity CI Setup (`unity-tests.yml`)

This repository includes `.github/workflows/unity-tests.yml` to run the Unity-NOPE functional test suite on:

- **Mono (EditMode + PlayMode)** across three Unity streams:
  - `2022.3.62f2` (minimum supported version in `Packages/Unity-NOPE/package.json`)
  - `6000.0.85f2` (Unity 6000.0 LTS, matching `ProjectSettings/ProjectVersion.txt`)
  - `6000.6.12f1` (latest Unity 6000.x)
- **Mono on debug C# (EditMode + PlayMode)** on `6000.0.85f2`: the same tests on C# without optimizations.
- **IL2CPP (Standalone Linux Player)** on `6000.0.85f2` using the `unityci/editor:ubuntu-6000.0.85f2-linux-il2cpp-4` container image, `game-ci/unity-test-runner`'s `testMode: standalone`, and NOPE's `-nopeScriptingBackend IL2CPP` build modifier.
- **The `Awaitable` flavor** (#73), on `6000.0.85f2`: *Mono (EditMode + PlayMode, Awaitable)* and *IL2CPP (Linux Standalone Player, Awaitable)*. They are the two jobs above with `NOPE_AWAITABLE` instead of `NOPE_UNITASK` in the Standalone scripting defines (a step rewrites `ProjectSettings/ProjectSettings.asset` in the runner's checkout, as `scripts/test-mono --awaitable` does locally), and they run the suite against the real `UnityEngine.Awaitable`. The other jobs compile the UniTask flavor.
- **Coexistence in Unity** (#109), on `6000.0.85f2`, one job per flavor: not the suite, but the project `dotnet/tests/NOPE.Coexistence/Unity`, which compiles NOPE next to UniTask, R3, VContainer and MessagePipe with every namespace of the five imported, runs its two EditMode tests, and then runs `tools/ApiCoverage --coexistence` on the assemblies Unity compiled ([its README](../dotnet/tests/NOPE.Coexistence/README.md)). It has its own tests, so the gates 10 and 11 below (the suite's test set and smoke set) do not apply to it; the executed-test gate does. It restores no Library cache: the project imports in about a minute.
- **Unity samples** (#216, #108, #88, #295), a workflow of its own (`.github/workflows/unity-samples.yml`), on `6000.0.85f2`, one job per configuration of the project `dotnet/migration/Unity`: every sample of `Packages/Unity-NOPE/Samples~` copied into it, with CSharpFunctionalExtensions 3.7.0's DLL, and compiled as `unitask` (UniTask, `NOPE_UNITASK`, VContainer and MessagePipe as committed), `plain` (none of them), `awaitable` (VContainer at the samples' floor, `NOPE_AWAITABLE`, no UniTask) and `floors` (MessagePipe at its floor, VContainer below its floor, UniTask and `NOPE_UNITASK`) ([its README](../dotnet/migration/Unity/README.md)). It fails on a compiler error or a sample warning in the Editor log, when Unity resolved other package versions than the configuration's, when a sample's assembly is built or not built against the configuration, or when the project's EditMode checks fail. A path filter runs it only for pull requests and pushes that touch the samples, the runtime's asmdefs, the CFE pin of `dotnet/migration`, the inputs of the DLL's restore and checks (the migration lock files, the restored project, `catalogue.json`) or the job's own files, so other pull requests use no Unity license for it. The executed-test gate applies; gates 10 and 11 do not.

The Mono jobs compile C# with optimizations, which the allocation suite needs ([testing/README.md](testing/README.md#the-allocation-suite)). `game-ci/unity-test-runner` always starts the editor with `-enableCodeCoverage -debugCodeOptimization` (its `run_tests.sh`, v4.3.2), and a `-releaseCodeOptimization` in `customParameters` does not change that. So the step "Compile C# with optimizations for this run" adds `-optimize+` to the additional compiler arguments of the Standalone target in the job's checkout (`.github/scripts/unity_compiler_arguments.py`; nothing is committed, and the script fails the job when `ProjectSettings.asset` has a shape it does not know). The IL2CPP job needs no such step: `StandaloneTestPlayerBuildModifier` adds the same argument for the test build.

With that, no job would run unoptimized C# any more, which is what an editor in Debug mode and a default development build run: async state machines are classes there and every local is kept. The job **Mono, debug C# (EditMode + PlayMode) — Unity 6000.0.85f2** runs it: it has no `-optimize+` step, so it compiles what `game-ci/unity-test-runner` compiles by default, and every test passes there, including the allocation suite (#162). Its step "Say that this run compiles debug C#" adds `-define:NOPE_DEBUG_CODE` to the additional compiler arguments in the checkout. The define is how a run says that it is unoptimized on purpose: on Unity Mono the allocation cases check their debug C# expectations (`On.MonoDebug`, recorded in the `Unity 6000.0 Mono (debug C#)` column of `docs/testing/allocation-baseline.md`), and the suite fails if the code is optimized after all. Without the define, unoptimized code fails the allocation suite, as it must in the other jobs. It is a job of its own, not a fourth entry of the Mono matrix, so the three Mono jobs keep their definitions and names.

Every Unity job ends with an **executed-test gate**. A Unity run passes even when almost nothing ran: a category filter that leaves no tests, test assemblies left out of a build, a run that wrote no results. So each job first empties its results folder, and after the test step `.github/scripts/check_test_counts.py --unity-job <job> --results-dir TestResults/<job>` reads each `<platform>-results.xml` (NUnit 3). It fails if a file is missing, empty or truncated, if its counters disagree (passed + failed + inconclusive + skipped, the `<test-run>` `testcasecount` and the number of `<test-case>` elements must all equal `total`), if it has fewer *executed* tests (total minus skipped) than its floor or more than 10 above it, or if a platform listed in `unitySkipped` has a skipped count other than its pinned exact count (#163).

The floors are in the `unity` section of `dotnet/tests/test-floors.json` (the numbers live only there), the same file and rules as the .NET gate:

| Job (`artifactsPath` folder) | Platforms with a floor |
|---|---|
| `ci-mono-<version>`, one per Mono matrix version | `editmode`, `playmode` |
| `ci-mono-debug-6000.0.85f2` | `editmode`, `playmode` (same PlayMode floor as `ci-mono-6000.0.85f2` now that #162 runs the allocation suite on debug C#; `unitySkipped` still pins the exact skipped count (#163), now covering only the two #164 Unity request tests that skip on every Unity job, and goes away when #164 un-skips those tests — *Ratchet* allows raising the debug PlayMode pin without a label only when `ci-mono-6000.0.85f2` PlayMode floor rises by at least the skip increase plus any debug floor increase, and allows lowering it; every other raise or removal is flagged) |
| `ci-mono-awaitable-6000.0.85f2` | `editmode`, `playmode` |
| `ci-il2cpp-6000.0.85f2`, `ci-il2cpp-awaitable-6000.0.85f2` | `standalone` |
| `ci-coexistence-unitask-6000.0.85f2`, `ci-coexistence-awaitable-6000.0.85f2` | `editmode` (the coexistence project's tests) |
| `ci-samples-unitask-6000.0.85f2`, `ci-samples-plain-6000.0.85f2`, `ci-samples-awaitable-6000.0.85f2`, `ci-samples-floors-6000.0.85f2` (`unity-samples.yml`) | `editmode` (the sample project's checks) |

Floors are per job and per platform, and they need not be equal: only tests that ran count, so a test skipped on Mono but not in the IL2CPP player gives the two jobs different floors. `.github/scripts/test_check_test_counts.py` reads the jobs from every workflow with a `game-ci/unity-test-runner` step, this one and `unity-samples.yml` (every `game-ci/unity-test-runner` step, with its `artifactsPath` and `testMode`, per matrix version and per value of any other matrix key the folder names) and fails when one has no floor, no emptied folder or no gate step.

The gate counts tests that ran, not tests that passed: a failed test already fails the test step. It runs after such a failure too, so a missing results file is named; it does not run when the test step never ran. EditMode runs `NOPE.AnalyzerProbe.Tests` (how Unity imported the analyzer DLL and its compiler severity probe, #146; see [Analyzer probe](#analyzer-probe)) and `NOPE.Tests.EditMode` (Editor-only `UnityEngine.Object` lifetime tests using `DestroyImmediate`, #148/#150); the other EditMode assembly, `NOPE.Tests.PerformanceBenchmarks`, is filtered out by `-testCategory !Performance`, so every Mono job has a real `editmode` floor in `dotnet/tests/test-floors.json` (not 0). A floor of 0 would mean no tests at all: the gate fails when a platform with floor 0 runs a test, and asks for a real floor. When tests are added or removed, change the floors in the same PR. A job skipped for missing secrets runs no gate.

After that gate, every Unity job of the suite (all but *Coexistence in Unity* and the samples job) checks **what** ran and how its fixtures ended (gates 9, 10 and 11 of [docs/testing/test-architecture.md §10](testing/test-architecture.md#10-ci-gates)) with `.github/scripts/check_unity_test_set.py run`:

- **Test-set equality (gate 10).** The tests in the job's NUnit XML are the tests of the .NET build of the same flavor (`dotnet/tests/NOPE.Tests` for UniTask, `NOPE.Tests.Awaitable` for `Awaitable`), by full name, passed, failed or skipped alike, except the category `UnityOnly` on the Unity side and `DotnetOnly` on the .NET side. A test that only one side compiles fails until it has its category; a `DotnetOnly` test that ran in Unity (or the reverse) fails too. One exception, for the `Awaitable` jobs: the legacy tests (today only `Assets/Tests/Regression`, outside `NOPE.Tests.Suite`; #65 and #70 deleted `ResultTests` and `MaybeTests`) are compiled on .NET only in the UniTask build, so a legacy test that ran in an `Awaitable` job is matched against `NOPE.Tests` (`--legacy`; 6 of the 730 today). The area PRs delete the legacy tests, and the exception with them; a suite test never gets it. The .NET lists come from the job *.NET test lists for the Unity gates (10, 11)*, which runs both .NET builds and uploads their NUnit XML (artifact `dotnet-test-lists`; NUnit XML, because TRX has no categories). Every Unity job needs that job, and runs even when it failed: the gate step then fails for want of the list, where a skipped job would count as a passed check.
- **Fixture failures (gate 9).** A suite that failed in its own `SetUp` or `TearDown` fails the job. The unobserved-exception fixture reports a leak in its `TearDown`, and the Unity editor exits with 0 when no test case failed, so without this check a Mono job with a leak is green (seen on #133: the run's result is `Failed(Child)` with `failed="0"`). The IL2CPP player runner fails such a run on its own.
- **Smoke set (gate 11).** The run contains every smoke test of its flavor that `dotnet/tests/unity-smoke-tests.json` lists, each passed, and none of the other flavor (that would mean the job compiled the wrong define). The .NET CI checks that the list names exactly the `[UnityTest]`s of `Assets/Tests/Suite/UnitySmoke`, so removing a smoke test means removing it from the list, which fails the check *Ratchet* unless the PR carries the label `ratchet-loosening`.

When Unity license secrets are not configured in GitHub Actions (or on pull requests from forks where secrets are unavailable), the `unity-credentials` gate job succeeds with a visible notice and skips the Unity jobs cleanly.

---

## Enabling Unity CI

Sources, read on 2026-12-08: GameCI [Activation](https://game.ci/docs/github/activation) (last changed 2026-11-15), [Returning a license](https://game.ci/docs/github/returning-a-license), [Test runner](https://game.ci/docs/github/test-runner), and the source of the action this repository pins, [`game-ci/unity-test-runner` v4.3.2](https://github.com/game-ci/unity-test-runner/tree/v4.3.2).

### Which secrets

| Unity license | Secrets | How `unity-test-runner` v4.3.2 activates |
|---|---|---|
| **Personal** (free) | `UNITY_LICENSE` = the full contents of a `Unity_lic.ulf` file, `UNITY_EMAIL`, `UNITY_PASSWORD` | It reads the serial from the `.ulf`'s `<DeveloperData Value="…"/>` element and activates with that serial, the email and the password. It fails with "Missing Unity License File and no Serial was found" if neither `UNITY_LICENSE` nor `UNITY_SERIAL` is set. |
| **Plus / Pro** | `UNITY_SERIAL` (`XX-XXXX-XXXX-XXXX-XXXX-XXXX`, from the [Unity subscriptions page](https://id.unity.com/en/subscriptions)), `UNITY_EMAIL`, `UNITY_PASSWORD` | Serial activation. When `UNITY_SERIAL`, `UNITY_EMAIL` and `UNITY_PASSWORD` are all set, the serial is used, so don't leave a stale `UNITY_SERIAL` next to a Personal setup (the helper below offers to delete it). Return the license in Unity Hub on your own machine before the first CI run, so you don't use two seats. |

The `Check Unity license secrets` job runs the Unity jobs only when `UNITY_EMAIL`, `UNITY_PASSWORD` and one of `UNITY_LICENSE` / `UNITY_SERIAL` are set. Pull requests from forks never get the secrets, so the Unity jobs are skipped there.

The player benchmarks (`.github/workflows/benchmark-players.yml`, #97; [`dotnet/benchmarks/Regression/README.md`](../dotnet/benchmarks/Regression/README.md#players-phase-2)) use the same secrets. They build release players with [`game-ci/unity-builder`](https://github.com/game-ci/unity-builder) v4.8.2, pinned by commit (`4423ee75828dff56037d1d1cfdac6b68e3a6ba00`), whose licensing code activates the way `unity-test-runner` v4.3.2 does (a `.ulf` in `UNITY_LICENSE`, or `UNITY_SERIAL`, with `UNITY_EMAIL` and `UNITY_PASSWORD`). The four secrets go to the builder step only, and the workflow runs on its schedule and on `workflow_dispatch`, never on a pull request, so a fork never reaches it. Without the secrets the build step fails, and the nightly opens its tracking issue.

**Required checks.** Of the jobs #133 adds, `Mono (EditMode + PlayMode, Awaitable) — Unity 6000.0.85f2` (and `Suite gates` of .NET CI) may be required on `develop` and `main`; `Ratchet` (`.github/workflows/ratchet.yml`) on `develop` only, since it runs for PRs into `develop` and a release PR into `main` would wait for it forever (CONTRIBUTING.md, "Branch protection").

A skipped job counts as passed for a required check, so a skip must never carry a required name. The Mono matrix job is skipped under its unexpanded name (`… Unity ${{ matrix.unityVersion }}`), so its required check stays pending. The two `Awaitable` jobs are not matrix jobs: their `name:` carries the condition of their `if:` (as the Package gate does since #138), and a skipped one is listed under the text of that expression, never as `Mono (EditMode + PlayMode, Awaitable) — Unity 6000.0.85f2` or `IL2CPP (Linux Standalone Player, Awaitable) — Unity 6000.0.85f2`. `.github/scripts/test_workflow_names.py` checks both.

**Library caches.** Only a push to `develop` saves a Unity `Library` (`actions/cache/save`, when its key was not restored); every job restores one (`actions/cache/restore`), and PRs into `develop` restore `develop`'s. The `Awaitable` jobs restore the `Library` of their UniTask twin (the same editor and packages; Unity recompiles the scripts for the other define) and never save. Before #133, every PR and `main` saved its own copy of each `Library`, which took the repository's Actions cache over its 10 GB limit (12.27 GB in 19 caches on 2026-12-09; after the copies of PR refs and `main` were deleted, 4.3 GB in 10). A PR into `main` (a release PR) can only read the caches of its own ref and of `main`, so its Unity jobs start from an empty `Library` and take longer; that is the price of one copy.

### Personal: getting the `.ulf`

The `.ulf` is what GameCI's current procedure produces with Unity Hub:

1. Sign in to Unity Hub with the Unity account that CI should use.
2. **Unity Hub → Preferences (Settings) → Licenses → Add → Get a free personal license.** Do this even if a license is already listed: GameCI warns that a listed license does not mean that a `.ulf` file was written.
3. The file is then here:
   - macOS: `/Library/Application Support/Unity/Unity_lic.ulf`
   - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
   - Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`

   A license is not bound to a platform for this purpose: a `.ulf` made on macOS works on the Linux runners.
4. After the secrets are set, **sign out of Unity Hub**. Hub 3.7.0 and later have no *Return license* action for Personal licenses; signing out is how a Personal seat is returned, so this machine does not keep one.

**A Mac that uses the Unity Licensing Client (the maintainer's setup).** On such a Mac, `~/Library/Unity/licenses/UnityEntitlementLicense.xml` exists and `/Library/Application Support/Unity/Unity_lic.ulf` does not. The entitlement file is the Licensing Client's record, not a `.ulf`. It is **not** a valid `UNITY_LICENSE` (the runner looks for `DeveloperData` in the legacy `.ulf` format), and the helper refuses it by name. Do step 2 above and check whether `Unity_lic.ulf` appears in `/Library/Application Support/Unity/`:

- **It appears:** run the helper (next section).
- **It does not appear:** GameCI says that some Personal license UIs cannot produce a `.ulf` and points to its [Discord](https://discord.gg/KcF25qStJU) for workarounds. The alternatives are:
  - A Plus/Pro serial (`UNITY_SERIAL`).
  - A newer `unity-test-runner`. GameCI's `game-ci/cli` activates a Personal seat with only `UNITY_EMAIL` and `UNITY_PASSWORD` (the `personal` method in its [`licensing_method.sh`](https://github.com/game-ci/cli/blob/main/dist/platforms/ubuntu/steps/licensing_method.sh) and [`activate.sh`](https://github.com/game-ci/cli/blob/main/dist/platforms/ubuntu/steps/activate.sh); it is used when there is no `.ulf` and no complete serial set). `unity-test-runner` v4.4.0 (the current `v4` tag) is a thin wrapper that downloads and runs `game-ci/cli` (input `cliVersion`, default the latest release; v0.1.77 when checked on 2026-12-09), so it has that method. v4.3.2, pinned here, has its own licensing code and needs `UNITY_LICENSE` or `UNITY_SERIAL`. Moving to v4.4.0 means pinning its SHA and a `cliVersion`, changing the `Check Unity license secrets` condition, and a first run to confirm the new action on this project; it replaces the action's whole execution path, not only licensing.

**The old manual activation (`.alf` → `license.unity3d.com/manual` → `.ulf`) no longer works for Personal licenses.** Unity removed offline activation for Personal seats; the page answers "Offline activation is available only for Enterprise and Industry seats" (see the comments in the `activate.sh` linked above). GameCI's activation page no longer describes it.

### Setting the secrets: `scripts/ci/set-unity-secrets.sh`

The helper sets the three secrets with `gh secret set`. It needs `gh` signed in with admin access to the repository. Values never appear on screen, on a command line or in the shell history:

- It finds the `.ulf` in the locations above, or takes a path.
- It checks without printing anything that the file is XML with a `<License>` element and a non-empty `DeveloperData` value (the runner takes the serial from it). It refuses `UnityEntitlementLicense.xml` and `.alf` files.
- It prompts for the email, password and serial with echo off. Ctrl-C at a prompt stops it (exit 130), turns echo back on and changes nothing.
- It sends every value to `gh secret set` on stdin and writes nothing to disk. It turns shell tracing off before anything else, so `bash -x` or an exported `SHELLOPTS=xtrace` runs it normally without tracing. It also drops any shell function named `read`, `printf` or `gh` (from `BASH_ENV` or `export -f`) so that one cannot see the values. An environment that is hostile on purpose (a fake `gh` first on `PATH`, a redefined `unset`) is out of scope: run the helper from a normal login shell.

```sh
# 1. See what would be set (no prompts, no changes)
scripts/ci/set-unity-secrets.sh --dry-run personal
scripts/ci/set-unity-secrets.sh --dry-run personal "/path/to/Unity_lic.ulf"
# 2. Set them (asks for confirmation, then for the email and password)
scripts/ci/set-unity-secrets.sh personal
# Plus/Pro instead: UNITY_SERIAL, UNITY_EMAIL, UNITY_PASSWORD
scripts/ci/set-unity-secrets.sh serial
```

`--repo OWNER/REPO` selects another repository (the default is the current directory's). `--yes` skips only the first confirmation; the values are still prompted for. If the other license type's secret exists (`UNITY_SERIAL` for Personal, `UNITY_LICENSE` for a serial), the helper asks whether to delete it, even with `--yes`; `--delete-other` deletes it without asking. A stale `UNITY_SERIAL` takes precedence over a Personal `.ulf`, so delete it when switching to Personal. In `--dry-run`, if `gh secret list` fails (no admin access, for example), existing secrets are shown as `[unknown]` rather than `[new]`; a real run stops instead. Its tests (`scripts/ci/test-set-unity-secrets.sh`) run in the *Package gate* with a fake `gh` and sentinel values. They fail if a value shows up in the output or in any `gh` argument list.

### First run

Run the workflow once by hand on `develop` after the secrets are set:

```sh
gh workflow run unity-tests.yml --repo kwan3854/Unity-NOPE --ref develop
gh run watch --repo kwan3854/Unity-NOPE "$(gh run list --repo kwan3854/Unity-NOPE --workflow unity-tests.yml --limit 1 --json databaseId --jq '.[0].databaseId')"
```

| Job (check name) | Expected |
|---|---|
| `Check Unity license secrets` | green; the log says "Unity license credentials detected" |
| `Mono (EditMode + PlayMode) — Unity 6000.0.85f2` | **green**: the project's own editor version (`ProjectSettings/ProjectVersion.txt`), the one `./scripts/test-mono` uses locally |
| `Mono (EditMode + PlayMode) — Unity 6000.6.12f1` | **green** expected |
| `Mono (EditMode + PlayMode) — Unity 2022.3.62f2` | **first run ever** of the manifest adaptation step, so unproven. The step was dry-run locally (#119): it now also removes `com.unity.collab-proxy`, whose 2.13.6 requires Unity 6000.0 and would have stopped package resolution. Afterwards every registry package, direct and transitive, resolves for 2022.3. What only a real run shows: Unity 2022.3 opening a project last saved by 6000.0 (a version downgrade), and the URP pipeline asset in `GraphicsSettings` without the URP package (expected: warnings only). If it fails, open an issue with the log; it is not a required check. |
| `IL2CPP (Linux Standalone Player) — Unity 6000.0.85f2` | **red** on the known #54 tests (unobserved `UniTask` exceptions in legacy async tests) until #63; not a required check |

If a job fails during activation:

- "no available seats": a seat is still held, for example by an interrupted job or by Unity Hub on this machine. Sign out of Unity Hub, or release the activation in [Unity ID](https://id.unity.com/), then re-run (GameCI: *Returning a license*).
- "There was an error while trying to activate the Unity license" after several retries (v4.3.2 retries 5 times with doubling delays from 15 s, about 8 minutes): the serial was rejected. With `UNITY_LICENSE`, v4.3.2 takes the serial from the file's `DeveloperData` without checking it, so a file that is not a Personal `.ulf`, or a stale `UNITY_SERIAL`, ends here. Run the helper again with the right file (it checks `DeveloperData`) and delete a stale `UNITY_SERIAL`.

**After the first green run.** The coordinator makes this check required on `develop` and `main`, by its exact name:

```
Mono (EditMode + PlayMode) — Unity 6000.0.85f2
```

(The dash is an em dash, U+2014, as in the job's `name:`.) Not required for now: the 2022.3 and 6000.6 Mono legs, and IL2CPP until #63.

---

## Local Testing Commands

Local runner scripts exercise Mono (`6000.0.85f2`), macOS/Linux IL2CPP standalone players (`6000.0.85f2`), and Unity 7 CoreCLR (`7000.0.0a23`) directly without Docker (whereas CI covers Linux Mono across `2022.3`/`6000.0`/`6000.6` and Linux IL2CPP):

```sh
# Mono (EditMode + PlayMode in Unity 6000.0 LTS Editor)
./scripts/test-mono

# Include comparison benchmarks in EditMode
./scripts/test-mono --include-benchmarks

# IL2CPP (headless standalone player build + execution)
./scripts/test-il2cpp

# CoreCLR (Unity 7 alpha Editor PlayMode + Standalone Player, isolated in Builds/Unity7Project/)
./scripts/test-coreclr

# Opt out of release C# optimization (-releaseCodeOptimization / -optimize+) when debugging;
# the run defines NOPE_DEBUG_CODE (on Unity Mono, the allocation cases assert their debug C# expectations;
# on IL2CPP and CoreCLR, filter out NOPE.Tests.Suite.Allocation if running with --debug-code)
./scripts/test-mono --debug-code
./scripts/test-il2cpp --debug-code
./scripts/test-coreclr --debug-code

# Compile & run with NOPE_AWAITABLE instead of NOPE_UNITASK
./scripts/test-mono --awaitable
./scripts/test-il2cpp --awaitable
./scripts/test-coreclr --awaitable
```

All scripts pass `-releaseCodeOptimization` (and add `-optimize+` to Standalone compiler arguments during standalone test player builds) by default so allocation and JIT/AOT tests run on Release-compiled IL; passing `--debug-code` explicitly passes `-debugCodeOptimization`, omits `-optimize+`, and adds `-define:NOPE_DEBUG_CODE` to the additional compiler arguments of the Standalone target for the run (the script restores `ProjectSettings.asset`), as the debug job of CI does. Every script deletes stale target XML and logs before any check that can exit, and returns a non-zero exit code on any build, runtime-verification, timeout, or test failure.

### Stable NUnit XML Result Paths

Every script writes its NUnit 3 XML report to a stable path under `TestResults/` (gitignored, overridable via `--results-dir`) so downstream gates such as the test-set equality gate (#73) can compare executed test names per target and flavor against `dotnet test`:

| Target / Script | Flavor (default `NOPE_UNITASK`) | `--awaitable` (`NOPE_AWAITABLE`) |
|---|---|---|
| Mono EditMode (`scripts/test-mono`) | `TestResults/mono-editmode.xml` | `TestResults/mono-editmode-nope_awaitable.xml` |
| Mono PlayMode (`scripts/test-mono`) | `TestResults/mono-playmode.xml` | `TestResults/mono-playmode-nope_awaitable.xml` |
| IL2CPP Standalone Player (`scripts/test-il2cpp`) | `TestResults/il2cpp-standalone.xml` | `TestResults/il2cpp-standalone-nope_awaitable.xml` |
| Mono Standalone Player (`scripts/test-il2cpp --backend Mono2x`) | `TestResults/mono2x-standalone.xml` | `TestResults/mono2x-standalone-nope_awaitable.xml` |
| Unity 7 CoreCLR Editor PlayMode (`scripts/test-coreclr`) | `TestResults/coreclr-playmode.xml` | `TestResults/coreclr-playmode-nope_awaitable.xml` |
| Unity 7 CoreCLR Standalone Player (`scripts/test-coreclr`) | `TestResults/coreclr-standalone-coreclr.xml` | `TestResults/coreclr-standalone-coreclr-nope_awaitable.xml` |
| Unity 7 IL2CPP Standalone Player (`scripts/test-coreclr --backend IL2CPP`) | `TestResults/coreclr-standalone-il2cpp.xml` | `TestResults/coreclr-standalone-il2cpp-nope_awaitable.xml` |

When `--defines <SYMBOLS>` is used, the filename suffix is `-<lowercase-symbols>` (with `;`/`,` normalized to `-`). `--debug-code` does not alter the XML path. Logs are written under `TestResults/logs/`.

---

## Analyzer probe

The package ships Roslyn analyzers (`Packages/Unity-NOPE/Runtime/Analyzers/NOPE.Analyzers.dll`, #146). Whether a Unity version loads that DLL, hands it to the right assemblies and prints its diagnostics can only be seen in the compiler output of that Unity version, so every Unity version's Mono job checks it. The code fixes of `NOPE003` to `NOPE005` are a second DLL next to it, `NOPE.Analyzers.CodeFixes.dll` (#305), with the same label: Unity hands it to the same compilations, where the compiler finds no analyzer in it and does not load it. The probe holds it to that: the same import, the same assemblies, and no message about it in a compile log.

`Assets/Tests/AnalyzerProbe` holds assemblies that exist to be compiled, not run:

| Assembly | What it is | What its compile must show |
|---|---|---|
| `NOPE.AnalyzerProbe.Default` | References `NOPE.Runtime`; no ruleset, no `.globalconfig`, no `csc.rsp`: the rules at their defaults | `NOPE001` is printed as a **warning** for the line marked `// expect NOPE001`; `NOPE002` to `NOPE008` are off, so the catch below it, the read of `Value`, the lambda that captures, the `Maybe` of a texture and the three shapes of `NOPE006` to `NOPE008` print nothing; the `#pragma` and `[SuppressMessage]` places print nothing |
| `NOPE.AnalyzerProbe.Raised` | References `NOPE.Runtime`; a ruleset next to its `.asmdef` sets every rule to `Warning`, which turns `NOPE002` to `NOPE008` on. In Unity 6 it sees NUnit and `UnityEngine.TestRunner`, as every Editor assembly does (#84: `com.unity.ext.nunit` is auto-referenced, and Unity gives every Editor assembly the Test Framework), and it has no test class, so the rules that skip test classes report there | One warning for every line marked `// expect NOPE00x`, and none for any other line |
| `NOPE.AnalyzerProbe.RaisedAwaitable` | The same with `UnityEngine.Awaitable` (Unity 2023.1 and newer; empty on 2022.3) | As above |
| `NOPE.AnalyzerProbe.WarningsAsErrors` | References `NOPE.Runtime`, compiled with `-warnaserror+`; its ruleset holds the line the README gives for such a project, `<Rule Id="NOPE001" Action="Info" />`, and names none of `NOPE002` to `NOPE008` | It compiles: the ignored result is marked `// silent NOPE001`, the catch, the read of `Value`, the lambda, the `Maybe` of a texture and the shapes of `NOPE006` to `NOPE008` are unmarked, and the log has no line for any of them |
| `NOPE.AnalyzerProbe.GlobalConfig` | References `NOPE.Runtime`; a `.globalconfig` next to its `.asmdef` lowers `NOPE001` to `suggestion`, turns `NOPE002`, `NOPE006` and `NOPE007` on as warnings and `NOPE008` on as a `suggestion` | No line for the ignored result or the constant `null`, one warning for each line marked `// expect NOPE00x` |
| `NOPE.AnalyzerProbe.BulkCategory` | References `NOPE.Runtime`; its `.globalconfig` raises the category `Reliability` to an error (`dotnet_analyzer_diagnostic.category-Reliability.severity`) | It compiles: `NOPE001` is still a warning, `NOPE002` is still off (the probe has code for these two rules only) |
| `NOPE.AnalyzerProbe.BulkAll` | References `NOPE.Runtime`; its `.globalconfig` raises every analyzer diagnostic to an error (`dotnet_analyzer_diagnostic.severity`) | It compiles: `NOPE002` to `NOPE008` stay off for the unmarked catch, read of `Value`, lambda, `Maybe` of a texture and shapes of `NOPE006` to `NOPE008`, and the ignored result is silenced with `#pragma warning disable NOPE001` |
| `NOPE.AnalyzerProbe.Unrelated` | Does not reference `NOPE.Runtime`; the same code against its own `Result` type, with a ruleset that raises every rule | No NOPE diagnostic |
| `NOPE.AnalyzerProbe.Indirect` | References `NOPE.AnalyzerProbe.Raised`, but not `NOPE.Runtime`; a ruleset raises every rule | No NOPE diagnostic |
| `NOPE.AnalyzerProbe.Tests` | EditMode tests | The DLL has the label `RoslynAnalyzer` and no platform; Unity hands it to the assemblies above that reference `NOPE.Runtime` and not to `Unrelated`; the code-fix DLL has the same import, is a reference of no assembly and reaches exactly the assemblies the analyzers reach; the `Default` probe has no ruleset and no warning option; the `-warnaserror+` probe really is compiled with that option. `CompilerSeverityTests` is the compiler probe (below) |

A compile error in one assembly ends a Unity batch run, so no probe assembly may fail to compile. The error cases are shown by the compiler probe instead, and without Unity by `ProbeSourceTests` on the probe's own sources and options, without the lowering line and without the `#pragma` (`Probe_WarningsAsErrors_WithoutTheLoweringLine_FailsOnTheIgnoredResultOnly`, `Probe_BulkAll_WithoutThePragma_FailsOnTheIgnoredResultOnly`): the compile fails on the ignored result and on nothing else.

All probe assemblies are Editor-only and not referenced by anything, so no player build contains them.

The Mono jobs of the UniTask build (one per Unity version) and its IL2CPP job have two workflow steps for the probe. The Awaitable jobs of #133 and the debug C# job of #72 compile the same probe assemblies (their Mono runs also run these EditMode tests) but do not check the log. A probe line that calls one of NOPE's UniTask or Awaitable overloads is inside an `#if NOPE_UNITASK` or `#if NOPE_AWAITABLE`, because each flavor of `NOPE.Runtime` has only its own (#84: unguarded, they broke the compile of every Unity job). A line whose overload resolution would look at a UniTask overload in an assembly that does not reference UniTask (`RaisedAwaitable`) is inside an `#if !NOPE_UNITASK` (CS0012 otherwise). The check reads the define symbols of the Standalone target in `ProjectSettings/ProjectSettings.asset` (`--project-settings`), the line the Awaitable jobs rewrite, and expects only the markers that the `#if`s leave in; `#if UNITY_<major>_<minor>_OR_NEWER` is evaluated against `--unity-version`, and any other symbol fails the check. `ProbeSourceTests` compiles every probe assembly that references `NOPE.Runtime` with neither define, with each and with both (`Probe_EveryFlavor_Compiles_RaisedReportItsLines`).

1. **Stamp the analyzer probe sources**, before Unity starts: `check_analyzer_probe.py stamp --id <run id>` writes a comment with the run id as the last line of every probe source, so no marker moves. `Library/` comes from a cache, and Unity does not compile an unchanged assembly again; without a change the log of this run would hold no compiler output for the probe.
2. **Analyzer probe**, after the tests: `check_analyzer_probe.py check --unity-version <version> --logs <results folder>` reads every log of the job and compares the diagnostics with the markers. It fails when a line marked `expect` has no warning (the analyzer did not load, did not reach the assembly, or the assembly was not compiled), when a NOPE warning or error is printed for any other line (a `silent` line, an unmarked line, an assembly the analyzer must not reach), when a probe source has a compile error, when a log says that the compiler could not load the analyzer (`CS8032`, `CS9057` and their relatives, for either DLL of the package) or that the analyzer threw (`AD0001`), and when there is no log. The result is a table in the step summary of the job.

The same markers are checked without Unity by `dotnet test` (`ProbeSourceTests` in `dotnet/tests/NOPE.Analyzers.Tests`), on Roslyn 3.8.0 (the API the analyzer is built against), 4.3.1 (Unity 2022.3 and 6000.0) and 5.6.0 (Unity 7). A probe line and its marker therefore change together, in one place.

In the IL2CPP job the probe is checked in the Editor log of the player build: the Editor compiles the Editor-only probe assemblies when it opens the project. That the player builds at all is the evidence that the analyzer DLL is not part of it.

### Compiler probe

Which compiler a Unity version brings decides what a project's severity lines do (review of PR #154): with Roslyn 3.8 and 3.9, `dotnet_analyzer_diagnostic.severity = error` wins over a `.globalconfig` line that names `NOPE001`, from Roslyn 3.11 on the named line wins. `CompilerSeverityTests` (EditMode, in `NOPE.AnalyzerProbe.Tests`) finds the editor's own `csc.dll` and the `dotnet` that runs it, and compiles a copy of the `Default` probe with the references Unity hands to that assembly and the package's analyzer DLL, once per severity setup. It runs outside Unity's compilation, so a compile error there is recorded, not the end of the run. Each run writes a line to the log:

```text
[NOPE compiler probe] compiler | 4.3.1-3.22526.13 (41a5af9d) | DotNetSdkRoslyn/csc.dll | NetCoreRuntime/dotnet
[NOPE compiler probe] compilation | /opt/unity/Editor/Data/DotNetSdkRoslyn/csc.dll
[NOPE compiler probe] setup | every analyzer = error; NOPE001 = suggestion in the .globalconfig | nothing | exit 0
```

The `compilation` line is the `csc.dll` that `Library/Bee/*.dag.json` names for the project's own scripts; the test fails when it is another one than the probe ran. A setup's test fails only when the outcome is not the one the README documents for that compiler version. The Analyzer probe step of the Mono jobs (`--compiler-probe required`) fails when the log has no compiler line or no setup line, and puts the compiler and every outcome in the job summary.

| Unity | Compiler | `csc.dll` in the editor | Source |
|---|---|---|---|
| 2022.3.62f2 | Roslyn 4.3.1 (`4.3.1-3.22526.13`) | `Data/DotNetSdkRoslyn/csc.dll`, run by `Data/NetCoreRuntime/dotnet` | CI, Mono job |
| 6000.0.85f2 | Roslyn 4.3.1 (`4.3.1-3.22526.13`) | `Data/DotNetSdkRoslyn/csc.dll`, run by `Data/NetCoreRuntime/dotnet` | CI, Mono job; the macOS editor's `DotNetSdkRoslyn/csc.dll -version` prints the same |
| 6000.6.12f1 | Roslyn 4.10.0 (`4.10.0-3.25064.8`) | `Data/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll`, run by `Data/DotNetSdk/dotnet` | CI, Mono job |
| 7000.0.0a23 (Unity 7 alpha) | Roslyn 5.6.0 (`5.6.0-2.26377.103`) | `Resources/Scripting/DotNetSdk/sdk/10.0.303/Roslyn/bincore/csc.dll` (macOS), the only `csc.dll` of that editor | Local run (no CI image); Unity 7 compiles through MSBuild and writes no `Library/Bee/*.dag.json` |

Every one of them is Roslyn 3.11 or newer, and the outcomes are the same on all four (CI runs of PR #154; on Unity 7 a local run of the probe, and for the last row the editor's `csc.dll` started by hand on the same source):

| Setup | Outcome |
|---|---|
| no severity option | warning, exit 0 |
| `dotnet_analyzer_diagnostic.severity = error` | error, exit 1 |
| the same, plus `dotnet_diagnostic.NOPE001.severity = suggestion` in the `.globalconfig` | nothing printed, exit 0 |
| the same, plus `<Rule Id="NOPE001" Action="Info" />` in a ruleset | nothing printed, exit 0 |
| the same, plus `dotnet_analyzer_diagnostic.category-NOPE.severity = suggestion` | nothing printed, exit 0 |
| the same, plus `-nowarn:NOPE001` | nothing printed, exit 0 |
| `-warnaserror+` | error, exit 1 |
| `-warnaserror+`, plus the `.globalconfig` line | nothing printed, exit 0 |
| `-warnaserror+`, plus the ruleset line | nothing printed, exit 0 |
| `-warnaserror+`, plus `-warnaserror-:NOPE001` | warning, exit 0 |

The .NET tests run the same table on command-line compilers that no supported Unity brings: `RealCompilerTests` (in the Roslyn 3.8.0 project) starts csc 3.8.0, 3.9.0 and 3.11.0 of `Microsoft.Net.Compilers.Toolset`, where the `.globalconfig` line loses on 3.8.0 and 3.9.0 and wins on 3.11.0, and `SeverityTableTests` checks that the test kit reports what the compiler of its own version prints.

### Unity 7 alpha

There is no CI image for Unity 7 (see below), so this version is checked locally: open the project with the Unity 7 Editor in batch mode with `-runTests -testPlatform EditMode -testCategory "!Performance" -logFile <log>`, then run `check_analyzer_probe.py check --unity-version <version> --logs <folder of the log>`. Unity 7 compiles through MSBuild and differs in three places, all covered by the probe:

- It writes `<Assembly>.gen.csproj` and `<Assembly>.Analyzers.gen.props` next to each `.asmdef` (both ignored by git). The props file lists the analyzers of that assembly: `NOPE.Analyzers.dll` and `NOPE.Analyzers.CodeFixes.dll` are in it for the assemblies that reference `NOPE.Runtime` and missing for `Unrelated`. That file is how an IDE gets the code fixes in Unity 7 (#305).
- `csc.rsp` becomes a `<CompilerResponseFile>` of the generated project; `CompilationPipeline.GetAssemblies()` no longer reports response files. The EditMode test reads the generated project on Unity 7.
- The diagnostics reach the Editor log through MSBuild. The check script reads them there as it does on the other versions.

---

## Transient Unity crashes and retries

Two intermittent Unity/runner crashes have been observed in CI and are retried narrowly so real failures stay red immediately:

- **Code-size player builds (`.github/workflows/code-size.yml`, #328).** The `sizes` (*Code size, IL2CPP players*) and `mono-players` (*Code size, stripped players*) jobs occasionally fail when `il2cpp --convert-to-cpp` or `UnityLinker` dies with `SIGSEGV` (`exit 139`, `Segmentation fault (core dumped)`) inside Bee during `BuildPipeline.BuildPlayer` (for example in runs 49058665189, 49125523800, and 49170361674). Each build passes `-regressionBuildLog build.log` to `RegressionPlayerBuild.cs` and is followed by `.github/scripts/code_size_retry.py`:
  - `check` retries that build **once** only when no size table (`sizes-*.json`, `stripped-*.json`) has been written yet and either the build log matches an `il2cpp --convert-to-cpp` or `UnityLinker` segfault (Bee `ExitCode` `139` or `Segmentation fault` from that tool) or the Unity process itself exited with `139` without a compile error or clean build failure.
  - Every other failure stays red at once: C# compile errors, real Unity or Bee build errors, non-139 `UnityLinker`/`il2cpp` errors, a size over budget, a crash after a size table exists, or a second segfault on the retry.
  - On a retry, the crashed build's log is kept in the job's artifact as `builds/<build>.segfault-1.log`, and `verdict` emits a `::warning::` annotation and appends a `### Code-size build (<build>)` section to the job summary naming the build, the matched crash reason, and the retry outcome.
  - Every crash seen so far ended Unity with exit code 1, so `build.log` is the only thing `check` can tell a segfault by. `verdict` therefore also fails a build that passed but left no `build.log`, or one without its `[Log] RegressionPlayerBuild: … Succeeded in` entry: every green run proves that the capture still writes what `check` reads. The job's artifact keeps each build's last log as `builds/<build>.log`.
- **Mono test runs (`.github/workflows/unity-tests.yml`, #320, #322).** The Mono jobs (`mono-tests`, `mono-debug-tests`, `mono-awaitable-tests`) run a test mode again up to twice via `.github/scripts/unity_retry.py` only when the Editor crashed before writing that mode's `<mode>-results.xml`, keeping crashed logs as `<mode>.no-results-<N>.log` and recording every retry in the job summary while keeping all real test or fixture failures red.

---

## Notes on Unity 2022.3 Compatibility in CI

The development project at the repository root targets Unity 6 (`6000.0.85f2`), whose `Packages/manifest.json` references Unity 6-specific packages (such as URP `17.x`, `com.unity.multiplayer.center`, and `com.unity.ugui` `2.0.0`). Because `Packages/Unity-NOPE/package.json` declares `"unity": "2022.3"`, the `2022.3.62f2` CI job adjusts `Packages/manifest.json` in the ephemeral runner workspace before invoking Unity so the package and functional test suite are continuously verified against the minimum supported Unity version. It removes the Unity 6-only packages (`com.unity.collab-proxy`, `com.unity.multiplayer.center`, URP, AI Navigation, Input System, Visual Scripting, `com.unity.modules.accessibility`), sets `com.unity.ugui` 1.0.0, `com.unity.textmeshpro` 3.0.7, `com.unity.test-framework` 1.4.5 and `com.unity.timeline` 1.7.6, and deletes `packages-lock.json`. When `Packages/manifest.json` changes, check that every package version it keeps still declares `"unity"` 2022.3 or lower in its registry; the step has to drop or pin any that don't.

## Notes on Unity 7 CoreCLR in CI

GameCI does not yet publish official Docker images for Unity 7 alpha (`7000.0.0a*`). CoreCLR testing is therefore executed locally via `./scripts/test-coreclr` until official `unityci/editor` Unity 7 images become available, at which point a `coreclr` job can be added to `.github/workflows/unity-tests.yml`. Until then gate 11 has no Unity 7 run in CI, and gate 9 no Unity 7 evidence from CI (#134).
