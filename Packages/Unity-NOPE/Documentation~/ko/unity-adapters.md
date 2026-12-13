# Unity 어댑터: UnityWebRequest와 JsonUtility

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../unity-adapters.md) · **한국어** · [日本語](../ja/unity-adapters.md) · [中文](../zh-CN/unity-adapters.md)</sub>

`NOPE.Runtime.UnityKit`은 `UnityWebRequest`와 `JsonUtility`의 실패를 하나의 에러 타입 `NopeError`(`Kind`, `Message`, `ResponseCode`)를 가진 `Result`로 반환합니다. 그래서 다운로드와 파싱을 평범한 `Bind` 하나로 이을 수 있습니다:

```csharp
using NOPE.Runtime.UnityKit;

Result<SaveData, NopeError> save = await NopeWebRequest.GetTextUniTask(url, ct)   // or GetTextAwaitable
    .Bind(json => NopeJson.FromJson<SaveData>(json));

if (save.IsFailure && save.Error.Kind == NopeErrorKind.ProtocolError && save.Error.ResponseCode == 404)
    { /* not found */ }
```

| API | 성공 | 실패 (`NopeErrorKind`) |
|---|---|---|
| `NopeWebRequest.GetTextUniTask` / `GetBytesUniTask` (`…Awaitable`) | 본문 (본문이 없으면 `""` 또는 빈 배열, `null`은 아님) | `ConnectionError`, `ProtocolError` (`ResponseCode` 포함) |
| `NopeWebRequest.SendUniTask(request)` (`SendAwaitable`) | 핸들러를 읽을 수 있는 같은 요청 | `ConnectionError`, `ProtocolError`, `DataProcessingError` |
| `request.ToResult()` (`yield return request.SendWebRequest()` 이후) | 같은 요청 | 위와 같음 |
| `NopeJson.FromJson<T>(json)`, `NopeJson.FromJsonOverwrite(json, obj)` | 객체 | `EmptyJson` (`null`, `""` 또는 공백), `InvalidJson` (`JsonUtility`의 메시지 포함) |

**헤더, POST, 타임아웃, 서버의 에러 본문이 필요하면 `Send*`를 쓰세요.** `GetText*` / `GetBytes*`는 요청을 dispose하므로 `ProtocolError` 뒤에는 응답의 본문과 헤더가 남아 있지 않습니다. `Send*`에서는 요청이 호출자의 것이라 실패한 뒤에도 읽을 수 있습니다:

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

- **소유권.** `GetText*` / `GetBytes*`는 요청을 만들고 항상 dispose합니다. `Send*`와 `ToResult`는 절대 dispose하지 않습니다: 요청은 호출자의 것입니다(`using`). `Send*`가 대기 중일 때 dispose하지 말고 대신 취소하세요.
- **취소는 실패가 아닙니다.** 취소된 토큰은 요청을 abort하고 `OperationCanceledException`을 던지며, `NopeError`가 되는 일은 없습니다. 다른 스레드에서 취소된 토큰(`CancelAfter`)은 메인 스레드에서 abort합니다. 예외는 취소한 순간이 아니라 Unity가 abort된 요청을 완료한 시점에 도착합니다.
- **버그는 예외로 남습니다**: `null` url·요청·객체, 두 번 보낸 요청, 요청이 끝나기 전의 `ToResult`.
- **Unity 자체의 예외는 그대로 전달됩니다.** `UnityWebRequest.Get`은 파싱할 수 없는 URL(`"http://"`, `"http://[bad"`)에 `UriFormatException`을 던지고, 루프백 주소가 아닌 호스트로 평문 `http://`를 보내면 *Player Settings › Allow downloads over HTTP*가 허용하지 않는 한 `InvalidOperationException`("Insecure connection not allowed")을 던집니다. 그 밖의 잘못된 URL(`""`, `"not a url"`)은 `ConnectionError`로 돌아옵니다. 원격 설정에서 온 URL은 데이터입니다: 호출하기 전에 `Uri.TryCreate`로 확인하세요.
- **`Success`는 Unity가 보고한 그대로입니다.** `DataProcessingError`는 디코딩하는 핸들러(AssetBundle, 텍스처, 오디오)가 디코딩할 수 없는 데이터를 받았을 때 나옵니다. `GetText*` / `GetBytes*`는 버퍼를 쓰므로 이를 반환하지 않습니다. `ReceiveData`가 `false`를 반환하는 `DownloadHandlerScript`는 Unity 2022.3과 6000.0에서 `Success`로 끝나므로(6000.6부터는 `DataProcessingError`), 그런 핸들러는 실패 상태를 스스로 기록해야 합니다. `ConnectionError`는 리디렉션 초과("Redirect limit exceeded", 마지막 3xx 코드가 `ResponseCode`에 담김)도 포함합니다.
- **JSON.** 공백만 있는 텍스트는 `""`처럼 `EmptyJson`입니다. 맨 앞의 바이트 순서 표시(U+FEFF) 하나는 무시됩니다: 본문이 UTF-8 BOM으로 시작하면 `downloadHandler.text`에 그대로 남고, `JsonUtility`는 이를 거부하기 때문입니다. `JsonUtility`가 생성할 수 없는 타입(`MonoBehaviour`나 `ScriptableObject` 같은 `UnityEngine.Object`, 추상 클래스, 인터페이스)은 어떤 텍스트든 `InvalidJson`입니다: 그 호출을 한 번 테스트하면 드러나는 버그이므로, 그런 테스트 없이 모든 `InvalidJson`을 손상된 파일로 취급하지 마세요. `JsonUtility`가 채우지 않는 타입(`int`, `List<T>`, `Dictionary<,>`)은 비어 있거나 기본값인 성공이고, 타입이 맞지 않는 멤버는 보고되지 않습니다(`int` 필드에 문자열이 오면 0): 내용은 `Ensure`나 `Bind`로 검증하세요.
- **네임스페이스.** 여기 있는 모든 것(타입과 `ToResult` 확장 메서드)은 옵트인 네임스페이스 `NOPE.Runtime.UnityKit`에 있습니다. `NOPE.Runtime.Core.Result`와 `NOPE.Runtime.Core.Maybe`에는 새 확장 메서드가 추가되지 않습니다. 직접 만든 `ToResult(this UnityWebRequest)`는 계속 동작합니다: `NOPE.Runtime.UnityKit`을 import하지 않는 파일은 영향이 없고, 호출하는 코드 자신의 네임스페이스에 있는 헬퍼는 import하더라도 우선합니다. `NOPE.Runtime.UnityKit`과 그런 헬퍼가 있는 다른 네임스페이스를 함께 import한 파일에서는 CS0121이 납니다. 호출을 한정하거나 import 하나를 빼세요. 마지막 세그먼트가 `Unity`가 아니라 `UnityKit`이므로, 네임스페이스가 `NOPE.Runtime` 아래에 있는 코드에서도 `Unity.Collections`나 `Unity.Mathematics`가 그대로 해석됩니다.
- **컴파일되는 곳.** 어댑터는 `NOPE.Runtime` 어셈블리에 포함됩니다(새 어셈블리 참조 없음). `NopeError`와 동기 어댑터에는 define이 필요 없고, 요청 메서드는 `NOPE_UNITASK`(`…UniTask`)와 `NOPE_AWAITABLE`(`…Awaitable`)용이 있습니다. 내장 모듈 `com.unity.modules.unitywebrequest`나 `com.unity.modules.jsonserialize`를 비활성화한 프로젝트도 그 어댑터 없이 컴파일됩니다.
- **사용하지 않을 때의 비용.** 이 모듈들이 있는 모든 프로젝트에 컴파일되므로, 어댑터를 호출하지 않는 IL2CPP 빌드에도 들어갑니다: *Minimal* 관리 코드 스트리핑(Unity IL2CPP 기본값)에서 약 +50 KB, `NOPE_AWAITABLE`에서는 최대 약 +150 KB의 코드입니다(측정한 두 프로젝트에서 +83 KB와 +150 KB; macOS arm64, Unity 6000.0.85f2; [PR #151](https://github.com/kwan3854/Unity-NOPE/pull/151)에서 측정). *High* 스트리핑에서는 코드가 남지 않습니다: 어댑터가 있든 없든 `GameAssembly`의 크기가 바이트 단위까지 같습니다. 데스크톱 Linux x64 IL2CPP에서 두 모듈이 활성화된 전체 NOPE 코드 크기(UniTask 및 양쪽 define)는 CI 코드 크기 게이트가 추적합니다. 아직 측정하지 않은 것: UniTask 버전의 어댑터 단독 차이, 그리고 iOS, Android, WebGL에서 *Strip Engine Code*가 제거하는 네이티브 엔진 모듈(`UnityWebRequest`, `JSONSerialize` — #214에서 추적). 모듈이 활성화되어 있는 동안 `NOPE.Runtime`이 이 모듈들을 참조합니다.
- **사용할 때의 비용.** 성공 경로에서 어댑터 자체의 할당은 없습니다: `ToResult`와 `NopeError`는 아무것도 할당하지 않고, 요청은 Unity가 그 요청에 할당하는 것만 할당합니다.

설계와 전체 동작: [docs/design/09-unity-adapters.md](../../../../docs/design/09-unity-adapters.md), [동작 계약 13절](../../../../docs/testing/behavior-contract.md#13-unity-adapters-added-in-147).
