# EN4 notes (il2cpp-exc, stripping, debug) — access date 2026-12-08

24 cases: il2cpp-exc 12, debug 7, stripping 5. 21 via Discourse/Stack Exchange JSON (`api`), 3 fetched pages
(Unity Issue Tracker x2, jacksondunstan.com). Companion doc table: `webgl-exceptions-docs.md` (same folder).

## Method notes
- Discourse `.json` needs a browser User-Agent and the slug URL (`/t/<slug>/<id>.json`); `/t/<id>.json` with a bot UA
  returns 403. `search.json` works but rate-limits (429) after a few queries; back off a minute.
- Old `issuetracker.unity3d.com/issues/<slug>` URLs now redirect to `issuetracker.unity.com/not-found`; only the new
  numeric form `issuetracker.unity.com/issues/<n>/<slug>` (found via web search) works. web.archive.org has old copies.
- Since 6000.0, `docs.unity3d.com/<ver>/Documentation/...` redirects to `docs.unity.com/en-us/engine/<ver>/...`, which also
  serves clean `.md` versions (append `.md`).
- zsh: a loop variable named `path` clobbers PATH (lost one call to this).

## Empty or thin searches (absence is a finding)
- **Async exceptions lost on WebGL specifically**: no forum case found that is WebGL-specific; results were generic
  "exceptions not logged from async Task" (UUM-1562, Won't Fix "by design"), which belongs to `unobserved`, not here.
  Issue tracker "UnobservedTaskException: System.NullReferenceException is thrown when the project is built for WebGL"
  exists (search snippet only; old URL dead, not opened).
- **Exceptions crossing native boundaries** (MonoPInvokeCallback, jslib callbacks): searches returned crashes about the
  missing attribute, threading, and heap corruption, but no thread clearly about a managed exception escaping a native
  callback. Leads not opened: discussions 800690 (Steamworks + MonoPInvokeCallback, 43 posts), 950218 ("mono build works
  il2cpp build crashes"), 627098 (native plugin calling C# crashes).
- **Unity numbers on WebGL exception cost per level**: none anywhere (manual, API, staff posts). Only qualitative.
- **Unity numbers on try/catch cost with no throw on IL2CPP**: none. Only UUM-61899 (throw cost) and a user's 40%/2x
  bounds-check measurement (EN4-23).
- **`Application.SetStackTraceLogType` cost**: only doc statements ("costly operation") in search snippets; no user case.
- **ZLogger / NLog / Serilog in Unity**: only mentions inside threads (EN4-01 NLog frames, EN4-16 Serilog sink, EN4-21
  ZLogger suggestion); no dedicated pain thread opened.
- Stack Overflow `search/advanced?q=` is weak for these topics (matches bodies loosely); Discourse search was far better.

## Patterns
1. **Web exception policy is a global, binary-shaped switch that decides whether error handling works at all.** Teams
   either turn exceptions off for speed and turn every error into a page abort (EN4-05, EN4-06, EN4-19), or keep the
   default, which still lets null dereferences kill the page (EN4-14, docs table). Unity 7 removes "None" and calls the
   default overhead-free, but the default still does not catch NRE/out-of-bounds.
2. **Unity's own guidance flipped**: 6000.3 docs say ship "None"; 7000.0 docs say "Explicitly Thrown Exceptions Only" has
   "no noticeable" overhead and deprecate None. Older blog/forum advice to disable exceptions is now stale (inference).
3. **"Crash immediately" as a deliberate error strategy** recurs (EN4-13 iOS Fast-but-no-exceptions, EN4-19 WebGL None):
   teams prefer a crash to continuing in a corrupted state, and use crash reporting as the error channel.
4. **Exception cost is mostly the stack trace.** UUM-61899's fix was caching symbol lookup for stack traces; the 2016
   benchmark shows throw ~246x a no-op; staff say null/bounds checks are cheap in general, but one AA team measured 2x on
   array-heavy code (EN4-11, EN4-12, EN4-23).
5. **Build-only failures with unhelpful errors**: AOT/stripping failures show `[0x00000] in <000...>:0` traces and
   ArgumentNullException deep inside Newtonsoft (EN4-04, EN4-07, EN4-18). link.xml is the reflex fix and often the wrong
   one (EN4-09, EN4-18). Stripping semantics change between minor versions with no warning (EN4-17, Unity 6000.5/6.6).
6. **Logging wrappers are universal and break Console navigation.** Teams wrap Debug.Log for release stripping/levels
   (EN4-15, EN4-16), which makes double-click land in the wrapper (EN4-01..03); [HideInCallstack] (2022.2) only hides the
   frame and was reported broken in 2022.3; Unity deprecated its own com.unity.logging package (EN4-21). Any library that
   logs errors on the user's behalf inherits this problem (inference).

## Leads not followed
- discussions 730050 "IL2CPP slower than Mono build" (2019) — may have exception/check numbers.
- discussions 800690 Steamworks MonoPInvokeCallback (43 posts), 950218 Mono works / IL2CPP crashes.
- discussions 1614981 "WebGL target consistent crashes related to heap access" (2025-03).
- discussions 349509 "Assembly and CreateInstance bug works fine in editor but not in build" (stripping).
- Unity blog "IL2CPP Full Generic Sharing in Unity 2022.1 beta" (fix for most ExecutionEngineException AOT generic cases).
- Issue tracker "il2cpp fails to generate generic method struct variant when calling itself" (old URL dead; try archive).
- Issue tracker UUM-99776 (HideInCallstack double-click opens hidden method), fixed per search snippet in 2022.3.65f1 /
  6000.0.53f1 — not opened.
- "Path to CoreCLR, 2026: Upgrade Guide" (discussions 1714279) — not opened; may say which platforms stay on IL2CPP.
