# gh.jsonl notes (GitHub issues, research A, #121)

Access date 2026-12-08. All 50 cases were read through `gh api` (issue body and comments), so every case is `verified: api`.
GH-01 to GH-35 come from the first attempt; GH-36 to GH-50 come from this continuation.

## Totals

- 50 cases from 15 repositories.
- By topic: result-libs 14, unobserved 13, cancel 7, stripping 4, debug 3, il2cpp-exc 2, async-model 2, thread 2, net 1, assets 1, scene 1.
- By repository: UniTask 17, R3 5, CSharpFunctionalExtensions 5, language-ext 5, error-or 3, UniRx 2, OneOf 2, VContainer 2, firebase/quickstart-unity 2, netcode.gameobjects 2, FluentResults 1, Newtonsoft.Json-for-Unity 1, Addressables-Sample 1, Mirror 1, MemoryPack 1.

## Searches that came up empty or thin (continuation only)

The first attempt left no record of its empty searches.

- `dotnet/runtime`: "Unity IL2CPP exception" returned 0 issues. Unity runtime problems are not discussed in that repository.
- `modesttree/Zenject`: "async exception" returned 0. "cancel" returned only #153 "Async Support for bindings" (0 comments) and the UPM thread. Zenject issues do not discuss async error handling.
- `Cysharp/MessagePipe`: "cancel" and "exception" returned only interprocess and DI-scope issues. Nothing on cancellation semantics or lost handler exceptions, apart from the iOS stripping case filed on VContainer (GH-37).
- `hadashiA/VContainer`: "cancellation" returned nothing on token semantics. The relevant VContainer pain is lost IL2CPP stack traces (GH-36) and stripping (GH-37).
- `Cysharp/R3`: "cancellation token destroy" returned 0. Lifetime is handled with `AddTo` and is not debated in issues. R3's error discussion centres on OnErrorResume versus the Result failure channel.
- `Unity-Technologies/com.unity.netcode.gameobjects`: "async exception swallowed" and "swallowed" returned 0. "silently" returned spawn and serialization bugs.
- `MirrorNetworking/Mirror`: "async await exception" returned 0.
- `Cysharp/ZLogger`: only formatting and flush bugs, nothing about error modelling.
- Not searched:
  - `Unity-Technologies/UnityCsReference` and `googlesamples/unity-jar-resolver`, for budget reasons. Both were marked optional in the brief.
  - `kwan3854/Unity-NOPE`, which the brief excludes.
- The GitHub search API hit its rate limit once (HTTP 403, 30 requests per minute, shared with parallel agents). The limit reset within a minute. The core API was not affected.

## Patterns across cases

1. **Cancellation-as-exception fails in four distinct ways.**
   - Noise and boilerplate (GH-06, UniTask #163 "Need help understanding OperationCanceledException").
   - The exception is thrown but means something else: R3 treats an HttpClient timeout `TaskCanceledException` as its own cancellation, and the stream dies silently (GH-41).
   - No exception at all: an already-cancelled token makes an await hang forever and skip `Dispose` (GH-38), and cancelled tasks stay pending (GH-40).
   - Teardown order: cancellation fires `finally` cleanup after the objects are already destroyed (GH-39). The same lifetime problem shows up in NGO at quit (GH-48).

   UniTask's maintainer says threading tokens through calls is the required discipline (GH-01). Users answer with home-made wrappers (GH-06, GH-40 linked-token boilerplate).
2. **Library-level `catch` blocks turn user bugs into silence.**
   - Mirror's TransportReceive try/catch (GH-47).
   - Unity's own PAD build processor (GH-46: "broken build ... and no indication as to why").
   - Firebase `ContinueWith`, where the exception lands in an unobserved Task (GH-44).
   - R3 SelectAwait (GH-17, GH-41) and FromAsync (GH-15).

   The common shape: a failure turns into a partial success or no output at all.
3. **Build-only failures carry misleading or empty diagnostics.**
   - VContainer shows only `LifetimeScope.Awake()` in the IL2CPP trace (GH-36).
   - Stripping surfaces as "is not assignable from" (GH-37).
   - Newtonsoft reports `on type '' failed`, and the maintainer says the needed link.xml entry cannot be read from the trace (GH-45).
   - A NuGet DLL works in the editor and throws an AOT error on device (GH-50).

   These failures cost days. GH-43 ("took our team a week ... missed our production deadline") is about thread affinity, but it has the same character.
4. **Thread affinity of SDK callbacks is an implicit contract.** Firebase moved `ContinueWith` off the main thread when Unity moved to .NET 4, and called the old behaviour "a quirk" (GH-43, GH-44). The fix is a vendor-specific `ContinueWithOnMainThread`.
5. **Diagnostics code fails too.** NGO added a warning log that dereferenced a failed object and turned a soft failure into an NRE (GH-49). The same Unity staff comment mentions an earlier "RPC silently failing" report that started a logging-improvement pass.
6. **Result libraries rarely mention Unity.** When they do (first-attempt cases GH-25 to GH-30), the topic is the netstandard target, DLL size or IL2CPP constructor stripping, never API design. MemoryPack's answer, "share code instead of dll" (GH-50), suggests that a library meant to be shared between server and client must ship in source form for Unity (inference).

## Leads not followed (all found in search results, not opened unless noted)

- UniTask #742 (2026-11, 0 comments): `SuppressCancellationThrow()` skips `GetResult()` on completed paths and leaks pooled sources. I opened the body but did not record it as a case; it is a perf/pooling bug.
- UniTask #526: DOTween cancellation not caught as an OperationCanceledException, with the wrong value when suppressed. UniTask #618: SuppressCancellationThrow does not work in the DOTween plugins. UniTask #211: "UniTask cancellation doesn't work".
- R3 #192 "OnErrorResume did not work as expectation", R3 #316 "OnErrorResumeAsFailure does not work on SubscribeAwait", R3 #401 "SelectMany drops an inner failure".
- firebase/quickstart-unity #181 (28 comments): main-thread errors and freezing on Android IL2CPP. #918 (32 comments): Firestore SetAsync fails indefinitely without logging. #759: adding snapshot children to a list silently fails.
- Newtonsoft.Json-for-Unity #77: ExecutionEngineException deserializing an array of struct. #132 (9 comments): "This package still won't work on unity (IL2CPP builds)".
- VContainer #584: Awaitable support for IStartable (async-model). VContainer #765: the entry-point exception handler is silently ignored depending on registration order (fixed in v1.19.0). I opened #765 but did not record it.
- MemoryPack #34: List/Dictionary serialization fails on Unity IL2CPP. ZLogger #237: permanent log loss after an ArgumentOutOfRangeException in Flush.
- Addressables-Sample #66 (6 comments): "Attempting to use an invalid operation handle" with Play Asset Delivery.
- The earlier NGO issue about an RPC silently failing, by the GH-49 reporter. The author search was blocked by the rate limit.
