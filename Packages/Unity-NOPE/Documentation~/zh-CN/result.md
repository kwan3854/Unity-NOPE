# Result\<T,E\>使用指南

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../result.md) · [한국어](../ko/result.md) · [日本語](../ja/result.md) · **中文**</sub>

## 1) 创建Result

```csharp
// 基本的成功/失败创建
var r1 = Result<int, string>.Success(100);
var r2 = Result<int, string>.Failure("Oops"); 

// 隐式转换
Result<int, string> r3 = 10;  // 成功
Assert.IsTrue(r3.IsSuccess);
Assert.AreEqual(10, r3.Value);

Result<int, string> r4 = "Error";  // 失败
Assert.IsTrue(r4.IsFailure);
Assert.AreEqual("Error", r4.Error);

var a = 100;
var b = 200;
Result<int, string> r5 = b == 0 ?
    "除数不能为零"  // 失败时的错误消息
    : 100;  // 成功时的值
Assert.IsTrue(r5.IsSuccess);
Assert.AreEqual(100, r5.Value);

// 使用自定义错误类型E:
var r6 = Result<int, SomeErrorEnum>.Failure(SomeErrorEnum.FileNotFound);
```

## 2) Combine / CombineValues

1. **`Combine`**
    - 将多个`Result<T,E>`合并为单个**"无值"**的`Result<Unit, E>`（仅表示成功/失败）。
    - 如果**全部**成功 → 返回Success()。如果**任一**失败 → 返回第一个错误。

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
    - 将多个`Result<T,E>`合并为单个`Result<(T1,T2,...) , E>`或`Result<T[], E>`。
    - 如果有任何一个失败，返回该错误。否则，返回合并后的新值。

   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var r3 = Result<int, string>.Failure("Fail");
   
    // 合并两个结果为元组
    var combinedTuple = Result.CombineValues(r1, r2);
    Assert.IsTrue(combinedTuple.IsSuccess);
    Assert.AreEqual((2, 3), combinedTuple.Value);
   
    // 合并三个结果为数组
    var combinedArray = Result.CombineValues(r1, r2, r3);
    Assert.IsTrue(combinedArray.IsFailure);
    Assert.AreEqual("Fail", combinedArray.Error)
   ```

3. **结果列表**
    - `Result.Combine(list)`和`Result.CombineValues(list)`直接接受`List<Result<T, E>>`或其他`IReadOnlyList<Result<T, E>>`，无需`ToArray()`。`CombineValues`以数组返回各个值。传入数组时，仍然调用`params`重载。

   ```csharp
    var results = new List<Result<int, string>> { r1, r2 };
    var values = Result.CombineValues(results); // Success(new[] { 2, 3 })
    var combined = Result.Combine(results);     // Success(Unit.Value)
   ```

## 3) SuccessIf, FailureIf, Of

- **`SuccessIf(condition, successValue, error)`**  
  → "条件为真时返回成功，否则返回失败"
- **`FailureIf(condition, successValue, error)`**  
  → "条件为真时返回失败，否则返回成功"
- **`Of(func, errorConverter)`**  
  → 包装try/catch块，如果无异常则返回成功，否则转换异常并返回失败
- **`Of(func, errorConverter, CatchPolicy.PropagateCancellation)`**  
  → 同上，但 `OperationCanceledException` 不会变成失败，而是离开这次调用。`MapSafe`、`BindSafe` 和 `TapSafe` 也接受这个策略：[取消：失败还是取消](async.md#取消失败还是取消)。

```csharp
var x = 10;

var r1 = Result.SuccessIf(() => x > 5, x, "值太小");
Assert.IsTrue(r1.IsSuccess);

var r2 = Result.FailureIf(() => x % 2 == 0, 999, "条件失败");
Assert.IsTrue(r2.IsFailure);
Assert.AreEqual("条件失败", r2.Error);

var r3 = Result.Of(() => x / 0, ex => $"{ex.Message} 附加信息");
Assert.IsTrue(r3.IsFailure);
Assert.AreEqual("尝试除以零。附加信息", r3.Error);
```

## 4) Bind, Map, MapError, Tap, Ensure, Match, Finally

- **Bind**: 如果成功，将`Result<TOriginal,E>` → `Result<TNew,E>`，否则保持错误不变。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Bind(x => Result<string, string>.Success($"值是 {x}"));
    
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual("值是 10", r2.Value);
    
  var r3 = Result<int, string>.Failure("初始失败");
  var r4 = r3.Bind(x => Result<string, string>.Success($"值是 {x}"));
    
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("初始失败", r4.Error);
  ```
- **Map**: 如果成功，转换**值**并返回 → `Result<U,E>`，不添加新错误。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Map(x => x + 1);
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(11, r2.Value);
  
  var r3 = Result<int, string>.Failure("初始失败");
  var r4 = r3.Map(x => x + 1);
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("初始失败", r4.Error);
  ```
> [!TIP]
> ## Bind 与 Map 的区别
> ### Map
> 成功时的简单值转换 (T → U)
> ```csharp
> // mapFunc:  int => string
> string mapFunc(int x) => $"值是 {x}";
> 
> var r1 = Result<int, string>.Success(10);
> var r2 = r1.Map(mapFunc);
> 
> // r2 : Result<string, string>
> // 成功 => "值是 10"
> ```
> 由于`mapFunc`本身返回字符串，`Map`内部会创建`Result<string, E>.Success(mapFunc(x))`。如果`mapFunc`需要产生异常或失败结果，是做不到的（只能直接抛出异常，但这违背了Result模式的初衷）。
> ### Bind
> 成功时返回另一个Result (T → Result<U,E>)
> ```csharp
> // bindFunc:  int => Result<string,string>
> Result<string,string> bindFunc(int x)
> {
>   if (x > 5)
>     return Result<string,string>.Success($"值是 {x}");
>   else
>     return Result<string,string>.Failure("x <= 5");
> }
> 
> var r3 = Result<int,string>.Success(10);
> var r4 = r3.Bind(bindFunc);
> 
> // r4 : Result<string,string>
> // 成功 => "值是 10"
> ```
> `bindFunc`包含直接产生"成功或失败"的逻辑。`Bind`的工作方式是"如果输入成功则调用`bindFunc`并返回其结果（成功或失败）"，"如果输入失败则保持现有失败状态"。

- **MapError**: 只修改错误信息。
  ```csharp
  var r1 = Result<int, string>.Failure("初始错误");
  var r2 = r1.MapError(e => $"自定义: {e}");
  
  Assert.IsTrue(r2.IsFailure);
  Assert.AreEqual("自定义: 初始错误", r2.Error);
  
  var r3 = Result<int, string>.Success(10);
  var r4 = r3.MapError(e => $"自定义: {e}");
  
  Assert.IsTrue(r4.IsSuccess);
  Assert.AreEqual(10, r4.Value);
  ```
- **Tap**: 成功时执行副作用，不改变结果。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Tap(x => Debug.Log($"值 = {x}"));
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(10, r2.Value);
  
  var r3 = Result<int, string>.Failure("初始失败");
  var r4 = r3.Tap(x => Debug.Log($"值 = {x}"));  // 不会执行
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("初始失败", r4.Error);
  ```
- **Ensure**: "如果成功但不满足条件 => 变为失败(error)"。
  ```csharp
  var r1 = Result<int, string>.Success(15);
  var r2 = r1.Ensure(x => x > 10, "值太小");
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(15, r2.Value);
  
  var r3 = Result<int, string>.Success(5);
  var r4 = r3.Ensure(x => x > 10, "值太小");
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("值太小", r4.Error);
  ```
- **TapError**、**Check**、**EnsureWith**、**GetValueOrDefault**（1.7.0）：`TapError`在失败时执行副作用（`Tap`的镜像）。`Check`执行一个返回`Result`的步骤并保留原来的值，该步骤失败时以它的错误失败。`EnsureWith`是由值构造错误的`Ensure`，只在条件不满足时构造（它是单独的名字而不是`Ensure`的重载，所以错误类型本身是委托时也不会产生歧义）。`GetValueOrDefault`返回值，失败时返回传入的默认值。
  ```csharp
  var failed = Result<int, string>.Failure("not found");
  var logged = failed.TapError(e => Debug.LogWarning(e)); // 记录"not found"，返回`failed`

  var id = Result<int, string>.Success(7);
  var checkedId = id.Check(x => Save(x));               // Save返回Result<Unit, string>；保留7，或以它的错误失败

  var big = Result<int, string>.Success(5)
      .EnsureWith(x => x > 10, x => $"{x} is too small"); // 消息只在失败时构造
  Assert.AreEqual("5 is too small", big.Error);

  Assert.AreEqual(0, failed.GetValueOrDefault());       // 值，或 default(T) / 传入的默认值
  Assert.AreEqual(-1, failed.GetValueOrDefault(-1));
  ```
- **Match**: 将`Result<T,E>`转换为单一结果:
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var result1 = r1.Match(
      onSuccess: val => $"值 = {val}",
      onFailure: err => $"错误 = {err}"
  );
  
  Assert.AreEqual("值 = 10", result1);
  
  var r2 = Result<int, string>.Failure("初始失败");
  var result2 = r2.Match(
      onSuccess: val => $"值 = {val}",
      onFailure: err => $"错误 = {err}"
  );
  
  Assert.AreEqual("错误 = 初始失败", result2);
  ```
- **Finally**: "链式终止"，提供最终处理函数。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var finalString1 = r1.Finally(res =>
  {
      // 执行副作用
      return res.IsSuccess ? "成功" : $"失败({res.Error})";
  });
  
  Assert.AreEqual("成功", finalString1);
  
  var r2 = Result<int, string>.Failure("初始失败");
  var finalString2 = r2.Finally(res =>
  {
      // 执行副作用
      return res.IsSuccess ? "成功" : $"失败({res.Error})";
  });
  
  Assert.AreEqual("失败(初始失败)", finalString2);
  ```
- **Or**: 如果当前Result是失败，提供一个备用的Result<T,E>。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = Result<int, string>.Success(20);
  var result1 = r1.Or(r2);
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);  // 原始成功值
  
  var r3 = Result<int, string>.Failure("第一个错误");
  var r4 = Result<int, string>.Success(30);
  var result2 = r3.Or(r4);
  
  Assert.IsTrue(result2.IsSuccess);
  Assert.AreEqual(30, result2.Value);  // 备用值
  
  var r5 = Result<int, string>.Failure("第一个错误");
  var r6 = Result<int, string>.Failure("第二个错误");
  var result3 = r5.Or(r6);
  
  Assert.IsTrue(result3.IsFailure);
  Assert.AreEqual("第二个错误", result3.Error);  // 备用错误
  ```
- **OrElse**: 如果当前Result是失败，通过函数提供一个备用的Result<T,E>。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var result1 = r1.OrElse(() => Result<int, string>.Success(100));
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);  // 原始值
  
  var r2 = Result<int, string>.Failure("错误");
  var result2 = r2.OrElse(() => Result<int, string>.Success(100));
  
  Assert.IsTrue(result2.IsSuccess);
  Assert.AreEqual(100, result2.Value);  // 备用值
  
  // 备用函数只在需要时执行
  var r3 = Result<int, string>.Success(10);
  var executionCount = 0;
  var result3 = r3.OrElse(() => 
  {
      executionCount++;
      return Result<int, string>.Success(100);
  });
  
  Assert.AreEqual(0, executionCount);  // 未执行
  Assert.AreEqual(10, result3.Value);
  ```

> 如果定义了`NOPE_UNITASK`/`NOPE_AWAITABLE`，所有这些方法都有**同步→异步**或**异步→异步**的变体。

## 5) 输出与解构

`ToString()`会给出状态和值，因此`Debug.Log(result)`和字符串插值都能输出可读的文本，调试器也显示同样的文本（`[DebuggerDisplay]`）。

```csharp
Debug.Log(Result<int, string>.Success(42));                // Success(42)
Debug.Log(Result<int, string>.Failure("not enough gold")); // Failure(not enough gold)
Debug.Log(default(Result<int, string>));                   // Failure(null)
Debug.Log(Maybe<int>.From(42));                            // Some(42)
Debug.Log(Maybe<int>.None);                                // None
Debug.Log(Result<Unit, string>.Success(Unit.Value));       // Success(())
```

`default(Result<T, E>)`是失败，因此对引用类型的错误会输出`Failure(null)`。数字等`IFormattable`值按固定区域性（invariant culture）输出（在任何机器上都是`Success(1.5)`），字符串不带引号输出。

`Deconstruct`把Result分解为`(isSuccess, value, error)`，把Maybe分解为`(hasValue, value)`。不存在的一侧为`default`，并且不会抛出异常。与其余API一样，它是各类型所在命名空间中的扩展方法。如果项目已经为这些类型声明了`Deconstruct`，编译器会调用先找到的那个。它从调用处向外搜索，在每一层先看该命名空间自身的类型，再看该块的`using`。因此，项目的方法若声明在调用处所在的命名空间中，就会调用它。若声明在外层命名空间中，而NOPE的命名空间是在文件顶部导入的，结果也一样。放在`namespace`块内的NOPE命名空间`using`会先于外层命名空间和文件级`using`被搜索，因此在那里调用的是NOPE的方法。同一层的两个`using`会使调用产生歧义（CS0121）。使用位置模式可以不借助委托来处理Result（C# 9，Unity 2022.3及以上）：

```csharp
using NOPE.Runtime.Core.Maybe;   // Maybe<T>的Deconstruct
using NOPE.Runtime.Core.Result;  // Result<T, E>的Deconstruct

var (ok, value, error) = LoadConfig();

switch (LoadConfig())
{
    case (true, var config, _): Apply(config); break;
    case (false, _, var reason): Report(reason); break;
}

if (FindPlayer() is (true, var player)) Follow(player);
```

## 6) 需要上下文的管道

读取局部变量或参数的 lambda 会捕获它们。这样一来，C# 在构建管道的方法**每次被调用时**都会分配一个闭包对象和新的委托。在下面这样的购买管道中，这在 Unity 6000.0.85f2 的 IL2CPP 和 Mono 播放器以及 Unity 7000.0.0a23（alpha 版）的 IL2CPP 播放器上为每次调用 485～487 B，在 Unity 7000.0.0a23（alpha 版）的 CoreCLR 播放器上为 32 B（macOS arm64；见下表）。CSharpFunctionalExtensions 也以同样的方式捕获（[捕获的 lambda](performance.md#同步管道)）。

状态传递（state-passing）重载把这个上下文作为参数接收。在回调之前以 `state` 传入，每个回调都会把它作为最后一个参数收到。给 lambda 加上 `static`，意外捕获时编译器就会拒绝（C# 9，Unity 2022.3 及以上）。

```csharp
// 捕获 player 和 shop：每次调用一个闭包对象和三个委托。
Result<int, GameError> Buy(Player player, Shop shop, int id) =>
    FindItem(shop, id)
        .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
        .Ensure(item => item.Price <= player.Gold, GameError.InsufficientGold)
        .Bind(item => shop.Reserve(item))
        .Map(receipt => receipt.Paid);

// 同一管道改用 state：没有捕获，也没有分配。
Result<int, GameError> Buy(Player player, Shop shop, int id) =>
    FindItem(shop, id)
        .Ensure(player, static (item, p) => item.RequiredLevel <= p.Level, GameError.LevelTooLow)
        .Ensure(player, static (item, p) => item.Price <= p.Gold, GameError.InsufficientGold)
        .Bind(shop, static (item, s) => s.Reserve(item))
        .Map(static receipt => receipt.Paid);
```

某一步需要多个值时，传一个元组：`.Ensure((player, shop), static (item, s) => item.Price <= s.player.Gold - s.shop.Tax, GameError.InsufficientGold)`。元组只会被复制，不会被分配，任何结构体状态都是如此；但它每次调用时都会被复制，传给回调时还会再复制一次，所以对于较大的结构体，请传一个类，或者一个只包含几个引用的小元组。请把方法组包在 `static` lambda 中：写 `.Map(ctx, static (x, c) => Add(x, c))`，而不是 `.Map(ctx, Add)`。在 C# 11 之前（Unity 使用 C# 9 编译），方法组每次调用都会创建一个新的委托。

| 类型 | 接收 state 的方法 |
|---|---|
| `Result<T, E>` | `Map`¹, `Bind`¹, `Tap`¹, `Ensure(state, predicate, error)`¹, `Match`¹, `MapError`, `OrElse`², `Finally`, `TapError`², `Check`², `EnsureWith` |
| `Maybe<T>` | `Map`², `Bind`², `Tap`², `Where`, `Match(state, onValue, onNone)`², `ToResultWith(state, errorFactory)` |

¹ 自 1.8.0 起也可用于异步管道：配合返回任务的回调，以及在 `UniTask<Result<…>>` 或 `Awaitable<Result<…>>` 上（见下文）。

² 也可配合返回任务的回调使用：在普通接收者上，以及在 `UniTask<…>` 或 `Awaitable<…>` 上（1.8.0 之后，#238；见下文）。

每个方法的行为都与捕获了 state 的无 state 方法相同：回调在同一路径上运行、次数相同，异常原样传出。`ToResultWith` 只在 `None` 时运行工厂。

**不用闭包传递 `CancellationToken`（1.8.0）。** 接收令牌的异步步骤会像其他上下文一样捕获令牌。改为把令牌作为 state 传入：

```csharp
// 捕获 ct 和 shop：每次调用一个闭包对象和若干委托。
UniTask<Result<int, GameError>> BuyAsync(Shop shop, int id, CancellationToken ct) =>
    LoadItemAsync(id, ct)
        .Ensure(item => item.Price <= shop.Budget, GameError.InsufficientGold)
        .Bind(item => shop.ReserveAsync(item, ct))
        .Map(receipt => receipt.Paid);

// 用 state 做同样的事：什么都不捕获。
UniTask<Result<int, GameError>> BuyAsync(Shop shop, int id, CancellationToken ct) =>
    LoadItemAsync(id, ct)
        .Ensure(shop, static (item, s) => item.Price <= s.Budget, GameError.InsufficientGold)
        .Bind((shop, ct), static (item, s) => s.shop.ReserveAsync(item, s.ct))
        .Map(static receipt => receipt.Paid);
```

在普通的 `Result` 上，同样的重载接收返回任务的回调：`result.Bind(ct, static (x, ct) => SaveAsync(x, ct))`。UniTask 和 `Awaitable` 都有这些重载，每个的行为都与同一形式的无 state 异步重载相同。任务已完成时，管道不分配任何内存（[分配基线](../../../../docs/testing/allocation-baseline.md)；回归套件的场景 A5）。

**需要令牌的回退与错误上报（1.8.0 之后，#238）。** `Result` 的 `OrElse`、`TapError` 和 `Check`，以及 `Maybe` 的 `Map`、`Bind`、`Tap` 和 `Match`，可以配合返回任务的回调接收 state，在普通接收者上以及在 `UniTask<…>` 或 `Awaitable<…>` 上都可以：

```csharp
UniTask<Result<Profile, GameError>> LoadProfileAsync(Api api, int id, CancellationToken ct) =>
    api.FetchAsync(id, ct)
        .TapError((api, ct), static (error, s) => s.api.ReportAsync(error, s.ct))
        .OrElse((api, id, ct), static s => s.api.LoadCachedAsync(s.id, s.ct));
```

在任务接收者上，这七个方法只在配合返回任务的回调时接收 state；在任务接收者上接收 state 和同步回调的形式计划在 #238 中加入。

[分配测试套件](../../../../docs/testing/allocation-baseline.md#synchronous-api)断言每个状态传递重载都不分配，无论 state 是引用类型还是 `ValueTuple`：在 .NET 8 和 .NET 9 上为 0 B；在 #211 合并提交的 [CI 运行 48898215491](https://github.com/kwan3854/Unity-NOPE/actions/runs/48898215491) 的 Unity 测试作业中（Unity 2022.3.62f2、6000.0.85f2 和 6000.6.12f1 上的 Mono；6000.0.85f2 上的 IL2CPP Linux 播放器）没有分配。

它们的速度是用定位测试工具在一台工作站的四个播放器上测量的：这是 macOS arm64（Apple M4 Max）上的本地运行，而不是 CI，于 2026-12-11 使用 PR #211 的 head 4bde728 上的 NOPE 测得。管道是 70 % 成功的购买管道；每个时间是测试工具完整列表运行一次中的最小值（[报告](../../../../docs/design/experiments/positioning/results/issue81-players/README.md#results)）。[基准测试页面](performance.md)还没有测量这些重载。

| 播放器 | 捕获的 lambda | `static` lambda，类的 state | `static` lambda，元组 state | `static` lambda，无上下文 |
|---|---:|---:|---:|---:|
| Unity 6000.0.85f2 IL2CPP（Release，Minimal） | 79.2 ns, 486–487 B | 19.8 ns, 0 B | 19.4 ns, 0 B | 19.7 ns |
| Unity 6000.0.85f2 Mono（剥离 Disabled） | 317.3 ns, 485–486 B | 53.7 ns, 0 B | 60.5 ns, 0 B | 53.1 ns |
| Unity 7000.0.0a23 CoreCLR（alpha 版，Minimal） | 11.7 ns, 32 B | 9.7 ns, 0 B | 9.8 ns, 0 B | 11.0 ns |
| Unity 7000.0.0a23 IL2CPP（alpha 版，Release，Minimal） | 73.0 ns, 486–487 B | 16.9 ns, 0 B | 18.7 ns, 0 B | 18.8 ns |

在 IL2CPP 上，闭包的开销取决于播放器还在运行什么：在只运行这条管道的九轮中，捕获的那一行在 Unity 6000.0.85f2 IL2CPP 播放器上为 217.8 ns，在 Unity 7000.0.0a23（alpha 版）IL2CPP 播放器上为 141.7 ns。

说明：

- **异步形式。** 自 1.8.0 起，`Result` 的 `Map`、`Bind`、`Tap`、`Ensure` 和 `Match` 在异步形式中也接收 state：接收返回任务的回调的 `Result`，以及接收同步回调或返回任务的回调的任务接收者（#105、#212）。`Match` 没有混合同步与异步回调的 state 重载。1.8.0 之后，`Result` 的 `OrElse`、`TapError` 和 `Check`，以及 `Maybe` 的 `Map`、`Bind`、`Tap` 和 `Match`，也可以配合返回任务的回调接收 state，在普通接收者和任务接收者上都可以（#238）；不过在任务接收者上，它们还不能同时接收 state 和同步回调。其他方法只在普通接收者上接收同步回调，它们的异步形式计划在 #238 中加入。其中三个方法，返回任务的回调无论是否带 `async`，与 state 一起使用时都无法编译：`Result` 的 `MapError`、`Finally`，以及 `Maybe` 的 `ToResultWith` 会报错误 CS0619“Reserved for #105”，这样它们的异步重载以后加入时，今天能编译的任何调用都不会悄悄改变行为。对这些方法，请继续使用带捕获 lambda 的异步重载，或者先 `await` 再同步继续。有一种形式没有预留：接收返回无结果任务的回调的 `Finally(state, …)` 会像无 state 的 `Finally` 一样返回该任务。
- **在 1.8.0 中变为 CS0121 的调用。** 与 state 一起传给 `Ensure`（`Bind` 仅在显式写出类型参数时）的无类型 `null`、`default` 或只抛出异常的 lambda，现在同时适用于同步和异步重载，就像不带 state 的形式已经如此。请传入带类型的委托。同时有同步和异步重载的方法组（`Ensure(context, Check, error)`）也是如此：用强制转换指明要用的那个。同时定义两个后端时，在普通 `Result` 上与 state 一起传入的 `async` lambda 同时适用于 UniTask 和 `Awaitable`（CS0121）；在任务接收者上，由接收者决定后端。1.8.0 之后，带 state 的 `OrElse`，以及带 state 并显式写出类型参数的 `Check` 和 `Maybe` 的 `Bind`，同样的形式也是 CS0121，因为它们有了异步重载（#238）；`result.OrElse(state, null)` 在 1.8.0 中可以编译。
- **新形式的自有辅助方法。** 异步 state 重载为每个后端新增了 1.7.0 未预留的十二种形式：`Result` 上接收返回任务的回调的 `Bind` 和 `Ensure`，以及 `UniTask<Result<…>>` 或 `Awaitable<Result<…>>` 上的全部五个方法。1.8.0 之后又增加了十种（#238）：普通接收者上接收返回任务的回调的 `OrElse`、`Check` 和 `Maybe` 的 `Bind`，以及任务接收者上脚注 ² 的七个方法。你的项目中可能已有其中某种形式的扩展方法，例如 `Bind(this Result<T, E> result, CancellationToken token, Func<T, CancellationToken, UniTask<Result<TNew, E>>> binder)`。C# 查找扩展方法时，从调用所在的 `namespace` 块向外逐层查找，直到文件本身：每一层先看该命名空间中声明的类型，再看该层的 `using`。第一个有适用方法的层胜出，更外层不再查找。因此，如果 `using NOPE.Runtime.Core.Result;` 位于你的 `namespace` 块内，而辅助方法的 `using` 位于文件顶部，调用会绑定到 NOPE 的重载，没有错误也没有警告，辅助方法额外做的事也不再执行。要保留你的辅助方法，请把它的 `using` 移到与 NOPE 的 `using` 相同的 `namespace` 块中，或者以静态方法调用它：`MyExtensions.Bind(result, ct, …)`。在同一个块中，参数比 NOPE 更具体的辅助方法（在 NOPE 的 `TState` 位置用 `CancellationToken`）会被调用，参数与 NOPE 相同的辅助方法会使调用产生歧义（CS0121）。在调用所在命名空间或全局命名空间中声明的辅助方法会保留其调用。
- **IL2CPP 代码体积。** 引用类型的 state 在每个方法上共享一份编译后的方法体。值类型的 state（包括元组）可能在它用到的每个方法上都有自己的一份副本。在上面的购买管道中，向已有类版本的构建再加入元组版本，节只增加了 312 B（Unity 6000.0.85f2 IL2CPP，Managed Stripping Level Minimal，macOS arm64；[定位，4.6](../../../../docs/design/positioning.md#46-code-size-and-stripping)）。
- state 位于回调之前，是第一个参数（与 R3 的 `Select(state, …)` 顺序相同）。`TState` 是最后一个类型参数，因此显式写出类型参数时，仍保持无 state 方法的顺序。
