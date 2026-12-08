# Console integration: can a library choose where a Console double-click lands?

Research A2, issue #121. The summary table is in this README (section "Summary table"); the harness of this agent
refused to write a separate `results/summary.md` report file ("Subagents should return findings as text, not write
report files"), so `results/` holds raw outputs only.

## Question
Can a library emit an Editor Console entry such that
1. double-clicking it opens a file and line **chosen by the library** (the user's call site, or where an `Error` value
   was created earlier), never the library's own logging method;
2. the entry pings a **context object**;
3. the stack trace shown is free of library frames?

Scenario: `Error.New("Save.Corrupt")` captures `[CallerFilePath]`, `[CallerLineNumber]`, `[CallerMemberName]` in one
place; the value travels; `result.LogIfFailed(context)` logs it somewhere else.

## Answer
- **Goal 1, call site: yes, with public API, on both versions.** Put `[UnityEngine.HideInCallstack]` on *every*
  library method between the user's code and `Debug.LogError` / `Debug.LogException`. The double-click then opens the
  user's line that called the library, from all five library homes tested (measured, rows b, s, r).
- **Goal 1, creation site: no.** No public mechanism makes the *double-click* open the line where the `Error` was
  created. The Console takes the entry's file and line from the first real stack frame that is not
  `[HideInCallstack]`; synthetic frames in the message (d), `<a href>` tags (e), an exception's overridden
  `StackTrace` (f), `[StackTraceHidden]` / `[DebuggerHidden]` / `[DebuggerStepThrough]` / `AggressiveInlining` (c)
  and a custom `ILogHandler` (i) never changed it (measured). It only works with an `[OnOpenAsset]` hack (h, with
  false redirects) or with internal API (k1 `Debug.LogCompilerMessage`, k2
  `LogEntries.AddMessageWithDoubleClickCallback`). The recipe puts the creation site one click away instead: a link in
  the message (r, measured: the click opens the creation site on both versions).
- **Goal 2, context: yes**, for every mechanism, through the `context` argument (measured).
- **Goal 3, trace free of library frames: not by default.** Hidden frames stay in the text as lines without a file
  link. The per-user Console option "Strip logging callstack" (off by default) removes them on 6000.0.85f2 but **not
  on 7000.0.0a23** (measured; signature-format mismatch, see finding 4). The `UnityEngine.Debug:LogError` line always
  stays.
- **Players** have no double-click. What Player.log shows depends on the backend far more than on the library:
  IL2CPP (both versions) prints method names without file or line, and the library and user frames are missing
  (inference: inlined by the C++ compiler); 7000.0.0a23 CoreCLR release players print **no** stack trace for
  `Debug.LogError` at all; CoreCLR development players print every frame, hidden ones included, without file or line
  (measured, section Players).

## Recommended recipe
`src/recipe/ConsoleFriendlyErrors.cs` (public API only; compiled and measured on both versions, row r):
```csharp
public readonly struct Error {                    // creation site: constants the compiler writes into the caller
    public static Error New(string code, [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0, [CallerMemberName] string member = "") => new Error(code, file, line, member);
}
public static class ResultLogging {
    [HideInCallstack] public static void LogIfFailed(this Result result, Object context = null)
    { if (result.IsFailure) Emit(result.Error, context); }
    [HideInCallstack] private static void Emit(in Error error, Object context)   // every library frame hidden
    { Debug.LogError(Describe(error), context); }                                 // LogError, not LogFormat(LogOption)
    // Editor: "Save.Corrupt\n(created in LoadR at <a href="Assets/Game/SaveGame.cs" line="70">Assets/...:70</a>)"
    // Player: "Save.Corrupt (created in LoadR at SaveGame.cs:70)"  (file name only: no build-machine path in logs)
}
```
Result (measured, both versions): double-click -> the `LogIfFailed` call site; single click -> pings `context`; link
click -> the creation site; Player.log -> `Save.Corrupt (created in LoadR at SaveGame.cs:70)`.
Rules the measurements give (measured unless marked):
1. Hide **every** library frame: one unhidden helper (b.outeronly) sends the double-click into the library again.
2. Call `Debug.LogError` / `LogWarning` / `Log` / `LogException` / `unityLogger.Log` from the hidden method. Not
   `Debug.LogFormat(LogType, LogOption, ...)`: on 6000.0.85f2 that overload resolves to a frame two below the caller,
   even from user code (row d').
3. Link paths: `Assets/...` relative to the project (the Editor's working directory, which the recipe uses because it
   can be read from any thread) or `Packages/<name>/...`; absolute paths also work and go to the code editor directly.
4. (inference) Check `Debug.unityLogger.IsLogTypeAllowed(LogType.Error)` before building the message: with logging
   disabled the probe's `LogIfFailed` still allocates 480-553 B per call, all of it string building (measured,
   allocation table in "Cost"; the recipe file does not do this yet).
5. (inference) Do not rely on `[CallerFilePath]` for anything but display: it is an absolute build-machine path
   unless the *caller's* assembly is compiled with `-pathmap`, which a library cannot set for its users.

## Method
- **Cited:** UnityCsReference at the exact tags `6000.0.85f2` and `7000.0.0a23`
  (https://github.com/Unity-Technologies/UnityCsReference, accessed 2026-12-08). Files were fetched into
  `work/ref/<tag>/` (git-ignored, not vendored).
- **Measured, Editor:** `src/editor/ConsoleProbe.cs` runs in a batch-mode Editor (`-batchmode -nographics`,
  `-executeMethod`, exits by itself). For every mechanism it clears the Console, emits one entry, reads it back
  through the internal `UnityEditor.LogEntries.StartGettingEntries / GetEntryInternal / EndGettingEntries` (what
  `ConsoleWindow` calls), records `file`, `line`, `column`, `mode`, `instanceID` (Unity 6) / `entityId` (Unity 7),
  then calls `LogEntries.RowGotDoubleClicked(row)` (what `ConsoleWindow` calls on a double-click,
  `Editor/Mono/ConsoleWindow.cs:783` at 6000.0.85f2, `:840` at 7000.0.0a23) and records where the open request goes.
  Nothing is opened: an `[OnOpenAsset(-1000)]` recorder returns `true`, and `Unity.CodeEditor.CodeEditor.m_CurrentEditor`
  (the editor native code falls back to for files that are not assets, `CodeEditor.OpenProject`,
  `Editor/Mono/CodeEditor/CodeEditor.cs:76` / `:81`) is swapped in memory for a recorder; no EditorPrefs are written;
  the Console flags are saved and restored. The text the detail pane shows is computed by calling the Console's own
  `ConsoleWindow.StacktraceWithHyperlinks(text, callstackStart, strip, mode)` with the "Strip logging callstack" flag
  off and on. Hyperlink clicks are simulated by building the attribute dictionary with the Console's own
  `EditorGUI.s_ATagRegex` and invoking Unity's handler `EditorGUI.EditorGUI_OpenFileOnHyperLinkClicked`.
- The library (`src/lib/ProbeLib.cs`) is compiled five times, from five homes: `Assets/` (asmdef), `Assets/` with a
  per-asmdef `csc.rsp -pathmap`, an embedded package under `Packages/`, a `file:<folder>` package outside the project,
  and a `file:<tarball>` package (extracted to `Library/PackageCache`, immutable). User code is `src/game/SaveGame.cs`.
- **Measured, players:** `src/player/PlayerProbe.cs` (macOS arm64 players, run with `-batchmode -nographics`) records
  what `Application.logMessageReceived` receives per mechanism (the text Player.log gets), with the default stack-trace
  settings and with `Application.SetStackTraceLogType(LogType.Error/Exception, StackTraceLogType.None)`, then times
  the capture variants (g) and one log call per mechanism and setting (`src/player/Bench.cs`: 3 warm-up rounds with
  200 ms pauses, 7 interleaved passes, allocation from a separate pass). Each player ran 3 times. The timings of those
  runs are invalid (taken under load average > 200, see "Cost"); `time-players.sh` re-times built players on a quiet
  machine and `summarize-players.py` merges its runs (minimum of the minima, median of the medians, uptime per run).

## How to reproduce
```
./setup.sh 6000.0.85f2 u6 && ./run-editor-probe.sh 6000.0.85f2 u6 u6-batch batch
./setup.sh 7000.0.0a23 u7 && ./run-editor-probe.sh 7000.0.0a23 u7 u7-batch batch
./build-players.sh 6000.0.85f2 u6 il2cpp both
./build-players.sh 7000.0.0a23 u7 coreclr both && ./build-players.sh 7000.0.0a23 u7 il2cpp both
./inspect-builds.sh 6000.0.85f2 u6 && ./inspect-builds.sh 7000.0.0a23 u7
./compiler-options.sh 6000.0.85f2 u6 && ./compiler-options.sh 7000.0.0a23 u7
# timings, later, on a quiet machine (refuses when the 1-minute load average is above 8 or a Unity Editor runs):
./time-players.sh
```
Every Unity invocation runs under a watchdog (`run-editor-probe.sh`: 25 min; builds 40 min; player runs 15 min).
Results written by the probes contain this machine's absolute paths; they were replaced by `<REPO>` (the repository
root) afterwards with `sed`, as `inspect-builds.sh` and `compiler-options.sh` do themselves.

## Environment
Apple M4 Max (16 cores, 64 GB), macOS 26.4.1, arm64. Unity 6000.0.85f2 Editor: `Mono 6.13.0 (explicit/31fc4219)`.
Unity 7000.0.0a23 Editor: `.NET 10.0.10-dev` (CoreCLR). All measurements (2026-12-08) ran while about 14-15 other
agents ran Unity/dotnet jobs on the same machine (load average above 200 at the worst, disk 99-100 % full). This does
not affect which file, line, frame or text an entry gets (the correctness results; every player run agreed 3 out of 3)
but makes every timing invalid: see "Cost".

## Summary table (Editor, both versions)

All rows **measured** (raw rows: `results/editor-u6-batch.tsv`, `results/editor-u7-batch.tsv`; full text of every
entry, the detail-pane rendering with the strip flag off/on, `logMessageReceived` arguments and every open request:
`results/editor-u*-batch-detail.compact.txt`, a derivative of the full probe output without the probe-harness frames
below the call site and without renderings identical to the strip-off one, made by `compact-detail.py`; the full
files, 230-243 kB, are in the git-ignored `work/editor-u6-batch-detail.txt` and `work-u7/editor-u7-batch-detail.txt`). Batch mode only (`-batchmode -nographics`): every mechanism could be observed
there, so no GUI Editor was launched. "Call site" = the user's line that called the library; "creation site" = the line
of `Error.New(...)` in `Assets/Game/SaveGame.cs`. Context = the entry's `instanceID` (6000.0) / `entityId` (7000.0)
equals the context object's id; the Console pings exactly that id on a single click (**cited**
`Editor/Mono/ConsoleWindow.cs:632-634` at 6000.0.85f2, `:670-671` at 7000.0.0a23). Cost per row: player time
not measured (invalid, load average > 200), Editor order of magnitude only; see "Cost".

| # | Mechanism | 6000.0.85f2 double-click | 7000.0.0a23 double-click | Context | Trace in the detail pane | Caveats |
|---|---|---|---|---|---|---|
| a | `Debug.LogError(msg, ctx)` in a library method | library line, from all five homes (Assets, Assets+pathmap, embedded, `file:`, package cache) | same | yes | library frame with a link | `file:`/Assets/embedded(7000) requests reach `[OnOpenAsset]`; package-cache (both) and embedded (6000) entries are stored as `./Library/PackageCache/..`, `./Packages/..` and go **straight to the code editor**, bypassing `[OnOpenAsset]` |
| b | `[HideInCallstack]` on **every** library frame (b.nested: two hidden frames) | **call site**, all homes | **call site**, all homes | yes | library frames kept as lines without location; "Strip logging callstack" ON removes them on 6000.0, **not on 7000.0.0a23** | one unhidden helper in between (b.outeronly) sends the double-click into the library again; the strip flag never changes the target |
| c | `[StackTraceHidden]` (polyfill on 6000.0, BCL type on 7000.0), `[DebuggerHidden]`, `[DebuggerStepThrough]`, `[MethodImpl(AggressiveInlining)]` | library line: no effect | library line: no effect | yes | library frame with location | the Editor compiles with `/optimize-` (6000.0) / `Optimize=False` (7000.0), so nothing is inlined there |
| d | `LogFormat(LogType.Error, LogOption.NoStacktrace, ctx, ..)` with a synthetic frame line in the message (`(at Assets/..:N)`, absolute, `Packages/..`, CoreCLR `in ..:line N`, on its own line or the first line) | `./Runtime/Export/Debug/Debug.bindings.h:40`: the code editor is asked to open `<project>/./Runtime/Export/Debug/Debug.bindings.h` | same, `:35` | yes | the synthetic line is part of the message: not parsed, not linked | no variant of the synthetic line was picked up; NoStacktrace is worse than the baseline for double-click |
| d' | the same overload with `LogOption.None` (d.mono.rel.withstack, x.user.logformat, x.lib.logformat.plain) | **wrong frame**: always the probe's `RunCase` frame, two frames below the caller, also when user code calls `Debug.LogFormat(LogType, LogOption, ..)` directly | correct (call site / library line, as a and b) | yes | normal trace | 6000.0 only. `LogError`, `LogErrorFormat`, `unityLogger.Log` from a hidden method resolve to the call site on both (x.lib.*) |
| e | `<a href="Assets/..|/abs/..|Packages/.." line="N">` in the message | unchanged (as d, d') | unchanged | yes | the tag stays in the text; a click (simulated after the hit test) opens `Assets/..` via `[OnOpenAsset]` at N, an absolute path via the code editor directly at N, `Packages/..` via `[OnOpenAsset]` at N | `Uri.IsWellFormedUriString(abs, Absolute)` is false on both, so absolute paths are not sent to `Application.OpenURL` (**cited** `EditorGUI.cs:1518` / `:1707`). Rendering and hit-testing of `<a>` in the pane: not verified (needs a real click) |
| f | `Debug.LogException(new SyntheticTraceException(msg, trace), ctx)`, `StackTrace` overridden, never thrown | library line of the `LogException` call; **call site** when that method is `[HideInCallstack]` | same | yes | the synthetic frames come first and **are linked** (they are in the stack part), followed by the real stack of the `LogException` call; a CoreCLR-format synthetic line (`in path:line N`) is linked on 7000.0 only | an exception entry (`SyntheticTraceException: ...`); the synthetic trace never decides the double-click |
| h | `[OnOpenAsset(-2000)]` in the package's Editor asmdef + hidden `LogIfFailedRedirectable(.., [CallerFilePath], [CallerLineNumber])` that registers call site -> creation site | **creation site** | **creation site** | yes | as b | the handler only gets (asset id, line, column): a **different** entry logged from the same line is redirected too (h.sameline.other); requests for `./`-prefixed paths never reach it; the callback signature changed from `int` to `EntityId` (**cited** `Editor/Mono/Callbacks.cs:100-106` vs `:102-108`) |
| i | custom `ILogHandler` on `Debug.unityLogger` (forwarding to Unity's), user calls `Debug.LogError` | call site, with or without `[HideInCallstack]` on the handler | same | yes | handler frame shown (with location unless hidden) | no structured-data channel: `ILogHandler.LogFormat(LogType, Object, string, object[])` / `LogException(Exception, Object)`, `logMessageReceived(condition, stackTrace, type)` carries no file, line or context |
| k1 | internal `Debug.LogCompilerMessage(msg, file, line, col, forEditor, isError, id, instanceId/EntityId)` by reflection | **creation site**, exactly the file/line given, column 1 | **creation site** | yes | message only, no trace | internal (**cited** `Runtime/Export/Debug/Debug.bindings.cs:186` / `:203`); the entry is `ScriptCompileError|StickyError|DontExtractStacktrace`: it **survives `LogEntries.Clear()`** and keeps counting as an error |
| k2 | internal `LogEntries.AddMessageWithDoubleClickCallback` + internal event `ConsoleWindow.entryWithManagedCallbackDoubleClicked` | the library's own callback runs (can open anything) | same | yes | message only | internal (**cited** `Editor/Mono/LogEntries.bindings.cs:147` / `:153`, `ConsoleWindow.cs:1278-1289` / `:1497-1541`; the Visual Scripting hook) |
| r | **recipe** `src/recipe/ConsoleFriendlyErrors.cs`: b + `<a href>` to the creation site in the message | **call site**; link click -> **creation site** | **call site**; link click -> **creation site** | yes | message with a link to the creation site; hidden frames as in b | goal (1) for the creation site is met by a click on the link, not by the double-click |

## Findings, Editor
1. **measured** The double-click target is the entry's stored `file`/`line` (table columns): the first frame of the
   trace that still has a location. **cited** Both versions keep a `[HideInCallstack]` frame in the text but drop its
   location, exactly as for `UnityEngine.Debug`, `Logger`, `DebugLogHandler` and `Assert` frames
   (`Runtime/Export/Scripting/StackTrace.cs:151-161` at 6000.0.85f2;
   `External/ScriptingCore/Unity.Scripting/Diagnostics/StackTrace.cs:205-207, 232-240` at 7000.0.0a23).
   `[StackTraceHidden]`, `[DebuggerHidden]` and `[DebuggerStepThrough]` are not consulted (only
   `HideInCallstackAttribute` is looked up, same lines and `:242-265`). **inference** the native side takes the
   first located frame; not visible in C#.
2. **measured** Where the open request goes depends on the path stored in the entry, which comes from the PDB, i.e.
   from where the library lives: `Assets/...` and `Packages/<name>/...` (a `file:` package, and an embedded package on
   7000.0) reach `[OnOpenAsset]`; `./Library/PackageCache/...` (any registry/git/tarball package, both versions) and
   `./Packages/...` (embedded on 6000.0) go to `CodeEditor.OpenProject("<project>/./...")` without `[OnOpenAsset]`.
   So an `[OnOpenAsset]` redirect cannot see a double-click on a frame of a library installed from a registry.
3. **measured** `LogOption.NoStacktrace` makes the entry point at Unity's native `Debug.bindings.h` (line 40 / 35),
   whatever the message contains.
4. **measured** On 7000.0.0a23 "Strip logging callstack" fails for hidden methods with parameters:
   `LogEntries.GetCallstackFormattedSignatureInternal` returns `ProbeLib.File.Log.Hidden(System.String, UnityEngine.Object)`
   while the CoreCLR trace line is `ProbeLib.File.Log.Hidden(String, Object)`; `StripCallstack` removes a line only if
   it contains the former (**cited** `Editor/Mono/ConsoleWindow.cs:1219-1221` at 7000.0.0a23). 6000.0.85f2 returns
   `ProbeLib.File.Log:Hidden (string,UnityEngine.Object)`, which matches its Mono-format line. **inference** A hidden
   method without parameters would match on 7000.0 too (not measured).
5. **measured** On 6000.0.85f2, `Debug.LogFormat(LogType, LogOption, Object, string, params object[])` stores a frame
   two below the caller, also with `LogOption.None` and also when called from user code; 7000.0.0a23 stores the
   correct frame. **cited** The managed code of that overload is the same in both
   (`Runtime/Export/Debug/Debug.bindings.cs:145-151` / `:161-167`: `DebugLogHandler.LogFormat` -> `Internal_Log`,
   one frame fewer than `Debug.LogError` -> `Logger.Log` -> `DebugLogHandler.LogFormat`). **inference** the native
   side of 6000.0 skips a fixed number of frames; cause not confirmed.
6. **measured** `[OnOpenAsset]` receives only `(instanceID|EntityId, line, column)`: it cannot tell a Console
   double-click from a Project-window open or a link click, nor which entry was clicked. A redirect keyed by
   (file, line) also redirects a different entry logged from the same line (h.sameline.other). A handler that returns
   `true` for the wrong request would break "Open" for that script, which is why the probe's handler only acts on
   registered (file, line) pairs.
7. **measured** `LogEntries.Clear()` does not remove a `LogCompilerMessage` entry (1 row left, `GetCountsByType`
   errors = 1); `EditorUtility.scriptCompilationFailed` stays `False`.
8. **measured** `Debug.Log*` with a `context` stores that object's id (`instanceID` -1348 on 6000.0, `entityId`
   `20781:256` on 7000.0 in the last run; `0` / `0:0` for `null`). Every mechanism keeps the context.
9. **measured** Messages: everything before the first stack line is the message (`callstackTextStartUTF16`), so a
   synthetic frame line in a message stays plain text in both versions; in an exception's `StackTrace` it is linked.
   7000.0.0a23 additionally parses the CoreCLR form `... in <path>:line N` (**cited** `ConsoleWindow.cs:1062-1100`
   `TryAppendDotNetHyperlink`), 6000.0.85f2 only `(at <path>:N)`.
10. **cited** `LogOption` has only `None` and `NoStacktrace` in both versions (`Runtime/Export/BaseClass.cs:281-286` /
    `:284-289`); there is no new public logging API in Unity 6/7 that carries a file/line, a context-independent
    location or structured data: the public surface is `Debug.Log*`, `ILogger`/`ILogHandler`,
    `Application.logMessageReceived(Threaded)` (`(string condition, string stackTrace, LogType type)`). The internal
    `Debug.LogError/LogWarning/LogInfo(string message, string fileName, int lineNumber, int columnNumber)` exist in
    both (**measured** by reflection, header of `results/editor-u*-batch-detail.compact.txt`; not exercised).
    `com.unity.logging` exists on the registry (latest 1.3.10, 2025-04-15, `unity >= 2022.3`,
    `results/registry-com.unity.logging.txt`); not evaluated here.

## Players
Build config for every player (**measured**, `results/build-*.json`, `results/compiler-options-u*.txt`): macOS arm64,
scene with no content, managed stripping Minimal, IL2CPP C++ configuration Release, IL2CPP code generation
OptimizeSpeed, IL2CPP stack-trace information `MethodOnly` (the default), default `StackTraceLogType` ScriptOnly for
Log/Error/Exception. C# is compiled `/optimize+` for 6000.0 release players and `/optimize-` with `DEBUG` for
6000.0 development players; 7000.0 builds were run with `-releaseCodeOptimization` (`Optimize=True`).
"rel" = `BuildOptions.None`, "dev" = `BuildOptions.Development`. Runtime strings as reported by
`RuntimeInformation.FrameworkDescription`: 6000.0.85f2 IL2CPP `Mono Unity IL2CPP`, 7000.0.0a23 CoreCLR
`.NET 10.0.10-dev`, 7000.0.0a23 IL2CPP also `.NET 10.0.10-dev`.

What Player.log receives with the default settings (**measured**, `results/player-<tag>-entries.txt` = Player.log
excerpt, `results/player-<tag>-run1.tsv` = `logMessageReceived` arguments; all three runs agree):

| Mechanism | 6000.0.85f2 IL2CPP rel / dev | 7000.0.0a23 CoreCLR rel | 7000.0.0a23 CoreCLR dev | 7000.0.0a23 IL2CPP rel / dev |
|---|---|---|---|---|
| a `Debug.LogError` in library | message + method names without file/line (`UnityEngine.DebugLogHandler:Internal_Log(...)`, then the probe's lambda): the `Debug.LogError`, library **and** user frames are missing (**inference**: inlined by the C++ compiler; the C# of the dev player is `/optimize-`, its C++ is Release) | message only, **no trace** | message + every managed frame, no file/line (no PDBs ship) | same as 6000.0 IL2CPP (rel and dev) |
| b `[HideInCallstack]` | same as a: nothing left to hide | message only | same as a: the hidden library frames **are printed** | same as 6000.0 |
| c `[StackTraceHidden]`, `[DebuggerHidden]`, `[DebuggerStepThrough]` | same as a | message only | library frame printed (not honoured) | same as 6000.0 |
| c `AggressiveInlining` | the user method `C_Inlined` appears, the library method does not | message only | library frame printed | same as 6000.0 |
| d `NoStacktrace` + synthetic line | message + the synthetic line, nothing else | same | same | same |
| e `<a href>` | the tag is printed verbatim | same | same | same |
| f `LogException` synthetic | `SyntheticTraceException: msg`, the synthetic line, then real frames (method names) | same, real frames include `DebugLogHandler.Internal_LogException_Injected` ... `Debug.LogException` | same as rel | same as 6000.0 IL2CPP |
| s `LogIfFailed` (message with `[CallerFilePath]`) | message with the **absolute build-machine path** of the creation site | same | same | same |
| r recipe | `Save.Corrupt (created in LoadR at SaveGame.cs:70)` + trace as a | message only | + trace as b | same as 6000.0 IL2CPP |
| any, `StackTraceLogType.None` | message only (exceptions: `Type: message` only) | same | same | same |

Surprise, **measured** and re-run (3 runs each): a 7000.0.0a23 CoreCLR *release* player writes no stack trace for
`Debug.LogError` although `Application.GetStackTraceLogType(LogType.Error)` returns `ScriptOnly`; the development
player writes one. Cause not determined (stack extraction is native).
Also **measured**: the CoreCLR development player's Player.log prints Unity's internal frames above `Debug.LogError`
(`DebugLogHandler.Internal_Log_Injected`, `Internal_Log`, `LogFormat`, `Logger.Log`), while
`logMessageReceived` gets the trace starting at `Debug.LogError`. The Player.log excerpts of release and development
IL2CPP players are byte-identical, and 6000.0 vs 7000.0 IL2CPP differ only in the project path (`diff`).

## Cost
**Player time cost (g capture variants and one log call per mechanism): not measured.** The player timings of this
experiment were taken on 2026-12-08 while about 15 agents ran Unity on the same machine (load average above 200);
they are invalid, the tables were removed, and the timing sections of `results/player-*-run*.tsv` carry an "INVALID
TIMING" line. No re-run is planned in this task. To measure later on a quiet machine (one Unity job at a time):
```
./setup.sh 6000.0.85f2 u6 && ./build-players.sh 6000.0.85f2 u6 il2cpp build
./setup.sh 7000.0.0a23 u7 && ./build-players.sh 7000.0.0a23 u7 coreclr build && ./build-players.sh 7000.0.0a23 u7 il2cpp build
./time-players.sh          # runs the built players only; refuses (exit 3) if the 1-minute load average > 8
                           # or a Unity Editor runs; records uptime before/after every run in results/timing-<date>/
```
`uptime` when this section was written (2026-12-09 00:16, nothing measured): `load averages: 27.23 46.69 107.49`.

Kept from the same runs, labelled: **allocation per call in bytes** (timings from these runs: invalid, taken under
load average > 200; byte counts do not depend on machine load, so they are kept). Minimum over 3 runs, raw
`results/player-*-run*.tsv`. IL2CPP = `GC.GetTotalMemory` growth with the GC disabled (approximate, rounding to
allocator blocks); CoreCLR = `GC.GetAllocatedBytesForCurrentThread`.

| setting | case | u6-il2cpp-rel | u6-il2cpp-dev | u7-coreclr-rel | u7-coreclr-dev | u7-il2cpp-rel | u7-il2cpp-dev |
|---|---|---|---|---|---|---|---|
| capture | g1 `Error.New` + `[Caller*]` | 64 | 63 | 56 | 56 | 64 | 64 |
| capture | g2 `new StackTrace(1, true)`, first frame | 790 | 786 | 9132 | 9132 | 707 | 707 |
| capture | g3 `new StackTrace(1, true).ToString()` | 8253 | 8249 | 13213 | 13213 | 3797 | 3793 |
| capture | g4 throw + catch at creation | 9423 | 9413 | 2216 | 2216 | 5366 | 5366 |
| capture | g5 `StackTraceUtility.ExtractStackTrace()` | 3586 | 3578 | 10969 | 10969 | 3738 | 3742 |
| default | a `Debug.LogError(msg, ctx)` via library | 4895 | 4895 | 160 | 12648 | 4874 | 4915 |
| default | b `[HideInCallstack]` library method | 4936 | 4895 | 160 | 12664 | 4874 | 4915 |
| default | d `LogOption.NoStacktrace` + synthetic frame | 553 | 553 | 560 | 560 | 512 | 512 |
| default | f `LogException(synthetic trace)` | 5345 | 5304 | 15536 | 15536 | 5714 | 5734 |
| default | s `LogIfFailed(error, ctx)` | 6287 | 6246 | 1296 | 13832 | 6226 | 6267 |
| StackTraceLogType.None | a | 164 | 184 | 160 | 160 | 82 | 102 |
| StackTraceLogType.None | b | 164 | 184 | 160 | 160 | 82 | 102 |
| StackTraceLogType.None | d | 553 | 553 | 560 | 560 | 512 | 512 |
| StackTraceLogType.None | f | 4751 | 4710 | 14936 | 14936 | 5140 | 5161 |
| StackTraceLogType.None | s | 1475 | 1495 | 1296 | 1296 | 1454 | 1434 |
| logEnabled=false | a | 0 | 0 | 0 | 0 | 0 | 0 |
| logEnabled=false | b | 0 | 0 | 0 | 0 | 0 | 0 |
| logEnabled=false | d | 184 | 184 | 208 | 208 | 164 | 164 |
| logEnabled=false | f | 184 | 164 | 128 | 128 | 164 | 164 |
| logEnabled=false | s | 512 | 553 | 480 | 480 | 532 | 512 |

Reading (**measured**, allocation only; time cost not measured): the stack trace is most of what a logged error
*allocates* where one is collected (IL2CPP ~4.9 KB vs 82-184 B with `StackTraceLogType.None`; CoreCLR development 12.6 KB vs 160 B; the
CoreCLR release player collects none: 160 B). `[HideInCallstack]` changes nothing. `[Caller*]` capture allocates only
the error object (56-64 B, because the probe's `ProbeError` is a `sealed class`; the `[Caller*]` values are constants
written into the call site, so a struct error would allocate nothing for them, **inference**, not measured) and is the only variant that records the creation *line* in a player: g2's first frame has
no file or line in every player (`g2.firstFrame (null):0` in the run files) and g4's trace has no line numbers.
`LogIfFailed` still allocates 480-553 B per call with logging disabled: the message is built before
`Debug.LogError` checks `logEnabled`.

Editor (**order of magnitude only, taken under load**; `results/editor-u*-batch-capture-cost.tsv`,
`results/editor-u*-capture-cost-run2.tsv`, two runs each, 2026-12-08, machine loaded by about 14 other Unity jobs;
uptime was not recorded): g1 `[Caller*]` tens of ns; g2 `new StackTrace(1, true)` and g5
`StackTraceUtility.ExtractStackTrace()` tens to hundreds of µs; g3 `.ToString()` hundreds of µs; g4 throw/catch
tens of µs; on both versions. Allocation (CoreCLR Editor, exact): g1 56 B (the `ProbeError` object), g2 14,112 B, g3 22,802 B, g4 3,304 B,
g5 22,802 B.

## `[CallerFilePath]` strings, `-pathmap`, `/deterministic`, what ships in players
- **measured** (`results/editor-u*-batch-detail.compact.txt` header, `results/player-*-run1.tsv`): the value is decided when
  the *caller* is compiled and is the same in Editor and players: absolute path for `Assets/` code and `file:`
  packages; `./Library/PackageCache/<name>@<hash>/...` for package-cache packages (both versions);
  `./Packages/<name>/...` for embedded packages on 6000.0.85f2 but absolute on 7000.0.0a23; `Assets/...` with a
  per-asmdef `csc.rsp` containing `-pathmap:<project>/Assets/=Assets/` (honoured by both: Bee `.rsp` on 6000.0,
  `Library/MSBuild/ResponseFiles/*.rsp` on 7000.0, `results/compiler-options-u*.txt`).
- **measured** Unity passes `/deterministic` (6000.0 `.rsp`) / `Deterministic=True` (7000.0 props) but no `-pathmap`
  of its own (`results/compiler-options-u*.txt`: no `PathMap` anywhere under `Library/MSBuild`). Deterministic builds
  therefore still embed the build machine's absolute path.
- **measured** (`results/build-strings-<tag>.txt`) IL2CPP players carry the `[CallerFilePath]` literals in
  `Data/il2cpp_data/Metadata/global-metadata.dat`: the absolute paths of `SaveGame.cs`, `Bench.cs`,
  `ProbeLibAssets/ProbeLib.cs` and the `file:` package, plus `./Library/PackageCache/...`, `./Packages/...` and the
  mapped `Assets/ProbeLibMapped/ProbeLib.cs`. The 6000.0 development player's `GameAssembly.dylib` additionally
  contains 420 references to `<REPO>/.../Library/Bee/artifacts/...o` (object-file paths of the debug map).
  7000.0.0a23 IL2CPP players (rel and dev): the same set, with the embedded package's path absolute instead of
  `./Packages/...`; the development player's `GameAssembly.dylib` contains 518 build-path references
  (`Library/Bee/artifacts/...o`, `il2cpp.a`).
  7000.0.0a23 CoreCLR players (rel and dev): the literals sit UTF-16 in each managed DLL's user-string heap: absolute
  paths in `Assembly-CSharp.dll`, `ProbeLib.Assets.dll`, `ProbeLib.Embedded.dll`, `ProbeLib.File.dll`;
  `./Library/PackageCache/...` in `ProbeLib.Cache.dll`; `Assets/ProbeLibMapped/ProbeLib.cs` in `ProbeLib.Mapped.dll`.
  In addition every DLL compiled from the project, `ProbeLib.Mapped.dll` included, records its absolute PDB path
  (`<REPO>/.../Library/MSBuild/obj/<hash>/StandaloneOSX+Release/<name>.pdb`): `-pathmap` for `Assets/` does not cover
  it. Only the package-cache assembly records a relative one (`./Library/MSBuild/obj/<hash>/.../ProbeLib.Cache.pdb`,
  checked with `strings`). The development player also carries absolute PDB paths in 77 stripped engine/BCL DLLs
  (`Library/Bee/artifacts/MacStandalonePlayerBuildProgram/ManagedStripped/arm64/*.pdb`). No `.pdb` file ships in either
  CoreCLR player (`find` over the bundles), which is why their traces have no file or line.
- **inference** A library cannot strip its users' build paths from their binaries: only the user's own `csc.rsp`
  (`-pathmap`) can. A library can avoid *printing* them (the recipe prints the file name in players).

## Unity 7 specifics (j)
- **cited** `LogEntry.instanceID` (int) became `LogEntry.entityId` (`EntityId`) (`Editor/Mono/LogEntries.bindings.cs:77`
  at 6000.0.85f2, `:79` at 7000.0.0a23); `[OnOpenAsset]` methods take `EntityId` instead of `int`
  (`Editor/Mono/Callbacks.cs:100-106` / `:102-108`), so an `[OnOpenAsset]` hack needs two signatures behind
  `#if UNITY_7000_0_OR_NEWER` (done in `src/lib/ProbeLibEditor.cs`, compiled on both).
- **cited/measured** 7000.0.0a23 formats managed traces in CoreCLR form by default
  (`External/ScriptingCore/Unity.Scripting/Diagnostics/StackTrace.cs:36`, `DefaultFormat = StackTraceFormat.CoreCLR`):
  `Type.Method(String, Object) in Assets/..:line N`; the Console links that form (finding 9) and stores the same
  file/line for the double-click as 6000.0 (all rows identical except d' and the strip flag).
- **measured** Short type names in 7000.0 traces (`String`, `Object`) break "Strip logging callstack" (finding 4).
- **measured** `[StackTraceHidden]` is the BCL attribute on 7000.0 (the 6000.0 build needs an `internal` polyfill,
  `src/lib/ProbeLib.cs`); neither Unity's Console nor Unity's player trace formatter honours it.

## Not verified / failures
- Not verified: GUI rendering and hit-testing of `<a href>` and of linked synthetic frames in the detail pane (the
  click was simulated at the handler: `EditorGUI_OpenFileOnHyperLinkClicked`); a real code editor opening the file;
  the GUI Editor in general (all Editor rows are batch mode).
- Not measured: `[HideInCallstack]` methods without parameters on 7000.0 strip; generic hidden methods; Windows;
  Mono players (not built; 6000.0 Mono backend players were outside the requested matrix).
- Failures on the way (fixed, then re-run): a project with Unity's default package set failed to build on 6000.0
  (`Error building Player: Building global game managers failed`, cause not found in the log); a 7000.0 build failed
  with `ENOSPC: no space left on device` while resolving packages (disk shared with other agents). Both were rebuilt in
  projects with a lean manifest (`manifest.expected.json` written by `setup.sh`, restored by `build-players.sh`).
- Timings: all invalid (load average > 200); player timings must be re-taken with `time-players.sh` on a quiet
  machine, Editor timings are order of magnitude only.
- The session was killed by the disk filling up after all builds and runs had finished; nothing was lost.

## Files
- `src/lib/ProbeLib.cs` library under test (five copies), `src/lib/ProbeLibEditor.cs` `[OnOpenAsset]` redirect (h);
  `src/game/SaveGame.cs` user code; `src/editor/ConsoleProbe.cs` Editor probe; `src/editor/BuildScript.cs` player
  builds; `src/player/PlayerProbe.cs`, `src/player/Bench.cs` player probe and timing; `src/recipe/ConsoleFriendlyErrors.cs`
  recipe.
- `setup.sh`, `run-editor-probe.sh`, `build-players.sh`, `time-players.sh` (quiet-machine timing of built players),
  `inspect-builds.sh`, `compiler-options.sh`, `strings16.py`, `summarize-players.py`, `compact-detail.py`.
- `results/`: raw outputs listed in each section (each at most 200 kB); this repository's path is replaced by `<REPO>`
  and Unity's build-machine source root (`/Users/bokken/build/output/unity/unity`) by `<UNITY_SRC>`.
- Git-ignored, still on disk (2026-12-09): `work/` 11 MB and `work-u7/` 14 MB: full Editor detail files, Editor/build
  logs, one Player.log per player (run 1), UnityCsReference copies (`work/ref/`, 2.8 MB). The generated Unity
  projects, package sources and all built players were deleted; `time-players.sh` needs them rebuilt first ("Cost").

## Licences
No third-party code or binaries are included or restored. UnityCsReference (Unity Companion License / reference-only
licence) was read at the tags above and only cited by file and line; copies stay in the git-ignored `work/ref/`.
The probes compile against the Unity Editor installations only (no NuGet or registry packages besides Unity's own
`com.unity.*` modules of the lean manifest).
