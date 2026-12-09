# CN web evidence notes (Chinese sources)

Access date 2026-12-08. File: `cn.jsonl`, 33 cases (CN-01..CN-33), 33 distinct URLs, 33 distinct author handles
(UWA appears twice with different answerers: CN-10 jump晃悠, CN-26 Bill; CN-22 is a UWA staff article).
Verified: 24 `fetched` (page body read), 9 `api` (GitHub REST API, WeChat community JSON endpoint).
CN-01..CN-05 come from page bodies saved by the previous (stopped) attempt; all others were opened in this run.

## Count per topic
async-model 4, assets 4, stripping 4, fakenull 3, debug 3, il2cpp-exc 3, unobserved 3, net 2, team 2, cancel 2,
scene 1, inspector 1, result-libs 1. Nothing for save, services, getcomponent, thread.

## Reachability (for the next agent)
- cnblogs: open with plain curl; best source. Comment endpoints (`/ajax/GetComments.aspx`) returned empty bodies.
- Juejin: SSR pages at `https://juejin.cn/post/<id>` work with a desktop UA; ~1 in 3 requests returns a 2.4 KB
  "Please wait..." anti-bot page, retrying after 3-5 s works. The search API
  (`api.juejin.cn/search_api/v1/search`) works and is the best way to find posts; the article-detail API returns 参数错误.
- CSDN (blog and ask.csdn.net): JS challenge for curl, HTTP 521 for WebFetch. Not readable.
- Zhihu: zhuanlan returns a stub, API v4 returns error 10003, web.archive.org 404. Not readable.
- WeChat developer community: question body readable via `https://developers.weixin.qq.com/community/ngi/doc/detail/<docId>`
  (JSON, includes Pv). Answers are not in that payload; did not find the answers endpoint.
- WeChat docs (`developers.weixin.qq.com/minigame/dev/guide/...`) are gzip + client-rendered; body text not extractable.
- GitHub `wechat-miniprogram/minigame-unity-webgl-transform` is blocked by GitHub itself ("Repository access blocked",
  reason: trademark, HTTP 403), so its large Chinese issue tracker is unreachable.
- answer.uwa4d.com is a SPA (empty body). blog.uwa4d.com is readable and UWA's weekly Q&A digests are mirrored on
  Juejin (author 侑虎科技) and cnblogs (uwatech).
- GitHub search API is shared and rate-limited (hit a 403 once); core API was fine.

## Patterns across cases
1. **The `?.`/`??` fake-null rule is rediscovered by each author** (CN-01 2020, CN-02 2023, CN-23 2026). All three end at
   the same unenforced rule: "ban `?.` and `??` on UnityEngine.Object". No one mentions an analyzer.
2. **Failures that are only logged, not returned.** YooAsset logs and retries forever (CN-06), AssetBundle code stripping
   logs "script missing" (CN-12), Unity keeps running after a logged exception so QA misses it (CN-31), coroutines print
   and continue (CN-14). Teams then build popups, timeouts and log hooks to make them visible.
3. **The same failure has different semantics per async adapter.** YooAsset: callback/coroutine/Task return null + log,
   UniTask throws (CN-19). Cancellation of the await does not cancel the load (CN-29).
4. **Build-only / device-only failures dominate the Chinese material**, driven by IL2CPP + HybridCLR hot update +
   WeChat mini-games: crashes with no managed exception (CN-07, CN-08, CN-21, CN-22), link.xml that silently does not
   apply (CN-11, CN-13), stripping triggered by asset bundles (CN-12). On WeChat, the exception mode is a global
   perf-vs-safety switch where "None" makes catch useless (CN-26), and the standard advice is to wrap every Unity entry
   point in try/catch (CN-10).
5. **Fire-and-forget exceptions vanish.** Background Thread (CN-27, 2017), UniTask Forget / async void (CN-16). ET puts
   `-warnaserror` in a csc.rsp per asmdef to force awaiting (CN-16).
6. **Home-made result shapes are common, a Result library is not.** `UniTask<(bool, string)>` (CN-17),
   `Coroutine<T>` with stored Exception (CN-28, 2014), `(int id, CancellationTokenSource)` registries (CN-25),
   ET's `IResponse.Error` int code with a per-call `needException` switch (CN-33, CN-09).
7. **Error codes to UI** is framed as an architecture problem (single entry point for server codes, CN-18) and as a
   QA-visibility problem (CN-31).

## Searched, found little or nothing (absence is a finding)
- **result-libs**: no Chinese Unity/game post found using or rejecting CSharpFunctionalExtensions, LanguageExt, OneOf,
  ErrorOr or FluentResults. Juejin search for "C# Result 模式" / "C# 函数式 错误处理" returns only general .NET pattern
  matching posts. The one popular Result post is general .NET business code: cnblogs diamondhusky/p/19508626
  "告别 throw exception！为什么 Result<T> 才是业务逻辑的正确选择" (2026-01, 1807 reads, 13 comments, reposted on Juejin
  and another cnblogs blog). Opened, but not counted because it is not about games; its comments could not be loaded.
- **inspector**: nothing on `int?` / Nullable in the Inspector in Chinese; only serializer-null pitfalls (CN-32) and
  [SerializeReference] tutorials.
- **cancel**: Chinese UniTask posts are mostly README translations or tutorials; no "OperationCanceledException floods
  my console" story found. Cases are about missing cancellation infrastructure instead (CN-25, CN-29).
- **WeChat mini-game exception cost**: no community post with measured numbers for Enable Exceptions on WeChat; only the
  UWA Q&A guidance (CN-26) and the official doc (unreadable body).
- **GitHub Cysharp/UniTask**: searches for 异常 / 取消 / 微信 returned no Chinese-language issues; Chinese users report
  UniTask problems in hybridclr / YooAsset trackers instead.
- **ET ErrorCode docs**: the ET repo `Book/` folder has no error-handling chapter (7.1代码规范.md only links an analyzer doc).
- **services, save, getcomponent, thread**: not searched specifically for lack of budget; no incidental hits beyond
  CN-24 (an ad SDK request) and CN-27 (thread exceptions, filed under unobserved).

## Leads not followed
- UWA Q&A digests (TechSharing_N on blog.uwa4d.com) are numerous and readable; a sweep for 异常 / 空引用 / UniTask
  across them would likely yield more cases.
- WeChat community: find the answers endpoint (bundle `app.*.js` builds paths dynamically). Second crash post
  00042ee98b8d50719dcf352515b000 shows the same WXUncaughtException -> abort pattern.
- hybridclr issues #168 (ExecutionEngineException: Internal error in the runtime), #175 (intermittent MethodNotFind
  fixed by restart), #197 (ExecutionEngineException: Method body is null) are further build-only failure reports.
- YooAsset #714 (Firebase Crashlytics "Failed to read data for the AssetBundle"), #575 (WeChat downloads every bundle on
  each start), #32 ("跟Addressable相比没有什么优势", 20 comments).
- GameFramework #61 (TCP messages received just before disconnect never dispatched to logic).
- Juejin 7528690628806115379 (UniTask 高级封装, same author as CN-14) and Wembanyama's UniTaskDemo 7602921143490822187.
- cnblogs Firepad-magic UniTask series and clnchanpin/p/19685090 (UniTask 深度解析), not opened.
