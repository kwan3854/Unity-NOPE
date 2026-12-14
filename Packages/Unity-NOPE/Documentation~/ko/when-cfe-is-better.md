# CSharpFunctionalExtensions가 더 나은 경우

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../when-cfe-is-better.md) · **한국어** · [日本語](../ja/when-cfe-is-better.md) · [中文](../zh-CN/when-cfe-is-better.md)</sub>

다음 경우에는 CSharpFunctionalExtensions(CFE) 3.7.0이 더 나은 선택이거나 대등합니다. [성능](performance.md)과 마찬가지로, 이 페이지의 head-to-head 숫자는 [벤치마크 페이지](../../../../docs/benchmarks/head-to-head.md)의 CI 실행, 즉 GitHub 호스팅 러너(Linux x64)에서 나온 것입니다. 이 페이지에는 측정된 경우 가운데 [CFE가 대등하거나 더 나은 경우](../../../../docs/benchmarks/head-to-head.md#where-cfe-is-as-good-or-better)가 모두 나와 있습니다.

## 결과와 선택적 값 이상이 필요할 때

CFE의 API가 더 넓습니다. CFE의 메서드 계열 62개 가운데 NOPE는 29개를 같은 이름으로, 9개를 다른 이름으로 갖고 있으며, 24개는 의도적으로 넣지 않았습니다. CFE에는 도메인 모델링 기반 클래스(`Entity`, `ValueObject` 등), `System.Text.Json` 컨버터(net8.0 에셋), 전역 `Result.Configuration`, 그리고 네 가지 결과 타입도 있습니다. NOPE에는 `Result<T, E>`만 있습니다. [마이그레이션 가이드](../migrating-from-csharpfunctionalextensions.md)에 각 계열과, 찾아 바꾸기로는 잡히지 않는 [동작 차이 15가지](../migrating-from-csharpfunctionalextensions.md#behaviour-differences)가 있습니다.

## 비동기 코드가 `Task`나 `ValueTask` 위에 있을 때

CFE의 비동기 API는 모든 .NET 런타임에 있는 `Task`와 `ValueTask`에서 다른 패키지 없이 동작합니다. NOPE의 비동기 API에는 UniTask나 Unity 6의 `Awaitable`이 필요합니다([비동기 코드](../migrating-from-csharpfunctionalextensions.md#asynchronous-code)). CoreCLR에서 두 라이브러리는 비슷합니다:

- 모든 단계가 즉시 완료될 때 페이지는 `Task` 위의 CFE에 대한 비율을 보류하며, .NET 8.0.34(AMD EPYC 9V74)의 원시 숫자에서는 `Task` 위의 CFE가 앞섭니다: 공유 프로세스에서 UniTask 위의 NOPE는 캡처하는 람다로 그 시간의 1.37×, `static` 람다로 1.44×가 걸립니다([.NET 8.0.34 행](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)). .NET 8.0.34와 .NET 9.0.23(Intel Xeon 6975P-C; [.NET 9.0.23 행](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1))에서 이 시나리오의 여덟 행 모두, NOPE의 연산자는 UniTask의 바닥값 위에 CFE의 연산자가 `Task`의 바닥값 위에 더하는 것보다 9.61~51.8 ns를 더 더합니다([분해](../../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors)).
- 그 시나리오에서 `ValueTask` 위의 CFE는 `static` 람다로 NOPE처럼 0 B를, 캡처하는 람다로 NOPE처럼 구매 한 건당 160 B를 할당합니다(.NET 8.0.34와 .NET 9.0.23). 시간은 더 짧지 않습니다: UniTask 위의 NOPE는 캡처하는 람다와 `static` 람다로 .NET 8.0.34(AMD EPYC 9V74)에서 그 시간의 0.83×와 0.82×, .NET 9.0.23(Intel Xeon 6975P-C)에서 0.69×와 0.63×이며, 네 비율 모두 격리 실행에서 재현되었습니다([.NET 8.0.34 행](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once), [.NET 9.0.23 행](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)).
- CoreCLR에서 NOPE가 더 빠른 경우([비동기 파이프라인](performance.md#비동기-파이프라인)의 모든 단계가 일시 중단되는 경우)에도 우위의 대부분은 UniTask의 더 낮은 바닥값입니다.
## `Awaitable`을 쓸 때

모든 단계가 즉시 완료되면 NOPE의 `Awaitable` 백엔드는 `Task` 위의 CFE보다 CPU 비용이 큽니다. Unity 6000.0.85f2 Mono 플레이어(Linux x64, AMD EPYC 7763)에서 `static` 람다로 CFE 시간의 1.99×(3,461 대 1,739 ns), 캡처하는 람다로 1.80×가 걸리며, 그곳에서 손으로 작성한 `async Awaitable` 메서드는 1,581 ns, 손으로 작성한 `async Task` 메서드는 703 ns입니다([Mono 행](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3)). 모든 단계가 일시 중단되면 CFE 시간의 0.75×와 0.78×입니다(`static` 람다로 5,248 대 6,958 ns이며, 손으로 작성한 `async Awaitable` 메서드는 2,705 ns, `async Task` 메서드는 3,383 ns; [Mono 행](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3)). Unity 6000.0.85f2 IL2CPP 플레이어(Linux x64, AMD EPYC 9V45)에서 모든 단계가 즉시 완료되면 `Task` 위의 CFE의 4,334 ns에 대해 12,894 ns가 걸렸고, 손으로 작성한 메서드는 6,172 ns(`Awaitable`)와 1,572 ns(`Task`)였습니다. 이 비율은 재현되지 않았습니다: 두 번째 실행에서 두 프로세스의 손으로 작성한 메서드(twin)가 서로 일치하지 않아 보류되었습니다([IL2CPP 행](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)). `static` 람다로는 두 플레이어 모두에서 0 B를 할당합니다. 속도가 필요하면 NOPE의 UniTask 백엔드를 쓰세요.

## 메인 스레드로 돌아오는 동작에 기대고 있을 때

`Result.Configuration.DefaultConfigureAwait = true`에서, `TaskCompletionSource`가 스레드 풀 스레드에서 완료된 뒤 `Task` 위의 CFE는 20번 중 20번 메인 스레드에서 재개했습니다. NOPE는 스레드를 옮기지 않으며 그런 설정도 없습니다: `UniTaskCompletionSource`가 풀 스레드에서 완료된 뒤, UniTask 위의 NOPE는 손으로 작성한 UniTask 코드처럼 20번 중 20번 메인 스레드 밖에서 이어졌습니다. .NET 8.0.34에서 모의 메인 스레드로, 그리고 두 Unity 6000.0.85f2 플레이어(Linux x64)의 메인 스레드에서 측정했습니다([스레드 친화성](../../../../docs/benchmarks/head-to-head.md#thread-affinity)). NOPE에서는 다음 단계에 필요한 곳에서 직접 메인 스레드로 돌아오세요. 예: `await UniTask.SwitchToMainThread()`.

## 람다가 캡처할 때

그러면 두 라이브러리가 같은 클로저를 할당합니다: 모든 구매가 성공하는 경우 .NET 8.0.34와 .NET 9.0.23에서 구매 한 건당 각각 152.094 B, 두 Unity 6000.0.85f2 플레이어(Linux x64)에서 각각 325 B입니다. 그 시나리오에서 Mono 플레이어(AMD EPYC 7763; [Mono 행](../../../../docs/benchmarks/head-to-head.md#penumok-purchase-enum-error-every-purchase-succeeds-3))의 NOPE 우위는 CFE 시간의 0.83×로 줄고, CoreCLR의 여러 행은 편차를 넘는 차이가 없습니다. 동기 코드에서는 `static` 람다나 [상태 전달 오버로드](result.md#6-컨텍스트가-필요한-파이프라인)가 클로저를 없앱니다. 1.7.0의 상태 전달 오버로드는 동기 전용입니다. 1.8.0부터는 `Result`의 `Map`, `Bind`, `Tap`, `Ensure`, `Match`가 비동기 단계에서도 state를 받습니다.

## *High*로 스트리핑할 때

Managed Stripping Level High에서 CFE는 Unity 6000.0.85f2 IL2CPP 플레이어(Linux x64)에 섹션 409,496 B를, NOPE는 542,088 B를 더합니다. Minimal에서는 NOPE가 훨씬 적게 더합니다: 3,268,008 B 대 8,167,380 B([코드 크기](performance.md#코드-크기)).

## `using` 하나를 원할 때

NOPE의 핵심 API는 `NOPE.Runtime.Core.Result`, `NOPE.Runtime.Core.Maybe`, (`Unit`용) `NOPE.Runtime.Core` 세 네임스페이스에 있고, Unity 어댑터와 생존 확인 헬퍼 `WhereAlive`, `TryGetAlive`는 선택 네임스페이스 `NOPE.Runtime.UnityKit`에 있습니다. 파일마다 쓰는 네임스페이스를 각각 가져와야 합니다. CFE는 API 거의 전부를 `CSharpFunctionalExtensions`에 둡니다([네임스페이스](../migrating-from-csharpfunctionalextensions.md#namespaces-and-types)).

둘 사이를 옮겨 간다면 [마이그레이션 가이드](../migrating-from-csharpfunctionalextensions.md)가 각 계열을 대응시키고, 패키지의 *CSharpFunctionalExtensions interop* 샘플이 경계에서 결과를 변환합니다.
