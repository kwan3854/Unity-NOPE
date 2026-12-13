# アナライザー

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../analyzers.md) · [한국어](../ko/analyzers.md) · **日本語** · [中文](../zh-CN/analyzers.md)</sub>

パッケージには Roslyn アナライザーが 5 つ含まれています（`Runtime/Analyzers/NOPE.Analyzers.dll`）。インストール作業は不要です。Unity は `NOPE.Runtime` を参照するアセンブリでアナライザーを実行し、Unity 2022.3、6000.0、6000.6、Unity 7 アルファで読み込まれます。`NOPE.Runtime` は自動参照されるので、`Assembly-CSharp` と、`.asmdef` が `NOPE.Runtime` を参照するすべてのアセンブリが対象です。`NOPE.Runtime` を参照しないアセンブリでは何も報告せず、DLL はプレイヤービルドにコピーされません。

| ルール | 既定 | 報告する内容 |
|---|---|---|
| `NOPE001` | Warning | 文が `Result<T, E>` を捨てていて、失敗が消えてしまう場合。結果が `Task`、`ValueTask`、`UniTask`、`Awaitable` の中にあっても、`await` の有無にかかわらず報告します。 |
| `NOPE002` | オフ | `await` を含む `try` ブロックの後に `catch (Exception)` または型のない `catch` が続く場合。待機中の処理をキャンセルすると `OperationCanceledException` が投げられ、この catch はそれを通常の失敗と同じように処理します。 |
| `NOPE003` | オフ | `Value` や `Error` を読む箇所で例外が起こりうる場合。呼び出しや `await` から得た `Result<T, E>` または `Maybe<T>` の `Value` を確認のない経路で読む場合、または状態が確実に逆である箇所で読む場合（`if (r.IsFailure)` の中の `Value`）。 |
| `NOPE004` | オフ | NOPE の演算子に渡したラムダがローカル変数、パラメーター、または `this` をキャプチャしていて、その演算子にラムダへ state を渡すオーバーロードがある場合。キャプチャする形は呼び出しのたびにクロージャーとデリゲートを割り当てます。[state を渡すオーバーロード](result.md#6-コンテキストが必要なパイプライン)を使えば、ラムダは何もキャプチャしません。 |
| `NOPE005` | オフ | `x` が `UnityEngine.Object`（`GameObject`、コンポーネント、アセット）であるときの `Maybe<T>.From(x)`、または `x` を `Maybe<T>` にする変換。破棄されたオブジェクトは C# では `null` ではないため、`Maybe` はそれを値として持ちます。[`Maybe<T>.FromAlive`](maybe.md#5-unityオブジェクトの生存確認破棄されたオブジェクト) はそれを `None` にします。エディターで存在しないコンポーネントの `GetComponent<T>()` も同じです。C# では `null` ではない代わりのオブジェクトを返すため、その `From` はプレイモードでは値を持ち、プレイヤーでは値を持ちません。 |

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

var level = await LoadLevelAsync(id);
Show(level.Value);                  // NOPE003: ロードが失敗するとここで例外になる
Show(Load(id).Value);               // NOPE003
if (level.IsFailure) Log(level.Value);      // NOPE003: ここでは失敗

if (level.IsFailure) return;
Show(level.Value);                  // 問題なし: どの経路も確認している
Show(found.HasValue ? found.Value : fallback);       // 問題なし
if (Find(id).TryGetValue(out var item)) Show(item);  // 問題なし: 読み取り自体がない

Show(Load(id).Map(x => x + bonus));                  // NOPE004: 'bonus' をキャプチャしている
Show(Load(id).Ensure(x => x <= player.Level, err));  // NOPE004: 'player' をキャプチャしている
Show(Load(id).Map(bonus, static (x, b) => x + b));   // 問題なし: state を渡している
Show(Load(id).Map(x => x + 1));                      // 問題なし: 何もキャプチャしていない

Show(Maybe<Texture2D>.From(icon));                   // NOPE005: 破棄された icon も値になる
Maybe<Transform> anchor = transform;                 // NOPE005: 変換も同じ
Show(Maybe<Texture2D>.FromAlive(icon));              // 問題なし: 破棄された icon は None
```

**意図的に報告しないもの。**

- `NOPE001`: `_ = 呼び出し`、代入、`return`、引数、最後の呼び出しが別の値を返すチェーン（`Match`、`TryGetValue` など）。`mock.Verify(s => s.Save())` のように式ツリーになるラムダ: その場では何も実行されず、式ツリーの中では `_ =` がコンパイルできません。`Assert.Throws(() => Save())` のように NUnit がテストデリゲートとして受け取るラムダ。
- `NOPE003` が追うのは、メソッドが呼び出しや `await` から得てローカル変数に置いた値と、その場で読む値（`Load(id).Value`）だけです。パラメーター、フィールド、プロパティ、配列、`foreach`、パターン、`out` 引数から来た値には触れません。呼び出し側やほかのメソッドが確認済みかもしれないからです。その値のほかの使い方はすべて確認として数えます。メソッドに渡す、`IsSuccess` を変数に読む、分解する、`Match` を呼ぶ、などです。ラムダやローカル関数がキャプチャするローカル変数、`finally` ブロックが使うローカル変数、`ref` ローカルが指すローカル変数は追いません。経路によって状態が食い違う場合（ある経路では成功、別の経路では失敗）は報告しません。`Success(...)` と `Result` に変換された値は成功、`Failure(...)`、`Result` に変換されたエラー、`Maybe<T>.None` は失敗として扱います。`Maybe<T>.From` と `Maybe` に変換された値は追いません。`null` からは空の `Maybe` ができますが、呼び出し側は `null` でないことを知っているかもしれないからです。式ツリーになるラムダは実行されないので対象外です。**テストコードは解析しません。** テストを持つクラス（NUnit の `Test`、`TestCase`、`TestCaseSource`、`Theory`、`SetUp`、`TearDown` とその `OneTime` 版、または Unity の `UnityTest`、`UnitySetUp`、`UnityTearDown` が付いたメソッドを持つクラス）、`TestFixture` か `TestFixtureSource` が付いたクラス、それらから派生したクラスやその中に入れ子になったクラスがテストコードです。そこでは `Assert.That(Load(id).Value, Is.EqualTo(level))` はテストが期待する値を書く方法であり、例外を投げる読み取りはそのテストを失敗させます。NUnit や Unity の Test Framework を参照しているだけではテストコードになりません。Unity 6 ではすべてのアセンブリが NUnit を参照し、すべての Editor アセンブリが `UnityEngine.TestRunner` を参照するからです。そのため、テスト属性のないヘルパーはテストアセンブリの中でも解析されます。アセンブリ全体でルールを無効にするには、その `.asmdef` の隣の ruleset か `.globalconfig` で設定してください。
- `NOPE004` がラムダを報告するのは、同じ演算子に state を受け取り、同じコールバックの最後のパラメーターにその state を加えたオーバーロードが NOPE にある場合だけです。`Map(x => ...)` に対する `Map(state, (x, s) => ...)` がその例です。何もキャプチャしないラムダ、すでに state を渡している呼び出し、そのようなオーバーロードのない演算子（`UniTask<Maybe<T>>` の `Map`、値を受け取らないコールバックの `Tap` など）、メソッドグループや変数に入れたデリゲートは報告しません。state にするとコードの動作が変わる箇所も報告しません。宣言の後に書き換えられるキャプチャ変数（state はコピーなので、ラムダはその変更を見なくなります）、`readonly` でない構造体のキャプチャ（同じ理由）、`base` を使うラムダ、メソッド内の `static` でないローカル関数を呼ぶラムダです。`NOPE003` と同じく、**テストコードは解析しません**。
- `NOPE005` は書かれたとおりの値の型を見ます。`object` やインターフェース型の値（`Maybe<ITarget>.From(target)`）は `UnityEngine.Object` を持っているかもしれませんが、報告しません。破棄されえない `null`、`default`、`new` で作ったオブジェクトも報告せず、できた `Maybe` がそのまま `WhereAlive()` や `TryGetAlive(...)` に渡る `From` も報告しません。この 2 つは自分で Unity に問い合わせます。`NOPE003` と同じく、**テストコードは解析しません**。テストは `From` の動作を示すために破棄されたオブジェクトの `Maybe` を作ります。
- `NOPE002`: `when` フィルターのある catch、すべての `OperationCanceledException` を受け取る句が前にある catch（フィルターのない `catch (OperationCanceledException)`、`catch (Exception e) when (e is OperationCanceledException)`、UniTask の `when (e.IsOperationCanceledException())`）、`catch (OperationCanceledException) when (token.IsCancellationRequested)` のように `CancellationToken` を見るフィルター付きの句が前にある catch（自分のキャンセルとタイムアウトを区別する一般的な書き方）、再スローする catch ブロック（`throw;`、`throw e;`、`OperationCanceledException` のスロー、`ExceptionDispatchInfo.Capture(e).Throw()`、ブロック内の `try`/`finally` の中でのスローも含む）、キャンセルを確認する catch ブロック（`OperationCanceledException`、`IsCancellationRequested`、`ThrowIfCancellationRequested`、UniTask の `IsOperationCanceledException()`）、自身の `await` を持たない `try` ブロック、または UniTask の `SuppressCancellationThrow()`（キャンセルを値として返す）だけを await する `try` ブロック、`catch (IOException)` のようなより狭い catch。

**既知の制限。**

- `NOPE001` は、タスクが値のないタスクとして使われると結果を見失います。`Task t = SaveAsync(); await t;`、メソッド `Task Run() => SaveAsync();`、`Func<Task> f = () => SaveAsync();`、`await SaveUniTask().AsUniTask();` が該当します。別の値の中も見ません。タプル、配列、`Task.WhenAll(...)`、`SuppressCancellationThrow()`、`Maybe<Result<T, E>>` が該当します。`Maybe<T>` と他のライブラリの結果型は対象外です。
- `NOPE001` は、結果を持つタスクに対する `await Task.WhenAny(a, b);` を報告します。その文が最初に完了したタスクを捨てているためです。タスクを後で読む場合は `_ = await Task.WhenAny(a, b);` と書いてください。
- `NOPE002` はすべての例外を受け取る catch だけを見ます。`catch (SystemException)` もキャンセルを握りつぶしますが、報告しません。条件は判定しません。`if (e is IOException) throw;` は再スローとして数えます。トークンを見るフィルターは信頼します。`catch (OperationCanceledException) when (token.IsCancellationRequested)` の後では、ほかのトークンのキャンセルは報告なしにすべての例外を受け取る catch に届きます。内側の `try` がキャンセルを自分で処理していても、その中の `await` は外側の `try` の `await` として数えます。
- `NOPE003` は NOPE 自身のメソッドが何を返すかを知りません。`Result<int, string>.Success(1).Map(f).Value` もほかの呼び出しと同じく報告します。ほかのメソッドの中の確認は見えず、代わりにそこで追跡をやめます。`Validate(result)` の後では、`result` の読み取りを確認なしとして報告しません。変数に入れた確認（`var ok = r.IsSuccess; if (ok) ...`）も追跡を終わらせます。失敗である `default(Result<T, E>)` は追いません。
- `NOPE004` は呼び出しがどれだけ頻繁に実行されるかを知りません。一度しか実行されないコードのキャプチャするラムダはクロージャー 1 つで済みますが、同じように報告されます。見るのは NOPE の演算子だけで、呼び出しの中に直接書いたラムダだけです。先に変数に入れたラムダは追いません。ラムダが複数の変数をキャプチャするときは、メッセージがそれらのタプルを state として提案します。
- `NOPE005` が知っているのは `Maybe<T>.From` と変換だけです。ほかのメソッドが `UnityEngine.Object` から作る `Maybe`（たとえばコンポーネントのリストの `TryFirst()`）は報告しません。`Maybe` を作る時点でオブジェクトが破棄されている可能性があるかどうかは分からないため、コンポーネント自身の `transform` も報告します。`FromAlive` は Unity に問い合わせ、エディターでは破棄された `GameObject` や `Transform` についてメインスレッドが必要です。メインスレッドの外では `From` のままにして、報告を抑制してください。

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

`NOPE003` も同じくオフで、同じ方法でオンにします。ruleset では `<Rule Id="NOPE003" Action="Warning" />`、`.globalconfig` では `dotnet_diagnostic.NOPE003.severity = warning` です。ルールが見ない方法でコードが結果の状態を知っていることもあるため、プロジェクトが選びます。 `NOPE004` も同じです。`<Rule Id="NOPE004" Action="Warning" />`、または `dotnet_diagnostic.NOPE004.severity = warning` です。クロージャーは呼び出しごとに割り当てを 1 つ生みます。これが効くのは毎フレーム実行されるコードで、ほかではほとんど効かないため、プロジェクトはそのコストが効く場所でこのルールをオンにします。たとえばゲームプレイコードの `.asmdef` の隣に置いた `.ruleset` や `.globalconfig` です。 `NOPE005` も同じくオフで、同じ方法でオンにします。`<Rule Id="NOPE005" Action="Warning" />`、または `dotnet_diagnostic.NOPE005.severity = warning` です。`Maybe` を作るときにオブジェクトが生きていることをコードが知っている場合は多く、ルールにはそれが見えないため、プロジェクトが選びます。Unity のコンソールは警告とエラーを表示し、`Info`（`suggestion`）は IDE にだけ表示されます。

```ini
is_global = true
dotnet_diagnostic.NOPE002.severity = warning
dotnet_diagnostic.NOPE003.severity = warning
dotnet_diagnostic.NOPE004.severity = warning
dotnet_diagnostic.NOPE005.severity = warning
```

- `Assets/Default.ruleset` はプロジェクトのすべてのアセンブリに適用されます。`.asmdef` の隣に置いた `.ruleset` ファイルはそのアセンブリに適用され、そこでは `Default.ruleset` の代わりになります。
- `Assets/Default.globalconfig` もすべてのアセンブリに適用され、`.asmdef` の隣の `.globalconfig` がそのアセンブリで代わりになります。ruleset は `.globalconfig` の代わりにはならないので、1 つのルールは 2 つのファイルのどちらか一方にだけ書いてください。
- `Action` は `Error`、`Warning`、`Info`、`Hidden`、`None`（オフ）のいずれかです。`.globalconfig` の値は `error`、`warning`、`suggestion`、`silent`、`none` です。
- すべてのルールのカテゴリは `NOPE` です。`dotnet_analyzer_diagnostic.category-NOPE.severity` は `NOPE001` を設定し、他のカテゴリの行はこれらのルールに届きません。
- `-warnaserror+` でコンパイルするアセンブリでは、同じ `csc.rsp` の `-warnaserror-:NOPE001` が `NOPE001` を警告のままにします。`-warnaserror+:NOPE002` はルールを名前で指定するので、`NOPE002` をエラーとしてオンにします。`-warnaserror+:NOPE003`、`-warnaserror+:NOPE004`、`-warnaserror+:NOPE005` も同様です。

**1 か所だけ抑制する。** 該当行を `#pragma warning disable NOPE001` で囲むか、メンバーに `[SuppressMessage("NOPE", "NOPE001")]` を付けます。`csc.rsp` の `-nowarn:NOPE001` はそのアセンブリでルールをオフにします。
