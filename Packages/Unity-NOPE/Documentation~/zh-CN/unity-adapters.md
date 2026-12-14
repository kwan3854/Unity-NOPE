# Unity 适配器: UnityWebRequest 与 JsonUtility

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../unity-adapters.md) · [한국어](../ko/unity-adapters.md) · [日本語](../ja/unity-adapters.md) · **中文**</sub>

`NOPE.Runtime.UnityKit` 把 `UnityWebRequest` 和 `JsonUtility` 的失败作为 `Result` 返回，并只使用一种错误类型 `NopeError`（`Kind`、`Message`、`ResponseCode`），因此下载和解析可以用一个普通的 `Bind` 串起来：

```csharp
using NOPE.Runtime.UnityKit;

Result<SaveData, NopeError> save = await NopeWebRequest.GetTextUniTask(url, ct)   // or GetTextAwaitable
    .Bind(json => NopeJson.FromJson<SaveData>(json));

if (save.IsFailure && save.Error.Kind == NopeErrorKind.ProtocolError && save.Error.ResponseCode == 404)
    { /* not found */ }
```

| API | 成功 | 失败（`NopeErrorKind`） |
|---|---|---|
| `NopeWebRequest.GetTextUniTask` / `GetBytesUniTask`（`…Awaitable`） | 响应体（没有响应体时为 `""` 或空数组，绝不是 `null`） | `ConnectionError`、`ProtocolError`（带 `ResponseCode`） |
| `NopeWebRequest.SendUniTask(request)`（`SendAwaitable`） | 同一个请求，用于读取其处理器 | `ConnectionError`、`ProtocolError`、`DataProcessingError` |
| `request.ToResult()`（在 `yield return request.SendWebRequest()` 之后） | 同一个请求 | 同上 |
| `NopeJson.FromJson<T>(json)`、`NopeJson.FromJsonOverwrite(json, obj)` | 对象 | `EmptyJson`（`null`、`""` 或空白）、`InvalidJson`（带 `JsonUtility` 的消息） |

**需要请求头、POST、超时或服务器的错误响应体时，请使用 `Send*`。** `GetText*` / `GetBytes*` 会释放（dispose）它们的请求，所以在 `ProtocolError` 之后，响应体和响应头已经没有了。使用 `Send*` 时请求归你所有，失败后仍然可以读取：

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

- **所有权。** `GetText*` / `GetBytes*` 创建请求并总是释放它。`Send*` 和 `ToResult` 从不释放：请求归你所有（`using`）。不要在 `Send*` 等待期间释放请求，请改为取消。
- **取消不是失败。** 已取消的令牌会中止（abort）请求并抛出 `OperationCanceledException`，它永远不会变成 `NopeError`。在其他线程上取消的令牌（`CancelAfter`）会在主线程上中止请求。异常在 Unity 完成被中止的请求时才到达，而不是在取消的那一刻。
- **Bug 仍然是异常**：`null` 的 url、请求或对象，发送两次的请求，在请求完成前调用 `ToResult`。
- **Unity 自身的异常会直接传出。** 对于无法解析的 URL（`"http://"`、`"http://[bad"`），`UnityWebRequest.Get` 抛出 `UriFormatException`；向不是回环地址的主机发送明文 `http://` 时，除非 *Player Settings › Allow downloads over HTTP* 允许，否则抛出 `InvalidOperationException`（"Insecure connection not allowed"）。其他格式错误的 URL（`""`、`"not a url"`）以 `ConnectionError` 返回。来自远程配置的 URL 是数据：调用前请用 `Uri.TryCreate` 检查。
- **`Success` 就是 Unity 报告的结果。** `DataProcessingError` 来自会解码的处理器（AssetBundle、纹理、音频）收到无法解码的数据时；`GetText*` / `GetBytes*` 使用缓冲区，从不返回它。`ReceiveData` 返回 `false` 的 `DownloadHandlerScript` 在 Unity 2022.3 和 6000.0 上以 `Success` 结束（从 6000.6 起为 `DataProcessingError`），因此这样的处理器必须自己记录失败状态。`ConnectionError` 也包括重定向次数过多（"Redirect limit exceeded"，最后一个 3xx 状态码在 `ResponseCode` 中）。
- **JSON。** 只有空白的文本与 `""` 一样是 `EmptyJson`。开头的一个字节顺序标记（U+FEFF）会被忽略：响应体以 UTF-8 BOM 开头时，`downloadHandler.text` 会保留它，而 `JsonUtility` 会拒绝它。`JsonUtility` 无法创建的类型（`MonoBehaviour` 或 `ScriptableObject` 等 `UnityEngine.Object`、抽象类、接口）对任何文本都是 `InvalidJson`：这是把该调用测试一次就能发现的 bug，所以在没有这样的测试之前，不要把所有 `InvalidJson` 都当作损坏的文件。`JsonUtility` 不填充的类型（`int`、`List<T>`、`Dictionary<,>`）会得到空值或默认值的成功结果，类型不符的成员也不会被报告（`int` 字段遇到字符串时为 0）：请用 `Ensure` 或 `Bind` 验证内容。
- **命名空间。** 这里的一切（类型和 `ToResult` 扩展方法）都在可选的命名空间 `NOPE.Runtime.UnityKit` 中；`NOPE.Runtime.Core.Result` 和 `NOPE.Runtime.Core.Maybe` 不会增加新的扩展方法。你自己写的 `ToResult(this UnityWebRequest)` 仍然有效：不导入 `NOPE.Runtime.UnityKit` 的文件不受影响，调用方自身命名空间中的辅助方法即使导入了也优先。同时导入 `NOPE.Runtime.UnityKit` 和另一个含有此类辅助方法的命名空间的文件会得到 CS0121；请限定调用或去掉一个导入。最后一段是 `UnityKit` 而不是 `Unity`，因此在命名空间位于 `NOPE.Runtime` 之下的代码中，`Unity.Collections` 或 `Unity.Mathematics` 仍能正常解析。
- **编译位置。** 适配器属于 `NOPE.Runtime` 程序集（无需新的程序集引用）。`NopeError` 和同步适配器不需要 define；请求方法分别用于 `NOPE_UNITASK`（`…UniTask`）和 `NOPE_AWAITABLE`（`…Awaitable`）。禁用了内置模块 `com.unity.modules.unitywebrequest` 或 `com.unity.modules.jsonserialize` 的项目仍可编译，只是没有对应的适配器。
- **不使用时的成本。** 它们会编译进所有包含这些模块的项目，所以从不调用它们的 IL2CPP 构建也会带着它们：在 *Minimal* 托管代码剥离（Unity 的 IL2CPP 默认值）下约 +50 KB 代码，使用 `NOPE_AWAITABLE` 时最多约 +150 KB（在两个测量项目中分别为 +83 KB 和 +150 KB；macOS arm64，Unity 6000.0.85f2；在 [PR #151](https://github.com/kwan3854/Unity-NOPE/pull/151) 中测得）。在 *High* 剥离级别下不留下任何代码：无论有没有适配器，`GameAssembly` 的大小都逐字节相同。桌面 Linux x64 IL2CPP 上启用这两个模块时的 NOPE 总体代码大小（UniTask 及双 define）已由 CI 代码大小门禁持续跟踪；仍未测量：UniTask 版本的适配器单独增量，以及在 iOS、Android 和 WebGL 上由 *Strip Engine Code* 移除的原生引擎模块（`UnityWebRequest`、`JSONSerialize`，在 #278 中跟踪）；这些模块启用期间，`NOPE.Runtime` 会引用它们。
- **使用时的成本。** 成功路径上没有适配器自身的分配：`ToResult` 和 `NopeError` 不分配任何内存，一个请求只分配 Unity 为它分配的内容。

设计与完整行为：[docs/design/09-unity-adapters.md](../../../../docs/design/09-unity-adapters.md)，[行为契约第 13 节](../../../../docs/testing/behavior-contract.md#13-unity-adapters-added-in-147)。
