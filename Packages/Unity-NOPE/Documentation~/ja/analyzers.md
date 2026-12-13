# アナライザー

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../analyzers.md) · [한국어](../ko/analyzers.md) · **日本語** · [中文](../zh-CN/analyzers.md)</sub>

パッケージには Roslyn アナライザーが 5 つ含まれています（`Runtime/Analyzers/NOPE.Analyzers.dll`）。インストール作業は不要です。Unity は `NOPE.Runtime` を参照するアセンブリでアナライザーを実行し、Unity 2022.3、6000.0、6000.6、Unity 7 アルファで読み込まれます。`NOPE.Runtime` は自動参照されるので、`Assembly-CSharp` と、`.asmdef` が `NOPE.Runtime` を参照するすべてのアセンブリが対象です。`NOPE.Runtime` を参照しないアセンブリでは何も報告せず、DLL はプレイヤービルドにコピーされません。

| ルール | 既定 | 報告する内容 |
|---|---|---|
| `NOPE001` | Warning | 文が `Result<T, E>` を捨てていて、失敗が消えてしまう場合。結果が `Task`、`ValueTask`、`UniTask`、`Awaitable` の中にあっても、`await` の有無にかかわらず報告します。 |
| `NOPE002` | オフ | `await` を含む `try` ブロックの後に `catch (Exception)` または型のない `catch` が続く場合。待機中の処理をキャンセルすると `OperationCanceledException` が投げられ、この catch はそれを通常の失敗と同じように処理します。 |
| `NOPE006` | オフ | NOPE のメソッドが同期コールバックとして受け取る `async` ラムダ。`Action` として受け取ると `async void` として動きます。ラムダが終わる前にチェーンが進み、ラムダ内の例外は同期コンテキストに送られます。`Func` として受け取ると、そのタスクが戻り値の中に入り（`Map` は `Result<Task<X>, E>` を返す）、誰も await しません。合う非同期オーバーロードがないときに起こります。たとえば `NOPE_UNITASK` も `NOPE_AWAITABLE` もないプロジェクトです。 |
| `NOPE007` | オフ | `default(Result<T, E>)` または `new Result<T, E>()`。この値はエラーが `default(E)`（参照型なら `null`）の失敗で、どのコードもこの結果を選んでいません。 |
| `NOPE008` | オフ | `Success(null)`、`Failure(null)`、または `Result<T, E>` に変換される定数の `null`。ランタイムはこれらの引数を検査しないので、`Value` や `Error` を読むコードが `null` を受け取ります。 |

```csharp
Save(data);                         // NOPE001
await SaveAsync(data);              // NOPE001
store?.Save(data);                  // NOPE001
button.onClick.AddListener(() => Save(data));   // NOPE001: ハンドラーが結果を捨てている

_ = Save(data);                     // 問題なし: 破棄が明示的
return Save(data);                  // 問題なし
Log(Save(data));                    // 問題なし: 引数として渡している
Save(data).Match(ok => 1, e => 0);  // 問題なし: チェーンの最後の値は Result ではない

try { await LoadAsync(token); }
catch (Exception e) { return e.Message; }   // NOPE002: キャンセルされたロードが失敗になる

try { await LoadAsync(token); }
catch (Exception e) { throw new LoadException(e); }   // NOPE002: 呼び出し側にとっても失敗になる

try { await LoadAsync(token); }
catch (OperationCanceledException) { throw; }
catch (Exception e) { return e.Message; }   // 問題なし

try { await LoadAsync(token); }
catch (Exception e) when (!(e is OperationCanceledException)) { return e.Message; }   // 問題なし

try { await LoadAsync(token); }
catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
catch (Exception e) { return e.Message; }   // 問題なし: ここではタイムアウトを意図して失敗として扱う

// NOPE_UNITASK も NOPE_AWAITABLE もないプロジェクトで:
Save(data).Tap(async x => await UploadAsync(x));     // NOPE006: async void、チェーンは待たない
Load(id).Map(async x => await ScoreAsync(x));        // NOPE006: 誰も await しない Result<Task<int>, E>
Load(id).Tap(new Action<int>(async x => await UploadAsync(x)));   // どのビルドでも NOPE006

// NOPE_UNITASK か NOPE_AWAITABLE があれば、上の 2 行はラムダを await する NOPE の非同期オーバーロードに渡る: 問題なし
await Load(id).Match(async x => await ShowAsync(x), async e => await LogAsync(e));   // 問題なし: Match がタスクを返す

return default(Result<Level, string>);       // NOPE007: エラーが null の失敗
return new Result<Level, string>();          // NOPE007
Result<Level, string> level = default;       // 問題なし: default リテラル、読む前に代入される

return Result<Level, string>.Failure(null);  // NOPE008: Error を読むコードが null を受け取る
return null;                                 // NOPE008、Result<int, string> を返すメソッドで
return Result<int?, string>.Success(null);   // 問題なし: 型が null を意図していると示す
```

**意図的に報告しないもの。**

- `NOPE001`: `_ = 呼び出し`、代入、`return`、引数、最後の呼び出しが別の値を返すチェーン（`Match`、`TryGetValue` など）。`mock.Verify(s => s.Save())` のように式ツリーになるラムダ: その場では何も実行されず、式ツリーの中では `_ =` がコンパイルできません。`Assert.Throws(() => Save())` のように NUnit がテストデリゲートとして受け取るラムダ。
- `NOPE006`: NOPE の非同期オーバーロードが受け取ったラムダ。`NOPE_UNITASK` か `NOPE_AWAITABLE` があれば、`Tap(async x => ...)` は `Func<T, UniTask>` または `Func<T, Awaitable>` を受け取って await します。メソッドがタスクを呼び出し元に返す `Func`（`Match`、`Finally`）。コールバックではなく値であるラムダ（`Result<Func<Task>, E>.Success(async () => ...)`）。呼び出しの前に作ったデリゲート（`Action<int> a = async x => ...; result.Tap(a);`）: その型はコード自身が選んだものです。メソッドグループ、そして `NOPE.Runtime` 外のメソッドの呼び出し（`List<T>.ForEach`、自作の拡張メソッド）。
- `NOPE007`: `default` リテラル。代入する分岐の前の `Result<T, E> r = default;` や、省略可能な引数の `= default`。`null` である `default(Result<T, E>?)`。代入されないフィールド。**テストコードは解析しません**（NUnit を参照するアセンブリ）。テストは動作を固定するために、意図して既定の `Result` を作ります。
- `NOPE008`: `null` を持つと宣言された型引数: `int?`、または nullable コンテキストの `string?`。定数ではない `null`（変数、呼び出し）。`SuccessIf`、`FailureIf` などの他のファクトリ。テストコードは `NOPE007` と同じく解析しません。
- `NOPE002`: `when` フィルターのある catch、すべての `OperationCanceledException` を受け取る句が前にある catch（フィルターのない `catch (OperationCanceledException)`、`catch (Exception e) when (e is OperationCanceledException)`、UniTask の `when (e.IsOperationCanceledException())`）、`catch (OperationCanceledException) when (token.IsCancellationRequested)` のように `CancellationToken` を見るフィルター付きの句が前にある catch（自分のキャンセルとタイムアウトを区別する一般的な書き方）、再スローする catch ブロック（`throw;`、`throw e;`、`OperationCanceledException` のスロー、`ExceptionDispatchInfo.Capture(e).Throw()`、ブロック内の `try`/`finally` の中でのスローも含む）、キャンセルを確認する catch ブロック（`OperationCanceledException`、`IsCancellationRequested`、`ThrowIfCancellationRequested`、UniTask の `IsOperationCanceledException()`）、自身の `await` を持たない `try` ブロック、または UniTask の `SuppressCancellationThrow()`（キャンセルを値として返す）だけを await する `try` ブロック、`catch (IOException)` のようなより狭い catch。

**既知の制限。**

- `NOPE001` は、タスクが値のないタスクとして使われると結果を見失います。`Task t = SaveAsync(); await t;`、メソッド `Task Run() => SaveAsync();`、`Func<Task> f = () => SaveAsync();`、`await SaveUniTask().AsUniTask();` が該当します。別の値の中も見ません。タプル、配列、`Task.WhenAll(...)`、`SuppressCancellationThrow()`、`Maybe<Result<T, E>>` が該当します。`Maybe<T>` と他のライブラリの結果型は対象外です。
- `NOPE001` は、結果を持つタスクに対する `await Task.WhenAny(a, b);` を報告します。その文が最初に完了したタスクを捨てているためです。タスクを後で読む場合は `_ = await Task.WhenAny(a, b);` と書いてください。
- `NOPE006` はコンパイラーが選んだオーバーロードを読みます。そのため同じ行が、`NOPE_UNITASK` と `NOPE_AWAITABLE` のないビルドでは報告され、どちらかがあるビルドでは報告されません。プラットフォームごとに define が違うプロジェクトでは、一部のビルドでだけ報告が出ます。呼び出し箇所で作ったデリゲート（`new Action<T>(async x => ...)` やキャスト）はどのビルドでも報告されます。呼び出しの前にローカル変数やフィールドに入れたラムダは追いません。このルールが知っているタスク型は .NET（`Task`、`ValueTask`）、UniTask（`UniTask`、`UniTaskVoid`）、Unity（`Awaitable`）のものです。プロジェクト独自のタスク様の型は報告しません。
- `NOPE007` は値を作る式だけを見ます。結果の配列（`new Result<T, E>[n]`）、代入されないフィールド、`Result` が入るジェネリックメソッドの `default(T)` は報告しません。
- `NOPE008` は定数の `null` だけを見ます。`null` を持つ変数は報告しません。
- `NOPE002` はすべての例外を受け取る catch だけを見ます。`catch (SystemException)` もキャンセルを握りつぶしますが、報告しません。条件は判定しません。`if (e is IOException) throw;` は再スローとして数えます。トークンを見るフィルターは信頼します。`catch (OperationCanceledException) when (token.IsCancellationRequested)` の後では、ほかのトークンのキャンセルは報告なしにすべての例外を受け取る catch に届きます。内側の `try` がキャンセルを自分で処理していても、その中の `await` は外側の `try` の `await` として数えます。

**重大度。** `NOPE001` は警告です。Unity コンソールに表示され、それだけではコンパイルを止めません。

> **プロジェクトが警告をエラーとして扱っている場合、結果を無視している箇所で今後はコンパイルが失敗します。** `csc.rsp` に `-warnaserror+` がある場合と、`.globalconfig` がすべてのアナライザー診断を引き上げている場合（`dotnet_analyzer_diagnostic.severity = error`）が該当します。結果を処理するか、`_ =` で破棄するか、1 行でルールを `Info` に下げてください。

ruleset（`Assets/Default.ruleset`）では `<Rule Id="NOPE001" Action="Info" />` の 1 行です。

```xml
<?xml version="1.0" encoding="utf-8"?>
<RuleSet Name="NOPE" ToolsVersion="15.0">
  <Rules AnalyzerId="NOPE.Analyzers" RuleNamespace="NOPE.Analyzers">
    <Rule Id="NOPE001" Action="Info" />
  </Rules>
</RuleSet>
```

`.globalconfig`（`Assets/Default.globalconfig`）では `dotnet_diagnostic.NOPE001.severity = suggestion` の 1 行です。

```ini
is_global = true
dotnet_diagnostic.NOPE001.severity = suggestion
```

`.globalconfig` の行には Roslyn 3.11 以降のコンパイラーが必要です。そこからは、ルールを指定した行が `dotnet_analyzer_diagnostic.severity` に優先します。CI がテストするすべての Unity バージョンにそのコンパイラーが入っています。Unity 2022.3.62f2 と 6000.0.85f2 は Roslyn 4.3.1、6000.6.12f1 は 4.10.0、Unity 7 アルファは 5.6.0 です。Roslyn 3.8 と 3.9 ではすべてのアナライザーに対する行が優先し、無視した結果はエラーのままです。その場合は ruleset の行か、`csc.rsp` の `-nowarn:NOPE001` を使ってください。この 2 つと `dotnet_analyzer_diagnostic.category-NOPE.severity`、下の箇所ごとの抑制は、どのコンパイラーでも動作します。

`NOPE002` はオフです。オンにすると、`Assembly-CSharp` と NOPE を参照するすべてのアセンブリで、`await` の後の `catch (Exception)` ごとに報告するため、必要なプロジェクトだけがオンにします。ruleset では `<Rule Id="NOPE002" Action="Warning" />`、`.globalconfig` では `dotnet_diagnostic.NOPE002.severity = warning` です。`NOPE002` を名前で指定した行だけがこのルールをオンにします。`-warnaserror+`、`dotnet_analyzer_diagnostic.severity`、`dotnet_analyzer_diagnostic.category-<名前>.severity` は、どの値でもオンにしません。

`NOPE006`、`NOPE007`、`NOPE008` も同じようにオフで、それぞれそのルールを名前で指定した行がオンにします。既定の重大度は `Info` で、その行がプロジェクトの望む重大度を決めます。ルールを既定でオンにすること、既定で警告にすることはメンテナーが決める事柄なので（CONTRIBUTING.md）、どちらもプロジェクトが選びます。`.globalconfig` では:

```ini
is_global = true
dotnet_diagnostic.NOPE006.severity = warning
dotnet_diagnostic.NOPE007.severity = warning
dotnet_diagnostic.NOPE008.severity = warning
```

ruleset では `<Rule Id="NOPE006" Action="Warning" />` で、`NOPE007` と `NOPE008` も同様です。Unity の外では、同じ `dotnet_diagnostic` の行を `.editorconfig` の `[*.cs]` セクションに書いても使えます。Unity コンソールには警告とエラーが表示され、`Info`（`suggestion`）は IDE でだけ見えます。

- `Assets/Default.ruleset` はプロジェクトのすべてのアセンブリに適用されます。`.asmdef` の隣に置いた `.ruleset` ファイルはそのアセンブリに適用され、そこでは `Default.ruleset` の代わりになります。
- `Assets/Default.globalconfig` もすべてのアセンブリに適用され、`.asmdef` の隣の `.globalconfig` がそのアセンブリで代わりになります。ruleset は `.globalconfig` の代わりにはならないので、1 つのルールは 2 つのファイルのどちらか一方にだけ書いてください。
- `Action` は `Error`、`Warning`、`Info`、`Hidden`、`None`（オフ）のいずれかです。`.globalconfig` の値は `error`、`warning`、`suggestion`、`silent`、`none` です。
- すべてのルールのカテゴリは `NOPE` です。`dotnet_analyzer_diagnostic.category-NOPE.severity` は `NOPE001` を設定し、他のカテゴリの行はこれらのルールに届きません。
- `-warnaserror+` でコンパイルするアセンブリでは、同じ `csc.rsp` の `-warnaserror-:NOPE001` が `NOPE001` を警告のままにします。`-warnaserror+:NOPE002` はルールを名前で指定するので、`NOPE002` をエラーとしてオンにします。`-warnaserror+:NOPE006`（または `NOPE007`、`NOPE008`）も同じです。このオプションは通常の `-warnaserror+` の後に書いてください。コンパイラーは、通常の `-warnaserror+` より前にある `-warnaserror+:<id>` オプションを捨てます。

**1 か所だけ抑制する。** 該当行を `#pragma warning disable NOPE001` で囲むか、メンバーに `[SuppressMessage("NOPE", "NOPE001")]` を付けます。`csc.rsp` の `-nowarn:NOPE001` はそのアセンブリでルールをオフにします。
