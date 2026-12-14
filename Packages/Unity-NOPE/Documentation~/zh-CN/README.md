# NOPE 指南

<sub>[← README](../../../../README-CN.md) · [English](../README.md) · [한국어](../ko/README.md) · [日本語](../ja/README.md) · **中文**</sub>

[README](../../../../README-CN.md) 是简短版。详细内容在这些页面中：带示例的每个运算符、异步后端、Unity 适配器、分析器，以及完整的基准测试数字。

| 指南 | 内容 |
|---|---|
| [快速开始](getting-started.md) | 安装（OpenUPM、Git URL、版本标签）、定义符号 `NOPE_UNITASK` 和 `NOPE_AWAITABLE`、经过裁剪的播放器、可为 null 的引用类型、示例（Samples）、在同一文件中使用 R3 |
| [Result\<T, E\>](result.md) | 创建和组合 Result；`Bind`、`Map`、`Ensure`、`Tap`、`Match`、`Finally` 等；输出与解构；状态传递重载 |
| [Maybe\<T\>](maybe.md) | 创建 Maybe、核心方法、集合辅助方法、LINQ、Unity 对象存活检查、Inspector 字段（`SerializableMaybe<T>`） |
| [异步](async.md) | UniTask 或 `Awaitable`、同时定义两个符号、同步 ↔ 异步桥接、让取消保持为取消（`CatchPolicy`） |
| [Unity 适配器](unity-adapters.md) | 把 `UnityWebRequest` 和 `JsonUtility` 变成使用同一个错误类型 `NopeError` 的 Result |
| [R3 适配器](r3.md) | 面向 `Observable<Result<T, E>>` 与 `Maybe<T>` 流的可选程序集 `NOPE.R3`，每元素 0 B |
| [MemoryPack 适配器](memorypack.md) | 适用于 `Result<T, E>` 和 `Maybe<T>` 的可选 `NOPE.MemoryPack` 格式化器与 IL2CPP 安全注册 |
| [分析器](analyzers.md) | `NOPE001`（被丢弃的 Result）、`NOPE002`（吞掉取消的 catch）、`NOPE003`（未经检查的 `Value` 读取）、`NOPE004`（可以传 state 却有捕获的 lambda）、`NOPE005`（`UnityEngine.Object` 的 `Maybe.From`）、`NOPE006`（作为同步回调传入的 async lambda）、`NOPE007`（默认的 `Result`）和 `NOPE008`（`Result` 中的常量 `null`）：报告什么、严重级别、抑制，以及 `NOPE003` 至 `NOPE005` 的代码修复 |
| [示例](examples.md) | 前后对比和简短的用法 |
| [性能](performance.md) | 完整的 head-to-head 数字、比选择哪个库影响更大的设置，以及 Burst（仅限类型） |
| [CSharpFunctionalExtensions 更合适的情况](when-cfe-is-better.md) | CFE 相当或更好的每一种情况及其数字 |
| [从 CSharpFunctionalExtensions 迁移（英文）](../migrating-from-csharpfunctionalextensions.md) | CFE 的每个方法系列在 NOPE 中对应什么，以及会改变的行为 |

## 设计理念

**NOPE**旨在消除代码中的**隐式`null`检查**和**隐藏的异常**。我们使用:
- **Result\<T,E\>** 用于**明确表示成功/失败**。
- **Maybe\<T\>** 用于处理可选值，类似于"可为空但不会导致空指针异常"的类型。

通过这种方式，你可以使用**简洁、函数式的风格**链式调用安全的转换方法（`Map`、`Bind`、`Tap`）或处理结果（`Match`、`Finally`）。

**目标**：让复杂代码更**易读**、更安全，并使错误处理更加明确。  
**理念**：没有隐藏的异常或`null`带来的意外。明确返回"**失败**"或"**无值**"状态，可以选择是否使用自定义错误类型。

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

## API参考

**Result\<T,E\>**
- **Combine** / **CombineValues**
- **SuccessIf**, **FailureIf**, **Of**
- **Bind**, **Map**, **MapError**, **Tap**, **TapError**, **Ensure**, **EnsureWith**, **Check**, **Match**, **Finally**, **Or**, **OrElse**, **GetValueOrDefault**
- 接收状态的重载：**Map**, **Bind**, **Tap**, **Ensure**, **EnsureWith**, **Match**, **MapError**, **OrElse**, **Finally**, **TapError**, **Check**（[需要上下文的管道](result.md#6-需要上下文的管道)）。自 1.8.0 起，**Map**、**Bind**、**Tap**、**Ensure** 和 **Match** 在异步管道中也接收 state；自 1.9.0 起，**OrElse**、**TapError** 和 **Check** 也可配合返回任务的回调接收 state。
- **BindSafe**, **MapSafe**, **TapSafe**。传入 `CatchPolicy.PropagateCancellation` 时，它们和 **Of** 不会把取消变成失败，而是让它离开这次调用（[取消：失败还是取消](async.md#取消失败还是取消)）。
- 用于同步→异步桥接的重载

**Maybe\<T\>**
- **Map**, **Bind**, **Tap**, **Match**, **Finally**
- **Where**, **TryGetValue**, **FromAlive**, **Execute**, **Or**, **OrElse**, **ToResult**, **ToResultWith**, **GetValueOrThrow**, **GetValueOrDefault** 等（以及 `NOPE.Runtime.UnityKit` 中可选的 Unity 存活检查扩展 **WhereAlive** 和 **TryGetAlive**）
- 接收状态的重载：**Map**, **Bind**, **Tap**, **Where**, **Match**, **ToResultWith**（[需要上下文的管道](result.md#6-需要上下文的管道)）。自 1.9.0 起，**Map**、**Bind**、**Tap** 和 **Match** 也可配合返回任务的回调接收 state。
- 集合操作: **TryFind**, **TryFirst**, **TryLast**, **Choose**
- **SerializableMaybe\<T\>**（`NOPE.Runtime.UnityKit`）：由开关和值组成的可选 Inspector 字段，用 **ToMaybe** 读取（[Inspector 字段](maybe.md#6-inspector-字段serializablemaybet)）。
- LINQ操作符: **Select**, **SelectMany**, **Where**

**Unity 适配器**（`NOPE.Runtime.UnityKit`）
- **NopeWebRequest**: **GetTextUniTask** / **GetBytesUniTask** / **SendUniTask**、**Awaitable** 版本、**ToResult**
- **NopeJson**: **FromJson**、**FromJsonOverwrite**。错误类型 **NopeError** / **NopeErrorKind**

**R3 适配器**（`NOPE.R3`，安装 `com.cysharp.r3` >= 1.0.4 时自动启用 — 共 21 个方法）
- **ResultObservableExtensions**: **WhereSuccess**、**WhereFailure**、**SelectSuccess**、**SelectFailure**、**BindSuccess**、**BindAwait**、**DoSuccess**、**DoFailure**、**EnsureSuccess**、**SubscribeResult**、**ToResultObservable**（同步转换、副作用、订阅与转换运算符均含 `TState` 状态传递重载）
- **MaybeObservableExtensions**: **WhereHasValue**
- **R3ResultExtensions**: **ToNopeResult**

**MemoryPack 适配器**（`NOPE.MemoryPack`，安装 `com.cysharp.memorypack` 时自动编译）
- **NopeMemoryPack**：**RegisterResult\<T, TError\>**、**RegisterMaybe\<T\>**（显式 IL2CPP 安全注册）

> 完整API列表请查看`NOPE.Runtime.Core.Result` / `NOPE.Runtime.Core.Maybe` / `NOPE.Runtime.UnityKit`中的源代码文件
