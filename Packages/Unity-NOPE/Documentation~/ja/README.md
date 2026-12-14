# NOPE ガイド

<sub>[← README](../../../../README-JP.md) · [English](../README.md) · [한국어](../ko/README.md) · **日本語** · [中文](../zh-CN/README.md)</sub>

[README](../../../../README-JP.md)は短い版です。詳細はこれらのページにあります: 例つきのすべての演算子、非同期バックエンド、Unityアダプター、アナライザー、そしてベンチマークの数値の全体。

| ガイド | 内容 |
|---|---|
| [はじめに](getting-started.md) | インストール（OpenUPM、Git URL、バージョンタグ）、シンボル `NOPE_UNITASK` と `NOPE_AWAITABLE`、ストリッピングされたプレイヤー、Null許容参照型、サンプル、同じファイルでのR3 |
| [Result\<T, E\>](result.md) | Resultの作成と結合、`Bind`・`Map`・`Ensure`・`Tap`・`Match`・`Finally` など、表示と分解、状態渡しのオーバーロード |
| [Maybe\<T\>](maybe.md) | Maybeの作成、主要なメソッド、コレクションヘルパー、LINQ、Unityオブジェクトの生存確認、Inspectorのフィールド（`SerializableMaybe<T>`） |
| [非同期](async.md) | UniTask または `Awaitable`、両方を定義する場合、同期 ↔ 非同期ブリッジング、キャンセルをキャンセルのまま残す（`CatchPolicy`） |
| [Unityアダプター](unity-adapters.md) | `UnityWebRequest` と `JsonUtility` を、1つのエラー型 `NopeError` のResultとして |
| [R3アダプター](r3.md) | `Observable<Result<T, E>>` と `Maybe<T>` ストリーム向けのオプショナルアセンブリ `NOPE.R3`、要素あたり 0 B |
| [MemoryPackアダプター](memorypack.md) | `Result<T, E>` と `Maybe<T>` 向けのオプション `NOPE.MemoryPack` フォーマッターと IL2CPP 安全な登録 |
| [アナライザー](analyzers.md) | `NOPE001`（捨てられたResult）、`NOPE002`（キャンセルを飲み込むcatch）、`NOPE003`（確認なしの `Value` 読み取り）、`NOPE004`（state を渡せる箇所のキャプチャするラムダ）、`NOPE005`（`UnityEngine.Object` の `Maybe.From`）、`NOPE006`（同期コールバックとして渡したasyncラムダ）、`NOPE007`（既定の `Result`）、`NOPE008`（`Result` の中の定数 `null`）: 報告する内容、重大度、抑制、`NOPE003`〜`NOPE005` のコード修正 |
| [使用例](examples.md) | ビフォー＆アフターと短いレシピ |
| [パフォーマンス](performance.md) | head-to-headの数値の全体、ライブラリの選択以上に数値を変える設定、そしてBurst（型のみ） |
| [CSharpFunctionalExtensionsのほうが適している場合](when-cfe-is-better.md) | CFEが同等以上であるすべての場合と、その数値 |
| [CSharpFunctionalExtensions からの移行（英語）](../migrating-from-csharpfunctionalextensions.md) | CFEの各メソッドファミリーがNOPEで何になるか、そして変わる動作 |

## 背景と特徴

**NOPE**は、コードから**暗黙的な`null`チェック**と**隠れた例外**をなくすことを目指しています。代わりに以下を使用します:
- **明示的な成功/失敗**のための**Result\<T,E\>**
- オプショナル値のための**Maybe\<T\>**（nullポインタなしでnullableのような機能を実現）

これにより、安全な変換（`Map`、`Bind`、`Tap`）をチェーンしたり、結果を処理（`Match`、`Finally`）したりすることが、**クリーンな関数型スタイル**で可能になります。

**目標**: 複雑なコードをより**読みやすく**、安全に、そしてエラー処理を明示的にすること  
**思想**: 隠れた例外や`null`による予期せぬ問題をなくす。カスタムエラータイプの有無にかかわらず、「**失敗**」または「**存在しない**」状態を明示的に返す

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

## APIリファレンス

**Result\<T,E\>**
- **Combine** / **CombineValues**
- **SuccessIf**, **FailureIf**, **Of**
- **Bind**, **Map**, **MapError**, **Tap**, **TapError**, **Ensure**, **EnsureWith**, **Check**, **Match**, **Finally**, **Or**, **OrElse**, **GetValueOrDefault**
- ステートを受け取るオーバーロード: **Map**, **Bind**, **Tap**, **Ensure**, **EnsureWith**, **Match**, **MapError**, **OrElse**, **Finally**, **TapError**, **Check**（[コンテキストが必要なパイプライン](result.md#6-コンテキストが必要なパイプライン)）。 1.8.0から、**Map**、**Bind**、**Tap**、**Ensure**、**Match**は非同期パイプラインでもstateを受け取ります。1.9.0からは**OrElse**、**TapError**、**Check**も、タスクを返すコールバックと一緒に受け取ります。
- **BindSafe**, **MapSafe**, **TapSafe**。`CatchPolicy.PropagateCancellation` を渡すと、これらと **Of** はキャンセルを失敗に変えず、呼び出しの外へ出します（[キャンセル：失敗かキャンセルか](async.md#キャンセル失敗かキャンセルか)）。
- 同期→非同期ブリッジング用のオーバーロード。

**Maybe\<T\>**
- **Map**, **Bind**, **Tap**, **Match**, **Finally**
- **Where**, **TryGetValue**, **FromAlive**, **Execute**, **Or**, **OrElse**, **ToResult**, **ToResultWith**, **GetValueOrThrow**など（さらに、`NOPE.Runtime.UnityKit`にあるオプトインのUnity生存確認拡張**WhereAlive**と**TryGetAlive**）
- ステートを受け取るオーバーロード: **Map**, **Bind**, **Tap**, **Where**, **Match**, **ToResultWith**（[コンテキストが必要なパイプライン](result.md#6-コンテキストが必要なパイプライン)）。1.9.0から、**Map**、**Bind**、**Tap**、**Match**はタスクを返すコールバックと一緒にもstateを受け取ります。
- コレクションからの**TryFind**, **TryFirst**, **TryLast**, **Choose**。
- **SerializableMaybe\<T\>**（`NOPE.Runtime.UnityKit`）：トグルと値からなる省略可能なInspectorのフィールド。**ToMaybe**で読みます（[Inspectorのフィールド](maybe.md#6-inspectorのフィールドserializablemaybet)）。
- LINQ演算子: **Select**, **SelectMany**, **Where**。

**Unityアダプター**（`NOPE.Runtime.UnityKit`）
- **NopeWebRequest**: **GetTextUniTask** / **GetBytesUniTask** / **SendUniTask**、**Awaitable**版、**ToResult**。
- **NopeJson**: **FromJson**、**FromJsonOverwrite**。エラー型**NopeError** / **NopeErrorKind**。

**R3アダプター**（`NOPE.R3`、`com.cysharp.r3` >= 1.0.4 導入時に自動有効化 — 全 21 メソッド）
- **ResultObservableExtensions**: **WhereSuccess**、**WhereFailure**、**SelectSuccess**、**SelectFailure**、**BindSuccess**、**BindAwait**、**DoSuccess**、**DoFailure**、**EnsureSuccess**、**SubscribeResult**、**ToResultObservable**（同期変換・副作用・購読・変換演算子には `TState` 状態渡しオーバーロードあり）。
- **MaybeObservableExtensions**: **WhereHasValue**。
- **R3ResultExtensions**: **ToNopeResult**。

**MemoryPackアダプター**（`NOPE.MemoryPack`、`com.cysharp.memorypack` 導入時に自動有効化）
- **NopeMemoryPack**: **RegisterResult\<T, TError\>**、**RegisterMaybe\<T\>**（明示的な IL2CPP 安全登録）。

> 完全なリストについては、`NOPE.Runtime.Core.Result` / `NOPE.Runtime.Core.Maybe` / `NOPE.Runtime.UnityKit`の`.cs`ファイルを参照してください。
