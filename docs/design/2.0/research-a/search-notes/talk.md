# talk.jsonl notes (agent 08: talks, studio and engineer write-ups)

Access date for everything: 2026-12-08. 30 cases, 25 `fetched`, 5 `api`, 0 `snippet-only`.
Previous attempt's saved READMEs (UniTask, R3, MessagePipe, ZLogger, VContainer docs) were read as data and cited by their
public URLs; the VContainer entrypoint page was re-fetched to confirm the docs URL.

## Counts
- Topics: inspector 5, unobserved 4, result-libs 4, team 4, il2cpp-exc 3, fakenull 3, cancel 2, async-model 2, thread 1, services 1, debug 1.
- Distinct authors/organisations (15): Cysharp/neuecc, hadashiA, Jackson Dunstan, Unity Technologies (blog, manual, QA, App UI, UGS),
  Google Firebase, Microsoft (VSTU analyzers), JetBrains (wiki + Rider support community poster), aarthificial, Sirenix,
  git-amend (adammyhre), Lachee, Sentry blog, Seriously Digital Entertainment (Unite 2019 speaker), RE-SS3D project.
- Cysharp/neuecc/hadashiA design cases: TALK-01, 02, 03, 04, 10, 22, 25 (7).
- Measured numbers: TALK-05 (Dunstan: throw 7881 ms vs no-op 4 ms over 10M; Either vs error code vs exception),
  TALK-11 (Unity QA: 10k throws 730-2000 ms on IL2CPP vs 50-150 ms expected), TALK-26 (null compare: 13 ms native,
  585 ms Editor GameObject, 32 ms Android IL2CPP). TALK-07 has estimates only (1-100 ns per call, read from generated C++).

## Patterns noticed
1. **Every framework ships its own global error sink whose default is "log it".** UniTaskScheduler.UnobservedTaskException
   (TALK-02), R3 ObservableSystem.RegisterUnhandledExceptionHandler (TALK-03), VContainer RegisterEntryPointExceptionHandler
   (TALK-04, and registering one turns default logging off), MessagePipe filters (TALK-22). The policies conflict: R3 resumes
   after an error by default, MessagePipe stops the remaining subscribers.
2. **Cancellation is an exception, and the library authors already add result-shaped escape hatches for it.** UniTask
   `SuppressCancellationThrow` returns `(bool IsCanceled, T Result)` (TALK-01); R3 replaces OnError with
   `OnCompleted(Result)` where Result is `Success | Failure(Exception)` (TALK-03). neuecc's 2019 deck explains why the
   exception design was chosen: user code never polls the token, but every catch needs an OperationCanceledException filter (TALK-25).
3. **Exceptions are expensive in ways that only show up in builds.** 246x throw cost (TALK-05), IL2CPP stack-trace
   symbolication fixed only in Unity 6 with Won't Fix on 2021.3/2022.3 (TALK-11), per-method static-init cost of code that
   *can* throw (TALK-07), bounds/null checks in tight loops (TALK-08). Yet Unity's own manual teaches try/catch around a
   missing Inspector reference (TALK-29).
4. **Home-made Result/Either types exist but their authors find the ergonomics lacking.** Dunstan's Either (2016): cheap
   (about 2.4x an error code), but the lambda `Match` costs 4-5x (TALK-05/06). Lachee (2024) regrets implicit casts that
   "throw later" and considers Go-style tuples (TALK-21). git-amend's 868-star utility library has no Result type at all,
   only `OrNull` and an `async void Forget` that does `throw exception;` (TALK-20).
5. **Optional values in the Inspector are reinvented with the same bool+value shape**: aarthificial gist and its forks
   (TALK-16), and inside Unity's own App UI package (TALK-17: stale value still serialized behind IsSet).
6. **Tool vendors build guards for fake null and missing references**: JetBrains inspections (TALK-15), Microsoft
   suppressors (TALK-14), and Sirenix's paid Odin Validator (TALK-18). Microsoft's USP0016 suppresses CS8618 on serialized
   fields and Awake-assigned fields, so nullable reference types say nothing about the fields most likely to be null.
7. **Team conventions are fail-soft.** SS3D: "Avoid throwing exceptions. Instead log and error" + return null (TALK-28).
   neuecc's deck: for unrecoverable errors, show a dialog and return to the title screen (TALK-25). Dunstan argues the opposite for
   bugs: break, log and crash-dump (TALK-12). Crash reporters count Unity uncaught exceptions as non-fatal unless told
   otherwise (TALK-13). UGS tells you to branch on error codes, then its own sample rethrows a bare Exception (TALK-19).
8. **Unity's own async/best-practice docs say nothing about failure.** The Awaitable intro and examples pages (TALK-09) and
   the 2026 best-practices page (TALK-30) do not cover exceptions, OperationCanceledException or destroyCancellationToken.
   They only cover pooling ("never safe to await more than once") and thread safety.

## Searched, found little or nothing (absence)
- **Studio engineering blogs** (Supercell, King, Rovio, Wooga, Hutch, Space Ape, Scopely, Voodoo etc.): one targeted search
  returned only Unity service docs. Riot's LoR tech blog post (technology.riotgames.com/node/103) timed out (504). No studio
  post-mortem about a swallowed error or missing null check was found.
- **GDC Vault**: no Unity error-handling talk surfaced. The only Unity talk deck with error/lifetime content I could read is Unite
  Copenhagen 2019 (TALK-24).
- **git-amend / Tarodev**: neither has a Result/Option write-up (git-amend repo list and Unity-Utils tree checked). I did not
  search Infallible Code, Game Dev Guru, Bronson Zgeb, Catlike Coding or Jason Storey separately, for lack of budget.
- **Sebastian Schöner**: blog index has no posts on exceptions or null checks; "Ilumina" (2026-11, IL2CPP replacement)
  does not discuss exception cost.
- **Jackson Dunstan "Three IL2CPP Optimizations"** (articles/4533, 2018-01): no null-check timings. It shows `NullCheck(L_0)` and
  `[Il2CppSetOption(Option.NullChecks, false)]`, and says the result is a crash instead of an NRE, "probably just as bad as a crash
  anyhow". It is not a separate case because it adds no new author.
- **ZLogger**: the README Unity section and the v2 architecture post (read via Medium RSS) are about throughput and allocations.
  Neither covers call stacks, Console double-click, or tracing a failure back to its source.
- **Unity e-books** ("C# style guide", "Unity for large teams", profiling guide): search did not surface error-handling
  content. Not opened.
- **Microsoft docs on Unity async** (.NET blog / Mixed Reality): not reached within budget.

## Leads not followed
- neuecc Medium posts are blocked (403 for WebFetch and curl, `?format=json` too; web.archive.org cannot be fetched):
  "UniTask v2 - Zero Allocation async/await for Unity" (neuecc.medium.com/...-1aa9c96aa7dd),
  "Patterns & Practices for efficiently handling C# async/await cancel processing and timeouts" (...-b419ce5f69a4, 2022-08).
  Need a real browser. The Japanese R3 announcement is at https://neue.cc/2024/02/27_R3.html (not read).
- Speaker Deck "Lessons from automating crash handling at Unity" (speakerdeck.com/k04a/...).
- Jackson Dunstan articles/4702 (IL2CPP codegen for try/catch with exception filters) and Part 2 of "Handling Errors Without Exceptions".
- Unity Issue Tracker: "IL2CPP player crashes when dividing by zero even if the DivideByZeroException handled in a try block"
  and "Code runs slower when using a cached exception instance" — both old slugs 404 after the tracker migration.
- Rider issue RIDER-79739 "Improve null comparison handling with Unity objects" (from TALK-26).
- Bugnet blog "exception handling best practices in unity"; Firebase "Crashlytics and Unity, Part 1" (Medium, likely blocked);
  Unity "Bugs Automation" e-book PDF; Odin tracker #663 (validator does not stop the build).
- Unity App UI `Optional<T>` / `OptionalValuePropertyDrawer` (1.x) and DigitalTwins `Optional<T>` pages (titles only).
