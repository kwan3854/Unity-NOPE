<div align="center">

<img src="Documentation~/NOPE.png" alt="NOPE: No Overused Possibly Evil Exceptions" width="480">

### 예외도 null도 없이, Unity를 위한 결과와 선택적 값

동기 코드, UniTask, Unity 6 `Awaitable`을 위한 readonly struct `Result<T, E>`와 `Maybe<T>`.<br>
람다가 아무것도 캡처하지 않는 파이프라인은 아무것도 할당하지 않습니다.

[![OpenUPM](https://img.shields.io/npm/v/com.kwanjoong.nope?label=OpenUPM&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.kwanjoong.nope/)
[![.NET CI](https://img.shields.io/github/actions/workflow/status/kwan3854/Unity-NOPE/dotnet-ci.yml?branch=main&label=tests)](https://github.com/kwan3854/Unity-NOPE/actions/workflows/dotnet-ci.yml?query=branch%3Amain)
[![Unity 2022.3+](https://img.shields.io/badge/Unity-2022.3%2B-555?logo=unity)](Packages/Unity-NOPE/package.json)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue)](LICENSE)

[English](README.md) · **한국어** · [日本語](README-JP.md) · [中文](README-CN.md)

</div>

## 왜 NOPE인가

<a id="개발-동기-및-특징"></a>CI에서 CSharpFunctionalExtensions(CFE) 3.7.0과 비교해 측정했고, 모든 비율은 두 번째 실행에서 재현된 값입니다.

- **더 빠른 파이프라인:** Unity 6 IL2CPP 플레이어에서 CFE보다 최대 2.9배 빠릅니다([차트](#동기-파이프라인)).
- **가비지 없음:** `static` 람다를 쓰면 측정한 모든 런타임에서 구매 한 건당 0 B입니다([차트](#할당)).
- **UniTask 비동기:** `Task` 위의 CFE보다 최대 4.7배 빠르고, `Awaitable`에서는 CFE가 빠릅니다([차트](#비동기-파이프라인)).
- **기본 설정에서 더 작은 IL2CPP 플레이어:** Minimal 스트리핑에서 CFE보다 4.90 MB 작습니다([차트](#코드-크기)).
- **숨은 것이 없음:** 의존성도, 전역 설정도, 스레드 전환도 없습니다([기능](#기능-개요)).

<p align="center">
<a id="동기-파이프라인" href="docs/benchmarks/head-to-head.md"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/sync-time-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/sync-time-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/sync-time-light-wide.svg">
  <img src="docs/benchmarks/charts/sync-time-light.svg" alt="동기 구매 한 건당 시간, 낮을수록 좋음. Unity 6 IL2CPP: NOPE 60.5 ns, CFE 173 ns, CFE보다 2.9배 빠름. Unity 6 Mono: NOPE 104 ns, CFE 260 ns, CFE보다 2.5배 빠름. .NET 8: NOPE 11.2 ns, CFE 15.3 ns, CFE보다 1.4배 빠름. .NET 9: 보류, 두 프로세스가 일치하지 않음.">
</picture></a><br>
<sub>Unity 6000.0.85f2 IL2CPP(AMD EPYC 9V45)와 Mono(AMD EPYC 7763) 플레이어, .NET 8.0.34(AMD EPYC 9V74); Linux x64, GitHub 호스팅 러너. 실행 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890433493">48890433493</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890437495">48890437495</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48897165051">48897165051</a>. <a href="docs/benchmarks/head-to-head.md">벤치마크 페이지</a> · <a href="docs/benchmarks/charts/README.md#time-per-synchronous-purchase">표로 보는 숫자</a></sub>
</p>

차트의 라벨은 영어입니다. 같은 숫자를 위 설명과 [표](docs/benchmarks/charts/README.md)에서 볼 수 있습니다.

## 30초 예제

예외도, `null`도, 할당도 없이 네 가지 방식으로 실패할 수 있는 구매:

```csharp
using NOPE.Runtime.Core.Result;

enum BuyError { NotFound, LevelTooLow, NotEnoughGold, InventoryFull }

Result<Receipt, BuyError> Buy(Player player, Shop shop, int itemId) =>
    shop.Find(itemId)                                        // Result<Item, BuyError>
        .Ensure(player, static (item, p) => item.Level <= p.Level, BuyError.LevelTooLow)
        .Ensure(player, static (item, p) => item.Price <= p.Gold, BuyError.NotEnoughGold)
        .Bind(shop, static (item, s) => s.Reserve(item))     // Result<Receipt, BuyError>
        .Tap(player, static (receipt, p) => p.Gold -= receipt.Price);

string message = Buy(player, shop, 42).Match(
    static receipt => $"Bought {receipt.Item}",
    static error => error == BuyError.NotEnoughGold ? "Not enough gold" : error.ToString());
```

- 각 단계는 앞 단계가 성공했을 때만 실행됩니다. 첫 실패가 나머지를 건너뛰고 `Match`로 갑니다.
- 오류 타입은 직접 정합니다(여기서는 enum). 그래서 시그니처에 호출이 실패할 수 있는 모든 경우가 드러납니다.
- 람다는 `static`이고 컨텍스트를 상태로 받으므로 파이프라인은 아무것도 할당하지 않습니다([컨텍스트가 필요한 파이프라인](Packages/Unity-NOPE/Documentation~/ko/result.md#6-컨텍스트가-필요한-파이프라인)).

비동기 단계도 UniTask나 Unity 6 `Awaitable` 위에서 같은 방식으로 연결됩니다([비동기](Packages/Unity-NOPE/Documentation~/ko/async.md)).

## 설치 방법

```
openupm add com.kwanjoong.nope
```

또는 **Window › Package Manager › + › Add package from git URL…** 에서:

```
https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE
```

버전을 고정하려면 태그를 붙이세요(예: `#v1.8.0`). 이 패키지는 다른 패키지에 의존하지 않습니다. 비동기 코드에는 스크립팅 심볼을 하나 정의하세요:

| 심볼 | 추가되는 것 | 필요한 것 |
|---|---|---|
| `NOPE_UNITASK` | `UniTask` 비동기 오버로드 | [UniTask](https://github.com/Cysharp/UniTask) |
| `NOPE_AWAITABLE` | `Awaitable` 비동기 오버로드 | Unity 6 이상 |

둘 다 없으면 동기 API를 씁니다. 버전, 두 심볼을 함께 정의하기, 스트리핑된 플레이어, 샘플은 [시작하기](Packages/Unity-NOPE/Documentation~/ko/getting-started.md)에 있습니다.

에디터가 이 설정을 확인합니다: UniTask가 설치되어 있는데 활성 빌드 타깃에 두 심볼이 모두 없거나, 심볼이 다른 빌드 타깃에만 정의되어 있으면 NOPE가 경고를 한 번 남깁니다([자세히](Packages/Unity-NOPE/Documentation~/ko/getting-started.md#심볼-정의)).

## 샘플

**Window › Package Manager › Unity NOPE › Samples**에서 가져옵니다([자세히](Packages/Unity-NOPE/Documentation~/ko/getting-started.md#샘플)).

| 샘플 | 보여 주는 것 | 필요한 것 |
|---|---|---|
| Basics | `Result` 파이프라인, `Maybe`, 분해, 할당 없는 상태 전달 오버로드 | NOPE만 |
| Async with UniTask | 빠른 경로를 타는 비동기 파이프라인, 상태로 넘기는 `CancellationToken`, 실패와 구분되는 취소 | UniTask와 `NOPE_UNITASK` |
| NOPE with VContainer | `Result<T, E>`를 반환하는 서비스와 `LifetimeScope`로 연결한 `IStartable` 프레젠터 | VContainer |
| NOPE with MessagePipe | `UniTask<Result<T, E>>` 비동기 요청 핸들러, `Match` 구독자, 실패와 구분되는 취소 | UniTask, `NOPE_UNITASK`, MessagePipe |
| CSharpFunctionalExtensions interop | 단계적인 마이그레이션을 위한 `ToNope()`와 `ToCfe()` | CSharpFunctionalExtensions |

## 성능

GitHub 호스팅 러너(Linux x64)의 CI에서 측정했고, 비율은 모두 두 번째 실행에서 재현된 값입니다([벤치마크 페이지](docs/benchmarks/head-to-head.md)). Unity 7은 보류 중이고(#221) Android, iOS, WebGL은 다루지 않으며(#214), 전체 표는 [성능 가이드](Packages/Unity-NOPE/Documentation~/ko/performance.md)에 있습니다.

### 할당

<p align="center">
<a href="docs/benchmarks/head-to-head.md"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/allocations-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/allocations-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/allocations-light-wide.svg">
  <img src="docs/benchmarks/charts/allocations-light.svg" alt="구매 한 건당 할당 바이트, static 람다, 낮을수록 좋음. enum 오류: NOPE는 모든 곳에서 0 B; CFE는 두 Unity 6 플레이어에서 35 B, .NET 8과 9에서 0 B. IEquatable 없는 struct 오류: NOPE는 모든 곳에서 0 B; CFE는 IL2CPP 376 B, Mono 445 B, .NET 102 B.">
</picture></a><br>
<sub>Unity 6000.0.85f2 IL2CPP와 Mono 플레이어: 컬렉터를 끈 상태의 힙 증가량. .NET 8.0.34와 9.0.23: 런타임이 센 바이트. 실행 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a>, <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890437495">48890437495</a>. <a href="docs/benchmarks/head-to-head.md">벤치마크 페이지</a> · <a href="docs/benchmarks/charts/README.md#bytes-allocated-per-purchase">표로 보는 숫자</a></sub>
</p>

CFE는 `IEquatable<E>`를 구현하지 않은 struct 오류를 박싱합니다. 캡처하는 람다는 두 라이브러리 모두에서 클로저를 할당하며, NOPE의 [상태 전달 오버로드](Packages/Unity-NOPE/Documentation~/ko/result.md#6-컨텍스트가-필요한-파이프라인)는 동기 코드와 `Result` 비동기 체인에서 이를 없앱니다([자세히](Packages/Unity-NOPE/Documentation~/ko/performance.md#동기-파이프라인), [할당 기준표](docs/testing/allocation-baseline.md)).

### 비동기 파이프라인

<p align="center">
<a href="docs/benchmarks/head-to-head.md#async-the-task-types-floors-2"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/async-mono-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/async-mono-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/async-mono-light-wide.svg">
  <img src="docs/benchmarks/charts/async-mono-light.svg" alt="Unity 6 Mono 플레이어의 비동기 구매, static 람다, 낮을수록 좋음. 모든 단계가 즉시 완료: UniTask 위의 NOPE 370 ns, 손으로 작성한 UniTask 214 ns, Awaitable 위의 NOPE 3,461 ns, 손으로 작성한 Awaitable 1,581 ns, Task 위의 CFE 1,739 ns, 손으로 작성한 Task 703 ns. 모든 단계가 일시 중단: 1,854, 813, 5,248, 2,705, 6,958, 3,383 ns.">
</picture></a><br>
<sub>Unity 6000.0.85f2 Mono 플레이어, Linux x64, AMD EPYC 7763. 실행 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a>과 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890433493">48890433493</a>. <a href="docs/benchmarks/head-to-head.md#async-the-task-types-floors-2">벤치마크 페이지</a> · <a href="docs/benchmarks/charts/README.md#async-purchase-on-the-unity-6000085f2-mono-player">표로 보는 숫자</a></sub>
</p>

각 라이브러리를 자신에게 맞는 태스크 타입 위에서, 같은 타입으로 직접 작성한 메서드(그 타입의 바닥값)와 나란히 측정했습니다. NOPE 우위의 상당 부분은 UniTask의 낮은 바닥값 덕분입니다. 모든 단계가 즉시 완료되면 `Awaitable` 위의 NOPE가 `Task` 위의 CFE보다 느리므로, 속도가 중요하면 UniTask를 쓰세요([자세히](Packages/Unity-NOPE/Documentation~/ko/performance.md#비동기-파이프라인)).

### 코드 크기

<p align="center">
<a href="docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/code-size-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/code-size-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/code-size-light-wide.svg">
  <img src="docs/benchmarks/charts/code-size-light.svg" alt="각 라이브러리가 IL2CPP 플레이어에 더하는 크기, 낮을수록 좋음. Minimal 스트리핑: NOPE 3.27 MB, CFE 8.17 MB. High 스트리핑: NOPE 542 KB, CFE 409 KB.">
</picture></a><br>
<sub>Unity 6000.0.85f2, IL2CPP, Release, Faster runtime, Linux x64(ELF64). 라이브러리가 없는 같은 플레이어와 비교한 섹션 바이트, NOPE는 UniTask 백엔드. 1 MB = 1,000,000 바이트. 실행 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a>과 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48895969474">48895969474</a>. <a href="docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player">벤치마크 페이지</a> · <a href="docs/benchmarks/charts/README.md#what-each-library-adds-to-an-il2cpp-player">표로 보는 숫자</a></sub>
</p>

NOPE는 Minimal(Unity 기본값)에서 더 작고 High에서 더 큽니다([자세히](Packages/Unity-NOPE/Documentation~/ko/performance.md#코드-크기)). <a id="성능-참고-사항"></a>라이브러리보다 설정이 더 중요합니다([성능 참고 사항](Packages/Unity-NOPE/Documentation~/ko/performance.md#성능-참고-사항)). 비관리 타입 인수를 쓰면 `Result<T, E>`와 `Maybe<T>`는 [Burst](Packages/Unity-NOPE/Documentation~/ko/performance.md#burst)에서 데이터로 컴파일되지만, 연산자는 안 됩니다.

## 기능 개요

<table>
<tr>
<td width="50%" valign="top"><b><code>Result&lt;T, E&gt;</code></b><br>성공, 또는 직접 정한 타입의 오류. <code>Bind</code>, <code>Map</code>, <code>Ensure</code>, <code>Tap</code>, <code>Match</code>, <code>Combine</code> 등으로 연결합니다. <a href="Packages/Unity-NOPE/Documentation~/ko/result.md">가이드</a></td>
<td width="50%" valign="top"><b><code>Maybe&lt;T&gt;</code></b><br><code>null</code> 없는 값 또는 없음: LINQ, 컬렉션 헬퍼, 파괴된 Unity 오브젝트를 없음으로, 인스펙터 필드용 <code>SerializableMaybe&lt;T&gt;</code>. <a href="Packages/Unity-NOPE/Documentation~/ko/maybe.md">가이드</a></td>
</tr>
<tr>
<td valign="top"><b>동기와 비동기</b><br>UniTask나 Unity 6 <code>Awaitable</code> 위의 같은 연산자. 동기와 비동기 단계를 어떻게 섞어도 됩니다. <a href="Packages/Unity-NOPE/Documentation~/ko/async.md">가이드</a></td>
<td valign="top"><b>설계부터 가비지 없음</b><br>readonly struct와 정적 연산자. 상태 전달 오버로드는 클로저 없이 컨텍스트를 전달합니다. <a href="Packages/Unity-NOPE/Documentation~/ko/result.md#6-컨텍스트가-필요한-파이프라인">가이드</a></td>
</tr>
<tr>
<td valign="top"><b>Unity 어댑터</b><br><code>UnityWebRequest</code>와 <code>JsonUtility</code>의 실패를 하나의 오류 타입을 가진 Result로. <a href="Packages/Unity-NOPE/Documentation~/ko/unity-adapters.md">가이드</a></td>
<td valign="top"><b>분석기</b><br><code>NOPE001</code>은 Result를 버리면 경고합니다. 패키지에 들어 있어 설치할 것이 없습니다. <a href="#분석기">아래</a></td>
</tr>
<tr>
<td valign="top"><b>의존성 없음</b><br>혼자 설치되고 <code>link.xml</code>이 필요 없습니다. CI가 스트리핑된 Mono와 IL2CPP 플레이어에서 실행합니다. <a href="Packages/Unity-NOPE/Documentation~/ko/getting-started.md#스트리핑된-플레이어">가이드</a></td>
<td valign="top"><b>숨은 동작 없음</b><br>전역 설정도, 자체 스레드 전환도 없습니다. <code>default(Result&lt;T, E&gt;)</code>는 실패입니다. <a href="Packages/Unity-NOPE/Documentation~/ko/when-cfe-is-better.md#메인-스레드로-돌아오는-동작에-기대고-있을-때">자세히</a></td>
</tr>
<tr>
<td valign="top"><b>R3 어댑터</b><br><code>Observable&lt;Result&lt;T, E&gt;&gt;</code>와 <code>Maybe&lt;T&gt;</code> 스트림을 위한 선택 어셈블리 <code>NOPE.R3</code>(항목당 0 B, R3가 설치된 경우에만 컴파일). <a href="Packages/Unity-NOPE/Documentation~/ko/r3.md">가이드</a></td>
<td valign="top"><b>MemoryPack 어댑터</b><br><code>Result&lt;T, E&gt;</code>와 <code>Maybe&lt;T&gt;</code>용 IL2CPP 안전 포매터를 제공하는 선택 <code>NOPE.MemoryPack</code> 어셈블리(MemoryPack이 설치된 경우에만 컴파일, 미설치 시 0 B). <a href="Packages/Unity-NOPE/Documentation~/ko/memorypack.md">가이드</a></td>
</tr>
</table>

## NOPE와 CFE 한눈에 비교

<a id="csharpfunctionalextensions가-더-나은-경우"></a>항목마다 어느 쪽이 앞서는지 정리했습니다. 항목을 누르면 자세한 내용으로 이동합니다.

| | 우위 | 요약 |
|---|---|---|
| [동기 파이프라인](#동기-파이프라인) | **NOPE** | 2.9배(IL2CPP), 2.5배(Mono), 1.4배(.NET 8) 빠름 |
| [할당](#할당) | **NOPE** | `static` 람다로 0 B. CFE는 Unity 6에서 35 B(enum 오류)~445 B(`IEquatable` 없는 struct 오류) |
| [캡처하는 람다](Packages/Unity-NOPE/Documentation~/ko/when-cfe-is-better.md#람다가-캡처할-때) | 비슷함 | 둘 다 같은 클로저를 할당. NOPE는 CFE 시간의 0.83×(Mono) |
| [UniTask 위의 NOPE](#비동기-파이프라인) | **NOPE** | `Task` 위의 CFE보다 3.8배~4.7배 빠름(Unity 6 Mono) |
| [`Awaitable` 위의 NOPE](Packages/Unity-NOPE/Documentation~/ko/when-cfe-is-better.md#awaitable을-쓸-때) | 상황별 | 단계가 즉시 완료되면 `Task` 위의 CFE가 2.0배, 일시 중단되면 NOPE가 1.3배 빠름(Unity 6 Mono) |
| [`Task`나 `ValueTask` 위의 비동기](Packages/Unity-NOPE/Documentation~/ko/when-cfe-is-better.md#비동기-코드가-task나-valuetask-위에-있을-때) | **CFE** | NOPE에는 UniTask나 `Awaitable`이 필요 |
| [IL2CPP 크기, Minimal](#코드-크기) | **NOPE** | +3.27 MB 대 +8.17 MB. Minimal은 Unity 기본값 |
| [IL2CPP 크기, High](Packages/Unity-NOPE/Documentation~/ko/when-cfe-is-better.md#high로-스트리핑할-때) | **CFE** | +409 KB 대 +542 KB |
| [분석기](#분석기) | **NOPE** | `NOPE001`~`NOPE008`이 패키지에 포함. CFE 패키지에는 없음 |
| [`await` 후 메인 스레드 복귀](Packages/Unity-NOPE/Documentation~/ko/when-cfe-is-better.md#메인-스레드로-돌아오는-동작에-기대고-있을-때) | **CFE** | 설정에 따라 메인 스레드에서 재개 가능. NOPE는 스레드를 전환하지 않음 |
| [API 범위](Packages/Unity-NOPE/Documentation~/ko/when-cfe-is-better.md#결과와-선택적-값-이상이-필요할-때) | **CFE** | NOPE는 CFE 메서드 계열 62개 중 38개 제공. `Entity`와 `ValueObject` 없음 |
| [`using` 하나](Packages/Unity-NOPE/Documentation~/ko/when-cfe-is-better.md#using-하나를-원할-때) | **CFE** | NOPE의 API는 네임스페이스 세 개에 나뉘어 있음 |

[CFE가 대등하거나 더 나은 측정 사례 전체](docs/benchmarks/head-to-head.md#where-cfe-is-as-good-or-better) · [CFE에서 옮겨 오기](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)(영어)

## 분석기

패키지에 Roslyn 분석기 여덟 개가 들어 있으며, Unity 2022.3 이상에서 `NOPE.Runtime`을 참조하는 모든 어셈블리에서 실행됩니다. 설치할 것이 없고, 플레이어 빌드에는 아무것도 들어가지 않습니다.

| 규칙 | 기본값 | 보고하는 것 |
|---|---|---|
| `NOPE001` | Warning | 문장이 `Result<T, E>`를 버려서(await 여부와 무관) 실패가 사라지는 경우. |
| `NOPE002` | Off | `await` 뒤의 `catch (Exception)`. 취소도 함께 잡습니다. |
| `NOPE003` | Off | 예외가 날 수 있는 `Value`나 `Error` 읽기. 경로에 확인이 없거나 상태가 반대인 경우입니다. |
| `NOPE004` | Off | state를 받는 오버로드가 있는 연산자에 넘긴, 캡처하는 람다. 호출마다 클로저를 할당합니다. |
| `NOPE005` | Off | `UnityEngine.Object`의 `Maybe<T>.From`. 파괴된 오브젝트를 값으로 가집니다. `FromAlive`는 그것을 `None`으로 만듭니다. |
| `NOPE006` | Off | NOPE 메서드가 동기 콜백으로 받는 `async` 람다(`async void`, 또는 반환된 `Result` 안의 태스크). |
| `NOPE007` | Off | `default(Result<T, E>)` 또는 `new Result<T, E>()`: 어떤 코드도 고르지 않은 실패. |
| `NOPE008` | Off | `Success(null)`, `Failure(null)`, 또는 `Result`로 변환되는 상수 `null`. |

`NOPE003`, `NOPE004`, `NOPE005`에는 코드 수정이 딸려 있습니다. Rider, Visual Studio, VS Code가 코드를 고쳐 쓰는 수정을 제안합니다. 예를 들어 `Map(x => x + bonus)`를 `Map(bonus, static (x, bonus) => x + bonus)`로 바꿉니다.

```csharp
Save(data);       // NOPE001: 실패가 사라짐
_ = Save(data);   // 괜찮음: 명시적으로 버림
```

> [!IMPORTANT]
> 프로젝트가 경고를 오류로 바꾼다면, 무시한 Result 때문에 컴파일이 실패합니다. 처리하는 방법, 규칙을 낮추는 방법, 한 곳만 억제하는 방법은 [분석기 가이드](Packages/Unity-NOPE/Documentation~/ko/analyzers.md)에 있습니다.

## 가이드

| 가이드 | 다루는 내용 |
|---|---|
| <a id="예제-프로젝트"></a><a id="csharpfunctionalextensions에서-옮겨-오기"></a>[시작하기](Packages/Unity-NOPE/Documentation~/ko/getting-started.md) | 자세한 설치, 심볼, 스트리핑된 플레이어, 샘플, 같은 파일의 R3 |
| <a id="resultte-사용법"></a><a id="1-result-생성하기"></a><a id="2-combine--combinevalues"></a><a id="3-successif-failureif-of"></a><a id="4-bind-map-maperror-tap-ensure-match-finally"></a><a id="5-출력과-분해"></a><a id="6-컨텍스트가-필요한-파이프라인"></a>[Result\<T, E\>](Packages/Unity-NOPE/Documentation~/ko/result.md) | Result 생성, 결합, 연결; 출력과 분해; 상태 전달 오버로드 |
| <a id="maybet-사용법"></a><a id="1-maybe-생성하기"></a><a id="2-주요-maybe-메서드"></a><a id="3-컬렉션-헬퍼"></a><a id="4-linq-통합"></a><a id="5-unity-오브젝트-생존-확인-파괴된-오브젝트"></a>[Maybe\<T\>](Packages/Unity-NOPE/Documentation~/ko/maybe.md) | Maybe 생성, 메서드, 컬렉션 헬퍼, LINQ, Unity 오브젝트 생존 확인 |
| <a id="비동기-지원"></a><a id="nope_unitask-또는-nope_awaitable"></a><a id="두-심볼을-함께-정의하기"></a><a id="동기--비동기-브리징"></a>[비동기](Packages/Unity-NOPE/Documentation~/ko/async.md) | UniTask 또는 `Awaitable`, 두 심볼을 함께 정의하기, 동기 ↔ 비동기 브리징, 취소를 취소로 남기기(`CatchPolicy`) |
| <a id="unity-어댑터-unitywebrequest와-jsonutility"></a>[Unity 어댑터](Packages/Unity-NOPE/Documentation~/ko/unity-adapters.md) | `UnityWebRequest`와 `JsonUtility`를 Result로 |
| [분석기](Packages/Unity-NOPE/Documentation~/ko/analyzers.md) | `NOPE001`~`NOPE008`이 보고하는 것과 건너뛰는 것, 심각도, 억제, 코드 수정 |
| <a id="간단한-이전--이후-비교"></a><a id="nope-없이"></a><a id="nope-사용"></a><a id="사용-예제"></a>[예제](Packages/Unity-NOPE/Documentation~/ko/examples.md) | 이전과 이후, 그리고 짧은 레시피 |
| [성능](Packages/Unity-NOPE/Documentation~/ko/performance.md) | head-to-head 숫자 전체, 라이브러리보다 중요한 설정, 그리고 Burst(타입만) |
| [CFE가 더 나은 경우](Packages/Unity-NOPE/Documentation~/ko/when-cfe-is-better.md) | 위의 각 경우와 그 숫자 |
| [CFE에서 옮겨 오기](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md) (영어) | CFE의 각 메서드 계열이 NOPE에서 무엇이 되는지, 동작 차이 |
| <a id="api-참조"></a>[모든 가이드와 API 한눈에 보기](Packages/Unity-NOPE/Documentation~/ko/README.md) | 목차, 기능 목록, API 참조 |

## 라이선스

MIT. [LICENSE](LICENSE)를 보세요. 기여와 풀 리퀘스트를 환영합니다: [CONTRIBUTING.md](CONTRIBUTING.md)를 보세요.
