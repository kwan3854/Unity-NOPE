# MemoryPack Adapter (`NOPE.MemoryPack`)

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/memorypack.md) · [日本語](ja/memorypack.md) · [中文](zh-CN/memorypack.md)</sub>

`NOPE.MemoryPack` is an optional assembly shipped inside `com.kwanjoong.nope` (`Integrations/MemoryPack/NOPE.MemoryPack.asmdef`). It compiles automatically when `com.cysharp.memorypack` (1.21.0 or later) is installed in your Unity project, and is skipped completely when MemoryPack is absent. `NOPE.Runtime` does not reference `NOPE.MemoryPack`, and `package.json` `dependencies` stays empty.

```csharp
using MemoryPack;
using NOPE.MemoryPack;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

// Register each closed instantiation once at startup (IL2CPP-safe, idempotent).
NopeMemoryPack.RegisterResult<string, string>();
NopeMemoryPack.RegisterResult<int, MyError>();
NopeMemoryPack.RegisterMaybe<string>();
NopeMemoryPack.RegisterMaybe<int>();

var bytes = MemoryPackSerializer.Serialize(Result<string, string>.Success("ready"));
var restored = MemoryPackSerializer.Deserialize<Result<string, string>>(bytes);
```

## Setup and assembly references

- **Install MemoryPack.** Follow MemoryPack's Unity installation: install the `MemoryPack` NuGet package (for `MemoryPack.Core.dll` and `MemoryPack.Generator.dll`) and the `com.cysharp.memorypack` UPM package (`>= 1.21.0`).
- **No scripting define needed.** `NOPE.MemoryPack.asmdef` uses `versionDefines` on `com.cysharp.memorypack` (`1.21.0`) with `defineConstraints: ["NOPE_MEMORYPACK_INTEGRATION"]`. Projects without MemoryPack compile with no errors and ship 0 bytes of `NOPE.MemoryPack`.
- **Assembly references.** `NOPE.MemoryPack` has `autoReferenced: true`, so `Assembly-CSharp` sees it automatically. In a custom `.asmdef`, add `"NOPE.MemoryPack"` to `references`.
- **No `link.xml` or `[Preserve]`.** Explicit static registration keeps every registered formatter alive under IL2CPP at *High* managed stripping without linker roots.

## Explicit IL2CPP-safe registration

Call `NopeMemoryPack.RegisterResult<T, TError>()` and `NopeMemoryPack.RegisterMaybe<T>()` once at startup for every closed `Result<T, TError>` and `Maybe<T>` type you serialize:

| API | What it registers |
|---|---|
| `NopeMemoryPack.RegisterResult<T, TError>()` | `ResultFormatter<T, TError>`, `ArrayFormatter<Result<T, TError>>`, `ListFormatter<Result<T, TError>>` |
| `NopeMemoryPack.RegisterMaybe<T>()` | `MaybeFormatter<T>`, `ArrayFormatter<Maybe<T>>`, `ListFormatter<Maybe<T>>` |

Registration is idempotent and allocates nothing on repeat calls. `NOPE.MemoryPack` intentionally does **not** expose a `RegisterGenericType`-based automatic helper: `MemoryPackFormatterProvider.RegisterGenericType` relies on `MakeGenericType` and `Activator.CreateInstance` at runtime, which works in the Editor (JIT) but fails in IL2CPP players for value-type type arguments and for collection formatters over structs (`Result` and `Maybe` are structs).

For standalone dictionaries or other collection types outside a `[MemoryPackable]` type, register MemoryPack's collection formatter directly (for example `MemoryPackFormatterProvider.Register(new DictionaryFormatter<string, Result<string, string>>())`). When a collection appears as a member of a `[MemoryPackable]` type, `MemoryPack.Generator` registers the collection formatter automatically.

## `[MemoryPackable]` members and `VersionTolerant`

Because `NOPE.Runtime` has no dependency on MemoryPack, `Result<T, E>` and `Maybe<T>` cannot carry `[MemoryPackable]`.

- **Direct reference-containing fields** (`Result<string, string>`, `Result<int, string>`, `Maybe<string>`, `Maybe<MyPayload>`): add **`[MemoryPackAllowSerialize]`** on the field or property so `MemoryPack.Generator` delegates to the registered formatter.
- **Direct unmanaged fields** (`Result<int, MyError>`, `Maybe<int>`) and **collection fields** (`List<Result<...>>`, `Result<...>[]`, `Dictionary<string, Maybe<...>>`): need no attribute.
- **`GenerateType.VersionTolerant`**: works with both `Result<T, E>` and `Maybe<T>` fields because MemoryPack writes per-member byte lengths in the parent object's header.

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

## Wire format and measured sizes

### Reference-containing types (`T` or `TError` is or contains a reference)

- **`Result<T, TError>`**: 1-byte tag (`0` = failure, `1` = success) followed directly by the serialized error or value payload (**payload + 1 byte**). `default(Result<T, TError>)` is a failure and serializes as tag `0` followed by `default(TError)`.
- **`Maybe<T>`**: 1-byte tag (`0` = `None`, **1 byte total**; `1` = `Some` followed by the serialized value payload, **payload + 1 byte**).
- Any other tag byte throws `MemoryPackSerializationException`.

### Unmanaged types (neither `T` nor `TError` contains a reference)

MemoryPack serializes every unmanaged struct directly via its native memory layout (`Unsafe.SizeOf<T>()`) in `MemoryPackSerializer.Serialize`/`Deserialize`, array writers, and source-generated `[MemoryPackable]` members without invoking custom formatters (the same rule MemoryPack applies to `Nullable<T>` and `ValueTuple`). Following MemoryPack's own `NullableFormatter<T>`, `ResultFormatter<T, TError>` and `MaybeFormatter<T>` delegate to `DangerousWriteUnmanaged` / `DangerousReadUnmanaged` for unmanaged instantiations so `List<T>` (on `netstandard2.1`) and `Dictionary<string, T>` match top-level serialization and stay IL2CPP-safe.

Their serialized size is therefore `Unsafe.SizeOf<T>()`, **not** payload + 1 byte. Measured across .NET 9.0.3 (Arm64), Unity 6000.0.85f2 Mono (Arm64), and Unity 6000.0.85f2 IL2CPP (Arm64, High stripping), all three runtimes produced identical sizes, field offsets, and golden bytes:

| Type | `Unsafe.SizeOf` | Measured field offsets (`Unsafe.ByteOffset`) | Cross-runtime golden bytes (.NET → Unity Mono & IL2CPP) |
|---|---|---|---|
| `Result<int, SampleErrorCode>` | 12 B | `_value@0`, `IsSuccess@4`, `_error@8` | Identical |
| `Result<long, byte>` | 16 B | `_value@0`, `IsSuccess@8`, `_error@9` | Identical |
| `Maybe<int>` | 8 B | `_hasValue@0`, `_value@4` | Identical |
| `Maybe<byte>` | 2 B | `_hasValue@0`, `_value@1` | Identical |
