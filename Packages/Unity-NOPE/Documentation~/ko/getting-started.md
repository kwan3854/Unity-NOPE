# 시작하기

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../getting-started.md) · **한국어** · [日本語](../ja/getting-started.md) · [中文](../zh-CN/getting-started.md)</sub>

## 설치 방법

아래 방법 중 하나를 고르세요. 어느 방법이든 같은 패키지 `com.kwanjoong.nope`를 설치하며, 이 패키지는 다른 패키지에 의존하지 않습니다.

| 방법 | 하는 일 |
|---|---|
| OpenUPM | `openupm add com.kwanjoong.nope` |
| Package Manager | **Window › Package Manager › + › Add package from git URL…** 에서 `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE` 붙여넣기 |
| `Packages/manifest.json` | 같은 URL을 `dependencies`에 추가(아래) |
| 복사 | 저장소를 클론하거나 다운로드한 뒤 `Packages/Unity-NOPE`를 프로젝트의 `Packages/` 또는 `Assets/Plugins`에 배치 |

```json
{
  "dependencies": {
    "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.9.0"
  }
}
```

### 버전

태그 없는 Git URL은 `main`의 최신 커밋을 설치하며, `main`은 항상 최신 릴리스입니다. Unity는 설치한 커밋을 `Packages/packages-lock.json`에 고정하므로, 새 릴리스는 패키지를 업데이트할 때만 들어옵니다. 버전을 고정하려면 위처럼 그 버전의 태그를 붙이세요. 태그에는 `v` 접두사가 있습니다(`#1.8.0`이 아니라 `#v1.9.0`). 모든 버전은 [Releases](https://github.com/kwan3854/Unity-NOPE/releases)에서 볼 수 있습니다.

### 심볼 정의

| 스크립팅 심볼 | 추가되는 것 | 필요한 것 |
|---|---|---|
| (없음) | 동기 API | 없음 |
| `NOPE_UNITASK` | `UniTask` 비동기 오버로드 | 프로젝트에 [UniTask](https://github.com/Cysharp/UniTask) |
| `NOPE_AWAITABLE` | `Awaitable` 비동기 오버로드 | Unity 6 이상 |

**Player Settings › Other Settings › Scripting Define Symbols**에서, 배포하는 모든 빌드 타깃에 정의하세요([이유](async.md#nope_unitask-또는-nope_awaitable)). 두 심볼을 함께 정의할 수도 있지만, 그 경우 `async` 람다에 명시적인 반환 타입이 필요할 수 있습니다([두 심볼을 함께 정의하기](async.md#두-심볼을-함께-정의하기)).

이 설정은 에디터가 확인합니다. 스크립트를 불러올 때와 빌드 타깃을 바꾼 뒤에, UniTask가 설치되어 있는데 활성 빌드 타깃에 두 심볼이 모두 없거나, `NOPE_UNITASK` 또는 `NOPE_AWAITABLE`이 다른 빌드 타깃에만 정의되어 있으면 NOPE가 경고를 한 번 남깁니다. 이 확인은 에디터 전용 어셈블리 `NOPE.Editor`에 있으며, 플레이어에는 아무것도 더하지 않습니다. 어떤 빌드 타깃에서 끄려면 그 타깃에 `NOPE_NO_SETUP_WARNING`을 정의하세요.

### 스트리핑된 플레이어

NOPE는 패키지 의존성이 없고, `link.xml`이나 `[Preserve]`가 필요하지 않습니다. CI([Code size and stripped players](https://github.com/kwan3854/Unity-NOPE/actions/workflows/code-size.yml))는 게임이 설치하는 방식 그대로 NOPE를 담은 Unity 6000.0.85f2 플레이어를 빌드하고, 각 플레이어에서 head-to-head 스위트의 모든 시나리오를 NOPE의 동기 API와 UniTask API로 실행합니다. Mono는 Managed Stripping Level Disabled, Minimal, High에서, IL2CPP는 Minimal과 High에서 실행합니다. 같은 잡이 NOPE가 IL2CPP 플레이어에 더하는 코드 크기의 예산도 지킵니다. CSharpFunctionalExtensions 3.7.0은 기본값이 아닌 스트리핑(Minimal 또는 High)을 쓰는 Unity 6 Mono에서만 실패합니다. 이때 첫 `Result` 확장 메서드 호출이 `TypeInitializationException`을 던집니다. IL2CPP에서는 두 레벨 모두 동작합니다. 이 실패는 이 잡이 아니라 Unity 6000.0.85f2에서 따로 측정한 결과입니다([`mono-stripping-6000.0.85f2.txt`](../../../../docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt)). Unity 7에서는 Mono가 제거되었습니다. Unity 7(7000.0.0a23, CoreCLR과 IL2CPP 플레이어)은 NOPE 1.4.1로 Minimal에서만 수동으로 테스트했습니다([positioning, 4.6](../../../../docs/design/positioning.md#46-code-size-and-stripping)).

### Nullable 참조 형식

NOPE의 공개 API에는 nullable 주석이 붙어 있습니다. 이 주석은 nullable 참조 형식을 켠 코드(파일의 `#nullable enable`, 또는 `csc.rsp`의 `-nullable:enable`)에서만 의미가 있고, 켜지 않은 코드에서는 컴파일러가 무시합니다. 어느 쪽이든 런타임 동작은 바뀌지 않으며, 어떤 호출도 다른 오버로드로 바인딩되지 않습니다.

| API | 주석 | nullable을 켠 코드에서 |
|---|---|---|
| `Maybe<T>.From`, `T`에서의 변환, `Or(fallbackValue)`, `Maybe.FromAlive` | `T?`를 받음 | null을 받으면 `None`이 됩니다. `Value`는 `T`이며 `HasValue` 확인 뒤에는 null이 아닙니다 |
| `TryGetValue`, `TryGetError`, `TryGetAlive` | `[MaybeNullWhen(false)] out T` | 호출이 `true`를 돌려준 쪽에서 out 값은 null이 아닙니다 |
| `GetValueOrDefault(defaultValue = default)` | `T?` 반환, `[NotNullIfNotNull]` | null이 아닌 기본값을 넘기면 null이 아니고, 넘기지 않으면 null일 수 있습니다(사용 시 CS8602) |
| `UniTask<Maybe<T>>`나 `Awaitable<Maybe<T>>`의 `GetValueOrDefault(defaultValue)` | `UniTask<T?>`나 `Awaitable<T?>` 반환 | null이 아닌 기본값을 넘겨도 null일 수 있습니다(사용 시 CS8602). 특성이 태스크의 형식 인수에는 닿지 않습니다. 먼저 `Maybe`를 `await`한 뒤 동기 `GetValueOrDefault(defaultValue)`를 호출하세요 |
| `Deconstruct` | `out T? value`, `out E? error` | 없는 쪽은 `default`입니다. `isSuccess`나 `hasValue`를 확인한 뒤 `!`나 `Value`를 쓰세요 |
| `Success(value)`, `Failure(error)`, `Result<T, E>`로의 변환, `Ensure(…, error)` 등 나머지 연산자 | `T`와 `E` 그대로 | null이 아닌 `T`나 `E`에 null을 넘기면 경고합니다(CS8625, CS8604). null이 올바른 값이면 `Result<string?, E>`로 쓰세요 |
| `Value`, `Error` | `T`, `E` | null이 아닌 형식 인수에서는 null이 아니며, `IsSuccess` 뒤에 따로 확인할 필요가 없습니다 |
| `Dictionary<TKey, TValue>`의 `TryFind(key)` | .NET의 `Dictionary`와 같은 `where TKey : notnull` | `Dictionary<string?, V>`에서 호출하면 경고합니다(CS8714). `IReadOnlyDictionary<TKey, TValue>` 오버로드에는 이 제약이 없습니다 |

컴파일러가 보지 못하는 경우: `default(Result<T, E>)`는 `Error`가 `default(E)`인 실패이고, 참조 형식이면 null입니다([U-2](../../../../docs/design/05-unity-semantics.md)). null 성공 값을 가진 `Result<string?, E>`는 `GetValueOrDefault("x")`에서 null을 돌려줍니다. `E`가 null 인수에서 추론되면(`result.Ensure(check, null)`) Roslyn 4.3 이후는 null(CS8625) 대신 수신자(CS8620)를 보고합니다.

## 샘플

<a id="예제-프로젝트"></a>패키지에는 샘플 다섯 개가 들어 있습니다. 가져오려면 **Window › Package Manager › Unity NOPE › Samples**를 열고 **Import**를 누르세요. Unity는 샘플을 `Assets/Samples/Unity NOPE/<버전>/<샘플>`에 복사하고, 그때부터 샘플은 여러분의 코드입니다.

| 샘플 | 보여 주는 것 | 컴파일되는 조건 |
|---|---|---|
| **Basics** | `Result` 파이프라인, `Maybe`, 분해(deconstruction), 그리고 `static` 람다와 실패할 때만 실행되는 에러 팩토리를 쓰는 상태 전달 오버로드 | NOPE 1.7.0 이상이 설치되어 있을 때 |
| **Async with UniTask** | 태스크가 이미 끝났으면 빠른 경로로 지나가는 비동기 파이프라인, 상태로 넘기는 `CancellationToken`, 실패로 바뀌지 않는 취소 | UniTask가 설치되어 있고 `NOPE_UNITASK`가 정의되어 있을 때 |
| **NOPE with VContainer** | `Result<T, E>`를 반환하는 서비스와 `LifetimeScope`로 연결한 `IStartable` 프레젠터, DI 경계를 값으로 건너는 오류 | NOPE 1.7.0 이상과 VContainer 1.7.0 이상(`jp.hadashikick.vcontainer`)이 설치되어 있을 때 |
| **NOPE with MessagePipe** | `UniTask<Result<T, E>>`를 반환하는 비동기 요청 핸들러, `Match`로 발행된 결과를 소비하는 구독자, 실패와 구분되는 취소 | UniTask, `NOPE_UNITASK`와 MessagePipe 1.3.0 이상(`com.cysharp.messagepipe`)이 있을 때 |
| **CSharpFunctionalExtensions interop** | 단계적인 마이그레이션을 위한 `ToNope()`와 `ToCfe()`([아래](#csharpfunctionalextensions에서-옮겨-오기)) | 항상: CSharpFunctionalExtensions가 있는 프로젝트에만 가져오세요. 없으면 프로젝트가 CS0246으로 컴파일되지 않습니다 |

CSharpFunctionalExtensions interop을 제외한 모든 샘플에는 define constraint가 있어서, 필요한 것 없이 가져오면 프로젝트를 깨뜨리는 대신 아무것도 컴파일하지 않습니다. 샘플마다 README가 있으며, 실행 가능한 샘플에는 Play Mode에서 동작을 로그로 남기는 컴포넌트가 들어 있습니다.

직접 작성한 코드가 어셈블리 정의(asmdef)에 있고 `NOPE_UNITASK`를 정의했다면, 샘플처럼 `NOPE.Runtime` 옆에 `UniTask`도 참조하세요. 이때 NOPE의 일부 오버로드가 UniTask 타입을 쓰므로, 참조가 없으면 `Map`이나 `TryFind` 같은 호출에서 컴파일러가 CS0012를 보고합니다.

## CSharpFunctionalExtensions에서 옮겨 오기

대부분의 연산자 이름은 CSharpFunctionalExtensions와 같지만, 이름만 바꿔서는 옮겨지지 않습니다. CSharpFunctionalExtensions에서 `default(Result<T, E>)`는 성공이고 `Result.Of`는 예외를 잡지 않지만, NOPE에서 `default`는 실패이고 `Result.Of`는 예외를 잡습니다. [마이그레이션 가이드](../migrating-from-csharpfunctionalextensions.md)(영어)는 CSharpFunctionalExtensions 3.7.0의 모든 메서드 패밀리가 NOPE에서 무엇이 되는지, 그리고 코드가 컴파일되는데도 동작이 달라지는 부분을 모두 정리합니다. 두 라이브러리를 나란히 실행하는 테스트가 그 내용을 검증합니다.

단계적으로 옮기려면, CSharpFunctionalExtensions가 이미 있는 프로젝트에 패키지의 **CSharpFunctionalExtensions interop** 샘플(Package Manager → Unity NOPE → *Samples*)을 가져오세요. Result와 Maybe를 양방향으로 변환합니다. NOPE 자체는 CSharpFunctionalExtensions에 의존하지 않습니다.

## R3와 함께 쓰기

R3도 `Unit`과 `Result`를 선언하므로, `R3`와 NOPE의 네임스페이스를 함께 가져온 파일에서는 `Unit`과 `Result.Of(...)`, `Result.SuccessIf(...)` 등의 팩토리에서 오류 CS0104(모호한 참조)가 납니다. 파일 맨 위의 별칭 두 줄로 해결됩니다([E-1](../../../../docs/design/04-ecosystem-coexistence.md#e-1-unit-and-result-collide-with-r3)):
```csharp
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;
```

`com.cysharp.r3`(1.0.4 이상)가 설치되어 있으면 `Observable<Result<T, E>>`와 `Maybe<T>` 스트림 연산자를 담은 선택 어셈블리 `NOPE.R3`가 자동으로 컴파일됩니다([R3 어댑터 가이드](r3.md)).

## MemoryPack과 함께 쓰기

MemoryPack의 NuGet 어셈블리와 함께 `com.cysharp.memorypack`(1.21.0 이상)을 설치하면, 선택 어셈블리 `NOPE.MemoryPack`이 자동으로 컴파일되어 `Result<T, E>`와 `Maybe<T>`용 IL2CPP 안전 포매터를 제공합니다. 직렬화할 각 닫힌 타입에 대해 시작 시 `NopeMemoryPack.RegisterResult<T, TError>()`와 `NopeMemoryPack.RegisterMaybe<T>()`를 한 번씩 호출하고, `[MemoryPackable]` 타입의 참조 포함 직접 `Result`/`Maybe` 필드에는 `[MemoryPackAllowSerialize]`를 붙이세요([MemoryPack 어댑터 가이드](memorypack.md)).
