# 분석기

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../analyzers.md) · **한국어** · [日本語](../ja/analyzers.md) · [中文](../zh-CN/analyzers.md)</sub>

패키지에는 Roslyn 분석기 여덟 개가 들어 있습니다(`Runtime/Analyzers/NOPE.Analyzers.dll`). 따로 설치할 것은 없습니다. Unity가 `NOPE.Runtime`을 참조하는 어셈블리에서 분석기를 실행하며, Unity 2022.3, 6000.0, 6000.6, Unity 7 알파에서 로드됩니다. `NOPE.Runtime`은 자동으로 참조되므로, `Assembly-CSharp`와 `.asmdef`가 `NOPE.Runtime`을 참조하는 모든 어셈블리가 대상입니다. `NOPE.Runtime`을 참조하지 않는 어셈블리에서는 아무것도 보고하지 않고, DLL은 플레이어 빌드에 포함되지 않습니다. `NOPE003`, `NOPE004`, `NOPE005`에는 IDE용 코드 수정이 딸려 있습니다. 문서 끝의 **코드 수정**을 보세요.

| 규칙 | 기본값 | 보고하는 것 |
|---|---|---|
| `NOPE001` | Warning | 문장이 `Result<T, E>`를 버려서 실패가 사라지는 경우. 결과가 `Task`, `ValueTask`, `UniTask`, `Awaitable` 안에 있어도, `await` 여부와 관계없이 보고합니다. |
| `NOPE002` | 꺼짐 | `await`가 있는 `try` 블록 뒤에 `catch (Exception)`, `catch (SystemException)` 또는 타입 없는 `catch`가 오는 경우. 작업을 취소하면 `OperationCanceledException`이 발생하는데, 이 catch가 그것을 일반 실패처럼 처리합니다. |
| `NOPE003` | 꺼짐 | `Value`나 `Error`를 읽는 곳에서 예외가 날 수 있는 경우. 호출이나 `await`에서 받은 `Result<T, E>` 또는 `Maybe<T>`의 `Value`를 확인 없는 경로로 읽는 경우, 또는 상태가 틀린 쪽으로 정해진 곳에서 읽는 경우(`if (r.IsFailure)` 안의 `Value`). |
| `NOPE004` | 꺼짐 | NOPE 연산자에 넘긴 람다가 지역 변수, 매개변수 또는 `this`를 캡처하고, 그 연산자에 람다로 state를 넘기는 오버로드가 있는 경우. 캡처하는 형태는 호출할 때마다 클로저와 델리게이트를 할당합니다. [state를 받는 오버로드](result.md#6-컨텍스트가-필요한-파이프라인)를 쓰면 람다는 아무것도 캡처하지 않습니다. |
| `NOPE005` | 꺼짐 | `x`가 `UnityEngine.Object`(`GameObject`, 컴포넌트, 에셋)일 때의 `Maybe<T>.From(x)`, 또는 `x`를 `Maybe<T>`로 바꾸는 변환. 파괴된 오브젝트는 C#에서 `null`이 아니므로 `Maybe`가 그것을 값으로 가집니다. [`Maybe<T>.FromAlive`](maybe.md#5-unity-오브젝트-생존-확인-파괴된-오브젝트)는 그것을 `None`으로 만듭니다. 에디터에서 없는 컴포넌트의 `GetComponent<T>()`도 마찬가지입니다. C#에서 `null`이 아닌 대체 오브젝트를 반환하므로, 그것의 `From`은 플레이 모드에서는 값을 가지고 플레이어에서는 값이 없습니다. |
| `NOPE006` | 꺼짐 | NOPE 메서드가 동기 콜백으로 받는 `async` 람다. `Action`으로 받으면 `async void`로 실행됩니다. 람다가 끝나기 전에 체인이 계속되고, 람다 안의 예외는 동기화 컨텍스트로 갑니다. `Func`로 받으면 그 태스크가 반환값 안에 들어가고(`Map`이 `Result<Task<X>, E>`를 반환) 아무도 await하지 않습니다. 맞는 비동기 오버로드가 없을 때 생깁니다. 예를 들어 `NOPE_UNITASK`도 `NOPE_AWAITABLE`도 없는 프로젝트입니다. |
| `NOPE007` | 꺼짐 | `default(Result<T, E>)` 또는 `new Result<T, E>()`. 이 값은 오류가 `default(E)`(참조 타입이면 `null`)인 실패이며, 어떤 코드도 이 결과를 고르지 않았습니다. |
| `NOPE008` | 꺼짐 | `Success(null)`, `Failure(null)`, 또는 `Result<T, E>`로 변환되는 상수 `null`. 런타임은 이 인자를 검사하지 않으므로, `Value`나 `Error`를 읽는 코드가 `null`을 받습니다. |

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

var level = await LoadLevelAsync(id);
Show(level.Value);                  // NOPE003: 로드가 실패하면 여기서 예외가 남
Show(Load(id).Value);               // NOPE003
if (level.IsFailure) Log(level.Value);      // NOPE003: 여기서는 실패

if (level.IsFailure) return;
Show(level.Value);                  // 괜찮음: 모든 경로가 확인함
Show(found.HasValue ? found.Value : fallback);       // 괜찮음
if (Find(id).TryGetValue(out var item)) Show(item);  // 괜찮음: 읽기 자체가 없음

Show(Load(id).Map(x => x + bonus));                  // NOPE004: 'bonus'를 캡처함
Show(Load(id).Ensure(x => x <= player.Level, err));  // NOPE004: 'player'를 캡처함
Show(Load(id).Map(bonus, static (x, b) => x + b));   // 괜찮음: state를 넘김
Show(Load(id).Map(x => x + 1));                      // 괜찮음: 아무것도 캡처하지 않음

Show(Maybe<Texture2D>.From(icon));                   // NOPE005: 파괴된 icon도 값이 됨
Maybe<Transform> anchor = transform;                 // NOPE005: 변환도 마찬가지
Show(Maybe<Texture2D>.FromAlive(icon));              // 괜찮음: 파괴된 icon은 None

// NOPE_UNITASK도 NOPE_AWAITABLE도 없는 프로젝트에서:
Save(data).Tap(async x => await UploadAsync(x));     // NOPE006: async void, 체인이 기다리지 않음
Load(id).Map(async x => await ScoreAsync(x));        // NOPE006: 아무도 await하지 않는 Result<Task<int>, E>
Load(id).Tap(new Action<int>(async x => await UploadAsync(x)));   // 모든 빌드에서 NOPE006

// NOPE_UNITASK나 NOPE_AWAITABLE이 있으면 위의 두 줄은 람다를 await하는 NOPE의 비동기 오버로드로 갑니다: 괜찮음
await Load(id).Match(async x => await ShowAsync(x), async e => await LogAsync(e));   // 괜찮음: Match가 태스크를 돌려줌

return default(Result<Level, string>);       // NOPE007: 오류가 null인 실패
return new Result<Level, string>();          // NOPE007
Result<Level, string> level = default;       // 괜찮음: default 리터럴, 읽기 전에 대입됨

return Result<Level, string>.Failure(null);  // NOPE008: Error를 읽는 코드가 null을 받음
return null;                                 // NOPE008, Result<int, string>을 반환하는 메서드에서
return Result<int?, string>.Success(null);   // 괜찮음: 타입이 null을 의도했다고 말함
```

**일부러 보고하지 않는 것.**

- `NOPE001`: `_ = 호출`, 대입, `return`, 인자, 마지막 호출이 다른 값을 반환하는 체인(`Match`, `TryGetValue` 등). `mock.Verify(s => s.Save())`처럼 식 트리가 되는 람다: 그 자리에서는 아무것도 실행되지 않고, 식 트리 안에서는 `_ =`가 컴파일되지 않습니다. `Assert.Throws(() => Save())`처럼 NUnit이 테스트 대리자로 받는 람다.
- `NOPE002`: `when` 필터가 있는 catch. 앞에 호출자 자신의 취소를 받는 절이 있는 catch: 필터 없는 `catch (OperationCanceledException)`, `catch (SystemException)`, `catch (Exception)`, `catch`, 또는 그 취소에 대해 참인 필터가 달린 같은 절. 그런 필터는 `e is OperationCanceledException`, UniTask의 `e.IsOperationCanceledException()`, `token.IsCancellationRequested`(어느 토큰이든: `source.Token`, `GetToken()`), `e.CancellationToken == token` 또는 `e.CancellationToken.Equals(token)`(`CancellationToken.None`이나 `default`와의 비교는 제외: 어떤 소스도 그 토큰을 취소하지 않습니다), 이 중 하나를 포함한 `||`, 두 개를 묶은 `&&`이며, 자기 취소와 타임아웃을 구별하는 흔한 방법입니다. 다시 던지는 catch 블록(`throw;`, `throw e;`, `OperationCanceledException`을 던지는 경우, `ExceptionDispatchInfo.Capture(e).Throw()`, 블록 안의 `try`/`finally` 안에서 던지는 경우 포함), 취소를 확인하는 catch 블록(`OperationCanceledException`, `IsCancellationRequested`, `ThrowIfCancellationRequested`, UniTask의 `IsOperationCanceledException()`, `task.IsCanceled`, `TaskStatus.Canceled`, `UniTaskStatus.Canceled`, UniTask의 `status.IsCanceled()`). 자체 `await`가 없는 `try` 블록, 또는 await가 UniTask의 `SuppressCancellationThrow()`(취소를 값으로 돌려줌)뿐이거나 취소를 붙잡아 두는 안쪽 `try` 안에만 있는 `try` 블록. 안쪽 `try`는 그 안의 한 절이 취소를 받고, 그 절도, 앞선 절 가운데 취소를 받을 수 있는 절도 다시 던지거나 취소를 확인하지 않을 때 취소를 붙잡아 둡니다(앞선 `catch (IOException) { throw; }`는 세지 않습니다). `catch (IOException)`처럼 더 좁은 catch.
- `NOPE003`은 메서드가 호출이나 `await`에서 받아 지역 변수에 둔 값과, 바로 읽는 값(`Load(id).Value`)만 따라갑니다. 매개변수, 필드, 속성, 배열, `foreach`, 패턴, `out` 인자에서 온 값은 건드리지 않습니다. 호출자나 다른 메서드가 이미 확인했을 수 있기 때문입니다. 그 값의 다른 사용은 모두 확인으로 칩니다. 메서드에 넘기기, `IsSuccess`를 변수에 읽어 두기, 분해하기, `Match` 호출이 그렇습니다. 람다나 로컬 함수가 캡처한 지역 변수, `finally` 블록이 쓰는 지역 변수, `ref` 지역 변수가 가리키는 지역 변수는 따라가지 않습니다. 경로마다 상태가 다르면(한쪽은 성공, 다른 쪽은 실패) 보고하지 않습니다. `Success(...)`와 `Result`로 변환된 값은 성공으로, `Failure(...)`, `Result`로 변환된 오류, `Maybe<T>.None`은 실패로 압니다. `Maybe<T>.From`과 `Maybe`로 변환된 값은 따라가지 않습니다. `null`에서는 빈 `Maybe`가 만들어지지만, 호출자는 `null`이 아님을 알고 있을 수 있기 때문입니다. 식 트리가 되는 람다는 실행되지 않으므로 보지 않습니다. **테스트 코드는 분석하지 않습니다.** 테스트가 있는 클래스(NUnit의 `Test`, `TestCase`, `TestCaseSource`, `Theory`, `SetUp`, `TearDown`과 그 `OneTime` 형태, 또는 Unity의 `UnityTest`, `UnitySetUp`, `UnityTearDown`이 붙은 메서드가 있는 클래스), `TestFixture`나 `TestFixtureSource`가 붙은 클래스, 이들에서 파생되었거나 이들 안에 중첩된 클래스가 테스트 코드입니다. 그곳에서 `Assert.That(Load(id).Value, Is.EqualTo(level))`은 테스트가 기대하는 값을 쓰는 방법이고, 예외가 나는 읽기는 그 테스트를 실패시킵니다. NUnit이나 Unity Test Framework를 참조하는 것만으로는 테스트 코드가 되지 않습니다. Unity 6에서는 모든 어셈블리가 NUnit을, 모든 Editor 어셈블리가 `UnityEngine.TestRunner`를 참조하기 때문입니다. 그래서 테스트 특성이 없는 헬퍼는 테스트 어셈블리 안에서도 분석됩니다. 어셈블리 전체에서 규칙을 끄려면 그 `.asmdef` 옆의 ruleset이나 `.globalconfig`에서 설정하세요.
- `NOPE004`는 같은 연산자에 state를 받고, 같은 콜백의 마지막 매개변수로 그 state를 더한 오버로드가 NOPE에 있을 때만 람다를 보고합니다. `Map(x => ...)`에 대한 `Map(state, (x, s) => ...)`가 그런 예입니다. 아무것도 캡처하지 않는 람다, 이미 state를 넘기는 호출, 그런 오버로드가 없는 연산자(`UniTask<Maybe<T>>`에서 동기 셀렉터를 받는 `Map`, 값을 받지 않는 콜백의 `Tap` 등), 메서드 그룹이나 변수에 담아 둔 델리게이트는 보고하지 않습니다. state를 쓰면 코드의 동작이 바뀌는 곳도 보고하지 않습니다. 선언 뒤에 값이 바뀌는 캡처 변수(state는 복사본이라 람다가 그 변경을 보지 못하게 됩니다), `readonly`가 아닌 구조체의 캡처(같은 이유), `base`를 쓰거나 메서드 안의 `static`이 아닌 로컬 함수를 호출하는 람다입니다. `NOPE003`처럼 **테스트 코드는 분석하지 않습니다**.
- `NOPE005`는 쓰여 있는 그대로의 값의 타입을 봅니다. `object`나 인터페이스 타입의 값(`Maybe<ITarget>.From(target)`)은 `UnityEngine.Object`를 담고 있을 수 있지만 보고하지 않습니다. 파괴될 수 없는 `null`, `default`, `new`로 만든 오브젝트도 보고하지 않고, 결과 `Maybe`가 곧바로 `WhereAlive()`나 `TryGetAlive(...)`로 가는 `From`도 보고하지 않습니다. 이 둘은 스스로 Unity에 묻습니다. `NOPE003`처럼 **테스트 코드는 분석하지 않습니다**. 테스트는 `From`이 무엇을 하는지 보이려고 파괴된 오브젝트의 `Maybe`를 만듭니다.
- `NOPE006`: NOPE의 비동기 오버로드가 받은 람다. `NOPE_UNITASK`나 `NOPE_AWAITABLE`이 있으면 `Tap(async x => ...)`은 `Func<T, UniTask>` 또는 `Func<T, Awaitable>`을 받아 await합니다. 메서드가 태스크를 호출자에게 돌려주는 `Func`(`Match`, `Finally`). 콜백이 아니라 값인 람다(`Result<Func<Task>, E>.Success(async () => ...)`). 호출 전에 만든 델리게이트(`Action<int> a = async x => ...; result.Tap(a);`): 그 타입은 코드가 직접 고른 것입니다. 메서드 그룹, 그리고 `NOPE.Runtime` 밖 메서드의 호출(`List<T>.ForEach`, 직접 만든 확장 메서드).
- `NOPE007`: `default` 리터럴. 대입하는 분기들 앞의 `Result<T, E> r = default;`나 선택적 매개변수 `= default`. `null`인 `default(Result<T, E>?)`. 대입되지 않는 필드. `NOPE003`과 같이 **테스트 코드는 분석하지 않습니다**. 테스트는 동작을 고정하려고 일부러 기본값 `Result`를 만듭니다.
- `NOPE008`: `null`을 담도록 선언된 타입 인자: `int?`, 또는 nullable 컨텍스트의 `string?`. 상수가 아닌 `null`(변수, 호출). `SuccessIf`, `FailureIf` 등 다른 팩터리. 테스트 코드는 `NOPE007`과 같이 분석하지 않습니다.

**알려진 한계.**

- `NOPE001`은 태스크가 값 없는 태스크로 쓰이면 결과를 놓칩니다. `Task t = SaveAsync(); await t;`, 메서드 `Task Run() => SaveAsync();`, `Func<Task> f = () => SaveAsync();`, `await SaveUniTask().AsUniTask();`가 그렇습니다. 다른 값 안도 보지 않습니다. 튜플, 배열, `Task.WhenAll(...)`, `SuppressCancellationThrow()`, `Maybe<Result<T, E>>`가 그렇습니다. `Maybe<T>`와 다른 라이브러리의 결과 타입은 대상이 아닙니다.
- `NOPE001`은 결과를 담은 태스크들에 대한 `await Task.WhenAny(a, b);`를 보고합니다. 그 문장이 먼저 끝난 태스크를 버리기 때문입니다. 태스크를 나중에 읽는다면 `_ = await Task.WhenAny(a, b);`로 쓰세요.
- `NOPE002`는 조건을 판단하지 않습니다. `if (e is IOException) throw;`는 다시 던지는 것으로 치지만, 취소는 이 `if`를 통과하지 못합니다. 생김새가 같은 `return e is IOException ? 0 : throw e;`는 모든 취소를 그대로 넘깁니다. 둘을 구별하려면 취소에 대해 조건을 계산해야 하는데, 이 규칙은 그렇게 하지 않습니다.
- `NOPE002`는 어느 토큰이 호출자의 것인지 모릅니다. `catch (OperationCanceledException) when (token.IsCancellationRequested)` 뒤에서는 다른 토큰의 취소가 보고 없이 모든 예외를 받는 catch에 도달합니다. 연결된 토큰 소스(linked token source)를 거친 취소에는 `when (e.CancellationToken == token)`이 거짓입니다. 필터가 어느 예외의 토큰을 비교하는지도 확인하지 않습니다: 잡은 예외가 아닌 다른 예외 `other`의 `when (other.CancellationToken == token)`도 똑같이 셉니다.
- `NOPE002`는 읽을 수 없는 필터 뒤의 모든 예외를 받는 catch를, 호출자의 취소에 대해 거짓인 필터(`when (!token.IsCancellationRequested)`, 타임아웃용 절) 뒤에서처럼 보고합니다: `when (IsMine(e))`, `when (token.IsCancellationRequested == true)`, `when (Equals(e.CancellationToken, token))`, `when (e.CancellationToken.Equals((object)token))`. 그런 필터가 호출자의 취소를 받는다면 그 자리에서 보고를 억제하세요.
- `NOPE003`은 NOPE 자체 메서드가 무엇을 반환하는지 모릅니다. `Result<int, string>.Success(1).Map(f).Value`도 다른 호출처럼 보고합니다. 다른 메서드 안의 확인은 보지 못하고, 대신 거기서 추적을 멈춥니다. `Validate(result)` 뒤에서 `result`를 읽어도 확인 없는 읽기로 보고하지 않습니다. 변수에 담은 확인(`var ok = r.IsSuccess; if (ok) ...`)도 추적을 끝냅니다. 실패인 `default(Result<T, E>)`는 따라가지 않습니다.
- `NOPE004`는 호출이 얼마나 자주 실행되는지 모릅니다. 한 번만 실행되는 코드의 캡처 람다는 클로저 하나로 끝나지만 똑같이 보고됩니다. NOPE의 연산자만 보고, 호출 안에 직접 쓴 람다만 봅니다. 먼저 변수에 담은 람다는 따라가지 않습니다. 람다가 변수를 여러 개 캡처하면, 메시지는 그 변수들의 튜플을 state로 제안합니다.
- `NOPE005`는 `Maybe<T>.From`과 변환만 압니다. 다른 메서드가 `UnityEngine.Object`로 만드는 `Maybe`(예: 컴포넌트 리스트의 `TryFirst()`)는 보고하지 않습니다. `Maybe`를 만드는 시점에 오브젝트가 파괴되었을 수 있는지 알 수 없으므로, 컴포넌트 자신의 `transform`도 보고합니다. `FromAlive`는 Unity에 묻는데, 에디터에서 파괴된 `GameObject`나 `Transform`에 대해서는 메인 스레드가 필요합니다. 메인 스레드 밖에서는 `From`을 그대로 두고 보고를 억제하십시오.
- `NOPE006`은 컴파일러가 고른 오버로드를 읽습니다. 그래서 같은 줄이 `NOPE_UNITASK`와 `NOPE_AWAITABLE`이 없는 빌드에서는 보고되고, 둘 중 하나가 있는 빌드에서는 보고되지 않습니다. 플랫폼마다 define이 다른 프로젝트는 일부 빌드에서만 이 보고를 봅니다. 호출 자리에서 만든 델리게이트(`new Action<T>(async x => ...)`나 캐스트)는 모든 빌드에서 보고됩니다. 호출 전에 지역 변수나 필드에 담은 람다는 따라가지 않습니다. 이 규칙이 아는 태스크 타입은 .NET(`Task`, `ValueTask`), UniTask(`UniTask`, `UniTaskVoid`), Unity(`Awaitable`)의 것이며, 프로젝트가 직접 만든 태스크 형식 타입은 보고하지 않습니다.
- `NOPE007`은 값을 만드는 식만 봅니다. 결과의 배열(`new Result<T, E>[n]`), 대입되지 않는 필드, `Result`가 채워지는 제네릭 메서드의 `default(T)`는 보고하지 않습니다.
- `NOPE008`은 상수 `null`만 봅니다. `null`을 담은 변수는 보고하지 않습니다.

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

`NOPE003`도 같은 방식으로 꺼져 있고, 같은 방식으로 켭니다. ruleset에서는 `<Rule Id="NOPE003" Action="Warning" />`, `.globalconfig`에서는 `dotnet_diagnostic.NOPE003.severity = warning`입니다. 코드가 규칙이 보지 못하는 방법으로 결과의 상태를 알 수도 있으므로, 프로젝트가 선택합니다. `NOPE004`도 마찬가지입니다. `<Rule Id="NOPE004" Action="Warning" />` 또는 `dotnet_diagnostic.NOPE004.severity = warning`입니다. 클로저는 호출마다 할당을 하나 만듭니다. 이것은 매 프레임 실행되는 코드에서 중요하고 그 밖에서는 거의 중요하지 않으므로, 프로젝트는 그 비용이 중요한 곳에서 이 규칙을 켭니다. 예를 들어 게임플레이 코드의 `.asmdef` 옆에 둔 `.ruleset`이나 `.globalconfig`입니다. `NOPE005`도 같은 방식으로 꺼져 있고 같은 방식으로 켭니다. `<Rule Id="NOPE005" Action="Warning" />` 또는 `dotnet_diagnostic.NOPE005.severity = warning`입니다. 코드는 `Maybe`를 만들 때 오브젝트가 살아 있다는 것을 아는 경우가 많고 규칙은 그것을 볼 수 없으므로, 프로젝트가 선택합니다. Unity 콘솔은 경고와 오류를 보여 주고, `Info`(`suggestion`)는 IDE에서만 보입니다.

```ini
is_global = true
dotnet_diagnostic.NOPE002.severity = warning
dotnet_diagnostic.NOPE003.severity = warning
dotnet_diagnostic.NOPE004.severity = warning
dotnet_diagnostic.NOPE005.severity = warning
```

`NOPE006`, `NOPE007`, `NOPE008`도 같은 방식으로 꺼져 있으며, 각각 그 규칙을 이름으로 지정한 줄이 켭니다. 기본 심각도는 `Info`이고, 그 줄이 프로젝트가 원하는 심각도를 정합니다. 규칙을 기본으로 켜거나 기본으로 경고로 만드는 것은 메인테이너가 결정하므로(CONTRIBUTING.md), 둘 다 프로젝트가 고릅니다. `.globalconfig`에서는:

```ini
is_global = true
dotnet_diagnostic.NOPE006.severity = warning
dotnet_diagnostic.NOPE007.severity = warning
dotnet_diagnostic.NOPE008.severity = warning
```

ruleset에서는 `<Rule Id="NOPE006" Action="Warning" />`이고, `NOPE007`과 `NOPE008`도 같습니다. Unity 밖에서는 같은 `dotnet_diagnostic` 줄을 `.editorconfig`의 `[*.cs]` 섹션에 써도 됩니다. Unity 콘솔은 경고와 오류를 보여 주고, `Info`(`suggestion`)는 IDE에서만 보입니다.

- `Assets/Default.ruleset`은 프로젝트의 모든 어셈블리에 적용됩니다. `.asmdef` 옆의 `.ruleset` 파일은 그 어셈블리에 적용되며, 그 어셈블리에서는 `Default.ruleset`을 대신합니다.
- `Assets/Default.globalconfig`도 모든 어셈블리에 적용되며, `.asmdef` 옆의 `.globalconfig`가 그 어셈블리에서 이를 대신합니다. ruleset은 `.globalconfig`를 대신하지 않으므로, 한 규칙은 두 파일 중 한 곳에만 쓰세요. `Assets/Default.globalconfig`는 Unity 6000.0과 Unity 7 알파에서 측정했고, Unity 2022.3에서는 확인되지 않았습니다. 2022.3에서 CI가 확인하는 것은 `.asmdef` 옆의 `.globalconfig`입니다.
- `Action`은 `Error`, `Warning`, `Info`, `Hidden`, `None`(끔) 중 하나입니다. `.globalconfig`의 값은 `error`, `warning`, `suggestion`, `silent`, `none`입니다.
- 모든 규칙의 범주는 `NOPE`입니다. `dotnet_analyzer_diagnostic.category-NOPE.severity`는 `NOPE001`을 설정하고, 다른 범주에 대한 줄은 이 규칙들에 닿지 않습니다.
- `-warnaserror+`로 컴파일하는 어셈블리에서는 같은 `csc.rsp`의 `-warnaserror-:NOPE001`이 `NOPE001`을 경고로 유지합니다. `-warnaserror+:NOPE002`는 규칙을 이름으로 지정하므로 `NOPE002`를 오류로 켭니다. `-warnaserror+:NOPE003`부터 `-warnaserror+:NOPE008`까지도 마찬가지입니다. 이 옵션은 일반 `-warnaserror+` 뒤에 쓰세요. 컴파일러는 일반 `-warnaserror+`보다 앞에 온 `-warnaserror+:<id>` 옵션을 버립니다.

**한 곳만 억제하기.** 해당 줄을 `#pragma warning disable NOPE001`로 감싸거나 멤버에 `[SuppressMessage("NOPE", "NOPE001")]`을 붙입니다. `csc.rsp`의 `-nowarn:NOPE001`은 그 어셈블리에서 규칙을 끕니다.

**코드 수정.** `NOPE003`, `NOPE004`, `NOPE005`는 IDE가 코드를 고쳐 쓰는 수정을 제안합니다. 전구 아이콘, Rider의 `Alt+Enter`, Visual Studio와 VS Code의 `Ctrl+.`에서 고릅니다. 수정은 두 번째 DLL인 `Runtime/Analyzers/NOPE.Analyzers.CodeFixes.dll`에 들어 있습니다. 수정은 규칙이 보고한 자리에 나타나므로 규칙이 켜져 있어야 합니다(**심각도** 참조). `suggestion`이면 충분합니다.

| 규칙 | 수정 | 수정 전 | 수정 후 |
|---|---|---|---|
| `NOPE003` | 확인으로 감싸기 | `Show(level.Value);` | `if (level.IsSuccess) { Show(level.Value); }` |
| `NOPE003` | `TryGetValue` 쓰기 | `Show(level.Value);` | `if (level.TryGetValue(out var value)) { Show(value); }` |
| `NOPE004` | 람다가 캡처한 것을 상태로 넘기기 | `Map(x => x + bonus)` | `Map(bonus, static (x, bonus) => x + bonus)` |
| `NOPE005` | `FromAlive` 쓰기 | `Maybe<Texture2D>.From(icon)` | `Maybe<Texture2D>.FromAlive(icon)` |

- `NOPE003`: `Error`를 읽는 곳에는 `IsFailure`나 `TryGetError`를, `Maybe`에는 `HasValue`를 씁니다. 문장이 변수를 선언하면, 그 변수가 살아 있는 블록의 나머지까지 확인 안에 넣습니다. 읽기뿐인 선언(`var item = level.Value;`, `var item = Load(id).Value;`)은 `TryGetValue`의 `out` 변수가 됩니다. 두 수정 모두 실패했을 때의 동작을 바꿉니다. 전에는 예외가 났고, 이제는 확인 안의 코드를 건너뜁니다. 이것은 읽는 곳마다 따로 정할 일이므로 `NOPE003`에는 Fix All이 없습니다.
- `NOPE004`: 캡처한 변수가 하나면 그 변수가 상태가 되고, 람다의 새 매개변수가 같은 이름을 쓰므로 본문은 그대로입니다. `this`만 캡처하면 `this`를 상태로 넘기고 람다 안에서는 `self`라고 부릅니다. 여러 개를 캡처하면 튜플이 됩니다: `Map((bonus, scale), static (x, state) => x * state.scale + state.bonus)`. 호출에서 상태를 받는 람다는 모두 매개변수를 얻고, 람다 안에서 같은 캡처를 넘겨받는 호출도 그것을 자기 상태로 받으며, C# 9부터는 람다가 `static`이 됩니다. 이 수정은 C# 8이 필요합니다.
- `NOPE005`: 변환되는 값은 직접 쓴 `FromAlive`의 인자가 됩니다. `Maybe<Transform> anchor = transform;`은 `Maybe<Transform> anchor = Maybe<Transform>.FromAlive(transform);`이 됩니다.
- `NOPE004`와 `NOPE005`에는 문서, 프로젝트, 솔루션 범위의 Fix All이 있습니다.
- **고쳐 쓴 코드가 원래 코드와 다르게 동작하거나 컴파일되지 않는 곳에는 수정을 제안하지 않습니다.** `NOPE003`: 문장이 항상 평가하지는 않는 읽기(`&&`, `||`, `??` 뒤, `?:`의 분기, 람다 안), 다른 코드 한가운데서 바로 읽는 값(`Show(Load(id).Value)`), 상태가 틀린 쪽으로 정해진 곳의 읽기, 수정하면 반환값 없이 끝나게 되는 메서드. `NOPE004`: 인자에 이름을 붙이거나 형식 인자를 직접 쓴 호출, 같은 호출의 다른 콜백이 메서드이거나 나중에 쓰이는 변수를 캡처하는 경우, 튜플 요소가 될 수 없는 캡처 이름(`Item1`, `Rest`). 진단은 그대로 남으니 이런 곳은 직접 고치세요.

Unity는 분석기와 마찬가지로 이 DLL을 자신이 생성하는 프로젝트 파일에 적어 넣으므로 따로 설치할 것이 없습니다. 패키지를 업데이트한 뒤 IDE가 수정을 제안하지 않으면 프로젝트 파일을 다시 생성하세요(Preferences > External Tools > Regenerate project files).

| IDE | 확인한 것 |
|---|---|
| Rider | 생성된 프로젝트 파일에 DLL이 들어갑니다(Unity 2022.3, 6000.0, Unity 7 알파). Rider 2025.3에 들어 있는 Roslyn이 콘솔 호스트에서 수정을 로드하고 하나를 적용했습니다. Rider 창 자체는 실행해 보지 않았습니다. |
| Visual Studio | 생성된 프로젝트 파일이 두 가지 프로젝트 형식 모두에서 DLL을 `<Analyzer>`로 적습니다. Visual Studio 자체는 실행해 보지 않았습니다. |
| VS Code(C# Dev Kit) | 같은 프로젝트 파일을 읽습니다. 실행해 보지 않았습니다. |

수정은 분석기와 같이 Roslyn 3.8을 대상으로 빌드했고, Roslyn 3.8, 4.3, 5.6에서 테스트합니다.

**Unity 자체는 달라지지 않습니다.** 컴파일러는 분석기를 받듯이 이 DLL을 받지만, 그 안에서 분석기를 찾지 못하므로 로드하지 않습니다. DLL이 있을 때와 없을 때 진단과 컴파일 시간이 같습니다(Unity 2022.3, 6000.0, Unity 7 알파에서 측정). DLL은 플레이어 빌드에 포함되지 않습니다. 에디터 훅도 설정도 없으므로 끌 것이 없습니다. 수정은 IDE에서 직접 골랐을 때만 코드를 바꿉니다.
