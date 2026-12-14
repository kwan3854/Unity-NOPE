# CSharpFunctionalExtensions 更合适的情况

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../when-cfe-is-better.md) · [한국어](../ko/when-cfe-is-better.md) · [日本語](../ja/when-cfe-is-better.md) · **中文**</sub>

在以下情况下，CSharpFunctionalExtensions（CFE）3.7.0 是更好的选择，或者与 NOPE 相当。与[性能](performance.md)页相同，本页的 head-to-head 数字来自[基准测试页面](../../../../docs/benchmarks/head-to-head.md)的 CI 运行，即 GitHub 托管的运行器（Linux x64）。该页面列出了所有测得的 [CFE 相当或更好的情况](../../../../docs/benchmarks/head-to-head.md#where-cfe-is-as-good-or-better)。

## 你需要的不只是结果和可选值

CFE 的 API 更广。在 CFE 的 62 个方法系列中，NOPE 有 29 个同名、9 个改名，另有 24 个是有意不提供的。CFE 还有领域建模基类（`Entity`、`ValueObject` 等）、`System.Text.Json` 转换器（在其 net8.0 资产中）、全局的 `Result.Configuration`，以及四种结果类型；NOPE 只有 `Result<T, E>`。[迁移指南](../migrating-from-csharpfunctionalextensions.md)列出了每个系列，以及查找替换发现不了的 [15 处行为差异](../migrating-from-csharpfunctionalextensions.md#behaviour-differences)。

## 你的异步代码基于 `Task` 或 `ValueTask`

CFE 的异步 API 运行在每个 .NET 运行时都有的 `Task` 和 `ValueTask` 上，不需要其他包。NOPE 的异步 API 需要 UniTask，或 Unity 6 的 `Awaitable`（[异步代码](../migrating-from-csharpfunctionalextensions.md#asynchronous-code)）。在 CoreCLR 上两者很接近：

- 每一步都立即完成时，页面暂缓了相对于 `Task` 上 CFE 的比值，而在 .NET 8.0.34（AMD EPYC 9V74）的原始数字中，`Task` 上的 CFE 领先：在共享进程中，UniTask 上的 NOPE 使用捕获的 lambda 时耗时为它的 1.37×，使用 `static` lambda 时为 1.44×（[.NET 8.0.34 的行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)）。在 .NET 8.0.34 和 .NET 9.0.23（Intel Xeon 6975P-C；[.NET 9.0.23 的行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)）上该场景的全部八行中，NOPE 的运算符在 UniTask 下限之上增加的时间，比 CFE 的运算符在 `Task` 下限之上增加的多 9.61～51.8 ns（[拆分](../../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors)）。
- 在该场景中，`ValueTask` 上的 CFE 使用 `static` lambda 时与 NOPE 一样分配 0 B，使用捕获的 lambda 时与 NOPE 一样每次购买分配 160 B（.NET 8.0.34 和 .NET 9.0.23）。它的耗时并不更短：UniTask 上的 NOPE 使用捕获的 lambda 和 `static` lambda 时，耗时在 .NET 8.0.34（AMD EPYC 9V74）上为它的 0.83× 和 0.82×，在 .NET 9.0.23（Intel Xeon 6975P-C）上为 0.69× 和 0.63×，四个比值都来自隔离运行并已复现（[.NET 8.0.34 的行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)，[.NET 9.0.23 的行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)）。
- 在 CoreCLR 上 NOPE 更快的情况（[异步管道](performance.md#异步管道)中每一步都挂起时），优势的大部分也来自 UniTask 更低的下限。
## 你使用 `Awaitable`

每一步都立即完成时，NOPE 的 `Awaitable` 后端的 CPU 开销比 `Task` 上的 CFE 大。在 Unity 6000.0.85f2 Mono 播放器（Linux x64，AMD EPYC 7763）上，使用 `static` lambda 时耗时为 CFE 的 1.99×（3,461 对 1,739 ns），使用捕获的 lambda 时为 1.80×；在那里，手写的 `async Awaitable` 方法耗时 1,581 ns，手写的 `async Task` 方法耗时 703 ns（[Mono 的行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3)）。每一步都挂起时，为 CFE 的 0.75× 和 0.78×（使用 `static` lambda 时为 5,248 对 6,958 ns，手写的 `async Awaitable` 方法为 2,705 ns，`async Task` 方法为 3,383 ns；[Mono 的行](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3)）。在 Unity 6000.0.85f2 IL2CPP 播放器（Linux x64，AMD EPYC 9V45）上，每一步都立即完成时，它耗时 12,894 ns，而 `Task` 上的 CFE 为 4,334 ns，手写方法分别为 6,172 ns（`Awaitable`）和 1,572 ns（`Task`）。这个比值没有被复现：在第二次运行中，两个进程里手写的方法（twin）结果不一致，比值被暂缓（[IL2CPP 的行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)）。使用 `static` lambda 时，它在两个播放器上都分配 0 B。如果需要速度，请使用 NOPE 的 UniTask 后端。

## 你依赖于回到主线程

在 `Result.Configuration.DefaultConfigureAwait = true` 时，`TaskCompletionSource` 在线程池线程上完成后，`Task` 上的 CFE 在 20 次中有 20 次在主线程上恢复。NOPE 不会自行切换线程，也没有这样的设置：`UniTaskCompletionSource` 在线程池线程上完成后，UniTask 上的 NOPE 与手写的 UniTask 代码一样，20 次中有 20 次在主线程之外继续。测量是在 .NET 8.0.34 上使用模拟主线程，以及在两个 Unity 6000.0.85f2 播放器（Linux x64）的主线程上进行的（[线程亲和性](../../../../docs/benchmarks/head-to-head.md#thread-affinity)）。使用 NOPE 时，请在下一步需要的地方自行回到主线程，例如 `await UniTask.SwitchToMainThread()`。

## 你的 lambda 会捕获变量

这时两个库分配相同的闭包：每次购买都成功时，在 .NET 8.0.34 和 .NET 9.0.23 上每次购买各分配 152.094 B，在两个 Unity 6000.0.85f2 播放器（Linux x64）上各分配 325 B。在该场景中，NOPE 在 Mono 播放器（AMD EPYC 7763；[Mono 的行](../../../../docs/benchmarks/head-to-head.md#penumok-purchase-enum-error-every-purchase-succeeds-3)）上的优势缩小到 CFE 耗时的 0.83×，CoreCLR 上的若干行没有超出离散度的差异。在同步代码中，`static` lambda 或[状态传递重载](result.md#6-需要上下文的管道)可以去掉闭包。1.7.0 的状态传递重载只支持同步；自 1.8.0 起，`Result` 的 `Map`、`Bind`、`Tap`、`Ensure` 和 `Match` 在异步步骤中也接收 state。

## 你用 *High* 剥离

在 Managed Stripping Level High 下，CFE 给 Unity 6000.0.85f2 IL2CPP 播放器（Linux x64）增加 409,496 B 的节，NOPE 增加 542,088 B。在 Minimal 下，NOPE 增加的要少得多：3,268,008 B 对 8,167,380 B（[代码体积](performance.md#代码体积)）。

## 你只想要一个 `using`

NOPE 的核心 API 分布在三个命名空间中：`NOPE.Runtime.Core.Result`、`NOPE.Runtime.Core.Maybe` 和（用于 `Unit` 的）`NOPE.Runtime.Core`；Unity 适配器和存活检查辅助方法 `WhereAlive`、`TryGetAlive` 位于可选命名空间 `NOPE.Runtime.UnityKit`。每个文件需要分别导入它用到的命名空间。CFE 把几乎全部 API 放在 `CSharpFunctionalExtensions` 中（[命名空间](../migrating-from-csharpfunctionalextensions.md#namespaces-and-types)）。

如果要在两者之间迁移，[迁移指南](../migrating-from-csharpfunctionalextensions.md)对应了每个系列，包中的 *CSharpFunctionalExtensions interop* 示例可以在边界处转换结果。
