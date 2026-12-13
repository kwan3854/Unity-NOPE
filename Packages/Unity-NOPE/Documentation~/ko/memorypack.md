# MemoryPack 어댑터 (`NOPE.MemoryPack`)

<sub>[← 가이드](README.md) · [README](../../../../README-KR.md) · [English](../memorypack.md) · **한국어** · [日本語](../ja/memorypack.md) · [中文](../zh-CN/memorypack.md)</sub>

`NOPE.MemoryPack`은 `com.kwanjoong.nope`에 포함된 선택 어셈블리입니다(`Integrations/MemoryPack/NOPE.MemoryPack.asmdef`). Unity 프로젝트에 `com.cysharp.memorypack`(1.21.0 이상)이 설치되어 있으면 자동으로 컴파일되고, MemoryPack이 없으면 완전히 건너뜁니다. `NOPE.Runtime`은 `NOPE.MemoryPack`을 참조하지 않으며, `package.json`의 `dependencies`는 비어 있습니다.

```csharp
using MemoryPack;
using NOPE.MemoryPack;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

// 닫힌 타입마다 시작 시 한 번씩 등록합니다(IL2CPP 안전, 멱등).
NopeMemoryPack.RegisterResult<string, string>();
NopeMemoryPack.RegisterResult<int, MyError>();
NopeMemoryPack.RegisterMaybe<string>();
NopeMemoryPack.RegisterMaybe<int>();

var bytes = MemoryPackSerializer.Serialize(Result<string, string>.Success("ready"));
var restored = MemoryPackSerializer.Deserialize<Result<string, string>>(bytes);
```

## 설정과 어셈블리 참조

- **MemoryPack 설치.** MemoryPack의 Unity 설치 안내에 따라 `MemoryPack` NuGet 패키지(`MemoryPack.Core.dll`, `MemoryPack.Generator.dll`)와 `com.cysharp.memorypack` UPM 패키지(`>= 1.21.0`)를 설치하세요.
- **스크립팅 심볼 불필요.** `NOPE.MemoryPack.asmdef`는 `com.cysharp.memorypack`(`1.21.0`)에 대한 `versionDefines`와 `defineConstraints: ["NOPE_MEMORYPACK_INTEGRATION"]`을 사용합니다. MemoryPack이 없는 프로젝트는 오류 없이 컴파일되며 `NOPE.MemoryPack`을 0바이트만 포함합니다.
- **어셈블리 참조.** `NOPE.MemoryPack`은 `autoReferenced: true`이므로 `Assembly-CSharp`에서 자동으로 보입니다. 커스텀 `.asmdef`에서는 `references`에 `"NOPE.MemoryPack"`을 추가하세요.
- **`link.xml` / `[Preserve]` 불필요.** 명시적 정적 등록만으로 IL2CPP의 *High* 매니지드 스트리핑에서도 링커 루트 없이 포매터가 유지됩니다.

## IL2CPP 안전 명시적 등록

직렬화할 각 닫힌 `Result<T, TError>` 및 `Maybe<T>` 타입에 대해 시작 시 `NopeMemoryPack.RegisterResult<T, TError>()`와 `NopeMemoryPack.RegisterMaybe<T>()`를 호출하세요.

| API | 등록 항목 |
|---|---|
| `NopeMemoryPack.RegisterResult<T, TError>()` | `ResultFormatter<T, TError>`, `ArrayFormatter<Result<T, TError>>`, `ListFormatter<Result<T, TError>>` |
| `NopeMemoryPack.RegisterMaybe<T>()` | `MaybeFormatter<T>`, `ArrayFormatter<Maybe<T>>`, `ListFormatter<Maybe<T>>` |

등록은 멱등이며 반복 호출 시 할당이 없습니다. `NOPE.MemoryPack`은 의도적으로 `RegisterGenericType` 기반 자동 등록 헬퍼를 제공하지 않습니다. `MemoryPackFormatterProvider.RegisterGenericType`은 런타임에 `MakeGenericType`과 `Activator.CreateInstance`를 호출하므로 에디터(JIT)에서는 동작하지만 IL2CPP 플레이어에서 값 타입 인수와 구조체 컬렉션 포매터(`Result`와 `Maybe`는 구조체)에 대해 실패합니다.

`[MemoryPackable]` 타입 밖에서 단독 `Dictionary<TKey, Result<T, TError>>` 등의 컬렉션을 직렬화할 때는 MemoryPack의 컬렉션 포매터를 직접 등록하세요(예: `MemoryPackFormatterProvider.Register(new DictionaryFormatter<string, Result<string, string>>())`). `[MemoryPackable]` 타입의 멤버로 선언된 컬렉션은 `MemoryPack.Generator`가 자동으로 등록합니다.

## `[MemoryPackable]` 멤버와 `VersionTolerant`

`NOPE.Runtime`은 MemoryPack에 의존하지 않으므로 `Result<T, E>`와 `Maybe<T>`에 `[MemoryPackable]`을 붙일 수 없습니다.

- **참조를 포함하는 직접 필드**(`Result<string, string>`, `Result<int, string>`, `Maybe<string>`, `Maybe<MyPayload>`): 필드나 프로퍼티에 **`[MemoryPackAllowSerialize]`**를 붙여 `MemoryPack.Generator`가 등록된 포매터를 호출하도록 하세요.
- **비관리(unmanaged) 직접 필드**(`Result<int, MyError>`, `Maybe<int>`)와 **컬렉션 필드**(`List<Result<...>>`, `Result<...>[]`, `Dictionary<string, Maybe<...>>`): 별도 특성이 필요 없습니다.
- **`GenerateType.VersionTolerant`**: 부모 객체 헤더에 멤버별 바이트 길이가 기록되므로 `Result<T, E>`와 `Maybe<T>` 필드 모두 버전 호환 직렬화가 동작합니다.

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

## 와이어 포맷과 측정된 크기

### 참조 포함 타입 (`T` 또는 `TError`가 참조 타입이거나 참조를 포함)

- **`Result<T, TError>`**: 1바이트 태그(`0` = 실패, `1` = 성공) 뒤에 오류 또는 값 페이로드가 바로 이어집니다(**페이로드 + 1바이트**). `default(Result<T, TError>)`는 실패이며 태그 `0` + `default(TError)`로 직렬화됩니다.
- **`Maybe<T>`**: 1바이트 태그(`0` = `None`, **총 1바이트**; `1` = `Some` + 값 페이로드, **페이로드 + 1바이트**).
- 그 외 태그 바이트는 `MemoryPackSerializationException`을 던집니다.

### 비관리 타입 (`T`와 `TError` 모두 참조를 포함하지 않음)

MemoryPack은 최상위 `MemoryPackSerializer.Serialize`/`Deserialize`, 배열 작성기, 소스 생성 `[MemoryPackable]` 멤버에서 모든 비관리 구조체를 커스텀 포매터 없이 네이티브 메모리 레이아웃(`Unsafe.SizeOf<T>()`)으로 직접 복사합니다(`Nullable<T>` 및 `ValueTuple`과 동일한 규칙). MemoryPack 자체의 `NullableFormatter<T>`를 따라 `ResultFormatter<T, TError>`와 `MaybeFormatter<T>`도 비관리 타입에서는 `DangerousWriteUnmanaged` / `DangerousReadUnmanaged`에 위임하므로 `netstandard2.1`의 `List<T>`와 `Dictionary<string, T>`가 최상위 직렬화와 동일한 바이트를 쓰고 IL2CPP에서 안전하게 동작합니다.

따라서 비관리 타입의 직렬화 크기는 페이로드 + 1바이트가 아니라 `Unsafe.SizeOf<T>()`입니다. .NET 9.0.3(Arm64), Unity 6000.0.85f2 Mono(Arm64), Unity 6000.0.85f2 IL2CPP(Arm64, High 스트리핑)에서 측정한 결과 세 런타임 모두 크기, 필드 오프셋, 골든 바이트가 완전히 일치했습니다.

| 타입 | `Unsafe.SizeOf` | 측정된 필드 오프셋 (`Unsafe.ByteOffset`) | 런타임 간 골든 바이트 (.NET → Unity Mono & IL2CPP) |
|---|---|---|---|
| `Result<int, SampleErrorCode>` | 12 B | `_value@0`, `IsSuccess@4`, `_error@8` | 일치 |
| `Result<long, byte>` | 16 B | `_value@0`, `IsSuccess@8`, `_error@9` | 일치 |
| `Maybe<int>` | 8 B | `_hasValue@0`, `_value@4` | 일치 |
| `Maybe<byte>` | 2 B | `_hasValue@0`, `_value@1` | 일치 |
