# Maybe\<T\> 사용법

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../maybe.md) · **한국어** · [日本語](../ja/maybe.md) · [中文](../zh-CN/maybe.md)</sub>

`Maybe<T>`는 옵셔널 값을 나타냅니다(박싱 없이 `Nullable<T>`와 같지만 null 검사가 없습니다).

```csharp
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => 값 없음
```

## 1) Maybe 생성하기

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

## 2) 주요 Maybe 메서드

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

## 3) 컬렉션 헬퍼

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

  `TryFind`는 `Dictionary<TKey, TValue>`, `IDictionary<TKey, TValue>`, `IReadOnlyDictionary<TKey, TValue>`를 받습니다. `Dictionary`는 인터페이스를 거치지 않고 바로 조회합니다. `SortedDictionary`, `ConcurrentDictionary`, `ReadOnlyDictionary`, `SortedList`, 그리고 두 인터페이스를 모두 구현한 직접 만든 타입은 이전처럼 `IDictionary` 오버로드를 씁니다. 값이 `null`인 키는 `None`을 돌려줍니다. **프로젝트에 딕셔너리용 `TryFind` 확장 메서드가 직접 있거나 CSharpFunctionalExtensions의 것을 쓴다면 #103의 CHANGELOG 항목을 읽으세요.** NOPE의 네임스페이스와 같은 수준에서 가져온 `Dictionary`용은 이제 모호한 호출(CS0121)이 되고, `IReadOnlyDictionary`용은 `using NOPE.Runtime.Core.Maybe;`가 그 확장 메서드보다 안쪽 범위에 있을 때만 더 이상 호출되지 않습니다. 즉 직접 만든 확장 메서드는 파일 맨 위에서 가져오고 NOPE의 `using`은 `namespace` 블록 안(또는 파일 범위 `namespace` 뒤)에 있는 경우입니다. 두 `using`이 같은 수준에 있으면(둘 다 `namespace` 블록 안에 있는 경우 포함) 직접 만든 것이 계속 호출됩니다. CSharpFunctionalExtensions의 `TryFind`는 자기 `Maybe`를 돌려주므로, NOPE의 것으로 바뀐 호출은 NOPE의 `Maybe<TValue>`를 돌려주고, `null` 딕셔너리에는 `NullReferenceException` 대신 `ArgumentNullException`을 던집니다.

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

  배열, `List<T>`, 그 밖의 `IList<T>` / `IReadOnlyList<T>`는 인덱스로 읽습니다. `TryFirst()`와 `TryLast()`는 할당하지 않고, `TryLast()`는 리스트 전체를 순회하지 않습니다. 조건자를 넘겨도 배열과 `List<T>`는 할당하지 않습니다. 첫(또는 마지막) 요소가 `null`이면 빈 시퀀스와 똑같이 `None`을 돌려줍니다.

- `Choose(...)`로 `Maybe<T>` 시퀀스에서 None을 필터링합니다.
  ```csharp
  List<Maybe<int>> list = new() { Maybe<int>.From(1), Maybe<int>.None, Maybe<int>.From(3) };
  List<int> chosen = list.Choose().ToList();
  
  Assert.AreEqual(2, chosen.Count);
  Assert.AreEqual(1, chosen[0]);
  Assert.AreEqual(3, chosen[1]);
  ```

## 4) LINQ 통합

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

## 5) Unity 오브젝트 생존 확인 (파괴된 오브젝트)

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
- **메인 스레드:** `UnityEngine.Object`를 다룰 때는 (다른 모든 `UnityEngine.Object` 접근처럼) `FromAlive`, `WhereAlive`, `TryGetAlive`를 Unity 메인 스레드에서 호출하세요. Unity 에디터(6000.0과 6000.3에서 확인)에서는 `GameObject`나 `Transform`처럼 스크립트가 아닌 파괴된 오브젝트에 대해 Unity의 `== null` 검사가 메인 스레드 밖에서 `InvalidOperationException`을 던집니다. 비동기 `WhereAlive()`는 스레드 전환을 **추가하지 않습니다**: `await` 다음 코드가 재개되는 곳에서 생존 여부를 확인합니다. UniTask에서는 수신자를 완료한 스레드입니다. `Awaitable`에서는 Unity가 수신자에 따라 정합니다: `AwaitableCompletionSource`는 그것을 완료한 스레드에서 재개하고, `async Awaitable` 메서드는 그 메서드를 시작한 종류의 스레드에서 재개합니다. 즉 메인 스레드에서 시작했다면 어느 스레드에서 끝났든 메인 스레드에서 재개합니다. 수신자가 백그라운드 스레드에서 재개될 수 있다면 `WhereAlive()`를 호출하기 전에 메인 스레드로 돌아오세요.
- 생존 여부는 캐시 없이 호출할 때마다 확인하므로, `Object.Destroy(obj)`한 오브젝트는 현재 프레임 동안 살아 있고 다음 프레임에 `None`이 됩니다(`Object.DestroyImmediate(obj)`는 즉시 `None`이 됩니다).
- 사용자의 `Equals(null)` 재정의를 호출하지 않고 `T : UnityEngine.Object`, 인터페이스, `object`에서 동작합니다.
- `Maybe<T>.From`과 `Maybe<T>`의 동등성(`==`, `Equals`, `GetHashCode`)은 바뀌지 않습니다. `FromAlive`나 `WhereAlive`가 반환한 `Maybe<T>`에서는 동등성과 해시가 생존 여부를 따릅니다(`maybe.WhereAlive() == Maybe<T>.None`).
- Unity 밖(`!UNITY_5_3_OR_NEWER`)에서는 null이 아닌 값을 모두 살아 있는 것으로 취급하며, 코어는 엔진에 의존하지 않습니다. NOPE의 런타임 소스를 `"noEngineReferences": true`인 사용자 Unity `.asmdef` 안에 넣는다면 `Maybe.Alive.cs`, `MaybeAliveExtensions.cs`, `SerializableMaybe.cs`, 그리고 Unity 어댑터 `Runtime/Core/Unity/NopeJson.cs`와 `NopeWebRequest*.cs`도 빼세요(또는 `com.unity.modules.unitywebrequest`와 `com.unity.modules.jsonserialize`의 `versionDefines`를 지우세요). 어댑터는 그 모듈이 있으면 언제나 `UnityEngine`을 사용하기 때문입니다.

## 6) 인스펙터 필드: `SerializableMaybe<T>`

Unity는 `Maybe<T>`를 직렬화하지 않습니다. 오버라이드나 대상처럼 인스펙터에서 정하는 선택적 필드에는 `SerializableMaybe<T>`(**`NOPE.Runtime.UnityKit`**)를 쓰고, 코드에서 읽는 곳에서 `ToMaybe()`를 호출하세요:

```csharp
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using UnityEngine;

public sealed class Turret : MonoBehaviour
{
    [SerializeField] private SerializableMaybe<float> _rangeOverride; // 토글 꺼짐: 기본 사거리
    [SerializeField] private SerializableMaybe<Transform> _target;    // 토글 켜짐, 할당 없음: None
    [SerializeField] private List<SerializableMaybe<int>> _ammoPerWave;

    private float Range => _rangeOverride.ToMaybe().GetValueOrDefault(10f);

    private void Update()
    {
        if (_target.ToMaybe().TryGetValue(out var target))
            transform.LookAt(target);
    }
}
```

- 인스펙터에는 토글과 값이 보이고, 토글이 꺼져 있는 동안 값은 비활성화됩니다. 드로어는 패키지의 Editor 어셈블리에 있으며(UI Toolkit과 IMGUI 인스펙터), 플레이어에는 들어가지 않습니다.
- `ToMaybe()`는 토글이 꺼져 있으면 `None`이고, 켜져 있으면 `Maybe<T>.FromAlive(value)`입니다. 따라서 `null` 값과, 할당되지 않았거나 없어졌거나(missing) 파괴된 `UnityEngine.Object`는 `None`입니다. 할당은 없습니다. Unity 오브젝트라면 `FromAlive`처럼 메인 스레드에서 호출하세요.
- Unity는 이 필드를 씬, 프리팹, ScriptableObject에 단독으로 또는 `List<T>` 안에 저장합니다. `T`는 Unity가 직렬화하는 타입이면 됩니다: `int`, `string`, 열거형, `UnityEngine.Object` 참조, `[Serializable]` 구조체와 클래스.
- 토글이 꺼져 있어도 Unity는 값을 보관하므로, 토글을 다시 켜면 값이 돌아옵니다. Unity가 값 필드에 `string`은 `""`로, `[Serializable]` 클래스는 기본 인스턴스로 채우더라도 토글(`_hasValue`)이 유무를 결정하므로 `None`은 직렬화 왕복 후에도 `None`으로 유지됩니다. 인스펙터에서 토글을 켜면 `ToMaybe()`가 그 값을 돌려줍니다.
- 코드에서는 `new SerializableMaybe<int>(5)`를 쓰고, `new SerializableMaybe<T>(null)`은 `Maybe<T>.From(null)`처럼 `None`(토글 꺼짐)을 만듭니다. `SerializableMaybe<int>.None`은 `default`와 같습니다. `SerializableMaybe<T>`는 값 동등성을 재정의하지 않으므로 `ToMaybe()`로 비교하세요.
