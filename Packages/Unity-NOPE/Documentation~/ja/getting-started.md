# はじめに

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../getting-started.md) · [한국어](../ko/getting-started.md) · **日本語** · [中文](../zh-CN/getting-started.md)</sub>

## インストール方法

次のどれか1つを選んでください。どの方法でも同じパッケージ `com.kwanjoong.nope` が入り、このパッケージはほかのパッケージに依存しません。

| 方法 | 手順 |
|---|---|
| OpenUPM | `openupm add com.kwanjoong.nope` |
| Package Manager | **Window › Package Manager › + › Add package from git URL…** で `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE` を貼り付け |
| `Packages/manifest.json` | 同じURLを `dependencies` に追加（下記） |
| コピー | リポジトリをクローンまたはダウンロードし、`Packages/Unity-NOPE` をプロジェクトの `Packages/` か `Assets/Plugins` に配置 |

```json
{
  "dependencies": {
    "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.7.0"
  }
}
```

### バージョン

タグのないGit URLは `main` の最新コミットをインストールします。`main` は常に最新リリースです。Unityはインストールしたコミットを `Packages/packages-lock.json` に固定するため、新しいリリースはパッケージを更新したときにだけ入ります。バージョンを固定するには、上のようにそのバージョンのタグを付けます。タグには `v` の接頭辞があります（`#1.7.0` ではなく `#v1.7.0`）。すべてのバージョンは [Releases](https://github.com/kwan3854/Unity-NOPE/releases) にあります。

### 定義シンボル

| スクリプティングシンボル | 追加されるもの | 必要なもの |
|---|---|---|
| （なし） | 同期API | なし |
| `NOPE_UNITASK` | `UniTask` の非同期オーバーロード | プロジェクトに [UniTask](https://github.com/Cysharp/UniTask) |
| `NOPE_AWAITABLE` | `Awaitable` の非同期オーバーロード | Unity 6以降 |

**Player Settings › Other Settings › Scripting Define Symbols** で、出荷するすべてのビルドターゲットに定義してください（[理由](async.md#nope_unitask-または-nope_awaitable)）。両方を定義することもできますが、その場合 `async` ラムダに明示的な戻り値の型が必要になることがあります（[両方を定義する場合](async.md#両方を定義する場合)）。

### ストリッピングされたプレイヤー

NOPEはパッケージ依存を持たず、`link.xml`も`[Preserve]`も必要ありません。CI（[Code size and stripped players](https://github.com/kwan3854/Unity-NOPE/actions/workflows/code-size.yml)）は、ゲームがインストールするのと同じ形でNOPEを含むUnity 6000.0.85f2のプレイヤーをビルドし、それぞれでhead-to-headスイートの全シナリオをNOPEの同期APIとUniTask APIで実行します。MonoはManaged Stripping LevelのDisabled、Minimal、Highで、IL2CPPはMinimalとHighで実行します。同じジョブが、NOPEがIL2CPPプレイヤーに加えるコードサイズの予算も守ります。CSharpFunctionalExtensions 3.7.0が失敗するのは、デフォルトでないストリッピング（MinimalまたはHigh）のUnity 6 Monoだけで、最初の`Result`拡張メソッド呼び出しが`TypeInitializationException`を投げます。IL2CPPではどちらのレベルでも動作します。この失敗はこのジョブではなく、Unity 6000.0.85f2で別に測定したものです（[`mono-stripping-6000.0.85f2.txt`](../../../../docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt)）。Unity 7ではMonoが削除されています。Unity 7（7000.0.0a23、CoreCLRとIL2CPPのプレイヤー）は、NOPE 1.4.1でMinimalのみ手動でテストしました（[positioning, 4.6](../../../../docs/design/positioning.md#46-code-size-and-stripping)）。

## サンプルプロジェクト

このリポジトリには、NOPEライブラリの実際の使い方を示すサンプルUnityプロジェクトが含まれています。サンプルプロジェクトの使い方:

1. リポジトリ全体をクローン:
   ```bash
   git clone https://github.com/kwan3854/Unity-NOPE.git
   ```
2. クローンしたリポジトリをUnityプロジェクトとして開く（リポジトリ自体がUnityプロジェクトです）
3. Unityエディタで、次の場所にあるサンプルシーンを開く: `Assets/NOPE_Examples/Scene/`
4. サンプルシーンを実行して、様々なNOPEライブラリの機能を確認
5. `Assets/NOPE_Examples/Scripts/`にあるサンプルコードを参考に学習

## CSharpFunctionalExtensions からの移行

演算子の名前の多くは CSharpFunctionalExtensions と同じですが、名前を置き換えるだけでは移行になりません。CSharpFunctionalExtensions では `default(Result<T, E>)` は成功で、`Result.Of` は例外を捕捉しません。NOPE では `default` は失敗で、`Result.Of` は例外を捕捉します。[移行ガイド](../migrating-from-csharpfunctionalextensions.md)（英語）は、CSharpFunctionalExtensions 3.7.0 のすべてのメソッドファミリーが NOPE で何になるか、そしてコードがコンパイルできても動作が変わる箇所をすべて挙げています。両方のライブラリを並べて実行するテストが、その内容を検証しています。

段階的に移行する場合は、CSharpFunctionalExtensions がすでに入っているプロジェクトに、パッケージの **CSharpFunctionalExtensions interop** サンプル（Package Manager → Unity NOPE → *Samples*）をインポートしてください。Result と Maybe を双方向に変換します。NOPE 自体は CSharpFunctionalExtensions に依存しません。

## R3と一緒に使う

R3も`Unit`と`Result`を宣言しているため、`R3`とNOPEの名前空間を両方インポートしたファイルでは、`Unit`と、`Result.Of(...)`、`Result.SuccessIf(...)`などのファクトリでエラーCS0104（あいまいな参照）になります。ファイル先頭の2行のエイリアスで解決します（[E-1](../../../../docs/design/04-ecosystem-coexistence.md#e-1-unit-and-result-collide-with-r3)）:
```csharp
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;
```

## MemoryPackと一緒に使う

MemoryPack の NuGet アセンブリとともに `com.cysharp.memorypack`（1.21.0 以降）をインストールすると、オプションの `NOPE.MemoryPack` アセンブリが自動コンパイルされ、`Result<T, E>` と `Maybe<T>` 向けの IL2CPP 安全なフォーマッターが利用できます。シリアライズする閉じた型ごとに起動時に `NopeMemoryPack.RegisterResult<T, TError>()` と `NopeMemoryPack.RegisterMaybe<T>()` を呼び出し、`[MemoryPackable]` 型の参照を含む直接の `Result`/`Maybe` フィールドには `[MemoryPackAllowSerialize]` を付けてください（[MemoryPack アダプターガイド](memorypack.md)）。
