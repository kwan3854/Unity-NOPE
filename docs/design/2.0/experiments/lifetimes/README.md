# Lifetimes and cancellation tokens (research A2, issue #121)

Status: measured. Open points are listed under "Not verified".

Labels: **[measured]** means an observation log, whose columns are explained under Method; "Which file holds what"
lists the files, and the commands are under "How to reproduce". `results/summary.md` is generated from those logs, and
every table cell below can be checked there.
**[cited]** means a source file and line at a named tag, listed under "Sources read". **[inference]** is reasoning
from the other two. "Editor" means both Editors, with domain reload on and off; "players" means all players listed
under "Runtimes", unless a row names a target.

## Question

When a Unity object, a scene, a play session or the application ends, what happens to work that is still awaiting?
Targets: Unity **6000.0.85f2** and **7000.0.0a23**; Editor with domain reload enabled and disabled; macOS players
(6000.0.85f2 IL2CPP and Mono, 7000.0.0a23 CoreCLR and IL2CPP).

## Traps (each measured)

A library user falls into these. The section and row of `results/summary.md` that shows each one is named.

1. **Without a token, every await resumes on a destroyed object.** After `Destroy`, `DestroyImmediate` or
   `LoadScene(Single)`, the pending `Awaitable`, UniTask and `Task` awaits all resumed, the frame-based ones one frame
   later (`+1`) and the timed ones when their time ran out. The next read of `gameObject` threw. In the Editor the first Console line is
   `MissingReferenceException: The object of type 'Lifetimes.AwaitProbe' has been destroyed but you are still trying to
   access it.` In non-development players it is `NullReferenceException: Object reference not set to an instance of an
   object.` A coroutine was the only kind that stopped by itself. [measured: summary a, a2, c1]
2. **`Application.exitCancellationToken` does nothing for object or scene lifetimes.** In a, a2, b, c1 and c2, every
   exit-token cell equals its no-token cell. [measured]
3. **A `destroyCancellationToken` read for the first time inside `OnDestroy` is never cancelled.** Two frames later it
   showed `have=True cancelled=False callbackRan=False` on every target. A first read after destruction throws
   `MissingReferenceException: DestroyCancellation token should be called atleast once before destroying the
   monobehaviour object`. [measured: "destroyCancellationToken edge cases"; cited `MonoBehaviour.bindings.cs:29-48`]
4. **A component whose GameObject was never active is never cancelled.** The token was read on the main thread and
   the object destroyed. 0.5 s later `dctCancelled=False` on every target. UniTask's
   `GetCancellationTokenOnDestroy()` on that `MonoBehaviour`, or on it typed as `Component`, returns the same token
   (`sameAsDct=True`), so it is never cancelled either. Only the `GameObject` and `Transform` overloads fire, one frame
   after the `Destroy` call. [measured: "Callback order / s-never-active"]
5. **A first read from a worker thread behaves differently in the Editor and in a player.**
   - Editor: throws `UnityException: OnCancellationTokenCreated can only be called from the main thread.`
   - Non-development players: the read succeeds (`access-ok`) and the token is later cancelled normally. The native
     main-thread check is absent there [inference].

   So code that passes in the Editor and code that ships do different things. [measured: edge cases, "first access
   from a thread-pool thread"]
6. **Disabling is not destroying.** `enabled = false` and `SetActive(false)` do not cancel `destroyCancellationToken`.
   Every await resumed with the object alive, while coroutines stopped silently and never resumed. [measured: edge
   cases; summary b]
7. **When cancellation lands depends on the API.** With `destroyCancellationToken` and `Destroy`:
   - Throw `OperationCanceledException` (OCE) inside the destroy, before the component's `OnDestroy`, with the object
     still alive in the catch block (`destroyed=False`): `Awaitable.NextFrameAsync`, `Awaitable.WaitForSecondsAsync`
     and `UniTask.Delay(cancelImmediately: true)`.
   - Throw one frame later, after `OnDestroy`, with the object gone (`destroyed=True`): `UniTask.Yield`, `NextFrame`,
     `Delay` (default) and `ToUniTask`.
   - `Task.Delay` throws `TaskCanceledException` (TCE) at `+0`, inside the destroy, on Unity 6 (Mono Editor, IL2CPP
     and Mono players), but at `+1` on Unity 7 CoreCLR (Editor and player). On CoreCLR the timer cancellation is posted to the
     main thread instead of running inline [inference].

   [measured: summary a, a2; the `threw` lines' `destroyed=` field]
8. **`Awaitable.FromAsyncOperation(op, token)` does not complete when the token is cancelled.** It completes when the
   operation itself ends, either with an OCE or normally. After `Cancel()` returned, the await finished 4 to 236
   frames later, once normally (`resumed +11`, Unity 6 Editor). With `destroyCancellationToken` and `Destroy`:
   - Scene-load await: resumed normally after the object was destroyed, on every target.
   - Web-request await: OCE only when the refused connection failed. That was 343 to 435 frames later in the players,
     and on Unity 7 Editors the request failed first and the await resumed normally.

   [measured: Awaitable API probes, FromAsyncOperation rows; summary a]
9. **An `Awaitable` cancelled from another thread continues on that thread.** A token cancelled on a thread-pool thread
   ran the awaiting method's continuation on that thread (`ctx=null`). This held for `NextFrameAsync`,
   `WaitForSecondsAsync`, `EndOfFrameAsync` and `FixedUpdateAsync` on every target. [measured: cancel-threadpool rows;
   cited `Awaitable.cs:159` `RunOrScheduleContinuation`]
10. **An `Awaitable` is single-use and pooled.**
    - Awaiting it a second time throws `InvalidOperationException: Awaitable is in detached state`.
    - A reference kept after the pool reused the instance (`sameInstanceAsA=True`) silently waits for somebody else's
      operation.
    - With two concurrent awaiters, the first never resumes (`waiter1Done=False` after 1 s).

    [measured: Awaitable API probes; cited `Awaitable.cs:377, 399`]
11. **A fire-and-forget method loses some exceptions, depending on its return type.**
    - `async Awaitable` that threw: nothing anywhere.
    - `async Task`: only `TaskScheduler.UnobservedTaskException` after a GC, nothing in the Console.
    - `async void`: Console. With a token it also logs the OCE as an error: `OperationCanceledException: The operation
      was canceled.`
    - `UniTaskVoid` and `UniTask.Forget()`: Console for real errors; the OCE is dropped silently.

    [measured: "Uncaught exceptions by async return type"; cited UniTask `UniTaskScheduler.cs:18`]
12. **`Task` loops outlive play mode.** A `while (true) { await Task.Yield(); }` or `Task.Delay(50)` loop with no
    token keeps running after the Editor leaves play mode, with `isPlaying=false` and its object destroyed.
    - Domain reload enabled: the loop runs in edit mode until the next Enter Play Mode reloads the domain. It reached
      `i>=46` to `i>=58` on Unity 6 and `i>=47` to `i>=72` on Unity 7 (run2, run3).
    - Domain reload disabled: it also runs through the next play session and after it, reaching `i>=7908` to
      `i>=20284` on Unity 6 and `i>=13727` to `i>=19140` on Unity 7.

    [measured: summary d, e, rows "loop Task.Yield()" / "loop Task.Delay"]
13. **Unity 7 makes trap 12 the default.** The Unity 7 project templates ship with Enter Play Mode Options enabled
    and domain reload disabled. A project opened without `EditorSettings.asset` also came up with
    `enterPlayModeOptionsEnabled=True enterPlayModeOptions=DisableDomainReload`. On Unity 6, templates and
    `-createProject` keep domain reload on. See "Fresh-project defaults". [measured]
14. **UniTask without a token runs once more after play mode ended.** At Editor exit (d, e), pending `UniTask.Yield`
    and `NextFrame` continuations ran with `isPlaying=False` after their object's `OnDestroy`, and the next `this`
    access threw. A `UniTask.Yield` loop ran two more iterations in edit mode. UniTask then cleared its queues, and
    the state machine was collected without ever finishing. [measured: summary d, e; cited UniTask
    `PlayerLoopHelper.cs:203-219`]
15. **Awaits that are dropped never run their `finally`.** These never resumed, so code after the `await`
    (including `finally` and `using`) never ran. That the cleanup never ran is [inference]: there was no `resumed` or
    `threw` line, and most of their sentinels were collected.
    - Editor exit: `Awaitable.NextFrameAsync` and `WaitForSecondsAsync` without a token, and `UniTask.Delay` without
      a token.
    - Player `Application.Quit()`: every UniTask await that waits on the player loop (`Yield`, `NextFrame`, `Delay`,
      a web request's `ToUniTask`). This held even with `destroyCancellationToken` or the exit token; only
      `Delay(cancelImmediately: true)` threw. UniTask checks its token on the next player-loop tick, and none comes
      after `Quit()`. On Unity 7 CoreCLR the same held for `Task.Delay` with a token.

    [measured: summary d, e, f; six player runs]
16. **The exit token fires at different points in the Editor and in a player.**
    - Editor: it is cancelled synchronously inside `EditorApplication.ExitPlaymode()`, before the call returns and
      before any `OnApplicationQuit`.
    - Player: `Application.Quit()` returns at once, and the token is cancelled later in that frame, after
      `wantsToQuit` and every `OnApplicationQuit`, before `Application.quitting`.

    [measured: "Callback order / d-exit-dr-on, e-exit-dr-off, f-quit"]
17. **`EndOfFrameAsync` never completes in a batch-mode Editor without graphics.** The await was still pending after
    2692 to 3160 frames. In `-batchmode -nographics` players it completed. [measured: Awaitable API probes,
    `EndOfFrameAsync/no-token`]
18. **A cached exit token stays cancelled.** With domain reload disabled, each play session gets a new
    `Application.exitCancellationToken`. A copy kept in a static field from an earlier session is already cancelled
    [inference from the measured `exitToken=new-vs-...` lines and the cited `Application.cs:353-368`].

## Guarantees (each measured on every target tested)

A library could rely on these.

1. **`destroyCancellationToken` is cancelled on every destruction path measured**, provided it was read on the main
   thread while the object was alive and before its `OnDestroy`. The paths measured: `Destroy`, `DestroyImmediate`,
   `Destroy(component)`, `LoadScene(Single)`, `UnloadSceneAsync`, Editor play-mode exit with domain reload on and off,
   and player `Application.Quit()`. In every case:
   - The cancellation runs synchronously on the main thread, after that component's `OnDisable` and immediately before
     its `OnDestroy`.
   - Registered callbacks run in reverse registration order.

   [measured: "Callback order"]
2. **Frame placement of destruction.**
   - `Destroy(gameObject)`: `OnDisable` runs inside the call. Cancellation and `OnDestroy` follow at the end of the
     same frame, after `LateUpdate`.
   - `DestroyImmediate`: all of it runs inside the call.
   - `LoadScene(Single)`: one frame later.
   - `UnloadSceneAsync`: two frames later.

   [measured: "Callback order"]
3. **UniTask's `GetCancellationTokenOnDestroy()` overloads.**
   - On a `MonoBehaviour`, or a `Component` that is one, it is the same token as `destroyCancellationToken`
     (`sameAsDct=True`).
   - On a `GameObject` or `Transform`, it is cancelled in the same frame, after the `OnDestroy` of the MonoBehaviour
     that asked for it (the trigger is added as a later component), or one frame later for never-activated objects.

   [measured; cited `AsyncTriggerExtensions.cs:11-38`, `AsyncDestroyTrigger.cs:28-92`]
4. **`Awaitable` factories and cancellation are synchronous.**
   - A pre-cancelled token makes the factory throw OCE synchronously.
   - For `NextFrameAsync`, `WaitForSecondsAsync`, `EndOfFrameAsync` and `FixedUpdateAsync`, cancelling a pending
     await (`CancellationTokenSource.Cancel()` or `Awaitable.Cancel()`) runs the continuation inline, inside the
     `Cancel` call, on the cancelling thread.

   [measured: Awaitable API probes; cited `Awaitable.cs:105, 159, 244`]
5. **The exit token is cancelled once per play session, and the next one is fresh.**
   - Editor: before any `OnApplicationQuit` or `OnDestroy`.
   - Player: before `Application.quitting` and every `OnDestroy`.
   - In edit mode afterwards it reads `exitTokenCancelled=False`, and the next play session gets a new uncancelled
     token. That is a new instance with domain reload disabled, and a new domain with it enabled.

   [measured: "Application.exitCancellationToken across sessions"]
6. **Coroutines never resume after their MonoBehaviour is destroyed or deactivated.** [measured: a, a2, b, c1, d, e, f]
7. **`Application.Quit()` in a player ends the process with exit code 0.** It neither hangs nor logs anything during
   shutdown. These still ran after the call, all in the same frame:
   - work already queued to the main thread, such as `Task.Yield`
   - continuations run synchronously by the exit-token and destroy-token cancellation
   - in some runs, the completion of a scene load that finished during shutdown

   Nothing else ran, and no Console message followed the call in any of the six runs. [measured:
   `results/player-*.exit.txt`, summary f, "Repeat runs"]
8. **Thread hops work as named.** `Awaitable.BackgroundThreadAsync()` continues on a thread-pool thread and
   `MainThreadAsync()` returns to the main thread. [measured: thread-hop rows]

## Findings by signal

### `destroyCancellationToken`

- **Order** [measured, identical on every target]:
  - `Destroy(gameObject)`: `OnDisable` → (end of frame, after `LateUpdate`) callbacks registered on the token, last
    registered first → `OnDestroy` → UniTask `Transform`/`GameObject` tokens.
  - `DestroyImmediate`: the same sequence, all inside the call.
  - `LoadScene(Single)` and `UnloadSceneAsync`: the same sequence, one and two frames after the call.
  - Editor play-mode exit: the sequence runs after `Application.quitting` and before `EnteredEditMode`.
  - Player `Quit()`: the sequence runs after `Application.quitting`.
- **Thread and timing** [measured]: callbacks run synchronously on the main thread
  (`ctx=UnitySynchronizationContext`) inside the destruction.
- **Edge cases**:
  - Not cancelled by `enabled = false` or `SetActive(false)`.
  - First access after destruction throws `MissingReferenceException`.
  - First access inside `OnDestroy` gives a token that is never cancelled.
  - First access inside `OnDisable` during destruction works.
  - First access from a worker thread: see trap 5.
  - Never-active GameObject: never cancelled.

  [measured; cited `MonoBehaviour.bindings.cs:29-48`: the source is created lazily, and native code only cancels
  sources that exist]

### `Application.exitCancellationToken`

- **Player `Application.Quit()`** [measured]: `Quit()` returns, then later in that frame these run in order:
  - `Start` of objects created that frame
  - `Application.wantsToQuit`
  - every `OnApplicationQuit`
  - **exit-token callbacks**
  - `Application.quitting`
  - `OnDisable` / destroy token / `OnDestroy` of every object
- **Editor, domain reload on and off** [measured]: `EditorApplication.ExitPlaymode()` runs the
  `playModeStateChanged(ExitingPlayMode)` handlers, then cancels the token synchronously, and only then returns.
  `wantsToQuit` and `OnApplicationQuit` follow, then `quitting`, then the object teardown, then `EnteredEditMode`.
- **Next session**: a new token is issued [measured]. With domain reload disabled, the next play session read
  `exitToken=new-vs-<previous session>`; with it enabled, the static is new because the domain is new. The source is
  replaced only when it is already cancelled [cited `Application.cs:353-368`].

### UniTask `GetCancellationTokenOnDestroy` (2.5.10 on Unity 6, 2.5.11 on Unity 7)

- **Mechanism** [cited, read in the installed PackageCache, identical in both versions]:
  - `MonoBehaviour` and `Component`-that-is-a-`MonoBehaviour` return `destroyCancellationToken` under
    `UNITY_2022_2_OR_NEWER` (`AsyncTriggerExtensions.cs:16, 30-34`).
  - `GameObject` (and a `Component` that is not a `MonoBehaviour`) add an `AsyncDestroyTrigger` component, which
    cancels in its own `OnDestroy` (`AsyncDestroyTrigger.cs:49-55`).
  - If the trigger's `Awake` never ran, an `AwakeMonitor` polls `trigger == null` on `PlayerLoopTiming.Update`
    (`:37, 85`).
- **Timing** [measured]: the `GameObject`/`Transform` callbacks ran after the `MonoBehaviour`'s `OnDestroy` in the same
  frame. With `Destroy(component)` only the `MonoBehaviour` token fired; the `GameObject`/`Transform` tokens fired
  when the GameObject itself was destroyed.
- **Never activated** [measured]: the `GameObject`/`Transform` tokens fired one frame after `Destroy`, through the
  `AwakeMonitor`; the `MonoBehaviour`/`Component` overloads never fired.

### `Awaitable`

All measured unless marked otherwise.

- **Exception type**: `OperationCanceledException`.
  - Message `The operation was canceled.` for `NextFrameAsync`, `EndOfFrameAsync` and the managed path.
  - Message `coroutine canceled` for `WaitForSecondsAsync` and `FixedUpdateAsync`.
  - Message `Async operation canceled` for `FromAsyncOperation`.
- **When it surfaces**:
  - Pre-cancelled token: the factory throws.
  - Cancellation while pending: inline in the `Cancel` call, for `NextFrameAsync`, `WaitForSecondsAsync`,
    `EndOfFrameAsync` and `FixedUpdateAsync`.
  - `FromAsyncOperation`: only when the operation ends (trap 8).
  - `Awaitable.Cancel()` behaves exactly like cancelling the token.
- **Same Awaitable awaited twice**: `InvalidOperationException: Awaitable is in detached state` (trap 10).
- **Without a token at Editor exit**: `NextFrameAsync` never resumes and is collected; Unity clears its list when the
  exit token fires [cited `Awaitable.DelayedCall.cs:27-41`]. `WaitForSecondsAsync` never resumes:
  - Unity 6: freed only by the next domain unload.
  - Unity 7: not collected while the Editor ran.

### Pending-await matrix

The full matrix lives in `results/summary.md`: 13 await kinds × 3 tokens × 8 events (a, a2, b, c1, c2, d, e, f) per
target, plus 17 looping awaits for d, e and f. Short version for the destroy-like events a, a2 and c1:

| await | no token | `destroyCancellationToken` | exit token |
|---|---|---|---|
| coroutine | never | n/a | n/a |
| `Awaitable.NextFrameAsync` / `WaitForSecondsAsync` | resumes (+1 / when the time is up), `this` throws | OCE inside the destroy, before `OnDestroy` (c1: +1) | = no token |
| `Awaitable.FromAsyncOperation` | resumes when the op ends, `this` throws | mostly resumes normally (trap 8) | = no token |
| `UniTask.Yield` / `NextFrame` / `Delay` / `ToUniTask` | resumes (+1 / when done), `this` throws | OCE +1, after `OnDestroy` | = no token |
| `UniTask.Delay(cancelImmediately: true)` | resumes, `this` throws | OCE inside the destroy, before `OnDestroy` | = no token |
| `Task.Yield()` | resumes in the same frame (before the deferred destroy) | n/a | n/a |
| `Task.Delay` | resumes, `this` throws | TCE +0 (Unity 6) / +1 (Unity 7 CoreCLR) | = no token |

At Editor exit (d, e), with no token:
- Awaitables and `UniTask.Delay` never resume.
- UniTask `Yield`/`NextFrame` resume once after play mode ended.
- `Task` loops leak (trap 12).

With the destroy or exit token at Editor exit, every frame-based or timed kind ends with OCE/TCE. Awaits on an async
operation (web request, scene load) may finish normally first. At player quit (f), the only continuations that run
before the process ends are:
- those run synchronously by the destroy or exit token
- queued `Task.Yield` work
- sometimes, a scene load that completes during shutdown

### Fresh-project defaults

`m_EnterPlayModeOptionsEnabled` / `m_EnterPlayModeOptions` in `ProjectSettings/EditorSettings.asset`. The flags are
`DisableDomainReload = 1` and `DisableSceneReload = 2` [cited `Editor/Mono/EditorSettings.bindings.cs:66-74`
(6000.0.85f2), `:78-86` (7000.0.0a23)]. The options take effect only when `Enabled` is 1.

| how the project was created | 6000.0.85f2 | 7000.0.0a23 |
|---|---|---|
| bundled templates (every `.tgz` in the Editor) | 0 / 3 (2d-cross-platform 5.1.0, 3d-cross-platform 17.0.12, 3d-high-end 17.0.6): domain and scene reload **on** | 1 / 1 (2d-cross-platform 9.0.1, urp-blank): domain reload **off** |
| `Unity -batchmode -createProject` | 1 / 0: both reloads **on** | 1 / 1: domain reload **off** |
| folder opened without `EditorSettings.asset` (run1) | `enterPlayModeOptionsEnabled=False enterPlayModeOptions=None` | `enterPlayModeOptionsEnabled=True enterPlayModeOptions=DisableDomainReload` |

[measured: `results/fresh-defaults-6000.0.85f2.txt`, `results/fresh-defaults-7000.0.0a23.txt`; third row:
`project-settings-before-driver` line of `results/v1-three-sessions/editor-*-run1.excerpt.tsv`]

On Unity 7, every way of making a new project measured here gives **domain reload disabled**. By default, then,
`Task` continuations survive from one play session into the next (trap 12, measured), and static fields are not reset
[inference from the flag's meaning].

## Runtimes and builds

Each runtime line is printed by the probe itself (`env` line of every log). The table has no durations: the
`seconds=` fields of the `.exit.txt` files are wall-clock time taken under load average > 200 and are not a
measurement. [measured]

| target | logs in `results/` | runtime | build | process exit code (run2 / run3) |
|---|---|---|---|---|
| Editor 6000.0.85f2 | `editor-6000.0.85f2-run2.compact.tsv`, `-run3.compact.tsv` | Mono 6.13.0, `debugBuild=True` | batch-mode Editor, `-nographics` | 0 / 0 |
| Editor 7000.0.0a23 | `editor-7000.0.0a23-run2.compact.tsv`, `-run3.compact.tsv` | CoreCLR, .NET 10.0.10-dev, `debugBuild=True` | same | 0 / 0 |
| Player 6000.0.85f2 IL2CPP | `player-6000.0.85f2-il2cpp-run2.tsv`, `-run3.tsv` | IL2CPP | Release C++, OptimizeSpeed | 0 / 0 |
| Player 6000.0.85f2 Mono | `player-6000.0.85f2-mono-run2.tsv`, `-run3.tsv` | Mono 6.13.0 | see Failures (build exit code) | 0 / 0 |
| Player 7000.0.0a23 CoreCLR | `player-7000.0.0a23-coreclr-run2.tsv`, `-run3.tsv` | CoreCLR, .NET 10.0.10-dev | | 0 / 0 |
| Player 7000.0.0a23 IL2CPP | none: **not measured** | | not built (see "Not verified") | |

All players:
- non-development (`debugBuild=False`), macOS arm64, `-releaseCodeOptimization`, managed stripping Minimal
- run with `-batchmode -nographics`
- build settings recorded in `results/player-<version>-<backend>.build.txt`

UniTask:
- 2.5.10 on Unity 6 and 2.5.11 on Unity 7, from OpenUPM, MIT licence.
- Its assembly reports version `0.0.0.0`; the package version comes from the manifest.

Machine: see Environment.

## Failures, surprises, re-runs

- **First player attempt hung.** The windowed Unity 7 CoreCLR player stopped logging at frame 3. Its main thread was
  in `semaphore_wait_trap`, called from `UnityPlayer.dylib` inside an `NSTimer` callback, while macOS reported
  `UserIsActive 0` (display idle). The log and the stack are in `results/failed/`; the process (started by this
  harness) was stopped.
  Every player was then run with `-batchmode -nographics`. That the idle display blocked the frame is
  [inference]; it was not re-tested with an active display.
- **Disk full** (shared disk, about 15 parallel agents). The first Unity 7 CoreCLR and Unity 6 IL2CPP builds failed
  with `System.IO.IOException: No space left on device`. `build-player.sh` now refuses to start below 6 GB free (3 GB
  for Mono/CoreCLR) and deletes IL2CPP debug data after a build. Free space later fell below 1 GB, so the finished
  Unity 6 project and the player builds under `work/` were deleted after their runs (`setup.sh` and `build-player.sh`
  recreate them).
- **Unity 6 Mono build exit code.** The Editor logged `Build Finished, Result: Success.` and the build script wrote
  `result=Succeeded errors=0`, but the Editor process exited with code 127. The player it produced was run.
  [measured: `work/build-mono.log`, not committed]
- **Repeat runs.** Every `run3` log was compared cell by cell with `run2` ("Repeat runs" in `results/summary.md`).
  - 115 of 1638 compared cells differ: Editors 76 of 936, players 39 of 702.
  - Every differing cell is one of two cases:
    - An await that finishes on its own clock (a refused web request, a scene load, a 250 ms delay) racing the event
      under test. These are web requests 36, scene loads 24, timed delays 54.
    - One case (`AwNextFrame/None` at player quit) where only the time of a finalizer differs.
  - No cell of a frame-based await (`NextFrameAsync`, `Yield`, `NextFrame`, `Task.Yield`, coroutine) differs.
  - The sequence of `OrderProbe` callbacks and `Application`/exit-token signals is identical between `run2` and
    `run3` for every group on every target. That covers 34 groups per Editor log and 16 per player log, compared by
    a one-off script over the TSVs.
  - The `Task` loops of trap 12 reproduced in `run3`: domain reload on, `i>=58` (Unity 6) and `i>=72` (Unity 7);
    domain reload off, `i>=20284` and `i>=19140`, again into the next session.
- **Surprises re-run to try to falsify them.**
  - The worker-thread first access succeeding in players: both runs of every player.
  - The `Task` loop surviving into the next session (Editor, domain reload off): run1 (excerpt in
    `results/v1-three-sessions/`, different session layout), run2 and run3.
  - `Awaitable.FromAsyncOperation` ignoring cancellation: run1, run2 and run3 Editors, both runs of every player.
- **Harness fixes.** The first harness iteration (run1) had three faults. `results/v1-three-sessions/` keeps an
  excerpt of it: settings lines and `Task`-loop lines; the full logs are in `work/`, not committed. The faults:
  - A closure captured a reused variable.
  - A thread-pool cancel raced the next frame; it now blocks the main thread until the cancel returns.
  - Console lines of the uncaught-exception probes could not be attributed; they now run one at a time.

  Its matrix cells are not used.

## Not verified

- A windowed player with an active display (see Failures).
- Development players. In them, `MissingReferenceException` and the worker-thread check may come back [inference].
- Windows, Linux, mobile and WebGL players.
- Other UniTask versions.
- What `Awaitable.FromAsyncOperation` cancellation does to the underlying operation: whether the request is aborted
  or runs to completion. Only the await was observed.
- Whether pending `async` state machines leaked by the Unity 7 Editor (reported "not collected") are freed later. The
  sentinels' finalizers did not run on CoreCLR before the Editor exited.
- The 7000.0.0a23 IL2CPP player. It was not built: free disk space stayed below the build script's limit while about
  15 agents shared the machine, and the lead then dropped it from this task. `./build-player.sh 7000.0.0a23 il2cpp`
  followed by `./run-player.sh 7000.0.0a23 il2cpp run2` (and `run3`) would add it; the build writes about 2 GB.
- The full Editor logs (about 380 kB each) are over the 200 kB limit for `results/`. They stay in `work/raw/`, which
  is not committed; `results/` holds the compact logs derived from them (see "Which file holds what"). The compact
  logs reproduce `results/summary.md` exactly (`summarize.py --compact` checks this). They do not contain the rows
  the summary never reads: the wall-clock column and the redundant rows of matrix probes listed there. Those rows
  exist only in `work/raw/`.

## Method

One probe assembly (`src/Runtime`) runs inside a play session and appends every observation to a TSV file, one line
per observation, file closed after every line (the process may be quitting or the domain unloading right after).
Columns: sequence number (continues across domain reloads), monotonic milliseconds, `Time.frameCount`, managed
thread id, main thread or not, `Application.isPlaying`, a random id of the scripting domain (changes on every domain
reload), session label, group, cell, event, detail. Values that Unity only allows on the main thread are cached and
prefixed with `~` when a line is written from another thread. The milliseconds were taken under load average > 200;
nothing in this README or in `results/summary.md` uses them. Frame offsets and orders are behaviour, not timing.

### Which file holds what

| file | content |
|---|---|
| `results/player-<version>-<backend>-run2.tsv`, `-run3.tsv` | full observation log of one player process (all columns) |
| `results/player-<version>-<backend>-<run>.exit.txt`, `.build.txt` | the player's exit code; the build settings the build script read back |
| `results/editor-<version>-<run>.compact.tsv` | compact Editor log: every row `summarize.py` reads, without the `ms` column. Inside the pending-await matrix it keeps per probe cell only the rows that decide the cell: the first resume or throw, the first touch after it, the `OnDestroy` row when it decides "before/after OnDestroy", the `await-start` and `collected` rows of a cell that never resumed, and every `loop-iter` / `loop-threw` row. `^` in the domain and session columns means "same as the row above". |
| `work/raw/editor-<version>-<run>.tsv` (not committed) | full Editor log; `summarize.py` prefers it when present |
| `results/editor-<version>-<run>.exit.txt` | Editor exit code |
| `results/summary.md` | every table, generated by `summarize.py` from the logs above |
| `results/fresh-defaults-<version>.txt` | Enter Play Mode settings of the bundled templates and of `-createProject` |
| `results/v1-three-sessions/*.excerpt.tsv` | first harness iteration: settings lines and `Task`-loop lines (full logs in `work/v1-three-sessions/`, not committed) |
| `results/failed/` | log and main-thread stack of the windowed player that hung |

- **Pending-await matrix** (`Conductor.Group`): for every await kind (13 kinds, below) and every token (none,
  `destroyCancellationToken`, `Application.exitCancellationToken`), one `AwaitProbe` component on its own GameObject
  starts the await and, in the same frame, the event under test is applied to all of them: `Destroy(gameObject)`,
  `DestroyImmediate(gameObject)`, `SetActive(false)`, `SceneManager.LoadScene("Empty", Single)` (probes in the active
  scene), `SceneManager.UnloadSceneAsync(scene)` (probes moved to a scene made by `CreateScene`). Each await logs
  `resumed` or `threw <exception>`; after resuming it reads `gameObject` and logs `touch-ok` or the exception. Each
  probe's async method holds a `Sentinel` object whose finalizer logs `collected`; after a 1.2 s window the conductor
  runs `GC.Collect` + `WaitForPendingFinalizers` twice. A cell that never resumed is therefore "collected" (nothing
  references the state machine any more) or "not collected".
- **Exit events** (`Conductor.Arm`): the same probes plus 17 `while (true)` loops (coroutine, `Awaitable.NextFrameAsync`,
  `Awaitable.WaitForSecondsAsync(0.05)`, `UniTask.Yield`, `UniTask.Delay(50)`, `Task.Yield`, `Task.Delay(50)`, each
  with the three tokens where the API takes one) are started, then in the same frame the exit is requested:
  `EditorApplication.ExitPlaymode()` (Editor) or `Application.Quit()` (player). Loops log iteration 1, 2, 10, 100, ...
  and every change of session / domain / play state.
- **Callback order** (`OrderProbe`): a MonoBehaviour that logs `Awake`, `OnEnable`, `Start`, `OnDisable`, `OnDestroy`,
  `OnApplicationQuit`, reads `destroyCancellationToken` in `Awake` and registers a callback on it, and registers
  callbacks on UniTask's `GetCancellationTokenOnDestroy()` for its GameObject, its Transform, itself typed as
  `Component` and itself typed as `MonoBehaviour`. Process-wide hooks log `Application.wantsToQuit`, `quitting`,
  `unloading`, a callback on `Application.exitCancellationToken`, and (Editor) `playModeStateChanged` and assembly
  reload events.
- **Edge cases of `destroyCancellationToken`** (`Conductor.Signals`): disable / deactivate, first access after the
  object was destroyed, inside `OnDestroy`, inside `OnDisable` during destruction, from a thread-pool thread, and on a
  component whose GameObject was never active.
- **`Awaitable` API** (`Conductor.Api`): `NextFrameAsync`, `WaitForSecondsAsync`, `EndOfFrameAsync`, `FixedUpdateAsync`,
  `FromAsyncOperation(UnityWebRequest)`, each without a token, with a pre-cancelled token, cancelled on the main thread
  while pending, with `Awaitable.Cancel()`, and cancelled from a thread-pool thread (the main thread blocks until the
  cancel returned, so the await is still pending); thread hops with `BackgroundThreadAsync` / `MainThreadAsync`;
  awaiting one `Awaitable` twice in a row, after its instance was reused by the pool, and from two awaiters at once.
- **Uncaught exceptions** (`Conductor.Uncaught`): `async void`, `async Awaitable`, `async Task`, `async UniTaskVoid`,
  `async UniTask` + `Forget()`, each awaiting the next frame and then touching `transform` of its destroyed object,
  without and with `destroyCancellationToken`, one at a time; the Console (`Application.logMessageReceivedThreaded`)
  and `TaskScheduler.UnobservedTaskException` are logged.
- **Editor driver** (`src/Editor/Driver.cs`): a batch-mode Editor started with `-executeMethod` (no `-quit`) runs four
  play sessions, its step kept in `SessionState`: s1 domain reload enabled (matrix, then exit = event d, 4 s of edit
  mode), s2 domain reload enabled (observe 4 s: what survives into the next session), s3 domain reload disabled
  (matrix, then exit = event e, 4 s of edit mode), s4 domain reload disabled (observe 4 s). Settings are switched with
  `EditorSettings.enterPlayModeOptionsEnabled` / `enterPlayModeOptions`; exit with `EditorApplication.Exit`.
- **Players** (`src/Editor/BuildScript.cs`): non-development macOS arm64 players, built from a batch Editor with
  `-releaseCodeOptimization`; IL2CPP C++ configuration Release, code generation default, managed stripping Minimal,
  `runInBackground`. They run the same sequence and finish with event f (`Application.Quit()`); `run-player.sh` starts them with
  `-batchmode -nographics` (a windowed run hung, see Failures). Each was run twice (`run2`, `run3`).

The await kinds: coroutine `yield return null`; `Awaitable.NextFrameAsync`, `WaitForSecondsAsync(0.25)`,
`FromAsyncOperation(UnityWebRequest.SendWebRequest())`, `FromAsyncOperation(SceneManager.LoadSceneAsync(additive))`;
`UniTask.Yield`, `UniTask.NextFrame`, `UniTask.Delay(250)`, `UniTask.Delay(250, cancelImmediately: true)`,
`UnityWebRequest...ToUniTask()`, `LoadSceneAsync(...).ToUniTask()`; `Task.Yield()` (no token parameter exists),
`Task.Delay(250)`. The web request goes to `http://127.0.0.1:9/` (nothing listens; connection refused).

## How to reproduce

```bash
cd docs/design/2.0/experiments/lifetimes
./run-editor.sh 6000.0.85f2 run2          # Editor, four play sessions -> work/raw/editor-6000.0.85f2-run2.tsv
./run-editor.sh 7000.0.0a23 run2          # and run3 of both, for the repeat comparison
./build-player.sh 6000.0.85f2 il2cpp      # also: mono
./build-player.sh 7000.0.0a23 coreclr     # also: il2cpp
./run-player.sh 6000.0.85f2 il2cpp run2   # -> results/player-6000.0.85f2-il2cpp-run2.tsv (+ .exit.txt); also run3
./fresh-defaults.sh 6000.0.85f2           # Enter Play Mode defaults of templates and of -createProject
python3 summarize.py --compact            # work/raw/*.tsv -> results/*.compact.tsv, checks they give the same summary,
                                          # writes results/summary.md
python3 summarize.py                      # -> results/summary.md (from work/raw/ when present, else the compact logs)
python3 summarize.py --from-compact       # from the committed files only
```

`run-editor.sh`, `build-player.sh` and `fresh-defaults.sh` refuse to start a Unity process when less than 25 GB is
free or another Unity process of this experiment is running (`preflight_unity` in `_common.sh`).

`setup.sh` generates the throwaway projects `work/proj` (Unity 6) and `work-u7/proj` (Unity 7) from `src/`; both are
git-ignored. Dependencies are restored at run time: UniTask 2.5.10 (Unity 6) / 2.5.11 (Unity 7) from OpenUPM
(`https://package.openupm.com`, MIT licence), plus Unity's built-in modules. Every Unity process runs under a
watchdog (`_common.sh`).

## Environment

Apple M4 Max (16 cores, 64 GB), macOS 26.4.1, arm64. About 15 other agents were running Unity builds at the same
time (load average up to 250). This experiment measures no time: frame offsets, orders, exception types and Console
lines are behaviour, and no wall-clock number is reported. Editors run with `-batchmode -nographics`, so nothing
renders in the Editor runs.

## Sources read (cited)

UnityCsReference, tags `6000.0.85f2` and `7000.0.0a23` (https://github.com/Unity-Technologies/UnityCsReference,
accessed 2026-12-08). Line numbers are for `6000.0.85f2`; `7000.0.0a23` in brackets where it differs.

- `Runtime/Export/Scripting/MonoBehaviour.bindings.cs:29-48` [32-51]: `destroyCancellationToken` throws
  `MissingReferenceException("DestroyCancellation token should be called atleast once before destroying the
  monobehaviour object")` when `this == null`; otherwise lazily creates a `CancellationTokenSource` and calls the native
  `OnCancellationTokenCreated()` (line 203 [206]); native code calls `RaiseCancellation()` (`m_CancellationTokenSource?.Cancel()`).
  The token source is created only on first access, so the native side only knows about tokens that were read.
- `Runtime/Export/Application/Application.cs:353-368` [366-381]: one static `CancellationTokenSource`;
  `Internal_InitializeExitCancellationToken` replaces it only when it is already cancelled;
  `Internal_RaiseExitCancellationToken` cancels it. Both are called from native code.
- `Runtime/Export/Scripting/Awaitable.DelayedCall.cs:27-41, 62-75, 81-98` [29-43, 64-77, 91-108]: `NextFrameAsync` and
  `EndOfFrameAsync` are managed awaitables kept in two static lists; the first use registers
  `OnDelayedCallManagerCleared` on `Application.exitCancellationToken`, which clears both lists (pending awaits are
  dropped, their continuations never run). All four factories call `cancellationToken.ThrowIfCancellationRequested()`
  first (lines 30, 47, 56, 65 [32, 49, 58, 67]). Unity 7 adds `keepsEditorPlayerLoopUpdating` (line [113], UUM-148723):
  pending next-frame awaitables keep the edit-mode player loop running.
- `Runtime/Export/Scripting/Awaitable.cs:105` [114]: a token is wired with `cancellationToken.Register(c => c.Cancel())`;
  `Cancel()` (line 244 [303]) completes a managed awaitable with `new OperationCanceledException()` and
  `RunOrScheduleContinuation` (line 159 [168]) runs the continuation **inline on the calling thread** unless an
  explicit thread affinity was requested. A native awaitable (`WaitForSecondsAsync`, `FixedUpdateAsync`,
  `FromAsyncOperation`) is cancelled through `CancelNativeAwaitable`. Awaiting a released (pooled) instance throws
  `InvalidOperationException("Awaitable is in detached state")` (line 377 [436]); `SetContinuation` stores a single
  continuation (line 399 [458]), so a second concurrent awaiter replaces the first. Unity 7 adds a pool generation
  counter, `CodeLoadedScope.CancelIfNotInGeneration` (line [245]) and `LogExceptionsAndForget()` (line [474]).
- `Runtime/Export/Scripting/Awaitable.AsyncOperation.cs:19-22`: `FromAsyncOperation(op, token)` checks the token once,
  then wraps a native awaitable.
- `Runtime/Export/Scripting/Awaitable.Threading.cs:21-29` [25-33]: `MainThreadAsync()` and `BackgroundThreadAsync()`
  take **no** `CancellationToken` on either version.
- `Runtime/Export/Scripting/Awaitable.AsyncMethodBuilder.cs:133-138` [137-142]: an `async Awaitable` method stores its
  exception in the returned `Awaitable`; nothing logs it unless someone awaits it.

UniTask, read in the installed packages (`work/proj/Library/PackageCache/com.cysharp.unitask@15a4a7657f99`, 2.5.10;
`work-u7/proj/Library/PackageCache/com.cysharp.unitask@182a3b1e0e11`, 2.5.11; the cited files are identical in both):

- `Runtime/Triggers/AsyncTriggerExtensions.cs:11-38`: under `UNITY_2022_2_OR_NEWER` (true on both Unity versions)
  `GetCancellationTokenOnDestroy(this MonoBehaviour)` returns `destroyCancellationToken` (line 16);
  `GetCancellationTokenOnDestroy(this Component)` returns `destroyCancellationToken` when the component is a
  `MonoBehaviour` (lines 30-34), otherwise the `AsyncDestroyTrigger` token (line 37);
  `GetCancellationTokenOnDestroy(this GameObject)` always uses `AsyncDestroyTrigger` (line 24).
- `Runtime/Triggers/AsyncDestroyTrigger.cs:28-55, 73-92`: a `[DisallowMultipleComponent]` component added on demand;
  cancels in its own `OnDestroy` (line 49-55); if its `Awake` never ran (inactive GameObject) it registers an
  `AwakeMonitor` on `PlayerLoopTiming.Update` (line 37) that polls `trigger == null` every frame (line 85) and then
  cancels.
- `Runtime/PlayerLoopHelper.cs:203-219`: on `EnteredEditMode` / `ExitingEditMode` every runner and yield queue is run
  once more (`runner.Run()`, line 211) and then cleared (line 212); `:327-355`: in edit mode
  `EditorApplication.update` drives the runners (`ForceEditorPlayerLoopUpdate`, skipped while
  `isPlayingOrWillChangePlaymode`, line 339).
- `Runtime/UniTaskScheduler.cs:18, 41-90`: unobserved exceptions of `UniTaskVoid` / `Forget()` are logged with
  `Debug.LogException` except `OperationCanceledException`, which is dropped (`PropagateOperationCanceledException = false`).
- `Runtime/UniTask.Delay.cs:714-793`: without `cancelImmediately` the delay promise checks the token in `MoveNext`
  (once per player-loop tick); with it, a token registration completes the promise from the cancelling call.
