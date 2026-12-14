# Result\<T,E\> 사용법

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../result.md) · **한국어** · [日本語](../ja/result.md) · [中文](../zh-CN/result.md)</sub>

## 1) Result 생성하기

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

## 2) Combine / CombineValues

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

3. **결과 리스트**
    - `Result.Combine(list)`와 `Result.CombineValues(list)`는 `List<Result<T, E>>`나 다른 `IReadOnlyList<Result<T, E>>`를 `ToArray()` 없이 받습니다. `CombineValues`는 값을 배열로 돌려줍니다. 배열을 넘기면 이전처럼 `params` 오버로드가 호출됩니다.

   ```csharp
    var results = new List<Result<int, string>> { r1, r2 };
    var values = Result.CombineValues(results); // Success(new[] { 2, 3 })
    var combined = Result.Combine(results);     // Success(Unit.Value)
   ```

## 3) SuccessIf, FailureIf, Of

- **`SuccessIf(condition, successValue, error)`**  
  → "조건이 참이면 → 성공, 그렇지 않으면 → 실패."
- **`FailureIf(condition, successValue, error)`**  
  → "조건이 참이면 → 실패, 그렇지 않으면 → 성공."
- **`Of(func, errorConverter)`**  
  → try/catch 블록을 래핑하여 예외가 없으면 성공을 반환하고, 그렇지 않으면 fail(error)를 반환합니다.
- **`Of(func, errorConverter, CatchPolicy.PropagateCancellation)`**  
  → 위와 같지만, `OperationCanceledException`은 실패가 되지 않고 호출 밖으로 나갑니다. `MapSafe`, `BindSafe`, `TapSafe`도 이 정책을 받습니다: [취소: 실패인가 취소인가](async.md#취소-실패인가-취소인가).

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

## 4) Bind, Map, MapError, Tap, Ensure, Match, Finally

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

## 5) 출력과 분해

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

## 6) 컨텍스트가 필요한 파이프라인

지역 변수나 매개변수를 읽는 람다는 그 값을 캡처합니다. 그러면 C#은 파이프라인을 만드는 메서드가 **호출될 때마다** 클로저 객체와 새 델리게이트를 할당합니다. 아래와 같은 구매 파이프라인에서는 그것이 호출당 Unity 6000.0.85f2 IL2CPP·Mono 플레이어와 Unity 7000.0.0a23(알파) IL2CPP 플레이어에서 485~487 B, Unity 7000.0.0a23(알파) CoreCLR 플레이어에서 32 B입니다(macOS arm64; 아래 표). CSharpFunctionalExtensions도 같은 방식으로 캡처합니다([캡처하는 람다](performance.md#동기-파이프라인)).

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
| `Result<T, E>` | `Map`¹, `Bind`¹, `Tap`¹, `Ensure(state, predicate, error)`¹, `Match`¹, `MapError`, `OrElse`², `Finally`, `TapError`², `Check`², `EnsureWith` |
| `Maybe<T>` | `Map`², `Bind`², `Tap`², `Where`, `Match(state, onValue, onNone)`², `ToResultWith(state, errorFactory)` |

¹ 1.8.0부터 비동기 파이프라인에서도 쓸 수 있습니다: 태스크를 반환하는 콜백과 함께, 그리고 `UniTask<Result<…>>`나 `Awaitable<Result<…>>` 위에서(아래 참고).

² 태스크를 반환하는 콜백과 함께도 쓸 수 있습니다: 일반 수신자에서, 그리고 `UniTask<…>`나 `Awaitable<…>` 위에서(1.8.0 이후, #238; 아래 참고).

각 메서드는 state를 캡처한 state 없는 메서드와 똑같이 동작합니다. 콜백은 같은 경로에서 같은 횟수만큼 실행되고, 예외는 그대로 전달됩니다. `ToResultWith`는 `None`일 때만 팩토리를 실행합니다.

**클로저 없는 `CancellationToken` (1.8.0).** 토큰을 받는 비동기 단계는 다른 컨텍스트처럼 토큰을 캡처합니다. 대신 토큰을 state로 넘기세요:

```csharp
// ct와 shop을 캡처: 호출마다 클로저 객체와 델리게이트.
UniTask<Result<int, GameError>> BuyAsync(Shop shop, int id, CancellationToken ct) =>
    LoadItemAsync(id, ct)
        .Ensure(item => item.Price <= shop.Budget, GameError.InsufficientGold)
        .Bind(item => shop.ReserveAsync(item, ct))
        .Map(receipt => receipt.Paid);

// state로 같은 일을: 아무것도 캡처하지 않습니다.
UniTask<Result<int, GameError>> BuyAsync(Shop shop, int id, CancellationToken ct) =>
    LoadItemAsync(id, ct)
        .Ensure(shop, static (item, s) => item.Price <= s.Budget, GameError.InsufficientGold)
        .Bind((shop, ct), static (item, s) => s.shop.ReserveAsync(item, s.ct))
        .Map(static receipt => receipt.Paid);
```

일반 `Result`에서는 같은 오버로드가 태스크를 반환하는 콜백을 받습니다: `result.Bind(ct, static (x, ct) => SaveAsync(x, ct))`. UniTask와 `Awaitable` 모두에 있고, 각각 state 없는 같은 형태의 비동기 오버로드와 똑같이 동작합니다. 완료된 태스크라면 파이프라인은 아무것도 할당하지 않습니다([할당 기준선](../../../../docs/testing/allocation-baseline.md), 회귀 스위트의 시나리오 A5).

**토큰이 필요한 대체 경로와 오류 보고(1.8.0 이후, #238).** `Result`의 `OrElse`, `TapError`, `Check`와 `Maybe`의 `Map`, `Bind`, `Tap`, `Match`는 태스크를 반환하는 콜백과 함께 state를 받습니다. 일반 수신자에서도, `UniTask<…>`나 `Awaitable<…>` 위에서도 됩니다:

```csharp
UniTask<Result<Profile, GameError>> LoadProfileAsync(Api api, int id, CancellationToken ct) =>
    api.FetchAsync(id, ct)
        .TapError((api, ct), static (error, s) => s.api.ReportAsync(error, s.ct))
        .OrElse((api, id, ct), static s => s.api.LoadCachedAsync(s.id, s.ct));
```

태스크 수신자에서 이 일곱 메서드는 태스크를 반환하는 콜백과 함께일 때만 state를 받습니다. 태스크 수신자에서 state와 동기 콜백을 받는 형태는 #238에서 계획되어 있습니다.

상태 전달 오버로드가 아무것도 할당하지 않는다는 것은 [할당 스위트](../../../../docs/testing/allocation-baseline.md#synchronous-api)가 참조 타입 state와 `ValueTuple` state 모두에 대해 확인합니다: .NET 8과 .NET 9에서 0 B이고, #211 병합 커밋의 [CI 실행 48898215491](https://github.com/kwan3854/Unity-NOPE/actions/runs/48898215491)에 있는 Unity 테스트 잡(Unity 2022.3.62f2, 6000.0.85f2, 6000.6.12f1의 Mono; 6000.0.85f2의 IL2CPP Linux 플레이어)에서 할당이 없었습니다.

속도는 포지셔닝 하네스로 워크스테이션 한 대의 플레이어 네 개에서 측정했습니다: CI가 아니라 macOS arm64(Apple M4 Max)의 로컬 실행이며, 2026-12-11에 PR #211의 헤드인 4bde728의 NOPE로 측정했습니다. 파이프라인은 70 %가 성공하는 구매 파이프라인이고, 각 시간은 하네스의 전체 목록을 한 번 실행했을 때의 가장 작은 값입니다([보고서](../../../../docs/design/experiments/positioning/results/issue81-players/README.md#results)). [벤치마크 페이지](performance.md)는 아직 이 오버로드를 측정하지 않습니다.

| 플레이어 | 캡처하는 람다 | `static` 람다, 클래스 state | `static` 람다, 튜플 state | `static` 람다, 컨텍스트 없음 |
|---|---:|---:|---:|---:|
| Unity 6000.0.85f2 IL2CPP (Release, Minimal) | 79.2 ns, 486–487 B | 19.8 ns, 0 B | 19.4 ns, 0 B | 19.7 ns |
| Unity 6000.0.85f2 Mono (스트리핑 Disabled) | 317.3 ns, 485–486 B | 53.7 ns, 0 B | 60.5 ns, 0 B | 53.1 ns |
| Unity 7000.0.0a23 CoreCLR (알파, Minimal) | 11.7 ns, 32 B | 9.7 ns, 0 B | 9.8 ns, 0 B | 11.0 ns |
| Unity 7000.0.0a23 IL2CPP (알파, Release, Minimal) | 73.0 ns, 486–487 B | 16.9 ns, 0 B | 18.7 ns, 0 B | 18.8 ns |

IL2CPP에서 클로저의 비용은 플레이어가 그 밖에 무엇을 실행하는지에 따라 달라집니다: 이 파이프라인만 실행한 아홉 라운드에서 캡처하는 행은 Unity 6000.0.85f2 IL2CPP 플레이어에서 217.8 ns, Unity 7000.0.0a23(알파) IL2CPP 플레이어에서 141.7 ns였습니다.

참고:

- **비동기 형태.** 1.8.0부터 `Result`의 `Map`, `Bind`, `Tap`, `Ensure`, `Match`는 비동기 형태에서도 state를 받습니다: 태스크를 반환하는 콜백을 받는 `Result`, 그리고 동기 콜백이나 태스크를 반환하는 콜백을 받는 태스크 수신자입니다(#105, #212). `Match`에는 동기 콜백과 비동기 콜백을 섞는 state 오버로드가 없습니다. 1.8.0 이후에는 `Result`의 `OrElse`, `TapError`, `Check`와 `Maybe`의 `Map`, `Bind`, `Tap`, `Match`도 태스크를 반환하는 콜백과 함께 state를 받습니다. 일반 수신자와 태스크 수신자 모두에서 됩니다(#238). 다만 태스크 수신자에서는 아직 state와 동기 콜백을 함께 받지 않습니다. 나머지는 일반 수신자에서 동기 콜백만 받으며, 비동기 형태는 #238에서 계획되어 있습니다. 그중 세 개에서는 태스크를 반환하는 콜백이 `async`가 있든 없든 state와 함께 컴파일되지 않습니다: `Result`의 `MapError`, `Finally`와 `Maybe`의 `ToResultWith`는 오류 CS0619 "Reserved for #105"입니다. 이렇게 해 두면 나중에 비동기 오버로드가 추가되어도 지금 컴파일되는 어떤 호출도 조용히 다르게 동작하지 않습니다. 이 메서드들에서는 캡처하는 람다와 비동기 오버로드를 그대로 쓰거나, 먼저 `await`한 뒤 동기로 이어가세요. 예약되지 않은 형태가 하나 있습니다: 결과 없는 태스크를 반환하는 콜백을 받은 `Finally(state, …)`는 state 없는 `Finally`처럼 그 태스크를 반환합니다.
- **1.8.0에서 CS0121이 된 호출.** `Ensure`에(`Bind`는 타입 인수를 명시한 경우만) state와 함께 넘긴 타입 없는 `null`, `default`, 예외만 던지는 람다는 이제 동기 오버로드와 비동기 오버로드에 똑같이 맞습니다. state 없는 형태는 이미 그렇습니다. 타입이 있는 델리게이트를 넘기세요. 동기 오버로드와 비동기 오버로드가 있는 메서드 그룹(`Ensure(context, Check, error)`)도 마찬가지입니다: 캐스트로 원하는 쪽을 지정하세요. 두 백엔드를 모두 정의하면 일반 `Result`에 state와 함께 넘긴 `async` 람다는 UniTask와 `Awaitable`에 똑같이 맞습니다(CS0121). 태스크 수신자에서는 수신자가 백엔드를 정합니다. 1.8.0 이후에는 state를 받는 `OrElse`, 그리고 state와 명시한 타입 인수를 받는 `Check`와 `Maybe`의 `Bind`에서도 같은 형태가 CS0121입니다. 이들에 비동기 오버로드가 생겼기 때문입니다(#238). `result.OrElse(state, null)`은 1.8.0에서는 컴파일되었습니다.
- **새 형태의 직접 만든 헬퍼.** 비동기 state 오버로드는 1.7.0이 예약하지 않은 형태를 백엔드마다 열두 개 추가합니다: `Result`에서 태스크를 반환하는 콜백을 받는 `Bind`와 `Ensure`, 그리고 `UniTask<Result<…>>`나 `Awaitable<Result<…>>` 위의 다섯 메서드 전부입니다. 1.8.0 이후에는 열 개가 더 있습니다(#238): 일반 수신자에서 태스크를 반환하는 콜백을 받는 `OrElse`, `Check`, `Maybe`의 `Bind`, 그리고 태스크 수신자 위의 각주 ²의 일곱 메서드입니다. 프로젝트에 그중 한 형태의 확장 메서드가 이미 있을 수 있습니다. 예: `Bind(this Result<T, E> result, CancellationToken token, Func<T, CancellationToken, UniTask<Result<TNew, E>>> binder)`. C#은 확장 메서드를 호출이 있는 `namespace` 블록부터 바깥쪽으로, 파일까지 한 단계씩 찾습니다. 각 단계에서는 먼저 그 네임스페이스에 선언된 타입을, 그다음 그 단계의 `using`을 봅니다. 호출에 맞는 메서드가 있는 첫 단계가 이기고, 그보다 바깥은 찾지 않습니다. 그래서 `using NOPE.Runtime.Core.Result;`가 `namespace` 블록 안에 있고 헬퍼의 `using`이 파일 맨 위에 있으면, 호출은 오류도 경고도 없이 NOPE의 오버로드에 바인딩되고, 헬퍼가 추가로 하던 일은 더 이상 실행되지 않습니다. 헬퍼를 유지하려면 그 `using`을 NOPE의 `using`과 같은 `namespace` 블록으로 옮기거나, 정적 메서드로 호출하세요: `MyExtensions.Bind(result, ct, …)`. 같은 블록에서는 NOPE보다 구체적인 매개변수를 가진 헬퍼(NOPE의 `TState` 자리에 `CancellationToken`)가 호출되고, NOPE와 같은 매개변수를 가진 헬퍼는 호출을 모호하게 만듭니다(CS0121). 호출이 있는 네임스페이스나 전역 네임스페이스에 선언한 헬퍼는 호출을 그대로 유지합니다.
- **IL2CPP 코드 크기.** 참조 타입 state는 메서드마다 컴파일된 본문 하나를 공유합니다. 값 타입 state는 튜플을 포함해 사용하는 메서드마다 자기 사본을 가질 수 있습니다. 위의 구매 파이프라인에서는 클래스 버전이 있는 빌드에 튜플 버전을 더해도 섹션이 312 B만 늘었습니다(Unity 6000.0.85f2 IL2CPP, Managed Stripping Level Minimal, macOS arm64; [포지셔닝, 4.6](../../../../docs/design/positioning.md#46-code-size-and-stripping)).
- state는 콜백보다 앞, 첫 번째 인자입니다 (R3의 `Select(state, …)`와 같은 순서). `TState`는 마지막 타입 매개변수이므로, 타입 인자를 명시해도 state 없는 메서드의 순서가 유지됩니다.
