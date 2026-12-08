# NOPE 2.0 research A: Unity pain points and platform facts

Part of #121 (epic #40). Branch `research/2.0-pain-points`. Written 2026-12-08 to 2026-12-09.

This report answers three questions for the 2.0 synthesis:

- **A1.** Which failure-handling problems hurt Unity developers, how often and how badly, and what they do about them.
- **A2.** What the platforms actually do, measured on Unity 6000.0.85f2 and 7000.0.0a23 players and Editors.
- **A3.** Which of those problems a Result/Maybe library should own, and which ones need core types designed for Unity, as
  opposed to a UPM bridge on top of CSharpFunctionalExtensions (CFE). This is the "moat" question of #121.

Every statement carries one of three labels: **measured** (an experiment in
[`experiments/`](experiments/) with its command, environment and raw output), **cited** (a URL with its access date, or a
repository path and line), or **inference** (reasoning from the other two). Web cases are cited by id (`EN1-01`, `JP-07`, …).
Each id resolves to a row of [`research-a/evidence.jsonl`](research-a/evidence.jsonl) with the URL, the verbatim excerpt
and the access date, and [`research-a/evidence.md`](research-a/evidence.md) lists all 282 cases by cluster.

## Summary

1. **The biggest pains are async and lifetime failures, not synchronous error values.** Of 282 cases (176 English, 55
   Japanese, 33 Chinese, 18 Korean), the top clusters are exceptions that vanish in async code (P04, 27 pages), destroyed
   objects passing C# null checks (P01, 26), build-only stripping and AOT crashes (P11, 23, 17 of them crashes), async
   work outliving its owner (P02, 22), and, tied at 19, asset/scene loading without a failure value (P06) and exceptions
   on IL2CPP and WebGL (P12). P02–P04 together are 62 pages in all four languages. P11 and P02 differ by one page.
   Optional values in the Inspector (P15) has 6 pages, among the smallest clusters.
2. **The moat is narrower than the first version of this report said** (A3.2, corrected after the cross-verification).
   A UPM bridge on CFE can ship analyzers, Unity API adapters, lifetime helpers, a Console-friendly logger, and also an
   Inspector-serializable optional: CFE 3.7.0's own `Maybe<T>` is never serialized (`private readonly` fields), but a
   thin wrapper with implicit conversions to and from it round-trips (cited: measured by the cross-verification in the
   6000.0.85f2 Editor). One core-type difference remains, for `Maybe` only: a `Maybe` that treats destroyed objects as
   None on the default path (CFE tests reference null), at the price of a value that turns from Some to None a frame
   later. Cancellation as an outcome is a core-type difference only if `Result` gets a third state; a structured
   default error is an ergonomic default, not something a bridge cannot offer. Splitting ownership (CFE's `Result`
   plus a Unity-native `Maybe` and Unity packages) is an option the synthesis has to weigh.
3. **Fake null is uniform across runtimes and detectable without `UnityEngine`** (A2.2, 14 targets). A dead object is a
   non-null reference; only `==`, `if (x)` and `x.Equals(null)` see it. `x is null || x.Equals(null)` detects every dead
   and fake object on every target, so an engine-free core can own Unity null, but must check at use time and, for an
   interface or `object` `T`, check the runtime type before calling `Equals(null)`. The Editor
   alone creates fake nulls for unassigned built-in fields and `GetComponent<built-in>` misses; development players throw
   `NullReferenceException` like release players.
4. **An Inspector-authorable optional must be a non-`readonly` struct with non-`readonly` serialized fields** (private
   `[SerializeField]` fields keep the C# API immutable; public fields and `[field: SerializeField]` also serialize) (A2.3). That
   layout round-trips on 6000.0, 6000.3 and 7000.0 and in IL2CPP players (High stripping on 6000.0) without `link.xml`; one
   open-generic drawer draws every `Maybe<T>`; `readonly`, `init` and positional records are dropped silently. An
   engine-free assembly can only do this as source with `#if UNITY_5_3_OR_NEWER [SerializeField]` or with public fields.
5. **Lifetime tokens have traps a library can absorb** (A2.4): without a token every `Awaitable`/UniTask/`Task` await
   resumes on a destroyed object; `destroyCancellationToken` read first in `OnDestroy`, or on a never-active object, is
   never cancelled; `Awaitable.FromAsyncOperation` ignores a token cancelled after the call (a token cancelled
   before it makes the call throw); a throwing fire-and-forget `async Awaitable`
   reports nothing; new Unity 7 projects disable domain reload, so `Task` loops run into the next play session.
6. **Throwing is three orders of magnitude slower than returning a failure on every player** (A2.1, timed on a quiet
   machine). A throw caught one frame up costs 1.3 µs (Mono) to 9.6 µs (IL2CPP 6000.0) and 300–2,400 B; a returned
   failure costs 1–4 ns and 0 B. UniTask throws a new OCE at every await level (1.3–9.6 µs each) against 8–28 ns per
   level as a value. Unity 7's IL2CPP throws 2.7–3.8 times faster than Unity 6's and is still about 2,800x slower than a
   value; IL2CPP also walks the whole native stack, including frames below the catch.
7. **WebGL's default exception level does not catch null dereferences** on any version, and 7000.0 deprecates `None`
   (cited, A2.1). A `Result.Try` that promises to turn bugs into values does not hold on the Web.
8. **A library can make the Console double-click land on the user's call site** with `[HideInCallstack]` on every
   library frame, on 6000.0 and 7000.0, contradicting the community belief (A2.6); the creation site is reachable only as
   a link in the message. In players, IL2CPP traces have no lines and CoreCLR release players print no trace for
   `Debug.LogError`, so a `[CallerFilePath]`/`[CallerLineNumber]` site stored in the error value is the only location that
   survives.
9. **Unity 6 sets the floor** (A2.5): users' code is C# 9; analyzers must target Roslyn 4.3.1 or older (3.8.0 and 4.3.1
   load; 4.4.0 and newer are dropped with only `CS9057`); an analyzer next to the runtime asmdef reaches `Assembly-CSharp`; generic attributes crash the
   6000.0 IL2CPP build; interceptors and `[OverloadResolutionPriority]` are ignored on 6000.0. On 7000.0.0a23 the
   OpenUPM route for CFE works, but project-level NuGet DLLs are not loaded by the Editor.
10. **Not measured:** WebGL and mobile players, the time cost of fake-null checks and of logging in players, analyzer
    compile cost, and a few players whose builds failed (see "Not verified, open items").

## Contents

1. [Summary](#summary)
2. [Method](#method)
3. [A1. Pain points](#a1-pain-points)
4. [A2. Platform facts](#a2-platform-facts)
5. [A3. Implications for NOPE 2.0](#a3-implications-for-nope-20)
6. [What contradicts earlier beliefs](#what-contradicts-earlier-beliefs)
7. [Not verified, open items](#not-verified-open-items)
8. [Files](#files)

## Method

### A1: web evidence

- **Search.** Eight research agents searched in parallel on 2026-12-08, each with a fixed scope: Unity Discussions (two
  agents, `EN1`, `EN4`), Stack Overflow, Reddit and GameDev Stack Exchange (`EN2`), GitHub issues of the libraries Unity
  developers use for async and error handling (`GH`: UniTask, R3, UniRx, MessagePipe, VContainer, Firebase, Mirror,
  CFE, language-ext, ErrorOr, FluentResults and others), Japanese sources (`JP`: Qiita, Zenn, company engineering blogs,
  teratail, Speaker Deck), Korean sources (`KR`: velog, Tistory, Naver, GitHub), Chinese sources (`CN`: cnblogs, Juejin,
  CSDN, Zhihu, GitHub issues of YooAsset, HybridCLR, ET), and talks, official documents and style guides (`TALK`). The
  search notes of every agent are in [`research-a/search-notes/`](research-a/search-notes/).
- **Admission rule.** A case is one page that the agent opened (`verified: fetched`) or read through the site's API
  (`verified: api`: Discourse JSON, Stack Exchange API, GitHub API, Qiita API, the Reddit archive), with a concrete
  problem, a verbatim excerpt, the workaround people used and what that workaround costs. Search-result snippets were not
  admitted. Non-English excerpts are kept in the original language with an English translation (`excerpt_en`).
- **Result.** 282 cases: 176 English, 55 Japanese, 33 Chinese, 18 Korean, posted between 2012 and 2026-12. A spot check
  re-opened 7 random cases and found the excerpts verbatim.
- **Cross-verification.** An independent review of this report ([review 6247437163 on PR #132](https://github.com/kwan3854/Unity-NOPE/pull/132#pullrequestreview-6247437163),
  2026-12-09) opened 44 cited pages: all exist and every excerpt matched; 12 more (Unity Discussions, Reddit) refused
  automated access. It found two exact URL duplicates (TALK-05 = EN4-12, TALK-11 = EN4-11; removed, so 284 became
  282; TALK-01 and TALK-02 are two sections of one README and stay two cases, 281 pages), five misclassified cases and
  a cluster merge that doubled P15. All are corrected in this version.
- **Clustering.** Every case was assigned to one or two of 21 clusters (`P01` … `P22`; P09, scene loading, was merged
  into P06 while clustering) by the lead from the case's `pain` field; the map is the `clusters` field of
  `evidence.jsonl`. Corrections after the cross-verification: P16 (required references) is separate from P15 (optional
  values) again; JP-34 (a sentinel return value, no Inspector involved) moved from P15 to P19; GH-47 and GH-46 (library
  and build-tool `catch` blocks that hide failures, synchronous code) moved from P04 and P06 to P21; JP-43 (an exception
  in `Awake` does not reach the caller of `AddComponent`, synchronous) moved from P04 to P14; GH-48 and EN1-30
  (synchronous teardown and scene-change problems, neither async work nor a load failure) left P02 and P06 and are in
  no cluster. The review named GH-48 for P02 and both for P06; removing EN1-30 from P02 is this report's own
  application of the same rule. CN-10 stays in P04 and P14 but is no longer quoted for P04, because its main subject
  is missing stack traces.
- **Frequency signal.** For each cluster: the number of **distinct pages** (independent sources) and the number of
  **languages** in which it appears. Engagement on the page (views, likes, votes, comments) is recorded per case in
  `signal` but not summed, because sites count differently. **Inference:** distinct pages measure how often a problem is
  written about, not how many developers hit it; the agents searched for failure-handling topics, so the counts compare
  clusters with each other but say nothing about failure handling against other Unity problems. Distinct pages are
  not distinct authors: P03 repeats two authors (toRisouP, neuecc), P05, P12, P19 and P22 one or two each, and P06
  holds five YooAsset issues, P04 five UniTask issues, P22 five CFE issues (cited, `evidence.jsonl` `author` and `url`).
- **Severity** is one label per case: `crash` (the process or the build stops), `bug` (wrong behaviour that ships),
  `boilerplate` (correct code costs repeated manual work), `perf`, or `confusion` (time lost understanding the platform).
  **Who suffers** is `solo`, `mid` (a team), `large` (a studio with many teams or a big live game), `any` (the case states
  it affects everyone) or `unknown`.

### A2: experiments

Seven experiments, each in its own directory with a README (question, method, environment, how to reproduce, results,
failures) and raw outputs in `results/`:

| Experiment | Question (A2 item) | Directory |
|---|---|---|
| Exception cost | (1) throw/catch against a failure value; OCE through 2–5 UniTask awaits; `SuppressCancellationThrow` | [`experiments/exception-cost/`](experiments/exception-cost/) |
| Fake null | (2) `==`, `is null`, `?.`, `??`, patterns on destroyed objects and missing components, Editor and players | [`experiments/fake-null/`](experiments/fake-null/) |
| Serialization | (3) which optional layouts Unity serializes; open-generic `PropertyDrawer` | [`experiments/serialization/`](experiments/serialization/) |
| Lifetimes | (4) destroy, scene, play-mode and application tokens; pending awaits | [`experiments/lifetimes/`](experiments/lifetimes/) |
| C# language | (5) language version and features per Editor and player | [`experiments/csharp-language/`](experiments/csharp-language/) |
| Tooling and packages | (5) analyzers, source generators, NuGet, play-mode reload defaults | [`experiments/tooling-and-packages/`](experiments/tooling-and-packages/) |
| Console integration | (6) where a Console double-click lands, context objects, traces in players | [`experiments/console-integration/`](experiments/console-integration/) |

Common environment (**measured**, each README repeats it): Apple M4 Max, 16 cores, 64 GB, macOS 26.4.1 arm64; Unity
6000.0.85f2 (Mono 6.13.0 Editor), 6000.3.30f1 where cheap, 7000.0.0a23 (CoreCLR Editor, .NET 10.0.10-dev). Players are
macOS arm64, non-development unless a row says otherwise, managed stripping Minimal unless stated, IL2CPP C++
configuration Release; Unity 7 batch builds pass `-releaseCodeOptimization` (without it a batch build is a debug-code
build). No WebGL module was installed, so WebGL is covered from the manual and the scripting reference of each version
([`research-a/webgl-exceptions-docs.md`](research-a/webgl-exceptions-docs.md)).

**Timing validity.** On 2026-12-08 about 15 agents ran Unity at the same time, the 1-minute load average went above 200
and the disk filled up. Every timing taken in that period is deleted or marked invalid in its README. Only the
exception-cost timings were rerun (2026-12-09, one player process at a time on an otherwise quiet machine, `uptime`
recorded around every process and repeated next to the table in A2.1); the other costs are reported as not measured.
Behaviour (which value, which exception, which frame) does not depend on load, and those results stand.

## A1. Pain points

### Ranked table

Ranked by distinct pages; clusters with the same count share a rank. "Severity" and "Who" count every case of the
cluster (`unknown` included). P22 is not a Unity pain but a reason why existing libraries are not adopted; it is listed
last and ranked separately. Counts are after the corrections of the cross-verification (see Method); before them P04
had 29 pages, P02 24, P06 22 and P15 14 (with P16 merged in). P11 (23) and P02 (22) differ by one page, so their order
is not robust.

| # | Pain (cluster) | Pages | Languages | Years | Severity | Who | Workarounds seen, and their cost |
|---|---|---|---|---|---|---|---|
| 1 | **P04** Exceptions in async code vanish: `async void`, `Forget()`, unawaited tasks, `ContinueWith`, entry points with no caller | 27 | en ja ko zh | 2017–2026 | bug 14, confusion 8, boilerplate 4, crash 1 | solo 10, any 8, mid 5, unknown 3, large 1 | Global `UniTaskScheduler.UnobservedTaskException` / `TaskScheduler.UnobservedTaskException` / `AppDomain` hooks that only log; `Forget()` on every call; try/catch around every Unity entry point (CN-10); `-warnaserror` in every asmdef so unawaited calls fail (CN-16); `ContinueWithOnMainThread` and re-log extensions on every SDK call (EN2-25). Cost: discipline on every call; the report arrives at GC time or never (GH-04), and the compiler warning does not fire through interfaces (GH-03) |
| 2 | **P01** Destroyed Unity objects pass C# null checks (`?.`, `??`, `is null`, interfaces, generics); Editor and players disagree | 26 | en ja ko zh | 2012–2026 | bug 16, confusion 5, perf 3, boilerplate 2 | any 10, mid 7, solo 6, unknown 2, large 1 | Team rules that ban `?.`/`??`/`is null` on `UnityEngine.Object` (CN-01, CN-23) backed by Rider/UNT0008 warnings (JP-12, TALK-15); a `ToNullable()` call after every lookup, enforced in review (EN1-01); `IsNullOrDestroyed` helpers for interfaces (EN1-05, JP-13); `TryGetComponent`. Cost: two null idioms per type family, review rules, and general .NET Option types that report a destroyed object as present (EN2-29) |
| 3 | **P11** Build-only failures from stripping and AOT (reflection serializers, DI, generic value types) with misleading or no diagnostics | 23 | en ja ko zh | 2017–2026 | crash 17, bug 6 | mid 10, solo 5, any 3, unknown 3, large 2 | Hand-written or generated `link.xml`, dummy references, `AotHelper.Ensure…` calls, `[Preserve]`, stripping back to Minimal, scripting backend back to Mono (JP-23). Cost: failures found on device, per-type maintenance, and `link.xml` entries that silently do nothing (CN-11, CN-13) |
| 4 | **P02** Async work outlives its owner (destroy, scene change, pool return, play-mode exit); tokens threaded by hand | 22 | en ja ko zh | 2019–2026 | bug 12, boilerplate 6, confusion 4 | any 7, solo 7, mid 6, large 1, unknown 1 | Pass `destroyCancellationToken` / `GetCancellationTokenOnDestroy()` into every call (GH-01, KR-10); linked token sources per view (GH-40); `CancellableBehaviour` base classes (GH-07); per-lease token sources in pools (KR-18); static token registries (CN-25). Cost: a signature change per method, and a reviewer who catches each omission (KR-10) |
| 5 | **P06** Asset and scene loading (Addressables, AssetBundles, YooAsset, `LoadSceneAsync`) report failure through logs, status fields, generic exceptions or hangs, not a value | 19 | en ja ko zh | 2019–2026 | bug 11, confusion 3, crash 3, boilerplate 2 | mid 12, solo 4, unknown 2, any 1 | Wrap the handle in a `TaskCompletionSource` that calls `SetException` (EN1-16); pre-check with `LoadResourceLocationsAsync` (EN1-17); a global `ResourceManager.ExceptionHandler` (EN1-28); walk `InnerException` chains for `RemoteProviderException` (JP-52); timeouts through OCE (CN-06); a second, home-made loader for start-up (EN1-29). Cost: two calls per load, string matching, a duplicate subsystem |
| 5 | **P12** Exceptions on IL2CPP and WebGL: throw cost, try/catch that does not catch, "Enable Exceptions" levels, crash on any exception | 19 | en ja zh | 2015–2026 | perf 8, crash 7, bug 2, confusion 2 | any 10, mid 4, solo 2, unknown 2, large 1 | Error codes or `Either` for expected failures (EN4-12, JP-48); ship "Explicitly Thrown Exceptions Only" and accept the cost (CN-26) or ship "None"/"Fast but no Exceptions" and crash on any exception (EN4-13); `[Il2CppSetOption]` on hot types (EN4-23). Cost: a project-wide trade-off between catchability and size/speed, taken once and hard to reverse |
| 7 | **P07** Network requests (`UnityWebRequest`, `WWW`, sockets) have coarse or shifting error channels; offline and timeouts are not failures | 15 | en ja ko zh | 2013–2025 | bug 8, confusion 4, boilerplate 3 | solo 8, mid 3, any 2, large 1, unknown 1 | `switch` on `UnityWebRequest.result` (EN2-01); home-made `(bool, string)` tuples per helper (CN-17); wrapper clients with retry and one error method (JP-28, JP-45); `try`/`catch UnityWebRequestException` under UniTask (GH-13); reflection into an internal error enum (JP-15). Cost: every project builds its own HTTP result type |
| 8 | **P03** Cancellation is an exception: every catch must filter it, styles mix, timeouts look like cancellation, cleanup runs late | 14 | en ja | 2019–2026 | bug 5, boilerplate 3, confusion 3, crash 2, perf 1 | any 6, solo 4, large 2, mid 1, unknown 1 | `catch (Exception e) when (!(e is OperationCanceledException))` in every method (JP-01, JP-02, TALK-25); `SuppressCancellationThrow()`, which works only on the source call (TALK-01); `FinallyWithoutCancel` extensions (GH-06); polling `IsCancellationRequested` (GH-08). Cost: easy-to-forget boilerplate; with exceptions disabled on WebGL, cancellation cannot propagate at all (GH-08) |
| 8 | **P14** Where did it fail? Stack traces lost in IL2CPP/WebGL/async; `MissingReferenceException` does not name the object; logging is costly | 14 | en ja zh | 2015–2026 | bug 6, confusion 4, perf 2, boilerplate 1, crash 1 | mid 7, any 3, large 2, solo 2 | Keep symbol files per build and match build GUIDs (EN4-22, CN-22); development builds to reproduce; a debug-only proxy that remembers the object's name (EN1-07); stack trace logging set to None for speed (JP-55); external loggers (EN4-16, EN4-21); diagnosis from what keeps running when an exception in `Awake` never reaches the caller of `AddComponent` (JP-43). Cost: per-build symbol management, and release builds without lines |
| 8 | **P17** Three async models with different failure semantics: coroutines (no result, no try/catch around `yield`), `Task`/UniTask, `Awaitable` gaps | 14 | en ja ko zh | 2015–2025 | bug 7, boilerplate 4, confusion 3 | any 5, unknown 4, solo 3, mid 2 | Callbacks or public fields to get a coroutine's result (EN2-14, KR-07); `Coroutine<T>` wrappers that store the exception (CN-28); forking a plugin to surface errors (CN-05); `Awaitable` wrapped in `Task` for `WhenAll`, "at the cost of an allocation" (TALK-09). Cost: conversions and a different failure rule per model |
| 8 | **P19** No team convention for failures: throw, return a flag, log and continue, or swallow | 14 | en ja ko zh | 2016–2026 | bug 5, confusion 5, boilerplate 4 | solo 7, mid 4, any 3 | Style guides ("log an error, then return null", TALK-28), home-made `Either`/result types (TALK-06, TALK-21, JP-18, JP-34 instead of a `Vector2Int.zero` sentinel), `bool` + `out ErrorInfo` (EN2-10), review checklists (KR-10). Cost: each team invents a convention that the compiler does not check |
| 12 | **P08** Platform services (Firebase, IAP, auth, social, backend SDKs) report failures as opaque strings, bools, exception hierarchies or not at all | 12 | en ja | 2014–2024 | confusion 7, bug 2, crash 2, boilerplate 1 | solo 8, mid 3, any 1 | `ContinueWithOnMainThread`, unwrapping `AggregateException` before `Result` (EN2-18); connectivity events instead of errors (EN2-21); a third "reported success but failed" state (EN2-22). Cost: one error model per SDK |
| 13 | **P10** Serialization and save/load fail silently (`JsonUtility` `{}`, dropped fields, `PlayerPrefs` defaults, a missing file treated as a new player) | 11 | en ja ko | 2015–2026 | bug 8, confusion 2, crash 1 | solo 6, any 4, mid 1 | Wrapper objects for top-level arrays (EN2-03), Newtonsoft instead of `JsonUtility`, explicit `PlayerPrefs.Save()` (EN2-34), hashes to detect damaged saves (EN2-06), validation after load. Cost: data loss that nobody is told about |
| 14 | **P13** Log wrappers break Console navigation: double-click opens the wrapper | 10 | en ja ko zh | 2017–2025 | boilerplate 5, confusion 5 | any 6, mid 2, solo 1, unknown 1 | Compile the logger into a DLL (EN4-01, JP-37); `[OnOpenAsset]` hooks that reflect into `ConsoleWindow` internals (CN-03, CN-04, KR-02); an undocumented class-name convention (JP-38); the paid Editor Console Pro. Cost: a build step or reliance on internals |
| 14 | **P20** Turning failures into player-facing outcomes: error codes, messages, retry / popup / return-to-title in one place | 10 | en ja ko zh | 2013–2026 | bug 4, boilerplate 3, confusion 3 | mid 4, solo 3, large 2, unknown 1 | A central network-state manager with common handling and per-module forwarding (CN-18); an error scene instead of `Application.Quit()` (JP-49); exception hierarchies built from `UnityWebRequest.Result` (EN2-24); string code catalogs (EN2-13). Cost: designed from scratch per project |
| 16 | **P21** Handled failures are invisible: `catch` blocks in libraries and tools hide them from developers, QA and telemetry; crash reporters count Unity exceptions as non-fatal | 9 | en ja zh | 2013–2023 | confusion 6, bug 3 | mid 6, any 1, large 1, solo 1 | `Application.logMessageReceived` hooks that forward errors (EN2-16, EN2-19, JP-29), an in-game error popup for QA (CN-31), `Crashlytics.ReportUncaughtExceptionsAsFatal` (TALK-13); a library `catch` fixed upstream after users lost console output (GH-47), or patched by hand in Unity's own build processor (GH-46). Cost: nobody learns that the failure happened |
| 17 | **P16** Required Inspector references are unchecked until run time; nullable reference types cannot see them | 7 | en ja | 2020–2025 | boilerplate 3, confusion 3, bug 1 | mid 4, solo 2, any 1 | A helper in `Awake`/`Start` that throws when a required field is null (EN1-08); generated `Awake` assertions (JP-16); a start-up warning for null required fields (JP-17); Odin Validator (TALK-18); `[RequireComponent]` and `OnValidate` (EN2-41); `= null!` or nullable fields to silence `CS8618`, which Microsoft's analyzers suppress anyway (JP-16, TALK-14). Cost: the check runs at run time, per project |
| 18 | **P05** One exception ends a reactive stream or stops other subscribers | 6 | en ja | 2018–2024 | bug 4, confusion 2 | any 3, unknown 3 | Catch before the stream (GH-18). R3 changed the model: errors go to `OnErrorResume`, completion is `OnCompleted(Result)` (TALK-03, JP-44); MessagePipe stops later subscribers unless a filter catches (TALK-22) |
| 18 | **P15** Optional values cannot be authored in the Inspector (`int?`, a null `[Serializable]` class); every project writes its own optional type and drawer | 6 | en ja zh | 2019–2026 | boilerplate 5, confusion 1 | any 2, mid 2, large 1, solo 1 | Home-made `Optional<T>` / `UnityNullable<T>` structs with a `PropertyDrawer` (TALK-16, EN1-14), Unity's own package-private versions (TALK-17), Odin Inspector, sentinels such as `default()` or an index meaning "null" (EN1-13). Cost: every project writes its own type and drawer |
| 18 | **P18** Continuations resume off the main thread (SDK callbacks, `ContinueWith`, `ConfigureAwait(false)`) | 6 | en ja | 2017–2024 | bug 4, crash 2 | any 2, mid 2, solo 2 | `ContinueWithOnMainThread` (GH-43, GH-44), `ConfigureAwait(true)` (GH-11), posting to the captured `SynchronizationContext` (JP-50). Cost: a week of debugging in GH-43 |
| – | **P22** Existing Result/Option libraries do not fit Unity: NuGet-only or .NET 10-only, size, allocation, string errors, empty `default`, overload ambiguity, foreign style, Unity null | 20 | en zh | 2019–2026 | bug 7, boilerplate 6, confusion 4, perf 3 | unknown 8, solo 5, any 4, mid 2, large 1 | Stay on old versions (GH-23, GH-25), copy DLLs out of NuGet packages by hand (GH-28), fork (GH-35), write a home-made type "that I find myself adding to all my projects" (EN2-29) |

### Top 15 with representative excerpts

P13 and P20 tie at rank 14, so the top 15 are ranks 1–14. P15 left the top 15 after the cross-verification; its
excerpts follow the list because A3 discusses it. Excerpts are verbatim and short; non-English excerpts are
followed by the translation from `evidence.jsonl`. All pages were opened on 2026-12-08.

**1. P04: exceptions in async code vanish (27 pages).**
- GH-04, Cysharp/UniTask issue, 2023-04, <https://github.com/Cysharp/UniTask/issues/456>: "“Forget” is a very ironic
  name, because if you forget to call it you will blow your entire leg off. In fact, it happened to us many times and led
  to some of the hardest bugs I've had to track down in my entire career!"
- GH-05, Cysharp/UniTask issue, 2023-05, <https://github.com/Cysharp/UniTask/issues/467>: "on Editor, I got exception
  report on console, but on Android, no exception report on logcat."
- GH-03, Cysharp/UniTask issue, 2021-09, <https://github.com/Cysharp/UniTask/issues/315>: "when using async methods
  through interfaces, the warning is not reported, so you can forget to use either `await` or `Forget()`"

**2. P01: destroyed objects pass C# null checks (26 pages).**
- EN1-01, Unity Discussions, 2021-07 (11,476 views), <https://discussions.unity.com/t/deprecation-of-operator-overload-and-fake-null-for-unityengine-object/840277>:
  "I made extension method ToNullable just to convert fake nulls to real nulls after each GetComponent/ FindObjectOfType
  [...] And on pull request reviews we check if this method called"
- EN1-03, Unity Discussions, 2020-12 (9,716 views), <https://discussions.unity.com/t/is-null-returns-false-on-null-objects/821933>:
  "I was converting all my obj == null comparisons to the C# 7 optimized form obj is null [...] Debug.Log(nonExisting is
  null); // false (!!!)"
- CN-23, Juejin, 2026-06, <https://juejin.cn/post/7654819170316550154>: "currentEnemy = currentEnemy ?? GetNewEnemy();
  结果： currentEnemy 依然是那个失效的旧对象，并没有赋新值！" (Result: currentEnemy is still the stale old object; no new value
  is assigned!)

**3. P11: build-only stripping and AOT failures (23 pages).**
- EN4-07, Unity Discussions, 2022-03, <https://discussions.unity.com/t/newtonsoft-json-package-and-ilstripping/876638>:
  "ILStripping causes Json deserialization to fail on certain constructs. First off we get no hints to what part of the
  json fails to serialize. [...] The runtime exception is straight up garbage."
- EN2-07, Stack Overflow, 2021-09, <https://stackoverflow.com/questions/69389544/unity-newtonsoft-json-android-build-missingmethodexception-constructor-on-type>:
  "In Unity editor it work as expected, but on android build it failed with "MissingMethodException: Constructor on type
  'System.ComponentModel.ReferenceConverter' not found." error."
- CN-11, HybridCLR documentation, <https://www.hybridclr.cn/docs/help/commonerrors>: "如果你发现在link.xml确实preserve了这个类，
  但仍然出现这种类型缺失的错误，这是Unity自身引起的。" (If the class is preserved in link.xml and the type is still missing, Unity
  itself causes it.)

**4. P02: async work outlives its owner (22 pages).**
- GH-01, Cysharp/UniTask issue, 2021-07, <https://github.com/Cysharp/UniTask/issues/296>: "One big gotcha when migrating
  from Coroutines to UniTask is the need to use `CancellationTokens` [...] With Coroutines, all currently running routines
  are automatically cancelled when the "host" object is destroyed."
- JP-07, Qiita, 2022-09 (261 likes), <https://qiita.com/KyoheiOkawa/items/223368639b9a67c289d9>:
  "シーン遷移時などでオブジェクトが破棄された場合、非同期処理が回り続けているとNullReferenceExceptionが発生してしまいます。" (When objects are
  destroyed on a scene transition and async work keeps running, a NullReferenceException occurs.)
- KR-10, review issue in a Korean game repository, 2026-02, <https://github.com/lupinJ/DungeonExplorer/issues/3>:
  "죽은 고블린이 씬 전환 중에도 2초를 기다리며 계속 실행될 수 있습니다." (A dead goblin can keep running, waiting 2 seconds, even during a
  scene change.) The reviewer asks for `destroyCancellationToken` in every `UniTaskVoid` method.

**5. P06: asset and scene loading report failure without a value (19 pages, tied with P12).**
- EN1-16, Unity Discussions, Unity staff answer 2020-07, <https://discussions.unity.com/t/await-addressables-loadassetasync-exceptions-not-bubbling-1-1-7/753483>:
  "The exception isn’t bubbled up because we never bubble up exceptions. Whether you are using the callback, yield return,
  or await, we do two things with exceptions. One is we feed them into the ResourceManager.ExceptionHandler. By default
  this just logs as an error"
- EN1-17, Unity Discussions, 2020-05, <https://discussions.unity.com/t/how-to-handle-invalidkeyexception/756913>: "the
  error will forever spam the console, thereby making it impossible for me to use a failed attempt in my control flow."
- CN-06, YooAsset issue, 2026-02, <https://github.com/tuyoogame/YooAsset/issues/731>: "重试多次失败后就只是日志打印异常了" (after
  repeated failures it only prints the exception to the log); the developer needs a value to decide between ignoring a
  cosmetic asset and a retry dialog.

**6. P12: exceptions on IL2CPP and WebGL (19 pages, tied with P06).**
- EN4-13, Unity Discussions, 2017-01, <https://discussions.unity.com/t/script-call-optimization-on-ios/653555>: "I use
  Fast but no Exceptions because I want my game to crash immediately rather than continue in an undefined state."
- EN4-05, Unity Discussions, 2025-08, <https://discussions.unity.com/t/webgl-game-crashes-in-some-browsers-on-some-machines-but-not-others/1681283>:
  "You have disabled exception support in your build settings but from the stacktrace it looks like your games is trying
  to throw an exception"
- EN4-12, Jackson Dunstan, 2016-02, <https://www.jacksondunstan.com/articles/3368>: "It’s 84x slower than the
  next-slowest case, so it’s best to avoid ever having to throw an exception if you’re using that strategy."

**7. P07: network error channels (15 pages).**
- EN2-02, Stack Overflow, 2017-06 (22,134 views), <https://stackoverflow.com/questions/44723518/generic-unknown-http-error-with-response-code-0-using-unitywebrequest>:
  "it always has error [...] "Generic/unknown HTTP error", while request's response code is 0."
- GH-13, Cysharp/UniTask issue, 2021-07, <https://github.com/Cysharp/UniTask/issues/304>: "Original `UnityWebRequest`
  version is designed to check `request.result` against `UnityWebRequest.Result.Success` and allows to decide how to
  treat an error (as an expected error or an exceptional situation)." UniTask's awaiter throws instead.
- CN-17, cnblogs, 2024-09, <https://www.cnblogs.com/terrynoya/p/18435277>: `UniTask<(bool, string)>
  RequestGetUrlAsync(...)` returns `(false, error)` or `(true, text)`: success and error share one untyped string.

**8. P03: cancellation is an exception (14 pages, tied with P14, P17 and P19).**
- JP-02, Qiita, 2021-05, <https://qiita.com/mhama/items/0f2cba4a4a762589fc53>:
  "UniTaskメソッド内での try~catch は OperationCanceledException をスルーする必要があり、[...] このようにする必要があります。" (A try/catch inside
  a UniTask method must let OperationCanceledException through; you have to write it this way.)
- GH-06, Cysharp/UniTask issue, 2025-08, <https://github.com/Cysharp/UniTask/issues/674>: "Sometimes, I want to treat
  cancellation as a normal scenario rather than an error. In these cases, I don't want to throw an
  `OperationCanceledException`"
- JP-05, Qiita, 2023-02, <https://qiita.com/toRisouP/items/14bae006f7604a118df6>:
  "「キャンセルしたときにキャンセル例外が飛んだり飛ばなかったりする」という状況になってハンドリングがややこしくなる" (mixing styles gives "a cancellation
  exception that is sometimes thrown and sometimes not", which complicates handling).

**9. P14: where did it fail (14 pages).**
- GH-14, Cysharp/UniTask issue, 2024-12, <https://github.com/Cysharp/UniTask/issues/645>: "the IL2CPP event processor
  reports their instruction address as 0x0 when using UniTask. This means that Sentry and other loggers cannot accurately
  report the real line number/issue in the code."
- EN4-22, Unity Discussions, 2025-07, <https://discussions.unity.com/t/unity-dashboard-not-pointing-to-correct-line-numbers-and-exception-grouping-issues/1667731>:
  "Despite uploading the debug symbols [...] the stack traces shown in the Unity Dashboard do not point to the correct
  source code line numbers."
- EN4-04, Unity Discussions, 2026-12, <https://discussions.unity.com/t/webgl-development-build-refuses-to-show-line-numbers-on-error-messages/1743010>:
  "Even though I have the build profile set to a development build, the error messages won’t show line numbers."

**10. P17: three async models (14 pages).**
- EN1-23, Unity Discussions, 2023-05, <https://discussions.unity.com/t/awaitable-feature-requests-bugs/917421>: "WhenAny
  and WhenAll are not really viable due to the nature of Awaitable’s pooling behavior [...] If Awaitable doesn’t serve
  your needs as is, just use Task or UniTask library."
- JP-32, Cygames Engineers' Blog, 2020-06, <https://tech.cygames.co.jp/archives/3417/>:
  "DestroyされるとMoveNextを呼ばなくなるだけであるため、finallyなどで記述したいキャンセルに対するクリーンアップ処理が動作しません。" (On destroy, a
  coroutine's MoveNext is simply no longer called, so cleanup in `finally` does not run.)
- EN2-14, Stack Overflow, 2015-05 (26,027 views), <https://stackoverflow.com/questions/30267537/unity-need-to-return-value-only-after-coroutine-finishes>:
  "the 'return success_fail;' line in the POST method runs before the coroutine finishes, which causes it to return a
  false value."

**11. P19: no team convention (14 pages).**
- EN2-10, Reddit r/Unity3D, 2019-11, <https://www.reddit.com/r/Unity3D/comments/dvv376/is_using_try_catch_with_exceptions_for_game_logic/>:
  "On top of bool-check spaghetti, this method also gave no feedback for me to analyze the check, and feedback to the UI
  what the player is doing wrong"
- TALK-28, SS3D C# style guide, <https://ss3d.gitbook.io/dev-guide/guidelines/the-c-style-guide/declarations/common-patterns-and-structure>:
  "Avoid throwing exceptions. Instead log and error. [...] Methods returning values should return null in addition to
  logging an error."
- JP-46, エクスプラボ blog, 2020-12, <https://ekulabo.com/error-handling>: "catch句で何もしていないことで例外が発生しているはずなのに
  人間側が検知できない状態になります。" (Because the catch does nothing, nobody can detect the exception.)

**12. P08: platform services (12 pages).**
- EN2-21, Stack Overflow, 2020-07, answered by a Firebase team member, <https://stackoverflow.com/questions/62723721/firebase-unity-how-to-handle-no-internet-connection-situations>:
  "firebase doesn't throw any exception that there is no connection, and it just keeps trying to connect to internet
  until there is connection."
- EN2-22, Stack Overflow, 2016-02, <https://stackoverflow.com/questions/35674950/why-does-social-localuser-authenticate-lead-to-crash-when-there-is-no-internet-c>:
  "apps have to handle three cases: successful authentication with GC failed authentication with GC failed
  authentication, but reported as successful based on cached data"
- EN2-18, Stack Overflow, 2020-03, <https://stackoverflow.com/questions/60567129/firebase-authenticaiton-error-handling-in-unity>:
  "you should avoid calling task.Result if task.Exception is non-null as it will just raise the exception [...]
  task.Exception is an AggregateException."

**13. P10: serialization and saves fail silently (11 pages).**
- EN2-04, Stack Overflow, 2017-01 (81,304 views), <https://stackoverflow.com/questions/41787091/unity-c-jsonutility-is-not-serializing-a-list>:
  "attempt to serialize it with JsonUtility, I just get an empty object {}."
- EN2-34, Stack Overflow, 2015-06, <https://stackoverflow.com/questions/30869949/playerprefs-not-saving-on-android-ios-phone-but-saving-on-unity-editor>:
  "when i restart the game then i lost that value and can't retrieve that saved value another time."
- JP-53, Qiita, 2017-05 (89 likes), <https://qiita.com/keidroid/items/24e03f82d74560dc557a>:
  "変換対象でないフィールドがある場合、例外は吐かず無視されました。" (Fields that are not conversion targets were ignored without an exception.)

**14. P13: log wrappers break Console navigation (10 pages, tied with P20).**
- EN4-01, Unity Discussions, 2021-02 (85 likes), <https://discussions.unity.com/t/need-to-exclude-a-method-from-the-console-stack-trace/829644>:
  "we currently have to use it in a .dll form so that the wrapper itself does not appear in the console stack trace.
  [...] Which is kind of a hack."
- EN4-02, Unity Discussions, 2023-04, <https://discussions.unity.com/t/how-about-getting-hideincallstack-to-work-right/915858>:
  "when you double-click the log entry, it will open that very method on your IDE which kind of defeats the purpose of
  Strip logging callstack setting." (Contradicted by the measurement in A2.6 for Unity 6000.0.85f2 and 7000.0.0a23 when
  every library frame is hidden.)
- JP-37, Qiita, 2017-06, <https://qiita.com/xenopaper/items/2f7b84aece292eaf135c>:
  "Unityのコンソールをダブルクリックするとラップしたログ出力を呼んだ地点ではなくてラップ先のDebug.Logなどのところに飛んでしまう" (double-click jumps to the
  wrapper's Debug.Log, not to the caller).

**15. P20: failures to player-facing outcomes (10 pages, tied with P13).**
- CN-18, Juejin, 2026-06, <https://juejin.cn/post/7649934594186215464>: "这些错误需要有统一入口，否则项目越大，错误处理代码越混乱。"
  (These errors need a single entry point, otherwise the bigger the project, the messier the error-handling code.)
- EN2-09, Reddit r/Unity3D, 2024-02, <https://www.reddit.com/r/Unity3D/comments/1akbid9/error_handling_for_a_lazy_solodev_good_or_bad/>:
  "sometimes one script could have 5 different possible errors ... Handling and testing these individually is a massive
  increase in scope."
- EN2-13, GameDev Stack Exchange, 2015-07, <https://gamedev.stackexchange.com/questions/103285/how-industy-games-handle-their-code-errors-and-exceptions>:
  "Usually games don't throw raw exception message, but codename error names, such as F204 [...] constant in separate
  class, enums?"

**Below the top 15: P15, optional values in the Inspector (6 pages).** Before the cross-verification this cluster
included the seven P16 pages on required references (14 in all) and JP-34, which is about a sentinel value.
- EN1-13, Unity Discussions, 2019-04 (18,930 views), <https://discussions.unity.com/t/something-like-serializable-that-allows-null/474612>:
  "it is causing us to have to do unreliable strategies such as converting Serialized collections [...] to structs and
  checking for default() or keeping it as a class and creating a new property that denotes an index as “null”."
- EN1-14, Unity Discussions, 2026-02, <https://discussions.unity.com/t/please-serializing-nullable-valuetype-properly/1708491>:
  "At least for bool? int? float? and similar valuetype should just be supported in unity inspector and serializer."
- TALK-17, Unity App UI package API, <https://docs.unity3d.com/Packages/com.unity.dt.app-ui@2.0/api/Unity.AppUI.Core.OptionalEnum-1.html>:
  "This field is serialized even if isSet is false." Unity's own packages carry private optional types.

### What the evidence says about who suffers and why

- **Three of the top four are async and lifetime problems, not "error values" problems** (P04, P01, P02; P04, P02 and
  P03 together: 62 pages, all four languages). The failures that hurt most are the ones that disappear (P04) or arrive
  on a dead object (P01, P02). **Inference:** a library that only offers `Result<T, E>` for synchronous code misses much
  of the evidence.
- **Fake null (P01) is old and still current**: from 2012 (EN1-05) to 2026-11 (TALK-30, the 6000.7 manual's best-practices page), in all four
  languages, and it reaches Unity's own packages (EN1-10 Visual Scripting, EN1-12 Behavior). Every workaround is a team
  rule or an analyzer warning.
- **Build-only failures (P11) are the most severe**: 17 of 23 cases are crashes, found on device. They come from
  reflection, `link.xml` and value-type generics, which a library controls in its own code only.
- **Unity's own APIs are the main source of untyped failures** (P06, P07, P10): Addressables logs instead of
  returning a failure (EN1-16, staff), `UnityWebRequest` changed its error fields between versions (EN2-01),
  `JsonUtility` returns `{}` or silently drops fields (EN2-04, JP-53). Mid-size teams report P06 most (12 of 19).
- **Team scale.** Solo developers dominate P07, P08 and P10 (they meet each API for the first time); mid-size teams
  dominate P06, P11 and P14 (asset pipelines, device builds, production debugging); large studios appear at most twice per
  cluster (P03, P11, P14, P20), with conventions, reviews and central error handlers.
- **Japanese sources concentrate on cancellation and async style** (JP-01, JP-02, JP-05, JP-07: 49–261 likes each);
  **Chinese sources on mini-game/WebGL and hot-update builds** (CN-07, CN-08, CN-10, CN-11, CN-30); **Korean sources on
  review practice** (KR-10, KR-08, KR-18).
- **Weak signals.** Reactive stream termination (P05) has 6 pages and is already solved by R3's redesign (TALK-03). Thread
  affinity (P18) has 6 pages, all from SDK callbacks. Optional values in the Inspector (P15) also has 6 pages, and
  required Inspector references (P16) 7; together they are 13, but a `Maybe` field addresses only P15.

## A2. Platform facts

Each subsection gives the answer first, then the facts behind it with their label and the experiment file that holds the
raw data. Details, commands and failures are in the experiment READMEs.

### A2.1 Exception cost: throwing against returning a failure, and cancellation through awaits

Experiment: [`experiments/exception-cost/`](experiments/exception-cost/README.md). Non-development macOS arm64
players, managed stripping Minimal, `-releaseCodeOptimization`: 6000.0.85f2 IL2CPP (`OptimizeSpeed`, Release C++),
6000.0.85f2 Mono, 7000.0.0a23 IL2CPP (`OptimizeSpeed`), 7000.0.0a23 CoreCLR; UniTask 2.5.10 / 2.5.11. Synchronous
rows throw or return through d = 1, 4, 16 frames of non-inlined recursion; async rows go through n = 2, 3, 5 UniTask
levels. Checksums prove every row did its work (all 67 rows agree on all six players), and the IL2CPP machine code was
checked to keep the recursion.

**Answer.** Returning a failure costs 1–4 ns and 0 B; throwing it costs 1.3 µs (Mono) to 9.6 µs (IL2CPP 6000.0)
even when caught one frame up, 300x to 8,700x more, and allocates 300–2,400 B. Cancellation through UniTask costs 1.3
to 9.6 µs **per await level** as an OCE against 8–28 ns as a value. Unity 7's IL2CPP throws 2.7–3.8 times faster
than Unity 6's but is still about 2,800x slower than a returned failure; iOS, Android, consoles and WebGL stay on
IL2CPP. On WebGL the default exception level does not catch null dereferences.

Allocation (**measured**, `results/allocation.md`; CoreCLR exact, Mono and IL2CPP as heap growth with the GC off):

| Bytes per operation | Mono 6 | IL2CPP 6 | IL2CPP 7 | CoreCLR 7 |
|---|---:|---:|---:|---:|
| Failure returned as a struct, any depth (S4) | 0 | 0 | 0 | 0 |
| `throw new InvalidOperationException` caught at the top, d = 1 / 4 / 16 (S5) | 341 / 416 / 704 | 376 / 408 / 608 | 320 / 344 / 552 | 296 / 760 / 2376 |
| Same, one pre-allocated exception reused (S7), d = 16 | 452 | 384 | 388 | 2256 |
| S5 at d = 1 with 64 more frames below the catch (S5b) | 339 | 1856 | 1524 | 296 |
| UniTask chain cancelled with OCE, n = 2 / 3 / 5 (A3) | 1108 / 1476 / 2192 | 1312 / 1828 / 2964 | 1060 / 1452 / 2300 | 960 / 1288 / 1944 |
| UniTask chain, cancellation as a value via `SuppressCancellationThrow` (A5s), any n | 64 | 64 | 64 | 48 |
| `Task` chain cancelled with OCE, n = 2 / 5 | 3232 / 8004 | 3544 / 11012 | 3992 / 14452 | 1680 / 5464 |
| `Awaitable` chain cancelled with OCE, n = 2 / 5 | 3024 / 8184 | 2920 / 9472 | 2840 / 9972 | 1280 / 4464 |

- **measured:** a throw allocates on every runtime even when the exception object is reused, because the trace is
  captured again at each throw (**cited**: IL2CPP's `il2cpp_codegen_raise_exception` clears the old trace,
  `codegen/il2cpp-codegen.cpp:438-444`).
- **measured + cited:** IL2CPP captures the **whole native stack**, including frames below the catch (S5b: 69 trace
  lines, 1.2–1.5 kB more), through `backtrace(callstack, 128)` and a symbol lookup per frame
  (`os/Posix/StackTrace.cpp:14-37`, `vm/StackTrace.cpp:207-266`); the throw itself is a C++ exception
  (`vm/Exception.cpp:109-113`). Mono and CoreCLR record only the frames between throw and catch.
- **measured + cited:** UniTask turns a cancellation into a **new OCE at every await level**
  (`AsyncUniTaskMethodBuilder.cs:182` → `UniTask.Factory.cs:40-47` → `:449`), so a cancelled chain of n levels throws
  n times; allocation grows about 330 B per level on CoreCLR. `SuppressCancellationThrow` costs a constant 48–64 B.
- **measured + cited:** `.Forget()` on a cancelled chain is silent by default, with or without an
  `UnobservedTaskException` handler; it reports only if `UniTaskScheduler.PropagateOperationCanceledException` is true
  (`UniTaskScheduler.cs:18`, early return at `:45`). A non-OCE failure is always reported. Same on all six players.
- **measured:** `Application.SetStackTraceLogType(None)` changes nothing a throw allocates; it affects log messages
  only (**cited**, Scripting API).
- **measured:** Mono release players ship 52 `.pdb` files; with them `ExceptionDispatchInfo.Capture` (what UniTask,
  `Task` and `Awaitable` builders do once per faulted level) allocates 3.7–4.5 times more (7456 B against 1652 B at
  d = 16).

Time (**measured** 2026-12-09, `results/summary.md`; ns per operation, median (minimum) over the pooled samples of
three interleaved processes per player, two for Mono; one player process at a time). Load (`uptime`) at the start of
every process: 1-minute average 4.65 to 7.63 (first: `4.86 4.80 5.67` at 02:55, last: `6.19 7.41 6.98` at 03:09); one
process ended at 20.25 (file-system indexing burst), and the run stopped before the third Mono pass because the load
stayed above 8. An idle Unity Editor of an unrelated project was open throughout.

| ns per operation | IL2CPP 6000.0 | Mono 6000.0 | IL2CPP 7000.0 | CoreCLR 7000.0 |
|---|---:|---:|---:|---:|
| Failure returned as a struct, d = 1 (S4) | 1.1 (1.1) | 4.4 (4.2) | 1.3 (1.2) | 2.0 (1.8) |
| Throw, caught one frame up, d = 1 (S5) | 9,648 (8,530) | 1,306 (1,206) | 3,612 (3,416) | 2,470 (2,196) |
| Failure as a struct, d = 16 (S4) | 21.1 (19.7) | 56.6 (53.9) | 21.6 (20.6) | 29.7 (26.6) |
| Throw, d = 16 (S5) | 37,994 (32,017) | 7,443 (7,132) | 9,943 (9,425) | 4,988 (4,566) |
| Throw through a `try`/`finally` at every level, d = 16 (S8) | 155,005 (140,496) | 7,482 (6,914) | 57,147 (52,760) | 5,765 (5,299) |
| UniTask, 5 levels, cancellation as a value (A5s) | 90.3 (84.5) | 250.4 (235.7) | 80.4 (75.8) | 49.7 (47.2) |
| UniTask, 5 levels, OCE (A3) | 60,103 (53,910) | 8,458 (7,898) | 22,937 (22,089) | 15,194 (13,797) |
| UniTask, 5 levels, failure as a value (A6v) | 55.9 (53.8) | 151.4 (143.2) | 61.3 (58.8) | 43.5 (40.1) |
| UniTask, 5 levels, failure thrown (A6t) | 71,010 (61,758) | 22,916 (21,404) | 25,644 (24,396) | 15,904 (13,806) |
| `Awaitable`, 5 levels, OCE | 163,579 (150,227) | 37,533 (34,202) | 63,195 (60,071) | 18,741 (16,983) |
| First throw in the process (sample 1, range over processes) | 0.85–1.35 ms | 86–114 µs | 0.29–0.60 ms | 0.65–0.66 ms |

- **measured:** throw/value ratio at d = 1: 8,692x (IL2CPP 6000.0), 297x (Mono), 2,779x (IL2CPP 7000.0), 1,254x
  (CoreCLR). Each extra frame between throw and catch adds 160 ns (CoreCLR) to 1.9 µs (IL2CPP 6000.0); with a `finally`
  or `catch { throw; }` at every level a frame costs 3.3–10 µs on IL2CPP, because each is a C++ rethrow.
- **measured:** reusing the exception object (S7) takes the same time as allocating it (ratio 0.8–1.0), and
  `SetStackTraceLogType(None)` changes nothing (ratio 0.9–1.0): the cost is the throw and its stack capture, not the
  object or the log setting. Frames below the catch add 31–35 ns each on IL2CPP and nothing on Mono and CoreCLR.
- **measured:** a `try`/`catch` that does not throw costs about as much as a plain call on IL2CPP (S3 against S1 at
  d = 16: 18.1 against 20.3 ns on 6000.0, 21.1 against 18.6 ns on 7000.0) and 1.7–1.9 times as much on Mono and
  CoreCLR.
- **measured:** `Task` and `Awaitable` chains are slower than UniTask chains in every row.
- **Caveat** (raised by the cross-verification): the failure value in S4 is a 12-byte struct (`bool` and two `int`s).
  An `Error` with a code and creation-site strings is larger to copy, though still 0 B on the heap, so the value rows
  are a lower bound; the throw rows are dominated by unwinding and stack capture (**inference**). The cross-verification
  reran the headline rows on the same players and matched within about 1–11 % ([review 6247437163](https://github.com/kwan3854/Unity-NOPE/pull/132#pullrequestreview-6247437163)).
- **inference:** at 60 fps, 100 failures per frame thrown through 16 frames cost 3.8 ms on IL2CPP 6000.0 and 1.0 ms on
  IL2CPP 7000.0; returned as values, about 2 µs. Exceptions are affordable for rare failures and not for failures that
  are part of normal play (a miss, a timeout, a cancelled tween).

**WebGL** (**cited**, [`research-a/webgl-exceptions-docs.md`](research-a/webgl-exceptions-docs.md), pages accessed
2026-12-08; not measured):
- 2022.3 to 6000.6 offer four "Enable Exceptions" levels; the default is "Explicitly Thrown Exceptions Only", and
  Unity's 6000.3 "Optimize your Web build" page recommends `None` for release ("any exception thrown causes your content
  to stop with an error").
- 7000.0 deprecates `None` and calls "Explicitly Thrown Exceptions Only" the recommended option with "no noticeable
  performance or code size overhead", because Web builds always target WebAssembly 2023 native exceptions.
- At the default level, **null dereferences and out-of-bounds accesses are not catchable** on any version ("Null
  reference exceptions can still cause your content to fail", 7000.0); only the two "Full" levels insert checks, at a
  documented performance and size cost.
- 7000.0 offers no CoreCLR scripting backend for Web. The manual gives no exception cost numbers; the one Unity number
  found is Issue Tracker UUM-61899 (about 10,000 throws on IL2CPP Android: 730–2000 ms against 50–150 ms expected,
  fixed in 6000.0.1f1).

### A2.2 Fake null: what C# null checks see on dead Unity objects

Experiment: [`experiments/fake-null/`](experiments/fake-null/README.md). 14 targets, 2743 cells each: 6000.0.85f2 and
7000.0.0a23 Editors in edit mode, play mode, and play mode without domain reload; Mono (6000.0), CoreCLR (7000.0) and
IL2CPP (both) players, development and release, macOS arm64. Three release players were built twice and matched cell for
cell (2741 cells, 0 differences). Costs were not measured (the only timings were taken under load average > 200 and are
deleted).

**Answer.** A destroyed object is a **non-null reference to a dead object** on every target: only Unity's `==`/`!=`,
`if (x)` and the virtual `x.Equals(null)` see it as null. The Editor additionally hands out fake-null objects where
players return a genuine `null`. A library without a `UnityEngine` reference can detect every dead or fake object with
`x is null || x.Equals(null)`, through any static type, on all 14 targets.

- **measured, all 14 targets:** for destroyed objects (`DestroyImmediate`, `Destroy` from the next frame on, scene
  unloaded), `==`, `!=`, `if (x)` and `x.Equals(null)` say null; `is null`, `(object)x == null`, `ReferenceEquals`, the
  `switch` null arm, `?.`, `??`, `??=`, `object.Equals(x, null)` and `EqualityComparer<T>.Default` all say non-null.
  `x?.name` calls through and throws.
- **measured, all targets:** through an interface, `object`, an unconstrained `T`, `T : class` or `T : IFoo`, `==` is a
  reference comparison, so a destroyed `MonoBehaviour` counts as present; interface members that do not touch native
  state still run on it (`x?.Ping()` returns 42), the others throw.
- **measured, Editor against players (751 differing cells):** unassigned serialized fields of built-in types
  (`GameObject`, `Transform`, also in lists and arrays) and `GetComponent<Rigidbody>()` / `GetComponent(typeof(Rigidbody))`
  misses are fake-null objects in every Editor mode (`== null` true, `is null` false) and a genuine `null` in every
  player. For **user** `MonoBehaviour`/`ScriptableObject` types, interfaces and abstract bases, unassigned fields and
  `GetComponent` misses are a genuine `null` everywhere, Editor included. `TryGetComponent` returns false with a null
  `out` everywhere; `GetComponentInChildren`, `GameObject.Find`, `Resources.Load` and `FindFirstObjectByType` misses are
  a genuine `null` everywhere.
- **measured:** the Editor throws `MissingReferenceException`, `UnassignedReferenceException` or
  `MissingComponentException`; players throw a plain `NullReferenceException`, **development players included**. The one
  exception is `destroyCancellationToken` on a destroyed object, which throws `MissingReferenceException` everywhere.
- **measured:** domain reload on or off, Unity 6 or 7, Mono, IL2CPP or CoreCLR, development or release make **no**
  difference (0 cells), except the id API: a dead object's `GetInstanceID()` is 0 in Unity 6 players while Unity 7 keeps
  a non-zero `GetEntityId()`.
- **measured, engine-free detection:** `x is null || x.Equals(null)` is true for every destroyed, unloaded, Editor
  fake-null and genuine null object, and false for live ones, through concrete types, `UnityEngine.Object`, `Component`,
  `MonoBehaviour`, interfaces, `object` and generic `T` (unconstrained, `class`, interface or `UnityEngine.Object`
  constrained). Calling `Equals(null)` only when `T` can hold a Unity object (a per-`T` flag, "L2": a base type whose
  `FullName` is `"UnityEngine.Object"`, or `T` is an interface or `object`) changes no Unity result and works under
  IL2CPP Minimal stripping and on CoreCLR. It protects against user types whose `Equals(null)` throws or returns true
  **only when `T` is the concrete type**: held as `object`, such a type makes L2 throw or report None, and only an
  added runtime-type check ("L3") gives Some (**measured** on plain .NET 9 with the probe's own code,
  `fake-null/results/l2-check.txt`; the Unity runs had probed these types only as their own `T`, a gap the
  cross-verification found). The probe's L3 cache is a static `Dictionary` without locking, so a library needs a
  thread-safe one, or `x is UnityEngine.Object` in source that Unity compiles (**inference**). **cited:** `x.Equals(null)` dispatches to `UnityEngine.Object.Equals(object)` → `CompareBaseObjects` →
  `!IsNativeObjectAlive`, the same test as `==` (README "Implementation", 6000.0 and 7000.0 sources).
- **measured:** liveness changes over time: an object passes every check in the frame of `Destroy(go)` and is dead in
  the next frame. `GetHashCode()` never throws on a destroyed object, so a dead object can stay a dictionary key.

### A2.3 Serialization: what an Inspector-authorable optional must look like

Experiment: [`experiments/serialization/`](experiments/serialization/README.md). Editors 6000.0.85f2, 6000.3.30f1 and
7000.0.0a23; players 6000.0.85f2 IL2CPP (Minimal and High stripping), 7000.0.0a23 IL2CPP (Minimal) and CoreCLR.

**Answer.** A `[Serializable] struct Opt<T> { [SerializeField] bool hasValue; [SerializeField] T value; }` with private,
non-`readonly` fields round-trips on every version and in every player tried, for every `T` tried, and one
`[CustomPropertyDrawer(typeof(Opt<>))]` draws all of them. A `readonly struct`, `readonly` fields, `init` and get-only
auto-properties and positional records are **silently** not serialized. CFE's `Maybe<T>` is a `readonly partial struct`
with `private readonly bool _isValueSet; private readonly T? _value;` (**cited**: CFE v3.7.0,
`CSharpFunctionalExtensions/Maybe/Maybe.cs` lines 14–20), so by the measured rule it cannot be a serialized field. This
experiment measured the rule on look-alike types (`ROpt<T>` and others), not on CFE; the cross-verification ran CFE 3.7.0
itself in the 6000.0.85f2 Editor (absent from the asset, `JsonUtility` gives `{}`) and also showed that a thin wrapper
does serialize: a struct with its own `hasValue`/`value` fields and implicit conversions to and from CFE's `Maybe<T>`,
and an `ISerializationCallbackReceiver` wrapper, both round-tripped through a cold reload and `JsonUtility` (**cited**,
[review 6247437163](https://github.com/kwan3854/Unity-NOPE/pull/132#pullrequestreview-6247437163)). The rule constrains the field type, not who owns `Maybe`.

- **measured, all versions, asset serializer and `JsonUtility`:** `readonly` fields, fields of a `readonly struct`, and
  the backing fields of `{ get; init; }`, `{ get; }` and positional records are never written or read. There is no
  compiler or Console warning; `[SerializeField]` on a `readonly` field is accepted and ignored. A serializable optional
  keeps its immutability in the public API only (private fields, no setters).
- **measured, all versions and players:** `Opt<T>` round-trips for `int`, `float`, `string`, `Vector3`, enums,
  `GameObject`, `ScriptableObject`, `[Serializable]` classes and structs, `Opt<Opt<int>>`, arrays and lists in both
  directions, `AnimationCurve`, nested 11 levels deep, in ScriptableObjects and prefabs, in a second Editor process, and in
  IL2CPP players at Minimal and High stripping without `link.xml`.
- **measured, all versions:** the serializer rewrites the hidden half. None of a class `T` reloads holding a default
  instance, None of an array reloads as `[]`, Some(null string) reloads as Some(""), Some(null object) as an Editor
  fake-null. **Inference:** equality and hashing must ignore `value` when `hasValue` is false, and Some(null) cannot
  survive an asset.
- **measured, all versions:** prefab overrides and multi-object edits address `hasValue` and `value` separately: an
  instance can combine the prefab's `value` with its own `hasValue`. **Inference:** the drawer should write both together.
- **measured, all versions:** `int?`, `Nullable<struct>`, ValueTuple fields, `KeyValuePair` and dictionaries without
  `[SerializeField]` are not serialized and produce no warning. `[SerializeReference]` is the only built-in "absent =
  null" encoding (`rid: -2`); it handles generic classes and loses a boxed `int`.
- **measured, 7000.0.0a23 only:** `[SerializeField] Dictionary<K,V>` is serialized (Editor, IL2CPP and CoreCLR players),
  including `Dictionary<string, Opt<int>>`. Unity 7 assets are not backward compatible for `[SerializeReference]`
  generics: their type strings name `System.Private.CoreLib`, which 6000.0 and 6000.3 treat as missing types.
- **measured:** an engine-free assembly (`noEngineReferences`) can hold a serializable optional only with **public**
  fields, or with private fields behind `#if UNITY_5_3_OR_NEWER [UnityEngine.SerializeField] #endif` in source that Unity
  compiles. A look-alike `UnityEngine.SerializeField` attribute declared in that assembly is ignored. `MakeSerializable`
  (6000.3+) works for classes under `[SerializeReference]` only.
- **measured, all versions:** one open-generic drawer draws every `Opt<T>`, including nested ones and array elements, in
  IMGUI and UI Toolkit. When a package and the user both register a drawer for the same open type, 6000.0/6000.3 used the
  package's and 7000.0.0a23 the user's (**cited**: `ScriptAttributeUtility.cs`, first registered wins in `TypeCache`
  order). **Inference:** a user cannot rely on overriding a package drawer for the open type; a closed-type drawer does
  override it.
- **measured, all versions:** `JsonUtility` never reports a missing or ill-typed member: `{"hasValue":true}` gives
  Some(0), `{"value":7}` gives None(7), wrong types or casing give None(0); `""` and null throw
  `NullReferenceException`.

### A2.4 Lifetimes: what happens to pending awaits

Experiment: [`experiments/lifetimes/`](experiments/lifetimes/README.md). Editors 6000.0.85f2 and 7000.0.0a23 with domain
reload on and off; non-development macOS players 6000.0.85f2 IL2CPP and Mono, 7000.0.0a23 CoreCLR (the 7000.0.0a23 IL2CPP player was not
measured);
UniTask 2.5.10 (Unity 6) and 2.5.11 (Unity 7). Every probe ran twice (`run2`, `run3`); differing cells are only awaits
that race their own clock (web request, scene load, timed delay).

**Answer.** Without a token, every `Awaitable`, UniTask and `Task` await resumes on a destroyed object (only coroutines
stop). `destroyCancellationToken` is reliable only if it was read on the main thread while the object was alive and
before `OnDestroy`, and only for components whose GameObject was active once. `Application.exitCancellationToken` does
nothing for object or scene lifetimes. Unity 7 projects start with domain reload off, which keeps `Task` loops running
from one play session into the next.

Traps (all **measured** on every target unless one is named):
- **Resume on a destroyed object.** After `Destroy`, `DestroyImmediate` or `LoadScene(Single)`, pending awaits without a
  token resume (frame-based ones one frame later) and the next `gameObject` read throws: `MissingReferenceException` in
  the Editor, `NullReferenceException` in non-development players.
- **`destroyCancellationToken` read first inside `OnDestroy` is never cancelled** (`have=True cancelled=False`); read
  first after destruction it throws `MissingReferenceException: DestroyCancellation token should be called atleast once
  before destroying the monobehaviour object`.
- **A component whose GameObject was never active is never cancelled**, and UniTask's `GetCancellationTokenOnDestroy()` on
  that component returns the same token. Only the `GameObject` and `Transform` overloads fire.
- **First read from a worker thread:** the Editor throws `UnityException: OnCancellationTokenCreated can only be called
  from the main thread.`; non-development players allow it.
- **Disabling is not destroying:** `enabled = false` and `SetActive(false)` cancel nothing; coroutines stop silently.
- **Cancellation timing depends on the API:** `Awaitable.NextFrameAsync`/`WaitForSecondsAsync` and
  `UniTask.Delay(cancelImmediately: true)` throw OCE inside `Destroy`, before `OnDestroy`, with the object alive;
  `UniTask.Yield`/`NextFrame`/`Delay`/`ToUniTask` throw one frame later, after `OnDestroy`; `Task.Delay` throws at `+0`
  on Unity 6 and `+1` on Unity 7 CoreCLR.
- **`Awaitable.FromAsyncOperation(op, token)` ignores a token cancelled after the call:** it completes when the
  operation ends, 4 to 236 frames after `Cancel()`, sometimes normally. A token cancelled before the call makes the
  factory throw OCE at once (`lifetimes/README.md`, Awaitable API probes).
- **An `Awaitable` cancelled from another thread continues on that thread** (`ctx=null`).
- **`Awaitable` is single-use and pooled:** a second await throws `InvalidOperationException: Awaitable is in detached
  state`; a kept reference may silently wait for somebody else's operation.
- **Fire-and-forget loses exceptions by return type:** a throwing `async Awaitable` reports nothing anywhere; `async Task`
  reports only to `TaskScheduler.UnobservedTaskException` after a GC; `async void` reports to the Console, including the
  OCE of a normal cancellation; `UniTaskVoid`/`Forget()` report real errors and drop OCE.
- **`Task` loops outlive play mode:** with domain reload on they run in edit mode until the next Enter Play Mode; with it
  off they run through the next session too (`i>=20284` on Unity 6, `i>=19140` on Unity 7).
- **At player `Application.Quit()`, UniTask awaits on the player loop never resume, even with a token**, so their
  `finally` blocks do not run; only `Delay(cancelImmediately: true)` threw.

Guarantees a library can build on (**measured**, every target):
- `destroyCancellationToken`, read early on the main thread, is cancelled on every destruction path measured (`Destroy`,
  `DestroyImmediate`, `Destroy(component)`, `LoadScene(Single)`, `UnloadSceneAsync`, Editor play-mode exit with reload
  on and off, player `Application.Quit()`), synchronously on the main thread, after `OnDisable` and immediately before
  `OnDestroy`, with callbacks in reverse registration order.
- `Awaitable` factories throw OCE synchronously for a pre-cancelled token; cancelling a pending frame or time await runs
  the continuation inline inside `Cancel()`.
- The exit token is cancelled once per play session, before any `OnApplicationQuit` (Editor) or before
  `Application.quitting` (player), and the next session gets a fresh one.
- Coroutines never resume after their MonoBehaviour is destroyed or deactivated.

### A2.5 Unity 7 and the toolchain: language, analyzers, NuGet, reload

Experiments: [`experiments/csharp-language/`](experiments/csharp-language/README.md) and
[`experiments/tooling-and-packages/`](experiments/tooling-and-packages/README.md).

**Answer.** A package that must work on 6000.0 is limited to C# 9 syntax (more with its own `csc.rsp`), a Roslyn 4.3.1
analyzer, and no project-level NuGet. On 7000.0.0a23 everything up to C# 14 compiles and runs, analyzers up to Roslyn
5.6 load, but project-level NuGet DLLs do not load in the Editor. New Unity 7 projects disable domain reload.

Language (**measured**, `csharp-language/results/summary.md`; players run: 6000.0.85f2 IL2CPP and 7000.0.0a23 CoreCLR;
not measured: the 6000.0 Mono, 6000.3 and 7000.0 IL2CPP players, whose builds failed, see below):
- Default language version: C# 9 on 6000.0 and 6000.3 (`-langversion:9.0` in Unity's response file), `latest` = C# 14
  on 7000.0.0a23 (Roslyn 5.6.0, .NET SDK 10.0.303, `net10.0`).
- With `-langversion:preview` in a package's own `csc.rsp`, the Unity 6 compiler (Roslyn 4.3) also accepts C# 10–11
  syntax that needs no runtime support: file-scoped namespaces, global usings, record structs, list patterns, raw string
  literals, required members, `scoped`/ref fields, generic attributes, interpolated string handlers. It rejects C# 12+
  (collection expressions, primary constructors, `params` spans, inline arrays) and features that need runtime support
  (static abstract members, generic math, covariant returns, `AsyncMethodBuilder` on methods).
- 7000.0.0a23 compiles and runs C# 12, 13 and 14: collection expressions, primary constructors, `params` collections and
  spans, extension members (methods, properties, operators, static members), the `field` keyword, null-conditional
  assignment, first-class spans. C# 15 collection-expression arguments and union types compile only at `preview`.
- Interceptors: on 7000.0.0a23 they work only in namespaces listed in `InterceptorsNamespaces`; Unity's defaults are
  `Unity.Burst.Interceptors` and `Microsoft.Extensions.Validation.Generated`, and a package's `csc.rsp` replaces them for
  its assembly (tooling finding 5). On 6000.0.85f2 an interceptor and `[OverloadResolutionPriority]` compile at
  `preview` but have no effect in the Editor ("call was not intercepted", "attribute ignored, picked int";
  `features-6000.0.85f2.tsv`). **Inference:** overload-priority tricks that would avoid CFE-style ambiguous calls
  (GH-23) are available on Unity 7 only.
- **IL2CPP build crashes (measured):** generic attributes (`[Foo<T>]`), which compile at `preview` on 6000.0, crash
  IL2CPP conversion with an `InvalidCastException` on 6000.0 (6000.3 fails with the same error); on 7000.0.0a23 the
  IL2CPP build crashed on an anonymous delegate (`Cannot create a constant value for types of T1`), most likely a lambda
  with a default parameter value (inference, not isolated). Everything else that compiled ran correctly in the 6000.0
  IL2CPP player except interceptors and `[OverloadResolutionPriority]` (32 of 34), and all 85 probes ran correctly in
  the 7000.0 CoreCLR player.
- **Unity 7's C# 14 default is conditional (cited + measured):** Unity's SDK files derive the target framework and
  language version from the project's API compatibility level and fall back to `netstandard2.1` and C# 9.0; a fresh
  project uses `NET`, which gives `net10.0` and C# 14 (measured). A project switched to .NET Standard would probably
  compile packages as C# 9 again (inference, not run). All three manuals still say C# 9.0 (cited).
- **Polyfills (measured):** on 6000.0, two packages that each declare a **public**
  `System.Runtime.CompilerServices.IsExternalInit` break a consumer without its own copy (`CS0518`); internal copies in
  every assembly compile. Nullable annotations are off by default, and UnityEngine is not annotated (0 of 1197
  CoreModule types on 6000.0, 1 of 1217 on 7000.0).
- Runtime APIs that NOPE might use and that only Unity 7 has: `ConfigureAwaitOptions`, `CancellationTokenSource.TryReset`,
  `CancellationToken.UnsafeRegister`, `ExceptionDispatchInfo.SetCurrentStackTrace`, `[StackTraceHidden]`,
  `ArgumentNullException.ThrowIfNull`, `TimeProvider`, pooling `ValueTask` builders.

Analyzers and generators (**measured**, `tooling-and-packages`):
- Roslyn caps: 4.3.x on 6000.0/6000.3, 5.6.x on 7000.0.0a23. One analyzer DLL built against
  `Microsoft.CodeAnalysis.CSharp` 4.3.1 loads on all three Editors, runs both generator kinds, and its generated code
  reaches IL2CPP and CoreCLR players. A newer build is dropped as a whole with only a `CS9057` warning.
- Placement decides reach: an analyzer DLL next to a package's runtime asmdef reaches that assembly and every assembly
  that references it, transitively, including `Assembly-CSharp`; a DLL in a package without an asmdef or in `Assets/`
  reaches every assembly, Unity's packages included (contradicts the manual's description).
- An error-severity diagnostic fails the Editor compile and the player build on both Editors.
- Severity configuration that works on both: `#pragma`, `Assets/Default.ruleset`, a `.ruleset` next to an asmdef,
  `Assets/Default.globalconfig`, `<Name>.globalconfig` next to an asmdef. `.editorconfig` is **ignored** on 6000.0
  (contradicts the manual) and honoured on 7000.0.

NuGet (**measured**, `tooling-and-packages` table 2):
- On both Editors, a UPM package can depend on `org.nuget.csharpfunctionalextensions` 3.7.0 from OpenUPM (with a
  scoped registry in the user's manifest) and call it. On 7000.0.0a23 batch mode logs "Your security settings don't allow
  packages from unrecognized publishers" and still installs.
- On 7000.0.0a23 a project-level `PackageReference` restores and compiles, but the Editor cannot load the DLL
  (`FileNotFoundException`); Unity's `MSBU0006` blocks NuGet packages that reference `UnityEngine`. **Inference:**
  NuGet is not yet a channel for a UPM package's dependencies; an engine-free NOPE core ships as source or as a DLL
  inside the UPM package, and separately on nuget.org for non-Unity users.
- Two packages embedding DLLs with the same name produce no error and one copy wins at random; a source asmdef and a DLL
  with the same assembly name give `CS1704`.

Enter Play Mode defaults (**measured**, `tooling-and-packages` table 3 and `lifetimes` "Fresh-project defaults"):

| Project created by | 6000.0.85f2 | 6000.3.30f1 | 7000.0.0a23 |
|---|---|---|---|
| `-createProject` | domain reload on | on | **off** ("Reload Scene only") |
| Hub templates | 2D, 3D, HDRP: on | 2D: **off**; 3D, HDRP: on | 2D, URP blank: **off** |
| folder without `EditorSettings.asset` | on | not run | **off** |

With reload off, static fields and static events in package assemblies leak across play sessions exactly like
`Assembly-CSharp`'s (2 subscribers in session 2), on both versions. `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`
resets work on both; Unity 7 adds `[AutoStaticsCleanup]` (code-generated reset, needs `partial`) and a statics analyzer
(UAL) that stays silent unless enabled through `.globalconfig` or MSBuild properties.

### A2.6 Console integration: where a double-click lands

Experiment: [`experiments/console-integration/`](experiments/console-integration/README.md). Editors 6000.0.85f2 and
7000.0.0a23 in batch mode (the Console's stored file/line, context id and double-click handler were read through the
Editor's log-entry API; the GUI was not driven); players 6000.0.85f2 IL2CPP, 7000.0.0a23 IL2CPP and CoreCLR, release and
development.

**Answer.** A library can make the double-click open the **user's call site** with public API on both versions:
`[UnityEngine.HideInCallstack]` on **every** library method between the user's code and `Debug.LogError`. It cannot make
the double-click open the line where an `Error` value was **created**, except through internal API; a link in the
message (`<a href="Assets/…" line="N">`) puts the creation site one click away. The `context` argument highlights the
object on every mechanism.

- **measured, both versions:** with every library frame hidden, double-click opens the call site from all five places a
  library can live (Assets, Assets with `-pathmap`, embedded package, `file:` package, package cache). One unhidden helper
  frame sends it back into the library. The per-user "Strip logging callstack" option is not needed for the double-click;
  it only removes hidden frames from the text, and on 7000.0.0a23 it does not remove them (short type names in CoreCLR-format
  traces do not match).
- **measured, both versions:** `[StackTraceHidden]`, `[DebuggerHidden]`, `[DebuggerStepThrough]`, `AggressiveInlining`,
  synthetic frames in the message, an exception with an overridden `StackTrace`, and a custom `ILogHandler` never change
  the double-click target.
- **measured, 6000.0.85f2:** `Debug.LogFormat(LogType, LogOption, …)` resolves to a frame two below its caller, even from
  user code; a library must call `Debug.LogError`/`LogWarning`/`Log`/`LogException` instead.
- **measured:** the creation site is reachable through the internal `Debug.LogCompilerMessage` (exact file and line) or
  `LogEntries.AddMessageWithDoubleClickCallback`, and through an `[OnOpenAsset]` hook with false redirects.
- **measured, players:** IL2CPP (both versions) prints method names without file or line, and library and user frames
  are missing; 7000.0.0a23 CoreCLR **release** players print no stack trace at all for `Debug.LogError`; CoreCLR
  development players print every frame, hidden ones included, without file or line. **Inference:** in a shipped build, a
  creation site recorded in the error value is the only location that survives.
- **measured:** `[CallerFilePath]` is decided when the caller is compiled: an absolute build-machine path for `Assets/`
  code and `file:` packages, `./Library/PackageCache/…` for registry packages. IL2CPP players carry these strings in
  `global-metadata.dat`. Unity passes `/deterministic` but no `-pathmap`. **Inference:** a library should print only the
  file name in players and cannot remove its users' paths from their binaries.
- **measured, Editor, order of magnitude only (machine load):** creating an error with its site from `[Caller*]` costs
  26–64 ns; `new StackTrace(1, true)` 0.06–0.61 ms; `StackTraceUtility.ExtractStackTrace()` 0.05–0.81 ms. The 56 B
  (Editor) and 56–64 B (players) measured for the `[Caller*]` variant are the probe's error object, a `sealed class`
  (`console-integration/src/lib/ProbeLib.cs` line 17), not the capture: the three values are constants written into the
  call site. **Inference:** a struct error would allocate nothing for them; not measured.
  Player time costs were **not measured**: the only player timings were taken under load average > 200 and were
  removed; `console-integration/time-players.sh` reruns them on rebuilt players.

## A3. Implications for NOPE 2.0

### A3.1 Per pain point

"Own it" asks whether a Result/Maybe library is the right place for the fix. "At the source" is what removing the pain
looks like, not a workaround around it. "Bridge on CFE?" asks whether a third-party UPM package on top of CFE 3.7.0 could
deliver the same fix; "no" means the fix needs core types designed for Unity. Everything in the last three columns is
**inference** from the facts named in the "Basis" column.

| Pain | Own it? | At the source | Bridge on CFE? | Basis |
|---|---|---|---|---|
| **P04** async exceptions vanish | **Partly**: for operations that return NOPE types | Failures of NOPE-returning async operations are values, so nothing is thrown into a fire-and-forget method. An analyzer reports an unobserved `Result` or `UniTask<Result<…>>` also through interface calls, where the compiler's `CS4014` is silent (GH-03). One documented `Forget(owner)` for result-returning work sends failures to one hook with the owner as Console context | Yes: analyzers and extensions can target CFE's types | Lifetimes trap "fire-and-forget loses exceptions" (`async Awaitable` reports nothing); analyzers reach `Assembly-CSharp` from a package (A2.5) |
| **P01** fake null | **Yes**, for `Maybe` | `Maybe<T>` built from a `UnityEngine.Object` is None when the object is destroyed or a fake null, on every construction path including the implicit conversion; `HasValue` must check at use time, because an object is alive in the frame of `Destroy` and dead in the next (A2.2), so the same value turns from Some to None and equality and hashing must be defined for that (A3.2 item 2). An analyzer flags `?.`/`??`/`is null` on Unity objects only where NOPE offers the replacement | **No** for the default path, and only for `Maybe`: CFE's constructor tests `value == null` on an unconstrained `T` (**cited** CFE v3.7.0 `Maybe.cs` line 98), a reference check, so `Maybe<GameObject> m = destroyed` has a value; a bridge can add a factory but not change the conversion users write by default | A2.2; CFE source; positioning report section 2.3 (`UnityMaybe.FromUnity` vs CFE's conversion) |
| **P02** async outlives owner | **Partly** | Lifetime helpers that avoid the measured traps: read `destroyCancellationToken` early (the first read inside `OnDestroy` is never cancelled), use the `GameObject` overload for objects that may never be active, and map "owner destroyed" to cancellation, not failure | Yes: helpers need no core type | A2.4 traps and guarantees |
| **P11** stripping and AOT | **Only for NOPE's own code** | No reflection, no `Activator`, no value-type generic virtual methods that need AOT instantiation; test every release on IL2CPP High stripping without `link.xml` | Partly: CFE's own static initialisation failed in stripped Unity 6 Mono players (positioning report), which a bridge cannot fix; Mono is gone in Unity 7 | A2.3 (`Opt<T>` in High-stripping IL2CPP players without `link.xml`); positioning report |
| **P06** asset and scene loading | **As optional adapters** | `ToResult()` for `AsyncOperationHandle`, `AsyncOperation`, scene loads, with typed errors (invalid key, remote failure, cancelled) instead of logs | Yes | EN1-16 (staff: exceptions never bubble up); lifetimes trap "`FromAsyncOperation` ignores the token" |
| **P12** exceptions on IL2CPP/WebGL | **Yes** (the core premise) | Expected failures never throw. `Result.Try`-style wrappers must not be presented as a way to catch bugs: on WebGL's default level null dereferences and out-of-bounds accesses are not catchable | Yes: CFE also returns values | A2.1; WebGL docs |
| **P07** network | **As optional adapters** | `UnityWebRequest` → `Result<Response, NetError>` with `ConnectionError`, `ProtocolError(code)`, `DataProcessingError`, `Cancelled`, `Timeout` as distinct cases | Yes | EN2-01, GH-13, CN-17 |
| **P03** cancellation as exception | **Yes** | Cancellation is an outcome of its own: an async NOPE operation ends as success, failure or cancelled, and OCE is converted once at the boundary, so no `catch … when (!(e is OperationCanceledException))` in user code | **Only if `Result` itself has three states**: CFE's `Result` has two, so a bridge cannot put cancellation inside it without making it a failure; it can carry it on an async outcome type or `(bool IsCanceled, Result<T, E>)`, as `SuppressCancellationThrow` does (A3.2 item 3) | A2.1 (OCE cost through awaits); lifetimes (where OCE lands); JP-02, GH-06 |
| **P15** optional values in the Inspector (6 pages) | **Yes**, as a Unity package | A serializable optional: `[Serializable]`, private non-`readonly` `[SerializeField]` fields, one open-generic drawer, equality that ignores the hidden value, Some(null) normalised to None. If it is NOPE's own `Maybe<T>`, no conversion is needed | **Yes, with a second type**: CFE's `Maybe<T>` is never serialized (`private readonly` fields, **cited**; confirmed on CFE 3.7.0 by the cross-verification), but a thin wrapper with implicit conversions to and from it round-trips (cross-verification, 6000.0.85f2 Editor); the cost is a conversion at each boundary (A3.2 item 1) | A2.3; [review 6247437163](https://github.com/kwan3854/Unity-NOPE/pull/132#pullrequestreview-6247437163) |
| **P16** required Inspector references | **No** (a validation concern, not an optional value) | An analyzer or an `OnValidate`/start-up check that reports unassigned required fields; NOPE's analyzers could include it | Yes | EN1-08, JP-16, TALK-14 |
| **P17** three async models | **No** (do not add a fourth) | Work with UniTask, `Awaitable` and `Task` without hiding their rules; document the `Awaitable` single-use trap | Yes | A2.4 |
| **P14** where did it fail | **Yes**, through `Error` | The `Error` value records its creation site with `[CallerFilePath]`/`[CallerLineNumber]` (nanoseconds; the only location that survives IL2CPP and CoreCLR release players) and prints only the file name in players | Yes with a custom error type in `Result<T, E>`; but CFE's `Result<T>` defaults to `string` errors (**cited**: `ResultT.cs` line 13), so the structured error is not the default path (A3.2 item 4) | A2.6 |
| **P19** no team convention | **Yes** (the product's philosophy) | One documented rule set (errors are values, bugs are exceptions, cancellation is not a failure) enforced by analyzers that ship with the package | Yes: analyzers can target any type | A2.5 (analyzers are feasible on 6000.0 and 7000.0) |
| **P08** platform services | **No** (adapters at most) | Out of scope for the core; per-SDK adapters only where an SDK is ubiquitous | Yes | – |
| **P10** serialization and saves | **As a small adapter** | `JsonUtility`-based parse that returns a failure for `""`, non-objects and parse errors; `JsonUtility` itself cannot report missing members (measured), so validation stays the user's | Yes | A2.3 (`JsonUtility` rows) |
| **P13** log wrappers and Console | **Yes**, for NOPE's own logging | The measured recipe: `[HideInCallstack]` on every library frame, `Debug.LogError(message, context)`, a link to the creation site in the message | Yes | A2.6 |
| **P20** player-facing outcomes | **Partly** | `Error` carries a stable code and category that a central handler can map to UI; the UI stays the game's | Yes with a custom error type | CN-18, EN2-13 |
| **P22** existing libraries do not fit | – | Lessons: no NuGet-only distribution, no string-typed default error, a defined `default(Result)`, no overload sets that become ambiguous with async lambdas (GH-23), Unity null in `Maybe` | – | GH-20 … GH-35 |

### A3.2 The moat question: bridge on CFE, or core types designed for Unity?

**Answer (corrected after the cross-verification): a bridge covers most of the work, an Inspector-serializable optional
included. One core-type difference remains, for `Maybe` only (destroyed objects); one depends on a design choice for
`Result` (a cancelled state); one is an ergonomic default (a structured error).** The first version of this answer
listed four things a bridge "cannot change" and ranked the first one on a merged cluster. The cross-verification
([review 6247437163](https://github.com/kwan3854/Unity-NOPE/pull/132#pullrequestreview-6247437163)) showed that a
bridge can do the first and the fourth, and that the first cluster has 6 pages, not 14.

1. **Inspector serialization (P15, 6 pages): needs a Unity package, not ownership of the core types.** Unity never
   serializes `readonly` fields (**measured**, all versions, asset serializer and `JsonUtility`), and CFE's `Maybe<T>`
   and `Result<T>` are `readonly` structs with `private readonly` fields (**cited**), so CFE's own `Maybe<T>` is never a
   serialized field (confirmed on CFE 3.7.0 by the cross-verification). A thin wrapper is: `SerializableMaybe<T>`
   (`hasValue` and `value` fields, implicit conversions to and from CFE's `Maybe<T>`, an open-generic drawer) and an
   `ISerializationCallbackReceiver` wrapper both round-tripped through a cold reload and `JsonUtility` in the
   6000.0.85f2 Editor (**cited**: measured by the cross-verification, not rerun here). Both follow A2.3's measured rule,
   which also held in IL2CPP High-stripping players; no player run of the wrappers is reported (**inference** that they
   hold there). What owning the type adds is convenience: the field type and the API type are the same, with no
   conversion at each boundary. The cluster has 6 pages; the earlier "14 pages" included the 7 pages of P16 (required
   references, which a `Maybe` field does not address) and JP-34 (not about the Inspector).
2. **Destroyed objects in `Maybe` (P01, 26 pages): the core-type difference that remains, for `Maybe` only.** CFE's
   construction and implicit conversion test reference null (**cited**), so `Maybe<GameObject> m = destroyed` has a value
   on the default path. A bridge can add a factory, an analyzer or a Unity-native `Maybe` next to CFE's, but cannot change
   what CFE's own type does (**inference**). This argues for owning `Maybe`, not `Result`. It has a price the synthesis
   has to accept or reject: liveness changes over time (**measured**: alive in the frame of `Destroy`, dead in the next,
   A2.2). A `Maybe` that checks at use time is not a stable value: the same `Maybe<GameObject>` is Some in one frame and
   None in the next, so `Equals` and `GetHashCode` either ignore liveness (and disagree with `HasValue`) or follow it (and
   a dictionary key or a cached comparison changes under the caller). A `Maybe` that checks only at construction keeps
   value semantics but reports a dead object as present a frame later. The cost of the use-time check (one virtual call
   for a reference `T`) is **not measured**.
3. **Cancellation as an outcome (P03, 14 pages; agreed philosophy "cancellation is not a failure"): a core-type
   difference only if `Result` gets a third state.** If NOPE's `Result` is "success, failure or cancelled", a bridge over
   CFE's two-state `Result` cannot express it without making cancellation a failure or throwing. If cancellation lives at
   the async boundary instead (an async outcome type, or `(bool IsCanceled, Result<T, E>)` as UniTask's
   `SuppressCancellationThrow` returns), a bridge can ship it as well as a core can (**inference**). Research B (#125)
   discusses the cost of a third state for synchronous code (a cancelled case that cannot occur there). Either way the
   measured constraint is where the outcome is produced: UniTask throws a new OCE at every await level (A2.1), so it has
   to be produced where the token is observed (A3.3).
4. **The default error (P14, P19, P20): an ergonomic default-path advantage, not an impossibility.** CFE's everyday
   `Result<T>` uses `string` errors (**cited**). A bridge can ship a struct `Error` with `[CallerFilePath]` and
   `[CallerLineNumber]`, factories that return `Result<T, Error>`, and an analyzer that discourages the string form
   (**inference**). What a core adds is that the string form does not exist: no string-error overloads in IntelliSense,
   examples or habits, and a ready-made default error that is a struct (`Result<T, Error>`, next to the agreed generic
   `Result<T, E>`), so the measured cheap creation site (A2.6) is what users get without choosing it.

What a bridge can do as well as a core: the analyzers (P01, P04, P19), the adapters for Unity APIs (P06, P07, P10), the
lifetime helpers (P02), the Console recipe (P13), the 0 B async pipelines on UniTask (positioning report) and, after
item 1, a serializable optional. **Inference:** these are table stakes; they make NOPE pleasant but do not make it
necessary. The core-type case rests on item 2 for `Maybe`, on item 3 only if the synthesis chooses a three-state
`Result`, and on item 4 as an argument about defaults.

**Option the synthesis has to weigh: split ownership.** Items 1 and 2 concern `Maybe` only; items 3 and 4 concern
`Result` but are a design choice and a default. That leaves an option that neither research A nor research B compared
(both compared an all-new core with a bridge over all of CFE): CFE's `Result` as it is, plus a Unity-native `Maybe`
(Unity-null-aware, serializable), a struct `Error`, analyzers, lifetime helpers and Unity API adapters, shipped as Unity
packages next to CFE. This report does not argue for or against it. Questions it raises for the synthesis: whether NOPE
has to own `Result` at all; how a Unity-native `Maybe` and CFE's `Maybe` would coexist in one code base; whether a
three-state `Result` is wanted (item 3); and how it meets the positioning goal of #45 (measurable reasons to choose
NOPE over CFE).

### A3.3 Constraints the measurements put on the agreed 2.0 decisions

- **Engine-free core (agreed) versus a serializable `Maybe` (P15).** An engine-free assembly can only hold a serializable
  optional with **public** fields, or with private fields behind `#if UNITY_5_3_OR_NEWER [UnityEngine.SerializeField]`
  in **source** that Unity compiles (**measured**). A precompiled engine-free DLL with private fields is expected not to
  serialize (**inference** from the look-alike-attribute row; not measured). **Implication:** ship the core to Unity as
  source inside the UPM package (NuGet gets the same source compiled without the symbol), accept public fields, or keep
  the serializable optional out of the core in a Unity package (A3.2 item 1).
- **Engine-free core versus fake-null detection (P01): no conflict.** `x is null || x.Equals(null)`, called only when
  `T` can hold a Unity object, detects every dead and fake object on all 14 targets without a `UnityEngine` reference
  (**measured**, A2.2). Three design consequences: for an interface or `object` `T` the guard needs a runtime-type check
  (a per-`T` flag lets a user type's bad `Equals(null)` through, **measured**, A2.2), with a thread-safe cache or, in
  Unity-compiled source, `x is UnityEngine.Object`; the check must run at use time, because an object is alive in the
  frame of `Destroy` and dead in the next (**measured**), so a `Maybe` that stores `HasValue` at construction reports a
  dead object as present one frame later, and one that checks at use time is not a stable value (A3.2 item 2); and its
  cost (one virtual call per check on a reference `T`) is **not measured**.
- **Minimum Unity 6000.0 (agreed).** Users' code is compiled as C# 9 unless they change it (**measured**), so the public
  API cannot require C# 10+ at the call site (no collection expressions, no extension members, no
  `[OverloadResolutionPriority]`, which is ignored on 6000.0); the package may use C# 10–11 syntax internally through its
  own `csc.rsp`. Analyzers must be built against Roslyn 4.3.1 or older to load on 6000.x (**measured**; a newer build is dropped
  with only `CS9057`).
- **Analyzers ship with the package (agreed).** Feasible on all three Editors when the analyzer DLL sits next to the
  runtime asmdef (**measured**: it then reaches every referencing assembly, including `Assembly-CSharp`). Default
  severities for users' code cannot be shipped by the package; only `Default.globalconfig` or a ruleset in the user's
  project change them (**measured**).
- **Zero allocation measured on players (agreed).** Values are the only zero-allocation failure path: a returned
  failure allocates 0 B on all four players, a throw 300–2,400 B, a UniTask cancellation about 2–3 kB per 5-level chain
  (**measured**). Performance alone does not decide adoption (maintainer, #121), but the timings make the agreed rule
  "errors are values, bugs are exceptions" cheap to defend: a value costs nanoseconds, a throw microseconds, on every
  runtime including Unity 7.
- **No mutable statics.** New Unity 7 projects (and the 6000.3 2D template) disable domain reload, and package statics
  leak across play sessions (**measured**). Any cache or global hook (for example an unobserved-failure handler) must be
  reset in `SubsystemRegistration` or carry `[AutoStaticsCleanup]` on Unity 7.
- **Cancellation is not a failure (agreed)** is supported by the evidence (P03) and by where OCE lands (A2.4): the same
  `Destroy` gives OCE before `OnDestroy` with `Awaitable`, after it with UniTask's default, and not at all with
  `FromAsyncOperation`, so one conversion point in NOPE is simpler than teaching each rule. Converting at the top removes
  the boilerplate but not the cost: UniTask throws a new OCE at every await level (1.3–9.6 µs each, **measured**), so a
  cheap cancellation outcome has to be produced where the token is observed and carried through NOPE's own operators
  without throwing, as `SuppressCancellationThrow` does at the source (TALK-01).

## What contradicts earlier beliefs

Beliefs held in #121, in the positioning report (#94), in the community evidence, or in Unity's manual, that the
measurements contradict or qualify:

- **"Unity 7 makes exceptions cheap enough"** (the narrowing gap of the positioning report). Unity 7's IL2CPP throws
  2.7–3.8 times faster than Unity 6's, but a throw caught one frame up is still about 2,800x a returned failure, and
  CoreCLR, which exists only for desktop players, is 1,250x (A2.1). The gap narrows; it does not close.
- **Stack-trace log settings do not make exceptions cheaper.** Teams set stack-trace logging to None to make
  `Debug.Log` cheaper (JP-55); `SetStackTraceLogType(None)` changes neither the time nor the allocation of a throw
  (A2.1).
- **"Cancellation through UniTask is cheap because UniTask is allocation-free."** Success paths are 0 B, but a
  cancelled chain throws a new OCE at every await level: 2–3 kB and 8–60 µs for 5 levels (A2.1).
- **"`GetComponent` returns a fake null in the Editor"** (EN1-03, EN1-11, JP-40) holds only for built-in component
  types (`Rigidbody`, `Camera`): for a user `MonoBehaviour` type a miss is a genuine `null` in the Editor too, and every
  player returns a genuine `null` (A2.2).
- **"Development builds behave like the Editor."** Development players throw a plain `NullReferenceException` on dead
  objects, as release players do; only the Editor throws `MissingReferenceException` (A2.2, 14 targets). The lifetimes
  experiment had left this open as an inference.
- **"An engine-free library cannot handle Unity null."** It can: `x is null || x.Equals(null)` detects every dead and
  fake object on every target without a `UnityEngine` reference (A2.2). What a library cannot do is snapshot liveness
  once, and for an interface or `object` `T` it has to check the runtime type before calling `Equals(null)`.
- **"Fake null differs between Mono, IL2CPP and CoreCLR, or with domain reload."** No: 0 differing cells across
  runtimes, configurations, Unity versions and reload settings, apart from the instance-id API (A2.2).
- **"`[HideInCallstack]` does not fix the double-click"** (P13: EN4-02, TALK-27, JP-38). Measured on 6000.0.85f2 and
  7000.0.0a23: with **every** library frame hidden, the double-click opens the call site, with or without "Strip logging
  callstack". The community reports match the case of one unhidden helper frame, which sends the double-click back into
  the library (A2.6). Not verified in the GUI Editor; the stored file and line were read in batch mode.
- **"Unity 7 makes library integration easier through NuGet."** Project-level NuGet restores and compiles on
  7000.0.0a23, but the Editor cannot load the restored DLL (`FileNotFoundException`), and a package's `Build.props` can
  inject a `PackageReference` that the stated policy says is blocked (A2.5). OpenUPM repackages remain the working channel
  on both versions, which agrees with the positioning report.
- **"`destroyCancellationToken` makes lifetime-bound async safe."** It does only when read early on the main thread
  and for objects that were active once; read first in `OnDestroy` it is never cancelled, and a never-activated
  component's token is never cancelled (A2.4). `Awaitable.FromAsyncOperation(op, token)` ignores a token cancelled after
  the call.
- **"Unity's manual describes analyzer scope and `.editorconfig`."** Measured: an analyzer DLL in `Assets/` outside an
  asmdef reaches every assembly, Unity's packages included (the manual says predefined assemblies), and `.editorconfig`
  is ignored on 6000.0 (the manual's example uses it) (A2.5).
- **"Unity 7 only changes the runtime."** New 7000.0.0a23 projects disable domain reload by default (also the 6000.3 2D
  template), so package statics and `Task` loops survive play sessions; this agrees with the positioning report's
  citation of the upgrade guide and is now measured (A2.5, A2.4).
- **"CoreCLR players give better stack traces."** 7000.0.0a23 CoreCLR **release** players print no stack trace for
  `Debug.LogError` at all; development players print every frame without file or line (A2.6).
- **"Unity 7's manual describes its C# setup."** The 6000.0, 6000.3 and 7000.0 manuals all say C# 9.0, and the 7000.0
  manual says .NET Standard 2.1 is the default; a fresh 7000.0.0a23 project compiles packages as C# 14 against
  `net10.0` (A2.5).
- **"A C# feature that compiles in the Unity 6 Editor is safe."** Generic attributes compile at `preview` and crash the
  6000.0 IL2CPP build; interceptors and `[OverloadResolutionPriority]` compile and are silently ignored (A2.5).
- **Unity 7 assets are not backward compatible** for `[SerializeReference]` generic types (type strings name
  `System.Private.CoreLib`); a project that opens assets in both 6000.x and 7000.0 loses those values in 6000.x (A2.3).
- **"Cancellation is not a failure" needs one conversion point**, not a convention: the same `Destroy` gives OCE before
  `OnDestroy` (`Awaitable`, `UniTask.Delay(cancelImmediately)`), after it (UniTask's default), or never
  (`FromAsyncOperation`) (A2.4).
- **"A bridge on CFE cannot give an Inspector-serializable `Maybe`"** (this report's first version, and the moat claim
  built on it). CFE's own `Maybe<T>` is never serialized, but a thin wrapper with implicit conversions to and from it is
  (cross-verification, [review 6247437163](https://github.com/kwan3854/Unity-NOPE/pull/132#pullrequestreview-6247437163)). The claim also rested on a cluster count that merged required references into optional
  values (14 pages instead of 6). Corrected in Summary item 2 and A3.2.

## Not verified, open items

- **WebGL** was not measured (no module installed); A2.1's WebGL part is cited from the manual of each version.
- **Mobile players** (iOS, Android) were not built; IL2CPP facts come from macOS arm64 players.
- **GUI Editor**: Console rows were read in batch mode; the visual Inspector result of the drawers was not inspected
  (drawer calls were).
- **Precompiled engine-free DLL with private fields**: expected not to serialize (inference), not measured.
- **Registry and git installs of an analyzer package**, NuGetForUnity DLLs: not reproduced.
- **A serializable wrapper over CFE's `Maybe<T>`** (A3.2 item 1): measured by the cross-verification in the 6000.0.85f2
  Editor only, one run; not rerun here and not run in a player.
- **Web evidence bias**: distinct pages count how often a problem is written about. Search was topic-directed, so
  clusters compare with each other, not with Unity problems outside failure handling. Korean sources are the smallest
  sample (18 cases). 12 of the pages the cross-verification checked (Unity Discussions, Reddit) refused automated
  access, so those were verified only by the original agents.

**Open questions raised by the cross-verification** ([review 6247437163](https://github.com/kwan3854/Unity-NOPE/pull/132#pullrequestreview-6247437163), section 4; neither research A nor B covers them; listed for
the synthesis, not answered here):
- Split ownership: CFE's `Result` plus a Unity-native `Maybe` and Unity packages (A3.2).
- The costs of NOPE's own features: the use-time liveness check (`x.Equals(null)` and a thread-safe runtime-type cache)
  in hot loops on IL2CPP and CoreCLR; the size of `[CallerFilePath]`/`[CallerMemberName]` strings in
  `global-metadata.dat` and the copy cost of an `Error` struct that carries them; defensive copies of a non-`readonly`
  struct `Maybe` in `readonly` fields and `in` parameters.
- Serializers other than Unity's (Newtonsoft.Json, `System.Text.Json` on Unity 7, MemoryPack, Netcode for GameObjects
  and Mirror): how a struct with private serialized fields behaves there. Not measured.
- Burst: an `Error` with `string` fields cannot enter a Burst job; `Result<T, E>` can only if it has no managed fields
  when `T` and `E` are unmanaged (**inference**, not measured).
- Adoption against no Result library at all: the top pains are handled in the wild with UniTask, analyzers and small
  helpers; the synthesis needs a reason for teams to accept changed signatures.

**Unmeasured** (no data, or the only data was taken under load average > 200 and removed):
- the time cost of fake-null checks, including `x.Equals(null)` (fake-null `bench.sh`, players must be rebuilt);
- the time cost of logging and of capturing a creation site in players (console-integration `time-players.sh`);
- the compile-time cost of shipping analyzers and generators (tooling-and-packages `run-cost.sh`);
- the 7000.0.0a23 IL2CPP player for lifetimes; the 6000.0 Mono, 6000.3 and 7000.0 IL2CPP players for the C# feature
  matrix (builds failed or were dropped after the disk filled up);
- the 6000.3.30f1 IL2CPP exception-cost player (dropped).

**Single-run data** (one run per target; a second run was not made):
- C# language matrix: one run per Editor and player.
- Fake null: one probe run per target, except three release players built and probed twice (identical); the 7000.0.0a23
  IL2CPP release table is from one run.
- Serialization: one run per version, except the two surprises (Unity 7 assets in Unity 6; `[SerializeReference]`
  without `[Serializable]`), which were repeated with identical results.
- Tooling and packages: one run per scenario, except the duplicate-DLL case (three runs) and project NuGet (two).
- Console integration: Editor rows one batch run per version (two for the Editor capture-cost orders of magnitude);
  players three runs each, identical.
- Fake null, `l2-check.txt`: one run on plain .NET 9 (deterministic code, no timing).
- Exception cost: correctness and allocation one run per player; timings three interleaved processes per player, two
  for Mono 6000.0 (A2.1).
- Lifetimes: two runs per target (`run2`, `run3`); differing cells are listed in its README.

## Files

- This report: `docs/design/2.0/research-a-pain-points.md`.
- Web evidence: [`research-a/evidence.jsonl`](research-a/evidence.jsonl) (282 cases, one JSON object per line: id,
  clusters, url, title, site, lang, posted, author, signal, topic, excerpt, excerpt_en, pain, workaround, who, severity,
  verified, notes), [`research-a/evidence.md`](research-a/evidence.md) (tables by cluster),
  [`research-a/search-notes/`](research-a/search-notes/) (queries and coverage per search agent),
  [`research-a/webgl-exceptions-docs.md`](research-a/webgl-exceptions-docs.md) (WebGL and IL2CPP exception settings as
  documented in 2022.3, 6000.0, 6000.3, 6000.6 and 7000.0).
- Experiments: [`experiments/`](experiments/), one directory per A2 item, each with README, scripts, sources and
  `results/`. Generated Unity projects, builds and binaries are git-ignored (`experiments/.gitignore`); every README says
  how to recreate them. No third-party source or binary is committed; UnityCsReference, UniTask and CFE sources were read
  at named tags and are cited by path and line.
