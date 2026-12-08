# JP web evidence: notes (agent 05, Japanese sources)

Output: `jp.jsonl`, 55 cases (JP-01 to JP-55), about 50 distinct authors. Some authors appear twice: toRisouP x3,
KyoheiOkawa x2, satanabe1 x2, kan_kikuchi x2, and neuecc x2 (once as "河合 (Cysharp)" on the Cygames blog).
Access date for everything: 2026-12-08.

Where the cases came from:
- 30 cases come from Qiita API v2 or Zenn bodies that the previous attempt saved (local download folder, not committed). These
  are full bodies and are marked `fetched`.
- The rest were opened in this session with WebFetch, the Qiita API (`api`) or `gh api` (Relent README).

Source files are kept in `jpscripts/cases*.py`. `jpscripts/build.py` regenerates the JSONL and validates it.

## Counts by topic
cancel 9, unobserved 6, fakenull 6, result-libs 4, stripping 4, team 4, net 3, inspector 3, debug 3, il2cpp-exc 2,
assets 2, async-model 2, save 2, services 2, getcomponent 1, scene 1, thread 1.

## Searches that came up empty or thin (absence = finding)
- **Result/Option/Either for Unity is almost absent from the Japanese web.**
  - Qiita API queries returned no Unity article for any of these: `Result型 Unity`, `CSharpFunctionalExtensions`,
    `LanguageExt`, `Either C# Unity`, `Railway Oriented Programming C#`, `UniTask Result`.
  - Zenn search API returned nothing for `Unity Result`.
  - WebSearch on Zenn, Qiita, note, Hatena and speakerdeck found only these:
    - home-made patterns (JP-18 returns an untyped `object`, JP-34 builds an ADT with records);
    - one abandoned Japanese library (JP-35 Relent: 2 stars, last push 2023-04);
    - one essay arguing for return values (JP-48).
  - **No Japanese page mentions NOPE, CSharpFunctionalExtensions, language-ext or OneOf in a Unity context.** Japanese
    mentions of CFE, LanguageExt and OneOf are about ASP.NET or plain .NET (e.g. qiita ak_cardamon 570d4a658dcf47986863,
    zenn thinkingsinc). zenn ryuryu_game ("pure logic design in Unity C#") mentions none of them.
  - speakerdeck "Result型" talks are about PHP, TypeScript and Kotlin, not Unity.
- **No Japanese on-device measurement of IL2CPP exception cost.** The only measurement found is Unity Editor/Mono in
  JP-48 (throw+catch about 12x TryParse); everything else is desktop BenchmarkDotNet.
- **Studio engineering blogs**
  - Searches restricted to CyberAgent, QualiArts, Cygames, Applibot, DeNA, Akatsuki, KAYAC, WFS, mixi, Sega and KLab
    found no article on a team's error-handling or cancellation conventions.
  - What surfaced:
    - DeNA 2016 (JP-30);
    - KAYAC: JP-29 and JP-55;
    - Cygames: an article by UniTask's author (JP-32);
    - Happy Elements on Zenn (JP-19);
    - Akatsuki: only an Editor-tool telemetry post, which mentions logging a warning when measurement throws and not
      being able to observe `async void` completion (not recorded).
  - DeNA's 2025 UniTask deck (docswell DeNA_Tech ZP239L) has no error-handling content.
- **Common error dialogs, maintenance mode, version mismatch, force update**
  - There is no public Japanese write-up of a full design.
  - Closest pages:
    - neuecc's decorator article (JP-45);
    - iwaken71's Forget wrapper (JP-03);
    - s4k1 (JP-28), which mentions an HTTP 426 version check;
    - GS2 vendor docs (JP-47).
  - Queries like "エラーコード ダイアログ Unity", "通信エラー ダイアログ" and "メンテナンス 通信 Unity エラー" return noise.
- **teratail:** no question about OperationCanceledException noise on destroy. MissingReferenceException questions are
  plentiful (313632, 183640, 279618, 231682); only list pages were seen, and they were not recorded.
- **Zenn search API** returned nothing for: `Unity 通信エラー`, `Unity エラーダイアログ`, `UniTask Forget`,
  `Unity null チェック`, `Unity Addressables エラー`.
- **WebGL exceptions:** Japanese posts are mostly settings guides. JP-36 (baba_s) is the only concrete "game freezes"
  report found.

## Patterns across cases
1. **Cancellation is the dominant Japanese async pain**, ahead of plain exceptions. Every guide repeats the same rule:
   `catch (Exception e) when (!(e is OperationCanceledException))` (JP-01, JP-02). The rest is variations on it:
   - tokens have to be passed by hand (JP-06, JP-22);
   - some code throws on cancel and some returns early, and callers cannot tell which (JP-05);
   - the escape hatches are `SuppressCancellationThrow` and `Forget` (JP-33);
   - production issues include NREs after a scene change and leaks (JP-07, 261 likes, social-game dev).
2. **Cancellation-as-exception is reused as the "abort this flow" signal.** Error dialogs that send the player back to
   the title throw OperationCanceledException so the original caller does not resume (JP-45, by UniTask's author).
   Error-dialog routing is done by wrapping `Forget()` (JP-03) or with exception subclasses per HTTP code.
3. **Fake null is a 10-year constant (2015 to 2025):**
   - `??`, `?.` and `is null` on Unity objects (JP-09, JP-12);
   - MonoBehaviours held through an interface (JP-13, re-reported in 2025);
   - same-frame destroyed objects (JP-14);
   - `GetComponent` returning a fake null (JP-40).
   The analyzer (UNT0008) pushes code back to verbose `== null`.
4. **Many Unity and SDK APIs fail silently or with unusable error shapes:**
   - PlayerPrefs turns a null default into "" (JP-39);
   - JsonUtility drops fields and returns null without an exception (JP-53);
   - PUN2 leaves UserId null (JP-42);
   - Addressables gives a generic OperationException and you walk InnerException for RemoteProviderException (JP-52);
   - UnityWebRequest's `.error` strings are undocumented and change between versions (JP-15).
5. **Result-type vocabulary is missing.** People reinvent typed failure as `object` returns, records, or enum + out
   (JP-18, JP-34, JP-48). The most influential "result-ish" design in the Japanese ecosystem is R3's change from
   OnError-terminates to OnErrorResume plus a success/failure OnCompleted (JP-44).
6. **Debugging and logging:**
   - The log-wrapper double-click problem is documented in 2017 (JP-37) and again in 2025 (JP-38). The 2025 fix is an
     undocumented naming convention plus a per-user Console toggle.
   - Capturing stack traces is a measured production cost: 5 ms+ and about 100 KB GC per Debug.Log (JP-55).
   - Studios ship log, screenshot and request/response capture because "problems don't show up in logs" (JP-29).
7. **Build-only failures are the main way IL2CPP/WebGL hurts:**
   - stripping: Timeline (JP-24), DLLs (JP-26), Zenject constructors and AOT generics (JP-54);
   - DataContractJsonSerializer NRE only in IL2CPP (JP-23);
   - WebGL Enable Exceptions = None freezes the game (JP-36).
8. **Lifecycle-scoped handles are a recurring home-made fix.** Examples:
   - an Addressables ticket bound to an owner or scene (JP-27);
   - `.AddTo(gameObject)` (JP-41);
   - destroyCancellationToken.
   The common complaint is "you must remember it per call".

## Leads not followed (time or budget)
- neuecc speakerdeck "Deep Dive async/await in Unity with UniTask". The search snippet says mass cancellation on scene
  transition can be a perf issue ("キャンセルが例外系であったり、たまにの発火なら、そこまで問題は出ないはず").
- toRisouP speakerdeck UniTask2020.
- Qiita toRisouP 0c94002a092fcb29de22 "UniTaskでマルチスレッド処理と例外処理".
- LIGHT11 "UniTaskの例外処理まとめ" (2021/04/19).
- baba_s:
  - Crashlytics `ReportUncaughtExceptionsAsFatal` (2024/03/13): uncaught exceptions are reported as non-fatal by default;
  - Addressables download-failure exceptions (2021/06/24).
- docswell UnityJapan "async/await revisited via UniTask" (sync2022).
- kan_kikuchi "Serializable_Warning": Unity 6.5 reports serialization mistakes at compile time (relevant to `inspector`).
- Saved Qiita bodies not mined:
  - IShix dcf86cb5ca1b587a88ad;
  - isshi777 UniTask cancel series (ef231f2c6d51d69d13ce, 4ddb70abb629bd5d1b5a, b44880653c613cc1d12b);
  - Kota1t b9e136b90a56b6b4815e;
  - foriver4725 51d81d9e1d3ea2d2059d (interface fake null, 2025);
  - aKatsuhiroMihara e9dcbbcf3dd6da9d8e6b (Task Wait/Result deadlock debate);
  - matchyy d8509313c1e0f8d5f738 (VContainer on IL2CPP).
- monry 2017 "AssetBundle 化している要素の一部が実機で動作しない" (device-only failure case study).
- Scrapbox notes on the book "ソーシャルゲームのクライアントエンジニア入門以前" (may cover API error and retry conventions).
- CyberAgent developers blog "Unity6、結局何を知ってればいいの？" (Awaitable).
