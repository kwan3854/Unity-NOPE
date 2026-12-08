# KR (Korean sources) notes

Access date 2026-12-08. 18 cases in kr.jsonl, 15 distinct authors (doqltl179 appears twice on different topics;
KR-05 is the SSAFESTA team, KR-06 / KR-17 / KR-18 are separate teams).

## Where the Korean evidence actually is
- Korean blog posts (velog, Tistory) on these topics are overwhelmingly tutorials / TIL notes. They explain the
  pitfall (fake null and `?.`, coroutine vs UniTask, CancellationTokenSource disposal) but rarely report an incident.
- The richest concrete material came from **Korean-language GitHub issue trackers of team, student, bootcamp and indie
  Unity projects** (SSAFY teams, "Devel-Rocket-ClassRoom" bootcamp, mentor code reviews, small libraries). They describe
  real bugs in their own code with file and line references. Method: `gh search issues "<term>" --limit 100`, keep titles
  containing Hangul, then `gh api repos/<o>/<r>/issues/<n>`. GitHub search API is rate-limited (30/min, shared with
  other agents); space queries 3-4 s apart.
- Many recent (2026) Korean team issues read as AI-assisted writing (very structured, checklists). They still describe
  the team's real code and bugs, but the prose style is not a signal of seniority.

## Patterns across cases
1. **"Silent" is the recurring word.** 조용히 멈춘다 (KR-03), 아무 말 없이 빠졌다 (KR-05), 조용한 데이터 누락 (KR-06),
   예외가 나지 않아 (KR-04), 아무것도 저장되지 않는 (KR-09), 빈 JSON (KR-17), String.empty (KR-16), 예외를 던지지 않는다 (KR-13).
   The pain is less "exceptions are expensive" than "failure produced no signal at all".
2. **Absent vs destroyed conflated.** KR-05: `if (cfg == null) return;` treated a fake-null ScriptableObject as
   "asset missing" and silently skipped a restore; the team's written rule ("never silently fall back to a default") was
   violated by an innocent-looking null guard.
3. **Missing cancellation tokens are caught by humans, repeatedly.** KR-10: a mentor flags `XxxAsync().Forget()` without a
   token in three consecutive weekly reviews (a new one each week). KR-12: the reporter needed an LLM plus a teammate to
   diagnose a Forget-ed UniTask loop touching a destroyed projectile. KR-18: destroy-bound tokens do not fit pooled
   objects; teams build per-lease CTS.
4. **Build-only failures from reflection serializers.** KR-06 (Newtonsoft + link.xml, WebGL), KR-04 (DI attribute stripped,
   Mono Medium). Both are "passes in Editor, silently wrong in player" and both teams added custom harnesses or manual rules.
5. **Error-to-UI mapping is done ad hoc.** KR-03 maps raw English Unity Services exception text to Korean user messages
   by hand and carries a `LastLeaveReason` across scenes; the existing handler only did Debug.LogError.
6. Logging wrappers breaking console double-click is a recurring Korean blog topic (KR-02; also virtus,
   upbo.tistory.com/164, 2023-03, body not readable).

## Searched, found little or nothing (absence findings)
- `result-libs`: **no Korean Unity source** found that uses or rejects Result/Either/Option (CSharpFunctionalExtensions,
  LanguageExt, OneOf, NOPE). Korean Result-pattern posts are general .NET/ASP.NET (e.g. devsight.kr/20260421-1, a
  home-made Result because OneOf felt outdated) or Swift. Korean GitHub issue search for "Result 타입", "Either 모나드",
  "CSharpFunctionalExtensions 유니티" returned no Unity projects.
- `il2cpp-exc`: no Korean incident on IL2CPP exception cost or WebGL "Enable Exceptions"; only official docs and
  translated manuals. Closest: SSAFESTA WebGL embed crash (mingleland/ssafesta#1538, JS-side `#` selector, not .NET) - not included.
- `inspector`: no Korean post on Nullable / optional values in the Inspector beyond explanations of serialization rules
  (velog @hyeon23 "Nullable ?" does not cover it).
- `team` (error-code / common popup designs for mobile live-service games): nothing from Korean studios. No NDC/IGC talk
  or Nexon/NCSOFT/Netmarble/Devsisters/Krafton/etc. engineering-blog post on client error handling or UniTask
  cancellation surfaced in web search. Korean "에러 코드 → 한글 메시지 매핑" issues exist but in web/iOS projects, not Unity.
- `services`: Unity-specific Korean IAP / ads / GPGS failure reports not found on GitHub; hits were Swift or TypeScript
  apps (Keychy "코인 지급 실패해도 거래가 finish", pawblossom rewarded-ad callback inbox) - excluded as non-Unity.
- `net`: only one concrete Korean case (KR-16). UnityWebRequest wrapper posts on velog are tutorials (callback bool success).
- Inflearn Q&A: UniTask/coroutine questions are beginner-level; one useful hit ("코루틴과 UniTask 사용 질문", 1551009) only
  says some teams avoid UniTask because it is third-party - not recorded (no verbatim quote captured).

## Blocked
- Naver blog: not attempted (blocked previous attempt).
- OKKY article 992339: WebFetch returned empty content.
- 뒤끝 (TheBackend, Korean Unity BaaS) Discourse community: `.json` and HTML both return a "점검중" (maintenance) / bot page;
  web.archive.org not fetchable. **Lead:** this forum is the most likely Korean source for `services`/`net` pain, since its
  SDK returns a Result-like `BackendReturnObject` (IsSuccess / IsServerError / IsMaintenanceError / IsTooManyRequestError)
  that every call site must check. Threads seen in search: /t/gpgs/6558 ("GPGS 페더레이션 인증의 콜백이 불리지 않습니다"),
  /t/gpgsv2/10400, /t/requestserversideaccess/10723.

## Leads not followed
- community.thebackend.io (above), when it is back up.
- doqltl179/Mu3Library_ForUnity: a Korean/Japanese-documented Unity library whose issue tracker is full of precise
  failure-contract issues (DI stripping harness #380, Addressables #612). Worth a full read for `assets`/`stripping`.
- Apptive-Game-Team/WordOnlineClient #482 "세션 종료 보고 추가와 이탈 타임아웃 계층화" (session-end reporting, layered timeouts) - `net`.
- Devel-Rocket-ClassRoom bootcamp repos (many students, Korean issues): #245/#247 UniTask migration; gamjaHoo #8 logging wrapper.
- hyunjin0814/undercover-team4-project #247 mentions "UniTask 취소 토큰 버그 수정" and a doc listing "1~2단계에서 겪은 함정 5가지"
  (5 pitfalls hit in phases 1-2); the doc path on branch refactoring/architecture did not resolve via the contents API.
