# 快速开始

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../getting-started.md) · [한국어](../ko/getting-started.md) · [日本語](../ja/getting-started.md) · **中文**</sub>

## 安装方法

任选一种方式。每种方式安装的都是同一个包 `com.kwanjoong.nope`，它不依赖任何其他包。

| 方式 | 做法 |
|---|---|
| OpenUPM | `openupm add com.kwanjoong.nope` |
| Package Manager | **Window › Package Manager › + › Add package from git URL…**，然后粘贴 `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE` |
| `Packages/manifest.json` | 在 `dependencies` 中加入同一个 URL（见下） |
| 复制 | 克隆或下载仓库，然后把 `Packages/Unity-NOPE` 放到项目的 `Packages/` 或 `Assets/Plugins` 中 |

```json
{
  "dependencies": {
    "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.8.0"
  }
}
```

### 版本

不带标签的 Git URL 安装 `main` 的最新提交，而 `main` 始终是最新的发布版本。Unity 会把安装的提交固定在 `Packages/packages-lock.json` 中，所以只有在你更新这个包时才会得到新的发布版本。要固定版本，请像上面那样附加该版本的标签。标签带有 `v` 前缀（是 `#v1.8.0`，不是 `#1.8.0`）；所有版本都列在 [Releases](https://github.com/kwan3854/Unity-NOPE/releases) 中。

### 定义符号

| 脚本定义符号 | 增加的内容 | 需要的条件 |
|---|---|---|
| （无） | 同步 API | 无 |
| `NOPE_UNITASK` | `UniTask` 上的异步重载 | 项目中有 [UniTask](https://github.com/Cysharp/UniTask) |
| `NOPE_AWAITABLE` | `Awaitable` 上的异步重载 | Unity 6 或更高版本 |

在 **Player Settings › Other Settings › Scripting Define Symbols** 中设置，并为你发布的每个构建目标都设置（[原因](async.md#nope_unitask-与-nope_awaitable)）。也支持同时定义两者，但此时 `async` lambda 可能需要显式的返回类型（[同时定义两个符号](async.md#同时定义两个符号)）。

编辑器会替你检查这项设置。在加载脚本时以及切换构建目标之后，如果已安装 UniTask，但当前构建目标两个符号都没有定义，或者 `NOPE_UNITASK` 或 `NOPE_AWAITABLE` 只为其他构建目标定义、没有为当前构建目标定义，NOPE 会输出一次警告。该检查位于仅限编辑器的程序集 `NOPE.Editor` 中，不会给播放器增加任何内容。要为某个构建目标关闭它，请为该目标定义 `NOPE_NO_SETUP_WARNING`。

### 经过裁剪的播放器

NOPE没有任何包依赖，也不需要`link.xml`或`[Preserve]`。CI（[Code size and stripped players](https://github.com/kwan3854/Unity-NOPE/actions/workflows/code-size.yml)）按照游戏安装NOPE的方式构建包含NOPE的Unity 6000.0.85f2播放器，并在每个播放器中通过NOPE的同步API和UniTask API运行head-to-head套件的全部场景：Mono在Managed Stripping Level为Disabled、Minimal和High时运行，IL2CPP在Minimal和High时运行。同一个作业还为NOPE给IL2CPP播放器增加的代码大小设定预算。CSharpFunctionalExtensions 3.7.0只在使用非默认裁剪级别（Minimal或High）的Unity 6 Mono上失败：它的第一次`Result`扩展方法调用会抛出`TypeInitializationException`。在IL2CPP上，两个级别都能运行。这一失败不是由该作业测得的，而是在Unity 6000.0.85f2上另行测量的（[`mono-stripping-6000.0.85f2.txt`](../../../../docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt)）。Unity 7已移除Mono。Unity 7（7000.0.0a23，CoreCLR和IL2CPP播放器）仅在Minimal级别下用NOPE 1.4.1手动测试过（[positioning, 4.6](../../../../docs/design/positioning.md#46-code-size-and-stripping)）。

### 可为 null 的引用类型

NOPE 的公共 API 带有 nullable 注解。只有启用了可为 null 引用类型的代码（文件中的`#nullable enable`，或`csc.rsp`中的`-nullable:enable`）才会用到这些注解；未启用时编译器会忽略它们。无论哪种情况，运行时行为都不变，也没有任何调用会绑定到另一个重载。

| API | 注解 | 在启用 nullable 的代码中 |
|---|---|---|
| `Maybe<T>.From`、从`T`的转换、`Or(fallbackValue)`、`Maybe.FromAlive` | 接受`T?` | 传入 null 得到`None`；`Value`是`T`，在检查`HasValue`之后不为 null |
| `TryGetValue`、`TryGetError`、`TryGetAlive` | `[MaybeNullWhen(false)] out T` | 在调用返回`true`的分支中，out 值不为 null |
| `GetValueOrDefault(defaultValue = default)` | 返回`T?`，`[NotNullIfNotNull]` | 传入非 null 的默认值时不为 null；不传时可能为 null（使用时 CS8602） |
| `UniTask<Maybe<T>>`或`Awaitable<Maybe<T>>`上的`GetValueOrDefault(defaultValue)` | 返回`UniTask<T?>`或`Awaitable<T?>` | 即使传入非 null 的默认值也可能为 null（使用时 CS8602）：该特性无法作用于任务的类型实参。请先`await`得到`Maybe`，再调用同步的`GetValueOrDefault(defaultValue)` |
| `Deconstruct` | `out T? value`、`out E? error` | 不存在的一侧是`default`：先检查`isSuccess`或`hasValue`，再使用`!`或`Value` |
| `Success(value)`、`Failure(error)`、到`Result<T, E>`的转换、`Ensure(…, error)`及其他运算符 | 原样的`T`和`E` | 向非 null 的`T`或`E`传入 null 会警告（CS8625、CS8604）；若 null 是有效值，请写`Result<string?, E>` |
| `Value`、`Error` | `T`、`E` | 对非 null 的类型实参不为 null，在`IsSuccess`之后无需再检查 |
| `Dictionary<TKey, TValue>`上的`TryFind(key)` | 与 .NET 的`Dictionary`相同的`where TKey : notnull` | 在`Dictionary<string?, V>`上调用会警告（CS8714）；`IReadOnlyDictionary<TKey, TValue>`重载没有此约束 |

编译器看不到的情况：`default(Result<T, E>)`是一个失败，其`Error`为`default(E)`，对引用类型而言为 null（[U-2](../../../../docs/design/05-unity-semantics.md)）；持有 null 成功值的`Result<string?, E>`在`GetValueOrDefault("x")`中返回 null。当`E`由 null 实参推断时（`result.Ensure(check, null)`），Roslyn 4.3 及以后报告接收者（CS8620）而不是 null（CS8625）。

## 示例（Samples）

<a id="示例项目"></a>本包附带五个示例。导入方法：打开 **Window › Package Manager › Unity NOPE › Samples**，然后点击 **Import**。Unity 会把示例复制到 `Assets/Samples/Unity NOPE/<版本>/<示例>`，此后它就是你自己的代码。

| 示例 | 展示内容 | 何时编译 |
|---|---|---|
| **Basics** | `Result` 管道、`Maybe`、解构，以及使用 `static` lambda 和仅在失败时运行的错误工厂的状态传递重载 | 安装了 NOPE 1.7.0 或更高版本时 |
| **Async with UniTask** | 任务已完成时走快速路径的异步管道、作为状态传递的 `CancellationToken`、不会变成失败的取消 | 安装了 UniTask 并定义了 `NOPE_UNITASK` 时 |
| **NOPE with VContainer** | 返回 `Result<T, E>` 的服务与通过 `LifetimeScope` 注入的 `IStartable` 展示器，让错误作为值跨越 DI 边界 | 安装了 NOPE 1.7.0 或更高版本以及 VContainer 1.7.0 或更高版本（`jp.hadashikick.vcontainer`）时 |
| **NOPE with MessagePipe** | 返回 `UniTask<Result<T, E>>` 的异步请求处理器、用 `Match` 处理发布结果的订阅者，以及与失败区分开的取消 | 具备 UniTask、`NOPE_UNITASK` 和 MessagePipe 1.3.0 或更高版本（`com.cysharp.messagepipe`）时 |
| **CSharpFunctionalExtensions interop** | 用于分步迁移的 `ToNope()` 和 `ToCfe()`（[见下文](#从-csharpfunctionalextensions-迁移)） | 始终编译：只能导入到已有 CSharpFunctionalExtensions 的项目中，否则项目会因 CS0246 无法编译 |

除 CSharpFunctionalExtensions interop 外，所有示例都带有 define constraint：在缺少所需依赖时导入，它们什么也不编译，而不会破坏项目。每个示例都有 README，可运行的示例还包含一个可添加到 GameObject 上、在 Play Mode 中输出日志的组件。

如果你自己的代码位于程序集定义（asmdef）中并且定义了 `NOPE_UNITASK`，请像示例一样，在 `NOPE.Runtime` 之外再引用 `UniTask`。此时 NOPE 的部分重载会用到 UniTask 的类型，缺少该引用时，编译器会在 `Map`、`TryFind` 等调用上报告 CS0012。

## 从 CSharpFunctionalExtensions 迁移

大多数运算符的名称与 CSharpFunctionalExtensions 相同，但仅仅替换名称并不等于完成迁移：在 CSharpFunctionalExtensions 中，`default(Result<T, E>)` 是成功，`Result.Of` 不捕获异常；在 NOPE 中，`default` 是失败，`Result.Of` 会捕获异常。[迁移指南](../migrating-from-csharpfunctionalextensions.md)（英文）列出了 CSharpFunctionalExtensions 3.7.0 的每个方法族在 NOPE 中对应什么，以及代码仍能编译但行为发生变化的每一处。并排运行两个库的测试保证其内容准确。

如需分步迁移，请将本包的 **CSharpFunctionalExtensions interop** 示例（Package Manager → Unity NOPE → *Samples*）导入到已经安装了 CSharpFunctionalExtensions 的项目中：它可以双向转换 Result 和 Maybe。NOPE 本身不依赖 CSharpFunctionalExtensions。

## 与 R3 一起使用

R3 也声明了 `Unit` 和 `Result`，所以同时导入 `R3` 和 NOPE 命名空间的文件，会在 `Unit` 以及 `Result.Of(...)`、`Result.SuccessIf(...)` 等工厂方法上报错 CS0104（引用不明确）。在文件顶部加两行别名即可解决（[E-1](../../../../docs/design/04-ecosystem-coexistence.md#e-1-unit-and-result-collide-with-r3)）：
```csharp
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;
```

当项目安装了 `com.cysharp.r3`（1.0.4 及以上）时，包含 `Observable<Result<T, E>>` 与 `Maybe<T>` 流运算符的可选程序集 `NOPE.R3` 会自动编译（[R3 适配器指南](r3.md)）。

## 与 MemoryPack 一起使用

同时安装 MemoryPack 的 NuGet 程序集与 `com.cysharp.memorypack`（1.21.0+）时，可选程序集 `NOPE.MemoryPack` 会自动编译，为 `Result<T, E>` 和 `Maybe<T>` 提供 IL2CPP 安全的格式化器。在启动时为每个需要序列化的封闭类型调用一次 `NopeMemoryPack.RegisterResult<T, TError>()` 和 `NopeMemoryPack.RegisterMaybe<T>()`，并在 `[MemoryPackable]` 类型中含引用的直接 `Result`/`Maybe` 字段上添加 `[MemoryPackAllowSerialize]`（[MemoryPack 适配器指南](memorypack.md)）。
