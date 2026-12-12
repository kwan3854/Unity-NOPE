[![openupm](https://img.shields.io/npm/v/com.kwanjoong.nope?label=openupm&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.kwanjoong.nope/)
[![License](https://img.shields.io/badge/License-MIT-brightgreen.svg)](LICENSE.md)

<div align="center" style="margin: 20px 0">
  <h3>📚 ドキュメント言語</h3>
  <a href="README.md"><img src="https://img.shields.io/badge/🇺🇸_English-Available-success?style=for-the-badge" alt="English"></a>
  <a href="README-KR.md"><img src="https://img.shields.io/badge/🇰🇷_한국어-Available-success?style=for-the-badge" alt="Korean"></a>
  <a href="README-JP.md"><img src="https://img.shields.io/badge/🇯🇵_日本語-Current-blue?style=for-the-badge" alt="Japanese"></a>
  <a href="README-CN.md"><img src="https://img.shields.io/badge/🇨🇳_中文-Available-success?style=for-the-badge" alt="Chinese"></a>
</div>

# NOPE (No Overused Possibly Evil Exceptions)

![Image 1](Documentation~/NOPE.png)

**CSharpFunctionalExtensions**に触発された、Unityのための軽量な**ゼロアロケーション**関数型拡張ライブラリです。  
例外を投げることなく**成功/失敗を明示的に扱い**、nullを使わずに**オプショナル値**を扱う`Result<T,E>`と`Maybe<T>`型に焦点を当てています。

- **同期**と**非同期**の両方のワークフローを**サポート**:
    - **UniTask**連携（`Cysharp.Threading.Tasks`がインストールされ、`NOPE_UNITASK`が定義されている場合）
    - **Awaitable**連携（**Unity6+**で内蔵の`Awaitable`を使用し、`NOPE_AWAITABLE`を定義した場合）
- `Result<T,E>`と`Maybe<T>`の両方に対する**完全な同期 ↔ 非同期ブリッジング**:  
  Map/Bind/Tap/Match/Finallyなどが**「すべての組み合わせ」**（同期→非同期、非同期→同期、非同期→非同期）に対応
- **最小限のGCプレッシャー**: メモリ割り当てを抑えるために`readonly struct`として実装

> **定義シンボル**の使い方:  
> \- **プロジェクト設定**で、UniTaskベースの非同期を使いたい場合は**`NOPE_UNITASK`**を定義してください  
> \- あるいは内蔵のAwaitable連携を使いたい場合は**`NOPE_AWAITABLE`**（Unity6+）を定義してください  
> \- 同期メソッドのみを使う予定なら、両方の定義を省略できます

---

## 目次

1. [背景と特徴](#背景と特徴)
2. [パフォーマンス比較](#パフォーマンス比較)
3. [インストール方法](#インストール方法)
4. [サンプルプロジェクト](#サンプルプロジェクト)
5. [CSharpFunctionalExtensions からの移行](#csharpfunctionalextensions-からの移行)
6. [簡単な「ビフォー＆アフター」](#簡単なビフォーアフター)
7. [機能概要](#機能概要)
8. [Result\<T,E\>の使い方](#resultte-の使い方)
    - [Resultの作成](#1-resultの作成)
    - [Combine / CombineValues](#2-combine--combinevalues)
    - [SuccessIf, FailureIf, Of](#3-successif-failureif-of)
    - [Bind, Map, MapError, Tap, Ensure, Match, Finally](#4-bind-map-maperror-tap-ensure-match-finally)
    - [表示と分解](#5-表示と分解)
    - [コンテキストが必要なパイプライン](#6-コンテキストが必要なパイプライン)
9. [Maybe\<T\>の使い方](#maybet-の使い方)
    - [Maybeの作成](#1-maybeの作成)
    - [主要なMaybeメソッド](#2-主要なmaybeメソッド)
    - [コレクションヘルパー](#3-コレクションヘルパー)
    - [LINQ連携](#4-linq連携)
10. [非同期サポート](#非同期サポート)
    - [NOPE_UNITASK または NOPE_AWAITABLE](#nope_unitask-または-nope_awaitable)
    - [同期 ↔ 非同期ブリッジング](#同期--非同期ブリッジング)
11. [Unityアダプター: UnityWebRequestとJsonUtility](#unityアダプター-unitywebrequestとjsonutility)
12. [アナライザー](#アナライザー)
13. [使用例](#使用例)
14. [APIリファレンス](#apiリファレンス)
15. [ライセンス](#ライセンス)

---

## 背景と特徴

**NOPE**は、コードから**暗黙的な`null`チェック**と**隠れた例外**をなくすことを目指しています。代わりに以下を使用します:
- **明示的な成功/失敗**のための**Result\<T,E\>**
- オプショナル値のための**Maybe\<T\>**（nullポインタなしでnullableのような機能を実現）

これにより、安全な変換（`Map`、`Bind`、`Tap`）をチェーンしたり、結果を処理（`Match`、`Finally`）したりすることが、**クリーンな関数型スタイル**で可能になります。

**目標**: 複雑なコードをより**読みやすく**、安全に、そしてエラー処理を明示的にすること  
**思想**: 隠れた例外や`null`による予期せぬ問題をなくす。カスタムエラータイプの有無にかかわらず、「**失敗**」または「**存在しない**」状態を明示的に返す

---

## パフォーマンス比較
以下のパフォーマンス測定は、NOPEライブラリの機能を網羅的に使用した環境で行われました。`CSharpFunctionalExtensions`、`Optional`、`LanguageExt`、`OneOf`ライブラリとの比較を含みます。

> すべてのライブラリが同じ機能を完全にサポートしているわけではありません。一部のケースでは、ユーザー視点で同等の結果を生み出す類似の機能で比較しています。

![Image 2](Documentation~/Bench_Memory_250129.svg)
![Image 1](Documentation~/Bench_Time_250129.svg)


## インストール方法

1. **Git (UPM)経由**:  
   `Packages/manifest.json`に以下を追加:
   ```json
   {
     "dependencies": {
       "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE"
     }
   }
   ```
   タグを付けない場合は`main`の最新コミットが入ります。`main`は常に最新リリースです。Unityはインストールしたコミットを`Packages/packages-lock.json`に固定するため、新しいリリースはパッケージを更新したときにだけ入ります。

   特定のバージョンを指定する場合は、そのバージョンのタグを付けます。タグには`v`の接頭辞があります（`#1.5.0`ではなく`#v1.5.0`）。すべてのバージョンは[Releases](https://github.com/kwan3854/Unity-NOPE/releases)で確認できます:
   ```json
    {
      "dependencies": {
        "com.kwanjoong.nope": "https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.5.0"
      }
    }
   ```
2. **Unity Package Manager (Git)**:
    1) `Window → Package Manager`を開く
    2) "+" → "Add package from git URL…"をクリック
    3) `https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE`を貼り付け。特定のバージョンを使用するには`https://github.com/kwan3854/Unity-NOPE.git?path=/Packages/Unity-NOPE#v1.5.0`のようにそのバージョンのタグを追加します。

3. **OpenUPM**:  
   コマンドラインで`openupm add com.kwanjoong.nope`を実行。
4. **手動ダウンロード**:  
   リポジトリをクローンまたはダウンロードし、`Packages/`または`Assets/Plugins`に配置。

> [!NOTE] 
> **定義シンボル**:
> - **UniTask**連携を使うには`NOPE_UNITASK`
> - Unity6+の内蔵**Awaitable**連携を使うには`NOPE_AWAITABLE`
> - 同期メソッドのみを使う場合は、両方とも省略可能
> - 両方を定義することもできますが、その場合`async`ラムダに明示的な戻り値の型が必要になることがあります（[両方を定義する場合](#両方を定義する場合)を参照）

> [!NOTE]
> **ストリッピングされたプレイヤー**: NOPEはパッケージ依存を持たず、`link.xml`も`[Preserve]`も必要ありません。CI（[Code size and stripped players](https://github.com/kwan3854/Unity-NOPE/actions/workflows/code-size.yml)）は、ゲームがインストールするのと同じ形でNOPEを含むUnity 6000.0.85f2のプレイヤーをビルドし、それぞれでhead-to-headスイートの全シナリオをNOPEの同期APIとUniTask APIで実行します。MonoはManaged Stripping LevelのDisabled、Minimal、Highで、IL2CPPはMinimalとHighで実行します。同じジョブが、NOPEがIL2CPPプレイヤーに加えるコードサイズの予算も守ります。CSharpFunctionalExtensions 3.7.0が失敗するのは、デフォルトでないストリッピング（MinimalまたはHigh）のUnity 6 Monoだけで、最初の`Result`拡張メソッド呼び出しが`TypeInitializationException`を投げます。IL2CPPではどちらのレベルでも動作します。この失敗はこのジョブではなく、Unity 6000.0.85f2で別に測定したものです（[`mono-stripping-6000.0.85f2.txt`](docs/design/experiments/positioning/results/mono-stripping-6000.0.85f2.txt)）。Unity 7（7000.0.0a23、CoreCLRとIL2CPPのプレイヤー）は、NOPE 1.4.1でMinimalのみ手動でテストしました（[positioning, 4.6](docs/design/positioning.md#46-code-size-and-stripping)）。

---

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

演算子の名前の多くは CSharpFunctionalExtensions と同じですが、名前を置き換えるだけでは移行になりません。CSharpFunctionalExtensions では `default(Result<T, E>)` は成功で、`Result.Of` は例外を捕捉しません。NOPE では `default` は失敗で、`Result.Of` は例外を捕捉します。[移行ガイド](Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md)（英語）は、CSharpFunctionalExtensions 3.7.0 のすべてのメソッドファミリーが NOPE で何になるか、そしてコードがコンパイルできても動作が変わる箇所をすべて挙げています。両方のライブラリを並べて実行するテストが、その内容を検証しています。

段階的に移行する場合は、CSharpFunctionalExtensions がすでに入っているプロジェクトに、パッケージの **CSharpFunctionalExtensions interop** サンプル（Package Manager → Unity NOPE → *Samples*）をインポートしてください。Result と Maybe を双方向に変換します。NOPE 自体は CSharpFunctionalExtensions に依存しません。

## 簡単な「ビフォー＆アフター」

**想像してみてください**：いくつかの条件をチェックし、非同期でデータを取得し、データの有効性を確認して、成功結果を返すか、エラーをログに記録する関数が必要な場面。

### NOPEなし

```csharp
public async Task<string> DoStuff()
{
    // a) 条件のチェック
    if (!CheckA()) 
        throw new Exception("Condition A failed!");

    // b) データの取得
    var data = await FetchData(); // nullを返す可能性があるか？
    if (data == null)
        return null; // ?

    // c) パース＆検証
    var parsed = Parse(data);
    if (parsed <= 0)
        return "Negative value?";

    // d) 最終ステップ
    if (!await FinalStep(parsed))
        return "Final step failed!";
    
    return "All Good!";
}
```
**問題**: スローされた例外、`null`、特殊な文字列が混在しています。チェックを忘れたり、誤ってエラーパスをスキップしたりする可能性があります。

### NOPEあり

```csharp
public async UniTask<Result<string, string>> DoStuff()
{
    return await Result.SuccessIf(CheckA(), Unit.Value, "Condition A failed!")
        .Bind(_ =>  FetchData()
            .Map(data => Parse(data))
            .Ensure(x => x > 0, "Parsed <= 0?"))
        .Bind(parsed => FinalStep(parsed)
            .Map(success => success 
                ? "All Good!" 
                : "Final step failed!"));
}
```

ここでは、各ステップが`Result<T>`を返し、**Bind/Map/Ensure**を使用して**1つのチェーン**で成功/失敗を統合します。`null`やスローされた例外はありません。

---

## 機能概要

- **Result<T,E>**
    - チェーン可能なメソッド: `Map`、`Bind`、`Tap`、`TapError`、`Ensure`、`EnsureWith`、`Check`、`MapError`、`Match`、`Finally`
    - `Combine`（値なし）または`CombineValues`（新しいタプル/配列付き）で複数の結果を結合

- **Maybe<T>**
    - 「オプショナル」型、`null`不要
    - `Map`、`Bind`、`Tap`、`Match`、`Where`、`Execute`など
    - LINQ連携（`Select`、`SelectMany`、`Where`）

- **同期 ↔ 非同期ブリッジング**
    - すべてのメソッド（`Bind`、`Map`など）に対して:
        - 同期→同期、同期→非同期、非同期→同期、非同期→非同期
    - **UniTask**（`NOPE_UNITASK`の場合）または**Awaitable**（`NOPE_AWAITABLE`の場合）で動作
    - 単一のチェーンで同期ステップと非同期ステップをシームレスに混在させることができます。

- **コレクションユーティリティ**
    - `Maybe<T>`用: `TryFind`、`TryFirst`、`TryLast`、`Choose`など

---

## Result\<T,E\>の使い方

### 1) Resultの作成

```csharp
// 基本的な成功/失敗
var r1 = Result<int, string>.Success(100);
var r2 = Result<int, string>.Failure("Oops"); 

// 暗黙的な変換
Result<int, string> r3 = 10;
Assert.IsTrue(r3.IsSuccess);
Assert.AreEqual(10, r3.Value);

Result<int, string> r4 = "Error";
Assert.IsTrue(r4.IsFailure);
Assert.AreEqual("Error", r4.Error);

var a = 100;
var b = 200;
Result<int, string> r5 = b == 0 ?
    "Divide by zero"
    : 100;
Assert.IsTrue(r5.IsSuccess);
Assert.AreEqual(100, r5.Value);

// カスタムエラータイプEを使用する場合:
var r6 = Result<int, SomeErrorEnum>.Failure(SomeErrorEnum.FileNotFound);
```

### 2) Combine / CombineValues

1. **`Combine`**
    - 複数の`Result<T,E>`を単一の**「値のない」**`Result<Unit, E>`（成功/失敗のみ）に集約します。
    - **すべて**成功 → Success()を返します。**いずれか**が失敗 → 最初のエラーを返します。

   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var combined = Result.Combine(r1, r2);
    
    Assert.IsTrue(combined.IsSuccess);
    Assert.AreEqual(Unit.Value, combined.Value);
    
    var r3 = Result<int, string>.Failure("Fail");
    var combined2 = Result.Combine(r1, r3);
    Assert.IsTrue(combined2.IsFailure);
    Assert.AreEqual("Fail", combined2.Error);
   ```

2. **`CombineValues`**
    - 複数の`Result<T,E>`を単一の`Result<(T1,T2,...) , E>`または`Result<T[], E>`に集約します。
    - いずれかが失敗した場合、そのエラーを返します。それ以外の場合は、新しい結合された「値」を返します。

   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var r3 = Result<int, string>.Failure("Fail");
   
    // 2つの結果をタプルに結合
    var combinedTuple = Result.CombineValues(r1, r2);
    Assert.IsTrue(combinedTuple.IsSuccess);
    Assert.AreEqual((2, 3), combinedTuple.Value);
   
    // 3つの結果を配列に結合
    var combinedArray = Result.CombineValues(r1, r2, r3);
    Assert.IsTrue(combinedArray.IsFailure);
    Assert.AreEqual("Fail", combinedArray.Error)
   ```

### 3) SuccessIf, FailureIf, Of

- **`SuccessIf(condition, successValue, error)`**  
  → 「条件が真 → 成功、そうでなければ → 失敗」。
- **`FailureIf(condition, successValue, error)`**  
  → 「条件が真 → 失敗、そうでなければ → 成功」。
- **`Of(func, errorConverter)`**  
  → try/catchブロックをラップし、例外がなければ成功を返し、そうでなければfail(error)を返します。

```csharp
var x = 10;

var r1 = Result.SuccessIf(() => x > 5, x, "TooSmall");
Assert.IsTrue(r1.IsSuccess);

var r2 = Result.FailureIf(() => x % 2 == 0, 999, "CondFailed");
Assert.IsTrue(r2.IsFailure);
Assert.AreEqual("CondFailed", r2.Error);

var r3 = Result.Of(() => x / 0, ex => $"{ex.Message} Added info");
Assert.IsTrue(r3.IsFailure);
Assert.AreEqual("Attempted to divide by zero. Added info", r3.Error);
```

### 4) Bind, Map, MapError, Tap, Ensure, Match, Finally

- **Bind**: 成功時に`Result<TOriginal,E>` → `Result<TNew,E>`に変換し、失敗時はエラーをそのまま渡します。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Bind(x => Result<string, string>.Success($"Value is {x}"));
    
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual("Value is 10", r2.Value);
    
  var r3 = Result<int, string>.Failure("Initial failure");
  var r4 = r3.Bind(x => Result<string, string>.Success($"Value is {x}"));
    
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("Initial failure", r4.Error);
  ```
- **Map**: 成功時に**値**を変換 → `Result<U,E>`、追加のエラーなし。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Map(x => x + 1);
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(11, r2.Value);
  
  var r3 = Result<int, string>.Failure("Initial failure");
  var r4 = r3.Map(x => x + 1);
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("Initial failure", r4.Error);
  ```
> [!TIP]
> ## Bind vs Map
> ### Map
> 成功時の単純な変換（T → U）
> ```csharp
> // mapFunc:  int => string
> string mapFunc(int x) => $"Value is {x}";
> 
> var r1 = Result<int, string>.Success(10);
> var r2 = r1.Map(mapFunc);
> 
> // r2 : Result<string, string>
> // Success => "Value is 10"
> ```
> `mapFunc`自体が文字列を返すため、`Map`は内部的に`Result<string, E>.Success(mapFunc(x))`を作成します。`mapFunc`が例外や失敗を生成する必要がある場合、これは不可能です（直接throwする必要があり、これはResultパターンの外部にあります）。
> ### Bind
> 成功時に別のResult（T → Result<U,E>）
> ```csharp
> // bindFunc:  int => Result<string,string>
> Result<string,string> bindFunc(int x)
> {
>   if (x > 5)
>     return Result<string,string>.Success($"Value is {x}");
>   else
>     return Result<string,string>.Failure("x <= 5");
> }
> 
> var r3 = Result<int,string>.Success(10);
> var r4 = r3.Bind(bindFunc);
> 
> // r4 : Result<string,string>
> // Success => "Value is 10"
> ```
> `bindFunc`は「成功または失敗」を直接生成するロジックを含みます。`Bind`は「入力が成功の場合は`bindFunc`を呼び出してその結果（成功または失敗）を返す」、「入力が失敗の場合は既存の失敗を維持する」という方法で動作します。

- **MapError**: エラーのみを変更します。
  ```csharp
  var r1 = Result<int, string>.Failure("Initial error");
  var r2 = r1.MapError(e => $"Custom: {e}");
  
  Assert.IsTrue(r2.IsFailure);
  Assert.AreEqual("Custom: Initial error", r2.Error);
  
  var r3 = Result<int, string>.Success(10);
  var r4 = r3.MapError(e => $"Custom: {e}");
  
  Assert.IsTrue(r4.IsSuccess);
  Assert.AreEqual(10, r4.Value);
  ```
- **Tap**: 成功時に副作用を実行します。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = r1.Tap(x => Debug.Log($"Value = {x}"));
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(10, r2.Value);
  
  var r3 = Result<int, string>.Failure("Initial failure");
  var r4 = r3.Tap(x => Debug.Log($"Value = {x}"));
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("Initial failure", r4.Error);
  ```
- **Ensure**: 「成功だが条件を満たさない → fail(error)になる」。
  ```csharp
  var r1 = Result<int, string>.Success(15);
  var r2 = r1.Ensure(x => x > 10, "too small?");
  
  Assert.IsTrue(r2.IsSuccess);
  Assert.AreEqual(15, r2.Value);
  
  var r3 = Result<int, string>.Success(5);
  var r4 = r3.Ensure(x => x > 10, "too small?");
  
  Assert.IsTrue(r4.IsFailure);
  Assert.AreEqual("too small?", r4.Error);
  ```
- **TapError**、**Check**、**EnsureWith**、**GetValueOrDefault**（1.7.0）: `TapError`は失敗のときに副作用を実行します（`Tap`の逆）。`Check`は`Result`を返すステップを実行して元の値を保ち、そのステップが失敗したらそのエラーで失敗します。`EnsureWith`はエラーを値から作る`Ensure`で、条件を満たさないときだけ作ります（`Ensure`のオーバーロードではなく別名なので、エラー型がデリゲートでも曖昧になりません）。`GetValueOrDefault`は値を、失敗なら渡した既定値を返します。
  ```csharp
  var failed = Result<int, string>.Failure("not found");
  var logged = failed.TapError(e => Debug.LogWarning(e)); // "not found"を記録し、`failed`を返す

  var id = Result<int, string>.Success(7);
  var checkedId = id.Check(x => Save(x));               // SaveはResult<Unit, string>を返す。7を保つか、そのエラーで失敗

  var big = Result<int, string>.Success(5)
      .EnsureWith(x => x > 10, x => $"{x} is too small"); // メッセージは失敗時だけ作られる
  Assert.AreEqual("5 is too small", big.Error);

  Assert.AreEqual(0, failed.GetValueOrDefault());       // 値、または default(T) / 渡した既定値
  Assert.AreEqual(-1, failed.GetValueOrDefault(-1));
  ```
- **Match**: `Result<T,E>`を単一の結果に変換します:
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var result1 = r1.Match(
      onSuccess: val => $"Value = {val}",
      onFailure: err => $"Err = {err}"
  );
  
  Assert.AreEqual("Value = 10", result1);
  
  var r2 = Result<int, string>.Failure("Initial failure");
  var result2 = r2.Match(
      onSuccess: val => $"Value = {val}",
      onFailure: err => $"Err = {err}"
  );
  
  Assert.AreEqual("Err = Initial failure", result2);
  ```
- **Finally**: 最終関数による「チェーン終了」。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var finalString1 = r1.Finally(res =>
  {
      // 副作用を実行
      return res.IsSuccess ? "OK" : $"Fail({res.Error})";
  });
  
  Assert.AreEqual("OK", finalString1);
  
  var r2 = Result<int, string>.Failure("Initial failure");
  var finalString2 = r2.Finally(res =>
  {
      // 副作用を実行
      return res.IsSuccess ? "OK" : $"Fail({res.Error})";
  });
  
  Assert.AreEqual("Fail(Initial failure)", finalString2);
  ```
- **Or**: 現在のResultが失敗の場合、フォールバックのResult<T,E>を提供します。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var r2 = Result<int, string>.Success(20);
  var result1 = r1.Or(r2);
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);  // 元の成功値
  
  var r3 = Result<int, string>.Failure("最初のエラー");
  var r4 = Result<int, string>.Success(30);
  var result2 = r3.Or(r4);
  
  Assert.IsTrue(result2.IsSuccess);
  Assert.AreEqual(30, result2.Value);  // フォールバック値
  
  var r5 = Result<int, string>.Failure("最初のエラー");
  var r6 = Result<int, string>.Failure("2番目のエラー");
  var result3 = r5.Or(r6);
  
  Assert.IsTrue(result3.IsFailure);
  Assert.AreEqual("2番目のエラー", result3.Error);  // フォールバックエラー
  ```
- **OrElse**: 現在のResultが失敗の場合、関数を通じてフォールバックのResult<T,E>を提供します。
  ```csharp
  var r1 = Result<int, string>.Success(10);
  var result1 = r1.OrElse(() => Result<int, string>.Success(100));
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);  // 元の値
  
  var r2 = Result<int, string>.Failure("エラー");
  var result2 = r2.OrElse(() => Result<int, string>.Success(100));
  
  Assert.IsTrue(result2.IsSuccess);
  Assert.AreEqual(100, result2.Value);  // フォールバック値
  
  // フォールバック関数は必要な場合にのみ実行されます
  var r3 = Result<int, string>.Success(10);
  var executionCount = 0;
  var result3 = r3.OrElse(() => 
  {
      executionCount++;
      return Result<int, string>.Success(100);
  });
  
  Assert.AreEqual(0, executionCount);  // 実行されない
  Assert.AreEqual(10, result3.Value);
  ```

> これらのすべてのメソッドは、`NOPE_UNITASK`/`NOPE_AWAITABLE`が設定されている場合、**同期 → 非同期**または**非同期 → 非同期**のバリアントを持ちます。

### 5) 表示と分解

`ToString()`は状態と値を示すので、`Debug.Log(result)`や文字列補間で読みやすいテキストが出力され、デバッガーも同じテキストを表示します（`[DebuggerDisplay]`）。

```csharp
Debug.Log(Result<int, string>.Success(42));                // Success(42)
Debug.Log(Result<int, string>.Failure("not enough gold")); // Failure(not enough gold)
Debug.Log(default(Result<int, string>));                   // Failure(null)
Debug.Log(Maybe<int>.From(42));                            // Some(42)
Debug.Log(Maybe<int>.None);                                // None
Debug.Log(Result<Unit, string>.Success(Unit.Value));       // Success(())
```

`default(Result<T, E>)`は失敗なので、参照型のエラーでは`Failure(null)`と出力されます。数値などの`IFormattable`な値はインバリアントカルチャで出力され（どのマシンでも`Success(1.5)`）、文字列は引用符なしで出力されます。

`Deconstruct`はResultを`(isSuccess, value, error)`に、Maybeを`(hasValue, value)`に分解します。存在しない側は`default`で、例外はスローされません。ほかのAPIと同じく各型の名前空間にある拡張メソッドです。プロジェクトがこれらの型に`Deconstruct`をすでに宣言している場合、コンパイラは先に見つけたほうを呼びます。呼び出し位置から外側へ検索し、各段階ではそのブロックの`using`より先にその名前空間の型を見ます。そのため、プロジェクトのメソッドが呼び出し側と同じ名前空間に宣言されていれば、そのメソッドが呼ばれます。外側の名前空間に宣言されていても、NOPEの名前空間をファイルの先頭でインポートしていれば同じです。`namespace`ブロックの中に置いたNOPEの名前空間の`using`は、外側の名前空間やファイルレベルの`using`より先に検索されるため、その場合はNOPEのメソッドが呼ばれます。同じ段階にある2つの`using`は呼び出しをあいまいにします（CS0121）。位置パターンを使えば、デリゲートなしでResultを処理できます（C# 9、Unity 2022.3以降）:

```csharp
using NOPE.Runtime.Core.Maybe;   // Maybe<T>のDeconstruct
using NOPE.Runtime.Core.Result;  // Result<T, E>のDeconstruct

var (ok, value, error) = LoadConfig();

switch (LoadConfig())
{
    case (true, var config, _): Apply(config); break;
    case (false, _, var reason): Report(reason); break;
}

if (FindPlayer() is (true, var player)) Follow(player);
```

### 6) コンテキストが必要なパイプライン

ローカル変数や引数を読むラムダは、それをキャプチャします。するとC#は、パイプラインを組み立てるメソッドが**呼ばれるたびに**クロージャオブジェクトと新しいデリゲートを割り当てます。下のような購入パイプラインは1回の呼び出しで.NET 9では224 B、Unity 6とUnity 7のIL2CPPでは486 Bを割り当て、同じコードをCSharpFunctionalExtensionsで書いても同じだけ割り当てます。

ステート渡し（state-passing）オーバーロードは、そのコンテキストを引数として受け取ります。コールバックの前に`state`として渡すと、各コールバックが最後の引数として受け取ります。ラムダに`static`を付ければ、うっかりキャプチャしたときにコンパイラが拒否します（C# 9、Unity 2022.3以降）。

```csharp
// playerとshopをキャプチャ: 呼び出しごとにクロージャオブジェクト1つとデリゲート3つ。
Result<int, GameError> Buy(Player player, Shop shop, int id) =>
    FindItem(shop, id)
        .Ensure(item => item.RequiredLevel <= player.Level, GameError.LevelTooLow)
        .Ensure(item => item.Price <= player.Gold, GameError.InsufficientGold)
        .Bind(item => shop.Reserve(item))
        .Map(receipt => receipt.Paid);

// 同じパイプラインをstateで: キャプチャも割り当てもありません。
Result<int, GameError> Buy(Player player, Shop shop, int id) =>
    FindItem(shop, id)
        .Ensure(player, static (item, p) => item.RequiredLevel <= p.Level, GameError.LevelTooLow)
        .Ensure(player, static (item, p) => item.Price <= p.Gold, GameError.InsufficientGold)
        .Bind(shop, static (item, s) => s.Reserve(item))
        .Map(static receipt => receipt.Paid);
```

1つのステップに複数の値が必要なら、タプルを渡します: `.Ensure((player, shop), static (item, s) => item.Price <= s.player.Gold - s.shop.Tax, GameError.InsufficientGold)`。タプルはコピーされるだけで割り当てられず、構造体のステートはどれも同じです。ただし呼び出しごとに、さらにコールバックへもコピーされるので、大きな構造体ならクラスか、参照をいくつか持つ小さなタプルを渡してください。メソッドグループは`static`ラムダで包んでください: `.Map(ctx, Add)`ではなく`.Map(ctx, static (x, c) => Add(x, c))`です。C# 11より前（UnityはC# 9でコンパイルします）では、メソッドグループは呼び出しごとに新しいデリゲートを作り、.NET 9で64 Bです。

| 型 | stateを受け取るメソッド |
|---|---|
| `Result<T, E>` | `Map`, `Bind`, `Tap`, `Ensure(state, predicate, error)`, `Match`, `MapError`, `OrElse`, `Finally`, `TapError`, `Check`, `EnsureWith` |
| `Maybe<T>` | `Map`, `Bind`, `Tap`, `Where`, `Match(state, onValue, onNone)`, `ToResultWith(state, errorFactory)` |

どのメソッドも、stateをキャプチャしたstateなしのメソッドと同じように動作します。コールバックは同じ経路で同じ回数だけ実行され、例外はそのまま伝わります。`ToResultWith`がファクトリを実行するのは`None`のときだけです。

ポジショニング・ハーネス（`docs/design/experiments/positioning`、70 %が成功する購入パイプライン）で測定した、1回の呼び出しあたりの時間の中央値と割り当てバイト数:

| ランタイム | キャプチャするラムダ | `static`ラムダ、クラスのstate | `static`ラムダ、タプルのstate |
|---|---:|---:|---:|
| .NET 9 | 26.5 ns, 224 B | 10.6 ns, 0 B | 10.5 ns, 0 B |

注意:

- **今は同期のみです。** これらのオーバーロードは`Result<T, E>`と`Maybe<T>`にあり、`UniTask<…>`や`Awaitable<…>`のレシーバーにはなく、同期コールバックを受け取ります。タスクを返すコールバックは、`async`の有無にかかわらず、ステートと一緒にはコンパイルできません: `Map(state, static (x, s) => LoadAsync(x, s))`や`Tap(state, async (x, s) => await SaveAsync(x, s))`はエラーCS0619「Reserved for #105」になります（両方のバックエンドを定義すると、`async`ラムダはCS0121）。これらの形は#105の非同期ステート渡しオーバーロードのために予約されており、後から追加されても、今コンパイルできる呼び出しが黙って別のメソッドに結び付くことはありません。ただしその時、今コンパイルできるいくつかの呼び出しは、ステートなしの形がすでにそうであるようにCS0121になります: `Ensure`、`OrElse`、`Where`にステートと一緒に渡す型のない`null`、`default`、例外を投げるだけのラムダです（`Bind`と`Check`は型引数を明示した場合のみ）。型付きのデリゲートを渡してください。`Tap`や`TapError`に渡す、例外を投げるだけのラムダもCS0619です: アクションを型付きで宣言してください（`Action<T, TState>`）。予約されていない形が1つあります: 結果のないタスクを返すコールバックを受け取る`Finally(state, …)`は、ステートなしの`Finally`と同じく、そのタスクを返します。非同期コードでは、キャプチャするラムダで非同期オーバーロードを使い続けるか、先に`await`してから同期で続けてください。タスクのレシーバーのステート渡しオーバーロードは#212で、非同期コールバックを受け取るステート渡しオーバーロードは#105で計画されています。
- **IL2CPPのコードサイズ。** 参照型のstateは、メソッドごとにコンパイル済みの本体を1つ共有します。値型のstateは、タプルも含めて、使うメソッドごとに専用のコピーを持つことがあります。上の購入パイプラインでは、クラス版のあるビルドにタプル版を加えても、増えたのは312 Bでした（Unity 6000.0.85f2、IL2CPP、Minimal）。
- stateはコールバックより前、最初の引数です（R3の`Select(state, …)`と同じ順序）。`TState`は最後の型パラメーターなので、型引数を明示しても、stateなしのメソッドの順序がそのまま保たれます。

---

## Maybe\<T\>の使い方

`Maybe<T>`はオプショナル値を表します（ボクシングなしの`Nullable<T>`のようなもので、nullチェックがありません）。

```csharp
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => 値なし
```

### 1) Maybeの作成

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

### 2) 主要なMaybeメソッド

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

### 3) コレクションヘルパー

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

- `Choose(...)`で`Maybe<T>`シーケンスからNoneをフィルタリングします。
  ```csharp
  List<Maybe<int>> list = new() { Maybe<int>.From(1), Maybe<int>.None, Maybe<int>.From(3) };
  List<int> chosen = list.Choose().ToList();
  
  Assert.AreEqual(2, chosen.Count);
  Assert.AreEqual(1, chosen[0]);
  Assert.AreEqual(3, chosen[1]);
  ```

### 4) LINQ連携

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

---

## 非同期サポート

### NOPE_UNITASK または NOPE_AWAITABLE

**`NOPE_UNITASK`**を定義すると、Map/Bindなどに`UniTask<Result<T,E>>` / `UniTask<Maybe<T>>`オーバーロードが追加されます。  
**`NOPE_AWAITABLE`**（Unity6+）を定義すると、`Awaitable<Result<T,E>>` / `Awaitable<Maybe<T>>`オーバーロードが追加されます。

### 両方を定義する場合

`NOPE_UNITASK`と`NOPE_AWAITABLE`を同時に定義することもできます。その場合、多くの非同期オーバーロードが`UniTask`用と`Awaitable`用の2つずつ存在し、`async`ラムダはそれ自体の戻り値の型を持ちません。呼び出しのほかの部分がバックエンドを決めない場合、C#はどちらも選べず、CS0121（"The call is ambiguous"）を報告します。これは`async`ラムダを次のものに渡したときに起こります:

- タスクではない通常の`Result<T, E>`または`Maybe<T>`のメソッド（`Map`、`Bind`、`Tap`、`Match`など）
- タスクではない通常のシーケンスのメソッド（非同期の述語を取る`TryFirst` / `TryLast`、非同期のセレクターを取る`Choose`）
- 静的ファクトリーメソッド: `Result.Of`、`Result.SuccessIf`、`Result.FailureIf`

タスク（`UniTask`または`Awaitable`）に対して呼び出す場合はバックエンドがすでに決まっているため、`async`ラムダは通常どおりコンパイルされます。`uniTaskResult.Map(async x => await LoadAsync(x))`は`UniTask`のオーバーロードにバインドされます。

両方を定義したときに何がどこにバインドされるかは次のとおりです（#159）。Unity 6000.0.85f2（Roslyn 4.3.1）とC# 9の.NET SDKのコンパイラーで計測し、両者のメッセージは同じです。Unity 7アルファのコンパイラー（7000.0.0a23、Roslyn 5.6.0）も、C# 9と既定のC# 14で同じ37か所を報告しました（1.7.0で`TapError`と`Check`が加わる前の計測で、加わった2か所も同じ形です）。[`Assets/Tests/BothDefines/BothDefinesCallSites.cs`](Assets/Tests/BothDefines/BothDefinesCallSites.cs)には、この表の行とレシーバーについて、コールバックを受け取るすべての非同期演算子ファミリーの呼び出しが598個あります。コンパイルされる559個はそれぞれバインド先のオーバーロードを固定し、残りの39個はCS0121です。CIがこのファイルをコンパイルし、両方を確認します:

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

### 同期 ↔ 非同期ブリッジング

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

---

## Unityアダプター: UnityWebRequestとJsonUtility

`NOPE.Runtime.UnityKit`は、`UnityWebRequest`と`JsonUtility`の失敗を、ひとつのエラー型`NopeError`（`Kind`、`Message`、`ResponseCode`）を持つ`Result`として返します。そのため、ダウンロードとパースを普通の`Bind`ひとつでつなげられます:

```csharp
using NOPE.Runtime.UnityKit;

Result<SaveData, NopeError> save = await NopeWebRequest.GetTextUniTask(url, ct)   // or GetTextAwaitable
    .Bind(json => NopeJson.FromJson<SaveData>(json));

if (save.IsFailure && save.Error.Kind == NopeErrorKind.ProtocolError && save.Error.ResponseCode == 404)
    { /* not found */ }
```

| API | 成功 | 失敗（`NopeErrorKind`） |
|---|---|---|
| `NopeWebRequest.GetTextUniTask` / `GetBytesUniTask`（`…Awaitable`） | 本文（本文がなければ`""`または空の配列。`null`にはなりません） | `ConnectionError`、`ProtocolError`（`ResponseCode`付き） |
| `NopeWebRequest.SendUniTask(request)`（`SendAwaitable`） | ハンドラーを読める同じリクエスト | `ConnectionError`、`ProtocolError`、`DataProcessingError` |
| `request.ToResult()`（`yield return request.SendWebRequest()`の後） | 同じリクエスト | 同上 |
| `NopeJson.FromJson<T>(json)`、`NopeJson.FromJsonOverwrite(json, obj)` | オブジェクト | `EmptyJson`（`null`、`""`または空白）、`InvalidJson`（`JsonUtility`のメッセージ付き） |

**ヘッダー、POST、タイムアウト、サーバーのエラー本文が必要なら`Send*`を使います。** `GetText*` / `GetBytes*`はリクエストをdisposeするので、`ProtocolError`の後ではレスポンスの本文とヘッダーは残っていません。`Send*`ではリクエストは呼び出し側のもので、失敗の後も読めます:

```csharp
using (var request = UnityWebRequest.Post(url, json, "application/json"))
{
    request.SetRequestHeader("Authorization", "Bearer " + token);
    request.timeout = 10; // seconds; a timeout is a ConnectionError

    var sent = await NopeWebRequest.SendUniTask(request, ct);   // or SendAwaitable
    if (sent.IsFailure && sent.Error.Kind == NopeErrorKind.ProtocolError)
    {
        string errorBody = request.downloadHandler.text;           // e.g. the server's JSON error
        string retryAfter = request.GetResponseHeader("Retry-After");
    }

    Result<Reply, NopeError> reply = sent.Bind(r => NopeJson.FromJson<Reply>(r.downloadHandler.text));
}
```

- **所有権。** `GetText*` / `GetBytes*`はリクエストを作成し、必ずdisposeします。`Send*`と`ToResult`は決してdisposeしません: リクエストは呼び出し側のものです（`using`）。`Send*`の完了を待っている間にdisposeせず、代わりにキャンセルしてください。
- **キャンセルは失敗ではありません。** キャンセルされたトークンはリクエストをabortし、`OperationCanceledException`を投げます。`NopeError`になることはありません。別スレッドでキャンセルされたトークン（`CancelAfter`）はメインスレッドでabortします。例外はキャンセルした瞬間ではなく、Unityがabortしたリクエストを完了した時点で届きます。
- **バグは例外のまま**: `null`のurl・リクエスト・オブジェクト、二度送ったリクエスト、完了前の`ToResult`。
- **Unity自身の例外はそのまま通ります。** `UnityWebRequest.Get`はパースできないURL（`"http://"`、`"http://[bad"`）に`UriFormatException`を投げ、ループバックアドレスではないホストへ平文の`http://`を送ると、*Player Settings › Allow downloads over HTTP*が許可しない限り`InvalidOperationException`（"Insecure connection not allowed"）を投げます。その他の不正なURL（`""`、`"not a url"`）は`ConnectionError`として返ります。リモート設定から来るURLはデータです: 呼び出す前に`Uri.TryCreate`で確認してください。
- **`Success`はUnityが報告したとおりです。** `DataProcessingError`は、デコードするハンドラー（AssetBundle、テクスチャ、オーディオ）がデコードできないデータを受け取ったときに出ます。`GetText*` / `GetBytes*`はバッファーを使うので、これを返しません。`ReceiveData`が`false`を返す`DownloadHandlerScript`は、Unity 2022.3と6000.0では`Success`で終わる（6000.6以降は`DataProcessingError`）ため、そのようなハンドラーは失敗の状態を自分で保持する必要があります。`ConnectionError`はリダイレクトの上限超過（"Redirect limit exceeded"。最後の3xxコードが`ResponseCode`に入ります）も含みます。
- **JSON。** 空白だけのテキストは`""`と同じく`EmptyJson`です。先頭のバイトオーダーマーク（U+FEFF）ひとつは無視されます: 本文がUTF-8 BOMで始まると`downloadHandler.text`にそのまま残り、`JsonUtility`はそれを拒否するからです。`JsonUtility`が生成できない型（`MonoBehaviour`や`ScriptableObject`などの`UnityEngine.Object`、抽象クラス、インターフェース）は、どのテキストでも`InvalidJson`です: その呼び出しを一度テストすれば分かるバグなので、そのテストなしにすべての`InvalidJson`を壊れたファイルとして扱わないでください。`JsonUtility`が値を埋めない型（`int`、`List<T>`、`Dictionary<,>`）は空または既定値での成功になり、型の合わないメンバーは報告されません（`int`フィールドに文字列が来ると0）: 内容は`Ensure`や`Bind`で検証してください。
- **名前空間。** ここにあるすべて（型と`ToResult`拡張メソッド）はオプトインの名前空間`NOPE.Runtime.UnityKit`にあります。`NOPE.Runtime.Core.Result`と`NOPE.Runtime.Core.Maybe`には新しい拡張メソッドは追加されません。自作の`ToResult(this UnityWebRequest)`は引き続き動作します: `NOPE.Runtime.UnityKit`をimportしないファイルは影響を受けず、呼び出し側自身の名前空間にあるヘルパーはimportしても優先されます。`NOPE.Runtime.UnityKit`とそのようなヘルパーのある別の名前空間を両方importしたファイルはCS0121になります。呼び出しを修飾するか、importをひとつ外してください。最後のセグメントが`Unity`ではなく`UnityKit`なので、名前空間が`NOPE.Runtime`配下にあるコードでも`Unity.Collections`や`Unity.Mathematics`はそのまま解決されます。
- **コンパイルされる場所。** アダプターは`NOPE.Runtime`アセンブリに含まれます（新しいアセンブリ参照は不要です）。`NopeError`と同期アダプターにdefineは不要で、リクエストメソッドは`NOPE_UNITASK`（`…UniTask`）と`NOPE_AWAITABLE`（`…Awaitable`）向けにあります。組み込みモジュール`com.unity.modules.unitywebrequest`や`com.unity.modules.jsonserialize`を無効にしたプロジェクトも、そのアダプターなしでコンパイルされます。
- **使わないときのコスト。** これらのモジュールがあるすべてのプロジェクトにコンパイルされるため、アダプターを呼ばないIL2CPPビルドにも含まれます: *Minimal*のマネージドコードストリッピング（UnityのIL2CPP既定値）で約+50 KB、`NOPE_AWAITABLE`では最大で約+150 KBのコードです（計測した2つのプロジェクトで+83 KBと+150 KB。macOS arm64、Unity 6000.0）。*High*ストリッピングではコードは残りません: アダプターの有無にかかわらず`GameAssembly`のサイズはバイト単位で同じです。未計測: UniTask版、およびiOS、Android、WebGLで*Strip Engine Code*が取り除くネイティブのエンジンモジュール（`UnityWebRequest`、`JSONSerialize`）。これらのプラットフォームのビルドサポートがインストールされていなかったためです。モジュールが有効な間、`NOPE.Runtime`はそれらを参照します。
- **使うときのコスト。** 成功パスでアダプター自身の割り当てはありません: `ToResult`と`NopeError`は何も割り当てず、リクエストはUnityがそのリクエストに割り当てる分だけを割り当てます。

設計と全体の動作: [docs/design/09-unity-adapters.md](docs/design/09-unity-adapters.md)、[動作契約 13節](docs/testing/behavior-contract.md#13-unity-adapters-added-in-147)。

---

## アナライザー

パッケージには Roslyn アナライザーが 2 つ含まれています（`Runtime/Analyzers/NOPE.Analyzers.dll`）。インストール作業は不要です。Unity は `NOPE.Runtime` を参照するアセンブリでアナライザーを実行し、Unity 2022.3、6000.0、6000.6、Unity 7 アルファで読み込まれます。`NOPE.Runtime` は自動参照されるので、`Assembly-CSharp` と、`.asmdef` が `NOPE.Runtime` を参照するすべてのアセンブリが対象です。`NOPE.Runtime` を参照しないアセンブリでは何も報告せず、DLL はプレイヤービルドにコピーされません。

| ルール | 既定 | 報告する内容 |
|---|---|---|
| `NOPE001` | Warning | 文が `Result<T, E>` を捨てていて、失敗が消えてしまう場合。結果が `Task`、`ValueTask`、`UniTask`、`Awaitable` の中にあっても、`await` の有無にかかわらず報告します。 |
| `NOPE002` | オフ | `await` を含む `try` ブロックの後に `catch (Exception)` または型のない `catch` が続く場合。待機中の処理をキャンセルすると `OperationCanceledException` が投げられ、この catch はそれを通常の失敗と同じように処理します。 |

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
- `NOPE002`: `when` フィルターのある catch、すべての `OperationCanceledException` を受け取る句が前にある catch（フィルターのない `catch (OperationCanceledException)`、`catch (Exception e) when (e is OperationCanceledException)`、UniTask の `when (e.IsOperationCanceledException())`）、`catch (OperationCanceledException) when (token.IsCancellationRequested)` のように `CancellationToken` を見るフィルター付きの句が前にある catch（自分のキャンセルとタイムアウトを区別する一般的な書き方）、再スローする catch ブロック（`throw;`、`throw e;`、`OperationCanceledException` のスロー、`ExceptionDispatchInfo.Capture(e).Throw()`、ブロック内の `try`/`finally` の中でのスローも含む）、キャンセルを確認する catch ブロック（`OperationCanceledException`、`IsCancellationRequested`、`ThrowIfCancellationRequested`、UniTask の `IsOperationCanceledException()`）、自身の `await` を持たない `try` ブロック、または UniTask の `SuppressCancellationThrow()`（キャンセルを値として返す）だけを await する `try` ブロック、`catch (IOException)` のようなより狭い catch。

**既知の制限。**

- `NOPE001` は、タスクが値のないタスクとして使われると結果を見失います。`Task t = SaveAsync(); await t;`、メソッド `Task Run() => SaveAsync();`、`Func<Task> f = () => SaveAsync();`、`await SaveUniTask().AsUniTask();` が該当します。別の値の中も見ません。タプル、配列、`Task.WhenAll(...)`、`SuppressCancellationThrow()`、`Maybe<Result<T, E>>` が該当します。`Maybe<T>` と他のライブラリの結果型は対象外です。
- `NOPE001` は、結果を持つタスクに対する `await Task.WhenAny(a, b);` を報告します。その文が最初に完了したタスクを捨てているためです。タスクを後で読む場合は `_ = await Task.WhenAny(a, b);` と書いてください。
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

- `Assets/Default.ruleset` はプロジェクトのすべてのアセンブリに適用されます。`.asmdef` の隣に置いた `.ruleset` ファイルはそのアセンブリに適用され、そこでは `Default.ruleset` の代わりになります。
- `Assets/Default.globalconfig` もすべてのアセンブリに適用され、`.asmdef` の隣の `.globalconfig` がそのアセンブリで代わりになります。ruleset は `.globalconfig` の代わりにはならないので、1 つのルールは 2 つのファイルのどちらか一方にだけ書いてください。
- `Action` は `Error`、`Warning`、`Info`、`Hidden`、`None`（オフ）のいずれかです。`.globalconfig` の値は `error`、`warning`、`suggestion`、`silent`、`none` です。
- どちらのルールもカテゴリは `NOPE` です。`dotnet_analyzer_diagnostic.category-NOPE.severity` は `NOPE001` を設定し、他のカテゴリの行はこれらのルールに届きません。
- `-warnaserror+` でコンパイルするアセンブリでは、同じ `csc.rsp` の `-warnaserror-:NOPE001` が `NOPE001` を警告のままにします。`-warnaserror+:NOPE002` はルールを名前で指定するので、`NOPE002` をエラーとしてオンにします。

**1 か所だけ抑制する。** 該当行を `#pragma warning disable NOPE001` で囲むか、メンバーに `[SuppressMessage("NOPE", "NOPE001")]` を付けます。`csc.rsp` の `-nowarn:NOPE001` はそのアセンブリでルールをオフにします。

---

## 使用例

1. **複数のチェック＆非同期呼び出しをチェーン**する（`Result<int>`を使用）:
   ```csharp
    public async UniTask<string> ComplexOperation()
    {
        return await Result.SuccessIf(CheckA(), 0, "CheckA failed!")
            .Bind(_ => FetchDataAsync()) // => UniTask<Result<string>>
            .Ensure(str => !string.IsNullOrEmpty(str), "Empty data!")
            .Map(str => str.Length)
            .Bind(FinalStepAsync)
            .Match(
                onSuccess: val => $"Final OK: {val}",
                onFailure: err => $"Failure: {err}"
            );
    }
   ```

2. **ディクショナリとMaybeの使用**:
   ```csharp
   Dictionary<string,int> dict = new() {
     {"apple", 10}, {"banana", 5}
   };
   var found = dict.TryFind("banana")
       .Where(x => x >= 5)
       .Map(x => x*2) // => Maybe(10)
       .Execute(value => Debug.Log("HasValue: " + value))
       .ExecuteNoValue(() => Debug.LogWarning("Not found or zero"));
   
   // found => Maybe(10)
   ```

3. **Combine / CombineValues**:
   ```csharp
    var r1 = Result<int, string>.Success(2);
    var r2 = Result<int, string>.Success(3);
    var merged = Result.CombineValues(r1, r2);
    // => Result<(int,int)>.Success((2,3))
   
    var justCheck = Result.Combine(r1, r2);
    // => Result.Success()または最初のエラー
   ```

4. **MaybeとLINQの使用**:
   ```csharp
   Maybe<int> maybeNum = 10;
   var query =
       from x in maybeNum
       where x > 5
       select x*3;
   // => Maybe(30)
   ```

---

## APIリファレンス

**Result\<T,E\>**
- **Combine** / **CombineValues**
- **SuccessIf**, **FailureIf**, **Of**
- **Bind**, **Map**, **MapError**, **Tap**, **TapError**, **Ensure**, **EnsureWith**, **Check**, **Match**, **Finally**, **Or**, **OrElse**, **GetValueOrDefault**
- ステートを受け取るオーバーロード: **Map**, **Bind**, **Tap**, **Ensure**, **EnsureWith**, **Match**, **MapError**, **OrElse**, **Finally**, **TapError**, **Check**（[コンテキストが必要なパイプライン](#6-コンテキストが必要なパイプライン)）。
- **BindSafe**, **MapSafe**, **TapSafe**
- 同期→非同期ブリッジング用のオーバーロード。

**Maybe\<T\>**
- **Map**, **Bind**, **Tap**, **Match**, **Finally**
- **Where**, **Execute**, **Or**, **OrElse**, **ToResult**, **ToResultWith**, **GetValueOrThrow**など
- ステートを受け取るオーバーロード: **Map**, **Bind**, **Tap**, **Where**, **Match**, **ToResultWith**（[コンテキストが必要なパイプライン](#6-コンテキストが必要なパイプライン)）。
- コレクションからの**TryFind**, **TryFirst**, **TryLast**, **Choose**。
- LINQ演算子: **Select**, **SelectMany**, **Where**。

**Unityアダプター**（`NOPE.Runtime.UnityKit`）
- **NopeWebRequest**: **GetTextUniTask** / **GetBytesUniTask** / **SendUniTask**、**Awaitable**版、**ToResult**。
- **NopeJson**: **FromJson**、**FromJsonOverwrite**。エラー型**NopeError** / **NopeErrorKind**。

> 完全なリストについては、`NOPE.Runtime.Core.Result` / `NOPE.Runtime.Core.Maybe` / `NOPE.Runtime.UnityKit`の`.cs`ファイルを参照してください。

---

## ライセンス

**MIT**ライセンス。  
貢献とプルリクエストを歓迎します。

---