# Result\<T,E\>の使い方

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../result.md) · [한국어](../ko/result.md) · **日本語** · [中文](../zh-CN/result.md)</sub>

## 1) Resultの作成

```csharp
// 基本的な成功/失敗
var r1 = Result<int, string>.Success(100);
var r2 = Result<int, string>.Failure("Oops"); 

// 暗黙的な変換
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

// カスタムエラータイプEを使用する場合:
var r6 = Result<int, SomeErrorEnum>.Failure(SomeErrorEnum.FileNotFound);
```

## 2) Combine / CombineValues

1. **`Combine`**
    - 複数の`Result<T,E>`を単一の**「値のない」**`Result<Unit, E>`（成功/失敗のみ）に集約します。
    - **すべて**成功 → Success()を返します。**いずれか**が失敗 → 最初のエラーを返します。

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
    - 複数の`Result<T,E>`を単一の`Result<(T1,T2,...) , E>`または`Result<T[], E>`に集約します。
    - いずれかが失敗した場合、そのエラーを返します。それ以外の場合は、新しい結合された「値」を返します。

   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var r3 = Result<int, string>.Failure("Fail");
   
    // 2つの結果をタプルに結合
    var combinedTuple = Result.CombineValues(r1, r2);
    Assert.IsTrue(combinedTuple.IsSuccess);
    Assert.AreEqual((2, 3), combinedTuple.Value);
   
    // 3つの結果を配列に結合
    var combinedArray = Result.CombineValues(r1, r2, r3);
    Assert.IsTrue(combinedArray.IsFailure);
    Assert.AreEqual("Fail", combinedArray.Error)
   ```

3. **結果のリスト**
    - `Result.Combine(list)`と`Result.CombineValues(list)`は、`List<Result<T, E>>`やその他の`IReadOnlyList<Result<T, E>>`を`ToArray()`なしで受け取ります。`CombineValues`は値を配列で返します。配列を渡した場合は、これまでどおり`params`のオーバーロードが呼ばれます。

   ```csharp
    var results = new List<Result<int, string>> { r1, r2 };
    var values = Result.CombineValues(results); // Success(new[] { 2, 3 })
    var combined = Result.Combine(results);     // Success(Unit.Value)
   ```

## 3) SuccessIf, FailureIf, Of

- **`SuccessIf(condition, successValue, error)`**  
  → 「条件が真 → 成功、そうでなければ → 失敗」。
- **`FailureIf(condition, successValue, error)`**  
  → 「条件が真 → 失敗、そうでなければ → 成功」。
- **`Of(func, errorConverter)`**  
  → try/catchブロックをラップし、例外がなければ成功を返し、そうでなければfail(error)を返します。
- **`Of(func, errorConverter, CatchPolicy.PropagateCancellation)`**  
  → 上と同じですが、`OperationCanceledException`は失敗にならず、呼び出しの外へ出ます。`MapSafe`、`BindSafe`、`TapSafe`もこのポリシーを受け取ります：[キャンセル：失敗かキャンセルか](async.md#キャンセル失敗かキャンセルか)。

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

- **Bind**: 成功時に`Result<TOriginal,E>` → `Result<TNew,E>`に変換し、失敗時はエラーをそのまま渡します。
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
- **Map**: 成功時に**値**を変換 → `Result<U,E>`、追加のエラーなし。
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
> 成功時の単純な変換（T → U）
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
> `mapFunc`自体が文字列を返すため、`Map`は内部的に`Result<string, E>.Success(mapFunc(x))`を作成します。`mapFunc`が例外や失敗を生成する必要がある場合、これは不可能です（直接throwする必要があり、これはResultパターンの外部にあります）。
> ### Bind
> 成功時に別のResult（T → Result<U,E>）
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
> `bindFunc`は「成功または失敗」を直接生成するロジックを含みます。`Bind`は「入力が成功の場合は`bindFunc`を呼び出してその結果（成功または失敗）を返す」、「入力が失敗の場合は既存の失敗を維持する」という方法で動作します。

- **MapError**: エラーのみを変更します。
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
- **Tap**: 成功時に副作用を実行します。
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
- **Ensure**: 「成功だが条件を満たさない → fail(error)になる」。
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
- **TapError**、**Check**、**EnsureWith**、**GetValueOrDefault**（1.7.0）: `TapError`は失敗のときに副作用を実行します（`Tap`の逆）。`Check`は`Result`を返すステップを実行して元の値を保ち、そのステップが失敗したらそのエラーで失敗します。`EnsureWith`はエラーを値から作る`Ensure`で、条件を満たさないときだけ作ります（`Ensure`のオーバーロードではなく別名なので、エラー型がデリゲートでも曖昧になりません）。`GetValueOrDefault`は値を、失敗なら渡した既定値を返します。
  ```csharp
  var failed = Result<int, string>.Failure("not found");
  var logged = failed.TapError(e => Debug.LogWarning(e)); // "not found"を記録し、`failed`を返す

  var id = Result<int, string>.Success(7);
  var checkedId = id.Check(x => Save(x));               // SaveはResult<Unit, string>を返す。7を保つか、そのエラーで失敗

  var big = Result<int, string>.Success(5)
      .EnsureWith(x => x > 10, x => $"{x} is too small"); // メッセージは失敗時だけ作られる
  Assert.AreEqual("5 is too small", big.Error);

  Assert.AreEqual(0, failed.GetValueOrDefault());       // 値、または default(T) / 渡した既定値
  Assert.AreEqual(-1, failed.GetValueOrDefault(-1));
  ```
- **Match**: `Result<T,E>`を単一の結果に変換します:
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
- **Finally**: 最終関数による「チェーン終了」。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var finalString1 = r1.Finally(res =>
  {
      // 副作用を実行
      return res.IsSuccess ? "OK" : $"Fail({res.Error})";
  });
  
  Assert.AreEqual("OK", finalString1);
  
  var r2 = Result<int, string>.Failure("Initial failure");
  var finalString2 = r2.Finally(res =>
  {
      // 副作用を実行
      return res.IsSuccess ? "OK" : $"Fail({res.Error})";
  });
  
  Assert.AreEqual("Fail(Initial failure)", finalString2);
  ```
- **Or**: 現在のResultが失敗の場合、フォールバックのResult<T,E>を提供します。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = Result<int, string>.Success(20);
  var result1 = r1.Or(r2);
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);  // 元の成功値
  
  var r3 = Result<int, string>.Failure("最初のエラー");
  var r4 = Result<int, string>.Success(30);
  var result2 = r3.Or(r4);
  
  Assert.IsTrue(result2.IsSuccess);
  Assert.AreEqual(30, result2.Value);  // フォールバック値
  
  var r5 = Result<int, string>.Failure("最初のエラー");
  var r6 = Result<int, string>.Failure("2番目のエラー");
  var result3 = r5.Or(r6);
  
  Assert.IsTrue(result3.IsFailure);
  Assert.AreEqual("2番目のエラー", result3.Error);  // フォールバックエラー
  ```
- **OrElse**: 現在のResultが失敗の場合、関数を通じてフォールバックのResult<T,E>を提供します。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var result1 = r1.OrElse(() => Result<int, string>.Success(100));
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);  // 元の値
  
  var r2 = Result<int, string>.Failure("エラー");
  var result2 = r2.OrElse(() => Result<int, string>.Success(100));
  
  Assert.IsTrue(result2.IsSuccess);
  Assert.AreEqual(100, result2.Value);  // フォールバック値
  
  // フォールバック関数は必要な場合にのみ実行されます
  var r3 = Result<int, string>.Success(10);
  var executionCount = 0;
  var result3 = r3.OrElse(() => 
  {
      executionCount++;
      return Result<int, string>.Success(100);
  });
  
  Assert.AreEqual(0, executionCount);  // 実行されない
  Assert.AreEqual(10, result3.Value);
  ```

> これらのすべてのメソッドは、`NOPE_UNITASK`/`NOPE_AWAITABLE`が設定されている場合、**同期 → 非同期**または**非同期 → 非同期**のバリアントを持ちます。

## 5) 表示と分解

`ToString()`は状態と値を示すので、`Debug.Log(result)`や文字列補間で読みやすいテキストが出力され、デバッガーも同じテキストを表示します（`[DebuggerDisplay]`）。

```csharp
Debug.Log(Result<int, string>.Success(42));                // Success(42)
Debug.Log(Result<int, string>.Failure("not enough gold")); // Failure(not enough gold)
Debug.Log(default(Result<int, string>));                   // Failure(null)
Debug.Log(Maybe<int>.From(42));                            // Some(42)
Debug.Log(Maybe<int>.None);                                // None
Debug.Log(Result<Unit, string>.Success(Unit.Value));       // Success(())
```

`default(Result<T, E>)`は失敗なので、参照型のエラーでは`Failure(null)`と出力されます。数値などの`IFormattable`な値はインバリアントカルチャで出力され（どのマシンでも`Success(1.5)`）、文字列は引用符なしで出力されます。

`Deconstruct`はResultを`(isSuccess, value, error)`に、Maybeを`(hasValue, value)`に分解します。存在しない側は`default`で、例外はスローされません。ほかのAPIと同じく各型の名前空間にある拡張メソッドです。プロジェクトがこれらの型に`Deconstruct`をすでに宣言している場合、コンパイラは先に見つけたほうを呼びます。呼び出し位置から外側へ検索し、各段階ではそのブロックの`using`より先にその名前空間の型を見ます。そのため、プロジェクトのメソッドが呼び出し側と同じ名前空間に宣言されていれば、そのメソッドが呼ばれます。外側の名前空間に宣言されていても、NOPEの名前空間をファイルの先頭でインポートしていれば同じです。`namespace`ブロックの中に置いたNOPEの名前空間の`using`は、外側の名前空間やファイルレベルの`using`より先に検索されるため、その場合はNOPEのメソッドが呼ばれます。同じ段階にある2つの`using`は呼び出しをあいまいにします（CS0121）。位置パターンを使えば、デリゲートなしでResultを処理できます（C# 9、Unity 2022.3以降）:

```csharp
using NOPE.Runtime.Core.Maybe;   // Maybe<T>のDeconstruct
using NOPE.Runtime.Core.Result;  // Result<T, E>のDeconstruct

var (ok, value, error) = LoadConfig();

switch (LoadConfig())
{
    case (true, var config, _): Apply(config); break;
    case (false, _, var reason): Report(reason); break;
}

if (FindPlayer() is (true, var player)) Follow(player);
```

## 6) コンテキストが必要なパイプライン

ローカル変数や引数を読むラムダは、それをキャプチャします。するとC#は、パイプラインを組み立てるメソッドが**呼ばれるたびに**クロージャオブジェクトと新しいデリゲートを割り当てます。下のような購入パイプラインでは、それが1回の呼び出しあたり、Unity 6000.0.85f2のIL2CPPとMonoのプレイヤー、Unity 7000.0.0a23（アルファ版）のIL2CPPプレイヤーで485〜487 B、Unity 7000.0.0a23（アルファ版）のCoreCLRプレイヤーで32 Bです（macOS arm64。下の表）。CSharpFunctionalExtensionsも同じようにキャプチャします（[キャプチャするラムダ](performance.md#同期パイプライン)）。

ステート渡し（state-passing）オーバーロードは、そのコンテキストを引数として受け取ります。コールバックの前に`state`として渡すと、各コールバックが最後の引数として受け取ります。ラムダに`static`を付ければ、うっかりキャプチャしたときにコンパイラが拒否します（C# 9、Unity 2022.3以降）。

```csharp
// playerとshopをキャプチャ: 呼び出しごとにクロージャオブジェクト1つとデリゲート3つ。
Result<int, GameError> Buy(Player player, Shop shop, int id) =>
    FindItem(shop, id)
        .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
        .Ensure(item => item.Price <= player.Gold, GameError.InsufficientGold)
        .Bind(item => shop.Reserve(item))
        .Map(receipt => receipt.Paid);

// 同じパイプラインをstateで: キャプチャも割り当てもありません。
Result<int, GameError> Buy(Player player, Shop shop, int id) =>
    FindItem(shop, id)
        .Ensure(player, static (item, p) => item.RequiredLevel <= p.Level, GameError.LevelTooLow)
        .Ensure(player, static (item, p) => item.Price <= p.Gold, GameError.InsufficientGold)
        .Bind(shop, static (item, s) => s.Reserve(item))
        .Map(static receipt => receipt.Paid);
```

1つのステップに複数の値が必要なら、タプルを渡します: `.Ensure((player, shop), static (item, s) => item.Price <= s.player.Gold - s.shop.Tax, GameError.InsufficientGold)`。タプルはコピーされるだけで割り当てられず、構造体のステートはどれも同じです。ただし呼び出しごとに、さらにコールバックへもコピーされるので、大きな構造体ならクラスか、参照をいくつか持つ小さなタプルを渡してください。メソッドグループは`static`ラムダで包んでください: `.Map(ctx, Add)`ではなく`.Map(ctx, static (x, c) => Add(x, c))`です。C# 11より前（UnityはC# 9でコンパイルします）では、メソッドグループは呼び出しごとに新しいデリゲートを作ります。

| 型 | stateを受け取るメソッド |
|---|---|
| `Result<T, E>` | `Map`¹, `Bind`¹, `Tap`¹, `Ensure(state, predicate, error)`¹, `Match`¹, `MapError`, `OrElse`², `Finally`, `TapError`², `Check`², `EnsureWith` |
| `Maybe<T>` | `Map`², `Bind`², `Tap`², `Where`, `Match(state, onValue, onNone)`², `ToResultWith(state, errorFactory)` |

¹ 1.8.0から非同期パイプラインでも使えます: タスクを返すコールバックと一緒に、また`UniTask<Result<…>>`や`Awaitable<Result<…>>`の上で（下記）。

² タスクを返すコールバックと一緒にも使えます: 普通のレシーバーで、また`UniTask<…>`や`Awaitable<…>`の上で（1.8.0より後、#238。下記）。

どのメソッドも、stateをキャプチャしたstateなしのメソッドと同じように動作します。コールバックは同じ経路で同じ回数だけ実行され、例外はそのまま伝わります。`ToResultWith`がファクトリを実行するのは`None`のときだけです。

**クロージャなしの`CancellationToken`（1.8.0）。** トークンを受け取る非同期ステップは、ほかのコンテキストと同じようにトークンをキャプチャします。代わりにトークンをstateとして渡してください:

```csharp
// ctとshopをキャプチャ: 呼び出しごとにクロージャオブジェクトとデリゲート。
UniTask<Result<int, GameError>> BuyAsync(Shop shop, int id, CancellationToken ct) =>
    LoadItemAsync(id, ct)
        .Ensure(item => item.Price <= shop.Budget, GameError.InsufficientGold)
        .Bind(item => shop.ReserveAsync(item, ct))
        .Map(receipt => receipt.Paid);

// stateで同じことを: 何もキャプチャしません。
UniTask<Result<int, GameError>> BuyAsync(Shop shop, int id, CancellationToken ct) =>
    LoadItemAsync(id, ct)
        .Ensure(shop, static (item, s) => item.Price <= s.Budget, GameError.InsufficientGold)
        .Bind((shop, ct), static (item, s) => s.shop.ReserveAsync(item, s.ct))
        .Map(static receipt => receipt.Paid);
```

普通の`Result`では、同じオーバーロードがタスクを返すコールバックを受け取ります: `result.Bind(ct, static (x, ct) => SaveAsync(x, ct))`。UniTaskと`Awaitable`の両方にあり、それぞれstateなしの同じ形の非同期オーバーロードと同じように動作します。完了済みのタスクなら、パイプラインは何も割り当てません（[割り当てベースライン](../../../../docs/testing/allocation-baseline.md)、回帰スイートのシナリオA5）。

**トークンが必要なフォールバックとエラー報告（1.8.0より後、#238）。** `Result`の`OrElse`、`TapError`、`Check`と、`Maybe`の`Map`、`Bind`、`Tap`、`Match`は、タスクを返すコールバックと一緒にstateを受け取ります。普通のレシーバーでも、`UniTask<…>`や`Awaitable<…>`の上でも使えます:

```csharp
UniTask<Result<Profile, GameError>> LoadProfileAsync(Api api, int id, CancellationToken ct) =>
    api.FetchAsync(id, ct)
        .TapError((api, ct), static (error, s) => s.api.ReportAsync(error, s.ct))
        .OrElse((api, id, ct), static s => s.api.LoadCachedAsync(s.id, s.ct));
```

タスクレシーバーでは、この7つのメソッドはタスクを返すコールバックと一緒のときだけstateを受け取ります。タスクレシーバーでstateと同期コールバックを受け取る形は#238で計画されています。

ステート渡しオーバーロードが何も割り当てないことは、[割り当てスイート](../../../../docs/testing/allocation-baseline.md#synchronous-api)が参照型のstateと`ValueTuple`のstateの両方で確認しています: .NET 8と.NET 9で0 Bであり、#211のマージコミットでの[CI実行48898215491](https://github.com/kwan3854/Unity-NOPE/actions/runs/48898215491)のUnityテストジョブ（Unity 2022.3.62f2、6000.0.85f2、6000.6.12f1のMono。6000.0.85f2のIL2CPP Linuxプレイヤー）で割り当てはありませんでした。

速度は、ポジショニング・ハーネスで1台のワークステーション上の4つのプレイヤーで測定しました: CIではなくmacOS arm64（Apple M4 Max）でのローカル実行で、2026-12-11に、PR #211のheadである4bde728のNOPEを使いました。パイプラインは70 %が成功する購入パイプラインで、各時間はハーネスの全リストを1回実行したときの最小値です（[レポート](../../../../docs/design/experiments/positioning/results/issue81-players/README.md#results)）。[ベンチマークページ](performance.md)は、まだこれらのオーバーロードを測定していません。

| プレイヤー | キャプチャするラムダ | `static`ラムダ、クラスのstate | `static`ラムダ、タプルのstate | `static`ラムダ、コンテキストなし |
|---|---:|---:|---:|---:|
| Unity 6000.0.85f2 IL2CPP（Release、Minimal） | 79.2 ns, 486–487 B | 19.8 ns, 0 B | 19.4 ns, 0 B | 19.7 ns |
| Unity 6000.0.85f2 Mono（ストリッピングDisabled） | 317.3 ns, 485–486 B | 53.7 ns, 0 B | 60.5 ns, 0 B | 53.1 ns |
| Unity 7000.0.0a23 CoreCLR（アルファ版、Minimal） | 11.7 ns, 32 B | 9.7 ns, 0 B | 9.8 ns, 0 B | 11.0 ns |
| Unity 7000.0.0a23 IL2CPP（アルファ版、Release、Minimal） | 73.0 ns, 486–487 B | 16.9 ns, 0 B | 18.7 ns, 0 B | 18.8 ns |

IL2CPPでのクロージャのコストは、プレイヤーがほかに何を実行しているかで変わります: このパイプラインだけを実行した9ラウンドでは、キャプチャする行はUnity 6000.0.85f2のIL2CPPプレイヤーで217.8 ns、Unity 7000.0.0a23（アルファ版）のIL2CPPプレイヤーで141.7 nsでした。

注意:

- **非同期の形。** 1.8.0から、`Result`の`Map`、`Bind`、`Tap`、`Ensure`、`Match`は非同期の形でもstateを受け取ります: タスクを返すコールバックを受け取る`Result`と、同期コールバックかタスクを返すコールバックを受け取るタスクレシーバーです（#105、#212）。`Match`には、同期と非同期のコールバックを混ぜるstateオーバーロードはありません。1.8.0より後は、`Result`の`OrElse`、`TapError`、`Check`と、`Maybe`の`Map`、`Bind`、`Tap`、`Match`も、タスクを返すコールバックと一緒にstateを受け取ります。普通のレシーバーでもタスクレシーバーでも使えます（#238）。ただし、タスクレシーバーではまだstateと同期コールバックを一緒には受け取りません。ほかのメソッドは普通のレシーバーで同期コールバックだけを受け取り、非同期の形は#238で計画されています。そのうち3つでは、タスクを返すコールバックは`async`の有無にかかわらずstateと一緒にはコンパイルできません: `Result`の`MapError`、`Finally`と、`Maybe`の`ToResultWith`はエラーCS0619「Reserved for #105」です。こうしておけば、後から非同期オーバーロードが加わっても、今コンパイルできる呼び出しの動作が黙って変わることはありません。これらでは、キャプチャするラムダと非同期オーバーロードをそのまま使うか、先に`await`してから同期で続けてください。予約されていない形が1つあります: 結果のないタスクを返すコールバックを受け取る`Finally(state, …)`は、stateなしの`Finally`と同じようにそのタスクを返します。
- **1.8.0でCS0121になった呼び出し。** `Ensure`に（`Bind`は型引数を明示した場合のみ）stateと一緒に渡す型のない`null`、`default`、例外を投げるだけのラムダは、同期と非同期のオーバーロードのどちらにも同じように当てはまるようになりました。stateなしの形はすでにそうです。型付きのデリゲートを渡してください。同期と非同期のオーバーロードを持つメソッドグループ（`Ensure(context, Check, error)`）も同じです: キャストで使う方を指定してください。両方のバックエンドを定義すると、普通の`Result`にstateと一緒に渡す`async`ラムダはUniTaskと`Awaitable`のどちらにも当てはまります（CS0121）。タスクレシーバーでは、レシーバーがバックエンドを決めます。1.8.0より後は、stateを受け取る`OrElse`と、stateと明示した型引数を受け取る`Check`および`Maybe`の`Bind`でも、同じ形がCS0121になります。これらに非同期オーバーロードが加わったためです（#238）。`result.OrElse(state, null)`は1.8.0ではコンパイルできました。
- **新しい形の自作ヘルパー。** 非同期のstateオーバーロードは、1.7.0が予約していなかった形をバックエンドごとに12個加えます: `Result`でタスクを返すコールバックを受け取る`Bind`と`Ensure`、そして`UniTask<Result<…>>`や`Awaitable<Result<…>>`上の5つのメソッドすべてです。1.8.0より後は、さらに10個あります（#238）: 普通のレシーバーでタスクを返すコールバックを受け取る`OrElse`、`Check`、`Maybe`の`Bind`と、タスクレシーバー上の脚注²の7つのメソッドです。プロジェクトに、そのどれかの形の拡張メソッドがすでにあるかもしれません。たとえば`Bind(this Result<T, E> result, CancellationToken token, Func<T, CancellationToken, UniTask<Result<TNew, E>>> binder)`です。C#は拡張メソッドを、呼び出しのある`namespace`ブロックから外側へ、ファイルまで1段ずつ探します。各段では、まずその名前空間で宣言された型を、次にその段の`using`を見ます。呼び出しに合うメソッドがある最初の段が勝ち、それより外側は探しません。そのため、`using NOPE.Runtime.Core.Result;`が`namespace`ブロックの中にあり、ヘルパーの`using`がファイルの先頭にあると、呼び出しはエラーも警告もなくNOPEのオーバーロードにバインドされ、ヘルパーが追加で行っていた処理は実行されなくなります。ヘルパーを使い続けるには、その`using`をNOPEの`using`と同じ`namespace`ブロックに移すか、静的メソッドとして呼び出してください: `MyExtensions.Bind(result, ct, …)`。同じブロックでは、NOPEより具体的なパラメーターを持つヘルパー（NOPEの`TState`の位置に`CancellationToken`）が呼ばれ、NOPEと同じパラメーターを持つヘルパーでは呼び出しがあいまいになります（CS0121）。呼び出しのある名前空間やグローバル名前空間で宣言したヘルパーは、呼び出しをそのまま保ちます。
- **IL2CPPのコードサイズ。** 参照型のstateは、メソッドごとにコンパイル済みの本体を1つ共有します。値型のstateは、タプルも含めて、使うメソッドごとに専用のコピーを持つことがあります。上の購入パイプラインでは、クラス版のあるビルドにタプル版を加えても、増えたセクションは312 Bでした（Unity 6000.0.85f2 IL2CPP、Managed Stripping Level Minimal、macOS arm64。[ポジショニング、4.6](../../../../docs/design/positioning.md#46-code-size-and-stripping)）。
- stateはコールバックより前、最初の引数です（R3の`Select(state, …)`と同じ順序）。`TState`は最後の型パラメーターなので、型引数を明示しても、stateなしのメソッドの順序がそのまま保たれます。
