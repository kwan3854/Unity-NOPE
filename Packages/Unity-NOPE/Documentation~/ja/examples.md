# 使用例

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../examples.md) · [한국어](../ko/examples.md) · **日本語** · [中文](../zh-CN/examples.md)</sub>

## 簡単な「ビフォー＆アフター」

**想像してみてください**：いくつかの条件をチェックし、非同期でデータを取得し、データの有効性を確認して、成功結果を返すか、エラーをログに記録する関数が必要な場面。

### NOPEなし

```csharp
public async Task<string> DoStuff()
{
    // a) 条件のチェック
    if (!CheckA()) 
        throw new Exception("Condition A failed!");

    // b) データの取得
    var data = await FetchData(); // nullを返す可能性があるか？
    if (data == null)
        return null; // ?

    // c) パース＆検証
    var parsed = Parse(data);
    if (parsed <= 0)
        return "Negative value?";

    // d) 最終ステップ
    if (!await FinalStep(parsed))
        return "Final step failed!";
    
    return "All Good!";
}
```
**問題**: スローされた例外、`null`、特殊な文字列が混在しています。チェックを忘れたり、誤ってエラーパスをスキップしたりする可能性があります。

### NOPEあり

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

ここでは、各ステップが`Result<T>`を返し、**Bind/Map/Ensure**を使用して**1つのチェーン**で成功/失敗を統合します。`null`やスローされた例外はありません。

## 使用例

1. **複数のチェック＆非同期呼び出しをチェーン**する（`Result<int>`を使用）:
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

2. **ディクショナリとMaybeの使用**:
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
    // => Result.Success()または最初のエラー
   ```

4. **MaybeとLINQの使用**:
   ```csharp
   Maybe<int> maybeNum = 10;
   var query =
       from x in maybeNum
       where x > 5
       select x*3;
   // => Maybe(30)
   ```
