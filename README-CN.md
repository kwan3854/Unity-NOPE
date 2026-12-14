<div align="center">

<img src="Documentation~/NOPE.png" alt="NOPE: No Overused Possibly Evil Exceptions" width="480">

### 不用异常，也不用 null：面向 Unity 的结果与可选值

用于同步代码、UniTask 和 Unity 6 `Awaitable` 的 readonly struct `Result<T, E>` 与 `Maybe<T>`。<br>
lambda 不捕获任何东西的管道不做任何分配。

[![OpenUPM](https://img.shields.io/npm/v/com.kwanjoong.nope?label=OpenUPM&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.kwanjoong.nope/)
[![.NET CI](https://img.shields.io/github/actions/workflow/status/kwan3854/Unity-NOPE/dotnet-ci.yml?branch=main&label=tests)](https://github.com/kwan3854/Unity-NOPE/actions/workflows/dotnet-ci.yml?query=branch%3Amain)
[![Unity 2022.3+](https://img.shields.io/badge/Unity-2022.3%2B-555?logo=unity)](Packages/Unity-NOPE/package.json)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue)](LICENSE)

[English](README.md) · [한국어](README-KR.md) · [日本語](README-JP.md) · **中文**

</div>

## 为什么选择 NOPE

<a id="设计理念"></a>在 CI 中与 CSharpFunctionalExtensions（CFE）3.7.0 对比测量；所有比值都经第二次运行复现。

- **更快的管道：** 在 Unity 6 IL2CPP 播放器上，速度最高是 CFE 的 2.9 倍（[图表](#同步管道)）。
- **没有垃圾：** 使用 `static` lambda 时，在测量的每个运行时上每次购买分配 0 B（[图表](#分配)）。
- **基于 UniTask 的异步：** 速度最高是 `Task` 上 CFE 的 4.7 倍；在 `Awaitable` 上 CFE 更快（[图表](#异步管道)）。
- **默认设置下更小的 IL2CPP 播放器：** 在 Minimal 剥离级别下比使用 CFE 时小 4.90 MB（[图表](#代码体积)）。
- **没有隐藏的东西：** 没有依赖，没有全局设置，不切换线程（[功能](#功能概览)）。

<p align="center">
<a id="同步管道" href="docs/benchmarks/head-to-head.md"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/sync-time-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/sync-time-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/sync-time-light-wide.svg">
  <img src="docs/benchmarks/charts/sync-time-light.svg" alt="每次同步购买的耗时，越低越好。Unity 6 IL2CPP：NOPE 60.5 ns，CFE 173 ns，速度是 CFE 的 2.9 倍。Unity 6 Mono：NOPE 104 ns，CFE 260 ns，速度是 CFE 的 2.5 倍。.NET 8：NOPE 11.2 ns，CFE 15.3 ns，速度是 CFE 的 1.4 倍。.NET 9：暂缓，两个进程结果不一致。">
</picture></a><br>
<sub>Unity 6000.0.85f2 IL2CPP（AMD EPYC 9V45）和 Mono（AMD EPYC 7763）播放器，.NET 8.0.34（AMD EPYC 9V74）；Linux x64，GitHub 托管的运行器。运行 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890433493">48890433493</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890437495">48890437495</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48897165051">48897165051</a>。<a href="docs/benchmarks/head-to-head.md">基准测试页面</a> · <a href="docs/benchmarks/charts/README.md#time-per-synchronous-purchase">表格形式的数字</a></sub>
</p>

图表的标签是英文的。同样的数字也可以在上面的说明和[表格](docs/benchmarks/charts/README.md)中看到。

## 30 秒示例

一次可能以四种方式失败的购买，没有异常、没有 `null`，也没有分配：

```csharp
using NOPE.Runtime.Core.Result;

enum BuyError { NotFound, LevelTooLow, NotEnoughGold, InventoryFull }

Result<Receipt, BuyError> Buy(Player player, Shop shop, int itemId) =>
    shop.Find(itemId)                                        // Result<Item, BuyError>
        .Ensure(player, static (item, p) => item.Level <= p.Level, BuyError.LevelTooLow)
        .Ensure(player, static (item, p) => item.Price <= p.Gold, BuyError.NotEnoughGold)
        .Bind(shop, static (item, s) => s.Reserve(item))     // Result<Receipt, BuyError>
        .Tap(player, static (receipt, p) => p.Gold -= receipt.Price);

string message = Buy(player, shop, 42).Match(
    static receipt => $"Bought {receipt.Item}",
    static error => error == BuyError.NotEnoughGold ? "Not enough gold" : error.ToString());
```

- 每一步只在前一步成功时运行。第一个失败会跳过其余步骤，直接到 `Match`。
- 错误类型由你决定（这里是 enum），所以签名会列出调用可能失败的每一种方式。
- lambda 是 `static` 的，并以状态的形式接收上下文，所以管道不做任何分配（[需要上下文的管道](Packages/Unity-NOPE/Documentation~/zh-CN/result.md#6-需要上下文的管道)）。

异步步骤也以同样的方式链接，基于 UniTask 或 Unity 6 `Awaitable`（[异步](Packages/Unity-NOPE/Documentation~/zh-CN/async.md)）。

## 安装方法

```
openupm add com.kwanjoong.nope
```

或者在 **Window › Package Manager › + › Add package from git URL…** 中：

```
https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE
```

要固定版本，请附加标签，例如 `#v1.9.0`。这个包不依赖任何其他包。异步代码需要定义一个脚本符号：

| 符号 | 增加的内容 | 需要的条件 |
|---|---|---|
| `NOPE_UNITASK` | `UniTask` 上的异步重载 | [UniTask](https://github.com/Cysharp/UniTask) |
| `NOPE_AWAITABLE` | `Awaitable` 上的异步重载 | Unity 6 或更高版本 |

两者都不定义时，使用同步 API。版本、同时定义两个符号、经过裁剪的播放器和示例（Samples），见[快速开始](Packages/Unity-NOPE/Documentation~/zh-CN/getting-started.md)。

编辑器会检查这项设置：如果已安装 UniTask，但当前构建目标两个符号都没有定义，或者符号只为其他构建目标定义、没有为当前构建目标定义，NOPE 会输出一次警告（[详情](Packages/Unity-NOPE/Documentation~/zh-CN/getting-started.md#定义符号)）。

## 示例（Samples）

从 **Window › Package Manager › Unity NOPE › Samples** 导入（[详情](Packages/Unity-NOPE/Documentation~/zh-CN/getting-started.md#示例samples)）。

| 示例 | 展示内容 | 需要 |
|---|---|---|
| Basics | `Result` 管道、`Maybe`、解构、不分配内存的状态传递重载 | 仅 NOPE |
| Async with UniTask | 走快速路径的异步管道、作为状态传递的 `CancellationToken`、与失败区分开的取消 | UniTask 和 `NOPE_UNITASK` |
| NOPE with VContainer | 返回 `Result<T, E>` 的服务与通过 `LifetimeScope` 注入的 `IStartable` 展示器 | VContainer |
| NOPE with MessagePipe | 返回 `UniTask<Result<T, E>>` 的异步请求处理器、`Match` 订阅者、与失败区分开的取消 | UniTask、`NOPE_UNITASK`、MessagePipe |
| CSharpFunctionalExtensions interop | 用于分步迁移的 `ToNope()` 和 `ToCfe()` | CSharpFunctionalExtensions |

## 性能

在 GitHub 托管运行器（Linux x64）上通过 CI 测量，每个比值都经第二次运行复现（[基准测试页面](docs/benchmarks/head-to-head.md)）。Unity 7 尚待测量（#221），这里不涉及 Android、iOS 和 WebGL（#214），完整表格见[性能指南](Packages/Unity-NOPE/Documentation~/zh-CN/performance.md)。

### 分配

<p align="center">
<a href="docs/benchmarks/head-to-head.md"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/allocations-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/allocations-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/allocations-light-wide.svg">
  <img src="docs/benchmarks/charts/allocations-light.svg" alt="每次购买分配的字节数，static lambda，越低越好。enum 错误：NOPE 处处为 0 B；CFE 在两个 Unity 6 播放器上为 35 B，在 .NET 8 和 9 上为 0 B。没有 IEquatable 的 struct 错误：NOPE 处处为 0 B；CFE 在 IL2CPP 上为 376 B，在 Mono 上为 445 B，在 .NET 上为 102 B。">
</picture></a><br>
<sub>Unity 6000.0.85f2 IL2CPP 和 Mono 播放器：关闭回收器时堆的增长量；.NET 8.0.34 和 9.0.23：运行时统计的字节数。运行 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890437495">48890437495</a>。<a href="docs/benchmarks/head-to-head.md">基准测试页面</a> · <a href="docs/benchmarks/charts/README.md#bytes-allocated-per-purchase">表格形式的数字</a></sub>
</p>

CFE 会对没有实现 `IEquatable<E>` 的 struct 错误装箱。捕获变量的 lambda 在两个库中都会分配闭包；NOPE 的[状态传递重载](Packages/Unity-NOPE/Documentation~/zh-CN/result.md#6-需要上下文的管道)可以在同步代码和 `Result` 异步链中消除这一闭包（[详情](Packages/Unity-NOPE/Documentation~/zh-CN/performance.md#同步管道)，[分配基线](docs/testing/allocation-baseline.md)）。

### 异步管道

<p align="center">
<a href="docs/benchmarks/head-to-head.md#async-the-task-types-floors-2"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/async-mono-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/async-mono-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/async-mono-light-wide.svg">
  <img src="docs/benchmarks/charts/async-mono-light.svg" alt="Unity 6 Mono 播放器上的异步购买，static lambda，越低越好。每一步都立即完成：UniTask 上的 NOPE 370 ns，手写 UniTask 214 ns，Awaitable 上的 NOPE 3,461 ns，手写 Awaitable 1,581 ns，Task 上的 CFE 1,739 ns，手写 Task 703 ns。每一步都挂起：1,854、813、5,248、2,705、6,958、3,383 ns。">
</picture></a><br>
<sub>Unity 6000.0.85f2 Mono 播放器，Linux x64，AMD EPYC 7763。运行 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a> 和 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890433493">48890433493</a>。<a href="docs/benchmarks/head-to-head.md#async-the-task-types-floors-2">基准测试页面</a> · <a href="docs/benchmarks/charts/README.md#async-purchase-on-the-unity-6000085f2-mono-player">表格形式的数字</a></sub>
</p>

两个库各自运行在所面向的任务类型上，并与同一类型的手写方法（该类型的下限）对照。NOPE 的优势很大一部分来自 UniTask 更低的下限。每一步都立即完成时，`Awaitable` 上的 NOPE 比 `Task` 上的 CFE 慢，所以在速度重要的地方请使用 UniTask（[详情](Packages/Unity-NOPE/Documentation~/zh-CN/performance.md#异步管道)）。

### 代码体积

<p align="center">
<a href="docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/code-size-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/code-size-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/code-size-light-wide.svg">
  <img src="docs/benchmarks/charts/code-size-light.svg" alt="每个库给 IL2CPP 播放器增加的体积，越低越好。Minimal 剥离：NOPE 3.27 MB，CFE 8.17 MB。High 剥离：NOPE 542 KB，CFE 409 KB。">
</picture></a><br>
<sub>Unity 6000.0.85f2，IL2CPP，Release，Faster runtime，Linux x64（ELF64）；与不含该库的同一播放器相比的节字节数（NOPE 使用 UniTask 后端）；1 MB = 1,000,000 字节。运行 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a> 和 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48895969474">48895969474</a>。<a href="docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player">基准测试页面</a> · <a href="docs/benchmarks/charts/README.md#what-each-library-adds-to-an-il2cpp-player">表格形式的数字</a></sub>
</p>

NOPE 在 Minimal（Unity 的默认值）下更小，在 High 下更大（[详情](Packages/Unity-NOPE/Documentation~/zh-CN/performance.md#代码体积)）。<a id="性能注意事项"></a>设置比库的选择更重要（[性能注意事项](Packages/Unity-NOPE/Documentation~/zh-CN/performance.md#性能注意事项)）。当类型参数是非托管类型时，`Result<T, E>` 和 `Maybe<T>` 可以作为数据在 [Burst](Packages/Unity-NOPE/Documentation~/zh-CN/performance.md#burst) 下编译，运算符则不行。

## 功能概览

<table>
<tr>
<td width="50%" valign="top"><b><code>Result&lt;T, E&gt;</code></b><br>成功，或你自己定义的类型的错误，用 <code>Bind</code>、<code>Map</code>、<code>Ensure</code>、<code>Tap</code>、<code>Match</code>、<code>Combine</code> 等链接。<a href="Packages/Unity-NOPE/Documentation~/zh-CN/result.md">指南</a></td>
<td width="50%" valign="top"><b><code>Maybe&lt;T&gt;</code></b><br>不用 <code>null</code> 的值或无值：LINQ、集合辅助方法、把已销毁的 Unity 对象视为无值，以及用于 Inspector 字段的 <code>SerializableMaybe&lt;T&gt;</code>。<a href="Packages/Unity-NOPE/Documentation~/zh-CN/maybe.md">指南</a></td>
</tr>
<tr>
<td valign="top"><b>同步与异步</b><br>UniTask 或 Unity 6 <code>Awaitable</code> 上的相同运算符，同步与异步步骤可以任意组合。<a href="Packages/Unity-NOPE/Documentation~/zh-CN/async.md">指南</a></td>
<td valign="top"><b>从设计上没有垃圾</b><br>readonly struct 和静态运算符；状态传递重载在没有闭包的情况下传递上下文。<a href="Packages/Unity-NOPE/Documentation~/zh-CN/result.md#6-需要上下文的管道">指南</a></td>
</tr>
<tr>
<td valign="top"><b>Unity 适配器</b><br>把 <code>UnityWebRequest</code> 和 <code>JsonUtility</code> 的失败变成使用同一个错误类型的 Result。<a href="Packages/Unity-NOPE/Documentation~/zh-CN/unity-adapters.md">指南</a></td>
<td valign="top"><b>分析器</b><br>丢弃 Result 时 <code>NOPE001</code> 会发出警告。它们随包提供，无需安装。<a href="#分析器">见下文</a></td>
</tr>
<tr>
<td valign="top"><b>没有依赖</b><br>可以单独安装，不需要 <code>link.xml</code>；CI 在经过裁剪的 Mono 和 IL2CPP 播放器中运行它。<a href="Packages/Unity-NOPE/Documentation~/zh-CN/getting-started.md#经过裁剪的播放器">指南</a></td>
<td valign="top"><b>没有隐藏的行为</b><br>没有全局设置，也不会自行切换线程；<code>default(Result&lt;T, E&gt;)</code> 是失败。<a href="Packages/Unity-NOPE/Documentation~/zh-CN/when-cfe-is-better.md#你依赖于回到主线程">详情</a></td>
</tr>
<tr>
<td valign="top"><b>R3 适配器</b><br>面向 <code>Observable&lt;Result&lt;T, E&gt;&gt;</code> 与 <code>Maybe&lt;T&gt;</code> 流的可选程序集 <code>NOPE.R3</code>（每元素 0 B，仅在安装了 R3 时编译）。<a href="Packages/Unity-NOPE/Documentation~/zh-CN/r3.md">指南</a></td>
<td valign="top"><b>MemoryPack 适配器</b><br>为 <code>Result&lt;T, E&gt;</code> 和 <code>Maybe&lt;T&gt;</code> 提供 IL2CPP 安全格式化器的可选 <code>NOPE.MemoryPack</code> 程序集（仅在安装 MemoryPack 时编译，未安装时开销为 0 B）。<a href="Packages/Unity-NOPE/Documentation~/zh-CN/memorypack.md">指南</a></td>
</tr>
</table>

## NOPE 与 CFE 对比一览

<a id="csharpfunctionalextensions-更合适的情况"></a>逐项列出哪一方占优，点击各项可查看详情。

| | 占优 | 简述 |
|---|---|---|
| [同步管道](#同步管道) | **NOPE** | 速度是 CFE 的 2.9 倍（IL2CPP）、2.5 倍（Mono）、1.4 倍（.NET 8） |
| [分配](#分配) | **NOPE** | `static` lambda 下为 0 B；CFE 在 Unity 6 上为 35 B（enum 错误）至 445 B（没有 `IEquatable` 的 struct 错误） |
| [捕获变量的 lambda](Packages/Unity-NOPE/Documentation~/zh-CN/when-cfe-is-better.md#你的-lambda-会捕获变量) | 接近 | 两者分配相同的闭包；NOPE 的耗时是 CFE 的 0.83×（Mono） |
| [UniTask 上的 NOPE](#异步管道) | **NOPE** | 速度是 `Task` 上 CFE 的 3.8 倍至 4.7 倍（Unity 6 Mono） |
| [`Awaitable` 上的 NOPE](Packages/Unity-NOPE/Documentation~/zh-CN/when-cfe-is-better.md#你使用-awaitable) | 视情况 | 立即完成时，`Task` 上 CFE 的速度是 NOPE 的 2.0 倍；挂起时，NOPE 的速度是 CFE 的 1.3 倍（Unity 6 Mono） |
| [基于 `Task` 或 `ValueTask` 的异步](Packages/Unity-NOPE/Documentation~/zh-CN/when-cfe-is-better.md#你的异步代码基于-task-或-valuetask) | **CFE** | NOPE 需要 UniTask 或 `Awaitable` |
| [IL2CPP 体积（Minimal）](#代码体积) | **NOPE** | +3.27 MB 对 +8.17 MB；Minimal 是 Unity 的默认值 |
| [IL2CPP 体积（High）](Packages/Unity-NOPE/Documentation~/zh-CN/when-cfe-is-better.md#你用-high-剥离) | **CFE** | +409 KB 对 +542 KB |
| [分析器](#分析器) | **NOPE** | `NOPE001` 至 `NOPE008` 随包提供；CFE 的包里没有 |
| [`await` 之后回到主线程](Packages/Unity-NOPE/Documentation~/zh-CN/when-cfe-is-better.md#你依赖于回到主线程) | **CFE** | 可配置在主线程上恢复；NOPE 不切换线程 |
| [API 覆盖面](Packages/Unity-NOPE/Documentation~/zh-CN/when-cfe-is-better.md#你需要的不只是结果和可选值) | **CFE** | NOPE 涵盖 CFE 62 个方法系列中的 38 个，不含 `Entity` 和 `ValueObject` |
| [只用一个 `using`](Packages/Unity-NOPE/Documentation~/zh-CN/when-cfe-is-better.md#你只想要一个-using) | **CFE** | NOPE 的 API 分布在三个命名空间中 |

[CFE 相当或更好的全部测量案例](docs/benchmarks/head-to-head.md#where-cfe-is-as-good-or-better) · [从 CFE 迁移](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)（英文）

## 分析器

包中带有八个 Roslyn 分析器，在 Unity 2022.3 及更高版本中，它们会在每个引用 `NOPE.Runtime` 的程序集中运行。无需安装，也不会进入播放器构建。

| 规则 | 默认 | 报告的内容 |
|---|---|---|
| `NOPE001` | Warning | 语句丢弃了 `Result<T, E>`（无论是否 await），失败就此消失。 |
| `NOPE002` | Off | `await` 之后的 `catch (Exception)`，它也会捕获取消。 |
| `NOPE003` | Off | 可能抛出异常的 `Value` 或 `Error` 读取：路径上没有检查，或状态正好相反。 |
| `NOPE004` | Off | 传给有 state 重载的运算符、且有捕获的 lambda：每次调用都分配一个闭包。 |
| `NOPE005` | Off | `UnityEngine.Object` 的 `Maybe<T>.From`：把已销毁的对象当作值保留；`FromAlive` 会把它变成 `None`。 |
| `NOPE006` | Off | 被 NOPE 方法当作同步回调接收的 `async` lambda（`async void`，或返回的 `Result` 中的任务）。 |
| `NOPE007` | Off | `default(Result<T, E>)` 或 `new Result<T, E>()`：没有任何代码选择的失败。 |
| `NOPE008` | Off | `Success(null)`、`Failure(null)`，或被转换为 `Result` 的常量 `null`。 |

`NOPE003`、`NOPE004` 和 `NOPE005` 附带代码修复：Rider、Visual Studio 和 VS Code 会提供改写代码的修复，例如把 `Map(x => x + bonus)` 改写为 `Map(bonus, static (x, bonus) => x + bonus)`。

```csharp
Save(data);       // NOPE001：失败丢失了
_ = Save(data);   // 没问题：明确地丢弃
```

> [!IMPORTANT]
> 如果你的项目把警告视为错误，被忽略的 Result 会导致编译失败。如何处理、如何降低规则级别、如何只在一处抑制，见[分析器指南](Packages/Unity-NOPE/Documentation~/zh-CN/analyzers.md)。

## 指南

| 指南 | 内容 |
|---|---|
| <a id="示例项目"></a><a id="从-csharpfunctionalextensions-迁移"></a>[快速开始](Packages/Unity-NOPE/Documentation~/zh-CN/getting-started.md) | 详细的安装、定义符号、经过裁剪的播放器、示例（Samples）、在同一文件中使用 R3 |
| <a id="resultte使用指南"></a><a id="1-创建result"></a><a id="2-combine--combinevalues"></a><a id="3-successif-failureif-of"></a><a id="4-bind-map-maperror-tap-ensure-match-finally"></a><a id="5-输出与解构"></a><a id="6-需要上下文的管道"></a>[Result\<T, E\>](Packages/Unity-NOPE/Documentation~/zh-CN/result.md) | 创建、组合与链接 Result；输出与解构；状态传递重载 |
| <a id="maybet使用指南"></a><a id="1-创建maybe"></a><a id="2-核心maybe方法"></a><a id="3-集合辅助方法"></a><a id="4-linq集成"></a><a id="5-unity-对象存活检查已销毁的对象"></a>[Maybe\<T\>](Packages/Unity-NOPE/Documentation~/zh-CN/maybe.md) | 创建 Maybe、方法、集合辅助方法、LINQ、Unity 对象存活检查 |
| <a id="异步支持"></a><a id="nope_unitask-与-nope_awaitable"></a><a id="同时定义两个符号"></a><a id="同步--异步桥接"></a>[异步](Packages/Unity-NOPE/Documentation~/zh-CN/async.md) | UniTask 或 `Awaitable`、同时定义两个符号、同步 ↔ 异步桥接、让取消保持为取消（`CatchPolicy`） |
| <a id="unity-适配器-unitywebrequest-与-jsonutility"></a>[Unity 适配器](Packages/Unity-NOPE/Documentation~/zh-CN/unity-adapters.md) | 把 `UnityWebRequest` 和 `JsonUtility` 变成 Result |
| [分析器](Packages/Unity-NOPE/Documentation~/zh-CN/analyzers.md) | `NOPE001` 至 `NOPE008` 报告与跳过的内容、严重级别、抑制、代码修复 |
| <a id="快速对比"></a><a id="不使用nope"></a><a id="使用nope"></a><a id="使用示例"></a>[示例](Packages/Unity-NOPE/Documentation~/zh-CN/examples.md) | 前后对比和简短的用法 |
| [性能](Packages/Unity-NOPE/Documentation~/zh-CN/performance.md) | 完整的 head-to-head 数字、比库更重要的设置，以及 Burst（仅限类型） |
| [CFE 更合适的情况](Packages/Unity-NOPE/Documentation~/zh-CN/when-cfe-is-better.md) | 上面的每种情况及其数字 |
| [从 CFE 迁移](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)（英文） | CFE 的每个方法系列在 NOPE 中对应什么，以及行为差异 |
| <a id="api参考"></a>[全部指南与 API 一览](Packages/Unity-NOPE/Documentation~/zh-CN/README.md) | 目录、功能列表、API 参考 |

## 许可证

MIT，见 [LICENSE](LICENSE)。欢迎贡献和拉取请求：见 [CONTRIBUTING.md](CONTRIBUTING.md)。
