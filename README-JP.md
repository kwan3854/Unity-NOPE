<div align="center">

<img src="Documentation~/NOPE.png" alt="NOPE: No Overused Possibly Evil Exceptions" width="480">

### 例外も null もなしに、Unity のための結果とオプショナル値

同期コード、UniTask、Unity 6 の `Awaitable` のための readonly struct `Result<T, E>` と `Maybe<T>`。<br>
ラムダが何もキャプチャしないパイプラインは、何も割り当てません。

[![OpenUPM](https://img.shields.io/npm/v/com.kwanjoong.nope?label=OpenUPM&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.kwanjoong.nope/)
[![.NET CI](https://img.shields.io/github/actions/workflow/status/kwan3854/Unity-NOPE/dotnet-ci.yml?branch=main&label=tests)](https://github.com/kwan3854/Unity-NOPE/actions/workflows/dotnet-ci.yml?query=branch%3Amain)
[![Unity 2022.3+](https://img.shields.io/badge/Unity-2022.3%2B-555?logo=unity)](Packages/Unity-NOPE/package.json)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue)](LICENSE)

[English](README.md) · [한국어](README-KR.md) · **日本語** · [中文](README-CN.md)

</div>

## なぜ NOPE か

<a id="背景と特徴"></a>CI で CSharpFunctionalExtensions（CFE）3.7.0 と比べて測定しました。比率はすべて 2 回目の実行で再現されたものです。

- **速いパイプライン:** Unity 6 IL2CPP プレイヤーで CFE より最大 2.9 倍速い（[チャート](#同期パイプライン)）。
- **ガベージなし:** `static` ラムダなら、測定したすべてのランタイムで購入 1 回あたり 0 B（[チャート](#割り当て)）。
- **UniTask 上の非同期:** `Task` 上の CFE より最大 4.7 倍速く、`Awaitable` では CFE が速い（[チャート](#非同期パイプライン)）。
- **デフォルトで小さい IL2CPP プレイヤー:** Minimal では CFE より 4.90 MB 小さい（[チャート](#コードサイズ)）。
- **隠れたものがない:** 依存パッケージも、グローバル設定も、スレッドの切り替えもない（[機能](#機能概要)）。

<p align="center">
<a id="同期パイプライン" href="docs/benchmarks/head-to-head.md"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/sync-time-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/sync-time-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/sync-time-light-wide.svg">
  <img src="docs/benchmarks/charts/sync-time-light.svg" alt="同期購入 1 回あたりの時間、低いほど良い。Unity 6 IL2CPP: NOPE 60.5 ns、CFE 173 ns、CFE より 2.9 倍速い。Unity 6 Mono: NOPE 104 ns、CFE 260 ns、CFE より 2.5 倍速い。.NET 8: NOPE 11.2 ns、CFE 15.3 ns、CFE より 1.4 倍速い。.NET 9: 保留、2 つのプロセスが一致しない。">
</picture></a><br>
<sub>Unity 6000.0.85f2 IL2CPP（AMD EPYC 9V45）と Mono（AMD EPYC 7763）のプレイヤー、.NET 8.0.34（AMD EPYC 9V74）、Linux x64、GitHub ホストランナー。実行 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890433493">48890433493</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890437495">48890437495</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48897165051">48897165051</a>。<a href="docs/benchmarks/head-to-head.md">ベンチマークページ</a> · <a href="docs/benchmarks/charts/README.md#time-per-synchronous-purchase">表で見る数値</a></sub>
</p>

チャートのラベルは英語です。同じ数値を上の説明と[表](docs/benchmarks/charts/README.md)でも確認できます。

## 30 秒でわかる例

例外も `null` も割り当てもなしに、4 通りの失敗がありうる購入:

```csharp
using NOPE.Runtime.Core.Result;

enum BuyError { NotFound, LevelTooLow, NotEnoughGold, InventoryFull }

Result<Receipt, BuyError> Buy(Player player, Shop shop, int itemId) =>
    shop.Find(itemId)                                        // Result<Item, BuyError>
        .Ensure(player, static (item, p) => item.Level <= p.Level, BuyError.LevelTooLow)
        .Ensure(player, static (item, p) => item.Price <= p.Gold, BuyError.NotEnoughGold)
        .Bind(shop, static (item, s) => s.Reserve(item))     // Result<Receipt, BuyError>
        .Tap(player, static (receipt, p) => p.Gold -= receipt.Price);

string message = Buy(player, shop, 42).Match(
    static receipt => $"Bought {receipt.Item}",
    static error => error == BuyError.NotEnoughGold ? "Not enough gold" : error.ToString());
```

- 各ステップは、前のステップが成功したときだけ実行されます。最初の失敗が残りを飛ばして `Match` に進みます。
- エラーの型は自分で決めます（ここでは enum）。そのため、呼び出しが失敗しうるすべての場合がシグネチャに現れます。
- ラムダは `static` で、コンテキストを状態として受け取るため、パイプラインは何も割り当てません（[コンテキストが必要なパイプライン](Packages/Unity-NOPE/Documentation~/ja/result.md#6-コンテキストが必要なパイプライン)）。

非同期のステップも、UniTask や Unity 6 の `Awaitable` の上で同じようにつなげられます（[非同期](Packages/Unity-NOPE/Documentation~/ja/async.md)）。

## インストール方法

```
openupm add com.kwanjoong.nope
```

または **Window › Package Manager › + › Add package from git URL…** で:

```
https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE
```

バージョンを固定するにはタグを付けます（例: `#v1.8.0`）。このパッケージはほかのパッケージに依存しません。非同期コードには、スクリプティングシンボルを 1 つ定義します:

| シンボル | 追加されるもの | 必要なもの |
|---|---|---|
| `NOPE_UNITASK` | `UniTask` の非同期オーバーロード | [UniTask](https://github.com/Cysharp/UniTask) |
| `NOPE_AWAITABLE` | `Awaitable` の非同期オーバーロード | Unity 6 以降 |

どちらもなければ同期 API を使います。バージョン、両方を定義する場合、ストリッピングされたプレイヤー、サンプルは[はじめに](Packages/Unity-NOPE/Documentation~/ja/getting-started.md)にあります。

この設定はエディターが確認します: UniTask がインストールされているのにアクティブなビルドターゲットにどちらのシンボルも定義されていない場合、またはシンボルがほかのビルドターゲットにだけ定義されている場合、NOPE は警告を1回出します（[詳細](Packages/Unity-NOPE/Documentation~/ja/getting-started.md#定義シンボル)）。

## サンプル

**Window › Package Manager › Unity NOPE › Samples** からインポートします（[詳細](Packages/Unity-NOPE/Documentation~/ja/getting-started.md#サンプル)）。

| サンプル | 内容 | 必要なもの |
|---|---|---|
| Basics | `Result` パイプライン、`Maybe`、分解、アロケーションのない状態渡しオーバーロード | NOPE のみ |
| Async with UniTask | 高速パスを通る非同期パイプライン、状態として渡す `CancellationToken`、失敗と区別されるキャンセル | UniTask と `NOPE_UNITASK` |
| NOPE with VContainer | `Result<T, E>` を返すサービスと `LifetimeScope` で配線する `IStartable` プレゼンター | VContainer |
| NOPE with MessagePipe | `UniTask<Result<T, E>>` 非同期リクエストハンドラー、`Match` 購読者、失敗と区別されるキャンセル | UniTask、`NOPE_UNITASK`、MessagePipe |
| CSharpFunctionalExtensions interop | 段階的な移行のための `ToNope()` と `ToCfe()` | CSharpFunctionalExtensions |

## パフォーマンス

GitHub ホストランナー（Linux x64）の CI で測定し、比率はすべて 2 回目の実行で再現されたものです（[ベンチマークページ](docs/benchmarks/head-to-head.md)）。Unity 7 は保留中（#221）、Android・iOS・WebGL は対象外（#214）で、表の全体は[パフォーマンスガイド](Packages/Unity-NOPE/Documentation~/ja/performance.md)にあります。

### 割り当て

<p align="center">
<a href="docs/benchmarks/head-to-head.md"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/allocations-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/allocations-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/allocations-light-wide.svg">
  <img src="docs/benchmarks/charts/allocations-light.svg" alt="購入 1 回あたりの割り当てバイト、static ラムダ、低いほど良い。enum のエラー: NOPE はすべてで 0 B、CFE は 2 つの Unity 6 プレイヤーで 35 B、.NET 8 と 9 で 0 B。IEquatable のない struct のエラー: NOPE はすべてで 0 B、CFE は IL2CPP 376 B、Mono 445 B、.NET 102 B。">
</picture></a><br>
<sub>Unity 6000.0.85f2 IL2CPP と Mono のプレイヤー: コレクターを止めた状態でのヒープの増加量。.NET 8.0.34 と 9.0.23: ランタイムが数えたバイト。実行 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a>、<a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890437495">48890437495</a>。<a href="docs/benchmarks/head-to-head.md">ベンチマークページ</a> · <a href="docs/benchmarks/charts/README.md#bytes-allocated-per-purchase">表で見る数値</a></sub>
</p>

CFE は、`IEquatable<E>` を実装していない struct のエラーをボックス化します。キャプチャするラムダはどちらのライブラリでもクロージャを割り当てますが、NOPE の[ステート渡しオーバーロード](Packages/Unity-NOPE/Documentation~/ja/result.md#6-コンテキストが必要なパイプライン)なら、同期コードと `Result` の非同期チェーンではこれをなくせます（[詳しく](Packages/Unity-NOPE/Documentation~/ja/performance.md#同期パイプライン)、[割り当てベースライン](docs/testing/allocation-baseline.md)）。

### 非同期パイプライン

<p align="center">
<a href="docs/benchmarks/head-to-head.md#async-the-task-types-floors-2"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/async-mono-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/async-mono-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/async-mono-light-wide.svg">
  <img src="docs/benchmarks/charts/async-mono-light.svg" alt="Unity 6 Mono プレイヤーでの非同期購入、static ラムダ、低いほど良い。すべてのステップが即座に完了: UniTask 上の NOPE 370 ns、手書きの UniTask 214 ns、Awaitable 上の NOPE 3,461 ns、手書きの Awaitable 1,581 ns、Task 上の CFE 1,739 ns、手書きの Task 703 ns。すべてのステップが中断: 1,854、813、5,248、2,705、6,958、3,383 ns。">
</picture></a><br>
<sub>Unity 6000.0.85f2 Mono プレイヤー、Linux x64、AMD EPYC 7763。実行 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890429330">48890429330</a> と <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890433493">48890433493</a>。<a href="docs/benchmarks/head-to-head.md#async-the-task-types-floors-2">ベンチマークページ</a> · <a href="docs/benchmarks/charts/README.md#async-purchase-on-the-unity-6000085f2-mono-player">表で見る数値</a></sub>
</p>

各ライブラリはそれぞれのタスク型の上で、同じ型の手書きメソッド（その型の下限）と並べて測定しており、NOPE の優位の多くは UniTask の低い下限によるものです。すべてのステップが即座に完了するとき、`Awaitable` 上の NOPE は `Task` 上の CFE より遅いため、速度が重要な場所では UniTask を使ってください（[詳しく](Packages/Unity-NOPE/Documentation~/ja/performance.md#非同期パイプライン)）。

### コードサイズ

<p align="center">
<a href="docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player"><picture>
  <source media="(prefers-color-scheme: dark) and (min-width: 768px)" srcset="docs/benchmarks/charts/code-size-dark-wide.svg">
  <source media="(prefers-color-scheme: dark)" srcset="docs/benchmarks/charts/code-size-dark.svg">
  <source media="(min-width: 768px)" srcset="docs/benchmarks/charts/code-size-light-wide.svg">
  <img src="docs/benchmarks/charts/code-size-light.svg" alt="各ライブラリが IL2CPP プレイヤーに加えるサイズ、低いほど良い。Minimal ストリッピング: NOPE 3.27 MB、CFE 8.17 MB。High ストリッピング: NOPE 542 KB、CFE 409 KB。">
</picture></a><br>
<sub>Unity 6000.0.85f2、IL2CPP、Release、Faster runtime、Linux x64（ELF64）。ライブラリのない同じプレイヤーと比べたセクションのバイト数（NOPE は UniTask バックエンド）。1 MB = 1,000,000 バイト。実行 <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48890424901">48890424901</a> と <a href="https://github.com/kwan3854/Unity-NOPE/actions/runs/48895969474">48895969474</a>。<a href="docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player">ベンチマークページ</a> · <a href="docs/benchmarks/charts/README.md#what-each-library-adds-to-an-il2cpp-player">表で見る数値</a></sub>
</p>

NOPE は Minimal（Unity のデフォルト）では小さく、High では大きくなります（[詳しく](Packages/Unity-NOPE/Documentation~/ja/performance.md#コードサイズ)）。<a id="パフォーマンスに関する注意"></a>ライブラリよりも設定のほうが効きます（[パフォーマンスに関する注意](Packages/Unity-NOPE/Documentation~/ja/performance.md#パフォーマンスに関する注意)）。アンマネージ型の型引数であれば、`Result<T, E>` と `Maybe<T>` はデータとして [Burst](Packages/Unity-NOPE/Documentation~/ja/performance.md#burst) でコンパイルできますが、演算子は使えません。

## 機能概要

<table>
<tr>
<td width="50%" valign="top"><b><code>Result&lt;T, E&gt;</code></b><br>成功、または自分で決めた型のエラー。<code>Bind</code>、<code>Map</code>、<code>Ensure</code>、<code>Tap</code>、<code>Match</code>、<code>Combine</code> などでつなげます。<a href="Packages/Unity-NOPE/Documentation~/ja/result.md">ガイド</a></td>
<td width="50%" valign="top"><b><code>Maybe&lt;T&gt;</code></b><br><code>null</code> を使わない値または値なし: LINQ、コレクションヘルパー、破棄された Unity オブジェクトを値なしとして扱う機能、Inspector のフィールド用の <code>SerializableMaybe&lt;T&gt;</code>。<a href="Packages/Unity-NOPE/Documentation~/ja/maybe.md">ガイド</a></td>
</tr>
<tr>
<td valign="top"><b>同期と非同期</b><br>UniTask や Unity 6 の <code>Awaitable</code> の上で同じ演算子。同期と非同期のステップをどう組み合わせてもかまいません。<a href="Packages/Unity-NOPE/Documentation~/ja/async.md">ガイド</a></td>
<td valign="top"><b>設計からガベージなし</b><br>readonly struct と静的な演算子。ステート渡しオーバーロードは、クロージャなしでコンテキストを渡します。<a href="Packages/Unity-NOPE/Documentation~/ja/result.md#6-コンテキストが必要なパイプライン">ガイド</a></td>
</tr>
<tr>
<td valign="top"><b>Unity アダプター</b><br><code>UnityWebRequest</code> と <code>JsonUtility</code> の失敗を、1 つのエラー型を持つ Result として。<a href="Packages/Unity-NOPE/Documentation~/ja/unity-adapters.md">ガイド</a></td>
<td valign="top"><b>アナライザー</b><br><code>NOPE001</code> は Result を捨てると警告します。パッケージに含まれていて、インストールは不要です。<a href="#アナライザー">下へ</a></td>
</tr>
<tr>
<td valign="top"><b>依存なし</b><br>単体でインストールでき、<code>link.xml</code> も不要です。CI はストリッピングされた Mono と IL2CPP のプレイヤーで実行しています。<a href="Packages/Unity-NOPE/Documentation~/ja/getting-started.md#ストリッピングされたプレイヤー">ガイド</a></td>
<td valign="top"><b>隠れた動作なし</b><br>グローバル設定も、独自のスレッド切り替えもありません。<code>default(Result&lt;T, E&gt;)</code> は失敗です。<a href="Packages/Unity-NOPE/Documentation~/ja/when-cfe-is-better.md#メインスレッドに戻る動作に頼っているとき">詳しく</a></td>
</tr>
<tr>
<td valign="top"><b>R3 アダプター</b><br><code>Observable&lt;Result&lt;T, E&gt;&gt;</code> と <code>Maybe&lt;T&gt;</code> ストリーム向けのオプショナルアセンブリ <code>NOPE.R3</code>（要素あたり 0 B、R3 導入時のみコンパイル）。<a href="Packages/Unity-NOPE/Documentation~/ja/r3.md">ガイド</a></td>
<td valign="top"><b>MemoryPack アダプター</b><br><code>Result&lt;T, E&gt;</code> と <code>Maybe&lt;T&gt;</code> 向けの IL2CPP 安全なフォーマッターを提供するオプションの <code>NOPE.MemoryPack</code> アセンブリ（MemoryPack 導入時のみコンパイル、未導入時は 0 B）。<a href="Packages/Unity-NOPE/Documentation~/ja/memorypack.md">ガイド</a></td>
</tr>
</table>

## NOPE と CFE をひと目で比較

<a id="csharpfunctionalextensionsのほうが適している場合"></a>項目ごとに、どちらが優位かをまとめました。詳しくは各項目のリンク先にあります。

| | 優位 | 概要 |
|---|---|---|
| [同期パイプライン](#同期パイプライン) | **NOPE** | 2.9 倍（IL2CPP）、2.5 倍（Mono）、1.4 倍（.NET 8）速い |
| [割り当て](#割り当て) | **NOPE** | `static` ラムダで 0 B。CFE は Unity 6 で 35 B（enum エラー）〜445 B（`IEquatable` なしの struct エラー） |
| [キャプチャするラムダ](Packages/Unity-NOPE/Documentation~/ja/when-cfe-is-better.md#ラムダがキャプチャするとき) | 互角 | どちらも同じクロージャを割り当てる。NOPE の時間は CFE の 0.83×（Mono） |
| [UniTask 上の NOPE](#非同期パイプライン) | **NOPE** | `Task` 上の CFE より 3.8 倍〜4.7 倍速い（Unity 6 Mono） |
| [`Awaitable` 上の NOPE](Packages/Unity-NOPE/Documentation~/ja/when-cfe-is-better.md#awaitableを使うとき) | 条件次第 | 即座に完了するときは `Task` 上の CFE が 2.0 倍、中断するときは NOPE が 1.3 倍速い（Unity 6 Mono） |
| [`Task`・`ValueTask` 上の非同期](Packages/Unity-NOPE/Documentation~/ja/when-cfe-is-better.md#非同期コードがtaskやvaluetaskの上にあるとき) | **CFE** | NOPE には UniTask か `Awaitable` が必要 |
| [IL2CPP のサイズ（Minimal）](#コードサイズ) | **NOPE** | +3.27 MB 対 +8.17 MB。Minimal は Unity のデフォルト |
| [IL2CPP のサイズ（High）](Packages/Unity-NOPE/Documentation~/ja/when-cfe-is-better.md#highでストリッピングするとき) | **CFE** | +409 KB 対 +542 KB |
| [アナライザー](#アナライザー) | **NOPE** | `NOPE001`〜`NOPE008` をパッケージに同梱。CFE のパッケージにはなし |
| [`await` 後のメインスレッド復帰](Packages/Unity-NOPE/Documentation~/ja/when-cfe-is-better.md#メインスレッドに戻る動作に頼っているとき) | **CFE** | 設定すればメインスレッドで再開できる。NOPE はスレッドを切り替えない |
| [API の広さ](Packages/Unity-NOPE/Documentation~/ja/when-cfe-is-better.md#結果とオプショナル値以上のものが必要なとき) | **CFE** | NOPE は CFE の 62 のメソッドファミリーのうち 38 を提供。`Entity`・`ValueObject` はなし |
| [単一の `using`](Packages/Unity-NOPE/Documentation~/ja/when-cfe-is-better.md#usingを1つで済ませたいとき) | **CFE** | NOPE の API は 3 つの名前空間に分かれている |

[CFE が同等以上だった測定ケースの一覧](docs/benchmarks/head-to-head.md#where-cfe-is-as-good-or-better) · [CFE からの移行](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)（英語）

## アナライザー

パッケージには Roslyn アナライザーが 8 つ含まれており、Unity 2022.3 以降で `NOPE.Runtime` を参照するすべてのアセンブリで動作します。インストールは不要で、プレイヤービルドには何も入りません。

| ルール | デフォルト | 報告する内容 |
|---|---|---|
| `NOPE001` | Warning | 文が `Result<T, E>` を捨て（await の有無を問わず）、失敗が消える場合。 |
| `NOPE002` | Off | `await` の後の `catch (Exception)`。キャンセルも一緒に捕まえます。 |
| `NOPE003` | Off | 例外になりうる `Value` や `Error` の読み取り。経路に確認がないか、状態が逆の場合です。 |
| `NOPE004` | Off | state を渡すオーバーロードがある演算子に渡した、キャプチャするラムダ。呼び出しのたびにクロージャーを割り当てます。 |
| `NOPE005` | Off | `UnityEngine.Object` の `Maybe<T>.From`。破棄されたオブジェクトを値として持ちます。`FromAlive` はそれを `None` にします。 |
| `NOPE006` | Off | NOPE のメソッドが同期コールバックとして受け取る `async` ラムダ（`async void`、または返された `Result` の中のタスク）。 |
| `NOPE007` | Off | `default(Result<T, E>)` または `new Result<T, E>()`: どのコードも選んでいない失敗。 |
| `NOPE008` | Off | `Success(null)`、`Failure(null)`、または `Result` に変換される定数の `null`。 |

`NOPE003`、`NOPE004`、`NOPE005` にはコード修正が付いています。Rider、Visual Studio、VS Code がコードの書き換えを提案します。たとえば `Map(x => x + bonus)` を `Map(bonus, static (x, bonus) => x + bonus)` に書き換えます。

```csharp
Save(data);       // NOPE001: 失敗が消える
_ = Save(data);   // OK: 明示的に捨てている
```

> [!IMPORTANT]
> プロジェクトが警告をエラーにしている場合、無視した Result でコンパイルが失敗します。対処の仕方、ルールを下げる方法、1 か所だけ抑制する方法は[アナライザーのガイド](Packages/Unity-NOPE/Documentation~/ja/analyzers.md)にあります。

## ガイド

| ガイド | 内容 |
|---|---|
| <a id="サンプルプロジェクト"></a><a id="csharpfunctionalextensions-からの移行"></a>[はじめに](Packages/Unity-NOPE/Documentation~/ja/getting-started.md) | 詳しいインストール、シンボル、ストリッピングされたプレイヤー、サンプル、同じファイルでの R3 |
| <a id="resultteの使い方"></a><a id="1-resultの作成"></a><a id="2-combine--combinevalues"></a><a id="3-successif-failureif-of"></a><a id="4-bind-map-maperror-tap-ensure-match-finally"></a><a id="5-表示と分解"></a><a id="6-コンテキストが必要なパイプライン"></a>[Result\<T, E\>](Packages/Unity-NOPE/Documentation~/ja/result.md) | Result の作成、結合、連結、表示と分解、ステート渡しオーバーロード |
| <a id="maybetの使い方"></a><a id="1-maybeの作成"></a><a id="2-主要なmaybeメソッド"></a><a id="3-コレクションヘルパー"></a><a id="4-linq連携"></a><a id="5-unityオブジェクトの生存確認破棄されたオブジェクト"></a>[Maybe\<T\>](Packages/Unity-NOPE/Documentation~/ja/maybe.md) | Maybe の作成、メソッド、コレクションヘルパー、LINQ、Unity オブジェクトの生存確認 |
| <a id="非同期サポート"></a><a id="nope_unitask-または-nope_awaitable"></a><a id="両方を定義する場合"></a><a id="同期--非同期ブリッジング"></a>[非同期](Packages/Unity-NOPE/Documentation~/ja/async.md) | UniTask または `Awaitable`、両方を定義する場合、同期 ↔ 非同期ブリッジング、キャンセルをキャンセルのまま残す（`CatchPolicy`） |
| <a id="unityアダプター-unitywebrequestとjsonutility"></a>[Unity アダプター](Packages/Unity-NOPE/Documentation~/ja/unity-adapters.md) | `UnityWebRequest` と `JsonUtility` を Result として |
| [アナライザー](Packages/Unity-NOPE/Documentation~/ja/analyzers.md) | `NOPE001`〜`NOPE008` が報告するものとしないもの、重大度、抑制、コード修正 |
| <a id="簡単なビフォーアフター"></a><a id="nopeなし"></a><a id="nopeあり"></a><a id="使用例"></a>[使用例](Packages/Unity-NOPE/Documentation~/ja/examples.md) | ビフォー＆アフターと短いレシピ |
| [パフォーマンス](Packages/Unity-NOPE/Documentation~/ja/performance.md) | head-to-head の数値の全体、ライブラリより効く設定、そして Burst（型のみ） |
| [CFE のほうが適している場合](Packages/Unity-NOPE/Documentation~/ja/when-cfe-is-better.md) | 上の各ケースとその数値 |
| [CFE からの移行](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)（英語） | CFE の各メソッドファミリーが NOPE で何になるか、動作の違い |
| <a id="apiリファレンス"></a>[すべてのガイドと API の一覧](Packages/Unity-NOPE/Documentation~/ja/README.md) | 目次、機能一覧、API リファレンス |

## ライセンス

MIT。[LICENSE](LICENSE) を参照してください。コントリビューションとプルリクエストを歓迎します: [CONTRIBUTING.md](CONTRIBUTING.md) を参照してください。
