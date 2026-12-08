# EN2 notes: English, Stack Overflow / Game Dev SE / Reddit (access date 2026-12-08)

42 cases in `en2.jsonl`, 42 distinct threads. All are `verified: api`: Stack Exchange API, or the arctic-shift Reddit archive API for Reddit.
By topic: team 9, services 8, net 7, save 7, result-libs 5, async-model 3, unobserved 2, assets 1.
By site: Stack Overflow 31, Game Dev SE 2, r/Unity3D 6, r/gamedev 2, r/csharp 1.

## Access
- **Stack Exchange API** (no key) worked the whole time. It was used for `search/advanced` (with `q=` and `title=`) and for `questions/<id>?filter=withbody` plus `/answers`. Searching with `q=` and the `unity-game-engine` tag gives noisy results; `title=` phrase search was more precise.
- **Reddit:**
  - `old.reddit.com/.../search.json` returned an HTML block page, and `www.reddit.com/...json` returned 403.
  - WebSearch refuses reddit.com as a domain, and pullpush.io timed out.
  - **The fallback that worked** was the arctic-shift Reddit archive API (`arctic-shift.photon-reddit.com/api/posts/search`, `posts/ids`, `comments/search`). On large subs, title search times out unless you pass `after`/`before`, and the API rate-limits hard ("Timeout. Maybe slow down a bit"). For full-text `query=` searches, only rare single tokens work (for example "monad"); common words just return the latest posts.
  - Reddit URLs in the file are the canonical permalinks that the archive returned. Vote counts are the archive's snapshot.

## Patterns across cases
1. **"My try/catch catches nothing."** The engine or SDK reports a failure through a log line, a callback, a null return, or a faulted Task, not an exception. People wrap the call in try/catch and nothing happens:
   - Firebase Storage (EN2-05)
   - UNet timeout (EN2-17)
   - corrupt AssetBundle (EN2-32)
   - Firebase swallowing an NRE inside a continuation (EN2-25)
   - WWW never completing while offline (EN2-23)
   - a coroutine killed with no `finally` (EN2-36)

   This was the most common shape in my results.
2. **The error doesn't say why it failed.** IAP "not initialized correctly" or "Received 0 products", where the cause was tax, bank or bundle-ID setup (EN2-08, EN2-40). A Game Center bool that reports success from cached credentials (EN2-22). The Facebook SDK returning a bare "403 Forbidden" string (EN2-12). A `ProtocolError` with no detail (EN2-37). WebGL "Generic/unknown HTTP error", code 0 (EN2-02). Developers then guess at the cause in the answers.
3. **Serialization fails silently with defaults.** JsonUtility returning `{}` (EN2-04, 81k views), dropping `decimal` fields (EN2-38), and not handling top-level arrays or dictionaries (EN2-03, 300k views). PlayerPrefs values lost on device (EN2-34). Save-not-found treated as a new player after an app update (EN2-33). A corrupt save that hangs the game (EN2-06).
4. **Works in the Editor, fails on device or in the build.** EN2-02 (WebGL), EN2-07 (IL2CPP Newtonsoft stripping), EN2-23, EN2-34, EN2-40, EN2-42.
5. **People reinvent Result types by hand without naming them:**
   - `bool X(out ErrorInfo)` (EN2-10)
   - coroutines with an `Action<int>` callback carrying magic status codes (EN2-14)
   - an `APIException` hierarchy built from `UnityWebRequest.Result` (EN2-24)
   - a home-made `Option<T>` "that I find myself adding to all my projects" (EN2-29)
   - an `AggregateException` reused for form validation (EN2-18)
   - `TaskCompletionSource.SetException(new Exception("Failed"))` bridging an enum callback (EN2-39)
6. **Objections to Result/Option types:**
   - "JavaScriptification" and "keep these in the web-domain" (EN2-11, replies to NOPE 1.x's own launch post)
   - "Results bubbling up through the layers with a check at each, is where we were 30 years ago" (EN2-27)
   - "C# just wasn't built that way" (EN2-27)
   - every boundary needs a try/catch to convert exceptions, "and you're probably going to miss a few" (EN2-27)
   - for game code, people prefer assertions over exceptions, and exceptions are seen as hard to strip from release builds (EN2-30)
7. **Fake null is a concrete technical problem for Option libraries.** LanguageExt's `ReferenceEquals` checks and a Unity-specific `Option<T>` using `is null` both get destroyed `UnityEngine.Object`s wrong (EN2-29).
8. **Teams disagree on crash-or-continue,** and there is no shared convention:
   - EN2-28, EN2-31, EN2-41 (DMGregory: "ensure it doesn't happen by construction"; another answer: "Players overwhelmingly prefer a crash to a corrupted save")
   - EN2-09 (a solo dev resets to the login screen on any backend error)
   - EN2-13 (player-facing error codes such as F204; no answers in 10 years)
9. **Crash and error reporting runs on log strings.** `Application.logMessageReceived` is the only global hook (EN2-16, EN2-19). Crashlytics counts Unity's unhandled exceptions as non-fatal (EN2-26).

## Searched and found little or nothing (absence)
- **Named Result libraries in Unity contexts:**
  - On SO, `unity CSharpFunctionalExtensions`, `unity LanguageExt` and `unity OneOf` returned 0 relevant hits.
  - In r/Unity3D, a full-text search for `CSharpFunctionalExtensions` returned 0 posts. `OneOf` returned 0.
  - `FluentResults`, `ErrorOr` and `Either` timed out on the archive, so they are unknown, not zero.
  - The only Unity Reddit threads about Option/Result types I found were a home-made `Option<T>` package (EN2-29) and NOPE's own launch post (EN2-11).
- **"Exceptions are slow in Unity/IL2CPP" as its own debate:** I found no dedicated SO or Game Dev SE question. The claim only appears in passing inside other threads (EN2-10, EN2-28, EN2-31).
- **The compiler error "Cannot yield a value in the body of a try block"** under the unity tag returned 0 results. The coroutine try/catch limitation shows up in prose instead (EN2-35, EN2-36).
- **Specific `PurchaseFailureReason` / `OnPurchaseFailed` threads:** almost nothing. IAP threads are about initialization and store-side setup, not failure-reason handling. The SO searches `PlayerPrefs corrupted` and `OnPurchaseFailed Unity DuplicateTransaction` returned 0.
- **r/Unity2D:** the archive timed out, so I have no cases from it.
- **No Reddit thread** asking "how do you handle errors in your game" turned up beyond EN2-09 and EN2-28. Low engagement overall: error handling threads on Reddit get 1 to 15 comments.

## Leads not followed (no time, or the archive timed out)
- **SO:**
  - 24351155 "Unity check internet connection availability" (30k views)
  - 54097135 "can only be called from the main thread inside ContinueWith" (9.3k views; `thread` topic)
  - 30606957 "Catching Exceptions in Unity" (8k views)
  - 71292737 "Rewarded Ads give multiple rewards instead of one"
  - 76757171 "Rewarded ads … failing to load now"
  - 32203101 "Refactoring code to exclude try catch scenarios"
- **r/csharp:**
  - 1i1zqs6 "Exception handling design and alternatives to the Result pattern" (45 comments)
  - 1euyovf "Result Pattern with discriminated union types (OneOf)"
  - 1cczhj1 "Result pattern & DDD - Bloating of code" (same OP as EN2-27, so not counted)
- **r/Unity3D:**
  - 18n647d "WebGL build does not work unless I enable Exceptions?"
  - xeshen "Compiled app (.apk) throws Exceptions, but there are no Exceptions when testing in Play Mode?"
  - 1c8z779 "Should I put assertions in UNITY_EDITOR only?"
  - ftbopu "What's the deal with JsonUtility?"
  - wz7mx0 "UnityWebRequest suddenly returns 040"
- **r/gamedev:** ibfrxe "Updated our in-game reporting system for Unity devs. Added automated reports on exceptions…"
- **Game Dev SE:** 114891 "How do I make Unity halt on exceptions?" (10k views; `debug` topic)

## Caveats
- EN2-11 is the NOPE maintainer's own 1.x launch post. It is included for the reactions, which are both negative and positive.
- EN2-27 is a general .NET thread, not about Unity.
- EN2-33 and EN2-19 share an SO handle (Tavados). They are different threads on different topics.
- Several high-view SO threads are old (2013 to 2017). Where it matters, the notes say whether newer APIs (the `UnityWebRequest.result` enum, the timeout property) changed the situation.
