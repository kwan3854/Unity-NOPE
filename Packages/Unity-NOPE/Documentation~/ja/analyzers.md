# アナライザー

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../analyzers.md) · [한국어](../ko/analyzers.md) · **日本語** · [中文](../zh-CN/analyzers.md)</sub>

パッケージには Roslyn アナライザーが 2 つ含まれています（`Runtime/Analyzers/NOPE.Analyzers.dll`）。インストール作業は不要です。Unity は `NOPE.Runtime` を参照するアセンブリでアナライザーを実行し、Unity 2022.3、6000.0、6000.6、Unity 7 アルファで読み込まれます。`NOPE.Runtime` は自動参照されるので、`Assembly-CSharp` と、`.asmdef` が `NOPE.Runtime` を参照するすべてのアセンブリが対象です。`NOPE.Runtime` を参照しないアセンブリでは何も報告せず、DLL はプレイヤービルドにコピーされません。

| ルール | 既定 | 報告する内容 |
|---|---|---|
| `NOPE001` | Warning | 文が `Result<T, E>` を捨てていて、失敗が消えてしまう場合。結果が `Task`、`ValueTask`、`UniTask`、`Awaitable` の中にあっても、`await` の有無にかかわらず報告します。 |
| `NOPE002` | オフ | `await` を含む `try` ブロックの後に `catch (Exception)`、`catch (SystemException)` または型のない `catch` が続く場合。待機中の処理をキャンセルすると `OperationCanceledException` が投げられ、この catch はそれを通常の失敗と同じように処理します。 |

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
```

**意図的に報告しないもの。**

- `NOPE001`: `_ = 呼び出し`、代入、`return`、引数、最後の呼び出しが別の値を返すチェーン（`Match`、`TryGetValue` など）。`mock.Verify(s => s.Save())` のように式ツリーになるラムダ: その場では何も実行されず、式ツリーの中では `_ =` がコンパイルできません。`Assert.Throws(() => Save())` のように NUnit がテストデリゲートとして受け取るラムダ。
- `NOPE002`: `when` フィルターのある catch。呼び出し側自身のキャンセルを受け取る句が前にある catch：フィルターのない `catch (OperationCanceledException)`、`catch (SystemException)`、`catch (Exception)`、`catch`、またはそのキャンセルに対して真になるフィルター付きの同じ句。そのようなフィルターは `e is OperationCanceledException`、UniTask の `e.IsOperationCanceledException()`、`token.IsCancellationRequested`（どのトークンでも：`source.Token`、`GetToken()`）、`e.CancellationToken == token` または `e.CancellationToken.Equals(token)`（`CancellationToken.None` や `default` との比較は除く：どのソースもそのトークンをキャンセルしません）、これらのどれかを含む `||`、2 つをつないだ `&&` で、自分のキャンセルとタイムアウトを区別する一般的な書き方です。再スローする catch ブロック（`throw;`、`throw e;`、`OperationCanceledException` のスロー、`ExceptionDispatchInfo.Capture(e).Throw()`、ブロック内の `try`/`finally` の中でのスローも含む）、キャンセルを確認する catch ブロック（`OperationCanceledException`、`IsCancellationRequested`、`ThrowIfCancellationRequested`、UniTask の `IsOperationCanceledException()`、`task.IsCanceled`、`TaskStatus.Canceled`、`UniTaskStatus.Canceled`、UniTask の `status.IsCanceled()`）。自身の `await` を持たない `try` ブロック、または await が UniTask の `SuppressCancellationThrow()`（キャンセルを値として返す）だけか、キャンセルを留める内側の `try` の中にしかない `try` ブロック。内側の `try` は、その句の 1 つがキャンセルを受け取り、その句も、それより前の句のうちキャンセルを受け取りうる句も、再スローもキャンセルの確認もしないとき、キャンセルを留めます（前にある `catch (IOException) { throw; }` は数えません）。`catch (IOException)` のようなより狭い catch。

**既知の制限。**

- `NOPE001` は、タスクが値のないタスクとして使われると結果を見失います。`Task t = SaveAsync(); await t;`、メソッド `Task Run() => SaveAsync();`、`Func<Task> f = () => SaveAsync();`、`await SaveUniTask().AsUniTask();` が該当します。別の値の中も見ません。タプル、配列、`Task.WhenAll(...)`、`SuppressCancellationThrow()`、`Maybe<Result<T, E>>` が該当します。`Maybe<T>` と他のライブラリの結果型は対象外です。
- `NOPE001` は、結果を持つタスクに対する `await Task.WhenAny(a, b);` を報告します。その文が最初に完了したタスクを捨てているためです。タスクを後で読む場合は `_ = await Task.WhenAny(a, b);` と書いてください。
- `NOPE001` は関数ポインター（`delegate*<Result<T, E>>`、unsafe コード）を通した呼び出しを見ません。アナライザーがビルドの基準にしている Roslyn 3.8 には、その呼び出しを表す operation がありません。
- `NOPE002` は条件を判定しません。`if (e is IOException) throw;` は再スローとして数えますが、キャンセルはこの `if` を通りません。見た目が同じ `return e is IOException ? 0 : throw e;` はすべてのキャンセルをそのまま渡します。両者を区別するにはキャンセルについて条件を評価する必要があり、このルールはそれをしません。
- `NOPE002` はどのトークンが呼び出し側のものかを知りません。`catch (OperationCanceledException) when (token.IsCancellationRequested)` の後では、ほかのトークンのキャンセルは報告なしにすべての例外を受け取る catch に届きます。リンクされたトークンソース（linked token source）を経由したキャンセルでは、`when (e.CancellationToken == token)` は偽になります。フィルターがどの例外のトークンを比べているかも確かめません：捕捉した例外ではない別の例外 `other` の `when (other.CancellationToken == token)` も同じように数えます。
- `NOPE002` は、読めないフィルターの後のすべての例外を受け取る catch を、呼び出し側のキャンセルに対して偽になるフィルター（`when (!token.IsCancellationRequested)`、タイムアウト用の句）の後と同じように報告します：`when (IsMine(e))`、`when (token.IsCancellationRequested == true)`、`when (Equals(e.CancellationToken, token))`、`when (e.CancellationToken.Equals((object)token))`。そのようなフィルターが呼び出し側のキャンセルを受け取るなら、その場所で報告を抑制してください。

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

- `Assets/Default.ruleset` はプロジェクトのすべてのアセンブリに適用されます。`.asmdef` の隣に置いた `.ruleset` ファイルはそのアセンブリに適用され、そこでは `Default.ruleset` の代わりになります。
- `Assets/Default.globalconfig` もすべてのアセンブリに適用され、`.asmdef` の隣の `.globalconfig` がそのアセンブリで代わりになります。ruleset は `.globalconfig` の代わりにはならないので、1 つのルールは 2 つのファイルのどちらか一方にだけ書いてください。`Assets/Default.globalconfig` は Unity 6000.0 と Unity 7 アルファで計測したもので、Unity 2022.3 では確認していません。2022.3 で CI が確認しているのは `.asmdef` の隣の `.globalconfig` です。
- `Action` は `Error`、`Warning`、`Info`、`Hidden`、`None`（オフ）のいずれかです。`.globalconfig` の値は `error`、`warning`、`suggestion`、`silent`、`none` です。
- どちらのルールもカテゴリは `NOPE` です。`dotnet_analyzer_diagnostic.category-NOPE.severity` は `NOPE001` を設定し、他のカテゴリの行はこれらのルールに届きません。
- `-warnaserror+` でコンパイルするアセンブリでは、同じ `csc.rsp` の `-warnaserror-:NOPE001` が `NOPE001` を警告のままにします。`-warnaserror+:NOPE002` はルールを名前で指定するので、`NOPE002` をエラーとしてオンにします。

**1 か所だけ抑制する。** 該当行を `#pragma warning disable NOPE001` で囲むか、メンバーに `[SuppressMessage("NOPE", "NOPE001")]` を付けます。`csc.rsp` の `-nowarn:NOPE001` はそのアセンブリでルールをオフにします。
