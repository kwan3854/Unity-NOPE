# Unityアダプター: UnityWebRequestとJsonUtility

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../unity-adapters.md) · [한국어](../ko/unity-adapters.md) · **日本語** · [中文](../zh-CN/unity-adapters.md)</sub>

`NOPE.Runtime.UnityKit`は、`UnityWebRequest`と`JsonUtility`の失敗を、ひとつのエラー型`NopeError`（`Kind`、`Message`、`ResponseCode`）を持つ`Result`として返します。そのため、ダウンロードとパースを普通の`Bind`ひとつでつなげられます:

```csharp
using NOPE.Runtime.UnityKit;

Result<SaveData, NopeError> save = await NopeWebRequest.GetTextUniTask(url, ct)   // or GetTextAwaitable
    .Bind(json => NopeJson.FromJson<SaveData>(json));

if (save.IsFailure && save.Error.Kind == NopeErrorKind.ProtocolError && save.Error.ResponseCode == 404)
    { /* not found */ }
```

| API | 成功 | 失敗（`NopeErrorKind`） |
|---|---|---|
| `NopeWebRequest.GetTextUniTask` / `GetBytesUniTask`（`…Awaitable`） | 本文（本文がなければ`""`または空の配列。`null`にはなりません） | `ConnectionError`、`ProtocolError`（`ResponseCode`付き） |
| `NopeWebRequest.SendUniTask(request)`（`SendAwaitable`） | ハンドラーを読める同じリクエスト | `ConnectionError`、`ProtocolError`、`DataProcessingError` |
| `request.ToResult()`（`yield return request.SendWebRequest()`の後） | 同じリクエスト | 同上 |
| `NopeJson.FromJson<T>(json)`、`NopeJson.FromJsonOverwrite(json, obj)` | オブジェクト | `EmptyJson`（`null`、`""`または空白）、`InvalidJson`（`JsonUtility`のメッセージ付き） |

**ヘッダー、POST、タイムアウト、サーバーのエラー本文が必要なら`Send*`を使います。** `GetText*` / `GetBytes*`はリクエストをdisposeするので、`ProtocolError`の後ではレスポンスの本文とヘッダーは残っていません。`Send*`ではリクエストは呼び出し側のもので、失敗の後も読めます:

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

- **所有権。** `GetText*` / `GetBytes*`はリクエストを作成し、必ずdisposeします。`Send*`と`ToResult`は決してdisposeしません: リクエストは呼び出し側のものです（`using`）。`Send*`の完了を待っている間にdisposeせず、代わりにキャンセルしてください。
- **キャンセルは失敗ではありません。** キャンセルされたトークンはリクエストをabortし、`OperationCanceledException`を投げます。`NopeError`になることはありません。別スレッドでキャンセルされたトークン（`CancelAfter`）はメインスレッドでabortします。例外はキャンセルした瞬間ではなく、Unityがabortしたリクエストを完了した時点で届きます。
- **バグは例外のまま**: `null`のurl・リクエスト・オブジェクト、二度送ったリクエスト、完了前の`ToResult`。
- **Unity自身の例外はそのまま通ります。** `UnityWebRequest.Get`はパースできないURL（`"http://"`、`"http://[bad"`）に`UriFormatException`を投げ、ループバックアドレスではないホストへ平文の`http://`を送ると、*Player Settings › Allow downloads over HTTP*が許可しない限り`InvalidOperationException`（"Insecure connection not allowed"）を投げます。その他の不正なURL（`""`、`"not a url"`）は`ConnectionError`として返ります。リモート設定から来るURLはデータです: 呼び出す前に`Uri.TryCreate`で確認してください。
- **`Success`はUnityが報告したとおりです。** `DataProcessingError`は、デコードするハンドラー（AssetBundle、テクスチャ、オーディオ）がデコードできないデータを受け取ったときに出ます。`GetText*` / `GetBytes*`はバッファーを使うので、これを返しません。`ReceiveData`が`false`を返す`DownloadHandlerScript`は、Unity 2022.3と6000.0では`Success`で終わる（6000.6以降は`DataProcessingError`）ため、そのようなハンドラーは失敗の状態を自分で保持する必要があります。`ConnectionError`はリダイレクトの上限超過（"Redirect limit exceeded"。最後の3xxコードが`ResponseCode`に入ります）も含みます。
- **JSON。** 空白だけのテキストは`""`と同じく`EmptyJson`です。先頭のバイトオーダーマーク（U+FEFF）ひとつは無視されます: 本文がUTF-8 BOMで始まると`downloadHandler.text`にそのまま残り、`JsonUtility`はそれを拒否するからです。`JsonUtility`が生成できない型（`MonoBehaviour`や`ScriptableObject`などの`UnityEngine.Object`、抽象クラス、インターフェース）は、どのテキストでも`InvalidJson`です: その呼び出しを一度テストすれば分かるバグなので、そのテストなしにすべての`InvalidJson`を壊れたファイルとして扱わないでください。`JsonUtility`が値を埋めない型（`int`、`List<T>`、`Dictionary<,>`）は空または既定値での成功になり、型の合わないメンバーは報告されません（`int`フィールドに文字列が来ると0）: 内容は`Ensure`や`Bind`で検証してください。
- **名前空間。** ここにあるすべて（型と`ToResult`拡張メソッド）はオプトインの名前空間`NOPE.Runtime.UnityKit`にあります。`NOPE.Runtime.Core.Result`と`NOPE.Runtime.Core.Maybe`には新しい拡張メソッドは追加されません。自作の`ToResult(this UnityWebRequest)`は引き続き動作します: `NOPE.Runtime.UnityKit`をimportしないファイルは影響を受けず、呼び出し側自身の名前空間にあるヘルパーはimportしても優先されます。`NOPE.Runtime.UnityKit`とそのようなヘルパーのある別の名前空間を両方importしたファイルはCS0121になります。呼び出しを修飾するか、importをひとつ外してください。最後のセグメントが`Unity`ではなく`UnityKit`なので、名前空間が`NOPE.Runtime`配下にあるコードでも`Unity.Collections`や`Unity.Mathematics`はそのまま解決されます。
- **コンパイルされる場所。** アダプターは`NOPE.Runtime`アセンブリに含まれます（新しいアセンブリ参照は不要です）。`NopeError`と同期アダプターにdefineは不要で、リクエストメソッドは`NOPE_UNITASK`（`…UniTask`）と`NOPE_AWAITABLE`（`…Awaitable`）向けにあります。組み込みモジュール`com.unity.modules.unitywebrequest`や`com.unity.modules.jsonserialize`を無効にしたプロジェクトも、そのアダプターなしでコンパイルされます。
- **使わないときのコスト。** これらのモジュールがあるすべてのプロジェクトにコンパイルされるため、アダプターを呼ばないIL2CPPビルドにも含まれます: *Minimal*のマネージドコードストリッピング（UnityのIL2CPP既定値）で約+50 KB、`NOPE_AWAITABLE`では最大で約+150 KBのコードです（計測した2つのプロジェクトで+83 KBと+150 KB。macOS arm64、Unity 6000.0.85f2。[PR #151](https://github.com/kwan3854/Unity-NOPE/pull/151)で計測）。*High*ストリッピングではコードは残りません: アダプターの有無にかかわらず`GameAssembly`のサイズはバイト単位で同じです。デスクトップLinux x64 IL2CPPで両モジュール有効時のNOPE全体のコードサイズ（UniTask版および両方define時）はCIのコードサイズゲートで追跡しています。なお未計測: UniTask版のアダプター単体差分、およびiOS、Android、WebGLで*Strip Engine Code*が取り除くネイティブのエンジンモジュール（`UnityWebRequest`、`JSONSerialize`。#278で追跡）。モジュールが有効な間、`NOPE.Runtime`はそれらを参照します。
- **使うときのコスト。** 成功パスでアダプター自身の割り当てはありません: `ToResult`と`NopeError`は何も割り当てず、リクエストはUnityがそのリクエストに割り当てる分だけを割り当てます。

設計と全体の動作: [docs/design/09-unity-adapters.md](../../../../docs/design/09-unity-adapters.md)、[動作契約 13節](../../../../docs/testing/behavior-contract.md#13-unity-adapters-added-in-147)。
