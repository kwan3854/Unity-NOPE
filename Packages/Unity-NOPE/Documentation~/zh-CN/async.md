# 异步支持

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../async.md) · [한국어](../ko/async.md) · [日本語](../ja/async.md) · **中文**</sub>

## NOPE_UNITASK 与 NOPE_AWAITABLE

如果定义了**`NOPE_UNITASK`**，我们会为Map/Bind等方法添加`UniTask<Result<T,E>>` / `UniTask<Maybe<T>>`重载。  
如果定义了**`NOPE_AWAITABLE`**(Unity6+)，我们会添加`Awaitable<Result<T,E>>` / `Awaitable<Maybe<T>>`重载。

脚本定义符号是按构建目标分别保存的（Player Settings → *Other Settings* → *Scripting Define Symbols*）。在 Standalone 上定义了 `NOPE_UNITASK` 的项目，切换到 Android 后会失去异步重载，构建会因异步调用处的编译错误而停止。请为你发布的每个构建目标都定义该符号（[K-1](../../../../docs/design/03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)）。如果其他构建目标定义了某个符号而当前构建目标没有，编辑器会发出警告（[定义符号](getting-started.md#定义符号)）。

## 同时定义两个符号

支持同时定义`NOPE_UNITASK`和`NOPE_AWAITABLE`。此时许多异步重载会各有两个，一个用于`UniTask`，一个用于`Awaitable`，而`async` lambda本身没有返回类型。如果调用中没有其他部分确定后端，C#就无法选择，并报告CS0121（"The call is ambiguous"）。把`async` lambda传给以下方法时会出现这种情况:

- 普通（非任务）`Result<T, E>`或`Maybe<T>`上的方法（`Map`、`Bind`、`Tap`、`Match`等），
- 普通（非任务）序列上的方法（使用异步谓词的`TryFirst` / `TryLast`，使用异步选择器的`Choose`），
- 静态工厂方法：`Result.Of`、`Result.SuccessIf`、`Result.FailureIf`。

在任务（`UniTask`或`Awaitable`）上调用时，后端已经确定，所以`async` lambda照常编译：`uniTaskResult.Map(async x => await LoadAsync(x))`绑定到`UniTask`重载。

同时定义两个符号时各种参数绑定到哪里（#159）。用Unity 6000.0.85f2（Roslyn 4.3.1）和C# 9的.NET SDK的编译器测得，两者的消息相同；Unity 7 alpha的编译器（7000.0.0a23，Roslyn 5.6.0）在C# 9和默认的C# 14下也报告了相同的37处（在1.7.0加入`TapError`和`Check`之前测得，新增的2处形式相同）。[`Assets/Tests/BothDefines/BothDefinesCallSites.cs`](../../../../Assets/Tests/BothDefines/BothDefinesCallSites.cs)包含此表各行和各接收者上每个接受回调的异步运算符系列的598个调用：能编译的559个各自固定了所绑定的重载，其余39个报CS0121。CI会编译它并检查这两者:

| 参数 | 普通`Result<T, E>`、`Maybe<T>`、序列或静态工厂方法 | `UniTask<Result<T, E>>`、`UniTask<Maybe<T>>`等 | `Awaitable<Result<T, E>>`、`Awaitable<Maybe<T>>`等 |
|---|---|---|---|
| `async x => ...` | **CS0121** | `UniTask`重载 | `Awaitable`重载 |
| 方法组`LoadAsync` | `LoadAsync`返回的那一种 | `UniTask`重载 ¹ | `Awaitable`重载 ¹ |
| 不带`async`、返回任务的lambda `x => LoadAsync(x)` | lambda返回的那一种 | `UniTask`重载 ¹ | `Awaitable`重载 ¹ |
| 同步lambda `x => x + 1` | 同步重载 | `UniTask`重载 | `Awaitable`重载 |

¹ 返回与接收者相同的那一种时。返回另一种的回调无论定义一个还是两个符号都不会有歧义，但也不会绑定到异步重载：`uniTaskResult.Map(x => LoadAwaitable(x))`绑定到同步`Map`并返回`UniTask<Result<Awaitable<T>, E>>`，`uniTaskResult.Tap(x => SaveAwaitable(x))`绑定到`Tap(Action<T>)`且不会await该`Awaitable`，`Bind`则无法编译。此脚注中的调用只测量过一次（56个绑定到同步重载，84个无法编译），不在调用文件中，CI不检查它们。

有两个回调时（`Match`、`SelectMany`），如果另一个回调是同步的，或同样是未指定类型的`async` lambda，那么只要有一个`async` lambda就足够：`result.Match(async x => await LoadAsync(x), e => "")`同样报CS0121。如果另一个回调已经指明了一种（方法组，或不带`async`而返回任务的lambda），调用就绑定到那一种并能编译：有`UniTask<string> FallbackAsync(string error)`时，`result.Match(async x => await LoadAsync(x), FallbackAsync)`绑定到`UniTask`。CS0121会列出两个候选，例如:

```
error CS0121: The call is ambiguous between the following methods or properties: 'ResultExtensions.Map<TOriginal, TNew, E>(Result<TOriginal, E>, Func<TOriginal, UniTask<TNew>>)' and 'ResultExtensions.Map<TOriginal, TNew, E>(Result<TOriginal, E>, Func<TOriginal, Awaitable<TNew>>)'
```

在有歧义的情况下，用以下任一方式告诉编译器返回类型:

```csharp
result.Map(async x => await LoadAsync(x));             // 同时定义两个符号时报CS0121

result.Map(x => LoadAsync(x));                         // OK：lambda返回UniTask<T>（或Awaitable<T>）
result.Map(LoadAsync);                                 // OK：方法组
result.Map((Func<int, UniTask<string>>)(async x =>     // OK：显式委托类型
    await LoadAsync(x)));
Func<int, UniTask<string>> load = async x => await LoadAsync(x);
result.Map(load);                                      // OK：带类型的局部变量（或局部函数）
```

只定义其中一个符号时，`async` lambda照常工作。NOPE不会自动为你定义`NOPE_AWAITABLE`。

## 同步 ↔ 异步桥接

```csharp
// 同步结果 + 异步绑定函数
public static async UniTask<Result<TNew>> Bind<T,TNew>(
   this Result<T> result,
   Func<T, UniTask<Result<TNew>>> asyncBinder);

public static async Awaitable<Result<TNew>> Bind<T,TNew>(
   this Result<T> result,
   Func<T, Awaitable<Result<TNew>>> asyncBinder);
```

这样你可以无缝地将同步步骤链接到异步步骤。类似地，我们也提供了**异步结果 + 同步转换**的重载。

`Result` 的 `Map`、`Bind`、`Tap`、`Ensure` 和 `Match` 在这些形式中也接收 state，因此需要上下文的步骤（包括 `CancellationToken`）可以不用闭包传入它：[需要上下文的管道](result.md#6-需要上下文的管道)。`Result` 的 `OrElse`、`TapError` 和 `Check`，以及 `Maybe` 的 `Map`、`Bind`、`Tap` 和 `Match`，可以配合返回任务的回调接收 state，在普通接收者和任务接收者上都可以。

## 主线程之外的错误处理器（NOPE_AWAITABLE）

NOPE不会替你切换线程。在`NOPE_AWAITABLE`下，回调返回`Awaitable`的`*Safe`方法和`Result.Of`的错误处理器在以下位置运行（#196）:

| 方法 | 错误处理器运行的位置 |
|---|---|
| `MapSafe`、`BindSafe` | 开始调用的线程种类（主线程或后台线程）。对于尚未完成的`Awaitable<Result>`接收者，是接收者恢复调用的线程种类 |
| `TapSafe`、`Result.Of` | 回调的`Awaitable`完成的位置。工作线程完成`AwaitableCompletionSource`时，就是该工作线程 |

两种情况下，`await`之后的代码都在开始调用的线程种类上运行。大部分Unity API只能在主线程上调用，在其他线程上会抛出`UnityException`。因此不要在`TapSafe`或`Result.Of`的处理器中使用Unity，请在`await`之后使用:

```csharp
// LoadOnWorker返回一个可能由工作线程完成的Awaitable<string>。
var text = await Result.Of(LoadOnWorker, ex => ex.Message);   // 处理器可能在该工作线程上运行
var shown = text.TapError(error => label.text = error);        // 如果调用是在主线程上开始的，这里又回到主线程
```

或者把回调写成`async`方法。这样Unity会在调用回调的线程种类上运行处理器。

```csharp
Func<Awaitable<string>> load = async () => await LoadOnWorker();
var text = await Result.Of(load, ex => { label.text = ex.Message; return ex.Message; });
```

在`NOPE_UNITASK`下，每个处理器都在所等待的任务完成的位置运行（[回到主线程](when-cfe-is-better.md#你依赖于回到主线程)）。每个重载的规则：[行为契约 A6a](../../../../docs/testing/behavior-contract.md#asynchronous-overloads)。

## 取消：失败还是取消

`Result.Of`、`MapSafe`、`BindSafe` 和 `TapSafe` 会把回调抛出的每个异常都变成失败，`OperationCanceledException` 也不例外：被销毁对象的令牌取消下载时，管道会带着一个失败继续往下走，错误处理器必须自己分辨这是取消还是真正的错误。

要把两者分开，请把 `CatchPolicy.PropagateCancellation` 作为最后一个参数传入：

```csharp
UniTask<Result<Profile, GameError>> LoadAsync(int id, CancellationToken ct) =>
    Result.Of(() => DownloadAsync(id, ct), static _ => GameError.Server, CatchPolicy.PropagateCancellation);
```

- 回调的取消会离开这次调用。同步重载重新抛出该异常；异步重载返回一个已取消的任务，和 `Map`、`Bind` 一样。此时不会调用错误处理器。
- 其他异常仍然经过错误处理器变成失败。
- 取消指任何 `OperationCanceledException`，也包括 `TaskCanceledException` 这样的派生类型，不看它的令牌。
- `CatchPolicy.IncludeCancellation` 就是不带策略的重载的行为，所以现有代码的行为不变。

这四个方法的每个重载都有这种形式：同步和异步，UniTask 和 `Awaitable`。

**从 `SuppressCancellationThrow()` 到 `Maybe`（UniTask）。** UniTask 的 `SuppressCancellationThrow()` 不抛出异常，而是返回 `(bool IsCanceled, T Result)`。`ToMaybe()` 把它变成 `Maybe<T>`：任务被取消时是 `None`，否则是结果。

```csharp
Maybe<Profile> profile = await DownloadAsync(id, ct).SuppressCancellationThrow().ToMaybe();
```

结果为 `null` 时也是 `None`，和 `Maybe<T>.From(null)` 一样，所以 `ToMaybe()` 无法区分被取消的任务和以 `null` 完成的任务。需要区分时，请自己读取 `IsCanceled`。

## 异常：每次失败一个实例

任务出错时，它的 `async` 方法或 NOPE 的异步运算符会用 `ExceptionDispatchInfo` 捕获异常，await 该任务时会重新抛出它。在 IL2CPP 上，同一个实例每被这样重新抛出一次，它的堆栈跟踪就会变长，没有上限。不要把一个异常放在字段里、每次失败都抛出它：请为每次失败新建一个，或者用 `Result<T, E>` 返回错误值。数字见[性能](performance.md#在-il2cpp-上重复使用同一个异常实例)。
