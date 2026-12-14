# 性能

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../performance.md) · [한국어](../ko/performance.md) · [日本語](../ja/performance.md) · **中文**</sub>

除非句子注明了其他来源，本页的所有数字都来自[对比基准测试页面](../../../../docs/benchmarks/head-to-head.md)，该页面由脚本根据 2026-12-11 的 CI 运行结果生成。页面比较的是提交 438f452 的 NOPE 源码与 CSharpFunctionalExtensions（CFE）3.7.0。该提交包含 1.7.0 除状态传递重载（#81）以外的全部运行时改动，页面没有测量状态传递重载（它们的数字在[第 6 节](result.md#6-需要上下文的管道)）。所有运行都在 GitHub 托管的运行器上进行，Linux x64：

| 运行时 | 已发布运行的 CPU | 页面中的位置 |
|---|---|---|
| CoreCLR，.NET 8.0.34 | AMD EPYC 9V74 | [CoreCLR net8.0](../../../../docs/benchmarks/head-to-head.md#coreclr-net80-net-8034) |
| CoreCLR，.NET 9.0.23 | Intel Xeon 6975P-C | [CoreCLR net9.0](../../../../docs/benchmarks/head-to-head.md#coreclr-net90-net-9023) |
| Unity 6000.0.85f2 IL2CPP 播放器（Release，*Faster runtime*，Managed Stripping Level Minimal） | AMD EPYC 9V45 | [Unity 6 IL2CPP](../../../../docs/benchmarks/head-to-head.md#unity-6000085f2-il2cpp-release-optimizespeed-stripping-minimal-player-il2cpp-release-linux-x64) |
| Unity 6000.0.85f2 Mono 播放器 | AMD EPYC 7763 | [Unity 6 Mono](../../../../docs/benchmarks/head-to-head.md#unity-6000085f2-mono-player-mono-linux-x64) |

如何阅读这些数字（[完整说明](../../../../docs/benchmarks/head-to-head.md#how-to-read-the-tables)）：

- 比值是 NOPE 的时间除以 CFE 的时间：小于 1 表示 NOPE 更快。只有当同一 CPU 型号上的第二次 CI 运行复现了某个比值时，页面才会发布它。
- 在 CoreCLR 上，B 是每次操作分配的字节数。在播放器上，它是关闭垃圾回收器时每次操作的堆增长量。
- **Unity 7 尚待发布（#221）。** Unity 7 播放器（7000.0.0a23，alpha 版）和在 macOS arm64 工作站上的运行还不在页面上。除非句子注明，本页中的数字都与 Unity 7 无关。
- 这里的任何内容都不是关于 Android、iOS 或 WebGL 的结论（#214）。

## 同步管道

一次购买：查找物品，检查等级、金币和背包，预留一个格子，折叠收据。使用 `static` lambda 时，每次购买的耗时（NOPE 在前），以及 NOPE 的时间除以 CFE 的时间：

| 场景 | Unity 6000.0.85f2 IL2CPP，Linux x64，AMD EPYC 9V45 | Unity 6000.0.85f2 Mono，Linux x64，AMD EPYC 7763 | .NET 8.0.34，Linux x64，AMD EPYC 9V74（隔离运行） |
|---|---|---|---|
| enum 错误，结果混合 | [0.35×](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2)：60.5 ns、0 B 对 173 ns、35 B | [0.40×](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-3)：104 ns、0 B 对 260 ns、35 B | [0.73×](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes)：11.2 ns 对 15.3 ns，两者都是 0 B |
| enum 错误，每次购买都在第一步失败 | [0.15×](../../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-2)：16.6 ns、0 B 对 110 ns、96 B | [0.25×](../../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-3)：70.4 ns、0 B 对 285 ns、96 B | [0.57×](../../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step)：7.96 ns 对 14.0 ns，两者都是 0 B |
| 未实现 `IEquatable<T>` 的 struct 错误，结果混合 | [0.11×](../../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-2)：74.3 ns、0 B 对 699 ns、376 B | [0.06×](../../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-3)：120 ns、0 B 对 1,864 ns、445 B | [0.25×](../../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes)：12.7 ns、0 B 对 51.7 ns、102.375 B |

CFE 在每个成功的步骤中都用 `EqualityComparer<E>.Default` 把错误与 `default(E)` 比较，而这个比较器会对未实现 `IEquatable<E>` 的 struct 装箱；NOPE 在这里不分配。

使用捕获的 lambda 时，两个库都会分配闭包，差距随之缩小。在第一个场景中，在 .NET 8.0.34 和 .NET 9.0.23 上，NOPE 每次购买分配 152.094 B，CFE 也一样（[.NET 9.0.23 的行](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-1)）；在两个 Unity 6000.0.85f2 播放器（Linux x64）上，NOPE 为 325 B，CFE 为 360 B。NOPE 在 Mono 播放器上耗时为 CFE 的 0.77×（549 对 717 ns，AMD EPYC 7763），在 .NET 8.0.34 上为 0.92×（29.8 对 32.5 ns，隔离运行，AMD EPYC 9V74）。在 IL2CPP 播放器上，NOPE 的行同时被标记为“wide”和“orders”，所以页面没有给出比值：各进程的中位数以 217 ns 为中心离散 ±41%，进程按目录顺序运行各场景时为 284 ns，按相反顺序运行时为 165 ns（[IL2CPP 的行](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2)）。[状态传递重载](result.md#6-需要上下文的管道)可以去掉闭包。

## 异步管道

一次异步购买：加载物品（异步），检查等级，检查背包后预留格子（异步），折叠收据。NOPE 运行在 UniTask 上，CFE 运行在 `Task` 上，即各自所面向的任务类型。差距的一部分来自任务类型本身的开销，所以每一行都与用同一任务类型手写的 `async` 方法并列展示（[任务类型的下限](../../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors)）。

在 Unity 6000.0.85f2 Mono 播放器（Linux x64，AMD EPYC 7763）上，使用 `static` lambda：

| 场景 | UniTask 上的 NOPE | 手写的 `async UniTask` | `Task` 上的 CFE | 手写的 `async Task` | NOPE / CFE |
|---|---|---|---|---|---|
| 每一步都立即完成 | 370 ns、0 B | 214 ns、0 B | 1,739 ns、637 B | 703 ns、269 B | [0.21×](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3) |
| 每一步都挂起 | 1,854 ns、0 B | 813 ns、0 B | 6,958 ns、2,565 B | 3,383 ns、1,305 B | [0.27×](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3) |

这一优势很大一部分来自 UniTask 更低的下限。在各自的手写方法之上，NOPE 增加 156 ns 和 1,041 ns，CFE 增加 1,037 ns 和 3,576 ns（[拆分](../../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors-2)）。使用捕获的 lambda 时，比值为 0.37× 和 0.32×，NOPE 每次购买分配 341 B，CFE 分配 978 B 和 2,906 B。

在 Unity 6000.0.85f2 IL2CPP 播放器（Linux x64，AMD EPYC 9V45）上，每一步都立即完成且使用 `static` lambda 时：UniTask 上的 NOPE 为 205 ns、0 B（手写的 `async UniTask`：142 ns），`Task` 上的 CFE 为 4,334 ns、718 B（手写的 `async Task`：1,572 ns、331 B）。页面没有发布这一对的比值：它没有被复现，因为在第二次运行中，两个进程里手写的方法（twin）结果不一致，比值被暂缓。每一步都挂起的场景在 IL2CPP 上也被暂缓，直到有运行能解释它为止（[IL2CPP 的行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)）。

在 CoreCLR 上，每一步都挂起时，UniTask 上的 NOPE 在 .NET 8.0.34（隔离运行，AMD EPYC 9V74）上，使用 `static` lambda 时耗时为 `Task` 上 CFE 的 0.90×（581 对 645 ns，手写的 `async UniTask` 为 233 ns，`async Task` 为 293 ns），使用捕获的 lambda 时为 0.91×；在 .NET 9.0.23（共享进程，Intel Xeon 6975P-C）上为 0.82× 和 0.81×。在这四种情况下，优势的大部分都来自 UniTask 更低的下限。使用 `static` lambda 时，NOPE 分配 0 B，`Task` 上的 CFE 分配 944.094 B（[.NET 8.0.34 的行](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends)，[.NET 9.0.23 的行](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-1)）。每一步都立即完成时，页面没有发布相对于 `Task` 上 CFE 的 CoreCLR 比值，而在 .NET 8.0.34 的原始数字中 `Task` 上的 CFE 领先。相对于 `ValueTask` 上的 CFE，UniTask 上的 NOPE 使用捕获的 lambda 和 `static` lambda 时，耗时在 .NET 8.0.34（AMD EPYC 9V74）上为它的 0.83× 和 0.82×，在 .NET 9.0.23（Intel Xeon 6975P-C）上为 0.69× 和 0.63×，四个比值都来自隔离运行并已复现（[.NET 8.0.34 的行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)，[.NET 9.0.23 的行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)）。另见 [CSharpFunctionalExtensions 更合适的情况](when-cfe-is-better.md)。

`Awaitable` 后端的 CPU 开销比 UniTask 后端大；它的数字也在同一节。

## 代码体积

每个库连同页面的场景一起，给 Unity 6000.0.85f2 IL2CPP 播放器（Release，*Faster runtime*，StandaloneLinux64，ELF64）增加的节（section）字节数（[代码体积](../../../../docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player)）：

| Managed Stripping Level | NOPE（UniTask 后端） | CFE |
|---|---:|---:|
| [Minimal](../../../../docs/benchmarks/head-to-head.md#managed-stripping-level-minimal)，Unity 对 IL2CPP 的默认值 | +3,268,008 B（代码 +1,529,728 B） | +8,167,380 B（代码 +2,732,416 B） |
| [High](../../../../docs/benchmarks/head-to-head.md#managed-stripping-level-high) | +542,088 B（代码 +279,776 B） | +409,496 B（代码 +192,496 B） |

NOPE 在 Minimal 下更小，在 High 下更大。在这两个级别下，每个库的播放器都以正确的校验和运行了所有场景。同时编译 NOPE 的两个后端（`NOPE_UNITASK` 和 `NOPE_AWAITABLE`）在 Minimal 下再增加 1,497,188 B，在 High 下为 0 B。Unity 7 的代码体积尚待发布（#221）。

## 性能注意事项

这些设置和写法对数字的影响比选择哪个库更大。它们都来自 NOPE 的架构审计；除非注明其他版本，审计是在 Apple M4 Max（macOS arm64）上用 Unity 6000.3.30f1 测量 NOPE 1.4.1 的。

- **IL2CPP 代码生成。** 使用 *Faster (smaller) builds*（`Il2CppCodeGeneration.OptimizeSize`）时，同一条五步管道耗时 185.2 ns，而 *Faster runtime* 下为 15.3 ns，是 12 倍；在审计的各个场景中为 4 倍到 22 倍（IL2CPP，Release，Minimal；[P-9](../../../../docs/design/01-runtime-performance.md#p-9-il2cpp-faster-smaller-builds-costs-an-order-of-magnitude)）。库本身的任何改动都无法弥补。NOPE 是按 *Faster runtime* 设计的，上面所有 IL2CPP 数字都是这一设置。
- **从命令行构建的 Unity 7 播放器。** 由批处理模式的编辑器在没有 `-releaseCodeOptimization` 的情况下构建的 Unity 7000.0.0a23 CoreCLR 播放器，包含以 Debug 模式编译的 C#。审计的场景慢了 3 倍到 19 倍，其异步管道每次调用耗时 351.4 ns、分配 592 B，而不是 30.9 ns、0 B（[P-13](../../../../docs/design/01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default)）。在测量之前，请从 Release 模式的编辑器构建 Unity 7 播放器。这是一个 alpha 版本上的结果，Unity 7 发布前可能会改变。
- **托管代码剥离与代码体积。** 在 *Minimal* 下，即使什么都不调用，只要引用 NOPE 就会增加 53 KB 原生代码，再编译进它的 121 个 UniTask 重载又会增加 575 KB（若改为 121 个 `Awaitable` 重载则为 446 KB）。在 *High* 下，未使用的包只占 64 字节（IL2CPP，*Faster runtime*；[A-10](../../../../docs/design/02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)）。
- **struct 负载和错误上的 `IEquatable<T>`。** 结果的 `==` 和 `Equals` 会对未实现 `IEquatable<T>` 的 struct `T` 或 `E` 装箱。对带 48 字节 struct 负载的 `Result` 比较一百万次：在 Mono 播放器上每次 193.4 ns、垃圾回收 1,551 次，在 IL2CPP 播放器上 99.8 ns、623 次，在 Unity 7000.0.0a23（alpha 版）CoreCLR 播放器上 196.2 ns、78 次；而带 enum 错误的 `Result<int, ErrorCode>` 为 0.4～13.7 ns，没有回收（[P-7](../../../../docs/design/01-runtime-performance.md#p-7-equality-and-hashing)）。请在这类 struct 上实现 `IEquatable<T>`。NOPE 自己的 `Unit` 从 1.7.0 起已实现它（#102）。
- **`Awaitable` 没有无分配的快速路径。** `Awaitable<T>` 没有创建已完成值的公开工厂，所以 NOPE 的 `Awaitable` 重载仍是普通的 `async` 方法，无法像 UniTask 后端那样在每一步都已完成时跳过这部分工作（[A-4](../../../../docs/design/02-async-architecture.md#a-4-awaitable-cannot-have-an-allocation-free-fast-path)）。如果在意每次调用的开销，请使用 UniTask 后端，或在边界处使用 `awaitable.AsUniTask()`。
- **Debug 模式的 Code Optimization 与开发构建（未优化的 C#）。** 当编辑器的 **Code Optimization** 设为 **Debug**（可通过编辑器状态栏右侧的虫子图标，或在 *Preferences > General > Code Optimization On Startup* 中切换），以及在开发播放器构建中，C# 均以未优化方式编译：进入 `async` 状态机的已完成 UniTask 重载每次调用预计分配 104–560 B（同步方法和走快速路径的 UniTask 重载仍为 0 B）。优化后的构建（Release 代码优化、非开发播放器）在这些路径上均分配 0 B（[分配基线](../../../../docs/testing/allocation-baseline.md)）；在分析内存分配前请切换到 Release。

## 在 IL2CPP 上重复使用同一个异常实例

在 IL2CPP 上，同一个异常实例每被 `ExceptionDispatchInfo` 捕获并重新抛出一次，运行时都会把这次重新抛出的帧追加到该实例上，它的 `StackTrace` 会无限增长。异常经过的每个 `async` 方法、UniTask、`Awaitable` 以及 NOPE 的异步运算符都会这样做。在 #157 中，把一个实例重新抛出 500 次后，在 Unity 6000.0.85f2 IL2CPP 播放器上它的 `StackTrace` 从 5,379 个字符增长到 2,728,921 个字符（存活堆 +7.84 MB），而一个重复使用异常的测试类在 Unity 7000.0.0a23（alpha 版）IL2CPP 上 21 秒内达到 8 GB。因此不要把一个异常放在字段里、每次失败都抛出它：请为每次失败新建一个，或者返回错误值，这正是 `Result<T, E>` 的用途。

## Burst

**类型可以，运算符不行。**

当类型参数是非托管类型（基本类型、enum 和非托管 struct）时，`Result<T, E>` 和 `Maybe<T>` 本身也是非托管 struct，可以在 Unity Burst（`[BurstCompile]`）下编译：

- **在 Burst 内可用：** 构造（`Success`、`Failure`、隐式转换、`Maybe<T>.From`、`Maybe<T>.None`）、分支判断（`IsSuccess`、`IsFailure`、`HasValue`、`HasNoValue`）、读取（`Value`、`Error`）、`TryGetValue`、`TryGetError`、`Deconstruct`（含位置模式）以及 `GetValueOrDefault`。在 Burst 播放器构建中，对失败结果读取 `Value` 或对成功结果读取 `Error` 会中止应用程序而不是抛出异常，因为 Burst 会把 `throw` 变为中止；在作业中请优先使用 `TryGetValue` 和 `TryGetError`。
- **在 Burst 内不可用：** NOPE 的管道运算符（`Map`、`Bind`、`Ensure`、`Tap`、`Match`、`Finally`、`OrElse`、`Check` 以及它们的状态传递重载）。这些运算符都接收托管委托（`Func<>` 或 `Action<>`），Burst 会以 `BC1016`（`The managed function ... is not supported`）拒绝编译。程序集中只要有一处 `BC1016`，Burst 就会把该程序集的全部入口点回退到托管代码，并在 Burst AOT 播放器构建中失败。`Equals`、`==` 和 `!=`（无论 `T` 和 `E` 是什么，都会调用 `EqualityComparer<T>.Default`：`BC1016`）以及 `ToString()`（会分配 `string`）也不兼容 Burst；需要比较时请用 `TryGetValue` / `TryGetError` 配合载荷自身的 `==`。

在 Burst 作业中，请把 `Result<T, E>` 和 `Maybe<T>` 作为数据使用并手写分支，而不是链式调用运算符：

```csharp
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

public enum StepError { None, OutOfRange, InvalidWeight }

[BurstCompile]
public struct ComputeScoreJob : IJob
{
    public int Input;
    public NativeArray<int> Output;
    public NativeArray<StepError> Error;

    public void Execute()
    {
        Result<int, StepError> step = Validate(Input);
        if (!step.TryGetValue(out int valid))
        {
            Error[0] = step.TryGetError(out StepError error) ? error : StepError.None;
            return;
        }

        Maybe<int> bonus = valid > 10 ? Maybe<int>.From(valid * 2) : Maybe<int>.None;
        Output[0] = bonus.TryGetValue(out int b) ? b : valid;
        Error[0] = StepError.None;
    }

    private static Result<int, StepError> Validate(int value)
    {
        if (value <= 0) return Result<int, StepError>.Failure(StepError.OutOfRange);
        if (value > 1000) return Result<int, StepError>.Failure(StepError.InvalidWeight);
        return Result<int, StepError>.Success(value);
    }
}
```

定义了 `NOPE_UNITASK` 时，调用 `GetValueOrDefault` 等 NOPE 扩展方法的 Burst 程序集也必须在 `.asmdef` 中引用 `UniTask`（否则 C# 重载解析会报 `CS0012`），与在 UniTask 后端下使用 NOPE 的其他程序集一样。

NOPE 不提供兼容 Burst 的管道运算符。无委托的 struct 仿函数运算符（`MapF<..., TFunc>`）虽然能在 Burst 下编译，但实测在 IL2CPP 和 Mono 上并不比缓存委托更快，每次调用都需要显式写出类型参数，也无法传入 lambda（[定位文档 4.7](../../../../docs/design/positioning.md#47-unity-semantics-and-burst)、[6.3](../../../../docs/design/positioning.md#63-rejected-with-the-measurement-that-rejected-it)）。如果以后有用户请求 Burst 运算符，它们会放在独立的单独程序集中，而不是 `NOPE.Runtime`。发布的包 `com.kwanjoong.nope` 本身不依赖 `com.unity.burst`；仓库的 Unity CI 通过 `Assets/Tests/Burst`（`NOPE.Tests.Burst`）持续验证类型级别的 Burst 编译。
