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
    "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.7.0"
  }
}
```

### 버전

태그 없는 Git URL은 `main`의 최신 커밋을 설치하며, `main`은 항상 최신 릴리스입니다. Unity는 설치한 커밋을 `Packages/packages-lock.json`에 고정하므로, 새 릴리스는 패키지를 업데이트할 때만 들어옵니다. 버전을 고정하려면 위처럼 그 버전의 태그를 붙이세요. 태그에는 `v` 접두사가 있습니다(`#1.7.0`이 아니라 `#v1.7.0`). 모든 버전은 [Releases](https://github.com/kwan3854/Unity-NOPE/releases)에서 볼 수 있습니다.

### 심볼 정의

| 스크립팅 심볼 | 추가되는 것 | 필요한 것 |
|---|---|---|
| (없음) | 동기 API | 없음 |
| `NOPE_UNITASK` | `UniTask` 비동기 오버로드 | 프로젝트에 [UniTask](https://github.com/Cysharp/UniTask) |
| `NOPE_AWAITABLE` | `Awaitable` 비동기 오버로드 | Unity 6 이상 |

**Player Settings › Other Settings › Scripting Define Symbols**에서, 배포하는 모든 빌드 타깃에 정의하세요([이유](async.md#nope_unitask-또는-nope_awaitable)). 두 심볼을 함께 정의할 수도 있지만, 그 경우 `async` 람다에 명시적인 반환 타입이 필요할 수 있습니다([두 심볼을 함께 정의하기](async.md#두-심볼을-함께-정의하기)).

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

컴파일러가 보지 못하는 경우: `default(Result<T, E>)`는 `Error`가 `default(E)`인 실패이고, 참조 형식이면 null입니다([U-2](../../../../docs/design/05-unity-semantics.md)). null 성공 값을 가진 `Result<string?, E>`는 `GetValueOrDefault("x")`에서 null을 돌려줍니다. `E`가 null 인수에서 추론되면(`result.Ensure(check, null)`) Roslyn 4.3 이후는 null(CS8625) 대신 수신자(CS8620)를 보고합니다.

## 예제 프로젝트

이 저장소에는 NOPE 라이브러리를 실제로 활용하는 예제 유니티 프로젝트가 포함되어 있습니다. 예제 프로젝트 사용 방법:

1. 전체 저장소 클론:
   ```bash
   git clone https://github.com/kwan3854/Unity-NOPE.git
   ```
2. 클론한 저장소를 유니티 프로젝트로 열기 (저장소 자체가 유니티 프로젝트임).
3. 유니티 에디터에서 다음 위치에 있는 예제 씬 열기: `Assets/NOPE_Examples/Scene/`
4. 예제 씬을 실행해 다양한 NOPE 라이브러리 기능 확인.
5. `Assets/NOPE_Examples/Scripts/` 폴더의 예제 코드 살펴보기.

## CSharpFunctionalExtensions에서 옮겨 오기

대부분의 연산자 이름은 CSharpFunctionalExtensions와 같지만, 이름만 바꿔서는 옮겨지지 않습니다. CSharpFunctionalExtensions에서 `default(Result<T, E>)`는 성공이고 `Result.Of`는 예외를 잡지 않지만, NOPE에서 `default`는 실패이고 `Result.Of`는 예외를 잡습니다. [마이그레이션 가이드](../migrating-from-csharpfunctionalextensions.md)(영어)는 CSharpFunctionalExtensions 3.7.0의 모든 메서드 패밀리가 NOPE에서 무엇이 되는지, 그리고 코드가 컴파일되는데도 동작이 달라지는 부분을 모두 정리합니다. 두 라이브러리를 나란히 실행하는 테스트가 그 내용을 검증합니다.

단계적으로 옮기려면, CSharpFunctionalExtensions가 이미 있는 프로젝트에 패키지의 **CSharpFunctionalExtensions interop** 샘플(Package Manager → Unity NOPE → *Samples*)을 가져오세요. Result와 Maybe를 양방향으로 변환합니다. NOPE 자체는 CSharpFunctionalExtensions에 의존하지 않습니다.

## R3와 함께 쓰기

R3도 `Unit`과 `Result`를 선언하므로, `R3`와 NOPE의 네임스페이스를 함께 가져온 파일에서는 `Unit`과 `Result.Of(...)`, `Result.SuccessIf(...)` 등의 팩토리에서 오류 CS0104(모호한 참조)가 납니다. 파일 맨 위의 별칭 두 줄로 해결됩니다([E-1](../../../../docs/design/04-ecosystem-coexistence.md#e-1-unit-and-result-collide-with-r3)):
```csharp
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;
```
