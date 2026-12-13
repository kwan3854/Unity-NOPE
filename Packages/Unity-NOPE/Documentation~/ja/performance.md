# パフォーマンス

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../performance.md) · [한국어](../ko/performance.md) · **日本語** · [中文](../zh-CN/performance.md)</sub>

別の出典を明記していない限り、このページの数値はすべて[ヘッドツーヘッド・ベンチマークページ](../../../../docs/benchmarks/head-to-head.md)からのものです。このページは2026-12-11のCI実行結果からスクリプトが生成しています。ページはコミット438f452のNOPEのソースとCSharpFunctionalExtensions（CFE）3.7.0を比較しています。このコミットには、ステート渡しオーバーロード（#81）を除く1.7.0のランタイム変更がすべて含まれており、ページはステート渡しオーバーロードを測定していません（その数値は[6節](result.md#6-コンテキストが必要なパイプライン)にあります）。すべての実行はGitHubホストのランナー、Linux x64で行われました:

| ランタイム | 公開された実行のCPU | ページ内の位置 |
|---|---|---|
| CoreCLR、.NET 8.0.34 | AMD EPYC 9V74 | [CoreCLR net8.0](../../../../docs/benchmarks/head-to-head.md#coreclr-net80-net-8034) |
| CoreCLR、.NET 9.0.23 | Intel Xeon 6975P-C | [CoreCLR net9.0](../../../../docs/benchmarks/head-to-head.md#coreclr-net90-net-9023) |
| Unity 6000.0.85f2 IL2CPPプレイヤー（Release、*Faster runtime*、Managed Stripping Level Minimal） | AMD EPYC 9V45 | [Unity 6 IL2CPP](../../../../docs/benchmarks/head-to-head.md#unity-6000085f2-il2cpp-release-optimizespeed-stripping-minimal-player-il2cpp-release-linux-x64) |
| Unity 6000.0.85f2 Monoプレイヤー | AMD EPYC 7763 | [Unity 6 Mono](../../../../docs/benchmarks/head-to-head.md#unity-6000085f2-mono-player-mono-linux-x64) |

数値の読み方（[詳しくはこちら](../../../../docs/benchmarks/head-to-head.md#how-to-read-the-tables)）:

- 比率はNOPEの時間をCFEの時間で割った値です。1より小さければNOPEのほうが速いことを示します。ページは、同じCPUモデルでの2回目のCI実行が再現した比率だけを公開します。
- CoreCLRでのBは1操作あたりに割り当てられたバイト数です。プレイヤーでは、ガベージコレクタを止めた状態での1操作あたりのヒープ増加量です。
- **Unity 7は保留中です（#221）。** Unity 7プレイヤー（7000.0.0a23、アルファ版）とmacOS arm64ワークステーションでの実行は、まだページにありません。このページの数値は、その文が明記しない限りUnity 7に関するものではありません。
- ここに書かれた内容は、Android、iOS、WebGLについて何も主張しません（#214）。

## 同期パイプライン

購入1回: アイテムを探し、レベル・ゴールド・インベントリを確認し、スロットを予約し、レシートを畳み込みます。`static`ラムダで、購入1回あたりの時間（NOPEが先）と、NOPEの時間をCFEの時間で割った値:

| シナリオ | Unity 6000.0.85f2 IL2CPP、Linux x64、AMD EPYC 9V45 | Unity 6000.0.85f2 Mono、Linux x64、AMD EPYC 7763 | .NET 8.0.34、Linux x64、AMD EPYC 9V74（分離実行） |
|---|---|---|---|
| enumエラー、結果が混在 | [0.35×](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2): 60.5 ns、0 B 対 173 ns、35 B | [0.40×](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-3): 104 ns、0 B 対 260 ns、35 B | [0.73×](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes): 11.2 ns 対 15.3 ns、どちらも0 B |
| enumエラー、すべての購入が最初のステップで失敗 | [0.15×](../../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-2): 16.6 ns、0 B 対 110 ns、96 B | [0.25×](../../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step-3): 70.4 ns、0 B 対 285 ns、96 B | [0.57×](../../../../docs/benchmarks/head-to-head.md#penumfail-purchase-enum-error-every-purchase-fails-at-the-first-step): 7.96 ns 対 14.0 ns、どちらも0 B |
| `IEquatable<T>`のないstructエラー、結果が混在 | [0.11×](../../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-2): 74.3 ns、0 B 対 699 ns、376 B | [0.06×](../../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes-3): 120 ns、0 B 対 1,864 ns、445 B | [0.25×](../../../../docs/benchmarks/head-to-head.md#pstructmixed-purchase-struct-error-without-iequatable-mixed-outcomes): 12.7 ns、0 B 対 51.7 ns、102.375 B |

CFEは成功したステップごとにエラーを`EqualityComparer<E>.Default`で`default(E)`と比較し、この比較子は`IEquatable<E>`を実装していないstructをボックス化します。NOPEはここで割り当てを行いません。

キャプチャするラムダでは、両ライブラリともクロージャを割り当てるため差が縮まります。最初のシナリオでは、.NET 8.0.34と.NET 9.0.23でNOPEが購入1回あたり152.094 B、CFEも同じだけ割り当て（[.NET 9.0.23の行](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-1)）、2つのUnity 6000.0.85f2プレイヤー（Linux x64）ではNOPE 325 B対CFE 360 Bです。NOPEはMonoプレイヤーでCFEの時間の0.77×（549対717 ns、AMD EPYC 7763）、.NET 8.0.34で0.92×（29.8対32.5 ns、分離実行、AMD EPYC 9V74）です。IL2CPPプレイヤーでは、NOPEの行に「wide」と「orders」の両方の印が付いているため、ページは比率を出していません: プロセスごとの中央値が217 nsを中心に±41%ばらつき、プロセスがシナリオをカタログ順に実行したときは284 ns、逆順に実行したときは165 nsでした（[IL2CPPの行](../../../../docs/benchmarks/head-to-head.md#penummixed-purchase-enum-error-mixed-outcomes-2)）。[ステート渡しオーバーロード](result.md#6-コンテキストが必要なパイプライン)はクロージャをなくします。

## 非同期パイプライン

非同期の購入1回: アイテムを読み込み（非同期）、レベルを確認し、インベントリを確認してからスロットを予約し（非同期）、レシートを畳み込みます。NOPEはUniTask上で、CFEは`Task`上で、つまりそれぞれが前提とするタスク型で動きます。差の一部はタスク型そのもののコストなので、すべての行を同じタスク型で手書きした`async`メソッドと並べて示します（[タスク型の下限](../../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors)）。

Unity 6000.0.85f2 Monoプレイヤー（Linux x64、AMD EPYC 7763）で、`static`ラムダの場合:

| シナリオ | UniTask上のNOPE | 手書きの`async UniTask` | `Task`上のCFE | 手書きの`async Task` | NOPE / CFE |
|---|---|---|---|---|---|
| すべてのステップが即座に完了 | 370 ns、0 B | 214 ns、0 B | 1,739 ns、637 B | 703 ns、269 B | [0.21×](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-3) |
| すべてのステップが中断 | 1,854 ns、0 B | 813 ns、0 B | 6,958 ns、2,565 B | 3,383 ns、1,305 B | [0.27×](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-3) |

この差の多くはUniTaskの低い下限によるものです。自分の側の手書きメソッドの上に、NOPEは156 nsと1,041 nsを、CFEは1,037 nsと3,576 nsを加えます（[内訳](../../../../docs/benchmarks/head-to-head.md#async-the-task-types-floors-2)）。キャプチャするラムダでは比率は0.37×と0.32×で、NOPEは購入1回あたり341 Bを、CFEは978 Bと2,906 Bを割り当てます。

Unity 6000.0.85f2 IL2CPPプレイヤー（Linux x64、AMD EPYC 9V45）で、すべてのステップが即座に完了し`static`ラムダの場合: UniTask上のNOPEは205 ns、0 B（手書きの`async UniTask`: 142 ns）、`Task`上のCFEは4,334 ns、718 B（手書きの`async Task`: 1,572 ns、331 B）です。ページはこの組の比率を公開していません: 再現されておらず、2回目の実行で2つのプロセスの手書きのメソッド（twin）が一致しなかったため保留されました。またページは、すべてのステップが中断するシナリオを、ある実行が説明するまでIL2CPPでは保留しています（[IL2CPPの行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-2)）。

CoreCLRですべてのステップが中断する場合、UniTask上のNOPEは.NET 8.0.34（分離実行、AMD EPYC 9V74）で`static`ラムダなら`Task`上のCFEの時間の0.90×（581対645 ns。手書きの`async UniTask`は233 ns、`async Task`は293 ns）、キャプチャするラムダなら0.91×、.NET 9.0.23（共有プロセス、Intel Xeon 6975P-C）で0.82×と0.81×です。4つとも、差の大部分はUniTaskの低い下限によるものです。`static`ラムダでNOPEは0 B、`Task`上のCFEは944.094 Bを割り当てます（[.NET 8.0.34の行](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends)、[.NET 9.0.23の行](../../../../docs/benchmarks/head-to-head.md#asuspended-async-purchase-every-step-suspends-1)）。すべてのステップが即座に完了する場合、ページは`Task`上のCFEに対するCoreCLRの比率を公開しておらず、.NET 8.0.34の生の数値では`Task`上のCFEが上回ります。`ValueTask`上のCFEに対しては、UniTask上のNOPEはキャプチャするラムダと`static`ラムダでその時間の、.NET 8.0.34（AMD EPYC 9V74）で0.83×と0.82×、.NET 9.0.23（Intel Xeon 6975P-C）で0.69×と0.63×で、4つとも分離実行で再現されています（[.NET 8.0.34の行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once)、[.NET 9.0.23の行](../../../../docs/benchmarks/head-to-head.md#acompleted-async-purchase-every-step-completes-at-once-1)）。[CSharpFunctionalExtensionsのほうが適している場合](when-cfe-is-better.md)も参照してください。

`Awaitable`バックエンドはUniTaskバックエンドよりCPUコストが大きく、その数値も同じセクションにあります。

## コードサイズ

ページのシナリオとともに、各ライブラリがUnity 6000.0.85f2 IL2CPPプレイヤー（Release、*Faster runtime*、StandaloneLinux64、ELF64）に加えるセクションのバイト数（[コードサイズ](../../../../docs/benchmarks/head-to-head.md#code-size-on-unity-6000085f2-linux-elf64-what-each-library-adds-to-an-il2cpp-player)）:

| Managed Stripping Level | NOPE（UniTaskバックエンド） | CFE |
|---|---:|---:|
| [Minimal](../../../../docs/benchmarks/head-to-head.md#managed-stripping-level-minimal)、IL2CPPでのUnityの既定値 | +3,268,008 B（コード +1,529,728 B） | +8,167,380 B（コード +2,732,416 B） |
| [High](../../../../docs/benchmarks/head-to-head.md#managed-stripping-level-high) | +542,088 B（コード +279,776 B） | +409,496 B（コード +192,496 B） |

NOPEはMinimalでは小さく、Highでは大きくなります。どちらのレベルでも、各ライブラリのプレイヤーはすべてのシナリオを正しいチェックサムで実行しました。NOPEの2つのバックエンド（`NOPE_UNITASK`と`NOPE_AWAITABLE`）を一緒にコンパイルすると、Minimalでさらに1,497,188 B増え、Highでは0 Bです。Unity 7のコードサイズは保留中です（#221）。

## パフォーマンスに関する注意

ライブラリの選択よりも数値を大きく変える設定とパターンです。いずれもNOPEのアーキテクチャ監査によるもので、監査は別のバージョンを明記しない限り、Apple M4 Max（macOS arm64）上のUnity 6000.3.30f1でNOPE 1.4.1を測定しました。

- **IL2CPPのコード生成。** *Faster (smaller) builds*（`Il2CppCodeGeneration.OptimizeSize`）では、同じ5ステップのパイプラインが*Faster runtime*の15.3 nsではなく185.2 ns、つまり12倍かかり、監査のシナリオ全体では4倍から22倍でした（IL2CPP、Release、Minimal。[P-9](../../../../docs/design/01-runtime-performance.md#p-9-il2cpp-faster-smaller-builds-costs-an-order-of-magnitude)）。ライブラリ側の変更では取り戻せません。NOPEは*Faster runtime*を前提に設計されており、上のIL2CPPの数値はすべてこの設定です。
- **コマンドラインでビルドしたUnity 7プレイヤー。** バッチモードのエディタが`-releaseCodeOptimization`なしでビルドしたUnity 7000.0.0a23 CoreCLRプレイヤーには、DebugモードでコンパイルされたC#が入ります。監査のシナリオは3倍から19倍遅く、非同期パイプラインは呼び出し1回あたり30.9 ns、0 Bではなく351.4 ns、592 Bでした（[P-13](../../../../docs/design/01-runtime-performance.md#p-13-unity-7-alpha-compiles-a-players-c-in-debug-mode-by-default)）。Unity 7プレイヤーは、測定する前にReleaseモードのエディタからビルドしてください。アルファ版1つでの結果であり、Unity 7のリリースまでに変わる可能性があります。
- **マネージドストリッピングとコードサイズ。** *Minimal*では、何も呼び出さなくてもNOPEを参照するだけでネイティブコードが53 KB増え、UniTaskオーバーロード121個を一緒にコンパイルするとさらに575 KB増えました（代わりに`Awaitable`オーバーロード121個なら446 KB）。*High*では、使われないパッケージは64バイトでした（IL2CPP、*Faster runtime*。[A-10](../../../../docs/design/02-async-architecture.md#a-10-code-size-of-async-overloads-on-il2cpp)）。
- **structのペイロードとエラーの`IEquatable<T>`。** 結果の`==`と`Equals`は、`IEquatable<T>`を実装していないstructの`T`や`E`をボックス化します。48バイトのstructペイロードを持つ`Result`を100万回比較すると、Monoプレイヤーで1回193.4 nsとガベージコレクション1,551回、IL2CPPプレイヤーで99.8 nsと623回、Unity 7000.0.0a23（アルファ版）CoreCLRプレイヤーで196.2 nsと78回で、enumエラーを持つ`Result<int, ErrorCode>`は0.4〜13.7 nsでコレクションはありませんでした（[P-7](../../../../docs/design/01-runtime-performance.md#p-7-equality-and-hashing)）。そのようなstructには`IEquatable<T>`を実装してください。NOPE自身の`Unit`は1.7.0から実装しています（#102）。
- **`Awaitable`には割り当てのない高速パスがありません。** `Awaitable<T>`には完了済みの値を作る公開ファクトリがないため、NOPEの`Awaitable`オーバーロードは普通の`async`メソッドのままで、UniTaskバックエンドのように、すべてのステップが完了済みのときにその処理を省くことができません（[A-4](../../../../docs/design/02-async-architecture.md#a-4-awaitable-cannot-have-an-allocation-free-fast-path)）。呼び出しごとのコストが重要なら、UniTaskバックエンドを使うか、境界で`awaitable.AsUniTask()`を使ってください。
- **DebugモードのCode Optimizationと開発ビルド（最適化なしのC#）。** エディタの**Code Optimization**が**Debug**のとき（エディタのステータスバー右端の虫アイコン、または*Preferences > General > Code Optimization On Startup*で切り替え）や開発プレイヤービルドでは、C#が最適化なしでコンパイルされ、`async`ステートマシンに入る完了済みUniTaskオーバーロードで呼び出し1回あたり104〜560 Bの割り当てが見込まれます（同期メソッドと高速パスのUniTaskオーバーロードは0 Bのまま）。最適化されたビルド（Releaseのコード最適化、非開発プレイヤー）ではこれらの経路はいずれも0 Bです（[割り当てベースライン](../../../../docs/testing/allocation-baseline.md)）。割り当てをプロファイルする前にReleaseへ切り替えてください。

## IL2CPPでの例外インスタンスの再利用

IL2CPPでは、同じ例外インスタンスを`ExceptionDispatchInfo`でキャプチャして再スローするたびに、ランタイムがその再スローのフレームをインスタンスに追加するため、`StackTrace`が際限なく伸びます。例外が通過するすべての`async`メソッド、UniTask、`Awaitable`、そしてNOPEの非同期演算子がそうします。#157では、1つのインスタンスを500回再スローすると、Unity 6000.0.85f2 IL2CPPプレイヤーで`StackTrace`が5,379文字から2,728,921文字に増え（生存ヒープ+7.84 MB）、例外を使い回していたテストクラスはUnity 7000.0.0a23（アルファ版）IL2CPPで21秒で8 GBに達しました。例外を1つフィールドに置いて失敗のたびにスローするのはやめてください。失敗ごとに新しく作るか、エラー値を返してください。`Result<T, E>`はそのためのものです。

## Burst

**型は使え、演算子は使えません。**

アンマネージ型の型引数（プリミティブ、enum、アンマネージstruct）と組み合わせると、`Result<T, E>`と`Maybe<T>`はアンマネージstructになり、Unity Burst（`[BurstCompile]`）でコンパイルされます:

- **Burst内で動くもの:** 構築（`Success`、`Failure`、暗黙の変換、`Maybe<T>.From`、`Maybe<T>.None`）、分岐（`IsSuccess`、`IsFailure`、`HasValue`、`HasNoValue`）、読み取り（`Value`、`Error`）、`TryGetValue`、`TryGetError`、`Deconstruct`（位置パターンを含む）、`GetValueOrDefault`。Burstのプレイヤービルドでは、失敗時の`Value`や成功時の`Error`を読むと例外を投げる代わりにアプリケーションが強制終了します（Burstが`throw`をアボートに変えるため）。ジョブの中では`TryGetValue`と`TryGetError`を優先してください。
- **Burst内で動かないもの:** NOPEのパイプライン演算子（`Map`、`Bind`、`Ensure`、`Tap`、`Match`、`Finally`、`OrElse`、`Check`、およびステート渡しオーバーロード）。これらの演算子はいずれもマネージデリゲート（`Func<>`または`Action<>`）を取るため、Burstは`BC1016`（`The managed function ... is not supported`）で拒否します。アセンブリ内に`BC1016`が1つでもあると、Burstはそのアセンブリのすべてのエントリポイントをマネージコードへフォールバックさせ、Burst AOTのプレイヤービルドも失敗します。`Equals`、`==`、`!=`（`T`と`E`が何であっても`EqualityComparer<T>.Default`を呼ぶため`BC1016`）と`ToString()`（`string`を割り当て）もBurst非対応です。比較には`TryGetValue` / `TryGetError`とペイロード自身の`==`を使ってください。

Burstジョブの中では、演算子をチェーンする代わりに`Result<T, E>`と`Maybe<T>`をデータとして扱い、手書きで分岐してください:

```csharp
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

public enum StepError { None, OutOfRange, InvalidWeight }

[BurstCompile]
public struct ComputeScoreJob : IJob
{
    public int Input;
    public NativeArray<int> Output;
    public NativeArray<StepError> Error;

    public void Execute()
    {
        Result<int, StepError> step = Validate(Input);
        if (!step.TryGetValue(out int valid))
        {
            Error[0] = step.TryGetError(out StepError error) ? error : StepError.None;
            return;
        }

        Maybe<int> bonus = valid > 10 ? Maybe<int>.From(valid * 2) : Maybe<int>.None;
        Output[0] = bonus.TryGetValue(out int b) ? b : valid;
        Error[0] = StepError.None;
    }

    private static Result<int, StepError> Validate(int value)
    {
        if (value <= 0) return Result<int, StepError>.Failure(StepError.OutOfRange);
        if (value > 1000) return Result<int, StepError>.Failure(StepError.InvalidWeight);
        return Result<int, StepError>.Success(value);
    }
}
```

`NOPE_UNITASK`が定義されている場合、`GetValueOrDefault`などのNOPEの拡張メソッドを呼ぶBurstアセンブリは`.asmdef`で`UniTask`も参照する必要があります（参照しないとC#のオーバーロード解決が`CS0012`で失敗します）。UniTaskバックエンドでNOPEを使うほかのアセンブリと同じです。

NOPEはBurst対応のパイプライン演算子を提供していません。デリゲートを使わないstructファンクター演算子（`MapF<..., TFunc>`）はBurstでコンパイルできますが、IL2CPPとMonoでキャッシュされたデリゲートより速くならず、呼び出しごとに明示的な型引数が必要で、ラムダを渡せません（[ポジショニング 4.7](../../../../docs/design/positioning.md#47-unity-semantics-and-burst)、[6.3](../../../../docs/design/positioning.md#63-rejected-with-the-measurement-that-rejected-it)）。Burst演算子への要望があれば、`NOPE.Runtime`ではなく独立した別アセンブリとして追加します。配布パッケージ`com.kwanjoong.nope`自体は`com.unity.burst`に依存せず、リポジトリのUnity CIが`Assets/Tests/Burst`（`NOPE.Tests.Burst`）で型レベルのBurstコンパイルを検証しています。
