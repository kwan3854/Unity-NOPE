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
- **The files live in `Packages/Unity-NOPE/Runtime/Core/Unity/`**, in the `NOPE.Runtime` assembly. The folder is
  under `Core/` because the .NET measurement tools (coverage, Stryker, behavior mutants, the API scan and the
  baseline of #73) measure the runtime files below that root.

## 9.4 Ownership, cancellation, failures

| | `GetText*`, `GetBytes*` | `Send*` | `ToResult` |
|---|---|---|---|
| Who creates the request | the adapter (`UnityWebRequest.Get`) | the caller | the caller |
| Who disposes it | the adapter, on every path (success, failure, exception, cancellation) | **the caller** (`using`); never the adapter | the caller |
| Success value | `downloadHandler.text` / `downloadHandler.data` | the same request, to read a custom handler | the same request |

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
  someone else) → `ConnectionError`; `ProtocolError` → `ProtocolError` with `responseCode`;
  `DataProcessingError` → `DataProcessingError`. `Message` is `UnityWebRequest.error`.
- **Bugs stay exceptions** (prototype rule): a `null` url or request is `ArgumentNullException`, sending a request
  twice is Unity's `InvalidOperationException`, `ToResult` on a request that has not finished is
  `InvalidOperationException`. In the async methods these arrive as a faulted task, like every 1.x async member
  (behavior contract A1).
- **Do not dispose a request while `Send*` is pending**: Unity then never completes its operation. Cancel the
  token instead.

JSON:

- `null` or `""` → `EmptyJson`. `JsonUtility` itself returns `null` (a class) or throws
  `NullReferenceException` (a struct) for these, without saying why.
- An `ArgumentException` from `JsonUtility` → `InvalidJson` with its message: a syntax error, a root that is not an
  object, or a type `JsonUtility` cannot create (abstract, a `UnityEngine.Object`). A text that produces no object
  (`null`) is `InvalidJson` too.
- `JsonUtility` cannot report a missing or ill-typed member (research A, A2.3), so the adapter promises only what it
  checks. Validating the content stays the caller's (`Ensure`, `Bind`).
- `FromJsonOverwrite` returns the overwritten object on success. A `null` target is a bug
  (`ArgumentNullException`). `where T : class`: overwriting a boxed struct would be lost.

## 9.5 Where it compiles

- **In the `NOPE.Runtime` assembly**, no new asmdef: a project with assembly definitions needs no new reference,
  and the Unity kit's other items (#148) live in the same assembly. A separate assembly was the first proposal,
  to keep the adapters' async methods out of builds that never call them ([README summary, point 10](README.md#summary));
  that saving was not measured (at *Minimal* stripping Unity keeps user assemblies whole, so an assembly of its
  own may not save anything), and it would cost every asmdef user a reference. The cost in `NOPE.Runtime` is
  three async methods per flavor and one small pooled class, only in builds with that flavor's define.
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
  the test that answers 404 (protocol error) or never answers (cancellation in flight), and an AssetBundle
  request for a file that is not a bundle (data processing error). No test uses the internet.

## 9.8 Out of scope

Addressables, `Resources`, scene loading, file I/O and other SDKs (#147: they need a new decision). POST and other
verbs have no helper of their own: create the request (`UnityWebRequest.Post`, `UnityWebRequest.Put`, ...) and pass
it to `Send*`. A timeout is `request.timeout` (a `ConnectionError`) or `CancelAfter` on the token (an
`OperationCanceledException`).
