# Maybe\<T\>の使い方

<sub>[← ガイド](README.md) · [README](../../../../README-JP.md) · [English](../maybe.md) · [한국어](../ko/maybe.md) · **日本語** · [中文](../zh-CN/maybe.md)</sub>

`Maybe<T>`はオプショナル値を表します（ボクシングなしの`Nullable<T>`のようなもので、nullチェックがありません）。

```csharp
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => 値なし
```

## 1) Maybeの作成

```csharp
// 基本的な作成
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => 値なし

// nullableタイプから
int? nullableInt = 10;
Maybe<int?> m3 = Maybe<int?>.From(nullableInt); // => HasValue=true
Assert.IsTrue(m3.HasValue);

nullableInt = null;
Maybe<int?> m4 = Maybe<int?>.From(nullableInt); // => 値なし
Assert.IsFalse(m4.HasValue);
```

## 2) 主要なMaybeメソッド

- **Map**: 値が存在する場合に変換します。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<string> m2 = m1.Map(x => $"Value is {x}");
  
  Assert.IsTrue(m2.HasValue);
  Assert.AreEqual("Value is 10", m2.Value);
  
  Maybe<int> m3 = Maybe<int>.None;
  Maybe<string> m4 = m3.Map(x => $"Value is {x}");
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Bind**: 値を別の`Maybe<T>`に変換します。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<string> m2 = m1.Bind(x => Maybe<string>.From($"Value is {x}"));
  
  Assert.IsTrue(m2.HasValue);
  Assert.AreEqual("Value is 10", m2.Value);
  
  Maybe<int> m3 = Maybe<int>.None;
  Maybe<string> m4 = m3.Bind(x => Maybe<string>.From($"Value is {x}"));
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Tap**: 値が存在する場合に副作用を実行します。
  ```csharp
  Maybe<int> m1 = 10;
  m1.Tap(x => Console.WriteLine($"Value = {x}"));
  
  Maybe<int> m2 = Maybe<int>.None;
  m2.Tap(x => Console.WriteLine($"Value = {x}")); // 出力なし
  ```

- **Match**: `Maybe<T>`を単一の結果に変換します。
  ```csharp
  Maybe<int> m1 = 10;
  string result1 = m1.Match(
      onValue: val => $"Value = {val}",
      onNone: () => "No value"
  );
  
  Assert.AreEqual("Value = 10", result1);
  
  Maybe<int> m2 = Maybe<int>.None;
  string result2 = m2.Match(
      onValue: val => $"Value = {val}",
      onNone: () => "No value"
  );
  
  Assert.AreEqual("No value", result2);
  ```

- **Where**: `HasValue`があるが条件を満たさない場合、Noneになります。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<int> m2 = m1.Where(x => x > 5);
  
  Assert.IsTrue(m2.HasValue);
  
  Maybe<int> m3 = 3;
  Maybe<int> m4 = m3.Where(x => x > 5);
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Execute**: Maybe<T>に値がある場合にアクションを実行します。
  ```csharp
    Maybe<int> m1 = 10;
    m1.Execute(val => Console.WriteLine($"This will print: {val}"));
    Assert.AreEqual(10, m1.Value);
    
    Maybe<int> m2 = Maybe<int>.None;
    m2.Execute(val => Console.WriteLine($"This will not print: {val}"));
    Assert.IsFalse(m2.HasValue);
  ```

- **Or**: Noneの場合にフォールバック値を提供します。
  ```csharp
    Maybe<int> m1 = 10;
    Maybe<int> maybeValue1 = m1.Or(0);
  
    Assert.AreEqual(10, maybeValue1.Value);
  
    Maybe<int> m2 = Maybe<int>.None;
    var maybeValue2 = m2.Or(0);
  
    Assert.AreEqual(0, maybeValue2.Value);
  ```

- **GetValueOrThrow**, **GetValueOrDefault**: 直接抽出のため。
  ```csharp
  Maybe<int> m1 = 10;
  int value1 = m1.GetValueOrThrow();
  
  Assert.AreEqual(10, value1);
  
  Maybe<int> m2 = Maybe<int>.None;
  int value2 = m2.GetValueOrDefault(0);
  
  Assert.AreEqual(0, value2);
  ```

- **OrElse**: Noneの場合、関数を通じてフォールバックのMaybe<T>を提供します。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<int> result1 = m1.OrElse(() => Maybe<int>.From(100));
  
  Assert.AreEqual(10, result1.Value);  // 元の値
  
  Maybe<int> m2 = Maybe<int>.None;
  Maybe<int> result2 = m2.OrElse(() => Maybe<int>.From(100));
  
  Assert.AreEqual(100, result2.Value);  // フォールバック値
  
  // MaybeがNoneの場合、Result<T,E>を返すこともできます
  Maybe<int> m3 = Maybe<int>.None;
  Result<int, string> result3 = m3.OrElse(() => 
      Result<int, string>.Failure("値が見つかりません"));
  
  Assert.IsTrue(result3.IsFailure);
  ```

- **ToResult**: Maybe<T>をResult<T,E>に変換し、Noneの場合のエラーを指定します。
  ```csharp
  Maybe<int> m1 = 10;
  Result<int, string> result1 = m1.ToResult("値なし");
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);
  
  Maybe<int> m2 = Maybe<int>.None;
  Result<int, string> result2 = m2.ToResult("値なし");
  
  Assert.IsTrue(result2.IsFailure);
  Assert.AreEqual("値なし", result2.Error);
  ```

## 3) コレクションヘルパー

`Maybe<T>`を返す**コレクション**ヘルパーを提供します:

- `dict.TryFind(key) -> Maybe<TValue>`
  ```csharp
  Dictionary<string, int> dict = new() { { "apple", 10 }, { "banana", 5 } };
  Maybe<int> found = dict.TryFind("banana");
  
  Assert.IsTrue(found.HasValue);
  Assert.AreEqual(5, found.Value);
  
  Maybe<int> notFound = dict.TryFind("cherry");
  
  Assert.IsFalse(notFound.HasValue);
  ```

  `TryFind`は`Dictionary<TKey, TValue>`、`IDictionary<TKey, TValue>`、`IReadOnlyDictionary<TKey, TValue>`を受け取ります。`Dictionary`はインターフェースを経由せずに直接検索します。`SortedDictionary`、`ConcurrentDictionary`、`ReadOnlyDictionary`、`SortedList`、そして両方のインターフェースを実装した独自の型は、これまでどおり`IDictionary`のオーバーロードを使います。値が`null`のキーは`None`を返します。**プロジェクトに辞書用の独自の`TryFind`拡張メソッドがある場合（CSharpFunctionalExtensionsのものを含む）、#103のCHANGELOGの項目を読んでください。** NOPEの名前空間と同じレベルでインポートした`Dictionary`用のものはあいまいな呼び出し（CS0121）になり、`IReadOnlyDictionary`用のものは、`using NOPE.Runtime.Core.Maybe;`がそれより内側のスコープにあるときだけ呼ばれなくなります。つまり、独自の拡張メソッドをファイルの先頭でインポートし、NOPEの`using`を`namespace`ブロックの中（またはファイルスコープの`namespace`の後）に置いた場合です。2つの`using`が同じレベルにあれば（両方とも`namespace`ブロックの中にある場合を含む）、独自のものが引き続き呼ばれます。CSharpFunctionalExtensionsの`TryFind`は独自の`Maybe`を返すため、NOPEのものに切り替わった呼び出しはNOPEの`Maybe<TValue>`を返し、`null`の辞書には`NullReferenceException`ではなく`ArgumentNullException`を投げます。

- `source.TryFirst()`, `source.TryLast()` → Maybe<T>
  ```csharp
  List<int> list = new() { 1, 2, 3 };
  Maybe<int> first = list.TryFirst();
  
  Assert.IsTrue(first.HasValue);
  Assert.AreEqual(1, first.Value);
  
  Maybe<int> last = list.TryLast();
  
  Assert.IsTrue(last.HasValue);
  Assert.AreEqual(3, last.Value);
  
  List<int> emptyList = new();
  Maybe<int> none = emptyList.TryFirst();
  
  Assert.IsFalse(none.HasValue);
  ```

  配列、`List<T>`、その他の`IList<T>` / `IReadOnlyList<T>`はインデックスで読み取ります。`TryFirst()`と`TryLast()`はアロケーションせず、`TryLast()`はリスト全体を走査しません。述語を渡した場合も、配列と`List<T>`はアロケーションしません。最初（または最後）の要素が`null`の場合は、空のシーケンスと同じく`None`を返します。

- `Choose(...)`で`Maybe<T>`シーケンスからNoneをフィルタリングします。
  ```csharp
  List<Maybe<int>> list = new() { Maybe<int>.From(1), Maybe<int>.None, Maybe<int>.From(3) };
  List<int> chosen = list.Choose().ToList();
  
  Assert.AreEqual(2, chosen.Count);
  Assert.AreEqual(1, chosen[0]);
  Assert.AreEqual(3, chosen[1]);
  ```

## 4) LINQ連携

`Select`, `SelectMany`, `Where`が用意されているので、以下のようなことができます:
```csharp
Maybe<int> maybeNum = 50;
var query =
    from x in maybeNum
    where x > 10
    select x * 2;
// => Maybe(100)
```

これで、この詳細な説明は`Result<T,E>`セクションと同等のレベルになりました。

## 5) Unityオブジェクトの生存確認（破棄されたオブジェクト）

Unityでは、破棄された`UnityEngine.Object`もnullではないC#のラッパー参照を持ち続けます（「偽のnull」）。1.xの後方互換性のため、`Maybe<T>.From(destroyedObject)`と`Maybe<T>`の等価比較は、破棄されたUnityオブジェクトを`None`として扱いません。

`UnityEngine.Object`（または実行時の値が`UnityEngine.Object`でありうるインターフェースや`object`）を扱うときは、オプトインの生存確認ヘルパーを使ってください:

- **`Maybe<T>.FromAlive(value)`**（`NOPE.Runtime.Core.Maybe`）— `value`が`null`か破棄された`UnityEngine.Object`なら`Maybe<T>.None`を、そうでなければ`Maybe<T>.From(value)`を返します。
- **`maybe.WhereAlive()`**（オプトインの名前空間 **`NOPE.Runtime.UnityKit`**）— 呼び出した時点で生存を確認し、`maybe`が`None`か値が破棄されていれば`Maybe<T>.None`を、そうでなければ`maybe`を返します。`await`の境界をまたぐ間に破棄されうる値のために、`UniTask<Maybe<T>>`（`NOPE_UNITASK`）と`Awaitable<Maybe<T>>`（`NOPE_AWAITABLE`）のオーバーロードもあります。
- **`maybe.TryGetAlive(out T value)`**（オプトインの名前空間 **`NOPE.Runtime.UnityKit`**）— 呼び出した時点で生存を確認し、生きていれば`true`を返して`value`を出力し、`None`か破棄されていれば`value = default`とともに`false`を返します。

`WhereAlive`と`TryGetAlive`を使うには`using NOPE.Runtime.UnityKit;`をインポートしてください。これらの拡張を`NOPE.Runtime.UnityKit`に置くことで、`NOPE.Runtime.Core.Maybe`だけをインポートしてプロジェクト独自の`WhereAlive` / `TryGetAlive`拡張を使っている既存のコードが`CS0121`や暗黙の再バインドに遭うことはなく、`NOPE.Runtime.*`の中でルートの`Unity.*`名前空間を隠すこともありません。

```csharp
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit; // WhereAliveとTryGetAliveを使うとき

// Update / LateUpdateでのガードスタイル（TryGetAliveは割り当てなし。呼び出しごとに確認）:
private Maybe<Transform> _target;

void LateUpdate()
{
    if (_target.TryGetAlive(out var target))
        transform.LookAt(target);
}

// 作成と関数型チェーン:
Maybe<ITarget> enemy = Maybe<ITarget>.FromAlive(enemyBehaviour);
Vector3 pos = _target
    .WhereAlive()
    .Map(t => t.position)
    .GetValueOrDefault(Vector3.zero);

// 非同期チェーン（NOPE_UNITASK / NOPE_AWAITABLE）:
Maybe<Transform> live = await FindTargetAsync().WhereAlive();
```

注意:
- **メインスレッド:** `UnityEngine.Object`を扱うときは（ほかの`UnityEngine.Object`へのアクセスと同じく）`FromAlive`、`WhereAlive`、`TryGetAlive`をUnityのメインスレッドで呼び出してください。Unityエディタ（6000.0と6000.3で確認）では、`GameObject`や`Transform`のようなスクリプトではない破棄済みオブジェクトに対して、Unityの`== null`チェックがメインスレッドの外で`InvalidOperationException`を投げます。非同期の`WhereAlive()`はスレッドの切り替えを**追加しません**: `await`の後のコードが再開される場所で生存を確認します。UniTaskでは、レシーバーを完了したスレッドです。`Awaitable`では、Unityがレシーバーによって決めます: `AwaitableCompletionSource`はそれを完了したスレッドで再開し、`async Awaitable`メソッドはそのメソッドを開始した種類のスレッドで再開します。つまり、メインスレッドで開始したなら、どのスレッドで終わってもメインスレッドで再開します。レシーバーがバックグラウンドスレッドで再開しうる場合は、`WhereAlive()`を呼ぶ前にメインスレッドに戻ってください。
- 生存はキャッシュせずに呼び出しのたびに確認するので、`Object.Destroy(obj)`したオブジェクトは現在のフレームの間は生きており、次のフレームで`None`になります（`Object.DestroyImmediate(obj)`はすぐに`None`になります）。
- ユーザーの`Equals(null)`のオーバーライドを呼び出さずに、`T : UnityEngine.Object`、インターフェース、`object`で動作します。
- `Maybe<T>.From`と`Maybe<T>`の等価性（`==`、`Equals`、`GetHashCode`）は変わりません。`FromAlive`か`WhereAlive`が返した`Maybe<T>`では、等価性とハッシュが生存に従います（`maybe.WhereAlive() == Maybe<T>.None`）。
- Unityの外（`!UNITY_5_3_OR_NEWER`）では、nullでない値はすべて生きているものとして扱われ、コアはエンジンに依存しません。NOPEのランタイムソースを`"noEngineReferences": true`の独自のUnity `.asmdef`に組み込む場合は、`Maybe.Alive.cs`、`MaybeAliveExtensions.cs`、`SerializableMaybe.cs`、さらにUnityアダプターの`Runtime/Core/Unity/NopeJson.cs`と`NopeWebRequest*.cs`も除外してください（または`com.unity.modules.unitywebrequest`と`com.unity.modules.jsonserialize`の`versionDefines`を削除してください）。これらのモジュールがあると、アダプターは常に`UnityEngine`を使うためです。

## 6) Inspectorのフィールド：`SerializableMaybe<T>`

Unityは`Maybe<T>`をシリアライズしません。オーバーライドやターゲットのようにInspectorで設定する省略可能なフィールドには`SerializableMaybe<T>`（**`NOPE.Runtime.UnityKit`**）を使い、コードで読むところで`ToMaybe()`を呼んでください：

```csharp
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using UnityEngine;

public sealed class Turret : MonoBehaviour
{
    [SerializeField] private SerializableMaybe<float> _rangeOverride; // トグルがオフ: 既定の射程
    [SerializeField] private SerializableMaybe<Transform> _target;    // トグルがオン、未割り当て: None
    [SerializeField] private List<SerializableMaybe<int>> _ammoPerWave;

    private float Range => _rangeOverride.ToMaybe().GetValueOrDefault(10f);

    private void Update()
    {
        if (_target.ToMaybe().TryGetValue(out var target))
            transform.LookAt(target);
    }
}
```

- Inspectorにはトグルと値が表示され、トグルがオフの間は値が無効になります。ドロワーはパッケージのEditorアセンブリにあり（UI ToolkitとIMGUIのInspector）、プレイヤーには含まれません。
- `ToMaybe()`はトグルがオフなら`None`、オンなら`Maybe<T>.FromAlive(value)`です。つまり`null`の値と、未割り当て・ミッシング・破棄済みの`UnityEngine.Object`は`None`になります。アロケーションはありません。Unityオブジェクトの場合は`FromAlive`と同じくメインスレッドで呼んでください。
- Unityはシーン、プレハブ、ScriptableObjectに、単独でも`List<T>`の中でも保存します。`T`はUnityがシリアライズする型なら何でもかまいません：`int`、`string`、列挙型、`UnityEngine.Object`の参照、`[Serializable]`な構造体とクラス。
- トグルがオフでもUnityは値を保持するので、トグルをオンに戻すと値も戻ります。Unityが値フィールドに`string`では`""`、`[Serializable]`クラスでは既定インスタンスを生成しても、トグル（`_hasValue`）が有無を決めるため`None`はシリアライズ往復後も`None`のままです。Inspectorでトグルをオンにすると`ToMaybe()`はその値を返します。
- コードでは`new SerializableMaybe<int>(5)`を使い、`new SerializableMaybe<T>(null)`は`Maybe<T>.From(null)`と同じく`None`（トグルがオフ）になります。`SerializableMaybe<int>.None`は`default`と同じです。`SerializableMaybe<T>`は値の等価性をオーバーライドしないため、比較には`ToMaybe()`を使ってください。
