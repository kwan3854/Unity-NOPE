# 示例

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../examples.md) · [한국어](../ko/examples.md) · [日本語](../ja/examples.md) · **中文**</sub>

## 快速对比

**想象**一个函数，它需要检查几个条件，异步获取数据，确保数据有效，然后返回成功结果或记录错误。

### 不使用NOPE

```csharp
public async Task<string> DoStuff()
{
    // a) 检查条件
    if (!CheckA()) 
        throw new Exception("Condition A failed!");

    // b) 获取数据
    var data = await FetchData(); // 可能返回null？
    if (data == null)
        return null; // 不够明确

    // c) 解析和验证
    var parsed = Parse(data);
    if (parsed <= 0)
        return "Negative value?";

    // d) 执行最后一步
    if (!await FinalStep(parsed))
        return "Final step failed!";
    
    return "All Good!";
}
```
**问题**: 混合了异常抛出、`null`和特殊字符串返回值。容易遗漏检查或意外跳过错误处理。

### 使用NOPE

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

使用NOPE后，每一步都返回`Result<T>`，我们通过**Bind/Map/Ensure**在**一个链**中统一处理成功/失败。没有`null`或抛出的异常。

## 使用示例

1. **链式处理多个检查和异步调用**，使用`Result<int>`:
   ```csharp
    public async UniTask<string> ComplexOperation()
    {
        return await Result.SuccessIf(CheckA(), 0, "CheckA失败!")
            .Bind(_ => FetchDataAsync()) // => UniTask<Result<string>>
            .Ensure(str => !string.IsNullOrEmpty(str), "数据为空!")
            .Map(str => str.Length)
            .Bind(FinalStepAsync)
            .Match(
                onSuccess: val => $"成功: {val}",
                onFailure: err => $"失败: {err}"
            );
    }
   ```

2. **字典中使用Maybe**:
   ```csharp
   Dictionary<string,int> dict = new() {
     {"apple", 10}, {"banana", 5}
   };
   var found = dict.TryFind("banana")
       .Where(x => x >= 5)
       .Map(x => x*2) // => Maybe(10)
       .Execute(value => Debug.Log("有值: " + value))
       .ExecuteNoValue(() => Debug.LogWarning("未找到或值为零"));
   
   // found => Maybe(10)
   ```

3. **Combine / CombineValues**:
   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var merged = Result.CombineValues(r1, r2);
    // => Result<(int,int)>.Success((2,3))
   
    var justCheck = Result.Combine(r1, r2);
    // => Result.Success() 或返回第一个错误
   ```

4. **LINQ与Maybe结合使用**:
   ```csharp
   Maybe<int> maybeNum = 10;
   var query =
       from x in maybeNum
       where x > 5
       select x*3;
   // => Maybe(30)
   ```
