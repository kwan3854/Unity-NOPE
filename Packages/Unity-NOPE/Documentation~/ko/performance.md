# 성능

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../performance.md) · **한국어** · [日本語](../ja/performance.md) · [中文](../zh-CN/performance.md)</sub>

다른 출처를 밝히지 않은 한, 이 페이지의 모든 숫자는 [헤드투헤드 벤치마크 페이지](../../../../docs/benchmarks/head-to-head.md)에서 가져왔습니다. 이 페이지는 2026-12-11의 CI 실행 결과로부터 스크립트가 생성합니다. 페이지는 커밋 438f452의 NOPE 소스와 CSharpFunctionalExtensions(CFE) 3.7.0을 비교합니다. 이 커밋에는 상태 전달 오버로드(#81)를 제외한 1.7.0의 런타임 변경이 모두 들어 있으며, 페이지는 상태 전달 오버로드를 측정하지 않습니다(그 숫자는 [6절](result.md#6-컨텍스트가-필요한-파이프라인)에 있습니다). 모든 실행은 GitHub 호스팅 러너, Linux x64에서 이루어졌습니다:

| 런타임 | 게시된 실행의 CPU | 페이지의 위치 |
|---|---|---|
| CoreCLR, .NET 8.0.34 | AMD EPYC 9V74 | [CoreCLR net8.0](../../../../docs/benchmarks/head-to-head.md#coreclr-net80-net-8034) |
| CoreCLR, .NET 9.0.23 | Intel Xeon 6975P-C | [CoreCLR net9.0](../../../../docs/benchmarks/head-to-head.md#coreclr-net90-net-9023) |
| Unity 6000.0.85f2 IL2CPP 플레이어 (Release, *Faster runtime*, Managed Stripping Level Minimal) | AMD EPYC 9V45 | [Unity 6 IL2CPP](../../../../docs/benchmarks/head-to-head.md#unity-6000085f2-il2cpp-release-optimizespeed-stripping-minimal-player-il2cpp-release-linux-x64) |
| Unity 6000.0.85f2 Mono 플레이어 | AMD EPYC 7763 | [Unity 6 Mono](../../../../docs/benchmarks/head-to-head.md#unity-6000085f2-mono-player-mono-linux-x64) |

숫자를 읽는 법([전체 설명](../../../../docs/benchmarks/head-to-head.md#how-to-read-the-tables)):

- 비율은 NOPE의 시간을 CFE의 시간으로 나눈 값입니다. 1보다 작으면 NOPE가 더 빠릅니다. 페이지는 같은 CPU 모델의 두 번째 CI 실행이 재현한 비율만 게시합니다.
- CoreCLR에서 B는 연산당 할당된 바이트입니다. 플레이어에서는 가비지 컬렉터를 끈 상태에서 연산당 힙이 늘어난 양입니다.
- **Unity 7은 보류 중입니다(#221).** Unity 7 플레이어(7000.0.0a23, 알파)와 macOS arm64 워크스테이션에서의 실행은 아직 페이지에 없습니다. 이 페이지의 어떤 숫자도, 그 문장이 밝히지 않는 한 Unity 7에 관한 것이 아닙니다.
- 여기의 어떤 내용도 Android, iOS, WebGL에 대한 주장이 아닙니다(#214).

## 동기 파이프라인

구매 한 건: 아이템을 찾고, 레벨·골드·인벤토리를 확인하고, 슬롯을 예약하고, 영수증을 접습니다. `static` 람다로, 구매 한 건당 시간(NOPE가 앞)과 NOPE의 시간을 CFE의 시간으로 나눈 값:

| 시나리오 | Unity 6000.0.85f2 IL2CPP, Linux x64, AMD EPYC 9V45 | Unity 6000.0.85f2 Mono, Linux x64, AMD EPYC 7763 | .NET 8.0.34, Linux x64, AMD EPYC 9V74 (격리 실행) |
|---|---|---|---|
| enum 오류, 혼합 결과 | [0.35×](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2): 60.5 ns, 0 B 대 173 ns, 35 B | [0.40×](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-3): 104 ns, 0 B 대 260 ns, 35 B | [0.73×](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes): 11.2 ns 대 15.3 ns, 양쪽 모두 0 B |
| enum 오류, 모든 구매가 첫 단계에서 실패 | [0.15×](../../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-2): 16.6 ns, 0 B 대 110 ns, 96 B | [0.25×](../../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-3): 70.4 ns, 0 B 대 285 ns, 96 B | [0.57×](../../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step): 7.96 ns 대 14.0 ns, 양쪽 모두 0 B |
| `IEquatable<T>`가 없는 struct 오류, 혼합 결과 | [0.11×](../../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-2): 74.3 ns, 0 B 대 699 ns, 376 B | [0.06×](../../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-3): 120 ns, 0 B 대 1,864 ns, 445 B | [0.25×](../../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes): 12.7 ns, 0 B 대 51.7 ns, 102.375 B |

CFE는 성공한 단계마다 오류를 `EqualityComparer<E>.Default`로 `default(E)`와 비교하는데, 이 비교자는 `IEquatable<E>`를 구현하지 않은 struct를 박싱합니다. NOPE는 여기서 할당하지 않습니다.

캡처하는 람다에서는 두 라이브러리 모두 클로저를 할당하므로 차이가 줄어듭니다. 첫 번째 시나리오에서 .NET 8.0.34와 .NET 9.0.23에서는 NOPE가 구매 한 건당 152.094 B, CFE도 같은 만큼을 할당하고([.NET 9.0.23 행](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-1)), 두 Unity 6000.0.85f2 플레이어(Linux x64)에서는 NOPE 325 B 대 CFE 360 B입니다. NOPE는 Mono 플레이어에서 CFE 시간의 0.77×(549 대 717 ns, AMD EPYC 7763), .NET 8.0.34에서 0.92×(29.8 대 32.5 ns, 격리 실행, AMD EPYC 9V74)입니다. IL2CPP 플레이어에서는 NOPE의 행이 "wide"와 "orders"로 모두 표시되어 페이지가 비율을 내지 않습니다: 프로세스별 중앙값이 217 ns를 중심으로 ±41% 퍼져 있고, 프로세스가 시나리오를 카탈로그 순서로 실행했을 때 284 ns, 역순으로 실행했을 때 165 ns가 걸렸습니다([IL2CPP 행](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2)). [상태 전달 오버로드](result.md#6-컨텍스트가-필요한-파이프라인)는 클로저를 없앱니다.

## 비동기 파이프라인

비동기 구매 한 건: 아이템을 불러오고(비동기), 레벨을 확인하고, 인벤토리를 확인한 뒤 슬롯을 예약하고(비동기), 영수증을 접습니다. NOPE는 UniTask에서, CFE는 `Task`에서, 즉 각자 설계된 태스크 타입에서 실행됩니다. 차이의 일부는 태스크 타입 자체의 비용이므로, 모든 행을 같은 태스크 타입으로 손으로 작성한 `async` 메서드와 함께 보여 줍니다([태스크 타입의 바닥값](../../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors)).

Unity 6000.0.85f2 Mono 플레이어(Linux x64, AMD EPYC 7763)에서, `static` 람다로:

| 시나리오 | UniTask 위의 NOPE | 손으로 작성한 `async UniTask` | `Task` 위의 CFE | 손으로 작성한 `async Task` | NOPE / CFE |
|---|---|---|---|---|---|
| 모든 단계가 즉시 완료 | 370 ns, 0 B | 214 ns, 0 B | 1,739 ns, 637 B | 703 ns, 269 B | [0.21×](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3) |
| 모든 단계가 일시 중단 | 1,854 ns, 0 B | 813 ns, 0 B | 6,958 ns, 2,565 B | 3,383 ns, 1,305 B | [0.27×](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3) |

이 우위의 상당 부분은 UniTask의 더 낮은 바닥값입니다. 자기 쪽의 손으로 작성한 메서드 위에 NOPE는 156 ns와 1,041 ns를, CFE는 1,037 ns와 3,576 ns를 더합니다([분해](../../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors-2)). 캡처하는 람다에서는 비율이 0.37×와 0.32×이고, NOPE는 구매 한 건당 341 B를, CFE는 978 B와 2,906 B를 할당합니다.

Unity 6000.0.85f2 IL2CPP 플레이어(Linux x64, AMD EPYC 9V45)에서, 모든 단계가 즉시 완료되고 `static` 람다일 때: UniTask 위의 NOPE는 205 ns, 0 B(손으로 작성한 `async UniTask`: 142 ns), `Task` 위의 CFE는 4,334 ns, 718 B(손으로 작성한 `async Task`: 1,572 ns, 331 B)입니다. 페이지는 이 쌍의 비율을 게시하지 않습니다: 재현되지 않았는데, 두 번째 실행에서 두 프로세스의 손으로 작성한 메서드(twin)가 서로 일치하지 않아 보류되었기 때문입니다. 페이지는 또 모든 단계가 일시 중단되는 시나리오를 어떤 실행이 설명할 때까지 IL2CPP에서 보류합니다([IL2CPP 행](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)).

CoreCLR에서 모든 단계가 일시 중단될 때, UniTask 위의 NOPE는 .NET 8.0.34(격리 실행, AMD EPYC 9V74)에서 `static` 람다로 `Task` 위의 CFE 시간의 0.90×(581 대 645 ns이며, 손으로 작성한 `async UniTask`는 233 ns, `async Task`는 293 ns), 캡처하는 람다로 0.91×이고, .NET 9.0.23(공유 프로세스, Intel Xeon 6975P-C)에서 0.82×와 0.81×입니다. 네 경우 모두 우위의 대부분은 UniTask의 더 낮은 바닥값입니다. `static` 람다로 NOPE는 0 B, `Task` 위의 CFE는 944.094 B를 할당합니다([.NET 8.0.34 행](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends), [.NET 9.0.23 행](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-1)). 모든 단계가 즉시 완료될 때는 페이지가 `Task` 위의 CFE에 대한 CoreCLR 비율을 게시하지 않으며, .NET 8.0.34의 원시 숫자에서는 `Task` 위의 CFE가 앞섭니다. `ValueTask` 위의 CFE에 대해서는 UniTask 위의 NOPE가 캡처하는 람다와 `static` 람다로 .NET 8.0.34(AMD EPYC 9V74)에서 그 시간의 0.83×와 0.82×, .NET 9.0.23(Intel Xeon 6975P-C)에서 0.69×와 0.63×이며, 네 비율 모두 격리 실행에서 재현되었습니다([.NET 8.0.34 행](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once), [.NET 9.0.23 행](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)). [CSharpFunctionalExtensions가 더 나은 경우](when-cfe-is-better.md)도 보세요.

`Awaitable` 백엔드는 UniTask 백엔드보다 CPU 비용이 큽니다. 같은 섹션에 그 숫자가 있습니다.

## 코드 크기

페이지의 시나리오와 함께 각 라이브러리가 Unity 6000.0.85f2 IL2CPP 플레이어(Release, *Faster runtime*, StandaloneLinux64, ELF64)에 더하는 섹션 바이트([코드 크기](../../../../docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player)):

| Managed Stripping Level | NOPE (UniTask 백엔드) | CFE |
|---|---:|---:|
| [Minimal](../../../../docs/benchmarks/head-to-head.md#managed-stripping-level-minimal), IL2CPP에서 Unity의 기본값 | +3,268,008 B (코드 +1,529,728 B) | +8,167,380 B (코드 +2,732,416 B) |
| [High](../../../../docs/benchmarks/head-to-head.md#managed-stripping-level-high) | +542,088 B (코드 +279,776 B) | +409,496 B (코드 +192,496 B) |

NOPE는 Minimal에서 더 작고 High에서 더 큽니다. 두 수준 모두에서 각 라이브러리의 플레이어는 모든 시나리오를 올바른 체크섬으로 실행했습니다. NOPE의 두 백엔드(`NOPE_UNITASK`와 `NOPE_AWAITABLE`)를 함께 컴파일하면 Minimal에서 1,497,188 B가 더 늘고 High에서는 0 B입니다. Unity 7의 코드 크기는 보류 중입니다(#221).

## 성능 참고 사항

라이브러리 선택보다 숫자를 더 크게 바꾸는 설정과 패턴입니다. 모두 NOPE의 아키텍처 감사에서 나왔으며, 감사는 다른 버전을 밝히지 않는 한 Apple M4 Max(macOS arm64)에서 Unity 6000.3.30f1로 NOPE 1.4.1을 측정했습니다.

- **IL2CPP 코드 생성.** *Faster (smaller) builds*(`Il2CppCodeGeneration.OptimizeSize`)에서는 같은 다섯 단계 파이프라인이 *Faster runtime*의 15.3 ns 대신 185.2 ns, 즉 12배 걸렸고, 감사의 시나리오 전체에서는 4배에서 22배였습니다(IL2CPP, Release, Minimal; [P-9](../../../../docs/design/01-runtime-performance.md#p-9-il2cpp-faster-smaller-builds-costs-an-order-of-magnitude)). 라이브러리를 바꿔서는 되찾을 수 없습니다. NOPE는 *Faster runtime*을 기준으로 설계되었고, 위의 IL2CPP 숫자는 모두 이 설정입니다.
- **명령줄에서 빌드한 Unity 7 플레이어.** 배치 모드 에디터가 `-releaseCodeOptimization` 없이 빌드한 Unity 7000.0.0a23 CoreCLR 플레이어에는 Debug 모드로 컴파일된 C#이 들어갑니다. 감사의 시나리오가 3배에서 19배 느렸고, 비동기 파이프라인은 호출당 30.9 ns, 0 B 대신 351.4 ns, 592 B였습니다([P-13](../../../../docs/design/01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default)). Unity 7 플레이어는 측정하기 전에 Release 모드 에디터에서 빌드하세요. 알파 한 버전의 결과이며, Unity 7 출시 전에 바뀔 수 있습니다.
- **Managed stripping과 코드 크기.** *Minimal*에서는 아무것도 호출하지 않아도 NOPE를 참조하는 것만으로 네이티브 코드가 53 KB 늘었고, UniTask 오버로드 121개를 함께 컴파일하면 575 KB가 더 늘었습니다(대신 `Awaitable` 오버로드 121개면 446 KB). *High*에서는 쓰지 않는 패키지가 64바이트였습니다(IL2CPP, *Faster runtime*; [A-10](../../../../docs/design/02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)).
- **struct 페이로드와 오류의 `IEquatable<T>`.** 결과의 `==`와 `Equals`는 `IEquatable<T>`를 구현하지 않은 struct `T`나 `E`를 박싱합니다. 48바이트 struct 페이로드를 가진 `Result`를 백만 번 비교했을 때, Mono 플레이어에서 한 번에 193.4 ns와 가비지 컬렉션 1,551회, IL2CPP 플레이어에서 99.8 ns와 623회, Unity 7000.0.0a23(알파) CoreCLR 플레이어에서 196.2 ns와 78회였고, enum 오류를 가진 `Result<int, ErrorCode>`는 0.4~13.7 ns에 컬렉션이 없었습니다([P-7](../../../../docs/design/01-runtime-performance.md#p-7-equality-and-hashing)). 그런 struct에는 `IEquatable<T>`를 구현하세요. NOPE 자신의 `Unit`은 1.7.0부터 구현합니다(#102).
- **`Awaitable`에는 할당 없는 빠른 경로가 없습니다.** `Awaitable<T>`에는 완료된 값을 만드는 공개 팩토리가 없으므로, NOPE의 `Awaitable` 오버로드는 평범한 `async` 메서드로 남으며, UniTask 백엔드처럼 모든 단계가 이미 완료되었을 때 그 작업을 건너뛸 수 없습니다([A-4](../../../../docs/design/02-async-architecture.md#a-4-awaitable-cannot-have-an-allocation-free-fast-path)). 호출당 비용이 중요하면 UniTask 백엔드를 쓰거나, 경계에서 `awaitable.AsUniTask()`를 쓰세요.
- **Debug 모드의 Code Optimization과 개발 빌드(최적화 없는 C#).** 에디터의 **Code Optimization**이 **Debug**로 설정되어 있거나(에디터 상태 표시줄 오른쪽의 벌레 아이콘이나 *Preferences > General > Code Optimization On Startup*에서 전환) 개발 플레이어 빌드에서는 C#이 최적화 없이 컴파일됩니다. 이때 `async` 상태 머신에 진입하는 완료된 UniTask 오버로드에서 호출당 104~560 B가 할당됩니다(동기 메서드와 빠른 경로 UniTask 오버로드는 0 B 유지). 최적화된 빌드(Release 코드 최적화, 비개발 플레이어)에서는 이 모든 경로가 0 B를 할당하므로([할당 기준선](../../../../docs/testing/allocation-baseline.md)), 할당을 프로파일링하기 전에 Release로 전환하세요.

## IL2CPP에서 예외 인스턴스 재사용

IL2CPP에서는 같은 예외 인스턴스를 `ExceptionDispatchInfo`로 캡처해 다시 던질 때마다 런타임이 그 다시 던지기의 프레임을 인스턴스에 덧붙이므로, `StackTrace`가 끝없이 길어집니다. 예외가 지나가는 모든 `async` 메서드, UniTask, `Awaitable`, 그리고 NOPE의 비동기 연산자가 그렇게 합니다. #157에서 한 인스턴스를 500번 다시 던지자 Unity 6000.0.85f2 IL2CPP 플레이어에서 `StackTrace`가 5,379자에서 2,728,921자로 늘었고(살아 있는 힙 +7.84 MB), 예외를 재사용하던 테스트 클래스는 Unity 7000.0.0a23(알파) IL2CPP에서 21초 만에 8 GB에 이르렀습니다. 그러니 예외 하나를 필드에 두고 실패할 때마다 던지지 마세요. 실패마다 새로 만들거나 오류 값을 반환하세요. `Result<T, E>`가 바로 그 용도입니다.

## Burst

**타입은 되고, 연산자는 안 됩니다.**

비관리(unmanaged) 타입 인수(기본형, enum, 비관리 struct)와 함께 쓰면 `Result<T, E>`와 `Maybe<T>`는 비관리 struct이며 Unity Burst(`[BurstCompile]`)에서 컴파일됩니다:

- **Burst 안에서 되는 것:** 생성(`Success`, `Failure`, 암시적 변환, `Maybe<T>.From`, `Maybe<T>.None`), 분기(`IsSuccess`, `IsFailure`, `HasValue`, `HasNoValue`), 값과 오류 읽기(`Value`, `Error`), `TryGetValue`, `TryGetError`, `Deconstruct`(위치 패턴 포함), `GetValueOrDefault`. Burst 플레이어 빌드에서는 실패한 결과의 `Value`나 성공한 결과의 `Error`를 읽으면 예외를 던지는 대신 애플리케이션이 중단됩니다(Burst가 `throw`를 abort로 바꾸기 때문입니다). 잡 안에서는 `TryGetValue`와 `TryGetError`를 쓰는 편이 안전합니다.
- **Burst 안에서 안 되는 것:** NOPE의 파이프라인 연산자(`Map`, `Bind`, `Ensure`, `Tap`, `Match`, `Finally`, `OrElse`, `Check` 및 상태 전달 오버로드). 이 연산자들은 모두 관리 델리게이트(`Func<>` 또는 `Action<>`)를 받기 때문에 Burst가 `BC1016`(`The managed function ... is not supported`)으로 거부합니다. 어셈블리 안에 `BC1016`이 하나만 있어도 Burst는 그 어셈블리의 모든 진입점을 관리 코드로 폴백하며, Burst AOT 플레이어 빌드가 실패합니다. `Equals`, `==`, `!=`(어떤 `T`와 `E`든 `EqualityComparer<T>.Default`를 호출하므로 `BC1016`)과 `ToString()`(`string` 할당)도 Burst에서 사용할 수 없습니다. 비교할 때는 `TryGetValue` / `TryGetError`와 페이로드 자체의 `==`를 쓰세요.

Burst 잡 안에서는 연산자를 체이닝하는 대신 `Result<T, E>`와 `Maybe<T>`를 데이터로 다루고 직접 분기하세요:

```csharp
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

public enum StepError { None, OutOfRange, InvalidWeight }

[BurstCompile]
public struct ComputeScoreJob : IJob
{
    public int Input;
    public NativeArray<int> Output;
    public NativeArray<StepError> Error;

    public void Execute()
    {
        Result<int, StepError> step = Validate(Input);
        if (!step.TryGetValue(out int valid))
        {
            Error[0] = step.TryGetError(out StepError error) ? error : StepError.None;
            return;
        }

        Maybe<int> bonus = valid > 10 ? Maybe<int>.From(valid * 2) : Maybe<int>.None;
        Output[0] = bonus.TryGetValue(out int b) ? b : valid;
        Error[0] = StepError.None;
    }

    private static Result<int, StepError> Validate(int value)
    {
        if (value <= 0) return Result<int, StepError>.Failure(StepError.OutOfRange);
        if (value > 1000) return Result<int, StepError>.Failure(StepError.InvalidWeight);
        return Result<int, StepError>.Success(value);
    }
}
```

`NOPE_UNITASK`가 정의되어 있을 때 `GetValueOrDefault` 같은 NOPE 확장 메서드를 호출하는 Burst 어셈블리는 `.asmdef`에서 `UniTask`도 참조해야 합니다(그렇지 않으면 C# 오버로드 해석이 `CS0012`로 실패합니다). UniTask 백엔드에서 NOPE를 쓰는 다른 어셈블리와 같습니다.

NOPE는 Burst 호환 파이프라인 연산자를 제공하지 않습니다. 델리게이트 없는 struct 펑터 연산자(`MapF<..., TFunc>`)는 Burst에서 컴파일되지만, IL2CPP와 Mono에서 캐시된 델리게이트보다 빠르지 않았고, 호출할 때마다 타입 인수를 명시해야 하며 람다를 받을 수 없습니다([포지셔닝 4.7](../../../../docs/design/positioning.md#47-unity-semantics-and-burst), [6.3](../../../../docs/design/positioning.md#63-rejected-with-the-measurement-that-rejected-it)). Burst 연산자가 요청되면 `NOPE.Runtime`이 아니라 별도 어셈블리로 추가합니다. 배포 패키지 `com.kwanjoong.nope`는 `com.unity.burst`에 의존하지 않으며, 저장소의 Unity CI가 `Assets/Tests/Burst`(`NOPE.Tests.Burst`)로 타입 수준의 Burst 컴파일을 검증합니다.
