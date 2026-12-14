# 비동기 지원

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../async.md) · **한국어** · [日本語](../ja/async.md) · [中文](../zh-CN/async.md)</sub>

## NOPE_UNITASK 또는 NOPE_AWAITABLE

**`NOPE_UNITASK`**를 정의하면 Map/Bind/등에 대한 `UniTask<Result<T,E>>` / `UniTask<Maybe<T>>` 오버로드가 추가됩니다.  
**`NOPE_AWAITABLE`**(Unity6+)를 정의하면 `Awaitable<Result<T,E>>` / `Awaitable<Maybe<T>>` 오버로드가 추가됩니다.

스크립팅 심볼은 빌드 타깃마다 따로 저장됩니다(Player Settings → *Other Settings* → *Scripting Define Symbols*). Standalone에 `NOPE_UNITASK`를 정의한 프로젝트는 Android로 전환하면 비동기 오버로드를 잃고, 빌드가 비동기 호출에서 컴파일 오류로 멈춥니다. 출시하는 모든 빌드 타깃에 심볼을 정의하세요([K-1](../../../../docs/design/03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)). 다른 빌드 타깃에는 정의된 심볼이 활성 빌드 타깃에 없으면 에디터가 경고합니다([심볼 정의](getting-started.md#심볼-정의)).

## 두 심볼을 함께 정의하기

`NOPE_UNITASK`와 `NOPE_AWAITABLE`을 함께 정의할 수 있습니다. 이 경우 많은 비동기 오버로드가 `UniTask`용과 `Awaitable`용으로 두 번씩 존재하고, `async` 람다에는 자체 반환 타입이 없습니다. 호출의 다른 부분이 백엔드를 정해 주지 않으면 C#은 둘 중 하나를 고르지 못하고 CS0121("The call is ambiguous")을 보고합니다. `async` 람다를 다음에 전달할 때 이런 일이 생깁니다:

- 태스크가 아닌 일반 `Result<T, E>` 또는 `Maybe<T>`의 메서드(`Map`, `Bind`, `Tap`, `Match`, ...),
- 태스크가 아닌 일반 시퀀스의 메서드(비동기 조건자를 받는 `TryFirst` / `TryLast`, 비동기 선택자를 받는 `Choose`),
- 정적 팩터리 메서드: `Result.Of`, `Result.SuccessIf`, `Result.FailureIf`.

태스크(`UniTask` 또는 `Awaitable`)에 대해 호출하면 백엔드가 이미 정해져 있으므로 `async` 람다가 평소처럼 컴파일됩니다. `uniTaskResult.Map(async x => await LoadAsync(x))`는 `UniTask` 오버로드에 바인딩됩니다.

두 심볼을 함께 정의했을 때 무엇이 어디에 바인딩되는지는 다음과 같습니다(#159). Unity 6000.0.85f2(Roslyn 4.3.1)와 C# 9의 .NET SDK 컴파일러로 측정했으며 두 컴파일러의 메시지는 같습니다. Unity 7 알파의 컴파일러(7000.0.0a23, Roslyn 5.6.0)도 C# 9와 기본값인 C# 14에서 같은 37곳을 보고했습니다(1.7.0에서 `TapError`와 `Check`가 추가되기 전이며, 추가된 2곳도 같은 형태입니다). [`Assets/Tests/BothDefines/BothDefinesCallSites.cs`](../../../../Assets/Tests/BothDefines/BothDefinesCallSites.cs)에는 이 표의 행과 리시버에 대해 콜백을 받는 모든 비동기 연산자 계열의 호출 598개가 있습니다. 컴파일되는 559개는 각각 바인딩되는 오버로드가 고정되어 있고, 나머지 39개는 CS0121입니다. CI가 이 파일을 컴파일하고 둘 다 확인합니다:

| 인수 | 일반 `Result<T, E>`, `Maybe<T>`, 시퀀스, 정적 팩터리 | `UniTask<Result<T, E>>`, `UniTask<Maybe<T>>`, ... | `Awaitable<Result<T, E>>`, `Awaitable<Maybe<T>>`, ... |
|---|---|---|---|
| `async x => ...` | **CS0121** | `UniTask` 오버로드 | `Awaitable` 오버로드 |
| 메서드 그룹 `LoadAsync` | `LoadAsync`가 반환하는 쪽 | `UniTask` 오버로드 ¹ | `Awaitable` 오버로드 ¹ |
| `async` 없이 태스크를 반환하는 람다 `x => LoadAsync(x)` | 람다가 반환하는 쪽 | `UniTask` 오버로드 ¹ | `Awaitable` 오버로드 ¹ |
| 동기 람다 `x => x + 1` | 동기 오버로드 | `UniTask` 오버로드 | `Awaitable` 오버로드 |

¹ 리시버와 같은 쪽을 반환할 때입니다. 다른 쪽을 반환하는 콜백은 심볼을 하나만 정의하든 둘 다 정의하든 모호하지 않지만, 비동기 오버로드에 바인딩되지도 않습니다. `uniTaskResult.Map(x => LoadAwaitable(x))`는 동기 `Map`에 바인딩되어 `UniTask<Result<Awaitable<T>, E>>`를 반환하고, `uniTaskResult.Tap(x => SaveAwaitable(x))`는 `Tap(Action<T>)`에 바인딩되어 `Awaitable`을 기다리지 않으며, `Bind`는 컴파일되지 않습니다. 이 각주의 호출은 한 번 측정했을 뿐이며(56개는 동기 오버로드에 바인딩되고 84개는 컴파일되지 않음) 호출 파일에 없으므로, CI가 확인하지 않습니다.

콜백이 두 개인 경우(`Match`, `SelectMany`)에는 다른 콜백이 동기이거나 역시 타입이 없는 `async` 람다라면 `async` 람다가 하나만 있어도 충분합니다. `result.Match(async x => await LoadAsync(x), e => "")`도 CS0121입니다. 다른 콜백이 이미 한쪽을 지정하면(메서드 그룹, 또는 `async` 없이 태스크를 반환하는 람다) 그쪽에 바인딩되어 컴파일됩니다. `UniTask<string> FallbackAsync(string error)`가 있으면 `result.Match(async x => await LoadAsync(x), FallbackAsync)`는 `UniTask`에 바인딩됩니다. CS0121은 두 후보를 모두 보여 줍니다. 예:

```
error CS0121: The call is ambiguous between the following methods or properties: 'ResultExtensions.Map<TOriginal, TNew, E>(Result<TOriginal, E>, Func<TOriginal, UniTask<TNew>>)' and 'ResultExtensions.Map<TOriginal, TNew, E>(Result<TOriginal, E>, Func<TOriginal, Awaitable<TNew>>)'
```

모호한 경우에는 다음 방법 중 하나로 컴파일러에 반환 타입을 알려 주세요:

```csharp
result.Map(async x => await LoadAsync(x));             // 두 심볼을 함께 정의하면 CS0121

result.Map(x => LoadAsync(x));                         // OK: 람다가 UniTask<T>(또는 Awaitable<T>)를 반환
result.Map(LoadAsync);                                 // OK: 메서드 그룹
result.Map((Func<int, UniTask<string>>)(async x =>     // OK: 명시적 델리게이트 타입
    await LoadAsync(x)));
Func<int, UniTask<string>> load = async x => await LoadAsync(x);
result.Map(load);                                      // OK: 타입을 지정한 지역 변수(또는 로컬 함수)
```

둘 중 하나만 정의하면 `async` 람다는 평소처럼 동작합니다. NOPE는 `NOPE_AWAITABLE`을 자동으로 정의하지 않습니다.

## 동기 ↔ 비동기 브리징

```csharp
// syncResult + asyncBinder
public static async UniTask<Result<TNew>> Bind<T,TNew>(
   this Result<T> result,
   Func<T, UniTask<Result<TNew>>> asyncBinder);

public static async Awaitable<Result<TNew>> Bind<T,TNew>(
   this Result<T> result,
   Func<T, Awaitable<Result<TNew>>> asyncBinder);
```

따라서 동기 단계를 비동기 단계로 원활하게 체이닝할 수 있습니다. 마찬가지로 **asyncResult + sync transform** 오버로드도 있습니다.

`Result`의 `Map`, `Bind`, `Tap`, `Ensure`, `Match`는 이 형태들에서도 state를 받으므로, 컨텍스트가 필요한 단계도 `CancellationToken`을 포함해 클로저 없이 받을 수 있습니다: [컨텍스트가 필요한 파이프라인](result.md#6-컨텍스트가-필요한-파이프라인). `Result`의 `OrElse`, `TapError`, `Check`와 `Maybe`의 `Map`, `Bind`, `Tap`, `Match`는 태스크를 반환하는 콜백과 함께 state를 받으며, 일반 수신자와 태스크 수신자 모두에서 쓸 수 있습니다.

## 메인 스레드 밖의 오류 핸들러 (NOPE_AWAITABLE)

NOPE는 스레드를 대신 전환하지 않습니다. `NOPE_AWAITABLE`에서 콜백이 `Awaitable`을 반환하는 `*Safe` 메서드와 `Result.Of`의 오류 핸들러는 다음 위치에서 실행됩니다(#196):

| 메서드 | 오류 핸들러가 실행되는 곳 |
|---|---|
| `MapSafe`, `BindSafe` | 호출을 시작한 스레드 종류(메인 또는 백그라운드). 대기 중인 `Awaitable<Result>` 리시버라면 리시버가 호출을 재개한 스레드 종류 |
| `TapSafe`, `Result.Of` | 콜백의 `Awaitable`이 완료되는 곳. 워커 스레드가 `AwaitableCompletionSource`를 완료하면 그 워커 |

두 경우 모두 `await` 다음 코드는 호출을 시작한 스레드 종류에서 실행됩니다. Unity API 대부분은 메인 스레드에서만 호출할 수 있고 다른 스레드에서는 `UnityException`을 던집니다. 그러니 `TapSafe`나 `Result.Of`의 핸들러에서는 Unity를 쓰지 말고 `await` 다음에 쓰세요:

```csharp
// LoadOnWorker는 워커 스레드가 완료할 수 있는 Awaitable<string>을 반환합니다.
var text = await Result.Of(LoadOnWorker, ex => ex.Message);   // 핸들러가 그 워커에서 실행될 수 있음
var shown = text.TapError(error => label.text = error);        // 호출을 메인 스레드에서 시작했다면 다시 메인 스레드
```

또는 콜백을 `async` 메서드로 만드세요. 그러면 Unity가 콜백을 호출한 스레드 종류에서 핸들러를 실행합니다.

```csharp
Func<Awaitable<string>> load = async () => await LoadOnWorker();
var text = await Result.Of(load, ex => { label.text = ex.Message; return ex.Message; });
```

`NOPE_UNITASK`에서는 모든 핸들러가 기다린 태스크가 완료되는 곳에서 실행됩니다([메인 스레드로 돌아오기](when-cfe-is-better.md#메인-스레드로-돌아오는-동작에-기대고-있을-때)). 오버로드별 규칙: [동작 계약 A6a](../../../../docs/testing/behavior-contract.md#asynchronous-overloads).

## 취소: 실패인가 취소인가

`Result.Of`, `MapSafe`, `BindSafe`, `TapSafe`는 콜백이 던진 모든 예외를 실패로 바꿉니다. `OperationCanceledException`도 그중 하나입니다. 파괴된 오브젝트의 토큰이 다운로드를 취소하면 파이프라인은 실패를 들고 계속 진행되고, 오류 핸들러가 취소와 실제 오류를 구분해야 합니다.

둘을 구분하려면 마지막 인수로 `CatchPolicy.PropagateCancellation`을 넘기세요:

```csharp
UniTask<Result<Profile, GameError>> LoadAsync(int id, CancellationToken ct) =>
    Result.Of(() => DownloadAsync(id, ct), static _ => GameError.Server, CatchPolicy.PropagateCancellation);
```

- 콜백의 취소는 호출 밖으로 나갑니다. 동기 오버로드는 예외를 다시 던지고, 비동기 오버로드는 `Map`과 `Bind`처럼 취소된 태스크를 반환합니다. 이때 오류 핸들러는 호출되지 않습니다.
- 그 밖의 예외는 지금처럼 오류 핸들러를 거쳐 실패가 됩니다.
- 취소는 모든 `OperationCanceledException`입니다. `TaskCanceledException` 같은 파생 타입도 포함하며, 토큰은 따지지 않습니다.
- `CatchPolicy.IncludeCancellation`은 정책이 없는 오버로드의 동작입니다. 따라서 기존 코드는 전과 똑같이 동작합니다.

네 메서드의 모든 오버로드에 이 형태가 있습니다. 동기와 비동기, UniTask와 `Awaitable` 모두입니다.

**`SuppressCancellationThrow()`에서 `Maybe`로 (UniTask).** UniTask의 `SuppressCancellationThrow()`는 예외를 던지는 대신 `(bool IsCanceled, T Result)`를 반환합니다. `ToMaybe()`는 이것을 `Maybe<T>`로 바꿉니다. 태스크가 취소되었으면 `None`, 아니면 결과입니다.

```csharp
Maybe<Profile> profile = await DownloadAsync(id, ct).SuppressCancellationThrow().ToMaybe();
```

결과가 `null`이면 `Maybe<T>.From(null)`과 마찬가지로 `None`입니다. 그래서 `ToMaybe()`로는 취소된 태스크와 `null`로 완료된 태스크를 구분할 수 없습니다. 그 차이가 중요하면 `IsCanceled`를 직접 읽으세요.

## 예외: 실패마다 인스턴스 하나

태스크가 실패하면 그 `async` 메서드나 NOPE의 비동기 연산자가 예외를 `ExceptionDispatchInfo`로 캡처하고, 태스크를 await하면 그 예외를 다시 던집니다. IL2CPP에서는 같은 인스턴스를 이렇게 다시 던질 때마다 스택 트레이스가 끝없이 길어집니다. 예외 하나를 필드에 두고 실패할 때마다 던지지 말고, 실패마다 새로 만들거나 `Result<T, E>`로 오류 값을 반환하세요. 숫자는 [성능](performance.md#il2cpp에서-예외-인스턴스-재사용)에 있습니다.
