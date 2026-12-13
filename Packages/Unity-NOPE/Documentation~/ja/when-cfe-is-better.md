# CSharpFunctionalExtensionsのほうが適している場合

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../when-cfe-is-better.md) · [한국어](../ko/when-cfe-is-better.md) · **日本語** · [中文](../zh-CN/when-cfe-is-better.md)</sub>

次の場合は、CSharpFunctionalExtensions（CFE）3.7.0のほうが適しているか、同等です。[パフォーマンス](performance.md)と同じく、このページのhead-to-headの数値は[ベンチマークページ](../../../../docs/benchmarks/head-to-head.md)のCI実行、つまりGitHubホストのランナー（Linux x64）で測定したものです。このページには、測定したケースのうち[CFEが同等以上のもの](../../../../docs/benchmarks/head-to-head.md#where-cfe-is-as-good-or-better)がすべて載っています。

## 結果とオプショナル値以上のものが必要なとき

CFEのAPIのほうが広範です。CFEの62のメソッドファミリーのうち、NOPEは29を同じ名前で、9を別の名前で持ち、24は意図的に含めていません。CFEにはドメインモデリング用の基底クラス（`Entity`、`ValueObject`など）、`System.Text.Json`コンバーター（net8.0アセット）、グローバルな`Result.Configuration`、そして4種類の結果型もあります。NOPEにあるのは`Result<T, E>`だけです。[移行ガイド](../migrating-from-csharpfunctionalextensions.md)に各ファミリーと、検索と置換では見つからない[15の動作の違い](../migrating-from-csharpfunctionalextensions.md#behaviour-differences)が載っています。

## 非同期コードが`Task`や`ValueTask`の上にあるとき

CFEの非同期APIは、どの.NETランタイムにもある`Task`と`ValueTask`の上で、ほかのパッケージなしに動きます。NOPEの非同期APIにはUniTaskか、Unity 6の`Awaitable`が必要です（[非同期コード](../migrating-from-csharpfunctionalextensions.md#asynchronous-code)）。CoreCLRでは両者は近い結果です:

- すべてのステップが即座に完了する場合、ページは`Task`上のCFEに対する比率を保留しており、.NET 8.0.34（AMD EPYC 9V74）の生の数値では`Task`上のCFEが上回ります: 共有プロセスでUniTask上のNOPEは、キャプチャするラムダでその時間の1.37×、`static`ラムダで1.44×かかります（[.NET 8.0.34の行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)）。.NET 8.0.34と.NET 9.0.23（Intel Xeon 6975P-C。[.NET 9.0.23の行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)）でのこのシナリオの8行すべてで、NOPEの演算子がUniTaskの下限の上に加える時間は、CFEの演算子が`Task`の下限の上に加える時間より9.61〜51.8 ns多くなっています（[内訳](../../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors)）。
- そのシナリオで、`ValueTask`上のCFEは`static`ラムダではNOPEと同じく0 B、キャプチャするラムダではNOPEと同じく購入1回あたり160 Bを割り当てます（.NET 8.0.34と.NET 9.0.23）。時間は短くありません: UniTask上のNOPEは、キャプチャするラムダと`static`ラムダでその時間の、.NET 8.0.34（AMD EPYC 9V74）で0.83×と0.82×、.NET 9.0.23（Intel Xeon 6975P-C）で0.69×と0.63×で、4つとも分離実行で再現されています（[.NET 8.0.34の行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)、[.NET 9.0.23の行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)）。
- CoreCLRでNOPEのほうが速い場合（[非同期パイプライン](performance.md#非同期パイプライン)のすべてのステップが中断する場合）も、差の大部分はUniTaskの低い下限によるものです。
## `Awaitable`を使うとき

すべてのステップが即座に完了する場合、NOPEの`Awaitable`バックエンドは`Task`上のCFEよりCPUコストが大きくなります。Unity 6000.0.85f2 Monoプレイヤー（Linux x64、AMD EPYC 7763）では、`static`ラムダでCFEの時間の1.99×（3,461対1,739 ns）、キャプチャするラムダで1.80×かかり、そこでは手書きの`async Awaitable`メソッドが1,581 ns、手書きの`async Task`メソッドが703 nsです（[Monoの行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3)）。すべてのステップが中断する場合は、CFEの時間の0.75×と0.78×です（`static`ラムダで5,248対6,958 ns。手書きの`async Awaitable`メソッドは2,705 ns、`async Task`メソッドは3,383 ns。[Monoの行](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3)）。Unity 6000.0.85f2 IL2CPPプレイヤー（Linux x64、AMD EPYC 9V45）では、すべてのステップが即座に完了する場合、`Task`上のCFEの4,334 nsに対して12,894 nsで、手書きのメソッドは6,172 ns（`Awaitable`）と1,572 ns（`Task`）でした。この比率は再現されていません: 2回目の実行で2つのプロセスの手書きのメソッド（twin）が一致しなかったため保留されました（[IL2CPPの行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)）。`static`ラムダでは、どちらのプレイヤーでも0 Bを割り当てます。速度が必要なら、NOPEのUniTaskバックエンドを使ってください。

## メインスレッドに戻る動作に頼っているとき

`Result.Configuration.DefaultConfigureAwait = true`では、`TaskCompletionSource`がスレッドプールのスレッドで完了した後、`Task`上のCFEは20回中20回メインスレッドで再開しました。NOPEは自らスレッドを移さず、そのような設定もありません: `UniTaskCompletionSource`がプールスレッドで完了した後、UniTask上のNOPEは手書きのUniTaskコードと同じく、20回中20回メインスレッドの外で続行しました。.NET 8.0.34で模擬メインスレッドを使い、また2つのUnity 6000.0.85f2プレイヤー（Linux x64）のメインスレッドで測定しました（[スレッドアフィニティ](../../../../docs/benchmarks/head-to-head.md#thread-affinity)）。NOPEでは、次のステップに必要なところで自分でメインスレッドに戻ってください。例: `await UniTask.SwitchToMainThread()`。

## ラムダがキャプチャするとき

その場合、両ライブラリは同じクロージャを割り当てます: すべての購入が成功するとき、.NET 8.0.34と.NET 9.0.23で購入1回あたりそれぞれ152.094 B、2つのUnity 6000.0.85f2プレイヤー（Linux x64）でそれぞれ325 Bです。そのシナリオで、Monoプレイヤー（AMD EPYC 7763。[Monoの行](../../../../docs/benchmarks/head-to-head.md#penumok-purchase-enum-error-every-purchase-succeeds-3)）でのNOPEの優位はCFEの時間の0.83×まで縮み、CoreCLRのいくつかの行ではばらつきを超える差がありません。同期コードでは、`static`ラムダか[ステート渡しオーバーロード](result.md#6-コンテキストが必要なパイプライン)がクロージャをなくします。1.7.0のステート渡しオーバーロードは同期専用です。1.8.0からは`Result`の`Map`、`Bind`、`Tap`、`Ensure`、`Match`が非同期ステップでもstateを受け取ります。

## *High*でストリッピングするとき

Managed Stripping Level Highでは、CFEはUnity 6000.0.85f2 IL2CPPプレイヤー（Linux x64）にセクション409,496 Bを、NOPEは542,088 Bを加えます。Minimalでは、NOPEが加える量のほうがずっと少なくなります: 3,268,008 B対8,167,380 B（[コードサイズ](performance.md#コードサイズ)）。

## `using`を1つで済ませたいとき

NOPEのコアAPIは`NOPE.Runtime.Core.Result`、`NOPE.Runtime.Core.Maybe`、（`Unit`用の）`NOPE.Runtime.Core`の3つの名前空間にあり、Unityアダプターと生存確認ヘルパーの`WhereAlive`、`TryGetAlive`はオプトインの名前空間`NOPE.Runtime.UnityKit`にあります。ファイルごとに使う名前空間をそれぞれインポートする必要があります。CFEはAPIのほぼすべてを`CSharpFunctionalExtensions`に置いています（[名前空間](../migrating-from-csharpfunctionalextensions.md#namespaces-and-types)）。

両者の間で移行するなら、[移行ガイド](../migrating-from-csharpfunctionalextensions.md)が各ファミリーを対応づけ、パッケージの*CSharpFunctionalExtensions interop*サンプルが境界で結果を変換します。
