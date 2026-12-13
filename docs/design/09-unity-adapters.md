# 9. Unity adapters: `UnityWebRequest` and `JsonUtility` as `Result`

Issue #147, part of #145 (three items of the 2.0 research brought into 1.x as non-breaking additions). Pains P07
(network, 15 pages) and P10 (save/JSON, 11 pages) of [research A](2.0/research-a-pain-points.md).
Starting point, on the branch `design/2.0-synthesis`: `docs/design/2.0/prototypes/src/Nope.Unity/UnityOperations.cs` and synthesis sections 5.2 and 5.3,
written for 2.0 types and adapted here to 1.x.

Status: **proposal**, implemented in the same pull request.

## 9.1 The API

```csharp
namespace NOPE.Runtime.UnityKit        // in the NOPE.Runtime assembly (see 9.5)
{
    // Every build.
    public enum NopeErrorKind { None = 0, ConnectionError = 1, ProtocolError = 2, DataProcessingError = 3, EmptyJson = 4, InvalidJson = 5 }

    public readonly struct NopeError : IEquatable<NopeError>
    {
        public NopeError(NopeErrorKind kind, string message, long responseCode = 0);
        public NopeErrorKind Kind { get; }
        public string Message { get; }          // Unity's text: UnityWebRequest.error, or the ArgumentException of JsonUtility
        public long ResponseCode { get; }       // UnityWebRequest.responseCode for a web failure, 0 otherwise
        // Equals(NopeError), Equals(object), GetHashCode(), ToString(), ==, !=
    }

    // When the built-in module com.unity.modules.jsonserialize is present (it is by default).
    public static class NopeJson
    {
        public static Result<T, NopeError> FromJson<T>(string json);
        public static Result<T, NopeError> FromJsonOverwrite<T>(string json, T objectToOverwrite) where T : class;
    }

    // When the built-in module com.unity.modules.unitywebrequest is present (it is by default).
    public static partial class NopeWebRequest
    {
        // Every build: for a request the caller sent and awaited (a coroutine, UniTask, Awaitable).
        public static Result<UnityWebRequest, NopeError> ToResult(this UnityWebRequest request);

        // NOPE_UNITASK
        public static UniTask<Result<string, NopeError>> GetTextUniTask(string url, CancellationToken cancellationToken = default);
        public static UniTask<Result<byte[], NopeError>> GetBytesUniTask(string url, CancellationToken cancellationToken = default);
        public static UniTask<Result<UnityWebRequest, NopeError>> SendUniTask(UnityWebRequest request, CancellationToken cancellationToken = default);

        // NOPE_AWAITABLE (Unity 2023.1 and later, as the rest of the Awaitable flavor)
        public static Awaitable<Result<string, NopeError>> GetTextAwaitable(string url, CancellationToken cancellationToken = default);
        public static Awaitable<Result<byte[], NopeError>> GetBytesAwaitable(string url, CancellationToken cancellationToken = default);
        public static Awaitable<Result<UnityWebRequest, NopeError>> SendAwaitable(UnityWebRequest request, CancellationToken cancellationToken = default);
    }
}
```

In use, with the existing combinators and one error type along the whole chain:

```csharp
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;

Result<SaveData, NopeError> save = await NopeWebRequest.GetTextUniTask(url, ct)
    .Bind(json => NopeJson.FromJson<SaveData>(json));          // download failure or bad JSON: one Result

if (save.TryGetError(out var error) && error.Kind == NopeErrorKind.ProtocolError && error.ResponseCode == 404)
    ...                                                          // a cancelled ct never gets here: it throws

// A custom handler (POST, a texture): the caller creates and owns the request.
using var request = UnityWebRequestTexture.GetTexture(url);
Result<Texture2D, NopeError> texture = (await NopeWebRequest.SendUniTask(request, ct))
    .Map(r => DownloadHandlerTexture.GetContent(r));

// A coroutine: no define needed.
yield return request.SendWebRequest();
Result<UnityWebRequest, NopeError> sent = request.ToResult();
```

## 9.2 The error type

#147 asks to choose between a struct per adapter, one shared struct, or what 1.x already uses for `E`.

- **What 1.x uses** is whatever the caller picks, mostly `string` in the README. A string error loses exactly what
  the adapter is for: the kind (offline or 404?) and the status code.
- **A struct per adapter** (`WebRequestError`, `JsonError`) is precise, but the most common chain, download then
  parse (synthesis 5.0, 5.2, 5.3), no longer composes: `Bind` needs one `E`, so every such chain needs two
  `MapError` calls.
- **Chosen: one shared struct, `NopeError`.** The download-then-parse chain is a plain `Bind`. A caller with an
  error type of its own maps once, at the boundary (`MapError(e => e.ToString())` for a string pipeline).

Allocation. `NopeError` is a `readonly struct` that implements `IEquatable<NopeError>`, so `Result<T, NopeError>`
never boxes it (`Result.Equals` uses `EqualityComparer<E>.Default`). It holds an enum, a `long` and a string
reference. The success path creates no `NopeError`. On the failure path the message is a string Unity already made
(`UnityWebRequest.error` marshals one when it is read; the `ArgumentException` of `JsonUtility` carries one) or a
constant (empty JSON); the adapter adds no allocation of its own there either.

`None = 0` exists so that `default(NopeError)` (and so the error of `default(Result<T, NopeError>)`) is not
mistaken for a connection error. No adapter returns it.

## 9.3 Names and namespace

- **Collision.** #145 rule 1: no new type name may collide in a user file with UniTask, R3, VContainer or
  MessagePipe, nor with user code. Generic names (`Http`, `Json`, `Error`, `WebRequestError`) are exactly what game
  code and helper libraries already declare; two imported namespaces with the same type name are CS0104. Every
  public type is therefore prefixed `Nope`. Checked by compiling a file that imports all four libraries, the NOPE
  namespaces and uses every new name unqualified (evidence in the pull request).
- **The flavor is in the method name** (`GetTextUniTask`, `GetTextAwaitable`), not only in the return type.
  1.x supports `NOPE_UNITASK` and `NOPE_AWAITABLE` together (#46, 1.5.0), and the public API gate builds that
  combination. Two methods with the same name and parameters cannot differ only in their return type, and every
  other 1.x async member is told apart by a task-typed parameter, which these have none of. The suffix names the
  task type, as UniTask's own `ToUniTask` / `AsUniTask` do. Switching flavor is a rename of the suffix.
- **Namespace `NOPE.Runtime.UnityKit`**, next to `NOPE.Runtime.Core.Result` and `NOPE.Runtime.Core.Maybe`. It is the
  one opt-in namespace for everything the Unity kit of #145 adds (#147, #148, #149): its types and all of its
  extension methods, including `ToResult(this UnityWebRequest)`. The 1.x namespaces get no new extension method, so
  a user's own helper with the same name keeps binding after an upgrade (no CS0121, no silent rebinding) until the
  file imports `NOPE.Runtime.UnityKit`; a helper declared in the caller's own namespace wins even then. Compile tests:
  `Suite/Adapters/UserToResultInScopeTests.cs`, `UserToResultImportedTests.cs`.
- **The last segment is `UnityKit`, not `Unity`** (decision on #145, review of PR #151). A namespace
  `NOPE.Runtime.Unity` would hide the root namespace `Unity` in every file whose namespace is under `NOPE.Runtime`
  (NOPE's own files, and users who put helpers in a NOPE namespace): there `Unity.Collections.NativeArray<int>`, or a
  `using Unity.Mathematics;` inside the namespace block, finds `NOPE.Runtime.Unity` first and fails with CS0234 where
  it compiled before. Compile test: `Suite/Adapters/RootUnityNamespaceTests.cs` (a stand-in root `Unity.NopeStandIn`
  everywhere, and the real `Unity.Collections` in Unity). The folder stays `Runtime/Core/Unity/`.
- **The files live in `Packages/Unity-NOPE/Runtime/Core/Unity/`**, in the `NOPE.Runtime` assembly. The folder is
  under `Core/` because the .NET measurement tools (coverage, Stryker, behavior mutants, the API scan and the
  baseline of #73) measure the runtime files below that root.

## 9.4 Ownership, cancellation, failures

| | `GetText*`, `GetBytes*` | `Send*` | `ToResult` |
|---|---|---|---|
| Who creates the request | the adapter (`UnityWebRequest.Get`) | the caller | the caller |
| Who disposes it | the adapter, on every path (success, failure, exception, cancellation) | **the caller** (`using`); never the adapter | the caller |
| Success value | `downloadHandler.text` / `downloadHandler.data`, or an empty array where Unity's `data` is `null` (no byte arrived: a 204, a 304, a 200 with no body, an empty file) | the same request, to read a custom handler | the same request |

- **Cancellation is not a failure** (#145 rule 3). A token that is already cancelled throws
  `OperationCanceledException` before a request is created or sent. A token cancelled while the request is in
  flight aborts it; when Unity has completed the aborted operation the adapter throws
  `OperationCanceledException` carrying that token. A token cancelled after the response arrived but before the
  adapter looked at it also throws: cancellation wins. The adapter never returns a cancellation as a failure value.
- **Abort on the main thread.** `UnityWebRequest` is a main-thread API, and a token is often cancelled elsewhere
  (`CancellationTokenSource.CancelAfter` fires on a thread-pool thread, and an `Awaitable` cancelled from another
  thread continues on that thread: research A, A2.4). The adapter captures the
  `SynchronizationContext` of the call (Unity's main thread) and posts the abort to it when the cancellation
  arrives on another thread; on the calling thread it aborts at once.
- **Failure values.** `UnityWebRequest.Result.ConnectionError` (offline, DNS, refused, TLS, timeout, an abort by
  someone else, too many redirects with the last 3xx code) → `ConnectionError`; `ProtocolError` → `ProtocolError`
  with `responseCode`; `DataProcessingError` → `DataProcessingError`. `Message` is `UnityWebRequest.error`.
- **`Success` is what Unity reports.** `DataProcessingError` comes from handlers that decode (AssetBundle, texture,
  audio); `GetText*` / `GetBytes*` use a buffer and never return it. A `DownloadHandlerScript` whose `ReceiveData`
  returns `false` ends in `Success` on 2022.3 and 6000.0 (measured; `DataProcessingError` on 6000.6), and Unity
  then reports nothing an adapter could read.
- **Bugs stay exceptions** (prototype rule): a `null` url or request is `ArgumentNullException`, sending a request
  twice is Unity's `InvalidOperationException`, `ToResult` on a request that has not finished is
  `InvalidOperationException`. In the async methods these arrive as a faulted task, like every 1.x async member
  (behavior contract A1).
- **Unity's own exceptions pass through**, as Unity throws them: `UriFormatException` from `UnityWebRequest.Get`
  for a URL it cannot parse (`"http://"`, `"http://[bad"`), and `InvalidOperationException` ("Insecure connection
  not allowed") from `SendWebRequest` for plain HTTP to a host that is not a loopback address when the player
  settings do not allow HTTP. Other malformed URLs (`""`, `"not a url"`) are a `ConnectionError`. `GetText*` /
  `GetBytes*` dispose their request on that path too.
- **Do not dispose a request while `Send*` is pending**: Unity then never completes its operation. Cancel the
  token instead.

JSON:

- `null`, `""` or white space (`string.IsNullOrWhiteSpace`) → `EmptyJson`. `JsonUtility` itself returns `null` (a
  class) or throws `NullReferenceException` (a struct) for `null` and `""`, and rejects white space with an
  `ArgumentException` ("The document is empty."); a save file holding only a newline is "nothing there" for the
  caller.
- One leading byte order mark (U+FEFF) is ignored (RFC 8259 allows a parser to), then the rule above applies.
  `JsonUtility` rejects it, and `downloadHandler.text` keeps it when a body starts with a UTF-8 BOM, so without this
  `GetText*` then `Bind(FromJson)` fails for a file written with `Encoding.UTF8`. Only the BOM case allocates (the
  text without its first character).
- An `ArgumentException` from `JsonUtility` → `InvalidJson` with its message: a syntax error, a root that is not an
  object, or a type `JsonUtility` cannot create (abstract, an interface, a `UnityEngine.Object` such as a
  `MonoBehaviour` or `ScriptableObject`). A text that produces no object (`null`) is `InvalidJson` too. A wrong type
  is a bug, but it stays `InvalidJson` rather than an exception: which types `JsonUtility` creates is Unity's rule
  (a check of our own would drift from it), the failure is the same for every text, so the first test of the call
  shows it, and the README says not to read every `InvalidJson` as a corrupt file. Other exceptions pass through.
- A type `JsonUtility` does not fill (`int`, `List<T>`, `Dictionary<,>`) is a success with an empty or default
  value: `JsonUtility` reports nothing there.
- `JsonUtility` cannot report a missing or ill-typed member (research A, A2.3), so the adapter promises only what it
  checks. Validating the content stays the caller's (`Ensure`, `Bind`).
- `FromJsonOverwrite` returns the overwritten object on success. A `null` target is a bug
  (`ArgumentNullException`). `where T : class`: overwriting a boxed struct would be lost.

## 9.5 Where it compiles

- **In the `NOPE.Runtime` assembly**, no new asmdef and no opt-in define (the maintainer's decision on #145): a
  project with assembly definitions needs no new reference, and the Unity kit's other items (#148) live in the
  same assembly. A separate assembly was the first proposal, to keep the adapters out of builds that never call
  them ([README summary, point 10](README.md#summary)). The trade, by [K-3](03-packaging-and-assemblies.md#k-3-integration-assemblies):
  at *Minimal* stripping Unity drops a package assembly that no code uses and keeps a used one whole (an unused
  assembly under `Assets/` is kept: +16,528 B of `GameAssembly`, measured in the delta review of PR #151).
  `NOPE.Runtime` is used by every NOPE project, so the adapters stay in every IL2CPP build at *Minimal*, called or
  not; a package assembly of their own would have cost nothing until a file calls it, and a reference for every
  asmdef user that does.
  Measured cost in a build that never calls them (macOS arm64 IL2CPP, 6000.0.85f2, an empty scene that uses
  `Result` only, no UniTask, PR against develop) in two projects: the reviewer's (review of PR #151) and the
  author's (all built-in modules, Release C++ configuration, *Strip Engine Code* on):

  | Stripping, define | `GameAssembly.dylib` | `global-metadata.dat` |
  |---|---|---|
  | *Minimal*, none | +50,128 B (reviewer), +50,032 B (author) | +12,856 B (author) |
  | *Minimal*, `NOPE_AWAITABLE` | +149,680 B (reviewer), +83,248 B (author) | +14,284 B (author) |
  | *High*, none | +0 B (author) | +8 B (author) |
  | *High*, `NOPE_AWAITABLE` | +0 B (author) | +4 B (author) |

  `globalgamemanagers.assets` grows by 512 B in every row. At *High* the linker removes the adapters' code
  entirely; at *Minimal* (Unity's IL2CPP default) it keeps all of `NOPE.Runtime`. On desktop Linux x64 IL2CPP,
  total NOPE code size for both the UniTask flavor and `NOPE_UNITASK` + `NOPE_AWAITABLE` (with the web-request
  and JSON modules enabled) is now tracked continuously by the code-size gate (`docs/testing/code-size-budget.json`,
  `.github/workflows/code-size.yml`), though an isolated adapters-only delta for the UniTask flavor has not been
  measured separately. Still unmeasured: mobile (iOS, Android) and WebGL — including whether *Strip Engine Code*
  removes the native `UnityWebRequest` and `JSONSerialize` engine modules there while `NOPE.Runtime` refers to
  them; mobile and WebGL builds are tracked in #214 (not yet landed).
- **Module detection** with `versionDefines`, as UniTask does for `UNITASK_WEBREQUEST_SUPPORT`:
  `com.unity.modules.unitywebrequest` → `NOPE_WEBREQUEST_SUPPORT`, `com.unity.modules.jsonserialize` →
  `NOPE_JSONSERIALIZE_SUPPORT`. A project that disabled a module keeps compiling; it has no adapter for it.
- **Flavors.** `JsonUtility` and `ToResult` are synchronous and compile in every build, also without a define.
  The request adapter exists for `NOPE_UNITASK` and for `NOPE_AWAITABLE`.
- **One awaiter for both flavors.** An internal awaitable waits on `AsyncOperation.completed` through a pooled
  bridge object. Neither flavor depends on UniTask's `UnityWebRequest` integration (it throws
  `UnityWebRequestException` for every failure, and the NuGet build of UniTask that the .NET tests use does not have
  it) or on `Awaitable.FromAsyncOperation` (it ignores a token cancelled after the call: research A, A2.4).

## 9.6 Performance

No allocation on the success path that the adapter can avoid (#145 rule 4):

- `ToResult`, `NopeError` and the `Result` values: none.
- The wait: the bridge that connects `AsyncOperation.completed` to the continuation is pooled; the UniTask
  state machine is pooled by UniTask. What remains is Unity's (the request, its handlers, the operation, the
  string or byte array of the body) and, only when the token can be cancelled, the registration that
  `CancellationToken.Register` allocates.
- `JsonUtility` allocates what it deserializes; the adapter adds nothing to it.

`AllocAssert` checks these: zero for `ToResult` and the JSON adapter's own work in Unity and on .NET; on .NET
(byte-exact) the UniTask request adapter allocates exactly what the raw calls allocate.

## 9.7 Tests

- **.NET**, against behavioral doubles of `UnityWebRequest`, `AsyncOperation`, `DownloadHandlerBuffer` and
  `JsonUtility` (`dotnet/src/UnityEngine.ModuleDoubles`): every failure kind, success values, cancellation before
  and during the request and from another thread, disposal of created requests, that a caller's request is not
  disposed, argument checks, and the `sync ≡ async` shape (pending until Unity completes the operation).
  Both flavors; the `Awaitable` file is generated from the UniTask file (`FlavorTwins`).
- **Unity** (`UnityOnly`, CI on Mono 2022.3 / 6000.0 / 6000.6 and the IL2CPP Linux player): the JSON tests run
  as they are against the real `JsonUtility`; real requests in the smoke set against a `file://` URL in
  `Application.temporaryCachePath`, a closed loopback port (connection error), a loopback listener started by
  the test that answers 404 (protocol error), 204 (an empty body) or never answers (cancellation in flight), an
  empty file (`GetBytes*` returns an empty array, not `null`), a JSON file with a byte order mark chained with
  `FromJson`, and an AssetBundle request for a file that is not a bundle (data processing error). Unity 7 logs that
  bundle's decoding failure as an error, which the test framework counts as a failure; that one test sets
  `LogAssert.ignoreFailingMessages`. No test uses the internet.

## 9.8 Out of scope

Addressables, `Resources`, scene loading, file I/O and other SDKs (#147: they need a new decision). POST and other
verbs have no helper of their own: create the request (`UnityWebRequest.Post`, `UnityWebRequest.Put`, ...) and pass
it to `Send*`, which also keeps the response body and headers of a failure readable (the README shows it). A timeout is `request.timeout` (a `ConnectionError`) or `CancelAfter` on the token (an
`OperationCanceledException`).
