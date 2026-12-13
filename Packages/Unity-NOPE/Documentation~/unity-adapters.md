# Unity Adapters: UnityWebRequest and JsonUtility

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/unity-adapters.md) · [日本語](ja/unity-adapters.md) · [中文](zh-CN/unity-adapters.md)</sub>

`NOPE.Runtime.UnityKit` returns the failures of `UnityWebRequest` and `JsonUtility` as a `Result` with one error type, `NopeError` (`Kind`, `Message`, `ResponseCode`), so a download and its parsing chain with a plain `Bind`:

```csharp
using NOPE.Runtime.UnityKit;

Result<SaveData, NopeError> save = await NopeWebRequest.GetTextUniTask(url, ct)   // or GetTextAwaitable
    .Bind(json => NopeJson.FromJson<SaveData>(json));

if (save.IsFailure && save.Error.Kind == NopeErrorKind.ProtocolError && save.Error.ResponseCode == 404)
    { /* not found */ }
```

| API | Success | Failure (`NopeErrorKind`) |
|---|---|---|
| `NopeWebRequest.GetTextUniTask` / `GetBytesUniTask` (`…Awaitable`) | the body (`""` or an empty array when there is none, never `null`) | `ConnectionError`, `ProtocolError` (with `ResponseCode`) |
| `NopeWebRequest.SendUniTask(request)` (`SendAwaitable`) | the same request, to read its handler | `ConnectionError`, `ProtocolError`, `DataProcessingError` |
| `request.ToResult()` (after `yield return request.SendWebRequest()`) | the same request | as above |
| `NopeJson.FromJson<T>(json)`, `NopeJson.FromJsonOverwrite(json, obj)` | the object | `EmptyJson` (`null`, `""` or white space), `InvalidJson` (with `JsonUtility`'s message) |

**Headers, POST, a timeout, or the server's error body: use `Send*`.** `GetText*` / `GetBytes*` dispose their request, so after a `ProtocolError` the body and headers of the response are gone. With `Send*` the request is yours and stays readable after a failure:

```csharp
using (var request = UnityWebRequest.Post(url, json, "application/json"))
{
    request.SetRequestHeader("Authorization", "Bearer " + token);
    request.timeout = 10; // seconds; a timeout is a ConnectionError

    var sent = await NopeWebRequest.SendUniTask(request, ct);   // or SendAwaitable
    if (sent.IsFailure && sent.Error.Kind == NopeErrorKind.ProtocolError)
    {
        string errorBody = request.downloadHandler.text;           // e.g. the server's JSON error
        string retryAfter = request.GetResponseHeader("Retry-After");
    }

    Result<Reply, NopeError> reply = sent.Bind(r => NopeJson.FromJson<Reply>(r.downloadHandler.text));
}
```

- **Ownership.** `GetText*` / `GetBytes*` create the request and always dispose it. `Send*` and `ToResult` never dispose: the request is yours (`using`). Do not dispose it while `Send*` is pending; cancel instead.
- **Cancellation is not a failure.** A cancelled token aborts the request and throws `OperationCanceledException`; it never becomes a `NopeError`. A token cancelled on another thread (`CancelAfter`) aborts on the main thread. The exception arrives when Unity has completed the aborted request, not at the moment of the cancellation.
- **Bugs stay exceptions**: a `null` url, request or object, a request sent twice, `ToResult` before the request finished.
- **Unity's own exceptions pass through.** `UnityWebRequest.Get` throws `UriFormatException` for a URL it cannot parse (`"http://"`, `"http://[bad"`), and sending plain `http://` to a host that is not a loopback address throws `InvalidOperationException` ("Insecure connection not allowed") unless *Player Settings › Allow downloads over HTTP* permits it. Other malformed URLs (`""`, `"not a url"`) come back as `ConnectionError`. A URL from remote configuration is data: check it with `Uri.TryCreate` before the call.
- **`Success` is what Unity reports.** `DataProcessingError` comes from handlers that decode (AssetBundle, texture, audio) and get data they cannot decode; `GetText*` / `GetBytes*` use a buffer and never return it. A `DownloadHandlerScript` whose `ReceiveData` returns `false` ends in `Success` on Unity 2022.3 and 6000.0 (`DataProcessingError` from 6000.6 on), so such a handler must keep its own failure state. `ConnectionError` also covers too many redirects ("Redirect limit exceeded", with the last 3xx code in `ResponseCode`).
- **JSON.** White space alone is `EmptyJson`, as `""` is. One leading byte order mark (U+FEFF) is ignored: `downloadHandler.text` keeps it when a body starts with a UTF-8 BOM, and `JsonUtility` would reject it. A type `JsonUtility` cannot create (a `UnityEngine.Object` such as a `MonoBehaviour` or `ScriptableObject`, an abstract class, an interface) is `InvalidJson` for every text: a bug the first test of the call shows, so do not treat every `InvalidJson` as a corrupt file without that test. A type it does not fill (`int`, `List<T>`, `Dictionary<,>`) is a success with an empty or default value, and a member of the wrong type is not reported (a string for an `int` field leaves 0): validate the content with `Ensure` or `Bind`.
- **Namespace.** Everything here, the types and the `ToResult` extension, is in the opt-in namespace `NOPE.Runtime.UnityKit`; `NOPE.Runtime.Core.Result` and `NOPE.Runtime.Core.Maybe` get no new extension methods. A `ToResult(this UnityWebRequest)` of your own keeps working: a file that does not import `NOPE.Runtime.UnityKit` is unaffected, and a helper in the caller's own namespace wins even when it does. A file that imports both `NOPE.Runtime.UnityKit` and another namespace with such a helper gets CS0121; qualify the call or drop one import. The last segment is `UnityKit`, not `Unity`, so that `Unity.Collections` or `Unity.Mathematics` still resolve in code whose namespace is under `NOPE.Runtime`.
- **Where it compiles.** The adapters are part of the `NOPE.Runtime` assembly (no new assembly reference). `NopeError` and the synchronous adapters need no define; the request methods exist for `NOPE_UNITASK` (`…UniTask`) and `NOPE_AWAITABLE` (`…Awaitable`). A project that disabled the built-in module `com.unity.modules.unitywebrequest` or `com.unity.modules.jsonserialize` still compiles, without that adapter.
- **Cost when you do not use them.** They are compiled into every project with those modules, so an IL2CPP build that never calls them still carries them: about +50 KB of code at *Minimal* managed stripping (Unity's IL2CPP default), and up to about +150 KB with `NOPE_AWAITABLE` (+83 KB and +150 KB in two measured projects; macOS arm64, Unity 6000.0.85f2; measured in [PR #151](https://github.com/kwan3854/Unity-NOPE/pull/151)). At *High* stripping they leave no code: `GameAssembly` has the same size, to the byte, with and without them. On desktop Linux x64 IL2CPP, total NOPE code size (UniTask and both-defines, with both modules enabled) is tracked by CI's code-size gate; still unmeasured are an isolated adapters-only delta for the UniTask flavor, and native engine module (`UnityWebRequest`, `JSONSerialize`) stripping under *Strip Engine Code* on iOS, Android, and WebGL (tracked in #214); `NOPE.Runtime` refers to them while the modules are enabled.
- **Cost when you use them.** No allocation of the adapter's own on the success path: `ToResult` and `NopeError` allocate nothing, and a request allocates only what Unity allocates for it.

Design and the full behavior: [docs/design/09-unity-adapters.md](../../../docs/design/09-unity-adapters.md), [behavior contract, section 13](../../../docs/testing/behavior-contract.md#13-unity-adapters-added-in-147).
