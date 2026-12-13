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

- **Install MemoryPack.** Install both the `MemoryPack` NuGet package (providing `MemoryPack.Core.dll` and `MemoryPack.Generator.dll`) and the `com.cysharp.memorypack` UPM package (`>= 1.21.0`). Installing only the NuGet package without `com.cysharp.memorypack` leaves `NOPE.MemoryPack` silently uncompiled; turning off *Auto Reference* on `MemoryPack.Core.dll` fails compilation with `CS0246`.
- **No scripting define needed.** `NOPE.MemoryPack.asmdef` uses `versionDefines` on `com.cysharp.memorypack` (`1.21.0`) with `defineConstraints: ["NOPE_MEMORYPACK_INTEGRATION"]`. Projects without MemoryPack compile with no errors and contain no `NOPE.MemoryPack` assembly.
- **Assembly references.** `NOPE.MemoryPack` has `autoReferenced: true`, so `Assembly-CSharp` sees it automatically. In a custom `.asmdef`, add `"NOPE.MemoryPack"` to `references`.
- **No `link.xml` or `[Preserve]`.** Explicit static registration keeps every registered formatter alive under IL2CPP without linker roots.

## Explicit IL2CPP-safe registration

Call `NopeMemoryPack.RegisterResult<T, TError>()` and `NopeMemoryPack.RegisterMaybe<T>()` once at startup for every closed `Result<T, TError>` and `Maybe<T>` type you serialize:

| API | What it registers |
|---|---|
| `NopeMemoryPack.RegisterResult<T, TError>()` | Element formatter for `Result<T, TError>`, plus `ArrayFormatter<Result<T, TError>>` and `ListFormatter<Result<T, TError>>` |
| `NopeMemoryPack.RegisterMaybe<T>()` | Element formatter for `Maybe<T>`, plus `ArrayFormatter<Maybe<T>>` and `ListFormatter<Maybe<T>>` |

Registration is idempotent and allocates nothing on repeat calls. `NOPE.MemoryPack` intentionally exposes explicit static registration only (no reflection and no `RegisterGenericType` / `MakeGenericType` helper), so missing registrations fail consistently instead of succeeding in the Editor and failing in an IL2CPP player.

- **Nested NOPE types** (`Result<Maybe<T>, TError>`, `Maybe<Result<T, TError>>`) need registration for both the inner and outer closed types.
- **Unmanaged types in collections** (`List<Result<int, MyError>>`, `Dictionary<string, Maybe<int>>`) also need `RegisterResult`/`RegisterMaybe` in IL2CPP players, even though top-level, array, and `[MemoryPackable]`-member serialization work without registration.
- **Standalone dictionaries or other collections** outside a `[MemoryPackable]` type need MemoryPack's collection formatter registered directly (for example `MemoryPackFormatterProvider.Register(new DictionaryFormatter<string, Result<string, string>>())`). When a collection is a member of a `[MemoryPackable]` type, `MemoryPack.Generator` emits that registration automatically.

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
- Any other tag byte, truncated payload, or `Maybe<T>` tag `1` followed by a `null` value throws `MemoryPackSerializationException`.

### Unmanaged types (neither `T` nor `TError` contains a reference)

MemoryPack serializes every unmanaged struct directly via its native memory layout (`Unsafe.SizeOf<T>()`) in `MemoryPackSerializer.Serialize`/`Deserialize`, array writers, and source-generated `[MemoryPackable]` members without invoking custom formatters (the same rule MemoryPack applies to `Nullable<T>` and `ValueTuple`). Following MemoryPack's own `NullableFormatter<T>`, the internal formatters delegate to `DangerousWriteUnmanaged` / `DangerousReadUnmanaged` for unmanaged instantiations so `List<T>` (on `netstandard2.1`) and `Dictionary<string, T>` match top-level serialization and stay IL2CPP-safe. Because unmanaged `Result` and `Maybe` are copied as raw memory, a corrupt state byte goes undetected (MemoryPack already advises against untrusted input).

Their serialized size is therefore `Unsafe.SizeOf<T>()`, **not** payload + 1 byte. Every row below is asserted on 64-bit runtimes (.NET 8, .NET 9, Unity Mono, and Unity IL2CPP; 32-bit targets have not been measured) by [`MemoryPackLayoutProbeTests.cs`](../../../dotnet/tests/NOPE.Coexistence/Unity/Assets/Coexistence/Tests/MemoryPack/MemoryPackLayoutProbeTests.cs) and checked against committed .NET golden byte files by [`MemoryPackGoldenBytesTests.cs`](../../../dotnet/tests/NOPE.Coexistence/Unity/Assets/Coexistence/Tests/MemoryPack/MemoryPackGoldenBytesTests.cs):

| Type | `Unsafe.SizeOf` | Verified field offsets (`Unsafe.ByteOffset`) | Cross-runtime golden bytes (.NET → Unity Mono & IL2CPP) |
|---|---|---|---|
| `Result<int, MyError>` | 12 B | `_value@0`, `IsSuccess@4`, `_error@8` | Identical |
| `Result<long, byte>` | 16 B | `_value@0`, `IsSuccess@8`, `_error@9` | Identical |
| `Maybe<int>` | 8 B | `_hasValue@0`, `_value@4` | Identical |
| `Maybe<byte>` | 2 B | `_hasValue@0`, `_value@1` | Identical |
