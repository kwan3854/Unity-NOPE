# 분석기

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../analyzers.md) · **한국어** · [日本語](../ja/analyzers.md) · [中文](../zh-CN/analyzers.md)</sub>

패키지에는 Roslyn 분석기 두 개가 들어 있습니다(`Runtime/Analyzers/NOPE.Analyzers.dll`). 따로 설치할 것은 없습니다. Unity가 `NOPE.Runtime`을 참조하는 어셈블리에서 분석기를 실행하며, Unity 2022.3, 6000.0, 6000.6, Unity 7 알파에서 로드됩니다. `NOPE.Runtime`은 자동으로 참조되므로, `Assembly-CSharp`와 `.asmdef`가 `NOPE.Runtime`을 참조하는 모든 어셈블리가 대상입니다. `NOPE.Runtime`을 참조하지 않는 어셈블리에서는 아무것도 보고하지 않고, DLL은 플레이어 빌드에 포함되지 않습니다.

| 규칙 | 기본값 | 보고하는 것 |
|---|---|---|
| `NOPE001` | Warning | 문장이 `Result<T, E>`를 버려서 실패가 사라지는 경우. 결과가 `Task`, `ValueTask`, `UniTask`, `Awaitable` 안에 있어도, `await` 여부와 관계없이 보고합니다. |
| `NOPE002` | 꺼짐 | `await`가 있는 `try` 블록 뒤에 `catch (Exception)`, `catch (SystemException)` 또는 타입 없는 `catch`가 오는 경우. 작업을 취소하면 `OperationCanceledException`이 발생하는데, 이 catch가 그것을 일반 실패처럼 처리합니다. |

```csharp
Save(data);                         // NOPE001
await SaveAsync(data);              // NOPE001
store?.Save(data);                  // NOPE001
button.onClick.AddListener(() => Save(data));   // NOPE001: 핸들러가 결과를 버림

_ = Save(data);                     // 괜찮음: 버린다는 것을 명시
return Save(data);                  // 괜찮음
Log(Save(data));                    // 괜찮음: 인자로 전달
Save(data).Match(ok => 1, e => 0);  // 괜찮음: 체인의 마지막 값이 Result가 아님

try { await LoadAsync(token); }
catch (Exception e) { return e.Message; }   // NOPE002: 취소된 로드가 실패로 바뀜

try { await LoadAsync(token); }
catch (Exception e) { throw new LoadException(e); }   // NOPE002: 호출자에게도 실패로 보임

try { await LoadAsync(token); }
catch (OperationCanceledException) { throw; }
catch (Exception e) { return e.Message; }   // 괜찮음

try { await LoadAsync(token); }
catch (Exception e) when (!(e is OperationCanceledException)) { return e.Message; }   // 괜찮음

try { await LoadAsync(token); }
catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
catch (Exception e) { return e.Message; }   // 괜찮음: 여기서는 타임아웃을 일부러 실패로 다룸
```

**일부러 보고하지 않는 것.**

- `NOPE001`: `_ = 호출`, 대입, `return`, 인자, 마지막 호출이 다른 값을 반환하는 체인(`Match`, `TryGetValue` 등). `mock.Verify(s => s.Save())`처럼 식 트리가 되는 람다: 그 자리에서는 아무것도 실행되지 않고, 식 트리 안에서는 `_ =`가 컴파일되지 않습니다. `Assert.Throws(() => Save())`처럼 NUnit이 테스트 대리자로 받는 람다.
- `NOPE002`: `when` 필터가 있는 catch. 앞에 호출자 자신의 취소를 받는 절이 있는 catch: 필터 없는 `catch (OperationCanceledException)`, `catch (SystemException)`, `catch (Exception)`, `catch`, 또는 그 취소에 대해 참인 필터가 달린 같은 절. 그런 필터는 `e is OperationCanceledException`, UniTask의 `e.IsOperationCanceledException()`, `token.IsCancellationRequested`(어느 토큰이든: `source.Token`, `GetToken()`), `e.CancellationToken == token` 또는 `e.CancellationToken.Equals(token)`(`CancellationToken.None`이나 `default`와의 비교는 제외: 어떤 소스도 그 토큰을 취소하지 않습니다), 이 중 하나를 포함한 `||`, 두 개를 묶은 `&&`이며, 자기 취소와 타임아웃을 구별하는 흔한 방법입니다. 다시 던지는 catch 블록(`throw;`, `throw e;`, `OperationCanceledException`을 던지는 경우, `ExceptionDispatchInfo.Capture(e).Throw()`, 블록 안의 `try`/`finally` 안에서 던지는 경우 포함), 취소를 확인하는 catch 블록(`OperationCanceledException`, `IsCancellationRequested`, `ThrowIfCancellationRequested`, UniTask의 `IsOperationCanceledException()`, `task.IsCanceled`, `TaskStatus.Canceled`, `UniTaskStatus.Canceled`, UniTask의 `status.IsCanceled()`). 자체 `await`가 없는 `try` 블록, 또는 await가 UniTask의 `SuppressCancellationThrow()`(취소를 값으로 돌려줌)뿐이거나 취소를 붙잡아 두는 안쪽 `try` 안에만 있는 `try` 블록. 안쪽 `try`는 그 안의 한 절이 취소를 받고, 그 절도, 앞선 절 가운데 취소를 받을 수 있는 절도 다시 던지거나 취소를 확인하지 않을 때 취소를 붙잡아 둡니다(앞선 `catch (IOException) { throw; }`는 세지 않습니다). `catch (IOException)`처럼 더 좁은 catch.

**알려진 한계.**

- `NOPE001`은 태스크가 값 없는 태스크로 쓰이면 결과를 놓칩니다. `Task t = SaveAsync(); await t;`, 메서드 `Task Run() => SaveAsync();`, `Func<Task> f = () => SaveAsync();`, `await SaveUniTask().AsUniTask();`가 그렇습니다. 다른 값 안도 보지 않습니다. 튜플, 배열, `Task.WhenAll(...)`, `SuppressCancellationThrow()`, `Maybe<Result<T, E>>`가 그렇습니다. `Maybe<T>`와 다른 라이브러리의 결과 타입은 대상이 아닙니다.
- `NOPE001`은 결과를 담은 태스크들에 대한 `await Task.WhenAny(a, b);`를 보고합니다. 그 문장이 먼저 끝난 태스크를 버리기 때문입니다. 태스크를 나중에 읽는다면 `_ = await Task.WhenAny(a, b);`로 쓰세요.
- `NOPE001`은 함수 포인터(`delegate*<Result<T, E>>`, unsafe 코드)를 통한 호출을 보지 못합니다. 분석기가 기준으로 삼는 Roslyn 3.8에는 그 호출에 해당하는 operation이 없습니다.
- `NOPE002`는 조건을 판단하지 않습니다. `if (e is IOException) throw;`는 다시 던지는 것으로 치지만, 취소는 이 `if`를 통과하지 못합니다. 생김새가 같은 `return e is IOException ? 0 : throw e;`는 모든 취소를 그대로 넘깁니다. 둘을 구별하려면 취소에 대해 조건을 계산해야 하는데, 이 규칙은 그렇게 하지 않습니다.
- `NOPE002`는 어느 토큰이 호출자의 것인지 모릅니다. `catch (OperationCanceledException) when (token.IsCancellationRequested)` 뒤에서는 다른 토큰의 취소가 보고 없이 모든 예외를 받는 catch에 도달합니다. 연결된 토큰 소스(linked token source)를 거친 취소에는 `when (e.CancellationToken == token)`이 거짓입니다. 필터가 어느 예외의 토큰을 비교하는지도 확인하지 않습니다: 잡은 예외가 아닌 다른 예외 `other`의 `when (other.CancellationToken == token)`도 똑같이 셉니다.
- `NOPE002`는 읽을 수 없는 필터 뒤의 모든 예외를 받는 catch를, 호출자의 취소에 대해 거짓인 필터(`when (!token.IsCancellationRequested)`, 타임아웃용 절) 뒤에서처럼 보고합니다: `when (IsMine(e))`, `when (token.IsCancellationRequested == true)`, `when (Equals(e.CancellationToken, token))`, `when (e.CancellationToken.Equals((object)token))`. 그런 필터가 호출자의 취소를 받는다면 그 자리에서 보고를 억제하세요.

**심각도.** `NOPE001`은 경고입니다. Unity 콘솔에 표시되며, 그것만으로는 컴파일을 멈추지 않습니다.

> **프로젝트가 경고를 오류로 처리한다면, 결과를 무시한 곳에서 이제 컴파일이 실패합니다.** `csc.rsp`에 `-warnaserror+`가 있거나, `.globalconfig`가 모든 분석기 진단을 올리는 경우(`dotnet_analyzer_diagnostic.severity = error`)가 그렇습니다. 결과를 처리하거나, `_ =`로 버리거나, 한 줄로 규칙을 `Info`로 낮추세요.

ruleset(`Assets/Default.ruleset`)에서는 `<Rule Id="NOPE001" Action="Info" />` 한 줄입니다.

```xml
<?xml version="1.0" encoding="utf-8"?>
<RuleSet Name="NOPE" ToolsVersion="15.0">
  <Rules AnalyzerId="NOPE.Analyzers" RuleNamespace="NOPE.Analyzers">
    <Rule Id="NOPE001" Action="Info" />
  </Rules>
</RuleSet>
```

`.globalconfig`(`Assets/Default.globalconfig`)에서는 `dotnet_diagnostic.NOPE001.severity = suggestion` 한 줄입니다.

```ini
is_global = true
dotnet_diagnostic.NOPE001.severity = suggestion
```

`.globalconfig` 줄은 Roslyn 3.11 이상의 컴파일러가 필요합니다. 그때부터 규칙을 지정한 줄이 `dotnet_analyzer_diagnostic.severity`보다 우선합니다. CI가 테스트하는 모든 Unity 버전에 해당 컴파일러가 들어 있습니다. Unity 2022.3.62f2와 6000.0.85f2는 Roslyn 4.3.1, 6000.6.12f1은 4.10.0, Unity 7 알파는 5.6.0입니다. Roslyn 3.8이나 3.9에서는 모든 분석기에 대한 줄이 우선하므로 무시한 결과가 계속 오류로 남습니다. 그 경우 ruleset 줄이나 `csc.rsp`의 `-nowarn:NOPE001`을 쓰세요. 이 둘과 `dotnet_analyzer_diagnostic.category-NOPE.severity`, 아래의 위치별 억제는 모든 컴파일러에서 동작합니다.

`NOPE002`는 꺼져 있습니다. 켜면 `Assembly-CSharp`와 NOPE를 참조하는 모든 어셈블리에서 `await` 뒤의 `catch (Exception)`마다 보고하므로, 원하는 프로젝트만 켭니다. ruleset에서는 `<Rule Id="NOPE002" Action="Warning" />`, `.globalconfig`에서는 `dotnet_diagnostic.NOPE002.severity = warning`입니다. `NOPE002`를 이름으로 지정한 줄만 이 규칙을 켭니다. `-warnaserror+`, `dotnet_analyzer_diagnostic.severity`, `dotnet_analyzer_diagnostic.category-<이름>.severity`는 어떤 값이든 이 규칙을 켜지 않습니다.

- `Assets/Default.ruleset`은 프로젝트의 모든 어셈블리에 적용됩니다. `.asmdef` 옆의 `.ruleset` 파일은 그 어셈블리에 적용되며, 그 어셈블리에서는 `Default.ruleset`을 대신합니다.
- `Assets/Default.globalconfig`도 모든 어셈블리에 적용되며, `.asmdef` 옆의 `.globalconfig`가 그 어셈블리에서 이를 대신합니다. ruleset은 `.globalconfig`를 대신하지 않으므로, 한 규칙은 두 파일 중 한 곳에만 쓰세요. `Assets/Default.globalconfig`는 Unity 6000.0과 Unity 7 알파에서 측정했고, Unity 2022.3에서는 확인되지 않았습니다. 2022.3에서 CI가 확인하는 것은 `.asmdef` 옆의 `.globalconfig`입니다.
- `Action`은 `Error`, `Warning`, `Info`, `Hidden`, `None`(끔) 중 하나입니다. `.globalconfig`의 값은 `error`, `warning`, `suggestion`, `silent`, `none`입니다.
- 두 규칙의 범주는 `NOPE`입니다. `dotnet_analyzer_diagnostic.category-NOPE.severity`는 `NOPE001`을 설정하고, 다른 범주에 대한 줄은 이 규칙들에 닿지 않습니다.
- `-warnaserror+`로 컴파일하는 어셈블리에서는 같은 `csc.rsp`의 `-warnaserror-:NOPE001`이 `NOPE001`을 경고로 유지합니다. `-warnaserror+:NOPE002`는 규칙을 이름으로 지정하므로 `NOPE002`를 오류로 켭니다.

**한 곳만 억제하기.** 해당 줄을 `#pragma warning disable NOPE001`로 감싸거나 멤버에 `[SuppressMessage("NOPE", "NOPE001")]`을 붙입니다. `csc.rsp`의 `-nowarn:NOPE001`은 그 어셈블리에서 규칙을 끕니다.
