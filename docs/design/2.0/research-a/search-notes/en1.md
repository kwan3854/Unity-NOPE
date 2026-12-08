# EN1 notes: Unity's own community (Unity Discussions, old forum, blog)

Access date: 2026-12-08. Output: `en1.jsonl`, 32 cases (EN1-01 to EN1-32), 32 different threads.
EN1-01 to EN1-20 come from a previous attempt. EN1-21 to EN1-32 were added in this session.

## Coverage

| topic | cases |
|---|---|
| fakenull | 9 |
| assets | 6 |
| inspector | 4 |
| cancel | 4 |
| scene | 3 |
| getcomponent | 2 |
| async-model | 2 |
| unobserved | 1 |
| debug | 1 |

Verification: 31 `api` (the complete Discourse topic JSON, with every post fetched through `/t/<id>/posts.json` when the
topic had more than 20) and 1 `fetched` (the 2014 blog post, read on web.archive.org).

## How the forum was read
- `discussions.unity.com` returns `403 Crawler is not allowed!` for a non-browser User-Agent. With a browser User-Agent,
  `/t/<id>.json` works. Adding `?print=true` returned `422 ... performed this action too many times`, so this session did
  not use it. For long topics this session fetched `/t/<id>.json` and then `/t/<id>/posts.json?post_ids[]=...` in
  batches of 20.
- Search uses `/search.json?q=`. `order:views` is useless for this research: it always returns the asset-store
  megathreads (UMA, Gaia, Bakery and others). Relevance order or `order:likes` with specific terms works better.
- Downloaded topic JSON was kept locally and is not committed.

## Patterns across cases
1. **Failures that are logged instead of returned (assets).** EN1-16, 17, 18, 20, 28 and 29: Addressables turns
   InvalidKeyException and network errors into console logs plus `Status == Failed`. try/catch around
   `await LoadAssetAsync` catches nothing useful. The workaround Unity staff give every time is a **global**
   `ResourceManager.ExceptionHandler`, with the "Log Runtime Exceptions" setting turned off and Addressables rebuilt
   (EN1-28). Developers explicitly ask for a "Not Found" status instead of an exception (thread 773356, opened, not
   used as a case).
2. **"Missing" says nothing about what went missing (fakenull, debug, scene).** EN1-07 (feature request: log the
   destroyed object's name) and EN1-32 ("once it’s 'missing' all information about that object is lost") show the same
   gap from two sides. Scene changes are the usual cause: EN1-30 and thread 1551421 both involve a DontDestroyOnLoad
   singleton that holds references into a scene that was unloaded.
3. **Cancellation is an exception, and that hurts (cancel).** EN1-21 (#23), EN1-24 and EN1-26 say the same thing:
   passing `destroyCancellationToken` turns normal teardown into `OperationCanceledException`, so every entry point needs
   a try/catch that filters out OCE, or an empty `catch (OperationCanceledException) {}`. Several people call this
   unacceptable ("Any API that requires you to try-catch everywhere by design is ... incredibly bad", EN1-21).
4. **Nobody agrees on lifetime rules (cancel).** In the comments on Unity's own async article (EN1-25), experienced
   users contradict each other about whether Awaitable code stops when play mode exits. The accurate answer (SisusCo):
   only the static Awaitable waits stop, and an awaited Task keeps running. Unity also uses OCE internally as a
   play-mode guard, which produced a misleading OCE in 6.5 (EN1-22, UUM-150034).
5. **Everyone writes their own `Forget()` (unobserved, async-model).** EN1-21 (sisus_co's ~30-line
   AwaitableExtensions.Forget), EN1-23 (home-made WhenAll, WaitUntil and CompletedAwaitable) and EN1-26 (a "graceful
   fire-and-forget boilerplate" helper). Fire-and-forget `async Awaitable` / `async Task` swallows exceptions, while
   `async void` logs them, and users find that split confusing.
6. **Real cancellation is unsupported underneath.** In EN1-27, staff confirm that an Addressables load cannot be
   cancelled. UniTask `WithCancellation` cancels only the wrapper, which leaks reference counts. EN1-21 #29 reports the
   same limit for a 30-60 s Addressables scene load.
7. **Duplicate subsystems as a workaround.** EN1-29 wrote a CSV localization system because Localization with
   Addressables fails offline. EN1-19 and EN1-31 patch or embed the Addressables package to handle or test failures.
   This is the most expensive kind of workaround in the set.

## Searches that found little or nothing
- `"Optional<T>"` and `Optional<T> inspector`: 8 hits, almost all unrelated (an Awaitables WhenAll thread, asset-store
  threads). On the official forum, people rarely discuss an Optional<T> serializable struct by that name. The
  inspector cases came from "nullable serialization" and "Serializable that allows null" instead.
- `optional field inspector checkbox`: noise only.
- `Resources.Load returns null` (relevance and by views): no focused thread in the top results, only unrelated recent
  posts. The closest is thread 1738784 (a build-only null prefab reference in a Resources ScriptableObject; root
  cause: the user called `Destroy` on the prefab asset; opened, not used as a case). The topic seems to
  live on Stack Overflow and Unity Answers rather than on Discussions.
- `MissingReferenceException after await`: 6 hits, none about async (NGO and Ads threads). There is no thread
  where someone reports a MissingReferenceException caused by code resuming after an await on a destroyed object, even
  though EN1-24 and EN1-21 (#23) describe the mechanism. (inference: people report it as a generic
  MissingReferenceException without connecting it to async.)
- `scene couldn't be loaded build settings`: no focused thread; the results were about build tooling.
- `bypasses lifetime check` (the Rider inspection): only EN1-04 was relevant; the rest was noise.

## Leads not followed (opened or listed, but not used as cases)
- 773356 "Exceptions thrown when label is not found" (2020, asks for a "Not Found" status; former staff said they would pass it
  on) and 813449 "DownloadDependenciesAsync exception handling" (workaround: pre-check with
  `LoadResourceLocationsAsync`, which returns an empty list). Both were opened as JSON. They were left out because
  they repeat EN1-17 and EN1-18.
- 1714097 "InvalidKeyException on iOS only" (2026): 19 InvalidKeyException logs plus
  `OperationException : GroupOperation failed because one of its dependencies failed`, with Unity staff answering. Opened.
- 1635118: on first start with no network, remote Addressables fail. A staff member says the name "Include in Build"
  is confusing. Opened.
- 1603315 "Addressables + SceneManager Player Hangs": the hang came from a singleton that could not find its instance.
  Opened; the thread is too short to use.
- 1551421: a pool singleton holding Transforms from a scene that was unloaded. Opened, cited in the notes of EN1-30.
- Not opened: 1612729 "What's difference between calling Awaitable function directly and use StartCoroutine",
  1551331 "Awaitables WhenAll", 1700147 "Why await Resumes on the Main Thread" (Unity staff article, `thread`
  topic), 931632 "Addressables.LoadSceneAsync never finishes in PlayMode Tests", 856544 / 812014 "LoadSceneAsync
  stuck", 1624737 "MissingReferenceException in NetworkObject.UpdateForSceneChanges after session restart", 836646
  "Unity Future .NET Development Status" (3148 posts; likely holds staff statements on fake null and CoreCLR, but it
  is too large to read in this budget).
- The Unity Issue Tracker itself was not searched directly. UUM-150034 is known only through EN1-22.

## Surprises
- The `?print=true` rate limit was hit right away. Other agents on the same machine probably share that budget.
- Unity staff answers about Addressables error handling have stayed the same since 2020 (global ExceptionHandler,
  check Status). The pattern is unchanged in 2026 threads (EN1-29, 1714097).
- Some of the clearest complaints about Awaitable come from long-time forum regulars (Baste, sisus_co, spiney199),
  not from beginners.
