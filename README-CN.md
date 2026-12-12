[![openupm](https://img.shields.io/npm/v/com.kwanjoong.nope?label=openupm&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.kwanjoong.nope/)
[![License](https://img.shields.io/badge/License-MIT-brightgreen.svg)](LICENSE)

<div align="center" style="margin: 20px 0">
  <h3>📚 文档语言</h3>
  <a href="README.md"><img src="https://img.shields.io/badge/🇺🇸_English-Available-success?style=for-the-badge" alt="English"></a>
  <a href="README-KR.md"><img src="https://img.shields.io/badge/🇰🇷_한국어-Available-success?style=for-the-badge" alt="Korean"></a>
  <a href="README-JP.md"><img src="https://img.shields.io/badge/🇯🇵_日本語-Available-success?style=for-the-badge" alt="Japanese"></a>
  <a href="README-CN.md"><img src="https://img.shields.io/badge/🇨🇳_中文-Current-blue?style=for-the-badge" alt="Chinese"></a>
</div>

# NOPE (No Overused Possibly Evil Exceptions)

![Image 1](Documentation~/NOPE.png)

一个为Unity设计的函数式扩展库，灵感来源于**CSharpFunctionalExtensions**。  
专注于通过`Result<T,E>`和`Maybe<T>`类型来**明确处理成功/失败**而不抛出异常，同时处理**可选值**而不使用null。

- **lambda 不捕获任何变量时不分配。** `Result<T,E>` 和 `Maybe<T>` 是 `readonly struct`，所有运算符都是静态方法。由 `Map`、`Bind`、`Ensure`、`Tap`、`Match` 组成的管道，只要 lambda 不捕获任何变量，即使用 `static` lambda 或 1.7.0 的[状态传递重载](#6-需要上下文的管道)，无论错误类型是什么都不分配。读取局部变量或参数的 lambda 在 NOPE 中与在任何 C# 代码中一样，每次调用都会分配闭包。测量数据见[性能](#性能)，每个公开成员的分配量见[分配基线](docs/testing/allocation-baseline.md)。
- **同时支持同步和异步**工作流:
    - 如果安装了`Cysharp.Threading.Tasks`并设置了`NOPE_UNITASK`符号，则可与**UniTask**无缝集成。
    - 如果使用**Unity6+**并设置了`NOPE_AWAITABLE`符号，则可使用内置的**Awaitable**功能。
- 为`Result<T,E>`和`Maybe<T>`提供**完整的同步 ↔ 异步桥接**:  
  Map/Bind/Tap/Match/Finally现在支持**"所有组合"**（同步→异步、异步→同步、异步→异步）。
- **不会自行切换线程，也没有全局静态设置。** 异步管道在被等待的步骤完成的地方继续执行，与用同一任务类型手写的代码一样（[测量](#csharpfunctionalextensions-更合适的情况)）。
- **没有包依赖。** 包没有任何依赖，所以安装时不需要作用域注册表（scoped registry），也不需要重新打包的 NuGet DLL。只有在安装了 UniTask 并定义 `NOPE_UNITASK` 时才会使用 UniTask。

> **定义符号**使用说明:  
> \- 如果想使用基于UniTask的异步功能，在**项目设置**中定义**`NOPE_UNITASK`**。  
> \- 如果使用**Unity6+**并想要内置Awaitable集成，则定义**`NOPE_AWAITABLE`**。  
> \- 如果只计划使用同步方法，可以不添加这两个定义符号。

---

## 目录

1. [设计理念](#设计理念)
2. [性能](#性能)
    - [同步管道](#同步管道)
    - [异步管道](#异步管道)
    - [代码体积](#代码体积)
    - [性能注意事项](#性能注意事项)
3. [CSharpFunctionalExtensions 更合适的情况](#csharpfunctionalextensions-更合适的情况)
4. [安装方法](#安装方法)
5. [示例项目](#示例项目)
6. [从 CSharpFunctionalExtensions 迁移](#从-csharpfunctionalextensions-迁移)
7. [快速对比](#快速对比)
8. [功能概览](#功能概览)
9. [Result\<T,E\>使用指南](#resultte使用指南)
    - [创建Result](#1-创建result)
    - [Combine / CombineValues](#2-combine--combinevalues)
    - [SuccessIf, FailureIf, Of](#3-successif-failureif-of)
    - [Bind, Map, MapError, Tap, Ensure, Match, Finally](#4-bind-map-maperror-tap-ensure-match-finally)
    - [输出与解构](#5-输出与解构)
    - [需要上下文的管道](#6-需要上下文的管道)
10. [Maybe\<T\>使用指南](#maybet使用指南)
    - [创建Maybe](#1-创建maybe)
    - [核心Maybe方法](#2-核心maybe方法)
    - [集合辅助方法](#3-集合辅助方法)
    - [LINQ集成](#4-linq集成)
    - [Unity 对象存活检查（已销毁的对象）](#5-unity-对象存活检查已销毁的对象)
11. [异步支持](#异步支持)
    - [NOPE_UNITASK 与 NOPE_AWAITABLE](#nope_unitask-与-nope_awaitable)
    - [同时定义两个符号](#同时定义两个符号)
    - [同步 ↔ 异步桥接](#同步--异步桥接)
12. [Unity 适配器: UnityWebRequest 与 JsonUtility](#unity-适配器-unitywebrequest-与-jsonutility)
13. [分析器](#分析器)
14. [使用示例](#使用示例)
15. [API参考](#api参考)
16. [许可证](#许可证)

---

## 设计理念

**NOPE**旨在消除代码中的**隐式`null`检查**和**隐藏的异常**。我们使用:
- **Result\<T,E\>** 用于**明确表示成功/失败**。
- **Maybe\<T\>** 用于处理可选值，类似于"可为空但不会导致空指针异常"的类型。

通过这种方式，你可以使用**简洁、函数式的风格**链式调用安全的转换方法（`Map`、`Bind`、`Tap`）或处理结果（`Match`、`Finally`）。

**目标**：让复杂代码更**易读**、更安全，并使错误处理更加明确。  
**理念**：没有隐藏的异常或`null`带来的意外。明确返回"**失败**"或"**无值**"状态，可以选择是否使用自定义错误类型。

---

## 性能

除非句子注明了其他来源，本节的所有数字都来自[对比基准测试页面](docs/benchmarks/head-to-head.md)，该页面由脚本根据 2026-12-11 的 CI 运行结果生成。页面比较的是提交 438f452 的 NOPE 源码与 CSharpFunctionalExtensions（CFE）3.7.0。该提交包含 1.7.0 除状态传递重载（#81）以外的全部运行时改动，页面没有测量状态传递重载（它们的数字在[第 6 节](#6-需要上下文的管道)）。所有运行都在 GitHub 托管的运行器上进行，Linux x64：

| 运行时 | 已发布运行的 CPU | 页面中的位置 |
|---|---|---|
| CoreCLR，.NET 8.0.34 | AMD EPYC 9V74 | [CoreCLR net8.0](docs/benchmarks/head-to-head.md#coreclr-net80-net-8034) |
| CoreCLR，.NET 9.0.23 | Intel Xeon 6975P-C | [CoreCLR net9.0](docs/benchmarks/head-to-head.md#coreclr-net90-net-9023) |
| Unity 6000.0.85f2 IL2CPP 播放器（Release，*Faster runtime*，Managed Stripping Level Minimal） | AMD EPYC 9V45 | [Unity 6 IL2CPP](docs/benchmarks/head-to-head.md#unity-6000085f2-il2cpp-release-optimizespeed-stripping-minimal-player-il2cpp-release-linux-x64) |
| Unity 6000.0.85f2 Mono 播放器 | AMD EPYC 7763 | [Unity 6 Mono](docs/benchmarks/head-to-head.md#unity-6000085f2-mono-player-mono-linux-x64) |

如何阅读这些数字（[完整说明](docs/benchmarks/head-to-head.md#how-to-read-the-tables)）：

- 比值是 NOPE 的时间除以 CFE 的时间：小于 1 表示 NOPE 更快。只有当同一 CPU 型号上的第二次 CI 运行复现了某个比值时，页面才会发布它。
- 在 CoreCLR 上，B 是每次操作分配的字节数。在播放器上，它是关闭垃圾回收器时每次操作的堆增长量。
- **Unity 7 尚待发布（#221）。** Unity 7 播放器（7000.0.0a23，alpha 版）和在 macOS arm64 工作站上的运行还不在页面上。除非句子注明，本 README 中的数字都与 Unity 7 无关。
- 这里的任何内容都不是关于 Android、iOS 或 WebGL 的结论（#214）。

### 同步管道

一次购买：查找物品，检查等级、金币和背包，预留一个格子，折叠收据。使用 `static` lambda 时，每次购买的耗时（NOPE 在前），以及 NOPE 的时间除以 CFE 的时间：

| 场景 | Unity 6000.0.85f2 IL2CPP，Linux x64，AMD EPYC 9V45 | Unity 6000.0.85f2 Mono，Linux x64，AMD EPYC 7763 | .NET 8.0.34，Linux x64，AMD EPYC 9V74（隔离运行） |
|---|---|---|---|
| enum 错误，结果混合 | [0.35×](docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2)：60.5 ns、0 B 对 173 ns、35 B | [0.40×](docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-3)：104 ns、0 B 对 260 ns、35 B | [0.73×](docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes)：11.2 ns 对 15.3 ns，两者都是 0 B |
| enum 错误，每次购买都在第一步失败 | [0.15×](docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-2)：16.6 ns、0 B 对 110 ns、96 B | [0.25×](docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-3)：70.4 ns、0 B 对 285 ns、96 B | [0.57×](docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step)：7.96 ns 对 14.0 ns，两者都是 0 B |
| 未实现 `IEquatable<T>` 的 struct 错误，结果混合 | [0.11×](docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-2)：74.3 ns、0 B 对 699 ns、376 B | [0.06×](docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-3)：120 ns、0 B 对 1,864 ns、445 B | [0.25×](docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes)：12.7 ns、0 B 对 51.7 ns、102.375 B |

CFE 在每个成功的步骤中都用 `EqualityComparer<E>.Default` 把错误与 `default(E)` 比较，而这个比较器会对未实现 `IEquatable<E>` 的 struct 装箱；NOPE 在这里不分配。

使用捕获的 lambda 时，两个库都会分配闭包，差距随之缩小。在第一个场景中，在 .NET 8.0.34 和 .NET 9.0.23 上，NOPE 每次购买分配 152.094 B，CFE 也一样（[.NET 9.0.23 的行](docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-1)）；在两个 Unity 6000.0.85f2 播放器（Linux x64）上，NOPE 为 325 B，CFE 为 360 B。NOPE 在 Mono 播放器上耗时为 CFE 的 0.77×（549 对 717 ns，AMD EPYC 7763），在 .NET 8.0.34 上为 0.92×（29.8 对 32.5 ns，隔离运行，AMD EPYC 9V74）。在 IL2CPP 播放器上，NOPE 的行同时被标记为“wide”和“orders”，所以页面没有给出比值：各进程的中位数以 217 ns 为中心离散 ±41%，进程按目录顺序运行各场景时为 284 ns，按相反顺序运行时为 165 ns（[IL2CPP 的行](docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2)）。[状态传递重载](#6-需要上下文的管道)可以去掉闭包。

### 异步管道

一次异步购买：加载物品（异步），检查等级，检查背包后预留格子（异步），折叠收据。NOPE 运行在 UniTask 上，CFE 运行在 `Task` 上，即各自所面向的任务类型。差距的一部分来自任务类型本身的开销，所以每一行都与用同一任务类型手写的 `async` 方法并列展示（[任务类型的下限](docs/benchmarks/head-to-head.md#async-the-task-types-floors)）。

在 Unity 6000.0.85f2 Mono 播放器（Linux x64，AMD EPYC 7763）上，使用 `static` lambda：

| 场景 | UniTask 上的 NOPE | 手写的 `async UniTask` | `Task` 上的 CFE | 手写的 `async Task` | NOPE / CFE |
|---|---|---|---|---|---|
| 每一步都立即完成 | 370 ns、0 B | 214 ns、0 B | 1,739 ns、637 B | 703 ns、269 B | [0.21×](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3) |
| 每一步都挂起 | 1,854 ns、0 B | 813 ns、0 B | 6,958 ns、2,565 B | 3,383 ns、1,305 B | [0.27×](docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3) |

这一优势很大一部分来自 UniTask 更低的下限。在各自的手写方法之上，NOPE 增加 156 ns 和 1,041 ns，CFE 增加 1,037 ns 和 3,576 ns（[拆分](docs/benchmarks/head-to-head.md#async-the-task-types-floors-2)）。使用捕获的 lambda 时，比值为 0.37× 和 0.32×，NOPE 每次购买分配 341 B，CFE 分配 978 B 和 2,906 B。

在 Unity 6000.0.85f2 IL2CPP 播放器（Linux x64，AMD EPYC 9V45）上，每一步都立即完成且使用 `static` lambda 时：UniTask 上的 NOPE 为 205 ns、0 B（手写的 `async UniTask`：142 ns），`Task` 上的 CFE 为 4,334 ns、718 B（手写的 `async Task`：1,572 ns、331 B）。页面没有发布这一对的比值：它没有被复现，因为在第二次运行中，两个进程里手写的方法（twin）结果不一致，比值被暂缓。每一步都挂起的场景在 IL2CPP 上也被暂缓，直到有运行能解释它为止（[IL2CPP 的行](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)）。

在 CoreCLR 上，每一步都挂起时，UniTask 上的 NOPE 在 .NET 8.0.34（隔离运行，AMD EPYC 9V74）上，使用 `static` lambda 时耗时为 `Task` 上 CFE 的 0.90×（581 对 645 ns，手写的 `async UniTask` 为 233 ns，`async Task` 为 293 ns），使用捕获的 lambda 时为 0.91×；在 .NET 9.0.23（共享进程，Intel Xeon 6975P-C）上为 0.82× 和 0.81×。在这四种情况下，优势的大部分都来自 UniTask 更低的下限。使用 `static` lambda 时，NOPE 分配 0 B，`Task` 上的 CFE 分配 944.094 B（[.NET 8.0.34 的行](docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends)，[.NET 9.0.23 的行](docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-1)）。每一步都立即完成时，页面没有发布相对于 `Task` 上 CFE 的 CoreCLR 比值，而在 .NET 8.0.34 的原始数字中 `Task` 上的 CFE 领先。相对于 `ValueTask` 上的 CFE，UniTask 上的 NOPE 使用捕获的 lambda 和 `static` lambda 时，耗时在 .NET 8.0.34（AMD EPYC 9V74）上为它的 0.83× 和 0.82×，在 .NET 9.0.23（Intel Xeon 6975P-C）上为 0.69× 和 0.63×，四个比值都来自隔离运行并已复现（[.NET 8.0.34 的行](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)，[.NET 9.0.23 的行](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)）。另见 [CSharpFunctionalExtensions 更合适的情况](#csharpfunctionalextensions-更合适的情况)。

`Awaitable` 后端的 CPU 开销比 UniTask 后端大；它的数字也在同一节。

### 代码体积

每个库连同页面的场景一起，给 Unity 6000.0.85f2 IL2CPP 播放器（Release，*Faster runtime*，StandaloneLinux64，ELF64）增加的节（section）字节数（[代码体积](docs/benchmarks/head-to-head.md#code-size-what-each-library-adds-to-an-il2cpp-player)）：

| Managed Stripping Level | NOPE（UniTask 后端） | CFE |
|---|---:|---:|
| [Minimal](docs/benchmarks/head-to-head.md#managed-stripping-level-minimal)，Unity 对 IL2CPP 的默认值 | +3,268,008 B（代码 +1,529,728 B） | +8,167,380 B（代码 +2,732,416 B） |
| [High](docs/benchmarks/head-to-head.md#managed-stripping-level-high) | +542,088 B（代码 +279,776 B） | +409,496 B（代码 +192,496 B） |

NOPE 在 Minimal 下更小，在 High 下更大。在这两个级别下，每个库的播放器都以正确的校验和运行了所有场景。同时编译 NOPE 的两个后端（`NOPE_UNITASK` 和 `NOPE_AWAITABLE`）在 Minimal 下再增加 1,497,188 B，在 High 下为 0 B。Unity 7 的代码体积尚待发布（#221）。Unity 7 移除了 Mono，其播放器为 CoreCLR 或 IL2CPP（[positioning, 4.6](docs/design/positioning.md#46-code-size-and-stripping)）。

### 性能注意事项

这些设置和写法对数字的影响比选择哪个库更大。它们都来自 NOPE 的架构审计；除非注明其他版本，审计是在 Apple M4 Max（macOS arm64）上用 Unity 6000.3.30f1 测量 NOPE 1.4.1 的。

- **IL2CPP 代码生成。** 使用 *Faster (smaller) builds*（`Il2CppCodeGeneration.OptimizeSize`）时，同一条五步管道耗时 185.2 ns，而 *Faster runtime* 下为 15.3 ns，是 12 倍；在审计的各个场景中为 4 倍到 22 倍（IL2CPP，Release，Minimal；[P-9](docs/design/01-runtime-performance.md#p-9-il2cpp-faster-smaller-builds-costs-an-order-of-magnitude)）。库本身的任何改动都无法弥补。NOPE 是按 *Faster runtime* 设计的，上面所有 IL2CPP 数字都是这一设置。
- **从命令行构建的 Unity 7 播放器。** 由批处理模式的编辑器在没有 `-releaseCodeOptimization` 的情况下构建的 Unity 7000.0.0a23 CoreCLR 播放器，包含以 Debug 模式编译的 C#。审计的场景慢了 3 倍到 19 倍，其异步管道每次调用耗时 351.4 ns、分配 592 B，而不是 30.9 ns、0 B（[P-13](docs/design/01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default)）。在测量之前，请从 Release 模式的编辑器构建 Unity 7 播放器。这是一个 alpha 版本上的结果，Unity 7 发布前可能会改变。
- **托管代码剥离与代码体积。** 在 *Minimal* 下，即使什么都不调用，只要引用 NOPE 就会增加 53 KB 原生代码，再编译进它的 121 个 UniTask 重载又会增加 575 KB（若改为 121 个 `Awaitable` 重载则为 446 KB）。在 *High* 下，未使用的包只占 64 字节（IL2CPP，*Faster runtime*；[A-10](docs/design/02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)）。
- **struct 负载和错误上的 `IEquatable<T>`。** 结果的 `==` 和 `Equals` 会对未实现 `IEquatable<T>` 的 struct `T` 或 `E` 装箱。对带 48 字节 struct 负载的 `Result` 比较一百万次：在 Mono 播放器上每次 193.4 ns、垃圾回收 1,551 次，在 IL2CPP 播放器上 99.8 ns、623 次，在 Unity 7000.0.0a23（alpha 版）CoreCLR 播放器上 196.2 ns、78 次；而带 enum 错误的 `Result<int, ErrorCode>` 为 0.4～13.7 ns，没有回收（[P-7](docs/design/01-runtime-performance.md#p-7-equality-and-hashing)）。请在这类 struct 上实现 `IEquatable<T>`。NOPE 自己的 `Unit` 从 1.7.0 起已实现它（#102）。
- **`Awaitable` 没有无分配的快速路径。** `Awaitable<T>` 没有创建已完成值的公开工厂，所以 NOPE 的 `Awaitable` 重载仍是普通的 `async` 方法，无法像 UniTask 后端那样在每一步都已完成时跳过这部分工作（[A-4](docs/design/02-async-architecture.md#a-4-awaitable-cannot-have-an-allocation-free-fast-path)）。如果在意每次调用的开销，请使用 UniTask 后端，或在边界处使用 `awaitable.AsUniTask()`。

## CSharpFunctionalExtensions 更合适的情况

在以下情况下，CSharpFunctionalExtensions（CFE）3.7.0 是更好的选择，或者与 NOPE 相当。与[性能](#性能)一节相同，本节的 head-to-head 数字来自[基准测试页面](docs/benchmarks/head-to-head.md)的 CI 运行，即 GitHub 托管的运行器（Linux x64）。该页面列出了所有测得的 [CFE 相当或更好的情况](docs/benchmarks/head-to-head.md#where-cfe-is-as-good-or-better)。

- **你需要的不只是结果和可选值。** CFE 的 API 更广。在 CFE 的 62 个方法系列中，NOPE 有 29 个同名、9 个改名，另有 24 个是有意不提供的。CFE 还有领域建模基类（`Entity`、`ValueObject` 等）、`System.Text.Json` 转换器（在其 net8.0 资产中）、全局的 `Result.Configuration`，以及四种结果类型；NOPE 只有 `Result<T, E>`。[迁移指南](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)列出了每个系列，以及查找替换发现不了的 [15 处行为差异](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md#behaviour-differences)。
- **你的异步代码基于 `Task` 或 `ValueTask`。** CFE 的异步 API 运行在每个 .NET 运行时都有的 `Task` 和 `ValueTask` 上，不需要其他包。NOPE 的异步 API 需要 UniTask，或 Unity 6 的 `Awaitable`（[异步代码](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md#asynchronous-code)）。在 CoreCLR 上两者很接近：
    - 每一步都立即完成时，页面暂缓了相对于 `Task` 上 CFE 的比值，而在 .NET 8.0.34（AMD EPYC 9V74）的原始数字中，`Task` 上的 CFE 领先：在共享进程中，UniTask 上的 NOPE 使用捕获的 lambda 时耗时为它的 1.37×，使用 `static` lambda 时为 1.44×（[.NET 8.0.34 的行](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)）。在 .NET 8.0.34 和 .NET 9.0.23（Intel Xeon 6975P-C；[.NET 9.0.23 的行](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)）上该场景的全部八行中，NOPE 的运算符在 UniTask 下限之上增加的时间，比 CFE 的运算符在 `Task` 下限之上增加的多 9.61～51.8 ns（[拆分](docs/benchmarks/head-to-head.md#async-the-task-types-floors)）。
    - 在该场景中，`ValueTask` 上的 CFE 使用 `static` lambda 时与 NOPE 一样分配 0 B，使用捕获的 lambda 时与 NOPE 一样每次购买分配 160 B（.NET 8.0.34 和 .NET 9.0.23）。它的耗时并不更短：UniTask 上的 NOPE 使用捕获的 lambda 和 `static` lambda 时，耗时在 .NET 8.0.34（AMD EPYC 9V74）上为它的 0.83× 和 0.82×，在 .NET 9.0.23（Intel Xeon 6975P-C）上为 0.69× 和 0.63×，四个比值都来自隔离运行并已复现（[.NET 8.0.34 的行](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)，[.NET 9.0.23 的行](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)）。
    - 在 CoreCLR 上 NOPE 更快的情况（[异步管道](#异步管道)中每一步都挂起时），优势的大部分也来自 UniTask 更低的下限。
- **你使用 `Awaitable`。** 每一步都立即完成时，NOPE 的 `Awaitable` 后端的 CPU 开销比 `Task` 上的 CFE 大。在 Unity 6000.0.85f2 Mono 播放器（Linux x64，AMD EPYC 7763）上，使用 `static` lambda 时耗时为 CFE 的 1.99×（3,461 对 1,739 ns），使用捕获的 lambda 时为 1.80×；在那里，手写的 `async Awaitable` 方法耗时 1,581 ns，手写的 `async Task` 方法耗时 703 ns（[Mono 的行](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3)）。每一步都挂起时，为 CFE 的 0.75× 和 0.78×（使用 `static` lambda 时为 5,248 对 6,958 ns，手写的 `async Awaitable` 方法为 2,705 ns，`async Task` 方法为 3,383 ns；[Mono 的行](docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3)）。在 Unity 6000.0.85f2 IL2CPP 播放器（Linux x64，AMD EPYC 9V45）上，每一步都立即完成时，它耗时 12,894 ns，而 `Task` 上的 CFE 为 4,334 ns，手写方法分别为 6,172 ns（`Awaitable`）和 1,572 ns（`Task`）。这个比值没有被复现：在第二次运行中，两个进程里手写的方法（twin）结果不一致，比值被暂缓（[IL2CPP 的行](docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)）。使用 `static` lambda 时，它在两个播放器上都分配 0 B。如果需要速度，请使用 NOPE 的 UniTask 后端。
- **你依赖于回到主线程。** 在 `Result.Configuration.DefaultConfigureAwait = true` 时，`TaskCompletionSource` 在线程池线程上完成后，`Task` 上的 CFE 在 20 次中有 20 次在主线程上恢复。NOPE 不会自行切换线程，也没有这样的设置：`UniTaskCompletionSource` 在线程池线程上完成后，UniTask 上的 NOPE 与手写的 UniTask 代码一样，20 次中有 20 次在主线程之外继续。测量是在 .NET 8.0.34 上使用模拟主线程，以及在两个 Unity 6000.0.85f2 播放器（Linux x64）的主线程上进行的（[线程亲和性](docs/benchmarks/head-to-head.md#thread-affinity)）。使用 NOPE 时，请在下一步需要的地方自行回到主线程，例如 `await UniTask.SwitchToMainThread()`。
- **你的 lambda 会捕获变量。** 这时两个库分配相同的闭包：每次购买都成功时，在 .NET 8.0.34 和 .NET 9.0.23 上每次购买各分配 152.094 B，在两个 Unity 6000.0.85f2 播放器（Linux x64）上各分配 325 B。在该场景中，NOPE 在 Mono 播放器（AMD EPYC 7763；[Mono 的行](docs/benchmarks/head-to-head.md#penumok-purchase-enum-error-every-purchase-succeeds-3)）上的优势缩小到 CFE 耗时的 0.83×，CoreCLR 上的若干行没有超出离散度的差异。在同步代码中，`static` lambda 或[状态传递重载](#6-需要上下文的管道)可以去掉闭包。1.7.0 的状态传递重载只支持同步，所以需要上下文的异步步骤仍会捕获它。
- **你用 *High* 剥离。** 在 Managed Stripping Level High 下，CFE 给 Unity 6000.0.85f2 IL2CPP 播放器（Linux x64）增加 409,496 B 的节，NOPE 增加 542,088 B。在 Minimal 下，NOPE 增加的要少得多：3,268,008 B 对 8,167,380 B（[代码体积](#代码体积)）。
- **你只想要一个 `using`。** NOPE 的核心 API 分布在三个命名空间中：`NOPE.Runtime.Core.Result`、`NOPE.Runtime.Core.Maybe` 和（用于 `Unit` 的）`NOPE.Runtime.Core`；Unity 适配器和存活检查辅助方法 `WhereAlive`、`TryGetAlive` 位于可选命名空间 `NOPE.Runtime.UnityKit`。每个文件需要分别导入它用到的命名空间。CFE 把几乎全部 API 放在 `CSharpFunctionalExtensions` 中（[命名空间](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md#namespaces-and-types)）。

如果要在两者之间迁移，[迁移指南](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)对应了每个系列，包中的 *CSharpFunctionalExtensions interop* 示例可以在边界处转换结果。

## 安装方法

1. **通过Git (UPM)**:  
   在`Packages/manifest.json`中添加:
   ```json
   {
     "dependencies": {
       "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE"
     }
   }
   ```
   不加标签时，安装的是`main`的最新提交，而`main`始终是最新的发布版本。Unity会把安装的提交固定在`Packages/packages-lock.json`中，所以只有在你更新这个包时才会得到新的发布版本。

   指定版本可以附加该版本的标签。标签带有`v`前缀（是`#v1.5.0`，不是`#1.5.0`）；所有版本都列在[Releases](https://github.com/kwan3854/Unity-NOPE/releases)中:
   ```json
    {
      "dependencies": {
        "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.5.0"
      }
    }
   ```
2. **Unity包管理器 (Git)**:
    1) 打开`Window → Package Manager`
    2) 点击"+" → "Add package from git URL…"
    3) 粘贴 `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE`，若要指定版本，附加该版本的标签如 `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.5.0`。

3. **OpenUPM**:  
   在命令行中运行 `openupm add com.kwanjoong.nope`。
4. **手动下载**:  
   克隆或下载仓库，然后放置在`Packages/`或`Assets/Plugins`文件夹中。

> [!NOTE] 
> **定义符号说明**:
> - 使用`NOPE_UNITASK`启用**UniTask**集成
> - 使用`NOPE_AWAITABLE`启用Unity6+内置的**Awaitable**集成
> - 如果只需要同步功能，可以不添加任何定义符号
> - 也支持同时定义两者，但此时`async` lambda可能需要显式的返回类型（参见[同时定义两个符号](#同时定义两个符号)）

> [!NOTE]
> **经过裁剪的播放器**：NOPE没有任何包依赖，也不需要`link.xml`或`[Preserve]`。CI（[Code size and stripped players](https://github.com/kwan3854/Unity-NOPE/actions/workflows/code-size.yml)）按照游戏安装NOPE的方式构建包含NOPE的Unity 6000.0.85f2播放器，并在每个播放器中通过NOPE的同步API和UniTask API运行head-to-head套件的全部场景：Mono在Managed Stripping Level为Disabled、Minimal和High时运行，IL2CPP在Minimal和High时运行。同一个作业还为NOPE给IL2CPP播放器增加的代码大小设定预算。CSharpFunctionalExtensions 3.7.0只在使用非默认裁剪级别（Minimal或High）的Unity 6 Mono上失败：它的第一次`Result`扩展方法调用会抛出`TypeInitializationException`。在IL2CPP上，两个级别都能运行。这一失败不是由该作业测得的，而是在Unity 6000.0.85f2上另行测量的（[`mono-stripping-6000.0.85f2.txt`](docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt)）。Unity 7（7000.0.0a23，CoreCLR和IL2CPP播放器）仅在Minimal级别下用NOPE 1.4.1手动测试过（[positioning, 4.6](docs/design/positioning.md#46-code-size-and-stripping)）。

---

## 示例项目

本仓库包含一个演示NOPE库实际应用的Unity示例项目。使用示例项目的步骤:

1. 克隆整个仓库:
   ```bash
   git clone https://github.com/kwan3854/Unity-NOPE.git
   ```
2. 在Unity中打开克隆的仓库（仓库本身就是一个Unity项目）。
3. 在Unity编辑器中，导航并打开位于`Assets/NOPE_Examples/Scene/`的示例场景。
4. 运行示例场景，体验NOPE库的各种功能。
5. 学习`Assets/NOPE_Examples/Scripts/`中的示例代码。

## 从 CSharpFunctionalExtensions 迁移

大多数运算符的名称与 CSharpFunctionalExtensions 相同，但仅仅替换名称并不等于完成迁移：在 CSharpFunctionalExtensions 中，`default(Result<T, E>)` 是成功，`Result.Of` 不捕获异常；在 NOPE 中，`default` 是失败，`Result.Of` 会捕获异常。[迁移指南](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)（英文）列出了 CSharpFunctionalExtensions 3.7.0 的每个方法族在 NOPE 中对应什么，以及代码仍能编译但行为发生变化的每一处。并排运行两个库的测试保证其内容准确。

如需分步迁移，请将本包的 **CSharpFunctionalExtensions interop** 示例（Package Manager → Unity NOPE → *Samples*）导入到已经安装了 CSharpFunctionalExtensions 的项目中：它可以双向转换 Result 和 Maybe。NOPE 本身不依赖 CSharpFunctionalExtensions。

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

---

## 功能概览

- **Result<T,E>**
    - 链式方法: `Map`、`Bind`、`Tap`、`TapError`、`Ensure`、`EnsureWith`、`Check`、`MapError`、`Match`、`Finally`
    - 使用`Combine`(无值)或`CombineValues`(生成新元组/数组)组合多个结果

- **Maybe<T>**
    - "可选"类型，无需使用`null`
    - 提供`Map`、`Bind`、`Tap`、`Match`、`Where`、`Execute`等方法
    - 集成LINQ接口(`Select`、`SelectMany`、`Where`)

- **同步 ↔ 异步桥接**
    - 对于每个方法(`Bind`、`Map`等)，提供:
        - 同步→同步、同步→异步、异步→同步、异步→异步的转换
    - 与**UniTask**(`NOPE_UNITASK`)或**Awaitable**(`NOPE_AWAITABLE`)集成
    - 可以在单个链中无缝混合同步和异步操作

- **集合工具**
    - 针对`Maybe<T>`提供: `TryFind`、`TryFirst`、`TryLast`、`Choose`等

> [!NOTE]
> **同一文件中使用 R3。** R3 也声明了 `Unit` 和 `Result`，所以同时导入 `R3` 和 NOPE 命名空间的文件，会在 `Unit` 以及 `Result.Of(...)`、`Result.SuccessIf(...)` 等工厂方法上报错 CS0104（引用不明确）。在文件顶部加两行别名即可解决（[E-1](docs/design/04-ecosystem-coexistence.md#e-1-unit-and-result-collide-with-r3)）：
> ```csharp
> using Result = NOPE.Runtime.Core.Result.Result;
> using Unit = NOPE.Runtime.Core.Unit;
> ```

---

## Result\<T,E\>使用指南

### 1) 创建Result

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

### 2) Combine / CombineValues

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

### 3) SuccessIf, FailureIf, Of

- **`SuccessIf(condition, successValue, error)`**  
  → "条件为真时返回成功，否则返回失败"
- **`FailureIf(condition, successValue, error)`**  
  → "条件为真时返回失败，否则返回成功"
- **`Of(func, errorConverter)`**  
  → 包装try/catch块，如果无异常则返回成功，否则转换异常并返回失败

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

### 4) Bind, Map, MapError, Tap, Ensure, Match, Finally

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

### 5) 输出与解构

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

### 6) 需要上下文的管道

读取局部变量或参数的 lambda 会捕获它们。这样一来，C# 在构建管道的方法**每次被调用时**都会分配一个闭包对象和新的委托。在下面这样的购买管道中，这在 Unity 6000.0.85f2 的 IL2CPP 和 Mono 播放器以及 Unity 7000.0.0a23（alpha 版）的 IL2CPP 播放器上为每次调用 485～487 B，在 Unity 7000.0.0a23（alpha 版）的 CoreCLR 播放器上为 32 B（macOS arm64；见下表）。CSharpFunctionalExtensions 也以同样的方式捕获（[捕获的 lambda](#同步管道)）。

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
| `Result<T, E>` | `Map`, `Bind`, `Tap`, `Ensure(state, predicate, error)`, `Match`, `MapError`, `OrElse`, `Finally`, `TapError`, `Check`, `EnsureWith` |
| `Maybe<T>` | `Map`, `Bind`, `Tap`, `Where`, `Match(state, onValue, onNone)`, `ToResultWith(state, errorFactory)` |

每个方法的行为都与捕获了 state 的无 state 方法相同：回调在同一路径上运行、次数相同，异常原样传出。`ToResultWith` 只在 `None` 时运行工厂。

[分配测试套件](docs/testing/allocation-baseline.md#synchronous-api)断言每个状态传递重载都不分配，无论 state 是引用类型还是 `ValueTuple`：在 .NET 8 和 .NET 9 上为 0 B；在 #211 合并提交的 [CI 运行 48898215491](https://github.com/kwan3854/Unity-NOPE/actions/runs/48898215491) 的 Unity 测试作业中（Unity 2022.3.62f2、6000.0.85f2 和 6000.6.12f1 上的 Mono；6000.0.85f2 上的 IL2CPP Linux 播放器）没有分配。

它们的速度是用定位测试工具在一台工作站的四个播放器上测量的：这是 macOS arm64（Apple M4 Max）上的本地运行，而不是 CI，于 2026-12-11 使用 PR #211 的 head 4bde728 上的 NOPE 测得。管道是 70 % 成功的购买管道；每个时间是测试工具完整列表运行一次中的最小值（[报告](docs/design/experiments/positioning/results/issue81-players/README.md#results)）。[基准测试页面](#性能)还没有测量这些重载。

| 播放器 | 捕获的 lambda | `static` lambda，类的 state | `static` lambda，元组 state | `static` lambda，无上下文 |
|---|---:|---:|---:|---:|
| Unity 6000.0.85f2 IL2CPP（Release，Minimal） | 79.2 ns, 486–487 B | 19.8 ns, 0 B | 19.4 ns, 0 B | 19.7 ns |
| Unity 6000.0.85f2 Mono（剥离 Disabled） | 317.3 ns, 485–486 B | 53.7 ns, 0 B | 60.5 ns, 0 B | 53.1 ns |
| Unity 7000.0.0a23 CoreCLR（alpha 版，Minimal） | 11.7 ns, 32 B | 9.7 ns, 0 B | 9.8 ns, 0 B | 11.0 ns |
| Unity 7000.0.0a23 IL2CPP（alpha 版，Release，Minimal） | 73.0 ns, 486–487 B | 16.9 ns, 0 B | 18.7 ns, 0 B | 18.8 ns |

在 IL2CPP 上，闭包的开销取决于播放器还在运行什么：在只运行这条管道的九轮中，捕获的那一行在 Unity 6000.0.85f2 IL2CPP 播放器上为 217.8 ns，在 Unity 7000.0.0a23（alpha 版）IL2CPP 播放器上为 141.7 ns。

说明：

- **目前仅限同步。** 这些重载位于 `Result<T, E>` 和 `Maybe<T>` 上，不在 `UniTask<…>` 或 `Awaitable<…>` 接收者上，并且接收同步回调。返回任务的回调无论是否带 `async`，与状态一起使用时都无法编译：`Map(state, static (x, s) => LoadAsync(x, s))` 和 `Tap(state, async (x, s) => await SaveAsync(x, s))` 会报错误 CS0619“Reserved for #105”（同时定义两个后端时，`async` lambda 报 CS0121）。这些形式是为 #105 的异步状态传递重载预留的，这样它们以后加入时，今天能编译的任何调用都不会悄悄绑定到另一个方法。不过届时，今天能编译的少数调用会像不带状态的形式现在一样报 CS0121：与状态一起传给 `Ensure`、`OrElse` 或 `Where` 的无类型 `null`、`default` 或只抛出异常的 lambda（`Bind` 和 `Check` 仅在显式写出类型参数时）。请传入带类型的委托。传给 `Tap` 或 `TapError` 的只抛出异常的 lambda 也会报 CS0619：请带类型声明这个动作（`Action<T, TState>`）。有一种形式没有预留：接收返回无结果任务的回调的 `Finally(state, …)` 会像不带状态的 `Finally` 一样返回该任务。在异步代码中，请继续用捕获的 lambda 配合异步重载，或者先 `await` 再同步继续。任务接收者上的状态传递重载计划在 #212 中提供，接收异步回调的状态传递重载计划在 #105 中提供。
- **IL2CPP 代码体积。** 引用类型的 state 在每个方法上共享一份编译后的方法体。值类型的 state（包括元组）可能在它用到的每个方法上都有自己的一份副本。在上面的购买管道中，向已有类版本的构建再加入元组版本，节只增加了 312 B（Unity 6000.0.85f2 IL2CPP，Managed Stripping Level Minimal，macOS arm64；[定位，4.6](docs/design/positioning.md#46-code-size-and-stripping)）。
- state 位于回调之前，是第一个参数（与 R3 的 `Select(state, …)` 顺序相同）。`TState` 是最后一个类型参数，因此显式写出类型参数时，仍保持无 state 方法的顺序。

---

## Maybe\<T\>使用指南

`Maybe<T>`表示一个可选值（类似于`Nullable<T>`但没有装箱和空检查的问题）。

```csharp
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => 无值
```

### 1) 创建Maybe

```csharp
// 基本创建方法
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => 无值

// 从可空类型创建
int? nullableInt = 10;
Maybe<int?> m3 = Maybe<int?>.From(nullableInt); // => HasValue=true
Assert.IsTrue(m3.HasValue);

nullableInt = null;
Maybe<int?> m4 = Maybe<int?>.From(nullableInt); // => 无值
Assert.IsFalse(m4.HasValue);
```

### 2) 核心Maybe方法

- **Map**: 如果有值则转换该值。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<string> m2 = m1.Map(x => $"值是 {x}");
  
  Assert.IsTrue(m2.HasValue);
  Assert.AreEqual("值是 10", m2.Value);
  
  Maybe<int> m3 = Maybe<int>.None;
  Maybe<string> m4 = m3.Map(x => $"值是 {x}");
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Bind**: 将值转换为另一个`Maybe<T>`。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<string> m2 = m1.Bind(x => Maybe<string>.From($"值是 {x}"));
  
  Assert.IsTrue(m2.HasValue);
  Assert.AreEqual("值是 10", m2.Value);
  
  Maybe<int> m3 = Maybe<int>.None;
  Maybe<string> m4 = m3.Bind(x => Maybe<string>.From($"值是 {x}"));
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Tap**: 如果有值则执行副作用，不改变原值。
  ```csharp
  Maybe<int> m1 = 10;
  m1.Tap(x => Console.WriteLine($"值 = {x}"));
  
  Maybe<int> m2 = Maybe<int>.None;
  m2.Tap(x => Console.WriteLine($"值 = {x}")); // 不会输出任何内容
  ```

- **Match**: 将`Maybe<T>`转换为单一结果。
  ```csharp
  Maybe<int> m1 = 10;
  string result1 = m1.Match(
      onValue: val => $"值 = {val}",
      onNone: () => "无值"
  );
  
  Assert.AreEqual("值 = 10", result1);
  
  Maybe<int> m2 = Maybe<int>.None;
  string result2 = m2.Match(
      onValue: val => $"值 = {val}",
      onNone: () => "无值"
  );
  
  Assert.AreEqual("无值", result2);
  ```

- **Where**: 如果`HasValue`但不满足条件，则变为None。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<int> m2 = m1.Where(x => x > 5);
  
  Assert.IsTrue(m2.HasValue);
  
  Maybe<int> m3 = 3;
  Maybe<int> m4 = m3.Where(x => x > 5);
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Execute**: 如果Maybe<T>有值则执行操作。
  ```csharp
    Maybe<int> m1 = 10;
    m1.Execute(val => Console.WriteLine($"将会打印: {val}"));
    Assert.AreEqual(10, m1.Value);
    
    Maybe<int> m2 = Maybe<int>.None;
    m2.Execute(val => Console.WriteLine($"不会打印: {val}"));
    Assert.IsFalse(m2.HasValue);
  ```

- **Or**: 如果无值则提供默认值。
  ```csharp
    Maybe<int> m1 = 10;
    Maybe<int> maybeValue1 = m1.Or(0);
  
    Assert.AreEqual(10, maybeValue1.Value);
  
    Maybe<int> m2 = Maybe<int>.None;
    var maybeValue2 = m2.Or(0);
  
    Assert.AreEqual(0, maybeValue2.Value);
  ```

- **GetValueOrThrow**, **GetValueOrDefault**: 直接提取值。
  ```csharp
  Maybe<int> m1 = 10;
  int value1 = m1.GetValueOrThrow(); // 有值，返回10
  
  Assert.AreEqual(10, value1);
  
  Maybe<int> m2 = Maybe<int>.None;
  int value2 = m2.GetValueOrDefault(0); // 无值，返回提供的默认值0
  
  Assert.AreEqual(0, value2);
  ```

- **OrElse**: 如果无值，通过函数提供备用的Maybe<T>。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<int> result1 = m1.OrElse(() => Maybe<int>.From(100));
  
  Assert.AreEqual(10, result1.Value);  // 原始值
  
  Maybe<int> m2 = Maybe<int>.None;
  Maybe<int> result2 = m2.OrElse(() => Maybe<int>.From(100));
  
  Assert.AreEqual(100, result2.Value);  // 备用值
  
  // 当Maybe无值时也可以返回Result<T,E>
  Maybe<int> m3 = Maybe<int>.None;
  Result<int, string> result3 = m3.OrElse(() => 
      Result<int, string>.Failure("未找到值"));
  
  Assert.IsTrue(result3.IsFailure);
  ```

- **ToResult**: 将Maybe<T>转换为Result<T,E>，无值时使用提供的错误。
  ```csharp
  Maybe<int> m1 = 10;
  Result<int, string> result1 = m1.ToResult("无值");
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);
  
  Maybe<int> m2 = Maybe<int>.None;
  Result<int, string> result2 = m2.ToResult("无值");
  
  Assert.IsTrue(result2.IsFailure);
  Assert.AreEqual("无值", result2.Error);
  ```

### 3) 集合辅助方法

我们提供返回`Maybe<T>`的**集合**辅助方法:

- `dict.TryFind(key) -> Maybe<TValue>`
  ```csharp
  Dictionary<string, int> dict = new() { { "apple", 10 }, { "banana", 5 } };
  Maybe<int> found = dict.TryFind("banana");
  
  Assert.IsTrue(found.HasValue);
  Assert.AreEqual(5, found.Value);
  
  Maybe<int> notFound = dict.TryFind("cherry");
  
  Assert.IsFalse(notFound.HasValue);
  ```

- `source.TryFirst()`, `source.TryLast()` → Maybe<T>
  ```csharp
  List<int> list = new() { 1, 2, 3 };
  Maybe<int> first = list.TryFirst();
  
  Assert.IsTrue(first.HasValue);
  Assert.AreEqual(1, first.Value);
  
  Maybe<int> last = list.TryLast();
  
  Assert.IsTrue(last.HasValue);
  Assert.AreEqual(3, last.Value);
  
  List<int> emptyList = new();
  Maybe<int> none = emptyList.TryFirst();
  
  Assert.IsFalse(none.HasValue);
  ```

- `Choose(...)`从`Maybe<T>`序列中过滤出有值的项目。
  ```csharp
  List<Maybe<int>> list = new() { Maybe<int>.From(1), Maybe<int>.None, Maybe<int>.From(3) };
  List<int> chosen = list.Choose().ToList();
  
  Assert.AreEqual(2, chosen.Count);
  Assert.AreEqual(1, chosen[0]);
  Assert.AreEqual(3, chosen[1]);
  ```

### 4) LINQ集成

我们实现了`Select`, `SelectMany`, `Where`接口，因此你可以使用LINQ查询语法:
```csharp
Maybe<int> maybeNum = 50;
var query =
    from x in maybeNum
    where x > 10
    select x * 2;
// => Maybe(100)
```

### 5) Unity 对象存活检查（已销毁的对象）

在 Unity 中，已销毁的 `UnityEngine.Object` 仍然持有一个非 null 的 C# 包装引用（"假 null"）。为了 1.x 的向后兼容，`Maybe<T>.From(destroyedObject)` 和 `Maybe<T>` 的相等比较不会把已销毁的 Unity 对象当作 `None`。

持有 `UnityEngine.Object`（或运行时值可能是 `UnityEngine.Object` 的接口或 `object`）时，请使用可选的存活检查辅助方法：

- **`Maybe<T>.FromAlive(value)`**（位于 `NOPE.Runtime.Core.Maybe`）— 当 `value` 为 `null` 或已销毁的 `UnityEngine.Object` 时返回 `Maybe<T>.None`；否则返回 `Maybe<T>.From(value)`。
- **`maybe.WhereAlive()`**（位于可选命名空间 **`NOPE.Runtime.UnityKit`**）— 在调用时检查存活，如果 `maybe` 是 `None` 或其值已被销毁则返回 `Maybe<T>.None`，否则返回 `maybe`。还为可能在 `await` 边界期间被销毁的值提供了 `UniTask<Maybe<T>>`（`NOPE_UNITASK`）和 `Awaitable<Maybe<T>>`（`NOPE_AWAITABLE`）重载。
- **`maybe.TryGetAlive(out T value)`**（位于可选命名空间 **`NOPE.Runtime.UnityKit`**）— 在调用时检查存活；存活时返回 `true` 并输出 `value`，为 `None` 或已销毁时返回 `false`，且 `value = default`。

导入 `using NOPE.Runtime.UnityKit;` 即可使用 `WhereAlive` 和 `TryGetAlive`。把这些扩展放在 `NOPE.Runtime.UnityKit` 中，可以保证只导入 `NOPE.Runtime.Core.Maybe` 并使用项目自定义 `WhereAlive` / `TryGetAlive` 扩展的现有代码不会遇到 `CS0121` 或悄悄的重新绑定，也避免在 `NOPE.Runtime.*` 内部遮蔽根命名空间 `Unity.*`。

```csharp
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit; // 使用 WhereAlive 和 TryGetAlive 时导入

// Update / LateUpdate 中的守卫写法（TryGetAlive 不分配；每次调用都检查）:
private Maybe<Transform> _target;

void LateUpdate()
{
    if (_target.TryGetAlive(out var target))
        transform.LookAt(target);
}

// 创建与函数式链式调用:
Maybe<ITarget> enemy = Maybe<ITarget>.FromAlive(enemyBehaviour);
Vector3 pos = _target
    .WhereAlive()
    .Map(t => t.position)
    .GetValueOrDefault(Vector3.zero);

// 异步链（NOPE_UNITASK / NOPE_AWAITABLE）:
Maybe<Transform> live = await FindTargetAsync().WhereAlive();
```

注意:
- **主线程:** 持有 `UnityEngine.Object` 时，请在 Unity 主线程上调用 `FromAlive`、`WhereAlive` 和 `TryGetAlive`（与任何 `UnityEngine.Object` 访问一样）。在 Unity 编辑器中（在 6000.0 和 6000.3 上观察到），对于 `GameObject` 或 `Transform` 这类非脚本的已销毁对象，Unity 的 `== null` 检查在主线程之外会抛出 `InvalidOperationException`。异步的 `WhereAlive()` **不会**切换线程：它在完成接收者的那个线程上检查存活，所以如果上游任务在后台线程上完成，请在调用 `WhereAlive()` 之前回到主线程。
- 存活状态在每次调用时检查，不做缓存，所以 `Object.Destroy(obj)` 之后的对象在当前帧内仍然存活，到下一帧才变为 `None`（而 `Object.DestroyImmediate(obj)` 会立即变为 `None`）。
- 适用于 `T : UnityEngine.Object`、接口和 `object`，且不会调用用户对 `Equals(null)` 的重写。
- `Maybe<T>.From` 和 `Maybe<T>` 的相等性（`==`、`Equals`、`GetHashCode`）保持不变；对 `FromAlive` 或 `WhereAlive` 返回的 `Maybe<T>`，相等性和哈希遵循存活状态（`maybe.WhereAlive() == Maybe<T>.None`）。
- 在 Unity 之外（`!UNITY_5_3_OR_NEWER`），所有非 null 的值都视为存活，核心保持不依赖引擎。如果你把 NOPE 的运行时源码放进 `"noEngineReferences": true` 的自定义 Unity `.asmdef` 中，请排除 `Maybe.Alive.cs` 和 `MaybeAliveExtensions.cs`，以及 Unity 适配器 `Runtime/Core/Unity/NopeJson.cs` 和 `NopeWebRequest*.cs`（或删除 `com.unity.modules.unitywebrequest` 和 `com.unity.modules.jsonserialize` 的 `versionDefines`），因为只要这些模块存在，适配器就会使用 `UnityEngine`。

---

## 异步支持

### NOPE_UNITASK 与 NOPE_AWAITABLE

如果定义了**`NOPE_UNITASK`**，我们会为Map/Bind等方法添加`UniTask<Result<T,E>>` / `UniTask<Maybe<T>>`重载。  
如果定义了**`NOPE_AWAITABLE`**(Unity6+)，我们会添加`Awaitable<Result<T,E>>` / `Awaitable<Maybe<T>>`重载。

脚本定义符号是按构建目标分别保存的（Player Settings → *Other Settings* → *Scripting Define Symbols*）。在 Standalone 上定义了 `NOPE_UNITASK` 的项目，切换到 Android 后会失去异步重载，构建会因异步调用处的编译错误而停止。请为你发布的每个构建目标都定义该符号（[K-1](docs/design/03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)）。

### 同时定义两个符号

支持同时定义`NOPE_UNITASK`和`NOPE_AWAITABLE`。此时许多异步重载会各有两个，一个用于`UniTask`，一个用于`Awaitable`，而`async` lambda本身没有返回类型。如果调用中没有其他部分确定后端，C#就无法选择，并报告CS0121（"The call is ambiguous"）。把`async` lambda传给以下方法时会出现这种情况:

- 普通（非任务）`Result<T, E>`或`Maybe<T>`上的方法（`Map`、`Bind`、`Tap`、`Match`等），
- 普通（非任务）序列上的方法（使用异步谓词的`TryFirst` / `TryLast`，使用异步选择器的`Choose`），
- 静态工厂方法：`Result.Of`、`Result.SuccessIf`、`Result.FailureIf`。

在任务（`UniTask`或`Awaitable`）上调用时，后端已经确定，所以`async` lambda照常编译：`uniTaskResult.Map(async x => await LoadAsync(x))`绑定到`UniTask`重载。

同时定义两个符号时各种参数绑定到哪里（#159）。用Unity 6000.0.85f2（Roslyn 4.3.1）和C# 9的.NET SDK的编译器测得，两者的消息相同；Unity 7 alpha的编译器（7000.0.0a23，Roslyn 5.6.0）在C# 9和默认的C# 14下也报告了相同的37处（在1.7.0加入`TapError`和`Check`之前测得，新增的2处形式相同）。[`Assets/Tests/BothDefines/BothDefinesCallSites.cs`](Assets/Tests/BothDefines/BothDefinesCallSites.cs)包含此表各行和各接收者上每个接受回调的异步运算符系列的598个调用：能编译的559个各自固定了所绑定的重载，其余39个报CS0121。CI会编译它并检查这两者:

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

### 同步 ↔ 异步桥接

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

---

## Unity 适配器: UnityWebRequest 与 JsonUtility

`NOPE.Runtime.UnityKit` 把 `UnityWebRequest` 和 `JsonUtility` 的失败作为 `Result` 返回，并只使用一种错误类型 `NopeError`（`Kind`、`Message`、`ResponseCode`），因此下载和解析可以用一个普通的 `Bind` 串起来：

```csharp
using NOPE.Runtime.UnityKit;

Result<SaveData, NopeError> save = await NopeWebRequest.GetTextUniTask(url, ct)   // or GetTextAwaitable
    .Bind(json => NopeJson.FromJson<SaveData>(json));

if (save.IsFailure && save.Error.Kind == NopeErrorKind.ProtocolError && save.Error.ResponseCode == 404)
    { /* not found */ }
```

| API | 成功 | 失败（`NopeErrorKind`） |
|---|---|---|
| `NopeWebRequest.GetTextUniTask` / `GetBytesUniTask`（`…Awaitable`） | 响应体（没有响应体时为 `""` 或空数组，绝不是 `null`） | `ConnectionError`、`ProtocolError`（带 `ResponseCode`） |
| `NopeWebRequest.SendUniTask(request)`（`SendAwaitable`） | 同一个请求，用于读取其处理器 | `ConnectionError`、`ProtocolError`、`DataProcessingError` |
| `request.ToResult()`（在 `yield return request.SendWebRequest()` 之后） | 同一个请求 | 同上 |
| `NopeJson.FromJson<T>(json)`、`NopeJson.FromJsonOverwrite(json, obj)` | 对象 | `EmptyJson`（`null`、`""` 或空白）、`InvalidJson`（带 `JsonUtility` 的消息） |

**需要请求头、POST、超时或服务器的错误响应体时，请使用 `Send*`。** `GetText*` / `GetBytes*` 会释放（dispose）它们的请求，所以在 `ProtocolError` 之后，响应体和响应头已经没有了。使用 `Send*` 时请求归你所有，失败后仍然可以读取：

```csharp
using (var request = UnityWebRequest.Post(url, json, "application/json"))
{
    request.SetRequestHeader("Authorization", "Bearer " + token);
    request.timeout = 10; // seconds; a timeout is a ConnectionError

    var sent = await NopeWebRequest.SendUniTask(request, ct);   // or SendAwaitable
    if (sent.IsFailure && sent.Error.Kind == NopeErrorKind.ProtocolError)
    {
        string errorBody = request.downloadHandler.text;           // e.g. the server's JSON error
        string retryAfter = request.GetResponseHeader("Retry-After");
    }

    Result<Reply, NopeError> reply = sent.Bind(r => NopeJson.FromJson<Reply>(r.downloadHandler.text));
}
```

- **所有权。** `GetText*` / `GetBytes*` 创建请求并总是释放它。`Send*` 和 `ToResult` 从不释放：请求归你所有（`using`）。不要在 `Send*` 等待期间释放请求，请改为取消。
- **取消不是失败。** 已取消的令牌会中止（abort）请求并抛出 `OperationCanceledException`，它永远不会变成 `NopeError`。在其他线程上取消的令牌（`CancelAfter`）会在主线程上中止请求。异常在 Unity 完成被中止的请求时才到达，而不是在取消的那一刻。
- **Bug 仍然是异常**：`null` 的 url、请求或对象，发送两次的请求，在请求完成前调用 `ToResult`。
- **Unity 自身的异常会直接传出。** 对于无法解析的 URL（`"http://"`、`"http://[bad"`），`UnityWebRequest.Get` 抛出 `UriFormatException`；向不是回环地址的主机发送明文 `http://` 时，除非 *Player Settings › Allow downloads over HTTP* 允许，否则抛出 `InvalidOperationException`（"Insecure connection not allowed"）。其他格式错误的 URL（`""`、`"not a url"`）以 `ConnectionError` 返回。来自远程配置的 URL 是数据：调用前请用 `Uri.TryCreate` 检查。
- **`Success` 就是 Unity 报告的结果。** `DataProcessingError` 来自会解码的处理器（AssetBundle、纹理、音频）收到无法解码的数据时；`GetText*` / `GetBytes*` 使用缓冲区，从不返回它。`ReceiveData` 返回 `false` 的 `DownloadHandlerScript` 在 Unity 2022.3 和 6000.0 上以 `Success` 结束（从 6000.6 起为 `DataProcessingError`），因此这样的处理器必须自己记录失败状态。`ConnectionError` 也包括重定向次数过多（"Redirect limit exceeded"，最后一个 3xx 状态码在 `ResponseCode` 中）。
- **JSON。** 只有空白的文本与 `""` 一样是 `EmptyJson`。开头的一个字节顺序标记（U+FEFF）会被忽略：响应体以 UTF-8 BOM 开头时，`downloadHandler.text` 会保留它，而 `JsonUtility` 会拒绝它。`JsonUtility` 无法创建的类型（`MonoBehaviour` 或 `ScriptableObject` 等 `UnityEngine.Object`、抽象类、接口）对任何文本都是 `InvalidJson`：这是把该调用测试一次就能发现的 bug，所以在没有这样的测试之前，不要把所有 `InvalidJson` 都当作损坏的文件。`JsonUtility` 不填充的类型（`int`、`List<T>`、`Dictionary<,>`）会得到空值或默认值的成功结果，类型不符的成员也不会被报告（`int` 字段遇到字符串时为 0）：请用 `Ensure` 或 `Bind` 验证内容。
- **命名空间。** 这里的一切（类型和 `ToResult` 扩展方法）都在可选的命名空间 `NOPE.Runtime.UnityKit` 中；`NOPE.Runtime.Core.Result` 和 `NOPE.Runtime.Core.Maybe` 不会增加新的扩展方法。你自己写的 `ToResult(this UnityWebRequest)` 仍然有效：不导入 `NOPE.Runtime.UnityKit` 的文件不受影响，调用方自身命名空间中的辅助方法即使导入了也优先。同时导入 `NOPE.Runtime.UnityKit` 和另一个含有此类辅助方法的命名空间的文件会得到 CS0121；请限定调用或去掉一个导入。最后一段是 `UnityKit` 而不是 `Unity`，因此在命名空间位于 `NOPE.Runtime` 之下的代码中，`Unity.Collections` 或 `Unity.Mathematics` 仍能正常解析。
- **编译位置。** 适配器属于 `NOPE.Runtime` 程序集（无需新的程序集引用）。`NopeError` 和同步适配器不需要 define；请求方法分别用于 `NOPE_UNITASK`（`…UniTask`）和 `NOPE_AWAITABLE`（`…Awaitable`）。禁用了内置模块 `com.unity.modules.unitywebrequest` 或 `com.unity.modules.jsonserialize` 的项目仍可编译，只是没有对应的适配器。
- **不使用时的成本。** 它们会编译进所有包含这些模块的项目，所以从不调用它们的 IL2CPP 构建也会带着它们：在 *Minimal* 托管代码剥离（Unity 的 IL2CPP 默认值）下约 +50 KB 代码，使用 `NOPE_AWAITABLE` 时最多约 +150 KB（在两个测量项目中分别为 +83 KB 和 +150 KB；macOS arm64，Unity 6000.0.85f2；在 [PR #151](https://github.com/kwan3854/Unity-NOPE/pull/151) 中测得）。在 *High* 剥离级别下不留下任何代码：无论有没有适配器，`GameAssembly` 的大小都逐字节相同。未测量：UniTask 版本，以及在 iOS、Android 和 WebGL 上由 *Strip Engine Code* 移除的原生引擎模块（`UnityWebRequest`、`JSONSerialize`），因为没有安装这些平台的构建支持；这些模块启用期间，`NOPE.Runtime` 会引用它们。
- **使用时的成本。** 成功路径上没有适配器自身的分配：`ToResult` 和 `NopeError` 不分配任何内存，一个请求只分配 Unity 为它分配的内容。

设计与完整行为：[docs/design/09-unity-adapters.md](docs/design/09-unity-adapters.md)，[行为契约第 13 节](docs/testing/behavior-contract.md#13-unity-adapters-added-in-147)。

---

## 分析器

包内附带两个 Roslyn 分析器（`Runtime/Analyzers/NOPE.Analyzers.dll`）。无需安装：Unity 会在引用 `NOPE.Runtime` 的程序集中运行它们，Unity 2022.3、6000.0、6000.6 和 Unity 7 alpha 都能加载。`NOPE.Runtime` 会被自动引用，所以范围是 `Assembly-CSharp` 以及 `.asmdef` 引用了 `NOPE.Runtime` 的所有程序集。不引用 `NOPE.Runtime` 的程序集不会收到任何报告，DLL 也不会被复制到播放器构建中。

| 规则 | 默认 | 报告的内容 |
|---|---|---|
| `NOPE001` | Warning | 语句丢弃了 `Result<T, E>`，失败会因此消失。结果包在 `Task`、`ValueTask`、`UniTask` 或 `Awaitable` 中时同样报告，无论是否 `await`。 |
| `NOPE002` | 关闭 | 含有 `await` 的 `try` 块后面跟着 `catch (Exception)` 或不带类型的 `catch`。取消被等待的操作会抛出 `OperationCanceledException`，而这个 catch 把它当作普通失败处理。 |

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
- `NOPE002`：带任何 `when` 筛选器的 catch；前面已有接收所有 `OperationCanceledException` 的子句的 catch（不带筛选器的 `catch (OperationCanceledException)`、`catch (Exception e) when (e is OperationCanceledException)`，或 UniTask 的 `when (e.IsOperationCanceledException())`）；前面有 `catch (OperationCanceledException) when (token.IsCancellationRequested)` 这类查看 `CancellationToken` 的筛选器子句的 catch（这是区分自身取消与超时的常见写法）；重新抛出的 catch 块（`throw;`、`throw e;`、抛出 `OperationCanceledException`、`ExceptionDispatchInfo.Capture(e).Throw()`，也包括块内 `try`/`finally` 中的抛出）；检查取消的 catch 块（`OperationCanceledException`、`IsCancellationRequested`、`ThrowIfCancellationRequested`、UniTask 的 `IsOperationCanceledException()`）；自身没有 `await`，或只 await UniTask 的 `SuppressCancellationThrow()`（它把取消作为值返回）的 `try` 块；更窄的 catch，例如 `catch (IOException)`。

**已知的局限。**

- 任务一旦被当作不带值的任务使用，`NOPE001` 就看不到结果了：`Task t = SaveAsync(); await t;`、方法 `Task Run() => SaveAsync();`、`Func<Task> f = () => SaveAsync();`、`await SaveUniTask().AsUniTask();`。它也不查看其他值的内部：元组、数组、`Task.WhenAll(...)`、`SuppressCancellationThrow()`、`Maybe<Result<T, E>>`。`Maybe<T>` 和其他库的结果类型不在范围内。
- 对于结果任务，`NOPE001` 会报告 `await Task.WhenAny(a, b);`，因为这条语句丢弃了最先完成的任务。如果之后会读取这些任务，请写成 `_ = await Task.WhenAny(a, b);`。
- `NOPE002` 只看捕获所有异常的 catch：`catch (SystemException)` 同样会吞掉取消，但不会被报告。它不判断条件：`if (e is IOException) throw;` 算作重新抛出。它信任查看令牌的筛选器：在 `catch (OperationCanceledException) when (token.IsCancellationRequested)` 之后，其他令牌的取消会到达捕获所有异常的 catch，而不会被报告。即使内层 `try` 自己处理了取消，其中的 `await` 仍算作外层 `try` 的 `await`。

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
- `Assets/Default.globalconfig` 同样作用于所有程序集，`.asmdef` 旁边的 `.globalconfig` 会在该程序集中取代它。ruleset 不会取代 `.globalconfig`，所以一条规则只写在两个文件中的一个里。
- `Action` 可以是 `Error`、`Warning`、`Info`、`Hidden` 或 `None`（关闭）。`.globalconfig` 中的值是 `error`、`warning`、`suggestion`、`silent` 和 `none`。
- 两条规则的类别都是 `NOPE`。`dotnet_analyzer_diagnostic.category-NOPE.severity` 设置 `NOPE001`；针对其他类别的行不会影响这两条规则。
- 在用 `-warnaserror+` 编译的程序集中，同一个 `csc.rsp` 里的 `-warnaserror-:NOPE001` 让 `NOPE001` 保持为警告。`-warnaserror+:NOPE002` 指名了规则，所以会把它作为错误打开。

**只抑制一处。** 用 `#pragma warning disable NOPE001` 包住相关行，或在成员上加 `[SuppressMessage("NOPE", "NOPE001")]`。`csc.rsp` 中的 `-nowarn:NOPE001` 会在该程序集中关闭这条规则。

---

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

---

## API参考

**Result\<T,E\>**
- **Combine** / **CombineValues**
- **SuccessIf**, **FailureIf**, **Of**
- **Bind**, **Map**, **MapError**, **Tap**, **TapError**, **Ensure**, **EnsureWith**, **Check**, **Match**, **Finally**, **Or**, **OrElse**, **GetValueOrDefault**
- 接收状态的重载：**Map**, **Bind**, **Tap**, **Ensure**, **EnsureWith**, **Match**, **MapError**, **OrElse**, **Finally**, **TapError**, **Check**（[需要上下文的管道](#6-需要上下文的管道)）
- **BindSafe**, **MapSafe**, **TapSafe**
- 用于同步→异步桥接的重载

**Maybe\<T\>**
- **Map**, **Bind**, **Tap**, **Match**, **Finally**
- **Where**, **TryGetValue**, **FromAlive**, **Execute**, **Or**, **OrElse**, **ToResult**, **ToResultWith**, **GetValueOrThrow**, **GetValueOrDefault** 等（以及 `NOPE.Runtime.UnityKit` 中可选的 Unity 存活检查扩展 **WhereAlive** 和 **TryGetAlive**）
- 接收状态的重载：**Map**, **Bind**, **Tap**, **Where**, **Match**, **ToResultWith**（[需要上下文的管道](#6-需要上下文的管道)）
- 集合操作: **TryFind**, **TryFirst**, **TryLast**, **Choose**
- LINQ操作符: **Select**, **SelectMany**, **Where**

**Unity 适配器**（`NOPE.Runtime.UnityKit`）
- **NopeWebRequest**: **GetTextUniTask** / **GetBytesUniTask** / **SendUniTask**、**Awaitable** 版本、**ToResult**
- **NopeJson**: **FromJson**、**FromJsonOverwrite**。错误类型 **NopeError** / **NopeErrorKind**

> 完整API列表请查看`NOPE.Runtime.Core.Result` / `NOPE.Runtime.Core.Maybe` / `NOPE.Runtime.UnityKit`中的源代码文件

---

## 许可证

**MIT**许可证  
欢迎贡献和提交PR

---