# 非同期サポート

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../async.md) · [한국어](../ko/async.md) · **日本語** · [中文](../zh-CN/async.md)</sub>

## NOPE_UNITASK または NOPE_AWAITABLE

**`NOPE_UNITASK`**を定義すると、Map/Bindなどに`UniTask<Result<T,E>>` / `UniTask<Maybe<T>>`オーバーロードが追加されます。  
**`NOPE_AWAITABLE`**（Unity6+）を定義すると、`Awaitable<Result<T,E>>` / `Awaitable<Maybe<T>>`オーバーロードが追加されます。

スクリプトシンボルはビルドターゲットごとに保存されます（Player Settings → *Other Settings* → *Scripting Define Symbols*）。Standaloneで`NOPE_UNITASK`を定義したプロジェクトは、Androidに切り替えると非同期オーバーロードを失い、ビルドが非同期呼び出しのコンパイルエラーで止まります。リリースするすべてのビルドターゲットでシンボルを定義してください（[K-1](../../../../docs/design/03-packaging-and-assemblies.md#k-1-detect-unitask-automatically)）。ほかのビルドターゲットに定義されているシンボルがアクティブなビルドターゲットにない場合は、エディターが警告します（[定義シンボル](getting-started.md#定義シンボル)）。

## 両方を定義する場合

`NOPE_UNITASK`と`NOPE_AWAITABLE`を同時に定義することもできます。その場合、多くの非同期オーバーロードが`UniTask`用と`Awaitable`用の2つずつ存在し、`async`ラムダはそれ自体の戻り値の型を持ちません。呼び出しのほかの部分がバックエンドを決めない場合、C#はどちらも選べず、CS0121（"The call is ambiguous"）を報告します。これは`async`ラムダを次のものに渡したときに起こります:

- タスクではない通常の`Result<T, E>`または`Maybe<T>`のメソッド（`Map`、`Bind`、`Tap`、`Match`など）
- タスクではない通常のシーケンスのメソッド（非同期の述語を取る`TryFirst` / `TryLast`、非同期のセレクターを取る`Choose`）
- 静的ファクトリーメソッド: `Result.Of`、`Result.SuccessIf`、`Result.FailureIf`

タスク（`UniTask`または`Awaitable`）に対して呼び出す場合はバックエンドがすでに決まっているため、`async`ラムダは通常どおりコンパイルされます。`uniTaskResult.Map(async x => await LoadAsync(x))`は`UniTask`のオーバーロードにバインドされます。

両方を定義したときに何がどこにバインドされるかは次のとおりです（#159）。Unity 6000.0.85f2（Roslyn 4.3.1）とC# 9の.NET SDKのコンパイラーで計測し、両者のメッセージは同じです。Unity 7アルファのコンパイラー（7000.0.0a23、Roslyn 5.6.0）も、C# 9と既定のC# 14で同じ37か所を報告しました（1.7.0で`TapError`と`Check`が加わる前の計測で、加わった2か所も同じ形です）。[`Assets/Tests/BothDefines/BothDefinesCallSites.cs`](../../../../Assets/Tests/BothDefines/BothDefinesCallSites.cs)には、この表の行とレシーバーについて、コールバックを受け取るすべての非同期演算子ファミリーの呼び出しが598個あります。コンパイルされる559個はそれぞれバインド先のオーバーロードを固定し、残りの39個はCS0121です。CIがこのファイルをコンパイルし、両方を確認します:

| 引数 | 通常の`Result<T, E>`、`Maybe<T>`、シーケンス、静的ファクトリー | `UniTask<Result<T, E>>`、`UniTask<Maybe<T>>`など | `Awaitable<Result<T, E>>`、`Awaitable<Maybe<T>>`など |
|---|---|---|---|
| `async x => ...` | **CS0121** | `UniTask`のオーバーロード | `Awaitable`のオーバーロード |
| メソッドグループ`LoadAsync` | `LoadAsync`が返す側 | `UniTask`のオーバーロード ¹ | `Awaitable`のオーバーロード ¹ |
| `async`なしでタスクを返すラムダ`x => LoadAsync(x)` | ラムダが返す側 | `UniTask`のオーバーロード ¹ | `Awaitable`のオーバーロード ¹ |
| 同期ラムダ`x => x + 1` | 同期のオーバーロード | `UniTask`のオーバーロード | `Awaitable`のオーバーロード |

¹ レシーバーと同じ側を返す場合です。もう一方の側を返すコールバックは、defineが1つでも2つでもあいまいにはなりませんが、非同期オーバーロードにもバインドされません。`uniTaskResult.Map(x => LoadAwaitable(x))`は同期の`Map`にバインドされて`UniTask<Result<Awaitable<T>, E>>`を返し、`uniTaskResult.Tap(x => SaveAwaitable(x))`は`Tap(Action<T>)`にバインドされて`Awaitable`をawaitせず、`Bind`はコンパイルされません。この脚注の呼び出しは一度計測しただけで（56個は同期オーバーロードにバインドされ、84個はコンパイルされません）、呼び出しファイルには含まれないため、CIは確認しません。

コールバックが2つある場合（`Match`、`SelectMany`）は、もう一方のコールバックが同期であるか、同じく型のない`async`ラムダであれば、`async`ラムダが1つあるだけで十分です。`result.Match(async x => await LoadAsync(x), e => "")`もCS0121になります。もう一方のコールバックがすでに一方の側を示している場合（メソッドグループ、または`async`なしでタスクを返すラムダ）は、その側にバインドされてコンパイルされます。`UniTask<string> FallbackAsync(string error)`があれば、`result.Match(async x => await LoadAsync(x), FallbackAsync)`は`UniTask`にバインドされます。CS0121は両方の候補を示します。例:

```
error CS0121: The call is ambiguous between the following methods or properties: 'ResultExtensions.Map<TOriginal, TNew, E>(Result<TOriginal, E>, Func<TOriginal, UniTask<TNew>>)' and 'ResultExtensions.Map<TOriginal, TNew, E>(Result<TOriginal, E>, Func<TOriginal, Awaitable<TNew>>)'
```

あいまいになる場合は、次のいずれかの方法でコンパイラーに戻り値の型を伝えてください:

```csharp
result.Map(async x => await LoadAsync(x));             // 両方を定義するとCS0121

result.Map(x => LoadAsync(x));                         // OK: ラムダがUniTask<T>（またはAwaitable<T>）を返す
result.Map(LoadAsync);                                 // OK: メソッドグループ
result.Map((Func<int, UniTask<string>>)(async x =>     // OK: 明示的なデリゲート型
    await LoadAsync(x)));
Func<int, UniTask<string>> load = async x => await LoadAsync(x);
result.Map(load);                                      // OK: 型を指定したローカル変数（またはローカル関数）
```

どちらか一方だけを定義した場合、`async`ラムダは通常どおり動作します。NOPEが`NOPE_AWAITABLE`を自動で定義することはありません。

## 同期 ↔ 非同期ブリッジング

```csharp
// syncResult + asyncBinder
public static async UniTask<Result<TNew>> Bind<T,TNew>(
   this Result<T> result,
   Func<T, UniTask<Result<TNew>>> asyncBinder);

public static async Awaitable<Result<TNew>> Bind<T,TNew>(
   this Result<T> result,
   Func<T, Awaitable<Result<TNew>>> asyncBinder);
```

これにより、同期ステップを非同期ステップにシームレスにチェーンできます。同様に、**asyncResult + sync transform**オーバーロードもあります。

`Result`の`Map`、`Bind`、`Tap`、`Ensure`、`Match`はこれらの形でもstateを受け取るので、コンテキストが必要なステップも、`CancellationToken`を含め、クロージャなしで受け取れます: [コンテキストが必要なパイプライン](result.md#6-コンテキストが必要なパイプライン)。`Result`の`OrElse`、`TapError`、`Check`と、`Maybe`の`Map`、`Bind`、`Tap`、`Match`は、タスクを返すコールバックと一緒にstateを受け取ります。普通のレシーバーでもタスクレシーバーでも使えます。

## メインスレッド外のエラーハンドラー（NOPE_AWAITABLE）

NOPEはスレッドを代わりに切り替えません。`NOPE_AWAITABLE`では、コールバックが`Awaitable`を返す`*Safe`メソッドと`Result.Of`のエラーハンドラーは次の場所で実行されます（#196）:

| メソッド | エラーハンドラーが実行される場所 |
|---|---|
| `MapSafe`、`BindSafe` | 呼び出しを開始したスレッドの種類（メインまたはバックグラウンド）。待機中の`Awaitable<Result>`レシーバーなら、レシーバーが呼び出しを再開したスレッドの種類 |
| `TapSafe`、`Result.Of` | コールバックの`Awaitable`が完了する場所。ワーカースレッドが`AwaitableCompletionSource`を完了すると、そのワーカー |

どちらの場合も、`await`の後のコードは呼び出しを開始したスレッドの種類で実行されます。Unity APIの大部分はメインスレッドでしか呼び出せず、それ以外では`UnityException`を投げます。そのため`TapSafe`や`Result.Of`のハンドラーではUnityを使わず、`await`の後で使ってください:

```csharp
// LoadOnWorkerは、ワーカースレッドが完了しうるAwaitable<string>を返します。
var text = await Result.Of(LoadOnWorker, ex => ex.Message);   // ハンドラーはそのワーカーで実行されうる
var shown = text.TapError(error => label.text = error);        // 呼び出しをメインスレッドで開始したなら、再びメインスレッド
```

または、コールバックを`async`メソッドにしてください。するとUnityは、コールバックを呼び出したスレッドの種類でハンドラーを実行します。

```csharp
Func<Awaitable<string>> load = async () => await LoadOnWorker();
var text = await Result.Of(load, ex => { label.text = ex.Message; return ex.Message; });
```

`NOPE_UNITASK`では、すべてのハンドラーは待機したタスクが完了する場所で実行されます（[メインスレッドに戻る](when-cfe-is-better.md#メインスレッドに戻る動作に頼っているとき)）。オーバーロードごとの規則: [動作契約 A6a](../../../../docs/testing/behavior-contract.md#asynchronous-overloads)。

## キャンセル：失敗かキャンセルか

`Result.Of`、`MapSafe`、`BindSafe`、`TapSafe`は、コールバックがスローしたすべての例外を失敗に変えます。`OperationCanceledException`もその1つです。破棄されたオブジェクトのトークンがダウンロードをキャンセルすると、パイプラインは失敗を持ったまま先へ進み、エラーハンドラーがキャンセルと本当のエラーを見分けなければなりません。

この2つを分けるには、最後の引数に`CatchPolicy.PropagateCancellation`を渡します：

```csharp
UniTask<Result<Profile, GameError>> LoadAsync(int id, CancellationToken ct) =>
    Result.Of(() => DownloadAsync(id, ct), static _ => GameError.Server, CatchPolicy.PropagateCancellation);
```

- コールバックのキャンセルは呼び出しの外へ出ます。同期オーバーロードは例外を再スローし、非同期オーバーロードは`Map`や`Bind`と同じく、キャンセルされたタスクを返します。このときエラーハンドラーは呼ばれません。
- それ以外の例外は、これまでどおりエラーハンドラーを通って失敗になります。
- キャンセルとは、すべての`OperationCanceledException`です。`TaskCanceledException`のような派生型も含み、トークンは問いません。
- `CatchPolicy.IncludeCancellation`は、ポリシーのないオーバーロードの動作です。そのため、既存のコードはこれまでと同じように動きます。

4つのメソッドのすべてのオーバーロードにこの形があります。同期と非同期、UniTaskと`Awaitable`のどちらにもあります。

**`SuppressCancellationThrow()`から`Maybe`へ（UniTask）。** UniTaskの`SuppressCancellationThrow()`は、例外をスローする代わりに`(bool IsCanceled, T Result)`を返します。`ToMaybe()`はこれを`Maybe<T>`にします。タスクがキャンセルされていれば`None`、そうでなければ結果です。

```csharp
Maybe<Profile> profile = await DownloadAsync(id, ct).SuppressCancellationThrow().ToMaybe();
```

結果が`null`の場合も、`Maybe<T>.From(null)`と同じく`None`です。そのため`ToMaybe()`では、キャンセルされたタスクと`null`で完了したタスクを区別できません。その違いが重要なときは、`IsCanceled`を自分で読んでください。

## 例外：失敗ごとに1つのインスタンス

タスクが失敗すると、その`async`メソッドやNOPEの非同期演算子が例外を`ExceptionDispatchInfo`でキャプチャし、タスクをawaitするとその例外が再スローされます。IL2CPPでは、同じインスタンスをこのように再スローするたびにスタックトレースが際限なく伸びます。例外を1つフィールドに置いて失敗のたびにスローせず、失敗ごとに新しく作るか、`Result<T, E>`でエラー値を返してください。数値は[パフォーマンス](performance.md#il2cppでの例外インスタンスの再利用)にあります。
