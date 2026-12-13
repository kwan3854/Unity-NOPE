# 分析器

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../analyzers.md) · [한국어](../ko/analyzers.md) · [日本語](../ja/analyzers.md) · **中文**</sub>

包内附带两个 Roslyn 分析器（`Runtime/Analyzers/NOPE.Analyzers.dll`）。无需安装：Unity 会在引用 `NOPE.Runtime` 的程序集中运行它们，Unity 2022.3、6000.0、6000.6 和 Unity 7 alpha 都能加载。`NOPE.Runtime` 会被自动引用，所以范围是 `Assembly-CSharp` 以及 `.asmdef` 引用了 `NOPE.Runtime` 的所有程序集。不引用 `NOPE.Runtime` 的程序集不会收到任何报告，DLL 也不会被复制到播放器构建中。

| 规则 | 默认 | 报告的内容 |
|---|---|---|
| `NOPE001` | Warning | 语句丢弃了 `Result<T, E>`，失败会因此消失。结果包在 `Task`、`ValueTask`、`UniTask` 或 `Awaitable` 中时同样报告，无论是否 `await`。 |
| `NOPE002` | 关闭 | 含有 `await` 的 `try` 块后面跟着 `catch (Exception)`、`catch (SystemException)` 或不带类型的 `catch`。取消被等待的操作会抛出 `OperationCanceledException`，而这个 catch 把它当作普通失败处理。 |

```csharp
Save(data);                         // NOPE001
await SaveAsync(data);              // NOPE001
store?.Save(data);                  // NOPE001
button.onClick.AddListener(() => Save(data));   // NOPE001: 处理函数丢弃了结果

_ = Save(data);                     // 没问题：显式丢弃
return Save(data);                  // 没问题
Log(Save(data));                    // 没问题：作为参数传递
Save(data).Match(ok => 1, e => 0);  // 没问题：链的最后一个值不是 Result

try { await LoadAsync(token); }
catch (Exception e) { return e.Message; }   // NOPE002: 被取消的加载变成了失败

try { await LoadAsync(token); }
catch (Exception e) { throw new LoadException(e); }   // NOPE002: 对调用方来说也成了失败

try { await LoadAsync(token); }
catch (OperationCanceledException) { throw; }
catch (Exception e) { return e.Message; }   // 没问题

try { await LoadAsync(token); }
catch (Exception e) when (!(e is OperationCanceledException)) { return e.Message; }   // 没问题

try { await LoadAsync(token); }
catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
catch (Exception e) { return e.Message; }   // 没问题：这里有意把超时当作失败
```

**有意不报告的情况。**

- `NOPE001`：`_ = 调用`、赋值、`return`、参数，以及最后一个调用返回其他值的链（`Match`、`TryGetValue` 等）。会变成表达式树的 lambda，例如 `mock.Verify(s => s.Save())`：那里什么都不会执行，而且表达式树里的 `_ =` 无法编译。NUnit 作为测试委托接收的 lambda，例如 `Assert.Throws(() => Save())`。
- `NOPE002`：带任何 `when` 筛选器的 catch。前面已有接收调用方自身取消的子句的 catch：不带筛选器的 `catch (OperationCanceledException)`、`catch (SystemException)`、`catch (Exception)`、`catch`，或带有对该取消为真的筛选器的同类子句。这样的筛选器是 `e is OperationCanceledException`、UniTask 的 `e.IsOperationCanceledException()`、`token.IsCancellationRequested`（任何令牌皆可：`source.Token`、`GetToken()`）、`e.CancellationToken == token` 或 `e.CancellationToken.Equals(token)`（与 `CancellationToken.None` 或 `default` 的比较除外：没有任何源会取消它们）、包含其中之一的 `||`，或连接两个的 `&&`；这是区分自身取消与超时的常见写法。重新抛出的 catch 块（`throw;`、`throw e;`、抛出 `OperationCanceledException`、`ExceptionDispatchInfo.Capture(e).Throw()`，也包括块内 `try`/`finally` 中的抛出）；检查取消的 catch 块（`OperationCanceledException`、`IsCancellationRequested`、`ThrowIfCancellationRequested`、UniTask 的 `IsOperationCanceledException()`、`task.IsCanceled`、`TaskStatus.Canceled`、`UniTaskStatus.Canceled`、UniTask 的 `status.IsCanceled()`）。自身没有 `await` 的 `try` 块，或其 await 只有 UniTask 的 `SuppressCancellationThrow()`（它把取消作为值返回）、或只位于留住取消的内层 `try` 中的 `try` 块：内层 `try` 的某个子句接收取消，且该子句和它之前可能捕获取消的子句都不重新抛出、也不检查取消时，取消就留在那里（之前的 `catch (IOException) { throw; }` 不算）。更窄的 catch，例如 `catch (IOException)`。

**已知的局限。**

- 任务一旦被当作不带值的任务使用，`NOPE001` 就看不到结果了：`Task t = SaveAsync(); await t;`、方法 `Task Run() => SaveAsync();`、`Func<Task> f = () => SaveAsync();`、`await SaveUniTask().AsUniTask();`。它也不查看其他值的内部：元组、数组、`Task.WhenAll(...)`、`SuppressCancellationThrow()`、`Maybe<Result<T, E>>`。`Maybe<T>` 和其他库的结果类型不在范围内。
- 对于结果任务，`NOPE001` 会报告 `await Task.WhenAny(a, b);`，因为这条语句丢弃了最先完成的任务。如果之后会读取这些任务，请写成 `_ = await Task.WhenAny(a, b);`。
- `NOPE001` 看不到通过函数指针（`delegate*<Result<T, E>>`，unsafe 代码）进行的调用：分析器所基于的 Roslyn 3.8 没有表示这种调用的 operation。
- `NOPE002` 不判断条件：`if (e is IOException) throw;` 算作重新抛出，但取消不会通过这个 `if`。看起来一样的 `return e is IOException ? 0 : throw e;` 会把每个取消都传出去。要区分两者，就得针对取消计算条件，而这条规则不这样做。
- `NOPE002` 不知道哪个令牌属于调用方。在 `catch (OperationCanceledException) when (token.IsCancellationRequested)` 之后，其他令牌的取消会到达捕获所有异常的 catch，而不会被报告；对经由链接令牌源（linked token source）传来的取消，`when (e.CancellationToken == token)` 为假。它也不检查筛选器比较的是哪个异常的令牌：`when (other.CancellationToken == token)` 中的 `other` 即使不是所捕获的异常，也同样算数。
- 对于它读不懂的筛选器，`NOPE002` 会像在对调用方取消为假的筛选器（`when (!token.IsCancellationRequested)`，处理超时的子句）之后一样，报告其后捕获所有异常的 catch：`when (IsMine(e))`、`when (token.IsCancellationRequested == true)`、`when (Equals(e.CancellationToken, token))`、`when (e.CancellationToken.Equals((object)token))`。如果这样的筛选器确实接收调用方的取消，请在该处抑制报告。

**严重级别。** `NOPE001` 是警告：Unity 控制台会显示它，它本身不会让编译停止。

> **如果你的项目把警告视为错误，那么被忽略的结果现在会让编译失败。** `csc.rsp` 中有 `-warnaserror+`，或者 `.globalconfig` 提高了所有分析器诊断的级别（`dotnet_analyzer_diagnostic.severity = error`）时，就是这种情况。请处理结果、用 `_ =` 丢弃它，或用一行把规则降到 `Info`。

在 ruleset（`Assets/Default.ruleset`）中，这一行是 `<Rule Id="NOPE001" Action="Info" />`：

```xml
<?xml version="1.0" encoding="utf-8"?>
<RuleSet Name="NOPE" ToolsVersion="15.0">
  <Rules AnalyzerId="NOPE.Analyzers" RuleNamespace="NOPE.Analyzers">
    <Rule Id="NOPE001" Action="Info" />
  </Rules>
</RuleSet>
```

在 `.globalconfig`（`Assets/Default.globalconfig`）中，这一行是 `dotnet_diagnostic.NOPE001.severity = suggestion`：

```ini
is_global = true
dotnet_diagnostic.NOPE001.severity = suggestion
```

`.globalconfig` 这一行需要 Roslyn 3.11 或更新的编译器：从这个版本起，指名规则的行优先于 `dotnet_analyzer_diagnostic.severity`。CI 测试的每个 Unity 版本都带有这样的编译器：Unity 2022.3.62f2 和 6000.0.85f2 带 Roslyn 4.3.1，6000.6.12f1 带 4.10.0，Unity 7 alpha 带 5.6.0。在 Roslyn 3.8 或 3.9 上，针对所有分析器的那一行优先，被忽略的结果仍是错误；这时请使用 ruleset 中的那一行，或 `csc.rsp` 中的 `-nowarn:NOPE001`。这两种方式、`dotnet_analyzer_diagnostic.category-NOPE.severity` 以及下面的逐处抑制在所有编译器上都有效。

`NOPE002` 默认关闭。打开后，它会报告 `Assembly-CSharp` 和所有引用 NOPE 的程序集中 `await` 之后的每个 `catch (Exception)`，所以由需要它的项目自行打开：在 ruleset 中写 `<Rule Id="NOPE002" Action="Warning" />`，或在 `.globalconfig` 中写 `dotnet_diagnostic.NOPE002.severity = warning`。只有指名 `NOPE002` 的那一行才会打开它。`-warnaserror+`、`dotnet_analyzer_diagnostic.severity` 和 `dotnet_analyzer_diagnostic.category-<名称>.severity` 无论设成什么值都不会打开它。

- `Assets/Default.ruleset` 作用于项目的所有程序集。放在 `.asmdef` 旁边的 `.ruleset` 文件作用于该程序集，并在该程序集中取代 `Default.ruleset`。
- `Assets/Default.globalconfig` 同样作用于所有程序集，`.asmdef` 旁边的 `.globalconfig` 会在该程序集中取代它。ruleset 不会取代 `.globalconfig`，所以一条规则只写在两个文件中的一个里。`Assets/Default.globalconfig` 是在 Unity 6000.0 和 Unity 7 alpha 上测得的，在 Unity 2022.3 上未经验证；CI 在 2022.3 上验证的是 `.asmdef` 旁边的 `.globalconfig`。
- `Action` 可以是 `Error`、`Warning`、`Info`、`Hidden` 或 `None`（关闭）。`.globalconfig` 中的值是 `error`、`warning`、`suggestion`、`silent` 和 `none`。
- 两条规则的类别都是 `NOPE`。`dotnet_analyzer_diagnostic.category-NOPE.severity` 设置 `NOPE001`；针对其他类别的行不会影响这两条规则。
- 在用 `-warnaserror+` 编译的程序集中，同一个 `csc.rsp` 里的 `-warnaserror-:NOPE001` 让 `NOPE001` 保持为警告。`-warnaserror+:NOPE002` 指名了规则，所以会把它作为错误打开。

**只抑制一处。** 用 `#pragma warning disable NOPE001` 包住相关行，或在成员上加 `[SuppressMessage("NOPE", "NOPE001")]`。`csc.rsp` 中的 `-nowarn:NOPE001` 会在该程序集中关闭这条规则。
