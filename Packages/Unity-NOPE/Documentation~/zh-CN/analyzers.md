# 分析器

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../analyzers.md) · [한국어](../ko/analyzers.md) · [日本語](../ja/analyzers.md) · **中文**</sub>

包内附带八个 Roslyn 分析器（`Runtime/Analyzers/NOPE.Analyzers.dll`）。无需安装：Unity 会在引用 `NOPE.Runtime` 的程序集中运行它们，Unity 2022.3、6000.0、6000.6 和 Unity 7 alpha 都能加载。`NOPE.Runtime` 会被自动引用，所以范围是 `Assembly-CSharp` 以及 `.asmdef` 引用了 `NOPE.Runtime` 的所有程序集。不引用 `NOPE.Runtime` 的程序集不会收到任何报告，DLL 也不会被复制到播放器构建中。`NOPE003`、`NOPE004` 和 `NOPE005` 附带供 IDE 使用的代码修复，见文末的 **代码修复**。

| 规则 | 默认 | 报告的内容 |
|---|---|---|
| `NOPE001` | Warning | 语句丢弃了 `Result<T, E>`，失败会因此消失。结果包在 `Task`、`ValueTask`、`UniTask` 或 `Awaitable` 中时同样报告，无论是否 `await`。 |
| `NOPE002` | 关闭 | 含有 `await` 的 `try` 块后面跟着 `catch (Exception)`、`catch (SystemException)` 或不带类型的 `catch`。取消被等待的操作会抛出 `OperationCanceledException`，而这个 catch 把它当作普通失败处理。 |
| `NOPE003` | 关闭 | 在可能抛出异常的地方读取 `Value` 或 `Error`：来自调用或 `await` 的 `Result<T, E>` 或 `Maybe<T>`，有路径未经检查就读取其 `Value`；或者在状态必然不对的地方读取（`if (r.IsFailure)` 之后的 `Value`）。 |
| `NOPE004` | 关闭 | 传给 NOPE 运算符的 lambda 捕获了局部变量、参数或 `this`，而该运算符有一个把 state 传给 lambda 的重载。捕获的写法每次调用都会分配一个闭包和一个委托；改用[传递 state 的重载](result.md#6-需要上下文的管道)，lambda 就什么也不捕获。 |
| `NOPE005` | 关闭 | `x` 是 `UnityEngine.Object`（`GameObject`、组件、资源）时的 `Maybe<T>.From(x)`，或把 `x` 转换为 `Maybe<T>`。已销毁的对象在 C# 中不是 `null`，所以 `Maybe` 会把它当作值保留。[`Maybe<T>.FromAlive`](maybe.md#5-unity-对象存活检查已销毁的对象) 会把它变成 `None`。编辑器中缺失组件的 `GetComponent<T>()` 也一样：它返回一个在 C# 中不是 `null` 的占位对象，所以对它的 `From` 在播放模式下有值，在播放器中没有值。 |
| `NOPE006` | 关闭 | 被 NOPE 方法当作同步回调接收的 `async` lambda。作为 `Action` 接收时，它以 `async void` 运行：lambda 结束前链就继续往下走，lambda 中的异常会进入同步上下文。作为 `Func` 接收时，它的任务会进入返回值（`Map` 返回 `Result<Task<X>, E>`），没有人 await 它。这发生在没有合适的异步重载时，例如在既没有 `NOPE_UNITASK` 也没有 `NOPE_AWAITABLE` 的项目中。 |
| `NOPE007` | 关闭 | `default(Result<T, E>)` 或 `new Result<T, E>()`。这个值是一个错误为 `default(E)`（引用类型为 `null`）的失败，而没有任何代码选择这个结果。 |
| `NOPE008` | 关闭 | `Success(null)`、`Failure(null)`，或被转换为 `Result<T, E>` 的常量 `null`。运行时不检查这些参数，所以读取 `Value` 或 `Error` 的代码会得到 `null`。 |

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

var level = await LoadLevelAsync(id);
Show(level.Value);                  // NOPE003: 加载失败时这里会抛出异常
Show(Load(id).Value);               // NOPE003
if (level.IsFailure) Log(level.Value);      // NOPE003: 这里它是失败

if (level.IsFailure) return;
Show(level.Value);                  // 没问题：每条路径都检查过
Show(found.HasValue ? found.Value : fallback);       // 没问题
if (Find(id).TryGetValue(out var item)) Show(item);  // 没问题：根本没有读取

Show(Load(id).Map(x => x + bonus));                  // NOPE004: 捕获了 'bonus'
Show(Load(id).Ensure(x => x <= player.Level, err));  // NOPE004: 捕获了 'player'
Show(Load(id).Map(bonus, static (x, b) => x + b));   // 没问题：传了 state
Show(Load(id).Map(x => x + 1));                      // 没问题：什么也没捕获

Show(Maybe<Texture2D>.From(icon));                   // NOPE005: 已销毁的 icon 也成了值
Maybe<Transform> anchor = transform;                 // NOPE005: 转换也一样
Show(Maybe<Texture2D>.FromAlive(icon));              // 没问题：已销毁的 icon 是 None

// 在既没有 NOPE_UNITASK 也没有 NOPE_AWAITABLE 的项目中：
Save(data).Tap(async x => await UploadAsync(x));     // NOPE006：async void，链不会等待它
Load(id).Map(async x => await ScoreAsync(x));        // NOPE006：一个没人 await 的 Result<Task<int>, E>
Load(id).Tap(new Action<int>(async x => await UploadAsync(x)));   // 在每个构建中都是 NOPE006

// 有 NOPE_UNITASK 或 NOPE_AWAITABLE 时，上面两行会进入 NOPE 的异步重载，由它 await 这个 lambda：没问题
await Load(id).Match(async x => await ShowAsync(x), async e => await LogAsync(e));   // 没问题：Match 返回这个任务

return default(Result<Level, string>);       // NOPE007：错误为 null 的失败
return new Result<Level, string>();          // NOPE007
Result<Level, string> level = default;       // 没问题：default 字面量，读取前已赋值

return Result<Level, string>.Failure(null);  // NOPE008：读取 Error 的代码得到 null
return null;                                 // NOPE008，在返回 Result<int, string> 的方法中
return Result<int?, string>.Success(null);   // 没问题：类型表明 null 是有意的
```

**有意不报告的情况。**

- `NOPE001`：`_ = 调用`、赋值、`return`、参数，以及最后一个调用返回其他值的链（`Match`、`TryGetValue` 等）。会变成表达式树的 lambda，例如 `mock.Verify(s => s.Save())`：那里什么都不会执行，而且表达式树里的 `_ =` 无法编译。NUnit 作为测试委托接收的 lambda，例如 `Assert.Throws(() => Save())`。
- `NOPE002`：带任何 `when` 筛选器的 catch。前面已有接收调用方自身取消的子句的 catch：不带筛选器的 `catch (OperationCanceledException)`、`catch (SystemException)`、`catch (Exception)`、`catch`，或带有对该取消为真的筛选器的同类子句。这样的筛选器是 `e is OperationCanceledException`、UniTask 的 `e.IsOperationCanceledException()`、`token.IsCancellationRequested`（任何令牌皆可：`source.Token`、`GetToken()`）、`e.CancellationToken == token` 或 `e.CancellationToken.Equals(token)`（与 `CancellationToken.None` 或 `default` 的比较除外：没有任何源会取消它们）、包含其中之一的 `||`，或连接两个的 `&&`；这是区分自身取消与超时的常见写法。重新抛出的 catch 块（`throw;`、`throw e;`、抛出 `OperationCanceledException`、`ExceptionDispatchInfo.Capture(e).Throw()`，也包括块内 `try`/`finally` 中的抛出）；检查取消的 catch 块（`OperationCanceledException`、`IsCancellationRequested`、`ThrowIfCancellationRequested`、UniTask 的 `IsOperationCanceledException()`、`task.IsCanceled`、`TaskStatus.Canceled`、`UniTaskStatus.Canceled`、UniTask 的 `status.IsCanceled()`）。自身没有 `await` 的 `try` 块，或其 await 只有 UniTask 的 `SuppressCancellationThrow()`（它把取消作为值返回）、或只位于留住取消的内层 `try` 中的 `try` 块：内层 `try` 的某个子句接收取消，且该子句和它之前可能捕获取消的子句都不重新抛出、也不检查取消时，取消就留在那里（之前的 `catch (IOException) { throw; }` 不算）。更窄的 catch，例如 `catch (IOException)`。
- `NOPE003` 只跟踪方法从调用或 `await` 得到并保存在局部变量中的值，以及立即读取的值（`Load(id).Value`）。来自参数、字段、属性、数组、`foreach`、模式或 `out` 参数的值不予理会：调用方或其他方法可能已经检查过。对该值的其他任何使用都算作检查：传给方法、把 `IsSuccess` 读入变量、解构、调用 `Match`。它不跟踪被 lambda 或局部函数捕获的局部变量、`finally` 块使用的局部变量，以及 `ref` 局部变量指向的局部变量。各路径的状态不一致时（一条是成功，另一条是失败），不报告。`Success(...)` 和转换为 `Result` 的值被视为成功；`Failure(...)`、转换为 `Result` 的错误、`Maybe<T>.None` 被视为失败。它不跟踪 `Maybe<T>.From` 和转换为 `Maybe` 的值：`null` 会得到空的 `Maybe`，而调用方可能知道它不是 `null`。会变成表达式树的 lambda 不会执行，所以不检查。**不分析测试代码**：带有测试的类（其方法带有 NUnit 的 `Test`、`TestCase`、`TestCaseSource`、`Theory`、`SetUp`、`TearDown` 及其 `OneTime` 形式，或 Unity 的 `UnityTest`、`UnitySetUp`、`UnityTearDown`）、带有 `TestFixture` 或 `TestFixtureSource` 的类、从这些类派生或嵌套在其中的类都是测试代码。在那里，`Assert.That(Load(id).Value, Is.EqualTo(level))` 是测试写出预期值的方式，抛出异常的读取会让该测试失败。仅仅引用 NUnit 或 Unity Test Framework 不算：在 Unity 6 中，所有程序集都引用 NUnit，所有 Editor 程序集都引用 `UnityEngine.TestRunner`。因此，没有测试特性的辅助代码即使在测试程序集中也会被分析；要对整个程序集关闭某条规则，请在其 `.asmdef` 旁边的 ruleset 或 `.globalconfig` 中设置。
- 只有当 NOPE 中有同一运算符的另一个重载，它接收一个 state，并把这个 state 作为同样那些回调的最后一个参数时，`NOPE004` 才报告 lambda，例如 `Map(x => ...)` 对应的 `Map(state, (x, s) => ...)`。不捕获任何东西的 lambda、已经传了 state 的调用、没有这种重载的运算符（例如 `UniTask<Maybe<T>>` 上接收同步选择器的 `Map`，或回调不接收值的 `Tap`），以及方法组或保存在变量中的委托，都不报告。改用 state 会改变代码行为的地方也不报告：声明之后还会被写入的捕获变量（state 是副本，lambda 将看不到这个变化）、捕获非 `readonly` 的结构体（同理）、使用 `base` 或调用方法中非 `static` 本地函数的 lambda。与 `NOPE003` 一样，**不分析测试代码**。
- `NOPE005` 看的是按书写形式的值的类型。类型为 `object` 或接口的值（`Maybe<ITarget>.From(target)`）虽然可能装着 `UnityEngine.Object`，也不报告。不可能被销毁的 `null`、`default` 和 `new` 出来的对象不报告；结果 `Maybe` 直接交给 `WhereAlive()` 或 `TryGetAlive(...)` 的 `From` 也不报告，这两者会自己询问 Unity。与 `NOPE003` 一样，**不分析测试代码**：测试会为已销毁的对象创建 `Maybe`，以展示 `From` 的行为。
- `NOPE006`：被 NOPE 的异步重载接收的 lambda：有 `NOPE_UNITASK` 或 `NOPE_AWAITABLE` 时，`Tap(async x => ...)` 接收 `Func<T, UniTask>` 或 `Func<T, Awaitable>` 并 await 它。方法把任务返回给调用方的 `Func`（`Match`、`Finally`）。作为值而不是回调的 lambda（`Result<Func<Task>, E>.Success(async () => ...)`）。在调用之前创建的委托（`Action<int> a = async x => ...; result.Tap(a);`）：它的类型是代码自己选的。方法组，以及对 `NOPE.Runtime` 之外的方法的调用（`List<T>.ForEach`、你自己的扩展方法）。
- `NOPE007`：`default` 字面量：在给它赋值的分支之前写 `Result<T, E> r = default;`，或可选参数 `= default`。值为 `null` 的 `default(Result<T, E>?)`。从未赋值的字段。与 `NOPE003` 一样，**不分析测试代码**：测试有意创建默认的 `Result`，以固定它的行为。
- `NOPE008`：声明为可以容纳 `null` 的类型参数：`int?`，或可空上下文中的 `string?`。不是常量的 `null`（变量、调用）。`SuccessIf`、`FailureIf` 等其他工厂方法。与 `NOPE007` 一样不分析测试代码。

**已知的局限。**

- 任务一旦被当作不带值的任务使用，`NOPE001` 就看不到结果了：`Task t = SaveAsync(); await t;`、方法 `Task Run() => SaveAsync();`、`Func<Task> f = () => SaveAsync();`、`await SaveUniTask().AsUniTask();`。它也不查看其他值的内部：元组、数组、`Task.WhenAll(...)`、`SuppressCancellationThrow()`、`Maybe<Result<T, E>>`。`Maybe<T>` 和其他库的结果类型不在范围内。
- 对于结果任务，`NOPE001` 会报告 `await Task.WhenAny(a, b);`，因为这条语句丢弃了最先完成的任务。如果之后会读取这些任务，请写成 `_ = await Task.WhenAny(a, b);`。
- `NOPE002` 不判断条件：`if (e is IOException) throw;` 算作重新抛出，但取消不会通过这个 `if`。看起来一样的 `return e is IOException ? 0 : throw e;` 会把每个取消都传出去。要区分两者，就得针对取消计算条件，而这条规则不这样做。
- `NOPE002` 不知道哪个令牌属于调用方。在 `catch (OperationCanceledException) when (token.IsCancellationRequested)` 之后，其他令牌的取消会到达捕获所有异常的 catch，而不会被报告；对经由链接令牌源（linked token source）传来的取消，`when (e.CancellationToken == token)` 为假。它也不检查筛选器比较的是哪个异常的令牌：`when (other.CancellationToken == token)` 中的 `other` 即使不是所捕获的异常，也同样算数。
- 对于它读不懂的筛选器，`NOPE002` 会像在对调用方取消为假的筛选器（`when (!token.IsCancellationRequested)`，处理超时的子句）之后一样，报告其后捕获所有异常的 catch：`when (IsMine(e))`、`when (token.IsCancellationRequested == true)`、`when (Equals(e.CancellationToken, token))`、`when (e.CancellationToken.Equals((object)token))`。如果这样的筛选器确实接收调用方的取消，请在该处抑制报告。
- `NOPE003` 不知道 NOPE 自身方法的返回值：`Result<int, string>.Success(1).Map(f).Value` 会像其他调用一样被报告。它看不到其他方法中的检查，而是在那里停止跟踪：在 `Validate(result)` 之后读取 `result`，不再报告为未检查。保存在变量中的检查（`var ok = r.IsSuccess; if (ok) ...`）也会结束跟踪。`default(Result<T, E>)`（它是失败）不被跟踪。
- `NOPE004` 不知道调用执行得多频繁：只执行一次的代码中的捕获 lambda 只花一个闭包，也照样报告。它只看 NOPE 的运算符，并且只看直接写在调用中的 lambda；先保存到变量中的 lambda 不被跟踪。lambda 捕获多个变量时，消息会建议把它们组成元组作为 state。
- `NOPE005` 只认识 `Maybe<T>.From` 和转换：其他方法用 `UnityEngine.Object` 创建的 `Maybe`（例如组件列表上的 `TryFirst()`）不报告。它无法判断创建 `Maybe` 时对象是否可能已被销毁，所以组件自己的 `transform` 也会报告。`FromAlive` 会询问 Unity，而在编辑器中对已销毁的 `GameObject` 或 `Transform` 这需要主线程：在主线程之外，保留 `From` 并抑制该报告。
- `NOPE006` 读取的是编译器选中的重载，所以同一行在没有 `NOPE_UNITASK` 和 `NOPE_AWAITABLE` 的构建中会被报告，在有其中之一的构建中不会。各平台 define 不同的项目只会在部分构建中看到报告。在调用处创建的委托（`new Action<T>(async x => ...)` 或强制转换）在每个构建中都会被报告。调用之前存入局部变量或字段的 lambda 不会被跟踪。此规则认识的任务类型是 .NET（`Task`、`ValueTask`）、UniTask（`UniTask`、`UniTaskVoid`）和 Unity（`Awaitable`）的类型；项目自己定义的类任务类型不会被报告。
- `NOPE007` 只看创建这个值的表达式：结果数组（`new Result<T, E>[n]`）、从未赋值的字段，以及由 `Result` 填入的泛型方法中的 `default(T)` 都不会被报告。
- `NOPE008` 只看常量 `null`：存有 `null` 的变量不会被报告。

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

`NOPE003` 同样默认关闭，打开方式也相同：在 ruleset 中写 `<Rule Id="NOPE003" Action="Warning" />`，或在 `.globalconfig` 中写 `dotnet_diagnostic.NOPE003.severity = warning`。代码可能以规则看不到的方式知道结果的状态，所以由项目自行选择。`NOPE004` 也一样：`<Rule Id="NOPE004" Action="Warning" />`，或 `dotnet_diagnostic.NOPE004.severity = warning`。闭包每次调用都要一次分配，这在每帧运行的代码中很重要，在其他地方几乎无关紧要，所以项目只在这项开销有意义的地方打开它，例如游戏逻辑代码的 `.asmdef` 旁边的 `.ruleset` 或 `.globalconfig`。`NOPE005` 同样默认关闭，打开方式也相同：`<Rule Id="NOPE005" Action="Warning" />`，或 `dotnet_diagnostic.NOPE005.severity = warning`。代码在创建 `Maybe` 时往往知道对象还活着，而规则看不到这一点，所以由项目自行选择。Unity 控制台显示警告和错误；`Info`（`suggestion`）只在 IDE 中显示。

```ini
is_global = true
dotnet_diagnostic.NOPE002.severity = warning
dotnet_diagnostic.NOPE003.severity = warning
dotnet_diagnostic.NOPE004.severity = warning
dotnet_diagnostic.NOPE005.severity = warning
```

`NOPE006`、`NOPE007` 和 `NOPE008` 同样默认关闭，各自由指名它的那一行打开。它们的默认严重级别是 `Info`，由那一行设成项目想要的级别。默认打开某条规则或默认把它设为警告，由维护者决定（CONTRIBUTING.md），所以两者都由项目自行选择。在 `.globalconfig` 中：

```ini
is_global = true
dotnet_diagnostic.NOPE006.severity = warning
dotnet_diagnostic.NOPE007.severity = warning
dotnet_diagnostic.NOPE008.severity = warning
```

在 ruleset 中写 `<Rule Id="NOPE006" Action="Warning" />`，`NOPE007` 和 `NOPE008` 同理。在 Unity 之外，同样的 `dotnet_diagnostic` 行也可以写在 `.editorconfig` 的 `[*.cs]` 节中。Unity 控制台显示警告和错误；`Info`（`suggestion`）只在 IDE 中显示。

- `Assets/Default.ruleset` 作用于项目的所有程序集。放在 `.asmdef` 旁边的 `.ruleset` 文件作用于该程序集，并在该程序集中取代 `Default.ruleset`。
- `Assets/Default.globalconfig` 同样作用于所有程序集，`.asmdef` 旁边的 `.globalconfig` 会在该程序集中取代它。ruleset 不会取代 `.globalconfig`，所以一条规则只写在两个文件中的一个里。`Assets/Default.globalconfig` 是在 Unity 6000.0 和 Unity 7 alpha 上测得的，在 Unity 2022.3 上未经验证；CI 在 2022.3 上验证的是 `.asmdef` 旁边的 `.globalconfig`。
- `Action` 可以是 `Error`、`Warning`、`Info`、`Hidden` 或 `None`（关闭）。`.globalconfig` 中的值是 `error`、`warning`、`suggestion`、`silent` 和 `none`。
- 所有规则的类别都是 `NOPE`。`dotnet_analyzer_diagnostic.category-NOPE.severity` 设置 `NOPE001`；针对其他类别的行不会影响这些规则。
- 在用 `-warnaserror+` 编译的程序集中，同一个 `csc.rsp` 里的 `-warnaserror-:NOPE001` 让 `NOPE001` 保持为警告。`-warnaserror+:NOPE002` 指名了规则，所以会把它作为错误打开。`-warnaserror+:NOPE003` 到 `-warnaserror+:NOPE008` 也一样。请把它写在普通的 `-warnaserror+` 之后：编译器会丢弃写在普通 `-warnaserror+` 之前的 `-warnaserror+:<id>` 选项。

**只抑制一处。** 用 `#pragma warning disable NOPE001` 包住相关行，或在成员上加 `[SuppressMessage("NOPE", "NOPE001")]`。`csc.rsp` 中的 `-nowarn:NOPE001` 会在该程序集中关闭这条规则。

**代码修复。** 对于 `NOPE003`、`NOPE004` 和 `NOPE005`，IDE 会提供改写代码的修复：灯泡图标、Rider 中的 `Alt+Enter`、Visual Studio 和 VS Code 中的 `Ctrl+.`。修复在第二个 DLL 中：`Runtime/Analyzers/NOPE.Analyzers.CodeFixes.dll`。修复出现在规则报告的位置，所以规则必须是开启的（见 **严重级别**）；`suggestion` 就够了。

| 规则 | 修复 | 修复前 | 修复后 |
|---|---|---|---|
| `NOPE003` | 用检查包住 | `Show(level.Value);` | `if (level.IsSuccess) { Show(level.Value); }` |
| `NOPE003` | 改用 `TryGetValue` | `Show(level.Value);` | `if (level.TryGetValue(out var value)) { Show(value); }` |
| `NOPE004` | 把 lambda 捕获的内容作为状态传入 | `Map(x => x + bonus)` | `Map(bonus, static (x, bonus) => x + bonus)` |
| `NOPE005` | 改用 `FromAlive` | `Maybe<Texture2D>.From(icon)` | `Maybe<Texture2D>.FromAlive(icon)` |

- `NOPE003`：读取 `Error` 时用 `IsFailure` 或 `TryGetError`，`Maybe` 用 `HasValue`。语句声明了变量时，检查会把该变量所在代码块的剩余部分一并包住。只有读取的声明（`var item = level.Value;`、`var item = Load(id).Value;`）会变成 `TryGetValue` 的 `out` 变量。两种修复都会改变失败时的行为：原来会抛出异常，现在跳过检查包住的代码。这要逐处决定，所以 `NOPE003` 没有 Fix All。
- `NOPE004`：只捕获一个变量时，它就是状态，lambda 的新参数沿用它的名字，所以函数体保持不变。只捕获 `this` 时，把 `this` 作为状态传入，在 lambda 中叫 `self`。捕获多个时变成元组：`Map((bonus, scale), static (x, state) => x * state.scale + state.bonus)`。该调用中接收状态的每个 lambda 都会得到这个参数，lambda 内部收到同样捕获内容的调用也会把它作为自己的状态，从 C# 9 起 lambda 会变成 `static`。此修复需要 C# 8。
- `NOPE005`：被转换的值会变成显式写出的 `FromAlive` 的参数。`Maybe<Transform> anchor = transform;` 变成 `Maybe<Transform> anchor = Maybe<Transform>.FromAlive(transform);`。
- `NOPE004` 和 `NOPE005` 提供文档、项目和解决方案范围的 Fix All。
- **改写后行为会与原代码不同，或者无法编译的地方，不提供修复。** `NOPE003`：语句不一定会求值的读取（`&&`、`||`、`??` 之后，`?:` 的分支中，lambda 内部），在其他代码中间立即读取的值（`Show(Load(id).Value)`），状态必然不对的读取，修复后会没有返回值就结束的方法。`NOPE004`：给参数命名或显式写出类型参数的调用，同一调用的另一个回调是方法或捕获了之后会被写入的变量，不能作为元组元素名的捕获名（`Item1`、`Rest`）。诊断仍然保留，这些地方请手动改写。

Unity 会像对待分析器一样，把这个 DLL 写进它生成的项目文件，所以无需安装。更新包之后如果 IDE 没有提供修复，请重新生成项目文件（Preferences > External Tools > Regenerate project files）。

| IDE | 已确认的内容 |
|---|---|
| Rider | 生成的项目文件中包含该 DLL（Unity 2022.3、6000.0 和 Unity 7 alpha）。Rider 2025.3 自带的 Roslyn 在控制台宿主中加载了修复并应用了其中一个。没有在 Rider 窗口中实际运行。 |
| Visual Studio | 生成的项目文件在两种项目格式下都把该 DLL 写为 `<Analyzer>`。没有在 Visual Studio 中实际运行。 |
| VS Code（C# Dev Kit） | 读取同样的项目文件。没有实际运行。 |

修复与分析器一样针对 Roslyn 3.8 构建，并在 Roslyn 3.8、4.3 和 5.6 上测试。

**Unity 本身没有变化。** 编译器会像拿到分析器一样拿到这个 DLL，但在其中找不到分析器，所以不会加载它：有没有它，诊断和编译时间都一样（在 Unity 2022.3、6000.0 和 Unity 7 alpha 上测量）。DLL 不会被复制到播放器构建中。没有编辑器钩子，也没有设置，所以没有需要关闭的东西：只有你在 IDE 中选择时，修复才会改动代码。
