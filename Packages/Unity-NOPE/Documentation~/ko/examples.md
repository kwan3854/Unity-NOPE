# 예제

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../examples.md) · **한국어** · [日本語](../ja/examples.md) · [中文](../zh-CN/examples.md)</sub>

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
