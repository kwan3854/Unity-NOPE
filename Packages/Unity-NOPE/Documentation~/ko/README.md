# NOPE 가이드

<sub>[← README](../../../../README-KR.md) · [English](../README.md) · **한국어** · [日本語](../ja/README.md) · [中文](../zh-CN/README.md)</sub>

[README](../../../../README-KR.md)는 짧은 버전입니다. 자세한 내용은 이 페이지들에 있습니다: 예제가 있는 모든 연산자, 비동기 백엔드, Unity 어댑터, 분석기, 그리고 벤치마크 숫자 전체.

| 가이드 | 다루는 내용 |
|---|---|
| [시작하기](getting-started.md) | 설치(OpenUPM, Git URL, 버전 태그), 심볼 `NOPE_UNITASK`와 `NOPE_AWAITABLE`, 스트리핑된 플레이어, nullable 참조 형식, 샘플, 같은 파일의 R3 |
| [Result\<T, E\>](result.md) | Result 생성과 결합; `Bind`, `Map`, `Ensure`, `Tap`, `Match`, `Finally` 등; 출력과 분해; 상태 전달 오버로드 |
| [Maybe\<T\>](maybe.md) | Maybe 생성, 주요 메서드, 컬렉션 헬퍼, LINQ, Unity 오브젝트 생존 확인, 인스펙터 필드(`SerializableMaybe<T>`) |
| [비동기](async.md) | UniTask 또는 `Awaitable`, 두 심볼을 함께 정의하기, 동기 ↔ 비동기 브리징, 취소를 취소로 남기기(`CatchPolicy`) |
| [Unity 어댑터](unity-adapters.md) | `UnityWebRequest`와 `JsonUtility`를 하나의 오류 타입 `NopeError`의 Result로 |
| [R3 어댑터](r3.md) | `Observable<Result<T, E>>`와 `Maybe<T>` 스트림을 위한 선택 어셈블리 `NOPE.R3`, 항목당 0 B |
| [MemoryPack 어댑터](memorypack.md) | `Result<T, E>`와 `Maybe<T>`용 선택 `NOPE.MemoryPack` 포매터와 IL2CPP 안전 등록 |
| [분석기](analyzers.md) | `NOPE001`(버려진 Result), `NOPE002`(취소를 삼키는 catch), `NOPE003`(확인 없는 `Value` 읽기), `NOPE004`(state를 넘길 수 있는 곳의 캡처 람다), `NOPE005`(`UnityEngine.Object`의 `Maybe.From`), `NOPE006`(동기 콜백으로 넘긴 async 람다), `NOPE007`(기본값 `Result`), `NOPE008`(`Result` 안의 상수 `null`): 보고하는 것, 심각도, 억제, `NOPE003`~`NOPE005`의 코드 수정 |
| [예제](examples.md) | 이전과 이후, 그리고 짧은 레시피 |
| [성능](performance.md) | head-to-head 숫자 전체, 라이브러리 선택보다 숫자를 더 크게 바꾸는 설정, 그리고 Burst(타입만) |
| [CSharpFunctionalExtensions가 더 나은 경우](when-cfe-is-better.md) | CFE가 대등하거나 더 나은 모든 경우와 그 숫자 |
| [CSharpFunctionalExtensions에서 옮겨 오기 (영어)](../migrating-from-csharpfunctionalextensions.md) | CFE의 각 메서드 계열이 NOPE에서 무엇이 되는지, 그리고 바뀌는 동작 |

## 개발 동기 및 특징

**NOPE**는 코드에서 **암묵적인 `null` 검사**와 **숨겨진 예외**를 제거하는 것을 목표로 합니다. 이를 위해 다음과 같은 방식을 사용합니다:
- **명시적인 성공/실패**를 표현하는 **Result\<T,E\>**.
- **선택적 값**을 위한 **Maybe\<T\>**, "null 참조 오류 없이 사용할 수 있는 Nullable과 유사".

이를 통해 안전한 변환(`Map`, `Bind`, `Tap`)을 연결하거나, 결과를 처리(`Match`, `Finally`)할 수 있으며 이를 **깔끔한 함수형 스타일**로 할 수 있습니다.

**목표**: 복잡한 코드를 더 **읽기 쉽고**, 안전하며, 오류 처리를 명시적으로 만들기.  
**철학**: 숨겨진 예외나 `null` 관련 문제를 방지. "**실패**" 또는 "**없음**" 상태를 사용자 정의 오류 타입과 함께 명시적으로 반환.

## 기능 개요

- **Result<T,E>**
    - 체이닝 가능한 메서드: `Map`, `Bind`, `Tap`, `TapError`, `Ensure`, `EnsureWith`, `Check`, `MapError`, `Match`, `Finally`
    - `Combine`(값 없음) 또는 `CombineValues`(새로운 tuple/array 포함)로 여러 결과 결합

- **Maybe<T>**
    - "옵셔널" 타입, `null` 필요 없음
    - `Map`, `Bind`, `Tap`, `Match`, `Where`, `Execute` 등
    - LINQ 통합 (`Select`, `SelectMany`, `Where`)

- **동기 ↔ 비동기 연결**
    - 모든 메서드(`Bind`, `Map` 등)에 대해 다음이 있습니다:
        - 동기→동기, 동기→비동기, 비동기→동기, 비동기→비동기
    - **UniTask**(`NOPE_UNITASK`인 경우) 또는 **Awaitable**(`NOPE_AWAITABLE`인 경우)와 함께 작동
    - 따라서 단일 체인에서 동기 및 비동기 단계를 원활하게 혼합할 수 있습니다.

- **컬렉션 유틸리티**
    - `Maybe<T>`용: `TryFind`, `TryFirst`, `TryLast`, `Choose` 등

## API 참조

**Result\<T,E\>**
- **Combine** / **CombineValues**
- **SuccessIf**, **FailureIf**, **Of**
- **Bind**, **Map**, **MapError**, **Tap**, **TapError**, **Ensure**, **EnsureWith**, **Check**, **Match**, **Finally**, **Or**, **OrElse**, **GetValueOrDefault**
- state를 받는 오버로드: **Map**, **Bind**, **Tap**, **Ensure**, **EnsureWith**, **Match**, **MapError**, **OrElse**, **Finally**, **TapError**, **Check** ([컨텍스트가 필요한 파이프라인](result.md#6-컨텍스트가-필요한-파이프라인)). 1.8.0부터 **Map**, **Bind**, **Tap**, **Ensure**, **Match**는 비동기 파이프라인에서도 state를 받고, 1.9.0부터는 **OrElse**, **TapError**, **Check**도 태스크를 반환하는 콜백과 함께 받습니다.
- **BindSafe**, **MapSafe**, **TapSafe**. `CatchPolicy.PropagateCancellation`을 넘기면 이 셋과 **Of**는 취소를 실패로 바꾸지 않고 호출 밖으로 내보냅니다([취소: 실패인가 취소인가](async.md#취소-실패인가-취소인가)).
- 동기→비동기 브리징을 위한 오버로드.

**Maybe\<T\>**
- **Map**, **Bind**, **Tap**, **Match**, **Finally**
- **Where**, **TryGetValue**, **FromAlive**, **Execute**, **Or**, **OrElse**, **ToResult**, **ToResultWith**, **GetValueOrThrow** 등 (그리고 `NOPE.Runtime.UnityKit`에 있는, 선택해서 쓰는 Unity 생존 확인 확장 **WhereAlive**와 **TryGetAlive**)
- state를 받는 오버로드: **Map**, **Bind**, **Tap**, **Where**, **Match**, **ToResultWith** ([컨텍스트가 필요한 파이프라인](result.md#6-컨텍스트가-필요한-파이프라인)). 1.9.0부터 **Map**, **Bind**, **Tap**, **Match**는 태스크를 반환하는 콜백과 함께도 state를 받습니다.
- 컬렉션에서의 **TryFind**, **TryFirst**, **TryLast**, **Choose**.
- **SerializableMaybe\<T\>** (`NOPE.Runtime.UnityKit`): 토글과 값으로 된 선택적 인스펙터 필드. **ToMaybe**로 읽습니다([인스펙터 필드](maybe.md#6-인스펙터-필드-serializablemaybet)).
- LINQ 연산자: **Select**, **SelectMany**, **Where**.

**Unity 어댑터** (`NOPE.Runtime.UnityKit`)
- **NopeWebRequest**: **GetTextUniTask** / **GetBytesUniTask** / **SendUniTask**, **Awaitable** 버전, **ToResult**.
- **NopeJson**: **FromJson**, **FromJsonOverwrite**. 에러 타입 **NopeError** / **NopeErrorKind**.

**R3 어댑터** (`NOPE.R3`, `com.cysharp.r3` >= 1.0.4 설치 시 자동 활성화 — 총 21개 메서드)
- **ResultObservableExtensions**: **WhereSuccess**, **WhereFailure**, **SelectSuccess**, **SelectFailure**, **BindSuccess**, **BindAwait**, **DoSuccess**, **DoFailure**, **EnsureSuccess**, **SubscribeResult**, **ToResultObservable**(동기 변환·부수효과·구독·변환 연산자는 `TState` 상태 전달 오버로드 포함).
- **MaybeObservableExtensions**: **WhereHasValue**.
- **R3ResultExtensions**: **ToNopeResult**.

**MemoryPack 어댑터** (`NOPE.MemoryPack`, `com.cysharp.memorypack` 설치 시 자동 활성화)
- **NopeMemoryPack**: **RegisterResult\<T, TError\>**, **RegisterMaybe\<T\>** (명시적 IL2CPP 안전 등록).

> 전체 목록은 `NOPE.Runtime.Core.Result` / `NOPE.Runtime.Core.Maybe` / `NOPE.Runtime.UnityKit`의 `.cs` 파일을 참조하세요.
