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
    "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.8.0"
  }
}
```

### バージョン

タグのないGit URLは `main` の最新コミットをインストールします。`main` は常に最新リリースです。Unityはインストールしたコミットを `Packages/packages-lock.json` に固定するため、新しいリリースはパッケージを更新したときにだけ入ります。バージョンを固定するには、上のようにそのバージョンのタグを付けます。タグには `v` の接頭辞があります（`#1.8.0` ではなく `#v1.8.0`）。すべてのバージョンは [Releases](https://github.com/kwan3854/Unity-NOPE/releases) にあります。

### 定義シンボル

| スクリプティングシンボル | 追加されるもの | 必要なもの |
|---|---|---|
| （なし） | 同期API | なし |
| `NOPE_UNITASK` | `UniTask` の非同期オーバーロード | プロジェクトに [UniTask](https://github.com/Cysharp/UniTask) |
| `NOPE_AWAITABLE` | `Awaitable` の非同期オーバーロード | Unity 6以降 |

**Player Settings › Other Settings › Scripting Define Symbols** で、出荷するすべてのビルドターゲットに定義してください（[理由](async.md#nope_unitask-または-nope_awaitable)）。両方を定義することもできますが、その場合 `async` ラムダに明示的な戻り値の型が必要になることがあります（[両方を定義する場合](async.md#両方を定義する場合)）。

この設定はエディターが確認します。スクリプトの読み込み時と、ビルドターゲットを切り替えた後に、UniTask がインストールされているのにアクティブなビルドターゲットにどちらのシンボルも定義されていない場合、または `NOPE_UNITASK` か `NOPE_AWAITABLE` がほかのビルドターゲットにだけ定義されている場合、NOPE は警告を1回出します。この確認はエディター専用のアセンブリ `NOPE.Editor` にあり、プレイヤーには何も追加しません。あるビルドターゲットで無効にするには、そのターゲットに `NOPE_NO_SETUP_WARNING` を定義してください。

### ストリッピングされたプレイヤー

NOPEはパッケージ依存を持たず、`link.xml`も`[Preserve]`も必要ありません。CI（[Code size and stripped players](https://github.com/kwan3854/Unity-NOPE/actions/workflows/code-size.yml)）は、ゲームがインストールするのと同じ形でNOPEを含むUnity 6000.0.85f2のプレイヤーをビルドし、それぞれでhead-to-headスイートの全シナリオをNOPEの同期APIとUniTask APIで実行します。MonoはManaged Stripping LevelのDisabled、Minimal、Highで、IL2CPPはMinimalとHighで実行します。同じジョブが、NOPEがIL2CPPプレイヤーに加えるコードサイズの予算も守ります。CSharpFunctionalExtensions 3.7.0が失敗するのは、デフォルトでないストリッピング（MinimalまたはHigh）のUnity 6 Monoだけで、最初の`Result`拡張メソッド呼び出しが`TypeInitializationException`を投げます。IL2CPPではどちらのレベルでも動作します。この失敗はこのジョブではなく、Unity 6000.0.85f2で別に測定したものです（[`mono-stripping-6000.0.85f2.txt`](../../../../docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt)）。Unity 7ではMonoが削除されています。Unity 7（7000.0.0a23、CoreCLRとIL2CPPのプレイヤー）は、NOPE 1.4.1でMinimalのみ手動でテストしました（[positioning, 4.6](../../../../docs/design/positioning.md#46-code-size-and-stripping)）。

### Null許容参照型

NOPEの公開APIにはnullable注釈が付いています。注釈が意味を持つのは、Null許容参照型を有効にしたコード（ファイルの`#nullable enable`、または`csc.rsp`の`-nullable:enable`）だけで、有効にしていないコードではコンパイラが無視します。どちらの場合も実行時の動作は変わらず、どの呼び出しも別のオーバーロードにバインドされることはありません。

| API | 注釈 | nullableを有効にしたコードでは |
|---|---|---|
| `Maybe<T>.From`、`T`からの変換、`Or(fallbackValue)`、`Maybe.FromAlive` | `T?`を受け取る | nullを受け取ると`None`になります。`Value`は`T`で、`HasValue`の確認後はnullではありません |
| `TryGetValue`、`TryGetError`、`TryGetAlive` | `[MaybeNullWhen(false)] out T` | 呼び出しが`true`を返した側ではout値はnullではありません |
| `GetValueOrDefault(defaultValue = default)` | `T?`を返す、`[NotNullIfNotNull]` | nullでない既定値を渡せばnullではなく、渡さなければnullの可能性があります（使うとCS8602） |
| `UniTask<Maybe<T>>`や`Awaitable<Maybe<T>>`の`GetValueOrDefault(defaultValue)` | `UniTask<T?>`や`Awaitable<T?>`を返す | nullでない既定値を渡してもnullの可能性があります（使うとCS8602）。属性はタスクの型引数には届きません。先に`Maybe`を`await`してから、同期の`GetValueOrDefault(defaultValue)`を呼んでください |
| `Deconstruct` | `out T? value`、`out E? error` | ない側は`default`です。`isSuccess`や`hasValue`を確認してから`!`か`Value`を使ってください |
| `Success(value)`、`Failure(error)`、`Result<T, E>`への変換、`Ensure(…, error)`などその他の演算子 | `T`と`E`のまま | nullでない`T`や`E`にnullを渡すと警告します（CS8625、CS8604）。nullが正しい値なら`Result<string?, E>`と書いてください |
| `Value`、`Error` | `T`、`E` | nullでない型引数ではnullではなく、`IsSuccess`の後に追加の確認は要りません |
| `Dictionary<TKey, TValue>`の`TryFind(key)` | .NETの`Dictionary`と同じ`where TKey : notnull` | `Dictionary<string?, V>`で呼ぶと警告します（CS8714）。`IReadOnlyDictionary<TKey, TValue>`のオーバーロードにはこの制約はありません |

コンパイラが見ないもの：`default(Result<T, E>)`は`Error`が`default(E)`の失敗で、参照型ならnullです（[U-2](../../../../docs/design/05-unity-semantics.md)）。nullの成功値を持つ`Result<string?, E>`は`GetValueOrDefault("x")`でnullを返します。`E`がnullの引数から推論される場合（`result.Ensure(check, null)`）、Roslyn 4.3以降はnull（CS8625）ではなくレシーバー（CS8620）を報告します。

## サンプル

<a id="サンプルプロジェクト"></a>パッケージにはサンプルが5つ含まれています。インポートするには、**Window › Package Manager › Unity NOPE › Samples** を開いて **Import** を押します。Unity はサンプルを `Assets/Samples/Unity NOPE/<バージョン>/<サンプル>` にコピーし、それ以降はあなたのコードになります。

| サンプル | 内容 | コンパイルされる条件 |
|---|---|---|
| **Basics** | `Result` パイプライン、`Maybe`、分解（deconstruction）、そして `static` ラムダと失敗時にだけ実行されるエラーファクトリーを使う状態渡しオーバーロード | NOPE 1.7.0 以降がインストールされているとき |
| **Async with UniTask** | タスクが完了済みなら高速パスを通る非同期パイプライン、状態として渡す `CancellationToken`、失敗にならないキャンセル | UniTask がインストールされ、`NOPE_UNITASK` が定義されているとき |
| **NOPE with VContainer** | `Result<T, E>` を返すサービスと `LifetimeScope` で配線する `IStartable` プレゼンター、DI 境界を値として越えるエラー | NOPE 1.7.0 以降と VContainer 1.7.0 以降（`jp.hadashikick.vcontainer`）がインストールされているとき |
| **NOPE with MessagePipe** | `UniTask<Result<T, E>>` を返す非同期リクエストハンドラー、配信された結果を `Match` で処理する購読者、失敗と区別されるキャンセル | UniTask、`NOPE_UNITASK`、MessagePipe 1.3.0 以降（`com.cysharp.messagepipe`）がそろっているとき |
| **CSharpFunctionalExtensions interop** | 段階的な移行のための `ToNope()` と `ToCfe()`（[下記](#csharpfunctionalextensions-からの移行)） | 常に：CSharpFunctionalExtensions のあるプロジェクトにだけインポートしてください。ないとプロジェクトが CS0246 でコンパイルできなくなります |

CSharpFunctionalExtensions interop 以外のすべてのサンプルには define constraint があり、必要なものがない状態でインポートすると、プロジェクトを壊す代わりに何もコンパイルしません。各サンプルには README があり、実行可能なサンプルには GameObject に追加して Play Mode で結果をログに出すコンポーネントも含まれています。

自分のコードがアセンブリ定義（asmdef）にあり、`NOPE_UNITASK` を定義している場合は、サンプルと同じく `NOPE.Runtime` に加えて `UniTask` も参照してください。このとき NOPE の一部のオーバーロードが UniTask の型を使うため、参照がないと `Map` や `TryFind` などの呼び出しでコンパイラーが CS0012 を報告します。

## CSharpFunctionalExtensions からの移行

演算子の名前の多くは CSharpFunctionalExtensions と同じですが、名前を置き換えるだけでは移行になりません。CSharpFunctionalExtensions では `default(Result<T, E>)` は成功で、`Result.Of` は例外を捕捉しません。NOPE では `default` は失敗で、`Result.Of` は例外を捕捉します。[移行ガイド](../migrating-from-csharpfunctionalextensions.md)（英語）は、CSharpFunctionalExtensions 3.7.0 のすべてのメソッドファミリーが NOPE で何になるか、そしてコードがコンパイルできても動作が変わる箇所をすべて挙げています。両方のライブラリを並べて実行するテストが、その内容を検証しています。

段階的に移行する場合は、CSharpFunctionalExtensions がすでに入っているプロジェクトに、パッケージの **CSharpFunctionalExtensions interop** サンプル（Package Manager → Unity NOPE → *Samples*）をインポートしてください。Result と Maybe を双方向に変換します。NOPE 自体は CSharpFunctionalExtensions に依存しません。

## R3と一緒に使う

R3も`Unit`と`Result`を宣言しているため、`R3`とNOPEの名前空間を両方インポートしたファイルでは、`Unit`と、`Result.Of(...)`、`Result.SuccessIf(...)`などのファクトリでエラーCS0104（あいまいな参照）になります。ファイル先頭の2行のエイリアスで解決します（[E-1](../../../../docs/design/04-ecosystem-coexistence.md#e-1-unit-and-result-collide-with-r3)）:
```csharp
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;
```

`com.cysharp.r3`（1.0.4 以降）が導入されていると、`Observable<Result<T, E>>` と `Maybe<T>` ストリーム向けのオプショナルアセンブリ `NOPE.R3` が自動でコンパイルされます（[R3 アダプターガイド](r3.md)）。

## MemoryPackと一緒に使う

MemoryPack の NuGet アセンブリとともに `com.cysharp.memorypack`（1.21.0 以降）をインストールすると、オプションの `NOPE.MemoryPack` アセンブリが自動コンパイルされ、`Result<T, E>` と `Maybe<T>` 向けの IL2CPP 安全なフォーマッターが利用できます。シリアライズする閉じた型ごとに起動時に `NopeMemoryPack.RegisterResult<T, TError>()` と `NopeMemoryPack.RegisterMaybe<T>()` を呼び出し、`[MemoryPackable]` 型の参照を含む直接の `Result`/`Maybe` フィールドには `[MemoryPackAllowSerialize]` を付けてください（[MemoryPack アダプターガイド](memorypack.md)）。
