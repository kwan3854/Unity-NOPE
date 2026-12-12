[![openupm](https://img.shields.io/npm/v/com.kwanjoong.nope?label=openupm&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.kwanjoong.nope/)
[![License](https://img.shields.io/badge/License-MIT-brightgreen.svg)](LICENSE)

<div align="center" style="margin: 20px 0">
  <h3>📚 문서 언어</h3>
  <a href="README.md"><img src="https://img.shields.io/badge/🇺🇸_English-Available-success?style=for-the-badge" alt="English"></a>
  <a href="README-KR.md"><img src="https://img.shields.io/badge/🇰🇷_한국어-Current-blue?style=for-the-badge" alt="Korean"></a>
  <a href="README-JP.md"><img src="https://img.shields.io/badge/🇯🇵_日本語-Available-success?style=for-the-badge" alt="Japanese"></a>
  <a href="README-CN.md"><img src="https://img.shields.io/badge/🇨🇳_中文-Available-success?style=for-the-badge" alt="Chinese"></a>
</div>

# NOPE (No Overused Possibly Evil Exceptions)

![Image 1](Documentation~/NOPE.png)

**CSharpFunctionalExtensions**에서 영감을 받은 유니티용 함수형 확장 라이브러리입니다.  
예외 대신 **성공/실패를 명시적으로 표현**하고, null 없이 **선택적 값**을 다루는 `Result<T,E>`와 `Maybe<T>` 타입에 중점을 둡니다.

- **람다가 아무것도 캡처하지 않으면 할당이 없습니다.** `Result<T,E>`와 `Maybe<T>`는 `readonly struct`이고 모든 연산자는 정적 메서드입니다. `Map`, `Bind`, `Ensure`, `Tap`, `Match`로 된 파이프라인은 람다가 아무것도 캡처하지 않으면, 즉 `static` 람다나 1.7.0의 [상태 전달 오버로드](#6-컨텍스트가-필요한-파이프라인)를 쓰면 오류 타입과 관계없이 아무것도 할당하지 않습니다. 지역 변수나 매개변수를 읽는 람다는 다른 C# 코드에서와 마찬가지로 NOPE에서도 호출마다 클로저를 할당합니다. 측정값은 [성능](#성능)에, 모든 공개 멤버의 할당량은 [할당 기준표](docs/testing/allocation-baseline.md)에 있습니다.
- **동기**와 **비동기** 워크플로우 모두 **지원**:
    - **UniTask** 통합(`Cysharp.Threading.Tasks`가 설치되고 `NOPE_UNITASK` 심볼이 정의된 경우).
    - **Awaitable** 통합(**Unity6+**에서 내장 `Awaitable`을 사용할 경우, `NOPE_AWAITABLE` 심볼 정의).
- `Result<T,E>`와 `Maybe<T>` 모두에 대한 **완전한 동기 ↔ 비동기 연결**:  
  Map/Bind/Tap/Match/Finally 등이 이제 **"모든 조합"**(동기→비동기, 비동기→동기, 비동기→비동기)을 지원합니다.
- **자체 스레드 전환도, 전역 정적 설정도 없습니다.** 비동기 파이프라인은 기다린 단계가 완료된 곳에서 이어지며, 같은 태스크 타입으로 손으로 작성한 코드와 같습니다([측정](#csharpfunctionalextensions가-더-나은-경우)).
- **패키지 의존성이 없습니다.** 패키지에 의존성이 하나도 없으므로 설치에 스코프 레지스트리도, 다시 패키징한 NuGet DLL도 필요 없습니다. UniTask는 설치하고 `NOPE_UNITASK`를 정의했을 때만 사용합니다.

> **심볼 정의** 사용법:  
> \- **프로젝트 설정**에서 UniTask 기반 비동기를 사용하려면 **`NOPE_UNITASK`**를 정의하세요.  
> \- 내장 Awaitable 통합을 사용하려면 **`NOPE_AWAITABLE`**(Unity6+)을 정의하세요.  
> \- 동기 메서드만 사용할 계획이라면 두 심볼 모두 생략해도 됩니다.

---

## 목차

1. [개발 동기 및 특징](#개발-동기-및-특징)
2. [성능](#성능)
    - [동기 파이프라인](#동기-파이프라인)
    - [비동기 파이프라인](#비동기-파이프라인)
    - [코드 크기](#코드-크기)
    - [성능 참고 사항](#성능-참고-사항)
3. [CSharpFunctionalExtensions가 더 나은 경우](#csharpfunctionalextensions가-더-나은-경우)
4. [설치 방법](#설치-방법)
5. [예제 프로젝트](#예제-프로젝트)
6. [CSharpFunctionalExtensions에서 옮겨 오기](#csharpfunctionalextensions에서-옮겨-오기)
7. [간단한 "이전 & 이후" 비교](#간단한-이전--이후-비교)
8. [기능 개요](#기능-개요)
9. [Result\<T,E\> 사용법](#resultte-사용법)
    - [Result 생성하기](#1-result-생성하기)
    - [Combine / CombineValues](#2-combine--combinevalues)
    - [SuccessIf, FailureIf, Of](#3-successif-failureif-of)
    - [Bind, Map, MapError, Tap, Ensure, Match, Finally](#4-bind-map-maperror-tap-ensure-match-finally)
    - [출력과 분해](#5-출력과-분해)
    - [컨텍스트가 필요한 파이프라인](#6-컨텍스트가-필요한-파이프라인)
10. [Maybe\<T\> 사용법](#maybet-사용법)
    - [Maybe 생성하기](#1-maybe-생성하기)
    - [주요 Maybe 메서드](#2-주요-maybe-메서드)
    - [컬렉션 헬퍼](#3-컬렉션-헬퍼)
    - [LINQ 통합](#4-linq-통합)
    - [Unity 오브젝트 생존 확인 (파괴된 오브젝트)](#5-unity-오브젝트-생존-확인-파괴된-오브젝트)
11. [비동기 지원](#비동기-지원)
    - [NOPE_UNITASK 또는 NOPE_AWAITABLE](#nope_unitask-또는-nope_awaitable)
    - [두 심볼을 함께 정의하기](#두-심볼을-함께-정의하기)
    - [동기 ↔ 비동기 브리징](#동기--비동기-브리징)
12. [Unity 어댑터: UnityWebRequest와 JsonUtility](#unity-어댑터-unitywebrequest와-jsonutility)
13. [분석기](#분석기)
14. [사용 예제](#사용-예제)
15. [API 참조](#api-참조)
16. [라이선스](#라이선스)

---

## 개발 동기 및 특징

**NOPE**는 코드에서 **암묵적인 `null` 검사**와 **숨겨진 예외**를 제거하는 것을 목표로 합니다. 이를 위해 다음과 같은 방식을 사용합니다:
- **명시적인 성공/실패**를 표현하는 **Result\<T,E\>**.
- **선택적 값**을 위한 **Maybe\<T\>**, "null 참조 오류 없이 사용할 수 있는 Nullable과 유사".

이를 통해 안전한 변환(`Map`, `Bind`, `Tap`)을 연결하거나, 결과를 처리(`Match`, `Finally`)할 수 있으며 이를 **깔끔한 함수형 스타일**로 할 수 있습니다.

**목표**: 복잡한 코드를 더 **읽기 쉽고**, 안전하며, 오류 처리를 명시적으로 만들기.  
**철학**: 숨겨진 예외나 `null` 관련 문제를 방지. "**실패**" 또는 "**없음**" 상태를 사용자 정의 오류 타입과 함께 명시적으로 반환.

---

## 성능

다른 출처를 밝히지 않은 한, 이 섹션의 모든 숫자는 [헤드투헤드 벤치마크 페이지](docs/benchmarks/head-to-head.md)에서 가져왔습니다. 이 페이지는 2026-12-11의 CI 실행 결과로부터 스크립트가 생성합니다. 페이지는 커밋 438f452의 NOPE 소스와 CSharpFunctionalExtensions(CFE) 3.7.0을 비교합니다. 이 커밋에는 상태 전달 오버로드(#81)를 제외한 1.7.0의 런타임 변경이 모두 들어 있으며, 페이지는 상태 전달 오버로드를 측정하지 않습니다(그 숫자는 [6절](#6-컨텍스트가-필요한-파이프라인)에 있습니다). 모든 실행은 GitHub 호스팅 러너, Linux x64에서 이루어졌습니다:

| 런타임 | 게시된 실행의 CPU | 페이지의 위치 |
|---|---|---|
| CoreCLR, .NET 8.0.34 | AMD EPYC 9V74 | [CoreCLR net8.0](docs/benchmarks/head-to-head.md#coreclr-net80-net-8034) |
| CoreCLR, .NET 9.0.23 | Intel Xeon 6975P-C | [CoreCLR net9.0](docs/benchmarks/head-to-head.md#coreclr-net90-net-9023) |
| Unity 6000.0.85f2 IL2CPP 플레이어 (Release, *Faster runtime*, Managed Stripping Level Minimal) | AMD EPYC 9V45 | [Unity 6 IL2CPP](docs/benchmarks/head-to-head.md#unity-6000085f2-il2cpp-release-optimizespeed-stripping-minimal-player-il2cpp-release-linux-x64) |
| Unity 6000.0.85f2 Mono 플레이어 | AMD EPYC 7763 | [Unity 6 Mono](docs/benchmarks/head-to-head.md#unity-6000085f2-mono-player-mono-linux-x64) |

숫자를 읽는 법([전체 설명](docs/benchmarks/head-to-head.md#how-to-read-the-tables)):

- 비율은 NOPE의 시간을 CFE의 시간으로 나눈 값입니다. 1보다 작으면 NOPE가 더 빠릅니다. 페이지는 같은 CPU 모델의 두 번째 CI 실행이 재현한 비율만 게시합니다.
- CoreCLR에서 B는 연산당 할당된 바이트입니다. 플레이어에서는 가비지 컬렉터를 끈 상태에서 연산당 힙이 늘어난 양입니다.
- **Unity 7은 보류 중입니다(#221).** Unity 7 플레이어(7000.0.0a23, 알파)와 macOS arm64 워크스테이션에서의 실행은 아직 페이지에 없습니다. 이 README의 어떤 숫자도, 그 문장이 밝히지 않는 한 Unity 7에 관한 것이 아닙니다.
- 여기의 어떤 내용도 Android, iOS, WebGL에 대한 주장이 아닙니다(#214).

### 동기 파이프라인

구매 한 건: 아이템을 찾고, 레벨·골드·인벤토리를 확인하고, 슬롯을 예약하고, 영수증을 접습니다. `static` 람다로, 구매 한 건당 시간(NOPE가 앞)과 NOPE의 시간을 CFE의 시간으로 나눈 값:

| 시나리오 | Unity 6000.0.85f2 IL2CPP, Linux x64, AMD EPYC 9V45 | Unity 6000.0.85f2 Mono, Linux x64, AMD EPYC 7763 | .NET 8.0.34, Linux x64, AMD EPYC 9V74 (격리 실행) |
|---|---|---|---|
| enum 오류, 혼합 결과 | [0.35×](docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2): 60.5 ns, 0 B 대 173 ns, 35 B | [0.40×](docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-3): 104 ns, 0 B 대 260 ns, 35 B | [0.73×](docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes): 11.2 ns 대 15.3 ns, 양쪽 모두 0 B |
| enum 오류, 모든 구매가 첫 단계에서 실패 | [0.15×](docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-2): 16.6 ns, 0 B 대 110 ns, 96 B | [0.25×](docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-3): 70.4 ns, 0 B 대 285 ns, 96 B | [0.57×](docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step): 7.96 ns 대 14.0 ns, 양쪽 모두 0 B |
| `IEquatable<T>`가 없는 struct 오류, 혼합 결과 | [0.11×](docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-2): 74.3 ns, 0 B 대 699 ns, 376 B | [0.06×](docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-3): 120 ns, 0 B 대 1,864 ns, 445 B | [0.25×](docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes): 12.7 ns, 0 B 대 51.7 ns, 102.375 B |

CFE는 성공한 단계마다 오류를 `EqualityComparer<E>.Default`로 `default(E)`와 비교하는데, 이 비교자는 `IEquatable<E>`를 구현하지 않은 struct를 박싱합니다. NOPE는 여기서 할당하지 않습니다.

캡처하는 람다에서는 두 라이브러리 모두 클로저를 할당하므로 차이가 줄어듭니다. 첫 번째 시나리오에서 .NET 8.0.34와 .NET 9.0.23에서는 NOPE가 구매 한 건당 152.094 B, CFE도 같은 만큼을 할당하고([.NET 9.0.23 행](docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-1)), 두 Unity 6000.0.85f2 플레이어(Linux x64)에서는 NOPE 325 B 대 CFE 360 B입니다. NOPE는 Mono 플레이어에서 CFE 시간의 0.77×(549 대 717 ns, AMD EPYC 7763), .NET 8.0.34에서 0.92×(29.8 대 32.5 ns, 격리 실행, AMD EPYC 9V74)입니다. IL2CPP 플레이어에서는 NOPE의 행이 "wide"와 "orders"로 모두 표시되어 페이지가 비율을 내지 않습니다: 프로세스별 중앙값이 217 ns를 중심으로 ±41% 퍼져 있고, 프로세스가 시나리오를 카탈로그 순서로 실행했을 때 284 ns, 역순으로 실행했을 때 165 ns가 걸렸습니다([IL2CPP 행](docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2)). [상태 전달 오버로드](#6-컨텍스트가-필요한-파이프라인)는 클로저를 없앱니다.

### 비동기 파이프라인

비동기 구매 한 건: 아이템을 불러오고(비동기), 레벨을 확인하고, 인벤토리를 확인한 뒤 슬롯을 예약하고(비동기), 영수증을 접습니다. NOPE는 UniTask에서, CFE는 `Task`에서, 즉 각자 설계된 태스크 타입에서 실행됩니다. 차이의 일부는 태스크 타입 자체의 비용이므로, 모든 행을 같은 태스크 타입으로 손으로 작성한 `async` 메서드와 함께 보여 줍니다([태스크 타입의 바닥값](docs/benchmarks/head-to-head.md#async-the-task-types-floors)).

Unity 6000.0.85f2 Mono 플레이어(Linux x64, AMD EPYC 7763)에서, `static` 람다로:

| 시나리오 | UniTask 위의 NOPE | 손으로 작성한 `async UniTask` | `Task` 위의 CFE | 손으로 작성한 `async Task` | NOPE / CFE |
|---|---|---|---|---|---|
| 모든 단계가 즉시 완료 | 370 ns, 0 B | 214 ns, 0 B | 1,739 ns, 637 B | 703 ns, 269 B | [0.21×](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3) |
| 모든 단계가 일시 중단 | 1,854 ns, 0 B | 813 ns, 0 B | 6,958 ns, 2,565 B | 3,383 ns, 1,305 B | [0.27×](docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3) |

이 우위의 상당 부분은 UniTask의 더 낮은 바닥값입니다. 자기 쪽의 손으로 작성한 메서드 위에 NOPE는 156 ns와 1,041 ns를, CFE는 1,037 ns와 3,576 ns를 더합니다([분해](docs/benchmarks/head-to-head.md#async-the-task-types-floors-2)). 캡처하는 람다에서는 비율이 0.37×와 0.32×이고, NOPE는 구매 한 건당 341 B를, CFE는 978 B와 2,906 B를 할당합니다.

Unity 6000.0.85f2 IL2CPP 플레이어(Linux x64, AMD EPYC 9V45)에서, 모든 단계가 즉시 완료되고 `static` 람다일 때: UniTask 위의 NOPE는 205 ns, 0 B(손으로 작성한 `async UniTask`: 142 ns), `Task` 위의 CFE는 4,334 ns, 718 B(손으로 작성한 `async Task`: 1,572 ns, 331 B)입니다. 페이지는 이 쌍의 비율을 게시하지 않습니다: 재현되지 않았는데, 두 번째 실행에서 두 프로세스의 손으로 작성한 메서드(twin)가 서로 일치하지 않아 보류되었기 때문입니다. 페이지는 또 모든 단계가 일시 중단되는 시나리오를 어떤 실행이 설명할 때까지 IL2CPP에서 보류합니다([IL2CPP 행](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)).

CoreCLR에서 모든 단계가 일시 중단될 때, UniTask 위의 NOPE는 .NET 8.0.34(격리 실행, AMD EPYC 9V74)에서 `static` 람다로 `Task` 위의 CFE 시간의 0.90×(581 대 645 ns이며, 손으로 작성한 `async UniTask`는 233 ns, `async Task`는 293 ns), 캡처하는 람다로 0.91×이고, .NET 9.0.23(공유 프로세스, Intel Xeon 6975P-C)에서 0.82×와 0.81×입니다. 네 경우 모두 우위의 대부분은 UniTask의 더 낮은 바닥값입니다. `static` 람다로 NOPE는 0 B, `Task` 위의 CFE는 944.094 B를 할당합니다([.NET 8.0.34 행](docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends), [.NET 9.0.23 행](docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-1)). 모든 단계가 즉시 완료될 때는 페이지가 `Task` 위의 CFE에 대한 CoreCLR 비율을 게시하지 않으며, .NET 8.0.34의 원시 숫자에서는 `Task` 위의 CFE가 앞섭니다. `ValueTask` 위의 CFE에 대해서는 UniTask 위의 NOPE가 캡처하는 람다와 `static` 람다로 .NET 8.0.34(AMD EPYC 9V74)에서 그 시간의 0.83×와 0.82×, .NET 9.0.23(Intel Xeon 6975P-C)에서 0.69×와 0.63×이며, 네 비율 모두 격리 실행에서 재현되었습니다([.NET 8.0.34 행](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once), [.NET 9.0.23 행](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)). [CSharpFunctionalExtensions가 더 나은 경우](#csharpfunctionalextensions가-더-나은-경우)도 보세요.

`Awaitable` 백엔드는 UniTask 백엔드보다 CPU 비용이 큽니다. 같은 섹션에 그 숫자가 있습니다.

### 코드 크기

페이지의 시나리오와 함께 각 라이브러리가 Unity 6000.0.85f2 IL2CPP 플레이어(Release, *Faster runtime*, StandaloneLinux64, ELF64)에 더하는 섹션 바이트([코드 크기](docs/benchmarks/head-to-head.md#code-size-what-each-library-adds-to-an-il2cpp-player)):

| Managed Stripping Level | NOPE (UniTask 백엔드) | CFE |
|---|---:|---:|
| [Minimal](docs/benchmarks/head-to-head.md#managed-stripping-level-minimal), IL2CPP에서 Unity의 기본값 | +3,268,008 B (코드 +1,529,728 B) | +8,167,380 B (코드 +2,732,416 B) |
| [High](docs/benchmarks/head-to-head.md#managed-stripping-level-high) | +542,088 B (코드 +279,776 B) | +409,496 B (코드 +192,496 B) |

NOPE는 Minimal에서 더 작고 High에서 더 큽니다. 두 수준 모두에서 각 라이브러리의 플레이어는 모든 시나리오를 올바른 체크섬으로 실행했습니다. NOPE의 두 백엔드(`NOPE_UNITASK`와 `NOPE_AWAITABLE`)를 함께 컴파일하면 Minimal에서 1,497,188 B가 더 늘고 High에서는 0 B입니다. Unity 7의 코드 크기는 보류 중입니다(#221). Unity 7에서는 Mono가 제거되어 플레이어가 CoreCLR 또는 IL2CPP입니다([positioning, 4.6](docs/design/positioning.md#46-code-size-and-stripping)).

### 성능 참고 사항

라이브러리 선택보다 숫자를 더 크게 바꾸는 설정과 패턴입니다. 모두 NOPE의 아키텍처 감사에서 나왔으며, 감사는 다른 버전을 밝히지 않는 한 Apple M4 Max(macOS arm64)에서 Unity 6000.3.30f1로 NOPE 1.4.1을 측정했습니다.

- **IL2CPP 코드 생성.** *Faster (smaller) builds*(`Il2CppCodeGeneration.OptimizeSize`)에서는 같은 다섯 단계 파이프라인이 *Faster runtime*의 15.3 ns 대신 185.2 ns, 즉 12배 걸렸고, 감사의 시나리오 전체에서는 4배에서 22배였습니다(IL2CPP, Release, Minimal; [P-9](docs/design/01-runtime-performance.md#p-9-il2cpp-faster-smaller-builds-costs-an-order-of-magnitude)). 라이브러리를 바꿔서는 되찾을 수 없습니다. NOPE는 *Faster runtime*을 기준으로 설계되었고, 위의 IL2CPP 숫자는 모두 이 설정입니다.
- **명령줄에서 빌드한 Unity 7 플레이어.** 배치 모드 에디터가 `-releaseCodeOptimization` 없이 빌드한 Unity 7000.0.0a23 CoreCLR 플레이어에는 Debug 모드로 컴파일된 C#이 들어갑니다. 감사의 시나리오가 3배에서 19배 느렸고, 비동기 파이프라인은 호출당 30.9 ns, 0 B 대신 351.4 ns, 592 B였습니다([P-13](docs/design/01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default)). Unity 7 플레이어는 측정하기 전에 Release 모드 에디터에서 빌드하세요. 알파 한 버전의 결과이며, Unity 7 출시 전에 바뀔 수 있습니다.
- **Managed stripping과 코드 크기.** *Minimal*에서는 아무것도 호출하지 않아도 NOPE를 참조하는 것만으로 네이티브 코드가 53 KB 늘었고, UniTask 오버로드 121개를 함께 컴파일하면 575 KB가 더 늘었습니다(대신 `Awaitable` 오버로드 121개면 446 KB). *High*에서는 쓰지 않는 패키지가 64바이트였습니다(IL2CPP, *Faster runtime*; [A-10](docs/design/02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)).
- **struct 페이로드와 오류의 `IEquatable<T>`.** 결과의 `==`와 `Equals`는 `IEquatable<T>`를 구현하지 않은 struct `T`나 `E`를 박싱합니다. 48바이트 struct 페이로드를 가진 `Result`를 백만 번 비교했을 때, Mono 플레이어에서 한 번에 193.4 ns와 가비지 컬렉션 1,551회, IL2CPP 플레이어에서 99.8 ns와 623회, Unity 7000.0.0a23(알파) CoreCLR 플레이어에서 196.2 ns와 78회였고, enum 오류를 가진 `Result<int, ErrorCode>`는 0.4~13.7 ns에 컬렉션이 없었습니다([P-7](docs/design/01-runtime-performance.md#p-7-equality-and-hashing)). 그런 struct에는 `IEquatable<T>`를 구현하세요. NOPE 자신의 `Unit`은 1.7.0부터 구현합니다(#102).
- **`Awaitable`에는 할당 없는 빠른 경로가 없습니다.** `Awaitable<T>`에는 완료된 값을 만드는 공개 팩토리가 없으므로, NOPE의 `Awaitable` 오버로드는 평범한 `async` 메서드로 남으며, UniTask 백엔드처럼 모든 단계가 이미 완료되었을 때 그 작업을 건너뛸 수 없습니다([A-4](docs/design/02-async-architecture.md#a-4-awaitable-cannot-have-an-allocation-free-fast-path)). 호출당 비용이 중요하면 UniTask 백엔드를 쓰거나, 경계에서 `awaitable.AsUniTask()`를 쓰세요.

## CSharpFunctionalExtensions가 더 나은 경우

다음 경우에는 CSharpFunctionalExtensions(CFE) 3.7.0이 더 나은 선택이거나 대등합니다. [성능](#성능)과 마찬가지로, 이 섹션의 head-to-head 숫자는 [벤치마크 페이지](docs/benchmarks/head-to-head.md)의 CI 실행, 즉 GitHub 호스팅 러너(Linux x64)에서 나온 것입니다. 이 페이지에는 측정된 경우 가운데 [CFE가 대등하거나 더 나은 경우](docs/benchmarks/head-to-head.md#where-cfe-is-as-good-or-better)가 모두 나와 있습니다.

- **결과와 선택적 값 이상이 필요할 때.** CFE의 API가 더 넓습니다. CFE의 메서드 계열 62개 가운데 NOPE는 29개를 같은 이름으로, 9개를 다른 이름으로 갖고 있으며, 24개는 의도적으로 넣지 않았습니다. CFE에는 도메인 모델링 기반 클래스(`Entity`, `ValueObject` 등), `System.Text.Json` 컨버터(net8.0 에셋), 전역 `Result.Configuration`, 그리고 네 가지 결과 타입도 있습니다. NOPE에는 `Result<T, E>`만 있습니다. [마이그레이션 가이드](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)에 각 계열과, 찾아 바꾸기로는 잡히지 않는 [동작 차이 15가지](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md#behaviour-differences)가 있습니다.
- **비동기 코드가 `Task`나 `ValueTask` 위에 있을 때.** CFE의 비동기 API는 모든 .NET 런타임에 있는 `Task`와 `ValueTask`에서 다른 패키지 없이 동작합니다. NOPE의 비동기 API에는 UniTask나 Unity 6의 `Awaitable`이 필요합니다([비동기 코드](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md#asynchronous-code)). CoreCLR에서 두 라이브러리는 비슷합니다:
    - 모든 단계가 즉시 완료될 때 페이지는 `Task` 위의 CFE에 대한 비율을 보류하며, .NET 8.0.34(AMD EPYC 9V74)의 원시 숫자에서는 `Task` 위의 CFE가 앞섭니다: 공유 프로세스에서 UniTask 위의 NOPE는 캡처하는 람다로 그 시간의 1.37×, `static` 람다로 1.44×가 걸립니다([.NET 8.0.34 행](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)). .NET 8.0.34와 .NET 9.0.23(Intel Xeon 6975P-C; [.NET 9.0.23 행](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1))에서 이 시나리오의 여덟 행 모두, NOPE의 연산자는 UniTask의 바닥값 위에 CFE의 연산자가 `Task`의 바닥값 위에 더하는 것보다 9.61~51.8 ns를 더 더합니다([분해](docs/benchmarks/head-to-head.md#async-the-task-types-floors)).
    - 그 시나리오에서 `ValueTask` 위의 CFE는 `static` 람다로 NOPE처럼 0 B를, 캡처하는 람다로 NOPE처럼 구매 한 건당 160 B를 할당합니다(.NET 8.0.34와 .NET 9.0.23). 시간은 더 짧지 않습니다: UniTask 위의 NOPE는 캡처하는 람다와 `static` 람다로 .NET 8.0.34(AMD EPYC 9V74)에서 그 시간의 0.83×와 0.82×, .NET 9.0.23(Intel Xeon 6975P-C)에서 0.69×와 0.63×이며, 네 비율 모두 격리 실행에서 재현되었습니다([.NET 8.0.34 행](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once), [.NET 9.0.23 행](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)).
    - CoreCLR에서 NOPE가 더 빠른 경우([비동기 파이프라인](#비동기-파이프라인)의 모든 단계가 일시 중단되는 경우)에도 우위의 대부분은 UniTask의 더 낮은 바닥값입니다.
- **`Awaitable`을 쓸 때.** 모든 단계가 즉시 완료되면 NOPE의 `Awaitable` 백엔드는 `Task` 위의 CFE보다 CPU 비용이 큽니다. Unity 6000.0.85f2 Mono 플레이어(Linux x64, AMD EPYC 7763)에서 `static` 람다로 CFE 시간의 1.99×(3,461 대 1,739 ns), 캡처하는 람다로 1.80×가 걸리며, 그곳에서 손으로 작성한 `async Awaitable` 메서드는 1,581 ns, 손으로 작성한 `async Task` 메서드는 703 ns입니다([Mono 행](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3)). 모든 단계가 일시 중단되면 CFE 시간의 0.75×와 0.78×입니다(`static` 람다로 5,248 대 6,958 ns이며, 손으로 작성한 `async Awaitable` 메서드는 2,705 ns, `async Task` 메서드는 3,383 ns; [Mono 행](docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3)). Unity 6000.0.85f2 IL2CPP 플레이어(Linux x64, AMD EPYC 9V45)에서 모든 단계가 즉시 완료되면 `Task` 위의 CFE의 4,334 ns에 대해 12,894 ns가 걸렸고, 손으로 작성한 메서드는 6,172 ns(`Awaitable`)와 1,572 ns(`Task`)였습니다. 이 비율은 재현되지 않았습니다: 두 번째 실행에서 두 프로세스의 손으로 작성한 메서드(twin)가 서로 일치하지 않아 보류되었습니다([IL2CPP 행](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)). `static` 람다로는 두 플레이어 모두에서 0 B를 할당합니다. 속도가 필요하면 NOPE의 UniTask 백엔드를 쓰세요.
- **메인 스레드로 돌아오는 동작에 기대고 있을 때.** `Result.Configuration.DefaultConfigureAwait = true`에서, `TaskCompletionSource`가 스레드 풀 스레드에서 완료된 뒤 `Task` 위의 CFE는 20번 중 20번 메인 스레드에서 재개했습니다. NOPE는 스레드를 옮기지 않으며 그런 설정도 없습니다: `UniTaskCompletionSource`가 풀 스레드에서 완료된 뒤, UniTask 위의 NOPE는 손으로 작성한 UniTask 코드처럼 20번 중 20번 메인 스레드 밖에서 이어졌습니다. .NET 8.0.34에서 모의 메인 스레드로, 그리고 두 Unity 6000.0.85f2 플레이어(Linux x64)의 메인 스레드에서 측정했습니다([스레드 친화성](docs/benchmarks/head-to-head.md#thread-affinity)). NOPE에서는 다음 단계에 필요한 곳에서 직접 메인 스레드로 돌아오세요. 예: `await UniTask.SwitchToMainThread()`.
- **람다가 캡처할 때.** 그러면 두 라이브러리가 같은 클로저를 할당합니다: 모든 구매가 성공하는 경우 .NET 8.0.34와 .NET 9.0.23에서 구매 한 건당 각각 152.094 B, 두 Unity 6000.0.85f2 플레이어(Linux x64)에서 각각 325 B입니다. 그 시나리오에서 Mono 플레이어(AMD EPYC 7763; [Mono 행](docs/benchmarks/head-to-head.md#penumok-purchase-enum-error-every-purchase-succeeds-3))의 NOPE 우위는 CFE 시간의 0.83×로 줄고, CoreCLR의 여러 행은 편차를 넘는 차이가 없습니다. 동기 코드에서는 `static` 람다나 [상태 전달 오버로드](#6-컨텍스트가-필요한-파이프라인)가 클로저를 없앱니다. 1.7.0의 상태 전달 오버로드는 동기 전용이므로, 컨텍스트가 필요한 비동기 단계는 여전히 그것을 캡처합니다.
- ***High*로 스트리핑할 때.** Managed Stripping Level High에서 CFE는 Unity 6000.0.85f2 IL2CPP 플레이어(Linux x64)에 섹션 409,496 B를, NOPE는 542,088 B를 더합니다. Minimal에서는 NOPE가 훨씬 적게 더합니다: 3,268,008 B 대 8,167,380 B([코드 크기](#코드-크기)).
- **`using` 하나를 원할 때.** NOPE의 핵심 API는 `NOPE.Runtime.Core.Result`, `NOPE.Runtime.Core.Maybe`, (`Unit`용) `NOPE.Runtime.Core` 세 네임스페이스에 있고, Unity 어댑터와 생존 확인 헬퍼 `WhereAlive`, `TryGetAlive`는 선택 네임스페이스 `NOPE.Runtime.UnityKit`에 있습니다. 파일마다 쓰는 네임스페이스를 각각 가져와야 합니다. CFE는 API 거의 전부를 `CSharpFunctionalExtensions`에 둡니다([네임스페이스](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md#namespaces-and-types)).

둘 사이를 옮겨 간다면 [마이그레이션 가이드](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)가 각 계열을 대응시키고, 패키지의 *CSharpFunctionalExtensions interop* 샘플이 경계에서 결과를 변환합니다.

## 설치 방법

1. **Git (UPM) 사용**:  
   `Packages/manifest.json`에 다음을 추가:
   ```json
   {
     "dependencies": {
       "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE"
     }
   }
   ```
   태그를 붙이지 않으면 `main`의 최신 커밋을 받으며, `main`은 항상 최신 릴리스입니다. Unity는 설치한 커밋을 `Packages/packages-lock.json`에 고정하므로, 새 릴리스는 패키지를 업데이트할 때만 들어옵니다.

   특정 버전을 사용하려면 그 버전의 태그를 붙이세요. 태그에는 `v` 접두사가 있습니다(`#1.5.0`이 아니라 `#v1.5.0`). 모든 버전은 [Releases](https://github.com/kwan3854/Unity-NOPE/releases)에서 볼 수 있습니다:
   ```json
    {
      "dependencies": {
        "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.5.0"
      }
    }
   ```
2. **Unity Package Manager (Git)**:
    1) `Window → Package Manager` 메뉴 열기
    2) "+" → "Add package from git URL…" 클릭
    3) `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE` 입력. 특정 버전을 사용하려면 그 버전의 태그를 붙이세요(예: `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.5.0`).

3. **OpenUPM**:  
   명령줄에서 `openupm add com.kwanjoong.nope` 실행.
4. **수동 다운로드**:  
   저장소를 클론하거나 다운로드 후 `Packages/` 또는 `Assets/Plugins` 폴더에 배치.

> [!NOTE] 
> **심볼 정의**:
> - **UniTask** 통합을 사용하려면 `NOPE_UNITASK`
> - Unity6+ 내장 **Awaitable** 통합을 사용하려면 `NOPE_AWAITABLE`
> - 동기 메서드만 사용할 계획이라면 두 심볼 모두 생략 가능
> - 두 심볼을 함께 정의할 수도 있지만, 그 경우 `async` 람다에 명시적인 반환 타입이 필요할 수 있습니다([두 심볼을 함께 정의하기](#두-심볼을-함께-정의하기) 참고).

> [!NOTE]
> **스트리핑된 플레이어**: NOPE는 패키지 의존성이 없고, `link.xml`이나 `[Preserve]`가 필요하지 않습니다. CI([Code size and stripped players](https://github.com/kwan3854/Unity-NOPE/actions/workflows/code-size.yml))는 게임이 설치하는 방식 그대로 NOPE를 담은 Unity 6000.0.85f2 플레이어를 빌드하고, 각 플레이어에서 head-to-head 스위트의 모든 시나리오를 NOPE의 동기 API와 UniTask API로 실행합니다. Mono는 Managed Stripping Level Disabled, Minimal, High에서, IL2CPP는 Minimal과 High에서 실행합니다. 같은 잡이 NOPE가 IL2CPP 플레이어에 더하는 코드 크기의 예산도 지킵니다. CSharpFunctionalExtensions 3.7.0은 기본값이 아닌 스트리핑(Minimal 또는 High)을 쓰는 Unity 6 Mono에서만 실패합니다. 이때 첫 `Result` 확장 메서드 호출이 `TypeInitializationException`을 던집니다. IL2CPP에서는 두 레벨 모두 동작합니다. 이 실패는 이 잡이 아니라 Unity 6000.0.85f2에서 따로 측정한 결과입니다([`mono-stripping-6000.0.85f2.txt`](docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt)). Unity 7(7000.0.0a23, CoreCLR과 IL2CPP 플레이어)은 NOPE 1.4.1로 Minimal에서만 수동으로 테스트했습니다([positioning, 4.6](docs/design/positioning.md#46-code-size-and-stripping)).

---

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

대부분의 연산자 이름은 CSharpFunctionalExtensions와 같지만, 이름만 바꿔서는 옮겨지지 않습니다. CSharpFunctionalExtensions에서 `default(Result<T, E>)`는 성공이고 `Result.Of`는 예외를 잡지 않지만, NOPE에서 `default`는 실패이고 `Result.Of`는 예외를 잡습니다. [마이그레이션 가이드](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)(영어)는 CSharpFunctionalExtensions 3.7.0의 모든 메서드 패밀리가 NOPE에서 무엇이 되는지, 그리고 코드가 컴파일되는데도 동작이 달라지는 부분을 모두 정리합니다. 두 라이브러리를 나란히 실행하는 테스트가 그 내용을 검증합니다.

단계적으로 옮기려면, CSharpFunctionalExtensions가 이미 있는 프로젝트에 패키지의 **CSharpFunctionalExtensions interop** 샘플(Package Manager → Unity NOPE → *Samples*)을 가져오세요. Result와 Maybe를 양방향으로 변환합니다. NOPE 자체는 CSharpFunctionalExtensions에 의존하지 않습니다.

## 간단한 "이전 & 이후" 비교

**다음과 같은 상황을 생각해보세요**: 두세 가지 조건을 확인하고, 비동기적으로 데이터를 가져오고, 데이터의 유효성을 검증한 다음, 성공 결과를 반환하거나 오류를 로깅하는 함수가 필요합니다.

### NOPE 없이

```csharp
public async Task<string> DoStuff()
{
    // a) 조건 확인
    if (!CheckA()) 
        throw new Exception("Condition A failed!");

    // b) 데이터 가져오기
    var data = await FetchData(); // null을 반환할 수도 있나요?
    if (data == null)
        return null; // ?

    // c) 파싱 & 검증
    var parsed = Parse(data);
    if (parsed <= 0)
        return "Negative value?";

    // d) 최종 단계 수행
    if (!await FinalStep(parsed))
        return "Final step failed!";
    
    return "All Good!";
}
```
**문제점**: 던져진 예외, `null`, 특수 문자열이 혼합되어 있습니다. 검사를 잊어버리거나 실수로 오류 경로를 건너뛰기 쉽습니다.

### NOPE 사용

```csharp
public async UniTask<Result<string, string>> DoStuff()
{
    return await Result.SuccessIf(CheckA(), Unit.Value, "Condition A failed!")
        .Bind(_ =>  FetchData()
            .Map(data => Parse(data))
            .Ensure(x => x > 0, "Parsed <= 0?"))
        .Bind(parsed => FinalStep(parsed)
            .Map(success => success 
                ? "All Good!" 
                : "Final step failed!"));
}
```

여기서 각 단계는 `Result<T>`를 반환하고, **한 체인**에서 성공/실패를 통합하기 위해 **Bind/Map/Ensure**를 수행합니다. `null`이나 던져진 예외가 없습니다.

---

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

> [!NOTE]
> **같은 파일의 R3.** R3도 `Unit`과 `Result`를 선언하므로, `R3`와 NOPE의 네임스페이스를 함께 가져온 파일에서는 `Unit`과 `Result.Of(...)`, `Result.SuccessIf(...)` 등의 팩토리에서 오류 CS0104(모호한 참조)가 납니다. 파일 맨 위의 별칭 두 줄로 해결됩니다([E-1](docs/design/04-ecosystem-coexistence.md#e-1-unit-and-result-collide-with-r3)):
> ```csharp
> using Result = NOPE.Runtime.Core.Result.Result;
> using Unit = NOPE.Runtime.Core.Unit;
> ```

---

## Result\<T,E\> 사용법

### 1) Result 생성하기

```csharp
// 기본 성공/실패
var r1 = Result<int, string>.Success(100);
var r2 = Result<int, string>.Failure("Oops"); 

// 암시적 변환
Result<int, string> r3 = 10;
Assert.IsTrue(r3.IsSuccess);
Assert.AreEqual(10, r3.Value);

Result<int, string> r4 = "Error";
Assert.IsTrue(r4.IsFailure);
Assert.AreEqual("Error", r4.Error);

var a = 100;
var b = 200;
Result<int, string> r5 = b == 0 ?
    "Divide by zero"
    : 100;
Assert.IsTrue(r5.IsSuccess);
Assert.AreEqual(100, r5.Value);

// 사용자 정의 오류 타입 E를 사용하는 경우:
var r6 = Result<int, SomeErrorEnum>.Failure(SomeErrorEnum.FileNotFound);
```

### 2) Combine / CombineValues

1. **`Combine`**
    - 여러 `Result<T,E>`를 단일 **"값 없는"** `Result<Unit, E>`(성공/실패만)로 수집합니다.
    - **모두** 성공이면 → Success()를 반환합니다. **하나라도** 실패하면 → 첫 번째 오류를 반환합니다.

   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var combined = Result.Combine(r1, r2);
    
    Assert.IsTrue(combined.IsSuccess);
    Assert.AreEqual(Unit.Value, combined.Value);
    
    var r3 = Result<int, string>.Failure("Fail");
    var combined2 = Result.Combine(r1, r3);
    Assert.IsTrue(combined2.IsFailure);
    Assert.AreEqual("Fail", combined2.Error);
   ```

2. **`CombineValues`**
    - 여러 `Result<T,E>`를 단일 `Result<(T1,T2,...) , E>` 또는 `Result<T[], E>`로 수집합니다.
    - 하나라도 실패하면 해당 오류를 반환합니다. 그렇지 않으면 새로운 결합된 "값"을 반환합니다.

   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var r3 = Result<int, string>.Failure("Fail");
   
    // 두 결과를 튜플로 결합
    var combinedTuple = Result.CombineValues(r1, r2);
    Assert.IsTrue(combinedTuple.IsSuccess);
    Assert.AreEqual((2, 3), combinedTuple.Value);
   
    // 세 결과를 배열로 결합
    var combinedArray = Result.CombineValues(r1, r2, r3);
    Assert.IsTrue(combinedArray.IsFailure);
    Assert.AreEqual("Fail", combinedArray.Error)
   ```

### 3) SuccessIf, FailureIf, Of

- **`SuccessIf(condition, successValue, error)`**  
  → "조건이 참이면 → 성공, 그렇지 않으면 → 실패."
- **`FailureIf(condition, successValue, error)`**  
  → "조건이 참이면 → 실패, 그렇지 않으면 → 성공."
- **`Of(func, errorConverter)`**  
  → try/catch 블록을 래핑하여 예외가 없으면 성공을 반환하고, 그렇지 않으면 fail(error)를 반환합니다.

```csharp
var x = 10;

var r1 = Result.SuccessIf(() => x > 5, x, "TooSmall");
Assert.IsTrue(r1.IsSuccess);

var r2 = Result.FailureIf(() => x % 2 == 0, 999, "CondFailed");
Assert.IsTrue(r2.IsFailure);
Assert.AreEqual("CondFailed", r2.Error);

var r3 = Result.Of(() => x / 0, ex => $"{ex.Message} Added info");
Assert.IsTrue(r3.IsFailure);
Assert.AreEqual("Attempted to divide by zero. Added info", r3.Error);
```

### 4) Bind, Map, MapError, Tap, Ensure, Match, Finally

- **Bind**: 성공 시 `Result<TOriginal,E>` → `Result<TNew,E>`로 변환하고, 그렇지 않으면 오류를 통과시킵니다.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Bind(x => Result<string, string>.Success($"Value is {x}"));
    
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual("Value is 10", r2.Value);
    
  var r3 = Result<int, string>.Failure("Initial failure");
  var r4 = r3.Bind(x => Result<string, string>.Success($"Value is {x}"));
    
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("Initial failure", r4.Error);
  ```
- **Map**: 성공 시 **값**을 변환 → `Result<U,E>`, 추가 오류 없음.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Map(x => x + 1);
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(11, r2.Value);
  
  var r3 = Result<int, string>.Failure("Initial failure");
  var r4 = r3.Map(x => x + 1);
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("Initial failure", r4.Error);
  ```
> [!TIP]
> ## Bind vs Map
> ### Map
> 성공 시 간단한 변환 (T → U)
> ```csharp
> // mapFunc:  int => string
> string mapFunc(int x) => $"Value is {x}";
> 
> var r1 = Result<int, string>.Success(10);
> var r2 = r1.Map(mapFunc);
> 
> // r2 : Result<string, string>
> // Success => "Value is 10"
> ```
> `mapFunc` 자체가 문자열을 반환하므로 `Map`은 내부적으로 `Result<string, E>.Success(mapFunc(x))`를 생성합니다. `mapFunc`가 예외나 실패를 생성해야 하는 경우 이는 불가능합니다(직접 throw해야 하는데, 이는 Result 패턴 외부에 있습니다).
> ### Bind
> 성공 시 다른 Result (T → Result<U,E>)
> ```csharp
> // bindFunc:  int => Result<string,string>
> Result<string,string> bindFunc(int x)
> {
>   if (x > 5)
>     return Result<string,string>.Success($"Value is {x}");
>   else
>     return Result<string,string>.Failure("x <= 5");
> }
> 
> var r3 = Result<int,string>.Success(10);
> var r4 = r3.Bind(bindFunc);
> 
> // r4 : Result<string,string>
> // Success => "Value is 10"
> ```
> `bindFunc`는 "성공 또는 실패"를 직접 생성하는 로직을 포함합니다. `Bind`는 "입력이 성공적이면 `bindFunc`를 호출하고 그 결과(성공 또는 실패)를 반환", "입력이 실패면 기존 실패를 유지"하는 방식으로 작동합니다.

- **MapError**: 오류만 변경합니다.
  ```csharp
  var r1 = Result<int, string>.Failure("Initial error");
  var r2 = r1.MapError(e => $"Custom: {e}");
  
  Assert.IsTrue(r2.IsFailure);
  Assert.AreEqual("Custom: Initial error", r2.Error);
  
  var r3 = Result<int, string>.Success(10);
  var r4 = r3.MapError(e => $"Custom: {e}");
  
  Assert.IsTrue(r4.IsSuccess);
  Assert.AreEqual(10, r4.Value);
  ```
- **Tap**: 성공 시 부수 효과를 실행합니다.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Tap(x => Debug.Log($"Value = {x}"));
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(10, r2.Value);
  
  var r3 = Result<int, string>.Failure("Initial failure");
  var r4 = r3.Tap(x => Debug.Log($"Value = {x}"));
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("Initial failure", r4.Error);
  ```
- **Ensure**: "성공했지만 조건자를 통과하지 못하면 => fail(error)가 됩니다."
  ```csharp
  var r1 = Result<int, string>.Success(15);
  var r2 = r1.Ensure(x => x > 10, "too small?");
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(15, r2.Value);
  
  var r3 = Result<int, string>.Success(5);
  var r4 = r3.Ensure(x => x > 10, "too small?");
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("too small?", r4.Error);
  ```
- **TapError**, **Check**, **EnsureWith**, **GetValueOrDefault** (1.7.0): `TapError`는 실패일 때 부수 효과를 실행합니다(`Tap`의 반대). `Check`는 `Result`를 반환하는 단계를 실행하고 원래 값을 유지하며, 그 단계가 실패하면 그 오류로 실패합니다. `EnsureWith`는 오류를 값으로부터 만드는 `Ensure`이며, 조건자가 실패할 때만 만듭니다(`Ensure`의 오버로드가 아닌 별도 이름이라 오류 타입이 델리게이트여도 모호하지 않습니다). `GetValueOrDefault`는 값을, 실패면 넘긴 기본값을 반환합니다.
  ```csharp
  var failed = Result<int, string>.Failure("not found");
  var logged = failed.TapError(e => Debug.LogWarning(e)); // "not found"를 기록하고 `failed`를 반환

  var id = Result<int, string>.Success(7);
  var checkedId = id.Check(x => Save(x));               // Save는 Result<Unit, string>을 반환; 7을 유지하거나 그 오류로 실패

  var big = Result<int, string>.Success(5)
      .EnsureWith(x => x > 10, x => $"{x} is too small"); // 메시지는 실패할 때만 만들어짐
  Assert.AreEqual("5 is too small", big.Error);

  Assert.AreEqual(0, failed.GetValueOrDefault());       // 값, 또는 default(T) / 넘긴 기본값
  Assert.AreEqual(-1, failed.GetValueOrDefault(-1));
  ```
- **Match**: `Result<T,E>`를 단일 결과로 변환합니다:
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var result1 = r1.Match(
      onSuccess: val => $"Value = {val}",
      onFailure: err => $"Err = {err}"
  );
  
  Assert.AreEqual("Value = 10", result1);
  
  var r2 = Result<int, string>.Failure("Initial failure");
  var result2 = r2.Match(
      onSuccess: val => $"Value = {val}",
      onFailure: err => $"Err = {err}"
  );
  
  Assert.AreEqual("Err = Initial failure", result2);
  ```
- **Finally**: 최종 함수로 "체인 종료".
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var finalString1 = r1.Finally(res =>
  {
      // 부수 효과 수행
      return res.IsSuccess ? "OK" : $"Fail({res.Error})";
  });
  
  Assert.AreEqual("OK", finalString1);
  
  var r2 = Result<int, string>.Failure("Initial failure");
  var finalString2 = r2.Finally(res =>
  {
      // 부수 효과 수행
      return res.IsSuccess ? "OK" : $"Fail({res.Error})";
  });
  
  Assert.AreEqual("Fail(Initial failure)", finalString2);
  ```
- **Or**: 현재 Result가 실패인 경우 대체 Result<T,E>를 제공합니다.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = Result<int, string>.Success(20);
  var result1 = r1.Or(r2);
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);  // 원래 성공 값
  
  var r3 = Result<int, string>.Failure("첫 번째 오류");
  var r4 = Result<int, string>.Success(30);
  var result2 = r3.Or(r4);
  
  Assert.IsTrue(result2.IsSuccess);
  Assert.AreEqual(30, result2.Value);  // 대체 값
  
  var r5 = Result<int, string>.Failure("첫 번째 오류");
  var r6 = Result<int, string>.Failure("두 번째 오류");
  var result3 = r5.Or(r6);
  
  Assert.IsTrue(result3.IsFailure);
  Assert.AreEqual("두 번째 오류", result3.Error);  // 대체 오류
  ```
- **OrElse**: 현재 Result가 실패인 경우 함수를 통해 대체 Result<T,E>를 제공합니다.
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var result1 = r1.OrElse(() => Result<int, string>.Success(100));
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);  // 원래 값
  
  var r2 = Result<int, string>.Failure("오류");
  var result2 = r2.OrElse(() => Result<int, string>.Success(100));
  
  Assert.IsTrue(result2.IsSuccess);
  Assert.AreEqual(100, result2.Value);  // 대체 값
  
  // 대체 함수는 필요할 때만 실행됩니다
  var r3 = Result<int, string>.Success(10);
  var executionCount = 0;
  var result3 = r3.OrElse(() => 
  {
      executionCount++;
      return Result<int, string>.Success(100);
  });
  
  Assert.AreEqual(0, executionCount);  // 실행되지 않음
  Assert.AreEqual(10, result3.Value);
  ```

> 이러한 모든 메서드는 `NOPE_UNITASK`/`NOPE_AWAITABLE`이 설정된 경우 **동기 → 비동기** 또는 **비동기 → 비동기** 변형을 갖습니다.

### 5) 출력과 분해

`ToString()`은 상태와 값을 함께 보여 주므로 `Debug.Log(result)`와 문자열 보간이 읽을 수 있는 텍스트를 출력하고, 디버거도 같은 텍스트를 보여 줍니다(`[DebuggerDisplay]`).

```csharp
Debug.Log(Result<int, string>.Success(42));                // Success(42)
Debug.Log(Result<int, string>.Failure("not enough gold")); // Failure(not enough gold)
Debug.Log(default(Result<int, string>));                   // Failure(null)
Debug.Log(Maybe<int>.From(42));                            // Some(42)
Debug.Log(Maybe<int>.None);                                // None
Debug.Log(Result<Unit, string>.Success(Unit.Value));       // Success(())
```

`default(Result<T, E>)`는 실패이므로 참조 형식 에러라면 `Failure(null)`을 출력합니다. 숫자와 그 밖의 `IFormattable` 값은 고정 문화권(invariant culture)으로 출력되고(어느 기기에서나 `Success(1.5)`), 문자열은 따옴표 없이 출력됩니다.

`Deconstruct`는 Result를 `(isSuccess, value, error)`로, Maybe를 `(hasValue, value)`로 분해합니다. 없는 쪽은 `default`이며 예외를 던지지 않습니다. 나머지 API처럼 각 타입의 네임스페이스에 있는 확장 메서드입니다. 프로젝트가 이 타입들에 `Deconstruct`를 이미 선언했다면, 컴파일러는 먼저 찾은 쪽을 호출합니다. 호출 위치에서 바깥쪽으로 검색하며, 각 단계에서 그 네임스페이스의 타입을 그 블록의 `using`보다 먼저 봅니다. 그래서 프로젝트의 메서드가 호출하는 코드와 같은 네임스페이스에 선언되어 있으면 그 메서드가 호출됩니다. 바깥 네임스페이스에 선언되어 있어도 NOPE 네임스페이스를 파일 맨 위에서 import했다면 마찬가지입니다. `namespace` 블록 안에 둔 NOPE 네임스페이스의 `using`은 바깥 네임스페이스와 파일 수준의 `using`보다 먼저 검색되므로, 그때는 NOPE의 메서드가 호출됩니다. 같은 단계에 있는 두 `using`은 호출을 모호하게 만듭니다(CS0121). 위치 패턴을 쓰면 델리게이트 없이 Result를 처리할 수 있습니다(C# 9, Unity 2022.3 이상):

```csharp
using NOPE.Runtime.Core.Maybe;   // Maybe<T>의 Deconstruct
using NOPE.Runtime.Core.Result;  // Result<T, E>의 Deconstruct

var (ok, value, error) = LoadConfig();

switch (LoadConfig())
{
    case (true, var config, _): Apply(config); break;
    case (false, _, var reason): Report(reason); break;
}

if (FindPlayer() is (true, var player)) Follow(player);
```

### 6) 컨텍스트가 필요한 파이프라인

지역 변수나 매개변수를 읽는 람다는 그 값을 캡처합니다. 그러면 C#은 파이프라인을 만드는 메서드가 **호출될 때마다** 클로저 객체와 새 델리게이트를 할당합니다. 아래와 같은 구매 파이프라인에서는 그것이 호출당 Unity 6000.0.85f2 IL2CPP·Mono 플레이어와 Unity 7000.0.0a23(알파) IL2CPP 플레이어에서 485~487 B, Unity 7000.0.0a23(알파) CoreCLR 플레이어에서 32 B입니다(macOS arm64; 아래 표). CSharpFunctionalExtensions도 같은 방식으로 캡처합니다([캡처하는 람다](#동기-파이프라인)).

상태 전달(state-passing) 오버로드는 그 컨텍스트를 인자로 받습니다. 콜백 앞에 `state`로 넘기면 각 콜백이 마지막 인자로 받습니다. 람다에 `static`을 붙이면 실수로 캡처했을 때 컴파일러가 거부합니다 (C# 9, Unity 2022.3 이상).

```csharp
// player와 shop을 캡처: 호출마다 클로저 객체 하나와 델리게이트 세 개.
Result<int, GameError> Buy(Player player, Shop shop, int id) =>
    FindItem(shop, id)
        .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
        .Ensure(item => item.Price <= player.Gold, GameError.InsufficientGold)
        .Bind(item => shop.Reserve(item))
        .Map(receipt => receipt.Paid);

// 같은 파이프라인을 state로: 캡처도 할당도 없습니다.
Result<int, GameError> Buy(Player player, Shop shop, int id) =>
    FindItem(shop, id)
        .Ensure(player, static (item, p) => item.RequiredLevel <= p.Level, GameError.LevelTooLow)
        .Ensure(player, static (item, p) => item.Price <= p.Gold, GameError.InsufficientGold)
        .Bind(shop, static (item, s) => s.Reserve(item))
        .Map(static receipt => receipt.Paid);
```

한 단계에 값이 여러 개 필요하면 튜플을 넘기세요: `.Ensure((player, shop), static (item, s) => item.Price <= s.player.Gold - s.shop.Tax, GameError.InsufficientGold)`. 튜플은 복사될 뿐 할당되지 않으며, 구조체 상태는 모두 그렇습니다. 다만 호출마다, 그리고 콜백에 다시 복사되므로 큰 구조체라면 클래스나 참조 몇 개로 된 작은 튜플을 넘기세요. 메서드 그룹은 `static` 람다로 감싸세요: `.Map(ctx, Add)`가 아니라 `.Map(ctx, static (x, c) => Add(x, c))`입니다. C# 11 이전(Unity는 C# 9로 컴파일합니다)에는 메서드 그룹이 호출마다 새 델리게이트를 만듭니다.

| 타입 | state를 받는 메서드 |
|---|---|
| `Result<T, E>` | `Map`, `Bind`, `Tap`, `Ensure(state, predicate, error)`, `Match`, `MapError`, `OrElse`, `Finally`, `TapError`, `Check`, `EnsureWith` |
| `Maybe<T>` | `Map`, `Bind`, `Tap`, `Where`, `Match(state, onValue, onNone)`, `ToResultWith(state, errorFactory)` |

각 메서드는 state를 캡처한 state 없는 메서드와 똑같이 동작합니다. 콜백은 같은 경로에서 같은 횟수만큼 실행되고, 예외는 그대로 전달됩니다. `ToResultWith`는 `None`일 때만 팩토리를 실행합니다.

상태 전달 오버로드가 아무것도 할당하지 않는다는 것은 [할당 스위트](docs/testing/allocation-baseline.md#synchronous-api)가 참조 타입 state와 `ValueTuple` state 모두에 대해 확인합니다: .NET 8과 .NET 9에서 0 B이고, #211 병합 커밋의 [CI 실행 48898215491](https://github.com/kwan3854/Unity-NOPE/actions/runs/48898215491)에 있는 Unity 테스트 잡(Unity 2022.3.62f2, 6000.0.85f2, 6000.6.12f1의 Mono; 6000.0.85f2의 IL2CPP Linux 플레이어)에서 할당이 없었습니다.

속도는 포지셔닝 하네스로 워크스테이션 한 대의 플레이어 네 개에서 측정했습니다: CI가 아니라 macOS arm64(Apple M4 Max)의 로컬 실행이며, 2026-12-11에 PR #211의 헤드인 4bde728의 NOPE로 측정했습니다. 파이프라인은 70 %가 성공하는 구매 파이프라인이고, 각 시간은 하네스의 전체 목록을 한 번 실행했을 때의 가장 작은 값입니다([보고서](docs/design/experiments/positioning/results/issue81-players/README.md#results)). [벤치마크 페이지](#성능)는 아직 이 오버로드를 측정하지 않습니다.

| 플레이어 | 캡처하는 람다 | `static` 람다, 클래스 state | `static` 람다, 튜플 state | `static` 람다, 컨텍스트 없음 |
|---|---:|---:|---:|---:|
| Unity 6000.0.85f2 IL2CPP (Release, Minimal) | 79.2 ns, 486–487 B | 19.8 ns, 0 B | 19.4 ns, 0 B | 19.7 ns |
| Unity 6000.0.85f2 Mono (스트리핑 Disabled) | 317.3 ns, 485–486 B | 53.7 ns, 0 B | 60.5 ns, 0 B | 53.1 ns |
| Unity 7000.0.0a23 CoreCLR (알파, Minimal) | 11.7 ns, 32 B | 9.7 ns, 0 B | 9.8 ns, 0 B | 11.0 ns |
| Unity 7000.0.0a23 IL2CPP (알파, Release, Minimal) | 73.0 ns, 486–487 B | 16.9 ns, 0 B | 18.7 ns, 0 B | 18.8 ns |

IL2CPP에서 클로저의 비용은 플레이어가 그 밖에 무엇을 실행하는지에 따라 달라집니다: 이 파이프라인만 실행한 아홉 라운드에서 캡처하는 행은 Unity 6000.0.85f2 IL2CPP 플레이어에서 217.8 ns, Unity 7000.0.0a23(알파) IL2CPP 플레이어에서 141.7 ns였습니다.

참고:

- **지금은 동기 전용입니다.** 이 오버로드는 `Result<T, E>`와 `Maybe<T>`에 있고 `UniTask<…>`나 `Awaitable<…>` 수신자에는 없으며, 동기 콜백을 받습니다. 태스크를 반환하는 콜백은 `async`가 있든 없든 상태와 함께 컴파일되지 않습니다: `Map(state, static (x, s) => LoadAsync(x, s))`와 `Tap(state, async (x, s) => await SaveAsync(x, s))`는 오류 CS0619 "Reserved for #105"입니다(두 백엔드를 모두 정의하면 `async` 람다는 CS0121). 이 형태들은 #105의 비동기 상태 전달 오버로드를 위해 예약되어 있어서, 나중에 추가되어도 지금 컴파일되는 어떤 호출도 조용히 다른 메서드로 바인딩되지 않습니다. 다만 그때, 지금 컴파일되는 몇몇 호출은 상태 없는 형태가 이미 그렇듯 CS0121이 됩니다: `Ensure`, `OrElse`, `Where`에 상태와 함께 넘긴 타입 없는 `null`, `default`, 예외만 던지는 람다입니다(`Bind`와 `Check`는 타입 인수를 명시한 경우만). 타입이 있는 델리게이트를 넘기세요. `Tap`이나 `TapError`에 넘긴, 예외만 던지는 람다도 CS0619입니다: 액션을 타입과 함께 선언하세요(`Action<T, TState>`). 예약되지 않은 형태가 하나 있습니다: 결과 없는 태스크를 반환하는 콜백을 받은 `Finally(state, …)`는 상태 없는 `Finally`처럼 그 태스크를 반환합니다. 비동기 코드에서는 캡처하는 람다와 비동기 오버로드를 그대로 쓰거나, 먼저 `await`한 뒤 동기로 이어가세요. 태스크 수신자의 상태 전달 오버로드는 #212에서, 비동기 콜백을 받는 상태 전달 오버로드는 #105에서 계획되어 있습니다.
- **IL2CPP 코드 크기.** 참조 타입 state는 메서드마다 컴파일된 본문 하나를 공유합니다. 값 타입 state는 튜플을 포함해 사용하는 메서드마다 자기 사본을 가질 수 있습니다. 위의 구매 파이프라인에서는 클래스 버전이 있는 빌드에 튜플 버전을 더해도 섹션이 312 B만 늘었습니다(Unity 6000.0.85f2 IL2CPP, Managed Stripping Level Minimal, macOS arm64; [포지셔닝, 4.6](docs/design/positioning.md#46-code-size-and-stripping)).
- state는 콜백보다 앞, 첫 번째 인자입니다 (R3의 `Select(state, …)`와 같은 순서). `TState`는 마지막 타입 매개변수이므로, 타입 인자를 명시해도 state 없는 메서드의 순서가 유지됩니다.

---

## Maybe\<T\> 사용법

`Maybe<T>`는 옵셔널 값을 나타냅니다(박싱 없이 `Nullable<T>`와 같지만 null 검사가 없습니다).

```csharp
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => 값 없음
```

### 1) Maybe 생성하기

```csharp
// 기본 생성
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => 값 없음

// nullable 타입에서
int? nullableInt = 10;
Maybe<int?> m3 = Maybe<int?>.From(nullableInt); // => HasValue=true
Assert.IsTrue(m3.HasValue);

nullableInt = null;
Maybe<int?> m4 = Maybe<int?>.From(nullableInt); // => 값 없음
Assert.IsFalse(m4.HasValue);
```

### 2) 주요 Maybe 메서드

- **Map**: 값이 존재하면 변환합니다.
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<string> m2 = m1.Map(x => $"Value is {x}");
  
  Assert.IsTrue(m2.HasValue);
  Assert.AreEqual("Value is 10", m2.Value);
  
  Maybe<int> m3 = Maybe<int>.None;
  Maybe<string> m4 = m3.Map(x => $"Value is {x}");
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Bind**: 값을 다른 `Maybe<T>`로 변환합니다.
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<string> m2 = m1.Bind(x => Maybe<string>.From($"Value is {x}"));
  
  Assert.IsTrue(m2.HasValue);
  Assert.AreEqual("Value is 10", m2.Value);
  
  Maybe<int> m3 = Maybe<int>.None;
  Maybe<string> m4 = m3.Bind(x => Maybe<string>.From($"Value is {x}"));
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Tap**: 값이 존재하면 부수 효과를 실행합니다.
  ```csharp
  Maybe<int> m1 = 10;
  m1.Tap(x => Console.WriteLine($"Value = {x}"));
  
  Maybe<int> m2 = Maybe<int>.None;
  m2.Tap(x => Console.WriteLine($"Value = {x}")); // 출력 없음
  ```

- **Match**: `Maybe<T>`를 단일 결과로 변환합니다.
  ```csharp
  Maybe<int> m1 = 10;
  string result1 = m1.Match(
      onValue: val => $"Value = {val}",
      onNone: () => "No value"
  );
  
  Assert.AreEqual("Value = 10", result1);
  
  Maybe<int> m2 = Maybe<int>.None;
  string result2 = m2.Match(
      onValue: val => $"Value = {val}",
      onNone: () => "No value"
  );
  
  Assert.AreEqual("No value", result2);
  ```

- **Where**: `HasValue`가 있지만 조건자를 만족하지 않으면 None이 됩니다.
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<int> m2 = m1.Where(x => x > 5);
  
  Assert.IsTrue(m2.HasValue);
  
  Maybe<int> m3 = 3;
  Maybe<int> m4 = m3.Where(x => x > 5);
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Execute**: Maybe<T>에 값이 있는 경우 액션을 실행합니다.
  ```csharp
    Maybe<int> m1 = 10;
    m1.Execute(val => Console.WriteLine($"This will print: {val}"));
    Assert.AreEqual(10, m1.Value);
    
    Maybe<int> m2 = Maybe<int>.None;
    m2.Execute(val => Console.WriteLine($"This will not print: {val}"));
    Assert.IsFalse(m2.HasValue);
  ```

- **Or**: None인 경우 대체 값을 제공합니다.
  ```csharp
    Maybe<int> m1 = 10;
    Maybe<int> maybeValue1 = m1.Or(0);
  
    Assert.AreEqual(10, maybeValue1.Value);
  
    Maybe<int> m2 = Maybe<int>.None;
    var maybeValue2 = m2.Or(0);
  
    Assert.AreEqual(0, maybeValue2.Value);
  ```

- **GetValueOrThrow**, **GetValueOrDefault**: 직접적인 추출을 위해.
  ```csharp
  Maybe<int> m1 = 10;
  int value1 = m1.GetValueOrThrow();
  
  Assert.AreEqual(10, value1);
  
  Maybe<int> m2 = Maybe<int>.None;
  int value2 = m2.GetValueOrDefault(0);
  
  Assert.AreEqual(0, value2);
  ```

- **OrElse**: None인 경우 함수를 통해 대체 Maybe<T>를 제공합니다.
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<int> result1 = m1.OrElse(() => Maybe<int>.From(100));
  
  Assert.AreEqual(10, result1.Value);  // 원래 값
  
  Maybe<int> m2 = Maybe<int>.None;
  Maybe<int> result2 = m2.OrElse(() => Maybe<int>.From(100));
  
  Assert.AreEqual(100, result2.Value);  // 대체 값
  
  // Maybe가 None일 때 Result<T,E>를 반환할 수도 있습니다
  Maybe<int> m3 = Maybe<int>.None;
  Result<int, string> result3 = m3.OrElse(() => 
      Result<int, string>.Failure("값을 찾을 수 없습니다"));
  
  Assert.IsTrue(result3.IsFailure);
  ```

- **ToResult**: Maybe<T>를 Result<T,E>로 변환합니다. None인 경우 오류로 처리합니다.
  ```csharp
  Maybe<int> m1 = 10;
  Result<int, string> result1 = m1.ToResult("값 없음");
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);
  
  Maybe<int> m2 = Maybe<int>.None;
  Result<int, string> result2 = m2.ToResult("값 없음");
  
  Assert.IsTrue(result2.IsFailure);
  Assert.AreEqual("값 없음", result2.Error);
  ```

### 3) 컬렉션 헬퍼

`Maybe<T>`를 반환하는 **컬렉션** 헬퍼를 제공합니다:

- `dict.TryFind(key) -> Maybe<TValue>`
  ```csharp
  Dictionary<string, int> dict = new() { { "apple", 10 }, { "banana", 5 } };
  Maybe<int> found = dict.TryFind("banana");
  
  Assert.IsTrue(found.HasValue);
  Assert.AreEqual(5, found.Value);
  
  Maybe<int> notFound = dict.TryFind("cherry");
  
  Assert.IsFalse(notFound.HasValue);
  ```

- `source.TryFirst()`, `source.TryLast()` → Maybe<T>
  ```csharp
  List<int> list = new() { 1, 2, 3 };
  Maybe<int> first = list.TryFirst();
  
  Assert.IsTrue(first.HasValue);
  Assert.AreEqual(1, first.Value);
  
  Maybe<int> last = list.TryLast();
  
  Assert.IsTrue(last.HasValue);
  Assert.AreEqual(3, last.Value);
  
  List<int> emptyList = new();
  Maybe<int> none = emptyList.TryFirst();
  
  Assert.IsFalse(none.HasValue);
  ```

- `Choose(...)`로 `Maybe<T>` 시퀀스에서 None을 필터링합니다.
  ```csharp
  List<Maybe<int>> list = new() { Maybe<int>.From(1), Maybe<int>.None, Maybe<int>.From(3) };
  List<int> chosen = list.Choose().ToList();
  
  Assert.AreEqual(2, chosen.Count);
  Assert.AreEqual(1, chosen[0]);
  Assert.AreEqual(3, chosen[1]);
  ```

### 4) LINQ 통합

`Select`, `SelectMany`, `Where`가 있어 다음과 같은 작업이 가능합니다:
```csharp
Maybe<int> maybeNum = 50;
var query =
    from x in maybeNum
    where x > 10
    select x * 2;
// => Maybe(100)
```

이제 이 상세한 설명은 `Result<T,E>` 섹션과 동등한 수준이 되었습니다.

### 5) Unity 오브젝트 생존 확인 (파괴된 오브젝트)

Unity에서 파괴된 `UnityEngine.Object`는 null이 아닌 C# 래퍼 참조를 그대로 가지고 있습니다("가짜 null"). 1.x의 하위 호환성을 위해 `Maybe<T>.From(destroyedObject)`와 `Maybe<T>`의 동등성 비교는 파괴된 Unity 오브젝트를 `None`으로 취급하지 않습니다.

`UnityEngine.Object`(또는 런타임 값이 `UnityEngine.Object`일 수 있는 인터페이스나 `object`)를 다룰 때는 선택해서 쓰는 생존 확인 헬퍼를 사용하세요:

- **`Maybe<T>.FromAlive(value)`** (`NOPE.Runtime.Core.Maybe`) — `value`가 `null`이거나 파괴된 `UnityEngine.Object`이면 `Maybe<T>.None`을, 그렇지 않으면 `Maybe<T>.From(value)`를 반환합니다.
- **`maybe.WhereAlive()`** (선택 네임스페이스 **`NOPE.Runtime.UnityKit`**) — 호출 시점에 생존 여부를 확인해, `maybe`가 `None`이거나 값이 파괴되었으면 `Maybe<T>.None`을, 그렇지 않으면 `maybe`를 반환합니다. `await` 경계를 넘는 동안 파괴될 수 있는 값을 위해 `UniTask<Maybe<T>>`(`NOPE_UNITASK`)와 `Awaitable<Maybe<T>>`(`NOPE_AWAITABLE`) 오버로드도 있습니다.
- **`maybe.TryGetAlive(out T value)`** (선택 네임스페이스 **`NOPE.Runtime.UnityKit`**) — 호출 시점에 생존 여부를 확인해, 살아 있으면 `true`를 반환하고 `value`를 내보내며, `None`이거나 파괴되었으면 `value = default`와 함께 `false`를 반환합니다.

`WhereAlive`와 `TryGetAlive`를 쓰려면 `using NOPE.Runtime.UnityKit;`을 가져오세요. 이 확장을 `NOPE.Runtime.UnityKit`에 두기 때문에, `NOPE.Runtime.Core.Maybe`만 가져오면서 프로젝트에서 직접 정의한 `WhereAlive` / `TryGetAlive` 확장을 쓰는 기존 코드가 `CS0121`이나 조용한 재바인딩을 겪지 않으며, `NOPE.Runtime.*` 안에서 루트 `Unity.*` 네임스페이스를 가리지도 않습니다.

```csharp
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit; // WhereAlive와 TryGetAlive를 쓸 때

// Update / LateUpdate의 가드 스타일 (TryGetAlive는 할당하지 않음; 호출마다 확인):
private Maybe<Transform> _target;

void LateUpdate()
{
    if (_target.TryGetAlive(out var target))
        transform.LookAt(target);
}

// 생성과 함수형 체이닝:
Maybe<ITarget> enemy = Maybe<ITarget>.FromAlive(enemyBehaviour);
Vector3 pos = _target
    .WhereAlive()
    .Map(t => t.position)
    .GetValueOrDefault(Vector3.zero);

// 비동기 체인 (NOPE_UNITASK / NOPE_AWAITABLE):
Maybe<Transform> live = await FindTargetAsync().WhereAlive();
```

참고:
- **메인 스레드:** `UnityEngine.Object`를 다룰 때는 (다른 모든 `UnityEngine.Object` 접근처럼) `FromAlive`, `WhereAlive`, `TryGetAlive`를 Unity 메인 스레드에서 호출하세요. Unity 에디터(6000.0과 6000.3에서 확인)에서는 `GameObject`나 `Transform`처럼 스크립트가 아닌 파괴된 오브젝트에 대해 Unity의 `== null` 검사가 메인 스레드 밖에서 `InvalidOperationException`을 던집니다. 비동기 `WhereAlive()`는 스레드를 전환하지 **않습니다**: 수신자를 완료한 스레드에서 생존 여부를 확인하므로, 앞 단계의 태스크가 백그라운드 스레드에서 완료된다면 `WhereAlive()`를 호출하기 전에 메인 스레드로 돌아오세요.
- 생존 여부는 캐시 없이 호출할 때마다 확인하므로, `Object.Destroy(obj)`한 오브젝트는 현재 프레임 동안 살아 있고 다음 프레임에 `None`이 됩니다(`Object.DestroyImmediate(obj)`는 즉시 `None`이 됩니다).
- 사용자의 `Equals(null)` 재정의를 호출하지 않고 `T : UnityEngine.Object`, 인터페이스, `object`에서 동작합니다.
- `Maybe<T>.From`과 `Maybe<T>`의 동등성(`==`, `Equals`, `GetHashCode`)은 바뀌지 않습니다. `FromAlive`나 `WhereAlive`가 반환한 `Maybe<T>`에서는 동등성과 해시가 생존 여부를 따릅니다(`maybe.WhereAlive() == Maybe<T>.None`).
- Unity 밖(`!UNITY_5_3_OR_NEWER`)에서는 null이 아닌 값을 모두 살아 있는 것으로 취급하며, 코어는 엔진에 의존하지 않습니다. NOPE의 런타임 소스를 `"noEngineReferences": true`인 사용자 Unity `.asmdef` 안에 넣는다면 `Maybe.Alive.cs`와 `MaybeAliveExtensions.cs`, 그리고 Unity 어댑터 `Runtime/Core/Unity/NopeJson.cs`와 `NopeWebRequest*.cs`도 빼세요(또는 `com.unity.modules.unitywebrequest`와 `com.unity.modules.jsonserialize`의 `versionDefines`를 지우세요). 어댑터는 그 모듈이 있으면 언제나 `UnityEngine`을 사용하기 때문입니다.

---

## 비동기 지원

### NOPE_UNITASK 또는 NOPE_AWAITABLE

**`NOPE_UNITASK`**를 정의하면 Map/Bind/등에 대한 `UniTask<Result<T,E>>` / `UniTask<Maybe<T>>` 오버로드가 추가됩니다.  
**`NOPE_AWAITABLE`**(Unity6+)를 정의하면 `Awaitable<Result<T,E>>` / `Awaitable<Maybe<T>>` 오버로드가 추가됩니다.

스크립팅 심볼은 빌드 타깃마다 따로 저장됩니다(Player Settings → *Other Settings* → *Scripting Define Symbols*). Standalone에 `NOPE_UNITASK`를 정의한 프로젝트는 Android로 전환하면 비동기 오버로드를 잃고, 빌드가 비동기 호출에서 컴파일 오류로 멈춥니다. 출시하는 모든 빌드 타깃에 심볼을 정의하세요([K-1](docs/design/03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)).

### 두 심볼을 함께 정의하기

`NOPE_UNITASK`와 `NOPE_AWAITABLE`을 함께 정의할 수 있습니다. 이 경우 많은 비동기 오버로드가 `UniTask`용과 `Awaitable`용으로 두 번씩 존재하고, `async` 람다에는 자체 반환 타입이 없습니다. 호출의 다른 부분이 백엔드를 정해 주지 않으면 C#은 둘 중 하나를 고르지 못하고 CS0121("The call is ambiguous")을 보고합니다. `async` 람다를 다음에 전달할 때 이런 일이 생깁니다:

- 태스크가 아닌 일반 `Result<T, E>` 또는 `Maybe<T>`의 메서드(`Map`, `Bind`, `Tap`, `Match`, ...),
- 태스크가 아닌 일반 시퀀스의 메서드(비동기 조건자를 받는 `TryFirst` / `TryLast`, 비동기 선택자를 받는 `Choose`),
- 정적 팩터리 메서드: `Result.Of`, `Result.SuccessIf`, `Result.FailureIf`.

태스크(`UniTask` 또는 `Awaitable`)에 대해 호출하면 백엔드가 이미 정해져 있으므로 `async` 람다가 평소처럼 컴파일됩니다. `uniTaskResult.Map(async x => await LoadAsync(x))`는 `UniTask` 오버로드에 바인딩됩니다.

두 심볼을 함께 정의했을 때 무엇이 어디에 바인딩되는지는 다음과 같습니다(#159). Unity 6000.0.85f2(Roslyn 4.3.1)와 C# 9의 .NET SDK 컴파일러로 측정했으며 두 컴파일러의 메시지는 같습니다. Unity 7 알파의 컴파일러(7000.0.0a23, Roslyn 5.6.0)도 C# 9와 기본값인 C# 14에서 같은 37곳을 보고했습니다(1.7.0에서 `TapError`와 `Check`가 추가되기 전이며, 추가된 2곳도 같은 형태입니다). [`Assets/Tests/BothDefines/BothDefinesCallSites.cs`](Assets/Tests/BothDefines/BothDefinesCallSites.cs)에는 이 표의 행과 리시버에 대해 콜백을 받는 모든 비동기 연산자 계열의 호출 598개가 있습니다. 컴파일되는 559개는 각각 바인딩되는 오버로드가 고정되어 있고, 나머지 39개는 CS0121입니다. CI가 이 파일을 컴파일하고 둘 다 확인합니다:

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

### 동기 ↔ 비동기 브리징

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

---

## Unity 어댑터: UnityWebRequest와 JsonUtility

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
- **사용하지 않을 때의 비용.** 이 모듈들이 있는 모든 프로젝트에 컴파일되므로, 어댑터를 호출하지 않는 IL2CPP 빌드에도 들어갑니다: *Minimal* 관리 코드 스트리핑(Unity IL2CPP 기본값)에서 약 +50 KB, `NOPE_AWAITABLE`에서는 최대 약 +150 KB의 코드입니다(측정한 두 프로젝트에서 +83 KB와 +150 KB; macOS arm64, Unity 6000.0.85f2; [PR #151](https://github.com/kwan3854/Unity-NOPE/pull/151)에서 측정). *High* 스트리핑에서는 코드가 남지 않습니다: 어댑터가 있든 없든 `GameAssembly`의 크기가 바이트 단위까지 같습니다. 측정하지 않은 것: UniTask 버전, 그리고 iOS, Android, WebGL에서 *Strip Engine Code*가 제거하는 네이티브 엔진 모듈(`UnityWebRequest`, `JSONSerialize`). 해당 플랫폼의 빌드 지원이 설치되어 있지 않았습니다. 모듈이 활성화되어 있는 동안 `NOPE.Runtime`이 이 모듈들을 참조합니다.
- **사용할 때의 비용.** 성공 경로에서 어댑터 자체의 할당은 없습니다: `ToResult`와 `NopeError`는 아무것도 할당하지 않고, 요청은 Unity가 그 요청에 할당하는 것만 할당합니다.

설계와 전체 동작: [docs/design/09-unity-adapters.md](docs/design/09-unity-adapters.md), [동작 계약 13절](docs/testing/behavior-contract.md#13-unity-adapters-added-in-147).

---

## 분석기

패키지에는 Roslyn 분석기 두 개가 들어 있습니다(`Runtime/Analyzers/NOPE.Analyzers.dll`). 따로 설치할 것은 없습니다. Unity가 `NOPE.Runtime`을 참조하는 어셈블리에서 분석기를 실행하며, Unity 2022.3, 6000.0, 6000.6, Unity 7 알파에서 로드됩니다. `NOPE.Runtime`은 자동으로 참조되므로, `Assembly-CSharp`와 `.asmdef`가 `NOPE.Runtime`을 참조하는 모든 어셈블리가 대상입니다. `NOPE.Runtime`을 참조하지 않는 어셈블리에서는 아무것도 보고하지 않고, DLL은 플레이어 빌드에 포함되지 않습니다.

| 규칙 | 기본값 | 보고하는 것 |
|---|---|---|
| `NOPE001` | Warning | 문장이 `Result<T, E>`를 버려서 실패가 사라지는 경우. 결과가 `Task`, `ValueTask`, `UniTask`, `Awaitable` 안에 있어도, `await` 여부와 관계없이 보고합니다. |
| `NOPE002` | 꺼짐 | `await`가 있는 `try` 블록 뒤에 `catch (Exception)` 또는 타입 없는 `catch`가 오는 경우. 작업을 취소하면 `OperationCanceledException`이 발생하는데, 이 catch가 그것을 일반 실패처럼 처리합니다. |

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
- `NOPE002`: `when` 필터가 있는 catch, 앞에 모든 `OperationCanceledException`을 받는 절이 있는 catch(필터 없는 `catch (OperationCanceledException)`, `catch (Exception e) when (e is OperationCanceledException)`, UniTask의 `when (e.IsOperationCanceledException())`), 앞에 `catch (OperationCanceledException) when (token.IsCancellationRequested)`처럼 `CancellationToken`을 보는 필터가 달린 절이 있는 catch(자기 취소와 타임아웃을 구별하는 흔한 방법), 다시 던지는 catch 블록(`throw;`, `throw e;`, `OperationCanceledException`을 던지는 경우, `ExceptionDispatchInfo.Capture(e).Throw()`, 블록 안의 `try`/`finally` 안에서 던지는 경우 포함), 취소를 확인하는 catch 블록(`OperationCanceledException`, `IsCancellationRequested`, `ThrowIfCancellationRequested`, UniTask의 `IsOperationCanceledException()`), 자체 `await`가 없거나 UniTask의 `SuppressCancellationThrow()`(취소를 값으로 돌려줌)만 await하는 `try` 블록, `catch (IOException)`처럼 더 좁은 catch.

**알려진 한계.**

- `NOPE001`은 태스크가 값 없는 태스크로 쓰이면 결과를 놓칩니다. `Task t = SaveAsync(); await t;`, 메서드 `Task Run() => SaveAsync();`, `Func<Task> f = () => SaveAsync();`, `await SaveUniTask().AsUniTask();`가 그렇습니다. 다른 값 안도 보지 않습니다. 튜플, 배열, `Task.WhenAll(...)`, `SuppressCancellationThrow()`, `Maybe<Result<T, E>>`가 그렇습니다. `Maybe<T>`와 다른 라이브러리의 결과 타입은 대상이 아닙니다.
- `NOPE001`은 결과를 담은 태스크들에 대한 `await Task.WhenAny(a, b);`를 보고합니다. 그 문장이 먼저 끝난 태스크를 버리기 때문입니다. 태스크를 나중에 읽는다면 `_ = await Task.WhenAny(a, b);`로 쓰세요.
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

- `Assets/Default.ruleset`은 프로젝트의 모든 어셈블리에 적용됩니다. `.asmdef` 옆의 `.ruleset` 파일은 그 어셈블리에 적용되며, 그 어셈블리에서는 `Default.ruleset`을 대신합니다.
- `Assets/Default.globalconfig`도 모든 어셈블리에 적용되며, `.asmdef` 옆의 `.globalconfig`가 그 어셈블리에서 이를 대신합니다. ruleset은 `.globalconfig`를 대신하지 않으므로, 한 규칙은 두 파일 중 한 곳에만 쓰세요.
- `Action`은 `Error`, `Warning`, `Info`, `Hidden`, `None`(끔) 중 하나입니다. `.globalconfig`의 값은 `error`, `warning`, `suggestion`, `silent`, `none`입니다.
- 두 규칙의 범주는 `NOPE`입니다. `dotnet_analyzer_diagnostic.category-NOPE.severity`는 `NOPE001`을 설정하고, 다른 범주에 대한 줄은 이 규칙들에 닿지 않습니다.
- `-warnaserror+`로 컴파일하는 어셈블리에서는 같은 `csc.rsp`의 `-warnaserror-:NOPE001`이 `NOPE001`을 경고로 유지합니다. `-warnaserror+:NOPE002`는 규칙을 이름으로 지정하므로 `NOPE002`를 오류로 켭니다.

**한 곳만 억제하기.** 해당 줄을 `#pragma warning disable NOPE001`로 감싸거나 멤버에 `[SuppressMessage("NOPE", "NOPE001")]`을 붙입니다. `csc.rsp`의 `-nowarn:NOPE001`은 그 어셈블리에서 규칙을 끕니다.

---

## 사용 예제

1. **여러 체크 & 비동기 호출을 체이닝하기** (`Result<int>` 사용):
   ```csharp
    public async UniTask<string> ComplexOperation()
    {
        return await Result.SuccessIf(CheckA(), 0, "CheckA failed!")
            .Bind(_ => FetchDataAsync()) // => UniTask<Result<string>>
            .Ensure(str => !string.IsNullOrEmpty(str), "Empty data!")
            .Map(str => str.Length)
            .Bind(FinalStepAsync)
            .Match(
                onSuccess: val => $"Final OK: {val}",
                onFailure: err => $"Failure: {err}"
            );
    }
   ```

2. **사전과 함께 Maybe 사용**:
   ```csharp
   Dictionary<string,int> dict = new() {
     {"apple", 10}, {"banana", 5}
   };
   var found = dict.TryFind("banana")
       .Where(x => x >= 5)
       .Map(x => x*2) // => Maybe(10)
       .Execute(value => Debug.Log("HasValue: " + value))
       .ExecuteNoValue(() => Debug.LogWarning("Not found or zero"));
   
   // found => Maybe(10)
   ```

3. **Combine / CombineValues**:
   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var merged = Result.CombineValues(r1, r2);
    // => Result<(int,int)>.Success((2,3))
   
    var justCheck = Result.Combine(r1, r2);
    // => Result.Success() 또는 첫 번째 오류
   ```

4. **Maybe와 함께 LINQ 사용**:
   ```csharp
   Maybe<int> maybeNum = 10;
   var query =
       from x in maybeNum
       where x > 5
       select x*3;
   // => Maybe(30)
   ```

---

## API 참조

**Result\<T,E\>**
- **Combine** / **CombineValues**
- **SuccessIf**, **FailureIf**, **Of**
- **Bind**, **Map**, **MapError**, **Tap**, **TapError**, **Ensure**, **EnsureWith**, **Check**, **Match**, **Finally**, **Or**, **OrElse**, **GetValueOrDefault**
- state를 받는 오버로드: **Map**, **Bind**, **Tap**, **Ensure**, **EnsureWith**, **Match**, **MapError**, **OrElse**, **Finally**, **TapError**, **Check** ([컨텍스트가 필요한 파이프라인](#6-컨텍스트가-필요한-파이프라인)).
- **BindSafe**, **MapSafe**, **TapSafe**
- 동기→비동기 브리징을 위한 오버로드.

**Maybe\<T\>**
- **Map**, **Bind**, **Tap**, **Match**, **Finally**
- **Where**, **TryGetValue**, **FromAlive**, **Execute**, **Or**, **OrElse**, **ToResult**, **ToResultWith**, **GetValueOrThrow** 등 (그리고 `NOPE.Runtime.UnityKit`에 있는, 선택해서 쓰는 Unity 생존 확인 확장 **WhereAlive**와 **TryGetAlive**)
- state를 받는 오버로드: **Map**, **Bind**, **Tap**, **Where**, **Match**, **ToResultWith** ([컨텍스트가 필요한 파이프라인](#6-컨텍스트가-필요한-파이프라인)).
- 컬렉션에서의 **TryFind**, **TryFirst**, **TryLast**, **Choose**.
- LINQ 연산자: **Select**, **SelectMany**, **Where**.

**Unity 어댑터** (`NOPE.Runtime.UnityKit`)
- **NopeWebRequest**: **GetTextUniTask** / **GetBytesUniTask** / **SendUniTask**, **Awaitable** 버전, **ToResult**.
- **NopeJson**: **FromJson**, **FromJsonOverwrite**. 에러 타입 **NopeError** / **NopeErrorKind**.

> 전체 목록은 `NOPE.Runtime.Core.Result` / `NOPE.Runtime.Core.Maybe` / `NOPE.Runtime.UnityKit`의 `.cs` 파일을 참조하세요.

---

## 라이선스

**MIT** 라이선스.  
기여 및 Pull 요청은 환영합니다.

---