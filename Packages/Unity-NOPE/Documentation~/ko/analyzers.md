# 분석기

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../analyzers.md) · **한국어** · [日本語](../ja/analyzers.md) · [中文](../zh-CN/analyzers.md)</sub>

패키지에는 Roslyn 분석기 다섯 개가 들어 있습니다(`Runtime/Analyzers/NOPE.Analyzers.dll`). 따로 설치할 것은 없습니다. Unity가 `NOPE.Runtime`을 참조하는 어셈블리에서 분석기를 실행하며, Unity 2022.3, 6000.0, 6000.6, Unity 7 알파에서 로드됩니다. `NOPE.Runtime`은 자동으로 참조되므로, `Assembly-CSharp`와 `.asmdef`가 `NOPE.Runtime`을 참조하는 모든 어셈블리가 대상입니다. `NOPE.Runtime`을 참조하지 않는 어셈블리에서는 아무것도 보고하지 않고, DLL은 플레이어 빌드에 포함되지 않습니다.

| 규칙 | 기본값 | 보고하는 것 |
|---|---|---|
| `NOPE001` | Warning | 문장이 `Result<T, E>`를 버려서 실패가 사라지는 경우. 결과가 `Task`, `ValueTask`, `UniTask`, `Awaitable` 안에 있어도, `await` 여부와 관계없이 보고합니다. |
| `NOPE002` | 꺼짐 | `await`가 있는 `try` 블록 뒤에 `catch (Exception)` 또는 타입 없는 `catch`가 오는 경우. 작업을 취소하면 `OperationCanceledException`이 발생하는데, 이 catch가 그것을 일반 실패처럼 처리합니다. |
| `NOPE006` | 꺼짐 | NOPE 메서드가 동기 콜백으로 받는 `async` 람다. `Action`으로 받으면 `async void`로 실행됩니다. 람다가 끝나기 전에 체인이 계속되고, 람다 안의 예외는 동기화 컨텍스트로 갑니다. `Func`로 받으면 그 태스크가 반환값 안에 들어가고(`Map`이 `Result<Task<X>, E>`를 반환) 아무도 await하지 않습니다. 맞는 비동기 오버로드가 없을 때 생깁니다. 예를 들어 `NOPE_UNITASK`도 `NOPE_AWAITABLE`도 없는 프로젝트입니다. |
| `NOPE007` | 꺼짐 | `default(Result<T, E>)` 또는 `new Result<T, E>()`. 이 값은 오류가 `default(E)`(참조 타입이면 `null`)인 실패이며, 어떤 코드도 이 결과를 고르지 않았습니다. |
| `NOPE008` | 꺼짐 | `Success(null)`, `Failure(null)`, 또는 `Result<T, E>`로 변환되는 상수 `null`. 런타임은 이 인자를 검사하지 않으므로, `Value`나 `Error`를 읽는 코드가 `null`을 받습니다. |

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

// NOPE_UNITASK도 NOPE_AWAITABLE도 없는 프로젝트에서:
Save(data).Tap(async x => await UploadAsync(x));     // NOPE006: async void, 체인이 기다리지 않음
Load(id).Map(async x => await ScoreAsync(x));        // NOPE006: 아무도 await하지 않는 Result<Task<int>, E>
Load(id).Tap(new Action<int>(async x => await UploadAsync(x)));   // 모든 빌드에서 NOPE006

// NOPE_UNITASK나 NOPE_AWAITABLE이 있으면 위의 두 줄은 람다를 await하는 NOPE의 비동기 오버로드로 갑니다: 괜찮음
await Load(id).Match(async x => await ShowAsync(x), async e => await LogAsync(e));   // 괜찮음: Match가 태스크를 돌려줌

return default(Result<Level, string>);       // NOPE007: 오류가 null인 실패
return new Result<Level, string>();          // NOPE007
Result<Level, string> level = default;       // 괜찮음: default 리터럴, 읽기 전에 대입됨

return Result<Level, string>.Failure(null);  // NOPE008: Error를 읽는 코드가 null을 받음
return null;                                 // NOPE008, Result<int, string>을 반환하는 메서드에서
return Result<int?, string>.Success(null);   // 괜찮음: 타입이 null을 의도했다고 말함
```

**일부러 보고하지 않는 것.**

- `NOPE001`: `_ = 호출`, 대입, `return`, 인자, 마지막 호출이 다른 값을 반환하는 체인(`Match`, `TryGetValue` 등). `mock.Verify(s => s.Save())`처럼 식 트리가 되는 람다: 그 자리에서는 아무것도 실행되지 않고, 식 트리 안에서는 `_ =`가 컴파일되지 않습니다. `Assert.Throws(() => Save())`처럼 NUnit이 테스트 대리자로 받는 람다.
- `NOPE006`: NOPE의 비동기 오버로드가 받은 람다. `NOPE_UNITASK`나 `NOPE_AWAITABLE`이 있으면 `Tap(async x => ...)`은 `Func<T, UniTask>` 또는 `Func<T, Awaitable>`을 받아 await합니다. 메서드가 태스크를 호출자에게 돌려주는 `Func`(`Match`, `Finally`). 콜백이 아니라 값인 람다(`Result<Func<Task>, E>.Success(async () => ...)`). 호출 전에 만든 델리게이트(`Action<int> a = async x => ...; result.Tap(a);`): 그 타입은 코드가 직접 고른 것입니다. 메서드 그룹, 그리고 `NOPE.Runtime` 밖 메서드의 호출(`List<T>.ForEach`, 직접 만든 확장 메서드).
- `NOPE007`: `default` 리터럴. 대입하는 분기들 앞의 `Result<T, E> r = default;`나 선택적 매개변수 `= default`. `null`인 `default(Result<T, E>?)`. 대입되지 않는 필드. **테스트 코드는 분석하지 않습니다**(NUnit을 참조하는 어셈블리). 테스트는 동작을 고정하려고 일부러 기본값 `Result`를 만듭니다.
- `NOPE008`: `null`을 담도록 선언된 타입 인자: `int?`, 또는 nullable 컨텍스트의 `string?`. 상수가 아닌 `null`(변수, 호출). `SuccessIf`, `FailureIf` 등 다른 팩터리. 테스트 코드는 `NOPE007`과 같이 분석하지 않습니다.
- `NOPE002`: `when` 필터가 있는 catch, 앞에 모든 `OperationCanceledException`을 받는 절이 있는 catch(필터 없는 `catch (OperationCanceledException)`, `catch (Exception e) when (e is OperationCanceledException)`, UniTask의 `when (e.IsOperationCanceledException())`), 앞에 `catch (OperationCanceledException) when (token.IsCancellationRequested)`처럼 `CancellationToken`을 보는 필터가 달린 절이 있는 catch(자기 취소와 타임아웃을 구별하는 흔한 방법), 다시 던지는 catch 블록(`throw;`, `throw e;`, `OperationCanceledException`을 던지는 경우, `ExceptionDispatchInfo.Capture(e).Throw()`, 블록 안의 `try`/`finally` 안에서 던지는 경우 포함), 취소를 확인하는 catch 블록(`OperationCanceledException`, `IsCancellationRequested`, `ThrowIfCancellationRequested`, UniTask의 `IsOperationCanceledException()`), 자체 `await`가 없거나 UniTask의 `SuppressCancellationThrow()`(취소를 값으로 돌려줌)만 await하는 `try` 블록, `catch (IOException)`처럼 더 좁은 catch.

**알려진 한계.**

- `NOPE001`은 태스크가 값 없는 태스크로 쓰이면 결과를 놓칩니다. `Task t = SaveAsync(); await t;`, 메서드 `Task Run() => SaveAsync();`, `Func<Task> f = () => SaveAsync();`, `await SaveUniTask().AsUniTask();`가 그렇습니다. 다른 값 안도 보지 않습니다. 튜플, 배열, `Task.WhenAll(...)`, `SuppressCancellationThrow()`, `Maybe<Result<T, E>>`가 그렇습니다. `Maybe<T>`와 다른 라이브러리의 결과 타입은 대상이 아닙니다.
- `NOPE001`은 결과를 담은 태스크들에 대한 `await Task.WhenAny(a, b);`를 보고합니다. 그 문장이 먼저 끝난 태스크를 버리기 때문입니다. 태스크를 나중에 읽는다면 `_ = await Task.WhenAny(a, b);`로 쓰세요.
- `NOPE006`은 컴파일러가 고른 오버로드를 읽습니다. 그래서 같은 줄이 `NOPE_UNITASK`와 `NOPE_AWAITABLE`이 없는 빌드에서는 보고되고, 둘 중 하나가 있는 빌드에서는 보고되지 않습니다. 플랫폼마다 define이 다른 프로젝트는 일부 빌드에서만 이 보고를 봅니다. 호출 자리에서 만든 델리게이트(`new Action<T>(async x => ...)`나 캐스트)는 모든 빌드에서 보고됩니다. 호출 전에 지역 변수나 필드에 담은 람다는 따라가지 않습니다. 이 규칙이 아는 태스크 타입은 .NET(`Task`, `ValueTask`), UniTask(`UniTask`, `UniTaskVoid`), Unity(`Awaitable`)의 것이며, 프로젝트가 직접 만든 태스크 형식 타입은 보고하지 않습니다.
- `NOPE007`은 값을 만드는 식만 봅니다. 결과의 배열(`new Result<T, E>[n]`), 대입되지 않는 필드, `Result`가 채워지는 제네릭 메서드의 `default(T)`는 보고하지 않습니다.
- `NOPE008`은 상수 `null`만 봅니다. `null`을 담은 변수는 보고하지 않습니다.
- `NOPE002`는 모든 예외를 받는 catch만 봅니다. `catch (SystemException)`도 취소를 삼키지만 보고하지 않습니다. 조건은 판단하지 않습니다. `if (e is IOException) throw;`는 다시 던지는 것으로 칩니다. 토큰을 보는 필터는 믿습니다. `catch (OperationCanceledException) when (token.IsCancellationRequested)` 뒤에서는 다른 토큰의 취소가 보고 없이 모든 예외를 받는 catch에 도달합니다. 안쪽 `try`가 취소를 직접 처리해도 그 안의 `await`는 바깥 `try`의 `await`로 칩니다.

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

`NOPE006`, `NOPE007`, `NOPE008`도 같은 방식으로 꺼져 있으며, 각각 그 규칙을 이름으로 지정한 줄이 켭니다. 기본 심각도는 `Info`이고, 그 줄이 프로젝트가 원하는 심각도를 정합니다. 규칙을 기본으로 켜거나 기본으로 경고로 만드는 것은 메인테이너가 결정하므로(CONTRIBUTING.md), 둘 다 프로젝트가 고릅니다. `.globalconfig`에서는:

```ini
is_global = true
dotnet_diagnostic.NOPE006.severity = warning
dotnet_diagnostic.NOPE007.severity = warning
dotnet_diagnostic.NOPE008.severity = warning
```

ruleset에서는 `<Rule Id="NOPE006" Action="Warning" />`이고, `NOPE007`과 `NOPE008`도 같습니다. Unity 밖에서는 같은 `dotnet_diagnostic` 줄을 `.editorconfig`의 `[*.cs]` 섹션에 써도 됩니다. Unity 콘솔은 경고와 오류를 보여 주고, `Info`(`suggestion`)는 IDE에서만 보입니다.

- `Assets/Default.ruleset`은 프로젝트의 모든 어셈블리에 적용됩니다. `.asmdef` 옆의 `.ruleset` 파일은 그 어셈블리에 적용되며, 그 어셈블리에서는 `Default.ruleset`을 대신합니다.
- `Assets/Default.globalconfig`도 모든 어셈블리에 적용되며, `.asmdef` 옆의 `.globalconfig`가 그 어셈블리에서 이를 대신합니다. ruleset은 `.globalconfig`를 대신하지 않으므로, 한 규칙은 두 파일 중 한 곳에만 쓰세요.
- `Action`은 `Error`, `Warning`, `Info`, `Hidden`, `None`(끔) 중 하나입니다. `.globalconfig`의 값은 `error`, `warning`, `suggestion`, `silent`, `none`입니다.
- 모든 규칙의 범주는 `NOPE`입니다. `dotnet_analyzer_diagnostic.category-NOPE.severity`는 `NOPE001`을 설정하고, 다른 범주에 대한 줄은 이 규칙들에 닿지 않습니다.
- `-warnaserror+`로 컴파일하는 어셈블리에서는 같은 `csc.rsp`의 `-warnaserror-:NOPE001`이 `NOPE001`을 경고로 유지합니다. `-warnaserror+:NOPE002`는 규칙을 이름으로 지정하므로 `NOPE002`를 오류로 켭니다. `-warnaserror+:NOPE006`(또는 `NOPE007`, `NOPE008`)도 마찬가지입니다. 이 옵션은 일반 `-warnaserror+` 뒤에 쓰세요. 컴파일러는 일반 `-warnaserror+`보다 앞에 온 `-warnaserror+:<id>` 옵션을 버립니다.

**한 곳만 억제하기.** 해당 줄을 `#pragma warning disable NOPE001`로 감싸거나 멤버에 `[SuppressMessage("NOPE", "NOPE001")]`을 붙입니다. `csc.rsp`의 `-nowarn:NOPE001`은 그 어셈블리에서 규칙을 끕니다.
