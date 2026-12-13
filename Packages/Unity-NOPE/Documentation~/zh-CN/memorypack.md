# MemoryPack 适配器 (`NOPE.MemoryPack`)

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../memorypack.md) · [한국어](../ko/memorypack.md) · [日本語](../ja/memorypack.md) · **中文**</sub>

`NOPE.MemoryPack` 是随 `com.kwanjoong.nope` 一起发布的可选程序集（`Integrations/MemoryPack/NOPE.MemoryPack.asmdef`）。当 Unity 项目安装了 `com.cysharp.memorypack`（1.21.0 或更高版本）时它会自动编译；未安装 MemoryPack 时则完全跳过。`NOPE.Runtime` 不引用 `NOPE.MemoryPack`，`package.json` 的 `dependencies` 保持为空。

```csharp
using MemoryPack;
using NOPE.MemoryPack;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

// 在启动时为每个需要序列化的封闭类型显式注册一次（IL2CPP 安全且幂等）。
NopeMemoryPack.RegisterResult<string, string>();
NopeMemoryPack.RegisterResult<int, MyError>();
NopeMemoryPack.RegisterMaybe<string>();
NopeMemoryPack.RegisterMaybe<int>();

var bytes = MemoryPackSerializer.Serialize(Result<string, string>.Success("ready"));
var restored = MemoryPackSerializer.Deserialize<Result<string, string>>(bytes);
```

## 安装与程序集引用

- **安装 MemoryPack。** 同时安装 `MemoryPack` NuGet 包（提供 `MemoryPack.Core.dll` 和 `MemoryPack.Generator.dll`）与 `com.cysharp.memorypack` UPM 包（`>= 1.21.0`）。仅安装 NuGet 包而未安装 `com.cysharp.memorypack` 时，`NOPE.MemoryPack` 会静默不参与编译；关闭 `MemoryPack.Core.dll` 的 *Auto Reference* 会导致 `CS0246` 编译错误。
- **无需脚本定义符号。** `NOPE.MemoryPack.asmdef` 使用针对 `com.cysharp.memorypack`（`1.21.0`）的 `versionDefines` 与 `defineConstraints: ["NOPE_MEMORYPACK_INTEGRATION"]`。未安装 MemoryPack 的项目可以无错误编译，且不包含 `NOPE.MemoryPack` 程序集。
- **程序集引用。** `NOPE.MemoryPack` 启用了 `autoReferenced: true`，`Assembly-CSharp` 会自动引用它。在自定义 `.asmdef` 中，将 `"NOPE.MemoryPack"` 添加到 `references`。
- **无需 `link.xml` 或 `[Preserve]`。** 显式静态注册即可在 IL2CPP 下保留所有已注册的格式化器，无需任何链接器根。

## IL2CPP 安全的显式注册

在启动时为每个需要序列化的封闭 `Result<T, TError>` 与 `Maybe<T>` 类型调用 `NopeMemoryPack.RegisterResult<T, TError>()` 和 `NopeMemoryPack.RegisterMaybe<T>()`：

| API | 注册内容 |
|---|---|
| `NopeMemoryPack.RegisterResult<T, TError>()` | `Result<T, TError>` 元素格式化器，以及 `ArrayFormatter<Result<T, TError>>`、`ListFormatter<Result<T, TError>>` |
| `NopeMemoryPack.RegisterMaybe<T>()` | `Maybe<T>` 元素格式化器，以及 `ArrayFormatter<Maybe<T>>`、`ListFormatter<Maybe<T>>` |

注册是幂等的，重复调用零分配。`NOPE.MemoryPack` 刻意只提供显式静态注册（不使用反射，不提供 `RegisterGenericType` / `MakeGenericType` 辅助方法），以避免在编辑器中通过却在 IL2CPP 播放器中失败的遗漏注册。

- **嵌套 NOPE 类型**（`Result<Maybe<T>, TError>`、`Maybe<Result<T, TError>>`）需要同时注册内层与外层的封闭类型。
- **集合中的非托管类型**（`List<Result<int, MyError>>`、`Dictionary<string, Maybe<int>>`）在 IL2CPP 播放器中同样需要调用 `RegisterResult`/`RegisterMaybe`，尽管顶层、数组和 `[MemoryPackable]` 成员序列化无需注册即可工作。
- **`[MemoryPackable]` 类型之外的独立字典等集合**需要直接注册 MemoryPack 的集合格式化器（例如 `MemoryPackFormatterProvider.Register(new DictionaryFormatter<string, Result<string, string>>())`）。作为 `[MemoryPackable]` 成员的集合会由 `MemoryPack.Generator` 自动注册。

## `[MemoryPackable]` 成员与 `VersionTolerant`

由于 `NOPE.Runtime` 不依赖 MemoryPack，`Result<T, E>` 和 `Maybe<T>` 无法直接标注 `[MemoryPackable]`。

- **包含引用的直接字段**（`Result<string, string>`、`Result<int, string>`、`Maybe<string>`、`Maybe<MyPayload>`）：在字段或属性上添加 **`[MemoryPackAllowSerialize]`**，让 `MemoryPack.Generator` 委托给已注册的格式化器。
- **非托管直接字段**（`Result<int, MyError>`、`Maybe<int>`）和**集合字段**（`List<Result<...>>`、`Result<...>[]`、`Dictionary<string, Maybe<...>>`）：无需额外特性。
- **`GenerateType.VersionTolerant`**：因为 MemoryPack 会在父对象头部写入每个成员的字节长度，`Result<T, E>` 和 `Maybe<T>` 均支持版本容错序列化。

```csharp
[MemoryPackable(GenerateType.VersionTolerant)]
public sealed partial class SaveEnvelope
{
    [MemoryPackOrder(0)]
    public Result<int, MyError> Score { get; set; }

    [MemoryPackOrder(1)]
    [MemoryPackAllowSerialize]
    public Result<string, string> Status { get; set; }

    [MemoryPackOrder(2)]
    [MemoryPackAllowSerialize]
    public Maybe<string> Checkpoint { get; set; }
}
```

## 线协议格式与实测大小

### 包含引用的类型（`T` 或 `TError` 为引用类型或包含引用）

- **`Result<T, TError>`**：1 字节标签（`0` = 失败，`1` = 成功），紧跟序列化的错误或值负载（**负载 + 1 字节**）。`default(Result<T, TError>)` 是失败，序列化为标签 `0` 加 `default(TError)`。
- **`Maybe<T>`**：1 字节标签（`0` = `None`，**共 1 字节**；`1` = `Some` 加序列化的值负载，**负载 + 1 字节**）。
- 其他标签字节、截断的负载，或 `Maybe<T>` 标签 `1` 后跟 `null` 值都会抛出 `MemoryPackSerializationException`。

### 非托管类型（`T` 与 `TError` 均不含引用）

MemoryPack 在顶层 `MemoryPackSerializer.Serialize`/`Deserialize`、数组写入器以及源生成的 `[MemoryPackable]` 成员中，对所有非托管结构体都直接按原生内存布局（`Unsafe.SizeOf<T>()`）拷贝而不调用自定义格式化器（与 `Nullable<T>` 和 `ValueTuple` 规则一致）。参照 MemoryPack 自带的 `NullableFormatter<T>`，内部格式化器对非托管实例化也委托给 `DangerousWriteUnmanaged` / `DangerousReadUnmanaged`，以确保 `netstandard2.1` 下的 `List<T>` 与 `Dictionary<string, T>` 与顶层字节完全一致且兼容 IL2CPP。由于非托管 `Result` 与 `Maybe` 按原始内存拷贝，损坏的状态字节不会被检测到（MemoryPack 本身已建议不要反序列化不受信任的输入）。

因此，非托管实例化的序列化大小为 `Unsafe.SizeOf<T>()`，**而非**负载 + 1 字节。下表每一行均在 64 位运行时（.NET 8、.NET 9、Unity Mono 与 Unity IL2CPP；32 位目标尚未测量）通过 [`MemoryPackLayoutProbeTests.cs`](../../../../dotnet/tests/NOPE.Coexistence/Unity/Assets/Coexistence/Tests/MemoryPack/MemoryPackLayoutProbeTests.cs) 断言大小与偏移，并通过 [`MemoryPackGoldenBytesTests.cs`](../../../../dotnet/tests/NOPE.Coexistence/Unity/Assets/Coexistence/Tests/MemoryPack/MemoryPackGoldenBytesTests.cs) 对照已提交的 .NET 黄金字节文件进行验证：

| 类型 | `Unsafe.SizeOf` | 已验证字段偏移 (`Unsafe.ByteOffset`) | 跨运行时黄金字节 (.NET → Unity Mono & IL2CPP) |
|---|---|---|---|
| `Result<int, MyError>` | 12 B | `_value@0`, `IsSuccess@4`, `_error@8` | 一致 |
| `Result<long, byte>` | 16 B | `_value@0`, `IsSuccess@8`, `_error@9` | 一致 |
| `Maybe<int>` | 8 B | `_hasValue@0`, `_value@4` | 一致 |
| `Maybe<byte>` | 2 B | `_hasValue@0`, `_value@1` | 一致 |
