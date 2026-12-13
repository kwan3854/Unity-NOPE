# MemoryPack アダプター (`NOPE.MemoryPack`)

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../memorypack.md) · [한국어](../ko/memorypack.md) · **日本語** · [中文](../zh-CN/memorypack.md)</sub>

`NOPE.MemoryPack` は `com.kwanjoong.nope` に同梱されるオプションのアセンブリです（`Integrations/MemoryPack/NOPE.MemoryPack.asmdef`）。Unity プロジェクトに `com.cysharp.memorypack`（1.21.0 以降）がインストールされていると自動的にコンパイルされ、MemoryPack がない場合は完全にスキップされます。`NOPE.Runtime` は `NOPE.MemoryPack` を参照せず、`package.json` の `dependencies` は空のままです。

```csharp
using MemoryPack;
using NOPE.MemoryPack;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

// シリアライズする各閉じた型を起動時に一度登録します（IL2CPP 安全・べき等）。
NopeMemoryPack.RegisterResult<string, string>();
NopeMemoryPack.RegisterResult<int, MyError>();
NopeMemoryPack.RegisterMaybe<string>();
NopeMemoryPack.RegisterMaybe<int>();

var bytes = MemoryPackSerializer.Serialize(Result<string, string>.Success("ready"));
var restored = MemoryPackSerializer.Deserialize<Result<string, string>>(bytes);
```

## セットアップとアセンブリ参照

- **MemoryPack のインストール。** MemoryPack の Unity 向け手順に従い、`MemoryPack` NuGet パッケージ（`MemoryPack.Core.dll` と `MemoryPack.Generator.dll`）および `com.cysharp.memorypack` UPM パッケージ（`>= 1.21.0`）をインストールします。
- **スクリプティングシンボル不要。** `NOPE.MemoryPack.asmdef` は `com.cysharp.memorypack`（`1.21.0`）に対する `versionDefines` と `defineConstraints: ["NOPE_MEMORYPACK_INTEGRATION"]` を使用します。MemoryPack のないプロジェクトはエラーなくコンパイルされ、`NOPE.MemoryPack` を 0 バイトしか含みません。
- **アセンブリ参照。** `NOPE.MemoryPack` は `autoReferenced: true` のため `Assembly-CSharp` から自動的に参照できます。カスタム `.asmdef` では `references` に `"NOPE.MemoryPack"` を追加してください。
- **`link.xml` / `[Preserve]` 不要。** 明示的な静的登録により、IL2CPP の *High* マネージドストリッピングでもリンカールートなしでフォーマッターが保持されます。

## IL2CPP 安全な明示的登録

シリアライズする閉じた `Result<T, TError>` と `Maybe<T>` の型ごとに、起動時に `NopeMemoryPack.RegisterResult<T, TError>()` と `NopeMemoryPack.RegisterMaybe<T>()` を呼び出してください。

| API | 登録内容 |
|---|---|
| `NopeMemoryPack.RegisterResult<T, TError>()` | `ResultFormatter<T, TError>`, `ArrayFormatter<Result<T, TError>>`, `ListFormatter<Result<T, TError>>` |
| `NopeMemoryPack.RegisterMaybe<T>()` | `MaybeFormatter<T>`, `ArrayFormatter<Maybe<T>>`, `ListFormatter<Maybe<T>>` |

登録はべき等で、繰り返し呼び出しても割り当ては発生しません。`NOPE.MemoryPack` は意図的に `RegisterGenericType` ベースの自動登録ヘルパーを提供していません。`MemoryPackFormatterProvider.RegisterGenericType` は実行時に `MakeGenericType` と `Activator.CreateInstance` を使うため、エディタ（JIT）では動いても IL2CPP プレイヤーで値型引数や構造体要素のコレクションフォーマッター（`Result` と `Maybe` は構造体）が失敗するためです。

`[MemoryPackable]` 型の外側で単独の `Dictionary<TKey, Result<T, TError>>` などをシリアライズする場合は、MemoryPack のコレクションフォーマッターを明示的に登録してください（例: `MemoryPackFormatterProvider.Register(new DictionaryFormatter<string, Result<string, string>>())`）。`[MemoryPackable]` 型のメンバーにあるコレクションは `MemoryPack.Generator` が自動登録します。

## `[MemoryPackable]` メンバーと `VersionTolerant`

`NOPE.Runtime` は MemoryPack に依存しないため、`Result<T, E>` と `Maybe<T>` に `[MemoryPackable]` は付与できません。

- **参照を含む直接フィールド**（`Result<string, string>`、`Result<int, string>`、`Maybe<string>`、`Maybe<MyPayload>`）: フィールドまたはプロパティに **`[MemoryPackAllowSerialize]`** を付けると、`MemoryPack.Generator` が登録済みフォーマッターを使用します。
- **アンマネージ直接フィールド**（`Result<int, MyError>`、`Maybe<int>`）と**コレクションフィールド**（`List<Result<...>>`、`Result<...>[]`、`Dictionary<string, Maybe<...>>`）: 属性は不要です。
- **`GenerateType.VersionTolerant`**: 親オブジェクトのヘッダーにメンバーごとのバイト長が書き込まれるため、`Result<T, E>`・`Maybe<T>` ともにバージョン耐性シリアライズが機能します。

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

## ワイヤーフォーマットと実測サイズ

### 参照を含む型（`T` または `TError` が参照型、または参照を含む）

- **`Result<T, TError>`**: 1 バイトタグ（`0` = 失敗、`1` = 成功）の直後にエラーまたは値のペイロードが続きます（**ペイロード + 1 バイト**）。`default(Result<T, TError>)` は失敗であり、タグ `0` + `default(TError)` としてシリアライズされます。
- **`Maybe<T>`**: 1 バイトタグ（`0` = `None`、**合計 1 バイト**; `1` = `Some` + 値ペイロード、**ペイロード + 1 バイト**）。
- それ以外のタグバイトは `MemoryPackSerializationException` をスローします。

### アンマネージ型（`T`・`TError` ともに参照を含まない）

MemoryPack はトップレベルの `MemoryPackSerializer.Serialize`/`Deserialize`、配列ライター、ソース生成された `[MemoryPackable]` メンバーにおいて、すべてのアンマネージ構造体をカスタムフォーマッターを経由せずネイティブメモリレイアウト（`Unsafe.SizeOf<T>()`）で直接コピーします（`Nullable<T>` や `ValueTuple` と同じ仕様）。MemoryPack 自身の `NullableFormatter<T>` に倣い、`ResultFormatter<T, TError>` と `MaybeFormatter<T>` もアンマネージ型では `DangerousWriteUnmanaged` / `DangerousReadUnmanaged` に委譲するため、`netstandard2.1` の `List<T>` や `Dictionary<string, T>` がトップレベルと同一のバイト列になり IL2CPP でも安全に動作します。

そのため、アンマネージ型のシリアライズサイズはペイロード + 1 バイトではなく `Unsafe.SizeOf<T>()` です。.NET 9.0.3（Arm64）、Unity 6000.0.85f2 Mono（Arm64）、Unity 6000.0.85f2 IL2CPP（Arm64、High ストリッピング）で実測した結果、3 つのランタイムすべてでサイズ・フィールドオフセット・ゴールデンバイト列が完全に一致しました。

| 型 | `Unsafe.SizeOf` | 実測フィールドオフセット (`Unsafe.ByteOffset`) | ランタイム間のゴールデンバイト (.NET → Unity Mono & IL2CPP) |
|---|---|---|---|
| `Result<int, SampleErrorCode>` | 12 B | `_value@0`, `IsSuccess@4`, `_error@8` | 一致 |
| `Result<long, byte>` | 16 B | `_value@0`, `IsSuccess@8`, `_error@9` | 一致 |
| `Maybe<int>` | 8 B | `_hasValue@0`, `_value@4` | 一致 |
| `Maybe<byte>` | 2 B | `_hasValue@0`, `_value@1` | 一致 |
